using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's correction of 2026-12-01: one read answers every order's and trade's state, and Home, Plans, Paper
// trading and the picks proof read it in each state a night passes through: the day's bars stored and no fill written; the
// rules' fills written and the night not finished; and the night finished. Until the night's order changes write the day,
// every order still waiting or bought that day is not recorded yet, never not bought and never bought; once they do, a stock
// the account bought that day leaves the waiting list and stands in a group of its own above it.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
public partial class ReadSurface
{
    const string StatesDay = "2026-10-05";

    // The S&P 400's night of 2 Oct as PlanTradesStore lists it, its order changes written that night, and the night of 5 Oct
    // listed with M1's bar: M1, listed on 2 Oct to buy at 48.00, its day's low 47.80 under it.
    static TemporaryStore StatesStore()
    {
        var store = PlanTradesStore();

        store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-20261002', '2026-10-02', 'new', -1, '', '', '', 'None tonight', 0, '2026-10-03T02:00:00Z', NULL);");
        store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZ', '{StatesDay}', '[]', 0, '{{}}', '[]');");
        store.Execute($"INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('M1', '{StatesDay}', '48.5', '49.5', '47.8', '49.2', '49.2', 1000, 'eod', '2026-10-05T22:00:00Z');");

        // The 4:30 pm check read M1's low at 47.80, at or under its buy price of 48.00.
        store.Execute(
            "INSERT INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, held_since, price, floor_price, open, low, high, last, quoted_at, state, asked, checked_at) VALUES " +
            $"('fill-check-1', '{StatesDay}', '16:30', 'MID', 'buy', '{SetupNames.WhoOf("breakout", "S&P 400")}', 'M1', '{IndexNight}', NULL, '48', NULL, '48.5', '47.8', '49.5', '49.2', '2026-10-05T20:30:00Z', 'reached', 1, '2026-10-05T21:30:00Z');");

        return store;
    }

