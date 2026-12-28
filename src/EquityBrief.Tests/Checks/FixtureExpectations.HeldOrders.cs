using System.Globalization;

using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Loop;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What an account did where the read before a buy kept it from one its strategy made, over prices set by hand: a price strategy's
// order under its plan, one in a range, and a book's order. Each case's days, prices and results are worked by hand from its bars.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: Each strategy runs on paper without the news check beside its account
public partial class FixtureExpectations
{
    static DateOnly Jan(int day) => new(2027, 1, day);

    static DateOnly Feb(int day) => new(2027, 2, day);

    // The trading days from the night of 4 January 2027, each session's open, low and close: 5 to 8 January, 11 to 15, then 19 to 22,
    // 25 to 29, and 1 February on.
    static PlanBars HeldBars(IEnumerable<(double Open, double Low, double Close)> sessions)
    {
        var bars = sessions.ToArray();

        return new(
            [.. Enumerable.Range(0, bars.Length).Select(step => OrderNewsDays.Step(OrderReadNight, step))],
            [.. bars.Select(bar => bar.Open)],
            [.. bars.Select(bar => bar.Low)],
            [.. bars.Select(bar => bar.Close)]);
    }

    // The same prices split two for one from a session: every one stored at half, and those before it traded at twice what is stored.
    static PlanBars SplitFrom(PlanBars bars, DateOnly from) => new(
        bars.Sessions,
        [.. bars.Opens.Select(price => price / 2)],
        [.. bars.Lows.Select(price => price / 2)],
        [.. bars.Closes.Select(price => price / 2)],
        [.. bars.Sessions.Select(session => session < from ? 2.0 : 1.0)]);

    static HeldDays HeldBut(params DateOnly[] clear) => new(Jan(5), clear.ToHashSet());

    // The same days with those its industry's news alone held it.
    static HeldDays ByItsIndustry(HeldDays held, params DateOnly[] days) => held with { ByItsIndustry = days.ToHashSet() };

    static (double Open, double Low, double Close)[] With((double Open, double Low, double Close)[] bars, int at, double open, double low, double close) =>
        [.. bars.Select((bar, on) => on == at ? (open, low, close) : bar)];

    static string? SaidOf(HeldStand? stand)
    {
        if (stand is null)
        {
            return null;
        }

        static string On(DateOnly? day) => Day(day!.Value)[5..];

        static string At(double? price) => price!.Value.ToString("0.00", CultureInfo.InvariantCulture);

        return string.Join("; ", new[]
        {
            stand.State + ", held " + On(stand.FirstHeld) + " to " + On(stand.LastHeld),
            stand.PlacedOn is null ? null : "placed again " + On(stand.PlacedOn) + " at " + At(stand.PlacedClose),
            stand.FilledOn is null ? null : "bought " + On(stand.FilledOn) + " at " + At(stand.Fill),
            stand.Places is null ? null : "stop " + At(stand.Places.Stop) + (stand.Places.TakeProfit is null ? string.Empty : ", take-profit " + At(stand.Places.TakeProfit)),
            stand.HalfSoldOn is null ? null : "half " + On(stand.HalfSoldOn),
            stand.Parts.Count == 0 ? null : "sold in parts " + string.Join(" and ", stand.Parts.Select(part => part.Sold.ToString(CultureInfo.InvariantCulture) + " by " + On(part.On) + " at " + AtTwo(part.Price))),
            stand.EndedOn is null ? null : "ended " + On(stand.EndedOn) + (stand.Sale is null ? string.Empty : " at " + At(stand.Sale) + " for " + stand.Result!.Value.ToString("0.0000", CultureInfo.InvariantCulture)),
            stand.Reason,
        }.OfType<string>());
    }

    // An order at $98.00 from a close of $100.00, good for five sessions, its stop $2.00 under the buy, its target $103.00, its result
    // read in the rule's own risk of $5.00. Its strategy buys it at $98.00 on 6 January and sells it at the open of the 12th.
    static readonly (double Open, double Low, double Close)[] WaitingWeek =
    [
        (100, 99.5, 100), (99.5, 99, 99.2), (98.5, 97.5, 98.4), (98.6, 97.8, 98.9), (98.7, 97.9, 101), (102, 100.5, 103.5), (103.2, 102.8, 103), (103, 102, 102.5),
    ];

    static HeldStand? OfThePlan(IEnumerable<(double Open, double Low, double Close)> bars, HeldDays held, DateOnly? replaced = null) =>
        HeldOrders.OfPlan(OrderAt(98), 100m, 95m, OrderReadNight, HeldBars(bars), held, replaced);

