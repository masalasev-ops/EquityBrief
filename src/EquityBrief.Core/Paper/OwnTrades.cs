using System.Globalization;
using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// What one of the operator's own trades, or several together, cost and came to, each to the cent: what it is worth at a close while it is
// held, or what it sold for.
public readonly record struct OwnMoney(decimal Cost, decimal Worth)
{
    public decimal Made => Worth - Cost;
}

// What the operator's own trades made or lost on a day, those sold that day apart from those still held, with how many each counts, how
// many hold no number of shares and how many had a close that could not be read, the last two in neither figure.
public sealed record OwnDay(decimal Sold, decimal Held, int SoldCounted, int HeldCounted, int NoShares, int Unread)
{
    public int Counted => SoldCounted + HeldCounted;
}

// The operator's own trades in money, worked from the shares they recorded. One with no shares recorded holds no money and stands in no
// total, and neither trading costs nor dividends are counted in any.
// see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
public static class OwnTrades
{
    // How a number of shares is written, a part of a share to as many places as it was recorded with.
    public const string SharesForm = "#,0.##########";

    public static string SharesSaid(decimal shares) => shares.ToString(SharesForm, CultureInfo.InvariantCulture) + (shares == 1m ? " share" : " shares");

    public static OwnMoney? Money(decimal? shares, decimal bought, decimal? at) =>
        shares is { } held && at is { } price ? new OwnMoney(ToTheCent(held * bought), ToTheCent(held * price)) : null;

    // The trades' own figures added, so a total is the sum of the rows it stands under and never a rounding of its own.
    public static OwnMoney Total(IEnumerable<OwnMoney> trades) =>
        trades.Aggregate(default(OwnMoney), (sum, one) => new OwnMoney(sum.Cost + one.Cost, sum.Worth + one.Worth));

    // What each trade held on the day came to at the night's close less what it came to at the close before, nothing for one bought since,
    // each to the cent; none where no trade was held or sold on the day.
    public static OwnDay? Day(IEnumerable<(PaperTrade Trade, decimal? Shares)> trades, Func<string, DateOnly, decimal?> close, DateOnly previous, DateOnly night)
    {
        (PaperTrade Trade, decimal? Shares)[] on = [.. trades.Where(one => one.Trade.Bought <= night && !SoldBy(one.Trade, previous))];

        if (on.Length == 0)
        {
            return null;
        }

        (bool Sold, decimal? Made)[] moved = [.. on.Where(one => one.Shares is not null).Select(one => (SoldBy(one.Trade, night), Moved(one.Trade, one.Shares!.Value, close, previous, night)))];

        decimal[] Made(bool sold) => [.. moved.Where(one => one.Sold == sold).Select(one => one.Made).OfType<decimal>()];

        var (ended, held) = (Made(sold: true), Made(sold: false));

        return new OwnDay(ended.Sum(), held.Sum(), ended.Length, held.Length, on.Length - moved.Length, moved.Length - ended.Length - held.Length);
    }

    static decimal? Moved(PaperTrade trade, decimal shares, Func<string, DateOnly, decimal?> close, DateOnly previous, DateOnly night) =>
        CameTo(trade, close, night) is { } now && CameTo(trade, close, previous) is { } before ? ToTheCent(shares * (now - before)) : null;

    static bool SoldBy(PaperTrade trade, DateOnly session) => trade.Ended is { } ended && ended <= session && trade.Sale is not null;

    // What one share of a trade had made or lost at a session's close, at the price it was bought at whatever split came since; none where
    // the close is not read.
    static decimal? CameTo(PaperTrade trade, Func<string, DateOnly, decimal?> close, DateOnly session) =>
        trade.Bought > session ? 0m
        : SoldBy(trade, session) ? trade.Sale!.Value - trade.Buy
        : close(trade.Ticker, session) is { } at && trade.MarkedAt > 0m ? (trade.Buy * (at / trade.MarkedAt)) - trade.Buy
        : null;

    static decimal ToTheCent(decimal money) => Math.Round(money, 2, MidpointRounding.AwayFromZero);
}
