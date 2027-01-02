namespace EquityBrief.Core.NewsStudy;

// A trade of the later half as it is counted: what it made, what its index's fund made over the same days, none where the store lacks a
// close of it, and the suggestions' answers of it.
public sealed record StudyLater(StudyTrade Trade, double? FundMade, IReadOnlyList<string> Answers)
{
    public double? Ahead => Trade.Made - FundMade;
}

// One side of a suggestion, the trades it covers or the others: how many, how many made money, their average gain or loss, what the
// fund made over the same days on average, how many were ahead of it and how far ahead or behind they were on average.
public sealed record StudySide(int Trades, int Won, double? Average, double? Fund, int Ahead, double? AheadBy);

// What one suggestion came to on the later half: the trades it covers beside the others, and the chance that luck alone did as well, once
// by which made money and once by which were ahead of the fund, with the number of suggestions tried counted in both. Neither chance is
// given where either side holds too few trades to tell.
public sealed record StudyFound(StudyIdea Idea, StudySide Covered, StudySide Others, double? Chance, double? AheadChance)
{
    public bool TooFew => Chance is null;

    // Whether it held up: rarer than one in twenty by luck, and the average gain the same way as the count.
    public bool Holds => Chance <= StudyCheck.Level && Way(Covered.Average - Others.Average);

    // The same against the fund, which is what a choice of stocks is worth.
    public bool HoldsAgainstTheFund => AheadChance <= StudyCheck.Level && Way(Covered.AheadBy - Others.AheadBy);

    // Whether the suggestion mostly picks out the weeks the whole market rose or fell in: at least half of what its trades made more or
    // less than the others, the fund made too over the same days.
    public bool OfTheMarket => Covered.Average - Others.Average is { } own && Covered.Fund - Others.Fund is { } fund && own * fund > 0 && Math.Abs(fund) >= Math.Abs(own) / 2;

    bool Way(double? apart) => Idea.WithWinners ? apart > 0 : apart < 0;
}

// Each suggestion counted on the later half by code alone. Half of the trades made money because they were drawn so, so a count is held
// to the half's own share and never read as how often a rule wins.
//
// The chance is the exact one: of all the ways the half's winners could have fallen among its trades, the share that put at least as
// many of them, or at most as many where the suggestion goes with the losers, among the trades it covers. It is multiplied by the
// number of suggestions tried, those with too few trades among them, since each was a try.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
public static class StudyCheck
{
    // The fewest trades a suggestion may cover, and the fewest it may leave, for its chance to be said.
    public const int Fewest = 10;

    public const double Level = 0.05;

    public static IReadOnlyList<StudyFound> Of(IReadOnlyList<StudyIdea> ideas, IReadOnlyList<StudyLater> later) =>
    [
        .. ideas.Select((idea, at) =>
        {
            var covered = later.Where(one => one.Answers[at] == StudyIdeas.Yes).ToArray();
            var rest = later.Where(one => one.Answers[at] != StudyIdeas.Yes).ToArray();

            return new StudyFound(
                idea,
                SideOf(covered),
                SideOf(rest),
                Chance(covered, rest, one => one.Trade.Won, idea.WithWinners, ideas.Count),
                Chance([.. covered.Where(Beside)], [.. rest.Where(Beside)], one => one.Ahead > 0, idea.WithWinners, ideas.Count));
        }),
    ];

    static bool Beside(StudyLater trade) => trade.FundMade is not null;

    static StudySide SideOf(IReadOnlyList<StudyLater> trades)
    {
        var beside = trades.Where(Beside).ToArray();

        return new StudySide(
            trades.Count,
            trades.Count(one => one.Trade.Won),
            Average(trades.Select(one => one.Trade.Made)),
            Average(beside.Select(one => one.FundMade!.Value)),
            beside.Count(one => one.Ahead > 0),
            Average(beside.Select(one => one.Ahead!.Value)));

        static double? Average(IEnumerable<double> of) => of.Cast<double?>().Average();
    }

    static double? Chance(IReadOnlyList<StudyLater> covered, IReadOnlyList<StudyLater> rest, Func<StudyLater, bool> well, bool withWinners, int tried) =>
        covered.Count < Fewest || rest.Count < Fewest
            ? null
            : Math.Min(1, tried * ByLuck(covered.Count + rest.Count, covered.Count(well) + rest.Count(well), covered.Count, covered.Count(well), withWinners));

    // Of all the ways to pick a number of trades out of all, the share holding at least so many winners, or at most so many.
    public static double ByLuck(int trades, int winners, int covers, int won, bool atLeast)
    {
        var least = Math.Max(0, covers - (trades - winners));
        var most = Math.Min(covers, winners);

        return Enumerable.Range(least, most - least + 1)
            .Where(count => atLeast ? count >= won : count <= won)
            .Sum(count => Math.Exp(Ways(winners, count) + Ways(trades - winners, covers - count) - Ways(trades, covers)));
    }

    // The logarithm of the ways to pick some of a number.
    static double Ways(int of, int pick) => Factorial(of) - Factorial(pick) - Factorial(of - pick);

    static double Factorial(int of) => Enumerable.Range(1, of).Sum(one => Math.Log(one));
}
