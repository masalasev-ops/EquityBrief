using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Worker.Families;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a stop and a trailing price selling during the day. The walk worked by hand over constructed bars for
// each thing the stage states of it; the walk at today's setting held to the plan's own walk and to the take-profit's over many
// constructed trades; a book's holdings walked the same way over a constructed tape; and the setting an earlier half chooses.
// see: A stop sold at during the day fills at its level or at an open under it, and a trailing price rises only from the sessions before the day
// see: A rule's earlier half chooses its stop among the settings other than today's, and one with no earlier half takes its index's rules' best together
public partial class FixtureExpectations
{
    // Bought at 100 with the stop at 95, five at risk, and no take-profit unless one is given.
    static StopOutcome? StopWalk(StopSetting setting, (double Open, double High, double Low, double Close)[] bars, PlanSale? sale = null, TrailReadings? readings = null, bool atTheOpen = true, BookEnds? book = null, int cap = 10, double? from = null, double stop = 95) =>
        StopsDuringTheDay.Walk(
            [.. bars.Select(bar => bar.Open)], [.. bars.Select(bar => bar.High)], [.. bars.Select(bar => bar.Low)], [.. bars.Select(bar => bar.Close)],
            0, 100, atTheOpen, stop, sale ?? new PlanSale(null, null, []), cap, setting, readings, default, null, book, from);

    static StopSetting Trailed(TrailWidth width, double size, bool after = false, StopSelling sells = StopSelling.DuringTheDay) => new(new TrailSetting(width, size, after), sells, false);

    static StopOutcome DuringADay(double sold, int session, string end, bool both = false, bool calm = false) => new(sold, session, session, end, true, both, calm);

    // Each session's typical move 2, the rough sessions those given.
    static TrailReadings Readings(double? beta, params int[] rough) => new(_ => 2, session => rough.Contains(session), beta);

    [Fact]
    public void ADayReachingTheStopSellsAtItAndOneOpeningUnderItSellsAtTheOpen()
    {
        // A low of 94 sells at 95 that session, where today the close of 97 over the stop sells nothing.
        (double, double, double, double)[] reached = [DayQuiet, (99, 100, 94, 97), DayQuiet];

        Assert.Equal(DuringADay(95, 1, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, reached));
        Assert.Null(StopWalk(StopSetting.AsToday, reached));

        // A session opening at 93 sells at 93 and never at 95.
        Assert.Equal(DuringADay(93, 1, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, [DayQuiet, (93, 96, 92, 95.5)]));

        // A buy made at the open is read for its stop that session.
        Assert.Equal(DuringADay(95, 0, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, [(100, 101, 94, 98), DayQuiet]));
    }

    [Fact]
    public void ATrailingPriceRisesFromTheHighsBeforeTheDayAndNeverFromTheDaysOwn()
    {
        // Five per cent behind: the second session's own high of 110 would put it at 104.50, over that session's low of 100, and
        // sells nothing; it stands at 104.50 from the third, whose low of 104 sells at it.
        (double, double, double, double)[] risen = [DayQuiet, (101, 110, 100, 108), (108, 109, 104, 107), DayQuiet];

        Assert.Equal(DuringADay(104.5, 2, PlanPoints.Trailed), StopWalk(Trailed(TrailWidth.PerCent, 5), risen));

        // Read on a close instead, the third session's close of 107 stands over it; a close of 104 sells at the fourth's open.
        Assert.Null(StopWalk(Trailed(TrailWidth.PerCent, 5, sells: StopSelling.Today), risen));
        Assert.Equal(
            new StopOutcome(103, 2, 3, PlanPoints.Trailed, false, false, false),
            StopWalk(Trailed(TrailWidth.PerCent, 5, sells: StopSelling.Today), [DayQuiet, (101, 110, 100, 108), (108, 109, 103, 104), (103, 104, 102, 103)]));

        // Today's own trail, five behind, rises from closes: a high of 120 closing at 103 puts it at 98 and not 115, so a close of 99
        // is held and one of 97 sells at the next open, though the stop stands at 95.
        var today = new PlanSale(null, 5, []);

        Assert.Equal(
            new StopOutcome(96, 3, 4, PlanPoints.Trailed, false, false, false),
            StopWalk(StopSetting.AsToday, [DayQuiet, (101, 120, 100, 103), (103, 104, 98, 99), (99, 100, 96, 97), (96, 97, 95, 96)], today));

        // The same trail sold at during the day: the third session's low of 98 reaches it.
        Assert.Equal(DuringADay(98, 2, PlanPoints.Trailed), StopWalk(StopSetting.StopAlone, [DayQuiet, (101, 120, 100, 103), (103, 104, 98, 99)], today));

        // A trail in typical moves reads the move known at the close before the day: 3 at the second session's close puts it 3 under
        // the high of 110 on the third, where the third's own move of 5 would put it at 105.
        Assert.Equal(
            DuringADay(107, 2, PlanPoints.Trailed),
            StopWalk(Trailed(TrailWidth.Moves, 1), risen, readings: new TrailReadings(session => session switch { 0 => 4, 1 => 3, _ => 5 }, _ => false, null)));
    }

