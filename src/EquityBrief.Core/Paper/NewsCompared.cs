using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;

namespace EquityBrief.Core.Paper;

// A buy the news check stopped: the trade the account makes of it without the check, its own where a later morning let it buy, the order
// as its account holds it, and why its walk passed it over where the morning that cleared it found no money or room for it.
public sealed record StoppedBuy(StatementTrade Without, StatementTrade? With, HeldFill Order, string? PassedWhy = null)
{
    // What the check made of it: what the account holds more for it, or less.
    public decimal Made => (With?.Result ?? 0m) - Without.Result;
}

// A trade of the account without the check that the one with it did not make, and why its walk passed it over.
public sealed record PassedOver(StatementTrade Without, string? Why);

// A pick lost while a stopped buy locked its stock out: the pick as it stands, the trade it would have been in the shares the account
// would have bought, none while it waits and where it never bought, and the order of the buy that was stopped.
public sealed record LostPick(HeldFill Pick, StatementTrade? Trade, HeldFill? To);

// What the check made over several strategies' accounts together: the buys it stopped and what that saved, what their accounts hold over
// the same accounts without it, and the picks lost while a stock was locked out, by how each stands.
// see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
public sealed record NewsTotals(int Stopped, decimal Saved, decimal Net, int Finished, decimal FinishedMade, int Open, decimal OpenMade, int Waiting, int NeverBought)
{
    public int Lost => Finished + Open + Waiting + NeverBought;

    // What the picks lost would have made, those finished and those still open as they stand.
    public decimal LostMade => FinishedMade + OpenMade;

    // Whether they made more than the check saved, both as they stand tonight, which the page says of a strategy and of every one.
    public bool LostMore => LostMade > 0m && LostMade > Saved;

    public static NewsTotals Of(IReadOnlyCollection<NewsCompared> each)
    {
        LostPick[] lost = [.. each.SelectMany(one => one.Lost)];
        StatementTrade[] finished = [.. lost.Select(one => one.Trade).OfType<StatementTrade>().Where(trade => !trade.Open)];
        StatementTrade[] open = [.. lost.Select(one => one.Trade).OfType<StatementTrade>().Where(trade => trade.Open)];
        var waiting = lost.Count(one => one.Trade is null && one.Pick.State == HeldFill.Waiting);

        return new NewsTotals(
            each.Sum(one => one.Stopped.Count),
            each.Sum(one => one.Saved),
            each.Sum(one => one.Net),
            finished.Length,
            finished.Sum(trade => trade.Result),
            open.Length,
            open.Sum(trade => trade.Result),
            waiting,
            lost.Length - finished.Length - open.Length - waiting);
    }
}

// Each strategy's comparison on one index by its family, and what the check made over every strategy on the three indexes, as a
// strategy's page draws them: from the first morning whose read stops a buy, none while no morning's does.
public sealed record NewsComparisons(DateOnly? From, IReadOnlyDictionary<string, NewsCompared> Each, NewsTotals Every)
{
    // The company of each stock the index's comparisons name, by its symbol.
    public IReadOnlyDictionary<string, string?> Companies { get; init; } = new Dictionary<string, string?>(StringComparer.Ordinal);
}

