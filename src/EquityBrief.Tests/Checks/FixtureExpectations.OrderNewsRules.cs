using System.Globalization;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Each rule of the read before a buy on its own, worked by hand at its edges: the days it counts by, whose story one is, what a
// text and an answer come to, which filing is read, which orders are listed and what the line says.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public partial class FixtureExpectations
{
    static DateOnly OnDay(string day) => DateOnly.ParseExact(day, "d MMM yyyy", CultureInfo.InvariantCulture);

    static DateTimeOffset InUtc(string at) => DateTimeOffset.Parse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    static StoryRead Found(string state, string at, string id = "s1", string? kind = null, string title = "Company cuts its full-year forecast", string source = "finance.yahoo.com") =>
        new(id, InUtc(at), title, "https://" + source + "/" + id, source, state, kind, null);

    // The exchange is shut on 26 Nov, 25 Dec, 1 Jan and 18 Jan, and each count below passes over at least one of them.
    [Theory]
    [InlineData("21 Dec 2026", "7 Dec 2026")]
    [InlineData("4 Jan 2027", "17 Dec 2026")]
    [InlineData("10 Dec 2026", "25 Nov 2026")]
    public void AStocksNewsIsReadFromTheTenthTradingDayBeforeItsPick(string picked, string from) => Assert.Equal(OnDay(from), OrderNewsDays.From(OnDay(picked)));

    [Theory]
    [InlineData("15 Dec 2026", "30 Dec 2026", "31 Dec 2026")]
    [InlineData("17 Dec 2026", "4 Jan 2027", "5 Jan 2027")]
    [InlineData("18 Dec 2026", "5 Jan 2027", "6 Jan 2027")]
    [InlineData("19 Dec 2026", "5 Jan 2027", "6 Jan 2027")]
    [InlineData("22 Dec 2026", "7 Jan 2027", "8 Jan 2027")]
    [InlineData("29 Dec 2026", "13 Jan 2027", "14 Jan 2027")]
    [InlineData("5 Jan 2027", "20 Jan 2027", "21 Jan 2027")]
    public void ABadStoryStopsTheTenthTradingDayAfterItsOwnDateAndNotTheEleventh(string story, string tenth, string eleventh)
    {
        Assert.Equal(OnDay(tenth), OrderNewsDays.Through(OnDay(story)));
        Assert.True(OrderNewsDays.StopsOn(OnDay(story), OnDay(story)));
        Assert.True(OrderNewsDays.StopsOn(OnDay(story), OnDay(tenth)));
        Assert.False(OrderNewsDays.StopsOn(OnDay(story), OnDay(eleventh)));
        Assert.False(OrderNewsDays.StopsOn(OnDay(story), OnDay(story).AddDays(-1)));
    }

    // From Tue 5 Jan: Tue 12 Jan is the fifth trading day after it and Wed 13 Jan the sixth.
    [Theory]
    [InlineData("5 Jan 2027", 0, true)]
    [InlineData("6 Jan 2027", 1, true)]
    [InlineData("12 Jan 2027", 5, true)]
    [InlineData("13 Jan 2027", 6, false)]
    public void ResultsStopABuyFromTheDayTheyAreDueBackToTheFifthTradingDayBeforeThem(string due, int away, bool stops)
    {
        var morning = OrderMorning.Of(
            new OrderToRead("GSPC", "Bounce", SetupFamilies.Pullback, "AAA", OnDay("21 Dec 2026"), OrderReadDay, OrderReadDay, 50m),
            new StockRead("AAA", InUtc("2027-01-05T13:31:00Z"), []) { Results = new NextResults(OnDay(due)) });

        Assert.Equal(away, OrderNewsDays.To(OrderReadDay, OnDay(due)));
        Assert.Equal((away, stops, stops ? OrderMorning.HeldState : OrderMorning.ClearState), (morning.ResultsIn!.Value, morning.ResultsStop, morning.State));
        Assert.Null(OrderNewsDays.To(OrderReadDay, OrderReadNight));
    }

    // A date the provider states stands before the estimate, one gone by is no next date, and results out before the read pass
    // over the day itself in both.
    [Fact]
    public void TheNextResultsAreTheFirstStatedDateAndTheEstimateOnlyWhereNoneIsStated()
    {
        var (day, tomorrow, march) = (OrderReadDay, OrderReadDay.AddDays(1), OnDay("4 Mar 2027"));

        Assert.Equal(new NextResults(tomorrow), NextResults.Of(day, [march, tomorrow, OrderReadNight], outToday: false, estimated: day));
        Assert.Equal(new NextResults(day), NextResults.Of(day, [tomorrow, day], outToday: false, estimated: null));
        Assert.Equal(new NextResults(tomorrow), NextResults.Of(day, [tomorrow, day], outToday: true, estimated: null));
        Assert.Equal(new NextResults(march, Estimated: true), NextResults.Of(day, [OrderReadNight], outToday: false, estimated: march));
        Assert.Equal(new NextResults(day, Estimated: true), NextResults.Of(day, [], outToday: false, estimated: day));
        Assert.Null(NextResults.Of(day, [day], outToday: true, estimated: day));
        Assert.Null(NextResults.Of(day, [], outToday: false, estimated: OrderReadNight));
        Assert.Null(NextResults.Of(day, [], outToday: false, estimated: null));
    }

    // A stretch read whole moves the first day asked for on to its last day less three; one that starts past the day reached
    // covers nothing before it, so the days between are asked for again.
    [Fact]
    public void AStocksNewsIsAskedForFromTheFirstDayNoReadHasCoveredLessTheDaysAskedAgain()
    {
        var need = OnDay("7 Dec 2026");

        (DateOnly From, DateOnly Through) Read(string from, string through) => (OnDay(from), OnDay(through));

        Assert.Equal(need, OrderNewsDays.AskFrom(need, []));
        Assert.Equal(OnDay("1 Jan 2027"), OrderNewsDays.AskFrom(need, [Read("7 Dec 2026", "4 Jan 2027")]));
        Assert.Equal(OnDay("1 Jan 2027"), OrderNewsDays.AskFrom(need, [Read("12 Dec 2026", "4 Jan 2027"), Read("1 Dec 2026", "15 Dec 2026")]));
        Assert.Equal(OnDay("12 Dec 2026"), OrderNewsDays.AskFrom(need, [Read("7 Dec 2026", "15 Dec 2026"), Read("13 Dec 2026", "4 Jan 2027")]));
        Assert.Equal(need, OrderNewsDays.AskFrom(need, [Read("8 Dec 2026", "4 Jan 2027")]));
        Assert.Equal(need, OrderNewsDays.AskFrom(need, [Read("1 Dec 2026", "9 Dec 2026")]));
        Assert.Equal(OnDay("4 Jan 2027"), OrderNewsDays.AskFrom(need, [Read("7 Dec 2026", "15 Dec 2026"), Read("15 Dec 2026", "4 Jan 2027")], again: 0));
    }

    // A story of 10 pm in New York is that day's, whatever the day at Greenwich.
    [Fact]
    public void AStorysDateIsItsNewYorkDayAndTheReadsHoursAreNewYorks()
    {
        var zone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

        Assert.Equal(OrderReadNight, OrderNewsDays.DayOf(InUtc("2027-01-05T03:00:00Z")));
        Assert.Equal(OrderReadDay, OrderNewsDays.DayOf(InUtc("2027-01-05T05:00:00Z")));
        Assert.Equal(InUtc("2027-01-05T13:30:00Z"), OrderNewsDays.At(OrderReadDay, OrderNewsDays.ReadsFrom, zone));
        Assert.Equal(InUtc("2027-07-06T13:25:00Z"), OrderNewsDays.At(OnDay("6 Jul 2027"), OrderNewsDays.ReadsUntil, zone));
    }

    // Twelve kinds in the order the question lists them, and the analyst's alone stops nothing.
    [Fact]
    public void EveryKindOfBadNewsStopsABuyButAnAnalystsCut()
    {
        Assert.Equal(["results", "forecast", "shares", "legal", "lost", "executive", "accounts", "dividend", "deal", "credit", "analyst", "other"], OrderNewsKinds.All.Select(kind => kind.Key));
        Assert.Equal(["analyst"], OrderNewsKinds.All.Where(kind => !OrderNewsKinds.Stops(kind.Key)).Select(kind => kind.Key));
        Assert.False(OrderNewsKinds.Stops(OrderNewsKinds.None));
        Assert.False(OrderNewsKinds.Stops(null));
    }

    [Theory]
    [InlineData(null, null, null, StoryRead.Unread, StoryRead.Unread)]
    [InlineData("no", "none", null, StoryRead.Clear, StoryRead.Clear)]
    [InlineData("cannot tell", "legal", null, StoryRead.Unclear, StoryRead.Unclear)]
    [InlineData("yes", "legal", "yes", StoryRead.Bad, StoryRead.Bad)]
    [InlineData("yes", "legal", "no", StoryRead.Unclear, StoryRead.Bad)]
    [InlineData("yes", "legal", "cannot tell", StoryRead.Unclear, StoryRead.Bad)]
    [InlineData("yes", "legal", null, StoryRead.Unread, StoryRead.Bad)]
    [InlineData("yes", "analyst", "yes", StoryRead.Opinion, StoryRead.Opinion)]
    [InlineData("yes", "analyst", "no", StoryRead.Unclear, StoryRead.Opinion)]
    public void AStoryIsBadOnlyWhereItsYesHeldAtTheSecondLook(string? answer, string? kind, string? second, string state, string withoutTheSecondLook)
    {
        Assert.Equal(state, StoryRead.StateOf(answer, kind, second));
        Assert.Equal(withoutTheSecondLook, StoryRead.StateOf(answer, kind, second, secondLook: false));
    }

    // Placed on 21 Dec and read at 8:31 am on 5 Jan, so its stories run from 7 Dec: one of 4 Dec is too old and one of 9:00 am that
    // day not out yet. A bad story of 15 Dec stopped it to 30 Dec, and so does one of the 29th that tells again of the 15th's
    // results; those of 18 and 30 Dec still do; one out after the last close waits for the day's own; one code let go stops
    // nothing; and of two the model gave no answer to, the one of 16 Dec could stop nothing by 5 Jan.
    [Fact]
    public void AnOrdersAnswerIsWorkedFromTheStoriesOfItsOwnDaysAndEveryReasonThatHoldsIsKept()
    {
        var order = new OrderToRead("GSPC", "Bounce", SetupFamilies.Pullback, "AAA", OrderPickNight, OrderReadDay, OrderReadDay, 50m);
        var stock = new StockRead(
            "AAA",
            InUtc("2027-01-05T13:31:00Z"),
            [
                Found(StoryRead.Bad, "2026-12-04T15:00:00Z", "old", "legal"),
                Found(StoryRead.Bad, "2026-12-15T15:00:00Z", "past", "legal"),
                Found(StoryRead.Bad, "2026-12-18T15:00:00Z", "last-day", "legal"),
                Found(StoryRead.Bad, "2026-12-30T15:00:00Z", "newest", "legal"),
                Found(StoryRead.Bad, "2027-01-05T14:00:00Z", "after", "legal"),
                Found(StoryRead.Bad, "2026-12-29T18:00:00Z", "told-again", "results") with { From = OnDay("15 Dec 2026") },
                Found(StoryRead.Waits, "2027-01-04T21:30:00Z", "waits", "deal") with { Why = OrderStoryRule.ItsClose, Settled = OrderReadDay },
                Found(StoryRead.LetGo, "2026-12-29T17:00:00Z", "let-go", "legal") with { Why = OrderStoryRule.ToldAgain },
                Found(StoryRead.Opinion, "2026-12-29T15:00:00Z", "cut", "analyst"),
                Found(StoryRead.Unclear, "2026-12-28T15:00:00Z", "unclear"),
                Found(StoryRead.Clear, "2026-12-28T16:00:00Z", "clear"),
                Found(StoryRead.Unread, "2026-12-16T15:00:00Z", "unread-old"),
                Found(StoryRead.Unread, "2026-12-29T16:00:00Z", "unread"),
            ])
        {
            NotRead = ["the calendar gave no answer"],
            ModelCause = "it was busy",
            Results = new NextResults(OnDay("7 Jan 2027")),
            FellWith = FellWith.Index,
        };

        var morning = OrderMorning.Of(order, stock);

        Assert.Equal(OnDay("7 Dec 2026"), morning.From);
        Assert.Equal(["newest", "last-day"], morning.Bad.Select(story => story.Id));
        Assert.Equal(["told-again", "past"], morning.Past.Select(story => story.Id));
        Assert.Equal([("waits", OrderStoryRule.ItsClose)], morning.Waiting.Select(story => (story.Id, story.Why)));
        Assert.Equal([("let-go", OrderStoryRule.ToldAgain)], morning.LetGo.Select(story => (story.Id, story.Why)));
        Assert.Equal(["cut"], morning.Opinions.Select(story => story.Id));
        Assert.Equal(2, morning.Unclear);
        Assert.Equal(["the calendar gave no answer", "the model gave no answer to 1 story: it was busy"], morning.NotRead);
        Assert.Equal([OrderMorning.NotReadReason, OrderMorning.BadNewsReason, OrderMorning.NotSettledReason, OrderMorning.ResultsReason], morning.Reasons);
        Assert.Equal((OrderMorning.HeldState, OnDay("14 Jan 2027"), 2), (morning.State, morning.BadThrough!.Value, morning.ResultsIn!.Value));

        // The picker's order of the same stock carries the same findings and none of them holds it.
        Assert.Equal(OrderMorning.ShownState, OrderMorning.Of(order with { Family = null }, stock).State);

        // As its row keeps it and read back.
        Assert.Equal(morning.ToJson(), OrderMorning.FromJson(morning.ToJson()).ToJson());
        Assert.Equal(morning.Reasons, OrderMorning.FromJson(morning.ToJson()).Reasons);

        // Never reached.
        var unreached = OrderMorning.Unreached(order, stock.At, "not reached by 9:25 am");

        Assert.Equal((OrderMorning.HeldState, OnDay("7 Dec 2026")), (unreached.State, unreached.From));
        Assert.Equal([OrderMorning.NotReadReason], unreached.Reasons);
    }

    static readonly MemberNames Companies = new([("GLW", "Corning Inc"), ("OC", "OWENS CORNING"), ("APA", "APA Corporation"), ("DG", "Dollar General Corporation"), ("DLTR", "Dollar Tree Inc")]);

    // What a story's words settle of whose it is, and where they settle nothing and the model is asked. APA the oil producer shares its
    // ticker and its first word with Australia's APA Group, which only the exchange's mark tells from it; Owens Corning is never
    // Corning, and both in one line are both; a fund is its own and not its maker's; and a title giving the ticker in brackets beside
    // no other is the company's.
    [Theory]
    [InlineData("APA Corp. agrees to sell its Permian acreage", "The oil producer said so on Tuesday.", "APA", "APA Corporation", null)]
    [InlineData("APA Group lifts its dividend", "The pipeline owner said so on Tuesday.", "APA", "APA Corporation", null)]
    [InlineData("Oil prices fall", "Exxon and Chevron fell.", "APA", "APA Corporation", null)]
    [InlineData("Pipeline owner lifts its dividend", "The company (ASX: APA) said so on Tuesday.", "APA", "APA Corporation", WhoseNews.OtherListing)]
    [InlineData("APA.AX hits a high", "Pipelines rose.", "APA", "APA Corporation", WhoseNews.OtherListing)]
    [InlineData("APA.N falls", "Oil fell.", "APA", "APA Corporation", null)]
    [InlineData("APA.US falls", "Oil fell.", "APA", "APA Corporation", null)]
    [InlineData("Oil producer lifts its dividend", "The company (NASDAQ: APA) said so on Tuesday.", "APA", "APA Corporation", null)]
    [InlineData("Which oil stocks fell", "Traders sold $APA and others.", "APA", "APA Corporation", null)]
    [InlineData("Owens Corning lifts its outlook", "The roofing maker said so on Tuesday.", "GLW", "Corning Inc", WhoseNews.LongerName)]
    [InlineData("Owens Corning lifts its outlook", "The roofing maker said so on Tuesday.", "OC", "OWENS CORNING", null)]
    [InlineData("Owens Corning and Corning both rise", "Glass makers rose.", "GLW", "Corning Inc", null)]
    [InlineData("Dollar Tree cuts its forecast", "The discounter said so on Tuesday.", "DG", "Dollar General Corporation", WhoseNews.LongerName)]
    [InlineData("Invesco QQQ ETF (QQQ) falls", "The fund fell.", "IVZ", "Invesco Ltd", WhoseNews.OfAFund)]
    [InlineData("Corning (GLW) falls", "It fell.", "GLW", "Corning Inc", WhoseNews.InTheTitle)]
    [InlineData("Corning (NYSE:GLW) falls", "It fell.", "GLW", "Corning Inc", WhoseNews.InTheTitle)]
    [InlineData("Corning (GLW) and Owens Corning (OC) fall", "They fell.", "GLW", "Corning Inc", null)]
    public void AStorysWordsSettleWhoseItIsOnlyWhereTheyCanAndTheModelIsAskedOfTheRest(string title, string text, string ticker, string company, string? said)
    {
        var settled = WhoseNews.Settled(title, text, ticker, company, Companies);

        Assert.Equal(said, settled?.Said);
        Assert.Equal(said is null ? null : said == WhoseNews.InTheTitle, settled?.Own);
    }

    // What the model answered stands wherever the words settled nothing, and never against them; and before a buy a story it calls only
    // named stays the company's where its title or the very words called bad name it.
    [Fact]
    public void TheModelsAnswerStandsWhereTheWordsSettleNothingAndATitleOrABadSentenceNamingTheCompanyKeepsItsStory()
    {
        Assert.Equal(new Whose(true, WhoseNews.Its), WhoseNews.Of(null, WhoseNews.Its));
        Assert.Equal(new Whose(false, WhoseNews.NamedOnly), WhoseNews.Of(null, WhoseNews.NamedOnly));
        Assert.Equal(new Whose(false, WhoseNews.OtherListing), WhoseNews.Of(new Whose(false, WhoseNews.OtherListing), WhoseNews.Its));

        Whose Before(string answer, string? words, Whose? settled = null, string title = "Glass makers fell on Tuesday") => WhoseNews.BeforeABuy(settled, answer, title, words, "GLW", "Corning Inc", Companies);

        Assert.True(Before(WhoseNews.NamedOnly, "Corning lowered its outlook.").Own);
        Assert.True(Before(WhoseNews.NamedOnly, "Shares of GLW fell on the news.").Own);
        Assert.False(Before(WhoseNews.NamedOnly, "Owens Corning lowered its outlook.").Own);
        Assert.False(Before(WhoseNews.NamedOnly, "The supplier lowered its outlook.").Own);
        Assert.False(Before(WhoseNews.NamedOnly, null).Own);
        Assert.True(Before(WhoseNews.NamedOnly, "Management lowered its outlook.", title: "Marvell and Corning have been highlighted as Bull and Bear of the Day").Own);
        Assert.False(Before(WhoseNews.NamedOnly, "Management lowered its outlook.", title: "Marvell and Owens Corning have been highlighted as Bull and Bear of the Day").Own);
        Assert.False(Before(WhoseNews.NamedOnly, null, title: "If You Invested $1000 in Corning a Decade Ago").Own);
        Assert.False(Before(WhoseNews.Another, "Management lowered its outlook.", title: "Corning lifts its dividend").Own);
        Assert.False(Before(WhoseNews.Another, "Corning lowered its outlook.").Own);
        Assert.False(Before(WhoseNews.Its, "Corning lowered its outlook.", new Whose(false, WhoseNews.OfAFund)).Own);
    }

    // A title alone: "block" is a word before it is Block, NOW is a ticker only outside a line shouted in capitals, and a ticker under
    // another exchange's mark is another company's.
    [Theory]
    [InlineData("Shares change hands in a block trade", "XYZ", "Block, Inc.", false)]
    [InlineData("Block cuts its forecast", "XYZ", "Block, Inc.", true)]
    [InlineData("WHAT TO BUY NOW AS RATES FALL", "NOW", "ServiceNow, Inc.", false)]
    [InlineData("Why NOW fell", "NOW", "ServiceNow, Inc.", true)]
    [InlineData("S&amp;P Global cuts its outlook", "SPGI", "S&P Global Inc.", true)]
    [InlineData("APA.AX hits a high", "APA", "APA Corporation", false)]
    [InlineData("Owens Corning lifts its outlook", "GLW", "Corning Inc", false)]
    [InlineData("Oil prices fall", "APA", "APA Corporation", false)]
    public void ATitleNamesACompanyOnlyWhereItWritesItsNameOrItsTicker(string title, string ticker, string company, bool names) =>
        Assert.Equal(names, WhoseNews.TitleNames(title, ticker, company, Companies));

    // A name is read whole: Ball is in no football, whatever follows it or stands before it.
    [Theory]
    [InlineData("Football season lifts broadcasters", false)]
    [InlineData("A ballot delays the merger", false)]
    [InlineData("Ball lifts its outlook", true)]
    [InlineData("Can makers fall, led by Ball's", true)]
    public void AStoryNamesACompanyOnlyWhereItsNameStandsAsAWholeWord(string title, bool about) =>
        Assert.Equal(about, StoryMatch.IsAbout(title, "The shares moved on Tuesday.", "BALL", "Ball Corporation"));

    // One the feed does not tag with the American listing is not read at all, what the words settle is another's is let go before the
    // tool's test of a source, and what is left is held to that test.
    [Fact]
    public void AStoryIsDroppedByTheFeedsTagThenByItsWordsAndThenByTheToolsTestOfASource()
    {
        string? Dropped(string title, string text, params string[] american) =>
            OrderStories.Dropped(title, text, "https://example.com/news/1", OrderReadNight, "APA", "APA Corporation", Companies, american.Length == 0 ? null : american);

        Assert.Null(Dropped("APA Corp. agrees to sell its Permian acreage", "The oil producer said so on Tuesday."));
        Assert.Null(Dropped("Oil prices fall", "Exxon and Chevron fell."));
        Assert.Equal(Admissibility.PriceForecast, Dropped("APA Corp. stock forecast to 2030", "Where the shares may trade."));
        Assert.Equal(Admissibility.NoText, Dropped("APA Corp. falls", string.Empty));
        Assert.Equal(WhoseNews.OtherListing, Dropped("APA.AX stock forecast to 2030", "Where the shares may trade."));
        Assert.Equal(OrderStories.NotListed, Dropped("APA.AX falls", "It fell.", "XOM"));
        Assert.Null(Dropped("APA Corp. falls", "It fell.", "XOM", "APA"));
    }

    // One story carried again is one story under the first one's date: the same words on any later day, or the same title within a
    // day. A title that stands every day is a new story each second day, and two short texts alike are not one story.
    [Fact]
    public void CopiesOfAStoryAreOneStoryDatedByTheFirstToComeOut()
    {
        var whole = string.Join(' ', Enumerable.Repeat("The company said its orders fell and its costs rose over the quarter.", 4));

        KeptStory Kept(string id, string at, string title, string text, int place = 2) => new(id, InUtc(at), title, text, place);

        var together = OrderStories.Together(
        [
            Kept("copy-of-words", "2026-12-29T15:00:00Z", "A second headline", whole.ToUpperInvariant(), 0),
            Kept("first", "2026-12-22T15:00:00Z", "Orders fall", whole),
            Kept("daily-3", "2026-12-24T15:00:00Z", "Stocks to watch", "On Thursday."),
            Kept("daily-1", "2026-12-22T14:00:00Z", "Stocks to watch", "On Tuesday."),
            Kept("daily-2", "2026-12-23T15:00:00Z", "STOCKS TO WATCH!", "On Wednesday."),
            Kept("short-1", "2026-12-22T16:00:00Z", "One thing", "Read more."),
            Kept("short-2", "2026-12-22T17:00:00Z", "Another thing", "Read more."),
        ]);

        Assert.Equal(["daily-1+daily-2", "first+copy-of-words", "short-1", "short-2", "daily-3"], together.Select(story => string.Join('+', story.All.Select(one => one.Id))));

        // The copy the model has answered already is the one read, under the first one's date and title.
        Assert.Equal(("copy-of-words", "first"), (together[1].Asked.Id, together[1].First.Id));
    }

    // A stop ends a sentence but after an initial or a word written short, a line's end always does, and a figure in square
    // brackets is put in round ones so none reads as a sentence's number.
    [Fact]
    public void ATextIsNumberedAsItWasWrittenAndSentWithTheCompanysNameOut()
    {
        var filer = new ReleaseFiler(["Acme Widgets Inc"], ["ACME"], ["HARLOW JANE"]);
        var text = OrderNewsText.Of(
            "Acme  Widgets cuts its forecast",
            "Acme Widgets Inc. (NYSE: ACME) said that revenue fell 4.5% by Dec. 22. Chief executive Jane Harlow blamed weak orders! Why now? The U.S. market was weak, as note [3] says.\n---\nJohn J. Smith left",
            filer);

        Assert.Equal(
            [
                "Acme Widgets cuts its forecast",
                "Acme Widgets Inc. (NYSE: ACME) said that revenue fell 4.5% by Dec. 22.",
                "Chief executive Jane Harlow blamed weak orders!",
                "Why now?",
                "The U.S. market was weak, as note (3) says.",
                "John J. Smith left",
            ],
            text.Written);
        Assert.Equal(text.Written.Count, text.Sent.Count);
        Assert.True(text.Whole);
        Assert.StartsWith("[0] [company] cuts its forecast\n[1] ", text.Text, StringComparison.Ordinal);
        Assert.All(["Acme", "ACME", "Harlow"], name => Assert.DoesNotContain(name, text.Text, StringComparison.Ordinal));
        Assert.Equal(6, NumberedText.Held(text.Text));
        Assert.Equal(2, NumberedText.Held("[0] a title\n[1] a sentence cut sh"));
        Assert.Equal(0, NumberedText.Held(string.Empty));

        // 19, 15 and 15 characters, each with the line's end after it: 36 hold two of them and 35 one, and the first is always kept.
        NumberedText Within(int most) => OrderNewsText.Of("A title", "One two three four. Five six seven. Eight nine ten.", filer, most);

        Assert.Equal((4, true), (Within(52).Written.Count, Within(52).Whole));
        Assert.Equal((3, false), (Within(51).Written.Count, Within(51).Whole));
        Assert.Equal((3, false), (Within(36).Written.Count, Within(36).Whole));
        Assert.Equal((2, false), (Within(35).Written.Count, Within(35).Whole));
        Assert.Equal((2, false), (Within(5).Written.Count, Within(5).Whole));

        // A story is read to 8,000 characters and a filing to its end: 400 sentences of 21 with the line's end after each hold 380
        // of them within that. The sentences as they were written are the ones it is sent, whether or not its names are out.
        var many = string.Join(' ', Enumerable.Repeat("Acme sells a widget.", 400));

        Assert.Equal((381, false, 401, true), (OrderNewsText.Of("A title", many, filer, filing: false).Written.Count, OrderNewsText.Of("A title", many, filer, filing: false).Whole, OrderNewsText.Of("A title", many, filer, filing: true).Written.Count, OrderNewsText.Of("A title", many, filer, filing: true).Whole));
        Assert.All([false, true], filing => Assert.Equal(OrderNewsText.Of("A title", many, filer, filing).Written, OrderNewsText.Written("A title", many, filing)));

        // A row of 130 five-letter words, 779 characters: cut at the last space by 600, after 100 of them.
        Assert.Equal([599, 179], OrderNewsText.Sentences(string.Join(' ', Enumerable.Repeat("costs", 130))).Select(part => part.Length));
    }

    // Over a text of three sentences, the title among them.
    [Theory]
    [InlineData("""{"sentence":2,"kind":"legal","answer":"yes"}""", "stop", "yes", null)]
    [InlineData("""Here it is: {"sentence":0,"kind":"legal","answer":" YES "} and no more""", "stop", "yes", null)]
    [InlineData("""{"sentence":0,"kind":"none","answer":"no"}""", "stop", "no", null)]
    [InlineData("""{"sentence":9,"kind":"other","answer":"cannot tell"}""", "stop", "cannot tell", null)]
    [InlineData("""{"sentence":1,"kind":"none","answer":"yes"}""", "stop", "cannot tell", OrderNewsQuestion.YesWithNoKind)]
    [InlineData("""{"sentence":3,"kind":"legal","answer":"yes"}""", "stop", "cannot tell", OrderNewsQuestion.NoSuchSentence)]
    [InlineData("""{"sentence":-1,"kind":"legal","answer":"yes"}""", "stop", "cannot tell", OrderNewsQuestion.NoSuchSentence)]
    [InlineData("""{"sentence":1,"kind":"legal","answer":"maybe"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("""{"sentence":1,"kind":"weather","answer":"yes"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("""{"sentence":"1","kind":"legal","answer":"yes"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("""{"kind":"legal","answer":"yes"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("""{"sentence":1,"kind":"legal","answer":"yes"}""", "length", null, OrderNewsQuestion.CutOff)]
    [InlineData("yes", "stop", null, OrderNewsQuestion.NotJson)]
    [InlineData("""{"sentence":1,"kind":}""", "stop", null, OrderNewsQuestion.NotJson)]
    [InlineData("  ", "stop", null, OrderNewsQuestion.Empty)]
    [InlineData(null, null, null, OrderNewsQuestion.Empty)]
    public void AnAnswerCodeCannotReadIsNoneAndAYesThatRestsOnNothingIsOneItCouldNotTell(string? content, string? finish, string? answer, string? cause)
    {
        var read = OrderNewsQuestion.Read(content, finish, 3);

        Assert.Equal((answer, cause), (read.Answer?.Answer, read.Cause));
    }

    [Theory]
    [InlineData("""{"answer":"yes"}""", "stop", "yes", null)]
    [InlineData("""{"answer":"Cannot tell"}""", "stop", "cannot tell", null)]
    [InlineData("""{"answer":"perhaps"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("""{"answer":"yes"}""", "length", null, OrderNewsQuestion.CutOff)]
    [InlineData("", "stop", null, OrderNewsQuestion.Empty)]
    [InlineData("no", "stop", null, OrderNewsQuestion.NotJson)]
    public void TheSecondLooksAnswerIsReadByTheSameRules(string? content, string? finish, string? answer, string? cause) =>
        Assert.Equal((answer, cause), OrderNewsQuestion.ReadSecond(content, finish));

    // The second look is handed the sentence and the title and nothing else, and the title alone where the yes rests on it.
    [Fact]
    public void TheSecondLookIsHandedTheTitleAndTheOneSentenceAlone()
    {
        var text = new NumberedText(["Acme cuts", "Acme fell.", "It rained."], ["[company] cuts", "[company] fell.", "It rained."], true);

        Assert.Equal("Title: [company] cuts\nSentence: [company] fell.", OrderNewsQuestion.SecondText(text, 1));
        Assert.Equal("Title: [company] cuts", OrderNewsQuestion.SecondText(text, 0));
    }

    // Anything that changes what the model is sent or how its answer is read moves the version's hash, and a moved hash is a new
    // version of the question with a pin of its own. Its first two looks have a hash of their own, the first version's still, so
    // what was answered at them under that version stands under this one.
    [Fact]
    public void TheQuestionsVersionStandsForEverythingThatDecidesWhatTheModelIsSent() =>
        Assert.Equal((2, "9b5d0bff17a1", "62666b077cb8"), (OrderNewsQuestion.Version, OrderNewsQuestion.BaseHash[..12], OrderNewsQuestion.Hash[..12]));

    // The SEC's own list of a filer's filings, the newest first: which are read, what each is called and where it leads.
    [Fact]
    public void EachFilingIsReadOrListedByItsFormAndSaidInPlainWords()
    {
        const string Submissions = """
            {"cik":"900001","filings":{"recent":{
              "accessionNumber":["0000900001-26-000005","0000900001-26-000004","0000900001-26-000003","0000900001-26-000002","0000900001-26-000001"],
              "form":["8-K","8-K/A","10-Q","NT 10-Q","8-K"],
              "filingDate":["2026-12-22","2026-12-18","2026-12-16","2026-12-15","2026-12-14"],
              "acceptanceDateTime":["2026-12-22T21:05:00.000Z","2026-12-18T11:00:00.000Z","2026-12-16T12:00:00.000Z","2026-12-15T22:30:00.000Z","2026-12-14T13:00:00.000Z"],
              "items":["2.02,9.01","4.02,5.02,9.01","","","6.66"]}}}
            """;

        var (cik, filings, _) = OrderFilings.Listed(Submissions);

        Assert.Equal("0000900001", cik);
        Assert.Equal(new ListedFiling("0000900001", "0000900001-26-000005", "8-K", OnDay("22 Dec 2026"), InUtc("2026-12-22T21:05:00Z"), []) with { Items = filings[0].Items }, filings[0]);
        Assert.Equal(["2.02", "9.01"], filings[0].Items);
        Assert.Equal([true, true, false, true, true], filings.Select(filing => OrderFilings.IsRead(filing.Form)));
        Assert.Equal([true, false, false, false, false], filings.Select(OrderFilings.AnnouncesResults));
        Assert.Equal(
            [
                "8-K: results",
                "8-K/A: accounts it filed can no longer be relied on, directors or officers leaving or joining, or their pay",
                "10-Q",
                "NT 10-Q: notice that its 10-Q will be filed late",
                "8-K: item 6.66",
            ],
            filings.Select(OrderFilings.TitleOf));
        Assert.Equal("https://www.sec.gov/Archives/edgar/data/900001/000090000126000005/0000900001-26-000005-index.htm", OrderFilings.LinkOf(filings[0]));
        Assert.Equal([true, false, false, false], new[] { "NT 10-K", "4", "424B2", "FWP" }.Select(OrderFilings.IsRead));

        // An 8-K is read with the press release beside it and with no other exhibit, and a late notice alone.
        FiledDocument[] documents = [new(1, "8-K", "8-K", "body.htm"), new(2, "EX-10.1", "AGREEMENT", "ex10.htm"), new(3, "EX-99.1", "PRESS RELEASE", "release.htm"), new(4, "EX-99.2", "SLIDES", "slides.htm")];

        Assert.Equal(["body.htm", "release.htm"], OrderFilings.Read(filings[0], documents).Select(document => document.FileName));
        Assert.Equal(["nt.htm"], OrderFilings.Read(filings[3], [new(1, "NT 10-Q", "NT 10-Q", "nt.htm"), new(2, "EX-99.1", "PRESS RELEASE", "release.htm")]).Select(document => document.FileName));

        // What a reader never sees is no part of its words, and a table's row is one line.
        Assert.Equal(
            "Acme Widgets fell.\nRevenue 10",
            OrderFilings.TextOf("<html><head><title>x</title></head><body><ix:header>hidden</ix:header><p>Acme&nbsp;Widgets fell.</p><table><tr><td>Revenue</td><td>10</td></tr></table></body></html>"));

        // A list with no recent filings, and a filing with no day, are lists that cannot be read and never empty ones.
        Assert.Throws<FormatException>(() => OrderFilings.Listed("""{"cik":"900001"}"""));
        Assert.Throws<FormatException>(() => OrderFilings.Listed(Submissions.Replace("2026-12-22\"", "\"", StringComparison.Ordinal)));
    }

    // A stock down $4 on $100 with a typical day of $3: its sector's fund down 2% of the same days fell half as much as it did.
    [Theory]
    [InlineData(100, 96, 3.0, 50, 49, 200, 200, FellWith.Sector)]
    [InlineData(100, 96, 3.0, 50, 49.5, 200, 195, FellWith.Index)]
    [InlineData(100, 96, 3.0, 50, 49.5, 200, 197, null)]
    [InlineData(100, 97, 3.0, 50, 49, 200, 200, FellWith.Sector)]
    [InlineData(100, 97.5, 3.0, 50, 40, 200, 150, null)]
    [InlineData(100, 104, 3.0, 50, 40, 200, 150, null)]
    [InlineData(100, 96, null, 50, 40, 200, 150, null)]
    public void AStockFellWithItsIndustryOrTheMarketWhereItFellATypicalDayAndTheFundHalfAsMuch(double first, double last, double? move, double sectorFirst, double sectorLast, double indexFirst, double indexLast, string? with)
    {
        Assert.Equal(with, FellWith.Of((first, last), move, (sectorFirst, sectorLast), (indexFirst, indexLast)));
        Assert.Null(FellWith.Of(null, move, (sectorFirst, sectorLast), (indexFirst, indexLast)));
    }

    static PlannedTradeRow WaitingAtFifty(string index, string family, string ticker, DateOnly listed, int window, DateOnly? filledOn = null) =>
        new($"the live {index} {family} rule", index, family, ticker, listed, 1, 55m, null, null, null, 10,
            new PlanOrder("the average", PlanPoints.Average, 50, window, PlanPoints.TypicalStop(2), 46, null, 2, null, [], null, null, 10),
            filledOn, filledOn is null ? null : 50m, false, null, null, null);

    // Read on 5 Jan. An order of 21 Dec waiting 9 trading days has that day as its last, one waiting 8 had the day before. The
    // orders bought at the open come first, then the nearest its price across the indices, then the picker's and its partner's; its
    // paper versions' are not read.
    [Fact]
    public void EveryWaitingOrderOfTheStrategiesIsListedTheOnesBoughtAtTheOpenFirstAndThePickersLast()
    {
        PickerOrder Pick(string ticker) => new(ticker, OrderReadNight, new BuyRange(102, 96), null, null, null);

        var large = new IndexOrders(
            "GSPC",
            "S&P 500",
            [
                WaitingAtFifty("GSPC", SetupFamilies.Pullback, "FAR", OrderPickNight, 9),
                WaitingAtFifty("GSPC", SetupFamilies.Pullback, "GONE", OrderPickNight, 8),
                WaitingAtFifty("GSPC", SetupFamilies.Pullback, "NEAR", OrderPickNight, 10),
                WaitingAtFifty("GSPC", SetupFamilies.Pullback, "OWNED", OrderPickNight, 10, new DateOnly(2026, 12, 30)),
            ],
            [
                new AccountOrders("Quality at a fair price on the S&P 500", true, [], [("BOOK", OrderReadNight, PaperAccount.Waiting)], QualityRule.Name),
                new AccountOrders("Breakout on the S&P 500", false, [], [("OPEN", OrderReadNight, PaperAccount.Waiting), ("OVER", OrderReadNight, "not bought: opened above its range")], BreakoutRule.Name),
            ],
            [],
            new Dictionary<string, decimal>(StringComparer.Ordinal) { ["FAR"] = 55m, ["NEAR"] = 51m, ["GONE"] = 50m, ["OWNED"] = 50m, ["BOOK"] = 100m, ["OPEN"] = 30m, ["PICK"] = 100m, ["PART"] = 100m, ["PAPER"] = 100m })
        {
            Moves = new Dictionary<string, double>(StringComparer.Ordinal) { ["BOOK"] = 2 },
            PickerAccounts =
            [
                new PickerAccountOrders(OrderChanges.Picker + " on the S&P 500", [Pick("PICK")]),
                new PickerAccountOrders(OrderChanges.PartnerWhoOn("S&P 500"), [Pick("PART")]),
                new PickerAccountOrders(OrderChanges.VersionWho(9, "S&P 500"), [Pick("PAPER")]),
                new PickerAccountOrders(OrderChanges.EarlierWho("p1", "S&P 500"), [Pick("PAPER")]),
                new PickerAccountOrders(OrderChanges.FixedFiveWho("p2", "S&P 500"), [Pick("PAPER")]),
            ],
        };

        var mid = new IndexOrders(
            "MID",
            "S&P 400",
            [WaitingAtFifty("MID", DriftRule.Name, "NEXT", OrderPickNight, 20)],
            [],
            [],
            new Dictionary<string, decimal>(StringComparer.Ordinal) { ["NEXT"] = 50.5m });

        var listed = OrdersToRead.Of([large, mid], OrderReadNight, OrderReadDay);

        Assert.Equal(["OPEN", "BOOK", "NEXT", "NEAR", "FAR", "PICK", "PART"], listed.Select(order => order.Ticker));
        Assert.Equal([true, true, true, true, true, false, false], listed.Select(order => order.Stops));

        // Who placed an order says the same, on each index, and a day's news says nothing of one that is not read.
        foreach (var name in new[] { "S&P 500", "S&P 400", "S&P 600" })
        {
            string[] strategies = [.. LoopDecisions.LoopFamilies.Select(family => SetupNames.WhoOf(family, name))];

            Assert.Equal(7, strategies.Length);
            Assert.All(strategies, who => Assert.Equal((true, false), (OrdersToRead.Stopped(who), OrdersToRead.ShownAlone(who))));
            Assert.All(new[] { OrderChanges.Picker + " on the " + name, OrderChanges.PartnerWhoOn(name) }, who => Assert.Equal((false, true), (OrdersToRead.Stopped(who), OrdersToRead.ShownAlone(who))));
            Assert.All(
                new[] { OrderChanges.VersionWho(9, name), OrderChanges.EarlierWho("p1", name), OrderChanges.FixedFiveWho("p2", name) },
                who =>
                {
                    Assert.Equal((false, false), (OrdersToRead.Stopped(who), OrdersToRead.ShownAlone(who)));
                    Assert.Null(new OrderNewsBook(OrderReadDay, true, false, new Dictionary<(string, string, string, DateOnly), OrderDayNews>()).Of("GSPC", who, "PAPER", OrderReadNight));
                });
        }

        // The book's waits at half a typical move over its close for two trading days, and the one for the open has no price.
        Assert.Equal((101m, true, new DateOnly(2027, 1, 6)), (listed[1].Price!.Value, listed[1].Ranged, listed[1].LastDay));
        Assert.Equal((null, false, OrderReadDay), (listed[0].Price, listed[0].Ranged, listed[0].LastDay));
        Assert.Equal((50m, OrderReadDay), (listed[4].Price!.Value, listed[4].LastDay));
    }

    // Every sentence of the line in the operator's own words, each drawn from the finding it stands for.
    [Fact]
    public void EachLineSaysWhatWasFoundAndWhatItStopsInTheOperatorsOwnWords()
    {
        var at = InUtc("2027-01-05T13:31:40Z");
        var clear = new OrderMorning(OrderReadDay, OrderReadNight, OnDay("17 Dec 2026"), at, true) { Results = new NextResults(OnDay("10 Feb 2027")), ResultsIn = 25 };
        var bad = Found(StoryRead.Bad, "2026-12-22T15:00:00Z", kind: "forecast");
        var older = Found(StoryRead.Bad, "2026-12-21T15:00:00Z", "s2", "legal", "Company is sued");
        var cut = Found(StoryRead.Opinion, "2026-12-29T15:00:00Z", "s3", "analyst", "Bank cuts Company to sell", "marketwatch.com");

        static string Said(OrderMorning morning) => OrderNewsWords.Text(OrderNewsWords.Line(morning));

        Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am", Said(clear));
        Assert.Equal(
            "News read from 17 Dec. Held back by the news until 8 Jan. \"Company cuts its full-year forecast\", finance.yahoo.com, 22 Dec",
            Said(clear with { Bad = [bad] }));
        Assert.Equal(
            "News read from 7 Dec. Held back by the news until 8 Jan. \"Company cuts its full-year forecast\", finance.yahoo.com, 22 Dec. 1 more bad story",
            Said(clear with { Listed = OrderPickNight, From = OnDay("7 Dec 2026"), Bad = [bad, older] }));
        Assert.Equal(
            "News read from 7 Dec. Bad company news of 15 Dec, which stopped buys to 30 Dec: \"Company is sued\", finance.yahoo.com",
            Said(clear with { Listed = OrderPickNight, From = OnDay("7 Dec 2026"), Past = [older with { At = InUtc("2026-12-15T15:00:00Z") }] }));

        // One that tells of its company's results counts from their day and says so, while it stops a buy and after.
        Assert.Equal(
            "News read from 17 Dec. Held back by the news until 6 Jan, counted from its results of 18 Dec. \"Company cuts its full-year forecast\", finance.yahoo.com, 22 Dec",
            Said(clear with { Bad = [bad with { From = OnDay("18 Dec 2026") }] }));
        Assert.Equal(
            "News read from 7 Dec. Bad company news of 22 Dec, which stopped buys to 30 Dec, counted from its results of 15 Dec: \"Company cuts its full-year forecast\", finance.yahoo.com",
            Said(clear with { Listed = OrderPickNight, From = OnDay("7 Dec 2026"), Past = [bad with { From = OnDay("15 Dec 2026") }] }));

        // News that would stop it by what is still to come, a close or a filing, and how many more wait.
        var deal = Found(StoryRead.Waits, "2027-01-04T22:00:00Z", "s4", "deal", "Company ends its merger") with { Why = OrderStoryRule.ItsClose, Settled = OrderReadDay };
        var sale = Found(StoryRead.Waits, "2027-01-05T12:00:00Z", "s5", "shares", "Company sells new shares") with { Why = OrderStoryRule.ItsFiling, Settled = OrderSecondDay };

        Assert.Equal(
            "News read from 17 Dec. News not settled yet: \"Company ends its merger\", finance.yahoo.com, 4 Jan, before it was picked. It stops buys until its shares have closed on 5 Jan",
            Said(clear with { Waiting = [deal] }));
        Assert.Equal(
            "News read from 17 Dec. News not settled yet: \"Company sells new shares\", finance.yahoo.com, 5 Jan. It stops buys until its SEC filing is in, to 6 Jan at the latest. 1 more story not settled yet",
            Said(clear with { Waiting = [sale, deal] }));
        Assert.Equal(
            "News read from 17 Dec. News not settled yet: \"Company sells new shares\", finance.yahoo.com, 5 Jan. It stops buys until its SEC filing is in, to 6 Jan at the latest. 2 more stories not settled yet",
            Said(clear with { Waiting = [sale, deal, deal] }));

        Assert.Equal("News read from 17 Dec. Results due on 7 Jan, in 2 trading days", Said(clear with { Results = new NextResults(OnDay("7 Jan 2027")), ResultsIn = 2 }));
        Assert.Equal("News read from 17 Dec. Results due on 6 Jan, in 1 trading day", Said(clear with { Results = new NextResults(OnDay("6 Jan 2027")), ResultsIn = 1 }));
        Assert.Equal("News read from 17 Dec. Results due today, 5 Jan", Said(clear with { Results = new NextResults(OrderReadDay), ResultsIn = 0 }));
        Assert.Equal("News read from 17 Dec. Results expected about 7 Jan, in 2 trading days", Said(clear with { Results = new NextResults(OnDay("7 Jan 2027"), Estimated: true), ResultsIn = 2 }));
        Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am. Fell with its industry or the market, no news of its own", Said(clear with { FellWith = FellWith.Sector }));
        Assert.Equal(
            "News read from 17 Dec. Nothing bad found, read at 8:31 am. An analyst cut its rating: \"Bank cuts Company to sell\", marketwatch.com, 29 Dec. It stops no buy",
            Said(clear with { Opinions = [cut with { Change = AnalystInstruction.RatingCut }] }));

        // One who cut the price he expects is said to have cut that and never the rating, told past a view that cut neither.
        Assert.Equal(
            "News read from 17 Dec. Nothing bad found, read at 8:31 am. An analyst cut its price target: \"Bank expects less of Company\", marketwatch.com, 29 Dec. It stops no buy",
            Said(clear with { Opinions = [cut with { Change = AnalystInstruction.NoChange }, cut with { Title = "Bank expects less of Company", Change = AnalystInstruction.TargetCut }] }));

        // A view that cut nothing, or whose question no answer came to, is told of nowhere, and so is a story whose words said nothing
        // clearly.
        Assert.All(
            new[] { null, AnalystInstruction.NoChange, AnalystInstruction.RatingRaised, AnalystInstruction.TargetRaised },
            change => Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am", Said(clear with { Opinions = [cut with { Change = change }] })));
        Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am", Said(clear with { Unclear = 2 }));
        Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am. No SEC filings on file, so its news alone was read", Said(clear with { Filer = false }));
        Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am. No results date on file", Said(clear with { Results = null, ResultsIn = null }));
        Assert.Equal("News not read, so not bought", Said(clear with { NotRead = ["the news gave no answer"] }));

        // Every reason that holds is said, and on the picker's row that none of them stops it.
        var all = clear with { NotRead = ["the news gave no answer"], Bad = [bad], Waiting = [deal], Results = new NextResults(OnDay("7 Jan 2027")), ResultsIn = 2 };
        const string Others = ". News not settled yet: \"Company ends its merger\", finance.yahoo.com, 4 Jan, before it was picked. It stops buys until its shares have closed on 5 Jan. "
            + "Results due on 7 Jan, in 2 trading days";

        Assert.Equal("News not read, so not bought. Held back by the news until 8 Jan. \"Company cuts its full-year forecast\", finance.yahoo.com, 22 Dec" + Others, Said(all));
        Assert.Equal(
            "News not read. Bad company news: \"Company cuts its full-year forecast\", finance.yahoo.com, 22 Dec, before it was picked. It stops buys to 7 Jan" + Others + ". It does not stop the AI stock picker",
            Said(all with { Stops = false }));
        Assert.Equal("News read from 17 Dec. Nothing bad found, read at 8:31 am", Said(clear with { Stops = false }));

        // The title alone leads to its story, and it is a title still where no address is on file.
        Assert.Equal([new LinePart("\"Company cuts its full-year forecast\"", "https://finance.yahoo.com/s1", true)], OrderNewsWords.Line(clear with { Bad = [bad] }).Where(part => part.Link is not null));
        Assert.Equal([new LinePart("\"Company cuts its full-year forecast\"", null, true)], OrderNewsWords.Line(clear with { Bad = [bad with { Link = null }] }).Where(part => part.Title));
        Assert.Equal("News to be read at 8:30 am on 24 Dec", OrderNewsWords.ToBeRead(OnDay("24 Dec 2026")));
    }
}
