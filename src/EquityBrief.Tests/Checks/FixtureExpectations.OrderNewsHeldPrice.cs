using System.Globalization;

using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// An order its company's bad news holds buys again once the stock has held its price: which close is set beside which, how far under
// it may stand, what no price lifts, how several stories stand together and what every line says of it.
// see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own
// see: A filing's bad news is told in plain words on every page and a news story's by its own title
public partial class FixtureExpectations
{
    // ---- the price, by hand --------------------------------------------------------

    // Read before the open of Thursday 7 January, so the latest close is the 6th's. News of the 5th before its open is measured from
    // the close of the 4th, $100.00, whose typical day's move is $2.00: half of it is $1.00.
    [Theory]
    [InlineData("2027-01-05T12:00:00Z", 99.00, -0.01, true, true)]
    [InlineData("2027-01-05T12:00:00Z", 98.99, -0.0101, true, false)]
    [InlineData("2027-01-05T12:00:00Z", 104.00, 0.04, true, true)]

    // Out during the session of the 5th: the 6th is the first traded whole, and the close before it is the 4th's still.
    [InlineData("2027-01-05T18:00:00Z", 99.00, -0.01, true, true)]

    // Out after the close of the 5th: measured from that close, $101.00.
    [InlineData("2027-01-05T22:00:00Z", 100.00, -0.0099009900990099, true, true)]
    [InlineData("2027-01-05T22:00:00Z", 99.99, -0.01, true, false)]

    // Out by the open of the 6th, that session is whole; out a second after it, none is.
    [InlineData("2027-01-06T14:30:00Z", 101.00, 0, true, true)]
    [InlineData("2027-01-06T14:30:01Z", 101.00, 0, false, false)]
    public void AStockHasHeldItsPriceOnceAWholeSessionSinceTheNewsClosedNoMoreThanHalfATypicalMoveUnderTheCloseBeforeIt(string at, double latest, double moved, bool whole, bool held)
    {
        var closes = new Dictionary<DateOnly, double?> { [OrderReadNight] = 100, [OrderReadDay] = 101, [OrderSecondDay] = latest };

        PriceSince Since(Func<DateOnly, double?> close, Func<DateOnly, double?> move) => HeldPriceRule.Since(InUtc(at), OrderThirdDay, close, move, (_, _) => 0, null);

        var since = Since(on => closes.GetValueOrDefault(on), _ => 2);

        Assert.Equal(moved, since.Move!.Value, 12);
        Assert.Equal((whole, held, held), (since.Whole, since.Held, since.Passes));

        // A close or a typical move the store does not hold leaves the price not held.
        Assert.Equal((false, false), (Since(on => on == OrderSecondDay ? null : closes.GetValueOrDefault(on), _ => 2).Held, Since(on => closes.GetValueOrDefault(on), _ => null).Held));
        Assert.False(Since(on => on == OrderSecondDay ? latest : null, _ => 2).Held);
    }

    // News the stock has not traded since: out after the latest close, no close stands on its far side.
    [Fact]
    public void NewsAfterTheLatestCloseIsMeasuredByNoPrice() =>
        Assert.Equal(new PriceSince(null, false, false, HeldPriceRule.Forecast), HeldPriceRule.Since(InUtc("2027-01-06T22:00:00Z"), OrderThirdDay, _ => 100, _ => 2, (_, _) => 0, HeldPriceRule.Forecast));

    // A dividend the closes do not carry yet: one that went ex over the sessions since the close before the news is added to the
    // latest close, and one of that close's own day or of a day still to come is not.
    [Theory]
    [InlineData("2027-01-04", false)]
    [InlineData("2027-01-05", true)]
    [InlineData("2027-01-06", true)]
    [InlineData("2027-01-07", false)]
    public void ADividendPaidSinceTheNewsNeverLooksLikeAFall(string exDate, bool held)
    {
        (DateOnly, double)[] waits = [(OnDay(DateOnly.Parse(exDate, CultureInfo.InvariantCulture).ToString("d MMM yyyy", CultureInfo.InvariantCulture)), 0.5)];
        var since = HeldPriceRule.Since(InUtc("2027-01-05T12:00:00Z"), OrderThirdDay, on => on == OrderReadNight ? 100 : 98.5, _ => 2, (before, latest) => HeldPriceRule.Owed(waits, before, latest), null);

        Assert.Equal((held, held ? -0.01 : -0.015), (since.Held, Math.Round(since.Move!.Value, 12)));
    }

