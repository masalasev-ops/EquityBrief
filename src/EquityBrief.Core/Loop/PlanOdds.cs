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

    // The heading where the past cases were walked under another plan than the card's own, naming that plan, and the line under it.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    public static string HeadingUnder(string plan) => "Out of 10 trades with " + plan;

    public const string AnotherPlan = "These odds are for the plan named over them, not for this pick's own plan.";

    public const string PastLabel = "Past setups like this one";

    // The past bar's label where it is drawn, naming how many past setups it is made of and that it shows them per 10.
    public static string PastLabelOf(int cases) =>
        string.Create(CultureInfo.InvariantCulture, $"{PastLabel} (the {cases} most like it, shown per 10)");

    // A piece of a bar in words: its count out of 10 and how those trades ended.
    public static string PieceWords(int count, string ended) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} in 10 {ended}");

    public const string TookProfit = "took profit";

    public const string RanOutOfTime = "ran out of time";

    public const string Stopped = "stopped";

    // The line under the bars saying what running out of time means on this plan.
    public static string TimedLine(int days, bool takesProfit) =>
        string.Create(CultureInfo.InvariantCulture, $"Ran out of time means still open after {days} days, above the stop{(takesProfit ? " and below the take-profit" : string.Empty)}.");

    // What a card says where its stored odds were worked over other days than its rule holds a trade.
    // see: A card whose odds were worked over other days than its rule holds says both, and its stored row stays
    public static string OtherDays(int worked, int holds) =>
        string.Create(CultureInfo.InvariantCulture, $"These odds were worked over {worked} trading days, while its rule holds a trade for {holds}.");

    // Whether a family's trades are a book's selling by its own rule and never after a number of days, so its cards set no time
    // limit and hold no odds.
    // see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
    public static bool SellsWithNoTimeLimit(string family) => Ledger.BookSetups.IsBook(family) && family != Families.ImprovingRule.Name;

    // The time limit a card's plan is read over: its order's where its rule placed one, else its own, else the one read for the
    // card alone, the Fundamentals rule's most sessions held on its index.
    // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
    public static int? TimeLimitOf(string? plan, int? cap, int? cardTimeLimit) =>
        (PlanOrder.FromJson(plan) is { } order ? order.Cap : cap) is > 0 and var days ? days : cardTimeLimit;

    // What a card with a stop and no time limit says in place of its odds: when its own rule sells it, as its registration states
    // it, or that a limit it should have is not stored. None for a card with one.
    // see: One function states how an account sells and every page states an exit by it
    public static string NoTimeLimit(string? sellsWhen) =>
        $"No odds for this card: it has no time limit, because it sells {(sellsWhen is null ? "by its own rule" : "when " + sellsWhen)} and not after a set number of days.";

    public const string TimeLimitMissing = "No odds for this card: it should have a time limit and none is stored, which is a fault.";

    public static string? WhyNone(string family, int? limit, string? sellsWhen = null) =>
        limit is > 0 ? null : SellsWithNoTimeLimit(family) ? NoTimeLimit(sellsWhen) : TimeLimitMissing;

    public const string RandomLabel = "If prices moved at random";

    public const string TooFew = "Too few past setups like this one to count";

    // The past bar of a card whose past setups the plan odds step has not walked yet.
    public const string Waiting = "worked after tonight's off-peak run";

    // The past bar of a picker's pick made before its past cases' ends were kept, which no later run works.
    public const string NotWorked = "not worked for this pick";

    // How the sentence comparing the two bars opens, and how it does on a plan that takes no profit at a price.
    public const string ComparedOpening = "Past setups like it reached the take-profit";

    public const string ComparedStops = "Past setups like it were stopped";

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

    // The whole of the two bars compared, each part in tenths: whether the past setups reached the take-profit more often, about
    // as often or less often than the same plan at random, and where they were stopped more or less often, by how many in 10;
    // "Past setups like it reached the take-profit about as often as chance, but were stopped 3 in 10 against 6 in 10 at
    // random." A plan taking no profit at a price has none to reach, so its stops alone are compared.
    // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
    // see: The sentence under a plan's two bars compares the whole bar, take-profits and stops each in tenths
    public static string Compared(PlanChance past, PlanChance random, bool takesProfit)
    {
        int InTen(PlanChance chance, double part) => (int)Math.Round(Share(chance, part) * 10, MidpointRounding.AwayFromZero);

        var (pastTake, randomTake) = (InTen(past, past.Take), InTen(random, random.Take));
        var (pastStop, randomStop) = (InTen(past, past.Stop), InTen(random, random.Stop));

        if (!takesProfit)
        {
            return ComparedStops + (pastStop == randomStop ? " about as often as chance."
                : string.Create(CultureInfo.InvariantCulture, $"{(pastStop > randomStop ? " more often," : string.Empty)} {pastStop} in 10 against {randomStop} in 10 at random."));
        }

        var better = pastTake > randomTake;
        var take = better ? "reached the take-profit more often than chance"
            : pastTake == randomTake ? "reached the take-profit about as often as chance"
            : "reached the take-profit less often than chance";
        var stop = pastStop < randomStop ? string.Create(CultureInfo.InvariantCulture, $"{(better ? ", and" : ", but")} were stopped {pastStop} in 10 against {randomStop} in 10 at random")
            : pastStop > randomStop ? string.Create(CultureInfo.InvariantCulture, $"{(better ? ", but" : ", and")} were stopped more often, {pastStop} in 10 against {randomStop} in 10 at random")
            : string.Empty;

        return $"Past setups like it {take}{stop}.";
    }

    static double Share(PlanChance chance, double part) => chance.Take + chance.Time + chance.Stop is var whole && whole > 0 ? part / whole : 0;

    // What the past setups made per $1 risked after costs, a loss with its sign before the dollar.
    public static string MeanLine(double mean) =>
        $"On average, setups like it made {SignedFigure.Loss(mean, SignedFigure.Cents)} per $1 risked after costs.";

    // The standard normal's upper quartile: half of a normal's draws fall within this many deviations of its middle.
    public const double Quartile = 0.6744897501960817;

    // The line under the two bars saying what the random bar is.
    public const string RandomNote = "At random: each day the stock moves up or down by its usual amount, with no lean either way, like a coin toss. It is the yardstick: if past setups do no better, the setup adds nothing on this stock.";

    // A value at a share of the sorted values, read between the two nearest by their distance, the first at 0 and the last at 1.
    public static double Percentile(IReadOnlyList<double> sorted, double share)
    {
        var place = share * (sorted.Count - 1);
        var below = (int)Math.Floor(place);
        var above = Math.Min(below + 1, sorted.Count - 1);

        return sorted[below] + ((place - below) * (sorted[above] - sorted[below]));
    }

    // Where the past cases walked over the time limit with no stop and no take-profit ended, each in its own typical daily moves
    // from its buy: the median last close and the last closes' 25th and 75th percentiles. None where none was walked.
    public static (double Median, double Low, double High)? PastEnds(IEnumerable<double> lasts)
    {
        double[] sorted = [.. lasts.Order()];

        return sorted.Length == 0 ? null : (Percentile(sorted, 0.5), Percentile(sorted, 0.25), Percentile(sorted, 0.75));
    }

    // The same were each day's close to move from the last by a normal step the size of the typical daily move with no drift: the
    // last close a normal of the days' square root, its quartiles that many deviations either side of the buy. None where no day
    // is given.
    public static (double Low, double High)? RandomEnds(int days) =>
        days <= 0 ? null : (-Quartile * Math.Sqrt(days), Quartile * Math.Sqrt(days));

    // A distance in typical daily moves from the buy as this stock's price, to the cent.
    public static decimal PriceAt(decimal buy, double moves, double typical) =>
        Math.Round(buy + Statistic.ToPrice(moves * typical), 2, MidpointRounding.AwayFromZero);

    // The row under the take-profit: its label, the probable price where the past cases are counted and whether it stands under
    // the buy, and its small line, the median's distance from the buy and the past cases' middle half, or under the fewest past
    // cases and before they are stored where the stock would usually end at random.
    public static (string Label, decimal? Price, bool Under, string Line)? ProbableRow(int days, decimal buy, double typical, (double Median, double Low, double High)? past)
    {
        if (!(buy > 0) || !(typical > 0) || days <= 0)
        {
            return null;
        }

        var label = string.Create(CultureInfo.InvariantCulture, $"Probable price in {days} days");

        if (past is not { } ends)
        {
            var (low, high) = RandomEnds(days)!.Value;

            return (label + ":", null, false, string.Create(CultureInfo.InvariantCulture, $"at random it would usually end between ${PriceAt(buy, low, typical):#,##0.00} and ${PriceAt(buy, high, typical):#,##0.00}"));
        }

        var probable = PriceAt(buy, ends.Median, typical);
        var percent = Statistic.FromPrice(probable - buy) / Statistic.FromPrice(buy) * 100;
        var under = probable < buy;

        return (label, probable, under, string.Create(CultureInfo.InvariantCulture, $"{Math.Abs(percent):0.0}% {(under ? "down" : "up")} · most setups like it ended between ${PriceAt(buy, ends.Low, typical):#,##0.00} and ${PriceAt(buy, ends.High, typical):#,##0.00}"));
    }

    // The words the row's value reads under the fewest past cases or before they are stored.
    public const string ProbableTooFew = "too few past setups like this one";

    // A card's plan as the card draws it: where the order its rule placed is stored, its buy at its level or tonight's close, its
    // stop placed from that buy, its first take-profit price and its time limit, with the typical move it was placed by and else
    // the one given; else the card's own buy, stop, target and time limit with the typical move given. None where it sets no
    // stop or time limit. Where the order or the card sets no time limit, the one given for the card alone is read.
    public static (double Buy, double Stop, double? Take, double? Typical, int Cap)? PlanOf(string? plan, decimal close, decimal? stop, decimal? target, int? cap, double? typical, int? cardTimeLimit = null)
    {
        cap = cap is > 0 ? cap : cardTimeLimit;

        if (PlanOrder.FromJson(plan) is { } order)
        {
            var buy = order.Level ?? Statistic.FromPrice(close);
            var limit = order.Cap > 0 ? order.Cap : cardTimeLimit ?? 0;

            if (PlanPoints.StopOf(order.Stop, buy, order.RuleStop, order.ZoneStop, order.TypicalDay) is not { } placed || limit <= 0)
            {
                return null;
            }

            double? take = order.Half && TradeExit.Of(order, buy, placed) is { Half: null, Whole: { } whole } ? whole
                : order.TakeProfitFrom(buy, placed) is { } from ? from.Price
                : order.Target is { } aim && aim > buy ? aim
                : null;

            return (buy, placed, take, order.TypicalDay > 0 ? order.TypicalDay : typical, limit);
        }

        return stop is { } under && cap is { } days && days > 0
            ? (Statistic.FromPrice(close), Statistic.FromPrice(under), target is { } aim2 ? Statistic.FromPrice(aim2) : null, typical, days)
            : null;
    }

    // A plan in its stock's typical daily moves: the stop's distance under the buy, the take-profit's above it, none where it sets
    // none; none where the buy, the stop or the typical move set no distance.
    public static (double Stop, double? Take)? MovesOf(double buy, double stop, double? take, double? typical)
    {
        if (typical is not { } move || !(move > 0) || !(buy > stop) || !(stop > 0))
        {
            return null;
        }

        double? above = take is { } aim && aim > buy ? (aim - buy) / move : null;

        return ((buy - stop) / move, above);
    }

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
