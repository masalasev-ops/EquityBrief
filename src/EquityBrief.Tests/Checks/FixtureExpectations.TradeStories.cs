using System.Text.Json;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Local;

using Xunit;

namespace EquityBrief.Tests.Checks;

// A finished trade's account in words: the facts code hands the local model, worked by hand over one constructed trade, an answer
// held to them sentence by sentence, and the run that asks, retries and stores.
// see: A finished trade's account is written by the local model from figures code supplies
public partial class FixtureExpectations
{
    internal static readonly string[] TradeStoryClaims =
    [
        CheckReach.Key(Scope.FailureTable, "A finished trade's account the local model writes stating what its facts do not hold"),
    ];

    static TradeStorySource ToldFrom() => new(
        TradeReplays.Of(Reading.ReadSurface.ReplayedSale, Reading.ReadSurface.ReplayedSessions, Reading.ReadSurface.ReplayedStops)!,
        "breakout",
        "S&P 400",
        new Dictionary<DateOnly, decimal> { [new(2026, 9, 15)] = 100m, [new(2026, 9, 18)] = 101m, [new(2026, 9, 21)] = 100m, [new(2026, 9, 22)] = 98m, [new(2026, 9, 23)] = 97m },
        "Energy",
        new Dictionary<DateOnly, decimal> { [new(2026, 9, 15)] = 50m, [new(2026, 9, 18)] = 52m, [new(2026, 9, 21)] = 49.4m, [new(2026, 9, 22)] = 49m },
        [new(new(2026, 9, 18), "after")],
        3);

    // Worked by hand: $46 is 8.0% under $50 and $60 20.0% over; the closes held run $50.50, $52.80, $54.40, $51.30 and $49.20; the
    // furthest fell from $54.40 to $51.30, 5.7%, a day the index's fund fell from 101 to 100 and the sector's from 52 to 49.4; $48.40
    // is 3.2% under $50; and to the close before the sale the funds fell from 100 to 98 and from 50 to 49.
    [Fact]
    public void AFinishedTradesFactsAreTheFiguresItsOwnDaysHoldEachWorkedByHand() =>
        Assert.Equal(
            [
                "Breakout is a strategy that buys a stock closing at a new high on heavy trading after a quiet stretch. It picked RPL on the night of 15 Sep",
                "It bought RPL on 16 Sep at $50.00, at the open",
                "Its stop was set at $46.00, 8.0% below what it paid, and its take-profit at $60.00, 20.0% above what it paid",
                "Its stop had been raised to $50.50 by 23 Sep, 1.0% above what it paid",
                "Its highest close was $54.40 on 18 Sep, 8.8% above what it paid, and its lowest $49.20 on 22 Sep, 1.6% below what it paid",
                "Its largest fall in one day was on 21 Sep, when it fell 5.7% to close at $51.30. That day a fund holding the S&P 400 fell 1.0% and one holding the Energy sector fell 5.0%",
                "On 22 Sep it closed at $49.20, below its trailing stop of $50.50, which is what made it sell",
                "It sold RPL on 23 Sep at $48.40, at the open, 3.2% below what it paid, after 6 trading days",
                "A fund holding the S&P 400 fell 2.0% in the same days, counted from the close before it was bought",
                "A fund holding the Energy sector fell 2.0% in the same days, counted from the close before it was bought",
                "RPL reported results on 18 Sep, after the close, while it was held",
                "3 news stories naming RPL were stored while it was held",
            ],
            TradeStoryFacts.Of(ToldFrom()));

