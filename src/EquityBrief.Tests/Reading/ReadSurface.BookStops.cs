using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// CHYM's live S&P 400 heavyweights holding was drawn with no stop while its book stores one and sells it at the close under it.
// Paper trading reads the stop and the take-profit each heavyweights book and Quality's book stored, so every page drawing a
// trade as its account sells it draws them; a holding storing none still reads none; and a book holding's order line says it
// sells at the close past either.
// see: A book holding's stop and take-profit sell at the close past them, and its order line says so
// see: Every page draws the stop an account sells a trade by, a book holding's the one its own exit placed
public partial class ReadSurface
{
    [Fact]
    public async Task EveryBookHoldingCarriesTheStopAndTakeProfitItsBookStored()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO heavyweight_holding (ticker, entered_on, sector, company, entry_close, growth, cut, through, stop, take_profit) VALUES " +
            "('AMZN', '2026-12-01', 'Consumer Discretionary', 'CIK AMZN', '262.48', 1.0, '[]', '2026-12-14', '241.7863', '324.5612');");
        store.Execute(
            "INSERT INTO heavyweight_rule_holding (candidate, ticker, entered_on, sector, company, entry_close, growth, cut, through, stop, take_profit) VALUES " +
            "('the live rule', 'PANW', '2026-12-01', 'Information Technology', 'CIK PANW', '397.57', 1.0, '[]', '2026-12-14', '352.9871', '531.3188'), " +
            "('a rule not live', 'CRL', '2026-10-07', 'Health Care', 'CIK CRL', '300.3', 1.0, '[]', '2026-12-14', NULL, NULL);");
        store.Execute(
            "INSERT INTO index_heavyweight_holding (index_code, ticker, entered_on, sector, entry_close, growth, cut, through, stop, take_profit) VALUES " +
            "('MID', 'ATI', '2026-12-01', 'Industrials', '194.39', 1.0, '[]', '2026-12-14', '151.3509', '323.5073');");
        store.Execute(
            "INSERT INTO index_heavyweight_rule_holding (candidate, index_code, ticker, entered_on, sector, entry_close, growth, cut, through, stop, take_profit) VALUES " +
            "('the live S&P 400 rule', 'MID', 'CHYM', '2026-12-01', 'Financials', '34.33', 0.98, '[]', '2026-12-14', '28.7339', '51.1182'), " +
            "('a rule not live', 'MID', 'ENTG', '2026-11-02', 'Information Technology', '151.56', 1.0, '[]', '2026-12-14', NULL, NULL);");
        store.Execute(
            "INSERT INTO quality_holding (rule, index_code, ticker, chosen_on, buy_close, growth, through, end_reason, stop, take_profit) VALUES " +
            "('the live S&P 400 quality rule', 'MID', 'HL', '2026-12-01', '12.8', 1.0, '2026-12-14', 'open', '10.385', '17.916'), " +
            "('the live S&P 500 quality rule', 'GSPC', 'MU', '2026-12-01', '713.55', 1.0, '2026-12-14', 'open', '451.1121', '1500.8637');");

        var reads = new PaperReads(store.DatabaseFile);
        var large = await reads.PaperRowsAsync("GSPC");
        var middle = await reads.PaperRowsAsync("MID");

        (decimal? Stop, decimal? Target) Of(IReadOnlyList<PaperRow> rows, string ticker) =>
            Assert.Single(rows, row => row.Ticker == ticker) is var row ? (row.ExitStop, row.Target) : default;

        Assert.Equal((241.7863m, 324.5612m), Of(large, "AMZN"));
        Assert.Equal((352.9871m, 531.3188m), Of(large, "PANW"));
        Assert.Equal((451.1121m, 1500.8637m), Of(large, "MU"));
        Assert.Equal(((decimal?)null, (decimal?)null), Of(large, "CRL"));
        Assert.Equal((151.3509m, 323.5073m), Of(middle, "ATI"));
        Assert.Equal((28.7339m, 51.1182m), Of(middle, "CHYM"));
        Assert.Equal((10.385m, 17.916m), Of(middle, "HL"));
        Assert.Equal(((decimal?)null, (decimal?)null), Of(middle, "ENTG"));

        // Each is still a holding its walk sizes as one, its own stop none, and drawn as its account sells it with the stored stop.
        Assert.All(large.Concat(middle), row => Assert.Equal((true, (decimal?)null), (row.Book, row.Stop)));

        var chym = new PaperTrade("CHYM", new DateOnly(2026, 12, 2), 34.68m, null, null, null, 0m, 0, 20, Listed: new DateOnly(2026, 12, 1)) { Target = 51.1182m, ExitStop = 28.7339m };

        Assert.Equal(28.7339m, chym.AsSold().Stop);
        Assert.Equal("sells at the close of a day that closes below $28.73 or at or above $51.12", OrderChanges.Exits(chym));
        Assert.Equal("sells at the close of a day that closes below $28.73, with no take-profit", OrderChanges.Exits(chym with { Target = null }));

        // A trade no book holds sells at the next open after the close past either, as before.
        Assert.Equal("sells at the next open after a close below $28.73 or at or above $51.12", OrderChanges.Exits(chym with { BookHoldings = null }));
        Assert.Equal("it places no stop and no take-profit; its book sells it at a reshuffle", OrderChanges.Exits(chym with { Target = null, ExitStop = null }));
    }

    // M2, bought by the S&P 400's sector heavyweights at their rebalance of 2 Oct with the book's stop of 41.25 and take-profit of
    // 67.50, still open on 5 Oct. The night's order changes store both in its state, every page drawing it states both, and a sweep
    // of every page finds no exit drawn otherwise than its account's. The same page held to a night that stored neither is found at
    // each of the two, which is what a sweep reads until a night has run on a build that stores them.
    // see: Every page draws the stop an account sells a trade by, a book holding's the one its own exit placed
    // see: The sweep holds every stop and take-profit a page states of a trade to the exits its account's walk sells it by
    [Fact]
    public async Task ANightStoresABookHoldingsStopAndTakeProfitAndEveryPageDrawingItAgrees()
    {
        using var store = SweptNight();
        var day = DateOnly.Parse(StatesDay, System.Globalization.CultureInfo.InvariantCulture);
        var listed = DateOnly.Parse(IndexNight, System.Globalization.CultureInfo.InvariantCulture);
        var clock = EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions();

        store.Execute("UPDATE index_heavyweight_holding SET stop = '41.25', take_profit = '67.5' WHERE index_code = 'MID' AND ticker = 'M2';");
        store.Execute($"INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('M2', '{StatesDay}', '50', '51', '49', '50.4', '50.4', 1000, 'eod', '{StatesDay}T22:00:00Z');");
        await new EquityBrief.Worker.Paper.OrderChangesRun(clock, store.DatabaseFile, store.Root, new QuietPhone()).RunAsync(day, word: true, TextWriter.Null);

        var book = await new ReadApi(store.DatabaseFile, clock).OrderStatusesAsync("MID", day, AccountSettings.Example);
        var held = Assert.Single(book.States, state => state.Ticker == "M2" && state.Family == EquityBrief.Core.Families.HeavyweightRule.Name);

        Assert.True(book.Recorded);
        Assert.Equal((OrderStatus.Bought, listed, 41.25m, 67.5m), (held.Kind, held.Listed, held.Stop!.Value, held.TakeProfit!.Value));

        var sweep = await SweepAsync(store);
        var key = System.Net.WebUtility.HtmlEncode(OrderStatuses.Key(held.Who, "M2", listed));
        var rule = SinglePageApp.PaperRuleRoute + EquityBrief.Core.Families.HeavyweightRule.Name + "?universe=400";
        var drawing = sweep.Pages.Where(page => page.Html.Contains($"data-exits-of=\"{key}\"", StringComparison.Ordinal)).ToArray();

        Assert.Contains(drawing, page => page.Address == rule);
        Assert.All(drawing.Where(page => page.Newest), page => Assert.Contains($"data-exits-of=\"{key}\" data-exit-stop=\"41.25\" data-exit-take-profit=\"67.50\"", page.Html, StringComparison.Ordinal));
        Assert.DoesNotContain(sweep.Findings, finding => finding.Kind == SiteSweepResult.States);

        // Accounts, which draws the AI stock picker's accounts, asked for its view through the one kept until the store is written.
        // see: The AI stock picker's accounts are walked once for every page that draws them until the store is next written
        Assert.Contains(new ReadApi(store.DatabaseFile, clock).KeptNow(), what => what.StartsWith("picker-view|MID|", StringComparison.Ordinal) && what.Contains("|rules|", StringComparison.Ordinal));

        // An index's accounts as of the night, which Home and Plans each ask for more than once, kept the same way.
        Assert.Contains(new ReadApi(store.DatabaseFile, clock).KeptNow(), what => what.StartsWith("accounts|MID|", StringComparison.Ordinal));

        var before = new OrderStatusBook(day, true, [.. book.States.Select(state => state == held ? state with { Stop = null, TakeProfit = null } : state)]);

        Assert.Equal(
            [
                $"the open trade M2 of {IndexNight}, {held.Who} is drawn with its stop at $41.25, and its account sells it by none",
                $"the open trade M2 of {IndexNight}, {held.Who} is drawn with its take-profit at $67.50, and its account sells it by none",
            ],
            SiteSweep.Exits(drawing.First(page => page.Address == rule).Html, before).Distinct().ToArray());
    }

    // A fill check watches a book's holding at the stop and the take-profit its book's exit placed, and Reached today says what
    // the close decided for it as its book sells it, at that close, where a rule's trade sells at tomorrow's open.
    // see: A fill check watches a book's holding at its stop and its take-profit, and Reached today says it sells at that close
    [Fact]
    public void AFillCheckWatchesABookHoldingAtItsStopAndTakeProfitAndReachedTodaySaysItSellsAtThatClose()
    {
        var chym = new PaperTrade("CHYM", new DateOnly(2026, 12, 2), 34.68m, null, null, null, 0m, 0, 20, Listed: new DateOnly(2026, 12, 1)) { Target = 51.1182m, ExitStop = 28.7339m };
        var book = SetupNames.WhoOf(EquityBrief.Core.Families.HeavyweightRule.Name, "S&P 400");
        var watched = EquityBrief.Worker.Paper.FillCheck.RuleTradeWatched("MID", book, chym, null, []);

        Assert.Equal([(Core.Quotes.ReachChecks.TakeProfit, 51.1182m), (Core.Quotes.ReachChecks.Stop, 28.7339m)], watched.Select(one => (one.Kind, one.Price)));
        Assert.True(SetupNames.IsBook(book));
        Assert.All(SetupNames.Books, family => Assert.True(SetupNames.IsBook(SetupNames.WhoOf(family, "S&P 600"))));
        Assert.False(SetupNames.IsBook(SetupNames.WhoOf(EquityBrief.Core.Families.SetupFamilies.Pullback, "S&P 400")));

        EquityBrief.Web.App.ReachedRowView Row(string who, string kind, decimal price, decimal? close) =>
            new(kind, who, "CHYM", null, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), price, price, new TimeOnly(10, 0), false) { Close = close };

        var rule = SetupNames.WhoOf(EquityBrief.Core.Families.SetupFamilies.Pullback, "S&P 400");

        Assert.Equal("Closed at $52.00, at or over it: sells at that close", Row(book, Core.Quotes.ReachChecks.TakeProfit, 51.1182m, 52m).ClosedWords);
        // A close under a take-profit the day's high reached says what a sell order at a broker would have done, a book's row as a
        // rule's.
        // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
        Assert.Equal(
            Enumerable.Repeat("Closed at $50.00. " + TakeProfitDue.BrokerWords(51.1182m, new DateOnly(2026, 12, 9)), 2),
            new[] { book, rule }.Select(who => (Row(who, Core.Quotes.ReachChecks.TakeProfit, 51.1182m, 50m) with { Day = new DateOnly(2026, 12, 9) }).ClosedWords));
        Assert.Equal("Closed at $28.10, under it: sells at that close", Row(book, Core.Quotes.ReachChecks.Stop, 28.7339m, 28.1m).ClosedWords);
        Assert.Equal("Closed at $29.00, at or over its stop: still held", Row(book, Core.Quotes.ReachChecks.Stop, 28.7339m, 29m).ClosedWords);
        Assert.EndsWith("sells only at a close below it, at that close", Row(book, Core.Quotes.ReachChecks.Stop, 28.7339m, null).TradeWords);
        Assert.Equal("Closed at $52.00, at or over it: sells at tomorrow's open", Row(rule, Core.Quotes.ReachChecks.TakeProfit, 51.1182m, 52m).ClosedWords);
        Assert.EndsWith("sells only after a close below it, at the next open", Row(rule, Core.Quotes.ReachChecks.Stop, 28.7339m, null).TradeWords);
    }
}
