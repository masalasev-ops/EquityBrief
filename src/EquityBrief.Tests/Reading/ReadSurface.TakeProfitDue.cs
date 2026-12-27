using System.Globalization;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to them. A
// trade whose high reached its take-profit while its account held on says what a broker's sell order would have done; the case
// for promotion opens with a standing entry; Home names it from two weeks before the run until it is decided.
// see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
public partial class ReadSurface
{
    // MO bought with its take-profit at 79.81: on the checked day its high passed it and it closed at 79.50, so the row
    // says the account still holds and what a broker's order would have done that day; a close at 79.81 still sells tomorrow.
    [Fact]
    public void ATakeProfitTheCloseStoodUnderSaysWhatABrokersOrderWouldHaveDone()
    {
        var row = new ReachedRowView(ReachChecks.TakeProfit, "the AI stock picker on the S&P 500", "MO", null, ExitsNight, new DateOnly(2026, 11, 27), 79.81m, 80.1m, new TimeOnly(10, 0), false) { Day = new DateOnly(2026, 12, 3) };

        Assert.Equal(
            "Closed at $79.50. At a broker, a sell order at $79.81 would have filled on 3 Dec 2026. This paper account sells only after a close at or above it, so it still holds.",
            (row with { Close = 79.5m }).ClosedWords);
        Assert.Equal("Closed at $79.81, at or over it: sells at tomorrow's open", (row with { Close = 79.81m }).ClosedWords);
        Assert.Null(row.ClosedWords);

        // A stop under the close says nothing of a broker: the ruling is the take-profit's alone.
        Assert.Equal("Closed at $74.80, at or over its stop: still held", (row with { Kind = ReachChecks.Stop, Price = 74.8m, Close = 74.8m }).ClosedWords);
    }

    // The session read for a trade is the newest from its buy whose high reached the take-profit and whose close stayed under
    // it: a session before the buy, one closing at the take-profit and one whose high fell short are none of them.
    [Fact]
    public void TheSessionABrokersOrderWouldHaveFilledOnIsTheNewestTheAccountHeldOnThrough()
    {
        var bought = new DateOnly(2026, 11, 27);
        (DateOnly, decimal, decimal)[] bars =
        [
            (new DateOnly(2026, 11, 26), 85m, 78m),
            (bought, 80m, 79m),
            (new DateOnly(2026, 11, 30), 79.80m, 79m),
            (new DateOnly(2026, 12, 1), 81m, 79.81m),
            (new DateOnly(2026, 12, 2), 79.81m, 79.80m),
            (new DateOnly(2026, 12, 3), 79m, 78m),
        ];

        Assert.Equal(new DateOnly(2026, 12, 2), TakeProfitDue.NewestReached(bars, bought, 79.81m));
        Assert.Equal(bought, TakeProfitDue.NewestReached(bars.Take(3), bought, 79.81m));
        Assert.Null(TakeProfitDue.NewestReached(bars.Take(1), bought, 79.81m));
        Assert.Null(TakeProfitDue.NewestReached(bars, bought, 90m));
    }

    // The same read over a store's bars, as Accounts and the stock's page ask it.
    [Fact]
    public async Task TheStoredBarsNameTheNewestSessionATakeProfitWasReachedAndHeldOn()
    {
        using var store = new TemporaryStore().Migrated();

        foreach (var (day, high, close) in new[] { ("2026-11-27", "80.00", "79.00"), ("2026-11-30", "80.50", "79.60"), ("2026-12-01", "79.00", "78.00"), ("2026-12-02", "82.00", "81.00") })
        {
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('MO', '{day}', '{close}', '{high}', '{close}', '{close}', 1000, 'bulk', '2026-12-03T21:10:00Z', '{close}');");
        }

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 3, 2, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var bought = new DateOnly(2026, 11, 27);
        var held = await read.TakeProfitsHeldOnAsync([("MO", bought, 79.81m), ("MO", bought, 85m), ("ABC", bought, 10m)]);

        Assert.Equal(new DateOnly(2026, 11, 30), Assert.Single(held).Value);
        Assert.Equal(("MO", bought, 79.81m), held.Single().Key);
    }

