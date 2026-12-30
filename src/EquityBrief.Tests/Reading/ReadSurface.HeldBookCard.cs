using System.Net;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the phase 24 seventh review's third defect: Plans' card for a monthly book's holding read the night it was picked and
// the card of that night, so H, chosen on 1 Dec and bought on 2 Dec at $189.54, read "Bought at: not stored", "Held since 1 Dec",
// a buy "at whatever price it opens" though the book buys in a range from 1 Dec, and "sold at the next day's open" though a book
// sells at that close. The card now reads the trade its account holds.
// see: A held trade's plan card reads the trade its account holds, and sells as its account sells
public partial class ReadSurface
{
    [Fact]
    public void AHeldBooksPlanCardReadsTheTradeItsAccountHoldsAndSellsAsItsAccountSells()
    {
        var (chosen, bought, night) = (new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 16));
        var trade = new OrderStatus("MID", SetupNames.WhoOf(HeavyweightRule.Name, "S&P 400"), "H", chosen, OrderStatus.Bought)
        {
            Family = HeavyweightRule.Name,
            BoughtOn = bought,
            Paid = 189.54m,
            Shares = 23,
            Stop = 169.96m,
            TakeProfit = 223.10m,
        };
        var card = new DecisionCardView("MID", chosen, HeavyweightRule.Name, "H", "The sector heavyweights", 188.20m, null, null, [], null);
        var entry = new PlanEntryView(PlanEntryView.Held, HeavyweightRule.Name, "H") { Card = card with { Stop = trade.Stop, Target = trade.TakeProfit }, Since = bought, Close = 195m, Holding = true, Trade = trade };

        var article = WebUtility.HtmlDecode(new MarkRenderer().PlanArticle(entry, night, shown: true));

        Assert.Contains("<dt>Bought at</dt><dd class=\"buy\">$189.54</dd><small>on 2 Dec</small>", article, StringComparison.Ordinal);
        Assert.Contains("Bought on 2 Dec at $189.54, chosen at the reshuffle of 1 Dec.", article, StringComparison.Ordinal);
        Assert.Contains("<dd class=\"stop\" data-fact=\"stop\">$169.96</dd>", article, StringComparison.Ordinal);
        Assert.Contains("<dd class=\"target\" data-fact=\"take-profit\">$223.10</dd>", article, StringComparison.Ordinal);
        Assert.Contains("sold at that close", article, StringComparison.Ordinal);
        Assert.DoesNotContain("sold at the next day's open", article, StringComparison.Ordinal);
        Assert.DoesNotContain("not stored", article, StringComparison.Ordinal);
        Assert.DoesNotContain("at whatever price it opens", article, StringComparison.Ordinal);
        Assert.Contains("in a range from its close of 188.20", article, StringComparison.Ordinal);

        Assert.Equal("sold at that close", MarkRenderer.SoldAfter(HowItSells.AtThatClose(QualityRule.Name)));
        Assert.Equal("sold at the next day's open", MarkRenderer.SoldAfter(HowItSells.AtThatClose("drift")));
    }
}
