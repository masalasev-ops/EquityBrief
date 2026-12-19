using EquityBrief.Core.Paper;

namespace EquityBrief.Web.App;

// Every element a page draws an order or a trade in carries the state the page drew it as, by the group it stands in or the
// words it says, and the key of the order the one read answered for it, so the picks proof holds what each page drew against
// the read itself.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public sealed partial class SinglePageApp
{
    public static string StateKey(string who, string ticker, DateOnly listed) => OrderStatuses.Key(who, ticker, listed);

    // The two marks an element carries: the state it is drawn as and the order's key; none where the page was given no state
    // for it, so it names no order the read answered.
    public static string StateMarks(string drawn, OrderStatus? status) =>
        status is null
            ? string.Empty
            : $" data-state=\"{Escaped(drawn)}\" data-key=\"{Escaped(StateKey(status.Who, status.Ticker, status.Listed))}\"";

    // The marks an element stating a trade's exits carries: the key of the trade the account holds and the stop and the
    // take-profit the page drew, which the sweep holds to the exits the account's walk sells it by.
    // see: The sweep holds every stop and take-profit a page states of a trade to the exits its account's walk sells it by
    public static string ExitMarks(string key, decimal? stop, decimal? takeProfit) =>
        $" data-exits-of=\"{Escaped(key)}\" data-exit-stop=\"{ExitFigure(stop)}\" data-exit-take-profit=\"{ExitFigure(takeProfit)}\"";

    public static string ExitFigure(decimal? price) => price is { } figure ? figure.ToString("0.00##", System.Globalization.CultureInfo.InvariantCulture) : "none";

    // A waiting order's shares, what they cost and what they lose at its stop as its account would buy them, a ranged buy worked at
    // its top price; none where its account sizes none.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    public static string? WaitingMoney(OrderStatus? status) =>
        status is { Kind: OrderStatus.Waiting, Shares: > 0, Money: { Length: > 0 } money }
            ? (status.Ranged ? "At its top price: " : "If it buys: ") + MoneySaid(money, status.Kind) + "."
            : null;

    // A picker card as it is drawn: not recorded yet, still waiting with no trade, not bought, sold, or bought and open.
    public static string DrawnState(JudgeCardView pick) =>
        pick.Status is { Kind: OrderStatus.NotRecorded } ? OrderStatus.NotRecorded
        : pick.Held switch
        {
            null => OrderStatus.Waiting,
            { Skipped: not null } => OrderStatus.NotBought,
            { Ended: not null } => OrderStatus.Sold,
            _ => OrderStatus.Bought,
        };

    // A Reached today row's Recorded cell as it is drawn, a trade still open being one bought.
    public static string DrawnState(Core.Quotes.ReachRecord recorded) => recorded.Recorded == "open" ? OrderStatus.Bought : recorded.Recorded;

    // A waiting order's element: drawn as waiting, or as not recorded yet where its card says so.
    public static string WaitingMarks(OrderStatus? status) =>
        StateMarks(status is { Kind: OrderStatus.NotRecorded } ? OrderStatus.NotRecorded : OrderStatus.Waiting, status);
}
