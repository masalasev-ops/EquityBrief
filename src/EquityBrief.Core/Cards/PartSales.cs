namespace EquityBrief.Core.Cards;

// One part of a trade sold while the rest was held: the session and the price it sold at, how much of the shares bought had
// sold once it did, and whether its sale raised the stop on the rest to the buy.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public readonly record struct PartSale(DateOnly On, decimal Price, decimal Sold, bool Raises);

// A trade sold in parts read in whole shares: what it has sold and holds by a session, what those sales paid in, and what the
// whole came to once the rest sold. Every account, statement and page counts a part here, so no two of them can differ on
// what a half-sold trade is worth.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public static class PartSales
{
    // A third of a whole number of shares comes back a hair under it, and is that number.
    const decimal Hair = 0.000001m;

    // The parts a trade sold, oldest first: a plan's as its own walk sold them, or the one half a book or a pick sold.
    public static IReadOnlyList<PartSale> Of(PaperTrade trade) =>
        trade.Parts.Count > 0 ? trade.Parts
        : trade is { HalfSoldOn: { } on, HalfSale: { } at } ? [new PartSale(on, at, 0.5m, true)]
        : [];

    // The whole shares sold once a share of them had, the odd one kept with the rest.
    public static long SoldOf(long shares, decimal sold) => (long)Math.Floor((shares * sold) + Hair);

    // The shares still held once the parts sold by a session had.
    public static long Left(PaperTrade trade, long shares, DateOnly by) =>
        shares - Of(trade).Where(part => part.On <= by).Select(part => SoldOf(shares, part.Sold)).DefaultIfEmpty(0).Max();

    // What the parts sold by a session paid in, each less its share of the round trip's half at the sale.
    public static decimal Paid(PaperTrade trade, long shares, DateOnly by) =>
        Each(trade, shares).Where(part => part.On <= by).Sum(part => PaidFor(trade, part.Shares, part.Price));

    // The shares each part sold, with its session and its price.
    public static IEnumerable<(DateOnly On, long Shares, decimal Price)> Each(PaperTrade trade, long shares)
    {
        var before = 0L;

        foreach (var part in Of(trade))
        {
            var sold = SoldOf(shares, part.Sold);

            yield return (part.On, sold - before, part.Price);

            before = sold;
        }
    }

    // What shares sold at a price pay in: their price less half the round trip.
    public static decimal PaidFor(PaperTrade trade, long shares, decimal price) =>
        (shares * price) - (trade.RoundTrip is { } trip ? shares * trip / 2m : 0m);

    // The price the rest of a trade sold at: the one it is stored with, or read back from the whole trade's sale, which counts
    // each part by its share; its sale for a trade that sold whole.
    public static decimal? RestOf(PaperTrade trade)
    {
        var parts = Of(trade);

        if (trade.Sale is not { } sale || parts.Count == 0 || parts[^1].Sold >= 1m)
        {
            return trade.Sale;
        }

        if (trade.RestSale is { } rest)
        {
            return rest;
        }

        var (before, counted) = (0m, 0m);

        foreach (var part in parts)
        {
            counted += (part.Sold - before) * part.Price;
            before = part.Sold;
        }

        return Math.Round((sale - counted) / (1m - before), 4, MidpointRounding.AwayFromZero);
    }

    // What every share of a trade that ended paid in, its parts at their prices and the rest at its own, less the round trip's
    // half at the sale; none while it is open.
    public static decimal? Proceeds(PaperTrade trade, long shares)
    {
        if (RestOf(trade) is not { } rest)
        {
            return null;
        }

        var parts = Each(trade, shares).ToArray();

        return parts.Sum(part => PaidFor(trade, part.Shares, part.Price)) + PaidFor(trade, shares - parts.Sum(part => part.Shares), rest);
    }

    // What a trade that ended made in dollars, every share's sale and the dividends it was paid less what it paid and its round trip;
    // none while it is open.
    // see: Paper trades count their dividends as the funds do
    public static decimal? Made(PaperTrade trade, long shares) =>
        Proceeds(trade, shares) is { } proceeds ? proceeds + TradeDividends.Paid(trade, shares) - (shares * trade.Buy) - (trade.RoundTrip is { } trip ? shares * trip / 2m : 0m) : null;

    // A trade's price a share with its sold parts counted at theirs and what is left at the price given, each by its share.
    public static decimal Blended(PaperTrade trade, DateOnly by, decimal price) => Blended(Of(trade).Where(part => part.On <= by), price);

    // The same over the whole shares an account holds, as its statement counts them: each part's shares at its price and the
    // shares left at the price given.
    public static decimal Blended(PaperTrade trade, DateOnly by, decimal price, long shares)
    {
        var parts = Each(trade, shares).Where(part => part.On <= by).ToArray();
        var sold = parts.Sum(part => part.Shares);

        return shares <= 0 || sold == 0 ? Blended(trade, by, price) : (parts.Sum(part => part.Shares * part.Price) + ((shares - sold) * price)) / shares;
    }

    public static decimal Blended(IEnumerable<PartSale> parts, decimal price)
    {
        var (before, counted) = (0m, 0m);

        foreach (var part in parts)
        {
            counted += (part.Sold - before) * part.Price;
            before = part.Sold;
        }

        return before == 0m ? price : counted + ((1m - before) * price);
    }

    // A part's share of the whole in words, as a sentence names it.
    public static string ShareWords(decimal share) => Math.Round(share, 4) switch
    {
        1m => "all of it",
        0.6667m => "two thirds",
        0.75m => "three quarters",
        0.5m => "half",
        0.3333m => "a third",
        0.25m => "a quarter",
        0.1667m => "a sixth",
        0.125m => "an eighth",
        _ => "a part",
    };

    // Whether a part sold by a session raised the stop on the rest to the buy.
    public static bool Raised(PaperTrade trade, DateOnly by) => Of(trade).Any(part => part.Raises && part.On <= by);
}
