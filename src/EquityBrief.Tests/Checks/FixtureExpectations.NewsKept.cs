using System.Globalization;
using System.Text;
using EquityBrief.Core.News;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Judge;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.News;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// The stored stories and their labels are kept for good, and everything that reads news reads the newest 31 days of them. Each
// reader is asked twice: over a store holding older stories and labels, and over a copy with those taken out, as the night left the
// store while it still dropped them. The two answers are the same. What may be deleted, and what the stories come to, are worked by
// hand.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
public partial class FixtureExpectations
{
    const string StoriesFromBeforeTheDaysRead = "FROM news_article WHERE session_date < (SELECT date(MAX(session_date), '-31 day') FROM news_article)";

    internal static void StoryStored(TemporaryStore store, string ticker, string id, string title, string published, string stored, string admissibility = Admissibility.Accepted) =>
        store.Execute(
            "INSERT INTO news_article (ticker, article_id, link, title, source, published_at, text, length, admissibility, session_date) VALUES " +
            $"('{ticker}', '{id}', 'https://example.invalid/{id}', '{title}', 'wire', '{published}', 'The company said so in a statement.', 36, '{admissibility}', '{stored}');");

    internal static void StoryLabelled(TemporaryStore store, string ticker, string id, string direction, string labelled, string profile = "gemma-4", int version = NewsInstruction.Version,string kind = "results") =>
        store.Execute(
            "INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) VALUES " +
            FormattableString.Invariant($"('{ticker}', '{id}', '{profile}', {version}, 'the model that read it', 'labelled', NULL, '{kind}', '{direction}', 'The company said so.', '{labelled}', 'label-news-older');"));

    // A copy of a store with the stories from before the days still read and their labels taken out, which the store now refuses to
    // do, so its two triggers go from the copy first.
    internal static TemporaryStore WithoutItsOlderStories(TemporaryStore store)
    {
        var copy = store.Copy();

        Assert.True(Scalar(copy, $"SELECT COUNT(*) {StoriesFromBeforeTheDaysRead};") > 0, "the store holds no older story, so a copy without them shows nothing");
        copy.Execute(
            "DROP TRIGGER news_article_is_kept; DROP TRIGGER news_label_is_kept; " +
            $"DELETE {StoriesFromBeforeTheDaysRead}; " +
            "DELETE FROM news_label WHERE NOT EXISTS (SELECT 1 FROM news_article a WHERE a.ticker = news_label.ticker AND a.article_id = news_label.article_id);");

        return copy;
    }

    static readonly string[] EveryStoryAndLabel =
    [
        "SELECT ticker || '|' || article_id || '|' || link || '|' || title || '|' || source || '|' || published_at || '|' || text || '|' || length || '|' || admissibility || '|' || session_date FROM news_article ORDER BY ticker, article_id;",
        "SELECT ticker || '|' || article_id || '|' || profile || '|' || instruction_version || '|' || model || '|' || outcome || '|' || COALESCE(kind, '') || '|' || COALESCE(direction, '') || '|' || COALESCE(reason, '') || '|' || labelled_at || '|' || run_id FROM news_label ORDER BY ticker, article_id, profile, instruction_version;",
    ];

