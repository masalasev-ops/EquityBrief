using System.Net;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A rule's second trade of a stock its account held stays in the account, its cash spent and its sale paid in, and is left out of
// the rule's results: walked for those, its values, return and worst fall count without what it made or lost. Its statement adds up
// with the line saying what that was, its return is its money over what it started with, and the rule's own result is named beside it.
// see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
// see: An account's return is its money over what it started with, and its rule's own result is named beside it
public partial class ReadSurface
{
    static readonly DateOnly[] LeftOutDays = [.. Enumerable.Range(1, 8).Select(day => new DateOnly(2026, 10, day))];

    // MO bought on 1 Oct, again on 3 Oct while held, sold 6 Oct at 110, and a third time on 4 Oct, each 100 shares at 100 in an
    // account of 100,000 with no costs. MO closes at 100 to 3 Oct, 105 on 5 and 6 Oct, 90 on 7 Oct and 105 on 8 Oct.
    static readonly PaperTrade[] HeldTwice =
    [
        new("MO", LeftOutDays[0], 100m, 99.9m, null, null, null, 1, Listed: new DateOnly(2026, 9, 30)),
        new("MO", LeftOutDays[2], 100m, 99.9m, LeftOutDays[5], 110m, null, 1, Listed: LeftOutDays[1]),
        new("MO", LeftOutDays[3], 100m, 99.9m, null, null, null, 1, Listed: LeftOutDays[2]),
    ];

    static decimal? LeftOutClose(string ticker, DateOnly session) =>
        session < LeftOutDays[4] ? 100m : session == LeftOutDays[6] ? 90m : 105m;

    static PaperWalk LeftOutWalk(bool leaveOut) =>
        PaperAccount.Walk(AccountSettings.Example with { PositionCap = PaperAccount.AccountCap }, HeldTwice, LeftOutDays, LeftOutClose, leaveOutHeldTwice: leaveOut);

    // Worked by hand. Every walk holds 81,000 in cash and the first and third trades, 20,000 at cost, and is worth 102,000 on 8 Oct.
    // Walked as a rule's account, its results take out the second trade's 1,000 once sold and its 500 or 1,000 open, and the third
    // trade's open result: 100,500 on 5 and 6 Oct, 99,000 on 7 Oct when MO is at 90 and 100,500 at the end, a return of 0.5% and a
    // worst fall of 1,500 from 100,500. Walked keeping them, it is 101,500 and 102,000, then 99,000 and 102,000, a return of 2% and a
    // worst fall of 3,000 from 102,000. Every trade is bought with the same shares either way.
    [Fact]
    public void ARulesSecondTradeOfAStockItHeldStaysInTheAccountAndIsLeftOutOfItsResults()
    {
        var results = LeftOutWalk(true);
        var kept = LeftOutWalk(false);

        Assert.Equal([100_000m, 100_000m, 100_000m, 100_000m, 100_500m, 100_500m, 99_000m, 100_500m], results.Values.Select(one => one.Value));
        Assert.Equal([100_000m, 100_000m, 100_000m, 100_000m, 101_500m, 102_000m, 99_000m, 102_000m], kept.Values.Select(one => one.Value));
        Assert.Equal((81_000m, 20_000m, 2, 102_000m, 1_500m), (results.Cash, results.Invested, results.Open, results.Held, results.LeftOut));
        Assert.Equal((81_000m, 20_000m, 2, 102_000m, 0m), (kept.Cash, kept.Invested, kept.Open, kept.Held, kept.LeftOut));
        Assert.Equal((Statistic.FromRatio(0.005m), Statistic.FromRatio(1_500m / 100_500m)), (results.Return, results.WorstDrop));
        Assert.Equal((Statistic.FromRatio(0.02m), Statistic.FromRatio(3_000m / 102_000m)), (kept.Return, kept.WorstDrop));
        Assert.Equal([false, true, true], results.Trades.Select(one => one.LeftOut));
        Assert.All(kept.Trades, one => Assert.False(one.LeftOut));
        Assert.Equal(kept.Trades.Select(one => one.Shares), results.Trades.Select(one => one.Shares));
        Assert.All(results.Trades, one => Assert.Equal(100L, one.Shares));

        // An account that never held a stock twice walks to the same figures whichever way it is walked.
        var once = HeldTwice.Take(1).Concat([HeldTwice[1] with { Ticker = "MSCI" }]).ToArray();
        var onceLeftOut = PaperAccount.Walk(AccountSettings.Example with { PositionCap = PaperAccount.AccountCap }, once, LeftOutDays, LeftOutClose, leaveOutHeldTwice: true);
        var onceKept = PaperAccount.Walk(AccountSettings.Example with { PositionCap = PaperAccount.AccountCap }, once, LeftOutDays, LeftOutClose);

        Assert.Equal(onceKept.Values, onceLeftOut.Values);
        Assert.Equal((onceKept.Return, onceKept.WorstDrop, onceKept.Cash, 0m), (onceLeftOut.Return, onceLeftOut.WorstDrop, onceLeftOut.Cash, onceLeftOut.LeftOut));

        // The account a page is handed holds every trade in its values and its return, and beside them the rule's own result where they
        // are not the same.
        static (double? Return, double? RuleReturn, decimal Now) Viewed(PaperTrade[] trades)
        {
            var source = new PaperAccountSource("variant-1", "pullback", PaperAccountView.Variant, "Variant", "words", null, false, [.. trades.Select(trade => (trade, (double?)null))], LeftOutDays[0]);
            var view = Assert.Single(PaperBooks.Views([source], [], [], AccountSettings.Example, LeftOutDays, LeftOutDays[^1], LeftOutClose, _ => null));

            return (view.Walk!.Return, view.RuleReturn, view.Walk.Values[^1].Value);
        }

        Assert.Equal((kept.Return, results.Return, 102_000m), Viewed(HeldTwice));
        Assert.Equal((onceKept.Return, (double?)null, onceKept.Values[^1].Value), Viewed(once));

        // Every rule's and book's account leaves such a trade out, and the operator's own never does.
        Assert.Equal([true, true, true, false], new[] { PaperAccountView.Live, PaperAccountView.Provisional, PaperAccountView.Variant, PaperAccountView.You }.Select(PaperBooks.LeavesOutHeldTwice));
    }

