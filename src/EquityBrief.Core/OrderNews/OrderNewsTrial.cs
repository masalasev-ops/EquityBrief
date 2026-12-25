using System.Security.Cryptography;
using System.Text;

namespace EquityBrief.Core.OrderNews;

// One paper trade the question is tried on, read as if on the morning of its buy.
public sealed record TrialTrade(OrderToRead Order, string Outcome)
{
    public string Key => FormattableString.Invariant($"{Order.Index}|{Order.Family}|{Order.Ticker}|{Order.Listed:yyyy-MM-dd}");
}

// A session's own reading of one story of a stock, by the start of the story's number: whether it is real bad company news, and
// why.
public sealed record TrialMark(string Ticker, string Story, bool Bad, string Why)
{
    public const string BadWord = "bad";

    public const string NotWord = "not";

    // A marks file's lines, each a stock, the start of a story's number, one of the two words and why, a tab between each. A blank
    // line and one opening on # are passed over, and a line that says neither word is no mark at all and is refused.
    public static IReadOnlyList<TrialMark> Read(IEnumerable<string> lines)
    {
        var marks = new List<TrialMark>();

        foreach (var (line, at) in lines.Select((line, at) => (line.TrimEnd(), at + 1)).Where(one => one.Item1.Length > 0 && one.Item1[0] != '#'))
        {
            var parts = line.Split('\t');

            if (parts is not [{ Length: > 0 } ticker, { Length: > 0 } story, BadWord or NotWord, { Length: > 0 } why])
            {
                throw new FormatException(FormattableString.Invariant($"Line {at} of the marks is not a stock, a story's number, '{BadWord}' or '{NotWord}', and why, with a tab between each."));
            }

            marks.Add(new TrialMark(ticker, story, parts[2] == BadWord, why));
        }

        return marks;
    }

    // The mark a story reads under, by any of its copies' numbers: the one a mark of its stock names, none where none does. Two
    // marks of one story that differ are refused, since neither can be taken over the other.
    public static TrialMark? Of(IEnumerable<TrialMark> marks, string ticker, IReadOnlyList<string> copies)
    {
        TrialMark[] own = [.. marks.Where(mark => mark.Ticker == ticker && copies.Any(copy => copy.StartsWith(mark.Story, StringComparison.Ordinal)))];

        return own.Select(mark => mark.Bad).Distinct().Count() > 1
            ? throw new FormatException($"The marks of {ticker} say both of the story {own[0].Story}.")
            : own.FirstOrDefault();
    }
}

// A trade with the stories read of its stock over its days, each as the morning of its buy takes it and as the first look alone
// would, and the stories code dropped before the model saw one.
public sealed record TrialRead(TrialTrade Trade, IReadOnlyList<StoryRead> Stories, IReadOnlyList<StoryRead> FirstLook, OrderMorning Morning)
{
    public IReadOnlyList<StoryRead> Dropped { get; init; } = [];
}

// The two counts of one reading over a set of its trades: how many were read, how many the news stopped, of those how many no real
// bad story stopped and how many rest on stories no one has marked, which make neither; and of the marked trades how many had real
// bad news, how many of those the question flagged none of and how many it rightly stopped; and the stories read.
public sealed record TrialCount(int Read, int Stopped, int Wrongly, int Unmarked, int Marked, int WithBad, int Missed, int Caught, int Stories)
{
    // The wrong stops for every 100 stories read.
    public double? WrongPerHundred => Stories == 0 ? null : 100.0 * Wrongly / Stories;
}

// The question tried on every paper trade before it stops a buy: a hundred of the trades drawn by a fixed seed, one from each
// strategy on each index in turn, and marked before any answer is seen; then two counts for every reading, the buys stopped where
// no story that stopped them was real, over every trade, and the trades with real bad news the question flagged none of, over the
// hundred.
// see: The news question is tried on every paper trade before it stops a buy
public static class OrderNewsTrial
{
    public const int Seed = 20261223;

    public const int MarkedTrades = 100;

    // The most of the buys stopped by news that may be stopped wrongly, one in ten.
    public const int WrongOneIn = 10;

    // The fewest buys stopped by news a reading is judged on.
    public const int SmallestJudged = 20;

    // How many stories a stock had over its days, in the bands each count is also drawn by.
    public static IReadOnlyList<(string Name, int From, int To)> Bands { get; } = [("none", 0, 0), ("1 to 5", 1, 5), ("6 to 20", 6, 20), ("more than 20", 21, int.MaxValue)];

    // The trades marked by hand: each strategy's on each index ordered by a hash of the seed and the trade itself, so no reading
    // of a trade can order it, and one taken from each in turn until there are enough.
    public static IReadOnlyList<TrialTrade> Draw(IEnumerable<TrialTrade> trades, int most = MarkedTrades)
    {
        TrialTrade[][] groups = [.. ByStrategy(trades, trade => trade).Select(group => group.OrderBy(Hash, StringComparer.Ordinal).ToArray())];
        var drawn = new List<TrialTrade>();

        for (var round = 0; drawn.Count < most && groups.Any(group => group.Length > round); round++)
        {
            foreach (var group in groups.Where(group => group.Length > round).TakeWhile(_ => drawn.Count < most))
            {
                drawn.Add(group[round]);
            }
        }

        return drawn;
    }

    // Trades by the strategy and the index they were bought under, in the order the review names them in.
    public static IEnumerable<IGrouping<(string? Family, string Index), T>> ByStrategy<T>(IEnumerable<T> of, Func<T, TrialTrade> trade) =>
        of.GroupBy(one => (trade(one).Order.Family, trade(one).Order.Index)).OrderBy(group => Place(Families, group.Key.Family)).ThenBy(group => Place(Indices, group.Key.Index));

