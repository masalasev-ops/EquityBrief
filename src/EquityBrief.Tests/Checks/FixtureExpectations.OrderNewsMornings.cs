using EquityBrief.Core.Configuration;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The morning after over the constructed store, worked by hand from what the first one kept: the days asked of the provider again,
// the stories the model is asked, and each order's answer a day on. Then a company whose results came out that morning, the
// question's version as it is written and refused, and each way the command is started.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: Every story and filing read before a buy is kept for good
public partial class FixtureExpectations
{
    static readonly DateOnly OrderSecondDay = new(2027, 1, 6);

    // The night of 5 January as its own steps leave it: every stock's price where it stood but PARA's and any a test closes
    // elsewhere, so the picker's pick is bought at that morning's open and its partner's, which opened above its range, waits for
    // its second; Fundamentals' and Quality's six orders bought at that open by their own record, five of them stocks the first
    // read held their account from; and Sector heavyweights' three with no fill worked yet.
    static void NextNight(TemporaryStore store, params (string Ticker, decimal Close)[] elsewhere)
    {
        var rows = new List<string>();
        var closes = elsewhere.Append(("PARA", 104m)).ToDictionary(one => one.Item1, one => one.Item2, StringComparer.Ordinal);

        foreach (var order in EveryNewsOrder)
        {
            rows.AddRange([BarOf(order.Ticker, OrderReadDay, closes.GetValueOrDefault(order.Ticker, order.Close)), MoveOf(order.Ticker, OrderReadDay)]);
        }

        foreach (var (series, close) in new[] { ("SPY", 100m), ("IJH", 100m), ("IJR", 95m), ("XLE", 94m), ("XLU", 100m), ("XLF", 100m) })
        {
            rows.Add(FundBarOf(series, OrderReadDay, close));
        }

        rows.AddRange(new[] { "improving_trade", "quality_holding" }.Select(table => $"UPDATE {table} SET bought_on = '2027-01-05', fill = '100';"));
        store.Execute(string.Join("\n", rows));
    }