    static void FillM1(TemporaryStore store) =>
        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at) " +
            $"SELECT 'index_rule_trade', 'MID', candidate, 'M1', session_date, '{StatesDay}', '48', NULL, NULL, NULL, NULL, NULL, NULL, '2026-10-05T21:00:00Z' " +
            $"FROM index_rule_trade WHERE ticker = 'M1' AND session_date = '{IndexNight}';");

    static void WriteTheNight(TemporaryStore store) =>
        store.Execute($"INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-20261005', '{StatesDay}', 'new', -1, '', '', '', 'None tonight', 0, '2026-10-06T02:00:00Z', NULL);");

    // Home, both of Paper trading's tabs, Plans and Reached today on 5 Oct for the S&P 400, each held to the one read by the
    // picks proof's states part.
    static async Task<(string Home, string Waiting, string Recent, string Reached, IReadOnlyList<EquityBrief.Core.Paper.PicksProofLine> Proof)> StatePagesAsync(TemporaryStore store, OrderStatusBook book)
    {
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var home = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home?universe=400"));
        var waiting = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper?universe=400&rule=breakout&tab=" + MarkRenderer.WaitingTab));
        var recent = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper?universe=400&tab=" + MarkRenderer.RecentTab));
        var plans = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/tonight?universe=400"));
        var open = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper?universe=400&rule=breakout&tab=" + MarkRenderer.OpenTab));

        // A trade the account's walk holds that the night has not finished writing is marked so in the open trades.
        Assert.All(Blocks(open, "<tr data-ticker=\"M1\" data-listed=\"[^\"]*\" data-take-profit=\"[^\"]*\"[^>]*>"), row => Assert.Contains($"data-state=\"{(book.Recorded ? OrderStatus.Bought : OrderStatus.NotRecorded)}\"", row, StringComparison.Ordinal));
        var reached = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/reached?universe=400&{EquityBrief.Web.App.SinglePageApp.ReachedDayKey}={StatesDay}"));

        return (home, waiting, recent, reached, PicksProof.States("MID", [("Home", home), ("Paper trading's waiting tab", waiting), ("Paper trading's last 5 trading days", recent), ("Plans", plans), ("Paper trading's open trades", open), (PicksProof.ReachedPage, reached)], book));
    }

    // Reached today's Recorded cell for M1's buy.
    static string RecordedOfM1(string reached) =>
        Assert.Single(Blocks(reached, "<td class=\"rt-rec\"[^>]*data-key=\"[^\"]*\\|M1\\|[^\"]*\">.*?</td>"));

    [Fact]
    public async Task EveryPageReadsEachOrdersStateFromTheOneReadInEachStateOfTheNight()
    {
        using var store = StatesStore();
        var day = DateOnly.Parse(StatesDay, System.Globalization.CultureInfo.InvariantCulture);
        var listed = DateOnly.Parse(IndexNight, System.Globalization.CultureInfo.InvariantCulture);
        var who = SetupNames.WhoOf("breakout", "S&P 400");
        Task<OrderStatusBook> Read() => new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("MID", day, AccountSettings.Example);

        // The day's bars stored and no fill written: M1 and M2 wait on the night, not recorded yet; M3, bought on 29 Sep, stays
        // bought. Home draws M1 and M2 among the waiting, each saying so, and no group of the day's buys.
        var stored = await Read();

        Assert.False(stored.Recorded);
        Assert.Equal(OrderStatus.NotRecorded, stored.OfFamily("breakout", "M1", listed)!.Kind);
        Assert.Equal(OrderStatus.NotRecorded, stored.OfFamily("breakout", "M2", new DateOnly(2026, 9, 30))!.Kind);
        Assert.Equal(OrderStatus.Bought, stored.OfFamily("breakout", "M3", new DateOnly(2026, 9, 28))!.Kind);

        var (home, waiting, recent, reached, proof) = await StatePagesAsync(store, stored);

        Assert.Empty(proof);
        Assert.Contains($"data-state=\"not-recorded\" data-key=\"{OrderStatuses.Key(who, "M1", listed)}\"", home, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"wo-state\">{OrderStatuses.NotRecordedLabel}</span>", home, StringComparison.Ordinal);
        Assert.DoesNotContain("data-group=\"bought-today\"", home, StringComparison.Ordinal);
        Assert.Contains($"data-state=\"not-recorded\" data-key=\"{OrderStatuses.Key(who, "M1", listed)}\"", waiting, StringComparison.Ordinal);
        Assert.DoesNotContain("<tr data-ticker=\"M1\" data-kind=\"bought\"", recent, StringComparison.Ordinal);
        Assert.Contains($">{OrderStatuses.NotRecordedLabel}</td>", RecordedOfM1(reached), StringComparison.Ordinal);
        Assert.DoesNotContain("Not bought", RecordedOfM1(reached), StringComparison.Ordinal);

        // The rules' fills written and the night not finished: M1's fill is stored, and every page still says not recorded yet,
        // never bought and never not bought.
        FillM1(store);

        var filled = await Read();

        Assert.False(filled.Recorded);
        Assert.Equal(OrderStatus.NotRecorded, filled.OfFamily("breakout", "M1", listed)!.Kind);

        (home, waiting, recent, reached, proof) = await StatePagesAsync(store, filled);

        Assert.Empty(proof);
        Assert.Contains($"data-state=\"not-recorded\" data-key=\"{OrderStatuses.Key(who, "M1", listed)}\"", home, StringComparison.Ordinal);
        Assert.DoesNotContain("data-group=\"bought-today\"", home, StringComparison.Ordinal);
        Assert.DoesNotContain("<tr data-ticker=\"M1\" data-kind=\"bought\"", recent, StringComparison.Ordinal);
        Assert.Contains($">{OrderStatuses.NotRecordedLabel}</td>", RecordedOfM1(reached), StringComparison.Ordinal);

        // The night finished: the account bought M1 on 5 Oct at 48.00. It leaves the waiting list and stands in the group of
        // the day's buys with its own chip and card, the day and the price said once in its box, and Paper trading lists it.
        WriteTheNight(store);

        var finished = await Read();
        var m1 = finished.OfFamily("breakout", "M1", listed)!;

        Assert.True(finished.Recorded);
        Assert.Equal((OrderStatus.Bought, day, 48m), (m1.Kind, m1.BoughtOn!.Value, m1.Paid!.Value));
        Assert.NotNull(m1.Shares);
        Assert.Equal(OrderStatus.Waiting, finished.OfFamily("breakout", "M2", new DateOnly(2026, 9, 30))!.Kind);

        (home, waiting, recent, reached, proof) = await StatePagesAsync(store, finished);

        Assert.Empty(proof);
        Assert.Contains("Bought at $48.00", RecordedOfM1(reached), StringComparison.Ordinal);
        Assert.Contains("data-state=\"bought\"", RecordedOfM1(reached), StringComparison.Ordinal);
        Assert.Contains("<p class=\"list-count wo-title\">Bought on 5 Oct (1)</p>", home, StringComparison.Ordinal);
        Assert.Contains("<span role=\"listitem\" class=\"bt-chip\" data-ticker=\"M1\" data-family=\"breakout\">M1 bought at $48.00</span>", home, StringComparison.Ordinal);
        var card = Assert.Single(Blocks(home, "<article class=\"bt-card fam-edge\" data-family=\"breakout\" data-ticker=\"M1\".*?</article>"));

        Assert.Single(Blocks(card, "Bought on 5 Oct at \\$48\\.00"));
        Assert.DoesNotContain("wo-bar", card, StringComparison.Ordinal);
        Assert.DoesNotContain("wo-odds", card, StringComparison.Ordinal);
        Assert.Contains("data-plan=\"stop\"", card, StringComparison.Ordinal);
        Assert.Contains("<p class=\"list-count wo-title\" data-wo-title>Waiting to buy (1)</p>", home, StringComparison.Ordinal);
        Assert.DoesNotContain("<article class=\"wo-card fam-edge\" data-family=\"breakout\" data-ticker=\"M1\"", home, StringComparison.Ordinal);
        Assert.Contains("<tr data-ticker=\"M1\" data-kind=\"bought\"", recent, StringComparison.Ordinal);
    }

    // Reached today's Recorded words for each state the one read answers, worked by hand: a buy the account made with its
    // shares and money; one the account did not buy by its reason; one still waiting; a take-profit read reached that the
    // account did not sell, saying so; a stop below at a check on a trade still open; a sale on its stop; and no state, or the
    // night not finished, as not recorded yet.
    [Fact]
    public void ReachedTodaysRecordedWordsAreTheAccountsForEachStateTheOneReadAnswers()
    {
        var listed = new DateOnly(2026, 11, 30);
        var day = new DateOnly(2026, 12, 1);
        OrderStatus Of(string kind) => new("GSPC", "Bounce in an uptrend on the S&P 500", "ELV", listed, kind);
        var slot = new TimeOnly(10, 0);
        var buy = EquityBrief.Core.Quotes.ReachChecks.Buy;
        var reached = EquityBrief.Core.Quotes.ReachChecks.Reached;
        EquityBrief.Core.Quotes.ReachRecord Record(string kind, string state, OrderStatus? status) =>
            EquityBrief.Core.Quotes.ReachRecords.Of(kind, state, false, kind == buy ? 375.74m : 400m, kind == buy ? 374.62m : 401m, slot, status);

        // 26 shares at 375.74 cost 9,769.24, and at a stop of 360 risk 26 x 15.74 = 409.24.
        var bought = Record(buy, reached, Of(OrderStatus.Bought) with { BoughtOn = day, Paid = 375.74m, Shares = 26, Money = "26 shares, $9,769, risking $409" });

        Assert.Equal(("Bought at $375.74: 26 shares, $9,769, risking $409", 375.74m, OrderStatus.Bought, "bought"), (bought.Words, bought.Price!.Value, bought.Status, bought.Recorded));
        Assert.Equal("Not bought: no cash at the open", Record(buy, reached, Of(OrderStatus.NotBought) with { Reason = "no cash at the open" }).Words);
        // An order still waiting and a trade still open state their shares and money as a buy and a sale do: on the night of
        // 4 Dec 2026 Reached today drew 114 of them with neither.
        // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
        var waiting = Of(OrderStatus.Waiting) with { Shares = 26, Money = "26 shares, $9,769, risking $409" };

        Assert.Equal(
            ("Not bought: still waiting: 26 shares, $9,769, risking $409", "The 10 am check read its day's low at $374.62, at or under its buy price of $375.74, and the account did not buy it."),
            (Record(buy, reached, waiting).Words, Record(buy, reached, waiting).Otherwise));
        Assert.Equal(EquityBrief.Core.Quotes.ReachRecords.StillWaiting, Record(buy, reached, Of(OrderStatus.Waiting)).Words);

        var open = Of(OrderStatus.Bought) with { BoughtOn = listed, Paid = 380m, Shares = 26, Money = "26 shares, $9,880, risking $520" };

        // A take-profit a check read reached and still open is no difference: the account sells only after a close at or above
        // it, at the next open.
        // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
        Assert.Equal(
            ("Still open: 26 shares, $9,880, risking $520", (string?)null, "open"),
            (Record(EquityBrief.Core.Quotes.ReachChecks.TakeProfit, reached, open).Words, Record(EquityBrief.Core.Quotes.ReachChecks.TakeProfit, reached, open).Otherwise, Record(EquityBrief.Core.Quotes.ReachChecks.TakeProfit, reached, open).Recorded));
        Assert.Equal("Still open: closed above its stop: 26 shares, $9,880, risking $520", Record(EquityBrief.Core.Quotes.ReachChecks.Stop, EquityBrief.Core.Quotes.ReachChecks.Below, open).Words);

        // A trade still open after a day it closed under its stop, as WST closed at $359.82 under its $362.68 on 8 Dec 2026, sells
        // at the next open and says so; one closing on its stop closed above it, since it sells only after a close below.
        // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
        EquityBrief.Core.Quotes.ReachRecord Closed(decimal close, OrderStatus status, string state) =>
            EquityBrief.Core.Quotes.ReachRecords.Of(EquityBrief.Core.Quotes.ReachChecks.Stop, state, false, 400m, 399m, slot, status, close);

        Assert.Equal("Still open: closed under its stop, sells at the next open: 26 shares, $9,880, risking $520", Closed(399.82m, open, EquityBrief.Core.Quotes.ReachChecks.Below).Words);
        Assert.Equal("Still open: closed above its stop: 26 shares, $9,880, risking $520", Closed(400m, open, EquityBrief.Core.Quotes.ReachChecks.Below).Words);

        // A stop no check read crossed sells at the next open after a close under it, and the heavyweights' book at that close.
        var unseen = open with { Kind = OrderStatus.Sold, On = day, SoldAt = 401m, Reason = "its stop", Money = "26 shares, $26.00" };

        Assert.Equal("No check read it under its stop, and the account sold it at the next open after a close under it.", Closed(399m, unseen, EquityBrief.Core.Quotes.ReachChecks.NotYet).Otherwise);
        Assert.Equal("No check read it under its stop, and the account sold it at that day's close under it.", Closed(399m, unseen with { Family = EquityBrief.Core.Families.HeavyweightRule.Name }, EquityBrief.Core.Quotes.ReachChecks.NotYet).Otherwise);

        // Sold on its stop at 359: 26 x (359 - 380) = -546.00 less no round trip.
        var sold = Record(EquityBrief.Core.Quotes.ReachChecks.Stop, EquityBrief.Core.Quotes.ReachChecks.Below, open with { Kind = OrderStatus.Sold, On = day, SoldAt = 359m, Reason = "its stop", Money = "26 shares, -$546.00" });

        Assert.Equal(("Closed under its stop, sold at $359.00: 26 shares, -$546.00", true), (sold.Words, sold.Sold));
        Assert.Equal((OrderStatuses.NotRecordedLabel, OrderStatus.NotRecorded), (Record(buy, reached, null).Words, Record(buy, reached, null).Status));
        Assert.Equal(OrderStatuses.NotRecordedLabel, Record(buy, reached, Of(OrderStatus.NotRecorded) with { On = day }).Words);
    }

    // A trade an earlier night recorded as bought and the day sold, as LZB was on 3 Dec 2026: until the night's order changes are
    // written it reads not recorded yet and is never drawn among the orders still to buy, and once they are it is sold. An order
    // still waiting, unrecorded the same, stays among them.
    [Fact]
    public void ATradeSoldOnTheDayIsNeverDrawnAsAnOrderStillToBuyWhileTheNightWrites()
    {
        var night = new DateOnly(2026, 12, 3);
        var listed = new DateOnly(2026, 11, 19);
        var bought = new DateOnly(2026, 11, 20);
        PlannedTradeRow Row(string ticker, DateOnly? filled) => new("the live Strong earnings on the S&P 600", "SML", "drift", ticker, listed, 1, 30.01m, 27.80m, null, null, 10,
            new EquityBrief.Core.Loop.PlanOrder("the average within 20 sessions", EquityBrief.Core.Loop.PlanPoints.Average, 30.01, 20, EquityBrief.Core.Loop.PlanPoints.TypicalStop(2), 27.8, null, 1.1, null, [], null, null, 10),
            filled, filled is null ? null : 30.01m, false, null, null, null);
        PlannedTradeRow[] rows = [Row("LZB", bought), Row("WAIT", null)];
        var sold = new PaperTrade("LZB", bought, 30.01m, 27.80m, night, 27.50m, null, 1, Listed: listed);
        var account = new AccountOrders("Strong earnings on the S&P 600", false, [], [], "drift") { Walked = [new PaperTaken(sold, 327, null)] };
        var index = new IndexOrders("SML", "S&P 600", rows, [account], [], new Dictionary<string, decimal>(StringComparer.Ordinal));

        OrderStatusBook Book(bool recorded) => new(night, recorded, OrderStatuses.Of(index, night, recorded));

        var unwritten = Book(false);
        var lzb = unwritten.OfFamily("drift", "LZB", listed)!;

        Assert.Equal((OrderStatus.NotRecorded, bought, 30.01m, 327L, false), (lzb.Kind, lzb.BoughtOn!.Value, lzb.Paid!.Value, lzb.Shares!.Value, lzb.StillToBuy));
        Assert.Equal(["WAIT"], PlanScreen.StillWaiting(rows, night, unwritten).Select(order => order.Ticker));
        Assert.Empty(PlanScreen.BoughtOn(rows, night, unwritten));
        Assert.Empty(RevisionScreen.LeftOf(rows, night, [night], null, unwritten));

        var written = Book(true);

        Assert.Equal((OrderStatus.Sold, night), (written.OfFamily("drift", "LZB", listed)!.Kind, written.OfFamily("drift", "LZB", listed)!.On!.Value));
        Assert.Equal(["WAIT"], PlanScreen.StillWaiting(rows, night, written).Select(order => order.Ticker));
    }

    // PAYC as the S&P 600's pullback bought it on 1 Dec at $234.29 and the S&P 400's pullback placed an order for it on 2 Dec at
    // $227.08: its page draws both live, the open trade and the waiting order, each card naming its own index, so the second
    // never reads as a buy by the account holding the first. A page of one index names none.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    [Fact]
    public void AStocksPageDrawsOneIndexsOpenTradeAndAnotherIndexsWaitingOrderEachNamingItsIndex()
    {
        var night = new DateOnly(2026, 12, 10);
        var held = new OrderStatus(EquityBrief.Web.App.Universes.Small.Code, SetupNames.WhoOf("pullback", "S&P 600"), "PAYC", new DateOnly(2026, 11, 24), OrderStatus.Bought)
        {
            Family = "pullback", BoughtOn = new DateOnly(2026, 12, 1), Paid = 234.29m, On = new DateOnly(2026, 12, 1), Stop = 220m,
        };
        var waiting = new OrderStatus(EquityBrief.Web.App.Universes.Mid.Code, SetupNames.WhoOf("pullback", "S&P 400"), "PAYC", new DateOnly(2026, 12, 2), OrderStatus.Waiting)
        {
            Family = "pullback", Price = 227.08m, LastDay = new DateOnly(2026, 12, 31),
        };
        var page = StockPlans.Of("PAYC", new OrderStatusBook(night, true, [held, waiting]), 248.35m, [], null, null, _ => null, "600");

        Assert.Equal(
            [("Bounce in an uptrend on the S&P 600", OrderStatus.Bought), ("Bounce in an uptrend on the S&P 400", OrderStatus.Waiting)],
            page.Live.OrderBy(card => card.Kind == OrderStatus.Waiting).Select(card => (card.Rule, card.Kind)));
        Assert.Equal("Bounce in an uptrend", Assert.Single(StockPlans.Of("PAYC", new OrderStatusBook(night, true, [held]), 248.35m, [], null, null, _ => null, "600").Live).Rule);
    }

    // PAYC as two indexes hold it: an account a page names by its own name, as the AI stock picker's are, names its index on a
    // page of two indexes as a rule's card does, and so does the line of an order that reached its price and was not bought.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    [Fact]
    public void ANamedAccountsCardAndAReachedOrdersLineNameTheirIndexOnAPageOfTwoIndexes()
    {
        var night = new DateOnly(2026, 12, 10);
        var held = new OrderStatus(EquityBrief.Web.App.Universes.Small.Code, SetupNames.WhoOf("pullback", "S&P 600"), "PAYC", new DateOnly(2026, 11, 24), OrderStatus.Bought)
        {
            Family = "pullback", BoughtOn = new DateOnly(2026, 12, 1), Paid = 234.29m, On = new DateOnly(2026, 12, 1), Stop = 220m,
        };
        var picked = new OrderStatus(EquityBrief.Web.App.Universes.Mid.Code, OrderChanges.Picker + " on the S&P 400", "PAYC", new DateOnly(2026, 12, 3), OrderStatus.Bought)
        {
            BoughtOn = new DateOnly(2026, 12, 4), Paid = 240m, On = new DateOnly(2026, 12, 4), Stop = 228m,
        };
        string? Named(string who) => who.StartsWith(OrderChanges.Picker, StringComparison.Ordinal) ? "The AI stock picker, version 2" : null;

        var page = StockPlans.Of("PAYC", new OrderStatusBook(night, true, [held, picked]), 248.35m, [], null, null, _ => null, "600", Named);

        Assert.Equal(
            ["Bounce in an uptrend on the S&P 600", "The AI stock picker, version 2 on the S&P 400"],
            page.Live.OrderBy(card => card.Picker).Select(card => card.Rule));
        Assert.Equal("The AI stock picker, version 2", Assert.Single(StockPlans.Of("PAYC", new OrderStatusBook(night, true, [picked]), 248.35m, [], null, null, _ => null, "400", Named).Live).Rule);

        var reached = new OrderStatus(EquityBrief.Web.App.Universes.Mid.Code, SetupNames.WhoOf("pullback", "S&P 400"), "PAYC", new DateOnly(2026, 12, 2), OrderStatus.NotBought)
        {
            Family = "pullback", ReachedOn = new DateOnly(2026, 12, 9), Reason = OrderStatuses.NoFreeCash, On = new DateOnly(2026, 12, 9),
        };
        var sold = held with { Kind = OrderStatus.Sold, SoldAt = 221m, On = new DateOnly(2026, 12, 8) };

        Assert.Equal(
            "Bounce in an uptrend on the S&P 400's order of 2 Dec: Reached its price on 9 Dec, not bought: no free cash in the account.",
            StockPlans.Of("PAYC", new OrderStatusBook(night, true, [sold, reached]), 248.35m, [], null, null, _ => null, "600").Reached);
        Assert.Equal(
            "Bounce in an uptrend's order of 2 Dec: Reached its price on 9 Dec, not bought: no free cash in the account.",
            StockPlans.Of("PAYC", new OrderStatusBook(night, true, [reached]), 248.35m, [], null, null, _ => null, "400").Reached);
    }

    // The account's answer stands over the plan's: an order its plan filled that the account had no cash for is not bought on
    // every page, in no group of the day's buys and never bought on Paper trading, worked by hand over a constructed index.
    [Fact]
    public void AnOrderItsPlanFilledThatTheAccountDidNotBuyIsNotBoughtOnEveryPage()
    {
        var night = new DateOnly(2026, 12, 1);
        var listed = new DateOnly(2026, 11, 27);
        var row = new PlannedTradeRow("the live Bounce in an uptrend on the S&P 500", "GSPC", "pullback", "ELV", listed, 1, 380m, 360m, null, null, 10,
            new EquityBrief.Core.Loop.PlanOrder("the average within 3 sessions", EquityBrief.Core.Loop.PlanPoints.Average, 375.74, 3, EquityBrief.Core.Loop.PlanPoints.TypicalStop(2), 360, null, 7.5, null, [], null, null, 10),
            night, 375.74m, false, null, null, null);
        var trade = new PaperTrade("ELV", night, 375.74m, 360m, null, null, null, 1, Listed: listed);
        var account = new AccountOrders("Bounce in an uptrend on the S&P 500", false, [], [], "pullback") { Walked = [new PaperTaken(trade, 0, PaperAccount.UnderTheCash)] };
        var index = new IndexOrders("GSPC", "S&P 500", [row], [account], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var book = new OrderStatusBook(night, true, OrderStatuses.Of(index, night, true));
        var elv = book.OfFamily("pullback", "ELV", listed)!;

        // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
        const string Reached = "Reached its price on 1 Dec, not bought: no free cash in the account";

        Assert.Equal((OrderStatus.NotBought, OrderStatuses.NoFreeCash, night, Reached), (elv.Kind, elv.Reason, elv.ReachedOn, elv.Words));
        Assert.Empty(PlanScreen.BoughtOn([row], night, book));
        Assert.Empty(PlanScreen.StillWaiting([row], night, book));
        Assert.Equal(Reached, EquityBrief.Core.Quotes.ReachRecords.Of(EquityBrief.Core.Quotes.ReachChecks.Buy, EquityBrief.Core.Quotes.ReachChecks.Reached, false, 375.74m, 374.62m, new TimeOnly(10, 0), elv).Words);

        var left = Assert.Single(RevisionScreen.LeftOf([row], night, [night], null, book));

        Assert.False(left.Bought);
        Assert.Equal("ELV: " + Reached + ".", left.Words);

        // The stock's page names the order in place of the closest night on or before its reach and of the line saying no plan
        // or trade stands, and its row says the same; a closest night after the reach stands as before.
        var near = new NearestNight("pullback", new DateOnly(2026, 11, 18), 1, "dip", null);
        var page = StockPlans.Of("ELV", book, null, [], near, null, _ => null, "sp500");
        var drawn = System.Net.WebUtility.HtmlDecode(new EquityBrief.Web.Marks.MarkRenderer().StockPlans(page));

        Assert.Empty(page.Live);
        Assert.Equal("Bounce in an uptrend's order of 27 Nov: " + Reached + ".", page.Reached);
        Assert.Null(page.Closest);
        Assert.Contains("<b>Bounce in an uptrend's order of 27 Nov: " + Reached + ".</b>", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain(EquityBrief.Web.Marks.MarkRenderer.NoLivePlan, drawn, StringComparison.Ordinal);
        Assert.Equal(Reached, Assert.Single(page.Every).What);
        Assert.Equal("Bounce in an uptrend's order of 27 Nov: " + Reached + ".", StockPlans.Of("ELV", book, null, [], near with { Night = night }, null, _ => null, "sp500").Reached);
        Assert.Equal(StockPlans.Closest(near with { Night = night.AddDays(1) }), StockPlans.Of("ELV", book, null, [], near with { Night = night.AddDays(1) }, null, _ => null, "sp500").Closest);

        // The same order the night has not finished writing reads not recorded yet on Reached today, never not bought.
        var unwritten = new OrderStatusBook(night, false, OrderStatuses.Of(index, night, false));

        Assert.Equal(OrderStatus.NotRecorded, unwritten.OfFamily("pullback", "ELV", listed)!.Kind);
        Assert.Equal(OrderStatuses.NotRecordedLabel, EquityBrief.Core.Quotes.ReachRecords.Of(EquityBrief.Core.Quotes.ReachChecks.Buy, EquityBrief.Core.Quotes.ReachChecks.Reached, false, 375.74m, 374.62m, new TimeOnly(10, 0), null).Words);
    }
}
