using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A table draws no more than four rows reading alike, its figures, dates and stocks set aside, and rows sharing a key
// stand in a group with its count, every row of it inside. The sweep finds five planted where they were planted, four pass, and
// the same five inside a group pass.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public partial class ReadSurface
{
    static string RowsReading(int rows, string words) =>
        string.Concat(Enumerable.Range(1, rows).Select(at => $"<tr><td><a href=\"#/name/T{at}\">T{at}</a></td><td>{at} Dec 2026</td><td>{words}</td><td>${at}.25</td></tr>"));

    [Fact]
    public void FiveRowsReadingAlikeAreAFindingAndFourOrAGroupOfThemAreNone()
    {
        const string Words = "Not bought: its account held no cash";

        Assert.Equal([("not bought its account held no cash", 5)], RepeatedRows.Past("<table>" + RowsReading(5, Words) + "</table>"));
        Assert.Empty(RepeatedRows.Past("<table>" + RowsReading(4, Words) + "</table>"));
        Assert.Empty(RepeatedRows.Past("<table>" + RepeatedRows.Grouped(Enumerable.Range(1, 5).Select(at => ("cash", RowsReading(1, Words).Replace("T1", "T" + at))), 4, (key, count) => $"{key} {count}") + "</table>"));

        // A row of figures alone, two words left once they are set aside, repeats nothing.
        Assert.Empty(RepeatedRows.Past("<table>" + RowsReading(9, "AAPL up 2%") + "</table>"));

        // The line of news beneath each of five orders is its order's own: five orders reading apart are none whose news reads alike,
        // and five reading alike are found with their news as without it.
        static string WithNews(Func<int, string> words) =>
            string.Concat(Enumerable.Range(1, 5).Select(at => RowsReading(1, words(at)).Replace("T1", "T" + at) + $"<tr class=\"oc-news\" data-news-of=\"T{at}\"><td colspan=\"4\">News read from 7 Dec. Nothing bad found, read at 8:30 am</td></tr>"));

        string[] apart = ["waits at its own buy price", "waits for its gap to close", "waits until its volume falls", "waits near its old high", "waits to its last trading day"];

        Assert.Empty(RepeatedRows.Past("<table>" + WithNews(at => apart[at - 1]) + "</table>"));
        Assert.Equal([("not bought its account held no cash", 5)], RepeatedRows.Past("<table>" + WithNews(_ => Words) + "</table>"));
    }

    // Grouped, every row stands inside its group as it stood before, one by one, the groups in the order of their newest rows.
    [Fact]
    public void AGroupHoldsEveryRowItWasGivenOneByOne()
    {
        (string Key, string Row)[] rows = [("b", "<tr><td>1</td></tr>"), ("a", "<tr><td>2</td></tr>"), ("b", "<tr><td>3</td></tr>"), ("c", "<tr><td>4</td></tr>"), ("b", "<tr><td>5</td></tr>")];
        var grouped = RepeatedRows.Grouped(rows.GroupBy(row => row.Key).SelectMany(row => row), 1, (key, count) => $"{key}: {count}");

        Assert.Equal(["1", "3", "5", "2", "4"], Regex.Matches(grouped, "<td>(\\d)</td>").Select(cell => cell.Groups[1].Value));
        Assert.Equal(["b: 3"], Regex.Matches(grouped, "<tr class=\"group-head\"><td colspan=\"1\">([^<]*)</td>").Select(head => head.Groups[1].Value));
        Assert.DoesNotContain("<th", grouped, StringComparison.Ordinal);
        Assert.Contains("data-group=\"b\" data-count=\"3\"", grouped, StringComparison.Ordinal);
        Assert.Equal(rows.Select(row => row.Row).Order(), Regex.Matches(grouped, "<tr><td>\\d</td></tr>").Select(row => row.Value).Order());
    }

    [Fact]
    public async Task TheSweepFindsRowsReadingAlikeWhereAPageDrawsThem()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            "/screens/paper/orders?universe=400" => body + "<table>" + RowsReading(5, "Cancelled at the end of its days") + "</table>",
            "/screens/paper/accounts?universe=600" => body + "<table>" + RowsReading(4, "Cancelled at the end of its days") + "</table>",
            _ => body,
        })));

        Assert.Equal(
            [("Paper trading's orders (#/paper/orders?universe=400)", "its table draws 5 rows reading \"cancelled at the end of its days\", where from 5 a group with its count holds them once")],
            sweep.Findings.Where(finding => finding.Kind == SiteSweepResult.Repeats && finding.Words.Contains("cancelled at the end", StringComparison.Ordinal)).Select(finding => (finding.Page, finding.Words)).ToArray());
    }
}
