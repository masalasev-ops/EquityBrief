using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// One thing an account did between a night and the night before it: which of the five kinds it is, the order or trade as the
// later night stores it, and as the earlier night stored it, none where the earlier night held no such order.
public sealed record NightChange(string Kind, OrderStatus State, OrderStatus? Before)
{
    // What a sold trade made or lost in its account, in the words its account gives the sale; none where it gives no money.
    public string? Made => State is { Kind: OrderStatus.Sold, Money: { } money } && money.LastIndexOf(", ", StringComparison.Ordinal) is >= 0 and var at ? money[(at + 2)..] : null;

    // What a raised stop holds over the buy across the shares, under nothing where it still stands below it.
    public decimal? HeldOverBuy => State is { Stop: { } stop, Paid: { } paid, Shares: { } shares } ? (stop - paid) * shares : null;
}

// What changed between two nights, from the orders and trades each night stored and nothing else: what was bought, what was
// sold, the orders placed, the orders that ended with nothing bought, and the stops that rose. A trade bought and sold between
// the two nights is both. An order the later night holds and the earlier did not is a new order while it still waits.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
public static class NightChanges
{
    public const string Bought = "bought";

    public const string Sold = "sold";

    public const string Placed = "placed";

    public const string Ended = "ended";

    public const string Stops = "stops";

    // The kinds in the order they are drawn, each with the words its choice and its heading carry.
    public static IReadOnlyList<(string Kind, string Choice, string Heading)> Kinds { get; } =
    [
        (Bought, "Bought", "Bought"),
        (Sold, "Sold", "Sold"),
        (Placed, "New orders", "New orders"),
        (Ended, "Orders ended", "Orders ended without a buy"),
        (Stops, "Stops raised", "Stops raised"),
    ];

    public static IReadOnlyList<NightChange> Between(IReadOnlyList<OrderStatus> before, IReadOnlyList<OrderStatus> now, DateOnly previous)
    {
        var held = new Dictionary<string, OrderStatus>(StringComparer.Ordinal);

        foreach (var state in before)
        {
            held.TryAdd(KeyOf(state), state);
        }

        var changes = new List<NightChange>();

        foreach (var state in now.DistinctBy(KeyOf, StringComparer.Ordinal))
        {
            var was = held.GetValueOrDefault(KeyOf(state));

            if (state.Kind is OrderStatus.Bought or OrderStatus.Sold && state.BoughtOn > previous && was is not { Kind: OrderStatus.Bought or OrderStatus.Sold })
            {
                changes.Add(new NightChange(Bought, state, was));
            }

            if (state.Kind == OrderStatus.Sold && state.On > previous && was is not { Kind: OrderStatus.Sold })
            {
                changes.Add(new NightChange(Sold, state, was));
            }

            if (state.Kind == OrderStatus.Waiting && was is null)
            {
                changes.Add(new NightChange(Placed, state, was));
            }

            if (state.Unbought && was is not { Unbought: true })
            {
                changes.Add(new NightChange(Ended, state, was));
            }

            if (state is { Kind: OrderStatus.Bought, Stop: { } stop } && was is { Kind: OrderStatus.Bought, Stop: { } stood } && stop > stood)
            {
                changes.Add(new NightChange(Stops, state, was));
            }
        }

        return [.. Kinds.SelectMany(kind => changes.Where(change => change.Kind == kind.Kind))];
    }

    static string KeyOf(OrderStatus state) => OrderStatuses.Key(state.Who, state.Ticker, state.Listed);

    // What accounts made or lost between two sessions' closes, by the trades that sold between them and by those still open: each
    // trade what it came to at the later close less what it came to at the earlier, nothing for one not bought yet, marked as
    // its account's statement marks it, so the two together are what the accounts' worth moved by; a trade left out of its
    // account's results is left out here as there.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    public static (decimal Closed, decimal Open) Day(IEnumerable<PaperWalk> walks, Func<string, DateOnly, decimal?> close, DateOnly previous, DateOnly night)
    {
        var (closed, open) = (0m, 0m);

        foreach (var taken in walks.SelectMany(walk => walk.Trades).Where(one => one.Skipped is null && !one.LeftOut && one.Shares > 0 && one.Trade.Bought <= night))
        {
            var sold = SoldBy(taken.Trade, night);

            if (sold && SoldBy(taken.Trade, previous))
            {
                continue;
            }

            var moved = CameTo(taken, close, night) - CameTo(taken, close, previous);

            if (sold)
            {
                closed += moved;
            }
            else
            {
                open += moved;
            }
        }

        return (closed, open);
    }

    static bool SoldBy(PaperTrade trade, DateOnly session) => trade.Ended is { } ended && ended >= trade.Bought && ended <= session && trade.Sale is not null;

    // What a trade had made or lost at a session's close.
    static decimal CameTo(PaperTaken taken, Func<string, DateOnly, decimal?> close, DateOnly session)
    {
        var (trade, shares) = (taken.Trade, taken.Shares);

        if (trade.Bought > session)
        {
            return 0m;
        }

        if (SoldBy(trade, session) && PartSales.Made(trade, shares) is { } made)
        {
            return made;
        }

        var cost = (shares * trade.Buy) + (trade.RoundTrip is { } trip ? shares * trip / 2m : 0m);
        var left = PartSales.Left(trade, shares, session);
        var worth = close(trade.Ticker, session) is { } at && trade.MarkedAt > 0m ? left * trade.Buy * (at / trade.MarkedAt) : left * trade.Buy;

        return worth + PartSales.Paid(trade, shares, session) - cost;
    }
}
