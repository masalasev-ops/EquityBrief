using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, phase 27: every row each landed checkpoint added reached once and passing, and every row it took out
// in no claim. The plan states no pair for the phase; each checkpoint's entry states its counts off the phase report.
public partial class ArchitectureConformance
{
    // The rows each checkpoint of phase 27 landed so far, in the plan's order, and the rows each took out: none at 27.0, its
    // planning, nor at the January run's own change nor with phase 26's findings, which widened rows that stood; at 27.1 the order
    // news reader's row of the catalogue and of the matrix, its five stores, section 17's rows of its limits and of its question's
    // trial, and section 18's row of an order whose news, filings or results date could not be read; and at 27.2 the night's step of
    // the accounts, the account filler's row of the catalogue and of the matrix, its store, and the pages' three rows of the orders
    // the news holds and of a strategy's two accounts; and at 27.2a the page's row of why the paper trades lost money and section 17's
    // of what each cause is told by; and at 27.2b the dip closing's row of the catalogue and of the matrix and section 18's of a
    // strategy the operator stops; and at 27.2c the store of what an order opened outside its range did in it.
    static (string Checkpoint, string[] Added, string[] Taken)[] PhaseTwentySevenLanded =>
    [
        ("27.0", [], []),
        ("27.1", [.. ComponentAccess.OrderNewsReaderRows, .. SchemaColumns.OrderNewsStoreRows, .. FixtureExpectations.OrderNewsClaims], []),
        ("27.2",
        [
            CheckReach.Key(NightlyRunSteps.Heading, NightlyRun.AccountsStep),
            .. ComponentAccess.AccountFillerRows,
            .. SchemaColumns.AccountFillStoreRows,
            .. FixtureExpectations.OrderNewsPageClaims,
        ],
        []),
        ("27.2a", [.. FixtureExpectations.WorthClaims], []),
        ("27.2b", [.. ComponentAccess.DipClosingRows, .. FixtureExpectations.StoppedDipClaims], []),
        ("27.2c", [.. SchemaColumns.RangeFillStoreRows], []),
    ];

    // The rows the document gains and loses after phase 26's report, which every earlier phase's figure names beside its own.
    internal static string[] AfterPhaseTwentySix => [.. PhaseTwentySevenLanded.SelectMany(part => part.Added)];

    internal static string[] TakenOutAfterPhaseTwentySix => [.. PhaseTwentySevenLanded.SelectMany(part => part.Taken)];

    [Fact]
    public void EveryRowPhaseTwentySevenLandedIsReachedOnceAndPassingAndEveryRowItTookOutIsInNoClaim()
    {
        var added = AfterPhaseTwentySix;
        var taken = TakenOutAfterPhaseTwentySix;
        var report = Report();

        Assert.Equal(added.Length, added.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(taken.Length, taken.Distinct(StringComparer.Ordinal).Count());
        Assert.All(added.Except(taken), key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
        Assert.All(taken, key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
    }
}