    [Fact]
    public void ATrailStartingOnceACloseStoodOneRiskUpHoldsItsStopAloneBeforeIt()
    {
        // One risk, five, behind: a high of 106 closing at 104 has not closed five above the buy, so the third session's low of 98 is
        // held by the stop at 95 alone, where a trail from the buy stands at 101 and sells at it.
        (double, double, double, double)[] under = [DayQuiet, (101, 106, 101, 104), (104, 104.5, 98, 99), (99, 106, 99, 105), (105, 105.5, 100.5, 103)];

        Assert.Equal(DuringADay(101, 2, PlanPoints.Trailed), StopWalk(Trailed(TrailWidth.OneRisk, 1), under));

        // The fourth session closes at 105, one risk up: from the fifth it stands at 101, five under the high of 106.
        Assert.Equal(DuringADay(101, 4, PlanPoints.Trailed), StopWalk(Trailed(TrailWidth.OneRisk, 1, after: true), under));

        // With its stop placed off another price, 102, its risk is 7 and its trail stands 7 behind.
        Assert.Equal(DuringADay(99, 2, PlanPoints.Trailed), StopWalk(Trailed(TrailWidth.OneRisk, 1), under, from: 102));
    }

    // 1.5 typical moves of 2 stand 3 under the high of 110; on a rough day 1.5 x 1.3 = 1.95 moves stand 3.9 under it for a stock with
    // a beta of 1.3, and for one of 1.2 the 3 of every day; a beta of 2.5 is held at 3 moves, 6 under.
    [Fact]
    public void TheWidenedTrailWidensOnARoughDayForAHighBetaStockAlone()
    {
        (double, double, double, double)[] risen = [DayQuiet, (101, 110, 101, 109), (109, 110, 100, 101), DayQuiet];
        var widened = Trailed(TrailWidth.Widened, StopSettings.WidenedMoves);

        double At(TrailReadings readings) => Math.Round(StopWalk(widened, risen, readings: readings)!.Sold, 9);

        Assert.Equal(106.1, At(Readings(1.3, rough: 2)));
        Assert.Equal(107.0, At(Readings(1.2, rough: 2)));
        Assert.Equal(107.0, At(Readings(1.3)));
        Assert.Equal(107.0, At(Readings(null, rough: 2)));
        Assert.Equal(104.0, At(Readings(2.5, rough: 2)));

        // A session whose day before holds no VIX close is read as calm, and the trade says so for a stock it could widen alone.
        Assert.Equal(DuringADay(107, 2, PlanPoints.Trailed, calm: true), StopWalk(widened, risen, readings: new TrailReadings(_ => 2, session => session == 2 ? null : false, 1.3)));
        Assert.False(StopWalk(widened, risen, readings: new TrailReadings(_ => 2, _ => null, 1.2))!.ReadAsCalm);

        // It never moves down: at 107 after a calm day, a rough day's wider 106.10 leaves it at 107, which a low of 106.50 reaches.
        Assert.Equal(DuringADay(107, 3, PlanPoints.Trailed), StopWalk(widened, [DayQuiet, (101, 110, 101, 109), (109, 110, 107.5, 109), (109, 110, 106.5, 108)], readings: Readings(1.3, rough: 3)));
    }

