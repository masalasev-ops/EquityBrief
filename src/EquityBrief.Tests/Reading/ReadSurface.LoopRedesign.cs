using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Worker.Indices;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: the Improvement loop for a researcher, over one constructed store holding the same month, week, notebook, long
// history, case, reviews and ideas on each of the three indices. Every page under one row of tabs, the month in one line,
// every change placed, one strategy at a time, every item the pages drew before still drawn, and every stored figure found by
// the sweep where a planted one differs.
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
// see: No page of the Improvement loop works out a figure beyond counting stored rows
public partial class ReadSurface
{
    internal static string[] LoopRedesignRows =>
    [
        CheckReach.Key(Scope.LoopPage, "The tabs and the strip"),
        CheckReach.Key(Scope.LoopPage, "The month in one line"),
        CheckReach.Key(Scope.LoopPage, "Every change placed"),
        CheckReach.Key(Scope.LoopPage, "One strategy at a time"),
    ];

    static readonly (string Code, string Word)[] ThreeIndices = [("GSPC", "500"), ("MID", "400"), ("SML", "600")];

    static string RedesignRun(string index, string month) => $"loop-test-{index}-{month.Replace("-", string.Empty, StringComparison.Ordinal)}01T120000Z";

    // One month of every strategy on every index: four real changes, one passing, one a single check short and two further, and
    // three searches that found nothing; the two holding strategies in points and the swing ones per $1 risked.
    internal static async Task<TemporaryStore> LoopRedesignStore()
    {
        var store = await FamilyPagesStore();

        void Change(string run, string index, string family, string proposal, string? words, string? adjusted, int gate, int stable, string? trimmed, int counts, int passed, string unit = "risks", string? change = null) =>
            store.Execute(
                "INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change, rule_left_out, change_left_out) "
                + $"VALUES ('{run}', '{index}', '{family}', '{Literal(proposal)}', {(words is null ? "NULL" : $"'{Literal(words)}'")}, 'the {family} rule today', '{unit}', 400, 19, {adjusted ?? "NULL"}, {gate}, {stable}, 5, 3, {trimmed ?? "NULL"}, {counts}, 0.1, 3, {passed}, NULL, {(change is null ? "NULL" : $"'{change}'")}, 14, 9);");

        foreach (var (index, _) in ThreeIndices)
        {
            foreach (var month in new[] { "2026-09", "2026-10" })
            {
                store.Execute($"INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds) VALUES ('{RedesignRun(index, month)}', '{month}', '{index}', '{month}-01', '{month}-01T12:00:00Z', '{month}-01T12:01:00Z', 5);");
            }

            var run = RedesignRun(index, "2026-10");

            Change(RedesignRun(index, "2026-09"), index, "breakout", "the grid", "another breakout", "0.2", 0, 1, "1.5", 1, 0);
            Change(run, index, "pullback", "the autopsy's exit, ranked 1", "exit: the seventh", "0.0002", 1, 1, "2.5", 1, 1, change: Exit(7));
            Change(run, index, "breakout", "the grid", "the breakout within 3 sessions", "0.01", 0, 1, "1.25", 1, 0);
            Change(run, index, "breakout", "winners against losers, ranked 1", null, "1", 0, 0, "0", 0, 0);
            Change(run, index, "drift", "the grid", null, "1", 0, 0, "0", 0, 0);
            Change(run, index, "dip", "the grid", null, "1", 0, 0, "0", 0, 0);
            Change(run, index, "quality", "the six settings, design (a)", "design (a)", "0.4", 0, 0, "-0.0125", 1, 0, "points");
            Change(run, index, "heavyweight", "the six settings, design (a)", "design (a), the profit gate", "0.1", 0, 1, "0.02", 0, 0, "points");
            store.Execute(
                "INSERT INTO loop_test (run_id, index_code, family, proposal, year, complete, chosen, current_units, proposed_units, current_total, proposed_total) VALUES "
                + $"('{run}', '{index}', 'pullback', 'the autopsy''s exit, ranked 1', 2025, 1, 'a', 60, 55, 2.5, 4.0), ('{run}', '{index}', 'breakout', 'the grid', 2025, 1, 'a', 60, 55, 2.5, 4.0), ('{run}', '{index}', 'breakout', 'the grid', 2026, 0, 'a', 20, 20, -1.0, 1.0);");
            store.Execute($"INSERT INTO loop_reading (run_id, index_code, family, reading, units, winners, losers, winners_median, losers_median, deciles) VALUES ('{run}', '{index}', 'breakout', 'rsi', 1200, 560, 640, 63.1, 58.4, '[-0.2,-0.1,0,0.05,0.1,0.1,0.15,0.2,0.25,0.3]');");
            store.Execute($"INSERT INTO loop_finding (run_id, index_code, family, figure, value, trades, words) VALUES ('{run}', '{index}', 'breakout', 'best', 1.04, 1372, 'the median trade''s best close was 1.04 risks above its buy before it ended');");
            store.Execute($"INSERT INTO loop_rule (run_id, month, index_code, family, rule, standing, words, against, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, passed, why) VALUES ('loop-rules-{index}-20261001T120000Z', '2026-10', '{index}', 'breakout', '{VersionChoices.NameOf(250)}', 'variant', 'the rule', 'its benchmark', 'risks', 400, 9, 0.3, 0, 1, 3, 3, 1.0, 1, 0, 'Reached 1 in 3.');");

            store.Execute(
                "INSERT INTO notebook (entered_at, source, index_code, family, words, line, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id) VALUES "
                + $"('2026-10-18T10:00:00Z', 'the researcher', '{index}', 'pullback', 'Pullbacks only where rsi in its highest 5 tenths.', 'event pullback({Word(index)}) · if rsi above tenth 5 · buy next open · stop 1.5 typical days · take profit none · sell after 63 sessions · cap 5 a night by rsi highest', 400, 0.11, 300, 0.05, 30, 0.0016, 0.000962, 'near miss', 'Reached 1 in 610, the bar 1 in 1040.', '2026-10-16', 'idea'), "
                + $"('2026-10-11T10:00:00Z', 'the monthly run', '{index}', 'dip', 'the exits menu, against the rule today.', NULL, NULL, NULL, NULL, NULL, 12, 0.2, 0.004167, 'failed', 'Fell short on its gate.', '2026-10-07', 'fill'), "
                + $"('2026-10-12T10:00:00Z', 'a search over the long history', '{index}', 'breakout', 'A search that met every check.', NULL, 900, 0.2, 700, 0.1, 20, 0.001, 0.004167, 'passed', 'Passed all four parts of its test.', '2026-10-06', 'fill'), "
                + $"('2026-10-05T10:00:00Z', 'a search over the long history', '{index}', 'pullback', 'best', 'event pullback({Word(index)}) loose · filter strength 0.5, breadth 0.45, depth 1 to 5, dry-up 1.5, arrival 3, reward 2, stop 0.5 to 4, band 0 · buy next open · stop 4 typical days · take profit none · sell after 63 sessions', 900, 0.07, 700, -0.01, 12, 0.01, 0.0000480769, 'failed', 'why best', '2026-10-04', 'search');");
            store.Execute(
                "INSERT INTO research_idea (run_id, index_code, family, rank, line, reason, outcome, notebook_id, written_at) VALUES "
                + $"('week', '{index}', 'pullback', 1, 'event pullback({Word(index)}) · if rsi above tenth 6 · buy next open · stop 1.5 typical days · take profit none · sell after 63 sessions · cap 5 a night by rsi highest', 'Narrow the band where momentum holds.', 'waiting', NULL, '2026-10-18T15:00:00Z');");
            store.Execute($"INSERT INTO research_failure (run_id, index_code, family, population, reading, highest, picks, losers, in_band, losers_in_band) VALUES ('week', '{index}', 'pullback', 'early', 'rsi', 0, 1000, 500, 300, 210), ('week', '{index}', 'pullback', 'live', 'rsi', 1, 100, 50, 30, 21);");
            store.Execute(
                "INSERT INTO long_search (run_id, index_code, family, through, first_test_year, words, current_words, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, stable_folds, searches, passed, years, fund_units, fund_edge, current_fund_edge, rule_left_out, change_left_out) VALUES "
                + $"('loop-search-{index}-20261001T120000Z', '{index}', 'breakout', '2026-10-02', 2008, 'a wider stop', 'rule today', 1619, 60, 0.0123, 1, 1, 14, 9, 2.5, 1, 12, 7, 1, '[]', 1600, 0.4, 0.1, 31, 6);");
            store.Execute(
                "INSERT INTO plan_point (run_id, index_code, family, through, setups, combination, picks, fills, fill_rate, hit_rate, break_even, result_per_pick, edge_per_pick, edge_per_fill, days_held, worst_drawdown, traded_fills, traded_edge_per_pick, later_fills, later_edge_per_pick, traded_later_edge_per_pick, fund_edge_per_pick, traded_fund_edge_per_pick, later_fund_edge_per_pick, traded_later_fund_edge_per_pick) VALUES "
                + $"('plan', '{index}', 'breakout', '2026-10-02', 3202, 'the second zone within 20 sessions', 3185, 2048, 0.643, 0.5, 0.4, 0.3, 0.292, 0.45, 30.5, 12.0, 3162, -0.135, 900, 0.05, -0.02, 0.15, -0.1, -0.03, -0.2);");
            store.Execute(
                "INSERT INTO buy_range_width (run_id, index_code, family, width, ceiling, floor, years, offered, bought, above, below, edge, missed, saved, chosen, written_at) VALUES "
                + string.Join(", ",
                    RangeRow("ranges", index, "all", "the open", "NULL", "NULL", "early", 1200, 1200, 0, 0, "0.05", "0", "0", 0),
                    RangeRow("ranges", index, "all", "the open", "NULL", "NULL", "late", 800, 800, 0, 0, "0.04", "0", "0", 0),
                    RangeRow("ranges", index, "all", "1 / 2", "1", "2", "early", 1200, 1000, 150, 50, "0.07", "0.01", "0.03", 1),
                    RangeRow("ranges", index, "all", "1 / 2", "1", "2", "late", 800, 690, 80, 30, "0.06", "0.012", "0.025", 1),
                    RangeRow("ranges", index, "pullback", "1 / 2", "1", "2", "early", 700, 600, 70, 30, "0.08", "0.01", "0.03", 0)) + ";");

            var field = JudgeFacts.Placed[0];
            var lean = new ReviewLean(field, JudgeReview.LabelOf(field), 9, 2, 36);
            var figures = new ReviewFigures(36, 14, -0.04, [lean], [new ReviewReason(field, lean.Label, 20, 18, 0.12)], [new ReviewRule(1, "a rule of its own", 0.21, 300, 0.1, 6)], null, null);

            foreach (var week in new[] { "2026-10-11", "2026-10-18" })
            {
                store.Execute(
                    "INSERT INTO judge_review (run_id, index_code, week, closed, figures, leanings, counted, failing, outcome, sentence, written_at) VALUES "
                    + $"('review', '{index}', '{week}', 36, '{Literal(JsonSerializer.Serialize(figures))}', '[]', '{JsonSerializer.Serialize(new[] { new ReviewCounted(field, 4, true) })}', NULL, '{JudgeReview.Written}', 'It loses where this reading stands high.', '{week}T13:00:00Z');");
            }

            store.Execute(
                "INSERT INTO judge_review_ask (review_id, index_code, place, kind, made, reading, words, reason, written_at) "
                + $"SELECT id, index_code, 1, 'a new rule', NULL, '{field}', 'A new rule that would leave out the stocks highest in it.', 'The AI judge''s review', '2026-10-18T13:00:00Z' FROM judge_review WHERE index_code = '{index}' AND week = '2026-10-18';");
        }

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
            + "('loop-month-2026-09', 'loop-month-tester', '2026-09-01T12:00:00Z', '2026-09-01T13:00:00Z', 'ok', 1, 0, 0, '0', 'a'), "
            + "('loop-month-2026-10', 'loop-month-tester', '2026-10-01T12:00:00Z', '2026-10-01T13:00:00Z', 'ok', 1, 0, 0, '0', 'a'), "
            + "('loop-search-GSPC-20261001T120000Z', 'loop-search', '2026-10-01T12:00:00Z', '2026-10-01T13:00:00Z', 'ok', 1, 0, 0, '0', 'a'), "
            + "('ranges', 'buy-range-widths', '2026-10-06T09:00:00Z', '2026-10-06T10:00:00Z', 'ok', 8, 0, 0, '0', 'a'), "
            + "('week', 'research', '2026-10-18T13:00:00Z', '2026-10-18T15:00:00Z', 'ok', 5, 34, 0, '0', 'a');");
        store.Execute("INSERT INTO recipe (id, line, words, source, entered_at, run_id) VALUES (1, 'change(rsi,5)', 'rsi''s change over a week', 'the operator', '2026-10-17T15:00:00Z', 'r');");
        store.Execute("INSERT INTO data_request (id, need, line, words, source, entered_at, run_id) VALUES (1, 'the field days_to_cover', 'change(days_to_cover, 21)', 'short interest', 'the researcher', '2026-10-17T09:00:00Z', 'r');");
        store.Execute("INSERT INTO idea_box (id, words, pressed_at) VALUES (1, 'buy what rose on heavy volume', '2026-10-17T10:00:00Z');");

