using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Nights;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Reading;

// read-surface, the Run page's first three regions: how last night went, the market and the funnel, each read
// back off the rendered page over a constructed store, the night's state worked by hand over constructed run log
// rows, and every table the page drew before read back inside a section folded shut beneath them.
// see: A night's state is read off its own run log rows and its tries, and the pages that state it read that one state
// see: The market on the Run page is named in one word by a stated rule that moves no gate
// see: Status is drawn in blues with amber for a wait and red for a failure alone
public partial class ReadSurface
{
    // The claims the 12.3 correction that opens the Run page on its pictures adds, which this check reaches and
    // the phase's pair names: the first three regions as the parts their rows state, the folded detail, the four
    // marks and section 17's market label. Declared before the reach that takes them in.
    internal static readonly string[] RunPageClaims =
    [
        CheckReach.Key("15.10 Run", "How last night went, a status mark and a headline naming the night's state as its own run log rows give it"),
        CheckReach.Key("15.10 Run", "How last night went, four headline figures being the stocks read and the provider requests with the research spend and the steps run again"),
        CheckReach.Key("15.10 Run", "How last night went, a time bar of the night's steps in six named groups showing where a stopped night stopped"),
        CheckReach.Key("15.10 Run", "The market, a one-word label read by a stated rule"),
        CheckReach.Key("15.10 Run", "The market, a gauge of the share of members above their 200-day average with the market gate's floor marked"),
        CheckReach.Key("15.10 Run", "The market, the share above the 50-day average and the index's volume against its fifty-day average"),
        CheckReach.Key("15.10 Run", "The market, a line of that share over the sixty sessions before the night that the store holds averages for"),
        CheckReach.Key("15.10 Run", "From the index to tonight's list, a funnel of how many members passed each of the filter's checks in turn down to those left after the exclusions"),
        CheckReach.Key("15.10 Run", "From the index to tonight's list, the count listed with a link opening tonight's list"),
        CheckReach.Key("15.10 Run", "The detail"),
        CheckReach.Key("15.5 The mark vocabulary", "Night status"),
        CheckReach.Key("15.5 The mark vocabulary", "Market gauge"),
        CheckReach.Key("15.5 The mark vocabulary", "Breadth line"),
        CheckReach.Key("15.5 The mark vocabulary", "Funnel bars"),
        CheckReach.Key(Scope.LimitsTable, "Market label"),
    ];

    static RunStageRow LogRow(string run, string stage, string from, string to, string outcome = "ok", int requests = 0, string spend = "0", string detail = "") =>
        new(run, stage, DateTimeOffset.Parse(from, CultureInfo.InvariantCulture), DateTimeOffset.Parse(to, CultureInfo.InvariantCulture), outcome, 0, 0, requests, spend, detail);

    const string EarlierRun = "night-20260910T230000Z";
    const string NightRun = "night-20260910T233000Z";

    // The night of 2026-09-10 as its run log gives it: an earlier run that stopped at the fetch, then the run read,
    // which fetched, computed its levels and closed, and whose overnight queue failed after the close; a pass of the
    // queue under an id of its own and a research pass on the same evening beside them.
    static readonly RunStageRow[] FinishedNight =
    [
        LogRow(EarlierRun, "membership", "2026-09-10T23:00:00Z", "2026-09-10T23:00:05Z", requests: 1),
        LogRow(EarlierRun, "fetch", "2026-09-10T23:00:05Z", "2026-09-10T23:00:35Z", "stopped", requests: 3, detail: "the day's file carried none of the index"),
        LogRow(NightRun, "membership", "2026-09-10T23:30:00Z", "2026-09-10T23:30:10Z", requests: 1),
        LogRow(NightRun, "fetch", "2026-09-10T23:30:10Z", "2026-09-10T23:30:20Z", requests: 2),
        LogRow(NightRun, "levels", "2026-09-10T23:31:00Z", "2026-09-10T23:35:00Z"),
        LogRow(NightRun, "listings", "2026-09-10T23:35:00Z", "2026-09-10T23:35:04Z"),
        LogRow(NightRun, "close", "2026-09-10T23:40:00Z", "2026-09-10T23:40:30Z", detail: "503 name(s) computed, 2 on the list, 9 reason(s) fired, 1 stale, 00:10:30"),
        LogRow(NightRun, RunScreen.QueueStage, "2026-09-10T23:40:30Z", "2026-09-10T23:41:00Z", "failed", detail: "database is locked"),
        LogRow(NightRun + "-queue-AAPL", "prose", "2026-09-10T23:40:40Z", "2026-09-10T23:40:50Z", "failed"),
        LogRow("research-20260910T235000Z-KEYS", "research call: The risks", "2026-09-10T23:50:00Z", "2026-09-10T23:51:00Z", spend: "0.012"),
    ];