    // A rough session is one following a VIX close of 25 or more, none where the store holds no close for the session before it.
    [Fact]
    public void ARoughDayIsReadOffTheVixClosedTheSessionBefore()
    {
        DateOnly[] sessions = [new(2020, 3, 2), new(2020, 3, 3), new(2020, 3, 4), new(2020, 3, 5)];
        var market = new StopMarket([], new Dictionary<DateOnly, double> { [sessions[0]] = 24.99, [sessions[1]] = 25 });

        Assert.Equal([false, true, (bool?)null], sessions.Take(3).Select(market.RoughAfter));
        Assert.Equal(1, market.CalmUnread(sessions));
    }

    // What a trail reads for a pick: its beta on the night that listed it and no night after, over a series that closes where the
    // stock does to that night and stands still from it, so the beta is one on that night and under it the session after; its typical
    // move at each close; and the session after the VIX closed at 25 rough.
    [Fact]
    public void ATrailReadsItsStocksBetaOnTheNightThatListedItAndItsTypicalMoveAtEachClose()
    {
        const int Listed = 251;
        (decimal, decimal, decimal, decimal)[] bars = [.. Wandering(new Random(25), Listed + 2).Select(bar => ((decimal)bar.Open, (decimal)bar.High, (decimal)bar.Low, (decimal)bar.Close))];
        var one = DayTape(bars, bars).Series![0].Value;
        var market = new StopMarket(
            [.. one.Bars.Select((bar, at) => (bar.Session, (double)one.Bars[Math.Min(at, Listed)].Close))],
            new Dictionary<DateOnly, double> { [one.Bars[40].Session] = 25, [one.Bars[41].Session] = 20 });
        var readings = VerdictWalks.ReadingsOf(one, Listed, market);

        Assert.Equal(1.0, readings.Beta!.Value, 9);
        Assert.True(market.BetaOf(one.Bars, Listed + 1) < 0.9999);
        Assert.Null(VerdictWalks.ReadingsOf(one, Listed - 1, market).Beta);
        Assert.Equal([one.Atr[30], one.Atr[31]], new[] { 30, 31 }.Select(readings.Typical));
        Assert.Equal([null, true, false], new[] { 40, 41, 42 }.Select(readings.Rough));
    }

    [Fact]
    public void ADayHoldingBothCountsAsTheStopAndABuyMadeDuringASessionIsReadOnItsCloseAlone()
    {
        var sale = new PlanSale(110, null, []);
        (double, double, double, double)[] both = [DayQuiet, (101, 111, 95, 104), (103, 104, 102, 103)];

        Assert.Equal(DuringADay(95, 1, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, both, sale));
        Assert.Equal(DuringADay(95, 1, PlanPoints.Stopped, both: true), StopWalk(StopSetting.StopAlone with { TakeProfitDuringTheDay = true }, both, sale));

        // With the stop still sold at on a close, the same day sells at the next open as the take-profit's own walk sells it.
        Assert.Equal(new StopOutcome(103, 1, 2, PlanPoints.Stopped, false, true, false), StopWalk(StopSetting.AsToday with { TakeProfitDuringTheDay = true }, both, sale));

        // Bought during a session whose low of 90 may have come before the buy: closing at 101 sells nothing, closing at 94 sells at
        // the stop; the next session is read through its whole range.
        Assert.Null(StopWalk(StopSetting.StopAlone, [(104, 112, 90, 101), DayQuiet], atTheOpen: false));
        Assert.Equal(DuringADay(95, 0, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, [(104, 112, 90, 94), DayQuiet], atTheOpen: false));
        Assert.Equal(DuringADay(95, 1, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, [(104, 112, 90, 101), (101, 102, 94, 100)], atTheOpen: false));
    }

