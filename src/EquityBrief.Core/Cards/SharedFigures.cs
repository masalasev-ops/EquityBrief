using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Verdicts;

namespace EquityBrief.Core.Cards;

// What an account's walk over its sessions came to: what it began and ended with, its gain a year, its worst fall, the mean share
// of it in stocks, the trades it bought, those that ended and those of them that made money, the most of it that stood in one
// industry, what it ended with less what its five and its ten best trades made, and the orders it passed over by why.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
public sealed record SharedFigures(
    decimal Start,
    decimal End,
    double? GainAYear,
    VerdictFall? Fall,
    double InStocks,
    int Trades,
    int Ended,
    int Won,
    string? Industry,
    DateOnly? IndustryOn,
    double InIndustry,
    decimal WithoutFive,
    decimal WithoutTen,
    int HeldAlready,
    int NoCash,
    int NotBought)
{
    const double DaysAYear = 365.25;

    public double? Won100 => Ended > 0 ? 100.0 * Won / Ended : null;

    // What each order the account bought made by its last session, in dollars.
    public static IReadOnlyList<(SharedTaken Taken, decimal Made)> MadeBy(SharedWalk walk, Func<SharedOrder, DateOnly, decimal?> close) =>
        walk.Days.Count == 0 ? [] : [.. walk.Bought.Select(one => (one, SharedAccount.Made(one, walk.Days[^1].Session, close)))];

    public static SharedFigures Of(SharedWalk walk, decimal start, Func<SharedOrder, DateOnly, decimal?> close)
    {
        var made = MadeBy(walk, close);
        var end = walk.Value ?? start;
        var last = walk.Days.Count > 0 ? walk.Days[^1].Session : (DateOnly?)null;
        var ended = made.Where(one => one.Taken.Order.Trade.Ended <= last).ToArray();
        var best = made.Select(one => one.Made).Where(one => one > 0m).OrderDescending().ToArray();
        var most = walk.Days.Where(day => day.Industry is not null && day.Value > 0m).OrderByDescending(day => day.InIndustry / day.Value).ThenBy(day => day.Session).FirstOrDefault();

        return new SharedFigures(
            start,
            end,
            YearGain([.. walk.Days.Select(day => day.Session)], start, end),
            VerdictArithmetic.WorstFall([.. walk.Days.Select(day => (day.Session, day.Value))]),
            walk.Days.Count == 0 ? 0 : walk.Days.Average(day => day.Value > 0m ? Statistic.FromRatio(day.InStocks / day.Value) : 0),
            made.Count,
            ended.Length,
            ended.Count(one => one.Made > 0m),
            most.Industry,
            most.Industry is null ? null : most.Session,
            most.Industry is null ? 0 : Statistic.FromRatio(most.InIndustry / most.Value),
            end - best.Take(5).Sum(),
            end - best.Take(10).Sum(),
            walk.Passed(PaperAccount.HeldAlready),
            walk.Passed(PaperAccount.UnderTheCash),
            walk.Orders.Count(one => one.Skipped is not null and not PaperAccount.HeldAlready and not PaperAccount.UnderTheCash));
    }

    // The gain a year that turns the start into the end over the days between the first session and the last; none over no days.
    public static double? YearGain(IReadOnlyList<DateOnly> sessions, decimal start, decimal end) =>
        sessions.Count > 1 && start > 0m && end > 0m
            ? Math.Pow(Statistic.FromRatio(end / start), DaysAYear / (sessions[^1].DayNumber - sessions[0].DayNumber)) - 1
            : null;
}

// What cash handed out by chance would have made: the same orders walked under one draw of the order of the day after another,
// each from a seed of its own, so a run again reads the same draws.
// see: Both ways of handing out short cash are shown from 2019, and where the years to 2018 can't tell them apart the strategies take turns
public static class SharedDraws
{
    public const int Draws = 200;

    // The share of pairs of draws that may differ by as much as two ways do before the ways are too close to tell apart.
    public const double TooCloseOver = 0.05;

    // The seed of each draw, the first one a fixed number and each after it the next.
    public const int FirstSeed = 20261229;

    public static IReadOnlyList<decimal> Ends(Func<int, decimal> walked, int draws = Draws)
    {
        var ends = new decimal[draws];

        Parallel.For(0, draws, at => ends[at] = walked(FirstSeed + at));

        return ends;
    }

    // The share of every pair of draws whose ends differ by at least a gap.
    public static double PairsAsFarApart(IReadOnlyList<decimal> ends, decimal gap)
    {
        var (pairs, apart) = (0L, 0L);

        for (var one = 0; one < ends.Count; one++)
        {
            for (var other = one + 1; other < ends.Count; other++)
            {
                pairs++;
                apart += Math.Abs(ends[one] - ends[other]) >= gap ? 1 : 0;
            }
        }

        return pairs == 0 ? 1 : 1.0 * apart / pairs;
    }

    // The way chosen on the years to 2018: the strategies in turn where the two are too close to tell apart or the years hold no
    // draws, and otherwise the one that ended with more.
    public static (SharedCash Way, bool TooClose) Chosen(decimal turns, decimal rise, IReadOnlyList<decimal> ends) =>
        PairsAsFarApart(ends, Math.Abs(turns - rise)) > TooCloseOver ? (SharedCash.Turns, true)
        : (rise > turns ? SharedCash.Rise : SharedCash.Turns, false);
}

// The chance that luck alone would have led by as much as an account's trades did over the index's other stocks: each trade's lead
// in dollars as a share of what the account was worth when it bought, summed by 63 sessions of its listing night, and read as each
// strategy's own trades are, the ways tried on one index together.
// see: A proposal passes the tester on a block sign-flip test of its total edge after costs against the current rule, corrected within a run and held to a fixed bar across runs
public static class SharedLuck
{
    public static IReadOnlyList<(double? Chance, int Blocks)> Of(IReadOnlyList<IReadOnlyList<(int Listed, double Lead)>> ways, int newest, int cap, long draws = 0)
    {
        var blocks = ways.Select(units => LoopGate.Blocks(units.Select(unit => new PairedUnit(unit.Listed, unit.Lead, null)), 0, newest, cap)).ToArray();
        var held = blocks.SelectMany(own => own.Select(block => block.Block)).Distinct().Order().ToArray();

        if (held.Length < Returns.Blocks.Floor)
        {
            return [.. ways.Select<IReadOnlyList<(int Listed, double Lead)>, (double? Chance, int Blocks)>(_ => (null, held.Length))];
        }

        var chances = LoopGate.Adjusted([.. blocks.Select(own => (IReadOnlyList<double>)[.. held.Select(block => own.FirstOrDefault(one => one.Block == block).Sum)])], draws);

        return [.. chances.Select<double, (double? Chance, int Blocks)>(chance => (chance, held.Length))];
    }
}
