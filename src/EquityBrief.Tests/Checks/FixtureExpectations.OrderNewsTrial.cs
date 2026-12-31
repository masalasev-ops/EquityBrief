using EquityBrief.Core.Families;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The question tried on every paper trade before it stops a buy: which trades are marked, the two counts and what they come to,
// each worked by hand over made-up readings, and the trial's own steps over the constructed store as the night of 5 January left
// it, with six paper trades bought that morning and fifteen orders waiting for the next.
// see: The news question is tried on every paper trade before it stops a buy
public partial class FixtureExpectations
{
    // The paper trades of the 21 as the store held them on 22 December 2026, a strategy a row and an index a column.
    static readonly (string Family, int[] Trades)[] TrialTrades =
    [
        (SetupFamilies.Pullback, [43, 13, 12]),
        (BreakoutRule.Name, [3, 12, 3]),
        (DriftRule.Name, [24, 20, 14]),
        (DipRule.Name, [10, 5, 3]),
        (ImprovingRule.Name, [21, 28, 9]),
        (HeavyweightRule.Name, [10, 19, 11]),
        (QualityRule.Name, [13, 14, 14]),
    ];

    static readonly string[] TrialIndices = ["GSPC", "MID", "SML"];

    static TrialTrade TradeOf(string family, string index, string ticker) =>
        new(new OrderToRead(index, $"{family} on {index}", family, ticker, OrderPickNight, OrderReadDay, OrderReadDay, 50m), "open");

    static IReadOnlyList<TrialTrade> EveryTrialTrade() =>
    [
        .. TrialTrades.SelectMany(strategy => TrialIndices.SelectMany((index, at) => Enumerable.Range(0, strategy.Trades[at]).Select(number => TradeOf(strategy.Family, index, FormattableString.Invariant($"T{number}"))))),
    ];

    // Five from each of 18, all three from each of the three that hold three, and one more from the first: 90, 9 and 1. The draw
    // is the same whatever order the trades are handed in and however they ended, since it is drawn before any answer is seen.
    [Fact]
    public void AHundredTradesAreDrawnForMarkingOneFromEachOfThe21InTurnAndNeverByHowTheyEnded()
    {
        var drawn = OrderNewsTrial.Draw(EveryTrialTrade());
        var counts = drawn.GroupBy(trade => (trade.Order.Family, trade.Order.Index)).ToDictionary(group => group.Key, group => group.Count());

        Assert.Equal(301, EveryTrialTrade().Count);
        Assert.Equal((100, 100, 21), (drawn.Count, drawn.Select(trade => trade.Key).Distinct().Count(), counts.Count));

        foreach (var (family, trades) in TrialTrades)
        {
            foreach (var (index, at) in TrialIndices.Select((index, at) => (index, at)))
            {
                Assert.Equal(family == SetupFamilies.Pullback && index == "GSPC" ? 6 : Math.Min(5, trades[at]), counts[(family, index)]);
            }
        }

        // The same trades ended three ways, and handed in the other way round.
        string[] ends = ["sold 4 Jan, -9.9% in price", "sold 4 Jan, +4.2% in price", "open"];

        Assert.Equal(drawn.Select(trade => trade.Key), OrderNewsTrial.Draw(EveryTrialTrade().Select((trade, at) => trade with { Outcome = ends[at % 3] }).Reverse()).Select(trade => trade.Key));

        // Quality's five of its 13 on the S&P 500 and Breakout's three, by the SHA-256 of "20261223|GSPC|quality|T6|2026-12-21" and
        // of each other's, worked with another program.
        string[] Drawn(string family) => [.. drawn.Where(trade => trade.Order.Family == family && trade.Order.Index == "GSPC").Select(trade => trade.Order.Ticker)];

        Assert.Equal(["T6", "T1", "T5", "T3", "T7"], Drawn(QualityRule.Name));
        Assert.Equal(["T2", "T0", "T1"], Drawn(BreakoutRule.Name));

        // The first round takes the 21 in the order the review names them in, each by the name its own rule goes by, and a strategy
        // or an index it does not know stands after them all.
        TrialTrade[] shuffled = [TradeOf("unknown", "GSPC", "A"), TradeOf(QualityRule.Name, "unknown", "A"), .. TrialTrades.Reverse().SelectMany(strategy => TrialIndices.Reverse().Select(index => TradeOf(strategy.Family, index, "A")))];

        Assert.Equal(
            [.. TrialTrades.SelectMany(strategy => TrialIndices.Select(index => (strategy.Family, index))), (QualityRule.Name, "unknown"), ("unknown", "GSPC")],
            OrderNewsTrial.ByStrategy(shuffled, trade => trade).Select(group => (group.Key.Family!, group.Key.Index)));
    }