    [Fact]
    public void ABooksStopSellsAtItsCloseOrAtTheNextOpenAndItsTrailReadsTheSameWay()
    {
        var book = new BookEnds(100);
        (double, double, double, double)[] under = [DayQuiet, (99, 100, 93, 94), (92, 93, 91, 92)];

        Assert.Equal(new StopOutcome(94, 1, 1, PlanPoints.Stopped, false, false, false), StopWalk(StopSetting.AsToday, under, book: book));
        Assert.Equal(new StopOutcome(92, 1, 2, PlanPoints.Stopped, false, false, false), StopWalk(new StopSetting(null, StopSelling.NextOpen, false), under, book: book));
        Assert.Equal(DuringADay(95, 1, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, under, book: book));

        // A book's trail of three under the high of 110 stands at 107: its close of 106 sells at that close, or at the next open.
        (double, double, double, double)[] risen = [DayQuiet, (101, 110, 101, 109), (109, 110, 105, 106), (104, 105, 103, 104)];
        var moves = Trailed(TrailWidth.Moves, 1.5, sells: StopSelling.Today);

        Assert.Equal(new StopOutcome(106, 2, 2, PlanPoints.Trailed, false, false, false), StopWalk(moves, risen, readings: Readings(null), book: book));
        Assert.Equal(new StopOutcome(104, 2, 3, PlanPoints.Trailed, false, false, false), StopWalk(moves with { Selling = StopSelling.NextOpen }, risen, readings: Readings(null), book: book));
        Assert.Equal(DuringADay(107, 2, PlanPoints.Trailed), StopWalk(moves with { Selling = StopSelling.DuringTheDay }, risen, readings: Readings(null), book: book));
    }

    // A book buys at the open whatever it opens at, its stop, its take-profit and its trailing price standing off the 105 it chose the
    // stock at. An open over the take-profit sells there and never at the lower take-profit, for a rule as for a book.
    [Fact]
    public void ADayBoughtAtAnOpenPastAPriceItSellsAtSellsAtThatOpen()
    {
        var book = new BookEnds(105);

        // Bought at 100 under a stop at 102, the day reaching 103: it sells at the 100 it opened at, a price the day traded at, where
        // today's exit reads its close of 99.
        Assert.Equal(DuringADay(100, 0, PlanPoints.Stopped), StopWalk(StopSetting.StopAlone, [(100, 103, 98, 99), DayQuiet], book: book, from: 105, stop: 102));
        Assert.Equal(new StopOutcome(99, 0, 0, PlanPoints.Stopped, false, false, false), StopWalk(StopSetting.AsToday, [(100, 103, 98, 99), DayQuiet], book: book, from: 105, stop: 102));

        // Three per cent behind the 105 it was chosen at is 101.85, over the open it was bought at.
        Assert.Equal(DuringADay(100, 0, PlanPoints.Trailed), StopWalk(Trailed(TrailWidth.PerCent, 3), [(100, 103, 98, 99), DayQuiet], book: book, from: 105));

        // Bought at 100 over a take-profit at 97, or at a half's: it sells at 100 and never at 97.
        var takes = StopSetting.AsToday with { TakeProfitDuringTheDay = true };

        Assert.Equal(DuringADay(100, 0, PlanPoints.Reached), StopWalk(takes, [(100, 103, 98, 99), DayQuiet], new PlanSale(97, null, []), book: book));
        Assert.Equal(DuringADay(100, 0, PlanPoints.Reached), StopWalk(takes, [(100, 103, 98, 99), DayQuiet], new PlanSale(97, null, [])));
        Assert.Equal(new DayOutcome(100, 0, 0, PlanPoints.Reached, true, false), DayWalk([(100, 103, 98, 99), DayQuiet], new PlanSale(97, null, [])));

        // A buy made during a session is read on that session's close alone, whatever it opened at.
        Assert.Equal(DuringADay(97, 0, PlanPoints.Reached), StopWalk(takes, [(100, 103, 98, 99), DayQuiet], new PlanSale(97, null, []), atTheOpen: false));

        // A rule's order is never filled at or under its stop, and nothing is walked where it would be.
        Assert.Null(StopWalk(StopSetting.StopAlone, [(100, 103, 98, 99), DayQuiet], stop: 102));
    }

