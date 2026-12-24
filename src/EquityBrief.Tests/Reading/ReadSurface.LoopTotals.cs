using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A test year's result, a proposal's result less the rule's and the same with the largest results left out are each a
// total over many trades, so each is said as one: the money made with $1 risked on each trade, or a book's points in all.
public partial class ReadSurface
{
    // Every place the Improvement loop's pages and Paper trading draw a total, each found by its own markup with the word
    // that says it is one.
    static readonly (string Kind, string Pattern, string Total)[] TotalsDrawn =
    [
        ("the row's trimmed total", "<span class=\"lr-trimmed\">.*?<span class=\"lr-count\">", " in all"),
        ("the trimmed part", "<li data-part=\"trimmed\" data-trimmed=\".*?</li>", " in all"),
        ("the bars' title", "<g data-year=\"[0-9]+\" data-current=\".*?</title>", " in all"),
        ("the split at the cutoff", "<p class=\"loop-cutoff\".*?</p>", " in all"),
        ("the trimmed check", "<li data-part=\"trimmed\" data-met=\".*?</li>", " in all"),
        ("a test year's bar", "<tr data-year=\"[0-9]+\" data-word=\"[^>]* title=\"[^\"]*\">", "a total of "),
    ];

    [Fact]
    public async Task NoTotalOnAnyLoopCheckUpOrPaperPageReadsAsARate()
    {
        var pages = (await LoopPagesForPlainWords()).Where(page => page.Page is PlainWords.LoopPage or PlainWords.PaperPage).ToList();

        using (var split = SplitAtTheCutoffStore())
        using (var host = new Host(split.Root))
        using (var client = host.CreateClient())
        {
            CompletePin(split, "2025-01-31");
            pages.Add((PlainWords.LoopPage, "a change reading a release reading, split at the cutoff", await client.GetStringAsync("/screens/loop?universe=400&strategy=drift")));
        }

        var found = TotalsDrawn.Select(kind => kind.Kind).Concat(TablesOfTotals.Select(table => table.Table)).Append(TestedTable).ToDictionary(kind => kind, _ => 0);

        foreach (var (_, drawn, html) in pages)
        {
            var page = WithoutPhoneHeads(WebUtility.HtmlDecode(html));
            var text = Regex.Replace(page, "<[^>]+>", " ");

            // A rate over a count of trades is the old form of every total, in the text and in a title alike.
            Assert.DoesNotMatch(@"per \$1 risked\s+over [\d,]+", Regex.Replace(text, @"\s+", " "));
            Assert.DoesNotMatch(@"title=""[^""]*\d risks", page);

            // A count takes its own singular or plural.
            Assert.DoesNotMatch(@"[a-z]\(s\)", Regex.Replace(text, @"\s+", " "));

            foreach (var (kind, pattern, total) in TotalsDrawn)
            {
                foreach (Match match in Regex.Matches(page, pattern, RegexOptions.Singleline))
                {
                    Assert.False(match.Value.Contains("per $1 risked", StringComparison.Ordinal), $"{drawn}: {kind} reads as a rate: {match.Value}");
                    Assert.True(match.Value.Contains(total, StringComparison.Ordinal), $"{drawn}: {kind} does not say it is a total: {match.Value}");
                    found[kind]++;
                }
            }

            foreach (var (table, pattern) in TablesOfTotals)
            {
                foreach (Match drew in Regex.Matches(page, pattern, RegexOptions.Singleline))
                {
                    foreach (Match cell in Regex.Matches(drew.Value, "<td class=\"r num\"[^>]*>.*?</td>", RegexOptions.Singleline))
                    {
                        Assert.True(cell.Value.Contains(" in all", StringComparison.Ordinal), $"{drawn}: a cell of {table} does not say it is a total: {cell.Value}");
                        found[table]++;
                    }
                }
            }

            // How far a change ended ahead with each side's biggest results left out is no total of everything it made, so its
            // cell never says "in all" and its table's heading names what is left out.
            foreach (Match drew in Regex.Matches(page, "<table class=\"cu-tried\">.*?</table>", RegexOptions.Singleline))
            {
                Assert.True(drew.Value.Contains("with the 5 biggest results on each side left out", StringComparison.Ordinal), $"{drawn}: {TestedTable} does not say what its leads leave out: {drew.Value}");

                foreach (Match cell in Regex.Matches(drew.Value, "<td class=\"r num\"[^>]*>.*?</td>", RegexOptions.Singleline))
                {
                    Assert.False(cell.Value.Contains(" in all", StringComparison.Ordinal), $"{drawn}: a cell of {TestedTable} says it is a total: {cell.Value}");
                    Assert.Matches("</span> (points|risking \\$1 on each trade)</td>$", cell.Value);
                    found[TestedTable]++;
                }
            }
        }

        Assert.All(found, kind => Assert.True(kind.Value > 0, $"No page drew {kind.Key}."));
    }

