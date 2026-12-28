using System.Globalization;

namespace EquityBrief.Web.Marks;

// An order from an earlier night still waiting for its price: its family, stock, the night that listed it, its price, none
// where its levels placed none, and the last session it waits; from the operator's order of 2026-11-14 its company and the
// night's stored close.
public sealed record WaitingOrderView(string Family, string Ticker, DateOnly Listed, decimal? Price, DateOnly LastDay, string? Company = null, decimal? LastClose = null)
{
    // The price its fill paid where it was bought on the night drawn.
    public decimal? Paid { get; init; }

    // From the operator's answers of 2026-11-16 the stop its plan places from its price and the sale it was registered with,
    // which its card draws as a pick's card does.
    public decimal? Stop { get; init; }

    public PlanSaleView? Sale { get; init; }

    // From the operator's correction of 2026-11-24 the card the night that placed it stored for the stock under its setup,
    // whose checks its card carries folded; none where that night stored none.
    public DecisionCardView? Placing { get; init; }

    // From the operator's order of 2026-11-28 the typical daily move its plan was placed with; how often its rule's past orders
    // this far away with as long left filled, in the card's words; and once it filled on the night, the line saying so in their
    // place, until it leaves the list.
    // see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day
    public double? Typical { get; init; }

    public string? Odds { get; init; }

    // Where the account bought it on the latest trading day, its state's words; none while it waits.
    public string? Bought { get; init; }

    // The account's state of the order, read from the one read of each order's state, which its card is marked with.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public EquityBrief.Core.Paper.OrderStatus? Status { get; init; }

    // Where the account bought it on the night drawn and has sold it since, the trade as its account's statement holds it, whose
    // charge says whether the card's money is after its trading costs.
    // see: A sold trade its account charged no trading cost says its money is before trading costs as its per cent does
    public EquityBrief.Core.Paper.StatementTrade? Stated { get; init; }

    // What was read of its news for the next morning it could buy on; none for an order whose news is not read.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public EquityBrief.Core.OrderNews.OrderNewsSaid? News { get; init; }

    public bool HeldBack => News is { Held: true };

    // Where the news holds it back on its last day nothing is left to buy it, and its card says so in place of its price.
    public string? HeldAtTheEnd => News is { Held: true, Day: var day } && day >= LastDay ? EquityBrief.Core.OrderNews.HeldWords.OnItsLastDay(day) : null;

    // An order in a range: a book's, its price the most it pays and its range none before its book's first ranged night, or a price
    // strategy's whose plan buys in one; a book's buy as the pages of the night that placed it draw it; and whether the news held it
    // back on the first of its two mornings.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public EquityBrief.Core.Loop.BuyRange? Range { get; init; }

    public bool Ranged => IsBook || Range is not null;

    public PlanlessBuyView? Book { get; init; }

    public bool HeldFirst { get; init; }

    public bool IsBook => EquityBrief.Core.Paper.HowItSells.IsBook(Family);

    decimal? Floor => Range?.Floor is { } under ? EquityBrief.Core.Prices.Statistic.ToPrice(under) : null;

    // Such an order in its plan's words with where its last close stands from the most it pays, and when it buys beside that price.
    public string BookCondition(DateOnly night) =>
        BookOrderWords.Buys(Price, Floor, LastDay, Listed >= night, HeldFirst, News) + (Price is { } top && LastClose is { } last ? " " + PlanOrderWords.ToFall(top, last) : string.Empty);

    public string BookWhen(DateOnly night) => BookOrderWords.When(Floor, LastDay, Listed >= night, HeldFirst, News);

    // The stop, the take-profit and the odds its plan is drawn with, a book's off its buy as the night that placed it drew it.
    public decimal? PlanStop => IsBook ? Book?.Stop : Stop;

    public decimal? PlanTakes => IsBook ? Book?.TakeProfit?.Price : Sale?.TakeProfit?.Price ?? Sale?.Target;

    public PlanOddsView? PlanOdds => IsBook ? Book?.Odds : Placing?.Odds;

    public string Words => PlanOrderWords.Waiting(Price, LastDay);

