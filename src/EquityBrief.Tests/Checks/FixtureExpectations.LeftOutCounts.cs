using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: how many trades a test left out of each side is stored beside its verdict, summed beside the pooled
// verdict index by index, said in the tester's line and in the monthly report, and read by the apply step, which answers an
// approval of a change whose test holds no count refused and adopts none by itself.
// see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
public partial class FixtureExpectations
{
    [Fact]
    public async Task ATestStoresWhatItLeftOutOfEachSideAndNothingWhereItsWalksDoNotSay()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2026, 10, 9, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var tester = new WalkForwardTester(clock, store.DatabaseFile, store.Root, new StringWriter(), (_, _) => Task.CompletedTask);
        var calendar = LoopCalendar();
        var folds = LoopFolds.Of(calendar, calendar[^1]);
        (int Entry, double? Edge)[] rule = [.. Enumerable.Range(0, calendar.Length / 7).Select(at => (at * 7, (double?)((at % 3) - 1)))];
        (int Entry, double? Edge)[] change = [.. rule.Select(one => (one.Entry, one.Edge + 1))];
        var first = Array.IndexOf(calendar, folds[0].TestFrom);

        // Two left out of the rule's walk and one of the change's, each in a test year; the change's second left-out trade, on
        // the history's first session, is in no test year and is in no count.
        var gatedRule = new GatedUnits(rule, [first, first + 8]);
        var gatedChange = new GatedUnits(change, [0, first + 1]);

        WalkForwardTester.Tested Tested(string family, LoopEvidence evidence) => new(
            new LoopProposalRead(family, LoopProcedures.Grid, "the change", "the rule today", LoopProcedures.Risks, 63, [.. folds.Select(fold => (fold, (string?)"the change"))], 1, evidence),
            LoopJudge.Judge([evidence], first, calendar.Length - 1, 63)[0])
        {
            LeftOut = evidence.LeftOut,
        };

        await tester.WriteAsync("loop-test-MID-20261009T120000Z", "2026-10", "MID", calendar[^1], clock.UtcNow, folds.Count,
        [
            Tested("breakout", LoopProcedures.Evidence(folds, calendar, [.. folds.Select(_ => gatedChange)], gatedRule)),
            Tested("drift", LoopProcedures.Evidence(folds, calendar, [.. folds.Select(_ => change)], gatedRule)),
        ]);

