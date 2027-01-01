using System.Globalization;

using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// News that hurts a stock's whole industry, over the constructed store of the read before a buy: five of its stocks are cruise
// lines, read by the four largest companies of that industry beside them, and the market's stories tell of a strike on a port
// before the morning's read. Every order's answer is worked by hand from those stories and from the closes after them.
// see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
public partial class FixtureExpectations
{
    const string CruiseLines = "Cruise Lines";

    const string PortStruck = "Two missiles struck the port of Havana overnight.";

    // The market's news as the provider answers it a day at a time: the stories of the days asked for that are out by now.
    sealed class MarketsNews(IClock clock, params NewsArticle[] stories) : INewsFeed
    {
        public List<(DateOnly From, DateOnly To)> Asked { get; } = [];

        public Func<DateOnly, Exception?> Fails { get; init; } = _ => null;

        public int Requests => Asked.Count;

        public Task<IReadOnlyList<NewsArticle>> ArticlesAsync(DateOnly from, DateOnly to, CancellationToken cancellation = default)
        {
            Asked.Add((from, to));

            return Fails(from) is { } failure
                ? throw failure
                : Task.FromResult<IReadOnlyList<NewsArticle>>([.. stories.Where(story => DateOnly.FromDateTime(story.Published.UtcDateTime) is var on && on >= from && on <= to && story.Published <= clock.UtcNow)]);
        }
    }

    // What each stock last traded at outside the exchange's hours, or a refusal where a test wants one.
    sealed class PricesBeforeTheOpen(params (string Ticker, DateTimeOffset At, decimal Price)[] prices) : IBeforeOpenFeed
    {
        public List<string> Asked { get; } = [];

        public int Requests => Asked.Count;

        public Task<BeforeOpenPrice?> PriceAsync(string ticker, CancellationToken cancellation = default)
        {
            Asked.Add(ticker);

            return prices.FirstOrDefault(one => one.Ticker == ticker) is { Ticker: not null } found
                ? found.Price > 0 ? Task.FromResult<BeforeOpenPrice?>(new(found.At, found.Price)) : throw new ProviderRefusal("the plan does not hold it", transient: false)
                : Task.FromResult<BeforeOpenPrice?>(null);
        }
    }

    // A local model that answers an industry's four looks by the words it is sent and leaves every other question to the one above.
    // A struck port harms a place the industry depends on, a port closed for good is that event made worse, and a new levy is
    // another. A sentence of what went on for weeks states a trend and no event, and one of what may have been is given no answer.
    // A company named Hevland is hurt by none of them.
    sealed class IndustryModel(RulingModel own, Action<ReadingRequest>? before = null) : IReadingModelFeed
    {
        static readonly (string Words, string Kind, string Reach, string Told)[] Events =
        [
            ("struck the port", "war or attack", IndustryQuestion.PlaceOrSupply, IndustryRule.Same),
            ("closed the port for good", "war or attack", IndustryQuestion.PlaceOrSupply, IndustryRule.Worse),
            ("a new levy on every ticket", "tax or tariff", IndustryQuestion.AnIndustry, IndustryRule.Another),
        ];

        public List<ReadingRequest> Asked { get; } = [];

        public int Requests => Asked.Count;

        // What it throws in place of an answer to an industry's look, none where it answers.
        public Func<ReadingRequest, Exception?> Refuses { get; init; } = _ => null;

        public string[] Texts(string instruction) => [.. Asked.Where(request => request.Instruction == instruction).Select(request => request.Text)];

        public Task<bool> PrepareAsync(CancellationToken cancellation = default) => own.PrepareAsync(cancellation);

        public Task ReleaseAsync(bool loadedHere, CancellationToken cancellation = default) => own.ReleaseAsync(loadedHere, cancellation);

        public Task<ReadingReply> AskAsync(ReadingRequest request, CancellationToken cancellation = default)
        {
            if (request.Instruction != IndustryQuestion.EventInstruction && request.Instruction != IndustryQuestion.StatesInstruction
                && request.Instruction != IndustryQuestion.CompanyInstruction && request.Instruction != IndustryQuestion.SinceInstruction)
            {
                return own.AskAsync(request, cancellation);
            }

            Asked.Add(request);
            before?.Invoke(request);

            return Refuses(request) is { } refusal ? throw refusal : Task.FromResult(Answered(
                request.Instruction == IndustryQuestion.EventInstruction ? Happened(request.Text)
                : request.Instruction == IndustryQuestion.StatesInstruction ? States(request.Text)
                : request.Instruction == IndustryQuestion.CompanyInstruction ? Hurt(request.Text)
                : "{\"answer\":\"" + Events.First(one => request.Text[request.Text.IndexOf("The later story", StringComparison.Ordinal)..].Contains(one.Words, StringComparison.Ordinal)).Told + "\"}"));
        }

        static string Happened(string text)
        {
            var said = StoryOf(text).Select((line, at) => (line, at)).FirstOrDefault(one => Events.Any(known => one.line.Contains(known.Words, StringComparison.Ordinal)));

            return text.Contains("in a muddle", StringComparison.Ordinal) ? "I would rather not say."
                : said.line is null ? $"{{\"sentence\":0,\"when\":\"nothing happened\",\"kind\":\"none\",\"reach\":\"{IndustryQuestion.Nobody}\",\"answer\":\"no\"}}"
                : Told(Events.First(known => said.line.Contains(known.Words, StringComparison.Ordinal)), said.at);
        }

        static string Told((string Words, string Kind, string Reach, string Told) known, int sentence) =>
            FormattableString.Invariant($"{{\"sentence\":{sentence},\"when\":\"{IndustryQuestion.SinceTheNewsWasRead}\",\"kind\":\"{known.Kind}\",\"reach\":\"{known.Reach}\",\"answer\":\"yes\"}}");

        static string States(string text) =>
            text.Contains("It may be that", StringComparison.Ordinal) ? "I would rather not say."
            : "{\"states\":\"" + (text.Contains("For weeks", StringComparison.Ordinal) ? IndustryQuestion.States[2] : IndustryQuestion.AnEvent) + "\"}";

        static string Hurt(string text) =>
            text.Contains("Industry: " + CruiseLines, StringComparison.Ordinal) && !text.Contains("Company: Hevland", StringComparison.Ordinal)
                ? "{\"business\":\"cruises\",\"how\":\"a place it depends on\",\"answer\":\"yes\"}"
                : "{\"business\":\"other things\",\"how\":\"not hurt\",\"answer\":\"no\"}";
    }

    // The numbered sentences of what the first look is sent, under the two lines of its times.
    static string[] StoryOf(string text) => text.Split("\n\n")[1].Split('\n');

    // One story of the market's, tagged with the American listings of some stocks.
    static NewsArticle MarketStory(DateTimeOffset at, string title, string words, params string[] american) => new(
        at, title, FormattableString.Invariant($"https://example.invalid/market/{at:yyyyMMdd-HHmm}"), "example.invalid", american, $"It was reported on the day. {words}", american);

