using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, the 24.19 correction on the operator's orders of 2026-11-27: the long test reads its cap before
// each family, a family walked before it keeps every verdict and case its judgement gave, each line of a family after it
// is written by name as not reached, and the next month's long test takes those indices and families first; the books
// and the families holding a registered variant are walked before the rest, the smallest index first.
// see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after
public partial class FixtureExpectations
{
    static List<object?[]> LongCapRows(TemporaryStore store, string sql)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        using var reader = command.ExecuteReader();
        var rows = new List<object?[]>();

        while (reader.Read())
        {
            var row = new object?[reader.FieldCount];

            for (var at = 0; at < row.Length; at++)
            {
                row[at] = reader.IsDBNull(at) ? null : reader.GetValue(at);
            }

            rows.Add(row);
        }

        return rows;
    }

    // The order worked by hand: the family the month before did not reach first, then the two books in the page's order,
    // then the one family holding a variant, then the rest in the page's order; the indices smallest first, one holding a
    // line not reached taken first.
    [Fact]
    public void TheLongTestWalksTheFamiliesNotReachedFirstThenTheBooksThenTheFamiliesHoldingAVariant()
    {
        Assert.Equal(
            [DriftRule.Name, QualityRule.Name, ImprovingRule.Name, BreakoutRule.Name, "pullback", HeavyweightRule.Name, DipRule.Name],
            LongTest.FamilyOrder(RuleTests.FamilyNames, [DriftRule.Name], family => family == BreakoutRule.Name));
        Assert.Equal(["SML", "MID", "GSPC"], LongTest.IndexOrder([]));
        Assert.Equal(["MID", "SML", "GSPC"], LongTest.IndexOrder([("MID", DriftRule.Name)]));
        Assert.Equal(["SML", "MID", "GSPC"], WalkForwardTester.Indices.OrderBy(index => LongTest.Indices.ToList().IndexOf(index)));
    }

    // A tiny cap of two minutes, each family's walk taking one: the two families walked before it keep the verdicts their
    // judgement gave, and the third and fourth are kept line by line as not reached, never walked.
    [Fact]
    public void ATinyCapKeepsEveryVerdictJudgedBeforeItAndKeepsTheFamiliesAfterItAsNotReached()
    {
        var clock = new SweepClock(new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero));
        var cap = clock.UtcNow.AddMinutes(2);
        var walkedFamilies = new List<string>();

        (string Family, Func<IReadOnlyList<RuleUnderTest>> Walk) Part(string family) => (family, () =>
        {
            walkedFamilies.Add(family);
            clock.UtcNow = clock.UtcNow.AddMinutes(1);

            return [new RuleUnderTest(family, family + "-live", RuleTests.Live, family + " in words", LoopProcedures.Risks, 63)];
        });

        var parts = new[] { Part("a"), Part("b"), Part("c"), Part("d") };
        var (walked, tested) = RuleTests.WalkInOrder(
            parts,
            ["b", "a", "d", "c"],
            () => clock.UtcNow < cap,
            part => part(),
            rules => [.. rules.Select(rule => new RuleTested(rule, "judged " + rule.Family, null, null, null))],
            family => [new RuleTested(new RuleUnderTest(family, family + "-live", RuleTests.Live, family + " in words", LoopProcedures.Risks, 63, Why: RuleTests.NotReached), RuleTests.Benchmark, null, null, RuleTests.NotReached)]);

        Assert.Equal(["b", "a"], walkedFamilies);
        Assert.Equal(["b", "a"], walked.Select(rule => rule.Family));
        Assert.Equal(["judged b", "judged a"], tested.Where(one => one.Why is null).Select(one => one.Against));
        Assert.Equal(["d-live", "c-live"], tested.Where(one => one.Why == RuleTests.NotReached).Select(one => one.Rule.Rule));
        Assert.Equal(["b", "a", "d", "c"], tested.Select(one => one.Rule.Family));
    }

    // The month's step under a cap of nothing over registered lines on the S&P 400 and 500: no history is read, every
    // registered line is written by name as not reached on the long history, the words name each, and the next month takes
    // the two indices holding those lines first and the S&P 600, holding none, after them.
    [Fact]
    public async Task TheMonthsLongTestUnderACapOfNothingWritesEveryLineByNameAndTheNextMonthTakesThemFirst()
    {
        using var store = new TemporaryStore().Migrated();
        var frozenAt = new DateTimeOffset(2026, 10, 21, 11, 15, 0, TimeSpan.Zero);

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('A', '2026-11-27', '10', '11', '9', '10', 1000, 'constructed', '2026-11-27T22:00:00Z', '10');");
        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt, [RegisterVerb.IndexFamily, BreakoutRule.Name, "--index", "MID", .. MidBreakoutFrozen])).Code);
        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt.AddMinutes(1), RegisterVerb.IndexFamily, DipRule.Name, "--index", "GSPC", "--parameters", FamilyApprovalDip)).Code);
        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt.AddMinutes(2), RegisterVerb.IndexFamily, QualityRule.Name, "--index", "GSPC", "--parameters", QualityFrozen)).Code);

        var standing = await StandingRowsAsync(store, frozenAt.AddMinutes(3));

        async Task<(bool Held, string Words, IReadOnlyList<string> Order)> MonthAsync(string month, DateTimeOffset at)
        {
            var tester = new WalkForwardTester(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, store.Root, TextWriter.Null);
            var (held, words) = await tester.LongMonthAsync(month, cap: TimeSpan.Zero);
            var order = LongCapRows(store, FormattableString.Invariant($"SELECT run_id FROM run_log WHERE stage = '{WalkForwardTester.RulesVerb}' AND run_id LIKE '%{at:yyyyMMddTHHmmssZ}' ORDER BY rowid;"))
                .Select(row => ((string)row[0]!).Split('-')[3])
                .ToArray();

            return (held, words, order);
        }

        var november = await MonthAsync("2026-11", new DateTimeOffset(2026, 11, 7, 13, 0, 0, TimeSpan.Zero));
        var rows = LongCapRows(store, "SELECT index_code, family, rule, history, why, units FROM loop_rule WHERE month = '2026-11' ORDER BY rowid;");

        Assert.False(november.Held);
        Assert.Equal(["SML", "MID", "GSPC"], november.Order);
        Assert.Equal(standing.Count, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal(LongTest.Long, row[3]);
            Assert.Equal(RuleTests.NotReached, row[4]);
            Assert.Null(row[5]);
        });
        Assert.Equal(standing.Select(row => row.Candidate).Order(StringComparer.Ordinal), rows.Select(row => (string)row[2]!).Order(StringComparer.Ordinal));
        Assert.Equal([BreakoutRule.Name, QualityRule.Name, DipRule.Name], rows.Select(row => (string)row[1]!).Distinct());
        Assert.Contains($"{rows.Count} line(s) not reached, each written by name, gone on from where the month's run is started again and walked first at the next monthly run", november.Words, StringComparison.Ordinal);

        foreach (var row in rows)
        {
            Assert.Contains($"{row[2]}", november.Words, StringComparison.Ordinal);
        }

        // From the 2026-12-07 correction a second try of the month goes on from the S&P 400's and 500's newest runs, each
        // holding a line not reached, and runs the S&P 600 again, which holds no line and so no long row; under a cap of
        // nothing it reaches none again and still sums no verdict across the three.
        var again = await MonthAsync("2026-11", new DateTimeOffset(2026, 11, 8, 13, 0, 0, TimeSpan.Zero));

        Assert.False(again.Held);
        Assert.Equal(["SML", "MID", "GSPC"], again.Order);
        Assert.Contains("sums no verdict across the three", again.Words, StringComparison.Ordinal);
        Assert.Equal(0L, LongCapRows(store, "SELECT COUNT(*) FROM loop_pooled;")[0][0]);

        var december = await MonthAsync("2026-12", new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero));

        Assert.Equal(["MID", "GSPC", "SML"], december.Order);
    }

    // A long row of a run written by hand: judged with its units where why is null, otherwise kept with why and no figure.
    static string LongRow(string run, string index, string family, string rule, string? why, int units = 0, int passed = 0) =>
        $"INSERT INTO loop_rule (run_id, month, index_code, family, rule, standing, words, against, unit, units, passed, why, history) VALUES ('{run}', '2026-12', '{index}', '{family}', '{rule}', 'live', '{rule} in words', 'benchmark', 'risks', {(why is null ? units.ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")}, {passed}, {(why is null ? "NULL" : $"'{why.Replace("'", "''", StringComparison.Ordinal)}'")}, 'long');";

    // The 2026-12-07 correction, worked by hand: the month's step on 5 Dec reached its cap inside the S&P 400, its run judging
    // the drift and keeping the breakout as not reached, and reached no S&P 500 line, while the S&P 600's run reached every
    // line. Run again for the month, it holds the S&P 600, goes on from the S&P 400's breakout alone with the drift's verdict,
    // units and years carried into its new run, and walks the S&P 500; the earlier runs' rows stand as written.
    [Fact]
    public async Task TheMonthsLongTestRunAgainGoesOnFromTheFamiliesNotReachedAndCarriesEveryVerdictJudged()
    {
        using var store = new TemporaryStore().Migrated();
        var frozenAt = new DateTimeOffset(2026, 10, 21, 11, 15, 0, TimeSpan.Zero);

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('A', '2026-12-04', '10', '11', '9', '10', 1000, 'constructed', '2026-12-04T22:00:00Z', '10');");
        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt, [RegisterVerb.IndexFamily, BreakoutRule.Name, "--index", "MID", .. MidBreakoutFrozen])).Code);
        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt.AddMinutes(1), RegisterVerb.IndexFamily, DipRule.Name, "--index", "GSPC", "--parameters", FamilyApprovalDip)).Code);

        const string midBreakout = "mid-breakout-first-line";

        store.Execute(LongRow("loop-rules-long-SML-first", "SML", DriftRule.Name, "sml-drift", null, units: 3));
        store.Execute(LongRow("loop-rules-long-MID-first", "MID", DriftRule.Name, "mid-drift", null, units: 7, passed: 1));
        store.Execute("INSERT INTO loop_rule_unit (run_id, index_code, family, rule, unit, session_date, place, figure, compared) VALUES ('loop-rules-long-MID-first', 'MID', 'drift', 'mid-drift', 0, '2012-03-01', 40, 1.5, 0.5);");
        store.Execute("INSERT INTO loop_rule_year (run_id, index_code, family, rule, year, complete, units, total, compared_units, compared_total) VALUES ('loop-rules-long-MID-first', 'MID', 'drift', 'mid-drift', 2012, 1, 7, 2.5, 7, 1.0);");
        store.Execute(LongRow("loop-rules-long-MID-first", "MID", BreakoutRule.Name, midBreakout, RuleTests.NotReached));

        var at = new DateTimeOffset(2026, 12, 7, 13, 0, 0, TimeSpan.Zero);
        var tester = new WalkForwardTester(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, store.Root, TextWriter.Null);
        var (held, words) = await tester.LongMonthAsync("2026-12", cap: TimeSpan.Zero);
        var runs = LongCapRows(store, FormattableString.Invariant($"SELECT run_id FROM run_log WHERE stage = '{WalkForwardTester.RulesVerb}' AND run_id LIKE '%{at:yyyyMMddTHHmmssZ}' ORDER BY rowid;"))
            .Select(row => (string)row[0]!)
            .ToArray();

        Assert.False(held);
        Assert.Equal(["MID", "GSPC"], runs.Select(run => run.Split('-')[3]));
        Assert.Contains("the S&P 600's held already", words, StringComparison.Ordinal);
        Assert.Contains("going on from loop-rules-long-MID-first", words, StringComparison.Ordinal);

        var newMid = runs[0];
        var carried = LongCapRows(store, $"SELECT family, rule, units, passed, why FROM loop_rule WHERE run_id = '{newMid}' ORDER BY rowid;");

        Assert.Equal(new object?[] { DriftRule.Name, "mid-drift", 7L, 1L, null }, carried[0]);
        Assert.NotEmpty(carried.Skip(1));
        Assert.All(carried.Skip(1), row =>
        {
            Assert.Equal(BreakoutRule.Name, row[0]);
            Assert.Equal(RuleTests.NotReached, row[4]);
        });
        Assert.DoesNotContain(carried, row => (string?)row[1] == "sml-drift");
        Assert.Equal(1L, LongCapRows(store, $"SELECT COUNT(*) FROM loop_rule_unit WHERE run_id = '{newMid}' AND rule = 'mid-drift' AND figure = 1.5;")[0][0]);
        Assert.Equal(1L, LongCapRows(store, $"SELECT COUNT(*) FROM loop_rule_year WHERE run_id = '{newMid}' AND rule = 'mid-drift' AND year = 2012 AND total = 2.5;")[0][0]);
        Assert.Equal(2L, LongCapRows(store, "SELECT COUNT(*) FROM loop_rule WHERE run_id = 'loop-rules-long-MID-first';")[0][0]);
        Assert.Contains("1 line(s) it judged carried with their verdicts", (string)LongCapRows(store, $"SELECT detail FROM run_log WHERE run_id = '{newMid}';")[0][0]!, StringComparison.Ordinal);

        // The words name the lines the newest runs hold as not reached, the S&P 400's breakout and the S&P 500's dip, and
        // never the line the S&P 400's first run held, which no run the month stands on holds now.
        Assert.Contains("sums no verdict across the three", words, StringComparison.Ordinal);
        Assert.Contains($"the S&P 400's {BreakoutRule.Name} {carried[1][1]}", words, StringComparison.Ordinal);
        Assert.Contains($"the S&P 500's {DipRule.Name} ", words, StringComparison.Ordinal);
        Assert.DoesNotContain(midBreakout, words, StringComparison.Ordinal);
    }

    // A month whose earlier run held a line not reached and whose newest run of every index reached every line sums its
    // verdict across the three: the lines the earlier run did not reach are read off no run the month now stands on.
    [Fact]
    public async Task AMonthWhoseNewestRunsReachedEveryLineSumsItsVerdictThoughAnEarlierRunHeldALineNotReached()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('A', '2026-12-04', '10', '11', '9', '10', 1000, 'constructed', '2026-12-04T22:00:00Z', '10');");

        foreach (var index in new[] { "SML", "MID", "GSPC" })
        {
            store.Execute(LongRow($"loop-rules-long-{index}-first", index, DriftRule.Name, $"{index}-drift", RuleTests.NotReached));
            store.Execute(LongRow($"loop-rules-long-{index}-again", index, DriftRule.Name, $"{index}-drift", null, units: 4));
        }

        var at = new DateTimeOffset(2026, 12, 7, 13, 0, 0, TimeSpan.Zero);
        var (_, words) = await new WalkForwardTester(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, store.Root, TextWriter.Null).LongMonthAsync("2026-12", cap: TimeSpan.Zero);

        Assert.StartsWith("the long test in ", words, StringComparison.Ordinal);
        Assert.DoesNotContain("sums no verdict", words, StringComparison.Ordinal);
        Assert.Contains("the S&P 500's held already", words, StringComparison.Ordinal);
        Assert.Equal(0L, LongCapRows(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{WalkForwardTester.RulesVerb}';")[0][0]);
    }
}
