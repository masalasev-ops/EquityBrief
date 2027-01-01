namespace EquityBrief.Core.Winners;

// One session of a stock: its open, the lowest it traded and its close.
public readonly record struct WinnerBar(DateOnly Session, decimal Open, decimal Low, decimal Close);

// A stock of the index as the month began, with its sessions from a few before the month to the month's last, oldest first.
public sealed record WinnerStock(string Ticker, IReadOnlyList<WinnerBar> Bars);

// One order a strategy placed: the night that picked its stock, the first and last sessions it could buy on, and the price it waited
// for or the most it would pay, none where it stated none. What stopped it is what its account or the 8:30 check says: short of cash
// on the day it would have bought, or held back by that morning's read; none where its price never came.
public sealed record WinnerOrder(string Ticker, string Family, DateOnly PickedOn, DateOnly From, DateOnly To)
{
    public decimal? Price { get; init; }

    // Whether the price is the most it would pay at an open, and the open under which it buys nothing.
    public bool UpTo { get; init; }

    public decimal? Floor { get; init; }

    public DateOnly? ShortOn { get; init; }

    // What the account had left that day, none where it was enough and one share still cost more than the account puts in a stock.
    public decimal? CashLeft { get; init; }

    public DateOnly? HeldOn { get; init; }

    public string? HeldWhy { get; init; }
}

// A part of a trade sold: the session, its shares and the price a share.
public readonly record struct WinnerSale(DateOnly On, long Shares, decimal Price);

// One trade of a strategy's account, in whole shares: what it paid, every sale of it, the last one selling what was left, its round
// trip's cost a share, half of it charged as it buys and half as it sells, and each dividend it was paid.
public sealed record WinnerTrade(string Ticker, string Family, DateOnly PickedOn, DateOnly Bought, decimal Paid, long Shares)
{
    public IReadOnlyList<WinnerSale> Sales { get; init; } = [];

    public decimal Charge { get; init; }

    public IReadOnlyList<(DateOnly On, decimal Paid)> Dividends { get; init; } = [];

    public long LeftAfter(DateOnly day) => Shares - Sales.Where(sale => sale.On <= day).Sum(sale => sale.Shares);

    // The session its last share sold on, none while it is held.
    public DateOnly? Ended => Sales.Count > 0 && Sales.Sum(sale => sale.Shares) >= Shares ? Sales.Max(sale => sale.On) : null;

    // What it had made by a day's close in dollars, what is still held counted at that close.
    public decimal Made(DateOnly day, decimal close)
    {
        var sold = Sales.Where(sale => sale.On <= day).ToArray();
        var shares = sold.Sum(sale => sale.Shares);

        return sold.Sum(sale => sale.Shares * sale.Price)
            + ((Shares - shares) * close)
            + Dividends.Where(dividend => dividend.On <= day).Sum(dividend => dividend.Paid)
            - (Shares * Paid)
            - ((Shares + shares) * Charge / 2m);
    }
}

// One of a month's ten: where it stood, how far it rose, the one reason, and what the strategy that got furthest did.
public sealed record MonthWinner(string Index, DateOnly Month, int Place, string Ticker, DateOnly From, decimal FromClose, DateOnly To, decimal ToClose, double Rose, string Reason)
{
    public string? Family { get; init; }

    public DateOnly? PickedOn { get; init; }

    public decimal? Price { get; init; }

    public bool UpTo { get; init; }

    public decimal? Floor { get; init; }

    // How near its price came: the lowest it traded while the order waited, or the open under the least it would pay, and the day.
    public decimal? Nearest { get; init; }

    public DateOnly? NearestOn { get; init; }

    public bool OpenedUnder { get; init; }

    // The day the 8:30 check held it back or the cash fell short.
    public DateOnly? StoppedOn { get; init; }

    public string? HeldWhy { get; init; }

    public decimal? CashLeft { get; init; }

    public DateOnly? BoughtOn { get; init; }

    public decimal? Paid { get; init; }

    // The first part sold in the month while the rest was held, and the sale of what was left; each none where the month had none.
    public DateOnly? PartOn { get; init; }

    public decimal? PartAt { get; init; }

    public DateOnly? SoldOn { get; init; }

    public decimal? SoldAt { get; init; }

    // What every trade of that strategy in the stock had made by the month's end, and how many it had in the month.
    public decimal? Made { get; init; }

    public int Trades { get; init; }

