using EquityBrief.Core.Cards;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// Every account's trades marked from their own buy: a trade bought before a split carries its buy on the shares the bar store
// holds now, its buy times every split step from its buy session to the newest close, and any other trade carries none, so
// its buy is its mark. A dividend moves no mark: an open trade counts the prices it traded at, as a closed one does, and the
// dividends paid while either was held are cash beside them.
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
    // stored and as traded on each session; none where none did. With it the dividends its stock paid while it was held, each as one
    // share it bought was paid, so a split between the buy and the dividend moves it.
    // see: Paper trades count their dividends as the funds do
    public static PaperTrade Marked(PaperTrade trade, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, Func<string, DateOnly, decimal?> traded, Dividends dividends)
    {
        var series = sessions
            .Where(session => session >= trade.Bought)
            .Select(session => (Session: session, Close: close(trade.Ticker, session), Traded: traded(trade.Ticker, session)))
            .Where(one => one.Close is > 0m && one.Traded is > 0m)
            .Select(one => (one.Session, Closes: (Statistic.FromPrice(one.Close!.Value), Statistic.FromPrice(one.Traded!.Value))))
            .ToArray();
        var basis = SplitsAfter([.. series.Select(one => one.Closes)]);

        decimal AShare((DateOnly On, decimal AShare) paid) =>
            SplitsAfter([.. series.Where(one => one.Session <= paid.On).Select(one => one.Closes)]) is var before && before == 1.0 ? paid.AShare : Statistic.ToPrice(Statistic.FromPrice(paid.AShare) / before);

        return trade with
        {
            MarkedFrom = basis == 1.0 ? null : Statistic.ToPrice(Statistic.FromPrice(trade.Buy) * basis),
            Dividends = TradeDividends.Owed(trade.Bought, trade.Ended, dividends(trade.Ticker).Where(paid => paid.On > trade.Bought).Select(paid => (paid.On, AShare(paid)))),
        };
    }

    // A stock's dividends, each with its ex-dividend date and what a share was paid on that date, none for one that paid none.
    public delegate IReadOnlyList<(DateOnly On, decimal AShare)> Dividends(string ticker);

    // A sold trade's result per $1 risked as every page reads it, in its own plan's risk where it has a stop under its buy, and
    // a holding's as stored.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    public static double? Resulted(PaperTrade trade, double? stored) =>
        trade.Stop is null ? stored : PaperAccount.PerDollar(trade.Buy, trade.Stop, trade.Sale) ?? stored;

    // Each account's trades, its earlier revisions' and those carried by a swap, marked so, each sold one's result read so.
    public static IReadOnlyList<PaperAccountSource> Of(IReadOnlyList<PaperAccountSource> sources, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, Func<string, DateOnly, decimal?> traded, Dividends dividends) =>
    [
        .. sources.Select(account => account with
        {
            Trades = [.. account.Trades.Select(one => (Marked(one.Trade, sessions, close, traded, dividends), Resulted(one.Trade, one.Result)))],
            Earlier = account.Earlier is null ? null : [.. account.Earlier.Select(one => (Marked(one.Trade, sessions, close, traded, dividends), Resulted(one.Trade, one.Result), one.Version))],
            Same = [.. account.Same.Select(one => (Marked(one.Trade, sessions, close, traded, dividends), Resulted(one.Trade, one.Result)))],
        }),
    ];
}