    // A story five months old with its label, and one whose answer could not be read: the night that counts the news, the labeller's
    // run, its batch and its asking again each leave every row as it was stored, and the store itself refuses to delete a story or
    // a label. An answer that could not be read is the one row that may go.
    [Fact]
    public async Task NoStoryAndNoLabelIsEverDeletedForItsAge()
    {
        using var store = await NewsStore();
        var settings = LabellerSettings(store);

        PinFor(store, settings);
        StoryStored(store, "ZZB", "o1", "ZZB in the spring", "2026-04-07T12:00:00Z", "2026-04-07");
        StoryLabelled(store, "ZZB", "o1", "positive", "2026-04-08T04:00:00Z");
        StoryStored(store, "ZZC", "o2", "ZZC in the spring", "2026-04-07T12:00:00Z", "2026-04-07");
        store.Execute(
            "INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) VALUES " +
            FormattableString.Invariant($"('ZZC', 'o2', 'gemma-4', {NewsInstruction.Version}, 'm', 'unreadable', '{NewsInstruction.NotOneSentence}', NULL, NULL, NULL, '2026-04-08T04:00:00Z', 'label-news-older');"));

        var before = EveryStoryAndLabel.Select(rows => TextRows(store, rows)).ToArray();
        var clock = new CallClock(new DateTimeOffset(2026, 9, 9, 0, 30, 0, TimeSpan.Zero));
        var counted = await new NewsPulseCounter(new MarketsNews(clock), clock, store.DatabaseFile).RunAsync("GSPC", new DateOnly(2026, 9, 8), "pulse-kept");

        Assert.Equal((0, 0), (counted.ArticlesStored, counted.RowsDropped));

        var replies = Enumerable.Repeat<ReadingReply?>(Answered(Good), 12).ToArray();

        Assert.Equal(0, await Labeller(store, new LocalAnswers(null, TimeSpan.Zero), settings, clock: clock).AskAgainNotOneSentenceAsync());
        await Labeller(store, new LocalAnswers(null, TimeSpan.Zero, replies), settings, clock: clock).RunAsync(new DateOnly(2026, 9, 8), "label-news-kept");
        await Labeller(store, new LocalAnswers(null, TimeSpan.Zero, replies), settings, clock: clock).EveryStoryAsync(clock.UtcNow.AddHours(1), "label-news-all-kept");

        foreach (var (rows, held) in EveryStoryAndLabel.Zip(before))
        {
            Assert.Subset(TextRows(store, rows).ToHashSet(StringComparer.Ordinal), held.ToHashSet(StringComparer.Ordinal));
        }

        // Every admitted story still read holds a label now, and neither older story was asked about.
        Assert.Equal(["b1", "b2", "c1", "d1"], TextRows(store, "SELECT article_id FROM news_label WHERE run_id LIKE 'label-news%kept' ORDER BY article_id;"));

        foreach (var (statement, said) in new[]
        {
            ("DELETE FROM news_article WHERE article_id = 'o1';", "a stored story is kept for good"),
            ("DELETE FROM news_article WHERE session_date < '2026-08-08';", "a stored story is kept for good"),
            ("DELETE FROM news_label WHERE article_id = 'o1';", "a story's label is kept for good"),
            ("DELETE FROM news_label;", "a story's label is kept for good"),
        })
        {
            Assert.Contains(said, Assert.ThrowsAny<SqliteException>(() => store.Execute(statement)).Message, StringComparison.Ordinal);
        }

        store.Execute("DELETE FROM news_label WHERE article_id = 'o2';");
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM news_label WHERE article_id = 'o2';"));
    }

