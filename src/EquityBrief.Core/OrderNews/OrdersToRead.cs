using EquityBrief.Core.Paper;

namespace EquityBrief.Core.OrderNews;

// One order that could buy on a day, whose stock's news is read that morning: its index, who placed it, the strategy's family,
// none for the AI stock picker's and its trained partner's, its stock, the night that placed it, the day read for, its last day
// and its buy price, none where it buys at the next open.
public sealed record OrderToRead(string Index, string Who, string? Family, string Ticker, DateOnly Listed, DateOnly Day, DateOnly LastDay, decimal? Price, bool Ranged = false)
{
    // Whether what the read finds keeps it from buying: every order of the seven strategies, and none of the picker's, whose
    // rules and dates stand and whose rows show the same line.
    // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
    public bool Stops => Family is not null;
}

// Every order that could buy on a day, read off each order's own state, so a kind of order added later is read without being
// named: placed before the day, still waiting, and its last day not gone by. The orders for the next open and the books' in their
// range stand first, since they buy at the open; then the orders at a price, the nearest its price first; then the picker's.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class OrdersToRead
{
    public static IReadOnlyList<OrderToRead> Of(IReadOnlyList<IndexOrders> indices, DateOnly nightBefore, DateOnly day) =>
    [
        .. indices
            .SelectMany(index => OrderStatuses.Of(index, nightBefore, recorded: true)
                .Where(state => state.Kind == OrderStatus.Waiting && state.Listed < day && state.LastDay >= day && Reads(index, state))
                .Select(state => (
                    Order: new OrderToRead(state.Index, state.Who, state.Family, state.Ticker, state.Listed, day, state.LastDay!.Value, state.Price, state.Ranged),
                    Away: Away(state.Price, index.Closes.TryGetValue(state.Ticker, out var close) ? close : null))))
            .OrderBy(one => one.Order.Stops ? one.Order.Price is null || one.Order.Ranged ? 0 : 1 : 2)
            .ThenBy(one => one.Away)
            .ThenBy(one => one.Order.Index, StringComparer.Ordinal)
            .ThenBy(one => one.Order.Who, StringComparer.Ordinal)
            .ThenBy(one => one.Order.Ticker, StringComparer.Ordinal)
            .ThenBy(one => one.Order.Listed)
            .Select(one => one.Order),
    ];

    // Whose orders are read: every strategy's, the picker's running account's and its trained partner's. The picker's paper
    // versions and its page's own accounts place no order anybody follows.
    static bool Reads(IndexOrders index, OrderStatus state) =>
        state.Family is not null
        || state.Who == OrderChanges.Picker + " on the " + index.Name
        || state.Who.StartsWith(OrderChanges.PartnerWho, StringComparison.Ordinal);

    // How far the last close stands over an order's price as a share of the close, which sorts the orders nearest theirs first.
    static decimal Away(decimal? price, decimal? close) => price is { } at && close is > 0 ? Math.Max(0, (close.Value - at) / close.Value) : 0;
}
