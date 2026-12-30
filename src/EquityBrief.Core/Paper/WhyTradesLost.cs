using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// One paper trade a setting running now bought, as its account's statement holds it, with the price its order waited at, none for one
// bought at the next open whether in a range or at any price, and the price its plan first takes profit at, none where the trade's own
// is it.
public sealed record RunningTrade(string Index, string Family, StatementTrade Stated)
{
    public decimal? OrderAt { get; init; }

    public decimal? FirstTarget { get; init; }

    public PaperTrade Trade => Stated.Trade;

    // Who placed its order, as every order is named, and the key every page names the trade by.
    public string Who => SetupNames.WhoOf(Family, OwnStepCandidate.NameOf(Index));

    public string Key => OrderStatuses.Key(Who, Trade.Ticker, Trade.ListedOn);
}

// A group of paper trades: how many, what they made or lost together, and what the same money would have made in each trade's index's
// fund over the same days, none where a fund's close is missing for one of them.
public readonly record struct TradeTally(int Count, decimal Together, decimal? InTheFund)
{
    public decimal? AgainstTheFund => Together - InTheFund;

    public static TradeTally Of(IReadOnlyCollection<CausedTrade> trades) =>
        new(trades.Count, trades.Sum(one => one.Result), trades.Any(one => one.InTheFund is null) ? null : trades.Sum(one => one.InTheFund));
}

// What a trade is called beside its index, its strategy and its cause: whether it has sold, whether it is down, whether anything was
// known against it before its buy, and which of the three checks marks it.
public static class WorthWords
{
    public const string Sold = "sold";

    public const string Open = "open";

    public const string Down = "down";

    public const string Up = "up";

    public const string Known = "known";

    public const string Unknown = "unknown";

    // Bought at a month's reshuffle; in an account that held another stock of its industry on some day; and bought with less to gain
    // than to lose.
    public const string Reshuffle = "reshuffle";

    public const string Shared = "shared";

    public const string LessToGain = "less";
}

// What one strategy's monthly reshuffles on one index would stand at bought in parts a week apart, beside what they stand at: by how
// much its trades that are down would stand better, and by how much those that are up.
public sealed record ReshuffleInParts(string Family, string Index, IReadOnlyList<PartsChange> InParts);

public readonly record struct PartsChange(int Parts, decimal Losing, decimal Winning)
{
    public decimal Together => Losing + Winning;
}

// Every trade under its cause, with the monthly strategies' reshuffles worked in parts. Every count and sum of them is taken by the
// words the trades are called, so a figure and the rows it is of are never picked two ways.
public sealed record TradesCaused(IReadOnlyList<CausedTrade> Trades, IReadOnlyList<ReshuffleInParts> InParts)
{
    public static TradesCaused Of(IReadOnlyList<CausedTrade> trades, IReadOnlyList<DateOnly> sessions, Func<CausedTrade, DateOnly, SessionPrices?> stock) =>
        new([.. trades.Select(one => one with { Words = WhyTradesLost.WordsOf(one, trades) })], WhyTradesLost.InParts(trades, sessions, stock));

    // The trades every one of these words is said of, all of them where none is given.
    public IReadOnlyList<CausedTrade> Those(string words)
    {
        var asked = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return [.. Trades.Where(one => asked.All(one.Words.Contains))];
    }

    public TradeTally Tally(string words) => TradeTally.Of(Those(words));
}

