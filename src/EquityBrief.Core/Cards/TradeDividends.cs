using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Cards;

// One dividend a trade was paid while it was held: its ex-dividend date and what each share the trade bought was paid.
public readonly record struct TradeDividend(DateOnly On, decimal AShare);

// The dividends a trade was paid, as the fund beside its account is counted with its own. A trade is owed one where it held the
// stock as the ex-dividend date opened, so one bought on that date is paid none and one sold at that date's open is paid it, on the
// shares it still held then. Every account, statement, sale and page counts a trade's dividends here. A trade off the stored prices
// of past years carries none, since those prices count every dividend already.
// see: Paper trades count their dividends as the funds do
// see: Stocks and funds are both counted with their dividends
public static class TradeDividends
{
    // The first night that counts them in what it stores. A buy after it is sized from its account's dividends and paid for out of
    // them, and the shares of a trade bought by it stand as they were.
    public static DateOnly FirstNight { get; } = new(2026, 12, 31);

    public static bool PayFor(DateOnly bought) => bought > FirstNight;

    // Those of a stock's dividends a trade was owed, each at what one share it bought was paid. A trade owed none carries the one
    // empty list, so two such trades that are otherwise alike stay equal.
    public static IReadOnlyList<TradeDividend> Owed(DateOnly bought, DateOnly? ended, IEnumerable<(DateOnly On, decimal AShare)> paid)
    {
        TradeDividend[] owed = [.. paid.Where(one => one.On > bought && (ended is not { } last || one.On <= last)).OrderBy(one => one.On).Select(one => new TradeDividend(one.On, one.AShare))];

        return owed.Length == 0 ? [] : owed;
    }

    // A stock's dividends on the shares its newest bar is drawn on, each a share as paid on its date by every split after that date;
    // the splits after each session stand beside the sessions, oldest first.
    public static IReadOnlyList<(DateOnly On, decimal AShare)> OnTheNewestShares(IReadOnlyList<(DateOnly On, decimal AShare)>? paid, IReadOnlyList<DateOnly> sessions, IReadOnlyList<double> splits)
    {
        if (paid is null or { Count: 0 })
        {
            return [];
        }

        double After(DateOnly on)
        {
            var at = sessions.Count - 1;

            while (at > 0 && sessions[at] > on)
            {
                at--;
            }

            return at < 0 || at >= splits.Count ? 1 : splits[at];
        }

        return [.. paid.Select(one => (one.On, After(one.On) is var basis && basis == 1 ? one.AShare : Statistic.ToPrice(Statistic.FromPrice(one.AShare) * basis)))];
    }

    // What a trade's dividends paid into its account by a day, each on the shares it held as that dividend's date opened.
    public static decimal Paid(PaperTrade trade, long shares, DateOnly by) =>
        trade.Dividends.Count == 0 ? 0m : trade.Dividends.Where(one => one.On <= by).Sum(one => PartSales.Left(trade, shares, one.On.AddDays(-1)) * one.AShare);

    // The same over the whole of a trade.
    public static decimal Paid(PaperTrade trade, long shares) => Paid(trade, shares, DateOnly.MaxValue);
}
