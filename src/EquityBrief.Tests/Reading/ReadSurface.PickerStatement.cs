using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: the AI stock picker's trades page draws its accounts as one statement, as Accounts draws the rules', a
// row an account adding up, and the open and closed trades of the account chosen totalled to its row, each pick's named facts
// in its row; read back over the twelve nights' constructed store.
// see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
public partial class ReadSurface
{
    // A figure a statement's cell marks, read off the first element carrying the mark within a block.
    static string StatedFigure(string block, string mark) =>
        Regex.Match(block, $"data-{mark}=\"([^\"]+)\"").Groups[1].Value;

    [Fact]
    public async Task ThePickersTradesPageDrawsItsAccountsAsAStatementWhoseTradesAddUpToItsRow()
    {
        using var store = PickerTabsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades"));
        var summary = Regex.Match(page, "<section class=\"card\" data-region=\"picker-statement\">.*?</section>", RegexOptions.Singleline).Value;
        var record = Regex.Match(summary, "<tr data-statement=\"The AI stock picker\"[^>]*>.*?</tr>", RegexOptions.Singleline).Value;

        // The record's account: the example account of $100,000 it started with, 6 open and 18 closed as its walk holds them, and
        // its row adding up, so the sweep finds nothing.
        Assert.Contains("data-adds=\"yes\" data-account=\"record\"", record, StringComparison.Ordinal);
        Assert.Equal("100000.00", StatedFigure(record, "started"));
        Assert.Contains("<span data-record-count>6 open, 18 closed</span>", record, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"true\"", record, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.NotAddingUp(page));

        // Its open trades' total is the row's open result and what they are worth; its closed trades' total is its closed result.
        var open = Regex.Match(page, "<section class=\"card\" data-list=\"open\">.*?</section>", RegexOptions.Singleline).Value;
        var closed = Regex.Match(page, "<section class=\"card\" data-list=\"closed\">.*?</section>", RegexOptions.Singleline).Value;
        var openTotal = Regex.Match(open, "<tr class=\"st-sub st-total\" data-total>.*?</tr>", RegexOptions.Singleline).Value;
        var closedTotal = Regex.Match(closed, "<tr class=\"st-sub st-total\" data-total>.*?</tr>", RegexOptions.Singleline).Value;

        Assert.Contains("Every open trade, 6", openTotal, StringComparison.Ordinal);
        Assert.Equal((StatedFigure(record, "in-open"), StatedFigure(record, "open-result")), (StatedFigure(openTotal, "in-open"), StatedFigure(openTotal, "open-result")));
        Assert.Contains("Every closed trade, 18", closedTotal, StringComparison.Ordinal);
        Assert.Equal(StatedFigure(record, "closed-result"), StatedFigure(closedTotal, "closed-result"));

        // Each pick's row carries what it named, here its reason, in full and not behind a press.
        Assert.Equal(6, Regex.Count(open, "<td class=\"ap-named\">A reason\\.</td>"));
        Assert.Contains("<th>The facts it named</th>", closed, StringComparison.Ordinal);

        // What each trade risks is said as what it loses sold at its stop, on both lists.
        Assert.All(new[] { open, closed }, list => Assert.Contains("<th>At risk if sold at its stop</th>", list, StringComparison.Ordinal));
    }
}
