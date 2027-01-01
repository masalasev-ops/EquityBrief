using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

using EquityBrief.Api.Cloudflare;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Reading;

// A finished trade replayed day by day: one trade whose stop rose twice, its days, its sale and its figures worked by hand.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
public partial class ReadSurface
{
    // RPL's sessions: five before its buy on 16 Sep, the trade to its sale at the open of 23 Sep, and three after.
    internal static readonly ReplaySession[] ReplayedSessions =
    [
        .. new (string Day, decimal Open, decimal High, decimal Low, decimal Close)[]
        {
            ("2026-09-08", 46m, 47m, 45m, 46.5m), ("2026-09-09", 46.5m, 47.5m, 46m, 47m), ("2026-09-10", 47m, 48m, 46.8m, 47.5m),
            ("2026-09-11", 47.6m, 48.4m, 47m, 48m), ("2026-09-14", 48m, 49m, 47.8m, 48.6m), ("2026-09-15", 48.7m, 50m, 48.5m, 49.8m),
            ("2026-09-16", 50m, 51m, 49m, 50.5m), ("2026-09-17", 50.6m, 53m, 50.4m, 52.8m), ("2026-09-18", 53m, 55m, 52.5m, 54.4m),
            ("2026-09-21", 54m, 54.2m, 51m, 51.3m), ("2026-09-22", 51m, 51.2m, 49m, 49.2m), ("2026-09-23", 48.4m, 49m, 47.5m, 47.9m),
            ("2026-09-24", 48m, 48.5m, 47m, 47.2m), ("2026-09-25", 47.2m, 48m, 46.9m, 47.8m), ("2026-09-28", 47.9m, 49m, 47.7m, 48.8m), ("2026-09-29", 49m, 50m, 48.8m, 49.5m),
        }.Select(one => new ReplaySession(DateOnly.Parse(one.Day, CultureInfo.InvariantCulture), one.Open, one.High, one.Low, one.Close)),
    ];

    static DateOnly Sep(int day) => new(2026, 9, day);

    // Picked on 15 Sep with a stop of $46 under its buy of $50, 100 shares: the nights of 17 and 18 Sep raised the stop to $48 and
    // then $50.50, it closed at $49.20 on 22 Sep and sold at the next open, $48.40.
    internal static OrderStatus ReplayedSale { get; } = new("MID", SetupNames.WhoOf("breakout", "S&P 400"), "RPL", Sep(15), OrderStatus.Sold)
    {
        Family = "breakout", BoughtOn = Sep(16), Paid = 50m, On = Sep(23), SoldAt = 48.4m, Shares = 100, Stop = 46m, TakeProfit = 60m, Reason = "its trailing stop", Money = "100 shares, -$170.00",
    };

    internal static readonly ReplayStop[] ReplayedStops = [new(Sep(15), 46m), new(Sep(16), 46m), new(Sep(17), 48m), new(Sep(18), 50.5m), new(Sep(21), 50.5m), new(Sep(22), 50.5m)];

    [Fact]
    public void AFinishedTradeIsReplayedFromFiveSessionsBeforeItsBuyToThreeAfterItsSaleWithTheStopEachDayStoodAt()
    {
        var replay = TradeReplays.Of(ReplayedSale, ReplayedSessions, ReplayedStops)!;

        Assert.Equal(
            [
                "9 Sep before", "10 Sep before", "11 Sep before", "14 Sep before",
                "15 Sep before | Picked on the night",
                "16 Sep held 1 at 46 to 60 made 50.00 1.0% | Bought at the open, $50.00",
                "17 Sep held 2 at 46 to 60 made 280.00 5.6% | Held",
                "18 Sep held 3 at 48 to 60 made 440.00 8.8% | Its stop had risen to $48.00 | Its highest close",
                "21 Sep held 4 at 50.5 to 60 made 130.00 2.6% | Its stop had risen to $50.50",
                "22 Sep held 5 at 50.5 to 60 made -80.00 -1.6% | Closed under its stop",
                "23 Sep held 6 at 50.5 to 60 made -160.00 -3.2% | Sold at the open, $48.40",
                "24 Sep after", "25 Sep after", "28 Sep after",
            ],
            replay.Days.Select(day => string.Create(CultureInfo.InvariantCulture, $"{day.Prices.Day:d MMM} {day.Part}{(day.Number is null ? string.Empty : $" {day.Number} at {day.Stop} to {day.TakeProfit} made {day.Money:0.00} {day.Share * 100:0.0}%")}{string.Concat(day.Events.Select(one => " | " + one))}")));
        Assert.Equal((Sep(22), 49.2m), (replay.Decided, replay.DecidedAt));

        // 100 shares sold $2.10 under the stop of $50.50 came to $210 less; the stop stood over its buy, so it would have gained.
        Assert.Equal("It closed at $49.20 on 22 Sep, under its trailing stop of $50.50, and sold at the next open, $48.40. It ended $210.00 worse than it would have at its trailing stop.", replay.Why);
    }

    // The same days under a stop that never rose: no close fell under $46, so the sale keeps the trade's own words; and under a stop
    // of $49.50 under its buy the sale lost $110 more. A sale at its close past its take-profit made more than at it.
    [Fact]
    public void WhyATradeSoldNamesTheCloseThatDecidedItAndWhatSellingPastItsLevelCameTo()
    {
        Assert.Null(TradeReplays.Of(ReplayedSale with { Reason = "its time limit" }, ReplayedSessions, [])!.Decided);
        Assert.StartsWith("It sold on 23 Sep at $48.40", TradeReplays.Of(ReplayedSale with { Reason = "its time limit" }, ReplayedSessions, [])!.Why, StringComparison.Ordinal);
        Assert.Equal(
            "It closed at $49.20 on 22 Sep, under its stop of $49.50, and sold at the next open, $48.40. It lost $110.00 more than it would have at its stop.",
            TradeReplays.Of(ReplayedSale with { Stop = 49.5m }, ReplayedSessions, [])!.Why);

        // A close a fraction of a cent under its stop reads as the same price, so it is said to be under it by less than a cent; and
        // what it lost against the stop is worked from the two prices as the sentence draws them, 100 shares of $49.20 less $48.40,
        // $80.00, and never from the stop's stored $49.204, which would say $80.40.
        // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
        Assert.Equal(
            "It closed at $49.20 on 22 Sep, less than a cent under its stop of $49.20, and sold at the next open, $48.40. It lost $80.00 more than it would have at its stop.",
            TradeReplays.Of(ReplayedSale with { Stop = 49.204m }, ReplayedSessions, [])!.Why);
        Assert.Equal(
            "It closed at $54.40 on 18 Sep, at or over its take-profit of $54.00, and sold at that close, $54.40. It made $40.00 more than it would have at its take-profit.",
            TradeReplays.Of(ReplayedSale with { On = Sep(18), SoldAt = 54.4m, TakeProfit = 54m }, ReplayedSessions, [])!.Why);
        Assert.Equal(
            "It closed at $54.40 on 18 Sep, at or over its take-profit of $54.20, and sold at the next open, $54.00. It made $20.00 less than it would have at its take-profit.",
            TradeReplays.Of(ReplayedSale with { On = Sep(21), SoldAt = 54m, TakeProfit = 54.2m }, ReplayedSessions, [])!.Why);

        // A trade still open, and one whose sale the stored sessions do not reach, are not replayed.
        Assert.Null(TradeReplays.Of(ReplayedSale with { Kind = OrderStatus.Bought }, ReplayedSessions, ReplayedStops));
        Assert.Null(TradeReplays.Of(ReplayedSale, [.. ReplayedSessions.Where(one => one.Day < Sep(23))], ReplayedStops));
    }

