using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Home, Plans and Run once showed the night before for hours after a night had ended, their redraw waiting behind the AI stock
// picker: the night's order changes are written as the night ends and the night's first pages drawn at once, the proof and the
// sweep waiting for them; the picker starts as the store's copy ends once no run is writing, and nothing but the redraw follows
// it; no page answers from a drawing of an earlier night; and the sweep fails a page that does.
// see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
// see: A page is never answered from a drawing of an earlier night than the newest, and the sweep fails one that is
public partial class ReadSurface
{
    // The work after the night names no run while it waits, so no redraw waits behind it; it says it waits under the waiting
    // folder, which the surface reads as a wait on it only once no night holds its lock and no run the redraw waits for is held.
    // The picker waiting draws nothing at once: nothing waits for it.
    [Fact]
    public void TheWorkAfterTheNightWaitsHoldingNothingBackAndTheSurfaceSeesItWaitOnlyOnceTheNightHasEnded()
    {
        using var root = new TemporaryDirectory();

        Assert.Null(RunningWork.Begin(root.Path, RunningWork.AfterNight));
        Assert.Null(RunningWork.Begin(root.Path, RunningWork.Picker));
        Assert.False(RunningWork.WaitsOnTheSurface(root.Path));

        using (RunningWork.Waiting(root.Path, RunningWork.Picker))
        {
            Assert.False(RunningWork.WaitsOnTheSurface(root.Path));
        }

        using (RunningWork.Waiting(root.Path, RunningWork.AfterNight))
        {
            Assert.Empty(RunningWork.Held(root.Path));
            Assert.False(RunningWork.DelaysTheRedraw(root.Path));
            Assert.True(RunningWork.WaitsOnTheSurface(root.Path));

            using (NightLock.Take(root.Path, "night-20261211T000000Z"))
            {
                Assert.False(RunningWork.WaitsOnTheSurface(root.Path));
            }

            using (RunningWork.Begin(root.Path, "fill-check", waited: true))
            {
                Assert.False(RunningWork.WaitsOnTheSurface(root.Path));
            }

            Assert.True(RunningWork.WaitsOnTheSurface(root.Path));
        }

        // Its wait over, it names itself as running and the redraw waits for it as for any other.
        using (RunningWork.Begin(root.Path, RunningWork.AfterNight, waited: true))
        {
            Assert.Equal([(RunningWork.AfterNight, Environment.ProcessId)], RunningWork.Held(root.Path));
            Assert.True(RunningWork.DelaysTheRedraw(root.Path));
            Assert.False(RunningWork.WaitsOnTheSurface(root.Path));
            Assert.Equal(("the order changes, proof and sweep after the night", false), RunningWork.TheRedrawWaitsFor(root.Path));
        }
    }

