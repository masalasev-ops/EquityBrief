using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Worker.Paper;

// One account's trade laid over its stock's bars at the prices they traded at: the session and the price it was bought at, its stop,
// what its plan sells at, what its own account ended it for beside these, the price its stop was placed off where that is not its
// buy, and its result in the measure its account keeps. Each paper version sells the same trade its own way from here.
public sealed record LaidTrade(PlanBars Bars, PlanBars Traded, double[] Highs, int Bought, double Buy, bool AtTheOpen, double Stop, PlanSale Sale, int Cap, double[] Rsi, Func<double, double> Result, IReadOnlyList<SweepBar> Stored)
{
    public (int Bar, double Price)? OwnEnd { get; init; }

    public BookEnds? Book { get; init; }

    public double? From { get; init; }

    // Two prices this near are one price read through the store's rounding.
    const double SamePrice = 0.001;

    // A trade bought under its rule's stored order, walked from that order over its stock's bars as they traded on its night's
    // shares, as the order's own walk reads them; its result in the risk the rule's plan set at its night's close. One the news put
    // off is walked from the session its account bought it on.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public static LaidTrade? OfOrder(PlanOrder order, decimal entry, decimal ruleStop, DateOnly listed, IReadOnlyList<SweepBar> stored, DateOnly? putOffTo = null)
    {
        var bars = PlanBars.Of(stored);
        var pick = bars.IndexOf(listed);
        var risk = Statistic.FromPrice(entry) - Statistic.FromPrice(ruleStop);

        if (pick < 0 || !(risk > 0) || order.PlacesNoPrice())
        {
            return null;
        }

        var traded = bars.AsTradedOn(pick);
        double[] rsi = order.RsiAbove is null ? [] : PlanPoints.RsiOf(bars.Closes);
        var (placed, over) = putOffTo is { } bought ? HeldOrders.BoughtOn(order, traded, bought) : (order, traded);

        return PlanHook.Walk(placed, over.Opens, over.Lows, over.Closes, pick, rsi) is { FillBar: { } at, Fill: { } fill, Stop: { } stop }
            ? new LaidTrade(bars, traded, HighsOf(stored, bars, traded), at, fill, fill == traded.Opens[at], stop, order.SaleFrom(fill, stop), order.Cap, rsi, sold => (sold - fill) / risk, stored)
            : null;
    }

    // A pick of the AI stock picker, its sale the one its hold and shape place from its fill, its result in the risk it bought at.
    public static LaidTrade? OfPick(PaperTrade trade, string hold, string shape, IReadOnlyList<SweepBar> stored)
    {
        var buy = Statistic.FromPrice(trade.Buy);

        return trade.Stop is { } floor && Statistic.FromPrice(floor) is var stop && buy > stop && JudgeAccounts.SaleOf(hold, shape, buy, buy - stop) is { } sale && trade.Cap is { } cap
            ? OfTrade(trade, stop, sale, cap, stored, atTheNewest: true, sold => (sold - buy) / (buy - stop))
            : null;
    }

    // A book's holding, sold at its take-profit, on half where its book sells half with the stop on the rest at the price given, at
    // its stop, or for its book's own reason at the price its book sold it at; its result a share of the close its book chose it at,
    // the price its stop was placed off.
    // see: A book holding's stop and take-profit sell at the close past them, and its order line says so
    public static LaidTrade? OfHolding(PaperTrade trade, bool half, decimal stopAfterHalf, IReadOnlyList<SweepBar> stored)
    {
        var buy = Statistic.FromPrice(trade.Buy);
        var sum = trade.Planned is { } planned ? Statistic.FromPrice(planned) : buy;
        double? aim = trade.Target is { } target ? Statistic.FromPrice(target) : null;
        var sale = half ? new PlanSale(null, null, []) { HalfAt = aim } : new PlanSale(aim, null, []);

        if (OfTrade(trade, (trade.Stop ?? trade.ExitStop) is { } floor ? Statistic.FromPrice(floor) : 0, sale, stored.Count, stored, atTheNewest: false, sold => (sold - buy) / sum) is not { } laid)
        {
            return null;
        }

        // What its book still held when it ended sold at that close, or at the next open after the close that decided it where its book
        // sells there, which a stored sale counting a half before it does not state.
        // see: Fundamentals sells at the next open after the close that decides it
        return laid with
        {
            OwnEnd = (trade.AtTheNextOpen ? trade.FiredOn ?? trade.Ended : trade.Ended) is { } on && (trade.RestSale ?? trade.Sale) is { } own && laid.Bars.IndexOf(on) is >= 0 and var bar ? (bar, Statistic.FromPrice(own)) : null,
            Book = new BookEnds(Statistic.FromPrice(stopAfterHalf), trade.AtTheNextOpen),
            From = sum,
        };
    }