        const string LiveBreakout = "the live breakout rule";
        const string EarlierWords = "the live breakout rule as it first stood";

        // The S&P 500's breakout registered, then registered again wider under other words after the October run started, so that
        // run measured the first revision and the second is the one trading, its name having changed with it.
        var breakout = BreakoutCandidate.ParametersOf(BreakoutRule.Live);
        var wider = BreakoutCandidate.ParametersOf(BreakoutRule.Live with { VolumeMultiple = 2 });

        foreach (var (id, named, parameters, at, retires) in new (long, string, IReadOnlyDictionary<string, double>, string, string?)[]
        {
            (9001, EarlierWords, breakout, "2026-09-01T11:00:00Z", null),
            (9002, EarlierWords, breakout, "2026-10-02T10:00:00Z", EarlierWords),
            (9003, LiveBreakout, wider, "2026-10-02T11:00:00Z", null),
        })
        {
            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
                + $"({id}, '{Doubled(named)}', 'rule', 'test', '{BreakoutCandidate.EvaluatorName}', '{CandidateEvaluator.Write(parameters)}', 'v', "
                + $"'{(retires is null ? CandidateFamily.Registered : CandidateFamily.Retired)}', {(retires is null ? "NULL" : $"'{Doubled(retires)}'")}, '{at}', {(retires is null ? "NULL" : "'constructed'")});");
        }

        // The S&P 400's and the 600's each registered once at the setting its index runs on provisionally.
        foreach (var (id, index, evaluator) in new[] { (9004L, "MID", "breakout-400"), (9005L, "SML", "breakout-600") })
        {
            var (frozen, refusal) = IndexRules.Freeze("breakout", index, IndexRules.Provisional((IndexRuleCandidate)CandidateEvaluators.Find(evaluator)!), [], [], new DateTimeOffset(2026, 9, 1, 11, 0, 0, TimeSpan.Zero));

            Assert.Null(refusal);
            RegisteredRule(store, id, frozen![0], "2026-09-01T11:00:00Z");
        }

        return store;

        static string Word(string index) => index switch { "GSPC" => "500", "MID" => "400", _ => "600" };
    }

    // Every page of the loop on an index: the month, each strategy's page, the five pages of the loop's own and the two beside it.
    static IEnumerable<string> LoopPagesOn(string word) =>
    [
        $"/screens/loop?universe={word}",
        .. LoopDecisions.LoopFamilies.Select(family => $"/screens/loop?universe={word}&strategy={family}"),
        $"/screens/loop?universe={word}&part=research",
        $"/screens/loop?universe={word}&part=notebook",
        $"/screens/loop?universe={word}&part=long",
        $"/screens/loop/case?universe={word}",
        $"/screens/loop/review?universe={word}",
        $"/screens/loop?universe={word}&part=ideas",
    ];

    [Fact]
    public async Task TheSweepFindsAPlantedFigureDifferingFromItsStoredRowOnEveryPageOfTheLoop()
    {
        using var store = await LoopRedesignStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var read = Api(store);

        async Task<string[]> Swept(string html)
        {
            var (found, _) = await SiteSweep.CheckAsync(
                new SiteSweep.Drawn("/screens/loop", "S&P 500", string.Empty, 200, html, TimeSpan.Zero, false),
                new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal),
                _ => Task.FromResult<OrderStatusBook?>(null),
                figures: read.StoredFiguresAsync);

            return [.. found.Where(one => one.Kind == SiteSweepResult.Money).Select(one => one.Words)];
        }

        foreach (var (index, word) in ThreeIndices)
        {
            foreach (var route in LoopPagesOn(word))
            {
                var page = await client.GetStringAsync(route);
                var figures = StoredFigures.Read(page);

                Assert.True(figures.Count > 0, $"{route} names no stored row beside a figure it draws.");
                Assert.Empty(await Swept(page));

                var first = figures[0];
                var mark = $" data-figures=\"{first.Column}={first.Held}";
                var planted = new Regex(Regex.Escape(mark)).Replace(page, $" data-figures=\"{first.Column}=77.5", 1);

                Assert.NotEqual(page, planted);
                Assert.Contains(await Swept(planted), words => words.Contains($"draws {first.Column} as 77.5 where the stored row", StringComparison.Ordinal));
                Assert.Contains(await Swept(page.Replace(" data-stored=\"", " data-stored=\"gone.", StringComparison.Ordinal)), words => words.Contains("which the store does not hold", StringComparison.Ordinal));
            }
        }
    }

    // What the ten pages drew before they were laid out again, item by item, each by the mark it carries now.
    static readonly (string Page, string[] Marks)[] LoopItems =
    [
        ("", [
            "data-due=\"2027-02-06\"", "data-monthly=\"2026-10\"", "data-card=\"loop-headline\"", "data-card=\"loop-passed\"", "data-card=\"loop-still\"", "data-card=\"loop-summary\"", "data-families=\"7\"",
            "data-part=\"gate\"", "data-part=\"stable\"", "data-part=\"trimmed\"", "data-part=\"counts\"", "data-loop-sums", "data-paper-since=", "data-left-out=\"14 9\"", "data-decision=\"changes-refused\"",
            "data-card=\"loop-month\"", "data-row-of=\"loop-month loop-month-breakout\"", "data-month-pills", "data-month-group=\"breakout\"", "data-search=\"winners against losers, ranked 1\"", "data-untried", "data-month-counts", "data-card=\"loop-decisions\"", "data-card=\"loop-alarm\"", "data-card=\"loop-survivors\"", "data-guide", "data-words",
        ]),
        ("&strategy=breakout", [
            "data-tested=\"1\"", "data-passed=\"0\"", "data-card=\"loop-rule\"", "data-rule-results", "data-result=\"early\"", "data-result=\"late\"", "data-result=\"units\"", "class=\"rule-chips\"", "data-waiting=", "data-pooled-line",
            "data-group=\"Different settings or market checks\"", "class=\"month-quiet\" data-quiet=\"1\"", "class=\"month-search\"", "class=\"chance\"", "data-card=\"loop-years\"", "data-year=\"2025\"", "data-year=\"2026\"", "data-card=\"loop-runs\"",
            "data-card=\"loop-workings\"", "data-detectable=", "data-stable-folds=", "data-figure=\"best\"", "data-reading=\"rsi\"", "data-deciles=", "data-choice=", "data-card=\"loop-survivors\"",
        ]),
        ("&part=research", [
            "data-card=\"loop-stuck\"", "data-tile=\"misses\"", "data-tile=\"passed\"", "data-tile=\"bar\"", "data-tile=\"failed\"", "data-stuck=\"weeks\"", "data-card=\"loop-misses\"", "data-miss=", "data-next=\"tried\"", "data-why-tried", "data-as-tested",
            "data-card=\"loop-research\"", "data-research=\"week\"", "data-research=\"waiting\"", "data-card=\"loop-losers\"", "data-failures=\"early\"", "data-failures=\"live\"",
        ]),
        ("&part=notebook", [
            "data-card=\"loop-notebook\"", "data-notebook=\"count\"", "data-notebook=\"passes\"", "data-row-of=\"notebook\"", "data-count-of=\"notebook\"", "data-verdict=\"near miss\"", "data-verdict=\"failed\"", "data-verdict=\"passed\"", "data-as-tested", "data-columns",
        ]),
        ("&part=long", [
            "data-card=\"loop-long\"", "data-table=\"long-search\"", "data-left-out=\"31 6\"", "data-card=\"loop-plans\"", "data-table=\"plan-points\"", "data-long-note=\"chosen\"", "data-card=\"loop-recipes\"", "data-recipe=", "data-requests=",
            "data-card=\"loop-ranges\"", "data-ranges=\"setups\"", "data-ranges=\"plan\"", "data-chosen", "data-card=\"loop-pullbacks\"", "data-today-rule", "data-differs=",
        ]),
        ("/case", ["data-card=\"take-profit-due\"", "data-during=\"untested\"", "data-during=\"not-trading\"", "data-card=\"case-none\"", "data-nearest", "data-changes=\"refused\"", "data-card=\"case-table\"", "data-meets=\"no\"", "data-variant="]),
        ("/review", ["data-card=\"review\"", "data-sentence", "data-part=\"loses\"", "data-part=\"reasons\"", "data-part=\"rules\"", "data-reading=", "data-fact=", "data-made=", "data-kind=\"a new rule\"", "data-card=\"review-earlier\""]),
        ("&part=ideas", ["data-card=\"loop-idea-box\"", "data-idea-key=\"idea-box\"", "data-idea=\"waiting\""]),
    ];

    static IReadOnlyList<string> ItemsMissing(string page, IEnumerable<string> marks) => [.. marks.Where(mark => !page.Contains(mark, StringComparison.Ordinal))];

    static string LoopAddress(string page, string word) => page.StartsWith('/') ? $"/screens/loop{page}?universe={word}" : $"/screens/loop?universe={word}{page}";

    [Fact]
    public async Task EveryItemTheLoopsPagesDrewStandsOnThemStillOnEachIndexAndOneTakenAwayIsMissed()
    {
        using var store = await LoopRedesignStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var held = 0;

        foreach (var (_, word) in ThreeIndices)
        {
            foreach (var (address, marks) in LoopItems)
            {
                // The case page's variants run beside the S&P 500's registered revisions alone in this store.
                var expected = address == "/case" && word != "500" ? marks.Where(mark => mark is not ("data-variant=" or "data-meets=\"no\"" or "data-nearest" or "data-during=\"untested\"" or "data-during=\"not-trading\"")).ToArray() : marks;
                var page = await client.GetStringAsync(LoopAddress(address, word));

                Assert.Equal([], ItemsMissing(page, expected));

                // Each item taken off its page is the one missed.
                Assert.All(expected, mark => Assert.Contains(mark, ItemsMissing(page.Replace(mark, "data-gone", StringComparison.Ordinal), expected)));
                held += expected.Length;
            }
        }

        Assert.True(held > 300, $"{held} items are held over the three indices.");
    }

    [Fact]
    public async Task EveryPageOfTheLoopStandsUnderOneRowOfTabsAndOneStripKeepingItsIndexAndItsMonth()
    {
        using var store = await LoopRedesignStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        static (string Key, string Address, string Words)[] Tabs(string page) =>
        [
            .. Regex.Matches(Regex.Match(page, "<nav class=\"loop-tabs\".*?</nav>", RegexOptions.Singleline).Value, "<a href=\"(?<to>[^\"]+)\" data-tab=\"(?<key>[a-z]+)\"(?<here> aria-current=\"page\")?>(?<words>.*?)</a>")
                .Select(tab => (tab.Groups["key"].Value + (tab.Groups["here"].Success ? "*" : string.Empty), WebUtility.HtmlDecode(tab.Groups["to"].Value), Regex.Replace(WebUtility.HtmlDecode(tab.Groups["words"].Value), "<[^>]+>", string.Empty))),
        ];

        foreach (var (_, word) in ThreeIndices)
        {
            foreach (var (page, own) in new[]
            {
                ("", "month"), ("&strategy=drift", "strategy"), ("&part=research", "research"), ("&part=notebook", "notebook"), ("&part=long", "long"), ("/case", "case"), ("/review", "review"), ("&part=ideas", "ideas"),
            })
            {
                var drawn = await client.GetStringAsync(LoopAddress(page, word));
                var tabs = Tabs(drawn);

                Assert.Equal(["This month", "By strategy", "The researcher's week", "Every idea tested 4", "The long history", "The case for promotion", "The AI judge's review", "Your ideas"], tabs.Select(tab => tab.Words));
                Assert.Equal([own + "*"], tabs.Select(tab => tab.Key).Where(key => key.EndsWith('*')));
                Assert.All(tabs, tab => Assert.Contains("universe=" + word, tab.Address, StringComparison.Ordinal));
                Assert.Single(Regex.Matches(drawn, "data-loop-strip"));
                Assert.Contains($"<a href=\"#/loop/case?universe={word}&amp;at=take-profit-due\">See the case.</a>", drawn, StringComparison.Ordinal);
                Assert.Single(Regex.Matches(drawn, "data-status-line"));
                Assert.Equal(
                    own is "month" or "strategy" ? ["2026-10", "2026-09"] : [],
                    Regex.Matches(Regex.Match(drawn, "<select data-goto data-run-picker.*?</select>", RegexOptions.Singleline).Value, "data-month=\"([0-9-]+)\"").Select(month => month.Groups[1].Value));
            }

            // An earlier month chosen is kept by the tabs reading a month, its run the one shown in the strip.
            var earlier = await client.GetStringAsync($"/screens/loop?universe={word}&month=2026-09");

            Assert.Contains($"#/loop?universe={word}&month=2026-09&strategy=pullback", Tabs(earlier).Select(tab => tab.Address));
            Assert.Contains("data-month=\"2026-09\" selected>", earlier, StringComparison.Ordinal);
        }

        // The notebook's count is the ideas its own page pages over.
        Assert.Contains("data-count-of=\"notebook\" data-count=\"4\"", await client.GetStringAsync("/screens/loop?universe=400&part=notebook"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheMonthStandsInOneLineAndEveryRealChangeIsPlacedByItsOddsAndItsLead()
    {
        using var store = await LoopRedesignStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = await client.GetStringAsync("/screens/loop?universe=500");

        // Seven searches across the seven strategies, three of which found nothing; of the four changes, the breakout's failed on
        // its odds alone and the pullback's passed.
        Assert.Equal(["tried 7", "nothing 3", "real 4", "short 1", "passed 1"], Regex.Matches(page, "data-step=\"([a-z]+)\" data-count=\"([0-9]+)\"").Select(step => step.Groups[1].Value + " " + step.Groups[2].Value));

        var breakout = Regex.Match(page, "<tr data-family=\"breakout\" data-tested.*?</tr>", RegexOptions.Singleline).Value;

        // One in a hundred stands two of the four steps from a certainty to 1 in 10,000, and the bar of 1 in 240 at 2.3802 of
        // them, over the 88 the scale runs from 4.
        Assert.Contains("<line class=\"ch-needs\" x1=\"56.36\" y1=\"0\" x2=\"56.36\" y2=\"12\"></line><circle class=\"ch-dot unmet\" cx=\"48\" cy=\"6\" r=\"4\"></circle></svg><span class=\"chance-said\">about 1 in 100, needs about 1 in 240</span>", breakout, StringComparison.Ordinal);
        Assert.Equal(["L false", "Y true", "T true", "C true"], Regex.Matches(breakout, "data-check=\"([A-Z])\" data-met=\"([a-z]+)\"").Select(check => check.Groups[1].Value + " " + check.Groups[2].Value));
        Assert.Contains("<td class=\"r num\" data-h=\"Changes tested\">1</td><td class=\"r num\" data-h=\"Searches that found nothing\">1</td>", breakout, StringComparison.Ordinal);
        Assert.Contains("<span class=\"gain\">+$1.25</span>", breakout, StringComparison.Ordinal);
        Assert.Equal(["2026-09 0.2", "2026-10 0.01"], Regex.Matches(breakout, "data-month=\"([0-9-]+)\" data-adjusted=\"([0-9.]+)\"").Select(run => run.Groups[1].Value + " " + run.Groups[2].Value));

        // The breakout was registered again after the run started, so the run measured its first revision and the second trades.
        const string Differs = "<p class=\"lp-differs\" data-measured=\"1\" data-trading=\"2\">The test measured revision 1. Revision 2 is the one trading now.</p>";

        Assert.Contains("<b data-revision=\"2\">Revision 2</b>, since 2 Oct 2026", breakout, StringComparison.Ordinal);
        Assert.Contains(Differs, breakout, StringComparison.Ordinal);
        Assert.Contains(Differs, await client.GetStringAsync("/screens/loop?universe=500&strategy=breakout"), StringComparison.Ordinal);
        Assert.Contains(Differs, await client.GetStringAsync("/screens/loop?universe=500&part=long"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-measured=", await client.GetStringAsync("/screens/loop?universe=400"), StringComparison.Ordinal);

        // A dot a real change and none for a search that tested none, each kind on a plot of its own, each opening its change.
        static string[] Dots(string plot) => [.. Regex.Matches(plot, "<circle class=\"lp-mark\" data-family=\"([a-z]+)\"[^>]*data-adjusted=\"([0-9.]+)\" data-trimmed=\"([0-9.-]+)\"").Select(dot => $"{dot.Groups[1].Value} {dot.Groups[2].Value} {dot.Groups[3].Value}")];

        Assert.Equal(["breakout 0.01 1.25", "pullback 0.0002 2.5"], Dots(Regex.Match(page, "<svg class=\"lp-scatter\" data-kind=\"swing\".*?</svg>", RegexOptions.Singleline).Value).Order(StringComparer.Ordinal));
        Assert.Equal(["heavyweight 0.1 0.02", "quality 0.4 -0.0125"], Dots(Regex.Match(page, "<svg class=\"lp-scatter\" data-kind=\"holding\".*?</svg>", RegexOptions.Singleline).Value).Order(StringComparer.Ordinal));

        var opened = WebUtility.HtmlDecode(Regex.Match(page, "<a href=\"#([^\"]+)\"><circle class=\"lp-mark\" data-family=\"breakout\"").Groups[1].Value);

        Assert.Equal("/loop?universe=500&month=2026-10&strategy=breakout&change=the%20grid", opened);
        Assert.Contains("<details class=\"loop-row\" data-family=\"breakout\" data-proposal=\"the grid\"", await client.GetStringAsync("/screens" + opened), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachStrategyOnEachIndexIsDrawnUnderItsPillWithItsRuleItsChangesAndItsRuns()
    {
        using var store = await LoopRedesignStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var (_, word) in ThreeIndices)
        {
            foreach (var family in LoopDecisions.LoopFamilies)
            {
                var page = await client.GetStringAsync($"/screens/loop?universe={word}&strategy={family}");
                var pills = Regex.Matches(Regex.Match(page, "<nav class=\"strategy-pills\".*?</nav>", RegexOptions.Singleline).Value, "<a href=\"(?<to>[^\"]+)\" data-family=\"(?<family>[a-z]+)\"(?<here> aria-current=\"true\")?>");

                Assert.Equal(LoopDecisions.LoopFamilies, pills.Select(pill => pill.Groups["family"].Value));
                Assert.Equal([family], pills.Where(pill => pill.Groups["here"].Success).Select(pill => pill.Groups["family"].Value));
                Assert.All(pills, pill => Assert.Equal($"#/loop?universe={word}&month=2026-10&strategy={pill.Groups["family"].Value}", WebUtility.HtmlDecode(pill.Groups["to"].Value)));

                // The page holds its own strategy's cards and no other's.
                Assert.Contains($"data-card=\"loop-{family}\"", page, StringComparison.Ordinal);
                Assert.All(LoopDecisions.LoopFamilies.Where(other => other != family), other => Assert.DoesNotContain($"data-card=\"loop-{other}\"", page, StringComparison.Ordinal));
                Assert.All(new[] { "loop-rule", "loop-years", "loop-runs", "loop-workings" }, card => Assert.Contains($"data-card=\"{card}\"", page, StringComparison.Ordinal));
            }
        }
    }
}
