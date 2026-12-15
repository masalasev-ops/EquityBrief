using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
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
        Assert.Equal("Closed at $28.10, under it: sells at that close", Row(book, Core.Quotes.ReachChecks.Stop, 28.7339m, 28.1m).ClosedWords);
        Assert.Equal("Closed at $29.00, at or over its stop: still held", Row(book, Core.Quotes.ReachChecks.Stop, 28.7339m, 29m).ClosedWords);
        Assert.EndsWith("sells only at a close below it, at that close", Row(book, Core.Quotes.ReachChecks.Stop, 28.7339m, null).TradeWords);
        Assert.Equal("Closed at $52.00, at or over it: sells at tomorrow's open", Row(rule, Core.Quotes.ReachChecks.TakeProfit, 51.1182m, 52m).ClosedWords);
        Assert.EndsWith("sells only after a close below it, at the next open", Row(rule, Core.Quotes.ReachChecks.Stop, 28.7339m, null).TradeWords);
    }
}
