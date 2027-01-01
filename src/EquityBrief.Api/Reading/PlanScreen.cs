using EquityBrief.Core.Bars;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Web.Marks;
using static EquityBrief.Core.Paper.PlannedTrades;

namespace EquityBrief.Api.Reading;

// A live rule's trade under a plan that buys at a price as the S&P 400's and 600's trade tables, the chart page's brief and
// the waiting orders draw it, over the core's one reading of the plan.
// see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
public static class PlanScreen
{
    // An S&P 400's or 600's trades with each family's whose live rule trades a plan drawn from that rule's own trades from the
    // night of its first planned trade, the page list's next-open trades of the family from then left out, and the dip's
    // alike.
    public static IReadOnlyList<IndexTradeRow> IndexRows(IReadOnlyList<IndexTradeRow> rows, IReadOnlyList<PlannedTradeRow> planned)
    {
        PlannedTradeRow[] buying = [.. LiveBuying(planned)];
        var from = buying.GroupBy(row => row.Family, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Min(row => row.Listed), StringComparer.Ordinal);

        return
        [
            .. rows.Where(row => !(from.TryGetValue(row.Family, out var start) && row.Listed >= start)),
            .. buying.Select(IndexRow),
        ];
    }

    // A held trade on the chart page's brief as its plan made it, where a live rule's plan buying at a price bought it: its
    // fill, the stop it stands at and how far it trails, and the price it takes profit at next.
    public static BriefHeld Held(BriefHeld held, string ticker, IReadOnlyList<PlannedTradeRow> planned) =>
        LiveBuying(planned).FirstOrDefault(row => row.Family == held.Family && row.Ticker == ticker && row.Listed == held.Listed) is { Fill: not null } row
            ? held with { Planned = true, PlanStop = StopNow(row), PlanTrail = TrailOf(row), PlanTarget = TakeProfitNow(row), PartSold = row.EndedOn is null && row.Parts.Sold.Count > 0 }
            : held;

    // The short-term dip's trades alone with its plan's, and the swing families' alone with theirs, for a page reading one
    // list and not the other.
    public static IReadOnlyList<IndexTradeRow> DipRows(IReadOnlyList<IndexTradeRow> dips, IReadOnlyList<PlannedTradeRow> planned) =>
        IndexRows(dips, [.. planned.Where(row => row.Family == Core.Families.DipRule.Name)]);

    public static IReadOnlyList<IndexTradeRow> SwingRows(IReadOnlyList<IndexTradeRow> trades, IReadOnlyList<PlannedTradeRow> planned) =>
        IndexRows(trades, [.. planned.Where(row => row.Family != Core.Families.DipRule.Name)]);

    static IndexTradeRow IndexRow(PlannedTradeRow row)
    {
        var stop = StopOf(row) ?? row.Stop ?? row.Entry;

        return new IndexTradeRow(
            row.Index,
            row.Family,
            row.Ticker,
            row.Listed,
            row.Place,
            row.Fill ?? Price(row) ?? row.Entry,
            stop,
            TakeProfitOf(row),
            TrailOf(row),
            row.Cap,
            row.Fill is not null ? row.EndedOn : null,
            row.Fill is not null ? row.Result : null,
            null,
            row.Fill,
            row.Fill is not null ? null : Unfilled(row) ? PlanOrderWords.NotFilledOf(row) : WaitingWords(row),
            null,
            row.Fill is not null ? row.Sale : null)
        {
            UnderPlan = true,
            FilledOn = row.FilledOn,
        };
    }

    // On the operator's answers of 2026-11-16 the live rules' orders placed on the night drawn that buy at a price, by family
    // and stock, of which the pages count those waiting for a lower price among tonight's picks bought only on a dip.
    public static IReadOnlyDictionary<(string Family, string Ticker), PlannedTradeRow> PlacedTonight(IReadOnlyList<PlannedTradeRow> planned, DateOnly night) =>
        LiveBuying(planned).Where(row => row.Listed == night).GroupBy(row => (row.Family, row.Ticker)).ToDictionary(group => group.Key, group => group.First());

    // The orders from nights before the one drawn still waiting for their price, each with its price and its last session,
    // in the order they were listed, which Home and Tonight draw as a group of their own. Whether an order still
    // waits is the account's answer read from the one read of each order's state: waiting, or not recorded yet while the night
    // writes; a stock bought leaves the list and stands in the group of the day's buys.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
    public static IReadOnlyList<WaitingOrderView> StillWaiting(IReadOnlyList<PlannedTradeRow> planned, DateOnly night, OrderStatusBook statuses) =>
    [
        .. LiveBuying(planned)
            .Where(row => row.Listed < night && !row.Order.PlacesNoPrice())
            .Select(row => (Row: row, Status: statuses.OfFamily(row.Family, row.Ticker, row.Listed)))
            .Where(one => one.Status is { StillToBuy: true })
            .OrderBy(one => one.Row.Listed)
            .ThenBy(one => one.Row.Place)
            .Select(one => Viewed(one.Row, one.Status)),
    ];

