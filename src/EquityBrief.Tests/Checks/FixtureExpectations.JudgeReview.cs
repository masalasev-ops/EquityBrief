using EquityBrief.Core.Components;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Checks;

// The AI judge's weekly review of the AI stock picker for each index, each part worked by hand over constructed closed picks.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public partial class FixtureExpectations
{
    internal static readonly string[] JudgeReviewClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The AI judge's review"),
        CheckReach.Key(Scope.FailureTable, "The AI judge's review answer refused"),
    ];

    internal static string[] JudgeReviewRows => [.. ComponentAccess.JudgeReviewDeskRows, .. SchemaColumns.JudgeReviewStoreRows, .. JudgeReviewClaims, .. Reading.ReadSurface.JudgeReviewPageRows];

    static readonly DateOnly ReviewNight = new(2026, 10, 1);

    static PickerClosedPick<ReviewPick> Closed(ReviewPick pick, double result) => new(pick, result, null, null, pick.Night.AddDays(7));

    static ReviewPick ReviewedPick(string ticker, string[] named, int first, int second, int made = 0) =>
        new(ticker, ReviewNight, JudgeMenu.Holds[0].Words, JudgeMenu.Whole, 1, 1.0, named, new Dictionary<string, int> { [JudgeFacts.Placed[0]] = first, [JudgeFacts.Placed[1]] = second }, made);

    // Over six constructed picks of each index, five closed: where it loses, the first reading's losers sitting in its eighth
    // tenth and its winners in its second, the second reading level and so not leaning; whether its reasons held, each named
    // fact's picks, closed picks and mean; and its own rule live against what its early years promised. The prompt holds no
    // ticker and no date, and an answer whose sentence holds a digit, or whose ask rests on a reading that does not count, is
    // refused with its cause.
    [Fact]
    public void EachIndexsThreePartsAreWorkedByHandOverConstructedClosedPicksAndTheJudgesWordsHoldNoDigit()
    {
        var (first, second) = (JudgeFacts.Placed[0], JudgeFacts.Placed[1]);

        foreach (var index in new[] { "GSPC", "MID", "SML" })
        {
            var a = ReviewedPick("AAA", [first], 9, 5);
            var b = ReviewedPick("BBB", [first], 8, 6);
            var c = ReviewedPick("CCC", [second], 7, 4);
            var d = ReviewedPick("DDD", [second], 2, 5);
            var e = ReviewedPick("EEE", [first, second], 3, 6);
            var open = ReviewedPick("FFF", [first], 5, 5);
            PickerClosedPick<ReviewPick>[] closed = [Closed(a, -1), Closed(b, -0.5), Closed(c, -1), Closed(d, 1), Closed(e, 2)];

            var figures = JudgeReview.Figures([a, b, c, d, e, open], closed, [(1, "a rule of its own", [0.2, 0.4], [-0.5, 1])], null, null);

            Assert.Equal((5, 2), (figures.Closed, figures.Won));
            Assert.Equal(0.1, figures.Mean!.Value, 9);

            var lean = Assert.Single(figures.Loses);

            Assert.Equal((first, 8, 2, 5, 1), (lean.Field, lean.Losers, lean.Winners, lean.Picks, lean.Direction));
            Assert.Equal(new[] { (first, 4, 3), (second, 3, 3) }, figures.Reasons.Select(reason => (reason.Field, reason.Naming, reason.Closed)));
            Assert.Equal(0.5 / 3, figures.Reasons[0].Mean!.Value, 9);
            Assert.Equal(2.0 / 3, figures.Reasons[1].Mean!.Value, 9);

            var rule = Assert.Single(figures.Rules);

            Assert.Equal((1, 2, 2), (rule.Made, rule.PromisedTrades, rule.Closed));
            Assert.Equal((0.3, 0.25), (Math.Round(rule.Promised!.Value, 9), Math.Round(rule.Live!.Value, 9)));

            var counts = JudgeReview.Counted(figures.Loses, [[JudgeReview.KeyOf(lean)], [JudgeReview.KeyOf(lean)], [JudgeReview.KeyOf(lean)]], 30);
            var prompt = JudgeReview.For(Core.Loop.IdeaGrammar.IndexWords(index), figures, counts);

            Assert.DoesNotMatch(@"AAA|BBB|CCC|DDD|EEE|FFF|2026|-10-", prompt);
            Assert.Contains("counts as a failure pattern", prompt, StringComparison.Ordinal);

            string Answer(string sentence, string reading) =>
                $$"""{"ask_1_kind": "{{JudgeReview.NewRule}}", "ask_1_version": "none", "ask_1_reading": "{{reading}}", "ask_2_kind": "none", "ask_2_version": "none", "ask_2_reading": "none", "sentence": "{{sentence}}"}""";

            Assert.Equal(JudgeReview.HoldsDigit, JudgeReview.Read(Answer("It loses on its top 3 tenths.", first), "stop", [first], [1]).Cause);
            Assert.Equal(JudgeReview.OutsideChoices, JudgeReview.Read(Answer("It loses where this reading is high.", second), "stop", [first], [1]).Cause);

            var read = JudgeReview.Read(Answer("It loses where this reading is high.", first), "stop", [first], [1]);

            Assert.Null(read.Cause);
            Assert.Equal("It loses where this reading is high.", read.Sentence);
            Assert.Equal(new[] { (JudgeReview.NewRule, (int?)null, first) }, read.Asks.Select(ask => (ask.Kind, ask.Made, ask.Reading)));
            Assert.DoesNotMatch("[0-9]", read.Sentence!);
        }
    }

    // A leaning counts only where it has held the same way 4 weekly reviews in a row, this one among them, and the review reads
    // at least 30 closed picks: three weeks or 29 picks count for nothing, a week between that did not hold it breaks the run,
    // and the same reading leaning the other way is another leaning.
    [Fact]
    public void ALeaningCountsOnlyAtFourWeeksInARowAndThirtyClosedPicksAndNothingShortOfEither()
    {
        var lean = new ReviewLean(JudgeFacts.Placed[0], "a reading", 8, 2, 40);
        var key = JudgeReview.KeyOf(lean);
        var other = JudgeReview.KeyOf(lean with { Losers = 2, Winners = 8 });

        Assert.NotEqual(key, other);
        Assert.Equal((4, true), Of([[key], [key], [key]], 30));
        Assert.Equal((5, true), Of([[key], [key], [key], [key]], 30));
        Assert.Equal((4, false), Of([[key], [key], [key]], 29));
        Assert.Equal((3, false), Of([[key], [key]], 30));
        Assert.Equal((2, false), Of([[key], [], [key]], 30));
        Assert.Equal((1, false), Of([[other], [other], [other]], 30));

        (int, bool) Of(IReadOnlyList<IReadOnlyList<string>> earlier, int closed)
        {
            var count = Assert.Single(JudgeReview.Counted([lean], earlier, closed));

            return (count.Weeks, count.Counts);
        }

        Assert.Equal(
            "No failure pattern counts yet in the S&P 400: one counts where the same reading leans the same way in 4 weekly reviews in a row over at least 30 closed picks. This week reads 29 closed picks, and its longest leaning has held 3 weeks.",
            JudgeReview.ShortWords("S&P 400", 29, 3));
    }

    // A run over a constructed store with a recorded answer. The S&P 500's running record holds 36 picks over 12 nights, three a
    // night held a week, so its account at a tenth a stock has no cash for some: every one is counted, since its result is
    // recorded. Its losers sat in the first placed reading's ninth tenth and its winners in its second, as they did the three
    // weeks before, so the leaning counts; its picks trail the fund and random picks over the same nights, so the running
    // version leads the review as failing and its replacement is asked with "failing live"; and the judge's one ask, a new rule
    // on that reading, enters with "The AI judge's review". The next Sunday's picker reads both in their places, the first
    // rule it writes told the first. The S&P 400 and 600 hold no picks and are not asked; the desk asks the local model alone.
    [Fact]
    public async Task AFailingVersionLeadsItsIndexsReviewAndEveryAskEntersTheNextSundaysIdeasWithItsReason()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 10, 11, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var field = JudgeFacts.Placed[0];

        await new Worker.Local.LocalRun(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), settings, clock, store.DatabaseFile, store.Root, NoWait).PinAsync(TextWriter.Null);

        var (picks, bars) = SeedPickerRecord(store, field);

        foreach (var week in new[] { "2026-10-04", "2026-09-27", "2026-09-20" })
        {
            store.Execute($"INSERT INTO judge_review (run_id, index_code, week, closed, figures, leanings, counted, outcome, written_at) VALUES ('earlier', 'GSPC', '{week}', 30, '{{}}', '[\"{field}:higher\"]', '[]', 'not asked', '{week}T13:00:00Z');");
        }

        await AskTheReviewAsync(store, settings, clock, field, picks, bars);
    }

    // The S&P 500's running record over a constructed store: 36 picks over 12 nights, three a night held a week, the winners'
    // first placed reading in its second tenth and the losers' in its ninth, a member a night rising faster than any pick, and
    // the fund rising 2% a session, so the record trails the fund and random picks.
    internal static (List<(string Ticker, DateOnly Night, bool Wins)> Picks, Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>> Bars) SeedPickerRecord(TemporaryStore store, string field)
    {
        static string Price(double value) => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var picks = new List<(string Ticker, DateOnly Night, bool Wins)>();
        var bars = new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>>(StringComparer.Ordinal);

        for (var night = 0; night < 12; night++)
        {
            var on = new DateOnly(2026, 9, 1).AddDays(night);
            var day = Iso(on);

            store.Execute($"INSERT INTO judge_run (run_id, session_date, fact_version, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code) VALUES ('judge-pick-{night}', '{day}', 'v', 1, 'picked', '{day}T23:00:00Z', '{day}T23:10:00Z', 4, 3, 2, 0, '', 'GSPC');");

            foreach (var (ticker, step, picked, wins) in new[] { ($"P{night}A", 0.3, 1, true), ($"P{night}B", -0.3, 2, false), ($"P{night}C", night % 2 == 0 ? 0.3 : -0.3, 3, night % 2 == 0), ($"M{night}", 1.0, 0, true) })
            {
                bars[ticker] = [.. Enumerable.Range(0, 10).Select(at => (on.AddDays(at), double.Parse(Price(100 + (step * Math.Max(at - 1, 0))), System.Globalization.CultureInfo.InvariantCulture), double.Parse(Price(100 + (step * at)), System.Globalization.CultureInfo.InvariantCulture), double.Parse(Price(100 + (step * at) - 2), System.Globalization.CultureInfo.InvariantCulture)))];

                for (var at = 0; at < 10; at++)
                {
                    var session = Iso(on.AddDays(at));

                    store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('{ticker}', '{session}', '{Price(100 + (step * Math.Max(at - 1, 0)))}', '{Price(100 + (step * at) + 2)}', '{Price(100 + (step * at) - 2)}', '{Price(100 + (step * at))}', 1000, 'eod', '{session}T22:00:00Z');");
                }

                store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{ticker}', '{day}', '{Core.Indicators.IndicatorSeries.Atr14}', 1.0, 14);");
                store.Execute($"INSERT INTO judge_fact (index_code, session_date, ticker, version, fields, row_text, sheet_text, written_at, run_id) VALUES ('GSPC', '{day}', '{ticker}', 'v', '{{\"{JudgeFacts.TenthsKey}\":{{\"{field}\":{(wins ? 2 : 9)}}}}}', 'r', 's', '{day}T23:00:00Z', 'f');");

                if (picked > 0)
                {
                    picks.Add((ticker, on, wins));
                    store.Execute($"INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields) VALUES ('{day}', {picked}, 'judge-pick-{night}', 'GSPC', '{ticker}', '{JudgeMenu.Holds[0].Words}', '{JudgeMenu.Whole}', 'r', '100', 1.0, '99', '102', NULL, '{field}');");
                }
            }
        }

        for (var at = 0; at < 30; at++)
        {
            var session = Iso(new DateOnly(2026, 9, 1).AddDays(at));

            store.Execute($"INSERT INTO market_bar (series, session_date, open, high, low, close, run_id) VALUES ('{Core.Paper.PaperBooks.Fund("GSPC")}', '{session}', '{Price(100 * Math.Pow(1.02, at))}', '{Price(100 * Math.Pow(1.02, at))}', '{Price(100 * Math.Pow(1.02, at))}', '{Price(100 * Math.Pow(1.02, at))}', 'constructed');");
        }

        return (picks, bars);
    }

    static async Task AskTheReviewAsync(TemporaryStore store, Core.Configuration.LocalModelSettings settings, IClock clock, string field, List<(string Ticker, DateOnly Night, bool Wins)> picks, Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>> bars)
    {
        var answer = $$"""{"ask_1_kind": "{{JudgeReview.NewRule}}", "ask_1_version": "none", "ask_1_reading": "{{field}}", "ask_2_kind": "none", "ask_2_version": "none", "ask_2_reading": "none", "sentence": "It loses where this reading stands high."}""";
        var feed = new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the answers are the test's own")), settings), _ => Reply(answer));

        await new Worker.Judge.JudgeReviewDesk(feed, settings, clock, store.DatabaseFile, store.Root, NoWait).RunAsync(TextWriter.Null);

        // Every pick closed and counted, though its account at a tenth a stock had no cash for some of them.
        var walker = new PickerWalk(bars, (_, _, _) => null);
        var trades = picks.Select(pick => walker.TradeOf(pick.Ticker, pick.Night, JudgeMenu.Holds[0].Words, JudgeMenu.Whole, 1, 1.0)).OfType<Core.Cards.PaperTrade>().ToArray();
        var sessions = Enumerable.Range(0, 25).Select(at => new DateOnly(2026, 9, 1).AddDays(at)).ToArray();
        var account = PickerAccounts.Walk(Core.Cards.AccountSettings.Example, trades, sessions, (ticker, session) => bars.TryGetValue(ticker, out var rows) ? rows.Where(row => row.Item1 == session).Select(row => (decimal?)row.Item3).FirstOrDefault() : null);

        Assert.Equal(36, trades.Count(trade => trade.Ended is not null));
        Assert.True(account.Skipped > 0, "the account had cash for every pick, so nothing shows a pick it could not buy being counted");

        Assert.Equal(
            ["GSPC|36|written|1", "MID|0|not asked|0", "SML|0|not asked|0"],
            Query(store, "SELECT index_code || '|' || closed || '|' || outcome || '|' || (failing IS NOT NULL) FROM judge_review WHERE run_id <> 'earlier' ORDER BY index_code;"));
        Assert.Equal(
            [$"1|{JudgeReview.Replacement}|{JudgeReview.FailingLive}", $"2|{JudgeReview.NewRule}|{JudgeReview.ReviewReason}"],
            Query(store, "SELECT place || '|' || kind || '|' || reason FROM judge_review_ask ORDER BY place;"));
        Assert.Equal(1, feed.Requests);
        Assert.Equal((JudgeReview.Instruction, JudgeReview.AnswerTokens), (feed.Asked[0].Instruction, feed.Asked[0].AnswerTokens));
        Assert.DoesNotMatch(@"P[0-9]+[ABC]|M[0-9]+|2026", feed.Asked[0].Text);
        Assert.Equal([Feed.LocalModel], Worker.Judge.JudgeReviewDesk.Access.Feeds);

        var counted = System.Text.Json.JsonSerializer.Deserialize<ReviewCounted[]>(Query(store, "SELECT counted FROM judge_review WHERE index_code = 'GSPC' AND run_id <> 'earlier';").Single())!;

        Assert.Equal(new ReviewCounted(field, JudgeReview.Weeks, true), Assert.Single(counted));

        // The next Sunday's picker reads the asks in their places, the first rule it writes told the replacement.
        var later = FixedClock.At(new DateTimeOffset(2026, 10, 18, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new PickerRuleDesk(feed, settings, later, store.DatabaseFile, store.Root, NoWait);

        await using var connection = new SqliteConnection(Data.StoreConnection.For(store.DatabaseFile));
        await connection.OpenAsync();

        var asks = await desk.ReviewAsksAsync(connection, "GSPC");

        Assert.Equal([JudgeReview.FailingLive, JudgeReview.ReviewReason], asks.Select(ask => ask.Reason));
        Assert.Contains($"The AI judge's review asks you for this rule ({JudgeReview.FailingLive}): A rule to replace version 0, which is failing live:", PickerRulePrompt.For(PickerRuleDesk.Constructed("GSPC") with { Asks = asks }), StringComparison.Ordinal);
        Assert.Empty(await desk.ReviewAsksAsync(connection, "MID"));

        foreach (var write in new[] { "UPDATE judge_review SET outcome = 'refused';", "DELETE FROM judge_review_ask;", "UPDATE judge_review_ask SET words = 'w';", "DELETE FROM judge_review;" })
        {
            Assert.Throws<SqliteException>(() => store.Execute(write));
        }
    }

    // The asks in code's words: a version failing live asked to be replaced with "failing live" as its reason, a new rule and a
    // change resting on a reading each with "The AI judge's review", the words naming which way its losers sat.
    [Fact]
    public void AnAskIsEnteredInCodesWordsWithFailingLiveForAReplacementAndTheReviewForTheRest()
    {
        var lean = new ReviewLean(JudgeFacts.Placed[0], "Momentum", 8, 2, 40);

        Assert.Equal(new ReviewAsk(JudgeReview.Replacement, 3, null, "A rule to replace version 3, which is failing live: Trailing the fund.", JudgeReview.FailingLive), JudgeReview.AskOf(JudgeReview.Replacement, 3, null, "Trailing the fund."));
        Assert.Equal(new ReviewAsk(JudgeReview.NewRule, null, lean.Field, "A new rule that would leave out the stocks highest in momentum, where its losers sat.", JudgeReview.ReviewReason), JudgeReview.AskOf(JudgeReview.NewRule, null, lean));
        Assert.Equal(new ReviewAsk(JudgeReview.Change, 2, lean.Field, "A change to version 2's rule: leave out the stocks lowest in momentum, where its losers sat.", JudgeReview.ReviewReason), JudgeReview.AskOf(JudgeReview.Change, 2, lean with { Losers = 2, Winners = 8 }));
    }
}
