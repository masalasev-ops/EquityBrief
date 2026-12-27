using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Families;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// How a book's walk ends or halves a holding on a session: given the stock, the session it was bought on, the session, its stop
// and take-profit, and whether half has sold, what BookHalf.Step answers from the close.
public delegate (string? Ended, (double Stop, double? TakeProfit) Placed, bool SoldHalf) HoldingStep(int name, int entry, int session, (double Stop, double? TakeProfit) placed, bool halfSold);

// A live book's walk at a stop and take-profit or at none: each holding after its round trip, each month's edge, and each holding
// as the book's account holds it, worked where it is asked for; with a day's exits given, each holding sold at its take-profit
// during the day.
public delegate (IReadOnlyList<HeavyweightTrade> Costed, IReadOnlyList<(int Opens, double? Edge)> Months, Func<IReadOnlyList<BookFill>>? Fills) LiveBookWalk((double Moves, double Multiple)? stops, bool half, TakeProfitPlacing placing, DayExits? day = null);

// The exits of one walk of a book selling at its take-profit during the day, and the prices they sold at. A session opening at or
// past a holding's take-profit sells at the open, one whose high reaches it sells at it, and one whose range holds both the stop
// and the take-profit counts as the stop, sold at that close as a stop the book reads there is; every other exit is the book's
// own. A holding sold leaves its place to the book's own next buy, which may be the same stock bought again.
// see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
public class DayExits(HeavyweightTape tape, bool half)
{
    readonly Dictionary<(int Name, int Entry), (int Session, double Price)> halves = [];
    readonly Dictionary<(int Name, int Entry), (int Session, double Price)> sales = [];

    readonly HashSet<(int Name, int Entry)> during = [];
    readonly HashSet<(int Name, int Entry)> both = [];

    protected HeavyweightTape Tape => tape;

    protected bool Half => half;

    // Of the holdings bought on the sessions asked for, how many sold any part during a day and how many ended on a session whose
    // range held both.
    public (int InTheDay, int HeldBoth) Between(Func<int, bool> bought) =>
        (during.Count(one => bought(one.Entry)), both.Count(one => bought(one.Entry)));

    public virtual (string? Ended, (double Stop, double? TakeProfit) Placed, bool SoldHalf) Step(int name, int entry, int session, (double Stop, double? TakeProfit) placed, bool halfSold)
    {
        var (close, buy) = (tape.Close[name][session], tape.Close[name][entry]);

        if ((half && halfSold) || placed.TakeProfit is not { } aim || PricesOn(name, session) is not var (open, high, low) || !(open >= aim || high >= aim))
        {
            return BookHalf.Step(close, buy, placed, half, halfSold);
        }

        if (open < aim && low <= placed.Stop)
        {
            MetBoth((name, entry));

            return (TakeProfit.UnderItsStop, placed, false);
        }

        return TakesProfit((name, entry), session, Math.Max(open, aim), placed, buy);
    }

    // A holding sold at its take-profit during a day, half of it where its book sells half, with the stop on the rest at its buy.
    protected (string? Ended, (double Stop, double? TakeProfit) Placed, bool SoldHalf) TakesProfit((int Name, int Entry) key, int session, double price, (double Stop, double? TakeProfit) placed, double buy)
    {
        during.Add(key);

        if (half)
        {
            halves[key] = (session, price);

            return (null, (buy, null), true);
        }

        sales[key] = (session, price);

        return (TakeProfit.TookProfit, placed, false);
    }

    // What a holding still held sold at, other than the close that ended it.
    protected void Sold((int Name, int Entry) key, int session, double price, bool duringADay)
    {
        sales[key] = (session, price);

        if (duringADay)
        {
            during.Add(key);
        }
    }

    protected void MetBoth((int Name, int Entry) key) => both.Add(key);

    protected void HalvedAtTheClose((int Name, int Entry) key, int session, double close) => halves[key] = (session, close);

    // A holding as its months read it, what it sold during a day counted at the price it sold at.
    public BookHolding Read(HeavyweightTrade trade, BookHolding holding)
    {
        var (name, entry) = (trade.Name, trade.Entry);
        (int Session, double Price)? halved = halves.TryGetValue((name, entry), out var first) ? first : null;
        (int Session, double Price)? whole = sales.TryGetValue((name, entry), out var last) ? last : null;

        return halved is null && whole is null ? holding : holding with { Return = Return };

        double? Return(int from, int to)
        {
            var close = tape.Close[name];
            var until = tape.LastMemberClose[name][to];
            var ended = whole is { } sale && to >= sale.Session ? sale.Price : until < from ? double.NaN : close[until];

            if (!(close[from] > 0) || double.IsNaN(ended) || (from == entry ? FillOver(name, from) : 1.0) is not { } fill)
            {
                return null;
            }

            return BookHalf.Over(fill * close[from], close[from], ended, halved is { } sold && sold.Session <= until ? sold.Price : null, halved is { } before && before.Session <= from);
        }
    }

