using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the rule a monthly test of the S&P 500 measures against is the one its live registration states, the
// plan it buys and sells by and the floor under its stop among it, and its trades are those the per-rule test walks for the
// same registration, over a constructed history and registrations written here.
// see: A monthly test measures the rule trading at its start and the page names the revision it measured
public partial class FixtureExpectations
{
    static RegisterRow LiveRow(string candidate, string evaluator, IReadOnlyDictionary<string, double> parameters) =>
        new(1, candidate, "the rule", "the test", evaluator, CandidateEvaluator.Write(parameters), CandidateEvaluators.Find(evaluator)!.Version, CandidateFamily.Registered, null, new DateTimeOffset(2025, 1, 5, 12, 0, 0, TimeSpan.Zero), null);

    static IReadOnlyDictionary<string, double> WithPlan(IReadOnlyDictionary<string, double> parameters)
    {
        var planned = new Dictionary<string, double>(parameters, StringComparer.Ordinal);

        foreach (var (name, value) in PlanHook.ParametersOf(PullbackCombination))
        {
            planned[name] = value;
        }

        return planned;
    }

    [Fact]
    public async Task AMonthlyTestOfTheLargeIndexMeasuresTheRuleItsLiveRegistrationStatesWithItsPlan()
    {
        using var store = new TemporaryStore().Migrated();
        var night = BusinessFirstHistory.Seed(store);
        var history = new SweepHistory(store.DatabaseFile);
        var inputs = await history.ReadAsync(night);
        var read = await WalkForwardTester.ReadAsync("GSPC", history, night, inputs, default);
        var market = await history.MarketAsync(night);
        var (replay, _, candidates) = SweepIdeasRunner.ReadWithCandidates(read.Inputs, market);
        var pullbacks = new LargePullback(replay.Series, candidates);
        var live = LiveRow(TheSwingFamily.For("1", VersionFive)[0].Candidate, SwingFilterRule.EvaluatorName, WithPlan(SwingFilterRule.ParametersOf(VersionFive)));

        // No approval is stored, so the setting an approval left is none: read at it, the filter is walked with no plan.
        var unplanned = RuleWalk.LargeSwingFilter(read, pullbacks, "1", VersionFive, _ => { });
        var standing = RuleTests.LargeStanding(SetupFamilies.Pullback, live, null);
        var measured = RuleWalk.LargeSwingFilter(read, pullbacks, "1", RuleTests.LargeSettings(live, VersionFive with { StrengthFloor = 0.9 }), _ => { }, standing, plan: PlanRule.Clear);

        Assert.DoesNotContain("plan:", unplanned.Current, StringComparison.Ordinal);
        Assert.Contains("plan:", measured.Current, StringComparison.Ordinal);

        // The settings are the registration's and not the open version's, and the trades are the per-rule test's own.
        RuleTestInputs tests = new(read, [live], new Dictionary<string, LoopChange>(StringComparer.Ordinal), market, null!, null!, _ => null, ("1", VersionFive, pullbacks), _ => { }, Candidates: replay);
        var rule = RuleTests.LargePullbacks(tests, beside: false).Single();

        static IReadOnlyList<(int Entry, double? Edge)> Units(IEnumerable<ExitProcedures.Walked> walked) => [.. walked.Select(one => (one.Entry, one.Edge))];

        Assert.NotEmpty(rule.Trades!);
        Assert.Equal(rule.Trades!, Units(measured.Own));
        Assert.NotEqual(Units(unplanned.Own), Units(measured.Own));
    }

    [Fact]
    public void TheLargeIndexsBreakoutAndDriftStandAtTheirRegistrationsPlacesFloorAndPlan()
    {
        var approved = LoopChange.OfHooks(new Dictionary<string, double>(StringComparer.Ordinal) { [RuleHooks.TimeLimitParameter] = 20 });

        foreach (var (family, evaluator, parameters) in new (string, string, IReadOnlyDictionary<string, double>)[]
        {
            (BreakoutRule.Name, BreakoutCandidate.EvaluatorName, BreakoutCandidate.ParametersOf(BreakoutRule.Live)),
            (DriftRule.Name, DriftCandidate.EvaluatorName, DriftCandidate.ParametersOf(DriftRule.Live)),
        })
        {
            var standing = RuleTests.LargeStanding(family, LiveRow("the live rule", evaluator, WithPlan(parameters)), approved)!;

            Assert.NotNull(standing.Places);
            Assert.NotNull(standing.Key);
            Assert.NotNull(RuleHooks.Of(standing.Hooks).Plan);
            Assert.False(standing.Hooks.ContainsKey(RuleHooks.TimeLimitParameter));

            Assert.Same(approved, RuleTests.LargeStanding(family, null, approved));
        }

        // A live rule reading a switch of the market's, which the engines walk none of, stands where the approval left it.
        Assert.Same(approved, RuleTests.LargeStanding(BreakoutRule.Name, LiveRow("the live rule", BreakoutCandidate.EvaluatorName, BreakoutCandidate.ParametersOf(BreakoutRule.Live, TheSetupFamilies.BreakoutSwitch)), approved));

        // The tester takes each of the three from that reading and none from the approval alone.
        var source = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Loop", "WalkForwardTester.cs"));

        Assert.Contains("rules.Add(RuleWalk.Swing(read, family, large, StandingOf(family), readings, trees));", source, StringComparison.Ordinal);
        Assert.Contains("StandingOf(SetupFamilies.Pullback), readings, trees, plan: tradeGate)", source, StringComparison.Ordinal);
        Assert.Contains("from.Live, StandingOf(rule.Family), from.Own", source, StringComparison.Ordinal);
    }
}