    // A day on: 18 December's story has run its 10 trading days and stops nothing, the results of 12 January are 4 trading days off
    // and those of the 13th 5, and a story that came out after the first read holds its order from the next one. The five books'
    // orders the first morning held are read on their second, their last: Impworth's bad story is a day past its ten, Quadale's
    // results are out and its next are due in April, and the other three are held again. Impfield's and Dipford's stories of the 5th
    // have a close on each side of them, which stood level: Impfield's own forecast was cut, which no price lifts, and Dipford's
    // came out during the session, so none has been traded whole since.
    static readonly (string Ticker, string State, string Reasons, string Line)[] SecondMorningAnswers =
    [
        ("IMPA", "clear", "", "News read from 17 Dec. Bad company news of 18 Dec, which stopped buys to 5 Jan: \"Impworth cuts its forecast\", example.invalid"),
        ("QUAA", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am"),
        ("HEVA", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am"),
        ("QUAB", "held", "results", "News read from 17 Dec. Results expected about 8 Jan, in 2 trading days"),
        ("HEVB", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am. No SEC filings on file, so its news alone was read"),
        ("IMPC", "held", "bad-news", "News read from 17 Dec. Held back by the news until 21 Jan. \"Impfield cuts its forecast\", example.invalid, 5 Jan. The stock is level since. A cut or withdrawn forecast stops buys for all of its 10 trading days, whatever the price does"),
        ("QUAC", "held", "bad-news", "News read from 17 Dec. Held back by the news until 15 Jan. It cut or withdrew its own forecast, 30 Dec. " + NoCloseBefore),
        ("HEVC", "held", "bad-news", "News read from 17 Dec. Held back by the news until 19 Jan. It is filing its accounts late, 31 Dec. " + NoCloseBefore),
        ("DIPC", "held", "results", "News read from 7 Dec. Results due on 13 Jan, in 5 trading days"),
        ("DIPB", "held", "results", "News read from 7 Dec. Results due on 12 Jan, in 4 trading days"),
        ("DIPA", "held", "bad-news", "News read from 7 Dec. Held back by the news until 21 Jan. \"Dipford cuts its forecast\", example.invalid, 5 Jan. The stock is level since, with no full session traded yet. An analyst cut its rating: \"Dipford loses a fan\", example.invalid, 23 Dec. It stops no buy"),
        ("DRIC", "held", "not-read", "News not read, so not bought"),
        ("DRIB", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am. 1 story unclear"),
        ("DRIA", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am. 1 story unclear"),
        ("BROC", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am. Fell with its industry or the market, no news of its own"),
        ("BROB", "held", "bad-news", "News read from 7 Dec. Held back by the news until 14 Jan. \"Broxton cuts it again\", example.invalid, 29 Dec. " + NoCloseBefore),
        ("BROA", "clear", "", "News read from 7 Dec. Bad company news of 15 Dec, which stopped buys to 30 Dec: \"Brodale cuts its forecast\", example.invalid"),
        ("PULC", "clear", "", "News read from 7 Dec. Bad company news of 17 Dec, which stopped buys to 4 Jan: \"Pulcova cuts its forecast\", example.invalid"),
        ("PULB", "clear", "", "News read from 7 Dec. Bad company news of 18 Dec, which stopped buys to 5 Jan: \"Pulbrook cuts its forecast\", example.invalid"),
        ("PULA", "held", "bad-news", "News read from 7 Dec. Held back by the news until 8 Jan. \"Pulmont cuts its forecast\", example.invalid, 22 Dec. " + NoCloseBefore),
        ("PARA", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am"),
    ];

    [Fact]
    public async Task TheNextMorningAsksForWhatIsNewAloneAndStillCountsWhatWasReadBefore()
    {
        using var store = await OrderNewsStore();

        await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories(), new CallClock(InNewYork(OrderReadDay, 8, 30))), new RulingModel()), OrderReadDay);
        NextNight(store);

        var stories = NewsStories();

        stories["DIPA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "DIPA"), OrderReadDay, "Dipford cuts its forecast", CutsItsForecast, hour: 20));

        var clock = new CallClock(InNewYork(OrderSecondDay, 8, 30));
        var (news, model, archive) = (new StockNews(stories, clock), new RulingModel(), new FiledArchive(NewsFilings()));
        var run = await ReadTheMorning(NewsReader(store, clock, news, model, archive), OrderSecondDay);

        Assert.Equal((null, OrderReadDay), (run.Stop, run.Night));
        Assert.Equal(SecondMorningAnswers, run.Orders.Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read))));

        // The provider is asked for the three days before the last one read, since a story can reach it late, and the SEC for the
        // lists alone, every filing in them kept already.
        Assert.Equal(SecondMorningAnswers.Select(answer => (answer.Ticker, new DateOnly(2027, 1, 2), OrderSecondDay)), news.Asked);
        Assert.Equal((20, 20), (archive.Asked.Count, archive.Asked.Count(asked => asked.StartsWith("submissions", StringComparison.Ordinal))));

        // The model is asked the new story, three times for its yes, and the one it could not be read on, twice; no story it has
        // answered.
        Assert.Equal((1, 2, 1, 1, 5), (run.Stories, run.Asked, run.SecondLooks, run.ThirdLooks, model.Requests));
        Assert.Equal(["41"], Query(store, "SELECT COUNT(*) FROM order_story;"));
        Assert.Equal(["2027-01-05|23", "2027-01-06|21"], Query(store, "SELECT session_date, COUNT(*) FROM order_news GROUP BY session_date ORDER BY session_date;"));
    }

    // Results that came out after the last close or before the read are the day's no more; those filed before the last close say
    // nothing of the day's.
    [Theory]
    [InlineData("2027-01-05T11:55:00.000Z", "clear", "News read from 17 Dec. Nothing bad found, read at 8:30 am")]
    [InlineData("2027-01-04T21:05:00.000Z", "clear", "News read from 17 Dec. Nothing bad found, read at 8:30 am")]
    [InlineData("2027-01-04T20:55:00.000Z", "held", "News read from 17 Dec. Results due today, 5 Jan")]
    public async Task ResultsOutSinceTheLastCloseNoLongerStopTheDayAndThoseOutBeforeItDo(string accepted, string state, string line)
    {
        using var store = await OrderNewsStore();
        var filings = NewsFilings();

        filings[SecNumberOf(NewsOrders.Single(order => order.Ticker == "QUAA"))!] = [new("0000900019-27-000001", "8-K", accepted, "2.02,9.01", ("8-K", "CURRENT REPORT", "quaa8k.htm", "<p>Quadale Corp furnished its results.</p>"), ("EX-99.1", "PRESS RELEASE", "quaarelease.htm", "<p>Quadale Corp today reported its results.</p>"))];

        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), new RulingModel(), new FiledArchive(filings)), OrderReadDay);