    // A book reads its stop before its take-profit: with a trailing price added three per cent behind, 106.70 under the high of 110, a
    // close of 106 over the take-profit of 105 is a close under the trailing price.
    [Fact]
    public void ACloseOverTheTakeProfitAndUnderTheTrailingPriceCountsAsTheStop()
    {
        var book = new BookEnds(100);
        (double, double, double, double)[] risen = [DayQuiet, (101, 110, 101, 104), (109, 109.5, 105.5, 106), (106, 107, 105.5, 106.5), (107, 108, 106, 107)];
        var trailed = Trailed(TrailWidth.PerCent, 3, sells: StopSelling.Today);

        foreach (var sale in new[] { new PlanSale(105, null, []), new PlanSale(null, null, []) { HalfAt = 105 } })
        {
            Assert.Equal(new StopOutcome(106, 2, 2, PlanPoints.Trailed, false, false, false), StopWalk(trailed, risen, sale, book: book));
            Assert.Equal(new StopOutcome(106, 2, 3, PlanPoints.Trailed, false, false, false), StopWalk(trailed with { Selling = StopSelling.NextOpen }, risen, sale, book: book));
        }

        // With no trailing price the same close takes its profit.
        Assert.Equal(new StopOutcome(106, 2, 2, PlanPoints.Reached, false, false, false), StopWalk(StopSetting.AsToday, risen, new PlanSale(105, null, []), book: book));
    }

    // Constructed bars wandering about 100, each session opening near the close before it, its range holding both and at cents; with
    // gaps given, one session in four opens as far as that share from it, up or down.
    static (double Open, double High, double Low, double Close)[] Wandering(Random from, int sessions, double gap = 0)
    {
        var bars = new (double, double, double, double)[sessions];
        var close = 100.0;

        for (var at = 0; at < sessions; at++)
        {
            var opensAway = gap > 0 && from.Next(4) == 0 ? gap * 2 : 0.03;
            var open = Math.Round(at == 0 ? 100 : close * (1 + ((from.NextDouble() - 0.5) * opensAway)), 2);

            close = Math.Round(open * (1 + ((from.NextDouble() - 0.5) * 0.06)), 2);
            bars[at] = (open, Math.Round(Math.Max(open, close) * (1 + (from.NextDouble() * 0.02)), 2), Math.Round(Math.Min(open, close) * (1 - (from.NextDouble() * 0.02)), 2), close);
        }

        return bars;
    }

    // Every shape a plan sells in, the same walk at today's setting sells where the plan's own walk sells; taking profit during the
    // day, where the take-profit's walk does, for a rule and for a book whether bought at the open or during the session.
    [Fact]
    public void AtTodaysSettingTheWalkSellsWhereThePlansOwnWalksSell()
    {
        PlanSale[] sales =
        [
            new(106, null, []), new(null, 5, []), new(108, 4, []), new(null, null, [104, 107]), new(null, null, []) { HalfAt = 105 }, new(null, 4, []) { HalfAt = 105 },
            new(null, null, []) { Parts = [103, 106, 109] }, new(null, null, [104, 107]) { HalfAt = 105, KeepLast = true }, new(106, null, []) { TargetIsTakeProfit = true, TakeProfitFromBar = 3 },
            new(null, null, []) { RsiAbove = 60 },
        ];
        var from = new Random(2466);
        var (compared, ended) = (0, 0);

        for (var trial = 0; trial < 400; trial++)
        {
            var bars = Wandering(from, 14, trial % 2 == 0 ? 0 : 0.12);
            double[] opens = [.. bars.Select(bar => bar.Open)], highs = [.. bars.Select(bar => bar.High)], lows = [.. bars.Select(bar => bar.Low)], closes = [.. bars.Select(bar => bar.Close)];
            double[] rsi = [.. bars.Select(_ => from.NextDouble() * 70)];

            foreach (var sale in sales)
            {
                var own = PlanPoints.Walk(closes, opens, 0, 100, 95, sale, 10, rsi);
                var walked = StopsDuringTheDay.Walk(opens, highs, lows, closes, 0, 100, true, 95, sale, 10, StopSetting.AsToday, null, rsi);

                Assert.Equal(own is null, walked is null);
                Assert.Equal(own?.Sold ?? 0, walked?.Sold ?? 0, 9);

                // A half and its staged levels can sell the whole, which ends the trade there; the plan's own walk holds nothing on
                // to its next end, at the same price.
                if (sale.HalfAt is null || sale.Staged.Count == 0)
                {
                    Assert.Equal((own?.End, own?.Sessions), (walked?.End, walked?.Ended + 1));
                }

                foreach (var (atTheOpen, book) in new[] { (true, (BookEnds?)null), (false, null), (true, new BookEnds(100)) })
                {
                    // A book's trail is no exit of its own, so a book is walked with none.
                    if (book is not null && sale.Trail is not null)
                    {
                        continue;
                    }

                    var day = DuringTheDay.Walk(opens, highs, lows, closes, 0, 100, atTheOpen, 95, sale, 10, rsi, null, book);
                    var taken = StopsDuringTheDay.Walk(opens, highs, lows, closes, 0, 100, atTheOpen, 95, sale, 10, StopSetting.AsToday with { TakeProfitDuringTheDay = true }, null, rsi, null, book);

                    Assert.Equal(day is null ? null : (day.Ended, day.SoldOn, day.End, day.InTheDay, day.HeldBoth), taken is null ? ((int, int, string, bool, bool)?)null : (taken.Ended, taken.SoldOn, taken.End, taken.InTheDay, taken.HeldBoth));
                    Assert.Equal(day?.Sold ?? 0, taken?.Sold ?? 0, 9);
                    compared++;
                }

                ended += own is null ? 0 : 1;
            }
        }

        Assert.Equal(400 * ((sales.Length * 3) - 3), compared);
        Assert.True(ended > 2_000, $"{ended} of the constructed trades ended");
    }

