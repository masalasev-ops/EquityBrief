using System.Globalization;
using System.Text;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Research;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// One step of the monthly run: its name and its work, which is handed the run's id and says whether it held and why,
// whether its work takes the drain's lock itself as it writes, which the run then leaves it to take, and whether it asks the
// local model.
public sealed record MonthlyStep(string Name, Func<string, CancellationToken, Task<(bool Held, string Words)>> Work, bool TakesTheLock = false, bool AsksTheModel = false);

// What a monthly run did: the steps it ran and their words, the steps an earlier try of the month had already held,
// and the step it stopped on, none where every step held.
public sealed record MonthlyOutcome(string RunId, IReadOnlyList<(string Step, string Words)> Ran, IReadOnlyList<string> Skipped, string? Stopped);

// The monthly run. On the first Saturday of a month, from a clean copy of main's commit, it runs its steps in order:
// the SEC's facts asked whole, from 21.12 with the quarters of each member whose filer is none or not the SEC's own
// asked again first and each report the archive's facts answer carries no figure of read from its instance after; from
// 21.12 the dividends of each member no run has kept one for; every index's history computed again beside the standing one and written only where no
// family on any index loses its benchmarks beyond the tolerance, the standing history kept and the run stopped with
// the counts otherwise; each index's point-in-time check; which readings go with winners on each index; from 20.9 the
// idea generator on each index; each index's tester run with its engines inside it; each index's per-rule test; and the
// month's report, which names for each family on each index the one proposal the run puts to the operator, the
// strongest that passed, or that none passed. Each step writes one row on the run log under a stage of its own; a step
// that does not hold stops the run with why, and a run started again for the month goes on from the first step no try
// of the month held and runs every step from it. Before each step it waits while the night holds its lock or the
// night's window is open, and it holds the drain's lock, which the store's copy holds while it copies, for as long as
// the step runs, but for a step whose work takes that lock itself as it writes, since a run holding the lock while its
// step waits for it would wait for ever. It makes no request and calls no model of its own; the facts step asks the
// SEC's archive, free, as the whole refresh does, and the provider for the filers' quarters, the dividends step the
// provider, each stating its weighted calls before its first request, and the generator's step asks the local model on
// a row of its own.
// see: The monthly run asks the quarters of each member whose filer is none or not the SEC's own and the dividends of each member none were kept for, each ask stated before the first
// see: The monthly run refreshes the SEC's facts and writes each index's history again before its point-in-time check, and puts at most one proposal a family an index to the operator
// see: The monthly run writes the history again only where no family on any index loses more than half a per cent of its benchmarks or ten setups
// Each step says when it starts, says every ten minutes while it runs that it still runs and how long it has run, and
// says how long it took when it ends.
// see: The monthly run writes its own stamped log and says every ten minutes that a step still runs
// Given hours, it starts no step outside them nor beside the runs that follow a night, each step read against how long its
// newest run took, and while it waits for them it holds nothing.
// see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days
public sealed class MonthlyRun(IClock clock, string databaseFile, string dataRoot, TextWriter output, IReadOnlyList<MonthlyStep> steps, Func<TimeSpan, CancellationToken, Task>? wait = null, Func<TimeSpan, CancellationToken, Task>? beat = null) : IComponent
{
    // How often a step that is still running says so.
    public static readonly TimeSpan Beat = TimeSpan.FromMinutes(10);

    // The step's own lines and the beat's lines come from two threads, so one writer orders them.
    readonly TextWriter said = TextWriter.Synchronized(output);

