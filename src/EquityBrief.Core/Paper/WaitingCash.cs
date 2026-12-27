using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// One strategy's orders still to buy on a night beside the money its account has free: how many wait, how many of them the night placed,
// and what their shares cost at the prices they wait for, an order in a range at the most it pays. An order the free cash cannot pay for
// when its price comes buys nothing, so the two figures say whether all of them can. What they cost is not known where one of them buys
// at whatever price its stock opens at.
// see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
public sealed record WaitingCash(string Strategy, DateOnly Night, decimal Cash, int Orders, int Placed, decimal? Cost)
{
    // Every running strategy's on an index with an order waiting, in the pages' order.
    public static IReadOnlyList<WaitingCash> Of(PaperWorked worked, AccountSettings settings, OrderStatusBook book) =>
    [
        .. worked.Views.Where(view => view.Head).OrderBy(view => SetupFamilies.OrderOf(view.Family))
            .Select(head => Of(
                head.Family,
                book.Day,
                PaperStatement.OfAccount(head.Walk, settings.Size, worked.Close).Cash,
                [.. book.States.Where(state => state.StillToBuy && state.Family == head.Family)]))
            .Where(one => one.Orders > 0),
    ];

    public static WaitingCash Of(string strategy, DateOnly night, decimal cash, IReadOnlyList<OrderStatus> waiting) =>
        new(strategy, night, cash, waiting.Count, waiting.Count(order => order.Listed == night), waiting.All(order => order.AtItsPrice is not null) ? waiting.Sum(order => order.AtItsPrice) : null);
}