    // A book's holding sold over its tape sells where the same trade walked alone does, at every setting a book is tested at, whole
    // and by halves; and the book handed today's setting holds what its own walk holds.
    [Fact]
    public void ABooksHoldingsSellAtEverySettingWhereTheTradeWalkedAloneDoes()
    {
        var from = new Random(66);
        var (compared, underItsStop, overItsAim) = (0, 0, 0);

        for (var trial = 0; trial < 120; trial++)
        {
            // Half the stocks open far from the close before them one session in four, the session they are bought on among them.
            var gap = trial % 2 == 0 ? 0 : 0.2;

            (decimal, decimal, decimal, decimal)[] Tape() => [.. Wandering(from, 16, gap).Select(bar => ((decimal)bar.Open, (decimal)bar.High, (decimal)bar.Low, (decimal)bar.Close))];

            var tape = DayTape(Tape(), Tape());
            var buy = tape.Close[0][0];
            double[] Column(Func<Core.Sweep.SweepBar, decimal> price) => [.. tape.Series![0].Value.Bars.Select(bar => (double)price(bar))];
            var (opens, highs, lows, closes) = (Column(bar => bar.Open), Column(bar => bar.High), Column(bar => bar.Low), Column(bar => bar.Close));

            foreach (var half in new[] { false, true })
            {
                var aim = buy + 8;
                var sale = half ? new PlanSale(null, null, []) { HalfAt = aim } : new PlanSale(aim, null, []);

                foreach (var setting in StopSettings.Of(book: true))
                {
                    var exits = new StopExits(tape, half, setting, (_, _) => 1.5, session => session % 3 == 0);
                    var trade = DayBooks.Walk(tape, DayRebalance, HeavyweightExit.Drop, (2, 2), half, TakeProfitPlacing.Risk, exits.Step).Single(one => one.Name == 0);
                    var alone = StopsDuringTheDay.Walk(
                        opens, highs, lows, closes, 1, opens[1], true, buy - 4, sale, closes.Length, setting, new TrailReadings(_ => 2, session => session % 3 == 0, 1.5), default, null, new BookEnds(buy), buy);

                    // The tape's last close under its stop waits for an open the tape does not hold, which the book reads at that close.
                    if (alone is null && setting.Selling == StopSelling.NextOpen && trade.End == closes.Length - 1)
                    {
                        continue;
                    }

                    underItsStop += opens[1] <= buy - 4 ? 1 : 0;
                    overItsAim += opens[1] >= aim ? 1 : 0;
                    Assert.Equal(alone is null ? "held" : alone.Ended.ToString(CultureInfo.InvariantCulture), trade.End is { } end ? end.ToString(CultureInfo.InvariantCulture) : "held");

                    if (alone is not null)
                    {
                        var read = exits.Read(trade, new BookHolding(0, trade.End, 0, (_, _) => (closes[trade.End!.Value] - opens[1]) / buy, (_, _) => 0));

                        Assert.True(Math.Abs(((alone.Sold - opens[1]) / buy) - read.Return(0, trade.End!.Value)!.Value) < 1e-9, $"half {half}, {setting}: alone {alone} over {opens[1]} and {buy}, the book {trade} read {read.Return(0, trade.End.Value)}");
                        compared++;
                    }
                }

                var own = HeavyweightSweep.Walk(tape, DayRebalance, HeavyweightExit.Drop, stops: (2, 2), half: half, placing: TakeProfitPlacing.Risk);
                var handed = DayBooks.Walk(tape, DayRebalance, HeavyweightExit.Drop, (2, 2), half, TakeProfitPlacing.Risk, new StopExits(tape, half, StopSetting.AsToday, (_, _) => null, _ => null).Step);

                Assert.Equal(own.Select(one => (one.Name, one.Entry, one.End, one.Reason, one.HalfAt)), handed.Select(one => (one.Name, one.Entry, one.End, one.Reason, one.HalfAt)));
            }
        }

        Assert.True(compared > 10_000, $"{compared} holdings ended");
        Assert.True(underItsStop > 500 && overItsAim > 500, $"{underItsStop} bought at or under their stop, {overItsAim} at or over their take-profit");
    }

