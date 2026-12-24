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

    public string Words => PlanOrderWords.Waiting(Price, LastDay);

    // The row in the operator's words: what it buys at, how far it must fall from the last close to reach it, and when it was
    // placed by which setup and when it is cancelled. Its company stands beside it, drawn as filed, and never in its words.
    // see: A waiting order's distance is said in one measure everywhere, the fall from its last close to its buy price
    // see: A company's name and a filer's words are drawn as filed, and never in the reader's words
    public string Row(string setup)
    {
        var buys = Price is { } price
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

// On the operator's ruling of 2026-11-14 the rules the second restart sets are frozen until the monthly run of 6 Feb 2027: beside
// a live version's first session from that restart on, and before the freeze ends, the page says so.
public static class RuleFreeze
{
    public static DateOnly From => EquityBrief.Core.Candidates.RuleFreezeDates.From;

    public static DateOnly Until => EquityBrief.Core.Candidates.RuleFreezeDates.Until;

    public static string Beside(DateOnly since) =>
        EquityBrief.Core.Candidates.RuleFreezeDates.Holds(since) ? "; rules frozen until " + Until.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : string.Empty;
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
