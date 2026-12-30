using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// The dividends each sold trade of a night's stored states was paid while its account held it, in dollars. A night before the first
// that counts them stored each sale's money without them, and they are put into it here as it is read, so a page draws the sale as
// the account's own statement does; a later night's money holds them already. A trade that sold a part of itself first stands as it
// was stored, since its state does not name the day the part sold. No stored row is written.
// see: Paper trades count their dividends as the funds do
// see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
public static class SaleDividends
{
    // Each state with what its trade's dividends came to, its money as it was stored.
    public static async Task<IReadOnlyList<OrderStatus>> PaidAsync(IPaperReads reads, IReadOnlyList<OrderStatus> states)
    {
        PaperTrade[] sold = [.. states.Select(TradeOf).OfType<PaperTrade>()];

        if (sold.Length == 0)
        {
            return states;
        }

        var from = sold.Min(trade => trade.Bought);
        var paid = await reads.DividendsAsync([.. sold.Select(trade => trade.Ticker).Distinct(StringComparer.Ordinal)], from);

        IReadOnlyList<(DateOnly On, decimal AShare)> Of(string ticker) => paid.GetValueOrDefault(ticker) ?? [];

        string[] tickers = [.. sold.Where(trade => TradeDividends.Owed(trade.Bought, trade.Ended, Of(trade.Ticker)).Count > 0).Select(trade => trade.Ticker).Distinct(StringComparer.Ordinal)];

        if (tickers.Length == 0)
        {
            return states;
        }

        var closes = await reads.ClosesAsync(tickers, from);
        var traded = await reads.TradedClosesAsync(tickers, from);
        var sessions = await reads.SessionsFromAsync(from);

        PaperTrade Marked(PaperTrade trade) => TradeMarks.Marked(
            trade,
            sessions,
            (ticker, session) => closes.TryGetValue((ticker, session), out var close) ? close : null,
            (ticker, session) => traded.TryGetValue((ticker, session), out var close) ? close : null,
            Of);

        return [.. states.Select(state => TradeOf(state) is { } trade ? state with { Dividends = TradeDividends.Paid(Marked(trade), state.Shares!.Value) } : state)];
    }

    // A state with the dividends its trade was paid in its money, where the night that stored it counted none.
    public static OrderStatus Counted(OrderStatus state, DateOnly storedOn) =>
        storedOn < TradeDividends.FirstNight && state is { Dividends: > 0m, Money: { } money } ? state with { Money = TradedSales.MoneyMoved(money, state.Dividends) } : state;

    static PaperTrade? TradeOf(OrderStatus state) =>
        state is { Kind: OrderStatus.Sold, Shares: > 0, On: not null } && !(state.Reason is { } why && OrderChanges.SaysAPartSoldFirst(why)) ? TradedSales.TradeOf(state) : null;
}