    [Fact]
    public void APriceStrategysOrderTheNewsHeldIsBoughtOnTheFirstClearDayItsPriceIsHadOrEndsWithWhyItNeverWas()
    {
        const string Sold = "sold, held 01-05 to 01-07; bought 01-08 at 98.00; ended 01-12 at 103.20 for 1.0400";

        (string Case, string? Said, HeldStand? Stand)[] cases =
        [
            ("clear on the day its price came", null, OfThePlan(WaitingWeek, HeldBut(Jan(6)))),
            ("bought before the check began", null, OfThePlan(WaitingWeek, new HeldDays(Jan(7), new HashSet<DateOnly>()))),
            ("clear two days later", Sold, OfThePlan(WaitingWeek, HeldBut(Jan(8)))),
            ("its first morning clear too", "sold, held 01-06 to 01-07; bought 01-08 at 98.00; ended 01-12 at 103.20 for 1.0400", OfThePlan(WaitingWeek, HeldBut(Jan(5), Jan(8)))),
            ("read on the night it bought", "bought, held 01-05 to 01-07; bought 01-08 at 98.00", OfThePlan(WaitingWeek.Take(5), HeldBut(Jan(8)))),
            ("read on the night before", "waiting, held 01-05 to 01-07", OfThePlan(WaitingWeek.Take(4), HeldBut(Jan(8)))),
            ("opened under its price", "sold, held 01-05 to 01-07; bought 01-08 at 97.40; ended 01-12 at 103.20 for 1.1600", OfThePlan(With(WaitingWeek, 4, 97.4, 97, 101), HeldBut(Jan(8)))),
            ("held to its last day", "ended, held 01-05 to 01-11; ended 01-11; held back by the news to its last day", OfThePlan(WaitingWeek, HeldBut())),
            ("clear with its price gone", "ended, held 01-05 to 01-07; ended 01-11; held back by the news to 7 Jan, and its price did not come again", OfThePlan(With(WaitingWeek, 4, 98.9, 98.2, 101), HeldBut(Jan(8), Jan(11)))),
            ("at its stop while held", "ended, held 01-05 to 01-07; ended 01-07; held back by the news when it fell to its stop on 7 Jan", OfThePlan(With(WaitingWeek, 3, 97, 96, 96.5), HeldBut(Jan(8)))),
            ("a cent over its stop", Sold, OfThePlan(With(WaitingWeek, 3, 97, 96.01, 96.5), HeldBut(Jan(8)))),
            ("sold by its strategy first", "ended, held 01-05 to 01-07; ended 01-08; held back by the news, and the strategy had sold it by 8 Jan", OfThePlan(With(WaitingWeek, 3, 99, 97.8, 103.5), HeldBut(Jan(8)))),
            ("its revision replaced first", "ended, held 01-05 to 01-07; ended 01-08; cancelled: its revision was replaced on 8 Jan", OfThePlan(WaitingWeek, HeldBut(Jan(8)), Jan(8))),
        ];

        Assert.Equal(cases.Select(one => (one.Case, one.Said)), cases.Select(one => (one.Case, SaidOf(one.Stand))));

        // Held by its industry's news alone it ends on a close under its stop and on nothing less, and on a day its own company's news
        // holds it too, on any trade at that stop.
        const string Closed = "ended, held 01-05 to 01-07; ended 01-07; closed below its stop while held back by the news";

        (string Case, string? Said, HeldStand? Stand)[] industrys =
        [
            ("under its stop and back over it by the close", Sold, OfThePlan(With(WaitingWeek, 3, 97, 95, 96.5), ByItsIndustry(HeldBut(Jan(8)), Jan(5), Jan(6), Jan(7)))),
            ("a close at its stop", Sold, OfThePlan(With(WaitingWeek, 3, 97, 95, 96), ByItsIndustry(HeldBut(Jan(8)), Jan(5), Jan(6), Jan(7)))),
            ("a close a cent under it", Closed, OfThePlan(With(WaitingWeek, 3, 97, 95, 95.99), ByItsIndustry(HeldBut(Jan(8)), Jan(5), Jan(6), Jan(7)))),
            ("a close under it on the day its strategy had sold at the open", Closed, OfThePlan(With(With(WaitingWeek, 2, 98.5, 97.5, 103.5), 3, 97, 95, 95.99), ByItsIndustry(HeldBut(Jan(8)), Jan(5), Jan(6), Jan(7)))),
            ("its strategy had sold at the open and it closed over it", "ended, held 01-05 to 01-07; ended 01-07; held back by the news, and the strategy had sold it by 7 Jan", OfThePlan(With(With(WaitingWeek, 2, 98.5, 97.5, 103.5), 3, 97, 95, 96), ByItsIndustry(HeldBut(Jan(8)), Jan(5), Jan(6), Jan(7)))),
            ("its company's news too that day", "ended, held 01-05 to 01-07; ended 01-07; held back by the news when it fell to its stop on 7 Jan", OfThePlan(With(WaitingWeek, 3, 97, 95, 96.5), ByItsIndustry(HeldBut(Jan(8)), Jan(5), Jan(6)))),
            ("clear by then", null, OfThePlan(With(WaitingWeek, 3, 97, 95, 95.99), ByItsIndustry(HeldBut(Jan(5), Jan(6))))),
        ];

        Assert.Equal(industrys.Select(one => (one.Case, one.Said)), industrys.Select(one => (one.Case, SaidOf(one.Stand))));

        // A split since the night moves no price of the order's.
        foreach (var (bars, said) in new[] { (WaitingWeek, Sold), (With(WaitingWeek, 3, 97, 96, 96.5), "ended, held 01-05 to 01-07; ended 01-07; held back by the news when it fell to its stop on 7 Jan") })
        {
            Assert.Equal(said, SaidOf(HeldOrders.OfPlan(OrderAt(98), 100m, 95m, OrderReadNight, SplitFrom(HeldBars(bars), Jan(8)), HeldBut(Jan(8)), null)));
        }
    }

