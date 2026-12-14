using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Sweep;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the two trades the paper accounts refuse, a stop under half a typical day below the buy and an
// open at or under the stop, left out of every walk the tester judges a change by, each walk worked by hand over one constructed
// night: the trade left out holding no result, spending its place on the night's list, moving no listing beneath it up and
// leaving its stock free for the rule's next listing.
// see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
public partial class FixtureExpectations
{
    const int RefusedNight = 40;

    // Six members flat at a close of 100 with a high of 101 and a low of 99, so the typical daily move on the fortieth session
    // is 2 and half of it 1, each opening the session after at its own price.
    static readonly (string Ticker, decimal Open, double Stop)[] RefusedStocks =
    [
        // Its stop 0.99 under the open it pays, nearer than half a typical day: refused.
        ("NEAR", 100m, 99.01),
        // Exactly half a typical day under it: taken.
        ("HALF", 100m, 99),
        // Opening under its stop of 97: refused.
        ("UNDR", 96.5m, 97),
        // Opening at its stop exactly: refused.
        ("ATST", 97m, 97),
        // Opening exactly half a typical day above it: taken.
        ("OVER", 98m, 97),
        // Sixth on the night's list, past the five a night keeps.
        ("SIXT", 100m, 97),
    ];

    static (LoopRead Read, double[][] Closes) RefusedRead()
    {
        var calendar = Weekdays(new DateOnly(2021, 1, 4), 60);
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        SweepSeries[] series =
        [
            .. RefusedStocks.Select(stock => SweepColumns.Series(
                new SweepName(
                    stock.Ticker,
                    [.. calendar.Select((session, at) => at == RefusedNight + 1
                        ? new SweepBar(session, 101m, Math.Min(stock.Open, 99m), 100m, 1_000_000, stock.Open, 100m)
                        : new SweepBar(session, 101m, 99m, 100m, 1_000_000, 100m, 100m))],
                    [(null, null)],
                    []),
                sessionAt)),
        ];
        var read = new LoopRead("GSPC", null!, series, [], SweepBenchmark.On(series, calendar.Length), IndexCompanies(), new Dictionary<string, IReadOnlyList<Core.Readings.FiledIncome>>(), calendar, 0, []);

        return (read, [.. series.Select(one => one.Bars.Select(bar => (double)bar.Close).ToArray())]);
    }

    // The night's six listings in their order, and the first three stocks listed again on the session after, the first with a
    // stop the accounts would take.
    static FamilyListing[] RefusedListings() =>
    [
        .. RefusedStocks.Select((stock, at) => new FamilyListing(at, RefusedNight, RefusedNight, 10 - at, 0, 100, stock.Stop, 120, double.NaN, 3, 2)),
        new FamilyListing(0, RefusedNight + 1, RefusedNight + 1, 10, 0, 100, 97, 120, double.NaN, 3, 2),
        new FamilyListing(1, RefusedNight + 1, RefusedNight + 1, 9, 0, 100, 97, 120, double.NaN, 3, 2),
        new FamilyListing(2, RefusedNight + 1, RefusedNight + 1, 8, 0, 100, 97, 120, double.NaN, 3, 2),
    ];

    // What every walk of the night keeps, each as its stock, its session and whether it was left out: five places spent, the
    // sixth listing not moved up, and on the session after NEAR and UNDR bought and HALF still held.
    static readonly string[] RefusedKept =
    [
        "NEAR 40 left out", "HALF 40 bought", "UNDR 40 left out", "ATST 40 left out", "OVER 40 bought",
        "NEAR 41 bought", "UNDR 41 bought",
    ];

    static string RefusedSaid(int name, int session, bool leftOut, double? result)
    {
        Assert.Equal(leftOut, result is null);

        return FormattableString.Invariant($"{RefusedStocks[name].Ticker} {session} {(leftOut ? "left out" : "bought")}");
    }

