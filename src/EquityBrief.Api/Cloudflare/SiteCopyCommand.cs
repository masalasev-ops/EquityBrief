using System.Text;
using EquityBrief.Api.Reading;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;

namespace EquityBrief.Api.Cloudflare;

// What a copy wrote: the night it is of, each route it holds with its file, each index's reports and their versions, the
// routes not held and from 22.17 each leak of the method its files carry, by file and text; and from the correction of
// 2026-11-26 each page's faults against the app's, and Home's and Tonight's screens as the app draws them in the copy's words,
// by the route the app's shell asks for each.
public sealed record SiteCopyWritten(
    DateOnly Night,
    IReadOnlyDictionary<string, string> Files,
    IReadOnlyList<(string Index, int Reports, int Versions)> Reports,
    IReadOnlyList<string> Refused,
    IReadOnlyList<string>? Leaks = null,
    IReadOnlyList<string>? Faults = null,
    IReadOnlyDictionary<string, string>? AppPages = null);

// The read-only copy on Cloudflare Pages, written by the read surface's own verb, every screen drawn plain from 22.17.
// Each screen the copy holds is asked of the surface as the live shell asks for it, inside this process and over no
// network: Home, Tonight, Paper trading, the reports index and the universe list on each index, the views each
// of those links on its own screen and every page of the universe list; a chart page for every stock Home, Tonight or Paper
// trading links on any index; a stock page for each of those and for every stock with a written report, with each earlier
// dated version of a report on the page of the night that first drew it. Each is cleaned of its controls, its links resolved
// against the routes the copy holds, marked out of search and written as a file under the folder named, beside the copy's
// shell, the page a missing route is answered with, the robots file and the host's headers; and every file is then read for
// the method. It writes nothing to the store and asks no provider.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
public static class SiteCopyCommand
{
    // How many views of one screen beside its first the copy holds where the screen links them, so a screen whose links
    // multiply stays bounded.
    public const int ViewsAScreen = 40;

    // How many pages of the universe list, its own and its sectors', the copy holds on one index at most.
    public const int ListPages = 80;

    // The screens each index draws, as first drawn, Home first from 22.16, and from 22.17 no Loop and no Ledger.
    public static readonly IReadOnlyList<string> IndexScreens =
        [SinglePageApp.HomeRoute, SinglePageApp.TonightRoute, SinglePageApp.ReachedRoute, SinglePageApp.PaperChangedRoute, SinglePageApp.PaperAccountsRoute, SinglePageApp.PaperClosedRoute, SinglePageApp.PickerChangedRoute, SinglePageApp.ResearchedRoute, SinglePageApp.UniverseRoute];

    // The screens whose own links to other views of themselves the copy follows.
    static readonly string[] Followed = [SinglePageApp.PaperAccountsRoute, SinglePageApp.ResearchedRoute];

    // The headers the host serves every file with: no request to any address but the copy's own, no form sent anywhere,
    // no page framed elsewhere and no address of the copy handed to a source's site, and the copy kept out of search.
    public const string Headers =
        "/*\n"
        + "  Content-Security-Policy: default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; form-action 'none'; base-uri 'none'; frame-ancestors 'none'\n"
        + "  Referrer-Policy: no-referrer\n"
        + "  X-Robots-Tag: noindex, nofollow\n";