    // An order in a range of $98.00 to $100.50, good for two sessions, its stop and target as the one above: bought by its strategy at
    // the open of $100.20 on 5 January. Its account's floor is read on the first open it could buy at.
    [Fact]
    public void AnOrderInARangeTheNewsHeldReadsItsFloorAndItsCeilingOnTheMorningItCouldBuy()
    {
        (double Open, double Low, double Close)[] bars = [(100, 99.5, 100), (100.2, 99.8, 100.4), (100.9, 100.4, 101), (101, 100.6, 103.5), (103.2, 102.8, 103)];
        var order = OrderAt(null) with { Entry = PlanPoints.NextOpen, Window = 2, Range = new BuyRange(100.5, 98) };

        string? Said(IEnumerable<(double Open, double Low, double Close)> sessions, HeldDays held) => SaidOf(HeldOrders.OfPlan(order, 100m, 95m, OrderReadNight, HeldBars(sessions), held, null));

        Assert.Null(Said(bars, HeldBut(Jan(5))));
        Assert.Equal("sold, held 01-05 to 01-05; bought 01-06 at 100.50; ended 01-08 at 103.20 for 0.5400", Said(bars, HeldBut(Jan(6))));
        Assert.Equal("ended, held 01-05 to 01-05; ended 01-06; not bought: opened below its range", Said(With(bars, 2, 97.9, 97.5, 99), HeldBut(Jan(6))));
        Assert.Equal("ended, held 01-05 to 01-05; ended 01-06; held back by the news to 5 Jan, and its price did not come again", Said(With(bars, 2, 101, 100.6, 101.2), HeldBut(Jan(6))));
        Assert.Equal("ended, held 01-05 to 01-06; ended 01-06; held back by the news to its last day", Said(bars, HeldBut()));
    }

