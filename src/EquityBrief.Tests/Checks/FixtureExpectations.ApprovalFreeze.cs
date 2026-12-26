using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Dips;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Quality;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, the hold on rule changes: from 15 Nov 2026 on, whatever the date, the apply step answers every approval waiting refused, over a
// register shaped as the operator's: the S&P 400's frozen breakout, the S&P 500's dip and its quality book. Nothing is registered and
// no setting is stored; on the last night before that day the same changes register.
// see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
// see: An approval inside the rule freeze is refused and replaces no live rule
public partial class FixtureExpectations
{
    // The words a refusal writes, as the operator's rulings of 2026-12-22 have a strategy changed.
    const string ChangeRefusedWords = "a strategy changes only from the page that explains how its new revision beats the running one, and that page is not built yet";

    [Fact]
    public async Task FromTheHoldsFirstDayOnTheApplyStepRefusesEveryApprovalWhateverTheDateAndRegistersNothingAndTheNightBeforeItApplies()
    {
        using var store = new TemporaryStore().Migrated();
        var frozenAt = new DateTimeOffset(2026, 10, 21, 11, 15, 0, TimeSpan.Zero);

        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt, [RegisterVerb.IndexFamily, BreakoutRule.Name, "--index", "MID", .. MidBreakoutFrozen])).Code);
        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt.AddMinutes(1), RegisterVerb.IndexFamily, DipRule.Name, "--index", "GSPC", "--parameters", FamilyApprovalDip)).Code);
        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt.AddMinutes(2), RegisterVerb.IndexFamily, QualityRule.Name, "--index", "GSPC", "--parameters", QualityFrozen)).Code);

        var before = await StandingRowsAsync(store, frozenAt.AddMinutes(3));
        var dip = FamilyRecords.LiveOf(CandidateFamily.In(before, OwnStepCandidate.FamilyOn(DipRule.Name, "GSPC")))!;
        var quality = FamilyRecords.LiveOf(CandidateFamily.In(before, OwnStepCandidate.FamilyOn(QualityRule.Name, "GSPC")))!;
        var dipPlaces = LoopRegistrations.DipPlaces("GSPC", CandidateEvaluator.Read(dip.Parameters)).ToArray();
        var limitPlace = DipRules.Dials("GSPC").Select(dial => dial.Parameter).ToList().IndexOf(DipCandidate.LimitParameter);

        dipPlaces[limitPlace] = dipPlaces[limitPlace] == 0 ? 1 : dipPlaces[limitPlace] - 1;

        var dipChange = LoopChange.OfSetting(dipPlaces, LoopRegistrations.KeyOf("GSPC", dipPlaces), 0).Json;
        var qualityChange = new LoopChange(null, (QualityCandidate.SettingsOf(CandidateEvaluator.Read(quality.Parameters))! with { SellOnFiling = true }).Key, null, LoopChange.NoHooks).Json;

        // The three changes approved on a run of the S&P 400 and one of the S&P 500, each run's ids its own.
        void Approve(string stamp)
        {
            var mid = $"loop-test-MID-{stamp}";
            var large = $"loop-test-GSPC-{stamp}";

            LoopRun(store, mid, "MID", stamp[..4] + "-" + stamp[4..6]);
            LoopProposed(store, mid, "MID", BreakoutRule.Name, "the autopsy's exit, ranked 1", true, ExitChange(7));
            LoopDecided(store, mid, "MID", BreakoutRule.Name, "the autopsy's exit, ranked 1", LoopDecisions.Approved);
            LoopRun(store, large, "GSPC", stamp[..4] + "-" + stamp[4..6]);
            LoopProposed(store, large, "GSPC", DipRule.Name, OwnProcedures.SwingGrid, true, dipChange);
            LoopDecided(store, large, "GSPC", DipRule.Name, OwnProcedures.SwingGrid, LoopDecisions.Approved);
            LoopProposed(store, large, "GSPC", QualityRule.Name, ExitProcedures.ProposalName(1), true, qualityChange);
            LoopDecided(store, large, "GSPC", QualityRule.Name, ExitProcedures.ProposalName(1), LoopDecisions.Approved);
        }

        long Count(string sql) => Scalar(store, sql);

        // A registration is a row of the register's own event, which a retirement is not.
        var registrations = $"SELECT COUNT(*) FROM candidate_register WHERE event = '{CandidateFamily.Registered}';";
        const string Settings = "SELECT COUNT(*) FROM provisional_setting;";
        var asFrozen = Count(registrations);

        // The last night before the hold began, Friday 13 Nov 2026's: the three changes approved at the run of 7 Nov register.
        Approve("20261107T120000Z");
        LargeSession(store, "2026-11-13");

        var applied = await new LoopApply(At(2026, 11, 13, 23, 35), store.DatabaseFile, null).NightAsync("night-before");

        Assert.Equal(
            [$"GSPC|{DipRule.Name}|applied", $"GSPC|{QualityRule.Name}|applied", $"MID|{BreakoutRule.Name}|applied"],
            applied.Applications.Select(one => $"{one.Index}|{one.Family}|{(one.Applied ? "applied" : "refused")}").Order(StringComparer.Ordinal));

        var (registered, stored) = (Count(registrations), Count(Settings));

        Assert.True(registered > asFrozen);

        // Every night since: the first, one run after midnight UTC before the run of 6 Feb 2027 the hold was first given to end at, the
        // first night after that run, and one a season on. Each answers the three approvals its month's run holds.
        (string Run, string Session, Core.Time.FixedClock Clock)[] nights =
        [
            ("20261114T120000Z", "2026-11-16", At(2026, 11, 16, 23, 35)),
            ("20270102T120000Z", "2027-02-05", At(2027, 2, 6, 0, 35)),
            ("20270206T120000Z", "2027-02-08", At(2027, 2, 8, 23, 35)),
            ("20270501T120000Z", "2027-05-03", At(2027, 5, 3, 22, 35)),
        ];

        foreach (var (at, (run, session, clock)) in nights.Index())
        {
            Approve(run);
            LargeSession(store, session);

            var refused = await new LoopApply(clock, store.DatabaseFile, null).NightAsync($"night-{session}");

            Assert.Equal(
                [$"GSPC|{DipRule.Name}|refused|{ChangeRefusedWords}", $"GSPC|{QualityRule.Name}|refused|{ChangeRefusedWords}", $"MID|{BreakoutRule.Name}|refused|{ChangeRefusedWords}"],
                refused.Applications.Select(one => $"{one.Index}|{one.Family}|{(one.Applied ? "applied" : "refused")}|{one.Words}").Order(StringComparer.Ordinal));
            Assert.Equal(0, refused.Waiting);
            // By the last of them the rules the three replaced on 13 Nov have run their 63 sessions, and the night writes their
            // retirement and nothing else.
            Assert.Equal(session == "2027-05-03", refused.WroteFrom is not null);
            Assert.Equal((registered, stored), (Count(registrations), Count(Settings)));
            Assert.Equal(3 * (at + 1), Count($"SELECT COUNT(*) FROM loop_applied WHERE outcome = '{LoopDecisions.Refused}' AND words = '{ChangeRefusedWords}';"));
        }
    }

    // The shipped sources that hold the refusal outside their comments.
    // see: A comment or a blank line moves no pin, and every other change to a pinned source does
    static readonly string[] ApprovalFreezeSources =
    [
        "src/EquityBrief.Api/Program.cs",
        "src/EquityBrief.Api/Reading/ReadApi.Approval.cs",
        "src/EquityBrief.Core/Candidates/RuleFreezeDates.cs",
        "src/EquityBrief.Web/Marks/MarkRenderer.Loop.cs",
        "src/EquityBrief.Worker/Loop/LoopApply.cs",
        "src/EquityBrief.Worker/Loop/PromotionSwap.cs",
    ];

    // No source a rule's version pins is one of them, so no rule's version moves.
    [Fact]
    public void NoSourceARulesVersionPinsIsOneTheRefusalOfAnApprovalInsideTheFreezeWrites()
    {
        var pinned = CandidateEvaluators.All
            .SelectMany(evaluator => evaluator.OwnSources)
            .Concat(CandidateEvaluator.EvaluationSources)
            .Concat(RuleHooks.Sources)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        Assert.True(pinned.Length >= 30, $"Read {pinned.Length} pinned source(s), expected at least 30.");
        Assert.All(ApprovalFreezeSources, path => Assert.True(File.Exists(Path.Combine(Repository.Root, path)), path));
        Assert.Empty(ApprovalFreezeSources.Intersect(pinned, StringComparer.Ordinal));
    }
}