    public static async Task<SiteCopyWritten> WriteAsync(Func<string, Task<(int Status, string Body)>> surface, ReadApi read, string folder, Action<string> say)
    {
        var refused = new List<string>();

        if (await read.SchemaBehindAsync() is { } behind)
        {
            refused.Add($"the store's schema is behind the build's ({behind.Store} against {behind.Checkout}), so no screen is drawn as the surface draws it");

            return new SiteCopyWritten(DateOnly.MinValue, new Dictionary<string, string>(), [], refused);
        }

        if (await read.NewestNightAsync() is not { } night)
        {
            refused.Add("the store holds no night, so there is nothing to copy");

            return new SiteCopyWritten(DateOnly.MinValue, new Dictionary<string, string>(), [], refused);
        }

        var drawn = new Dictionary<string, string>(StringComparer.Ordinal);
        var order = new List<string>();

        async Task<string?> Ask(string route)
        {
            if (drawn.TryGetValue(route, out var known))
            {
                return known;
            }

            if (!SiteCopy.Holdable(route) || SiteCopy.ServerRoute(route) is not { } server)
            {
                return null;
            }

            var (status, text) = await surface(server);

            if (status is < 200 or >= 300)
            {
                refused.Add($"{route} answered {status}, so it is not held");

                return null;
            }

            drawn[route] = text;
            order.Add(route);

            return text;
        }

        // Each index's screens as first drawn.
        foreach (var index in Universes.Offered)
        {
            foreach (var screen in IndexScreens)
            {
                await Ask(OnIndex(screen, index));
            }

            // Reached today's current day and the trading days before it its picker offers, each at its own address.
            // see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
            if (drawn.TryGetValue(OnIndex(SinglePageApp.ReachedRoute, index), out var reachedPage))
            {
                foreach (var day in SiteCopy.LinksIn(reachedPage).Where(link => SiteCopy.PathOf(link) == SinglePageApp.ReachedRoute && link.Contains(SinglePageApp.ReachedDayKey + "=", StringComparison.Ordinal)).Take(ViewsAScreen))
                {
                    await Ask(day);
                }
            }

            say($"{index.Name}: its screens drawn, {drawn.Count} held so far");
        }

        // The views each followed screen links on its own first view, one step deep; each rule's page that Accounts links; and
        // every page of the universe list and of each sector's, its sorts and other filters left out since they multiply past
        // any bound; each bounded.
        foreach (var index in Universes.Offered)
        {
            foreach (var screen in Followed)
            {
                if (drawn.TryGetValue(OnIndex(screen, index), out var shown))
                {
                    foreach (var view in SiteCopy.LinksIn(shown).Where(link => SiteCopy.PathOf(link) == screen).Take(ViewsAScreen))
                    {
                        await Ask(view);
                    }
                }
            }

            if (drawn.TryGetValue(OnIndex(SinglePageApp.PaperAccountsRoute, index), out var paper))
            {
                foreach (var log in SiteCopy.LinksIn(paper).Where(link => SiteCopy.PathOf(link).StartsWith(SinglePageApp.PaperRuleRoute, StringComparison.Ordinal)).Take(ViewsAScreen))
                {
                    await Ask(log);
                }
            }

            // From the operator's correction of 2026-11-26 every one of tonight's plans Home or Tonight links at its own address,
            // and Paper trading's "Last 5 trading days" tab with each of its pages, as Home and Tonight link it.
            // see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element
            foreach (var screen in new[] { SinglePageApp.HomeRoute, SinglePageApp.TonightRoute })
            {
                if (drawn.TryGetValue(OnIndex(screen, index), out var shown))
                {
                    foreach (var plan in SiteCopy.LinksIn(shown).Where(link => link.StartsWith(EquityBrief.Web.Marks.MarkRenderer.PlanRoute, StringComparison.Ordinal)))
                    {
                        await Ask(plan);
                    }

                    foreach (var tab in SiteCopy.LinksIn(shown).Where(link => link.StartsWith(SinglePageApp.PaperRuleRoute, StringComparison.Ordinal)).Take(ViewsAScreen))
                    {
                        if (await Ask(tab) is { } tabbed)
                        {
                            foreach (var page in SiteCopy.LinksIn(tabbed).Where(link => link.StartsWith(SinglePageApp.PaperRuleRoute, StringComparison.Ordinal) && link.Contains(EquityBrief.Web.Marks.PaperLink.TabKey + "=" + EquityBrief.Web.Marks.MarkRenderer.RecentTab, StringComparison.Ordinal)).Take(ViewsAScreen))
                            {
                                await Ask(page);
                            }
                        }
                    }
                }
            }

            var pages = new Queue<string>([OnIndex(SinglePageApp.UniverseRoute, index)]);
            var seen = new HashSet<string>(pages, StringComparer.Ordinal);

            while (pages.Count > 0 && seen.Count <= ListPages)
            {
                if (await Ask(pages.Dequeue()) is { } page)
                {
                    foreach (var next in SiteCopy.LinksIn(page).Where(link => SiteCopy.PathOf(link) == SinglePageApp.UniverseRoute && PagesAndSectors(link) && seen.Add(link)))
                    {
                        pages.Enqueue(next);
                    }
                }
            }
        }

        say($"the indices' views drawn, {drawn.Count} held so far");

        // Every stock Tonight or Paper trading links on any index, and every stock with a written report.
        var charted = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var index in Universes.Offered)
        {
            foreach (var screen in new[] { SinglePageApp.HomeRoute, SinglePageApp.TonightRoute, SinglePageApp.PaperAccountsRoute, SinglePageApp.PaperClosedRoute })
            {
                if (drawn.TryGetValue(OnIndex(screen, index), out var shown))
                {
                    charted.UnionWith(SiteCopy.LinksIn(shown).Where(link => link.StartsWith("#/chart/", StringComparison.Ordinal) && !link.Contains('?', StringComparison.Ordinal)).Select(link => link["#/chart/".Length..]));
                }
            }
        }

