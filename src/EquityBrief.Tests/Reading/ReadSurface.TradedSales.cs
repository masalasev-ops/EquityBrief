using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;

namespace EquityBrief.Tests.Reading;

// read-surface: a closed trade stands at the prices it traded at. One stock worked by hand throughout: it closes at $100 on Mon 28,
// Tue 29 and Wed 30 Sep 2026, goes ex a $2 dividend on Thu 1 Oct and opens and closes at $98 that day, closes at $97 on Fri 2 Oct,
// and opens at $90 and closes at $89 on Mon 5 Oct. The store holds its closes before the dividend at 98 hundredths of what they
// traded at, so a price carrying the dividend since a listing of 28 Sep stands 100/98 times over the one it traded at.
// see: A closed trade is drawn at the prices it traded at and its result is worked from them
public partial class ReadSurface
{
    static DateOnly DividendDay(int day) => day > 20 ? new(2026, 9, day) : new(2026, 10, day);

    static readonly (int Day, decimal Open, decimal Close, decimal Traded)[] DividendBars =
    [
        (28, 98m, 98m, 100m), (29, 99.47m * 0.98m, 98m, 100m), (30, 98m, 98m, 100m), (1, 98m, 98m, 98m), (2, 97.5m, 97m, 97m), (5, 90m, 89m, 89m),
    ];

    static TradedSales DividendSales(Func<(int Day, decimal Open, decimal Close, decimal Traded), (decimal Open, decimal Close, decimal Traded)>? changed = null)
    {
        var bars = DividendBars.ToDictionary(bar => DividendDay(bar.Day), bar => changed?.Invoke(bar) ?? (bar.Open, bar.Close, bar.Traded));

        return new(
            [.. bars.Keys.Order()],
            (_, on) => bars.TryGetValue(on, out var bar) ? bar.Item2 : null,
            (_, on) => bars.TryGetValue(on, out var bar) ? bar.Item3 : null,
            (_, on) => bars.TryGetValue(on, out var bar) ? bar.Item1 : null);
    }

    static PaperTrade DividendTrade(decimal buy, int bought, decimal? sale, int? ended, int? holdings = null, int listed = 28) =>
        new("DVD", DividendDay(bought), buy, 90m, ended is { } on ? DividendDay(on) : null, sale, null, 1, holdings, 100m, Listed: DividendDay(listed));

    [Fact]
    public void ASaleAndABuyCarryingADividendStandAtThePricesTheyTradedAt()
    {
        var sales = DividendSales();

        Assert.Equal(100.0 / 98.0, sales.Folded(DividendTrade(100m, 29, null, null), DividendDay(5)), 9);
        Assert.Equal(1.0, sales.Folded(DividendTrade(100m, 29, null, null), DividendDay(30)));

        // Sold at the open of $90, which the rule's result carries at 91.8367: a trade bought at $100 with $10 at risk made -0.81633
        // of its risk as it was stored and -1 of it as it traded, its own costs aside.
        var (sold, result) = sales.Of(DividendTrade(100m, 29, 91.8367m, 5), -0.81633);

        Assert.Equal((100m, 90m), (sold.Buy, sold.Sale));
        Assert.Equal(-1.0, result!.Value, 4);

        // A book's holding sells at its close, $89, and its result is a share of the close it was listed at.
        var (book, share) = sales.Of(DividendTrade(100m, 29, 90.8163m, 5, holdings: 20), -0.091837);

        Assert.Equal((100m, 89m), (book.Buy, book.Sale));
        Assert.Equal(-0.11, share!.Value, 4);

        // One sold at the open after the close that decided it stands at that open, $90, as a price strategy's does.
        // see: Fundamentals sells at the next open after the close that decides it
        Assert.Equal(90m, sales.Of(DividendTrade(100m, 29, 91.8367m, 5, holdings: 20) with { AtTheNextOpen = true, FiredOn = DividendDay(2) }, -0.081633).Trade.Sale);

        // Bought on the dividend's own day at its open of $98, carried at $100.
        Assert.Equal(98m, sales.Of(DividendTrade(100m, 1, null, null), null).Trade.Buy);

        // Bought on 29 Sep at its open of $99.47, which the store has since put at 97.4806 for the dividend paid after.
        Assert.Equal(99.47m, sales.Of(DividendTrade(99.47m * 0.98m, 29, null, null), null).Trade.Buy);

        // A trade that sold half at $110 and the rest at the close: the half stands, and the sale of both moves by half the rest's move.
        var half = sales.Of(DividendTrade(100m, 29, 100.40815m, 5, holdings: 20) with { HalfSoldOn = DividendDay(2), HalfSale = 110m, RestSale = 90.8163m }, null).Trade;

        Assert.Equal((110m, 89m, 99.5m), (half.HalfSale, half.RestSale, Math.Round(half.Sale!.Value, 4)));
    }

