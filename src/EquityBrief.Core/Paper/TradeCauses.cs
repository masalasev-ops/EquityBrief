using EquityBrief.Core.Cards;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// A session's open and close of a stock or a fund on today's count of shares, and its close as it traded where the store keeps one,
// by which its open is read as it traded too.
public readonly record struct SessionPrices(decimal Open, decimal Close, decimal? Raw = null)
{
    public decimal AsTraded(decimal price) => Raw is { } raw && Close > 0m ? price * raw / Close : price;

    public decimal OpenTraded => AsTraded(Open);

    public decimal CloseTraded => Raw ?? Close;
}

// Results that came out while a trade was held, the first session its price could answer them on, and how far it moved on it in its
// stock's typical daily moves, none where a price is missing.
public sealed record ResultsHeld(DateOnly On, DateOnly Session, double? Moved);

// What a trade's facts are read from beside the trade: the price its order waited at on the shares it was bought in, none for one bought
// at the next open; what was read of its news, none where nothing was; its stock's typical daily move on the night before the buy in
// dollars, and its industry; the sessions stored, and its stock's, its index's fund's and its sector's fund's prices on them, the
// stock's as they traded told on the shares it was bought in; and the days its company reported on.
public sealed record CauseSources(
    IReadOnlyList<DateOnly> Sessions,
    Func<DateOnly, SessionPrices?> Stock,
    Func<DateOnly, SessionPrices?> Fund,
    Func<DateOnly, SessionPrices?> SectorFund)
{
    public decimal? OrderAt { get; init; }

    public OrderMorning? News { get; init; }

    public double? TypicalDay { get; init; }

    public string? Industry { get; init; }

    // Its company's sector where a fund of its own holds it, whose prices the sector's fund's are.
    public string? Sector { get; init; }

    public IReadOnlyList<(DateOnly On, string Timing)> Reports { get; init; } = [];
}

// A paper trade with everything known against it before its buy, in the order a trade is told by, and the one cause it stands under.
public sealed record CausedTrade(RunningTrade Bought, IReadOnlyList<string> Known, string Cause)
{
    public string Index => Bought.Index;

    public string Family => Bought.Family;

    public StatementTrade Stated => Bought.Stated;

    public OrderMorning? News { get; init; }

    public string? Industry { get; init; }

    public string? Sector { get; init; }

    // The price its order waited at, none for one bought at the next open; what its stock opened at on the day it was bought and
    // closed at the night before, both as they traded; and the stop and the take-profit it was bought with.
    public decimal? OrderAt { get; init; }

    public decimal? OpenedAt { get; init; }

    public decimal? ClosedAt { get; init; }

    public decimal? StopAt { get; init; }

    public decimal? TargetAt { get; init; }

    // How far its stock opened under the price its order waited at, or under the close before it where it bought at the next open;
    // how much further than its index's fund it fell at that open; what it stood to gain for each $1 it stood to lose; and how far its
    // stop sat under the price it paid. All but the third are in its stock's typical daily moves.
    public double? Under { get; init; }

    public double? FellMore { get; init; }

    public double? Reward { get; init; }

    public double? StopMoves { get; init; }

    // What its index's fund and its sector's moved by from the close before the buy to the close of the day it sold, the close before a
    // sale at the open, or the last close while it is open.
    public double? FundMoved { get; init; }

    public double? SectorMoved { get; init; }

    public IReadOnlyList<ResultsHeld> Reported { get; init; } = [];

    // How far its own price moved: its sale over its buy, or while it is open what it stands at over what it cost.
    public double? Moved { get; init; }

    public PaperTrade Trade => Stated.Trade;

    public decimal Result => Stated.Result;

    public bool Open => Stated.Open;

    // Whether it lost money, or stands to while it is open.
    public bool Down => Result < 0m;