    // ---- what no price lifts -------------------------------------------------------

    static ThirdAnswer Third(params (string Field, string Word)[] says) => new("[company]", says.ToDictionary(one => one.Field, one => one.Word, StringComparer.Ordinal));

    [Fact]
    public void ACutForecastAnInvestigationAccountsToBeCorrectedAndALargeFallKeepTheirTenDays()
    {
        static string? Keeps(string? kind, ThirdAnswer? third = null, string title = "Company in the news", string? sentence = "It happened.", double? fell = null, params string[] items) =>
            HeldPriceRule.KeepsBy(kind, third, items, title, sentence, fell);

        var forecast = (string word) => Third((OrderNewsThird.Forecast, word));

        (string? Kept, string? Said)[] cases =
        [
            (HeldPriceRule.Forecast, Keeps(OrderNewsKinds.Forecast)),
            (HeldPriceRule.Forecast, Keeps(OrderNewsKinds.Forecast, forecast(OrderNewsThird.Lowered))),
            (HeldPriceRule.Forecast, Keeps(OrderNewsKinds.Results, forecast(OrderNewsThird.Withdrawn))),
            (HeldPriceRule.Forecast, Keeps(OrderNewsKinds.Forecast, forecast(OrderNewsThird.NotSaid))),

            // Under what was expected is no cut of its own, whatever the first look called it, and results short of it are none.
            (null, Keeps(OrderNewsKinds.Forecast, forecast(OrderNewsThird.Under))),
            (null, Keeps(OrderNewsKinds.Results, forecast(OrderNewsThird.NotSaid))),
            (null, Keeps(OrderNewsKinds.Results)),

            (HeldPriceRule.Accounts, Keeps(OrderNewsKinds.Accounts)),
            (HeldPriceRule.Accounts, Keeps(OrderNewsKinds.Other, items: ["4.02", "9.01"])),
            (null, Keeps(OrderNewsKinds.Other, items: ["5.02", "9.01"])),

            (HeldPriceRule.Investigation, Keeps(OrderNewsKinds.Other, Third((OrderNewsThird.What, OrderNewsThird.Inquiry)))),
            (HeldPriceRule.Investigation, Keeps(OrderNewsKinds.Legal, title: "SEC probes Company")),
            (HeldPriceRule.Investigation, Keeps(OrderNewsKinds.Lost, sentence: "Lawmakers questioned the contract.")),
            (null, Keeps(OrderNewsKinds.Legal, Third((OrderNewsThird.What, OrderNewsThird.Against)))),

            (HeldPriceRule.LargeFall, Keeps(OrderNewsKinds.Lost, fell: 3)),
            (HeldPriceRule.Forecast, Keeps(OrderNewsKinds.Forecast, fell: 3)),
            (null, Keeps(OrderNewsKinds.Lost)),
            .. new[] { OrderNewsKinds.Shares, OrderNewsKinds.Executive, OrderNewsKinds.Dividend, OrderNewsKinds.Deal, OrderNewsKinds.Credit }.Select(kind => ((string?)null, Keeps(kind))),
        ];

        Assert.All(cases, one => Assert.Equal(one.Kept, one.Said));
    }

    [Theory]
    [InlineData("Company Chair Testifies On Troubled $27 Billion Contract", true)]
    [InlineData("The agency opened an investigation into its brakes.", true)]
    [InlineData("It received a subpoena from the state.", true)]
    [InlineData("Prosecutors are looking into its sales.", true)]
    [InlineData("Several senators have questioned why the work is late.", true)]
    [InlineData("Its answers were questioned by a committee.", true)]
    [InlineData("What Does Company Need To Fix After The 24 Year Flaw?", false)]
    [InlineData("What Does Company Reselling A Cluster So Quickly Say About Demand?", false)]
    [InlineData("Investors questioned its plans.", false)]
    [InlineData("A shareholder sued it over the merger.", false)]
    [InlineData("", false)]
    public void AnInvestigationIsAnInquiryNamedInWordsOrAnAuthorityQuestioningTheCompany(string words, bool named) => Assert.Equal(named, HeldPriceRule.NamesAnInquiry(words));