    // A mark is a stock, the start of a story's number, one of two words and why.
    [Fact]
    public void AMarkSaysOneOfTwoWordsOfOneStoryAndNoTwoMarksOfAStoryDiffer()
    {
        var marks = TrialMark.Read(["# the hundred", string.Empty, "AAA\t0a1b\tbad\tit cut its forecast", "AAA\tffff\tnot\ta writer's view  ", "BBB\t0a1b\tnot\tits industry's news"]);

        Assert.Equal(
            [new TrialMark("AAA", "0a1b", true, "it cut its forecast"), new TrialMark("AAA", "ffff", false, "a writer's view"), new TrialMark("BBB", "0a1b", false, "its industry's news")],
            marks);

        // By any of a story's copies, and never by another stock's mark of the same number.
        Assert.Equal("it cut its forecast", TrialMark.Of(marks, "AAA", ["9999", "0a1b2c3d"])!.Why);
        Assert.Equal("its industry's news", TrialMark.Of(marks, "BBB", ["0a1b2c3d"])!.Why);
        Assert.Null(TrialMark.Of(marks, "AAA", ["1234"]));
        Assert.Null(TrialMark.Of(marks, "CCC", ["0a1b2c3d"]));
        Assert.Throws<FormatException>(() => TrialMark.Of(marks, "AAA", ["0a1b2c3d", "ffff0000"]));

        // Neither word, a word in another case, and no reason are each no mark, and the line at fault is named.
        foreach (var line in new[] { "AAA\t0a1b\tmaybe\tunsure", "AAA\t0a1b\tBAD\tit cut", "AAA\t0a1b\tbad", "AAA 0a1b bad it cut", "AAA\t0a1b\tbad\t" })
        {
            Assert.StartsWith("Line 2 of the marks", Assert.Throws<FormatException>(() => TrialMark.Read(["# one", line])).Message, StringComparison.Ordinal);
        }
    }

    // ---- the counts, over ten made-up trades -------------------------------------

    // One trade bought on 5 January with its stories: each a number, what the two looks leave it, what the first alone would, and
    // the day it came out; and those code dropped.
    static TrialRead ReadOf(string ticker, (string Id, string State, string First, int DayOfDecember)[] stories, params string[] dropped)
    {
        StoryRead Story(string id, string state, int day) => Found(state, FormattableString.Invariant($"2026-12-{day:00}T15:00:00Z"), id, state is StoryRead.Bad ? "legal" : null, "Company is sued");

        return new TrialRead(
            TradeOf(DriftRule.Name, "MID", ticker),
            [.. stories.Select(story => Story(story.Id, story.State, story.DayOfDecember))],
            [.. stories.Select(story => Story(story.Id, story.First, story.DayOfDecember))],
            new OrderMorning(OrderReadDay, OrderPickNight, OnDay("7 Dec 2026"), InUtc("2027-01-05T13:30:00Z"), true))
        {
            Dropped = [.. dropped.Select(id => Story(id, StoryRead.Dropped, 22))],
        };
    }

    // One stopped by a real bad story; one by a story that is not; one by a story nobody has marked; one by both of those; one whose
    // yes failed its second look; one answered no; one dropped by code; one whose bad story had run its 10 trading days; one with no
    // story; and one stopped by a story that is not bad while a real one was answered no, which stands in both counts.
    static readonly TrialRead[] TenReads =
    [
        ReadOf("AAA", [("a", "bad", "bad", 22)]),
        ReadOf("BBB", [("b", "bad", "bad", 22)]),
        ReadOf("CCC", [("c", "bad", "bad", 22)]),
        ReadOf("DDD", [("b", "bad", "bad", 22), ("c", "bad", "bad", 23)]),
        ReadOf("EEE", [("a", "unclear", "bad", 22)]),
        ReadOf("FFF", [("a", "clear", "clear", 22)]),
        ReadOf("GGG", [], "a"),
        ReadOf("HHH", [("a", "bad", "bad", 15)]),
        ReadOf("III", []),
        ReadOf("JJJ", [("b", "bad", "bad", 22), ("a", "clear", "clear", 23)]),
    ];

