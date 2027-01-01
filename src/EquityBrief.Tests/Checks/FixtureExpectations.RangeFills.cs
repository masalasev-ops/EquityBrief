using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Paper;

using Microsoft.Data.Sqlite;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The six accounts of Quality at a fair price and Fundamentals over orders whose stock opens inside the price range they state, over
// it and under it. Each order stands at a close of $100.00 with a typical daily move of $2.00, so it buys from $96.00 to $101.00;
// each rule's own record buys at the first open whatever it is, and stays as it was written.
// see: Quality at a fair price and Fundamentals buy only in the range their pages state
public partial class FixtureExpectations
{
    static IEnumerable<NewsOrder> RangedOrders => NewsOrders.Where(order => order.Family is QualityRule.Name or ImprovingRule.Name);

    // A day's prices of those six, the same for each or each its own. On the 5th each rule's own record buys at that open.
    static void SixTraded(TemporaryStore store, DateOnly day, (decimal Open, decimal Low, decimal Close) prices) => SixTraded(store, day, _ => prices);

    static void SixTraded(TemporaryStore store, DateOnly day, Func<NewsOrder, (decimal Open, decimal Low, decimal Close)> prices) =>
        store.Execute(string.Join("\n", RangedOrders.SelectMany(order =>
        {
            var (open, low, close) = prices(order);

            return (string[])
            [
                $"UPDATE bar SET open = '{AtTwo(open)}', high = '{AtTwo(Math.Max(open, close))}', low = '{AtTwo(low)}', close = '{AtTwo(close)}', raw_close = '{AtTwo(close)}' WHERE session_date = '{Day(day)}' AND ticker = '{order.Ticker}';",
                .. day == OrderReadDay ? new[] { "improving_trade", "quality_holding" }.Select(table => $"UPDATE {table} SET fill = '{AtTwo(open)}' WHERE ticker = '{order.Ticker}';") : [],
            ];
        })));

    static async Task<AccountFillOutcome> FifthOf(TemporaryStore store, (decimal Open, decimal Low, decimal Close) prices)
    {
        AllBoughtOnTheFifth(store);
        SixTraded(store, OrderReadDay, prices);
        await FillsOf(store, OrderReadDay);

        return await AccountsOf(store, OrderReadDay);
    }

    static async Task<AccountFillOutcome> SixthOf(TemporaryStore store, (decimal Open, decimal Low, decimal Close) prices)
    {
        TradedAt(store, OrderSecondDay, 48.50m, 100m);
        SixTraded(store, OrderSecondDay, prices);
        await FillsOf(store, OrderSecondDay);

        return await AccountsOf(store, OrderSecondDay);
    }

    static string[] OfTheSix(string said) => OfTheSix(_ => said);

    static string[] OfTheSix(Func<NewsOrder, string> said) => [.. RangedOrders.Select(order => order.Ticker + " " + said(order)).Order(StringComparer.Ordinal)];

    static async Task<string[]> SixOn(TemporaryStore store, DateOnly night, bool without = false) =>
        [.. (await AccountsOn(store, night, without)).Said.Where(said => RangedOrders.Any(order => said.StartsWith(order.Ticker + " ", StringComparison.Ordinal)))];

    // The walk an account's order takes beside the live books' own fill of a range, over every open and low of its two mornings.
    [Fact]
    public void AnOrderWalkedInItsRangeIsBoughtOnTheDayAndAtThePriceTheRangesOwnFillGives()
    {
        double[] opens = [95.99, 96, 98, 100.99, 101, 101.01, 103];
        double[] falls = [0, 0.5, 2, 8];
        var range = new BuyRange(101, 96);
        var order = new BookOrder(QualityRule.Name, [OrderReadNight], _ => range, (_, paid) => new BookPlaces(paid - 6, paid + 9, false), (_, _) => null);
        var stands = new List<string>();

        foreach (var (first, fell) in opens.SelectMany(open => falls.Select(fall => (open, fall))))
        {
            foreach (var (second, later) in opens.SelectMany(open => falls.Select(fall => (open, fall))))
            {
                var whole = HeldBars([(100, 99, 100), (first, first - fell, 100), (second, second - later, 100)]);

                foreach (var bars in new[] { whole, HeldBars([(100, 99, 100), (first, first - fell, 100)]) })
                {
                    var own = BuyRanges.FillOf(bars.Opens, bars.Lows, 0, range);
                    var stand = HeldOrders.InItsRange(order, null, bars)!;
                    (string, DateOnly?, double?, string?) expected =
                        own.Fill is { } filled ? (HeldFill.Bought, bars.Sessions[filled.Bar], filled.Price, null)
                        : own.NotBought is { } side ? (HeldFill.Ended, null, null, BuyRanges.NotBoughtWords(side))
                        : (HeldFill.Waiting, null, null, null);

                    Assert.Equal(expected, (stand.State, stand.FilledOn, stand.Fill, stand.Reason));
                    Assert.Equal((HeldFill.NeverHeld, HeldFill.NeverHeld), (stand.FirstHeld, stand.LastHeld));
                    Assert.Equal(own.Fill is not { Bar: 1 } at || at.Price != first, HeldOrders.OpenedOutside(order, bars));
                    stands.Add(stand.State + " " + stand.FilledOn + " " + stand.Reason);
                }
            }
        }

        // Every way it can go is among them: waiting, bought on either morning, and refused on either side.
        Assert.Equal(5, stands.Distinct().Count());
    }

    static readonly (decimal Open, decimal Low, decimal Close) OverAllDay = (102.00m, 101.20m, 101.60m);

