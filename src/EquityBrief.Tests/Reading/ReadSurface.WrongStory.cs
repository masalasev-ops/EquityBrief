using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.News;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Reading;

// read-surface: the button beside a news line that marks its story as the wrong one for its stock, and the one that takes it back. The
// press written with the story as it stood, the story counting for that stock no longer and for another as before, and again once it is
// taken back; and the row of the Run page that says what the newest reading of the marked stories came to and lists each story marked.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
// see: A change of the news question or its model goes live only after the marked stories are read again
public partial class ReadSurface
{
    internal static readonly string[] WhoseNewsPageClaims =
    [
        CheckReach.Key("15.9 Name", "Wrong story"),
        CheckReach.Key("15.10 Run", "The test of the news lines"),
    ];

    const string SuitLink = "https://example.invalid/suit";

    // The news store with one more story of 2026-09-06, which its publisher tagged with AG and with BS, each labelled bad news.
    static TemporaryStore SuitStore()
    {
        var store = NewsStore();

        foreach (var ticker in new[] { "AG", "BS" })
        {
            store.Execute(
                "INSERT INTO news_article (ticker, article_id, link, title, source, published_at, text, length, admissibility, session_date) VALUES " +
                $"('{ticker}', '{StoryKey.Of(SuitLink)}', '{SuitLink}', 'A maker is sued', 'wire.example', '2026-09-06T15:00:00Z', 'A customer sued the maker.', 26, '{Admissibility.Accepted}', '2026-09-06');");
            store.Execute(
                "INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) VALUES " +
                $"('{ticker}', '{StoryKey.Of(SuitLink)}', 'gemma-4', {NewsInstruction.Version}, 'google/gemma-4-26b-a4b-qat', '{NewsLabelling.Labelled}', NULL, 'legal', 'negative', 'a customer sued it', '2026-09-08T23:12:00Z', '{NewsRun}');");
        }

        return store;
    }

    static async Task<(HttpStatusCode Status, string Said)> PressTheStory(HttpClient client, string ticker, string story, string wrong, bool fromThePage = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, WrongStory.Route + ticker) { Content = new FormUrlEncodedContent([new(WrongStory.Story, story), new(WrongStory.Wrong, wrong)]) };

        if (fromThePage)
        {
            request.Headers.Add(SinglePageApp.PassHeader, SinglePageApp.PassHeaderValue);
        }

        using var answer = await client.SendAsync(request);

