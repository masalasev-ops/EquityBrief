using System.Globalization;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using Microsoft.AspNetCore.Routing.Template;

namespace EquityBrief.Api.Reading;

// The screens the operator's surface draws as it starts and again after each night, the picker and each fill check, so each
// answers from its drawing: every screen the site sweep starts from on each index, the screens drawn once for all three, and
// Home, Plans on each index and the Run page at the addresses of the newest night and the 20 before it, which a picker of
// nights links by its date.
// see: A screen answers with its newest drawing and says when it was drawn, and the main screens are drawn again after each night and fill check
public static class MainScreens
{
    // How long the store is left unwritten before the screens are drawn again, so a run still writing is never read behind.
    public static readonly TimeSpan Settled = TimeSpan.FromMinutes(2);

    // The night's first pages: Home and Plans on each index and the Run page, drawn at once while the work after the night waits
    // on them, its order changes written, before the proof and the sweep.
    // see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
    public static IReadOnlyList<string> FirstPages { get; } =
    [
        .. Universes.Offered.SelectMany(index => new[] { SiteSweep.OnIndex(SinglePageApp.HomeRoute, index), SiteSweep.OnIndex(SinglePageApp.TonightRoute, index) }),
        SiteCopy.Canonical(SinglePageApp.RunRoute),
    ];

    // How often the surface asks whether anything the pages draw was written.
    public static readonly TimeSpan Asked = TimeSpan.FromSeconds(30);

    // The earliest night whose screens are drawn again and swept, the 20th before the newest, or the first held.
    public static DateOnly EarliestNight(IReadOnlyList<DateOnly> nights) =>
        nights.Count == 0 ? DateOnly.MaxValue : nights.OrderDescending().Take(SiteSweep.ReachedDays + 1).Min();