    static readonly DateOnly TenthOfSeptember = new(2026, 9, 10);
    static readonly TimeSpan FifteenMinutes = TimeSpan.FromMinutes(15);

    // A night written before its last step was renamed, its last row under "judge" ending at 00:50 UTC: the step is after the
    // close, so the arithmetic still closes in 630 seconds and After the close counts it with the queue, two steps.
    // see: A night's step renamed is read under its name now on every earlier night's page
    [Fact]
    public void AnEarlierNightsLastStepWrittenUnderItsOldNameIsReadAfterTheClose()
    {
        RunStageRow[] judged = [.. FinishedNight, LogRow(NightRun, "judge", "2026-09-10T23:41:00Z", "2026-09-11T00:50:00Z")];
        var night = RunScreen.Night(judged, TenthOfSeptember, DateTimeOffset.Parse("2026-09-11T01:00:00Z", CultureInfo.InvariantCulture), FifteenMinutes);

        Assert.Equal(NightStates.Finished, night.State);
        Assert.Equal(630, night.Seconds);
        Assert.Equal(2, night.Groups.Single(group => group.Name == "After the close").Reached);
        Assert.Equal("after-night", RunScreen.Current(judged[^1]).Stage);
    }

    [Fact]
    public void TheNightsStateIsReadOffItsOwnRunLogRowsAsTheRuleGivesIt()
    {
        var after = DateTimeOffset.Parse("2026-09-11T01:00:00Z", CultureInfo.InvariantCulture);

        DateTimeOffset At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);

        // Finished: the newest run closed its arithmetic. Worked by hand: 503 stocks read off the close; seven
        // requests over both runs; 0.012 spent by the research pass that evening; one stop on the earlier run;
        // the arithmetic from 23:30:00 to the close's end at 23:40:30, 630 seconds; the queue's failure said
        // after the close and not unfinishing the night; and the queue's own pass no run of the night.
        var finished = RunScreen.Night(FinishedNight, TenthOfSeptember, after, FifteenMinutes);

        Assert.Equal(NightStates.Finished, finished.State);
        Assert.Equal((503, 7, 0.012m, 1), (finished.StocksRead!.Value, finished.ProviderRequests, finished.ResearchSpend, finished.StepsRetried));
        Assert.Equal(630, finished.Seconds);
        Assert.Equal("overnight queue failed: database is locked", finished.AfterTheClose);
        Assert.Equal(
            [("Prices and calendar", 2, 20.0), ("Indicators and levels", 1, 240), ("Plans and moves", 0, 0), ("Readings and the list", 1, 4), ("Records", 1, 30), ("After the close", 1, 30)],
            finished.Groups.Select(group => (group.Name, group.Reached, group.Seconds)));
        Assert.DoesNotContain(finished.Groups, group => group.Stopped);
        Assert.Equal("Finished", MarkRenderer.NightHeadline(finished));
        Assert.Equal(
            "Started at 7:30 pm ET and closed its arithmetic in 10 min 30 s, inside its 15-minute deadline. It took 1 more try after a step stopped. After the close, overnight queue failed: database is locked",
            MarkRenderer.NightSaid(finished));

        // A step after the close stopped at the night's deadline: the checklist names it by its words and never by its stored name.
        RunStageRow[] late = [.. FinishedNight[..^3], LogRow(NightRun, "survivors", "2026-09-10T23:41:00Z", "2026-09-11T00:30:00Z", "stopped", detail: "step 'survivors' passed the night's deadline of 60 minute(s) and was stopped." + StageWords.OldBars)];
        var ended = RunScreen.Night(late, TenthOfSeptember, after, FifteenMinutes);

        Assert.Contains(
            RunScreen.Worries([], ended, [], [], late),
            worry => worry.Item == "Every step of the night finished" && worry.Why is { } why && why.StartsWith("after the close, ", StringComparison.Ordinal) && why.Contains("the step 'Changes that passed, followed each night' passed the night's deadline", StringComparison.Ordinal) && !why.Contains("every name is stale", StringComparison.Ordinal));

        // A stop at the levels before any close, with no try said to follow: left unfinished at the levels, with
        // its reason, and the group holding it marked.
        RunStageRow[] stopped =
        [
            LogRow(NightRun, "fetch", "2026-09-10T23:30:10Z", "2026-09-10T23:30:20Z"),
            LogRow(NightRun, "levels", "2026-09-10T23:31:00Z", "2026-09-10T23:45:00Z", "stopped", detail: "step 'levels' passed the night's deadline of 15 minute(s) and was stopped." + StageWords.OldBars),
        ];

