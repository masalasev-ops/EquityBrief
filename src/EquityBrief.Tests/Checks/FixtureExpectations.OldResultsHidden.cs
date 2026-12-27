using System.Globalization;

using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Ledger;

using Microsoft.Data.Sqlite;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What the tests over past years found before they traded as the live orders do, under settings a strategy no longer runs, or counting
// stored past setups worked before either: read by no page and whole in the store. Every table the writers of those results write is read
// without the old ones or stands here with why it is read whole; each such table's rows are held to the instant they were worked; what a
// card copied, to the result it copied; and when new ones come, to the run log.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
public partial class FixtureExpectations
{
    // What those writers write besides, and what else the tests are made of, by why it is read whole.
    static readonly (string Why, string[] Tables)[] ReadWholeOfAPastTest =
    [
        ("the past setups and readings a test counts", [
            "check_settled", "departed_setup", "ledger_reading", "long_outlier", "long_setup", "session_reading", "session_reading_year", "setup", "setup_night"]),
        ("an idea in its own words, whose result stands in the notebook alone", ["loop_idea", "picker_rule_ask", "research_ask", "research_idea"]),
        ("a change on paper, and what it has bought", ["survivor", "survivor_state", "waiting_variant"]),
        ("the tool's own nights", ["judge_ask", "judge_pick", "judge_pin", "judge_run", "picker_draw", "picker_version_event", "rule_version", "version_block", "version_score"]),
        ("a revision's own trades on paper, and which run worked each line of the sums", ["verdict_basis", "verdict_revision"]),
        ("a rule's record, drawn by a card alone from the copy of it the card holds", ["rule_record"]),
        ("the Treasury's bill", ["treasury_bill"]),
    ];

    // The past setups as the run log of the constructed store has them: the S&P 500's worked again since the tests were corrected in both
    // parts, the S&P 400's from 2019 alone, and the S&P 600's in neither; and those from 2019 once more a month later.
    static readonly PastResultsHeld WorkedAgain = new(
        [
            new("GSPC", [InUtc("2027-01-03T12:00:00Z"), InUtc("2027-02-06T12:00:00Z")], [InUtc("2027-01-05T12:00:00Z")]),
            new("MID", [InUtc("2027-01-04T12:00:00Z"), InUtc("2027-02-06T12:00:00Z")], [InUtc("2026-11-28T12:00:00Z")]),
            new("SML", [InUtc("2026-12-05T12:00:00Z")], []),
        ],
        new ComingResults(new(2027, 3, 6), null, Came: true));

    // The S&P 400's Breakout registered at other settings on 5 January, at 10 pm in New York.
    static RunningSetting[] BreakoutChanged =>
        [.. EverySetting.Select(one => (one.Index, one.Strategy) == ("MID", BreakoutRule.Name) ? one with { From = new(2027, 1, 6), Registered = InUtc("2027-01-06T03:00:00Z") } : one)];

    // From when a result counts there, worked out by hand: the first time its past setups were worked since the tests were corrected and
    // its strategy's settings registered, and none where they were not. A result that names no index is of all three.
    static DateTimeOffset? CountsByHand(string? index, string? strategy, PastSetupsRead over) => (index, strategy, over) switch
    {
        ("MID" or null, BreakoutRule.Name, PastSetupsRead.None) => InUtc("2027-01-06T03:00:00Z"),
        (_, _, PastSetupsRead.None) => InUtc("2026-12-27T05:00:00Z"),
        ("GSPC", _, PastSetupsRead.Since2019) => InUtc("2027-01-03T12:00:00Z"),
        ("GSPC", _, _) => InUtc("2027-01-05T12:00:00Z"),
        ("MID", BreakoutRule.Name, PastSetupsRead.Since2019) => InUtc("2027-02-06T12:00:00Z"),
        ("MID", _, PastSetupsRead.Since2019) => InUtc("2027-01-04T12:00:00Z"),
        _ => null,
    };

    const string ThePicker = "the AI stock picker's running version";

