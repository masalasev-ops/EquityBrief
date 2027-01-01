using System.Globalization;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Fills;

using Xunit;

namespace EquityBrief.Tests.Checks;

// A test of the S&P 400's Strong earnings that ran and another that waited, stopped together at nine on the evening of 6 January: the
// list that names them, what each stop writes, what is sold at the next open, what the page of older versions says of both, and that no
// other page draws, names or counts either.
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
public partial class FixtureExpectations
{
    static readonly DateTimeOffset TestsStoppedAt = new(2027, 1, 7, 2, 0, 0, TimeSpan.Zero);

    const string TestThatRan = "a stronger mid earnings, volume 3 times its usual";

    const string TestThatWaited = "a stronger mid earnings, not bought on an open more than 2 typical days under its price";

    const string KeyThatRan = "a-stronger-mid-earnings-volume-3-times-its-usual";

    const string WhyItStopped = "It changes almost nothing.";

    // The rule's settings, and the test's: the same but for the volume a report's day needs.
    static IReadOnlyDictionary<string, double> StrongAsItRuns(double volume) => new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["windowSessions"] = 3, ["reactionMoves"] = 1, ["volumeMultiple"] = volume, ["targetMultiple"] = 2, ["stopFloor"] = 0, ["largeBreadth"] = 2, ["breadthFloor"] = 0, ["floors"] = 1, ["quality"] = 1,
        ["plan_entry"] = 5, ["plan_distance"] = 1.13, ["plan_window"] = 20, ["plan_stop"] = 4, ["plan_sale"] = 1, ["plan_take_profit"] = 2, ["plan_take_profit_shape"] = 1,
    };

    // The rule and its test each bought 204 DRIB at $49.00 on the 5th, where it closed. The rule's plan sells at the open after a close at
    // $49.00 or over, so it sold at the 6th's open at $55.00; the test's has no such price, so it holds on, and waits for DIPB. The one that waits was followed on three orders of the rule: it left the first out, and made 2.0 and lost 1.0 on the others,
    // where the rule made 1.0 more on the first.
    static async Task<TemporaryStore> TestsBesideTheirRule()
    {
        var store = await ReplacedOnTheSixth();
        var strong = NewsOrders.Single(order => order.Ticker == "DRIB");
        var live = LiveRuleOf(strong);

        store.Execute(string.Join("\n",
        [
            .. TextRows(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name = 'candidate_register';").Select(trigger => $"DROP TRIGGER {trigger};"),
            $"UPDATE candidate_register SET parameters = '{CandidateEvaluator.Write(StrongAsItRuns(2))}' WHERE candidate = '{live}';",
            RowOf(
                "candidate_register",
                ("id", 980), ("candidate", TestThatRan), ("rule", strong.Family), ("test", "constructed"), ("evaluator", EvaluatorOf(strong)), ("parameters", CandidateEvaluator.Write(StrongAsItRuns(3))),
                ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2026-12-20T20:00:00Z")),
            .. DribCopied(store, live, ("candidate", TestThatRan), ("owner", TestThatRan)),
            $"UPDATE index_rule_trade SET ended_on = NULL, result = NULL WHERE candidate = '{TestThatRan}';",
            $"UPDATE trade_fill SET sold_on = NULL, sale = NULL, result = NULL, reason = NULL WHERE owner = '{TestThatRan}';",
            $"UPDATE index_rule_trade SET plan = json_set(plan, '$.target', 49) WHERE candidate = '{live}' AND ticker = 'DRIB';",
            RowOf(
                "index_rule_trade",
                ("candidate", TestThatRan), ("index_code", strong.Index), ("family", strong.Family), ("ticker", "DIPB"), ("session_date", Day(OrderSecondDay)), ("place", 2),
                ("entry", "50.00"), ("stop", "47.00"), ("cap", 63), ("risk_moves", 1.5), ("plan", WaitingPlan(20))),
            RowOf(
                "waiting_variant",
                ("id", 1), ("candidate", TestThatWaited), ("live", live), ("evaluator", EvaluatorOf(strong)), ("moves", "{\"plan_range_floor\":2}"), ("walked_from", "2026-12-21"),
                ("entered_at", "2026-12-20T20:00:00Z"), ("evidence", "e"), ("run_id", "r")),
            "INSERT INTO waiting_variant_trade (waiting_id, session_date, ticker, ended_on, filled_on, fill, result, live_result, under_floor, run_id) VALUES "
                + "(1, '2026-12-21', 'AAA', '2026-12-28', NULL, NULL, NULL, 1.0, 1, 'r'), "
                + "(1, '2026-12-21', 'BBB', '2026-12-29', '2026-12-22', '50', 2.0, 2.0, 0, 'r'), "
                + "(1, '2026-12-22', 'CCC', '2026-12-30', '2026-12-23', '30', -1.0, -1.0, 0, 'r');",
        ]));
        await new TradeFiller(EveningOf(OrderSecondDay), store.DatabaseFile).RunAsync("fills-with-the-rules-sale");

        return store;
    }

    // The rule's own DRIB trade and its fill written a second time, each column named here given another value.
    static IEnumerable<string> DribCopied(TemporaryStore store, string live, params (string Column, string? Value)[] other)
    {
        string Of(string column) => other.FirstOrDefault(one => one.Column == column) is { Column: not null } given ? given.Value is { } value ? $"'{value}'" : "NULL" : column;

        return new[] { ("index_rule_trade", "candidate"), ("trade_fill", "owner") }
            .Select(copy => $"INSERT INTO {copy.Item1} SELECT {string.Join(", ", Query(store, $"SELECT name FROM pragma_table_info('{copy.Item1}');").Select(Of))} FROM {copy.Item1} WHERE {copy.Item2} = '{live}' AND ticker = 'DRIB';");
    }

    static Task<RegistrationOutcome> StoppedBy(TemporaryStore store, DateTimeOffset at, bool byItself, params TestToStop[] tests) =>
        new CandidateRegistrar(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile).StopTestsAsync(tests, byItself, "stopping-" + Guid.NewGuid());

    static async Task<(int Code, string Said, string Error)> StopVerbAt(TemporaryStore store, DateTimeOffset at, string list, params string[] args)
    {
        using var folder = new TemporaryDirectory();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var file = Path.Combine(folder.Path, "tests.list");

        await File.WriteAllTextAsync(file, list);

        return (await StopTestsVerb.RunAsync([StopTestsVerb.Name, StopTestsVerb.ListParameter, file, .. args], FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, output, error), output.ToString(), error.ToString());
    }

    // A list with one name wrong stops none of them, each wrong in its own way, and one with every name right stops them at one instant,
    // its own words kept as each one's reason and nothing removed.
    [Fact]
    public async Task TestsAreStoppedTogetherAtOneInstantAndAListWithOneNameWrongStopsNone()
    {
        using var store = await TestsBesideTheirRule();
        var live = LiveRuleOf(NewsOrders.Single(order => order.Ticker == "DRIB"));
        var (ran, waited) = (new TestToStop(TestThatRan, WhyItStopped), new TestToStop(TestThatWaited, "Its rule has no room for it."));

        string Stood() => string.Join(' ', Scalar(store, "SELECT COUNT(*) FROM candidate_register;"), Scalar(store, "SELECT COUNT(*) FROM waiting_variant_stop;"));

        var before = Stood();

        foreach (var (tests, said) in new (TestToStop[], string)[]
        {
            ([], "no test was named"),
            ([ran, waited, ran], $"'{TestThatRan}' is named twice"),
            ([ran, new(live, WhyItStopped)], $"'{live}' is the rule itself and no test of it"),
            ([waited, ran with { Why = " " }], $"'{TestThatRan}' gives no reason"),
            ([ran, new("a test nobody registered", WhyItStopped)], "'a test nobody registered' is no test that runs or waits"),
        })
        {
            var refused = await StoppedBy(store, TestsStoppedAt, byItself: false, tests);

            Assert.Equal(CandidateRegistrar.Refused, refused.Outcome);
            Assert.StartsWith(said, refused.Detail, StringComparison.Ordinal);
            Assert.Equal(before, Stood());
        }

        // Stopped by their own rule, both keep that they were.
        using var alone = store.Copy();

        Assert.Equal("1 test(s) that ran and 1 that waited stopped by their own rule at one instant", (await StoppedBy(alone, TestsStoppedAt, byItself: true, ran, waited)).Detail);
        Assert.Equal(["1|1"], FamilyRows(alone, "SELECT waiting_id || '|' || by_itself FROM waiting_variant_stop;"));
        Assert.Equal((TestThatRan, WhyItStopped, true), StoppedTests.In(await new PaperReads(alone.DatabaseFile).RegisteredCandidatesAsync(), TestsStoppedAt) is [var itself] ? (itself.Candidate, itself.Why, itself.ByItself) : default);

        var stopped = await StoppedBy(store, TestsStoppedAt, byItself: false, ran, waited);

        Assert.Equal((CandidateRegistrar.TestsStopped, "1 test(s) that ran and 1 that waited stopped on the operator's word at one instant"), (stopped.Outcome, stopped.Detail));
        Assert.Equal(
            [$"{TestThatRan}|retired|{TestThatRan}|2027-01-07T02:00:00Z|test stopped on the operator's word: {WhyItStopped}"],
            FamilyRows(store, "SELECT candidate || '|' || event || '|' || retires || '|' || registered_at || '|' || evidence FROM candidate_register ORDER BY id DESC LIMIT 1;"));
        Assert.Equal(["1|2027-01-07T02:00:00Z|0|Its rule has no room for it."], FamilyRows(store, "SELECT waiting_id || '|' || stopped_at || '|' || by_itself || '|' || why FROM waiting_variant_stop;"));
        Assert.Equal(["1|3"], FamilyRows(store, "SELECT (SELECT COUNT(*) FROM waiting_variant) || '|' || (SELECT COUNT(*) FROM waiting_variant_trade);"));
        Assert.Equal(["2"], FamilyRows(store, $"SELECT CAST(rows_written AS TEXT) FROM run_log WHERE outcome = '{CandidateRegistrar.TestsStopped}';"));

        // The one reading of the register that every page and the closing take.
        var register = await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync();

        Assert.Equal(
            [new StoppedTest(TestThatRan, EvaluatorOf(NewsOrders.Single(order => order.Ticker == "DRIB")), TestsStoppedAt, WhyItStopped, false)],
            StoppedTests.In(register, TestsStoppedAt));
        Assert.Empty(StoppedTests.In(register, TestsStoppedAt.AddSeconds(-1)));
        Assert.Equal(OrderThirdDay, StoppedTests.ClosesOn(StoppedTests.In(register, TestsStoppedAt)[0]));
        Assert.Equal([TestThatRan], RunningSettings.Of(register, TestsStoppedAt).Single(one => one is { Index: "MID", Strategy: DriftRule.Name }).StoppedTests);

        // Registered again under its name it is stopped no more.
        var again = register.First(row => row.Candidate == TestThatRan) with { Id = register.Max(row => row.Id) + 1, RegisteredAt = TestsStoppedAt.AddDays(1) };

        Assert.Empty(StoppedTests.In([.. register, again], TestsStoppedAt.AddDays(1)));
        Assert.Single(StoppedTests.In([.. register, again], TestsStoppedAt.AddHours(23)));

        // A test stopped is no test to stop again; one its own rule stopped says so; and a retirement for any other reason stops no test.
        Assert.Contains("is no test that runs or waits", (await StoppedBy(store, TestsStoppedAt.AddMinutes(1), byItself: false, ran)).Detail, StringComparison.Ordinal);
        Assert.Contains("is no test that runs or waits", (await StoppedBy(store, TestsStoppedAt.AddMinutes(1), byItself: false, waited)).Detail, StringComparison.Ordinal);
        Assert.Equal("why it did", StoppedTests.WhyOf(CandidateFamily.Retired, StoppedTests.ByItsRule + "why it did"));
        Assert.Null(StoppedTests.WhyOf(CandidateFamily.Retired, "the operator's word"));
        Assert.Null(StoppedTests.WhyOf(CandidateFamily.Registered, StoppedTests.ByTheOperator + "why it did"));
        Assert.Null(StoppedTests.WhyOf(CandidateFamily.Retired, null));
    }

    // A list as a person writes it: by the name the page gives a test or by its address, read back with nothing stopped until the word is
    // given, and refused whole where a line names no test, two of one name, or not four things.
    [Fact]
    public async Task AListOfTestsIsReadByTheNamesThePageGivesThemAndStopsNothingWithoutTheWord()
    {
        using var store = await TestsBesideTheirRule();
        const string list = "# the tests to stop\n\n400 | drift | Needs higher volume | " + WhyItStopped + "\n400 | drift | waiting-1 | Its rule has no room for it.\n";

        string Stood() => string.Join(' ', Scalar(store, "SELECT COUNT(*) FROM candidate_register WHERE event = 'retired';"), Scalar(store, "SELECT COUNT(*) FROM waiting_variant_stop;"));

        var read = await StopVerbAt(store, TestsStoppedAt, list);

        Assert.Equal((0, string.Empty, "0 0"), (read.Code, read.Error, Stood()));
        Assert.Contains($"  Strong earnings on the S&P 400: Needs higher volume. {WhyItStopped}", read.Said, StringComparison.Ordinal);
        Assert.Contains(", which waits for a place. Its rule has no room for it.", read.Said, StringComparison.Ordinal);
        Assert.Contains("stop-tests: 1 test(s) that run and 1 that wait for a place would be stopped, and nothing was. Give '--word' to stop them.", read.Said, StringComparison.Ordinal);

        foreach (var (line, said) in new[]
        {
            ("400 | drift | Needs higher volume", "line 5 does not give an index, a strategy, a test and why, split by '|'"),
            ("400 | drift | Needs higher volume |", "line 5 does not give an index, a strategy, a test and why, split by '|'"),
            ("400 | breakout | Needs higher volume | why", "line 5: no test of breakout on 400 is called 'Needs higher volume'"),
            ("500 | drift | Needs higher volume | why", "line 5: no test of drift on 500 is called 'Needs higher volume'"),
            ("400 | drift | Needs lower volume | why", "line 5: no test of drift on 400 is called 'Needs lower volume'"),
            ($"400 | drift | {KeyThatRan} | why", $"'{TestThatRan}' is given twice"),
        })
        {
            var wrong = await StopVerbAt(store, TestsStoppedAt, list + line + "\n", StopTestsVerb.Word);

            Assert.Equal((1, "0 0"), (wrong.Code, Stood()));
            Assert.Contains("stop-tests: " + said, wrong.Error, StringComparison.Ordinal);
            Assert.Contains("stop-tests: nothing was stopped.", wrong.Error, StringComparison.Ordinal);
        }

        Assert.Contains("it names no test", (await StopVerbAt(store, TestsStoppedAt, "# nothing\n", StopTestsVerb.Word)).Error, StringComparison.Ordinal);

        // A second test that asks the same as the first is told apart from it, so the name neither stands under any more is refused, and so
        // is an address two share; and the one that waited, registered since under its own name, waits no more and is read as one that runs.
        using var more = store.Copy();

        string Registered(int id, string name, IReadOnlyDictionary<string, double> settings) => RowOf(
            "candidate_register",
            ("id", id), ("candidate", name), ("rule", DriftRule.Name), ("test", "constructed"), ("evaluator", EvaluatorOf(NewsOrders.Single(order => order.Ticker == "DRIB"))), ("parameters", CandidateEvaluator.Write(settings)),
            ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2026-12-20T20:00:00Z"));

        more.Execute(Registered(983, "a stronger mid earnings, asked again", StrongAsItRuns(3)));
        Assert.Contains("stop-tests: line 3: no test of drift on 400 is called 'Needs higher volume'", (await StopVerbAt(more, TestsStoppedAt, list)).Error, StringComparison.Ordinal);

        using (var shared = store.Copy())
        {
            var alike = TestThatRan.Replace(',', ';');

            Assert.Equal(KeyThatRan, RuleRegister.Slug(alike));
            shared.Execute(Registered(983, alike, StrongAsItRuns(3)));
            Assert.Contains($"tests of drift on 400 are called '{KeyThatRan}', so give the address of one: {KeyThatRan}", (await StopVerbAt(shared, TestsStoppedAt, $"400 | drift | {KeyThatRan} | why\n")).Error, StringComparison.Ordinal);
        }

        more.Execute(Registered(984, TestThatWaited, new Dictionary<string, double>(StrongAsItRuns(2), StringComparer.Ordinal) { ["plan_range_floor"] = 2 }));
        Assert.Contains("line 1: no test of drift on 400 is called 'waiting-1'", (await StopVerbAt(more, TestsStoppedAt, "400 | drift | waiting-1 | why\n")).Error, StringComparison.Ordinal);
        var stopped = await StopVerbAt(store, TestsStoppedAt, list, StopTestsVerb.Word);

        Assert.Equal((0, string.Empty, "1 1"), (stopped.Code, stopped.Error, Stood()));
        Assert.Contains("stop-tests: 1 test(s) that run and 1 that wait for a place stopped.", stopped.Said, StringComparison.Ordinal);
    }

    // The columns that name a rule and hold no row a page could draw a stopped test by, each with why.
    static readonly (string Why, string[] Columns)[] NamesNoTest =
    [
        ("the rule that runs, and no test of it", ["book_record.rule", "forming_row.rule"]),
        ("what a rule or a setting does, in words", ["decision_card.rule", "long_setup.rule", "rule_record.rule", "setup.rule"]),
        ("which of two rules an evening was drawn by", ["list_rule.rule"]),
        ("the five rules a price level is found by", ["rule_version.rule", "version_block.rule", "version_score.rule"]),
        ("the idea a test began as, whose card leaves it out by the register", ["survivor_state.candidate"]),
        ("a test that waits, whose stop is a row of its own", ["waiting_variant.candidate"]),
    ];

    // Every column of the store that could name a test is one a stopped test's rows are left out by, or stands above with why it names
    // none; and in each such table a row under a stopped test's name is read by no page, one under its rule's name still is, and the
    // store keeps both.
    [Fact]
    public void EveryTableThatNamesATestLeavesOutTheRowsOfAStoppedOne()
    {
        using var store = new TemporaryStore().Migrated();
        string[] naming =
        [
            .. FamilyRows(store, "SELECT held.name || '.' || own.name FROM pragma_table_list held JOIN pragma_table_info(held.name) own WHERE held.schema = 'main' AND held.type = 'table' AND held.name NOT LIKE 'sqlite_%' AND own.name IN ('candidate', 'rule', 'owner');")
                .Where(column => column != "candidate_register.rule")
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(naming, PaperReads.NamesItsRule.Select(table => $"{table.Key}.{table.Value}").Concat(NamesNoTest.SelectMany(group => group.Columns)).Order(StringComparer.Ordinal));

        const string itsRule = "the live MID drift rule";
        const string ranOn = "as it ran on beside the one in its place";
        var at = 0;

        store.Execute(string.Join("\n",
        [
            "PRAGMA ignore_check_constraints = 1;", "PRAGMA foreign_keys = 0;", "BEGIN;",
            .. PaperReads.NamesItsRule.SelectMany(table => new[] { TestThatRan, ranOn, itsRule }.Select(name => AnyRow(table.Key, ColumnsHeldBy(store, table.Key), ++at, [(table.Value, name)]))),
            "COMMIT;",
        ]));

        string[] Read(Func<Microsoft.Data.Sqlite.SqliteConnection> open)
        {
            using var reader = open();

            return
            [
                .. PaperReads.NamesItsRule.Select(table =>
                {
                    using var command = reader.CreateCommand();

                    command.CommandText = $"SELECT group_concat({table.Value}, ' and ') FROM (SELECT {table.Value} FROM {table.Key} ORDER BY {table.Value});";

                    return $"{table.Key}: {command.ExecuteScalar()}";
                }),
            ];
        }

        string[] whole = [.. PaperReads.NamesItsRule.Select(table => $"{table.Key}: {TestThatRan} and {ranOn} and {itsRule}")];
        var running = new RunningSetting("MID", DriftRule.Name, new DateOnly(2000, 1, 1)) { StoppedTests = [TestThatRan] };

        using (RunningSettings.Use([running]))
        {
            Assert.Equal(PaperReads.NamesItsRule.Select(table => $"{table.Key}: {ranOn} and {itsRule}"), Read(() => OpenedWithoutTheStopped(store)));
        }

        // A version that ran on beside the one in its place is left out with the tests stopped, and what is held says both, since a page kept
        // from before a stop is told from one drawn after it by that.
        using (RunningSettings.Use([running with { RanOn = new RanOnRule(ranOn, itsRule, new DateOnly(2000, 1, 1), null) }]))
        {
            Assert.Equal(PaperReads.NamesItsRule.Select(table => $"{table.Key}: {itsRule}"), Read(() => OpenedWithoutTheStopped(store)));
            Assert.EndsWith($" after {ranOn} without {TestThatRan}", RunningSettings.Key, StringComparison.Ordinal);
        }

        Assert.Equal(whole, Read(() => OpenedWithoutTheStopped(store)));
        Assert.True(whole.Length > 20, $"{whole.Length} tables name a test, expected over 20.");
    }

    // By hand: the test's 204 DRIB bought at $49.00 are sold at the $52.00 the 7th opened at, $612 made less the $12.90 the round trip
    // costs, $599; its rule made $1,224 less the same, $1,211, over the same days. Its order for DIPB is cancelled. The rule's own sale of
    // the 6th stays as it was, and a second closing finds nothing left.
    [Fact]
    public async Task WhatAStoppedTestHoldsIsSoldAtTheNextOpenAndItsAccountStandsBesideItsRules()
    {
        using var store = await TestsBesideTheirRule();
        var live = LiveRuleOf(NewsOrders.Single(order => order.Ticker == "DRIB"));

        string Rule() => string.Join('\n', FamilyRows(store, $"SELECT quote(ended_on) || quote(result) || quote(plan) FROM index_rule_trade WHERE candidate = '{live}' AND ticker = 'DRIB';")
            .Concat(FamilyRows(store, $"SELECT quote(filled_on) || quote(fill) || quote(sold_on) || quote(sale) || quote(result) || quote(reason) FROM trade_fill WHERE owner = '{live}' AND ticker = 'DRIB';")));

        var before = Rule();

        await StoppedBy(store, TestsStoppedAt, byItself: false, new TestToStop(TestThatRan, WhyItStopped), new TestToStop(TestThatWaited, "Its rule has no room for it."));
        TradedEach(store, OrderThirdDay, ticker => ticker == "DRIB" ? 52m : NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m);

        var closed = await ClosedOn(store, OrderThirdDay);

        Assert.Null(closed.Fault);
        Assert.Empty(closed.Counts);
        Assert.Equal((new StoppedCount(OrderThirdDay, 1, 1), 2), (closed.Tests, closed.Closed));
        Assert.Equal("of the tests stopped, 1 sold at the first open from 2027-01-07 and 1 waiting order(s) cancelled", ReplacedClosing.Detail(closed));
        Assert.Equal(before, Rule());
        Assert.Equal(["2027-01-07|52"], FamilyRows(store, $"SELECT sold_on || '|' || CAST(CAST(sale AS REAL) AS INTEGER) FROM trade_fill WHERE owner = '{TestThatRan}' AND ticker = 'DRIB';"));
        Assert.Equal(ReplacedClosed.Nothing.Closed, (await ClosedOn(store, OrderThirdDay)).Closed);

        await NightWorked(store, OrderThirdDay);

        var reads = new PaperReads(store.DatabaseFile);
        var register = await reads.RegisteredCandidatesAsync();
        var test = Assert.Single(OlderVersions.TestsOf(register, "MID", DriftRule.Name, TestsStoppedAt.AddDays(1)));

        Assert.Empty(OlderVersions.TestsOf(register, "MID", DriftRule.Name, TestsStoppedAt.AddSeconds(-1)));
        Assert.Empty(OlderVersions.TestsOf(register, "SML", DriftRule.Name, TestsStoppedAt.AddDays(1)));
        Assert.Equal((OrderPickNight, OrderSecondDay, OrderSecondDay, OrderThirdDay), (test.From, test.Until, test.Stopped, test.ClosedAt));
        Assert.Equal((KeyThatRan, "Needs higher volume", WhyItStopped, false), (test.Test!.Key, test.Test.Line.Name, test.Test.Why, test.Test.ByItself));
        Assert.Equal(["Volume at least 2 times usual"], test.Test.Line.RuleSays);
        Assert.Equal(["Volume at least 3 times"], test.Test.Line.SaysWhole);

        var account = await WithNothingLeftOut(() => OlderVersions.AccountAsync(reads, test, OlderStart, OrderThirdDay));

        Assert.Equal([("DRIB", 204, false, true)], HeldBy(account));
        Assert.Equal(["DIPB"], account.Cancelled);
        Assert.Equal((OrderThirdDay, 599m), (account.Through, decimal.Round(account.Statement.Made)));
        Assert.Equal((1_211m, OrderPickNight), (decimal.Round(account.RuleMade!.Value), account.RuleFrom));

        // The next day its rule buys DRIB again at $52.00, on an order of the 6th, and it closes at $60.00: the test's last day is the 7th, so
        // both are told to there.
        var dayAfter = OrderThirdDay.AddDays(1);

        store.Execute(string.Join("\n", DribCopied(store, live, ("session_date", Day(OrderSecondDay)), ("ended_on", null), ("result", null), ("filled_on", Day(dayAfter)), ("fill", "52"), ("sold_on", null), ("sale", null), ("reason", null))));
        TradedEach(store, dayAfter, _ => 60m);

        var later = await WithNothingLeftOut(() => OlderVersions.AccountAsync(reads, test, OlderStart, dayAfter));

        Assert.Equal((OrderThirdDay, 599m, 1_211m), (later.Through, decimal.Round(later.Statement.Made), decimal.Round(later.RuleMade!.Value)));

        // Its rule given other settings a day after the stop, and a second test of it stopped an hour after the first: the newest stop is told
        // first, and each beside the rule as it stood when it stopped.
        var (ran, rule) = (register.First(row => row.Candidate == TestThatRan), register.Last(row => row.Candidate == live && row.Event == CandidateFamily.Registered));
        var id = register.Max(row => row.Id);
        CandidateRow[] since =
        [
            .. register,
            ran with { Id = id + 1, Candidate = "a second test", Parameters = CandidateEvaluator.Write(StrongAsItRuns(4)) },
            ran with { Id = id + 2, Candidate = "a second test", Event = CandidateFamily.Retired, Retires = "a second test", RegisteredAt = TestsStoppedAt.AddHours(1), Evidence = StoppedTests.ByTheOperator + WhyItStopped },
            rule with { Id = id + 3, RegisteredAt = TestsStoppedAt.AddDays(1), Parameters = CandidateEvaluator.Write(StrongAsItRuns(5)) },
        ];

        Assert.Equal(
            ["a second test: Volume at least 2 times usual", $"{TestThatRan}: Volume at least 2 times usual"],
            OlderVersions.TestsOf(since, "MID", DriftRule.Name, TestsStoppedAt.AddDays(3)).Select(one => one.Candidate + ": " + Assert.Single(one.Test!.Line.RuleSays)));

        // The one that waited is told beside the rule it waited on, and no test it can be told beside is none.
        var waited = OlderVersions.WaitedOf(register, 1, TestThatWaited, live, new Dictionary<string, double> { ["plan_range_floor"] = 2 }, OrderPickNight, TestsStoppedAt, "Its rule has no room for it.", byItself: false);

        Assert.Equal(("waiting-1", DriftRule.Name, "MID", OrderPickNight, OrderSecondDay, OrderSecondDay), (waited!.Key, waited.Strategy, waited.Index, waited.From, waited.Until, waited.Stopped));
        Assert.Null(OlderVersions.WaitedOf(register, 1, TestThatWaited, "a rule nobody runs", new Dictionary<string, double>(), OrderPickNight, TestsStoppedAt, "why", byItself: false));
    }

    public partial class OrderNewsPages
    {
        const string RunningTestsAt = "paper/running?universe=400&of=drift";

        const string OlderTestAt = "paper/older?universe=400&of=drift&test=" + KeyThatRan;

        const string OlderWaitedAt = "paper/older?universe=400&of=drift&test=waiting-1";

        // The page of older versions draws each of the two with why it stopped and its result, and no other page draws, names or counts
        // either; and each planted on another page is found.
        [Fact]
        public async Task AStoppedTestStandsOnTheOlderVersionsPageAloneWithWhyItStoppedAndItsResultBesideItsRules()
        {
            using var store = await TestsBesideTheirRule();
            var before = (await MarkupAt(store, InNewYork(OrderSecondDay, 20, 55), RunningTestsAt))[RunningTestsAt];

            Assert.Contains($"data-running-test=\"{KeyThatRan}\"", before, StringComparison.Ordinal);
            // The AI stock picker's own test is the other of the two that run.
            Assert.Contains(" 2 tests and 1 waiting. ", TextOf(before), StringComparison.Ordinal);

            await StoppedBy(store, TestsStoppedAt, byItself: false, new TestToStop(TestThatRan, WhyItStopped), new TestToStop(TestThatWaited, "Its rule has no room for it."));
            TradedEach(store, OrderThirdDay, ticker => ticker == "DRIB" ? 52m : NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m);
            await ClosedOn(store, OrderThirdDay);
            await NightWorked(store, OrderThirdDay);

            // Copied before a page is drawn, since each page drawn leaves a row of its own on the run log.
            using var never = store.Copy();

            var at = InNewYork(OrderThirdDay, 21, 30);
            string[] others = [RunningTestsAt, "paper/running?universe=400&of=waiting", "home?universe=400", "tonight?universe=400", "paper/orders?universe=400", "paper/accounts?universe=400", "paper/closed?universe=400", "paper/rule/drift?universe=400", "chart/DRIB?universe=400"];
            var pages = await MarkupAt(store, at, [.. others, OlderTestAt, OlderWaitedAt, "paper/older?universe=400&of=drift", "run?universe=400"]);

            Assert.Contains(" 1 test and 0 waiting. ", TextOf(pages[RunningTestsAt]), StringComparison.Ordinal);

            var said = TextOf(pages[OlderTestAt]);

            Assert.All(
                new[]
                {
                    "Closed experiment", "Needs higher volume, a test of Strong earnings on the S&P 400", "It ended up $599", "has no stored close for those days", "Beside its rule, over the same days", "$101,211",
                    "You stopped it on 6 Jan 2027", "Volume at least 2 times usual.", "Volume at least 3 times.", WhyItStopped,
                    "Its trades were sold at the open on 7 Jan 2027, and its waiting orders were cancelled.", "Closed because you stopped the test, sold at the open",
                    "1 of its orders was still waiting when you stopped it, DIPB. It was cancelled.",
                },
                words => Assert.True(said.Contains(words, StringComparison.Ordinal), $"\"{words}\" is not on it: {said}"));
            Assert.Equal([], SiteSweep.OlderAdds(pages[OlderTestAt]));

            // The one choice marked in the list of versions and tests is the one the page draws.
            static string[] Chosen(string page) =>
                [.. System.Text.RegularExpressions.Regex.Matches(System.Text.RegularExpressions.Regex.Match(page, "<select data-goto data-older-pick=\"version\".*?</select>").Value, "<option value=\"[^\"]*test=([^\"&]+)\" selected>").Select(match => match.Groups[1].Value)];

            Assert.Equal([KeyThatRan], Chosen(pages[OlderTestAt]));
            Assert.Equal(["waiting-1"], Chosen(pages[OlderWaitedAt]));

            // The one that never ran holds no account, so it is told in what $1 risked came to: (2.0 - 1.0) / 2 against (1.0 + 2.0 - 1.0) / 3.
            var followed = TextOf(pages[OlderWaitedAt]);

            Assert.All(
                new[] { "It never started.", "It did worse than its rule", "its 2 trades came to +$0.50 on average", "The rule's 3 trades on the same orders came to +$0.67.", "It left out 1 stock the rule bought", "Its rule has no room for it." },
                words => Assert.True(followed.Contains(words, StringComparison.Ordinal), $"\"{words}\" is not on it: {followed}"));
            Assert.Equal([], SiteSweep.OlderAdds(pages[OlderWaitedAt]));

            // Both are offered by their names, so the sweep of every page opens each.
            var offered = SiteSweep.OlderPicks(pages["paper/older?universe=400&of=drift"]);

            Assert.Contains(SiteCopy.Canonical(SinglePageApp.OlderTestAddress(Universes.Mid, DriftRule.Name, KeyThatRan)), offered);
            Assert.Contains(SiteCopy.Canonical(SinglePageApp.OlderTestAddress(Universes.Mid, DriftRule.Name, "waiting-1")), offered);

            var rule = SiteSweep.OlderRule.Of(await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync(), at);

            Assert.Equal([(TestThatRan, KeyThatRan)], rule.Tests);
            Assert.All(others.Append("run?universe=400"), page => Assert.Equal([], SiteSweep.OlderElsewhere("#/" + page, pages[page], rule)));

            // Each other page is word for word what it would be had neither ever been entered: a copy of the store with every row of the two
            // taken out draws the same, and the rule's own DRIB stands on it.
            never.Execute(string.Join("\n",
            [
                .. FamilyRows(never, "SELECT name FROM sqlite_master WHERE type = 'trigger';").Select(trigger => $"DROP TRIGGER {trigger};"),
                .. PaperReads.NamesItsRule.Select(table => $"DELETE FROM {table.Key} WHERE {table.Value} = '{TestThatRan}';"),
                "DELETE FROM waiting_variant_trade; DELETE FROM waiting_variant_stop; DELETE FROM waiting_variant;",
            ]));

            var without = await MarkupAt(never, at, others);

            Assert.All(others, page => Assert.True(pages[page] == without[page], $"{page} reads otherwise: {FirstApart(pages[page], without[page])}"));
            Assert.Contains("DRIB", pages["paper/closed?universe=400"], StringComparison.Ordinal);

            const string accounts = "#/paper/accounts?universe=400";
            var clean = pages["paper/accounts?universe=400"];

            foreach (var (planted, found) in new[]
            {
                ($"<tr data-running-test=\"{KeyThatRan}\"></tr>", $"it draws a test that is stopped, {KeyThatRan}"),
                ($"<a href=\"#/paper/account/{KeyThatRan}?universe=400\">its account</a>", $"it draws a test that is stopped, {KeyThatRan}"),
                ($"<p>{TestThatRan} ran here.</p>", $"it names a test that is stopped, {TestThatRan}"),
                ($"<a href=\"#/paper/older?universe=400&amp;of=drift&amp;test={KeyThatRan}\">older</a>", $"it links an older version, #/paper/older?universe=400&of=drift&test={KeyThatRan}"),
            })
            {
                Assert.Equal([found], SiteSweep.OlderElsewhere(accounts, clean + planted, rule));
            }
        }
    }
}
