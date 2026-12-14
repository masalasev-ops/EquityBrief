using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// The trades the tester's walks leave out because the paper accounts would refuse them: one whose stop sits under half a
// typical day below the price its order waits at or the price it pays, and one that opens at or under its stop, each read by
// the accounts' own function. A trade left out holds no result and no session of its stock's, so a walk spends its place on the
// night's list, moves no listing beneath it up and leaves the stock free for the rule's later listings.
// see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
public static class RefusedTrades
{
    // How a walk names the end of a trade it left out.
    public const string End = "left out";

    // A buy at the next open, its stop read against the open it pays; a stop, a typical day or an open that is not known refuses
    // nothing, as it refuses nothing in an account.
    // see: An account reads a stop for being too close from the price it pays, and an order waiting at a price is also read from that price before it is placed
    public static bool AtTheOpen(double stop, double typical, double? open) =>
        double.IsFinite(stop)
        && open is { } bought
        && double.IsFinite(bought)
        && (TooClose(bought, stop, typical) || OrderGates.OpenedUnderItsStop(Statistic.ToPrice(bought), Statistic.ToPrice(stop)));

    public static bool AtTheOpen(SweepSeries one, FamilyListing listing) =>
        AtTheOpen(listing.Stop, listing.Move, OpenFills.OpenAfter(one, listing.Bar));

    // A buy a plan places: where it waits at a level its stop placed from that level, and every buy's placed from the price it
    // fills at. The sessions the stock waited on the order before it was refused, nought for one never placed or refused at the
    // next open; none where the accounts would take it, or where the plan itself buys nothing.
    public static int? Waited(PlanOrder order, double close, double listedStop, ReadOnlySpan<double> opens, ReadOnlySpan<double> lows, ReadOnlySpan<double> closes, int pick)
    {
        if (order.PlacesNoPrice() || !double.IsFinite(close))
        {
            return null;
        }

        decimal? listed = double.IsFinite(listedStop) ? Statistic.ToPrice(listedStop) : null;

        if (order.Level is { } level && Statistic.ToPrice(level) is var price && OrderGates.StopTooClose(price, OrderGates.StopFromTheBuy(order, price, listed), order.TypicalDay))
        {
            return 0;
        }

        if (FillOf(order, opens, lows, closes, pick) is not { } filled || (order.Range is null && order.LevelFloor is { } floor && filled.Price < floor))
        {
            return null;
        }

        var placed = PlanPoints.StopOf(order.Stop, filled.Price, order.RuleStop, order.ZoneStop, order.TypicalDay);

        return placed is { } stop && double.IsFinite(stop)
            && (TooClose(filled.Price, stop, order.TypicalDay) || OrderGates.OpenedUnderItsStop(Statistic.ToPrice(filled.Price), Statistic.ToPrice(stop)))
            ? Math.Max(0, filled.Bar - pick - 1)
            : null;
    }

    public static bool TooClose(double buy, double stop, double typical) =>
        double.IsFinite(buy) && double.IsFinite(stop) && OrderGates.StopTooClose(Statistic.ToPrice(buy), Statistic.ToPrice(stop), typical);

    // Where the plan's walk fills an order, the stop aside: in its range, after its first pullback or at its level.
    static WaitFill? FillOf(PlanOrder order, ReadOnlySpan<double> opens, ReadOnlySpan<double> lows, ReadOnlySpan<double> closes, int pick) =>
        order.Range is { } range ? BuyRanges.FillOf(opens, lows, pick, range).Fill
        : order.Entry == PlanPoints.FirstPullback ? PlanPoints.PullbackFillOf(closes, opens, pick, order.Window)
        : PlanPoints.FillOf(opens, lows, pick, order.Level, order.Window);
}