    static string StopsOf(TradeReplay replay) => string.Join(" ", replay.Days.Where(day => day.Number is not null).Select(day => string.Create(CultureInfo.InvariantCulture, $"{day.Prices.Day.Day}:{day.Stop:0.00}")));

    // A trade whose nights stored no raised stop, followed $4.00 under its highest close: $50.00 less $4.00 is $46.00 on the day it
    // was bought, $50.50 less it $46.50, $52.80 less it $48.80 and $54.40 less it $50.40, which no lower close after it lowers. A
    // night that stored its stop draws that one on the day after it, and no day after it draws a lower.
    [Fact]
    public void ANightThatStoredNoRaisedStopDrawsTheStopItsPlansDistanceRaisedItTo()
    {
        var replay = TradeReplays.Of(ReplayedSale, ReplayedSessions, [], 4m)!;

        Assert.Equal("16:46.00 17:46.50 18:48.80 21:50.40 22:50.40 23:50.40", StopsOf(replay));
        Assert.Equal(Sep(22), replay.Decided);
        Assert.StartsWith("It closed at $49.20 on 22 Sep, under its trailing stop of $50.40, and sold at the next open, $48.40.", replay.Why, StringComparison.Ordinal);
        Assert.Equal("16:46.00 17:46.50 18:48.80 21:50.45 22:50.45 23:50.45", StopsOf(TradeReplays.Of(ReplayedSale, ReplayedSessions, [new(Sep(18), 50.45m)], 4m)!));

        // Under no distance the stop stands where it was placed.
        Assert.Equal("16:46.00 17:46.00 18:46.00 21:46.00 22:46.00 23:46.00", StopsOf(TradeReplays.Of(ReplayedSale, ReplayedSessions, [])!));
    }

    // The same 100 shares with half sold at its take-profit of $54.00, at the open after the close of 18 Sep, and the rest on 23
    // Sep. Half at $54.00 and half at the close of $51.30 is $52.65 a share, $265.00 over; at $49.20 $51.60, $160.00; and at the
    // sale of $48.40 $51.20, $120.00. The part's sale raised the stop to the $50.00 paid, so 22 Sep closed under it.
    internal static OrderStatus HalfSoldSale { get; } = ReplayedSale with
    {
        TakeProfit = 54m, SoldAt = 51.2m, Reason = "its take-profit for half, at $54.00 on Mon 21 Sep, and its stop for the rest, at $48.40", Money = "100 shares, +$110.00",
    };

    [Fact]
    public void ATradeThatSoldHalfFirstIsToldByItsTwoSalesEachAtItsOwnPrice()
    {
        var replay = TradeReplays.Of(HalfSoldSale, ReplayedSessions, [])!;

        Assert.Equal([new ReplayPart("half", 0.5m, Sep(21), 54m)], replay.Parts);
        Assert.Equal(48.4m, replay.RestAt);
        Assert.Equal(
            [
                "18 Sep at 46 to 54 made 440.00 8.8% | Its highest close | Closed at or over its take-profit",
                "21 Sep at 50 to 54 made 265.00 5.3% | Its stop had risen to $50.00 | Sold half at $54.00",
                "22 Sep at 50 to  made 160.00 3.2% | Closed under its stop",
                "23 Sep at 50 to  made 120.00 2.4% | Sold the rest at the open, $48.40",
            ],
            replay.Days.Where(day => day.Number >= 3).Select(day => string.Create(CultureInfo.InvariantCulture, $"{day.Prices.Day:d MMM} at {day.Stop} to {day.TakeProfit} made {day.Money:0.00} {day.Share * 100:0.0}%{string.Concat(day.Events.Select(one => " | " + one))}")));
        Assert.Equal(
            "It sold half on 21 Sep at $54.00. It closed at $49.20 on 22 Sep, under its trailing stop of $50.00, and sold the rest at the next open, $48.40. The rest ended $80.00 worse than it would have at its trailing stop.",
            replay.Why);

        // An odd count of shares sells its half in whole shares, as its account does: 50 of 101 at $54.00 made $200.00, and the 51
        // left $66.30 more at the close of $51.30, $40.80 less at $49.20 and $81.60 less at the sale of $48.40, never the half
        // shares' $267.65, $161.60 and $121.20. Over the $5,050.00 paid that is 5.3%, 3.2% and 2.3%, and the 51 ended $81.60 under
        // their stop.
        var odd = TradeReplays.Of(HalfSoldSale with { Shares = 101 }, ReplayedSessions, [])!;

        Assert.Equal(
            ["266.30 5.3%", "159.20 3.2%", "118.40 2.3%"],
            odd.Days.Where(day => day.Number >= 4).Select(day => string.Create(CultureInfo.InvariantCulture, $"{day.Money:0.00} {day.Share * 100:0.0}%")));
        Assert.EndsWith("The rest ended $81.60 worse than it would have at its trailing stop.", odd.Why, StringComparison.Ordinal);

        // A dollar a share on 18, 21 and 22 Sep, and one before the buy and after the sale: $100 on the hundred shares, $100 more on
        // the hundred still held as the day the half sold opened, and $50 on the 50 left, each named on its day.
        // see: Paper trades count their dividends as the funds do
        var paid = TradeReplays.Of(HalfSoldSale, ReplayedSessions, [], dividends: [.. new[] { 15, 18, 21, 22, 24 }.Select(day => new TradeDividend(Sep(day), 1m)).Where(one => one.On > Sep(16) && one.On <= Sep(23))])!;

        Assert.Equal(
            ["540.00 10.8%", "465.00 9.3%", "410.00 8.2%", "370.00 7.4%"],
            paid.Days.Where(day => day.Number >= 3).Select(day => string.Create(CultureInfo.InvariantCulture, $"{day.Money:0.00} {day.Share * 100:0.0}%")));
        Assert.Equal([Sep(18), Sep(21), Sep(22)], paid.Days.Where(day => day.Events.Contains("Paid a dividend of $1.00 a share")).Select(day => day.Prices.Day));

        // Sold on its time limit at the open of 22 Sep, no close past a level decided the rest.
        Assert.Equal(
            "It sold half on 21 Sep at $54.00, after closing at or over its take-profit. The rest sold on 22 Sep at $51.00, on its time limit.",
            TradeReplays.Of(HalfSoldSale with { On = Sep(22), SoldAt = 52.5m, Reason = "its take-profit for half, at $54.00 on Mon 21 Sep, and its time limit for the rest, at $51.00" }, ReplayedSessions, [])!.Why);

        // The chart marks both sales, each on its own day, and says which came first.
        var page = new MarkRenderer().ReplayCards(new ReplayView(replay, null, string.Empty, "S&P 400", null, null, null));
        var marks = Regex.Matches(Regex.Match(page, "<div class=\"rpl-chart\">.*?</svg>", RegexOptions.Singleline).Value, "<path class=\"rpl-sold\" d=\"M([\\d.]+) ([\\d.]+)").Select(one => (X: double.Parse(one.Groups[1].Value, CultureInfo.InvariantCulture), Y: double.Parse(one.Groups[2].Value, CultureInfo.InvariantCulture))).ToArray();

        Assert.Equal(2, marks.Length);
        Assert.True(marks[0].X < marks[1].X && marks[0].Y < marks[1].Y, "the half's sale is not drawn before the rest's and over it");
        Assert.Contains("sold, half of it first</span>", page, StringComparison.Ordinal);
    }