        Assert.Equal((state, line), (Of(run, "QUAA").Morning.State, SaidOf(Of(run, "QUAA"))));
    }

    // ---- the question's version ----------------------------------------------------

    [Fact]
    public async Task AVersionOfTheQuestionHoldsTheModelItsFileTheQuestionAndTheWindowAndIsWrittenOnlyWhereOneOfThemDiffers()
    {
        using var store = await OrderNewsStore();
        var settings = LabellerSettings(store);
        var file = LocalModelFile.PathOf(LocalModelFile.FolderOf(settings), settings.ModelFile!);
        var sha = await LocalModelFile.HashAsync(LocalModelFile.FolderOf(settings), settings.ModelFile!, CancellationToken.None);
        var output = new StringWriter();

        Assert.Equal(
            [$"{LabellerModel}|{settings.ModelFile}|{sha}|{new FileInfo(file).Length}|{OrderNewsQuestion.Version}|{OrderNewsQuestion.Hash}|{OrderNewsQuestion.BaseHash}|0|{ReadingSettings.Seed}|128|50176|2027-01-05T01:00:00Z"],
            Query(store, "SELECT model, model_file, sha256, size, question_version, question_sha256, base_sha256, CAST(temperature AS INTEGER), seed, answer_tokens, context, written_at FROM order_news_pin;"));

        // The same again is refused, and nothing is written.
        Assert.False(await NewsReader(store, new CallClock(InNewYork(OrderReadNight, 20, 30)), new StockNews(NewsStories()), new RulingModel()).PinAsync(output));
        Assert.Contains("version 1 " + OrderNewsReader.PinUnchanged + ", so no version is written", output.ToString(), StringComparison.Ordinal);

        // A probe another model answered writes none.
        Assert.False(await NewsReader(store, new CallClock(InNewYork(OrderReadNight, 20, 40)), new StockNews(NewsStories()), new RulingModel { Answers = "another/model" }).PinAsync(output));
        Assert.Contains(OrderNewsReader.PinRefused, output.ToString(), StringComparison.Ordinal);
        Assert.Equal(["1"], Query(store, "SELECT COUNT(*) FROM order_news_pin;"));

        // The file under the same name is another: the morning asks nothing under the old version, and a new one is written for it.
        await File.WriteAllTextAsync(file, "another stand-in for the model's weights");

        var model = new RulingModel();
        var differs = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

        Assert.Equal(0, model.Requests);
        Assert.EndsWith(": the model's file differs from the question's version 1", Assert.Single(Of(differs, "PULA").Morning.NotRead), StringComparison.Ordinal);
        Assert.True(await NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 40)), new StockNews(NewsStories()), new RulingModel()).PinAsync(output));

        // The same file at another window differs too.
        var narrower = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 50)), new StockNews(NewsStories()), model, settings: LabellerSettings(store, 8192)), OrderReadDay);

        Assert.EndsWith(": the model's window differs from the question's version 2", Assert.Single(Of(narrower, "PULA").Morning.NotRead), StringComparison.Ordinal);

        // And under the version written for it the whole morning is read.
        var read = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 9, 0)), new StockNews(NewsStories()), model), OrderReadDay);

        Assert.Equal(MorningAnswers.Select(answer => (answer.Ticker, answer.State)), read.Orders.Select(one => (one.Order.Ticker, one.Morning.State)));
        Assert.Equal(["2|37"], Query(store, "SELECT pin, COUNT(*) FROM order_story_answer GROUP BY pin;"));
    }

    // ---- how the command is started ------------------------------------------------

    static async Task<(int Code, string Said, string Refused, int Asked)> OrderNewsSays(TemporaryStore store, DateTimeOffset at, params string[] args)
    {
        var clock = new CallClock(at);
        var (news, model, output, error) = (new StockNews(NewsStories(), clock), new RulingModel(), new StringWriter(), new StringWriter());
        var code = await OrderNewsVerb.RunAsync(["order-news", .. args], NewsReader(store, clock, news, model), clock, output, error);

        return (code, output.ToString(), error.ToString(), news.Requests + model.Requests);
    }

    [Fact]
    public async Task TheCommandListsItsOrdersWithNothingAskedReadsAtHalfPastEightOnATradingDayAndByHandAtAnyHour()
    {
        using var store = await OrderNewsStore();

        // With no option, the orders it would read.
        var listed = await OrderNewsSays(store, InNewYork(OrderReadDay, 7, 0));

        Assert.Equal((0, string.Empty, 0), (listed.Code, listed.Refused, listed.Asked));
        Assert.Contains("order-news: 23 order(s) of 23 stock(s) could buy on 2027-01-05, as the night of 2027-01-04 left them; nothing is asked", listed.Said, StringComparison.Ordinal);
        Assert.Contains("  PULA   Bounce in an uptrend on the S&P 500, picked 21 Dec, buys at $50.00 to 21 Jan; news from 7 Dec\r\n".ReplaceLineEndings(), listed.Said, StringComparison.Ordinal);
        Assert.Contains("  QUAC   Quality at a fair price on the S&P 600, picked 4 Jan, buys at $101.00 or less to 6 Jan; news from 17 Dec\r\n".ReplaceLineEndings(), listed.Said, StringComparison.Ordinal);
        Assert.Contains("; news from 17 Dec; held by a buyout alone", Assert.Single(listed.Said.Split('\n'), line => line.StartsWith("  PICA ", StringComparison.Ordinal)), StringComparison.Ordinal);

        // The morning's own read begins at 8:30 am, on a trading day.
        var early = await OrderNewsSays(store, InNewYork(OrderReadDay, 8, 29), "--word");
        var holiday = await OrderNewsSays(store, InNewYork(new DateOnly(2027, 1, 1), 8, 30), "--word");

        Assert.Equal((1, 0), (early.Code, early.Asked));
        Assert.Contains("the morning's read begins at 8:30 am in New York", early.Refused, StringComparison.Ordinal);
        Assert.Equal((0, 0), (holiday.Code, holiday.Asked));
        Assert.Contains("2027-01-01 is no trading day, so nothing is asked", holiday.Said, StringComparison.Ordinal);
        Assert.Empty(Query(store, "SELECT * FROM order_news;"));

        var morning = await OrderNewsSays(store, InNewYork(OrderReadDay, 8, 30), "--word");

        Assert.Equal(0, morning.Code);
        Assert.Equal(["2027-01-05|08:30|23"], Query(store, "SELECT session_date, slot, COUNT(*) FROM order_news GROUP BY session_date, slot;"));

        // Past 9:25 every order reads not read, and the command says so by its code.
        var late = await OrderNewsSays(store, InNewYork(OrderReadDay, 9, 25), "--word");

        Assert.Equal((1, 0), (late.Code, late.Asked));
        Assert.Contains("stopped: " + OrderNewsReader.TooLate, late.Said, StringComparison.Ordinal);

        foreach (var wrong in new[] { new[] { "--sideways" }, ["--word", "--now"], ["--paper-trades", "--fetch", "--draw"], ["--paper-trades", "--text", "0"], ["--now", "2027-01-05"] })
        {
            var refused = await OrderNewsSays(store, InNewYork(OrderReadDay, 9, 0), wrong);

            Assert.Equal((1, 0), (refused.Code, refused.Asked));
            Assert.StartsWith("order-news: ", refused.Refused, StringComparison.Ordinal);
        }
    }

    // By hand after the close the next trading day's orders are read, under a slot of its own.
    [Fact]
    public async Task AReadByHandAfterTheCloseIsForTheNextTradingDay()
    {
        using var store = await OrderNewsStore();
        var said = await OrderNewsSays(store, InNewYork(OrderReadNight, 17, 0), "--now");

        Assert.Equal(0, said.Code);
        Assert.Equal(["2027-01-05|hand|23"], Query(store, "SELECT session_date, slot, COUNT(*) FROM order_news GROUP BY session_date, slot;"));

        // IMPC's bad story of the next morning was not out yet, so its order could buy as the evening knew it.
        Assert.Equal(["clear"], Query(store, "SELECT state FROM order_news WHERE ticker = 'IMPC';"));

        // 4 pm ends the day; before a holiday and a weekend the next trading day is the Monday after them.
        Assert.Equal(
            [OrderReadNight, OrderReadDay, OrderReadNight],
            new[] { InNewYork(OrderReadNight, 15, 59), InNewYork(OrderReadNight, 16, 0), InNewYork(new DateOnly(2026, 12, 31), 17, 0) }.Select(at => OrderNewsVerb.DayOf(at, new CallClock(at))));
    }
}
