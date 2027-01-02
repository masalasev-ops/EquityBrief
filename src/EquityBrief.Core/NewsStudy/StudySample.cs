using System.Security.Cryptography;
using System.Text;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.NewsStudy;

// A finished trade of the past walks: the index and the strategy that bought it, when and at what, when it ended and at what once its
// costs are off and its part sales are counted by their share, and its stock's industry as it stood.
public sealed record StudyTrade(
    string Index,
    string Family,
    string Ticker,
    DateOnly Listed,
    DateOnly Bought,
    decimal Buy,
    DateOnly Ended,
    decimal Sale,
    string? Industry)
{
    public double Made => Statistic.FromRatio((Sale - Buy) / Buy);

    public bool Won => Sale > Buy;
}

// The trades the news is studied on: on each index the same number that made money and that lost, drawn by chance from every finished
// trade bought after the local model's own knowledge ends, no stock twice in one month whichever index or strategy bought it. The
// same trades and the same number draw the same sample again.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
public static class StudySample
{
    // How many that made money and how many that lost on each index.
    public const int Each = 50;

    // How many are read and shown to the operator before any other is.
    public const int First = 20;

    public const int Seed = 20270101;

    // The sample in the order of the trades' own days, which is the order its halves are cut in; or why it cannot be drawn.
    public static (IReadOnlyList<StudyTrade> Trades, string? Why) Of(IEnumerable<StudyTrade> finished, DateOnly knowledgeEnds, IReadOnlyList<string> indexes, int each = Each, int seed = Seed)
    {
        var able = finished.Where(trade => trade.Bought > knowledgeEnds && trade.Sale != trade.Buy)
            .OrderBy(trade => Drawn(trade, seed), StringComparer.Ordinal)
            .ToArray();
        var (taken, held) = (new List<StudyTrade>(), new HashSet<(string Ticker, int Month)>());

        // One index's winner, then the same index's loser, then the next index's, so none fills its months before another is drawn.
        var kinds = indexes.SelectMany(index => new[] { (Index: index, Won: true), (Index: index, Won: false) }).ToArray();
        var waiting = kinds.ToDictionary(kind => kind, kind => new Queue<StudyTrade>(able.Where(trade => trade.Index == kind.Index && trade.Won == kind.Won)));

        for (var round = 0; round < each; round++)
        {
            foreach (var kind in kinds)
            {
                StudyTrade? found = null;

                while (found is null && waiting[kind].TryDequeue(out var next))
                {
                    found = held.Add((next.Ticker, MonthOf(next.Bought))) ? next : null;
                }

                if (found is null)
                {
                    return ([], FormattableString.Invariant($"{kind.Index} holds only {round} trades that {(kind.Won ? "made money" : "lost")} since {knowledgeEnds:yyyy-MM-dd}, and {each} are asked"));
                }

                taken.Add(found);
            }
        }

        return ([.. taken.OrderBy(trade => trade.Bought).ThenBy(trade => trade.Ticker, StringComparer.Ordinal).ThenBy(trade => trade.Family, StringComparer.Ordinal)], null);
    }

    // The earlier half of a sample in date order, which alone is read before the suggestions are written. Two trades bought on one day
    // are never parted where the day can go whole to the earlier half, so nothing of the later half's days is in it.
    public static int EarlierOf(IReadOnlyList<StudyTrade> inDateOrder)
    {
        var half = inDateOrder.Count / 2;

        while (half > 0 && half < inDateOrder.Count && inDateOrder[half].Bought == inDateOrder[half - 1].Bought)
        {
            half++;
        }

        return half;
    }

    // The first trades shown: of the earlier half alone, as many that made money as lost and as even over the indexes as the number
    // allows, each kind's first as they were drawn by chance.
    public static IReadOnlyList<int> FirstOf(IReadOnlyList<StudyTrade> inDateOrder, int first = First, int seed = Seed)
    {
        var earlier = Enumerable.Range(0, EarlierOf(inDateOrder)).ToArray();
        var kinds = earlier.GroupBy(at => (inDateOrder[at].Index, inDateOrder[at].Won))
            .OrderBy(kind => kind.Key.Index, StringComparer.Ordinal).ThenByDescending(kind => kind.Key.Won)
            .Select(kind => new Queue<int>(kind.OrderBy(at => Drawn(inDateOrder[at], seed + 1), StringComparer.Ordinal)))
            .ToArray();
        var taken = new List<int>();

        while (taken.Count < first && kinds.Any(kind => kind.Count > 0))
        {
            foreach (var kind in kinds.Where(kind => kind.Count > 0))
            {
                if (taken.Count < first)
                {
                    taken.Add(kind.Dequeue());
                }
            }
        }

        return [.. taken.Order()];
    }

    static int MonthOf(DateOnly day) => (day.Year * 12) + day.Month;

    // What a trade draws, by itself and the number alone, so a trade added to the walks changes no other's.
    static string Drawn(StudyTrade trade, int seed) =>
        ByChance(seed, FormattableString.Invariant($"{trade.Index}|{trade.Family}|{trade.Ticker}|{trade.Listed:yyyy-MM-dd}|{trade.Bought:yyyy-MM-dd}"));

    internal static string ByChance(int seed, string of) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(FormattableString.Invariant($"{seed}|{of}"))));
}