        var stop = RunScreen.Night(stopped, TenthOfSeptember, after, FifteenMinutes);

        Assert.Equal((NightStates.Unfinished, "levels"), (stop.State, stop.StoppedAt));
        Assert.Equal("Left unfinished at support and resistance", MarkRenderer.NightHeadline(stop));
        Assert.Equal("It stopped at support and resistance: the step 'Support and resistance' passed the night's deadline of 15 minute(s) and was stopped. Last night's bars are kept and every name is stale.", MarkRenderer.NightSaid(stop));
        Assert.Equal(["Indicators and levels"], stop.Groups.Where(group => group.Stopped).Select(group => group.Name));
        Assert.Equal("fail", MarkRenderer.NightTone(stop.State));

        // The same stop with the row saying try 2 starts from the levels at 00:00: waiting to try again until that
        // instant and the deadline after it, 00:15:00 exactly, and left unfinished a second past it, since no try 2
        // wrote a row. The try that stopped is listed with its reason.
        RunStageRow[] waiting = [.. stopped, LogRow(NightRun, RunScreen.TryAgainStage, "2026-09-10T23:45:00Z", "2026-09-10T23:45:00Z", RunScreen.Waiting, detail: "try 2 of 4 starts from step 'levels' at 2026-09-11T00:00:00Z")];

        var wait = RunScreen.Night(waiting, TenthOfSeptember, At("2026-09-10T23:50:00Z"), FifteenMinutes);

        Assert.Equal((NightStates.Waiting, "levels", At("2026-09-11T00:00:00Z")), (wait.State, wait.StoppedAt, wait.NextTry!.Value));
        Assert.Equal("Waiting to try again", MarkRenderer.NightHeadline(wait));
        Assert.Equal("Try 1 stopped at support and resistance, and try 2 starts from that step at 8:00 pm ET. Until it finishes, tonight's list is the one before it.", MarkRenderer.NightSaid(wait));
        Assert.Equal("wait", MarkRenderer.NightTone(wait.State));
        Assert.Contains("<li data-try=\"1\" data-step=\"levels\"><b>Try 1</b> stopped at support and resistance: the step 'Support and resistance' passed the night's deadline", MarkRenderer.NightTries(wait), StringComparison.Ordinal);
        Assert.Equal(NightStates.Waiting, RunScreen.Night(waiting, TenthOfSeptember, At("2026-09-11T00:15:00Z"), FifteenMinutes).State);
        Assert.Equal(NightStates.Unfinished, RunScreen.Night(waiting, TenthOfSeptember, At("2026-09-11T00:15:01Z"), FifteenMinutes).State);

        // Try 2 under the first try's id with the mark and its number, from the levels: running while its last row
        // is inside its deadline, read with the fetch try 1 stored, and finished once it closes, one more try said.
        var second = NightRun + RunScreen.TryMark + "2";
        RunStageRow[] retried = [.. waiting, LogRow(second, "levels", "2026-09-11T00:00:00Z", "2026-09-11T00:04:00Z")];

        var running = RunScreen.Night(retried, TenthOfSeptember, At("2026-09-11T00:10:00Z"), FifteenMinutes);

        Assert.Equal((NightStates.Running, "levels"), (running.State, running.StoppedAt));
        Assert.Equal([(1, NightRun, "levels"), (2, second, (string?)null)], running.TriesMade.Select(attempt => (attempt.Number, attempt.RunId, attempt.StoppedAt)));
        Assert.Equal(
            [("Prices and calendar", 1), ("Indicators and levels", 1)],
            running.Groups.Where(group => group.Reached > 0).Select(group => (group.Name, group.Reached)));
        Assert.DoesNotContain(running.Groups, group => group.Stopped);

        RunStageRow[] closed = [.. retried, LogRow(second, "close", "2026-09-11T00:05:00Z", "2026-09-11T00:05:10Z", detail: "503 name(s) computed, 2 on the list")];
        var done = RunScreen.Night(closed, TenthOfSeptember, after, FifteenMinutes);

        Assert.Equal((NightStates.Finished, 1, 503), (done.State, done.StepsRetried, done.StocksRead!.Value));
        Assert.Equal(string.Empty, MarkRenderer.NightTries(done));

