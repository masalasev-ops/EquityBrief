using System.Globalization;

using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// An industry's news of the day before a morning's read: a story that came out between two mornings is read by the second whenever in
// the day it came, and holds no order of a stock that has traded a whole session since and settled.
// see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing
public partial class FixtureExpectations
{
    // The strike of another day, told by the largest of the cruise lines' stories.
    static NewsArticle StruckAt(DateTimeOffset at) => MarketStory(at, "Missiles hit a Caribbean port", PortStruck, "BIGA");

    // What the session of the 4th is measured from: DRIA closed it a typical day's move of $2.00 under its close of 31 December, and
    // DRIB a cent more under its own.
    static void TheCloseBeforeTheFourth(TemporaryStore store)
    {
        var before = OrderNewsDays.Step(OrderReadNight, -1);

        store.Execute(string.Join("\n", [BarOf("DRIA", before, 58m), MoveOf("DRIA", before), BarOf("DRIB", before, 57.01m), MoveOf("DRIB", before)]));
    }

    const string StruckOnTheFourth = "\"Missiles hit a Caribbean port\", example.invalid, 4 Jan";

    const string HeldForTheFourth = "News read from 7 Dec. Bad industry news: " + StruckOnTheFourth + ". It stops buys today and is read again tomorrow. 1 story unclear";

    const string PassedTheFourth = "News read from 7 Dec. Industry news that stops no buy: " + StruckOnTheFourth
        + ". The stock has traded a full session since and did not fall more than a typical day's move. Nothing else bad found, read at 8:30 am. 1 story unclear";

    // The 4th opened at 14:30 UTC. A strike of any instant after it was traded in no whole session by the next morning and holds both
    // stocks, 1 pm among them. One by the open was, and holds the stock that fell more than its typical day's move alone.
    [Theory]
    [InlineData("2027-01-04T18:00:00Z", false)]
    [InlineData("2027-01-04T14:30:01Z", false)]
    [InlineData("2027-01-04T14:30:00Z", true)]
    [InlineData("2027-01-04T13:30:00Z", true)]
    public async Task AnEventOfTheDayBeforeHoldsTheNextMorningUnlessTheStockTradedAWholeSessionSinceAndSettled(string at, bool settled)
    {
        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);

        TheCloseBeforeTheFourth(store);

