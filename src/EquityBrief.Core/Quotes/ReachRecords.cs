using EquityBrief.Core.Paper;

namespace EquityBrief.Core.Quotes;

// One line of a night's order changes for one stock under one who on one index: its list and its words.
public sealed record NightLine(string List, string Words);

// What the account recorded for one row of Reached today: its words, the price it bought or sold at where it traded,
// whether a trade was sold, and where the account reads the row otherwise than the checks, the words saying so.
public sealed record ReachRecord(string Words, decimal? Price, bool Sold, string? Otherwise)
{
    // The account's state of the order or trade, as the one read answers it, which the page marks its cell with.
    public string Status { get; init; } = OrderStatus.NotRecorded;

    // The cell's mark: bought, sold, not bought, waiting, a trade still open, or not recorded yet.
    public string Recorded => Status switch
    {
        OrderStatus.Bought when Price is null => "open",
        _ => Status,
    };
}

// What the account recorded for each order and trade the day's checks read, read from the one read of every order's state
// and never worked out here: a buy as "Bought at $x", a sale as "Sold at $x", an order the account did not buy by the
// account's own reason, one still waiting as still waiting, by the news where that morning's read held it back, a trade under
// its stop that closed above it as still open, and one the night has not finished writing as not recorded yet; where the
// account and the checks differ, the row says so. The checks' rows are never rewritten to agree with it.
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class ReachRecords
{
    public const string Heading = "Recorded";

    public const string StillWaiting = "Not bought: still waiting";

    // One its morning's news held back that has days left to buy on.
    public const string HeldBack = NotBought + OrderNews.HeldWords.Opening + ", still waiting";

    public const string StillOpen = "Still open";

    public const string AboveItsStop = "Still open: closed above its stop";

    // see: One function states how an account sells and every page states an exit by it
    public static string UnderItsStop(bool atThatClose) => "Still open: closed under its stop, " + HowItSells.Then(atThatClose);

    public const string NotRecorded = OrderStatuses.NotRecordedLabel;

    const string NotBought = "Not bought: ";

    public static ReachRecord Of(string kind, string state, bool outside, decimal price, decimal? seen, TimeOnly slot, OrderStatus? status, decimal? close = null, bool held = false) =>
        Worded(kind, state, outside, price, seen, slot, status, close, held) with { Status = status?.Kind ?? OrderStatus.NotRecorded };

    static ReachRecord Worded(string kind, string state, bool outside, decimal price, decimal? seen, TimeOnly slot, OrderStatus? status, decimal? close, bool held)
    {
        if (status is null or { Kind: OrderStatus.NotRecorded })
        {
            return new ReachRecord(NotRecorded, null, false, null);
        }

        if (kind == ReachChecks.Buy)
        {
            if (status.Kind is OrderStatus.Bought or OrderStatus.Sold && status.Paid is { } bought)
            {
                var otherwise = state == ReachChecks.Reached ? null
                    : outside ? "The checks read it opening under its floor, and the account bought it."
                    : "No check read its buy price reached, and the account bought it.";

                return new ReachRecord("Bought at $" + OrderChanges.Price(bought) + Money(status), bought, false, otherwise);
            }

            // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
            var words = status is { Kind: OrderStatus.NotBought, ReachedOn: null } ? NotBoughtWords(status.Reason) : status.Unbought ? status.Words : (held ? HeldBack : StillWaiting) + Held(status);

            // An order the news held back that morning agrees with the checks: its price came, and its account was kept from buying.
            return new ReachRecord(
                words,
                null,
                false,
                !held && state == ReachChecks.Reached && seen is { } low
                    ? $"The {ReachChecks.Words(slot)} check read its day's low at ${OrderChanges.Price(low)}, at or under its buy price of ${OrderChanges.Price(price)}, and the account did not buy it."
                    : null);
        }

        var atThatClose = status.AtThatClose;

        if (status.Kind == OrderStatus.Sold && status.SoldAt is { } sold)
        {
            var onTarget = status.Reason == "its take-profit";
            var onStop = status.Reason == "its stop";
            var otherwise = state is ReachChecks.Reached or ReachChecks.Below ? null
                : onTarget ? "No check read its take-profit reached, and the account sold it there."
                : onStop ? "No check read it under its stop, and the account sold it " + (atThatClose ? "at that day's close under it." : HowItSells.Once(false) + " under it.")
                : null;

            // A trade the account sold under its stop reads so, and never as still below it.
            // see: A trade the night sold is drawn as sold on every page and never as below its stop
            return new ReachRecord((onStop ? "Closed under its stop, sold at $" : "Sold at $") + OrderChanges.Price(sold) + SaleMoney(status), sold, true, otherwise);
        }

        // A trade still open after a day under its stop says how the day closed: under it, it sells at the next open or at that close,
        // as its account sells.
        // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
        if (kind == ReachChecks.Stop && state == ReachChecks.Below)
        {
            return new ReachRecord((close < price ? UnderItsStop(atThatClose) : AboveItsStop) + Held(status), null, false, null);
        }

        // A take-profit reached during the day sells only after a close at or above it, so a trade still open after it is no
        // difference from the checks.
        // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
        return new ReachRecord(StillOpen + Held(status), null, false, null);
    }

    // The account's shares and money after a buy's or a sale's price: ": 66 shares, $7,348, risking $996" or ": 60 shares,
    // -$446.40"; empty where the account states none.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    static string Money(OrderStatus status) => status.Kind == OrderStatus.Bought && status.Money is { } money ? ": " + money : string.Empty;

    static string SaleMoney(OrderStatus status) => status.Money is { } money ? ": " + money : string.Empty;

    // An order still waiting and a trade still open state theirs as well: ": 66 shares, $7,348, risking $996".
    static string Held(OrderStatus status) => status.Kind is OrderStatus.Waiting or OrderStatus.Bought && status.Money is { } money ? ": " + money : string.Empty;

    // A reason in the column's words, after "Not bought: ".
    static string NotBoughtWords(string? reason) => NotBought + (reason ?? "no reason recorded");
}
