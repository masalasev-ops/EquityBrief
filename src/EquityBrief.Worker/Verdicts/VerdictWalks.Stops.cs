using System.Collections.Concurrent;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Verdicts;

// What a trailing price reads of the market: an index's own series, which a stock's beta is read against over a year of daily
// returns as the setup ledger reads it, and the VIX's closes by their session.
public sealed class StopMarket(IReadOnlyList<(DateOnly Session, double Close)> index, IReadOnlyDictionary<DateOnly, double> vix)
{
    // Whether the session after the one given is a rough day, none where the store holds no VIX close for the one given.
    public bool? RoughAfter(DateOnly session) => vix.TryGetValue(session, out var close) ? close >= StopSettings.RoughVix : null;

    public double? BetaOf(IReadOnlyList<SweepBar> bars, int bar) =>
        FactorReadings.Beta(bars, bar, index, FactorReadings.YearBars - 1) is { } beta && double.IsFinite(beta) ? beta : null;

    // Of the sessions given, in order, how many follow one the store holds no VIX close for.
    public int CalmUnread(IReadOnlyList<DateOnly> sessions) => Enumerable.Range(1, Math.Max(0, sessions.Count - 1)).Count(at => !vix.ContainsKey(sessions[at - 1]));
}

// One pick walked again at each setting: its edge with whether any part sold during a day, whether it ended on a day holding both
// and whether it held a session read as calm for want of a VIX close, none at a setting its trade has not ended at; and whether a
// beta was read for its night.
public sealed record StopRead(IReadOnlyList<StopEdge?> Settings, bool HoldsBeta);

public sealed record StopEdge(double? Edge, bool InTheDay, bool HeldBoth, bool ReadAsCalm);

// The long test's walks read again at each way a stop and a trailing price sell. Each pick is bought where its test bought it, at
// the same stop, with the test's own round trip and benchmark, so two settings' figures differ by the exits alone.
// see: A stop sold at during the day fills at its level or at an open under it, and a trailing price rises only from the sessions before the day
public static partial class VerdictWalks
{
    static IReadOnlyList<StopSetting> RuleStops { get; } = StopSettings.Of(book: false);

    static IReadOnlyList<StopSetting> BookStops { get; } = StopSettings.Of(book: true);

    // A pick walked at each setting from its fill, its edge its sale less the test's own costs and benchmark.
    public static StopRead StopsOf(Func<StopSetting, TrailReadings, StopOutcome?> walk, TrailReadings readings, double fill, double risk, double trip, Func<double, double?> edgeOf) =>
        new(
            [.. RuleStops.Select(setting => walk(setting, readings) is { } end ? new StopEdge(edgeOf(((end.Sold - fill) / risk) - trip), end.InTheDay, end.HeldBoth, end.ReadAsCalm) : null)],
            readings.Beta is not null);

    // What a trailing price reads for a pick of a series listed on a bar: its typical move at each close, and the market's on the
    // session before each.
    public static TrailReadings ReadingsOf(SweepSeries one, int listed, StopMarket market) =>
        new(bar => bar >= 0 && bar < one.Atr.Length ? one.Atr[bar] : double.NaN, bar => bar > 0 ? market.RoughAfter(one.Bars[bar - 1].Session) : null, market.BetaOf(one.Bars, listed));

    // A half's settings over the picks its record box counts, as its take-profit levels are read over them.
    public static StopHalfTest StopsOver(IReadOnlyList<(double? Edge, Func<StopMarket, StopRead>? Walk)> counted, bool asNothing, int? leftOut, IReadOnlyList<DateOnly> sessions, StopMarket market)
    {
        var walks = counted.Where(pick => pick.Walk is not null).Select(pick => pick.Walk!).ToArray();
        var read = new StopRead[walks.Length];
        var unfilled = asNothing ? counted.Count(pick => pick.Walk is null && pick.Edge is null) : 0;

        Parallel.For(0, walks.Length, at => read[at] = walks[at](market));

        return new StopHalfTest(
            [.. RuleStops.Select((setting, at) =>
            {
                var ended = read.Select(pick => pick.Settings[at]).OfType<StopEdge>().ToArray();
                double?[] over = asNothing
                    ? [.. ended.Select(pick => pick.Edge), .. Enumerable.Repeat<double?>(null, unfilled)]
                    : [.. ended.Select(pick => pick.Edge).Where(edge => edge is not null)];

                return new StopLevel(at, setting, over.Length, MeanEdge(over), ended.Count(pick => pick.InTheDay), ended.Count(pick => pick.HeldBoth), ended.Count(pick => pick.ReadAsCalm));
            })],
            leftOut,
            counted.Count - read.Length - (asNothing ? unfilled : counted.Count(pick => pick.Walk is null && pick.Edge is null)),
            market.CalmUnread(sessions),
            read.Count(pick => !pick.HoldsBeta));
    }

    // A book's months at each setting, its stop and take-profit otherwise the ones it trades, each setting's points a month over
    // each span of years its record is read over; the settings walked once for every span.
    public static IReadOnlyList<StopHalfTest> BookStopsOver(LoopRead read, HeavyweightTape tape, LiveBookWalk walk, BookExit exit, StopMarket market, params (int From, int Through)[] spans)
    {
        var betas = new ConcurrentDictionary<(int Name, int Entry), double?>();
        var walked = new StopLevel[BookStops.Count][];

        double? Beta(int name, int entry) => betas.GetOrAdd((name, entry), key =>
            tape.Series is { } laid && laid[key.Name].Value is { } series && Array.BinarySearch(series.SessionAt, key.Entry) is >= 0 and var bar ? market.BetaOf(series.Bars, bar) : null);

        bool? Rough(int session) => session > 0 ? market.RoughAfter(tape.Calendar[session - 1]) : null;

        Func<int, bool> In((int From, int Through) span) => session => tape.Calendar[session].Year is var year && year >= span.From && year <= span.Through;

        Parallel.For(0, BookStops.Count, at =>
        {
            var day = new StopExits(tape, exit.Half, BookStops[at], Beta, Rough);
            var months = walk((exit.Moves, exit.Multiple), exit.Half, exit.Placing, day).Months;

            walked[at] =
            [
                .. spans.Select(span =>
                {
                    var record = WalkForwardTester.BookRecord(read, months, span.From, span.Through);
                    var (inTheDay, heldBoth) = day.Between(In(span));

                    return new StopLevel(at, BookStops[at], record.Months, record.Points, inTheDay, heldBoth, day.ReadAsCalm(In(span)));
                }),
            ];
        });

        return
        [
            .. spans.Select((span, at) => new StopHalfTest(
                [.. walked.Select(levels => levels[at])],
                null,
                0,
                market.CalmUnread([.. tape.Calendar.Where(session => session.Year >= span.From && session.Year <= span.Through)]),
                betas.Count(one => one.Value is null && In(span)(one.Key.Entry)))),
        ];
    }
}
