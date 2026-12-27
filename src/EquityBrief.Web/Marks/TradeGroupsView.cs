using System.Globalization;
using EquityBrief.Core.OrderNews;

namespace EquityBrief.Web.Marks;

// One group of trades as every page counts it: those bought, open, closed, closed for a gain, at their target, at their stop,
// and the mean return on the buy over all of them, an open one's at tonight's close.
public sealed record TradeCountView(int Bought, int Open, int Closed, int MadeMoney, int AtTarget, int AtStop, double? MeanReturn, int Selling = 0);

// A trade an account holds open whose exit fired by the night, which the next open sells: the rule's family, the account's name,
// its stock, the night that listed it and why it sells, in the words its account's own trade reads as.
// see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
public sealed record SellingTradeView(string Family, string Who, string Ticker, DateOnly Listed, string Why);

// A trade an earlier version of a family's live rule still holds of a stock: the family, the version that bought it, the day,
// and from the 22.25 correction of 2026-11-11 whether it was listed before the rule was first registered.
public sealed record EarlierHoldingView(string Family, string Version, DateOnly Bought, bool BeforeFirstRegistration = false)
{
    public string Words(string setup) =>
        FormattableString.Invariant($"An earlier version of {setup} still holds this stock, bought on {Bought.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}{(BeforeFirstRegistration ? ", before the rule was first registered" : " under " + Version)}. It counts among {TradeGroupsView.SystemWords} and not toward this version's verdict.");
}

// The named groups, once: the system's trades, every trade the live rules bought under any version since each family first
// went live; this version's trades, those of each rule as registered now, which alone count toward a verdict; the same
// trades before this version, those a replay under the version reproduced from before its first session, kept apart under
// each account; the earlier versions' trades; and the stocks to buy at the next session's open, which are in none of them until
// bought. The system's are the other three added. The words each group is named in are here, so that every page says the
// same.
// see: Every count of trades names its group and one function works the four groups
public sealed record TradeGroupsView(DateOnly? FirstLive, DateOnly? VersionSince, TradeCountView System, TradeCountView ThisVersion, TradeCountView EarlierVersions, int ToBuy, int ToBuyFromReshuffles = 0)
{
    // The new picks among those to buy, the rest being the monthly books' reshuffle.
    public int NewPicks => ToBuy - ToBuyFromReshuffles;

    public TradeCountView SameTrades { get; init; } = new(0, 0, 0, 0, 0, 0, null);

    // The orders placed on an earlier night still waiting to buy, a plan's for its price and a book's on the second of its two
    // mornings, in none of the groups above and not among tonight's to buy.
    public int StillWaiting { get; init; }

    // Those orders, each with its price and its last session, which Tonight names as a group of their own.
    public IReadOnlyList<WaitingOrderView> StillWaitingOrders { get; init; } = [];

    // The monthly books' orders placed at the night's reshuffle, which Home draws a card of each among its waiting orders and
    // Plans among the night's new plans.
    // see: On a night the monthly books reshuffle Home names their buys apart from the new picks and says they come from the reshuffle
    public IReadOnlyList<WaitingOrderView> ReshuffledOrders { get; init; } = [];

    // From the operator's correction of 2026-12-01 the orders of earlier nights the account bought on the latest trading day,
    // which every page draws in a group of their own above the waiting orders.
    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
    public IReadOnlyList<WaitingOrderView> BoughtTodayOrders { get; init; } = [];

    // The orders of earlier nights that reached their price on the latest trading day and that no account bought, which Plans
    // draws in a group of their own.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    public IReadOnlyList<WaitingOrderView> ReachedTodayOrders { get; init; } = [];

    // From the operator's answers of 2026-11-16 the stocks of tonight's new picks whose live rule's own order waits for a price,
    // by family, which every count of tonight's buys counts apart as bought only on a dip.
    public IReadOnlySet<(string Family, string Ticker)> PlacedTonight { get; init; } = new HashSet<(string Family, string Ticker)>();

    // The trades the system's count of those selling at the next open counts, each named with why, in their stocks' order.
    // see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
    public IReadOnlyList<SellingTradeView> SellingAtOpen { get; init; } = [];

    // A page's words for them, none where none waits.
    public string StillWaitingWords => StillWaiting <= 0 ? string.Empty : FormattableString.Invariant($"{StillWaiting} {(StillWaiting == 1 ? "order from an earlier night is" : "orders from earlier nights are")} {PlanOrderWords.StillWaiting}");

    // The running rules' orders that left the waiting list in the last five trading days, which Home and Tonight draw under
    // their waiting cards with why each left.
    public IReadOnlyList<LeftOrderView> LeftOrders { get; init; } = [];

