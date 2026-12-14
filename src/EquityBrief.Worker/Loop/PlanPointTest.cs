using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.History;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ladders;
using EquityBrief.Core.Levels;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Swings;
using EquityBrief.Core.Time;
using EquityBrief.Core.Volume;
using EquityBrief.Data;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Filter;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Research;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// The traded plan's buy and sell points tested over the long history, by hand and on one index at a time: every setup the
// pullback, the breakout, the drift and the dip passed under its live rule, the long ledger's from 2005 and the standing
// ledger's from 2019, walked under every combination of an entry, a stop and a sale over the long reader's closes, its
// levels plan read as of its session from the bands and the trend the night's own functions read. Each combination's
// figures by year, era and market regime go to a report under the data root's loop folder, and each family's recommended
// combination over the years no setting was chosen on, beside the traded plan's, to `plan_point`. It registers nothing and
// moves no plan, rule or version.
// see: Every price family's traded plan's buy and sell points are tested over the long history and one combination is recommended a family an index
public sealed class PlanPointTest(IClock clock, string databaseFile, string dataRoot, TextWriter output) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.PlanPoint, Touch.Insert),
            new StoreTouch(Store.LongFiling, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.PulledCompany, Touch.Read),
            new StoreTouch(Store.LongFact, Touch.Read),
            new StoreTouch(Store.FiledFact, Touch.Read),
            new StoreTouch(Store.PulledRevenue, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Verb = "plan-points";

    // The example the operator named: CTSH as the S&P 500's night of 2026-11-06 flagged it.
    public const string ExampleTicker = "CTSH";
    public static DateOnly ExampleSession { get; } = new(2026, 11, 6);

    // Each index's own fund, held over a pick's own sessions as the second line beside its benchmark, and the market the
    // regime reads.
    public static IReadOnlyDictionary<string, string> Funds => FundLine.Funds;

    public const string Market = "GSPC";

    public const int RegimeDays = 200;

    const string Setups = @"
        SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value
        FROM long_setup WHERE index_code = $index AND live_pass = 1 AND family IN ('pullback', 'breakout', 'drift', 'dip')
        UNION ALL
        SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value
        FROM setup WHERE index_code = $index AND live_pass = 1 AND session_date >= $standing AND family IN ('pullback', 'breakout', 'drift', 'dip');";

    const string ExampleSetups = @"
        SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value
        FROM setup WHERE index_code = $index AND ticker = $ticker AND session_date = $session AND family IN ('pullback', 'breakout', 'drift', 'dip');";

    const string InsertPlanPoint = @"
        INSERT INTO plan_point (run_id, index_code, family, through, setups, combination, picks, fills, fill_rate, hit_rate, break_even, result_per_pick, edge_per_pick, edge_per_fill, days_held, worst_drawdown, traded_fills, traded_edge_per_pick, later_fills, later_edge_per_pick, traded_later_edge_per_pick, fund_edge_per_pick, traded_fund_edge_per_pick, later_fund_edge_per_pick, traded_later_fund_edge_per_pick, traded_later_picks, live_later_move, live_later_up, live_later_fills)
        VALUES ($run_id, $index_code, $family, $through, $setups, $combination, $picks, $fills, $fill_rate, $hit_rate, $break_even, $result_per_pick, $edge_per_pick, $edge_per_fill, $days_held, $worst_drawdown, $traded_fills, $traded_edge_per_pick, $later_fills, $later_edge_per_pick, $traded_later_edge_per_pick, $fund_edge_per_pick, $traded_fund_edge_per_pick, $later_fund_edge_per_pick, $traded_later_fund_edge_per_pick, $traded_later_picks, $live_later_move, $live_later_up, $live_later_fills);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows_written, 0, 0, '0', $detail);";

    public const string All = "all years";
    public const string Unseen = "years no setting was chosen on";

    // The years the settings were chosen on, which the recommendation, chosen on the years before them, never read: a
    // recommendation's edge over the years it was chosen on reads high for having been chosen there, so its edge here
    // stands beside it.
    public const string Chosen = "years the settings were chosen on";

    // A flagged setup as the ledger stored it.
    public sealed record FlaggedSetup(string Family, string Ticker, DateOnly Session, double Entry, double Stop, double? Target, double? Trail, int Cap, double? CompanyValue);

    // Why a session draws no levels plan, which the report prints beside a combination it could not place.
    public const string NoTypicalMove = "no typical daily move is read on the session";

    // One combination's outcome on one setup, as the example prints it, and from the 23.10 correction of 2026-11-13 its move
    // from the fill to the sale as a fraction of the fill, before costs, where it ended with a result.
    public sealed record Worked(PlanCombination Combination, double? Level, double? Fill, double? Stop, string Sale, PlanPick? Pick, string Words)
    {
        public double? Move { get; init; }

        // From the second 23.10 correction of 2026-11-13, whether its sale placed no price above the fill, so it was held to its
        // stop or its time limit: the time limit alone, the staged sales with no level above it, the first band above with none.
        public bool NoPriceAbove { get; init; }

        // Where it was walked buying in a range, the side of the range a pick not bought opened on; none for every other.
        // see: Every buy at the next open carries a range from its last close, its widths chosen by test on the early years for each index
        public string? NotBought { get; init; }

        // Whether the paper accounts would refuse it, so it buys nothing and stands as a pick offered and never filled.
        // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
        public bool LeftOut { get; init; }
    }

    public const string TooCloseWords = "its stop stands under half a typical day below its buy price";

    // From the 23.10 correction of 2026-11-13 a plan's fills over a group of setups: their mean move from the fill to the sale as
    // a fraction of the fill, the share of them that sold above their fill, and how many.
    // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
    public sealed record PlanMoves(double Move, double Up, int Fills);

    // The plans a family's take-profit shapes are walked on: the plan it trades after the restart where that holds no take-profit,
    // unlabelled, whose choice the run writes; and on the operator's decision of 2026-11-18, C, with '--every-take-profit' its live
    // and its recommended plans as well, each without its take-profit and each once, labelled, whose choices are printed alone.
    public static IReadOnlyList<(string Label, PlanCombination Plan)> TakeProfitBases(PlanCombination today, PlanCombination live, PlanCombination? recommended, bool every)
    {
        var bases = new List<(string Label, PlanCombination Plan)>();

        if (today.TakeProfit is null)
        {
            bases.Add((string.Empty, today));
        }

        if (every)
        {
            foreach (var (label, plan) in new[] { ("the live plan", (PlanCombination?)live), ("the recommended plan", recommended) })
            {
                if (plan is not null && (plan with { TakeProfit = null, Half = false, Placing = default }) is var bare && bases.TrueForAll(one => one.Plan.Words != bare.Words))
                {
                    bases.Add((label, bare));
                }
            }
        }

        return bases;
    }

    public async Task<int> RunAsync(string index, bool print, CancellationToken cancellation = default, bool driftChecks = false, string? only = null, bool driftReport = false, bool everyTakeProfit = false, bool sized = false)
    {
        if (!Funds.TryGetValue(index, out var fund))
        {
            output.WriteLine($"{Verb}: name '--index GSPC', 'MID' or 'SML'");

            return 2;
        }

        if (only is not null && !PlanPoints.Families.Contains(only, StringComparer.Ordinal))
        {
            output.WriteLine($"{Verb}: name '--family pullback', 'breakout', 'drift' or 'dip'");

            return 2;
        }

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            output.WriteLine($"{Verb}: the night holds the store ({holder}); run it once the night has finished");

            return 2;
        }

        var started = clock.UtcNow;
        var history = new SweepHistory(databaseFile);
        var through = await history.NewestSessionAsync(cancellation);
        var longHistory = new LongHistoryReader(databaseFile);
        var inputs = await longHistory.ReadAsync(index, through, output.WriteLine, cancellation);
        var calendar = inputs.Sessions;
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var series = new SweepSeries[inputs.Names.Count];

        Parallel.For(0, inputs.Names.Count, name => series[name] = SweepColumns.Series(inputs.Names[name], sessionAt));

        var market = await longHistory.SeriesOfAsync([Market, fund], through, cancellation);
        var regime = RegimeOf(market.FirstOrDefault(one => one.Series == Market));
        var held = market.FirstOrDefault(one => one.Series == fund)?.Closes.ToDictionary(one => one.Session, one => one.Close) ?? [];
        var setups = await SetupsAsync(Setups, [("$index", index), ("$standing", Text(LongLedger.StandingFrom))], cancellation);

        // A run given one family walks and writes that family's setups alone.
        if (only is not null)
        {
            setups = [.. setups.Where(one => one.Family == only)];
        }

        var names = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        for (var name = 0; name < series.Length; name++)
        {
            (names.TryGetValue(series[name].Name.Ticker, out var list) ? list : names[series[name].Name.Ticker] = []).Add(name);
        }

        output.WriteLine(FormattableString.Invariant($"{Verb}: {setups.Count} flagged setup(s) of the four families on the {DecisionCards.NameOf(index)} through {Text(through)}, each walked under {PlanPoints.Combinations.Count} combination(s)"));

        var walker = new Walker(series, calendar, names, held, regime);

        if (driftChecks)
        {
            return await DriftChecksAsync(index, setups, walker, cancellation);
        }

        if (driftReport)
        {
            return await DriftReportAsync(index, setups, walker, cancellation);
        }

        // With the sized walk alone, each family's live plan beside the same plan sized to the stock, each per $1 risked against
        // the benchmark over the years before 2019 and from 2019, printed and nothing written.
        // see: The plan sized to the stock stops at the nearer of the support band and 2 typical days under the buy, and takes profit on the whole at 2 times that risk within 20 sessions
        if (sized)
        {
            var plans = LivePlans(await RegisterAsync(cancellation), clock.UtcNow, index);
            var asTraded = PlanPoints.Combinations.First(PlanPrices.Traded);

            foreach (var family in PlanPoints.Families.Where(one => only is null || one == only))
            {
                var live = plans.GetValueOrDefault(family) ?? asTraded;
                var variant = PlanPoints.Sized(live);
                var walkedSized = Tallied(walker, [.. setups.Where(one => one.Family == family)], [live, variant], cancellation);
                var (liveBefore, liveFrom) = walkedSized[live.Words];
                var (sizedBefore, sizedFrom) = walkedSized[variant.Words];

                output.WriteLine(FormattableString.Invariant($"{Verb}: sized: {family} | live {live.Words}: {Shown(liveBefore?.EdgePerPick)} over {liveBefore?.Fills ?? 0} fill(s) before {LongLedger.StandingFrom.Year}, {Shown(liveFrom?.EdgePerPick)} over {liveFrom?.Fills ?? 0} from it | sized {variant.Words}: {Shown(sizedBefore?.EdgePerPick)} over {sizedBefore?.Fills ?? 0} fill(s) before {LongLedger.StandingFrom.Year}, {Shown(sizedFrom?.EdgePerPick)} over {sizedFrom?.Fills ?? 0} from it"));
            }

            return 0;
        }

        var tallies = new Dictionary<(string Family, int Combination, string Group), PlanTally>();
        var unread = 0;
        var done = 0;

        PlanTally TallyOf(string family, int combination, string group) =>
            tallies.TryGetValue((family, combination, group), out var tally) ? tally : tallies[(family, combination, group)] = new PlanTally(group is All or Unseen);

        foreach (var chunk in setups.Chunk(4_000))
        {
            var walked = new PlanPick?[chunk.Length][];

            Parallel.For(0, chunk.Length, new ParallelOptions { CancellationToken = cancellation }, at => walked[at] = walker.Picks(chunk[at]));

            for (var at = 0; at < chunk.Length; at++)
            {
                if (walked[at] is not { Length: > 0 } picks)
                {
                    unread++;

                    continue;
                }

                for (var combination = 0; combination < picks.Length; combination++)
                {
                    if (picks[combination] is not { } pick)
                    {
                        continue;
                    }

                    var family = chunk[at].Family;

                    TallyOf(family, combination, All).Add(pick);
                    TallyOf(family, combination, pick.Era).Add(pick);
                    TallyOf(family, combination, pick.Regime).Add(pick);
                    TallyOf(family, combination, pick.Year.ToString(CultureInfo.InvariantCulture)).Add(pick);

                    TallyOf(family, combination, pick.Year < LongLedger.StandingFrom.Year ? Unseen : Chosen).Add(pick);
                }
            }

            done += chunk.Length;
            output.WriteLine(FormattableString.Invariant($"{Verb}: {done} of {setups.Count} setup(s) walked"));
        }

        var figures = tallies.ToDictionary(pair => pair.Key, pair => pair.Value.Figures());
        var picked = new List<(string Family, PlanCombination? Combination, PlanFigures? Figures, PlanFigures? Traded, int Setups)>();
        var traded = Array.FindIndex(PlanPoints.Combinations.ToArray(), one => one.Entry == PlanPoints.NextOpen && one.Stop == PlanPoints.RuleStop && one.Exit == PlanPoints.RuleSale);

        foreach (var family in PlanPoints.Families.Where(one => only is null || one == only))
        {
            var unseen = PlanPoints.Combinations
                .Select((combination, at) => (combination, figures.GetValueOrDefault((family, at, Unseen))))
                .Where(one => one.Item2 is not null)
                .Select(one => (one.combination, one.Item2!))
                .ToArray();
            var recommended = PlanPoints.Recommended(unseen);
            var at = recommended is null ? -1 : Array.IndexOf(PlanPoints.Combinations.ToArray(), recommended);

            picked.Add((family, recommended, at < 0 ? null : figures[(family, at, Unseen)], figures.GetValueOrDefault((family, traded, Unseen)), setups.Count(one => one.Family == family)));
        }

        // On the operator's order of 2026-11-10, items 1 and 2: a recommendation stopping 2 typical days under its buy walked
        // again at each wider stop, the one doing best from 2019 standing where it beats it there; then one buying at a zone or
        // the average walked beside the same distance under the close, the median of the level's distance in typical days over
        // the family's picks before 2019, at the same stop and sale, the distance standing only where it does better from 2019
        // by more than 0.02 risks a pick.
        // see: A recommendation stopping 2 typical days under its buy is walked again wider and buying at a level beside the same distance under the close, each kept where it does better from 2019
        var refinedSince = new Dictionary<(string Family, string Words), PlanFigures?>();
        var refinements = new List<string>();

        PlanFigures? SinceOf(string family, PlanCombination? combination) =>
            combination is null ? null
            : refinedSince.TryGetValue((family, combination.Words), out var refined) ? refined
            : figures.GetValueOrDefault((family, PlanPoints.Combinations.ToList().IndexOf(combination), Chosen));

        for (var at = 0; at < picked.Count; at++)
        {
            var (family, combination, chosen, plan, count) = picked[at];

            if (combination is null)
            {
                continue;
            }

            var ofFamily = setups.Where(one => one.Family == family).ToArray();
            var (final, finalUnseen) = (combination, chosen);

            if (combination.Stop == PlanPoints.TypicalStop(PlanPoints.WidestOfTheGrid))
            {
                PlanCombination[] wider = [.. PlanPoints.WiderDays.Select(days => combination with { Stop = PlanPoints.TypicalStop(days) })];
                var walkedWider = Tallied(walker, ofFamily, wider, cancellation);

                foreach (var one in wider)
                {
                    refinedSince[(family, one.Words)] = walkedWider[one.Words].Since;
                }

                var widest = PlanPoints.Wider(SinceOf(family, combination)?.EdgePerPick, [.. wider.Select(one => (one, walkedWider[one.Words].Since?.EdgePerPick))]);

                refinements.Add(FormattableString.Invariant($"The {family}'s stop of {PlanPoints.WidestOfTheGrid} typical days walked wider: from {LongLedger.StandingFrom.Year} {Shown(SinceOf(family, combination)?.EdgePerPick)} at {PlanPoints.WidestOfTheGrid}, ") + string.Join(", ", wider.Select(one => FormattableString.Invariant($"{Shown(walkedWider[one.Words].Since?.EdgePerPick)} over {walkedWider[one.Words].Since?.Fills ?? 0} fill(s) at {one.Stop}"))) + (widest is null ? "; the stop stays." : $"; {widest.Stop} stands."));

                if (widest is not null)
                {
                    (final, finalUnseen) = (widest, walkedWider[widest.Words].Unseen);
                }
            }

            if (final.Entry == PlanPoints.Average || PlanPoints.Zones.Contains(final.Entry))
            {
                if (final.Stop == PlanPoints.ZoneStop)
                {
                    refinements.Add($"The {family}'s entry at {final.Entry} keeps its zone: a plain distance under the close draws no zone's stop.");
                }
                else if (Median([.. ofFamily.Where(one => one.Session.Year < LongLedger.StandingFrom.Year).Select(one => walker.DistanceOf(one, final.Entry)).OfType<double>()]) is { } distance)
                {
                    var plain = final with { Entry = PlanPoints.DistanceEntry(Math.Round(distance, 2)) };
                    var walkedPlain = Tallied(walker, ofFamily, [plain], cancellation);

                    refinedSince[(family, plain.Words)] = walkedPlain[plain.Words].Since;

                    var replaces = PlanPoints.DistanceReplaces(SinceOf(family, final)?.EdgePerPick, walkedPlain[plain.Words].Since?.EdgePerPick);

                    refinements.Add(FormattableString.Invariant($"The {family}'s entry at {final.Entry} beside {plain.Entry}, the median distance before {LongLedger.StandingFrom.Year}: from {LongLedger.StandingFrom.Year} {Shown(SinceOf(family, final)?.EdgePerPick)} against {Shown(walkedPlain[plain.Words].Since?.EdgePerPick)} over {walkedPlain[plain.Words].Since?.Fills ?? 0} fill(s); ") + (replaces ? "the plain distance stands." : FormattableString.Invariant($"the entry at {final.Entry} stays, within {PlanPoints.ZoneKeptWithin} or better.")));

                    if (replaces)
                    {
                        (final, finalUnseen) = (plain, walkedPlain[plain.Words].Unseen);
                    }
                }
                else
                {
                    refinements.Add($"The {family}'s {final.Entry} keeps its level: no pick before {LongLedger.StandingFrom.Year} drew one under its close.");
                }
            }

            picked[at] = (family, final, finalUnseen, plan, count);
        }

        // From 23.10 the traded plan a family is read against is the plan its live rule on the index states, the next open at
        // its own stop and sale where it states none: one off the grid walked as a refinement is, so each pick's record and
        // each recommendation read against what the family trades after the restart.
        // see: At phase 23's restart each price family's live rule takes the plan its long test recommends where it beats today's plan from 2019 above the ruled benchmark, today's plan kept beside it as a variant
        var livePlans = LivePlans(await RegisterAsync(cancellation), clock.UtcNow, index);
        var tradedSince = new Dictionary<string, PlanFigures?>(StringComparer.Ordinal);

        for (var at = 0; at < picked.Count; at++)
        {
            var (family, combination, chosen, plan, count) = picked[at];

            tradedSince[family] = figures.GetValueOrDefault((family, traded, Chosen));

            if (livePlans.GetValueOrDefault(family) is not { } live)
            {
                continue;
            }

            var inGrid = PlanPoints.Combinations.ToList().IndexOf(live);
            var (liveUnseen, liveSince) = inGrid >= 0
                ? (figures.GetValueOrDefault((family, inGrid, Unseen)), figures.GetValueOrDefault((family, inGrid, Chosen)))
                : Tallied(walker, [.. setups.Where(one => one.Family == family)], [live], cancellation)[live.Words] is var walkedLive ? (walkedLive.Unseen, walkedLive.Since) : default;

            tradedSince[family] = liveSince;
            picked[at] = (family, combination, chosen, liveUnseen, count);
            refinements.Add($"The {family} trades {live.Words} from its live rule's registration, which its figures here are read against.");
        }

        // From the operator's order of 2026-11-14, item 4: each family's plan as it trades today walked again taking profit at
        // each multiple of its risk stated before the run, the multiple chosen on the years before 2019 and judged from 2019,
        // each beside today's plan per $1 risked against the benchmark; where every multiple does worse than today's plan from
        // 2019, by how much. The take-profit stays whichever does best; the test chooses its multiple alone.
        // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
        var takingProfit = new Dictionary<string, PlanCombination>(StringComparer.Ordinal);

        foreach (var (family, recommended, _, _, _) in picked)
        {
            // On the operator's ruling of 2026-11-14 the shapes are walked on the plan the family trades after the restart: the
            // recommended plan where it beats today's from 2019, today's otherwise; and beside the full take-profit at each
            // multiple the take-profit on half, the stop on the other half then moved up to the buy, the shape and the multiple
            // chosen together on the years before 2019.
            var live = livePlans.GetValueOrDefault(family) ?? PlanPoints.Combinations[traded];
            var liveSince = SinceOf(family, live)?.EdgePerPick ?? tradedSince.GetValueOrDefault(family)?.EdgePerPick;
            var chosenToday = recommended is { TakeProfit: null } && SinceOf(family, recommended)?.EdgePerPick is { } better && (liveSince is null || better > liveSince) ? recommended : live;

            foreach (var (label, today) in TakeProfitBases(chosenToday, live, recommended, everyTakeProfit))
            {
                var named = label.Length == 0 ? family : FormattableString.Invariant($"{family} ({label})");

                // On the operator's answer of 2026-11-14 on the tables three full take-profits beside the half: today's, the
                // multiple of the risk alone, and the first price the stock turned down at that far above the buy or more.
                PlanCombination[] grid =
                [
                    today,
                    .. TakeProfit.Multiples.Select(today.Taking),
                    .. TakeProfit.Multiples.Select(today.TakingAtRisk),
                    .. TakeProfit.Multiples.Select(today.TakingBeyond),
                    .. TakeProfit.Multiples.Select(today.Halving),
                ];
                var walkedGrid = Tallied(walker, [.. setups.Where(one => one.Family == family)], grid, cancellation);
                var (todayUnseen, todaySince) = walkedGrid[today.Words];
                // On the operator's ruling of 2026-11-15 on the shapes today's full take-profit, the nearest price above the buy the
                // stock turned down at, is walked as a reference and never chosen.
                var choosable = grid.Skip(1).Where(Choosable).ToArray();
                var chosenTaking = choosable
                    .Where(one => walkedGrid[one.Words].Unseen?.EdgePerPick is not null)
                    .OrderByDescending(one => walkedGrid[one.Words].Unseen!.EdgePerPick)
                    .ThenBy(one => one.Half)
                    .ThenBy(one => one.Placing)
                    .ThenBy(one => one.TakeProfit)
                    .FirstOrDefault() ?? today.TakingAtRisk(TakeProfit.MiddleMultiple);

                string Best(Func<PlanCombination, bool> shape) =>
                    grid.Skip(1).Where(one => shape(one) && walkedGrid[one.Words].Unseen?.EdgePerPick is not null).OrderByDescending(one => walkedGrid[one.Words].Unseen!.EdgePerPick).FirstOrDefault() is { } best
                        ? FormattableString.Invariant($"{best.TakeProfit:0.##}: {Shown(walkedGrid[best.Words].Unseen?.EdgePerPick)} before, {Shown(walkedGrid[best.Words].Since?.EdgePerPick)} from {LongLedger.StandingFrom.Year} over {walkedGrid[best.Words].Since?.Fills ?? 0}")
                        : "none";

                output.WriteLine(FormattableString.Invariant($"{Verb}: take-profit table: {named} | {today.Words} | today {Shown(todayUnseen?.EdgePerPick)} before, {Shown(todaySince?.EdgePerPick)} from {LongLedger.StandingFrom.Year} over {todaySince?.Fills ?? 0} | full {Best(one => !one.Half && one.Placing == TakeProfitPlacing.Turned)} | full at the risk {Best(one => !one.Half && one.Placing == TakeProfitPlacing.Risk)} | full beyond {Best(one => !one.Half && one.Placing == TakeProfitPlacing.Beyond)} | half {Best(one => one.Half)} | chosen {ShapeOf(chosenTaking)} at {chosenTaking.TakeProfit:0.##}, {Shown(walkedGrid[chosenTaking.Words].Since?.EdgePerPick)} from {LongLedger.StandingFrom.Year}"));
                output.WriteLine($"{Verb}: take-profit chosen: {named}: {chosenTaking.Words}");

                if (label.Length > 0)
                {
                    continue;
                }

                takingProfit[family] = chosenTaking;

                var worse = choosable.All(one => walkedGrid[one.Words].Since?.EdgePerPick is { } edge && todaySince?.EdgePerPick is { } held && edge < held);
                var shortBy = choosable.Select(one => walkedGrid[one.Words].Since?.EdgePerPick).OfType<double>().DefaultIfEmpty().Max() - (todaySince?.EdgePerPick ?? 0);

                refinements.Add(
                    FormattableString.Invariant($"The {family}'s take-profit, item 4: today's plan, {today.Words}, {Shown(todayUnseen?.EdgePerPick)} a pick per $1 risked against the benchmark over {todayUnseen?.Fills ?? 0} fill(s) before {LongLedger.StandingFrom.Year} and {Shown(todaySince?.EdgePerPick)} over {todaySince?.Fills ?? 0} from {LongLedger.StandingFrom.Year}; ")
                    + string.Join("; ", grid.Skip(1).Select(one => FormattableString.Invariant($"{ShapeOf(one)} at {one.TakeProfit:0.##} times the risk {Shown(walkedGrid[one.Words].Unseen?.EdgePerPick)} before {LongLedger.StandingFrom.Year} and {Shown(walkedGrid[one.Words].Since?.EdgePerPick)} from it")))
                    + FormattableString.Invariant($". Chosen on the years before {LongLedger.StandingFrom.Year}: {ShapeOf(chosenTaking)} at {chosenTaking.TakeProfit:0.##} times the risk, judged from {LongLedger.StandingFrom.Year} at {Shown(walkedGrid[chosenTaking.Words].Since?.EdgePerPick)} against today's {Shown(todaySince?.EdgePerPick)}.")
                    + (worse ? FormattableString.Invariant($" Every multiple does worse than today's plan from {LongLedger.StandingFrom.Year}, the closest short of it by {Math.Abs(shortBy):0.000} a pick per $1 risked; for the operator's ruling, the take-profit standing either way.") : string.Empty));
            }
        }

        // From the 23.10 correction of 2026-11-13 the live plan's fills from 2019 its sale placed no price above, their mean move
        // from the fill to the sale and the share that sold above the fill, which a card whose plan names no price above its buy
        // draws as the rule's record: every fill of a plan selling on its time limit alone.
        // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
        var liveMoves = new Dictionary<string, PlanMoves?>(StringComparer.Ordinal);

        foreach (var (family, _, _, _, _) in picked)
        {
            liveMoves[family] = livePlans.GetValueOrDefault(family) is { } live
                ? MovesOf(walker, [.. setups.Where(one => one.Family == family && one.Session.Year >= LongLedger.StandingFrom.Year)], live, cancellation)
                : null;

            if (liveMoves[family] is { } moved)
            {
                refinements.Add(FormattableString.Invariant($"The {family}'s live plan from {LongLedger.StandingFrom.Year}: {moved.Fills} fill(s) its sale placed no price above moved {moved.Move * 100:+0.0;-0.0;0.0}% on average from the fill to the sale, before costs, {moved.Up * 100:0}% of them up."));
            }
        }

        var lines = new List<string>
        {
            FormattableString.Invariant($"{setups.Count} flagged setup(s) of the pullback, the breakout, the drift and the dip on the {DecisionCards.NameOf(index)}, the long ledger's from 2005 and the standing ledger's from 2019, {unread} whose stock or session the long history does not hold left out; each walked under {PlanPoints.Combinations.Count} combination(s) of an entry, a stop and a sale."),
            "A level's buy fills on the first session after the pick within its window that trades into it, at its open where it opens at or under the level and at the level otherwise; the next open fills on the session after the pick. A pick its entry does not fill, whose levels plan draws no such zone, or whose fill stands at or under its stop, is offered and not taken, and counts as nothing in a figure per pick offered.",
            "A sale is signalled by a close and sold at the next session's open, as the ledger's fill step sells: a close under the stop, at or over the target or the first band above, at or over each staged level for its equal share, under the trail, or the time limit's last close. A result is in the risk the rule's own plan set at the pick's close, so every combination holds the next-open buy's number of shares, less the published round trip for its company's size at its prices. Its edge is that less its benchmark: the rule's own plan entered on every member of the index that session in the member's own typical moves, each bought at its own next open and walked under the combination's stop and sale, a zone's stop, the first band above and the staged sales read off the member's own levels plan, a member they cannot be placed on not entered. Beside it, as a second line, the result less its index's own fund held over the pick's own sessions in the same risk. The dip's own sale, which names neither a target nor a trail, sells at the next open after a close whose 2-session RSI stands above 65, or at its time limit, the pick and its benchmark's members alike.",
            FormattableString.Invariant($"The settings were chosen on {LongLedger.StandingFrom.Year} onward, so the years before it are the years no setting was chosen on, and the recommendation reads them alone: the highest edge per pick offered among the combinations resting on {PlanPoints.FewestFills} fills or more there. It is a proposal, and nothing here changes a pick, a plan, a rule or a version."),
        };

        lines.AddRange(refinements);

        foreach (var (family, combination, chosen, plan, count) in picked)
        {
            var since = SinceOf(family, combination);
            var tradedLater = tradedSince.GetValueOrDefault(family);

            lines.Add(combination is null
                ? FormattableString.Invariant($"The {family}: {count} setup(s); no combination rests on {PlanPoints.FewestFills} fills over the years no setting was chosen on.")
                : FormattableString.Invariant($"The {family}: {count} setup(s); recommended {combination.Words}, edge per pick offered {Shown(chosen!.EdgePerPick)} over {chosen.Fills} fill(s) of {chosen.Picks} pick(s), against the traded plan's {Shown(plan?.EdgePerPick)} over {plan?.Fills ?? 0} fill(s); from {LongLedger.StandingFrom.Year}, which it was not chosen on, {Shown(since?.EdgePerPick)} over {since?.Fills ?? 0} fill(s) against the traded plan's {Shown(tradedLater?.EdgePerPick)} over {tradedLater?.Fills ?? 0}. Against the fund held over the same sessions, {Shown(chosen.FundEdgePerPick)} against {Shown(plan?.FundEdgePerPick)}, and from {LongLedger.StandingFrom.Year} {Shown(since?.FundEdgePerPick)} against {Shown(tradedLater?.FundEdgePerPick)}."));
        }

        var example = index == Market ? await ExampleAsync(walker, cancellation) : [];

        if (index == Market)
        {
            lines.Add(example.Count == 0
                ? FormattableString.Invariant($"{ExampleTicker} of {Text(ExampleSession)} is no setup of the four families the store holds on the {DecisionCards.NameOf(index)}.")
                : FormattableString.Invariant($"{ExampleTicker} of {Text(ExampleSession)} worked through every combination: each entry's level, its fill or why none, its stop and its sale, and its result where its path has ended."));
        }

        foreach (var line in lines)
        {
            output.WriteLine($"{Verb}: {line}");
        }

        foreach (var one in example)
        {
            output.WriteLine(FormattableString.Invariant($"{Verb}: {ExampleTicker} {one.Combination.Words}: buy {(one.Level is { } level ? level.ToString("0.00", CultureInfo.InvariantCulture) : "at the next open")}, stop {(one.Stop is { } stop ? stop.ToString("0.00", CultureInfo.InvariantCulture) : "none")}, sell {one.Sale}; {one.Words}"));
        }

        if (print)
        {
            output.WriteLine($"{Verb}: printed alone, nothing written");

            return 0;
        }

        static IReadOnlyList<string> Row(string family, PlanCombination combination, string group, PlanFigures one) =>
        [
            family, combination.Words, group, CheckReports.Cell(one.Picks), CheckReports.Cell(one.Fills), CheckReports.Cell(one.FillRate), CheckReports.Cell(one.HitRate), CheckReports.Cell(one.BreakEven),
            CheckReports.Cell(one.ResultPerPick, signed: true), CheckReports.Cell(one.EdgePerPick, signed: true), CheckReports.Cell(one.EdgePerFill, signed: true), CheckReports.Cell(one.FundEdgePerPick, signed: true), CheckReports.Cell(one.DaysHeld), CheckReports.Cell(one.WorstDrawdown),
        ];

        string[] columns = ["Family", "Combination", "Years", "Picks", "Fills", "Fill rate", "Hit rate", "Break-even rate", "Result per pick", "Edge per pick", "Edge per fill", "Against the fund per pick", "Days held", "Worst drawdown"];
        var groups = new[] { Unseen, Chosen, All }.Concat(LongLedger.Eras.Select(era => era.Era)).Concat([PlanPoints.Above, PlanPoints.Below]).ToArray();

        var (report, figuresFile) = CheckReports.Write(
            dataRoot,
            only is null ? FormattableString.Invariant($"plan-points-{index}") : FormattableString.Invariant($"plan-points-{index}-{only}"),
            $"The traded plan's buy and sell points on the {DecisionCards.NameOf(index)}",
            lines,
            [
                new CheckReports.Table(
                    "Each family's combinations over the years no setting was chosen on, the highest edge per pick first",
                    columns,
                    [.. PlanPoints.Families.SelectMany(family => PlanPoints.Combinations
                        .Select((combination, at) => (combination, figures: figures.GetValueOrDefault((family, at, Unseen))))
                        .Where(one => one.figures is not null)
                        .OrderByDescending(one => one.figures!.EdgePerPick ?? double.MinValue)
                        .Select(one => Row(family, one.combination, Unseen, one.figures!)))]),
                new CheckReports.Table(
                    "The recommended combination and the traded plan by years, era and market regime",
                    columns,
                    [.. picked.SelectMany(one => new[] { one.Combination, PlanPoints.Combinations[traded] }.OfType<PlanCombination>().Distinct().SelectMany(combination =>
                        groups.Select(group => (group, figures: figures.GetValueOrDefault((one.Family, PlanPoints.Combinations.ToList().IndexOf(combination), group))))
                            .Where(read => read.figures is not null)
                            .Select(read => Row(one.Family, combination, read.group, read.figures!))))]),
                new CheckReports.Table(
                    FormattableString.Invariant($"{ExampleTicker} of {Text(ExampleSession)} under every combination"),
                    ["Combination", "Level", "Fill", "Stop", "Sale", "What came of it"],
                    [.. example.Select(one => (IReadOnlyList<string>)[one.Combination.Words, CheckReports.Cell(one.Level), CheckReports.Cell(one.Fill), CheckReports.Cell(one.Stop), one.Sale, one.Words])]),
            ],
            new
            {
                index,
                through = Text(through),
                setups = setups.Count,
                unread,
                combinations = PlanPoints.Combinations.Select(one => one.Words),
                figures = figures.Select(pair => new { pair.Key.Family, combination = PlanPoints.Combinations[pair.Key.Combination].Words, group = pair.Key.Group, figures = pair.Value }),
                recommended = picked.Select(one => new { one.Family, combination = one.Combination?.Words, one.Figures, traded = one.Traded, one.Setups }),
                example = example.Select(one => new { combination = one.Combination.Words, one.Level, one.Fill, one.Stop, one.Sale, one.Words }),
            },
            clock.UtcNow);

        var runId = FormattableString.Invariant($"{Verb}-{index}-{started:yyyyMMddTHHmmssZ}");

        using (await DrainLock.AcquireAsync(dataRoot, () => Task.Delay(SetupLedger.Poll, cancellation), cancellation))
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = connection.BeginTransaction();

            static object Or(object? value) => value ?? DBNull.Value;

            foreach (var (family, combination, chosen, plan, count) in picked)
            {
                await ExecuteAsync(connection, transaction, InsertPlanPoint,
                [
                    ("$run_id", runId),
                    ("$index_code", index),
                    ("$family", family),
                    ("$through", Text(through)),
                    ("$setups", count),
                    ("$combination", Or(combination?.Words)),
                    ("$picks", Or(chosen?.Picks)),
                    ("$fills", Or(chosen?.Fills)),
                    ("$fill_rate", Or(chosen?.FillRate)),
                    ("$hit_rate", Or(chosen?.HitRate)),
                    ("$break_even", Or(chosen?.BreakEven)),
                    ("$result_per_pick", Or(chosen?.ResultPerPick)),
                    ("$edge_per_pick", Or(chosen?.EdgePerPick)),
                    ("$edge_per_fill", Or(chosen?.EdgePerFill)),
                    ("$days_held", Or(chosen?.DaysHeld)),
                    ("$worst_drawdown", Or(chosen?.WorstDrawdown)),
                    ("$traded_fills", Or(plan?.Fills)),
                    ("$traded_edge_per_pick", Or(plan?.EdgePerPick)),
                    ("$later_fills", Or(SinceOf(family, combination)?.Fills)),
                    ("$later_edge_per_pick", Or(SinceOf(family, combination)?.EdgePerPick)),
                    ("$traded_later_edge_per_pick", Or(tradedSince.GetValueOrDefault(family)?.EdgePerPick)),
                    ("$fund_edge_per_pick", Or(chosen?.FundEdgePerPick)),
                    ("$traded_fund_edge_per_pick", Or(plan?.FundEdgePerPick)),
                    ("$later_fund_edge_per_pick", Or(SinceOf(family, combination)?.FundEdgePerPick)),
                    ("$traded_later_fund_edge_per_pick", Or(tradedSince.GetValueOrDefault(family)?.FundEdgePerPick)),
                    ("$traded_later_picks", Or(tradedSince.GetValueOrDefault(family)?.Picks)),
                    ("$live_later_move", Or(liveMoves.GetValueOrDefault(family)?.Move)),
                    ("$live_later_up", Or(liveMoves.GetValueOrDefault(family)?.Up)),
                    ("$live_later_fills", Or(liveMoves.GetValueOrDefault(family)?.Fills)),
                ], cancellation);
            }

            await ExecuteAsync(connection, transaction, AppendRun,
            [
                ("$run_id", runId),
                ("$stage", Verb),
                ("$started_at", Instant(started)),
                ("$ended_at", Instant(clock.UtcNow)),
                ("$rows_written", picked.Count),
                ("$detail", FormattableString.Invariant($"{setups.Count} setup(s) on the {DecisionCards.NameOf(index)} walked under {PlanPoints.Combinations.Count} combination(s); {picked.Count(one => one.Combination is not null)} of {picked.Count} famil(ies) with a combination recommended")),
            ], cancellation);

            await transaction.CommitAsync(cancellation);
        }

        output.WriteLine($"{Verb}: written to {report} with its figures at {figuresFile}, and each family's recommendation to the store; registered nothing");

        return 0;
    }

    // On the operator's order of 2026-11-10, item 4, read-only: the drift as traded, on the S&P 500 beside its entry on the first
    // pullback, and on the S&P 500 and 400 with the sales check, the reported quarter's revenue over the same quarter a year
    // before, each as first filed in the SEC's facts by the setup's session, a setup whose quarters the facts do not read
    // failing it; each alone and the two together, a mean edge a pick offered per $1 risked against the ruled benchmark over
    // 2005 to 2018 and from 2019. Prints and writes nothing.
    // see: The S&P 500 drift's first-pullback entry and the drift's sales check are measured read-only over the long history
    async Task<int> DriftChecksAsync(string index, IReadOnlyList<FlaggedSetup> setups, Walker walker, CancellationToken cancellation)
    {
        var drift = setups.Where(one => one.Family == Core.Families.DriftRule.Name).ToArray();
        var quarters = await QuarterRevenuesAsync([.. drift.Select(one => one.Ticker).Distinct(StringComparer.Ordinal)], cancellation);
        var read = drift.Select(one => (Setup: one, Grew: PlanPoints.SalesGrew(quarters.GetValueOrDefault(one.Ticker), one.Session))).ToArray();
        var traded = PlanPoints.Combinations.First(PlanPrices.Traded);
        var pullback = traded with { Entry = PlanPoints.FirstPullback, Window = PlanPoints.FirstPullbackSessions };
        FlaggedSetup[] passing = [.. read.Where(one => one.Grew == true).Select(one => one.Setup)];
        var large = index == Market;

        output.WriteLine(FormattableString.Invariant($"{Verb}: the drift's checks on the {DecisionCards.NameOf(index)}: {drift.Length} flagged setup(s); the sales check passes {passing.Length}, fails {read.Count(one => one.Grew == false)} and reads no quarter for {read.Count(one => one.Grew is null)}, which fail it"));

        var rows = new List<(string Name, IReadOnlyList<FlaggedSetup> Setups, PlanCombination Plan)> { ("the drift as traded", drift, traded) };

        if (large)
        {
            rows.Add(("the first pullback alone", drift, pullback));
        }

        rows.Add(("the sales check alone", passing, traded));

        if (large)
        {
            rows.Add(("the two together", passing, pullback));
        }

        foreach (var (name, chosen, plan) in rows)
        {
            var (before, since) = Tallied(walker, chosen, [plan], cancellation)[plan.Words];

            output.WriteLine(FormattableString.Invariant($"{Verb}: {name}, {plan.Words}: 2005 to 2018 {Shown(before.EdgePerPick)} per $1 risked over {before.Fills} fill(s) of {before.Picks} pick(s); from {LongLedger.StandingFrom.Year} {Shown(since.EdgePerPick)} over {since.Fills} fill(s) of {since.Picks} pick(s)"));
        }

        output.WriteLine($"{Verb}: printed alone, nothing written");

        return 0;
    }

    // On the operator's order of 2026-11-14, item 2, read-only: the S&P 500 drift's signals under the plan its live rule trades
    // since 10 Nov and under the next-open plan it traded before, over 2019 to 2026 and over 2020 to 2026: how many signals
    // there were and how many filled, the mean fall from the signal's close to the fill, and the mean result of the fills per
    // $1 risked and their mean edge over the ruled benchmark, beside the same signals bought at the next open; on their review
    // of PR 699 the breakout's beside it. Prints and writes nothing, and changes neither the plan nor the setup's words.
    async Task<int> DriftReportAsync(string index, IReadOnlyList<FlaggedSetup> setups, Walker walker, CancellationToken cancellation)
    {
        var plans = LivePlans(await RegisterAsync(cancellation), clock.UtcNow, index);

        foreach (var family in new[] { Core.Families.DriftRule.Name, Core.Families.BreakoutRule.Name })
        {
            ReportFamily(index, family, setups, walker, plans.GetValueOrDefault(family));
        }

        output.WriteLine($"{Verb}: printed alone, nothing written");

        return 0;
    }

    void ReportFamily(string index, string family, IReadOnlyList<FlaggedSetup> setups, Walker walker, PlanCombination? live)
    {
        var drift = setups.Where(one => one.Family == family).ToArray();
        var next = PlanPoints.Combinations.First(PlanPrices.Traded);

        if (live is null)
        {
            output.WriteLine($"{Verb}: the {family}'s live rule on the {DecisionCards.NameOf(index)} states no plan, so there is no waiting plan to report on");

            return;
        }

        foreach (var from in new[] { 2019, 2020 })
        {
            var since = drift.Where(one => one.Session.Year >= from).ToArray();
            var worked = since.Select(one => (Setup: one, Walked: walker.WorkedUnder(one, [live, next]))).Where(one => one.Walked.Count == 2).ToArray();

            string Line(string name, int at)
            {
                var fills = worked.Where(one => one.Walked[at].Pick is { Filled: true }).ToArray();
                var falls = fills.Where(one => one.Walked[at].Fill is { } fill && one.Setup.Entry > 0).Select(one => (one.Walked[at].Fill!.Value / one.Setup.Entry) - 1.0).ToArray();
                var results = fills.Select(one => one.Walked[at].Pick!.Result).OfType<double>().ToArray();
                var edges = fills.Select(one => one.Walked[at].Pick!.Edge).OfType<double>().ToArray();

                return FormattableString.Invariant($"{name}: {worked.Length} signal(s), {fills.Length} filled, the fill {(falls.Length == 0 ? "not read" : $"{Core.SignedFigure.Of(falls.Average() * 100, "0.0")}% from the signal's close on average")}; per $1 risked {(results.Length == 0 ? "none ended" : $"{Core.SignedFigure.Of(results.Average(), "0.000")} result")} and {(edges.Length == 0 ? "no benchmark read" : $"{Core.SignedFigure.Of(edges.Average(), "0.000")} against the benchmark")} over {results.Length} ended fill(s)");
            }

            output.WriteLine(FormattableString.Invariant($"{Verb}: the {DecisionCards.NameOf(index)} {family} from {from} through {Text(drift.Select(one => one.Session).DefaultIfEmpty().Max())}: {Line($"the waiting plan, {live.Words}", 0)}; {Line($"the next open, {next.Words}", 1)}"));
        }
    }

    // Each stock's quarters of revenue as first filed in the SEC's facts the store holds, the long facts, the standing facts
    // and the pulled revenue, found through the filer the long filings, the companies and the pulled companies name for it.
    Task<IReadOnlyDictionary<string, IReadOnlyList<Core.Families.QuarterRevenue>>> QuarterRevenuesAsync(IReadOnlyList<string> tickers, CancellationToken cancellation) =>
        QuarterRevenuesAsync(databaseFile, tickers, cancellation);

    // From 23.10's second part the same for the per-rule test, which walks the drift's sales check beside its live rule.
    public static async Task<IReadOnlyDictionary<string, IReadOnlyList<Core.Families.QuarterRevenue>>> QuarterRevenuesAsync(string databaseFile, IReadOnlyList<string> tickers, CancellationToken cancellation)
    {
        var wanted = tickers.ToHashSet(StringComparer.Ordinal);
        var filers = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        foreach (var sql in new[] { TickerFilersLong, TickerFilersCompany, TickerFilersPulled })
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (wanted.Contains(reader.GetString(0)))
                {
                    (filers.TryGetValue(reader.GetString(0), out var held) ? held : filers[reader.GetString(0)] = []).Add(reader.GetString(1));
                }
            }
        }

        var needed = filers.Values.SelectMany(one => one).ToHashSet(StringComparer.Ordinal);
        var facts = new Dictionary<string, List<Core.Families.FiledRevenue>>(StringComparer.Ordinal);
        var concepts = Core.Families.FirstFiledRevenue.Concepts.ToHashSet(StringComparer.Ordinal);

        foreach (var sql in new[] { LongFactsRevenue, FiledFactsRevenue, PulledRevenue })
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (needed.Contains(reader.GetString(0)) && concepts.Contains(reader.GetString(1)))
                {
                    (facts.TryGetValue(reader.GetString(0), out var held) ? held : facts[reader.GetString(0)] = []).Add(new Core.Families.FiledRevenue(
                        reader.GetString(1), Day(reader.GetString(2)), Day(reader.GetString(3)), Money.FromStorage(reader.GetString(4)), Day(reader.GetString(5)), reader.GetString(6), reader.GetString(7)));
                }
            }
        }

        return filers.ToDictionary(
            pair => pair.Key,
            pair => Core.Families.FirstFiledRevenue.Quarters(pair.Value.SelectMany(cik => facts.GetValueOrDefault(cik) ?? [])),
            StringComparer.Ordinal);
    }

    // Combinations outside the grid walked over a family's setups, each one's figures before 2019 and from it.
    const string ReadRegister = "SELECT id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence FROM candidate_register ORDER BY id;";

    // The register as it stands, every row in the order it was written.
    async Task<IReadOnlyList<Core.Candidates.RegisterRow>> RegisterAsync(CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return await RegisterRowsAsync(connection, null, cancellation);
    }

    // The register over a connection a step already holds, as the test reads it.
    public static async Task<IReadOnlyList<Core.Candidates.RegisterRow>> RegisterRowsAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken cancellation)
    {
        var rows = new List<Core.Candidates.RegisterRow>();

        await using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = ReadRegister;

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
                DateTimeOffset.ParseExact(reader.GetString(9), "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                reader.IsDBNull(10) ? null : reader.GetString(10)));
        }

        return rows;
    }

    // From 23.10 the plan each price family's live rule on an index states, by family, none where its live rule states none
    // and no entry where no live rule of the family stands on the index.
    // see: At phase 23's restart each price family's live rule takes the plan its long test recommends where it beats today's plan from 2019 above the ruled benchmark, today's plan kept beside it as a variant
    public static IReadOnlyDictionary<string, PlanCombination?> LivePlans(IReadOnlyList<Core.Candidates.RegisterRow> rows, DateTimeOffset at, string index)
    {
        var plans = new Dictionary<string, PlanCombination?>(StringComparer.Ordinal);

        foreach (var row in Core.Candidates.CandidateFamily.Standing(rows, at).Where(row => Core.Candidates.FamilyRecords.IsLive(row.Candidate)))
        {
            var evaluator = Core.Candidates.CandidateEvaluators.Find(row.Evaluator);

            // The dip's rule is kept by its own step on each index, its family named for its index, so it is read by its index and
            // the family the test walks before the S&P 500's family rules are; and it reads its hooks beside its own dials. From
            // 23.10's second part the S&P 500's pullback is the live swing filter, which reads the hooks as well.
            var family = evaluator switch
            {
                Core.Candidates.DipCandidate dip => dip.Index == index ? PlanPoints.DipName : null,
                Core.Candidates.IndexRuleCandidate rule => rule.Index == index ? rule.SetupFamily : null,
                Core.Candidates.FamilyRuleEvaluator rule => index == Market ? rule.Family : null,
                Core.Candidates.SwingFilterRule => index == Market ? Core.Families.SetupFamilies.Pullback : null,
                _ => null,
            };

            if (family is not null && PlanPoints.Families.Contains(family))
            {
                var parameters = Core.Candidates.CandidateEvaluator.Read(row.Parameters);

                plans[family] = (evaluator is Core.Candidates.DipCandidate ? Core.Candidates.DipCandidate.HooksOf(parameters) : RuleHooks.Of(parameters)).Plan;
            }
        }

        return plans;
    }

    static Dictionary<string, (PlanFigures Unseen, PlanFigures Since)> Tallied(Walker walker, IReadOnlyList<FlaggedSetup> setups, IReadOnlyList<PlanCombination> combinations, CancellationToken cancellation)
    {
        var walked = new PlanPick?[setups.Count][];

        Parallel.For(0, setups.Count, new ParallelOptions { CancellationToken = cancellation }, at => walked[at] = walker.PicksUnder(setups[at], combinations));

        var tallied = new Dictionary<string, (PlanFigures Unseen, PlanFigures Since)>(StringComparer.Ordinal);

        for (var at = 0; at < combinations.Count; at++)
        {
            var (unseen, since) = (new PlanTally(false), new PlanTally(false));

            foreach (var picks in walked)
            {
                if (picks.Length > at && picks[at] is { } pick)
                {
                    (pick.Year < LongLedger.StandingFrom.Year ? unseen : since).Add(pick);
                }
            }

            tallied[combinations[at].Words] = (unseen.Figures(), since.Figures());
        }

        return tallied;
    }

    // A plan's fills over setups, each walked as the plan point test walks it, those its sale placed no price above: their mean
    // move from the fill to the sale and the share that sold above the fill; none where no such fill ended with a result.
    // From the second 23.10 correction of 2026-11-13 a fill whose sale placed a price above it counts in none of it, so a card
    // whose plan names no price above its buy draws the record of picks like it.
    // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
    public static PlanMoves? MovesOf(Walker walker, IReadOnlyList<FlaggedSetup> setups, PlanCombination combination, CancellationToken cancellation)
    {
        var worked = new Worked?[setups.Count];

        Parallel.For(0, setups.Count, new ParallelOptions { CancellationToken = cancellation }, at =>
            worked[at] = walker.WorkedUnder(setups[at], [combination]) is [var one] ? one : null);

        return MovesOver(worked.OfType<Worked>());
    }

    // The moves of the fills that ended with a result and whose sale placed no price above them.
    public static PlanMoves? MovesOver(IEnumerable<Worked> worked) =>
        Moves([.. worked.Where(one => one is { Pick: { Filled: true, Result: not null }, Move: not null, NoPriceAbove: true }).Select(one => one.Move!.Value)]);

    // Whether a sale placed no price above a fill, so the fill was held to its stop or its time limit: the time limit alone, the
    // staged sales with no level above the fill, and the first band above with no band above it.
    public static bool NoPriceAboveOf(string sale, PlanSale placed, double fill) => sale switch
    {
        PlanPoints.TimeLimit => true,
        PlanPoints.StagedSales => !placed.Staged.Any(level => level > fill),
        PlanPoints.FirstBand => placed.Target is null,
        _ => false,
    };

    // The mean of moves and the share above nought, none over no move.
    public static PlanMoves? Moves(IReadOnlyList<double> moves) =>
        moves.Count == 0 ? null : new PlanMoves(moves.Average(), 1.0 * moves.Count(move => move > 0) / moves.Count, moves.Count);

    // The median of a list, none where it holds nothing.
    static double? Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        var ordered = values.Order().ToArray();
        var middle = ordered.Length / 2;

        return ordered.Length % 2 == 1 ? ordered[middle] : (ordered[middle - 1] + ordered[middle]) / 2;
    }

    async Task<IReadOnlyList<Worked>> ExampleAsync(Walker walker, CancellationToken cancellation)
    {
        var rows = await SetupsAsync(ExampleSetups, [("$index", Market), ("$ticker", ExampleTicker), ("$session", Text(ExampleSession))], cancellation);

        return rows.Count == 0 ? [] : walker.Worked(rows[0]);
    }

    async Task<List<FlaggedSetup>> SetupsAsync(string sql, IReadOnlyList<(string Name, string Value)> parameters, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var rows = new List<FlaggedSetup>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            double? Price(int column) => reader.IsDBNull(column) ? null : Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));

            rows.Add(new FlaggedSetup(
                reader.GetString(0),
                reader.GetString(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Price(3) ?? 0,
                Price(4) ?? 0,
                Price(5),
                Price(6),
                reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetDouble(8)));
        }

        return rows;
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

    // The walker over an index's long history and its own year, as this test builds it, and the newest session it reads,
    // for another reader walking plans over the same setups.
    public static async Task<(Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar)> WalkerAsync(string databaseFile, string index, Action<string> progress, CancellationToken cancellation)
    {
        var history = new SweepHistory(databaseFile);
        var through = await history.NewestSessionAsync(cancellation);
        var longHistory = new LongHistoryReader(databaseFile);
        var inputs = await longHistory.ReadAsync(index, through, progress, cancellation);
        var calendar = inputs.Sessions;
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var series = new SweepSeries[inputs.Names.Count];

        Parallel.For(0, inputs.Names.Count, name => series[name] = SweepColumns.Series(inputs.Names[name], sessionAt));

        var market = await longHistory.SeriesOfAsync([Market, Funds[index]], through, cancellation);
        var held = market.FirstOrDefault(one => one.Series == Funds[index])?.Closes.ToDictionary(one => one.Session, one => one.Close) ?? [];
        var names = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        for (var name = 0; name < series.Length; name++)
        {
            (names.TryGetValue(series[name].Name.Ticker, out var list) ? list : names[series[name].Name.Ticker] = []).Add(name);
        }

        return (new Walker(series, calendar, names, held, RegimeOf(market.FirstOrDefault(one => one.Series == Market))), through, calendar);
    }

    // Each session's side of the market's 200-day average, none before it holds that many closes.
    static IReadOnlyDictionary<DateOnly, string> RegimeOf(SweepMarketSeries? market)
    {
        var sides = new Dictionary<DateOnly, string>();

        if (market is null)
        {
            return sides;
        }

        var closes = market.Closes;
        var sum = 0.0;

        for (var at = 0; at < closes.Count; at++)
        {
            sum += closes[at].Close;

            if (at >= RegimeDays)
            {
                sum -= closes[at - RegimeDays].Close;
            }

            if (at >= RegimeDays - 1)
            {
                sides[closes[at].Session] = closes[at].Close >= sum / RegimeDays ? PlanPoints.Above : PlanPoints.Below;
            }
        }

        return sides;
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string stamp) => DateOnly.ParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The filers the long filings, the companies and the pulled companies name for a stock, and the revenue facts of each.
    const string TickerFilersLong = "SELECT DISTINCT ticker, cik FROM long_filing;";

    const string TickerFilersCompany = "SELECT DISTINCT ticker, cik FROM company WHERE cik IS NOT NULL;";

    const string TickerFilersPulled = "SELECT DISTINCT ticker, cik FROM pulled_company WHERE cik IS NOT NULL;";

    static readonly string RevenueConcepts = string.Join(", ", Core.Families.FirstFiledRevenue.Concepts.Select(concept => "'" + concept + "'"));

    static readonly string LongFactsRevenue = "SELECT cik, concept, period_start, period_end, dollars, filed, form, accession FROM long_fact WHERE concept IN (" + RevenueConcepts + ");";

    static readonly string FiledFactsRevenue = "SELECT cik, concept, period_start, period_end, dollars, filed, form, accession FROM filed_fact WHERE concept IN (" + RevenueConcepts + ");";

    static readonly string PulledRevenue = "SELECT cik, concept, period_start, period_end, dollars, filed, form, accession FROM pulled_revenue WHERE concept IN (" + RevenueConcepts + ");";

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    static string Shown(double? figure) => figure is { } held ? held.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture) : "none";

    // A take-profit's shape as the table names it: half, half keeping the last part, in thirds, or one of the three full placings.
    public static string ShapeOf(PlanCombination combination) => combination.Half ? (combination.KeepLast ? "half keeping the last part" : "half") : combination.Thirds ? "in thirds" : combination.Placing switch
    {
        TakeProfitPlacing.Risk => "full at the risk",
        TakeProfitPlacing.Beyond => "full beyond",
        _ => "full",
    };

    // On the operator's ruling of 2026-11-15 on the shapes whether a take-profit is one a family chooses among: at the multiple of
    // the risk alone, at the first price it turned down at that far above the buy or more, or the half; never today's full one.
    public static bool Choosable(PlanCombination combination) => combination.TakeProfit is not null && (combination.Half || combination.Placing != TakeProfitPlacing.Turned);

    // A pick's two edges after costs in the rule's risk: over its benchmark, the members walked under its combination's stop
    // and sale, none where no member's walk has ended, and over its index's own fund held from the close before its fill to
    // the close before its sale.
    // see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line
    public static (double? Edge, double? Fund) EdgesOf(double result, double fill, double rulesRisk, double? benchmark, double bought, double sold) =>
        (benchmark is { } held && double.IsFinite(held) ? result - held : null, FundLine.Edge(result, fill, rulesRisk, bought, sold));

    // Walks one setup under every combination over the long reader's series.
    public sealed class Walker(SweepSeries[] series, DateOnly[] calendar, IReadOnlyDictionary<string, List<int>> names, IReadOnlyDictionary<DateOnly, double> fund, IReadOnlyDictionary<DateOnly, string> regime)
    {
        // From the 23.8 correction every name's closes and opens once, and each session's members with their bar on it,
        // which the benchmark walks under each combination's stop and sale.
        // see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line
        readonly Lazy<(double[] Closes, double[] Opens)>[] prices = [.. series.Select(one => new Lazy<(double[], double[])>(() =>
            ([.. one.Bars.Select(bar => Statistic.FromPrice(bar.Close))], [.. one.Bars.Select(bar => Statistic.FromPrice(bar.Open))])))];

        // From the 23.8 correction every name's 2-session RSI once, which the dip's own sale reads.
        // see: The buy and sell points sell the dip at the next open after its 2-session RSI closes above 65
        readonly Lazy<double[]>[] rsis = [.. series.Select(one => new Lazy<double[]>(() => PlanPoints.RsiOf([.. one.Bars.Select(bar => Statistic.FromPrice(bar.Close))])))];

        readonly Lazy<List<(int Name, int Bar)>[]> members = new(() =>
        {
            var held = new List<(int Name, int Bar)>[calendar.Length];

            for (var at = 0; at < held.Length; at++)
            {
                held[at] = [];
            }

            for (var name = 0; name < series.Length; name++)
            {
                for (var bar = 0; bar < series[name].Bars.Length; bar++)
                {
                    var at = series[name].SessionAt[bar];

                    if (at >= 0 && at < held.Length && series[name].Name.MemberOn(calendar[at]))
                    {
                        held[at].Add((name, bar));
                    }
                }
            }

            return held;
        });

        readonly System.Collections.Concurrent.ConcurrentDictionary<(int At, double StopMoves, double? Reward, double? Trail, int Cap, int Zone, string Stop, string Sale, double? TakeProfit, bool Half, TakeProfitPlacing Placing, bool Thirds, bool KeepLast), double?> benchmarks = new();

        // From the operator's order of 2026-11-14 every name's swings once, which the take-profit reads the nearest price a stock
        // turned down at above a price from, as of a bar, with nothing gathered.
        readonly Lazy<Swing[]>[] swingsOf = [.. series.Select(one => new Lazy<Swing[]>(() => [.. one.Swings]))];

        Func<double, TurnedDown?> TurnedDownAt(int name, int bar)
        {
            var swings = swingsOf[name].Value;
            var confirmed = series[name].Confirmed[bar];
            var session = series[name].Bars[bar].Session;

            return price => TakeProfit.NearestAbove(price, swings, confirmed, session);
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<(int Name, int Bar), LevelsAsOf> memberLevels = new();

        // The benchmark of a combination on a session: every member that session under the same plan in its own typical
        // moves, bought at its own next open, its stop and its sale placed as the combination places them on the pick, a
        // zone's stop, the first band and the staged sales off the member's own levels plan.
        public double? BenchmarkOf(int at, Core.Ledger.SetupPlan plan, PlanCombination combination)
        {
            var zone = combination.Stop == PlanPoints.ZoneStop ? PlanPoints.Zones.ToList().IndexOf(combination.Entry) : -1;

            return benchmarks.GetOrAdd((at, plan.StopMoves, plan.RewardToRisk, plan.TrailMoves, combination.CapOf(plan.Cap), zone, combination.Stop, combination.Exit, combination.TakeProfit, combination.Half, combination.Placing, combination.Thirds, combination.KeepLast), key =>
                PlanPoints.BenchmarkOf(members.Value[key.At].Select(member =>
                {
                    var (closes, opens) = prices[member.Name].Value;
                    var typical = series[member.Name].Atr[member.Bar];

                    if (!(typical > 0))
                    {
                        return null;
                    }

                    var close = closes[member.Bar];
                    var risk = plan.StopMoves * typical;
                    var levels = key.Zone >= 0 || key.Stop == PlanPoints.NearerStop || key.Sale is PlanPoints.FirstBand or PlanPoints.StagedSales
                        ? memberLevels.GetOrAdd((member.Name, member.Bar), place => LevelsAt(series[place.Name], place.Bar))
                        : null;

                    double? StopAt(double fill) => key.Stop == PlanPoints.RuleStop ? close - risk
                        : key.Zone >= 0 ? (levels!.Zones.Count > key.Zone ? levels.Zones[key.Zone].Stop : null)
                        : PlanPoints.StopOf(key.Stop, fill, close - risk, key.Stop == PlanPoints.NearerStop ? PlanPoints.ZoneUnder(levels!.Zones, close)?.Stop : null, typical);

                    PlanSale? Own(double fill) => key.Sale switch
                    {
                        PlanPoints.RuleSale => plan.TrailMoves is { } moves ? new PlanSale(null, moves * typical, [])
                            : plan.RewardToRisk is { } reward ? new PlanSale(close + (reward * risk), null, [])
                            : PlanPoints.DipSale,
                        PlanPoints.FirstBand => new PlanSale(levels!.Bands.Where(edge => edge > fill).Order().Cast<double?>().FirstOrDefault(), null, []),
                        PlanPoints.StagedSales => new PlanSale(null, null, levels!.Staged),
                        _ => new PlanSale(null, null, []),
                    };

                    // From the operator's order of 2026-11-14 each member takes profit as the plan places it on the pick.
                    var turnedDown = TurnedDownAt(member.Name, member.Bar);

                    PlanSale? SaleAt(double fill) =>
                        Own(fill) is { } sale && key.TakeProfit is { } multiple && StopAt(fill) is { } placed
                            ? TakeProfit.Shaped(sale, fill, placed, turnedDown, multiple, key.Placing, key.Half, key.Thirds, key.KeepLast)
                            : Own(fill);

                    return PlanPoints.MemberResult(closes, opens, member.Bar, risk, StopAt, SaleAt, key.Cap, rsis[member.Name].Value);
                })));
        }

        // Every stock the walk reads, each with its series, which the earnings premium's event finds its days and its trading on.
        public IReadOnlyList<SweepSeries> Stocks => series;

        // The setup's stock, its bar and its arrays, none where the long history does not hold it on its session.
        (int Name, int Bar, double[] Opens, double[] Lows, double[] Closes)? Placed(FlaggedSetup setup)
        {
            var at = Array.BinarySearch(calendar, setup.Session);

            if (at < 0 || !names.TryGetValue(setup.Ticker, out var held))
            {
                return null;
            }

            foreach (var name in held)
            {
                if (IndexNightRead.BarOf(series[name], at) is >= 0 and var bar)
                {
                    var bars = series[name].Bars;

                    return (name, bar, [.. bars.Select(one => Statistic.FromPrice(one.Open))], [.. bars.Select(one => Statistic.FromPrice(one.Low))], [.. bars.Select(one => Statistic.FromPrice(one.Close))]);
                }
            }

            return null;
        }

        public PlanPick?[] Picks(FlaggedSetup setup) =>
            Placed(setup) is { } placed ? [.. Walk(setup, placed).Select(one => one.Pick)] : [];

        // A setup walked under combinations outside the grid, a recommendation's refinements.
        public PlanPick?[] PicksUnder(FlaggedSetup setup, IReadOnlyList<PlanCombination> combinations) =>
            Placed(setup) is { } placed ? [.. Walk(setup, placed, combinations).Select(one => one.Pick)] : [];

        // The same with each combination's outcome as worked, its move from the fill to the sale among it.
        public IReadOnlyList<Worked> WorkedUnder(FlaggedSetup setup, IReadOnlyList<PlanCombination> combinations) =>
            Placed(setup) is { } placed ? Walk(setup, placed, combinations) : [];

        public IReadOnlyList<Worked> Worked(FlaggedSetup setup) =>
            Placed(setup) is { } placed ? Walk(setup, placed) : [];

        // The same buying in a range of the given widths where a combination buys at the next open, every other entry as it
        // buys; each pick not bought names the side of its range it opened on.
        public IReadOnlyList<Worked> WorkedInRange(FlaggedSetup setup, IReadOnlyList<PlanCombination> combinations, RangeWidths widths) =>
            Placed(setup) is { } placed ? Walk(setup, placed, combinations, widths) : [];

        // How far under the pick's close an entry's level stands, in the stock's typical daily moves on the session; none where
        // the entry draws no level there.
        public double? DistanceOf(FlaggedSetup setup, string entry)
        {
            if (Placed(setup) is not { } placed || !(series[placed.Name].Atr[placed.Bar] is var typical && typical > 0))
            {
                return null;
            }

            var close = placed.Closes[placed.Bar];
            var zone = PlanPoints.Zones.ToList().IndexOf(entry);
            double? level = entry == PlanPoints.Average ? (series[placed.Name].Sma20[placed.Bar] is var average && average > 0 ? average : null)
                : zone >= 0 && LevelsAt(series[placed.Name], placed.Bar) is { } levels && zone < levels.Zones.Count ? levels.Zones[zone].Top
                : null;

            return level is { } held && held < close ? (close - held) / typical : null;
        }

        // How many typical daily moves under the close an order at a level waits: the
        // entry's own number where it buys a number of typical days under the close, which the breakout, the drift and the
        // pullback do, and otherwise the distance to its zone or average there.
        // see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day
        public static double? MovesUnder(string entry, Func<double?> levelled) =>
            PlanPoints.DistanceOf(entry) is { } moves ? (moves > 0 ? moves : null) : levelled();

        // From 24.47 one setup's order under an entry buying at a level as the plan walk fills it: the stock's closes, the
        // setup's bar, the level under its close, its typical daily move and the bar its order filled at within the window, none
        // where the entry draws no level under the close there, which the fill odds read the ledger's past orders by.
        // see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day
        public (double[] Closes, int Bar, double Level, double Typical, int? FillBar)? OrderOf(FlaggedSetup setup, string entry, int window)
        {
            if (Placed(setup) is not { } placed || !(series[placed.Name].Atr[placed.Bar] is var typical && typical > 0)
                || MovesUnder(entry, () => DistanceOf(setup, entry)) is not { } moves)
            {
                return null;
            }

            var level = placed.Closes[placed.Bar] - (moves * typical);

            return (placed.Closes, placed.Bar, level, typical, PlanPoints.FillOf(placed.Opens, placed.Lows, placed.Bar, level, window)?.Bar);
        }

        IReadOnlyList<Worked> Walk(FlaggedSetup setup, (int Name, int Bar, double[] Opens, double[] Lows, double[] Closes) placed, IReadOnlyList<PlanCombination>? combinations = null, RangeWidths? range = null)
        {
            var (name, bar, opens, lows, closes) = placed;
            var one = series[name];
            var factor = setup.Entry > 0 ? closes[bar] / setup.Entry : 1;
            var ruleStop = setup.Stop * factor;
            // From the 23.8 correction the dip's own sale on its 2-session RSI, which names no target and no trail.
            // see: The buy and sell points sell the dip at the next open after its 2-session RSI closes above 65
            var dip = setup.Family == Core.Families.DipRule.Name;
            var ruleSale = dip ? PlanPoints.DipSale : new PlanSale(setup.Target * factor, setup.Trail * factor, []);
            var rsi = rsis[name].Value;

            // Every combination's result in the risk the rule's own plan set at the pick's close, so each is read on the same
            // number of shares as the next-open buy, a buy far down at a tight stop not reading large for its small risk.
            var rulesRisk = closes[bar] - ruleStop;

            if (!(rulesRisk > 0))
            {
                return [];
            }
            var typical = one.Atr[bar];
            var levels = LevelsAt(one, bar);

            // The rule's own plan in the stock's typical moves on the session, which the benchmark enters on every member.
            var session = Array.BinarySearch(calendar, setup.Session);
            var plan = typical > 0
                ? new Core.Ledger.SetupPlan(rulesRisk / typical, ruleSale.Target is { } aim ? (aim - closes[bar]) / rulesRisk : null, ruleSale.Trail is { } trail ? trail / typical : null, setup.Cap)
                : null;
            var era = LongLedger.EraOf(setup.Session.Year);
            var side = regime.GetValueOrDefault(setup.Session) ?? PlanPoints.Below;
            var worked = new List<Worked>();

            foreach (var combination in combinations ?? PlanPoints.Combinations)
            {
                var zone = PlanPoints.Zones.ToList().IndexOf(combination.Entry);
                var zoneRead = zone >= 0 ? PlanPoints.ZoneRead(combination, levels.Zones, closes[bar]) : null;
                double? level = combination.Entry == PlanPoints.NextOpen ? null
                    : combination.Entry == PlanPoints.Average ? (one.Sma20[bar] > 0 ? one.Sma20[bar] : null)
                    : PlanPoints.DistanceOf(combination.Entry) is { } days ? (typical > 0 ? closes[bar] - (days * typical) : null)
                    : zoneRead?.Top;
                var pullback = combination.Entry == PlanPoints.FirstPullback;

                zoneRead ??= PlanPoints.ZoneRead(combination, levels.Zones, level ?? closes[bar]);

                Worked NotTaken(string why, double? fill = null, double? stop = null) =>
                    new(combination, level, fill, stop, combination.Exit, new PlanPick(setup.Session.Year, era, side, false, null, null, 0, null, 0, null), why);

                if (combination.Entry != PlanPoints.NextOpen && !pullback && level is null)
                {
                    worked.Add(NotTaken(zone >= 0 ? "no such zone: " + (levels.Why ?? "the levels plan draws fewer zones") : "no 20-session average"));

                    continue;
                }

                (PlanSale Sale, string Words) SaleAt(double price)
                {
                    var sale = combination.Exit switch
                    {
                        PlanPoints.RuleSale => ruleSale,
                        PlanPoints.FirstBand => new PlanSale(levels.Bands.Where(edge => edge > price).Order().Cast<double?>().FirstOrDefault(), null, []),
                        PlanPoints.StagedSales => new PlanSale(null, null, levels.Staged),
                        _ => new PlanSale(null, null, []),
                    };

                    return (sale, sale.Target is { } target ? FormattableString.Invariant($"at {target:0.00}")
                        : sale.Trail is { } trail ? FormattableString.Invariant($"trailing {trail:0.00} under the highest close")
                        : sale.Staged.Any(edge => edge > price) ? "at " + string.Join(", ", sale.Staged.Where(edge => edge > price).Order().Select(edge => edge.ToString("0.00", CultureInfo.InvariantCulture)))
                        : sale.RsiAbove is { } above ? FormattableString.Invariant($"at the next open after its {Core.Families.DipRule.RsiSessions}-session RSI closes above {above:0}, or at session {combination.CapOf(setup.Cap)}")
                        : FormattableString.Invariant($"at the close of session {combination.CapOf(setup.Cap)}"));
                }

                // A next-open buy walked in a range fills as the range fills it, and a pick it does not buy names its side; a night
                // with no typical move sets no range and buys nothing.
                // see: Every buy at the next open carries a range from its last close, its widths chosen by test on the early years for each index
                var inRange = range is not null && combination.Entry == PlanPoints.NextOpen;
                var ranged = inRange && BuyRanges.Of(closes[bar], typical, range!.Value) is { } buyRange ? BuyRanges.FillOf(opens, lows, bar, buyRange) : null;

                if (inRange && ranged is null)
                {
                    worked.Add(NotTaken("no typical move to set its range by"));

                    continue;
                }

                if (ranged?.NotBought is { } opened)
                {
                    worked.Add(NotTaken(BuyRanges.NotBoughtWords(opened)) with { NotBought = opened });

                    continue;
                }

                var found = ranged is not null ? ranged.Fill
                    : pullback ? PlanPoints.PullbackFillOf(closes, opens, bar, combination.Window)
                    : PlanPoints.FillOf(opens, lows, bar, level, combination.Window);

                if (found is not { } fill)
                {
                    if (bar + 1 >= closes.Length)
                    {
                        // The pick's own session is the newest held: the plan as it would stand on a buy at its level, or at the
                        // close for the next open, nothing walked.
                        var price = level ?? closes[bar];
                        var planned = PlanPoints.StopOf(combination.Stop, price, ruleStop, zoneRead?.Stop, typical);

                        worked.Add(new Worked(combination, level, null, planned, SaleAt(price).Words, null, "not yet traded: the history ends on the pick's session"));
                    }
                    else
                    {
                        worked.Add(NotTaken("not filled within its window"));
                    }

                    continue;
                }

                // An order its accounts would not place, its stop read from the level it waits at.
                // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
                if (level is { } ordered && PlanPoints.StopOf(combination.Stop, ordered, ruleStop, zoneRead?.Stop, typical) is { } orderedStop && RefusedTrades.TooClose(ordered, orderedStop, typical))
                {
                    worked.Add(NotTaken(TooCloseWords) with { LeftOut = true });

                    continue;
                }

                if (PlanPoints.StopOf(combination.Stop, fill.Price, ruleStop, zoneRead?.Stop, typical) is not { } stop || !(fill.Price > stop))
                {
                    worked.Add(NotTaken("its fill stands at or under its stop", fill.Price) with { LeftOut = true });

                    continue;
                }

                if (RefusedTrades.TooClose(fill.Price, stop, typical))
                {
                    worked.Add(NotTaken(TooCloseWords, fill.Price) with { LeftOut = true });

                    continue;
                }

                var (sale, saleWords) = SaleAt(fill.Price);

                // From the operator's order of 2026-11-14 a plan taking profit sells at its take-profit price beside its own sale,
                // read at the fill from the prices the stock turned down at before its session.
                if (combination.TakeProfit is { } multiple)
                {
                    sale = TakeProfit.Shaped(sale, fill.Price, stop, TurnedDownAt(name, bar), multiple, combination.Placing, combination.Half, combination.Thirds, combination.KeepLast);
                    saleWords = combination.Half ? saleWords + FormattableString.Invariant($", taking profit on half at {sale.HalfAt:0.00}")
                        : sale.Parts.Count > 0 ? saleWords + ", taking profit in parts at " + string.Join(", ", sale.Parts.Select(part => part.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))
                        : sale.Target is { } taking ? saleWords + FormattableString.Invariant($", taking profit at {taking:0.00}")
                        : saleWords;
                }

                if (PlanPoints.Walk(closes, opens, fill.Bar, fill.Price, stop, sale, combination.CapOf(setup.Cap), rsi) is not { } outcome)
                {
                    worked.Add(new Worked(combination, level, fill.Price, stop, saleWords, null, "open: the history ends before its sale"));

                    continue;
                }

                var trip = Statistic.FromPrice(TradeCost.RoundTrip(
                    setup.CompanyValue is { } value && double.IsFinite(value) ? Statistic.ToPrice(value) : null,
                    Statistic.ToPrice(fill.Price),
                    Statistic.ToPrice(outcome.Sold)));
                var result = (outcome.Sold - fill.Price - trip) / rulesRisk;
                var ended = Math.Min(fill.Bar + outcome.Sessions, one.Bars.Length - 1);
                var bought = fund.GetValueOrDefault(one.Bars[Math.Max(0, fill.Bar - 1)].Session);
                var sold = fund.GetValueOrDefault(one.Bars[Math.Max(0, ended - 1)].Session);

                var benchmark = plan is null || session < 0 ? null : BenchmarkOf(session, plan, combination);
                var (edge, fundEdge) = EdgesOf(result, fill.Price, rulesRisk, benchmark, bought, sold);

                // From the 23.6 correction a pick past 20 risks is no result, counted as offered and in no figure.
                // see: A long setup whose edge lies past 20 risks either way is counted as no result and listed beside the unexplained jumps
                if (PlanPoints.NoResult(result, edge))
                {
                    worked.Add(new Worked(combination, level, fill.Price, stop, saleWords, new PlanPick(setup.Session.Year, era, side, true, null, null, 0, null, 0, null), FormattableString.Invariant($"no result: {Core.SignedFigure.Of(result, "0.00")} risks after costs, past {LongLedger.OutlyingRisks} either way")));

                    continue;
                }

                var pick = new PlanPick(setup.Session.Year, era, side, true, result, edge, outcome.Sessions, outcome.End, one.SessionAt[ended], PlanPoints.BreakEvenOf(fill.Price, stop, sale.Target))
                {
                    Hit = PlanPoints.HitOf(combination.Exit, outcome.End),
                    FundEdge = fundEdge,
                };

                worked.Add(new Worked(combination, level, fill.Price, stop, saleWords, pick, FormattableString.Invariant($"{outcome.End} after {outcome.Sessions} session(s), {Core.SignedFigure.Of(result, "0.00")} risks after costs"))
                {
                    Move = (outcome.Sold - fill.Price) / fill.Price,
                    NoPriceAbove = NoPriceAboveOf(combination.Exit, sale, fill.Price),
                });
            }

            return worked;
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<(int At, string Hold, string Shape), double?> pickerBenchmarks = new();

        readonly Lazy<double[]>[] lowsOf = [.. series.Select(one => new Lazy<double[]>(() => [.. one.Bars.Select(bar => Statistic.FromPrice(bar.Low))]))];

        // A setup walked as the AI stock picker trades a pick under each plan of its menu given, bought at the next open and
        // once in a range of each width given: its stop the hold's typical moves under the price paid, sold as the picker's
        // accounts sell it within the hold's sessions, its result after costs in that risk less the same plan's mean over every
        // member that session bought at its own next open. A plan's figures none where the stock is not held on its session, no
        // typical move sets its risk, no member's walk has ended or the open's walk has not; a width's edge none where its walk
        // has not ended or it was not bought, with the side it opened on.
        // see: The picker's buy range width is chosen first over the price families' setups under its menu and then over every member on every session
        public (double Open, (double? Edge, string? NotBought)[] Ranged)?[] PickerWorked(FlaggedSetup setup, IReadOnlyList<(string Hold, string Shape)> plans, IReadOnlyList<RangeWidths> widths)
        {
            var worked = new (double Open, (double? Edge, string? NotBought)[] Ranged)?[plans.Count];
            var at = Array.BinarySearch(calendar, setup.Session);

            if (at < 0 || !names.TryGetValue(setup.Ticker, out var held) || held.Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], at))).Where(one => one.Bar >= 0).Select(one => ((int Name, int Bar)?)one).FirstOrDefault() is not { } placed)
            {
                return worked;
            }

            var (closes, opens) = prices[placed.Name].Value;
            var lows = lowsOf[placed.Name].Value;
            var bar = placed.Bar;
            var typical = series[placed.Name].Atr[bar];

            if (!(typical > 0) || PlanPoints.FillOf(opens, lows, bar, null, 0) is not { } first)
            {
                return worked;
            }

            var fills = widths.Select(width => BuyRanges.Of(closes[bar], typical, width) is { } range ? BuyRanges.FillOf(opens, lows, bar, range) : new RangeFill(null, null)).ToArray();

            for (var plan = 0; plan < plans.Count; plan++)
            {
                var (hold, shape) = plans[plan];

                if (Core.Judge.JudgeMenu.HoldOf(hold) is not { } menu || PickerBenchmark(at, hold, shape, menu) is not { } benchmark)
                {
                    continue;
                }

                var risk = typical * menu.StopMoves;

                double? EdgeFrom(WaitFill fill)
                {
                    if (!(fill.Price - risk > 0) || Core.Judge.JudgeAccounts.SaleOf(hold, shape, fill.Price, risk) is not { } sale
                        || PlanPoints.Walk(closes, opens, fill.Bar, fill.Price, fill.Price - risk, sale, menu.Sessions) is not { } outcome)
                    {
                        return null;
                    }

                    var trip = Statistic.FromPrice(TradeCost.RoundTrip(
                        setup.CompanyValue is { } value && double.IsFinite(value) ? Statistic.ToPrice(value) : null,
                        Statistic.ToPrice(fill.Price),
                        Statistic.ToPrice(outcome.Sold)));
                    var result = (outcome.Sold - fill.Price - trip) / risk;
                    var edge = result - benchmark;

                    return PlanPoints.NoResult(result, edge) ? null : edge;
                }

                if (EdgeFrom(first) is not { } open)
                {
                    continue;
                }

                worked[plan] = (open, [.. fills.Select(filled => (filled.Fill is { } fill ? EdgeFrom(fill) : null, filled.NotBought))]);
            }

            return worked;
        }

        // From 24.32 a stock a picker's rule bought, walked as the picker trades a pick under one plan of its menu, bought at the
        // next open: its result after costs in the hold's risk less the same plan's mean over every member that night, which
        // random picks from the index make on average, and less the index's fund held over the same sessions in that risk;
        // none where the stock is not held on its session, no typical move sets its risk, it did not fill or its walk has not
        // ended, or its result lies past the outlying risks.
        // see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
        public (double Edge, double? FundEdge, double Result, DateOnly Ended)? PickerTraded(FlaggedSetup setup, string hold, string shape)
        {
            var at = Array.BinarySearch(calendar, setup.Session);

            if (at < 0 || !names.TryGetValue(setup.Ticker, out var held) || held.Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], at))).Where(one => one.Bar >= 0).Select(one => ((int Name, int Bar)?)one).FirstOrDefault() is not { } placed
                || Core.Judge.JudgeMenu.HoldOf(hold) is not { } menu || PickerBenchmark(at, hold, shape, menu) is not { } benchmark)
            {
                return null;
            }

            var (closes, opens) = prices[placed.Name].Value;
            var one = series[placed.Name];
            var typical = one.Atr[placed.Bar];

            if (!(typical > 0) || PlanPoints.FillOf(opens, lowsOf[placed.Name].Value, placed.Bar, null, 0) is not { } fill)
            {
                return null;
            }

            var risk = typical * menu.StopMoves;

            if (!(fill.Price - risk > 0) || Core.Judge.JudgeAccounts.SaleOf(hold, shape, fill.Price, risk) is not { } sale
                || PlanPoints.Walk(closes, opens, fill.Bar, fill.Price, fill.Price - risk, sale, menu.Sessions) is not { } outcome)
            {
                return null;
            }

            var trip = Statistic.FromPrice(TradeCost.RoundTrip(
                setup.CompanyValue is { } value && double.IsFinite(value) ? Statistic.ToPrice(value) : null,
                Statistic.ToPrice(fill.Price),
                Statistic.ToPrice(outcome.Sold)));
            var result = (outcome.Sold - fill.Price - trip) / risk;
            var edge = result - benchmark;

            if (PlanPoints.NoResult(result, edge))
            {
                return null;
            }

            var ended = Math.Min(fill.Bar + outcome.Sessions, one.Bars.Length - 1);
            var bought = fund.GetValueOrDefault(one.Bars[Math.Max(0, fill.Bar - 1)].Session);
            var sold = fund.GetValueOrDefault(one.Bars[Math.Max(0, ended - 1)].Session);

            return (edge, FundLine.Edge(result, fill.Price, risk, bought, sold), result, one.Bars[ended].Session);
        }

        // A past case of a picker's candidate, walked as the picker trades a pick under one plan of its menu bought
        // at the next open, as a pick is walked above with no benchmark read: its result after costs in the hold's risk, whether
        // it reached the take-profit before the stop, the half's sale counting where the rest went on to its give-up price, and
        // the session its walk ended on; none where the stock is not held, no typical move sets its risk, it did not fill or its
        // result lies past the outlying risks.
        // see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan
        public (double Result, bool Reached, DateOnly Ended)? PickerCase(FlaggedSetup setup, string hold, string shape)
        {
            var at = Array.BinarySearch(calendar, setup.Session);

            if (at < 0 || !names.TryGetValue(setup.Ticker, out var held) || held.Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], at))).Where(one => one.Bar >= 0).Select(one => ((int Name, int Bar)?)one).FirstOrDefault() is not { } placed
                || Core.Judge.JudgeMenu.HoldOf(hold) is not { } menu)
            {
                return null;
            }

            var (closes, opens) = prices[placed.Name].Value;
            var one = series[placed.Name];
            var typical = one.Atr[placed.Bar];

            if (!(typical > 0) || PlanPoints.FillOf(opens, lowsOf[placed.Name].Value, placed.Bar, null, 0) is not { } fill)
            {
                return null;
            }

            var risk = typical * menu.StopMoves;

            if (!(fill.Price - risk > 0) || Core.Judge.JudgeAccounts.SaleOf(hold, shape, fill.Price, risk) is not { } sale
                || PlanPoints.Walk(closes, opens, fill.Bar, fill.Price, fill.Price - risk, sale, menu.Sessions) is not { } outcome)
            {
                return null;
            }

            var trip = Statistic.FromPrice(TradeCost.RoundTrip(
                setup.CompanyValue is { } value && double.IsFinite(value) ? Statistic.ToPrice(value) : null,
                Statistic.ToPrice(fill.Price),
                Statistic.ToPrice(outcome.Sold)));
            var result = (outcome.Sold - fill.Price - trip) / risk;

            if (PlanPoints.NoResult(result, null))
            {
                return null;
            }

            var reached = outcome.End == PlanPoints.Reached || (shape == Core.Judge.JudgeMenu.HalfThenGiveUp && outcome.End == PlanPoints.Trailed);

            return (result, reached, one.Bars[Math.Min(fill.Bar + outcome.Sessions, one.Bars.Length - 1)].Session);
        }

        // A past case walked under a card's plan scaled to the case's own typical daily move: bought at the next open, its stop
        // the plan's typical moves under the price paid, its take-profit on the whole the plan's moves above, none for a plan
        // with no take-profit price, which is walked to its stop and its time limit alone, and held at most the plan's sessions;
        // how it ended, stopped, sold at the take-profit or out of time, and its result after costs per $1 risked. None where
        // the stock is not held, no typical move sets its risk, it did not fill or its result lies past the outlying risks.
        // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
        public (string End, double Result)? CardCase(string ticker, DateOnly session, double stopMoves, double? takeMoves, int sessions)
        {
            var at = Array.BinarySearch(calendar, session);

            if (at < 0 || !(stopMoves > 0) || sessions <= 0 || !names.TryGetValue(ticker, out var held)
                || held.Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], at))).Where(one => one.Bar >= 0).Select(one => ((int Name, int Bar)?)one).FirstOrDefault() is not { } placed)
            {
                return null;
            }

            var (closes, opens) = prices[placed.Name].Value;
            var typical = series[placed.Name].Atr[placed.Bar];

            if (!(typical > 0) || PlanPoints.FillOf(opens, lowsOf[placed.Name].Value, placed.Bar, null, 0) is not { } fill)
            {
                return null;
            }

            var risk = typical * stopMoves;
            var sale = new PlanSale(takeMoves is { } take ? fill.Price + (typical * take) : null, null, []);

            if (!(fill.Price - risk > 0) || PlanPoints.Walk(closes, opens, fill.Bar, fill.Price, fill.Price - risk, sale, sessions) is not { } outcome)
            {
                return null;
            }

            var trip = Statistic.FromPrice(TradeCost.RoundTrip(null, Statistic.ToPrice(fill.Price), Statistic.ToPrice(outcome.Sold)));
            var result = (outcome.Sold - fill.Price - trip) / risk;

            return PlanPoints.NoResult(result, null) ? null : (outcome.End, result);
        }

        // A past case walked over a card's time limit with no stop and no take-profit: bought at the next open, its last close of
        // the sessions held measured from the price paid in the case's own typical daily move. None where the stock is not held,
        // no typical move is stored, it did not fill or the sessions after it do not reach the limit.
        // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
        public double? CardEnd(string ticker, DateOnly session, int sessions)
        {
            var at = Array.BinarySearch(calendar, session);

            if (at < 0 || sessions <= 0 || !names.TryGetValue(ticker, out var held)
                || held.Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], at))).Where(one => one.Bar >= 0).Select(one => ((int Name, int Bar)?)one).FirstOrDefault() is not { } placed)
            {
                return null;
            }

            var (closes, opens) = prices[placed.Name].Value;
            var typical = series[placed.Name].Atr[placed.Bar];

            if (!(typical > 0) || PlanPoints.FillOf(opens, lowsOf[placed.Name].Value, placed.Bar, null, 0) is not { } fill || fill.Bar + sessions > closes.Length)
            {
                return null;
            }

            return (closes[fill.Bar + sessions - 1] - fill.Price) / typical;
        }

        // A stock's typical daily move on a session as its walks read it, none where it is not held then or holds none.
        public double? TypicalOn(string ticker, DateOnly session)
        {
            var at = Array.BinarySearch(calendar, session);

            if (at < 0 || !names.TryGetValue(ticker, out var held)
                || held.Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], at))).Where(one => one.Bar >= 0).Select(one => ((int Name, int Bar)?)one).FirstOrDefault() is not { } placed)
            {
                return null;
            }

            var typical = series[placed.Name].Atr[placed.Bar];

            return typical > 0 ? typical : null;
        }

        // From 24.32 a stock's return over the month after a session, its close the given sessions on less its close on it; none
        // where the stock is not held on the session or the sessions after it do not reach that far.
        public double? MonthAfter(string ticker, DateOnly session, int sessions)
        {
            var at = Array.BinarySearch(calendar, session);

            if (at < 0 || !names.TryGetValue(ticker, out var held) || held.Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], at))).Where(one => one.Bar >= 0).Select(one => ((int Name, int Bar)?)one).FirstOrDefault() is not { } placed)
            {
                return null;
            }

            var closes = prices[placed.Name].Value.Closes;

            return placed.Bar + sessions < closes.Length && closes[placed.Bar] > 0 ? (closes[placed.Bar + sessions] / closes[placed.Bar]) - 1 : null;
        }

        // A picker plan's mean over every member of a session, each bought at its own next open with its risk the hold's typical
        // moves, as the picker's accounts read a pick against every member that night.
        double? PickerBenchmark(int at, string hold, string shape, Core.Judge.JudgeHold held) =>
            pickerBenchmarks.GetOrAdd((at, hold, shape), key => PlanPoints.BenchmarkOf(members.Value[key.At].Select(member =>
            {
                var (closes, opens) = prices[member.Name].Value;
                var typical = series[member.Name].Atr[member.Bar];

                if (!(typical > 0))
                {
                    return null;
                }

                var risk = held.StopMoves * typical;

                return PlanPoints.MemberResult(closes, opens, member.Bar, risk, fill => fill - risk, fill => Core.Judge.JudgeAccounts.SaleOf(key.Hold, key.Shape, fill, risk), held.Sessions);
            })));

        // The levels plan as of a bar, from the bands and the trend the night's own functions read over the year it held.
        public static LevelsAsOf LevelsAt(SweepSeries series, int bar) => PlanTrades.LevelsAt(series, bar);
    }
}
