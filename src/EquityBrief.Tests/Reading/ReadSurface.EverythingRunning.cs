using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The page of everything running over a register written here by hand: each test listed under its rule with what the rule does and what
// the test does instead, the totals what the register holds, a test added or changed or stopped told so at once, and the sweep's own
// reading of the register finding each line and each total of the page put wrong.
// see: Everything running lists each test as what its rule does and what the test does instead
public partial class ReadSurface
{
    static readonly DateTimeOffset RunsAt = new(2026, 12, 30, 23, 0, 0, TimeSpan.Zero);

    static IReadOnlyDictionary<string, double> Settings(params (string Key, double Value)[] settings) =>
        settings.ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal);

    static IReadOnlyDictionary<string, double> But(IReadOnlyDictionary<string, double> settings, params (string Key, double Value)[] moved)
    {
        var changed = new Dictionary<string, double>(settings, StringComparer.Ordinal);

        foreach (var (key, value) in moved)
        {
            changed[key] = value;
        }

        return changed;
    }

    static IReadOnlyDictionary<string, double> WithoutItsPlan(IReadOnlyDictionary<string, double> settings, params (string Key, double Value)[] moved) =>
        But(settings.Where(one => !one.Key.StartsWith("plan_", StringComparison.Ordinal)).ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal), moved);

    // Bounce on the S&P 500: waits up to 20 days for a further dip of 1.1 normal days' moves, its stop 4 under the price paid, the whole
    // sold at the first price level or at 2 times the risk where there is none.
    static readonly IReadOnlyDictionary<string, double> LargeBounce = Settings(
        ("strengthFloor", 0.5), ("depthLow", 1), ("depthHigh", 5), ("dryUpCeiling", 1e9), ("arrivalSessions", 3), ("earningsWindowSessions", 5), ("rewardToRiskFloor", 1.5), ("stopLow", 0.5), ("stopHigh", 4), ("breadthFloor", 0.45),
        ("marketGate", 1), ("trade", 1), ("plan_entry", 5), ("plan_distance", 1.13), ("plan_window", 20), ("plan_stop", 4), ("plan_sale", 1), ("plan_take_profit", 2), ("plan_take_profit_shape", 1));

    static readonly IReadOnlyDictionary<string, double> SmallBounce = Settings(
        ("strength", 0.5), ("depthLow", 1), ("depthHigh", 3), ("dryUp", 0), ("freshness", 3), ("rewardToRisk", 2.5), ("stopLow", 0.5), ("stopHigh", 2.5), ("band", 2), ("market", 0), ("largeBreadth", 0), ("breadthFloor", 0.35), ("floors", 1),
        ("lowestClose", 5), ("quality", 1), ("plan_entry", 5), ("plan_distance", 1), ("plan_window", 10), ("plan_stop", 3), ("plan_sale", 0), ("plan_take_profit", 1.5), ("plan_take_profit_shape", 3));

    static readonly IReadOnlyDictionary<string, double> LargeBreakout = Settings(
        ("highSessions", 126), ("volumeMultiple", 1.5), ("rangeCeiling", 0.85), ("stopMoves", 2), ("plan_entry", 4), ("plan_window", 20), ("plan_stop", 2.5), ("plan_sale", 2), ("plan_take_profit", 3), ("plan_take_profit_shape", 3));

    static readonly IReadOnlyDictionary<string, double> LargeEarnings = Settings(
        ("windowSessions", 3), ("reactionMoves", 0.5), ("volumeMultiple", 2), ("targetRiskMultiple", 2.5), ("stopFloorMoves", 0), ("plan_entry", 0), ("plan_range_ceiling", 0.5), ("plan_range_floor", 2), ("plan_stop", 2), ("plan_sale", 1), ("plan_take_profit", 3),
        ("plan_take_profit_shape", 2));

    static readonly IReadOnlyDictionary<string, double> SmallEarnings = Settings(
        ("windowSessions", 3), ("reactionMoves", 1), ("volumeMultiple", 2), ("targetMultiple", 2), ("stopFloor", 0), ("largeBreadth", 2), ("breadthFloor", 0), ("floors", 1), ("quality", 1));

    static readonly IReadOnlyDictionary<string, double> LargeHeavyweight = Settings(
        ("largest", 10), ("lookBack", 126), ("leaders", 1), ("fundReturn", 1), ("highBeta", 0), ("weekly", 0), ("soldOnLeading", 1), ("soldUnderAverage", 0));

    static readonly IReadOnlyDictionary<string, double> LargeQuality = Settings(("floor", 7), ("valuation", 1), ("trend", 0), ("book", 10), ("sale", 0));

    static readonly IReadOnlyDictionary<string, double> LargeImproving = Settings(("buy", 8), ("flag", 0), ("rise", 1), ("faster", 1), ("hold", 7), ("limit", 126));

    static CandidateRow Row(long id, string candidate, string evaluator, IReadOnlyDictionary<string, double> settings, DateTimeOffset at) =>
        new(id, candidate, evaluator, CandidateFamily.Registered, null, at, JsonSerializer.Serialize(settings));

    static CandidateRow Stopped(long id, string candidate, string evaluator, DateTimeOffset at) =>
        new(id, candidate + " stopped", evaluator, CandidateFamily.Retired, candidate, at, Evidence: "the operator's word");

    static DateTimeOffset On(int month, int day) => new(2026, month, day, 21, 0, 0, TimeSpan.Zero);

    // Bounce on the S&P 500 with two tests and on the S&P 600 with one, and Quality on the S&P 500 with one.
    static CandidateRow[] RunningRegister() =>
    [
        Row(1, "the live bounce", "swing-filter", LargeBounce, On(12, 1)),
        Row(2, "a stronger bounce", "swing-filter", But(LargeBounce, ("strengthFloor", 0.75)), On(12, 1)),
        Row(3, "a bounce in any market", "swing-filter", But(LargeBounce, ("marketGate", 0), ("depthHigh", 3)), On(12, 2)),
        Row(4, "the live small bounce", "pullback-600", SmallBounce, On(12, 1)),
        Row(5, "a small bounce at 2 to 1", "pullback-600", But(SmallBounce, ("rewardToRisk", 2)), On(12, 3)),
        Row(6, "the live quality", "quality-500", LargeQuality, On(12, 1)),
        Row(7, "a wider quality", "quality-500", But(LargeQuality, ("book", 20)), On(12, 1)),
    ];

    static readonly WaitingVariantRow OneWaits = new("the background bad open", "the live bounce", new DateOnly(2026, 11, 25), false, 0, 0, 0, null, 0, null) { Moves = Settings(("plan_range_floor", 2)) };

    static RunningHeld HeldOf(IReadOnlyList<CandidateRow> register, params WaitingVariantRow[] waiting) => RunningHeld.Of(register, RunsAt, PickerVersionsRead.None, [], [], waiting);

    static string RunningPageOf(IReadOnlyList<CandidateRow> register, string picked, UniverseChoice index, params WaitingVariantRow[] waiting) =>
        RunningPageWith(register, picked, index, [], waiting);

    static string RunningPageWith(IReadOnlyList<CandidateRow> register, string picked, UniverseChoice index, IReadOnlyList<WaitingIdea> ideas, params WaitingVariantRow[] waiting)
    {
        var strategies = EverythingRunning.Of(register, RunsAt);
        var waits = EverythingRunning.Waiting([.. waiting.Where(one => !one.Registered).Select(one => (one.Candidate, one.Live, one.Moves, one.WalkedFrom))], register, RunsAt);
        var view = new EverythingRunningView(
            new DateOnly(2026, 12, 30),
            EverythingRunningView.Pick(picked, strategies, waits.Count + ideas.Count),
            strategies,
            [.. Universes.Offered.Where(one => SharedPaper.RunsOn(one.Code)).Select(one => new RunningShared(one.Code, null))],
            waits) { Ideas = ideas };

        return SinglePageApp.RunningRegion(view, index, 100_000m, $"<span class=\"{Cards.PageIndex}\" data-page-index=\"{index.Word}\"></span>");
    }

    static string[] Miscounted(string page, RunningHeld held) => [.. SiteSweep.RunningCounts(page, held)];

    static string[] Misstated(string page, RunningHeld held) => [.. SiteSweep.RunningStatements(page, held)];

    // A row of the page as its cells' words: the test's name, what the rule does, what the test does and its effect.
    // What a waiting idea with no result on past prices says under its name.
    const string Owed = " No past result yet";

    static string[] RunningRow(string page, string key)
    {
        var row = Regex.Match(page, $"<tr data-running-(?:test|waits)=\"{Regex.Escape(key)}\".*?</tr>", RegexOptions.Singleline).Value;

        return [.. Regex.Matches(row, "<td[^>]*>(?<cell>.*?)</td>", RegexOptions.Singleline).Select(cell => Spaced(cell.Groups["cell"].Value))];
    }

    // The words of a piece of a page, those of two elements kept apart.
    static string Spaced(string html) => Regex.Replace(Regex.Replace(WebUtility.HtmlDecode(html), "<[^>]+>", " "), "\\s+", " ").Trim();

    [Fact]
    public void EveryTestIsListedUnderItsRuleAndTheTotalsAreWhatTheRegisterHolds()
    {
        var (register, held) = (RunningRegister(), HeldOf(RunningRegister(), OneWaits));
        var page = RunningPageOf(register, SetupFamilies.Pullback, Universes.Large, OneWaits);

        // Three rules, two shared accounts, four tests and one waiting.
        Assert.Contains("<b>10 on paper:</b> 3 main accounts, 2 shared accounts, 4 tests and 1 waiting.", page, StringComparison.Ordinal);
        Assert.Equal((3, 4), (held.Accounts, held.Tests));

        Assert.Equal(["Needs a stronger stock", "Stronger than half of the index", "Stronger than three quarters of it over the past year", "Fewer buys"], RunningRow(page, "a-stronger-bounce")[..4]);
        Assert.Equal("1 Dec", RunningRow(page, "a-stronger-bounce")[4]);

        // A test of two settings says both of each side and that it changes more than one thing.
        var two = RunningRow(page, "a-bounce-in-any-market");

        Assert.EndsWith(TestLine.MoreThanOne, two[0], StringComparison.Ordinal);
        Assert.Equal(("A dip of 1 to 5 normal days' moves", "Buys only while 45% of the index's stocks are above their 200-day average"), (Regex.Match(two[1], "A dip.*?moves").Value, Regex.Match(two[1], "Buys only.*").Value));
        Assert.Contains("Buys in any market", two[2], StringComparison.Ordinal);

        // A smaller range of dips buys fewer and any market more, so the two together buy differently.
        Assert.Equal("Buys differently", two[3]);

        // Each box opens the page on its own index with the strategy kept, and an address naming no strategy opens the first.
        Assert.Equal(
            ["GSPC 500", "MID 400", "SML 600"],
            Regex.Matches(page, "data-running-index=\"(?<code>[^\"]*)\"[^>]* href=\"#/paper/running\\?universe=(?<word>[0-9]+)&amp;of=pullback\"").Select(box => box.Groups["code"].Value + " " + box.Groups["word"].Value));

        foreach (var asked in new[] { null, "no strategy's name" })
        {
            Assert.Equal(SetupFamilies.Pullback, EverythingRunningView.Pick(asked, EverythingRunning.Of(register, RunsAt), 1));
        }

        // What waits opens while something does, and the first strategy once nothing is left to wait.
        Assert.Equal(EverythingRunningView.TheWaiting, EverythingRunningView.Pick("waiting", EverythingRunning.Of(register, RunsAt), 1));
        Assert.Equal(SetupFamilies.Pullback, EverythingRunningView.Pick("waiting", EverythingRunning.Of(register, RunsAt), 0));
        Assert.Equal(EverythingRunningView.TheShared, EverythingRunningView.Pick(null, [], 0));

        // Another index and another strategy show their own, and an index with no test says so.
        Assert.Equal("Room to rise at least 2.5 times the risk", RunningRow(RunningPageOf(register, SetupFamilies.Pullback, Universes.Small, OneWaits), "a-small-bounce-at-2-to-1")[1]);
        Assert.Equal(["Holds more stocks", "Holds up to 10 stocks", "Up to 20", "More buys"], RunningRow(RunningPageOf(register, QualityRule.Name, Universes.Large, OneWaits), "a-wider-quality")[..4]);
        Assert.Contains("No tests run on this index.", RunningPageOf(register, QualityRule.Name, Universes.Mid, OneWaits), StringComparison.Ordinal);

        // The waiting one is told the same way, beside the rule as it stands.
        Assert.Equal(["Buys however far below its price it opens", "Doesn't buy if it opens more than 2 normal days' moves below", "25 Nov"], RunningRow(RunningPageOf(register, "waiting", Universes.Large, OneWaits), "pullback GSPC")[1..]);

        // The sweep finds nothing on any of them.
        foreach (var picked in new[] { SetupFamilies.Pullback, QualityRule.Name, EverythingRunningView.TheShared, EverythingRunningView.TheWaiting })
        {
            foreach (var index in Universes.Offered)
            {
                var drawn = RunningPageOf(register, picked, index, OneWaits);

                Assert.Empty(Miscounted(drawn, held));
                Assert.Empty(Misstated(drawn, held));
            }
        }
    }

    // A test registered, registered again at another setting and stopped is told so by the register alone, the page's words and its totals
    // with it; and a waiting test that has registered since is on the list no more.
    [Fact]
    public void ATestAddedOrChangedOrStoppedIsToldSoByItself()
    {
        CandidateRow[] added = [.. RunningRegister(), Row(8, "a patient bounce", "swing-filter", But(LargeBounce, ("arrivalSessions", 5)), On(12, 10))];
        CandidateRow[] changed = [.. added, Row(9, "a patient bounce", "swing-filter", But(LargeBounce, ("arrivalSessions", 8)), On(12, 15))];
        CandidateRow[] stopped = [.. changed, Stopped(10, "a patient bounce", "swing-filter", On(12, 20))];

        string Page(CandidateRow[] register) => RunningPageOf(register, SetupFamilies.Pullback, Universes.Large);

        Assert.Equal(["Accepts a slower turn", "Turns back up within 3 trading days", "Within 5", "More buys", "10 Dec"], RunningRow(Page(added), "a-patient-bounce")[..5]);
        Assert.Contains(" 5 tests and 0 waiting", Page(added), StringComparison.Ordinal);
        Assert.Equal(["Within 8", "15 Dec"], new[] { RunningRow(Page(changed), "a-patient-bounce")[2], RunningRow(Page(changed), "a-patient-bounce")[4] });
        Assert.DoesNotContain("a-patient-bounce", Page(stopped), StringComparison.Ordinal);
        Assert.Contains(" 4 tests and 0 waiting", Page(stopped), StringComparison.Ordinal);

        Assert.All(new[] { added, changed, stopped }, register => Assert.Empty(Miscounted(Page(register), HeldOf(register)).Concat(Misstated(Page(register), HeldOf(register)))));

        // The page as it stood before each is found to miss the change.
        Assert.Contains("it draws Bounce in an uptrend's a-patient-bounce 0 times, and the store holds it 1 time", Miscounted(Page(RunningRegister()), HeldOf(added)));
        Assert.Contains("it draws Bounce in an uptrend's a-patient-bounce 1 time, and the store holds it 0 times", Miscounted(Page(changed), HeldOf(stopped)));

        var registered = OneWaits with { Registered = true };

        // Nothing waits: its choice is gone from the list and an address still asking for it opens the first strategy. The page is found
        // where it keeps the choice, and where it leaves it out while one waits.
        var (waits, none) = (RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large, OneWaits), RunningPageOf(RunningRegister(), EverythingRunningView.TheWaiting, Universes.Large, registered));

        Assert.Contains("data-running-pick=\"waiting\"", waits, StringComparison.Ordinal);
        Assert.DoesNotContain("data-running-pick=\"waiting\"", none, StringComparison.Ordinal);
        Assert.DoesNotContain(SinglePageApp.RunningWaits, none, StringComparison.Ordinal);
        Assert.Contains("data-running-of=\"pullback\"", none, StringComparison.Ordinal);
        Assert.Contains("its list names the tests waiting, and none waits", Miscounted(waits, HeldOf(RunningRegister(), registered)));
        Assert.Contains("its list leaves out the tests waiting, and the store holds 1", Miscounted(none, HeldOf(RunningRegister(), OneWaits)));
        Assert.Empty(Miscounted(RunningPageOf(RunningRegister(), EverythingRunningView.TheWaiting, Universes.Large, registered), HeldOf(RunningRegister(), registered)));
    }

    // What else could become a test, read off a store holding twelve such rows: two ideas still queued, a month of the picker's lessons
    // and one of its own rules wait, each listed once with the day it began to wait and counted among what waits; an idea started, one
    // stopped, lessons and a rule a version was made from, lessons never written, a rule that failed and one tested before its values
    // were kept are on no list. The sweep counts the store's rows by a reading of its own and names a row gone from the page, one drawn
    // twice and a count put wrong.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    [Fact]
    public async Task WhatCouldBecomeATestIsListedOnceAndCountedUntilItStarts()
    {
        using var store = new TemporaryStore().Migrated();
        var idea = IdeaGrammar.Parse("event breakout(500) · if volume_ratio above tenth 8 · buy next open · stop 2 typical days · take profit whole at 2 risks · sell after 63 sessions · cap 5 a night by strength highest").Line!;
        var book = BookGrammar.Parse("book 400 · rank by value_place 1 lowest · hold 5 · stop 2 typical days · take profit half at 2 risks · reshuffle weekly").Line!;

        foreach (var (id, index, family, line, passed) in new[] { (1, "GSPC", "breakout", idea.Canonical, "2026-12-03"), (2, "MID", BookGrammar.Family, book.Canonical, "2026-12-10"), (3, "GSPC", "breakout", idea.Canonical, "2026-12-03"), (4, "GSPC", "breakout", idea.Canonical, "2026-12-03") })
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO survivor (id, notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES ({id}, {id}, '{index}', '{family}', '{line}', '{{}}', '{passed}', '{passed}T23:00:00Z', 'r');"));
            store.Execute(FormattableString.Invariant($"INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES ({id}, '{passed}T23:00:00Z', 'queued', NULL, 'w', 'r');"));
        }

        store.Execute("INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES (3, '2026-12-05T23:00:00Z', 'registered', 'the breakout survivor 3', 'w', 'r'), (4, '2026-12-05T23:00:00Z', 'retired', NULL, 'w', 'r');");
        store.Execute(
            "INSERT INTO picker_lesson (id, run_id, index_code, month, closed, outcome, lessons, written_at) VALUES (1, 'r', 'GSPC', '2026-12', 40, 'written', '[\"Leave out stocks that just doubled.\"]', '2026-12-05T12:00:00Z'), "
            + "(2, 'r', 'MID', '2026-12', 40, 'written', '[\"Hold longer.\"]', '2026-12-05T12:00:00Z'), (3, 'r', 'SML', '2026-12', 4, 'too few closed picks', NULL, '2026-12-05T12:00:00Z');");

        foreach (var (id, verdict, cuts) in new[] { (1, "passed", "'{}'"), (2, "failed", "'{}'"), (3, "passed", "NULL"), (4, "passed", "'{}'"), (5, "near miss", "'{}'") })
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO notebook (id, entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ({id}, '2026-12-06T00:00:00Z', 'the picker', 'SML', 'every member', 'w', 'line {id}', '{verdict}', 'y', '2026-12-04', 'r');"));
            store.Execute(FormattableString.Invariant($"INSERT INTO picker_rule (id, run_id, index_code, ask, line, words, reason, outcome, notebook_id, written_at, cuts) VALUES ({id}, 'r', 'SML', {id}, 'line {id}', 'Buys the calmest stocks near a high.', 'y', 'tested', {id}, '2026-12-06T12:00:00Z', {cuts});"));
        }

        store.Execute(
            "INSERT INTO picker_version (index_code, made, made_from, lesson_id, notebook_id, made_on, run_id, written_at) VALUES "
            + "('MID', 1, 'lessons', 2, NULL, '2026-12-05', 'r', '2026-12-05T12:00:00Z'), ('SML', 1, 'rule', NULL, 4, '2026-12-06', 'r', '2026-12-06T12:00:00Z');");

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(RunsAt, SessionZones.UnitedStates));
        var ideas = await read.WaitingIdeasAsync();
        var held = HeldOf(RunningRegister(), OneWaits) with { Ideas = (await read.RunningHeldAsync(new DateOnly(2026, 12, 30))).Ideas };

        Assert.Equal(["idea-1 breakout GSPC 2026-12-03", "idea-2 quality MID 2026-12-10", "lessons-1 picker GSPC 2026-12-05", "rule-1 picker SML 2026-12-06"], ideas.Select(one => FormattableString.Invariant($"{one.Key} {one.Strategy} {one.Index} {one.Since:yyyy-MM-dd}")));
        Assert.Equal(["idea-1", "idea-2", "lessons-1", "rule-1"], held.Ideas);

        var page = RunningPageWith(RunningRegister(), EverythingRunningView.TheWaiting, Universes.Large, ideas, OneWaits);

        Assert.Contains("<b>14 on paper:</b> 3 main accounts, 2 shared accounts, 4 tests and 5 waiting.", page, StringComparison.Ordinal);
        Assert.Contains("No test starts by itself. Each one here is only followed until you say yes, and holds no account. A strategy has room for 8 tests on an index.</p>", page, StringComparison.Ordinal);
        Assert.Equal([$"{StrategyNames.Of("breakout")}, S&P 500{Owed}", IdeaWords.Plain(idea.Words), "3 Dec"], RunningRow(page, "idea-1"));
        Assert.Equal([$"{StrategyNames.Of(QualityRule.Name)}, S&P 400{Owed}", IdeaWords.Plain(book.Words), "10 Dec"], RunningRow(page, "idea-2"));
        Assert.Equal(["AI stock picker, S&P 500", WaitingIdea.WithLessons + " Leave out stocks that just doubled.", "5 Dec"], RunningRow(page, "lessons-1"));
        Assert.Equal(["AI stock picker, S&P 600", "Buys the calmest stocks near a high.", "6 Dec"], RunningRow(page, "rule-1"));
        Assert.DoesNotContain("volume_ratio", page, StringComparison.Ordinal);
        Assert.Empty(Miscounted(page, held));

        // A row gone, a row drawn twice, a count put wrong, and what waits left out of the total are each named.
        var row = Regex.Match(page, "<tr data-running-waits=\"rule-1\".*?</tr>", RegexOptions.Singleline).Value;

        Assert.Equal(["it draws the tests waiting's rule-1 0 times, and the store holds it 1 time"], Miscounted(page.Replace(row, string.Empty, StringComparison.Ordinal), held));
        Assert.Equal(["it draws the tests waiting's rule-1 2 times, and the store holds it 1 time"], Miscounted(page.Replace(row, row + row, StringComparison.Ordinal), held));
        Assert.Contains("it counts 1 waiting, and the store holds 5", Miscounted(RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large, OneWaits), held));
        Assert.Contains("it counts 10 on paper, and the store holds 14", Miscounted(RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large, OneWaits), held));
    }

    // Bounce on the S&P 400 as an idea's line states it: fifteen ideas around one set of settings, as the weekly search left them, and
    // the plan each keeps, its rule's own.
    const string MidPlan = "buy 2.16 typical days under the close within 20 sessions · stop 3 typical days · take profit half at 1.5 risks then first band · sell after 63 sessions";

    static string MidLine(string strength = "0.4", string breadth = "0.4", string depth = "1 to 5", int arrival = 8, string reward = "2.5", int band = 6) =>
        FormattableString.Invariant($"event pullback(400) loose · filter strength {strength}, breadth {breadth}, depth {depth}, dry-up 1.5, arrival {arrival}, reward {reward}, stop 0.5 to 4, band {band} · {MidPlan}");

    static readonly string[] MidLines =
    [
        MidLine(depth: "1 to 4", reward: "1.5"), MidLine(depth: "1 to 4", reward: "2"), MidLine(reward: "1.5"), MidLine(reward: "2"), MidLine(depth: "1.5 to 5", reward: "1.5"), MidLine(depth: "1.5 to 5", reward: "2"),
        MidLine(breadth: "0.45", reward: "1.5"), MidLine(strength: "0.5", depth: "1.5 to 5", reward: "1.5"), MidLine(strength: "0.5", depth: "1.5 to 5", reward: "2"),
        MidLine(arrival: 1), MidLine(arrival: 2), MidLine(arrival: 3), MidLine(arrival: 5), MidLine(band: 0), MidLine(band: 4),
    ];

    // The rule those ideas would be tests of, at the settings the S&P 400's runs: a stronger stock, a smaller dip and a lower share of
    // the market than any of them asks, and checks of its own they state nothing of.
    static IReadOnlyDictionary<string, double> MidBounce()
    {
        var settings = new Dictionary<string, double>(
            Settings(("strength", 0.75), ("depthLow", 1), ("depthHigh", 3), ("dryUp", 1.5), ("freshness", 8), ("rewardToRisk", 2), ("stopLow", 0.5), ("stopHigh", 4), ("band", 6), ("market", 0), ("largeBreadth", 0), ("breadthFloor", 0.35), ("floors", 1), ("lowestClose", 5), ("quality", 2)),
            StringComparer.Ordinal);

        foreach (var (name, value) in PlanHook.ParametersOf(Survivors.PlanOf(IdeaGrammar.Parse(MidLine()).Line!)))
        {
            settings[name] = value;
        }

        return settings;
    }

    // An idea that moves a strategy's own settings is told as a test is, what the rule does beside what the test does instead, each
    // setting read off the rule running now on its own index, and two that move the same one have names of their own. The page says how
    // many could not start even on a yes. No word of the line the search wrote is drawn, and no five rows read alike.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    [Fact]
    public async Task AnIdeaOfAStrategysOwnSettingsIsToldBesideItsRule()
    {
        using var store = new TemporaryStore().Migrated();

        foreach (var (line, id) in MidLines.Select((line, at) => (IdeaGrammar.Parse(line).Line!.Canonical, at + 1)))
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO survivor (id, notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES ({id}, {id}, 'MID', 'pullback', '{line}', '{{}}', '2026-12-03', '2026-12-03T23:00:00Z', 'r');"));
            store.Execute(FormattableString.Invariant($"INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES ({id}, '2026-12-03T23:00:00Z', 'queued', NULL, 'w', 'r');"));
        }

        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, registered_at) VALUES "
            + $"(1, 'the live mid bounce', 'r', 't', 'pullback-400', '{JsonSerializer.Serialize(MidBounce())}', 'v', 'registered', '2026-12-01T21:00:00Z');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = await client.GetStringAsync("/screens/paper/running?universe=400&of=waiting");

        const string Where = "Bounce in an uptrend, S&P 400 ";

        const string Strong = "Stronger than three quarters of the index";
        const string Small = "A dip of 1 to 3 normal days' moves";
        const string Open = "Buys only while 35% of the index's stocks are above their 200-day average";
        const string Weaker = "Stronger than 40% of it over the past year";
        const string Lower = "Buys only while 40% of the index's stocks are above their 200-day average";

        // One that moves the rule's strength, dip and market says each on both sides, one that leaves its room to rise alone says
        // nothing of that, and one that moves it as well says it too.
        Assert.Equal([Where + "Accepts a weaker stock: number 4 " + TestLine.MoreThanOne + Owed, $"{Strong} {Small} {Open}", $"{Weaker} A dip of 1 to 5 {Lower}", "3 Dec"], RunningRow(page, "idea-4"));
        Assert.Equal(
            [Where + "Accepts a weaker stock: number 9 " + TestLine.MoreThanOne + Owed, $"{Strong} {Small} {Open}", $"Stronger than half of it over the past year A dip of 1.5 to 5 {Lower}", "3 Dec"],
            RunningRow(page, "idea-9"));
        Assert.Equal([$"{Strong} {Small} Room to rise at least 2 times the risk {Open}", $"{Weaker} A dip of 1 to 4 Room to rise at least 1.5 times {Lower}", "3 Dec"], RunningRow(page, "idea-1")[1..]);

        // The one thing none of the others does is in its name, and the market's share is the line's own.
        Assert.Equal(
            [
                Where + "Accepts a weaker stock: turns back up within 1 " + TestLine.MoreThanOne + Owed,
                $"{Strong} {Small} Turns back up within 8 trading days Room to rise at least 2 times the risk {Open}",
                $"{Weaker} A dip of 1 to 5 Turns back up within 1 Room to rise at least 2.5 times {Lower}", "3 Dec",
            ],
            RunningRow(page, "idea-10"));
        Assert.StartsWith(Where + "Accepts a weaker stock: a support level of any strength", RunningRow(page, "idea-14")[0], StringComparison.Ordinal);
        Assert.Equal(
            (Where + "Accepts a weaker stock: buys only while 45% of the index's stocks are above their 200-day average " + TestLine.MoreThanOne + Owed, $"{Weaker} A dip of 1 to 5 Room to rise at least 1.5 times {Lower.Replace("40%", "45%", StringComparison.Ordinal)}"),
            (RunningRow(page, "idea-7")[0], RunningRow(page, "idea-7")[2]));

        // Each of the fifteen has a name of its own, and no setting stands without words.
        string[] names = [.. Enumerable.Range(1, MidLines.Length).Select(id => RunningRow(page, FormattableString.Invariant($"idea-{id}"))[0])];

        Assert.Equal(MidLines.Length, names.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(TestWords.NoWords, page, StringComparison.Ordinal);

        // None could start on a yes until what it made on past prices beside the rule is worked. One is, in both spans of years, and another
        // in the later alone: each then stands with its rule and the fund under it, and the rest are still owed theirs.
        Assert.Contains("data-running-owed=\"15\">15 of these have no result on past prices beside their rule as it runs now, so they can't start, even with your yes.</p>", WebUtility.HtmlDecode(page), StringComparison.Ordinal);
        Assert.DoesNotContain("data-past-read", page, StringComparison.Ordinal);

        var desk = new Worker.Loop.SurvivorDesk(FixedClock.At(RunsAt, SessionZones.UnitedStates), store.DatabaseFile);

        Checks.FixtureExpectations.PastStored(store, (await desk.TestOfAsync(4)).Test!, half: "long");
        Checks.FixtureExpectations.PastStored(store, (await desk.TestOfAsync(4)).Test!);
        Checks.FixtureExpectations.PastStored(store, (await desk.TestOfAsync(9)).Test!);

        using var later = new Host(store.Root, FixedClock.At(RunsAt.AddMinutes(1), SessionZones.UnitedStates));
        using var reader = later.CreateClient();
        var worked = await reader.GetStringAsync("/screens/paper/running?universe=400&of=waiting");

        string[] Beneath(string key) =>
            [.. Regex.Matches(Regex.Match(worked, $"<tr class=\"er-past\" data-past-of=\"{key}\"[^>]*>.*?</tr>", RegexOptions.Singleline).Value, "<div class=\"er-half\"[^>]*>(?<half>.*?)</div>", RegexOptions.Singleline).Select(half => Spaced(half.Groups["half"].Value))];

        const string Later = "2019 to 2026 This test $330,000 $210,000 to $450,000, 800 trades The rule $300,000 $200,000 to $400,000, 900 trades The fund $240,000 Ahead of the rule in 150 of 200 runs";

        Assert.Equal([Later.Replace("2019 to 2026", "2005 to 2018", StringComparison.Ordinal), Later], Beneath("idea-4"));
        Assert.Equal([Later], Beneath("idea-9"));
        Assert.Empty(Beneath("idea-1"));
        Assert.DoesNotContain(Owed, RunningRow(worked, "idea-4")[0], StringComparison.Ordinal);
        Assert.EndsWith(Owed, RunningRow(worked, "idea-1")[0], StringComparison.Ordinal);
        Assert.Contains("data-running-owed=\"13\">13 of these have no result", worked, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(worked, "data-past-read>Under each test stands what \\$100,000 became on past prices. It is the middle of 200 runs, "));
        Assert.Empty(RepeatedRows.Past(worked));
        Assert.Empty(RepeatedSentences.Past(worked));

        // Five tests that came out alike are no five rows alike, each result belonging to the test above it.
        var beneath = Regex.Match(worked, "<tr class=\"er-past\" data-past-of=\"idea-9\"[^>]*>.*?</tr>", RegexOptions.Singleline).Value;
        var alike = worked.Replace(beneath, string.Concat(Enumerable.Repeat(beneath, 5)), StringComparison.Ordinal);

        Assert.Empty(RepeatedRows.Past(alike));
        Assert.NotEmpty(RepeatedRows.Past(alike.Replace(" data-past-of=\"idea-9\"", string.Empty, StringComparison.Ordinal)));

        // The check of every page holds each result drawn to the store's own rows, whichever figure of it is the wrong one.
        var stored = HeldOf(RunningRegister()) with { Pasts = await new Data.PaperReads(store.DatabaseFile).TestPastsAsync() };

        string[] Untrue(string page) => [.. SiteSweep.RunningPasts(page, stored)];

        Assert.Equal(3, stored.Pasts.Count);
        Assert.Empty(Untrue(worked));
        Assert.All(
            new[] { ("2005 to", "2006 to"), ("to 2026<", "to 2025<"), ("$330,000", "$330,001"), ("$210,000", "$210,001"), ("$450,000", "$450,001"), ("800 trades", "801 trades"), ("$300,000", "$300,001"), ("$200,000", "$200,001"), ("$400,000", "$400,001"), ("900 trades", "901 trades"), ("$240,000", "$240,001"), ("150 of 200", "151 of 200"), ("150 of 200", "150 of 201") },
            put =>
            {
                Assert.Contains(put.Item1, worked, StringComparison.Ordinal);
                Assert.NotEmpty(Untrue(worked.Replace(put.Item1, put.Item2, StringComparison.Ordinal)));
            });
        Assert.Equal(
            $"it says of a test of {StrategyNames.Of(SetupFamilies.Pullback)} on the S&P 600: \"{Later}\", and the store holds no such result",
            Untrue(worked.Replace("data-past-in=\"pullback MID\"", "data-past-in=\"pullback SML\"", StringComparison.Ordinal))[^1]);
        Assert.Equal(
            $"it says of a test of {StrategyNames.Of(BreakoutRule.Name)} on the S&P 400: \"{Later}\", and the store holds no such result",
            Untrue(worked.Replace("data-past-in=\"pullback MID\"", "data-past-in=\"breakout MID\"", StringComparison.Ordinal))[^1]);
        Assert.Equal(["it draws a past result of pullback, which names no strategy on an index"], Untrue(worked.Replace("data-past-in=\"pullback MID\"", "data-past-in=\"pullback\"", StringComparison.Ordinal)).Distinct());

        foreach (var word in new[] { "gate", "filter", "session", "past case", "band of strength", "its loose" })
        {
            Assert.DoesNotContain(word, Regex.Replace(Regex.Match(page, "<section class=\"everything-running\".*", RegexOptions.Singleline).Value, "<[^>]+>", " "), StringComparison.OrdinalIgnoreCase);
        }

        Assert.Empty(RepeatedRows.Past(page));

        // The sweep holds what each says its rule does to that rule's own settings, as it does a test's.
        var held = await new ReadApi(store.DatabaseFile, FixedClock.At(RunsAt, SessionZones.UnitedStates)).RunningHeldAsync(new DateOnly(2026, 12, 30));
        var dip = $">{Small}<";

        Assert.Equal(stored.Pasts, held.Pasts);

        Assert.Equal(MidLines.Length, Regex.Count(page, Regex.Escape(dip)));
        Assert.Empty(Misstated(page, held));
        Assert.Equal(
            ["it says Bounce in an uptrend on the S&P 400 does this: \"A dip of 1 to 4 normal days' moves\", and the settings it runs with say otherwise"],
            Misstated(page.Replace(dip, dip.Replace("1 to 3", "1 to 4", StringComparison.Ordinal), StringComparison.Ordinal), held).Distinct());
    }

    // An idea that also chooses by a reading and one of a group of stocks keep the words they came with, and each draws its result beneath
    // it, read beside the rule of its own index though the strategy runs on another too. One whose cut points are not stored states no
    // settings a result could be of, so it is owed one and the page is drawn as ever.
    [Fact]
    public async Task AnIdeaInItsOwnWordsDrawsItsResultBesideTheRuleOfItsOwnIndex()
    {
        using var store = new TemporaryStore().Migrated();

        const string Tenths = "[0.5,0.6,0.7,0.8,0.9,1.0,1.2,2.0,3.0]";
        var reading = IdeaGrammar.Parse("event breakout(500) · if volume_ratio above tenth 8 · buy next open · stop 2 typical days · take profit whole at 2 risks · sell after 63 sessions · cap 5 a night by strength highest").Line!.Canonical;
        var book = BookGrammar.Parse("book 400 · rank by value_place 1 lowest · hold 5 · stop 2 typical days · take profit half at 2 risks · reshuffle weekly").Line!.Canonical;

        foreach (var (id, index, family, line, cuts) in new[] { (1, "GSPC", "breakout", reading, $"{{\"volume_ratio\":{Tenths}}}"), (2, "MID", BookGrammar.Family, book, $"{{\"value_place\":{Tenths}}}"), (3, "GSPC", "breakout", reading, "{}") })
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO survivor (id, notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES ({id}, {id}, '{index}', '{family}', '{line}', '{cuts}', '2026-12-03', '2026-12-03T23:00:00Z', 'r');"));
            store.Execute(FormattableString.Invariant($"INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES ({id}, '2026-12-03T23:00:00Z', 'queued', NULL, 'w', 'r');"));
        }

        foreach (var (id, name, evaluator, settings) in new[] { (1, "the live breakout rule", "breakout", LargeBreakout), (2, "the live mid breakout", "breakout-400", LargeBreakout), (3, "the live mid quality", "quality-400", LargeQuality) })
        {
            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, registered_at) VALUES "
                + FormattableString.Invariant($"({id}, '{name}', 'r', 't', '{evaluator}', '{JsonSerializer.Serialize(settings)}', 'v', 'registered', '2026-12-01T21:00:00Z');"));
        }

        var desk = new Worker.Loop.SurvivorDesk(FixedClock.At(RunsAt, SessionZones.UnitedStates), store.DatabaseFile);

        Checks.FixtureExpectations.PastStored(store, (await desk.TestOfAsync(1)).Test!);
        Checks.FixtureExpectations.PastStored(store, (await desk.TestOfAsync(2)).Test!);

        using var host = new Host(store.Root, FixedClock.At(RunsAt, SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var page = await client.GetStringAsync("/screens/paper/running?universe=500&of=waiting");

        Assert.Equal(["idea-1", "idea-2"], Regex.Matches(page, "<tr class=\"er-past\" data-past-of=\"(?<idea>[^\"]*)\"").Select(one => one.Groups["idea"].Value));
        Assert.Equal($"{StrategyNames.Of(BreakoutRule.Name)}, S&P 500", RunningRow(page, "idea-1")[0]);
        Assert.Equal($"{StrategyNames.Of(QualityRule.Name)}, S&P 400", RunningRow(page, "idea-2")[0]);
        Assert.Equal($"{StrategyNames.Of(BreakoutRule.Name)}, S&P 500{Owed}", RunningRow(page, "idea-3")[0]);
    }

    // An idea a test could run today says nothing of that, one that leaves out its rule's checks and one that asks what no test does say
    // so apart; and an idea choosing by a reading, and one whose strategy runs no rule on its index, keep the words they came with.
    [Fact]
    public void AnIdeaThatCouldNotStartOnAYesSaysSo()
    {
        WaitingIdea Idea(string key, string strategy, string index, string line) => new(key, strategy, index, ["As it came."], new DateOnly(2026, 12, 3)) { Idea = IdeaGrammar.Parse(line).Line! };

        const string Plan = "buy next open · stop 2 typical days · take profit whole at 2 risks · sell after 63 sessions";
        var starts = Idea("starts", SetupFamilies.Pullback, "GSPC", "event pullback(500) loose · filter strength 0.6, breadth 0.45, depth 1 to 5, dry-up 1.25, arrival 3, reward 1.5, stop 0.5 to 4, band 0 · " + Plan);
        var without = Idea("without", SetupFamilies.Pullback, "MID", MidLine(reward: "2"));
        var asks = Idea("asks", SetupFamilies.Pullback, "GSPC", "event pullback(500) loose · filter strength 0.6, breadth off, depth 1 to 5, dry-up off, arrival 3, reward 1.5, stop 0.5 to 4, band 0 · " + Plan);
        var reads = Idea("reads", SetupFamilies.Pullback, "GSPC", "event pullback(500) · if volume_ratio above tenth 8 · " + Plan);

        var orders = Idea("orders", SetupFamilies.Pullback, "GSPC", "event pullback(500) · " + Plan + " · cap 5 a night by strength highest");
        var told = EverythingRunning.Told([starts, without, asks, reads, orders], RunningRegister(), RunsAt);

        // The S&P 400 runs no Bounce in this register, the third states no ceiling a registration could hold, the fourth chooses by a
        // reading and the fifth buys in the order of one.
        Assert.Equal(["starts"], told.Where(idea => idea.Line is not null).Select(idea => idea.Key));

        // Its own plan stands whole in the place of the rule's, with nothing kept of the distance that one waits for.
        Assert.Equal(
            ["Stronger than 60% of it over the past year", "Volume in the dip under 1.25 times usual", "Buys at the next open", "Its stop is 2 normal days' moves under the price paid", "Sells it all at 2 times the risk"],
            told[0].Line!.TestSays);

        var band = IdeaGrammar.Parse("event pullback(500) · buy next open · stop 2 typical days · take profit first band · sell after 63 sessions · cap 5 a night by strength highest").Line!;

        Assert.Equal(
            ["plan_entry", "plan_sale", "plan_stop", "plan_window"],
            Survivors.Parameters(band, LargeBounce, new Dictionary<string, double[]>()).Keys.Where(key => key.StartsWith("plan_", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

        // One at the very settings its rule came to run says it would test nothing.
        var same = But(MidBounce(), ("strength", 0.4), ("depthHigh", 5), ("rewardToRisk", 2.5), ("market", 0.4), ("breadthFloor", 0.4));
        CandidateRow[] moved = [.. RunningRegister(), Row(8, "the live mid bounce", "pullback-400", same, On(12, 1))];

        Assert.Equal(TestWords.SameAsItsRule, Assert.Single(EverythingRunning.Told([Idea("same", SetupFamilies.Pullback, "MID", MidLine())], moved, RunsAt)).Line);

        string Said(params WaitingIdea[] ideas) => WebUtility.HtmlDecode(string.Concat(Regex.Matches(RunningPageWith(RunningRegister(), EverythingRunningView.TheWaiting, Universes.Large, ideas), "<p class=\"er-note\" data-running-(?:owed=\"\\d+\"|never=\"\\d+\"|picker-past)>(?<said>[^<]*)</p>").Select(one => one.Groups["said"].Value + "|")));

        const string OneOwed = "1 of these has no result on past prices beside its rule as it runs now, so it can't start, even with your yes.|";

        WaitingIdea Worked(WaitingIdea idea) => idea with { Past = [new("recent", new DateOnly(2019, 1, 2), new DateOnly(2026, 12, 29), new(200, 2m, 1m, 3m), 4, new(200, 2m, 1m, 3m), 4, 90, 2m)] };

        Assert.Equal(string.Empty, Said(Worked(told[0])));
        Assert.Equal(OneOwed, Said(told[0]));
        Assert.Equal(OneOwed, Said(Worked(told[0]), told[1]));
        Assert.Equal("1 of these asks for something a test can't do yet, so it can't start.|", Said(told[2]));
        Assert.Equal(
            "2 of these have no result on past prices beside their rule as it runs now, so they can't start, even with your yes.|2 of these ask for something a test can't do yet, so they can't start.|",
            Said(told[0], told[1], told[2], told[2] with { Key = "another" }));
        Assert.Equal(
            "The AI stock picker's ideas have no result on past prices. The model has read about those years, so a test on them would show nothing. Each can only be judged from the day it starts.|",
            Said(new WaitingIdea("lessons-1", EverythingRunning.Picker, "GSPC", ["As it came."], new DateOnly(2026, 12, 5))));

        Assert.Equal(["Bounce in an uptrend, S&P 500 Can't run as a test yet", "As it came.", "3 Dec"], RunningRow(RunningPageWith(RunningRegister(), EverythingRunningView.TheWaiting, Universes.Large, told), "reads"));
    }

    // A filter's dials in place of a rule's own, each by the name the rule states it under. On the S&P 400's and 600's its market level is
    // the market check's as well, the one level such a rule may state, and nought and no check where the filter reads no market.
    [Fact]
    public void AFiltersDialsStandUnderTheNamesItsRuleStates()
    {
        EquityBrief.Core.Sweep.IdeaFilter Dials(string line) => IdeaGrammar.Parse(line).Line!.Filter!;

        var mid = PullbackDials.With(MidBounce(), Dials(MidLine("0.5", "0.45", "1.5 to 4", 3, "2", 4).Replace("stop 0.5 to 4, band", "stop 1 to 2.5, band", StringComparison.Ordinal)));

        Assert.Equal((0.45, 0.0), (mid["breadthFloor"], mid["largeBreadth"]));
        Assert.Equal((0.5, 0.45, 1.5, 4.0, 1.5, 3.0, 2.0, 1.0, 2.5, 4.0), (mid["strength"], mid["market"], mid["depthLow"], mid["depthHigh"], mid["dryUp"], mid["freshness"], mid["rewardToRisk"], mid["stopLow"], mid["stopHigh"], mid["band"]));
        Assert.Equal(MidBounce().Count, mid.Count);

        var unread = PullbackDials.With(MidBounce(), Dials(MidLine(breadth: "off").Replace("dry-up 1.5", "dry-up off", StringComparison.Ordinal)));

        Assert.Equal((0.0, 0.0), (unread["market"], unread["dryUp"]));
        Assert.Equal((0.0, 2.0), (unread["breadthFloor"], unread["largeBreadth"]));

        var large = PullbackDials.With(LargeBounce, Dials(MidLine(breadth: "off").Replace("pullback(400)", "pullback(500)", StringComparison.Ordinal)));

        Assert.Equal((0.0, 0.45, 0.4), (large["marketGate"], large["breadthFloor"], large["strengthFloor"]));
        Assert.Equal(LargeBounce.Count, large.Count);
    }

    // The rule registered again at other settings: each line says what it does now, a test at the settings it moved to tests nothing, and
    // the page as it stood before is found by each line that no longer holds.
    [Fact]
    public void WhatARuleDoesIsWhatTheVersionRunningNowDoes()
    {
        CandidateRow[] moved = [.. RunningRegister(), Row(8, "the live bounce", "swing-filter", But(LargeBounce, ("strengthFloor", 0.75), ("breadthFloor", 0.6)), On(12, 20))];
        var (before, now) = (RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large), RunningPageOf(moved, SetupFamilies.Pullback, Universes.Large));

        Assert.Contains("Buys only while 60% of the index's stocks are above their 200-day average", RunningRow(now, "a-bounce-in-any-market")[1], StringComparison.Ordinal);
        Assert.Contains("Stronger than three quarters of the index", RunningRow(now, "a-bounce-in-any-market")[1], StringComparison.Ordinal);
        Assert.Equal(("Version 1, since 1 Dec", "Version 2, since 21 Dec"), (Began(before), Began(now)));

        // What the S&P 500's own box says of the version running, which the other indexes' boxes beside it say of theirs.
        static string Began(string page) => Regex.Match(page, "data-running-index=\"GSPC\".*?<span class=\"er-itv\">(?<said>[^<]*)</span>", RegexOptions.Singleline).Groups["said"].Value;

        Assert.Empty(Misstated(now, HeldOf(moved)));
        Assert.Equal(
            [
                "it says Bounce in an uptrend on the S&P 500 does this: \"Stronger than half of the index\", and the settings it runs with say otherwise",
                "it says Bounce in an uptrend on the S&P 500 does this: \"Buys only while 45% of the index's stocks are above their 200-day average\", and the settings it runs with say otherwise",
            ],
            Misstated(before, HeldOf(moved)));

        // Registered again at the settings it runs, under its own name or another, it is the same version since the same day.
        Assert.All(
            new[] { "the live bounce", "the live bounce named again" },
            name => Assert.Equal("Version 1, since 1 Dec", Began(RunningPageOf([.. RunningRegister(), Row(8, name, "swing-filter", LargeBounce, On(12, 20))], SetupFamilies.Pullback, Universes.Large))));

        // Another rule put live since is the one running, and the one before it is told beside it.
        CandidateRow[] second = [.. RunningRegister(), Row(8, "the live bounce put in later", "swing-filter", But(LargeBounce, ("breadthFloor", 0.6)), On(12, 20))];
        var later = RunningPageOf(second, SetupFamilies.Pullback, Universes.Large);

        Assert.Equal(
            ("Buys only while 60% of the index's stocks are above their 200-day average", "45% of them"),
            (RunningRow(later, "the-live-bounce")[1], RunningRow(later, "the-live-bounce")[2]));
        Assert.Empty(Misstated(later, HeldOf(second)).Concat(Miscounted(later, HeldOf(second))));
    }

    // What a test alone is called and said to do: a perfect score is said so and any other higher score is not, a nearer stop sells
    // sooner and a further one gives more room. A setting that moves nothing is left out of what a test of another changes, and one
    // no words are written for is said so and never left out.
    [Fact]
    public void ATestIsCalledByWhatItsSettingDoes()
    {
        string[] Told(string evaluator, string strategy, IReadOnlyDictionary<string, double> rule, IReadOnlyDictionary<string, double> test) =>
            RunningRow(RunningPageOf([Row(1, "the live rule", evaluator, rule, On(12, 1)), Row(2, "test 1", evaluator, test, On(12, 1))], strategy, Universes.Large), "test-1");

        Assert.Equal("Needs a perfect score", Told("improving-500", ImprovingRule.Name, LargeImproving, But(LargeImproving, ("buy", 9)))[0]);
        Assert.Equal("Needs a higher score", Told("improving-500", ImprovingRule.Name, But(LargeImproving, ("buy", 7)), LargeImproving)[0]);
        Assert.Equal("Sells a loser sooner", Told("swing-filter", SetupFamilies.Pullback, LargeBounce, But(LargeBounce, ("plan_stop", 2.5)))[0]);
        Assert.Equal("Gives a loser more room", Told("swing-filter", SetupFamilies.Pullback, But(LargeBounce, ("plan_stop", 2.5)), LargeBounce)[0]);

        var patient = Told("drift", DriftRule.Name, LargeEarnings, But(LargeEarnings, ("windowSessions", 5)));

        Assert.Equal(["Buys later after the report", "Within 3 trading days of the report", "Within 5", "More buys"], patient[..4]);
        Assert.Equal(patient, Told("drift", DriftRule.Name, LargeEarnings, But(LargeEarnings, ("windowSessions", 5), ("stopFloorMoves", 1))));

        TestSettings With(string words) => new([new RuleChip("a setting added since", words)], LargeBounce);

        Assert.Equal(new TestLine(TestWords.NoWords, TestWords.NoWords, TestWords.NoWords, TestWords.Buys, 1) { Whole = TestWords.NoWords }, TestWords.Of(SetupFamilies.Pullback, With("at 1"), With("at 2")));
        Assert.Null(TestWords.Of(SetupFamilies.Pullback, With("at 1"), With("at 1")));
    }

    // The money of a rule and of each test: the rule's beside what its fund made over the same days, and each test's beside its rule's,
    // said to be better or worse by which made more.
    [Fact]
    public void ATestsMoneyStandsBesideItsRulesAndTheRulesBesideItsFund()
    {
        var register = RunningRegister();
        var strategies = EverythingRunning.Of(register, RunsAt);

        // Started with 100,000 each: the rule made 900 where its fund moved 0.7%, and the tests made 1,100.40 and 650 over the same days.
        static PaperStatement Holding(decimal now, double? fund = null) => new(100_000m, now, now, [], fund);

        RunningTest[] tests =
        [
            .. strategies[0].Rules[0].Tests.Select((test, at) => at == 0
                ? test with { Account = Holding(101_100.40m), AgainstItsRule = 200.40m }
                : test with { Account = Holding(100_650m), AgainstItsRule = -250m }),
        ];
        var rule = strategies[0].Rules[0] with { Account = Holding(100_900m, 0.007), Tests = tests };
        var view = new EverythingRunningView(new DateOnly(2026, 12, 30), SetupFamilies.Pullback, [strategies[0] with { Rules = [rule, .. strategies[0].Rules.Skip(1)] }, .. strategies.Skip(1)], [], []);
        var page = SinglePageApp.RunningRegion(view, Universes.Large, 100_000m);

        Assert.Equal(700m, rule.FundMade);
        Assert.Equal("Made +$900 · its fund +$700", WebUtility.HtmlDecode(Regex.Replace(Regex.Match(page, "data-running-made=\"900.00\">(?<said>.*?)</span><span class=\"er-itv\">", RegexOptions.Singleline).Groups["said"].Value, "<[^>]+>", string.Empty)));
        Assert.Equal(["+$1,100", "$200 better"], RunningRow(page, "a-stronger-bounce")[5..]);
        Assert.Equal(["+$650", "$250 worse"], RunningRow(page, "a-bounce-in-any-market")[5..]);
    }

    // The sweep of every page reads this one wherever it stands in the site, and finds a total put wrong on it.
    [Fact]
    public async Task TheSweepOfEveryPageHoldsWhatRunsToWhatTheStoreHolds()
    {
        var (page, held) = (RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large, OneWaits), HeldOf(RunningRegister(), OneWaits));

        async Task<string[]> Swept(string html) =>
        [
            .. (await SiteSweep.CheckAsync(
                    new SiteSweep.Drawn("/screens/paper/running?universe=500", "S&P 500", string.Empty, 200, html, TimeSpan.Zero, false),
                    new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal),
                    _ => Task.FromResult<OrderStatusBook?>(null),
                    away: false,
                    onPaper: held))
                .Found.Select(found => found.Words),
        ];

        Assert.DoesNotContain(await Swept(page), words => words.StartsWith("it counts ", StringComparison.Ordinal) || words.StartsWith("it says Bounce", StringComparison.Ordinal));

        var wrong = await Swept(page.Replace("data-running-tests=\"4\"", "data-running-tests=\"5\"", StringComparison.Ordinal).Replace("Stronger than half of the index", "Stronger than two thirds of the index", StringComparison.Ordinal));

        const string Made = "<tr class=\"er-past\" data-past-of=\"one\" data-past-in=\"pullback GSPC\"><td colspan=\"4\"><div class=\"er-half\">2019 to 2026 This test $1</div></td></tr>";

        Assert.Contains("it says of a test of Bounce in an uptrend on the S&P 500: \"2019 to 2026 This test $1\", and the store holds no such result", await Swept(page + Made));
        Assert.Contains("it counts 5 tests, and the store holds 4", wrong);
        Assert.Contains("it says Bounce in an uptrend on the S&P 500 does this: \"Stronger than two thirds of the index\", and the settings it runs with say otherwise", wrong);
    }

    // Every setting of every strategy moved one at a time, told from the rule's side and from the test's: no line is without words, no two
    // tests of a strategy are named alike, the check holds each thing said of the rule, and finds each figure in it put wrong.
    public static TheoryData<string> MovedStrategies => new(MovedOf.Keys);

    // What each test beneath moves, in their order, worked by hand from what each setting does: more buys, fewer, fewer or smaller,
    // buys or sells differently, another order, nothing.
    static readonly Dictionary<string, string> EffectsOf = new(StringComparer.Ordinal)
    {
        ["bounce on the large caps"] = "FFFFMFFFFM FFFFFB-OOO SFFBBBBBBB BSSFSSSSSS SBBSS",
        ["bounce on the small caps"] = "FFMFMMMMMB FMFSSSSSB",
        ["breakout on the large caps"] = "FMFMMNFFSS",
        ["strong earnings on the large caps"] = "MFFFNFBBBS BS",
        ["strong earnings on the small caps"] = "SSMFBFFF SSSSSSSSSS",
        ["sector heavyweights on the large caps"] = "MMBBMBFBSS SSBB",
        ["quality on the large caps"] = "FMFFMS",
        ["fundamentals on the large caps"] = "FFMMSS",
    };

    static char EffectLetter(string effect) => effect switch
    {
        TestWords.More => 'M',
        TestWords.Fewer => 'F',
        TestWords.Smaller => '-',
        TestWords.Buys => 'B',
        TestWords.Sells => 'S',
        TestWords.Order => 'O',
        TestWords.Nothing => 'N',
        _ => '?',
    };

    // The older menu's way of selling at a standing target, and one of each kind of that menu, with and without what a trade must be up.
    static readonly double AtTheTouch = ExitMenu.Swing.Single(one => one.Kind == ExitKind.Standing).Number;

    static readonly double[] EachWay = [.. ExitMenu.Swing.GroupBy(one => (one.Kind, one.J > 0, one.X > 0)).Select(ways => (double)ways.First().Number)];

    static readonly Dictionary<string, (string Evaluator, string Strategy, UniverseChoice Index, IReadOnlyDictionary<string, double> Rule, IReadOnlyDictionary<string, double>[] Tests)> MovedOf = new(StringComparer.Ordinal)
    {
        ["bounce on the large caps"] = ("swing-filter", SetupFamilies.Pullback, Universes.Large, LargeBounce,
        [
            But(LargeBounce, ("strengthFloor", 0.6667)), But(LargeBounce, ("depthHigh", 3)), But(LargeBounce, ("depthLow", 2)), But(LargeBounce, ("dryUpCeiling", 0.8)), But(LargeBounce, ("arrivalSessions", 5)),
            But(LargeBounce, ("earningsWindowSessions", 10)), But(LargeBounce, ("rewardToRiskFloor", 2)), But(LargeBounce, ("stopHigh", 3)), But(LargeBounce, ("stopLow", 1)), But(LargeBounce, ("marketGate", 0)), But(LargeBounce, ("breadthFloor", 0.6)),
            But(LargeBounce, ("skipDeteriorating", 1)), But(LargeBounce, ("leaderSectors", 4), ("leaderShareOf", 4)), But(LargeBounce, ("bestOf", 3)), But(LargeBounce, ("raisedEstimates", 1)), But(LargeBounce, ("reward_traded", 2)), But(LargeBounce, ("exposure", 0.4)),
            But(LargeBounce, ("order_expected", 1)), But(LargeBounce, ("ranking", 1)), But(LargeBounce, ("ranking", 2)), But(LargeBounce, ("time_limit", 40)), But(LargeBounce, ("per_night", 3)), But(LargeBounce, ("also_" + LedgerReadings.All[0].Column + "_above", 1)),
            But(LargeBounce, ("plan_window", 10)), But(LargeBounce, ("plan_distance", 0.5)), But(LargeBounce, ("plan_entry", 4), ("plan_distance", 0)), But(LargeBounce, ("plan_entry", 1), ("plan_distance", 0)), But(LargeBounce, ("plan_entry", 2), ("plan_distance", 0)),
            But(LargeBounce, ("plan_entry", 3), ("plan_distance", 0)), But(LargeBounce, ("plan_entry", 1), ("plan_distance", 0), ("plan_stop", -1)), But(LargeBounce, ("plan_entry", 0), ("plan_distance", 0), ("plan_window", 0)), But(LargeBounce, ("plan_stop", 2.5)), But(LargeBounce, ("plan_stop", -2)),
            But(LargeBounce, ("plan_range_floor", 2)), But(LargeBounce, ("plan_sessions", 20)), But(LargeBounce, ("plan_take_profit", 3)), But(LargeBounce, ("plan_take_profit_shape", 2)), But(LargeBounce, ("plan_take_profit_shape", 3)), But(LargeBounce, ("plan_sale", 3)),
            But(LargeBounce, ("plan_sale", 2)), But(LargeBounce, ("plan_sale", 3), ("plan_take_profit", 0), ("plan_take_profit_shape", 0)), WithoutItsPlan(LargeBounce), WithoutItsPlan(LargeBounce, ("trade", 0)), WithoutItsPlan(LargeBounce, ("exit", AtTheTouch)), WithoutItsPlan(LargeBounce, ("exit", 1)),
        ]),
        ["bounce on the small caps"] = ("pullback-600", SetupFamilies.Pullback, Universes.Small, SmallBounce,
        [
            But(SmallBounce, ("strength", 0.6667)), But(SmallBounce, ("strength", 0.6)), But(SmallBounce, ("depthHigh", 5)), But(SmallBounce, ("dryUp", 0.8)), But(SmallBounce, ("freshness", 5)), But(SmallBounce, ("rewardToRisk", 2)), But(SmallBounce, ("stopHigh", 4)), But(SmallBounce, ("band", 0)),
            But(SmallBounce, ("largeBreadth", 2)), But(SmallBounce, ("largeBreadth", 1)), But(SmallBounce, ("breadthFloor", 0.5)), But(SmallBounce, ("quality", 0)), But(SmallBounce, ("quality", 2)), But(SmallBounce, ("plan_sale", 1)), But(SmallBounce, ("plan_sale", 2)),
            But(SmallBounce, ("plan_sale", 3)), But(SmallBounce, ("plan_take_profit_shape", 1)), But(SmallBounce, ("plan_take_profit_shape", 2)), WithoutItsPlan(SmallBounce),
        ]),
        ["breakout on the large caps"] = ("breakout", BreakoutRule.Name, Universes.Large, LargeBreakout,
        [
            But(LargeBreakout, ("highSessions", 251)), But(LargeBreakout, ("highSessions", 63)), But(LargeBreakout, ("volumeMultiple", 2)), But(LargeBreakout, ("rangeCeiling", 1)), But(LargeBreakout, ("rangeCeiling", 0)), But(LargeBreakout, ("stopMoves", 3)),
            But(LargeBreakout, ("indexAverageSessions", 200)), But(LargeBreakout, ("vixLookbackSessions", 10)), But(LargeBreakout, ("plan_sale", 0)), WithoutItsPlan(LargeBreakout, ("stopMoves", 3)),
        ]),
        ["strong earnings on the large caps"] = ("drift", DriftRule.Name, Universes.Large, LargeEarnings,
        [
            But(LargeEarnings, ("windowSessions", 5)), But(LargeEarnings, ("reactionMoves", 1)), But(LargeEarnings, ("reactionMoves", 2)), But(LargeEarnings, ("volumeMultiple", 3)), But(LargeEarnings, ("stopFloorMoves", 1)), But(LargeEarnings, ("readingVersion", 1)),
            But(LargeEarnings, ("plan_range_ceiling", 1)), But(LargeEarnings, ("plan_range_ceiling", 0), ("plan_range_floor", 0)), But(LargeEarnings, ("plan_entry", 6), ("plan_window", 10), ("plan_range_ceiling", 0), ("plan_range_floor", 0)), But(LargeEarnings, ("plan_sale", 0)),
            WithoutItsPlan(LargeEarnings), WithoutItsPlan(LargeEarnings, ("exit", AtTheTouch)),
        ]),
        ["strong earnings on the small caps"] = ("drift-600", DriftRule.Name, Universes.Small, SmallEarnings,
        [
            But(SmallEarnings, ("targetMultiple", 3)), But(SmallEarnings, ("stopFloor", 1)), But(SmallEarnings, ("wideWindow", 10)), But(SmallEarnings, ("peers", 1)), But(SmallEarnings, ("entry", 1)), But(SmallEarnings, ("revenueGrew", 1)),
            But(SmallEarnings, ("largeBreadth", 0), ("breadthFloor", 0.4)), But(SmallEarnings, ("largeBreadth", 1), ("breadthFloor", 0.4)), .. EachWay.Select(way => But(SmallEarnings, ("exit", way))),
        ]),
        ["sector heavyweights on the large caps"] = ("heavyweight", HeavyweightRule.Name, Universes.Large, LargeHeavyweight,
        [
            But(LargeHeavyweight, ("largest", 20)), But(LargeHeavyweight, ("largest", 0)), But(LargeHeavyweight, ("lookBack", 63)), But(LargeHeavyweight, ("lookBack", 251)), But(LargeHeavyweight, ("leaders", 2)), But(LargeHeavyweight, ("fundReturn", 0)),
            But(LargeHeavyweight, ("highBeta", 1)), But(LargeHeavyweight, ("weekly", 1)), But(LargeHeavyweight, ("soldUnderAverage", 1)), But(LargeHeavyweight, ("soldOnLeading", 0), ("soldUnderAverage", 1)), But(LargeHeavyweight, ("book_stop", 2), ("book_take_profit", 3)),
            But(LargeHeavyweight, ("book_stop", 4), ("book_take_profit", 3), ("book_take_profit_half", 1)), But(LargeHeavyweight, ("book_holds", 20)), But(LargeHeavyweight, ("book_reshuffle", 10)),
        ]),
        ["quality on the large caps"] = ("quality-500", QualityRule.Name, Universes.Large, LargeQuality,
        [
            But(LargeQuality, ("floor", 8)), But(LargeQuality, ("valuation", 0)), But(LargeQuality, ("valuation", 2)), But(LargeQuality, ("trend", 1)), But(LargeQuality, ("book", 20)), But(LargeQuality, ("sale", 1)),
        ]),
        ["fundamentals on the large caps"] = ("improving-500", ImprovingRule.Name, Universes.Large, LargeImproving,
        [
            But(LargeImproving, ("buy", 9)), But(LargeImproving, ("flag", 1)), But(LargeImproving, ("rise", 0)), But(LargeImproving, ("faster", 0)), But(LargeImproving, ("hold", 6)), But(LargeImproving, ("limit", 63)),
        ]),
    };

    [Theory]
    [MemberData(nameof(MovedStrategies))]
    public void EachSettingMovedIsToldAndHeldToTheRuleFromEitherSide(string named)
    {
        var (evaluator, strategy, index, rule, tests) = MovedOf[named];
        CandidateRow[] register = [Row(1, "the live rule", evaluator, rule, On(12, 1)), .. tests.Select((test, at) => Row(at + 2, "test " + (at + 1), evaluator, test, On(12, 1)))];
        var (page, held) = (RunningPageOf(register, strategy, index), HeldOf(register));

        Assert.DoesNotContain(TestWords.NoWords, WebUtility.HtmlDecode(page), StringComparison.Ordinal);
        Assert.Empty(Miscounted(page, held));
        Assert.True(Misstated(page, held) is { Length: 0 }, string.Join("\n", Misstated(page, held)));

        var names = Regex.Matches(page, "<td class=\"nm\"><a [^>]*>(?<name>[^<]*)</a>").Select(one => one.Groups["name"].Value).ToArray();

        Assert.Equal(tests.Length, names.Length);
        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());

        var effects = EffectsOf[named].Replace(" ", string.Empty, StringComparison.Ordinal);

        Assert.Equal(effects, string.Concat(tests.Select((_, at) => EffectLetter(RunningRow(page, "test-" + (at + 1))[3]))));
        FindsEachFigurePutWrong(page, held);

        // The rule at each test's settings, and the test at the rule's: what one way buys more the other buys fewer, and neither is told
        // as a test of nothing.
        foreach (var (test, effect) in tests.Zip(effects))
        {
            CandidateRow[] turned = [Row(1, "the live rule", evaluator, test, On(12, 1)), Row(2, "test 1", evaluator, rule, On(12, 1))];
            var (other, holds) = (RunningPageOf(turned, strategy, index), HeldOf(turned));
            var line = RunningRow(other, "test-1");

            Assert.DoesNotContain(TestWords.NoWords, WebUtility.HtmlDecode(other), StringComparison.Ordinal);
            Assert.NotEqual(TestWords.SameAsItsRule.Name, line[0]);
            Assert.True(Misstated(other, holds) is { Length: 0 }, string.Join("\n", Misstated(other, holds)));
            Assert.Contains(EffectLetter(line[3]), effect switch { 'F' or '-' => "M", 'M' => "F", 'N' => "N", _ => "BSO" });
            FindsEachFigurePutWrong(other, holds);
        }

        // Each figure a setting of the rule states, put wrong on the page.
        void FindsEachFigurePutWrong(string drawn, RunningHeld kept)
        {
            foreach (Match cell in Regex.Matches(drawn, "data-rule-does>(?<said>.*?)</td>", RegexOptions.Singleline))
            {
                foreach (Match figure in Regex.Matches(cell.Groups["said"].Value, "(?<![0-9A-Za-z.&#;-])[0-9]+(?:\\.[0-9]+)?(?![0-9.]*-day| out of 9, )"))
                {
                    var at = cell.Groups["said"].Index + figure.Index;
                    var wrong = drawn[..at] + (double.Parse(figure.Value, CultureInfo.InvariantCulture) + 1).ToString("0.##", CultureInfo.InvariantCulture) + drawn[(at + figure.Length)..];

                    Assert.True(Misstated(wrong, kept).Length > 0, $"{named}: {figure.Value} put wrong is not found in \"{WebUtility.HtmlDecode(cell.Groups["said"].Value)}\"");
                }
            }
        }
    }

    // A difference no words are written for is said so, which the check finds, and never told as a test of nothing: two learned scores
    // that differ in their weights alone, and two readings of the market's health.
    [Fact]
    public void ASettingWithNoWordsIsNeverToldAsATestOfNothing()
    {
        var score = RuleHooks.ScorePrefix + LedgerReadings.All[0].Column;

        foreach (var (rule, test) in new[]
        {
            (But(LargeBounce, (score, 1)), But(LargeBounce, (score, 2))),
            (But(LargeBounce, (RuleHooks.ExposureParameter, 0.4)), But(LargeBounce, (RuleHooks.ExposureParameter, 0.5))),
        })
        {
            CandidateRow[] register = [Row(1, "the live rule", "swing-filter", rule, On(12, 1)), Row(2, "test 1", "swing-filter", test, On(12, 1))];
            var page = RunningPageOf(register, SetupFamilies.Pullback, Universes.Large);

            Assert.Equal(TestWords.NoWords, RunningRow(page, "test-1")[0]);
            Assert.Contains("it draws a setting no words are written for", Miscounted(page, HeldOf(register)));
        }

        CandidateRow[] same = [Row(1, "the live rule", "swing-filter", LargeBounce, On(12, 1)), Row(2, "test 1", "swing-filter", LargeBounce, On(12, 1))];

        Assert.Equal([TestWords.SameAsItsRule.Name, TestWords.SameAsItsRule.Rule, TestWords.SameAsItsRule.Test, TestWords.Nothing], RunningRow(RunningPageOf(same, SetupFamilies.Pullback, Universes.Large), "test-1")[..4]);
    }

    // Tests of one name are told apart by what one does that none of the others does, said whole; one that does nothing more than the
    // others keeps the plain name, and where two or more do, each is told by its place. A name no other has is left as it is.
    [Fact]
    public void TestsOfOneNameAreToldApartByWhatEachDoesAlone()
    {
        static TestLine Named(string name, string test, string? whole = null) => new(name, "The rule", test, TestWords.Fewer, 1) { Whole = whole };

        static string[] Names(params TestLine?[] lines) => [.. TestWords.ToldApart(lines).Select(line => line?.Name ?? "none")];

        var high = Named("Needs a one-year high", "Highest in a year", "Highest close in a year");

        Assert.Equal(
            ["Needs a one-year high", "Needs a one-year high: volume at least 2 times usual", "none", "Holds more stocks"],
            Names(high, Named("Needs a one-year high", "Highest close in a year. Volume at least 2 times usual"), null, Named("Holds more stocks", "Up to 20")));
        Assert.Equal(["Needs a one-year high: number 1", "Holds more stocks", "Needs a one-year high: number 2"], Names(high, Named("Holds more stocks", "Up to 20"), high));
        Assert.Equal(["Waits for a dip: waits up to 10 days", "Waits for a dip: waits up to 20 days"], Names(Named("Waits for a dip", "10", "Waits up to 10 days"), Named("Waits for a dip", "20", "Waits up to 20 days")));
        Assert.Equal(["Needs a one-year high"], Names(high));
    }

    // Each total and each choice of the page put wrong is named with what the store holds.
    [Fact]
    public void ATotalOrAChoiceOfThePageThatIsNotTheStoresIsNamed()
    {
        var held = HeldOf(RunningRegister(), OneWaits);
        var page = RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large, OneWaits);

        string[] Put(string from, string to)
        {
            Assert.Contains(from, page, StringComparison.Ordinal);

            return Miscounted(page.Replace(from, to, StringComparison.Ordinal), held);
        }

        Assert.Contains("it counts 5 tests, and the store holds 4", Put("data-running-tests=\"4\"", "data-running-tests=\"5\""));
        Assert.Contains("it counts 11 on paper, and the store holds 10", Put("data-running-paper=\"10\"", "data-running-paper=\"11\""));
        Assert.Contains("it counts 0 waiting, and the store holds 1", Put("data-running-waiting=\"1\"", "data-running-waiting=\"0\""));
        Assert.Equal(["its words say 5 tests, and it counts 4"], Put(" 4 tests and 1 waiting", " 5 tests and 1 waiting"));
        Assert.Equal(["it says no total of what runs on paper"], Put(" on paper:</b>", " running:</b>"));
        Assert.Equal(["it shows the S&P 500, and the menu above it the S&P 600"], Put("data-page-index=\"500\"", "data-page-index=\"600\""));
        Assert.Equal(["its list of strategies says 2 tests beside Bounce in an uptrend, and the store holds 3"], Put("<span>3 tests</span></a>", "<span>2 tests</span></a>"));
        Assert.Equal(["its box for the S&P 500 says 1 tests of Bounce in an uptrend, and the store holds 2"], Put("Has not traded yet</span><span class=\"er-itv\">2 tests", "Has not traded yet</span><span class=\"er-itv\">1 tests"));
        Assert.Contains("its list of strategies leaves out Quality at a fair price, which runs", Put("data-running-pick=\"quality\"", "data-running-pick=\"drift\""));
        Assert.Contains("its list of strategies names Strong earnings, which does not run", Put("data-running-pick=\"quality\"", "data-running-pick=\"drift\""));
        Assert.Contains("its list leaves out the tests waiting, and the store holds 1", Put("data-running-pick=\"waiting\"", "data-running-pick=\"shared\""));
        Assert.Contains("it draws Bounce in an uptrend's a-stronger-bounce 0 times, and the store holds it 1 time", Put("data-running-test=\"a-stronger-bounce\"", "data-running-test=\"another-bounce\""));

        // The box marked as shown is another index's.
        var marked = Regex.Replace(page, "(?<box><a class=\"er-it\" data-running-index=\"GSPC\"[^>]*?) aria-current=\"true\"", "${box}");

        Assert.Equal(["its boxes mark the S&P 500 as not shown, and it shows the S&P 500"], Miscounted(marked, held));

        // A thing said of a rule that no setting is read for, and one that says the rule leaves out what it asks for.
        Assert.Equal(
            ["it says Bounce in an uptrend on the S&P 500 does this: \"Buys what the operator likes\", and the check reads no setting for it"],
            Misstated(page.Replace("Stronger than half of the index", "Buys what the operator likes", StringComparison.Ordinal), held));
        Assert.Equal(
            ["it says Bounce in an uptrend on the S&P 500 checks nothing where its test asks \"Room to rise at least 1.5 times the risk\", and the settings it runs with ask it"],
            Misstated(page.Replace("Stronger than half of the index", "Doesn't check this", StringComparison.Ordinal).Replace("Stronger than three quarters of it over the past year", "Room to rise at least 1.5 times the risk", StringComparison.Ordinal), held));
    }

    // What a test made against its rule: over the days both ran, each from what it was worth as the later of the two began.
    [Fact]
    public void ATestIsMeasuredAgainstItsRuleOverTheDaysBothRan()
    {
        static PaperWalk Worth(params (int Day, decimal Value)[] values) => new([.. values.Select(one => (new DateOnly(2026, 12, one.Day), one.Value))], [], 0, 0, 0, null, null, null, null, null, []);

        var rule = Worth((1, 100_100m), (2, 100_400m), (3, 100_700m));

        // Both from the 1st: 900 made against 700.
        Assert.Equal(200m, EverythingRunning.Against(Worth((1, 100_000m), (2, 100_500m), (3, 100_900m)), rule, 100_000m));

        // The test from the 3rd: it made 50, and the rule 300 since the close of the 2nd.
        Assert.Equal(-250m, EverythingRunning.Against(Worth((3, 100_050m)), rule, 100_000m));

        // The rule began again on the 3rd: it made 700 since, and the test 400 since the close of the 2nd.
        Assert.Equal(-300m, EverythingRunning.Against(Worth((1, 100_000m), (2, 100_500m), (3, 100_900m)), Worth((3, 100_700m)), 100_000m));
        Assert.Null(EverythingRunning.Against(null, rule, 100_000m));
        Assert.Null(EverythingRunning.Against(rule, Worth(), 100_000m));

        // The rule bought on the 2nd: a test from the 3rd began with it already holding, one from the 2nd or the 1st did not, and none
        // did beside a rule that only passed the stock over.
        PaperWalk Bought(string? passedOver) => rule with { Trades = [new PaperTaken(new PaperTrade("AAA", new DateOnly(2026, 12, 2), 10m, 9m, null, null, null, 1), passedOver is null ? 10 : 0, passedOver)] };

        Assert.True(EverythingRunning.BeganAfter(Worth((3, 100_050m)), Bought(null)));
        Assert.False(EverythingRunning.BeganAfter(Worth((2, 100_050m), (3, 100_060m)), Bought(null)));
        Assert.False(EverythingRunning.BeganAfter(Worth((1, 100_000m), (3, 100_060m)), Bought(null)));
        Assert.False(EverythingRunning.BeganAfter(Worth((3, 100_050m)), Bought("no cash")));
        Assert.False(EverythingRunning.BeganAfter(Worth((3, 100_050m)), null));
    }

    // A test's day is its account's, whatever day it was entered, and the day it was entered only until an account is read for it.
    [Fact]
    public void ATestTakesItsDayFromItsAccount()
    {
        static PaperWalk Worth(IReadOnlyList<PaperTaken> trades, params int[] days) => new([.. days.Select(day => (new DateOnly(2026, 12, day), 100_000m))], trades, trades.Count, 0, 0, null, null, null, null, null, []);

        PaperAccountView View(string key, string standing, int since, PaperWalk? walk) => new(key, SetupFamilies.Pullback, standing, key, key, Core.Loop.RuleVerdict.NotTested, null, "risks", [], walk, 0, 0, null, new DateOnly(2026, 12, since));

        var bought = new PaperTaken(new PaperTrade("AAA", new DateOnly(2026, 12, 2), 10m, 9m, null, null, null, 1), 10, null);
        var worked = new PaperWorked(
            null!,
            [],
            [View("live", PaperAccountView.Live, 1, Worth([bought], 1, 2, 3)), View("later", PaperAccountView.Variant, 3, Worth([], 3)), View("unwalked", PaperAccountView.Variant, 4, null)],
            new Dictionary<(string, DateOnly), decimal> { [("AAA", new DateOnly(2026, 12, 3))] = 10m },
            new Dictionary<DateOnly, decimal>(),
            [new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3)],
            new Dictionary<string, PaperStockRow>());
        var entered = new DateOnly(2026, 11, 2);
        var rule = new RuleWithTests("GSPC", "Version 3", new DateOnly(2026, 12, 1), [new("later", PickerTests.SkipsHeld, entered), new("unwalked", PickerTests.SkipsHeld, entered), new("no account", PickerTests.SkipsHeld, entered)])
            .WithAccounts(SetupFamilies.Pullback, worked, AccountSettings.Example);

        Assert.Equal(
            [(new DateOnly(2026, 12, 3), true, true), (new DateOnly(2026, 12, 4), false, false), (entered, false, false)],
            rule.Tests.Select(test => (test.Since!.Value, test.AfterItsRule, test.Account is not null)));
    }

    // The sweep holds a test's day to its own page once both are drawn, whichever it drew first: a test of Breakout said to have begun
    // on the day it was entered is found, and one said as its own page says it is not.
    [Fact]
    public async Task TheSweepHoldsATestsDayToItsOwnPageOnceEveryPageIsDrawn()
    {
        static string Row(string key, string since) => $"<tr data-running-test=\"{key}\" data-changes=\"1\"><td class=\"nm\"><a href=\"#/home\">Test {key}</a></td><td class=\"nw\" data-l=\"Since\">{since}</td></tr>";
        static string Own(string key) => $"<tr class=\"vrow\" data-account=\"{key}\"><td><a class=\"vbtn\" href=\"#/home\"><b>Test {key}</b></a><span class=\"row-note\">since 28 Dec 2026</span></td></tr>";

        const string OwnMade = "<div class=\"yours-money\"></div><section class=\"rule-list\" data-list=\"open\"><table><tr data-ticker=\"MINE\" data-own-shares=\"10\"><td data-l=\"You bought\">$5.00</td><td data-l=\"Cost\">$60.00</td></tr></table></section>";

        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            SinglePageApp.RunningScreen + "?universe=400" => $"<section class=\"everything-running\" data-index=\"MID\" data-running-of=\"{BreakoutRule.Name}\" data-running-paper=\"0\" data-running-accounts=\"0\" data-running-shared=\"0\" data-running-tests=\"0\" data-running-waiting=\"0\"><table>{Row("one", "2 Nov")}{Row("two", "28 Dec")}</table></section>",
            "/screens/paper/rule/breakout?universe=400" => body + "<table>" + Own("one") + Own("two") + "</table>",
            _ when route.StartsWith("/screens/paper/mine", StringComparison.Ordinal) && route.EndsWith("universe=400", StringComparison.Ordinal) => body + OwnMade,
            _ => body,
        })));

        // And the operator's own trades are added up on their page as it is drawn, here one of 10 shares at $5 said to have cost $60.
        Assert.Equal(
            ["Your trades draws MINE's cost as $60.00, where 10 shares at $5.00 cost $50.00"],
            sweep.Findings.Where(finding => finding.Words.Contains("MINE's cost", StringComparison.Ordinal)).Select(finding => finding.Words).Distinct());

        Assert.Equal(
            ["it says Breakout's test \"Test one\" began on 2 Nov, and that test's own page says 28 Dec 2026"],
            sweep.Findings.Where(finding => finding.Words.Contains(" began on ", StringComparison.Ordinal)).Select(finding => finding.Words));
    }

    // Beneath a strategy's tests, why a gap may not be the change's own doing: said of most where more than half began after their rule
    // had bought, by their number where fewer did, and not at all where every one began with it.
    [Theory]
    [InlineData(0, "")]
    [InlineData(1, " One of these tests began after its rule, which already held trades, so part of its gap can come from the start date and not from the change.")]
    [InlineData(2, " 2 of these 4 tests began after their rule, which already held trades, so part of their gap can come from the start date and not from the change.")]
    [InlineData(3, " Most tests began after their rule, which already held trades, so part of the gap can come from the start date and not from the change.")]
    [InlineData(4, " Most tests began after their rule, which already held trades, so part of the gap can come from the start date and not from the change.")]
    public void TheTableSaysWhereAGapCanComeFromTheStartDate(int after, string said)
    {
        var began = new DateOnly(2026, 12, 1);
        var rule = new RuleWithTests("GSPC", "Version 1", began, [.. Enumerable.Range(1, 4).Select(at => new RunningTest("test-" + at, PickerTests.SkipsHeld, began) { AfterItsRule = at <= after })]);
        var page = SinglePageApp.RunningRegion(new EverythingRunningView(began, SetupFamilies.Pullback, [new RunningStrategy(SetupFamilies.Pullback, [rule])], [], []), Universes.Large, 100_000m);

        Assert.Equal("Against the rule counts only the days both have run." + said, WebUtility.HtmlDecode(Regex.Match(page, "<p class=\"er-note\">(?<said>[^<]*)</p>").Groups["said"].Value));
    }

    // The AI stock picker's Statistics only, as its own trades page and the page of everything running date it, over the picker's store;
    // and the sweep finds a day said otherwise.
    [Fact]
    public async Task APickersTestIsDatedAlikeOnItsOwnTradesPage()
    {
        using var store = PickerTabsStore();

        foreach (var (night, at) in TabNights.Select((night, at) => (night, at)).Skip(3))
        {
            var on = night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

            store.Execute($"INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES ('{on}', 'GSPC', 1, '{TabTicker(at, 1)}', 2.0, '100', 2.0, 'fit', 'partner-account', '{on}T23:20:00Z');");
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var running = await client.GetStringAsync("/screens/paper/running?universe=500&of=picker");
        var own = await client.GetStringAsync("/screens/judge-trades?universe=500&account=partner");
        var started = Regex.Match(own, "<dt>Started with<small>on (?<on>[^<]*)</small>").Groups["on"].Value;
        var cell = $"data-l=\"Since\">{started}</td>";
        var drawn = new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal) { ["its own"] = new("its own", "S&P 500", string.Empty, 200, own, TimeSpan.Zero, true) };

        Assert.Equal(TabNights[3].ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture), started);
        Assert.Contains($"data-running-test=\"{SinglePageApp.PartnerKey}\"", running, StringComparison.Ordinal);
        Assert.Contains(cell, running, StringComparison.Ordinal);
        Assert.Contains("This test began after its rule, which already held trades", running, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.RunningDates(running, drawn));
        Assert.Empty(SiteSweep.RunningDates(running.Replace(cell, "data-l=\"Since\">1 Jan</td>", StringComparison.Ordinal), new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal)
        {
            ["another index's"] = drawn["its own"] with { Index = "S&P 400" },
            ["one that failed"] = drawn["its own"] with { Status = 500 },
            ["another page"] = drawn["its own"] with { Html = own.Replace("<section class=\"judge-trades\"", "<section class=\"other\"", StringComparison.Ordinal) },
        }));
        Assert.Equal(
            $"it says the AI stock picker's test \"{PickerTests.Statistics.Name}\" began on 1 Jan, and that test's own page says {started}",
            Assert.Single(SiteSweep.RunningDates(running.Replace(cell, "data-l=\"Since\">1 Jan</td>", StringComparison.Ordinal), drawn)));
    }

    // The AI stock picker's tests are told beside the version it runs: beside the first as each was made, and once one of them runs in its
    // place, what the picker does is what that one does. The sweep holds each to what the running version was made from.
    [Fact]
    public void ThePickersTestsAreToldBesideTheVersionItRuns()
    {
        Assert.Equal("Can pick a stock it already holds", PickerTests.SkipsHeld.Beside(null).Rule);
        Assert.Equal("Can pick a stock it already holds", PickerTests.SkipsHeld.Beside(PickerTests.PastCases).Rule);
        Assert.Equal("Leaves out the stocks it holds", PickerTests.SkipsHeld.Beside(PickerTests.SkipsHeld).Rule);
        Assert.Equal("Reads the facts about each stock and how similar past cases ended", PickerTests.Lessons.Beside(PickerTests.PastCases).Rule);
        Assert.Equal("Reads the facts about each stock, how similar past cases ended and its own lessons", PickerTests.PastCases.Beside(PickerTests.Lessons).Rule);
        Assert.Equal("A rule it wrote marks the stocks worth buying", PickerTests.OwnRule.Beside(PickerTests.OwnRule).Rule);
        Assert.Equal(PickerTests.Statistics, PickerTests.Statistics.Beside(PickerTests.PastCases));

        // Each version is told by what it was made from, and one that trades a rule of its own by that whatever it was made from.
        Assert.Equal(
            [PickerTests.PastCases, PickerTests.SkipsHeld, PickerTests.Lessons, PickerTests.OwnRule, PickerTests.OwnRule],
            new[] { (PickerVersions.FromPastCases, false), (PickerVersions.FromHeldDropped, false), (PickerVersions.FromLessons, false), (PickerVersions.FromRule, true), (PickerVersions.FromLessons, true) }
                .Select(one => PickerTests.Of(one.Item1, one.Item2)));

        PickerVersionStored Made(int number, string from) => new("GSPC", number, null, null, new DateOnly(2026, 12, 1), []) { MadeFrom = from };

        PickerVersionsRead Read(params PickerVersionStanding[] events) => new(
            [Made(1, PickerVersions.FromPastCases), Made(2, PickerVersions.FromHeldDropped), Made(3, PickerVersions.FromPastCases)],
            [new("GSPC", 1, "paper", new DateOnly(2026, 12, 1), 1), new("GSPC", 2, "paper", new DateOnly(2026, 12, 1), 2), new("GSPC", 3, "paper", new DateOnly(2026, 12, 1), 3), .. events],
            new Dictionary<string, int>(StringComparer.Ordinal),
            new DateOnly(2026, 12, 30));

        string PageOf(TestLine? running, params (string Key, TestLine Line)[] tests)
        {
            var rule = new RuleWithTests("GSPC", "Version 1", new DateOnly(2026, 11, 20), [.. tests.Select(test => new RunningTest(test.Key, test.Line.Beside(running), new DateOnly(2026, 12, 1)))]);

            return SinglePageApp.RunningRegion(new EverythingRunningView(new DateOnly(2026, 12, 30), EverythingRunning.Picker, [new RunningStrategy(EverythingRunning.Picker, [rule])], [], []), Universes.Large, 100_000m);
        }

        var first = RunningHeld.Of([], RunsAt, Read(new PickerVersionStanding("GSPC", 3, "stopped", new DateOnly(2026, 12, 10), 4)), ["GSPC"], ["GSPC"], []);
        var page = PageOf(null, (SinglePageApp.PartnerKey, PickerTests.Statistics), (SinglePageApp.PaperKey(2), PickerTests.SkipsHeld), (SinglePageApp.PaperKey(1), PickerTests.PastCases));

        // The stopped version is none of its tests.
        Assert.Equal([SinglePageApp.PartnerKey, SinglePageApp.PaperKey(1), SinglePageApp.PaperKey(2)], Assert.Single(first.Pickers).Tests);
        Assert.Empty(Misstated(page, first));
        Assert.DoesNotContain(Miscounted(page, first), words => words.Contains("it draws the AI stock picker's", StringComparison.Ordinal));

        // The version skipping what it holds runs in its place: the page drawn before says what the picker no longer does.
        var second = RunningHeld.Of([], RunsAt, Read(new PickerVersionStanding("GSPC", 2, "running", new DateOnly(2026, 12, 20), 4)), ["GSPC"], [], []);

        Assert.Equal((PickerVersions.FromHeldDropped, 2), (Assert.Single(second.Pickers).RunsFrom, Assert.Single(second.Pickers).Tests.Count));
        Assert.Equal(["it says the AI stock picker on the S&P 500 does this: \"Can pick a stock it already holds\", and the version running is the one made from: held dropped"], Misstated(page, second));
        Assert.Empty(Misstated(PageOf(PickerTests.SkipsHeld, (SinglePageApp.PaperKey(1), PickerTests.PastCases), (SinglePageApp.PaperKey(3), PickerTests.SkipsHeld)), second));
    }

    // A test's own words are left as they are by the site's table of strategy names, which turns a stored word into the name a page draws.
    [Theory]
    [InlineData("Waits for a dip")]
    [InlineData("Waits up to 20 days for a further dip of 1.1 normal days' moves")]
    [InlineData("Smaller dips only")]
    public void ATestNamedForADipIsNotReadAsTheStrategyOfThatName(string words) => Assert.Equal(words, StrategyNames.Read(words));

    // A phone draws each cell of the page's tables beneath its own label, so each cell but a row's name carries one.
    [Fact]
    public void EachCellOfARowCarriesTheLabelAPhoneDrawsItUnder()
    {
        foreach (var (picked, labels) in new[]
        {
            (SetupFamilies.Pullback, new[] { "The rule", "This test", "Effect", "Since", "Made", "Against the rule" }),
            (EverythingRunningView.TheWaiting, ["The rule", "This test", "Followed since"]),
            (EverythingRunningView.TheShared, ["Opens", "Made", "Its fund", "Trades"]),
        })
        {
            var page = RunningPageOf(RunningRegister(), picked, Universes.Large, OneWaits);
            var rows = Regex.Matches(page, "<tr data-running-.*?</tr>", RegexOptions.Singleline);

            Assert.NotEmpty(rows);
            Assert.All(rows, row => Assert.Equal(labels, Regex.Matches(row.Value, "<td[^>]*\\bdata-l=\"(?<label>[^\"]*)\"").Select(cell => cell.Groups["label"].Value)));
        }
    }
}
