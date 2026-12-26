using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.Research;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// An idea of the week as the researcher placed it: its setup and index, its rank in its answer, none for one that waited
// from an earlier week, its line and sentence, and whether it is tested this week, held already or waiting.
public sealed record ResearchChoice(string Index, string Family, int Rank, string Line, string Reason, string Outcome)
{
    // Whether the operator confirmed it in the idea box, which the tester writes under the box as its source.
    public bool Boxed { get; init; }
}

// The researcher, the local run's weekly form. For each setup the grammar's events name on each index it builds the rule's
// failure list, over its own closed picks of the early years and of the nights since the rules restarted, the tenths those
// of the event's setups over the early years; puts it to the local model under the local run's pin and lock with the ideas
// the notebook holds for the setup, each with its early edge and its later verdict as one word; and reads each answer's
// closed choices into a line, an answer that cannot be read asked once more first. A run whose model gives no answer at all
// is asked once more whole, and then counted as failed. The week's lines, those that waited from earlier weeks first and
// then each answer's strongest, at most ten and none the notebook holds, go to the one tester as one run, which stops
// starting a line once the run's cap has passed; the rest wait for next week. Its failure lists, its ideas and their
// outcomes are written with its row on the run log.
// see: The researcher reads each rule's failure list over the early years and the nights since the restart, and the later years as one word
// see: The Sunday run's added model time is measured before its first run, and a part past its cap waits a week by name
public sealed partial class Researcher(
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
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.Notebook, Touch.Read),
            new StoreTouch(Store.Review, Touch.Read),
            new StoreTouch(Store.FamilyTrade, Touch.Read),
            new StoreTouch(Store.IndexFamilyTrade, Touch.Read),
            new StoreTouch(Store.DipTrade, Touch.Read),
            new StoreTouch(Store.ResearchAsk, Touch.Read | Touch.Insert),
            new StoreTouch(Store.ResearchFailure, Touch.Insert),
            new StoreTouch(Store.ResearchIdea, Touch.Read | Touch.Insert),
            new StoreTouch(Store.IdeaBoxAnswer, Touch.Read),
            new StoreTouch(Store.IdeaBoxConfirm, Touch.Read),
            .. Judge.PickerWins.Reads.Where(touch => touch.Store is not (Store.Review or Store.FamilyTrade or Store.ReadingPin)),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: [Feed.LocalModel]);

    public const string Kind = "research";

    public const string Stage = "research";

    // The most lines a week's run tests, and the hours after which it starts no more.
    public const int TestsAWeek = 10;

    public const int CapHours = 8;

    public const string Answered = "answered";
    public const string Refused = "refused";

    // What became of an idea: tested this week, held already by the notebook, or waiting for next week.
    public const string Tested = "tested";
    public const string Held = "held";
    public const string Waiting = "waiting";

    // The populations a failure list reads.
    public const string Early = "early";
    public const string Live = "live";

    static readonly IReadOnlyList<string> Indices = ["GSPC", "MID", "SML"];

    // The setups asked for: the grammar's events less a strategy the operator stopped, whose ideas already waiting are tested no
    // more.
    static IReadOnlyList<string> Setups => Core.Candidates.StoppedStrategies.Running(IdeaGrammar.Families);

    readonly Func<TimeSpan, CancellationToken, Task> wait = pause ?? ((span, token) => Task.Delay(span, token));

    // One setup on one index asked: its input, its prompt and each round's outcome.
    sealed record Asked(ResearchInput Input, string Prompt, int Round, int Ask, string Outcome, string? Cause, string? Answer, double? Seconds, ResearchIdea? Idea, bool None)
    {
        public IReadOnlyList<ResearchIdea> Ideas => Idea is { } idea ? [idea] : [];
    }

    sealed class PinBroken(string message) : Exception(message);

    const string LongSql = "SELECT picked, edge, 0{0} FROM long_setup WHERE index_code = $index AND family = $family AND live_pass = 1 AND session_date <= $through;";

    const string LiveSql = "SELECT edge{0} FROM setup WHERE index_code = $index AND family = $family AND picked = 1 AND settled = 1 AND edge IS NOT NULL AND session_date >= $from;";

    const string NotedSql = "SELECT line, early_edge, verdict FROM notebook WHERE index_code = $index AND family = $family AND line IS NOT NULL ORDER BY id;";

    const string HeldSql = "SELECT DISTINCT line FROM notebook WHERE line IS NOT NULL;";

    // The ideas earlier weeks left waiting, oldest first; one the notebook has tested since is passed over as held.
    const string WaitingSql = $"SELECT line, reason, index_code, family FROM research_idea WHERE outcome = 'waiting' AND family <> '{BookGrammar.Family}' ORDER BY written_at, index_code, family, rank;";

    // From 24.39 the lines the operator confirmed in the idea box, oldest first, each with what the model understood.
    const string BoxedSql = @"
        SELECT c.line, COALESCE((SELECT a.reason FROM idea_box_answer a WHERE a.press_id = c.press_id AND a.line = c.line ORDER BY a.attempt DESC LIMIT 1), 'the operator''s idea')
        FROM idea_box_confirm c ORDER BY c.confirmed_at, c.press_id;";

    const string InsertAsk = @"
        INSERT INTO research_ask (run_id, index_code, family, round, ask, prompt_key, pin, version, prompt, outcome, cause, answer, seconds, asked_at)
        VALUES ($run_id, $index_code, $family, $round, $ask, $prompt_key, $pin, $version, $prompt, $outcome, $cause, $answer, $seconds, $asked_at);";

    const string InsertFailure = @"
        INSERT INTO research_failure (run_id, index_code, family, population, reading, highest, picks, losers, in_band, losers_in_band)
        VALUES ($run_id, $index_code, $family, $population, $reading, $highest, $picks, $losers, $in_band, $losers_in_band);";

    const string InsertIdea = @"
        INSERT INTO research_idea (run_id, index_code, family, rank, line, reason, outcome, notebook_id, written_at)
        VALUES ($run_id, $index_code, $family, $rank, $line, $reason, $outcome, $notebook_id, $written_at);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows_written, $model_calls, 0, '0', $detail);";

    // The week's run: its failure lists, its asks, its ideas tested by the one tester, and its row.
    public async Task<LocalRunOutcome> RunAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var runId = LocalRun.RunIdFor(started, Kind);

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            await output.WriteLineAsync($"{Kind}: the night holds the store ({holder}); run it once the night has finished");

            return LocalRun.Ended(Kind, LocalRun.LockHeld, "the night holds the store");
        }

        // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
        await using var running = ResearchRunning.Hold(dataRoot);

        var inputs = new List<ResearchInput>();

        foreach (var index in Indices)
        {
            foreach (var family in Setups)
            {
                inputs.Add(await InputAsync(index, family, cancellation));
            }
        }

        var bookInputs = new List<BookResearchInput>();

        foreach (var index in Indices)
        {
            bookInputs.Add(await BookInputAsync(index, cancellation));
        }

        var (outcome, asked, booksAsked) = await AskAllAsync(inputs, bookInputs, runId, 1, cancellation);

        // A run the model gave no answer at all is asked once more whole, and then counted.
        if (!asked.Any(one => one.Outcome == Answered) && !booksAsked.Any(one => one.Outcome == Answered))
        {
            await output.WriteLineAsync($"{Kind}: no answer on the first asking ({outcome.Outcome}), asked once more");

            var (again, more, moreBooks) = await AskAllAsync(inputs, bookInputs, runId, 2, cancellation);

            outcome = again;
            asked = [.. asked, .. more];
            booksAsked = [.. booksAsked, .. moreBooks];
        }

        // Each setup answered on the round it last answered, its ideas in the order its asks gave them.
        var answered = asked.Where(one => one.Outcome == Answered)
            .GroupBy(one => (one.Input.Index, one.Input.Family))
            .Select(group => (group.Key.Index, group.Key.Family, Ideas: (IReadOnlyList<ResearchIdea>)[.. group.Where(one => one.Round == group.Max(last => last.Round)).OrderBy(one => one.Ask).SelectMany(one => one.Ideas).DistinctBy(idea => idea.Line.Canonical)]))
            .ToArray();
        var booksAnswered = booksAsked.Where(one => one.Outcome == Answered).ToArray();
        var failed = answered.Length == 0 && booksAnswered.Length == 0;
        var held = await HeldAsync(cancellation);
        var books = ChooseBooks(await WaitingBooksAsync(cancellation), [.. booksAnswered.Where(one => one.Idea is not null).Select(one => (one.Input.Index, one.Idea!))], held);

        var ideas = Choose(await WaitingAsync(cancellation), answered, held, TestsAWeek, await BoxedAsync(cancellation));
        var chosen = ideas.Where(one => one.Outcome == Tested).Select(one => one.Line).ToArray();
        var sources = ideas.Where(one => one.Boxed).ToDictionary(one => one.Line, _ => IdeaBoxSource, StringComparer.Ordinal);

        // An idea resting on the picker's winning picks no rule found is entered as built on them, naming their index, and tested
        // on that index's family alone, as every idea of the setup is.
        // see: The researcher reads the picker's winning picks no rule found as a source of ideas for that index's rules
        var keyed = inputs.ToDictionary(input => (input.Index, input.Family));
        var builtOn = ideas
            .Where(one => one.Outcome == Tested && !one.Boxed && keyed.TryGetValue((one.Index, one.Family), out var input) && IdeaGrammar.Parse(one.Line).Line is { } parsed && ResearchPrompt.RestsOnPickerWins(parsed, input))
            .GroupBy(one => one.Line, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => ResearchPrompt.PickerWinsBuiltOn(group.First().Index), StringComparer.Ordinal);

        var written = new Dictionary<string, long>(StringComparer.Ordinal);
        var unstarted = new HashSet<string>(StringComparer.Ordinal);
        var testsStarted = clock.UtcNow;

        // The books walked first, so the rule ideas and the books are read in one step-down.
        // see: The researcher asks for one book idea an index a week from the books' failure lists, tested beside the ten rule ideas
        var bookRun = new BookTestRun(clock, databaseFile, dataRoot, output);
        var bookLines = books.Where(one => one.Outcome == Tested).Select(one => BookGrammar.Parse(one.Line).Line).OfType<BookLine>().ToArray();
        var booksWalked = await bookRun.WalkAsync(bookLines, cancellation, started.AddHours(CapHours));
        IReadOnlyList<IdeaFigures> beside = [];

        if (chosen.Length > 0)
        {
            var tester = new IdeaTestRun(clock, databaseFile, dataRoot, output);

            await tester.RunAsync(chosen, "the researcher", cancellation, started.AddHours(CapHours), sources, builtOn: builtOn, alongside: [.. booksWalked.Select(one => one.Figures)]);

            foreach (var (line, row) in tester.Written)
            {
                written[line] = row;
            }

            unstarted.UnionWith(tester.Unstarted);
            beside = tester.Figures;
        }

        foreach (var one in await bookRun.WriteAsync(booksWalked, "the researcher", beside, cancellation))
        {
            written[one.Line.Canonical] = one.Id;
        }

        unstarted.UnionWith(bookLines.Select(one => one.Canonical).Except(booksWalked.Select(one => one.Line.Canonical), StringComparer.Ordinal));

        var testSeconds = (clock.UtcNow - testsStarted).TotalSeconds;

        ResearchChoice Placed(ResearchChoice one) => one.Outcome == Tested && unstarted.Contains(one.Line) ? one with { Outcome = Waiting } : one;

        ResearchChoice[] final = [.. ideas.Select(Placed)], finalBooks = [.. books.Select(Placed)];
        var modelSeconds = asked.Sum(one => one.Seconds ?? 0) + booksAsked.Sum(one => one.Seconds ?? 0);
        var detail = failed
            ? FormattableString.Invariant($"failed: no answer from the model on either asking ({outcome.Outcome}{(outcome.Why is { } why ? ": " + why : string.Empty)}); the week counted as failed")
            : FormattableString.Invariant($"{answered.Length} of {inputs.Count} setups answered, {final.Count(one => one.Outcome == Tested)} idea(s) tested, {final.Count(one => one.Outcome == Waiting)} waiting, {final.Count(one => one.Outcome == Held)} the notebook held; {booksAnswered.Length} of {bookInputs.Count} indices' books answered, {finalBooks.Count(one => one.Outcome == Tested)} book(s) tested; the model {modelSeconds:0} s, the tests {testSeconds:0} s");

        await WriteAsync(runId, started, inputs, bookInputs, asked.Count + booksAsked.Count, [.. final, .. finalBooks], failed ? "failed" : "ok", detail, written, cancellation);
        await output.WriteLineAsync($"{Kind}: {detail}");

        return outcome;
    }

    // The week's lines: those earlier weeks left waiting first, oldest first, then each answer's ideas by their rank across
    // the setups, so every setup's strongest comes before any setup's second; at most the cap tested and the rest waiting, a
    // line the notebook holds or the week has already passed over as held.
    // From 24.39 the lines the operator confirmed in the idea box and the notebook does not hold come before every other,
    // oldest first.
    // see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm
    public static IReadOnlyList<ResearchChoice> Choose(
        IReadOnlyList<(string Line, string Reason, string Index, string Family)> waiting,
        IReadOnlyList<(string Index, string Family, IReadOnlyList<ResearchIdea> Ideas)> answered,
        IReadOnlySet<string> held,
        int cap,
        IReadOnlyList<(string Line, string Reason, string Index, string Family)>? boxed = null)
    {
        var ideas = new List<ResearchChoice>();
        var tested = 0;

        foreach (var (line, reason, index, family) in boxed ?? [])
        {
            if (!held.Contains(line) && ideas.All(earlier => earlier.Line != line))
            {
                var take = tested < cap;

                ideas.Add(new ResearchChoice(index, family, 0, line, reason, take ? Tested : Waiting) { Boxed = true });
                tested += take ? 1 : 0;
            }
        }

        void Place(string index, string family, int rank, string line, string reason, bool fromAnswer)
        {
            if (held.Contains(line) || ideas.Any(earlier => earlier.Line == line))
            {
                if (fromAnswer)
                {
                    ideas.Add(new ResearchChoice(index, family, rank, line, reason, Held));
                }

                return;
            }

            var take = tested < cap;

            ideas.Add(new ResearchChoice(index, family, rank, line, reason, take ? Tested : Waiting));
            tested += take ? 1 : 0;
        }

        foreach (var (line, reason, index, family) in waiting)
        {
            Place(index, family, 0, line, reason, fromAnswer: false);
        }

        for (var rank = 1; rank <= ResearchPrompt.MostIdeas; rank++)
        {
            foreach (var (index, family, given) in answered.Where(one => one.Ideas.Count >= rank))
            {
                Place(index, family, rank, given[rank - 1].Line.Canonical, given[rank - 1].Reason, fromAnswer: true);
            }
        }

        return ideas;
    }

    // The model's time for a week's asks measured over constructed inputs, before the run's first week: each setup on each
    // index asked once under the lock and the pin with a failure list of the most rows and ten ideas the notebook holds, each
    // ask's seconds and the whole printed, and nothing written.
    // see: The Sunday run's added model time is measured before its first run, and a part past its cap waits a week by name
    public async Task<LocalRunOutcome> MeasureAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var inputs = Indices.SelectMany(index => Setups.Select(family => Constructed(index, family))).ToArray();
        var books = Indices.Select(ConstructedBooks).ToArray();
        var started = clock.UtcNow;
        var (outcome, asked, booksAsked) = await AskAllAsync(inputs, books, string.Empty, 1, cancellation, write: false);

        foreach (var one in booksAsked)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured the books on {IdeaGrammar.IndexWords(one.Input.Index)}: {one.Outcome}{(one.Cause is { } cause ? " (" + cause + ")" : string.Empty)}, {one.Seconds ?? 0:0.0} s{(one.Idea is { } idea ? ": " + idea.Line.Canonical : string.Empty)}"));

            if (one.Outcome == Refused && one.Answer is { } answer)
            {
                await output.WriteLineAsync($"{Kind}: its answer as sent: {answer}");
            }
        }

        foreach (var one in asked)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured {one.Input.Family} on {IdeaGrammar.IndexWords(one.Input.Index)}: {one.Outcome}{(one.Cause is { } cause ? " (" + cause + ")" : string.Empty)}, {one.Seconds ?? 0:0.0} s, {one.Ideas.Count} idea(s)"));

            if (one.Outcome == Refused && one.Answer is { } answer)
            {
                await output.WriteLineAsync($"{Kind}: its answer as sent: {answer}");
            }
        }

        var seconds = asked.Sum(one => one.Seconds ?? 0) + booksAsked.Sum(one => one.Seconds ?? 0);

        await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured {asked.Count} ask(s) over {inputs.Length} setups, {asked.Count(one => one.Outcome == Answered)} answered, and {booksAsked.Count} for the indices' books, {booksAsked.Count(one => one.Outcome == Answered)} answered, the model {seconds:0} s, the whole {(clock.UtcNow - started).TotalSeconds:0} s; {outcome.Outcome}{(outcome.Why is { } why ? ": " + why : string.Empty)}"));

        return outcome;
    }

    // A constructed setup's input as a week of the store's full lists would give it: the most rows of failures over the early
    // years, none yet over the live nights, and ten ideas held.
    public static ResearchInput Constructed(string index, string family) =>
        new(
            family,
            index,
            [.. IdeaGrammar.Readings.Take(FailureList.MostRows).Select((reading, at) => new FailureRow(reading, at % 2 == 1, 4000, 1800, 1200, 700 - (at * 20)))],
            4000,
            1800,
            [],
            12,
            6,
            [.. Enumerable.Range(1, 10).Select(at => new ResearchNoted(
                ResearchPrompt.LineOf(family, index, [(IdeaGrammar.Readings[at], 4, 10)], "next open", 0, IdeaGrammar.StopDays[at % IdeaGrammar.StopDays.Count], IdeaGrammar.Whole, 2, IdeaGrammar.Readings[0], true),
                0.01 * at,
                at % 3 == 0 ? IdeaTester.NearMiss : IdeaTester.Failed))]);

    // One setup on one index as the researcher reads it: the event's setups of the early years for the tenths, the rule's
    // own closed picks of the early years and of the nights since the restart, and the ideas the notebook holds for it.
    public async Task<ResearchInput> InputAsync(string index, string family, CancellationToken cancellation = default)
    {
        var readings = IdeaGrammar.Readings;
        var columns = string.Concat(readings.Select(reading => ", " + reading));
        var values = readings.Select(_ => new List<double>()).ToArray();
        var early = new List<FailurePick>();
        var live = new List<FailurePick>();
        var noted = new List<ResearchNoted>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        Dictionary<string, double> Readings(SqliteDataReader reader, int from)
        {
            var held = new Dictionary<string, double>(StringComparer.Ordinal);

            for (var at = 0; at < readings.Count; at++)
            {
                if (!reader.IsDBNull(from + at))
                {
                    held[readings[at]] = reader.GetDouble(from + at);
                }
            }

            return held;
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = string.Format(CultureInfo.InvariantCulture, LongSql, columns);
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);
            command.Parameters.AddWithValue("$through", FormattableString.Invariant($"{IdeaTester.EarlyThrough}-12-31"));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                for (var at = 0; at < readings.Count; at++)
                {
                    if (!reader.IsDBNull(3 + at))
                    {
                        values[at].Add(reader.GetDouble(3 + at));
                    }
                }

                if (!reader.IsDBNull(0) && reader.GetInt64(0) == 1 && !reader.IsDBNull(1))
                {
                    early.Add(new FailurePick(reader.GetDouble(1), Readings(reader, 3)));
                }
            }
        }

        var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal);

        for (var at = 0; at < readings.Count; at++)
        {
            if (IdeaGrammar.CutsOf(values[at]) is { } held)
            {
                cuts[readings[at]] = held;
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = string.Format(CultureInfo.InvariantCulture, LiveSql, columns);
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);
            command.Parameters.AddWithValue("$from", RuleFreezeDates.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                live.Add(new FailurePick(reader.GetDouble(0), Readings(reader, 1)));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NotedSql;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                noted.Add(new ResearchNoted(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetDouble(1), reader.GetString(2)));
            }
        }

        // Where the rule falls short of what history expected: its reviewed picks that closed, the past cases' mean
        // beside what each pick made after its cost.
        // see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way
        var reviewed = new List<(double Expected, double Real)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = ReviewedSql;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                reviewed.Add((reader.GetDouble(0), reader.GetDouble(1)));
            }
        }

        return new ResearchInput(
            family,
            index,
            FailureList.Of(early, cuts),
            early.Count,
            early.Count(pick => pick.Edge <= 0),
            FailureList.Of(live, cuts),
            live.Count,
            live.Count(pick => pick.Edge <= 0),
            noted)
        {
            Shortfall = reviewed.Count == 0 ? null : (reviewed.Count, reviewed.Average(one => one.Expected), reviewed.Average(one => one.Real)),
            PickerWins = (await WinsAsync(index, cancellation)).Wins,
            PickerWinTenths = (await WinsAsync(index, cancellation)).Tenths,
        };
    }

    readonly Dictionary<string, (int Wins, IReadOnlyList<(string Reading, int Middle, int Picks)> Tenths)> wins = new(StringComparer.Ordinal);

    // The AI stock picker's winning picks no rule found on the index, read once a run.
    // see: The researcher reads the picker's winning picks no rule found as a source of ideas for that index's rules
    async Task<(int Wins, IReadOnlyList<(string Reading, int Middle, int Picks)> Tenths)> WinsAsync(string index, CancellationToken cancellation)
    {
        if (!wins.TryGetValue(index, out var read))
        {
            wins[index] = read = await Judge.PickerWins.ReadAsync(new Judge.JudgeReviewDesk(feed, settings, clock, databaseFile, dataRoot, pause), databaseFile, index, clock.UtcNow, cancellation);
        }

        return read;
    }

    // A rule's reviewed picks on an index that closed: what history expected of each, by its newest pass, and what it made
    // after its cost.
    const string ReviewedSql = @"
        SELECT r.mean, t.result - COALESCE(t.cost, 0) FROM review r
        JOIN (
            SELECT 'GSPC' AS index_code, family, ticker, session_date, result, cost FROM family_trade
            UNION ALL SELECT index_code, family, ticker, session_date, result, cost FROM index_family_trade
            UNION ALL SELECT index_code, 'dip', ticker, session_date, result, cost FROM dip_trade) t
            ON t.index_code = r.index_code AND t.family = r.family AND t.ticker = r.ticker AND t.session_date = r.night
        WHERE r.kind = 'pick' AND r.index_code = $index AND r.family = $family AND r.mean IS NOT NULL AND t.result IS NOT NULL
          AND r.pass = (SELECT MAX(newest.pass) FROM review newest WHERE newest.night = r.night AND newest.index_code = r.index_code AND newest.family = r.family AND newest.kind = r.kind AND newest.ticker = r.ticker)
        ORDER BY r.night, r.ticker;";

    // Every setup's prompt asked once under the local lock and the pin, each answer that cannot be read asked once more.
    async Task<(LocalRunOutcome Outcome, List<Asked> Asked, List<BookAsked> Books)> AskAllAsync(IReadOnlyList<ResearchInput> inputs, IReadOnlyList<BookResearchInput> books, string runId, int round, CancellationToken cancellation, bool write = true)
    {
        var started = clock.UtcNow;
        var asked = new List<Asked>();
        var booksAsked = new List<BookAsked>();

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var ready = await LocalRun.ReadyAsync(settings, databaseFile, started, null, cancellation);

        if (ready.Refusal is { } refused)
        {
            return (refused with { Kind = Kind }, asked, booksAsked);
        }

        var pin = ready.Pin!;
        bool loaded;

        try
        {
            loaded = await feed.PrepareAsync(cancellation);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return (LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin }, asked, booksAsked);
        }

        LocalRunOutcome outcome;

        try
        {
            // Each setup asked for up to three ideas, each ask shown the lines given before it, stopping at an answer of no
            // idea, at one refused and at a line given already.
            foreach (var input in inputs)
            {
                var given = new List<string>();

                for (var ask = 1; ask <= ResearchPrompt.MostIdeas; ask++)
                {
                    var one = await AskAsync(pin, input, round, ask, given, cancellation);

                    asked.Add(one);

                    if (one.Idea is not { } idea || given.Contains(idea.Line.Canonical))
                    {
                        break;
                    }

                    given.Add(idea.Line.Canonical);
                }
            }

            // Then each index once for a book idea.
            foreach (var input in books)
            {
                booksAsked.Add(await AskBooksAsync(pin, input, round, cancellation));
            }

            await feed.ReleaseAsync(loaded, cancellation);
            outcome = new LocalRunOutcome(Kind, LocalRun.Finished, null, 0, asked.Count(one => one.Outcome == Answered) + booksAsked.Count(one => one.Outcome == Answered), LocalRun.NoRefusals, null, null, pin, ready.Check, ready.HashSeconds);
        }
        catch (PinBroken broken)
        {
            await feed.ReleaseAsync(loaded, cancellation);
            outcome = LocalRun.Ended(Kind, LocalRun.PinRefused, broken.Message) with { Pin = pin };
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            outcome = LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin };
        }

        if (write)
        {
            await WriteAsksAsync(
                runId,
                pin,
                [
                    .. asked.Select(one => (one.Input.Index, one.Input.Family, one.Round, one.Ask, ResearchPrompt.Key(one.Prompt), ResearchPrompt.Version, one.Prompt, one.Outcome, one.Cause, one.Answer, one.Seconds)),
                    .. booksAsked.Select(one => (one.Input.Index, BookGrammar.Family, one.Round, 1, BookPrompt.Key(one.Prompt), BookPrompt.Version, one.Prompt, one.Outcome, one.Cause, one.Answer, one.Seconds)),
                ],
                cancellation);
        }

        return (outcome, asked, booksAsked);
    }

    async Task<Asked> AskAsync(ReadingPin pin, ResearchInput input, int round, int ask, IReadOnlyList<string> given, CancellationToken cancellation)
    {
        var prompt = ResearchPrompt.For(input, given);
        Asked? last = null;

        for (var again = 0; again <= ReadingSettings.AskedAgain; again++)
        {
            ReadingReply reply;

            try
            {
                reply = await feed.AskAsync(new ReadingRequest(pin.Model, ResearchPrompt.Instruction, prompt, pin.Seed, ResearchPrompt.AnswerTokens, ResearchPrompt.Schema()), cancellation);
            }
            catch (ReadingRefused refused)
            {
                return new Asked(input, prompt, round, ask, Refused, refused.Cause, null, null, null, false);
            }

            if (ReadingPins.AnswerDiffers(pin, reply.Model) is { } part)
            {
                throw new PinBroken($"an answer came from {part} the pin does not name: {reply.Model ?? "no model"} on {reply.RuntimeName ?? "no runtime"} {reply.RuntimeVersion}");
            }

            var read = ResearchPrompt.Read(reply.Content, reply.FinishReason, input.Family, input.Index);

            last = read.Cause is null
                ? new Asked(input, prompt, round, ask, Answered, null, reply.Content, reply.Seconds, read.Idea, read.None)
                : new Asked(input, prompt, round, ask, Refused, read.Cause, reply.Content, reply.Seconds, null, false);

            if (read.Cause is null)
            {
                return last;
            }
        }

        return last!;
    }

    async Task<HashSet<string>> HeldAsync(CancellationToken cancellation)
    {
        var held = new HashSet<string>(StringComparer.Ordinal);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = HeldSql;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            held.Add(reader.GetString(0));
        }

        return held;
    }

    // The source a confirmed line of the idea box is tested and written under.
    public const string IdeaBoxSource = "the idea box";

    // The idea box's confirmed lines the grammar still reads, each with its setup and index from its line.
    public async Task<List<(string Line, string Reason, string Index, string Family)>> BoxedAsync(CancellationToken cancellation = default)
    {
        var boxed = new List<(string, string, string, string)>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = BoxedSql;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (IdeaGrammar.Parse(reader.GetString(0)).Line is { } line && !Core.Candidates.StoppedStrategies.Is(line.Family))
            {
                boxed.Add((line.Canonical, reader.GetString(1), line.Index, line.Family));
            }
        }

        return boxed;
    }

    // The lines earlier weeks left waiting, oldest first.
    public async Task<List<(string Line, string Reason, string Index, string Family)>> WaitingAsync(CancellationToken cancellation = default)
    {
        var waiting = new List<(string, string, string, string)>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = WaitingSql;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (!Core.Candidates.StoppedStrategies.Is(reader.GetString(3)))
            {
                waiting.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
            }
        }

        return waiting;
    }

    // The asks of one round, written with the drain's lock held as they are made, so a run that ends later keeps them.
    async Task WriteAsksAsync(string runId, ReadingPin pin, IReadOnlyList<(string Index, string Family, int Round, int Ask, string Key, string Version, string Prompt, string Outcome, string? Cause, string? Answer, double? Seconds)> asked, CancellationToken cancellation)
    {
        using (await DrainLock.AcquireAsync(dataRoot, () => wait(LocalRun.Poll, cancellation), cancellation))
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = connection.BeginTransaction();
            var askedAt = Instant(clock.UtcNow);

            foreach (var one in asked)
            {
                await using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = InsertAsk;
                insert.Parameters.AddWithValue("$run_id", runId);
                insert.Parameters.AddWithValue("$index_code", one.Index);
                insert.Parameters.AddWithValue("$family", one.Family);
                insert.Parameters.AddWithValue("$round", one.Round);
                insert.Parameters.AddWithValue("$ask", one.Ask);
                insert.Parameters.AddWithValue("$prompt_key", one.Key);
                insert.Parameters.AddWithValue("$pin", pin.Id);
                insert.Parameters.AddWithValue("$version", one.Version);
                insert.Parameters.AddWithValue("$prompt", one.Prompt);
                insert.Parameters.AddWithValue("$outcome", one.Outcome);
                insert.Parameters.AddWithValue("$cause", (object?)one.Cause ?? DBNull.Value);
                insert.Parameters.AddWithValue("$answer", (object?)one.Answer ?? DBNull.Value);
                insert.Parameters.AddWithValue("$seconds", (object?)one.Seconds ?? DBNull.Value);
                insert.Parameters.AddWithValue("$asked_at", askedAt);
                await insert.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
        }
    }

    // The failure lists, the ideas and the run's row, written in one transaction with the drain's lock held.
    async Task WriteAsync(
        string runId,
        DateTimeOffset started,
        IReadOnlyList<ResearchInput> inputs,
        IReadOnlyList<BookResearchInput> books,
        int asks,
        IReadOnlyList<ResearchChoice> ideas,
        string runOutcome,
        string detail,
        IReadOnlyDictionary<string, long> written,
        CancellationToken cancellation)
    {
        using (await DrainLock.AcquireAsync(dataRoot, () => wait(LocalRun.Poll, cancellation), cancellation))
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = connection.BeginTransaction();
            var at = Instant(clock.UtcNow);
            var rows = 0;

            foreach (var input in inputs.Select(one => (one.Index, one.Family, one.Early, one.Live)).Concat(books.SelectMany(one => one.Books.Select(book => (one.Index, book.Family, book.Early, book.Live)))))
            {
                foreach (var (population, list) in new[] { (Early, input.Early), (Live, input.Live) })
                {
                    foreach (var row in list)
                    {
                        await using var insert = connection.CreateCommand();

                        insert.Transaction = transaction;
                        insert.CommandText = InsertFailure;
                        insert.Parameters.AddWithValue("$run_id", runId);
                        insert.Parameters.AddWithValue("$index_code", input.Index);
                        insert.Parameters.AddWithValue("$family", input.Family);
                        insert.Parameters.AddWithValue("$population", population);
                        insert.Parameters.AddWithValue("$reading", row.Reading);
                        insert.Parameters.AddWithValue("$highest", row.Highest ? 1 : 0);
                        insert.Parameters.AddWithValue("$picks", row.Picks);
                        insert.Parameters.AddWithValue("$losers", row.Losers);
                        insert.Parameters.AddWithValue("$in_band", row.InBand);
                        insert.Parameters.AddWithValue("$losers_in_band", row.LosersInBand);
                        rows += await insert.ExecuteNonQueryAsync(cancellation);
                    }
                }
            }

            var ranked = new Dictionary<(string, string), int>();

            foreach (var idea in ideas)
            {
                var place = ranked[(idea.Index, idea.Family)] = ranked.GetValueOrDefault((idea.Index, idea.Family)) + 1;

                await using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = InsertIdea;
                insert.Parameters.AddWithValue("$run_id", runId);
                insert.Parameters.AddWithValue("$index_code", idea.Index);
                insert.Parameters.AddWithValue("$family", idea.Family);
                insert.Parameters.AddWithValue("$rank", place);
                insert.Parameters.AddWithValue("$line", idea.Line);
                insert.Parameters.AddWithValue("$reason", idea.Reason);
                insert.Parameters.AddWithValue("$outcome", idea.Outcome);
                insert.Parameters.AddWithValue("$notebook_id", idea.Outcome == Tested && written.TryGetValue(idea.Line, out var row) ? row : DBNull.Value);
                insert.Parameters.AddWithValue("$written_at", at);
                rows += await insert.ExecuteNonQueryAsync(cancellation);
            }

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = AppendRun;
                command.Parameters.AddWithValue("$run_id", runId);
                command.Parameters.AddWithValue("$stage", Stage);
                command.Parameters.AddWithValue("$started_at", Instant(started));
                command.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
                command.Parameters.AddWithValue("$outcome", runOutcome);
                command.Parameters.AddWithValue("$rows_written", rows + asks);
                command.Parameters.AddWithValue("$model_calls", feed.Requests);
                command.Parameters.AddWithValue("$detail", detail);
                await command.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
        }
    }

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
