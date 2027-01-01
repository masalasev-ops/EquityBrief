using System.Text.Json;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.News;
using EquityBrief.Core.NewsStudy;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Data;
using EquityBrief.Worker.News;
using EquityBrief.Worker.SharedAccounts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the study of what the news before a buy said of our own finished trades. The draw, which stories are handed
// over and which never are, what the model is asked and told, and each suggestion's figures worked by hand; and one study walked from
// its draw to its counts over a store, the first trades shown before any other and the later half read only once the suggestions stand.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
// see: The news study reads a trade's news up to the open of the day it was bought, and its industry's through the largest other company of it
public partial class FixtureExpectations
{
    static readonly DateOnly StudyKnows = new(2025, 1, 31);

    static StudyTrade StudyTradeOf(string index, string ticker, DateOnly bought, decimal sale, string family = "pullback", decimal buy = 100m) =>
        new(index, family, ticker, bought.AddDays(-1), bought, buy, bought.AddDays(20), sale, "Machinery");

    [Fact]
    public void AsManyTradesThatMadeMoneyAsLostAreDrawnOnEachIndexAndNoStockTwiceInAMonth()
    {
        // Each index holds five that made money and five that lost, a month apart, and around them what may not be drawn: one bought on
        // the day the model's knowledge ends, one that came out even, and a second trade of one stock within a month.
        StudyTrade[] held =
        [
            .. from index in new[] { "GSPC", "MID", "SML" }
               from at in Enumerable.Range(0, 10)
               select StudyTradeOf(index, $"{index}{at}", new DateOnly(2025, 2, 3).AddMonths(at), at % 2 == 0 ? 110m : 90m),
        ];
        StudyTrade[] never =
        [
            StudyTradeOf("GSPC", "OLD", StudyKnows, 150m),
            StudyTradeOf("GSPC", "EVEN", new DateOnly(2025, 6, 2), 100m),
        ];
        var (drawn, why) = StudySample.Of([.. never, .. held], StudyKnows, ["GSPC", "MID", "SML"], each: 5);

        Assert.Null(why);
        Assert.Equal(held.Select(trade => trade.Ticker).Order(StringComparer.Ordinal), drawn.Select(trade => trade.Ticker).Order(StringComparer.Ordinal));
        Assert.Equal(drawn.OrderBy(trade => trade.Bought).Select(trade => trade.Bought), drawn.Select(trade => trade.Bought));
        Assert.Equal(["GSPC|False|5", "GSPC|True|5", "MID|False|5", "MID|True|5", "SML|False|5", "SML|True|5"],
            drawn.GroupBy(trade => (trade.Index, trade.Won)).Select(kind => $"{kind.Key.Index}|{kind.Key.Won}|{kind.Count()}").Order(StringComparer.Ordinal));

        // The same trades in another order draw the same ones, and another number draws others.
        var fewer = StudySample.Of(held, StudyKnows, ["GSPC"], each: 2).Trades;

        Assert.Equal(fewer, StudySample.Of(held.Reverse(), StudyKnows, ["GSPC"], each: 2).Trades);
        Assert.Contains(Enumerable.Range(1, 20), seed => !StudySample.Of(held, StudyKnows, ["GSPC"], each: 2, seed).Trades.SequenceEqual(fewer));

        // A stock bought twice within a month, by two strategies and on two indexes, is drawn once.
        StudyTrade[] twice =
        [
            StudyTradeOf("GSPC", "SAME", new DateOnly(2025, 3, 3), 110m),
            StudyTradeOf("GSPC", "SAME", new DateOnly(2025, 3, 31), 90m, "breakout"),
            StudyTradeOf("GSPC", "ELSE", new DateOnly(2025, 3, 4), 90m),
            StudyTradeOf("GSPC", "THEN", new DateOnly(2025, 4, 4), 120m),
        ];

        for (var seed = 1; seed <= 20; seed++)
        {
            Assert.Single(StudySample.Of(twice, StudyKnows, ["GSPC"], each: 1, seed).Trades.Where(trade => trade.Won), trade => trade.Ticker is "SAME" or "THEN");
            Assert.InRange(StudySample.Of(twice, StudyKnows, ["GSPC"], each: 1, seed).Trades.Count(trade => trade.Ticker == "SAME"), 0, 1);
        }

        // One bought in the month after, or in the same month a year on, is drawn beside it.
        foreach (var again in new[] { new DateOnly(2025, 4, 3), new DateOnly(2026, 3, 3) })
        {
            Assert.Equal(["SAME", "SAME"], StudySample.Of([twice[0], StudyTradeOf("GSPC", "SAME", again, 90m)], StudyKnows, ["GSPC"], each: 1).Trades.Select(trade => trade.Ticker));
        }

        Assert.Equal("MID holds only 1 trades that made money since 2025-01-31, and 2 are asked",
            StudySample.Of([.. held.Where(trade => trade.Index == "GSPC"), StudyTradeOf("MID", "ONE", new DateOnly(2025, 3, 3), 110m), StudyTradeOf("MID", "TWO", new DateOnly(2025, 3, 3), 90m)], StudyKnows, ["GSPC", "MID"], each: 2).Why);
    }

