using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;
using EquityBrief.Worker.OrderNews;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the paper trades' answers read over a copy of the store and brought into the store itself. The newest reading's
// alone come over, each under this store's own number for its version of the question, one table takes rows and no row that stood
// moves; without the word nothing is added, and with it nothing is added where another run writes, where the question is another one,
// or where one of the rows stands here already saying something else.
// see: The news question is tried on every paper trade before it stops a buy
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
public partial class FixtureExpectations
{
    static readonly string[] VersionParts =
        ["model", "model_file", "sha256", "size", "modified", "runtime_name", "runtime_version", "question_version", "question_sha256", "base_sha256", "temperature", "seed", "answer_tokens", "context", "written_at", "run_id"];

    // Every part of an answer but the number its version of the question has where it stands.
    const string AnswerParts = "SELECT session_date, slot, index_code, who, ticker, listed, run_id, family, last_day, price, stops, binds, state, reasons, detail, read_at FROM order_news";

    static DateTimeOffset BroughtAt => InNewYork(OrderReadDay, 23, 0);

    static OrderNewsReader ReaderAt(TemporaryStore store, DateTimeOffset at)
    {
        var clock = new CallClock(at);

        return NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel());
    }

    // The store as the night of the 5th left it, with no version of the question written, and a copy of it where the 6 paper trades and
    // the 15 orders waiting were read twice, a minute apart, and the next day's orders once by hand after them.
    static async Task<(TemporaryStore Live, TemporaryStore Copy)> ReadOverACopy()
    {
        var live = await OrderNewsStore(pinned: false);

        NextNight(live);
        live.Execute(string.Join("\n", ListingsOf(OrderReadDay)));

        var copy = live.Copy();

        Assert.True(await ReaderAt(copy, InNewYork(OrderReadDay, 22, 0)).PinAsync(TextWriter.Null));
        Assert.True(await ReaderAt(copy, InNewYork(OrderReadDay, 22, 1)).TrialFetchAsync(TextWriter.Null));

        // One order of the 21 is not answered whole, as its model's answer broke, and a reading says so.
        Assert.False(await ReaderAt(copy, InNewYork(OrderReadDay, 22, 2)).TrialReadAsync(TextWriter.Null));
        Assert.False(await ReaderAt(copy, InNewYork(OrderReadDay, 22, 3)).TrialReadAsync(TextWriter.Null));
        await ReaderAt(copy, InNewYork(OrderReadDay, 22, 4)).ReadAsync(OrderSecondDay, OrderNewsReader.Hand, null, TextWriter.Null);

        return (live, copy);
    }

    // A version of the question like the store's second, one part of it another.
    static string VersionLikeTheSecondBut(string part, string says) =>
        $"INSERT INTO order_news_pin ({string.Join(", ", VersionParts)}) SELECT {string.Join(", ", VersionParts.Select(one => one == part ? says : one))} FROM order_news_pin WHERE id = 2;";

    static string AnotherQuestionsVersion() => RowOf(
        "order_news_pin",
        ("id", 1), ("model", "m"), ("model_file", "f"), ("sha256", "h"), ("size", 1), ("modified", "2026-12-01T00:00:00Z"), ("runtime_name", "r"), ("runtime_version", "1"), ("question_version", 1), ("question_sha256", "q"),
        ("base_sha256", "q"), ("temperature", 0), ("seed", 1), ("answer_tokens", 1), ("context", 1), ("written_at", "2026-12-01T00:00:00Z"), ("run_id", "constructed"));

    static string[] SaidIn(string output) => output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // Each paper trade of the report's page with its cause and whether anything was known before its buy.
    static async Task<string[]> CausesOnThePage(HttpClient client) =>
    [
        .. RowsOf(await client.GetStringAsync("/screens/paper/worth"))
            .Select(row => (Ticker: row.Groups["key"].Value.Split('|')[1], Words: row.Groups["words"].Value.Split(' ')))
            .OrderBy(row => row.Ticker, StringComparer.Ordinal)
            .Select(row => $"{row.Ticker} {row.Words[4]} {row.Words[5]}"),
    ];

    [Fact]
    public async Task TheNewestReadingOverACopyIsBroughtUnderThisStoresVersionAndNoOtherRowMoves()
    {
        var (live, copy) = await ReadOverACopy();

        using var closing = live;
        using var closingToo = copy;

        live.Execute(AnotherQuestionsVersion());
        Assert.True(await ReaderAt(live, InNewYork(OrderReadDay, 22, 30)).PinAsync(TextWriter.Null));

        const string Older = "order-news-20270106T030200Z";
        const string Newest = "order-news-20270106T030300Z";

        Assert.Equal([$"{Older}|trade|1|21", $"{Newest}|trade|1|21", "order-news-20270106T030400Z|hand|1|16"], Query(copy, "SELECT run_id, slot, pin, COUNT(*) FROM order_news GROUP BY run_id, slot, pin ORDER BY run_id;"));

        using var host = new Reading.ReadSurface.Host(live.Root, FixedClock.At(BroughtAt, SessionZones.UnitedStates));
        using var client = host.CreateClient();

        // Nobody has read the six trades' news here, and none of them moved from the price it was bought at but by its costs.
        Assert.Equal(["IMPA own unknown", "IMPB own unknown", "IMPC own unknown", "QUAA own unknown", "QUAB own unknown", "QUAC own unknown"], await CausesOnThePage(client));

        // Without the word: what would be added, and nothing added.
        var (whole, others) = (EveryRowBut(live), EveryRowBut(live, "order_news"));
        var plan = await OrderNewsSays(live, BroughtAt, "--answers-from", copy.Root);

        Assert.Equal((0, string.Empty, 0), (plan.Code, plan.Refused, plan.Asked));
        Assert.Equal(
            [
                $"order-news: the copy's newest reading of the paper trades is {Newest}, of 21 answers; its version 1 of the question is version 2 here",
                "order-news: 21 to add, and 0 standing here already just as they are",
                "order-news: nothing is added without '--word'",
            ],
            SaidIn(plan.Said));
        Assert.Equal(whole, EveryRowBut(live));

        // With it, the 21 of the newest reading as they stand in the copy, under this store's version, and no other table's row moved.
        var added = await OrderNewsSays(live, BroughtAt, "--answers-from", copy.Root, "--word");

        Assert.Equal((0, string.Empty, 0), (added.Code, added.Refused, added.Asked));
        Assert.Equal("order-news: 21 added, and nothing that stood here changed", SaidIn(added.Said)[^1]);
        Assert.Equal([$"{Newest}|trade|0|2|21"], Query(live, "SELECT run_id, slot, binds, pin, COUNT(*) FROM order_news GROUP BY run_id, slot, binds, pin;"));
        Assert.Equal(Query(copy, AnswerParts + $" WHERE run_id = '{Newest}' ORDER BY ticker;"), Query(live, AnswerParts + " ORDER BY ticker;"));
        Assert.Equal(others, EveryRowBut(live, "order_news"));

        // And the page reads them: results due of the two that reported within 5 trading days, and bad company news of the other three.
        Assert.Equal(["IMPA news known", "IMPB own unknown", "IMPC news known", "QUAA results known", "QUAB results known", "QUAC news known"], await CausesOnThePage(client));

        // A second time there is nothing to add.
        var standing = EveryRowBut(live);
        var again = await OrderNewsSays(live, BroughtAt, "--answers-from", copy.Root, "--word");

        Assert.Equal(0, again.Code);
        Assert.Equal(["order-news: 0 to add, and 21 standing here already just as they are", "order-news: 0 added, and nothing that stood here changed"], SaidIn(again.Said)[1..]);
        Assert.Equal(standing, EveryRowBut(live));
    }

    [Fact]
    public async Task NothingIsBroughtFromNoCopyUnderAnotherQuestionBesideARunThatWritesOrOverARowThatSaysSomethingElse()
    {
        var (live, copy) = await ReadOverACopy();

        using var closing = live;
        using var closingToo = copy;
        using var unread = live.Copy();

        async Task Refuses(TemporaryStore store, string folder, string why)
        {
            var standing = EveryRowBut(store);
            var refused = await OrderNewsSays(store, BroughtAt, "--answers-from", folder, "--word");

            Assert.Equal((1, "order-news: " + why, 0), (refused.Code, refused.Refused.Trim(), refused.Asked));
            Assert.Equal(standing, EveryRowBut(store));
        }

        await Refuses(live, copy.Root, OrderNewsReader.NoPin + ", so nothing is brought");

        live.Execute(AnotherQuestionsVersion());
        await Refuses(live, copy.Root, OrderNewsReader.AnotherQuestion + ", so nothing is brought");

        Assert.True(await ReaderAt(live, InNewYork(OrderReadDay, 22, 30)).PinAsync(TextWriter.Null));

        // No store in the folder, this store itself, and a copy nobody read the trades over.
        var nowhere = Path.Combine(copy.Root, "nowhere");

        await Refuses(live, nowhere, $"no store stands in '{nowhere}', so nothing is brought");
        await Refuses(live, live.Root, $"'{live.Root}' holds this store itself, and rows are brought from a copy of it, so nothing is brought");
        await Refuses(live, unread.Root, OrderNewsReader.NoReading + ", so nothing is brought");

        // Each part the question is asked by, another; and each part that is not one of them, another, which refuses nothing.
        foreach (var part in new[] { "model", "model_file", "sha256", "question_sha256", "base_sha256" })
        {
            live.Execute(VersionLikeTheSecondBut(part, "'another'"));
            await Refuses(live, copy.Root, OrderNewsReader.AnotherQuestion + ", so nothing is brought");
        }

        foreach (var part in new[] { "size", "question_version", "seed", "answer_tokens", "context" })
        {
            live.Execute(VersionLikeTheSecondBut(part, part + " + 1"));
            await Refuses(live, copy.Root, OrderNewsReader.AnotherQuestion + ", so nothing is brought");
        }

        foreach (var (part, says) in new[] { ("modified", "'2026-12-02T00:00:00Z'"), ("runtime_name", "'another'"), ("runtime_version", "'another'"), ("written_at", "'2027-01-05T00:00:00Z'") })
        {
            live.Execute(VersionLikeTheSecondBut(part, says));

            var plan = await OrderNewsSays(live, BroughtAt, "--answers-from", copy.Root);

            Assert.Equal((0, string.Empty), (plan.Code, plan.Refused));
        }

        // While another run writes: with the word nothing is added, and without it what would be is still said.
        foreach (var (verb, words) in new[] { ("fill-check", "the fill check"), ("judge-pick", "the AI stock picker") })
        {
            using (OtherRun(live.Root, RunningWork.FolderName, verb))
            {
                await Refuses(live, copy.Root, $"nothing is added while another run writes the store, which {words} is doing");
                Assert.Equal(0, (await OrderNewsSays(live, BroughtAt, "--answers-from", copy.Root)).Code);
            }
        }

        // One of the rows standing here already just as it is, and then another at another price: the twenty others are not added either.
        void Stands(string ticker, string price) => live.Execute(
            $"ATTACH DATABASE '{copy.DatabaseFile}' AS copy; INSERT INTO order_news SELECT session_date, slot, index_code, who, ticker, listed, run_id, family, last_day, {price}, stops, binds, state, reasons, detail, "
            + $"(SELECT MAX(id) FROM order_news_pin), read_at FROM copy.order_news WHERE slot = 'trade' AND ticker = '{ticker}' AND run_id = (SELECT MAX(run_id) FROM copy.order_news WHERE slot = 'trade'); DETACH DATABASE copy;");

        Stands("IMPA", "price");
        Assert.Equal("order-news: 20 to add, and 1 standing here already just as they are", SaidIn((await OrderNewsSays(live, BroughtAt, "--answers-from", copy.Root)).Said)[1]);

        Stands("PULC", "'51.00'");
        await Refuses(live, copy.Root, "a row stands here already under 2027-01-06|trade|SML|Bounce in an uptrend on the S&P 600|PULC|2026-12-21|order-news-20270106T030300Z that says something else of price, so nothing is added");

        // The command takes a folder and the word alone.
        foreach (var wrong in new[] { new[] { "--answers-from" }, ["--answers-from", "--word"], ["--answers-from", copy.Root, "--now"], ["--answers-from", copy.Root, "--paper-trades"], ["--answers-from", copy.Root, copy.Root] })
        {
            var said = await OrderNewsSays(live, BroughtAt, wrong);

            Assert.Equal((1, 0), (said.Code, said.Asked));
        }
    }
}
