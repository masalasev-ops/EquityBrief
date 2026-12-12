using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// MET's short-term dip order of 11 Dec, whose levels set no price, worked by hand over a constructed index: it reads as not
// bought on its own night as on every night after, and never as buying at the next open.
public partial class ReadSurface
{
    // see: An order whose levels set no price reads as not bought from its own night on every page, and never as buying at the open
    [Fact]
    public void AnOrderWhoseLevelsSetNoPriceIsNotBoughtFromItsOwnNight()
    {
        var night = new DateOnly(2026, 12, 11);
        var order = new PlanOrder("the average within 3 sessions", PlanPoints.Average, null, 3, PlanPoints.TypicalStop(2), 85, null, 2.1, null, [], null, null, 10);
        var row = new PlannedTradeRow("the live Short-term dip on the S&P 500", "GSPC", "dip", "MET", night, 1, 88.72m, 85m, null, null, 10, order, null, null, false, null, null, null);
        var account = new AccountOrders("Short-term dip on the S&P 500", false, [], [], "dip");
        var index = new IndexOrders("GSPC", "S&P 500", [row], [account], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var met = new OrderStatusBook(night, true, OrderStatuses.Of(index, night, true)).OfFamily("dip", "MET", night)!;
        const string NotBought = "Not bought: " + EquityBrief.Core.Paper.PlanOrderWords.NoPrice;

        Assert.True(order.PlacesNoPrice());
        Assert.Equal((OrderStatus.NotBought, EquityBrief.Core.Paper.PlanOrderWords.NoPrice, night, NotBought), (met.Kind, met.Reason, met.On, met.Words));
        Assert.Empty(RevisionScreen.NameTrades("MET", [met], [row], night, 88.72m));
        Assert.Equal(EquityBrief.Core.Paper.PlanOrderWords.NoPrice, PlanScreen.IndexRows([], [row]).Single().Unfilled);

        // The night after, its row marked unfilled, it reads the same.
        var monday = new DateOnly(2026, 12, 14);
        var marked = row with { NotFilled = true, Why = EquityBrief.Core.Paper.PlanOrderWords.NoPrice, WhyOn = night };

        Assert.Equal(NotBought, new OrderStatusBook(monday, true, OrderStatuses.Of(index with { Planned = [marked] }, monday, true)).OfFamily("dip", "MET", night)!.Words);

        // The stock's short version says no order was placed, never that it buys at the next open.
        var card = new DecisionCardView("GSPC", night, "dip", "MET", "The short-term dip on the S&P 500", 88.72m, null, null, [], null, Cap: 10) with { Zone = new ZoneBuy(0m, 3, 88.72m, null, NoBuy: true) };
        var lead = WebUtility.HtmlDecode(MarkRenderer.ShortVersionLead(card, null));

        Assert.Contains("no price to buy at from its levels tonight, so no order was placed and nothing is bought", lead, StringComparison.Ordinal);
        Assert.DoesNotContain("next open, at whatever price", lead, StringComparison.Ordinal);
    }
}