    // PFE's kind of trade: a buy and a stop stored to more places than a page draws. 357 shares bought at $50.004, drawn $50.00,
    // with a stop of $46.006, drawn $46.01: at risk 357 times $3.99, $1,424.43, drawn $1,424, where the stored prices make $1,427.
    // The cost is the account's own, 357 times the $50.004 paid, $17,851.43, drawn $17,851 as every other page draws it; and the
    // result is the one its account holds, PFE's -$900.53 drawn -$901 as Closed trades draws it, never the night's own words to the
    // cent, and the night's figure only where no account's is given.
    // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
    [Fact]
    public void AReplaysCostAndResultAreTheAccountsOwnAndItsRiskIsWorkedFromThePricesItDraws()
    {
        var sale = ReplayedSale with { Shares = 357, Paid = 50.004m, Stop = 46.006m, Reason = "its time limit", Money = "357 shares, -$900.52" };
        var replay = TradeReplays.Of(sale, ReplayedSessions, [])!;

        string Drawn(decimal? result, decimal? cost) =>
            WebUtility.HtmlDecode(new MarkRenderer().ReplayCards(new ReplayView(replay, null, string.Empty, "S&P 400", null, null, null) { Result = result, Cost = cost }));

        var page = Drawn(null, null);

        Assert.Contains("Bought 16 Sep at $50.00", page, StringComparison.Ordinal);
        Assert.Contains("at risk if sold at its stop: $1,424</span>", page, StringComparison.Ordinal);
        Assert.Contains(", on $17,851</span>", page, StringComparison.Ordinal);
        Assert.Contains("<span>Result</span><b class=\"loss\">-$901</b>", page, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"rpl-note\" data-prices-note>{MarkRenderer.PricesNote}</p>", page, StringComparison.Ordinal);
        Assert.Equal(1424.43m, Core.Paper.DrawnPrices.Risk(357, 50.004m, 46.006m));
        Assert.Null(Core.Paper.DrawnPrices.Risk(10, 46.004m, 46.001m));

        // A day's worth is worked from the price paid as stored: on 17 Sep the close of $52.80 stands $2.796 over the $50.004 paid,
        // 357 times $2.796 is $998.172 and 52.80 / 50.004 - 1 is 5.5916%, where the $50.00 drawn would make $999.60 and 5.6%.
        var day = replay.Days.Single(one => one.Prices.Day == Sep(17));

        Assert.Equal(998.172m, day.Money);
        Assert.Equal(0.055916, day.Share!.Value, 5);

        // The account's own figures stand in place of the night's: a result of -$899.49 is drawn -$899, and a cost of $10,009.29
        // $10,009.
        var held = Drawn(-899.49m, 10009.29m);

        Assert.Contains("<span>Result</span><b class=\"loss\">-$899</b>", held, StringComparison.Ordinal);
        Assert.Contains(", on $10,009</span>", held, StringComparison.Ordinal);
    }

    // A sold trade's replay, its line on What changed and its stock's card take the result its account's statement holds, the trade
    // matched by its rule, stock, night and shares, an earlier revision's trade of the same night beside it; another rule's trade of
    // the stock, or one of another night, is never taken. MU's kind: the night's words said -$944.37 and the account holds
    // -$944.36, so the pages draw the account's, -$944, alike. The card's words keep their shares and draw that sum.
    // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
    [Fact]
    public void ASoldTradesPagesTakeTheResultItsAccountHolds()
    {
        static StatementTrade Held(string ticker, DateOnly listed, long shares, decimal worth) =>
            new(new PaperTrade(ticker, listed.AddDays(1), 1_069.68m, 1_000m, null, null, null, 1, Listed: listed), shares, 4_278.72m, worth, false, true);

        var listed = new DateOnly(2026, 10, 2);
        IReadOnlyList<(string Family, StatementTrade Trade)> closed =
        [
            ("pullback", Held("MU", listed, 4, 3_334.36m)),
            ("breakout", Held("MU", listed, 4, 4_000m)),
            ("breakout", Held("MU", listed, 3, 3_500m)),
            ("breakout", Held("MU", listed.AddDays(7), 4, 5_000m)),
        ];
        var sold = ReplayedSale with { Ticker = "MU", Family = "breakout", Listed = listed, Shares = 3, Money = "3 shares, -$944.37" };

        Assert.Equal(3_500m - 4_278.72m, PaperScreen.HeldTrade(closed, sold)!.Result);
        Assert.Equal(4_000m - 4_278.72m, PaperScreen.HeldTrade(closed, sold with { Shares = 5 })!.Result);
        Assert.Equal(-944.36m, PaperScreen.HeldTrade(closed, sold with { Family = "pullback", Shares = 4 })!.Result);
        Assert.Null(PaperScreen.HeldTrade(closed, sold with { Family = "drift" }));
        Assert.Null(PaperScreen.HeldTrade(closed, sold with { Listed = listed.AddDays(1) }));

        Assert.Equal("3 shares, -$944", StockPlans.SoldMoney(sold, -944.36m));
        Assert.Equal("3 shares, -$944", StockPlans.SoldMoney(sold, null));
        Assert.Equal("3 shares, +$12", StockPlans.SoldMoney(sold, 11.5m));
        Assert.Null(StockPlans.SoldMoney(sold with { Money = null }, -944.36m));
    }

    // Held a day past its limit, a trade says it sold at the open after it and never that it was held seven days of six.
    [Fact]
    public void ATradeSoldAfterItsLimitSaysSoAndOneSoldWithinItSaysItsDaysOfIt()
    {
        string Held(int? limit) => Regex.Match(new MarkRenderer().ReplayCards(new ReplayView(TradeReplays.Of(ReplayedSale, ReplayedSessions, [])!, null, string.Empty, "S&P 400", null, limit, null)), "<span>Held</span><b>6</b><span>([^<]*)</span>").Groups[1].Value;

        Assert.Equal(("trading days", "trading days of its 6", "trading days, sold at the open after its limit of 5"), (Held(null), Held(6), Held(5)));
    }