// One strategy's account with the news check beside the same account without it, from the first morning whose read stops a buy. The two
// differ by the check alone, so what one holds over the other comes from four things, which add up to it: the buys the check stopped,
// the buys made instead with the money that kept free, the buys the account then had no money or room for, and the same buys made in
// another size because the two accounts held different money. The picks lost while a stock was locked out stand apart, since neither
// account made them.
// see: Each strategy runs on paper without the news check beside its account
// see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
public sealed record NewsCompared(
    DateOnly From,
    decimal Stood,
    decimal With,
    decimal Without,
    IReadOnlyList<StoppedBuy> Stopped,
    IReadOnlyList<StatementTrade> Instead,
    IReadOnlyList<PassedOver> Passed,
    IReadOnlyList<(StatementTrade With, StatementTrade Without)> Resized,
    IReadOnlyList<LostPick> Lost)
{
    public decimal Net => With - Without;

    // What the check saved on the buys it stopped, or cost where it is under nought.
    public decimal Saved => Stopped.Sum(one => one.Made);

    public decimal MadeInstead => Instead.Sum(trade => trade.Result);

    public decimal MadeByPassing => -Passed.Sum(one => one.Without.Result);

    public decimal MadeBySize => Resized.Sum(one => one.With.Result - one.Without.Result);

    public bool AddsUp => Math.Abs(Saved + MadeInstead + MadeByPassing + MadeBySize - Net) <= PaperStatement.Tolerance;

    // Every stock the comparison names a trade of.
    public IEnumerable<string> Tickers =>
        Stopped.Select(one => one.Order.Ticker).Concat(Instead.Select(trade => trade.Trade.Ticker)).Concat(Passed.Select(one => one.Without.Trade.Ticker)).Concat(Lost.Select(one => one.Pick.Ticker));

    // The two statements set side by side. A stopped buy is one the account without the check made; an order the news held that it had no
    // money for either stands with the other buys where a later morning let the account make it, and nowhere otherwise.
    public static NewsCompared Of(
        DateOnly from, decimal stood, PaperStatement with, PaperStatement without, IEnumerable<HeldFill> held, Func<string, DateOnly, string?> why, IReadOnlyList<LostPick> lost)
    {
        var (own, other) = (ByListing(with), ByListing(without));
        StoppedBuy[] stopped =
        [
            .. held.Where(order => other.ContainsKey((order.Ticker, order.Listed)))
                .Select(order => new StoppedBuy(other[(order.Ticker, order.Listed)], own.GetValueOrDefault((order.Ticker, order.PlacedOn ?? order.Listed)), order, order.FilledOn is null ? null : why(order.Ticker, order.PlacedOn ?? order.Listed)))
                .OrderBy(one => one.Without.Trade.Bought).ThenBy(one => one.Order.Ticker, StringComparer.Ordinal),
        ];
        var kept = stopped.Select(one => (one.Order.Ticker, one.Order.Listed)).ToHashSet();
        var bought = stopped.Where(one => one.With is not null).Select(one => (one.Order.Ticker, one.Order.PlacedOn ?? one.Order.Listed)).ToHashSet();

        return new NewsCompared(
            from,
            stood,
            with.Now,
            without.Now,
            stopped,
            [.. own.Where(pair => !bought.Contains(pair.Key) && !other.ContainsKey(pair.Key)).Select(pair => pair.Value)],
            [.. other.Where(pair => !kept.Contains(pair.Key) && !own.ContainsKey(pair.Key)).Select(pair => new PassedOver(pair.Value, why(pair.Key.Ticker, pair.Key.Listed)))],
            [.. own.Where(pair => !bought.Contains(pair.Key) && other.TryGetValue(pair.Key, out var one) && one.Result != pair.Value.Result).Select(pair => (pair.Value, other[pair.Key]))],
            lost);
    }

    static IReadOnlyDictionary<(string Ticker, DateOnly Listed), StatementTrade> ByListing(PaperStatement statement) =>
        statement.Trades
            .GroupBy(trade => (trade.Trade.Ticker, trade.Trade.ListedOn))
            .OrderBy(group => group.First().Trade.Bought).ThenBy(group => group.Key.Ticker, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First());

    // Each strategy's comparison on an index by its family, off the index's accounts worked with the check and without it, on the night
    // the two were worked as of; none for one whose account the check has not reached. The held orders and the lost picks are read as of
    // that night, and each lost pick is priced, costed and marked as the accounts' own trades are.
    public static IReadOnlyDictionary<string, NewsCompared> OfIndex(
        string index,
        HeldMornings mornings,
        DateOnly night,
        AccountSettings settings,
        PaperWorked with,
        PaperWorked without,
        IReadOnlyCollection<HeldFill> held,
        IReadOnlyCollection<HeldFill> lost,
        IReadOnlyDictionary<(string Ticker, DateOnly Session), (double? Cost, decimal? Value)> members)
    {
        var compared = new Dictionary<string, NewsCompared>(StringComparer.Ordinal);
        var from = mornings.From;

        foreach (var view in with.Views.Where(view => view.Head && view.Walk is { Values.Count: > 0 }))
        {
            if (without.Views.FirstOrDefault(one => one.Key == view.Key)?.Walk is not { } walk
                || with.Sources.FirstOrDefault(one => one.Key == view.Key) is not { Since: { } since } source
                || night < from)
            {
                continue;
            }

            var first = since > from ? since : from;
            DateOnly? before = without.Sessions.Where(session => session >= since && session < first).Select(session => (DateOnly?)session).Max();
            var stood = before is { } eve && PaperBooks.Walked(source, settings, with.Sessions, eve, with.Close) is { Values.Count: > 0 } then ? then.Held ?? then.Values[^1].Value : settings.Size;
            var last = view.Walk!.Values[^1].Session;

            LostPick LostOf(HeldFill pick) => new(
                pick,
                TradeOf(pick, without, members) is { } trade && SharesOf(source, trade, settings, with) is > 0 and var shares
                    ? PaperStatement.Stated(new PaperTaken(trade, shares, null), last, day => day <= last, without.Close)
                    : null,
                held.FirstOrDefault(order => order.Ticker == pick.Ticker && order.Listed == pick.LostTo));

            var theirs = PaperStatement.Of(walk, settings.Size, without.Close);
            HeldFill[] stored = [.. held.Where(order => order.Index == index && order.Family == view.Family)];
            // An order the account step has not worked yet waits, as every page reads it.
            var unworked = theirs.Trades.Select(one => one.Trade)
                .Where(trade => mornings.Of(index, view.Family, trade.Ticker).Holds(trade.Bought) && !stored.Any(order => order.Ticker == trade.Ticker && order.Listed == trade.ListedOn))
                .Select(trade => new HeldFill(index, view.Key, view.Family, trade.Ticker, trade.ListedOn, trade.Bought, HeldFill.Waiting, trade.Bought, trade.Bought) { HeldBy = trade.Bought });

            compared[view.Family] = Of(
                first,
                stood,
                PaperStatement.Of(view.Walk!, settings.Size, with.Close),
                theirs,
                stored.Concat(unworked),
                (ticker, listed) => view.Walk!.Trades.FirstOrDefault(taken => taken.Trade.Ticker == ticker && taken.Trade.ListedOn == listed)?.Skipped,
                [.. lost.Where(pick => pick.Index == index && pick.Family == view.Family && pick.Listed >= since).OrderBy(pick => pick.Listed).ThenBy(pick => pick.Ticker, StringComparer.Ordinal).Select(LostOf)]);
        }

        return compared;
    }

    // The trade a lost pick would have been, none while it holds no fill: its half sold at a book's take-profit or its plan's own parts,
    // its round trip the member readings' on its buy session, and its mark moved by a split since.
    static PaperTrade? TradeOf(HeldFill pick, PaperWorked worked, IReadOnlyDictionary<(string Ticker, DateOnly Session), (double? Cost, decimal? Value)> members)
    {
        if (pick is not { FilledOn: { } bought, Fill: { } paid })
        {
            return null;
        }

        var (book, sold) = (HowItSells.IsBook(pick.Family), pick.State == HeldFill.Sold);
        var member = members.GetValueOrDefault((pick.Ticker, bought));
        var trade = new PaperTrade(
            pick.Ticker,
            bought,
            paid,
            book ? null : pick.Stop,
            sold ? pick.EndedOn : null,
            sold ? pick.Sale : null,
            PaperAccount.RoundTripOf(paid, book ? null : pick.Stop, null, null, member.Cost, worked.Close(pick.Ticker, bought) is not null, member.Value),
            0,
            book ? PaperBooks.BookHoldings : null,
            Listed: pick.Listed,
            FiredOn: pick.FiredOn)
        {
            AtTheNextOpen = NextOpenSales.Of(pick.Family, pick.Listed),
            Parts = pick.PartsSold,
            ExitStop = book ? pick.Stop : null,
            HalfSoldOn = pick.HalfSoldOn,
            HalfSale = pick.HalfSoldOn is null ? null : pick.HalfSale ?? pick.TakeProfit,
            HalfAim = pick.HalfSoldOn is null ? null : pick.TakeProfit,
            RestSale = pick.HalfSoldOn is null || !sold ? null : pick.Sale,
        };

        return TradeMarks.Marked(trade, worked.Sessions, worked.Close, worked.Traded, ticker => worked.Dividends.GetValueOrDefault(ticker) ?? []);
    }

    // The shares the account would have bought of it, sized as its walk sizes a buy: from its cash and its open trades at cost as the
    // night that picked it left them.
    static long SharesOf(PaperAccountSource source, PaperTrade trade, AccountSettings settings, PaperWorked with) =>
        PaperBooks.Walked(source, settings, with.Sessions, trade.ListedOn, with.Close) is { Values.Count: > 0 } walk
        && PositionSize.Of(settings with { Size = walk.Cash + walk.Invested, PositionCap = PaperAccount.AccountCap }, trade.SizedAt, trade.Stop, trade.BookHoldings, null) is { } plan
            ? plan.Shares
            : 0;
}
