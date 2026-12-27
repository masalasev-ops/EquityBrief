using System.Net;
using EquityBrief.Core.Cards;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: Past picks gone, its address and each of its filters opening Paper trading's Accounts on the index it
// named in the server's map and the shell's script alike, no menu naming it, and the statement drawing a store whose accounts
// hold no trade.
// see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
public partial class ReadSurface
{
    internal const string PastPicksHeading = "15.17 Past picks";

    // The rows taken out with Past picks: every row of Past picks' table the earlier checks reached, each counted where it landed and in
    // no claim now, and Tonight's market line's part naming it.
    internal static string[] RetiredPastPicksRows =>
    [
        .. new[] { PastPicksClaims, FamilyPagesClaims, DipPageRows, HeavyweightPageClaims, PaperRows, FundamentalsScreenClaims, OpenTradeClaims }
            .SelectMany(rows => rows)
            .Where(key => key.StartsWith(CheckReach.Key(PastPicksHeading, string.Empty), StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal),
        CheckReach.Key(PastPicksHeading, "Every trade, each column heading saying what its column holds while the pointer is over it"),
        CheckReach.Key("15.7 Tonight", "The market line, the trades still open linking to Past picks"),
    ];

    // The rows added in their place: Tonight's market line linking to Accounts, and Paper trading's row of Past picks' old
    // address.
    internal static string[] PastPicksMovedRows =>
    [
        CheckReach.Key("15.7 Tonight", "The market line, the trades still open linking to Paper trading's Accounts"),
        CheckReach.Key("15.21 Paper trading", "Past picks' old address"),
    ];

    // The rows the pages made plain added: the Run page's board, the Loop page's parts, a stock's tabs, the History page's
    // parts and the Ledger page's verdict.
    internal static string[] PagesMadePlainRows =>
    [
        CheckReach.Key("15.10 Run", "Is everything running"),
        CheckReach.Key(Harness.Scope.LoopPage, "Still being judged"),
        CheckReach.Key(Harness.Scope.LoopPage, "The month's changes"),
        CheckReach.Key(Harness.Scope.LoopPage, "The loop's own pages"),
        CheckReach.Key("15.22 Chart", "The tabs"),
        CheckReach.Key("15.25 History", "The parts of the history"),
        CheckReach.Key(Harness.Scope.LimitsTable, "The Ledger page's verdict"),
    ];

    [Theory]
    [InlineData("#/picks", "#/paper/accounts", "/screens/paper/accounts")]
    [InlineData("#/picks?universe=400", "#/paper/accounts?universe=400", "/screens/paper/accounts?universe=400")]
    [InlineData("#/picks?setup=dip&universe=600", "#/paper/accounts?universe=600", "/screens/paper/accounts?universe=600")]
    [InlineData("#/picks?status=open&setup=breakout", "#/paper/accounts", "/screens/paper/accounts")]
    public void PastPicksOldAddressOpensAccountsOnTheIndexItNamed(string old, string moved, string server)
    {
        var cut = old.IndexOf('?', StringComparison.Ordinal);
        var (path, query) = SinglePageApp.PaperMoved(cut < 0 ? old : old[..cut], cut < 0 ? string.Empty : old[(cut + 1)..]);

        Assert.Equal(moved, path + (query.Length == 0 ? string.Empty : "?" + query));
        Assert.Equal(server, SinglePageApp.ServerRouteOf(old));
    }

    [Fact]
    public void TheShellMovesPastPicksAddressToAccountsAndNoMenuNamesIt()
    {
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains("if (path === '#/picks') { const index = held.get('universe'); return ['#/paper/accounts', index ? 'universe=' + encodeURIComponent(index) : '']; }", shell, StringComparison.Ordinal);
        Assert.Contains("} else if (path === '#/paper' || path === '#/account' || path === '#/picks' || path === '#/paper/accounts') {", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"#/picks", shell, StringComparison.Ordinal);
        Assert.DoesNotContain(">Past picks<", shell, StringComparison.Ordinal);
    }

    // A heavyweights holding Past picks drew beside its size cut keeps it on the statement's closed trades: the edge after costs
    // its fill stored, a fraction of the buy; a pullback trade's edge, against the same plan on every member, is not drawn.
    [Fact]
    public void AHeavyweightsHoldingsClosedRowSaysHowItDidAgainstItsSizeCut()
    {
        var last = new DateOnly(2026, 11, 6);
        PaperTaken[] held = [new(new PaperTrade("HW", new DateOnly(2026, 10, 1), 40m, null, new DateOnly(2026, 11, 2), 42m, null, 1, BookHoldings: 11, Edge: 0.03), 10, null)];
        PaperTaken[] listed = [new(new PaperTrade("PB", new DateOnly(2026, 10, 1), 50m, 47m, new DateOnly(2026, 11, 3), 55m, null, 1, Edge: 1.5), 10, null)];
        decimal? Close(string ticker, DateOnly day) => null;
        PaperStatementRow Row(string family, PaperTaken[] taken) =>
            new(family, family, "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(new PaperWalk([(new DateOnly(2026, 11, 2), 10_000m), (new DateOnly(2026, 11, 3), 10_000m), (last, 10_000m)], taken, 1, 0, 0, null, null, null, null, null, []) { Cash = 10_000m }, 10_000m, Close));
        var page = new PaperPageView([], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement = [Row(EquityBrief.Core.Families.HeavyweightRule.Name, held), Row("pullback", listed)],
        };
        var closed = WebUtility.HtmlDecode(MarkRenderer.StatementClosed(page, new PaperLink("500")));

        string RowOf(string ticker)
        {
            var from = closed.IndexOf($"data-ticker=\"{ticker}\"", StringComparison.Ordinal);

            return closed[from..closed.IndexOf("</tr>", from, StringComparison.Ordinal)];
        }

        Assert.Contains("<span class=\"row-note\" data-cut-edge=\"0.03\"><span class=\"gain\">+3.0%</span> against its size cut, after costs</span>", RowOf("HW"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-cut-edge", RowOf("PB"), StringComparison.Ordinal);
    }

    // Section 18's row of no trade bought: each account at what it started with and adding up, and the open and closed trades
    // each one line with no table beneath.
    [Fact]
    public void AStatementWhoseAccountsHoldNoTradeDrawsEachAtWhatItStartedWith()
    {
        var walk = new PaperWalk([(new DateOnly(2026, 11, 6), 10_000m)], [], 0, 0, 0, null, null, null, null, null, []) { Cash = 10_000m };
        decimal? Close(string ticker, DateOnly day) => null;
        var head = new PaperAccountView("live", "pullback", PaperAccountView.Live, "V1", "the S&P 500 pullback rule", "not tested yet", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 11, 2));
        var page = new PaperPageView([head], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement = [new PaperStatementRow("pullback", "live", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(walk, 10_000m, Close))],
        };
        var summary = WebUtility.HtmlDecode(MarkRenderer.StatementSummary(page, new PaperLink("500")));
        var open = WebUtility.HtmlDecode(MarkRenderer.StatementOpen(page));
        var closed = WebUtility.HtmlDecode(MarkRenderer.StatementClosed(page, new PaperLink("500")));

        Assert.Matches("data-adds=\"yes\" data-family=\"pullback\"[^>]*>.*?data-started=\"10000.00\".*?data-closed-result=\"0.00\".*?data-open-result=\"0.00\".*?data-now=\"10000.00\".*?data-cash=\"10000.00\".*?data-in-open=\"0.00\"", summary);
        Assert.Contains("<span class=\"row-note\">revision 1, since <span data-same=\"GSPC pullback since\">2 Nov</span> · <span data-same=\"GSPC pullback trades\">no trades yet</span></span>", summary, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.NotAddingUp(summary));
        Assert.Contains("No rule holds a trade tonight.</p>", open, StringComparison.Ordinal);
        Assert.Contains("No trade closed yet</p>", closed, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", open + closed, StringComparison.Ordinal);
    }
}
