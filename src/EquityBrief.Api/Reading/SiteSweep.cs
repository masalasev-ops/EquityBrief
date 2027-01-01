using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// From the operator's order of 2026-12-02, Stage C: every screen the operator opens drawn as the shell asks for it, each index's
// screens and every view each links of itself, a tab, a filter, an account, a version, a page of a list and each day Reached
// today's picker offers, and every link any of them draws asked once; each page held to five rules: every count drawn equals
// the rows drawn under it, every order's and trade's state is the one read's, no leftover token, every link answers 200 and every
// page answers within 3 seconds. It writes nothing to the store.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public static partial class SiteSweep
{
    public const string Verb = "site-sweep";

    public const string NightsFlag = SiteSweepResult.NightsFlag;

    // The exit code of a sweep that found something.
    public const int Found = 5;

    // The longest a page may take to answer, and a main screen to be drawn.
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);

    // The main screens as the surface draws them after a night, each but Run and the three Homes held to the limit by its drawing's
    // own time: the sweep then asks them from their drawings, which answer at once, so the draw is the wait a screen opened before
    // it finishes gives. Run and the Homes are held by the page opened, and their drawing's time is kept as information.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    // Each drawn past the limit is drawn again once nothing else runs and held by that second drawing, its first kept beside it; a
    // sweep stopped short says each slow by its first drawing, since it never drew it again.
    // see: A main screen is held to 3 seconds as drawn again with nothing else running, and a page first drawn past 10 seconds is kept for later
    // A night's Home, Plans or Run opened by its date answers from its drawing as Run and the Homes do, so each the sweep opened is
    // held as they are; one it did not open is held by its drawing again.
    // see: An earlier night's Home, Plans and Run are held to 3 seconds by the page opened as Run and the Homes are
    public static IReadOnlyList<SiteSweepFinding> DrawnSlow(IReadOnlyList<(string Address, TimeSpan Took)> main, IReadOnlyList<(string Address, TimeSpan Took)> again, bool alone, bool stopped, IReadOnlySet<string> opened) =>
    [
        .. DrawnAgainAsked(main, opened).Select(address => main.First(one => one.Address == address)).Select(one => stopped
            ? new SiteSweepFinding(NameOf(one.Address), IndexOf(one.Address, string.Empty), FilterOf(one.Address), SiteSweepResult.Slow,
                string.Create(CultureInfo.InvariantCulture, $"it took {one.Took.TotalSeconds:0.0} seconds as first drawn after the night, past the {Limit.TotalSeconds:0} allowed, and the sweep stopped before drawing it again"))
            : Timed(AsDrawn(one), again.Where(drawn => drawn.Address == one.Address).Select(drawn => (TimeSpan?)drawn.Took).FirstOrDefault(), alone)),
    ];

    // The main screens drawn again once nothing else runs: each past the limit as first drawn, Run and the Homes aside and each
    // night's page the sweep opened by its date.
    public static IReadOnlyList<string> DrawnAgainAsked(IReadOnlyList<(string Address, TimeSpan Took)> main, IReadOnlySet<string> opened) =>
        [.. main.Where(one => one.Took > Limit && !HeldByTheirAnswer.Contains(one.Address) && !(OfANight(one.Address) && opened.Contains(one.Address))).Select(one => one.Address).Distinct(StringComparer.Ordinal)];

    // A night's Home, Plans or Run as its address names it by its date.
    static bool OfANight(string address) =>
        NightIn().IsMatch(SiteCopy.PathOf(address))
        && (address.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal)
            || address.StartsWith(SinglePageApp.NightRoute, StringComparison.Ordinal)
            || address.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal));

    // Each of them among the main screens drawn, with the index it draws, which the sweep of every page opens whether or not a
    // page it follows links it: no page but the Run page itself links an earlier night's Run.
    // see: An earlier night's Home, Plans and Run are held to 3 seconds by the page opened as Run and the Homes are
    public static IReadOnlyList<(string Address, string Index)> NightsPages(IReadOnlyList<(string Address, TimeSpan Took)> main) =>
        [.. main.Where(one => OfANight(one.Address)).Select(one => (one.Address, IndexOf(one.Address, Universes.Large.Name)))];

    static Drawn AsDrawn((string Address, TimeSpan Took) one) =>
        new(one.Address, IndexOf(one.Address, string.Empty), FilterOf(one.Address), 200, string.Empty, one.Took, false);

    // The first drawing after the night past which a page is listed to be made faster later, which fails nothing.
    public static readonly TimeSpan LaterPast = TimeSpan.FromSeconds(10);

    // Each page, a main screen by its drawing after the night and every other by its first answer, whose first time is past the
    // bound for later, a page named once at its slowest.
    // see: A main screen is held to 3 seconds as drawn again with nothing else running, and a page first drawn past 10 seconds is kept for later
    public static IReadOnlyList<SiteSweepFinding> Later(IReadOnlyList<(string Address, TimeSpan Took)> main, IReadOnlyList<Drawn> pages) =>
    [
        .. main.Select(AsDrawn).Concat(pages.Where(page => page.Status == 200))
            .Where(page => page.Took > LaterPast)
            .GroupBy(page => page.Address, StringComparer.Ordinal)
            .Select(page => page.MaxBy(one => one.Took)!)
            .Select(page => Finding(page, SiteSweepResult.Later, string.Create(CultureInfo.InvariantCulture, $"it took {page.Took.TotalSeconds:0.0} seconds as first drawn after the night, past the {LaterPast.TotalSeconds:0} kept for later"))),
    ];

    // Run and each index's Home, whose drawing after the night re-adds every night the store holds.
    public static IReadOnlyList<string> HeldByTheirAnswer { get; } =
        [.. Universes.Offered.Select(index => OnIndex(SinglePageApp.HomeRoute, index)), SiteCopy.Canonical(SinglePageApp.RunRoute)];

    // How long each of Run and the Homes took to draw in the background after the night, as information; and for each night's
    // pages opened by its date one line an index, the slowest night's drawing of how many, so eighty pages are four or five lines.
    public static IReadOnlyList<SiteSweepFinding> DrawnTimes(IReadOnlyList<(string Address, TimeSpan Took)> main) =>
    [
        .. main.Where(one => HeldByTheirAnswer.Contains(one.Address)).Select(one => new SiteSweepFinding(
            NameOf(one.Address),
            IndexOf(one.Address, string.Empty),
            FilterOf(one.Address),
            SiteSweepResult.Drawn,
            string.Create(CultureInfo.InvariantCulture, $"drawn in the background after the night in {one.Took.TotalSeconds:0.0} seconds"))),
        .. main.Where(one => OfANight(one.Address))
            .GroupBy(one => (Page: SiteSweepResult.NameOf(NameOf(one.Address)), Index: IndexOf(one.Address, Universes.Large.Name)))
            .Select(nights => (nights.Key.Index, Slowest: nights.MaxBy(one => one.Took), Count: nights.Count()))
            .Select(nights => new SiteSweepFinding(
                NameOf(nights.Slowest.Address),
                nights.Index,
                FilterOf(nights.Slowest.Address),
                SiteSweepResult.Drawn,
                string.Create(CultureInfo.InvariantCulture, $"{nights.Count} {(nights.Count == 1 ? "night" : "nights")} drawn in the background after the night, the slowest, of {DateOnly.ParseExact(NightIn().Match(nights.Slowest.Address).Value, "yyyy-MM-dd", CultureInfo.InvariantCulture):d MMM}, in {nights.Slowest.Took.TotalSeconds:0.0} seconds"))),
    ];

    // A page answering with a drawing made before the last job that wrote the store finished, so a page answering at once is never
    // one drawn before what it draws last changed. The drawing's line names it to the second, and the job's end is read so too.
    public static SiteSweepFinding? Stale(Drawn page, DateTimeOffset lastJobEnded) =>
        DrawnAtMark().Match(page.Html) is { Success: true } mark
        && DateTimeOffset.TryParse(mark.Groups["at"].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at)
        && at < lastJobEnded.AddTicks(-(lastJobEnded.Ticks % TimeSpan.TicksPerSecond))
            ? new SiteSweepFinding(NameOf(page.Address), page.Index, page.Filter, SiteSweepResult.Stale, "it answered with a drawing made before the last job finished, so it may show figures that have changed since")
            : null;

    // A page answering from a drawing that names another night than the newest the store holds, or names none, where it was not
    // drawn for the ask.
    // see: A page is never answered from a drawing of an earlier night than the newest, and the sweep fails one that is
    public static SiteSweepFinding? NightBehind(Drawn page, DateOnly newest)
    {
        var night = newest.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (DrawnNightMark().Match(page.Html) is not { Success: true } mark || mark.Groups["stands"].Value == "now" || mark.Groups["night"].Value == night)
        {
            return null;
        }

        return new SiteSweepFinding(
            NameOf(page.Address),
            page.Index,
            page.Filter,
            SiteSweepResult.Stale,
            mark.Groups["night"].Success
                ? "it answered with a drawing of the night of " + mark.Groups["night"].Value + ", not the newest night of " + night
                : "it answered with a drawing that names no night, so it may be of a night before the newest");
    }

    // The trading days before the newest that the sweep draws of each view of an earlier night, Reached today's picker's days
    // and Home's, Plans', the Run page's and the picker's nights alike.
    public const int ReachedDays = 20;

    // The most pages the sweep draws; past it, the addresses not drawn are said as one finding.
    // see: The check of every page draws up to 12,000 pages and names as one finding what lies past them
    public const int Bound = 12_000;

    // The most keys of a view's address beside its index, its page and its day that the sweep draws together.
    public const int Combined = 2;

    static readonly string[] Unfiltered = [Universes.Query, "page", SinglePageApp.ReachedDayKey];

    static int FilterKeys(string address) =>
        address.IndexOf('?', StringComparison.Ordinal) is var cut and >= 0
            ? address[(cut + 1)..].Split('&').Count(pair => !Unfiltered.Contains(pair.Split('=')[0], StringComparer.Ordinal))
            : 0;

    // The screens of each index the sweep starts from, as first drawn.
    public static readonly IReadOnlyList<string> IndexScreens =
    [
        SinglePageApp.HomeRoute, SinglePageApp.TonightRoute, SinglePageApp.ReachedRoute,
        SinglePageApp.PaperOrdersRoute, SinglePageApp.PaperChangedRoute, SinglePageApp.PaperAccountsRoute, SinglePageApp.SharedRoute, SinglePageApp.RunningRoute, SinglePageApp.PaperClosedRoute, SinglePageApp.PaperRuleRoute + SinglePageApp.FirstRule, SinglePageApp.PaperMineRoute, SinglePageApp.OlderRoute,
        SinglePageApp.ResearchedRoute, SinglePageApp.UniverseRoute, SinglePageApp.PickerTabRoute, SinglePageApp.PickerTradesRoute, SinglePageApp.PickerChangedRoute, SinglePageApp.PickerNightsRoute, SinglePageApp.PickerLearnsRoute,
        SinglePageApp.WinnersRoute,
    ];

    // The screens drawn once for all three indices.
    public static readonly IReadOnlyList<string> SharedScreens =
    [
        SinglePageApp.RunRoute, SinglePageApp.QueueRoute, SinglePageApp.WatchRoute, SinglePageApp.HistoryRoute, SinglePageApp.LedgerRoute,
        SinglePageApp.LoopRoute, SinglePageApp.ReviewRoute, SinglePageApp.CaseRoute, SinglePageApp.MarkingRoute, SinglePageApp.WorthRoute,
    ];

    // The pages the sweep after each night draws, and no other: each index's screens as first opened, the screens drawn once, and
    // the page of each rule running on each index, the first rule's standing among the screens and drawn once.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    public static IReadOnlyList<(string Address, string Index)> MainPages(IReadOnlyDictionary<string, IReadOnlyList<string>> running) =>
    [
        .. Universes.Offered.SelectMany(index => IndexScreens.Select(screen => (OnIndex(screen, index), index.Name)))
            .Concat(SharedScreens.Select(screen => (SiteCopy.Canonical(screen), string.Empty)))
            .Concat(Universes.Offered.SelectMany(index => (running.GetValueOrDefault(index.Code) ?? []).Select(rule => (OnIndex(SinglePageApp.PaperRuleRoute + rule, index), index.Name))))
            .DistinctBy(page => page.Item1, StringComparer.Ordinal),
    ];

    // The screens among them, drawn in the background before the sweep opens each; a rule's own page is drawn as it is opened.
    public static IReadOnlyList<string> MainPagesDrawnFirst { get; } =
        [.. MainPages(new Dictionary<string, IReadOnlyList<string>>()).Select(page => page.Address)];

    // The screens whose links to other views of themselves the sweep follows, every one: tabs, filters, accounts, versions and
    // pages. A stock's own pages are asked once each for their answer and their tokens and followed no further.
    static bool Followed(string path) =>
        IndexScreens.Contains(path) || path == SinglePageApp.LoopRoute || path == SinglePageApp.LedgerRoute || path == SinglePageApp.HistoryRoute
        || path.StartsWith(Web.Marks.MarkRenderer.PlanRoute, StringComparison.Ordinal)
        || path.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal)
        || path.StartsWith(SinglePageApp.PaperRuleRoute, StringComparison.Ordinal);

    // A page as the sweep drew it: its address, the index and filter it was drawn under, its answer and how long it took.
    public sealed record Drawn(string Address, string Index, string Filter, int Status, string Html, TimeSpan Took, bool Newest);

    // A sweep stopped at a safe point names why, and the pages it drew of those it had found.
    public sealed record Sweep(IReadOnlyList<Drawn> Pages, IReadOnlyList<SiteSweepFinding> Findings, int Assertions, string? Stopped = null);

    // Asked before each page, and the sweep stops there where it answers a reason: a night holding its lock, or a night due to
    // start, which the AI stock picker follows. Where the main pages are named it draws those and no other, following no link,
    // and what leads to a page it does not draw is said as not checked, neither an assertion nor a finding.
    // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    public static async Task<Sweep> RunAsync(
        Func<string, Task<(int Status, string Body)>> surface,
        Func<string, Task<OrderStatusBook?>> statuses,
        DateOnly earliest,
        Action<string> say,
        IReadOnlyList<SitePress>? presses = null,
        Func<SitePress, Task<(int Status, string Body)>>? press = null,
        Func<string?>? stopFor = null,
        DateTimeOffset? lastJobEnded = null,
        DateOnly? newestNight = null,
        Func<string, Task<Web.Marks.VerdictSumsView?>>? sums = null,
        Func<Task<bool>>? quiet = null,
        IReadOnlyList<(string Address, string Index)>? mainPages = null,
        TimeSpan? drawnAgainPast = null,
        Func<IReadOnlyCollection<string>, Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>>>? figures = null,
        IReadOnlyList<(string Address, string Index)>? nightsPages = null,
        Func<string, DateOnly?, Task<string?>>? indexOf = null,
        IReadOnlyList<RunningRule>? rules = null,
        OlderRule? older = null,
        RunningHeld? onPaper = null,
        Func<string, DateOnly, Task<StoredMarketChecks?>>? marketChecks = null)
    {
        var drawn = new Dictionary<string, Drawn>(StringComparer.Ordinal);
        var order = new List<Drawn>();
        var queue = new Queue<(string Address, string Index)>();
        var waiting = new HashSet<string>(StringComparer.Ordinal);
        var skipped = 0;

        // The links and the counts of a sweep of the main pages that lead to a page it does not draw.
        var leftOut = new HashSet<string>(StringComparer.Ordinal);
        var notHeld = 0;

        void Enqueue(string address, string index)
        {
            // Every value of every key is reached with at most two keys beside the index and the page, so filters that combine
            // freely, a family shown with a tab with a span, are each drawn and their every combination is not.
            if (FilterKeys(address) > Combined || !waiting.Add(address))
            {
                return;
            }

            if (waiting.Count > Bound)
            {
                skipped++;

                return;
            }

            queue.Enqueue((address, index));
        }

        foreach (var (address, index) in mainPages ?? MainPages(new Dictionary<string, IReadOnlyList<string>>()))
        {
            Enqueue(address, index);
        }

        // Each night's Home, Plans and Run by its date, which a sweep of the main pages draws none of.
        // see: An earlier night's Home, Plans and Run are held to 3 seconds by the page opened as Run and the Homes are
        foreach (var (address, index) in mainPages is null ? nightsPages ?? [] : [])
        {
            Enqueue(address, index);
        }

        // Every stock the record holds a plan or trade of on each index, its chart page drawn whether or not a list links it, a
        // stock in no index among them.
        // see: Every plan's state is stored by the night, and every page reads it from that record alone
        foreach (var index in mainPages is null ? Universes.Offered : [])
        {
            if (await statuses(index.Code) is { } recorded)
            {
                foreach (var ticker in RecordedStocks([recorded]))
                {
                    Enqueue(SiteCopy.Canonical(SinglePageApp.ChartHref(ticker)), index.Name);
                }
            }
        }

        var findings = new List<SiteSweepFinding>();
        var assertions = 0;
        var first = earliest.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Each page held to its rules as soon as it is drawn, every finding said as it is found, so a sweep stopped short still
        // names what it found; a count whose rows its link opens is held once every page is drawn.
        void Found(IEnumerable<SiteSweepFinding> found)
        {
            foreach (var finding in found)
            {
                findings.Add(finding);
                say(finding.Kind + ": " + SiteSweepResult.Line(finding));
            }
        }

        async Task<(int Status, string Body)> AskedAsync(string route)
        {
            try
            {
                return await surface(route);
            }
            catch (Exception failed) when (failed is not OutOfMemoryException)
            {
                return (500, failed.GetType().Name + ": " + failed.Message);
            }
        }

        void OfTheBar(IEnumerable<string> wrong) =>
            Found(wrong.Select(words => new SiteSweepFinding(ShellPage, string.Empty, string.Empty, SiteSweepResult.Bar, words)));

        // The bar every page is drawn beneath, read off the shell once.
        // see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
        var (shellStatus, shell) = await AskedAsync(ShellRoute);

        OfTheBar(shellStatus == 200 ? BarMissing(shell) : [string.Create(CultureInfo.InvariantCulture, $"it answered {shellStatus}, not 200")]);
        assertions++;

        // What the menu opens, each held to be headed with its entry's words, a sweep of every page drawing each on every index
        // it reads whether or not a page links it, as the index menu beside it does.
        // see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
        // see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
        var menu = MenuEntries(shell);

        foreach (var (address, _) in mainPages is null ? menu : [])
        {
            if (!SinglePageApp.ReadsIndex(address))
            {
                Enqueue(address, string.Empty);

                continue;
            }

            foreach (var index in Universes.Offered)
            {
                Enqueue(OnIndex(address, index), index.Name);
            }
        }

        string? stopped = null;

        while (queue.Count > 0)
        {
            if (stopFor?.Invoke() is { } why)
            {
                stopped = why;

                break;
            }

            var (address, index) = queue.Dequeue();

            if (SinglePageApp.ServerRouteOf(address) is not { } server)
            {
                continue;
            }

            var timer = Stopwatch.StartNew();
            var (status, body) = await AskedAsync(server);

            timer.Stop();

            // The page weighed as it opens, then every part left out of it opened and put back, so each is held to every rule below.
            // see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
            var opens = body;
            var shut = new List<string>();

            body = await OpenedParts.WholeAsync(body, async from =>
            {
                var (answered, inside) = await AskedAsync(from);

                if (answered != 200)
                {
                    shut.Add(string.Create(CultureInfo.InvariantCulture, $"a part of it answers {answered} when it is opened: {from}"));
                }

                return answered == 200 ? inside : string.Empty;
            });

            var path = SiteCopy.PathOf(address);
            var page = new Drawn(address, IndexOf(address, index), FilterOf(address), status, body, timer.Elapsed, Newest(address));

            drawn[address] = page;
            order.Add(page);

            var (onPage, made) = await CheckAsync(page, drawn, statuses, away: false, sums, timed: false, figures, rules, older, onPaper, marketChecks);

            Found(onPage);
            assertions += made;

            if (status == 200)
            {
                Found(shut.Select(words => Finding(page, SiteSweepResult.Links, words)));
                Found(OpenedParts.Endless(body).Select(words => Finding(page, SiteSweepResult.Links, words)));
                Found(OpenedParts.Past(opens).Select(words => Finding(page, SiteSweepResult.Weight, words)));

                // The browser tab's title is read off the page as it opens, so one its first drawing names none of is the tool's alone.
                Found(Untitled(opens) is { } untitled ? [Finding(page, SiteSweepResult.Names, untitled)] : []);
                assertions += 3;
            }

            if (lastJobEnded is { } ended)
            {
                Found(Stale(page, ended) is { } stale ? [stale] : []);
                assertions++;
            }

            if (newestNight is { } night)
            {
                Found(NightBehind(page, night) is { } behind ? [behind] : []);
                assertions++;
            }

            // see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
            if (status == 200)
            {
                var stocksIndex = indexOf is not null && StockOf(address) is { } stock ? await indexOf(stock.Ticker, stock.On) : null;

                Found(IndexTold(page, stocksIndex) is { } told ? [Finding(page, SiteSweepResult.Bar, told)] : []);
                assertions++;

                // A strategy's one name, the one form of a date and a time, and the one form of a price, each read off the page.
                // see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
                // see: Every date and price on a page reads in one form, put there as the page is sent
                Found(WordsApart(page.Html).Select(one => Finding(page, one.Kind, one.Words)));
                Found(HeadingApart(page, menu) is { } apart ? [Finding(page, SiteSweepResult.Names, apart)] : []);
                Found(StatusApart(page.Html).Select(words => Finding(page, SiteSweepResult.Status, words)));
                assertions += 5;
            }

            // The light asked for as the list it opens is drawn, so the two are read over one state.
            // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
            if (status == 200 && address == RunPage)
            {
                var (lit, said) = await AskedAsync(SinglePageApp.LightRoute);

                OfTheBar(LightFault(body, lit, said) is { } apart ? [apart] : []);
                assertions++;
            }

            if (order.Count % 100 == 0)
            {
                say($"{order.Count} pages drawn, {queue.Count} waiting, {findings.Count} found");
            }

            if (status != 200 || !Followed(path))
            {
                continue;
            }

            foreach (var link in SiteCopy.LinksIn(body).Concat(mainPages is null ? OlderPicks(body) : []))
            {
                var linked = SiteCopy.PathOf(link);

                // see: The sweep of every page opens each of History's parts and none of the charts their findings link
                if (path == SinglePageApp.HistoryRoute && linked != path)
                {
                    continue;
                }

                // The months of winners open from the newest one alone: each month once kept is never worked again, and its own page is
                // one piece of code with the newest's.
                if (path == SinglePageApp.WinnersRoute && linked == path && address.Contains(SinglePageApp.WinnersMonthKey + "=", StringComparison.Ordinal))
                {
                    continue;
                }

                // Each view of an earlier night, Reached today's days, Home's and Plans' nights, the Run page's and the picker's,
                // from the 20th trading day before the newest: each night before it was swept on its own.
                if (DatedView(link) is { } dated && string.CompareOrdinal(dated, first) < 0)
                {
                    continue;
                }

                // A sort of the universe list draws the same rows in another order and is left out, as the copy leaves it.
                if (linked == SinglePageApp.UniverseRoute && link.Contains("sort=", StringComparison.Ordinal))
                {
                    continue;
                }

                if (mainPages is null)
                {
                    Enqueue(link, page.Index);
                }
                else if (FilterKeys(link) <= Combined && !waiting.Contains(link) && SinglePageApp.ServerRouteOf(link) is not null)
                {
                    leftOut.Add(link);
                }
            }
        }

        say($"{order.Count} pages drawn");

        var cold = order.Where(page => page.Status == 200 && page.Took > (drawnAgainPast ?? Limit)).ToArray();

        // Stopped at a safe point: the pages drawn are kept with what each was found to hold, and the counts held against other
        // pages and the presses, which read pages not drawn, are left for a sweep that draws them.
        if (stopped is not null)
        {
            Found(cold.Select(page => Finding(page, SiteSweepResult.Slow, string.Create(CultureInfo.InvariantCulture, $"it took {page.Took.TotalSeconds:0.0} seconds to answer as first drawn after the night, past the {Limit.TotalSeconds:0} allowed, and the sweep stopped before timing it again"))));

            var line = string.Create(CultureInfo.InvariantCulture, $"it stopped at a safe point, {order.Count} of {order.Count + queue.Count} pages found so far drawn, because {stopped}");

            findings.Add(new SiteSweepFinding(SiteSweepResult.Itself, string.Empty, string.Empty, SiteSweepResult.Links, line));
            say(line);

            return new Sweep(order, findings, assertions, stopped);
        }

        foreach (var page in order.Where(page => page.Status == 200))
        {
            var away = Counts(page.Html).Where(count => count.Away is not null).ToArray();

            if (mainPages is not null)
            {
                var held = away.Where(count => drawn.ContainsKey(SiteCopy.Canonical(WebUtility.HtmlDecode(count.Away!)))).ToArray();

                // Each was counted among the assertions made as its page was checked, and nothing was asserted of it.
                notHeld += away.Length - held.Length;
                assertions -= away.Length - held.Length;
                away = held;
            }

            Found(Away(page, away, drawn).Select(words => new SiteSweepFinding(NameOf(page.Address), page.Index, page.Filter, SiteSweepResult.Counts, words)));
            assertions += away.Length;
        }

        // see: A trade's link opens the page of the account that holds it, at that trade
        var (unopened, tradesOpened) = await TradesOpenedAsync(order, drawn, mainPages is null, AskedAsync);

        Found(unopened);
        assertions += tradesOpened;

        var (elsewhere, plansOpened) = await PlansOpenedAsync(order, drawn, mainPages is null, AskedAsync);

        Found(elsewhere);
        assertions += plansOpened;

        // Every record box held to its strategy's own page, once every page is drawn, so no order they are drawn in hides one.
        // see: A card draws its rule's record through the one piece its rule's page reads
        foreach (var page in order.Where(page => page.Status == 200 && DrawsRecord(page.Html)))
        {
            Found(RecordsAcross(page, drawn).Select(words => Finding(page, SiteSweepResult.Counts, words)));
            assertions++;
        }

        // No card says it has no record yet beside its record.
        foreach (var page in order.Where(page => page.Status == 200 && SaysNoRecord(page.Html)))
        {
            Found(NoRecordBesideOne(page.Html).Select(words => Finding(page, SiteSweepResult.Counts, words)));
            assertions++;
        }

        // One night's market called by one word on every page that names it.
        // see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
        var (wordsApart, nightsNamed) = MarketWordsApart(order.Where(page => page.Status == 200));

        Found(wordsApart.Select(one => Finding(one.Page, SiteSweepResult.States, one.Words)));
        assertions += nightsNamed;

        // The day each test on the page of everything running began, held to the test's own page once every page is drawn.
        // see: Everything running lists each test as what its rule does and what the test does instead
        foreach (var page in order.Where(page => page.Status == 200 && IsRunningPage(page.Html)))
        {
            Found(RunningDates(page.Html, drawn).Select(words => Finding(page, SiteSweepResult.States, words)));
            assertions++;
        }

        // Every page but the Run page held to draw no warning of the machine's, boxed or in the words of the Run page's list.
        // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
        var needing = drawn.TryGetValue(RunPage, out var run) ? NeedingALook(run.Html) : [];

        foreach (var page in order.Where(page => page.Status == 200 && !page.Address.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal)))
        {
            Found(MachineWarnings(page.Html, needing).Select(words => Finding(page, SiteSweepResult.Warned, words)));
            assertions++;
        }

        // Each page past the limit as first drawn after the night is timed again once nothing else runs, and held to the limit by
        // that time alone; its first time is kept beside it as information.
        // see: A page is held to 3 seconds as timed with nothing else running, its time first drawn after the night kept beside it
        if (cold.Length > 0)
        {
            var alone = quiet is null || await quiet();

            say(string.Create(CultureInfo.InvariantCulture, $"{cold.Length} pages past {Limit.TotalSeconds:0} seconds as first drawn, timed again {(alone ? Alone : NotAlone)}"));

            foreach (var page in cold)
            {
                var timer = Stopwatch.StartNew();
                int status;

                try
                {
                    (status, _) = await surface(SinglePageApp.ServerRouteOf(page.Address)!);
                }
                catch (Exception failed) when (failed is not OutOfMemoryException)
                {
                    status = 500;
                }

                Found([Timed(page, status == 200 ? timer.Elapsed : null, alone)]);
                assertions++;
            }
        }

        if (notHeld + leftOut.Count > 0)
        {
            var left = SiteSweepResult.Unchecked(notHeld, leftOut.Count);

            findings.Add(left);
            say(left.Kind + ": " + left.Words);
        }

        if (press is not null && presses is { Count: > 0 } asked)
        {
            var times = new List<(SitePress Press, TimeSpan Took)>();

            Found(await SitePresses.TimeAsync(asked, press, (one, took) => times.Add((one, took))));
            assertions += asked.Count * 2;
            say(string.Create(CultureInfo.InvariantCulture, $"{asked.Count} presses made, the slowest ") + string.Join(", ", times.OrderByDescending(one => one.Took).Take(3).Select(one => string.Create(CultureInfo.InvariantCulture, $"{one.Press.Words} in {one.Took.TotalSeconds:0.0} s"))));
        }

        if (skipped > 0)
        {
            findings.Add(new SiteSweepFinding(SiteSweepResult.Itself, string.Empty, string.Empty, SiteSweepResult.Links,
                string.Create(CultureInfo.InvariantCulture, $"it stopped at {Bound:N0} pages, so {skipped} more {(skipped == 1 ? "address was" : "addresses were")} not drawn")));
        }

        return new Sweep(order, findings, assertions);
    }

    static SiteSweepFinding Finding(Drawn page, string kind, string words) => new(NameOf(page.Address), page.Index, page.Filter, kind, words);

    public const string Alone = "with nothing else running";

    public const string NotAlone = "while another run still went on";

    // The longest the sweep waits for every other run to end before it times its slow pages again; past it, it times them
    // again at once and says another run still went on.
    public static readonly TimeSpan QuietWait = TimeSpan.FromHours(1);

    // How often the sweep looks whether the operator's surface still draws its pages again.
    public static readonly TimeSpan RedrawPoll = TimeSpan.FromSeconds(2);

    public const string RedrawPage = "the pages you open";

    // The sweep's wait, before it draws and times a page, for every redraw of the operator's surface to end, which stops at its
    // next page once the sweep is going, and the line saying when it ended, kept as information: none going as the sweep began,
    // one ended as the sweep looked, or one still going at the bound, after which the pages are timed while it draws.
    // see: The sweep times no page until every redraw of the operator's surface has ended, and states when that redraw ended
    public static async Task<SiteSweepFinding> RedrawWaitAsync(Func<bool> redraws, Func<DateTimeOffset> now, Func<TimeSpan, Task> delay, TimeZoneInfo zone)
    {
        var began = now();

        SiteSweepFinding Said(string words) => new(RedrawPage, string.Empty, string.Empty, SiteSweepResult.Drawn, words);

        if (!redraws())
        {
            return Said($"no redraw of the pages you open was going when the sweep began at {OffPeakScreen.StatedWithDay(began, zone)}, so none was going while it timed a page");
        }

        var until = began + QuietWait;

        while (redraws())
        {
            if (now() >= until)
            {
                return Said($"the pages you open were still being drawn again an hour after the sweep began at {OffPeakScreen.StatedWithDay(began, zone)}, so it timed every page while that went on");
            }

            await delay(RedrawPoll);
        }

        return Said($"the pages you open were being drawn again when the sweep began at {OffPeakScreen.StatedWithDay(began, zone)}; that redraw ended at {OffPeakScreen.StatedWithDay(now(), zone)}, and only then did the sweep time a page");
    }

    // Whether nothing runs over the data root but the sweep and the work after the night that started it.
    public static bool NothingElseRuns(IReadOnlyList<(string Verb, int Process)> held) =>
        held.All(one => one.Verb is Verb or EquityBrief.Core.Configuration.RunningWork.AfterNight);

    // A page past the limit as first drawn, held to the limit by its time drawn again, slow only where that time is past it too,
    // and its first time kept as information where it is not; a page that did not answer again stays slow by its first time.
    public static SiteSweepFinding Timed(Drawn page, TimeSpan? again, bool alone)
    {
        var first = string.Create(CultureInfo.InvariantCulture, $"{page.Took.TotalSeconds:0.0} seconds as first drawn after the night");
        var when = alone ? Alone : NotAlone;

        return again switch
        {
            null => Finding(page, SiteSweepResult.Slow, string.Create(CultureInfo.InvariantCulture, $"it took {first}, past the {Limit.TotalSeconds:0} allowed, and did not answer when drawn again")),
            { } took when took > Limit => Finding(page, SiteSweepResult.Slow, string.Create(CultureInfo.InvariantCulture, $"it took {took.TotalSeconds:0.0} seconds to answer {when}, past the {Limit.TotalSeconds:0} allowed, and {first}")),
            { } took => Finding(page, SiteSweepResult.Drawn, string.Create(CultureInfo.InvariantCulture, $"it took {first}, and {took.TotalSeconds:0.0} seconds {when}")),
        };
    }

    // How long before a night's usual start the sweep stops, and how long after it a night that has not taken its lock yet is
    // still read as due.
    public static readonly TimeSpan DueBefore = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan DueAfter = TimeSpan.FromMinutes(15);

    // Why the sweep stops before its next page, or none: a night holding its lock, which a night gives up before the work after
    // it writes anything and so before the sweep that work runs, or a weekday's night due to start, from ten minutes before the newest nights' usual start to fifteen after.
    // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
    public static Func<string?> StopFor(string dataRoot, IClock clock, TimeOnly? usual) => () =>
    {
        if (EquityBrief.Core.Configuration.NightLock.Holder(dataRoot) is { } night)
        {
            return $"the night {night} holds its lock";
        }

        return usual is { } start && Due(clock.UtcNow, start, clock.SessionZone)
            ? "the night is due to start at " + DateWords.Clock(EquityBrief.Core.Time.NightTime.On(clock.SessionDateAt(clock.UtcNow), start, clock.SessionZone))
            : null;
    };

    public static bool Due(DateTimeOffset now, TimeOnly usual, TimeZoneInfo zone)
    {
        var day = TimeZoneInfo.ConvertTime(now, zone).DayOfWeek;

        if (day is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            return false;
        }

        var minutes = ((TimeOnly.FromDateTime(now.UtcDateTime) - usual).TotalMinutes + (24 * 60)) % (24 * 60);
        var from = (24 * 60) - DueBefore.TotalMinutes;

        return minutes >= from || minutes < DueAfter.TotalMinutes;
    }

    // Each rule held on one page: its answer, its time, its counts, its states and its tokens.
    public static async Task<(IReadOnlyList<SiteSweepFinding> Found, int Made)> CheckAsync(Drawn page, IReadOnlyDictionary<string, Drawn> drawn, Func<string, Task<OrderStatusBook?>> statuses, bool away = true, Func<string, Task<Web.Marks.VerdictSumsView?>>? sums = null, bool timed = true, Func<IReadOnlyCollection<string>, Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>>>? figures = null, IReadOnlyList<RunningRule>? rules = null, OlderRule? older = null, RunningHeld? onPaper = null, Func<string, DateOnly, Task<StoredMarketChecks?>>? marketChecks = null)
    {
        var found = new List<SiteSweepFinding>();
        var made = 2;

        void Say(string kind, string words) => found.Add(new SiteSweepFinding(NameOf(page.Address), page.Index, page.Filter, kind, words));

        if (page.Status != 200)
        {
            Say(SiteSweepResult.Links, string.Create(CultureInfo.InvariantCulture, $"it answered {page.Status}, not 200"));

            return (found, made);
        }

        if (timed && page.Took > Limit)
        {
            Say(SiteSweepResult.Slow, string.Create(CultureInfo.InvariantCulture, $"it took {page.Took.TotalSeconds:0.0} seconds to answer, past the {Limit.TotalSeconds:0} allowed"));
        }

        foreach (var (kind, words) in Counted(page.Html, page.Address, drawn, away))
        {
            Say(kind, words);
        }

        made += CountMarks(page.Html);

        foreach (var row in NotAddingUp(page.Html).Concat(OutlookAdds(page.Html)))
        {
            Say(SiteSweepResult.Money, row);
        }

        made++;

        // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
        foreach (var share in OfCostFaults(page.Html).Concat(OfCostDrawn(page.Html)).Concat(OfCostAcross(page, drawn)))
        {
            Say(SiteSweepResult.TradeMoney, share);
        }

        made++;

        foreach (var token in Leftovers(page.Html))
        {
            Say(KindOf(token), token);
        }

        made++;

        // see: Every mark of a chart is filled by a rule its palette reaches, and the sweep fails a mark the browser fills black
        foreach (var mark in Web.Marks.Unpainted.Of(page.Html))
        {
            Say(SiteSweepResult.Colours, mark);
        }

        made++;

        foreach (var exit in DayExits(page.Html))
        {
            Say(SiteSweepResult.States, exit);
        }

        made++;

        foreach (var exit in BookExits(page.Html))
        {
            Say(SiteSweepResult.States, exit);
        }

        made++;

        // see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
        if (IsSharedPage(page.Html))
        {
            foreach (var row in SharedAdds(page.Html).Concat(SharedAcross(page, drawn)))
            {
                Say(SiteSweepResult.Money, row);
            }

            made += SharedAssertions;
        }

        // see: The AI stock picker's trades page opens on what its account made, and every figure beneath adds up to it
        if (IsPickerTradesPage(page.Html))
        {
            foreach (var row in PickerAdds(page.Html).Concat(PickerAcross(page, drawn)))
            {
                Say(SiteSweepResult.Money, row);
            }

            made += PickerAssertions;
        }

        // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
        if (IsOlderPage(page.Html))
        {
            foreach (var words in OlderAdds(page.Html))
            {
                Say(SiteSweepResult.Money, words);
            }

            made += OlderAssertions;
        }
        else if (older is not null)
        {
            foreach (var words in OlderElsewhere(page.Address, page.Html, older))
            {
                Say(SiteSweepResult.States, words);
            }

            made++;
        }

        // see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
        if (IsYourTradesPage(page.Html))
        {
            foreach (var words in YourTradesAdd(page.Html))
            {
                Say(SiteSweepResult.Money, words);
            }

            made += YourTradesAssertions;
        }

        // see: Everything running lists each test as what its rule does and what the test does instead
        if (onPaper is not null && IsRunningPage(page.Html))
        {
            foreach (var words in RunningCounts(page.Html, onPaper))
            {
                Say(SiteSweepResult.Counts, words);
            }


            foreach (var words in RunningStatements(page.Html, onPaper).Distinct(StringComparer.Ordinal))
            {
                Say(SiteSweepResult.States, words);
            }

            foreach (var words in RunningPasts(page.Html, onPaper))
            {
                Say(SiteSweepResult.Counts, words);
            }

            made += RunningAssertions + RunningStatementAssertions + RunningPastAssertions;
        }

        // see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
        if (marketChecks is not null && DrawsTheMarketBox(page.Html) && NightOfThePage(page.Html) is { } boxed && Universes.Offered.FirstOrDefault(one => one.Name == page.Index) is { } checkedOn
            && await marketChecks(checkedOn.Code, boxed) is { } readThatNight)
        {
            foreach (var words in MarketBoxFaults(page.Html, readThatNight))
            {
                Say(SiteSweepResult.States, words);
            }

            made += MarketBoxAssertions;
        }

        // see: A month's winner that was missed has one reason of six and the months run from January 2019
        if (IsWinnersPage(page.Html))
        {
            foreach (var words in WinnersFaults(page.Html))
            {
                Say(SiteSweepResult.Counts, words);
            }

            made += WinnersAssertions;
        }

        if (IsRulePage(page.Html) && Universes.Offered.FirstOrDefault(one => one.Name == page.Index) is { } ruled)
        {
            foreach (var (kind, words) in SumsFaults(page.Html, sums is null ? null : await sums(ruled.Code)))
            {
                Say(kind, words);
            }

            made += SumsAssertions;
        }

        if (IsPickerTradesPage(page.Html) && Universes.Offered.FirstOrDefault(one => one.Name == page.Index) is { } picked)
        {
            foreach (var (kind, words) in PickerSumsFaults(page.Html, sums is null ? null : await sums(picked.Code)))
            {
                Say(kind, words);
            }

            made += PickerSumsAssertions;
        }

        if (IsLoopSumsPage(page.Html) && Universes.Offered.FirstOrDefault(one => one.Name == page.Index) is { } looped)
        {
            foreach (var (kind, words) in LoopSumsFaults(page.Html, sums is null ? null : await sums(looped.Code)))
            {
                Say(kind, words);
            }

            made += LoopSumsAssertions;
        }

        if (IsWorthPage(page.Html))
        {
            foreach (var words in WorthAdds(page.Html).Concat(WorthAcross(page, drawn)))
            {
                Say(SiteSweepResult.Money, words);
            }

            made += WorthAssertions;
        }

        if (figures is not null && NamesStoredRows(page.Html))
        {
            foreach (var (kind, words) in StoredFigureFaults(page.Html, await figures([.. StoredFigures.Read(page.Html).Select(one => one.Row).Distinct(StringComparer.Ordinal)])))
            {
                Say(kind, words);
            }

            made += StoredFigureAssertions;
        }

        // A page of the newest night states each strategy's buying and selling as the settings it runs with now state them.
        // see: A page states the settings its strategy runs with, and a check reads each beside its rule
        if (rules is { Count: > 0 } && page.Newest && StatesARule(page.Html))
        {
            foreach (var words in RuleSettingFaults(page.Html, page.Index, rules).Distinct(StringComparer.Ordinal))
            {
                Say(SiteSweepResult.States, words);
            }

            made++;
        }

        foreach (var words in OldResultFaults(page.Address, page.Html).Concat(FundNameFaults(page.Html)))
        {
            Say(SiteSweepResult.States, words);
        }

        made += OldResultAssertions + FundNameAssertions;

        // A stock's chart page held to the record of every plan's state on all three indices: each plan inside its window drawn
        // with the record's state and words, and no line saying it has none where the record holds one.
        // see: Every plan's state is stored by the night, and every page reads it from that record alone
        if (page.Newest && ChartTicker(page.Address) is { } charted)
        {
            var recorded = new List<OrderStatusBook>();

            foreach (var each in Universes.Offered)
            {
                if (await statuses(each.Code) is { } own)
                {
                    recorded.Add(own);
                }
            }

            if (recorded.Count > 0)
            {
                var kept = new OrderStatusBook(recorded[0].Day, recorded.All(one => one.Recorded), [.. recorded.SelectMany(one => one.States)]) { Shared = [.. recorded.SelectMany(one => one.Shared)] };

                foreach (var line in PlansDrawn(charted, page.Html, kept))
                {
                    Say(SiteSweepResult.States, line);
                }

                made++;
            }
        }

        if (page.Newest && Universes.Offered.FirstOrDefault(one => one.Name == page.Index) is { } index && (StateMark().IsMatch(page.Html) || ExitsMark().IsMatch(page.Html) || SellingMark().IsMatch(page.Html) || ChangesCardOf.IsMatch(page.Html)) && await statuses(index.Code) is { } book)
        {
            // A stock's one page, at either of its addresses, draws its plans and trades in every account on every index, whichever index it was opened
            // under, so each is held to the read of its own index's accounts; each account's name carries its index.
            // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
            if (page.Address.StartsWith(SinglePageApp.ChartRoute, StringComparison.Ordinal) || page.Address.StartsWith(SinglePageApp.NameRoute, StringComparison.Ordinal))
            {
                var books = new List<OrderStatusBook>();

                foreach (var each in Universes.Offered)
                {
                    if (await statuses(each.Code) is { } own)
                    {
                        books.Add(own);
                    }
                }

                book = new OrderStatusBook(book.Day, books.All(one => one.Recorded), [.. books.SelectMany(one => one.States)]) { Shared = [.. books.SelectMany(one => one.Shared)] };
            }

            // What is coming up and what changed draw no order of the shared account's, so each is held to every other account's.
            var every = book.WithTheShared();

            foreach (var line in PicksProof.States(index.Code, [(NameOf(page.Address), page.Html)], every))
            {
                Say(SiteSweepResult.States, line.Words);
            }

            foreach (var unsized in Unsized(page.Html, every))
            {
                Say(SiteSweepResult.Money, unsized);
            }

            foreach (var exit in ComingHeld(page.Html, book).Concat(Exits(page.Html, every)).Concat(HalvesUnsaid(page.Html, every)).Concat(SellingNotHeld(page.Html, every)).Concat(TradeFacts(page.Html, every)).Concat(ChangesDrawn(page.Html, book)))
            {
                Say(SiteSweepResult.States, exit);
            }

            made += 7;
        }

        return (found, made);
    }

    // The counts a page draws, held to the rows it draws under each: a count marks what it counts with data-count-of and its
    // figure with data-count, and where the rows of one page of them are drawn here, how many with data-count-shown; each row
    // it counts marks the same name with data-row-of, and a line saying there are none marks it with data-none-of. A count
    // whose rows are drawn at its link marks itself data-count-away, and the page it links must draw the same count. A figure
    // drawn in a count's place with no mark is named, so no count goes unheld.
    // A count whose rows its link opens, held to the count the page it opens draws: the same figure, no line saying none under a
    // figure above nought, and a count, a line saying none or the rows themselves drawn there at all, as many rows as it counts.
    static string? AwayWords(CountMark count, IReadOnlyDictionary<string, Drawn> drawn)
    {
        if (count.Away is not { } link || !drawn.TryGetValue(SiteCopy.Canonical(WebUtility.HtmlDecode(link)), out var there))
        {
            return count is { Away: { } unread, At: true } ? $"\"{count.Words}\" counts {count.Figure}, and the sweep drew no page at {unread} to hold it to" : null;
        }

        if (there.Status != 200)
        {
            return null;
        }

        var stated = Counts(there.Html).FirstOrDefault(other => other.Of == count.Of && other.Away is null && !other.Same);
        var saysNone = VisibleNones(there.Html).Contains(count.Of);

        return stated is not null && stated.Figure != count.Figure ? $"\"{count.Words}\" counts {count.Figure}, and the page it opens counts {stated.Figure}"
            : stated is null && count.Figure > 0 && saysNone ? $"\"{count.Words}\" counts {count.Figure}, and the page it opens says there are none"
            : stated is not null || saysNone ? null
            : Rows(there.Html).GetValueOrDefault(count.Of)?.Count is { } rows ? (rows == count.Figure ? null : $"\"{count.Words}\" counts {count.Figure}, and the page it opens draws {rows} {(rows == 1 ? "row" : "rows")} of it")
            : $"\"{count.Words}\" counts {count.Figure}, and the page it opens draws no count of it and no line saying none";
    }

    static IEnumerable<string> Away(Drawn page, IEnumerable<CountMark> counts, IReadOnlyDictionary<string, Drawn> drawn) =>
        counts.Select(count => AwayWords(count, drawn)).OfType<string>();

    public static IEnumerable<(string Kind, string Words)> Counted(string html, string address, IReadOnlyDictionary<string, Drawn> drawn, bool away = true)
    {
        var counts = Counts(html);
        var rows = Rows(html);
        var nones = VisibleNones(html);

        foreach (var count in counts)
        {
            var under = rows.GetValueOrDefault(count.Of);
            var drawnRows = under?.Count ?? 0;

            if (count.Away is not null)
            {
                if (away && AwayWords(count, drawn) is { } words)
                {
                    yield return (SiteSweepResult.Counts, words);
                }

                continue;
            }

            // A figure stated again beside its list, in a header or a tile, is the list's own count; a nought needs no list.
            if (count.Same)
            {
                var own = counts.FirstOrDefault(other => other.Of == count.Of && other.Away is null && !other.Same);

                if ((own?.Figure ?? drawnRows) != count.Figure)
                {
                    yield return (SiteSweepResult.Counts, own is null
                        ? $"\"{count.Words}\" counts {count.Figure}, and the page draws no list of them"
                        : $"\"{count.Words}\" counts {count.Figure}, and its list counts {own.Figure}");
                }

                continue;
            }

            var expected = count.Shown ?? count.Figure;

            // A list a filter empties says so, "Showing 0 of 137", and is held to the nought it shows.
            if (expected > 0 && drawnRows == 0 && nones.Contains(count.Of))
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" counts {count.Figure} over a line saying there are none");
            }
            else if (expected > 0 && drawnRows == 0)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" counts {count.Figure} over an empty table");
            }
            else if (drawnRows != expected)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" counts {expected}{(count.Shown is null ? string.Empty : " on this page")}, and {drawnRows} {(drawnRows == 1 ? "row is" : "rows are")} drawn under it");
            }

            if (count.Shown is { } shown && shown > count.Figure)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" shows {shown} of {count.Figure}");
            }

            if (under is not null && under.GroupBy(key => key, StringComparer.Ordinal).Where(group => group.Key.Length > 0 && group.Count() > 1).Select(group => group.Key).FirstOrDefault() is { } twice)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" draws {twice} twice");
            }
        }

        foreach (var none in nones.Where(rows.ContainsKey))
        {
            yield return (SiteSweepResult.Counts, $"a line saying there are none sits over {rows[none].Count} {(rows[none].Count == 1 ? "row" : "rows")} of {none}");
        }

        foreach (var unheld in Unmarked(html).Concat(Accounted(address) ? UnmarkedTrades(html) : []))
        {
            yield return (SiteSweepResult.Counts, $"\"{unheld}\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts");
        }
    }

    // The names of the lines a page draws saying there are none, those it draws hidden left out.
    static HashSet<string> VisibleNones(string html) =>
        NoneMarks().Matches(html)
            .Where(match => !Regex.IsMatch(match.Groups["attrs"].Value, "\\shidden(?:[\\s=]|$)", RegexOptions.CultureInvariant))
            .Select(match => WebUtility.HtmlDecode(match.Groups["of"].Value))
            .ToHashSet(StringComparer.Ordinal);

    // A count as a page marks it: what it counts, its figure, how many of them this page shows where it shows one page of them,
    // the link it opens, or the address it names, where its rows are drawn there, its words, and whether it states again the
    // count of a list its own page draws.
    public sealed record CountMark(string Of, int Figure, int? Shown, string? Away, string Words)
    {
        public bool Same { get; init; }

        public bool At { get; init; }
    }

    public static IReadOnlyList<CountMark> Counts(string html) =>
    [
        .. CountElement().Matches(html).Select(match =>
        {
            var attributes = match.Groups["attrs"].Value;
            var of = Attribute(attributes, "data-count-of") ?? string.Empty;
            var figure = int.TryParse(Attribute(attributes, "data-count"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var counted) ? counted : -1;
            int? shown = int.TryParse(Attribute(attributes, "data-count-shown"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var some) ? some : null;
            var at = Attribute(attributes, "data-count-at");
            var away = at ?? (attributes.Contains("data-count-away", StringComparison.Ordinal) ? Attribute(attributes, "href") : null);

            return new CountMark(of, figure, shown, away, Plain(match.Groups["text"].Value)) { Same = attributes.Contains("data-count-same", StringComparison.Ordinal), At = at is not null };
        }),
    ];

    // The rows of each name a page draws, a row counted under each name it carries, by the key each row carries.
    static Dictionary<string, List<string>> Rows(string html)
    {
        var rows = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (Match match in RowMark().Matches(html))
        {
            var row = Attribute(match.Groups["attrs"].Value, "data-row-key") ?? string.Empty;

            foreach (var of in WebUtility.HtmlDecode(match.Groups["of"].Value).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!rows.TryGetValue(of, out var list))
                {
                    rows[of] = list = [];
                }

                list.Add(row);
            }
        }

        return rows;
    }

    static int CountMarks(string html) => CountElement().Count(html);

    // A figure drawn as a count with no mark: a tab's or a chip's figure after a middle dot or in brackets, a badge, and "N of M".
    static IEnumerable<string> Unmarked(string html)
    {
        foreach (Match match in TabOrChip().Matches(html))
        {
            if (!match.Groups["attrs"].Value.Contains("data-count-of", StringComparison.Ordinal) && Plain(match.Groups["text"].Value) is var text && CountWords().IsMatch(text))
            {
                yield return text;
            }
        }

        foreach (Match match in OfWords().Matches(Visible(CountElement().Replace(html, " "))))
        {
            yield return match.Value;
        }
    }

    // The pages that count an account's trades and orders, where every such count is held to its rows: paper trading's accounts, its
    // closed trades and its rules, the AI stock picker's page and its trades.
    static bool Accounted(string address) =>
        SiteCopy.PathOf(address) is var path
        && (path is SinglePageApp.PaperAccountsRoute or SinglePageApp.PaperClosedRoute or SinglePageApp.PickerTabRoute or SinglePageApp.PickerTradesRoute || path.StartsWith(SinglePageApp.PaperRuleRoute, StringComparison.Ordinal));

    // Every count of open, waiting or closed trades drawn with no mark naming its rows; a figure its page says is the record's and
    // not a list's, the trades a verdict needs or the picks measured on their own, carries its own mark.
    // see: Every count of an account's trades is held to the rows it counts, and every open trade and waiting order to its shares and money
    static IEnumerable<string> UnmarkedTrades(string html) =>
        TradesCounted().Matches(Visible(RecordCount().Replace(CountElement().Replace(html, " "), " "))).Select(match => match.Value.Trim());

    // Every open trade and waiting order a page draws a row or a card of with no shares, with shares other than its account's, or
    // with no money beside them. A one-line link to its plan, whose page states them, and a past day's event are neither.
    // see: Every count of an account's trades is held to the rows it counts, and every open trade and waiting order to its shares and money
    public static IEnumerable<string> Unsized(string html, OrderStatusBook book)
    {
        var states = book.States.ToLookup(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal);

        foreach (Match match in StatedElement().Matches(html))
        {
            if (match.Groups["tag"].Value == "a" || match.Groups["attrs"].Value.Contains("data-event", StringComparison.Ordinal) || match.Groups["attrs"].Value.Contains(SinglePageApp.NamesOnly, StringComparison.Ordinal))
            {
                continue;
            }

            var key = WebUtility.HtmlDecode(match.Groups["key"].Value);
            var named = key.Split('|') is { Length: 3 } parts ? parts[1] + " of " + parts[2] + ", " + parts[0] : key;
            var body = match.Groups["body"].Value;
            var what = match.Groups["state"].Value == OrderStatus.Bought ? "open trade" : "waiting order";
            var drawn = SharesCell().Match(body) is { Success: true } cell ? cell.Groups["shares"].Value
                : SharesWords().Match(Plain(body)) is { Success: true } words ? words.Groups["shares"].Value
                : null;

            if (drawn is null)
            {
                yield return $"the {what} {named} is drawn with no shares";
            }
            else if (states[key].Select(state => state.Shares).FirstOrDefault() is { } own && own.ToString("#,0", CultureInfo.InvariantCulture) != drawn)
            {
                yield return $"the {what} {named} is drawn with {drawn} shares, and its account holds {own:#,0}";
            }
            else if (!MoneyFigure().IsMatch(Plain(body)))
            {
                yield return $"the {what} {named} is drawn with no money beside its shares";
            }
        }
    }

    // Every stop and take-profit a page states of a trade its account holds, held to the exits the account's walk sells it by,
    // and every page stating an exit as an order that fills during the day, which no account uses.
    // see: The sweep holds every stop and take-profit a page states of a trade to the exits its account's walk sells it by
    public static IEnumerable<string> Exits(string html, OrderStatusBook book)
    {
        var states = book.States.ToLookup(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal);

        foreach (Match match in ExitsMark().Matches(html))
        {
            var key = WebUtility.HtmlDecode(match.Groups["key"].Value);

            if (states[key].FirstOrDefault(state => state.BoughtOn is not null) is not { } own)
            {
                continue;
            }

            var named = key.Split('|') is { Length: 3 } parts ? parts[1] + " of " + parts[2] + ", " + parts[0] : key;

            foreach (var (exit, drawn, walked) in new[] { ("stop", match.Groups["stop"].Value, own.Stop), ("take-profit", match.Groups["take"].Value, own.TakeProfit) })
            {
                var sells = SinglePageApp.ExitFigure(walked);

                if (drawn != sells)
                {
                    yield return $"the open trade {named} is drawn with its {exit} at {Dollars(drawn)}, and its account sells it by {Dollars(sells)}";
                }
            }
        }
    }

    // Every trade a page states the exits of whose half or parts its account has sold with no price left to take profit at, drawn
    // with no word in its take-profit's place of what sold and that no price sells the rest.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    public static IEnumerable<string> HalvesUnsaid(string html, OrderStatusBook book)
    {
        var states = book.States.ToLookup(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal);

        foreach (Match match in StatedElement().Matches(html))
        {
            var key = WebUtility.HtmlDecode(match.Groups["key"].Value);

            if (match.Value.Contains("data-exits-of", StringComparison.Ordinal)
                && states[key].FirstOrDefault(state => state.Kind == OrderStatus.Bought) is { TakeProfit: null } own
                && OrderStatuses.HalfTaken(own.Words) is { } half
                && !Plain(match.Groups["body"].Value).Contains(half, StringComparison.OrdinalIgnoreCase))
            {
                yield return $"the open trade {(key.Split('|') is { Length: 3 } parts ? parts[1] + " of " + parts[2] + ", " + parts[0] : key)} is drawn without saying in its take-profit's place that it is {half}";
            }
        }
    }

    // Every stock a page names as selling at the next open, held to the account's own trade of it: one its account bought and
    // still holds, and never an order waiting for its price, a trade sold already or one no account holds.
    // see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
    public static IEnumerable<string> SellingNotHeld(string html, OrderStatusBook book)
    {
        var states = book.States.ToLookup(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal);

        foreach (Match match in SellingMark().Matches(html))
        {
            var key = WebUtility.HtmlDecode(match.Groups["key"].Value);
            var kind = states[key].Select(state => state.Kind).FirstOrDefault();

            // An account the night recorded no states for holds the trade as far as any page can say.
            if (kind is not (OrderStatus.Bought or OrderStatus.NotRecorded) && (kind is not null || book.Recorded))
            {
                yield return $"{(key.Split('|') is { Length: 3 } parts ? parts[1] + " of " + parts[2] + ", " + parts[0] : key)} is named as selling at the next open, and {(kind is null ? "no account holds it" : "its account says " + OrderStatuses.Label(kind).ToLowerInvariant())}";
            }
        }
    }

    // A price a finding states, with its thousands comma as a page draws one and every decimal the account holds.
    static string Dollars(string figure) =>
        figure == "none" ? "none"
        : decimal.TryParse(figure, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) ? "$" + price.ToString("#,0.00##", CultureInfo.InvariantCulture)
        : "$" + figure;

    public static IEnumerable<string> DayExits(string html)
    {
        var text = Visible(Quoted().Replace(html, " "));

        foreach (var phrase in DuringTheDay)
        {
            if (text.Contains(phrase, StringComparison.OrdinalIgnoreCase))
            {
                yield return $"the page states an exit as an order that fills during the day: \"{phrase}\", where every account sells only on a close past it";
            }
        }
    }

    // The words that state an exit as an order resting at its price through the day.
    public static IReadOnlyList<string> DuringTheDay { get; } =
    [
        "as sell orders",
        "would have filled at that price",
        "a sell order at that price would have filled",
        "set these exits",
        "put in the stop",
    ];

    // The words a page draws that no page should: "not sized" on an order, a plus or minus doubled, NaN, undefined, null, a
    // dollar sign with no figure, a dollar figure of four digits or more without its thousands comma and a code of twelve or
    // more hexadecimal characters outside a field that copies it. The words of a link out
    // of the app are a publisher's own title, "If You Invested $1000 in MasterCard a Decade Ago", and are left out.
    public static IEnumerable<string> Leftovers(string html)
    {
        var own = Quoted().Replace(Titles().Replace(html, " "), " ");
        var text = Visible(own);

        foreach (var (pattern, said) in TokenRules)
        {
            if (pattern.Match(text) is { Success: true } match)
            {
                yield return $"it draws \"{Around(text, match)}\": {said}";
            }
        }

        // A commit's or a fingerprint's code in the page's words or beneath the pointer, outside a field that copies it.
        // see: No page draws a code of twelve or more hexadecimal characters outside a field that copies it, and the sweep fails one that does
        var outside = Web.Marks.CopyFields.Without(own);
        var worded = Visible(outside) + " " + string.Join(" ", Pointed().Matches(Hidden().Replace(outside, " ")).Select(one => WebUtility.HtmlDecode(one.Groups["title"].Value)));

        if (Code().Match(worded) is { Success: true } code)
        {
            yield return $"it draws \"{Around(worded, code)}\": a code outside a field that copies it";
        }
    }

    // Each statement row a page marks as not adding up, by its name and what it says of the miss.
    // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
    public static IEnumerable<string> NotAddingUp(string html)
    {
        foreach (Match row in StatementMiss.Matches(html))
        {
            yield return $"its statement row \"{WebUtility.HtmlDecode(row.Groups["named"].Value)}\": {Plain(row.Groups["said"].Value)}";
        }
    }

    static readonly Regex StatementMiss = new("<tr data-statement=\"(?<named>[^\"]*)\" data-adds=\"no\"[^>]*>.*?<span class=\"adds-miss\">(?<said>.*?)</span>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    // Which heading a leftover's finding stands under: a figure's wrong sign under its own, every other under the code's names.
    public static string KindOf(string leftover) =>
        leftover.EndsWith(SignDoubled, StringComparison.Ordinal) || leftover.EndsWith(SignedNought, StringComparison.Ordinal) ? SiteSweepResult.Signs : SiteSweepResult.Tokens;

    const string SignDoubled = "a sign doubled";

    const string SignedNought = "a nought with a loss's sign";

    static readonly (Regex Pattern, string Said)[] TokenRules =
    [
        (new Regex(@"\bnot sized\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "an order left not sized"),
        (new Regex(@"-\+|\+-", RegexOptions.CultureInvariant), SignDoubled),
        (new Regex(@"\bNaN\b", RegexOptions.CultureInvariant), "a figure that is not a number"),
        // A value standing where a figure or a word should, and not the word in a sentence, "still undefined" in a report or
        // "the within-night null's" percentile on the Loop page.
        (new Regex(@"(?<![A-Za-z][A-Za-z'’-]*\s)\bundefined\b(?!['’]s)", RegexOptions.CultureInvariant), "a script's undefined"),
        (new Regex(@"(?<![A-Za-z][A-Za-z'’-]*\s)\bnull\b(?!['’]s)", RegexOptions.CultureInvariant), "a value never filled in"),
        (new Regex(@"\$(?![\d(]|\s*\d)", RegexOptions.CultureInvariant), "a dollar sign with no figure"),
        (new Regex(@"\$\d{4,}(?![\d,])", RegexOptions.CultureInvariant), "a dollar figure without its thousands comma"),
        // see: A signed figure that rounds to nought is written with no sign and the sweep fails a page drawing a signed nought in dollars
        (new Regex(@"(?<![\w.,])[-−]\$?0(?:\.0+)?(?:%|(?<=\$0(?:\.0+)?)(?![\d.,]*\d))", RegexOptions.CultureInvariant), SignedNought),
        // A name the code keeps a setting or a reading under, its words joined by underscores, and not a piece of an address.
        // see: A page names every setting and reading in plain words, and the sweep fails a page drawing a name joined by underscores
        (new Regex(@"(?<![\w.\-/@=?&])[a-z][a-z0-9]*(?:_[a-z0-9]+)+(?![\w/@\-=]|\.[a-z])", RegexOptions.CultureInvariant), "a name the code keeps, not a word"),
        // An address, a key with its value or a route's blank drawn as text, where a page names a view or a page in its words.
        // see: The Run page names each page and view the sweep found in plain words, and the sweep fails a page drawing an address or a key with its value
        (new Regex(@"#/", RegexOptions.CultureInvariant), "an address, not the page's name"),
        (new Regex(@"(?<![\w.\-/@=?&])[a-z][a-z0-9-]*=[A-Za-z0-9][\w-]*", RegexOptions.CultureInvariant), "a key and its value from an address, not words"),
        (new Regex(@"\{[a-z][A-Za-z0-9]*\??(?::[a-z]+)?\}", RegexOptions.CultureInvariant), "a route's blank, not the page's name"),
        // A range from a figure to itself, and a figure said to have risen or fallen from what it is.
        (new Regex(@"\b(?:between|from) (?<end>-?(?:\$[\d,]+(?:\.\d+)?|[\d,]+(?:\.\d+)?%)) (?:and|to) \k<end>(?![\d%]|[.,]\d)|(?<![\d.,\-−])(?<now>[-−]?\d+\.\d+%?)(?: times)?(?: [a-z ]{0,40})?, (?:up|down) from (?:a year ago's )?\k<now>(?![\d%]|\.\d)", RegexOptions.CultureInvariant), FigureBesideItself),
    ];

    const string FigureBesideItself = "a figure set beside itself";

    // The text a reader sees: no style, no script, no tag, entities read.
    public static string Visible(string html) =>
        WebUtility.HtmlDecode(Spaces().Replace(Tags().Replace(Hidden().Replace(html, " "), " "), " "));

    // A fragment's words alone: no tag, entities read, every run of spaces one.
    internal static string Plain(string fragment) => WebUtility.HtmlDecode(Spaces().Replace(Tags().Replace(fragment, " "), " ")).Trim();

    static string Around(string text, Match match)
    {
        var from = Math.Max(0, match.Index - 30);
        var to = Math.Min(text.Length, match.Index + match.Length + 30);

        return text[from..to].Trim();
    }

    static string? Attribute(string attributes, string name) =>
        Regex.Match(attributes, "\\b" + Regex.Escape(name) + "=\"(?<value>[^\"]*)\"", RegexOptions.CultureInvariant) is { Success: true } found
            ? WebUtility.HtmlDecode(found.Groups["value"].Value)
            : null;

    public static string OnIndex(string screen, UniverseChoice index) =>
        SiteCopy.Canonical(index == Universes.Large ? screen : screen + (screen.Contains('?', StringComparison.Ordinal) ? "&" : "?") + Universes.Query + "=" + index.Word);

    static string IndexOf(string address, string fallback) =>
        Regex.Match(address, Universes.Query + "=(?<word>[0-9]+)", RegexOptions.CultureInvariant) is { Success: true } found
            ? Universes.Of(found.Groups["word"].Value).Name
            : fallback.Length > 0 || !Followed(SiteCopy.PathOf(address)) ? fallback : Universes.Large.Name;

    // The filter, tab, account, version or page a view was drawn under, every key of its address but the index.
    static string FilterOf(string address)
    {
        var cut = address.IndexOf('?', StringComparison.Ordinal);

        return cut < 0
            ? string.Empty
            : string.Join(", ", address[(cut + 1)..].Split('&').Where(pair => !pair.StartsWith(Universes.Query + "=", StringComparison.Ordinal)).Select(Uri.UnescapeDataString));
    }

    // The night a view of an earlier night names, in its path or its query, and none for a view of the newest.
    static string? DatedView(string address)
    {
        if (Newest(address) && !(address.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal) && NightIn().IsMatch(address)))
        {
            return null;
        }

        var keyed = FilterOf(address).Split(", ").FirstOrDefault(pair => NightIn().IsMatch(pair));

        return keyed is not null ? NightIn().Match(keyed).Value : NightIn().Match(SiteCopy.PathOf(address)) is { Success: true } found ? found.Value : null;
    }

    [GeneratedRegex("\\d{4}-\\d{2}-\\d{2}", RegexOptions.CultureInvariant)]
    private static partial Regex NightIn();

    // Whether a view is of the newest night, whose states the one read answers: no earlier night's Home, Plans or Reached today.
    static bool Newest(string address) =>
        !address.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal)
        && !address.StartsWith(SinglePageApp.NightRoute, StringComparison.Ordinal)
        && !address.Contains(SinglePageApp.ReachedDayKey + "=", StringComparison.Ordinal)
        && !address.Contains(JudgeTradesLink.NightKey + "=", StringComparison.Ordinal);

    // A page's name as the findings say it: the screen's own name, an old address by the page it opens, with the address after it.
    public static string NameOf(string address)
    {
        var path = SiteCopy.PathOf(SinglePageApp.Opened(address));
        var name = path switch
        {
            SinglePageApp.HomeRoute => "Home",
            SinglePageApp.TonightRoute => "Plans",
            SinglePageApp.ReachedRoute => "Reached today",
            SinglePageApp.PaperOrdersRoute => "Paper trading's orders",
            SinglePageApp.PaperChangedRoute => "Paper trading's what changed since yesterday",
            SinglePageApp.PickerChangedRoute => "The AI stock picker's what changed since yesterday",
            SinglePageApp.PaperAccountsRoute => "Paper trading's accounts",
            SinglePageApp.SharedRoute => "Paper trading's shared account",
            SinglePageApp.RunningRoute => "Paper trading's everything running",
            SinglePageApp.OlderRoute => "Paper trading's older versions",
            SinglePageApp.PaperClosedRoute => "Paper trading's closed trades",
            SinglePageApp.PaperMineRoute => "Paper trading's your trades",
            SinglePageApp.WorthRoute => SinglePageApp.WorthEntry,
            _ when path.StartsWith(SinglePageApp.ReplayRoute, StringComparison.Ordinal) => "A finished trade's replay",
            _ when path.StartsWith(SinglePageApp.PaperRuleRoute, StringComparison.Ordinal) => "Paper trading, a rule",
            SinglePageApp.ResearchedRoute => "Researched",
            SinglePageApp.UniverseRoute => "Universe",
            SinglePageApp.PickerTabRoute => "The AI stock picker",
            SinglePageApp.PickerTradesRoute => "The AI stock picker's trades",
            SinglePageApp.PickerNightsRoute => "The AI stock picker's nights",
            SinglePageApp.PickerLearnsRoute => "What the AI stock picker learns",
            SinglePageApp.QueueRoute => "Queue",
            SinglePageApp.WatchRoute => "Watch list",
            SinglePageApp.HistoryRoute => "History",
            SinglePageApp.WinnersRoute => SinglePageApp.WinnersEntry,
            SinglePageApp.LedgerRoute => "Ledger",
            SinglePageApp.LoopRoute => "Loop",
            SinglePageApp.ReviewRoute => "The review",
            SinglePageApp.CaseRoute => "The case",
            SinglePageApp.MarkingRoute => "Marking",
            _ when path.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal) => "Run",
            _ when path.StartsWith(Web.Marks.MarkRenderer.PlanRoute, StringComparison.Ordinal) => "A plan",
            _ when path.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal) => "An earlier night's Home",
            _ when path.StartsWith(SinglePageApp.NightRoute, StringComparison.Ordinal) => "An earlier night's Plans",
            _ when path.StartsWith(SinglePageApp.ChartRoute, StringComparison.Ordinal) => "A stock's chart",
            _ when path.StartsWith(SinglePageApp.NameRoute, StringComparison.Ordinal) => "A stock's page",
            _ => "A page",
        };

        return name + " (" + address + ")";
    }

    [GeneratedRegex("<(?<tag>[a-z0-9]+)\\b(?<attrs>[^>]*\\bdata-count-of=\"[^\"]*\"[^>]*)>(?<text>.*?)</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex CountElement();

    [GeneratedRegex("<[a-z0-9]+\\b(?<attrs>[^>]*\\bdata-row-of=\"(?<of>[^\"]*)\"[^>]*)>", RegexOptions.CultureInvariant)]
    private static partial Regex RowMark();

    [GeneratedRegex("<[a-z0-9]+\\b(?<attrs>[^>]*\\bdata-none-of=\"(?<of>[^\"]*)\"[^>]*)>", RegexOptions.CultureInvariant)]
    private static partial Regex NoneMarks();

    // Whether a page draws where any order or trade stands, as every page marks one it draws.
    public static bool DrawsAState(string html) => StateMark().IsMatch(html);

    [GeneratedRegex("data-state=\"[^\"]+\" data-key=\"", RegexOptions.CultureInvariant)]
    private static partial Regex StateMark();

    [GeneratedRegex("data-exits-of=\"(?<key>[^\"]*)\" data-exit-stop=\"(?<stop>[^\"]*)\" data-exit-take-profit=\"(?<take>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex ExitsMark();

    [GeneratedRegex("data-selling-of=\"(?<key>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex SellingMark();

    [GeneratedRegex("<(?<tag>[a-z0-9]+)\\b(?<attrs>[^>]*\\bdata-state=\"(?<state>bought|waiting)\" data-key=\"(?<key>[^\"]*)\"[^>]*)>(?<body>.*?)</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex StatedElement();

    [GeneratedRegex("\\bdata-shares[^>]*>\\s*(?<shares>\\d[\\d,]*)\\s*<", RegexOptions.CultureInvariant)]
    private static partial Regex SharesCell();

    [GeneratedRegex("\\b(?<shares>\\d[\\d,]*) shares?\\b", RegexOptions.CultureInvariant)]
    private static partial Regex SharesWords();

    [GeneratedRegex("\\$\\d", RegexOptions.CultureInvariant)]
    private static partial Regex MoneyFigure();

    // A day's year beside the word in the next cell, as "17 Nov 2026" over "open", is a date and no count.
    [GeneratedRegex("(?<![\\d.,$%-])(?<!\\bof )(?<!\\b(?-i:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec) )\\b\\d[\\d,]* (?:open|waiting|closed)\\b(?: (?:trades?|orders?)\\b)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TradesCounted();

    [GeneratedRegex("<(?<tag>[a-z0-9]+)\\b[^>]*\\bdata-record-count\\b[^>]*>.*?</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex RecordCount();

    [GeneratedRegex("<(?<tag>a|button|span|li)\\b(?<attrs>[^>]*\\b(?:role=\"tab\"|class=\"[^\"]*\\b(?:chip|badge|count|tab)\\b[^\"]*\")[^>]*)>(?<text>.*?)</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex TabOrChip();

    [GeneratedRegex("(?:·\\s*\\d[\\d,]*|\\(\\d[\\d,]*\\))\\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex CountWords();

    [GeneratedRegex("\\bShowing\\s+(?:\\d[\\d,]*\\s+to\\s+)?\\d[\\d,]*\\s+of\\s+(?:the\\s+)?\\d[\\d,]*\\b", RegexOptions.CultureInvariant)]
    private static partial Regex OfWords();

    [GeneratedRegex("<(?:style|script)\\b.*?</(?:style|script)>|<template\\b.*?</template>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Hidden();

    [GeneratedRegex("<a\\b[^>]*\\bhref=\"https?://[^>]*>.*?</a>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Titles();

    [GeneratedRegex("<p class=\"page-earlier[^\"]*\" data-drawn-at=\"(?<at>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex DrawnAtMark();

    [GeneratedRegex("<p class=\"page-earlier[^\"]*\" data-drawn-at=\"[^\"]+\" data-stands=\"(?<stands>[^\"]+)\"(?: data-night=\"(?<night>[^\"]+)\")?>", RegexOptions.CultureInvariant)]
    private static partial Regex DrawnNightMark();

    // Text a page quotes as its source wrote it, left to its source's own punctuation: a results release's guidance passage and
    // its opening, a quotation, and the sweep's own findings of every kind, each quoting what a page drew.
    // see: The sweep's checks of a page's words leave the text it quotes from a release and its own findings as written
    [GeneratedRegex("<q\\b[^>]*>.*?</q>|<(?<tag>p|ul|li|blockquote)\\b[^>]*\\b(?:class=\"[^\"]*\\b(?:guidance-passage|release-opening)\\b[^\"]*\"|data-kind=\"[^\"]*\" data-index=\"[^\"]*\")[^>]*>.*?</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Quoted();

    [GeneratedRegex(Web.Marks.CopyFields.Code, RegexOptions.CultureInvariant)]
    private static partial Regex Code();

    [GeneratedRegex("<[^>]*\\btitle=\"(?<title>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Pointed();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+")]
    private static partial Regex Spaces();
}