        var researched = (await read.ResearchedAsync()).ToDictionary(row => row.Ticker, StringComparer.Ordinal);
        var reported = new SortedSet<string>(researched.Keys, StringComparer.Ordinal);

        foreach (var ticker in charted)
        {
            await Ask("#/chart/" + ticker);
        }

        say($"{charted.Count} stocks' chart pages drawn");

        foreach (var ticker in charted.Union(reported))
        {
            await Ask("#/name/" + ticker);
        }

        say($"{charted.Union(reported).Count()} stocks' pages drawn");

        // Each report's dated versions: the newest on the stock's own page, and each earlier one on the page of the first
        // night on or after the day it was written, which is the first page that draws it, a night that would be tonight's
        // folding into the stock's own page.
        var nights = await read.NightsAsync();
        var versions = new Dictionary<string, IReadOnlyList<(DateOnly Written, string Route)>>(StringComparer.Ordinal);

        foreach (var ticker in reported)
        {
            var listed = new List<(DateOnly Written, string Route)>();

            foreach (var written in await read.ReportDaysAsync(ticker))
            {
                var first = nights.Where(stored => stored >= written).DefaultIfEmpty(night).Min();
                var route = first >= night ? "#/name/" + ticker : "#/name/" + ticker + "/" + first.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

                if (listed.All(version => version.Route != route) && (route == "#/name/" + ticker || await Ask(route) is not null))
                {
                    listed.Add((written, route));
                }
            }

            versions[ticker] = listed;
        }

        say($"{versions.Values.Sum(listed => listed.Count)} report versions held over {reported.Count} reports");

        // Every held screen cleaned, its links resolved against what is held, and written under the folder.
        var held = new HashSet<string>(order, StringComparer.Ordinal);
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        var faults = new List<string>();
        var worded = new Dictionary<string, string>(StringComparer.Ordinal);

        Directory.CreateDirectory(folder);

        foreach (var route in order)
        {
            var path = SiteCopy.PathOf(route);
            var markup = SiteCopy.Clean(drawn[route]);

            if (path.StartsWith("#/chart/", StringComparison.Ordinal) || path.StartsWith("#/name/", StringComparison.Ordinal))
            {
                markup = SiteCopy.MarkedAtTheClose(markup, SiteCopy.NightOf(path, night));
            }

            if (path == SinglePageApp.HomeRoute)
            {
                markup = SiteCopy.HomeMarked(markup, night);
            }

            if (path.StartsWith("#/name/", StringComparison.Ordinal) && versions.TryGetValue(path["#/name/".Length..].Split('/')[0], out var listed))
            {
                markup = SiteCopy.Versions(path["#/name/".Length..].Split('/')[0], listed, route) + markup;
            }

            var linked = SiteCopy.NoIndex + SiteCopy.Worded(SiteCopy.Relink(markup, route, held, stockPagesFirst: path == SinglePageApp.ResearchedRoute));

            var file = SiteCopy.FileOf(route);

            // From the operator's correction of 2026-11-26 each page read against the app's: every link resolving inside the
            // copy or kept not-held with its classes, and no section the app's page does not hold.
            // see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element
            faults.AddRange(SiteCopy.LinkFaults(file, markup, linked, held));
            faults.AddRange(SiteCopy.SectionFaults(file, drawn[route], linked));

            // Home and Tonight as the app draws them in the copy's words, every link as the app links it, which the layout
            // check lays out in the app's own shell beside the copy's.
            if ((path == SinglePageApp.HomeRoute || path == SinglePageApp.TonightRoute) && SiteCopy.ServerRoute(route) is { } server)
            {
                worded[server] = SiteCopy.NoIndex + SiteCopy.Worded(markup);
            }

            files[route] = file;
            Write(folder, file, linked);
        }