    // The same trade with half of it sold first at $54.00, 8.0% over $50: both sales stand among its facts in the order they came.
    // One sold on its time limit says so as what made it sell, the picker's and the partner's are named for what they are, and a
    // sale at the price paid and a fund that did not move are said in words with no figure to work out.
    [Fact]
    public void ATradesFactsSayEachPartSoldWhatPickedItAndASaleAtThePricePaidInWords()
    {
        TradeStorySource Told(OrderStatus state, string family = "breakout") => ToldFrom() with { Replay = TradeReplays.Of(state, Reading.ReadSurface.ReplayedSessions, [])!, Family = family };

        var half = TradeStoryFacts.Of(Told(Reading.ReadSurface.HalfSoldSale));

        Assert.Contains("It sold half of RPL on 21 Sep at $54.00, 8.0% above what it paid, after closing at or over its take-profit", half);
        Assert.Contains("It sold the rest of RPL on 23 Sep at $48.40, at the open, 3.2% below what it paid, after 6 trading days", half);
        Assert.True(half.ToList().FindIndex(one => one.StartsWith("It sold half", StringComparison.Ordinal)) < half.ToList().FindIndex(one => one.StartsWith("It sold the rest", StringComparison.Ordinal)));

        var limit = TradeStoryFacts.Of(Told(Reading.ReadSurface.ReplayedSale with { Reason = "its time limit" }, string.Empty));

        Assert.Contains("It sold on its time limit, which is what made it sell", limit);
        Assert.Equal("The AI stock picker is an AI model that chooses among the night's stocks. It picked RPL on the night of 15 Sep", limit[0]);
        Assert.Equal("A strategy choosing by statistics alone picked RPL on the night of 15 Sep", TradeStoryFacts.Of(Told(Reading.ReadSurface.ReplayedSale, StrategyNames.Partner))[0]);

        var level = TradeStoryFacts.Of(Told(Reading.ReadSurface.ReplayedSale with { Paid = 48.41m }) with { IndexFund = new Dictionary<DateOnly, decimal> { [new(2026, 9, 15)] = 100m, [new(2026, 9, 22)] = 100.01m } });

        Assert.Contains("It sold RPL on 23 Sep at $48.40, at the open, almost exactly what it paid, after 6 trading days", level);
        Assert.Contains("A fund holding the S&P 400 barely moved in the same days, counted from the close before it was bought", level);

        // A stock that closed at $58.00 the night it was picked and at $50.50 the day it was bought at $50.00 fell 12.9% that day,
        // a fall the trade was bought after: its largest is still the 5.7% of 21 Sep. One that sold at the open after its buy day
        // held through no day's move and states no largest.
        ReplaySession[] gapped = [.. Reading.ReadSurface.ReplayedSessions.Select(one => one.Day == new DateOnly(2026, 9, 15) ? one with { Close = 58m, High = 59m } : one)];

        string[] Largest(OrderStatus state) => [.. TradeStoryFacts.Of(ToldFrom() with { Replay = TradeReplays.Of(state, gapped, [])! }).Where(fact => fact.StartsWith("Its largest", StringComparison.Ordinal))];

        Assert.StartsWith("Its largest fall in one day was on 21 Sep, when it fell 5.7% to close at $51.30.", Assert.Single(Largest(Reading.ReadSurface.ReplayedSale)), StringComparison.Ordinal);
        Assert.Empty(Largest(Reading.ReadSurface.ReplayedSale with { On = new(2026, 9, 17), SoldAt = 49m, Reason = "its time limit" }));

        // Every fact is in the page's own words: no word of the build's list and no date, time or zone as the store keeps them,
        // whichever strategy picked it, a monthly one's among them.
        string[] every = [.. TradeStoryFacts.Of(ToldFrom()), .. half, .. limit, .. level, .. TradeStoryFacts.Of(Told(Reading.ReadSurface.ReplayedSale, Core.Families.HeavyweightRule.Name)), .. TradeStoryFacts.Of(Told(Reading.ReadSurface.ReplayedSale, Core.Families.SetupFamilies.Pullback))];

        Assert.All(every, fact => Assert.Null(Core.StoredWords.Left(fact)));
        Assert.All(every, fact => Assert.False(Core.StoredWords.StoredForm(fact).Success, fact));
    }

    static string StoryAnswer(params (string Text, int[] Facts)[] happened) => StoryAnswerOf(happened, ("Most of it was lost on one day, 21 Sep.", [6]));