    [Fact]
    public void TheEarlierHalfIsCutByDayAndTheFirstShownAreOfItAlone()
    {
        static StudyTrade[] On(params int[] days) => [.. days.Select((day, at) => StudyTradeOf(at % 2 == 0 ? "GSPC" : "SML", $"T{at}", new DateOnly(2025, 2, 1).AddDays(day), at % 4 < 2 ? 110m : 90m))];

        Assert.Equal(3, StudySample.EarlierOf(On(1, 2, 3, 4, 5, 6)));

        // The day the half falls in goes whole to the earlier one.
        Assert.Equal(5, StudySample.EarlierOf(On(1, 2, 3, 3, 3, 6)));
        Assert.Equal(0, StudySample.EarlierOf([]));

        // Eight trades, the earlier four of them two kinds of two indexes: four are shown, one of each, and never one of the later half.
        var eight = On(1, 2, 3, 4, 5, 6, 7, 8);

        Assert.Equal([0, 1, 2, 3], StudySample.FirstOf(eight, 20));
        Assert.Equal(2, StudySample.FirstOf(eight, 2).Select(at => (eight[at].Index, eight[at].Won)).Distinct().Count());
        Assert.All(Enumerable.Range(1, 20), seed => Assert.All(StudySample.FirstOf(eight, 3, seed), at => Assert.InRange(at, 0, 3)));

        // An earlier half of six trades of one index and two of another shows one of each kind first, whatever is drawn.
        StudyTrade[] uneven =
        [
            .. Enumerable.Range(1, 16).Select(day => StudyTradeOf(day is 4 or 5 ? "SML" : "GSPC", $"U{day}", new DateOnly(2025, 2, 1).AddDays(day), day % 2 == 0 ? 110m : 90m)),
        ];

        Assert.All(Enumerable.Range(1, 20), seed => Assert.Equal(4, StudySample.FirstOf(uneven, 4, seed).Select(at => (uneven[at].Index, uneven[at].Won)).Distinct().Count()));
    }

