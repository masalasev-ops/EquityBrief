using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Shortlist;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// A trading day's news of every order as every page and message takes it: from the night before the read to the day's end, what the
// checks of the day find beside what the morning did, and whose buy it keeps back.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public partial class FixtureExpectations
{
    // Who placed a constructed order, as its rows name it.
    static string PlacedBy(NewsOrder order) => order.Ticker switch
    {
        "PICA" => OrderChanges.Picker + " on the S&P 500",
        "PARA" => OrderChanges.PartnerWhoOn("S&P 500"),
        _ => SetupNames.WhoOf(order.Family, Universes.ByCode(order.Index)!.Name),
    };

    // What a day's news says of each of the 23 orders, in a few words; none where it says nothing.
    static string?[] SaidOn(OrderNewsBook news) =>
    [
        .. EveryNewsOrder.Select(order => news.Of(order.Index, PlacedBy(order), order.Ticker, order.Monthly || order.Family.Length == 0 ? OrderReadNight : OrderPickNight) is { } said
            ? order.Ticker + " " + said.State + ": " + said.Text
            : null),
    ];

    // The 5th's read is the first that stops a buy. Before it a page promises a read only where the scheduler starts one, from that
    // read on each morning says it is to come until 9:25 am, and an order it left without an answer then reads as not read.
    [Fact]
    public async Task ADaysNewsReadsTheSameFromTheNightBeforeItToItsEnd()
    {
        using var store = await OrderNewsStore();
        var reads = new PaperReads(store.DatabaseFile);

        Task<OrderNewsBook> At(DateOnly day, DateTimeOffset now, bool startSet = false) => reads.OrderNewsOnAsync(day, now, startSet);

        string?[] Each(string said) => [.. EveryNewsOrder.Select(order => order.Ticker + " " + said)];

        Assert.All(SaidOn(await At(OrderReadDay, InNewYork(OrderReadNight, 20, 0))), Assert.Null);
        Assert.Equal(Each("to-come: News to be read at 8:30 am on 5 Jan"), SaidOn(await At(OrderReadDay, InNewYork(OrderReadNight, 20, 0), startSet: true)));
        Assert.All(SaidOn(await At(OrderReadDay, InNewYork(OrderReadDay, 9, 25), startSet: true)), Assert.Null);

        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);

        // A morning's answers are the line and the state of all 23, before the open and after it, and a morning before it says nothing.
        foreach (var now in new[] { InNewYork(OrderReadDay, 8, 50), InNewYork(OrderReadDay, 20, 0) })
        {
            Assert.Equal(
                MorningAnswers.Select(answer => answer.Ticker + " " + answer.State + ": " + WholeLine(answer.Ticker, answer.Line)).Order(StringComparer.Ordinal),
                SaidOn(await At(OrderReadDay, now)).Order(StringComparer.Ordinal));
        }

        Assert.All(SaidOn(await At(OrderReadNight, InNewYork(OrderReadDay, 20, 0))), Assert.Null);

        // The 6th before its read, whether a start is set or not, and once it is past with no answer stored: a strategy's order did not
        // buy, and the picker's did.
        Assert.Equal(Each("to-come: News to be read at 8:30 am on 6 Jan"), SaidOn(await At(OrderSecondDay, InNewYork(OrderReadDay, 20, 0))));
        Assert.Equal(
            EveryNewsOrder.Select(order => order.Ticker + (order.Family.Length > 0 ? " held: News not read, so not bought" : " shown: News not read. It does not stop the AI stock picker")),
            SaidOn(await At(OrderSecondDay, InNewYork(OrderSecondDay, 9, 25))));

        // A read by hand is no morning's answer.
        using var byHand = await OrderNewsStore();

        await NewsReader(byHand, clock, new StockNews(NewsStories(), clock), new RulingModel()).ReadAsync(OrderReadDay, OrderNewsReader.Hand, null, TextWriter.Null);
        Assert.Equal(["hand|23"], Query(byHand, "SELECT slot, COUNT(*) FROM order_news GROUP BY slot;"));
        Assert.All(SaidOn(await new PaperReads(byHand.DatabaseFile).OrderNewsOnAsync(OrderReadDay, InNewYork(OrderReadDay, 20, 0), startSet: false)), Assert.Null);
    }

    // What a check of the day finds beside its morning's answer, with when each story came out. A day's low does not say when it was
    // reached, so a story out before the check that first saw the price names that check too.
    [Fact]
    public void AStoryACheckFindsStandsBesideTheMorningsAnswerWithWhenItCameOut()
    {
        var from = OnDay("7 Dec 2026");
        var results = new NextResults(OnDay("10 Feb 2027"));
        var morning = new OrderMorning(OrderReadDay, OrderPickNight, from, InNewYork(OrderReadDay, 8, 30), true) { Results = results, ResultsIn = 25 };
        var later = morning with { At = InNewYork(OrderReadDay, 15, 1) };
        var seen = new PriceSeen(new TimeOnly(10, 0), InNewYork(OrderReadDay, 10, 0));

        StoryRead Out(int hour, int minute, string id = "s1", string state = StoryRead.Bad) => Found(state, "2027-01-05T15:00:00Z", id) with { At = InNewYork(OrderReadDay, hour, minute) };

        static string Said(OrderDayNews news) => OrderNewsWords.Text(OrderNewsWords.Line(news, "AAA"));

        const string Cut = "News read from 7 Dec. Bad company news: \"Company cuts its full-year forecast\", finance.yahoo.com, 5 Jan";
        const string Held = "News read from 7 Dec. Held back by the news until 21 Jan. \"Company cuts its full-year forecast\", finance.yahoo.com, 5 Jan";

        Assert.Equal("News read from 7 Dec. Nothing bad found, read at 3:01 pm", Said(new(morning, later, seen)));
        Assert.Equal(Cut + ", came out at 1:12 pm, after the buy. It stops buys to 20 Jan", Said(new(morning, later with { Bad = [Out(13, 12)] }, seen)));
        Assert.Equal(Cut + ", came out at 9:12 am; the 10 am check first saw the price. It stops buys to 20 Jan", Said(new(morning, later with { Bad = [Out(9, 12)] }, seen)));
        Assert.Equal(Cut + ", which the read at 8:30 am did not find. It stops buys to 20 Jan", Said(new(morning, later with { Bad = [Out(8, 5)] }, seen)));

        // A story that waits says the same, and one the morning already held says neither.
        var waits = Out(13, 12, state: StoryRead.Waits) with { Why = OrderStoryRule.ItsClose, Settled = OrderReadDay };

        Assert.Equal(
            "News read from 7 Dec. News not settled yet: \"Company cuts its full-year forecast\", finance.yahoo.com, 5 Jan, came out at 1:12 pm, after the buy. It stops buys until its shares have closed on 5 Jan",
            Said(new(morning, later with { Waiting = [waits] }, seen)));
        Assert.Equal(Held, Said(new(morning with { Waiting = [Out(8, 5, state: StoryRead.Waits) with { Settled = OrderReadDay }] }, later with { Bad = [Out(8, 5)] }, seen)));

        // What stopped the buy that morning stands to the day's end, whatever a check finds; a check that could not be read adds what
        // it did find and nothing else.
        var due = morning with { Results = new NextResults(OnDay("7 Jan 2027")), ResultsIn = 2 };

        Assert.Equal(
            Cut + ", came out at 9:12 am. It stops buys to 20 Jan. Results due on 7 Jan, in 2 trading days",
            Said(new(due, later with { Bad = [Out(9, 12)] }, seen)));
        Assert.Equal(Held, Said(new(morning with { Bad = [Out(8, 5)] }, later, seen)));
        Assert.Equal("News not read, so not bought", Said(new(morning with { NotRead = ["the news gave no answer"] }, later, seen)));
        Assert.Equal("News read from 7 Dec. Nothing bad found, read at 8:30 am", Said(new(morning, later with { NotRead = ["the news gave no answer"] }, seen)));
        Assert.Equal(
            Cut + ", came out at 1:12 pm, after the buy. It stops buys to 20 Jan",
            Said(new(morning, later with { NotRead = ["the news gave no answer"], Bad = [Out(13, 12)] }, seen)));

        // Of two bad ones the one that stops a buy longest is named, whichever read found it, and one the morning held had no buy.
        Assert.Equal(
            Cut + ", came out at 1:12 pm. It stops buys to 20 Jan. 1 more bad story",
            Said(new(morning with { Bad = [Out(8, 5, "s2") with { At = InUtc("2026-12-22T15:00:00Z") }] }, later with { Bad = [Out(13, 12)] }, seen)));
    }

    // A check's read of the day beside its morning's, over the store: a strategy's order stands as its morning answered, clear or
    // held, and the picker's as the newest read found it. The price was first read as reached by the 10 am check, at 10:00:20.
    [Fact]
    public async Task ACheckOfTheDayAddsToAnOrdersLineAndNeverMovesWhatItsMorningAnswered()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);

        var story = Found(StoryRead.Bad, "2027-01-05T18:12:00Z");

        void Read(NewsOrder order, string slot)
        {
            var listed = order.Monthly || order.Family.Length == 0 ? OrderReadNight : OrderPickNight;
            var answer = new OrderMorning(OrderReadDay, listed, OrderNewsDays.From(listed), InNewYork(OrderReadDay, 15, 1), order.Family.Length > 0) { Results = new NextResults(OnDay("10 Feb 2027")), ResultsIn = 25, Bad = [story] };

            store.Execute(RowOf(
                "order_news",
                ("session_date", Day(OrderReadDay)), ("slot", slot), ("index_code", order.Index), ("who", PlacedBy(order)), ("ticker", order.Ticker), ("listed", Day(listed)), ("run_id", "check-" + slot),
                ("last_day", Day(OrderSecondDay)), ("stops", answer.Stops ? 1 : 0), ("binds", 0), ("state", answer.State), ("reasons", string.Join(",", answer.Reasons)), ("detail", answer.ToJson()), ("pin", 1), ("read_at", "2027-01-05T20:01:00Z")));

            foreach (var (at, quoted) in new[] { ("10:00", "2027-01-05T15:00:20Z"), ("15:00", "2027-01-05T20:00:20Z") })
            {
                store.Execute(RowOf(
                    "reach_check",
                    ("run_id", "check-" + at), ("session_date", Day(OrderReadDay)), ("slot", at), ("index_code", order.Index), ("kind", "buy"), ("who", PlacedBy(order)), ("ticker", order.Ticker), ("listed", Day(listed)),
                    ("price", "50.00"), ("low", "49.00"), ("quoted_at", quoted), ("state", "reached"), ("asked", 1), ("checked_at", quoted)));
            }
        }

        NewsOrder One(string ticker) => EveryNewsOrder.Single(order => order.Ticker == ticker);

        foreach (var ticker in new[] { "DIPA", "QUAA", "PARA" })
        {
            Read(One(ticker), "15:00");
        }

        // The trial's own row for the same order and day is no read of it.
        Read(One("DIPC"), "trade");

        var news = await new PaperReads(store.DatabaseFile).OrderNewsOnAsync(OrderReadDay, InNewYork(OrderReadDay, 16, 40), startSet: true);
        var said = SaidOn(news).OfType<string>().ToDictionary(line => line[..4], line => line[5..], StringComparer.Ordinal);

        const string Later = "\"Company cuts its full-year forecast\", finance.yahoo.com, 5 Jan, came out at 1:12 pm";

        // The check's own read holds nothing of the market, so each line keeps what the morning told of it.
        Assert.Equal("clear: " + WholeLine("DIPA", "News read from 7 Dec. Bad company news: " + Later + ", after the buy. It stops buys to 20 Jan"), said["DIPA"]);
        Assert.Equal("held: " + WholeLine("QUAA", "News read from 17 Dec. Bad company news: " + Later + ". It stops buys to 20 Jan. Results due today, 5 Jan"), said["QUAA"]);
        Assert.Equal("shown: " + WholeLine("PARA", "News read from 17 Dec. Bad company news: " + Later + ", after the buy. It stops buys to 20 Jan. It does not stop the AI stock picker"), said["PARA"]);
        Assert.All(MorningAnswers.Where(answer => answer.Ticker is not ("DIPA" or "QUAA" or "PARA")), answer => Assert.Equal(answer.State + ": " + WholeLine(answer.Ticker, answer.Line), said[answer.Ticker]));
    }
}