    [Fact]
    public void ATradeIsLeftOutWhereItsStopIsUnderHalfATypicalDayOrItsOpenAtOrUnderItsStopAndNowhereElse()
    {
        // An open of 100 and a typical day of 2: the stop 0.99 under it is refused and 1 under it is not. The night's close is no
        // part of it, so a stop 0.50 under a close of 99.51 is taken where the stock opens at 100.01.
        Assert.True(RefusedTrades.AtTheOpen(99.01, 2, 100));
        Assert.False(RefusedTrades.AtTheOpen(99, 2, 100));
        Assert.False(RefusedTrades.AtTheOpen(99.01, 2, 100.01));

        // A stop of 97: an open of 96.50 and one of 97 are refused, one a cent under half a typical day above it, and one at half is
        // not.
        Assert.True(RefusedTrades.AtTheOpen(97, 2, 96.5));
        Assert.True(RefusedTrades.AtTheOpen(97, 2, 97));
        Assert.True(RefusedTrades.AtTheOpen(97, 2, 97.99));
        Assert.False(RefusedTrades.AtTheOpen(97, 2, 98));

        // A stop, a typical day or an open that is not known refuses nothing, and with no typical day an open at the stop is.
        Assert.False(RefusedTrades.AtTheOpen(double.NaN, 2, 96));
        Assert.False(RefusedTrades.AtTheOpen(99.01, 0, 100));
        Assert.False(RefusedTrades.AtTheOpen(97, 2, null));
        Assert.True(RefusedTrades.AtTheOpen(97, 0, 97));

        // Each is the accounts' own answer over the same prices.
        foreach (var (stop, open) in new[] { (99.01m, 100m), (99m, 100m), (97m, 96.5m), (97m, 97m), (97m, 97.99m), (97m, 98m) })
        {
            Assert.Equal(
                OrderGates.StopTooClose(open, stop, 2) || OrderGates.OpenedUnderItsStop(open, stop),
                RefusedTrades.AtTheOpen((double)stop, 2, (double)open));
        }

        // Every stop a book, an idea or a plan states in typical days, and each the AI stock picker's menu holds, stands at least
        // half a typical day under the price it is placed from, so neither gate refuses one at the price it buys at.
        Assert.All(PlanPoints.TypicalDays.Concat(PlanPoints.WiderDays).Concat(IdeaGrammar.StopDays), days => Assert.True(days >= OrderGates.LeastStopMoves));
        Assert.Equal(0.75, IdeaGrammar.StopDays.Min());
    }

    // A plan buying under the close at 98 with a typical day of 2, its stop read from the price it waits for: at 97.50, half a
    // point under, it is never placed; at 96 it waits, and a stock falling past it to open at 95.50 on the third session is
    // refused there, the stock waited on for the two sessions before; opening at 96.50, half a point over its stop, it is
    // refused as too close, and at 97, half a typical day over it, taken; and one never coming down is no refusal.
    [Fact]
    public void AWaitingOrderIsLeftOutWhereItsStopIsTooCloseToItsLevelOrItFillsAtOrUnderItsStop()
    {
        static PlanOrder Order(double stop) => new("the average within 5 sessions", PlanPoints.Average, 98, 5, PlanPoints.RuleStop, stop, null, 2, null, [], null, null, 10);

        static int? Waited(double stop, double third, double thirdLow)
        {
            double[] opens = [100, 100, 100, third, 100, 100, 100];
            double[] lows = [99, 99, 99, thirdLow, 99, 99, 99];
            double[] closes = [100, 100, 100, 100, 100, 100, 100];

            return RefusedTrades.Waited(Order(stop), 100, stop, opens, lows, closes, 0);
        }

        Assert.Equal(0, Waited(97.5, 100, 99));
        Assert.Null(Waited(97, 100, 99));
        Assert.Equal(2, Waited(96, 95.5, 95));
        Assert.Equal(2, Waited(96, 96, 95));
        Assert.Equal(2, Waited(96, 96.5, 95));
        Assert.Null(Waited(96, 97, 95));
        Assert.Null(Waited(96, 100, 99));
    }