    // What the same money would have made in its index's fund over the same days, none where a close of the fund's is missing.
    public decimal? InTheFund => FundMoved is { } moved ? Statistic.ToPrice(moved * Statistic.FromPrice(Stated.Cost)) : null;

    // Every word said of it, which a count or a sum of trades is taken by.
    public IReadOnlyList<string> Words { get; init; } = [];
}

// Why a paper trade lost money: the first that fits of what was known before its buy and could have stopped it, and where nothing was,
// the first that fits of what happened after it, which no check could have seen. A trade that stands up is told by the first list alone.
// see: Each paper trade stands under one cause, the first that fits of what was known before its buy and then of what came after it
public static class TradeCauses
{
    public const string Results = "results";

    public const string News = "news";

    public const string Through = "through";

    public const string Fell = "fell";

    public const string Reward = "reward";

    public const string Stop = "stop";

    public const string Reported = "reported";

    public const string Market = "market";

    public const string Sector = "sector";

    public const string Own = "own";

    // Of a trade that stands up with nothing known against it before its buy, which has no fall to explain.
    public const string Nothing = "nothing";

    // Both lists in the order a trade is told by.
    public static IReadOnlyList<string> BeforeTheBuy { get; } = [Results, News, Through, Fell, Reward, Stop];

    public static IReadOnlyList<string> AfterTheBuy { get; } = [Reported, Market, Sector, Own];

    // How many typical daily moves under its order's price a stock opened through it, and how many further than its index's fund it fell
    // far more: the smallest of each the judgements are tried at.
    public const double ThroughMoves = 0.5;

    public const double FellMoves = 1;

    // What a trade should at least stand to gain for each $1 it stands to lose.
    public const double LeastReward = 1;

    // How many typical daily moves a stock falls on its results to have fallen on them.
    public const double OnResultsMoves = 1;

    // How much of a trade's own fall in per cent a fund's has to be for the trade to have fallen with it.
    public const double FundShare = 0.5;

    public static CausedTrade Of(RunningTrade one, CauseSources from)
    {
        var stated = one.Stated;
        var trade = stated.Trade.AsSold();
        var bought = Place(from.Sessions, trade.Bought);
        DateOnly? eve = bought > 0 ? from.Sessions[bought - 1] : null;
        double? Moves(decimal? dollars) => dollars is { } by && from.TypicalDay is > 0 and var day ? Statistic.FromPrice(by) / day : null;

        var opened = from.Stock(trade.Bought)?.OpenTraded;
        var closed = eve is { } night ? from.Stock(night)?.CloseTraded : null;
        var under = Moves((from.OrderAt ?? closed) - opened);
        var fell = opened - closed;
        var withTheFund = eve is { } before && from.Fund(trade.Bought) is { } day && from.Fund(before) is { Close: > 0m } last ? closed * ((day.Open / last.Close) - 1m) : null;
        var more = fell < 0m ? Moves(withTheFund - fell) : null;
        var (stop, target) = (trade.FirstStop ?? trade.Stop, one.FirstTarget ?? trade.Target);
        double? reward = stop is { } floor && target is { } aim && trade.Buy > floor ? Statistic.FromRatio((aim - trade.Buy) / (trade.Buy - floor)) : null;
        var close = Moves(trade.Buy - stop);

        bool Knew(string cause) => cause switch
        {
            Results => from.News is { ResultsStop: true },
            News => from.News is { } read && (read.Bad.Count > 0 || read.Waiting.Count > 0),
            Through => under >= ThroughMoves,
            Fell => more >= FellMoves,
            Reward => reward < LeastReward,
            Stop => close < OrderGates.LeastStopMoves,
            _ => false,
        };

        string[] known = [.. BeforeTheBuy.Where(Knew)];
        var to = HeldThrough(trade, one.Family, stated.Open, from);
        var (fund, sector) = (Moved(from.Fund, eve, to), Moved(from.SectorFund, eve, to));
        var reported = ReportedWhileHeld(trade, stated.Open, from, Moves);
        var moved = !stated.Open && trade.Sale is { } sale && trade.Buy > 0m ? Statistic.FromRatio((sale / trade.Buy) - 1m) : stated.Fraction;

        return new CausedTrade(one, known, known.FirstOrDefault() ?? (stated.Result < 0m ? After(moved, fund, sector, reported) : Nothing))
        {
            Moved = moved,
            News = from.News,
            Industry = from.Industry,
            Sector = from.Sector,
            OrderAt = from.OrderAt,
            OpenedAt = opened,
            ClosedAt = closed,
            StopAt = stop,
            TargetAt = target,
            Under = under,
            FellMore = more,
            Reward = reward,
            StopMoves = close,
            FundMoved = fund,
            SectorMoved = sector,
            Reported = reported,
        };
    }

