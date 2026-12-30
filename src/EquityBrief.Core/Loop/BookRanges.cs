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

    // The first night the page's own S&P 500 book of sector heavyweights is bought in its range. Its account reads that book, which
    // no registered rule names, so its orders had stated the range from the books' first ranged night while its account paid the
    // open whatever it was. A buy of an earlier night keeps the fill it has.
    // see: The S&P 500's Sector heavyweights account buys in the range its orders state from the reshuffle of January 2027
    public static DateOnly PageBookFrom { get; } = new(2027, 1, 4);

    // The range a book's buy is bought in, from its night's close and typical daily move; none where either is not above nought.
    public static BuyRange? Of(double close, double typicalMove) => BuyRanges.Of(close, typicalMove, Widths);

    // Whether a live book's buy of a family kept on a night is bought in the range, as its card reads it.
    public static bool RangedFamily(string family, DateOnly night) =>
        night >= From && (family == Families.HeavyweightRule.Name || family == Families.QualityRule.Name || family == Families.ImprovingRule.Name);

    // The last session a book's order can buy on: the second after the night that placed it where it buys in the range, else the next.
    public static DateOnly LastDay(string family, DateOnly listed) =>
        Paper.PlanOrderWords.LastDay(listed, RangedFamily(family, listed) ? BuyRanges.OrderSessions : 1);

    // The card's words for a book's buy in its range, in the operator's words, and the plans list's.
    public static string CardWords(decimal ceiling, decimal? floor) =>
        $"Buys at the next open if it opens at or under {Dollars(ceiling)}. If it opens higher, an order waits at {Dollars(ceiling)} for {BuyRanges.OrderSessions} days."
        + (floor is { } under ? $" If it opens under {Dollars(under)}, there is no trade." : string.Empty);

    public static string ListWords(decimal ceiling) => $"Buys at up to {Dollars(ceiling)}";

    // The same with no price stated, after "it buys", where a page holds neither the close it was chosen at nor its typical day.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public static string InRangeShort { get; } = $"only inside its price range, at the next open or within {BuyRanges.OrderSessions} days";

    // How a strategy's buy kept on a night is made, after "it buys": inside its range for a monthly strategy's from its first ranged
    // night, else at the next open.
    public static string HowItBuys(string family, DateOnly night) => RangedFamily(family, night) ? InRangeShort : "at the next open";

    // The card's words on the last day its order waits. Where the first of its two mornings was clear only its price is left to come to;
    // where that morning's news held it back it buys on the last day as it would have on the first.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public static string LastDayWords(decimal ceiling, decimal? floor, DateOnly day, bool heldFirst) =>
        heldFirst
            ? $"Buys at the next open if it opens at or under {Dollars(ceiling)}. If it opens higher, an order waits at {Dollars(ceiling)} that day, its last."
                + (floor is { } under ? $" If it opens under {Dollars(under)}, there is no trade." : string.Empty)
            : $"Buys at {Dollars(ceiling)} or under on {Day(day)}, its last day, and nothing is bought if it does not trade there.";

    // The card's words while the news holds its order back on the first of its two mornings: what is left is its last day.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public static string AfterHeldWords(decimal ceiling, decimal? floor, DateOnly held, DateOnly last) =>
        $"Nothing is bought on {Day(held)}; if its news is clear on {Day(last)}, its last day, it buys at the open if it opens at or under {Dollars(ceiling)}, else at {Dollars(ceiling)} that day."
            + (floor is { } under ? $" If it opens under {Dollars(under)}, there is no trade." : string.Empty);

    // A book's order of a night before its range began.
    public const string AtAnyOpen = "Buys at the next open, at whatever price it opens.";

    // A new order's line in the night's order changes for a book's buy in its range.
    public static string OrderWords(decimal ceiling, decimal? floor) =>
        $"buy at the next open at or under {Dollars(ceiling)}, else at {Dollars(ceiling)} within {BuyRanges.OrderSessions} days" + (floor is { } under ? $"; no trade if it opens under {Dollars(under)}" : string.Empty);

    static string Dollars(decimal price) => "$" + price.ToString("#,##0.00", System.Globalization.CultureInfo.InvariantCulture);

    static string Day(DateOnly day) => day.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture);
}