    // A stock that split two for one after the trade: the store's prices are halved back to the split and the replay draws them on
    // the shares of the day it was bought.
    [Fact]
    public void AReplaysPricesAreThoseTheStockTradedAtOnTheSharesOfItsBuy()
    {
        StoredSession[] stored = [new(Sep(16), 25, 25.5, 24.5, 25.25, 50.5), new(Sep(17), 25.3, 26.5, 25.2, 26.4, 52.8), new(Sep(18), 26.5, 27.5, 26.25, 27.2, 27.2)];

        Assert.Equal(
            [(50m, 51m, 49m, 50.5m), (50.6m, 53m, 50.4m, 52.8m), (53m, 55m, 52.5m, 54.4m)],
            TradeReplays.Sessions(stored, Sep(16)).Select(one => (one.Open, one.High, one.Low, one.Close)));
        Assert.Empty(TradeReplays.Sessions(stored, Sep(15)));
    }

    // The trade's sessions, and the stop each of its nights raised it to.
    static void ReplayedDaysStored(TemporaryStore store)
    {
        static string P(decimal price) => price.ToString(CultureInfo.InvariantCulture);

        foreach (var one in ReplayedSessions)
        {
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('RPL', '{Stamp(one.Day)}', '{P(one.Open)}', '{P(one.High)}', '{P(one.Low)}', '{P(one.Close)}', '{P(one.Close)}', 1000, 'constructed', '{Stamp(one.Day)}T21:00:00Z');");
        }

        foreach (var one in ReplayedStops.Skip(1))
        {
            store.Execute($"INSERT INTO trail_stop (run_id, session_date, index_code, family, ticker, listed_on, first_stop, stop, written_at) VALUES ('raised-{Stamp(one.Night)}', '{Stamp(one.Night)}', 'MID', 'breakout', 'RPL', '2026-09-15', '46', '{P(one.Stop)}', '{Stamp(one.Night)}T23:00:00Z');");
        }
    }

    internal static void ReplayedTradeStored(TemporaryStore store, AccountSettings? settings = null)
    {
        var who = ReplayedSale.Who;

        ReplayedDaysStored(store);
        PlannedReplay(store, "breakout", 4);

        // The index's fund closed at $100 before the buy and $98 on the close before the sale, a fall of 2.0%.
        foreach (var (on, close) in new[] { (15, 100), (16, 101), (17, 102), (18, 101), (21, 100), (22, 98), (23, 97) })
        {
            store.Execute($"INSERT INTO market_bar (series, session_date, open, high, low, close, run_id) VALUES ('IJH', '2026-09-{on}', '{close}', '{close}', '{close}', '{close}', 'constructed');");
        }

        NightStored(
            store,
            "MID",
            "states-sold",
            StatesDay,
            settings ?? AccountSettings.Example,
            $"0, '{who}', 'RPL', '2026-09-15', 'sold', 'breakout', NULL, 0, NULL, '2026-09-23', '2026-09-16', '50.00', 100, '48.40', 'its trailing stop', 'stop', NULL, 0, 'Revision 4', 0, NULL, '46', '60', '100 shares, -$170.00', 'Sold on 23 Sep at $48.40, 100 shares: its trailing stop'",
            StateHolds(1, who, "M3", "2026-09-28", "2026-09-29", "49.00", "47.50"));
    }

