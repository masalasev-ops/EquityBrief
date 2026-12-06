using EquityBrief.Core.Candidates;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Worker.Candidates;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, the 24.35 correction of 2026-12-06: a live rule given its plan, two variants registered before it
// that state none, today's plan kept beside it and a variant already on the plan; `register --on-the-plan` registers the two
// again on the revision's plan with their own change kept, leaves today's plan and the variant on the plan, touches no running
// revision, and a second run or one on no evidence writes nothing.
// see: Every variant runs on its running revision's plan with its one change, unless its one change is the plan
public partial class FixtureExpectations
{
    [Fact]
    public async Task EveryVariantWhoseOneChangeIsNotThePlanIsRegisteredAgainOnItsRevisionsPlan()
    {
        var (store, at) = await PlanRegisterAsync(2);

        using (store)
        {
            Assert.Equal(CandidateRegistrar.Registered, (await new CandidateRegistrar(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile).RegisterPlannedAsync(PlanLive, SecondZoneWide, true, "23.10's table", "plan-given")).Outcome);

            var onIt = new Dictionary<string, double>(BreakoutLive, StringComparer.Ordinal) { ["volumeMultiple"] = 1.8 };

            foreach (var (name, value) in PlanHook.ParametersOf(SecondZoneWide))
            {
                onIt[name] = value;
            }

            const string OnIt = "the breakout rule at 1.8 times the volume on the plan";
            var later = at.AddMinutes(5);

            Assert.Equal(CandidateRegistrar.Registered, (await new CandidateRegistrar(FixedClock.At(later, SessionZones.UnitedStates), store.DatabaseFile).RegisterAsync(OnIt, "the breakout rule", "its record", "breakout", onIt, "plan-on-it")).Outcome);

            var registrar = new CandidateRegistrar(FixedClock.At(later.AddHours(1), SessionZones.UnitedStates), store.DatabaseFile);
            var before = await registrar.RowsAsync();
            var liveBefore = CandidateFamily.Standing(before, later.AddHours(1)).Single(row => row.Candidate == PlanLive);

            Assert.Equal(CandidateRegistrar.Refused, (await registrar.RegisterOnThePlanAsync(" ", "on-the-plan-none")).Outcome);
            Assert.Equal(before.Count, (await registrar.RowsAsync()).Count);

            var given = await registrar.RegisterOnThePlanAsync("the operator's order of 2026-12-06", "on-the-plan");

            Assert.Equal(CandidateRegistrar.Registered, given.Outcome);
            Assert.StartsWith("2 variant(s) registered again on their running revision's plan, 2 left", given.Detail, StringComparison.Ordinal);

            var rows = await registrar.RowsAsync();
            var standing = CandidateFamily.Standing(rows, later.AddHours(1));

            foreach (var moved in new[] { 1.6, 1.7 })
            {
                var name = FormattableString.Invariant($"the breakout rule at {moved} times the volume");
                var parameters = CandidateEvaluator.Read(standing.Single(row => row.Candidate == name).Parameters);

                Assert.Equal(SecondZoneWide, RuleHooks.Of(parameters).Plan);
                Assert.Equal(moved, parameters["volumeMultiple"]);
                Assert.Equal(1, rows.Count(row => row.Event == CandidateFamily.Retired && row.Retires == name));
            }

            Assert.Null(RuleHooks.Of(CandidateEvaluator.Read(standing.Single(row => row.Candidate == CandidateRegistrar.VariantOf(PlanLive, CandidateRegistrar.TodaysPlan)).Parameters)).Plan);
            Assert.Single(rows, row => row.Candidate == OnIt);
            Assert.Equal(liveBefore, standing.Single(row => row.Candidate == PlanLive));
            Assert.Equal(before.Count + 4, rows.Count);

            // Run again, every variant stands on the plan or has it as its one change, and nothing is written.
            Assert.Equal(CandidateRegistrar.Refused, (await new CandidateRegistrar(FixedClock.At(later.AddHours(2), SessionZones.UnitedStates), store.DatabaseFile).RegisterOnThePlanAsync("again", "on-the-plan-again")).Outcome);
            Assert.Equal(rows.Count, (await registrar.RowsAsync()).Count);
        }
    }
}
