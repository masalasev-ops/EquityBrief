using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: the dividends a trade was paid, read off a store and drawn beside its profit or loss. The stock is the one a
// closed trade's own prices are worked over: it goes ex a $2 dividend on Thu 1 Oct 2026.
// see: Paper trades count their dividends as the funds do
public partial class ReadSurface
{
    // The read names the stocks asked for, the dates after the day given, what a share was paid before any split since where the
    // provider said so, and dollars alone.
    [Fact]
    public async Task TheDividendsReadAreTheStocksAskedForAfterTheDayAndInDollars()
    {
        using var store = SweptNight(TwoNightsStored);

        store.Execute("INSERT INTO dividend_event (ticker, ex_date, amount, unadjusted, currency, source, run_id) VALUES ('DVD', '2026-10-01', '1', '2', 'USD', 'night', 'night'), ('DVD', '2026-09-29', '1', '2', 'USD', 'night', 'night'), ('DVD', '2026-12-31', '0.75', NULL, NULL, 'night', 'night'), ('DVE', '2026-10-01', '3', '3', 'EUR', 'night', 'night'), ('DVF', '2026-10-01', '4', '4', 'USD', 'night', 'night');");

        var read = await new PaperReads(store.DatabaseFile).DividendsAsync(["DVD", "DVE"], new DateOnly(2026, 9, 29));

        Assert.Equal(["DVD"], read.Keys);
        Assert.Equal([(new DateOnly(2026, 10, 1), 2m), (new DateOnly(2026, 12, 31), 0.75m)], read["DVD"]);
        Assert.Empty(await new PaperReads(store.DatabaseFile).DividendsAsync([], new DateOnly(2026, 9, 29)));
    }

    // Ten shares bought at $100 on 29 Sep and sold at $90 on 5 Oct lost $100 and were paid $20: the night's own state and line,
    // written before a night counted a dividend, both read at $80 lost, and no stored row is written.
    [Fact]
    public async Task ASaleStoredBeforeANightCountedDividendsReadsWithThemInItsStateAndItsLine()
    {
        using var store = SweptNight(TwoNightsStored);

        DividendStored(store);
        store.Execute("INSERT INTO dividend_event (ticker, ex_date, amount, unadjusted, source, run_id) VALUES ('DVD', '2026-10-01', '2', '2', 'night', 'night');");

        var who = SetupNames.WhoOf("breakout", "S&P 400");

        store.Execute($"INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words, written_at) VALUES ('states-second', '{StatesDay}', '{PlanStateSettings.Text(AccountSettings.Example.Size)}', '{PlanStateSettings.Text(AccountSettings.Example.RiskPercent)}', '{PlanStateSettings.Text(AccountSettings.Example.PositionCap)}', 'MID', 9, '{who}', 'DVD', '2026-09-28', 'sold', 'breakout', NULL, 0, NULL, '{StatesDay}', '2026-09-29', '100', 10, '90', 'stop', 'stop', NULL, 0, NULL, 0, NULL, '90', '120', '10 shares, -$100.00', 'Sold 5 Oct at $90.00: stop', '2099-01-02T00:00:00Z');");
        store.Execute($"INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-dividend', '{StatesDay}', 'sold', 0, 'MID', '{who}', 'DVD', 'DVD, {who}: sold at $90.00 on its stop; 10 shares, -$100.00, -10.0% of cost, before trading costs', 0, '2099-01-02T00:00:00Z', NULL);");

        var api = new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions());
        var day = DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture);
        var state = (await api.OrderStatusesAsync("MID", day, AccountSettings.Example)).OfFamily("breakout", "DVD", DividendDay(28))!;

        Assert.Equal((20m, "10 shares, -$80.00"), (state.Dividends, state.Money));
        Assert.Contains((await api.OrderChangesAsync(day))!.Changes, change => change.Words.EndsWith(": sold at $90.00 on its stop; 10 shares, -$80.00, -8.0% of cost, before trading costs", StringComparison.Ordinal));

        using var connection = store.Open();
        using var stands = connection.CreateCommand();

        stands.CommandText = "SELECT COUNT(*) FROM plan_state WHERE ticker = 'DVD' AND money = '10 shares, -$100.00';";
        Assert.Equal(1L, stands.ExecuteScalar());
    }

    // A hundred shares bought at $100 with the stock at $105, paid $1.50 each while they were held: $650 up on $10,000, the
    // dividends said beneath, on Accounts and once sold on Closed trades; a trade paid under half a dollar says under $1, and one
    // paid none says nothing.
    [Fact]
    public void ATradesProfitOrLossSaysWhatItsDividendsCameTo()
    {
        PaperTrade Trade(string ticker, int place, decimal aShare) => new(ticker, LeftOutDays[0], 100m, 90m, null, null, null, place, Listed: new DateOnly(2026, 9, 30), Target: 120m) { Dividends = aShare == 0m ? [] : [new TradeDividend(LeftOutDays[2], aShare)] };

        string Drawn(Func<MarkRenderer, PaperPageView, string> drawn, params PaperTrade[] trades)
        {
            var night = LeftOutDays[^1];
            var source = new PaperAccountSource("list-pullback", SetupFamilies.Pullback, PaperAccountView.Live, "Live", "the live rule", null, false, [.. trades.Select(trade => (trade, (double?)null))], LeftOutDays[0]);
            var view = Assert.Single(PaperBooks.Views([source], [], [], AccountSettings.Example, LeftOutDays, night, LeftOutClose, _ => null));

            return WebUtility.HtmlDecode(drawn(new MarkRenderer(), PaperScreen.Page([source], [view], night, LeftOutDays, LeftOutClose, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, SetupFamilies.Pullback, "SPY", _ => null, settings: AccountSettings.Example)));
        }

        var open = Drawn((_, page) => MarkRenderer.StatementOpen(page), Trade("PAY", 1, 1.50m), Trade("BIT", 2, 0.003m), Trade("NIL", 3, 0m));

        Assert.Contains("+$650 +6.5% of cost, before trading costs, so far with $150 in dividends", PartSoldWords(PartSoldRow(open, "PAY")), StringComparison.Ordinal);
        Assert.Contains("<span class=\"row-note\" data-dividends-in=\"150.00\">with $150 in dividends</span>", PartSoldRow(open, "PAY"), StringComparison.Ordinal);
        Assert.Contains("with under $1 in dividends", PartSoldWords(PartSoldRow(open, "BIT")), StringComparison.Ordinal);
        Assert.DoesNotContain("dividends", PartSoldRow(open, "NIL"), StringComparison.Ordinal);

        var sold = Drawn((_, page) => MarkRenderer.StatementClosed(page, new PaperLink("500")), Trade("PAY", 1, 1.50m) with { Ended = LeftOutDays[^1], Sale = 105m });

        Assert.Contains("+$650 +6.5% of cost, before trading costs with $150 in dividends", PartSoldWords(PartSoldRow(sold, "PAY")), StringComparison.Ordinal);
    }
}
