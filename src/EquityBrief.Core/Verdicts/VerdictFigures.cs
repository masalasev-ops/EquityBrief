using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Verdicts;

// One week of an account or a fund: the week's last session held, its value at that session's close, its result against the
// week before, and the week's Treasury bill as a rate for the week, none where the store holds no bill in that week.
public sealed record VerdictWeek(DateOnly Session, decimal Value, double Result, double? Bill);

// The worst fall from a high, read on each session's close: how far it fell as a share of the high, the session of the high
// and of the low, the first session after the low whose close stood at the high again, none where none has, and the weeks
// from the low to that session or, where it is not back, to the last session read.
public sealed record VerdictFall(double Fall, DateOnly High, DateOnly Low, DateOnly? Back, int Weeks);

// What the sums work out of one series of closes: its weeks, and once enough weeks stand its Sharpe ratio against Treasury
// bills and its worst fall from a high, none for either where too few weeks stand or nothing can be read.
public sealed record VerdictFigures(IReadOnlyList<VerdictWeek> Weeks, double? Sharpe, VerdictFall? Fall);

// The arithmetic of the verdict sums over an account's or a fund's value at each session's close.
// see: Sharpe is read off an account's weekly results above the week's Treasury bill
// see: Treasury bills are the three-month par yield the Treasury publishes, read a year a request into a table of their own
public static class VerdictArithmetic
{
    // Section 17's row "The live line's wait": the weeks of results an account holds before its Sharpe ratio and its worst
    // fall are drawn.
    public const int LiveLineWait = 26;

    public const int WeeksAYear = 52;

    // The Monday of the week a session falls in, which names the week: weeks run Monday to Sunday.
    public static DateOnly WeekOf(DateOnly session) => session.AddDays(-(((int)session.DayOfWeek + 6) % 7));

    // Each week's value at its last session's close and its result against the week before, the first week's against the
    // value the series stood at before its first session; a value of nothing before a week reads the week as no change.
    public static IReadOnlyList<VerdictWeek> Weekly(IReadOnlyList<(DateOnly Session, decimal Value)> values, decimal start, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        var weeks = new List<VerdictWeek>();
        var before = start;

        for (var at = 0; at < values.Count; at++)
        {
            if (at + 1 < values.Count && WeekOf(values[at + 1].Session) == WeekOf(values[at].Session))
            {
                continue;
            }

            var (session, value) = values[at];

            weeks.Add(new VerdictWeek(session, value, before > 0m ? Statistic.FromRatio((value / before) - 1m) : 0.0, BillFor(session, bills)));
            before = value;
        }

        return weeks;
    }

    // The bill for the week ending on a session: the three-month yield, in per cent a year, on the week's last session that
    // holds one, over 100 and over 52; none where no session of the week holds one. The bills are in session order.
    public static double? BillFor(DateOnly session, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills) =>
        BillRead(session, bills) is { } bill ? bill.ThreeMonth / 100.0 / WeeksAYear : null;

    // The bill the week ending on a session is read off: the week's last session to that one holding a three-month yield, with
    // the yield; none where no session of the week holds one.
    public static (DateOnly Session, double ThreeMonth)? BillRead(DateOnly session, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        var (low, high) = (0, bills.Count - 1);
        var found = -1;

        while (low <= high)
        {
            var middle = low + ((high - low) / 2);

            if (bills[middle].Session <= session)
            {
                found = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return found >= 0 && bills[found].Session >= WeekOf(session) ? bills[found] : null;
    }

    // The Sharpe ratio: each week's result less its bill, their mean over their standard deviation across the weeks less one,
    // times the square root of 52. None under two weeks, where a week holds no bill, or where the results never differ.
    public static double? Sharpe(IReadOnlyList<VerdictWeek> weeks)
    {
        if (weeks.Count < 2 || weeks.Any(week => week.Bill is null))
        {
            return null;
        }

        double[] above = [.. weeks.Select(week => week.Result - week.Bill!.Value)];
        var mean = above.Average();
        var variance = above.Sum(one => (one - mean) * (one - mean)) / (above.Length - 1);

        return variance > 0 ? mean / Math.Sqrt(variance) * Math.Sqrt(WeeksAYear) : null;
    }

    // The worst fall from a high read on each session's close, the first of two equal falls; none where the values never
    // fall below a high.
    public static VerdictFall? WorstFall(IReadOnlyList<(DateOnly Session, decimal Value)> values)
    {
        var (high, worst, worstHigh, worstLow) = (0, 0m, -1, -1);

        for (var at = 0; at < values.Count; at++)
        {
            if (values[at].Value > values[high].Value)
            {
                high = at;
            }

            var fall = values[high].Value > 0m ? (values[high].Value - values[at].Value) / values[high].Value : 0m;

            if (fall > worst)
            {
                (worst, worstHigh, worstLow) = (fall, high, at);
            }
        }

        if (worstLow < 0)
        {
            return null;
        }

        var peak = values[worstHigh].Value;
        DateOnly? back = null;

        for (var at = worstLow + 1; at < values.Count && back is null; at++)
        {
            if (values[at].Value >= peak)
            {
                back = values[at].Session;
            }
        }

        var low = values[worstLow].Session;

        return new VerdictFall(Statistic.FromRatio(worst), values[worstHigh].Session, low, back, WeeksBetween(low, back ?? values[^1].Session));
    }

    // The weeks between two sessions: the days between them over seven, to the nearest whole week, a half week rounded up.
    public static int WeeksBetween(DateOnly from, DateOnly to) => (int)Math.Round((to.DayNumber - from.DayNumber) / 7.0, MidpointRounding.AwayFromZero);

    // A series' figures: its weeks always, and its Sharpe ratio and worst fall once it holds the weeks given.
    public static VerdictFigures Of(IReadOnlyList<(DateOnly Session, decimal Value)> values, decimal start, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills, int wait = 0)
    {
        var weeks = Weekly(values, start, bills);

        return weeks.Count < wait ? new VerdictFigures(weeks, null, null) : new VerdictFigures(weeks, Sharpe(weeks), WorstFall(values));
    }
}
