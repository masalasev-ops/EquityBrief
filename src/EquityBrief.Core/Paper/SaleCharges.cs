using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// The dollars each sold trade of a night's stored states was charged over its right round trip. A night before the first that reads
// a stored round trip over its own rule's risk stored each sale's money less what it was charged then, and the difference is put
// back into it here as it is read, so a page draws the sale as the account's own statement does; a later night's money holds it
// already. No stored row is written.
// see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
// see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
public static class SaleCharges
{
    // Each state with what its trade was charged too much, or less than nothing where it was charged too little, its money as it was
    // stored. A holding's round trip is stored as a part of its price and the S&P 500's page lists read none, so neither moves.
    public static async Task<IReadOnlyList<OrderStatus>> ReadAsync(IPaperReads reads, IReadOnlyList<OrderStatus> states)
    {
        var over = new Dictionary<OrderStatus, decimal>(ReferenceEqualityComparer.Instance);

        foreach (var index in states.Where(IsCharged).GroupBy(state => state.Index, StringComparer.Ordinal))
        {
            var night = index.Max(state => state.On!.Value);
            var rows = await reads.PaperRowsAsync(index.Key, night);
            var planned = await reads.PlannedTradesAsync(index.Key, night);

            foreach (var state in index)
            {
                if (rows.FirstOrDefault(row => IsOf(row, state)) is { } row)
                {
                    over[state] = state.Shares!.Value * TradeCharges.OverAShare(row.CostRisk, row.Entry, row.Stop, Placed(row, planned));
                }
            }
        }

        return over.Count == 0 ? states : [.. states.Select(state => over.TryGetValue(state, out var dollars) ? state with { Overcharged = dollars } : state)];
    }

    // A state with what its trade was charged over in its money, where the night that stored it charged it so.
    public static OrderStatus Counted(OrderStatus state, DateOnly storedOn) =>
        storedOn < TradeCharges.FirstNight && state is { Replaced: false, Overcharged: not 0m, Money: { } money } ? state with { Money = TradedSales.MoneyMoved(money, state.Overcharged) } : state;

    static bool IsCharged(OrderStatus state) =>
        state is { Kind: OrderStatus.Sold, Shares: > 0, Family: { } family, On: { } on } && on < TradeCharges.FirstNight && !PaperBooks.IsAPageList(state.Index, family);

    static bool IsOf(PaperRow row, OrderStatus state) =>
        !row.Book && row.Family == state.Family && row.Ticker == state.Ticker && row.Bought == state.Listed && PaperBooks.IsTheAccounts(state.Index, row);

    // The stop its account sold by: the one its plan placed from its fill, or its row's own where no plan filled it.
    static decimal? Placed(PaperRow row, IReadOnlyList<PlannedTradeRow> planned) =>
        planned.FirstOrDefault(plan => plan.Fill is not null && plan.Ticker == row.Ticker && plan.Listed == row.Bought && PaperBooks.IsKeptUnder(row, plan.Owner)) is { } filled
            ? PlannedTrades.StopOf(PlannedTrades.AsSold(filled))
            : row.Stop;
}