    // A stock's open, high and low on a session at the tape's prices, brought to them by its close there; none where it holds no
    // bar or no close.
    protected (double Open, double High, double Low)? PricesOn(int name, int session)
    {
        if (tape.Series is not { } laid || laid[name].Value is not { } series || Array.BinarySearch(series.SessionAt, session) is var at && at < 0 || series.Bars[at].Close <= 0m)
        {
            return null;
        }

        var bar = series.Bars[at];
        var scale = tape.Close[name][session] / Statistic.FromPrice(bar.Close);

        return (Statistic.FromPrice(bar.Open) * scale, Statistic.FromPrice(bar.High) * scale, Statistic.FromPrice(bar.Low) * scale);
    }

    // The open a stock is bought at after a session, over that session's close.
    protected double? FillOver(int name, int session) =>
        tape.Series is { } laid && laid[name].Value is { } series && Array.BinarySearch(series.SessionAt, session) is var bar && bar >= 0 && series.Bars[bar].Close > 0m && OpenFills.OpenAfter(series, bar) is { } open
            ? open / Statistic.FromPrice(series.Bars[bar].Close)
            : null;
}

// The sector heavyweights' walk with its exits handed in. The sweep's own walk reads them from the close alone and is held by the
// pin of every live heavyweights rule, so this one stands beside it and, handed the close's own exits, holds what that one holds.
public static class DayBooks
{
    public static List<HeavyweightTrade> Walk(
        HeavyweightTape tape,
        IReadOnlyDictionary<int, HeavyweightRebalance> rebalances,
        HeavyweightExit exit,
        (double Moves, double Multiple) stops,
        bool half,
        TakeProfitPlacing placing,
        HoldingStep read)
    {
        var trades = new List<HeavyweightTrade>();
        var open = new SortedDictionary<int, (int Entry, string Sector)>();
        var exits = new Dictionary<int, (double Stop, double? TakeProfit)>();
        var halves = new Dictionary<int, int>();

        void End(int name, int session, string reason)
        {
            var (entry, sector) = open[name];
            var sold = tape.LastMemberClose[name][session];
            int? halfAt = halves.Remove(name, out var at) && at <= sold ? at : null;

            trades.Add(new HeavyweightTrade(name, sector, entry, sold, reason, null, null, null, null, tape.Calendar[sold].Year - SweepColumns.FirstScored.Year) { HalfAt = halfAt });
            open.Remove(name);
            exits.Remove(name);
        }

        for (var session = tape.First; session < tape.Calendar.Length; session++)
        {
            foreach (var name in open.Keys.ToArray())
            {
                if (!tape.Member[name][session])
                {
                    End(name, session - 1, Families.HeavyweightBook.LeftTheIndex);
                }
                else if (session > open[name].Entry && exits.TryGetValue(name, out var placed) && !double.IsNaN(tape.Close[name][session])
                    && read(name, open[name].Entry, session, placed, halves.ContainsKey(name)) is var step
                    && (step.Ended is not null || step.SoldHalf))
                {
                    if (step.SoldHalf)
                    {
                        (halves[name], exits[name]) = (session, step.Placed);
                    }
                    else
                    {
                        End(name, session, step.Ended!);
                    }
                }
                else if (exit != HeavyweightExit.Drop && !double.IsNaN(tape.Close[name][session])
                    && HeavyweightRule.Broken(tape.Close[name][session], double.IsNaN(tape.Average200[name][session]) ? null : tape.Average200[name][session]))
                {
                    End(name, session, Families.HeavyweightBook.UnderTheAverage);
                }
            }

            if (!rebalances.TryGetValue(session, out var rebalance))
            {
                continue;
            }

            if (exit != HeavyweightExit.Break)
            {
                var buys = rebalance.Buys.ToHashSet();

                foreach (var name in open.Keys.Where(name => !buys.Contains(name)).ToArray())
                {
                    End(name, session, Families.HeavyweightBook.NoLongerTheLeader);
                }
            }

            foreach (var (sector, leaders, _) in rebalance.Sectors)
            {
                foreach (var leader in leaders.Where(leader => !open.ContainsKey(leader) && !double.IsNaN(tape.Close[leader][session])))
                {
                    open[leader] = (session, sector);

                    if (tape.ExitsAt(leader, session, stops.Moves, stops.Multiple, placing) is { } placed)
                    {
                        exits[leader] = BookHalf.Placed(placed, tape.Close[leader][session], stops.Multiple, half);
                    }
                }
            }
        }

        foreach (var (name, (entry, sector)) in open)
        {
            trades.Add(new HeavyweightTrade(name, sector, entry, null, null, null, null, null, null, -1));
        }

        return trades;
    }
}