    // It fell on its results, or with its index's fund or its sector's falling at least half as far, and otherwise on its own.
    static string After(double? moved, double? fund, double? sector, IReadOnlyList<ResultsHeld> reported) =>
        reported.Any(one => one.Moved <= -OnResultsMoves) ? Reported
        : moved < 0 && fund <= FundShare * moved ? Market
        : moved < 0 && sector <= FundShare * moved ? Sector
        : Own;

    // The session a fund is read through beside a trade, as the trade's own replay reads it: a trade that sold a part first by the
    // price its rest sold at.
    static DateOnly? HeldThrough(PaperTrade trade, string family, bool open, CauseSources from)
    {
        if (open || trade.Ended is not { } sold || PartSales.RestOf(trade) is not { } sale)
        {
            return from.Sessions.Count > 0 ? from.Sessions[^1] : null;
        }

        var at = Place(from.Sessions, sold);

        return at < 0 ? null
            : at > 0 && from.Stock(sold) is { } prices && TradeReplays.SoldAtTheOpen(trade.Bought, sold, HowItSells.AtThatClose(family, trade.ListedOn), sale, prices.OpenTraded) ? from.Sessions[at - 1]
            : sold;
    }

    static double? Moved(Func<DateOnly, SessionPrices?> prices, DateOnly? from, DateOnly? to) =>
        from is { } first && to is { } last && prices(first) is { Close: > 0m } start && prices(last) is { } end ? Statistic.FromRatio((end.Close / start.Close) - 1m) : null;

    // The results out while the trade was held, each on the first session its price could answer them on. One out before the open it was
    // bought at, or after the close of the day it sold, came while it was not held.
    static IReadOnlyList<ResultsHeld> ReportedWhileHeld(PaperTrade trade, bool open, CauseSources from, Func<decimal?, double?> moves)
    {
        const string after = "after";
        var sold = open ? null : trade.Ended;
        var reported = new List<ResultsHeld>();

        foreach (var (on, timing) in from.Reports.Distinct().Where(report => report.On >= trade.Bought).OrderBy(report => report.On))
        {
            var at = 0;

            while (at < from.Sessions.Count && (timing == after ? from.Sessions[at] <= on : from.Sessions[at] < on))
            {
                at++;
            }

            if (at == from.Sessions.Count || (on == trade.Bought && timing == "before") || (sold is { } last && from.Sessions[at] > last))
            {
                continue;
            }

            var session = from.Sessions[at];
            var start = session == trade.Bought ? trade.Buy : at > 0 ? from.Stock(from.Sessions[at - 1])?.CloseTraded : null;

            reported.Add(new ResultsHeld(on, session, moves((session == sold ? PartSales.RestOf(trade) : from.Stock(session)?.CloseTraded) - start)));
        }

        return reported;
    }

    static int Place(IReadOnlyList<DateOnly> sessions, DateOnly day)
    {
        for (var at = 0; at < sessions.Count; at++)
        {
            if (sessions[at] == day)
            {
                return at;
            }
        }

        return -1;
    }
}
