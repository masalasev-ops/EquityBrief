using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Tests.Harness;

using Xunit;

namespace EquityBrief.Tests.Checks;

// A large fall on a company's own news, which stops a buy whatever the looks make of the words: how far is large and by which close,
// whose news a story is by its title alone, what an order's answer makes of it beside the stories bad by their words, what its line
// says, and a whole morning over the constructed store.
// see: A fall of three typical days or more on a company's own news stops a buy whatever the check makes of the words
public partial class FixtureExpectations
{
    // Three typical days down on the first close after it or on the first whole session since, whichever fell further. A hair less is
    // none, nor is a rise, nor a move that cannot be worked.
    [Theory]
    [InlineData(-3.0, null, 3.0)]
    [InlineData(-2.99, null, null)]
    [InlineData(3.0, null, null)]
    [InlineData(null, null, null)]
    [InlineData(-1.0, -3.5, 3.5)]
    [InlineData(-4.0, -1.0, 4.0)]
    [InlineData(-3.0, -3.5, 3.5)]
    [InlineData(-2.9, -2.9, null)]
    [InlineData(null, -3.0, 3.0)]
    public void AFallIsLargeFromThreeTypicalDaysByWhicheverOfItsClosesFellFurther(double? own, double? whole, double? large)
    {
        var close = new FirstClose(OnDay("22 Dec 2026"), true, own) { Whole = whole is null ? null : new FirstClose(OnDay("23 Dec 2026"), true, whole) };

        Assert.Equal(large, close.LargeFall);

        // A close still to come is no fall, whatever stands beside it.
        Assert.Null((close with { Over = false, Whole = null }).LargeFall);
        Assert.Equal(own <= -3 ? -own : null, (close with { Whole = new FirstClose(OnDay("23 Dec 2026"), false, -9) }).LargeFall);
    }

    // Titles that came out on paper trades' stocks. A company's own news names it alone, by its ticker in brackets, by its name cut
    // short, by a name filed without its apostrophe, or beside another's with a comma alone between them. A list of several, one set
    // against another, and a story that names none of its names are not its own.
    [Theory]
    [InlineData("BJ's Raises Full-Year Earnings Outlook; Promotional Activities Weigh on Merchandise Margins", "BJ", "BJs Wholesale Club Holdings Inc", true)]
    [InlineData("ResMed (RMD) Reports Q1 Earnings: What Key Metrics Have to Say", "RMD", "ResMed Inc", true)]
    [InlineData("CVS Health nears a six-month low as breakup plans overshadow Q3 beat", "CVS", "CVS Health Corp", true)]
    [InlineData("Fortinet (FTNT) Q3 Earnings: Taking a Look at Key Metrics Versus Estimates", "FTNT", "Fortinet Inc", true)]
    [InlineData("Cisco Stocks Fall 6.2% as Rating Cut Targets AI Margin Risk", "CSCO", "Cisco Systems Inc", true)]
    [InlineData("Harley-Davidson (HOG) Q3 Earnings and Revenues Miss Estimates", "HOG", "Harley-Davidson Inc", true)]
    [InlineData("Expedia Group Q3 Earnings &amp; Revenues Beat Estimates, Rise Y/Y", "EXPE", "Expedia Group Inc.", true)]
    [InlineData("Tapestry, Ralph Lauren Lift Full-Year Revenue Outlooks Following Quarterly Beats", "RL", "Ralph Lauren Corp", true)]
    [InlineData("RUM Group, Everpure, WEBTOON, Magnite, and Kyndryl Shares Are Falling, What You Need To Know", "P", "Everpure, Inc.", false)]
    [InlineData("VNT vs. P: Which Stock Is the Better Value Option?", "P", "Everpure, Inc.", false)]
    [InlineData("Genmab stock surges 9% following positive phase 3 ovarian cancer trial results", "CORT", "Corcept Therapeutics Inc", false)]
    [InlineData("2 cash-producing stocks to research further and 1 we find risky", "CORT", "Corcept Therapeutics Inc", false)]
    [InlineData("Alphabet, Marvell, ServiceNow, Microsoft, Fortinet, Caterpillar, and More Stocks That Explain Today's Market", "FTNT", "Fortinet Inc", false)]
    [InlineData("Dow Jones Futures: Microsoft Jumps Late, But Google, ServiceNow And Fortinet Dive On Earnings", "FTNT", "Fortinet Inc", false)]
    [InlineData("Tech stocks hit hard after Samsung, Fortinet, and ServiceNow miss earnings", "FTNT", "Fortinet Inc", false)]
    [InlineData("Stocks making the biggest moves after hours: Coherent, AppLovin, Expedia, Qualcomm and more", "EXPE", "Expedia Group Inc.", false)]
    [InlineData("Acme Widgets versus Bolt Works: which to own", "AAA", "Acme Widgets Inc", false)]
    [InlineData("Acme Widgets and its founder part ways", "AAA", "Acme Widgets Inc", true)]
    public void ATitleGivesAStoryAsACompanysOwnWhereItNamesItInNoListAndAgainstNone(string title, string ticker, string company, bool own) =>
        Assert.Equal(own, OrderStoryTitles.OwnNews(title, ticker, company, Companies));

