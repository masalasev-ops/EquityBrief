using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, phase 25: every row each landed checkpoint added reached once and passing, and the rows phase 24's
// report names after it the ones the phase landed. The plan states no pair for the phase; each checkpoint's entry states its
// counts off the phase report.
public partial class ArchitectureConformance
{
    // The rows each checkpoint of phase 25 landed so far, in the plan's order, and the rows each took out: none at 25.0, its
    // planning; the verdict sums' component, their stores, section 17's row of the live line's wait and section 18's row of
    // a year of bills the Treasury refuses; none at 25.2, which widened what stood; the stores of each rule's years and
    // markets; none at 25.4 to 25.6, which added columns to stores that stood; the store of each rule's revisions; none at 25.8
    // and 25.9, which added rows to stores that stood; the rule page's four cards; and the picker's accounts' card.
    static (string Checkpoint, string[] Added, string[] Taken)[] PhaseTwentyFiveLanded =>
    [
        ("25.0", [], []),
        ("25.1", [.. FixtureExpectations.VerdictSumsRows], []),
        ("25.2", [], []),
        ("25.3", [.. FixtureExpectations.VerdictSplitsRows], []),
        ("25.7", [.. FixtureExpectations.VerdictRevisionRows], []),
        ("25.10", [.. Reading.ReadSurface.VerdictPageRows], []),
        ("25.11", [.. Reading.ReadSurface.PickerSumsRows], []),
        ("25.12", [.. Reading.ReadSurface.LoopSumsRows], []),
    ];

    [Fact]
    public void EveryRowPhaseTwentyFiveLandedIsReachedOnceAndPassing()
    {
        var landed = PhaseTwentyFiveLanded;
        var rows = landed.SelectMany(part => part.Added).ToArray();
        var taken = landed.SelectMany(part => part.Taken).ToArray();
        var report = Report();

        Assert.Equal(rows.Length, rows.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(AfterPhaseTwentyFour.Order(StringComparer.Ordinal), rows.Concat(AfterPhaseTwentyFive).Order(StringComparer.Ordinal));
        Assert.All(rows.Except(TakenOutAfterPhaseTwentyFive), key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
        Assert.All(taken.Concat(rows.Intersect(TakenOutAfterPhaseTwentyFive)), key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
    }
}
