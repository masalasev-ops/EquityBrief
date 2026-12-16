using EquityBrief.Core.Families;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Home's idea card under its prices: each stop and take-profit price's distance from the buy as a percentage and in typical
// daily moves, and the block of how 10 trades with its plan tend to end.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public partial class ReadSurface
{
    internal static string[] PlanOddsScreenRows => [CheckReach.Key("15.24 Home", "How a plan tends to end")];

    [Fact]
    public void HomesIdeaCardSaysEachPricesDistanceAndHowItsPlanTendsToEnd()
    {
        var odds = new PlanOddsView(2, 2, 4, 20, 250, 100, 90, 60, 0.31);
        var home = System.Net.WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Ideas = [new HomeIdea(SetupFamilies.Pullback, "HAND", null, "A dip.", 100m, 96m, 108m, false, null, Odds: odds)], IdeasCount = 1 }, string.Empty));

        Assert.Contains("4.0% down, 2 typical days' moves", home, StringComparison.Ordinal);
        Assert.Contains("8.0% up, 4 typical days' moves", home, StringComparison.Ordinal);
        Assert.Contains("<div class=\"oh\">Out of 10 trades with this plan</div>", home, StringComparison.Ordinal);

        var without = System.Net.WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Ideas = [new HomeIdea(SetupFamilies.Pullback, "HAND", null, "A dip.", 100m, 96m, 108m, false, null)], IdeasCount = 1 }, string.Empty));

        Assert.DoesNotContain("data-odds", without, StringComparison.Ordinal);
        Assert.Contains("4.0% down", without, StringComparison.Ordinal);
    }

    // Home's card of a book's buy says why it has no odds, and a card whose odds are not worked yet says nothing in their place.
    // see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
    [Fact]
    public void HomesCardOfABooksBuySaysItHasNoOddsBecauseItHasNoTimeLimit()
    {
        string Drawn(string family) => new SinglePageApp().HomeRegion(
            new MarkRenderer(), Day() with { Ideas = [new HomeIdea(family, "QLT", null, "Chosen.", 100m, 96m, 108m, false, null)], IdeasCount = 1, Watching = [] }, string.Empty);

        Assert.Single(Blocks(Drawn(QualityRule.Name), "data-odds-none><p class=\"rnote\">No odds for this card: it has no time limit, because it sells when a monthly reshuffle drops it and not after"));
        Assert.DoesNotContain("data-odds-none", Drawn(SetupFamilies.Pullback), StringComparison.Ordinal);
    }
}
