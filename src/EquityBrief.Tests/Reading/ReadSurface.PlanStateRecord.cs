using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The night's record of every plan's state: each plan's and trade's state stored by the night's order changes one row a plan,
// every page reading it from that record alone, and the sweep holding each stock's page to it. Worked by hand over constructed
// indices and over the S&P 400's nights of 2 and 5 Oct.
// see: Every plan's state is stored by the night, and every page reads it from that record alone
public partial class ReadSurface
{
    sealed class QuietPhone : IPhoneMessageFeed
    {
        public bool CanSend => false;

        public Task<bool> SendAsync(string title, string text, CancellationToken cancellation = default) => Task.FromResult(false);
    }

    static PlannedTradeRow RecordRow(string ticker, DateOnly listed, DateOnly? filled, decimal? fill, bool notFilled) =>
        new("the live Bounce in an uptrend on the S&P 400", "MID", "pullback", ticker, listed, 1, 150m, 149.0639m, null, null, 10,
            new PlanOrder("the average within 3 sessions", PlanPoints.Average, 145, 3, PlanPoints.TypicalStop(2), 120, null, 7.5, null, [], null, null, 10),
            filled, fill, notFilled, null, null, null);

    // A plan whose window passed unfilled is expired and one its revision's replacement stopped is cancelled, each in its own
    // words; and a trade its plan's fill bought carries the stop the plan placed from that fill, never the stop its listing
    // stored, as MTN's did: bought at 145.00 with the listing's stop of 149.06 above its buy.
    [Fact]
    public void APlansStateIsExpiredCancelledOrBoughtAtItsPlansOwnLevels()
    {
        var night = new DateOnly(2026, 12, 10);
        var listed = new DateOnly(2026, 11, 13);
        var bought = new DateOnly(2026, 11, 23);
        var mtn = RecordRow("MTN", listed, bought, 145m, false);
        var gone = RecordRow("OLD", listed, null, null, true);
        var stopped = RecordRow("CUT", listed, null, null, true) with { Why = PlanOrderWords.Replaced(new DateOnly(2026, 12, 3)), WhyOn = new DateOnly(2026, 12, 3) };
        var trade = new PaperTrade("MTN", bought, 145m, 149.0639m, null, null, null, 1, Listed: listed, Target: 163.99m);
        var account = new AccountOrders("Bounce in an uptrend on the S&P 400", false, [], [], "pullback") { EarlierWalked = [new PaperTaken(trade, 65, null)] };
        var index = new IndexOrders("MID", "S&P 400", [mtn, gone, stopped], [account], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var book = new OrderStatusBook(night, true, OrderStatuses.Of(index, night, true));

        // Two typical days of 7.50 under its fill of 145.00 is 130.00.
        var held = book.OfFamily("pullback", "MTN", listed)!;

        Assert.Equal((OrderStatus.Bought, 145m, 130m), (held.Kind, held.Paid!.Value, held.Stop!.Value));
        Assert.Equal(PlannedTrades.TakeProfitOf(mtn), held.TakeProfit);

        // Its window of 3 sessions after 13 Nov ends on 18 Nov.
        var expired = book.OfFamily("pullback", "OLD", listed)!;

        Assert.Equal((OrderStatus.Expired, "Expired: its price never traded by its last day, 18 Nov", OrderStatuses.ExpiredLabel), (expired.Kind, expired.Words, expired.Label));
        Assert.True(expired.Unbought);

        var cancelled = book.OfFamily("pullback", "CUT", listed)!;

        Assert.Equal((OrderStatus.Cancelled, "Cancelled: its revision was replaced on 3 Dec"), (cancelled.Kind, cancelled.Words));
        Assert.Equal(OrderStatus.Cancelled, OrderStatuses.Unbought(cancelled));
        Assert.Equal(OrderStatus.NotBought, OrderStatuses.Unbought(held with { Kind = OrderStatus.NotBought }));
    }

    // The night's order changes store every plan's state, and the one read answers from that record: the same states in the
    // same order and words as the one function works them; a row planted in a later run is what every page then reads, so no
    // page works a state out beside it; and the record takes no update and no removal.
    [Fact]
    public async Task TheNightStoresEveryPlansStateAndEveryPageReadsTheRecordAlone()
    {
        using var store = StatesStore();
        var day = DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture);
        var listed = DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture);
        var clock = EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions();