    // The live rules' orders from earlier nights the account bought on the latest trading day, the night drawn, each with what
    // it paid, its shares and the exits set on the trade, in the order they were listed. One it sold on a later day is drawn as
    // that night held it, open.
    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
    public static IReadOnlyList<WaitingOrderView> BoughtOn(IReadOnlyList<PlannedTradeRow> planned, DateOnly night, OrderStatusBook statuses) =>
    [
        .. LiveBuying(planned)
            .Where(row => row.Listed < night)
            .Select(row => (Row: row, Status: statuses.OfFamily(row.Family, row.Ticker, row.Listed)?.AsThatDayLeftIt()))
            .Where(one => one.Status is { Kind: OrderStatus.Bought or OrderStatus.Sold } bought && bought.BoughtOn == night)
            .OrderBy(one => one.Row.Listed)
            .ThenBy(one => one.Row.Place)
            .Select(one => Viewed(one.Row, one.Status) with
            {
                Bought = one.Status!.Words,
                Paid = one.Status.Paid,
            }),
    ];

    // The live rules' orders from earlier nights that reached their price on the latest trading day, the night drawn, and that
    // their account did not buy, in the order they were listed.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    public static IReadOnlyList<WaitingOrderView> ReachedOn(IReadOnlyList<PlannedTradeRow> planned, DateOnly night, OrderStatusBook statuses) =>
    [
        .. LiveBuying(planned)
            .Where(row => row.Listed < night)
            .Select(row => (Row: row, Status: statuses.OfFamily(row.Family, row.Ticker, row.Listed)))
            .Where(one => one.Status is { Kind: OrderStatus.NotBought, ReachedOn: { } reached } && reached == night)
            .OrderBy(one => one.Row.Listed)
            .ThenBy(one => one.Row.Place)
            .Select(one => Viewed(one.Row, one.Status)),
    ];

    // From the operator's answers of 2026-11-16 the stop and the sale its card draws, as a pick's card works them; its price, its
    // last day and a bought trade's stop the night's record holds for it.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    static WaitingOrderView Viewed(PlannedTradeRow row, OrderStatus? status) =>
        new(row.Family, row.Ticker, row.Listed, status?.Price ?? Price(row), status?.LastDay ?? LastDay(row.Listed, row.Order.Window))
        {
            Stop = status is { Kind: OrderStatus.Bought or OrderStatus.Sold, Stop: { } held } ? held : CardScreen.PlanOf(row.Order).Stop,
            Sale = CardScreen.PlanOf(row.Order).Sale,
            Typical = row.Order.TypicalDay,
            Range = row.Order.Range,
            Status = status,
        };

    // A waiting card's fill odds as of a night: its distance above its buy price in the typical daily move its plan was placed
    // with, the trading days it has left after the night, and the cell of its rule's past orders on the index matching both. An
    // order that buys at an open in its range, a book's or a price strategy's, holds none. A rule holding no cell at all where the
    // old results are taken off has none yet, and one whose cell is missing has too few.
    public static WaitingOrderView WithOdds(WaitingOrderView order, DateOnly night, IReadOnlyDictionary<string, IReadOnlyList<FillOddsCell>> odds)
    {
        if (order.Bought is not null || order.Ranged || order.Price is not { } price || order.LastClose is not { } close)
        {
            return order;
        }

        var left = DaysLeft(night, order.LastDay);
        var cell = order.Typical is { } typical && typical > 0 && odds.TryGetValue(order.Family, out var cells)
            ? FillOdds.CellOf(cells, OrderChanges.MovesAbove(close, price, typical), left)
            : null;

        return order with { Odds = FillOdds.Line(close, price, left, cell, OldResults.WaitsByHand() && !odds.ContainsKey(order.Family) ? FillOdds.NoneYet : FillOdds.TooFew) };
    }

    // The trading sessions after a night up to an order's last day.
    public static int DaysLeft(DateOnly night, DateOnly last)
    {
        var left = 0;

        for (var day = night.AddDays(1); day <= last; day = day.AddDays(1))
        {
            left += ExchangeClosures.IsSession(day) ? 1 : 0;
        }

        return left;
    }
}
