using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The operator's order of 2026-12-13: the sweep after each night draws the main pages alone and the sweep of every page stands on
// its own on Sunday, so a fault on a main page is found the same night, one on a view behind a link by the full sweep, and no
// clean sweep of the main pages hides what the full one found.
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
public partial class ReadSurface
{
    // Paper trading's accounts showing one rule's alone, which the accounts link and no main page is.
    const string FilteredView = "#/paper/accounts?show=drift";

    // Every screen of the order, written by hand: thirteen on each index and nine drawn once.
    static readonly string[] IndexScreensByHand =
    [
        "#/", "#/plans", "#/reached", "#/paper/orders", "#/paper/accounts", "#/paper/rule/pullback", "#/paper/mine",
        "#/researched", "#/universe", "#/picker", "#/picker/trades", "#/picker/nights", "#/picker/learns",
    ];

    static readonly string[] SharedScreensByHand = ["#/run/", "#/queue", "#/watch", "#/history", "#/ledger", "#/loop", "#/loop/review", "#/loop/case", "#/marking"];

    // Over the constructed night: the pages drawn are the order's, the rules running on each index read off the links its own
    // rule's page draws, each page once and none reached through a link.
    [Fact]
    public async Task TheNightsSweepDrawsEachMainPageOnceAndNoOther()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, mainPages: true);
        var expected = new List<string>(SharedScreensByHand);

        foreach (var query in new[] { string.Empty, "?universe=400", "?universe=600" })
        {
            expected.AddRange(IndexScreensByHand.Select(screen => screen + query));

            var rules = sweep.Pages.Single(page => page.Address == "#/paper/rule/pullback" + query).Html;
            var linked = Regex.Match(rules, "<nav class=\"rule-links\".*?</nav>", RegexOptions.Singleline).Value;

            expected.AddRange(Regex.Matches(linked, "data-family=\"([^\"]+)\"").Select(rule => rule.Groups[1].Value).Where(rule => rule != "pullback").Select(rule => "#/paper/rule/" + rule + query));
        }

        Assert.True(expected.Count > 48, $"{expected.Count} pages, so no rule but the first runs on an index");
        Assert.Equal(expected.Order(StringComparer.Ordinal), sweep.Pages.Select(page => page.Address).Order(StringComparer.Ordinal));
        Assert.All(sweep.Pages, page => Assert.Equal(200, page.Status));
        Assert.Equal(48, SiteSweep.MainPagesDrawnFirst.Count);

        // Nothing wrong on any of them, and what their links and counts lead to said as not checked.
        Assert.DoesNotContain(sweep.Findings, finding => !OfItsTime(finding) && finding.Kind != SiteSweepResult.NotChecked);

        var left = Assert.Single(sweep.Findings, finding => finding.Kind == SiteSweepResult.NotChecked);

        Assert.Matches(@"^[\d,]+ counts? and [\d,]+ links? on them lead to pages this sweep does not draw, so they were not checked tonight\.$", left.Words);
    }

    // A fault planted on a main page, and one planted on a view only a link reaches: the sweep of the main pages finds the first
    // and not the second, and the sweep of every page finds both.
    [Fact]
    public async Task AFaultOnAMainPageIsFoundByEitherSweepAndOneBehindALinkByTheSweepOfEveryPageAlone()
    {
        using var store = SweptNight();

        Task<(int, string)> Planted(string route, int status, string body) => Task.FromResult((status,
            route == SinglePageApp.ServerRouteOf("#/paper/accounts?universe=400") ? body + "<p>10 shares, not sized</p>"
            : route == SinglePageApp.ServerRouteOf(FilteredView) ? body + "<p>NaN per $1</p>"
            : body));

        var main = await SweepAsync(store, Planted, mainPages: true);
        var every = await SweepAsync(store, Planted);

        static string[] Faults(SiteSweep.Sweep sweep) =>
            [.. sweep.Findings.Where(finding => finding.Kind == SiteSweepResult.Tokens).Select(finding => SiteSweepResult.AddressOf(finding.Page) + ": " + finding.Words[(finding.Words.LastIndexOf(": ", StringComparison.Ordinal) + 2)..])];

        Assert.Equal(["#/paper/accounts?universe=400: an order left not sized"], Faults(main));
        Assert.Equal([FilteredView + ": a figure that is not a number", "#/paper/accounts?universe=400: an order left not sized"], Faults(every).Order(StringComparer.Ordinal));
    }

    // A count planted on the Ledger whose rows one of its filters draws, and one naming a page no sweep draws: the sweep of the
    // main pages holds neither, makes no assertion of either and says two counts more were not checked, where the sweep of every
    // page finds both.
    [Fact]
    public async Task ACountLeadingToAPageTheNightsSweepDoesNotDrawReadsAsNotChecked()
    {
        using var store = SweptNight();

        Task<(int, string)> Planted(string route, int status, string body) => Task.FromResult((status,
            route == SinglePageApp.ServerRouteOf("#/ledger")
                ? body + $"<a data-count-of=\"planted\" data-count=\"7\" data-count-away href=\"{FilteredView}\">7 planted</a>" + SinglePageApp.CountAt("nowhere", 4, "#/paper/mine?page=9", "4 nowhere")
                : body));

        var plain = await SweepAsync(store, mainPages: true);
        var main = await SweepAsync(store, Planted, mainPages: true);

        static int Left(SiteSweep.Sweep sweep) =>
            int.Parse(Regex.Match(sweep.Findings.Single(finding => finding.Kind == SiteSweepResult.NotChecked).Words, "^([\\d,]+) counts?").Groups[1].Value, System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture);

        static int Retimed(SiteSweep.Sweep sweep) => sweep.Findings.Count(OfItsTime);

        Assert.DoesNotContain(main.Findings, finding => finding.Kind == SiteSweepResult.Counts);
        Assert.Equal(Left(plain) + 2, Left(main));
        Assert.Equal(plain.Assertions - Retimed(plain), main.Assertions - Retimed(main));

        var found = (await SweepAsync(store, Planted)).Findings.Where(finding => finding.Kind == SiteSweepResult.Counts).Select(finding => finding.Words).ToArray();

        Assert.Equal(
            [
                "\"4 nowhere\" counts 4, and the sweep drew no page at #/paper/mine?page=9 to hold it to",
                "\"7 planted\" counts 7, and the page it opens draws no count of it and no line saying none",
            ],
            found.Order(StringComparer.Ordinal));
    }

    static void SweepStored(TemporaryStore store, SiteSweepResult sweep, bool named = true)
    {
        var columns = named ? ", reach" : string.Empty;
        var value = named ? $", '{sweep.Reach}'" : string.Empty;

        store.Execute($"INSERT INTO site_sweep (session_date, worked_at, outcome, screens, assertions, found, findings, kept_at{columns}) VALUES ('{sweep.Night:yyyy-MM-dd}', '{sweep.WorkedAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}', '{sweep.Outcome}', {sweep.Screens}, {sweep.Assertions}, {sweep.Raised.Count}, '{SiteSweepResult.FindingsJson(sweep.Findings).Replace("'", "''", StringComparison.Ordinal)}', '{sweep.WorkedAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}'{value});");
    }

    static readonly SiteSweepFinding SignTwice = new("Paper trading, a rule (#/paper/rule/drift?page=2)", "S&P 500", "page=2", SiteSweepResult.Tokens, "it draws \"-+0.000\": a sign doubled");

    static SiteSweepResult SundaysSweep(string outcome, params SiteSweepFinding[] findings) =>
        new(new DateOnly(2026, 12, 11), new DateTimeOffset(2026, 12, 13, 23, 0, 0, TimeSpan.Zero), outcome, outcome == SiteSweepResult.NotRun ? 0 : 3771, outcome == SiteSweepResult.NotRun ? 0 : 41200, findings);

    static SiteSweepResult NightsSweep(int day, string outcome, params SiteSweepFinding[] findings) =>
        new(new DateOnly(2026, 12, day), new DateTimeOffset(2026, 12, day + 1, 9, 0, 0, TimeSpan.Zero), outcome, 66, 900, findings) { Reach = SiteSweepResult.MainPages };

    static async Task<(string Home, string Run)> SweepsDrawnAsync(TemporaryStore store)
    {
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        return (WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home")), WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run")));
    }

    static string SweepRowDrawn(string run, string key) => Blocks(run, $"<details class=\"sb-row(?: sb-warns)?\" id=\"status-{key}\".*?</summary>").Single();

    // The sweep of every page of Sunday 13 Dec found one fault over the night of 11 Dec, whose own sweep of the main pages was
    // clean: both are listed, and the night of 14 Dec's clean sweep of the main pages leaves Sunday's finding on Home and on
    // Run's own row of it, until a sweep of every page run by hand on Tuesday finds nothing.
    [Fact]
    public async Task ACleanNightAfterASundaySweepWithFindingsLeavesThemOnHomeAndRunUntilANewerFullSweepIsClean()
    {
        using var store = SweptNight();
        var left = SiteSweepResult.Unchecked(38, 1204);

        SweepStored(store, NightsSweep(11, SiteSweepResult.Clean, left));
        SweepStored(store, SundaysSweep(SiteSweepResult.Found, SignTwice));
        SweepStored(store, NightsSweep(14, SiteSweepResult.Clean, left));

        var (home, run) = await SweepsDrawnAsync(store);

        foreach (var page in new[] { home, run })
        {
            var banner = Assert.Single(Blocks(page, "<section class=\"proof-banner\" role=\"alert\" data-sweep-banner.*?</section>"));

            Assert.Contains("data-reach=\"every page\" data-night=\"2026-12-11\" data-outcome=\"found\" data-found=\"1\"", banner, StringComparison.Ordinal);
            Assert.Contains("<b>Some pages drew something wrong when every page was checked on Sunday 13 Dec.</b> The sweep of every page found 1 thing wrong on 1 page of the 3,771 it drew:", banner, StringComparison.Ordinal);
            Assert.Contains($"<a href=\"{MarkRenderer.StatusRowAddress(SinglePageApp.RunRoute, StatusScreen.SweepKey)}\">", banner, StringComparison.Ordinal);
        }

        var main = SweepRowDrawn(run, StatusScreen.MainSweepKey);
        var every = SweepRowDrawn(run, StatusScreen.SweepKey);

        Assert.Contains("data-warns=\"false\"", main, StringComparison.Ordinal);
        Assert.Contains("Main pages, checked after last night</span>", main, StringComparison.Ordinal);
        Assert.Contains("Night of 14 Dec, 66 pages", main, StringComparison.Ordinal);
        Assert.Contains("Every main page held. 38 counts and 1,204 links on them lead to pages this sweep does not draw, so they were not checked tonight.", main, StringComparison.Ordinal);
        Assert.Contains("data-warns=\"true\"", every, StringComparison.Ordinal);
        Assert.Contains("Every page, checked on Sunday</span>", every, StringComparison.Ordinal);
        Assert.Contains("Sunday 13 Dec, 3,771 pages", every, StringComparison.Ordinal);

        // Friday's and Sunday's, each over the night of 11 Dec, both stand, each in its own card.
        Assert.Matches("id=\"site-sweep-main\" data-card=\"site-sweep-main\" data-nights=\"2\"", run);
        Assert.Matches("id=\"site-sweep\" data-card=\"site-sweep\" data-nights=\"1\"", run);
        Assert.Contains("<h3 class=\"proof-list-h\">Everything the sweep of Sunday 13 Dec found</h3>", run, StringComparison.Ordinal);

        SweepStored(store, SundaysSweep(SiteSweepResult.Clean) with { Night = new DateOnly(2026, 12, 14), WorkedAt = new DateTimeOffset(2026, 12, 15, 17, 0, 0, TimeSpan.Zero) });
        (home, run) = await SweepsDrawnAsync(store);

        Assert.DoesNotContain("data-sweep-banner", home + run, StringComparison.Ordinal);
        Assert.Contains("Every page, checked on Tuesday</span>", SweepRowDrawn(run, StatusScreen.SweepKey), StringComparison.Ordinal);
        Assert.Contains("Every page held.", SweepRowDrawn(run, StatusScreen.SweepKey), StringComparison.Ordinal);
    }

    // A sweep of every page that did not run, and one that stopped short, each after one that found a fault: the fault stands
    // beside what the newer one says of itself, on Home and on its row.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFullSweepThatDidNotRunOrStoppedShortLeavesTheLastFullOnesFindingsOnHome(bool ran)
    {
        using var store = SweptNight();
        var newer = ran
            ? SundaysSweep(SiteSweepResult.Found, new SiteSweepFinding(SiteSweepResult.Itself, string.Empty, string.Empty, SiteSweepResult.Links, "it stopped at a safe point"))
            : SundaysSweep(SiteSweepResult.NotRun);

        SweepStored(store, SundaysSweep(SiteSweepResult.Found, SignTwice) with { Night = new DateOnly(2026, 12, 4), WorkedAt = new DateTimeOffset(2026, 12, 6, 23, 0, 0, TimeSpan.Zero) });
        SweepStored(store, newer);

        var (home, run) = await SweepsDrawnAsync(store);
        var said = ran ? "The check of every page stopped before its end on Sunday 13 Dec." : "The check of every page did not run on Sunday 13 Dec.";
        const string Found = "Some pages drew something wrong when every page was checked on Sunday 6 Dec.";

        Assert.Equal([said, Found], Regex.Matches(home, "data-sweep-banner.*?<b>(.*?)</b>", RegexOptions.Singleline).Select(banner => banner.Groups[1].Value));
        Assert.Contains(said + " " + Found, SweepRowDrawn(run, StatusScreen.SweepKey), StringComparison.Ordinal);
        Assert.Contains("it draws \"-+0.000\": a sign doubled", run, StringComparison.Ordinal);
    }

    // A row kept before a sweep named what it reached reads as a sweep of every page, and so does a result naming none; a result
    // naming a reach no sweep has is read as none.
    [Fact]
    public async Task ASweepKeptBeforeItsReachWasNamedReadsAsOneOfEveryPage()
    {
        using var store = SweptNight();

        SweepStored(store, SundaysSweep(SiteSweepResult.Found, SignTwice), named: false);

        var kept = Assert.Single(await new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions()).SiteSweepsAsync());

        Assert.Equal(SiteSweepResult.EveryPage, kept.Reach);
        Assert.Contains("data-reach=\"every page\"", (await SweepsDrawnAsync(store)).Home, StringComparison.Ordinal);

        const string Unnamed = "{\"night\":\"2026-12-11\",\"workedAt\":\"2026-12-13T23:00:00+00:00\",\"outcome\":\"clean\",\"screens\":3771,\"assertions\":41200,\"findings\":[]}";

        Assert.Equal(SiteSweepResult.EveryPage, SiteSweepResult.Read(Unnamed)!.Reach);
        Assert.Equal(SiteSweepResult.MainPages, SiteSweepResult.Read(NightsSweep(11, SiteSweepResult.Clean).Json())!.Reach);
        Assert.Null(SiteSweepResult.Read(Unnamed.Replace("\"findings\"", "\"reach\":\"half\",\"findings\"", StringComparison.Ordinal)));
    }

    // What stands of a set of sweeps: a night's findings go once a later sweep of every page has finished, whatever that one
    // found, and not while it only stopped short; and a later night's clean sweep answers the night before's alone.
    [Fact]
    public void ANightsFindingsGoOnceALaterSweepOfEveryPageHasFinishedAndNeverTheOtherWayRound()
    {
        var friday = NightsSweep(11, SiteSweepResult.Found, Unheld400);
        var sunday = SundaysSweep(SiteSweepResult.Found, SignTwice);
        var short_ = SundaysSweep(SiteSweepResult.Found, new SiteSweepFinding(SiteSweepResult.Itself, string.Empty, string.Empty, SiteSweepResult.Links, "it stopped at a safe point"));

        Assert.Equal([friday], SiteSweepResult.Standing([friday]));
        Assert.Equal([sunday], SiteSweepResult.Standing([sunday, friday]));
        Assert.Equal([friday, short_], SiteSweepResult.Standing([short_, friday]));
        Assert.Equal([sunday], SiteSweepResult.Standing([NightsSweep(14, SiteSweepResult.Clean), sunday]));
        Assert.Empty(SiteSweepResult.Standing([NightsSweep(14, SiteSweepResult.Clean), friday]));
        Assert.Empty(SiteSweepResult.Standing([]));
    }

    static readonly SiteSweepFinding Unheld400 = new("Paper trading's accounts (#/paper/accounts?universe=400)", "S&P 400", string.Empty, SiteSweepResult.Counts, "\"3 open\" counts 3, and its list counts 2");
}
