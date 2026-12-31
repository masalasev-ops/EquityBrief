namespace EquityBrief.Core.OrderNews;

// A day from which a stock's company was being bought out, or from which it no longer was, as the first read to find it so told it.
public sealed record DealDay(DateOnly From, bool Stands);

// Which stocks' companies are being bought out, day by day. A stock stands on a day as the newest read before that day's open left
// it, so a deal found stands until a read finds it ended, whatever days between were not read.
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
public static class StockDeals
{
    public static IReadOnlyDictionary<string, IReadOnlyList<DealDay>> None { get; } = new Dictionary<string, IReadOnlyList<DealDay>>();

    // The days are given in the order they were told, the later of two of one day last.
    public static bool StandsOn(IReadOnlyList<DealDay> days, DateOnly day) => days.LastOrDefault(one => one.From <= day) is { Stands: true };

    public static IReadOnlyList<DealDay> Of(IReadOnlyDictionary<string, IReadOnlyList<DealDay>>? deals, string ticker) =>
        deals is not null && deals.TryGetValue(ticker, out var days) ? days : [];
}