    // What the labeller asks over a store holding older stories: one of the spring, which a batch over every story would reach; one
    // stored before the days read and stamped inside the night's thirty, which the night's list and the rest of the members would;
    // one of a member holding nothing else; one refused and one labelled, which the run counts; and one whose answer could not be
    // read, which asking again would forget. Each is asked about as little as if it were not stored.
    [Theory]
    [InlineData("the night")]
    [InlineData("the batch")]
    [InlineData("asking again")]
    public async Task TheLabellersWorkIsTheSameWithOlderStoriesStoredAsWithout(string run)
    {
        using var store = await NewsStore();

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', 'ZZE', NULL, NULL, '2026-09-01T00:00:00Z');");
        StoryStored(store, "ZZB", "o1", "ZZB in the spring", "2026-04-07T12:00:00Z", "2026-04-07");
        StoryStored(store, "ZZB", "o2", "ZZB stamped ahead", "2026-08-12T12:00:00Z", "2026-08-07");
        StoryStored(store, "ZZE", "o3", "ZZE stamped ahead", "2026-08-12T12:00:00Z", "2026-08-07");
        StoryStored(store, "ZZB", "o4", "ZZB refused", "2026-08-12T12:00:00Z", "2026-08-07", Admissibility.PriceForecast);
        StoryStored(store, "ZZB", "o5", "ZZB labelled", "2026-08-12T12:00:00Z", "2026-08-07");
        StoryLabelled(store, "ZZB", "o5", "positive", "2026-08-13T04:00:00Z");
        StoryStored(store, "ZZC", "o6", "ZZC could not be read", "2026-08-12T12:00:00Z", "2026-08-07");

        foreach (var (ticker, id) in new[] { ("ZZC", "o6"), ("ZZC", "c1") })
        {
            store.Execute(
                "INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) VALUES " +
                FormattableString.Invariant($"('{ticker}', '{id}', 'gemma-4', {NewsInstruction.Version}, 'm', 'unreadable', '{NewsInstruction.NotOneSentence}', NULL, NULL, NULL, '2026-09-08T12:00:00Z', 'label-news-unread');"));
        }

        using var without = WithoutItsOlderStories(store);

        async Task<IReadOnlyList<string>> AskedAsync(TemporaryStore over)
        {
            var settings = LabellerSettings(over);

            PinFor(over, settings);

            var clock = new CallClock(new DateTimeOffset(2026, 9, 9, 5, 0, 0, TimeSpan.Zero));
            var model = new LocalAnswers(null, TimeSpan.Zero, [.. Enumerable.Repeat<ReadingReply?>(Answered(Good), 20)]);
            var labeller = Labeller(over, model, settings, clock: clock);

            if (run == "asking again")
            {
                Assert.Equal(1, await labeller.AskAgainNotOneSentenceAsync());
            }

            var outcome = run == "the batch"
                ? await labeller.EveryStoryAsync(clock.UtcNow.AddHours(1), "label-news-one")
                : await labeller.RunAsync(new DateOnly(2026, 9, 8), "label-news-one");

            return
            [
                .. model.Asked.Select(request => request.Text),
                FormattableString.Invariant($"{outcome.Names} names, {outcome.NamesReached} reached, {outcome.RefusedByAdmissibility} refused, {outcome.AlreadyLabelled} labelled already"),
                Text(over, "SELECT detail FROM run_log WHERE run_id = 'label-news-one' AND stage = 'news-labels';"),
            ];
        }

        var asked = await AskedAsync(store);

        Assert.Equal(await AskedAsync(without), asked);

        // Worked by hand: b1, b2 and d1, and c1 once its unread answer is forgotten; the refused b3 alone counted as refused.
        string[] titles = [.. asked.Where(line => line.Contains("\nTitle: ", StringComparison.Ordinal)).Select(text => text.Split('\n')[1]["Title: ".Length..])];

        Assert.Equal(
            run switch
            {
                "asking again" => ["ZZB beats", "ZZB guides", "ZZC names a chief", "ZZD is not on the list"],
                "the batch" => ["ZZD is not on the list", "ZZB beats", "ZZB guides"],
                _ => ["ZZB beats", "ZZB guides", "ZZD is not on the list"],
            },
            titles);

        // An answer that could not be read counts as one the run holds already, until it is forgotten.
        if (run != "the batch")
        {
            Assert.Contains(run == "the night" ? ", 1 refused, 1 labelled already" : ", 1 refused, 0 labelled already", asked[^2], StringComparison.Ordinal);
        }
    }