    // The same order read elsewhere: a live rule's first nights place it again at its ceiling, the side of its range that kept it from
    // buying is read on its night's shares over a split, no card gives it the odds of an order waiting for a price, and one whose first
    // morning the news held says so on its second.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    [Fact]
    public void AnOrderInARangeIsReadAtTheMostItPaysAndNeverAsOneWaitingForAPrice()
    {
        var range = new BuyRange(100.5, 98);
        var order = OrderAt(null) with { Entry = PlanPoints.NextOpen, Window = 2, Range = range };

        Assert.Null(MatchCheck.Differs("DRI", 100m, order, order));
        Assert.Equal("DRI's buy stored 100.50 and placed again 101.00", MatchCheck.Differs("DRI", 100m, order, order with { Range = new BuyRange(101, 98) }));

        Assert.Equal(
            [null, BuyRanges.Below],
            new[] { 100.2, 97.9 }.Select(open => TradeFiller.SideOf(SplitFrom(HeldBars([(100, 99.5, 100), (open, open - 0.5, open)]), Jan(5)), OrderReadNight, range)));

        var waiting = new Web.Marks.WaitingOrderView(DriftRule.Name, "DRI", OrderReadNight, 100.5m, OrderSecondDay, LastClose: 100m) { Typical = 1, Range = range };
        var none = new Dictionary<string, IReadOnlyList<FillOddsCell>>(StringComparer.Ordinal);

        Assert.Equal([true, false], new[] { waiting, waiting with { Range = null } }.Select(one => Api.Reading.PlanScreen.WithOdds(one, OrderReadNight, none).Odds is null));

        var unread = new OrderNewsBook(OrderReadDay, binds: true, toCome: false, new Dictionary<(string, string, string, DateOnly), OrderDayNews>());
        var mornings = new Api.Reading.NightNews(OrderNewsBook.None(OrderSecondDay), unread);
        var status = new OrderStatus("MID", StrategyNames.Of(DriftRule.Name), "DRI", OrderReadNight, OrderStatus.Waiting) { Family = DriftRule.Name, LastDay = OrderSecondDay };

        Assert.Equal([true, false], new[] { waiting, waiting with { Range = null } }.Select(one => mornings.On(one with { Status = status }).HeldFirst));
    }

    // A book's order at a close of $100.00: its range $1.00 over the close and $4.00 under it, its stop $6.00 under and its take-profit
    // $9.00 over what the book reads them from, the price paid or, for the sector heavyweights, the close it was placed at. Its strategy
    // buys it at the open of $100.40 on 5 January.
    static readonly (double Open, double Low, double Close)[] BookWeek =
    [
        (100, 99, 100), (100.4, 99, 100.8), (101.5, 100.9, 102), (102, 101, 103), (104, 103, 105), (108, 107, 110.5), (110, 109, 100.9),
    ];

    static HeldStand? OfTheBook(
        IEnumerable<(double Open, double Low, double Close)> sessions, HeldDays held, DateOnly? sold = null, string family = QualityRule.Name, bool half = false,
        Func<DateOnly, DateOnly, (DateOnly On, string Why)?>? sells = null, DateOnly[]? placed = null, DateOnly? bought = null, DateOnly? split = null)
    {
        var bars = split is { } from ? SplitFrom(HeldBars(sessions), from) : HeldBars(sessions);

        double Close(DateOnly on) => sessions.ElementAt(bars.IndexOf(on)).Close;

        return HeldOrders.OfBook(
            new BookOrder(
                family,
                placed ?? [OrderReadNight],
                on => new BuyRange(Close(on) + 1, Close(on) - 4),
                (on, paid) => (family == HeavyweightRule.Name ? Close(on) : paid) is var read ? new BookPlaces(read - 6, read + 9, half) : null!,
                sells ?? ((_, _) => null)),
            bought ?? Jan(5),
            sold,
            bars,
            held);
    }

    [Fact]
    public void ABooksOrderTheNewsHeldBuysInItsRangeOnItsSecondMorningOrEndsWithWhyItNeverDid()
    {
        const string Bought = "bought, held 01-05 to 01-05; bought 01-06 at 101.00; stop 95.00, take-profit 110.00";

        (string Case, string? Said, HeldStand? Stand)[] cases =
        [
            ("clear on its first morning", null, OfTheBook(BookWeek, HeldBut(Jan(5)))),
            ("back to its ceiling on its second", Bought, OfTheBook(BookWeek.Take(5), HeldBut(Jan(6)))),
            ("opened inside its range", "bought, held 01-05 to 01-05; bought 01-06 at 100.20; stop 94.20, take-profit 109.20", OfTheBook(With(BookWeek, 2, 100.2, 99.9, 102).Take(5), HeldBut(Jan(6)))),
            ("opened under its floor", "ended, held 01-05 to 01-05; ended 01-06; not bought: opened below its range", OfTheBook(With(BookWeek, 2, 95.9, 95.5, 97), HeldBut(Jan(6)))),
            ("above its range all day", "ended, held 01-05 to 01-05; ended 01-06; not bought: opened above its range", OfTheBook(With(BookWeek, 2, 101.5, 101.1, 102), HeldBut(Jan(6)))),
            ("held on both", "ended, held 01-05 to 01-06; ended 01-06; held back by the news on both its mornings", OfTheBook(BookWeek, HeldBut())),
            ("held on its second alone", "ended, held 01-06 to 01-06; ended 01-06; held back by the news to its last day", OfTheBook(With(BookWeek, 1, 101.5, 101.2, 101.8), HeldBut(Jan(5)), bought: Jan(6))),
            ("read on its first night", "waiting, held 01-05 to 01-05", OfTheBook(BookWeek.Take(2), HeldBut(Jan(6)))),
            ("at its stop while held", "ended, held 01-05 to 01-05; ended 01-05; held back by the news when it fell to its stop on 5 Jan", OfTheBook(With(BookWeek, 1, 100.4, 95, 100.8), HeldBut(Jan(6)))),
            ("a cent over its stop", Bought, OfTheBook(With(BookWeek, 1, 100.4, 95.01, 100.8).Take(5), HeldBut(Jan(6)))),
            ("at its stop and back over it, held by its industry", Bought, OfTheBook(With(BookWeek, 1, 100.4, 95, 100.8).Take(5), ByItsIndustry(HeldBut(Jan(6)), Jan(5)))),
            ("a close under its stop, held by its industry", "ended, held 01-05 to 01-05; ended 01-05; closed below its stop while held back by the news", OfTheBook(With(BookWeek, 1, 100.4, 94, 94.99), ByItsIndustry(HeldBut(Jan(6)), Jan(5)))),
            ("sold by its strategy that night", "ended, held 01-05 to 01-05; ended 01-05; held back by the news, and the strategy had sold it by 5 Jan", OfTheBook(BookWeek, HeldBut(Jan(6)), sold: Jan(5))),
            ("split since", Bought, OfTheBook(BookWeek.Take(5), HeldBut(Jan(6)), split: Jan(7))),
        ];

        Assert.Equal(cases.Select(one => (one.Case, one.Said)), cases.Select(one => (one.Case, SaidOf(one.Stand))));
    }