    // The row in the operator's words: what it buys at, how far it must fall from the last close to reach it, and when it was
    // placed by which setup and when it is cancelled. Its company stands beside it, drawn as filed, and never in its words.
    // see: A waiting order's distance is said in one measure everywhere, the fall from its last close to its buy price
    // see: A company's name and a filer's words are drawn as filed, and never in the reader's words
    public string Row(string setup)
    {
        var buys = Ranged && BookOrderWords.Buys(Price, Floor, LastDay, onItsNight: false, HeldFirst, News) is { } ranged
            ? char.ToLowerInvariant(ranged[0]) + ranged[1..]
            : Price is { } price
            ? FormattableString.Invariant($"buys if it falls to ${price.ToString("#,##0.00", CultureInfo.InvariantCulture)}.")
            : "buys if it falls to a set level, which its plan could not place tonight.";
        var close = LastClose is { } last
            ? Price is { } at
                ? " " + PlanOrderWords.ToFall(at, last)
                : FormattableString.Invariant($" Last close ${last.ToString("#,##0.00", CultureInfo.InvariantCulture)}.")
            : string.Empty;

        return FormattableString.Invariant($"{Ticker}: {buys}{close} Placed {Listed.ToString("d MMM", CultureInfo.InvariantCulture)} by {setup.ToLowerInvariant()}; cancelled if not filled by {LastDay.ToString("d MMM", CultureInfo.InvariantCulture)}.");
    }
}

// What an order in a range, a book's or a price strategy's, says of its buy on every page that draws it: the range it buys in on the
// night that placed it, what is left of it on its last day, and on a morning the news holds it back when it may still buy.
// see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class BookOrderWords
{
    public static string Buys(decimal? top, decimal? floor, DateOnly lastDay, bool onItsNight, bool heldFirst, EquityBrief.Core.OrderNews.OrderNewsSaid? news) =>
        news is { Held: true } && news.Day >= lastDay ? EquityBrief.Core.OrderNews.HeldWords.OnItsLastDay(news.Day)
        : top is not { } most ? EquityBrief.Core.Loop.BookRanges.AtAnyOpen
        : news is { Held: true } ? EquityBrief.Core.Loop.BookRanges.AfterHeldWords(most, floor, news.Day, lastDay)
        : onItsNight ? EquityBrief.Core.Loop.BookRanges.CardWords(most, floor)
        : EquityBrief.Core.Loop.BookRanges.LastDayWords(most, floor, lastDay, heldFirst);

    // When it buys, beside the most it pays: from the next open on, for as many days as its order has left.
    public static string When(decimal? floor, DateOnly lastDay, bool onItsNight, bool heldFirst, EquityBrief.Core.OrderNews.OrderNewsSaid? news)
    {
        var last = lastDay.ToString("d MMM", CultureInfo.InvariantCulture) + ", its last day";

        return news is { Held: true } && news.Day >= lastDay ? "not on " + last
            : news is { Held: true } ? "on " + last + ", if its news is clear" + NoneUnder(floor)
            : onItsNight ? FormattableString.Invariant($"at the next open, or within {EquityBrief.Core.Loop.BuyRanges.OrderSessions} days") + NoneUnder(floor)
            : heldFirst ? "at the next open, or that day, its last" + NoneUnder(floor)
            : "on " + last;
    }

    static string NoneUnder(decimal? floor) =>
        floor is { } under ? FormattableString.Invariant($"; none under ${under.ToString("#,##0.00", CultureInfo.InvariantCulture)}") : string.Empty;
}

// The first day of the rules the second restart set, from which a page says what its words mean as those rules have them.
public static class RuleFreeze
{
    public static DateOnly From => EquityBrief.Core.Candidates.RuleFreezeDates.From;
}

// A company's name as a sentence and a search result read it, as the operator ordered: the legal words at its end,
// its share class and the words naming a share left off, and a leading "The" with them. A legal word joined by an "and" is part of
// the name, "Eli Lilly and Company", and stays.
// see: The search puts the exact ticker first and shows at most eight
public static class CompanyWords
{
    static readonly HashSet<string> Legal = new(
        ["inc", "incorporated", "corp", "corporation", "co", "company", "ltd", "limited", "plc", "llc", "l.p", "lp", "n.v", "nv", "s.a", "sa", "ag", "se", "holdings", "holding", "hldg"],
        StringComparer.OrdinalIgnoreCase);

    static readonly (string First, string Second)[] Shares = [("common", "stock"), ("common", "shares"), ("ordinary", "shares"), ("capital", "stock")];

    const string RegisteredShare = "ord";

    public static string Short(string company)
    {
        var words = company.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var legal = false;

        while (words.Count > 1 && EndsIn(words) is var (count, word) && count > 0)
        {
            words.RemoveRange(words.Count - count, count);
            legal |= word;
        }

        if (legal && words.Count > 1 && Is(words[0], "the"))
        {
            words.RemoveAt(0);
        }

        return string.Join(' ', words).TrimEnd(',', '.');
    }

    // How many words at the end name the company's form or its share, none where the last is the company's own, and whether they
    // name its form.
    static (int Count, bool Legal) EndsIn(IReadOnlyList<string> words)
    {
        var (before, last) = (Bare(words[^2]), Bare(words[^1]));

        if (words.Count > 2)
        {
            if (Shares.Any(share => Is(before, share.First) && Is(last, share.Second)) || (Is(before, "class") && IsLetter(last)))
            {
                return (2, false);
            }

            if (Is(last, RegisteredShare) || (IsLetter(last) && Legal.Contains(before)))
            {
                return (1, false);
            }
        }

        return Legal.Contains(last) && before != "&" && !Is(before, "and") && !Is(before, "the") ? (1, true) : (0, false);
    }

    static string Bare(string word) => word.TrimEnd(',', '.');

    static bool Is(string word, string other) => string.Equals(word, other, StringComparison.OrdinalIgnoreCase);

    static bool IsLetter(string word) => word.Length == 1 && char.IsAsciiLetter(word[0]);
}

public sealed partial class MarkRenderer
{
    // The orders from earlier nights still waiting for their price as a group of their own, under the operator's heading of
    // 2026-11-14, each numbered with its stock and company, its price, the night's close and how far above it, the setup and
    // night that placed it and its last day; nothing where none waits.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    public static string StillWaitingOrders(IReadOnlyList<WaitingOrderView> orders, string index)
    {
        if (orders.Count == 0)
        {
            return string.Empty;
        }

        var body = new System.Text.StringBuilder();

        body.Append(FormattableString.Invariant($"<div class=\"waiting-orders\" data-group=\"still-waiting\" data-still-waiting=\"{orders.Count}\" data-index=\"{Escaped(index)}\"><p class=\"list-count\">{Escaped(PlanOrderWords.Heading(orders.Count))}</p><ol>"));

        foreach (var order in orders)
        {
            var setup = EquityBrief.Core.Families.SetupFamilies.Named(order.Family)?.Label ?? order.Family;
            var row = order.Row(setup);
            var named = order.Company is { Length: > 0 } company ? ", " + CompanyName.Drawn(CompanyWords.Short(company)) : string.Empty;
            var rest = row[order.Ticker.Length..];

            body.Append(FormattableString.Invariant($"<li data-ticker=\"{Escaped(order.Ticker)}\" data-family=\"{Escaped(order.Family)}\" data-listed=\"{DayOf(order.Listed)}\" data-price=\"{(order.Price is { } price ? price.ToString("0.00", CultureInfo.InvariantCulture) : "none")}\" data-close=\"{(order.LastClose is { } close ? close.ToString("0.00", CultureInfo.InvariantCulture) : "none")}\" data-last-day=\"{DayOf(order.LastDay)}\"><a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(order.Ticker)}\">{Escaped(order.Ticker)}</a>{named}{Escaped(rest)}{(RevisionTags.For(order.Family, order.Listed, order: true) is { Length: > 0 } tag ? FormattableString.Invariant($" <span class=\"wo-revision\">{tag} {Escaped(RevisionTags.BuysInto(order.Family, order.Listed))}</span>") : string.Empty)}</li>"));
        }

        body.Append("</ol></div>");

        return body.ToString();
    }
}