    // Of every stock's stories, "a" is real bad news, "b" is not, and "c" is not marked.
    static readonly Dictionary<(string Ticker, string Story), TrialMark> TenMarks =
        TenReads.SelectMany(read => new[] { new TrialMark(read.Trade.Order.Ticker, "a", true, "it is"), new TrialMark(read.Trade.Order.Ticker, "b", false, "it is not") }).ToDictionary(mark => (mark.Ticker, mark.Story));

    [Fact]
    public void TheWrongStopsAreCountedOverEveryTradeAndTheMissesOverTheMarkedOnesAlone()
    {
        var all = TenReads.Select(read => read.Trade.Key).ToHashSet(StringComparer.Ordinal);

        // Stopped: A, B, C, D and J. Wrongly: B and J. Resting on a story not marked: C and D. With real bad news: A, E, F, G, H and
        // J. Missed: E, F, G and J, since H's was flagged though it could stop nothing. Rightly stopped: A.
        Assert.Equal(new TrialCount(Read: 10, Stopped: 5, Wrongly: 2, Unmarked: 2, Marked: 10, WithBad: 6, Missed: 4, Caught: 1, Stories: 10), OrderNewsTrial.Count(TenReads, all, TenMarks));
        Assert.Equal(20.0, OrderNewsTrial.Count(TenReads, all, TenMarks).WrongPerHundred);

        // The first look alone stops E's too, and rightly, so it misses one fewer.
        Assert.Equal(new TrialCount(Read: 10, Stopped: 6, Wrongly: 2, Unmarked: 2, Marked: 10, WithBad: 6, Missed: 3, Caught: 2, Stories: 10), OrderNewsTrial.Count(TenReads, all, TenMarks, secondLook: false));

        // With F and I drawn alone, the wrong stops are still counted over all ten.
        Assert.Equal(new TrialCount(Read: 10, Stopped: 5, Wrongly: 2, Unmarked: 2, Marked: 2, WithBad: 1, Missed: 1, Caught: 0, Stories: 10), OrderNewsTrial.Count(TenReads, new HashSet<string>([TenReads[5].Trade.Key, TenReads[8].Trade.Key]), TenMarks));
        Assert.Null(OrderNewsTrial.Count([TenReads[8]], all, TenMarks).WrongPerHundred);

        // Where each missed story was lost.
        Assert.Equal(
            ["EEE: its yes failed the second look", "FFF: answered no", "GGG: dropped by code", "JJJ: answered no"],
            TenReads.SelectMany(read => OrderNewsTrial.Missed(read, TenMarks).Select(story => read.Trade.Order.Ticker + ": " + OrderNewsTrial.LostAt(read, story))));

        Assert.Equal(
            ["could not tell", "not answered", "read as an analyst's cut"],
            new[] { StoryRead.Unclear, StoryRead.Unread, StoryRead.Opinion }.Select(state => ReadOf("KKK", [("a", state, state, 22)])).Select(read => OrderNewsTrial.LostAt(read, read.Stories[0])));
    }

    [Theory]
    [InlineData(19, 0, 0, "too small to judge the 1 in 10 limit: it stopped 19 buys by news, and it is judged on 20 or more")]
    [InlineData(20, 2, 0, "within the limit: 2 of the 20 buys it stopped by news were stopped wrongly, 1 in 10 at most")]
    [InlineData(20, 3, 0, "over the limit: 3 of the 20 buys it stopped by news were stopped wrongly, more than 1 in 10")]
    [InlineData(39, 4, 0, "over the limit: 4 of the 39 buys it stopped by news were stopped wrongly, more than 1 in 10")]
    [InlineData(40, 4, 0, "within the limit: 4 of the 40 buys it stopped by news were stopped wrongly, 1 in 10 at most")]
    [InlineData(40, 0, 1, "not judged: 1 of the 40 buys it stopped rest on stories no one has marked")]
    public void AReadingIsJudgedOnTwentyStopsOrMoreEachOfThemMarkedAndPassesAtOneInTenWrong(int stopped, int wrongly, int unmarked, string verdict) =>
        Assert.Equal(verdict, OrderNewsTrial.Verdict(new TrialCount(301, stopped, wrongly, unmarked, 100, 10, 1, 9, 2000)));