    // The picker waits for every run writing, the night's lock among them, a store's copy still waiting to begin and any run held
    // but its own process's, holding nothing back while it waits; its wait ends at once with none going and otherwise at the first
    // look after the last has ended, however long that is, since it is never skipped.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    [Fact]
    public async Task ThePickerWaitsForEveryRunWritingAndTheStoresCopyToEnd()
    {
        using var root = new TemporaryDirectory();
        var looks = 0;

        Task Look(TimeSpan _)
        {
            looks++;

            return Task.CompletedTask;
        }

        await RunningWork.WaitForEveryWriterAsync(root.Path, Look, TimeSpan.FromSeconds(30));
        Assert.Equal(0, looks);

        // Its own process's file is no writer it waits for.
        using (RunningWork.Begin(root.Path, "backup"))
        {
            Assert.Empty(RunningWork.Writing(root.Path));
        }

        var folder = Path.Combine(root.Path, RunningWork.FolderName);
        var waiting = Path.Combine(root.Path, RunningWork.WaitingFolderName);
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(waiting);

        // The night and another run, held for 600 looks, five hours at its poll, and then let go: it waits through every one.
        var off = new FileStream(Path.Combine(folder, "off-peak-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
        var night = NightLock.Take(root.Path, "night-20261212T000000Z");

        Assert.Equal(["the night", "the run going now"], RunningWork.Writing(root.Path));

        await RunningWork.WaitForEveryWriterAsync(root.Path, wait =>
        {
            if (++looks == 600)
            {
                off.Dispose();
                night?.Dispose();
            }

            return Task.CompletedTask;
        }, TimeSpan.FromSeconds(30));

        Assert.Equal(600, looks);

        // A store's copy waiting to begin holds the picker back as one running does, and its end ends the wait at the next look.
        looks = 0;
        var copy = new FileStream(Path.Combine(waiting, RunningWork.StoreCopy + "-999999998.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);

        Assert.Empty(RunningWork.Writing(root.Path));
        await RunningWork.WaitForEveryWriterAsync(root.Path, wait => { if (++looks == 4) { copy.Dispose(); } return Task.CompletedTask; }, TimeSpan.FromSeconds(30));
        Assert.Equal(4, looks);
    }

    // The surface says it serves under a file of its own and writes into it the store's last write as its drawing of the first
    // pages began; the wait after the night's order changes ends at once with none serving, ends once each surface has drawn since
    // the store's last write as the wait began, and past its bound of 15 minutes ends unmet.
    [Fact]
    public async Task TheWaitAfterTheOrderChangesEndsOnceEverySurfaceServingHasDrawnTheFirstPagesSinceTheStoresLastWrite()
    {
        using var root = new TemporaryDirectory();
        var written = new DateTimeOffset(2026, 12, 11, 0, 9, 30, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 12, 11, 0, 10, 0, TimeSpan.Zero);
        var looks = 0;

        Task Look(TimeSpan _)
        {
            looks++;
            now += TimeSpan.FromSeconds(5);

            return Task.CompletedTask;
        }

        Assert.Empty(RunningWork.Surfaces(root.Path));
        Assert.True(await RunningWork.WaitForTheSurfaceAsync(root.Path, written, () => now, Look, TimeSpan.FromSeconds(5)));
        Assert.Equal(0, looks);

        using var serving = RunningWork.Serving(root.Path)!;

        Assert.Equal([null], RunningWork.Surfaces(root.Path));

        // A surface that drew before the store's last write is waited for, up to the bound and no further.
        serving.Drew(written.AddSeconds(-1));
        Assert.Equal([written.AddSeconds(-1)], RunningWork.Surfaces(root.Path));
        Assert.False(await RunningWork.WaitForTheSurfaceAsync(root.Path, written, () => now, Look, TimeSpan.FromSeconds(5)));
        Assert.Equal(TimeSpan.FromMinutes(15), RunningWork.SurfaceWait);
        Assert.Equal(180, looks);

        // One that draws while the picker waits ends the wait at the next look.
        looks = 0;
        Assert.True(await RunningWork.WaitForTheSurfaceAsync(root.Path, written, () => now, wait => { if (++looks == 3) { serving.Drew(written); } return Task.CompletedTask; }, TimeSpan.FromSeconds(5)));
        Assert.Equal(3, looks);
        Assert.Equal([written], RunningWork.Surfaces(root.Path));

        // A surface that has ended serves nothing.
        serving.Dispose();
        Assert.Empty(RunningWork.Surfaces(root.Path));
    }

    // Where the work after the night waits on them the first pages are drawn at the next look, before the store has settled and
    // though nothing the main screens' redraw reads has moved, and the rest wait as ever.
    [Fact]
    public async Task TheFirstPagesAreDrawnAtOnceWhileTheWorkAfterTheNightWaitsOnThem()
    {
        using var stopping = new CancellationTokenSource();
        var (waits, look) = (false, 0);
        var firsts = new List<int>();
        var redraws = new List<int>();

        await MainScreens.KeepDrawnAsync(
            () => false,
            () => TimeSpan.FromSeconds(10),
            () => Task.FromResult<(string?, int)>(("night-1 order-changes", 0)),
            () => { redraws.Add(look); return Task.FromResult(true); },
            _ =>
            {
                look++;

                // The work after the night waiting at the second look, and its wait over once the first pages are drawn.
                waits = look == 2;

                if (look == 5)
                {
                    stopping.Cancel();
                }

                return Task.CompletedTask;
            },
            stopping.Token,
            () => waits,
            () => { firsts.Add(look); waits = false; return Task.CompletedTask; });

        Assert.Equal([2], firsts);
        Assert.Equal([0], redraws);
    }

    [Fact]
    public void TheFirstPagesAreHomeAndPlansOnEachIndexAndTheRunPage()
    {
        Assert.Equal(["#/", "#/plans", "#/?universe=400", "#/plans?universe=400", "#/?universe=600", "#/plans?universe=600", "#/run/"], MainScreens.FirstPages);

        using var store = SweptNight();
        using var host = new Host(store.Root);
        var endpoints = host.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints.OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>().ToArray();

        foreach (var page in MainScreens.FirstPages)
        {
            Assert.True(MainScreens.EndpointOf(endpoints, EquityBrief.Web.App.SinglePageApp.ServerRouteOf(page)!.Split('?')[0]) is not null, page);
        }
    }

    // A page answered from a drawing naming another night than the newest, or naming none, is a fault; one naming the newest, and
    // one drawn for the ask, is none.
    [Fact]
    public void APageAnsweredFromADrawingOfAnEarlierNightIsStale()
    {
        var newest = new DateOnly(2026, 12, 10);

        SiteSweep.Drawn Page(string stands, string? night) => new(
            "#/",
            "S&P 500",
            string.Empty,
            200,
            $"<p class=\"page-earlier stands\" data-drawn-at=\"2026-12-10T21:45:00Z\" data-stands=\"{stands}\"" + (night is null ? string.Empty : $" data-night=\"{night}\"") + ">Drawn at 4:45 pm.</p><section>Home</section>",
            TimeSpan.FromSeconds(0.1),
            true);

        var behind = SiteSweep.NightBehind(Page("false", "2026-12-09"), newest);

        Assert.NotNull(behind);
        Assert.Equal(SiteSweepResult.Stale, behind.Kind);
        Assert.EndsWith("it answered with a drawing of the night of 2026-12-09, not the newest night of 2026-12-10", SiteSweepResult.Line(behind), StringComparison.Ordinal);
        Assert.NotNull(SiteSweep.NightBehind(Page("true", "2026-12-09"), newest));
        Assert.EndsWith("it answered with a drawing that names no night, so it may be of a night before the newest", SiteSweepResult.Line(SiteSweep.NightBehind(Page("true", null), newest)!), StringComparison.Ordinal);
        Assert.Null(SiteSweep.NightBehind(Page("true", "2026-12-10"), newest));
        Assert.Null(SiteSweep.NightBehind(Page("false", "2026-12-10"), newest));
        Assert.Null(SiteSweep.NightBehind(Page("now", "2026-12-09"), newest));
        Assert.Null(SiteSweep.NightBehind(Page("now", null), newest));
    }

    // The surface started as the runbook starts it, over the suite's night with no wait for a drawing at all: while the work after
    // the night says it waits, the surface draws the first pages and says so under its own file, which ends that wait; each page
    // names the newest night; and once a newer night has run, a page whose drawing names the older one is drawn for the ask and
    // says it was drawn just now.
    [Fact]
    public async Task TheSurfaceDrawsTheFirstPagesForTheWorkAfterTheNightAndAnswersNoPageFromAnEarlierNight()
    {
        using var store = SweptNight();
        var clock = FixedClock.At(new DateTimeOffset(2027, 3, 2, 3, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var read = new ReadApi(store.DatabaseFile, clock);
        var night = (await read.RunNightAsync())!.Value;
        var newer = night.AddDays(1);
        var nightWord = night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var newerWord = newer.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        // The work after the night waiting as the surface starts, its order changes written.
        var waiting = RunningWork.Waiting(store.Root, RunningWork.AfterNight);

        using var factory = new Host(store.Root, clock);
        using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("EquityBrief:Pages:WarmOnStart", "true").UseSetting("EquityBrief:Pages:WaitSeconds", "0"));
        using var client = host.CreateClient();

        await client.GetStringAsync("/screens/watch");

        var since = RunningWork.LastWritten(store.DatabaseFile);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var origin = clock.UtcNow;

        Assert.True(await RunningWork.WaitForTheSurfaceAsync(store.Root, since, () => origin + watch.Elapsed, wait => Task.Delay(wait), TimeSpan.FromMilliseconds(200)));
        waiting!.Dispose();
        Assert.Single(RunningWork.Surfaces(store.Root));
        Assert.True(RunningWork.Surfaces(store.Root)[0] >= since);

        var home = await client.GetStringAsync("/screens/home");

        Assert.Contains("data-stands=\"true\" data-night=\"" + nightWord + "\"", home, StringComparison.Ordinal);

        // A night run since: the store written, the run log naming a newer night.
        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome) VALUES ('night-" + newerWord.Replace("-", string.Empty, StringComparison.Ordinal) + "T231000Z', 'nightly', '" + newerWord + "T23:10:00Z', '" + newerWord + "T23:40:00Z', 'ok');");
        File.SetLastWriteTimeUtc(store.DatabaseFile, File.GetLastWriteTimeUtc(store.DatabaseFile).AddSeconds(5));

        var after = await client.GetStringAsync("/screens/watch");

        Assert.Contains("data-stands=\"now\" data-night=\"" + newerWord + "\">Drawn just now.</p>", after, StringComparison.Ordinal);
    }
}