    // Each case over all six accounts at once: the 5th's prices and the 6th's, what each account did on each evening, and how many of
    // the six stand apart from their rule's own record.
    [Fact]
    public async Task EachAccountOfTheTwoStrategiesBuysInsideTheRangeItsOrderStatesOrBuysNothing()
    {
        (string Case, (decimal, decimal, decimal) First, (decimal, decimal, decimal) Second, string Fifth, string Sixth, int Apart)[] cases =
        [
            ("opens inside it", (100.50m, 100.00m, 100.60m), (100.60m, 100.20m, 100.40m), "bought, 01-05 at 100.50", "bought, 01-05 at 100.50", 0),
            ("opens at its top", (101.00m, 100.90m, 101.50m), (101.50m, 101.20m, 101.60m), "bought, 01-05 at 101.00", "bought, 01-05 at 101.00", 0),
            ("opens at its floor", (96.00m, 95.50m, 97.00m), (97.00m, 96.50m, 97.50m), "bought, 01-05 at 96.00", "bought, 01-05 at 96.00", 0),
            ("opens over it and comes back that day", (102.00m, 100.80m, 101.50m), (101.50m, 101.20m, 101.60m), "bought, 01-05 at 101.00", "bought, 01-05 at 101.00", 6),
            ("opens over it and inside it the next day", OverAllDay, (100.90m, 100.50m, 101.10m), "waiting", "bought, 01-06 at 100.90", 6),
            ("opens over it and comes back the next day", OverAllDay, (101.80m, 100.70m, 101.40m), "waiting", "bought, 01-06 at 101.00", 6),
            ("opens over it and far under it the next day", OverAllDay, (95.50m, 95.00m, 96.20m), "waiting", "bought, 01-06 at 95.50", 6),
            ("never comes back to it", OverAllDay, (101.80m, 101.10m, 101.40m), "waiting", "not-bought, not bought: opened above its range", 6),
            ("opens under its floor", (95.90m, 95.50m, 96.50m), (96.50m, 96.10m, 97.00m), "not-bought, not bought: opened below its range", "not-bought, not bought: opened below its range", 6),
        ];

        foreach (var (name, first, second, fifth, sixth, apart) in cases)
        {
            using var store = await TradedOrderStore();

            var before = await FifthOf(store, first);

            var stands = fifth.StartsWith(HeldFill.Bought, StringComparison.Ordinal) ? HeldFill.Bought : fifth == "waiting" ? HeldFill.Waiting : HeldFill.Ended;

            Assert.Equal((name, apart, apart), (name, before.Outside, before.Ranged.Count));
            Assert.Equal(
                (name, "no morning's read stops a buy yet" + (apart == 0 ? ", so every account bought what its strategy did" : $"; 6 order(s) of Quality and Fundamentals opened outside the range they state, 6 row(s) written: 6 {stands}")),
                (name, before.Detail));
            Assert.Equal((name, string.Join('\n', OfTheSix(fifth))), (name, string.Join('\n', await SixOn(store, OrderReadDay))));

            var evening = await AccountsOn(store, OrderReadDay);
            var after = await SixthOf(store, second);

            Assert.Equal((name, string.Join('\n', OfTheSix(sixth))), (name, string.Join('\n', await SixOn(store, OrderSecondDay))));

            // An order moves on once, and a night run again writes nothing.
            Assert.Equal((name, apart, fifth == "waiting" ? apart : 0), (name, after.Outside, after.Ranged.Count));
            Assert.Equal((name, apart, 0), await AccountsOf(store, OrderSecondDay, "again") is var again ? (name, again.Outside, again.Ranged.Count) : default);

            // The 5th reads as it did that evening, and the account kept without the news check buys in the range as the account does.
            Assert.Equal(evening.Whole, (await AccountsOn(store, OrderReadDay)).Whole);
            Assert.Equal((await AccountsOn(store, OrderSecondDay)).Whole, (await AccountsOn(store, OrderSecondDay, without: true)).Whole);

            // Each rule's own record stands as its step wrote it, and no other strategy's account is moved.
            Assert.Equal([AtTwo(first.Item1)], Query(store, "SELECT DISTINCT fill FROM quality_holding UNION SELECT DISTINCT fill FROM improving_trade;"));
            Assert.Equal(
                NewsOrders.Except(RangedOrders).Select(order => order.Ticker + (order.Monthly ? " bought, 01-05 at 100.00" : " bought, 01-05 at 49.00")).Order(StringComparer.Ordinal),
                (await AccountsOn(store, OrderSecondDay)).Said.Except(OfTheSix(sixth)));
        }
    }

    // What the two readers a page asks say of one of the six: its account's row, and its strategy's own for a card.
    static async Task<(PaperRow Row, string Card)> OfOneOfTheSix(TemporaryStore store, NewsOrder order, DateOnly night)
    {
        static string Said(DateOnly? bought, decimal? fill, double? gap, double? benchGap, DateOnly? ended, string? why, decimal? stop, decimal? takes) =>
            FormattableString.Invariant($"{bought:MM-dd} at {fill:0.00}, gap {gap:0.0000} beside {benchGap:0.0000}, ended {ended:MM-dd} {why}, stop {stop:0.00}, take-profit {takes:0.00}");

        var reads = new PaperReads(store.DatabaseFile);
        var account = Assert.Single(await reads.PaperRowsAsync(order.Index, night), row => row.Ticker == order.Ticker && row.Account == LiveRuleOf(order));

        if (order.Family == ImprovingRule.Name)
        {
            var row = Assert.Single(await reads.ImprovingTradesAsync(order.Index, night, LiveRuleOf(order)));

            return (account, Said(row.BoughtOn, row.Fill, row.Gap, row.BenchGap, row.EndedOn, row.EndReason, row.Stop, row.TakeProfit));
        }

        var held = Assert.Single(await reads.QualityHoldingsAsync(order.Index, night, night, LiveRuleOf(order)));

        return (account, Said(held.BoughtOn, held.Fill, held.Gap, held.BenchGap, held.EndedOn, held.EndReason, held.Stop, held.TakeProfit)
            + FormattableString.Invariant($"; {held.Result:0.0000} beside {held.Benchmark:0.0000} less {held.Cost:0.00}: {held.Edge:0.00}"));
    }