    // Held on both its mornings, the order is placed again at the reshuffle of 1 February its strategy's own copy stands through, from
    // that night's close of $104.00, and its two mornings are the 2nd and the 3rd. No morning between the two orders is one it was held.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    [Fact]
    public void ABooksOrderHeldOnBothItsMorningsIsPlacedAgainAtItsNextReshuffleFromThatNightsClose()
    {
        (double Open, double Low, double Close)[] bars = [.. Enumerable.Repeat((100.0, 99.0, 100.0), 19), (103, 102, 104), (104.5, 104.1, 104.8), (105.2, 104.9, 106)];
        DateOnly[] placed = [OrderReadNight, Feb(1)];

        string? Said(IEnumerable<(double Open, double Low, double Close)> sessions, params DateOnly[] clear) => SaidOf(OfTheBook(sessions, HeldBut(clear), placed: placed));

        Assert.Equal([Feb(1), Feb(2), Feb(3)], HeldBars(bars).Sessions[^3..]);
        Assert.Equal("ended, held 01-05 to 01-06; ended 01-06; held back by the news on both its mornings", Said(bars.Take(19), Feb(2)));
        Assert.Equal("waiting, held 01-05 to 01-06; placed again 02-01 at 104.00", Said(bars.Take(20), Feb(2)));
        Assert.Equal("bought, held 01-05 to 01-06; placed again 02-01 at 104.00; bought 02-02 at 104.50; stop 98.50, take-profit 113.50", Said(bars, Feb(2)));
        Assert.Equal("bought, held 01-05 to 02-02; placed again 02-01 at 104.00; bought 02-03 at 105.00; stop 99.00, take-profit 114.00", Said(bars, Feb(3)));
        Assert.Equal("ended, held 01-05 to 02-03; placed again 02-01 at 104.00; ended 02-03; held back by the news on both its mornings", Said(bars));

        // Bought on its second morning of January, it is placed at no later reshuffle.
        Assert.StartsWith("bought, held 01-05 to 01-05; bought 01-06 at 100.00;", Said(bars, Jan(6), Feb(2)), StringComparison.Ordinal);
    }