    static DateTimeOffset Utc(int month, int day, int hour, int minute) => new(month == 12 ? 2026 : 2027, month, day, hour, minute, 0, TimeSpan.Zero);

    // The strike as it was told at 2:26 am, and as another story told of it two hours after.
    static readonly NewsArticle Strike = MarketStory(Utc(1, 5, 7, 26), "Missiles hit a Caribbean port", PortStruck, "BIGA");

    static readonly NewsArticle StrikeAgain = MarketStory(Utc(1, 5, 9, 30), "Cruise shares slide on the strike", "Shares fell after missiles struck the port of Havana.", "DRIA", "BIGA");

    // The store of the read before a buy with five of its stocks cruise lines and the rest in one other industry, but HEVB, which the
    // provider names no industry for, and the five largest of the cruise lines, worth less one than the next.
    static async Task<TemporaryStore> IndustryStore()
    {
        var store = await OrderNewsStore();
        string[] largest = ["BIGA", "BIGB", "BIGC", "BIGD", "BIGE"];

        store.Execute(string.Join("\n",
        [
            "UPDATE pulled_company SET sub_industry = 'Constructed';",
            "UPDATE pulled_company SET sub_industry = '" + CruiseLines + "' WHERE ticker IN ('DRIA', 'DRIB', 'BROB', 'HEVA', 'PICA');",
            .. largest.Select(ticker => RowOf("pulled_company", ("ticker", ticker), ("sub_industry", CruiseLines), ("pull", "constructed"))),
            .. largest.Select((ticker, at) => RowOf("member_reading", ("index_code", "GSPC"), ("session_date", Day(OrderReadNight)), ("ticker", ticker), ("company_value", (5000 - (1000 * at)).ToString(CultureInfo.InvariantCulture)))),

            // What the smallest was worth on an earlier night, which chooses nothing.
            RowOf("member_reading", ("index_code", "GSPC"), ("session_date", "2026-12-31"), ("ticker", "BIGE"), ("company_value", "9000")),
        ]));

        return store;
    }

    static OrderNewsReader IndustryReader(
        TemporaryStore store, IClock clock, INewsFeed market, IReadingModelFeed model, IBeforeOpenFeed? open = null, Dictionary<string, List<NewsArticle>>? stories = null, IPhoneMessageFeed? phone = null) =>
        new(new StockNews(stories ?? NewsStories(), clock), new FiledArchive(NewsFilings()), new DatedCalendar(NewsResultDates()), model, LabellerSettings(store), clock, store.DatabaseFile, store.Root, (_, _) => Task.CompletedTask, phone, market, open);

    static CallClock ReadsAt(DateOnly day) => new(InNewYork(day, 8, 30));

