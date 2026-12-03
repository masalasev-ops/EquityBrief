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
                Assert.Contains("<p><b>Some pages drew something wrong after last night's run.</b> The sweep found 2 things wrong on 2 pages of the 1,204 it drew:</p><ul><li>Paper trading (#/paper?universe=400), S&P 400: \"Filled 2\" counts 2 on the S&P 400, and 0 rows of it are drawn under it</li><li>Paper trading (#/paper), S&P 500: it draws \"AMZN Sector heavyweights not sized\": an order left not sized</li></ul>", page, StringComparison.Ordinal);
                Assert.Contains($"<p><a href=\"{SinglePageApp.RunRoute}\">See the Run page for the full list.</a></p></section>", page, StringComparison.Ordinal);
            }

            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.Contains($"id=\"{MarkRenderer.SweepCardId}\" data-card=\"{MarkRenderer.SweepCardId}\" data-nights=\"1\"", run, StringComparison.Ordinal);
            Assert.Contains("<tr data-sweep-night=\"2026-11-27\" data-outcome=\"found\"><td class=\"num\">27 Nov 2026</td><td>Pages drew something wrong</td><td class=\"r num\">1,204</td><td class=\"r num\">31,877</td><td class=\"r num\">2</td></tr>", run, StringComparison.Ordinal);
            Assert.Contains("<li data-kind=\"token\" data-index=\"S&P 500\">Paper trading (#/paper), S&P 500: it draws \"AMZN Sector heavyweights not sized\": an order left not sized</li>", run, StringComparison.Ordinal);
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

        var row = Joined(store, "SELECT outcome || '|' || found || '|' || (screens > 500) || '|' || (assertions > 10000) FROM site_sweep WHERE session_date = '2026-10-05';");

        Assert.Equal("clean|0|1|1", row);
        Assert.Equal("1", Joined(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{SiteSweepKeeper.Stage}';"));

        // The counts the entry states, printed where the step's output shows them.
        Console.WriteLine(said.Split('\n').Last(line => line.StartsWith(SiteSweep.Verb + ": 2026-10-05", StringComparison.Ordinal)));
    }
}