    // Which stored past setups each table's results count, by hand from what works each: the rows of the test below are laid by what the
    // source states of its table, so it cannot see one stated wrongly.
    static readonly (PastSetupsRead Over, string Tables)[] PastSetupsCounted =
    [
        (PastSetupsRead.None, "book_record decision_card.record long_reading long_search loop_pooled loop_rule loop_rule_unit loop_rule_year loop_run notebook partner_cell partner_run "
            + "picker_past_case picker_rule picker_version promotion_case promotion_case_words review stop_day sweep_answer take_profit_day "
            + "verdict_account verdict_market verdict_trade verdict_week verdict_year"),
        (PastSetupsRead.Since2019, "decision_card.score_rank ledger_summary loop_alarm loop_finding loop_link loop_model loop_proposal loop_reading loop_reference loop_test notebook release_answer_edge"),
        (PastSetupsRead.To2018, "research_failure"),
        (PastSetupsRead.Both, "buy_range_width decision_card.alternative fill_odds notebook plan_odds plan_point review"),
    ];

    // What makes a row a past test's, and what makes one none, where a table holds both.
    static ((string Column, object? Value)[] Tested, (string Column, object? Value)[]? OfNoTest) RowsOfATest(PaperReads.PastResults rows) => (rows.Table, rows.Over) switch
    {
        ("notebook", PastSetupsRead.None) => ([("source", "the picker"), ("family", "every member"), ("tested_on", "2026-12-24")], [("source", "the picker"), ("family", "every member")]),
        ("notebook", PastSetupsRead.Since2019) => ([("source", "the monthly run"), ("tested_on", "2026-12-24")], [("source", "the monthly run")]),
        ("notebook", _) => ([("source", "the researcher"), ("tested_on", "2026-12-24")], [("source", "the operator")]),
        ("research_failure", _) => ([("population", "early")], [("population", "live")]),
        ("review", PastSetupsRead.None) => ([("family", ThePicker)], null),
        ("stop_day", _) => ([], [("family", "picker")]),
        (var table, _) when table.StartsWith("verdict_", StringComparison.Ordinal) => ([("half", "long")], [("half", "live")]),
        _ => ([], null),
    };

