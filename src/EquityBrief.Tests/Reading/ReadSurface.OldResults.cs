using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: no page draws a result of past years worked before the tests traded as the live orders do, or under settings its strategy
// no longer runs. Each page is read over a store holding such results and over the same store as if none had ever been worked, word for
// word alike; what a page or a card is left without says when new ones come; what each strategy runs, the operator's decisions and the ideas
// on paper stay; and the new ones are drawn as they come. Beside them, every figure against a fund under the name of what it compares.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
// see: Each comparison with a fund is named for what it compares
public partial class ReadSurface
{
    static readonly Regex RunsNamed = new($" {PastResult.RanName}=\"(?<runs>[^\"]*)\"");

    // Noon in New York on the Monday after the tests were corrected, before the monthly run of 2 January.
    static IClock BeforeTheNewResults => FixedClock.At(new DateTimeOffset(2026, 12, 28, 17, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

    const string AfterTheMonthlyRun = "New results come after the monthly run of 2 January. The older ones were tested in a way that didn't match your real orders.";

    const string OnlyByHand = "New results come only from a run by hand. The older ones were tested in a way that didn't match your real orders.";

    static string AddressOf(string route) => "#/" + route["/screens/".Length..];

    // The site's own rule over a store, held as each request holds it.
    static IDisposable WithoutTheOld(TemporaryStore store, IClock clock) => new ReadApi(store.DatabaseFile, clock) { LeavesOldResultsOut = true }.LeavingOut();

    [Fact]
    public void APastResultIsOldWhereItsTestOrItsSettingsOrThePastSetupsItCountsAreOlder()
    {
        static bool Old(string ran, string index = "MID", string strategy = BreakoutRule.Name) => OldResults.Old(ran, index, strategy);

        // When a run started is read off its name wherever its stamp stands there, a run that names another's by the last; a day alone is
        // that day's midnight in New York.
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 1, 22, 26, TimeSpan.Zero), OldResults.RanAt("loop-rules-SML-20261207T012226Z"));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 13, 1, 17, TimeSpan.Zero), OldResults.RanAt("local-run-20261220T130117Z-research-1f4e8e"));
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 1, 0, 0, TimeSpan.Zero), OldResults.RanAt("change-loop-test-20261107T192031Z-20261219T010000Z"));
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 5, 0, 0, TimeSpan.Zero), OldResults.RanAt("2026-12-18"));
        Assert.Null(OldResults.RanAt(PastResult.Undated));

        // Read by whoever leaves nothing out, none is old.
        Assert.False(Old("loop-test-MID-20261101T120000Z"));
        Assert.True(OldResults.Counts("loop-test-MID-20261101T120000Z", "MID", BreakoutRule.Name, PastSetupsRead.Both));
        Assert.True(OldResults.Counts(null, "MID", BreakoutRule.Name));

        // A row of the notebook is dated by the run that worked it: its own, or the one its key names where it was filled in later. And an
        // idea tested over every stock of every past day counts no stored past setup, where one over a strategy's setups counts both parts.
        Assert.Equal("idea-test-20261227T133000Z", OldResults.RunOf("idea-test-20261227T133000Z", null));
        Assert.Equal("idea-test-20261227T133000Z", OldResults.RunOf("idea-test-20261227T133000Z", "operator|a word of theirs"));
        Assert.Equal("loop-test-MID-20261207T120000Z", OldResults.RunOf("notebook-fill-20270110T120000Z", "loop_proposal|loop-test-MID-20261207T120000Z|MID|breakout|a change"));
        Assert.All(new[] { "every member", "premium", "book" }, family => Assert.Equal(PastSetupsRead.None, OldResults.ReadByAnIdea(family)));
        Assert.All(LoopDecisions.LoopFamilies, family => Assert.Equal(PastSetupsRead.Both, OldResults.ReadByAnIdea(family)));

        var coming = new ComingResults(new(2027, 1, 2), null);
        PastSetupsBuilt[] never = [.. new[] { "GSPC", "MID", "SML" }.Select(index => new PastSetupsBuilt(index, [], []))];

        using var held = OldResults.Use(new PastResultsHeld(never, coming));

        // The last second of 26 December in New York, and the first of the 27th, from when the tests trade as the orders do.
        Assert.True(Old("loop-test-MID-20261227T045959Z"));
        Assert.False(Old("loop-test-MID-20261227T050000Z"));
        Assert.True(Old("2026-12-26"));
        Assert.False(Old("2026-12-27"));
        Assert.True(Old(PastResult.Undated));
        Assert.False(OldResults.Counts(null, "MID", BreakoutRule.Name));

        // Settings registered at 10:00 pm on 5 January: what ran a second before is of the ones they replaced, and no other strategy's
        // and no other index's result is touched.
        var registered = new DateTimeOffset(2027, 1, 6, 3, 0, 0, TimeSpan.Zero);

        using (RunningSettings.Use([new RunningSetting("MID", BreakoutRule.Name, new DateOnly(2027, 1, 6), registered), new RunningSetting("MID", DriftRule.Name, new DateOnly(2026, 11, 16))]))
        {
            Assert.True(Old("loop-test-MID-20270106T025959Z"));
            Assert.False(Old("loop-test-MID-20270106T030000Z"));
            Assert.False(Old("loop-test-GSPC-20270102T120000Z", "GSPC"));
            Assert.False(Old("loop-test-MID-20270102T120000Z", strategy: DriftRule.Name));

            // Settings that began before the tests were corrected make no earlier test right.
            Assert.True(Old("loop-test-MID-20261207T120000Z", strategy: DriftRule.Name));

            // Past setups worked whole between the two settings count for every strategy but the changed one, whose own wait for the next;
            // and once they have been worked again, and again after that, each result counts from the first of them its settings stood at.
            using (OldResults.Use(new PastResultsHeld([.. never.Select(one => one with { Since2019 = [registered.AddDays(-3), registered.AddDays(4), registered.AddDays(32)] })], coming)))
            {
                Assert.Equal(registered.AddDays(-3), OldResults.From("MID", DriftRule.Name, PastSetupsRead.Since2019));
                Assert.Equal(registered.AddDays(4), OldResults.From("MID", BreakoutRule.Name, PastSetupsRead.Since2019));
            }

            using (OldResults.Use(new PastResultsHeld([.. never.Select(one => one with { Since2019 = [registered.AddDays(-3)] })], coming)))
            {
                Assert.Equal(registered.AddDays(-3), OldResults.From("MID", DriftRule.Name, PastSetupsRead.Since2019));
                Assert.Null(OldResults.From("MID", BreakoutRule.Name, PastSetupsRead.Since2019));
                Assert.Null(OldResults.From("MID", DriftRule.Name, PastSetupsRead.Both));
                Assert.Equal(registered, OldResults.From("MID", BreakoutRule.Name));
                Assert.False(OldResults.Counts("loop-test-MID-20270103T025959Z", "MID", DriftRule.Name, PastSetupsRead.Since2019));
                Assert.True(OldResults.Counts("loop-test-MID-20270103T030000Z", "MID", DriftRule.Name, PastSetupsRead.Since2019));
            }
        }

        // Settings a change in the code began state no instant, so their first day in New York divides the results.
        using (RunningSettings.Use([new RunningSetting("MID", BreakoutRule.Name, new DateOnly(2027, 1, 6))]))
        {
            Assert.True(Old("loop-test-MID-20270106T045959Z"));
            Assert.False(Old("loop-test-MID-20270106T050000Z"));
        }

        // An element's two names read back as the result they were written from, old where any of its runs is.
        var both = PastResult.Of("GSPC", [BreakoutRule.Name, DriftRule.Name], "loop-test-GSPC-20270102T170000Z", "loop-test-GSPC-20261214T170000Z", null);
        var named = Regex.Match(both.Attributes, $"{PastResult.RanName}=\"(?<ran>[^\"]*)\" {PastResult.OfName}=\"(?<of>[^\"]*)\"");
        var read = PastResult.Read(named.Groups["ran"].Value, named.Groups["of"].Value)!;

        Assert.Equal((both.Index, both.Attributes), (read.Index, read.Attributes));
        Assert.Equal(["loop-test-GSPC-20270102T170000Z", "loop-test-GSPC-20261214T170000Z", PastResult.Undated], read.Runs);
        Assert.True(read.IsOld);
        Assert.False(PastResult.Of("GSPC", BreakoutRule.Name, "loop-test-GSPC-20270102T170000Z").IsOld);
    }

    // What an emptied page says, word for word: the operator's sentence with the monthly run still to come; the next one's day where that one
    // was skipped; the page's own words once a run has brought new results; and, of what no job on the schedule works again, a run by hand.
    [Fact]
    public void WhatAnEmptiedPageSaysNamesTheRunItsNewResultsComeAfter()
    {
        const string Own = "The page's own words.";
        const string Older = " The older ones were tested in a way that didn't match your real orders.";

        static PastResultsHeld Held(ComingResults coming, params PastSetupsBuilt[] built) => new(built, coming);

        Assert.Equal((Own, Own, Own, Own), (OldResults.Or(Own), OldResults.ByHandOr(Own), OldResults.OnSundayOr(Own), OldResults.NoneYetOr(Own)));
        Assert.False(OldResults.Waits() || OldResults.WaitsByHand());

        using (OldResults.Use(Held(new(new(2027, 1, 2), null))))
        {
            Assert.Equal(AfterTheMonthlyRun, OldResults.Or(Own));
            Assert.Equal(OnlyByHand, OldResults.ByHandOr(Own));
            Assert.Equal("New results come after the next Sunday run." + Older, OldResults.OnSundayOr(Own));
            Assert.Equal("No new results yet: new ones come only from a run by hand." + Older, OldResults.CardOr(Own));
            Assert.Equal(("no new results yet", "no new results yet"), (OldResults.NoneYetOr(Own), OldResults.NoneByHandOr(Own)));
            Assert.Equal(("No new results yet.", "No new results yet."), (OldResults.NoneYetSaid(Own), OldResults.NoneByHandSaid(Own)));
        }

        using (OldResults.Use(Held(new(new(2027, 2, 6), new DateOnly(2027, 1, 2)))))
        {
            Assert.Equal("The monthly run of 2 January was skipped, so new results come after the one of 6 February." + Older, OldResults.Or(Own));
            Assert.Equal("The monthly run of 2 January was skipped, so new results come after the one of 6 February. The older ones were worked under settings it no longer runs.", OldResults.OfNewSettings);
        }

        // January's run has come: a page says its own words but where it counts past setups that run did not work again, and what only a
        // run by hand works still waits for one, but on the index one has worked both parts of since.
        var worked = new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);

        using (OldResults.Use(Held(new(new(2027, 2, 6), null, Came: true), new PastSetupsBuilt("GSPC", [worked], []), new PastSetupsBuilt("MID", [], []), new PastSetupsBuilt("SML", [worked], [worked.AddDays(1)]))))
        {
            Assert.Equal((Own, Own, Own), (OldResults.Or(Own), OldResults.Or(Own, "GSPC"), OldResults.NoneYetOr(Own, "GSPC")));
            Assert.Equal("New results come after the monthly run of 6 February." + Older, OldResults.Or(Own, "MID"));
            Assert.Equal((OnlyByHand, OnlyByHand, Own), (OldResults.ByHandOr(Own), OldResults.ByHandOr(Own, "GSPC"), OldResults.ByHandOr(Own, "SML")));
        }

        // Every sentence of them may stand on each card it empties, and no other sentence is let through with them.
        Assert.All(new[] { OldResults.ByHandAlone, OldResults.OnSunday, OldResults.ByHandOfPastCases, AfterTheMonthlyRun, OldResults.OtherSettings }, words => Assert.All(Regex.Split(words, "(?<=\\.) "), sentence => Assert.True(OldResults.SaysWhenNewCome(sentence), sentence)));
        Assert.False(OldResults.SaysWhenNewCome("Its results over the past years came from the newest run."));
    }

    // The same store as if none of its past tests had ever been worked, or none of one strategy's on an index. What stays is told apart: a
    // change the monthly test passed, which runs on paper since, the change each of the operator's decisions was given on, and that an idea
    // they typed was tested, each with every figure of its test changed.
    static TemporaryStore NeverTested(TemporaryStore store, string? index = null, string? strategy = null)
    {
        const string Passed = "passed = 1 AND change IS NOT NULL";
        const string Decided = "EXISTS (SELECT 1 FROM loop_decision d WHERE d.run_id = loop_proposal.run_id AND d.index_code = loop_proposal.index_code AND d.family = loop_proposal.family AND d.proposal = loop_proposal.proposal)";

        var never = store.Copy();

        // A table that names no index holds results of all three together, and one that names no strategy none of its own.
        string Of(string table) => (index, Strings(never, $"SELECT name FROM pragma_table_info('{table}');")) switch
        {
            (null, _) => "1",
            (_, var columns) when !columns.Contains("family") => "0",
            (_, var columns) => $"family = '{strategy}'" + (columns.Contains("index_code") ? $" AND index_code = '{index}'" : string.Empty),
        };

        never.Execute(string.Join("\n",
        [
            "PRAGMA ignore_check_constraints = 1;",
            .. Strings(never, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name <> 'candidate_register';").Select(trigger => $"DROP TRIGGER \"{trigger}\";"),
            .. PaperReads.OfAPastTest.Where(rows => rows.Emptied.Count > 0).Select(rows => $"UPDATE {rows.Table} SET {string.Join(", ", rows.Emptied.Select(column => $"\"{column}\" = CASE typeof(\"{column}\") WHEN 'text' THEN 'another' WHEN 'integer' THEN 77 WHEN 'real' THEN 0.77 END"))} WHERE {Of(rows.Table)};"),
            .. PaperReads.OfAPastTest.Where(rows => rows.Emptied.Count == 0).Select(rows => $"DELETE FROM {rows.Table} WHERE {Of(rows.Table)} AND ({rows.Only ?? "1"})" + rows.Table switch
            {
                "loop_run" => $" AND run_id NOT IN (SELECT run_id FROM loop_proposal WHERE {Passed});",
                "loop_proposal" => $" AND NOT ({Passed}) AND NOT {Decided};",
                "notebook" => " AND source <> 'the idea box';",
                _ => ";",
            }),
            "UPDATE loop_proposal SET adjusted = 0.77, gate = 0, stable = 0, counted = 77, better = 70, trimmed = -77, counts = 0, detectable = 0.77, stable_folds = 77, finding = 'another', units = 7777 WHERE " + Of("loop_proposal") + ";",
            "UPDATE notebook SET verdict = 'near miss', why = 'another', early_picks = 77, early_edge = 0.77, late_picks = 77, late_edge = 0.77, adjusted = 0.77 WHERE source = 'the idea box' AND tested_on IS NOT NULL AND " + Of("notebook") + ";",
        ]));

        return never;
    }

    // Every row of every table a past test's results stand in.
    static string EveryPastRow(TemporaryStore store) => string.Join(' ', PaperReads.OfAPastTest.Select(rows => rows.Table).Distinct().Select(table => table + ":" + Scalar(store, $"SELECT COUNT(*) FROM {table};")));

    internal static async Task<IReadOnlyDictionary<string, string>> PagesUnder(TemporaryStore store, IClock clock, IEnumerable<string> routes, bool oldResults = false)
    {
        using var host = new Host(store.Root, clock, asSent: true, oldResults: oldResults);
        using var client = host.CreateClient();
        var pages = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var route in routes)
        {
            pages[route] = await client.GetStringAsync(route);
        }

        return pages;
    }

    // Each page over a store that holds old results reads word for word as over one that never held them, but for how long the requests before
    // it took, and otherwise than where a test asks for them, but where a page draws none; no run is named on it; and the store keeps every
    // row.
    internal static async Task<IReadOnlyDictionary<string, string>> DrawsNoOldResult(TemporaryStore store, IClock clock, string[] routes, string[]? drawNone = null)
    {
        static string Untimed(string page) => Regex.Replace(page, "<tr data-route=\"[^\"]*\" data-requests=.*?</tr>", string.Empty, RegexOptions.Singleline);

        using var never = NeverTested(store);

        var stored = EveryPastRow(store);
        var drawn = await PagesUnder(store, clock, routes);
        var without = await PagesUnder(never, clock, routes);
        var asked = await PagesUnder(store, FixedClock.At(clock.UtcNow.AddMinutes(1), SessionZones.UnitedStates), routes, oldResults: true);

        foreach (var route in routes)
        {
            Assert.True(Untimed(drawn[route]) == Untimed(without[route]), $"{route} reads otherwise: {FixtureExpectations.FirstApart(Untimed(drawn[route]), Untimed(without[route]))}");
            Assert.True(!RunsNamed.IsMatch(drawn[route]), $"{route} names {RunsNamed.Match(drawn[route]).Groups["runs"].Value}");
        }

        Assert.Equal(drawNone ?? [], routes.Where(route => Untimed(drawn[route]) == Untimed(asked[route])));

        using (WithoutTheOld(store, clock))
        {
            Assert.All(routes, route => Assert.Empty(SiteSweep.OldResultFaults(AddressOf(route), drawn[route])));
        }

        Assert.Equal(stored, EveryPastRow(store));

        return drawn;
    }

    // What a card says, its heading first.
    static string CardSaid(string page, string card)
    {
        var at = Regex.Match(page, $" data-(?:card|region)=\"{card}\"") is { Success: true } named ? named.Index : -1;

        Assert.True(at >= 0, $"no card {card}");

        return Regex.Replace(Words(page[page.IndexOf('>', at)..page.IndexOf("</section>", at, StringComparison.Ordinal)]), "\\s+", " ").Trim();
    }

    // The store of every part of the loop, with the operator's word on the change October's test passed, an idea they typed and had tested, and
    // the picker's first version made of a rule of its own, whose test the AI judge's reviews copied.
    static async Task<TemporaryStore> LoopWithADecisionAndAnIdea()
    {
        const string Line = "event pullback(500) · if rsi above tenth 3 · buy next open · stop 1.5 typical days · take profit none · sell after 63 sessions · cap 5 a night by rsi highest";

        var store = await LoopRedesignStore();

        foreach (var (index, _) in ThreeIndices)
        {
            Decided(store, RedesignRun(index, "2026-10"), index, "pullback", "the autopsy's exit, ranked 1", "declined", "Wait for another year of it");
            store.Execute($"INSERT INTO picker_version (index_code, made, rule_line, cuts, tested, made_from, made_on, run_id, written_at) VALUES ('{index}', 1, 'a rule of its own', '[]', '[0.21, 300]', 'rule', '2026-10-04', 'week', '2026-10-04T13:00:00Z');");
        }

        store.Execute($"INSERT INTO idea_box_answer (press_id, attempt, outcome, cause, line, reason, prompt_key, pin, version, answer, seconds, asked_at) VALUES (1, 1, 'understood', NULL, '{Line}', 'Heavy volume on a rise.', 'k', 1, 'v', '{{}}', 3.1, '2026-10-17T10:01:00Z');");
        store.Execute($"INSERT INTO idea_box_confirm (press_id, line, confirmed_at) VALUES (1, '{Line}', '2026-10-17T10:05:00Z');");
        store.Execute(
            "INSERT INTO notebook (entered_at, source, index_code, family, words, line, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id) VALUES "
            + $"('2026-10-18T10:00:00Z', 'the idea box', 'GSPC', 'pullback', 'buy what rose on heavy volume', '{Line}', 410, 0.12, 320, -0.03, 18, 0.21, 0.004167, 'failed', 'Fell short on its gate.', '2026-10-18', 'week');");

        return store;
    }

    [Fact]
    public async Task NoPageOfTheLoopDrawsAnOldResultAndEachReadsAsIfNoneHadEverBeenWorked()
    {
        using var store = await LoopWithADecisionAndAnIdea();
        var pages = await DrawsNoOldResult(store, BeforeTheNewResults, [.. ThreeIndices.SelectMany(index => LoopPagesOn(index.Word))]);

        foreach (var (index, word) in ThreeIndices)
        {
            string Said(string part, string card) => CardSaid(pages[$"/screens/loop?universe={word}{part}"], card);

            // What the old results leave empty says when new ones come.
            Assert.EndsWith(AfterTheMonthlyRun, Said(string.Empty, "loop-none"), StringComparison.Ordinal);
            Assert.All(LoopDecisions.LoopFamilies, strategy => Assert.EndsWith(AfterTheMonthlyRun, Said("&strategy=" + strategy, "loop-none"), StringComparison.Ordinal));
            Assert.EndsWith(AfterTheMonthlyRun, Said("&part=notebook", "loop-notebook"), StringComparison.Ordinal);
            Assert.All(new[] { "loop-long", "loop-plans", "loop-pullbacks" }, card => Assert.EndsWith(OnlyByHand, Said("&part=long", card), StringComparison.Ordinal));
            Assert.EndsWith(OnlyByHand, Said("&part=research", "loop-misses"), StringComparison.Ordinal);
            Assert.Contains("The lists over 2005 to 2018: " + OnlyByHand, Said("&part=research", "loop-losers"), StringComparison.Ordinal);

            // And what is still true stays: what each strategy runs today; the operator's decision with their reason, and the change it was
            // given on; what the researcher proposed, and where the losers gather among the rule's own trades; the idea they typed, which no
            // longer waits for its test; the width in use and the reading on test; and the AI judge's reviews, but for what the picker's rule
            // had promised.
            Assert.Contains(index == "GSPC" ? "Breakout Revision 2 , since 2 Oct 2026" : "Breakout Revision 1 , since 1 Sep 2026", Said(string.Empty, "loop-today"), StringComparison.Ordinal);
            Assert.Contains("You gave your word on 1 change on this index: 0 approved and 1 declined.", Said(string.Empty, "loop-decisions"), StringComparison.Ordinal);
            Assert.Contains("The exit its trades' paths suggested, ranked 1, the run of 1 Oct 2026 Why you declined it Wait for another year of it", Said(string.Empty, "loop-decisions"), StringComparison.Ordinal);
            Assert.Contains("Why the researcher tried it: Narrow the band where momentum holds.", Said("&part=research", "loop-research"), StringComparison.Ordinal);
            Assert.Contains("Over 2005 to 2018: no new results yet Since the rules restarted, of 100 closed picks, 50 losers:", Said("&part=research", "loop-losers"), StringComparison.Ordinal);
            Assert.Contains("buy what rose on heavy volume Understood as: Heavy volume on a rise.", Said("&part=ideas", "loop-idea-box"), StringComparison.Ordinal);
            Assert.Contains("highest " + OnlyByHand, Said("&part=ideas", "loop-idea-box"), StringComparison.Ordinal);
            Assert.DoesNotContain("Confirmed", Said("&part=ideas", "loop-idea-box"), StringComparison.Ordinal);
            Assert.EndsWith(OnlyByHand + " 0.5 / 2 the width in use: typical daily moves above the close, and under it", Said("&part=long", "loop-ranges"), StringComparison.Ordinal);
            Assert.Contains("1 recipe, newest first", Said("&part=long", "loop-recipes"), StringComparison.Ordinal);

            var review = pages[$"/screens/loop/review?universe={word}"];

            Assert.All(new[] { "review", "review-earlier" }, card => Assert.Contains("It loses where this reading stands high.", CardSaid(review, card), StringComparison.Ordinal));
            Assert.Contains("Version 1: a rule of its own no new results yet +$0.10 per $1 risked 6", CardSaid(review, "review"), StringComparison.Ordinal);

            // A change once put to the operator is known though its test is drawn nowhere: what they declined with the trades it was judged
            // over, which a later run has to pass before it is put to them again, and what October's run passed.
            var api = new ReadApi(store.DatabaseFile, BeforeTheNewResults) { LeavesOldResultsOut = true };
            var decided = Assert.Single(await api.LoopDecisionsAsync(index));

            Assert.Equal((19, Exit(7)), (decided.Blocks, decided.Change));
            Assert.Empty(await api.PutBeforeAsync(index));

            using (api.LeavingOut())
            {
                Assert.Equal(decided, Assert.Single(await api.LoopDecisionsAsync(index)));

                var put = Assert.Single(await api.PutBeforeAsync(index));

                Assert.Equal(("2026-10", RedesignRun(index, "2026-10"), "pullback", "the autopsy's exit, ranked 1", Exit(7)), (put.Month, put.Run, put.Change.Family, put.Change.Proposal, put.Change.Change));
            }
        }
    }

    [Fact]
    public async Task NoPageOfAStrategyDrawsAnOldResultAndEachReadsAsIfNoneHadEverBeenWorked()
    {
        const string Accounts = "/screens/paper/accounts";

        using var store = await EveryPastTestOfTheBreakout();
        var pages = await DrawsNoOldResult(store, BeforeTheNewResults, [RulePageRoute, Accounts]);

        string Said(string card) => CardSaid(pages[RulePageRoute], card);

        Assert.Contains("The monthly test no new results yet " + AfterTheMonthlyRun + " All three indexes together No new results yet. Over the long history No new results yet.", Said("paper-scorecard"), StringComparison.Ordinal);
        Assert.All(new[] { "paper-sums-account", "paper-sums-years", "paper-sums-sources" }, card => Assert.Contains(AfterTheMonthlyRun, Said(card), StringComparison.Ordinal));
        Assert.Contains("No variant has a result on past years for now. " + AfterTheMonthlyRun, Said("paper-variants"), StringComparison.Ordinal);

        // What the strategy and its variant did on paper stands, with how it reached its revision and why, and its account since it began.
        Assert.Contains("Since 2 Jan 2026 Its first settings " + FirstWhy, Said("paper-history"), StringComparison.Ordinal);
        Assert.Contains("3 +$1.00 per $1 risked $0.13 more per $1 risked", Said("paper-history"), StringComparison.Ordinal);
        Assert.Contains("Since it started running on 28 Sep 2026: 10 weeks of results.", Said("paper-sums-account"), StringComparison.Ordinal);
        Assert.EndsWith("4 3 +$0.25 per $1 risked -4.4% on the account too few trades (2 of 300) no new results yet", Said("paper-variants"), StringComparison.Ordinal);

        // Accounts: a word in each row's cell, and the whole of it once beneath the table; and the likely figure of the open trades, which
        // counts past setups of both parts.
        Assert.Equal(7, Regex.Count(CardSaid(pages[Accounts], "paper-statement"), "no new results yet"));
        Assert.Contains("Its monthly test: no strategy has a result for now. " + AfterTheMonthlyRun, CardSaid(pages[Accounts], "paper-statement"), StringComparison.Ordinal);
        Assert.Contains("Likely, from each strategy's own record no new results yet " + OnlyByHand, CardSaid(pages[Accounts], "open-outlook"), StringComparison.Ordinal);
    }

    // The AI stock picker's pages: the past cases its earlier picks were weighed against, the study of its trained partner, its own rules and
    // what a weekly review copied of one's test stand on none of them. The study comes back only by hand; its rules with each Sunday's run,
    // the first after the correction drawn alone; and past cases with the picks made since.
    [Fact]
    public async Task NoPageOfThePickerDrawsAnOldResultAndItsOwnRulesAndPastCasesComeBackWithItsOwnRuns()
    {
        const string LastNight = "2026-11-17", NewNight = "2026-12-28";
        const string Picks = "/screens/judge?universe=500", Before = "/screens/judge/" + LastNight + "?universe=500", Learns = "/screens/picker-learns?universe=500&part=";
        const string OnlyOnSunday = "New results come after the next Sunday run. The older ones were tested in a way that didn't match your real orders.";
        const string FromTheNewPicks = "Past cases like a pick come with the picks of 28 December and after. The older ones were tested in a way that didn't match your real orders.";

        using var store = PickerLearnsStore();

        // Each rule's test reads to the last trading day before the Sunday it runs on, which is no day it was worked.
        void Rule(long id, string at, string readTo, string words, int picks) => store.Execute(
            FormattableString.Invariant($"INSERT INTO notebook (id, entered_at, source, index_code, family, words, early_picks, early_edge, verdict, why, tested_on, run_id) VALUES ({id}, '{at}', 'the picker', 'GSPC', '{PickerRules.Family}', '{words}', {picks}, 0.12, 'failed', 'Fell short.', '{readTo}', 'local-run-{at[..10].Replace("-", string.Empty)}T130000Z-picker-rules');")
            + FormattableString.Invariant($"INSERT INTO picker_rule (id, run_id, index_code, ask, line, words, reason, outcome, notebook_id, written_at) VALUES ({id}, 'local-run-{at[..10].Replace("-", string.Empty)}T130000Z-picker-rules', 'GSPC', 1, 'a line', '{words}', 'Its reason.', 'tested', {id}, '{at}');"));

        Rule(1, "2026-12-20T15:10:00Z", "2026-12-18", "The rule of 20 December", 4_321);

        var pages = await DrawsNoOldResult(
            store,
            BeforeTheNewResults,
            [Picks, Before, "/screens/judge-trades", "/screens/judge-nights", Learns + "partner", Learns + "rules", Learns + "reviews", "/screens/home?universe=500"],
            ["/screens/home?universe=500"]);

        Assert.All(new[] { Picks, Before }, page =>
        {
            Assert.Contains(FromTheNewPicks, Words(pages[page]), StringComparison.Ordinal);
            Assert.Contains($"data-ticker=\"{TabTicker(TabNights.Length - 1, 1)}\"", pages[page], StringComparison.Ordinal);
        });
        Assert.All(new[] { "partner-check", "partner-shares", "partner-grid" }, card => Assert.EndsWith(OnlyByHand, CardSaid(pages[Learns + "partner"], card), StringComparison.Ordinal));
        Assert.EndsWith(OnlyOnSunday, CardSaid(pages[Learns + "rules"], "picker-rules"), StringComparison.Ordinal);

        // The Sunday run of 27 December writes a rule and tests it, and the picks of the 28th come with their past cases.
        Rule(2, "2026-12-27T14:10:00Z", "2026-12-24", "The rule of 27 December", 1_234);
        store.Execute($"INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code) VALUES ('judge-pick-20261229T070500Z', '{NewNight}', 'v', 1, 20261124, 'picked', '2026-12-29T07:05:00Z', '2026-12-29T07:15:00Z', 500, 1, 1, 0, '', 'GSPC');");
        store.Execute($"INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance) VALUES ('{NewNight}', 1, 'judge-pick-20261229T070500Z', 'GSPC', 'NEW', '1 week', '{JudgeMenu.Whole}', 'A reason.', '100', 2.0, '98', '104', NULL);");
        store.Execute($"INSERT INTO picker_past_case (session_date, index_code, plan, ticker, cases, reached, mean, matched_on, run_id) VALUES ('{NewNight}', 'GSPC', '{Core.Loop.PickerCases.PlanWords(Core.Loop.PickerCases.Hold, Core.Loop.PickerCases.Shape)}', 'NEW', 57, 24, 0.5, 'rsi,return_quarter', 'judge-pick-20261229T070500Z');");
        PickBar(store, "NEW", NewNight, "100");

        var since = await PagesUnder(store, FixedClock.At(new DateTimeOffset(2026, 12, 29, 17, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), [Picks, Before, Learns + "rules"]);

        Assert.Contains("data-cases=\"57\"", since[Picks], StringComparison.Ordinal);
        Assert.DoesNotContain("Past cases like a pick come with", Words(since[Picks]), StringComparison.Ordinal);
        Assert.Contains(FromTheNewPicks, Words(since[Before]), StringComparison.Ordinal);
        Assert.Contains("The rule of 27 December", since[Learns + "rules"], StringComparison.Ordinal);
        Assert.Contains("1,234", since[Learns + "rules"], StringComparison.Ordinal);
        Assert.DoesNotContain("The rule of 20 December", since[Learns + "rules"], StringComparison.Ordinal);
    }

    // The same results as if worked since the tests were corrected: every run named for a day 125 days on, one named for no day given one,
    // and every day and instant a result states moved with them. Each index's past setups were worked whole by January's monthly run and by
    // hand the day after, and those from 2019 once more by February's, whose sums ended.
    static void RanLater(TemporaryStore store)
    {
        const int Days = 125;

        static string Later(string run) => Regex.Match(run, "\\d{8}(?=T\\d{6})") is { Success: true } stamp
            ? run.Remove(stamp.Index, stamp.Length).Insert(stamp.Index, DateOnly.ParseExact(stamp.Value, "yyyyMMdd", CultureInfo.InvariantCulture).AddDays(Days).ToString("yyyyMMdd", CultureInfo.InvariantCulture))
            : run + "-20270203T120000Z";

        // Some of the tables take rows and no change, so the constructed store lets go of that first.
        foreach (var trigger in Strings(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name <> 'candidate_register';"))
        {
            store.Execute($"DROP TRIGGER \"{trigger}\";");
        }

        foreach (var (table, column) in Strings(store, "SELECT m.name FROM sqlite_master m JOIN pragma_table_info(m.name) c ON c.name = 'run_id' WHERE m.type = 'table';").Select(table => (table, "run_id"))
            .Concat(PaperReads.OfAPastTest.Where(rows => rows is { Form: PaperReads.StatedBy.Run, Worked: not "run_id" }).Select(rows => (rows.Table, rows.Worked))))
        {
            foreach (var run in Strings(store, $"SELECT DISTINCT \"{column}\" FROM \"{table}\" WHERE \"{column}\" LIKE 'loop-%' OR \"{column}\" LIKE 'verdict-%' OR \"{column}\" IN ('plan', 'ranges', 'week', 'idea', 'fill', 'search');"))
            {
                store.Execute($"UPDATE \"{table}\" SET \"{column}\" = '{Later(run)}' WHERE \"{column}\" = '{run}';");
            }
        }

        (string Table, string Column, PaperReads.StatedBy Form)[] stated =
        [
            .. PaperReads.OfAPastTest.Where(rows => rows.Copied is null && rows.Form != PaperReads.StatedBy.Run).Select(rows => (rows.Table, rows.Worked, rows.Form)).Distinct(),
            ("notebook", "entered_at", PaperReads.StatedBy.Instant),
            ("notebook", "tested_on", PaperReads.StatedBy.Day),
            ("buy_range_width", "written_at", PaperReads.StatedBy.Instant),
            ("run_log", "started_at", PaperReads.StatedBy.Instant),
            ("run_log", "ended_at", PaperReads.StatedBy.Instant),
        ];

        foreach (var (table, column, form) in stated)
        {
            var moved = form == PaperReads.StatedBy.Day ? $"date({column}, '+{Days} days')" : $"strftime('%Y-%m-%dT%H:%M:%SZ', {column}, '+{Days} days')";

            store.Execute($"UPDATE {table} SET {column} = {moved}{(table == "run_log" ? " WHERE run_id LIKE 'loop-%' OR run_id LIKE 'verdict-%'" : string.Empty)};");
        }

        (string Run, string Stage, string Detail)[] log =
        [
            .. ThreeIndices.SelectMany(index => new[]
            {
                ($"ledger-build-{index.Code}-20270102T140000Z", "ledger-build", "100 setup(s) over 2019-01-02 to 2026-10-08, 10 passing the live rule, 1953 session(s) written of the 1953 in the span"),
                ($"ledger-build-long-{index.Code}-20270103T140000Z", "ledger-build-long", "100 setup(s) over 2005-01-03 to 2018-12-31, each under both readings, 3523 session(s) read of the 3523"),
                ($"ledger-build-{index.Code}-20270206T140000Z", "ledger-build", "100 setup(s) over 2019-01-02 to 2026-10-08, 10 passing the live rule, 1953 session(s) written of the 1953 in the span"),
            }),
            ("loop-month-2027-01-20270102T120000Z", "loop-month-facts", "the facts"),
            ("verdict-sums-20270104T120000Z", "verdict-sums", "the sums"),
            ("loop-month-2027-02-20270206T120000Z", "loop-month-facts", "the facts"),
            ("verdict-sums-20270207T120000Z", "verdict-sums", "the sums"),
        ];

        // Each written beneath the store's own rows, whose sums stay the newest the pages read.
        for (var place = 0; place < log.Length; place++)
        {
            var (run, stage, detail) = log[place];
            var started = OldResults.RanAt(run)!.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

            store.Execute(
                "INSERT INTO run_log (rowid, run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
                + FormattableString.Invariant($"({place - log.Length}, '{run}', '{stage}', '{started}', '{started}', 'ok', 1, 0, 0, '0', '{detail}');"));
        }
    }

    static IClock NoonOf(int month, int day) => FixedClock.At(new DateTimeOffset(2027, month, day, 17, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

    // A page that draws new results passes the sweep, and each way it could fail is found: the runs' names gone, wherever a figure of theirs
    // is drawn; one figure under another run's name; and each run in turn one of the autumn's.
    static void EachMissIsFound(string route, string page, bool figures = true)
    {
        IReadOnlyList<string> Faults(string html) => SiteSweep.OldResultFaults(AddressOf(route), html);

        Assert.True(Faults(page).Count == 0, $"{route}:\n{string.Join("\n", Faults(page))}");

        var unnamed = Faults(RunsNamed.Replace(page, string.Empty));

        Assert.True(unnamed.Count > 0 == figures, $"{route}:\n{string.Join("\n", unnamed)}");
        Assert.All(unnamed, words => Assert.Matches("names? no run, so nothing says whether", words));

        if (Regex.Match(page, " data-stored=\"[^\"|]*\\|(?<run>[^\"|]*T120000Z)\\|") is { Success: true } stored)
        {
            var another = stored.Groups["run"].Value.Replace("T120000Z", "T120001Z", StringComparison.Ordinal);

            Assert.Contains(
                Faults(RunsNamed.Replace(page, named => named.Value.Replace(stored.Groups["run"].Value, another, StringComparison.Ordinal))),
                words => words.StartsWith("a figure of the run " + stored.Groups["run"].Value, StringComparison.Ordinal) && words.EndsWith("stands under another run's name", StringComparison.Ordinal));
        }

        foreach (var run in RunsNamed.Matches(page).SelectMany(named => named.Groups["runs"].Value.Split(' ')).Distinct())
        {
            var autumn = OldResults.RanAt(run) is { } && run.Contains('T', StringComparison.Ordinal) ? Regex.Replace(run, "\\d{8}(?=T\\d{6})", "20261205") : "2026-12-05";

            Assert.Contains(
                Faults(RunsNamed.Replace(page, named => $" {PastResult.RanName}=\"{string.Join(' ', named.Groups["runs"].Value.Split(' ').Select(one => one == run ? autumn : one))}\"")),
                words => words.Contains(" is still drawn: ", StringComparison.Ordinal) && words.Contains(autumn, StringComparison.Ordinal));
        }
    }

    // Each page over a store whose tests were all worked again reads word for word as where nothing is left out, and passes the sweep, which
    // finds each way it could fail.
    static async Task<IReadOnlyDictionary<string, string>> DrawsEveryNewResult(TemporaryStore store, IClock clock, string[] routes, string[]? nameNone = null, string[]? noFigure = null)
    {
        bool Of(string[]? parts, string route) => parts?.Any(part => route.EndsWith(part, StringComparison.Ordinal) || route.Contains(part + "?", StringComparison.Ordinal)) == true;

        var drawn = await PagesUnder(store, clock, routes);
        var asked = await PagesUnder(store, FixedClock.At(clock.UtcNow.AddMinutes(1), SessionZones.UnitedStates), routes, oldResults: true);

        using var held = WithoutTheOld(store, clock);

        foreach (var route in routes)
        {
            Assert.True(drawn[route] == asked[route], $"{route} reads otherwise: {FixtureExpectations.FirstApart(drawn[route], asked[route])}");

            if (Of(nameNone, route))
            {
                Assert.False(RunsNamed.IsMatch(drawn[route]), route);
            }
            else
            {
                EachMissIsFound(route, drawn[route], figures: !Of(noFigure, route));
            }
        }

        return drawn;
    }

    // Once the tests have been worked again every page of the loop draws them, January's beside February's though February's run worked the
    // past setups once more. The S&P 500's Breakout then takes other settings on 24 February, and every page reads as if no test had ever
    // read it: its own results gone, the three indexes' together with them, and every other strategy's and index's where they stood.
    [Fact]
    public async Task EveryPageOfTheLoopDrawsNewResultsAsTheyComeAndAStrategysLeaveItOnceItTakesOtherSettings()
    {
        const string Live = "the live breakout rule";
        const string ItsOwnAfterMarch = "New results come after the monthly run of 6 March. The older ones were worked under settings it no longer runs.";

        using var store = await LoopWithADecisionAndAnIdea();
        string[] routes = [.. ThreeIndices.SelectMany(index => LoopPagesOn(index.Word))];

        RanLater(store);

        // Neither the AI judge's review nor a case that puts nothing forward draws a test; Fundamentals had none tried; and the idea they typed
        // stands beside its own row, which is of no test.
        var drawn = await DrawsEveryNewResult(store, NoonOf(2, 22), routes, nameNone: ["/loop/review", "/loop/case"], noFigure: ["strategy=improving", "part=ideas"]);

        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
            + $"(9101, '{Live}', 'rule', 'test', '{BreakoutCandidate.EvaluatorName}', '{CandidateEvaluator.Write(BreakoutCandidate.ParametersOf(BreakoutRule.Live))}', 'v', '{CandidateFamily.Retired}', '{Live}', '2027-02-24T22:00:00Z', 'constructed'), "
            + $"(9102, '{Live}', 'rule', 'test', '{BreakoutCandidate.EvaluatorName}', '{CandidateEvaluator.Write(BreakoutCandidate.ParametersOf(BreakoutRule.Live with { VolumeMultiple = 3 }))}', 'v', '{CandidateFamily.Registered}', NULL, '2027-02-24T22:00:01Z', NULL);");

        Evening(store, "2027-02-25", filter: false, [new Member("K1", Trend: false, Setup: false)]);

        using var never = NeverTested(store, "GSPC", BreakoutRule.Name);

        var (after, without) = (await PagesUnder(store, NoonOf(2, 26), routes), await PagesUnder(never, NoonOf(2, 26), routes));

        foreach (var route in routes)
        {
            Assert.True(after[route] == without[route], $"{route} reads otherwise: {FixtureExpectations.FirstApart(after[route], without[route])}");
        }

        // Its own page says when its own come and why the others are gone, and keeps what it runs today; the opening page says so on its row
        // and on its part of the month, and keeps the rest of the run it draws.
        var own = after["/screens/loop?universe=500&strategy=breakout"];
        var opening = after["/screens/loop?universe=500"];

        Assert.EndsWith(ItsOwnAfterMarch, CardSaid(own, "loop-none"), StringComparison.Ordinal);
        Assert.Contains("Breakout on the S&P 500 runs revision 3, trading since 24 Feb 2027.", CardSaid(own, "loop-rule"), StringComparison.Ordinal);
        Assert.DoesNotContain("not stored", CardSaid(own, "loop-rule"), StringComparison.Ordinal);
        Assert.Contains("No new results yet.", own, StringComparison.Ordinal);
        Assert.DoesNotContain("Changes tried on years they never saw", own, StringComparison.Ordinal);
        Assert.All(new[] { "Nothing was tried", "The test measured" }, words => Assert.DoesNotContain(words, own + Regex.Match(opening, "<tr data-family=\"breakout\".*?</tr>", RegexOptions.Singleline).Value, StringComparison.Ordinal));
        Assert.Contains(ItsOwnAfterMarch, CardSaid(opening, "loop-summary"), StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(Words(opening), Regex.Escape(ItsOwnAfterMarch)));

        string[] changed = [.. routes.Where(route => after[route] != drawn[route])];

        Assert.All(new[] { "/screens/loop?universe=500", "/screens/loop?universe=500&strategy=breakout", "/screens/loop?universe=500&part=notebook" }, route => Assert.Contains(route, changed));

        using (WithoutTheOld(store, NoonOf(2, 26)))
        {
            Assert.All(routes, route => Assert.Empty(SiteSweep.OldResultFaults(AddressOf(route), after[route])));
            Assert.NotEmpty(SiteSweep.OldResultFaults("#/loop?universe=500&strategy=breakout", drawn["/screens/loop?universe=500&strategy=breakout"]));
        }
    }

    // The same of a strategy's own page and Accounts, its sums worked in April.
    [Fact]
    public async Task EveryPageOfAStrategyDrawsItsNewResultsAsTheyCome()
    {
        using var store = await EveryPastTestOfTheBreakout();

        RanLater(store);

        var pages = await DrawsEveryNewResult(store, NoonOf(4, 12), [RulePageRoute, "/screens/paper/accounts"]);
        string[] monthly = ["loop-rules-GSPC-20270205T120000Z"];

        Assert.Equal([.. monthly, "loop-pooled-20270206T120000Z", "loop-rules-long-GSPC-20270207T120000Z"], RunsOnTheCard(pages[RulePageRoute], "paper-scorecard"));
        Assert.All(new[] { "paper-sums-account", "paper-sums-years", "paper-sums-sources" }, card => Assert.Contains("verdict-sums-20270409T140000Z", RunsOnTheCard(pages[RulePageRoute], card)));
        Assert.Equal(monthly, RunsOnTheCard(pages[RulePageRoute], "paper-variants").Distinct());
        Assert.Equal(monthly, RunsOnTheCard(pages["/screens/paper/accounts"], "paper-statement").Distinct());
        Assert.Empty(RunsOnTheCard(pages[RulePageRoute], "paper-history"));
    }

    // The sweep of every page holds each to both: a result of the autumn planted on a page of the spring, and a comparison with a fund with
    // its name taken off.
    [Fact]
    public async Task TheSweepFindsAnOldResultAndAComparisonWithAFundWithoutItsName()
    {
        async Task<string[]> Swept(TemporaryStore store, IClock clock, string route, string html)
        {
            using var held = WithoutTheOld(store, clock);

            var (found, made) = await SiteSweep.CheckAsync(
                new SiteSweep.Drawn(AddressOf(route), string.Empty, string.Empty, 200, html, TimeSpan.Zero, false),
                new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal),
                _ => Task.FromResult<OrderStatusBook?>(null));

            Assert.True(made > SiteSweep.OldResultAssertions + SiteSweep.FundNameAssertions, $"{made} assertions");

            return [.. found.Where(finding => finding.Kind == SiteSweepResult.States).Select(finding => finding.Words)];
        }

        using var spring = await LoopRedesignStore();

        RanLater(spring);

        const string Loop = "/screens/loop?universe=400&strategy=pullback";
        var drawn = (await PagesUnder(spring, NoonOf(2, 22), [Loop]))[Loop];

        Assert.Empty(await Swept(spring, NoonOf(2, 22), Loop, drawn));
        Assert.Contains(
            await Swept(spring, NoonOf(2, 22), Loop, drawn.Replace("loop-test-MID-20270203T120000Z", "loop-test-MID-20261001T120000Z", StringComparison.Ordinal)),
            words => words.StartsWith("an old result in ", StringComparison.Ordinal) && words.EndsWith("is still drawn: Bounce in an uptrend, worked by loop-test-MID-20261001T120000Z", StringComparison.Ordinal));

        using var week = await WeekBesideItsFund();

        const string Own = "/screens/paper/rule/pullback?universe=400";
        var beside = (await PagesOfFigures(week, Universes.Of("400"), FiguresStrategies, asSent: true)).Own[0];

        Assert.DoesNotContain(await Swept(week, BeforeTheNewResults, Own, beside), words => words.Contains("without its name", StringComparison.Ordinal));
        Assert.Contains(
            await Swept(week, BeforeTheNewResults, Own, beside.Replace(PaperStatement.AccountAgainstWords, "Beside the fund", StringComparison.Ordinal)),
            words => words.EndsWith($"against the fund stands without its name, \"{PaperStatement.AccountAgainstWords}\"", StringComparison.Ordinal));
    }

    // Each rule of the sweep over the smallest piece of a page that breaks it, and over the one nearest to it that does not. The S&P 400's
    // Breakout took other settings on 26 February, after a run of the 3rd that its Bounce still runs the settings of.
    [Fact]
    public void EachOfTheSweepsRulesIsBrokenByTheSmallestPieceOfAPageThatBreaksItAlone()
    {
        const string Ran = "loop-test-MID-20270203T120000Z", RanLast = "loop-test-MID-20270301T120000Z", Loop = "#/loop?universe=400";

        using var old = OldResults.Use(new PastResultsHeld([], new ComingResults(new DateOnly(2027, 3, 6), null)));
        using var settings = RunningSettings.Use(
        [
            new("MID", SetupFamilies.Pullback, new DateOnly(2026, 11, 16), new DateTimeOffset(2026, 11, 15, 20, 0, 0, TimeSpan.Zero)),
            new("MID", BreakoutRule.Name, new DateOnly(2027, 2, 26), new DateTimeOffset(2027, 2, 26, 17, 0, 0, TimeSpan.Zero)),
        ]);

        static string By(string run, string strategies, string inside) => $"<div{PastResult.Of("MID", strategies.Split(' '), run).Attributes}>{inside}</div>";
        static string Row(string row, string figures = "gain=0.1") => $"<b data-stored=\"{row}\" data-figures=\"{figures}\">+$0.10</b>";
        static string Card(string card, string inside) => $"<section class=\"card\" data-card=\"{card}\"><h2>A card</h2>{inside}</section>";

        void Finds(string html, params string[] faults) => Assert.Equal(faults, SiteSweep.OldResultFaults(Loop, html));

        // A result of two strategies is old where it is for either.
        Finds(By(Ran, SetupFamilies.Pullback, "12"));
        Finds(By(Ran, $"{SetupFamilies.Pullback} {BreakoutRule.Name}", "12"), $"an old result is still drawn: Bounce in an uptrend and Breakout, worked by {Ran}");
        Finds(By(RanLast, $"{SetupFamilies.Pullback} {BreakoutRule.Name}", "12"));

        // A stored figure stands inside an element naming the run that worked it, and names no run where its row states none.
        Finds(By(Ran, SetupFamilies.Pullback, Row($"loop_proposal|{Ran}|1")));
        Finds(Row($"loop_proposal|{Ran}|1"), "1 of a past test's figures name no run, so nothing says whether they are old");
        Finds(By(RanLast, SetupFamilies.Pullback, Row($"loop_proposal|{Ran}|1")), $"a figure of the run {Ran} stands under another run's name");

        // What a page draws of no test: a row it draws no figure of, the review of trades bought on paper, an idea typed, where a
        // strategy's losers gather among its own trades, which over past years is a test's, and a way of selling over the AI stock
        // picker's own ended trades, which over a strategy's is one too.
        Finds(Row($"loop_proposal|{Ran}|1", "gain=none;luck=none") + Row("judge_review|GSPC|1") + Row("idea_box|3") + Row("research_failure|MID|pullback|live|vix") + Row("stop_day|MID|picker|recent|0"));
        Finds(Row("research_failure|MID|pullback|long|vix"), "1 of a past test's figures name no run, so nothing says whether they are old");
        Finds(Row("stop_day|MID|pullback|recent|0") + Row("research_failure|MID|picker|long|vix"), "2 of a past test's figures name no run, so nothing says whether they are old");

        // A card that draws nothing but such results, naming its run, saying it is empty, and doing neither; and another card doing neither.
        Finds(Card("loop-headline", By(Ran, SetupFamilies.Pullback, "12 of 24")) + Card("loop-headline", "<p class=\"empty\">Nothing yet.</p>") + Card("loop-rule", "12 of 24"));
        Finds(Card("loop-headline", "12 of 24"), "the past test in \"A card\" names no run, so nothing says whether it is old");

        // The same page at an address where no such result is drawn is held to the old ones alone.
        Assert.Empty(SiteSweep.OldResultFaults("#/universe", Row($"loop_proposal|{Ran}|1") + Card("loop-headline", "12 of 24")));

        // A figure against a fund under its heading and its own label, under the other comparison's label, on a tile, and after a tile closed.
        const string Figure = "<span data-same=\"MID pullback stocks-against\">-$90</span>";

        static string Table(string heading, string label) => $"<table><thead><tr><th>{heading}</th></tr></thead><tbody><tr><td data-h=\"{label}\">{Figure}</td></tr></tbody></table>";

        string named = PaperStatement.StocksAgainstWords, unnamed = $"Bounce in an uptrend: -$90 against the fund stands without its name, \"{named}\"";

        Assert.Empty(SiteSweep.FundNameFaults(Table(named, named)));
        Assert.Equal([unnamed], SiteSweep.FundNameFaults(Table(named, PaperStatement.AccountAgainstWords)));
        Assert.Equal([unnamed], SiteSweep.FundNameFaults(Table(PaperStatement.AccountAgainstWords, named)));
        Assert.Empty(SiteSweep.FundNameFaults($"<div data-tile=\"stocks\">{Figure}<span>{named}</span></div>"));
        Assert.Equal([unnamed], SiteSweep.FundNameFaults($"<div data-tile=\"stocks\"><b>1</b><span>{named}</span></div><p>{Figure}</p>"));

        // A heading that sets something against a fund on a page that draws neither comparison is about something else.
        Assert.Empty(SiteSweep.FundNameFaults("<table><thead><tr><th>Against its fund</th></tr></thead></table>"));
    }

    const string LongRunOfOctober = "loop-rules-long-GSPC-20261005T120000Z";

    const string PooledRunOfOctober = "loop-pooled-20261004T120000Z";

    // The S&P 500's Breakout with every past test its own page and Accounts draw: the monthly test of it and its variant, the one of the
    // three indexes together, its long test and its past accounts.
    static async Task<TemporaryStore> EveryPastTestOfTheBreakout()
    {
        var store = await PaperVariantsStore();

        SumsRows(store);
        store.Execute(PooledRow(PooledRunOfOctober, "breakout", PooledJudge.Own, "GSPC MID SML", "[]", 900, 0.5, 4, 2, false, null).Replace("'2026-11'", "'2026-10'", StringComparison.Ordinal));
        store.Execute(
            "INSERT INTO loop_rule (run_id, month, index_code, family, rule, standing, words, against, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, passed, why, history) VALUES "
            + $"('{LongRunOfOctober}', '2026-10', 'GSPC', 'breakout', '{LiveBreakout}', 'live', 'the live breakout', 'its benchmark', 'risks', 600, 40, 0.2, 0, 1, 12, 7, 1.0, 1, 0, NULL, '{LongTest.Long}');");
        store.Execute(
            "INSERT INTO loop_rule_year (run_id, index_code, family, rule, year, complete, units, total, compared_units, compared_total) VALUES "
            + $"('{LongRunOfOctober}', 'GSPC', 'breakout', '{LiveBreakout}', 2015, 1, 300, 10, 300, 0), ('{LongRunOfOctober}', 'GSPC', 'breakout', '{LiveBreakout}', 2020, 1, 300, 5, 300, 0);");

        return store;
    }

    // The runs a card names, in the order it draws what they worked.
    static string[] RunsOnTheCard(string page, string card)
    {
        var at = page.IndexOf($" data-card=\"{card}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"no card {card}");

        var next = page.IndexOf(" data-card=\"", at + 1, StringComparison.Ordinal);

        return [.. RunsNamed.Matches(page[at..(next < 0 ? page.Length : next)]).Select(named => named.Groups["runs"].Value)];
    }

    // The S&P 400's Bounce of the constructed week holds trades and its fund closed on each of their days, so all four pages set it beside
    // its fund both ways.
    [Fact]
    public async Task EveryFigureSetAgainstAFundStandsUnderTheNameOfWhatItComparesAndEachThatDoesNotIsFound()
    {
        using var store = await WeekBesideItsFund();

        var drawn = await PagesOfFigures(store, Universes.Of("400"), FiguresStrategies, asSent: true);
        var held = 0;

        foreach (var (named, page) in new[] { ("Accounts", drawn.Accounts), ("Home", drawn.Home), ("its own page", drawn.Own[0]), ("the page on whether each is worth running", drawn.Worth) })
        {
            Assert.True(SiteSweep.FundNameFaults(page).Count == 0, $"{named}:\n{string.Join("\n", SiteSweep.FundNameFaults(page))}");

            foreach (var (figure, name, brief) in new[] { (SameFigures.StocksAgainst, PaperStatement.StocksAgainstWords, PaperStatement.StocksAgainstWords), (SameFigures.AccountAgainst, PaperStatement.AccountAgainstWords, PaperStatement.AccountAgainstShort) })
            {
                var figures = Regex.Count(page, $"data-same=\"[^\"]* {figure}\"");
                var unsaid = SiteSweep.FundNameFaults(page.Replace(name, "Beside it", StringComparison.Ordinal).Replace(brief, "Beside it", StringComparison.Ordinal));

                Assert.True(figures > 0, $"{named} draws no {figure}");
                Assert.Equal(figures, unsaid.Count);
                Assert.All(unsaid, words => Assert.EndsWith($"against the fund stands without its name, \"{name}\"", words, StringComparison.Ordinal));
                held += figures;
            }

            // A heading, a cell's label and a tile that say neither of the two.
            foreach (var planted in new[] { "<table><thead><tr><th class=\"r\">Against its fund</th></tr></thead></table>", "<table><tbody><tr><td data-h=\"Against IJH\">-1%</td></tr></tbody></table>", "<div data-tile=\"ahead\"><b>-1%</b><span>against the fund</span></div>" })
            {
                Assert.Contains("does not say whether it is the stocks or the whole account", Assert.Single(SiteSweep.FundNameFaults(page + planted)), StringComparison.Ordinal);
            }
        }

        Assert.Equal(18, held);
    }
}
