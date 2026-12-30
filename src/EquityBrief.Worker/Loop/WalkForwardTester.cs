using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Research;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// The walk-forward tester by hand on one index: Part 0's procedures and the engines, each run inside every fold on the
// years before its test year and scored on that year against the index's current rule, the learned score alone learning
// on the ledger's setups of all three indices and tested on the index's own year, the proposals tested for one rule read
// together by the gate's step-down and each by its three screens; then the run, each proposal and each fold's test year
// written in one transaction under the drain's lock with every score it fitted. It reads the pulled history as the sweeps
// read it and writes only its own tables; it waits for no night but refuses to start inside the night's window or while a
// night holds the store.
// see: A fitted statistical model is a rule
// see: A change is adopted only on test years the proposal never saw, and a search is judged as a procedure run year by year
// see: A proposal passes the tester on a block sign-flip test of its total edge after costs against the current rule, corrected within a run and held to a fixed bar across runs
// see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule
public sealed partial class WalkForwardTester(IClock clock, string databaseFile, string dataRoot, TextWriter output, Func<TimeSpan, CancellationToken, Task>? pause = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.Calendar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.PulledEarnings, Touch.Read),
            new StoreTouch(Store.PulledSurprise, Touch.Read),
            new StoreTouch(Store.PulledMarketBar, Touch.Read),
            new StoreTouch(Store.PulledCompany, Touch.Read),
            new StoreTouch(Store.PulledShares, Touch.Read),
            new StoreTouch(Store.PulledSplit, Touch.Read),
            new StoreTouch(Store.PulledRevenue, Touch.Read),
            new StoreTouch(Store.PulledMember, Touch.Read),
            new StoreTouch(Store.PulledIncome, Touch.Read),
            new StoreTouch(Store.PulledSnapshot, Touch.Read),
            new StoreTouch(Store.PulledHolding, Touch.Read),
            new StoreTouch(Store.GateResult, Touch.Read),
            new StoreTouch(Store.HeavyweightNight, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.FiledFact, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.LoopRun, Touch.Insert),
            new StoreTouch(Store.LoopProposal, Touch.Insert),
            new StoreTouch(Store.LoopTest, Touch.Insert),
            new StoreTouch(Store.LoopFinding, Touch.Insert),
            new StoreTouch(Store.LoopReading, Touch.Insert),
            new StoreTouch(Store.LoopModel, Touch.Read | Touch.Insert),
            new StoreTouch(Store.LoopReference, Touch.Insert),
            new StoreTouch(Store.LoopRule, Touch.Read | Touch.Insert),
            new StoreTouch(Store.LoopRuleYear, Touch.Read | Touch.Insert),
            new StoreTouch(Store.LoopRuleUnit, Touch.Read | Touch.Insert),
            new StoreTouch(Store.BookRecord, Touch.Insert),
            new StoreTouch(Store.LoopLink, Touch.Insert),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.RecipeReading, Touch.Read),
            new StoreTouch(Store.ProvisionalSetting, Touch.Read),
            new StoreTouch(Store.FilterVersion, Touch.Read),
            new StoreTouch(Store.ShapeProposal, Touch.Read),
            new StoreTouch(Store.LoopIdea, Touch.Read),
            new StoreTouch(Store.ReleaseDocument, Touch.Read),
            new StoreTouch(Store.ReleaseReading, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.ReleaseAnswerEdge, Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Verb = "loop-test";

    // The verb the idea generator runs under, whose prompts the tester's own read of an index makes.
    public const string IdeasVerb = "loop-ideas";

    // How long a run is allowed for before the night's window, which it does not start inside.
    public static readonly TimeSpan Expected = TimeSpan.FromHours(1);

    // The indices a run reads: the S&P 400 and 600, which Part 0's procedures searched, and the S&P 500, whose proposals
    // come from the engines alone.
    public static IReadOnlyList<string> Indices { get; } = ["GSPC", "MID", "SML"];

    public const string LargeIndex = "GSPC";

    // From the 24.19 correction of 2026-11-27 the swing families on an index a registered rule of orders by the expected
    // value of the setups like each listing, which a long run's pool is read for.
    public static IReadOnlyList<string> ExpectedFamilies(IReadOnlyList<Core.Candidates.RegisterRow> standing, string index) =>
    [
        .. LikeFamilies.Where(family => Core.Candidates.CandidateFamily.In(standing, Core.Loop.LoopDecisions.RegisterFamilyOf(index, family))
            .Any(row => Core.Loop.RuleHooks.Of(Core.Candidates.CandidateEvaluator.Read(row.Parameters)).ReadsExpected)),
    ];

    // The families the pool of settled setups holds, as the standing pool reads them.
    static readonly string[] LikeFamilies = [Core.Families.SetupFamilies.Pullback, Core.Families.BreakoutRule.Name, Core.Families.DriftRule.Name, Core.Families.DipRule.Name];

    // Whether a family on an index holds a registered variant, which the long test walks before a family holding none.
    static bool HoldsVariant(IReadOnlyList<Core.Candidates.RegisterRow> standing, string index, string family) =>
        Core.Candidates.CandidateFamily.In(standing, Core.Loop.LoopDecisions.RegisterFamilyOf(index, family)).Any(row => !Core.Candidates.FamilyRecords.IsLive(row.Candidate));

    // On the operator's ruling of 2026-11-15 on the shapes each live book's record box, written by the books' test.
    // see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen
    const string InsertBookRecord = @"
        INSERT INTO book_record (run_id, index_code, family, rule, exit_words, from_year, through, months, points)
        VALUES ($run_id, $index, $family, $rule, $exit, $from, $through, $months, $points);";

    static readonly TimeSpan Poll = TimeSpan.FromSeconds(30);

    const string InsertRun = @"
        INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds)
        VALUES ($run_id, $month, $index_code, $through, $started_at, $ended_at, $folds);
    ";

    const string InsertProposal = @"
        INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change, rule_left_out, change_left_out)
        VALUES ($run_id, $index_code, $family, $proposal, $words, $current_words, $unit, $units, $blocks, $adjusted, $gate, $stable, $counted, $better, $trimmed, $counts, $detectable, $stable_folds, $passed, $finding, $change, $rule_left_out, $change_left_out);
    ";

    const string InsertReference = @"
        INSERT INTO loop_reference (run_id, index_code, family, place, entered, edge)
        VALUES ($run_id, $index_code, $family, $place, $entered, $edge);
    ";

    const string InsertFinding = @"
        INSERT INTO loop_finding (run_id, index_code, family, figure, value, trades, words)
        VALUES ($run_id, $index_code, $family, $figure, $value, $trades, $words);
    ";

    const string InsertReading = @"
        INSERT INTO loop_reading (run_id, index_code, family, reading, units, winners, losers, winners_median, losers_median, deciles)
        VALUES ($run_id, $index_code, $family, $reading, $units, $winners, $losers, $winners_median, $losers_median, $deciles);
    ";

    const string InsertModel = @"
        INSERT INTO loop_model (run_id, index_code, family, kind, year, learned_from, learned_before, setups, readings, parameters, hash, pin, words)
        VALUES ($run_id, $index_code, $family, $kind, $year, $learned_from, $learned_before, $setups, $readings, $parameters, $hash, $pin, $words);
    ";

    // A family's finished setups on all three indices, each with the session its path ended on, its edge in risks, the
    // stop's distance in typical moves and every reading, in the ledger's own key order.
    static readonly string FinishedSetups =
        "SELECT index_code, session_date, ended_on, edge, risk_moves, " + string.Join(", ", EquityBrief.Core.Ledger.LedgerReadings.All.Select(reading => reading.Column))
        + " FROM setup WHERE family = $family AND settled = 1 AND edge IS NOT NULL AND risk_moves IS NOT NULL AND ended_on IS NOT NULL"
        + " ORDER BY index_code, ticker, session_date;";

    const string FinishedCount = "SELECT COUNT(*) FROM setup WHERE family = $family AND settled = 1 AND edge IS NOT NULL AND risk_moves IS NOT NULL AND ended_on IS NOT NULL;";

    // From 21.5 a book family's finished setups, which hold no stop, the same way.
    static readonly string FinishedBookSetups =
        "SELECT index_code, session_date, ended_on, edge, risk_moves, " + string.Join(", ", EquityBrief.Core.Ledger.LedgerReadings.All.Select(reading => reading.Column))
        + " FROM setup WHERE family = $family AND settled = 1 AND edge IS NOT NULL AND ended_on IS NOT NULL"
        + " ORDER BY index_code, ticker, session_date;";

    const string FinishedBookCount = "SELECT COUNT(*) FROM setup WHERE family = $family AND settled = 1 AND edge IS NOT NULL AND ended_on IS NOT NULL;";

    // From 21.5 a book family's settled setups on an index, which its engines search, each with the session its holding
    // ended on and its edge, a fraction of the buy against an equal-weighted hold of the index's members.
    const string BookSetups = "SELECT ticker, session_date, ended_on, edge FROM setup WHERE index_code = $index AND family = $family AND settled = 1 AND edge IS NOT NULL AND ended_on IS NOT NULL ORDER BY session_date, ticker;";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows_written, 0, 0, '0', $detail);";

    const string InsertTest = @"
        INSERT INTO loop_test (run_id, index_code, family, proposal, year, complete, chosen, current_units, proposed_units, current_total, proposed_total)
        VALUES ($run_id, $index_code, $family, $proposal, $year, $complete, $chosen, $current_units, $proposed_units, $current_total, $proposed_total);
    ";

    // One proposal and its verdict, as the run writes them; from 17.15 a proposal of the learned score's challenger
    // passes only where its total edge is above the ridge score's proposal of its kind.
    public sealed record Tested(LoopProposalRead Proposal, LoopVerdict Verdict, bool? BeatsRidge = null)
    {
        // How many trades the rule and the change left out over the years the verdict was judged on.
        // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
        public LeftOutCounts? LeftOut { get; init; }

        public bool Passed => Verdict.Passes && Proposal.Words is not null && BeatsRidge != false;
    }

    // A run on an index for a month, written whole; with print, read and printed and nothing written.
    public Task<int> RunAsync(string index, string? month, CancellationToken cancellation = default, bool print = false) =>
        RunAsync(index, month, print, null, cancellation);

    // The prompts the idea generator puts for an index: each family rule's in each fold and over all finished data, made
    // from the history, the rules and the readings a run reads, with no procedure run and nothing written; none where the
    // run would refuse to start.
    // see: The idea generator proposes conditions in the winners' grammar by closed labels code turns into levels, judged as a procedure inside each fold
    public async Task<IReadOnlyList<IdeaAsk>?> IdeaAsksAsync(string index, CancellationToken cancellation = default)
    {
        var asks = new List<IdeaAsk>();

        return await RunAsync(index, null, true, asks, cancellation) == 0 ? asks : null;
    }

    async Task<int> RunAsync(string index, string? month, bool print, List<IdeaAsk>? asks, CancellationToken cancellation)
    {
        var verb = asks is null ? Verb : IdeasVerb;

        if (!Indices.Contains(index, StringComparer.Ordinal))
        {
            output.WriteLine($"{verb}: name an index with '--index', GSPC, MID or SML");

            return 2;
        }

        if (month is not null && !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            output.WriteLine($"{verb}: '--month' takes a month as yyyy-MM, not '{month}'");

            return 2;
        }

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            output.WriteLine($"{verb}: the night holds the store ({holder}); run it once the night has finished");

            return 2;
        }

        if (SweepRunner.InTheNightsWindow(clock.UtcNow, Expected))
        {
            output.WriteLine(FormattableString.Invariant($"{verb}: a run started now would reach the night's window, which begins at {SweepRunner.PauseFrom:hh\\:mm} UTC on a weekday; run it after the night"));

            return 2;
        }

        var started = clock.UtcNow;
        var runMonth = month ?? FormattableString.Invariant($"{started:yyyy-MM}");
        var history = new SweepHistory(databaseFile);
        var through = await history.NewestSessionAsync(cancellation);
        var large = index == LargeIndex;
        var inputs = large
            ? await history.ReadAsync(through, output.WriteLine, cancellation)
            : await history.ReadAsync(through, output.WriteLine, cancellation, index: index, asItStood: true);

        if (inputs.Names.Count == 0)
        {
            output.WriteLine($"{verb}: the store holds no member of the {DecisionCards.NameOf(index)}; pull them first with 'history-pull --members --index {index}', then their history");

            return 2;
        }

        var read = await ReadAsync(index, history, through, inputs, cancellation);

        if (read.Folds.Count == 0)
        {
            output.WriteLine(FormattableString.Invariant($"{verb}: the history ends {through:yyyy-MM-dd}, before the first test year, {LoopFolds.FirstTestYear}"));

            return 2;
        }

        // Part 0's procedures on the S&P 400 and 600; then each family a rule's hooks reach, the S&P 400's and 600's
        // provisional pullback, the S&P 500's swing filter with its shape clock's moves, and the breakout and the drift on
        // every index, read once and handed to the autopsy's exits,
        // to winners against losers, to the idea generator's stored answers and to the learned score, fitted on the
        // family's finished setups of all three indices; then the sector heavyweights' two exits on every index; each
        // family's proposals read together by the step-down. The generator's prompts are the rules' own and read no
        // procedure, so the generator's read runs none.
        var procedures = asks is null;
        var proposals = new List<LoopProposalRead>();
        var findings = new Dictionary<string, IReadOnlyList<AutopsyFigure>>(StringComparer.Ordinal);
        var spreads = new Dictionary<string, IReadOnlyList<ReadingSpread>>(StringComparer.Ordinal);
        var lay = procedures ? await HeavyweightLay.ReadAsync(read, history, through, output.WriteLine, cancellation) : null;

        // Each family is tested against the rule as it stands: at the setting an approval stored for it on its index where
        // one did, the S&P 500's breakout and drift at their own setting with the hooks it stores, and at its provisional
        // or its own setting otherwise. A family an approval set hooks on is not searched on its grid, whose walk reads no
        // hook.
        // see: An approved change is applied by the night's own build on the index it was approved on alone
        // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
        var standing = await StandingAsync(databaseFile, index, cancellation);

        // From 21.5 the families standing registered on the index, a frozen family on the S&P 400 or 600 tested against its
        // live rule at the levels it states and its grid not searched, since a frozen rule's setting moves only by a freeze.
        // see: The engines test a frozen rule at the levels it states, and a frozen rule's setting moves only by a freeze
        var standingRules = Core.Candidates.ShadowColumn.StandingAt(await RegisterAsync(databaseFile, cancellation), started);
        SweepHistoryInputs? largeRead = large ? inputs : null;

        // The S&P 500's three swing rules each at what its live registration states, the plan it buys and sells by and the
        // floor under its stop among it, so a change is measured against the rule the night trades.
        // see: A monthly test measures the rule trading at its start and the page names the revision it measured
        LoopChange? StandingOf(string family) =>
            large ? RuleTests.LargeStanding(family, LiveOn(standingRules, index, family), standing.GetValueOrDefault(family)) : standing.GetValueOrDefault(family);

        async Task<SweepHistoryInputs> LargeReadAsync() => largeRead ??= await IndexSweepRunner.OwnSwingRead.LargeAsync(history, through, output.WriteLine, cancellation);

        Core.Candidates.RegisterRow? FrozenOn(string family) => large ? null : LiveOn(standingRules, index, family);

        if (!large && procedures)
        {
            foreach (var family in new[] { BreakoutRule.Name, DriftRule.Name })
            {
                if (FrozenOn(family) is not null)
                {
                    output.WriteLine($"{Verb}: the {family}'s grid is not searched on the {DecisionCards.NameOf(index)}, since its live rule is frozen and {LoopDecisions.FrozenSettingRefused}");

                    continue;
                }

                if (standing.TryGetValue(family, out var stood) && stood.Hooks.Count > 0)
                {
                    output.WriteLine($"{Verb}: the {family}'s grid is not searched on the {DecisionCards.NameOf(index)}, since the rule stands at {stood.Words()} and the grid's walk reads no hook");

                    continue;
                }

                proposals.Add(LoopProcedures.Swing(read, family, output.WriteLine, standing.GetValueOrDefault(family)));
            }

            if (FrozenOn(HeavyweightRule.Name) is null)
            {
                proposals.AddRange(LoopProcedures.Heavyweights(read, lay!, output.WriteLine));
            }
        }

        var readings = await LoopReadings.ReadAsync(read, databaseFile, through, cancellation);
        var trees = await StoredTreesAsync(databaseFile, cancellation);
        var rules = new List<RuleWalk>();
        var market = await history.MarketAsync(through, cancellation);
        IdeaReplay? baseReplay = null;

        // A frozen family's live rule as the engines read it, or the line saying why none is read for it.
        void AddLive(string family, (RuleWalk? Walk, string? Why) live)
        {
            if (live.Walk is { } walk)
            {
                rules.Add(walk);
            }
            else
            {
                output.WriteLine($"{Verb}: no engine reads the {family} on the {DecisionCards.NameOf(index)}, since {live.Why}");
            }
        }

        // From 21.16 the pullback's and the dip's graded exposure at the floor the live rule's market check reads, walked
        // where each family's reading is laid out and proposed with the rule's other changes.
        // see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are
        var exposedWalks = new Dictionary<string, (IReadOnlyList<(int Entry, double? Edge)> Units, double Floor)>(StringComparer.Ordinal);

        if (!large)
        {
            baseReplay = SweepIdeasRunner.Read(read.Inputs, market, output.WriteLine).Replay;

            if (FrozenOn(SetupFamilies.Pullback) is { } pullbackLive)
            {
                // From 21.16 a live pullback stating a level only its search's own reading walks is read over that reading,
                // its round trip charged once as the per-rule test charges it.
                // see: Every change the engines propose is one its family's night reads, so each is put to the operator
                IndexSweepRunner.OwnPullbackRead? ownPullback = null;

                if (Core.Candidates.CandidateEvaluators.Find(pullbackLive.Evaluator) is Core.Candidates.IndexRuleCandidate pullbackEvaluator
                    && RuleTests.ReadsOwnSweep(pullbackEvaluator, Core.Candidates.CandidateEvaluator.Read(pullbackLive.Parameters)))
                {
                    output.WriteLine($"{Verb}: reading the {DecisionCards.NameOf(index)}'s pullback as its own search reads it, for its live rule stating a level the extended grid's walk does not read");
                    ownPullback = (await IndexSweepRunner.OwnPullbackRead.ReadAsync(read, await LargeReadAsync(), history, through, output.WriteLine, cancellation)).LeavingOutRefused();
                    ownPullback.Charge(1);
                }

                AddLive(SetupFamilies.Pullback, RuleTests.LivePullbackWalk(read, market, pullbackLive, output.WriteLine, readings, trees, baseReplay, ownPullback));

                if (procedures && RuleTests.PullbackExposedUnits(read, market, pullbackLive, ownPullback, output.WriteLine, readings, trees, baseReplay) is { } pulled)
                {
                    exposedWalks[SetupFamilies.Pullback] = pulled;
                }
            }
            else
            {
                rules.Add(RuleWalk.Pullback(read, market, output.WriteLine, standing.GetValueOrDefault(SetupFamilies.Pullback), readings, trees, candidates: baseReplay));
            }
        }
        else if (await OpenVersionAsync(databaseFile, cancellation) is { } open)
        {
            // The S&P 500's pullback, the swing filter at its open version's settings read by value with the hooks an
            // approval stored, and each move of the newest shape proposal written for that version a proposal of the run.
            // see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources
            var (replay, _, candidates) = SweepIdeasRunner.ReadWithCandidates(read.Inputs, market, output.WriteLine);
            var pullbacks = new LargePullback(replay.Series, candidates);

            baseReplay = replay;

            var pullbackRule = LiveOn(standingRules, index, SetupFamilies.Pullback);
            var traded = RuleTests.LargeSettings(pullbackRule, open.Settings);
            var tradeGate = pullbackRule is null ? PlanRule.Clear : RuleTests.PlanOf(Core.Candidates.CandidateEvaluator.Read(pullbackRule.Parameters));

            RuleWalk WalkAt(FilterSettings settings) =>
                RuleWalk.LargeSwingFilter(read, pullbacks, open.Version, settings, output.WriteLine, StandingOf(SetupFamilies.Pullback), readings, trees, plan: tradeGate);

            var filter = WalkAt(traded);

            rules.Add(filter);

            if (procedures && await ShapeMovesAsync(databaseFile, open.Version, cancellation) is { } shape)
            {
                proposals.AddRange(ShapeProcedures.Run(read, filter, WalkAt, traded, shape.Moves, shape.Id, output.WriteLine));
            }
        }

        // From 21.9 each frozen breakout's and drift's live rule and its sweep's own reading, which its graded exposure is
        // walked over.
        var exposedFrom = new Dictionary<string, (Core.Candidates.RegisterRow Live, IndexSweepRunner.OwnSwingRead? Own)>(StringComparer.Ordinal);

        foreach (var family in new[] { BreakoutRule.Name, DriftRule.Name })
        {
            if (FrozenOn(family) is not { } live)
            {
                rules.Add(RuleWalk.Swing(read, family, large, StandingOf(family), readings, trees));

                continue;
            }

            // A live rule stating a level the extended grid's walk does not read is walked over its sweep's own reading.
            var p = RuleTests.Unversioned(Core.Candidates.CandidateEvaluator.Read(live.Parameters));
            var own = Core.Candidates.CandidateEvaluators.Find(live.Evaluator) is Core.Candidates.IndexRuleCandidate evaluator && RuleTests.ReadsOwnSweep(evaluator, p)
                ? (await IndexSweepRunner.OwnSwingRead.ReadAsync(read, await LargeReadAsync(), family, history, through, evaluator is Core.Candidates.IndexDriftCandidate ? p.GetValueOrDefault(Core.Candidates.IndexDriftCandidate.StopFloorParameter) : 0, cancellation)).LeavingOutRefused()
                : null;

            AddLive(family, RuleTests.LiveSwingWalk(read, family, live, own, readings, trees));
            exposedFrom[family] = (live, own);
        }

        // From 21.5 the short-term dip where a rule of it stands on the index: its live rule's walk handed to every engine,
        // and its grid a procedure against that rule where it stands at no hook, which the grid's walk does not read. The
        // fundamentals-first family, which the night computes no longer, is read by no engine.
        // see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night
        if (LiveOn(standingRules, index, DipRule.Name) is { } dipLive)
        {
            var dipRead = IndexSweepRunner.DipRead.Of(read, await LargeReadAsync(), await history.SeriesOfAsync([IndexSweepRunner.DipFund(index), MarketCloses.Vix], through, cancellation)).LeavingOutRefused();
            var parameters = Core.Candidates.DipCandidate.Renamed(Core.Candidates.CandidateEvaluator.Read(dipLive.Parameters));
            var evaluator = Core.Candidates.CandidateEvaluators.Find(dipLive.Evaluator)!;
            var hooks = LoopRegistrations.HooksOf(evaluator, parameters);
            var (setting, levels) = dipRead.SettingOf(parameters);
            var words = "the dip rule at " + Dips.DipRules.Short(((Core.Candidates.DipCandidate)evaluator).SettingOf(parameters), index);

            rules.Add(RuleWalk.Dip(read, dipRead, parameters, words, hooks, readings, trees));

            if (procedures && RuleTests.DipExposedUnits(read, dipRead, dipLive, readings, trees) is { } dipped)
            {
                exposedWalks[DipRule.Name] = dipped;
            }

            if (procedures && hooks.Count > 0)
            {
                output.WriteLine($"{Verb}: the {DipRule.Name}'s grid is not searched on the {DecisionCards.NameOf(index)}, since the rule stands at hooks the grid's walk reads none of");
            }
            else if (procedures)
            {
                proposals.Add(OwnProcedures.Swing(read, dipRead, output.WriteLine, new OwnProcedures.LiveRule(setting, levels, words, choice => DipChange(index, choice))));
            }
        }

        // From 21.5 Quality at a fair price and the Fundamentals family where a rule of each stands on the index: its book's
        // menu and its grid procedures against its live rule's book, the grid where the rule stands at no hook, which the
        // grid's walk reads none of; and its live rule handed to winners against losers, the learned score and the idea
        // generator over the ledger's setups of the family on the index.
        // see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night
        // see: Every change the engines propose is one its family's night reads, so each is put to the operator
        var books = new List<EngineRule>();
        const string UnderTheAverage = "a holding also sold at a close under its 200-day average";

        void GridSkipped(string family) =>
            output.WriteLine($"{Verb}: the {family}'s grid is not searched on the {DecisionCards.NameOf(index)}, since the rule stands at hooks the grid's walk reads none of");

        if (LiveOn(standingRules, index, QualityRule.Name) is { } qualityLive
            && Core.Candidates.QualityCandidate.SettingsOf(Core.Candidates.CandidateEvaluator.Read(qualityLive.Parameters)) is { } quality)
        {
            var qualityLay = await QualityLay.ReadAsync(read, history, through, output.WriteLine, cancellation);
            var hooks = LoopRegistrations.HooksOf(Core.Candidates.CandidateEvaluators.Find(qualityLive.Evaluator)!, Core.Candidates.CandidateEvaluator.Read(qualityLive.Parameters));
            var arranged = BookProcedures.Arranged(read, readings, RuleHooks.Of(hooks).With(trees));
            var words = "the quality rule at " + Quality.QualityRules.Short(quality);
            var engine = BookProcedures.Engine(read, QualityRule.Name, words, await BookSetupsAsync(databaseFile, read, QualityRule.Name, cancellation), readings, hooks, arrange => qualityLay.Book(quality, arrange: arrange).Months, trees);

            books.Add(engine);

            if (procedures)
            {
                var onFiling = quality with { SellOnFiling = true };
                var underAverage = quality with { SoldUnderAverage = true };

                // From 21.16 the sale under the 200-day average is a change the book's night reads, so it is put.
                // see: Every change the engines propose is one its family's night reads, so each is put to the operator
                BookProcedures.MenuChange[] menu =
                [
                    .. quality.SoldUnderAverage
                        ? []
                        : new[] { new BookProcedures.MenuChange(UnderTheAverage, qualityLay.Book(underAverage, arrange: arranged).Months, new LoopChange(null, underAverage.Key, null, LoopChange.NoHooks)) },
                    .. quality.SellOnFiling
                        ? []
                        : new[] { new BookProcedures.MenuChange("a holding also sold at the close of the night a filing drops its score below the floor", qualityLay.Book(onFiling, arrange: arranged).Months, new LoopChange(null, onFiling.Key, null, LoopChange.NoHooks)) },
                ];

                proposals.AddRange(BookProcedures.Menu(read, QualityRule.Name, engine.Current, engine.Own, qualityLay.Reshuffles, menu, output.WriteLine));

                if (hooks.Count > 0)
                {
                    GridSkipped(QualityRule.Name);
                }
                else
                {
                    output.WriteLine(FormattableString.Invariant($"walking the {QualityRule.Name}'s {QualityRule.Grid.Count} setting(s) on the {DecisionCards.NameOf(index)} over the whole history"));
                    proposals.Add(QualityLay.Procedure(read, [.. QualityRule.Grid.Select(setting => qualityLay.Book(setting))], qualityLay.Reshuffles, qualityLay.Book(quality)));
                }
            }
        }

        if (LiveOn(standingRules, index, ImprovingRule.Name) is { } improvingLive
            && Core.Candidates.ImprovingCandidate.SettingsOf(Core.Candidates.CandidateEvaluator.Read(improvingLive.Parameters)) is { } improving)
        {
            var improvingLay = await ImprovingLay.ReadAsync(read, history, (await ReleasesAsync(databaseFile, clock, cancellation)).ByFiler, through, output.WriteLine, cancellation);
            var hooks = LoopRegistrations.HooksOf(Core.Candidates.CandidateEvaluators.Find(improvingLive.Evaluator)!, Core.Candidates.CandidateEvaluator.Read(improvingLive.Parameters));
            var arranged = BookProcedures.Arranged(read, readings, RuleHooks.Of(hooks).With(trees));
            var words = "the Fundamentals rule at " + Improving.ImprovingRules.Short(improving);
            var engine = BookProcedures.Engine(read, ImprovingRule.Name, words, await BookSetupsAsync(databaseFile, read, ImprovingRule.Name, cancellation), readings, hooks, arrange => improvingLay.Book(improving, arrange: arrange).Months, trees);

            books.Add(engine);

            if (procedures)
            {
                var underAverage = improving with { SoldUnderAverage = true };

                BookProcedures.MenuChange[] menu =
                [
                    .. improving.SoldUnderAverage
                        ? []
                        : new[] { new BookProcedures.MenuChange(UnderTheAverage, improvingLay.Book(underAverage, arrange: arranged).Months, new LoopChange(null, underAverage.Key, null, LoopChange.NoHooks)) },
                    .. ImprovingGrid.SessionLevels
                        .Where(level => level != improving.Sessions)
                        .Select(level => improving with { Sessions = level })
                        .Select(limit => new BookProcedures.MenuChange(FormattableString.Invariant($"the time limit at {limit.Sessions} sessions"), improvingLay.Book(limit, arrange: arranged).Months, new LoopChange(null, limit.Key, null, LoopChange.NoHooks))),
                ];

                proposals.AddRange(BookProcedures.Menu(read, ImprovingRule.Name, engine.Current, engine.Own, improvingLay.Months, menu, output.WriteLine));

                if (hooks.Count > 0)
                {
                    GridSkipped(ImprovingRule.Name);
                }
                else
                {
                    output.WriteLine(FormattableString.Invariant($"walking the {ImprovingRule.Name}'s {ImprovingGrid.Settings.Count} setting(s) on the {DecisionCards.NameOf(index)} over the whole history"));
                    proposals.Add(ImprovingLay.Procedure(read, [.. ImprovingGrid.Settings.Select(setting => improvingLay.Book(setting))], improvingLay.Months, improvingLay.Book(improving)));
                }
            }
        }

        if (asks is not null)
        {
            foreach (var rule in rules)
            {
                asks.AddRange(IdeaProcedures.Prompts(read, rule, readings));
            }

            foreach (var bookRule in books)
            {
                asks.AddRange(IdeaProcedures.Prompts(read, bookRule, readings.Reads));
            }

            output.WriteLine(FormattableString.Invariant($"{verb}: {asks.Count} prompt(s) over {rules.Count + books.Count} rule(s) on the {DecisionCards.NameOf(index)}, through {through:yyyy-MM-dd}, over {read.Folds.Count} fold(s)"));

            return 0;
        }

        var scores = new List<FittedScore>();
        var answered = await StoredIdeasAsync(databaseFile, cancellation);

        // From 21.8 the ledger's settled setups the expected value of the setups like each is matched among, which each
        // family's ranking variant reads where the score does not order it.
        LikePool like;

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            like = await LikePool.ReadAsync(connection, index, cancellation);
        }

        foreach (var rule in rules)
        {
            var (exits, figures) = ExitProcedures.Autopsy(read, rule, output.WriteLine);
            var (conditions, spread) = ConditionProcedures.Run(read, rule, readings, output.WriteLine);
            var ideas = IdeaProcedures.Run(read, rule, readings, answered, output.WriteLine);
            var (scored, fitted) = ScoreProcedures.Run(read, rule, readings, await FinishedAsync(databaseFile, rule.Family, through, cancellation), output.WriteLine);

            proposals.AddRange(exits);
            proposals.AddRange(conditions);
            proposals.AddRange(ideas);
            proposals.AddRange(scored);
            scores.AddRange(fitted);

            // From 21.8 the family's ranking variant, its order read off the fifths of the scores this run fitted.
            // see: A family's ranking variant orders by the learned score where its audit's top fifth stands above the bottom and otherwise by the expected value, and is built nowhere neither orders
            if (RankingWalk.Families.Contains(rule.Family, StringComparer.Ordinal))
            {
                RankingWalk ranked;

                await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
                {
                    await connection.OpenAsync(cancellation);
                    ranked = await RankingWalk.ReadAsync(connection, index, rule.Family, read.Folds[0].TestFrom, through, cancellation);
                }

                proposals.AddRange(RankingProcedures.Run(read, EngineRule.Of(read, rule, readings), ranked, fitted, like, output.WriteLine));
            }

            // From 21.9 the breakout's and the drift's graded exposure at the floor the rule's market check reads.
            // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
            var from = exposedFrom.GetValueOrDefault(rule.Family);

            if ((RuleTests.ExposedUnits(read, rule.Family, large, from.Live, StandingOf(rule.Family), from.Own, readings, trees)
                ?? (exposedWalks.TryGetValue(rule.Family, out var walked) ? walked : null)) is { } exposed)
            {
                proposals.Add(ExposureProcedures.Run(read, EngineRule.Of(read, rule, readings), exposed.Units, exposed.Floor));
            }
            findings[rule.Family] = figures;
            spreads[rule.Family] = spread;
        }

        // From 21.5 each book's live rule through winners against losers, the idea generator and the learned score, over
        // the ledger's setups of its family, the score fitted on the family's finished setups of all three indices.
        foreach (var bookRule in books)
        {
            var (conditions, spread) = ConditionProcedures.Run(read, bookRule, readings.Reads, output.WriteLine);
            var ideas = IdeaProcedures.Run(read, bookRule, readings.Reads, answered, output.WriteLine);
            var (scored, fitted) = ScoreProcedures.Run(read, bookRule, await FinishedAsync(databaseFile, bookRule.Family, through, cancellation, book: true), output.WriteLine);

            proposals.AddRange(conditions);
            proposals.AddRange(ideas);
            proposals.AddRange(scored);
            scores.AddRange(fitted);
            spreads[bookRule.Family] = spread;
        }

        // From 21.5 a frozen book on the S&P 400 or 600 has its menu read against no provisional book: its rule reads the
        // menu's sale under the 200-day average alone, and the run says whether it holds it already.
        // see: The engines test a frozen rule at the levels it states, and a frozen rule's setting moves only by a freeze
        if (FrozenOn(HeavyweightRule.Name) is { } book)
        {
            output.WriteLine($"{Verb}: the heavyweights' menu is not read on the {DecisionCards.NameOf(index)}, since " + BookMenuWhy(book));
        }
        else
        {
            proposals.AddRange(ExitProcedures.Heavyweights(read, lay!, output.WriteLine));
        }

        var tested = ScoreProcedures.AgainstRidge(Judge(read, proposals, await NewestCutoffAsync(cancellation)));
        var runId = FormattableString.Invariant($"{Verb}-{index}-{started:yyyyMMddTHHmmssZ}");

        if (!print)
        {
            await WriteAsync(runId, runMonth, index, through, started, read.Folds.Count, tested, cancellation, findings, spreads, scores);
        }

        foreach (var (family, figures) in findings)
        {
            output.WriteLine($"the autopsy of the {family}: " + string.Join("; ", figures.Select(figure => figure.Words)));
        }

        foreach (var score in scores)
        {
            output.WriteLine(ScoreProcedures.Line(score));
        }

        foreach (var one in tested)
        {
            output.WriteLine(Line(one));

            foreach (var (fold, chosen) in one.Proposal.Folds)
            {
                var year = one.Proposal.Evidence.Years.First(pair => pair.Year == fold.Year);

                output.WriteLine(FormattableString.Invariant($"  {fold.Year}{(fold.Complete ? string.Empty : " to date")}: {chosen ?? "no setting met the floors on its learning years"}; current {year.CurrentTotal:0.###} over {year.CurrentUnits}, proposed {year.ProposedTotal:0.###} over {year.ProposedUnits}"));
            }
        }

        output.WriteLine(print
            ? FormattableString.Invariant($"{Verb}: {tested.Count(one => one.Passed)} of {tested.Count} proposal(s) passed, printed and not written")
            : FormattableString.Invariant($"{Verb}: run {runId}, {tested.Count(one => one.Passed)} of {tested.Count} proposal(s) passed, for {runMonth}"));

        return 0;
    }

    // The verb the monthly per-rule test runs under.
    public const string RulesVerb = "loop-rules";

    const string ReadRegister = @"
        SELECT id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence
        FROM candidate_register ORDER BY id;
    ";

    const string InsertRule = @"
        INSERT INTO loop_rule (run_id, month, index_code, family, rule, standing, words, against, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, passed, why, cap, span, through, judged_from, history, fund_units, fund_edge, rule_left_out, change_left_out)
        VALUES ($run_id, $month, $index_code, $family, $rule, $standing, $words, $against, $unit, $units, $blocks, $adjusted, $gate, $stable, $counted, $better, $trimmed, $counts, $passed, $why, $cap, $span, $through, $judged_from, $history, $fund_units, $fund_edge, $rule_left_out, $change_left_out);
    ";

    // From 23.2 each unit of a walked rule's evidence over the test years, which the pooled step sums across the indices.
    const string InsertRuleUnit = @"
        INSERT INTO loop_rule_unit (run_id, index_code, family, rule, unit, session_date, place, figure, compared)
        VALUES ($run_id, $index_code, $family, $rule, $unit, $session_date, $place, $figure, $compared);
    ";

    const string InsertRuleYear = @"
        INSERT INTO loop_rule_year (run_id, index_code, family, rule, year, complete, units, total, compared_units, compared_total)
        VALUES ($run_id, $index_code, $family, $rule, $year, $complete, $units, $total, $compared_units, $compared_total);
    ";

    // A long run going on from an earlier run of the month carries each line that run judged, with its units and years, into
    // its own run, so an index's newest run holds every line once.
    // see: A long test run again for its month goes on from the families its index's newest run did not reach and carries every verdict that run judged
    const string CarryRules = @"
        INSERT INTO loop_rule (run_id, month, index_code, family, rule, standing, words, against, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, passed, why, cap, span, through, judged_from, history, fund_units, fund_edge, rule_left_out, change_left_out)
        SELECT $run_id, month, index_code, family, rule, standing, words, against, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, passed, why, cap, span, through, judged_from, history, fund_units, fund_edge, rule_left_out, change_left_out
        FROM loop_rule WHERE run_id = $carried AND index_code = $index_code AND (why IS NULL OR why <> $not_reached) ORDER BY rowid;
    ";

    const string CarryRuleUnits = @"
        INSERT INTO loop_rule_unit (run_id, index_code, family, rule, unit, session_date, place, figure, compared)
        SELECT $run_id, index_code, family, rule, unit, session_date, place, figure, compared
        FROM loop_rule_unit WHERE run_id = $carried AND index_code = $index_code ORDER BY rowid;
    ";

    const string CarryRuleYears = @"
        INSERT INTO loop_rule_year (run_id, index_code, family, rule, year, complete, units, total, compared_units, compared_total)
        SELECT $run_id, index_code, family, rule, year, complete, units, total, compared_units, compared_total
        FROM loop_rule_year WHERE run_id = $carried AND index_code = $index_code ORDER BY rowid;
    ";

    // A row of which readings go with winners, which the readings' step writes with its run.
    const string InsertLink = @"
        INSERT INTO loop_link (run_id, month, index_code, family, reading, setups, years, correlation, same_way, shuffled, words)
        VALUES ($run_id, $month, $index_code, $family, $reading, $setups, $years, $correlation, $same_way, $shuffled, $words);
    ";

    // From 20.8 a row of what a release answer came to, which the readings' step writes with its run.
    const string InsertAnswerEdge = @"
        INSERT INTO release_answer_edge (run_id, month, index_code, family, question, answer, side, cutoff, setups, winners, mean_result, mean_edge)
        VALUES ($run_id, $month, $index_code, $family, $question, $answer, $side, $cutoff, $setups, $winners, $mean_result, $mean_edge);
    ";

    // The monthly per-rule test on an index for a month: every family rule standing on the index when the run begins
    // walked at its own settings over the history and judged, each variant against its live or provisional rule and each
    // of those against its benchmark, written whole; with print, printed and nothing written. It adopts and retires
    // nothing.
    // see: Every registered rule is tested each month on the test years, each variant against its live rule and each live rule against its benchmark
    public async Task<int> RulesAsync(string index, string? month, CancellationToken cancellation = default, bool print = false, bool longRun = false, long draws = 0, bool books = false, DateTimeOffset? deadline = null, IReadOnlyCollection<string>? first = null, LongResume? resume = null)
    {
        if (!Indices.Contains(index, StringComparer.Ordinal))
        {
            output.WriteLine($"{RulesVerb}: name an index with '--index', GSPC, MID or SML");

            return 2;
        }

        if (month is not null && !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            output.WriteLine($"{RulesVerb}: '--month' takes a month as yyyy-MM, not '{month}'");

            return 2;
        }

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            output.WriteLine($"{RulesVerb}: the night holds the store ({holder}); run it once the night has finished");

            return 2;
        }

        if (SweepRunner.InTheNightsWindow(clock.UtcNow, Expected))
        {
            output.WriteLine(FormattableString.Invariant($"{RulesVerb}: a run started now would reach the night's window, which begins at {SweepRunner.PauseFrom:hh\\:mm} UTC on a weekday; run it after the night"));

            return 2;
        }

        var started = clock.UtcNow;
        var runMonth = month ?? FormattableString.Invariant($"{started:yyyy-MM}");
        var history = new SweepHistory(databaseFile);
        var through = await history.NewestSessionAsync(cancellation);
        var large = index == LargeIndex;

        // From the 24.19 correction of 2026-11-27 a long run on an index its cap has passed before it starts reads no history
        // and keeps every registered line of the index by name with why.
        // see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after
        if (longRun && deadline is { } passed && started >= passed)
        {
            var register = Core.Candidates.ShadowColumn.StandingAt(await RegisterAsync(databaseFile, cancellation), started);
            RuleTested[] unreached = [.. LongTest.FamilyOrder([.. RuleTests.FamilyNames.Where(family => resume is null || resume.Families.Contains(family))], first ?? [], family => HoldsVariant(register, index, family)).SelectMany(family => RuleTests.NotReachedOf(register, index, family))];
            var unreachedRun = FormattableString.Invariant($"{RulesVerb}-{LongTest.Long}-{index}-{started:yyyyMMddTHHmmssZ}");

            if (!print)
            {
                await WriteRulesAsync(unreachedRun, runMonth, index, through, started, 0, unreached, [], 0, cancellation, LongTest.Long, resume?.RunId);
            }

            output.WriteLine(FormattableString.Invariant($"{RulesVerb}: the long test reached its cap before the {DecisionCards.NameOf(index)}, its {unreached.Length} line(s) kept by name, not reached"));

            return 0;
        }

        var longHistory = longRun ? new History.LongHistoryReader(databaseFile) : null;
        var inputs = longHistory is not null
            ? await longHistory.ReadAsync(index, through, output.WriteLine, cancellation)
            : large
                ? await history.ReadAsync(through, output.WriteLine, cancellation)
                : await history.ReadAsync(through, output.WriteLine, cancellation, index: index, asItStood: true);

        if (inputs.Names.Count == 0)
        {
            output.WriteLine($"{RulesVerb}: the store holds no member of the {DecisionCards.NameOf(index)}; pull them first with 'history-pull --members --index {index}', then their history");

            return 2;
        }

        var read = longHistory is not null
            ? await WithFundAsync(await ReadLongAsync(index, history, through, inputs, cancellation), longHistory, through, cancellation)
            : await ReadAsync(index, history, through, inputs, cancellation);

        // From the 23.7 correction a long read of the S&P 400 or 600 carries the long quarters and the first session its profit
        // check is read from, as the long search's does.
        // see: The profit check over the long history reads the long facts from the first year they cover 90 in every 100 members, the years before it unchecked
        if (longHistory is not null)
        {
            var (withIncome, income) = await WithIncomeAsync(read, longHistory, cancellation);

            read = await WithSizesAsync(withIncome, longHistory, through, cancellation);
            output.WriteLine($"{RulesVerb}: {ProfitWords(index, income)}");
        }

        if (read.Folds.Count == 0)
        {
            output.WriteLine(FormattableString.Invariant($"{RulesVerb}: the history ends {through:yyyy-MM-dd}, before the first test year, {LoopFolds.FirstTestYear}"));

            return 2;
        }

        var market = longHistory is not null
            ? await longHistory.SeriesOfAsync(["GSPC", "VIX"], through, cancellation)
            : await history.MarketAsync(through, cancellation);
        (string, FilterSettings, LargePullback)? filter = null;
        IdeaReplay? pullbacks = null;

        if (large && await OpenVersionAsync(databaseFile, cancellation) is { } open)
        {
            var (replay, candidates) = PullbackCandidates(read, market, output.WriteLine);

            filter = (open.Version, open.Settings, new LargePullback(replay.Series, candidates));
            pullbacks = replay;
        }

        var standingRules = Core.Candidates.ShadowColumn.StandingAt(await RegisterAsync(databaseFile, cancellation), started);

        // On the operator's answer of 2026-11-14 to item 15 the live books alone, measured per dollar risked, printed and written
        // nowhere.
        if (books)
        {
            return await BooksAsync(index, read, history, longHistory, through, standingRules, cancellation, print);
        }

        var standingOnly = longHistory is not null;
        var (ruleInputs, releaseCutoff) = await RuleInputsAsync(index, read, history, longHistory, through, inputs, market, filter, pullbacks, standingRules, cancellation);
        var newest = await NewestCutoffAsync(cancellation);
        IReadOnlyList<RuleUnderTest> rules;
        IReadOnlyList<RuleTested> tested;

        if (standingOnly)
        {
            // From the 24.19 correction of 2026-11-27 the long test walks and judges a family at a time, in its order, and
            // reads its cap before each, a family it does not reach kept line by line with why.
            // see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after
            var parts = RuleTests.Parts(ruleInputs);

            (rules, tested) = RuleTests.WalkInOrder(
                parts,
                LongTest.FamilyOrder([.. parts.Select(part => part.Family).Where(family => resume is null || resume.Families.Contains(family))], first ?? [], family => HoldsVariant(standingRules, index, family)),
                () => deadline is not { } cap || clock.UtcNow < cap,
                part => [.. RuleTests.WalkPart(ruleInputs, part).Select(StandingAlone)],
                walked => RuleTests.JudgeLong(read, walked, newest, draws),
                family => RuleTests.NotReachedOf(standingRules, index, family));
        }
        else
        {
            rules = RuleTests.Walk(ruleInputs);
            tested = RuleTests.Judge(read, rules, newest);
        }
        var runId = FormattableString.Invariant($"{RulesVerb}-{(standingOnly ? LongTest.Long + "-" : string.Empty)}{index}-{started:yyyyMMddTHHmmssZ}");

        if (!print)
        {
            await WriteRulesAsync(runId, runMonth, index, through, started, read.Folds.Count, tested, read.Calendar, read.Opens, cancellation, standingOnly ? LongTest.Long : LongTest.Standing, standingOnly ? resume?.RunId : null);
        }

        foreach (var one in tested)
        {
            output.WriteLine(RuleLine(one, standingOnly));
        }

        // From 21.1 each tone variant's figures on each side of the local model's cutoff's year beside its opposite's, which
        // is walked unregistered and written nowhere.
        foreach (var one in tested.Where(one => one.Rule.Tone is not null))
        {
            output.WriteLine(RuleTests.ToneLine(one.Rule, read.Calendar));
        }

        // From 21.7 each live or provisional swing rule's order by the expected value of the setups like each listing,
        // walked unregistered beside it where its family on the index registers none, over the test years.
        // see: An order by the expected value of the setups like each pick is registered where its family has room and its step can hand the figure, and walked unregistered elsewhere
        bool InTestYears(int entry) => read.Folds.Any(fold => read.Calendar[entry] >= fold.TestFrom && read.Calendar[entry] <= fold.TestThrough);

        foreach (var one in tested.Where(one => one.Rule.Expected is not null))
        {
            output.WriteLine(RuleTests.ExpectedLine(one.Rule, InTestYears));
        }

        // From 21.8 each live or provisional rule's family's ranking variant, walked unregistered beside it where its family
        // on the index registers none.
        // see: A family's ranking variant orders by the learned score where its audit's top fifth stands above the bottom and otherwise by the expected value, and is built nowhere neither orders
        foreach (var one in tested.Where(one => one.Rule.RankingWords is not null))
        {
            output.WriteLine(RuleTests.RankingLine(one.Rule, InTestYears));
        }

        // From 21.9 each live or provisional breakout's and drift's graded exposure, walked unregistered beside it where its
        // family on the index registers none.
        // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
        foreach (var one in tested.Where(one => one.Rule.Exposure is not null))
        {
            output.WriteLine(RuleTests.ExposureLine(one.Rule, InTestYears));
        }

        // From 21.18 each live rule the standing target reaches with no rule of its family at it, walked under it beside its
        // own, unregistered and written nowhere.
        // see: The target as a sell order standing from the buy is an exit of the menu, and its variant registers where its family has room
        foreach (var one in tested.Where(one => one.Rule.StandingTarget is not null))
        {
            output.WriteLine(RuleTests.StandingLine(one.Rule, InTestYears));
        }

        // From 23.10's second part each walk beside a live rule its family has no room or no word to register, unregistered
        // and written nowhere: the S&P 500 pullback's today's plan, graded exposure, standing target, two widenings and
        // tight-stop skip among them.
        // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
        foreach (var line in tested.SelectMany(one => RuleTests.BesideLines(one.Rule, InTestYears)))
        {
            output.WriteLine(line);
        }

        // On the operator's ruling of 2026-11-14, item 4, each live book's stop and take-profit chosen on the test years from its
        // family's first test year on the index to the year before 2019 and judged from 2019 beside its own, printed alone.
        foreach (var one in tested.Where(one => one.Rule.BookBeside is { Count: > 0 }))
        {
            output.WriteLine(RuleTests.BookChoiceLine(one.Rule, read.Index, read.Calendar, InTestYears));
        }

        // From 21.14, on the operator's ruling of 2026-10-30, each graded exposure, a rule's own or the one walked beside a
        // live rule, walked again with the VIX's direction reversed, unregistered and written nowhere, for their word.
        // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
        var reversed = deadline is { } reversedCap && clock.UtcNow >= reversedCap
            ? new Dictionary<(string Family, string Rule), IReadOnlyList<(int Entry, double? Edge)>>()
            : RuleTests.Reversed(ruleInputs, rules);

        foreach (var one in tested.Where(one => reversed.ContainsKey((one.Rule.Family, one.Rule.Rule))))
        {
            output.WriteLine(RuleTests.ReverseLine(one.Rule, reversed[(one.Rule.Family, one.Rule.Rule)], InTestYears));
        }

        // From 21.14 each Fundamentals rule requiring a flag first, on each side of the local model's cutoff's year beside
        // the same settings without it, for the operator's ruling on every rule reading a release reading.
        foreach (var one in tested.Where(one => one.Rule.Unflagged is not null))
        {
            output.WriteLine(RuleTests.FlagLine(one.Rule, read.Calendar, releaseCutoff));
        }

        output.WriteLine(print
            ? FormattableString.Invariant($"{RulesVerb}: {RulesDetail(tested, index, runMonth, through, read.Folds.Count)}, printed and not written")
            : FormattableString.Invariant($"{RulesVerb}: run {runId}, {RulesDetail(tested, index, runMonth, through, read.Folds.Count)}"));

        return 0;
    }

    // The inputs the per-rule test walks each family of an index with, as a run of the rules lays them out, and the local model's
    // cutoff the release readings it read state, none where it read none. The verdict sums walk each live rule over the same.
    // From 23.7 the long test walks the families its record reaches alone: the dip's and the sweeps' own reads of the
    // standing pull's market series, and the ranking off the standing ledger is read on the standing years alone, each of
    // those rules kept with the reason; from the 24.19 correction of 2026-11-27 the like setups are matched over the long
    // ledger and the standing one. On the operator's order of 2026-11-27 the books are laid over
    // the long history, Quality at a fair price's and the Fundamentals family's facts read from the long facts beside the
    // standing ones, as the books' own long test lays them.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    // see: The monthly run's long test lays the books over the long history with the long facts, as the books' own long test lays them
    internal async Task<(RuleTestInputs Inputs, DateOnly? ReleaseCutoff)> RuleInputsAsync(
        string index,
        LoopRead read,
        SweepHistory history,
        History.LongHistoryReader? longHistory,
        DateOnly through,
        SweepHistoryInputs inputs,
        IReadOnlyList<SweepMarketSeries> market,
        (string, FilterSettings, LargePullback)? filter,
        IdeaReplay? pullbacks,
        IReadOnlyList<Core.Candidates.RegisterRow> standingRules,
        CancellationToken cancellation)
    {
        var large = index == LargeIndex;
        var standingOnly = longHistory is not null;
        Func<IEnumerable<string>, Task<IReadOnlyDictionary<string, IReadOnlyList<Core.Ledger.FiledFactRow>>>>? factsOf = longHistory is null
            ? null
            : ciks => longHistory.FiledFactsAsync(ciks, through, cancellation);
        var qualityLay = ReadsQuality(standingRules, index)
            ? await QualityLay.ReadAsync(read, history, through, output.WriteLine, cancellation, factsOf)
            : null;

        // From 22.15 the Fundamentals family's history as its own test lays it out, each filer's releases with their
        // readings beside its filings, only where a rule of the family stands on the index.
        // see: Each index's Fundamentals rule is frozen on the operator's answers of 2026-10-28 with its one-step neighbours as versions
        var releases = ReadsImproving(standingRules, index) ? await ReleasesAsync(databaseFile, clock, cancellation) : null;
        var improvingLay = releases is not null
            ? await ImprovingLay.ReadAsync(read, history, releases.ByFiler, through, output.WriteLine, cancellation, factsOf)
            : null;
        var releaseCutoff = releases?.Cutoff;

        // From 22.3 the short-term dip's history as its sweep reads it, the S&P 500's members beside an S&P 400's or 600's
        // for the S&P 500's breadth and the index's own fund and the VIX for its market setting, only where a rule of the
        // family stands on the index.
        // see: Each index's dip is frozen at the setting its sweep would run with the neighbours meeting the floors and the market variant as versions
        // The S&P 500 as it stood, read once where the dip's or the sweeps' own readings need it on the S&P 400 or 600.
        SweepHistoryInputs? largeRead = large ? inputs : null;

        // From the 23.7 correction a long run reads the S&P 500 over the long history and the market series from the long pull
        // with the standing pull's closes after it, so the dip's and the sweeps' own readings are laid out over the long years.
        // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
        async Task<SweepHistoryInputs> LargeReadAsync() => largeRead ??= longHistory is not null
            ? await longHistory.ReadAsync(LargeIndex, through, null, cancellation)
            : await IndexSweepRunner.OwnSwingRead.LargeAsync(history, through, output.WriteLine, cancellation);

        Func<IReadOnlyList<string>, Task<IReadOnlyList<SweepMarketSeries>>>? seriesOf = longHistory is null ? null : named => LongSeriesAsync(longHistory, history, named, through, cancellation);
        Func<IReadOnlyDictionary<string, IReadOnlyList<FiledRevenue>>, Task<IReadOnlyDictionary<string, IReadOnlyList<FiledRevenue>>>>? revenueOn = longHistory is null ? null : pulled => longHistory.RevenueAsync(pulled, through, cancellation);

        var dipRead = ReadsDip(standingRules, index)
            ? IndexSweepRunner.DipRead.Of(
                read,
                await LargeReadAsync(),
                seriesOf is null ? await history.SeriesOfAsync([IndexSweepRunner.DipFund(index), MarketCloses.Vix], through, cancellation) : await seriesOf([IndexSweepRunner.DipFund(index), MarketCloses.Vix])).LeavingOutRefused()
            : null;
        var tones = await TonesAsync(read, cancellation);

        // From 21.1 the sweeps' own readings of the index's history, read only where a registered rule standing on it states
        // a level the extended grid's walk does not read, each family's at each stop floor such a drift rule states, and the
        // pullback's search's charged its round trip once; none on the S&P 500.
        // see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
        var own = OwnReads.None;

        if (!large)
        {
            var swingsNeeded = RuleTests.OwnSwingsNeeded(standingRules, index);
            var pullbackNeeded = RuleTests.OwnPullbackNeeded(standingRules, index);

            if (swingsNeeded.Count > 0 || pullbackNeeded)
            {
                var swings = new Dictionary<(string Family, double StopFloor), IndexSweepRunner.OwnSwingRead>();

                foreach (var (family, stopFloor) in swingsNeeded)
                {
                    output.WriteLine(FormattableString.Invariant($"{RulesVerb}: reading the {DecisionCards.NameOf(index)}'s {family} as its own sweep reads it{(stopFloor > 0 ? $", its stop held at least {stopFloor:0.##} typical move under the buy" : string.Empty)}, for the rules stating a level the extended grid's walk does not read"));
                    swings[(family, stopFloor)] = (await IndexSweepRunner.OwnSwingRead.ReadAsync(read, await LargeReadAsync(), family, history, through, stopFloor, cancellation, seriesOf, revenueOn)).LeavingOutRefused();
                }

                IndexSweepRunner.OwnPullbackRead? pullback = null;

                if (pullbackNeeded)
                {
                    output.WriteLine($"{RulesVerb}: reading the {DecisionCards.NameOf(index)}'s pullback as its own search reads it, for the rules stating a level the extended grid's walk does not read");
                    pullback = (await IndexSweepRunner.OwnPullbackRead.ReadAsync(read, await LargeReadAsync(), history, through, output.WriteLine, cancellation, seriesOf)).LeavingOutRefused();
                    pullback.Charge(1);
                }

                own = new OwnReads(swings, pullback);
            }
        }

        // What each complete reading version hands the tone variant's walk: the history's stocks it holds a filer's releases
        // for, and how many releases, so a walk handed none is said rather than read as a variant keeping nothing.
        foreach (var (version, stocks) in tones.Versions.OrderBy(pair => pair.Key))
        {
            output.WriteLine(FormattableString.Invariant($"{RulesVerb}: reading version {version} hands the tone walk the releases of {stocks.Count} of the history's {read.Series.Length} stock(s), {stocks.Values.Sum(releases => releases.Count)} release(s)"));
        }

        // From 21.7 the ledger's settled setups and the newest run's fold scores, which the expected value of the setups like
        // each listing is matched over.
        LikePool like;

        // From 21.8 each family's setups at the ledger's loose gates in the test years, which its ranking variant ranks.
        var ranked = new Dictionary<string, RankingWalk>(StringComparer.Ordinal);

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            // From the 24.19 correction of 2026-11-27 a long run's pool over the long ledger and the standing one, a score
            // fitted for each long fold, for the families a rule on the index orders by the expected value alone.
            // see: The long test orders a rule by the expected value over the long ledger, a score fitted for each long fold
            like = standingOnly
                ? await LikePool.ReadLongAsync(connection, index, ExpectedFamilies(standingRules, index), read.Folds, through, cancellation)
                : await LikePool.ReadAsync(connection, index, cancellation);

            foreach (var family in RankingWalk.Families)
            {
                ranked[family] = await RankingWalk.ReadAsync(connection, index, family, read.Folds[0].TestFrom, through, cancellation);
            }
        }

        output.WriteLine(standingOnly
            ? FormattableString.Invariant($"{RulesVerb}: {like.Count} settled setup(s) of the families ordered by the expected value, from the long ledger and the standing one, to match the setups like each listing among, with {like.Scores} fold score(s) fitted over the long folds")
            : FormattableString.Invariant($"{RulesVerb}: {like.Count} settled setup(s) of the swing families to match the setups like each listing among, and {ranked.Values.Sum(walk => walk.Count)} setup(s) in the test years to rank"));

        var ruleInputs = new RuleTestInputs(
            read,
            standingRules,
            await StandingAsync(databaseFile, index, cancellation),
            market,
            longHistory is null
                ? await HeavyweightLay.ReadAsync(read, history, through, output.WriteLine, cancellation)
                : await HeavyweightLay.ReadLongAsync(read, history, longHistory, through, output.WriteLine, cancellation, large ? null : await LargeReadAsync()),
            await LoopReadings.ReadAsync(read, databaseFile, through, cancellation),
            await StoredTreesAsync(databaseFile, cancellation),
            filter,
            output.WriteLine,
            pullbacks,
            tones,
            qualityLay,
            dipRead,
            improvingLay,
            own,
            Like: like,
            Ranked: standingOnly ? null : family => ranked.GetValueOrDefault(family),
            Revenues: index is EquityBrief.Worker.Indices.IndexFamilies.LargeIndex or Core.Providers.FundHoldings.MidCapIndex
                ? await PlanPointTest.QuarterRevenuesAsync(databaseFile, [.. read.Series.Select(one => one.Name.Ticker)], cancellation)
                : null);

        return (ruleInputs, releaseCutoff);
    }

    // From 20.8 the release readings the drift's tone variant is walked over, each stock of the history's under every
    // reading version whose history read is complete, with the zone and the history's sessions the print's window is
    // placed by.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    async Task<ToneReleases> TonesAsync(LoopRead read, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        var versions = await Ledger.SetupLedger.CompleteReleasesAsync(connection, read.Series.Select(one => one.Name.Ticker), cancellation);
        var cutoffs = new Dictionary<long, DateOnly?>();

        // From 21.1 the local model's cutoff each complete version states, which the tone figures are split at.
        foreach (var version in versions.Keys)
        {
            cutoffs[version] = await ReleaseReadings.CutoffAsync(connection, version, cancellation);
        }

        return new ToneReleases(versions, clock.SessionZone, new Core.Releases.ReleaseCalendar(read.Calendar), cutoffs);
    }

    static string RulesDetail(IReadOnlyList<RuleTested> tested, string index, string month, DateOnly through, int folds)
    {
        var rules = tested.Where(one => !Core.Loop.VersionChoices.Is(one.Rule.Rule)).ToArray();
        var choices = tested.Where(one => Core.Loop.VersionChoices.Is(one.Rule.Rule)).ToArray();

        var unreached = rules.Count(one => one.Why == RuleTests.NotReached);

        return FormattableString.Invariant($"{rules.Count(one => one.Passed)} of {rules.Length} rule(s) passed on the {DecisionCards.NameOf(index)} for {month} and {rules.Count(one => one.Why is not null && one.Why != RuleTests.NotReached)} not testable{(unreached > 0 ? $", {unreached} not reached by the long test's cap" : string.Empty)}, and {choices.Count(one => one.Passed)} of {choices.Length} version choice(s), through {through:yyyy-MM-dd}, over {folds} fold(s)");
    }

    // From 22.11 whether a run lays out Quality at a fair price's history on an index: only where a rule of the family stands
    // on it when the run begins, so the monthly run reads the family from its next run after a freeze.
    // see: Each index's quality rule is frozen at its starting setting on the operator's word, with its one-step neighbours as versions
    public static bool ReadsQuality(IReadOnlyList<Core.Candidates.RegisterRow> standing, string index) =>
        standing.Any(row => Core.Candidates.CandidateEvaluators.Find(row.Evaluator) is Core.Candidates.QualityCandidate rule && rule.Index == index);

    // From 22.3 whether a run reads the short-term dip's history on an index: only where a rule of the family stands on it
    // when the run begins, so the monthly run reads the family from its next run after a freeze.
    // see: Each index's dip is frozen at the setting its sweep would run with the neighbours meeting the floors and the market variant as versions
    // From 21.5 why a frozen heavyweights book's menu is read against no book: its rule reads the menu's sale under the
    // 200-day average alone, which it states already or which the engines walk on no frozen book of their own.
    public static string BookMenuWhy(Core.Candidates.RegisterRow book) =>
        Core.Candidates.CandidateEvaluator.Read(book.Parameters).GetValueOrDefault(Core.Candidates.IndexHeavyweightCandidate.AverageExitParameter) == 1
            ? "its live book is frozen and sells under its 200-day average already, the one change of the menu its rule reads"
            : "its live book is frozen, and the engines walk the menu's sale under the 200-day average on no frozen book of their own";

    // From 21.5 a family's live rule standing on an index as the register counts the family there; none where none stands.
    public static Core.Candidates.RegisterRow? LiveOn(IReadOnlyList<Core.Candidates.RegisterRow> standing, string index, string family) =>
        Core.Candidates.FamilyRecords.LiveOf(Core.Candidates.CandidateFamily.In(standing, LoopDecisions.RegisterFamilyOf(index, family)));

    // From 21.5 a choice of the dip's grid as the change an approval would register: its places with the drop's volume as
    // the last, where the second stage's levels it crossed are none or the drop's volume alone, which a dip registration
    // states; none where it crossed another, which no registration of the dip can state.
    // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
    public static LoopChange? DipChange(string index, OwnProcedures.SwingChoice choice)
    {
        if (choice.Levels.Any(level => level.Dial != IndexSweepRunner.DipRead.VolumeDial))
        {
            return null;
        }

        int[] places = [.. choice.Setting, choice.Levels.Count > 0 ? 1 : 0];

        return LoopChange.OfSetting(places, LoopRegistrations.KeyOf(index, places), 0);
    }

    public static bool ReadsDip(IReadOnlyList<Core.Candidates.RegisterRow> standing, string index) =>
        standing.Any(row => Core.Candidates.CandidateEvaluators.Find(row.Evaluator) is Core.Candidates.DipCandidate rule && rule.Index == index);

    // From 22.15 whether a run lays out the Fundamentals family's history on an index: only where a rule of the family stands
    // on it when the run begins, so the monthly run reads the family from its next run after a freeze.
    // see: Each index's Fundamentals rule is frozen on the operator's answers of 2026-10-28 with its one-step neighbours as versions
    public static bool ReadsImproving(IReadOnlyList<Core.Candidates.RegisterRow> standing, string index) =>
        standing.Any(row => Core.Candidates.CandidateEvaluators.Find(row.Evaluator) is Core.Candidates.ImprovingCandidate rule && rule.Index == index);

    // A rule's line for the console, a rule the history cannot walk naming what judges it instead.
    public static string RuleLine(RuleTested one, bool longRun = false) =>
        one.Why is { } why
            ? $"{one.Rule.Family}, {one.Rule.Rule}: not testable, {why}; {RuleVerdict.Judged}"
            : FormattableString.Invariant($"{one.Rule.Family}, {one.Rule.Rule}: {(one.Passed ? "passed" : "did not pass")} against {one.Against}; {(one.Verdict!.Adjusted is { } p ? FormattableString.Invariant($"adjusted p {p:0.####} against {LoopGate.Bar:0.####}") : FormattableString.Invariant($"{one.Verdict.Blocks} block(s), under the floor of {EquityBrief.Core.Returns.Blocks.Floor}"))}; better in {one.Verdict.Better} of {one.Verdict.Counted} counted year(s); {one.Verdict.Units} {one.Rule.Unit} unit(s){(one.Verdict.Counts ? string.Empty : ", short of the count")}")
                + (one.LeftOut is { } leftOut ? FormattableString.Invariant($"; left out {leftOut.Change} of its own trades the paper accounts would refuse and {leftOut.Rule} of what it is read against") : string.Empty)
                + (!longRun ? string.Empty : FundLineWords(one));

    // From the 23.7 correction the long test's second line beside a verdict, or that its walk gives none.
    // see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line
    public static string FundLineWords(RuleTested one) =>
        one.FundUnits is { } units
            ? FormattableString.Invariant($"; against the index's own fund held over the same sessions {(one.FundEdge is { } edge ? edge.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture) : "none")} a trade over {units}")
            : "; no fund line, its walk handing no trade's last session";

    // The register's rows, which the per-rule test reads the rules standing when its run began off.
    static async Task<IReadOnlyList<Core.Candidates.RegisterRow>> RegisterAsync(string databaseFile, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = ReadRegister;

        var rows = new List<Core.Candidates.RegisterRow>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            rows.Add(new Core.Candidates.RegisterRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                DateTimeOffset.Parse(reader.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                reader.IsDBNull(10) ? null : reader.GetString(10)));
        }

        return rows;
    }

    // The per-rule test's rows, each rule's and each of its test years', with its run log row, in one transaction under
    // the drain's lock; from 23.2 each rule with the sessions a block of its waits, the sessions from the test span's first
    // to the history's newest, the year its verdict was judged from, and each unit of its evidence by its session and that
    // session's place from the test span's first, which the pooled step sums across the indices.
    // see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule
    public async Task WriteRulesAsync(string runId, string month, string index, DateOnly through, DateTimeOffset started, int folds, IReadOnlyList<RuleTested> tested, IReadOnlyList<DateOnly> calendar, int opens, CancellationToken cancellation = default, string history = LongTest.Standing, string? carried = null)
    {
        using var held = await DrainLock.AcquireAsync(dataRoot, () => (pause ?? Task.Delay)(Poll, cancellation), cancellation);
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        await using var transaction = connection.BeginTransaction();
        var years = 0;
        var units = 0;
        var carriedRules = 0;

        static object Or(object? value) => value ?? DBNull.Value;

        if (carried is not null)
        {
            async Task<int> CarryAsync(string sql)
            {
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = sql;
                command.Parameters.AddWithValue("$run_id", runId);
                command.Parameters.AddWithValue("$carried", carried);
                command.Parameters.AddWithValue("$index_code", index);
                command.Parameters.AddWithValue("$not_reached", RuleTests.NotReached);

                return await command.ExecuteNonQueryAsync(cancellation);
            }

            carriedRules = await CarryAsync(CarryRules);
            units += await CarryAsync(CarryRuleUnits);
            years += await CarryAsync(CarryRuleYears);
        }

        foreach (var one in tested)
        {
            var verdict = one.Verdict;

            await ExecuteAsync(connection, transaction, InsertRule,
            [
                ("$run_id", runId),
                ("$month", month),
                ("$index_code", index),
                ("$family", one.Rule.Family),
                ("$rule", one.Rule.Rule),
                ("$standing", one.Rule.Standing),
                ("$words", one.Rule.Words),
                ("$against", one.Against),
                ("$unit", one.Rule.Unit),
                ("$units", Or(verdict?.Units)),
                ("$blocks", Or(verdict?.Blocks)),
                ("$adjusted", Or(verdict?.Adjusted)),
                ("$gate", Or(verdict is null ? null : verdict.Gate ? 1 : 0)),
                ("$stable", Or(verdict is null ? null : verdict.Stable ? 1 : 0)),
                ("$counted", Or(verdict?.Counted)),
                ("$better", Or(verdict?.Better)),
                ("$trimmed", Or(verdict?.Trimmed)),
                ("$counts", Or(verdict is null ? null : verdict.Counts ? 1 : 0)),
                ("$passed", one.Passed ? 1 : 0),
                ("$why", Or(one.Why)),
                ("$cap", one.Rule.Cap),
                ("$span", calendar.Count == 0 ? DBNull.Value : calendar.Count - 1 - opens),
                ("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                ("$judged_from", Or(one.JudgedFrom)),
                ("$history", history),
                ("$fund_units", Or(one.FundUnits)),
                ("$fund_edge", Or(one.FundEdge)),
                ("$rule_left_out", Or(one.LeftOut?.Rule)),
                ("$change_left_out", Or(one.LeftOut?.Change)),
            ], cancellation);

            foreach (var (unit, at) in (one.Evidence?.Units ?? []).Select((unit, at) => (unit, at)))
            {
                units++;

                await ExecuteAsync(connection, transaction, InsertRuleUnit,
                [
                    ("$run_id", runId),
                    ("$index_code", index),
                    ("$family", one.Rule.Family),
                    ("$rule", one.Rule.Rule),
                    ("$unit", at),
                    ("$session_date", calendar[unit.Session].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    ("$place", unit.Session - opens),
                    ("$figure", Or(unit.Proposed)),
                    ("$compared", Or(unit.Current)),
                ], cancellation);
            }

            foreach (var year in one.Evidence?.Years ?? [])
            {
                years++;

                await ExecuteAsync(connection, transaction, InsertRuleYear,
                [
                    ("$run_id", runId),
                    ("$index_code", index),
                    ("$family", one.Rule.Family),
                    ("$rule", one.Rule.Rule),
                    ("$year", year.Year),
                    ("$complete", year.Complete ? 1 : 0),
                    ("$units", year.ProposedUnits),
                    ("$total", year.ProposedTotal),
                    ("$compared_units", year.CurrentUnits),
                    ("$compared_total", year.CurrentTotal),
                ], cancellation);
            }
        }

        await ExecuteAsync(connection, transaction, AppendRun,
        [
            ("$run_id", runId),
            ("$stage", RulesVerb),
            ("$started_at", started.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$ended_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$rows_written", tested.Count + carriedRules + years + units),
            ("$detail", RulesDetail(tested, index, month, through, folds) + (carried is null ? string.Empty : FormattableString.Invariant($"; going on from {carried}, {carriedRules} line(s) it judged carried with their verdicts"))),
        ], cancellation);

        await transaction.CommitAsync(cancellation);
    }

    // The swing filter's open version and its settings, none before a version is opened.
    const string OpenVersion = "SELECT version, settings FROM filter_version WHERE closed_at IS NULL ORDER BY opened_at DESC, rowid DESC LIMIT 1;";

    // The newest shape proposal written for a version and not yet decided, with its levers.
    const string NewestShape = "SELECT id, levers FROM shape_proposal WHERE version = $version AND decision IS NULL ORDER BY id DESC LIMIT 1;";

    internal static async Task<(string Version, FilterSettings Settings)?> OpenVersionAsync(string databaseFile, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = OpenVersion;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation) ? (reader.GetString(0), FilterSettings.Read(reader.GetString(1))) : null;
    }

    static async Task<(long Id, IReadOnlyList<(string Setting, double Proposed)> Moves)?> ShapeMovesAsync(string databaseFile, string version, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = NewestShape;
        command.Parameters.AddWithValue("$version", version);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation) ? (reader.GetInt64(0), ShapeProcedures.MovesOf(reader.GetString(1))) : null;
    }

    // The answers the idea generator stored, read through the one reader of them: each prompt's newest read into its
    // labels, a refused answer holding none.
    static async Task<Func<string, IReadOnlyList<IdeaLabel>?>> StoredIdeasAsync(string databaseFile, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var stored = await LoopIdeas.NewestAsync(connection, cancellation);

        return key => stored.TryGetValue(key, out var idea) && idea.Outcome == LoopIdeas.Answered ? IdeaPrompt.Read(idea.Answer, null).Labels : null;
    }

    // The tree models earlier runs stored, which a rule standing at an approved change of the learned score's
    // challenger is walked by.
    static async Task<Func<long, TreeModel?>> StoredTreesAsync(string databaseFile, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return await StoredTrees.ReadAsync(connection, null, cancellation);
    }

    // The setting an approval stored for each family of an index, the newest a family.
    static async Task<IReadOnlyDictionary<string, LoopChange>> StandingAsync(string databaseFile, string index, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return await EquityBrief.Worker.Indices.IndexFamilies.StoredSettingsAsync(connection, index, cancellation);
    }

    // A family's finished setups on all three indices as the learned score learns on them, none on a store whose ledger
    // holds none; a run through a day before the scorecard's readings join the loop reads them as none.
    // see: The fundamentals scorecard and the quality family join phase 22 ahead of the hold on new work, and the monthly run reads none of them before its first run after 2026-11-07
    // From 21.5 a book family's setups, which hold no stop, each read at a distance of one typical move, which scales every
    // label alike and moves no score's order.
    public static async Task<ScoreRows> FinishedAsync(string databaseFile, string family, DateOnly through, CancellationToken cancellation = default, bool book = false)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var count = connection.CreateCommand();

        count.CommandText = book ? FinishedBookCount : FinishedCount;
        count.Parameters.AddWithValue("$family", family);

        var rows = new ScoreRows(Convert.ToInt32(await count.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture), through);

        await using var command = connection.CreateCommand();

        command.CommandText = book ? FinishedBookSetups : FinishedSetups;
        command.Parameters.AddWithValue("$family", family);

        await using var reader = await command.ExecuteReaderAsync(cancellation);
        var readings = new double?[EquityBrief.Core.Ledger.LedgerReadings.Count];

        while (await reader.ReadAsync(cancellation))
        {
            for (var at = 0; at < readings.Length; at++)
            {
                readings[at] = reader.IsDBNull(5 + at) || !EquityBrief.Core.Ledger.LedgerReadings.LoopReads(at, through) ? null : reader.GetDouble(5 + at);
            }

            rows.Add(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                readings,
                reader.GetDouble(3),
                reader.IsDBNull(4) ? 1.0 : reader.GetDouble(4));
        }

        return rows;
    }

    // From 21.5 a book family's settled setups on an index as its engines search them: each member's place in the history
    // and its bar and session there, the session its holding ended on and its edge; a setup of a stock or a session the
    // history does not hold is left out.
    public static async Task<IReadOnlyList<RuleListing>> BookSetupsAsync(string databaseFile, LoopRead read, string family, CancellationToken cancellation = default)
    {
        var names = read.Series.Select((one, name) => (one.Name.Ticker, name)).DistinctBy(pair => pair.Ticker, StringComparer.Ordinal).ToDictionary(pair => pair.Ticker, pair => pair.name, StringComparer.Ordinal);
        var sessionAt = read.Calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var setups = new List<RuleListing>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = BookSetups;
        command.Parameters.AddWithValue("$index", read.Index);
        command.Parameters.AddWithValue("$family", family);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var session = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var ended = DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (names.TryGetValue(reader.GetString(0), out var name) && sessionAt.TryGetValue(session, out var at) && sessionAt.TryGetValue(ended, out var end)
                && Array.BinarySearch(read.Series[name].SessionAt, at) is var bar && bar >= 0)
            {
                setups.Add(new RuleListing(name, bar, at, end, reader.GetDouble(3)));
            }
        }

        return setups;
    }

    // The history an index's procedures are run over, which the fundamentals-first family's search reads too.
    public static async Task<LoopRead> ReadAsync(string index, SweepHistory history, DateOnly through, SweepHistoryInputs inputs, CancellationToken cancellation)
    {
        var companies = await history.HeavyweightAsync(through, cancellation);
        var income = await history.IncomeAsync(through, cancellation);
        var calendar = inputs.Sessions;
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var firstScored = Array.FindIndex(calendar, session => session >= SweepColumns.FirstScored);
        var series = new SweepSeries[inputs.Names.Count];

        Parallel.For(0, inputs.Names.Count, name => series[name] = SweepColumns.Series(inputs.Names[name], sessionAt));

        return new LoopRead(
            index,
            inputs,
            series,
            SweepColumns.Sessions(series, calendar),
            SweepBenchmark.On(series, calendar.Length),
            companies,
            income,
            calendar,
            firstScored,
            LoopFolds.Of(calendar, through));
    }

    // From 23.7 the long history's record the per-rule test walks: the long reader's history scored from its own first
    // session, its folds from the price families' first test year, each family's own read off them when it is judged.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    public static async Task<LoopRead> ReadLongAsync(string index, SweepHistory history, DateOnly through, SweepHistoryInputs inputs, CancellationToken cancellation)
    {
        var standing = await ReadAsync(index, history, through, inputs, cancellation);
        var calendar = standing.Calendar;

        return standing with
        {
            FirstScored = Array.FindIndex(calendar, session => session >= Core.History.LongLedger.FirstScored),
            Folds = LoopFolds.Of(calendar, through, Core.Loop.LongTest.PriceFirstTestYear),
            Long = true,
        };
    }

    // The S&P 500 pullback's candidates the swing filter's walk reads, scored from the read's own first scored session: the
    // sweep's first on the standing years, and the long history's first on the long test's, so a setup of 2010 walks there.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    public static (IdeaReplay Replay, IReadOnlyList<SweepCandidate> Candidates) PullbackCandidates(LoopRead read, IReadOnlyList<SweepMarketSeries> market, Action<string>? progress = null)
    {
        var (replay, _, candidates) = SweepIdeasRunner.ReadWithCandidates(read.Inputs, market, progress, read.FirstScored >= 0 ? read.Calendar[read.FirstScored] : null);

        return (replay, candidates);
    }

    // From 23.7 a rule the long walk could not walk, kept with the reason that it is read on the standing years alone.
    static RuleUnderTest StandingAlone(RuleUnderTest rule) =>
        rule.Why is { } why ? rule with { Why = "read on the standing years alone, the long history's walk not reaching it: " + why } : rule;

    // From 21.17 the local model's cutoff the newest reading version whose history read is complete states, which a rule
    // or a change reading a release reading is judged from; none before one is.
    public async Task<DateOnly?> NewestCutoffAsync(CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return await ReleaseReadings.CompleteVersionsAsync(connection, null, cancellation) is [var newest, ..]
            ? await ReleaseReadings.CutoffAsync(connection, newest, cancellation)
            : null;
    }

    // Each rule's proposals judged together, in the order they were brought; from 21.17 one whose change reads a release
    // reading judged on the test years from the local model's cutoff's year alone where a reading version states one, its
    // earlier years kept in its evidence and printed beside its verdict.
    // see: A rule or a change reading a release reading is judged on the test years from the model's cutoff's year alone, the earlier years printed beside it
    public static IReadOnlyList<Tested> Judge(LoopRead read, IReadOnlyList<LoopProposalRead> proposals, DateOnly? cutoff = null)
    {
        var verdicts = new Dictionary<LoopProposalRead, LoopVerdict>();

        LoopEvidence Judged(LoopProposalRead proposal) =>
            cutoff is { } day && ReleaseJudging.Reads(proposal.Words) ? LoopJudge.From(proposal.Evidence, read.Calendar, day.Year) : proposal.Evidence;

        foreach (var rule in proposals.GroupBy(proposal => proposal.Family, StringComparer.Ordinal))
        {
            var group = rule.ToArray();
            var judged = LoopJudge.Judge([.. group.Select(Judged)], read.Opens, read.Newest, group.Max(proposal => proposal.Cap));

            for (var at = 0; at < group.Length; at++)
            {
                verdicts[group[at]] = judged[at];
            }
        }

        return [.. proposals.Select(proposal => new Tested(proposal, verdicts[proposal]) { LeftOut = Judged(proposal).LeftOut })];
    }

    // The run, its proposals and their test years, in one transaction under the drain's lock.
    public async Task WriteAsync(
        string runId,
        string month,
        string index,
        DateOnly through,
        DateTimeOffset started,
        int folds,
        IReadOnlyList<Tested> tested,
        CancellationToken cancellation = default,
        IReadOnlyDictionary<string, IReadOnlyList<AutopsyFigure>>? findings = null,
        IReadOnlyDictionary<string, IReadOnlyList<ReadingSpread>>? spreads = null,
        IReadOnlyList<FittedScore>? scores = null)
    {
        using var held = await DrainLock.AcquireAsync(dataRoot, () => (pause ?? Task.Delay)(Poll, cancellation), cancellation);
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        await using var transaction = connection.BeginTransaction();

        await ExecuteAsync(connection, transaction, InsertRun,
        [
            ("$run_id", runId),
            ("$month", month),
            ("$index_code", index),
            ("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("$started_at", started.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$ended_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$folds", folds),
        ], cancellation);

        foreach (var (proposal, verdict, leftOut) in tested.Select(one => (one.Proposal, one.Verdict, one.LeftOut)))
        {
            await ExecuteAsync(connection, transaction, InsertProposal,
            [
                ("$run_id", runId),
                ("$index_code", index),
                ("$family", proposal.Family),
                ("$proposal", proposal.Proposal),
                ("$words", (object?)proposal.Words ?? DBNull.Value),
                ("$current_words", proposal.Current),
                ("$unit", proposal.Unit),
                ("$units", verdict.Units),
                ("$blocks", verdict.Blocks),
                ("$adjusted", (object?)verdict.Adjusted ?? DBNull.Value),
                ("$gate", verdict.Gate ? 1 : 0),
                ("$stable", verdict.Stable ? 1 : 0),
                ("$counted", verdict.Counted),
                ("$better", verdict.Better),
                ("$trimmed", (object?)verdict.Trimmed ?? DBNull.Value),
                ("$counts", verdict.Counts ? 1 : 0),
                ("$detectable", (object?)verdict.Detectable ?? DBNull.Value),
                ("$stable_folds", proposal.StableFolds),
                ("$passed", verdict.Passes && proposal.Words is not null ? 1 : 0),
                ("$finding", (object?)proposal.Finding ?? DBNull.Value),
                ("$change", (object?)proposal.Change?.Json ?? DBNull.Value),
                ("$rule_left_out", (object?)leftOut?.Rule ?? DBNull.Value),
                ("$change_left_out", (object?)leftOut?.Change ?? DBNull.Value),
            ], cancellation);

            foreach (var (fold, chosen) in proposal.Folds)
            {
                var year = proposal.Evidence.Years.First(one => one.Year == fold.Year);

                await ExecuteAsync(connection, transaction, InsertTest,
                [
                    ("$run_id", runId),
                    ("$index_code", index),
                    ("$family", proposal.Family),
                    ("$proposal", proposal.Proposal),
                    ("$year", fold.Year),
                    ("$complete", fold.Complete ? 1 : 0),
                    ("$chosen", (object?)chosen ?? DBNull.Value),
                    ("$current_units", year.CurrentUnits),
                    ("$proposed_units", year.ProposedUnits),
                    ("$current_total", year.CurrentTotal),
                    ("$proposed_total", year.ProposedTotal),
                ], cancellation);
            }
        }

        // Each family's reference, the rule today's units over the test years, once a family: the first proposal of the
        // family carrying one, every proposal of a family being tested against the same rule.
        // see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running
        foreach (var family in tested.Select(one => one.Proposal).Where(one => one.Reference is not null).GroupBy(one => one.Family, StringComparer.Ordinal))
        {
            var place = 0;

            foreach (var unit in family.First().Reference!.OrderBy(one => one.Entered))
            {
                await ExecuteAsync(connection, transaction, InsertReference,
                [
                    ("$run_id", runId),
                    ("$index_code", index),
                    ("$family", family.Key),
                    ("$place", ++place),
                    ("$entered", unit.Entered.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    ("$edge", unit.Edge),
                ], cancellation);
            }
        }

        foreach (var (family, figures) in findings ?? new Dictionary<string, IReadOnlyList<AutopsyFigure>>())
        {
            foreach (var figure in figures)
            {
                await ExecuteAsync(connection, transaction, InsertFinding,
                [
                    ("$run_id", runId),
                    ("$index_code", index),
                    ("$family", family),
                    ("$figure", figure.Figure),
                    ("$value", (object?)figure.Value ?? DBNull.Value),
                    ("$trades", figure.Trades),
                    ("$words", figure.Words),
                ], cancellation);
            }
        }

        foreach (var (family, spread) in spreads ?? new Dictionary<string, IReadOnlyList<ReadingSpread>>())
        {
            foreach (var one in spread)
            {
                await ExecuteAsync(connection, transaction, InsertReading,
                [
                    ("$run_id", runId),
                    ("$index_code", index),
                    ("$family", family),
                    ("$reading", one.Column),
                    ("$units", one.Units),
                    ("$winners", one.Winners),
                    ("$losers", one.Losers),
                    ("$winners_median", (object?)one.WinnersMedian ?? DBNull.Value),
                    ("$losers_median", (object?)one.LosersMedian ?? DBNull.Value),
                    ("$deciles", System.Text.Json.JsonSerializer.Serialize(one.Deciles)),
                ], cancellation);
            }
        }

        foreach (var score in scores ?? [])
        {
            await ExecuteAsync(connection, transaction, InsertModel,
            [
                ("$run_id", runId),
                ("$index_code", index),
                ("$family", score.Family),
                ("$kind", score.Kind),
                ("$year", score.Year),
                ("$learned_from", score.LearnedFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                ("$learned_before", score.LearnedBefore.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                ("$setups", score.Model.Rows),
                ("$readings", string.Join(",", score.Model.Readings.Select(reading => EquityBrief.Core.Ledger.LedgerReadings.All[reading].Column))),
                ("$parameters", score.Model.Canonical()),
                ("$hash", score.Model.Hash),
                ("$pin", score.Pin),
                ("$words", score.Words),
            ], cancellation);
        }

        await ExecuteAsync(connection, transaction, AppendRun,
        [
            ("$run_id", runId),
            ("$stage", Verb),
            ("$started_at", started.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$ended_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$rows_written", 1 + tested.Count + tested.Sum(one => one.Proposal.Folds.Count)),
            ("$detail", FormattableString.Invariant($"{tested.Count(one => one.Passed)} of {tested.Count} proposal(s) passed on the {DecisionCards.NameOf(index)} for {month}, through {through:yyyy-MM-dd}, over {folds} fold(s)")),
        ], cancellation);

        await transaction.CommitAsync(cancellation);
    }

    // A proposal's line for the console.
    public static string Line(Tested one)
    {
        var (proposal, verdict) = (one.Proposal, one.Verdict);
        var gate = verdict.Adjusted is { } p ? FormattableString.Invariant($"adjusted p {p:0.####} against {LoopGate.Bar:0.####}") : FormattableString.Invariant($"{verdict.Blocks} block(s), under the floor of {EquityBrief.Core.Returns.Blocks.Floor}");

        return FormattableString.Invariant(
            $"{proposal.Family}, {proposal.Proposal}: {(one.Passed ? "passed" : "did not pass")}; {proposal.Words ?? "no setting chosen on all finished data"}; {gate}; better in {verdict.Better} of {verdict.Counted} counted year(s){(verdict.Stable ? string.Empty : ", short of the stability screen")}; {verdict.Units} {proposal.Unit} unit(s){(verdict.Counts ? string.Empty : ", short of the count")}{(one.BeatsRidge == false ? ", not above the learned score's proposal of its kind" : string.Empty)}; {proposal.StableFolds} of {proposal.Folds.Count} folds {(proposal.Proposal.StartsWith(RidgeScore.Proposal, StringComparison.Ordinal) || proposal.Proposal.StartsWith(TreeScore.Proposal, StringComparison.Ordinal) ? "fitted a score" : proposal.Proposal.StartsWith(IdeaProcedures.Prefix, StringComparison.Ordinal) ? "named the same idea" : "within a step")}");
    }

    static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(cancellation);
    }
}