    static string WorkedAt(PaperReads.StatedBy form, DateTimeOffset at, string named) => form switch
    {
        PaperReads.StatedBy.Run => named + at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture),
        PaperReads.StatedBy.Day => Day(SessionZones.NewYorkDay(at)),
        _ => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
    };

    static string[] Column(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        var held = new List<string>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            held.Add(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)!);
        }

        return [.. held];
    }

    [Fact]
    public void EveryTableAPastTestsWriterWritesIsReadWithoutItsOldResultsOrToldWhyItIsReadWhole()
    {
        using var store = new TemporaryStore().Migrated();
        string[] filtered = [.. PaperReads.OfAPastTest.Select(rows => rows.Table).Distinct().Order(StringComparer.Ordinal)];
        var written = StoreWrites.Declared().Where(row => row.Operation == SourceStatements.Insert).ToArray();
        var writers = written.Where(row => filtered.Contains(row.Table)).Select(row => row.Owner).ToHashSet(StringComparer.Ordinal);
        string[] theirs =
        [
            .. written.Where(row => writers.Contains(row.Owner)).Select(row => row.Table)
                .Concat(ReadWholeOfASetting.Single(group => group.Why.StartsWith("past years", StringComparison.Ordinal)).Tables)
                .Distinct().Order(StringComparer.Ordinal),
        ];

        Assert.True(writers.Count > 20, $"{writers.Count} writers of a past test's results, expected over 20.");
        Assert.True(filtered.Length > 38, $"{filtered.Length} tables hold a past test's results, expected over 38.");
        Assert.Equal(theirs, filtered.Concat(ReadWholeOfAPastTest.SelectMany(group => group.Tables)).Order(StringComparer.Ordinal));

        using var held = OldResults.Use(WorkedAgain);
        using var reader = OpenedWithoutTheStopped(store);

        Assert.Equal(filtered, Column(reader, $"SELECT name FROM temp.sqlite_master WHERE type = 'view' AND name <> '{PaperReads.LeftOut}' ORDER BY name;"));
    }

    // For each index and strategy a table names, a row worked a second before its results count and one at that instant, or one of a month
    // later where the past setups it counts are too old for any to; a run no name dates; and, where a table holds other rows, one of no
    // test worked years before.
    [Fact]
    public void AResultOfPastYearsCountsFromTheInstantItsTestAndItsSettingsAndTheSetupsItReadAllStandAndTheStoreKeepsEveryOne()
    {
        using var store = new TemporaryStore().Migrated();
        var laid = new Dictionary<string, List<(long Row, string? Index, bool Kept)>>(StringComparer.Ordinal);
        var rows = new List<string> { "PRAGMA ignore_check_constraints = 1;", "PRAGMA foreign_keys = 0;", "BEGIN;" };
        var at = 0;

        foreach (var table in PaperReads.OfAPastTest.Where(table => table.Copied is null))
        {
            var columns = ColumnsHeldBy(store, table.Table);
            var (tested, ofNoTest) = RowsOfATest(table);
            var row = laid.TryGetValue(table.Table, out var of) ? of : laid[table.Table] = [];

            bool Holds(string column) => columns.Any(held => held.Name == column);

            object? OfItsType(string column) => columns.Single(held => held.Name == column).Type switch { "INTEGER" => 7, "REAL" => 0.7, _ => "a result" };

            void Add(string? index, string? strategy, string worked, bool kept, (string Column, object? Value)[] own)
            {
                var cells = new Dictionary<string, object?>(StringComparer.Ordinal) { [Holds("id") ? "id" : "rowid"] = ++at, [table.Worked] = worked };

                // A row listed under a strategy's earlier settings is out by that alone, so each here is of a night since.
                foreach (var listed in PaperReads.OfASetting.Where(one => one.Table == table.Table))
                {
                    cells[listed.Listed] = "2027-03-01";
                }

                foreach (var (column, value) in new (string, object?)[] { ("index_code", index), ("family", strategy) }.Where(cell => cell.Item2 is not null).Concat(table.Emptied.Select(column => (column, OfItsType(column)))).Concat(own))
                {
                    cells[column] = value;
                }

                rows.Add(AnyRow(table.Table, columns, at, [.. cells.Where(cell => cell.Value is not null).Select(cell => (cell.Key, cell.Value!))]));
                row.Add((at, index, kept));
            }

            foreach (var index in Holds("index_code") ? new string?[] { "GSPC", "MID", "SML" } : [null])
            {
                foreach (var strategy in tested.Any(cell => cell.Column == "family") ? [ThePicker] : Holds("family") ? new string?[] { BreakoutRule.Name, SetupFamilies.Pullback, "another" } : [null])
                {
                    var named = $"test-of-{index}-{strategy}-";

                    if (CountsByHand(index, strategy, table.Over) is { } from)
                    {
                        Add(index, strategy, WorkedAt(table.Form, table.Form == PaperReads.StatedBy.Day ? from.AddDays(-1) : from.AddSeconds(-1), named), kept: false, tested);
                        Add(index, strategy, WorkedAt(table.Form, from, named), kept: true, tested);
                    }
                    else
                    {
                        Add(index, strategy, WorkedAt(table.Form, InUtc("2027-02-01T12:00:00Z"), named), kept: false, tested);
                    }
                }
            }

            if (table.Form == PaperReads.StatedBy.Run)
            {
                Add(Holds("index_code") ? "GSPC" : null, Holds("family") ? SetupFamilies.Pullback : null, "a run of no day", kept: false, tested);
            }

            if (ofNoTest is not null)
            {
                // The sums' line on an account is out by the settings its strategy runs now, whatever test worked it, so theirs is of one
                // that runs none.
                Add("MID", !Holds("family") ? null : PaperReads.OfItsAccount.Contains(table.Table) ? "another" : BreakoutRule.Name, WorkedAt(table.Form, InUtc("2026-10-01T12:00:00Z"), "of-no-test-"), kept: true, ofNoTest);
            }
        }

        rows.Add("COMMIT;");
        store.Execute(string.Join("\n", rows));

        Assert.Equal(
            PastSetupsCounted.SelectMany(group => group.Tables.Split(' ').Select(table => (table, group.Over))),
            PaperReads.OfAPastTest.OrderBy(one => one.Over).Select(one => (one.Copied is null ? one.Table : $"{one.Table}.{one.Emptied[0]}", one.Over)));
        Assert.Equal(40, laid.Count);
        Assert.All(laid, table => Assert.True(table.Value.Any(row => row.Kept) && table.Value.Any(row => !row.Kept), table.Key));

        void Reads(SqliteConnection reader, Func<(long Row, string? Index, bool Kept), bool> kept, string from = "")
        {
            foreach (var (table, held) in laid)
            {
                string[] Of(Func<(long Row, string? Index, bool Kept), bool> which) => [.. held.Where(which).Select(row => row.Row.ToString(CultureInfo.InvariantCulture))];

                string[] emptied = [.. PaperReads.OfAPastTest.Where(one => one.Table == table).SelectMany(one => one.Emptied)];

                Assert.True(Of(emptied.Length == 0 ? kept : _ => true).SequenceEqual(Column(reader, $"SELECT rowid FROM {from}{table} ORDER BY rowid;")), $"{from}{table}");
                Assert.All(emptied, column => Assert.True(Of(kept).SequenceEqual(Column(reader, $"SELECT rowid FROM {from}{table} WHERE \"{column}\" IS NOT NULL ORDER BY rowid;")), $"{from}{table}.{column}"));
            }
        }

        using var running = RunningSettings.Use(BreakoutChanged);

        using (OldResults.Use(WorkedAgain))
        {
            using var reader = OpenedWithoutTheStopped(store);

            Reads(reader, row => row.Kept);
            Reads(reader, _ => true, "main.");
        }

        // The connection its pool hands back is laid again once the S&P 600's past setups have been worked since: its results of a month
        // later count, and no other index's read otherwise.
        var worked = InUtc("2027-01-10T12:00:00Z");

        using (OldResults.Use(WorkedAgain with { Built = [.. WorkedAgain.Built.Take(2), new PastSetupsBuilt("SML", [worked], [worked])] }))
        {
            using var reader = OpenedWithoutTheStopped(store);

            Reads(reader, row => row.Kept || row.Index == "SML" && OfAMonthLater(row.Row));
        }

        // Read by whatever holds no such rule, a page's connection or the worker's, every row stands.
        using (var reader = OpenedWithoutTheStopped(store))
        {
            Reads(reader, _ => true);
        }

        bool OfAMonthLater(long row) => rows.Any(sql => sql.Contains($"VALUES ({row}, '", StringComparison.Ordinal) && (sql.Contains("20270201T120000Z", StringComparison.Ordinal) || sql.Contains("'2027-02-01", StringComparison.Ordinal)));
    }

    // The notebook's rows are dated by the run that worked each, whatever day the test read to: a row filled in later by the run its key
    // names. What a row counts goes by its test: an idea over every stock and a search over the long history none of the stored past setups,
    // so each counts from the day the tests were corrected; the monthly run's those from 2019; and every other test both parts.
    [Fact]
    public void ARowOfTheNotebookCountsByTheRunThatWorkedItAndByThePastSetupsItsTestReads()
    {
        using var store = new TemporaryStore().Migrated();
        var columns = ColumnsHeldBy(store, "notebook");
        var at = 0;

        const string Late = "20270110T120000Z";
        const string Early = "20261207T120000Z";

        // Each row's words say whether it counts: before the S&P 400's past setups to 2018 were worked again, or only after.
        (string Words, string Source, string Family, string Run, string? Key, string Tested)[] rows =
        [
            ("counts: a rule of the picker's own", "the picker", "every member", "local-run-20261227T130000Z-picker-rules", null, "2026-12-24"),
            ("counts: the premium", "the operator", "premium", "idea-test-20261227T130000Z", null, "2026-12-24"),
            ("counts: a ranked group", "the researcher", "book", "idea-test-20261227T130000Z", null, "2026-12-24"),
            ("old: a rule of the picker's own a second before the correction", "the picker", "every member", "local-run-20261227T045959Z-picker-rules", null, "2026-12-24"),
            ("counts: a search by its own walk", "a search over the long history", SetupFamilies.Pullback, "notebook-fill-" + Late, "long_search|long-search-MID-20261227T130000Z|MID|pullback", "2018-12-31"),
            ("old: a search by its own walk in the autumn", "a search over the long history", SetupFamilies.Pullback, "notebook-fill-" + Late, "long_search|long-search-MID-20261109T130000Z|MID|pullback", "2018-12-31"),
            ("counts: the monthly run", "the monthly run", SetupFamilies.Pullback, "loop-test-MID-" + Late, null, "2027-01-10"),
            ("old: the monthly run of the autumn, filled in since", "the monthly run", SetupFamilies.Pullback, "notebook-fill-" + Late, "loop_proposal|loop-test-MID-" + Early + "|MID|pullback|a change", "2027-01-10"),
            ("counts: the monthly run, by its key", "the monthly run", SetupFamilies.Pullback, "notebook-fill-" + Early, "loop_proposal|loop-test-MID-" + Late + "|MID|pullback|a change", "2026-12-07"),
            ("waits: an idea over the strategy's setups", "the researcher", SetupFamilies.Pullback, "idea-test-20270112T130000Z", null, "2027-01-08"),
            ("waits: a search over the setups", "a search over the long history", SetupFamilies.Pullback, "filter-search-20270112T130000Z", null, "2018-12-31"),
            ("waits: a plan test", "a plan test", SetupFamilies.Pullback, "notebook-fill-20270113T120000Z", "plan_point|plan-points-MID-20270112T130000Z|MID|pullback", "2018-12-31"),
            ("old: a plan test of the autumn", "a plan test", SetupFamilies.Pullback, "notebook-fill-20270113T120000Z", "plan_point|plan-points-MID-20261118T130000Z|MID|pullback", "2018-12-31"),
        ];

        store.Execute("PRAGMA ignore_check_constraints = 1;\n" + string.Join("\n", rows.Select(row => AnyRow("notebook", columns, ++at,
        [
            ("words", row.Words), ("source", row.Source), ("index_code", "MID"), ("family", row.Family), ("run_id", row.Run), ("tested_on", row.Tested),
            .. row.Key is { } key ? new (string, object)[] { ("source_key", key) } : [],
        ]))));

        string[] Read(PastResultsHeld log)
        {
            using var held = OldResults.Use(log);
            using var reader = OpenedWithoutTheStopped(store);

            return Column(reader, "SELECT words FROM notebook ORDER BY id;");
        }

        string[] Of(params string[] opens) => [.. rows.Select(row => row.Words).Where(words => opens.Any(open => words.StartsWith(open + ":", StringComparison.Ordinal)))];

        Assert.Equal(Of("counts"), Read(WorkedAgain));
        Assert.Equal(Of("counts", "waits"), Read(WorkedAgain with { Built = [.. WorkedAgain.Built.Select(one => one.Index == "MID" ? one with { To2018 = [InUtc("2027-01-11T12:00:00Z")] } : one)] }));
        Assert.Equal(rows.Length, FamilyRows(store, "SELECT words FROM notebook;").Count);
    }

    // A card of a night holds a copy of three results of past years: its rule's record, the better plan a long test found, and the setups
    // like it with the score's rank. Each stands on it only where the result it copied counts and was worked by the card's own day.
    [Fact]
    public void ACardKeepsWhatItCopiedOfAPastTestOnlyWhereTheResultItCopiedCountsAndWasWorkedByItsDay()
    {
        using var store = new TemporaryStore().Migrated();
        var columns = ColumnsHeldBy(store, "decision_card");
        string[] nights = ["2026-12-24", "2026-12-28", "2027-01-04", "2027-01-05", "2027-01-06", "2027-01-08"];
        var at = 0;

        string Row(string table, params (string Column, object Value)[] cells) => AnyRow(table, ColumnsHeldBy(store, table), ++at, cells);

        store.Execute("PRAGMA ignore_check_constraints = 1;\n" + string.Join("\n",
        [
            .. from night in nights
               from of in new[] { ("GSPC", SetupFamilies.Pullback), ("GSPC", BreakoutRule.Name), ("MID", SetupFamilies.Pullback) }
               select AnyRow("decision_card", columns, ++at,
               [
                   ("index_code", of.Item1), ("family", of.Item2), ("session_date", night), ("ticker", $"{of.Item1} {of.Item2}"),
                   ("record", "its record"), ("alternative", "a better plan"), ("score_rank", 3), ("similar", "setups like it"),
               ]),
            // Each result as it was worked in the autumn, which no card may still show.
            Row("rule_record", ("index_code", "GSPC"), ("family", SetupFamilies.Pullback), ("recorded_at", "2026-10-31T12:00:00Z")),
            Row("plan_point", ("run_id", "plan-points-GSPC-20261118T120000Z"), ("index_code", "GSPC"), ("family", SetupFamilies.Pullback)),
            Row("loop_model", ("run_id", "loop-test-GSPC-20261207T120000Z"), ("index_code", "GSPC"), ("family", SetupFamilies.Pullback)),
        ]));

        string[] Standing(string column, string index = "GSPC", string strategy = SetupFamilies.Pullback)
        {
            using var held = OldResults.Use(WorkedAgain);
            using var reader = OpenedWithoutTheStopped(store);

            Assert.Equal(nights.Length * 3, Column(reader, "SELECT ticker FROM decision_card;").Length);

            return Column(reader, $"SELECT session_date FROM decision_card WHERE index_code = '{index}' AND family = '{strategy}' AND \"{column}\" IS NOT NULL ORDER BY session_date;");
        }

        string[] copied = ["record", "alternative", "score_rank", "similar"];

        Assert.All(copied, column => Assert.Empty(Standing(column)));

        // The record worked again on the 5th; the long test's better plan on the 6th, since the past setups of both parts were; and the
        // scores on the 7th.
        store.Execute(string.Join("\n",
        [
            "UPDATE rule_record SET recorded_at = '2027-01-05T01:00:00Z';",
            "PRAGMA ignore_check_constraints = 1;",
            Row("plan_point", ("run_id", "plan-points-GSPC-20270106T120000Z"), ("index_code", "GSPC"), ("family", SetupFamilies.Pullback)),
            Row("loop_model", ("run_id", "loop-test-GSPC-20270107T120000Z"), ("index_code", "GSPC"), ("family", SetupFamilies.Pullback)),
        ]));

        Assert.Equal(["2027-01-05", "2027-01-06", "2027-01-08"], Standing("record"));
        Assert.Equal(["2027-01-06", "2027-01-08"], Standing("alternative"));
        Assert.Equal(["2027-01-08"], Standing("score_rank"));
        Assert.Equal(["2027-01-08"], Standing("similar"));

        foreach (var column in copied)
        {
            Assert.Empty(Standing(column, strategy: BreakoutRule.Name));
            Assert.Empty(Standing(column, index: "MID"));
            Assert.Equal((nights.Length * 3).ToString(CultureInfo.InvariantCulture), Assert.Single(FamilyRows(store, $"SELECT COUNT(*) FROM decision_card WHERE \"{column}\" IS NOT NULL;")));
        }
    }

    // The run log of an index worked whole in December, twice in January and in February. Between them stand a try of two months, one that
    // failed, one still going, one that found every session standing and wrote none, and one that went on from where another stopped; and after
    // the second of January, worked through a later day, one that stops short of it. Beside it one index never worked, and one worked to 2018
    // alone.
    [Fact]
    public void WhenPastSetupsWereWorkedAndWhenNewResultsComeAreReadOffTheRunLog()
    {
        using var store = new TemporaryStore().Migrated();

        void Ran(string run, string stage, string started, string? ended, string outcome, string detail) =>
            store.Execute(RowOf("run_log", [("run_id", run), ("stage", stage), ("started_at", started), .. ended is null ? Array.Empty<(string, object)>() : [("ended_at", ended)], ("outcome", outcome), ("rows_written", 1), ("model_calls", 0), ("network_requests", 0), ("spend", "0"), ("detail", detail)]));

        void Built(string named, string started, string span, string outcome = "ok", string? ended = "2027-01-09T00:00:00Z", string sessions = "1953 session(s) written of the 1953 in the span") =>
            Ran(named + DateTimeOffset.Parse(started, CultureInfo.InvariantCulture).UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture), "ledger-build", started, ended, outcome, $"100 setup(s) on the index over {span}, 10 passing the live rule, {sessions}, 5 name(s) replayed");

        const string Since2019 = "2019-01-02 to 2026-10-08";
        const string To2018 = "2005-01-03 to 2018-12-31";
        const string EverySession = "3523 session(s) read of the 3523";

        Built("ledger-build-GSPC-", "2026-12-05T12:30:00Z", Since2019);
        Built("ledger-build-GSPC-", "2027-01-02T12:40:00Z", Since2019);
        Built("ledger-build-GSPC-", "2027-01-02T20:00:00Z", "2026-08-01 to 2026-10-08", sessions: "48 session(s) written of the 48 in the span");
        Built("ledger-build-GSPC-", "2027-01-02T21:00:00Z", Since2019, outcome: "failed");
        Built("ledger-build-GSPC-", "2027-01-02T22:00:00Z", Since2019, ended: null);
        Built("ledger-build-GSPC-", "2027-01-02T23:00:00Z", Since2019, sessions: "0 session(s) written of the 1953 in the span");
        Built("ledger-build-GSPC-", "2027-01-05T12:00:00Z", "2019-01-02 to 2027-01-04", sessions: "2012 session(s) written of the 2012 in the span");
        Built("ledger-build-GSPC-", "2027-01-06T12:00:00Z", Since2019);
        Built("ledger-build-GSPC-", "2027-02-06T12:40:00Z", "2019-01-02 to 2027-01-04", sessions: "2012 session(s) written of the 2012 in the span");
        Built("ledger-build-long-GSPC-", "2026-11-28T12:00:00Z", To2018, sessions: EverySession);
        Built("ledger-build-long-GSPC-", "2027-01-03T08:00:00Z", To2018, sessions: "1200 session(s) read of the 3523");
        Built("ledger-build-long-SML-", "2027-01-03T09:00:00Z", To2018, sessions: EverySession);

        PastResultsHeld As(string at)
        {
            using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");

            connection.Open();

            return PaperReads.PastResultsOn(connection, InUtc(at));
        }

        // What is held, as the text its connections and kept answers are told apart by: each index's builds from 2019, then those to 2018, and
        // the monthly run the next results come after with the one skipped before it.
        string Said(string at)
        {
            using var held = OldResults.Use(As(at));

            return OldResults.Key;
        }

        Assert.Equal("GSPC - -,MID - -,SML - - 2027-01-02 -", Said("2026-12-28T17:00:00Z"));
        Assert.Equal("GSPC 20270102T124000 -,MID - -,SML - 20270103T090000 2027-02-06 2027-01-02", Said("2027-01-03T17:00:00Z"));
        Assert.Equal("GSPC 20270102T124000/20270105T120000/20270206T124000 -,MID - -,SML - 20270103T090000 2027-03-06 2027-02-06", Said("2027-02-07T17:00:00Z"));

        // Before the run of 2 January, and on its own day; the day after it with no row of it, which was skipped; and once its row stands,
        // until its sums have ended.
        Assert.Equal(new ComingResults(new(2027, 1, 2), null), As("2026-12-28T17:00:00Z").Coming);
        Assert.Equal(new ComingResults(new(2027, 1, 2), null), As("2027-01-03T03:00:00Z").Coming);
        Assert.Equal(new ComingResults(new(2027, 2, 6), new(2027, 1, 2)), As("2027-01-03T17:00:00Z").Coming);

        Ran("loop-month-2027-01-20270102T120010Z", "loop-month-facts", "2027-01-02T12:00:10Z", "2027-01-02T12:20:00Z", "ok", "facts");
        Assert.Equal(new ComingResults(new(2027, 1, 2), null), As("2027-01-03T17:00:00Z").Coming);

        Ran("verdict-sums-20270103T180000Z", "verdict-sums", "2027-01-03T18:00:00Z", null, "running", "sums");
        Assert.Equal(new ComingResults(new(2027, 1, 2), null), As("2027-01-04T17:00:00Z").Coming);
        Assert.Equal(new ComingResults(new(2027, 2, 6), new(2027, 1, 2)), As("2027-02-06T17:00:00Z").Coming);

        store.Execute("UPDATE run_log SET ended_at = '2027-01-04T06:00:00Z', outcome = 'ok' WHERE run_id = 'verdict-sums-20270103T180000Z';");
        Assert.Equal(new ComingResults(new(2027, 2, 6), null, Came: true), As("2027-01-04T17:00:00Z").Coming);
        Assert.Equal(new ComingResults(new(2027, 3, 6), new(2027, 2, 6), Came: true), As("2027-02-07T17:00:00Z").Coming);

        // An answer kept from before the results came is told apart from one kept since, and a run skipped before the one that brought them
        // is said no more.
        Assert.Equal("GSPC 20270102T124000 -,MID - -,SML - 20270103T090000 2027-02-06 - came", Said("2027-01-04T17:00:00Z"));
        Assert.Equal(
            new ComingResults(new(2027, 3, 6), null, Came: true),
            OldResults.ComingOf(new(2027, 2, 10), run => run == new DateOnly(2027, 2, 6) ? InUtc("2027-02-06T12:00:00Z") : null, _ => true));
    }

    // Each time an index's past setups were worked whole, as a page opened at an instant reads it off the store's run log.
    internal static PastSetupsBuilt WorkedWhole(TemporaryStore store, string index, DateTimeOffset at)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");

        connection.Open();

        return PaperReads.PastResultsOn(connection, at).Built.Single(one => one.Index == index);
    }

    // The long history's own build over a constructed week, by the line it writes: found standing it brings nothing back, and written again
    // it brings back what counts the years to 2018, from the instant it started.
    [Fact]
    public async Task ALongBuildIsReadAsWorkedWholeOnlyWhereItWroteEverySession()
    {
        using var store = new TemporaryStore().Migrated();
        string[] sessions = [.. Enumerable.Range(0, 5).Select(at => new DateOnly(2018, 12, 3).AddDays(at).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))];

        store.Execute("INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('SML', 'AAA', '2018-01-02', NULL, 'fund', 'r');");
        store.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES " + string.Join(", ", sessions.Select(day => LongBarRow("AAA", day, 100m))) + ";");

        foreach (var day in sessions)
        {
            store.Execute(
                "INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, cap, end, settled, source, pin, last_end, last_settled, run_id) VALUES "
                + $"('SML', '{BreakoutRule.Name}', 'AAA', '{day}', 'r', 1, 1, '100', '95', '110', 5, 'open', 0, 'long', 'p', 'open', 0, 'earlier');");
        }

        async Task<string> Built(int hour, bool again)
        {
            var output = new StringWriter();
            var at = new DateTimeOffset(2027, 1, 3, hour, 0, 0, TimeSpan.Zero);

            Assert.True(await new SetupLedger(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile).LongBuildAsync(store.Root, "SML", output, again: again) == 0, output.ToString());

            var worked = WorkedWhole(store, "SML", at.AddHours(1));

            Assert.Empty(worked.Since2019);

            return string.Join(' ', worked.To2018.Select(one => one.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
        }

        Assert.Equal(string.Empty, await Built(12, again: false));
        Assert.Equal("2027-01-03 14:00", await Built(14, again: true));
    }
}
