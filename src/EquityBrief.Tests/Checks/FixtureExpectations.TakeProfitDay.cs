using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Families;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: selling at the take-profit during the day. The walk worked by hand over constructed bars, a day reaching
// the take-profit, a day opening past it, a day whose range holds both it and the stop and a stop reached on a close, with the
// half, the thirds, a fill made during a session and an end its own account made; a book's holdings walked the same way over a
// constructed tape, whose walk handed the close's own exits holds what the book's own walk holds; and a half's levels over the
// picks its record counts.
// see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
public partial class FixtureExpectations
{
    // Bought at 100 on the first session's open with the stop at 95 and the take-profit at 110, each session its open, high, low
    // and close.
    static DayOutcome? DayWalk((double Open, double High, double Low, double Close)[] bars, PlanSale? sale = null, bool atTheOpen = true, int cap = 10, (int, double)? own = null) =>
        DuringTheDay.Walk([.. bars.Select(bar => bar.Open)], [.. bars.Select(bar => bar.High)], [.. bars.Select(bar => bar.Low)], [.. bars.Select(bar => bar.Close)], 0, 100, atTheOpen, 95, sale ?? new PlanSale(110, null, []), cap, default, own);

    static readonly (double, double, double, double) DayQuiet = (100, 102, 99, 101);

    [Fact]
    public void ADayReachingTheTakeProfitSellsAtItAndOneOpeningPastItSellsAtTheOpen()
    {
        // The second session's high is the take-profit to the cent, its close under it: sold at 110, the session the close sells
        // nothing on.
        Assert.Equal(new DayOutcome(110, 1, 1, PlanPoints.Reached, true, false), DayWalk([DayQuiet, (101, 110, 100, 104), (104, 105, 103, 104)]));

        // A high a cent under it sells nothing, and the trade is still held.
        Assert.Null(DayWalk([DayQuiet, (101, 109.99, 100, 104), (104, 105, 103, 104)]));

        // A session opening at 112 sells there and never at 110.
        Assert.Equal(new DayOutcome(112, 1, 1, PlanPoints.Reached, true, false), DayWalk([DayQuiet, (112, 115, 111, 111)]));

        // Opening past the take-profit sells at the open though the session then falls under the stop, since the open came first.
        Assert.Equal(new DayOutcome(112, 1, 1, PlanPoints.Reached, true, false), DayWalk([DayQuiet, (112, 115, 90, 111)]));
    }

    [Fact]
    public void ADayHoldingBothCountsAsTheStopAndAStopStillSellsAfterAClose()
    {
        // The second session holds 95 and 110 both: the trade counts as stopped though it closed at 104, and sells at the next
        // open as a stop does.
        Assert.Equal(new DayOutcome(103, 1, 2, PlanPoints.Stopped, false, true), DayWalk([DayQuiet, (101, 111, 95, 104), (103, 104, 102, 103)]));

        // A low of 93 closing at 96 stops nothing; the third session's close at 94 does, sold at the fourth's open of 92.
        Assert.Equal(
            new DayOutcome(92, 2, 3, PlanPoints.Stopped, false, false),
            DayWalk([DayQuiet, (99, 100, 93, 96), (96, 97, 93, 94), (92, 93, 90, 91)]));

        // The stop reached on the newest close has no next open yet.
        Assert.Null(DayWalk([DayQuiet, (99, 100, 93, 94)]));
    }

    [Fact]
    public void AHalfAndThirdsEachSellDuringTheDayAndTheirRaisedStopCountsFromTheNextSession()
    {
        // Half at 110 on the second session, whose close of 99 is under the buy and not yet stopped, the stop moving up to 100 for
        // the sessions after; the third's close of 99 stops the rest at the fourth's open of 98: 55 and 49.
        var half = new PlanSale(null, null, []) { HalfAt = 110 };

        Assert.Equal(new DayOutcome(104, 2, 3, PlanPoints.Stopped, true, false), DayWalk([DayQuiet, (101, 110, 98, 99), (99, 100, 98, 99), (98, 99, 97, 98)], half));

        // Thirds at 105, 110 and 115: the second session reaches the first two, the third opens past the last at 116.
        var thirds = new PlanSale(null, null, []) { Parts = [105, 110, 115] };

        Assert.Equal((105.0 + 110 + 116) / 3, DayWalk([DayQuiet, (101, 112, 100, 111), (116, 117, 115, 116)], thirds)!.Sold, 9);
    }