    [Theory]
    [InlineData(0, "none")]
    [InlineData(1, "1 to 5")]
    [InlineData(5, "1 to 5")]
    [InlineData(6, "6 to 20")]
    [InlineData(20, "6 to 20")]
    [InlineData(21, "more than 20")]
    [InlineData(900, "more than 20")]
    public void EachTradeStandsInTheBandOfItsStories(int stories, string band) => Assert.Equal(band, OrderNewsTrial.BandOf(stories));

    // The page over the ten, F's stories not all answered and so in no count: what is left is 9 trades of 9 stories, 5 stopped, 2 of
    // them wrongly, 5 with real bad news and 3 of those missed.
    [Fact]
    public void TheTrialsPageOpensOnWhatItComesToAndNumbersEveryStopAndEveryMiss()
    {
        var lines = OrderNewsTrialPage.Lines(new TrialReading(
            1,
            "the local model",
            false,
            OrderReadDay,
            [.. TenReads.Select(read => (read, read.Trade.Order.Ticker != "FFF"))],
            [(TenReads[0] with { Trade = new TrialTrade(TradeOf(DriftRule.Name, "MID", "ZZZ").Order with { Day = OrderSecondDay }, "waiting") }, true)],
            null,
            TenReads.Select(read => read.Trade.Key).ToHashSet(StringComparer.Ordinal),
            TenMarks));

        Assert.Equal("# The news question tried on the paper trades: version 1", lines[0]);
        Assert.Contains("10 paper trades as the night of 5 Jan 2027 left them, each read by the local model as if on the morning of its buy. 1 could not be read whole and stand in no count.", lines);
        Assert.Contains("Wrong stops are counted over all 9 trades read. Misses are counted on 9 of them, drawn by a fixed seed and marked before any answer was seen.", lines);
        Assert.Contains("**Not judged: 2 of the 5 buys it stopped rest on stories no one has marked.**", lines);
        Assert.Contains("**It missed more of the 9 marked trades than it rightly stopped among them: 3 missed, 1 rightly stopped.**", lines);
        Assert.Contains("| Buys stopped by news, of 9 | 5 | 6 |", lines);
        Assert.Contains("| Of those, stopped wrongly | 2 | 2 |", lines);
        Assert.Contains("| Of those, missed | 3 | 2 |", lines);
        Assert.Contains("| drift on MID | 9 | 5 | 2 | 22.2 | 9 | 5 | 3 | 6 | 2 | 2 | 0 |", lines);
        Assert.Contains("| none | 2 | 0 | 0 | no story | 2 | 1 | 1 | 0 | 0 | 1 | 0 |", lines);
        Assert.Contains("| 1 to 5 | 7 | 5 | 2 | 22.2 | 7 | 4 | 2 | 6 | 2 | 1 | 0 |", lines);

        // Seven stories stopped a buy under either count, E's under the first look alone, numbered from 1; three missed; and the one
        // waiting order's story numbered on from them.
        var stops = lines.SkipWhile(line => line != "## Every story or filing that would have stopped a buy").Skip(4).TakeWhile(line => line.Length > 0).ToArray();

        Assert.Equal(["1 | AAA", "2 | BBB", "3 | CCC", "4 | DDD", "5 | DDD", "6 | EEE", "7 | JJJ"], stops.Select(line => string.Join(" | ", line.Split(" | ").Take(2)).TrimStart('|', ' ')));
        Assert.Equal("| 1 | AAA | [Company is sued](https://finance.yahoo.com/a), finance.yahoo.com | 22 Dec | legal | none | yes | drift on MID, bought 5 Jan: open | Real bad news: it is |", stops[0]);
        Assert.EndsWith("| no, so it stops nothing | drift on MID, bought 5 Jan: open | Real bad news: it is |", stops[5], StringComparison.Ordinal);
        Assert.EndsWith("| not marked yet |", stops[2], StringComparison.Ordinal);

        var missed = lines.SkipWhile(line => line != "## Every one of the 9 marked trades whose bad news was missed").Skip(4).TakeWhile(line => line.Length > 0).ToArray();

        Assert.Equal(
            [
                "| 1 | EEE | drift on MID | [Company is sued](https://finance.yahoo.com/a), finance.yahoo.com | 22 Dec | yes | its yes failed the second look | open | Real bad news: it is |",
                "| 2 | GGG | drift on MID | [Company is sued](https://finance.yahoo.com/a), finance.yahoo.com | 22 Dec | yes | dropped by code | open | Real bad news: it is |",
                "| 3 | JJJ | drift on MID | [Company is sued](https://finance.yahoo.com/a), finance.yahoo.com | 23 Dec | yes | answered no | open | Real bad news: it is |",
            ],
            missed);

        Assert.Contains("1 order: every one waiting now. 1 is stopped by news, 0 of them wrongly and 1 resting on stories not marked yet. Their misses are not counted.", lines);
        Assert.StartsWith("| 8 | ZZZ | ", lines[^1], StringComparison.Ordinal);
        Assert.Contains("waiting for 6 Jan: waiting", lines[^1], StringComparison.Ordinal);
    }