// Every paper trade the settings running now bought, told the ways the report's first part draws them: under one cause each, by the size
// of company, by strategy, and by the three checks put forward as ideas to test.
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public static class WhyTradesLost
{
    // The parts a reshuffle is worked at beside buying it whole, and the sessions between two of them.
    // see: A monthly reshuffle bought in two or four parts a week apart is tested against buying it all on the day
    public static IReadOnlyList<int> Parts { get; } = [2, 4];

    public const int SessionsApart = 5;

    // The two strategies that buy at a month's reshuffle; Fundamentals buys when a filing confirms the improvement.
    public static IReadOnlyList<string> Monthly { get; } = [HeavyweightRule.Name, QualityRule.Name];

    // Every trade the accounts of the settings running now bought on an index, finished or open, off the accounts every page draws.
    public static IReadOnlyList<RunningTrade> Running(string index, PaperWorked worked, AccountSettings settings)
    {
        var orders = PlannedTrades.LiveBuying(worked.Read.Planned).ToDictionary(row => (row.Family, row.Ticker, row.Listed));

        return
        [
            .. worked.Views.Where(view => view is { Head: true, Walk: not null }).OrderBy(view => SetupFamilies.OrderOf(view.Family)).SelectMany(head =>
                PaperStatement.Of(head.Walk!, settings.Size, worked.Close).Trades.Select(stated =>
                {
                    var order = orders.GetValueOrDefault((head.Family, stated.Trade.Ticker, stated.Trade.ListedOn));

                    return new RunningTrade(index, head.Family, stated)
                    {
                        OrderAt = order is { Order.Range: not null } ? null : stated.Trade.OrderPrice ?? (order is null ? null : PlannedTrades.Price(order)),
                        FirstTarget = order is null ? null : PlannedTrades.TakeProfitOf(order),
                    };
                })),
        ];
    }

    // Every word said of a trade among the others its account bought.
    public static IReadOnlyList<string> WordsOf(CausedTrade one, IReadOnlyList<CausedTrade> trades) =>
    [
        one.Index,
        one.Family,
        one.Open ? WorthWords.Open : WorthWords.Sold,
        one.Down ? WorthWords.Down : WorthWords.Up,
        one.Cause,
        one.Known.Count > 0 ? WorthWords.Known : WorthWords.Unknown,
        .. Monthly.Contains(one.Family) ? [WorthWords.Reshuffle] : Array.Empty<string>(),
        .. trades.Any(other => IsBeside(one, other)) ? [WorthWords.Shared] : Array.Empty<string>(),
        .. one.Known.Contains(TradeCauses.Reward) ? [WorthWords.LessToGain] : Array.Empty<string>(),
    ];

    // Two trades of one account in two stocks of one industry, held at once on some day.
    public static bool IsBeside(CausedTrade one, CausedTrade other) =>
        one.Family == other.Family && one.Index == other.Index && one.Trade.Ticker != other.Trade.Ticker && one.Industry is not null && one.Industry == other.Industry
        && one.Trade.Bought < Until(other) && other.Trade.Bought < Until(one);

    static DateOnly Until(CausedTrade one) => one.Open ? DateOnly.MaxValue : one.Trade.Ended ?? DateOnly.MaxValue;

    // The monthly strategies' reshuffles, each strategy's on each index together, off each trade's stock's prices on the shares it was
    // bought in.
    public static IReadOnlyList<ReshuffleInParts> InParts(IReadOnlyList<CausedTrade> trades, IReadOnlyList<DateOnly> sessions, Func<CausedTrade, DateOnly, SessionPrices?> stock) =>
    [
        .. trades
            .Where(one => Monthly.Contains(one.Family))
            .GroupBy(one => (one.Family, one.Index))
            .Select(group => new ReshuffleInParts(group.Key.Family, group.Key.Index,
            [
                .. Parts.Select(parts =>
                {
                    decimal Change(bool losing) => group.Where(one => one.Down == losing).Sum(one => InParts(one, parts, sessions, stock) - one.Result);

                    return new PartsChange(parts, Change(true), Change(false));
                }),
            ])),
    ];

    // What a trade would stand at with its money put in equal parts a week apart, the first at the price it paid and the others at their
    // day's open: each sold where the trade was, and none bought once it had sold or before its day has come. Prices are read as they
    // traded, as its account reads them, and a part is paid the dividends after its own day on the shares its money bought.
    // see: Paper trades count their dividends as the funds do
    public static decimal InParts(CausedTrade one, int parts, IReadOnlyList<DateOnly> sessions, Func<CausedTrade, DateOnly, SessionPrices?> stock)
    {
        var (trade, stated) = (one.Trade, one.Stated);
        var put = stated.AtItsPrice / parts;
        var first = 0;

        while (first < sessions.Count && sessions[first] != trade.Bought)
        {
            first++;
        }

        if (put <= 0m || first == sessions.Count)
        {
            return one.Result;
        }

        // What it cost to trade as its account charged it, half of it while the trade is open.
        var toTrade = (trade.RoundTrip ?? 0m) / trade.Buy * (stated.Open ? 0.5m : 1m);
        var grown = 1m + ((one.Result - stated.Dividends) / stated.AtItsPrice) + toTrade;

        decimal Dividends(DateOnly after, decimal price) =>
            stated.Dividends == 0m ? 0m : (stated.Dividends - TradeDividends.Paid(trade, stated.Shares, after)) * put / price / stated.Shares;

        var stands = (put * (grown - 1m - toTrade)) + Dividends(trade.Bought, trade.Buy);

        for (var part = 1; part < parts; part++)
        {
            var on = first + (part * SessionsApart);

            if (on < sessions.Count && (stated.Open || sessions[on] < trade.Ended) && stock(one, sessions[on]) is { OpenTraded: > 0m and var opened })
            {
                stands += (put * ((grown * trade.Buy / opened) - 1m - toTrade)) + Dividends(sessions[on], opened);
            }
        }

        return stands;
    }
}
