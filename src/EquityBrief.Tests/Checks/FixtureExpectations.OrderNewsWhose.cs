using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Worker.OrderNews;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: whose news a story read before a buy is. One the model says is another company's stops nothing and is told of
// nowhere; one it says only names the company still holds where the words called bad name it themselves; one whose question no answer
// settled is not read, so its order is held; one that names its company nowhere is asked of before any look; and before the marked
// stories have been read a morning asks none of it.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
// see: A change of the news question or its model goes live only after the marked stories are read again
public partial class FixtureExpectations
{
    static bool IsOf(ReadingRequest request, string company) => request.Text.StartsWith("Company: " + company + " ", StringComparison.Ordinal);

    static (string State, string Reasons, string Line) AnswerOf(OrderNewsRun run, string ticker)
    {
        var read = Of(run, ticker);

        return (read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read));
    }

    // Five of the worked morning's stories turned out to be no news of theirs. Impworth's is another company's. Picton's and the older
    // of Broxton's two are said only to name them, and neither the title nor the bad sentence does: each order answers as if the story
    // were not there. Pulmont's and the newer of Broxton's are said only to name them too, but Pulmont's title does and Broxton's bad
    // sentence does, so those two hold as before.
    [Fact]
    public async Task AStoryThatIsAnotherCompanysStopsNothingAndOneWhoseTitleOrBadWordsNameTheCompanyStillHolds()
    {
        using var store = await OrderNewsStore();

        var stories = NewsStories();

        void Retitle(string ticker, string was, string title)
        {
            var at = stories[ticker].FindIndex(story => story.Title == was);

            stories[ticker][at] = stories[ticker][at] with { Title = title };
        }

        Retitle("PICA", "Picton cuts its forecast", "Office suppliers fall on a cut forecast");
        Retitle("BROB", "Broxton cuts its forecast", "Office suppliers fall on a cut forecast");
        Retitle("BROB", "Broxton cuts it again", "Office suppliers fall again");

        var model = new RulingModel
        {
            About = request => IsOf(request, "Impworth Corp") ? WhoseNews.Another
                : new[] { "Pulmont Corp", "Broxton Inc", "Picton Corp" }.Any(company => IsOf(request, company)) ? WhoseNews.NamedOnly
                : WhoseNews.Its,
        };
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(stories), model), OrderReadDay);

        Assert.Equal(("clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am"), AnswerOf(run, "IMPA"));
        Assert.Equal(("clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am"), AnswerOf(run, "PICA"));

        // Every other order answers as it did, Pulmont's and Broxton's among them.
        Assert.Equal(
            MorningAnswers.Where(answer => answer.Ticker is not ("IMPA" or "PICA")).Select(answer => answer with { Line = answer.Line.Replace("Broxton cuts it again", "Office suppliers fall again", StringComparison.Ordinal) }),
            run.Orders.Where(read => read.Order.Ticker is not ("IMPA" or "PICA")).Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read))));

        // Each is kept with why it was let go, and what the model answered of it stands in its row.
        Assert.Empty(Of(run, "PULA").Morning.LetGo);
        Assert.Equal([OrderStoryRule.AnotherCompany], Of(run, "PICA").Morning.LetGo.Select(story => story.Why));
        Assert.Equal([("Office suppliers fall on a cut forecast", OrderStoryRule.AnotherCompany)], Of(run, "BROB").Morning.LetGo.Select(story => (story.Title, story.Why!)));
        Assert.Equal(
            [$"BROB|{WhoseNews.NamedOnly}|2", $"IMPA|{WhoseNews.Another}|1", $"PICA|{WhoseNews.NamedOnly}|1", $"PULA|{WhoseNews.NamedOnly}|1"],
            Query(store, $"SELECT ticker, about, COUNT(*) FROM order_story_whose WHERE about <> '{WhoseNews.Its}' GROUP BY ticker, about ORDER BY ticker;"));
        Assert.Equal((10, 1), (model.Whose.Count(), model.Analysts.Count()));
    }

    // A story both looks called bad news, and whose question came back with an answer no code can read, is not read: the order is held
    // and its line says why. Asked again half an hour later and answered, it holds by its news.
    [Fact]
    public async Task AStoryWhoseQuestionHasNoAnswerIsNotReadSoItsOrderIsHeldUntilItIs()
    {
        using var store = await OrderNewsStore();

        var model = new RulingModel { About = request => IsOf(request, "Pulmont Corp") ? "perhaps" : WhoseNews.Its };
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

        Assert.Equal(("held", "not-read", "News not read, so not bought"), AnswerOf(run, "PULA"));
        Assert.Equal(["PULA|null|" + NewsInstruction.WhoseOutsideTheSet], Query(store, "SELECT ticker, about, cause FROM order_story_whose WHERE cause IS NOT NULL;"));

        var again = new RulingModel();
        var later = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 9, 0)), new StockNews(NewsStories()), again), OrderReadDay);

        Assert.Equal(MorningAnswers.Where(answer => answer.Ticker == "PULA").Select(answer => (answer.State, answer.Reasons, answer.Line.Replace("8:30", "9:00", StringComparison.Ordinal))), [AnswerOf(later, "PULA")]);
        Assert.True(IsOf(Assert.Single(again.Whose), "Pulmont Corp"));
        Assert.Equal(["null", WhoseNews.Its], Query(store, "SELECT about FROM order_story_whose WHERE ticker = 'PULA' ORDER BY asked_at;"));
    }

    // A story whose title and opening name its company nowhere is asked of before any look: its news, it is looked at and holds the
    // order; only named, it is looked at not at all and the order is clear. Before the marked stories have been read it is left out,
    // since what cannot be asked is not known to be the company's.
    [Theory]
    [InlineData(WhoseNews.Its, true, 3, "held")]
    [InlineData(WhoseNews.NamedOnly, true, 2, "clear")]
    [InlineData(WhoseNews.Another, true, 2, "clear")]
    [InlineData(WhoseNews.Its, false, 2, "clear")]
    public async Task AStoryThatNamesItsCompanyNowhereIsAskedOfBeforeAnyLook(string about, bool marked, int looked, string state)
    {
        const string Title = "A maker cuts its forecast";

        using var store = await OrderNewsStore(marked: marked);
        var stories = NewsStories();

        stories["DRIB"].Add(new NewsArticle(new(2026, 12, 29, 15, 0, 0, TimeSpan.Zero), Title, "https://example.invalid/DRIB/maker", "example.invalid", ["DRIB"], "The maker was in the news. " + CutsItsForecast));

        var model = new RulingModel { About = request => request.Text.Contains(Title, StringComparison.Ordinal) ? about : WhoseNews.Its };
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(stories), model), OrderReadDay);

        Assert.Equal(
            state == "held"
                ? ("held", "bad-news", "News read from 7 Dec. Held back by the news until 14 Jan. \"" + Title + "\", example.invalid, 29 Dec. " + NoCloseBefore)
                : ("clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am"),
            AnswerOf(run, "DRIB"));
        Assert.Equal(looked, Scalar(store, "SELECT COUNT(*) FROM order_story_answer WHERE ticker = 'DRIB';"));
        Assert.Equal(marked ? 1 : 0, model.Whose.Count(request => request.Text.Contains(Title, StringComparison.Ordinal)));

        // Asked before its first look, where it is looked at.
        if (looked == 3)
        {
            var asked = model.Asked.FindIndex(request => request.Instruction == NewsInstruction.System && request.Text.Contains(Title, StringComparison.Ordinal));

            Assert.True(asked < model.Asked.FindIndex(request => request.Instruction == OrderNewsQuestion.Instruction && request.Text.Contains(Title, StringComparison.Ordinal)));
        }
    }

    // Before the marked stories have been read by the question and the model, a morning asks of no story whose news it is and of no
    // analyst's what he changed: each order answers as its looks leave it, and the analyst's story, whose change nothing has said,
    // draws no line.
    [Fact]
    public async Task AMorningBeforeTheMarkedStoriesAreReadAsksNothingOfWhoseNewsAStoryIs()
    {
        using var store = await OrderNewsStore(marked: false);

        var model = new RulingModel();
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

        Assert.Equal((62, 0, 0), (model.Requests, model.Whose.Count(), model.Analysts.Count()));
        Assert.Equal(["null"], Query(store, $"SELECT json_extract(detail, '$.whoseAsked') FROM run_log WHERE run_id = '{run.RunId}';"));
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM order_story_whose;"));
        Assert.Equal(("clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am"), AnswerOf(run, "DIPA"));
        Assert.Equal(
            MorningAnswers.Where(answer => answer.Ticker != "DIPA"),
            run.Orders.Where(read => read.Order.Ticker != "DIPA").Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read))));
    }
}
