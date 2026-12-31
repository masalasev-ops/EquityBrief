using System.Globalization;
using System.Text.Json;

using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.OrderNews;
using EquityBrief.Worker.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// A trading day's news as the runs of the price checks' task say it: the start before the open with the one message it sends, the
// news read again at each check before its rows and its messages go out, and a held order at the day's end.
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
// see: A phone message may carry an order's news line with its story's title and source, and still no share count or sum of money
public partial class FixtureExpectations
{
    // A phone that keeps each message it is handed.
    sealed class KeptPhone : IPhoneMessageFeed
    {
        public List<(string Title, string Text)> Sent { get; } = [];

        public bool CanSend => true;

        public Task<bool> SendAsync(string title, string text, CancellationToken cancellation = default)
        {
            Sent.Add((title, text));

            return Task.FromResult(true);
        }
    }

    // ---- the start before the open --------------------------------------------------

    // The one task started before the day's first check is its morning's read and from it on a check, minute by minute through a day
    // on either side of the clocks' change, a scheduler starting a few minutes early allowed for each; and a day the exchange is
    // closed holds neither.
    [Fact]
    public void AStartBeforeTheDaysFirstCheckIsItsMorningsReadAndEveryLaterOneACheck()
    {
        foreach (var day in new[] { new DateOnly(2026, 12, 28), OrderReadDay, new DateOnly(2027, 3, 15), new DateOnly(2027, 11, 8) })
        {
            DateTimeOffset[] minutes = [.. Enumerable.Range(0, 24 * 60).Select(minute => InNewYork(day, minute / 60, minute % 60))];

            Assert.Equal(minutes[..((9 * 60) + 55)], minutes.Where(at => OrderNewsDays.BeforeTheChecks(at, NewYork)));
            Assert.Equal(minutes[((8 * 60) + 25)..], minutes.Where(at => OrderNewsDays.MayBegin(day, at, NewYork)));
            Assert.True(OrderNewsDays.BeforeTheChecks(InNewYork(day, 9, 54).AddSeconds(59), NewYork));
            Assert.False(OrderNewsDays.MayBegin(day, InNewYork(day, 8, 24).AddSeconds(59), NewYork));
        }

        foreach (var closed in new[] { new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 2), new DateOnly(2027, 1, 18) })
        {
            Assert.DoesNotContain(Enumerable.Range(0, 24), hour => OrderNewsDays.BeforeTheChecks(InNewYork(closed, hour, 30), NewYork));
        }
    }

    // How a start before the first check ended, what it printed and refused, how much it asked, and what it sent to the phone.
    sealed record MorningStarted(int Code, string Said, string Refused, int Asked, IReadOnlyList<(string Title, string Text)> Phone);

    static async Task<MorningStarted> StartedAt(TemporaryStore store, DateTimeOffset at, bool word = true, StockNews? news = null, IReleaseArchiveFeed? archive = null)
    {
        var clock = new CallClock(at);
        var (feed, model, phone, output, error) = (news ?? new StockNews(NewsStories(), clock), new RulingModel(), new KeptPhone(), new StringWriter(), new StringWriter());
        var code = await OrderNewsVerb.BeforeTheChecksAsync(NewsReader(store, clock, feed, model, archive, phone: phone), clock, word, output, error);

        return new(code, output.ToString().ReplaceLineEndings("\n"), error.ToString().ReplaceLineEndings("\n"), feed.Requests + model.Requests, phone.Sent);
    }

    // The words a read's own row says of it, off the run log.
    static string RowSaidOf(TemporaryStore store, DateTimeOffset at) =>
        MarkRenderer.PlainDetail(Assert.Single(Query(store, $"SELECT detail FROM run_log WHERE run_id = '{OrderNewsReader.RunIdFor(at)}' AND stage = '{OrderNewsReader.Stage}';")));

    // What a morning's read changes at a broker, said once to the phone and once on its own row: on the 5th the 11 orders held back,
    // the one held only because it was not read named apart, and on the 6th the six still held with the two held since, and the three
    // clear again. Each names what Orders draws in its two lists, and the picker's two are in neither and in no count.
    [Fact]
    public async Task TheMorningsMessageNamesEachOrderHeldBackAndEachClearAgainAndCountsThoseNotRead()
    {
        using var store = await OrderNewsStore();
        var first = await StartedAt(store, InNewYork(OrderReadDay, 8, 30));

        Assert.Equal((0, string.Empty), (first.Code, first.Refused));

        var (title, text) = Assert.Single(first.Phone);

        Assert.Equal("News before the open", title);
        Assert.Equal(
            string.Join('\n',
            [
                "News before the open, Tue 5 Jan",
                "Held back by the news (11), so cancel any of these you have placed:",
                "- IMPA, Fundamentals on the S&P 500: bad company news, which stops buys to 5 Jan",
                "- PULA, Bounce in an uptrend on the S&P 500: bad company news, which stops buys to 7 Jan",
                "- QUAA, Quality at a fair price on the S&P 500: results due today",
                "- BROB, Breakout on the S&P 400: bad company news, which stops buys to 13 Jan",
                "- DIPB, Short-term dip on the S&P 400: results due on 12 Jan",
                "- PULB, Bounce in an uptrend on the S&P 400: bad company news, which stops buys to 5 Jan",
                "- QUAB, Quality at a fair price on the S&P 400: results expected about 8 Jan",
                "- HEVC, Sector heavyweights on the S&P 600: bad company news, which stops buys to 15 Jan",
                "- IMPC, Fundamentals on the S&P 600: bad company news, which stops buys to 20 Jan",
                "- QUAC, Quality at a fair price on the S&P 600: bad company news, which stops buys to 14 Jan",
                "- News not read: DRIC",
                "Clear again: none",
                "The news of 1 of 21 orders could not be read",
                string.Empty,
            ]),
            text);
        Assert.Contains(text, first.Said, StringComparison.Ordinal);
        Assert.Equal(
            "Held back by the news: IMPA, PULA, QUAA, BROB, DIPB, PULB, QUAB, DRIC, HEVC, IMPC, QUAC. Clear again: none. The news of 1 of 21 orders could not be read; the message sent",
            RowSaidOf(store, InNewYork(OrderReadDay, 8, 30)));

        await TheMessageNamesWhatOrdersDraws(store, OrderReadDay, text);

        // The next morning, with a story against Dipford that came out after the first one's read.
        NextNight(store);

        var stories = NewsStories();

        stories["DIPA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "DIPA"), OrderReadDay, "Dipford cuts its forecast", CutsItsForecast, hour: 20));

        var second = await StartedAt(store, InNewYork(OrderSecondDay, 8, 30), news: new StockNews(stories, new CallClock(InNewYork(OrderSecondDay, 8, 30))));
        var (_, next) = Assert.Single(second.Phone);

        Assert.Equal(0, second.Code);
        Assert.Equal(
            string.Join('\n',
            [
                "News before the open, Wed 6 Jan",
                "Held back by the news (10), so cancel any of these you have placed:",
                "- DIPA, Short-term dip on the S&P 500: bad company news, which stops buys to 20 Jan",
                "- PULA, Bounce in an uptrend on the S&P 500: bad company news, which stops buys to 7 Jan",
                "- BROB, Breakout on the S&P 400: bad company news, which stops buys to 13 Jan",
                "- DIPB, Short-term dip on the S&P 400: results due on 12 Jan",
                "- QUAB, Quality at a fair price on the S&P 400: results expected about 8 Jan",
                "- DIPC, Short-term dip on the S&P 600: results due on 13 Jan",
                "- HEVC, Sector heavyweights on the S&P 600: bad company news, which stops buys to 15 Jan",
                "- IMPC, Fundamentals on the S&P 600: bad company news, which stops buys to 20 Jan",
                "- QUAC, Quality at a fair price on the S&P 600: bad company news, which stops buys to 14 Jan",
                "- News not read: DRIC",
                "Clear again (3), so place these again:",
                "- IMPA, Fundamentals on the S&P 500",
                "- QUAA, Quality at a fair price on the S&P 500",
                "- PULB, Bounce in an uptrend on the S&P 400",
                "The news of 1 of 20 orders could not be read",
                string.Empty,
            ]),
            next);
        Assert.EndsWith(". Clear again: IMPA, QUAA, PULB. The news of 1 of 20 orders could not be read; the message sent", RowSaidOf(store, InNewYork(OrderSecondDay, 8, 30)), StringComparison.Ordinal);

        // Neither message states a share count or a sum of money.
        Assert.All(new[] { text, next }, said => Assert.DoesNotContain('$', said));
        Assert.All(new[] { text, next }, said => Assert.DoesNotContain("share", said, StringComparison.OrdinalIgnoreCase));
    }

    // Every stock the message names under each of its two headings, held to the two lists Orders draws on the three indexes that morning.
    static async Task TheMessageNamesWhatOrdersDraws(TemporaryStore store, DateOnly day, string text)
    {
        await ChangesOf(store, OrderNewsDays.Step(day, -1));

        var pages = await PagesAt(store, "paper/orders", InNewYork(day, 8, 55));
        var lines = text.Split('\n');
        var again = Array.FindIndex(lines, line => line.StartsWith("Clear again", StringComparison.Ordinal));

        static string[] Named(IEnumerable<string> said) =>
            [.. said.Where(line => line.StartsWith("- ", StringComparison.Ordinal)).SelectMany(line => line.StartsWith("- News not read: ", StringComparison.Ordinal) ? line["- News not read: ".Length..].Split(", ") : [line[2..line.IndexOf(',', StringComparison.Ordinal)]]).Order(StringComparer.Ordinal)];

        string[] Drawn(string list) => [.. pages.Values.SelectMany(page => new[] { "rules", "picker", "partner" }.SelectMany(tab => OrdersIn(TabOf(page, tab), list))).Select(row => row.Ticker).Order(StringComparer.Ordinal)];

        Assert.Equal(Drawn(SinglePageApp.HeldList), Named(lines[..again]));
        Assert.Equal(Drawn(SinglePageApp.AgainList), Named(lines[again..]));
    }

    // Past 20 lines a list names the rest by their stocks alone, and a morning nothing is held or could buy says so.
    [Fact]
    public void AMorningsLongListNamesItsFirstTwentyAndTheRestByTheirStocks()
    {
        var held = Enumerable.Range(1, 23).Select(at => OfOneMorning(FormattableString.Invariant($"S{at:00}"), bad: true)).ToArray();
        var message = MorningWords.Message(new MorningOrders(OrderNewsBook.None(OrderReadDay), held, []) { Orders = 30 });

        Assert.Equal(20, message.Split('\n').Count(line => line.EndsWith(", Breakout on the S&P 500: bad company news, which stops buys to 7 Jan", StringComparison.Ordinal)));
        Assert.Contains("- S20, Breakout on the S&P 500: bad company news, which stops buys to 7 Jan\n- and 3 more: S21, S22, S23\nClear again: none\nAll 30 orders' news was read\n", message, StringComparison.Ordinal);

        Assert.Equal(
            "News before the open, Tue 5 Jan\nHeld back by the news: none\nClear again: none\nAll 30 orders' news was read\n",
            MorningWords.Message(new MorningOrders(OrderNewsBook.None(OrderReadDay), [], []) { Orders = 30 }));
        Assert.Equal("Held back by the news: none. Clear again: none. No order could buy today", MorningWords.Row(new MorningOrders(OrderNewsBook.None(OrderReadDay), [], [])));
        Assert.Equal("Held back by the news: S01. Clear again: none. The one order's news could not be read", MorningWords.Row(new MorningOrders(OrderNewsBook.None(OrderReadDay), [OfOneMorning("S01", bad: false)], []) { Orders = 1 }));

        // One held for a reason of its own beside a part it could not read says both, and is no line of those not read alone.
        Assert.Contains(
            "- S01, Breakout on the S&P 500: news not read and bad company news, which stops buys to 7 Jan\n",
            MorningWords.Message(new MorningOrders(OrderNewsBook.None(OrderReadDay), [OfOneMorning("S01", bad: true, unread: true)], []) { Orders = 1 }),
            StringComparison.Ordinal);
    }

    // One Breakout order held on the 5th by a story of 22 December, by nothing read, or by both.
    static MorningOrder OfOneMorning(string ticker, bool bad, bool unread = false)
    {
        var morning = new OrderMorning(OrderReadDay, OrderPickNight, new DateOnly(2026, 12, 7), InNewYork(OrderReadDay, 8, 30), true)
        {
            Bad = bad ? [Found(StoryRead.Bad, "2026-12-22T15:00:00Z", "s1")] : [],
            NotRead = bad && !unread ? [] : ["the provider gave no answer"],
        };
        var order = new OrderStatus("GSPC", "Breakout on the S&P 500", ticker, OrderPickNight, OrderStatus.Waiting);

        return new(order, new OrderNewsSaid(OrderReadDay, morning.State, OrderNewsWords.Line(new OrderDayNews(morning), ticker)) { Morning = morning }, new OrderRow());
    }

    // A start before the first check with no word lists the orders and asks nothing, one well before 8:30 am is refused, one a few
    // minutes early reads, and one past 9:25 am asks nothing and holds every order, saying so to the phone.
    [Fact]
    public async Task AStartBeforeTheFirstCheckListsRefusesReadsOrHoldsEveryOrderByItsHour()
    {
        using var store = await OrderNewsStore();
        var listed = await StartedAt(store, InNewYork(OrderReadDay, 8, 30), word: false);
        var early = await StartedAt(store, InNewYork(OrderReadDay, 8, 24));

        Assert.Equal((2, 0, 0), (listed.Code, listed.Asked, listed.Phone.Count));
        Assert.Contains("order-news: 23 order(s) of 23 stock(s) could buy on 2027-01-05", listed.Said, StringComparison.Ordinal);
        Assert.Equal((1, 0, 0), (early.Code, early.Asked, early.Phone.Count));
        Assert.Equal("order-news: the morning's read begins at 8:30 am in New York and the day's first price check at 10 am, so nothing is asked before them\n", early.Refused);
        Assert.Empty(Query(store, "SELECT * FROM order_news;"));

        var reads = await StartedAt(store, InNewYork(OrderReadDay, 8, 26));

        Assert.Equal((0, 1), (reads.Code, reads.Phone.Count));
        Assert.Equal(["2027-01-05|08:30|1|23"], Query(store, "SELECT session_date, slot, MAX(binds), COUNT(*) FROM order_news GROUP BY session_date, slot;"));

        using var missed = await OrderNewsStore();
        var late = await StartedAt(missed, InNewYork(OrderReadDay, 9, 40));
        var (_, told) = Assert.Single(late.Phone);

        Assert.Equal((1, 0), (late.Code, late.Asked));
        Assert.Equal(["held|21", "shown|2"], Query(missed, "SELECT state, COUNT(*) FROM order_news GROUP BY state ORDER BY state;"));
        Assert.StartsWith("News before the open, Tue 5 Jan\nHeld back by the news (21), so cancel any of these you have placed:\n- News not read: ", told, StringComparison.Ordinal);
        Assert.EndsWith("Clear again: none\nThe news of 21 of 21 orders could not be read\n", told, StringComparison.Ordinal);
        Assert.All(NewsOrders, order => Assert.Contains(order.Ticker, told, StringComparison.Ordinal));
    }

    // A read that breaks off before it has answered says so on the phone with no cause, which its own log holds, and ends at 1.
    [Fact]
    public async Task AReadThatBreaksOffSaysSoOnThePhoneAndKeepsWhyInItsLog()
    {
        using var store = await OrderNewsStore();

        store.Execute("ALTER TABLE order_news RENAME TO order_news_away;");

        var broke = await StartedAt(store, InNewYork(OrderReadDay, 8, 30));

        Assert.Equal(1, broke.Code);
        Assert.Equal(
            ("News before the open", "News before the open, Tue 5 Jan\nThe read broke off before it finished, and its log on the machine says why. Orders says which orders are held.\n"),
            Assert.Single(broke.Phone));
        Assert.StartsWith("order-news: the morning's read broke off: ", broke.Refused, StringComparison.Ordinal);
        Assert.Contains("order_news", broke.Refused, StringComparison.Ordinal);
        Assert.EndsWith("order-news: broken off; the message sent\n", broke.Said, StringComparison.Ordinal);
    }

    // One stock whose read breaks in a way no step reads as a refusal leaves its own order alone not read, with why, and every other
    // order as its news has it.
    [Fact]
    public async Task OneStocksBrokenReadLeavesItsOwnOrdersNotReadAndEveryOtherRead()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock) { Fails = ticker => ticker == "HEVA" ? new InvalidOperationException("a constructed fault") : null }, new RulingModel()), OrderReadDay);

        Assert.Null(run.Stop);
        Assert.Equal(["its read broke: a constructed fault"], Of(run, "HEVA").Morning.NotRead);
        Assert.Equal((OrderMorning.HeldState, "News not read, so not bought"), (Of(run, "HEVA").Morning.State, SaidOf(Of(run, "HEVA"))));
        Assert.Equal(
            MorningAnswers.Where(answer => answer.Ticker != "HEVA").Select(answer => answer.Ticker + ": " + answer.Line).Order(StringComparer.Ordinal),
            run.Orders.Where(read => read.Order.Ticker != "HEVA").Select(read => read.Order.Ticker + ": " + SaidOf(read)).Order(StringComparer.Ordinal));
        Assert.Equal(23, run.Orders.Count);
    }

    // The morning read a second time: an order the first read whole stands as it did where the second could not read it, one the first
    // could not read takes the second's answer, and a reason the second finds holds an order though a part of it was not read.
    [Fact]
    public async Task ASecondReadOfAMorningUndoesNoAnswerAndAddsWhatItFinds()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        ProviderRefusal Down() => new("a constructed refusal", transient: true);

        // The first with the news down for one stock clear on its own news.
        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock) { Fails = ticker => ticker == "HEVA" ? Down() : null }, new RulingModel()), OrderReadDay);

        Assert.Equal(["HEVA|held", "HEVB|clear", "PULC|clear"], Query(store, "SELECT ticker, state FROM order_news WHERE ticker IN ('HEVA', 'HEVB', 'PULC') ORDER BY ticker;"));

        // The second with the news down for every stock but that one and Hevbury, and the SEC for each: a story against Hevbury since.
        var later = new CallClock(InNewYork(OrderReadDay, 8, 50));
        var stories = NewsStories();

        stories["HEVB"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "HEVB"), OrderReadNight, "Hevbury cuts its forecast", CutsItsForecast, hour: 22));

        var output = new StringWriter();
        var again = await ReadTheMorning(NewsReader(store, later, new StockNews(stories, later) { Fails = ticker => ticker is "HEVA" or "HEVB" ? null : Down() }, new RulingModel()), OrderReadDay, output);
        var wanted = MorningAnswers.ToDictionary(answer => answer.Ticker, answer => answer.State, StringComparer.Ordinal);

        wanted["HEVB"] = OrderMorning.HeldState;

        Assert.Equal(wanted.OrderBy(one => one.Key, StringComparer.Ordinal), again.Orders.ToDictionary(read => read.Order.Ticker, read => read.Morning.State, StringComparer.Ordinal).OrderBy(one => one.Key, StringComparer.Ordinal));
        Assert.Contains("As an earlier read of the day left it, which this one could not read whole", output.ToString(), StringComparison.Ordinal);

        // Each order the second could not read wrote no row over the first's, and every page reads the first's.
        Assert.Equal(["DRIC", "HEVA", "HEVB"], Query(store, $"SELECT ticker FROM order_news WHERE run_id = '{again.RunId}' ORDER BY ticker;"));

        var book = await new PaperReads(store.DatabaseFile).OrderNewsOnAsync(OrderReadDay, InNewYork(OrderReadDay, 9, 0), startSet: false);

        Assert.Equal(
            wanted.Select(one => one.Key + " " + one.Value).Order(StringComparer.Ordinal),
            EveryNewsOrder.Select(order => order.Ticker + " " + book.Of(order.Index, PlacedBy(order), order.Ticker, order.Monthly || order.Family.Length == 0 ? OrderReadNight : OrderPickNight)!.State).Order(StringComparer.Ordinal));
    }

    // ---- the checks of the day ------------------------------------------------------

    // A check of the 5th with a phone, its news read again by a reader of its own, and what the check printed and kept.
    static async Task<(IReadOnlyList<(string Title, string Text)> Sent, string Row)> CheckedWithAPhone(TemporaryStore store, TimeOnly slot, Func<DateOnly, TimeOnly, IReadOnlySet<string>, CancellationToken, Task<OrderNewsRun>>? newsAgain, DateOnly? on = null, Func<NewsOrder, (decimal Open, decimal Low, decimal Last)>? traded = null, Func<DateOnly, IReadOnlySet<(string Index, string Who, string Ticker, DateOnly Listed)>, CancellationToken, Task<string?>>? afterPresses = null)
    {
        var day = on ?? OrderReadDay;
        var at = InNewYork(day, slot.Hour, slot.Minute);
        var (clock, phone) = (new CallClock(at), new KeptPhone());
        var quotes = new RecordedLows([.. EveryNewsOrder.Select(order => (order.Ticker, Of: (traded ?? OnTheFifth)(order))).Select(one => new DayLow(one.Ticker, at.AddMinutes(-15), one.Of.Low) { Open = one.Of.Open, High = Math.Max(one.Of.Open, one.Of.Last), Last = one.Of.Last })]);

        Assert.Equal(0, await new FillCheck(clock, store.DatabaseFile, quotes, phone, newsAgain, afterPresses).RunAsync(day, slot, await FillCheck.WatchedAsync(clock, store.DatabaseFile, store.Root, day), true, TextWriter.Null));

        return (phone.Sent, Query(store, "SELECT detail FROM run_log WHERE stage = 'fill-check' ORDER BY rowid DESC LIMIT 1;").Single());
    }

    // The 10 am check once the morning has read: the news of each stock an order reached its buy price in is asked again before a row
    // or a message is written, and each message says what the page says of the order, one the news held back that it buys nothing.
    [Fact]
    public async Task ACheckReadsTheNewsAgainOfEachStockThatReachedItsPriceBeforeItsRowsAndItsMessagesGoOut()
    {
        using var store = await OrderNewsStore();
        var morning = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, morning, new StockNews(NewsStories(), morning), new RulingModel()), OrderReadDay);

        // A story against Brodale came out at 9:41 am, after the open its order could have bought at.
        var stories = NewsStories();

        stories["BROA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "BROA"), OrderReadDay, "Brodale warns on its year", CutsItsForecast) with { Published = InNewYork(OrderReadDay, 9, 41).ToUniversalTime() });

        var clock = new CallClock(InNewYork(OrderReadDay, 10, 0));
        var (news, asked) = (new StockNews(stories, clock), new List<string>());
        var (sent, row) = await CheckedWithAPhone(store, new TimeOnly(10, 0), async (day, slot, stocks, stop) =>
        {
            asked.AddRange(stocks);
            Assert.Equal((OrderReadDay, new TimeOnly(10, 0)), (day, slot));
            Assert.Empty(Query(store, "SELECT * FROM reach_check;"));

            return await NewsReader(store, clock, news, new RulingModel()).ReadAsync(day, ReachChecks.Key(slot), clock.UtcNow + FillCheck.NewsWithin, TextWriter.Null, stop, stocks);
        });

        // Every stock whose low came to its order's price: all but the two that did not come down and the two that opened under the
        // price their books' orders buy down to.
        string[] reached = [.. EveryNewsOrder.Select(order => order.Ticker).Except(["PULB", "PULC", "IMPB", "HEVC"]).Order(StringComparer.Ordinal)];

        Assert.Equal(reached, asked.Order(StringComparer.Ordinal));
        Assert.Equal(reached, news.Asked.Select(one => one.Ticker).Order(StringComparer.Ordinal));
        Assert.Equal(reached, sent.Select(message => TickerOf(message.Text)).Order(StringComparer.Ordinal));
        Assert.All(sent, message => Assert.Equal(FillCheck.ReachedTitle, message.Title));

        string Sent(string ticker) => Assert.Single(sent, message => TickerOf(message.Text) == ticker).Text;

        Assert.Equal(
            "Reached its price, held back by the news: PULA (Bounce in an uptrend on the S&P 500, S&P 500, picked 21 Dec), seen by the 10 am check. It buys nothing today; price at the check $49.80. Delayed quote. "
                + "News read from 7 Dec. Held back by the news until 8 Jan. \"Pulmont cuts its forecast\", example.invalid, 22 Dec. " + NoCloseBefore + ". " + MarketSaid("GSPC", OrderReadDay) + ".",
            Sent("PULA"));
        Assert.Equal(
            "Reached its buy price: HEVA (Sector heavyweights on the S&P 500, S&P 500, picked 4 Jan), seen by the 10 am check. Order filled at $100.50; price at the check $99.90. Delayed quote; confirmed by tonight's run. "
                + "News read from 17 Dec. Nothing bad found, read at 10 am. " + MarketSaid("GSPC", OrderReadDay) + ".",
            Sent("HEVA"));
        Assert.StartsWith("Reached its price, held back by the news: DRIC (Strong earnings on the S&P 600, S&P 600, picked 21 Dec), seen by the 10 am check. It buys nothing today; ", Sent("DRIC"), StringComparison.Ordinal);
        Assert.Contains(" News not read, so not bought", Sent("DRIC"), StringComparison.Ordinal);
        Assert.StartsWith("Reached its buy price: PICA (", Sent("PICA"), StringComparison.Ordinal);
        Assert.EndsWith("It stops buys to 7 Jan. " + NoCloseBefore + ". It does not stop the AI stock picker. " + MarketSaid("GSPC", OrderReadDay) + ".", Sent("PICA"), StringComparison.Ordinal);

        // The story of 9:41 am stands beside the morning's answer with its time, and the order it came too late for reads as bought.
        Assert.StartsWith("Reached its buy price: BROA (New high on the S&P 500, S&P 500, picked 21 Dec), seen by the 10 am check. Order filled at $50.00; ", Sent("BROA"), StringComparison.Ordinal);
        Assert.Contains("Bad company news: \"Brodale warns on its year\", example.invalid, 5 Jan", Sent("BROA"), StringComparison.Ordinal);
        Assert.Contains("came out at 9:41 am", Sent("BROA"), StringComparison.Ordinal);

        // What each message says is the page's own line, and which it says are held are those the page draws so.
        var pages = await ReachedPages(store, InNewYork(OrderReadDay, 10, 5));
        var drawn = pages.Values.SelectMany(page => LinesIn(page, "buy").Concat(LinesIn(page, "held-back"))).Where(line => !line.StartsWith("HEVC", StringComparison.Ordinal)).ToDictionary(line => line[..4], line => line[6..], StringComparer.Ordinal);

        Assert.All(reached, ticker => Assert.EndsWith(" " + drawn[ticker] + ".", Sent(ticker), StringComparison.Ordinal));
        Assert.Equal(
            pages.Values.SelectMany(page => LinesIn(page, "held-back")).Select(line => line[..4]).Except(["HEVC"]).Order(StringComparer.Ordinal),
            sent.Where(message => message.Text.StartsWith("Reached its price, held back by the news", StringComparison.Ordinal)).Select(message => TickerOf(message.Text)).Order(StringComparer.Ordinal));
        Assert.Contains("19 reaching their buy price, 9 of them held back by the news", row, StringComparison.Ordinal);
        Assert.Contains("the news of 19 stock(s) read again", row, StringComparison.Ordinal);
    }

    // One stock two orders wait on, the first held back by the news and the second the picker's, which it never is: the check's one
    // message of the stock is of the order that may buy, and names the other after it.
    [Fact]
    public async Task ACheckTellsOfTheOrderThatMayBuyAStockAndNamesTheOneTheNewsHoldsBackAfterIt()
    {
        using var store = await OrderNewsStore();
        var morning = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, morning, new StockNews(NewsStories(), morning), new RulingModel()), OrderReadDay);

        // The picker's order of Picton, with its morning's answer, stands on Pulmont too, at $51.50 beside the $50.00 of Bounce in an
        // uptrend's.
        store.Execute("""
            CREATE TEMP TABLE of_pulmont AS SELECT * FROM order_news WHERE ticker = 'PICA';
            UPDATE of_pulmont SET ticker = 'PULA';
            INSERT INTO order_news SELECT * FROM of_pulmont;
            """);

        var at = InNewYork(OrderReadDay, 10, 0);
        var (clock, phone) = (new CallClock(at), new KeptPhone());
        var watched = await FillCheck.WatchedAsync(clock, store.DatabaseFile, store.Root, OrderReadDay);
        Watched[] ofPulmont = [watched.Single(one => one.Ticker == "PULA"), watched.Single(one => one.Ticker == "PICA") with { Ticker = "PULA", Price = 51.50m, Floor = null }];
        var quotes = new RecordedLows([new DayLow("PULA", at.AddMinutes(-15), 49.50m) { Open = 51.00m, High = 51.00m, Last = 49.80m }]);

        Assert.Equal(0, await new FillCheck(clock, store.DatabaseFile, quotes, phone).RunAsync(OrderReadDay, new TimeOnly(10, 0), ofPulmont, true, TextWriter.Null));

        Assert.Equal(
            (FillCheck.ReachedTitle,
                "Reached its buy price: PULA (the AI stock picker on the S&P 500, S&P 500, picked 4 Jan), seen by the 10 am check. Order filled at $51.00; price at the check $49.80. Delayed quote; confirmed by tonight's run. "
                    + "News read from 17 Dec. Bad company news: \"Picton cuts its forecast\", example.invalid, 22 Dec, before it was picked. It stops buys to 7 Jan. " + NoCloseBefore + ". It does not stop the AI stock picker. "
                    + MarketSaid("GSPC", OrderReadDay) + ". Also held back by the news, so not bought: Bounce in an uptrend on the S&P 500."),
            Assert.Single(phone.Sent));
    }

    // The stock a check's message is about, the first name after its state.
    static string TickerOf(string message) => message[(message.IndexOf(": ", StringComparison.Ordinal) + 2)..message.IndexOf(" (", StringComparison.Ordinal)];

    // A news read that fails or runs out of its time holds back neither a row nor a message, which go out with what the morning read;
    // and before the first morning whose news stops a buy no check reads any.
    [Fact]
    public async Task ACheckWhoseNewsReadFailsStillWritesItsRowsAndSendsItsMessages()
    {
        using var store = await OrderNewsStore();
        var (before, first) = await CheckedWithAPhone(store, new TimeOnly(10, 0), (_, _, _, _) => throw new InvalidOperationException("asked before any morning stopped a buy"));

        Assert.All(before, message => Assert.DoesNotContain("ews", message.Text[(message.Text.IndexOf(')', StringComparison.Ordinal) + 1)..], StringComparison.Ordinal));
        Assert.DoesNotContain("news", first, StringComparison.Ordinal);

        using var read = await OrderNewsStore();
        var morning = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(read, morning, new StockNews(NewsStories(), morning), new RulingModel()), OrderReadDay);

        var (sent, row) = await CheckedWithAPhone(read, new TimeOnly(10, 0), (_, _, _, _) => throw new InvalidOperationException("a constructed fault"));

        Assert.Equal(before.Count, sent.Count);
        Assert.Contains("; the news of 19 stock(s) not read again, which its log says why", row, StringComparison.Ordinal);
        Assert.Contains("News read from 17 Dec. Nothing bad found, read at 8:30 am.", Assert.Single(sent, message => TickerOf(message.Text) == "HEVA").Text, StringComparison.Ordinal);
        Assert.Equal(Query(store, "SELECT kind, who, ticker, price, state FROM reach_check ORDER BY who, ticker;"), Query(read, "SELECT kind, who, ticker, price, state FROM reach_check ORDER BY who, ticker;"));

        // One cut short by its time keeps what it read and says which part it did not.
        using var slow = await OrderNewsStore();
        var early = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(slow, early, new StockNews(NewsStories(), early), new RulingModel()), OrderReadDay);

        var clock = new CallClock(InNewYork(OrderReadDay, 10, 0));
        var (_, cut) = await CheckedWithAPhone(slow, new TimeOnly(10, 0), (day, slot, stocks, stop) =>
            NewsReader(slow, clock, new StockNews(NewsStories(), clock), new RulingModel()).ReadAsync(day, ReachChecks.Key(slot), clock.UtcNow, TextWriter.Null, stop, stocks));

        Assert.Contains("; the news of 19 stock(s) read again in part: not reached in the time the check gives it", cut, StringComparison.Ordinal);
        Assert.Empty(Query(slow, "SELECT * FROM order_news WHERE slot = '10:00';"));
    }

    // The 4:30 pm check names apart the orders that reached their price and bought nothing, and the night's own list of what changed
    // names none of them as a price its bars did not act on, where it names each the news left alone.
    [Fact]
    public async Task TheLastChecksMessageNamesTheHeldOrdersApartAndTheNightCallsNoneOfThemADifference()
    {
        using var store = await TradedOrderStore();
        var morning = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ChangesOf(store, OrderReadNight);
        await ReadTheMorning(NewsReader(store, morning, new StockNews(NewsStories(), morning), new RulingModel()), OrderReadDay);

        var (sent, _) = await CheckedWithAPhone(store, ReachChecks.Confirmation, null);
        var last = sent[^1];

        Assert.Equal(FillCheck.Title, last.Title);

        var parts = last.Text.Split("Reached their price and bought nothing, held back by the news:\n");

        static string[] Lines(string part) => [.. part.Split('\n').Where(line => line.StartsWith("- ", StringComparison.Ordinal)).Select(line => line[2..line.IndexOf(',', StringComparison.Ordinal)]).Order(StringComparer.Ordinal)];

        Assert.Equal(["BROA", "BROC", "DIPA", "DIPC", "DRIA", "DRIB", "HEVA", "HEVB", "PARA", "PICA"], Lines(parts[0]));
        Assert.Equal(["BROB", "DIPB", "DRIC", "IMPA", "IMPC", "PULA", "QUAA", "QUAB", "QUAC"], Lines(parts[1]));
        Assert.Contains("- PULA, Bounce in an uptrend on the S&P 500: low $49.50, at or under its buy at $50.00\n", parts[1], StringComparison.Ordinal);

        // The day's own bars close every stock where it stood, so none of the orders the check read at its price was filled: the
        // night names each the news let buy, and none it held back.
        NextNight(store);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);
        await ChangesOf(store, OrderReadDay);

        Assert.Equal(
            ["BROA", "BROC", "DIPA", "DIPC", "DRIA", "DRIB"],
            Query(store, $"SELECT DISTINCT ticker FROM order_change WHERE session_date = '2027-01-05' AND list = '{OrderChanges.Differs}' ORDER BY ticker;"));
    }

    // A monthly or quarterly order's floor stands on the first morning its account could buy it on: its second where the news held it
    // back on its first, and no more on its second where nothing did.
    [Fact]
    public async Task ABooksOrderHeldBackOnItsFirstMorningIsWatchedWithItsFloorOnItsSecond()
    {
        using var store = await TradedOrderStore();
        var morning = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, morning, new StockNews(NewsStories(), morning), new RulingModel()), OrderReadDay);

        async Task<string[]> Watched(DateOnly day) =>
        [
            .. (await FillCheck.WatchedAsync(new CallClock(InNewYork(day, 10, 0)), store.DatabaseFile, store.Root, day))
                .Where(one => one.Kind == ReachChecks.Buy && NewsOrders.Any(order => order.Monthly && order.Ticker == one.Ticker))
                .Select(one => one.Ticker + " at " + AtTwo(one.Price) + (one.Floor is { } floor ? " down to " + AtTwo(floor) : string.Empty))
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(NewsOrders.Where(order => order.Monthly).Select(order => order.Ticker + " at 101.00 down to 96.00").Order(StringComparer.Ordinal), await Watched(OrderReadDay));

        // The night of the 5th, each book's stock at $103.00 all day, over what its order pays: none is bought, and all nine wait.
        NextNight(store, [.. NewsOrders.Where(order => order.Monthly).Select(order => (order.Ticker, 103m))]);
        store.Execute("UPDATE improving_trade SET bought_on = NULL, fill = NULL;\nUPDATE quality_holding SET bought_on = NULL, fill = NULL;");
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);

        Assert.Equal(
            ["HEVA at 101.00", "HEVB at 101.00", "HEVC at 101.00 down to 96.00"],
            (await Watched(OrderSecondDay)).Where(said => said.StartsWith("HEV", StringComparison.Ordinal)));
    }

    // ---- the run's own words --------------------------------------------------------

    // A run's row that holds its own words is drawn as them alone, and one that holds none as its fields.
    [Fact]
    public void ARowHoldingItsOwnWordsIsDrawnAsThemAndOneHoldingNoneAsItsFields()
    {
        Assert.Equal("Held back by the news: DEF. Clear again: none", MarkRenderer.PlainDetail("{\"said\":\"Held back by the news: DEF. Clear again: none\",\"day\":\"2027-01-05\",\"orders\":21}"));
        Assert.Equal("day: 2027-01-05; orders: 21", MarkRenderer.PlainDetail("{\"said\":\"\",\"day\":\"2027-01-05\",\"orders\":21}"));
        Assert.Equal("day: 2027-01-05; orders: 21", MarkRenderer.PlainDetail("{\"day\":\"2027-01-05\",\"orders\":21}"));
    }
}