    static string StoryAnswerOf((string Text, int[] Facts)[] happened, params (string Text, int[] Facts)[] why) =>
        JsonSerializer.Serialize(new
        {
            happened = happened.Select(one => new { text = one.Text, facts = one.Facts }),
            why = why.Select(one => new { text = one.Text, facts = one.Facts }),
        });

    static readonly HashSet<string> StoryTickers = new(["RPL", "ABCD"], StringComparer.Ordinal);

    static readonly string[] StoryCompanies = ["Abcdefg Holdings Inc."];

    static TradeStoryRead ReadStory(string? answer, string? finish = "stop") =>
        TradeStoryPrompt.Read(answer, finish, TradeStoryFacts.Of(ToldFrom()), "RPL", StoryTickers, StoryCompanies);

    [Fact]
    public void AFinishedTradesAccountIsReadSentenceBySentenceAgainstTheFactsEachNames()
    {
        var clean = ReadStory(StoryAnswerOf(
            [("Breakout bought RPL on 16 Sep at $50.00.", [1, 2]), ("It climbed to $54.40 on September 18, 8.8% above what it paid.", [5]), ("It sold on 23 Sep at $48.40 after six trading days.", [8])],
            ("It fell 5.7% on 21 Sep, a day the S&P 400 fund fell 1.0%.", [6])));

        Assert.Null(clean.Cause);
        Assert.Equal((3, 1), (clean.Words!.Happened.Count, clean.Words.Why.Count));
        Assert.Equal([1, 2], clean.Words.Happened[0].Facts);

        // The number of a fact written into its own sentence, at its end or straight after a figure, is its citation and is taken
        // off; a number that is none of its facts' stays and is refused below. What made it sell is the one cause a fact states.
        var cited = ReadStory(StoryAnswerOf(
            [("It bought RPL on 16 Sep 2 at $50.00 [2].", [2]), ("It was sold at $48.40 8, which was 3.2% below what it paid.", [8])],
            ("It sold because it closed below its trailing stop of $50.50.", [7]),
            ("A fund holding the S&P 400 fell 2.0% 9 and one holding the Energy sector fell 2.0% 10 in the same days.", [9, 10])));

        Assert.Null(cited.Cause);
        Assert.Equal(
            ["It bought RPL on 16 Sep at $50.00.", "It was sold at $48.40, which was 3.2% below what it paid.", "It sold because it closed below its trailing stop of $50.50.", "A fund holding the S&P 400 fell 2.0% and one holding the Energy sector fell 2.0% in the same days."],
            cited.Words!.All.Select(one => one.Text));
        Assert.Equal("It sold RPL.", ReadStory(StoryAnswerOf([("It sold RPL. 8.", [8])], ("It sold.", [8]))).Words!.Happened[0].Text);

        (string Cause, string? Answer)[] refused =
        [
            (ReleaseAnswers.Empty, " "),
            (ReleaseAnswers.NotOneObject, "The trade lost money."),
            (TradeStoryPrompt.NoAccount, StoryAnswerOf([("It bought RPL.", [2])])),
            (TradeStoryPrompt.TooLong, StoryAnswer([.. Enumerable.Repeat(("It bought RPL.", new[] { 2 }), 7)])),
            (TradeStoryPrompt.NoFact, StoryAnswer(("It bought RPL.", []))),
            (TradeStoryPrompt.NoFact, StoryAnswer(("It bought RPL.", [13]))),
            // A price no fact holds, one another fact holds and the sentence does not name, a wrong day, a share and a count in words.
            (TradeStoryPrompt.FigureNotHeld, StoryAnswer(("It bought RPL on 16 Sep at $51.00.", [2]))),
            (TradeStoryPrompt.FigureNotHeld, StoryAnswer(("It sold on 23 Sep at $48.40.", [2]))),
            (TradeStoryPrompt.FigureNotHeld, StoryAnswer(("It bought RPL on 17 Sep.", [2]))),
            (TradeStoryPrompt.FigureNotHeld, StoryAnswer(("It sold 3.3% below what it paid.", [8]))),
            (TradeStoryPrompt.FigureNotHeld, StoryAnswer(("It was held for seven trading days.", [8]))),
            (TradeStoryPrompt.TheWrongWay, StoryAnswer(("The index's fund rose 2.0% in the same days.", [9]))),
            (TradeStoryPrompt.GivesACause, StoryAnswer(("It fell 5.7% on 21 Sep due to a warning.", [6]))),
            (TradeStoryPrompt.GivesACause, StoryAnswer(("It fell because it closed below its trailing stop.", [7]))),
            (TradeStoryPrompt.GivesACause, StoryAnswer(("It sold because it fell 5.7% on 21 Sep.", [6]))),
            (TradeStoryPrompt.FigureNotHeld, StoryAnswer(("It was sold at $48.40 3, which was 3.2% below what it paid.", [8]))),
            (TradeStoryPrompt.AnotherStock, StoryAnswer(("It fell with ABCD.", [6]))),
            (TradeStoryPrompt.AnotherStock, StoryAnswer(("It fell with Abcdefg Holdings.", [6]))),
            (TradeStoryPrompt.Unfit, StoryAnswer(("It sold " + (char)0x2014 + " below its stop.", [7]))),
            // A word of the build's and a zone as the store keeps it, which the page draws as the check passed them.
            (TradeStoryPrompt.StoredWording, StoryAnswer(("The setup sold RPL at $48.40 after six trading days.", [8]))),
            (TradeStoryPrompt.StoredWording, StoryAnswer(("The book sold RPL at $48.40.", [8]))),
            (TradeStoryPrompt.StoredWording, StoryAnswer(("It bought RPL on 16 Sep at $50.00, at the open UTC.", [2]))),
        ];

        Assert.Equal(refused.Select(one => one.Cause), refused.Select(one => ReadStory(one.Answer).Cause));
        Assert.All(refused, one => Assert.NotEmpty(ReadStory(one.Answer).Refused));
        Assert.Equal(ReleaseAnswers.CutOff, ReadStory(StoryAnswer(("It bought RPL.", [2])), ReleaseAnswers.BudgetReached).Cause);

        // A retry names each thing the answer was refused for, a date as the store keeps it among them.
        Assert.Contains("- \"It bought RPL on 16 Sep at $51.00.\" states $51.00, which the facts it names do not hold.", TradeStoryPrompt.For(["a fact"], ReadStory(refused[6].Answer).Refused), StringComparison.Ordinal);
        Assert.Contains(ReadStory(StoryAnswer(("It bought RPL on 2026-09-16 at $50.00.", [2]))).Refused, said => said.Contains("writes \"2026-09-16\" as the store keeps it", StringComparison.Ordinal));
        Assert.Contains(TradeStoryPrompt.StoredWording, TradeStoryPrompt.AnswerCauses);
    }