    // Each screen's address in the app: those the menu opens on each index, one stock's page on each index, whose drawing reads what
    // every stock's page there shares, then each night's, the newest first and each index's Home beside its Plans, since the two
    // read the same rows.
    public static IReadOnlyList<string> Addresses(IReadOnlyList<DateOnly> nights, IReadOnlyDictionary<string, string>? stocks = null)
    {
        var from = EarliestNight(nights);
        var dated = nights.Where(night => night >= from).OrderDescending().Select(night => night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray();

        return
        [
            .. Universes.Offered.SelectMany(index => SiteSweep.IndexScreens.Select(screen => SiteSweep.OnIndex(screen, index))),
            .. SiteSweep.SharedScreens.Select(SiteCopy.Canonical),
            .. Universes.Offered.Where(index => stocks?.ContainsKey(index.Code) == true).Select(index => SiteSweep.OnIndex(SinglePageApp.ChartRoute + stocks![index.Code], index)),
            .. dated.SelectMany(day => (string[])
            [
                // see: An earlier night's Home is drawn ahead and swept on every index, since its night picker opens the index being read
                .. Universes.Offered.SelectMany(index => new[] { SiteSweep.OnIndex(SinglePageApp.HomeNightRoute + day, index), SiteSweep.OnIndex(SinglePageApp.NightRoute + day, index) }),
                SinglePageApp.RunRoute + day,
            ]),
        ];
    }

    // The screens drawn once, and again each time a run or a press has written since and the store has been left alone for as
    // long as it settles in, until the surface stops. None is drawn while a run is going, the first drawing as the surface starts
    // among them, and a redraw a run begins beneath stops, answering that it did not finish, and is taken up once the run has
    // ended and the store has settled. Where the work after the night waits on the night's first pages they are drawn at once,
    // before anything else, and the rest wait as ever. The picker's order changes, written again after its picks, are drawn as
    // any run's are once the store has settled.
    // see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs
    // see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
    public static async Task KeepDrawnAsync(Func<bool> running, Func<TimeSpan> unwritten, Func<Task<(string? Work, int Presses)>> newest, Func<Task<bool>> redraw, Func<CancellationToken, Task> wait, CancellationToken stopping, Func<bool>? waitedOn = null, Func<Task>? drawFirst = null)
    {
        (string? Work, int Presses)? drawn = null;
        var begun = false;

        while (!stopping.IsCancellationRequested)
        {
            try
            {
                if (drawFirst is not null && waitedOn?.Invoke() == true)
                {
                    await drawFirst();
                }
                else if (running())
                {
                    begun = true;
                }
                else if (!begun || unwritten() >= Settled)
                {
                    var now = await newest();

                    begun = true;

                    if (drawn != now && await redraw())
                    {
                        drawn = now;
                    }
                }
            }
            catch (Exception) when (!stopping.IsCancellationRequested)
            {
                // A store that cannot be read now, as while a writer holds it, is asked again at the next look.
            }

            try
            {
                await wait(stopping);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    // Each screen drawn in its turn, a run looked for before each: where one is going the rest are left and the redraw answers
    // that it did not finish.
    public static async Task<bool> EachAsync(IReadOnlyList<string> addresses, Func<bool> running, Func<string, Task> draw)
    {
        foreach (var address in addresses)
        {
            if (running())
            {
                return false;
            }

            await draw(address);
        }

        return true;
    }

    // The name one screen's drawing is kept under: its path and its query, less the S&P 500 named, which is the index a screen
    // naming none draws, and less each key the app alone reads once the page is drawn, which draws the same page.
    public static string KeyOf(string path, string? query)
    {
        var pairs = (query ?? string.Empty).TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(pair => pair != Universes.Query + "=" + Universes.Large.Word)
            .Where(pair => !AppAlone.Contains(pair.Split('=')[0], StringComparer.Ordinal))
            // A part of a page is cut out of the page's own drawing.
            .Where(pair => pair.Split('=')[0] != EquityBrief.Web.Marks.OpenedParts.Key)
            .ToArray();

        return path.TrimEnd('/') + (pairs.Length == 0 ? string.Empty : "?" + string.Join("&", pairs));
    }

    // The keys of a screen's address the server never reads: the Run page's row, which the app opens on the page it was handed.
    public static IReadOnlyList<string> AppAlone { get; } = [EquityBrief.Web.Marks.MarkRenderer.StatusRowKey];

    // What a drawing stands on: the newest write to any file of the data root's own folder, the store among them, or to the
    // phase report, the step an off-peak run is on, and the day. None while the exchange's session is open, when a page may draw a live quote, so every page is
    // then drawn as it is asked for.
    // Where the day's runs are given, how many of them are past the time each is given to start, since a notice that one did not
    // start begins with nothing written.
    public static string? Standing(string dataRoot, string phaseReport, IClock clock, IReadOnlyList<EquityBrief.Core.Providers.ResearchPricing>? pricings = null)
    {
        if (RegularSession.IsOpen(clock.UtcNow, clock.SessionZone) || !Directory.Exists(dataRoot))
        {
            return null;
        }

        var written = new DirectoryInfo(dataRoot).EnumerateFiles().Select(file => file.LastWriteTimeUtc.Ticks).DefaultIfEmpty(0).Max();
        var reported = File.Exists(phaseReport) ? File.GetLastWriteTimeUtc(phaseReport).Ticks : 0;

        return string.Create(CultureInfo.InvariantCulture, $"{clock.SessionDateAt(clock.UtcNow):yyyy-MM-dd}|{written}|{reported}|{EquityBrief.Core.Research.OffPeakLog.StandingOn(dataRoot)}|{MorningNotices.PastToday(pricings ?? [], clock.UtcNow)}|{EquityBrief.Core.Configuration.ScheduledTasks.StandingOn(dataRoot, clock.UtcNow, clock.SessionZone)}");
    }

    // The endpoint a screen's path is answered by, with the values its pattern reads out of the path: of two patterns that read it,
    // the more particular, as the server itself picks, so a page of its own address is never drawn ahead as the one whose pattern
    // takes any part.
    public static (RouteEndpoint Endpoint, RouteValueDictionary Values)? EndpointOf(IEnumerable<RouteEndpoint> endpoints, string path)
    {
        foreach (var endpoint in endpoints.Where(one => one.RoutePattern.RawText?.StartsWith("/screens/", StringComparison.Ordinal) == true).OrderBy(one => one.RoutePattern.InboundPrecedence))
        {
            var values = new RouteValueDictionary();

            if (new TemplateMatcher(TemplateParser.Parse(endpoint.RoutePattern.RawText!.TrimStart('/')), new RouteValueDictionary()).TryMatch(path, values))
            {
                return (endpoint, values);
            }
        }

        return null;
    }
}