        // Neither a close nor a stop: running while its last row is inside the deadline, and left unfinished once
        // it is older, at the fifteen minutes exactly and a second past them, unless the night holds the lock.
        RunStageRow[] partway = [LogRow(NightRun, "fetch", "2026-09-10T23:30:10Z", "2026-09-10T23:30:20Z"), LogRow(NightRun, "levels", "2026-09-10T23:31:00Z", "2026-09-10T23:35:00Z")];

        Assert.Equal(NightStates.Running, RunScreen.Night(partway, TenthOfSeptember, At("2026-09-10T23:50:00Z"), FifteenMinutes).State);
        Assert.Equal(NightStates.Unfinished, RunScreen.Night(partway, TenthOfSeptember, At("2026-09-10T23:50:01Z"), FifteenMinutes).State);
        Assert.Equal(NightStates.Running, RunScreen.Night(partway, TenthOfSeptember, after, FifteenMinutes, heldBy: NightRun).State);
        Assert.Equal(NightStates.Unfinished, RunScreen.Night(partway, TenthOfSeptember, after, FifteenMinutes, heldBy: EarlierRun).State);
        Assert.Equal("levels", RunScreen.Night(partway, TenthOfSeptember, after, FifteenMinutes).StoppedAt);

        // No run of the night: not yet run until 00:30 UTC on the day after the session and never ran from then, and
        // no session on a Saturday; a queue's pass and a research pass are no run of the night.
        RunStageRow[] none = [.. FinishedNight.Where(row => !row.RunId.StartsWith("night-", StringComparison.Ordinal) || row.RunId.Contains("-queue-", StringComparison.Ordinal))];

