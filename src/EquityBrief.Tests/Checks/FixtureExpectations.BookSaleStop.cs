using EquityBrief.Core.Cards;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the phase 24 seventh review's mutation m9, which survived: a book's holding sells at the stop its exit keeps, so where its
// stored row also carries a stop placed with its order, the sale names the exit's. Worked by hand: a holding of a book of 20
// bought at 100.00 with 92.00 placed and its exit keeping 95.00 sells under 95.00, and the stop it sold under is 95.00; one
// whose exit keeps none sells under the 92.00 it was placed with.
// see: A book holding's stop and take-profit sell at the close past them, and its order line says so
public partial class FixtureExpectations
{
    [Fact]
    public void ABooksSaleNamesTheStopItsExitKeptOverTheOnePlacedWithItsOrder()
    {
        var night = new DateOnly(2026, 12, 9);
        var held = new PaperTrade("BKS", night.AddDays(-7), 100m, 92m, night, 94m, null, 1, BookHoldings: 20, Listed: night.AddDays(-8)) { ExitStop = 95m };

        Assert.Equal(95m, PaperAccount.StopAtSale(held));
        Assert.Equal(92m, PaperAccount.StopAtSale(held with { ExitStop = null }));
    }
}