    // The fall counts whatever the looks made of the words, or where they made nothing yet. It counts on no analyst's opinion, on no
    // story the third look found another company's, and on no title that names several, though a filing's own title names nobody.
    [Fact]
    public void ALargeFallCountsOnACompanysOwnNewsAloneWhateverItsWordsCameTo()
    {
        var fell = new FirstClose(OnDay("22 Dec 2026"), true, -3.4);
        var own = Found(StoryRead.Clear, "2026-12-22T13:00:00Z", title: "Acme Widgets opens a plant");

        double? On(StoryRead story, bool filing = false, FirstClose? close = null) => OrderStoryRule.FellOn(story, filing, "AAA", "Acme Widgets Inc", Companies, close ?? fell);

        Assert.All([StoryRead.Clear, StoryRead.Unclear, StoryRead.Unread, StoryRead.Waits, StoryRead.LetGo, StoryRead.Bad], state => Assert.Equal(3.4, On(own with { State = state })));
        Assert.Equal(3.4, On(own with { State = StoryRead.LetGo, Why = OrderStoryRule.Milder }));
        Assert.Null(On(own with { State = StoryRead.Opinion }));
        Assert.Null(On(own with { State = StoryRead.LetGo, Why = OrderStoryRule.AnotherCompany }));
        Assert.Null(On(own with { Title = "Acme Widgets, Bolt Works and Carbo Steel are falling" }));
        Assert.Null(On(own with { Title = "8-K: a report of its results" }));
        Assert.Equal(3.4, On(own with { Title = "8-K: a report of its results" }, filing: true));
        Assert.Null(On(own, close: fell with { Moved = -2.9 }));
        Assert.Null(On(own, close: fell with { Over = false }));
    }

