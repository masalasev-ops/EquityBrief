using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cloudflare;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;

namespace EquityBrief.Tests.Reading;

// read-surface: the read-only copy of the site on Cloudflare Pages. The surface's own screens saved as files with every
// control and every address of the surface taken out, every link resolved against what the copy holds, and a shell that
// fetches only the copy's files and names itself a copy on every page.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
public partial class ReadSurface
{
    static readonly DateOnly CopyNight = new(2026, 10, 27);

    [Fact]
    public void TheCopyKeysALinkByItsPathAndTheKeysThatChooseWhatItDraws()
    {
        // The place keys go, the S&P 500's own word goes, a stock's pages read no index, the rest sort, and a key named
        // twice is read by its first value.
        Assert.Equal("#/", SiteCopy.Canonical(""));
        Assert.Equal("#/", SiteCopy.Canonical("#"));
        Assert.Equal("#/", SiteCopy.Canonical("#/?close=open&name=AAPL&universe=500"));
        Assert.Equal("#/?universe=400", SiteCopy.Canonical("#/?close=open&universe=400"));
        Assert.Equal("#/researched?sort=stale&universe=600", SiteCopy.Canonical("#/researched?universe=600&sort=stale"));
        Assert.Equal("#/picks?status=open", SiteCopy.Canonical("#/picks?status=open&status=closed&reason=x"));
        Assert.Equal("#/chart/AAPL", SiteCopy.Canonical("#/chart/AAPL?universe=400"));
        Assert.Equal("#/chart/AAPL?interval=weekly", SiteCopy.Canonical("#/chart/AAPL?universe=600&interval=weekly"));
        Assert.Equal("#/name/BRK.B/2026-10-11", SiteCopy.Canonical("#/name/BRK.B/2026-10-11"));
        Assert.Equal("#/universe?page=2&universe=400", SiteCopy.Canonical("#/universe?page=2&universe=400"));

        // A held route's query is plain words and spaces alone, so the shell keys it as the copy did.
        Assert.True(SiteCopy.Holdable("#/universe?page=2&universe=400"));
        Assert.True(SiteCopy.Holdable(SiteCopy.Canonical("#/universe?sector=Information+Technology")));
        Assert.Equal("#/universe?sector=Information%20Technology", SiteCopy.Canonical("#/universe?sector=Information+Technology"));
        Assert.False(SiteCopy.Holdable("#/universe?sector=" + Uri.EscapeDataString("R&D/Labs")));
    }

    // The store's file read whole while the fixture holds it open, so a test can say no byte of it moved.
    static byte[] StoreBytesHash(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        return SHA256.HashData(stream);
    }

