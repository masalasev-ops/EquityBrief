using System.Security.Cryptography;
using System.Text;

using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The third look and what code makes of it, each part worked by hand at its edges: the words it is put in, how its answer is read,
// whose news its words name, the first close after a story, and the rule that decides from them whether a story stops a buy, waits
// for what settles it or is let go.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
// see: Bad company news stops a buy for 10 trading days from the story's own date
public partial class FixtureExpectations
{
    // Each kind's words as the trial's stories were read in them, by the start of their SHA-256 and their length, the sentence named
    // being the seventh. A word changed in one is another question.
    [Theory]
    [InlineData("results", "92881382c4c4", 2189)]
    [InlineData("forecast", "92881382c4c4", 2189)]
    [InlineData("shares", "923182c83e0c", 1399)]
    [InlineData("legal", "af1af3875824", 1504)]
    [InlineData("lost", "5f35b34fb2a7", 1136)]
    [InlineData("executive", "5906f0b76099", 1112)]
    [InlineData("accounts", "734750395465", 1132)]
    [InlineData("dividend", "f923c654b0e2", 1099)]
    [InlineData("deal", "c15562c030b5", 1114)]
    [InlineData("credit", "ccc12cdab322", 1094)]
    [InlineData("other", "ba0facf5d445", 1352)]
    public void EachKindsThirdLookIsPutInTheWordsTheTrialReadIn(string kind, string opens, int length)
    {
        var said = OrderNewsThird.Instruction(kind, 7);

        Assert.Equal((opens, length), (Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(said)))[..12], said.Length));
    }

    // An analyst's cut and a story of none of the kinds stop no buy, so neither is put to it.
    [Fact]
    public void AStoryOfAKindThatStopsNoBuyIsPutToNoThirdLook()
    {
        Assert.Throws<ArgumentException>(() => OrderNewsThird.Instruction(OrderNewsKinds.Analyst, 1));
        Assert.Throws<ArgumentException>(() => OrderNewsThird.Schema(OrderNewsKinds.None));
    }

    [Theory]
    [InlineData("lost", """{"whom":"[company]","when":"recent","claim":"yes"}""", "stop", "[company]|recent|yes", null)]
    [InlineData("lost", """Here: {"whom":" [Company] ","when":"OLD","claim":" Cannot tell "}""", "stop", "[Company]|old|cannot tell", null)]
    [InlineData("forecast", """{"whom":"the bank","earnings":"under","sales":"fell","forecast":"lowered"}""", "stop", "the bank|under|fell|lowered", null)]
    [InlineData("executive", """{"whom":"[company]","goes":"at once"}""", "stop", "[company]|at once", null)]
    [InlineData("lost", """{"whom":"[company]","when":"recent"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("lost", """{"whom":"[company]","when":"recent","claim":"perhaps"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("lost", """{"when":"recent","claim":"yes"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("shares", """{"whom":"[company]","when":"recent","what":"against"}""", "stop", null, OrderNewsQuestion.OutsideTheList)]
    [InlineData("lost", """{"whom":"[company]","when":"recent","claim":"yes"}""", "length", null, OrderNewsQuestion.CutOff)]
    [InlineData("lost", "yes", "stop", null, OrderNewsQuestion.NotJson)]
    [InlineData("lost", "", "stop", null, OrderNewsQuestion.Empty)]
    public void AThirdLooksAnswerHoldsEachFactInAWordOfItsOwnListOrIsNone(string kind, string? content, string? finish, string? said, string? cause)
    {
        var (answer, why) = OrderNewsThird.Read(kind, content, finish);

        Assert.Equal((said, cause), (answer is null ? null : string.Join('|', [answer.Whom, .. answer.Says.Values]), why));

        if (answer is not null)
        {
            var kept = ThirdAnswer.FromJson(answer.ToJson());

            Assert.Equal((answer.Whom, string.Join('|', answer.Says)), (kept.Whom, string.Join('|', kept.Says)));
        }
    }

    // Whom a sentence is about. The text sent has the company's name out, so its own reads [company]; a name it is also known by, a
    // region, a figure or the opening of a phrase is no other company, and a word many companies' names open on stands for this one
    // only where no other word stands beside it.
    [Theory]
    [InlineData("AAA", "Acme Widgets Inc", "[company]", false)]
    [InlineData("AAA", "Acme Widgets Inc", "The company", false)]
    [InlineData("AAA", "Acme Widgets Inc", "", false)]
    [InlineData("AAA", "Acme Widgets Inc", "Volkswagen", true)]
    [InlineData("AAA", "Acme Widgets Inc", "SpaceX", true)]
    [InlineData("AAA", "Acme Widgets Inc", "SpaceX, [company] and Firefly Aerospace", false)]
    [InlineData("AAA", "Acme Widgets Inc", "[ticker] Holdings", true)]
    [InlineData("AAA", "Acme Widgets Inc", "Acme", false)]
    [InlineData("AAA", "Acme Widgets Inc", "AAA", false)]
    [InlineData("AAA", "Acme Widgets Inc", "Europe", false)]
    [InlineData("AAA", "Acme Widgets Inc", "Guidance", false)]
    [InlineData("AAA", "Acme Widgets Inc", "The bank", false)]
    [InlineData("AAA", "Acme Widgets Inc", "Restaurant chains", false)]
    [InlineData("AAA", "Acme Widgets Inc", "European Commission", true)]
    [InlineData("PEP", "PepsiCo, Inc.", "Pepsi", false)]
    [InlineData("PEP", "PepsiCo, Inc.", "Coca-Cola", true)]
    [InlineData("AMP", "American Express Financial", "American Airlines", true)]
    [InlineData("AMP", "American Express Financial", "Express", false)]
    [InlineData("GIS", "General Mills", "General", false)]
    [InlineData("GIS", "General Mills", "General Motors", true)]
    public void AStoryIsAnotherCompanysOnlyWhereItsWordsNameOne(string ticker, string company, string whom, bool anothers) =>
        Assert.Equal(anothers, OrderStoryWhom.IsAnothers(ticker, company, whom, "It said so on Tuesday."));

    // The answer names one company, so a sentence that names the stock's in one list with it is about the stock's too: names joined
    // by and, or, as well as or along with, whatever stands in brackets beside each. A comma alone joins no list, and a name in the
    // possessive is none of it.
    [Theory]
    [InlineData("SpaceX", "SpaceX (SPCX [https://example.invalid/SPCX]), Booz Allen Hamilton (BAH) and Firefly Aerospace (FLY) have been dropped from a contest", false)]
    [InlineData("Firefly Aerospace", "SpaceX, Booz Allen and Firefly Aerospace have been dropped", false)]
    [InlineData("SpaceX (SPCX), Firefly", "SpaceX, Booz Allen or Firefly will be dropped", false)]
    [InlineData("SpaceX", "SpaceX as well as Booz Allen lost it", false)]
    [InlineData("SpaceX", "SpaceX lost it to Booz Allen and Firefly", true)]
    [InlineData("SpaceX", "After a setback at SpaceX, Booz Allen won it", true)]
    [InlineData("SpaceX", "SpaceX and Firefly, Booz Allen's partners, lost it", true)]
    [InlineData("SpaceX", "SpaceX and Firefly Aerospace have been dropped", true)]
    public void ASentenceThatNamesTheStocksCompanyInOneListWithTheOtherIsAboutBoth(string whom, string sentence, bool anothers) =>
        Assert.Equal(anothers, OrderStoryWhom.IsAnothers("BAH", "Booz Allen Hamilton Holding", whom, sentence));

    // ---- the first close after a story ----------------------------------------------

    // Every session from 1 December, closing at $100.00 having traded $1.00 to each side, so a typical day is $2.00; each day named
    // closes as given, and those left out are not stored.
    static StoryBar[] BarsTo(string last, string missing = "", params (string Day, double Close)[] closes)
    {
        var bars = new List<StoryBar>();

        for (var day = OnDay("1 Dec 2026"); day <= OnDay(last); day = OrderNewsDays.Step(day, 1))
        {
            if (missing.Length == 0 || day != OnDay(missing))
            {
                var close = closes.Where(one => OnDay(one.Day) == day).Select(one => one.Close).DefaultIfEmpty(100).Single();

                bars.Add(new StoryBar(day, 101, 99, close));
            }
        }

        return [.. bars];
    }

    // 24 December closes at 1 pm, and the 25th and the weekend after it hold no session. A story out at the very close moves the next,
    // and the first session traded whole since one out at the very open is that day's.
    [Theory]
    [InlineData("2026-12-23T14:30:00Z", "23 Dec 2026", "23 Dec 2026")]
    [InlineData("2026-12-23T14:31:00Z", "23 Dec 2026", "24 Dec 2026")]
    [InlineData("2026-12-23T20:59:00Z", "23 Dec 2026", "24 Dec 2026")]
    [InlineData("2026-12-23T21:00:00Z", "24 Dec 2026", "24 Dec 2026")]
    [InlineData("2026-12-24T17:59:00Z", "24 Dec 2026", "28 Dec 2026")]
    [InlineData("2026-12-24T18:00:00Z", "28 Dec 2026", "28 Dec 2026")]
    [InlineData("2026-12-26T15:00:00Z", "28 Dec 2026", "28 Dec 2026")]
    public void AStorysFirstCloseIsTheFirstToCloseAfterItCameOutAndItsFirstWholeSessionTheFirstToOpen(string at, string first, string whole) =>
        Assert.Equal((OnDay(first), OnDay(whole)), (OrderNewsDays.FirstToClose(InUtc(at)), OrderNewsDays.FirstWhole(InUtc(at))));

    // From the close before it in typical days, the mean of the 14 true ranges before it. 22 December is the 16th session stored, the
    // first with 14 ranges before it that each have a close of the day before; the 21st is one short, and its move is not known.
    [Theory]
    [InlineData("22 Dec 2026", 98.0, -1.0, false, true)]
    [InlineData("22 Dec 2026", 98.1, -0.95, false, false)]
    [InlineData("22 Dec 2026", 102.0, 1.0, true, false)]
    [InlineData("22 Dec 2026", 101.9, 0.95, false, false)]
    [InlineData("21 Dec 2026", 90.0, null, false, false)]
    public void AFallOrARiseCountsFromAWholeTypicalDay(string day, double close, double? moved, bool rose, bool fell)
    {
        var read = FirstClose.Of(BarsTo("30 Dec 2026", closes: (day, close)), InUtc(Day(OnDay(day)) + "T13:00:00Z"), InUtc("2027-01-05T13:31:00Z"));

        Assert.Equal((OnDay(day), true, rose, fell), (read.Session, read.Over, read.Rose, read.Fell));
        Assert.Equal(Rounded(moved), Rounded(read.Moved));
        Assert.Null(read.Whole);

        static double? Rounded(double? days) => days is { } of ? Math.Round(of, 6) : null;
    }

    // A story out at 10 am on the 22nd is settled by the close of the 23rd, the first session traded whole since, moved from the
    // close of the 21st as the 22nd's own close is. A fall on either close is a fall on it, and a rise is read off the first alone.
    [Theory]
    [InlineData(100, 100, 0, 0, false, false)]
    [InlineData(98, 100, -1, 0, false, true)]
    [InlineData(99, 98, -0.5, -1, false, true)]
    [InlineData(99, 98.1, -0.5, -0.95, false, false)]
    [InlineData(101, 102, 0.5, 1, false, false)]
    [InlineData(102, 98, 1, -1, true, true)]
    public void WhatCameOutInsideASessionIsSettledByTheFirstTradedWholeSinceFromTheSameCloseBefore(double own, double whole, double moved, double movedWhole, bool rose, bool fell)
    {
        var bars = BarsTo("30 Dec 2026", closes: [("22 Dec 2026", own), ("23 Dec 2026", whole)]);
        var read = FirstClose.Of(bars, InUtc("2026-12-22T15:00:00Z"), InUtc("2027-01-05T13:31:00Z"));

        Assert.Equal((OnDay("22 Dec 2026"), OnDay("23 Dec 2026"), rose, fell), (read.Session, read.Settles.Session, read.Rose, read.Fell));
        Assert.Equal((moved, movedWhole), (Math.Round(read.Moved!.Value, 6), Math.Round(read.Whole!.Moved!.Value, 6)));

        // Read on the morning of the 23rd, its own day's close is over and the whole session is still to come.
        var next = FirstClose.Of(bars, InUtc("2026-12-22T15:00:00Z"), InUtc("2026-12-23T13:31:00Z"));

        Assert.Equal((true, new FirstClose(OnDay("23 Dec 2026"), false)), (next.Over, next.Settles));
    }

    // A close still to come, by the read's own instant and not by what is stored, and one gone by without being stored: the next one
    // stored stands for it, or the read's own day is waited for where none is.
    [Fact]
    public void ACloseThatIsNotOverOrNotStoredIsWaitedForAndNeverGuessed()
    {
        var bars = BarsTo("30 Dec 2026", closes: ("23 Dec 2026", 98));

        Assert.Equal(new FirstClose(OnDay("23 Dec 2026"), false), FirstClose.Of(bars, InUtc("2026-12-23T13:00:00Z"), InUtc("2026-12-23T16:00:00Z")));
        Assert.Equal(new FirstClose(OnDay("23 Dec 2026"), true, -1), FirstClose.Of(bars, InUtc("2026-12-23T13:00:00Z"), InUtc("2026-12-23T21:00:00Z")));
        Assert.Equal(new FirstClose(OnDay("28 Dec 2026"), false), FirstClose.Of(BarsTo("24 Dec 2026"), InUtc("2026-12-24T19:00:00Z"), InUtc("2026-12-28T13:31:00Z")));

        // The 23rd not stored: the 24th stands for it, two sessions' move on one close.
        var next = FirstClose.Of(BarsTo("30 Dec 2026", missing: "23 Dec 2026", closes: ("24 Dec 2026", 98)), InUtc("2026-12-23T13:00:00Z"), InUtc("2026-12-28T13:31:00Z"));

        Assert.Equal((OnDay("24 Dec 2026"), true, true), (next.Session, next.Over, next.Fell));
        Assert.Equal(new FirstClose(OnDay("28 Dec 2026"), false), FirstClose.Of(BarsTo("22 Dec 2026"), InUtc("2026-12-23T13:00:00Z"), InUtc("2026-12-28T13:31:00Z")));
        Assert.Equal((false, false), (new FirstClose(OrderReadDay, false, 2).Rose, new FirstClose(OrderReadDay, false, -2).Fell));
    }

    // ---- the rule --------------------------------------------------------------------

    // The third look's answer from its facts written "when: recent, claim: yes".
    static ThirdAnswer Facts(string says, string whom = "[company]") =>
        new(whom, says.Split(", ").Select(one => one.Split(": ")).ToDictionary(one => one[0], one => one[1], StringComparer.Ordinal));

    // A news story of AAA's of 22 December that opens on what it tells, its shares having moved so many typical days on it, and whose
    // text says of a forecast it lowered that it did.
    static HeldStory HeldOf(string kind, string says, double? moved = 0) =>
        new("AAA", "Acme Widgets Inc", kind, 1, "It said so on Tuesday.", Filing: false, OnDay("22 Dec 2026"), Facts(says), new FirstClose(OnDay("22 Dec 2026"), true, moved)) { SaysLowered = true };

    [Theory]
    [InlineData("lost", "when: recent, claim: yes", 0, "bad", null)]
    [InlineData("lost", "when: recent, claim: yes", 0.9, "bad", null)]
    [InlineData("lost", "when: recent, claim: yes", 1, "let-go", OrderStoryRule.RoseOnIt)]
    [InlineData("lost", "when: recent, claim: no", -3, "let-go", OrderStoryRule.Milder)]
    [InlineData("lost", "when: recent, claim: cannot tell", -3, "unclear", null)]
    [InlineData("lost", "when: old, claim: yes", -3, "let-go", OrderStoryRule.ToldAgain)]
    [InlineData("lost", "when: not yet, claim: yes", -3, "let-go", OrderStoryRule.NotHappened)]
    [InlineData("accounts", "when: recent, claim: yes", 0, "bad", null)]
    [InlineData("dividend", "when: recent, claim: yes", 0, "bad", null)]
    [InlineData("credit", "when: recent, claim: yes", 0, "bad", null)]
    [InlineData("deal", "when: recent, claim: yes", -0.9, "let-go", OrderStoryRule.NoFall)]
    [InlineData("deal", "when: recent, claim: yes", -1, "bad", null)]
    [InlineData("executive", "goes: at once", -0.9, "let-go", OrderStoryRule.NoFall)]
    [InlineData("executive", "goes: at once", -1, "bad", null)]
    [InlineData("executive", "goes: later", -3, "let-go", OrderStoryRule.StopsNone + ": later")]
    [InlineData("legal", "when: recent, what: against", 0, "bad", null)]
    [InlineData("legal", "when: recent, what: paid", -3, "let-go", OrderStoryRule.StopsNone + ": paid")]
    [InlineData("shares", "when: recent, what: convertible", 0, "bad", null)]
    [InlineData("shares", "when: recent, what: loan", -3, "let-go", OrderStoryRule.StopsNone + ": loan")]
    [InlineData("other", "when: recent, what: inquiry", 0, "bad", null)]
    [InlineData("other", "when: recent, what: harm", -0.9, "let-go", OrderStoryRule.NoFall)]
    [InlineData("other", "when: recent, what: harm", -1, "bad", null)]
    [InlineData("other", "when: recent, what: none", -3, "let-go", OrderStoryRule.StopsNone + ": none")]
    public void EachKindOfStoryStopsABuyOnlyAsItsFactsAndItsFirstCloseSay(string kind, string says, double moved, string state, string? why) =>
        Assert.Equal(new StoryVerdict(state, why), OrderStoryRule.Of(HeldOf(kind, says, moved), OrderReadDay));

    // A forecast of its own lowered stops a buy whatever the shares did; short of what was expected in both its earnings and its sales
    // unless they rose a typical day on it; short in one part only where they fell one; and a fall from an earlier period alone never
    // does.
    [Theory]
    [InlineData("earnings: under, sales: under, forecast: not said", 0, "bad", null)]
    [InlineData("earnings: under, sales: under, forecast: fine", 0.9, "bad", null)]
    [InlineData("earnings: under, sales: under, forecast: not said", 1, "let-go", OrderStoryRule.RoseOnIt)]
    [InlineData("earnings: over, sales: over, forecast: lowered", 0, "bad", null)]
    [InlineData("earnings: over, sales: over, forecast: lowered", 1, "bad", null)]
    [InlineData("earnings: over, sales: over, forecast: lowered", 3.9, "bad", null)]
    [InlineData("earnings: under, sales: over, forecast: not said", -0.9, "let-go", OrderStoryRule.ShortInPart)]
    [InlineData("earnings: under, sales: over, forecast: not said", -1, "bad", null)]
    [InlineData("earnings: fell, sales: under, forecast: not said", -1, "bad", null)]
    [InlineData("earnings: over, sales: over, forecast: under", -0.9, "let-go", OrderStoryRule.ShortInPart)]
    [InlineData("earnings: over, sales: over, forecast: under", -1, "bad", null)]
    [InlineData("earnings: over, sales: fell, forecast: down", -3, "let-go", OrderStoryRule.NothingShort)]
    [InlineData("earnings: fell, sales: fell, forecast: withdrawn", -3, "let-go", OrderStoryRule.NothingShort)]
    public void AShortfallInPartStopsABuyOnlyWhereTheSharesFellOnItAndAWholeOneUnlessTheyRose(string says, double moved, string state, string? why)
    {
        Assert.Equal(new StoryVerdict(state, why), OrderStoryRule.Of(HeldOf(OrderNewsKinds.Results, says, moved), OrderReadDay));
        Assert.Equal(new StoryVerdict(state, why), OrderStoryRule.Of(HeldOf(OrderNewsKinds.Forecast, says, moved), OrderReadDay));
    }

    // Where no sentence of the text says a forecast was lowered, the model's word that one was is a small miss and no more, beside
    // whatever else fell short.
    [Theory]
    [InlineData("earnings: over, sales: over, forecast: lowered", 0, "let-go", OrderStoryRule.NotSaidLowered)]
    [InlineData("earnings: over, sales: over, forecast: lowered", -0.9, "let-go", OrderStoryRule.NotSaidLowered)]
    [InlineData("earnings: over, sales: over, forecast: lowered", -1, "bad", null)]
    [InlineData("earnings: under, sales: over, forecast: lowered", 0, "let-go", OrderStoryRule.NotSaidLowered)]
    [InlineData("earnings: under, sales: under, forecast: lowered", 0, "bad", null)]
    [InlineData("earnings: under, sales: under, forecast: lowered", 1, "let-go", OrderStoryRule.RoseOnIt)]
    [InlineData("earnings: over, sales: over, forecast: fine", -3, "let-go", OrderStoryRule.NothingShort)]
    public void AForecastNoSentenceSaysWasLoweredCountsAsASmallMiss(string says, double moved, string state, string? why) =>
        Assert.Equal(new StoryVerdict(state, why), OrderStoryRule.Of(HeldOf(OrderNewsKinds.Results, says, moved) with { SaysLowered = false }, OrderReadDay));

    // A sentence says so in a word for a forecast and one for its coming down, before it or after, or by setting it against an
    // earlier one with nothing raised in it. Another measure standing right before the forecast's word, its costs or its orders, is
    // what was lowered, unless a figure that counts is named beside it.
    [Theory]
    [InlineData("Acme cuts outlook as orders slow", true)]
    [InlineData("It lowered its full-year sales forecast to $4.1 billion.", true)]
    [InlineData("Full-year revenue guidance was trimmed to between $4.0 and $4.1 billion.", true)]
    [InlineData("It dialed back its margin outlook.", true)]
    [InlineData("We've adjusted our guidance downward for both years, the result of higher provision costs.", true)]
    [InlineData("Its earnings forecast was revised down.", true)]
    [InlineData("It expects growth of about 10%, compared to our prior guidance of 10% to 13%.", true)]
    [InlineData("It sees sales of $4 billion, down from its earlier forecast.", true)]
    [InlineData("It cut its sales and its spending forecasts.", true)]
    [InlineData("It raised its sales outlook from its previous forecast of $4 billion.", false)]
    [InlineData("It kept its sales forecast.", false)]
    [InlineData("It narrowed its sales forecast to between $4.0 and $4.1 billion.", false)]
    [InlineData("It forecasts sales of $4 billion, a fall of 3% on the year.", false)]
    [InlineData("Its sales fell 3% and it expects them to fall again.", false)]
    [InlineData("It now sees 40 to 50 basis points, cutting its operating leverage forecast.", false)]
    [InlineData("It trimmed its full-year device signing target.", false)]
    [InlineData("Net charge off guidance for the year moved lower.", false)]
    [InlineData("An analyst cut the price target to $50.", false)]
    public void ASentenceSaysAForecastWasLoweredOnlyInAWordForItAndOfAFigureThatCounts(string sentence, bool says)
    {
        Assert.Equal(says, LoweredForecast.Says(sentence));
        Assert.Equal(says, LoweredForecast.SaidIn(["Acme reports its quarter", sentence]));
    }

    // A page that prints another site's story ends it on that site's other titles, which tell of other companies.
    [Fact]
    public void TheTitlesOfOtherStoriesAtAPagesFootSayNothingOfThisOne()
    {
        const string Title = "Acme Widgets shares rise on its quarter";

        IReadOnlyList<string> Read(string body) =>
            OrderNewsText.Written(Title, $"{body}\n\nOriginal Article\n\n{Title}\n\nBeta Freight shares fall after cutting guidance on orders\n\nView Comments", filing: false);

        Assert.Contains("Beta Freight shares fall after cutting guidance on orders", Read("Its sales came to $4 billion, short of the $4.1 billion expected."));
        Assert.False(LoweredForecast.SaidIn(Read("Its sales came to $4 billion, short of the $4.1 billion expected.")));
        Assert.True(LoweredForecast.SaidIn(Read("Its sales came to $4 billion. It cut its sales forecast for the year.")));
    }

    // Where too few sessions are stored to say what a typical day is, the shares neither rose nor fell.
    [Fact]
    public void AMoveThatCannotBeWorkedIsNeitherARiseNorAFall()
    {
        Assert.Equal(new StoryVerdict(StoryRead.Bad), OrderStoryRule.Of(HeldOf("lost", "when: recent, claim: yes", null), OrderReadDay));
        Assert.Equal(new StoryVerdict(StoryRead.LetGo, OrderStoryRule.NoFall), OrderStoryRule.Of(HeldOf("deal", "when: recent, claim: yes", null), OrderReadDay));
    }

    // News told past its third sentence is told in passing; a filing is read whole. And whoever it happened to comes first of all.
    [Fact]
    public void AStoryCountsWhereItOpensOnWhatHappenedAndWhereItHappenedToThisCompany()
    {
        var lost = HeldOf("lost", "when: recent, claim: yes");

        StoryVerdict At(int sentence, bool filing) => OrderStoryRule.Of(lost with { Sentence = sentence, Filing = filing }, OrderReadDay);

        Assert.Equal((StoryRead.Bad, StoryRead.LetGo, StoryRead.Bad), (At(3, false).State, At(4, false).State, At(4, true).State));
        Assert.Equal(OrderStoryRule.InPassing, At(4, false).Why);
        Assert.Equal(new StoryVerdict(StoryRead.LetGo, OrderStoryRule.AnotherCompany), OrderStoryRule.Of(lost with { Third = Facts("when: recent, claim: yes", "Volkswagen") }, OrderReadDay));
        Assert.Equal(new StoryVerdict(StoryRead.Bad), OrderStoryRule.Of(lost with { Third = Facts("when: recent, claim: yes", "Volkswagen"), Words = "Volkswagen, Acme Widgets and Skoda lost it on Tuesday." }, OrderReadDay));
        Assert.Equal(new StoryVerdict(StoryRead.LetGo, OrderStoryRule.AnotherCompany), OrderStoryRule.Of(HeldOf(OrderNewsKinds.Forecast, "earnings: under, sales: under, forecast: lowered", -3) with { Third = Facts("earnings: under, sales: under, forecast: lowered", "Volkswagen") }, OrderReadDay));
    }

    // The words themselves name months gone by. Out on 22 December, a sentence of October's tells of what is over by 51 days, and one
    // of November's by 21; May and March read as months only beside a year, and a month with no year is the nearest of its name.
    [Theory]
    [InlineData("22 Dec 2026", "It lost the contract in October.", true)]
    [InlineData("22 Dec 2026", "It lost the contract on October 14, 2026.", true)]
    [InlineData("22 Dec 2026", "It lost the contract in November.", false)]
    [InlineData("26 Dec 2026", "It lost the contract in November.", false)]
    [InlineData("27 Dec 2026", "It lost the contract in November.", true)]
    [InlineData("22 Dec 2026", "It lost in December a contract it won in October.", false)]
    [InlineData("22 Dec 2026", "It may lose the contract it won last March.", false)]
    [InlineData("22 Dec 2026", "It lost the contract in May 2026.", true)]
    [InlineData("22 Dec 2026", "It lost the contract, which ends in January.", false)]
    [InlineData("22 Dec 2026", "It lost the contract, which ends in January 2026.", true)]
    [InlineData("5 Jan 2027", "It lost the contract in October.", true)]
    [InlineData("5 Jan 2027", "It lost the contract in December.", false)]
    public void AStoryWhoseEveryMonthIsWellOverTellsOfItAgain(string on, string words, bool again) =>
        Assert.Equal(
            again ? new StoryVerdict(StoryRead.LetGo, OrderStoryRule.ToldAgain) : new StoryVerdict(StoryRead.Bad),
            OrderStoryRule.Of(HeldOf("lost", "when: recent, claim: yes") with { On = OnDay(on), Words = words }, OrderReadDay));

    // ---- the day a shortfall counts from --------------------------------------------

    // The results a story of 22 December could tell of, out at 10 am unless said, from the days on file with the hour the calendar
    // states and the instants of the filings that announced them, all read on the morning of 5 January. The calendar's hour stands
    // before a filing that followed it the same day or the next, and a filing before the calendar's day that followed; one with no
    // hour stated gives way to any that states one; and two reports more than a trading day apart are never one.
    [Theory]
    [InlineData("22 Dec before", "2026-12-22T15:56:00Z", "15:00", "2026-12-22T13:00:00Z")]
    [InlineData("21 Dec before", "2026-12-22T21:30:00Z", "22:00", "2026-12-21T13:00:00Z")]
    [InlineData("21 Dec after", "2026-12-22T13:00:00Z", "15:00", "2026-12-21T22:00:00Z")]
    [InlineData("22 Dec before", "2026-12-21T22:57:00Z", "15:00", "2026-12-21T22:57:00Z")]
    [InlineData("22 Dec unstated", "2026-12-22T14:40:00Z", "15:00", "2026-12-22T14:40:00Z")]
    [InlineData("22 Dec unstated", "2026-12-22T12:30:00Z", "15:00", "2026-12-22T12:30:00Z")]
    [InlineData("22 Dec unstated, 22 Dec after", "", "22:30", "2026-12-22T22:00:00Z")]
    [InlineData("22 Dec unstated", "", "15:00", "2026-12-22T13:00:00Z")]
    [InlineData("", "2026-12-22T14:40:00Z", "15:00", "2026-12-22T14:40:00Z")]
    [InlineData("18 Dec before", "2026-12-22T14:40:00Z", "15:00", "2026-12-22T14:40:00Z")]
    [InlineData("22 Sep before, 22 Dec after", "", "15:00", "2026-09-22T12:00:00Z")]
    [InlineData("22 Sep before", "2026-12-22T21:05:00Z", "15:00", "2026-09-22T12:00:00Z")]
    [InlineData("22 Dec after", "2026-12-22T21:05:00Z", "21:02", "2026-12-22T21:05:00Z")]
    [InlineData("23 Dec before", "", "23:30", null)]
    [InlineData("", "", "15:00", null)]
    public void ACompanysLastResultsCameOutAtTheEarliestHourStatedOfThem(string days, string filed, string story, string? outAt)
    {
        var known = days.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(one => one.Split(' '))
            .Select(one => (OnDay($"{one[0]} {one[1]} 2026"), one[2] switch { "before" => EventTiming.Before, "after" => EventTiming.After, _ => EventTiming.Unstated }));

        Assert.Equal(
            outAt is null ? null : InUtc(outAt),
            LastResults.OutAt(known, filed.Length == 0 ? [] : [InUtc(filed)], InUtc($"2026-12-22T{story}:00Z"), InUtc("2027-01-05T13:30:00Z")));
    }

    // A read counts only what was out by its own instant.
    [Fact]
    public void ResultsStillToComeAtAReadAreNoLastResults() =>
        Assert.Null(LastResults.OutAt([(OrderReadDay, EventTiming.After)], [InUtc("2027-01-05T21:05:00Z")], InUtc("2027-01-05T21:10:00Z"), InUtc("2027-01-05T13:30:00Z")));

    // A story of 22 December that tells of results of an earlier day, read that morning: its days are the results', whose own close
    // decides. The tenth trading day after the 8th is the 22nd, and after the 7th the 21st, so results of the 7th are told again.
    [Theory]
    [InlineData("10 Dec 2026", "bad", null, "10 Dec 2026")]
    [InlineData("8 Dec 2026", "bad", null, "8 Dec 2026")]
    [InlineData("7 Dec 2026", "let-go", OrderStoryRule.ToldAgain, null)]
    public void AShortfallToldAgainCountsFromTheResultsItTellsOf(string results, string state, string? why, string? from)
    {
        var told = HeldOf(OrderNewsKinds.Results, "earnings: under, sales: under, forecast: not said") with { Sentence = 4, Results = new LastResults(OnDay(results), new FirstClose(OnDay(results), true, -2)) };

        Assert.Equal(new StoryVerdict(state, why, from is null ? null : OnDay(from)), OrderStoryRule.Of(told, OnDay("22 Dec 2026")));

        // Where the shares rose on the results themselves, the story of them stops nothing, whatever they did on its own day.
        if (from is not null)
        {
            Assert.Equal(new StoryVerdict(StoryRead.LetGo, OrderStoryRule.RoseOnIt), OrderStoryRule.Of(told with { Results = told.Results with { Close = new FirstClose(OnDay(results), true, 1) } }, OnDay("22 Dec 2026")));
        }
    }

    // A forecast can be cut between two reports. More than three trading days after the last results, a filing of the company's own
    // counts from its own day, and so does a news story that opens on the cut where the shares fell on it. The 22nd is the third
    // trading day after the 17th and the fourth after the 16th.
    [Theory]
    [InlineData("16 Dec 2026", false, 1, -1, null)]
    [InlineData("16 Dec 2026", false, 1, 0, "16 Dec 2026")]
    [InlineData("16 Dec 2026", false, 4, -1, "16 Dec 2026")]
    [InlineData("16 Dec 2026", true, 9, 0, null)]
    [InlineData("17 Dec 2026", false, 1, -1, "17 Dec 2026")]
    [InlineData("17 Dec 2026", true, 1, -1, "17 Dec 2026")]
    public void AForecastCutBetweenTwoReportsCountsFromItsOwnDay(string results, bool filing, int sentence, double moved, string? from) =>
        Assert.Equal(
            new StoryVerdict(StoryRead.Bad, From: from is null ? null : OnDay(from)),
            OrderStoryRule.Of(
                HeldOf(OrderNewsKinds.Forecast, "earnings: not said, sales: not said, forecast: lowered", moved) with { Filing = filing, Sentence = sentence, Results = new LastResults(OnDay(results), new FirstClose(OnDay(results), true, 0)) },
                OnDay("23 Dec 2026")));

    // ---- what a buy waits for --------------------------------------------------------

    // Out on the morning of 5 January before its first close. One that would stop the buy had its shares fallen waits for that close;
    // one that stops it anyway is bad now; and something else that harmed the business waits for nothing.
    [Theory]
    [InlineData("deal", "when: recent, claim: yes", "waits")]
    [InlineData("executive", "goes: at once", "waits")]
    [InlineData("results", "earnings: under, sales: over, forecast: not said", "waits")]
    [InlineData("results", "earnings: under, sales: under, forecast: not said", "bad")]
    [InlineData("lost", "when: recent, claim: yes", "bad")]
    [InlineData("other", "when: recent, what: harm", "let-go")]
    [InlineData("deal", "when: recent, claim: no", "let-go")]
    public void ABuyWaitsForTheFirstCloseOnlyWhereAFallOnItWouldStopIt(string kind, string says, string state)
    {
        var verdict = OrderStoryRule.Of(HeldOf(kind, says) with { On = OrderReadDay, Close = new FirstClose(OrderReadDay, false) }, OrderReadDay);

        Assert.Equal(state, verdict.State);
        Assert.Equal(state == StoryRead.Waits, verdict.Why == OrderStoryRule.ItsClose && verdict.Settled == OrderReadDay);
    }

    // A small miss of 4 January holds the buy of the 5th until the shares have traded one whole session since: out before that day's
    // open it is settled by its own close, and out inside it by the next one's, whatever its own close did short of a fall. One that
    // fell a typical day by either is bad, and one lowered forecast waits for nothing.
    [Theory]
    [InlineData(false, 0, null, "earnings: under, sales: over, forecast: fine", "let-go")]
    [InlineData(true, 0, null, "earnings: under, sales: over, forecast: fine", "waits")]
    [InlineData(true, 3, null, "earnings: over, sales: under, forecast: fine", "waits")]
    [InlineData(true, -1, null, "earnings: under, sales: over, forecast: fine", "bad")]
    [InlineData(true, 0, 0.0, "earnings: under, sales: over, forecast: fine", "let-go")]
    [InlineData(true, 0, -1.0, "earnings: under, sales: over, forecast: fine", "bad")]
    [InlineData(true, 0, null, "earnings: over, sales: over, forecast: lowered", "bad")]
    public void ASmallMissHoldsABuyUntilTheSharesHaveTradedAWholeSessionSince(bool inside, double own, double? whole, string says, string state)
    {
        var close = new FirstClose(OrderReadNight, true, own) { Whole = inside ? new FirstClose(OrderReadDay, whole is not null, whole) : null };
        var verdict = OrderStoryRule.Of(HeldOf(OrderNewsKinds.Results, says) with { On = OrderReadNight, Close = close }, OrderReadDay);

        Assert.Equal(state, verdict.State);
        Assert.Equal(state == StoryRead.Waits, verdict.Why == OrderStoryRule.ItsClose && verdict.Settled == OrderReadDay);
    }

    // Results told short in one part before their own first close is over keep their own day, and results whose close is over wait
    // for nothing, whatever the story's own close has still to do.
    [Fact]
    public void AShortfallInOnePartWaitsForTheCloseOfTheResultsItCountsFrom()
    {
        var told = HeldOf(OrderNewsKinds.Results, "earnings: under, sales: over, forecast: not said") with { On = OrderReadDay, Sentence = 4, Close = new FirstClose(OrderReadDay, false) };

        Assert.Equal(
            new StoryVerdict(StoryRead.Waits, OrderStoryRule.ItsClose, OrderReadNight, OrderReadDay),
            OrderStoryRule.Of(told with { Results = new LastResults(OrderReadNight, new FirstClose(OrderReadDay, false)) }, OrderReadDay));
        Assert.Equal(
            new StoryVerdict(StoryRead.LetGo, OrderStoryRule.ShortInPart),
            OrderStoryRule.Of(told with { Results = new LastResults(OrderReadNight, new FirstClose(OrderReadNight, true, 0)) }, OrderReadDay));
    }

    // New shares sold for cash take a filing of the company's own: bad beside it, waited for to the first trading day after the
    // story, and let go from the second on.
    [Theory]
    [InlineData(true, "24 Dec 2026", "bad", null, null)]
    [InlineData(false, "22 Dec 2026", "waits", OrderStoryRule.ItsFiling, "23 Dec 2026")]
    [InlineData(false, "23 Dec 2026", "waits", OrderStoryRule.ItsFiling, "23 Dec 2026")]
    [InlineData(false, "24 Dec 2026", "let-go", OrderStoryRule.NoFiling, null)]
    public void ASaleOfSharesStopsABuyBesideItsFilingAndWaitsForItWhileItCanStillCome(bool filed, string day, string state, string? why, string? settled)
    {
        Assert.Equal(
            new StoryVerdict(state, why, Settled: settled is null ? null : OnDay(settled)),
            OrderStoryRule.Of(HeldOf(OrderNewsKinds.Shares, "when: recent, what: cash") with { SaleFiled = filed }, OnDay(day)));

        // The filing is looked for from the tenth trading day before, and a weekend's story from the Monday's.
        Assert.Equal((OnDay("8 Dec 2026"), OnDay("23 Dec 2026")), OrderStoryRule.SaleDays(OnDay("22 Dec 2026")));
        Assert.Equal((OnDay("7 Dec 2026"), OnDay("22 Dec 2026")), OrderStoryRule.SaleDays(OnDay("19 Dec 2026")));
    }

    [Theory]
    [InlineData("424B5", "", true)]
    [InlineData("S-3ASR", "", true)]
    [InlineData("S-1/A", "", true)]
    [InlineData("FWP", "", true)]
    [InlineData("8-K", "3.02,9.01", true)]
    [InlineData("8-K/A", "1.01", true)]
    [InlineData("8-K", "8.01", true)]
    [InlineData("8-K", "2.02,9.01", false)]
    [InlineData("10-Q", "", false)]
    [InlineData("4", "", false)]
    public void ASalesOwnFilingIsAProspectusOrAnEightKOfASaleOrAnAgreement(string form, string items, bool sells) =>
        Assert.Equal(sells, OrderFilings.SellsShares(form, items.Split(',', StringSplitOptions.RemoveEmptyEntries)));
}