    // The rule's statement: started with 100,000, its closed result none and its open result the first trade's 500, the 1,500
    // left out of its results, its account 102,000, its cash and open trades the same. It made 2,000, a return of 2%, and the rule's own
    // result, without the 1,500, is the walk's 0.5%, named beneath. The row says what was left out and of which stock, each second
    // trade's row says it was bought again and left out, and the check's own words name the line. With nothing left out the two are
    // one, and the row names no other result.
    [Fact]
    public void ARulesStatementAddsUpWithTheLineSayingWhatItsTradesLeftOutOfItsResultsMadeOrLost()
    {
        var walk = LeftOutWalk(true);
        var statement = PaperStatement.Of(walk, 100_000m, LeftOutClose);

        Assert.Equal((100_000m, 102_000m, 81_000m, 21_000m), (statement.Started, statement.Now, statement.Cash, statement.InOpen));
        Assert.Equal((0m, 500m, 1_500m), (statement.Closed, statement.OpenResult, statement.LeftOut));
        Assert.True(statement.AddsUp);
        Assert.Equal((2_000m, Statistic.FromRatio(0.02m)), (statement.Made, statement.Return));
        Assert.Equal((walk.Return, Statistic.FromRatio(0.005m)), (statement.RuleReturn, statement.RuleReturn));
        Assert.Equal("The rule's own result, leaving out what it bought of a stock it already held: +0.5%", Words(SameFigures.RuleSaid("GSPC", "pullback", statement)!).Trim());

        var whole = statement with { Trades = [.. statement.Trades.Select(trade => trade with { LeftOut = false })] };

        Assert.Equal((statement.Return, statement.Return), (whole.Return, whole.RuleReturn));
        Assert.Null(SameFigures.RuleSaid("GSPC", "pullback", whole));

        var head = new PaperAccountView("list-pullback", "pullback", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 3, 1, null, LeftOutDays[0]);
        var page = new PaperPageView([head], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement = [new PaperStatementRow("pullback", "list-pullback", "revision 1", false, statement)],
        };
        var summary = WebUtility.HtmlDecode(MarkRenderer.StatementSummary(page, new PaperLink("500")));
        var closed = WebUtility.HtmlDecode(MarkRenderer.StatementClosed(page, new PaperLink("500")));
        var open = WebUtility.HtmlDecode(MarkRenderer.StatementOpen(page));

        Assert.Contains("data-left-out=\"1500.00\" data-as-worded>Left out of the rule's results: +$1,500, its 2 trades of MO bought while it already held the stock</span>", summary, StringComparison.Ordinal);
        Assert.Contains("plus what any trade left out of the rule's results made or lost, is its account now", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("data-adds=\"no\"", summary, StringComparison.Ordinal);
        Assert.Contains("data-adds=\"yes\"", summary, StringComparison.Ordinal);
        Assert.Matches("<span data-same=\"GSPC pullback made\"><span class=\"[^\"]+\">\\+\\$2,000</span></span>", summary);
        Assert.Contains("leaving out what it bought of a stock it already held: <span data-same=\"GSPC pullback rule-return\">", summary, StringComparison.Ordinal);
        Assert.Contains(OrderStatuses.AgainLeftOut, Assert.Single(Blocks(closed, "<tr class=\"st-trade\".*?</tr>")), StringComparison.Ordinal);
        Assert.Contains("+$500 of it left out of the rule's results", open, StringComparison.Ordinal);
        Assert.Null(MarkRenderer.HeldTwiceLeftOut(PaperStatement.Of(LeftOutWalk(false), 100_000m, LeftOutClose)));
    }
}
