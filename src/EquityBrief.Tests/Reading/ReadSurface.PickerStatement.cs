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

    // AX made a 2-week pick selling half at 2 risks and the rest 3 under its highest close: bought at 100.5, it closes at 105 on
    // 4 and 5 Nov and at 101.5 on the 6th, under 102, and sells at the next open. Its row on the trades page names 102.
    // see: A sale on a close says when it sold and names the stop it closed under
    [Fact]
    public async Task APickersTradeSoldUnderItsTrailingPriceNamesThatPriceInItsRow()
    {
        using var store = PickerTabsStore();

        store.Execute($"UPDATE judge_pick SET hold = '2 weeks', take_profit = '{Core.Judge.JudgeMenu.HalfThenGiveUp}' WHERE ticker = 'AX';");
        store.Execute("UPDATE bar SET high = '105', close = '105' WHERE ticker = 'AX' AND session_date IN ('2026-11-04', '2026-11-05');");
        store.Execute("UPDATE bar SET high = '101.5', close = '101.5' WHERE ticker = 'AX' AND session_date = '2026-11-06';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var trades = new List<string>();

        for (var page = 1; page <= 2; page++)
        {
            trades.Add(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/judge-trades?closed={page}")));
        }

        var row = Assert.Single(trades.SelectMany(page => Regex.Matches(page, "<tr data-row data-row-of=\"picker-closed\">(?:(?!</tr>).)*>AX<(?:(?!</tr>).)*</tr>", RegexOptions.Singleline).Select(match => match.Value)));

        Assert.Contains("<td data-why-sold data-as-worded>Sold at the next open after closing under its trailing stop of $102.00</td>", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePickersTradesPageDrawsItsAccountsAsAStatementWhoseTradesAddUpToItsRow()
    {
        using var store = PickerTabsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades"));
        var summary = Regex.Match(page, "<section class=\"card\" data-region=\"picker-statement\">.*?</section>", RegexOptions.Singleline).Value;
        var record = Regex.Match(summary, "<tr data-statement=\"The AI stock picker, version [0-9]+, running since [^\"]+\"[^>]*>.*?</tr>", RegexOptions.Singleline).Value;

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
        Assert.Equal(6, Regex.Count(open, "<td class=\"ap-named\"><span data-as-filed>A reason\\.</span></td>"));
        Assert.Contains("<th>The facts it named</th>", closed, StringComparison.Ordinal);

        // What each trade risks is said as what it loses sold at its stop, on both lists.
        Assert.All(new[] { open, closed }, list => Assert.Contains("<th>At risk if sold at its stop</th>", list, StringComparison.Ordinal));
    }
}
