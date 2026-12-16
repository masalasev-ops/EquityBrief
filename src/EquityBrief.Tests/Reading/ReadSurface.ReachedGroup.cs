using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// VTRS's pullback order of 25 Nov reached its $19.23 on 11 Dec with no free cash in its account, worked by hand over a
// constructed index: Plans draws it in a group of its own, its plan saying why nothing was bought, and a record the night
// wrote before it named the session reads it from the order's plan.
public partial class ReadSurface
{
    // see: An order reached and not bought stands in a group of its own on Plans and in place of the no-plan line on its stock's page
    [Fact]
    public void AnOrderReachedAndNotBoughtStandsInAGroupOfItsOwnOnPlans()
    {
        const string Reached = "Reached its price on 11 Dec, not bought: no free cash in the account";
        var night = new DateOnly(2026, 12, 11);
        var listed = new DateOnly(2026, 11, 25);
        var row = new PlannedTradeRow("the live Bounce in an uptrend on the S&P 500", "GSPC", "pullback", "VTRS", listed, 1, 19.80m, 17.10m, null, null, 10,
            new PlanOrder("the average within 15 sessions", PlanPoints.Average, 19.23, 15, PlanPoints.TypicalStop(2), 17.10, null, 0.4, null, [], null, null, 10),
            night, 19.23m, false, null, null, null);
        var trade = new PaperTrade("VTRS", night, 19.23m, 17.10m, null, null, null, 1, Listed: listed);
        var account = new AccountOrders("Bounce in an uptrend on the S&P 500", false, [], [], "pullback") { Walked = [new PaperTaken(trade, 0, PaperAccount.UnderTheCash)] };
        var index = new IndexOrders("GSPC", "S&P 500", [row], [account], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var book = new OrderStatusBook(night, true, OrderStatuses.Of(index, night, true));

        var order = Assert.Single(PlanScreen.ReachedOn([row], night, book));

        Assert.Equal(("VTRS", Reached), (order.Ticker, order.Status!.Words));
        Assert.Empty(PlanScreen.ReachedOn([row], new DateOnly(2026, 12, 14), book));
        Assert.Empty(PlanScreen.BoughtOn([row], night, book));
        Assert.Empty(PlanScreen.StillWaiting([row], night, book));

        var entry = new PlanEntryView(PlanEntryView.Reached, "pullback", "VTRS") { Order = order, Listed = listed, Since = listed };
        var plans = WebUtility.HtmlDecode(new MarkRenderer().EveryPlan([entry], night, "sp500", null));

        Assert.Contains("data-reached=\"1\"", plans, StringComparison.Ordinal);
        Assert.Contains("data-g=\"reached\">Reached its price today, not bought</div>", plans, StringComparison.Ordinal);
        Assert.Contains("data-g=\"reached\" data-ticker=\"VTRS\" data-family=\"pullback\" data-listed=\"2026-11-25\"", plans, StringComparison.Ordinal);
        Assert.Contains("1 order reached its price today and was not bought.", plans, StringComparison.Ordinal);
        Assert.Contains(Reached + ". Nothing was bought, and the order waits no longer.", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("Bought only if the price falls", plans, StringComparison.Ordinal);

        // Why it is here names the setup that picked it and what its order came to; no word of a fall it waits for or of a day that
        // cancels it, which a bought order's says no more.
        Assert.Contains("Picked by the Bounce in an uptrend setup on 25 Nov 2026. A strong stock dips to a price where it has bounced before. " + Reached + ".", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("cancelled if not filled", plans, StringComparison.OrdinalIgnoreCase);

        var taken = order with { Bought = "Bought on 11 Dec at $19.23" };
        var boughtToday = WebUtility.HtmlDecode(new MarkRenderer().EveryPlan([entry with { Group = PlanEntryView.BoughtToday, Order = taken }], night, "sp500", null));

        Assert.Contains("A strong stock dips to a price where it has bounced before. Bought on 11 Dec at $19.23.", boughtToday, StringComparison.Ordinal);
        Assert.DoesNotContain("cancelled if not filled", boughtToday, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("buys if it falls", boughtToday, StringComparison.OrdinalIgnoreCase);

        // A record the night wrote before it named the session takes it from the order's plan, and only a live rule's order at a
        // price does.
        var earlier = book.OfFamily("pullback", "VTRS", listed)! with { ReachedOn = null, Reason = "no cash at the open", StoredWords = "Not bought: no cash at the open" };

        Assert.True(OrderStatuses.WordedBeforeReached([earlier]));
        Assert.False(OrderStatuses.WordedBeforeReached(book.States));
        Assert.Equal(Reached, Assert.Single(OrderStatuses.WithReached([earlier], new HashSet<(string, string, DateOnly)> { ("pullback", "VTRS", listed) })).Words);
        Assert.Equal("Not bought: no cash at the open", Assert.Single(OrderStatuses.WithReached([earlier], new HashSet<(string, string, DateOnly)>())).Words);
    }
}