    // The day the AI stock picker's running account bought it, where it held it in the month.
    public DateOnly? PickerBoughtOn { get; init; }
}

// A month's ten and the one reason for each, worked from prices, orders and trades alone.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public static class MonthWinners
{
    // How many sessions before the month a stock's last close may stand on to be where its rise is counted from, so a stock whose
    // prices stopped years before is not read as having risen in the month they began again.
    public const int SessionsBefore = 5;

    public static IReadOnlyList<MonthWinner> Of(
        string index,
        DateOnly month,
        IReadOnlyList<WinnerStock> stocks,
        IReadOnlyList<WinnerOrder> orders,
        IReadOnlyList<WinnerTrade> trades,
        IReadOnlyDictionary<string, DateOnly>? picker = null)
    {
        var last = month.AddMonths(1).AddDays(-1);

        return
        [
            .. Ten(month, stocks)
                .Select((one, at) => Answered(
                    new MonthWinner(index, month, at + 1, one.Ticker, one.Before.Session, one.Before.Close, one.End.Session, one.End.Close, Prices.Statistic.FromRatio((one.End.Close / one.Before.Close) - 1m), WinnerReasons.NotPicked)
                    {
                        PickerBoughtOn = picker is not null && picker.TryGetValue(one.Ticker, out var bought) ? bought : null,
                    },
                    last,
                    one.Bars,
                    [.. orders.Where(order => order.Ticker == one.Ticker && order.From <= last && order.To >= month)],
                    [.. trades.Where(trade => trade.Ticker == one.Ticker && trade.Bought <= last && (trade.Ended is not { } ended || ended >= month))])),
        ];
    }

    // The ten that rose most from their last close before the month to their last close of it, the greatest first, fewer where fewer
    // rose.
    public static IReadOnlyList<(string Ticker, IReadOnlyList<WinnerBar> Bars, WinnerBar Before, WinnerBar End)> Ten(DateOnly month, IReadOnlyList<WinnerStock> stocks)
    {
        var last = month.AddMonths(1).AddDays(-1);

        return
        [
            .. stocks
                .Select(stock => (stock.Ticker, stock.Bars, Before: Last(stock.Bars, bar => bar.Session < month), End: Last(stock.Bars, bar => bar.Session >= month && bar.Session <= last)))
                .Where(one => one is { Before: { Close: > 0m } before, End: { } end } && end.Close > before.Close)
                .Select(one => (one.Ticker, one.Bars, Before: one.Before!.Value, End: one.End!.Value))
                .OrderByDescending(one => one.End.Close / one.Before.Close)
                .ThenBy(one => one.Ticker, StringComparer.Ordinal)
                .Take(WinnerMonths.Ten),
        ];
    }

    static WinnerBar? Last(IReadOnlyList<WinnerBar> bars, Func<WinnerBar, bool> within)
    {
        for (var at = bars.Count - 1; at >= 0; at--)
        {
            if (within(bars[at]))
            {
                return bars[at];
            }
        }

        return null;
    }

    // The answer of the strategy that got furthest: the trades first and then the orders, and nothing where there is neither.
    static MonthWinner Answered(MonthWinner blank, DateOnly last, IReadOnlyList<WinnerBar> bars, IReadOnlyList<WinnerOrder> orders, IReadOnlyList<WinnerTrade> trades)
    {
        if (trades.Count > 0)
        {
            return trades
                .GroupBy(trade => trade.Family, StringComparer.Ordinal)
                .Select(own => (Captured: own.Sum(trade => Captured(trade, blank, last)), Row: Traded(blank, last, [.. own.OrderBy(trade => trade.Bought)])))
                .OrderBy(one => WinnerReasons.Reach(one.Row.Reason))
                .ThenByDescending(one => one.Captured)
                .ThenBy(one => one.Row.BoughtOn)
                .ThenBy(one => one.Row.Family, StringComparer.Ordinal)
                .First().Row;
        }

        return orders
            .Select(order => Unbought(blank, last, bars, order))
            .OrderBy(row => WinnerReasons.Reach(row.Reason))
            .ThenBy(Away)
            .ThenBy(row => row.StoppedOn ?? row.PickedOn)
            .ThenBy(row => row.Family, StringComparer.Ordinal)
            .FirstOrDefault() ?? blank;
    }

    // How far from its price the nearest it came was, as a share of that price; the furthest of all where no price is stated.
    static decimal Away(MonthWinner row) =>
        row is { Reason: WinnerReasons.NotReached, Price: { } price, Nearest: { } nearest } ? Math.Abs(nearest - (row.OpenedUnder ? row.Floor ?? price : price)) / price
        : row.Reason == WinnerReasons.NotReached ? decimal.MaxValue
        : 0m;

    // Where a trade's part of the month's rise starts: the close the month is counted from where it held the stock already, else what
    // it paid.
    static decimal Start(WinnerTrade trade, MonthWinner blank) => trade.Bought < blank.Month ? blank.FromClose : trade.Paid;

    // How much of the month's rise a trade made, in dollars a share it held in the month.
    static decimal Captured(WinnerTrade trade, MonthWinner blank, DateOnly last)
    {
        var held = trade.LeftAfter(blank.Month.AddDays(-1));
        var start = Start(trade, blank);
        var sold = trade.Sales.Where(sale => sale.On >= blank.Month && sale.On <= last).ToArray();

        return held <= 0 ? 0m : (sold.Sum(sale => sale.Shares * (sale.Price - start)) + (trade.LeftAfter(last) * (blank.ToClose - start))) / held;
    }

    // A strategy's trades in the stock. Together they made half of its rise, or the first of them was bought past half of it, or it
    // was bought in time and sold before that half was made. The trade told of is the one that made most where the stock was caught,
    // and the first otherwise, which is the one its reason is read from.
    static MonthWinner Traded(MonthWinner blank, DateOnly last, IReadOnlyList<WinnerTrade> own)
    {
        var half = (blank.ToClose - blank.FromClose) / 2m;
        var caught = own.Sum(trade => Captured(trade, blank, last)) >= half;
        var told = caught ? own.MaxBy(trade => Captured(trade, blank, last))! : own[0];
        var sales = told.Sales.Where(sale => sale.On >= blank.Month && sale.On <= last).OrderBy(sale => sale.On).ToArray();
        WinnerSale? final = told.Ended is { } ended && ended <= last ? sales[^1] : null;
        WinnerSale? part = sales.Length > (final is null ? 0 : 1) ? sales[0] : null;

        return blank with
        {
            Reason = caught ? WinnerReasons.Caught : Start(told, blank) - blank.FromClose > half ? WinnerReasons.TooLate : WinnerReasons.TooEarly,
            Family = told.Family,
            PickedOn = told.PickedOn,
            BoughtOn = told.Bought,
            Paid = told.Paid,
            PartOn = part?.On,
            PartAt = part?.Price,
            SoldOn = final?.On,
            SoldAt = final?.Price,
            Made = own.Sum(trade => trade.Made(last, blank.ToClose)),
            Trades = own.Count,
        };
    }

    // An order that bought nothing: what stopped it in the month, or how near its price came while it waited in the month.
    static MonthWinner Unbought(MonthWinner blank, DateOnly last, IReadOnlyList<WinnerBar> bars, WinnerOrder order)
    {
        var row = blank with { Family = order.Family, PickedOn = order.PickedOn, Price = order.Price, UpTo = order.UpTo, Floor = order.Floor };

        bool InMonth(DateOnly? day) => day is { } on && on >= blank.Month && on <= last;

        if (InMonth(order.ShortOn))
        {
            return row with { Reason = WinnerReasons.NoCash, StoppedOn = order.ShortOn, CashLeft = order.CashLeft };
        }

        if (InMonth(order.HeldOn))
        {
            return row with { Reason = WinnerReasons.HeldBack, StoppedOn = order.HeldOn, HeldWhy = order.HeldWhy };
        }

        row = row with { Reason = WinnerReasons.NotReached };

        WinnerBar[] waited = [.. bars.Where(bar => bar.Session >= order.From && bar.Session <= order.To && bar.Session >= blank.Month && bar.Session <= last)];

        if (order.Price is not { } price || waited.Length == 0)
        {
            return row;
        }

        // An order with a least it would pay is ended by its first open under it.
        if (order.Floor is { } floor && bars.FirstOrDefault(bar => bar.Session >= order.From) is { Open: > 0m } first && first.Session == waited[0].Session && first.Open < floor)
        {
            return row with { Nearest = first.Open, NearestOn = first.Session, OpenedUnder = true };
        }

        var lowest = waited.MinBy(bar => bar.Low);

        return lowest.Low > price ? row with { Nearest = lowest.Low, NearestOn = lowest.Session } : row;
    }
}