    // ---- several stories together --------------------------------------------------

    static StoryRead BadStory(string id, string at, bool held, string? keeps = null, string title = "Company loses a customer") =>
        Found(StoryRead.Bad, at, id, "lost", title) with { Since = new PriceSince(held ? 0.041 : -0.05, true, held, keeps) };

    static OrderMorning MorningOver(StockRead stock, bool stops = true, DateOnly? day = null) => OrderMorning.Of(
        new OrderToRead("GSPC", "Strong earnings on the S&P 500", stops ? "drift" : null, "AAA", OrderPickNight, day ?? OrderReadDay, OnDay("20 Jan 2027"), 50m),
        stock with { Results = new NextResults(OnDay("2 Feb 2027")) });

    static StockRead ReadOver(params StoryRead[] stories) => new("AAA", InNewYork(OrderReadDay, 8, 30), stories) { Frees = true };

    static string LineOf(OrderMorning morning) => OrderNewsWords.Text(OrderNewsWords.Line(morning));

    [Fact]
    public void TheBadStoriesOfAStockAreLetGoTogetherAndOnlyOnceEachHasPassed()
    {
        var (first, second) = (BadStory("a", "2026-12-28T15:00:00Z", held: true), BadStory("b", "2026-12-30T15:00:00Z", held: true, title: "Company loses another"));
        var both = MorningOver(ReadOver(first, second));

        Assert.Equal((OrderMorning.ClearState, 0, 2, OrderReadDay), (both.State, both.Bad.Count, both.Freed.Count, both.AgainFrom!.Value));
        Assert.Equal("News read from 7 Dec. Can buy again from 5 Jan. The news of 28 Dec and 30 Dec has not got worse, and the stock has held its price since", LineOf(both));

        // One that has not held its price keeps both, is the one named, and its own days are those the order waits out, though the
        // other's run longer.
        var fell = MorningOver(ReadOver(BadStory("a", "2026-12-28T15:00:00Z", held: false), second));

        Assert.Equal((OrderMorning.HeldState, 2, 0, OnDay("12 Jan 2027")), (fell.State, fell.Bad.Count, fell.Freed.Count, fell.BadThrough!.Value));
        Assert.Equal("News read from 7 Dec. Held back by the news until 13 Jan. \"Company loses a customer\", finance.yahoo.com, 28 Dec. The stock is 5.0% down since. 1 more bad story", LineOf(fell));

        // One no price lifts keeps both the same way, and says so.
        var kept = MorningOver(ReadOver(BadStory("a", "2026-12-28T15:00:00Z", held: true, HeldPriceRule.Investigation, "Company testifies"), second));

        Assert.Equal(
            "News read from 7 Dec. Held back by the news until 13 Jan. \"Company testifies\", finance.yahoo.com, 28 Dec. The stock is 4.1% up since. News of an investigation stops buys for all of its 10 trading days, whatever the price does. 1 more bad story",
            LineOf(kept));
    }

    [Fact]
    public void AStockIsLetGoOnNoMorningItsNewsWasNotAllReadOrSomeIsStillToSettleNorByACheckOfTheDay()
    {
        var bad = BadStory("a", "2026-12-28T15:00:00Z", held: true);
        var deal = Found(StoryRead.Waits, "2027-01-04T22:00:00Z", "w", "deal", "Company ends its merger") with { Why = OrderStoryRule.ItsClose, Settled = OrderReadDay };

        (string Case, string Reasons, StockRead Stock)[] cases =
        [
            ("all of it read and passed", string.Empty, ReadOver(bad)),
            ("a story the model gave no answer to", "not-read,bad-news", ReadOver(bad, Found(StoryRead.Unread, "2026-12-29T15:00:00Z", "u"))),
            ("its news not fetched", "not-read,bad-news", ReadOver(bad) with { NotRead = ["the news gave no answer"] }),
            ("a story still to settle", "bad-news,not-settled", ReadOver(bad, deal)),
            ("a check of the day", "bad-news", ReadOver(bad) with { Frees = false }),
        ];

        Assert.Equal(cases.Select(one => (one.Case, one.Reasons)), cases.Select(one => (one.Case, string.Join(',', MorningOver(one.Stock).Reasons))));
    }