        return (answer.StatusCode, WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync()));
    }

    static string NewsCountsIn(string card) => Regex.Match(card, "data-articles=\"(\\d+)\" data-all=\"(\\d+)\" data-positive=\"(\\d+)\" data-negative=\"(\\d+)\" data-neutral=\"(\\d+)\"") is { Success: true } found
        ? string.Join('|', found.Groups.Values.Skip(1).Select(group => group.Value))
        : "none";

    // A listed stock's good and bad stories on tonight's page.
    static async Task<string> TonightNewsOf(HttpClient client, string ticker)
    {
        var listed = Assert.Single(Blocks(await Page(client, $"/screens/tonight/{NewsNight}"), "<section class=\"tonight-list\" data-list=\"listed\".*?</section>"));
        var row = Assert.Single(Blocks(listed, $"<tr data-ticker=\"{ticker}\".*?</tr>"));
        var counts = Regex.Match(row, "<td class=\"news-counts\" data-positive=\"([^\"]+)\" data-negative=\"([^\"]+)\">");

        return counts.Groups[1].Value + "|" + counts.Groups[2].Value;
    }

    static string RowIn(string card, string story) => Assert.Single(Blocks(card, $"<li class=\"news-row\" data-article=\"{story}\".*?</li>"));

    // Worked by hand. AG's news holds eight stories, one positive, two negative and one neutral, before the press; after it the story
    // stands marked among the eight and counts in none, so one is negative. Tonight's row says the same, and BS, which the same story
    // names, keeps it. Taken back, everything stands as it did.
    [Fact]
    public async Task APressMarksTheStoryForThatStockAloneAndASecondTakesItBack()
    {
        using var store = SuitStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var story = StoryKey.Of(SuitLink);

        async Task<string> CardOf(string ticker) => Assert.Single(Blocks(await Page(client, "/screens/name/" + ticker), NewsCard));

        var before = await CardOf("AG");

        Assert.Equal("8|7|1|2|1", NewsCountsIn(before));
        Assert.Equal(("1|2", "1|1"), (await TonightNewsOf(client, "AG"), await TonightNewsOf(client, "BS")));
        Assert.Contains($"<button type=\"button\" class=\"ws\" data-press=\"/news/wrong/AG\" data-story=\"{story}\" data-wrong=\"yes\" aria-label=\"Wrong story for AG\">Wrong story</button>", RowIn(before, story), StringComparison.Ordinal);

        // Refused from anything but a page of this tool; a story this tool keeps none of, and one not marked taken back, write nothing.
        Assert.Equal(HttpStatusCode.Forbidden, (await PressTheStory(client, "AG", story, WrongStory.Yes, fromThePage: false)).Status);
        Assert.Contains("Nothing was marked: this tool keeps no such story for CE.", (await PressTheStory(client, "CE", story, WrongStory.Yes)).Said, StringComparison.Ordinal);
        Assert.Contains("This story is not marked as the wrong one.", (await PressTheStory(client, "AG", story, WrongStory.No)).Said, StringComparison.Ordinal);
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM news_press;"));

        var pressed = await PressTheStory(client, "AG", story, WrongStory.Yes);

        Assert.Equal(HttpStatusCode.OK, pressed.Status);
        Assert.Contains("data-written=\"true\">Marked. It no longer counts for AG.<", pressed.Said, StringComparison.Ordinal);
        Assert.Contains("This story is marked as the wrong one already.", (await PressTheStory(client, "AG", story, WrongStory.Yes)).Said, StringComparison.Ordinal);

        // The story as it stood, with the label it held.
        Assert.Equal(
            [$"AG|{story}|1|A maker is sued|{SuitLink}|wire.example|2026-09-06T15:00:00Z|A customer sued the maker.|legal|negative"],
            Query(store, "SELECT ticker || '|' || story_key || '|' || wrong || '|' || title || '|' || link || '|' || source || '|' || published_at || '|' || text || '|' || kind || '|' || direction FROM news_press;"));

        var after = await CardOf("AG");
        var row = RowIn(after, story);

        Assert.Equal("8|7|1|1|1", NewsCountsIn(after));
        Assert.Contains("data-state=\"marked\" data-tabs=\"all\" data-kind=\"none\" data-direction=\"none\"", row, StringComparison.Ordinal);
        Assert.Contains("<span class=\"ws-said\">You marked this as the wrong story. It counts for nothing here.</span>", row, StringComparison.Ordinal);
        Assert.Contains($"class=\"ws ws-back\" data-press=\"/news/wrong/AG\" data-story=\"{story}\" data-wrong=\"no\" aria-label=\"Take back the wrong story for AG\">Take it back</button>", row, StringComparison.Ordinal);
        Assert.DoesNotContain("negative</span>", row, StringComparison.Ordinal);
        Assert.Equal(ReportProof.Passed, VerdictOf(ReportProof.Evaluate("AG", after), "news-matched"));
        Assert.Equal(("1|1", "1|1"), (await TonightNewsOf(client, "AG"), await TonightNewsOf(client, "BS")));
        Assert.Contains("data-state=\"labelled\"", RowIn(await CardOf("BS"), story), StringComparison.Ordinal);

        Assert.Contains("data-written=\"true\">Taken back. It counts for AG again.<", (await PressTheStory(client, "AG", story, WrongStory.No)).Said, StringComparison.Ordinal);
        Assert.Equal(before, await CardOf("AG"));
        Assert.Equal("1|2", await TonightNewsOf(client, "AG"));

        // Each press is kept, the one taken back with it, and none is changed or taken out.
        Assert.Equal(["1", "0"], Query(store, "SELECT wrong FROM news_press ORDER BY id;"));
        Assert.Throws<SqliteException>(() => store.Execute("UPDATE news_press SET wrong = 0;"));
        Assert.Throws<SqliteException>(() => store.Execute("DELETE FROM news_press;"));
    }

    static void TestRead(TemporaryStore store, string at, int companyNow, int labelNow, int leftOut, int newlyMissed) =>
        store.Execute(
            "INSERT INTO news_test_run (run_id, question_version, question_sha256, model, model_sha256, drawn_at_random, marked_wrong, shown_before, shown_now, company_before, company_now, label_before, label_now, left_out, bad_news, bad_missed_before, bad_missed_now, newly_missed, not_answered, wrong, seconds, read_at) VALUES " +
            $"('news-test', {NewsInstruction.Version}, 'q', 'm', 'f', 1200, 0, 1000, 120, 200, {companyNow}, 50, {labelNow}, {leftOut}, 42, 6, {6 + newlyMissed}, {newlyMissed}, 0, '[]', 300, '{at}');");

    // Each reading worked by hand. Before the question 1,000 lines were drawn and 250 of them wrong, one in 4; it draws 120. 5 of them
    // wrong are one in 24, inside the aim of one in 20, and 6 are one in 20, its edge; 7 are one in 17, over it. One piece of real bad
    // news newly missed needs a look however few lines are wrong. A reading of 9:10 in the evening in New York is that day's.
    [Theory]
    [InlineData(2, 3, 0, 0, "5 of 120 lines wrong, inside the aim", "5, about 1 in 24", "6 of 42", false)]
    [InlineData(2, 4, 1, 0, "6 of 120 lines wrong, inside the aim", "6, about 1 in 20", "6 of 42", false)]
    [InlineData(2, 5, 2, 0, "7 of 120 lines wrong, over the aim", "7, about 1 in 17", "6 of 42", true)]
    [InlineData(0, 0, 0, 1, "0 of 120 lines wrong, inside the aim; 1 piece of real bad news missed that was caught before", "0", "7 of 42", true)]
    public async Task TheRunPagesRowOfTheNewsLinesTestSaysWhatItsNewestReadingCameTo(int company, int label, int leftOut, int newlyMissed, string found, string inAll, string missed, bool look)
    {
        using var store = SuitStore();

        TestRead(store, "2026-12-30T17:00:00Z", 60, 60, 9, 9);
        TestRead(store, "2027-01-01T02:10:00Z", company, label, leftOut, newlyMissed);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var run = await Page(client, "/screens/run");
        var row = RunRow(run, StatusScreen.NewsTestKey);

        Assert.Contains("<span role=\"cell\" data-cell=\"Last\">31 Dec</span>", row, StringComparison.Ordinal);
        Assert.Contains(look ? "<b>" + found + "</b>" : "<span role=\"cell\">" + found + "</span>", row, StringComparison.Ordinal);
        Assert.Contains("<span role=\"cell\" data-cell=\"Next\">When the question or the model changes</span>", row, StringComparison.Ordinal);
        Assert.Equal(look, LookedAt(run).Contains(StatusScreen.NewsTestKey));
        Assert.Contains("1,200 stored stories picked at random were marked by hand first.", row, StringComparison.Ordinal);

        Assert.Equal(
            [
                "News lines shown|1,000|120|",
                $"About the wrong company|200|{company}|",
                $"Wrong label|50|{label}|",
                $"Wrong in all|250, about 1 in 4|{inAll}|At most 1 in 20",
                $"Real bad news missed|6 of 42|{missed}|None that was caught before",
            ],
            Blocks(Assert.Single(Blocks(row, "<table class=\"list-table ws-tbl ws-test\">.*?</table>")), "<tr(?: class=\"ws-sum\")?><th scope=\"row\">.*?</tr>")
                .Select(line => string.Join('|', Regex.Matches(line, "<t[hd][^>]*>(.*?)</t[hd]>").Select(cell => cell.Groups[1].Value))));

        Assert.Equal(
            leftOut switch
            {
                0 => [],
                1 => ["<p class=\"ws-p\">1 story of a company's own was left out that a line told of before.</p>"],
                _ => ["<p class=\"ws-p\">2 stories of a company's own were left out that a line told of before.</p>"],
            },
            Blocks(row, "<p class=\"ws-p\">[^<]* left out [^<]*</p>"));
    }

    // With no reading stored the row says so and needs no look. Each story marked and not taken back stands in it with its stock, when
    // it was marked in New York and what that changed, and with the button that takes it back; taken back, it is gone from the row.
    [Fact]
    public async Task TheRunPagesRowOfTheNewsLinesTestListsEachStoryMarkedUntilItIsTakenBack()
    {
        using var store = SuitStore();
        using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-09-09T17:05:00Z"), SessionZones.UnitedStates));
        using var client = host.CreateClient();

        var story = StoryKey.Of(SuitLink);

        async Task<string> RowNow() => RunRow(await Page(client, "/screens/run"), StatusScreen.NewsTestKey);

        var before = await RowNow();

        Assert.Contains("<span role=\"cell\" data-cell=\"Last\">Not run yet</span><span role=\"cell\">No reading of the marked stories is stored yet</span>", before, StringComparison.Ordinal);
        Assert.Contains("data-warns=\"false\"", before, StringComparison.Ordinal);
        Assert.Contains("The marked stories have not been read yet.", before, StringComparison.Ordinal);
        Assert.Contains("data-marked-stories=\"0\">Stories you marked wrong, 0</h3><p class=\"ws-p\">None. The \"Wrong story\" button stands beside each news line.</p>", before, StringComparison.Ordinal);

        await PressTheStory(client, "AG", story, WrongStory.Yes);

        var marked = await RowNow();

        Assert.Contains("data-marked-stories=\"1\">Stories you marked wrong, 1</h3>", marked, StringComparison.Ordinal);

        var line = Assert.Single(Blocks(marked, "<tr data-marked-story=.*?</tr>"));

        Assert.StartsWith($"<tr data-marked-story=\"AG|{story}\">", line, StringComparison.Ordinal);
        Assert.Equal("AG|A maker is sued|9 Sep, 1:05 pm ET|It held no order. One less bad story on its page| Take it back", string.Join('|', Regex.Matches(line, "<td[^>]*>(.*?)</td>").Select(cell => Regex.Replace(cell.Groups[1].Value, "<[^>]+>", string.Empty))));
        Assert.Contains($"data-press=\"/news/wrong/AG\" data-story=\"{story}\" data-wrong=\"no\"", line, StringComparison.Ordinal);

        await PressTheStory(client, "AG", story, WrongStory.No);

        Assert.Equal(before, await RowNow());
    }

    // Nothing answers a press in the read-only copy or in a report's file, so neither button stands in either, and the line around one
    // closes on its full stop with no space before it.
    [Fact]
    public void NeitherButtonStandsInTheReadOnlyCopyOrInAReportsFile()
    {
        var line = "<p class=\"order-news\">Held back by the news until 8 Jan. \"A maker is sued\", example.invalid, 22 Dec" + WrongStory.Button("AG", "k1")
            + ". And \"It is sued again\", example.invalid, 23 Dec" + WrongStory.TakeBack("AG", "k2") + ". <button type=\"button\" class=\"card-toggle\">Open plan</button></p>";
        const string Read = "example.invalid, 22 Dec. And \"It is sued again\", example.invalid, 23 Dec. <button type=\"button\" class=\"card-toggle\">Open plan</button></p>";

        foreach (var written in new[] { EquityBrief.Web.Cloudflare.SiteCopy.Clean(line), new ReportExporter().Document("AG", DateOnly.Parse(NewsNight, System.Globalization.CultureInfo.InvariantCulture), line) })
        {
            Assert.Contains(Read, written, StringComparison.Ordinal);
            Assert.DoesNotContain(WrongStory.Route, written, StringComparison.Ordinal);
        }
    }

    // The labeller's line of a run that asked whose news each story is says how many were not the stock's, apart from those it labelled,
    // and a run that did not ask says nothing of it.
    [Theory]
    [InlineData("\"notIts\":5,", ": 5 about another company or only naming the stock, so left off its page, 0 unreadable, 0 the runtime did not answer")]
    [InlineData("\"notIts\":0,", ": 0 about another company or only naming the stock, so left off its page, 0 unreadable, 0 the runtime did not answer")]
    [InlineData("", "and spent nothing: 0 unreadable, 0 the runtime did not answer")]
    public async Task TheLabellersLineSaysHowManyStoriesWereNotTheStocks(string counted, string expected)
    {
        using var store = NewsStore();

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('label-news-20260909T040500Z', '{NewsLabelling.Stage}', '2026-09-09T04:05:00Z', '2026-09-09T04:09:00Z', 'ok', 8, 8, 0, '0', " +
            $"'{{\"session\":\"{NewsNight}\",\"profile\":\"gemma-4\",\"model\":\"google/gemma-4-26b-a4b-qat\",\"local\":true,\"pin\":1,\"names\":2,\"reached\":2,\"labelled\":3,{counted}\"unreadable\":{{}},\"cost\":\"0\",\"monthCost\":\"0\",\"stop\":\"{NewsLabelling.Finished}\"}}');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var line = Assert.Single(Blocks(await Page(client, $"/screens/run/{NewsNight}"), "<p class=\"rp-labeller\".*?</p>"));
        var read = Regex.Replace(line, "<[^>]+>", string.Empty);

        Assert.Contains("labelled 3 stories tonight", read, StringComparison.Ordinal);
        Assert.Contains(expected, read, StringComparison.Ordinal);
    }

    // The picker ran for the night of 19 Nov at 1:00 in UTC on the 20th. A label of the question that asks whose news a story is,
    // written after that run, moves no night it read; one written before it does, and the page says from which night. A label of the
    // question before says nothing of it.
    [Theory]
    [InlineData(0, "2026-11-20T00:30:00Z", true)]
    [InlineData(0, "2026-11-20T01:00:01Z", false)]
    [InlineData(1, "2026-11-20T00:30:00Z", false)]
    public async Task ThePickersPageSaysFromWhichNightTheNewsItReadsIsCountedCorrectly(int older, string at, bool said)
    {
        using var store = JudgePageStore();

        store.Execute(
            "INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) VALUES " +
            $"('AAA', 'k', 'gemma-4', {NewsInstruction.Version - older}, 'm', '{NewsLabelling.Labelled}', NULL, 'results', 'positive', 'it earned more', '{at}', 'r');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge"));

        Assert.Equal(said ? 1 : 0, Regex.Matches(page, "data-news-corrected=\"2026-11-19\"").Count);
        Assert.Equal(said, page.Contains("From the night of 19 Nov 2026 the good and bad news it reads is counted correctly: a story counts for a stock only where it is that company's news, and one you marked as the wrong story counts for nothing. What it read on earlier nights stays as it was.", StringComparison.Ordinal));
    }

    // The same story carried twice by the feed under two links is one story on the page, so a press on it counts for both copies.
    [Fact]
    public void AMarkedStoryIsDrawnMarkedInWhicheverOfItsCopiesTheFeedCarriedItAndCountsForNothing()
    {
        NewsArticleRow Copy(string id, string published, DateTimeOffset? marked) =>
            new(id, "A maker is sued", "wire.example", published, "https://example.invalid/" + id, Admissibility.Accepted, NewsLabelling.Labelled, null, "legal", "negative", "a customer sued it", "model", "profile", Marked: marked);

        var stories = new[] { Copy("c1", "2026-09-06T15:00:00Z", null), Copy("c2", "2026-09-06T15:20:00Z", new DateTimeOffset(2026, 9, 7, 9, 0, 0, TimeSpan.Zero)) };
        var view = NewsScreen.Build("AG", DateOnly.Parse(NewsNight, System.Globalization.CultureInfo.InvariantCulture), stories, listed: true, run: null);

        Assert.Equal(("c2", NewsRow.Marked), (Assert.Single(view.Rows).ArticleId, view.Rows[0].State));
        Assert.Equal((1, 1, 0, 0, 1), (view.All, view.Merged, view.Negative, view.NotChecked, view.Rows.Count));
        Assert.Empty(NewsScreen.Counting(stories));
    }

    // A label the question before wrote says nothing of whose news its story is, so its story reads as not checked yet: no label, no
    // button, in no count, on the stock's page and on tonight's.
    [Fact]
    public async Task ALabelOfTheQuestionBeforeCountsAsAStoryNotCheckedYet()
    {
        using var store = SuitStore();

        store.Execute($"DROP TRIGGER news_label_is_kept; DELETE FROM news_label WHERE article_id = '{StoryKey.Of(SuitLink)}' AND ticker = 'AG';");
        store.Execute(
            "INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) VALUES " +
            $"('AG', '{StoryKey.Of(SuitLink)}', 'gemma-4', {NewsInstruction.Version - 1}, 'google/gemma-4-26b-a4b-qat', '{NewsLabelling.Labelled}', NULL, 'legal', 'negative', 'A customer sued it.', '2026-09-08T23:12:00Z', '{NewsRun}');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var card = Assert.Single(Blocks(await Page(client, "/screens/name/AG"), NewsCard));
        var row = RowIn(card, StoryKey.Of(SuitLink));

        Assert.Equal("8|7|1|1|1", NewsCountsIn(card));
        Assert.Contains("data-state=\"unlabelled\"", row, StringComparison.Ordinal);
        Assert.Contains(">not checked yet</span>", row, StringComparison.Ordinal);
        Assert.DoesNotContain("<button", row, StringComparison.Ordinal);
        Assert.Equal("1|1", await TonightNewsOf(client, "AG"));
    }

    // A story the question found to be another company's, or only naming this one, is no story of its: it is drawn nowhere on its page
    // and in none of its counts.
    [Theory]
    [InlineData(WhoseNews.Another)]
    [InlineData(WhoseNews.NamedOnly)]
    [InlineData(WhoseNews.OfAFund)]
    public async Task AStoryFoundToBeNoNewsOfTheStockIsDrawnNowhereAndCountedInNone(string cause)
    {
        using var store = SuitStore();

        store.Execute($"DROP TRIGGER news_label_is_kept; DELETE FROM news_label WHERE article_id = '{StoryKey.Of(SuitLink)}' AND ticker = 'AG';");
        store.Execute(
            "INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) VALUES " +
            $"('AG', '{StoryKey.Of(SuitLink)}', 'gemma-4', {NewsInstruction.Version}, 'google/gemma-4-26b-a4b-qat', '{NewsLabelling.NotIts}', '{cause}', NULL, NULL, NULL, '2026-09-08T23:12:00Z', '{NewsRun}');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var card = Assert.Single(Blocks(await Page(client, "/screens/name/AG"), NewsCard));

        Assert.Equal("7|6|1|1|1", NewsCountsIn(card));
        Assert.DoesNotContain("A maker is sued", card, StringComparison.Ordinal);
        Assert.Contains("A maker is sued", Assert.Single(Blocks(await Page(client, "/screens/name/BS"), NewsCard)), StringComparison.Ordinal);
    }
}
