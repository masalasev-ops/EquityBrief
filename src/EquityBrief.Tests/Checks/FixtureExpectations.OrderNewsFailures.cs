using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The same constructed morning with one part of the read failed in each: the model off, no version of the question or another
// question's, the news provider down for every stock or for one, the SEC down, the results calendar down, a provider with no story
// for any stock, and a start past the read's end. An order whose news, filings or results date could not be read is not read,
// whatever else is known of it, and one the failure does not touch is answered as before.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public partial class FixtureExpectations
{
    const string NotReadLine = "News not read, so not bought";

    const string OneStoryUnanswered = "the model gave no answer to 1 story";

    // Every order but those named is not read, for the one reason given and DRIC's own jumbled story beside it, the strategies'
    // held and the picker's shown; and those named are answered as the whole morning answers them.
    static void OnlyTheseWereRead(OrderNewsRun run, Func<string, string> causeOf, params string[] read)
    {
        Assert.Equal(EveryNewsOrder.Count(), run.Orders.Count);

        foreach (var order in run.Orders)
        {
            var whole = Assert.Single(MorningAnswers, answer => answer.Ticker == order.Order.Ticker);

            if (read.Contains(order.Order.Ticker, StringComparer.Ordinal))
            {
                Assert.Equal((whole.State, whole.Line), (order.Morning.State, SaidOf(order)));

                continue;
            }

            Assert.Equal(causeOf(order.Order.Ticker), order.Morning.NotRead[0]);
            Assert.All(order.Morning.NotRead.Skip(1), cause => Assert.Equal(("DRIC", OneStoryUnanswered), (order.Order.Ticker, cause)));
            Assert.Contains(OrderMorning.NotReadReason, order.Morning.Reasons);
            Assert.Equal(order.Order.Stops ? OrderMorning.HeldState : OrderMorning.ShownState, order.Morning.State);

            // Unread news holds none of the picker's orders, so their line never says not bought.
            Assert.StartsWith(order.Order.Stops ? NotReadLine : "News not read. ", SaidOf(order), StringComparison.Ordinal);
            Assert.Equal(!order.Order.Stops, SaidOf(order).EndsWith("It does not stop the AI stock picker", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task WithTheModelOffEveryOrderWithAStoryStillInItsDaysIsNotReadAndEachStoryIsKept()
    {
        using var store = await OrderNewsStore();
        var model = new RulingModel { Gone = new ReadingRuntimeUnavailable(ReadingRuntimeUnavailable.NotRunning, "LM Studio is not running") };
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

        // Counted for each stock are the stories whose 10 trading days still hold the 5th: the ordinary one of 28 December, which runs
        // to 12 January, and its own of 18 December or later. Those of 15 and 17 December are past theirs and could stop nothing.
        string[] two = ["PULA", "PULB", "BROB", "DRIA", "DRIB", "DRIC", "DIPA", "IMPA", "IMPC", "HEVC", "QUAC", "PICA"];

        OnlyTheseWereRead(run, ticker => (two.Contains(ticker, StringComparer.Ordinal) ? "the model gave no answer to 2 stories" : OneStoryUnanswered) + ": LM Studio is not running", "HEVA");
        Assert.Equal((null, 0, 0), (run.Stop, run.Asked, model.Requests));
        Assert.Equal(["40"], Query(store, "SELECT COUNT(*) FROM order_story;"));
        Assert.Empty(Query(store, "SELECT * FROM order_story_answer;"));
    }

    [Fact]
    public async Task WithNoVersionOfTheQuestionOrOneOfAnotherQuestionNothingIsAskedAndNoOrderWithAStoryIsRead()
    {
        async Task Holds(TemporaryStore store, string why, int? pin)
        {
            using (store)
            {
                var model = new RulingModel();
                var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

                Assert.Equal(0, model.Requests);
                Assert.Equal("clear", Of(run, "HEVA").Morning.State);
                Assert.All(run.Orders.Where(read => read.Order.Ticker != "HEVA"), read => Assert.EndsWith(": " + why, Assert.Single(read.Morning.NotRead), StringComparison.Ordinal));
                Assert.Equal([pin is null ? "null" : pin.ToString()!], Query(store, "SELECT DISTINCT pin FROM order_news;"));
            }
        }

        await Holds(await OrderNewsStore(pinned: false), OrderNewsReader.NoPin, null);

        // A newer version, of a question this build does not ask.
        var other = await OrderNewsStore();

        other.Execute("INSERT INTO order_news_pin (model, model_file, sha256, size, modified, runtime_name, runtime_version, question_version, question_sha256, temperature, seed, answer_tokens, context, written_at, run_id) SELECT model, model_file, sha256, size, modified, runtime_name, runtime_version, question_version, 'another question', temperature, seed, answer_tokens, context, written_at, run_id FROM order_news_pin;");

        await Holds(other, "the question differs from the question's version 2", 2);
    }

    [Fact]
    public async Task WithTheNewsProviderDownNoOrderIsReadAndWhereItRefusesOneStockThatStockAloneIsNot()
    {
        using var store = await OrderNewsStore();
        var down = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()) { Fails = _ => new HttpRequestException("no connection") }, new RulingModel()), OrderReadDay);

        OnlyTheseWereRead(down, _ => OrderNewsReader.NewsNotAnswered);

        // What the SEC's lists held was still read, and an order's bad filing kept beside why its news was not.
        Assert.Equal([OrderMorning.NotReadReason, OrderMorning.BadNewsReason], Of(down, "QUAC").Morning.Reasons);
        Assert.Equal(["23"], Query(store, "SELECT COUNT(*) FROM order_news_read WHERE news_cause IS NOT NULL;"));

        using var one = await OrderNewsStore();
        var refused = await ReadTheMorning(
            NewsReader(one, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()) { Fails = ticker => ticker == "DIPA" ? new FormatException("not what it sends") : null }, new RulingModel()),
            OrderReadDay);

        OnlyTheseWereRead(refused, _ => OrderNewsReader.NewsNotReadable, [.. EveryNewsOrder.Select(order => order.Ticker).Where(ticker => ticker != "DIPA")]);
    }

    [Fact]
    public async Task WithTheSecDownOnlyTheStockItHoldsNoNumberForIsRead()
    {
        using var store = await OrderNewsStore();
        var archive = new FiledArchive(NewsFilings()) { Fails = () => new ProviderRefusal("503", transient: true) };
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), new RulingModel(), archive), OrderReadDay);

        OnlyTheseWereRead(run, _ => OrderNewsReader.FilingsNotAnswered, "HEVB");
        Assert.Equal(22, archive.Asked.Count);
    }

    [Fact]
    public async Task WithTheResultsCalendarDownNoOrderIsReadNotEvenOneAnEstimateStandsFor()
    {
        using var store = await OrderNewsStore();
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), new RulingModel(), calendar: new DatedCalendar(NewsResultDates()) { Fails = new HttpRequestException("no connection") }), OrderReadDay);

        OnlyTheseWereRead(run, _ => OrderNewsReader.ResultsNotRead);
        Assert.Equal(37, run.Asked);
    }

    [Fact]
    public async Task ACompanysFilingWhoseWordsDoNotComeLeavesItsOrderNotReadAndIsAskedForAgain()
    {
        using var store = await OrderNewsStore();
        var gone = new FiledArchive(NewsFilings()) { Missing = "quacrelease.htm" };
        var first = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), new RulingModel(), gone), OrderReadDay);

        OnlyTheseWereRead(first, _ => "the words of 1 of its filings could not be fetched", [.. EveryNewsOrder.Select(order => order.Ticker).Where(ticker => ticker != "QUAC")]);
        Assert.Empty(Query(store, "SELECT title FROM order_story WHERE ticker = 'QUAC' AND source = 'filing';"));

        // Read again half an hour on, that filing alone is fetched, and its order is held by it.
        var back = new FiledArchive(NewsFilings());
        var again = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 9, 0)), new StockNews(NewsStories()), new RulingModel(), back), OrderReadDay);

        Assert.Equal(["page 0000900021-26-000009", "document quac8k.htm", "document quacrelease.htm"], back.Asked.Where(asked => !asked.StartsWith("submissions", StringComparison.Ordinal)));
        Assert.Equal(MorningAnswers.Select(answer => (answer.Ticker, answer.State)), again.Orders.Select(read => (read.Order.Ticker, read.Morning.State)));
    }

    // A provider that answers every stock with no story at all has failed, where one stock's having none beside others' stories is a
    // stock nothing was written about. The mornings after ask for every day again.
    [Fact]
    public async Task ANoStoryForAnyStockIsAFeedThatFailedAndTheNextMorningAsksForEveryDayAgain()
    {
        using var store = await OrderNewsStore();
        var none = new StockNews(new Dictionary<string, List<NewsArticle>>());
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), none, new RulingModel()), OrderReadDay);

        OnlyTheseWereRead(run, _ => OrderNewsReader.NoStoryAtAll);
        Assert.Equal(EveryNewsOrder.Count(), none.Asked.Count);

        var next = new StockNews(NewsStories());

        await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 9, 0)), next, new RulingModel()), OrderReadDay);

        Assert.Equal(MorningAnswers.Length, next.Asked.Count);
        Assert.All(next.Asked, asked => Assert.Equal(Of(run, asked.Ticker).Morning.From, asked.From));

        // One stock's story, of the last stock read, and every other is a stock with no news and read.
        using var last = await OrderNewsStore();
        var one = await ReadTheMorning(NewsReader(last, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(new Dictionary<string, List<NewsArticle>> { ["PARA"] = NewsStories()["PARA"] }), new RulingModel()), OrderReadDay);

        Assert.All(one.Orders, read => Assert.Empty(read.Morning.NotRead));
        Assert.Equal(["IMPA", "HEVA", "IMPB", "HEVB", "IMPC", "DIPC", "DIPA", "DRIC", "DRIB", "DRIA", "BROC", "BROB", "BROA", "PULC", "PULB", "PULA", "PICA", "PARA"], one.Orders.Where(read => read.Morning.State == OrderMorning.ClearState).Select(read => read.Order.Ticker).OrderBy(ticker => Array.FindIndex(MorningAnswers, answer => answer.Ticker == ticker)));
    }

    [Fact]
    public async Task ARunThatStartsPastItsEndAsksNothingAndAnswersEveryOrderNotRead()
    {
        using var store = await OrderNewsStore();
        var (news, model, archive, calendar) = (new StockNews(NewsStories()), new RulingModel(), new FiledArchive(NewsFilings()), new DatedCalendar(NewsResultDates()));
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 9, 26)), news, model, archive, calendar), OrderReadDay);

        OnlyTheseWereRead(run, _ => OrderNewsReader.TooLate);
        Assert.Equal((OrderNewsReader.TooLate, 0, 0, 0, 0), (run.Stop, news.Requests, model.Requests, archive.Documents, calendar.Requests));
        Assert.Equal(["stopped|" + OrderNewsReader.TooLate], Query(store, $"SELECT outcome, json_extract(detail, '$.stop') FROM run_log WHERE run_id = '{run.RunId}';"));
    }

    // The orders that buy at the open are read first, so a run cut short has answered the most urgent: with each answer taking 20
    // minutes the first stock's two stories, the second and third look at one of them and whose news it is take the run past 9:25, and
    // every order after it is not read.
    [Fact]
    public async Task ARunCutShortHasAnsweredTheOrdersThatBuySoonestFirst()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        var model = new RulingModel(clock, TimeSpan.FromMinutes(20));
        var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories()), model), OrderReadDay);

        OnlyTheseWereRead(run, _ => OrderNewsReader.TooLate, "IMPA");
        Assert.Equal((OrderNewsReader.TooLate, 5), (run.Stop, model.Requests));
        Assert.Equal("IMPA", run.Orders[0].Order.Ticker);
        Assert.Equal(1, model.Released);
    }

    // Two asks no answer comes to in time end the asking for the run, the two stories' and every later order's left not read.
    [Fact]
    public async Task ASecondAnswerThatDoesNotComeInTimeEndsTheAskingForTheRun()
    {
        using var store = await OrderNewsStore();
        var model = new RulingModel { Refuses = asked => asked > 0 ? new ReadingRefused(ReleaseAnswers.NotAnsweredInTime, "no answer in 300 seconds") : null };
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

        Assert.Equal(2, model.Requests);
        Assert.EndsWith(": " + OrderNewsReader.TimedOut, Assert.Single(Of(run, "IMPA").Morning.NotRead), StringComparison.Ordinal);
        Assert.EndsWith(": " + OrderNewsReader.TimedOut, Assert.Single(Of(run, "PULA").Morning.NotRead), StringComparison.Ordinal);
        Assert.Equal("clear", Of(run, "HEVA").Morning.State);
        Assert.Equal([ReleaseAnswers.NotAnsweredInTime], Query(store, "SELECT DISTINCT cause FROM order_story_answer;"));
    }

    // An answer from a model that is not the version's own is not kept, and ends the asking.
    [Fact]
    public async Task AnAnswerFromAnotherModelIsNotKeptAndEndsTheAsking()
    {
        using var store = await OrderNewsStore();
        var model = new RulingModel { Answers = "another/model" };
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

        Assert.Equal(1, model.Requests);
        Assert.EndsWith(": an answer came from another/model and not " + LabellerModel, Assert.Single(Of(run, "PULA").Morning.NotRead), StringComparison.Ordinal);
        Assert.Empty(Query(store, "SELECT * FROM order_story_answer;"));
    }
}
