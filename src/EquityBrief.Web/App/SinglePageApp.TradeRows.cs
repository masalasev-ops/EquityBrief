using EquityBrief.Core.Paper;

namespace EquityBrief.Web.App;

// Where a trade's or an order's own row stands, and the address opening its page at that row on its own index: a trade a rule or a
// book holds on Accounts, one it has sold on Closed trades, its order still waiting among its rule's orders to buy, and everything of the AI stock picker's among
// its trades. The address names the trade by its one key, which every row carries; the page draws the list's page holding it, and
// the shell brings the row into view.
// see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
public sealed partial class SinglePageApp
{
    public const string TradeKey = "trade";

    // The revision an address names beside its trade, since two revisions of one rule can each buy a stock picked on one night.
    public const string RevisionKey = "revision";

    public const string RowOnAccounts = "Its row in Accounts";

    public const string RowOnClosed = "Its row in Closed trades";

    public const string RowWaiting = "Its row among its strategy's orders waiting to buy";

    public const string RowOfThePickers = "Its row in the AI stock picker's trades";

    public const string RowOnShared = "The shared account's page";

    // One of the shared account's opens that account's page on its index, whose lists carry no key of a trade.
    public static (string Words, string Href) TradeRow(OrderStatus state)
    {
        var universe = (Universes.ByCode(state.Index) ?? Universes.Large).Word;

        if (SharedPaper.Holds(state.Who))
        {
            return (RowOnShared, SharedRoute + "?" + Universes.Query + "=" + universe);
        }

        var (words, route) = state.Family is not { } family ? (RowOfThePickers, PickerTradesRoute + "?" + Universes.Query + "=" + universe)
            : state.Kind == OrderStatus.Sold ? (RowOnClosed, Marks.MarkRenderer.ClosedAt(universe))
            : state.BoughtOn is not null ? (RowOnAccounts, new Marks.PaperLink(universe).Href)
            : (RowWaiting, new Marks.PaperLink(universe, Rule: family) { Tab = Marks.MarkRenderer.WaitingTab }.Href);

        return (words, route + "&" + TradeKey + "=" + Uri.EscapeDataString(StateKey(state.Who, state.Ticker, state.Listed)));
    }

    // The page of the night that picked a trade: its index's Plans that night, or for one of the AI stock picker's its own night
    // among the nights of the account that holds it.
    // see: A link to a night opens that night, and one of the picker's opens on the account whose list holds it
    public static string PickedNight(OrderStatus state) =>
        state.Family is null
            ? PickersNight((Universes.ByCode(state.Index) ?? Universes.Large).Word, state.Who, state.Ticker, state.Listed)
            : PlansOfNight(state.Index, state.Listed);

    // A trade of an account on the AI stock picker's page at its own row among that account's trades, and the night that account
    // picked it.
    // see: A trade's link opens the page of the account that holds it, at that trade
    static string PickersTrade(string universe, string who, string ticker, DateOnly listed) =>
        PickerTradesRoute + "?" + Universes.Query + "=" + universe + "&" + TradeKey + "=" + Uri.EscapeDataString(StateKey(who, ticker, listed));

    static string PickersNight(string universe, string who, string ticker, DateOnly listed) =>
        PickerNightsRoute + "?" + Universes.Query + "=" + universe + "&" + JudgeTradesLink.NightKey + "=" + listed.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
            + "&" + TradeKey + "=" + Uri.EscapeDataString(StateKey(who, ticker, listed));

    // An index's Plans as a night left them.
    public static string PlansOfNight(string index, DateOnly night) =>
        NightRoute + night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "?" + Universes.Query + "=" + (Universes.ByCode(index) ?? Universes.Large).Word;

    // Whether a row is the trade an address names.
    public static bool IsTrade(OrderStatus? state, string? asked) =>
        asked is { Length: > 0 } key && state is not null && string.Equals(StateKey(state.Who, state.Ticker, state.Listed), key, StringComparison.Ordinal);

    // The one of an index's states an address names: the trade of the revision it names, and the first at its key where it names none
    // or one its states no longer carry, as an address kept from before it named any does.
    public static OrderStatus? TradeAt(IEnumerable<OrderStatus> states, string? asked, string? revision)
    {
        var at = states.Where(state => IsTrade(state, asked)).ToArray();

        return at.FirstOrDefault(state => revision is { Length: > 0 } && string.Equals(state.Revision, revision, StringComparison.Ordinal)) ?? at.FirstOrDefault();
    }

    // The page of a list of so many rows a page that holds the trade an address names; none where the list holds no such row.
    public static int? PageHolding<T>(IReadOnlyList<T> rows, Func<T, OrderStatus?> stateOf, string? asked, int aPage)
    {
        for (var at = 0; asked is { Length: > 0 } && at < rows.Count; at++)
        {
            if (IsTrade(stateOf(rows[at]), asked))
            {
                return (at / aPage) + 1;
            }
        }

        return null;
    }

    // A closed trade's reason on Closed trades and among the picker's trades: why it sold in its record's own words, and how long it
    // was held beneath; a record keeping no reason in the words handed in.
    public static string WhyCell(OrderStatus? state, string otherwise)
    {
        var why = TradeWords.Why(state) ?? otherwise;
        var held = state is { Kind: OrderStatus.Sold, On: { } sold } ? TradeWords.Held(state, sold) : null;

        // Drawn as the record words it, so no page's own wording makes one trade's reason read two ways.
        return $"<td data-why-sold{Marks.ReaderText.AsWordedMark}>{Escaped(why.Length > 0 ? char.ToUpperInvariant(why[0]) + why[1..] : why)}{(held is null ? string.Empty : $"<span class=\"row-note\" data-held>held {Escaped(held)}</span>")}{ReplayLink(state)}</td>";
    }
}
