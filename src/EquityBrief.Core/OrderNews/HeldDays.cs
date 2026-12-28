using System.Globalization;

namespace EquityBrief.Core.OrderNews;

// The days of an order's wait on which its account may not buy: every trading day from the first the read before a buy binds on
// whose own morning did not answer clear. A morning with no answer counts as not read, so it holds the order as a bad one does.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed record HeldDays(DateOnly From, IReadOnlySet<DateOnly> Clear)
{
    // The days its industry's news alone held it.
    public IReadOnlySet<DateOnly> ByItsIndustry { get; init; } = new HashSet<DateOnly>();

    public bool Holds(DateOnly day) => day >= From && !Clear.Contains(day);

    // Why a held day ends an order, none where it leaves it waiting: a close under its stop on a day its industry's news alone held
    // it, and any trade at or under that stop on every other.
    // see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
    public string? Ended(DateOnly day, double stop, double low, double close) =>
        !Holds(day) ? null
        : ByItsIndustry.Contains(day) ? close < stop ? HeldWords.ClosedUnderItsStop : null
        : low <= stop ? HeldWords.FellToItsStop(day)
        : null;

    // The days held among those given, the first and the last of them, none where none is held.
    public (DateOnly First, DateOnly Last)? Among(IEnumerable<DateOnly> days)
    {
        DateOnly[] held = [.. days.Where(Holds).Order()];

        return held.Length == 0 ? null : (held[0], held[^1]);
    }
}

// Every strategy's held days, off the stored mornings: the first whose read stops a buy, and the mornings each strategy's order on
// a stock was clear to buy.
public sealed record HeldMornings(DateOnly From, IReadOnlyDictionary<(string Index, string Family, string Ticker), IReadOnlySet<DateOnly>> Clear)
{
    static readonly IReadOnlySet<DateOnly> NoDay = new HashSet<DateOnly>();

    // The mornings its industry's news alone held each.
    public IReadOnlyDictionary<(string Index, string Family, string Ticker), IReadOnlySet<DateOnly>> ByItsIndustry { get; init; } = new Dictionary<(string, string, string), IReadOnlySet<DateOnly>>();

    public HeldDays Of(string index, string family, string ticker) =>
        new(From, Clear.GetValueOrDefault((index, family, ticker), NoDay)) { ByItsIndustry = ByItsIndustry.GetValueOrDefault((index, family, ticker), NoDay) };
}

