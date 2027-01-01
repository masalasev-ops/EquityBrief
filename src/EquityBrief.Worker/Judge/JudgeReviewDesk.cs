using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.Research;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The AI judge's weekly review of the AI stock picker, the Sunday run's part after the picker's own rules. For each index on
// its own, once a week: the picks of the
// index's running record walked over the bar store's sessions as the picker's page walks them, a pick shown "not bought: no
// cash" among them; code's figures over those that closed; each leaning counted against the index's earlier reviews; the
// running version's failing check as the page works it. Where a leaning counts or a version is failing, the local model under
// the local run's pin and lock writes one sentence and chooses up to two asks; a failing version's replacement is asked by
// code with "failing live" as its reason. Each review, each ask and the run's row are written in one transaction.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public sealed class JudgeReviewDesk(
    IReadingModelFeed feed,
    LocalModelSettings settings,
    IClock clock,
    string databaseFile,
    string dataRoot,
    Func<TimeSpan, CancellationToken, Task>? pause = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.PickerDraw, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.PickerVersion, Touch.Read),
            new StoreTouch(Store.PickerVersionEvent, Touch.Read),
            new StoreTouch(Store.JudgeFact, Touch.Read),
            new StoreTouch(Store.JudgeRun, Touch.Read),
            new StoreTouch(Store.JudgePick, Touch.Read),
            new StoreTouch(Store.JudgeReview, Touch.Read | Touch.Insert),
            new StoreTouch(Store.JudgeReviewAsk, Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.LocalModel]);

    public const string Kind = "judge-review";

    public const string Stage = "judge-review";

    static readonly IReadOnlyList<string> Indices = ["GSPC", "MID", "SML"];

    readonly Func<TimeSpan, CancellationToken, Task> wait = pause ?? ((span, token) => Task.Delay(span, token));

    // One index's review as worked: its figures, its leanings counted, the earlier weeks' leanings, and the judge's answer.
    public sealed record Worked(string Index, ReviewFigures Figures, IReadOnlyList<ReviewCount> Counts, IReadOnlyList<int> Versions)
    {
        public string Outcome { get; init; } = JudgeReview.NotAsked;

        public string? Cause { get; init; }

        public string? Sentence { get; init; }

        public string? Prompt { get; init; }

        public string? Answer { get; init; }

        public double? Seconds { get; init; }

        public IReadOnlyList<ReviewAsk> Asks { get; init; } = [];

        // The running record's closed picks the figures were worked over, which the month's lessons read.
        public IReadOnlyList<PickerClosedPick<ReviewPick>> ClosedPicks { get; init; } = [];

        // Whether the judge is asked: where a leaning counts or a version is failing.
        public bool Asked => Counts.Any(count => count.Counts) || Figures.Failing is not null;
    }

    const string Picks = @"
        SELECT p.ticker, p.session_date, p.hold, p.take_profit, p.rank, p.typical_move, p.fields, f.fields, r.run_id, r.standing, r.ended_at
        FROM judge_pick p JOIN judge_run r ON r.run_id = p.run_id
        LEFT JOIN judge_fact f ON f.ticker = p.ticker AND f.session_date = p.session_date AND f.version = r.fact_version AND f.index_code = p.index_code
        WHERE r.index_code = $index AND p.in_quarter = 1 AND r.run_id NOT LIKE 'judge-replay-%'
        ORDER BY p.session_date, p.rank;";

    const string Versions = "SELECT made, rule_line, tested, made_on FROM picker_version WHERE index_code = $index ORDER BY made;";

    const string Events = "SELECT made, standing, from_session FROM picker_version_event WHERE index_code = $index ORDER BY id;";

    const string Bars = @"
        SELECT ticker, session_date, open, close, low, raw_close FROM bar
        WHERE session_date >= $from AND ticker IN (SELECT DISTINCT ticker FROM judge_fact WHERE index_code = $index AND session_date >= $from)
        ORDER BY ticker, session_date;";

    const string Members = "SELECT DISTINCT session_date, ticker FROM judge_fact WHERE index_code = $index AND session_date >= $from ORDER BY session_date, ticker;";

    const string TableMembers = "SELECT session_date, ticker FROM session_reading WHERE index_code = $index AND session_date >= $from ORDER BY session_date, ticker;";

    const string StoredDraws = "SELECT session_date, members FROM picker_draw WHERE index_code = $index AND session_date >= $from;";

    const string Typicals = "SELECT ticker, session_date, value FROM indicator WHERE name = $name AND session_date >= $from AND value IS NOT NULL;";

    const string Costs = "SELECT ticker, session_date, cost FROM member_reading WHERE cost IS NOT NULL AND session_date >= $from;";

    const string FundCloses = "SELECT session_date, close FROM market_bar WHERE series = $series AND session_date >= $from;";

    const string Earlier = "SELECT leanings FROM judge_review WHERE index_code = $index AND week < $week ORDER BY week DESC LIMIT $weeks;";

    const string Held = "SELECT 1 FROM judge_review WHERE index_code = $index AND week = $week;";

    const string InsertReview = @"
        INSERT INTO judge_review (run_id, index_code, week, closed, figures, leanings, counted, failing, outcome, cause, sentence, prompt, prompt_key, pin, answer, seconds, written_at)
        VALUES ($run_id, $index_code, $week, $closed, $figures, $leanings, $counted, $failing, $outcome, $cause, $sentence, $prompt, $prompt_key, $pin, $answer, $seconds, $written_at);
        SELECT last_insert_rowid();";

    const string InsertAsk = @"
        INSERT INTO judge_review_ask (review_id, index_code, place, kind, made, reading, words, reason, written_at)
        VALUES ($review_id, $index_code, $place, $kind, $made, $reading, $words, $reason, $written_at);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows_written, $model_calls, 0, '0', $detail);";

    // The week a review belongs to: the day the Sunday run writes it.
    public static string WeekOf(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The run: each index not yet reviewed this week worked, the judge asked for those where a leaning counts or a version is
    // failing, and every review written with the run's row.
    public async Task<LocalRunOutcome> RunAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var runId = LocalRun.RunIdFor(started, Kind);
        var week = WeekOf(started);

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            await output.WriteLineAsync($"{Kind}: the night holds the store ({holder}); run it once the night has finished");

            return LocalRun.Ended(Kind, LocalRun.LockHeld, "the night holds the store");
        }

        var worked = new List<Worked>();

        foreach (var index in Indices)
        {
            if (await HeldAsync(index, week, cancellation))
            {
                await output.WriteLineAsync($"{Kind}: the {IdeaGrammar.IndexWords(index)} is reviewed already this week");
                continue;
            }

            worked.Add(await WorkAsync(index, week, cancellation));
        }

        var outcome = await AskAllAsync(worked, cancellation);

        var detail = FormattableString.Invariant($"{worked.Count} of {Indices.Count} indices reviewed, {worked.Count(one => one.Asked)} asked of the judge, {worked.Count(one => one.Outcome == JudgeReview.Written)} written, {worked.Count(one => one.Outcome == JudgeReview.Refused)} refused, {worked.Sum(one => one.Asks.Count)} ask(s) for the next Sunday run");

        await WriteAsync(runId, week, started, worked, outcome, detail, cancellation);
        await output.WriteLineAsync($"{Kind}: {detail}");

        return outcome;
    }

    // The model's time for the review measured over constructed inputs before it joins the Sunday run: each index asked once
    // under the lock and the pin with every leaning counted, a version failing and the most rules, each ask's seconds and the
    // whole printed, and nothing written.
    // see: The Sunday run's added model time is measured before its first run, and a part past its cap waits a week by name
    public async Task<LocalRunOutcome> MeasureAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var worked = Indices.Select(Constructed).ToList();
        var outcome = await AskAllAsync(worked, cancellation, once: true);

        foreach (var one in worked)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured the {IdeaGrammar.IndexWords(one.Index)}: {one.Outcome}{(one.Cause is { } cause ? " (" + cause + ")" : string.Empty)}, {one.Seconds ?? 0:0.0} s"));
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured {worked.Count(one => one.Seconds is not null)} ask(s), the model {worked.Sum(one => one.Seconds ?? 0):0} s, the whole {(clock.UtcNow - started).TotalSeconds:0} s; {outcome.Outcome}"));

        return outcome;
    }

    // A constructed index's review as the longest prompt would give it: the most leanings, each counting, a version failing
    // live, eight facts named and the most rules a measure reads.
    public static Worked Constructed(string index)
    {
        var leanings = JudgeFacts.Placed.Take(JudgeReview.MostLeanings).Select((field, at) => new ReviewLean(field, JudgeReview.LabelOf(field), 8 - at, 3, 60)).ToArray();
        var reasons = JudgeFacts.Placed.Take(8).Select((field, at) => new ReviewReason(field, JudgeReview.LabelOf(field), 40 - at, 30 - at, 0.01 * (at - 4))).ToArray();
        var rules = Enumerable.Range(1, ConstructedRules).Select(made => new ReviewRule(made, "a constructed rule of the picker's own, with three conditions on its readings", 0.12, 400, -0.05, 20)).ToArray();
        var failing = $"its closed picks trail the {IdeaGrammar.IndexWords(index)}'s fund and random picks over the same nights";

        return new Worked(index, new ReviewFigures(60, 24, -0.04, leanings, reasons, rules, failing, ConstructedRules), [.. leanings.Select(lean => new ReviewCount(lean, JudgeReview.Weeks, true))], [.. rules.Select(rule => rule.Made)]);
    }

    // The rule versions a constructed review reads, more than an index has made to date.
    const int ConstructedRules = 6;

    async Task<bool> HeldAsync(string index, string week, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = Held;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$week", week);

        return await command.ExecuteScalarAsync(cancellation) is not null;
    }

    // One index worked from the store: its picks, each with the version that made it; the running record's closed picks walked
    // as its page walks them; each rule version's live closed picks; the failing check on the running version; and the
    // leanings counted against the index's earlier reviews.
    public async Task<Worked> WorkAsync(string index, string week, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var versions = new List<(int Made, string? Rule, IReadOnlyList<double> Tested, DateOnly MadeOn)>();

        await foreach (var row in Read(connection, Versions, [("$index", index)], cancellation))
        {
            versions.Add((row.GetInt32(0), row.IsDBNull(1) ? null : row.GetString(1), row.IsDBNull(2) ? [] : JsonSerializer.Deserialize<double[]>(row.GetString(2)) ?? [], Day(row.GetString(3))));
        }

        var standings = new List<(int Made, string Standing, DateOnly From, int Order)>();
        var order = 0;

        standings.AddRange(versions.Select(version => (version.Made, "paper", version.MadeOn, ++order)));

        await foreach (var row in Read(connection, Events, [("$index", index)], cancellation))
        {
            standings.Add((row.GetInt32(0), row.GetString(1), Day(row.GetString(2)), ++order));
        }

        var picks = new List<(ReviewPick Pick, bool Running)>();

        await foreach (var row in Read(connection, Picks, [("$index", index)], cancellation))
        {
            var night = Day(row.GetString(1));
            var runId = row.GetString(8);
            var standing = row.IsDBNull(9) ? null : row.GetString(9);
            var inRecord = standing is null or "running";
            var made = inRecord ? RunningOn(standings, night) : MadeOfRun(runId);

            picks.Add((new ReviewPick(
                row.GetString(0),
                night,
                row.GetString(2),
                row.GetString(3),
                row.GetInt32(4),
                row.IsDBNull(5) ? null : row.GetDouble(5),
                row.IsDBNull(6) ? [] : row.GetString(6).Split(',', StringSplitOptions.RemoveEmptyEntries),
                row.IsDBNull(7) ? new Dictionary<string, int>(StringComparer.Ordinal) : TenthsOf(row.GetString(7)),
                made)
            {
                BuysFrom = row.IsDBNull(10) || !DateTimeOffset.TryParse(row.GetString(10), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var stored)
                    ? null
                    : Core.Judge.PickerMorning.OpenFor(night, stored, clock.SessionZone),
            }, inRecord));
        }

        var running = picks.Where(one => one.Running).Select(one => one.Pick).ToArray();
        var from = picks.Count == 0 ? (DateOnly?)null : picks.Min(one => one.Pick.Night);
        var counted = new List<ReviewCount>();
        ReviewFigures figures;
        IReadOnlyList<PickerClosedPick<ReviewPick>> closedPicks = [];

        if (from is not { } first)
        {
            figures = JudgeReview.Figures([], [], [.. RulesOf(versions, new Dictionary<int, IReadOnlyList<double>>())], null, null);
        }
        else
        {
            var day = first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var bars = new Dictionary<string, List<(DateOnly Session, double Open, double Close, double Low, double RawClose)>>(StringComparer.Ordinal);

            await foreach (var row in Read(connection, Bars, [("$index", index), ("$from", day)], cancellation))
            {
                var ticker = row.GetString(0);

                if (!bars.TryGetValue(ticker, out var held))
                {
                    bars[ticker] = held = [];
                }

                held.Add((Day(row.GetString(1)), Statistic.FromPrice(Money.FromStorage(row.GetString(2))), Statistic.FromPrice(Money.FromStorage(row.GetString(3))), Statistic.FromPrice(Money.FromStorage(row.GetString(4))), row.IsDBNull(5) ? 0 : Statistic.FromPrice(Money.FromStorage(row.GetString(5)))));
            }

            var members = new Dictionary<DateOnly, List<string>>();

            await foreach (var row in Read(connection, Members, [("$index", index), ("$from", day)], cancellation))
            {
                var night = Day(row.GetString(0));

                if (!members.TryGetValue(night, out var held))
                {
                    members[night] = held = [];
                }

                held.Add(row.GetString(1));
            }

            var table = new Dictionary<DateOnly, List<string>>();

            await foreach (var row in Read(connection, TableMembers, [("$index", index), ("$from", day)], cancellation))
            {
                var night = Day(row.GetString(0));

                if (!table.TryGetValue(night, out var held))
                {
                    table[night] = held = [];
                }

                held.Add(row.GetString(1));
            }

            // A night the reviewer drew for reads its stored draw, so every comparison of the night reads the same members.
            // see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it
            await foreach (var row in Read(connection, StoredDraws, [("$index", index), ("$from", day)], cancellation))
            {
                table[Day(row.GetString(0))] = [.. System.Text.Json.JsonSerializer.Deserialize<string[]>(row.GetString(1)) ?? []];
            }

            var typicals = new Dictionary<(string, DateOnly), double>();

            await foreach (var row in Read(connection, Typicals, [("$name", IndicatorSeries.Atr14), ("$from", day)], cancellation))
            {
                typicals[(row.GetString(0), Day(row.GetString(1)))] = row.GetDouble(2);
            }

            var costs = new Dictionary<(string, DateOnly), double>();

            await foreach (var row in Read(connection, Costs, [("$from", day)], cancellation))
            {
                costs[(row.GetString(0), Day(row.GetString(1)))] = row.GetDouble(2);
            }

            var fund = new Dictionary<DateOnly, decimal>();

            await foreach (var row in Read(connection, FundCloses, [("$series", PaperBooks.Fund(index)), ("$from", day)], cancellation))
            {
                fund[Day(row.GetString(0))] = Money.FromStorage(row.GetString(1));
            }

            // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
            var walker = new PickerWalk(
                bars.ToDictionary(pair => pair.Key, pair => Core.Prices.AsTraded.Rows(pair.Value), StringComparer.Ordinal),
                (ticker, night, buy) => costs.TryGetValue((ticker, night), out var percent) ? Core.Cards.PaperAccount.RoundTripOf(buy, null, null, null, percent, true, null) : null,
                bars.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<double>)Core.Prices.AsTraded.SplitsAfter([.. pair.Value.Select(row => (row.Close, row.RawClose))]), StringComparer.Ordinal),
                deals: await new PaperReads(databaseFile).StockDealsAsync(),
                left: await new PaperReads(databaseFile).LeftAsync(index));

            IReadOnlyList<PickerClosedPick<ReviewPick>> ClosedOf(IEnumerable<ReviewPick> those) => walker.Closed(
                those,
                pick => (pick.Ticker, pick.Night, pick.Hold, pick.Shape, pick.Rank, pick.Typical),
                night => PickerReviewed.Compared(table.TryGetValue(night, out var held) ? held : null, members.TryGetValue(night, out var offered) ? offered : [], index, night),
                (ticker, night) => typicals.TryGetValue((ticker, night), out var move) ? move : null,
                session => fund.TryGetValue(session, out var close) ? close : null,
                pick => pick.BuysFrom);

            var closed = ClosedOf(running);

            closedPicks = closed;
            var runningNow = RunningOn(standings, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime));
            var tested = versions.Where(version => version.Made == runningNow).Select(version => version.Tested).FirstOrDefault();

            // The failing check as the picker's page works it: over the running record's closed picks, against the fund and random
            // picks over the same nights, and the running version's worst stretch from 2005 to 2018 where it runs on a rule.
            // see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
            var failing = PickerVersions.Failing(IdeaGrammar.IndexWords(index), [.. closed.Select(one => one.Result)], MeanOf(closed.Select(one => one.Fund)), MeanOf(closed.Select(one => one.Random)), tested is { Count: > 0 } ? tested : null);
            var byVersion = picks.GroupBy(one => one.Pick.Made).ToDictionary(group => group.Key, group => (IReadOnlyList<double>)[.. ClosedOf(group.Select(one => one.Pick)).Select(one => one.Result)]);

            figures = JudgeReview.Figures(running, closed, [.. RulesOf(versions, byVersion)], failing, runningNow);
        }

        var earlier = new List<IReadOnlyList<string>>();

        await foreach (var row in Read(connection, Earlier, [("$index", index), ("$week", week), ("$weeks", JudgeReview.Weeks - 1)], cancellation))
        {
            earlier.Add(JsonSerializer.Deserialize<string[]>(row.GetString(0)) ?? []);
        }

        counted.AddRange(JudgeReview.Counted(figures.Loses, earlier, figures.Closed));

        return new Worked(index, figures, counted, [.. versions.Where(version => version.Rule is not null).Select(version => version.Made)]) { ClosedPicks = closedPicks };
    }

    static IEnumerable<(int Made, string Words, IReadOnlyList<double> Tested, IReadOnlyList<double> Live)> RulesOf(
        IEnumerable<(int Made, string? Rule, IReadOnlyList<double> Tested, DateOnly MadeOn)> versions,
        IReadOnlyDictionary<int, IReadOnlyList<double>> live) =>
        versions.Where(version => version.Rule is not null && PickerRules.Parse(version.Rule).Rule is not null)
            .Select(version => (version.Made, PickerRules.Parse(version.Rule!).Rule!.Words, version.Tested, live.TryGetValue(version.Made, out var results) ? results : (IReadOnlyList<double>)[]));

    static double? MeanOf(IEnumerable<double?> values) => values.OfType<double>().ToArray() is { Length: > 0 } held ? held.Average() : null;

    // The index's running version on a night: the one whose newest standing from that night or before says so, else the first,
    // made 0.
    public static int RunningOn(IReadOnlyList<(int Made, string Standing, DateOnly From, int Order)> standings, DateOnly night) =>
        standings.Where(one => one.From <= night).OrderBy(one => one.Order).GroupBy(one => one.Made)
            .Select(group => group.Last()).Where(one => one.Standing == "running").OrderByDescending(one => one.Order).Select(one => one.Made).DefaultIfEmpty(0).First();

    // A paper or replaced version's run names the version it ran for after its last hyphen.
    static int MadeOfRun(string runId) =>
        int.TryParse(runId[(runId.LastIndexOf('-') + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var made) ? made : 0;

    static IReadOnlyDictionary<string, int> TenthsOf(string json)
    {
        var tenths = new Dictionary<string, int>(StringComparer.Ordinal);

        if (System.Text.Json.Nodes.JsonNode.Parse(json) is System.Text.Json.Nodes.JsonObject fields && fields[JudgeFacts.TenthsKey] is System.Text.Json.Nodes.JsonObject placed)
        {
            foreach (var (key, value) in placed)
            {
                if (value is System.Text.Json.Nodes.JsonValue number && number.TryGetValue(out int tenth))
                {
                    tenths[key] = tenth;
                }
            }
        }

        return tenths;
    }

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    sealed class PinBroken(string message) : Exception(message);

    ReadingPin? pinned;

    // Every index the judge is asked for under the local lock and the pin, each asked once more where its answer is refused;
    // a failing version's replacement asked by code whatever the answer.
    async Task<LocalRunOutcome> AskAllAsync(List<Worked> worked, CancellationToken cancellation, bool once = false)
    {
        var started = clock.UtcNow;

        for (var at = 0; at < worked.Count; at++)
        {
            worked[at] = worked[at] with { Asks = Replacing(worked[at]) };
        }

        if (!worked.Any(one => one.Asked))
        {
            return new LocalRunOutcome(Kind, LocalRun.Finished, null, 0, 0, LocalRun.NoRefusals, null, null, null, null, null);
        }

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var ready = await LocalRun.ReadyAsync(settings, databaseFile, started, null, cancellation);

        if (ready.Refusal is { } refused)
        {
            return refused with { Kind = Kind };
        }

        var pin = ready.Pin!;
        bool loaded;

        try
        {
            loaded = await feed.PrepareAsync(cancellation);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin };
        }

        pinned = pin;

        try
        {
            for (var at = 0; at < worked.Count; at++)
            {
                if (worked[at].Asked)
                {
                    worked[at] = await AskAsync(pin, worked[at], cancellation, once);
                }
            }

            await feed.ReleaseAsync(loaded, cancellation);

            return new LocalRunOutcome(Kind, LocalRun.Finished, null, 0, worked.Count(one => one.Outcome == JudgeReview.Written), LocalRun.NoRefusals, null, null, pin, ready.Check, ready.HashSeconds);
        }
        catch (PinBroken broken)
        {
            await feed.ReleaseAsync(loaded, cancellation);

            return LocalRun.Ended(Kind, LocalRun.PinRefused, broken.Message) with { Pin = pin };
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin };
        }
    }

    // A failing running version's replacement, asked by code with "failing live" as its reason.
    static IReadOnlyList<ReviewAsk> Replacing(Worked one) =>
        one.Figures.Failing is { } failing ? [JudgeReview.AskOf(JudgeReview.Replacement, one.Figures.FailingMade, null, failing)] : [];

    async Task<Worked> AskAsync(ReadingPin pin, Worked one, CancellationToken cancellation, bool once = false)
    {
        var indexName = IdeaGrammar.IndexWords(one.Index);
        var prompt = JudgeReview.For(indexName, one.Figures, one.Counts);
        var counted = one.Counts.Where(count => count.Counts).Select(count => count.Lean.Field).ToArray();
        var result = one with { Prompt = prompt };

        for (var again = 0; again <= (once ? 0 : ReadingSettings.AskedAgain); again++)
        {
            ReadingReply reply;

            try
            {
                reply = await feed.AskAsync(new ReadingRequest(pin.Model, JudgeReview.Instruction, prompt, pin.Seed, JudgeReview.AnswerTokens, JudgeReview.Schema(counted, one.Versions)), cancellation);
            }
            catch (ReadingRefused refused)
            {
                return result with { Outcome = JudgeReview.Refused, Cause = refused.Cause };
            }

            if (ReadingPins.AnswerDiffers(pin, reply.Model) is { } part)
            {
                throw new PinBroken($"an answer came from {part} the pin does not name: {reply.Model ?? "no model"} on {reply.RuntimeName ?? "no runtime"} {reply.RuntimeVersion}");
            }

            var read = JudgeReview.Read(reply.Content, reply.FinishReason, counted, one.Versions);

            result = result with { Answer = reply.Content, Seconds = reply.Seconds };

            if (read.Cause is null)
            {
                var leaning = one.Counts.ToDictionary(count => count.Lean.Field, count => count.Lean, StringComparer.Ordinal);

                return result with
                {
                    Outcome = JudgeReview.Written,
                    Cause = null,
                    Sentence = read.Sentence,
                    Asks = [.. one.Asks, .. read.Asks.Select(ask => JudgeReview.AskOf(ask.Kind, ask.Made, leaning[ask.Reading]))],
                };
            }

            result = result with { Outcome = JudgeReview.Refused, Cause = read.Cause };
        }

        return result;
    }

    // Each review with its asks and the run's row, written in one transaction.
    async Task WriteAsync(string runId, string week, DateTimeOffset started, IReadOnlyList<Worked> worked, LocalRunOutcome outcome, string detail, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var rows = 0;

        foreach (var one in worked)
        {
            long reviewId;

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = InsertReview;
                command.Parameters.AddWithValue("$run_id", runId);
                command.Parameters.AddWithValue("$index_code", one.Index);
                command.Parameters.AddWithValue("$week", week);
                command.Parameters.AddWithValue("$closed", one.Figures.Closed);
                command.Parameters.AddWithValue("$figures", JsonSerializer.Serialize(one.Figures));
                command.Parameters.AddWithValue("$leanings", JsonSerializer.Serialize(one.Figures.Loses.Select(JudgeReview.KeyOf)));
                command.Parameters.AddWithValue("$counted", JsonSerializer.Serialize(one.Counts.Select(count => new ReviewCounted(count.Lean.Field, count.Weeks, count.Counts))));
                command.Parameters.AddWithValue("$failing", (object?)one.Figures.Failing ?? DBNull.Value);
                command.Parameters.AddWithValue("$outcome", one.Outcome);
                command.Parameters.AddWithValue("$cause", (object?)one.Cause ?? DBNull.Value);
                command.Parameters.AddWithValue("$sentence", (object?)one.Sentence ?? DBNull.Value);
                command.Parameters.AddWithValue("$prompt", (object?)one.Prompt ?? DBNull.Value);
                command.Parameters.AddWithValue("$prompt_key", one.Prompt is { } prompt ? JudgeReview.Key(prompt) : DBNull.Value);
                command.Parameters.AddWithValue("$pin", one.Prompt is not null && pinned is { } pin ? pin.Id : DBNull.Value);
                command.Parameters.AddWithValue("$answer", (object?)one.Answer ?? DBNull.Value);
                command.Parameters.AddWithValue("$seconds", (object?)one.Seconds ?? DBNull.Value);
                command.Parameters.AddWithValue("$written_at", at);
                reviewId = (long)(await command.ExecuteScalarAsync(cancellation))!;
                rows++;
            }

            var place = 0;

            foreach (var ask in one.Asks)
            {
                await using var command = connection.CreateCommand();

                command.Transaction = transaction;
                command.CommandText = InsertAsk;
                command.Parameters.AddWithValue("$review_id", reviewId);
                command.Parameters.AddWithValue("$index_code", one.Index);
                command.Parameters.AddWithValue("$place", ++place);
                command.Parameters.AddWithValue("$kind", ask.Kind);
                command.Parameters.AddWithValue("$made", (object?)ask.Made ?? DBNull.Value);
                command.Parameters.AddWithValue("$reading", (object?)ask.Reading ?? DBNull.Value);
                command.Parameters.AddWithValue("$words", ask.Words);
                command.Parameters.AddWithValue("$reason", ask.Reason);
                command.Parameters.AddWithValue("$written_at", at);
                await command.ExecuteNonQueryAsync(cancellation);
                rows++;
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = AppendRun;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$stage", Stage);
            command.Parameters.AddWithValue("$started_at", started.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$ended_at", clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$outcome", outcome.Outcome == LocalRun.Finished ? "ok" : "failed");
            command.Parameters.AddWithValue("$rows_written", rows);
            command.Parameters.AddWithValue("$model_calls", worked.Count(one => one.Seconds is not null));
            command.Parameters.AddWithValue("$detail", detail);
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }

    static async IAsyncEnumerable<SqliteDataReader> Read(SqliteConnection connection, string sql, IReadOnlyList<(string Name, object Value)> parameters, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            yield return reader;
        }
    }
}