    // Let go on the morning of the 5th, read again on the 6th.
    [Fact]
    public void AnOrderLetGoStaysSoThoughTheStockFallsAndNewerBadNewsHoldsItAgain()
    {
        var fallen = BadStory("a", "2026-12-28T15:00:00Z", held: false);
        var freed = new Dictionary<string, DateOnly> { ["a"] = OrderReadDay };

        OrderMorning Next(params StoryRead[] stories) => MorningOver(ReadOver(stories) with { At = InNewYork(OrderSecondDay, 8, 30), Freed = freed }, day: OrderSecondDay);

        Assert.Equal("News read from 7 Dec. Can buy again from 5 Jan. The news of 28 Dec has not got worse, and the stock had held its price by then", LineOf(Next(fallen)));
        Assert.Equal("News read from 7 Dec. Can buy again from 5 Jan. The news of 28 Dec has not got worse, and the stock has held its price since", LineOf(Next(BadStory("a", "2026-12-28T15:00:00Z", held: true))));

        var worse = Next(fallen, BadStory("b", "2027-01-05T15:00:00Z", held: false, title: "Company loses its last customer"));

        Assert.Equal((OrderMorning.HeldState, "b", "a"), (worse.State, Assert.Single(worse.Bad).Id, Assert.Single(worse.Freed).Id));
        Assert.Equal("News read from 7 Dec. Held back by the news until 21 Jan. \"Company loses its last customer\", finance.yahoo.com, 5 Jan. The stock is 5.0% down since", LineOf(worse));

        // News since found to be of a kind no price lifts holds the order again for the days it has left.
        Assert.Equal(["a"], Next(BadStory("a", "2026-12-28T15:00:00Z", held: true, HeldPriceRule.Accounts)).Bad.Select(story => story.Id));

        // Past its days it says when it stopped the last buy: the 4th, the day before it was let go.
        Assert.Equal(
            "News read from 7 Dec. Bad company news of 28 Dec, which stopped buys to 4 Jan: \"Company loses a customer\", finance.yahoo.com",
            LineOf(MorningOver(ReadOver(fallen) with { At = InNewYork(OnDay("13 Jan 2027"), 8, 30), Freed = freed }, day: OnDay("13 Jan 2027"))));
    }

    // Held for how far its shares fell and not for its words: the price since that very story counts and three typical days keep it, and a
    // later story the stock has passed never stands in front of it.
    [Fact]
    public void AFallOfThreeTypicalDaysKeepsItsTenDaysBesideALaterStoryTheStockHasPassed()
    {
        var fall = Found(StoryRead.Clear, "2026-12-28T15:00:00Z", "f", null, "Company shares fall") with { Fell = 3.4, Since = new PriceSince(0.02, true, true, HeldPriceRule.LargeFall) };
        var later = BadStory("b", "2026-12-30T15:00:00Z", held: true);

        foreach (var stock in new[] { ReadOver(fall), ReadOver(fall, later) })
        {
            var morning = MorningOver(stock);

            Assert.Equal((OrderMorning.HeldState, "f", OnDay("12 Jan 2027")), (morning.State, morning.Bad[0].Id, morning.BadThrough!.Value));
            Assert.Equal(
                "News read from 7 Dec. Held back by the news until 13 Jan. Its shares fell 3.4 typical days' moves on its own news: \"Company shares fall\", finance.yahoo.com, 28 Dec. The stock is 2.0% up since. "
                    + "A fall of 3 typical days' moves or more stops buys for all of its 10 trading days, whatever the price does" + (morning.Bad.Count > 1 ? ". 1 more bad story" : string.Empty),
                LineOf(morning));
        }
    }

