using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a rule of the S&P 400 or the S&P 600 that states a plan is walked over past years under that plan, as its
// orders buy and sell, and one that states none at the next open under its own sale, each trade worked by hand.
// see: A long test and its account from 2019 trade as the live orders do
public partial class FixtureExpectations
{
    // The one breakout of the made-up index is listed on 1 February 2019 at a close of $107.83, a typical day $1.605293 and its rule's
    // risk one and a half of them, $2.4079395. Stating no plan it is bought at the next open for $108.83 and sold under its stop at
    // $104.83. An order one typical day under the close stands at $106.2247, and the stock opens under it on 7 February at $104.83,
    // where it stays: bought there, with its stop three typical days under, and sold there after 20 sessions, it loses its round trip
    // and no more, 0.129 per cent of $107.83 over its risk. The stock alone of its index falls to that order, so the others'
    // result is its own before costs, nothing. An order four typical days under, at $101.41, is never reached and buys nothing.
    [Fact]
    public async Task ABreakoutStatingAPlanIsWalkedAsItsOrderBuysAndSells()
    {
        using var store = OwnLevelStore();
        var history = new SweepHistory(store.DatabaseFile);
        var through = await history.NewestSessionAsync();
        var large = await IndexSweepRunner.OwnSwingRead.LargeAsync(history, through, _ => { }, default);
        var inputs = await history.ReadAsync(through, _ => { }, default, index: "SML", asItStood: true);
        var laid = IndexSweepRunner.OwnSwingRead.Laid("SML", inputs, await history.HeavyweightAsync(through), await history.IncomeAsync(through), through);
        var breakout = await IndexSweepRunner.OwnSwingRead.ReadAsync(laid, large, BreakoutRule.Name, history, through, 0, default);

        SweepRelease(store);

        var own = new OwnReads(new Dictionary<(string Family, double StopFloor), IndexSweepRunner.OwnSwingRead> { [(BreakoutRule.Name, 0)] = breakout }, null);
        var tested = new RuleTestInputs(laid, [], new Dictionary<string, LoopChange>(StringComparer.Ordinal), [], null!, null!, _ => null, null, _ => { }, Own: own);
        var evaluator = IndexEvaluator("breakout-600");
        var rule = FrozenMoved(IndexRules.Provisional(evaluator), (IndexRuleCandidate.LargeBreadthParameter, 0), (IndexRuleCandidate.BreadthFloorParameter, 0.4));

        double[] Leads(IReadOnlyDictionary<string, double> stated) =>
            [.. RuleTests.ThroughOwnSweep(tested, BreakoutRule.Name, StandingRow(FamilyRecords.LivePrefix + "S&P 600 breakout rule", "breakout-600", stated), evaluator, stated).Trades!.Select(trade => trade.Edge).OfType<double>()];

        IReadOnlyDictionary<string, double> Waiting(double days) => FrozenMoved(
            rule,
            (PlanHook.EntryParameter, 5),
            (PlanHook.DistanceParameter, days),
            (PlanHook.WindowParameter, 10),
            (PlanHook.StopParameter, 3),
            (PlanHook.SaleParameter, 3),
            (PlanHook.SessionsParameter, 20));

        Assert.Equal(-1.3025754, Assert.Single(Leads(rule)), 6);
        Assert.Equal(-0.0577675, Assert.Single(Leads(Waiting(1))), 6);
        Assert.Empty(Leads(Waiting(4)));
    }