    static LaidTrade? OfTrade(PaperTrade trade, double stop, PlanSale sale, int cap, IReadOnlyList<SweepBar> stored, bool atTheNewest, Func<double, double> result)
    {
        var bars = PlanBars.Of(stored);
        var at = bars.IndexOf(trade.Bought);

        if (at < 0)
        {
            return null;
        }

        var traded = bars.AsTradedOn(atTheNewest ? bars.Sessions.Length - 1 : at);
        var buy = Statistic.FromPrice(trade.Buy);

        return new LaidTrade(bars, traded, HighsOf(stored, bars, traded), at, buy, Math.Abs(traded.Opens[at] - buy) < SamePrice, stop, sale, cap, [], result, stored);
    }

    // Each session's high at the prices its close traded at.
    static double[] HighsOf(IReadOnlyList<SweepBar> stored, PlanBars bars, PlanBars traded) =>
        [.. stored.Select((bar, at) => bars.Closes[at] > 0 ? Statistic.FromPrice(bar.High) * traded.Closes[at] / bars.Closes[at] : double.NaN)];

    // The trade selling at its take-profit during the day.
    // see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
    public TakeProfitEnd? AtItsTakeProfit() =>
        DuringTheDay.Walk(Traded.Opens, Highs, Traded.Lows, Traded.Closes, Bought, Buy, AtTheOpen, Stop, Sale, Cap, Rsi, OwnEnd, Book) is { } end
            ? Ended(end.Ended, end.SoldOn, end.Sold, end.End, end.InTheDay, end.HeldBoth)
            : null;

    // The trade at a way its stop and a trailing price sell, its typical move the one known at each close, at the prices it traded at.
    // see: A stop sold at during the day fills at its level or at an open under it, and a trailing price rises only from the sessions before the day
    public StopOutcome? At(StopSetting setting, StopMarket market, double? beta)
    {
        var moves = setting.Trail?.Width is TrailWidth.Moves or TrailWidth.Widened ? SweepWindows.Wilder(Stored, SweepWindows.WindowStarts(Stored)).Atr : null;
        var readings = new TrailReadings(
            bar => moves is not null && bar >= 0 && bar < moves.Length && Bars.Closes[bar] > 0 ? moves[bar] * Traded.Closes[bar] / Bars.Closes[bar] : double.NaN,
            bar => bar > 0 ? market.RoughAfter(Bars.Sessions[bar - 1]) : null,
            beta);

        return StopsDuringTheDay.Walk(Traded.Opens, Highs, Traded.Lows, Traded.Closes, Bought, Buy, AtTheOpen, Stop, Sale, Cap, setting, readings, Rsi, OwnEnd, Book, From);
    }

    public TakeProfitEnd? Ended(StopOutcome? outcome) =>
        outcome is { } end ? Ended(end.Ended, end.SoldOn, end.Sold, end.End, end.InTheDay, end.HeldBoth) : null;

    TakeProfitEnd Ended(int ended, int soldOn, double sold, string end, bool inTheDay, bool heldBoth) =>
        new(Bars.Sessions[ended], Bars.Sessions[soldOn], Result(sold), Statistic.ToPrice(sold), end, inTheDay, heldBoth);
}