        var run = await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, StruckAt(DateTimeOffset.Parse(at, CultureInfo.InvariantCulture))), new IndustryModel(new RulingModel())), OrderReadDay);
        var said = IndustryAnswers(run);

        Assert.Equal(settled ? ("clear", string.Empty, PassedTheFourth) : ("held", "bad-industry-news", HeldForTheFourth), said["DRIA"]);
        Assert.Equal(("held", "bad-industry-news", HeldForTheFourth), said["DRIB"]);

        // The account may buy the one and not the other, and the row of each says which morning let its event pass.
        var held = (await new PaperReads(store.DatabaseFile).HeldMorningsAsync())!;

        Assert.Equal((!settled, true), (held.Of("GSPC", "drift", "DRIA").Holds(OrderReadDay), held.Of("MID", "drift", "DRIB").Holds(OrderReadDay)));
        Assert.Equal((settled ? OrderReadDay : null, null), (Of(run, "DRIA").Morning.Industry!.Passed, Of(run, "DRIB").Morning.Industry!.Passed));
    }

    // A stock whose event passed it by: told of again the next morning it holds nothing, and the line of that morning says nothing of
    // it; got worse, it holds the order, though its shares stood level.
    [Theory]
    [InlineData("The strike a day on", "People still speak of how missiles struck the port.", "clear", "News read from 7 Dec. Nothing bad found, read at 8:30 am. 1 story unclear")]
    [InlineData("The port will not reopen", "The army closed the port for good this morning.", "held", "News read from 7 Dec. Bad industry news: \"The port will not reopen\", example.invalid, 6 Jan. It stops buys today and is read again tomorrow. 1 story unclear")]
    public async Task AnEventAStockHadSettledFromHoldsNothingWhenToldAgainAndHoldsTheOrderOnceItGetsWorse(string title, string words, string state, string line)
    {
        using var store = await IndustryStore();
        var first = ReadsAt(OrderReadDay);

        TheCloseBeforeTheFourth(store);
        await ReadTheMorning(IndustryReader(store, first, new MarketsNews(first, StruckAt(Utc(1, 4, 14, 0))), new IndustryModel(new RulingModel())), OrderReadDay);
        NextNight(store);

        var clock = ReadsAt(OrderSecondDay);
        var run = await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, MarketStory(Utc(1, 6, 9, 0), title, words, "BIGA")), new IndustryModel(new RulingModel())), OrderSecondDay);

        Assert.Equal((state, line), (Of(run, "DRIA").Morning.State, SaidOf(Of(run, "DRIA"))));
    }

    // Two events of one day, the stock settled from the first and not from the second: the second holds it. Settled from both, it is
    // told the newest.
    [Theory]
    [InlineData("2027-01-04T18:00:00Z", "held", "News read from 7 Dec. Bad industry news: \"A levy on cruises\", example.invalid, 4 Jan. It stops buys today and is read again tomorrow. 1 story unclear")]
    [InlineData("2027-01-04T14:10:00Z", "clear", "News read from 7 Dec. Industry news that stops no buy: \"A levy on cruises\", example.invalid, 4 Jan. The stock has traded a full session since and did not fall more than a typical day's move. Nothing else bad found, read at 8:30 am. 1 story unclear")]
    public async Task OfTwoEventsTheOneAStockHasNotSettledFromHoldsItsOrder(string second, string state, string line)
    {
        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);
        var levied = MarketStory(DateTimeOffset.Parse(second, CultureInfo.InvariantCulture), "A levy on cruises", "The state put a new levy on every ticket.", "BIGA");

        TheCloseBeforeTheFourth(store);

        var run = await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, StruckAt(Utc(1, 4, 14, 0)), levied), new IndustryModel(new RulingModel())), OrderReadDay);

        Assert.Equal((state, line), (Of(run, "DRIA").Morning.State, SaidOf(Of(run, "DRIA"))));
    }

    // An event the stock had settled from, told again after that session's open: a later telling holds nothing, and one that tells of
    // worse holds the order from its own instant.
    [Theory]
    [InlineData("The strike a day on", "People still speak of how missiles struck the port.", "clear", PassedTheFourth)]
    [InlineData("The port will not reopen", "The army closed the port for good this morning.", "held", "News read from 7 Dec. Bad industry news: \"The port will not reopen\", example.invalid, 4 Jan. It stops buys today and is read again tomorrow. 1 story unclear")]
    public async Task ALaterStoryOfTheSameDayHoldsAnOrderOnlyWhereTheEventGotWorse(string title, string words, string state, string line)
    {
        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);

        TheCloseBeforeTheFourth(store);

        var run = await ReadTheMorning(
            IndustryReader(store, clock, new MarketsNews(clock, StruckAt(Utc(1, 4, 14, 0)), MarketStory(Utc(1, 4, 18, 0), title, words, "BIGA")), new IndustryModel(new RulingModel())), OrderReadDay);

        Assert.Equal((state, line), (Of(run, "DRIA").Morning.State, SaidOf(Of(run, "DRIA"))));
    }

    // Whether an event came since the news was last read is another question the next morning, so a story both read is asked it again
    // and what its sentence states of itself is not.
    [Fact]
    public async Task AStoryTwoMorningsReadIsAskedAgainWhetherItCameSinceTheLastOne()
    {
        using var store = await IndustryStore();
        var strike = StruckAt(InNewYork(OrderReadDay, 9, 40));
        var ofTheDay = new CallClock(InNewYork(OrderReadDay, 10, 0));

        await IndustryReader(store, ofTheDay, new MarketsNews(ofTheDay, strike), new IndustryModel(new RulingModel()))
            .ReadAsync(OrderReadDay, ReachChecks.Key(new TimeOnly(10, 0)), ofTheDay.UtcNow.AddMinutes(20), TextWriter.Null, only: new HashSet<string>(["DRIA"], StringComparer.Ordinal));
        NextNight(store);

        var clock = ReadsAt(OrderSecondDay);
        var model = new IndustryModel(new RulingModel());

        await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, strike), model), OrderSecondDay);

        Assert.StartsWith("The news was last read at 8:30 AM on Tuesday 5 January 2027.\nThis story came out at 9:40 AM on Tuesday 5 January 2027.\n", Assert.Single(model.Texts(IndustryQuestion.EventInstruction)), StringComparison.Ordinal);
        Assert.Empty(model.Texts(IndustryQuestion.StatesInstruction));
        Assert.DoesNotContain(model.Texts(IndustryQuestion.CompanyInstruction), text => text.Contains("Drimoor", StringComparison.Ordinal));
    }

    // The morning before is the trading day before: over a weekend and a holiday its half past eight, which the next morning reads from.
    [Fact]
    public void AMorningReadsFromHalfPastEightOfTheTradingDayBeforeIt()
    {
        Assert.Equal(
            [InNewYork(new DateOnly(2026, 12, 31), 8, 30), InNewYork(OrderReadNight, 8, 30), InNewYork(new DateOnly(2027, 1, 15), 8, 30)],
            new[] { OrderReadNight, OrderReadDay, new DateOnly(2027, 1, 19) }.Select(OrderNewsDays.ReadBefore));

        // The first morning that finds a story: the day's own by half past eight, and the next trading day's a second after it.
        Assert.Equal(
            [OrderReadDay, OrderSecondDay, OrderReadNight],
            new[] { InNewYork(OrderReadDay, 8, 30), InNewYork(OrderReadDay, 8, 30).AddSeconds(1), InNewYork(new DateOnly(2027, 1, 1), 8, 0) }.Select(OrderNewsDays.FirstRead));
    }
}
