using EquityBrief.Core.Providers;

namespace EquityBrief.Core.NewsStudy;

// One stock of an index in one month: whether it was one of the ten that rose most, how far it rose or fell from its last close before
// the month to its last close of it, and how many stocks the index held as the month began.
public sealed record StudyMonth(string Index, DateOnly Month, string Ticker, bool Winner, double Rose, int Members);

// The winners whose news is read, drawn by chance from every month's ten, and beside each one stock of the same index and the same
// month that was not among the ten. Any news looks like a winner's where nobody asks how often the others had it too, and a stock of
// another month would be read against another market.
// see: The news study of the big winners takes at most 5,000 calls, a sample of winners and of other stocks first
// see: The big winners' news is read beside one other stock of the same month, and the model is never told which is which
public static class WinnerSample
{
    // How many winners on each index, and as many others, where the calls allow.
    public const int Each = 40;

    // A stock's news is asked a month at a time, the month before the rise and the month of it.
    public const int Requests = 2;

    // How many winners an index can have for the calls left, as many others beside them.
    public static int EachFor(long calls, int indexes) => (int)Math.Clamp(calls / (indexes * 2L * Requests * ProviderWeights.News), 0, Each);

    // One index's pairs in the order they were drawn, no stock twice in a whole sample; or why they cannot be drawn.
    public static (IReadOnlyList<(StudyMonth Winner, StudyMonth Other)> Pairs, string? Why) Of(IReadOnlyList<StudyMonth> months, int each, IEnumerable<string>? drawn = null, int seed = StudySample.Seed)
    {
        var held = (drawn ?? []).ToHashSet(StringComparer.Ordinal);
        var others = months.Where(one => !one.Winner).ToLookup(one => one.Month);
        var pairs = new List<(StudyMonth, StudyMonth)>();

        foreach (var winner in months.Where(one => one.Winner).OrderBy(Chance, StringComparer.Ordinal))
        {
            if (pairs.Count == each)
            {
                break;
            }

            if (!held.Contains(winner.Ticker) && others[winner.Month].Where(one => one.Ticker != winner.Ticker && !held.Contains(one.Ticker)).MinBy(Chance, StringComparer.Ordinal) is { } other)
            {
                held.Add(winner.Ticker);
                held.Add(other.Ticker);
                pairs.Add((winner, other));
            }
        }

        return pairs.Count == each ? (pairs, null) : ([], FormattableString.Invariant($"only {pairs.Count} winners can be drawn, and {each} are asked"));

        string Chance(StudyMonth one) => StudySample.ByChance(seed, FormattableString.Invariant($"{one.Index}|{one.Month:yyyy-MM}|{one.Ticker}"));
    }
}