    [Fact]
    public void EveryHeldRouteHasAFileOfItsOwnUnderTheScreensFolder()
    {
        Assert.Equal("screens/home.html", SiteCopy.FileOf("#/"));
        Assert.Equal("screens/home~universe-400.html", SiteCopy.FileOf("#/?universe=400"));
        Assert.Equal("screens/plans~universe-400.html", SiteCopy.FileOf("#/plans?universe=400"));
        Assert.Equal("screens/researched~sort-stale~universe-600.html", SiteCopy.FileOf("#/researched?sort=stale&universe=600"));
        Assert.Equal("screens/chart/BRK.B.html", SiteCopy.FileOf("#/chart/BRK.B"));
        Assert.Equal("screens/name/AAPL/2026-10-11.html", SiteCopy.FileOf("#/name/AAPL/2026-10-11"));

        // A name Windows refuses a file is moved aside, and a character outside the plain set is written as its code.
        Assert.Equal("screens/chart/_CON.html", SiteCopy.FileOf("#/chart/CON"));
        Assert.Equal("screens/name/A_5fB.html", SiteCopy.FileOf("#/name/A_B"));

        // A paper account's long name keeps its file's name within bounds, two that differ only past the bound kept apart.
        var account = "the-s-p-400-pullback-rule-at-a-strength-of-0-75-1-to-3-typical-moves-deep-a-dry-up-under-1-5-from-version-";
        var longer = SiteCopy.FileOf("#/picks?account=" + account + "1&universe=400");

        Assert.True(Path.GetFileName(longer).Length <= SiteCopy.LongestName + ".html".Length, longer);
        Assert.StartsWith("screens/picks~account-the-s-p-400-pullback", longer, StringComparison.Ordinal);
        Assert.NotEqual(longer, SiteCopy.FileOf("#/picks?account=" + account + "2&universe=400"));

        string[] routes = ["#/", "#/?universe=400", "#/universe", "#/universe?page=2", "#/universe?page=2&universe=400", "#/chart/A", "#/name/A", "#/name/A/2026-10-11", "#/name/A-B", "#/name/A_B"];

        Assert.Equal(routes.Length, routes.Select(SiteCopy.FileOf).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        // And each is read from the route the live shell asks the surface for.
        Assert.Equal("/screens/home?universe=400", SiteCopy.ServerRoute("#/?universe=400"));
        Assert.Equal("/screens/tonight?universe=400", SiteCopy.ServerRoute("#/plans?universe=400"));
        Assert.Equal("/screens/name/AAPL/2026-10-11", SiteCopy.ServerRoute("#/name/AAPL/2026-10-11"));
        Assert.Equal("/screens/paper/accounts?universe=600", SiteCopy.ServerRoute("#/paper/accounts?universe=600"));
        Assert.Equal("/screens/paper/rule/pullback?tab=recent&universe=600", SiteCopy.ServerRoute(SiteCopy.Canonical("#/paper/rule/pullback?universe=600&tab=recent")));
        Assert.Null(SiteCopy.ServerRoute("#/paper/orders"));
        Assert.Null(SiteCopy.ServerRoute("#/paper/mine"));
        Assert.Equal("/screens/tonight?plan=RCL", SiteCopy.ServerRoute("#/plans/RCL"));
        Assert.Equal("/screens/tonight?universe=400&plan=BRK.B", SiteCopy.ServerRoute(SiteCopy.Canonical("#/plans/BRK.B?universe=400")));
        Assert.Equal("screens/plans/RCL~universe-400.html", SiteCopy.FileOf(SiteCopy.Canonical("#/plans/RCL?universe=400")));
        Assert.Null(SiteCopy.ServerRoute("#/plans/RCL/more"));
        Assert.Null(SiteCopy.ServerRoute("#/run/2026-10-27"));
        Assert.Null(SiteCopy.ServerRoute("#/watch"));
        Assert.Null(SiteCopy.ServerRoute("#/queue"));
        Assert.Null(SiteCopy.ServerRoute(SinglePageApp.AccountRoute));
    }

    [Fact]
    public void TheCopyTakesOutEveryControlAndEveryAddressOfTheSurface()
    {
        const string Fragment =
            "<section class=\"name\"><div class=\"screen-mast\" data-title=\"ROP\" data-quote-route=\"/quotes/ROP\" data-session-open=\"2026-10-28T13:30:00Z\" data-session-close=\"2026-10-28T20:00:00Z\" data-interval-minutes=\"5\" data-asked=\"\">"
            + "<span class=\"m-price\"><span class=\"m-px\">434.48</span></span><span class=\"m-when\">As of the close of 2026-10-27</span>"
            + "<form class=\"watch-control name-watch\" method=\"post\" action=\"/watch/\" data-ticker=\"ROP\"><button type=\"submit\">Add to watch list</button></form></div>"
            + "<span class=\"night-picker\" data-route=\"#/night/\"><a class=\"np-move\" href=\"#/night/2026-10-26\">&#8249;</a><span class=\"np-cal\"><span class=\"np-wd\">Mo</span></span></span><span class=\"kept-span\">kept</span>"
            + "<p class=\"export\"><a href=\"/exports/name/ROP\" download>Export</a></p>"
            + "<div class=\"report-standing\"><p class=\"research-cost\" data-spend=\"7.2\">Research may spend: $0.38 of the $10.00 day cap</p><div class=\"rs-controls\"><form class=\"research-control\" method=\"post\" action=\"/passes/ROP\"><button>Regenerate Report</button></form></div></div>"
            + "<label>Showing <select data-rule-choice=\"pullback\"><option value=\"live\">Live</option><option value=\"v2\" selected>Version 2</option></select></label>"
            + "<details><summary>Fold</summary><p>inside</p><button type=\"button\" class=\"fold-hide\">Hide</button></details>"
            + "<section class=\"chart-graph\" data-graph=\"analysts\" data-analysts-route=\"/analysts/ROP\" data-ask=\"no\"><h3>The analysts</h3><div class=\"fig\"><div class=\"firm-actions\"><div class=\"tbl-wrap\"><table></table></div></div></div></section>"
            + "<section class=\"chart-graph\" data-graph=\"ratings\" data-ratings-route=\"/analyst-ratings/ROP\"><section class=\"inner\"></section><form class=\"ratings-press\"><button>Get analyst ratings</button></form></section>"
            + "<button type=\"button\" class=\"card-toggle\" aria-controls=\"c1\">Open plan</button><tr data-select-href=\"#/?name=ROP\" data-ticker=\"ROP\"></tr>"
            + "<p class=\"card-money degraded\" data-account=\"unset\">Your account is not set: <a href=\"#/account\">set your account's size and risk</a>.</p><p class=\"card-money\" data-account=\"set\">kept money</p>"
            + "<ul><li data-line=\"stop\">Its stop</li><li data-line=\"size\">Your account is not set: <a href=\"#/account\">set it</a></li></ul>"
            + "<table class=\"close-table\"><tr><th>Stock</th><th class=\"tipped\" tabindex=\"0\" data-heading=\"Watch\"><span class=\"th-t\">Watch</span></th></tr><tr><td>MRVL</td><td><form class=\"watch-control close-watch\" method=\"post\" action=\"/watch/\" data-ticker=\"MRVL\"><button type=\"submit\">Watch</button></form></td></tr></table>"
            + "<p class=\"date-line\">Night of 2026-10-27 · tonight's night runs at <time class=\"night-due\" datetime=\"2026-10-28T23:00Z\">7:00 pm ET</time></p></section>";

        var copied = SiteCopy.Clean(Fragment);

        foreach (var gone in new[] { "<form", "action=", "/quotes/", "/watch/", "/passes/", "/exports/", "/analysts/", "/analyst-ratings/", "data-session-open", "data-interval-minutes", "data-asked", "data-select-href", "data-ask=", "night-picker", "np-move", "Research may spend", "fold-hide", "<select", "firm-actions", "data-graph=\"ratings\"", "Get analyst ratings", "Add to watch list", "Regenerate Report", "rs-controls", "Your account is not set", "#/account", "night-due", "tonight's night runs at" })
        {
            Assert.DoesNotContain(gone, copied, StringComparison.Ordinal);
        }

        // What reads in the browser alone stays: the pick's card's control, the fold, the analysts' figure, a span beside the
        // removed picker, the row and the version the card was drawn at, in words.
        foreach (var kept in new[] { "<span class=\"kept-span\">kept</span>", "class=\"card-toggle\"", "<details><summary>Fold</summary><p>inside</p></details>", "<h3>The analysts</h3><div class=\"fig\"></div>", "data-ticker=\"ROP\"", "Showing <span class=\"chosen\">Version 2</span>", "<p class=\"card-money\" data-account=\"set\">kept money</p>", "<p class=\"date-line\">Night of 2026-10-27</p>", "<ul><li data-line=\"stop\">Its stop</li></ul>", "<table class=\"close-table\"><tr><th>Stock</th></tr><tr><td>MRVL</td></tr></table>" })
        {
            Assert.Contains(kept, copied, StringComparison.Ordinal);
        }

        // The price and the analysts marked as the store held them at the night's close.
        var marked = SiteCopy.MarkedAtTheClose(copied, CopyNight);

        Assert.Contains("<span class=\"copy-asof\">As of the close of 27 Oct.</span> <span class=\"m-when\">", marked, StringComparison.Ordinal);
        Assert.Contains("<h3>The analysts</h3><p class=\"copy-asof\">The analysts as of the close of 27 Oct, as the store held them when this copy was made; nothing here asks for them again.</p>", marked, StringComparison.Ordinal);

        // The masthead says the night's close once: the page's own sentence saying so goes beside the copy's mark, the rest
        // of its line kept. A page whose last close is older than the night says no second "as of": its own date is one
        // sentence beneath the copy's mark, whether or not the page marked its prices suspect.
        const string Closed = "<span class=\"m-when\">As of the close of 2026-10-27, the last stored price. Levels and the plan come from completed sessions to 2026-10-27</span>";
        const string Older = "<span class=\"m-when\">As of the close of 2026-10-23, the last stored price. Prices may be out of date; see below. Levels and the plan come from completed sessions to 2026-10-23</span>";
        const string OlderUnmarked = "<span class=\"m-when\">As of the close of 2026-10-03, the last stored price. Levels and the plan come from completed sessions to 2026-10-03</span>";

        Assert.Equal("<span class=\"copy-asof\">As of the close of 27 Oct.</span> <span class=\"m-when\">Levels and the plan come from completed sessions to 2026-10-27</span>", SiteCopy.MarkedAtTheClose(Closed, CopyNight));
        Assert.Equal("<span class=\"copy-asof\">As of the close of 27 Oct.</span> <span class=\"m-when\">This stock's last stored price is from 23 Oct, so its prices may be out of date. Levels and the plan come from completed sessions to 2026-10-23</span>", SiteCopy.MarkedAtTheClose(Older, CopyNight));
        Assert.Equal("<span class=\"copy-asof\">As of the close of 27 Oct.</span> <span class=\"m-when\">This stock's last stored price is from 3 Oct, so its prices may be out of date. Levels and the plan come from completed sessions to 2026-10-03</span>", SiteCopy.MarkedAtTheClose(OlderUnmarked, CopyNight));
    }

    // From the operator's correction of 2026-11-26 a link the copy does not hold keeps its element and every class it had, its
    // link alone taken away and not-held added, so a row of Tonight's plans stays a row.
    // see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element
    [Fact]
    public void EveryLinkResolvesToAFileTheCopyHoldsOrKeepsItsElementMarkedNotHeld()
    {
        var held = new HashSet<string>(["#/", "#/researched", "#/researched?sort=stale", "#/chart/HELD", "#/name/HELD", "#/name/PAGE"], StringComparer.Ordinal);
        const string Fragment =
            "<a href=\"#/chart/HELD\">HELD</a>|<a href=\"#/chart/PAGE\">PAGE</a>|<a href=\"#/chart/NONE\">NONE</a>|"
            + "<a class=\"sort\" href=\"#/researched?universe=500&amp;sort=stale\">Staleness</a>|<a class=\"sort\" href=\"#/researched?sort=written&amp;page=2\">Written</a>|"
            + "<a href=\"#/run/2026-10-27\">What ran tonight</a>|<a href=\"#move-1\">a move</a>|<a href=\"https://www.sec.gov/x.htm\">the release</a>|<a href=\"/proof/report-pages\">proof</a>|"
            + "<a class=\"pl-row on\" href=\"#/plans/RCL\" data-plan-id=\"plan-rcl\"><span class=\"pl-tk\">RCL</span></a>";

        var linked = SiteCopy.Relink(Fragment, "#/researched", held).Split('|');

        // A held chart stays a chart; a stock whose page alone is held opens its page; neither held keeps its element.
        Assert.Equal("<a href=\"#/chart/HELD\">HELD</a>", linked[0]);
        Assert.Equal("<a href=\"#/name/PAGE\">PAGE</a>", linked[1]);
        Assert.Equal("<a class=\"not-held\">NONE</a>", linked[2]);

        // A held view of the same screen is keyed as the copy keys it, and one not held keeps its class.
        Assert.Equal("<a class=\"sort\" href=\"#/researched?sort=stale\">Staleness</a>", linked[3]);
        Assert.Equal("<a class=\"sort not-held\">Written</a>", linked[4]);

        // Another screen not held, a place on the page, a source's own site and an address of the surface.
        Assert.Equal("<a class=\"not-held\">What ran tonight</a>", linked[5]);
        Assert.Equal("<a href=\"#move-1\">a move</a>", linked[6]);
        Assert.Equal("<a href=\"https://www.sec.gov/x.htm\">the release</a>", linked[7]);
        Assert.Equal("<a class=\"not-held\">proof</a>", linked[8]);

        // A plan's row not held keeps its classes, its other attributes and its markup inside.
        Assert.Equal("<a class=\"pl-row on not-held\" data-plan-id=\"plan-rcl\"><span class=\"pl-tk\">RCL</span></a>", linked[9]);
        Assert.Empty(SiteCopy.LinkFaults("page", Fragment.Replace("|", string.Empty, StringComparison.Ordinal), string.Concat(linked), held));

        // The reports index opens every stock's page, a held chart among them, and a stock's own page never links itself.
        Assert.Equal("<a href=\"#/name/HELD\">HELD</a>", SiteCopy.Relink("<a href=\"#/chart/HELD\">HELD</a>", "#/researched", held, stockPagesFirst: true));
        Assert.Equal("<a class=\"not-held\">Its chart</a>", SiteCopy.Relink("<a href=\"#/chart/PAGE\">Its chart</a>", "#/name/PAGE", held));

        // No link the copy does not hold carries a note, and the copy's stylesheet styles none.
        Assert.DoesNotContain(SiteCopy.NotHeld, string.Join('|', linked), StringComparison.Ordinal);
        Assert.DoesNotContain("not-held-note", SiteCopy.CopyCss, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCopysShellFetchesOnlyItsOwnFilesAndNamesItselfACopy()
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal) { ["#/"] = "screens/tonight.html", ["#/name/AAPL"] = "screens/name/AAPL.html" };
        var shell = SiteCopy.Shell(CopyNight, files);

        Assert.Contains("<p class=\"copy-banner\" role=\"note\">A read-only copy as of the night of 27 Oct 2026. Paper trading only; nothing here is advice.</p>", shell, StringComparison.Ordinal);
        Assert.Contains("<title>" + PublishedSite.Name + "</title>", shell, StringComparison.Ordinal);
        Assert.Contains("EquityBrief<span class=\"copy-tag\">read-only copy</span>", shell, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/researched\" data-view=\"researched\">Reports</a>", shell, StringComparison.Ordinal);

        // Its list of files is the routes the copy holds, and its one fetch reads a file from that list.
        var listed = Regex.Match(shell, "const held = (?<files>\\{.*?\\});").Groups["files"].Value;

        Assert.Equal(files, JsonSerializer.Deserialize<Dictionary<string, string>>(listed));
        Assert.Equal(["fetch(file)"], Regex.Matches(shell, @"fetch\([^)]*\)").Select(match => match.Value).ToArray());
        Assert.Contains($"const place = {JsonSerializer.Serialize(SiteCopy.PlaceKeys)};", shell, StringComparison.Ordinal);

        // No press, no form, no address of the surface, no other site, and none of the screens the copy does not hold.
        foreach (var never in new[] { SinglePageApp.PassHeader, "POST", "method:", "<form", "/screens/", "/passes/", "/quotes/", "/watch/", "http://", "https://", "#/run/", "#/queue", "#/watch", SinglePageApp.AccountRoute, SinglePageApp.FindRoute, SinglePageApp.LightRoute, "id=\"status-light\"", SinglePageApp.BuildHeader, "id=\"newer\"", SinglePageApp.NewerWords })
        {
            Assert.DoesNotContain(never, shell, StringComparison.Ordinal);
        }

        var missing = SiteCopy.Missing(CopyNight);

        Assert.Contains(SiteCopy.Banner(CopyNight), missing, StringComparison.Ordinal);
        Assert.Contains(SiteCopy.NotHeld, missing, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", missing, StringComparison.Ordinal);
    }

    [Fact]
    public void AReportsVersionsAreListedNewestFirstWithThePageShownNamed()
    {
        IReadOnlyList<(DateOnly, string)> versions = [(new DateOnly(2026, 10, 22), "#/name/ROP"), (new DateOnly(2026, 10, 11), "#/name/ROP/2026-10-12")];

        var newest = SiteCopy.Versions("ROP", versions, "#/name/ROP");
        var earlier = SiteCopy.Versions("ROP", versions, "#/name/ROP/2026-10-12");

        Assert.Contains("data-versions=\"2\"", newest, StringComparison.Ordinal);
        Assert.Contains("<li><b>22 Oct 2026, the newest</b>, this page</li><li><a href=\"#/name/ROP/2026-10-12\">11 Oct 2026</a></li>", newest, StringComparison.Ordinal);
        Assert.Contains("<li><a href=\"#/name/ROP\">22 Oct 2026, the newest</a></li><li><b>11 Oct 2026</b>, this page</li>", earlier, StringComparison.Ordinal);
        Assert.Equal(string.Empty, SiteCopy.Versions("ROP", [], "#/name/ROP"));
    }

    [Fact]
    public async Task TheReadOnlyCopyHoldsEachScreenWithNoControlAndEveryLinkInItResolvesToAFileItHolds()
    {
        using var store = await FixtureReplay.ResearchedAsync();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        using var folder = new TemporaryDirectory();
        var before = StoreBytesHash(store.DatabaseFile);
        var said = new List<string>();

        async Task<(int, string)> Ask(string route)
        {
            using var answer = await client.GetAsync(route);

            return ((int)answer.StatusCode, await answer.Content.ReadAsStringAsync());
        }

        var copied = await SiteCopyCommand.WriteAsync(Ask, new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions()), folder.Path, said.Add);

        // Nothing refused, no page apart from the app's, and the store's file not touched by a byte.
        Assert.Empty(copied.Refused);
        Assert.Empty(copied.Faults ?? []);
        Assert.Equal(before, StoreBytesHash(store.DatabaseFile));

        // What changed since yesterday stands under each of its two menus, the rules' accounts' and the picker's.
        Assert.Equal(
            [("#/paper/changed", "What changed since yesterday", "Paper trading"), ("#/picker/changed", "What changed since yesterday", "AI stock picker")],
            SiteCopy.Menu.Where(entry => SiteCopyCommand.IndexScreens.Contains(entry.Route) && entry.View.EndsWith("-changed", StringComparison.Ordinal)).Select(entry => (entry.Route, entry.Words, entry.Menu)));

        // Home, Tonight, Past picks, Paper trading, the reports index and the universe list on each index, and the
        // researched stock's own page.
        foreach (var index in new[] { string.Empty, "?universe=400", "?universe=600" })
        {
            foreach (var screen in SiteCopyCommand.IndexScreens)
            {
                Assert.True(copied.Files.ContainsKey(SiteCopy.Canonical(screen + index)), $"{screen}{index} is not held.");
            }
        }

        Assert.True(copied.Files.ContainsKey("#/name/KEYS"));
        Assert.Contains(copied.Reports, report => report.Reports > 0);

        var shell = File.ReadAllText(Path.Combine(folder.Path, SiteCopy.ShellFile));
        var listed = JsonSerializer.Deserialize<Dictionary<string, string>>(Regex.Match(shell, "const held = (?<files>\\{.*?\\});").Groups["files"].Value)!;

        Assert.Equal(copied.Files.OrderBy(file => file.Key, StringComparer.Ordinal), listed.OrderBy(file => file.Key, StringComparer.Ordinal));
        Assert.Contains("connect-src 'self'", File.ReadAllText(Path.Combine(folder.Path, PublishedSite.HeadersFile)), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(folder.Path, SiteCopy.MissingFile)));

        foreach (var (route, file) in copied.Files)
        {
            var page = File.ReadAllText(Path.Combine(folder.Path, file));

            Assert.DoesNotContain("<form", page, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(SinglePageApp.PassHeader, page, StringComparison.Ordinal);
            Assert.DoesNotMatch("(?:action|data-[A-Za-z-]+)=\"/", page);

            // Every one of tonight's plans a page links is held, so no plan's row stands unlinked.
            Assert.DoesNotMatch("class=\"pl-row[^\"]*" + SiteCopy.NotHeldClass, page);

            // Every link to a screen names a route the copy holds.
            foreach (var link in SiteCopy.LinksIn(page))
            {
                Assert.True(copied.Files.ContainsKey(link), $"{route} links {link}, which the copy does not hold.");
            }
        }

        // The researched stock's page lists its report's versions.
        Assert.Contains("class=\"copy-versions\"", File.ReadAllText(Path.Combine(folder.Path, copied.Files["#/name/KEYS"])), StringComparison.Ordinal);
    }

    // A report's dated version is marked by its own night where a stock's page and chart page are marked by the copy's: its
    // price is that night's, and it says nothing of its prices being out of date. Only a close older than the page's own
    // night is said so, one a day older among them.
    // see: A report's dated version on the read-only copy is marked by its own night, and only a close older than that night is said to be out of date
    [Fact]
    public async Task AReportsDatedVersionIsMarkedByItsOwnNightAndAStocksOtherPagesByTheCopys()
    {
        var night = new DateOnly(2026, 10, 30);

        Assert.Equal(new DateOnly(2026, 9, 28), SiteCopy.NightOf("#/name/AAPL/2026-09-28", night));
        Assert.Equal(new DateOnly(2026, 9, 28), SiteCopy.NightOf("#/name/BRK.B/2026-09-28", night));
        Assert.Equal(night, SiteCopy.NightOf("#/name/AAPL", night));
        Assert.Equal(night, SiteCopy.NightOf("#/chart/AAPL", night));

        const string Masthead = "<span class=\"m-when\">As of the close of 2026-09-28, the last stored price. Levels and the plan come from completed sessions to 2026-09-28</span>";

        Assert.Equal("<span class=\"copy-asof\">As of the close of 28 Sep.</span> <span class=\"m-when\">Levels and the plan come from completed sessions to 2026-09-28</span>", SiteCopy.MarkedAtTheClose(Masthead, SiteCopy.NightOf("#/name/AAPL/2026-09-28", night)));
        Assert.Equal("<span class=\"copy-asof\">As of the close of 29 Sep.</span> <span class=\"m-when\">This stock's last stored price is from 28 Sep, so its prices may be out of date. Levels and the plan come from completed sessions to 2026-09-28</span>", SiteCopy.MarkedAtTheClose(Masthead, new DateOnly(2026, 9, 29)));

        using var store = await FixtureReplay.ResearchedAsync();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        using var folder = new TemporaryDirectory();

        var read = new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions());
        DateOnly earlier;

        // A night before the newest with a section of the researched stock's report written on it, which makes that night's
        // page a version of the report: the stock's session before its last stored bar.
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={store.DatabaseFile}"))
        {
            connection.Open();

            using var before = connection.CreateCommand();

            before.CommandText = "SELECT MAX(session_date) FROM bar WHERE ticker = 'KEYS' AND session_date < (SELECT MAX(session_date) FROM bar WHERE ticker = 'KEYS');";
            earlier = DateOnly.ParseExact((string)before.ExecuteScalar()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

            using var command = connection.CreateCommand();

            command.CommandText = "INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('KEYS', $earlier, '[]', 0, '{}', '[]');"
                + "UPDATE research_section SET as_of = $earlier WHERE ticker = 'KEYS' AND section = (SELECT MIN(section) FROM research_section WHERE ticker = 'KEYS' AND status = 'accepted' AND prose <> '');";
            command.Parameters.AddWithValue("$earlier", FormattableString.Invariant($"{earlier:yyyy-MM-dd}"));
            command.ExecuteNonQuery();
        }

        async Task<(int, string)> Ask(string route)
        {
            using var answer = await client.GetAsync(route);

            return ((int)answer.StatusCode, await answer.Content.ReadAsStringAsync());
        }

        var copied = await SiteCopyCommand.WriteAsync(Ask, read, folder.Path, _ => { });
        var dated = FormattableString.Invariant($"#/name/KEYS/{earlier:yyyy-MM-dd}");

        Assert.True(earlier < copied.Night, "The fixture holds one night, so no version is dated.");
        Assert.True(copied.Files.ContainsKey(dated), dated + " is not held.");

        var version = File.ReadAllText(Path.Combine(folder.Path, copied.Files[dated]));

        Assert.Contains(FormattableString.Invariant($"<span class=\"copy-asof\">As of the close of {earlier:dd MMM}.</span>"), version, StringComparison.Ordinal);
        Assert.DoesNotContain("last stored price is from", version, StringComparison.Ordinal);

        // Every stock's own page and chart the copy holds is marked by the night it is of, the charts among them.
        var stocks = copied.Files.Where(file => file.Key.StartsWith("#/name/", StringComparison.Ordinal) || file.Key.StartsWith("#/chart/", StringComparison.Ordinal)).ToArray();

        Assert.Contains(stocks, file => file.Key.StartsWith("#/chart/", StringComparison.Ordinal));
        Assert.All(stocks, file => Assert.Contains(
            FormattableString.Invariant($"<span class=\"copy-asof\">As of the close of {SiteCopy.NightOf(SiteCopy.PathOf(file.Key), copied.Night):dd MMM}.</span>"),
            File.ReadAllText(Path.Combine(folder.Path, file.Value)),
            StringComparison.Ordinal));
    }
}