    [Fact]
    public void ABuyMadeDuringASessionSellsThatSessionOnlyOnItsCloseAndTheTimeLimitAndAnAccountsOwnEndStand()
    {
        // Bought at 100 during a session that opened at 104 and had already traded at 112: its high may have come before the buy,
        // so it sells nothing that session; one closing at 111 sells at the take-profit.
        Assert.Null(DayWalk([(104, 112, 99, 101), DayQuiet], atTheOpen: false));
        Assert.Equal(new DayOutcome(110, 0, 0, PlanPoints.Reached, true, false), DayWalk([(104, 112, 99, 111), DayQuiet], atTheOpen: false));

        // Two sessions allowed: sold at the open after the second.
        Assert.Equal(new DayOutcome(102, 1, 2, PlanPoints.Timed, false, false), DayWalk([DayQuiet, DayQuiet, (102, 103, 101, 102)], cap: 2));

        // Its account ended it on the third session at 106: the same price here, and never where the take-profit sold it first.
        Assert.Equal(new DayOutcome(106, 2, 3, DuringTheDay.OwnEnd, false, false), DayWalk([DayQuiet, DayQuiet, DayQuiet, DayQuiet], own: (2, 106)));
        Assert.Equal(new DayOutcome(110, 1, 1, PlanPoints.Reached, true, false), DayWalk([DayQuiet, (101, 110, 100, 104), DayQuiet, DayQuiet], own: (2, 106)));
    }

    // A tape of two stocks over six sessions whose typical daily move is 2 throughout: A bought at 100 on the first session with
    // its stop two moves under at 96 and its take-profit at twice that risk, 108; B the same at 50, its stop at 46 and its
    // take-profit at 58.
    static HeavyweightTape DayTape((decimal Open, decimal High, decimal Low, decimal Close)[] a, (decimal Open, decimal High, decimal Low, decimal Close)[] b)
    {
        var calendar = Weekdays(new DateOnly(2019, 1, 2), a.Length);
        double[][] close = [[.. a.Select(bar => (double)bar.Close)], [.. b.Select(bar => (double)bar.Close)]];
        bool[][] member = [[.. a.Select(_ => true)], [.. b.Select(_ => true)]];

        Lazy<SweepSeries> Laid(string ticker, (decimal Open, decimal High, decimal Low, decimal Close)[] bars) => new(() => new SweepSeries
        {
            Name = new SweepName(ticker, [], [(null, null)], []),
            Bars = [.. bars.Select((bar, at) => new SweepBar(calendar[at], bar.High, bar.Low, bar.Close, 1000, bar.Open))],
            SessionAt = [.. Enumerable.Range(0, bars.Length)],
            WindowStart = new int[bars.Length],
            Sma20 = new double[bars.Length],
            Sma50 = new double[bars.Length],
            Sma200 = new double[bars.Length],
            Atr = [.. Enumerable.Repeat(2d, bars.Length)],
            Rsi = new double[bars.Length],
            Volume50 = new double[bars.Length],
            Swings = [],
            Confirmed = new int[bars.Length],
            Member = [.. Enumerable.Repeat(true, bars.Length)],
            Gap = new bool[bars.Length],
            Label = new string[bars.Length],
            Uptrend = new byte[bars.Length],
            Return63 = new double[bars.Length],
            Return126 = new double[bars.Length],
            ReturnTwelveLessOne = new double[bars.Length],
            Depth = new double[bars.Length * 3],
            DryUp = new double[bars.Length * 3],
            High252 = new double[bars.Length],
            Tightness = new double[bars.Length],
            VolumeRatio = new double[bars.Length],
            RsiUp = new bool[bars.Length],
            SinceHigh = new int[bars.Length * 3],
            GapDown = new double[bars.Length * 3],
            RsiLow = new double[bars.Length * 3],
            SurpriseBar = [],
            NewestSurprise = new int[bars.Length],
        });

        return new HeavyweightTape
        {
            Tickers = ["A", "B"],
            Calendar = calendar,
            Close = close,
            Average200 = [.. close.Select(row => row.Select(_ => 0.0).ToArray())],
            Member = member,
            LastMemberClose = [.. close.Zip(member, (closes, held) => HeavyweightTape.LastMemberCloseOf(held, closes))],
            Index = [.. Enumerable.Range(0, a.Length).Select(session => 1_000.0 + session)],
            First = 0,
            Series = [Laid("A", a), Laid("B", b)],
        };
    }

    static readonly Dictionary<int, HeavyweightRebalance> DayRebalance = new() { [0] = new([("S1", [0], [0]), ("S2", [1], [1])]) };

    // A's third session reaches 108 and closes at 105; its fourth closes at 109. B's second session holds 46 and 58 both and
    // closes at 52.
    static readonly (decimal, decimal, decimal, decimal)[] DayA = [(100, 100, 100, 100), (101, 103, 100, 102), (102, 108, 101, 105), (105, 110, 104, 109), (109, 110, 108, 109), (109, 110, 108, 109)];

    static readonly (decimal, decimal, decimal, decimal)[] DayB = [(50, 50, 50, 50), (50, 59, 45, 52), (52, 53, 51, 52), (52, 53, 51, 52), (52, 53, 51, 52), (52, 53, 51, 52)];

