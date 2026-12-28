using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// What was read of the news of the orders a night's pages draw: on the trading morning after the night, the next each could buy on,
// and on the night's own, which says whether the first of the two mornings of an order in a range held it back. It is read as a page is
// drawn and never kept with the accounts, since a morning's read writes nothing an account is worked from.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed record NightNews(OrderNewsBook Next, OrderNewsBook Own)
{
    // An order whose last day has gone by buys nothing that morning whatever is read, and its news is not asked for.
    public OrderNewsSaid? Of(OrderStatus order) => order.LastDay < Next.Day ? null : Next.Of(order.Index, order.Who, order.Ticker, order.Listed);

    public WaitingOrderView On(WaitingOrderView order) =>
        order.Status is not { } status
            ? order
            : order with
            {
                News = Of(status with { LastDay = order.LastDay }),
                HeldFirst = order.Ranged && order.Listed < Own.Day && Own.Of(status.Index, status.Who, status.Ticker, status.Listed) is { Held: true },
            };

    public TradeGroupsView? On(TradeGroupsView? groups) =>
        groups is null
            ? null
            : groups with
            {
                StillWaitingOrders = [.. groups.StillWaitingOrders.Select(On)],
                ReshuffledOrders = [.. groups.ReshuffledOrders.Select(On)],
            };
}
