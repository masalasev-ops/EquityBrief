using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, phase 26: every row each landed checkpoint added reached once and passing, and every row it took out
// in no claim. The plan states no pair for the phase; each checkpoint's entry states its counts off the phase report.
public partial class ArchitectureConformance
{
    // The rows each checkpoint of phase 26 landed so far, in the plan's order, and the rows each took out: none at 26.0, its
    // planning; and at 26.1 the bar's five rows with section 17's row of its search and light and section 18's two of neither
    // answered, the Run page's rows of a task the operator paused and of what a run overnight did not do, and the part of the
    // night's state on Plans that leads to the Run page, for the parts and banners those took the place of. None at 26.2, whose
    // table of each strategy's one name is placed whole under plain-words, which holds it to the list word for word, and none at
    // 26.3, whose table of the one form of each date, time and amount is placed there too. None at 26.4, whose mark of a chance
    // of luck takes the place, in one row, of the meter the Loop page's proposals were drawn with; at 26.5 section 17's row of how
    // long a heading runs; at 26.8 its row of how many of a table's rows may read alike and its row of a chart's mark in black; at
    // 26.9 its row of how many times a page may say one sentence; at 26.16 its row of what a page may weigh as it opens; and at
    // 26.20 the story writer's row of the catalogue and of the matrix, its store and section 18's row of its answer refused; and at
    // the closing stage section 17's rows of a trade's per cent of cost and of a figure drawn with no dollar sign.
    static (string Checkpoint, string[] Added, string[] Taken)[] PhaseTwentySixLanded =>
    [
        ("26.0", [], []),
        ("26.1", [.. Reading.ReadSurface.BarRows], [.. Reading.ReadSurface.RetiredWarningRows]),
        ("26.2", [], []),
        ("26.3", [], []),
        ("26.4", [], []),
        ("26.5", [CheckReach.Key(Scope.LimitsTable, "A page's headings")], []),
        ("26.8", [CheckReach.Key(Scope.LimitsTable, "A table's repeated rows"), CheckReach.Key(Scope.LimitsTable, "A chart's mark in black")], []),
        ("26.9", [CheckReach.Key(Scope.LimitsTable, "A page's repeated sentences")], []),
        ("26.16", [CheckReach.Key(Scope.LimitsTable, "A page as it opens")], []),
        ("26.20", [.. ComponentAccess.TradeStoryRows, .. SchemaColumns.TradeStoryStoreRows, .. FixtureExpectations.TradeStoryClaims], []),
        ("26.14a", [.. SchemaColumns.VerdictBasisStoreRows], []),
        ("26.21", [CheckReach.Key(Scope.LimitsTable, "A trade's per cent of cost"), CheckReach.Key(Scope.LimitsTable, "A figure with no dollar sign")], []),
    ];

    // The rows the document gains and loses after phase 25's report, which every earlier phase's figure names beside its own.
    internal static string[] AfterPhaseTwentyFive => [.. PhaseTwentySixLanded.SelectMany(part => part.Added), .. AfterPhaseTwentySix];

    internal static string[] TakenOutAfterPhaseTwentyFive => [.. PhaseTwentySixLanded.SelectMany(part => part.Taken), .. TakenOutAfterPhaseTwentySix];

    [Fact]
    public void EveryRowPhaseTwentySixLandedIsReachedOnceAndPassingAndEveryRowItTookOutIsInNoClaim()
    {
        var added = AfterPhaseTwentyFive;
        var taken = TakenOutAfterPhaseTwentyFive;
        var report = Report();

        Assert.Equal(added.Length, added.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(taken.Length, taken.Distinct(StringComparer.Ordinal).Count());
        Assert.All(added.Except(taken), key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
        Assert.All(taken, key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
    }
}