    // An order its company's news never held, picked once the stock had held its price or placed by the AI stock picker, names the news
    // since no line of its own before did.
    [Fact]
    public void AnOrderTheNewsNeverHeldNamesWhatItStopsNoBuyFor()
    {
        const string Passed = "Bad company news that stops no buy: \"Company loses a customer\", finance.yahoo.com, 28 Dec. The stock has held its price since";

        var bad = BadStory("a", "2026-12-28T15:00:00Z", held: true);
        var placedSince = OrderMorning.Of(new OrderToRead("GSPC", "Quality at a fair price on the S&P 500", "quality", "AAA", OrderReadNight, OrderReadDay, OrderSecondDay, 50m), ReadOver(bad) with { Results = new NextResults(OnDay("2 Feb 2027")) });

        Assert.Equal((OrderMorning.ClearState, "News read from 17 Dec. " + Passed), (placedSince.State, LineOf(placedSince)));
        Assert.Null(OrderNewsWords.Restarted(placedSince));

        var picker = MorningOver(ReadOver(bad, BadStory("b", "2026-12-22T15:00:00Z", held: true)), stops: false);

        Assert.Equal((OrderMorning.ClearState, "News read from 7 Dec. " + Passed.Replace(". The stock", ". 1 more bad story. The stock", StringComparison.Ordinal)), (picker.State, LineOf(picker)));
    }

    // ---- a filing in plain words ---------------------------------------------------

    [Theory]
    [InlineData("executive", "On December 16, 2026, the Co-President of the company notified it of her decision to resign.", "Its co-president resigned")]
    [InlineData("executive", "The Chief Financial Officer will retire on March 1.", "Its chief financial officer is retiring")]
    [InlineData("executive", "The Board terminated the employment of the CEO.", "Its CEO was removed")]
    [InlineData("executive", "The Chief Executive Officer announced that the Chief Operating Officer resigned.", "Its chief operating officer resigned")]
    [InlineData("executive", "The company announced a change.", "A senior executive left")]
    [InlineData("forecast", "It withdrew its outlook for the year.", "It cut or withdrew its own forecast")]
    [InlineData("results", "Net sales fell short.", "Its results or its forecast fell short of what was expected")]
    [InlineData("shares", "It priced 5,000,000 shares of common stock.", "It is selling new shares")]
    [InlineData("shares", "It priced $500 million of convertible senior notes.", "It is selling debt that can turn into its shares")]
    [InlineData("legal", "The department opened an investigation.", "It is under investigation")]
    [InlineData("legal", "It is recalling 20,000 mowers.", "It recalled a product")]
    [InlineData("legal", "It will pay a civil penalty.", "It was fined")]
    [InlineData("legal", "A complaint was filed against it.", "It was sued")]
    [InlineData("legal", "A judge ruled against it.", "It faces a lawsuit, an investigation, a recall, a fine or a ban")]
    [InlineData("lost", "The contract ended.", "It lost a customer, a contract, an approval or a product")]
    [InlineData("accounts", "Its statements should no longer be relied upon.", "It has to correct accounts it had filed")]
    [InlineData("accounts", "Its report could not be filed on time.", "It is filing its accounts late")]
    [InlineData("dividend", "It suspended its dividend.", "It cut or stopped its dividend")]
    [InlineData("deal", "The merger was abandoned.", "A deal of its failed or cost too much")]
    [InlineData("credit", "Its rating was lowered.", "Its credit rating was cut")]
    [InlineData("other", "A fire closed its plant.", "Something happened at the company that harms its business")]
    [InlineData("other", "The agency is looking into the fire.", "It is under investigation")]
    [InlineData(null, "Nothing.", null)]
    public void AFilingsBadNewsIsSaidInPlainWords(string? kind, string sentence, string? words) =>
        Assert.Equal(words, WhatHappened.Of(new StoryRead("f", InUtc("2026-12-16T13:00:00Z"), "8-K: a director or officer leaves or joins", null, OrderFilings.Source, StoryRead.Bad, kind, sentence)));

