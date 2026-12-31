using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.OrderNews;

// One order whose place at a broker a trading morning's news changes: its state as the night before left it, what the morning says
// of it, its line in a broker's words, and the company, read where a page draws it.
public sealed record MorningOrder(OrderStatus Order, OrderNewsSaid News, OrderRow Row)
{
    public string? Company { get; init; }
}

// What a trading morning's news changes at a broker, the one list the order changes, their copies and the morning's message take it
// from: each waiting order it keeps from buying that day, to be cancelled before the open, and each the trading day before kept from
// buying that nothing stops now, to be placed again. An order whose read is still to come is in neither, and one of the AI stock
// picker's or its partner's is in the first alone, on the morning a buyout ends it.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
public sealed record MorningOrders(OrderNewsBook News, IReadOnlyList<MorningOrder> Held, IReadOnlyList<MorningOrder> ClearAgain, int ToCome = 0)
{
    // Whether every order the news can stop has its answer for the morning.
    public bool Answered => News.Binds && ToCome == 0;

    // How many orders any of the news can stop, the strategies', could buy that morning, those in neither list among them.
    public int Orders { get; init; }

    // The states are every account's as the night before the morning left them, the range the one a book's order buys in. Each list
    // stands an index at a time and by its stocks within one, however the accounts were read.
    public static MorningOrders Of(IEnumerable<OrderStatus> states, OrderNewsBook morning, OrderNewsBook before, Func<OrderStatus, BuyRange?> rangeOf)
    {
        if (!morning.Binds)
        {
            return new MorningOrders(morning, [], []);
        }

        (OrderStatus Order, OrderNewsSaid News)[] read =
        [
            .. states
                .Where(state => OrdersToRead.CouldBuyOn(state, morning.Day) && (OrdersToRead.Stopped(state.Who) || OrdersToRead.ShownAlone(state.Who)))
                .OrderBy(state => Array.IndexOf<string>([.. AccountOrderWork.Indices], state.Index)).ThenBy(state => state.Ticker, StringComparer.Ordinal).ThenBy(state => state.Who, StringComparer.Ordinal)
                .Select(state => (Order: state, News: morning.Of(state.Index, state.Who, state.Ticker, state.Listed)!))
                .Where(one => OrdersToRead.Stopped(one.Order.Who) || one.News.Held),
        ];
        var strategies = read.Count(one => OrdersToRead.Stopped(one.Order.Who));

        MorningOrder[] Changed(Func<(OrderStatus Order, OrderNewsSaid News), bool> which) =>
            [.. read.Where(which).Select(one => new MorningOrder(one.Order, one.News, OrderChanges.WaitingRow(one.Order, rangeOf(one.Order), morning.Day)))];

        return new MorningOrders(
            morning,
            Changed(one => one.News.Held),
            Changed(one => one.News.State == OrderMorning.ClearState && one.Order.Listed < before.Day && before.Of(one.Order.Index, one.Order.Who, one.Order.Ticker, one.Order.Listed) is { Held: true }),
            read.Count(one => one.News.State == OrderNewsSaid.ToCome))
        {
            Orders = strategies,
        };
    }

    // The same over the store's rows, each order in the range it buys in.
    public static async Task<MorningOrders> OfAsync(IPaperReads reads, IReadOnlyList<OrderStatus> states, OrderNewsBook morning, OrderNewsBook before, DateOnly night) =>
        Of(states, morning, before, await AccountOrderWork.RangesAsync(reads, states, night));

    // The order the morning's news holds back for an account in a stock, none where it holds none.
    public MorningOrder? HeldFor(string index, string who, string ticker) =>
        Held.FirstOrDefault(one => one.Order.Index == index && one.Order.Who == who && one.Order.Ticker == ticker);
}
