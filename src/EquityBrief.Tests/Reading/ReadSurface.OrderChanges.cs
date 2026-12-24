using System.Net;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Reading;

// read-surface, 24.47: Paper trading draws the night's order changes at its top as the night wrote them, each list under its
// heading with none tonight under an empty one, and says so where the night wrote none.
// see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
public partial class ReadSurface
{
    internal static string[] OrderChangesPageRows => [CheckReach.Key("15.21 Paper trading", "Order changes")];

    [Fact]
    public async Task PaperTradingDrawsTheNightsOrderChangesAtItsTopEachListUnderItsHeading()
    {
        using var store = await FamilyPagesStore();
        string night;

        using (var connection = store.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT MAX(session_date) FROM bar;";
            night = (string)command.ExecuteScalar()!;
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var before = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper"));

        Assert.Contains("data-order-changes=\"none\">No order changes are written for", before, StringComparison.Ordinal);

        store.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES "
            + $"('order-changes-1', '{night}', 'new', 0, 'GSPC', 'Bounce in an uptrend on the S&P 500', 'AAA', 'AAA, Bounce in an uptrend on the S&P 500: buy at $50.00, last day Tue 1 Dec', 0, '2026-11-28T01:00:00Z'), "
            + $"('order-changes-1', '{night}', 'sold', 0, 'GSPC', 'New high on the S&P 500', 'FFF', 'FFF, New high on the S&P 500: sold at $33.00 on its take-profit, +10.0%', 0, '2026-11-28T01:00:00Z');");

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper"));
        var card = System.Text.RegularExpressions.Regex.Match(page, "<section class=\"card oc-card\".*?</section>", System.Text.RegularExpressions.RegexOptions.Singleline).Value;

        // A line written before its figures were stored draws its rule and its words in its group's table.
        Assert.Contains("data-changes=\"2\"", card, StringComparison.Ordinal);
        Assert.Matches("<h3>New orders</h3><span class=\"oc-count\" data-oc-tally data-count-of=\"oc-[a-z0-9-]+-new\" data-count=\"1\"[^>]*>1</span>", card);
        Assert.Matches("data-ticker=\"AAA\"[^>]*>.*?<td data-label=\"Rule\" data-as-worded>Bounce in an uptrend</td><td data-label=\"Order\" class=\"oc-order\">Buy at \\$50\\.00, last day Tue 1 Dec</td>", card);
        Assert.Matches("<h3>Sold</h3><span class=\"oc-count\" data-oc-tally data-count-of=\"oc-[a-z0-9-]+-sold\" data-count=\"1\"[^>]*>1</span>", card);
        Assert.Matches("data-ticker=\"FFF\"[^>]*>.*?<td data-label=\"Rule\" data-as-worded>New high</td><td data-label=\"What it sold at\">Sold at \\$33\\.00 on its take-profit, \\+10\\.0% in price</td>", card);
        Assert.Contains("<b>Filled:</b> none", card, StringComparison.Ordinal);
        Assert.DoesNotContain("<h3>" + OrderChanges.DiffersHeading + "</h3>", card, StringComparison.Ordinal);

        // At the top: before the account's own card.
        Assert.True(page.IndexOf("data-card=\"order-changes\"", StringComparison.Ordinal) < page.IndexOf("data-region=\"account\"", StringComparison.Ordinal) || !page.Contains("data-region=\"account\"", StringComparison.Ordinal));
    }

    // A line an earlier night stored as sold "on its stop" reads when it sold: at the next open for a rule, and at the close of
    // the day for one that sells there. What a new order risks is said as what it loses sold at its stop.
    // see: A sale on a close says when it sold and names the stop it closed under
    [Fact]
    public async Task ALineANightStoredAsSoldOnItsStopIsDrawnSayingWhenItSold()
    {
        using var store = await FamilyPagesStore();
        string night;

        using (var connection = store.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT MAX(session_date) FROM bar;";
            night = (string)command.ExecuteScalar()!;
        }

        store.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES "
            + $"('order-changes-1', '{night}', 'new', 0, 'GSPC', 'New high on the S&P 500', 'AAA', 'AAA, New high on the S&P 500: buy at $50.00, last day Tue 1 Dec', 0, '2026-11-28T01:00:00Z'), "
            + $"('order-changes-1', '{night}', 'sold', 0, 'GSPC', 'New high on the S&P 500', 'FFF', 'FFF, New high on the S&P 500: sold at $33.00 on its trailing stop of $34.00, -3.0%', 0, '2026-11-28T01:00:00Z'), "
            + $"('order-changes-1', '{night}', 'sold', 1, 'GSPC', 'Quality at a fair price on the S&P 500', 'GGG', 'GGG, Quality at a fair price on the S&P 500: sold at $27.00 on its stop, -10.0%', 0, '2026-11-28T01:00:00Z');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper"));
        var card = System.Text.RegularExpressions.Regex.Match(page, "<section class=\"card oc-card\".*?</section>", System.Text.RegularExpressions.RegexOptions.Singleline).Value;

        Assert.Contains(">Sold at $33.00 at the next open after closing under its rising stop of $34.00, -3.0% in price</td>", card, StringComparison.Ordinal);
        Assert.Contains(">Sold at $27.00 at the close of the day it closed under its stop, -10.0% in price</td>", card, StringComparison.Ordinal);
        Assert.DoesNotContain(" on its stop", card, StringComparison.Ordinal);
        Assert.DoesNotContain(" on its rising stop", card, StringComparison.Ordinal);
        Assert.Contains("<th class=\"r\">At risk if sold at its stop</th>", card, StringComparison.Ordinal);
        Assert.Contains("<td data-label=\"At risk if sold at its stop\"", card, StringComparison.Ordinal);
    }
}