    [Fact]
    public void AFilingIsNamedByWhatHappenedAndNeverByItsFormAndANewsStoryByItsTitle()
    {
        var filing = new StoryRead("f", InUtc("2026-12-28T21:30:00Z"), "8-K: a director or officer leaves or joins, exhibits", "https://www.sec.gov/f", OrderFilings.Source, StoryRead.Bad, "executive", "The Co-President resigned.")
        {
            Since = new PriceSince(-0.012, true, false),
        };

        OrderMorning Over(StoryRead story, bool stops = true) => MorningOver(ReadOver(story), stops);

        Assert.Equal("News read from 7 Dec. Held back by the news until 13 Jan. Its co-president resigned, 28 Dec. The stock is 1.2% down since", LineOf(Over(filing)));
        Assert.Equal(new LinePart("Its co-president resigned", "https://www.sec.gov/f"), OrderNewsWords.Line(Over(filing)).Single(part => part.Link is not null));
        Assert.Equal("News read from 7 Dec. Bad company news: its co-president resigned, 28 Dec. It stops buys to 12 Jan. The stock is 1.2% down since. It does not stop the AI stock picker", LineOf(Over(filing, stops: false)));

        // One held for its shares' fall alone tells what it is about, since nothing of its words was held.
        var fell = filing with { State = StoryRead.Clear, Kind = null, Sentence = null, Fell = 3.1, Since = new PriceSince(-0.1, true, false, HeldPriceRule.LargeFall) };

        Assert.Equal(
            "News read from 7 Dec. Held back by the news until 13 Jan. Its shares fell 3.1 typical days' moves on its own news: an SEC filing about a director or officer leaves or joins, exhibits, 28 Dec. The stock is 10.0% down since",
            LineOf(Over(fell)));
    }

    // ---- the read, over a store ----------------------------------------------------

    static NewsOrder Dristone => NewsOrders.Single(order => order.Ticker == "DRIB");

    // Dristone alone in the news, of a customer it lost on 29 December, read from closes of $55.00 on the 4th and one of 28 December.
    static Dictionary<string, List<NewsArticle>> CustomerLost(params NewsArticle[] since)
    {
        var stories = NewsStories();

        stories["DRIB"] = [NewsOf(Dristone, new(2026, 12, 29), "Dristone loses a customer", "It lost its largest customer."), .. since];

        return stories;
    }

    const string LetGoOnThe5th = "News read from 7 Dec. Can buy again from 5 Jan. The news of 29 Dec has not got worse, and the stock has held its price since";

