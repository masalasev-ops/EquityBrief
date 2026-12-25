using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The index chosen in the bar stands for the session: every link and every menu entry opens its page on it, through a page that
// reads none, and an address naming another index changes it.
// see: The index chosen in the bar stands for the session and every link to a page that reads one carries it
public partial class ReadSurface
{
    // A reader's session as the shell keeps it: the address opened, and the choice standing after it.
    static (string Address, string? Choice) Opened(string address, string? choice)
    {
        var carried = SinglePageApp.Carried(address, choice);

        return (carried, SinglePageApp.IndexNamed(carried) ?? choice);
    }

    static string[] IndexesDrawn(string page) =>
        [.. Regex.Matches(page, "<span class=\"page-index\" data-page-index=\"(\\d+)\"").Select(mark => mark.Groups[1].Value)];

    // The bar's links worked by hand: the entries that open a page reading an index, and those that open one reading none.
    static readonly string[] BarReadingNone = ["#/queue", "#/watch", "#/history", "#/paper/worth"];

    [Fact]
    public async Task EveryLinkOfTheBarOpensItsPageOnTheIndexChosenThroughAPageThatReadsNone()
    {
        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var shell = WebUtility.HtmlDecode(await client.GetStringAsync("/"));
        var mast = shell[shell.IndexOf("<header class=\"mast\"", StringComparison.Ordinal)..shell.IndexOf("</header>", StringComparison.Ordinal)];
        var bar = Regex.Matches(mast, "href=\"(#/[^\"]*)\"").Select(link => link.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();

        Assert.True(bar.Length >= 25, $"the bar draws {bar.Length} links, so the walk read too few");
        Assert.Equal(BarReadingNone.Order(StringComparer.Ordinal), bar.Where(link => !SinglePageApp.ReadsIndex(link)).Order(StringComparer.Ordinal));

        async Task<string> Page(string address) => await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!);

        foreach (var index in new[] { "500", "400", "600" })
        {
            foreach (var link in bar)
            {
                // The choice made on Plans, the Queue opened, which reads no index, then the bar's link.
                var (_, choice) = Opened("#/plans?universe=" + index, null);
                var (none, after) = Opened("#/queue", choice);

                Assert.Equal("#/queue", none);
                Assert.Empty(IndexesDrawn(await Page(none)));

                var (address, stands) = Opened(link, after);

                Assert.Equal(index, stands);
                Assert.Equal(SinglePageApp.ReadsIndex(link) ? [index] : [], IndexesDrawn(await Page(address)));
            }
        }

        // An address naming another index wins and becomes the choice, and one naming an index no menu offers names none.
        Assert.Equal(("#/ledger?universe=600", "600"), Opened("#/ledger?universe=600", "400"));
        Assert.Equal(("#/ledger?universe=400", "400"), Opened("#/ledger?universe=900", "400"));
        Assert.Equal(("#/?universe=400", "400"), Opened(string.Empty, "400"));
        Assert.Equal(("#/paper/rule/drift?page=2&universe=600", "600"), Opened("#/paper/rule/drift?page=2", "600"));
        Assert.Equal(("#/plans", null), Opened("#/plans", null));
    }

    // Every link a page draws to a page reading an index either names its index or takes the choice standing, which is the index
    // the page was drawn on; a link naming the S&P 500 says so, since one naming none would take the S&P 400's.
    [Fact]
    public async Task ALinkToOneIndexNamesItSoTheChoiceStandingIsNotPutInItsPlace()
    {
        Assert.Equal("#/plans/M1?universe=500", MarkRenderer.PlanHref("M1", "500"));
        Assert.Equal("#/plans/M1?universe=400", MarkRenderer.PlanHref("M1", "400"));
        Assert.Equal("#/plans?universe=500&amp;setup=drift&amp;name=M1", SinglePageApp.TonightHref("500", "drift", "M1"));
        Assert.Equal("#/reached?universe=500", SinglePageApp.ReachedDayRoute(null, Universes.Large));

        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var shell = await client.GetStringAsync("/");

        // The shell's own lists are the ones the walk above reads, and each place an address opens or a link is drawn reads them.
        foreach (var route in SinglePageApp.IndexRoutes.Concat(SinglePageApp.IndexRoutesUnder))
        {
            Assert.Contains("\"" + route + "\"", shell, StringComparison.Ordinal);
        }

        var show = shell[shell.IndexOf("async function show()", StringComparison.Ordinal)..];

        Assert.True(show.IndexOf("keepIndex();", StringComparison.Ordinal) < show.IndexOf("await fetch('/screens/", StringComparison.Ordinal), "the first screen is asked for before the choice is put into its address");
        Assert.Matches("addEventListener\\('hashchange', \\(\\) => \\{\\s*keepIndex\\(\\);\\s*if \\(!ldTo", shell);
        Assert.Contains("carryLinks();", shell[shell.IndexOf("function settle(", StringComparison.Ordinal)..], StringComparison.Ordinal);
        Assert.Contains("indexMenu.addEventListener('change', () => chooseIndex(indexMenu.value));", shell, StringComparison.Ordinal);
        Assert.Contains("sessionStorage.setItem('eb-index', named)", shell, StringComparison.Ordinal);
        Assert.Contains("localStorage.setItem('eb-theme'", shell, StringComparison.Ordinal);

        // The read-only copy carries the choice to the pages it holds for that index alone, and its script names no page it does
        // not hold.
        var copy = EquityBrief.Web.Cloudflare.SiteCopy.Shell(new DateOnly(2026, 12, 11), new Dictionary<string, string> { ["#/plans"] = "a", ["#/plans?universe=400"] = "b", ["#/plans/M1"] = "c" });

        Assert.Contains("const indexRoutes = [\"#/plans\"];", copy, StringComparison.Ordinal);
        Assert.Contains("const indexRoutesUnder = [\"#/plans/\"];", copy, StringComparison.Ordinal);
        Assert.Contains("function carries(address) { return held[canonical(address)] !== undefined; }", copy, StringComparison.Ordinal);
    }
}
