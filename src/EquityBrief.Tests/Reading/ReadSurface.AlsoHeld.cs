using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, the operator's ruling of 2026-12-05 on AHR, COLM and SBH: a stock its own setup's live rule ordered while another
// setup's account holds or has ordered it is one of the night's ideas on Home and a new plan on Plans, naming the other setup by
// what its account did, and a stock the setup's own account holds is still a row of its own.
// see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
public partial class ReadSurface
{
    // The breakout's rule ordered COLM at $46.90 while the drift account held it from 14 Nov, and AHR at $46.90 while the drift
    // account's order of 13 Nov had been cancelled unfilled; the breakout's own account holds HELD.
    static (DecisionCardView Colm, DecisionCardView Ahr, DecisionCardView Own) AlsoHeldCards()
    {
        var drift = HeldAgainView.Of("{\"family\":\"drift\",\"night\":\"2026-11-13\",\"index\":\"GSPC\",\"ordered\":\"46.90\"}")!;
        DecisionCardView Card(string ticker, HeldAgainView held) => new("GSPC", HomeNight, "breakout", ticker, "the breakout rule", 50m, 45m, null, [], null) { HeldAgain = held };

        return (
            Card("COLM", drift with { Fill = 50m, BoughtOn = new DateOnly(2026, 11, 14) }),
            Card("AHR", drift with { Ended = "cancelled: its revision was replaced on 16 Nov" }),
            Card("HELD", new HeldAgainView("breakout", new DateOnly(2026, 10, 20), "GSPC") { Fill = 98.5m, BoughtOn = new DateOnly(2026, 10, 21) }));
    }

    // Worked by hand: Home's ideas are COLM and AHR under the breakout, both buying at $46.90 so both bought only on a dip, the
    // heading "Latest ideas: 2 new, each bought only if its price dips to the buy price" and the chip counting 2; COLM marked
    // "Also held by Strong earnings", AHR marked with nothing and its line saying the drift order bought nothing; HELD the one row
    // under the stocks already held; and the picks proof's reading of Home's ideas finds COLM and AHR.
    [Fact]
    public void AStockItsOwnRuleOrderedWhileAnotherSetupHoldsItIsOneOfHomesIdeasNamingThatSetup()
    {
        var (colm, ahr, own) = AlsoHeldCards();
        var view = Day() with { HeldAgain = [colm, ahr, own], IdeasCount = 2 };
        var region = WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), view, string.Empty));

        Assert.Equal("Latest ideas: 2 new, each bought only if its price dips to the buy price", SinglePageApp.IdeasTitle(view));
        Assert.Contains("data-ideas=\"2\" data-at-open=\"0\" data-on-dip=\"2\"", region, StringComparison.Ordinal);
        Assert.Contains("<span class=\"setup-switch-count\">2</span>", region, StringComparison.Ordinal);

        var colmIdea = Assert.Single(Blocks(region, "<article class=\"home-idea fam-edge also-held\" data-family=\"breakout\" data-ticker=\"COLM\" data-also-held=\"drift\">.*?</article>"));

        Assert.Contains("<b class=\"wo-again wo-also\">Also held by Strong earnings</b>", colmIdea, StringComparison.Ordinal);
        Assert.Contains("COLM met the breakout rules tonight. Earnings drift bought it on 14 Nov and that trade is still open; the breakout's own account holds no trade in it, so its rule placed its order tonight: it buys if it falls to $46.90.", colmIdea, StringComparison.Ordinal);
        Assert.Contains($"<a class=\"home-plan\" href=\"{MarkRenderer.PlanHref("COLM", "500")}\">See the plan</a>", colmIdea, StringComparison.Ordinal);

        var ahrIdea = Assert.Single(Blocks(region, "<article class=\"home-idea fam-edge also-held\" data-family=\"breakout\" data-ticker=\"AHR\" data-also-held=\"\">.*?</article>"));

        Assert.DoesNotContain("wo-also", ahrIdea, StringComparison.Ordinal);
        Assert.Contains("Earnings drift listed it on 13 Nov and its order bought nothing", ahrIdea, StringComparison.Ordinal);

        var ideas = Regex.Matches(region, "<article class=\"home-idea(?![^\"]*again-idea)[^\"]*\" data-family=\"([^\"]+)\" data-ticker=\"([^\"]+)\"");

        Assert.Equal(["COLM", "AHR"], ideas.Select(idea => idea.Groups[2].Value));

        var held = Assert.Single(Blocks(region, "<li class=\"held-row\".*?</li>"));

        Assert.Contains("data-ticker=\"HELD\"", held, StringComparison.Ordinal);
        Assert.DoesNotContain("Held by another setup", region, StringComparison.Ordinal);
    }

    // Worked by hand: Plans holds COLM and AHR as new plans placed on the night, each bought only on a dip, and HELD among the
    // held; COLM's row and its header name the drift account's holding, AHR's neither.
    [Fact]
    public void PlansDrawsAStockItsOwnRuleOrderedWhileAnotherSetupHoldsItAsANewPlanNamingThatSetup()
    {
        var (colm, ahr, own) = AlsoHeldCards();
        var family = new FamilyCardView("breakout", "New high", "h", "e", "r", 1, 1, null, 0, [], [], null) { HeldAgain = [colm, ahr, own] };
        var entries = SinglePageApp.PlanEntries([family], [], [], null, null);

        Assert.Equal([("COLM", "new"), ("AHR", "new"), ("HELD", "held")], entries.Select(entry => (entry.Ticker, entry.Group)));
        Assert.Equal([true, true, false], entries.Select(entry => entry.OnDip));
        Assert.Equal([HomeNight, HomeNight], entries.Take(2).Select(entry => entry.Listed));

        var html = WebUtility.HtmlDecode(new MarkRenderer().EveryPlan(entries, HomeNight, "500", "COLM"));

        Assert.Contains("3 plans: 2 new, 0 waiting to buy, 0 bought today and 1 already held that met the rules again.", html, StringComparison.Ordinal);

        var colmRow = Assert.Single(Blocks(html, "<a class=\"pl-row[^>]*data-g=\"new\" data-ticker=\"COLM\"[^>]*data-listed=\"2026-10-30\".*?</a>"));

        Assert.Contains("<span class=\"r-again r-also\" data-also-held=\"drift\">Also held by Strong earnings</span>", colmRow, StringComparison.Ordinal);
        Assert.DoesNotContain("r-also", Assert.Single(Blocks(html, "<a class=\"pl-row[^>]*data-ticker=\"AHR\".*?</a>")), StringComparison.Ordinal);
        Assert.Contains("<span class=\"also-family\" data-also-held=\"drift\">Also held by Strong earnings</span>", Assert.Single(Blocks(html, "<article class=\"pl-plan[^\"]*\" id=\"[^\"]*\" data-plan=\"COLM\".*?</header>")), StringComparison.Ordinal);
        Assert.DoesNotContain("Held by another setup", html, StringComparison.Ordinal);
    }
}