    [Fact]
    public void EveryWalkOfAListSpendsALeftOutTradesPlaceMovesNothingUpAndLeavesItsStockFree()
    {
        var (read, closes) = RefusedRead();
        var listings = RefusedListings();

        Assert.Equal(2, read.Series[0].Atr[RefusedNight], 9);

        // A family's own exit: flat through its three sessions.
        var adapter = new FamilySweepRunner.Adapter(BreakoutSweep.Grid, listings.Length, _ => listings, _ => (0.0, 3), _ => 0.0);
        string[] Said(IReadOnlyList<ExitProcedures.Walked> walked) => [.. walked.Select(one => RefusedSaid(one.Trade.Listing.Name, one.Entry, one.LeftOut, one.Trade.Result))];

        var own = ExitProcedures.Walk(read, adapter, closes, listings, null);

        Assert.Equal(RefusedKept, Said(own));

        // The menu's exits: the same trades left out whatever sells the rest.
        Assert.All(ExitMenu.Swing.Where(exit => exit.Kind is ExitKind.Time or ExitKind.Target or ExitKind.HalfTarget), exit =>
            Assert.Equal(RefusedKept.Where(one => one.Contains("40", StringComparison.Ordinal)), Said(ExitProcedures.Walk(read, adapter, closes, listings, exit)).Where(one => one.Contains("40", StringComparison.Ordinal))));

        // What is kept is worked as it was: OVER bought at 98 and sold flat at 100 over the risk of 3, less its round trip.
        var over = own.Single(one => one.Trade.Listing.Name == 4);

        Assert.Equal((2.0 / 3) - IndexSweepRunner.CostInRisk(read.Series[4], listings[4], 2.0 / 3, read.Companies, 1), over.Trade.Result!.Value, 9);

        // The grid's walk of a setting keeps the same trades.
        var grid = LoopProcedures.Walk(read, adapter, [], (_, _) => true);

        Assert.Equal(RefusedKept, grid.Select(one => RefusedSaid(one.Trade.Listing.Name, one.Entry, one.LeftOut, one.Trade.Result)));

        // Under a plan bought at the next open at the rule's stop, the same again, HALF held through the plan's time limit.
        var planned = new PlannedListings(read, new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.TimeLimit), BreakoutRule.Name);

        Assert.Equal(RefusedKept, Said(ExitProcedures.WalkPlanned(read, planned, listings)));
        Assert.Equal(
            ["NEAR", "UNDR", "ATST"],
            listings.Take(RefusedStocks.Length).Where(planned.LeftOut).Select(listing => RefusedStocks[listing.Name].Ticker));

        // The walk's units hold what was bought alone, with the session of each trade left out beside them.
        var units = ExitProcedures.Units(own);