    // A dividend after the sessions read lowers their stored prices, and the take-profit is read against the prices as they
    // traded: 30 Nov's stored high of $79.50 traded at $80.31 over its $80 take-profit, its close at $79.30 under it.
    // see: The pages and the fill checks compare an order's level with the session's prices as they traded, as the night's walk does
    [Fact]
    public async Task ATakeProfitHeldOnIsReadAgainstThePricesAsTheyTradedAndNotAsALaterDividendLowersThem()
    {
        using var store = new TemporaryStore().Migrated();

        foreach (var (day, high, close, raw) in new[] { ("2026-11-27", "78.50", "78.00", "78.80"), ("2026-11-30", "79.50", "78.50", "79.30"), ("2026-12-01", "79.00", "78.00", "78.00") })
        {
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('WDV', '{day}', '{close}', '{high}', '{close}', '{close}', 1000, 'bulk', '2026-12-03T21:10:00Z', '{raw}');");
        }

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 3, 2, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var bought = new DateOnly(2026, 11, 27);
        var held = await read.TakeProfitsHeldOnAsync([("WDV", bought, 80m), ("WDV", bought, 80.40m)]);

        Assert.Equal(new DateOnly(2026, 11, 30), Assert.Single(held).Value);
        Assert.Equal(("WDV", bought, 80m), held.Single().Key);
    }

    // Home's line stands from two weeks before the run, links to the case's entry and goes once the operator has decided.
    [Fact]
    public void HomeNamesTheDecisionFromTwoWeeksBeforeTheRunUntilItIsDecided()
    {
        Assert.Equal(string.Empty, SinglePageApp.HomeDueLine(new DateOnly(2027, 1, 22)));
        Assert.Equal(string.Empty, SinglePageApp.HomeDueLine(null));
        Assert.Equal(string.Empty, SinglePageApp.HomeDueLine(new DateOnly(2027, 1, 25), decided: true));

        var line = SinglePageApp.HomeDueLine(new DateOnly(2027, 1, 23));

        Assert.Contains("A decision is due at the run of 6 Feb: selling at the take-profit during the day. ", line, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"{SinglePageApp.CaseRoute}?at=take-profit-due\">See the case.</a>", line, StringComparison.Ordinal);
        Assert.Contains("data-due=\"2027-02-06\"", line, StringComparison.Ordinal);
    }

    // The case for promotion opens with the standing entry: each running revision with its long test and its paper record
    // selling after a close, and selling during the day not tested and not trading until that stage lands.
    [Fact]
    public void TheCaseForPromotionOpensWithTheDecisionDueAtTheRunOf6Feb()
    {
        var one = ConstructedCase();
        PromotionRowView[] rows = [new("SML", "S&P 600", "pullback", false, 7, new DateOnly(2026, 11, 16), one.RunningSame, [one]) { Long = new PromotionLong(0.21, 1214) { Run = "loop-rules-long-SML-20270102T120000Z" } }];
        var page = new SinglePageApp().CaseRegion(new PromotionPageView(new DateOnly(2027, 2, 5), false, rows, 1214, 3));
        var entry = page.IndexOf("id=\"take-profit-due\"", StringComparison.Ordinal);

        Assert.True(entry >= 0);
        Assert.True(entry < page.IndexOf("Every running revision against its variants", StringComparison.Ordinal));
        Assert.Contains(TakeProfitDue.Title, page, StringComparison.Ordinal);

        var body = SinglePageApp.TakeProfitDueBody(rows);

        Assert.Contains("<td data-h=\"Long test, selling after a close\" data-past-run=\"loop-rules-long-SML-20270102T120000Z\" data-past-of=\"SML|pullback\">From 2019: $0.21 more per $1 risked than the index's other stocks bought the same way, over 1,214 trades.</td>", body, StringComparison.Ordinal);
        Assert.Contains("<td data-h=\"Paper record, selling after a close\">+$0.06 over 61 closed, since 23 Nov 2026</td>", body, StringComparison.Ordinal);
        Assert.Contains($">{TakeProfitDue.NotTested}</td>", body, StringComparison.Ordinal);
        Assert.Contains($">{TakeProfitDue.NotTrading}</td>", body, StringComparison.Ordinal);
        Assert.Contains("data-index=\"S&amp;P 600\"", body, StringComparison.Ordinal);
    }

    // The broker's sentence on an Accounts row and on the stock page's held trade, beside the account's own standing.
    [Fact]
    public void AnOpenTradeHeldOnPastItsTakeProfitSaysSoOnItsRow()
    {
        var words = TakeProfitDue.BrokerWords(79.81m, new DateOnly(2026, 11, 30));

        Assert.Equal("At a broker, a sell order at $79.81 would have filled on 30 Nov 2026. This paper account sells only after a close at or above it, so it still holds.", words);
        Assert.DoesNotContain(SiteSweep.DuringTheDay, phrase => words.Contains(phrase, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(string.Empty, string.Join("|", SiteSweep.DayExits($"<p>{words}</p>")));
        Assert.Equal("2027-02-06", TakeProfitDue.DecidedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }
}