    // The AI stock picker's facts of a night, and the same night's written again once a story has been stored on 5 December, when
    // the days read begin on 4 November: the bad story stored on the 2nd counts on the first and on neither store of the second.
    // see: The AI stock picker sees the fields the operator approved and nothing that names a company, a date or a price
    [Theory]
    [InlineData(null, "2 good and 1 bad")]
    [InlineData("2026-12-05", "2 good and 0 bad")]
    public async Task ThePickersFactsAreTheSameWithOlderStoriesStoredAsWithout(string? later, string counted)
    {
        using var store = JudgeStore();

        if (later is not null)
        {
            StoryStored(store, "BBB", "later", "BBB in December", later + "T12:00:00Z", later);
        }

        // Stored before the days read and stamped inside the thirty, and labelled under the question the store's other labels were asked
        // by: a first label under a newer one is when the sheets begin to read that one's alone, however old its story.
        StoryStored(store, "AAA", "o1", "AAA stamped ahead", "2026-11-12T12:00:00Z", "2026-10-09");
        StoryLabelled(store, "AAA", "o1", "negative", "2026-11-13T04:00:00Z", version: 2);

        using var without = WithoutItsOlderStories(store);

        async Task<IReadOnlyList<string>> FactsAsync(TemporaryStore over)
        {
            await new JudgeFactWriter(FixedClock.At(new DateTimeOffset(2026, 11, 20, 1, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), over.DatabaseFile)
                .WriteAsync(DateOnly.ParseExact(JudgeNight, "yyyy-MM-dd", CultureInfo.InvariantCulture), "judge-facts-kept");

            return TextRows(over, "SELECT index_code || '|' || ticker || '|' || version || '|' || fields || '|' || row_text || '|' || sheet_text FROM judge_fact ORDER BY index_code, ticker;");
        }

        var facts = await FactsAsync(store);

        Assert.Equal(await FactsAsync(without), facts);
        Assert.Contains("\nNews over 30 days, as the labeller read it: " + counted + "\n", facts[0], StringComparison.Ordinal);
    }

    // The comparison of two models' labels asks about the stories still read that the paid profile labelled, and about none older.
    // see: A comparison of the local model against stored paid work writes no store row and switches nothing
    [Fact]
    public async Task TheLabelComparisonReadsTheSameStoriesWithOlderOnesStoredAsWithout()
    {
        using var store = new TemporaryStore().Migrated();

        StoryStored(store, "AAA", "a1", "Alpha beats", "2026-10-04T12:00:00Z", "2026-10-05");
        StoryStored(store, "AAA", "o1", "Alpha in the summer", "2026-08-04T12:00:00Z", "2026-08-04");
        StoryLabelled(store, "AAA", "o1", "positive", "2026-08-05T04:00:00Z", "deepseek", 1);
        StoryLabelled(store, "AAA", "a1", "positive", "2026-10-06T04:00:00Z", "deepseek", 1);

        using var without = WithoutItsOlderStories(store);

        async Task<(string Said, string Written, string Asked)> ComparedAsync(TemporaryStore over)
        {
            var settings = new LocalModelSettings("gemma-4", "http://127.0.0.1:1234/v1/", Gemma, 30, 50176, 30);
            var runtime = AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the comparison's answers are the test's own"));
            var feed = new LabelAnsweringFeed(ReadingFeedOver(runtime, settings), _ => Reply("{\"kind\": \"results\", \"direction\": \"positive\", \"reason\": \"It beat expectations.\"}"));
            var said = new StringWriter();
            var outcome = await new LocalComparison(feed, settings, FixedClock.At(new DateTimeOffset(2026, 10, 19, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), over.DatabaseFile, over.Root, NoWait)
                .LabelsAsync("deepseek", 2000, said);

            return (said.ToString(), File.ReadAllText(Path.Combine(over.Root, outcome.File)), string.Join("\n", feed.Asked.Select(request => request.Text)));
        }

        var compared = await ComparedAsync(store);

        Assert.Equal(await ComparedAsync(without), compared);
        Assert.Contains("compare-labels: 1 articles deepseek labelled are still stored;", compared.Said, StringComparison.Ordinal);
        Assert.DoesNotContain("Alpha in the summer", compared.Asked, StringComparison.Ordinal);
    }

    // A finished trade bought on 16 September and sold on the 23rd is told how many stories named it between: two, whether or not one
    // stored in July stands beside them stamped inside those days.
    [Fact]
    public async Task AFinishedTradesStoryCountIsTheSameWithOlderStoriesStoredAsWithout()
    {
        using var store = new TemporaryStore().Migrated();

        Reading.ReadSurface.ReplayedTradeStored(store);
        StoryStored(store, "RPL", "s1", "RPL opens a plant", "2026-09-17T12:00:00Z", "2026-09-17");
        StoryStored(store, "RPL", "s2", "RPL closes a plant", "2026-09-22T12:00:00Z", "2026-09-22");
        StoryStored(store, "RPL", "o1", "RPL stamped ahead", "2026-09-18T12:00:00Z", "2026-07-10");

        using var without = WithoutItsOlderStories(store);

        static async Task<int?> CountedAsync(TemporaryStore over)
        {
            var reads = new PaperReads(over.DatabaseFile);

            return (await reads.StorySourceAsync((await reads.ReplayAsync(Reading.ReadSurface.ReplayedSale))!, new DateOnly(2026, 9, 29))).Stories;
        }

        Assert.Equal(2, await CountedAsync(store));
        Assert.Equal(2, await CountedAsync(without));
    }

    // What the stories and labels come to, each row's own bytes counted here off the text put in, a letter of two bytes among them:
    // stated by the night on its row, added to on the next by the stories stored since alone, and read whole again after a fill put
    // one in for an earlier day.
    [Fact]
    public async Task TheSizeOfTheNewsKeptIsEachRowsBytesAndANightAddsWhatItStored()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', 'AAA', NULL, NULL, '2026-09-01T00:00:00Z');");

        static long Bytes(params string?[] columns) => columns.Sum(column => column is null ? 0 : Encoding.UTF8.GetByteCount(column));

        static long Story(string id, string title, string published, string stored) =>
            Bytes("AAA", id, "https://example.invalid/" + id, title, "wire", published, "The company said so in a statement.", "36", Admissibility.Accepted, stored);

        static long Label(string id, string direction, string labelled) =>
            Bytes("AAA", id, "gemma-4", "2", "the model that read it", "labelled", "asked twice", "results", direction, "The company said so.", labelled, "label-news-older");

        StoryStored(store, "AAA", "s1", "Caf\u00e9 chain opens", "2026-09-01T12:00:00Z", "2026-09-01");
        StoryStored(store, "AAA", "s2", "AAA reports", "2026-09-02T12:00:00Z", "2026-09-02");
        StoryLabelled(store, "AAA", "s1", "positive", "2026-09-02T04:00:00Z");
        store.Execute("UPDATE news_label SET cause = 'asked twice' WHERE article_id = 's1';");

        var first = Story("s1", "Caf\u00e9 chain opens", "2026-09-01T12:00:00Z", "2026-09-01") + Story("s2", "AAA reports", "2026-09-02T12:00:00Z", "2026-09-02");
        var label = Label("s1", "positive", "2026-09-02T04:00:00Z");

        using (var connection = store.Open())
        {
            Assert.Equal(new NewsSize(new(2026, 9, 1), new(2026, 9, 2), 2, first, 1, label), await StoriesRead.MeasuredAsync(connection));
        }

        // The night of 3 September stores one story and states all three.
        var clock = new CallClock(new DateTimeOffset(2026, 9, 3, 23, 0, 0, TimeSpan.Zero));
        var published = new DateTimeOffset(2026, 9, 3, 15, 0, 0, TimeSpan.Zero);
        var feed = new MarketsNews(clock, new NewsArticle(published, "AAA names a chief", "https://example.invalid/third", "wire", ["AAA"], "A chief was named.", ["AAA"]));

        async Task<(NewsSize Size, string Row)> NightAsync(string runId, DateOnly night)
        {
            await new NewsPulseCounter(feed, clock, store.DatabaseFile).RunAsync("GSPC", night, runId);

            var row = Text(store, $"SELECT detail FROM run_log WHERE run_id = '{runId}' AND stage = 'news-pulse';");

            return (NewsSize.Read(row)!, row);
        }

        var (night, row) = await NightAsync("pulse-third", new DateOnly(2026, 9, 3));
        var third = Bytes("AAA", NewsPulseCounter.ArticleId("https://example.invalid/third"), "https://example.invalid/third", "AAA names a chief", "wire", Text(store, "SELECT published_at FROM news_article WHERE title = 'AAA names a chief';"),
            "A chief was named.", "18", Text(store, "SELECT admissibility FROM news_article WHERE title = 'AAA names a chief';"), "2026-09-03");

        Assert.Equal(new NewsSize(new(2026, 9, 1), new(2026, 9, 3), 3, first + third, 1, label), night);
        Assert.EndsWith(FormattableString.Invariant($"1 article(s) stored for members; 3 article(s) of {first + third} byte(s) and 1 label(s) of {label} byte(s) kept from 2026-09-01 through 2026-09-03"), row, StringComparison.Ordinal);

        // A night with no story of its own reads none again: the size stated before it, here told a byte off, is carried on.
        store.Execute($"UPDATE run_log SET detail = replace(detail, 'of {first + third} byte(s)', 'of {first + third + 1} byte(s)') WHERE run_id = 'pulse-third';");

        Assert.Equal(first + third + 1, (await NightAsync("pulse-fourth", new DateOnly(2026, 9, 4))).Size.StoryBytes);

        // A fill for an earlier day changes the count, so every story is read again, and the day kept from moves back.
        StoryStored(store, "AAA", "s0", "AAA in August", "2026-08-31T12:00:00Z", "2026-08-31");

        var filled = Story("s0", "AAA in August", "2026-08-31T12:00:00Z", "2026-08-31");

        Assert.Equal(new NewsSize(new(2026, 8, 31), new(2026, 9, 3), 4, filled + first + third, 1, label), (await NightAsync("pulse-fifth", new DateOnly(2026, 9, 5))).Size);
    }

    // The line's words, and a night's row read back as it was stated; a row stating none is read as none, and a store with no story
    // measures none and its night says so.
    [Fact]
    public async Task TheLineOnTheNewsKeptSaysSinceWhenHowManyAndHowMuchRoom()
    {
        static NewsSize Of(int stories, long storyBytes, long labelBytes = 0) => new(new(2026, 11, 30), new(2026, 12, 31), stories, storyBytes, 5, labelBytes);

        Assert.Equal("News kept since 30 Nov 2026: 24,541 stories, 0.1 GB.", Of(24541, 109_512_000, 5_731_000).Said);
        Assert.Equal("News kept since 30 Nov 2026: 1 story, under 0.1 GB.", Of(1, 2_000).Said);
        Assert.Equal("News kept since 30 Nov 2026: 9,000 stories, under 0.1 GB.", Of(9000, 40_000_000, 9_999_999).Said);
        Assert.Equal("News kept since 30 Nov 2026: 9,000 stories, 0.1 GB.", Of(9000, 40_000_000, 10_000_000).Said);
        Assert.Equal("News kept since 30 Nov 2026: 290,000 stories, 1.4 GB.", Of(290000, 1_300_000_000, 50_000_000).Said);

        var size = Of(24541, 109_512_000, 5_731_000);

        Assert.Equal(size, NewsSize.Read("12 article(s) over 1 page(s), 3 member(s), 2 with news, 0 dropped, 4 article(s) stored for members; " + size.Row));
        Assert.Null(NewsSize.Read("12 article(s) over 1 page(s), 3 member(s), 2 with news, 0 dropped, 4 article(s) stored for members and 2 dropped past 31 days"));

        using var store = new TemporaryStore().Migrated();
        var clock = new CallClock(new DateTimeOffset(2026, 9, 3, 23, 0, 0, TimeSpan.Zero));

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', 'AAA', NULL, NULL, '2026-09-01T00:00:00Z');");

        using (var connection = store.Open())
        {
            Assert.Null(await StoriesRead.MeasuredAsync(connection));
        }

        await new NewsPulseCounter(new MarketsNews(clock), clock, store.DatabaseFile).RunAsync("GSPC", new DateOnly(2026, 9, 3), "pulse-none");

        Assert.EndsWith("; no article is kept", Text(store, "SELECT detail FROM run_log WHERE run_id = 'pulse-none' AND stage = 'news-pulse';"), StringComparison.Ordinal);
    }
}
