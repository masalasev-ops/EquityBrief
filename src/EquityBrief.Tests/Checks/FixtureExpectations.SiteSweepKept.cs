using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: every night's site sweep kept in the store for good, one row a night; a sweep that was not clean said in
// its row of the Run page's list in plain words until a later night's is clean, and sent as one phone message where a topic is
// saved; the Run page listing the last 20 nights' sweeps; and the worker's verb running the read surface's sweep over a
// constructed night and keeping it clean, the step tools/ci.* runs.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public partial class FixtureExpectations
{
    // The step that keeps each night's site sweep, its store and the Run page's list.
    internal static string[] SiteSweepRows =>
    [
        .. ComponentAccess.SiteSweepKeeperRows,
        .. SchemaColumns.SiteSweepStoreRows,
        .. Reading.ReadSurface.SiteSweepScreenRows,
    ];

    static readonly DateOnly SweptOn = new(2026, 11, 27);

    static readonly DateOnly SweptNextOn = new(2026, 11, 30);

    static void SweepListed(TemporaryStore store, DateOnly night) =>
        store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZA', '{night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}', '[]', 0, '{{}}', '[]');");

    // One reach's row of the Run page's list over the sweeps given.
    static StatusRow SweepRow(string reach, params SiteSweepResult[] sweeps) =>
        StatusScreen.Rows(null, [], [], sweeps, DateTimeOffset.UnixEpoch, SessionZones.ResolveSessionZone(SessionZones.UnitedStates)).Single(row => row.Key == StatusScreen.SweepKeyOf(reach));

    // Each group's heading and its counts an index, as a row opens to them.
    static string[] SweepGroups(StatusRow row) =>
        [.. System.Text.RegularExpressions.Regex.Matches(WebUtility.HtmlDecode(row.Detail), "<summary><b>(.*?)</b> <span class=\"muted\">(.*?)</span></summary>").Select(group => group.Groups[1].Value + ": " + group.Groups[2].Value)];

    static string SweepLead(StatusRow row) => System.Text.RegularExpressions.Regex.Match(row.Detail, "<p class=\"sweep-since\" data-lead>(.*?)</p>").Groups[1].Value;

    static async Task<SiteSweepResult?> SweepKeptAsync(TemporaryStore store, DateOnly night, SiteSweepResult? sweep, RecordedNtfy ntfy, string? reach = null)
    {
        if (sweep is not null)
        {
            File.WriteAllText(Path.Combine(store.Root, SiteSweepResult.KeptFile), sweep.Json());
        }

        var phone = new NtfyMessages(new HttpClient(ntfy) { BaseAddress = new Uri(NtfyMessages.Address) }, new NtfyTopic("eb-constructed-sweep"));

        return await new SiteSweepKeeper(FixedClock.At(new DateTimeOffset(night.Year, night.Month, night.Day, 2, 0, 0, TimeSpan.Zero).AddDays(1), SessionZones.UnitedStates), store.DatabaseFile, store.Root, phone).KeepAsync(TextWriter.Null, reach: reach);
    }

    static readonly SiteSweepFinding Unheld = new("Paper trading (#/paper?universe=400)", "S&P 400", string.Empty, SiteSweepResult.Counts, "\"Filled 2\" counts 2 on the S&P 400, and 0 rows of it are drawn under it");

    static readonly SiteSweepFinding Unsized = new("Paper trading (#/paper)", "S&P 500", string.Empty, SiteSweepResult.Tokens, "it draws \"AMZN Sector heavyweights not sized\": an order left not sized");

    // A sweep of 27 Nov that found the S&P 400's filled count over no row and an order left unsized, stored as its row with one
    // phone message; its row of the Run page's list needs a look and opens to the night with every finding, and Home says nothing
    // of it, neither finding being on Home. A clean sweep of 30 Nov kept after it: the row says every page held and nothing more
    // is sent, and it opens to both nights. Worked by hand from the operator's order.
    [Fact]
    public async Task ASweepThatFoundSomethingIsKeptAndSaidInItsRowOfTheRunPagesListUntilALaterNightIsClean()
    {
        using var store = new TemporaryStore().Migrated();
        var ntfy = new RecordedNtfy(HttpStatusCode.OK);

        SweepListed(store, SweptOn);

        var found = new SiteSweepResult(SweptOn, new DateTimeOffset(2026, 11, 28, 3, 0, 0, TimeSpan.Zero), SiteSweepResult.Found, 1204, 31877, [Unheld, Unsized]);

        await SweepKeptAsync(store, SweptOn, found, ntfy);

        Assert.Equal(1, ntfy.Sent);
        Assert.Equal("found|1204|31877|2", Joined(store, "SELECT outcome || '|' || screens || '|' || assertions || '|' || found FROM site_sweep WHERE session_date = '2026-11-27';"));

        using (var host = new Reading.ReadSurface.Host(store.Root))
        using (var client = host.CreateClient())
        {
            var home = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home"));

            Assert.DoesNotContain("drew something wrong", home, StringComparison.Ordinal);
            Assert.DoesNotContain("role=\"alert\"", home, StringComparison.Ordinal);
            Assert.DoesNotContain("data-own-figures", home, StringComparison.Ordinal);

            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.Contains($"<details class=\"sb-row sb-warns\" id=\"status-{StatusScreen.SweepKey}\" data-status-row=\"{StatusScreen.SweepKey}\" data-warns=\"true\" role=\"row\">", run, StringComparison.Ordinal);
            Assert.Contains("<span role=\"cell\" data-cell=\"Last\">Friday 27 Nov, 1,204 pages</span><span role=\"cell\"><b>Some pages drew something wrong when every page was checked on Friday 27 Nov.</b></span>", run, StringComparison.Ordinal);
            Assert.Contains("<p class=\"sweep-since\" data-lead>The sweep of every page found 2 things wrong on 2 pages of the 1,204 it drew.</p>", run, StringComparison.Ordinal);
            Assert.Contains($"id=\"{MarkRenderer.SweepCardId}\" data-card=\"{MarkRenderer.SweepCardId}\" data-nights=\"1\"", run, StringComparison.Ordinal);
            Assert.Contains("<tr data-sweep-night=\"2026-11-27\" data-outcome=\"found\"><td class=\"num\">27 Nov 2026</td><td class=\"num\">27 Nov 2026</td><td>Pages drew something wrong</td><td class=\"r num\">1,204</td><td class=\"r num\">31,877</td><td class=\"r num\">2</td></tr>", run, StringComparison.Ordinal);
            Assert.Contains("<li data-kind=\"token\" data-index=\"S&P 500\" data-as-quoted>Paper trading, S&P 500: it draws \"AMZN Sector heavyweights not sized\": an order left not sized <a href=\"#/paper\">Open the page</a></li>", run, StringComparison.Ordinal);

            // The findings a group a kind, each closed with its heading, its count on each index and what it means, beneath one
            // line saying whether a change has merged since.
            Assert.Contains("<p class=\"sweep-since\" data-merged-since>Whether a change has merged since this sweep is not known: neither it nor its night recorded the build it drew.</p><div class=\"sweep-groups\" data-findings=\"2\"><details class=\"sweep-group\" data-kind=\"count\" data-found=\"1\"><summary><b>A count that does not match its rows</b> <span class=\"muted\">1 on S&P 400</span></summary><p>A page says a number, and the rows drawn beneath it come to a different number.</p><ol class=\"proof-list\"><li data-kind=\"count\" data-index=\"S&P 400\">", run, StringComparison.Ordinal);
            Assert.Contains("</ol></details><details class=\"sweep-group\" data-kind=\"token\" data-found=\"1\"><summary><b>A name from the code shown in place of words</b> <span class=\"muted\">1 on S&P 500</span></summary>", run, StringComparison.Ordinal);
        }

        // 30 Nov's sweep is clean: the row needs no look, nothing is sent and it opens to both nights.
        SweepListed(store, SweptNextOn);
        await SweepKeptAsync(store, SweptNextOn, new SiteSweepResult(SweptNextOn, new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero), SiteSweepResult.Clean, 1210, 31990, []), ntfy);

        Assert.Equal(1, ntfy.Sent);

        using (var host = new Reading.ReadSurface.Host(store.Root))
        using (var client = host.CreateClient())
        {
            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.Contains($"<details class=\"sb-row\" id=\"status-{StatusScreen.SweepKey}\" data-status-row=\"{StatusScreen.SweepKey}\" data-warns=\"false\" role=\"row\">", run, StringComparison.Ordinal);
            Assert.Contains("<span role=\"cell\" data-cell=\"Last\">Monday 30 Nov, 1,210 pages</span><span role=\"cell\">Every page held.</span>", run, StringComparison.Ordinal);
            Assert.DoesNotContain("data-lead", run, StringComparison.Ordinal);
            Assert.Contains($"data-card=\"{MarkRenderer.SweepCardId}\" data-nights=\"2\"", run, StringComparison.Ordinal);
            Assert.True(run.IndexOf("data-sweep-night=\"2026-11-30\" data-outcome=\"clean\"", StringComparison.Ordinal) < run.IndexOf("data-sweep-night=\"2026-11-27\"", StringComparison.Ordinal), "the newest night is listed first");
        }
    }

    // A night whose sweep left no result for it, the file holding the night before's: stored as not run, and its row says the sweep
    // did not run with no finding named.
    [Fact]
    public async Task ANightWhoseSweepLeftNoResultIsKeptAsNotRunAndSaidSo()
    {
        using var store = new TemporaryStore().Migrated();
        var ntfy = new RecordedNtfy(HttpStatusCode.OK);

        SweepListed(store, SweptNextOn);

        var kept = await SweepKeptAsync(store, SweptNextOn, new SiteSweepResult(SweptOn, new DateTimeOffset(2026, 11, 28, 3, 0, 0, TimeSpan.Zero), SiteSweepResult.Clean, 1204, 31877, []), ntfy);

        Assert.Equal((SweptNextOn, SiteSweepResult.NotRun), (kept!.Night, kept.Outcome));
        Assert.Equal(1, ntfy.Sent);

        var row = SweepRow(SiteSweepResult.EveryPage, [.. await new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)).SiteSweepsAsync()]);

        Assert.True(row.Warns);
        Assert.StartsWith("The check of every page did not run on ", row.Found, StringComparison.Ordinal);
        Assert.Equal("The sweep of every page did not run, so nothing says whether each drew its counts, states and links right.", SweepLead(row));
        Assert.Empty(SweepGroups(row));
    }

    // A page past its 3 seconds is slow, not wrong. A night's two slow pages are worded and counted as slow pages; with a fault beside them the fault is said first and each is counted apart; and a night not swept
    // says the pages were not checked, never that one drew something wrong.
    [Fact]
    public void ASlowPageIsCalledSlowAndOnlyAFaultIsSaidToHaveDrawnSomethingWrong()
    {
        var slow = new SiteSweepFinding("A stock's page (#/name/KO)", "S&P 500", string.Empty, SiteSweepResult.Slow, "it took 3.7 seconds to answer, past the 3 allowed");
        var ledger = new SiteSweepFinding("Ledger (#/ledger?family=improving)", "S&P 500", "family=improving", SiteSweepResult.Slow, "it took 3.0 seconds to answer, past the 3 allowed");
        SiteSweepResult Of(string outcome, int screens, params SiteSweepFinding[] findings) => new(new DateOnly(2026, 12, 3), new DateTimeOffset(2026, 12, 4, 7, 0, 0, TimeSpan.Zero), outcome, screens, 15175, findings);

        // What the row says it found, the sentence its card opens on, and each group of its findings by heading and counts.
        (string Found, string Lead, string Groups) Said(SiteSweepResult sweep)
        {
            var row = SweepRow(sweep.Reach, sweep);

            Assert.True(row.Warns);

            return (row.Found, SweepLead(row), string.Join("; ", SweepGroups(row)));
        }

        var both = Of(SiteSweepResult.Found, 3675, slow, ledger);

        Assert.Equal(("Some pages were slow when every page was checked on Friday 4 Dec.", "The sweep of every page found 2 slow pages of the 3,675 it drew.", "A page slower than 3 seconds: 2 on S&P 500"), Said(both));
        Assert.StartsWith("Some pages were slow when every page was checked on Friday 4 Dec.\nThe sweep of every page found 2 slow pages of the 3,675 it drew:\n- A stock's page", both.Message(), StringComparison.Ordinal);
        Assert.Contains("<td>Slow pages</td>", MarkRenderer.SweepCard([both]), StringComparison.Ordinal);

        var mixed = Of(SiteSweepResult.Found, 1204, slow, Unheld);

        Assert.Equal(("Some pages drew something wrong when every page was checked on Friday 4 Dec.", "The sweep of every page found 1 thing wrong on 1 page and 1 slow page of the 1,204 it drew.", "A count that does not match its rows: 1 on S&P 400; A page slower than 3 seconds: 1 on S&P 500"), Said(mixed));
        Assert.Contains("<td>Pages drew something wrong</td>", MarkRenderer.SweepCard([mixed]), StringComparison.Ordinal);

        Assert.Equal(("The check of every page did not run on Friday 4 Dec.", "The sweep of every page did not run, so nothing says whether each drew its counts, states and links right.", string.Empty), Said(Of(SiteSweepResult.NotRun, 0)));

        // The same of the main pages, each sentence naming them and the night they were swept after.
        SiteSweepResult Main(string outcome, int screens, params SiteSweepFinding[] findings) => Of(outcome, screens, findings) with { Reach = SiteSweepResult.MainPages };

        Assert.Equal(("Some main pages were slow after the night of 3 Dec.", "The sweep of the main pages found 2 slow pages of the 66 it drew.", "A page slower than 3 seconds: 2 on S&P 500"), Said(Main(SiteSweepResult.Found, 66, slow, ledger)));
        Assert.Equal(("Some main pages drew something wrong after the night of 3 Dec.", "The sweep of the main pages found 1 thing wrong on 1 page and 1 slow page of the 66 it drew.", "A count that does not match its rows: 1 on S&P 400; A page slower than 3 seconds: 1 on S&P 500"), Said(Main(SiteSweepResult.Found, 66, slow, Unheld)));
        Assert.Equal(("The main pages were not checked after the night of 3 Dec.", "The sweep of the main pages did not run, so nothing says whether each drew its counts, states and links right.", string.Empty), Said(Main(SiteSweepResult.NotRun, 0)));
        Assert.Equal("Every main page held", Main(SiteSweepResult.Clean, 66).Result);
        Assert.Equal("Every page held", Of(SiteSweepResult.Clean, 3675).Result);
    }

    // Run's drawing after the night took 31 seconds and Home's 7.9: a sweep finding nothing else is clean, its row needs no look and
    // counts no finding, and the Run page's card still lists both as information; beside a slow page they are counted nowhere.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    [Fact]
    public void RunsAndTheHomesDrawingTimesAreInformationAndNeverAFinding()
    {
        var run = new SiteSweepFinding("Run (#/run/)", string.Empty, string.Empty, SiteSweepResult.Drawn, "drawn in the background after the night in 31.0 seconds");
        var home = new SiteSweepFinding("Home (#/)", "S&P 500", string.Empty, SiteSweepResult.Drawn, "drawn in the background after the night in 7.9 seconds");
        var slow = new SiteSweepFinding("A stock's page (#/name/KO)", "S&P 500", string.Empty, SiteSweepResult.Slow, "it took 3.7 seconds to answer, past the 3 allowed");
        var clean = new SiteSweepResult(new DateOnly(2026, 12, 9), DateTimeOffset.UnixEpoch, SiteSweepResult.OutcomeOf([run, home]), 3323, 28438, [run, home]);

        Assert.Equal(SiteSweepResult.Clean, clean.Outcome);
        Assert.False(clean.Warns);
        Assert.Empty(clean.Raised);
        Assert.Equal((false, "Every page held."), (SweepRow(SiteSweepResult.EveryPage, clean).Warns, SweepRow(SiteSweepResult.EveryPage, clean).Found));

        var card = WebUtility.HtmlDecode(MarkRenderer.SweepCard([clean]));

        Assert.Contains("<td>Every page held</td><td class=\"r num\">3,323</td><td class=\"r num\">28,438</td><td class=\"r num\">0</td>", card, StringComparison.Ordinal);
        Assert.Contains("<b>How long pages took to draw after the night</b>", card, StringComparison.Ordinal);
        Assert.Contains("Run: drawn in the background after the night in 31.0 seconds", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Everything the sweep of", card, StringComparison.Ordinal);

        var both = new SiteSweepResult(new DateOnly(2026, 12, 9), DateTimeOffset.UnixEpoch, SiteSweepResult.OutcomeOf([slow, run, home]), 3323, 28438, [slow, run, home]);
        var row = SweepRow(SiteSweepResult.EveryPage, both);

        Assert.Equal(SiteSweepResult.Found, both.Outcome);
        Assert.True(row.Warns);
        Assert.Equal("The sweep of every page found 1 slow page of the 3,323 it drew.", SweepLead(row));
        Assert.Equal(["A page slower than 3 seconds: 1 on S&P 500", "How long pages took to draw after the night: 1 on no index, 1 on S&P 500"], SweepGroups(row));
        Assert.DoesNotContain("drawn in the background", row.Found + both.Message(), StringComparison.Ordinal);
        Assert.Contains("data-findings=\"1\"", row.Detail, StringComparison.Ordinal);
    }

    // A sweep of the main pages and one of every page that each found a slow page: what a slow page is stands on Run once, in the card
    // drawn first, and behind the other's heading. Where every page was checked again since, the main pages' row needs no look and
    // is drawn second.
    // see: A repeated explanation is said once and a grouped row opens to every row it holds
    [Fact]
    public void WhatAKindOfFindingMeansIsSaidOnRunOnceHoweverManySweepsFoundIt()
    {
        var means = SiteSweepResult.GroupWords.Single(words => words.Kind == SiteSweepResult.Slow).Means;
        var slow = new SiteSweepFinding("A stock's page (#/name/KO)", "S&P 500", string.Empty, SiteSweepResult.Slow, "it took 3.7 seconds to answer, past the 3 allowed");

        SiteSweepResult Of(int night, string reach, SiteSweepFinding found) =>
            new(new DateOnly(2026, 12, night), new DateTimeOffset(2026, 12, night + 1, 7, 0, 0, TimeSpan.Zero), SiteSweepResult.Found, 66, 15175, [found]) { Reach = reach };

        (string Key, int Said, int Hovers)[] Told(params SiteSweepResult[] sweeps) =>
        [
            .. StatusScreen.Rows(null, [], [], sweeps, DateTimeOffset.UnixEpoch, SessionZones.ResolveSessionZone(SessionZones.UnitedStates))
                .Where(row => row.Key == StatusScreen.SweepKeyOf(SiteSweepResult.MainPages) || row.Key == StatusScreen.SweepKeyOf(SiteSweepResult.EveryPage))
                .Select(row => (row.Key, row.Detail.Split($"<p>{means}</p>").Length - 1, row.Detail.Split($"<b title=\"{means}\">").Length - 1)),
        ];

        var (main, every) = (StatusScreen.SweepKeyOf(SiteSweepResult.MainPages), StatusScreen.SweepKeyOf(SiteSweepResult.EveryPage));

        Assert.Equal(
            [(main, 1, 0), (every, 0, 1)],
            Told(Of(3, SiteSweepResult.EveryPage, slow), Of(4, SiteSweepResult.MainPages, slow)));
        Assert.Equal(
            [(every, 1, 0), (main, 0, 1)],
            Told(Of(3, SiteSweepResult.MainPages, slow), Of(4, SiteSweepResult.EveryPage, slow)));
    }

    // Whether a change has merged since a sweep, by the commit it drew against the one the surface runs: the same saying none has,
    // a different one naming both and the sweep that answers it next, and either unrecorded saying it is not known. A surface
    // built in the folder of nights is of the commit its copy's folder names.
    // see: The Run page draws the sweep's findings grouped by kind with whether a change has merged since, and its banner only each group's heading and counts
    [Fact]
    public void WhetherAChangeHasMergedSinceASweepIsReadFromTheTwoBuilds()
    {
        const string swept = "built from 0148754e, the checkout's commit";

        Assert.Equal("No change has merged since this sweep: the app runs the build the sweep drew.", StatusScreen.MergedSince(swept, "0148754e2df1143200000000000000000000abcd"));
        Assert.Equal("A change has merged since this sweep: it drew the build of commit 0148754, and the app now runs 427f622. The next night's sweep says whether each group still stands.", StatusScreen.MergedSince(swept, "427f622f00000000000000000000000000000000", SiteSweepResult.MainPages));
        Assert.Equal("A change has merged since this sweep: it drew the build of commit 0148754, and the app now runs 427f622. The next sweep of every page says whether each group still stands.", StatusScreen.MergedSince(swept, "427f622f00000000000000000000000000000000"));
        Assert.Equal("0148754e2df1", StatusScreen.BuildAt(@"E:\Stock Analysis\data\nights\0148754e2df1\src\EquityBrief.Api\bin\Release\net10.0\"));
        Assert.Null(StatusScreen.BuildAt("/Users/operator/EquityBrief/src/EquityBrief.Api/bin/Release/net10.0/"));
        Assert.Equal("Whether a change has merged since this sweep is not known: neither it nor its night recorded the build it drew.", StatusScreen.MergedSince(null, "427f622f"));
        Assert.Equal("Whether a change has merged since this sweep is not known: this app does not record the build it runs.", StatusScreen.MergedSince(swept, null));
    }

    // The table takes inserts alone: a kept sweep is never written over or removed.
    [Fact]
    public async Task AKeptSiteSweepIsNeverWrittenOverOrRemoved()
    {
        using var store = new TemporaryStore().Migrated();

        SweepListed(store, SweptOn);
        await SweepKeptAsync(store, SweptOn, new SiteSweepResult(SweptOn, new DateTimeOffset(2026, 11, 28, 3, 0, 0, TimeSpan.Zero), SiteSweepResult.Clean, 1, 1, []), new RecordedNtfy(HttpStatusCode.OK));

        Assert.Throws<SqliteException>(() => store.Execute("UPDATE site_sweep SET outcome = 'found';"));
        Assert.Throws<SqliteException>(() => store.Execute("DELETE FROM site_sweep;"));
    }

    // The step tools/ci.* runs: the worker's own build, run with the sweep's verb over the suite's constructed night as Sunday's job
    // runs it, starts the read surface built beside it, which sweeps every page inside its own process and keeps its result, and
    // the worker stores it as a row, clean, reaching every page, with its run log row. No phone topic is handed to it.
    [Fact]
    public void TheWorkersSweepOverTheConstructedNightIsKeptClean()
    {
        using var store = Reading.ReadSurface.SweptNight();
        var dotnet = Shell.Locate("dotnet");
        var worker = Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll");

        Assert.NotNull(dotnet);
        Assert.True(File.Exists(worker), $"No worker assembly at {worker}.");
        Assert.NotNull(SiteSweepKeeper.SurfaceBeside(Path.GetDirectoryName(worker)!));

        var environment = store.WorkerEnvironment();

        environment[NtfyTopic.SettingName.Replace(":", "__", StringComparison.Ordinal)] = string.Empty;

        var ran = Shell.Run(dotnet!, [worker, SiteSweepKeeper.Stage, SiteSweepResult.NightsFlag], store.Root, environment);
        var said = ran.StandardOutput + ran.StandardError;

        Assert.True(ran.ExitCode == 0, said[Math.Max(0, said.Length - 6000)..]);
        Assert.Contains($"{SiteSweep.Verb}: 2026-10-05 {SiteSweepResult.Clean}, ", said, StringComparison.Ordinal);
        Assert.Contains($"{SiteSweep.Verb}: 21 presses made, the slowest ", said, StringComparison.Ordinal);

        // No surface of the operator's serves the suite's store, so the sweep found no redraw to wait for and kept that line.
        // see: The sweep times no page until every redraw of the operator's surface has ended, and states when that redraw ended
        Assert.Matches($"{SiteSweep.Verb}: {SiteSweepResult.Drawn}: .*no redraw of the pages you open was going when the sweep began at \\d{{1,2}}:\\d{{2}} [ap]m ET on ", said);

        // Past picks' pages gone.
        var row = Joined(store, "SELECT reach || '|' || outcome || '|' || found || '|' || (screens > 200) || '|' || (assertions > 1200) FROM site_sweep WHERE session_date = '2026-10-05';");

        Assert.Equal("every page|clean|0|1|1", row);
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM site_sweep, json_each(site_sweep.findings) WHERE session_date = '2026-10-05' AND json_extract(json_each.value, '$.page') = '{SiteSweep.RedrawPage}' AND json_extract(json_each.value, '$.kind') = '{SiteSweepResult.Drawn}';"));
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{SiteSweepKeeper.Stage}';"));

        // The counts the entry states, printed where the step's output shows them.
        Console.WriteLine(said.Split('\n').Last(line => line.StartsWith(SiteSweep.Verb + ": 2026-10-05", StringComparison.Ordinal)));
    }

    // The work after the night as the night starts it, from a copy of the worker alone under the data root, which holds no read
    // surface beside it: the surface is the one in the newest night's copy, found by the commit the night's script wrote, and the
    // process proves the pages and sweeps them on it once it has written the night's order changes, with no surface serving to
    // wait for. The night of 3 Dec 2026 proved them before the order changes and would have swept nothing.
    // see: The picks proof and the site sweep run from the picker's process once the order changes are written, on the read surface of the newest night's copy
    // see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
    [Fact]
    public void TheWorkAfterTheNightProvesThePagesAndSweepsThemOnTheNightsSurfaceOnceTheOrderChangesAreWritten()
    {
        using var store = Reading.ReadSurface.SweptNight();
        var dotnet = Shell.Locate("dotnet");
        const string Commit = "0123456789abcdef0123456789abcdef01234567";
        var picker = Path.Combine(store.Root, EquityBrief.Core.Research.WorkerDrainLauncher.CopiesFolder, "constructed");
        var surface = Path.Combine(store.Root, EquityBrief.Core.Configuration.NightBuild.CopiesFolder, Commit[..12], "src", "EquityBrief.Api", "bin", "Release", Repository.Framework);

        static void Copy(string from, string to)
        {
            foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(to, Path.GetRelativePath(from, file));

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        }

        Copy(Path.GetDirectoryName(Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll"))!, picker);
        Copy(Path.GetDirectoryName(Repository.BuildOutput("EquityBrief.Api", "EquityBrief.Api.dll"))!, surface);

        // A commit file naming no copy finds no surface, and the one naming the night's copy finds its own.
        File.WriteAllText(Path.Combine(store.Root, "night.build"), "fedcba9876543210fedcba9876543210fedcba98\n");
        Assert.Null(SiteSweepKeeper.SurfaceFor(picker, store.Root));
        File.WriteAllText(Path.Combine(store.Root, "night.build"), Commit + "\n");
        Assert.Null(SiteSweepKeeper.SurfaceBeside(picker));
        Assert.Equal(surface, SiteSweepKeeper.SurfaceFor(picker, store.Root));

        store.Execute("INSERT INTO ledger_reading (index_code, session_date, ticker, readings, pin) VALUES ('GSPC', '2026-10-05', 'ZZZ', '{}', 'constructed');");

        // No phone message is sent, and it carries the scheduler's mark as the night's script hands it on, so it is held to no
        // half of the cores as a run started by hand is.
        var environment = store.WorkerEnvironment();

        environment[NtfyTopic.SettingName.Replace(":", "__", StringComparison.Ordinal)] = string.Empty;
        environment[EquityBrief.Core.Configuration.HandRuns.StartedByKey] = EquityBrief.Core.Configuration.HandRuns.Scheduler;

        // What names itself under the data root while the process goes, read as the operator's surface reads it before a redraw.
        using var ended = new CancellationTokenSource();
        var named = new HashSet<string>(StringComparer.Ordinal);
        var delayed = true;
        var watching = new Thread(() =>
        {
            while (!ended.IsCancellationRequested)
            {
                var held = EquityBrief.Core.Configuration.RunningWork.Held(store.Root);

                named.UnionWith(held.Select(run => run.Verb));
                delayed &= held.Count == 0 || EquityBrief.Core.Configuration.RunningWork.DelaysTheRedraw(store.Root) || EquityBrief.Core.Configuration.RunningWork.Held(store.Root).Count == 0;
                Thread.Sleep(100);
            }
        });

        watching.Start();

        var ran = Shell.Run(dotnet!, [Path.Combine(picker, "EquityBrief.Worker.dll"), "after-night", "--session", "2026-10-05"], store.Root, environment);
        var said = ran.StandardOutput + ran.StandardError;

        ended.Cancel();
        watching.Join();

        Assert.True(ran.ExitCode == 0, said[Math.Max(0, said.Length - 6000)..]);

        // The work after the night and the surface's proof and sweep beneath it, each held while it went and none after.
        Assert.Equal(["after-night", "picks-proof", "site-sweep"], named.Order(StringComparer.Ordinal));
        Assert.True(delayed, "a run went that a redraw would not have waited for");
        Assert.Empty(EquityBrief.Core.Configuration.RunningWork.Held(store.Root));

        // Each kept as the night's row, worked by the surface and not as not run, the order changes first, then the proof, then
        // the sweep.
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM picks_proof WHERE session_date = '2026-10-05' AND outcome <> '{PicksProofResult.NotRun}';"));
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM site_sweep WHERE session_date = '2026-10-05' AND outcome <> '{SiteSweepResult.NotRun}';"));

        // It swept the main pages and no other, made no press, and its run log row names the build its copy's folder names.
        // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
        Assert.Equal("main pages|1", Joined(store, "SELECT reach || '|' || (screens BETWEEN 51 AND 88) FROM site_sweep;"));
        Assert.DoesNotContain(" presses made", said, StringComparison.Ordinal);
        Assert.EndsWith(", " + SiteSweepResult.BuiltFrom + Commit[..12], Joined(store, $"SELECT detail FROM run_log WHERE stage = '{SiteSweepKeeper.Stage}';"), StringComparison.Ordinal);
        Assert.Equal(
            "1",
            Joined(store, "SELECT (SELECT MAX(written_at) FROM order_change WHERE session_date = '2026-10-05') <= (SELECT worked_at FROM picks_proof) AND (SELECT kept_at FROM picks_proof) <= (SELECT worked_at FROM site_sweep);"));
    }

    // The sweep and the proof by hand as RUNBOOK gives them. The sweep of every page is one command, the script building the
    // worker and the surface of main's commit in a copy of its own, and Sunday's task runs the same script. The proof runs the
    // surface built beside the worker, whose own run builds the worker alone, and a Debug surface refuses the operator's store,
    // so it runs in Release with the surface's Release build just before it. A sweep by hand once swept a surface built before
    // the merge it was run to check.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    [Fact]
    public void TheSweepByHandIsOneCommandAndTheProofByHandBuildsTheSurfaceFirstAndRunsInRelease()
    {
        var runbook = Corpus.Read("docs/RUNBOOK.md");
        var runs = System.Text.RegularExpressions.Regex.Matches(runbook, @"dotnet\s+run\s+(?:--no-build\s+)?--project\s+src/EquityBrief\.Worker(?<flags>[^`\n]*?)\s+--\s+(?<verb>site-sweep|picks-proof)\b");

        Assert.Equal(["picks-proof"], runs.Select(run => run.Groups["verb"].Value).Order(StringComparer.Ordinal));
        Assert.Contains("```\ntools/site-sweep.ps1\n```", runbook, StringComparison.Ordinal);
        Assert.Contains("tools\\scheduled.ps1' site-sweep --nights", runbook, StringComparison.Ordinal);
        Assert.True(File.Exists(Repository.Tool(SiteSweepKeeper.Stage)), "the scheduler's script runs the script of the sweep's name where one stands beside it");

        foreach (System.Text.RegularExpressions.Match run in runs)
        {
            Assert.Matches(@"(?:^|\s)-c\s+Release(?:\s|$)", run.Groups["flags"].Value);
            Assert.Matches(@"dotnet\s+build\s+src/EquityBrief\.Api\s+-c\s+Release", runbook[Math.Max(0, run.Index - 200)..run.Index]);
        }
    }
}