    // Half sells at an open over the take-profit and the day then falls to the stop: the rest sells at the stop that session, in the
    // book's own walk as in the trade walked alone.
    [Fact]
    public void ADayOpeningOverTheTakeProfitThatFallsToTheStopSellsHalfAtEach()
    {
        // Chosen at a close of 100 with typical moves of 2: the stop at 96 and the take-profit at 108.
        (decimal, decimal, decimal, decimal)[] bars = [(100, 101, 99, 100), (101, 102, 100, 101), (110, 111, 95, 97), (97, 98, 96.5m, 97)];
        var tape = DayTape(bars, bars);
        var setting = StopSetting.StopAlone with { TakeProfitDuringTheDay = true };
        var exits = new StopExits(tape, true, setting, (_, _) => null, _ => false);
        var trade = DayBooks.Walk(tape, DayRebalance, HeavyweightExit.Drop, (2, 2), true, TakeProfitPlacing.Risk, exits.Step).Single(one => one.Name == 0);
        var read = exits.Read(trade, new BookHolding(0, trade.End, 0, (_, _) => null, (_, _) => 0));
        var alone = StopsDuringTheDay.Walk(
            [100, 101, 110, 97], [101, 102, 111, 98], [99, 100, 95, 96.5], [100, 101, 97, 97], 1, 101, true, 96, new PlanSale(null, null, []) { HalfAt = 108 }, 4, setting, null, default, null, new BookEnds(100), 100);

        // Half at 110 and half at 96 is 103, two over the 101 it was bought at, on the 100 it was chosen at.
        Assert.Equal(new StopOutcome(103, 2, 2, PlanPoints.Stopped, true, false, false), alone);
        Assert.Equal(2, trade.End);
        Assert.Equal(0.02, read.Return(0, 2)!.Value, 9);
    }

    // Seventy-six settings for a rule and a hundred and fourteen for a book, today's own first, each read back from the words it is
    // stored in.
    [Fact]
    public void EachSettingStandsOnceAndReadsBackFromItsWords()
    {
        Assert.Equal((76, 114), (StopSettings.Of(book: false).Count, StopSettings.Of(book: true).Count));
        Assert.True(StopSettings.Of(book: true)[0].IsToday && StopSettings.Of(book: false)[0].IsToday);
        Assert.Equal(114, StopSettings.Of(book: true).Distinct().Count());
        Assert.All(StopSettings.Of(book: true), setting => Assert.Equal(setting, StopSettings.Read(StopSettings.Trail(setting), StopSettings.Starts(setting), StopSettings.Sells(setting), StopSettings.Takes(setting))));
        Assert.Equal((1.5, 3.0, 1.3, 25.0), (StopSettings.WidenedMoves, StopSettings.WidenedMost, StopSettings.HighBeta, StopSettings.RoughVix));
    }

