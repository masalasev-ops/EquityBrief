using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;

namespace EquityBrief.Tests.Reading;

// read-surface: the stock's one page, its plans and trades first and the report's sections under four tabs, drawn at both
// of its addresses, with the page about an earlier night left as it was.
// see: A stock has one page at both of its addresses with its plans and trades first and the report's sections under four tabs
public partial class ReadSurface
{
    [Fact]
    public async Task AStockHasOnePageWithItsPlansAndTradesFirstAndTheReportsSectionsUnderFourTabs()
    {
        var (store, code, _, _) = await FixtureReplay.NightAsync();

        using (store)
        {
            Assert.Equal(0, code);

            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            var page = await client.GetStringAsync("/screens/chart/AAPL");

            static string[] Open(string html) => [.. Regex.Matches(html, "<input type=\"radio\" class=\"sp-tab\" name=\"sp-tab\" id=\"sp-tab-([a-z]+)\" value=\"[a-z]+\" checked>").Select(match => match.Groups[1].Value)];

            static string Panel(string html, string key)
            {
                var from = html.IndexOf($"<div class=\"sp-panel\" data-tab=\"{key}\">", StringComparison.Ordinal);

                Assert.True(from >= 0, $"The page draws no {key} panel.");

                var next = html.IndexOf("<div class=\"sp-panel\"", from + 1, StringComparison.Ordinal);

                return next < 0 ? html[from..] : html[from..next];
            }

            // The six tabs in the order the operator's mockup draws them, the plans and trades open.
            Assert.Equal(
                ["Plans and trades", "Chart", "The business", "Analysts and insiders", "Value and technicals", "News and risks"],
                Regex.Matches(page, "<label for=\"sp-tab-[a-z]+\" data-tab=\"[a-z]+\">([^<]+)</label>").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value)));
            Assert.Equal(["plans"], Open(page));

            // One masthead; the plans and trades alone under the first tab, nothing of the report there; the report's standing
            // opening the business; the candles and the brief under the chart; and the latest quarter and the levels each drawn
            // once, under the business and under value and technicals.
            // see: A stock's one page holds its plans and trades alone under the first tab and every link to the stock's name opens it
            Assert.Single(Regex.Matches(page, "<div class=\"screen-mast\""));
            Assert.DoesNotMatch("class=\"report-(line|standing)\"", Panel(page, SinglePageApp.PlansTab));
            Assert.DoesNotContain("id=\"brief\"", Panel(page, SinglePageApp.PlansTab), StringComparison.Ordinal);
            Assert.Matches("^<div class=\"sp-panel\" data-tab=\"business\"><div class=\"report-(line|standing)\"", Panel(page, SinglePageApp.BusinessTab));
            Assert.Contains("<g class=\"candle\"", Panel(page, SinglePageApp.ChartTab), StringComparison.Ordinal);
            Assert.Single(Regex.Matches(page, " id=\"quarter\""));
            Assert.Contains(" id=\"quarter\"", Panel(page, SinglePageApp.BusinessTab), StringComparison.Ordinal);
            Assert.Single(Regex.Matches(page, " id=\"levels\""));
            Assert.Contains(" id=\"levels\"", Panel(page, SinglePageApp.ValueTab), StringComparison.Ordinal);

            // A tab the address names opens in its place, and one the page does not hold opens the plans and trades.
            Assert.Equal(["business"], Open(await client.GetStringAsync("/screens/chart/AAPL?tab=business")));
            Assert.Equal(["plans"], Open(await client.GetStringAsync("/screens/chart/AAPL?tab=elsewhere")));

            // The page about an earlier night stays the name page as it was.
            var night = Assert.Single(Rows(store, "SELECT MAX(session_date) FROM listing;"))[0];

            Assert.DoesNotContain("sp-tab", await client.GetStringAsync($"/screens/name/AAPL/{night}"), StringComparison.Ordinal);

            // The shell sends a name alone to the one page and a name and a date to that evening's, and a jump to a section
            // opens the tab holding it.
            var shell = await client.GetStringAsync("/");

            Assert.Contains("? await fetch('/screens/chart/' + ticker + (query ? '?' + query : ''))", shell, StringComparison.Ordinal);
            Assert.Contains(": await fetch('/screens/name/' + ticker + '/' + encodeURIComponent(asked.slice(cut + 1)));", shell, StringComparison.Ordinal);
            Assert.Contains("const panel = place ? place.closest('.sp-panel[data-tab]') : null;", shell, StringComparison.Ordinal);

            // A name alone is replaced in the address bar by the one page's address, a name and a date left as it is.
            Assert.Contains("} else if (path.startsWith('#/name/') && !path.slice('#/name/'.length).includes('/')) {", shell, StringComparison.Ordinal);
            Assert.Contains("path = '#/chart/' + path.slice('#/name/'.length);", shell, StringComparison.Ordinal);
        }
    }
}