    // Each family's revisions on the index, which every pick's tag names the one that placed it from.
    public IReadOnlyDictionary<string, IReadOnlyList<RevisionView>> Revisions { get; init; } = new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal);

    public const string SystemWords = "the system's trades";

    public const string VersionWords = "this version's trades";

    public const string SameGroupWords = "the same trades before this version";

    public const string EarlierWords = "earlier versions' trades";

    // From the operator's order of 2026-11-14 the night the groups are counted on, whose next session's open a sale or a buy
    // happens at, named from the trading calendar.
    public DateOnly? Night { get; init; }

    // How many of a count of open trades sell at the next open, in the words every page counting them adds, none where none do;
    // the open named by the trading calendar's next session after the night, tomorrow's only where that is the next day.
    public static string Selling(int selling, DateOnly? night = null) =>
        selling <= 0 ? string.Empty : FormattableString.Invariant($"{selling} of them {(selling == 1 ? "sells" : "sell")} at {MarkRenderer.OpenDay(night)} open");

    // From the operator's order of 2026-11-14 Tonight's line on the open trades in their words: how many are open on the index,
    // every setup's live or provisional rule under any version, how many of them the current rules bought, since the day they
    // started, and how many a rule bought before its first registration, on a night before that registration. Where the current
    // rules bought every one of them it gives the count once.
    public string OpenLine(string index)
    {
        var those = System.Open == 0 || Registered < System.Open ? FormattableString.Invariant($"{Registered} of them ") : System.Open == 1 ? string.Empty : "all ";
        var current = FormattableString.Invariant($"{those}{CurrentWords}{(VersionSince is { } since ? " since " + Day(since) : string.Empty)}");
        var before = $"bought {(Unregistered == 1 ? "before its rule's" : "before their rules'")} first registration";
        var said = Unregistered == 0 ? current
            : Registered == 0 ? FormattableString.Invariant($"{Unregistered} of them {before}")
            : FormattableString.Invariant($"{current} and {Unregistered} {before}");

        return FormattableString.Invariant($"{System.Open} {(System.Open == 1 ? "trade is" : "trades are")} open on the {index}, {said}.");
    }

    public const string CurrentWords = "bought under the current rules";

    // This version's open trades that a rule not registered by the night bought, and those a registered one did.
    public int Unregistered { get; init; }

    public int Registered => ThisVersion.Open - Unregistered;

    // A stock to buy, or a trade that sells, at the open of the trading calendar's next session after the night.
    public static string ToBuyWords(DateOnly? night) => "to buy at " + MarkRenderer.OpenDay(night) + " open";

    public static string SellsWords(DateOnly? night) => "sells at " + MarkRenderer.OpenDay(night) + " open";

    // A book's holdings in words: those its account bought, and those chosen and still to buy, which nothing holds yet, with how many of
    // these the news of the next morning holds back.
    // see: Every count of trades names its group and one function works the four groups
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public static string HoldingsWords(int chosen, int toBuy, DateOnly night, IEnumerable<OrderNewsSaid?>? news = null)
    {
        var bought = chosen - toBuy;
        var held = bought == 1 ? "1 holding" : FormattableString.Invariant($"{bought} holdings");

        return toBuy == 0
            ? held + "."
            : FormattableString.Invariant($"{(bought == 0 ? string.Empty : held + ", ")}{toBuy} {ToBuyWords(night)}{HeldWords.Among(news ?? [], toBuy)}.");
    }

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    // The first day any trade it counts could be bought: the earliest of the current rules' starts, and the day the rules first went
    // live where it counts what an earlier version bought.
    // see: The accounts together count from the first day any of them began, for the strategies and the fund alike
    DateOnly? CountedFrom => EarlierVersions.Bought + SameTrades.Bought > 0 ? FirstLive : VersionSince ?? FirstLive;

    // Paper trading's line above its fold of earlier versions, as the operator worded it, naming no account's start: each
    // account's day stands on its own tile.
    public string SystemLine =>
        FormattableString.Invariant($"The system has bought {System.Bought} {(System.Bought == 1 ? "trade" : "trades")}{(CountedFrom is { } first ? " since " + Day(first) : string.Empty)}: {System.Open} open, {(System.Selling > 0 ? Selling(System.Selling, Night) + ", " : string.Empty)}{System.AtTarget} reached their target, {System.AtStop} hit their stop, {(System.Closed - System.AtTarget - System.AtStop is > 0 and var other ? $"{other} sold by their rules' other exits, " : string.Empty)}{Overall} overall.");

    // Paper trading's words beneath that line naming the same trades before this version among the system's, none where the
    // group holds none.
    public string SameLine =>
        SameTrades.Bought <= 0
            ? string.Empty
            : FormattableString.Invariant($"{SameTrades.Bought} of them {(SameTrades.Bought == 1 ? "is" : "are")} {SameGroupWords}, kept apart under each account below and in none of its figures.");

    public string Overall => System.MeanReturn is { } mean ? (mean * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "%" : "no return yet";
}