    [Fact]
    public void APriceThatTradedAsItStandsIsLeftAlone()
    {
        var sales = DividendSales();

        // A price its plan waits at, on a day the stock later went ex; a sale at the open as it traded; a trade listed after the
        // dividend; and a sale before it.
        foreach (var trade in new[] { DividendTrade(96.5m, 2, null, null), DividendTrade(100m, 29, 90m, 5), DividendTrade(97.5m, 2, 90m, 5, listed: 1), DividendTrade(100m, 29, 100m, 30) })
        {
            Assert.Equal((trade, 0.5), sales.Of(trade, 0.5));
        }

        // Sold at an open of $90.82 that is also the day's close of $89 with the dividend in it: it stands at what traded.
        var both = DividendSales(bar => bar.Day == 5 ? (90.82m, 89m, 89m) : (bar.Open, bar.Close, bar.Traded));

        Assert.Equal((DividendTrade(100m, 29, 90.82m, 5), 0.5), both.Of(DividendTrade(100m, 29, 90.82m, 5), 0.5));

        // A split is no dividend: two shares for one from 1 Oct, the store holding the closes before it at half what they traded at.
        var split = DividendSales(bar => bar.Day > 20 ? (50m, 50m, 100m) : (bar.Open / 2m, bar.Close / 2m, bar.Traded / 2m));

        Assert.Equal(1.0, split.Folded(DividendTrade(100m, 29, null, null), DividendDay(5)), 6);
        Assert.Equal(1.0, split.Restated("DVD", DividendDay(29)), 6);

        // Days the store holds no close as traded on say nothing of a dividend.
        Assert.Equal(1.0, DividendSales(bar => (bar.Open, bar.Close, 0m)).Folded(DividendTrade(100m, 29, null, null), DividendDay(5)));
    }

    static OrderStatus DividendState(decimal paid, decimal soldAt, string money, string words) =>
        new("MID", SetupNames.WhoOf("breakout", "S&P 400"), "DVD", DividendDay(28), OrderStatus.Sold)
        {
            Family = "breakout", BoughtOn = DividendDay(29), Paid = paid, Shares = 10, On = DividendDay(5), SoldAt = soldAt, Stop = 90m, Money = money, StoredWords = words,
        };

