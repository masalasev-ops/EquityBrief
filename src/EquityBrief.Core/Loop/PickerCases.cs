using System.Globalization;
using EquityBrief.Core.Judge;

namespace EquityBrief.Core.Loop;

// The past cases a picker's candidate is matched among: the members of its
// own index on every session whose walk under the plan ends before the night, matched on the readings the trained partner found
// mattered most for the index, at most ten, or the sheet's readings the every-session table holds where the index holds no fit;
// nearest first by the straight distance between their places on those readings, the candidate's own stock left out and a stock
// kept at most once within 21 sessions; each walked under the plan and kept where its walk holds a result, until 250 are kept.
// The plan is a 2-week hold taking profit on the whole at 2 times the risk until the index's running version trades a rule of
// its own, and then that rule's plan. Fewer than 30 draw no figure. Code writes every figure; the line names no stock and no date.
// see: The picker's past-case line walks a 2-week plan at 2 times the risk until its index has a version of its own, matched on the partner's ten most important readings
// see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan
public static class PickerCases
{
    public const int MostReadings = 10;

    public const string Hold = "2 weeks";

    public const string Shape = JudgeMenu.Whole;

    // The readings matched on: the partner's, most important first, where the index holds a fit, and the sheet's otherwise.
    public static IReadOnlyList<string> MatchedOn(IReadOnlyList<string> importances, IReadOnlyList<string> sheet) =>
        [.. (importances.Count > 0 ? importances : sheet).Distinct(StringComparer.Ordinal).Take(MostReadings)];

    // The plan the cases are walked under: the running version's rule's, where it trades one, and the 2-week plan otherwise.
    public static (string Hold, string Shape) PlanOf(PickerRule? running) =>
        running is { } rule && JudgeMenu.HoldOf(rule.Hold) is not null && JudgeMenu.IsShape(rule.Shape) ? (rule.Hold, rule.Shape) : (Hold, Shape);

    // The newest place in the calendar a case may be read on so its walk ends before the night: bought at the next open and held
    // the hold's sessions at most, so every session after it to the night's own is one its walk may still use.
    public static int LastCase(IReadOnlyList<DateOnly> calendar, DateOnly night, string hold)
    {
        var at = calendar.ToList().BinarySearch(night);

        return (at >= 0 ? at : ~at) - (JudgeMenu.HoldOf(hold)?.Sessions ?? 0) - 2;
    }

    // The plan in the line's words.
    public static string PlanWords(string hold, string shape)
    {
        var span = JudgeMenu.HoldOf(hold) is { } held ? held.Words.Replace("weeks", "week", StringComparison.Ordinal).Replace("months", "month", StringComparison.Ordinal).Replace(' ', '-') : hold;

        return shape == JudgeMenu.HalfThenGiveUp
            ? $"a {span} plan taking half at 2 times the risk and {TheRestTrails}"
            : $"a {span} plan taking profit at 2 times the risk";
    }

    // The hold of a plan given in its words, none where the menu holds no plan of those words.
    public static JudgeHold? HoldNamed(string planWords) =>
        JudgeMenu.Holds.FirstOrDefault(hold => JudgeMenu.Shapes.Any(shape => string.Equals(PlanWords(hold.Words, shape), planWords, StringComparison.Ordinal)));

    const string TheRestTrails = "the rest on a rising give-up price";

    // How a case walked under a plan, given in its words, counts as one that ended well on a pick's card: under a plan trailing the
    // rest, a sale at its rising stop counts beside one at its take-profit, whichever came first.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    public static string EndedWords(string planWords) =>
        planWords.EndsWith(TheRestTrails, StringComparison.Ordinal) ? Reviewer.ReachedOrTrailed : Reviewer.ReachedTheTakeProfit;

    // The cases a candidate is matched among, each placed once on each reading matched on.
    public sealed class Pool
    {
        readonly IReadOnlyList<SimilarSetup> cases;
        readonly double[][] columns;
        readonly double[][] places;

        public Pool(IReadOnlyList<SimilarSetup> cases, int readings)
        {
            this.cases = cases;
            columns = new double[readings][];
            places = new double[cases.Count][];

            Parallel.For(0, readings, at => columns[at] = [.. cases.Select(one => one.Readings[at]).Order()]);
            Parallel.For(0, cases.Count, row => places[row] = [.. Enumerable.Range(0, readings).Select(at => SimilarSetups.Place(columns[at], cases[row].Readings[at]))]);
        }

        public int Count => cases.Count;

        // What the cases like a candidate came to, each walked nearest first: the walk given a case's row, none where it holds no
        // result; none where fewer than the fewest are kept.
        public Expectation? Expect(string ticker, IReadOnlyList<double> candidate, Func<int, (double Result, bool Reached)?> walk)
        {
            if (cases.Count == 0)
            {
                return null;
            }

            double[] own = [.. Enumerable.Range(0, candidate.Count).Select(at => SimilarSetups.Place(columns[at], candidate[at]))];
            var all = new List<(int Row, (double Distance, int Row) Place)>(cases.Count);

            for (var row = 0; row < cases.Count; row++)
            {
                if (string.Equals(cases[row].Ticker, ticker, StringComparison.Ordinal))
                {
                    continue;
                }

                var sum = 0.0;

                for (var at = 0; at < own.Length; at++)
                {
                    var gap = places[row][at] - own[at];

                    sum += gap * gap;
                }

                all.Add((row, (Math.Sqrt(sum), row)));
            }

            // Taken nearest first from a heap and never sorted whole: an index's pool is millions of cases and a match keeps 250.
            var nearest = new PriorityQueue<int, (double Distance, int Row)>(all, Comparer<(double Distance, int Row)>.Create((one, other) =>
                one.Distance.CompareTo(other.Distance) is var by && by != 0 ? by
                : string.CompareOrdinal(cases[one.Row].Ticker, cases[other.Row].Ticker) is var named && named != 0 ? named
                : cases[one.Row].Session.CompareTo(cases[other.Row].Session)));

            var taken = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var (kept, reached, total) = (0, 0, 0.0);

            while (kept < SimilarSetups.Nearest && nearest.TryDequeue(out var row, out _))
            {
                var one = cases[row];

                if (taken.TryGetValue(one.Ticker, out var sessions) && sessions.Any(session => Math.Abs(session - one.Session) < SimilarSetups.TickerSessions))
                {
                    continue;
                }

                if (walk(row) is not { } walked)
                {
                    continue;
                }

                (taken.TryGetValue(one.Ticker, out var held) ? held : taken[one.Ticker] = []).Add(one.Session);
                kept++;
                reached += walked.Reached ? 1 : 0;
                total += walked.Result;
            }

            return kept < SimilarSetups.Fewest ? null : new Expectation(kept, reached, total / kept);
        }
    }

    // The line a candidate's sheet carries, which the model reads and no card draws, its cases counted as the plan it names ends them.
    public static string Line(Expectation? expectation, string planWords) =>
        expectation is not { } held
            ? Reviewer.TooFew
            : string.Create(CultureInfo.InvariantCulture, $"Past cases most like this one: of the {held.Cases} most like it under {planWords}, {held.Reached} ({held.Share * 100:0}%) {EndedWords(planWords)}; on average {SignedFigure.Loss(held.Mean, SignedFigure.Cents)} made or lost per $1 risked.");
}