    // Half a typical day's move of $2.00 under the $56.00 of 28 December is $55.00. A cent further is a fall, unless a dividend of
    // that cent is still owed.
    [Theory]
    [InlineData(56.00, null, "clear", LetGoOnThe5th)]
    [InlineData(56.01, null, "held", "News read from 7 Dec. Held back by the news until 14 Jan. \"Dristone loses a customer\", example.invalid, 29 Dec. The stock is 1.8% down since")]
    [InlineData(56.01, "0.01", "clear", LetGoOnThe5th)]
    [InlineData(50.00, null, "clear", LetGoOnThe5th)]
    public async Task AMorningLetsAnOrderGoOnceItsStockHasHeldItsPriceSinceTheNews(double before, string? owed, string state, string line)
    {
        using var store = await OrderNewsStore();
        var (last, clock) = (new DateOnly(2026, 12, 28), ReadsAt(OrderReadDay));

        store.Execute(BarOf("DRIB", last, (decimal)before) + MoveOf("DRIB", last));

        if (owed is not null)
        {
            store.Execute(RowOf("dividend_wait", ("ticker", "DRIB"), ("ex_date", "2026-12-30"), ("amount", owed), ("asked_on", "2026-12-30"), ("retries", 0), ("run_id", "constructed")));
        }

        var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(CustomerLost(), clock), new RulingModel()), OrderReadDay);

        Assert.Equal((state, line), (Of(run, "DRIB").Morning.State, SaidOf(Of(run, "DRIB"))));
        Assert.Equal(state == "held", (await new PaperReads(store.DatabaseFile).HeldMorningsAsync())!.Of("MID", "drift", "DRIB").Holds(OrderReadDay));

        // Every other order answers as it does without it.
        Assert.Equal(
            MorningAnswers.Where(answer => answer.Ticker != "DRIB").Select(answer => (answer.Ticker, answer.State, answer.Reasons)),
            run.Orders.Where(read => read.Order.Ticker != "DRIB").Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons))));
    }

    // An investigation told of in the same words of a loss keeps its ten days, whatever the price did.
    [Fact]
    public async Task AMorningLetsNoInvestigationGo()
    {
        using var store = await OrderNewsStore();
        var (last, clock, stories) = (new DateOnly(2026, 12, 28), ReadsAt(OrderReadDay), NewsStories());

        stories["DRIB"] = [NewsOf(Dristone, new(2026, 12, 29), "Dristone looked into", "The company said a regulator is looking into it over a contract.")];
        store.Execute(BarOf("DRIB", last, 50m) + MoveOf("DRIB", last));

        Assert.Equal(
            "News read from 7 Dec. Held back by the news until 14 Jan. \"Dristone looked into\", example.invalid, 29 Dec. The stock is 10.0% up since. News of an investigation stops buys for all of its 10 trading days, whatever the price does",
            SaidOf(Of(await ReadTheMorning(NewsReader(store, clock, new StockNews(stories, clock), new RulingModel()), OrderReadDay), "DRIB")));
    }

    // Let go on the 5th and seen by that day's check as the morning left it. By the next morning the stock had fallen $5.00 with
    // nothing worse out, which holds nothing; a story of the evening holds it again.
    [Theory]
    [InlineData(false, "clear", "News read from 7 Dec. Can buy again from 5 Jan. The news of 29 Dec has not got worse, and the stock had held its price by then")]
    [InlineData(true, "held", "News read from 7 Dec. Held back by the news until 21 Jan. \"Dristone loses another\", example.invalid, 5 Jan. The stock has not traded since")]
    public async Task AnOrderAMorningLetGoIsHeldAgainByNewerBadNewsAndByNoFall(bool newer, string state, string line)
    {
        using var store = await OrderNewsStore();
        var last = new DateOnly(2026, 12, 28);
        var first = ReadsAt(OrderReadDay);

        store.Execute(BarOf("DRIB", last, 56m) + MoveOf("DRIB", last));
        await ReadTheMorning(NewsReader(store, first, new StockNews(CustomerLost(), first), new RulingModel()), OrderReadDay);

        var check = new CallClock(InNewYork(OrderReadDay, 10, 0));
        var reads = new PaperReads(store.DatabaseFile);

        await NewsReader(store, check, new StockNews(CustomerLost(), check), new RulingModel())
            .ReadAsync(OrderReadDay, ReachChecks.Key(new TimeOnly(10, 0)), check.UtcNow.AddMinutes(20), TextWriter.Null, only: new HashSet<string>(["DRIB"], StringComparer.Ordinal));

        var seen = (await reads.OrderNewsOnAsync(OrderReadDay, check.UtcNow, startSet: true)).Of("MID", PlacedBy(Dristone), "DRIB", OrderPickNight)!;

        Assert.Equal(("clear", LetGoOnThe5th), (seen.State, seen.Text[..LetGoOnThe5th.Length]));

        NextNight(store, ("DRIB", 50m));

        var clock = ReadsAt(OrderSecondDay);
        var stories = newer ? CustomerLost(NewsOf(Dristone, OrderReadDay, "Dristone loses another", "It lost its largest customer but one, as it lost its largest customer before.", hour: 22)) : CustomerLost();
        var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(stories, clock), new RulingModel()), OrderSecondDay);

        Assert.Equal((state, line), (Of(run, "DRIB").Morning.State, SaidOf(Of(run, "DRIB"))));

        // What the row keeps of it names the morning it was let go on, which the next one reads it back from.
        Assert.Equal(OrderReadDay, Of(run, "DRIB").Morning.Freed.Single(story => story.On == new DateOnly(2026, 12, 29)).Freed);
    }
}
