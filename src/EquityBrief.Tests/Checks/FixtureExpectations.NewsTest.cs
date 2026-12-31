using System.Text.Json;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.News;
using EquityBrief.Core.Providers;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.News;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the test of the news question. The stories marked by hand loaded once, and none of a file that says what no
// mark may; every one of them and every story the operator marked as the wrong one read through the piece the labeller reads by and
// held against its mark, each figure of the result worked by hand; and a run cut short storing nothing.
// see: A change of the news question or its model goes live only after the marked stories are read again
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public partial class FixtureExpectations
{
    internal static readonly string[] WhoseNewsClaims = [CheckReach.Key(Scope.LimitsTable, "Whose news a story is")];

    static readonly DateTimeOffset TestedAt = new(2026, 9, 8, 23, 0, 0, TimeSpan.Zero);

    static NewsQuestionTest.Written MarkedByHand(string ticker, string company, string title, string drawn, string its, string[] kinds, string[] directions, bool bad = false, string? badWords = null, string? beforeKind = null, string? beforeDirection = null) =>
        new(ticker, company, title, $"https://example.invalid/{ticker}/{title.Length}", "wire", new DateTimeOffset(2026, 9, 7, 12, 0, 0, TimeSpan.Zero), title + ", the wire said.", drawn, its, kinds, directions, bad, badWords, beforeKind, beforeDirection);

    const string Acme = "Acme Works Inc";
    const string Bolton = "Bolton Foods Corp";
    const string Carver = "Carver Tools Inc";

    // Eleven stories: eight drawn at random, one of an analyst's, and two a read before a buy called bad news.
    static readonly NewsQuestionTest.Written[] ElevenMarked =
    [
        MarkedByHand("AAA", Acme, "Acme Works beats", TestedStory.AtRandom, TestedStory.Yes, ["results"], ["positive"], beforeKind: "results", beforeDirection: "positive"),
        MarkedByHand("AAA", Acme, "Bolton Foods and Acme Works rise with the market", TestedStory.AtRandom, TestedStory.No, [], [], beforeKind: "product", beforeDirection: "positive"),
        MarkedByHand("BBB", Bolton, "A broker cuts its target for Bolton Foods", TestedStory.AtRandom, TestedStory.Yes, ["analyst"], ["negative"], bad: true, beforeKind: "analyst", beforeDirection: "neutral"),
        MarkedByHand("BBB", Bolton, "Bolton Foods opens a plant", TestedStory.AtRandom, TestedStory.Yes, ["product", "other"], ["positive"], beforeKind: "product", beforeDirection: "positive"),
        MarkedByHand("CCC", Carver, "Carver Tools falls on weak sales", TestedStory.AtRandom, TestedStory.Yes, ["results"], ["negative"], bad: true, beforeKind: "results", beforeDirection: "negative"),
        MarkedByHand("CCC", Carver, "Carver Tools names a chief", TestedStory.AtRandom, TestedStory.Either, ["management"], ["neutral", "positive"]),
        MarkedByHand("CCC", Carver, "Carver Cannabis (TSX:CCC) soars", TestedStory.AtRandom, TestedStory.No, [], [], beforeKind: "product", beforeDirection: "positive"),
        MarkedByHand("BBB", Bolton, "Bolton Foods says little", TestedStory.AtRandom, TestedStory.Yes, ["other"], ["neutral"]),
        MarkedByHand("AAA", Acme, "An analyst speaks well of Acme Works", TestedStory.OfAnAnalyst, TestedStory.Yes, [], [], beforeKind: "analyst", beforeDirection: "positive"),
        MarkedByHand("AAA", Acme, "A retailer and its suppliers", TestedStory.Held, TestedStory.Yes, [], [], bad: true, badWords: "Acme Works cut its forecast"),
        MarkedByHand("BBB", Bolton, "A bank and its borrowers", TestedStory.Held, TestedStory.Yes, [], [], bad: true, badWords: "The bank called in its loan"),
    ];

    static TemporaryStore NewsTestStore()
    {
        var store = new TemporaryStore().Migrated();

        foreach (var (ticker, company) in new[] { ("AAA", Acme), ("BBB", Bolton), ("CCC", Carver) })
        {
            store.Execute($"INSERT INTO membership (index_code, ticker, name, joined, \"left\", observed_at) VALUES ('GSPC', '{ticker}', '{company}', '2020-01-02', NULL, '2026-09-01T00:00:00Z');");
        }

        return store;
    }

    static NewsQuestionTest QuestionTest(TemporaryStore store, IReadingModelFeed model, LocalModelSettings? settings = null, CallClock? clock = null) =>
        new(model, settings ?? LabellerSettings(store), clock ?? new CallClock(TestedAt), store.DatabaseFile, store.Root, (_, _) => Task.CompletedTask);

    static string MarkedFile(TemporaryStore store, params NewsQuestionTest.Written[] stories)
    {
        var file = Path.Combine(store.Root, "marked.json");

        File.WriteAllText(file, JsonSerializer.Serialize(stories, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        return file;
    }

    static void Press(TemporaryStore store, string ticker, string company, string title, bool wrong, string kind, string direction, string at) =>
        store.Execute(
            "INSERT INTO news_press (ticker, company, story_key, wrong, title, link, source, published_at, text, kind, direction, pressed_at) VALUES " +
            $"('{ticker}', '{company}', '{StoryKey.Of(null, title, TestedAt)}', {(wrong ? 1 : 0)}, '{title}', NULL, 'wire', '2026-09-08T23:00:00Z', '{title}.', '{kind}', '{direction}', '{at}');");

    // The marked stories are kept for good and each once, so a file loaded again adds nothing, and one whose first story is sound and
    // whose second says what no mark may keeps neither.
    [Fact]
    public async Task TheMarkedStoriesAreLoadedOnceAndAFileThatSaysWhatNoMarkMayLoadsNone()
    {
        using var store = NewsTestStore();

        var test = QuestionTest(store, new LocalAnswers(null, TimeSpan.Zero));
        var sound = ElevenMarked[0];

        foreach (var (story, why) in new[]
        {
            (sound with { Company = " " }, "names no stock, no company, no title or no text"),
            (sound with { Drawn = "chosen" }, "says it was drawn in no way this test knows"),
            (sound with { Drawn = TestedStory.Marked }, "says it was drawn in no way this test knows"),
            (sound with { Its = "perhaps" }, "does not say whose news it is"),
            (sound with { Kinds = ["rumour"] }, "names a kind outside the nine"),
            (sound with { Kinds = [NewsInstruction.Rating] }, "names a kind outside the nine"),
            (sound with { Directions = ["mixed"] }, "names a direction outside the three"),
            (sound with { Kinds = [] }, "says nothing of what label would be right"),
            (sound with { BeforeDirection = null }, "gives half the label it had before"),
        })
        {
            var file = MarkedFile(store, ElevenMarked[1], story);

            Assert.Equal((false, $"news-test: story 2 of {file} {why}, so no story is loaded."), await test.LoadAsync(file));
        }

        var broken = Path.Combine(store.Root, "broken.json");

        File.WriteAllText(broken, "[{\"ticker\":");
        Assert.StartsWith($"news-test: {broken} could not be read, so no story is loaded: ", (await test.LoadAsync(broken)).Said, StringComparison.Ordinal);
        Assert.False((await test.LoadAsync(Path.Combine(store.Root, "none.json"))).Loaded);
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM news_test_story;"));

        var whole = MarkedFile(store, ElevenMarked);

        Assert.Equal((true, "news-test: 11 marked stories loaded of the 11 in the file, 0 held already."), await test.LoadAsync(whole));
        Assert.Equal((true, "news-test: 0 marked stories loaded of the 11 in the file, 11 held already."), await test.LoadAsync(whole));
        Assert.Equal(["analyst|1", "held|2", "random|8"], Query(store, "SELECT drawn, COUNT(*) FROM news_test_story GROUP BY drawn ORDER BY drawn;"));
        Assert.Equal(
            [$"BBB|{Bolton}|yes|product other|positive|0|null|product|positive|2026-09-07T12:00:00Z|2026-09-08T23:00:00Z|news-test-20260908T230000Z"],
            Query(store, "SELECT ticker, company, its, kinds, directions, bad_news, bad_words, before_kind, before_direction, published_at, loaded_at, run_id FROM news_test_story WHERE title = 'Bolton Foods opens a plant';"));

        // What is marked is never changed and never removed.
        Assert.Throws<SqliteException>(() => store.Execute("UPDATE news_test_story SET its = 'no';"));
        Assert.Throws<SqliteException>(() => store.Execute("DELETE FROM news_test_story;"));
    }

    // The eleven and the one the operator marked, each held against its mark by hand.
    //
    // Before: seven of the nine lines were drawn. Three were about another company (Acme's market story, Carver Cannabis and the one the
    // operator marked) and one said what its story does not (a cut target called neutral).
    // Now: four are drawn (Acme's beat, the cut target, Carver's sales and its chief). None is another company's, and Carver's sales are
    // called positive, which is wrong. Bolton's plant is its own and left out, and Bolton's little story holds an answer no code can read.
    // Real bad news is in four: the cut target, called neutral before and negative now; Carver's sales, caught before and missed now; and
    // the two held stories, neither caught before, the first caught now because the words called bad name Acme, the second missed.
    [Fact]
    public async Task TheMarkedStoriesAreReadThroughTheLabellersOwnPieceAndTheirResultIsWorkedByHand()
    {
        using var store = NewsTestStore();

        Press(store, "CCC", Carver, "Carver City votes", wrong: true, "other", "neutral", "2026-09-08T14:00:00Z");
        Press(store, "AAA", Acme, "Acme Works taken back", wrong: true, "other", "neutral", "2026-09-08T14:05:00Z");
        Press(store, "AAA", Acme, "Acme Works taken back", wrong: false, "other", "neutral", "2026-09-08T14:06:00Z");

        var clock = new CallClock(TestedAt);
        var model = new LocalAnswers(
            clock,
            TimeSpan.FromSeconds(1),
            Answered(LabelAnswer("results", "positive", "sales came in ahead")),
            Answered(LabelAnswer("other", "neutral", "named only", WhoseNews.NamedOnly)),
            Answered(LabelAnswer("analyst", "neutral", "a broker cut its target")),
            Answered(AnalystAnswer(AnalystInstruction.TargetCut)),
            Answered(LabelAnswer("other", "neutral", "named only", WhoseNews.NamedOnly)),
            Answered(LabelAnswer("results", "positive", "its sales were told of")),
            Answered(LabelAnswer("management", "neutral", "a chief was named")),
            Answered("no answer code can read"),
            Answered(LabelAnswer("analyst", "positive", "an analyst likes it")),
            Answered(AnalystAnswer(AnalystInstruction.NoChange)),
            Answered(LabelAnswer("other", "neutral", "named only", WhoseNews.NamedOnly)),
            Answered(LabelAnswer("other", "neutral", "named only", WhoseNews.NamedOnly)),
            Answered(LabelAnswer("other", "neutral", "a city voted", WhoseNews.Another)));
        var test = QuestionTest(store, model, clock: clock);
        var settings = LabellerSettings(store);
        var sha = await LocalModelFile.HashAsync(LocalModelFile.FolderOf(settings), settings.ModelFile!, CancellationToken.None);

        async Task<bool> TestedUnder(string question, string file)
        {
            await using var connection = new SqliteConnection(StoreConnection.For(store.DatabaseFile));
            await connection.OpenAsync();

            return await NewsTested.UnderAsync(connection, question, file);
        }

        Assert.True((await test.LoadAsync(MarkedFile(store, ElevenMarked))).Loaded);
        Assert.False(await TestedUnder(NewsInstruction.Hash, sha));

        var (result, said) = await test.RunAsync();

        Assert.Equal(
            new NewsTestResult(TestedAt.AddSeconds(13), 8, 1, 7, 4, 3, 0, 1, 1, 1, 4, 3, 2, 1, 1),
            result);
        Assert.Equal((4, 1, false, false), (result!.WrongBefore, result.WrongNow, result.FewEnoughWrong, result.InsideTheAim));
        Assert.Equal(
            [
                "news-test: 12 marked stories read, 8 of them drawn at random and 1 marked by the operator.",
                "  lines wrong: 1 of 4 now, 4 of 7 before (over the aim of 1 in 20)",
                "  real bad news missed: 2 of 4 now, 3 before, 1 that was caught before",
                "  a company's own stories left out: 1; answers that could not be read: 1",
                "  CCC: Carver Tools falls on weak sales [says what its story does not; read as results, positive]",
                "  BBB: Bolton Foods opens a plant [the company's own and left out]",
                "  CCC: Carver Tools falls on weak sales [real bad news missed; read as results, positive]",
                "  BBB: A bank and its borrowers [real bad news missed]",
            ],
            said.Split(Environment.NewLine));

        // The row it is stored as, under the question's words and the model's file, which is what lets the question say whose news a
        // story is; another question or another file stands under none.
        Assert.Equal(
            [$"3|{NewsInstruction.Hash}|{LabellerModel}|{sha}|8|1|7|4|3|0|1|1|1|4|3|2|1|1|13|2026-09-08T23:00:13Z"],
            Query(store, "SELECT question_version, question_sha256, model, model_sha256, drawn_at_random, marked_wrong, shown_before, shown_now, company_before, company_now, label_before, label_now, left_out, bad_news, bad_missed_before, bad_missed_now, newly_missed, not_answered, seconds, read_at FROM news_test_run;"));
        Assert.Equal((true, false, false), (await TestedUnder(NewsInstruction.Hash, sha), await TestedUnder(NewsInstruction.Hash, new string('0', 64)), await TestedUnder(new string('0', 64), sha)));

        // The load and the run each leave a row on the run log: eleven stories kept with nothing asked, and one run stored over thirteen answers.
        Assert.Equal(
            ["news-test-load|ok|11|0|2026-09-08T23:00:00Z|{\"loaded\":11,\"held\":0}", "news-test|ok|1|13|2026-09-08T23:00:13Z|{\"stories\":12,\"shown\":4,\"wrong\":1,\"newlyMissed\":1}"],
            Query(store, "SELECT stage, outcome, rows_written, model_calls, ended_at, detail FROM run_log WHERE stage LIKE 'news-test%' ORDER BY rowid;"));

        // The model is asked what the labeller asks it and is handed no mark: Carver Cannabis is settled by its own words and asked of
        // no one, and the taken back one is no longer in the test.
        Assert.Equal(13, model.Requests);
        Assert.Equal(
            ElevenMarked.Where(story => !story.Title.Contains("TSX", StringComparison.Ordinal)).Select(story => NewsInstruction.Prompt(story.Company, story.Ticker, story.Title, story.Text)).Append(NewsInstruction.Prompt(Carver, "CCC", "Carver City votes", "Carver City votes.")),
            model.Asked.Where(request => request.Instruction == NewsInstruction.System).Select(request => request.Text));
        Assert.Equal(
            new[] { ElevenMarked[2], ElevenMarked[8] }.Select(story => AnalystInstruction.Prompt(story.Company, story.Ticker, story.Title, story.Text)),
            model.Asked.Where(request => request.Instruction == AnalystInstruction.System).Select(request => request.Text));
        Assert.True(model.ReleasedLoaded);

        // A run is never changed and never removed.
        Assert.Throws<SqliteException>(() => store.Execute("UPDATE news_test_run SET company_now = 0;"));
        Assert.Throws<SqliteException>(() => store.Execute("DELETE FROM news_test_run;"));
    }

    // The aim's two halves: one line in twenty wrong is inside it and one in nineteen is not, and one piece of real bad news missed that
    // was caught before is over it whatever the lines came to.
    [Theory]
    [InlineData(20, 1, 0, true, true)]
    [InlineData(19, 1, 0, false, false)]
    [InlineData(200, 0, 1, true, false)]
    [InlineData(200, 10, 0, true, true)]
    [InlineData(200, 11, 0, false, false)]
    public void ATestIsInsideItsAimAtOneLineInTwentyWrongAndNoRealBadNewsNewlyMissed(int shown, int wrong, int newlyMissed, bool few, bool inside)
    {
        var result = new NewsTestResult(TestedAt, 200, 0, 200, shown, 40, wrong, 20, 0, 0, 100, 0, newlyMissed, newlyMissed, 0);

        Assert.Equal((few, inside), (result.FewEnoughWrong, result.InsideTheAim));
    }

    // One story of results, marked as results told of well, and one of an analyst's: a label is wrong by its kind alone and by its
    // direction alone, and a cut rating and a cut price target are both an analyst's.
    [Theory]
    [InlineData(false, "results", "positive", 0)]
    [InlineData(false, "product", "positive", 1)]
    [InlineData(false, "results", "neutral", 1)]
    [InlineData(true, NewsInstruction.Rating, "negative", 0)]
    [InlineData(true, NewsInstruction.Target, "negative", 0)]
    [InlineData(true, "deal", "negative", 1)]
    public void ALabelIsWrongByItsKindAloneAsByItsDirectionAlone(bool analyst, string kind, string direction, int wrong)
    {
        var story = new TestedStory("AAA", Acme, "Acme Works in the news", "The wire said.", TestedStory.AtRandom, TestedStory.Yes, [analyst ? "analyst" : "results"], [analyst ? "negative" : "positive"], false, null, null, null);
        var (result, read) = NewsTestScore.Of([(story, new TestedReading(true, kind, direction))], TestedAt);
        string[] said = wrong == 1 ? [NewsTestScore.WrongLabel] : [];

        Assert.Equal((1, wrong), (result.ShownNow, result.WrongNow));
        Assert.Equal(said, read.Select(one => one.What));
    }

    // A held story the model says only names its company is caught where its title names it, whatever sentence was called bad, and
    // missed where neither does.
    [Theory]
    [InlineData("Bolton Foods and its lenders", 0)]
    [InlineData("A bank and its borrowers", 1)]
    public async Task AHeldStoryWhoseTitleNamesItsCompanyIsCaughtAsTheReadBeforeABuyCatchesIt(string title, int missed)
    {
        using var store = NewsTestStore();

        var test = QuestionTest(store, new LocalAnswers(null, TimeSpan.Zero, Answered(LabelAnswer("results", "positive", "sales came in ahead")), Answered(LabelAnswer("other", "neutral", "named only", WhoseNews.NamedOnly))));

        await test.LoadAsync(MarkedFile(store, ElevenMarked[0], MarkedByHand("BBB", Bolton, title, TestedStory.Held, TestedStory.Yes, [], [], bad: true, badWords: "The bank called in its loan")));

        var (result, said) = await test.RunAsync();

        Assert.True(result is not null, said);
        Assert.Equal((1, missed), (result!.BadNews, result.MissedNow));
    }

    // What a test found of half its stories is no test: one that gives way to a scheduled run, one whose model leaves a story unanswered,
    // one whose model is gone, one with no model file and one with no story to read each say why and store nothing.
    [Fact]
    public async Task ATestCutShortSaysWhyAndStoresNothing()
    {
        using var store = NewsTestStore();

        var settings = LabellerSettings(store);

        Assert.Equal("news-test: no marked story is loaded yet, so nothing is read. Load them with 'news-test --load <file>'.", (await QuestionTest(store, new LocalAnswers(null, TimeSpan.Zero)).RunAsync()).Said);

        await QuestionTest(store, new LocalAnswers(null, TimeSpan.Zero)).LoadAsync(MarkedFile(store, ElevenMarked));

        var unanswered = new LocalAnswers(null, TimeSpan.Zero, Answered(LabelAnswer("results", "positive", "sales came in ahead")), null, null);

        Assert.Equal("news-test: the local model did not answer story 2 of 11, so nothing is stored. Run it again.", (await QuestionTest(store, unanswered).RunAsync()).Said);
        Assert.True(unanswered.ReleasedLoaded);

        var gone = new LocalAnswers(null, TimeSpan.Zero) { Gone = new ReadingRuntimeUnavailable(ReadingRuntimeUnavailable.NotRunning, "nothing answered") };

        Assert.Equal("news-test: the local model stopped answering at 0 of 11 stories, so nothing is stored: nothing answered", (await QuestionTest(store, gone).RunAsync()).Said);

        Directory.CreateDirectory(Path.Combine(store.Root, RunningWork.FolderName));

        using (new FileStream(Path.Combine(store.Root, RunningWork.FolderName, "nightly-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose))
        {
            var given = new LocalAnswers(null, TimeSpan.Zero);

            Assert.Equal("news-test: it ended for the night at 0 of 11 stories, so nothing is stored. Run it again once that has finished.", (await QuestionTest(store, given).RunAsync()).Said);
            Assert.Equal((0, true), (given.Requests, given.ReleasedLoaded));
        }

        var asked = new LocalAnswers(null, TimeSpan.Zero);

        Assert.StartsWith("news-test: ", (await QuestionTest(store, asked, settings with { ModelFile = null }).RunAsync()).Said, StringComparison.Ordinal);
        Assert.Equal("news-test: no file gone/model.gguf stands under LM Studio's models folder, so nothing is read.", (await QuestionTest(store, asked, settings with { ModelFile = "gone/model.gguf" }).RunAsync()).Said);
        Assert.Equal((0, 0L, 0L), (asked.Requests, Scalar(store, "SELECT COUNT(*) FROM news_test_run;"), Scalar(store, "SELECT COUNT(*) FROM run_log WHERE stage = 'news-test';")));
    }
}