    static IReadOnlyList<string> Families { get; } = ["pullback", "breakout", "drift", "dip", "improving", "heavyweight", "quality"];

    static IReadOnlyList<string> Indices { get; } = ["GSPC", "MID", "SML"];

    static int Place(IReadOnlyList<string> list, string? key) => list.ToList().IndexOf(key ?? string.Empty) is >= 0 and var at ? at : list.Count;

    static string Hash(TrialTrade trade) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(FormattableString.Invariant($"{Seed}|{trade.Key}"))));

    public static string BandOf(int stories) => Bands.First(band => stories >= band.From && stories <= band.To).Name;

    // The stories of a trade's that stopped its buy, as its morning takes them or as the first look alone would: each bad one within
    // its days, and each that waits for what settles it.
    public static IReadOnlyList<StoryRead> Stopping(TrialRead read, bool secondLook = true) =>
        [.. (secondLook ? read.Stories : read.FirstLook).Where(story => story.State == StoryRead.Waits || (story.State == StoryRead.Bad && OrderNewsDays.StopsOn(story.CountsFrom, read.Trade.Order.Day)))];

    // Whether a large fall on the company's own news stops a trade's buy, which is code's own rule and no answer of the question's.
    // see: A fall of three typical days or more on a company's own news stops a buy whatever the check makes of the words
    public static bool StoppedByAFall(TrialRead read) => read.Stories.Any(story => story.Fell is not null && OrderNewsDays.StopsOn(story.On, read.Trade.Order.Day));

    // The stories of a trade's marked real bad news, those code dropped among them, where the question flagged none of them; none
    // where it flagged one or there is none.
    public static IReadOnlyList<StoryRead> Missed(TrialRead read, IReadOnlyDictionary<(string Ticker, string Story), TrialMark> marks, bool secondLook = true)
    {
        StoryRead[] real = [.. Real(read, marks, secondLook)];

        return real.Any(story => story.State is StoryRead.Bad or StoryRead.Waits) ? [] : real;
    }

    static IEnumerable<StoryRead> Real(TrialRead read, IReadOnlyDictionary<(string Ticker, string Story), TrialMark> marks, bool secondLook) =>
        (secondLook ? read.Stories : read.FirstLook).Concat(read.Dropped).Where(story => marks.TryGetValue((read.Trade.Order.Ticker, story.Id), out var mark) && mark.Bad);

    // Where a story the question missed was lost: dropped by code, answered no, not told, a yes its second look did not hold, or one
    // code let go by what the third found.
    public static string LostAt(TrialRead read, StoryRead story) =>
        read.Dropped.Contains(story) ? "dropped by code"
        : story.State == StoryRead.LetGo ? "let go by code: " + story.Why
        : story.State == StoryRead.Clear ? "answered no"
        : story.State == StoryRead.Unread ? "not answered"
        : read.FirstLook.Any(first => first.Id == story.Id && first.State is StoryRead.Bad or StoryRead.Opinion) && story.State == StoryRead.Unclear ? "its yes failed the second look"
        : story.State == StoryRead.Opinion ? "read as an analyst's cut"
        : "could not tell";

    public static TrialCount Count(IReadOnlyCollection<TrialRead> reads, IReadOnlySet<string> drawn, IReadOnlyDictionary<(string Ticker, string Story), TrialMark> marks, bool secondLook = true)
    {
        var (stopped, wrongly, unmarked, inDraw, withBad, missed, caught) = (0, 0, 0, 0, 0, 0, 0);

        foreach (var read in reads)
        {
            TrialMark?[] found = [.. Stopping(read, secondLook).Select(story => marks.GetValueOrDefault((read.Trade.Order.Ticker, story.Id)))];
            var rightly = found.Any(mark => mark is { Bad: true });

            stopped += found.Length > 0 ? 1 : 0;
            wrongly += found.Length > 0 && found.All(mark => mark is { Bad: false }) ? 1 : 0;
            unmarked += !rightly && found.Any(mark => mark is null) ? 1 : 0;

            if (drawn.Contains(read.Trade.Key))
            {
                inDraw++;
                withBad += Real(read, marks, secondLook).Any() ? 1 : 0;
                missed += Missed(read, marks, secondLook).Count > 0 ? 1 : 0;
                caught += rightly ? 1 : 0;
            }
        }

        return new TrialCount(reads.Count, stopped, wrongly, unmarked, inDraw, withBad, missed, caught, reads.Sum(read => read.Stories.Count));
    }

    // What a reading comes to against the limit: too small to judge, every stopping story not yet marked, over the limit, or
    // within it.
    public static string Verdict(TrialCount count) =>
        count.Unmarked > 0 ? FormattableString.Invariant($"not judged: {count.Unmarked} of the {count.Stopped} buys it stopped rest on stories no one has marked")
        : count.Stopped < SmallestJudged ? FormattableString.Invariant($"too small to judge the 1 in {WrongOneIn} limit: it stopped {count.Stopped} buys by news, and it is judged on {SmallestJudged} or more")
        : count.Wrongly * WrongOneIn > count.Stopped ? FormattableString.Invariant($"over the limit: {count.Wrongly} of the {count.Stopped} buys it stopped by news were stopped wrongly, more than 1 in {WrongOneIn}")
        : FormattableString.Invariant($"within the limit: {count.Wrongly} of the {count.Stopped} buys it stopped by news were stopped wrongly, 1 in {WrongOneIn} at most");
}
