using System.Diagnostics;
using System.Globalization;
using System.Net;
using EquityBrief.Api.Passes;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface, the 24.56 correction of 2026-12-04: the queue page draws the off-peak run as it stands, its step, its log and either
// the press that starts one or why it cannot be started now, and states the queued reports by a run that is going.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
public partial class ReadSurface
{
    // The rows the corrections add that this check reaches, the second what Home says the morning after a run did not do its work.
    internal static readonly string[] OffPeakRunRows =
    [
        CheckReach.Key("15.15 Queue", "The off-peak run"),
        CheckReach.Key("15.24 Home", "What a run overnight did not do"),
    ];

    // A run kept as its desk keeps one: begun at an instant, each step given as its name, when it started, when it ended and what it
    // exited with, and each line it printed.
    static OffPeakLog RunKept(string root, string began, (string Step, string At, string? Ended, int Exit)[] steps, (string At, string Text)[] lines)
    {
        var log = OffPeakLog.Begin(root, UtcAt(began))!;

        foreach (var (name, at, ended, exit) in steps)
        {
            var step = OffPeakSteps.All.Single(one => one.Name == name);

            log.StepStarted(UtcAt(at), step);

            if (ended is not null)
            {
                log.StepEnded(UtcAt(ended), step, exit);
            }
        }

        foreach (var (at, text) in lines)
        {
            log.Line(UtcAt(at), text);
        }

        return log;
    }