        Assert.Equal(
            ["breakout|2|1", "drift|none|none"],
            FamilyRows(store, "SELECT family || '|' || COALESCE(rule_left_out, 'none') || '|' || COALESCE(change_left_out, 'none') FROM loop_proposal ORDER BY family;"));
    }

    [Fact]
    public async Task AnApprovalOfAChangeWhoseTestCountsRefusedTradesIsAnsweredRefusedAndTheAutomaticSettingAdoptsNone()
    {
        const string Run = "loop-test-SML-20261009T120000Z";
        const string Proposal = "the autopsy's exit, ranked 1";

        using (var store = new TemporaryStore().Migrated())
        {
            LoopRun(store, Run, "SML", "2026-10");
            LoopProposed(store, Run, "SML", "breakout", Proposal, true, ExitChange(7), counted: true);
            LoopProposed(store, Run, "SML", "drift", Proposal, true, ExitChange(8));
            LoopDecided(store, Run, "SML", "breakout", Proposal, LoopDecisions.Approved);
            LoopDecided(store, Run, "SML", "drift", Proposal, LoopDecisions.Approved);

            await new LoopApply(ApprovalClock, store.DatabaseFile, "on approval").RunAsync("night-applied");

            // The breakout's approval is answered with why and its family left as it stood; the drift's is applied.
            Assert.Equal(
                [$"breakout|refused|{LeftOutCounts.CountsThem}", "drift|applied"],
                FamilyRows(store, "SELECT family || '|' || outcome || CASE outcome WHEN 'refused' THEN '|' || words ELSE '' END FROM loop_applied ORDER BY family;"));
            Assert.Equal(["drift"], FamilyRows(store, "SELECT family FROM provisional_setting;"));
        }

        using (var store = new TemporaryStore().Migrated())
        {
            LoopRun(store, Run, "SML", "2026-10");
            LoopProposed(store, Run, "SML", "breakout", Proposal, true, ExitChange(7), counted: true);

            Assert.Empty((await new LoopApply(ApprovalClock, store.DatabaseFile, "automatic").RunAsync("night-automatic")).Applications);
            Assert.Equal(["0"], FamilyRows(store, "SELECT COUNT(*) FROM loop_applied;"));
        }
    }

    [Fact]
    public async Task ThePooledVerdictStoresEachIndexsLeftOutTradesAndNoneWhereOneIndexsTestHoldsNone()
    {
        using var store = new TemporaryStore().Migrated();

        PooledExecute(store, string.Concat(
            PooledRuleRow("loop-rules-GSPC-1", "GSPC", "large live", "live", true),
            PooledRuleRow("loop-rules-SML-1", "SML", "small live", "live", true),
            PooledUnitRows("loop-rules-GSPC-1", "GSPC", "large live", [1, 2, -1, 0.5, 1, 1.5, -0.5, 2]),
            PooledUnitRows("loop-rules-SML-1", "SML", "small live", [-0.5, 1, 0, 0.5, 1, 0, 0.5, 1]),
            "UPDATE loop_rule SET rule_left_out = 0, change_left_out = 14 WHERE index_code = 'GSPC';"));

        PooledTest At(int hour) => new(FixedClock.At(new DateTimeOffset(2026, 12, 5, hour, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, store.Root, new StringWriter(), (_, _) => Task.CompletedTask);

        Assert.True((await At(15).RunAsync("2026-11")).Held);
        Assert.Equal(["none"], FamilyRows(store, "SELECT COALESCE(left_out, 'none') FROM loop_pooled;"));

        // With the S&P 600's counts stored as well, the verdict carries both, in the indices' order.
        store.Execute("DELETE FROM loop_pooled; UPDATE loop_rule SET rule_left_out = 0, change_left_out = 9 WHERE index_code = 'SML';");

        Assert.True((await At(16).RunAsync("2026-11")).Held);
        Assert.Equal(
            ["[{\"index\":\"GSPC\",\"rule\":0,\"change\":14},{\"index\":\"SML\",\"rule\":0,\"change\":9}]"],
            FamilyRows(store, "SELECT COALESCE(left_out, 'none') FROM loop_pooled;"));
    }

    [Fact]
    public async Task TheTestersLineAndTheMonthlyReportSayWhatATestLeftOutOrThatItCountsSuchTrades()
    {
        // A live rule's line says how many of its own trades were left out, and a line whose walk does not say holds no such
        // words.
        var calendar = LoopCalendar();
        var folds = LoopFolds.Of(calendar, calendar[^1]);
        var first = Array.IndexOf(calendar, folds[0].TestFrom);
        (int Entry, double? Edge)[] units = [.. Enumerable.Range(0, calendar.Length / 7).Select(at => (at * 7, (double?)((at % 3) - 1)))];
        var read = new LoopRead("SML", null!, [], [], null!, null!, new Dictionary<string, IReadOnlyList<Core.Readings.FiledIncome>>(), calendar, 0, folds);
        var tested = RuleTests.Judge(read,
        [
            new RuleUnderTest(BreakoutRule.Name, "breakout live", RuleTests.Live, "the breakout", LoopProcedures.Risks, 10, new GatedUnits(units, [first, first + 3, first + 9])),
            new RuleUnderTest(SetupFamilies.Pullback, "pullback live", RuleTests.Live, "the pullback", LoopProcedures.Risks, 10, units),
        ]);

        Assert.EndsWith("; left out 3 of its own trades the paper accounts would refuse and 0 of what it is read against", WalkForwardTester.RuleLine(tested.Single(one => one.Rule.Family == BreakoutRule.Name)), StringComparison.Ordinal);
        Assert.DoesNotContain("left out", WalkForwardTester.RuleLine(tested.Single(one => one.Rule.Family == SetupFamilies.Pullback)), StringComparison.Ordinal);

        // The monthly report says it under each change it puts.
        using var store = new TemporaryStore().Migrated();

        LoopRun(store, "loop-test-SML-20261003T120000Z", "SML", "2026-10");
        LoopProposed(store, "loop-test-SML-20261003T120000Z", "SML", "breakout", "the autopsy's exit, ranked 1", true, ExitChange(7));
        LoopProposed(store, "loop-test-SML-20261003T120000Z", "SML", "drift", "the autopsy's exit, ranked 1", true, ExitChange(8), counted: true);

        await new MonthlyRun(new CallClock(new DateTimeOffset(2026, 10, 3, 14, 0, 0, TimeSpan.Zero)), store.DatabaseFile, store.Root, new StringWriter(), []).ReportAsync("2026-10");

        var report = File.ReadAllLines(Path.Combine(store.Root, MonthlyRun.Folder, "2026-10", MonthlyRun.ReportFile));
        string Beneath(string family) => report[Array.FindIndex(report, line => line.StartsWith($"  {family}: put to you", StringComparison.Ordinal)) + 1];

        Assert.Equal("    Left out, as your paper accounts would refuse them: 14 of the rule's trades and 9 of the change's.", Beneath("breakout"));
        Assert.Equal($"    {LeftOutCounts.CountsThem}.", Beneath("drift"));
    }
}