    // A stored state's price, money and words, and the night's line of it, move together: ten shares bought at $100 and sold at
    // $91.84 as stored lost $81.63; sold at $90 as they traded they lost $100.
    [Fact]
    public void AStoredSaleAndItsLineSayThePriceItTradedAtAndTheMoneyThatMade()
    {
        var stored = DividendState(100m, 91.8367m, "10 shares, -$81.63", "Sold 5 Oct at $91.84: stop");
        var now = DividendSales().Of(stored);

        Assert.Equal((100m, 90m, "10 shares, -$100.00", "Sold 5 Oct at $90.00: stop"), (now.Paid!.Value, now.SoldAt!.Value, now.Money, now.StoredWords));

        var line = new OrderChange(OrderChanges.Sold, "MID", stored.Who, "DVD", "DVD: sold at $91.84, -8.2%, 10 shares, -$81.63") { Row = new OrderRow { Note = "Sold at $91.84, -8.2%" } };
        var said = TradedSales.Line(line, stored, now);

        Assert.Equal(("DVD: sold at $90.00, -10.0%, 10 shares, -$100.00", "Sold at $90.00, -10.0%"), (said.Words, said.Row!.Note));
        Assert.Same(line, TradedSales.Line(line, stored, stored));

        // One still open, bought at $98 on the dividend's own day and stored at $100: its cost and its risk at its stop of $90 are
        // its account's, and a book's holding states no risk.
        var open = new OrderStatus("MID", stored.Who, "DVD", DividendDay(28), OrderStatus.Bought)
        {
            Family = "breakout", BoughtOn = DividendDay(1), Paid = 100m, Shares = 10, On = DividendDay(1), Stop = 90m, Money = "10 shares, $1,000, risking $100", StoredWords = "Bought on 1 Oct at $100.00, 10 shares",
        };

        Assert.Equal((98m, "10 shares, $980, risking $80", "Bought on 1 Oct at $98.00, 10 shares"), DividendSales().Of(open) is var bought ? (bought.Paid!.Value, bought.Money, bought.StoredWords) : default);
        Assert.Equal("10 shares, $980", DividendSales().Of(open with { Family = EquityBrief.Core.Families.QualityRule.Name, Money = "10 shares, $1,000" }).Money);

        // One a part of which sold first, and one still waiting to buy, stand as they were stored.
        var part = stored with { HalfSold = "Sold half 2 Oct at $110.00" };

        Assert.Same(part, DividendSales().Of(part));
        Assert.Null(TradedSales.TradeOf(new OrderStatus("MID", "Breakout", "DVD", DividendDay(28), OrderStatus.Waiting)));
    }

