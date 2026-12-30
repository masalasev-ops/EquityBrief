using EquityBrief.Core.Cards;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// One trade on an account's statement: the trade, the shares its walk bought, what they cost with half the round trip, what
// they came to, the sale less half the round trip where the walk sold it or the value of those it still holds at the walk's
// last close while it is open, whether it is open and whether its stock's close was read to mark it, and the revision that
// bought it where an earlier revision's account did.
// see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
public sealed record StatementTrade(PaperTrade Trade, long Shares, decimal Cost, decimal Worth, bool Open, bool Marked)
{
    public string? Version { get; init; }

    // The shares an open trade still holds, and what the parts it sold paid into the account's cash.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public long Left { get; init; } = Shares;

    public decimal Paid { get; init; }

    // Whether its account bought it while it held the stock, so it is left out of the rule's results.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    public bool LeftOut { get; init; }

    // Its cost in its two parts: its shares at the price it paid, the cost every page draws, and what the buy cost to trade.
    // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
    public decimal AtItsPrice => Shares * Trade.Buy;

    public decimal ToTrade => Cost - AtItsPrice;

    // What the dividends its stock paid while it was held came to.
    // see: Paper trades count their dividends as the funds do
    public decimal Dividends { get; init; }

    public decimal Result => Worth + Paid + Dividends - Cost;

    // The price a share stands at: its sale, or while open its buy moved by its stock's closes since, so a split moves nothing.
    public decimal Price => !Open ? Trade.Sale ?? Trade.Buy : Left > 0 ? Worth / Left : Trade.Buy;

    public double? Fraction => Cost > 0m ? Statistic.FromRatio(Result / Cost) : null;

    // What a sold trade made for each $1 its plan put at risk, a book's holding read with the stop its own exit placed, as its
    // rule's page reads it; none for one still open and for one that had no stop.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    public double? PerDollar => !Open && Trade.AsSold() is var sold ? PaperAccount.PerDollar(sold.Buy, sold.FirstStop ?? sold.Stop, sold.Sale) : null;

    // What a trade's shares cost with half its round trip, which the per cent beside its money is of.
    public static decimal CostOf(PaperTrade trade, long shares) =>
        (shares * trade.Buy) + (trade.RoundTrip is { } trip ? shares * trip / 2m : 0m);

    // What a trade's per cent is of: its profit or loss over its cost with the trading costs its account charged in, the one per
    // cent said beside a trade's money on every page.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public const string OfCostWords = "of cost, with trading costs";

    // The same where its account charged the trade no trading cost, so its cost is its shares at the buy alone.
    // see: A trade its account charged no trading cost has its per cent read as before trading costs on every page
    public const string OfCostBeforeWords = "of cost, before trading costs";
}

// An account as a statement: what it started with, what it holds now, its free cash and each trade its walk bought, read
// apart from the walk's own sums so the two are held to each other. What it started with, plus its closed trades' results,
// plus its open trades' results, plus what the trades left out of the rule's results made or lost, is what it holds now; and
// its cash plus what its open trades are worth is what it holds now. A statement that misses either by more than a cent does
// not add up. Its closed and open results count without the trades left out, and its return with them.
// see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
// see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
// see: An account's return is its money over what it started with, and its rule's own result is named beside it
public sealed record PaperStatement(decimal Started, decimal Now, decimal Cash, IReadOnlyList<StatementTrade> Trades, double? Fund = null)
{
    // What each comparison with an index's fund is called on every page, for what it compares.
    // see: Each comparison with a fund is named for what it compares
    public const string StocksAgainstWords = "Its stocks against the fund";

    public const string AccountAgainstWords = "Its whole account, idle cash included, against the fund";

    // The same at a column heading's length, its whole name opening beside it.
    public const string AccountAgainstShort = "Whole account against the fund";

    public const decimal Tolerance = 0.01m;

    public decimal Closed => Trades.Where(trade => !trade.Open && !trade.LeftOut).Sum(trade => trade.Result);

    public decimal OpenResult => Trades.Where(trade => trade.Open && !trade.LeftOut).Sum(trade => trade.Result);

    public decimal LeftOut => Trades.Where(trade => trade.LeftOut).Sum(trade => trade.Result);

    public decimal InOpen => Trades.Where(trade => trade.Open).Sum(trade => trade.Worth);

    public int OpenCount => Trades.Count(trade => trade.Open);

    public int ClosedCount => Trades.Count(trade => !trade.Open);

    public bool AddsUp => Math.Abs(Started + Closed + OpenResult + LeftOut - Now) <= Tolerance && Math.Abs(Cash + InOpen - Now) <= Tolerance;