        // The stocks the copy's own search offers, each one whose page it holds, as the app's search names it; a stock that has
        // left every index keeps its name and its report's day.
        // see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
        var members = (await read.FindableAsync([.. Universes.Offered.Select(index => index.Code)], night)).ToDictionary(stock => stock.Ticker, StringComparer.Ordinal);
        var stocks = SinglePageApp.FindList(
            await read.MembersByIndexAsync(night),
            charted.Union(reported)
                .Where(ticker => held.Contains("#/chart/" + ticker) || held.Contains("#/name/" + ticker))
                .Order(StringComparer.Ordinal)
                .Select(ticker => members.TryGetValue(ticker, out var stock)
                    ? new Findable(ticker, stock.Name, stock.Researched, Universes.ByCode(stock.Index)?.Word)
                    : new Findable(ticker, researched.GetValueOrDefault(ticker)?.Name, researched.GetValueOrDefault(ticker)?.Written, null)));

        Write(folder, SiteCopy.ShellFile, SiteCopy.Shell(night, files, stocks));
        Write(folder, SiteCopy.MissingFile, SiteCopy.Missing(night));
        Write(folder, SiteCopy.RobotsFile, SiteCopy.Robots);
        Write(folder, EquityBrief.Core.Cloudflare.PublishedSite.HeadersFile, Headers);
        File.WriteAllText(RoutesFile(folder), System.Text.Json.JsonSerializer.Serialize(files), new UTF8Encoding(false));

