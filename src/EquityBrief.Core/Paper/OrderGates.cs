using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// Two gates every account's buy passes. From the night of 2026-12-01 no order is placed whose stop sits less than half a
// typical daily move under the price it buys at, the card saying so; and from the session of 2026-12-02 a buy that opens at or
// under its stop buys nothing. Neither moves a rule's version: each is read where an order is listed and where an account is
// walked, never where a rule picks.
// see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
public static class OrderGates
{
    // The first night whose orders the close stop refuses.
    public static DateOnly TooCloseFrom { get; } = new(2026, 12, 1);

    // The first session a buy at or under its stop buys nothing.
    public static DateOnly OpenedUnderFrom { get; } = new(2026, 12, 2);

    // The least a stop sits under the price an order buys at, in its plan's typical daily moves.
    public const double LeastStopMoves = 0.5;

    public const string TooClose = "Not placed: its stop is too close to its buy price";

    public const string OpenedUnder = "it opened at or under its stop, so it bought nothing";

    // Each gate as a live rule's page names it among what its running revision does, with the night it began.
    public const string TooCloseWords = "From 1 Dec, places no order whose stop is under half a typical day from its buy price";

    public const string OpenedUnderWords = "From 2 Dec, buys nothing that opens at or under its stop";

    // Whether a stop sits less than half a typical daily move under the price an order buys at; never where the stop or the
    // typical move is not known.
    public static bool StopTooClose(decimal buy, decimal? stop, double? typicalDay) =>
        stop is { } floor && typicalDay is { } typical && typical > 0 && Statistic.FromPrice(buy - floor) < LeastStopMoves * typical;

    // Whether a buy's price is at or under the stop it carries.
    public static bool OpenedUnderItsStop(decimal buy, decimal? stop) => stop is { } floor && buy <= floor;

    // The stop a plan's order is read against: the one the plan places from the price the order buys at, as its fill places it,
    // and the stop the listing stored where the plan places none under the buy.
    // see: A trade is sized from the price it buys at and an order from the price it buys at with the stop its plan places from it
    public static decimal? StopFromTheBuy(PlanOrder order, decimal price, decimal? listed) =>
        PlanPoints.StopOf(order.Stop, Statistic.FromPrice(price), order.RuleStop, order.ZoneStop, order.TypicalDay) is { } placed && placed < Statistic.FromPrice(price)
            ? Statistic.ToPrice(placed)
            : listed;
}
