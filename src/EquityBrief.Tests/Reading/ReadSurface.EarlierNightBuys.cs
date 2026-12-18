using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the phase 24 seventh review's second defect: a holding's return since bought is stored for the newest night alone, so an
// earlier night read none for every holding and its Home and Plans drew the whole book as new buys, "reshuffled tonight and also
// buy 9" on a night nothing reshuffled. The night of 15 Dec here holds H, chosen at the reshuffle of 1 Dec, and NEW, chosen on
// the 15th; only NEW is a buy of that night.
// see: An earlier night's pages draw a monthly book's buys as the stocks it chose that night, and every other holding as held
public partial class ReadSurface
{
    [Fact]
    public void AnEarlierNightDrawsAsBuysOnlyTheHoldingsItsBookChoseThatNight()
    {
        var (reshuffle, night) = (new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15));
        var card = new HeavyweightCardView("Sector heavyweights", "words", "the rule", 251, reshuffle, new DateOnly(2027, 1, 4),
            [
                new HeavyweightHoldingCell("H", null, "Consumer Discretionary", reshuffle, 0.05, reshuffle, 190m, 180, false),
                new HeavyweightHoldingCell("NEW", null, "Energy", night, 0.05, night, 110m, 100, false),
            ],
            [], [], null);

        Assert.Equal(["NEW"], SinglePageApp.PlanlessBuys("sp400", null, card, null, night: night).Select(buy => buy.Ticker));
        Assert.Empty(SinglePageApp.PlanlessBuys("sp400", null, card, null, night: night.AddDays(1)));

        Assert.True(SinglePageApp.ChosenOnTheNight(night, null, night));
        Assert.False(SinglePageApp.ChosenOnTheNight(reshuffle, null, night));
        Assert.True(SinglePageApp.ChosenOnTheNight(reshuffle, null, null));
        Assert.False(SinglePageApp.ChosenOnTheNight(reshuffle, 0.02, null));
    }
}
