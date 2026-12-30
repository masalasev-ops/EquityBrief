using System.Globalization;

namespace EquityBrief.Web.Marks;

// A trade or an order a revision holds on a stock, as the top of its own page names it: its setup, the revision that placed
// it, whether it waits, the night it was placed and the session it was bought, its price, stop and one take-profit, the
// trading days left to it, the night's close and where it stands.
public sealed record NameTradeView(string Family, string Revision, bool Waiting, DateOnly Placed, DateOnly? Bought, decimal? Price, decimal? Stop, decimal? TakeProfit, int? DaysLeft, decimal? LastClose, string Standing)
{
    // From the operator's correction of 2026-11-24 a waiting order's notes on how it takes profit, "2 times the risk: ..." or
    // "Take-profit added at the rules restart ...", which its card on Home no longer carries; none where its plan says none.
    public string? TakeProfitNote { get; init; }

    // The state the night's record holds for it, which its row draws its words from and is marked with for the sweep.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public EquityBrief.Core.Paper.OrderStatus? Status { get; init; }
}

// A revision's plan in five plain rows, read from its registration.
public sealed record PlanRowsView(string LooksFor, string Buys, string Loss, string Profit, string Limit)
{
    // How its account sizes a trade; none for a variant, which sizes as the rule it varies.
    public string? Sizes { get; init; }
}

// An order a rule placed on an earlier night and has not bought, as its Waiting to buy tab draws it: its stock and company,
// the night it was placed, the price it buys at, none for one buying at the next open, the night's close, the stop and the one
// take-profit its plan works from that price, whether that take-profit sells part of it, the last session it waits and the
// trading days left to it, the words of one with no price to wait for, and the revision that placed it.
public sealed record WaitingRowView(
    string Ticker,
    string? Company,
    DateOnly Placed,
    decimal? BuyPrice,
    decimal? LastClose,
    decimal? Stop,
    decimal? TakeProfit,
    bool TakeProfitIsPart,
    DateOnly? LastDay,
    int? DaysLeft,
    string? Words,
    string Revision)
{
    // Which part of its plan placed its take-profit, in words, none where it names no price.
    public string? TakeProfitFrom { get; init; }

    // Whether it buys at the next open in a range, its price the most it pays, and not once the stock falls to that price.
    public bool Ranged { get; init; }

    // Whether a monthly strategy placed it, whose stop and take-profit are placed on the trade as it is bought.
    public bool SetAsItBuys { get; init; }

    // What stands beneath an exit it states no price for.
    public string NotPlaced => SetAsItBuys ? EquityBrief.Core.Paper.HowItSells.SetOnceBought : "worked from the price it pays";

    // The account's state of the order from the one read of each order's state, which its row is marked with.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public EquityBrief.Core.Paper.OrderStatus? Status { get; init; }

    // How far the night's close stands above the buy price, as a fraction; none where either is not read.
    public double? AboveBuy => BuyPrice is { } buy && buy > 0m && LastClose is { } close ? EquityBrief.Core.Prices.Statistic.FromRatio((close / buy) - 1m) : null;
}

// An order that left a rule's waiting list in the last five trading days: its stock, the session it left on, whether it was
// bought, the words saying why, and the revision that placed it.
public sealed record LeftOrderView(string Ticker, DateOnly On, bool Bought, string Words, string Revision)
{
    public const int Sessions = 5;

    // The family whose rule placed it and the night it was placed, which Home and Tonight tag it by.
    public string? Family { get; init; }

    public DateOnly? Listed { get; init; }

    // From the operator's correction of 2026-11-25, Paper trading's "Last 5 trading days" tab: what happened, in one of four
    // words; the price it was bought, sold or ordered at, none where its order placed none; and its result in words.
    // see: Home counts the last five trading days' buys and sales and orders left unbought in one line, and Paper trading lists them in a tab
    public const string BoughtKind = "bought";

    public const string SoldKind = "sold";

    public const string CancelledKind = "cancelled";

    public const string NotPlacedKind = "not placed";

    public static IReadOnlyList<string> Kinds { get; } = [BoughtKind, SoldKind, CancelledKind, NotPlacedKind];

    public string Kind => Sold ? SoldKind : Bought ? BoughtKind : Unplaced ? NotPlacedKind : CancelledKind;

    // An order whose plan placed no price, which left unbought on its own night.
    public bool Unplaced { get; init; }

    // The account's state of the order from the one read of each order's state, which its row is marked with.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public EquityBrief.Core.Paper.OrderStatus? Status { get; init; }

    public decimal? Price { get; init; }

    public string Result { get; init; } = string.Empty;

    // The revision a buy or a sale of a revision since replaced was made
    // under, "Revision 6"; the words for before the rule's first registration where none of its revisions had begun; none for
    // the running revision's.
    // see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
    public string? Under { get; init; }

    public bool Unregistered => Before(Under);

    // What happened in words, a replaced revision's naming it: "Sold under revision 6", or "Bought before its first registration".
    public string KindWords =>
        Capitalised(Kind)
        + (Under is not { } under ? string.Empty
            : !Before(under) ? " under " + under.ToLowerInvariant()
            : (Sold ? ", bought " : " ") + under);

    static bool Before(string? under) => under == EquityBrief.Core.Paper.PaperBooks.BeforeRegistration;

    static string Capitalised(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];

    public static string BoughtWords(string ticker, DateOnly on, decimal fill, decimal? price) =>
        FormattableString.Invariant($"{ticker} bought {on.ToString("d MMM", CultureInfo.InvariantCulture)} at ${fill:N2}, ")
        + (price is { } level && fill < level
            ? FormattableString.Invariant($"opened under its buy price of ${level:N2}. Now under Open trades.")
            : price is { } at ? FormattableString.Invariant($"the price fell to its buy price of ${at:N2}. Now under Open trades.") : "at the open. Now under Open trades.");

    public static string CancelledWords(string ticker, DateOnly last) =>
        ticker + " cancelled: not bought by its last day, " + last.ToString("d MMM", CultureInfo.InvariantCulture) + ".";

    // From the operator's correction of 2026-11-24, item 5, a trade a rule bought at the open or within its range, and a trade it sold.
    public bool Sold { get; init; }

    public static string BoughtAtOpenWords(string ticker, DateOnly on, decimal buy, bool soldSince, string? under = null, bool ranged = false) =>
        FormattableString.Invariant($"{ticker} bought {on.ToString("d MMM", CultureInfo.InvariantCulture)} at ${buy:N2}, {(ranged ? "within its range" : "at the open")}{(Before(under) ? ", " + under : string.Empty)}.") + (soldSince ? string.Empty : " Now under Open trades.");

    public static string SoldWords(string ticker, DateOnly on, decimal sale, decimal buy, string? under = null) =>
        FormattableString.Invariant($"{ticker} sold {(under is null || Before(under) ? string.Empty : "under " + under.ToLowerInvariant() + " on ")}{on.ToString("d MMM", CultureInfo.InvariantCulture)} at ${sale:N2}")
        + (buy > 0m ? FormattableString.Invariant($", {(sale / buy - 1m) * 100m:+0.0;-0.0;0.0}% in price on its buy of ${buy:N2}") : string.Empty)
        + (Before(under) ? ", " + under : string.Empty) + ".";
}