    // A version that puts each yes both looks held to a third: what each story came to stands beside it, one counted from the results
    // it tells of, one its buy waits a morning for, one code let go, one whose days were over, and one its second look did not hold.
    [Fact]
    public void ATrialWithAThirdLookSaysWhatEachStoryCameToAndWhy()
    {
        TrialRead With(string ticker, Func<StoryRead, StoryRead> third)
        {
            var read = ReadOf(ticker, [("a", "bad", "bad", 22)]);

            return read with { Stories = [third(read.Stories[0])] };
        }

        TrialRead[] reads =
        [
            With("AAA", story => story with { From = OnDay("21 Dec 2026") }),
            With("BBB", story => story with { State = StoryRead.Waits, Why = OrderStoryRule.ItsClose, Settled = OrderReadDay }),
            With("CCC", story => story with { State = StoryRead.LetGo, Why = OrderStoryRule.ToldAgain }),
            With("DDD", story => story with { From = OnDay("15 Dec 2026") }),
            With("EEE", story => story with { State = StoryRead.Unclear }),
        ];

        var lines = OrderNewsTrialPage.Lines(new TrialReading(
            2, "the local model", true, OrderReadDay, [.. reads.Select(read => (read, true))], [], null, reads.Select(read => read.Trade.Key).ToHashSet(StringComparer.Ordinal), TenMarks));

        // The 10 trading days of 21 December run to 6 January, and those of the 15th were over on 30 December. One that waits stops
        // its buy as one that is bad does, and neither it nor one whose days are over is missed.
        Assert.Contains("| | With its later looks | The first look alone |", lines);
        Assert.Contains("| Buys stopped by news, of 5 | 2 | 5 |", lines);
        Assert.Contains("| Of those, missed | 2 | 0 |", lines);
        Assert.Contains("| Of the 5 marked, rightly stopped | 2 | 5 |", lines);

        var stops = lines.SkipWhile(line => line != "## Every story or filing that would have stopped a buy").Skip(2).TakeWhile(line => line.Length > 0).ToArray();

        Assert.Contains("| Its later looks hold |", stops[0], StringComparison.Ordinal);
        Assert.Equal(
            ["yes, counted from its results of 21 Dec", "yes, to 5 Jan: its shares have not closed since", "no: told again", "no: its 10 trading days are over", "no, so it stops nothing"],
            stops[2..].Select(line => line.Split(" | ")[6]));

        Assert.Equal(
            ["CCC: let go by code: told again", "EEE: its yes failed the second look"],
            reads.SelectMany(read => OrderNewsTrial.Missed(read, TenMarks).Select(story => read.Trade.Order.Ticker + ": " + OrderNewsTrial.LostAt(read, story))));
    }

    // ---- the trial's steps over the constructed store -----------------------------

    // The six bought at the open of 5 January answer as the read of that morning did, from the same stories, filings and dates.
    static readonly string[] TriedTrades = ["IMPA", "IMPB", "IMPC", "QUAA", "QUAB", "QUAC"];