    // The trade's own plan under its rule, its stop $4.00 under its buy and followed at the distance given, none for one that does
    // not trail.
    static void PlannedReplay(TemporaryStore store, string family, double? trail, string by = "a constructed", string fill = "50")
    {
        var plan = new EquityBrief.Core.Loop.PlanOrder("a constructed plan", "the next open", null, 1, "a constructed stop", 46, null, 2, null, [], trail, null, 63).Json().Replace("'", "''", StringComparison.Ordinal);

        store.Execute(
            "INSERT INTO index_rule_trade (candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk, plan) VALUES "
            + $"('{by} {family}', 'MID', '{family}', 'RPL', '2026-09-15', 1, '50', '46', NULL, NULL, 63, 1.5, NULL, '{plan}');");
        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at, sold_on, sale) VALUES "
            + $"('index_rule_trade', 'MID', '{by} {family}', 'RPL', '2026-09-15', '2026-09-16', '{fill}', NULL, NULL, NULL, NULL, NULL, NULL, '2026-09-16T21:00:00Z', '2026-09-23', '48.40');");
    }

    // A stored raised stop is read for the trade whose own plan trails and for no other: the same four nights' rows stand under a
    // plan that does not trail, which draws its first stop on every day. A trade bought before its rule kept plans is followed at
    // the close of the night that picked it less its stop, $49.80 less $46.00, only where it sold on its trailing stop.
    // see: A trade under a plan trails its stop only where the plan's own sale does, and a stored raised stop is read for no other
    [Fact]
    public async Task ATradesRaisedStopsAreReadOnlyWhereItsOwnPlanTrails()
    {
        async Task<string> Drawn(Action<TemporaryStore> planned, OrderStatus state)
        {
            using var store = new TemporaryStore().Migrated();

            ReplayedDaysStored(store);
            planned(store);

            return StopsOf((await new EquityBrief.Data.PaperReads(store.DatabaseFile).ReplayAsync(state))!);
        }

        const string AsPlaced = "16:46.00 17:46.00 18:46.00 21:46.00 22:46.00 23:46.00";

        Assert.Equal("16:46.00 17:46.00 18:48.00 21:50.50 22:50.50 23:50.50", await Drawn(store => PlannedReplay(store, "breakout", 4), ReplayedSale));
        Assert.Equal(AsPlaced, await Drawn(store => PlannedReplay(store, "breakout", null), ReplayedSale));

        // No plan: $3.80 under the highest close, the stored nights taken off so the distance alone is drawn.
        static void NoneStored(TemporaryStore store) => store.Execute("DROP TRIGGER IF EXISTS trail_stop_no_delete; DROP TABLE trail_stop; CREATE TABLE trail_stop (run_id TEXT, session_date TEXT, index_code TEXT, family TEXT, ticker TEXT, listed_on TEXT, first_stop TEXT, stop TEXT, written_at TEXT);");

        Assert.Equal("16:46.20 17:46.70 18:49.00 21:50.60 22:50.60 23:50.60", await Drawn(NoneStored, ReplayedSale));
        Assert.Equal(AsPlaced, await Drawn(NoneStored, ReplayedSale with { Reason = "its time limit" }));

        // The picker's own pick selling whole trails nothing and its paper version's selling half does, each read off its own run.
        static Action<TemporaryStore> Picks(string itsOwn, string itsPaper) => store => store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code) VALUES "
            + string.Join(", ", new[] { "judge-pick-1", "judge-pick-1-paper-2" }.Select(run => $"('{run}', '2026-09-15', 'v', 1, 'picked', '2026-09-16T01:00:00Z', '2026-09-16T01:10:00Z', 4, 2, 2, 0, '', 'MID')"))
            + "; INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields) VALUES "
            + string.Join(", ", new[] { ("judge-pick-1", itsOwn), ("judge-pick-1-paper-2", itsPaper) }.Select(one => $"('2026-09-15', 1, '{one.Item1}', 'MID', 'RPL', '{Core.Judge.JudgeMenu.Holds[0].Words}', '{one.Item2}', 'r', '49.8', 2.0, '46', '58', NULL, '[]')")) + ";");

        const string Trailed = "16:46.00 17:46.50 18:48.80 21:50.40 22:50.40 23:50.40";
        var own = ReplayedSale with { Family = null, Who = OrderChanges.Picker + " on the S&P 400" };
        var paper = own with { Who = OrderChanges.VersionWho(2, "S&P 400") };
        var paperHalves = Picks(Core.Judge.JudgeMenu.Whole, Core.Judge.JudgeMenu.HalfThenGiveUp);
        var ownHalves = Picks(Core.Judge.JudgeMenu.HalfThenGiveUp, Core.Judge.JudgeMenu.Whole);

        Assert.Equal(AsPlaced, await Drawn(paperHalves, own));
        Assert.Equal(Trailed, await Drawn(paperHalves, paper));
        Assert.Equal(Trailed, await Drawn(ownHalves, own));
        Assert.Equal(AsPlaced, await Drawn(ownHalves, paper));
        Assert.Equal(AsPlaced, await Drawn(paperHalves, own with { Who = OrderChanges.PartnerWhoOn("S&P 400") }));
    }

    // Two versions bought RPL of one night's listing on one day, at $50 and at $51, and one alone raises its stop: each trade is followed
    // as the plan of the price it paid says, whichever of the two was stored first. Where neither raises it, the night of 17 Sep stood
    // each at a stop of its own version's, $46.50 and $47.50.
    [Fact]
    public async Task ATradesReplayReadsItsOwnVersionsPlanAndStopsWhereTwoVersionsBoughtTheOneListing()
    {
        async Task<string> Drawn(double? atFifty, double? atFiftyOne, bool fiftyFirst, OrderStatus state)
        {
            using var store = new TemporaryStore().Migrated();

            ReplayedDaysStored(store);

            foreach (var fifty in new[] { fiftyFirst, !fiftyFirst })
            {
                PlannedReplay(store, "breakout", fifty ? atFifty : atFiftyOne, fifty ? "one" : "another", fifty ? "50" : "51");
            }

            static string Holds(int place, string revision, string stop) =>
                $"{place}, '{ReplayedSale.Who}', 'RPL', '2026-09-15', 'bought', 'breakout', NULL, 0, NULL, '2026-09-16', '2026-09-16', '50', 100, NULL, NULL, NULL, NULL, 0, '{revision}', 0, NULL, '{stop}', '60', NULL, 'Bought on 16 Sep'";

            NightStored(store, "MID", "states-held", "2026-09-17", AccountSettings.Example, Holds(0, "Revision 4", "46.50"), Holds(1, "Revision 5", "47.50"));

            return StopsOf((await new EquityBrief.Data.PaperReads(store.DatabaseFile).ReplayAsync(state))!);
        }

        const string Raised = " 17:46.00 18:48.00 21:50.50 22:50.50 23:50.50";
        var fourth = ReplayedSale with { Revision = "Revision 4" };
        var fifth = ReplayedSale with { Revision = "Revision 5", Paid = 51m };

        foreach (var first in new[] { true, false })
        {
            Assert.EndsWith(Raised, await Drawn(4, null, first, fourth), StringComparison.Ordinal);
            Assert.EndsWith(Raised, await Drawn(null, 4, first, fifth), StringComparison.Ordinal);
            Assert.DoesNotContain("48.00", await Drawn(null, 4, first, fourth), StringComparison.Ordinal);
        }

        Assert.EndsWith("18:46.50 21:46.50 22:46.50 23:46.50", await Drawn(null, null, true, fourth), StringComparison.Ordinal);
        Assert.EndsWith("18:47.50 21:47.50 22:47.50 23:47.50", await Drawn(null, null, true, fifth), StringComparison.Ordinal);
    }

    // A second finished trade, OTH over the same prices, bought on the same open and sold at the open of 25 Sep, stored by the same
    // account on the S&P 600.
    internal static void SecondReplayedTradeStored(TemporaryStore store)
    {
        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) SELECT 'OTH', session_date, open, high, low, close, raw_close, volume, source, observed_at FROM bar WHERE ticker = 'RPL';");
        NightStored(
            store,
            "SML",
            "states-sold",
            StatesDay,
            AccountSettings.Example,
            $"0, '{SetupNames.WhoOf("breakout", "S&P 600")}', 'OTH', '2026-09-15', 'sold', 'breakout', NULL, 0, NULL, '2026-09-25', '2026-09-16', '50.00', 100, '47.20', 'its stop', 'stop', NULL, 0, NULL, 0, NULL, '48', '60', '100 shares, -$290.00', 'Sold on 25 Sep at $47.20, 100 shares: its stop'");
    }

    // The two finished trades whose accounts the operator had written again, over prices of their own days, as a night of 22 Dec
    // stored them: the dip's NTNX sold on its time limit, and the Fundamentals holding AES sold as it left the index.
    internal static void ToldAgainTradesStored(TemporaryStore store)
    {
        foreach (var (ticker, day, open, high, low, close) in new[]
        {
            ("NTNX", "2026-11-02", "67.06", "67.52", "64.36", "64.43"), ("NTNX", "2026-11-03", "63.88", "65.10", "63.50", "64.68"),
            ("NTNX", "2026-11-04", "64.40", "64.90", "63.20", "63.71"), ("NTNX", "2026-11-05", "62.00", "62.10", "58.20", "58.55"),
            ("NTNX", "2026-11-06", "58.60", "59.30", "57.90", "58.37"), ("NTNX", "2026-11-09", "58.37", "60.63", "58.07", "59.49"),
            ("AES", "2026-11-04", "14.90", "14.95", "14.88", "14.90"), ("AES", "2026-11-05", "14.92", "14.96", "14.90", "14.93"),
            ("AES", "2026-11-06", "14.90", "14.92", "14.85", "14.87"), ("AES", "2026-11-18", "14.98", "15.03", "14.97", "15.02"),
            ("AES", "2026-11-30", "15.02", "15.05", "15.01", "15.03"), ("AES", "2026-12-01", "15.04", "15.05", "15.03", "15.04"),
        })
        {
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('{ticker}', '{day}', '{open}', '{high}', '{low}', '{close}', '{close}', 1000, 'constructed', '{day}T21:00:00Z');");
        }

        NightStored(
            store,
            "MID",
            "states-december",
            "2026-12-22",
            AccountSettings.Example,
            "0, 'Short-term dip on the S&P 400', 'NTNX', '2026-11-02', 'sold', 'dip', NULL, 0, NULL, '2026-11-09', '2026-11-03', '63.88', 136, '59.49', 'its time limit', 'time', NULL, 0, NULL, 0, NULL, '57.13', NULL, '136 shares, -$597.04', 'Sold on 9 Nov at $59.49, 136 shares: its time limit'");
        NightStored(
            store,
            "GSPC",
            "states-december",
            "2026-12-22",
            AccountSettings.Example,
            "0, 'Getting stronger as a business on the S&P 500', 'AES', '2026-11-04', 'sold', 'improving', NULL, 0, NULL, '2026-12-01', '2026-11-05', '14.92', 305, '15.04', 'left the index', 'left the index', NULL, 0, NULL, 0, NULL, '14.82', '15.07', '305 shares, +$36.60', 'Sold on 1 Dec at $15.04, 305 shares: left the index'");
    }

    [Fact]
    public async Task AReplaysPageDrawsTheTradeDayByDayWithItsResultAsEveryOtherPageStatesIt()
    {
        using var store = StatesStore();

        ReplayedTradeStored(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var address = SinglePageApp.ReplayHref(ReplayedSale)!;

        Assert.StartsWith("#/paper/replay/", address, StringComparison.Ordinal);
        Assert.EndsWith("?universe=400", address, StringComparison.Ordinal);

        var page = WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!));

        Assert.Contains("Bought 16 Sep at $50.00, sold 23 Sep at $48.40", page, StringComparison.Ordinal);
        Assert.Contains("<span>Result</span><b class=\"loss\">-$170</b><span><span class=\"loss\">-3.2%</span> in price, on $5,000</span>", Plainly(page), StringComparison.Ordinal);

        // It lost $1.60 a share of the $4.00 a share its plan risked, $400 over its 100 shares.
        Assert.Contains("<b class=\"loss\">-$0.40</b><span>at risk if sold at its stop: $400</span>", Plainly(page), StringComparison.Ordinal);
        Assert.Contains("<span>Held</span><b>6</b>", page, StringComparison.Ordinal);
        Assert.Contains("<span>The index, same days</span><b><span class=\"loss\">-2.0%</span></b><span>buying the S&P 400 fund instead, at the close before this was bought</span>", Plainly(page), StringComparison.Ordinal);
        Assert.Contains("It ended $210.00 worse than it would have at its trailing stop.", page, StringComparison.Ordinal);
        Assert.Contains("the strategy's account, revision 4", page, StringComparison.Ordinal);
        Assert.Contains($"data-state=\"sold\" data-key=\"{OrderStatuses.Key(ReplayedSale.Who, "RPL", Sep(15))}\"", page, StringComparison.Ordinal);

        // The bar between a stop and a take-profit is a held trade's, and this one is sold.
        Assert.DoesNotContain("ot-track", page, StringComparison.Ordinal);

        // Fourteen days, a candle and a row each, opened on the day it sold, whose row alone is marked.
        Assert.Equal(14, Regex.Count(page, "<g class=\"rpl-candle"));
        Assert.Equal(14, Regex.Count(page, "<tr data-rpl-day="));
        Assert.Equal("2026-09-23", Assert.Single(Regex.Matches(page, "data-on=\"([^\"]+)\"[^>]* class=\"cur\"")).Groups[1].Value);
        Assert.Contains("<h3 data-rpl-said=\"head\">Day 6 of the trade · Wed 23 Sep</h3>", page, StringComparison.Ordinal);
        Assert.Contains("max=\"13\" value=\"10\"", page, StringComparison.Ordinal);

        // Its stop's three levels and its take-profit's one, the buy, the close that decided it and the sale.
        Assert.Equal(["46", "48", "50.5"], Regex.Matches(page, "<line class=\"rpl-stop\" data-level=\"([^\"]+)\"").Select(one => one.Groups[1].Value));
        Assert.Equal(["60"], Regex.Matches(page, "<line class=\"rpl-take\" data-level=\"([^\"]+)\"").Select(one => one.Groups[1].Value));
        Assert.Equal(1, Regex.Count(page, "<circle class=\"rpl-decided\" cx=\"[^\"]+\" cy=\"[^\"]+\" r=\"6\""));
        Assert.Contains("closed under its stop</span>", page, StringComparison.Ordinal);
        Assert.Contains("data-story=\"waits\"", page, StringComparison.Ordinal);

        // The bar's menu shows the trade's own index, and an index chosen opens that index's closed trades.
        Assert.Contains("data-page-index=\"400\" data-index-route=\"#/paper/closed\"", page, StringComparison.Ordinal);

        // An address naming no finished trade, an open one's among them, says so.
        var open = new OrderStatus("MID", ReplayedSale.Who, "M3", new(2026, 9, 28), OrderStatus.Sold) { BoughtOn = new(2026, 9, 29), On = new(2026, 10, 1) };

        Assert.Contains("data-no-replay", await client.GetStringAsync(SinglePageApp.ServerRouteOf(SinglePageApp.ReplayHref(open)!)!), StringComparison.Ordinal);
    }

    // Worked by hand: two revisions of Breakout each bought RPL of the night of 15 Sep. Revision 4's 100 shares went from $50.00 on
    // 16 Sep to $48.40 on 23 Sep, a loss of $160 before costs; revision 5's 50 went from $52.00 on 17 Sep to $48.00 on 24 Sep, a loss
    // of $200. Each opens on its own figures, and an address kept from before it named a revision opens the first.
    [Fact]
    public async Task TwoRevisionsTradesOfOneListingOpenTwoReplays()
    {
        using var store = StatesStore();

        ReplayedTradeStored(store);

        var fourth = ReplayedSale with { Revision = "Revision 4" };
        var fifth = ReplayedSale with { Revision = "Revision 5", BoughtOn = Sep(17), Paid = 52m, On = Sep(24), SoldAt = 48m, Shares = 50, Money = "50 shares, -$200.00" };

        store.Execute(
            "INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, ranged, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, bought_again, revision, replaced, stop, take_profit, money, words, written_at) "
            + "SELECT run_id, session_date, account_size, risk_percent, position_cap, index_code, 7, who, ticker, listed, kind, family, ranged, '2026-09-24', '2026-09-17', '52.00', 50, '48.00', reason, raw_reason, 0, 'Revision 5', 0, stop, take_profit, '50 shares, -$200.00', 'Sold on 24 Sep at $48.00, 50 shares: its trailing stop', written_at "
            + "FROM plan_state WHERE run_id = 'states-sold' AND ticker = 'RPL';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var (first, second) = (SinglePageApp.ReplayHref(fourth)!, SinglePageApp.ReplayHref(fifth)!);

        Assert.NotEqual(first, second);
        Assert.EndsWith("?universe=400&revision=Revision%205", second, StringComparison.Ordinal);

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!));

        foreach (var (address, revision, bought, other) in new[]
        {
            (first, "revision 4", "Bought 16 Sep at $50.00, sold 23 Sep at $48.40", "$52.00"),
            (second, "revision 5", "Bought 17 Sep at $52.00, sold 24 Sep at $48.00", "sold 23 Sep"),
            (first.Split('&')[0], "revision 4", "Bought 16 Sep at $50.00, sold 23 Sep at $48.40", "$52.00"),
        })
        {
            var page = await Page(address);

            Assert.Contains(bought, page, StringComparison.Ordinal);
            Assert.Contains("the strategy's account, " + revision, page, StringComparison.Ordinal);
            Assert.DoesNotContain(other, page, StringComparison.Ordinal);
        }
    }

    static string Plainly(string html) => Regex.Replace(html, " data-(?:fact|signed|as-worded)(?:=\"[^\"]*\")?", string.Empty);

    // The trade's replay opens from its row among the closed trades, from its card on the stock's page and from the night it sold
    // on; an open trade and the operator's own have none.
    [Fact]
    public void ATradeSoldIsLinkedToItsReplayAndNoOtherIs()
    {
        var link = "<a class=\"rpl-link\" data-replay-link href=\"" + WebUtility.HtmlEncode(SinglePageApp.ReplayHref(ReplayedSale)!) + "\">Day by day</a>";

        Assert.Contains(link, SinglePageApp.WhyCell(ReplayedSale, "Sold"), StringComparison.Ordinal);
        Assert.Null(SinglePageApp.ReplayHref(ReplayedSale with { Kind = OrderStatus.Bought }));
        Assert.Null(SinglePageApp.ReplayHref(ReplayedSale with { Who = MarkRenderer.YourOwnTrade, Family = null }));
        Assert.DoesNotContain("rpl-link", SinglePageApp.WhyCell(null, "Sold"), StringComparison.Ordinal);

        var changed = new NightChangesView("S&P 400", Sep(23), Sep(22), [new(new(NightChanges.Sold, ReplayedSale, ReplayedSale), "its account", null)], null, null);

        Assert.Contains(link, new MarkRenderer().NightChangesCard(changed), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStocksSoldCardLinksItsReplayAndTheClosedTradesRowDoes()
    {
        using var store = StatesStore();

        ReplayedTradeStored(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var href = WebUtility.HtmlEncode(SinglePageApp.ReplayHref(ReplayedSale with { Revision = "Revision 4" })!);

        Assert.Contains("data-replay-link href=\"" + href + "\"", await client.GetStringAsync(SinglePageApp.ServerRouteOf(SinglePageApp.ChartHref("RPL"))!), StringComparison.Ordinal);
    }

    // The slider, the arrows and play move the chart's line, the day's box and the table's row together, each read off one row: one
    // day back from the sale is the close under its stop, the first day is before the buy with no stop and nothing held.
    [Fact]
    public async Task TheStepsMoveTheChartsLineTheDaysBoxAndTheTablesRowTogether()
    {
        using var store = StatesStore();

        ReplayedTradeStored(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            if (!url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal))
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the replay went undriven");

        const string Read = """
            (async () => {
              for (let tries = 0; tries < 300 && !document.querySelector('[data-rpl-box]'); tries++) { await new Promise((done) => setTimeout(done, 50)); }
              await new Promise((done) => setTimeout(done, 200));
              const read = () => {
                const row = document.querySelectorAll('tr.cur[data-rpl-day]');
                const line = document.querySelector('[data-rpl-cursor]');
                return [row.length, row[0].getAttribute('data-on'), line.getAttribute('x1') === row[0].getAttribute('data-x') && line.getAttribute('x2') === line.getAttribute('x1'), document.querySelector('[data-rpl-place]').textContent, document.querySelector('[data-rpl-box]').innerText.replace(/\s+/g, ' ').trim()].join(' | ');
              };
              const drawn = [document.querySelector('[data-rpl-box]').innerHTML];
              const seen = [read()];
              document.querySelector('[data-rpl-step="-1"]').click();
              seen.push(read());
              document.querySelector('[data-rpl-step="1"]').click();
              drawn.push(document.querySelector('[data-rpl-box]').innerHTML);
              const slide = document.querySelector('[data-rpl-slide]');
              slide.value = '0';
              slide.dispatchEvent(new Event('input', { bubbles: true }));
              seen.push(read());
              document.querySelector('[data-rpl-step="-1"]').click();
              seen.push(read());
              slide.value = '12';
              slide.dispatchEvent(new Event('input', { bubbles: true }));
              const play = document.querySelector('[data-rpl-play]');
              play.click();
              const playing = play.textContent;
              await new Promise((done) => setTimeout(done, 1800));
              seen.push(playing + ' then ' + play.textContent + ' at ' + slide.value);
              return JSON.stringify({ seen: seen, same: drawn[0] === drawn[1], current: document.querySelector('a[aria-current="page"]').textContent });
            })()
            """;

        using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/" + SinglePageApp.ReplayHref(ReplayedSale)!, SiteCopy.Windows[0], Read));

        Assert.Equal(
            [
                "1 | 2026-09-23 | true | Day 6 of the trade | Day 6 of the trade · Wed 23 Sep Opened $48.40 Low · high $47.50 · $49.00 Closed $47.90 Its stop $50.50 Its take-profit $60.00 The trade then before trading costs -$160.00 · -3.2% of cost Sold at the open, $48.40",
                "1 | 2026-09-22 | true | Day 5 of the trade | Day 5 of the trade · Tue 22 Sep Opened $51.00 Low · high $49.00 · $51.20 Closed $49.20 Its stop $50.50 Its take-profit $60.00 The trade then before trading costs -$80.00 · -1.6% of cost Closed under its stop",
                "1 | 2026-09-09 | true | Before the buy | Before the buy · Wed 9 Sep Opened $46.50 Low · high $46.00 · $47.50 Closed $47.00",
                "1 | 2026-09-09 | true | Before the buy | Before the buy · Wed 9 Sep Opened $46.50 Low · high $46.00 · $47.50 Closed $47.00",
                "Pause then Play at 13",
            ],
            driven.RootElement.GetProperty("seen").EnumerateArray().Select(one => one.GetString()));
        Assert.True(driven.RootElement.GetProperty("same").GetBoolean(), "a day stepped back to reads another way than it was drawn");
        Assert.Equal(SinglePageApp.PaperClosedEntry, driven.RootElement.GetProperty("current").GetString());
    }

    // The account's three states: its sentences with the facts each rests on, why none could be written, and not written yet.
    // see: A finished trade's account is written by the local model from figures code supplies
    [Fact]
    public void AReplaysAccountIsDrawnInItsThreeStates()
    {
        var replay = TradeReplays.Of(ReplayedSale, ReplayedSessions, ReplayedStops)!;
        var at = new DateTimeOffset(2026, 9, 23, 20, 52, 0, TimeSpan.Zero);
        string Drawn(StoredTradeStory? story) => WebUtility.HtmlDecode(new MarkRenderer().ReplayCards(new ReplayView(replay, "Replay Holdings", string.Empty, "S&P 400", -0.02, 63, story)));

        Assert.Contains("data-story=\"waits\">Not written yet. A finished trade's account is written at the 4:40 pm run, Monday to Saturday, newest trade first.", Drawn(null), StringComparison.Ordinal);
        Assert.Contains("trading days of its 63", Drawn(null), StringComparison.Ordinal);

        var refused = Drawn(new StoredTradeStory(["a"], null, TradeStoryPrompt.FigureNotHeld, 4, "a-model", at));

        Assert.Contains("data-story=\"not-written\">No account could be written for this trade. The local model was asked 4 times, and its last answer was refused for a figure the facts it names do not hold, so none is shown.", refused, StringComparison.Ordinal);

        var written = Drawn(new StoredTradeStory(
            ["Bought RPL on 16 Sep at $50.00", "Sold RPL on 23 Sep at $48.40, 3.2% below"],
            new([new("It bought RPL on 16 Sep at $50.00.", [1])], [new("It sold 3.2% below what it paid.", [1, 2])]),
            null, 1, "a-model", at));

        // Two sentences, three figures: a date, a price and a percentage; written at 4:52 pm in New York.
        Assert.Contains("<p data-as-filed>It bought RPL on 16 Sep at $50.00.\u00A0<sup>[1]</sup></p><p data-as-filed>It sold 3.2% below what it paid.\u00A0<sup>[1][2]</sup></p>", written, StringComparison.Ordinal);
        Assert.Contains("<ol class=\"rpl-facts\"><li>Bought RPL on 16 Sep at $50.00</li><li>Sold RPL on 23 Sep at $48.40, 3.2% below</li></ol>", written, StringComparison.Ordinal);
        Assert.Contains("data-figures=\"3\"", written, StringComparison.Ordinal);
        Assert.Contains("Written 23 Sep 2026, 4:52 pm ET by the local model · 3 figures, each checked.", written, StringComparison.Ordinal);
    }

    // The stop's and the take-profit's names are the page's own labels over the chart rather than words inside the drawing, each at
    // its line's height and at the left of what the chart has in view: a narrow screen's chart scrolls and opens on the day of the
    // sale, and the script moves the labels with it, so neither is cut off at its left edge at any width.
    [Fact]
    public void AReplaysLevelsAreNamedInViewHoweverItsChartIsScrolled()
    {
        var cards = WebUtility.HtmlDecode(new MarkRenderer().ReplayCards(new ReplayView(TradeReplays.Of(ReplayedSale, ReplayedSessions, ReplayedStops)!, null, string.Empty, "S&P 400", null, null, null)));
        var plot = Regex.Match(cards, "<div class=\"rpl-plot\"><svg .*?</svg>(?<said>.*?)</div></div>", RegexOptions.Singleline);

        Assert.True(plot.Success, "the chart draws no plot holding its labels beside the drawing");
        Assert.DoesNotContain("-said", Regex.Match(cards, "<svg viewBox.*?</svg>", RegexOptions.Singleline).Value, StringComparison.Ordinal);
        Assert.Equal(
            [("rpl-stop", "its stop $46.00"), ("rpl-take", "its take-profit $60.00")],
            Regex.Matches(plot.Groups["said"].Value, "<span class=\"rpl-said [^\"]+\" data-rpl-said=\"(?<mark>[^\"]+)\" style=\"top:[\\d.]+%;left:calc\\(var\\(--rpl-scroll, 0px\\) \\+ [\\d.]+% \\+ 6px\\)\">(?<words>[^<]+)</span>").Select(one => (one.Groups["mark"].Value, one.Groups["words"].Value)));

        Assert.Contains(".rpl-plot{position:relative}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(".rpl-said{position:absolute;", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(".rpl-chart{overflow-x:auto}.rpl-plot{min-width:620px}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains("chart.style.setProperty('--rpl-scroll', chart.scrollLeft + 'px');", SinglePageApp.ReplayScript, StringComparison.Ordinal);
        Assert.Contains("screen.addEventListener('scroll', (event) => {", SinglePageApp.ReplayScript, StringComparison.Ordinal);
    }

    // The account stands as the check passed it: a sentence the page would otherwise put into the reader's words, a setup, a book and
    // a date as the store keeps it, comes through the step every page is sent by unchanged, on its own and in the whole replay,
    // where the same sentence in the page's own words is put into the reader's.
    // see: The build's own words are put into the reader's words from one list as a page is sent
    // see: A finished trade's account is written by the local model from figures code supplies
    [Fact]
    public void AReplaysWrittenAccountIsSentAsTheCheckPassedIt()
    {
        const string Planted = "The setup bought 357 shares on 2026-12-10 at $28.04 and the book sold them at $25.53, a loss of $900.53.";
        var replay = TradeReplays.Of(ReplayedSale, ReplayedSessions, ReplayedStops)!;
        var story = new StoredTradeStory(["Bought RPL on 16 Sep at $50.00"], new([new(Planted, [1])], [new("It sold.", [1])]), null, 1, "a-model", new DateTimeOffset(2026, 9, 23, 20, 52, 0, TimeSpan.Zero));
        var cards = new MarkRenderer().ReplayCards(new ReplayView(replay, "Replay Holdings", string.Empty, "S&P 400", -0.02, 63, story));

        Assert.Contains(Planted, WebUtility.HtmlDecode(PageWords.Sent(cards)), StringComparison.Ordinal);
        Assert.Contains(Planted, WebUtility.HtmlDecode(PageWords.Sent("<div class=\"rpl-story\" data-story=\"written\"><p" + ReaderText.AsFiledMark + ">" + Planted + "</p></div>")), StringComparison.Ordinal);
        Assert.DoesNotContain(Planted, WebUtility.HtmlDecode(PageWords.Sent("<div><p>" + Planted + "</p></div>")), StringComparison.Ordinal);
    }

    // The read-only copy holds no replay, and the link to one is not shown there rather than left as words that open nothing.
    [Fact]
    public void TheReadOnlyCopyShowsNoLinkToAReplayItDoesNotHold()
    {
        var copied = SiteCopy.Relink(SinglePageApp.WhyCell(ReplayedSale, "Sold"), "#/paper/closed", new HashSet<string>(StringComparer.Ordinal));

        Assert.Matches("<a[^>]*class=\"rpl-link not-held\"", copied);
        Assert.DoesNotContain("#/paper/replay", copied, StringComparison.Ordinal);
        Assert.Contains(".rpl-link.not-held{display:none}", Stylesheet.Css, StringComparison.Ordinal);
    }
}