        Assert.Equal(NightStates.NotYet, RunScreen.Night(none, TenthOfSeptember, At("2026-09-11T00:29:59Z"), FifteenMinutes).State);
        Assert.Equal(NightStates.NeverRan, RunScreen.Night(none, TenthOfSeptember, At("2026-09-11T00:30:00Z"), FifteenMinutes).State);
        Assert.Equal(NightStates.NoSession, RunScreen.Night([], new DateOnly(2026, 9, 12), after, FifteenMinutes).State);
        Assert.Equal(("wait", "fail", "quiet", "ok"), (MarkRenderer.NightTone(NightStates.NotYet), MarkRenderer.NightTone(NightStates.NeverRan), MarkRenderer.NightTone(NightStates.NoSession), MarkRenderer.NightTone(NightStates.Running)));
    }

    // Every stage a whole night writes is in exactly one of the six groups, read off the run log of the fixture's
    // night as the worker runs it, and the words a stop is written with are the night close's own.
    [Fact]
    public async Task EveryStageANightWritesIsInExactlyOneGroupAndAStopIsWrittenInTheNightsOwnWords()
    {
        var (store, code, _, error) = await FixtureReplay.NightAsync();

        using (store)
        {
            Assert.True(code == 0, error);

            var stages = new List<string>();

            using (var connection = new SqliteConnection($"Data Source={store.DatabaseFile}"))
            {
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = $"SELECT DISTINCT stage FROM run_log WHERE run_id = '{FixtureReplay.NightRunId}';";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    stages.Add(reader.GetString(0));
                }
            }

            Assert.True(stages.Count >= 20, $"The fixture's night wrote {stages.Count} stage(s), expected at least 20.");
            Assert.All(stages, stage => Assert.Single(RunScreen.StepGroups, group => group.Stages.Contains(stage)));
        }

        Assert.Equal(6, RunScreen.StepGroups.Count);
        Assert.Equal([NightClose.Failed, NightClose.Stopped, NightClose.Refused], RunScreen.StopOutcomes);
        Assert.Equal((NightClose.TryMark, NightClose.TryAgainStage, NightClose.Waiting), (RunScreen.TryMark, RunScreen.TryAgainStage, RunScreen.Waiting));
    }

    // 22.37: a flag new since the night before reaches the page a person reads the morning it appears, the row partial with its words.
    // see: The chart check reads every member's chart after the bars land and asks nothing of the network, and lists what it finds the morning it appears
    [Fact]
    public async Task ADividendWaitingIsNamedOnTheRunPage()
    {
        using var store = RunTopStore();

        var runId = FinishedNight[0].RunId;
        var at = FinishedNight[0].StartedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
            $"VALUES ('{runId}', 'actions', '{at}', '{at}', 'partial', 1, 0, 1, '0', '1 dividend(s) the answer does not yet carry: AMT 2026-09-29, last asked for on 2026-09-30');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = await client.GetStringAsync("/screens/run/2026-09-10");
        var region = page.IndexOf("<p class=\"failed\" data-stage=\"actions\" data-outcome=\"partial\"", StringComparison.Ordinal);

        Assert.True(region > 0);
        Assert.Contains("AMT 2026-09-29, last asked for on 2026-09-30", page[region..(region + 400)], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANewChartFlagIsNamedOnTheRunPageAndAQuietNightsIsNot()
    {
        using var store = RunTopStore();

        var runId = FinishedNight[0].RunId;
        var at = FinishedNight[0].StartedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        void Check(string outcome, string detail) => store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
            $"VALUES ('{runId}', 'chart-check', '{at}', '{at}', '{outcome}', 1, 0, 0, '0', '{detail}');");

        Check("ok", "a quiet night of the chart check");

        using (var host = new Host(store.Root))
        using (var client = host.CreateClient())
        {
            Assert.DoesNotContain("<p class=\"failed\" data-stage=\"chart-check\"", await client.GetStringAsync("/screens/run/2026-09-10"), StringComparison.Ordinal);
        }

        store.Execute("DELETE FROM run_log WHERE stage = 'chart-check';");
        Check("partial", "1 new since the night before: ABC e copied candle 2026-09-10");

        using (var host = new Host(store.Root))
        using (var client = host.CreateClient())
        {
            var page = await client.GetStringAsync("/screens/run/2026-09-10");
            var region = page.IndexOf("<p class=\"failed\" data-stage=\"chart-check\" data-outcome=\"partial\"", StringComparison.Ordinal);

            Assert.True(region > 0);
            Assert.Contains("1 new since the night before: ABC e copied candle 2026-09-10", page[region..(region + 400)], StringComparison.Ordinal);
        }
    }

    // The word the market is named by, worked by hand at each point of its rule and a hair either side.
    [Fact]
    public void TheMarketIsNamedByItsRuleAtTheFloorAndAtTheHealthyPoint()
    {
        Assert.Equal(MarketLabel.Weak, MarketLabel.For(0.4499, 0.45));
        Assert.Equal(MarketLabel.Mixed, MarketLabel.For(0.45, 0.45));
        Assert.Equal(MarketLabel.Mixed, MarketLabel.For(0.5999, 0.45));
        Assert.Equal(MarketLabel.Healthy, MarketLabel.For(0.60, 0.45));
        Assert.Equal(MarketLabel.Weak, MarketLabel.For(0.55, 0.60));
        Assert.Equal(MarketLabel.NotRead, MarketLabel.For(null, 0.45));
        Assert.Equal(0.60, MarketLabel.HealthyFrom);

        // By the strategies' own checks: one closed is never healthy however many stocks are up, all closed is weak however many are,
        // all open is healthy at the point and mixed a hair below it, and an unread share is no word whatever they say.
        Assert.Equal(MarketLabel.Mixed, MarketLabel.Of(0.75, 2, 3));
        Assert.Equal(MarketLabel.Weak, MarketLabel.Of(0.75, 0, 3));
        Assert.Equal(MarketLabel.Healthy, MarketLabel.Of(0.60, 3, 3));
        Assert.Equal(MarketLabel.Mixed, MarketLabel.Of(0.5999, 3, 3));
        Assert.Equal(MarketLabel.Mixed, MarketLabel.Of(0.323, 3, 3));
        Assert.Equal(MarketLabel.NotRead, MarketLabel.Of(null, 3, 3));
        Assert.Equal(MarketLabel.NotRead, MarketLabel.Of(null, 0, 3));

        // The Run page's picture takes the strategies' own where the night stored them, and its floor alone where it stored none.
        var night = new DateOnly(2026, 12, 31);
        var picture = new MarketPicture(night, new MarketView(night, 500, 500, 375, 0.75, 500, 300, 0.6, 500, 1.1), 0.45, []);

        Assert.Contains("<p class=\"mp-label\">A healthy market</p>", new MarkRenderer().MarketRegion(picture), StringComparison.Ordinal);
        Assert.Contains("<p class=\"mp-label\">A mixed market</p>", new MarkRenderer().MarketRegion(picture with { Checks = [Checked("pullback", true, 0.45), Checked("drift", false, 0.80)] }), StringComparison.Ordinal);
    }

    // A night over five members with a version open at a 45% floor, its run log finished and its market read at
    // 44%, and two sessions of closes and 200-day averages behind it.
    static TemporaryStore RunTopStore()
    {
        var store = new TemporaryStore().Migrated();
        var settings = FilterSettings.Proposed with { BreadthFloor = 0.45 };

        store.Execute(
            "INSERT INTO filter_version (version, settings, opened_at, closed_at, evidence) " +
            $"VALUES ('2', '{settings.Write()}', '2026-09-01T00:00:00Z', NULL, 'the operator''s ruling');" +
            "INSERT INTO list_rule (session_date, rule) VALUES ('2026-09-10', 'filter');" +
            "INSERT INTO market_reading (session_date, members, counted, above, breadth, counted_context, above_context, breadth_context, volume_counted, median_volume_ratio) " +
            "VALUES ('2026-09-10', 5, 5, 2, 0.44, 5, 3, 0.6, 5, 1.25);");

        // Each member passes a run of gates from the first: all five through the market, four through trend and
        // strength, three through the setup, two through the trigger and the trade, and one left after an
        // exclusion takes the other.
        (int Trend, int Setup, int Trigger, int Trade, string Exclusions, int Passed)[] members =
        [
            (1, 1, 1, 1, "[]", 1),
            (1, 1, 1, 1, "[\"earnings inside the holding window\"]", 0),
            (1, 1, 0, 0, "[]", 0),
            (1, 0, 0, 0, "[]", 0),
            (0, 0, 0, 0, "[]", 0),
        ];

        for (var at = 0; at < members.Length; at++)
        {
            var (trend, setup, trigger, trade, exclusions, passed) = members[at];

            store.Execute(
                "INSERT INTO gate_result (ticker, session_date, version, code, market, trend, setup, family, trigger_pass, trigger_event, trade, exclusions, passed, rank, gates) " +
                $"VALUES ('T{at}', '2026-09-10', '2', 'test', 1, {trend}, {setup}, {(setup == 1 ? "'pullback'" : "NULL")}, {trigger}, {trigger}, {trade}, '{exclusions}', {passed}, {(passed == 1 ? "1" : "NULL")}, '{{\"gates\":[],\"notes\":[]}}');");
        }

        // Two sessions of four names. On 2026-09-09 three of four close above their averages; on 2026-09-10 one of
        // four does, and a fifth name holds a close and no average, which the rule counts among the names and not
        // among those held: four of five hold both, more than half, so each session reads 0.75 and 0.25.
        foreach (var (session, closes) in new[] { ("2026-09-09", new[] { 11, 12, 13, 9 }), ("2026-09-10", new[] { 11, 9, 9, 9 }) })
        {
            for (var at = 0; at < closes.Length; at++)
            {
                store.Execute(
                    "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
                    $"VALUES ('T{at}', '{session}', '10', '14', '8', '{closes[at]}', 1000, 'test', '{session}T21:00:00Z', '{closes[at]}');" +
                    "INSERT INTO indicator (ticker, session_date, name, value, bar_count) " +
                    $"VALUES ('T{at}', '{session}', 'sma200', 10.0, 200);");
            }

            store.Execute(
                "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
                $"VALUES ('T4', '{session}', '10', '14', '8', '10', 1000, 'test', '{session}T21:00:00Z', '10');");
        }

        foreach (var row in FinishedNight)
        {
            store.Execute(
                "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
                $"VALUES ('{row.RunId}', '{row.Stage}', '{Stamped(row.StartedAt)}', '{Stamped(row.EndedAt)}', '{row.Outcome}', 0, 0, {row.NetworkRequests}, '{row.Spend}', '{row.Detail.Replace("'", "''", StringComparison.Ordinal)}');");
        }

        return store;

        static string Stamped(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task TheRunPageOpensOnTheNightTheMarketAndTheFunnelWithEveryTableFoldedBeneath()
    {
        using var store = RunTopStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run/2026-09-10"));

        // The order: the night, the market and the funnel above the detail.
        int At(string marker)
        {
            var at = page.IndexOf(marker, StringComparison.Ordinal);

            Assert.True(at >= 0, $"The run page draws no {marker}.");

            return at;
        }

        Assert.True(At("data-card=\"night\"") < At("data-card=\"market-picture\"") && At("data-card=\"market-picture\"") < At("data-card=\"funnel-picture\"") && At("data-card=\"funnel-picture\"") < At("<section class=\"run-detail\">"));

        // How the night went, as the rule gives it over the same rows the store holds.
        var night = Assert.Single(Blocks(page, "<div class=\"night-status\".*?</ol></div></div>"));

        Assert.Contains("data-state=\"finished\" data-tone=\"ok\" data-session=\"2026-09-10\" data-stocks-read=\"503\" data-requests=\"7\" data-spend=\"0.012\" data-retried=\"1\"", night, StringComparison.Ordinal);
        Assert.Contains("<p class=\"ns-headline\">Finished</p>", night, StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"closed its arithmetic in 10 min 30 s, inside its {EquityBrief.Core.Providers.RetryPolicy.Standard.Deadline.TotalMinutes:0}-minute deadline."), night, StringComparison.Ordinal);
        Assert.Equal(
            [.. RunScreen.StepGroups.Select(group => group.Name)],
            Regex.Matches(night, "<li data-group=\"([^\"]+)\"").Select(match => match.Groups[1].Value));
        Assert.Contains("<li data-group=\"Plans and moves\" data-reached=\"0\"><b>Plans and moves</b> not reached</li>", night, StringComparison.Ordinal);
        Assert.Contains("class=\"sb-unreached\" data-group=\"Plans and moves\"", night, StringComparison.Ordinal);

        foreach (var (figure, value) in new[] { ("stocks read", "503"), ("provider requests", "7"), ("research spend", "$0.01"), ("steps retried", "1") })
        {
            Assert.Contains($"<div class=\"tile\" data-figure=\"{figure}\"><b>{value}</b>", night, StringComparison.Ordinal);
        }

        // The market: 44% against the version's 45% floor reads weak, the context and the volume beside it, and the
        // line over the two sessions worked by hand.
        var market = Assert.Single(Blocks(page, "<div class=\"market-picture\".*?</svg></div></div>"));

        Assert.Contains("data-breadth=\"0.44\" data-floor=\"0.45\" data-healthy-from=\"0.6\" data-label=\"weak\" data-line=\"2\"", market, StringComparison.Ordinal);
        Assert.Contains("<p class=\"mp-label\">A weak market</p>", market, StringComparison.Ordinal);
        Assert.Contains("<p data-part=\"context\"><b>60%</b> above their 50-day average</p>", market, StringComparison.Ordinal);
        Assert.Contains("<p data-part=\"volume\"><b>1.25×</b> the index's usual volume", market, StringComparison.Ordinal);
        Assert.Contains("Weak below 45%, the market gate's floor, where the list lists nobody; healthy from 60% where every strategy that checks the market can buy; mixed between.", market, StringComparison.Ordinal);

        var line = await new ReadApi(store.DatabaseFile, FixedClock.At(Instant, EquityBrief.Core.Time.SessionZones.UnitedStates)).BreadthLineAsync(TenthOfSeptember, MarkRenderer.BreadthLineSessions);

        Assert.Equal([(new DateOnly(2026, 9, 9), 0.75, 4), (TenthOfSeptember, 0.25, 4)], line.Select(point => (point.Session, point.Share, point.Counted)));

        // The funnel: the counts through each check in turn, the one listed and the link to the night's list.
        var funnel = Assert.Single(Blocks(page, "<div class=\"funnel-picture\".*?</p></div>"));

        Assert.Equal(
            [("members", "5"), ("market", "5"), ("trend and strength", "4"), ("setup", "3"), ("trigger", "2"), ("trade", "2"), ("excluded", "1")],
            Regex.Matches(funnel, "<g data-step=\"([^\"]+)\" data-count=\"(\\d+)\">").Select(match => (match.Groups[1].Value, match.Groups[2].Value)));
        Assert.Contains("<b>1</b> stock(s) passed every one of the swing filter's checks this night. <a class=\"fp-open\" href=\"#/night/2026-09-10\">Open tonight's list", funnel, StringComparison.Ordinal);

        // From the 13.1 correction of 2026-10-21 the count is named as the swing filter's, since from 13.1 the setup
        // families draw tonight's list and a night can list picks the filter passed none of.
        Assert.DoesNotContain("on this night's list", page, StringComparison.Ordinal);

        // Every table the page drew before sits whole in a folded section beneath the pictures, the machine's among its health.
        var detail = page[At("<section class=\"run-detail run-health-detail\">")..];

        foreach (var card in new[] { "operational", "market", "funnel", "records", "overlap", "shadow", "stale", "harness" })
        {
            Assert.Matches($"<details class=\"fold\" data-fold=\"[a-z-]+\"><summary>[^<]+</summary>(?:(?!</details>).)*data-card=\"{card}\"", Regex.Replace(detail, "\\s+", " "));
        }
    }

    [Fact]
    public async Task AStoppedNightSaysWhereItStoppedAndWhyInRed()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            "('night-20260910T233000Z', 'fetch', '2026-09-10T23:30:10Z', '2026-09-10T23:30:20Z', 'ok', 0, 0, 1, '0', '')," +
            "('night-20260910T233000Z', 'levels', '2026-09-10T23:31:00Z', '2026-09-10T23:45:00Z', 'failed', 0, 0, 0, '0', 'step ''levels'' failed: SQLite Error 5: ''database is locked''.');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var night = Assert.Single(Blocks(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run/2026-09-10")), "<div class=\"night-status\".*?<ol class=\"step-groups\">.*?</ol></div></div>"));

        // No try said to follow the stop, so the night was left unfinished at the step it stopped at.
        Assert.Contains("data-state=\"left unfinished\" data-tone=\"fail\"", night, StringComparison.Ordinal);
        Assert.Contains("<p class=\"ns-headline\">Left unfinished at support and resistance</p>", night, StringComparison.Ordinal);
        Assert.Contains("It stopped at support and resistance: the step 'Support and resistance' failed: SQLite Error 5: 'database is locked'.", night, StringComparison.Ordinal);
        Assert.Contains("<li data-try=\"1\" data-step=\"levels\"><b>Try 1</b> stopped at support and resistance: the step 'Support and resistance' failed: SQLite Error 5: 'database is locked'.</li>", night, StringComparison.Ordinal);
        Assert.Contains("class=\"sb-stopped\" data-group=\"Indicators and levels\"", night, StringComparison.Ordinal);
        Assert.Contains("<li data-group=\"Indicators and levels\" data-reached=\"1\"><b>Indicators and levels</b> stopped here</li>", night, StringComparison.Ordinal);
    }

    // Status is drawn in the status tokens and never in a level's: every rule of the stylesheet drawing the Run
    // page's pictures names no level token, and every status token is used by those rules alone, and from 19.2 the
    // wait's amber by a provisional rule's pill and the failure's red by a stop and a failed pill, which share them;
    // and from the operator's answers of 2026-11-16 the wait's amber by the orders still waiting, a chip within 3% of its
    // buy price filled in the waiting colour.
    [Fact]
    public void TheRunPagesPicturesDrawInTheStatusColoursAndNeverInALevels()
    {
        string[] pictures = [".night-status", ".status-mark", ".step-bar", ".gauge", ".breadth-line", ".funnel-bars", ".market-picture", ".trades-ring", ".fresh-bars", ".fr-key", ".spend-bar", ".pass-bars", ".worries", ".worry-mark", ".progress-bar", ".band-dot", ".edge-line", ".share-bar", ".compare-picture", ".overlap-rings", ".checkpoint-picture", ".ck-", ".tag-wait", ".night-notice", ".report-table", ".lp-"];

        var rules = Regex.Matches(Stylesheet.Css, "([^{}]+)\\{([^{}]*)\\}")
            .Select(match => (Selector: match.Groups[1].Value.Trim(), Body: match.Groups[2].Value))
            .ToArray();

        var drawing = rules.Where(rule => pictures.Any(picture => rule.Selector.Contains(picture, StringComparison.Ordinal))).ToArray();

        Assert.True(drawing.Length >= 20, $"Read {drawing.Length} rule(s) drawing the Run page's pictures, expected at least 20.");
        Assert.All(drawing, rule => Assert.DoesNotMatch("var\\(--(?:sup|res|support|resistance)", rule.Body));

        foreach (var token in new[] { "--stat", "--stat-2", "--stat-fill", "--wait", "--wait-fill", "--fail", "--fail-fill" })
        {
            var users = rules.Where(rule => rule.Body.Contains($"var({token})", StringComparison.Ordinal)).ToArray();

            Assert.NotEmpty(users);
            // From 24.49 the blue top edge of the rules' folder tab, on the operator's order of 2026-11-28, which is never a level,
            // and the picker's waiting picks on its trades tab marked in the waiting colour; and Reached today's group of trades
            // under their stop, a status and never a level; and the order changes' count of sales, a status and never a level;
            // and a step of the off-peak run that stopped on an error, a status and never a level; and the bar's light, a status
            // and never a level; and the dots of an open trade's price now
            // and of what is coming up, which are no levels either; and a finished trade's replay, its buy, the day stepped to and
            // its account's numbered facts, where its stop and its take-profit take the colours of a loss and a gain; and the tag of
            // the orders a morning's news holds back, a status and never a level; and the market's word on Plans and the gauge beneath
            // it, in the waiting colour while it is mixed.
            Assert.All(users, rule => Assert.Contains(pictures.Append(".g-v.mixed").Append(".g-gauge i.mixed").Append(".oc-tag-back").Append(".rpl-").Append(".ot-").Append(".cg-").Append(".m-light").Append(".op-steps").Append(".run-").Append(".ns-").Append(".status-pill.provisional").Append(".status-pill.failed").Append(".stt").Append(".tl-stop").Append(".wo-").Append(".ft-rules").Append(".ap-st").Append(".grp.warnline").Append(".oc-n-sold"), picture => rule.Selector.Contains(picture, StringComparison.Ordinal)));
        }
    }
}