    // What it made or lost in all, and the same over what it started with.
    public decimal Made => Now - Started;

    public double? Return => Started > 0m ? Statistic.FromRatio((Now / Started) - 1m) : null;

    // The same without the trades left out of its rule's results.
    public double? RuleReturn => Started > 0m ? Statistic.FromRatio(((Now - LeftOut) / Started) - 1m) : null;

    // The whole account beside the same start put in its index's fund on its first day, none where the fund's closes were not read; and
    // of several accounts together, what their rows come to.
    // see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
    public decimal? AccountAgainst
    {
        get => ofItsRows.Stated ? ofItsRows.Money : Fund is { } moved ? Made - Statistic.ToPrice(moved * Statistic.FromPrice(Started)) : null;
        init => ofItsRows = (true, value);
    }

    readonly (bool Stated, decimal? Money) ofItsRows;

    // Its trades beside the same money in the fund over each trade's own days, none where they were not read.
    public decimal? StocksAgainst { get; init; }

    // An account's statement off its walk: each trade the walk bought, sold where the walk sold it, on a session it walked, and
    // marked as the walk marks it at its last session otherwise.
    public static PaperStatement Of(PaperWalk walk, decimal started, Func<string, DateOnly, decimal?> close, string? version = null)
    {
        var walked = walk.Values.Select(one => one.Session).ToHashSet();
        var last = walk.Values.Count > 0 ? walk.Values[^1].Session : (DateOnly?)null;
        StatementTrade[] trades = [.. walk.Trades.Where(one => one.Skipped is null && one.Shares > 0).Select(one => Stated(one, last, walked.Contains, close) with { Version = version })];

        return new PaperStatement(started, walk.Values.Count > 0 ? walk.Held ?? walk.Values[^1].Value : started, walk.Cash, trades, walk.FundReturn);
    }

    // The same of an account that may have walked no session yet, which stands at what it started with.
    public static PaperStatement OfAccount(PaperWalk? walk, decimal started, Func<string, DateOnly, decimal?> close) =>
        walk is null ? new PaperStatement(started, started, started, []) : Of(walk, started, close);

    // One trade in the shares bought of it: sold where it ended on a session reached, and otherwise marked at the last.
    public static StatementTrade Stated(PaperTaken taken, DateOnly? last, Func<DateOnly, bool> reached, Func<string, DateOnly, decimal?> close)
    {
        var trade = taken.Trade;
        var cost = StatementTrade.CostOf(trade, taken.Shares);

        if (trade.Ended is { } ended && ended >= trade.Bought && reached(ended) && PartSales.Proceeds(trade, taken.Shares) is { } proceeds)
        {
            return new StatementTrade(trade, taken.Shares, cost, proceeds, false, true) { LeftOut = taken.LeftOut, Dividends = TradeDividends.Paid(trade, taken.Shares) };
        }

        var left = last is { } by ? PartSales.Left(trade, taken.Shares, by) : taken.Shares;
        decimal? worth = last is { } on && close(trade.Ticker, on) is { } now && trade.MarkedAt is var then && then > 0m
            ? left * trade.Buy * (now / then)
            : null;

        return new StatementTrade(trade, taken.Shares, cost, worth ?? left * trade.Buy, true, worth is not null)
        {
            LeftOut = taken.LeftOut,
            Left = left,
            Paid = last is { } until ? PartSales.Paid(trade, taken.Shares, until) : 0m,
            Dividends = last is { } paid ? TradeDividends.Paid(trade, taken.Shares, paid) : 0m,
        };
    }

    // Several accounts as one statement: what each started with, holds and has free added, and every trade of each.
    public static PaperStatement Together(IEnumerable<PaperStatement> statements)
    {
        PaperStatement[] all = [.. statements];

        return new PaperStatement(all.Sum(one => one.Started), all.Sum(one => one.Now), all.Sum(one => one.Cash), [.. all.SelectMany(one => one.Trades)])
        {
            AccountAgainst = OverTheirFund(all),
        };
    }

    // What several accounts made over their fund: each one's own, counted from its own first day and in whole dollars as its row draws it,
    // so the rows a reader adds up come to the total. None where no row states one, nor where one that has bought states none.
    // see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
    static decimal? OverTheirFund(IReadOnlyList<PaperStatement> accounts) =>
        accounts.Any(one => one.AccountAgainst is not null) && accounts.All(one => one.AccountAgainst is not null || one.Trades.Count == 0)
            ? accounts.Sum(one => decimal.Round(one.AccountAgainst ?? 0m, 0, MidpointRounding.AwayFromZero))
            : null;
}