    [Fact]
    public void ABooksHoldingsSellAtTheirTakeProfitDuringTheDayAndADayHoldingBothCountsAsTheStop()
    {
        var tape = DayTape(DayA, DayB);
        var day = new DayExits(tape, half: false);
        var trades = DayBooks.Walk(tape, DayRebalance, HeavyweightExit.Drop, (2, 2), false, TakeProfitPlacing.Risk, day.Step);

        Assert.Equal(["B 0-1 " + TakeProfit.UnderItsStop, "A 0-2 " + TakeProfit.TookProfit], Walked(tape, trades));
        Assert.Equal((1, 1), day.Between(_ => true));

        // At the close A sells a session later, at 109, and B is still held.
        Assert.Equal(["A 0-3 " + TakeProfit.TookProfit, "B 0-held -"], Walked(tape, HeavyweightSweep.Walk(tape, DayRebalance, HeavyweightExit.Drop, stops: (2, 2), placing: TakeProfitPlacing.Risk)));

        // A's month reads its sale at 108 and not its session's close of 105: bought at the second session's open of 101 from a
        // close of 100, 7 on 100.
        var held = day.Read(trades.Single(trade => trade.Name == 0), new BookHolding(0, 2, 0, (_, _) => 0.05, (_, _) => 0));

        Assert.Equal(0.07, held.Return(0, 2)!.Value, 9);
    }

    // The walk with its exits handed in, given the close's own, holds what the sweep's own walk holds, whole and by halves, over
    // the constructed tape and over the one the sweep's walk is worked by hand on.
    [Fact]
    public void TheBooksWalkHandedTheClosesOwnExitsHoldsWhatTheSweepsOwnWalkHolds()
    {
        var laid = DayTape(DayA, DayB);
        var compared = 0;

        foreach (var (tape, rebalances) in new[] { (laid, DayRebalance), (WalkTape(), WalkRebalances) })
        {
            foreach (var exit in new[] { HeavyweightExit.Both, HeavyweightExit.Drop, HeavyweightExit.Break })
            {
                foreach (var half in new[] { false, true })
                {
                    var own = HeavyweightSweep.Walk(tape, rebalances, exit, stops: (2, 2), half: half, placing: TakeProfitPlacing.Risk);
                    var handed = DayBooks.Walk(tape, rebalances, exit, (2, 2), half, TakeProfitPlacing.Risk, (name, entry, session, placed, halfSold) =>
                        BookHalf.Step(tape.Close[name][session], tape.Close[name][entry], placed, half, halfSold));

                    Assert.NotEmpty(own);
                    Assert.Equal(own.Select(trade => (trade.Name, trade.Sector, trade.Entry, trade.End, trade.Reason, trade.HalfAt)), handed.Select(trade => (trade.Name, trade.Sector, trade.Entry, trade.End, trade.Reason, trade.HalfAt)));
                    compared++;
                }
            }
        }

        Assert.Equal(12, compared);
    }

    // Four picks of a rule whose own level is twice the risk: two whose edges at their close are 1 and -1, walked again to 2 and
    // -1, one of them during a day and the other on a day holding both; one with no edge that did not walk again; and one with an
    // edge of 0.5 that did not, in neither figure. From 2019 the pick with no edge counts as nothing: (1 - 1 + 0) / 3 and
    // (2 - 1 + 0) / 3. Over the long history it counts in neither: 0 over 2 and 0.5.
    [Fact]
    public void AHalfsFigureDuringTheDayIsOverThePicksItsCloseBasedFigureIsOver()
    {
        (double? Edge, DayRead? Read)[] picks =
        [
            (1, new DayRead(1, [new DayEdge(2, true, false), new DayEdge(3, true, false)])),
            (-1, new DayRead(-1, [new DayEdge(-1, false, true), null])),
            (null, null),
            (0.5, null),
        ];

        var recent = VerdictWalks.DaysOver([2.0, 1.5], picks, asNothing: true, 7);
        var early = VerdictWalks.DaysOver([2.0, 1.5], picks, asNothing: false, 7);

        Assert.Equal((0.0, 3, 1, 1), (recent.Levels[0].Close!.Value, recent.Levels[0].Counted, recent.Levels[0].InTheDay, recent.Levels[0].HeldBoth));
        Assert.Equal(1.0 / 3, recent.Levels[0].Day!.Value, 9);
        Assert.Equal((0.0, 0.5, 2), (early.Levels[0].Close!.Value, early.Levels[0].Day!.Value, early.Levels[0].Counted));
        Assert.Equal((7, 1, true, false), (recent.LeftOut!.Value, recent.Unread, recent.Levels[0].Running, recent.Levels[1].Running));

        // Another level holds no figure at the close, and its figure is over the picks that ended under it.
        Assert.Null(recent.Levels[1].Close);
        Assert.Equal((1.5, 2), (recent.Levels[1].Day!.Value, recent.Levels[1].Counted));

        // The rule's own multiple stands first and the test's others after it; a plan selling by thirds is walked at its own alone.
        Assert.Equal([2.0, 1.5, 3.0], VerdictWalks.LevelsOf(SectorPlan with { TakeProfit = 2 }).Select(level => level!.Value));
        Assert.Equal([null], VerdictWalks.LevelsOf(SectorPlan with { TakeProfit = null }));
    }
}
