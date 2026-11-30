using System.Globalization;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Loop;

// How a plan's trades end, as shares of every trade: reaching the take-profit, or the plan's own exit where it sets no
// take-profit price; running out of time; and the stop.
public sealed record PlanChance(double Take, double Time, double Stop);

// The past setups like a pick walked under its plan: how many were walked, how many took profit or sold by the plan's own exit,
// ran out of time and were stopped, and their mean result per $1 risked after costs.
public sealed record PastOdds(int Cases, int Took, int Timed, int Stopped, double? Mean)
{
    public PlanChance Chance => new(Took, Timed, Stopped);
}

// How a plan tends to end, out of 10 trades with it: the past setups like a pick walked under its exact plan, and the same
// plan were prices to move at random; one sentence comparing the two, how long a move of the take-profit's size usually
// takes the stock, and what the past setups made per $1 risked after costs.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public static class PlanOdds
{
    // The most past setups walked and the fewest the past bar is drawn from, as the reviewer matches them.
    public static int Nearest => Reviewer.Nearest;

    public static int Fewest => Reviewer.Fewest;

    // The width of a cell of the random walk's grid, in typical daily moves, before it is fitted to the stop and the take-profit.
    public const double GridStep = 0.05;

    // How far above the buy the grid reaches, in typical daily moves a square root of the days, where no take-profit stops it.
    public const double OpenTop = 8;

    // The trading days a week holds.
    public const int WeekDays = 5;

    public const string Heading = "Out of 10 trades with this plan";

    public const string PastLabel = "Past setups like this one";

    public const string RandomLabel = "If prices moved at random";

    public const string TooFew = "Too few past setups like this one to count";

    public const string MoreOften = "Past setups like it reached the take-profit more often than chance.";

    public const string NoBetter = "Past setups like it did no better than chance.";

    // The standard normal's distribution, from the complementary error function to within about one part in ten million.
    public static double Normal(double x) => 0.5 * Erfc(-x / Math.Sqrt(2));

    static double Erfc(double z)
    {
        var t = 1 / (1 + (0.5 * Math.Abs(z)));
        double[] terms = [-1.26551223, 1.00002368, 0.37409196, 0.09678418, -0.18628806, 0.27886807, -1.13520398, 1.48851587, -0.82215223, 0.17087277];
        var series = 0.0;

        for (var at = terms.Length - 1; at >= 0; at--)
        {
            series = terms[at] + (t * series);
        }

        var tail = t * Math.Exp((-z * z) + series);

        return z >= 0 ? tail : 2 - tail;
    }

    // How the plan ends were each day's close to move from the last by a normal step the size of the stock's typical daily move,
    // with no drift: the price followed in typical moves from the buy, the stop a close at or under its distance below, the
    // take-profit a close at or over its distance above, and the time limit the days given. The first day is worked exactly
    // from the buy; each day after from a grid of cells between the two, each cell's share moved as one point at its centre.
    // None where the stop sets no distance, no day is given or a take-profit sets none.
    public static PlanChance? Random(double stopMoves, double? takeMoves, int days)
    {
        if (!(stopMoves > 0) || days <= 0 || takeMoves is { } bad && !(bad > 0))
        {
            return null;
        }

        var low = -stopMoves;
        var high = takeMoves ?? OpenTop * Math.Sqrt(days);
        var cells = Math.Max(1, (int)Math.Round((high - low) / GridStep));
        var step = (high - low) / cells;
        var shares = new double[cells];
        double take = 0, stop = 0;

        // The first day from the buy, exactly.
        stop += Normal(low);
        take += takeMoves is null ? 0 : 1 - Normal(high);

        for (var cell = 0; cell < cells; cell++)
        {
            shares[cell] = Normal(low + ((cell + 1) * step)) - Normal(low + (cell * step));
        }

        // The steps from one cell's centre into each other cell, by how many cells apart they stand.
        var into = new double[(2 * cells) + 1];

        for (var apart = -cells; apart <= cells; apart++)
        {
            into[apart + cells] = Normal((apart + 0.5) * step) - Normal((apart - 0.5) * step);
        }

        for (var day = 2; day <= days; day++)
        {
            var next = new double[cells];

            for (var from = 0; from < cells; from++)
            {
                var share = shares[from];

                if (share <= 0)
                {
                    continue;
                }

                var centre = low + ((from + 0.5) * step);

                stop += share * Normal(low - centre);
                take += takeMoves is null ? 0 : share * (1 - Normal(high - centre));

                for (var to = 0; to < cells; to++)
                {
                    next[to] += share * into[to - from + cells];
                }
            }

            shares = next;
        }

        return new PlanChance(take, shares.Sum(), stop);
    }

    // Shares as whole trades out of 10, the largest remainders rounded up so the three come to 10, a tie to the earlier piece.
    public static (int Take, int Time, int Stop) OutOfTen(PlanChance chance)
    {
        var whole = chance.Take + chance.Time + chance.Stop;

        if (!(whole > 0))
        {
            return (0, 0, 0);
        }

        double[] tenths = [chance.Take / whole * 10, chance.Time / whole * 10, chance.Stop / whole * 10];
        var counts = tenths.Select(one => (int)Math.Floor(one)).ToArray();

        foreach (var at in Enumerable.Range(0, 3).OrderByDescending(at => tenths[at] - counts[at]).ThenBy(at => at).Take(10 - counts.Sum()))
        {
            counts[at]++;
        }

        return (counts[0], counts[1], counts[2]);
    }

    // How the past setups like a pick ended under its plan, as shares of those walked.
    public static PlanChance Of(int take, int time, int stop) => new(take, time, stop);

    // The past setups walked under a card's plan tallied: those sold at the take-profit or by the plan's own exit, those out of
    // time and those stopped, and their mean result per $1 risked after costs, none where none was walked.
    public static PastOdds Tally(IEnumerable<(string End, double Result)> walked)
    {
        var all = walked.ToArray();

        return new PastOdds(
            all.Length,
            all.Count(one => one.End is PlanPoints.Reached or PlanPoints.Trailed),
            all.Count(one => one.End == PlanPoints.Timed),
            all.Count(one => one.End == PlanPoints.Stopped),
            all.Length == 0 ? null : all.Average(one => one.Result));
    }

    // The trading days a move of so many typical daily moves usually takes, the moves squared, said in whole weeks, at least
    // one; none where no move is given.
    public static int? Weeks(double? moves) =>
        moves is { } distance && distance > 0 ? Math.Max(1, (int)Math.Round(distance * distance / WeekDays, MidpointRounding.AwayFromZero)) : null;

    public static string WeeksLine(int weeks) =>
        string.Create(CultureInfo.InvariantCulture, $"A move of this size usually takes this stock about {weeks} {(weeks == 1 ? "week" : "weeks")}.");

    // Whether the past setups reached the take-profit more often than the same plan at random.
    public static string Compared(PlanChance past, PlanChance random) =>
        Share(past, past.Take) > Share(random, random.Take) ? MoreOften : NoBetter;

    static double Share(PlanChance chance, double part) => chance.Take + chance.Time + chance.Stop is var whole && whole > 0 ? part / whole : 0;

    // What the past setups made per $1 risked after costs, a loss with its sign before the dollar.
    public static string MeanLine(double mean) =>
        string.Create(CultureInfo.InvariantCulture, $"On average, setups like it made {(mean < 0 ? "-" : string.Empty)}${Math.Abs(mean):0.00} per $1 risked after costs.");

    // A price's distance from the buy, as a percentage and in the stock's typical daily moves, down for a stop and up for a
    // take-profit; none where the buy is not a price.
    public static string? DistanceWords(decimal buy, decimal price, double? typicalMove)
    {
        if (buy <= 0)
        {
            return null;
        }

        var gap = Math.Abs(Statistic.FromPrice(price - buy));
        var percent = gap / Statistic.FromPrice(buy) * 100;
        var way = price < buy ? "down" : "up";
        double? moves = typicalMove is { } move && move > 0 ? gap / move : null;

        return moves is { } count
            ? string.Create(CultureInfo.InvariantCulture, $"{percent:0.0}% {way}, {count:0.#} {(Math.Round(count, 1) == 1 ? "typical day's move" : "typical days' moves")}")
            : string.Create(CultureInfo.InvariantCulture, $"{percent:0.0}% {way}");
    }
}