        Assert.Equal([40, 40, 41, 41], units.Select(unit => unit.Entry));
        Assert.Equal([40, 40, 40], units.LeftOut);
    }

    // The S&P 500's pullback over its candidates: the night's six listings on one session in their strength's order and NEAR and
    // HALF again on the session after, each candidate's plan stopped at its own distance in typical days.
    [Fact]
    public void ThePullbacksWalkLeavesTheSameTradesOutUnderItsOwnExitAndAMenusExit()
    {
        var (read, _) = RefusedRead();
        var high = SweepAxes.ReferenceHighs.ToList().IndexOf(SweepDesign.Live.ReferenceHigh);
        var ownExit = SweepAxes.ExitIndex(SweepIdeas.Cap, breakEven: false);

        SweepCandidate Candidate(int name, int session, double stop, double strength)
        {
            var candidate = new SweepCandidate { Name = name, Session = session, Year = 2, Breadth = 0.6, Uptrend = 1, Earnings = -1 };
            var plan = new SweepPlanOutcomes { RewardToRisk = 2.5, StopMoves = (100 - stop) / 2 };

            plan.Code[ownExit] = SweepPlanOutcomes.Unresolved;
            plan.Multiple[ownExit] = 0.5f;
            plan.Benchmark[ownExit] = 0.1f;
            plan.Ends[ownExit] = 3;
            candidate.Strength[(int)SweepDesign.Live.Strength] = strength;
            candidate.Depth[high] = 2;
            candidate.DryUp[high] = 0.5;
            candidate.Band[(int)SweepDesign.Live.Support] = 3;
            candidate.Age[SweepCandidate.AgeAt(SweepDesign.Live.Trigger, SweepDesign.Live.Support)] = 0;
            candidate.Plans[SweepCandidate.PlanAt(SweepDesign.Live.Plan, SweepDesign.Live.Support)] = plan;

            return candidate;
        }

        SweepCandidate[] candidates =
        [
            .. RefusedStocks.Select((stock, at) => Candidate(at, RefusedNight, stock.Stop, 0.95 - (0.05 * at))),
            Candidate(0, RefusedNight + 1, 97, 0.95),
            Candidate(1, RefusedNight + 1, 97, 0.9),
        ];
        var walk = RuleWalk.LargeSwingFilter(read, new LargePullback(read.Series, candidates), "1", VersionFive with { StopLow = 0.1 }, _ => { });
        string[] expected = [.. RefusedKept.Take(6)];

        Assert.Equal(expected, walk.Own.Select(one => RefusedSaid(one.Trade.Listing.Name, one.Entry, one.LeftOut, one.Trade.Result)));

        var timed = walk.Under(ExitMenu.Swing.First(one => one.Kind == ExitKind.TimeStop));

        Assert.Equal(expected, timed.Select(one => RefusedSaid(one.Trade.Listing.Name, one.Entry, one.LeftOut, one.Trade.Result)));

        // A listing left out holds no edge the engines learn from, and every other holds one.
        Assert.Equal(["NEAR", "UNDR", "ATST"], walk.Listings.Where(one => one.Edge is null).Select(one => RefusedStocks[one.Name].Ticker));
    }

    // The long history's buy and sell points: a pick left out stands as one offered and never filled, so it buys nothing under
    // any plan whose stop is the rule's, and is bought under one placing its own stop two typical days under its fill.
    [Fact]
    public void TheBuyAndSellPointsLeaveTheSameTradesOutAsPicksOfferedAndNeverFilled()
    {
        var (read, _) = RefusedRead();
        var names = read.Series.Select((one, at) => (one.Name.Ticker, at)).ToDictionary(pair => pair.Ticker, pair => new List<int> { pair.at }, StringComparer.Ordinal);
        var walker = new PlanPointTest.Walker([.. read.Series], read.Calendar, names, new Dictionary<DateOnly, double>(), new Dictionary<DateOnly, string>());
        var atRulesStop = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.TimeLimit);
        var atTwoDays = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.TypicalStop(2), PlanPoints.TimeLimit);

        PlanPointTest.Worked Worked(string ticker, PlanCombination plan) =>
            walker.WorkedUnder(new PlanPointTest.FlaggedSetup("breakout", ticker, read.Calendar[RefusedNight], 100, RefusedStocks.Single(one => one.Ticker == ticker).Stop, 120, null, 3, null), [plan]).Single();

        Assert.Equal(
            ["NEAR True False", "HALF False True", "UNDR True False", "ATST True False", "OVER False True", "SIXT False True"],
            RefusedStocks.Select(stock => Worked(stock.Ticker, atRulesStop)).Zip(RefusedStocks, (worked, stock) => $"{stock.Ticker} {worked.LeftOut} {worked.Pick!.Filled}"));
        Assert.Equal(PlanPointTest.TooCloseWords, Worked("NEAR", atRulesStop).Words);
        Assert.Equal("its fill stands at or under its stop", Worked("UNDR", atRulesStop).Words);
        Assert.All(RefusedStocks, stock => Assert.Equal((false, true), (Worked(stock.Ticker, atTwoDays).LeftOut, Worked(stock.Ticker, atTwoDays).Pick!.Filled)));
    }

    // The ranking's walk over the ledger's setups: the same five places, the sixth not moved up, and the stock left out free the
    // session after; a setup the ledger holds no typical move or next open for is refused by neither gate.
    [Fact]
    public void TheRankingsWalkSpendsALeftOutSetupsPlaceAndLeavesItsStockFree()
    {
        DateOnly[] calendar = [new(2024, 3, 4), new(2024, 3, 5)];
        var places = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);

        RankingWalk.Setup Setup(string ticker, int night, double score, double stop, double? fill) =>
            RankedSetup(ticker, calendar[night], score, score, stop: stop) with { Entry = 100, RiskMoves = (100 - stop) / 2, Fill = fill };

        var walk = new RankingWalk(
            "GSPC",
            BreakoutRule.Name,
            [
                .. RefusedStocks.Select((stock, at) => Setup(stock.Ticker, 0, 0.9 - (0.1 * at), stock.Stop, (double)stock.Open)),
                Setup("NEAR", 1, 0.95, 97, 100),
                Setup("HALF", 1, 0.85, 97, 100),
            ]);
        var walked = walk.Walk(RankingWalk.Ranking(RankingOrder.Score).WithRanker(new HundredthsScore("close_over_twenty")), places, calendar[0], calendar[1]);

        Assert.Equal([(0, 0.8), (0, 0.5), (1, 0.95)], walked.Select(unit => (unit.Entry, Math.Round(unit.Edge!.Value, 9))));
        Assert.Equal([0, 0, 0], GatedUnits.LeftOutOf(walked));
        Assert.False((Setup("NEAR", 0, 0.9, 99.01, null) with { RiskMoves = null }).Refused);
    }

    // The S&P 400's and 600's own reads, each over its constructed history as it stands and with the one stock it buys opening
    // under its stop the session after: the read as a replay hands it out still holds the trade, and the read as the tester
    // walks it leaves it out with its session named.
    // see: Every change the engines propose is one its family's night reads, so each is put to the operator
    [Fact]
    public async Task TheDipsWalkLeavesOutTheOneItBuysWhereItOpensUnderItsStopAndAReplaysReadKeepsIt()
    {
        using var store = DipEngineStore();
        var before = await DipSweepRead(store);
        int[] provisional = [.. before.Grid.Provisional];
        var bought = Assert.Single(before.LeavingOutRefused().TradesUnder(provisional, []));

        Assert.False(before.LeftOut(bought.Listing));
        Assert.NotNull(bought.Result);

        OpenUnder(store, before.Series[bought.Listing.Name], bought.Listing);

        var replayed = await DipSweepRead(store);
        var trade = Assert.Single(replayed.TradesUnder(provisional, []));

        Assert.NotNull(trade.Result);
        Assert.False(replayed.LeftOut(trade.Listing));

        var tester = (await DipSweepRead(store)).LeavingOutRefused();
        var parameters = LoopRegistrations.DipParameters("MID", [.. provisional, 0])!;
        var walk = RuleWalk.Dip(tester.Read, tester, parameters, "the dip rule at its provisional setting", LoopChange.NoHooks);
        var left = Assert.Single(walk.Own);

        Assert.Equal((bought.Listing.Session, true, (double?)null), (left.Entry, left.LeftOut, left.Trade.Result));
        Assert.Empty(ExitProcedures.Units(walk.Own));
        Assert.Equal([bought.Listing.Session], ExitProcedures.Units(walk.Own).LeftOut);
        Assert.All(walk.Under(ExitMenu.Swing.First(one => one.Kind == ExitKind.TimeStop)), one => Assert.True(one.LeftOut));
    }

    [Fact]
    public async Task TheIndexsOwnBreakoutAndPullbackReadsLeaveOutWhatOpensUnderItsStop()
    {
        using var store = OwnLevelStore();
        var evaluator = IndexEvaluator("breakout-600");
        var atForty = FrozenMoved(IndexRules.Provisional(evaluator), (IndexRuleCandidate.LargeBreadthParameter, 0), (IndexRuleCandidate.BreadthFloorParameter, 0.4));
        var breakoutRow = StandingRow(FamilyRecords.LivePrefix + "S&P 600 breakout rule", "breakout-600", atForty);

        async Task<(IReadOnlyList<(int Entry, double? Edge)> Breakout, IndexSweepRunner.OwnPullbackRead Pullback, LoopRead Laid)> Walked()
        {
            var history = new SweepHistory(store.DatabaseFile);
            var through = await history.NewestSessionAsync();
            var large = await IndexSweepRunner.OwnSwingRead.LargeAsync(history, through, _ => { }, default);
            var inputs = await history.ReadAsync(through, _ => { }, default, index: "SML", asItStood: true);
            var laid = IndexSweepRunner.OwnSwingRead.Laid("SML", inputs, await history.HeavyweightAsync(through), await history.IncomeAsync(through), through);
            var breakout = (await IndexSweepRunner.OwnSwingRead.ReadAsync(laid, large, BreakoutRule.Name, history, through, 0, default)).LeavingOutRefused();
            var pullback = (await IndexSweepRunner.OwnPullbackRead.ReadAsync(laid, large, history, through, _ => { }, default)).LeavingOutRefused();

            var own = new OwnReads(new Dictionary<(string Family, double StopFloor), IndexSweepRunner.OwnSwingRead> { [(BreakoutRule.Name, 0)] = breakout }, pullback);
            var inputsOf = new RuleTestInputs(laid, [], new Dictionary<string, LoopChange>(StringComparer.Ordinal), [], null!, null!, _ => null, null, _ => { }, Own: own);

            return (RuleTests.ThroughOwnSweep(inputsOf, BreakoutRule.Name, breakoutRow, evaluator, atForty).Trades!, pullback, laid);
        }

        // As the history stands the breakout buys once, on its breakout's session, and nothing is left out.
        var before = await Walked();
        var breakoutSession = Array.IndexOf(before.Laid.Calendar, new DateOnly(2019, 2, 1));

        Assert.Equal([breakoutSession], before.Breakout.Select(unit => unit.Entry));
        Assert.Equal([], GatedUnits.LeftOutOf(before.Breakout));

        // Its stock opening under its stop the session after, the trade is left out with its session named.
        var stock = Array.FindIndex(before.Laid.Series, one => one.Name.Ticker == "A");
        var listed = new FamilyListing(stock, Array.BinarySearch(before.Laid.Series[stock].SessionAt, breakoutSession), breakoutSession, 0, 0, 0, 1, 0, double.NaN, 0);

        OpenUnder(store, before.Laid.Series[stock], listed);

        // And a candidate of the pullback's pool whose plans each stand at least half a typical day under the buy, its own stock
        // opening under them all.
        bool Wide(SweepCandidate candidate) => candidate.Plans.Where((plan, at) => at != SweepCandidate.PlanAt(PlanRule.Ladder, default) && plan is not null).ToArray() is { Length: > 0 } plans && plans.All(plan => plan!.StopMoves >= OrderGates.LeastStopMoves);

        var pooled = before.Pullback.Pool.First(candidate => Wide(candidate) && (candidate.Name != stock || candidate.Session != breakoutSession));
        var place = Array.BinarySearch(before.Laid.Series[pooled.Name].SessionAt, pooled.Session);

        Assert.All(AtTheOpen(pooled), plan => Assert.False(before.Pullback.LeftOut(plan, 0)));
        OpenUnder(store, before.Laid.Series[pooled.Name], listed with { Name = pooled.Name, Bar = place, Session = pooled.Session });

        var after = await Walked();

        Assert.Empty(after.Breakout);
        Assert.Equal([breakoutSession], GatedUnits.LeftOutOf(after.Breakout));

        // Each of its plans is entered by none under every exit and holds its stock through no session.
        var gone = after.Pullback.Pool.Single(candidate => candidate.Name == pooled.Name && candidate.Session == pooled.Session);

        Assert.All(AtTheOpen(gone), plan => Assert.All(Enumerable.Range(0, SweepAxes.Exits), exit =>
        {
            Assert.True(after.Pullback.LeftOut(plan, exit));
            Assert.Equal((SweepPlanOutcomes.NeverEntered, (short)0, true), (plan.Code[exit], plan.Ends[exit], float.IsNaN(plan.Multiple[exit])));
        }));

        static IReadOnlyList<SweepPlanOutcomes> AtTheOpen(SweepCandidate candidate) =>
            [.. candidate.Plans.Where((plan, at) => at != SweepCandidate.PlanAt(PlanRule.Ladder, default) && plan is not null).Select(plan => plan!)];
    }

    // The pullback's search's own walk: three listings of one stock on sessions 10, 20 and 40, each ending 15 sessions after its
    // listing, so the one on 20 is kept off by the trade open from 10; the trade on 10 left out, holding its stock through no
    // session, the one on 20 is bought.
    [Fact]
    public void TheSearchsWalkLeavesATradeOutAndBuysItsStocksNextListing()
    {
        var design = SweepDesign.Live with { Hold = 10 };

        SweepCandidate Listed(int session, short ends)
        {
            var candidate = SweepPassing(1, session);
            var outcomes = new SweepPlanOutcomes { RewardToRisk = 2, StopMoves = 1 };

            Array.Fill(outcomes.Code, SweepPlanOutcomes.Win);
            Array.Fill(outcomes.Multiple, 1f);
            Array.Fill(outcomes.Benchmark, 0.25f);
            Array.Fill(outcomes.Ends, ends);
            candidate.Plans[SweepCandidate.PlanAt(design.Plan, design.Support)] = outcomes;

            return candidate;
        }

        OwnProcedures.PulledBack[] Walked(short firstEnds, Func<SweepPlanOutcomes, int, bool>? leftOut) =>
            [.. OwnProcedures.Trades(SweepStages.Picks([Listed(10, firstEnds), Listed(20, 15), Listed(40, 15)], design), design, SweepLoosest(), ConditionSetting.Off, leftOut)];

        Assert.Equal([new(10, 25, 0.75), new(40, 55, 0.75)], Walked(15, null));
        Assert.Equal([new(10, 10, null, true), new(20, 35, 0.75), new(40, 55, 0.75)], Walked(0, (plan, exit) => plan.Ends[exit] == 0));
    }

    // Opens a stock the session after its listing a hundredth of a point above nothing, under any stop its listing carries.
    static void OpenUnder(TemporaryStore store, SweepSeries series, FamilyListing listing) =>
        store.Execute(FormattableString.Invariant($"UPDATE bar SET open = '0.01' WHERE ticker = '{series.Name.Ticker}' AND session_date = '{series.Bars[listing.Bar + 1].Session:yyyy-MM-dd}';"));

    // A test's evidence carries what each side left out over the years it was judged on, each side's own, and one walk that does
    // not say leaves the test saying nothing, so its change is put to no one.
    [Fact]
    public void ATestsCountsAreEachSidesOwnOverItsTestYearsAndAWalkThatDoesNotSayLeavesNone()
    {
        var calendar = Weekdays(new DateOnly(2019, 1, 2), 1600);
        var folds = LoopFolds.Of(calendar, calendar[^1]);
        var tested = folds.Where(fold => fold.Complete).ToArray();
        int In(int year) => Array.FindIndex(calendar, session => session.Year == year);

        // The rule leaves out two trades in the first test year, one in the second and one before either; the change leaves out
        // one in the second.
        var (one, two) = (In(tested[0].Year), In(tested[1].Year));
        var rule = new GatedUnits([(one, 0.5), (two, 0.5)], [5, one, one + 1, two]);
        var change = new GatedUnits([(one, 0.75), (two, 0.75)], [two + 3]);
        var evidence = LoopProcedures.Evidence(folds, calendar, [.. folds.Select(_ => (IReadOnlyList<(int Entry, double? Edge)>?)change)], rule);

        Assert.Equal(new LeftOutCounts(3, 1), evidence.LeftOut);
        Assert.Equal("Left out, as your paper accounts would refuse them: 3 of the rule's trades and 1 of the change's", LeftOutCounts.Said(evidence.LeftOut));

        // A fold choosing nothing reads the rule on both sides.
        var none = LoopProcedures.Evidence(folds, calendar, [.. folds.Select(_ => (IReadOnlyList<(int Entry, double? Edge)>?)null)], rule);

        Assert.Equal(new LeftOutCounts(3, 3), none.LeftOut);

        // A plain list on either side says nothing.
        (int Entry, double? Edge)[] plain = [(one, 0.75)];

        Assert.Null(LoopProcedures.Evidence(folds, calendar, [.. folds.Select(_ => (IReadOnlyList<(int Entry, double? Edge)>?)plain)], rule).LeftOut);
        Assert.Null(LoopProcedures.Evidence(folds, calendar, [.. folds.Select(_ => (IReadOnlyList<(int Entry, double? Edge)>?)change)], plain).LeftOut);
        Assert.Equal(LeftOutCounts.CountsThem, LeftOutCounts.Said(null));
        Assert.Null(LeftOutCounts.Of(3, null));
        Assert.Null(LeftOutCounts.Of(null, 1));
    }

    // Every walk a change is judged by reads the accounts' gates: each file of the tester holding a walk names them, and every
    // read of an index's own sweeps the tester makes is asked to leave the refused trades out.
    [Fact]
    public void EveryWalkTheTesterJudgesAChangeByReadsTheAccountsGates()
    {
        string Source(string path) => File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", Path.Combine(path.Split('/'))));

        string[] walks =
        [
            "Loop/ExitProcedures.cs", "Loop/LoopProcedures.cs", "Loop/PlannedListings.cs", "Loop/PlanPointTest.cs", "Loop/RankingWalk.cs", "Loop/RuleWalk.cs",
            "Sweep/IndexSweepRunner.Dip.cs", "Sweep/IndexSweepRunner.OwnPullback.cs", "Sweep/IndexSweepRunner.OwnSwing.cs",
        ];

        Assert.All(walks, path => Assert.Contains("RefusedTrades.", Source(path), StringComparison.Ordinal));

        string[] readers = ["Loop/WalkForwardTester.cs", "Loop/WalkForwardTester.Long.cs", "Loop/WalkForwardTester.OpenFloor.cs", "Sweep/IndexSweepRunner.Tester.cs"];
        string[] reads = ["OwnSwingRead.ReadAsync(", "OwnPullbackRead.ReadAsync(", "DipRead.Of("];
        var found = readers.Sum(path => reads.Sum(read => Source(path).Split(read).Length - 1));

        Assert.Equal(10, found);
        Assert.Equal(found, readers.Sum(path => Source(path).Split(".LeavingOutRefused()").Length - 1));
        Assert.DoesNotContain(
            Directory.EnumerateFiles(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Loop"), "*.cs").Select(path => Path.GetFileName(path)!).Where(name => !readers.Contains("Loop/" + name)),
            name => reads.Any(read => Source("Loop/" + name).Contains(read, StringComparison.Ordinal)));
    }
}
