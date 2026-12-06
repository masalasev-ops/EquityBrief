using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// The one tester's run: each grammar line given is parsed, refused with its reason where the grammar cannot read it and
// skipped where the notebook already holds its line; each other is walked over its index's setups from 2005, its tenths'
// cut points read from 2005 to 2018 alone, each pick bought, stopped and sold as the line says through the plan test's own
// walk; every line of the run is judged together from 2019 at the weekly bar; and each is written to the notebook with its
// figures, its verdict and why. It moves no pick, plan, rule or version. A run naming a picks file writes each pick it walked
// there and nothing to the store.
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
// see: An idea is one line of a closed grammar that code parses into one canonical line and tests with no build session
public sealed partial class IdeaTestRun(IClock clock, string databaseFile, string dataRoot, TextWriter output)
{
    public const string Verb = "idea-test";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.RecipeReading, Touch.Read),
            new StoreTouch(Store.LongFiling, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.Notebook, Touch.Read),
            new StoreTouch(Store.Notebook, Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    // From 24.32 every member of an index on every session the every-session table holds, with the company value its costs are
    // read by and the readings the rules given read, a stock-session the check marked skipped.
    const string EveryMember = "SELECT ticker, session_date{0} FROM session_reading WHERE index_code = $index AND session_date >= $from AND session_date < $until ORDER BY session_date, ticker;";

    const string Span = "SELECT (SELECT MIN(session_date) FROM session_reading WHERE index_code = $index), (SELECT MAX(session_date) FROM session_reading WHERE index_code = $index);";

    // The catalogue's place of each reading, which the every-session table's readings list holds in that order.
    static readonly IReadOnlyDictionary<string, int> Places = Core.Ledger.LedgerReadings.All.Select((reading, at) => (reading.Column, at)).ToDictionary(one => one.Column, one => one.at, StringComparer.Ordinal);

    // The company value's column, found by the catalogue's own words for it, as the widths test finds it.
    static readonly string CompanyValue = Core.Ledger.LedgerReadings.All.Single(reading => reading.Definition == Core.Families.RuleWording.LedgerReadingsWords.CompanyValue).Column;

    // From 24.32 the AI stock picker's rules for one index tested together as one run: each walked over every member of the
    // index on every session, buying each night the best quarter of the stocks it qualifies, rounded up and at most 5, by its
    // own ranking, at the next open under its plan of the picker's menu; its edge against random picks, the same plan bought on
    // every member that night, read in the one tester's step-down with the index's other rules of the week, and its edge
    // against the index's fund beside it; a pass needing 50 closed trades from 2019 and both edges above nothing. Each is
    // written to the notebook under the picker, failed ones among them, and the rows returned by its line.
    // see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
    public async Task<IReadOnlyList<PickerRuleTested>> RunPickerAsync(string index, IReadOnlyList<PickerRule> rules, CancellationToken cancellation = default)
    {
        if (rules.Count == 0 || rules.Any(rule => rule.Index != index))
        {
            throw new ArgumentException("a run of the picker's rules tests one index's own rules alone", nameof(rules));
        }

        var started = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Verb}-picker-{index}-{started.UtcDateTime:yyyyMMddTHHmmssZ}");
        var readings = rules.SelectMany(rule => rule.Conditions.Select(condition => condition.Reading).Append(rule.Ranking)).Append(CompanyValue).Distinct(StringComparer.Ordinal).ToArray();
        var members = await EveryMemberAsync(index, readings, cancellation);
        var cuts = IdeaTester.CutsOf(members.Select(one => one.Setup), readings);
        var (walker, through, calendar) = await PlanPointTest.WalkerAsync(databaseFile, index, output.WriteLine, cancellation);
        var opens = calendar.ToList().FindIndex(session => session.Year >= IdeaTester.LateFrom);
        int SessionOf(DateOnly day) => calendar.ToList().BinarySearch(day) is var at && at >= 0 ? at - opens : (~at) - opens;
        var newest = SessionOf(through);
        var flagged = members.ToDictionary(one => (one.Setup.Ticker, one.Setup.Session), one => one.Flagged);
        var figures = new IdeaFigures[rules.Count];
        var own = new PickerRuleFigures[rules.Count];
        var tested = new IReadOnlyList<double>[rules.Count];

        for (var at = 0; at < rules.Count; at++)
        {
            var rule = rules[at];
            var bought = PickerRules.Selected(rule, members.Select(one => one.Setup), cuts);
            var walked = new (double Edge, double? FundEdge, double Result, DateOnly Ended)?[bought.Count];

            Parallel.For(0, bought.Count, new ParallelOptions { CancellationToken = cancellation }, one =>
                walked[one] = walker.PickerTraded(flagged[(bought[one].Ticker, bought[one].Session)], rule.Hold, rule.Shape));

            // From 24.33 each closed trade's result in the order it closed, which a version's failing check reads its worst
            // stretch from.
            tested[at] = [.. walked.OfType<(double Edge, double? FundEdge, double Result, DateOnly Ended)>().OrderBy(one => one.Ended).Select(one => one.Result)];

            var picks = bought.Select((pick, one) => new IdeaPick(pick.Session, walked[one]?.Edge)).ToArray();
            var late = walked.Where((_, one) => bought[one].Session.Year >= IdeaTester.LateFrom).OfType<(double Edge, double? FundEdge, double Result, DateOnly Ended)>().ToArray();
            var lateFund = late.Select(one => one.FundEdge).OfType<double>().ToArray();

            figures[at] = IdeaTester.FiguresOf(picks, SessionOf, newest, Core.Judge.JudgeMenu.HoldOf(rule.Hold)!.Sessions);
            own[at] = new PickerRuleFigures(figures[at].EarlyPicks, figures[at].EarlyEdge, late.Length, figures[at].LateEdge, lateFund.Length == 0 ? null : lateFund.Average());
            output.WriteLine(FormattableString.Invariant($"{Verb}: {rule.Canonical}: {bought.Count} bought over {members.Count} member session(s), {own[at].EarlyTrades} closed to 2018 and {own[at].LateTrades} from 2019"));
        }

        var verdicts = IdeaTester.Verdicts(figures).Select((verdict, at) => PickerRuleVerdict.Of(own[at], verdict)).ToArray();
        var written = new List<PickerRuleTested>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
        var entered = Stamp(clock.UtcNow);

        for (var at = 0; at < rules.Count; at++)
        {
            var (rule, figure, verdict) = (rules[at], figures[at], verdicts[at]);

            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = Insert;
            command.Parameters.AddWithValue("$entered_at", entered);
            command.Parameters.AddWithValue("$source", PickerRules.Source);
            command.Parameters.AddWithValue("$index_code", rule.Index);
            command.Parameters.AddWithValue("$family", PickerRules.Family);
            command.Parameters.AddWithValue("$words", rule.Words);
            command.Parameters.AddWithValue("$line", rule.Canonical);
            command.Parameters.AddWithValue("$built_on", BuiltOn);
            command.Parameters.AddWithValue("$early_picks", figure.EarlyPicks);
            command.Parameters.AddWithValue("$early_edge", (object?)figure.EarlyEdge ?? DBNull.Value);
            command.Parameters.AddWithValue("$late_picks", figure.LatePicks);
            command.Parameters.AddWithValue("$late_edge", (object?)figure.LateEdge ?? DBNull.Value);
            command.Parameters.AddWithValue("$blocks", figure.Blocks.Count);
            command.Parameters.AddWithValue("$adjusted", (object?)verdict.Adjusted ?? DBNull.Value);
            command.Parameters.AddWithValue("$bar", verdict.Bar);
            command.Parameters.AddWithValue("$verdict", verdict.Verdict);
            command.Parameters.AddWithValue("$why", verdict.Why);
            command.Parameters.AddWithValue("$tested_on", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$run_id", runId);
            var itsOwn = rule.Conditions.Select(condition => condition.Reading).Append(rule.Ranking).ToHashSet(StringComparer.Ordinal);

            written.Add(new PickerRuleTested(rule, (long)(await command.ExecuteScalarAsync(cancellation))!, verdict, own[at], cuts.Where(one => itsOwn.Contains(one.Key)).ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal), through) { Tested = tested[at] });
            output.WriteLine(FormattableString.Invariant($"{Verb}: {verdict.Verdict}: {verdict.Why} {rule.Canonical}"));
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertRun;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$stage", Verb);
            command.Parameters.AddWithValue("$started_at", Stamp(started));
            command.Parameters.AddWithValue("$ended_at", Stamp(clock.UtcNow));
            command.Parameters.AddWithValue("$rows", rules.Count);
            command.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{rules.Count} of the picker's rules for {IdeaGrammar.IndexWords(index)} tested together at the bar of 1 in {Math.Round(1 / IdeaTester.Bar):0}: {verdicts.Count(one => one.Verdict == IdeaTester.Passed)} passed, {verdicts.Count(one => one.Verdict != IdeaTester.Passed)} failed"));
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return written;
    }

    // Every member of the index on every session the every-session table holds, with the readings named, a stock-session the
    // check marked unreliable skipped, and where `keep` is given those it names alone.
    async Task<List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)>> EveryMemberAsync(string index, IReadOnlyList<string> readings, CancellationToken cancellation, Func<string, DateOnly, bool>? keep = null)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);
        var rows = new List<(PlanPointTest.FlaggedSetup, IdeaSetup)>();
        var (first, last) = (0, -1);

        await using (var span = connection.CreateCommand())
        {
            span.CommandText = Span;
            span.Parameters.AddWithValue("$index", index);

            await using var reader = await span.ExecuteReaderAsync(cancellation);

            if (await reader.ReadAsync(cancellation) && !reader.IsDBNull(0))
            {
                (first, last) = (int.Parse(reader.GetString(0)[..4], CultureInfo.InvariantCulture), int.Parse(reader.GetString(1)[..4], CultureInfo.InvariantCulture));
            }
        }

        // A year a statement, so no read holds the store from a writer for longer than a year's rows take.
        for (var year = first; year <= last; year++)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = string.Format(CultureInfo.InvariantCulture, EveryMember, string.Concat(readings.Select((_, at) => FormattableString.Invariant($", json_extract(readings, $place{at})"))));
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$from", FormattableString.Invariant($"{year}-01-01"));
            command.Parameters.AddWithValue("$until", FormattableString.Invariant($"{year + 1}-01-01"));

            for (var at = 0; at < readings.Count; at++)
            {
                command.Parameters.AddWithValue(FormattableString.Invariant($"$place{at}"), FormattableString.Invariant($"$[{Places[readings[at]]}]"));
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var (ticker, day) = (reader.GetString(0), reader.GetString(1));
                var session = DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

                // A stock-session the check marked unreliable or excluded is skipped.
                // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                if (marked.Skips(ticker, session) || keep?.Invoke(ticker, session) == false)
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

                rows.Add((
                    new PlanPointTest.FlaggedSetup(PickerRules.Family, ticker, session, 0, 0, null, null, 0, values.TryGetValue(CompanyValue, out var worth) ? worth : null),
                    new IdeaSetup(ticker, session, values)));
            }
        }

        return rows;
    }

    public const string BuiltOn = "the long history from 2005, its levels chosen on 2005 to 2018 and judged from 2019";

    // The sources a line given by hand may name.
    public static IReadOnlyList<string> Sources { get; } = ["the operator", "the researcher", "the idea box", "the picker", PullbackSearchView.Source];

    const string Tested = "SELECT line, MIN(tested_on) FROM notebook WHERE line IS NOT NULL GROUP BY line;";

    const string Insert = @"
        INSERT INTO notebook (entered_at, source, source_key, index_code, family, words, line, built_on, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id)
        VALUES ($entered_at, $source, NULL, $index_code, $family, $words, $line, $built_on, $early_picks, $early_edge, $late_picks, $late_edge, $blocks, $adjusted, $bar, $verdict, $why, $tested_on, $run_id) RETURNING id;";

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, 0, '0', $detail);";

    // The family's setups an idea's event offers on its index: every one its loose gates passed or those its live setting
    // passed, from the long ledger to 2018 and the standing ledger after, each with the readings its conditions and order read.
    public static string SetupsSql(IdeaLine idea) =>
        string.Join(" UNION ALL ", new[] { ("long_setup", string.Empty), ("setup", " AND session_date >= $standing") }.Select(table =>
            $"SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value{string.Concat(ReadingsOf(idea).Select(reading => ", " + ColumnOf(reading, table.Item1)))} "
            + $"FROM {table.Item1} WHERE index_code = $index AND family = $family{KeptSql(idea)}{table.Item2}"))
        + " ORDER BY session_date, ticker;";

    // Which of a family's setups a line reads, the same wherever its setups are read: where it is tested, where its survivor is
    // walked each night and where the reviewer matches the survivor's picks. A filter on the S&P 400 or 600 holds its live rule's
    // other gates where they stand, which each setup there stores beside its readings.
    // see: Each S&P 400 and 600 pullback setup stores whether its live rule's other gates pass it, as the night read them
    public static string KeptSql(IdeaLine idea) =>
        (idea.Loose ? string.Empty : " AND live_pass = 1") + (idea.Filter is not null && idea.Index != WalkForwardTester.LargeIndex ? " AND other_pass = 1" : string.Empty);

    // A reading's figure on a table's setup: the catalogue's own column, or from 24.38 the recipe's as its run worked it.
    // see: An idea may read a recipe by its number and waits to run until its setup reads recipes
    public static string ColumnOf(string reading, string table) =>
        IdeaGrammar.RecipeOf(reading) is { } recipe
            ? FormattableString.Invariant($"(SELECT value FROM recipe_reading r WHERE r.recipe_id = {recipe} AND r.index_code = {table}.index_code AND r.session_date = {table}.session_date AND r.ticker = {table}.ticker)")
            : reading;

    public static IReadOnlyList<string> ReadingsOf(IdeaLine idea) =>
        [.. idea.Conditions.Select(condition => condition.Reading).Concat(idea.OrderBy is { } order ? [order] : []).Concat(idea.Filter is null ? [] : IdeaFilter.Readings).Distinct(StringComparer.Ordinal).Where(IdeaGrammar.Reads)];

    // The plan a line walks, the one its survivor's variant registers.
    public static PlanCombination CombinationOf(IdeaLine idea) => Survivors.PlanOf(idea);

    // From 24.35 one line's walk timed and nothing written: the walker's read of its index and the line's own walk, with the
    // setups its event offered and those it bought.
    public async Task<(TimeSpan Read, TimeSpan Line, int Offered, int Bought)> MeasureAsync(string text, CancellationToken cancellation = default)
    {
        if (IdeaGrammar.Parse(text) is not ({ } idea, _))
        {
            throw new ArgumentException("the line measured is not one the grammar reads", nameof(text));
        }

        var timer = System.Diagnostics.Stopwatch.StartNew();
        var (walker, _, _) = await PlanPointTest.WalkerAsync(databaseFile, idea.Index, output.WriteLine, cancellation);
        var read = timer.Elapsed;

        timer.Restart();

        var setups = await OfferedAsync(idea, walker, cancellation);

        // The setups are read once for every line reading the same, so their read is the index's and not the line's.
        read += timer.Elapsed;
        timer.Restart();

        var cuts = IdeaTester.CutsOf(setups.Select(one => one.Setup), ReadingsOf(idea));
        var chosen = IdeaTester.Selected(idea, setups.Select(one => one.Setup), cuts).ToHashSet();
        var combination = CombinationOf(idea);
        var walked = setups.Where(one => chosen.Contains(one.Setup)).ToArray();

        Parallel.For(0, walked.Length, new ParallelOptions { CancellationToken = cancellation }, one => walker.PicksUnder(walked[one].Flagged with { Cap = idea.Sessions }, [combination]));

        return (read, timer.Elapsed, setups.Count, walked.Length);
    }

    // The notebook's row each line this run tested was written to, by its canonical line.
    public IReadOnlyDictionary<string, long> Written { get; private set; } = new Dictionary<string, long>(StringComparer.Ordinal);

    // The figures of the lines this run walked, which the book ideas of the same run are read in one step-down with.
    public IReadOnlyList<IdeaFigures> Figures { get; private set; } = [];

    // The lines a run given a deadline started no walk for once it had passed, by their canonical line.
    public IReadOnlySet<string> Unstarted { get; private set; } = new HashSet<string>(StringComparer.Ordinal);

    // The file a run writes each pick it walked to, one a row, where one is named: the trade-by-trade read of a line's figures.
    // Such a run walks a line the notebook already holds as well and writes nothing to the store.
    public string? PicksFile { get; init; }

    public const string PicksHeader = "line,ticker,session,filled,result,edge,fund_edge,sessions,end";

    // A walked pick as its file's row: the line, the stock and its setup's session, whether it filled, its result and its edge
    // in its own risk, its edge against its index's fund, the sessions held and how it ended, each empty where it has none.
    static string PickRow(string line, string ticker, DateOnly session, PlanPick? pick) =>
        string.Join(",",
            "\"" + line.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"",
            ticker,
            session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            pick is { Filled: true } ? "1" : "0",
            Figure(pick?.Result),
            Figure(pick?.Edge),
            Figure(pick?.FundEdge),
            pick is null ? string.Empty : pick.Sessions.ToString(CultureInfo.InvariantCulture),
            pick?.End ?? string.Empty);

    static string Figure(double? value) => value is { } read ? read.ToString("R", CultureInfo.InvariantCulture) : string.Empty;

    // Each line tested, and where the run is given an instant to stop starting by, each line not yet walked at that instant
    // left untested; the lines walked are judged together as one run. From 24.39 a line may be written under a source of its
    // own, named by its canonical line, the rest under the run's. From 24.37b the figures of the book ideas walked in the same
    // run are read in the same step-down, their own rows their run's to write.
    public async Task<int> RunAsync(IReadOnlyList<string> lines, string source, CancellationToken cancellation = default, DateTimeOffset? stopStartingAt = null, IReadOnlyDictionary<string, string>? sources = null, Func<IReadOnlyList<(IdeaLine Line, IdeaFigures Figures)>, IReadOnlyList<string>>? then = null, IReadOnlyDictionary<string, string>? builtOn = null, IReadOnlyList<IdeaFigures>? alongside = null)
    {
        if (!Sources.Contains(source, StringComparer.Ordinal) || (sources?.Values.Any(one => !Sources.Contains(one, StringComparer.Ordinal)) ?? false))
        {
            output.WriteLine($"{Verb}: name '--source' as one of {string.Join(", ", Sources.Select(one => $"'{one}'"))}");

            return 2;
        }

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            output.WriteLine($"{Verb}: the night holds the store ({holder}); run it once the night has finished");

            return 2;
        }

        var started = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Verb}-{started.UtcDateTime:yyyyMMddTHHmmssZ}");
        var tested = new Dictionary<string, string?>(StringComparer.Ordinal);

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = Tested;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                tested[reader.GetString(0)] = reader.IsDBNull(1) ? null : reader.GetString(1);
            }
        }

        var ideas = new List<IdeaLine>();

        foreach (var text in lines)
        {
            var (idea, refused) = IdeaGrammar.Parse(text);

            if (idea is null)
            {
                output.WriteLine($"{Verb}: refused, {refused}");
            }
            else if ((PicksFile is null && tested.ContainsKey(idea.Canonical)) || ideas.Any(one => one.Canonical == idea.Canonical))
            {
                var on = tested.GetValueOrDefault(idea.Canonical);

                output.WriteLine($"{Verb}: the notebook already holds this idea{(on is null ? string.Empty : ", tested " + on)}: {idea.Canonical}");
            }
            else
            {
                ideas.Add(idea);
            }
        }

        if (ideas.Count == 0)
        {
            output.WriteLine($"{Verb}: no line to test");

            return 2;
        }

        var figures = new IdeaFigures[ideas.Count];
        var throughs = new DateOnly[ideas.Count];
        var chosenOn = new IReadOnlyDictionary<string, double[]>[ideas.Count];
        var rows = new long[ideas.Count];
        var walkers = new Dictionary<string, (PlanPointTest.Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar)>(StringComparer.Ordinal);
        var printed = new List<string>();

        await WalkAsync(0);

        // From 24.35 a run given a second stage names more lines from the first stage's lines and their figures, read on the
        // early years alone by the stage's own choice; they are walked too, and every line of both stages is judged together.
        if (then is not null)
        {
            var first = ideas.Count;

            foreach (var text in then([.. ideas.Select((idea, at) => (idea, figures[at])).Where(pair => pair.Item2 is not null)]))
            {
                if (IdeaGrammar.Parse(text) is ({ } idea, _) && !tested.ContainsKey(idea.Canonical) && ideas.All(one => one.Canonical != idea.Canonical))
                {
                    ideas.Add(idea);
                }
            }

            Array.Resize(ref figures, ideas.Count);
            Array.Resize(ref throughs, ideas.Count);
            Array.Resize(ref chosenOn, ideas.Count);
            Array.Resize(ref rows, ideas.Count);
            output.WriteLine(FormattableString.Invariant($"{Verb}: the second stage names {ideas.Count - first} line(s) more"));

            await WalkAsync(first);
        }

        // The lines from the one given on walked over their index's setups, each index's walker read once a run.
        async Task WalkAsync(int from)
        {
            foreach (var index in ideas.Skip(from).Select(idea => idea.Index).Distinct(StringComparer.Ordinal))
            {
                if (!walkers.TryGetValue(index, out var held))
                {
                    walkers[index] = held = await PlanPointTest.WalkerAsync(databaseFile, index, output.WriteLine, cancellation);
                }

                var (walker, through, calendar) = held;
                var opens = calendar.ToList().FindIndex(session => session.Year >= IdeaTester.LateFrom);
                int SessionOf(DateOnly day) => calendar.ToList().BinarySearch(day) is var at && at >= 0 ? at - opens : (~at) - opens;
                var newest = SessionOf(through);

                for (var at = from; at < ideas.Count; at++)
                {
                    if (ideas[at].Index != index)
                    {
                        continue;
                    }

                    if (stopStartingAt is { } deadline && clock.UtcNow >= deadline)
                    {
                        continue;
                    }

                    var idea = ideas[at];
                    var setups = await OfferedAsync(idea, walker, cancellation);
                    var cuts = IdeaTester.CutsOf(setups.Select(one => one.Setup), ReadingsOf(idea));
                    chosenOn[at] = cuts;
                    var chosen = IdeaTester.Selected(idea, setups.Select(one => one.Setup), cuts).ToHashSet();
                    var combination = CombinationOf(idea);
                    var walked = setups.Where(one => chosen.Contains(one.Setup)).ToArray();
                    var picks = new IdeaPick[walked.Length];
                    var bought = new PlanPick?[walked.Length];

                    Parallel.For(0, walked.Length, new ParallelOptions { CancellationToken = cancellation }, one =>
                    {
                        var pick = walker.PicksUnder(walked[one].Flagged with { Cap = idea.Sessions }, [combination]) is { Length: > 0 } read ? read[0] : null;

                        picks[one] = new IdeaPick(walked[one].Setup.Session, pick?.Edge);
                        bought[one] = pick;
                    });

                    if (PicksFile is not null)
                    {
                        printed.AddRange(walked.Select((one, place) => PickRow(idea.Canonical, one.Setup.Ticker, one.Setup.Session, bought[place])));
                    }

                    figures[at] = IdeaTester.FiguresOf(picks, SessionOf, newest, idea.Sessions);
                    throughs[at] = through;
                    output.WriteLine(FormattableString.Invariant($"{Verb}: {idea.Canonical}: {setups.Count} setup(s) offered, {walked.Length} bought, {figures[at].EarlyPicks} with a result to 2018 and {figures[at].LatePicks} from 2019"));
                }
            }
        }

        // The lines no walk started for, once the deadline had passed, are left untested and judged in no run.
        var kept = Enumerable.Range(0, ideas.Count).Where(at => figures[at] is not null).ToArray();

        Unstarted = ideas.Where((_, at) => figures[at] is null).Select(idea => idea.Canonical).ToHashSet(StringComparer.Ordinal);

        if (kept.Length < ideas.Count)
        {
            output.WriteLine(FormattableString.Invariant($"{Verb}: {ideas.Count - kept.Length} line(s) not started before the run's deadline, left for the next run"));
            (ideas, figures, throughs, chosenOn, rows) = ([.. kept.Select(at => ideas[at])], [.. kept.Select(at => figures[at])], [.. kept.Select(at => throughs[at])], [.. kept.Select(at => chosenOn[at])], new long[kept.Length]);
        }

        if (ideas.Count == 0)
        {
            return 2;
        }

        if (PicksFile is not null)
        {
            await File.WriteAllLinesAsync(PicksFile, [PicksHeader, .. printed], cancellation);
            output.WriteLine(FormattableString.Invariant($"{Verb}: {printed.Count} pick(s) of {ideas.Count} line(s) written to {PicksFile}; nothing written to the store"));

            return 0;
        }

        var verdicts = IdeaTester.Together(figures, alongside ?? []).Rules;

        Figures = figures;

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
            var entered = Stamp(clock.UtcNow);

            for (var at = 0; at < ideas.Count; at++)
            {
                var (idea, figure, verdict) = (ideas[at], figures[at], verdicts[at]);

                await using var command = connection.CreateCommand();

                command.Transaction = transaction;
                command.CommandText = Insert;
                command.Parameters.AddWithValue("$entered_at", entered);
                command.Parameters.AddWithValue("$source", sources?.GetValueOrDefault(idea.Canonical) ?? source);
                command.Parameters.AddWithValue("$index_code", idea.Index);
                command.Parameters.AddWithValue("$family", idea.Family);
                command.Parameters.AddWithValue("$words", idea.Words);
                command.Parameters.AddWithValue("$line", idea.Canonical);
                command.Parameters.AddWithValue("$built_on", builtOn?.GetValueOrDefault(idea.Canonical) is { } on ? BuiltOn + "; " + on : BuiltOn);
                command.Parameters.AddWithValue("$early_picks", figure.EarlyPicks);
                command.Parameters.AddWithValue("$early_edge", (object?)figure.EarlyEdge ?? DBNull.Value);
                command.Parameters.AddWithValue("$late_picks", figure.LatePicks);
                command.Parameters.AddWithValue("$late_edge", (object?)figure.LateEdge ?? DBNull.Value);
                command.Parameters.AddWithValue("$blocks", figure.Blocks.Count);
                command.Parameters.AddWithValue("$adjusted", (object?)verdict.Adjusted ?? DBNull.Value);
                command.Parameters.AddWithValue("$bar", verdict.Bar);
                command.Parameters.AddWithValue("$verdict", verdict.Verdict);
                command.Parameters.AddWithValue("$why", verdict.Why);
                command.Parameters.AddWithValue("$tested_on", throughs[at].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$run_id", runId);
                rows[at] = (long)(await command.ExecuteScalarAsync(cancellation))!;

                output.WriteLine(FormattableString.Invariant($"{Verb}: {verdict.Verdict}: {verdict.Why} {idea.Canonical}"));
            }

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = InsertRun;
                command.Parameters.AddWithValue("$run_id", runId);
                command.Parameters.AddWithValue("$stage", Verb);
                command.Parameters.AddWithValue("$started_at", Stamp(started));
                command.Parameters.AddWithValue("$ended_at", Stamp(clock.UtcNow));
                command.Parameters.AddWithValue("$rows", ideas.Count);
                command.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{ideas.Count} idea(s) tested together at the bar of 1 in {Math.Round(1 / IdeaTester.Bar):0}: {verdicts.Count(one => one.Verdict == IdeaTester.Passed)} passed, {verdicts.Count(one => one.Verdict == IdeaTester.NearMiss)} near misses, {verdicts.Count(one => one.Verdict == IdeaTester.Failed)} failed"));
                await command.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
        }

        Written = ideas.Select((idea, at) => (idea.Canonical, rows[at])).ToDictionary(one => one.Canonical, one => one.Item2, StringComparer.Ordinal);

        // Each idea that passed runs by itself from that night: registered as its setup's variant or queued.
        // see: A passed idea registers by itself as its setup's variant where it has room or a variant past its minimum makes room, and queues where none can go
        var desk = new SurvivorDesk(clock, databaseFile, dataRoot);

        for (var at = 0; at < ideas.Count; at++)
        {
            if (verdicts[at].Verdict == IdeaTester.Passed)
            {
                var admitted = await desk.AdmitAsync(rows[at], ideas[at], chosenOn[at], throughs[at], runId, cancellation);

                output.WriteLine($"{Verb}: survivor {admitted.Outcome}: {admitted.Why} {ideas[at].Canonical}");
            }
        }

        return 0;
    }

    // The setups the line before this one read, which a line reading the same takes as they stand: a search's lines differ by
    // their filter alone, which is read off the setups and never off the store.
    (string Read, List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)> Setups)? lastRead;

    async Task<List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)>> SetupsAsync(IdeaLine idea, CancellationToken cancellation)
    {
        var read = string.Join('|', idea.Index, idea.Family, idea.Filter is not null, SetupsSql(idea));

        if (lastRead is not { } held || held.Read != read)
        {
            lastRead = held = (read, await ReadSetupsAsync(idea, cancellation));
        }

        return held.Setups;
    }

    async Task<List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)>> ReadSetupsAsync(IdeaLine idea, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = SetupsSql(idea);
        command.Parameters.AddWithValue("$index", idea.Index);
        command.Parameters.AddWithValue("$family", idea.Family);
        command.Parameters.AddWithValue("$standing", LongLedger.StandingFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var readings = ReadingsOf(idea);
        var rows = new List<(PlanPointTest.FlaggedSetup, IdeaSetup)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            double? Price(int column) => reader.IsDBNull(column) ? null : Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));

            var session = DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var values = new Dictionary<string, double>(StringComparer.Ordinal);

            for (var at = 0; at < readings.Count; at++)
            {
                if (!reader.IsDBNull(9 + at))
                {
                    values[readings[at]] = reader.GetDouble(9 + at);
                }
            }

            if (idea.Filter is not null)
            {
                IdeaFilter.AddStopMoves(values, Price(3), Price(4));
            }

            rows.Add((
                new PlanPointTest.FlaggedSetup(reader.GetString(0), reader.GetString(1), session, Price(3) ?? 0, Price(4) ?? 0, Price(5), Price(6), reader.GetInt32(7), reader.IsDBNull(8) ? null : reader.GetDouble(8)),
                new IdeaSetup(reader.GetString(1), session, values)));
        }

        return rows;
    }

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
