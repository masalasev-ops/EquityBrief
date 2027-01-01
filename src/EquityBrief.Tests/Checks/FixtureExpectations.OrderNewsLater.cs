using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Releases;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What the third look reads beside the story itself, over the constructed store: the answers an earlier version of the question
// gave, the prospectus a sale of shares rests on, the results a shortfall tells of, and the first close a buy waits for.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
// see: Bad company news stops a buy for 10 trading days from the story's own date
public partial class FixtureExpectations
{
    // The constructed morning's stories and answers as an earlier version of the question left them under its own hashes, its pin
    // the first, with this build's version written after it.
    static async Task<TemporaryStore> ReadUnder(int version, string hash, string? baseHash)
    {
        var store = await OrderNewsStore(pinned: false);
        var settings = LabellerSettings(store);
        var folder = LocalModelFile.FolderOf(settings);
        var sha = await LocalModelFile.HashAsync(folder, settings.ModelFile!, CancellationToken.None);
        (string Column, object Value)[] pin =
        [
            ("model", LabellerModel), ("model_file", settings.ModelFile!), ("sha256", sha), ("size", new FileInfo(LocalModelFile.PathOf(folder, settings.ModelFile!)).Length),
            ("modified", "2026-12-20T00:00:00Z"), ("runtime_name", "r"), ("runtime_version", "1"), ("question_version", version), ("question_sha256", hash), ("temperature", 0.0),
            ("seed", ReadingSettings.Seed), ("answer_tokens", 128), ("context", 50176), ("written_at", "2027-01-04T20:00:00Z"), ("run_id", "earlier"),
        ];

        store.Execute(RowOf("order_news_pin", baseHash is null ? pin : [.. pin, ("base_sha256", baseHash)]));

        // The stories are kept by a morning that asks nothing, its version not this build's.
        await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 0)), new StockNews(NewsStories()), new RulingModel()), OrderReadDay);

        // The answers are those of the same stories read whole in a store of its own, less the third look where the version had none.
        using var whole = await OrderNewsStore();

        await ReadTheMorning(NewsReader(whole, new CallClock(InNewYork(OrderReadDay, 8, 0)), new StockNews(NewsStories()), new RulingModel()), OrderReadDay);

        using (var connection = store.Open())
        using (var copy = connection.CreateCommand())
        {
            var columns = "answer, kind, sentence, words, cause, second, second_cause, sentences, whole, prompt_tokens, seconds" + (version == 1 ? string.Empty : ", third");

            copy.CommandText = $"ATTACH DATABASE $file AS given; INSERT INTO order_story_answer (ticker, story_id, pin, run_id, asked_at, {columns}) SELECT ticker, story_id, 1, 'earlier', '2027-01-04T20:10:00Z', {columns} FROM given.order_story_answer; DETACH DATABASE given;";
            copy.Parameters.AddWithValue("$file", whole.DatabaseFile);
            copy.ExecuteNonQuery();
        }

        Assert.Equal(["1|37"], Query(store, "SELECT pin, COUNT(*) FROM order_story_answer GROUP BY pin;"));
        Assert.True(await NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 10)), new StockNews(NewsStories()), new RulingModel()).PinAsync(TextWriter.Null));
        Assert.Equal(["1|earlier", "2|"], Query(store, "SELECT id, IIF(run_id = 'earlier', run_id, '') FROM order_news_pin ORDER BY id;"));

        return store;
    }

    // An answer to the first two looks stands under every version that puts them in the same words to the same model, so a third
    // look added to them, or put in other words, is asked of the stories they held and of no other. A version whose first two looks
    // differ asks every story again. The one story no version could read is asked in each case, and whose news each story is that would
    // stop a buy or tells an analyst's view, which none of them asked.
    [Theory]
    [InlineData(1, null, false, 1, 0, 11, 24)]
    [InlineData(2, "another third look", false, 1, 0, 11, 24)]
    [InlineData(2, "another first look", true, 37, 13, 11, 73)]
    public async Task AnAnswerToTheFirstTwoLooksStandsUnderEveryVersionThatAsksThemTheSame(int version, string? hash, bool otherBase, int asked, int second, int third, int requests)
    {
        using var store = await ReadUnder(version, hash ?? OrderNewsQuestion.BaseHash, version == 1 ? null : otherBase ? "another base" : OrderNewsQuestion.BaseHash);

        var model = new RulingModel();
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), model), OrderReadDay);

        Assert.Equal((asked, second, third, requests), (run.Asked, run.SecondLooks, run.ThirdLooks, model.Requests));
        Assert.Equal(MorningAnswers, run.Orders.Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read))));

        // Each third look given to answers carried from the earlier version stands in a row of this one's that names it, the first
        // two as they stood.
        Assert.Equal(otherBase ? [] : ["2|1|11"], Query(store, "SELECT pin, carried_from, COUNT(*) FROM order_story_answer WHERE carried_from IS NOT NULL GROUP BY pin, carried_from;"));
        Assert.Empty(Query(store, "SELECT one.ticker FROM order_story_answer AS one JOIN order_story_answer AS given ON given.ticker = one.ticker AND given.story_id = one.story_id AND given.pin = 1 WHERE one.carried_from IS NOT NULL AND (one.answer, one.kind, one.sentence, one.words, one.second) IS NOT (given.answer, given.kind, given.sentence, given.words, given.second);"));

        // Asked again that morning, nothing but the unread one is put to it.
        var again = new RulingModel();

        await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 9, 0)), new StockNews(NewsStories()), again), OrderReadDay);
        Assert.Equal(2, again.Requests);
    }

    // IMPB is told on 18 December to be selling new shares, which stops a buy beside a filing of its own from the tenth trading day
    // before, 4 December. Its order's own days begin on the 17th, so a prospectus of the days before them is kept for this alone,
    // and an 8-K of those days is not asked for.
    [Theory]
    [InlineData("424B5", "2026-12-04T15:00:00.000Z", true)]
    [InlineData("424B5", "2026-12-03T15:00:00.000Z", false)]
    [InlineData("8-K", "2026-12-08T15:00:00.000Z", false)]
    public async Task ASaleOfSharesRestsOnAProspectusOfTheTenTradingDaysBeforeItIsTold(string form, string accepted, bool stops)
    {
        using var store = await OrderNewsStore();
        var order = NewsOrders.Single(one => one.Ticker == "IMPB");
        var (stories, filings) = (NewsStories(), NewsFilings());

        stories["IMPB"].Add(NewsOf(order, new DateOnly(2026, 12, 18), "Impstead sells new shares", "It sells new shares of its own for cash."));
        filings[SecNumberOf(order)!] = [new("0000900014-26-000005", form, accepted, form == "8-K" ? "8.01" : string.Empty)];

        var read = Of(await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(stories), new RulingModel(), new FiledArchive(filings)), OrderReadDay), "IMPB");

        Assert.Equal(
            stops
                ? ("held", "News read from 17 Dec. Held back by the news until 6 Jan. \"Impstead sells new shares\", example.invalid, 18 Dec. " + NoCloseBefore + ". No results date on file")
                : ("clear", "News read from 17 Dec. Nothing bad found, read at 8:30 am. No results date on file"),
            (read.Morning.State, SaidOf(read)));
        Assert.Equal(stops ? [] : [OrderStoryRule.NoFiling], read.Morning.LetGo.Select(story => story.Why));
        Assert.Equal(form == "8-K" ? [] : [form + "|listed"], Query(store, "SELECT form, state FROM order_story WHERE ticker = 'IMPB' AND source = 'filing';"));
    }

    // PULB's cut forecast of 18 December stops its order to 5 January by its own date. Where its results came out on the 15th, three
    // trading days before, whichever of the store's sources says so, it tells of them and stops to the 30th alone; results of a
    // later day are none it could tell of.
    [Theory]
    [InlineData("calendar", "2026-12-15", true)]
    [InlineData("reported_quarter", "2026-12-15", true)]
    [InlineData("filing", "2026-12-15", true)]
    [InlineData("calendar", "2026-12-21", false)]
    public async Task AShortfallTellsOfTheLastResultsOnFileByItsOwnDay(string source, string on, bool counted)
    {
        using var store = await OrderNewsStore();
        var filings = NewsFilings();

        if (source == "filing")
        {
            filings[SecNumberOf(NewsOrders.Single(order => order.Ticker == "PULB"))!] = [new("0000900002-26-000007", "8-K", on + "T21:05:00.000Z", "2.02,9.01", ("8-K", "CURRENT REPORT", "pulb8k.htm", "<p>Pulbrook Inc furnished its results.</p>"))];
        }
        else
        {
            store.Execute(source == "calendar"
                ? RowOf("calendar", ("ticker", "PULB"), ("event_date", on), ("kind", "earnings"), ("timing", "before"), ("detail", "constructed"), ("observed_at", on + "T22:00:00Z"))
                : RowOf("reported_quarter", ("ticker", "PULB"), ("fetched_at", on + "T23:00:00Z"), ("session_date", on), ("period_end", "2026-11-30"), ("report_date", on)));
        }

        var read = Of(await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), new RulingModel(), new FiledArchive(filings)), OrderReadDay), "PULB");

        Assert.Equal(
            counted
                ? ("clear", "News read from 7 Dec. Bad company news of 18 Dec, which stopped buys to 30 Dec, counted from its results of 15 Dec: \"Pulbrook cuts its forecast\", example.invalid")
                : ("held", "News read from 7 Dec. Held back by the news until 6 Jan. \"Pulbrook cuts its forecast\", example.invalid, 18 Dec. " + NoCloseBefore),
            (read.Morning.State, SaidOf(read)));
    }

    // The model calls IMPB's forecast lowered both times, its shares not having moved on it. The buy stops only where the story's own
    // text says that it was.
    [Theory]
    [InlineData("It gave a prudent full-year forecast.", false)]
    [InlineData("It gave a prudent full-year forecast, which it lowered.", true)]
    public async Task ALoweredForecastStopsABuyOnlyWhereTheStorysOwnTextSaysSo(string words, bool stops)
    {
        using var store = await OrderNewsStore();
        var stories = NewsStories();

        stories["IMPB"].Add(NewsOf(NewsOrders.Single(one => one.Ticker == "IMPB"), new DateOnly(2026, 12, 18), "Impstead speaks of its year", words));

        var read = Of(await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(stories), new RulingModel()), OrderReadDay), "IMPB");

        Assert.Equal(
            stops
                ? ("held", "News read from 17 Dec. Held back by the news until 6 Jan. \"Impstead speaks of its year\", example.invalid, 18 Dec. " + NoCloseBefore + ". No results date on file")
                : ("clear", "News read from 17 Dec. Nothing bad found, read at 8:30 am. No results date on file"),
            (read.Morning.State, SaidOf(read)));
        Assert.Equal(stops ? [] : [OrderStoryRule.NotSaidLowered], read.Morning.LetGo.Select(story => story.Why));
    }

    // HEVA ends a merger before the open of 5 January, which stops a buy only where its shares fall on it, so its order waits for
    // that day's close. It has closed at $100.00 since 1 December, trading $1.00 to each side until 4 January, whose bar holds one
    // price: a typical day is 26 dollars over 14 sessions, $1.86. Down $2.00 it is bad from the 5th, and down $1.00 it is let go.
    [Theory]
    [InlineData(98, "held", "bad-news", "News read from 17 Dec. Held back by the news until 21 Jan. \"Hevland ends its merger\", example.invalid, 5 Jan. The stock is 2.0% down since")]
    [InlineData(99, "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am")]
    public async Task ABuyWaitsForTheFirstCloseAfterItsNewsAndTheNextMorningReadsWhatItCameTo(double close, string state, string reasons, string line)
    {
        using var store = await OrderNewsStore();
        var stories = NewsStories();

        stories["HEVA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "HEVA"), OrderReadDay, "Hevland ends its merger", "It ended its merger with a rival after months of talks.", hour: 12));

        for (var day = OnDay("1 Dec 2026"); day < OrderReadNight; day = OrderNewsDays.Step(day, 1))
        {
            store.Execute(RowOf(
                "bar",
                ("ticker", "HEVA"), ("session_date", Day(day)), ("open", "100.00"), ("high", "101.00"), ("low", "99.00"), ("close", "100.00"),
                ("volume", 1000000), ("source", "constructed"), ("observed_at", Day(day) + "T22:00:00Z"), ("raw_close", "100.00")));
        }

        var first = Of(await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(stories), new RulingModel()), OrderReadDay), "HEVA");

        Assert.Equal(
            ("held", OrderMorning.NotSettledReason, "News read from 17 Dec. News not settled yet: \"Hevland ends its merger\", example.invalid, 5 Jan. It stops buys until its shares have closed on 5 Jan"),
            (first.Morning.State, string.Join(',', first.Morning.Reasons), SaidOf(first)));

        NextNight(store, ("HEVA", (decimal)close));

        var next = Of(await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderSecondDay, 8, 30)), new StockNews(stories), new RulingModel()), OrderSecondDay), "HEVA");

        Assert.Equal((state, reasons, line), (next.Morning.State, string.Join(',', next.Morning.Reasons), SaidOf(next)));
    }
}