    const string TestedTable = "the changes tested";

    static readonly (string Table, string Pattern)[] TablesOfTotals =
    [
        ("the test years", "<table class=\"loop-years\".*?</table>"),
    ];

    // The words by hand: a swing family's total in money with a comma in its thousands and the trades it ran over, one trade
    // and none each said, a book's in points over its months, and a total that rounds to nought with no sign.
    [Fact]
    public void ATotalIsSaidWithItsThousandsItsTradesAndItsMonths()
    {
        static string Row(string unit, double trimmed, LoopTestRow year) =>
            WebUtility.HtmlDecode(new MarkRenderer().LoopProposalRow(new LoopProposalRow("drift", "the grid", "the change", "the rule today", unit, year.ProposedUnits, 19, 0.2, false, false, 4, 2, trimmed, true, 0.1, 3, false), [year], string.Empty, null, "MID"));

        static string Cells(string unit, LoopTestRow year) =>
            string.Join(" | ", Regex.Matches(Row(unit, 1, year), "<td class=\"r num\"[^>]*>(.*?)</td>").Select(cell => Regex.Replace(cell.Groups[1].Value, "<[^>]+>", string.Empty)));

        Assert.Equal(
            "+$36.00 in all, risking $1 on each of 234 trades | +$1,503.95 in all, risking $1 on each of 1,181 trades",
            Cells("risks", new LoopTestRow("drift", "the grid", 2022, true, "a", 234, 1181, 36.0, 1503.95)));
        Assert.Equal(
            "-$223.27 in all, risking $1 on 1 trade | $0.00 in all, with no trade",
            Cells("risks", new LoopTestRow("drift", "the grid", 2022, true, "a", 1, 0, -223.27, 0)));
        Assert.Equal(
            "+12.40 points in all over 36 months | -1,240.00 points in all over 1 month",
            Cells("points", new LoopTestRow("drift", "the grid", 2022, true, "a", 36, 1, 0.124, -12.4)));
        Assert.Equal(
            "$0.00 in all, risking $1 on each of 5 trades | +$2.00 in all, risking $1 on each of 5 trades",
            Cells("risks", new LoopTestRow("drift", "the grid", 2022, true, "a", 5, 5, -0.004, 2)));

        var row = Row("risks", -223.27, new LoopTestRow("drift", "the grid", 2022, true, "a", 234, 1181, 36.0, 1503.95));

        Assert.Contains("the rule today +$36.00 in all, risking $1 on each of 234 trades; the proposal +$1,503.95 in all, risking $1 on each of 1,181 trades</title>", row, StringComparison.Ordinal);
        Assert.Contains("<span class=\"loss\">-$223.27</span> in all, risking $1 on each trade, the proposal's total less the rule's with the 5 largest results by size left out of each side; it needed above nothing", row, StringComparison.Ordinal);
    }

    // A change's row as it reads with its markup taken out: its years better, its total with the largest results left out
    // and its count against what it needs, each apart from the next, a count said in its singular at one.
    [Fact]
    public void AChangesRowKeepsItsFiguresApartAndSaysWhatEachOneIs()
    {
        static string Figures(string unit, int units, double? trimmed)
        {
            var row = new MarkRenderer().LoopProposalRow(new LoopProposalRow("drift", "the grid", "the change", "the rule today", unit, units, 19, 0.2, false, false, 4, 2, trimmed, true, 0.1, 3, false), [], string.Empty, null, "MID");

            return Regex.Replace(Regex.Match(row, "<span class=\"lr-figures\">(.*?)</summary>", RegexOptions.Singleline).Groups[1].Value, "<[^>]+>", string.Empty);
        }

        Assert.Equal(
            "better in 2 of 4 · -$223.27 in all, risking $1 on each trade, against today's rule with the 5 largest results on each side left out · 1,052 trades, 300 needed",
            Figures("risks", 1052, -223.27));
        Assert.Equal(
            "better in 2 of 4 · +1.20 points in all, against today's rule with the 5 largest results on each side left out · 40 months, 36 needed",
            Figures("points", 40, 0.012));
        Assert.EndsWith(" · 1 trade, 300 needed", Figures("risks", 1, 0), StringComparison.Ordinal);
        Assert.EndsWith(" · 1 month, 36 needed", Figures("points", 1, 0), StringComparison.Ordinal);
        Assert.Contains(" · no total held against today's rule with the 5 largest results on each side left out · ", Figures("risks", 1, null), StringComparison.Ordinal);
    }
}
