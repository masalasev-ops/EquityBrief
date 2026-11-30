namespace EquityBrief.Core.Loop;

// The books' buy range, on the operator's ruling that a buy at the next open at whatever price it opens is not acceptable,
// the rule freeze lifted for this change alone: each live book on each index, the sector heavyweights, Quality at a fair
// price and the Fundamentals family, buys every stock its night keeps in a range from that night's close, at the provisional
// widths the background variants use, a ceiling half a typical daily move above the close and a floor two under it, from the
// first night it runs. An open inside the range buys at the open; an open above the ceiling places an order at the ceiling
// for that session and the next, filling as any order at a level fills, and buys nothing where neither fills; an open under
// the floor buys nothing. The stop and the take-profit are placed from the price paid, as before. It is a change in code that
// changes what each book's trades do, so each book runs a new revision from that night, the revision before keeping its
// record as it stands, and nothing bought before it changes. Once the operator approves the widths table, its widths replace
// these.
// see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
public static class BookRanges
{
    // The first night a live book buys in its range.
    public static DateOnly From { get; } = new(2026, 12, 1);

    // The provisional widths, in the stock's typical daily moves: the ceiling above the night's close and the floor under it.
    public static RangeWidths Widths { get; } = new(0.5, 2);

    // Whether a book's buy kept on a night is bought in the range: an evaluator of one of the nine live books, its night on or
    // after the first night ranged.
    public static bool Ranged(string? evaluator, DateOnly night) =>
        evaluator is not null && Candidates.CodeRevisions.BookOf(evaluator) is not null && night >= From;

    // The range a book's buy is bought in, from its night's close and typical daily move; none where either is not above nought.
    public static BuyRange? Of(double close, double typicalMove) => BuyRanges.Of(close, typicalMove, Widths);

    // Whether a live book's buy of a family kept on a night is bought in the range, as its card reads it.
    public static bool RangedFamily(string family, DateOnly night) =>
        night >= From && (family == Families.HeavyweightRule.Name || family == Families.QualityRule.Name || family == Families.ImprovingRule.Name);

    // The card's words for a book's buy in its range, in the operator's words, and the plans list's.
    public static string CardWords(decimal ceiling, decimal? floor) =>
        $"Buys at the next open if it opens at or under {Dollars(ceiling)}. If it opens higher, an order waits at {Dollars(ceiling)} for {BuyRanges.OrderSessions} days."
        + (floor is { } under ? $" If it opens under {Dollars(under)}, there is no trade." : string.Empty);

    public static string ListWords(decimal ceiling) => $"Buys at up to {Dollars(ceiling)}";

    // A new order's line in the night's order changes for a book's buy in its range.
    public static string OrderWords(decimal ceiling, decimal? floor) =>
        $"buy at the next open at or under {Dollars(ceiling)}, else at {Dollars(ceiling)} within {BuyRanges.OrderSessions} days" + (floor is { } under ? $"; no trade if it opens under {Dollars(under)}" : string.Empty);

    static string Dollars(decimal price) => "$" + price.ToString("#,##0.00", System.Globalization.CultureInfo.InvariantCulture);
}