    static NewsArticle StudyArticle(string at, string title, string[]? american = null, string text = "", string? link = null) =>
        new(DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture), title, link ?? "https://example.invalid/" + title.Length + at[..10], "example.invalid", american ?? [], text, american);

    // The day is 2025-06-10, whose open is 13:30 UTC in the summer. What came out at the open or after it is never handed over, and
    // neither is a story from before the thirty days.
    [Fact]
    public void NoStoryFromTheOpenOnIsHandedOverAndALargeCompanysAreTakenADayAtATime()
    {
        var (bought, open) = (new DateOnly(2025, 6, 10), new DateTimeOffset(2025, 6, 10, 13, 30, 0, TimeSpan.Zero));
        var members = new MemberNames([("AAA", "Acme Works Inc"), ("BBB", "Acme Works Nurseries Inc")]);

        NewsArticle[] found =
        [
            StudyArticle("2025-06-10T13:30:00+00:00", "Acme Works at the open"),
            StudyArticle("2025-06-10T20:00:00+00:00", "Acme Works after the close"),
            StudyArticle("2025-06-10T13:29:59+00:00", "Acme Works before the open"),
            StudyArticle("2025-06-09T09:00:00+00:00", "Acme Works in the morning"),
            StudyArticle("2025-06-09T10:00:00+00:00", "Shares of many rose", text: "Acme Works among them."),
            StudyArticle("2025-06-09T11:00:00+00:00", "Acme Works in the morning", link: "https://elsewhere.invalid/copy"),
            StudyArticle("2025-06-08T12:00:00+00:00", "Nothing of the company", text: "Another one altogether."),
            StudyArticle("2025-05-11T00:00:00+00:00", "Acme Works thirty days before"),
            StudyArticle("2025-05-10T23:59:59+00:00", "Acme Works a day too early"),
            StudyArticle("2025-06-07T12:00:00+00:00", "Acme Works Nurseries opens a plant"),
        ];

        string[] Own(int most) => [.. StudyStories.Own(found, "AAA", "Acme Works Inc", members, bought, open, most).Select(story => story.Title)];

        Assert.Equal(["Acme Works before the open", "Acme Works in the morning", "Acme Works thirty days before", "Shares of many rose"], Own(40));
        Assert.Equal(["Acme Works before the open", "Acme Works in the morning", "Acme Works thirty days before"], Own(3));
        Assert.Equal(new DateOnly(2025, 5, 11), StudyStories.WindowOf(bought).From);

        // Its industry's: a story two of the industry's companies are tagged in, those of the most first, none already the company's own.
        NewsArticle[] largest =
        [
            StudyArticle("2025-06-09T09:00:00+00:00", "Two makers lower prices", ["BBB", "CCC"]),
            StudyArticle("2025-06-05T09:00:00+00:00", "Three makers face a tariff", ["AAA", "BBB", "CCC"]),
            StudyArticle("2025-06-09T12:00:00+00:00", "The largest names a chief", ["BBB"]),
            StudyArticle("2025-06-09T12:00:00+00:00", "The largest and a bank", ["BBB", "BANK"]),
            StudyArticle("2025-06-10T13:30:00+00:00", "Three makers fall", ["AAA", "BBB", "CCC"]),
            StudyArticle("2025-06-09T09:00:00+00:00", "Acme Works in the morning", ["AAA", "BBB"]),
        ];
        var own = StudyStories.Own(found, "AAA", "Acme Works Inc", members, bought, open);
        var industry = StudyStories.Industry(largest, new HashSet<string> { "AAA", "BBB", "CCC" }, own, bought, open);

        Assert.Equal(["Three makers face a tariff", "Two makers lower prices"], industry.Select(story => story.Title));
        Assert.All(industry, story => Assert.True(story.OfIndustry));
        Assert.All(own, story => Assert.False(story.OfIndustry));
        Assert.Single(StudyStories.Industry(largest, new HashSet<string> { "AAA", "BBB", "CCC" }, own, bought, open, most: 1));
    }

    [Fact]
    public void TheModelIsAskedTheSixQuestionsWithNoWordOfHowTheTradeEndedAndAnAnswerOutsideTheListsIsRefused()
    {
        var stories = new[]
        {
            new StudyStory("Acme  Works\nbeats", new DateTimeOffset(2025, 6, 9, 9, 0, 0, TimeSpan.Zero), "Sales rose.", "wire", OfIndustry: false),
            new StudyStory("A tariff on tools", new DateTimeOffset(2025, 6, 2, 9, 0, 0, TimeSpan.Zero), new string('x', 1300), "wire", OfIndustry: true),
        };
        var prompt = StudyQuestion.Prompt("Acme Works Inc", "AAA", "Machinery", new DateOnly(2025, 6, 10), stories);

        Assert.Equal(
            "Company: Acme Works Inc (AAA)\nIndustry: Machinery\nDay: 2025-06-10\n\nThe company's news:\n[9 Jun 2025] Acme Works beats\nSales rose.\n\n\nThe industry's news:\n[2 Jun 2025] A tariff on tools\n" + new string('x', 1200) + "\n\n",
            prompt);
        Assert.EndsWith("The industry's news:\nNone was published.\n", StudyQuestion.Prompt("Acme Works Inc", "AAA", null, new DateOnly(2025, 6, 10), stories[..1]), StringComparison.Ordinal);

        // The stories are read in the order they came out, whichever was handed first.
        Assert.Contains(
            "The company's news:\n[2 Jun 2025] A plant opens\nIt opened.\n\n[9 Jun 2025] Acme Works beats\n",
            StudyQuestion.Prompt("Acme Works Inc", "AAA", null, new DateOnly(2025, 6, 10), [stories[0], new StudyStory("A plant opens", new DateTimeOffset(2025, 6, 2, 9, 0, 0, TimeSpan.Zero), "It opened.", "wire", OfIndustry: false)]),
            StringComparison.Ordinal);

        const string Well = "{\"happened\":\"Sales rose.\",\"new\":\"new\",\"expected\":\"better than expected\",\"profits\":\"more profit\",\"for\":\"months\",\"affects\":[\"a rival\",\"a rival\"],\"cause\":\"the company\"}";

        var (answer, none) = StudyQuestion.Read(Well);

        Assert.Null(none);
        Assert.Equal(("Sales rose.", "new", "better than expected", "more profit", "months", "the company"), (answer!.Happened, answer.New, answer.Expected, answer.Profits, answer.For, answer.Cause));
        Assert.Equal(["a rival"], answer.Affects);

        foreach (var (was, now, why) in new[]
        {
            ("Sales rose.", "  ", "the model said nothing of what happened"),
            ("\"new\":\"new\"", "\"new\":\"fresh\"", "the model gave an answer outside the lists"),
            ("better than expected", "much better", "the model gave an answer outside the lists"),
            ("more profit", "riches", "the model gave an answer outside the lists"),
            ("months", "a day", "the model gave an answer outside the lists"),
            ("the company\"}", "luck\"}", "the model gave an answer outside the lists"),
            ("\"a rival\",\"a rival\"", "\"a friend\"", "the model named someone outside the list"),
            ("\"a rival\",\"a rival\"", "", "the model named someone outside the list"),
            (Well, "not an answer", "the model's answer could not be read"),
        })
        {
            Assert.Equal((null, why), StudyQuestion.Read(Well.Replace(was, now, StringComparison.Ordinal)));
        }

        // Every question takes "the news does not say", and the question itself asks for it.
        Assert.All(new[] { StudyQuestion.IsNew, StudyQuestion.AgainstExpected, StudyQuestion.ProfitsChange, StudyQuestion.Lasting, StudyQuestion.Others, StudyQuestion.Causes }, list => Assert.Contains(StudyQuestion.NotSaid, list));
        Assert.Contains("do not say how the shares did afterwards", StudyQuestion.System, StringComparison.Ordinal);
    }

    [Fact]
    public void AtMostTenSuggestionsAreReadEachOnceAndEachIsAskedOfALaterTradeWithoutItsEnd()
    {
        static string Said(params (string Words, string Question, string With)[] ideas) =>
            JsonSerializer.Serialize(new { suggestions = ideas.Select(idea => new Dictionary<string, string> { ["words"] = idea.Words, ["question"] = idea.Question, ["yes_goes_with"] = idea.With }) });

        var (ideas, none) = StudyIdeas.ReadSuggestions(Said(("Orders grew.", "Did its orders grow?", "the winners"), ("A rate rose.", "Did interest rates rise?", "the losers"), ("Again.", "Did its orders grow?", "the losers")));

        Assert.Null(none);
        Assert.Equal([new StudyIdea(1, "Orders grew.", "Did its orders grow?", true), new StudyIdea(2, "A rate rose.", "Did interest rates rise?", false)], ideas);

        Assert.Equal("the model's suggestions could not be read", StudyIdeas.ReadSuggestions(Said([.. Enumerable.Range(1, 11).Select(at => ("w", $"q{at}", "the winners"))])).Cause);
        Assert.Equal(10, StudyIdeas.ReadSuggestions(Said([.. Enumerable.Range(1, 10).Select(at => ("w", $"q{at}", "the winners"))])).Ideas.Count);
        Assert.Equal("a suggestion lacks its words, its question or whom it goes with", StudyIdeas.ReadSuggestions(Said(("w", "q", "both"))).Cause);
        Assert.Equal("a suggestion lacks its words, its question or whom it goes with", StudyIdeas.ReadSuggestions(Said(("w", " ", "the winners"))).Cause);
        Assert.Equal("the model's suggestions could not be read", StudyIdeas.ReadSuggestions("nothing").Cause);

        Assert.Equal("the news\nThe trade: index S&P 500, rule: Breakout.\n\nQuestions:\n1. Did its orders grow?\n2. Did interest rates rise?\n", StudyIdeas.AskPrompt("the news", "S&P 500", "Breakout", ideas));
        Assert.Equal(["yes", "no"], StudyIdeas.ReadAnswers("{\"answers\":[\"yes\",\"no\"]}", 2).Answers);
        Assert.Equal("the model's answers could not be read", StudyIdeas.ReadAnswers("{\"answers\":[\"yes\"]}", 2).Cause);
        Assert.Equal("the model's answers could not be read", StudyIdeas.ReadAnswers("{\"answers\":[\"yes\",\"perhaps\"]}", 2).Cause);

        // The earlier half is shown with how each trade ended, a trade without news among them.
        var answer = new StudyAnswer("Sales rose.", "new", "better than expected", "more profit", "months", ["a rival"], "the company");

        Assert.Equal(
            "Trade 1. S&P 500. Rule: Breakout. Industry: Machinery. Stories: 3.\nWhat happened: Sales rose. New: new. Against what was expected: better than expected. Profits: more profit, for: months. Affects: a rival. Cause: the company.\nEnded: +12.5%\n\n" +
            "Trade 2. S&P 600. Rule: Quality. Industry: not known. Stories: 0.\nThere was no news.\nEnded: -4.0%\n\n",
            StudyIdeas.SuggestPrompt([new StudyShown("S&P 500", "Breakout", "Machinery", 3, answer, 0.125), new StudyShown("S&P 600", "Quality", null, 0, null, -0.04)]));
    }

    // Twenty trades of a later half, ten that made 10% and ten that lost 10%. The first suggestion covers ten of them, eight of which made
    // money: of the 184,756 ways to pick ten of twenty, 2,126 hold eight or more of the ten, which is 0.011507, and with three tried
    // 0.034521. The second covers nine, one short of the fewest; the third covers ten with five of each, which luck alone does in
    // more than half the picks.
    [Fact]
    public void EachSuggestionIsCountedOnTheLaterHalfByCodeWithItsChanceOfLuckAndHowManyWereTried()
    {
        StudyIdea[] ideas = [new(1, "a", "a?", true), new(2, "b", "b?", true), new(3, "c", "c?", false)];

        (StudyTrade, IReadOnlyList<string>)[] later =
        [
            .. Enumerable.Range(0, 20).Select(at => (
                StudyTradeOf("GSPC", $"T{at}", new DateOnly(2026, 1, 5).AddDays(at), at < 10 ? 110m : 90m),
                (IReadOnlyList<string>)[at is < 8 or 10 or 11 ? "yes" : at % 2 == 0 ? "no" : StudyQuestion.NotSaid, at < 9 ? "yes" : "no", at % 2 == 0 ? "yes" : "no"])),
        ];

        var found = StudyCheck.Of(ideas, later);

        Assert.Equal((10, 8, 10, 2), (found[0].Covers, found[0].Won, found[0].Others, found[0].OthersWon));
        Assert.Equal(0.06, found[0].Average!.Value, 12);
        Assert.Equal(-0.06, found[0].OthersAverage!.Value, 12);
        Assert.Equal(3 * 2126.0 / 184756.0, found[0].Chance!.Value, 9);
        Assert.True(found[0].Holds);

        Assert.Equal((9, 9, 11, 1), (found[1].Covers, found[1].Won, found[1].Others, found[1].OthersWon));
        Assert.True(found[1].TooFew);
        Assert.False(found[1].Holds);

        Assert.Equal((10, 5, 10, 5), (found[2].Covers, found[2].Won, found[2].Others, found[2].OthersWon));
        Assert.Equal(1.0, found[2].Chance);
        Assert.False(found[2].Holds);

        // The same eight of ten is no evidence for a suggestion that goes with the losers: all but the 101 ways to hold nine or ten hold
        // eight or fewer.
        var losers = StudyCheck.Of([ideas[0] with { WithWinners = false }], later);

        Assert.Equal(1 - (101.0 / 184756.0), losers[0].Chance!.Value, 9);
        Assert.False(losers[0].Holds);
        Assert.Equal(1.0, StudyCheck.ByLuck(20, 10, 10, 0, atLeast: true), 9);

        // Eleven covered leave nine, one short of the fewest.
        static (StudyTrade, IReadOnlyList<string>) Later(int at, decimal sale, bool covered) =>
            (StudyTradeOf("GSPC", $"T{at}", new DateOnly(2026, 1, 5).AddDays(at), sale), [covered ? "yes" : "no"]);

        var most = StudyCheck.Of([ideas[0]], [.. Enumerable.Range(0, 20).Select(at => Later(at, at < 10 ? 110m : 90m, at < 11))]);

        Assert.Equal((11, 9, null), (most[0].Covers, most[0].Others, most[0].Chance));

        // Five of twenty made money and the suggestion covers all five among its ten: of the 184,756 ways to pick ten of the twenty, 3,003
        // hold them all, however many a half of the sample is drawn to win.
        var few = StudyCheck.Of([ideas[0]], [.. Enumerable.Range(0, 20).Select(at => Later(at, at < 5 ? 110m : 90m, at < 10))]);

        Assert.Equal(3003.0 / 184756.0, few[0].Chance!.Value, 9);
        Assert.True(few[0].Holds);

        // Nine of its ten made 1% and one lost half, where nine of the others lost 1% and one made half: rarer than one in twenty by count,
        // and it does not hold, since its trades lost money on average and the others made it.
        var against = StudyCheck.Of([ideas[0]], [.. Enumerable.Range(0, 20).Select(at => Later(at, at < 9 ? 101m : at == 9 ? 50m : at == 10 ? 150m : 99m, at < 10))]);

        Assert.Equal((9, 1, 101.0 / 184756.0), (against[0].Won, against[0].OthersWon, Math.Round(against[0].Chance!.Value * 184756) / 184756.0));
        Assert.Equal((-0.041, 0.041), (Math.Round(against[0].Average!.Value, 9), Math.Round(against[0].OthersAverage!.Value, 9)));
        Assert.False(against[0].Holds);

        // One that covers nothing has no average and no chance.
        var none = StudyCheck.Of([ideas[0]], [.. later.Select(one => (one.Item1, (IReadOnlyList<string>)["no"]))]);

        Assert.Equal((0, null, null), (none[0].Covers, none[0].Average, none[0].Chance));
    }

    // The local model of a study: it answers each question by what it is asked and ends as the test says, and every request is kept.
    sealed class StudyModel(Func<ReadingRequest, string> says, string finish = "stop") : IReadingModelFeed
    {
        public List<ReadingRequest> Asked { get; } = [];

        public int Requests => Asked.Count;

        public Task<bool> PrepareAsync(CancellationToken cancellation = default) => Task.FromResult(true);

        public Task ReleaseAsync(bool loadedHere, CancellationToken cancellation = default) => Task.CompletedTask;

        public Task<ReadingReply> AskAsync(ReadingRequest request, CancellationToken cancellation = default)
        {
            Asked.Add(request);

            return Task.FromResult(Answered(says(request), finish));
        }
    }

    const string StudySaid = "{\"happened\":\"Sales rose.\",\"new\":\"new\",\"expected\":\"better than expected\",\"profits\":\"more profit\",\"for\":\"months\",\"affects\":[\"nobody else\"],\"cause\":\"the company\"}";

    const string StudySuggested = "{\"suggestions\":[{\"words\":\"Sales rose.\",\"question\":\"Did sales rise?\",\"yes_goes_with\":\"the winners\"}]}";

    static string StudyAnswersAll(ReadingRequest request) =>
        request.Instruction == StudyQuestion.System ? StudySaid : request.Instruction == StudyIdeas.SuggestSystem ? StudySuggested : "{\"answers\":[\"yes\"]}";

    static SharedPick StudyPickOf(string ticker, DateOnly? bought, decimal? sale, decimal buy = 100m) =>
        new(ticker, new DateOnly(2025, 3, 3), bought, bought is null ? null : buy, 90m, sale is null ? null : bought!.Value.AddDays(15), sale, 1, null, true, null, null, null, null, "Machinery", null, []);

    // Three indexes of four finished trades each, two that made money and two that lost, a week apart; the saved orders hold beside
    // them one never bought, one still held, one part sold and not ended, and one bought before the model's knowledge ends.
    static async Task<(TemporaryStore Store, string Folder)> StudyStoreAsync()
    {
        var store = new TemporaryStore().Migrated();
        var folder = Path.Combine(store.Root, "orders");
        var day = new DateOnly(2025, 3, 4);

        foreach (var (index, letter, at) in new[] { ("GSPC", "G", 0), ("MID", "M", 1), ("SML", "S", 2) })
        {
            SharedPick[] picks =
            [
                .. Enumerable.Range(0, 4).Select(one => StudyPickOf($"{letter}{one}", day.AddDays((7 * one) + at), one % 2 == 0 ? 110m : 90m)),
                StudyPickOf($"{letter}8", null, null),
                StudyPickOf($"{letter}9", day, null),
                StudyPickOf($"{letter}6", day, 120m) with { Ended = null },
                StudyPickOf($"{letter}7", StudyKnows, 120m),
            ];

            Directory.CreateDirectory(Path.Combine(folder, index));
            await SharedPicks.WriteAsync(
                Path.Combine(folder, index, "picks.json"),
                new SharedPicks(index, new DateOnly(2025, 12, 31), TestedAt, "FUND", [], [], [new SharedStrategy("pullback", "rule", 10, null, 0, null, null, [new SharedHalf("recent", null, [], picks, new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null)])]),
                CancellationToken.None);

            foreach (var pick in picks.Take(4))
            {
                store.Execute($"INSERT INTO membership (index_code, ticker, name, joined, \"left\", observed_at) VALUES ('{index}', '{pick.Ticker}', 'Name {pick.Ticker} Works Inc', '2020-01-02', NULL, '2026-09-01T00:00:00Z');");
                store.Execute($"INSERT INTO company (ticker, fetched_at, cik, sub_industry) VALUES ('{pick.Ticker}', '2026-01-05T23:00:00Z', '1', 'Tools');");
                store.Execute($"INSERT INTO member_reading (index_code, session_date, ticker, close, dollar_volume, company_value, state) VALUES ('{index}', '2025-02-27', '{pick.Ticker}', '50', '20000000', '{(pick.Ticker == "G0" ? 900 : pick.Ticker == "M1" ? 800 : 100)}', 'steady');");
            }
        }

        return (store, folder);
    }

    static TradeNewsStudy StudyOver(TemporaryStore store, INameNewsFeed news, IReadingModelFeed model, int most = TradeNewsStudy.MostCalls, CallClock? clock = null) =>
        new(news, () => news.Requests, model, LabellerSettings(store) with { KnowledgeCutoff = StudyKnows }, clock ?? new CallClock(TestedAt), store.DatabaseFile, store.Root, (_, _) => Task.CompletedTask, each: 2, shown: 4, most);

    [Fact]
    public async Task TheFirstTradesAreReadAloneAndNoneOfTheLaterHalfBeforeTheSuggestionsStand()
    {
        var (store, folder) = await StudyStoreAsync();

        using var held = store;

        // Each stock has one story two days before its buy and one planted at its open; the largest company's tags two of the industry.
        var stories = (from letter in new[] { ("G", 0), ("M", 1), ("S", 2) }
                       from one in Enumerable.Range(0, 4)
                       let bought = new DateOnly(2025, 3, 4).AddDays((7 * one) + letter.Item2)
                       let open = EquityBrief.Core.Judge.PickerMorning.OpenOf(bought, EquityBrief.Core.Time.SessionZones.ResolveSessionZone(EquityBrief.Core.Time.SessionZones.UnitedStates))
                       select (Ticker: letter.Item1 + one, Open: open)).ToDictionary(one => one.Ticker, one => new List<NewsArticle>
                       {
                           new(one.Open.AddDays(-2), $"Name {one.Ticker} Works sells more", $"https://example.invalid/{one.Ticker}/before", "example.invalid", [one.Ticker], "It said so.", [one.Ticker]),
                           new(one.Open, $"Name {one.Ticker} Works PLANTED AFTER THE BUY", $"https://example.invalid/{one.Ticker}/after", "example.invalid", [one.Ticker], "It fell.", [one.Ticker]),
                       });

        stories["S3"].Clear();
        stories["G0"].Add(new NewsArticle(new DateTimeOffset(2025, 3, 2, 12, 0, 0, TimeSpan.Zero), "Tool makers face a tariff", "https://example.invalid/tariff", "example.invalid", ["G0", "M2"], "A tariff on tools.", ["G0", "M2"]));

        var news = new StockNews(stories);
        var model = new StudyModel(StudyAnswersAll);
        var clock = new CallClock(TestedAt);
        var study = StudyOver(store, news, model, clock: clock);

        Assert.Equal((false, "news-study: no trade is drawn yet, so nothing is read. Draw them with 'news-study --draw <folder>'."), await study.ReadAsync(rest: false));
        Assert.Equal((true, "news-study: 12 trades drawn of 12 finished ones bought after 2025-01-31, 6 of them the earlier half and 4 to be read first."), await study.DrawAsync(folder));
        Assert.Equal((false, "news-study: 12 trades are drawn already, and a sample is drawn once."), await study.DrawAsync(folder));

        Assert.Equal(
            ["1|GSPC|G0|Name G0 Works Inc|M1|110|earlier", "2|MID|M0|Name M0 Works Inc|G0|110|earlier", "3|SML|S0|Name S0 Works Inc|G0|110|earlier", "4|GSPC|G1|Name G1 Works Inc|G0|90|earlier", "5|MID|M1|Name M1 Works Inc|G0|90|earlier", "6|SML|S1|Name S1 Works Inc|G0|90|earlier", "7|GSPC|G2|Name G2 Works Inc|G0|110|later"],
            Query(store, "SELECT number, index_code, ticker, company, industry_read_by, sale, half FROM news_study_trade WHERE number <= 7 ORDER BY number;"));

        // Nothing but the first is read, and the rest are refused until they are.
        Assert.Equal((false, "news-study: 4 of the first 4 trades are not read yet, and they are shown before any other is read."), await study.ReadAsync(rest: true));
        Assert.Empty(model.Asked);

        Assert.Equal((true, "news-study: 4 trades read. 40 of the 5,000 news calls are spent."), await study.ReadAsync(rest: false));
        Assert.Equal(Query(store, "SELECT number FROM news_study_trade WHERE shown_first = 1 ORDER BY number;"), Query(store, "SELECT number FROM news_study_answer ORDER BY number;"));
        Assert.Equal(4, model.Asked.Count);

        // The store itself refuses a later trade's answer and its story before the suggestions stand.
        const string Row = "INSERT INTO news_study_answer (study, asked, number, outcome, stories, industry, found, answer, cause, prompt_sha256, model, model_sha256, seconds, read_at, run_id) VALUES ('trades', 'news', {0}, 'answered', 0, 0, 0, '{1}', NULL, 'p', 'm', 's', 0, 'a', 'r');";

        Assert.Contains("no trade of the later half is read before the suggestions are written", Assert.Throws<SqliteException>(() => store.Execute(string.Format(null, Row.Replace("'{1}'", "'x'", StringComparison.Ordinal), 7))).Message, StringComparison.Ordinal);
        Assert.Contains("no trade of the later half", Assert.Throws<SqliteException>(() => store.Execute("INSERT INTO news_study_story (study, number, place, of_industry, story_key, title, source, published_at, before_at, text, held, read_at, run_id) VALUES ('trades', 7, 1, 0, 'k', 't', 's', '2025-01-01', '2025-01-02', '', 0, 'a', 'r');")).Message, StringComparison.Ordinal);
        Assert.Throws<SqliteException>(() => store.Execute("INSERT INTO news_study_story (study, number, place, of_industry, story_key, title, source, published_at, before_at, text, held, read_at, run_id) VALUES ('trades', 1, 90, 0, 'k', 't', 's', '2025-01-02', '2025-01-02', '', 0, 'a', 'r');"));

        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal((true, "news-study: 8 trades read. 120 of the 5,000 news calls are spent."), await study.ReadAsync(rest: true));

        // The suggestions were asked for once, over the earlier six alone and with how each ended, and stand before every later answer.
        var suggested = Assert.Single(model.Asked, request => request.Instruction == StudyIdeas.SuggestSystem);

        Assert.Equal(6, suggested.Text.Split("Ended: ").Length - 1);
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_answer WHERE number > 6 AND id < (SELECT id FROM news_study_answer WHERE asked = 'suggest');"));
        Assert.Equal(["news|12", "suggest|1", "suggestions|6"], Query(store, "SELECT asked, COUNT(*) FROM news_study_answer GROUP BY asked ORDER BY asked;"));
        Assert.Equal(6, model.Asked.TakeWhile(request => request != suggested).Count());

        // No other request was told how its trade ended, and nothing planted after a buy reached the model or the store.
        Assert.All(model.Asked.Where(request => request != suggested), request => Assert.DoesNotContain("Ended", request.Text, StringComparison.Ordinal));
        Assert.All(model.Asked, request => Assert.DoesNotContain("PLANTED", request.Text, StringComparison.Ordinal));
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_story WHERE title LIKE '%PLANTED%' OR published_at >= before_at;"));

        // The tariff reached the trades bought after it that its two companies' industry is read for, as the industry's; and the one with
        // no story of its own says how many it was handed.
        Assert.Equal(["1"], Query(store, "SELECT DISTINCT of_industry FROM news_study_story WHERE title = 'Tool makers face a tariff';"));
        Assert.Equal(["answered|0|1"], Query(store, "SELECT outcome, stories, industry FROM news_study_answer WHERE asked = 'news' AND number = (SELECT number FROM news_study_trade WHERE ticker = 'S3');"));

        // What is stored is read once: started again it asks nothing.
        var (requests, asked) = (news.Requests, model.Asked.Count);

        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal((true, "news-study: 0 trades read. 120 of the 5,000 news calls are spent."), await study.ReadAsync(rest: true));
        Assert.Equal((requests, asked), (news.Requests, model.Asked.Count));

        foreach (var table in new[] { "news_study_trade", "news_study_call", "news_study_story", "news_study_answer" })
        {
            Assert.Throws<SqliteException>(() => store.Execute($"UPDATE {table} SET run_id = 'x';"));
            Assert.Throws<SqliteException>(() => store.Execute($"DELETE FROM {table};"));
        }

        // Written to one file, with the count only once the whole later half is read.
        var file = Path.Combine(store.Root, "study.json");

        Assert.Equal((true, $"news-study: 12 of 12 trades written to {file}."), await study.WriteAsync(file));

        using var written = JsonDocument.Parse(await File.ReadAllTextAsync(file));

        Assert.Equal((12, 12, 120), (written.RootElement.GetProperty("drawn").GetInt32(), written.RootElement.GetProperty("read").GetInt32(), written.RootElement.GetProperty("spent").GetInt32()));
        Assert.Equal((6, 3), (written.RootElement.GetProperty("found")[0].GetProperty("covers").GetInt32(), written.RootElement.GetProperty("found")[0].GetProperty("won").GetInt32()));
        Assert.Equal(
            Query(store, "SELECT number FROM news_study_trade WHERE shown_first = 1 ORDER BY number;"),
            written.RootElement.GetProperty("trades").EnumerateArray().Where(trade => trade.GetProperty("first").GetBoolean()).Select(trade => trade.GetProperty("number").GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal("Sales rose.", written.RootElement.GetProperty("trades")[0].GetProperty("answer").GetProperty("happened").GetString());
        Assert.Equal(0.1, written.RootElement.GetProperty("trades")[0].GetProperty("made").GetDouble(), 12);
    }

    // A run ends for a scheduled one with nothing of the trade it was at stored, for a provider that refuses, and at the calls named; each
    // request is written down before it is asked, one that was never answered among them.
    [Fact]
    public async Task AStudyGivesWayAndCountsEachCallBeforeItIsAskedAndStopsAtTheNumberNamed()
    {
        var (store, folder) = await StudyStoreAsync();

        using var held = store;

        var model = new StudyModel(StudyAnswersAll);
        var quiet = new StockNews(new Dictionary<string, List<NewsArticle>>());

        await StudyOver(store, quiet, model).DrawAsync(folder);

        Directory.CreateDirectory(Path.Combine(store.Root, RunningWork.FolderName));

        using (new FileStream(Path.Combine(store.Root, RunningWork.FolderName, "nightly-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose))
        {
            Assert.Equal((false, "news-study: 0 trades read, then it ended: the night runs, so run it again once that has finished. 0 of the 5,000 news calls are spent."), await StudyOver(store, quiet, model, clock: new CallClock(TestedAt.AddMinutes(1))).ReadAsync(rest: false));
        }

        var refusing = new StockNews(new Dictionary<string, List<NewsArticle>>()) { Fails = _ => new ProviderRefusal("the provider refused", transient: false) };

        Assert.Equal((false, "news-study: 0 trades read, then it ended: the news provider did not answer: the provider refused. 5 of the 5,000 news calls are spent."), await StudyOver(store, refusing, model, clock: new CallClock(TestedAt.AddMinutes(2))).ReadAsync(rest: false));
        Assert.Equal(["trades|5"], Query(store, "SELECT study, calls FROM news_study_call;"));
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM news_study_answer;"));

        // Seventy named and fifty of them kept: twenty may be asked, five are spent, and so one trade's two requests and one more fit.
        Assert.Equal((false, "news-study: 1 trades read, then it ended: the 70 news calls are spent but the 50 kept for a request asked again. 20 of the 70 news calls are spent."), await StudyOver(store, quiet, model, most: 70, clock: new CallClock(TestedAt.AddMinutes(3))).ReadAsync(rest: false));
        Assert.Equal(["no news|0|0"], Query(store, "SELECT outcome, stories, industry FROM news_study_answer;"));
        Assert.Empty(model.Asked);

        // An answer code cannot read is asked for once more and then stands as unreadable, so its trade stays in the count.
        var stories = Enumerable.Range(0, 4).SelectMany(one => new[] { "G" + one, "M" + one, "S" + one }).ToDictionary(ticker => ticker, ticker => new List<NewsArticle> { new(new DateTimeOffset(2025, 3, 2, 12, 0, 0, TimeSpan.Zero), $"Name {ticker} Works sells more", "https://example.invalid/" + ticker, "example.invalid", [ticker], "It said so.", [ticker]) });
        var mute = new StudyModel(_ => "nothing to read");

        Assert.Equal((true, "news-study: 3 trades read. 50 of the 5,000 news calls are spent."), await StudyOver(store, new StockNews(stories), mute, clock: new CallClock(TestedAt.AddMinutes(4))).ReadAsync(rest: false));
        Assert.Equal(["unreadable|the model's answer could not be read|3"], Query(store, "SELECT outcome, cause, COUNT(*) FROM news_study_answer WHERE outcome <> 'no news' GROUP BY outcome, cause;"));
        Assert.Equal(6, mute.Asked.Count);

        // Fifty spent and eighty more: two of the earlier half and two of the later are read, and with two of six the file counts nothing yet.
        var file = Path.Combine(store.Root, "part.json");

        Assert.Equal((false, "news-study: 4 trades read, then it ended: the 140 news calls are spent but the 50 kept for a request asked again. 90 of the 140 news calls are spent."), await StudyOver(store, quiet, model, most: 140, clock: new CallClock(TestedAt.AddMinutes(5))).ReadAsync(rest: true));
        Assert.Equal((true, $"news-study: 8 of 12 trades written to {file}."), await StudyOver(store, quiet, model).WriteAsync(file));

        using var part = JsonDocument.Parse(await File.ReadAllTextAsync(file));

        Assert.Equal(2, part.RootElement.GetProperty("trades").EnumerateArray().Count(trade => trade.GetProperty("half").GetString() == "later"));
        Assert.Single(part.RootElement.GetProperty("ideas").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, part.RootElement.GetProperty("found").ValueKind);
    }

    // A request the provider had to be asked twice more for is counted three times. What the store holds already is handed over as it
    // holds it, a story the provider returns again under another title among them, and a stock whose thirty days the store holds whole is
    // not asked for at all. An answer cut off at its length is no answer, however well it reads.
    [Fact]
    public async Task ARequestAskedAgainIsCountedAgainAndWhatTheStoreHoldsIsReadFromIt()
    {
        var (store, folder) = await StudyStoreAsync();

        using var held = store;

        var model = new StudyModel(StudyAnswersAll);
        var clock = new CallClock(TestedAt);
        var returned = new StockNews(Enumerable.Range(0, 4).SelectMany(one => new[] { "G" + one, "M" + one, "S" + one }).ToDictionary(ticker => ticker, ticker => new List<NewsArticle> { new(new DateTimeOffset(2025, 3, 2, 12, 0, 0, TimeSpan.Zero), $"Name {ticker} Works sells more than it said", "https://example.invalid/" + ticker, "example.invalid", [ticker], "It said so.", [ticker]) }));

        TradeNewsStudy Study(IReadingModelFeed feed) =>
            new(returned, () => returned.Requests * 3, feed, LabellerSettings(store) with { KnowledgeCutoff = StudyKnows }, clock, store.DatabaseFile, store.Root, (_, _) => Task.CompletedTask, each: 2, shown: 4);

        void Stored(string ticker, string day) =>
            store.Execute($"INSERT INTO news_article (ticker, article_id, link, title, source, published_at, text, length, admissibility, session_date) VALUES ('{ticker}', '{ticker}{day}', 'https://example.invalid/{ticker}', 'Name {ticker} Works sells more', 'wire', '{day}T12:00:00Z', 'It said so.', 11, 'accepted', '{day}');");

        await Study(model).DrawAsync(folder);

        foreach (var ticker in Query(store, "SELECT ticker FROM news_study_trade;"))
        {
            Stored(ticker, "2025-03-02");
        }

        Assert.Equal((true, "news-study: 4 trades read. 120 of the 5,000 news calls are spent."), await Study(new StudyModel(StudyAnswersAll, ReleaseAnswers.BudgetReached)).ReadAsync(rest: false));
        Assert.Equal(["trades|10|8", "trades|5|8"], Query(store, "SELECT study, calls, COUNT(*) FROM news_study_call GROUP BY study, calls ORDER BY calls DESC;"));
        Assert.Equal(["unreadable|cut off at the budget|1|4"], Query(store, "SELECT outcome, cause, stories, COUNT(*) FROM news_study_answer GROUP BY outcome, cause, stories;"));
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_story WHERE of_industry = 0 AND (held = 0 OR title NOT LIKE '%sells more');"));

        // With a first stored day before every window the rest are read without a request.
        Stored("OLD", "2025-01-02");
        clock.Advance(TimeSpan.FromMinutes(1));

        var asked = returned.Asked.Count;

        Assert.Equal((true, "news-study: 8 trades read. 120 of the 5,000 news calls are spent."), await Study(model).ReadAsync(rest: true));
        Assert.Equal(asked, returned.Asked.Count);
        Assert.Equal(["answered|1|8"], Query(store, "SELECT outcome, stories, COUNT(*) FROM news_study_answer WHERE asked = 'news' AND outcome = 'answered' GROUP BY outcome, stories;"));
    }
}