// Why an order the read kept from buying bought nothing in the end, in the words every page and list gives it.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class HeldWords
{
    public const string Opening = "held back by the news";

    // Held on its last day and on every other its price could have been had.
    public const string ToItsEnd = Opening + " to its last day";

    const string NotAgain = ", and its price did not come again";

    // A book's order, which stands for two mornings, held on both.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    public const string BothMornings = Opening + " on both its mornings";

    const string Fell = Opening + " when it fell to its stop on ";

    const string Sold = Opening + ", and the strategy had sold it by ";

    // Held on the days its price came, to the last of them given, and clear on its last day with the price not back.
    public static string Passed(DateOnly heldTo) => Opening + " to " + Day(heldTo) + NotAgain;

    // Its stock traded at or under its stop on a day it was held, so its plan is broken.
    public static string FellToItsStop(DateOnly on) => Fell + Day(on);

    // The strategy without the check had bought and sold the stock before the first day the account could have bought it.
    public static string SoldWithoutIt(DateOnly on) => Sold + Day(on);

    // It closed under its stop on a day its industry's news held it, so its plan is broken.
    public const string ClosedUnderItsStop = "closed below its stop while " + Opening;

    public static bool Is(string? why) => why is not null && (why.StartsWith(Opening, StringComparison.OrdinalIgnoreCase) || ClosedUnder(why));

    static bool ClosedUnder(string why) => string.Equals(why, ClosedUnderItsStop, StringComparison.OrdinalIgnoreCase);

    // What an order still waiting says on the last day it could buy, where that morning's news holds it back.
    public static string OnItsLastDay(DateOnly day) => "Nothing is bought: the news holds it back on " + Day(day) + ", its last day.";

    // What a page's count of orders to buy adds where the news of the next morning holds any of them back: "The news holds 2 of them
    // back on 5 Jan."; none where it holds none.
    public static string? OfThem(IEnumerable<OrderNewsSaid?> news, int of)
    {
        OrderNewsSaid[] held = [.. news.Where(one => one is { Held: true }).Select(one => one!)];
        var count = held.Length.ToString(CultureInfo.InvariantCulture);
        var which = held.Length < of ? count + " of them"
            : held.Length == 1 ? "it"
            : held.Length == 2 ? "both of them"
            : "all " + count + " of them";

        return held.Length == 0 ? null : "The news holds " + which + " back on " + Day(held[0].Day) + ".";
    }

    // The same within the sentence that counts them, for a page counting several strategies' apart: "3 to buy at Tuesday's open, 2 of
    // them held back by the news on 5 Jan"; empty where it holds none.
    public static string Among(IEnumerable<OrderNewsSaid?> news, int of)
    {
        OrderNewsSaid[] held = [.. news.Where(one => one is { Held: true }).Select(one => one!)];
        var which = held.Length < of ? held.Length.ToString(CultureInfo.InvariantCulture) + " of them "
            : of == 1 ? string.Empty
            : of == 2 ? "both "
            : "all " + of.ToString(CultureInfo.InvariantCulture) + " ";

        return held.Length == 0 ? string.Empty : ", " + which + On(held[0].Day);
    }

    // The same of one order, or of the orders listed after it.
    public static string On(DateOnly day) => Opening + " on " + Day(day);

    // What a book's card says of a stock its strategy chose and its account has not bought: held back by the next morning's news, else
    // by a morning's gone by; none where neither held it.
    public static string? NotBought(OrderNewsSaid? next, DateOnly? heldOn) =>
        next is { Held: true } held ? "Not bought: " + On(held.Day) + "."
        : heldOn is { } on ? "Not bought on " + Day(on) + ": " + Opening + "."
        : null;

    // What it says of one its account's order ended without buying, for the news or for its range.
    public static string NeverBought(string ticker, string why) => ticker + " was not bought: " + Because(why) + ".";

    // Why an order bought nothing, for words that have said it bought nothing: the word a plan's walk ends an order on whose price never
    // traded, and a stored reason that says again it was not bought, each as a reader reads it.
    public static string Because(string why) =>
        why == Unfilled ? "its price never came"
        : why.StartsWith(Unbought, StringComparison.OrdinalIgnoreCase) ? why[Unbought.Length..]
        : why;

    public const string Unfilled = "unfilled";

    const string Unbought = "not bought: ";

    // What a stock's own page says within a sentence of one a strategy chose and its account has not bought, none where no morning held it.
    public static string? KeptOut(OrderNewsSaid? next, DateOnly? heldOn) =>
        next is { Held: true } held ? "the news keeps it from buying on " + Day(held.Day)
        : heldOn is { } on ? "the news kept it from buying on " + Day(on)
        : null;

    // The same as a sentence of its own, for the list that says what to do about the order at the broker and for a sector left empty.
    public static string Sentence(string why) =>
        !Is(why) ? "It " + Because(why) + ", so nothing was bought."
        : ClosedUnder(why) ? "Closed below its stop while " + Opening + "."
        : why.StartsWith(Fell, StringComparison.OrdinalIgnoreCase) ? "It fell to its stop on " + why[Fell.Length..] + " while the news kept it from buying, so nothing was bought."
        : why.StartsWith(Sold, StringComparison.OrdinalIgnoreCase) ? "The news kept it from buying, and its strategy had sold the stock by " + why[Sold.Length..] + ", so nothing was bought."
        : "The news kept it from buying" + why[Opening.Length..] + ", so nothing was bought.";

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}