    // This run's own file, let go while it waits for its hours.
    RunningWork? named;

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.LoopRun, Touch.Read),
            new StoreTouch(Store.LoopProposal, Touch.Read),
            new StoreTouch(Store.LoopTest, Touch.Read),
            new StoreTouch(Store.LoopRule, Touch.Read),
            new StoreTouch(Store.LoopRuleYear, Touch.Read),
            new StoreTouch(Store.LoopDecision, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.TakeProfitDay, Touch.Read),
            new StoreTouch(Store.TakeProfitVariant, Touch.Read),
            new StoreTouch(Store.TakeProfitTrade, Touch.Read),
            new StoreTouch(Store.StopDay, Touch.Read),
            new StoreTouch(Store.StopVariant, Touch.Read),
            new StoreTouch(Store.StopTrade, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: []);

    public const string Verb = RunningWork.Monthly;

    // Each step's row carries this before the step's own name.
    public const string StagePrefix = "loop-month-";

    // The loop's folder under the data root, a folder a month beneath it holding the month's report.
    public const string Folder = "loop";

    public const string ReportFile = "report.txt";

    // How long a step is taken to run when the night's window is read, so none starts that would run into it, and against the
    // run's hours where no run of the step is stored.
    public static readonly TimeSpan StepEstimate = TimeSpan.FromMinutes(30);

    public static readonly TimeSpan Poll = SetupLedger.Poll;

    public static IReadOnlyList<string> Indices { get; } = [IndexFamilies.LargeIndex, "MID", "SML"];

    // The steps' names in the order they run: the facts, the dividends no run kept, the indices' history written again
    // together, each index's check, which readings go with winners on each index, the idea generator on each index, each
    // index's tester run, each index's per-rule test, from 23.2 the one verdict across the three indices, and the report.
    // see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule
    public static IReadOnlyList<string> StepNames { get; } =
    [
        "facts",
        "dividends",
        "history",
        .. Indices.Select(index => "check-" + index),
        .. Indices.Select(index => "links-" + index),
        .. Indices.Select(index => "ideas-" + index),
        .. Indices.Select(index => "test-" + index),
        .. Indices.Select(index => "rules-" + index),
        Pooled,
        "report",

        // Each case standing stored with its figures, before the long test so that test stays last.
        // see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words
        PromotionCaseStore.Step,

        // From 23.7 the long test, last, so its failure holds nothing the report needs.
        // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
        WalkForwardTester.LongStep,
    ];

    // The step summing each family's rules across the three indices after their own per-rule tests.
    public const string Pooled = "pooled";

    public static string RunOf(string month, DateTimeOffset started) =>
        FormattableString.Invariant($"{Verb}-{month}-{started:yyyyMMddTHHmmssZ}");

    // The month a run is for where none is named: the month of the session date the clock reads.
    public static string MonthOf(IClock clock) => clock.SessionDateAt(clock.UtcNow).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    // The steps any try of the month held.
    const string HeldBefore = "SELECT DISTINCT stage FROM run_log WHERE run_id LIKE $month AND stage LIKE $prefix AND outcome = 'ok';";

    // The newest run of a step that held, whatever its month.
    const string NewestOfTheStep = "SELECT started_at, ended_at FROM run_log WHERE stage = $stage AND outcome = 'ok' AND ended_at IS NOT NULL ORDER BY started_at DESC LIMIT 1;";

    const string AppendRow = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, 0, 0, 0, '0', $detail);";

    // Each index's newest tester run for the month.
    const string RunsOfTheMonth = @"
        SELECT r.index_code, r.run_id FROM loop_run r
        WHERE r.month = $month AND r.rowid = (SELECT MAX(s.rowid) FROM loop_run s WHERE s.month = r.month AND s.index_code = r.index_code);";

    // A run's proposals with the blocks the same change was last declined over on an earlier run, which hold one back.
    const string ProposalsOf = @"
        SELECT p.family, p.proposal, p.words, p.current_words, p.unit, p.units, p.blocks, p.adjusted, p.gate, p.stable, p.counted, p.better, p.trimmed, p.counts, p.detectable, p.stable_folds, p.passed, p.finding, p.change,
            (SELECT MAX(q.blocks) FROM loop_decision e
                JOIN loop_proposal q ON q.run_id = e.run_id AND q.index_code = e.index_code AND q.family = e.family AND q.proposal = e.proposal
                WHERE e.decision = 'declined' AND e.index_code = p.index_code AND e.family = p.family AND e.proposal = p.proposal AND e.run_id <> p.run_id
                    AND COALESCE(q.change, '') = COALESCE(p.change, '')), p.rule_left_out, p.change_left_out
        FROM loop_proposal p WHERE p.run_id = $run_id ORDER BY p.family, p.proposal;";

    // From 20.8 a put proposal's test years, a rule's per-rule test of the month on an index with its test years, and the
    // local model's cutoff, which a change or a rule reading a release reading is split at in the report.
    const string ProposalYears = "SELECT year, proposed_units, proposed_total, current_total FROM loop_test WHERE run_id = $run_id AND family = $family AND proposal = $proposal ORDER BY year;";

    const string RulesOfTheMonth = @"
        SELECT r.run_id, r.family, r.rule, r.words, r.passed, r.why FROM loop_rule r
        WHERE r.month = $month AND r.index_code = $index
          AND r.run_id = (SELECT s.run_id FROM loop_rule s WHERE s.month = $month AND s.index_code = $index AND s.history = 'standing' ORDER BY s.rowid DESC LIMIT 1)
        ORDER BY r.rowid;";

    const string RuleYears = "SELECT year, units, total, compared_total FROM loop_rule_year WHERE run_id = $run_id AND index_code = $index AND family = $family AND rule = $rule ORDER BY year;";

    const string ModelCutoff = "SELECT cutoff FROM reading_pin WHERE history_completed_at IS NOT NULL ORDER BY id DESC LIMIT 1;";

    // A proposal's test years on its run, each year's units and the proposal's and the rule's totals.
    static async Task<List<(int Year, int Units, double Proposed, double Current)>> YearsAsync(SqliteConnection connection, string run, LoopProposalRow proposal, CancellationToken cancellation)
    {
        var years = new List<(int, int, double, double)>();

        await using var command = Command(connection, ProposalYears, [("$run_id", run), ("$family", proposal.Family), ("$proposal", proposal.Proposal)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            years.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetDouble(2), reader.GetDouble(3)));
        }

        return years;
    }

    public async Task<MonthlyOutcome> RunAsync(string month, CancellationToken cancellation = default)
    {
        named = RunningWork.Begin(dataRoot, Verb, waited: true);

        try
        {
            return await StepsAsync(month, cancellation);
        }
        finally
        {
            named?.Dispose();
        }
    }

    async Task<MonthlyOutcome> StepsAsync(string month, CancellationToken cancellation)
    {
        var started = clock.UtcNow;
        var runId = RunOf(month, started);
        var pause = wait ?? Task.Delay;
        var held = await HeldAsync(month, cancellation);
        var ran = new List<(string, string)>();
        var skipped = new List<string>();

        said.WriteLine($"{Verb}: the run for {month}, {runId}");

        // A step an earlier try held is passed over only before the first step no try held. From that one every step
        // runs, since a step that held before that one ran read what it has since written again: a check held before
        // the history was written again is a check of a history that no longer stands.
        // see: A monthly run started again runs every step from the first one no try of the month held
        var goingOn = false;

        foreach (var step in steps)
        {
            if (!goingOn && held.Contains(StagePrefix + step.Name))
            {
                skipped.Add(step.Name);
                said.WriteLine($"{Verb}: {step.Name} held on an earlier try of the month, so it is not run again");

                continue;
            }

            goingOn = true;

            var (stepStarted, drain) = await StartAsync(step, pause, cancellation);
            bool stood;
            string words;

            using (drain)
            {
                said.WriteLine($"{Verb}: {step.Name} started");

                using var beating = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                var beats = BeatAsync(step.Name, stepStarted, beating.Token);

                try
                {
                    (stood, words) = await step.Work(runId, cancellation);
                }
                catch (Exception failure) when (failure is SqliteException or InvalidOperationException or IOException or ArgumentException or HttpRequestException)
                {
                    (stood, words) = (false, $"{failure.GetType().Name}: {failure.Message}");
                }
                finally
                {
                    await beating.CancelAsync();
                    await beats;
                }
            }

            await AppendAsync(runId, StagePrefix + step.Name, stepStarted, stood ? "ok" : "failed", words, cancellation);
            ran.Add((step.Name, words));
            said.WriteLine($"{Verb}: {step.Name} {(stood ? "held" : "did not hold")} in {Minutes(clock.UtcNow - stepStarted)} min: {words}");

            if (!stood)
            {
                said.WriteLine($"{Verb}: stopped on {step.Name}; run it again for {month} to go on from that step");

                return new MonthlyOutcome(runId, ran, skipped, step.Name);
            }
        }

        said.WriteLine($"{Verb}: every step of {month} held in {Minutes(clock.UtcNow - started)} min");

        return new MonthlyOutcome(runId, ran, skipped, null);
    }

    // The month's report: for each index the tester ran on for the month, each family's one proposal put to the
    // operator, the strongest that passed, with its change in words and its figures, or that none passed, the families in
    // Tonight's order of their cards; written into the month's folder under the data root, a run again writing it over
    // the one before. Says which indices hold no run for the month.
    public async Task<(bool Held, string Words)> ReportAsync(string month, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var runs = new Dictionary<string, string>(StringComparer.Ordinal);

        await using (var command = Command(connection, RunsOfTheMonth, [("$month", month)]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                runs[reader.GetString(0)] = reader.GetString(1);
            }
        }

        var text = new StringBuilder();
        var put = 0;
        DateOnly? cutoff = null;

        await using (var command = Command(connection, ModelCutoff, []))
        {
            if (await command.ExecuteScalarAsync(cancellation) is string day)
            {
                cutoff = DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
        if (month == TakeProfitDue.DecidedAt.ToString("yyyy-MM", CultureInfo.InvariantCulture))
        {
            var paper = new PaperReads(databaseFile);
            var day = clock.SessionDateAt(clock.UtcNow);

            // see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
            foreach (var line in TakeProfitSaid.Report(await paper.TakeProfitAccountsAsync(), day).Concat(StopsSaid.Report(await paper.StopAccountsAsync(), day)))
            {
                text.AppendLine(line);
            }
        }

        text.AppendLine(FormattableString.Invariant($"The monthly run for {month}, written {clock.UtcNow:yyyy-MM-dd HH:mm} UTC."));
        text.AppendLine("Each family on each index puts at most one proposal to you: the strongest that passed the tester, by its adjusted p-value.");

        foreach (var index in Indices)
        {
            text.AppendLine();

            if (!runs.TryGetValue(index, out var run))
            {
                text.AppendLine($"The {DecisionCards.NameOf(index)}: no tester run for {month}.");

                continue;
            }

            var proposals = new List<LoopProposalRow>();
            var heldBack = new HashSet<string>(StringComparer.Ordinal);

            await using (var command = Command(connection, ProposalsOf, [("$run_id", run)]))
            await using (var reader = await command.ExecuteReaderAsync(cancellation))
            {
                while (await reader.ReadAsync(cancellation))
                {
                    if (!reader.IsDBNull(19) && !LoopDecisions.PutAgain(reader.GetInt32(19), reader.GetInt32(6), passedNow: true))
                    {
                        heldBack.Add(reader.GetString(0) + "|" + reader.GetString(1));
                    }

                    proposals.Add(new LoopProposalRow(
                        reader.GetString(0),
                        reader.GetString(1),
                        reader.IsDBNull(2) ? null : reader.GetString(2),
                        reader.GetString(3),
                        reader.GetString(4),
                        reader.GetInt32(5),
                        reader.GetInt32(6),
                        reader.IsDBNull(7) ? null : reader.GetDouble(7),
                        reader.GetInt64(8) == 1,
                        reader.GetInt64(9) == 1,
                        reader.GetInt32(10),
                        reader.GetInt32(11),
                        reader.IsDBNull(12) ? null : reader.GetDouble(12),
                        reader.GetInt64(13) == 1,
                        reader.IsDBNull(14) ? null : reader.GetDouble(14),
                        reader.GetInt32(15),
                        reader.GetInt64(16) == 1,
                        reader.IsDBNull(17) ? null : reader.GetString(17),
                        reader.IsDBNull(18) ? null : reader.GetString(18))
                    {
                        LeftOut = LeftOutCounts.Of(reader.IsDBNull(20) ? null : reader.GetInt32(20), reader.IsDBNull(21) ? null : reader.GetInt32(21)),
                    });
                }
            }

            text.AppendLine($"The {DecisionCards.NameOf(index)}, run {run}:");

            // From 21.5 the families in the order Tonight draws their cards, as the Loop page draws them.
            // see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night
            foreach (var family in proposals.GroupBy(proposal => proposal.Family).OrderBy(group => LoopDecisions.LoopOrderOf(group.Key)).ThenBy(group => group.Key, StringComparer.Ordinal))
            {
                var passed = family.Count(proposal => proposal.Passed);

                // From the 20.8 correction of 2026-10-19 each passing proposal reading a release reading that the local
                // model's cutoff holds back, put to no one and said so with its test years on both sides of the cutoff.
                // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
                var byCutoff = new List<(LoopProposalRow Proposal, CutoffSides Sides)>();

                if (cutoff is { } cut)
                {
                    foreach (var reading in family.Where(proposal => proposal.Passed && proposal.Change is not null && ReleaseJudging.Reads(proposal.Words)))
                    {
                        var years = await YearsAsync(connection, run, reading, cancellation);

                        if (LoopDecisions.HeldByCutoff(reading.Words, years, cut))
                        {
                            byCutoff.Add((reading, LedgerReleases.Split(years, cut)));
                        }
                    }
                }

                if (LoopDecisions.PutOf(family, proposal => heldBack.Contains(proposal.Family + "|" + proposal.Proposal) || byCutoff.Any(held => held.Proposal.Proposal == proposal.Proposal)) is { } one)
                {
                    put++;
                    text.AppendLine(FormattableString.Invariant(
                        $"  {family.Key}: put to you, {one.Proposal}: {one.Words ?? "no change in words"}; its adjusted p {one.Adjusted:0.####} against {LoopGate.Bar:0.####}, better in {one.Better} of {one.Counted} counted years, over {one.Units} units in {one.Blocks} blocks."));
                    text.AppendLine("    " + LeftOutCounts.Said(one.LeftOut) + ".");

                    // From 20.8 a change reading a release reading, its test years before the local model's cutoff and
                    // after it.
                    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
                    if (cutoff is { } day && ReleaseJudging.Reads(one.Words))
                    {
                        text.AppendLine("    " + CutoffLine(LedgerReleases.Split(await YearsAsync(connection, run, one, cancellation), day), day, one.Unit));
                    }
                }
                else if (passed == 0)
                {
                    text.AppendLine(FormattableString.Invariant($"  {family.Key}: none of its {family.Count()} proposals passed."));
                }
                else
                {
                    text.AppendLine(FormattableString.Invariant($"  {family.Key}: {passed} of its {family.Count()} proposals passed and none is put to you, each stating no change, declined before over as many blocks as this run reads or held back by the local model's cutoff."));
                }

                foreach (var (proposal, sides) in byCutoff)
                {
                    text.AppendLine($"  {family.Key}: {proposal.Proposal}: {proposal.Words}. {LoopDecisions.HeldByCutoffWords(cutoff!.Value)}");
                    text.AppendLine("    " + CutoffLine(sides, cutoff.Value, proposal.Unit));
                }
            }

            // From 20.8 each rule of the index reading a release reading, its per-rule test of the month with its test
            // years before the local model's cutoff and after it.
            if (cutoff is { } split)
            {
                var rules = new List<(string Run, string Family, string Rule, bool Passed, string? Why)>();

                await using (var command = Command(connection, RulesOfTheMonth, [("$month", month), ("$index", index)]))
                await using (var reader = await command.ExecuteReaderAsync(cancellation))
                {
                    while (await reader.ReadAsync(cancellation))
                    {
                        if (ReleaseJudging.Reads(reader.GetString(3)))
                        {
                            rules.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(4) == 1, reader.IsDBNull(5) ? null : reader.GetString(5)));
                        }
                    }
                }

                foreach (var (ruleRun, family, rule, passedTest, why) in rules)
                {
                    var years = new List<(int, int, double, double)>();

                    await using (var command = Command(connection, RuleYears, [("$run_id", ruleRun), ("$index", index), ("$family", family), ("$rule", rule)]))
                    await using (var reader = await command.ExecuteReaderAsync(cancellation))
                    {
                        while (await reader.ReadAsync(cancellation))
                        {
                            years.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetDouble(2), reader.GetDouble(3)));
                        }
                    }

                    text.AppendLine(why is not null
                        ? $"  {family}, {rule}: reads the release readings; its per-rule test names it not testable, {why}; {RuleVerdict.Judged}."
                        : $"  {family}, {rule}: reads the release readings; its per-rule test {(passedTest ? "passed" : "did not pass")}. " + CutoffLine(LedgerReleases.Split(years, split), split, "risks"));
                }
            }
        }

        var folder = Path.Combine(dataRoot, Folder, month);

        Directory.CreateDirectory(folder);

        var report = Path.Combine(folder, ReportFile);

        File.WriteAllText(report, text.ToString());

        return (true, FormattableString.Invariant($"{put} proposal(s) put to you over {runs.Count} index run(s), the report in {Folder}/{month}/{ReportFile}"));
    }

    // From 20.8 a change's or a rule's total less the one it is set against, on each side of the local model's cutoff, and
    // from 21.17 the side it is judged on first, the years before printed beside it as read by a model trained after them.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    // see: A rule or a change reading a release reading is judged on the test years from the model's cutoff's year alone, the earlier years printed beside it
    public static string CutoffLine(CutoffSides sides, DateOnly cutoff, string unit)
    {
        static string Side(IReadOnlyList<int> years, int units, double difference, string unit) =>
            years.Count == 0
                ? "no test year"
                : FormattableString.Invariant($"{(years.Count == 1 ? years[0].ToString(CultureInfo.InvariantCulture) : $"{years.Min()} to {years.Max()}")}, {Core.SignedFigure.Of(difference, "0.000")} {unit} over {units} units");

        return FormattableString.Invariant($"Judged on the test years from the local model's cutoff of {cutoff:yyyy-MM-dd} alone: ")
            + Side(sides.AfterYears, sides.AfterUnits, sides.AfterProposed - sides.AfterCurrent, unit)
            + "; beside it, the years before, " + ReleaseJudging.TrainedAfter + ": "
            + Side(sides.BeforeYears, sides.BeforeUnits, sides.BeforeProposed - sides.BeforeCurrent, unit)
            + ".";
    }

    async Task<IReadOnlySet<string>> HeldAsync(string month, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = Command(connection, HeldBefore, [("$month", $"{Verb}-{month}-%"), ("$prefix", StagePrefix + "%")]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var held = new HashSet<string>(StringComparer.Ordinal);

        while (await reader.ReadAsync(cancellation))
        {
            held.Add(reader.GetString(0));
        }

        return held;
    }

    // A step's start: once the night lets it and, where hours are given, once they do, with the drain's lock where the step leaves
    // that to the run. Each wait may outlast what the other allowed, the lock's among them, so both are asked again after one.
    async Task<(DateTimeOffset Started, IDisposable? Drain)> StartAsync(MonthlyStep step, Func<TimeSpan, CancellationToken, Task> pause, CancellationToken cancellation)
    {
        while (true)
        {
            await WaitForTheNightAsync(pause, cancellation);

            var length = MonthlyHours.Given(dataRoot) ? await ExpectedAsync(step, cancellation) : TimeSpan.Zero;

            if (Until(step, length) is not null)
            {
                await WaitForItsHoursAsync(step, length, pause, cancellation);

                continue;
            }

            var started = clock.UtcNow;
            var drain = step.TakesTheLock ? null : await DrainLock.AcquireAsync(dataRoot, () => pause(Poll, cancellation), cancellation);

            if (Until(step, length) is null)
            {
                return (started, drain);
            }

            drain?.Dispose();
        }
    }

    // What holds a step back where hours are given, and nothing where none are: the hours themselves, or a run that follows a
    // night still going or waiting to begin.
    string? Until(MonthlyStep step, TimeSpan length) =>
        !MonthlyHours.Given(dataRoot) ? null
            : MonthlyHours.Until(dataRoot, clock, length, step.AsksTheModel)
                ?? ((HandRuns.Going(dataRoot) ?? RunningWork.WaitingToFollowTheNight(dataRoot)) is { } going ? going + " has finished" : null);

    async Task WaitForItsHoursAsync(MonthlyStep step, TimeSpan length, Func<TimeSpan, CancellationToken, Task> pause, CancellationToken cancellation)
    {
        string? told = null;

        using (RunningWork.Waiting(dataRoot, Verb))
        {
            named?.Dispose();
            named = null;

            while (Until(step, length) is { } until)
            {
                if (told != until)
                {
                    said.WriteLine($"{Verb}: {step.Name}, put at {Minutes(length)} min, waits until {until}");
                    told = until;
                }

                await pause(Poll, cancellation);
            }

            named = RunningWork.Begin(dataRoot, Verb, waited: true);
        }
    }

    // How long a step is put at against the run's hours: what its newest run that held took, and twice that where the run had every
    // processor and its time was the processors' and not the local model's.
    async Task<TimeSpan> ExpectedAsync(MonthlyStep step, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = Command(connection, NewestOfTheStep, [("$stage", StagePrefix + step.Name)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation))
        {
            return StepEstimate;
        }

        var began = DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var took = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal) - began;

        return began < JobLimits.HeldFrom && !step.AsksTheModel ? 2 * took : took;
    }

    async Task WaitForTheNightAsync(Func<TimeSpan, CancellationToken, Task> pause, CancellationToken cancellation)
    {
        var told = false;

        while (SetupLedger.MustWait(clock.UtcNow, NightLock.Holder(dataRoot) is not null, StepEstimate))
        {
            if (!told)
            {
                said.WriteLine(NightLock.Holder(dataRoot) is { } holder ? $"{Verb}: waiting while {holder} holds the night's lock" : $"{Verb}: pausing for the night's window");
                told = true;
            }

            await pause(Poll, cancellation);
        }

        await HandRuns.GiveWayAsync(dataRoot, Verb, said, pause, cancellation: cancellation);
    }

    // Until the step ends, a line every beat naming the step and the whole minutes it has run. The beat's wait is taken
    // after a yield, so a wait that returns at once cannot hold the step's own thread.
    async Task BeatAsync(string name, DateTimeOffset started, CancellationToken cancellation)
    {
        var sleep = beat ?? Task.Delay;

        try
        {
            while (true)
            {
                await Task.Yield();
                await sleep(Beat, cancellation);
                cancellation.ThrowIfCancellationRequested();
                said.WriteLine($"{Verb}: {name} still running, {Minutes(clock.UtcNow - started)} min in");
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    static string Minutes(TimeSpan span) => ((long)Math.Floor(span.TotalMinutes)).ToString(CultureInfo.InvariantCulture);

    async Task AppendAsync(string runId, string stage, DateTimeOffset started, string outcome, string detail, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = Command(connection, AppendRow,
        [
            ("$run_id", runId), ("$stage", stage), ("$started_at", Stamp(started)), ("$ended_at", Stamp(clock.UtcNow)),
            ("$outcome", outcome), ("$detail", detail),
        ]);

        await command.ExecuteNonQueryAsync(cancellation);
    }

    static SqliteCommand Command(SqliteConnection connection, string sql, IReadOnlyList<(string Name, object Value)> parameters)
    {
        var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    static string Stamp(DateTimeOffset instant) => instant.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
}