    // The account's prompt holds a pin of its own, and the readings' prompt is the one it was before this one was written.
    [Fact]
    public void TheAccountsPromptIsPinnedOnItsOwnAndTheReadingsPinIsUnmoved()
    {
        Assert.Equal("c657b33eea10", TradeStoryPrompt.Version);
        Assert.Equal("6961b8788e0c", ReleaseQuestions.Version);
        Assert.DoesNotContain(TradeStoryPrompt.Instruction, ReleaseQuestions.Instruction, StringComparison.Ordinal);
    }

    static TradeStoryWriter StoryWriter(TemporaryStore store, IReadingModelFeed feed, LocalModelSettings settings, IClock clock) =>
        new(feed, settings, clock, store.DatabaseFile, store.Root, NoWait);

    [Fact]
    public async Task EachFinishedTradeIsAskedOnceNewestSaleFirstAndOneWhoseLastRetryIsRefusedIsStoredAsNotWritten()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 10, 6, 20, 45, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        await new LocalRun(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), settings, clock, store.DatabaseFile, store.Root, NoWait).PinAsync(TextWriter.Null);

        Reading.ReadSurface.ReplayedTradeStored(store);
        Reading.ReadSurface.SecondReplayedTradeStored(store);

        // The first trade's account is refused for a figure its facts do not hold, then written; the second's every answer is refused.
        var feed = new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the answers are the test's own")), settings), request =>
            Reply(request.Text.Contains("bought OTH", StringComparison.Ordinal) ? StoryAnswer(("It sold at $1.00.", [2]))
                : request.Text.Contains("was refused", StringComparison.Ordinal) ? StoryAnswerOf([("It bought RPL on 16 Sep at $50.00.", [2])], ("It sold 3.2% below what it paid.", [8]))
                : StoryAnswerOf([("It bought RPL at $50.01.", [2])], ("It sold.", [8]))));
        var said = new StringWriter();
        var outcome = await StoryWriter(store, feed, settings, clock).RunAsync(said);

        Assert.Equal((TradeStoryWriter.Kind, LocalRun.Finished, 1), (outcome.Kind, outcome.Outcome, outcome.Read));
        Assert.Equal(1, outcome.Refused[TradeStoryPrompt.FigureNotHeld]);

        // OTH sold on 25 Sep, two days after RPL, so it is asked first, its one ask and three retries before RPL's two.
        Assert.Equal(["OTH", "OTH", "OTH", "OTH", "RPL", "RPL"], feed.Asked.Select(request => request.Text.Contains("bought OTH", StringComparison.Ordinal) ? "OTH" : "RPL"));
        Assert.All(feed.Asked, request => Assert.Equal((Gemma, TradeStoryPrompt.Instruction, TradeStoryPrompt.AnswerTokens), (request.Model, request.Instruction, request.AnswerTokens)));
        Assert.Contains("- \"It bought RPL at $50.01.\" states $50.01, which the facts it names do not hold.", feed.Asked[^1].Text, StringComparison.Ordinal);
        Assert.Equal(
            [
                "OTH|not-written|" + TradeStoryPrompt.FigureNotHeld + "|4|none|2026-09-25",
                "RPL|written||2|words|2026-09-23",
            ],
            Query(store, "SELECT ticker || '|' || outcome || '|' || COALESCE(cause, '') || '|' || tries || '|' || CASE WHEN words IS NULL THEN 'none' ELSE 'words' END || '|' || sold_on FROM trade_story ORDER BY ticker;"));
        Assert.Equal([TradeStoryPrompt.Version + "|" + Gemma], Query(store, "SELECT DISTINCT version || '|' || model FROM trade_story;"));
        Assert.Contains("trade-stories: trade stories came to finished; 1 account(s) written and 1 that could not be", said.ToString(), StringComparison.Ordinal);

        // The read gives the words back with the facts they were held to, and a run again asks nothing and writes no second row.
        var told = (await new PaperReads(store.DatabaseFile).StoryAsync(Reading.ReadSurface.ReplayedSale))!;

        Assert.Equal("It bought RPL on 16 Sep at $50.00.", told.Words!.Happened.Single().Text);
        Assert.Contains("It bought RPL on 16 Sep at $50.00, at the open", told.Facts);

        var again = new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("nothing is asked")), settings), _ => throw new InvalidOperationException("nothing is asked"));

        Assert.Equal(LocalRun.NothingToRead, (await StoryWriter(store, again, settings, clock).RunAsync(TextWriter.Null)).Outcome);
        Assert.Equal((0, 2L), (again.Requests, Scalar(store, "SELECT COUNT(*) FROM trade_story;")));

        StoriesAreNeverChangedOrRemoved(store);
    }

    // Neither statement breaks a column's own check, so what refuses each is the table taking inserts alone.
    static void StoriesAreNeverChangedOrRemoved(TemporaryStore store)
    {
        foreach (var statement in new[] { "UPDATE trade_story SET model = 'x';", "DELETE FROM trade_story;" })
        {
            Assert.Contains("trade_story takes inserts alone", Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute(statement)).Message, StringComparison.Ordinal);
        }
    }

    // RPL was bought on 16 Sep and OTH sold after it. RPL's first account was written from facts naming the day of its buy as its
    // largest, so it is asked once more: the second stands beside the first, which is unchanged, the replay reads the second,
    // and no third is asked. OTH's facts name a later day, so it is never asked again.
    // see: An account whose facts named the day of the buy as the largest day is written once more and stands beside the first
    [Fact]
    public async Task AnAccountToldFromTheDayOfTheBuyIsWrittenOnceMoreBesideItsFirstAndNoOtherIsAskedAgain()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 10, 6, 20, 45, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        await new LocalRun(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), settings, clock, store.DatabaseFile, store.Root, NoWait).PinAsync(TextWriter.Null);

        Reading.ReadSurface.ReplayedTradeStored(store);
        Reading.ReadSurface.SecondReplayedTradeStored(store);

        var finished = await StoryWriter(store, new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), _ => throw new InvalidOperationException()), settings, clock).WaitingAsync();

        Assert.Equal([("OTH", 1), ("RPL", 1)], finished.Select(one => (one.State.Ticker, one.Telling)));

        foreach (var (_, state, _) in finished)
        {
            var day = state.Ticker == "RPL" ? state.BoughtOn!.Value : state.BoughtOn!.Value.AddDays(1);

            store.Execute(
                "INSERT INTO trade_story (index_code, who, ticker, listed, telling, bought_on, sold_on, facts, outcome, cause, words, answer, tries, pin, version, model, seconds, written_at, run_id) VALUES "
                + $"('{state.Index}', '{state.Who.Replace("'", "''", StringComparison.Ordinal)}', '{state.Ticker}', '{state.Listed:yyyy-MM-dd}', 1, '{state.BoughtOn:yyyy-MM-dd}', '{state.On:yyyy-MM-dd}', "
                + $"'[\"Its largest rise in one day was on {day.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture)}, when it rose 5.0% to close at $52.50\"]', 'written', NULL, "
                + "'{\"Happened\":[{\"Text\":\"The first account.\",\"Facts\":[1]}],\"Why\":[{\"Text\":\"It sold.\",\"Facts\":[1]}]}', NULL, 1, 1, 'v', 'm', 1.0, '2026-10-01T20:45:00Z', 'first');");
        }

        var feed = new IdeaAnsweringFeed(
            ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the answers are the test's own")), settings),
            _ => Reply(StoryAnswerOf([("It bought RPL on 16 Sep at $50.00.", [2])], ("It sold 3.2% below what it paid.", [8]))));

        Assert.Equal([("RPL", 2)], (await StoryWriter(store, feed, settings, clock).WaitingAsync()).Select(one => (one.State.Ticker, one.Telling)));
        Assert.Equal(1, (await StoryWriter(store, feed, settings, clock).RunAsync(TextWriter.Null)).Read);
        Assert.Equal(1, feed.Requests);

        Assert.Equal(
            ["OTH|1|first|The first account.", "RPL|1|first|The first account.", "RPL|2|later|It bought RPL on 16 Sep at $50.00."],
            Query(store, "SELECT ticker || '|' || telling || '|' || CASE run_id WHEN 'first' THEN 'first' ELSE 'later' END || '|' || json_extract(words, '$.Happened[0].Text') FROM trade_story ORDER BY ticker, telling;"));

        var told = (await new PaperReads(store.DatabaseFile).StoryAsync(Reading.ReadSurface.ReplayedSale))!;

        Assert.Equal("It bought RPL on 16 Sep at $50.00.", told.Words!.Happened.Single().Text);
        Assert.DoesNotContain(told.Facts, fact => fact.Contains("in one day was on 16 Sep", StringComparison.Ordinal));
        Assert.Empty(await StoryWriter(store, feed, settings, clock).WaitingAsync());

        // No trade is told a third time, whatever its second's facts name.
        var other = finished.Single(one => one.State.Ticker == "OTH").State;

        store.Execute(
            "INSERT INTO trade_story (index_code, who, ticker, listed, telling, bought_on, sold_on, facts, outcome, cause, words, answer, tries, pin, version, model, seconds, written_at, run_id) "
            + "SELECT index_code, who, ticker, listed, 2, bought_on, sold_on, "
            + $"'[\"Its largest rise in one day was on {other.BoughtOn!.Value.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture)}, when it rose 5.0% to close at $52.50\"]', "
            + "outcome, cause, words, answer, tries, pin, version, model, seconds, written_at, 'second' FROM trade_story WHERE ticker = 'OTH';");

        Assert.Empty(await StoryWriter(store, feed, settings, clock).WaitingAsync());

        // Each fact that names the day of the buy, a rise or a fall, and one naming another day or the buy for something else.
        var bought = new DateOnly(2026, 9, 6);

        Assert.True(TradeStoryFacts.NameTheBuyDay(["It sold.", "Its largest rise in one day was on 6 Sep, when it rose 5.0%"], bought));
        Assert.True(TradeStoryFacts.NameTheBuyDay(["Its largest fall in one day was on 6 Sep, when it fell 5.0%"], bought));
        Assert.False(TradeStoryFacts.NameTheBuyDay(["Its largest fall in one day was on 16 Sep, when it fell 5.0%", "It bought RPL on 6 Sep, at the open"], bought));
    }

    // Every account the store held is its trade's first after the table is rebuilt, each column as it was and in the order written,
    // and a change and a removal are still refused.
    [Fact]
    public void RebuildingTheAccountsKeepsEveryRowAsItsTradesFirst()
    {
        using var store = new TemporaryStore();

        new EquityBrief.Data.Migrations.MigrationRunner([.. EquityBrief.Data.Migrations.SchemaMigrations.All.Where(migration => migration.Version < 220)]).Apply(store.DatabaseFile);

        const string Columns = "index_code, who, ticker, listed, bought_on, sold_on, facts, outcome, cause, words, answer, tries, pin, version, model, seconds, written_at, run_id";

        store.Execute(
            $"INSERT INTO trade_story ({Columns}) VALUES "
            + "('SML', 'w', 'B', '2026-10-02', '2026-10-05', '2026-10-09', '[\"a fact\"]', 'written', NULL, '{\"happened\":[]}', 'said', 2, 7, 'v', 'm', 3.5, '2026-10-10T20:45:00Z', 'r1'), "
            + "('GSPC', 'w', 'A', '2026-10-01', '2026-10-02', '2026-10-08', '[]', 'not-written', 'a cause', NULL, NULL, 4, 7, 'v', 'm', NULL, '2026-10-10T20:46:00Z', 'r1');");

        string[] Rows(string columns) => [.. Query(store, $"SELECT json_array({columns}) FROM trade_story ORDER BY rowid;")];

        var before = Rows(Columns);

        new EquityBrief.Data.Migrations.MigrationRunner(EquityBrief.Data.Migrations.SchemaMigrations.All).Apply(store.DatabaseFile);

        Assert.Equal(2, before.Length);
        Assert.Equal(before, Rows(Columns));
        Assert.Equal(["1", "1"], Query(store, "SELECT telling FROM trade_story;"));
        StoriesAreNeverChangedOrRemoved(store);
    }

    // Asked at the slot's last instant, while a night holds its lock, or within ten minutes of the night's window, nothing is asked
    // and each trade waits for the next slot.
    [Fact]
    public async Task TheAccountsAskNothingPastTheirSlotOrAsANightComesNear()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var late = new DateTimeOffset(2026, 10, 6, 20, 45, 0, TimeSpan.Zero);

        Reading.ReadSurface.ReplayedTradeStored(store);

        // The night starts at 7 pm in New York, 23:00 UTC in October, and its window is closed to a run ten minutes before it opens.
        foreach (var (at, limit) in new (DateTimeOffset At, DateTimeOffset? Limit)[] { (late, late), (late.AddHours(2).AddMinutes(10), null) })
        {
            var feed = new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("nothing is asked")), settings), _ => throw new InvalidOperationException("nothing is asked"));
            var outcome = await StoryWriter(store, feed, settings, FixedClock.At(at, SessionZones.UnitedStates)).RunAsync(TextWriter.Null, limit);

            Assert.True(outcome.Outcome is LocalRun.LimitReached or LocalRun.LockHeld, outcome.Outcome);
            Assert.Equal(0, feed.Requests);
        }

        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM trade_story;"));
    }
}