    static void DividendStored(TemporaryStore store)
    {
        foreach (var (day, open, close, traded) in DividendBars)
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('DVD', '{DividendDay(day):yyyy-MM-dd}', '{open}', '{close + 5}', '{close - 5}', '{close}', '{traded}', 1000, 'eod', '2026-10-05T22:00:00Z');"));
        }
    }

    // The accounts every page works read them so: the S&P 400's quality rule chose M1 at $41 on 1 Oct, bought it at $40 on 5 Oct and
    // sold it at the close of $43 on 12 Oct, a 2% dividend between the two, which its stored sale of $43.8776 carries.
    [Fact]
    public async Task TheAccountsEveryPageWorksStandAtThePricesTheirSalesTradedAt()
    {
        using var store = await FrozenQualityStore();

        foreach (var (day, traded) in new[] { (1, 41m), (2, 41m), (5, 40m), (6, 41m), (7, 42m), (8, 42m), (9, 42m), (12, 43m) })
        {
            var stored = traded * (day < 8 ? 0.98m : 1m);

            store.Execute(FormattableString.Invariant($"INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('M1', '2026-10-{day:00}', '{stored}', '{stored + 1}', '{stored - 1}', '{stored}', '{traded}', 1000, 'eod', '2026-10-12T22:00:00Z');"));
        }

        store.Execute("UPDATE quality_holding SET buy_close = '41', fill = '40', bought_on = '2026-10-05', ended_on = '2026-10-12', sale = '43.8776', result = 0.094576 WHERE ticker = 'M1' AND index_code = 'MID';");

        var (trade, result) = (await PaperWork.SourcesAsync(new PaperReads(store.DatabaseFile), "MID", "S&P 400", false, new DateOnly(2026, 10, 13))).Accounts
            .Single(account => account is { Family: EquityBrief.Core.Families.QualityRule.Name, Standing: PaperAccountView.Live })
            .Trades.Single(one => one.Trade.Ticker == "M1");

        Assert.Equal((40m, 43m), (trade.Buy, trade.Sale));
        Assert.Equal(3 / 41.0, result!.Value, 4);
    }

    // Read off a store, each account's trades are brought back and the operator's own are left as they were typed in; the pages'
    // one read of the states and the night's lines say the same prices, and no stored row is written.
    [Fact]
    public async Task TheAccountsTheStatesAndTheNightsLinesReadTheSamePricesOffTheStore()
    {
        using var store = SweptNight(TwoNightsStored);

        DividendStored(store);

        var reads = new PaperReads(store.DatabaseFile);
        PaperAccountSource Account(string standing) => new("key-" + standing, "breakout", standing, "Breakout", "words", null, false, [(DividendTrade(100m, 29, 91.8367m, 5), -0.81633)], null)
        {
            Same = [(DividendTrade(100m, 1, null, null), null)],
        };

        var read = await TradedSales.OfAsync(reads, [Account("live"), Account(PaperAccountView.You)]);

        Assert.Equal((90m, 98m), (read[0].Trades[0].Trade.Sale, read[0].Same[0].Trade.Buy));
        Assert.Equal((91.8367m, 100m), (read[1].Trades[0].Trade.Sale, read[1].Same[0].Trade.Buy));

        // The opens asked for and no other.
        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('DV2', '2026-10-05', '31', '33', '30', '32', '32', 1000, 'eod', '2026-10-05T22:00:00Z'), ('DV2', '2026-10-02', '30', '33', '29', '32', '32', 1000, 'eod', '2026-10-05T22:00:00Z');");

        Assert.Equal(
            [("DV2", DividendDay(2), 30m), ("DVD", DividendDay(5), 90m)],
            (await reads.OpensAsync([("DVD", DividendDay(5)), ("DV2", DividendDay(2))])).Select(one => (one.Key.Item1, one.Key.Item2, one.Value)).OrderBy(one => one.Item1, StringComparer.Ordinal));

        var who = SetupNames.WhoOf("breakout", "S&P 400");

        store.Execute($"INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words, written_at) VALUES ('states-second', '{StatesDay}', '{PlanStateSettings.Text(AccountSettings.Example.Size)}', '{PlanStateSettings.Text(AccountSettings.Example.RiskPercent)}', '{PlanStateSettings.Text(AccountSettings.Example.PositionCap)}', 'MID', 9, '{who}', 'DVD', '2026-09-28', 'sold', 'breakout', NULL, 0, NULL, '{StatesDay}', '2026-09-29', '100', 10, '91.8367', 'stop', 'stop', NULL, 0, NULL, 0, NULL, '90', '120', '10 shares, -$81.63', 'Sold 5 Oct at $91.84: stop', '2099-01-02T00:00:00Z');");
        store.Execute($"INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-dividend', '{StatesDay}', 'sold', 0, 'MID', '{who}', 'DVD', 'DVD, {who}: sold at $91.84 on its stop, -8.2%; 10 shares, -$81.63', 0, '2099-01-02T00:00:00Z', NULL);");

        var api = new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions());
        var day = DateOnly.Parse(StatesDay, System.Globalization.CultureInfo.InvariantCulture);
        var state = (await api.OrderStatusesAsync("MID", day, AccountSettings.Example)).OfFamily("breakout", "DVD", DividendDay(28))!;

        Assert.Equal((90m, "10 shares, -$100.00", "Sold 5 Oct at $90.00: stop"), (state.SoldAt!.Value, state.Money, state.StoredWords));
        Assert.Contains((await api.OrderChangesAsync(day))!.Changes, change => change.Words.EndsWith(": sold at $90.00 on its stop; 10 shares, -$100.00, -10.0% of cost, before trading costs", StringComparison.Ordinal));

        using var connection = store.Open();
        using var stands = connection.CreateCommand();

        stands.CommandText = "SELECT COUNT(*) FROM plan_state WHERE ticker = 'DVD' AND sold_at = '91.8367';";
        Assert.Equal(1L, stands.ExecuteScalar());
    }
}
