using System.Net;
using System.Text.Json;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cloudflare;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: the machine's warnings as rows of the Run page's list and on no other page, the bar's light counting what that list
// holds, the press by which a task the operator paused leaves both, the one line a page draws where its own figures may be wrong, and
// the sweep finding each fault planted in the bar.
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
// see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
// see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
public partial class ReadSurface
{
    // One row of the Run page's list as drawn, with its detail.
    static string RunRow(string run, string key) => Blocks(run, $"<details class=\"sb-row(?: sb-warns)?\" id=\"status-{key}\".*?</details>").Single();

    // Friday 4 December 2026 at 8 am in New York over the machine worked by hand: the public copy's upload ended in an error, the
    // store's copy was switched off on the 2nd, the Sunday research is in no scheduler, and the afternoon's fill check,
    // off over its time on the 3rd, is on again. The list holds three needing a look and the light counts three. The store's copy
    // pressed as paused reads so since the 2nd and leaves both, as does the copy it did not make; the off-peak run pressed while the
    // newest reading still finds it on reads so since that day. Saturday's reading finds the store's copy on again with no start at
    // 2 am, and its row and the missing copy's both need a look.
    [Fact]
    public async Task TheLightCountsTheRowsOfRunsListAndATaskPressedAsPausedLeavesBothUntilItIsSwitchedOn()
    {
        using var store = SweptNight();
        var marked = Path.Combine(store.Root, ScheduledTasks.FolderName, ScheduledTasks.PausedFile);
        var now = UtcAt("2026-12-04T13:00:00Z");

        // Each surface starts a minute after the one before, since a start is a row of its own instant.
        async Task<T> OverAsync<T>(Func<HttpClient, Task<T>> asked)
        {
            now = now.AddMinutes(1);

            using var host = new Host(store.Root, FixedClock.At(now, SessionZones.UnitedStates));
            using var client = host.CreateClient();

            return await asked(client);
        }

        Task<(string[] Looked, string Run)> ListAsync() => OverAsync(async client =>
        {
            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));
            var light = await client.GetStringAsync(SinglePageApp.LightRoute);
            string[] looked = [.. LookedAt(run)];

            Assert.Equal(SinglePageApp.LightSaid(looked.Length), light);
            Assert.Null(SiteSweep.LightFault(run, 200, light));

            return (looked.Order(StringComparer.Ordinal).ToArray(), run);
        });

        Task<(HttpStatusCode Status, string Said)> PressAsync(string task, bool fromAPage = true) => OverAsync(async client =>
        {
            using var press = new HttpRequestMessage(HttpMethod.Post, SinglePageApp.TaskPausedRoute) { Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["task"] = task }) };

            if (fromAPage)
            {
                press.Headers.Add(SinglePageApp.PassHeader, SinglePageApp.PassHeaderValue);
            }

            using var answered = await client.SendAsync(press);

            return (answered.StatusCode, WebUtility.HtmlDecode(await answered.Content.ReadAsStringAsync()));
        });

        const string Upload = "task-equitybrief-publish";
        const string Copy = "task-equitybrief-backup";
        const string Research = "task-equitybrief-research";
        const string OffPeak = "task-equitybrief-offpeak";
        string[] changes = [.. Tools.ScheduledTasksTests.Changes, "2026-12-03T18:30:00Z\tEquityBrief fill check\toff", "2026-12-03T19:30:00Z\tEquityBrief fill check\ton"];

        FinishTheNight(store);
        Tools.ScheduledTasksTests.Written(store.Root, Tools.ScheduledTasksTests.Tasks, changes, Tools.ScheduledTasksTests.Starts);

        var (looked, run) = await ListAsync();

        Assert.Equal([Copy, Upload, Research], looked);
        Assert.Contains("On again since 2:30 pm ET on Thu 3 Dec", RunRow(run, "task-equitybrief-fill-check-afternoon"), StringComparison.Ordinal);
        Assert.Contains("data-warns=\"false\"", RunRow(run, "task-equitybrief-fill-check-afternoon"), StringComparison.Ordinal);
        Assert.Contains("name=\"task\" value=\"EquityBrief backup\"><button type=\"submit\" class=\"btn\">I paused this</button>", RunRow(run, Copy), StringComparison.Ordinal);

        // A request that came from no page of the tool, and a name the system needs no task of, mark nothing.
        var refused = await PressAsync("EquityBrief backup", fromAPage: false);

        Assert.Equal(HttpStatusCode.Forbidden, refused.Status);
        Assert.StartsWith("<p class=\"card-refused\" data-refused=\"header\">nothing was marked", refused.Said, StringComparison.Ordinal);
        Assert.Contains("data-written=\"false\">Nothing was marked: the system needs no scheduled task of that name.", (await PressAsync("EquityBrief none such")).Said, StringComparison.Ordinal);
        Assert.False(File.Exists(marked));
        Assert.Equal([Copy, Upload, Research], (await ListAsync()).Looked);

        // The store's copy pressed as paused: its row says since when and offers no press, and the light counts one fewer.
        Assert.Contains("data-written=\"true\">Marked. Its row needs no look until the task is switched on again.", (await PressAsync("EquityBrief backup")).Said, StringComparison.Ordinal);

        (looked, run) = await ListAsync();

        Assert.Equal([Upload, Research], looked);
        Assert.Contains("<span role=\"cell\">Paused by you since 2 Dec</span>", RunRow(run, Copy), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Paused by you\"", RunRow(run, Copy), StringComparison.Ordinal);
        Assert.Contains("This task is paused by you since 2 Dec, so its row needs no look.", RunRow(run, Copy), StringComparison.Ordinal);
        Assert.DoesNotContain("I paused this", RunRow(run, Copy), StringComparison.Ordinal);

        // The copy of the store that task did not make stands in the list, says why it needs no look, and is not counted.
        CopyRow(store, "2026-11-21T07:04:00Z");
        (looked, run) = await ListAsync();

        Assert.Equal([Upload, Research], looked);
        Assert.Contains("<span role=\"cell\">Its task is paused by you since 2 Dec, so this needs no look. Its copy was due at 2:00 am ET. ", RunRow(run, MorningNotices.StoreNotCopied), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.OK, (await PressAsync("EquityBrief offpeak")).Status);

        (looked, run) = await ListAsync();

        Assert.Equal([Upload, Research], looked);
        Assert.Contains("<span role=\"cell\">Paused by you since 4 Dec</span>", RunRow(run, OffPeak), StringComparison.Ordinal);

        now = UtcAt("2026-12-05T13:00:00Z");
        Tools.ScheduledTasksTests.Written(
            store.Root,
            [
                "read\t2026-12-05T10:05:02Z\twindows",
                .. Tools.ScheduledTasksTests.Tasks.Skip(1).Select(line => line.Replace("EquityBrief backup\toff", "EquityBrief backup\ton", StringComparison.Ordinal)),
            ],
            [.. changes, "2026-12-04T14:00:02Z\tEquityBrief backup\ton"],
            [
                .. Tools.ScheduledTasksTests.Starts,
                "2026-12-04T13:30:01Z\tfill-check --word",
                "2026-12-04T14:00:01Z\tfill-check --word",
                "2026-12-04T19:00:01Z\tfill-check --word",
                "2026-12-04T21:30:01Z\tfill-check --word",
                "2026-12-04T21:40:01Z\tlocalrun --slot late",
                "2026-12-05T00:00:02Z\tnightly",
                "2026-12-05T04:05:01Z\toffpeak",
                "2026-12-05T06:50:00Z\tpublish-site --upload",
                "2026-12-05T07:05:01Z\tjudge-pick",
                "2026-12-05T10:05:01Z\toffpeak",
            ]);
        (looked, run) = await ListAsync();

        Assert.Equal([MorningNotices.StoreNotCopied, Copy, Research], looked);
        Assert.Contains("On, but did not start at 2:00 am ET", RunRow(run, Copy), StringComparison.Ordinal);
        Assert.DoesNotContain("aused by you", run, StringComparison.Ordinal);
    }

    // The night of 5 October 2026 left unfinished, read on Friday 4 December at 8 am in New York with every other warning a page once
    // drew set off beside it: a report no off-peak run wrote and one a run could not write, the store's copy not made, the order
    // changes not stored, the four tasks of the machine worked by hand, the public copy's upload and the AI stock picker failed, the
    // picks proof failed, and a sweep of each reach with a finding. Each is a row of the Run page's list in its own words, the light
    // counts them all, and a sweep of the pages finds none of it drawn on any other. From 26 hours after the newest job started the
    // list says that nothing scheduled has started.
    [Fact]
    public async Task EveryWarningAPageOnceDrewIsARowOfRunsListAndIsDrawnOnNoOtherPage()
    {
        using var store = SweptNight();
        var day = DateOnly.ParseExact(StatesDay, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var morning = FixedClock.At(UtcAt("2026-12-04T13:00:00Z"), SessionZones.UnitedStates);
        var proof = new PicksProofResult(day, UtcAt("2026-10-06T01:30:00Z"), PicksProofResult.Failed, 1, [new PicksProofLine("MID", "M1", "M1: Plans shows it waiting to buy; Paper trading shows it bought at $48.00.")]);
        var main = NightsSweep(3, SiteSweepResult.Found, Unheld400);
        var every = SundaysSweep(SiteSweepResult.Found, SignTwice) with { Night = new DateOnly(2026, 11, 27), WorkedAt = UtcAt("2026-11-29T23:00:00Z") };

        Tools.ScheduledTasksTests.Written(store.Root, Tools.ScheduledTasksTests.Tasks, Tools.ScheduledTasksTests.Changes, Tools.ScheduledTasksTests.Starts);
        SiteUpload.FailedAfter(null, UtcAt("2026-12-04T06:50:00Z"), "Cloudflare could not be reached").Write(store.Root);
        CopyRow(store, "2026-11-21T07:04:00Z");
        ProofStored(store, proof);
        SweepStored(store, main);
        SweepStored(store, every);
        await OrderChangesRun.RecordFailureAsync(store.DatabaseFile, day, UtcAt("2026-10-06T07:06:00Z"), UtcAt("2026-10-06T07:07:00Z"), "CHECK constraint failed");
        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state, settled_at, reason) VALUES "
            + "('AMZN', '2026-12-02T01:03:12Z', 'night', 'paid', 'outstanding', NULL, NULL), "
            + "('SEZL', '2026-12-04T00:57:52Z', 'night', 'paid', 'refused', '2026-12-04T05:35:41Z', 'the pass stopped on an error.');");
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
            + $"('judge-pick-20261006T083500Z', 'judge-pick', '2026-10-06T08:35:00Z', '2026-10-06T08:36:00Z', 'failed', 0, 0, 0, '0', '{{\"night\":\"{StatesDay}\",\"why\":\"the local model did not answer\"}}'), "
            + "('night-20261005T230000Z', 'fetch', '2026-10-05T23:00:10Z', '2026-10-05T23:00:20Z', 'ok', 0, 0, 1, '0', ''), "
            + "('night-20261005T230000Z', 'levels', '2026-10-05T23:01:00Z', '2026-10-05T23:15:00Z', 'stopped', 0, 0, 0, '0', 'the levels could not be worked');");

        var expected = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [StatusScreen.NightKey] = "Left unfinished at support and resistance",
            [MorningNotices.OrderChangesFailed] = "The run writing them stopped at ",
            [MorningNotices.ReportWaits] = "AMZN was due in the off-peak run at 11:05 pm ET on 1 Dec.",
            [MorningNotices.ReportRefused] = "SEZL, tried at 12:35 am ET: the pass stopped on an error.",
            [MorningNotices.StoreNotCopied] = "Its copy was due at 2:00 am ET.",
            ["task-equitybrief-publish"] = "failed: Cloudflare could not be reached.",
            ["task-equitybrief-backup"] = "Switched off, found so at 3:11 pm ET on 2 Dec",
            ["task-equitybrief-fill-check-afternoon"] = "On, but did not start at 2:00 pm ET on Thu 3 Dec",
            ["task-equitybrief-research"] = "Not in the scheduler, found so at 4:30 pm ET on 3 Dec",
            [StatusScreen.PickerKey] = "The AI stock picker did not run this morning: the local model did not answer.",
            [StatusScreen.ProofKey] = proof.Lead.TrimEnd(':'),
            [StatusScreen.MainSweepKey] = main.Opening,
            [StatusScreen.SweepKey] = every.Opening,
        };
        var sweep = await SweepAsync(store, clock: morning);
        var run = WebUtility.HtmlDecode(sweep.Pages.Single(page => page.Address == SiteSweepPage(SinglePageApp.RunRoute)).Html);

        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), LookedAt(run).Order(StringComparer.Ordinal));
        Assert.All(expected, row => Assert.Contains(row.Value, RunRow(run, row.Key), StringComparison.Ordinal));

        // The night's own state stands on Plans in its one line; the words of every other row stand on the Run page alone, and the
        // light and the list agree.
        var others = sweep.Pages.Where(page => page.Status == 200 && !page.Address.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal)).ToArray();

        foreach (var (key, words) in expected.Where(row => row.Key != StatusScreen.NightKey))
        {
            Assert.Equal([], others.Where(page => WebUtility.HtmlDecode(page.Html).Contains(words, StringComparison.Ordinal)).Select(page => page.Address + " draws " + key));
        }

        Assert.DoesNotContain(others, page => page.Html.Contains("role=\"alert\"", StringComparison.Ordinal));
        Assert.Equal([], sweep.Findings.Where(finding => finding.Kind is SiteSweepResult.Bar or SiteSweepResult.Warned).Select(finding => SiteSweepResult.Line(finding)));
        Assert.True(others.Length > 200, $"{others.Length} pages");

        // 10:05 UTC on the 4th and 26 hours more.
        using var later = new Host(store.Root, FixedClock.At(UtcAt("2026-12-05T12:30:00Z"), SessionZones.UnitedStates));
        using var client = later.CreateClient();

        run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

        const string Silent = "No scheduled job has started for more than a day.";

        Assert.Contains(StatusScreen.SchedulerKey, LookedAt(run));
        Assert.Contains(Silent, RunRow(run, StatusScreen.SchedulerKey), StringComparison.Ordinal);
        Assert.DoesNotContain(Silent, await client.GetStringAsync("/screens/home"), StringComparison.Ordinal);
        Assert.DoesNotContain(Silent, await client.GetStringAsync("/screens/tonight"), StringComparison.Ordinal);
    }

    static string SiteSweepPage(string route) => EquityBrief.Web.Cloudflare.SiteCopy.Canonical(route);

    static void ProofStored(TemporaryStore store, PicksProofResult proof) =>
        store.Execute(FormattableString.Invariant($"INSERT INTO picks_proof (session_date, worked_at, outcome, mismatches, stocks, lines, kept_at) VALUES ('{proof.Night:yyyy-MM-dd}', '{proof.WorkedAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}', '{proof.Outcome}', {proof.Mismatches}, {proof.Stocks}, '{PicksProofResult.LinesJson(proof.Lines).Replace("'", "''", StringComparison.Ordinal)}', '{proof.WorkedAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}');"));

    // A sweep of the main pages that found a count wrong on the S&P 400's accounts, a state on its Plans, and a sum on the second page
    // of the S&P 600's rule, with a slow page and a name from the code on two pages more; and a proof that found M1 drawn wrong on the
    // S&P 400's Plans and M2 on its Plans of 2 October. Each page named draws the one line at its top, its link opening the check's own
    // row, and no other page draws one: not the same page on another index, not one that was slow or badly worded, not the Run page,
    // and not the lists the bar asks for. Both checks passing takes every line away.
    [Fact]
    public async Task OnlyAPageACheckFoundAFigureWrongOnDrawsTheLineSayingSoAndItGoesOnceTheCheckPasses()
    {
        using var store = SweptNight();

        static string Swept(string ran) => $"A figure here may be wrong: the check of the pages on {ran} found one that does not hold. <a href=\"#/run/?row=sweep-main\">See which on Run</a>.";

        const string Proved = "An order or trade here may be shown wrong: the check after the night of 5 Oct found one drawn otherwise than the night's records hold it. <a href=\"#/run/?row=proof\">See which on Run</a>.";

        static string Line(string kinds, params string[] said) => $"<p class=\"own-figures\" role=\"note\" data-own-figures=\"{kinds}\">{string.Join(' ', said)}</p>";

        SweepStored(store, NightsSweep(
            11,
            SiteSweepResult.Found,
            Unheld400,
            new SiteSweepFinding("Plans (#/plans?universe=400)", "S&P 400", string.Empty, SiteSweepResult.States, "M1 is drawn waiting, and its account bought it"),
            new SiteSweepFinding("Paper trading, a rule (#/paper/rule/breakout?page=2&universe=600)", "S&P 600", "page=2", SiteSweepResult.Money, "its accounts' values do not sum to the total"),
            new SiteSweepFinding("The universe (#/universe)", "S&P 500", string.Empty, SiteSweepResult.Slow, "it took 4.1 seconds to answer, past the 3 allowed"),
            SignTwice with { Page = "Ledger (#/ledger)" }));
        ProofStored(store, new PicksProofResult(new DateOnly(2026, 10, 5), UtcAt("2026-10-06T01:30:00Z"), PicksProofResult.Failed, 2,
        [
            new PicksProofLine("MID", "M1", "M1: Plans shows it waiting to buy; Paper trading shows it bought at $48.00."),
            new PicksProofLine("MID", "M2", "M2: Plans of 2 Oct does not show it as a new plan; the night's records say it is waiting to buy."),
        ]));

        var named = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["/screens/paper/accounts?universe=400"] = Line("sweep", Swept("Saturday 12 Dec")),
            ["/screens/tonight?universe=400"] = Line("proof sweep", Proved, Swept("Saturday 12 Dec")),
            ["/screens/tonight/2026-10-02?universe=400"] = Line("proof", Proved),
            ["/screens/paper/rule/breakout?universe=600&page=2"] = Line("sweep", Swept("Saturday 12 Dec")),
        };
        string[] unnamed =
        [
            "/screens/paper/accounts", "/screens/paper/accounts?universe=600", "/screens/paper/orders?universe=400", "/screens/home?universe=400",
            "/screens/tonight", "/screens/tonight?universe=600", "/screens/tonight/2026-10-02", "/screens/paper/rule/breakout?universe=600",
            "/screens/paper/rule/breakout?universe=400", "/screens/universe", "/screens/ledger", "/screens/queue", "/screens/run", "/screens/run?universe=400",
            SinglePageApp.FindRoute, SinglePageApp.LightRoute,
        ];

        async Task<IReadOnlyDictionary<string, string>> LinesAsync()
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();
            var lines = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var route in named.Keys.Concat(unnamed))
            {
                var page = await client.GetStringAsync(route);
                var drawn = Blocks(page, "<p class=\"own-figures\".*?</p>");

                Assert.Equal(drawn.Count, System.Text.RegularExpressions.Regex.Matches(page, "data-own-figures").Count);
                Assert.All(drawn, line => Assert.StartsWith(line, page, StringComparison.Ordinal));

                if (drawn.Count > 0)
                {
                    lines[route] = WebUtility.HtmlDecode(drawn.Single());
                }
            }

            return lines;
        }

        Assert.Equal(named, await LinesAsync());

        // A clean sweep of the main pages after the next night, and then a proof that passed.
        SweepStored(store, NightsSweep(14, SiteSweepResult.Clean));

        Assert.Equal(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["/screens/tonight?universe=400"] = Line("proof", Proved), ["/screens/tonight/2026-10-02?universe=400"] = Line("proof", Proved) },
            await LinesAsync());

        ProofStored(store, new PicksProofResult(new DateOnly(2026, 10, 5), UtcAt("2026-10-06T02:30:00Z"), PicksProofResult.Passed, 0, []));

        Assert.Empty(await LinesAsync());
    }

    // Each wording a line of the proof takes, with the screens it says are wrong: the pages its parts open with, and never the page
    // its last part takes as right.
    [Theory]
    [InlineData("EBAY", "EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33.", "/screens/tonight")]
    [InlineData("EBAY", "EBAY: Home does not show it; Plans does not show it; the night's records say it is waiting to buy.", "/screens/home|/screens/tonight")]
    [InlineData("EBAY", "EBAY: Home shows it waiting to buy; Paper trading shows it waiting to buy; the night's records say it is sold on 20 Nov.", "/screens/home|/screens/paper/rule/pullback")]
    [InlineData("EBAY", "EBAY: Paper trading's last 5 trading days do not list it; the night's records say it is bought at $111.33.", "/screens/paper/rule/pullback")]
    [InlineData("EBAY", "EBAY: Plans of 20 Nov does not show it as a new plan; the night's records say it is waiting to buy.", "/screens/tonight/2026-11-20")]
    [InlineData("EBAY", "EBAY: its order still waits though the revision that placed it was replaced; the night's records say it is waiting to buy, an order of a replaced revision.", "")]
    [InlineData("EBAY", "EBAY: Home shows it as tonight's new idea; its rule placed no order for it.", "/screens/home")]
    [InlineData("", "Home counts 2 bought in the last 5 trading days; Paper trading lists 1.", "/screens/home")]
    [InlineData("EBAY", "EBAY, Bounce in an uptrend on the S&P 500, placed 20 Nov: Plans draws it waiting to buy and no account holds it", "/screens/tonight")]
    [InlineData("EBAY", "EBAY, Bounce in an uptrend on the S&P 500, placed 20 Nov: Reached today draws it bought and the account says waiting to buy", "/screens/reached")]
    [InlineData("EBAY", "EBAY, the AI stock picker, placed 20 Nov: The AI stock picker draws it not bought and the account says bought", "/screens/judge")]
    [InlineData("", "Home marks an element with a key the read cannot name: half|a key", "/screens/home")]
    [InlineData("", "Account audit: Bounce in an uptrend on the S&P 500 sold EBAY for more shares than it held.", "")]
    public void ALineOfTheProofBlamesThePagesItSaysDrewAStockWrongAndNoOther(string ticker, string words, string blamed)
    {
        string[] screens =
        [
            "/screens/home", "/screens/tonight", "/screens/tonight/2026-11-20", "/screens/tonight/2026-11-19", "/screens/reached", "/screens/judge", "/screens/judge-trades",
            "/screens/paper/rule/pullback", "/screens/paper/orders", "/screens/paper/accounts", "/screens/universe", "/screens/run",
        ];

        Assert.Equal(blamed, string.Join('|', screens.Where(screen => PicksProof.Blames(new PicksProofLine("GSPC", ticker, words), screen)).Order(StringComparer.Ordinal)));
    }

    // The bar as the surface serves it holds each of its parts; with the menu, one of its indices, the search or the light's way to
    // Run taken out, the sweep names the part missing and no other.
    [Fact]
    public async Task TheSweepNamesEachPartOfTheBarTheShellDoesNotDraw()
    {
        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var shell = await client.GetStringAsync(SiteSweep.ShellRoute);

        string Without(string part)
        {
            Assert.Contains(part, shell, StringComparison.Ordinal);

            return shell.Replace(part, "<!-- -->", StringComparison.Ordinal);
        }

        const string Menu = "every page is drawn without its index menu, or with an index missing from it";

        Assert.Empty(SiteSweep.BarMissing(shell));
        Assert.Equal([Menu], SiteSweep.BarMissing(Without("<select id=\"index-menu\"")));
        Assert.Equal([Menu], SiteSweep.BarMissing(Without("<option value=\"600\" data-name=\"")));
        Assert.Equal(["every page is drawn without its search"], SiteSweep.BarMissing(Without("<input id=\"find\"")));
        Assert.Equal(["every page is drawn without the light opening the Run page's list"], SiteSweep.BarMissing(Without("id=\"status-light\" href=\"#/run/\"")));
        Assert.Equal(3, SiteSweep.BarMissing("<html></html>").Count());
    }

    // The light's answer against a list of three rows needing a look.
    [Theory]
    [InlineData(200, "{\"needs\":3,\"words\":\"3 need a look\"}", null)]
    [InlineData(200, "{\"needs\":2,\"words\":\"2 need a look\"}", "the light counts 2 needing a look, and the Run page's list holds 3")]
    [InlineData(200, "{\"words\":\"All running\"}", "the light counts nothing needing a look, and the Run page's list holds 3")]
    [InlineData(200, "<p>no answer</p>", "the light counts nothing needing a look, and the Run page's list holds 3")]
    [InlineData(500, "{\"needs\":3}", "the light answered 500, so every page says it was not read")]
    public void TheSweepHoldsTheLightToTheListItOpens(int status, string said, string? found)
    {
        var list = $"<section class=\"card status-board\" id=\"{MarkRenderer.StatusBoardId}\" data-card=\"{MarkRenderer.StatusBoardId}\" data-rows=\"21\" data-warns=\"3\">";

        Assert.Equal(found, SiteSweep.LightFault(list, status, said));
        Assert.Equal(status == 200 ? "the Run page draws no list for the light to open" : found, SiteSweep.LightFault("<p>the night</p>", status, said));
    }

    // What a page tells the bar's menu: the index its address reads, none where it reads none, and a stock's page the index holding the
    // stock, on the night the page is drawn for.
    [Fact]
    public void TheSweepHoldsThePagesIndexToTheOneItsAddressReadsAndAStocksToItsOwn()
    {
        static string? Told(string address, string? stocksIndex, params string[] words) => SiteSweep.IndexTold(
            new SiteSweep.Drawn(address, string.Empty, string.Empty, 200, string.Concat(words.Select(word => Cards.Universe(Universes.Offered.FirstOrDefault(index => index.Word == word), new Dictionary<string, int>(), SinglePageApp.HomeRoute))), TimeSpan.Zero, true),
            stocksIndex);

        Assert.Null(Told("#/plans?universe=400", null, "400"));
        Assert.Null(Told("#/plans", null, "500"));
        Assert.Equal("it tells the bar's index menu the S&P 500, and it reads the S&P 400", Told("#/plans?universe=400", null, "500"));
        Assert.Equal("it tells the bar's index menu no index, and it reads the S&P 500", Told("#/plans", null));
        Assert.Equal("it tells the bar's index menu the S&P 400 and the S&P 500, and it reads the S&P 400", Told("#/plans?universe=400", null, "400", "500"));

        Assert.Null(Told("#/queue", null));
        Assert.Equal("it tells the bar's index menu the S&P 600, and it reads none", Told("#/queue", null, "600"));

        // An old address is held as the page it opens, and a finding on it names that page.
        Assert.Null(Told("#/account", null, "500"));
        Assert.Null(Told("#/account?universe=600", null, "600"));
        Assert.Equal("it tells the bar's index menu the S&P 500, and it reads the S&P 400", Told("#/tonight?universe=400", null, "500"));
        Assert.Equal(
            ["Paper trading's accounts (#/account)", "The AI stock picker's nights (#/picker/2026-10-02)", "Queue (#/queue)"],
            new[] { "#/account", "#/picker/2026-10-02", "#/queue" }.Select(SiteSweep.NameOf));

        // M1 is in the S&P 400, whichever page of it is open; a stock no index holds tells none and is not held.
        foreach (var page in new[] { "#/chart/M1", "#/chart/M1?interval=weekly", "#/name/M1", "#/name/M1/2026-10-02" })
        {
            Assert.Null(Told(page, "MID", "400"));
            Assert.Equal("it tells the bar's index menu the S&P 500, and M1 is in the S&P 400", Told(page, "MID", "500"));
            Assert.Null(Told(page, null, string.Empty));
        }

        Assert.Equal(("BRK-B", null), SiteSweep.StockOf("#/chart/BRK-B?interval=weekly"));
        Assert.Equal(("M1", new DateOnly(2026, 10, 2)), SiteSweep.StockOf("#/name/M1/2026-10-02"));
        Assert.Null(SiteSweep.StockOf("#/plans?universe=400"));
    }

    // What the Run page's list says of its rows needing a look, the night's own and the short words every page may use left out, and
    // each way a page may draw one: boxed as a warning, or in the list's words.
    [Fact]
    public void TheSweepFindsAWarningOfTheMachinesDrawnOnAnotherPage()
    {
        var run = MarkRenderer.StatusBoard(
        [
            new StatusRow(MorningNotices.StoreNotCopied, "The store was not copied.", "This morning", "Its copy was due at 2:00 am ET. Off.", "Said here until it is done", true, "<p>detail</p>"),
            new StatusRow(StatusScreen.NightKey, StatusScreen.NightWhat, "Night of 5 Oct", "Left unfinished at support and resistance, the step it stopped at", "7:00 pm ET", true, "<p>the night</p>"),
            new StatusRow(StatusScreen.SweepKey, "Every page, checked on Sunday", "Sunday 6 Dec", "Every page held when it was checked.", "On Sunday evening", false, "<p>card</p>"),
        ]);
        var needing = SiteSweep.NeedingALook(run);

        Assert.Equal(["Its copy was due at 2:00 am ET."], needing);
        Assert.Empty(SiteSweep.MachineWarnings("<p>Left unfinished at levels, the step it stopped at. Every page held when it was checked. Off.</p>", needing));
        Assert.Equal(
            ["it draws \"Its copy was due at 2:00 am ET.\", which the Run page's list says of what needs a look"],
            SiteSweep.MachineWarnings("<p>Its <b>copy</b> was due at 2:00 am ET. No copy has started since.</p>", needing));
        Assert.Equal(
            ["it draws the warning \"The upload failed. See the Run page.\", and a warning of the machine's stands on the Run page's list alone"],
            SiteSweep.MachineWarnings("<p>A plan.</p><section class=\"card\" role=\"alert\"><p><b>The upload failed.</b> See the Run page.</p></section>", needing));
        Assert.Empty(SiteSweep.MachineWarnings("<p class=\"own-figures\" role=\"note\">A figure here may be wrong.</p>", needing));
    }

    // One sweep of the main pages over a surface with a fault of each kind planted in it: the search taken out of the shell, a light
    // that counts seven, the S&P 400's Home telling the menu the S&P 600, and Plans drawing a boxed warning. Each is found under its
    // kind on the page it was planted in, nothing else of the bar is, and each kind has a heading and a meaning on the Run page.
    [Fact]
    public async Task ASweepFindsEachFaultPlantedInTheBarAndAWarningPlantedOnAReadingPage()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, mainPages: true, planted: (route, status, body) => Task.FromResult((status, route switch
        {
            SiteSweep.ShellRoute => body.Replace("<input id=\"find\"", "<input id=\"taken-out\"", StringComparison.Ordinal),
            SinglePageApp.LightRoute => SinglePageApp.LightSaid(7),
            "/screens/home?universe=400" => body.Replace("data-page-index=\"400\"", "data-page-index=\"600\"", StringComparison.Ordinal),
            "/screens/tonight" => "<section class=\"card\" role=\"alert\"><p>The store was not copied.</p></section>" + body,
            _ => body,
        })));
        var listed = LookedAt(WebUtility.HtmlDecode(sweep.Pages.Single(page => page.Address == SiteSweepPage(SinglePageApp.RunRoute)).Html)).Count;

        Assert.Equal(
            [
                (SiteSweepResult.Bar, SiteSweep.ShellPage, "every page is drawn without its search"),
                (SiteSweepResult.Bar, SiteSweep.ShellPage, $"the light counts 7 needing a look, and the Run page's list holds {listed}"),
                (SiteSweepResult.Bar, "Home (#/?universe=400)", "it tells the bar's index menu the S&P 600, and it reads the S&P 400"),
                (SiteSweepResult.Warned, "Plans (#/plans)", "it draws the warning \"The store was not copied."),
            ],
            sweep.Findings
                .Where(finding => finding.Kind is SiteSweepResult.Bar or SiteSweepResult.Warned)
                .Select(finding => (finding.Kind, finding.Page, Words: finding.Kind == SiteSweepResult.Warned ? finding.Words[..finding.Words.IndexOf("copied.", StringComparison.Ordinal)] + "copied." : finding.Words))
                .OrderBy(finding => finding.Kind, StringComparer.Ordinal)
                .ThenBy(finding => finding.Page == SiteSweep.ShellPage ? 0 : 1)
                .ThenBy(finding => finding.Words, StringComparer.Ordinal));

        var kept = new SiteSweepResult(new DateOnly(2026, 10, 5), UtcAt("2026-10-06T09:00:00Z"), SiteSweepResult.Found, 66, 900, [.. sweep.Findings.Where(finding => finding.Kind is SiteSweepResult.Bar or SiteSweepResult.Warned)]);

        Assert.Equal([("A page whose bar is wrong", 3), ("A warning on a page for reading", 1)], kept.Grouped().Select(group => (group.Heading, group.Findings.Count)));
    }

    // The lists the bar asks for are no pages: each is read as it was given, a sweep's finding on a page standing beside them.
    [Fact]
    public async Task TheListsTheBarAsksForAreAnsweredAsDataAndCarryNoLine()
    {
        using var store = SweptNight();

        FinishTheNight(store);
        SweepStored(store, NightsSweep(11, SiteSweepResult.Found, Unheld400));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        using var light = JsonDocument.Parse(await client.GetStringAsync(SinglePageApp.LightRoute));
        var (members, stocks) = SearchList(await client.GetStringAsync(SinglePageApp.FindRoute));

        Assert.Equal(1, light.RootElement.GetProperty("needs").GetInt32());
        Assert.Equal(["500", "400", "600"], members.Select(index => index.Index));
        Assert.Contains(("AAA", "Triple A", "500", "2 Oct 2026"), stocks);
    }
}