    // The orders waiting for 6 January, by the state a read that evening leaves each in: 18 December's story stops nothing past the
    // 5th, and results of the 13th are 5 trading days from the 6th.
    static readonly string[] TriedWaiting =
    [
        "BROA clear", "BROB held", "BROC clear", "DIPA clear", "DIPB held", "DIPC held", "DRIA clear", "DRIB clear", "DRIC held", "HEVA clear", "HEVB clear", "HEVC held", "PULA held", "PULB clear", "PULC clear",
    ];

    [Fact]
    public async Task TheTrialReadsEveryPaperTradeAsOnTheMorningOfItsBuyAndEveryWaitingOrderAndCountsThemAgainstTheMarks()
    {
        using var store = await OrderNewsStore();

        NextNight(store);

        // Beside the morning's own: a story of IMPA's of the afternoon after its buy, which no morning reads, asks or lists; another
        // company's story among IMPB's; and a note sale QUAB's bank filed.
        var (stories, filings) = (NewsStories(), NewsFilings());

        stories["IMPA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "IMPA"), OrderReadDay, "Impworth cuts it again", CutsItsForecast, hour: 20));
        stories["IMPB"].Add(new NewsArticle(InUtc("2026-12-23T15:00:00Z"), "Impstead Group cuts its forecast", "https://example.invalid/IMPB/group", "example.invalid", ["IMPB"], "Impstead Group (LSE:IMPB) was in the news. " + CutsItsForecast));
        filings[SecNumberOf(NewsOrders.Single(order => order.Ticker == "QUAB"))!] = [new("0000900020-26-000001", "424B2", "2026-12-30T15:00:00.000Z", string.Empty)];

        var clock = new CallClock(InNewYork(OrderReadDay, 22, 0));
        var (news, archive, model, calendar) = (new StockNews(stories, clock), new FiledArchive(filings), new RulingModel(), new DatedCalendar(NewsResultDates()));

        OrderNewsReader Reader() => NewsReader(store, clock, news, model, archive, calendar);

        async Task<(bool Whole, string Said)> Step(Func<OrderNewsReader, TextWriter, Task<bool>> step)
        {
            using var output = new StringWriter();

            clock.Advance(TimeSpan.FromMinutes(1));

            return (await step(Reader(), output), output.ToString().ReplaceLineEndings("\n"));
        }

        Task<(bool Whole, string Said)> Plan() => Step(async (reader, output) =>
        {
            await reader.TrialPlanAsync(output);

            return true;
        });

        // The plan asks nothing and writes nothing.
        var untouched = EveryRowBut(store);
        var plan = await Plan();

        Assert.Contains("order-news: the trial reads 6 paper trades and 15 waiting orders, of 21 stocks, as the night of 2027-01-05 left them\n", plan.Said, StringComparison.Ordinal);
        Assert.Contains("21 of the stocks are still to fetch, at least 21 requests of the news provider at 5 calls each", plan.Said, StringComparison.Ordinal);
        Assert.Equal((0, 0, 0, 0), (news.Requests, archive.Documents, calendar.Requests, model.Requests));
        Assert.Equal(untouched, EveryRowBut(store));

        // The fetch keeps each stock's stories and filings from the tenth trading day before its pick, and asks for none twice.
        var fetch = await Step((reader, output) => reader.TrialFetchAsync(output));

        Assert.True(fetch.Whole);
        Assert.Equal(21, news.Requests);
        Assert.Equal((new DateOnly(2026, 12, 17), OrderReadDay), news.Asked.Where(asked => asked.Ticker == "IMPA").Select(asked => (asked.From, asked.To)).Single());
        Assert.Equal((0, 0), (model.Requests, calendar.Requests));

        var again = await Step((reader, output) => reader.TrialFetchAsync(output));

        Assert.True(again.Whole);
        Assert.Contains("order-news: 0 stocks asked, 0 new stories and filings kept", again.Said, StringComparison.Ordinal);
        Assert.Equal(21, news.Requests);
        Assert.Contains("0 of the stocks are still to fetch, at least 0 requests", (await Plan()).Said, StringComparison.Ordinal);

        // The stories to mark, printed before any answer: the six trades' alone, with what code dropped and why and what it only
        // lists.
        var kept = EveryRowBut(store);
        var draw = await Step((reader, output) => reader.TrialDrawAsync(output));

        Assert.True(draw.Whole);
        Assert.Equal(TriedTrades, draw.Said.Split('\n').Where(line => line.StartsWith("== ", StringComparison.Ordinal)).Select(line => line[3..7]));
        Assert.Contains("order-news: 6 of the 6 paper trades as the night of 2027-01-05 left them, drawn by the seed 20261223\n", draw.Said, StringComparison.Ordinal);
        Assert.Contains("[dropped: " + WhoseNews.OtherListing + "] Impstead Group (LSE:IMPB) was in the news.", draw.Said, StringComparison.Ordinal);
        Assert.Contains("  [listed] 30 Dec 10:00 | 424B2\n", draw.Said, StringComparison.Ordinal);
        Assert.Contains("  0000900021-26-000009 | 30 Dec 16:05 | SEC filing | 8-K: a public disclosure\n", draw.Said, StringComparison.Ordinal);
        Assert.EndsWith("order-news: 10 stories and filings to mark\n", draw.Said, StringComparison.Ordinal);
        Assert.Equal(0, model.Requests);
        Assert.Equal(kept, EveryRowBut(store));

        // The reading. Each trade answers as its own morning did, and each waiting order as of its next.
        var read = await Step((reader, output) => reader.TrialReadAsync(output));

        Assert.False(read.Whole);
        Assert.Contains("order-news: 10 could buy, 11 would be held and 0 of the AI stock picker's shown; 1 not read,", read.Said, StringComparison.Ordinal);
        Assert.Equal(["trade|0|21"], Query(store, "SELECT slot, binds, COUNT(*) FROM order_news GROUP BY slot, binds;"));

        var answers = Query(store, "SELECT ticker, session_date, state, detail FROM order_news ORDER BY ticker;").Select(row => row.Split('|', 4)).ToArray();

        Assert.Equal(
            TriedTrades.Select(ticker => MorningAnswers.Single(answer => answer.Ticker == ticker)).Select(answer => (answer.Ticker, "2027-01-05", answer.State, answer.Line)),
            answers.Where(row => TriedTrades.Contains(row[0], StringComparer.Ordinal)).Select(row => (row[0], row[1], row[2], OrderNewsWords.Text(OrderNewsWords.Line(OrderMorning.FromJson(row[3]))))));
        Assert.Equal(TriedWaiting, answers.Where(row => !TriedTrades.Contains(row[0], StringComparer.Ordinal)).Select(row => row[0] + " " + row[2]));

        // The list to mark reads the same after the answers as before them, so it shows nothing of them.
        Assert.Equal(draw.Said, (await Step((reader, output) => reader.TrialDrawAsync(output))).Said);

        // The marks: IMPA's story is real, IMPC's is not, QUAC's filing is not marked yet, and the story code dropped of IMPB's is
        // called real, which the question then missed. Of the waiting orders' three, PULA's is real and BROB's is not.
        string NumberOf(string ticker, string title) => Assert.Single(Query(store, $"SELECT substr(story_id, 1, 10) FROM order_story WHERE ticker = '{ticker}' AND title = '{title}';"));

        var marks = TrialMark.Read(
        [
            $"IMPA\t{NumberOf("IMPA", "Impworth cuts its forecast")}\tbad\tit cut its forecast",
            $"IMPC\t{NumberOf("IMPC", "Impfield cuts its forecast")}\tnot\tsaid for the test",
            $"IMPB\t{NumberOf("IMPB", "Impstead Group cuts its forecast")}\tbad\tsaid for the test",
            $"PULA\t{NumberOf("PULA", "Pulmont cuts its forecast")}\tbad\tit cut its forecast",
            $"BROB\t{NumberOf("BROB", "Broxton cuts it again")}\tnot\tsaid for the test",
        ]);

        var (asked, written) = (model.Requests, EveryRowBut(store));
        var tally = await Step((reader, output) => reader.TrialTallyAsync(marks, null, null, output));
        var lines = tally.Said.Split('\n');

        // Six trades of 9 stories: three stopped by news, one wrongly and one resting on a filing not marked; two with real bad news,
        // one of them missed. QUAA and QUAB are stopped by their results alone.
        Assert.Contains("6 paper trades as the night of 5 Jan 2027 left them, each read by " + LabellerModel + " as if on the morning of its buy, every one whole.", lines);
        Assert.Contains("**Not judged: 1 of the 3 buys it stopped rest on stories no one has marked.**", lines);
        Assert.Contains("| Buys stopped by news, of 6 | 3 | 3 |", lines);
        Assert.Contains("| Of those, stopped wrongly | 1 | 1 |", lines);
        Assert.Contains("| Of the 6 marked, trades with real bad company news | 2 | 2 |", lines);
        Assert.Contains("| Of those, missed | 1 | 1 |", lines);
        Assert.Contains("| Of the 6 marked, rightly stopped | 1 | 1 |", lines);
        Assert.Contains("| Stories and filings read | 9 | 9 |", lines);
        Assert.Contains("Results due within 5 trading days stop 2 buys of the 6, 0 of them stopped by news too. They are in neither count.", lines);
        Assert.Contains("15 orders: every one waiting now. 3 are stopped by news, 1 of them wrongly and 1 resting on stories not marked yet. Their misses are not counted.", lines);
        Assert.Single(lines, line => line.StartsWith("| 1 | IMPB | ", StringComparison.Ordinal) && line.Contains("| dropped by code | open | Real bad news: said for the test |", StringComparison.Ordinal));

        // DRIC's order alone is not answered whole. A tally asks no one, and writes nothing.
        Assert.False(tally.Whole);
        Assert.Equal((asked, 21, 1), (model.Requests, news.Requests, calendar.Requests));
        Assert.Equal(written, EveryRowBut(store));

        // Counted from the night they were picked on, the six stand apart with the orders.
        Assert.Contains(
            "21 orders: every one waiting now, and every trade picked from 4 Jan 2027 on. 6 are stopped by news, 2 of them wrongly and 2 resting on stories not marked yet. Their misses are not counted.",
            (await Step((reader, output) => reader.TrialTallyAsync(marks, OrderReadNight, null, output))).Said.Split('\n'));

        // The whole text of one story, by the start of its number.
        var text = await Step((reader, output) => reader.TrialTextAsync("QUAC", "0000900021-26-000009", output));

        Assert.True(text.Whole);
        Assert.Contains(CutsItsForecast, text.Said, StringComparison.Ordinal);
        Assert.False((await Step((reader, output) => reader.TrialTextAsync("QUAC", "ffffffffff", output))).Whole);
    }

    // A fetch that a stock's news did not answer says so and stops nothing of the rest, and the next asks for that stock alone.
    [Fact]
    public async Task ATrialsFetchCutShortGoesOnWithWhatIsNotKeptYet()
    {
        using var store = await OrderNewsStore();

        NextNight(store);

        var clock = new CallClock(InNewYork(OrderReadDay, 22, 0));
        var refusing = new StockNews(NewsStories(), clock) { Fails = ticker => ticker == "IMPA" ? new ProviderRefusal("busy", transient: true) : null };

        using var first = new StringWriter();
        using var second = new StringWriter();

        Assert.False(await NewsReader(store, clock, refusing, new RulingModel()).TrialFetchAsync(first));
        Assert.Contains("1 of the stocks could not be read whole, and the next fetch asks for them again", first.ToString(), StringComparison.Ordinal);

        clock.Advance(TimeSpan.FromMinutes(5));

        var news = new StockNews(NewsStories(), clock);

        Assert.True(await NewsReader(store, clock, news, new RulingModel()).TrialFetchAsync(second));
        Assert.Equal(["IMPA"], news.Asked.Select(asked => asked.Ticker));

        // A trade whose news is not kept is not read, its results counted all the same: QUAA's that day, QUAB's 3 trading days on,
        // DIPB's 4 and DIPC's 5.
        using var bare = await OrderNewsStore();

        NextNight(bare);

        Assert.False(await NewsReader(bare, clock, new StockNews(NewsStories(), clock), new RulingModel()).TrialReadAsync(TextWriter.Null));
        Assert.Equal(["held|not-read|17", "held|not-read,results|4"], Query(bare, "SELECT state, reasons, COUNT(*) FROM order_news GROUP BY state, reasons ORDER BY reasons;"));
    }
}