        FillM1(store);
        await new OrderChangesRun(clock, store.DatabaseFile, store.Root, new QuietPhone()).RunAsync(day, word: true, TextWriter.Null);

        var (orders, _) = await AccountOrderWork.IndexAsync(new EquityBrief.Data.PaperReads(store.DatabaseFile), "MID", day, AccountSettings.Example);
        var worked = OrderStatuses.Of(orders, day, recorded: true);

        Assert.NotEmpty(worked);

        using (var connection = store.Open())
        {
            using var count = connection.CreateCommand();

            count.CommandText = $"SELECT COUNT(*) FROM plan_state WHERE session_date = '{StatesDay}' AND index_code = 'MID';";
            Assert.Equal((long)worked.Count, (long)count.ExecuteScalar()!);
        }

        var read = await new ReadApi(store.DatabaseFile, clock).OrderStatusesAsync("MID", day, AccountSettings.Example);

        Assert.True(read.Recorded);
        Assert.Equal(worked.Select(state => (state.Who, state.Ticker, state.Listed, state.Kind, state.Words, state.Stop, state.TakeProfit, state.Money)), read.States.Select(state => (state.Who, state.Ticker, state.Listed, state.Kind, state.Words, state.Stop, state.TakeProfit, state.Money)));
        Assert.Equal((OrderStatus.Bought, 48m), (read.OfFamily("breakout", "M1", listed)!.Kind, read.OfFamily("breakout", "M1", listed)!.Paid!.Value));

        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE plan_state SET kind = 'sold';"));
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("DELETE FROM plan_state;"));

        // A later run's row saying M1 was sold at 51.25 on 5 Oct: the one read and the stock's page draw what the record says.
        var who = SetupNames.WhoOf("breakout", "S&P 400");

        store.Execute(
            "INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words, written_at) VALUES " +
            $"('planted', '{StatesDay}', '{PlanStateSettings.Text(AccountSettings.Example.Size)}', '{PlanStateSettings.Text(AccountSettings.Example.RiskPercent)}', '{PlanStateSettings.Text(AccountSettings.Example.PositionCap)}', 'MID', 0, '{who}', 'M1', '{IndexNight}', 'sold', 'breakout', NULL, 0, NULL, '{StatesDay}', '{StatesDay}', '48', 200, '51.25', 'its take-profit', NULL, NULL, 0, NULL, 0, NULL, '46', '51', NULL, 'planted words', '2099-01-01T00:00:00Z');");
        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('planted', 'planted', '2026-10-06T03:00:00Z', '2026-10-06T03:00:00Z', 'ok', 1, 0, 0, '0', 'planted');");

        var planted = await new ReadApi(store.DatabaseFile, clock).OrderStatusesAsync("MID", day, AccountSettings.Example);
        var m1 = Assert.Single(planted.States);

        Assert.Equal((OrderStatus.Sold, 51.25m, "planted words"), (m1.Kind, m1.SoldAt!.Value, m1.Words));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(SinglePageApp.ChartHref("M1"))!));

        Assert.Contains("<p class=\"sk-words\" data-words>planted words</p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-state=\"bought\"", page, StringComparison.Ordinal);

        // A still later run's row saying M1 reached its price on 5 Oct and its account had no free cash: the one read names that
        // session, as the night's own state did.
        // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
        var reachedWords = OrderStatuses.ReachedWords + "5 Oct, not bought: " + OrderStatuses.NoFreeCash;

        store.Execute(
            "INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words, written_at) VALUES " +
            $"('reached', '{StatesDay}', '{PlanStateSettings.Text(AccountSettings.Example.Size)}', '{PlanStateSettings.Text(AccountSettings.Example.RiskPercent)}', '{PlanStateSettings.Text(AccountSettings.Example.PositionCap)}', 'MID', 0, '{who}', 'M1', '{IndexNight}', 'not-bought', 'breakout', NULL, 0, NULL, '{StatesDay}', NULL, NULL, NULL, NULL, '{OrderStatuses.NoFreeCash}', '{PaperAccount.UnderTheCash}', '{PaperAccount.UnderTheCash}', 0, NULL, 0, NULL, NULL, NULL, NULL, '{reachedWords}', '2099-01-02T00:00:00Z');");
        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('reached', 'planted', '2026-10-06T04:00:00Z', '2026-10-06T04:00:00Z', 'ok', 1, 0, 0, '0', 'planted');");

        var reached = Assert.Single((await new ReadApi(store.DatabaseFile, clock).OrderStatusesAsync("MID", day, AccountSettings.Example)).States);

        Assert.Equal((OrderStatus.NotBought, day, reachedWords), (reached.Kind, reached.ReachedOn, reached.Words));
    }

    // While the next night has not finished writing, the newest night's record is read with each order still waiting on that
    // night, and a trade bought stays bought.
    [Fact]
    public async Task ADayWhoseNightHasNotFinishedReadsTheNewestRecordAsThatNightLeavesIt()
    {
        using var store = StatesStore();
        var day = DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture);
        var next = new DateOnly(2026, 10, 6);
        var clock = EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions();

        FillM1(store);
        await new OrderChangesRun(clock, store.DatabaseFile, store.Root, new QuietPhone()).RunAsync(day, word: true, TextWriter.Null);

        var read = await new ReadApi(store.DatabaseFile, clock).OrderStatusesAsync("MID", next, AccountSettings.Example);

        Assert.False(read.Recorded);
        Assert.Equal(OrderStatus.Bought, read.OfFamily("breakout", "M1", DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture))!.Kind);
        Assert.Equal((OrderStatus.NotRecorded, next), (read.OfFamily("breakout", "M2", new DateOnly(2026, 9, 30))!.Kind, read.OfFamily("breakout", "M2", new DateOnly(2026, 9, 30))!.On!.Value));
    }

    // The sweep's hold on a stock's page: a plan inside its window the page leaves out, a card drawn in other words, and a page
    // saying it has no plan while the record holds one are each named with the stock and the record's words; the page drawing
    // every plan in the record's words is clean, and a plan expired or sold is not held.
    [Fact]
    public void TheSweepNamesEveryPlanAStocksPageDrawsOtherwiseThanTheRecord()
    {
        var listed = new DateOnly(2026, 12, 1);
        var who = "Bounce in an uptrend on the S&P 500";
        var held = new OrderStatus("GSPC", who, "ELV", listed, OrderStatus.Bought) { Family = "pullback", BoughtOn = new DateOnly(2026, 12, 2), Paid = 375.74m, Shares = 26 };
        var expired = new OrderStatus("GSPC", "New high on the S&P 500", "ELV", listed, OrderStatus.Expired) { Family = "breakout", On = new DateOnly(2026, 12, 4) };
        var book = new OrderStatusBook(new DateOnly(2026, 12, 10), true, [held, expired]);
        var key = WebUtility.HtmlEncode(OrderStatuses.Key(who, "ELV", listed));
        string Card(string words) => $"<article class=\"sk-plan fam-edge\" data-family=\"pullback\" data-state=\"bought\" data-key=\"{key}\"><p class=\"sk-words\" data-words>{WebUtility.HtmlEncode(words)}</p></article>";

        Assert.Equal("Bought on 2 Dec at $375.74, 26 shares", held.Words);
        Assert.Empty(SiteSweep.PlansDrawn("ELV", Card(held.Words), book));
        Assert.Equal(
            ["ELV: Bounce in an uptrend on the S&P 500's plan placed 1 Dec is drawn \"Bought on 2 Dec at $375.00, 26 shares\"; the record says \"Bought on 2 Dec at $375.74, 26 shares\""],
            SiteSweep.PlansDrawn("ELV", Card("Bought on 2 Dec at $375.00, 26 shares"), book));
        Assert.Equal(
            ["ELV: Bounce in an uptrend on the S&P 500's plan placed 1 Dec is not drawn; the record says \"Bought on 2 Dec at $375.74, 26 shares\""],
            SiteSweep.PlansDrawn("ELV", "<section id=\"stock-plans\"></section>", book));
        Assert.Equal(
            [$"ELV: the page says \"{MarkRenderer.NoLivePlan}\" while the record holds 1 plan: {who}, Bought on 2 Dec at $375.74, 26 shares"],
            SiteSweep.PlansDrawn("ELV", $"<p class=\"card-summary\"><b>{MarkRenderer.NoLivePlan}</b></p>", book));
        Assert.Empty(SiteSweep.PlansDrawn("ELV", $"<p class=\"card-summary\"><b>{MarkRenderer.NoLivePlan}</b></p>", new OrderStatusBook(book.Day, true, [expired])));
        Assert.Equal("ELV", SiteSweep.ChartTicker(SinglePageApp.ChartHref("ELV")));
        Assert.Equal(["ELV"], SiteSweep.RecordedStocks([book]));
    }
}
