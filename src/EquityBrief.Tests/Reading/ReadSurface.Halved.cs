using System.Net;
using EquityBrief.Core.Cards;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, 21.9: a trade a rule standing at the graded exposure sized at half, drawn on its account's statement with its
// mark and its row's flag, open or closed, and a trade sized whole with neither.
// see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
public partial class ReadSurface
{
    // The row of paper trading's table this check reaches from 21.9.
    internal static readonly string[] HalvedClaims =
    [
        CheckReach.Key("15.21 Paper trading", Scope.PaperHalvedTrade),
    ];

    [Fact]
    public void ATradeSizedAtHalfIsMarkedOnItsAccountsStatementAndOneSizedWholeIsNot()
    {
        var last = new DateOnly(2026, 11, 6);
        PaperTaken[] taken =
        [
            new(new PaperTrade("AAA", new DateOnly(2026, 11, 3), 20m, 18m, null, null, null, 1, Halved: true), 10, null),
            new(new PaperTrade("BBB", new DateOnly(2026, 11, 4), 30m, 27m, null, null, null, 2), 10, null),
            new(new PaperTrade("CCC", new DateOnly(2026, 11, 2), 40m, 36m, new DateOnly(2026, 11, 5), 44m, null, 3, Halved: true), 5, null),
        ];
        var walk = new PaperWalk([(new DateOnly(2026, 11, 5), 10_000m), (last, 10_020m)], taken, 3, 1, 0, null, null, null, null, null, []) { Cash = 9_520m };
        decimal? Close(string ticker, DateOnly day) => 20m;
        var head = new PaperAccountView("graded", "drift", PaperAccountView.Variant, "V7", "the S&P 400 drift rule, graded", "not tested yet", null, "risks", [], null, 3, 1, null, new DateOnly(2026, 11, 2));
        var page = new PaperPageView([head], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement = [new PaperStatementRow("drift", "graded", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(walk, 10_000m, Close))],
        };
        var open = WebUtility.HtmlDecode(MarkRenderer.StatementOpen(page));
        var closed = WebUtility.HtmlDecode(MarkRenderer.StatementClosed(page, new PaperLink("500")));

        static string Row(string html, string ticker)
        {
            var from = html.IndexOf($"data-ticker=\"{ticker}\"", StringComparison.Ordinal);

            return html[from..html.IndexOf("</tr>", from, StringComparison.Ordinal)];
        }

        Assert.Contains("data-halved=\"true\"", Row(open, "AAA"), StringComparison.Ordinal);
        Assert.Contains(">half size</span>", Row(open, "AAA"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-halved", Row(open, "BBB"), StringComparison.Ordinal);
        Assert.DoesNotContain("half size", Row(open, "BBB"), StringComparison.Ordinal);
        Assert.Contains("data-halved=\"true\"", Row(closed, "CCC"), StringComparison.Ordinal);
        Assert.Contains(">half size</span>", Row(closed, "CCC"), StringComparison.Ordinal);
    }
}