    // Each order's state and why it buys nothing, and the part of its line that tells of its industry.
    static Dictionary<string, (string State, string Reasons, string Line)> IndustryAnswers(OrderNewsRun run) =>
        run.Orders.ToDictionary(read => read.Order.Ticker, read => (read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read)), StringComparer.Ordinal);

    const string StrikeTold = "Bad industry news: \"Missiles hit a Caribbean port\", example.invalid, 5 Jan";

    const string StrikeHolds = StrikeTold + ". It stops buys today and is read again tomorrow";

    const string BroxtonHeld = "News read from 7 Dec. Held back by the news until 14 Jan. \"Broxton cuts it again\", example.invalid, 29 Dec. " + NoCloseBefore;

    // The morning of the strike with the market's stories in every shape they come in: two of the strike, one of them told again
    // under another title, an ordinary one at the instant the morning before was read, one refused as a source, one a minute before
    // that instant, one of a company outside the largest four, one tagged abroad alone and one that comes out after the read.
    static NewsArticle[] StrikeStories()
    {
        const string Whole = PortStruck + " Ships due there were told to stay out at sea while the harbour was searched and its cranes were made safe. Port agents said no berth would open for some days and that crews had been taken off two of the quays that cruise ships use through the winter months.";

        return
        [
            MarketStory(Utc(1, 4, 13, 29), "A port in the news the morning before", PortStruck, "DRIA"),
            MarketStory(Utc(1, 4, 13, 30), "Cruise lines add two ships", "They said trade was steady.", "DRIA"),
            Strike with { Text = "It was reported on the day. " + Whole },
            MarketStory(Utc(1, 5, 7, 40), "What the missiles did", Whole, "BIGD"),
            MarketStory(Utc(1, 5, 8, 0), "Oceanic (OCN) price prediction 2027 to 2030", PortStruck, "BIGC"),
            MarketStory(Utc(1, 5, 8, 10), "A small line loses a pier", PortStruck, "BIGE"),
            MarketStory(Utc(1, 5, 8, 20), "A story tagged abroad", PortStruck, "DRIA") with { American = [] },
            StrikeAgain,
            MarketStory(Utc(1, 5, 14, 0), "The port after the open", PortStruck, "DRIA"),
        ];
    }

    [Fact]
    public async Task NewsThatHurtsAnIndustryHoldsEachOfItsOrdersForTheDayAndIsReadOnceForAllOfThem()
    {
        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);
        var (market, model) = (new MarketsNews(clock, StrikeStories()), new IndustryModel(new RulingModel()));
        var run = await ReadTheMorning(IndustryReader(store, clock, market, model), OrderReadDay);
        var said = IndustryAnswers(run);

        // The market is asked for the day of the morning before and the day of the read, and for no stock by its name.
        Assert.Equal([(OrderReadNight, OrderReadNight), (OrderReadDay, OrderReadDay)], market.Asked);

        // The two orders of the strategies that were clear are held for the strike, its first telling named; the one held for its own
        // company's news gives both reasons; the picker's is shown and not stopped; and the company it does not hurt is clear.
        Assert.Equal(("held", "bad-industry-news", "News read from 7 Dec. " + StrikeHolds), said["DRIA"]);
        Assert.Equal(("held", "bad-industry-news", "News read from 7 Dec. " + StrikeHolds), said["DRIB"]);
        Assert.Equal(("held", "bad-news,bad-industry-news", BroxtonHeld + ". " + StrikeHolds), said["BROB"]);
        Assert.Equal("shown", said["PICA"].State);
        Assert.EndsWith("It stops buys to 7 Jan. " + NoCloseBefore + ". " + StrikeTold + ". It does not stop the AI stock picker", said["PICA"].Line, StringComparison.Ordinal);

        // Every other order answers as it does with no industry read, one the store holds no industry for saying so.
        const string AloneDecides = ". Its industry's news could not be read, so its company's news alone decides";

        Assert.Equal(
            MorningAnswers.Where(answer => answer.Ticker is not ("DRIA" or "DRIB" or "BROB" or "PICA")).Select(answer => (answer.Ticker, answer.State, answer.Reasons, answer.Line + (answer.Ticker == "HEVB" ? AloneDecides : string.Empty))),
            run.Orders.Where(read => read.Order.Ticker is not ("DRIA" or "DRIB" or "BROB" or "PICA")).Select(read => (read.Order.Ticker, said[read.Order.Ticker].State, said[read.Order.Ticker].Reasons, said[read.Order.Ticker].Line)));

        // Each story once whichever orders it reached, its copy never; each event once a company until one holds it; and what the
        // first look is sent names every sentence, the second the title and the sentence it rests on alone, and the third the
        // company and its industry beside them.
        Assert.Equal(["Cruise lines add two ships", "Missiles hit a Caribbean port", "Cruise shares slide on the strike"], model.Texts(IndustryQuestion.EventInstruction).Select(text => StoryOf(text)[0][4..]));
        Assert.StartsWith(
            "The news was last read at 8:30 AM on Monday 4 January 2027.\nThis story came out at 2:26 AM on Tuesday 5 January 2027.\n\n[0] Missiles hit a Caribbean port\n[1] It was reported on the day.\n[2] " + PortStruck + "\n",
            model.Texts(IndustryQuestion.EventInstruction)[1], StringComparison.Ordinal);
        Assert.Equal(
            ["Title: Missiles hit a Caribbean port\nSentence: " + PortStruck, "Title: Cruise shares slide on the strike\nSentence: Shares fell after missiles struck the port of Havana."],
            model.Texts(IndustryQuestion.StatesInstruction));
        Assert.Equal(
            ["Hevland Corp|Missiles", "Drimoor Corp|Missiles", "Dristone Inc|Missiles", "Broxton Inc|Missiles", "Picton Corp|Missiles", "Hevland Corp|Cruise"],
            model.Texts(IndustryQuestion.CompanyInstruction).Select(text => text.Split("Company: ")[1].Split('\n')[0] + "|" + text["Title: ".Length..].Split(' ')[0]).OrderBy(one => one.EndsWith("|Cruise", StringComparison.Ordinal)).ThenBy(one => Array.IndexOf(["Hevland", "Drimoor", "Dristone", "Broxton", "Picton"], one.Split(' ')[0])));
        Assert.Equal(
            "Title: Missiles hit a Caribbean port\nSentence: " + PortStruck + "\n\nCompany: Drimoor Corp\nIndustry: " + CruiseLines,
            Assert.Single(model.Texts(IndustryQuestion.CompanyInstruction), text => text.Contains("Drimoor", StringComparison.Ordinal)));
        Assert.Empty(model.Texts(IndustryQuestion.SinceInstruction));

        // Each kept once with what became of it, the answers beside them, and the run's own row counting both.
        Assert.Equal(
            ["Cruise lines add two ships|asked||0", "Missiles hit a Caribbean port|asked||0", "What the missiles did|copy||1", "Oceanic (OCN) price prediction 2027 to 2030|dropped|algorithmic price forecast|0", "Cruise shares slide on the strike|asked||0"],
            Query(store, "SELECT title, state, COALESCE(why, ''), copy_of IS NOT NULL FROM industry_story ORDER BY published_at;"));
        Assert.Equal(["company|no|2", "company|yes|4", "event|no|1", "event|yes|2", "states|an event|2"],Query(store, "SELECT look, answer, COUNT(*) FROM industry_story_answer GROUP BY look, answer ORDER BY look, answer;"));
        Assert.Equal(["2|5|11|4"],Query(store, "SELECT json_extract(detail, '$.industries'), json_extract(detail, '$.industryStories'), json_extract(detail, '$.industryLooks'), json_extract(detail, '$.badIndustryNews') FROM run_log WHERE stage = 'order-news' AND json_extract(detail, '$.industries') IS NOT NULL;"));

        // The account may not buy on the day, and which of its held days its industry's news alone made is kept apart.
        var held = (await new PaperReads(store.DatabaseFile).HeldMorningsAsync())!;

        Assert.Equal((true, true), (held.Of("GSPC", "drift", "DRIA").Holds(OrderReadDay), held.Of("GSPC", "drift", "DRIA").ByItsIndustry.Contains(OrderReadDay)));
        Assert.Equal((true, false), (held.Of("MID", "breakout", "BROB").Holds(OrderReadDay), held.Of("MID", "breakout", "BROB").ByItsIndustry.Contains(OrderReadDay)));

        // A read of the same morning made again asks the model nothing it has answered.
        var again = new IndustryModel(new RulingModel());

        clock.Advance(TimeSpan.FromMinutes(1));

        var second = await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, StrikeStories()), again), OrderReadDay);

        Assert.Equal(0, again.Requests);
        Assert.Equal(said.Select(one => (one.Key, one.Value.State, one.Value.Reasons)), IndustryAnswers(second).Select(one => (one.Key, one.Value.State, one.Value.Reasons)));
        Assert.Equal(["5"], Query(store, "SELECT COUNT(*) FROM industry_story;"));
    }

    // A press on any telling of an industry's event is a press on that event for that stock alone: with the strike's second telling
    // and the story of the shares it moved both marked for one cruise line, it is clear, and the other is held by the strike still.
    [Fact]
    public async Task AnIndustryStoryMarkedAsTheWrongStoryHoldsNothingForThatStockAndStillHoldsTheIndustrysOthers()
    {
        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);

        foreach (var (link, title) in new[] { ("20270105-0740", "What the missiles did"), ("20270105-0930", "Cruise shares slide on the strike") })
        {
            Marks(store, "DRIA", StoryKey.Of("https://example.invalid/market/" + link), title, wrong: true, InNewYork(OrderReadDay, 8, 0));
        }

        var said = IndustryAnswers(await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, StrikeStories()), new IndustryModel(new RulingModel())), OrderReadDay));

        Assert.Equal("clear", said["DRIA"].State);
        Assert.Equal(string.Empty, said["DRIA"].Reasons);
        Assert.Equal(("held", "bad-industry-news", "News read from 7 Dec. " + StrikeHolds), said["DRIB"]);
    }

    // A story the first look calls an event holds nothing where the sentence it rests on states none read by itself: it goes to no
    // company, and one the model gives no answer to, asked twice, is said and holds nothing either.
    [Theory]
    [InlineData("For weeks missiles struck the port of Havana.", 1, null)]
    [InlineData("It may be that missiles struck the port of Havana.", 2, "the model gave no answer to 1 story")]
    public async Task AStoryWhoseSentenceStatesNoEventByItselfHoldsNoOrder(string sentence, int asked, string? why)
    {
        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);
        var model = new IndustryModel(new RulingModel());
        var run = await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, MarketStory(Utc(1, 5, 7, 26), "What the port has been through", sentence, "BIGA")), model), OrderReadDay);

        Assert.Equal((1, asked, 0), (model.Texts(IndustryQuestion.EventInstruction).Length, model.Texts(IndustryQuestion.StatesInstruction).Length, model.Texts(IndustryQuestion.CompanyInstruction).Length));
        Assert.Equal(MorningAnswers.Select(answer => (answer.Ticker, answer.State, answer.Reasons)), run.Orders.Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons))));
        Assert.All(["DRIA", "DRIB", "HEVA"], ticker => Assert.Equal(why, Of(run, ticker).Morning.Industry?.NotRead));
    }

    // The morning after the strike: DRIA closed a typical day's move of $2.00 under its last close and has settled, DRIB a cent more
    // and has not, and BROB settled while its own company's news still holds it.
    static void TheDayAfterTheStrike(TemporaryStore store) => NextNight(store, ("DRIA", 54m), ("DRIB", 52.99m));

    static async Task<(TemporaryStore Store, OrderNewsRun Run, IndustryModel Model)> TheMorningAfterTheStrike(params NewsArticle[] since)
    {
        var store = await IndustryStore();
        var first = ReadsAt(OrderReadDay);

        await ReadTheMorning(IndustryReader(store, first, new MarketsNews(first, Strike, StrikeAgain), new IndustryModel(new RulingModel())), OrderReadDay);
        TheDayAfterTheStrike(store);

        var clock = ReadsAt(OrderSecondDay);
        var model = new IndustryModel(new RulingModel());

        return (store, await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, since), model), OrderSecondDay), model);
    }

    static readonly NewsArticle QuietMorning = MarketStory(Utc(1, 6, 8, 0), "A quiet morning at sea", "Nothing was reported.", "BIGA");

    const string AgainFromThe6th = "Can buy again from 6 Jan. The news has not got worse and the stock has settled";

    [Fact]
    public async Task AnOrderBuysAgainOnceItsIndustrysNewsIsNoWorseAndItsStockHasSettledAndNotBefore()
    {
        NewsArticle[] since = [QuietMorning, MarketStory(Utc(1, 6, 9, 0), "The strike a day on", "People still speak of how missiles struck the port.", "BIGA")];
        var (store, run, model) = await TheMorningAfterTheStrike(since);

        using (store)
        {
            var said = IndustryAnswers(run);

            Assert.Equal(("clear", string.Empty, "News read from 7 Dec. " + AgainFromThe6th), said["DRIA"]);
            Assert.Equal(("held", "bad-industry-news", "News read from 7 Dec. " + StrikeHolds), said["DRIB"]);
            Assert.Equal(("held", "bad-news", BroxtonHeld), said["BROB"]);

            // The later story is put beside the strike once an order it hurts, by the title, the sentence and the time of each.
            Assert.Equal(
                "The event known already, told at 2:26 AM on Tuesday 5 January 2027:\nTitle: Missiles hit a Caribbean port\nSentence: " + PortStruck
                + "\n\nThe later story, told at 4:00 AM on Wednesday 6 January 2027:\nTitle: The strike a day on\nSentence: People still speak of how missiles struck the port.",
                Assert.Single(model.Texts(IndustryQuestion.SinceInstruction)));

            // The message names it among those clear again, with the day and why.
            var (clock, phone) = (new CallClock(InNewYork(OrderSecondDay, 8, 40)), new KeptPhone());

            Assert.Equal(0, await OrderNewsVerb.BeforeTheChecksAsync(IndustryReader(store, clock, new MarketsNews(clock, since), model, phone: phone), clock, true, TextWriter.Null, TextWriter.Null));

            var message = Assert.Single(phone.Sent).Text;

            Assert.Contains("- DRIA, Strong earnings on the S&P 500: " + AgainFromThe6th + "\n", message, StringComparison.Ordinal);
            Assert.Contains("- DRIB, Strong earnings on the S&P 400: " + StrikeHolds + "\n", message, StringComparison.Ordinal);

            // An order placed on the evening before, which the strike never kept from buying, says nothing of it.
            var restarted = Of(run, "DRIA").Morning;

            Assert.Equal(new DateOnly(2027, 1, 6), restarted.Industry!.AgainFor(OrderReadNight));
            Assert.Null(restarted.Industry!.AgainFor(OrderSecondDay));
            Assert.Null(OrderNewsWords.Restarted(restarted with { Listed = OrderSecondDay }));
        }
    }

    [Theory]
    [InlineData("The port will not reopen", "The army closed the port for good this morning.")]
    [InlineData("A levy on cruises", "The state put a new levy on every ticket.")]
    public async Task NewsThatMakesTheEventWorseOrTellsOfAnotherHoldsASettledStockAgain(string title, string words)
    {
        var (store, run, _) = await TheMorningAfterTheStrike(QuietMorning, MarketStory(Utc(1, 6, 9, 0), title, words, "BIGA"));

        using (store)
        {
            var said = IndustryAnswers(run);

            Assert.Equal(("held", "bad-industry-news", $"News read from 7 Dec. Bad industry news: \"{title}\", example.invalid, 6 Jan. It stops buys today and is read again tomorrow"), said["DRIA"]);
            Assert.Equal(new DateOnly(2027, 1, 6), OrderNewsDays.DayOf(Of(run, "DRIA").Morning.Industry!.Event!.At));
        }
    }

    // Each way the market's stories cannot be read: no answer, none at all, and an answer that cannot be parsed. An order nothing held
    // is decided by its company's news alone and says so; one held already stays held and says that.
    [Theory]
    [InlineData("no answer")]
    [InlineData("none")]
    [InlineData("unreadable")]
    public async Task AnIndustryWhoseNewsCannotBeReadHoldsNoOrderButOneItHeldAlready(string way)
    {
        MarketsNews Market(CallClock clock) => way == "none"
            ? new MarketsNews(clock)
            : new MarketsNews(clock, QuietMorning) { Fails = _ => way == "no answer" ? new HttpRequestException("down") : new FormatException("not what it answers") };

        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);
        var unread = await ReadTheMorning(IndustryReader(store, clock, Market(clock), new IndustryModel(new RulingModel())), OrderReadDay);

        Assert.Null(unread.Stop);
        Assert.Equal(MorningAnswers.Select(answer => (answer.Ticker, answer.State, answer.Reasons)), unread.Orders.Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons))));
        Assert.All(unread.Orders.Where(read => read.Order.Ticker != "DRIC"), read => Assert.Contains(". Its industry's news could not be read, so its company's news alone decides", SaidOf(read), StringComparison.Ordinal));
        Assert.Equal(
            [way switch { "none" => OrderNewsReader.MarketHeldNone, "unreadable" => OrderNewsReader.MarketNotReadable, _ => OrderNewsReader.MarketNotAnswered }],
            Query(store, "SELECT json_extract(detail, '$.industriesNotRead') FROM run_log WHERE stage = 'order-news' AND json_extract(detail, '$.industries') IS NOT NULL;"));

        using var after = await IndustryStore();
        var first = ReadsAt(OrderReadDay);

        await ReadTheMorning(IndustryReader(after, first, new MarketsNews(first, Strike), new IndustryModel(new RulingModel())), OrderReadDay);
        TheDayAfterTheStrike(after);

        var next = ReadsAt(OrderSecondDay);
        var said = IndustryAnswers(await ReadTheMorning(IndustryReader(after, next, Market(next), new IndustryModel(new RulingModel())), OrderSecondDay));

        Assert.Equal(("held", "bad-industry-news", "News read from 7 Dec. " + StrikeHolds + ". Its industry's news could not be read today, so it stays held"), said["DRIA"]);
        Assert.Equal(("clear", string.Empty), (said["PULC"].State, said["PULC"].Reasons));
    }

    // A morning whose read reached no order, begun past its end or broken before its industries were ready, keeps what the morning
    // before it held, says so and carries it to the next, though the shares have settled by then; and an order nothing held carries
    // nothing.
    [Theory]
    [InlineData("begun past its end")]
    [InlineData("broken while it was made ready")]
    public async Task AMorningThatReachedNoIndustryCarriesWhatTheOneBeforeItHeld(string way)
    {
        using var store = await IndustryStore();
        var first = ReadsAt(OrderReadDay);

        await ReadTheMorning(IndustryReader(store, first, new MarketsNews(first, Strike), new IndustryModel(new RulingModel())), OrderReadDay);
        TheDayAfterTheStrike(store);

        var broken = way != "begun past its end";

        if (broken)
        {
            store.Execute(RowOf("member_reading", ("index_code", "GSPC"), ("session_date", Day(OrderReadDay)), ("ticker", "BIGA"), ("company_value", "none")));
        }

        var clock = new CallClock(broken ? InNewYork(OrderSecondDay, 8, 30) : InNewYork(OrderSecondDay, 9, 26));
        var market = new MarketsNews(clock, QuietMorning);
        var run = await ReadTheMorning(IndustryReader(store, clock, market, new IndustryModel(new RulingModel())), OrderSecondDay);
        var said = Of(run, "DRIA");

        Assert.Equal((broken ? "bad-industry-news" : "not-read,bad-industry-news", true), (string.Join(',', said.Morning.Reasons), said.Morning.Industry!.Holds));
        Assert.Contains(StrikeHolds + ". Its industry's news could not be read today, so it stays held", SaidOf(said), StringComparison.Ordinal);

        // No news of an industry holds an order of the AI stock picker, so the same morning says of one only that it was not read.
        var shown = ButTheMarket(OrderNewsWords.Text(OrderNewsWords.Line(said.Morning with { Stops = false })));

        Assert.Contains(StrikeTold + ". Its industry's news could not be read today", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("stays held", shown, StringComparison.Ordinal);
        Assert.Equal(broken, Of(run, "PULC").Morning.Industry is { Holds: false, NotRead: not null });
        Assert.Empty(market.Asked);
        Assert.Equal(
            [broken ? OrderNewsReader.IndustryBroke + Assert.ThrowsAny<FormatException>(() => Money.FromStorage("none")).Message : OrderNewsReader.TooLate],
            Query(store, $"SELECT json_extract(detail, '$.industriesNotRead') FROM run_log WHERE run_id = '{run.RunId}';"));

        store.Execute($"DELETE FROM member_reading WHERE company_value = 'none';");

        var third = ReadsAt(OrderThirdDay);
        var next = Of(await ReadTheMorning(IndustryReader(store, third, new MarketsNews(third, QuietMorning with { Published = Utc(1, 7, 8, 0) }), new IndustryModel(new RulingModel())), OrderThirdDay), "DRIA");

        Assert.Equal(("Missiles hit a Caribbean port", true), (next.Morning.Industry?.Event?.Title, next.Morning.Industry?.Holds));
    }

    // The industries' part of the read never takes the companies' own: once three quarters of the read's time have gone no story is
    // asked for an industry, two answers that do not come in time end its asking alone, and one it cannot read leaves the rest read.
    [Fact]
    public async Task AnIndustrysReadThatRunsLateOrBreaksLeavesTheCompaniesOwnReadWhole()
    {
        async Task<(OrderNewsRun Run, IndustryModel Model)> Read(Func<CallClock, IndustryModel> model, params NewsArticle[] stories)
        {
            using var store = await IndustryStore();
            var clock = ReadsAt(OrderReadDay);
            var asked = model(clock);

            return (await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, stories), asked), OrderReadDay), asked);
        }

        void SaysAsWithout(OrderNewsRun run, string why, params string[] but)
        {
            Assert.Null(run.Stop);
            Assert.Equal(
                MorningAnswers.Where(answer => !but.Contains(answer.Ticker)).Select(answer => (answer.Ticker, answer.State, answer.Reasons)),
                run.Orders.Where(read => !but.Contains(read.Order.Ticker)).Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons))));
            Assert.All(run.Orders.Where(read => read.Order.Ticker is "DRIA" or "DRIB" or "HEVA" && !but.Contains(read.Order.Ticker)), read => Assert.Equal(why, read.Morning.Industry!.NotRead));
        }

        // The read has from 8:30 to 9:25, three quarters of which end at 9:11:15.
        var (late, lately) = await Read(clock => new IndustryModel(new RulingModel(), _ => clock.Advance(new TimeSpan(0, 41, 15))), QuietMorning with { Published = Utc(1, 5, 1, 0) }, Strike);

        SaysAsWithout(late, OrderNewsReader.IndustryLate);
        Assert.Equal(1, lately.Requests);

        var (justIn, inTime) = await Read(clock => new IndustryModel(new RulingModel(), _ => clock.Advance(clock.UtcNow < InNewYork(OrderReadDay, 9, 0) ? new TimeSpan(0, 41, 14) : TimeSpan.Zero)), QuietMorning with { Published = Utc(1, 5, 1, 0) }, Strike);

        Assert.Equal("held", Of(justIn, "DRIA").Morning.State);
        Assert.True(inTime.Requests > 1);

        var (slow, slowly) = await Read(_ => new IndustryModel(new RulingModel()) { Refuses = _ => new ReadingRefused(ReleaseAnswers.NotAnsweredInTime, "no answer in 300 seconds") }, QuietMorning with { Published = Utc(1, 5, 1, 0) }, Strike, StrikeAgain);

        SaysAsWithout(slow, OrderNewsReader.TimedOut);
        Assert.Equal(OrderNewsReader.TimeoutsAllowed, slowly.Requests);

        // One late answer of an industry's and one of a company's own are not two of either: every other company is read.
        var (oneEach, _) = await Read(
            _ => new IndustryModel(new RulingModel { Refuses = asked => asked == 5 ? new ReadingRefused(ReleaseAnswers.NotAnsweredInTime, "no answer in 300 seconds") : null })
            {
                Refuses = request => request.Text.Contains("A quiet morning", StringComparison.Ordinal) ? new ReadingRefused(ReleaseAnswers.NotAnsweredInTime, "no answer in 300 seconds") : null,
            },
            QuietMorning with { Published = Utc(1, 5, 1, 0) }, Strike);

        Assert.DoesNotContain(oneEach.Orders, read => read.Morning.NotRead.Any(why => why.Contains(OrderNewsReader.TimedOut, StringComparison.Ordinal)));
        Assert.Equal("held", Of(oneEach, "DRIA").Morning.State);

        var (broke, _) = await Read(_ => new IndustryModel(new RulingModel()) { Refuses = _ => new InvalidOperationException("it fell over") }, Strike);

        SaysAsWithout(broke, OrderNewsReader.IndustryBroke + "it fell over");

        // One story it gives no answer to is said, and the strike beside it still holds.
        var (muddled, _) = await Read(_ => new IndustryModel(new RulingModel()), MarketStory(Utc(1, 5, 1, 0), "A report in a muddle", "It said nothing plain.", "BIGA"), Strike);

        Assert.Equal((true, "the model gave no answer to 1 story"), (Of(muddled, "DRIA").Morning.Industry!.Holds, Of(muddled, "DRIA").Morning.Industry!.NotRead));
        Assert.Equal((false, "the model gave no answer to 1 story"), (Of(muddled, "HEVA").Morning.Industry!.Holds, Of(muddled, "HEVA").Morning.Industry!.NotRead));
    }

    // How far a held stock stood from its last close before the open, where the provider states a price of that morning's: DRIA's last
    // close was $56.00. A price of the evening before, a stock with none and a refusal are each no word, and none of them moves an
    // answer. A stock nothing of its industry's holds is never asked for.
    [Fact]
    public async Task AHeldStocksPriceBeforeTheOpenIsSaidBesideTheStoryAndDecidesNothing()
    {
        using var store = await IndustryStore();
        var clock = ReadsAt(OrderReadDay);
        var open = new PricesBeforeTheOpen(("DRIA", InNewYork(OrderReadDay, 8, 15), 54.6m), ("DRIB", InNewYork(OrderReadNight, 19, 0), 50m), ("BROB", InNewYork(OrderReadDay, 8, 15), 0m));
        var run = await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, Strike), new IndustryModel(new RulingModel()), open), OrderReadDay);

        Assert.Equal(["BROB", "DRIA", "DRIB", "PICA"], open.Asked.Order(StringComparer.Ordinal));
        Assert.Equal("News read from 7 Dec. " + StrikeHolds + ". Its shares were 2.5% under their last close at 8:15 am, before the open, which decides nothing", SaidOf(Of(run, "DRIA")));
        Assert.All(["DRIB", "BROB", "PICA"], ticker => Assert.DoesNotContain("before the open", SaidOf(Of(run, ticker)), StringComparison.Ordinal));
        Assert.Equal(["held", "held", "shown"], new[] { "DRIB", "BROB", "PICA" }.Select(ticker => Of(run, ticker).Morning.State));
    }

    // The provider's quote by hand: its price outside the exchange's hours and its instant to the thousandth of a second, and nothing
    // where either is missing, empty or another listing's.
    [Fact]
    public void ThePriceBeforeTheOpenIsReadOffTheProvidersQuoteWithTheInstantItStates()
    {
        const string Quote = """{"meta":{"count":1},"data":{"DRIA.US":{"symbol":"DRIA.US","lastTradePrice":56,"ethPrice":54.6,"ethVolume":1200,"ethTime":1799154900250}},"links":{"next":null}}""";

        Assert.Equal(new BeforeOpenPrice(new DateTimeOffset(2027, 1, 5, 13, 15, 0, 250, TimeSpan.Zero), 54.6m), EodhdBeforeOpenFeed.Parse(Quote, "DRIA"));
        Assert.All(
            new[] { Quote.Replace("54.6", "null", StringComparison.Ordinal), Quote.Replace("54.6", "0", StringComparison.Ordinal), Quote.Replace("1799154900250", "null", StringComparison.Ordinal), Quote.Replace("DRIA.US\":{", "DRIB.US\":{", StringComparison.Ordinal), """{"data":[]}""", "[]" },
            other => Assert.Null(EodhdBeforeOpenFeed.Parse(other, "DRIA")));
    }

    // A check of the day reads its industry's news again for a stock whose price was reached: a strike that came out after the morning's
    // read is said with its time, and one that held it that morning is not lifted by a check that cannot read the news.
    [Fact]
    public async Task AChecksOwnReadOfTheDaySaysAnIndustrysNewsThatCameOutSinceTheMorning()
    {
        using var store = await IndustryStore();
        var reads = new PaperReads(store.DatabaseFile);
        var open = new PricesBeforeTheOpen(("DRIA", InNewYork(OrderReadDay, 9, 20), 54.6m));

        async Task<OrderNewsSaid> At(string slot, DateTimeOffset at, Exception? fails, params NewsArticle[] stories)
        {
            var clock = new CallClock(at);
            var only = slot == OrderNewsReader.Morning ? null : new HashSet<string>(["DRIA"], StringComparer.Ordinal);
            var day = OrderNewsDays.DayOf(at);

            await IndustryReader(store, clock, new MarketsNews(clock, stories) { Fails = _ => fails }, new IndustryModel(new RulingModel()), open).ReadAsync(day, slot, at + TimeSpan.FromMinutes(20), TextWriter.Null, only: only);

            return (await reads.OrderNewsOnAsync(day, at, startSet: true)).Of("GSPC", PlacedBy(NewsOrders.Single(order => order.Ticker == "DRIA")), "DRIA", OrderPickNight)!;
        }

        var strike = Strike with { Published = InNewYork(OrderReadDay, 9, 40) };

        Assert.Equal("clear", (await At(OrderNewsReader.Morning, InNewYork(OrderReadDay, 8, 30), null, QuietMorning with { Published = Utc(1, 5, 1, 0) })).State);

        var since = await At(ReachChecks.Key(new TimeOnly(10, 0)), InNewYork(OrderReadDay, 10, 0), null, QuietMorning with { Published = Utc(1, 5, 1, 0) }, strike);

        Assert.Contains("Bad industry news: \"Missiles hit a Caribbean port\", example.invalid, 5 Jan, came out at 9:40 am", since.Text, StringComparison.Ordinal);

        // What the account may buy that day is the morning's own answer.
        Assert.False((await reads.HeldMorningsAsync())!.Of("GSPC", "drift", "DRIA").Holds(OrderReadDay));

        var kept = await At(ReachChecks.Key(new TimeOnly(15, 0)), InNewYork(OrderReadDay, 15, 0), new HttpRequestException("down"));

        Assert.Contains("Bad industry news: \"Missiles hit a Caribbean port\"", kept.Text, StringComparison.Ordinal);

        // A price before the open is asked for before the open alone.
        Assert.Empty(open.Asked);

        // What a check found at 9:40 am holds the order on the next morning, though no story that morning is given tells of it, and every
        // other order of its industry that hurts, which no check of the day had read for.
        TheDayAfterTheStrike(store);

        var clock = ReadsAt(OrderSecondDay);
        var next = await ReadTheMorning(IndustryReader(store, clock, new MarketsNews(clock, QuietMorning), new IndustryModel(new RulingModel())), OrderSecondDay);

        Assert.Equal(("held", "bad-industry-news"), (Of(next, "DRIA").Morning.State, string.Join(',', Of(next, "DRIA").Morning.Reasons)));
        Assert.Equal((true, strike.Title), (Of(next, "DRIB").Morning.Industry!.Holds, Of(next, "DRIB").Morning.Industry!.Event!.Title));
        Assert.Null(Of(next, "HEVA").Morning.Industry);

        // An event the morning held the order for already is no news of the day's at a check of it.
        var held = (await reads.OrderNewsOnAsync(OrderSecondDay, clock.UtcNow, startSet: true)).Of("GSPC", PlacedBy(NewsOrders.Single(order => order.Ticker == "DRIA")), "DRIA", OrderPickNight)!;

        Assert.Contains("Bad industry news: \"Missiles hit a Caribbean port\", example.invalid, 5 Jan. It stops buys today", held.Text, StringComparison.Ordinal);
        Assert.Equal(held.Text, (await At(ReachChecks.Key(new TimeOnly(10, 0)), InNewYork(OrderSecondDay, 10, 0), null, QuietMorning)).Text);
    }

    // ---- the rule by itself ----------------------------------------------------------

    static StoryRead EventOf(string id, DateTimeOffset at) => new(id, at, "Story " + id, null, "example.invalid", StoryRead.Bad, "war or attack; an industry", "It happened.");

    [Fact]
    public void WhatStartsAHoldWhatKeepsItAndWhatEndsIt()
    {
        var (day, next) = (OrderReadDay, OrderSecondDay);
        var (first, second) = (EventOf("a", Utc(1, 5, 7, 0)), EventOf("b", Utc(1, 5, 8, 0)));
        var held = new IndustryNews(true) { Event = first };
        var again = new IndustryNews(false) { Event = first, Again = day };

        var passed = new IndustryNews(false) { Event = first, Passed = day };

        string Said(IndustryNews? news) => news is null ? "nothing" : string.Join(' ', new[] { news.Holds ? "held" : "free", news.Event?.Id, news.Again is { } on ? Day(on)[5..] : null, news.Passed is { } by ? "passed " + Day(by)[5..] : null, news.NotRead }.OfType<string>());

        (string Case, string Said, IndustryNews? News)[] cases =
        [
            ("nothing found", "nothing", IndustryRule.Of(null, [], null, day, false)),
            ("nothing found and not all read", "free late", IndustryRule.Of(null, [], "late", day, false)),
            ("two stories", "held a", IndustryRule.Of(null, [new(second), new(first)], null, day, true)),
            ("a story with some unread", "held a late", IndustryRule.Of(null, [new(first)], "late", day, false)),
            ("held and not settled", "held a", IndustryRule.Of(held, [], null, next, false)),
            ("held and settled", "free a 01-06", IndustryRule.Of(held, [], null, next, true)),
            ("held, settled and told again", "free a 01-06", IndustryRule.Of(held, [new(second, IndustryRule.Same)], null, next, true)),
            ("held, settled and got worse", "held b", IndustryRule.Of(held, [new(second, IndustryRule.Worse)], null, next, true)),
            ("held, settled and another", "held b", IndustryRule.Of(held, [new(second, IndustryRule.Another)], null, next, true)),
            ("held, settled and not read", "held a late", IndustryRule.Of(held, [], "late", next, true)),
            ("held, settled and told beside nothing", "held a late", IndustryRule.Of(held, [new(second, null)], "late", next, true)),
            ("free again and told again", "free a 01-05", IndustryRule.Of(again, [new(second, IndustryRule.Same)], null, next, false)),
            ("free again and fell since", "free a 01-05", IndustryRule.Of(again, [], null, next, false)),
            ("free again and got worse", "held b", IndustryRule.Of(again, [new(second, IndustryRule.Worse)], null, next, true)),
            ("free again and not read", "free a 01-05 late", IndustryRule.Of(again, [], "late", next, true)),
            ("a story settled from", "free a passed 01-05", IndustryRule.Of(null, [new(first, Settled: true)], null, day, false)),
            ("a story settled from and not all read", "free a passed 01-05 late", IndustryRule.Of(null, [new(first, Settled: true)], "late", day, false)),
            ("one settled from and one not", "held b", IndustryRule.Of(null, [new(first, Settled: true), new(second, IndustryRule.Another)], null, day, false)),
            ("two settled from", "free b passed 01-05", IndustryRule.Of(null, [new(first, Settled: true), new(second, IndustryRule.Worse, Settled: true)], null, day, false)),
            ("held, settled and got worse, which settled too", "free b 01-06 passed 01-06", IndustryRule.Of(held, [new(second, IndustryRule.Worse, Settled: true)], null, next, true)),
            ("held, not settled and another that settled", "held a", IndustryRule.Of(held, [new(second, IndustryRule.Another, Settled: true)], null, next, false)),
            ("passed and told again", "free a passed 01-05", IndustryRule.Of(passed, [new(second, IndustryRule.Same)], null, next, true)),
            ("passed and got worse", "held b", IndustryRule.Of(passed, [new(second, IndustryRule.Worse)], null, next, true)),
            ("passed and got worse, which settled too", "free b passed 01-06", IndustryRule.Of(passed, [new(second, IndustryRule.Worse, Settled: true)], null, next, true)),
            ("free again and another that settled", "free b 01-05 passed 01-06", IndustryRule.Of(again, [new(second, IndustryRule.Another, Settled: true)], null, next, true)),
        ];

        Assert.Equal(cases.Select(one => (one.Case, one.Said)), cases.Select(one => (one.Case, Said(one.News))));

        // No order of the stock's stood from the 6th to the 11th: it is free from the first of those mornings it had settled by.
        Assert.Equal("free a 01-07", Said(IndustryRule.TakenUp(held, day, new DateOnly(2027, 1, 11), morning => morning >= new DateOnly(2027, 1, 7))));
        Assert.Equal("held a", Said(IndustryRule.TakenUp(held, day, new DateOnly(2027, 1, 11), morning => morning >= new DateOnly(2027, 1, 11))));
        Assert.Equal("held a", Said(IndustryRule.TakenUp(held, day, next, _ => true)));
        Assert.Equal("free a 01-05", Said(IndustryRule.TakenUp(again, day, new DateOnly(2027, 1, 11), _ => true)));
        Assert.Null(IndustryRule.TakenUp(null, day, next, _ => true));

        // An order is read again on the next trading day, and on none after its last.
        OrderToRead Order(DateOnly on, DateOnly last) => new("GSPC", "Strong earnings on the S&P 500", "drift", "DRIA", OrderPickNight, on, last, 50);

        Assert.Equal((new DateOnly(2027, 1, 11), "It stops buys today and is read again on 11 Jan"), Again(Order(new(2027, 1, 8), new(2027, 1, 12))));
        Assert.Equal((new DateOnly(2027, 1, 6), "It stops buys today and is read again tomorrow"), Again(Order(day, next)));
        Assert.Equal((null, "It stops buys today, the last day of this order"), Again(Order(day, day)));

        (DateOnly? On, string Words) Again(OrderToRead order)
        {
            var news = held.For(order);
            var line = OrderNewsWords.Text(OrderNewsWords.Line(new OrderMorning(order.Day, order.Listed, OrderNewsDays.From(order.Listed), InNewYork(order.Day, 8, 30), true) { Industry = news }));

            return (news.ReadAgainOn, line[line.IndexOf("It stops", StringComparison.Ordinal)..].Split(". ")[0]);
        }
    }

    // Settled by the morning of 7 January, whose latest session is the 6th: that session was traded whole after the event, and its
    // close stood at most a typical day's move of $2.00 under the close of the 5th, $56.00.
    [Theory]
    [InlineData("2027-01-05T07:26:00Z", 54.00, true)]
    [InlineData("2027-01-05T07:26:00Z", 53.99, false)]
    [InlineData("2027-01-05T07:26:00Z", 60.00, true)]
    [InlineData("2027-01-06T14:29:00Z", 56.00, true)]
    [InlineData("2027-01-06T14:30:00Z", 56.00, true)]
    [InlineData("2027-01-06T14:30:01Z", 56.00, false)]
    [InlineData("2027-01-06T20:00:00Z", 56.00, false)]
    public void AStockHasSettledOnceAWholeSessionSinceTheEventClosedNoMoreThanATypicalMoveLower(string at, double close, bool settled)
    {
        var (latest, before, morning) = (new DateOnly(2027, 1, 6), new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 7));

        bool Settled(double? closed, double? from, double? move) =>
            IndustryRule.Settled(DateTimeOffset.Parse(at, CultureInfo.InvariantCulture), morning, on => on == latest ? closed : on == before ? from : null, on => on == before ? move : null);

        Assert.Equal(settled, Settled(close, 56, 2));
        Assert.Equal([false, false, false], new[] { Settled(null, 56, 2), Settled(close, null, 2), Settled(close, 56, null) });
    }

    // ---- the four looks as they are read -----------------------------------------------

    [Theory]
    [InlineData("""{"sentence":1,"when":"since the news was last read","kind":"war or attack","reach":"an industry","answer":"yes"}""", "yes")]
    [InlineData("""{"sentence":0,"when":"since the news was last read","kind":"law or rule","reach":"a place or a supply","answer":"yes"}""", "yes")]
    [InlineData("""{"sentence":1,"when":"earlier","kind":"war or attack","reach":"an industry","answer":"yes"}""", "cannot tell")]
    [InlineData("""{"sentence":1,"when":"it may happen","kind":"law or rule","reach":"an industry","answer":"yes"}""", "cannot tell")]
    [InlineData("""{"sentence":1,"when":"since the news was last read","kind":"war or attack","reach":"the whole market","answer":"yes"}""", "cannot tell")]
    [InlineData("""{"sentence":1,"when":"since the news was last read","kind":"war or attack","reach":"one company","answer":"yes"}""", "cannot tell")]
    [InlineData("""{"sentence":1,"when":"since the news was last read","kind":"none","reach":"an industry","answer":"yes"}""", "cannot tell")]
    [InlineData("""{"sentence":2,"when":"since the news was last read","kind":"war or attack","reach":"an industry","answer":"yes"}""", "cannot tell")]
    [InlineData("""{"sentence":7,"when":"nothing happened","kind":"none","reach":"nobody","answer":"no"}""", "no")]
    [InlineData("""{"sentence":1,"when":"since the news was last read","kind":"a guess","reach":"an industry","answer":"yes"}""", null)]
    [InlineData("""{"sentence":1,"when":"lately","kind":"war or attack","reach":"an industry","answer":"yes"}""", null)]
    [InlineData("""{"sentence":1,"when":"since the news was last read","kind":"war or attack","reach":"an industry","answer":"maybe"}""", null)]
    [InlineData("""{"when":"since the news was last read","kind":"war or attack","reach":"an industry","answer":"yes"}""", null)]
    [InlineData("I would rather not say.", null)]
    public void AYesOfAStoryCountsOnlyWhereItsEventHasJustHappenedToAnIndustryAndStandsInASentenceTheStoryHolds(string content, string? answer)
    {
        var (read, cause) = IndustryQuestion.ReadEvent(content, "stop", 2);

        Assert.Equal((answer, answer is null), (read?.Answer, cause is not null));
    }

    [Fact]
    public void TheLooksAtASentenceAtACompanyAndAtALaterStoryAreReadByTheirOwnListsAndEachWordingHasItsOwnHash()
    {
        Assert.Equal(IndustryQuestion.States, IndustryQuestion.States.Select(states => IndustryQuestion.ReadStates("{\"states\":\"" + states + "\"}", "stop").Answer));
        Assert.All(new[] { """{"states":"yes"}""", """{"answer":"an event"}""", "I would rather not say." }, content => Assert.Equal((true, false), (IndustryQuestion.ReadStates(content, "stop").Answer is null, IndustryQuestion.ReadStates(content, "stop").Cause is null)));
        Assert.Equal(("yes", "its industry", null), IndustryQuestion.ReadCompany("""{"business":"cruises","how":"its industry","answer":"yes"}""", "stop"));
        Assert.Equal(["yes", "yes", "yes", "cannot tell", "cannot tell"], IndustryQuestion.Harms.Select(how => IndustryQuestion.ReadCompany("{\"how\":\"" + how + "\",\"answer\":\"yes\"}", "stop").Answer));
        Assert.NotNull(IndustryQuestion.ReadCompany("""{"how":"its shares","answer":"yes"}""", "stop").Cause);
        Assert.Equal(IndustryRule.Told, IndustryRule.Told.Select(told => IndustryQuestion.ReadSince("{\"answer\":\"" + told + "\"}", "stop").Answer));
        Assert.NotNull(IndustryQuestion.ReadSince("""{"answer":"better"}""", "stop").Cause);

        // The first look's answers are of one morning's news alone, and the others are the same whichever morning asked.
        var (monday, tuesday) = (OrderNewsDays.ReadBefore(OrderReadDay), OrderNewsDays.ReadBefore(OrderSecondDay));

        string[] HashesOf(DateTimeOffset read) =>
            [.. new[] { IndustryQuestion.EventLook, IndustryQuestion.StatesLook, IndustryQuestion.CompanyLook, IndustryQuestion.SinceLook }.Select(look => IndustryQuestion.HashOf(look, read))];

        Assert.Equal(4, HashesOf(monday).Distinct().Count());
        Assert.Equal([false, true, true, true], HashesOf(monday).Zip(HashesOf(tuesday), (one, other) => one == other));

        // A long story is sent to its first 2,500 characters, on a whole sentence.
        var (written, text) = IndustryQuestion.EventText(
            "A long story", string.Concat(Enumerable.Range(0, 100).Select(at => FormattableString.Invariant($"This is sentence number {at} of a long story about ships. "))), monday, Utc(1, 5, 7, 26));

        Assert.Equal("[0] A long story", StoryOf(text)[0]);
        Assert.InRange(written.Skip(1).Sum(sentence => sentence.Length + 1), IndustryQuestion.StoryCharacters - 60, IndustryQuestion.StoryCharacters);
    }
}
