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
// its draw to its counts over a store, each trade beside its index's fund and the later half read only once the suggestions stand.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
// see: The news study reads a trade's news up to the open of the day it was bought, and its industry's through the largest other company of it
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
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

        string[] Own(int most) => [.. StudyStories.Own(found, [("AAA", "Acme Works Inc")], members, bought, open, most).Select(story => story.Title)];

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
        var own = StudyStories.Own(found, [("AAA", "Acme Works Inc")], members, bought, open);
        var industry = StudyStories.Industry(largest, new HashSet<string> { "AAA", "BBB", "CCC" }, own, bought, open);

        Assert.Equal(["Three makers face a tariff", "Two makers lower prices"], industry.Select(story => story.Title));
        Assert.All(industry, story => Assert.Equal(StudyStory.Industry, story.Of));
        Assert.All(own, story => Assert.Equal(StudyStory.Company, story.Of));
        Assert.Single(StudyStories.Industry(largest, new HashSet<string> { "AAA", "BBB", "CCC" }, own, bought, open, most: 1));
    }

    static StudyStory StudyStoryOf(string title, DateTimeOffset at, string text, string of) => new(title, at, text, "wire", of);

    [Fact]
    public void TheModelIsAskedTheSevenQuestionsWithNoWordOfHowTheTradeEndedAndAnAnswerOutsideTheListsIsRefused()
    {
        var (june2, june9) = (new DateTimeOffset(2025, 6, 2, 9, 0, 0, TimeSpan.Zero), new DateTimeOffset(2025, 6, 9, 9, 0, 0, TimeSpan.Zero));
        var day = new DateOnly(2025, 6, 10);

        StudyStory[] stories =
        [
            StudyStoryOf("The Fed waits", june9, new string('y', 600), StudyStory.Market),
            StudyStoryOf("A tariff on tools", june2, new string('x', 1300), StudyStory.Industry),
            StudyStoryOf("Acme  Works\nbeats", june9, "Sales rose.", StudyStory.Company),
            StudyStoryOf("A plant opens", june2, "It opened.", StudyStory.Company),
        ];

        // The stories are read in the order they came out, whichever was handed first; the company's and its industry's carry their
        // numbers on from one another and the market's carry none.
        Assert.Equal(
            "Company: Acme Works Inc (AAA)\nIndustry: Machinery\nDay: 2025-06-10\n\nThe company's news:\n1. [2 Jun 2025] A plant opens\nIt opened.\n\n2. [9 Jun 2025] Acme Works beats\nSales rose.\n\n\nThe industry's news:\n3. [2 Jun 2025] A tariff on tools\n" + new string('x', 1200)
            + "\n\n\nThe market's news:\n[9 Jun 2025] The Fed waits\n" + new string('y', 500) + "\n\n",
            StudyQuestion.Prompt("Acme Works Inc", "AAA", "Machinery", day, stories));
        Assert.Equal(["A plant opens", "Acme  Works\nbeats", "A tariff on tools", "The Fed waits"], StudyQuestion.InOrder(stories).Select(story => story.Title));
        Assert.Equal(3, StudyQuestion.Numbered(stories));
        Assert.EndsWith("The industry's news:\nNone was published.\n\nThe market's news:\nNone was published.\n", StudyQuestion.Prompt("Acme Works Inc", "AAA", null, day, [stories[2]]), StringComparison.Ordinal);
        Assert.Equal(3, StudyQuestion.Schema(3)["properties"]!["story"]!["maximum"]!.GetValue<int>());

        const string Well = "{\"story\":2,\"happened\":\"Sales rose.\",\"new\":\"new\",\"expected\":\"better than expected\",\"profits\":\"more profit\",\"for\":\"months\",\"affects\":[\"a rival\",\"a rival\"],\"cause\":\"the company\",\"market\":\"It feared tariffs.\",\"mood\":\"worried\",\"helps\":\"it hurts this company\"}";

        var (answer, none) = StudyQuestion.Read(Well, 3);

        Assert.Null(none);
        Assert.Equal((2, "Sales rose.", "new", "better than expected", "more profit", "months", "the company"), (answer!.Story, answer.Happened, answer.New, answer.Expected, answer.Profits, answer.For, answer.Cause));
        Assert.Equal(("It feared tariffs.", "worried", "it hurts this company"), (answer.Market, answer.Mood, answer.Helps));
        Assert.Equal(["a rival"], answer.Affects);
        Assert.Equal(0, StudyQuestion.Read(Well.Replace("\"story\":2", "\"story\":0", StringComparison.Ordinal), 0).Answer!.Story);

        foreach (var (was, now, why) in new[]
        {
            ("\"story\":2", "\"story\":4", "the model named a story that was not handed over"),
            ("\"story\":2", "\"story\":-1", "the model named a story that was not handed over"),
            ("\"story\":2", "\"story\":\"2\"", "the model named a story that was not handed over"),
            ("Sales rose.", "  ", "the model said nothing of what happened"),
            ("It feared tariffs.", " ", "the model said nothing of the market"),
            ("\"new\":\"new\"", "\"new\":\"fresh\"", "the model gave an answer outside the lists"),
            ("better than expected", "much better", "the model gave an answer outside the lists"),
            ("more profit", "riches", "the model gave an answer outside the lists"),
            ("months", "a day", "the model gave an answer outside the lists"),
            ("\"cause\":\"the company\"", "\"cause\":\"luck\"", "the model gave an answer outside the lists"),
            ("worried", "calm", "the model gave an answer outside the lists"),
            ("it hurts this company", "a little", "the model gave an answer outside the lists"),
            ("\"a rival\",\"a rival\"", "\"a friend\"", "the model named someone outside the list"),
            ("\"a rival\",\"a rival\"", "", "the model named someone outside the list"),
            (Well, "not an answer", "the model's answer could not be read"),
        })
        {
            Assert.Equal((null, why), StudyQuestion.Read(Well.Replace(was, now, StringComparison.Ordinal), 3));
        }

        // Every question takes "the news does not say", and the questions themselves ask for it.
        Assert.All(
            new[] { StudyQuestion.IsNew, StudyQuestion.AgainstExpected, StudyQuestion.ProfitsChange, StudyQuestion.Lasting, StudyQuestion.Others, StudyQuestion.Causes, StudyQuestion.Moods, StudyQuestion.Helping },
            list => Assert.Contains(StudyQuestion.NotSaid, list));
        Assert.Contains("do not say how the shares did afterwards", StudyQuestion.System, StringComparison.Ordinal);
    }

    const string StudyDays = "days between the main story and the buy";

    static readonly StudyAnswer StudyAnsweredWell = new(1, "Sales rose.", "new", "better than expected", "more profit", "months", ["a rival"], "the company", "It feared tariffs.", "worried", "it hurts this company");

    const string StudyAnsweredLine = "What happened: Sales rose. New: new. Against what was expected: better than expected. Profits: more profit, for: months. Affects: a rival. Cause: the company. The market: It feared tariffs. It was: worried. For this company: it hurts this company.";

    const string StudyFiguresLine = "Figures: days between the main story and the buy: 24; the stock since the main story, in per cent: +1.5; the stock over the 30 days before, in per cent: -2.0; the fund over the 30 days before, in per cent: +3.0; the stock less the fund over the 30 days before, in points: -5.0.";

    [Fact]
    public void AtMostTenSuggestionsAreReadEachOnceAndEachIsAskedOfALaterTradeWithoutItsEnd()
    {
        static string Said(params (string Words, string Question, string Figure, string Way, object? Level, string With)[] ideas) =>
            JsonSerializer.Serialize(new { suggestions = ideas.Select(idea => new Dictionary<string, object?> { ["words"] = idea.Words, ["question"] = idea.Question, ["figure"] = idea.Figure, ["way"] = idea.Way, ["level"] = idea.Level, ["yes_goes_with"] = idea.With }) });

        static (string, string, string, string, object?, string) Plain(string words, string question, string with) => (words, question, "none", "at least", 0, with);

        var (ideas, none) = StudyIdeas.ReadSuggestions(Said(
            Plain("Orders grew.", "Did its orders grow?", "the winners"),
            ("The story was old.", "Was the main story ten days old?", StudyDays, "at least", 10, "the losers"),
            Plain("A rate rose.", "Did interest rates rise?", "the losers"),
            Plain("Again.", "Did its orders grow?", "the losers")));

        Assert.Null(none);
        Assert.Equal(
            [
                new StudyIdea(1, "Orders grew.", "Did its orders grow?", true),
                new StudyIdea(2, "The story was old.", "Was the main story ten days old?", false) { By = new StudyMeasure(StudyDays, AtLeast: true, 10) },
                new StudyIdea(3, "A rate rose.", "Did interest rates rise?", false),
            ],
            ideas);

        Assert.Equal("the model's suggestions could not be read", StudyIdeas.ReadSuggestions(Said([.. Enumerable.Range(1, 11).Select(at => Plain("w", $"q{at}", "the winners"))])).Cause);
        Assert.Equal(10, StudyIdeas.ReadSuggestions(Said([.. Enumerable.Range(1, 10).Select(at => Plain("w", $"q{at}", "the winners"))])).Ideas.Count);
        Assert.Equal("a suggestion lacks its words, its question or whom it goes with", StudyIdeas.ReadSuggestions(Said(Plain("w", "q", "both"))).Cause);
        Assert.Equal("a suggestion lacks its words, its question or whom it goes with", StudyIdeas.ReadSuggestions(Said(Plain("w", " ", "the winners"))).Cause);
        Assert.Equal("the model's suggestions could not be read", StudyIdeas.ReadSuggestions("nothing").Cause);

        foreach (var (figure, way, level) in new (string, string, object?)[] { ("what the fund made after", "at least", 1), (StudyDays, "about", 1), (StudyDays, "under", null) })
        {
            Assert.Equal("a suggestion resting on a figure lacks the figure or its level", StudyIdeas.ReadSuggestions(Said(("w", "q", figure, way, level, "the winners"))).Cause);
        }

        // Asked of a later trade: its news, what was answered of it, its figures and the questions that rest on none of them, and nothing
        // of its end or of what the fund made over its days.
        var facts = new StudyFacts(24, 0.015, -0.02, 0.03);

        Assert.Equal(
            $"the news\nThe trade: index S&P 500, rule: Breakout.\nWhat was answered of the news: {StudyAnsweredLine}\n{StudyFiguresLine}\n\nQuestions:\n1. Did its orders grow?\n2. Did interest rates rise?\n",
            StudyIdeas.AskPrompt("the news", "S&P 500", "Breakout", StudyAnsweredWell, facts, [ideas[0], ideas[2]]));
        Assert.Equal(["yes", "no"], StudyIdeas.ReadAnswers("{\"answers\":[\"yes\",\"no\"]}", 2).Answers);
        Assert.Equal("the model's answers could not be read", StudyIdeas.ReadAnswers("{\"answers\":[\"yes\"]}", 2).Cause);
        Assert.Equal("the model's answers could not be read", StudyIdeas.ReadAnswers("{\"answers\":[\"yes\",\"perhaps\"]}", 2).Cause);

        // The one resting on a figure is answered by code from the figure, at its own place among the others.
        Assert.Equal(["yes", "yes", "no"], StudyIdeas.Answered(ideas, facts, ["yes", "no"]));
        Assert.Equal(["yes", "no", "no"], StudyIdeas.Answered(ideas, facts with { StoryDays = 9 }, ["yes", "no"]));
        Assert.Equal(["yes", "yes", "no"], StudyIdeas.Answered(ideas, facts with { StoryDays = 10 }, ["yes", "no"]));
        Assert.Equal(["yes", StudyQuestion.NotSaid, "no"], StudyIdeas.Answered(ideas, facts with { StoryDays = null }, ["yes", "no"]));
        Assert.Equal(
            ["no", "yes", "yes", "no", "yes"],
            [
                StudyIdeas.ByFigure(new StudyMeasure(StudyFigures.StoryDays, AtLeast: false, 24), facts),
                StudyIdeas.ByFigure(new StudyMeasure(StudyFigures.SinceStory, AtLeast: true, 1), facts),
                StudyIdeas.ByFigure(new StudyMeasure(StudyFigures.Before, AtLeast: false, 0), facts),
                StudyIdeas.ByFigure(new StudyMeasure(StudyFigures.FundBefore, AtLeast: true, 3.5), facts),
                StudyIdeas.ByFigure(new StudyMeasure(StudyFigures.LessFund, AtLeast: false, -4), facts),
            ]);

        // The earlier half is shown with how each trade ended and how far ahead or behind its fund it was, a trade without news among them.
        Assert.Equal(
            $"Trade 1. S&P 500. Rule: Breakout. Industry: Machinery. Stories of its own: 3.\n{StudyAnsweredLine}\n{StudyFiguresLine}\nEnded: +12.5%. The fund over the same days: +15.0%. 2.5 points behind the fund.\n\n" +
            "Trade 2. S&P 600. Rule: Quality. Industry: not known. Stories of its own: 0.\nNothing could be read of its news.\nFigures: days between the main story and the buy: not known; the stock since the main story, in per cent: not known; the stock over the 30 days before, in per cent: not known; the fund over the 30 days before, in per cent: not known; the stock less the fund over the 30 days before, in points: not known.\nEnded: -4.0%. The fund over the same days: -5.0%. 1.0 points ahead of the fund.\n\n" +
            $"Trade 3. S&P 500. Rule: Breakout. Industry: Machinery. Stories of its own: 3.\n{StudyAnsweredLine}\n{StudyFiguresLine}\nEnded: +12.5%. The fund over the same days: not known.\n\n",
            StudyIdeas.SuggestPrompt(
            [
                new StudyShown("S&P 500", "Breakout", "Machinery", 3, StudyAnsweredWell, facts, 0.125, 0.15),
                new StudyShown("S&P 600", "Quality", null, 0, null, new StudyFacts(null, null, null, null), -0.04, -0.05),
                new StudyShown("S&P 500", "Breakout", "Machinery", 3, StudyAnsweredWell, facts, 0.125, null),
            ]));
    }

    // Twenty trades of a later half, ten that made 10% and ten that lost 10%, whose fund made 8% over the days of those that made money
    // and lost 8% over the others', so each winner was ahead of it by 2 points and each loser behind by 2. The first suggestion covers
    // ten of them, eight of which made money: of the 184,756 ways to pick ten of twenty, 2,126 hold eight or more of the ten, which is
    // 0.011507, and with three tried 0.034521. The second covers nine, one short of the fewest; the third covers ten with five of each,
    // which luck alone does in more than half the picks.
    [Fact]
    public void EachSuggestionIsCountedOnTheLaterHalfByCodeWithItsChanceOfLuckAndHowManyWereTried()
    {
        StudyIdea[] ideas = [new(1, "a", "a?", true), new(2, "b", "b?", true), new(3, "c", "c?", false)];

        StudyLater[] later =
        [
            .. Enumerable.Range(0, 20).Select(at => new StudyLater(
                StudyTradeOf("GSPC", $"T{at}", new DateOnly(2026, 1, 5).AddDays(at), at < 10 ? 110m : 90m),
                at < 10 ? 0.08 : -0.08,
                [at is < 8 or 10 or 11 ? "yes" : at % 2 == 0 ? "no" : StudyQuestion.NotSaid, at < 9 ? "yes" : "no", at % 2 == 0 ? "yes" : "no"])),
        ];

        var found = StudyCheck.Of(ideas, later);

        Assert.Equal((10, 8, 10, 2), (found[0].Covered.Trades, found[0].Covered.Won, found[0].Others.Trades, found[0].Others.Won));
        Assert.Equal(0.06, found[0].Covered.Average!.Value, 12);
        Assert.Equal(-0.06, found[0].Others.Average!.Value, 12);
        Assert.Equal(3 * 2126.0 / 184756.0, found[0].Chance!.Value, 9);
        Assert.True(found[0].Holds);

        // Against the fund the same eight of ten were ahead, by just over a point on average, and what the fund made is most of the twelve
        // points between the two sides, so the suggestion picks out the weeks the market rose in.
        Assert.Equal((8, 2), (found[0].Covered.Ahead, found[0].Others.Ahead));
        Assert.Equal(0.048, found[0].Covered.Fund!.Value, 12);
        Assert.Equal(-0.048, found[0].Others.Fund!.Value, 12);
        Assert.Equal(0.012, found[0].Covered.AheadBy!.Value, 12);
        Assert.Equal(-0.012, found[0].Others.AheadBy!.Value, 12);
        Assert.Equal(3 * 2126.0 / 184756.0, found[0].AheadChance!.Value, 9);
        Assert.True(found[0].HoldsAgainstTheFund);
        Assert.True(found[0].OfTheMarket);

        Assert.Equal((9, 9, 11, 1), (found[1].Covered.Trades, found[1].Covered.Won, found[1].Others.Trades, found[1].Others.Won));
        Assert.True(found[1].TooFew);
        Assert.False(found[1].Holds);

        Assert.Equal((10, 5, 10, 5), (found[2].Covered.Trades, found[2].Covered.Won, found[2].Others.Trades, found[2].Others.Won));
        Assert.Equal(1.0, found[2].Chance);
        Assert.False(found[2].Holds);
        Assert.False(found[2].OfTheMarket);

        // A fund that made 12% while the winners made 10, and lost 12 while the others lost 10: the eight that made money were behind it, so
        // the suggestion holds by money and not against the fund. All but the 101 ways to hold none or one of the ten ahead hold two or more.
        StudyLater[] With(Func<int, double?> fund) => [.. later.Select((one, at) => one with { FundMade = fund(at) })];

        var behind = StudyCheck.Of([ideas[0]], With(at => at < 10 ? 0.12 : -0.12))[0];

        Assert.Equal((2, 8, true, false), (behind.Covered.Ahead, behind.Others.Ahead, behind.Holds, behind.HoldsAgainstTheFund));
        Assert.Equal(1 - (101.0 / 184756.0), behind.AheadChance!.Value, 9);

        // Far ahead on average through one trade alone, where only three of the ten beat the fund and eight of the others did, is not held
        // up against it; and a trade level with its fund is not ahead of it.
        var once = StudyCheck.Of([ideas[0]], With(at => at == 7 ? -0.5 : at < 10 ? 0.12 : -0.12))[0];

        Assert.Equal((3, 8, true, false), (once.Covered.Ahead, once.Others.Ahead, once.Holds, once.HoldsAgainstTheFund));
        Assert.True(once.Covered.AheadBy > once.Others.AheadBy);

        var level = StudyCheck.Of([ideas[0]], With(at => later[at].Trade.Made))[0];

        Assert.Equal((0, 0), (level.Covered.Ahead, level.Others.Ahead));

        // A fund that stood still leaves the whole difference to the stocks, and one that made just under half of it does too.
        Assert.False(StudyCheck.Of([ideas[0]], With(_ => 0.0))[0].OfTheMarket);
        Assert.False(StudyCheck.Of([ideas[0]], With(at => at < 10 ? 0.049 : -0.049))[0].OfTheMarket);
        Assert.True(StudyCheck.Of([ideas[0]], With(at => at < 10 ? 0.051 : -0.051))[0].OfTheMarket);
        Assert.False(StudyCheck.Of([ideas[0]], With(at => at < 10 ? -0.08 : 0.08))[0].OfTheMarket);

        // One covered trade whose fund is not known leaves nine beside it, one short of the fewest, and the count by money as it was.
        var unknown = StudyCheck.Of([ideas[0]], With(at => at == 0 ? null : at < 10 ? 0.08 : -0.08))[0];

        Assert.Equal((10, 7, null), (unknown.Covered.Trades, unknown.Covered.Ahead, unknown.AheadChance));
        Assert.Equal(2126.0 / 184756.0, unknown.Chance!.Value, 9);

        // The same eight of ten is no evidence for a suggestion that goes with the losers: all but the 101 ways to hold nine or ten hold
        // eight or fewer.
        var losers = StudyCheck.Of([ideas[0] with { WithWinners = false }], later);

        Assert.Equal(1 - (101.0 / 184756.0), losers[0].Chance!.Value, 9);
        Assert.False(losers[0].Holds);
        Assert.False(losers[0].HoldsAgainstTheFund);
        Assert.Equal(1.0, StudyCheck.ByLuck(20, 10, 10, 0, atLeast: true), 9);

        // Eleven covered leave nine, one short of the fewest.
        static StudyLater Later(int at, decimal sale, bool covered) =>
            new(StudyTradeOf("GSPC", $"T{at}", new DateOnly(2026, 1, 5).AddDays(at), sale), 0.0, [covered ? "yes" : "no"]);

        var most = StudyCheck.Of([ideas[0]], [.. Enumerable.Range(0, 20).Select(at => Later(at, at < 10 ? 110m : 90m, at < 11))]);

        Assert.Equal((11, 9, null), (most[0].Covered.Trades, most[0].Others.Trades, most[0].Chance));

        // Five of twenty made money and the suggestion covers all five among its ten: of the 184,756 ways to pick ten of the twenty, 3,003
        // hold them all, however many a half of the sample is drawn to win.
        var few = StudyCheck.Of([ideas[0]], [.. Enumerable.Range(0, 20).Select(at => Later(at, at < 5 ? 110m : 90m, at < 10))]);

        Assert.Equal(3003.0 / 184756.0, few[0].Chance!.Value, 9);
        Assert.True(few[0].Holds);

        // Nine of its ten made 1% and one lost half, where nine of the others lost 1% and one made half: rarer than one in twenty by count,
        // and it does not hold, since its trades lost money on average and the others made it.
        var against = StudyCheck.Of([ideas[0]], [.. Enumerable.Range(0, 20).Select(at => Later(at, at < 9 ? 101m : at == 9 ? 50m : at == 10 ? 150m : 99m, at < 10))]);

        Assert.Equal((9, 1, 101.0 / 184756.0), (against[0].Covered.Won, against[0].Others.Won, Math.Round(against[0].Chance!.Value * 184756) / 184756.0));
        Assert.Equal((-0.041, 0.041), (Math.Round(against[0].Covered.Average!.Value, 9), Math.Round(against[0].Others.Average!.Value, 9)));
        Assert.False(against[0].Holds);
        Assert.False(against[0].HoldsAgainstTheFund);

        // One that covers nothing has no average and no chance.
        var none = StudyCheck.Of([ideas[0]], [.. later.Select(one => one with { Answers = ["no"] })]);

        Assert.Equal((0, null, null), (none[0].Covered.Trades, none[0].Covered.Average, none[0].Chance));
        Assert.False(none[0].OfTheMarket);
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

    const string StudySaid = "{\"story\":1,\"happened\":\"Sales rose.\",\"new\":\"new\",\"expected\":\"better than expected\",\"profits\":\"more profit\",\"for\":\"months\",\"affects\":[\"nobody else\"],\"cause\":\"the company\",\"market\":\"It feared tariffs.\",\"mood\":\"worried\",\"helps\":\"it does neither\"}";

    // Two suggestions, one asked of the model and one that rests on how old the main story was, which code answers.
    const string StudySuggested = "{\"suggestions\":[{\"words\":\"Sales rose.\",\"question\":\"Did sales rise?\",\"figure\":\"none\",\"way\":\"at least\",\"level\":0,\"yes_goes_with\":\"the winners\"},{\"words\":\"The story was old.\",\"question\":\"Was the main story ten days old?\",\"figure\":\"" + StudyDays + "\",\"way\":\"at least\",\"level\":10,\"yes_goes_with\":\"the losers\"}]}";

    static string StudyAnswersAll(ReadingRequest request) =>
        request.Instruction == StudyQuestion.System ? StudySaid : request.Instruction == StudyIdeas.SuggestSystem ? StudySuggested : "{\"answers\":[\"yes\"]}";

    static SharedPick StudyPickOf(string ticker, DateOnly? bought, decimal? sale, decimal buy = 100m) =>
        new(ticker, new DateOnly(2025, 3, 3), bought, bought is null ? null : buy, 90m, sale is null ? null : bought!.Value.AddDays(15), sale, 1, null, true, null, null, null, null, "Machinery", null, []);

    // Three indexes of four finished trades each, two that made money and two that lost, a week apart, each index of its own strategy; the
    // saved orders hold beside them one never bought, one still held, one part sold and not ended, and one bought before the model's
    // knowledge ends.
    static async Task<(TemporaryStore Store, string Folder)> StudyStoreAsync()
    {
        var store = new TemporaryStore().Migrated();
        var folder = Path.Combine(store.Root, "orders");
        var day = new DateOnly(2025, 3, 4);

        foreach (var (index, letter, at, family) in new[] { ("GSPC", "G", 0, "pullback"), ("MID", "M", 1, "quality"), ("SML", "S", 2, "improving") })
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
                new SharedPicks(index, new DateOnly(2025, 12, 31), TestedAt, "FUND", [], [], [new SharedStrategy(family, "rule", 10, null, 0, null, null, [new SharedHalf("recent", null, [], picks, new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null)])]),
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

    // The closes of every weekday from Monday 20 January 2025, each a dollar over the one before: the twelve stocks' from 100, and their
    // indexes' funds' from 500, 300 and 100.
    static void StudyClosesStored(TemporaryStore store)
    {
        var days = Enumerable.Range(0, 100).Select(day => new DateOnly(2025, 1, 20).AddDays(day)).Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday).ToArray();

        foreach (var (fund, from) in new[] { ("SPY", 500), ("IJH", 300), ("IJR", 100) })
        {
            store.Execute($"INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES {string.Join(", ", days.Select((day, at) => FormattableString.Invariant($"('{fund}', '{day:yyyy-MM-dd}', '{from + at}', '{from + at}', '{from + at}', '{from + at}', 'r')")))};");
        }

        foreach (var ticker in new[] { "G", "M", "S" }.SelectMany(letter => Enumerable.Range(0, 4).Select(one => letter + one)))
        {
            store.Execute($"INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES {string.Join(", ", days.Select((day, at) => FormattableString.Invariant($"('{ticker}', '{day:yyyy-MM-dd}', '{100 + at}', '{100 + at}', '{100 + at}', '{100 + at}', '{100 + at}', 1000, 'r')")))};");
        }
    }

    static TradeNewsStudy StudyOver(TemporaryStore store, INameNewsFeed news, IReadingModelFeed model, int most = TradeNewsStudy.MostCalls, CallClock? clock = null) =>
        new(news, () => news.Requests, model, LabellerSettings(store) with { KnowledgeCutoff = StudyKnows }, clock ?? new CallClock(TestedAt), store.DatabaseFile, store.Root, (_, _) => Task.CompletedTask, each: 2, shown: 4, most);

    static async Task<string> StudyTickersFileAsync(TemporaryStore store, params StudyTicker[] looked)
    {
        var file = Path.Combine(store.Root, "tickers.json");

        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(looked));

        return file;
    }

    static StudyTicker[] StudyNoneEarlier() => [.. new[] { "G", "M", "S" }.SelectMany(letter => Enumerable.Range(0, 4).Select(one => new StudyTicker(letter + one, null, null, null, null, "looked up")))];

    [Fact]
    public async Task EveryTradeIsReadBesideItsFundAndNoneOfTheLaterHalfBeforeTheSuggestionsStand()
    {
        var (store, folder) = await StudyStoreAsync();

        using var held = store;

        StudyClosesStored(store);

        // Each stock has one story two days before its buy and one planted at its open; the largest company's tags two of the industry. The
        // last one's own ticker has none, since it traded as OLDS until 10 March.
        var zone = EquityBrief.Core.Time.SessionZones.ResolveSessionZone(EquityBrief.Core.Time.SessionZones.UnitedStates);
        var stories = (from letter in new[] { ("G", 0), ("M", 1), ("S", 2) }
                       from one in Enumerable.Range(0, 4)
                       let open = EquityBrief.Core.Judge.PickerMorning.OpenOf(new DateOnly(2025, 3, 4).AddDays((7 * one) + letter.Item2), zone)
                       select (Ticker: letter.Item1 + one, Open: open)).ToDictionary(one => one.Ticker, one => new List<NewsArticle>
                       {
                           new(one.Open.AddDays(-2), $"Name {one.Ticker} Works sells more", $"https://example.invalid/{one.Ticker}/before", "example.invalid", [one.Ticker], "It said so.", [one.Ticker]),
                           new(one.Open, $"Name {one.Ticker} Works PLANTED AFTER THE BUY", $"https://example.invalid/{one.Ticker}/after", "example.invalid", [one.Ticker], "It fell.", [one.Ticker]),
                       });
        var second = new DateTimeOffset(2025, 3, 2, 12, 0, 0, TimeSpan.Zero);

        stories["S3"].Clear();
        stories["OLDS"] = [new NewsArticle(second, "Old Tools sells more", "https://example.invalid/olds", "example.invalid", ["OLDS"], "It said so.", ["OLDS"])];
        stories["G0"].Add(new NewsArticle(second, "Tool makers face a tariff", "https://example.invalid/tariff", "example.invalid", ["G0", "M2"], "A tariff on tools.", ["G0", "M2"]));
        stories["G0"].Add(new NewsArticle(second.AddDays(3), "Tools sell less", "https://example.invalid/less", "example.invalid", ["G0", "OLDS"], "They do.", ["G0", "OLDS"]));

        // What the store holds under OLDS from after its last day there is another company's.
        store.Execute("INSERT INTO news_article (ticker, article_id, link, title, source, published_at, text, length, admissibility, session_date) VALUES ('OLDS', 'x', 'https://example.invalid/x', 'Old Tools PLANTED UNDER ANOTHER COMPANY', 'wire', '2025-03-15T12:00:00Z', 'It said so.', 11, 'accepted', '2025-03-15');");

        // The market's: one before the first trade's thirty days, one within every trade's but the last three, one at the first trade's
        // own open, and one of no subject.
        stories["SPY"] =
        [
            new NewsArticle(new DateTimeOffset(2025, 2, 1, 12, 0, 0, TimeSpan.Zero), "Oil jumps", "https://example.invalid/oil", "example.invalid", ["SPY"], "It rose.", ["SPY"]),
            new NewsArticle(new DateTimeOffset(2025, 2, 20, 15, 0, 0, TimeSpan.Zero), "Fed holds interest rates", "https://example.invalid/fed", "example.invalid", ["SPY"], "It waits.", ["SPY"]),
            new NewsArticle(new DateTimeOffset(2025, 2, 21, 15, 0, 0, TimeSpan.Zero), "Ten dividend funds to hold", "https://example.invalid/ten", "example.invalid", ["SPY"], "Here they are.", ["SPY"]),
            new NewsArticle(stories["G0"][1].Published, "Tariffs take effect", "https://example.invalid/effect", "example.invalid", ["SPY"], "They do.", ["SPY"]),
        ];

        // The model names the second story of one trade and none of another, and its answer to one trade's suggestion cannot be read.
        var news = new StockNews(stories);
        var model = new StudyModel(request =>
            request.Instruction == StudyQuestion.System && request.Text.Contains("(G2)", StringComparison.Ordinal) ? StudySaid.Replace("\"story\":1", "\"story\":2", StringComparison.Ordinal)
            : request.Instruction == StudyQuestion.System && request.Text.Contains("(M2)", StringComparison.Ordinal) ? StudySaid.Replace("\"story\":1", "\"story\":0", StringComparison.Ordinal)
            : request.Instruction == StudyIdeas.AskSystem && request.Text.Contains("(M3)", StringComparison.Ordinal) ? "nothing to read"
            : StudyAnswersAll(request));
        var clock = new CallClock(TestedAt);
        var study = StudyOver(store, news, model, clock: clock);

        Assert.Equal((false, "news-study: no trade is drawn yet, so nothing is read. Draw them with 'news-study --draw <folder>'."), await study.ReadAsync());
        Assert.Equal((true, "news-study: 12 trades drawn of 12 finished ones bought after 2025-01-31, 6 of them the earlier half and 4 to be shown first."), await study.DrawAsync(folder));
        Assert.Equal((false, "news-study: 12 trades are drawn already, and a sample is drawn once."), await study.DrawAsync(folder));

        Assert.Equal(
            ["1|GSPC|G0|Name G0 Works Inc|M1|110|earlier", "2|MID|M0|Name M0 Works Inc|G0|110|earlier", "3|SML|S0|Name S0 Works Inc|G0|110|earlier", "4|GSPC|G1|Name G1 Works Inc|G0|90|earlier", "5|MID|M1|Name M1 Works Inc|G0|90|earlier", "6|SML|S1|Name S1 Works Inc|G0|90|earlier", "7|GSPC|G2|Name G2 Works Inc|G0|110|later"],
            Query(store, "SELECT number, index_code, ticker, company, industry_read_by, sale, half FROM news_study_trade WHERE number <= 7 ORDER BY number;"));

        // The store itself refuses a later trade's answer, its story and its figures before the suggestions stand, and a story from a
        // trade's open on.
        foreach (var later in new[]
        {
            "INSERT INTO news_study_trade_answer (asked, number, outcome, stories, industry, market, found, answer, cause, prompt_sha256, model, model_sha256, seconds, read_at, run_id) VALUES ('news', 7, 'answered', 0, 0, 0, 0, 'x', NULL, 'p', 'm', 's', 0, 'a', 'r');",
            "INSERT INTO news_study_trade_story (number, place, of_whom, story_key, title, source, published_at, before_at, text, held, read_at, run_id) VALUES (7, 1, 'company', 'k', 't', 's', '2025-01-01', '2025-01-02', '', 0, 'a', 'r');",
            "INSERT INTO news_study_trade_figure (number, fund, worked_at, run_id) VALUES (7, 'SPY', 'a', 'r');",
        })
        {
            Assert.Contains("no trade of the later half is read before the suggestions are written", Assert.Throws<SqliteException>(() => store.Execute(later)).Message, StringComparison.Ordinal);
        }

        // Each of these is wrong in one thing alone: a story from the buy's open or a day after it, one of nobody, a main story with no age, a
        // move since no story, and an earlier ticker lacking its last day or a day or a name lacking its ticker.
        foreach (var wrong in new[]
        {
            "INSERT INTO news_study_trade_story (number, place, of_whom, story_key, title, source, published_at, before_at, text, held, read_at, run_id) VALUES (1, 90, 'company', 'k', 't', 's', '2025-01-02', '2025-01-02', '', 0, 'a', 'r');",
            "INSERT INTO news_study_trade_story (number, place, of_whom, story_key, title, source, published_at, before_at, text, held, read_at, run_id) VALUES (1, 90, 'company', 'k', 't', 's', '2025-01-03', '2025-01-02', '', 0, 'a', 'r');",
            "INSERT INTO news_study_trade_story (number, place, of_whom, story_key, title, source, published_at, before_at, text, held, read_at, run_id) VALUES (1, 90, 'nobody', 'k', 't', 's', '2025-01-01', '2025-01-02', '', 0, 'a', 'r');",
            "INSERT INTO news_study_trade_figure (number, fund, story, worked_at, run_id) VALUES (1, 'SPY', 1, 'a', 'r');",
            "INSERT INTO news_study_trade_figure (number, fund, since_story, worked_at, run_id) VALUES (1, 'SPY', 0.1, 'a', 'r');",
            "INSERT INTO news_study_ticker (ticker, earlier, read_from, looked_at, run_id) VALUES ('Q', 'OLDQ', 'f', 'a', 'r');",
            "INSERT INTO news_study_ticker (ticker, since, read_from, looked_at, run_id) VALUES ('Q', '2025-01-01', 'f', 'a', 'r');",
            "INSERT INTO news_study_ticker (ticker, name, read_from, looked_at, run_id) VALUES ('Q', 'Old Q', 'f', 'a', 'r');",
        })
        {
            Assert.Contains("CHECK constraint failed", Assert.Throws<SqliteException>(() => store.Execute(wrong)).Message, StringComparison.Ordinal);
        }

        // What an earlier reading stored of a trade keeps no trade from being read, and none of it moves.
        store.Execute("INSERT INTO news_study_answer (study, asked, number, outcome, stories, industry, found, answer, cause, prompt_sha256, model, model_sha256, seconds, read_at, run_id) VALUES ('trades', 'news', 1, 'answered', 1, 0, 1, '{}', NULL, 'p', 'm', 's', 0, 'a', 'first');");

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(
            (false, "news-study: 11 trades read, then it ended: no story of its own is found for 1 of them and nobody has looked up whether the stock traded under another ticker then: S3. Store what is found with 'news-study --tickers <file>' and run it again. 125 of the 5,000 news calls are spent."),
            await study.ReadAsync());

        // The market's two months were each asked for once and only the stories naming a subject are kept of them.
        Assert.Equal([new DateOnly(2025, 2, 1), new DateOnly(2025, 3, 1)], news.Asked.Where(one => one.Ticker == "SPY").Select(one => one.From));
        Assert.Equal(new DateOnly(2025, 2, 28), news.Asked.First(one => one.Ticker == "SPY").To);
        Assert.Equal(["2025-02-01|Oil jumps", "2025-02-01|Fed holds interest rates", "2025-03-01|Tariffs take effect"], Query(store, "SELECT month, title FROM news_study_market ORDER BY published_at;"));

        // The suggestions were asked for once, over the earlier six alone and with how each ended, and stand before every later answer.
        var suggested = Assert.Single(model.Asked, request => request.Instruction == StudyIdeas.SuggestSystem);

        Assert.Equal(6, suggested.Text.Split("Ended: ").Length - 1);
        Assert.Equal(6, suggested.Text.Split("The fund over the same days: +").Length - 1);
        Assert.Equal(6, model.Asked.TakeWhile(request => request != suggested).Count());

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal((true, "news-study: 1 of the 1 tickers given are stored, 1 of them with an earlier one."), await study.TickersAsync(await StudyTickersFileAsync(store, new StudyTicker("S3", "OLDS", null, new DateOnly(2025, 3, 10), "Old Tools Inc", "its own release"))));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal((true, "news-study: 1 trades read. 140 of the 5,000 news calls are spent."), await study.ReadAsync());

        // The one that changed its ticker was asked for under both, the earlier one to its last day, and is read by its earlier name.
        Assert.Equal(
            [("OLDS", new DateOnly(2025, 2, 25), new DateOnly(2025, 3, 10)), ("S3", new DateOnly(2025, 2, 25), new DateOnly(2025, 3, 27)), ("G0", new DateOnly(2025, 2, 25), new DateOnly(2025, 3, 27))],
            news.Asked.TakeLast(3));
        Assert.Equal(["company|Old Tools sells more", "industry|Tool makers face a tariff", "industry|Tools sell less", "market|Tariffs take effect"], Query(store, "SELECT of_whom, title FROM news_study_trade_story WHERE number = 12 ORDER BY place;"));

        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_trade_answer WHERE number > 6 AND id < (SELECT id FROM news_study_trade_answer WHERE asked = 'suggest');"));
        Assert.Equal(["news|12", "suggest|1", "suggestions|6"], Query(store, "SELECT asked, COUNT(*) FROM news_study_trade_answer GROUP BY asked ORDER BY asked;"));
        Assert.Equal(["1|first"], Query(store, "SELECT COUNT(*), MIN(run_id) FROM news_study_answer;"));
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_story;"));

        // No other request was told how its trade ended or what the fund made, and nothing planted after a buy reached the model or the store.
        Assert.All(model.Asked.Where(request => request != suggested), request => Assert.DoesNotContain("Ended", request.Text, StringComparison.Ordinal));
        Assert.All(model.Asked.Where(request => request != suggested), request => Assert.DoesNotContain("over the same days", request.Text, StringComparison.Ordinal));
        Assert.All(model.Asked, request => Assert.DoesNotContain("PLANTED", request.Text, StringComparison.Ordinal));
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_trade_story WHERE title LIKE '%PLANTED%' OR published_at >= before_at;"));

        // Each trade's own, its industry's and the market's, in the order they were bought: what the tariffs did at the first one's own open
        // is in every trade's news but its own, and the Fed's stands in the nine whose thirty days hold 20 February.
        Assert.Equal(["1|0|1", "1|1|2", "1|1|2", "1|1|2", "1|1|2", "1|1|2", "1|1|2", "1|1|2", "1|1|2", "1|1|1", "1|1|1", "1|2|1"], Query(store, "SELECT stories, industry, market FROM news_study_trade_answer WHERE asked = 'news' ORDER BY number;"));
        Assert.DoesNotContain("Tariffs take effect", model.Asked[0].Text, StringComparison.Ordinal);
        Assert.Contains("Tariffs take effect", model.Asked[1].Text, StringComparison.Ordinal);
        Assert.All(model.Asked, request => Assert.DoesNotContain("Oil jumps", request.Text, StringComparison.Ordinal));

        // The first was bought on 4 March, sold on 19 March and its story came out on Sunday 2 March: from the closes of 3 March, 31 January
        // and 28 February the stock stood at 130, 109 and 129, and its fund at 530 before the buy, 509 thirty days before it and 542 at the
        // end. The second's story came out before the close of Monday 3 March and the third's before Tuesday's, so each is counted from the
        // close before. Quality sells at the close too, and Fundamentals at the open, so its fund is held to the close before the day it sold.
        static double From(int before, int after) => ((double)after / before) - 1;

        foreach (var (number, fund, story, made, days, since, stock, before) in new[]
        {
            (1, "SPY", "1", From(530, 542), 2, From(129, 130), From(109, 130), From(509, 530)),
            (2, "IJH", "1", From(331, 343), 2, From(129, 131), From(110, 131), From(310, 331)),
            (3, "IJR", "1", From(132, 143), 2, From(130, 132), From(111, 132), From(111, 132)),
            (7, "SPY", "2", From(540, 552), 16, From(129, 140), From(119, 140), From(519, 540)),
            (12, "IJR", "1", From(147, 158), 25, From(129, 147), From(126, 147), From(126, 147)),
        })
        {
            var row = Assert.Single(Query(store, $"SELECT fund, story, story_days, fund_made, since_story, stock_before, fund_before FROM news_study_trade_figure WHERE number = {number};")).Split('|');

            Assert.Equal((fund, story, days.ToString(System.Globalization.CultureInfo.InvariantCulture)), (row[0], row[1], row[2]));
            Assert.Equal([made, since, stock, before], row[3..].Select(one => double.Parse(one, System.Globalization.CultureInfo.InvariantCulture)), (expected, held) => Math.Abs(expected - held) < 1e-9);
        }

        // The one whose news the model named no main story of has neither its days nor the move since it.
        Assert.Equal(["null|null|null"], Query(store, "SELECT story, story_days, since_story FROM news_study_trade_figure WHERE number = 8 AND stock_before IS NOT NULL;"));

        // What is stored is read once: started again it asks nothing.
        var (requests, asked) = (news.Requests, model.Asked.Count);

        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal((true, "news-study: 0 trades read. 140 of the 5,000 news calls are spent."), await study.ReadAsync());
        Assert.Equal((requests, asked), (news.Requests, model.Asked.Count));

        foreach (var table in new[] { "news_study_trade", "news_study_call", "news_study_answer", "news_study_ticker", "news_study_market", "news_study_trade_story", "news_study_trade_figure", "news_study_trade_answer" })
        {
            Assert.Throws<SqliteException>(() => store.Execute($"UPDATE {table} SET run_id = 'x';"));
            Assert.Throws<SqliteException>(() => store.Execute($"DELETE FROM {table};"));
        }

        // Written to one file, each trade beside its fund and with the count only once the whole later half is read.
        var file = Path.Combine(store.Root, "study.json");

        Assert.Equal((true, $"news-study: 12 of 12 trades written to {file}."), await study.WriteAsync(file));

        using var written = JsonDocument.Parse(await File.ReadAllTextAsync(file));
        var root = written.RootElement;
        var first = root.GetProperty("trades")[0];

        Assert.Equal((12, 12, 140), (root.GetProperty("drawn").GetInt32(), root.GetProperty("read").GetInt32(), root.GetProperty("spent").GetInt32()));
        Assert.Equal(["trades|False|26|130", "trades|True|2|10"], root.GetProperty("calls").EnumerateArray().Select(one => $"{one.GetProperty("study").GetString()}|{one.GetProperty("market").GetBoolean()}|{one.GetProperty("requests").GetInt32()}|{one.GetProperty("calls").GetInt32()}"));
        Assert.Equal(12, root.GetProperty("sample").GetArrayLength());
        Assert.Equal("OLDS", Assert.Single(root.GetProperty("tickers").EnumerateArray()).GetProperty("earlier").GetString());
        Assert.Equal(
            Query(store, "SELECT number FROM news_study_trade WHERE shown_first = 1 ORDER BY number;"),
            root.GetProperty("trades").EnumerateArray().Where(trade => trade.GetProperty("first").GetBoolean()).Select(trade => trade.GetProperty("number").GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal("Sales rose.", first.GetProperty("answer").GetProperty("happened").GetString());
        Assert.Equal(["company", "market"], first.GetProperty("read").EnumerateArray().Select(story => story.GetProperty("of").GetString()));
        Assert.Equal(0.1, first.GetProperty("made").GetDouble(), 12);
        Assert.Equal(From(530, 542), first.GetProperty("fundMade").GetDouble(), 9);
        Assert.Equal(0.1 - From(530, 542), first.GetProperty("ahead").GetDouble(), 9);
        Assert.Equal((2, From(129, 130)), (first.GetProperty("storyDays").GetInt32(), Math.Round(first.GetProperty("sinceStory").GetDouble(), 12)), (expected, read) => expected.Item1 == read.Item1 && Math.Abs(expected.Item2 - read.Item2) < 1e-9);

        // The model's own suggestion was answered yes of five of the six and could not be read of one, and the one on the story's age was
        // answered by code: yes at 16 days and at 25, no at 2 whatever the model said, and nothing where no main story was named.
        var (sales, old) = (root.GetProperty("found")[0], root.GetProperty("found")[1]);

        Assert.Equal((5, 3, 3), (sales.GetProperty("covered").GetProperty("trades").GetInt32(), sales.GetProperty("covered").GetProperty("won").GetInt32(), sales.GetProperty("covered").GetProperty("ahead").GetInt32()));
        Assert.Equal((2, 1, 4), (old.GetProperty("covered").GetProperty("trades").GetInt32(), old.GetProperty("covered").GetProperty("won").GetInt32(), old.GetProperty("others").GetProperty("trades").GetInt32()));
        Assert.Equal(
            ["yes|yes", "yes|the news does not say", "yes|no", "yes|no", "the news does not say|no", "yes|yes"],
            root.GetProperty("trades").EnumerateArray().Skip(6).Select(trade => string.Join("|", trade.GetProperty("suggestions").EnumerateArray().Select(one => one.GetString()))));
    }

    // A run ends for a scheduled one with nothing of the trade it was at stored, for a provider that refuses, and at the calls named; each
    // request is written down before it is asked, one that was never answered among them. Where none of the earlier half has a story of
    // its own and nobody has looked its tickers up, no trade is read, nothing of its industry or the market is asked and nothing is
    // suggested.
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
            Assert.Equal((false, "news-study: 0 trades read, then it ended: the night runs, so run it again once that has finished. 0 of the 5,000 news calls are spent."), await StudyOver(store, quiet, model, clock: new CallClock(TestedAt.AddMinutes(1))).ReadAsync());
        }

        var refusing = new StockNews(new Dictionary<string, List<NewsArticle>>()) { Fails = _ => new ProviderRefusal("the provider refused", transient: false) };

        Assert.Equal((false, "news-study: 0 trades read, then it ended: the news provider did not answer: the provider refused. 5 of the 5,000 news calls are spent."), await StudyOver(store, refusing, model, clock: new CallClock(TestedAt.AddMinutes(2))).ReadAsync());
        Assert.Equal(["trades|5"], Query(store, "SELECT study, calls FROM news_study_call;"));
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM news_study_trade_answer;"));

        Assert.Equal(
            (false, "news-study: 0 trades read, then it ended: no story of its own is found for 6 of them and nobody has looked up whether the stock traded under another ticker then: G0, M0, S0, G1, M1, S1. Store what is found with 'news-study --tickers <file>' and run it again. 35 of the 5,000 news calls are spent."),
            await StudyOver(store, quiet, model, clock: new CallClock(TestedAt.AddMinutes(3))).ReadAsync());
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM news_study_trade_answer;"));
        Assert.Empty(model.Asked);

        Assert.Equal((true, "news-study: 12 of the 12 tickers given are stored, 0 of them with an earlier one."), await StudyOver(store, quiet, model, clock: new CallClock(TestedAt.AddMinutes(4))).TickersAsync(await StudyTickersFileAsync(store, StudyNoneEarlier())));

        // A hundred and five named, fifty of them kept and thirty-five spent: twenty may be asked, which is one trade's own, its industry's and
        // the market's two months.
        Assert.Equal((false, "news-study: 1 trades read, then it ended: the 105 news calls are spent but the 50 kept for a request asked again. 55 of the 105 news calls are spent."), await StudyOver(store, quiet, model, most: 105, clock: new CallClock(TestedAt.AddMinutes(5))).ReadAsync());
        Assert.Equal(["no news|0|0|0"], Query(store, "SELECT outcome, stories, industry, market FROM news_study_trade_answer;"));
        Assert.Empty(model.Asked);

        // An answer code cannot read is asked for once more and then stands as unreadable, so its trade stays in the count; and where what the
        // model suggests cannot be read, the run ends there with no trade of the later half read.
        var stories = Enumerable.Range(0, 4).SelectMany(one => new[] { "G" + one, "M" + one, "S" + one }).ToDictionary(ticker => ticker, ticker => new List<NewsArticle> { new(new DateTimeOffset(2025, 3, 2, 12, 0, 0, TimeSpan.Zero), $"Name {ticker} Works sells more", "https://example.invalid/" + ticker, "example.invalid", [ticker], "It said so.", [ticker]) });
        var mute = new StudyModel(_ => "nothing to read");

        Assert.Equal((false, "news-study: 5 trades read, then it ended: no suggestion could be written down: the model's suggestions could not be read. 115 of the 5,000 news calls are spent."), await StudyOver(store, new StockNews(stories), mute, clock: new CallClock(TestedAt.AddMinutes(6))).ReadAsync());
        Assert.Equal(["unreadable|the model's answer could not be read|5"], Query(store, "SELECT outcome, cause, COUNT(*) FROM news_study_trade_answer WHERE outcome <> 'no news' GROUP BY outcome, cause;"));
        Assert.Equal(12, mute.Asked.Count);

        // A hundred and fifteen spent and thirty more: the market's two months and two of the later half, and with two of six the file counts
        // nothing yet.
        var file = Path.Combine(store.Root, "part.json");

        Assert.Equal((false, "news-study: 2 trades read, then it ended: the 195 news calls are spent but the 50 kept for a request asked again. 145 of the 195 news calls are spent."), await StudyOver(store, new StockNews(stories), model, most: 195, clock: new CallClock(TestedAt.AddMinutes(7))).ReadAsync());
        Assert.Equal((true, $"news-study: 8 of 12 trades written to {file}."), await StudyOver(store, quiet, model).WriteAsync(file));

        using var part = JsonDocument.Parse(await File.ReadAllTextAsync(file));

        Assert.Equal(2, part.RootElement.GetProperty("trades").EnumerateArray().Count(trade => trade.GetProperty("half").GetString() == "later"));
        Assert.Equal(2, part.RootElement.GetProperty("ideas").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, part.RootElement.GetProperty("found").ValueKind);

        // With no close stored of a stock or its fund, neither is known and the trade is read all the same.
        Assert.Equal(["8"], Query(store, "SELECT COUNT(*) FROM news_study_trade_figure WHERE fund_made IS NULL AND stock_before IS NULL AND since_story IS NULL AND fund_before IS NULL;"));
        Assert.Equal(JsonValueKind.Null, part.RootElement.GetProperty("trades")[7].GetProperty("ahead").ValueKind);
    }

    // A request the provider had to be asked twice more for is counted three times, the market's among them. What the store holds already
    // is handed over as it holds it, a story the provider returns again under another title among them, and a stock whose thirty days the
    // store holds whole is not asked for at all. An answer cut off at its length is no answer, however well it reads.
    [Fact]
    public async Task ARequestAskedAgainIsCountedAgainAndWhatTheStoreHoldsIsReadFromIt()
    {
        var (store, folder) = await StudyStoreAsync();

        using var held = store;

        var model = new StudyModel(StudyAnswersAll);
        var clock = new CallClock(TestedAt);
        var second = new DateTimeOffset(2025, 3, 2, 12, 0, 0, TimeSpan.Zero);
        var stories = Enumerable.Range(0, 4).SelectMany(one => new[] { "G" + one, "M" + one, "S" + one }).ToDictionary(ticker => ticker, ticker => new List<NewsArticle> { new(second, $"Name {ticker} Works sells more than it said", "https://example.invalid/" + ticker, "example.invalid", [ticker], "It said so.", [ticker]) });

        stories["SPY"] = [new NewsArticle(second.AddDays(-10), "Fed holds interest rates", "https://example.invalid/fed", "example.invalid", ["SPY"], "It waits.", ["SPY"]), new NewsArticle(second, "Tariffs take effect", "https://example.invalid/effect", "example.invalid", ["SPY"], "They do.", ["SPY"])];

        var returned = new StockNews(stories);

        TradeNewsStudy Study(IReadingModelFeed feed) =>
            new(returned, () => returned.Requests * 3, feed, LabellerSettings(store) with { KnowledgeCutoff = StudyKnows }, clock, store.DatabaseFile, store.Root, (_, _) => Task.CompletedTask, each: 2, shown: 4);

        void Stored(string ticker, string day) =>
            store.Execute($"INSERT INTO news_article (ticker, article_id, link, title, source, published_at, text, length, admissibility, session_date) VALUES ('{ticker}', '{ticker}{day}', 'https://example.invalid/{ticker}', 'Name {ticker} Works sells more', 'wire', '{day}T12:00:00Z', 'It said so.', 11, 'accepted', '{day}');");

        await Study(model).DrawAsync(folder);

        foreach (var ticker in Query(store, "SELECT ticker FROM news_study_trade;"))
        {
            Stored(ticker, "2025-03-02");
        }

        Assert.Equal((false, "news-study: 6 trades read, then it ended: no suggestion could be written down: cut off at the budget. 210 of the 5,000 news calls are spent."), await Study(new StudyModel(StudyAnswersAll, ReleaseAnswers.BudgetReached)).ReadAsync());
        Assert.Equal(["trades|10|14", "trades|5|14"], Query(store, "SELECT study, calls, COUNT(*) FROM news_study_call GROUP BY study, calls ORDER BY calls DESC;"));
        Assert.Equal(["unreadable|cut off at the budget|1|6"], Query(store, "SELECT outcome, cause, stories, COUNT(*) FROM news_study_trade_answer GROUP BY outcome, cause, stories;"));
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_trade_story WHERE of_whom = 'company' AND (held = 0 OR title NOT LIKE '%sells more');"));

        // With a first stored day before every window the rest are read without a request, the market's months as they were stored.
        Stored("OLD", "2025-01-02");
        clock.Advance(TimeSpan.FromMinutes(1));

        // Where every suggestion rests on a figure the model is asked for the suggestions and of each later trade's news, and nothing more.
        var asked = returned.Asked.Count;
        var figures = new StudyModel(request => request.Instruction == StudyIdeas.SuggestSystem ? "{\"suggestions\":[" + StudySuggested[StudySuggested.IndexOf("{\"words\":\"The story", StringComparison.Ordinal)..] : StudyAnswersAll(request));

        Assert.Equal((true, "news-study: 6 trades read. 210 of the 5,000 news calls are spent."), await Study(figures).ReadAsync());
        Assert.Equal(asked, returned.Asked.Count);
        Assert.Equal(7, figures.Asked.Count);
        Assert.Equal(["answered|6"], Query(store, "SELECT outcome, COUNT(*) FROM news_study_trade_answer WHERE asked = 'suggestions' GROUP BY outcome;"));
        Assert.Equal(["answered|1|6"], Query(store, "SELECT outcome, stories, COUNT(*) FROM news_study_trade_answer WHERE asked = 'news' AND outcome = 'answered' GROUP BY outcome, stories;"));
        Assert.Equal(["Fed holds interest rates", "Tariffs take effect"], Query(store, "SELECT title FROM news_study_trade_story WHERE number = 7 AND of_whom = 'market' ORDER BY place;"));
    }
}
