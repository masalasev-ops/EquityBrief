namespace EquityBrief.Core.Paper;

// A price as every page draws it, to the cent. A stop or a buy worked from typical daily moves is stored to more places than a page
// draws, so the money at risk at the stop and the gap past it are worked from those prices as drawn, and tally with them.
// see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
public static class DrawnPrices
{
    public static decimal Cent(decimal price) => decimal.Round(price, 2, MidpointRounding.AwayFromZero);

    // What a holding would lose if sold at its stop, none where the stop as drawn stands at or over the buy as drawn.
    public static decimal? Risk(decimal shares, decimal paid, decimal stop) =>
        Cent(paid) > Cent(stop) ? shares * (Cent(paid) - Cent(stop)) : null;
}
