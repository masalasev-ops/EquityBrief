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

// fixture-expectations: from 24.56 every night's site sweep kept in the store for good, one row a night; a sweep that was not
// clean said at the top of Home and the Run page in plain words until a later night's is clean, and sent as one phone message
// where a topic is saved; the Run page listing the last 20 nights' sweeps; and the worker's verb running the read surface's
// sweep over a constructed night and keeping it clean, the step tools/ci.* runs.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public partial class FixtureExpectations
{
    // The step that keeps each night's site sweep, its store, Home's banner and the Run page's list.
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

    static async Task<SiteSweepResult?> SweepKeptAsync(TemporaryStore store, DateOnly night, SiteSweepResult? sweep, RecordedNtfy ntfy)
    {
        if (sweep is not null)
        {
            File.WriteAllText(Path.Combine(store.Root, SiteSweepResult.KeptFile), sweep.Json());
        }

        var phone = new NtfyMessages(new HttpClient(ntfy) { BaseAddress = new Uri(NtfyMessages.Address) }, new NtfyTopic("eb-constructed-sweep"));

        return await new SiteSweepKeeper(FixedClock.At(new DateTimeOffset(night.Year, night.Month, night.Day, 2, 0, 0, TimeSpan.Zero).AddDays(1), SessionZones.UnitedStates), store.DatabaseFile, store.Root, phone).KeepAsync(TextWriter.Null);
    }

    static readonly SiteSweepFinding Unheld = new("Paper trading (#/paper?universe=400)", "S&P 400", string.Empty, SiteSweepResult.Counts, "\"Filled 2\" counts 2 on the S&P 400, and 0 rows of it are drawn under it");

    static readonly SiteSweepFinding Unsized = new("Paper trading (#/paper)", "S&P 500", string.Empty, SiteSweepResult.Tokens, "it draws \"AMZN Sector heavyweights not sized\": an order left not sized");

    // A sweep of 27 Nov that found the S&P 400's filled count over no row and an order left unsized, stored as its row with one
    // phone message; Home and the Run page open on the banner naming both beneath the proof's place, and the Run page lists the
    // night with every finding. A clean sweep of 30 Nov kept after it: the banner leaves both pages and nothing more is sent,
    // and the Run page lists both nights. Worked by hand from the operator's order.
    [Fact]
    public async Task ASweepThatFoundSomethingIsKeptAndSaidAtTheTopOfHomeAndTheRunPageUntilALaterNightIsClean()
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
            foreach (var route in new[] { "/screens/home", "/screens/run" })
            {
                var page = WebUtility.HtmlDecode(await client.GetStringAsync(route));

                Assert.StartsWith("<section class=\"proof-banner\" role=\"alert\" data-sweep-banner data-night=\"2026-11-27\" data-outcome=\"found\" data-found=\"2\">", page, StringComparison.Ordinal);
                Assert.Contains("<p><b>Some pages drew something wrong after last night's run.</b> The sweep found 2 things wrong on 2 pages of the 1,204 it drew:</p><ul><li data-kind=\"count\">A count that does not match its rows: 1 on S&P 400</li><li data-kind=\"token\">A name from the code shown in place of words: 1 on S&P 500</li></ul>", page, StringComparison.Ordinal);
                Assert.Contains($"<p><a href=\"{MarkRenderer.StatusRowAddress(SinglePageApp.RunRoute, StatusScreen.SweepKey)}\">See the Run page for the full list.</a></p></section>", page, StringComparison.Ordinal);
            }

            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.Contains($"id=\"{MarkRenderer.SweepCardId}\" data-card=\"{MarkRenderer.SweepCardId}\" data-nights=\"1\"", run, StringComparison.Ordinal);
            Assert.Contains("<tr data-sweep-night=\"2026-11-27\" data-outcome=\"found\"><td class=\"num\">27 Nov 2026</td><td>Pages drew something wrong</td><td class=\"r num\">1,204</td><td class=\"r num\">31,877</td><td class=\"r num\">2</td></tr>", run, StringComparison.Ordinal);
            Assert.Contains("<li data-kind=\"token\" data-index=\"S&P 500\">Paper trading (#/paper), S&P 500: it draws \"AMZN Sector heavyweights not sized\": an order left not sized</li>", run, StringComparison.Ordinal);

            // The findings a group a kind, each closed with its heading, its count on each index and what it means, beneath one
            // line saying whether a change has merged since.
            Assert.Contains("<p class=\"sweep-since\" data-merged-since>Whether a change has merged since this sweep is not known: its night did not record the build it ran.</p><div class=\"sweep-groups\" data-findings=\"2\"><details class=\"sweep-group\" data-kind=\"count\" data-found=\"1\"><summary><b>A count that does not match its rows</b> <span class=\"muted\">1 on S&P 400</span></summary><p>A page says a number, and the rows drawn beneath it come to a different number.</p><ol class=\"proof-list\"><li data-kind=\"count\" data-index=\"S&P 400\">", run, StringComparison.Ordinal);
            Assert.Contains("</ol></details><details class=\"sweep-group\" data-kind=\"token\" data-found=\"1\"><summary><b>A name from the code shown in place of words</b> <span class=\"muted\">1 on S&P 500</span></summary>", run, StringComparison.Ordinal);
        }

        // 30 Nov's sweep is clean: the banner leaves, nothing is sent and the Run page lists both nights.
        SweepListed(store, SweptNextOn);
        await SweepKeptAsync(store, SweptNextOn, new SiteSweepResult(SweptNextOn, new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero), SiteSweepResult.Clean, 1210, 31990, []), ntfy);

        Assert.Equal(1, ntfy.Sent);

        using (var host = new Reading.ReadSurface.Host(store.Root))
        using (var client = host.CreateClient())
        {
            Assert.DoesNotContain("data-sweep-banner", await client.GetStringAsync("/screens/home"), StringComparison.Ordinal);

            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.DoesNotContain("data-sweep-banner", run, StringComparison.Ordinal);
            Assert.Contains($"data-card=\"{MarkRenderer.SweepCardId}\" data-nights=\"2\"", run, StringComparison.Ordinal);
            Assert.True(run.IndexOf("data-sweep-night=\"2026-11-30\" data-outcome=\"clean\"", StringComparison.Ordinal) < run.IndexOf("data-sweep-night=\"2026-11-27\"", StringComparison.Ordinal), "the newest night is listed first");
        }
    }

    // A night whose sweep left no result for it, the file holding the night before's: stored as not run, and the banner says the
    // sweep did not run with no finding named.
    [Fact]
    public async Task ANightWhoseSweepLeftNoResultIsKeptAsNotRunAndSaidSo()
    {
        using var store = new TemporaryStore().Migrated();
        var ntfy = new RecordedNtfy(HttpStatusCode.OK);

        SweepListed(store, SweptNextOn);

        var kept = await SweepKeptAsync(store, SweptNextOn, new SiteSweepResult(SweptOn, new DateTimeOffset(2026, 11, 28, 3, 0, 0, TimeSpan.Zero), SiteSweepResult.Clean, 1204, 31877, []), ntfy);

        Assert.Equal((SweptNextOn, SiteSweepResult.NotRun), (kept!.Night, kept.Outcome));
        Assert.Equal(1, ntfy.Sent);

        var banner = MarkRenderer.SweepBanner(await new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)).SiteSweepsAsync(), SinglePageApp.RunRoute);

        Assert.Contains("Last night's sweep of the pages did not run, so nothing says whether every page drew its counts, states and links right.", WebUtility.HtmlDecode(banner), StringComparison.Ordinal);
        Assert.DoesNotContain("<ul>", banner, StringComparison.Ordinal);
    }

    // A page past its 3 seconds is slow, not wrong. A night's two slow pages are worded and counted as slow pages; with a fault beside them the fault is said first and each is counted apart; and a night not swept
    // says the pages were not checked, never that one drew something wrong.
    [Fact]
    public void ASlowPageIsCalledSlowAndOnlyAFaultIsSaidToHaveDrawnSomethingWrong()
    {
        var slow = new SiteSweepFinding("A stock's page (#/name/KO)", "S&P 500", string.Empty, SiteSweepResult.Slow, "it took 3.7 seconds to answer, past the 3 allowed");
        var ledger = new SiteSweepFinding("Ledger (#/ledger?family=improving)", "S&P 500", "family=improving", SiteSweepResult.Slow, "it took 3.0 seconds to answer, past the 3 allowed");
        SiteSweepResult Of(string outcome, int screens, params SiteSweepFinding[] findings) => new(new DateOnly(2026, 12, 3), DateTimeOffset.UnixEpoch, outcome, screens, 15175, findings);
        string Banner(SiteSweepResult sweep) => WebUtility.HtmlDecode(MarkRenderer.SweepBanner([sweep], SinglePageApp.RunRoute));

        var both = Of(SiteSweepResult.Found, 3675, slow, ledger);

        Assert.Contains("<p><b>Some pages were slow after last night's run.</b> The sweep found 2 slow pages of the 3,675 it drew:</p><ul><li data-kind=\"time\">A page slower than 3 seconds: 2 on S&P 500</li></ul>", Banner(both), StringComparison.Ordinal);
        Assert.DoesNotContain("wrong", Banner(both), StringComparison.Ordinal);
        Assert.StartsWith("Some pages were slow after last night's run.\nThe sweep found 2 slow pages of the 3,675 it drew:\n- A stock's page", both.Message(), StringComparison.Ordinal);
        Assert.Contains("<td>Slow pages</td>", MarkRenderer.SweepCard([both]), StringComparison.Ordinal);

        var mixed = Of(SiteSweepResult.Found, 1204, slow, Unheld);

        Assert.Contains("<p><b>Some pages drew something wrong after last night's run.</b> The sweep found 1 thing wrong on 1 page and 1 slow page of the 1,204 it drew:</p><ul><li data-kind=\"count\">A count that does not match its rows: 1 on S&P 400</li><li data-kind=\"time\">", Banner(mixed), StringComparison.Ordinal);
        Assert.Contains("<td>Pages drew something wrong</td>", MarkRenderer.SweepCard([mixed]), StringComparison.Ordinal);

        Assert.Contains("<p><b>The pages were not checked after last night's run.</b> Last night's sweep of the pages did not run", Banner(Of(SiteSweepResult.NotRun, 0)), StringComparison.Ordinal);
    }

    // Run's drawing after the night took 31 seconds and Home's 7.9: a sweep finding nothing else is clean, draws no banner and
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
        Assert.Equal(string.Empty, MarkRenderer.SweepBanner([clean], SinglePageApp.RunRoute));

        var card = WebUtility.HtmlDecode(MarkRenderer.SweepCard([clean]));

        Assert.Contains("<td>Every page held</td><td class=\"r num\">3,323</td><td class=\"r num\">28,438</td><td class=\"r num\">0</td>", card, StringComparison.Ordinal);
        Assert.Contains("<b>How long Run and each Home took to draw after the night</b>", card, StringComparison.Ordinal);
        Assert.Contains("Run (#/run/): drawn in the background after the night in 31.0 seconds", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Everything the sweep of", card, StringComparison.Ordinal);

        var both = new SiteSweepResult(new DateOnly(2026, 12, 9), DateTimeOffset.UnixEpoch, SiteSweepResult.OutcomeOf([slow, run, home]), 3323, 28438, [slow, run, home]);
        var banner = WebUtility.HtmlDecode(MarkRenderer.SweepBanner([both], SinglePageApp.RunRoute));

        Assert.Equal(SiteSweepResult.Found, both.Outcome);
        Assert.Contains("The sweep found 1 slow page of the 3,323 it drew:</p><ul><li data-kind=\"time\">A page slower than 3 seconds: 1 on S&P 500</li></ul>", banner, StringComparison.Ordinal);
        Assert.DoesNotContain("drawn in the background", banner + both.Message(), StringComparison.Ordinal);
        Assert.Contains("data-found=\"1\"", banner, StringComparison.Ordinal);
    }

    // Whether a change has merged since a sweep, by the commit its night recorded against the one the surface runs: the same
    // saying none has, a different one naming both, and either unrecorded saying it is not known.
    // see: The Run page draws the sweep's findings grouped by kind with whether a change has merged since, and its banner only each group's heading and counts
    [Fact]
    public void WhetherAChangeHasMergedSinceASweepIsReadFromTheTwoBuilds()
    {
        const string swept = "built from 0148754e, the checkout's commit";

        Assert.Equal("No change has merged since this sweep: the app runs the build the sweep drew.", StatusScreen.MergedSince(swept, "0148754e2df1143200000000000000000000abcd"));
        Assert.Equal("A change has merged since this sweep: it drew the build of commit 0148754, and the app now runs 427f622. The next night's sweep says whether each group still stands.", StatusScreen.MergedSince(swept, "427f622f00000000000000000000000000000000"));
        Assert.Equal("Whether a change has merged since this sweep is not known: its night did not record the build it ran.", StatusScreen.MergedSince(null, "427f622f"));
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

    // The step tools/ci.* runs: the worker's own build, run with the sweep's verb over the suite's constructed night, starts the
    // read surface built beside it, which sweeps every screen inside its own process and keeps its result, and the worker
    // stores it as the night's row, clean, with its run log row. No phone topic is handed to it.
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

        var ran = Shell.Run(dotnet!, [worker, SiteSweepKeeper.Stage], store.Root, environment);
        var said = ran.StandardOutput + ran.StandardError;

        Assert.True(ran.ExitCode == 0, said[Math.Max(0, said.Length - 6000)..]);
        Assert.Contains($"{SiteSweep.Verb}: 2026-10-05 {SiteSweepResult.Clean}, ", said, StringComparison.Ordinal);
        Assert.Contains($"{SiteSweep.Verb}: 17 presses made, the slowest ", said, StringComparison.Ordinal);

        // Past picks' pages gone.
        var row = Joined(store, "SELECT outcome || '|' || found || '|' || (screens > 200) || '|' || (assertions > 1200) FROM site_sweep WHERE session_date = '2026-10-05';");

        Assert.Equal("clean|0|1|1", row);
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{SiteSweepKeeper.Stage}';"));

        // The counts the entry states, printed where the step's output shows them.
        Console.WriteLine(said.Split('\n').Last(line => line.StartsWith(SiteSweep.Verb + ": 2026-10-05", StringComparison.Ordinal)));
    }

    // The AI stock picker's process as the night starts it, from a copy of the worker alone under the data root, which holds no
    // read surface beside it: the surface is the one in the newest night's copy, found by the commit the night's script wrote,
    // and the process proves the pages and sweeps them on it once it has written the night's order changes, even where the local
    // model is refused. The night of 3 Dec 2026 proved them before the order changes and would have swept nothing.
    // see: The picks proof and the site sweep run from the picker's process once the order changes are written, on the read surface of the newest night's copy
    [Fact]
    public void ThePickersProcessProvesThePagesAndSweepsThemOnTheNightsSurfaceOnceTheOrderChangesAreWritten()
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

        // A setting the local lane no longer reads, so the model is refused before anything asks it.
        var environment = store.WorkerEnvironment();

        environment[NtfyTopic.SettingName.Replace(":", "__", StringComparison.Ordinal)] = string.Empty;
        environment[LocalModelSettings.Section.Replace(":", "__", StringComparison.Ordinal) + "__BaseAddress"] = "http://127.0.0.1:9/";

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

        var ran = Shell.Run(dotnet!, [Path.Combine(picker, "EquityBrief.Worker.dll"), "judge-pick", "--session", "2026-10-05"], store.Root, environment);
        var said = ran.StandardOutput + ran.StandardError;

        ended.Cancel();
        watching.Join();

        Assert.True(ran.ExitCode == 1 && said.Contains("the lane no longer reads it", StringComparison.Ordinal), said[Math.Max(0, said.Length - 6000)..]);

        // The picker's own run and the surface's proof and sweep beneath it, each held while it went and none after.
        Assert.Equal(["judge-pick", "picks-proof", "site-sweep"], named.Order(StringComparer.Ordinal));
        Assert.True(delayed, "a run went that a redraw would not have waited for");
        Assert.Empty(EquityBrief.Core.Configuration.RunningWork.Held(store.Root));

        // Each kept as the night's row, worked by the surface and not as not run, the order changes first, then the proof, then
        // the sweep.
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM picks_proof WHERE session_date = '2026-10-05' AND outcome <> '{PicksProofResult.NotRun}';"));
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM site_sweep WHERE session_date = '2026-10-05' AND outcome <> '{SiteSweepResult.NotRun}';"));
        Assert.Equal(
            "1",
            Joined(store, "SELECT (SELECT MAX(written_at) FROM order_change WHERE session_date = '2026-10-05') <= (SELECT worked_at FROM picks_proof) AND (SELECT kept_at FROM picks_proof) <= (SELECT worked_at FROM site_sweep);"));
    }

    // The sweep and the proof by hand as RUNBOOK gives them. The worker runs the surface built beside it, its own run builds the
    // worker alone, and a Debug surface refuses the operator's store, so each command running either verb on the worker runs in
    // Release with the surface's Release build just before it. A sweep by hand once swept a surface built before the merge it was
    // run to check.
    // see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
    [Fact]
    public void TheSweepAndTheProofByHandBuildTheSurfaceFirstAndRunInRelease()
    {
        var runbook = Corpus.Read("docs/RUNBOOK.md");
        var runs = System.Text.RegularExpressions.Regex.Matches(runbook, @"dotnet\s+run\s+(?:--no-build\s+)?--project\s+src/EquityBrief\.Worker(?<flags>[^`\n]*?)\s+--\s+(?<verb>site-sweep|picks-proof)\b");

        Assert.Equal(["picks-proof", "site-sweep"], runs.Select(run => run.Groups["verb"].Value).Order(StringComparer.Ordinal));

        foreach (System.Text.RegularExpressions.Match run in runs)
        {
            Assert.Matches(@"(?:^|\s)-c\s+Release(?:\s|$)", run.Groups["flags"].Value);
            Assert.Matches(@"dotnet\s+build\s+src/EquityBrief\.Api\s+-c\s+Release", runbook[Math.Max(0, run.Index - 200)..run.Index]);
        }
    }
}
