using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, the strategy review: every row it added to the document is reached once and passes. It took none out.
public partial class ArchitectureConformance
{
    internal static string[] StrategyReviewRows =>
    [
        // The read before a buy: its catalogue and matrix rows, its stores, its limits, its question's trial and the row of an order
        // whose news, filings or results date could not be read.
        .. ComponentAccess.OrderNewsReaderRows,
        .. SchemaColumns.OrderNewsStoreRows,
        .. FixtureExpectations.OrderNewsClaims,

        // Whose news a story is: the test of its question, the stores, the limits and the pages' two rows.
        .. ComponentAccess.NewsQuestionTestRows,
        .. SchemaColumns.WhoseNewsStoreRows,
        .. ComponentAccess.TradeNewsStudyRows,
        .. SchemaColumns.NewsStudyStoreRows,
        .. FixtureExpectations.WhoseNewsClaims,
        .. Reading.ReadSurface.WhoseNewsPageClaims,

        // The month's winners: what keeps them, their store and the page's three parts.
        .. ComponentAccess.WinnersKeeperRows,
        .. SchemaColumns.MonthWinnerStoreRows,
        .. FixtureExpectations.WinnerClaims,

        // What each account did where the news held its order: the night's step, its component, its store and the pages' rows.
        CheckReach.Key(NightlyRunSteps.Heading, NightlyRun.AccountsStep),
        .. ComponentAccess.AccountFillerRows,
        .. SchemaColumns.AccountFillStoreRows,
        .. FixtureExpectations.OrderNewsPageClaims,

        // Why the paper trades lost money: the page's row and the limits each cause is told by.
        .. FixtureExpectations.WorthClaims,

        // A strategy the operator stops: its closing's component and the row of it.
        .. ComponentAccess.DipClosingRows,
        .. FixtureExpectations.StoppedDipClaims,

        // The closing of what replaced settings still held.
        .. ComponentAccess.ReplacedClosingRows,

        // The test of one account taking an index's six strategies' orders.
        .. ComponentAccess.SharedAccountTestRows,
        .. FixtureExpectations.SharedPaperClaims,
        .. FixtureExpectations.OlderVersionClaims,
        .. FixtureExpectations.EverythingRunningClaims,

        // The store of the tests stopped while they waited for a place.
        .. SchemaColumns.WaitingVariantStopStoreRows,

        // What a new test made on past prices, and the command that works it.
        .. SchemaColumns.TestPastStoreRows,
        .. ComponentAccess.TestPastRows,

        // The store of what an order opened outside its range did in it.
        .. SchemaColumns.RangeFillStoreRows,

        // The store of the filings a company's own sale is told from.
        .. SchemaColumns.OrderAgreementStoreRows,

        // The store of the days each stock's company began being bought out and stopped being so.
        .. SchemaColumns.StockDealStoreRows,

        // The stores of the market's stories an industry is read by and of the model's answers about them.
        .. SchemaColumns.IndustryNewsStoreRows,
    ];

    [Fact]
    public void EveryRowTheStrategyReviewAddedIsReachedOnceAndPassing()
    {
        var added = StrategyReviewRows;
        var report = Report();

        Assert.Equal(added.Length, added.Distinct(StringComparer.Ordinal).Count());
        Assert.All(added, key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
    }
}