    static StopHalfTest RankedHalf(bool book, params (StopSetting Setting, double Edge, int Calm)[] edges) =>
        new([.. StopSettings.Of(book).Select((setting, at) => edges.FirstOrDefault(one => one.Setting == setting) is { Setting: not null } held ? new StopLevel(at, setting, 10, held.Edge, 0, 0, held.Calm) : new StopLevel(at, setting, 0, null, 0, 0, 0))], null, 0, 0, 0);

    [Fact]
    public void AnEarlierHalfChoosesItsBestSettingAndARuleWithNoneTakesItsIndexsBestTogether()
    {
        var eight = Trailed(TrailWidth.PerCent, 8);
        var widened = Trailed(TrailWidth.Widened, StopSettings.WidenedMoves);
        var next = new StopSetting(null, StopSelling.NextOpen, false);

        // Today's own, the next open after a book's close and a widened trail that could not read the VIX choose nothing however they
        // rank; a widened trail that could read it everywhere does.
        Assert.Equal(eight, StopVariants.BestOf(RankedHalf(true, (StopSetting.AsToday, 0.9, 0), (next, 0.8, 0), (widened, 0.7, 2), (eight, 0.2, 0), (StopSetting.StopAlone, 0.1, 0))));
        Assert.Equal(widened, StopVariants.BestOf(RankedHalf(true, (widened, 0.7, 0), (eight, 0.2, 0))));
        Assert.Null(StopVariants.BestOf(null));
        Assert.Null(StopVariants.BestOf(RankedHalf(false, (StopSetting.AsToday, 0.9, 0))));

        // Two rules: 8% ranks first and third, the stop alone second and first, 3% third and second. The places from nought are 2, 1
        // and 3 together, so the stop alone is chosen; the first rule's 8% is ten times any other figure, 3.1 over the two against the
        // stop's 0.5, and weighs no more for it.
        var three = Trailed(TrailWidth.PerCent, 3);
        var first = RankedHalf(false, (eight, 3, 0), (StopSetting.StopAlone, 0.2, 0), (three, 0.1, 0));
        var second = RankedHalf(false, (eight, 0.1, 0), (StopSetting.StopAlone, 0.3, 0), (three, 0.2, 0));
        StopAccount[] accounts =
        [
            new("MID", "breakout", first, null, []), new("MID", "pullback", second, null, []), new("MID", "improving", null, RankedHalf(true, (three, 5, 0)), []),
            new("SML", "breakout", RankedHalf(false, (three, 1, 0)), null, []),
        ];

        Assert.Equal(eight, StopVariants.ChosenFor(accounts, "MID", "breakout"));
        Assert.Equal(StopSetting.StopAlone, StopVariants.ChosenFor(accounts, "MID", "improving"));
        Assert.Equal(StopSetting.StopAlone, StopVariants.ChosenFor(accounts, "MID", StopVariants.Picker));
        Assert.Equal(three, StopVariants.ChosenFor(accounts, "SML", StopVariants.Picker));
        Assert.Null(StopVariants.ChosenFor(accounts, "GSPC", StopVariants.Picker));

        // A rule whose earlier half was walked and holds only today's own setting chooses nothing itself, so it takes its index's, and
        // the sentence beside it says whose years chose it.
        StopAccount[] nothingToChoose = [.. accounts, new("MID", "drift", RankedHalf(false, (StopSetting.AsToday, 0.9, 0)), null, [])];

        Assert.Equal(StopSetting.StopAlone, StopVariants.ChosenFor(nothingToChoose, "MID", "drift"));
        Assert.Equal("Chosen by its index's rules together over 2005 to 2018.", StopsSaid.ChosenBy(nothingToChoose[^1]));
        Assert.Equal("Chosen by its own years 2005 to 2018.", StopsSaid.ChosenBy(accounts[0]));
        Assert.Equal("Chosen by its index's rules together over 2005 to 2018.", StopsSaid.ChosenBy(accounts[2]));
    }
}
