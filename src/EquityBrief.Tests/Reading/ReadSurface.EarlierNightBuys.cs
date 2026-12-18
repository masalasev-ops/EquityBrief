using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the phase 24 seventh review's second defect: a sector heavyweights' holding's return since bought is stored for the night
// its holdings are carried to alone, so an earlier night read none for every holding and its Home and Plans drew the whole book
// as new buys, "reshuffled tonight and also buy 9" on a night nothing reshuffled. The night of 15 Dec here holds H, chosen at
// the reshuffle of 1 Dec, and NEW, chosen on the 15th; with the holdings carried past the 15th only NEW is a buy of that night,
// and on the night they are carried to each holding with no return since bought is.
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

        Assert.Equal(["NEW"], SinglePageApp.PlanlessBuys("sp400", null, card with { CarriedPast = night }, null).Select(buy => buy.Ticker));
        Assert.Empty(SinglePageApp.PlanlessBuys("sp400", null, card with { CarriedPast = night.AddDays(1) }, null));
        Assert.Equal(["H", "NEW"], SinglePageApp.PlanlessBuys("sp400", null, card, null).Select(buy => buy.Ticker));

        Assert.True(SinglePageApp.ChosenOnTheNight(night, null, night));
        Assert.False(SinglePageApp.ChosenOnTheNight(reshuffle, null, night));
        Assert.True(SinglePageApp.ChosenOnTheNight(reshuffle, null, null));
        Assert.False(SinglePageApp.ChosenOnTheNight(reshuffle, 0.02, null));
    }

    // The read the card's flag comes from: a holding bought by the night and carried to a later one, on its own index alone.
    [Fact]
    public async Task TheHeavyweightsAreReadCarriedPastANightOnlyOnAnIndexWhoseHoldingsReachALaterOne()
    {
        using var store = UniversesStore();
        var read = Api(store);

        store.Execute("DELETE FROM index_heavyweight_holding;");
        store.Execute("INSERT INTO index_heavyweight_holding (index_code, ticker, entered_on, sector, entry_close, growth, cut, through) VALUES ('MID', 'M2', '2026-12-01', 'Energy', '100', 1.02, '[]', '2026-12-16');");

        Assert.True(await read.HeavyweightsCarriedPastAsync("MID", new DateOnly(2026, 12, 15)));
        Assert.False(await read.HeavyweightsCarriedPastAsync("MID", new DateOnly(2026, 12, 16)));
        Assert.False(await read.HeavyweightsCarriedPastAsync("MID", new DateOnly(2026, 11, 30)));
        Assert.False(await read.HeavyweightsCarriedPastAsync("SML", new DateOnly(2026, 12, 15)));
    }
}
