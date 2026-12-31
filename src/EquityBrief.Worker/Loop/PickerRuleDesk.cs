using System.Globalization;
using System.Text.Json;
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

// The AI stock picker's own rules, the Sunday run's part after the researcher, on the operator's order of 2026-11-21 and
// their amendment of 2026-11-22. For each index on its own it builds the summaries over every member on every night of 2005
// to 2018 from the every-session table, over the readings the trained partner ranked for that index, with the partner's
// tables in words and the rules the notebook holds for the index; asks the local model under the local run's pin and lock for
// up to 3 rules, each later ask shown the rules given before it; refuses a rule past the cap, a copy of a rule that passed
// and runs on paper or one of its variants with one setting changed, and a line the notebook holds, each with why; hands the
// rest to the one tester as that index's run; and enters a reading a rule wants through the recipe desk. An index the
// partner has not fitted is not asked. Its asks, its rules and their outcomes are written with its row on the run log.
// see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
public sealed class PickerRuleDesk(
    IReadingModelFeed feed,
    LocalModelSettings settings,
    IClock clock,
    string databaseFile,
    string dataRoot,
    Func<TimeSpan, CancellationToken, Task>? pause = null,
    Func<string, IReadOnlyList<PickerRule>, CancellationToken, Task<IReadOnlyList<PickerRuleTested>>>? tester = null,
    Func<string, CancellationToken, Task<PickerRuleInput?>>? readInput = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.PartnerRun, Touch.Read),
            new StoreTouch(Store.PartnerCell, Touch.Read),
            new StoreTouch(Store.Notebook, Touch.Read),
            .. Judge.JudgeReviewAsks.Reads,
            new StoreTouch(Store.PickerRuleAsk, Touch.Read | Touch.Insert),
            new StoreTouch(Store.PickerRule, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.LocalModel]);

    public const string Kind = "picker-rules";

    public const string Stage = "picker-rules";

    public const string Answered = "answered";
    public const string Refused = "refused";

    // What became of a rule: tested this run, refused before its test, or held already by the notebook.
    public const string Tested = "tested";
    public const string Held = "held";

    public const string PastTheCap = "past the cap of 3 rules an index a run";

    // The source a reading a rule wants is entered under at the recipe desk.
    public const string RecipeSource = "The AI stock picker";

    // The most readings the partner ranked that the summaries read.
    public const int SummaryReadings = 20;

    static readonly IReadOnlyList<string> Indices = ["GSPC", "MID", "SML"];

    readonly Func<TimeSpan, CancellationToken, Task> wait = pause ?? ((span, token) => Task.Delay(span, token));

    // One index asked once: its prompt and outcome.
    public sealed record Asked(string Index, string Prompt, int Ask, string Outcome, string? Cause, string? Answer, double? Seconds, PickerAnswer? Rule);

    // One rule placed: the index, the ask it came from, the rule, and what became of it with why.
    public sealed record Placed(string Index, int Ask, PickerAnswer Answer, string Outcome, string? Why);

    sealed class PinBroken(string message) : Exception(message);

    const string Importances = @"
        SELECT c.reading FROM partner_cell c
        WHERE c.kind = 'importance' AND c.index_code = $index AND c.run_id = (SELECT run_id FROM partner_run WHERE index_code = $index AND run_id NOT LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1)
        ORDER BY c.fifth;";

    const string PartnerCells = @"
        SELECT kind, reading, fifth, second, second_fifth, cases, figure FROM partner_cell
        WHERE index_code = $index AND kind IN ('table', 'grid') AND run_id = (SELECT run_id FROM partner_run WHERE index_code = $index AND run_id NOT LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1)
        ORDER BY kind, reading, second, fifth, second_fifth;";

    const string EarlyRows = "SELECT ticker, session_date{0} FROM session_reading WHERE index_code = $index AND session_date <= $through ORDER BY session_date, ticker;";

    const string Noted = "SELECT line, early_edge, verdict FROM notebook WHERE source = 'the picker' AND index_code = $index AND line IS NOT NULL ORDER BY id;";

    const string HeldLines = "SELECT DISTINCT line FROM notebook WHERE line IS NOT NULL;";

    const string InsertAsk = @"
        INSERT INTO picker_rule_ask (run_id, index_code, round, ask, prompt_key, pin, version, prompt, outcome, cause, answer, seconds, asked_at)
        VALUES ($run_id, $index_code, 1, $ask, $prompt_key, $pin, $version, $prompt, $outcome, $cause, $answer, $seconds, $asked_at);";

    const string InsertRule = @"
        INSERT INTO picker_rule (run_id, index_code, ask, line, words, reason, wants, outcome, why, notebook_id, written_at, findings, review_ask_id, cuts, tested)
        VALUES ($run_id, $index_code, $ask, $line, $words, $reason, $wants, $outcome, $why, $notebook_id, $written_at, $findings, $review_ask_id, $cuts, $tested);";

    const string GridPairs = @"
        SELECT reading, second FROM partner_cell
        WHERE kind = 'grid' AND index_code = $index AND run_id = (SELECT run_id FROM partner_run WHERE index_code = $index AND run_id NOT LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1)
        GROUP BY reading, second ORDER BY MIN(id);";

    // The fit the picker reads: the newest over every reading, a fit over the stocks' own readings alone never.
    // see: The trained partner is fitted once more without the market-wide readings, and the picker reads none of that fit
    const string Horizon = "SELECT horizon FROM partner_run WHERE index_code = $index AND run_id NOT LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1;";

    const string Check = "SELECT top_less_rest, shuffles, beaten FROM partner_run WHERE index_code = $index AND run_id NOT LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1;";

    // Of the fit over the stocks' own readings alone the picker reads its check and nothing else.
    // see: The picker's ask states the verdict over the stocks' own readings, and labels each finding resting on a market-wide reading
    const string StockCheck = "SELECT top_less_rest, shuffles, beaten FROM partner_run WHERE index_code = $index AND run_id LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1;";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows_written, $model_calls, 0, '0', $detail);";

    // The run: each index the partner has fitted asked, its rules placed and tested, and the run's row.
    public async Task<LocalRunOutcome> RunAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var runId = LocalRun.RunIdFor(started, Kind);

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            await output.WriteLineAsync($"{Kind}: the night holds the store ({holder}); run it once the night has finished");

            return LocalRun.Ended(Kind, LocalRun.LockHeld, "the night holds the store");
        }

        var inputs = new List<PickerRuleInput>();

        foreach (var index in Indices)
        {
            if (await (readInput ?? InputAsync)(index, cancellation) is { } input)
            {
                inputs.Add(input);
            }
            else
            {
                await output.WriteLineAsync($"{Kind}: the trained partner has not fitted the {IdeaGrammar.IndexWords(index)} yet, so it is not asked");
            }
        }

        var (outcome, asked) = await AskAllAsync(inputs, cancellation);
        var placed = Place(asked, await RunningAsync(cancellation), await HeldAsync(cancellation));
        var tested = new Dictionary<(string Index, string Line), PickerRuleTested>();
        var verdicts = new List<string>();

        foreach (var index in placed.Where(one => one.Outcome == Tested).Select(one => one.Index).Distinct(StringComparer.Ordinal))
        {
            var rules = placed.Where(one => one.Index == index && one.Outcome == Tested).Select(one => one.Answer.Rule).ToArray();
            var run = tester ?? ((code, given, token) => new IdeaTestRun(clock, databaseFile, dataRoot, output).RunPickerAsync(code, given, token));
            var results = await run(index, rules, cancellation);

            foreach (var one in results)
            {
                tested[(index, one.Rule.Canonical)] = one;
                verdicts.Add(one.Verdict.Verdict);
            }
        }

        foreach (var wanted in placed.Where(one => one.Answer.Wants is not null).Select(one => one.Answer).DistinctBy(one => one.Wants))
        {
            await new RecipeDesk(clock, databaseFile, dataRoot, output, wait).EnterAsync(wanted.Wants!, "asked by the AI stock picker for its rule " + wanted.Rule.Canonical, RecipeSource, cancellation);
        }

        var detail = FormattableString.Invariant($"{inputs.Count} of {Indices.Count} indices asked, {asked.Count(one => one.Outcome == Answered)} of {asked.Count} asks answered, {placed.Count(one => one.Outcome == Tested)} rule(s) tested, {verdicts.Count(one => one == IdeaTester.Passed)} passed, {placed.Count(one => one.Outcome == Refused)} refused, {placed.Count(one => one.Outcome == Held)} the notebook held");

        await WriteAsync(runId, started, asked, placed, tested, outcome, detail, cancellation, inputs);
        await output.WriteLineAsync($"{Kind}: {detail}");

        // A rule that passed starts nothing: it waits for the operator's yes, the index's best over the early years named first.
        // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
        foreach (var index in tested.Values.Where(one => one.Verdict.Verdict == IdeaTester.Passed).GroupBy(one => one.Rule.Index, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var best = Judge.JudgeVersionDesk.NamedFirst(index.Select(one => (one.Rule.Canonical, one.Figures.EarlyEdge)));

            await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: {index.Count()} rule(s) for the {IdeaGrammar.IndexWords(index.Key)} passed and wait for your yes, started by 'picker-start --rule <its row> --word'{(best is null ? string.Empty : "; the best on 2005 to 2018 is " + best)}"));
        }

        return outcome;
    }

    // The model's time for the run's asks measured over constructed inputs before the Sunday run's first week: each index
    // asked once under the lock and the pin with summaries of the most readings and pairs, each ask's seconds and the whole
    // printed, and nothing written.
    // see: The Sunday run's added model time is measured before its first run, and a part past its cap waits a week by name
    public async Task<LocalRunOutcome> MeasureAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var (outcome, asked) = await AskAllAsync([.. Indices.Select(Constructed)], cancellation, once: true);

        foreach (var one in asked)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured {IdeaGrammar.IndexWords(one.Index)}: {one.Outcome}{(one.Cause is { } cause ? " (" + cause + ")" : string.Empty)}, {one.Seconds ?? 0:0.0} s"));
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured {asked.Count} ask(s), the model {asked.Sum(one => one.Seconds ?? 0):0} s, the whole {(clock.UtcNow - started).TotalSeconds:0} s; {outcome.Outcome}"));

        return outcome;
    }

    // A constructed index's input as the store's full summaries would give it: the most readings and their pairs, every cell
    // held, ten readings the partner ranked labelled as not shown to beat luck, the longer form, and ten rules the notebook holds.
    public static PickerRuleInput Constructed(string index)
    {
        var readings = IdeaGrammar.Readings.Take(PickerSummaries.MostReadings).ToArray();
        PickerSummary One(string reading) => new(reading, null, [.. Enumerable.Range(1, IdeaGrammar.Tenths).Select(tenth => new SummaryCell(tenth, null, 120_000, 0.001 * tenth))]);
        PickerSummary Two(string reading, string second) => new(reading, second, [.. Enumerable.Range(0, IdeaGrammar.Tenths * IdeaGrammar.Tenths).Select(at => new SummaryCell((at / IdeaGrammar.Tenths) + 1, (at % IdeaGrammar.Tenths) + 1, 1_200, 0.0001 * at))]);

        return new PickerRuleInput(
            index,
            [.. readings.Select(One), Two(readings[0], readings[1]), Two(readings[0], readings[2]), Two(readings[1], readings[2])],
            [.. readings.Take(10).Select((reading, rank) => FormattableString.Invariant($"{reading} ranked {rank + 1} of the readings that mattered most"))],
            [.. Enumerable.Range(1, 10).Select(at => new PickerNoted(new PickerRule(index, [new IdeaCondition(IdeaGrammar.Readings[at], 4, 10)], IdeaGrammar.Readings[0], true, Core.Judge.JudgeMenu.Holds[at % Core.Judge.JudgeMenu.Holds.Count].Words, Core.Judge.JudgeMenu.Shapes[at % 2]).Canonical, 0.01 * at, IdeaTester.Failed))],
            new PartnerCheck(Partner.NotToldFromLuck, Partner.Shuffles, Partner.Shuffles))
        {
            StockCheck = new PartnerCheck(Partner.NotToldFromLuck, Partner.Shuffles, Partner.Shuffles),
        };
    }

    // Each answered rule placed in the order asked: past the cap of 3 an index refused; a copy of a rule running on paper or one
    // of its variants with one setting changed refused with why; a line the notebook holds or the run has given already held;
    // the rest tested.
    public static IReadOnlyList<Placed> Place(IReadOnlyList<Asked> asked, IReadOnlyDictionary<string, IReadOnlyList<PickerRule>> running, IReadOnlySet<string> held)
    {
        var placed = new List<Placed>();

        foreach (var one in asked.Where(one => one.Rule is not null))
        {
            var rule = one.Rule!.Rule;
            var taken = placed.Count(earlier => earlier.Index == one.Index && earlier.Outcome == Tested);
            var noted = placed.Where(earlier => earlier.Index == one.Index).Select(earlier => earlier.Answer.Rule.Canonical).ToHashSet(StringComparer.Ordinal);

            noted.UnionWith(held);

            var why = rule.Index != one.Index ? "a rule for another index, which is tested there alone"
                : PickerRules.Refusal(rule, running.GetValueOrDefault(one.Index) ?? [], new HashSet<string>(StringComparer.Ordinal));
            var outcome = why is not null ? Refused
                : noted.Contains(rule.Canonical) ? Held
                : taken >= PickerRules.MostAnIndex ? Refused
                : Tested;

            placed.Add(new Placed(one.Index, one.Ask, one.Rule!, outcome, why ?? (outcome == Held ? "the notebook holds this line already" : outcome == Refused ? PastTheCap : null)));
        }

        return placed;
    }

    // One index as the picker reads it, none where the partner has not fitted it: the summaries over its every member on every
    // night of the early years, over the readings the partner ranked; the partner's tables in words; and the rules the
    // notebook holds for it, each told the later years as one word.
    public async Task<PickerRuleInput?> InputAsync(string index, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var readings = (await Rows(connection, Importances, index, reader => reader.GetString(0), cancellation)).Where(IdeaGrammar.Readings.Contains).Take(SummaryReadings).ToArray();

        if (readings.Length == 0)
        {
            return null;
        }

        // The span the newest fit's cells were read over, the month after on a fit that states none.
        var horizon = (await Rows(connection, Horizon, index, reader => reader.IsDBNull(0) ? (int?)null : reader.GetInt32(0), cancellation)).FirstOrDefault();
        var over = horizon == Partner.TwoWeeks ? "over the 2 weeks after" : "over the month after";

        var partner = await Rows(connection, PartnerCells, index, reader =>
        {
            var figure = reader.IsDBNull(6) ? "none" : (reader.GetDouble(6) * 100).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "%";

            return reader.GetString(0) == "grid"
                ? FormattableString.Invariant($"{reader.GetString(1)} fifth {reader.GetInt64(2)} with {reader.GetString(3)} fifth {reader.GetInt64(4)}: {figure} {over}, {reader.GetInt64(5)} cases")
                : FormattableString.Invariant($"{reader.GetString(1)} fifth {reader.GetInt64(2)}: {figure} {over}, {reader.GetInt64(5)} cases");
        }, cancellation);

        var check = await CheckAsync(index, cancellation);
        var rows = await EarlyRowsAsync(connection, index, readings, cancellation);
        var noted = await Rows(connection, Noted, index, reader => new PickerNoted(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetDouble(1), PickerRules.Told(reader.GetString(2))), cancellation);

        return new PickerRuleInput(index, PickerSummaries.Of(rows, readings), [.. readings.Select((reading, rank) => FormattableString.Invariant($"{reading} ranked {rank + 1} of the readings that mattered most")), .. partner], noted, check, await ReviewAsksAsync(connection, index, cancellation))
        {
            StockCheck = await StockCheckAsync(index, cancellation),
        };
    }

    // The asks the AI judge's newest review of the index made before today that no rule has answered.
    // see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
    public Task<IReadOnlyList<PickerReviewAsk>> ReviewAsksAsync(SqliteConnection connection, string index, CancellationToken cancellation = default) =>
        Judge.JudgeReviewAsks.ReadAsync(connection, index, clock.UtcNow, cancellation);

    // The newest fit's check on the index as the picker is told it, none where no fit stands or the newest was written before
    // it was checked against shuffled scorings.
    // see: The picker's ask states the trained partner's verdict and shuffle count, and labels findings not shown to beat luck
    public Task<PartnerCheck?> CheckAsync(string index, CancellationToken cancellation = default) => CheckOfAsync(Check, index, cancellation);

    // The newest fit over the stocks' own readings alone, its check as the picker is told it, none where none stands checked.
    // see: The picker's ask states the verdict over the stocks' own readings, and labels each finding resting on a market-wide reading
    public Task<PartnerCheck?> StockCheckAsync(string index, CancellationToken cancellation = default) => CheckOfAsync(StockCheck, index, cancellation);

    async Task<PartnerCheck?> CheckOfAsync(string sql, string index, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return (await Rows<PartnerCheck?>(connection, sql, index, reader => reader.IsDBNull(1) || reader.IsDBNull(2) ? null
            : new PartnerCheck(Partner.Verdict(reader.IsDBNull(0) ? null : reader.GetDouble(0), reader.GetInt32(1), reader.GetInt32(2)), reader.GetInt32(1), reader.GetInt32(2)), cancellation)).FirstOrDefault();
    }

    // Every member of the index on every night to 2018 with the readings named and its return over the month after, a
    // stock-session the check marked skipped; no stock or session kept.
    async Task<IReadOnlyList<SummaryRow>> EarlyRowsAsync(SqliteConnection connection, string index, IReadOnlyList<string> readings, CancellationToken cancellation)
    {
        var places = Core.Ledger.LedgerReadings.All.Select((reading, at) => (reading.Column, at)).ToDictionary(one => one.Column, one => one.at, StringComparer.Ordinal);
        var (walker, _, _) = await PlanPointTest.WalkerAsync(databaseFile, index, _ => { }, cancellation);
        var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);
        var rows = new List<SummaryRow>();

        await using var command = connection.CreateCommand();

        command.CommandText = string.Format(CultureInfo.InvariantCulture, EarlyRows, string.Concat(readings.Select((_, at) => FormattableString.Invariant($", json_extract(readings, $place{at})"))));
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$through", FormattableString.Invariant($"{IdeaTester.EarlyThrough}-12-31"));

        for (var at = 0; at < readings.Count; at++)
        {
            command.Parameters.AddWithValue(FormattableString.Invariant($"$place{at}"), FormattableString.Invariant($"$[{places[readings[at]]}]"));
        }

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var (ticker, session) = (reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture));

            // A stock-session the check marked unreliable or excluded is skipped.
            // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
            if (marked.Skips(ticker, session))
            {
                continue;
            }

            var values = new Dictionary<string, double>(StringComparer.Ordinal);

            for (var at = 0; at < readings.Count; at++)
            {
                if (!reader.IsDBNull(2 + at))
                {
                    values[readings[at]] = reader.GetDouble(2 + at);
                }
            }

            rows.Add(new SummaryRow(values, walker.MonthAfter(ticker, session, PickerSummaries.MonthSessions)));
        }

        return rows;
    }

    // The rules running on paper, by index: those the notebook holds as passed under the picker, until 24.33 runs them as
    // versions of their own.
    async Task<IReadOnlyDictionary<string, IReadOnlyList<PickerRule>>> RunningAsync(CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var running = new Dictionary<string, IReadOnlyList<PickerRule>>(StringComparer.Ordinal);

        foreach (var index in Indices)
        {
            running[index] = [.. (await Rows(connection, Noted, index, reader => (Line: reader.GetString(0), Verdict: reader.GetString(2)), cancellation))
                .Where(one => one.Verdict == IdeaTester.Passed)
                .Select(one => PickerRules.Parse(one.Line).Rule)
                .OfType<PickerRule>()];
        }

        return running;
    }

    async Task<HashSet<string>> HeldAsync(CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return [.. await Rows(connection, HeldLines, null, reader => reader.GetString(0), cancellation)];
    }

    static async Task<List<T>> Rows<T>(SqliteConnection connection, string sql, string? index, Func<SqliteDataReader, T> read, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        if (index is not null)
        {
            command.Parameters.AddWithValue("$index", index);
        }

        var rows = new List<T>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    // Every index asked under the local lock and the pin, up to 3 times each, each ask shown the rules given before it,
    // stopping at an answer of none, at one refused and at a rule given already.
    async Task<(LocalRunOutcome Outcome, List<Asked> Asked)> AskAllAsync(IReadOnlyList<PickerRuleInput> inputs, CancellationToken cancellation, bool once = false)
    {
        var started = clock.UtcNow;
        var asked = new List<Asked>();

        if (inputs.Count == 0)
        {
            return (new LocalRunOutcome(Kind, LocalRun.Finished, null, 0, 0, LocalRun.NoRefusals, null, null, null, null, null), asked);
        }

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var ready = await LocalRun.ReadyAsync(settings, databaseFile, started, null, cancellation);

        if (ready.Refusal is { } refused)
        {
            return (refused with { Kind = Kind }, asked);
        }

        var pin = ready.Pin!;
        bool loaded;

        try
        {
            loaded = await feed.PrepareAsync(cancellation);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return (LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin }, asked);
        }

        LocalRunOutcome outcome;

        try
        {
            foreach (var input in inputs)
            {
                var given = new List<string>();

                for (var ask = 1; ask <= (once ? 1 : PickerRules.MostAnIndex); ask++)
                {
                    var one = await AskAsync(pin, input, ask, given, cancellation);

                    asked.Add(one);

                    if (one.Rule is not { } answer || given.Contains(answer.Rule.Canonical))
                    {
                        break;
                    }

                    given.Add(answer.Rule.Canonical);
                }
            }

            await feed.ReleaseAsync(loaded, cancellation);
            outcome = new LocalRunOutcome(Kind, LocalRun.Finished, null, 0, asked.Count(one => one.Outcome == Answered), LocalRun.NoRefusals, null, null, pin, ready.Check, ready.HashSeconds);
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

        pinned = pin;

        return (outcome, asked);
    }

    ReadingPin? pinned;

    async Task<Asked> AskAsync(ReadingPin pin, PickerRuleInput input, int ask, IReadOnlyList<string> given, CancellationToken cancellation)
    {
        var prompt = PickerRulePrompt.For(input, given);
        Asked? last = null;

        for (var again = 0; again <= ReadingSettings.AskedAgain; again++)
        {
            ReadingReply reply;

            try
            {
                reply = await feed.AskAsync(new ReadingRequest(pin.Model, PickerRulePrompt.Instruction, prompt, pin.Seed, PickerRulePrompt.AnswerTokens, PickerRulePrompt.Schema()), cancellation);
            }
            catch (ReadingRefused refused)
            {
                return new Asked(input.Index, prompt, ask, Refused, refused.Cause, null, null, null);
            }

            if (ReadingPins.AnswerDiffers(pin, reply.Model) is { } part)
            {
                throw new PinBroken($"an answer came from {part} the pin does not name: {reply.Model ?? "no model"} on {reply.RuntimeName ?? "no runtime"} {reply.RuntimeVersion}");
            }

            var read = PickerRulePrompt.Read(reply.Content, reply.FinishReason, input.Index);

            last = read.Cause is null
                ? new Asked(input.Index, prompt, ask, Answered, null, reply.Content, reply.Seconds, read.Answer)
                : new Asked(input.Index, prompt, ask, Refused, read.Cause, reply.Content, reply.Seconds, null);

            if (read.Cause is null)
            {
                return last;
            }
        }

        return last!;
    }

    // The asks, the rules placed with the notebook's row of each tested and the run's row, written in one transaction.
    async Task WriteAsync(string runId, DateTimeOffset started, IReadOnlyList<Asked> asked, IReadOnlyList<Placed> placed, IReadOnlyDictionary<(string Index, string Line), PickerRuleTested> tested, LocalRunOutcome outcome, string detail, CancellationToken cancellation, IReadOnlyList<PickerRuleInput> inputs)
    {
        // The ask of the AI judge's review a rule answers: the one at its ask's place.
        long? Answering(Placed one) =>
            inputs.FirstOrDefault(input => input.Index == one.Index) is { } input && PickerRulePrompt.AnswersAsk(input, one.Ask - 1) is { } ask ? ask.Id : null;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        // The partner's findings of each index's newest fit, which each rule's line is read against; none where it has none.
        var partner = new Dictionary<string, (List<string> Ranked, List<(string, string)> Grids)>(StringComparer.Ordinal);

        foreach (var index in placed.Select(one => one.Index).Distinct(StringComparer.Ordinal))
        {
            partner[index] = (
                await Rows(connection, Importances, index, reader => reader.GetString(0), cancellation),
                await Rows(connection, GridPairs, index, reader => (reader.GetString(0), reader.GetString(1)), cancellation));
        }

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

        foreach (var one in asked)
        {
            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = InsertAsk;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$index_code", one.Index);
            command.Parameters.AddWithValue("$ask", one.Ask);
            command.Parameters.AddWithValue("$prompt_key", PickerRulePrompt.Key(one.Prompt));
            command.Parameters.AddWithValue("$pin", pinned?.Id ?? 0L);
            command.Parameters.AddWithValue("$version", PickerRulePrompt.Version);
            command.Parameters.AddWithValue("$prompt", one.Prompt);
            command.Parameters.AddWithValue("$outcome", one.Outcome);
            command.Parameters.AddWithValue("$cause", (object?)one.Cause ?? DBNull.Value);
            command.Parameters.AddWithValue("$answer", (object?)one.Answer ?? DBNull.Value);
            command.Parameters.AddWithValue("$seconds", (object?)one.Seconds ?? DBNull.Value);
            command.Parameters.AddWithValue("$asked_at", at);
            await command.ExecuteNonQueryAsync(cancellation);
        }

        foreach (var one in placed)
        {
            var own = tested.GetValueOrDefault((one.Index, one.Answer.Rule.Canonical));

            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = InsertRule;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$index_code", one.Index);
            command.Parameters.AddWithValue("$ask", one.Ask);
            command.Parameters.AddWithValue("$line", one.Answer.Rule.Canonical);
            command.Parameters.AddWithValue("$words", one.Answer.Rule.Words);
            command.Parameters.AddWithValue("$reason", one.Answer.Reason);
            command.Parameters.AddWithValue("$wants", (object?)one.Answer.Wants ?? DBNull.Value);
            command.Parameters.AddWithValue("$outcome", one.Outcome);
            command.Parameters.AddWithValue("$why", (object?)one.Why ?? DBNull.Value);
            command.Parameters.AddWithValue("$notebook_id", own is null ? DBNull.Value : own.Notebook);
            command.Parameters.AddWithValue("$cuts", own is null ? DBNull.Value : JsonSerializer.Serialize(own.Cuts));
            command.Parameters.AddWithValue("$tested", own is null ? DBNull.Value : JsonSerializer.Serialize(own.Tested));
            command.Parameters.AddWithValue("$written_at", at);
            command.Parameters.AddWithValue("$findings", partner.TryGetValue(one.Index, out var found) && found.Ranked.Count > 0 ? PickerRules.Findings(one.Answer.Rule, found.Ranked, found.Grids) : DBNull.Value);
            command.Parameters.AddWithValue("$review_ask_id", Answering(one) is { } answering ? answering : DBNull.Value);
            await command.ExecuteNonQueryAsync(cancellation);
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
            command.Parameters.AddWithValue("$rows_written", asked.Count + placed.Count);
            command.Parameters.AddWithValue("$model_calls", asked.Count(one => one.Seconds is not null));
            command.Parameters.AddWithValue("$detail", detail);
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }
}
