using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Verdicts;

// One year of a half's record: the picks its mean is over that the year's nights listed, a book's months that opened in it,
// their mean result less the benchmark worked as the half's own mean is, whether the year was better, worse or even, and
// whether the half holds the whole year.
public sealed record VerdictYear(int Year, int Picks, double? Edge, string? Call, bool Complete);

// One side of a half's record split by its index against the average of its 200 closes ending on each pick's night: the
// picks on that side and their mean result less the benchmark, worked as the half's own mean is.
public sealed record VerdictSide(string Side, int Picks, double? Edge);

// A half's record a year at a time and split by its index against its 200-day average on each pick's night, over the picks
// its mean is over, so the year rows and the sides each sum to the half's count and its total.
// see: Each rule's record is drawn a year at a time and split by its index against its 200-day average on the night
public static class VerdictSplits
{
    public const string Better = "better";

    public const string Worse = "worse";

    public const string Even = "even";

    public const string Above = "above";

    public const string Below = "below";

    public const string NoAverage = "no average";

    // The closes the average is over, the breakout's market switch's own.
    public const int Closes = SweepIdeas.SlowAverage;

    // The series an index is read against: the S&P 500's own closes, and for the S&P 400 and 600, whose own closes the store
    // does not hold, their funds'.
    public static string SeriesOf(string index) => index == WalkForwardTester.LargeIndex ? PlanPointTest.Market : FundLine.FundOf(index)!;

    // Each year a pick or month the half's mean is over falls in, in order: its count, its mean, its call, and whether the half
    // holds the year whole, every year of the long test's and each year before the newest year of a half from 2019.
    public static IReadOnlyList<VerdictYear> Years(VerdictHalf half)
    {
        var newest = half.Sessions.Count > 0 ? half.Sessions[^1].Year : (int?)null;

        return
        [
            .. half.Units
                .GroupBy(unit => unit.Listed.Year)
                .OrderBy(year => year.Key)
                .Select(year =>
                {
                    var edge = VerdictWalks.MeanEdge([.. year.Select(unit => unit.Edge)]);

                    return new VerdictYear(year.Key, year.Count(), edge, CallOf(edge), half.Half == VerdictHalf.Long || (newest is { } last && year.Key < last));
                }),
        ];
    }

    public static string? CallOf(double? edge) => edge switch
    {
        null => null,
        > 0 => Better,
        < 0 => Worse,
        _ => Even,
    };

    // How many complete years were better, of how many complete years.
    public static (int Better, int Complete) BetterIn(IReadOnlyList<VerdictYear> years) =>
        (years.Count(year => year.Complete && year.Call == Better), years.Count(year => year.Complete));

    // The three sides, above, below and no average, each with its count and mean, every side drawn even where it holds none.
    public static IReadOnlyList<VerdictSide> Sides(IReadOnlyList<(DateOnly Listed, double? Edge)> units, IReadOnlyList<(DateOnly Session, decimal Close)> closes)
    {
        var sessions = closes.Select(one => one.Session).ToArray();
        var values = closes.Select(one => Statistic.FromPrice(one.Close)).ToArray();
        var sides = units.Select(unit => (Side: SideOf(sessions, values, unit.Listed), unit.Edge)).ToArray();

        return
        [
            .. new[] { Above, Below, NoAverage }.Select(side =>
            {
                double?[] edges = [.. sides.Where(one => one.Side == side).Select(one => one.Edge)];

                return new VerdictSide(side, edges.Length, VerdictWalks.MeanEdge(edges));
            }),
        ];
    }

    // A night's side: above where the series' close that night is above the mean of its 200 closes ending on it, summed back
    // from the night as the switch sums them, and below where it is not; no average where the series holds no close that
    // night or fewer than 200 closes ending on it.
    public static string SideOf(IReadOnlyList<DateOnly> sessions, IReadOnlyList<double> closes, DateOnly night)
    {
        var at = BinarySearch(sessions, night);

        if (at < Closes - 1)
        {
            return NoAverage;
        }

        var sum = 0.0;

        for (var back = 0; back < Closes; back++)
        {
            var close = closes[at - back];

            if (double.IsNaN(close))
            {
                return NoAverage;
            }

            sum += close;
        }

        return closes[at] > sum / Closes ? Above : Below;
    }

    static int BinarySearch(IReadOnlyList<DateOnly> sessions, DateOnly night)
    {
        var (low, high) = (0, sessions.Count - 1);

        while (low <= high)
        {
            var middle = low + ((high - low) / 2);

            if (sessions[middle] == night)
            {
                return middle;
            }

            (low, high) = sessions[middle] < night ? (middle + 1, high) : (low, middle - 1);
        }

        return -1;
    }
}
