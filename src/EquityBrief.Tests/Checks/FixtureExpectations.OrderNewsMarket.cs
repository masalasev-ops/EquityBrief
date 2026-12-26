using EquityBrief.Core.OrderNews;
using EquityBrief.Tests.Harness;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What an order's line says of its index's fund before the open: each way it is worded, the closes it counts from, the constructed
// store's morning whole, and that no fall of a fund and no missing price holds an order or frees one.
// see: Each order's check before the open tells how its index's fund moved, and holds no order for it
public partial class FixtureExpectations
{
    static OrderMorning MorningOf(MarketMove? market) => new(OrderReadDay, OrderReadNight, OnDay("17 Dec 2026"), InUtc("2027-01-05T13:31:00Z"), true)
    {
        Results = new NextResults(OnDay("10 Feb 2027")),
        ResultsIn = 25,
        Market = market,
    };

    [Theory]
    [InlineData("GSPC", 0.0204, -0.0384, "Market, for information only: the S&P 500's fund rose 2.0% on 4 Jan and fell 3.8% over the last 5 trading days")]
    [InlineData("GSPC", 0.008, 0.033, "Market, for information only: the S&P 500's fund rose 0.8% on 4 Jan and 3.3% over the last 5 trading days")]
    [InlineData("MID", -0.03, 0.0, "Market, for information only: the S&P 400's fund fell 3.0% on 4 Jan and did not move over the last 5 trading days")]
    [InlineData("SML", 0.00049, 0.012, "Market, for information only: the S&P 600's fund did not move on 4 Jan and rose 1.2% over the last 5 trading days")]
    [InlineData("SML", -0.00049, 0.00049, "Market, for information only: the S&P 600's fund did not move on 4 Jan or over the last 5 trading days")]
    [InlineData("GSPC", 0.00051, -0.00051, "Market, for information only: the S&P 500's fund rose 0.1% on 4 Jan and fell 0.1% over the last 5 trading days")]
    [InlineData("GSPC", null, null, "Market: the prices of the S&P 500's fund could not be read, which stops no buy")]
    [InlineData("MID", 0.008, null, "Market: the prices of the S&P 400's fund could not be read, which stops no buy")]
    public void AnOrdersLineEndsOnHowItsIndexsFundMovedInPlainWords(string index, double? aDay, double? five, string said) =>
        Assert.Equal(
            "News read from 17 Dec. Nothing bad found, read at 8:31 am. " + said,
            OrderNewsWords.Text(OrderNewsWords.Line(MorningOf(new MarketMove(index, OrderReadNight) { OverADay = aDay, OverFive = five }))));

    // Before the 5th of January the last trading day is the 4th, the one before it the 31st and the fifth before it the 24th: New Year's
    // Day, two weekends and Christmas Day are passed over.
    [Fact]
    public void AFundsMovesCountFromTheClosesADayAndFiveTradingDaysBeforeTheLastAndAreToldOnlyWhereAllThreeAreStored()
    {
        Dictionary<DateOnly, decimal> closes = new()
        {
            [OnDay("23 Dec 2026")] = 1m, [OnDay("24 Dec 2026")] = 104m, [OnDay("28 Dec 2026")] = 1m, [OnDay("31 Dec 2026")] = 98m, [OnDay("4 Jan 2027")] = 100m, [OnDay("5 Jan 2027")] = 1m,
        };
        var moved = MarketMove.Of("GSPC", OrderReadDay, closes);

        Assert.Equal(OnDay("24 Dec 2026"), MarketMove.From(OrderReadDay));
        Assert.Equal((OrderReadNight, 0.0204, -0.0385), (moved.On, Math.Round(moved.OverADay!.Value, 4), Math.Round(moved.OverFive!.Value, 4)));

        foreach (var needed in new[] { "24 Dec 2026", "31 Dec 2026", "4 Jan 2027" }.Select(OnDay))
        {
            Assert.Equal(new MarketMove("GSPC", OrderReadNight), MarketMove.Of("GSPC", OrderReadDay, closes.Where(one => one.Key != needed).ToDictionary()));
            Assert.Equal(new MarketMove("GSPC", OrderReadNight), MarketMove.Of("GSPC", OrderReadDay, new Dictionary<DateOnly, decimal>(closes) { [needed] = 0m }));
        }
    }

    // The constructed store's morning three times over: as its funds stood; with the S&P 500's fund halved on the last trading day;
    // and with no fund's closes stored at all. No order's answer moves with any of them.
    [Theory]
    [InlineData(null)]
    [InlineData("UPDATE market_bar SET close = '50.00' WHERE series = 'SPY' AND session_date = '2027-01-04';")]
    [InlineData("DELETE FROM market_bar WHERE series IN ('SPY', 'IJH', 'IJR');")]
    public async Task HoweverFarAFundFellOrWhereItsPricesAreGoneEveryOrderIsAnsweredTheSame(string? moved)
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        if (moved is not null)
        {
            store.Execute(moved);
        }

        var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);

        Assert.Equal(MorningAnswers.Select(answer => (answer.Ticker, answer.State, answer.Reasons)), run.Orders.Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons))));

        foreach (var read in run.Orders)
        {
            var line = OrderNewsWords.Text(OrderNewsWords.Line(read.Morning));

            if (moved is null)
            {
                Assert.Equal(WholeLine(read.Order.Ticker, MorningAnswers.Single(answer => answer.Ticker == read.Order.Ticker).Line), line);
            }
            else if (moved.StartsWith("DELETE", StringComparison.Ordinal))
            {
                Assert.EndsWith("'s fund could not be read, which stops no buy", line, StringComparison.Ordinal);
            }
            else
            {
                Assert.EndsWith(read.Order.Index == "GSPC" ? "Market, for information only: the S&P 500's fund fell 49.0% on 4 Jan and 51.9% over the last 5 trading days" : MarketSaid(read.Order.Index, OrderReadDay), line, StringComparison.Ordinal);
            }
        }
    }

    // A day's line keeps what its morning said of the fund beside a later check's, takes the check's where the morning said nothing of
    // it, and says nothing where neither did, as an answer stored before the reads told it; and an answer's reasons never name it.
    [Fact]
    public void ADaysLineKeepsItsMorningsWordOfTheFundAndAnAnswerStoredWithoutOneSaysNothingOfIt()
    {
        var (before, since) = (new MarketMove("GSPC", OrderReadNight) { OverADay = -0.09, OverFive = -0.2 }, new MarketMove("GSPC", OrderReadNight) { OverADay = 0.01, OverFive = 0.02 });

        Assert.Equal(before, new OrderDayNews(MorningOf(before), MorningOf(since)).Whole!.Market);
        Assert.Equal(since, new OrderDayNews(MorningOf(null), MorningOf(since)).Whole!.Market);
        Assert.Null(new OrderDayNews(MorningOf(null), MorningOf(null)).Whole!.Market);

        var kept = OrderMorning.FromJson(MorningOf(before).ToJson());

        Assert.Equal((before, "clear", 0), (kept.Market, kept.State, kept.Reasons.Count));
        Assert.DoesNotContain("market", MorningOf(null).ToJson(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am", OrderNewsWords.Text(OrderNewsWords.Line(OrderMorning.FromJson(MorningOf(null).ToJson()))));
    }
}
