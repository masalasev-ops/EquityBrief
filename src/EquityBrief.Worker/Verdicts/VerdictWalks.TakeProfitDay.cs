using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Verdicts;

// A half of a rule's long test at one take-profit level: the multiple of the risk it takes profit at, none where its plan
// names none; whether it is the level the rule trades; the picks or months it is over; its figure selling after a close, which
// the level the rule trades alone holds, and selling during the day; and how many of its trades sold any part during a day and
// how many ended on a day whose range held both the stop and the take-profit.
public sealed record DayLevel(double? Multiple, bool Running, int Counted, double? Close, double? Day, int InTheDay, int HeldBoth);

// A half walked again selling at the take-profit during the day, the level its rule trades first, with the trades its walk left
// out because the accounts would refuse them and the picks whose plan did not walk again as the test walked it, which are in
// neither figure.
public sealed record DayHalf(IReadOnlyList<DayLevel> Levels, int? LeftOut, int Unread);

// One pick walked again at each level: its edge as the test made it, and each level's edge selling during the day with whether any
// part sold during a day and whether it ended on a day holding both; none at a level whose trade has not ended.
public sealed record DayRead(double? Close, IReadOnlyList<DayEdge?> Levels)
{
    // The same pick walked from the same fill at each way a stop and a trailing price sell, once the market they read is given.
    public Func<StopMarket, StopRead>? Stops { get; init; }
}

public sealed record DayEdge(double? Edge, bool InTheDay, bool HeldBoth);

// The long test's walks read again selling at the take-profit during the day. Each pick is bought where its test bought it, at
// the same stop, with the test's own round trip and benchmark, so the two figures differ by the exits alone.
// see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
public static partial class VerdictWalks
{
    // The levels a plan is walked at: the multiple it takes profit at, then the test's other multiples; a plan taking profit in
    // three parts, whose levels are fixed, and one with no take-profit of its own at the sale it has alone.
    public static IReadOnlyList<double?> LevelsOf(PlanCombination plan) =>
        plan.TakeProfit is { } traded && !plan.Thirds ? [traded, .. TakeProfit.Multiples.Where(multiple => multiple != traded).Cast<double?>()] : [plan.TakeProfit];

    // A pick the test walked, from its fill: none where its plan's sale, walked as the test walks it, does not end on the session
    // the test ended it.
    static DayRead? DayOf(PlanOrder order, IReadOnlyList<double?> levels, SweepSeries one, int listed, (double[] Opens, double[] Highs, double[] Lows, double[] Closes) prices, (int Bar, double Price, double Stop, int Ended) pick, double risk, double result, double? benchmark)
    {
        var (opens, highs, lows, closes) = prices;
        double[] Rsi() => order.RsiAbove is null ? [] : PlanPoints.RsiOf(closes);
        var rsi = Rsi();

        if (!(risk > 0) || PlanPoints.Walk(closes, opens, pick.Bar, pick.Price, pick.Stop, order.SaleFrom(pick.Price, pick.Stop), order.Cap, rsi) is not { } outcome
            || pick.Bar + outcome.Sessions != pick.Ended)
        {
            return null;
        }

        var trip = ((outcome.Sold - pick.Price) / risk) - result;

        double? EdgeOf(double made) => benchmark is { } alternative && !PlanPoints.NoResult(made, made - alternative) ? made - alternative : null;

        return new DayRead(EdgeOf(result), [.. levels.Select(level =>
            DuringTheDay.Walk(opens, highs, lows, closes, pick.Bar, pick.Price, pick.Price == opens[pick.Bar], pick.Stop, (order with { TakeProfit = level }).SaleFrom(pick.Price, pick.Stop), order.Cap, rsi) is { } day
                ? new DayEdge(EdgeOf(((day.Sold - pick.Price) / risk) - trip), day.InTheDay, day.HeldBoth)
                : null)])
        {
            Stops = market =>
            {
                var read = Rsi();
                var sale = order.SaleFrom(pick.Price, pick.Stop);

                return StopsOf(
                    (setting, readings) => StopsDuringTheDay.Walk(opens, highs, lows, closes, pick.Bar, pick.Price, pick.Price == opens[pick.Bar], pick.Stop, sale, order.Cap, setting, readings, read),
                    ReadingsOf(one, listed, market), pick.Price, risk, trip, EdgeOf);
            },
        };
    }

    // A half's levels over the picks its record box counts, each with the edge its test made and its own walk again. From 2019 a
    // pick with no edge counts as nothing, as that box counts it; over the long history it counts in neither figure.
    public static DayHalf DaysOver(IReadOnlyList<double?> levels, IReadOnlyList<(double? Edge, DayRead? Read)> counted, bool asNothing, int? leftOut)
    {
        var read = counted.Where(pick => pick.Read is not null).Select(pick => pick.Read!).ToArray();
        var unfilled = asNothing ? counted.Count(pick => pick.Read is null && pick.Edge is null) : 0;

        (double? Mean, int Over) Mean(IEnumerable<double?> edges)
        {
            double?[] over = asNothing ? [.. edges, .. Enumerable.Repeat<double?>(null, unfilled)] : [.. edges.Where(edge => edge is not null)];

            return (MeanEdge(over), over.Length);
        }

        return new DayHalf(
            [.. levels.Select((level, at) =>
            {
                var ended = read.Select(pick => pick.Levels[at]).OfType<DayEdge>().ToArray();
                var (day, over) = Mean(ended.Select(pick => pick.Edge));

                return new DayLevel(level, at == 0, over, at == 0 ? Mean(read.Select(pick => pick.Close)).Mean : null, day, ended.Count(pick => pick.InTheDay), ended.Count(pick => pick.HeldBoth));
            })],
            leftOut,
            counted.Count - read.Length - (asNothing ? unfilled : counted.Count(pick => pick.Read is null && pick.Edge is null)));
    }

    // A book's months at each multiple its exit could take profit at, its exit otherwise the one it trades, each level's points a
    // month over each span of years its record is read over; its walk leaves out no trade, since a book buys on no stop it is
    // refused by.
    public static IReadOnlyList<DayHalf> BookDays(LoopRead read, HeavyweightTape tape, LiveBookWalk walk, BookExit exit, IReadOnlyList<(int Opens, double? Edge)> traded, params (int From, int Through)[] spans)
    {
        double[] levels = [exit.Multiple, .. TakeProfit.Multiples.Where(multiple => multiple != exit.Multiple)];
        var walked = levels.Select(multiple =>
        {
            var day = new DayExits(tape, exit.Half);

            return (Multiple: multiple, walk((exit.Moves, multiple), exit.Half, exit.Placing, day).Months, Day: day);
        }).ToArray();

        return
        [
            .. spans.Select(span => new DayHalf(
                [.. walked.Select((level, at) =>
                {
                    var record = WalkForwardTester.BookRecord(read, level.Months, span.From, span.Through);
                    var (inTheDay, heldBoth) = level.Day.Between(session => read.Calendar[session].Year is var year && year >= span.From && year <= span.Through);

                    return new DayLevel(level.Multiple, at == 0, record.Months, at == 0 ? WalkForwardTester.BookRecord(read, traded, span.From, span.Through).Points : null, record.Points, inTheDay, heldBoth);
                })],
                null,
                0)),
        ];
    }
}
