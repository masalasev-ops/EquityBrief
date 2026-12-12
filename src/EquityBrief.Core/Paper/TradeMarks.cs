using EquityBrief.Core.Cards;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// Every account's trades marked from their own buy: a trade bought before a split carries its buy on the shares the bar store
// holds now, its buy times every split step from its buy session to the newest close, and any other trade carries none, so
// its buy is its mark. A dividend moves no mark: an open trade counts the prices it traded at, as a closed one does.
// see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
public static class TradeMarks
{
    // The split steps in a stock's closes as stored and as traded from its buy session on, oldest first, multiplied: one where
    // no split came after the first.
    public static double SplitsAfter(IReadOnlyList<(double Close, double RawClose)> fromBuy)
    {
        var traded = fromBuy.Select(one => one.RawClose / one.Close).ToArray();
        var basis = 1.0;

        for (var at = 1; at < traded.Length; at++)
        {
            basis *= AsTraded.SplitAt(traded, at);
        }

        return basis;
    }

    // A trade with its buy on the shares the store holds now where a split since its buy moved them, from its stock's closes as
    // stored and as traded on each session; none where none did.
    public static PaperTrade Marked(PaperTrade trade, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, Func<string, DateOnly, decimal?> traded)
    {
        var series = sessions
            .Where(session => session >= trade.Bought)
            .Select(session => (Close: close(trade.Ticker, session), Traded: traded(trade.Ticker, session)))
            .Where(one => one.Close is > 0m && one.Traded is > 0m)
            .Select(one => (Statistic.FromPrice(one.Close!.Value), Statistic.FromPrice(one.Traded!.Value)))
            .ToArray();
        var basis = SplitsAfter(series);

        return trade with { MarkedFrom = basis == 1.0 ? null : Statistic.ToPrice(Statistic.FromPrice(trade.Buy) * basis) };
    }

    // A sold trade's result per $1 risked as every page reads it, in its own plan's risk where it has a stop under its buy, and
    // a holding's as stored.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    public static double? Resulted(PaperTrade trade, double? stored) =>
        trade.Stop is null ? stored : PaperAccount.PerDollar(trade.Buy, trade.Stop, trade.Sale) ?? stored;

    // Each account's trades, its earlier revisions' and those carried by a swap, marked so, each sold one's result read so.
    public static IReadOnlyList<PaperAccountSource> Of(IReadOnlyList<PaperAccountSource> sources, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, Func<string, DateOnly, decimal?> traded) =>
    [
        .. sources.Select(account => account with
        {
            Trades = [.. account.Trades.Select(one => (Marked(one.Trade, sessions, close, traded), Resulted(one.Trade, one.Result)))],
            Earlier = account.Earlier is null ? null : [.. account.Earlier.Select(one => (Marked(one.Trade, sessions, close, traded), Resulted(one.Trade, one.Result), one.Version))],
            Same = [.. account.Same.Select(one => (Marked(one.Trade, sessions, close, traded), Resulted(one.Trade, one.Result)))],
        }),
    ];
}