    // Bought at the $101.00 at the top of the range on the 5th, and at the $100.90 the 6th opened at. Each holds the stop and the
    // take-profit its own price places, and on the 7th closes at $80.00. Quality is sold there: a result of (80 - 101) / 100, a cent of
    // the close better than its rule's own (80 - 102) / 100. Fundamentals holds it that night and sells at the $78.00 of the 8th's open:
    // (78 - 101) / 100. Sold on its rule's own days each is compared as that record is, its lead of 20.1 points behind a point better for
    // the first and a point worse for the second, and its card keeps the 1% the other stocks opened over their own closes; bought on
    // another day it is compared with no other stock, and says why.
    // see: Fundamentals sells at the next open after the close that decides it
    [Fact]
    public async Task ATradeBoughtInItsRangeSellsByThePricesItsOwnBuyPlacesAndIsComparedOnlyOnItsRulesOwnDays()
    {
        foreach (var later in new[] { false, true })
        {
            using var store = await TradedOrderStore();
            var paid = later ? 100.90m : 101.00m;

            await FifthOf(store, later ? OverAllDay : (102.00m, 100.80m, 101.50m));
            await SixthOf(store, (100.90m, 100.50m, 101.10m));

            var holding = await AccountsOn(store, OrderSecondDay);

            foreach (var order in RangedOrders)
            {
                var (stop, takes, _) = ExitsOfTheLaterBuy[order.Ticker];

                Assert.Equal((order.Ticker, stop + paid - 100.50m, takes + paid - 100.50m), (order.Ticker, holding.Trades[order.Ticker].ExitStop!.Value, holding.Trades[order.Ticker].Target!.Value));
            }

            TradedAt(store, OrderThirdDay, 40m, 80m);
            store.Execute(string.Join("\n", new[] { "improving_trade", "quality_holding" }.Select(table =>
                $"UPDATE {table} SET gap = 0.02, bench_gap = 0.01, ended_on = '2027-01-07', sale = '80.00', end_reason = 'a close under its stop', result = -0.22, benchmark = -0.02, cost = 0.1, edge = -20.1;")));
            await FillsOf(store, OrderThirdDay);
            await AccountsOf(store, OrderThirdDay);

            var evening = await SixOn(store, OrderThirdDay);
            var boughtAt = FormattableString.Invariant($"{(later ? "01-06" : "01-05")} at {paid:0.00}");

            Assert.Equal(OfTheSix(order => order.Family == ImprovingRule.Name ? "bought, " + boughtAt : "sold, " + boughtAt + ", sold 01-07 at 80.00"), evening);

            TradedAt(store, OrderFourthDay, 40m, 78m);
            await FillsOf(store, OrderFourthDay);
            await AccountsOf(store, OrderFourthDay);
            Assert.Equal(evening, await SixOn(store, OrderThirdDay));

            foreach (var order in RangedOrders)
            {
                var atTheOpen = order.Family == ImprovingRule.Name;
                var sold = atTheOpen ? OrderFourthDay : OrderThirdDay;
                var (row, card) = await OfOneOfTheSix(store, order, sold);
                var (stop, takes, half) = ExitsOfTheLaterBuy[order.Ticker];
                var made = (atTheOpen, later) switch
                {
                    (true, true) => "-0.2290 beside none",
                    (true, false) => "-0.2300 beside -0.2110",
                    (false, true) => "-0.2090 beside none",
                    _ => "-0.2100 beside -0.1910",
                };

                Assert.Equal(
                    (order.Ticker, later ? OrderSecondDay : OrderReadDay, paid, sold, made, later ? Uncompared.InItsRange : null),
                    (row.Ticker, row.FilledOn!.Value, row.Fill!.Value, row.Ended!.Value, FormattableString.Invariant($"{row.Result:0.0000} beside {(row.Edge is { } edge ? FormattableString.Invariant($"{edge:0.0000}") : "none")}"), row.Uncompared));
                Assert.Equal(
                    FormattableString.Invariant($"{boughtAt}, gap {(paid / 100m) - 1m:0.0000} beside {(later ? string.Empty : "0.0100")}, ended {sold:MM-dd} a close under its stop, stop {stop + paid - 100.50m:0.00}, take-profit {takes + paid - 100.50m:0.00}")
                        + (order.Family == ImprovingRule.Name ? string.Empty : later ? "; -0.2090 beside  less : " : "; -0.2100 beside -0.0200 less 0.10: -19.10"),
                    card);
                Assert.Equal(half, (await new PaperReads(store.DatabaseFile).RangeFillsAsync()).Last(one => one.Ticker == order.Ticker).TakesHalf);
            }
        }
    }

    // The mornings' news read over the range. Held on the morning its range bought it, an order waits for the next, and the account
    // without the check keeps that first buy. Where the price only came on the second morning, a first morning's news moves nothing.
    // Held on the second, it ends with nothing bought.
    // see: Each strategy runs on paper without the news check beside its account
    [Fact]
    public async Task ANewsHeldMorningKeepsTheAccountFromTheBuyItsRangeMade()
    {
        (string Case, (decimal, decimal, decimal) First, bool FirstClear, bool SecondClear, string With, string Without, int Held)[] cases =
        [
            ("held on the morning its range bought it", (102.00m, 100.80m, 101.50m), false, true, "bought, 01-06 at 100.90", "bought, 01-05 at 101.00", 6),
            ("held on the morning its price stayed over it", OverAllDay, false, true, "bought, 01-06 at 100.90", "bought, 01-06 at 100.90", 0),
            ("held on the second alone", OverAllDay, true, false, "not-bought, held back by the news to its last day", "bought, 01-06 at 100.90", 6),
            ("under its floor on a held morning", (95.90m, 95.50m, 96.50m), false, true, "not-bought, not bought: opened below its range", "not-bought, not bought: opened below its range", 0),
        ];

        foreach (var (name, first, firstClear, secondClear, with, without, held) in cases)
        {
            using var store = await TradedOrderStore();

            EveryOrderAnswered(store, OrderReadDay, firstClear);
            await FifthOf(store, first);
            EveryOrderAnswered(store, OrderSecondDay, secondClear);
            await SixthOf(store, (100.90m, 100.50m, 101.10m));

            Assert.Equal((name, string.Join('\n', OfTheSix(with))), (name, string.Join('\n', await SixOn(store, OrderSecondDay))));
            Assert.Equal((name, string.Join('\n', OfTheSix(without))), (name, string.Join('\n', await SixOn(store, OrderSecondDay, without: true))));
            Assert.Equal((name, held), (name, (await new PaperReads(store.DatabaseFile).HeldFillsAsync()).Where(row => row.Family is QualityRule.Name or ImprovingRule.Name).Select(row => row.Key).Distinct().Count()));
        }
    }

