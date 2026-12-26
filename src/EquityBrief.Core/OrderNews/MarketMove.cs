using EquityBrief.Core.Prices;

namespace EquityBrief.Core.OrderNews;

// How an index's fund moved before a trading morning, off its stored closes: over the last trading day, and over the last five. An
// order's line tells it beside the news, and it is a reason for nothing. Where a close either move counts from is not stored,
// neither is told and the line says the fund's prices could not be read.
// see: Each order's check before the open tells how its index's fund moved, and holds no order for it
public sealed record MarketMove(string Index, DateOnly On)
{
    // The trading days the longer move is told over.
    public const int Days = 5;

    public double? OverADay { get; init; }

    public double? OverFive { get; init; }

    // The first day whose close a morning's moves count from.
    public static DateOnly From(DateOnly day) => OrderNewsDays.Step(day, -1 - Days);

    public static MarketMove Of(string index, DateOnly day, IReadOnlyDictionary<DateOnly, decimal> closes)
    {
        var on = OrderNewsDays.Step(day, -1);

        double? Since(DateOnly before) =>
            closes.TryGetValue(on, out var last) && closes.TryGetValue(before, out var was) && was > 0m && last > 0m ? Statistic.FromPrice(last) / Statistic.FromPrice(was) - 1 : null;

        return Since(OrderNewsDays.Step(on, -1)) is { } one && Since(From(day)) is { } five
            ? new MarketMove(index, on) { OverADay = one, OverFive = five }
            : new MarketMove(index, on);
    }
}