        // Every file the copy wrote read for the method, against every name the register holds standing and the setting
        // words of each live rule's registration.
        var needles = await NeedlesAsync(read);
        var leaks = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => (Path: path, Name: Path.GetRelativePath(folder, path).Replace('\\', '/')))
            .OrderBy(file => file.Name, StringComparer.Ordinal)
            .SelectMany(file => SiteCopy.Leaks(file.Name, File.ReadAllText(file.Path, Encoding.UTF8), needles))
            .ToArray();

        say(FormattableString.Invariant($"read every file for the method against {needles.Count} needles: {(leaks.Length == 0 ? "none found" : $"{leaks.Length} found")}"));

        // Each index's reports, as its own reports index lists them, and the versions they hold.
        var counts = Universes.Offered
            .Select(index =>
            {
                var listedOn = drawn.TryGetValue(OnIndex(SinglePageApp.ResearchedRoute, index), out var shown)
                    ? SiteCopy.LinksIn(shown).Where(link => link.StartsWith("#/chart/", StringComparison.Ordinal) && !link.Contains('?', StringComparison.Ordinal)).Select(link => link["#/chart/".Length..]).Distinct(StringComparer.Ordinal).ToArray()
                    : [];

                return (index.Name, listedOn.Length, listedOn.Sum(ticker => versions.TryGetValue(ticker, out var listed) ? listed.Count : 0));
            })
            .ToArray();

        return new SiteCopyWritten(night, files, counts, refused, leaks, faults, worded);
    }

    // How a live rule's registration opens, the register naming every live rule so.
    const string LiveRule = "the live ";

    // The flag that draws Reached today alone into a copy already held, after each of the session's checks.
    public const string ReachedOnly = EquityBrief.Core.Cloudflare.PublishedSite.ReachedOnly;

    static string OnIndex(string screen, UniverseChoice index) =>
        SiteCopy.Canonical(index == Universes.Large ? screen : screen + "?" + Universes.Query + "=" + index.Word);

    // The routes a whole copy holds and the file each is written to, kept beside the copy's folder and never inside it, which
    // a copy drawing Reached today alone links its pages against.
    public static string RoutesFile(string folder) =>
        Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)))!, "site-routes.json");

    // Every name the register holds standing and the setting words of each live rule's registration, which no file of the copy
    // may carry.
    static async Task<IReadOnlyList<MethodNeedle>> NeedlesAsync(ReadApi read)
    {
        var standing = new List<string>();

        foreach (var row in (await read.RegisteredCandidatesAsync()).OrderBy(row => row.Id))
        {
            if (row.Event == EquityBrief.Core.Candidates.CandidateFamily.Registered)
            {
                standing.Remove(row.Candidate);
                standing.Add(row.Candidate);
            }
            else if (row.Retires is { } retired)
            {
                standing.Remove(retired);
            }
        }

        return [.. SiteCopy.MethodNeedles(standing, standing.Where(name => name.StartsWith(LiveRule, StringComparison.Ordinal)))];
    }

    // After each of the session's checks: Reached today drawn again on each index and each day held into the copy a whole publish wrote, its
    // links resolved against the routes that copy holds, and each file read for the method; nothing drawn where no whole copy
    // is held, which then waits for its next publish.
    // see: The read-only copy holds Reached today and is published again after each check, the one page of it drawing a live quote
    public static async Task<SiteCopyWritten> WriteReachedAsync(Func<string, Task<(int Status, string Body)>> surface, ReadApi read, string folder, Action<string> say)
    {
        var refused = new List<string>();

        if (!File.Exists(RoutesFile(folder)) || !File.Exists(Path.Combine(folder, SiteCopy.ShellFile)))
        {
            refused.Add("no whole copy is held to draw Reached today into, so it waits for the copy's next publish");

            return new SiteCopyWritten(DateOnly.MinValue, new Dictionary<string, string>(), [], refused);
        }

        if (await read.NewestNightAsync() is not { } night)
        {
            refused.Add("the store holds no night, so there is nothing to copy");

            return new SiteCopyWritten(DateOnly.MinValue, new Dictionary<string, string>(), [], refused);
        }

        var files = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(RoutesFile(folder))) ?? [];
        var held = new HashSet<string>(files.Keys, StringComparer.Ordinal);
        var written = new Dictionary<string, string>(StringComparer.Ordinal);
        var faults = new List<string>();

        // Each index's page and every day of it the copy holds, so a day a check has read again is drawn again at its own
        // address as well.
        var routes = Universes.Offered.Select(index => OnIndex(SinglePageApp.ReachedRoute, index))
            .Concat(files.Keys.Where(route => SiteCopy.PathOf(route) == SinglePageApp.ReachedRoute && route.Contains(SinglePageApp.ReachedDayKey + "=", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

        foreach (var route in routes)
        {
            if (!files.TryGetValue(route, out var file) || SiteCopy.ServerRoute(route) is not { } server)
            {
                refused.Add($"{route} is not held in the copy, so it waits for the copy's next publish");

                continue;
            }

            var (status, text) = await surface(server);

            if (status is < 200 or >= 300)
            {
                refused.Add($"{route} answered {status}, so it is not drawn again");

                continue;
            }

            var markup = SiteCopy.Clean(text);
            var linked = SiteCopy.NoIndex + SiteCopy.Worded(SiteCopy.Relink(markup, route, held));

            faults.AddRange(SiteCopy.LinkFaults(file, markup, linked, held));
            written[route] = file;
            Write(folder, file, linked);
        }

        var needles = await NeedlesAsync(read);
        string[] leaks = [.. written.Values.Order(StringComparer.Ordinal).SelectMany(file => SiteCopy.Leaks(file, File.ReadAllText(Path.Combine([folder, .. file.Split('/')]), Encoding.UTF8), needles))];

        say(FormattableString.Invariant($"Reached today drawn again on {written.Count} pages, read for the method against {needles.Count} needles: {(leaks.Length == 0 ? "none found" : $"{leaks.Length} found")}"));

        return new SiteCopyWritten(night, files, [], refused, leaks, faults);
    }

    // A link to the universe list naming nothing but a page, a sector and the index.
    static bool PagesAndSectors(string route) =>
        route.IndexOf('?', StringComparison.Ordinal) is var cut && cut >= 0
        && route[(cut + 1)..].Split('&').All(pair => pair.StartsWith("page=", StringComparison.Ordinal) || pair.StartsWith("sector=", StringComparison.Ordinal) || pair.StartsWith(Universes.Query + "=", StringComparison.Ordinal));

    // One file of the copy, written whole in UTF-8 under the folder, its folders made first.
    static void Write(string folder, string file, string text)
    {
        var target = Path.Combine([folder, .. file.Split('/')]);

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, new UTF8Encoding(false).GetBytes(text));
    }
}
