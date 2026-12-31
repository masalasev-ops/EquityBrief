using EquityBrief.Api.Reading;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.OrderNews;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: an order after a story of its stock is marked as the wrong one. The check after the press reads the morning
// again from what the store keeps: a hold resting on that story alone is lifted, one with a second reason stands, and an order that
// buys at the open or whose price was reached keeps its answer. Its line and Run say so at each step, and the press taken back puts
// the hold back.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public partial class FixtureExpectations
{
    static string StoryOf(string ticker, DateOnly on) => StoryKey.Of($"https://example.invalid/{ticker}/{Day(on)}-15");

    static void Marks(TemporaryStore store, string ticker, string story, string title, bool wrong, DateTimeOffset at) => store.Execute(
        "INSERT INTO news_press (ticker, company, story_key, wrong, title, link, source, published_at, text, kind, direction, pressed_at) VALUES " +
        FormattableString.Invariant($"('{ticker}', 'Constructed', '{story}', {(wrong ? 1 : 0)}, '{title}', NULL, 'example.invalid', '2026-12-22T15:00:00Z', 'Constructed.', 'guidance', 'negative', '{at.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}');"));

    static string MarkedAt845(string title) => "You marked \"" + title + "\" as the wrong story at 8:45 am";

    // Worked by hand. Six stories are marked at 8:45. Before the 10 am check each line says what it will come to: Pulmont's nothing else
    // holds, so that check can free it; Pulbrook's newer one leaves the older of 18 December, which holds it to 6 January by itself;
    // Impworth's order buys at the open of its one morning, which no check can free; and the picker's and the analyst's are told beside lines that no
    // longer count them. At 10 am Pulmont, Pulbrook, Picton and Dipford are read again and change, Pulmont alone no longer held.
    // Broxton's price was reached by then and Impworth's open is past, so both keep their answers, and a second check changes nothing.
    [Fact]
    public async Task TheCheckAfterAPressFreesAnOrderNothingElseHoldsAndLeavesEveryOtherAnswerStanding()
    {
        using var store = await OrderNewsStore();
        var stories = NewsStories();

        // Impworth's typical move is not on file, so its order has no range and buys at whatever price it opens.
        store.Execute("DELETE FROM indicator WHERE ticker = 'IMPA';");

        stories["PULB"].Add(NewsOf(EveryNewsOrder.Single(order => order.Ticker == "PULB"), new(2026, 12, 23), "Pulbrook trims it once more", "Pulbrook cut its full-year forecast again, this time for the summer."));

        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(stories), new RulingModel()), OrderReadDay);

        Assert.Equal(("held", "bad-news", "News read from 7 Dec. Held back by the news until 11 Jan. \"Pulbrook trims it once more\", example.invalid, 23 Dec. " + NoCloseBefore + ". 1 more bad story"), AnswerOf(run, "PULB"));

        Assert.Null(Of(run, "IMPA").Order.Price);

        var pressed = InNewYork(OrderReadDay, 8, 45);

        foreach (var (ticker, on, title) in new (string, DateOnly, string)[]
        {
            ("PULA", new(2026, 12, 22), "Pulmont cuts its forecast"),
            ("PULB", new(2026, 12, 23), "Pulbrook trims it once more"),
            ("IMPA", new(2026, 12, 18), "Impworth cuts its forecast"),
            ("BROB", new(2026, 12, 29), "Broxton cuts it again"),
            ("PICA", new(2026, 12, 22), "Picton cuts its forecast"),
            ("DIPA", new(2026, 12, 23), "Dipford loses a fan"),
        })
        {
            Marks(store, ticker, StoryOf(ticker, on), title, wrong: true, pressed);
        }

        // Hevbury's only story is marked and taken back a minute later, so its order comes to the answer it stands under and no row is
        // written beside it. A story of Pulmont's that came out at 9:15 and was kept since is none its morning could have read.
        Marks(store, "HEVB", StoryOf("HEVB", new(2026, 12, 28)), "Hevbury opens a new office", wrong: true, pressed);
        Marks(store, "HEVB", StoryOf("HEVB", new(2026, 12, 28)), "Hevbury opens a new office", wrong: false, InNewYork(OrderReadDay, 8, 46));
        store.Execute("""
            CREATE TEMP TABLE since AS SELECT * FROM order_story WHERE ticker = 'PULA' AND title = 'Pulmont cuts its forecast';
            UPDATE since SET story_id = 'since', published_at = '2027-01-05T14:15:00Z', title = 'Pulmont cuts it once more', link = 'https://example.invalid/PULA/since';
            INSERT INTO order_story SELECT * FROM since;
            """);

        async Task<OrderNewsSaid> Said(string ticker, int hour, int minute)
        {
            var order = Of(run, ticker).Order;

            return (await new PaperReads(store.DatabaseFile).OrderNewsOnAsync(OrderReadDay, InNewYork(OrderReadDay, hour, minute), startSet: false)).Of(order.Index, order.Who, order.Ticker, order.Listed)!;
        }

        async Task<string> Changed(string ticker, int hour, int minute) =>
            (await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(OrderReadDay, hour, minute), SessionZones.UnitedStates)).NewsTestAsync())!.Marked.Single(row => row.Ticker == ticker).Changed;

        string Row(string ticker, string columns = "state, reasons") => string.Join(" then ", Query(store, $"SELECT {columns} FROM order_news WHERE ticker = '{ticker}' ORDER BY rowid;"));

        var pulbrook = MarkedAt845("Pulbrook trims it once more") + ". It no longer counts for PULB. The order is still held back. " + WholeLine("PULB", MorningAnswers.Single(answer => answer.Ticker == "PULB").Line);
        var impworth = MarkedAt845("Impworth cuts its forecast") + ". It no longer counts for IMPA, and nothing else holds this order. It stays held back on 5 Jan, its last day";
        var picton = WholeLine("PICA", "News read from 17 Dec. Nothing bad found, read at 8:30 am") + ". " + MarkedAt845("Picton cuts its forecast");
        var dipford = WholeLine("DIPA", "News read from 7 Dec. Nothing bad found, read at 8:30 am") + ". " + MarkedAt845("Dipford loses a fan");

        Assert.Equal((true, MarkedAt845("Pulmont cuts its forecast") + ". It no longer counts for PULA, and nothing else holds this order. The 10 am check reads the news again and can free it"), ((await Said("PULA", 8, 50)).Held, (await Said("PULA", 8, 50)).Text));
        Assert.Equal((true, pulbrook), ((await Said("PULB", 8, 50)).Held, (await Said("PULB", 8, 50)).Text));
        Assert.Equal((true, impworth), ((await Said("IMPA", 8, 50)).Held, (await Said("IMPA", 8, 50)).Text));
        Assert.Equal((false, picton), ((await Said("PICA", 8, 50)).Held, (await Said("PICA", 8, 50)).Text));
        Assert.Equal((false, dipford), ((await Said("DIPA", 8, 50)).Held, (await Said("DIPA", 8, 50)).Text));
        Assert.Equal("Nothing yet: the next check reads its order again", await Changed("PULA", 8, 50));

        // The button that takes the press back stands where the line tells of the story, and an unmarked story of the same line keeps its
        // own.
        var drawn = OrderNewsLine.Drawn(await Said("PULB", 8, 50));

        Assert.Equal(
            [("PULB", StoryOf("PULB", new(2026, 12, 23)), WrongStory.No), ("PULB", StoryOf("PULB", new(2026, 12, 18)), WrongStory.Yes)],
            System.Text.RegularExpressions.Regex.Matches(drawn, "data-press=\"/news/wrong/([A-Z]+)\" data-story=\"([^\"]+)\" data-wrong=\"([a-z]+)\"").Select(button => (button.Groups[1].Value, button.Groups[2].Value, button.Groups[3].Value)));
        Assert.Equal(["Take it back"], System.Text.RegularExpressions.Regex.Matches(OrderNewsLine.Drawn(await Said("PULA", 8, 50)), "<button[^>]*>([^<]*)</button>").Select(button => button.Groups[1].Value));

        // A line drawn with no stock named has no stock to mark its story for, and so no button.
        Assert.DoesNotContain("<button", OrderNewsLine.Words((await Said("PULB", 8, 50)).Line), StringComparison.Ordinal);

        // The 10 am check. Nothing is asked of the provider of news or of the model, whose answers the store keeps.
        var broxton = Of(run, "BROB").Order;
        HashSet<(string, string, string, DateOnly)> reached = [(broxton.Index, broxton.Who, broxton.Ticker, broxton.Listed)];
        var (news, model) = (new StockNews(stories), new RulingModel());
        var said = await NewsReader(store, new CallClock(InNewYork(OrderReadDay, 10, 0)), news, model).AfterPressesAsync(OrderReadDay, reached, null, TextWriter.Null);

        Assert.Equal("4 order(s) answered again after a story of theirs was marked as the wrong one or taken back, 1 of them no longer held back", said);
        Assert.Equal((0, 0), (news.Requests, model.Requests));
        Assert.Equal(["ok|4|press|" + said], Query(store, "SELECT outcome, rows_written, json_extract(detail, '$.kind'), json_extract(detail, '$.said') FROM run_log WHERE run_id = 'order-news-20270105T150000Z-press';"));
        Assert.Equal(("held|bad-news then clear|", "held|bad-news then held|bad-news", "shown|bad-news then clear|", "clear| then clear|"), (Row("PULA"), Row("PULB"), Row("PICA"), Row("DIPA")));
        Assert.Equal(("held|bad-news", "held|bad-news", "clear|"), (Row("IMPA"), Row("BROB"), Row("HEVB")));

        // The rows written beside the morning's stop buys as it did, each of the 4 under its own run.
        Assert.Equal("08:30|1|order-news-20270105T133000Z then 08:30|1|order-news-20270105T150000Z-press", Row("PULA", "slot, binds, run_id"));

        Assert.Equal((false, WholeLine("PULA", "News read from 7 Dec. Nothing bad found, read at 8:30 am") + ". " + MarkedAt845("Pulmont cuts its forecast")), ((await Said("PULA", 10, 5)).Held, (await Said("PULA", 10, 5)).Text));
        Assert.Equal((pulbrook, impworth, picton, dipford), ((await Said("PULB", 10, 5)).Text, (await Said("IMPA", 10, 5)).Text, (await Said("PICA", 10, 5)).Text, (await Said("DIPA", 10, 5)).Text));
        Assert.Equal(
            ("Freed its order at 10 am", "Nothing yet: another story still holds the order", "Nothing: its order ended while the news still held it", "It held no order. One less bad story on its page"),
            (await Changed("PULA", 10, 5), await Changed("PULB", 10, 5), await Changed("IMPA", 10, 5), await Changed("PICA", 10, 5)));

        Assert.Null(await NewsReader(store, new CallClock(InNewYork(OrderReadDay, 10, 6)), new StockNews(stories), new RulingModel()).AfterPressesAsync(OrderReadDay, reached, null, TextWriter.Null));

        // Taken back, the story counts again from the next check: the order is held as its morning answered, in its morning's own words.
        Marks(store, "PULA", StoryOf("PULA", new(2026, 12, 22)), "Pulmont cuts its forecast", wrong: false, InNewYork(OrderReadDay, 10, 10));

        Assert.Equal(
            "1 order(s) answered again after a story of theirs was marked as the wrong one or taken back, 0 of them no longer held back",
            await NewsReader(store, new CallClock(InNewYork(OrderReadDay, 15, 0)), new StockNews(stories), new RulingModel()).AfterPressesAsync(OrderReadDay, reached, null, TextWriter.Null));
        Assert.Equal((true, WholeLine("PULA", MorningAnswers.Single(answer => answer.Ticker == "PULA").Line)), ((await Said("PULA", 15, 5)).Held, (await Said("PULA", 15, 5)).Text));

        // Marked again after the day's last check, the order has more mornings, and the next one leaves the story out.
        Marks(store, "PULA", StoryOf("PULA", new(2026, 12, 22)), "Pulmont cuts its forecast", wrong: true, InNewYork(OrderReadDay, 15, 10));

        Assert.Equal(
            "You marked \"Pulmont cuts its forecast\" as the wrong story at 3:10 pm. It no longer counts for PULA, and nothing else holds this order. It stays held back on 5 Jan, and the next morning's read leaves that story out",
            (await Said("PULA", 15, 15)).Text);
        Assert.Equal("Nothing yet: the next check reads its order again", await Changed("PULA", 15, 15));

        // A later morning read without an order it still held has seen it end.
        store.Execute(RowOf(
            "order_news",
            ("session_date", "2027-01-06"), ("slot", OrderNewsReader.Morning), ("index_code", "GSPC"), ("who", "another"), ("ticker", "PARA"), ("listed", "2027-01-05"), ("run_id", "later"), ("last_day", "2027-01-06"),
            ("stops", 0), ("binds", 1), ("state", "clear"), ("reasons", ""), ("detail", Of(run, "PARA").Morning.ToJson()), ("read_at", "2027-01-06T13:30:00Z")));

        Assert.Equal(("Nothing: its order ended while the news still held it", "Nothing: its order ended while the news still held it"), (await Changed("PULB", 15, 5), await Changed("IMPA", 15, 5)));
    }

    // The checks of the day hand each press to the reader that answers it: at 10 am with every order whose price was reached by then, and
    // what it came to stands in the check's own row; one that breaks holds back no row and is said there; and at 4:30 pm, with the
    // exchange shut, nothing is asked.
    [Fact]
    public async Task AFillCheckHandsEachPressToTheReaderWhileTheExchangeIsOpenAndSaysWhatItCameTo()
    {
        using var store = await OrderNewsStore();

        await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), new RulingModel()), OrderReadDay);

        var asked = new List<(DateOnly Day, string[] Reached)>();

        Task<string?> Answers(DateOnly day, IReadOnlySet<(string Index, string Who, string Ticker, DateOnly Listed)> reached, CancellationToken stop)
        {
            asked.Add((day, [.. reached.Select(one => one.Ticker).Order(StringComparer.Ordinal)]));

            return Task.FromResult<string?>("2 order(s) answered again");
        }

        var (_, row) = await CheckedWithAPhone(store, new TimeOnly(10, 0), null, afterPresses: Answers);

        // All but the two that did not come down and the two that opened under the price their books' orders buy down to.
        string[] reached = [.. EveryNewsOrder.Select(order => order.Ticker).Except(["PULB", "PULC", "IMPB", "HEVC"]).Order(StringComparer.Ordinal)];

        Assert.Equal(OrderReadDay, Assert.Single(asked).Day);
        Assert.Equal(reached, asked[0].Reached);
        Assert.Contains("; 2 order(s) answered again", row, StringComparison.Ordinal);

        var (_, last) = await CheckedWithAPhone(store, ReachChecks.Confirmation, null, afterPresses: Answers);

        Assert.Single(asked);
        Assert.DoesNotContain("answered again", last, StringComparison.Ordinal);

        var (_, broke) = await CheckedWithAPhone(store, new TimeOnly(15, 0), null, afterPresses: (_, _, _) => throw new InvalidOperationException("a constructed fault"));

        Assert.Contains("; the orders of a story marked as the wrong one were not answered again, which its log says why", broke, StringComparison.Ordinal);
    }

    // A story's address is read without the spaces a feed may send around it, and a story with none by its title and its instant.
    [Fact]
    public void AStoryHasOneKeyHoweverTheFeedSpacesItsAddress()
    {
        var at = InNewYork(OrderReadDay, 8, 30);

        Assert.Equal(StoryKey.Of("https://example.invalid/one"), StoryKey.Of(" https://example.invalid/one \n"));
        Assert.Equal(StoryKey.Of("https://example.invalid/one"), StoryKey.Of("https://example.invalid/one ", "A title", at));
        Assert.NotEqual(StoryKey.Of("https://example.invalid/one"), StoryKey.Of("https://example.invalid/two"));
        Assert.Equal(StoryKey.Of(null, "A title", at), StoryKey.Of(" ", " A title ", at.ToUniversalTime()));
        Assert.NotEqual(StoryKey.Of(null, "A title", at), StoryKey.Of(null, "A title", at.AddSeconds(1)));
    }

    // What marking a story changed where its stock has several orders, each of the four ways one can stand since counted apart.
    [Fact]
    public async Task AMarkedStorysChangeCountsTheOrdersItFreedAndThoseItDidNotEachByWhatHoldsThem()
    {
        using var store = await OrderNewsStore();
        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(NewsStories()), new RulingModel()), OrderReadDay);

        var (held, clear, unread) = (Of(run, "PULA").Morning, Of(run, "PULA").Morning with { Bad = [] }, Of(run, "PULA").Morning with { Bad = [], NotRead = ["the model gave no answer to 1 story"] });
        var story = new MarkedStory(StoryOf("PULA", new(2026, 12, 22)), "Pulmont cuts its forecast", null, InNewYork(OrderReadDay, 8, 45));

        OrderAnswer One(string who, OrderMorning answer, int hour, bool ended = false) => new("GSPC", who, OrderPickNight, OrderReadDay, InNewYork(OrderReadDay, hour, hour == 8 ? 31 : 0), answer, ended);

        Assert.Equal(
            "Freed 1 of its 4 orders at 3 pm. The next check reads 1 of its 4 orders again. 1 of its 4 orders is still held: news that could not be read still holds it. 1 of its 4 orders ended while the news still held it",
            MarkedChange.Of(story, "negative",
            [
                One("a", held, 8), One("b", held, 8), One("c", held, 8), One("d", held, 8, ended: true), One("e", clear, 8),
                One("a", clear, 15), One("c", unread, 15),
            ]));
        Assert.Equal("It held no order. One less good story on its page", MarkedChange.Of(story, "positive", [One("e", clear, 8)]));
        Assert.Equal("It held no order", MarkedChange.Of(story, null, []));
    }
}
