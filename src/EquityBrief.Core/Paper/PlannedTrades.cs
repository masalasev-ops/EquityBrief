using EquityBrief.Core.Bars;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// A live rule's trade under a plan that buys at a price as every page and the paper accounts read it: the plan's own trade,
// filled only once its price traded, its stop placed from that fill, waiting with its price and its last session while it
// waits, and "not filled, no trade" once its window passed unfilled, which no group, rate, account or record counts. A buy at
// the next open in a range waits at the most it pays for the sessions its order stands. Only picks listed since the restart
// under such a rule; a trade an earlier version bought at the next open, and a plan buying at whatever price the next open is,
// are read as they are.
// see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public static class PlannedTrades
{
    // Whether a plan buys at a price: every entry but the next open, and that one where it buys in a range. At whatever price the
    // next open is it fills as the list's own trade does.
    public static bool BuysAtAPrice(PlannedTradeRow row) => row.Order.Range is not null || !string.Equals(row.Order.Entry, PlanPoints.NextOpen, StringComparison.Ordinal);

    // The live rules' trades under a plan buying at a price, a stock a family listed on a night once.
    public static IEnumerable<PlannedTradeRow> LiveBuying(IReadOnlyList<PlannedTradeRow> planned) =>
        planned.Where(row => row.Live && BuysAtAPrice(row)).GroupBy(row => (row.Family, row.Ticker, row.Listed)).Select(group => group.First());

    // Each rule's account with the stocks it kept that no fill bought worded as its plan stands: an order still waiting with
    // its price and last session, and one its window passed unfilled as not filled, never as waiting on the next open.
    public static IReadOnlyList<PaperAccountSource> Accounts(IReadOnlyList<PaperAccountSource> sources, IReadOnlyList<PlannedTradeRow> planned)
    {
        var byKey = planned.Where(BuysAtAPrice).GroupBy(row => (row.Owner, row.Ticker, row.Listed)).ToDictionary(group => group.Key, group => group.First());

        return
        [
            .. Exited(sources, planned).Select(account => account.Listed is { } owner && account.Unfilled is { Count: > 0 } unfilled
                ? account with
                {
                    Unfilled =
                    [
                        .. unfilled.Select(one => byKey.TryGetValue((owner, one.Ticker, one.Listed), out var row) && row.Fill is null
                            ? (one.Ticker, one.Listed, Unfilled(row) ? PlanOrderWords.NotFilledOf(row) : WaitingWords(row))
                            : one),
                    ],
                    Unbought =
                    [
                        .. unfilled.Select(one => byKey.GetValueOrDefault((owner, one.Ticker, one.Listed)))
                            .OfType<PlannedTradeRow>()
                            .Where(row => row.Fill is null && !row.Order.PlacesNoPrice() && !(row.Listed >= OrderGates.TooCloseFrom && Price(row) is { } price && OrderGates.StopTooClose(price, OrderChanges.StopFromTheBuy(row, price), row.Order.TypicalDay)))
                            .Select(row => new Cards.PaperOrder(row.Ticker, row.Listed, OrderChanges.DecidedOn(row))),
                    ],
                }
                : account),
        ];
    }

    // Each rule's trades kept under a plan with the stop the plan placed from the fill and the one exit its walk sells by, every
    // rule's, a variant's as its rule's, and each earlier revision's by the plan that revision placed, in place of the stop and
    // target its listing stored.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    static IEnumerable<PaperAccountSource> Exited(IReadOnlyList<PaperAccountSource> sources, IReadOnlyList<PlannedTradeRow> planned)
    {
        var filled = planned.Where(row => row.Fill is not null).GroupBy(row => (row.Owner, row.Ticker, row.Listed)).ToDictionary(group => group.Key, group => group.First());
        var byFamily = planned.Where(row => row.Fill is not null).GroupBy(row => (row.Family, row.Ticker, row.Listed)).ToDictionary(group => group.Key, group => group.ToArray());

        static PaperTrade Planned(PaperTrade trade, PlannedTradeRow kept)
        {
            var row = trade.Ended is null ? kept : AsSold(kept);
            var sells = trade with { Stop = StopOf(row), Target = TakeProfitNow(row), Parts = row.Parts.Sold, StandsAt = trade.Ended is null ? row.Parts.Stands : null, Trail = TrailOf(row), TypicalDay = row.Order.TypicalDay, OrderPrice = Price(row), OrderStop = Price(row) is { } price ? OrderChanges.StopFromTheBuy(row, price) : null };

            return sells with { Outcome = sells.Trail is null && sells.Ended is not null ? trade.Outcome ?? EndedAs(row) : trade.Outcome };
        }

        // A family's variants fill the same stock on the same night under plans of their own, so an earlier revision's trade
        // reads the plan of the account that keeps it, else its live rule's, and a variant's only where no other filled.
        PlannedTradeRow? EarlierPlan(PaperAccountSource account, PaperTrade trade, string version) =>
            filled.TryGetValue((version, trade.Ticker, trade.ListedOn), out var own) ? own
            : byFamily.TryGetValue((account.Family, trade.Ticker, trade.ListedOn), out var family)
                ? family.FirstOrDefault(row => account.Listed is { } name && (row.Owner == name || row.Owner.StartsWith(name + ", from version ", StringComparison.Ordinal)))
                    ?? family.FirstOrDefault(row => row.Live)
                    ?? family[0]
            : null;

        foreach (var account in sources)
        {
            var mapped = account.Listed is { } owner && account.Trades.Any(one => filled.ContainsKey((owner, one.Trade.Ticker, one.Trade.ListedOn)))
                ? account with
                {
                    Trades = [.. account.Trades.Select(one => filled.TryGetValue((owner, one.Trade.Ticker, one.Trade.ListedOn), out var row) ? (Planned(one.Trade, row), one.Result) : one)],
                }
                : account;

            if (account.Listed is null || account.Book)
            {
                yield return mapped;

                continue;
            }

            if (mapped.Earlier is { Count: > 0 } earlier && earlier.Any(one => EarlierPlan(account, one.Trade, one.Version) is not null))
            {
                mapped = mapped with
                {
                    Earlier = [.. earlier.Select(one => EarlierPlan(account, one.Trade, one.Version) is { } row ? (Planned(one.Trade, row), one.Result, one.Version) : one)],
                };
            }

            // A trade an earlier revision listed that a replay under its revision reproduced is walked as that revision's own and
            // sells by the same plan.
            PlannedTradeRow? SamePlan(PaperTrade trade) => EarlierPlan(account, trade, PaperBooks.VersionAt(account.Revisions, trade.ListedOn));

            yield return mapped.Same is { Count: > 0 } same && same.Any(one => SamePlan(one.Trade) is not null)
                ? mapped with { Same = [.. same.Select(one => SamePlan(one.Trade) is { } row ? (Planned(one.Trade, row), one.Result) : one)] }
                : mapped;
        }
    }

    // The last session an order waits: the window's sessions on the exchange calendar after the night that listed it.
    public static DateOnly LastDay(DateOnly listed, int window) => PlanOrderWords.LastDay(listed, window);

    public static bool IsWaiting(PlannedTradeRow row) => row.Fill is null && !row.NotFilled;

    // The session an order that bought nothing ended on: the one its ending was written for, or its last session or the day its
    // revision was replaced where that came first, since a fill worked again is written again.
    // see: An order a fill step ended unfilled is drawn as ended on every page and never as waiting
    public static DateOnly EndedUnfilledOn(DateOnly listed, PlanOrder order, string? why, DateOnly? writtenFor)
    {
        var last = LastDay(listed, order.Window);
        var written = writtenFor is { } on && on < last ? on : last;

        return AccountAudit.CancelledOn(why, listed)?.AddDays(1) is { } replaced && replaced < written ? replaced : written;
    }

    // A row as it stood on the night read: an order that ended unfilled on a later session still waited on it, and a take-profit the
    // rules restart gave on a later day was not on it yet.
    // see: Home shows a past night's picks as they were listed with what has happened since, and tonight's as before
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    public static PlannedTradeRow AsOf(PlannedTradeRow row, DateOnly night)
    {
        var read = row.NotFilled && !row.Order.PlacesNoPrice() && EndedUnfilledOn(row.Listed, row.Order, row.Why, row.WhyOn) > night ? row with { NotFilled = false, Why = null, WhyOn = null } : row;

        return read.Order.TakeProfitAddedOn > night
            ? read with { Order = read.Order with { TakeProfit = null, Placing = default, Half = false, TurnedDown = [], TakeProfitAddedOn = null }, Since = read.Order }
            : read;
    }

    // Such a row as a later night's page draws it, the take-profit standing from the day it was given.
    public static PlannedTradeRow StandingOn(PlannedTradeRow row, DateOnly night) =>
        row.Since is { } since && !(since.TakeProfitAddedOn > night) ? row with { Order = since, Since = null } : row;

    // Such a row by the order its trade was sold by since.
    public static PlannedTradeRow AsSold(PlannedTradeRow row) => row.Since is { } since ? row with { Order = since, Since = null } : row;

    // The take-profit the rules restart gave it after the night read, worked from its buy or from the price it waits for as its walk
    // works it; none where it was given none, and where its own sale sells it whole at or under that price.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public static AddedExit? AddedSince(PlannedTradeRow row)
    {
        if (row.Since is not { TakeProfitAddedOn: { } added } since
            || (row.Fill is { } fill ? Statistic.FromPrice(fill) : TradeExit.WaitsAt(row.Order)) is not { } buy
            || PlanPoints.StopOf(since.Stop, buy, since.RuleStop, since.ZoneStop, since.TypicalDay) is not { } stop
            || !(buy > stop))
        {
            return null;
        }

        var exit = TradeExit.Of(since, buy, stop);
        var given = since.Half ? exit.Half : exit.Whole != TradeExit.Of(row.Order, buy, stop).Whole ? exit.Whole : null;

        return given is { } price ? new AddedExit(null, Statistic.ToPrice(price), since.Half, added) : null;
    }

    // A filled row as the day left it: one whose trade sold on a later day held it still, at the stop and the take-profit it stood
    // at then.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    public static PlannedTradeRow OpenOn(PlannedTradeRow row, DateOnly day) =>
        row.EndedOn > day ? row with { EndedOn = null, Result = null, Sale = null } : row;

    // An order its window passed unfilled, or one its levels set no price for, which the walk never fills: from its own night
    // the latter is never drawn as waiting or as buying at the next open.
    // see: An order whose levels set no price reads as not bought from its own night on every page, and never as buying at the open
    public static bool Unfilled(PlannedTradeRow row) => row.Fill is null && (row.NotFilled || row.Order.PlacesNoPrice());

    // From the operator's correction of 2026-11-24, item 2, the stocks each family's live rule holds on a night from an earlier
    // night: a trade it bought and has not sold, or an order still waiting for its price. A stock so held is never a new pick of
    // that rule; every page draws it as met again.
    // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
    // So is a stock the news kept its account from, until the strategy's own trade of it has ended.
    // see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
    public static IReadOnlyDictionary<(string Family, string Ticker), PlannedTradeRow> HeldOn(IReadOnlyList<PlannedTradeRow> planned, DateOnly night) =>
        planned
            .Where(row => row.Live && row.Listed < night
                && ((IsWaiting(row) && !row.Order.PlacesNoPrice() && LastDay(row.Listed, row.Order.Window) >= night)
                    || (row.FilledOn is { } filled && filled <= night && (row.EndedOn is not { } ended || ended > night))
                    || (row.Missed is { } missed && missed.Bought <= night && !(missed.Sold <= night))))
            .GroupBy(row => (row.Family, row.Ticker))
            .ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.Listed).First());

    // The price an order waits at, for one buying in a range the most it pays.
    public static decimal? Price(PlannedTradeRow row) => TradeExit.WaitsAt(row.Order) is { } level ? Statistic.ToPrice(level) : null;

    // The open under which an order buying in a range buys nothing; none for any other, and for a range with no floor.
    public static decimal? FloorOf(PlannedTradeRow row) => row.Order.Range?.Floor is { } floor ? Statistic.ToPrice(floor) : null;

    public static string WaitingWords(PlannedTradeRow row) =>
        row.Order.Range is not null && Price(row) is { } top
            ? PlanOrderWords.WaitingInRange(top, LastDay(row.Listed, row.Order.Window))
            : PlanOrderWords.Waiting(Price(row), LastDay(row.Listed, row.Order.Window));

    // The one exit the plan's walk sells the trade by, from its fill, or while it waits from the price it waits for; none for an
    // order buying at whatever price the next open is that has not filled, whose price is not known.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public static TradeExit? ExitOf(PlannedTradeRow row) =>
        row.Fill is { } fill ? TradeExit.Filled(row.Order, Statistic.FromPrice(fill)) : TradeExit.Waiting(row.Order);

    // How far under its highest close the plan's own sale trails its stop, none for a plan whose stop stays where it was placed,
    // whatever trail the night that listed it stored.
    // see: A trade under a plan trails its stop only where the plan's own sale does, and a stored raised stop is read for no other
    public static decimal? TrailOf(PlannedTradeRow row) => row.Order.Trail is { } trail ? Statistic.ToPrice(trail) : null;

    // The price the plan first takes profit at, which every page draws as its take-profit.
    public static decimal? TakeProfitOf(PlannedTradeRow row) => ExitOf(row)?.First is { } first ? Statistic.ToPrice(first) : null;

    // The price an open trade takes profit at next: its plan's first, or once a part has sold the price the rest sells at, none
    // where the rest sells at its stop or its time limit alone; its plan's first for one that ended.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public static decimal? TakeProfitNow(PlannedTradeRow row) => row.EndedOn is null && row.Parts.Sold.Count > 0 ? row.Parts.Next : TakeProfitOf(row);

    // The stop an open trade stands at: its plan's, or its buy once a part's sale moved it up there; its plan's for one that
    // ended.
    public static decimal? StopNow(PlannedTradeRow row) => row.EndedOn is null && row.Parts.Stands is { } stands ? stands : StopOf(row);

    // Which part of its plan placed a trade's take-profit, in the words its row draws beneath the price: the band above read
    // on its night, its setup's own sale, the price it turned down at, or the multiple of the risk, saying where the band its
    // plan sells at first stood none on its night; none where it names no price. Once a part has sold, what sold and when.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public static string? TakeProfitFromWords(PlannedTradeRow row)
    {
        if (row.EndedOn is null && row.Parts.Sold.Count > 0)
        {
            return SoldInParts(row.Parts.Sold);
        }

        var from = row.Fill is { } fill ? Statistic.FromPrice(fill) : TradeExit.WaitsAt(row.Order);

        if (from is not { } buy || PlanPoints.StopOf(row.Order.Stop, buy, row.Order.RuleStop, row.Order.ZoneStop, row.Order.TypicalDay) is not { } stop || !(buy > stop))
        {
            return null;
        }

        var exit = TradeExit.Of(row.Order, buy, stop);
        var sale = PlanPrices.Named(row.Order.Words)?.Exit;
        var multiple = row.Order.TakeProfit is { } times ? FormattableString.Invariant($"{times:0.##} times the risk") : null;

        if (exit.FirstIsPart)
        {
            return exit.StepsWords();
        }

        if (exit.Whole is null)
        {
            return null;
        }

        if (row.Order.Sale.Target is { } own && own > buy)
        {
            return sale == PlanPoints.FirstBand ? "the band above, read on its night" : "its setup's own sale";
        }

        return row.Order.TakeProfitFrom(buy, stop)?.Source switch
        {
            TakeProfitSource.TurnedDown => "where it turned down before",
            TakeProfitSource.Risk => sale == PlanPoints.FirstBand ? multiple + ": no band above on its night" : multiple,
            _ => null,
        };
    }

    // The parts a trade has sold while it holds the rest, each by its share of the whole: "half sold on 12 Dec at $235.48".
    public static string SoldInParts(IReadOnlyList<PartSale> parts)
    {
        var before = 0m;
        var words = new List<string>();

        foreach (var part in parts)
        {
            words.Add(FormattableString.Invariant($"{PartSales.ShareWords(part.Sold - before)} sold on {part.On:d MMM} at ${part.Price:#,0.00}"));
            before = part.Sold;
        }

        return string.Join(", ", words);
    }

    // The plan's stop placed from its fill, or from its price while it waits, the rule's own where the plan places none.
    public static decimal? StopOf(PlannedTradeRow row) =>
        (row.Fill is { } fill ? Statistic.FromPrice(fill) : TradeExit.WaitsAt(row.Order)) is { } from
        && PlanPoints.StopOf(row.Order.Stop, from, row.Order.RuleStop, row.Order.ZoneStop, row.Order.TypicalDay) is { } placed
            ? Statistic.ToPrice(placed)
            : row.Stop;

    // How a filled plan trade ended, read off its sale against its target and its stop, time otherwise; its target the price
    // its walk took profit at from its fill.
    static string Ending(PlannedTradeRow row, decimal? stop) =>
        row.Sale is { } sale && TargetOf(row, stop) is { } target && sale >= target ? PickStates.Target
        : row.Sale is { } sold && stop is { } floor && sold <= floor ? PickStates.Stopped
        : PickStates.Time;

    // How a plan trade that sold ended, in an ending's words, as the close its exit fired on said it; a sale at no take-profit of
    // a plan that names none is the plan's own exit signal, and none where no close said why. One closed because its version was
    // replaced says that.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    static string? EndedAs(PlannedTradeRow row) => row.ClosedAs ?? row.FiredAs switch
    {
        PickStates.Stopped => PaperAccount.UnderStop,
        PickStates.Time => PaperAccount.TimeLimit,
        PickStates.Target => TakeProfitOf(row) is null ? PaperAccount.OnItsSignal : PaperAccount.ReachedTarget,
        _ => null,
    };

    // Where a filled plan trade's exit fired and what fired it, read as its walk reads it from its stock's closes as they traded
    // on its night's shares: the session before its sale's, or the night's where the next open has yet to sell it; at its stop
    // where that close stood under its stop, at its take-profit where it stood at or over it, on its time limit where it was the
    // last session its plan held it, and where none of those, sold on its trailing stop if it trails and its take-profit
    // otherwise. None where it is open and the night's close fired nothing, or that close is not read.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public static (DateOnly On, string As)? Fired(PlannedTradeRow row, IReadOnlyList<(DateOnly Session, decimal Close)> closes, DateOnly asOf)
    {
        if (row.FilledOn is not { } filled)
        {
            return null;
        }

        (DateOnly Session, decimal Close)[] held = [.. closes.Where(one => one.Session >= filled && one.Session <= asOf).OrderBy(one => one.Session)];
        var sold = row.EndedOn is { } end && end <= asOf ? end : (DateOnly?)null;
        var at = sold is { } on ? Array.FindLastIndex(held, one => one.Session < on) : held.Length - 1;

        if (at < 0 || (sold is null && held[at].Session != asOf))
        {
            return null;
        }

        var close = held[at].Close;
        var stop = StopOf(row);
        // A part sold by that session had moved the stop on the rest up to the buy, while its take-profit is placed from its first.
        var stood = stop is { } first && row.Fill is { } paid && row.Parts.Sold.Any(part => part.Raises && part.On <= held[at].Session) ? Math.Max(first, paid) : stop;
        var fired = stood is { } floor && close < floor ? PickStates.Stopped
            : TargetOf(row, stop) is { } target && close >= target ? PickStates.Target
            : at + 1 >= row.Cap ? PickStates.Time
            : sold is null ? null
            : TrailOf(row) is not null ? PickStates.Stopped
            : PickStates.Target;

        return fired is null ? null : (held[at].Session, fired);
    }

    static decimal? TargetOf(PlannedTradeRow row, decimal? stop) =>
        (row.Fill is { } fill && stop is { } floor
            ? row.Order.SaleFrom(Statistic.FromPrice(fill), Statistic.FromPrice(floor)).Target
            : row.Order.Target) is { } target
            ? Statistic.ToPrice(target)
            : null;

    // The S&P 500's page list's cells with each a planned live rule listed read as its plan's trade; and, from the first night its
    // accounts buy what their rule ordered, each order a rule placed on a stock that list left out, after its night's own. A page of
    // one stock hands that stock.
    // see: The S&P 500's Bounce orders a stock whatever another strategy's trade or an older setting's holds, and its three price accounts buy every order their rule places
    public static IReadOnlyList<PickCell> Cells(IReadOnlyList<PickCell> cells, IReadOnlyList<PlannedTradeRow> planned, DateOnly asOf, string? ticker = null)
    {
        var byKey = LiveBuying(planned).ToDictionary(row => (row.Family, row.Ticker, row.Listed));
        PickCell[] listed = [.. cells.Select(cell => cell.RepeatOf is null && byKey.TryGetValue((cell.Family, cell.Ticker, cell.Night), out var row) ? Cell(cell, row, asOf) : cell)];
        var drawn = cells.Select(cell => (cell.Family, cell.Ticker, cell.Night)).ToHashSet();
        PickCell[] leftOut =
        [
            .. byKey.Values
                .Where(row => row.Listed >= PaperBooks.RuleOrdersFrom
                    && (ticker is null || row.Ticker == ticker)
                    && SetupFamilies.InPageOrder.Any(family => family.Name == row.Family)
                    && !drawn.Contains((row.Family, row.Ticker, row.Listed)))
                .OrderBy(row => SetupFamilies.OrderOf(row.Family))
                .ThenBy(row => row.Place)
                .ThenBy(row => row.Ticker, StringComparer.Ordinal)
                .Select(row => Cell(LeftOut(row, asOf), row, asOf)),
        ];

        return leftOut.Length == 0 ? listed : [.. listed.Concat(leftOut).OrderByDescending(cell => cell.Night)];
    }

    // An order the list drew no pick for, off its rule's own row, which its plan's trade is laid over.
    static PickCell LeftOut(PlannedTradeRow row, DateOnly asOf) =>
        new(
            row.Ticker,
            null,
            row.Listed,
            row.Family,
            row.Entry,
            row.Stop,
            row.Target,
            PickStates.Waiting,
            ExchangeClosures.SessionsUntil(row.Listed, row.EndedOn is { } ended && ended <= asOf ? ended : asOf),
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            Family: row.Family,
            Setup: SetupFamilies.Named(row.Family)?.Label ?? row.Family,
            Planned: row.Entry,
            Cap: row.Cap);

    static PickCell Cell(PickCell cell, PlannedTradeRow row, DateOnly asOf)
    {
        var stop = StopOf(row);

        if (row.Fill is not { } fill)
        {
            return cell with
            {
                Buy = Price(row) ?? cell.Buy,
                Stop = stop,
                Target = TakeProfitOf(row),
                Trailing = TrailOf(row) is not null,
                Status = Unfilled(row) ? PickStates.NotFilled : PickStates.Waiting,
                Result = null,
                Along = null,
                EndedOn = null,
                ReturnPct = null,
                NowOn = null,
                NowClose = null,
                Past = null,
                Unfilled = Unfilled(row) ? PlanOrderWords.NotFilledOf(row) : WaitingWords(row),
                Waiting = false,
                FilledOn = null,
                FiredAs = null,
                FiredOn = null,
                SoldOn = null,
                Sale = null,
                UnderPlan = true,
            };
        }

        var ended = row.EndedOn is { } end && end <= asOf;

        return cell with
        {
            Buy = fill,
            Stop = stop,
            Target = ended ? TakeProfitOf(row) : TakeProfitNow(row),
            Trailing = TrailOf(row) is not null,
            Parts = row.Parts.Sold,
            StandsAt = ended ? null : row.Parts.Stands,
            Status = !ended ? PickStates.Open : row.ClosedAs is null ? row.FiredAs ?? Ending(row, stop) : PickStates.Time,
            ClosedAs = ended ? row.ClosedAs : null,
            Result = ended ? row.Result : null,
            EndedOn = ended ? row.EndedOn : null,
            ReturnPct = ended && row.Sale is { } sale && fill > 0 ? Statistic.FromRatio((sale / fill) - 1m) * 100 : null,
            Along = !ended && cell.NowClose is { } now && fill > 0 ? Statistic.FromRatio(now / fill) : null,
            Unfilled = null,
            Waiting = false,
            FilledOn = row.FilledOn,
            Past = null,
            FiredAs = !ended && row.FiredOn == asOf ? row.FiredAs : null,
            FiredOn = ended || row.FiredOn == asOf ? row.FiredOn : null,
            SoldOn = ended ? row.EndedOn : null,
            Sale = ended ? row.Sale : null,
            UnderPlan = true,
        };
    }
}