    // A copy the account bought at $101.00 on 6 January sells by its own prices and by its strategy's other reasons, its result over the
    // close of $100.00 it was chosen at. With half sold at the take-profit it is the mean of the two halves, the stop moved to the buy or,
    // for the sector heavyweights, to the close it was chosen at: (110 / 101 - 1) / 2 + (100.90 - 101) / 100 / 2 = 0.0441, and
    // (109 - 101) / 100 / 2 + (99.90 - 101) / 100 / 2 = 0.0345.
    [Fact]
    public void ABooksCopyItsAccountBoughtLaterSellsByItsOwnPricesAndByItsStrategysOtherReasons()
    {
        const string Bought = "held 01-05 to 01-05; bought 01-06 at 101.00; ";

        (DateOnly On, string Why)? NoLonger(DateOnly day, DateOnly bought) => day == Jan(11) ? (day, "no longer qualifies") : null;

        (DateOnly On, string Why)? Left(DateOnly day, DateOnly bought) => day == Jan(8) ? (Jan(7), "left the index") : null;

        (string Case, string Said, HeldStand? Stand)[] cases =
        [
            ("took profit", "sold, " + Bought + "stop 95.00, take-profit 110.00; ended 01-11 at 110.50 for 0.0950; took profit", OfTheBook(BookWeek, HeldBut(Jan(6)))),
            ("a cent under its stop", "sold, " + Bought + "stop 95.00, take-profit 110.00; ended 01-08 at 94.99 for -0.0601; a close under its stop", OfTheBook(With(BookWeek, 4, 104, 94, 94.99), HeldBut(Jan(6)))),
            ("at its stop", "bought, " + Bought + "stop 95.00, take-profit 110.00", OfTheBook(With(BookWeek, 4, 104, 94, 95).Take(5), HeldBut(Jan(6)))),
            ("half, then the buy", "sold, " + Bought + "stop 95.00, take-profit 110.00; half 01-11; ended 01-12 at 100.90 for 0.0441; a close under its stop", OfTheBook(BookWeek, HeldBut(Jan(6)), half: true)),
            ("half, still held", "bought, " + Bought + "stop 95.00, take-profit 110.00; half 01-11", OfTheBook(BookWeek.Take(6), HeldBut(Jan(6)), half: true)),
            ("a heavyweight's half, then its close", "sold, " + Bought + "stop 94.00, take-profit 109.00; half 01-11; ended 01-12 at 99.90 for 0.0345; a close under its stop", OfTheBook(With(BookWeek, 6, 110, 99, 99.9), HeldBut(Jan(6)), family: HeavyweightRule.Name, half: true)),
            ("a heavyweight at the close it was chosen at", "bought, " + Bought + "stop 94.00, take-profit 109.00; half 01-11", OfTheBook(With(BookWeek, 6, 110, 99, 100), HeldBut(Jan(6)), family: HeavyweightRule.Name, half: true)),
            ("its strategy's reason first", "sold, " + Bought + "stop 95.00, take-profit 110.00; ended 01-11 at 110.50 for 0.0950; no longer qualifies", OfTheBook(BookWeek, HeldBut(Jan(6)), sells: NoLonger)),
            ("a heavyweight's price first", "sold, " + Bought + "stop 94.00, take-profit 109.00; ended 01-11 at 110.50 for 0.0950; took profit", OfTheBook(BookWeek, HeldBut(Jan(6)), family: HeavyweightRule.Name, sells: NoLonger)),
            ("left the index", "sold, " + Bought + "stop 95.00, take-profit 110.00; ended 01-07 at 103.00 for 0.0200; left the index", OfTheBook(BookWeek, HeldBut(Jan(6)), sells: Left)),
            ("split since", "sold, " + Bought + "stop 95.00, take-profit 110.00; ended 01-11 at 110.50 for 0.0950; took profit", OfTheBook(BookWeek, HeldBut(Jan(6)), split: Jan(8))),
        ];

        Assert.Equal(cases.Select(one => (one.Case, one.Said)), cases.Select(one => (one.Case, SaidOf(one.Stand)!)));
    }

    // Each of the held order's words as the list of orders to remove says it.
    [Theory]
    [InlineData("held back by the news to its last day", "The news kept it from buying to its last day, so nothing was bought.")]
    [InlineData("held back by the news on both its mornings", "The news kept it from buying on both its mornings, so nothing was bought.")]
    [InlineData("held back by the news to 7 Jan, and its price did not come again", "The news kept it from buying to 7 Jan, and its price did not come again, so nothing was bought.")]
    [InlineData("held back by the news when it fell to its stop on 7 Jan", "It fell to its stop on 7 Jan while the news kept it from buying, so nothing was bought.")]
    [InlineData("closed below its stop while held back by the news", "Closed below its stop while held back by the news.")]
    [InlineData("held back by the news, and the strategy had sold it by 8 Jan", "The news kept it from buying, and its strategy had sold the stock by 8 Jan, so nothing was bought.")]
    public void AHeldOrdersWordsAreSaidAsASentenceInTheListOfOrdersToRemove(string why, string sentence)
    {
        Assert.True(HeldWords.Is(why));
        Assert.Equal(sentence, HeldWords.Sentence(why));
    }
}