    // A strategy that lets the stock go at the close of the first morning for a reason that is no price: an order still waiting ends that
    // night, and one the range bought that morning is sold at that close, $101.50, or by Fundamentals at the $100.90 of the next open.
    [Fact]
    public async Task AnOrderStillWaitingWhenItsStrategyLetsTheStockGoEndsThatNightWithNothingBought()
    {
        const string AtTheClose = "sold, 01-05 at 101.00, sold 01-05 at 101.50";

        static bool AtTheOpen(NewsOrder order) => order.Family == ImprovingRule.Name;

        foreach (var (prices, said, next) in new (( decimal, decimal, decimal), Func<NewsOrder, string>, Func<NewsOrder, string>)[]
        {
            (OverAllDay, _ => "not-bought, " + RuleWording.BuyRanges.NotBoughtLetGo, _ => "not-bought, " + RuleWording.BuyRanges.NotBoughtLetGo),
            ((102.00m, 100.80m, 101.50m), order => AtTheOpen(order) ? "bought, 01-05 at 101.00" : AtTheClose, order => AtTheOpen(order) ? "sold, 01-05 at 101.00, sold 01-06 at 100.90" : AtTheClose),
        })
        {
            using var store = await TradedOrderStore();

            AllBoughtOnTheFifth(store);
            SixTraded(store, OrderReadDay, prices);
            store.Execute($"""
                UPDATE improving_trade SET ended_on = '2027-01-05', sale = '{AtTwo(prices.Item3)}', end_reason = '{ImprovingRule.ScoreFell}', result = -0.005, benchmark = 0.0, cost = 0.1, edge = -0.6;
                UPDATE quality_holding SET ended_on = '2027-01-05', sale = '{AtTwo(prices.Item3)}', end_reason = '{Worker.Quality.QualityFamily.NoLongerQualifies}', result = -0.005, benchmark = 0.0, cost = 0.1, edge = -0.6;
                """);
            await FillsOf(store, OrderReadDay);
            await AccountsOf(store, OrderReadDay);

            Assert.Equal(OfTheSix(said), await SixOn(store, OrderReadDay));

            // Its card names each that ended with nothing bought, and none it bought and sold.
            var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(store.DatabaseFile), OrderReadDay, AccountSettings.Example);
            string[] never =
            [
                .. indices
                    .Select(index => new OrderStatusBook(OrderReadDay, true, OrderStatuses.Of(index, OrderReadDay, true)))
                    .SelectMany(book => book.NeverBoughtOf(QualityRule.Name).Concat(book.NeverBoughtOf(ImprovingRule.Name)))
                    .Select(state => state.Ticker + " " + state.RawReason)
                    .Order(StringComparer.Ordinal),
            ];

            Assert.Equal(prices == OverAllDay ? OfTheSix(RuleWording.BuyRanges.NotBoughtLetGo) : [], never);

            // The next day moves only what Fundamentals sells at its open.
            string[] moved = [.. (await SixthOf(store, (100.90m, 100.50m, 101.10m))).Ranged.Select(row => row.Ticker).Order(StringComparer.Ordinal)];

            Assert.Equal(prices == OverAllDay ? [] : RangedOrders.Where(AtTheOpen).Select(order => order.Ticker).Order(StringComparer.Ordinal), moved);
            Assert.Equal(OfTheSix(next), await SixOn(store, OrderSecondDay));
            Assert.Equal(OfTheSix(said), await SixOn(store, OrderReadDay));
        }
    }

    // A rule whose own record took its profit at the close of the first morning: that is a price of that record's own and no word of its
    // strategy's on the stock, so its account's order, over the range all that day, buys inside it on the second.
    [Fact]
    public async Task AnOrderStillWaitingWhenItsRulesOwnRecordTookItsProfitBuysOnItsSecondMorning()
    {
        using var store = await TradedOrderStore();

        AllBoughtOnTheFifth(store);
        SixTraded(store, OrderReadDay, (102.00m, 101.20m, 130.00m));
        store.Execute(string.Join("\n", new[] { "improving_trade", "quality_holding" }.Select(table =>
            $"UPDATE {table} SET ended_on = '2027-01-05', sale = '130.00', end_reason = '{RuleWording.TakeProfit.TookProfit}', result = 0.28, benchmark = 0.0, cost = 0.1, edge = 27.9;")));
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);

        Assert.Equal(OfTheSix("waiting"), await SixOn(store, OrderReadDay));

        await SixthOf(store, (100.90m, 100.50m, 101.10m));

        Assert.Equal(OfTheSix("bought, 01-06 at 100.90"), await SixOn(store, OrderSecondDay));
    }

    // The paper versions that sell during the day hold the stop and the take-profit of the $101.00 their account paid, and not those of
    // the $102.00 its rule's own record stands at. On the 7th each stock trades $0.50 over its account's stop, $0.50 under its rule's
    // own, and none sells; on the 8th $0.25 over its account's take-profit, $0.75 under its rule's own, and each sells there; and on the
    // 11th what a half left is sold at $80.00. Fundamentals sells what a close decides at the next open: what a half left at the $78.00 of
    // the 12th, and in the version whose stop alone sells during the day its take-profit at the $80.00 of the 11th.
    // see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
    [Fact]
    public async Task ThePaperVersionsSellingDuringTheDayHoldTheStopAndTheTakeProfitOfTheBuyItsRangeMade()
    {
        using var store = await TradedOrderStore();

        Task Versions(DateOnly day) => new TakeProfitPaper(EveningOf(day), store.DatabaseFile, store.Root).RunAsync(day, TextWriter.Null);

        async Task AllDayAt(DateOnly day, Func<(decimal Stop, decimal TakeProfit, bool Half), decimal> price)
        {
            TradedAt(store, day, 48.50m, 100m);
            store.Execute(string.Join("\n", RangedOrders.Select(order => AtTwo(price(ExitsOfTheLaterBuy[order.Ticker]) + 0.50m)).Zip(RangedOrders, (at, order) =>
                $"UPDATE bar SET open = '{at}', high = '{at}', low = '{at}', close = '{at}', raw_close = '{at}' WHERE ticker = '{order.Ticker}' AND session_date = '{Day(day)}';")));
            await FillsOf(store, day);
            await AccountsOf(store, day);
            await Versions(day);
        }

        await Versions(OrderPickNight);
        await FifthOf(store, (102.00m, 100.80m, 101.50m));
        store.Execute(string.Join("\n", RangedOrders.Select(order => (order.Ticker, Own: ExitsOfTheLaterBuy[order.Ticker])).SelectMany(order => new[] { "improving_trade", "quality_holding" }.Select(table =>
            $"UPDATE {table} SET stop = '{AtTwo(order.Own.Stop + 1.50m)}', take_profit = '{AtTwo(order.Own.TakeProfit + 1.50m)}' WHERE ticker = '{order.Ticker}';"))));
        await Versions(OrderReadDay);
        await SixthOf(store, (100.90m, 100.50m, 101.10m));
        await Versions(OrderSecondDay);
        await AllDayAt(OrderThirdDay, own => own.Stop + 0.50m);
        await AllDayAt(OrderFourthDay, own => own.TakeProfit + 0.25m);
        await AllDayAt(new DateOnly(2027, 1, 11), _ => 79.50m);
        await AllDayAt(new DateOnly(2027, 1, 12), _ => 77.50m);

        string[] Expected(bool atItsStop) =>
        [
            .. RangedOrders.Select(order =>
            {
                var (_, takes, half) = ExitsOfTheLaterBuy[order.Ticker];
                var over = takes + 0.75m;
                var (ended, on, sale) = (order.Family == ImprovingRule.Name, atItsStop) switch
                {
                    (true, true) => (half ? "11" : "08", "11", 80m),
                    (true, false) when half => ("11", "12", (over + 78m) / 2m),
                    _ => half ? ("11", "11", (over + 80m) / 2m) : ("08", "08", over),
                };

                return FormattableString.Invariant($"{order.Index}|{order.Family}|{order.Ticker}|2027-01-05|101.00|2027-01-{ended}|2027-01-{on}|{sale:0.000}|{(sale - 101m) / 100m:0.00000}");
            }).Order(StringComparer.Ordinal),
        ];

        string[] OfThem(string[] sold) => [.. sold.Where(row => RangedOrders.Any(order => row.Contains("|" + order.Ticker + "|", StringComparison.Ordinal)))];

        Assert.Equal(Expected(atItsStop: false), OfThem(SoldAtItsTakeProfit(store)));
        Assert.Equal(Expected(atItsStop: true), OfThem(SoldAtItsStop(store)));
    }

    // The one order of the live accounts this moves, at its own prices: SAIC, chosen by Fundamentals on the S&P 400 on the night of 4
    // December at a close of $169.67 and a typical daily move of $6.3389, opened on the 7th at $172.87, 3 cents over the $172.8394 its
    // order said it pays at most, and traded down to $165.69 that day. The same order placed on 30 November, a night before the range
    // began, keeps the open it paid.
    [Fact]
    public async Task TheOneLiveOrderBoughtOverItsRangeIsBoughtAtTheMostItPaysAndNoneOfANightBeforeTheRangeBeganIsMoved()
    {
        const double Typical = 6.338888103320648;

        using var store = await TradedOrderStore();
        var rule = LiveRuleOf(NewsOrders.Single(order => order.Ticker == "IMPB"));

        (string Day, string Open, string High, string Low, string Close)[] traded =
        [
            ("12-04", "170.44", "175.89", "166.705", "169.67"), ("12-07", "172.87", "175", "165.69", "167"), ("12-08", "164.27", "170.03", "164.27", "167.05"),
            ("12-09", "166.55", "167.42", "161.6501", "162.58"), ("12-10", "161.01", "166.105", "160.89", "164.67"), ("12-11", "162.76", "164", "159.55", "159.94"),
            ("12-14", "161.2", "162", "155.82", "155.88"), ("12-15", "156.69", "156.955", "148.37", "149.03"), ("12-16", "148", "149.415", "146.09", "146.61"),
        ];

        // The same prices from another first night, one trading day after another.
        void Placed(string ticker, DateOnly chosen)
        {
            DateOnly On(int step) => OrderNewsDays.Step(chosen, step);

            store.Execute(string.Join("\n",
            [
                RowOf("membership", ("index_code", "MID"), ("ticker", ticker), ("joined", "2020-01-02"), ("observed_at", "2026-12-01T22:00:00Z"), ("sector", GicsSectors.Financials), ("industry", "Constructed"), ("name", ticker)),
                .. traded.Select((bar, step) => RowOf(
                    "bar",
                    ("ticker", ticker), ("session_date", Day(On(step))), ("open", bar.Open), ("high", bar.High), ("low", bar.Low), ("close", bar.Close), ("volume", 1000000), ("source", "constructed"), ("observed_at", Day(On(step)) + "T22:00:00Z"), ("raw_close", bar.Close))),
                RowOf("indicator", ("ticker", ticker), ("session_date", Day(chosen)), ("name", "atr14"), ("value", Typical), ("bar_count", 21)),
                RowOf(
                    "improving_trade",
                    ("rule", rule), ("index_code", "MID"), ("ticker", ticker), ("chosen_on", Day(chosen)), ("filed", Day(chosen)), ("passed_checks", 8), ("applied", 9), ("before_passed", 7), ("before_applied", 9), ("buy_close", "169.67"),
                    ("bought_on", Day(On(1))), ("fill", "172.87"), ("gap", 0.018860140272293376), ("bench_gap", -0.0016674710244290387), ("members", 400), ("growth", 0.8640891141627868), ("through", Day(On(8))), ("sessions", 8),
                    ("ended_on", Day(On(8))), ("sale", "146.61"), ("end_reason", "a close under its stop"), ("result", -0.1547710261095066), ("benchmark", -0.05917154045233614), ("cost", 0.06653138196332505), ("edge", -9.626479947680371),
                    ("stop", "147.5144"), ("take_profit", "248.9367"), ("take_profit_from", "risk 3")),
            ]));
        }

        Placed("SAIC", new(2026, 12, 4));
        Placed("NOVA", new(2026, 11, 30));

        async Task<Dictionary<string, PaperRow>> OnItsSale() =>
            (await new PaperReads(store.DatabaseFile).PaperRowsAsync("MID", new(2026, 12, 16))).Where(row => row.Ticker is "SAIC" or "NOVA").ToDictionary(row => row.Ticker, StringComparer.Ordinal);

        var before = await OnItsSale();

        Assert.Equal((172.87m, 172.87m), (before["SAIC"].Fill, before["NOVA"].Fill));

        var step = await AccountsOf(store, OrderReadNight);
        var moved = Assert.Single(step.Ranged);

        Assert.Equal(
            ("SAIC", HeldFill.Sold, new DateOnly(2026, 12, 7), 172.8394m, 147.4839m, 248.9061m, new DateOnly(2026, 12, 16), 146.61m, "a close under its stop"),
            (moved.Ticker, moved.State, moved.FilledOn!.Value, moved.Fill!.Value, moved.Stop!.Value, moved.TakeProfit!.Value, moved.EndedOn!.Value, moved.Sale!.Value, moved.Reason));

        // Three cents of the $169.67 close it was chosen at, and its lead moved by as much; a page of its buy's own night reads the same.
        var after = await OnItsSale();
        var share = (172.87 - (169.67 + (0.5 * Typical))) / 169.67;

        Assert.Equal((172.8394m, 172.87m), (after["SAIC"].Fill, after["NOVA"].Fill));
        Assert.Equal((-0.1547710261095066 + share, -0.09626479947680371 + share), (after["SAIC"].Result!.Value, after["SAIC"].Edge!.Value), new Within(1e-9));
        Assert.Equal(before["NOVA"], after["NOVA"]);
        Assert.Contains("SAIC bought, 12-07 at 172.84", (await AccountsOn(store, new(2026, 12, 7))).Said);
    }

    sealed class Within(double by) : IEqualityComparer<(double, double)>
    {
        public bool Equals((double, double) x, (double, double) y) => Math.Abs(x.Item1 - y.Item1) < by && Math.Abs(x.Item2 - y.Item2) < by;

        public int GetHashCode((double, double) pair) => 0;
    }

    // The table takes inserts alone, and no row that says two things at once.
    [Fact]
    public async Task WhatTheAccountsBoughtInTheirRangesTakesInsertsAloneAndRefusesARowThatCannotStand()
    {
        using var store = await TradedOrderStore();

        await FifthOf(store, (102.00m, 100.80m, 101.50m));

        var stored = Query(store, "SELECT * FROM range_fill ORDER BY rowid;");

        Assert.Equal(6, stored.Count);

        string[] refused =
        [
            "UPDATE range_fill SET fill = '1';",
            "DELETE FROM range_fill;",
            .. new (string, object)[][]
            {
                [("state", "bought")],
                [("state", "waiting"), ("fill", "101.00"), ("filled_on", "2027-01-05")],
                [("state", "bought"), ("fill", "101.00")],
                [("state", "sold"), ("fill", "101.00"), ("filled_on", "2027-01-05")],
                [("state", "ended"), ("ended_on", "2027-01-05")],
                [("state", "held")],
                [("state", "waiting"), ("family", HeavyweightRule.Name)],
                [("state", "waiting"), ("index_code", "NDX")],
                [("state", "waiting"), ("takes_half", 2)],
            }.Select(cells => RangeRow(cells)),
        ];

        Assert.All(refused, sql => Assert.Throws<SqliteException>(() => store.Execute(sql)));
        Assert.Equal(stored, Query(store, "SELECT * FROM range_fill ORDER BY rowid;"));

        store.Execute(RangeRow([("state", "waiting")]));
        Assert.Equal(7, Query(store, "SELECT ticker FROM range_fill;").Count);
    }

    static string RangeRow((string Column, object Value)[] cells)
    {
        (string Column, object Value)[] row =
        [
            ("run_id", "constructed"), ("night", "2027-01-05"), ("index_code", "GSPC"), ("owner", "constructed"), ("family", QualityRule.Name), ("ticker", "QUAA"), ("session_date", "2027-01-04"), ("takes_half", 0), ("written_at", "2027-01-06T01:00:00Z"),
        ];

        return RowOf("range_fill", [.. row.Where(cell => cells.All(one => one.Column != cell.Column)), .. cells]);
    }

    // Where one of the six orders stands on an evening, by the index its stock's last letter names: over its range on the 5th and back
    // in it on the 6th on the S&P 500, over it on both on the S&P 400, and under its floor on the 5th on the S&P 600.
    static string RangedStands(string ticker, bool first) => ticker[^1] switch
    {
        'A' => first ? "waits" : "bought",
        'B' => first ? "waits" : "above",
        _ => "below",
    };

    // What its card on Plans says: its list row's note, how many the card counts held and to buy, the tile that counts them, its summary,
    // its own row and the line of an order that ended that evening without buying.
    static string[] RangedCard(string family, string ticker, string stands, bool first)
    {
        var next = $"next in {(first ? 18 : 17)} trading days.";
        const string NoNew = "0 picks tonight. 0 flagged, waiting for the filing.";
        const string NoneToBuy = "To buy at tomorrow's open 0 no new filing lifted one over the bar";
        const string Improved = "Tonight 1 company's business improved on a new report. 0 are to buy at tomorrow's open; 0 more are flagged from their results release and wait for their filing.";

        return (family, stands) switch
        {
            (ImprovingRule.Name, "waits") => [NoNew + " 1 chosen earlier is still to buy.", "0 held", "To buy at tomorrow's open 1 its filing confirmed the improvement",
                "Tonight 1 company's business improved on a new report. 1 is to buy at tomorrow's open, chosen on an earlier night; 0 more are flagged from their results release and wait for their filing.",
                "Chosen earlier, not bought yet Chosen on 4 Jan; it holds one trade a stock.", ""],
            (ImprovingRule.Name, "bought") => [NoNew, "1 held", NoneToBuy, Improved, "Bought earlier Chosen on 4 Jan; it holds one trade a stock.", ""],
            (ImprovingRule.Name, _) => [NoNew, "0 held", NoneToBuy, Improved,
                $"Not bought It opened {stands} its range, so nothing was bought. It is not chosen again until the trade it missed would have ended.",
                first || stands == "above" ? $"{ticker} was not bought: opened {stands} its range." : ""],
            (_, "waits") => [$"1 to buy at tomorrow's open. Next reshuffle in 18 trading days.", "0 held, 1 to buy", "Holding 0 of 22 stocks, 1 to buy at tomorrow's open",
                "It holds nothing yet, with 1 to buy at tomorrow's open. It reshuffles " + next, "not bought yet Bought at the next open, inside its price range.", ""],
            (_, "bought") => ["1 holding. Next reshuffle in 17 trading days.", "1 held, 0 to buy", "Holding 1 of 22 stocks",
                "It holds 1 stock of 22, each with strong fundamentals and a price at or below its own usual. It reshuffles " + next, "+0.4% in price Bought at 101.00 on 6 Jan.", ""],
            _ => [$"0 holdings. Next reshuffle in {(first ? 18 : 17)} trading days.", "0 held, 0 to buy", "Holding 0 of 22 stocks",
                "It holds nothing tonight: nothing its last reshuffle chose was bought. It reshuffles " + next, "", $"{ticker} was not bought: opened {stands} its range."],
        };
    }

    public partial class OrderNewsPages
    {
        // Every page that draws one of those orders, on the evening of each of the two mornings it can buy on.
        // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
        [Fact]
        public async Task EveryPageSaysTheSameOfAnOrderThatWaitsBoughtOrNeverBoughtForItsRange()
        {
            using var store = await PagedOrderStore();

            await ChangesOf(store, OrderReadNight);
            NextNight(store);
            SixTraded(store, OrderReadDay, order => order.Ticker[^1] == 'C' ? (95.90m, 95.50m, 96.50m) : OverAllDay);
            await NightWorked(store, OrderReadDay);
            await Drawn(OrderReadDay);

            TradedAt(store, OrderSecondDay, 55m, 100m);
            SixTraded(store, OrderSecondDay, order => order.Ticker[^1] switch { 'A' => (101.80m, 100.70m, 101.40m), 'B' => (101.80m, 101.10m, 101.40m), _ => (96.50m, 96.10m, 97.00m) });
            await NightWorked(store, OrderSecondDay);

            // The rule's own mark of the stock its account bought in its range: the 6th's $101.40 over the $100.00 it was chosen at.
            store.Execute($"UPDATE quality_result SET carried = 1.014 WHERE ticker = 'QUAA' AND session_date = '{Day(OrderSecondDay)}';");
            await Drawn(OrderSecondDay);

            async Task Drawn(DateOnly day)
            {
                using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(day, 21, 30), SessionZones.UnitedStates));
                using var client = host.CreateClient();

                var first = day == OrderReadDay;
                var words = new Dictionary<string, string>(StringComparer.Ordinal);
                var read = 0;

                async Task<string> Page(string path)
                {
                    var page = await client.GetStringAsync(path);

                    words[path] = Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(page, "<[^>]+>", " ")), "\\s+", " ");

                    return page;
                }

                foreach (var order in RangedOrders)
                {
                    var (stands, name) = (RangedStands(order.Ticker, first), StrategyNames.Of(order.Family));
                    var universe = "?universe=" + (order.Index switch { "GSPC" => "500", "MID" => "400", _ => "600" });
                    var (plans, home) = (await Page("/screens/tonight" + universe), await Page("/screens/home" + universe));
                    var (stock, chart) = (await Page($"/screens/name/{order.Ticker}{universe}"), await Page($"/screens/chart/{order.Ticker}{universe}"));

                    string Lines(IEnumerable<string> said) => string.Join('\n', [order.Ticker, .. said]);

                    Assert.Equal(Lines(RangedCard(order.Family, order.Ticker, stands, first)), Lines(CardDrawn(plans, order.Family, order.Ticker)));
                    Assert.Equal(
                        Lines(stands switch
                        {
                            "waits" => [$"{name} chose it on 2027-01-04 and buys it only inside its price range, at the next open or within 2 days.", $"waits|{name}: chosen, not bought yet", $"The {name} setup chose it and has not bought it yet."],
                            "bought" => StockSays(order.Family, order.Index, "bought"),
                            _ => StockSays(order.Family, order.Index, "never bought"),
                        }),
                        Lines(StockDrawn(stock, chart, order.Family)));

                    // The two pages that draw an order to buy draw one that still waits, at the most it pays and until its last day, and no other.
                    const string Waits = "Buys at $101.00 or under on 6 Jan, its last day, and nothing is bought if it does not trade there. Needs to fall 0.6% from its last close of $101.60 to reach its buy price of $101.00.";

                    Assert.Equal(stands == "waits" ? new DrawnOrder("waiting", false, Waits, "", "") : null, OrdersOnHome(home).GetValueOrDefault(order.Ticker));
                    Assert.Equal(stands == "waits" ? new DrawnOrder("waiting", false, Waits, "on 6 Jan, its last day", "") : null, OrdersOnPlans(plans).GetValueOrDefault(order.Ticker));

                    // One the account bought that day stands among the day's buys on both, at what it paid, and no other does.
                    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
                    var boughtCard = Regex.Match(home, $"<article class=\"bt-card [^>]* data-ticker=\"{order.Ticker}\".*?</article>", RegexOptions.Singleline).Value;
                    var boughtPlan = Regex.Match(plans, $"<article class=\"pl-plan [^>]* data-plan=\"{order.Ticker}\" data-g=\"bought\".*?</dl>", RegexOptions.Singleline).Value;

                    Assert.Equal(stands == "bought" ? "Bought on 6 Jan at $101.00" : string.Empty, PartOf(boughtCard, "<p class=\"bt-box\".*?</p>"));
                    Assert.Equal(stands == "bought" ? "<dt>Bought at</dt><dd class=\"buy\">$101.00</dd><small>on 6 Jan</small>" : string.Empty, Regex.Match(boughtPlan, "(?<=<div data-figure=\"buy\">).*?(?=</div>)").Value);
                    Assert.Equal(stands == "bought" ? 1 : 0, Regex.Count(plans, $"<a class=\"pl-row[^>]* data-g=\"bought\" data-ticker=\"{order.Ticker}\""));
                    Assert.Equal(stands == "waits" ? 1 : 0, Regex.Matches(chart, "<li data-due-kind=\"last-day\" data-on=\"2027-01-06\">.*?Last day of its order to buy up to \\$101\\.00", RegexOptions.Singleline).Count);
                    read++;
                }

                Assert.Equal(6, read);

                foreach (var universe in new[] { "500", "400", "600" })
                {
                    await Page("/screens/paper/orders?universe=" + universe);
                    await Page("/screens/paper/changed?universe=" + universe);
                    await Page("/screens/paper/rule/quality?universe=" + universe);
                    await Page("/screens/paper/rule/improving?universe=" + universe);
                }

                string Orders(string universe) => words["/screens/paper/orders?universe=" + universe];
                string Changed(string universe) => words["/screens/paper/changed?universe=" + universe];
                string Rule(string family, string universe) => words[$"/screens/paper/rule/{family}?universe={universe}"];

                const string Under = "It opened below its buy range on 5 Jan, so the rule no longer wants it. Cancel the order at your broker.";

                // An order that opened under its floor is one to cancel at the broker that evening, and one never back in its range ran out by itself.
                Assert.Equal((0, 0, first ? 2 : 0), (Regex.Count(Orders("500"), Regex.Escape(Under)), Regex.Count(Orders("400"), Regex.Escape(Under)), Regex.Count(Orders("600"), Regex.Escape(Under))));

                if (first)
                {
                    Assert.Contains("Orders ended without a buy 2 QUAC Quamere Inc Quality at a fair price Not bought: opened below its range Picked on 4 Jan IMPC Impfield Inc Fundamentals Not bought: opened below its range Picked on 4 Jan", Changed("600"), StringComparison.Ordinal);
                    Assert.All(new[] { ("QUAC", "Quality at a fair price", "quality"), ("IMPC", "Fundamentals", "improving") }, one =>
                    {
                        Assert.Contains($"5 Jan {one.Item1} Cancelled the next open Opened below its range. {one.Item2}", Rule(one.Item3, "600"), StringComparison.Ordinal);
                        Assert.Contains($"{one.Item1} not bought: opened below its range.", Rule(one.Item3, "600"), StringComparison.Ordinal);
                        Assert.Contains($"{one.Item1} 4 Jan Not bought: opened below its range", Rule(one.Item3, "600"), StringComparison.Ordinal);
                    });
                }
                else
                {
                    Assert.Contains("Orders ended without a buy 2 QUAB Quastone Inc Quality at a fair price Not bought: opened above its range Picked on 4 Jan IMPB Impstead Inc Fundamentals Not bought: opened above its range Picked on 4 Jan", Changed("400"), StringComparison.Ordinal);
                    Assert.All(new[] { ("QUAB", "Quality at a fair price", "quality"), ("IMPB", "Fundamentals", "improving") }, one =>
                    {
                        Assert.Contains($"6 Jan {one.Item1} Cancelled the next open Opened above its range. {one.Item2}", Rule(one.Item3, "400"), StringComparison.Ordinal);
                        Assert.Contains($"{one.Item1} not bought: opened above its range.", Rule(one.Item3, "400"), StringComparison.Ordinal);
                        Assert.Contains($"{one.Item1} 4 Jan Not bought: opened above its range", Rule(one.Item3, "400"), StringComparison.Ordinal);
                    });

                    // Bought at the top of its range and not at the open, with the stop and the take-profit its own buy places.
                    Assert.Contains("QUAA Quadale Corp · S&P 500 Quality at a fair price $101.00 45 $93.00 at that close half at $125.00 at that close", Orders("500"), StringComparison.Ordinal);
                    Assert.Contains("IMPA Impworth Corp · S&P 500 Getting stronger as a business $101.00 45 $97.00 at the next open half at $107.00 at the next open", Orders("500"), StringComparison.Ordinal);
                    Assert.Equal(2, Regex.Count(Changed("500"), Regex.Escape("Bought on 6 Jan at $101.00, 45 shares")));
                    Assert.Contains("6 Jan QUAA Bought 101.00 Within its range. Now under Open trades. Quality at a fair price", Rule("quality", "500"), StringComparison.Ordinal);
                    Assert.Contains("6 Jan IMPA Bought 101.00 Within its range. Now under Open trades. Fundamentals", Rule("improving", "500"), StringComparison.Ordinal);
                }

                Assert.All(words, page => Assert.DoesNotContain("not bought: not bought", page.Value, StringComparison.OrdinalIgnoreCase));
            }
        }
    }
}