    static string Stripped(string html) =>
        System.Text.RegularExpressions.Regex.Replace(WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ")), "\\s+", " ").Trim();

    // Friday 4 December 2026 at 10:20 in the morning in New York, off-peak; the next scheduled run is at 04:05 UTC on the Saturday,
    // 11:05 that night in New York.
    [Fact]
    public void ThePanelSaysWhatTheRunIsDoingAndEitherStartsOneOrSaysWhyNot()
    {
        using var root = new TemporaryDirectory();

        var now = UtcAt("2026-12-04T15:20:00Z");
        var next = OffPeakRun.NextAt([Peaked], now);

        OffPeakPanel Panel(DateTimeOffset at, PeakNow? peak = null, string? night = null, bool writing = false, bool picking = false) =>
            OffPeakScreen.Read(OffPeakLog.Newest(root.Path), at, NewYork, peak, night, writing, next, picking);

        // None kept.
        var none = Panel(now);

        Assert.Equal((false, "No run has been kept yet.", true, "The scheduler's next time for it is 11:05 pm ET."), (none.Going, none.Says, none.CanStart, none.Wait));
        Assert.Empty(none.Steps);

        // Going: three steps done, one of them on an error, and the labeller running for five minutes.
        using (RunKept(
            root.Path,
            "2026-12-04T15:00:00Z",
            [("order-changes", "2026-12-04T15:00:00Z", "2026-12-04T15:00:45Z", 0), ("late-bars", "2026-12-04T15:00:45Z", "2026-12-04T15:14:50Z", 4), ("tests-end", "2026-12-04T15:14:50Z", "2026-12-04T15:15:00Z", 0), ("label-news", "2026-12-04T15:15:00Z", null, 0)],
            [.. Enumerable.Range(1, 11).Select(at => ("2026-12-04T15:16:00Z", $"line {at}")), ("2026-12-04T15:17:00Z", "waits until 2026-12-05T04:00:00Z for <it>")]))
        {
            var going = Panel(now);

            Assert.Equal($"Started 10:00 am ET. It is on step {4} of 9: label the news on the local model, 5 min so far.", going.Says);
            Assert.Equal((true, "label-news", false, string.Empty), (going.Going, going.Step, going.CanStart, going.Wait));
            Assert.Equal(
                ["done: done in 45 s", "failed: stopped on an error after 14 min", "done: done in 10 s", "now: running, 5 min so far", .. Enumerable.Repeat("waiting: not started yet", 5)],
                going.Steps.Select(step => step.State + ": " + step.Says));

            // Ten of the twelve lines in view with their times, an instant printed in UTC told in New York's, and every line behind
            // its count; no press while it goes.
            var drawn = SinglePageApp.OffPeakRegion(going);
            var said = Stripped(drawn);

            Assert.Contains("Running Started 10:00 am ET.", said, StringComparison.Ordinal);
            Assert.Contains("Showing the newest 10 of 12 lines 10:16 am line 3 ", said, StringComparison.Ordinal);
            Assert.Contains("10:17 am waits until 11:00 pm ET for <it> All 12 lines 10:16 am line 1 ", said, StringComparison.Ordinal);
            Assert.DoesNotContain("off-peak-control", drawn, StringComparison.Ordinal);
            Assert.Contains("data-off-peak=\"going\" data-step=\"label-news\"", drawn, StringComparison.Ordinal);
        }

        // Died on that step.
        Assert.Equal($"The last run started 10:00 am ET and was stopped before its end, on step {4} of 9: label the news on the local model.", Panel(now).Says);
        Assert.Equal(["failed: stopped before its end", "waiting: not reached"], Panel(now).Steps.Skip(3).Take(2).Select(step => step.State + ": " + step.Says));

        // Begun at ten to eight that evening and on its reports at nine, inside the window from 01:00 to 04:00 UTC: waiting for the
        // cheap price, and not while a report is being written.
        var atPeak = UtcAt("2026-12-05T02:00:00Z");
        var peak = new PeakNow(UtcAt("2026-12-05T04:00:00Z"), 2m);

        using (var run = RunKept(root.Path, "2026-12-05T00:50:00Z", [(OffPeakSteps.Drain, "2026-12-05T01:30:00Z", null, 0)], []))
        {
            var waits = Panel(atPeak, peak);

            Assert.Equal("Started 7:50 pm ET. It is waiting for the cheap price, at 11:00 pm ET, to write the queued reports.", waits.Says);
            Assert.Equal("waiting for the cheap price", waits.Steps.Single(step => step.State == "now").Says);
            Assert.Equal($"Started 7:50 pm ET. It is on step {8} of 9: write the queued reports, 30 min so far.", Panel(atPeak, peak, writing: true).Says);
            Assert.Contains("It has printed nothing yet.", SinglePageApp.OffPeakRegion(waits), StringComparison.Ordinal);

            run.Ended(UtcAt("2026-12-05T04:40:00Z"));
        }

        // Ended, and read on the next day as on its own.
        Assert.Equal("The last run started 7:50 pm ET and ended 11:40 pm ET.", Panel(UtcAt("2026-12-05T04:45:00Z")).Says);
        Assert.Equal("The last run started 7:50 pm ET on 4 Dec and ended 11:40 pm ET on 4 Dec.", Panel(UtcAt("2026-12-05T19:00:00Z")).Says);

        // Not at the peak price and not beside a night, each said with when; the press drawn only where a run can start.
        var dear = Panel(atPeak, peak);
        var beside = Panel(now, night: "night-1");

        Assert.False(dear.CanStart);
        Assert.StartsWith("The research model is at its peak price until 11:00 pm ET. You can start this after that.", dear.Wait, StringComparison.Ordinal);
        Assert.False(beside.CanStart);
        Assert.StartsWith("The night is running. You can start this once the night has finished.", beside.Wait, StringComparison.Ordinal);
        Assert.Equal((false, "The AI stock picker is choosing the night's picks. You can start this once it has finished. The scheduler's next time for it is 11:05 pm ET."), (Panel(now, picking: true).CanStart, Panel(now, picking: true).Wait));
        Assert.DoesNotContain("off-peak-control", SinglePageApp.OffPeakRegion(dear), StringComparison.Ordinal);
        Assert.Contains($"<form class=\"off-peak-control\" method=\"post\" action=\"{SinglePageApp.OffPeakStartRoute}\"><button type=\"submit\">Run it now</button></form>", SinglePageApp.OffPeakRegion(Panel(now)), StringComparison.Ordinal);

        Assert.Equal(["under 1 s", "under 1 s", "1 s", "59 s", "1 min", "59 min", "1 h 0 min", "3 h 20 min"], new[] { 0, 0.9, 1, 59, 60, 3599, 3600, 12000 }.Select(seconds => OffPeakScreen.Took(TimeSpan.FromSeconds(seconds))));
    }

    [Fact]
    public async Task TheRunIsStartedFromTheQueuePageOffPeakAndNeverTwiceAtPeakBesideANightOrWithoutThePagesHeader()
    {
        using var store = await FixtureReplay.ReplayedAsync();

        var launcher = new RecordingLauncher();

        async Task<(HttpStatusCode Status, string Said)> Pressed(HttpClient client, string? header = SinglePageApp.PassHeaderValue)
        {
            var response = await client.SendAsync(Press(SinglePageApp.OffPeakStartRoute, string.Empty, header));

            return (response.StatusCode, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }

        // Friday at 10:20 in the morning in New York.
        using (var host = new PassHost(store.Root) { Launcher = launcher, Clock = FixedClock.At(UtcAt("2026-12-04T15:20:00Z"), SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();

            Assert.Contains(">Run it now</button>", await client.GetStringAsync("/screens/queue"), StringComparison.Ordinal);

            var bare = await Pressed(client, header: null);

            Assert.Equal(HttpStatusCode.Forbidden, bare.Status);
            Assert.Contains("data-off-peak-said=\"header\"", bare.Said, StringComparison.Ordinal);
            Assert.Equal(0, launcher.OffPeakStarts);

            var started = await Pressed(client);

            Assert.Equal((HttpStatusCode.Accepted, 1), (started.Status, launcher.OffPeakStarts));
            Assert.Contains("data-off-peak-said=\"started\"", started.Said, StringComparison.Ordinal);
            Assert.Contains(RecordingLauncher.Line, started.Said, StringComparison.Ordinal);

            // A run going: refused, and both the page and the address the open page asks say its step.
            using (RunKept(store.Root, "2026-12-04T15:00:00Z", [("label-news", "2026-12-04T15:15:00Z", null, 0)], []))
            {
                var again = await Pressed(client);

                Assert.Equal((HttpStatusCode.Conflict, 1), (again.Status, launcher.OffPeakStarts));
                Assert.Contains("Nothing was started. An off-peak run is going already.", again.Said, StringComparison.Ordinal);

                foreach (var address in new[] { "/screens/queue", SinglePageApp.OffPeakRoute })
                {
                    var page = await client.GetStringAsync(address);

                    Assert.Contains("data-off-peak=\"going\" data-step=\"label-news\"", page, StringComparison.Ordinal);
                    Assert.Contains($"It is on step {4} of 9", page, StringComparison.Ordinal);
                }
            }

            // Beside a night.
            using (NightLock.Take(store.Root, "night-1"))
            {
                var beside = await Pressed(client);

                Assert.Equal((HttpStatusCode.Conflict, 1), (beside.Status, launcher.OffPeakStarts));
                Assert.Contains("Nothing was started. The night is running.", beside.Said, StringComparison.Ordinal);
            }

            // Beside the AI stock picker once its wait has ended and it picks, as it holds its file.
            using (RunningWork.Begin(store.Root, "judge-pick", waited: true))
            {
                var picking = await Pressed(client);

                Assert.Equal((HttpStatusCode.Conflict, 1), (picking.Status, launcher.OffPeakStarts));
                Assert.Contains("Nothing was started. The AI stock picker is choosing the night's picks.", picking.Said, StringComparison.Ordinal);
            }
        }

        // Nine in the evening in New York, inside the window that ends at eleven there.
        using (var host = new PassHost(store.Root) { Launcher = launcher, Clock = FixedClock.At(UtcAt("2026-12-04T02:00:00Z"), SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();

            var dear = await Pressed(client);

            Assert.Equal((HttpStatusCode.Conflict, 1), (dear.Status, launcher.OffPeakStarts));
            Assert.Contains("Nothing was started. The research model is at its peak price until 11:00 pm ET.", dear.Said, StringComparison.Ordinal);
        }

        // The open page asks every five seconds and the press sends the page's own header.
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains($"await fetch('{SinglePageApp.OffPeakRoute}')", shell, StringComparison.Ordinal);
        Assert.Contains("setInterval(read, 5000)", shell, StringComparison.Ordinal);
        Assert.Contains("watchOffPeak(view);", shell, StringComparison.Ordinal);
    }

    // The night's two requests read at 10:20 on the Friday morning in New York: behind a run still labelling, each is written in that
    // run; behind one writing its reports, the first starts now; and with none going the first waits for 04:05 UTC.
    [Fact]
    public void AQueueBehindARunThatIsGoingIsStatedByThatRunAndNotByTheNextOne()
    {
        using var root = new TemporaryDirectory();

        var now = UtcAt("2026-12-04T15:20:00Z");
        var rows = new[] { FromTheNight("AMZN", "2026-12-04T01:00:00Z"), FromTheNight("KO", "2026-12-04T01:00:00Z") };
        var estimate = QueueTimes.Estimate([TimeSpan.FromMinutes(10)]);

        IReadOnlyList<RequestTime> Times() => QueueTimes.For(rows, new Dictionary<RequestRow, DateTimeOffset?>(), estimate, [Peaked], now, OffPeakLog.Newest(root.Path));

        Assert.Equal((TimeBasis.OffPeakRun, UtcAt("2026-12-05T04:05:00Z")), (Times()[0].Basis, Times()[0].Starts!.Value));

        using (var run = RunKept(root.Path, "2026-12-04T15:00:00Z", [("label-news", "2026-12-04T15:15:00Z", null, 0)], []))
        {
            var before = Times();

            Assert.Equal([TimeBasis.OffPeakGoing, TimeBasis.OffPeakGoing], before.Select(time => time.Basis));
            Assert.Equal("written in the off-peak run going now, once it reaches the reports", QueueTimes.Words(before[0], rows[0]));
            Assert.StartsWith("written in the off-peak run going now, once it reaches the reports, after ", QueueTimes.Words(before[1], rows[1]), StringComparison.Ordinal);

            var drain = OffPeakSteps.All.Single(step => step.Name == OffPeakSteps.Drain);

            run.StepStarted(UtcAt("2026-12-04T15:19:00Z"), drain);
            Assert.Equal((TimeBasis.Now, now), (Times()[0].Basis, Times()[0].Starts!.Value));

            // Past its reports, a request asked since waits for the next run.
            run.StepEnded(UtcAt("2026-12-04T15:19:30Z"), drain, 0);
            Assert.Equal(TimeBasis.OffPeakRun, Times()[0].Basis);
        }

        // The run over, or died, holds nothing.
        Assert.Equal(TimeBasis.OffPeakRun, Times()[0].Basis);
    }

    // The press starts the worker built beside the surface and never the newest night's build, which may be older than the page.
    [Fact]
    public void TheRunIsStartedFromTheBuildBesideTheSurface()
    {
        using var root = new TemporaryDirectory();

        var beside = Path.Combine(root.Path, "build");
        var night = Path.Combine(root.Path, "night");

        foreach (var (folder, text) in new[] { (beside, "the worker beside the surface"), (night, "the night's own worker") })
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, WorkerDrainLauncher.Assembly), text);
        }

        var asked = new List<ProcessStartInfo>();
        var launcher = new WorkerDrainLauncher(
            root.Path,
            beside,
            Path.Combine(root.Path, "data-root"),
            FixedClock.At(UtcAt("2026-12-04T15:20:00Z"), SessionZones.UnitedStates),
            info =>
            {
                asked.Add(info);

                return true;
            },
            () => night);

        Directory.CreateDirectory(Path.Combine(root.Path, "data-root"));

        var started = launcher.StartTheOffPeakRun();
        var one = Assert.Single(asked);

        Assert.Equal((true, "The off-peak run has started."), (started.Started, started.Line));
        Assert.Equal([one.ArgumentList[0], OffPeakSteps.Verb], one.ArgumentList);
        Assert.Equal("the worker beside the surface", File.ReadAllText(one.ArgumentList[0]));

        // A surface with no way to start the worker says so and starts nothing.
        Assert.False(((IDrainLauncher)new NightlyRun.NightLauncherForTheSuite()).StartTheOffPeakRun().Started);
    }
}
