namespace EquityBrief.Core.NewsStudy;

// What one suggestion came to on the later half: how many trades it covers, how many of them made money, their average gain or loss
// beside the other trades', and the chance that luck alone did as well, with the number of suggestions tried counted in it. The chance
// is none where either side holds too few trades to tell.
public sealed record StudyFound(StudyIdea Idea, int Covers, int Won, double? Average, int Others, int OthersWon, double? OthersAverage, double? Chance)
{
    public bool TooFew => Chance is null;

    // Whether it held up: rarer than one in twenty by luck, and the average gain the same way as the count.
    public bool Holds => Chance <= StudyCheck.Level && Average is { } own && OthersAverage is { } other && (Idea.WithWinners ? own > other : own < other);
}

// Each suggestion counted on the later half by code alone. Half of the trades made money because they were drawn so, so a count is held
// to the half's own share and never read as how often a rule wins.
//
// The chance is the exact one: of all the ways the half's winners could have fallen among its trades, the share that put at least as
// many of them, or at most as many where the suggestion goes with the losers, among the trades it covers. It is multiplied by the
// number of suggestions tried, those with too few trades among them, since each was a try.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
public static class StudyCheck
{
    // The fewest trades a suggestion may cover, and the fewest it may leave, for its chance to be said.
    public const int Fewest = 10;

    public const double Level = 0.05;

    public static IReadOnlyList<StudyFound> Of(IReadOnlyList<StudyIdea> ideas, IReadOnlyList<(StudyTrade Trade, IReadOnlyList<string> Answers)> later) =>
    [
        .. ideas.Select((idea, at) =>
        {
            var covered = later.Where(one => one.Answers[at] == StudyIdeas.Yes).Select(one => one.Trade).ToArray();
            var rest = later.Where(one => one.Answers[at] != StudyIdeas.Yes).Select(one => one.Trade).ToArray();
            var (won, restWon) = (covered.Count(trade => trade.Won), rest.Count(trade => trade.Won));

            return new StudyFound(
                idea,
                covered.Length,
                won,
                covered.Length == 0 ? null : covered.Average(trade => trade.Made),
                rest.Length,
                restWon,
                rest.Length == 0 ? null : rest.Average(trade => trade.Made),
                covered.Length < Fewest || rest.Length < Fewest
                    ? null
                    : Math.Min(1, ideas.Count * ByLuck(later.Count, won + restWon, covered.Length, won, idea.WithWinners)));
        }),
    ];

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
