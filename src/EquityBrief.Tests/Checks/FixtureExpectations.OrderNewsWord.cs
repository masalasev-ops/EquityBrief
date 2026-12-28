using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Quotes;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// An order the operator holds for a day by their word, over the constructed store: Drift's order on the S&P 500 in DRIA, which its
// morning's read left free to buy.
// see: The operator's word holds a strategy's order from buying for one day, written beside the morning's answer and never over it
public partial class FixtureExpectations
{
    const string HeldFor = "US strikes on Cuba hit cruise lines";

    static string[] HoldOf(string ticker, string family, bool word = true, string index = "GSPC", string why = HeldFor + ".") =>
        [OrderNewsVerb.Hold, ticker, "--index", index, "--strategy", family, "--why", why, .. word ? ["--word"] : Array.Empty<string>()];

    static async Task<TemporaryStore> StoreReadInTheMorning()
    {
        var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);

        return store;
    }

    const string EveryAnswer = "SELECT rowid, session_date, slot, index_code, who, ticker, listed, run_id, family, last_day, price, stops, binds, state, reasons, detail, pin, read_at FROM order_news ORDER BY rowid;";

    [Fact]
    public async Task AnOrderHeldOnTheOperatorsWordBuysNothingThatDayAndNoStoredAnswerIsChanged()
    {
        using var store = await StoreReadInTheMorning();
        var reads = new PaperReads(store.DatabaseFile);
        var before = Query(store, EveryAnswer);
        var tables = Query(store, "SELECT 'plan_state', COUNT(*) FROM plan_state UNION ALL SELECT 'trade_fill', COUNT(*) FROM trade_fill UNION ALL SELECT 'bar', COUNT(*) FROM bar;");
        var dria = NewsOrders.Single(order => order.Ticker == "DRIA");

        async Task<OrderNewsSaid> Said(int hour) => (await reads.OrderNewsOnAsync(OrderReadDay, InNewYork(OrderReadDay, hour, 0), startSet: true)).Of(dria.Index, PlacedBy(dria), dria.Ticker, OrderPickNight)!;

        Assert.False((await Said(9)).Held);
        Assert.False((await reads.HeldMorningsAsync())!.Of(dria.Index, dria.Family, dria.Ticker).Holds(OrderReadDay));

        // Printed without the word and written with it: one row more, the answer that stood carried whole beside itself.
        var printed = await OrderNewsSays(store, InNewYork(OrderReadDay, 9, 40), HoldOf("DRIA", dria.Family, word: false));

        Assert.Equal((0, string.Empty, 0), (printed.Code, printed.Refused, printed.Asked));
        Assert.Contains("Held back today on your word: " + HeldFor + ".", printed.Said + ".", StringComparison.Ordinal);
        Assert.Contains("nothing is written without the word", printed.Said, StringComparison.Ordinal);
        Assert.Equal(before, Query(store, EveryAnswer));

        var held = await OrderNewsSays(store, InNewYork(OrderReadDay, 11, 0), HoldOf("DRIA", dria.Family));

        Assert.Equal((0, string.Empty, 0), (held.Code, held.Refused, held.Asked));
        Assert.Equal(before, Query(store, EveryAnswer).Take(before.Count));
        Assert.Equal(
            ["2027-01-05|08:30|GSPC|DRIA|order-news-20270105T160000Z|1|1|held|your-word|2027-01-05T16:00:00Z"],
            Query(store, $"SELECT session_date, slot, index_code, ticker, run_id, stops, binds, state, reasons, read_at FROM order_news WHERE rowid > {before.Count} ORDER BY rowid;"));
        Assert.Equal(
            ["1"],
            Query(store, "SELECT COUNT(*) FROM order_news one JOIN order_news two ON two.ticker = one.ticker AND two.rowid > one.rowid WHERE one.who = two.who AND one.listed = two.listed AND one.family = two.family AND one.last_day = two.last_day AND one.price = two.price AND one.pin = two.pin;"));
        Assert.Equal(tables, Query(store, "SELECT 'plan_state', COUNT(*) FROM plan_state UNION ALL SELECT 'trade_fill', COUNT(*) FROM trade_fill UNION ALL SELECT 'bar', COUNT(*) FROM bar;"));

        // Every page's line says so, the account may not buy that day and may the next clear one, and every other order is as it was.
        Assert.Equal((OrderMorning.HeldState, "News read from 7 Dec. Held back today on your word: " + HeldFor + ". 1 story unclear"), ((await Said(12)).State, (await Said(12)).Text.Split(". Market")[0]));
        Assert.Equal("held on your word: " + HeldFor, OrderNewsWords.Briefly((await Said(12)).Morning!));

        var days = (await reads.HeldMorningsAsync())!.Of(dria.Index, dria.Family, dria.Ticker);

        Assert.True(days.Holds(OrderReadDay));
        Assert.Equal(
            MorningAnswers.Select(answer => answer.Ticker + " " + (answer.Ticker == "DRIA" ? "held" : answer.State)).Order(StringComparer.Ordinal),
            SaidOn(await reads.OrderNewsOnAsync(OrderReadDay, InNewYork(OrderReadDay, 12, 0), startSet: true)).Select(said => said!.Split(':')[0]).Order(StringComparer.Ordinal));

        // Said again it writes nothing, and its run's own row says what was done.
        Assert.Contains("it is held so already, so nothing is written", (await OrderNewsSays(store, InNewYork(OrderReadDay, 11, 5), HoldOf("DRIA", dria.Family))).Said, StringComparison.Ordinal);
        Assert.Equal(before.Count + 1, Query(store, EveryAnswer).Count);
        Assert.Equal(
            ["order-news|ok|1|word|2027-01-05|DRIA, Strong earnings on the S&P 500: held for Tue 5 Jan on the operator's word: " + HeldFor],
            Query(store, "SELECT stage, outcome, rows_written, json_extract(detail, '$.kind'), json_extract(detail, '$.session'), json_extract(detail, '$.said') FROM run_log WHERE run_id = 'order-news-20270105T160000Z';"));
    }

    // What the operator held stays held through the day: a read of the same morning made again keeps their word, and a check that
    // reads the stock once its price is reached stands beside it.
    [Fact]
    public async Task AWordThatHoldsAnOrderIsKeptByEveryLaterReadOfTheDay()
    {
        using var store = await StoreReadInTheMorning();
        var dria = NewsOrders.Single(order => order.Ticker == "DRIA");

        Assert.Equal(0, (await OrderNewsSays(store, InNewYork(OrderReadDay, 9, 0), HoldOf("DRIA", dria.Family))).Code);

        async Task<string> Read(DateTimeOffset at, string slot, IReadOnlySet<string>? only = null)
        {
            var clock = new CallClock(at);

            await NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()).ReadAsync(OrderReadDay, slot, at + TimeSpan.FromMinutes(20), TextWriter.Null, only: only);

            var said = (await new PaperReads(store.DatabaseFile).OrderNewsOnAsync(OrderReadDay, at, startSet: true)).Of(dria.Index, PlacedBy(dria), dria.Ticker, OrderPickNight)!;

            return said.State + ": " + said.Text.Split(". Market")[0];
        }

        const string Held = "held: News read from 7 Dec. Held back today on your word: " + HeldFor + ". 1 story unclear";

        Assert.Equal(Held, await Read(InNewYork(OrderReadDay, 9, 5), OrderNewsReader.Morning));
        Assert.Equal(["3|2"], Query(store, "SELECT COUNT(*), SUM(state = 'held') FROM order_news WHERE ticker = 'DRIA' AND slot = '08:30';"));
        Assert.Equal(Held, await Read(InNewYork(OrderReadDay, 10, 0), ReachChecks.Key(new TimeOnly(10, 0)), new HashSet<string>(["DRIA"], StringComparer.Ordinal)));

        // One an earlier read held and this one cannot reach at all is held on both counts.
        Assert.Equal("held: News not read, so not bought. Held back today on your word: " + HeldFor, OrderMorning.HeldState + ": " + OrderNewsWords.Text(OrderNewsWords.Line(new OrderMorning(OrderReadDay, OrderPickNight, OnDay("7 Dec 2026"), default, true) { NotRead = [OrderNewsReader.TooLate], OnYourWord = HeldFor })));
    }

    [Fact]
    public async Task AWordHoldsNoOrderThatIsNotThereOrNotReadYetOrWhoseNightHasRun()
    {
        using var unread = await OrderNewsStore();
        var early = await OrderNewsSays(unread, InNewYork(OrderReadDay, 8, 0), HoldOf("DRIA", "drift"));

        Assert.Equal((1, "order-news: DRIA is not held: the morning's own read has not answered it yet"), (early.Code, early.Refused.TrimEnd()));

        using var store = await StoreReadInTheMorning();
        var before = Query(store, EveryAnswer);

        foreach (var (args, because) in new[]
        {
            (HoldOf("DRIA", "pullback"), "DRIA is not held: no order of that strategy's on GSPC could buy it on 2027-01-05"),
            (HoldOf("DRIA", "drift", index: "MID"), "DRIA is not held: no order of that strategy's on MID could buy it on 2027-01-05"),
            (HoldOf("ZZZZ", "drift"), "ZZZZ is not held: no order of that strategy's on GSPC could buy it on 2027-01-05"),
        })
        {
            var said = await OrderNewsSays(store, InNewYork(OrderReadDay, 9, 0), args);

            Assert.Equal((1, "order-news: " + because), (said.Code, said.Refused.TrimEnd()));
        }

        var weekend = await OrderNewsSays(store, InNewYork(new DateOnly(2027, 1, 9), 9, 0), HoldOf("DRIA", "drift"));

        Assert.Equal((1, "order-news: DRIA is not held: 2027-01-09 is no trading day"), (weekend.Code, weekend.Refused.TrimEnd()));

        // Once the night has stored the day's prices its orders are worked, and a word comes too late.
        NextNight(store);

        var late = await OrderNewsSays(store, InNewYork(OrderReadDay, 20, 0), HoldOf("DRIA", "drift"));

        Assert.Equal((1, "order-news: DRIA is not held: the night of 2027-01-05 has worked its orders already"), (late.Code, late.Refused.TrimEnd()));
        Assert.Equal(before, Query(store, EveryAnswer));

        var unnamed = await OrderNewsSays(store, InNewYork(OrderReadDay, 9, 0), OrderNewsVerb.Hold, "DRIA", "--index", "GSPC");

        Assert.Equal((1, "order-news: the '--hold' form needs '--strategy', '--why'."), (unnamed.Code, unnamed.Refused.TrimEnd()));
    }
}