    // Three stocks of a made-up index, each at the same prices, fall back twice, listed on 15 January 2019 at $701.15 and on 12
    // February at $706.15, their rule's risk $1.30. A plan buying at the next open and selling after five sessions makes $5.03 a
    // share on each, less its round trip of 0.129 per cent, over what the seven members made the same way; the four others gain
    // between nothing and nine tenths of their own risk. An order a typical day under the close is never reached, since each
    // stock rises from the next session on, and buys nothing where the rule stating no plan buys all six.
    [Fact]
    public async Task APullbackStatingAPlanIsWalkedAsItsOrderBuysAndSells()
    {
        using var store = OwnLevelStore();
        var history = new SweepHistory(store.DatabaseFile);
        var standing = await history.NewestSessionAsync();
        var large = await IndexSweepRunner.OwnSwingRead.LargeAsync(history, standing, _ => { }, default);
        var inputs = LongPullbackInputs();
        var laid = IndexSweepRunner.OwnSwingRead.Laid("MID", inputs, await history.HeavyweightAsync(standing), await history.IncomeAsync(standing), inputs.Through);
        var pullback = await IndexSweepRunner.OwnPullbackRead.ReadAsync(laid, large, history, inputs.Through, _ => { }, default);

        pullback.Charge(1);
        SweepRelease(store);

        // Each dial at the loosest its search reads, so the falls of the made-up stocks are ones the rule lists.
        var grid = pullback.Grid;
        var stops = grid.StopBounds.MaxBy(bounds => bounds.High - bounds.Low);
        var rule = FrozenMoved(
            FrozenParameters(RemedyFreezes[0].Parameters),
            (IndexRuleCandidate.QualityParameter, 0),
            (IndexRuleCandidate.LargeBreadthParameter, IndexRuleCandidate.NoMarketCheck),
            (IndexPullbackCandidate.StrengthParameter, grid.StrengthBars.Min()),
            (IndexPullbackCandidate.DepthLowParameter, grid.DepthLows.Min()),
            (IndexPullbackCandidate.DepthHighParameter, grid.DepthHighs.Max()),
            (IndexPullbackCandidate.DryUpParameter, 0),
            (IndexPullbackCandidate.FreshnessParameter, grid.Freshness.Max()),
            (IndexPullbackCandidate.RewardToRiskParameter, grid.RewardToRiskFloors.Min()),
            (IndexPullbackCandidate.StopLowParameter, stops.Low),
            (IndexPullbackCandidate.StopHighParameter, stops.High),
            (IndexPullbackCandidate.BandParameter, grid.BandStrengths.Min()));

        (DateOnly Listed, double Lead)[] Trades(IReadOnlyDictionary<string, double> stated) =>
        [
            .. RuleTests.ThroughOwnSearch(pullback, IndexEvaluator("pullback-400"), StandingRow(FamilyRecords.LivePrefix + "S&P 400 pullback rule", "pullback-400", stated), stated).Trades!
                .Where(trade => trade.Edge is not null)
                .Select(trade => (laid.Calendar[trade.Entry], trade.Edge!.Value)),
        ];

        DateOnly[] nights = [new(2019, 1, 15), new(2019, 1, 15), new(2019, 1, 15), new(2019, 2, 12), new(2019, 2, 12), new(2019, 2, 12)];
        var fiveSessions = Trades(FrozenMoved(rule, (PlanHook.EntryParameter, 0), (PlanHook.WindowParameter, 0), (PlanHook.StopParameter, 0), (PlanHook.SaleParameter, 3), (PlanHook.SessionsParameter, 5)));

        Assert.Equal(nights, Trades(rule).Select(trade => trade.Listed));
        Assert.All(Trades(rule), trade => Assert.True(trade.Lead < 0));
        Assert.Equal(nights, fiveSessions.Select(trade => trade.Listed));
        Assert.All(fiveSessions.Take(3), trade => Assert.Equal(1.3622137, trade.Lead, 6));
        Assert.All(fiveSessions.Skip(3), trade => Assert.Equal(1.1038716, trade.Lead, 6));
        Assert.Empty(Trades(FrozenMoved(rule, (PlanHook.EntryParameter, 5), (PlanHook.DistanceParameter, 1), (PlanHook.WindowParameter, 10), (PlanHook.StopParameter, 0), (PlanHook.SaleParameter, 3))));
    }
}