    // Read on 5 January with its days from 7 December. A fall on news of the 22nd stops it to 7 January. Beside stories bad by their
    // words, the one that stops the buy longest is what its line opens on, and a tie is the words'.
    [Fact]
    public void AnOrdersAnswerTakesTheNewestLargeFallWhereNoStoryBadByItsWordsStopsItAsLong()
    {
        var order = new OrderToRead("GSPC", "Bounce", SetupFamilies.Pullback, "AAA", OrderPickNight, OrderReadDay, OrderReadDay, 50m);

        OrderMorning Answer(params StoryRead[] stories) => OrderMorning.Of(order, new StockRead("AAA", InUtc("2027-01-05T13:31:00Z"), stories));

        StoryRead Fell(int day, string id, double fell, string state = StoryRead.Clear, string title = "Acme Widgets speaks of its year", int hour = 13) =>
            Found(state, FormattableString.Invariant($"2026-12-{day:00}T{hour:00}:00:00Z"), id, title: title) with { Fell = fell };

        StoryRead Bad(int day, string id) => Found(StoryRead.Bad, FormattableString.Invariant($"2026-12-{day:00}T15:00:00Z"), id, "legal");

        static (string, double?)[] Said(IEnumerable<StoryRead> stories) => [.. stories.Select(story => (story.Id, story.Fell))];

        // Alone, one the words let go: held as bad news is, and what the words came to is kept beside it.
        var alone = Answer(Fell(22, "fell", 3.4, StoryRead.LetGo) with { Why = OrderStoryRule.ShortInPart });

        Assert.Equal((OrderMorning.HeldState, OnDay("7 Jan 2027")), (alone.State, alone.BadThrough!.Value));
        Assert.Equal([OrderMorning.BadNewsReason], alone.Reasons);
        Assert.Equal((StoryRead.Bad, 3.4, null), (alone.Bad[0].State, alone.Bad[0].Fell, alone.Bad[0].Why));
        Assert.Equal([("fell", OrderStoryRule.ShortInPart)], alone.LetGo.Select(story => (story.Id, story.Why)));

        // The newest of two falls, not the larger; and of three out on one day, the last whose title says something fell.
        Assert.Equal([("new", 3.4)], Said(Answer(Fell(15, "old", 6), Fell(22, "new", 3.4)).Bad));
        Assert.Equal(
            [("says", 3.2)],
            Said(Answer(Fell(22, "first", 3.2, title: "Acme Widgets shares fall on its results", hour: 12), Fell(22, "says", 3.2, title: "Acme Widgets stock drops", hour: 13), Fell(22, "last", 3.2, hour: 14)).Bad));

        // Beside a story bad by its words: the fall first where it stops the buy longer, and not named where it does not.
        Assert.Equal([("fell", 3.4), ("bad", null)], Said(Answer(Fell(22, "fell", 3.4), Bad(21, "bad")).Bad));
        Assert.Equal([("bad", null)], Said(Answer(Fell(22, "fell", 3.4), Bad(22, "bad")).Bad));
        Assert.Equal([("bad", null)], Said(Answer(Fell(22, "fell", 3.4), Bad(23, "bad")).Bad));

        // One story that is both: bad from its own day where that is the longer, and never listed twice.
        Assert.Equal([("both", null)], Said(Answer(Bad(22, "both") with { Fell = 3.4 }).Bad));

        var told = Answer(Bad(22, "both") with { Fell = 3.4, From = OnDay("16 Dec 2026") });

        Assert.Equal([("both", 3.4)], Said(told.Bad));
        Assert.Equal((OnDay("7 Jan 2027"), null), (told.BadThrough!.Value, told.Bad[0].From));

        // Past its 10 trading days it stops nothing and stands among those past them.
        var past = Answer(Fell(15, "fell", 3.4));

        Assert.Equal(OrderMorning.ClearState, past.State);
        Assert.Equal([("fell", 3.4)], Said(past.Past));

        // Taken for its fall, a story waits for nothing and is no unclear one, while one the model gave no answer to leaves the
        // news unread as before.
        var waits = Answer(Fell(22, "fell", 3.4, StoryRead.Waits) with { Settled = OrderReadDay });

        Assert.Empty(waits.Waiting);
        Assert.Equal([OrderMorning.BadNewsReason], waits.Reasons);
        Assert.Equal(0, Answer(Fell(22, "fell", 3.4, StoryRead.Unclear)).Unclear);
        Assert.Equal([OrderMorning.NotReadReason, OrderMorning.BadNewsReason], Answer(Fell(22, "fell", 3.4, StoryRead.Unread)).Reasons);

        // The picker's row is shown it and never held, and a row keeps the fall.
        Assert.Equal(OrderMorning.ShownState, OrderMorning.Of(order with { Family = null }, new StockRead("AAA", InUtc("2027-01-05T13:31:00Z"), [Fell(22, "fell", 3.4)])).State);
        Assert.Equal(Said(alone.Bad), Said(OrderMorning.FromJson(alone.ToJson()).Bad));
        Assert.DoesNotContain("fell\":", Answer(Bad(22, "bad")).ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void ALineSaysHowFarTheSharesFellOnTheirOwnNewsAndHowLongThatStopsABuy()
    {
        var clear = new OrderMorning(OrderReadDay, OrderPickNight, OnDay("7 Dec 2026"), InUtc("2027-01-05T13:31:40Z"), true) { Results = new NextResults(OnDay("10 Feb 2027")), ResultsIn = 25 };
        var fell = Found(StoryRead.Bad, "2026-12-22T13:00:00Z", title: "Company speaks of its year") with { Fell = 3.42 };
        var bad = Found(StoryRead.Bad, "2026-12-21T15:00:00Z", "s2", "legal", "Company is sued");

        static string Said(OrderMorning morning) => OrderNewsWords.Text(OrderNewsWords.Line(morning));

        Assert.Equal(
            "News read from 7 Dec. Held back by the news until 8 Jan. Its shares fell 3.4 typical days' moves on its own news: \"Company speaks of its year\", finance.yahoo.com, 22 Dec",
            Said(clear with { Bad = [fell] }));
        Assert.Equal(
            "News read from 7 Dec. Held back by the news until 8 Jan. Its shares fell 3.4 typical days' moves on its own news: \"Company speaks of its year\", finance.yahoo.com, 22 Dec. 1 more bad story",
            Said(clear with { Bad = [fell, bad] }));
        Assert.Equal(
            "News read from 7 Dec. Held back by the news until 7 Jan. \"Company is sued\", finance.yahoo.com, 21 Dec",
            Said(clear with { Bad = [bad, fell with { At = InUtc("2026-12-18T13:00:00Z") }] }));
        Assert.Equal(
            "News read from 7 Dec. Its shares fell 3.4 typical days' moves on its own news: \"Company speaks of its year\", finance.yahoo.com, 22 Dec. It stops buys to 7 Jan. It does not stop the AI stock picker",
            Said(clear with { Stops = false, Bad = [fell] }));
        Assert.Equal(
            "News read from 7 Dec. Its shares' fall of 3.4 typical days' moves on its own news of 15 Dec, which stopped buys to 30 Dec: \"Company speaks of its year\", finance.yahoo.com",
            Said(clear with { Past = [fell with { At = InUtc("2026-12-15T13:00:00Z") }] }));

        Assert.Equal("a large fall on its own news, which stops buys to 7 Jan", OrderNewsWords.Briefly(clear with { Bad = [fell] }));
        Assert.Equal("bad company news, which stops buys to 6 Jan", OrderNewsWords.Briefly(clear with { Bad = [bad] }));
    }

    // HEVA has closed at $100.00 since 1 December, trading $1.00 to each side, so a typical day is $2.00. On 30 December, before the
    // open, it opens a plant, which the model calls no bad news. Down $6.00 on that day it is held to 14 January, though it closes at
    // $100.00 again on 4 January; down $5.90 it is not, nor where the title names two more stocks, nor where the story is an
    // analyst's cut.
    [Theory]
    [InlineData("Hevland opens a new plant", "It opened a plant.", "94.00", "held", "bad-news", "News read from 17 Dec. Held back by the news until 15 Jan. Its shares fell 3.0 typical days' moves on its own news: \"Hevland opens a new plant\", example.invalid, 30 Dec. The stock is level since. A fall of 3 typical days' moves or more stops buys for all of its 10 trading days, whatever the price does")]
    [InlineData("Hevland opens a new plant", "It opened a plant.", "94.10", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am")]
    [InlineData("Hevland, Dipford and Broxton shares are falling", "It opened a plant.", "94.00", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am")]
    [InlineData("Hevland loses a fan", "An analyst cut its rating to hold from buy.", "94.00", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am. An analyst cut its rating: \"Hevland loses a fan\", example.invalid, 30 Dec. It stops no buy")]
    public async Task AMorningHoldsABuyWhoseSharesFellFarOnTheirOwnNewsWhateverTheModelAnswered(string title, string words, string close, string state, string reasons, string line)
    {
        using var store = await OrderNewsStore();
        var stories = NewsStories();
        var fellOn = OnDay("30 Dec 2026");

        stories["HEVA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "HEVA"), fellOn, title, words, hour: 12));
        store.Execute(MoveOf("HEVA", OrderNewsDays.Step(fellOn, -1)));

        for (var day = OnDay("1 Dec 2026"); day < OrderReadNight; day = OrderNewsDays.Step(day, 1))
        {
            var (low, closed) = day == fellOn ? ("93.00", close) : ("99.00", "100.00");

            store.Execute(RowOf(
                "bar",
                ("ticker", "HEVA"), ("session_date", Day(day)), ("open", "100.00"), ("high", "101.00"), ("low", low), ("close", closed),
                ("volume", 1000000), ("source", "constructed"), ("observed_at", Day(day) + "T22:00:00Z"), ("raw_close", closed)));
        }

        var run = await ReadTheMorning(NewsReader(store, new CallClock(InNewYork(OrderReadDay, 8, 30)), new StockNews(stories), new RulingModel()), OrderReadDay);
        var read = Of(run, "HEVA");

        Assert.Equal((state, reasons, line), (read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read)));
        Assert.Equal([state + "|" + reasons], Query(store, "SELECT state, reasons FROM order_news WHERE ticker = 'HEVA';"));

        // Run's row says how many of the buys it holds it holds for that alone.
        var said = Assert.Single(Query(store, "SELECT json_extract(detail, '$.said') || '|' || json_extract(detail, '$.largeFalls') FROM run_log WHERE stage = 'order-news' AND json_extract(detail, '$.kind') = '08:30';"));

        Assert.Contains(state == "held" ? "12 would be held" : "11 would be held", said, StringComparison.Ordinal);
        Assert.Contains(state == "held" ? "9 with bad company news, 1 of them a large fall on its own news, 0 with news not settled yet" : "8 with bad company news, 0 with news not settled yet", said, StringComparison.Ordinal);
        Assert.EndsWith(state == "held" ? "|1" : "|0", said, StringComparison.Ordinal);
    }

    // Five of the made-up trades, A and B stopped by their stories' words. With a fall on B's story, on F's, which the model called no
    // bad news, and on H's, whose days are over, two buys are stopped by a fall, one of them by news too, and neither count of the
    // trial moves.
    [Fact]
    public void TheTrialCountsABuyStoppedByAFallApartFromWhatItsWordsCameTo()
    {
        TrialRead Falling(TrialRead read) => read with { Stories = [.. read.Stories.Select(story => story with { Fell = 3.4 })] };

        TrialRead[] fell = [TenReads[0], Falling(TenReads[1]), Falling(TenReads[5]), Falling(TenReads[7]), TenReads[8]];
        TrialRead[] stood = [TenReads[0], TenReads[1], TenReads[5], TenReads[7], TenReads[8]];
        var drawn = TenReads.Select(read => read.Trade.Key).ToHashSet(StringComparer.Ordinal);

        Assert.Equal([false, true, true, false, false], fell.Select(OrderNewsTrial.StoppedByAFall));
        Assert.Equal(OrderNewsTrial.Count(stood, drawn, TenMarks), OrderNewsTrial.Count(fell, drawn, TenMarks));

        var lines = OrderNewsTrialPage.Lines(new TrialReading(2, "the local model", true, OrderReadDay, [.. fell.Select(read => (read, true))], [], null, drawn, TenMarks));

        Assert.Contains("A fall of 3 typical days' moves or more on the company's own news stops 2 buys of the 5, 1 of them stopped by news too. They are in neither count.", lines);
    }
}
