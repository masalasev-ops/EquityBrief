using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Research;

namespace EquityBrief.Tests.Checks;

// nightly-run, from the 24.56 correction of 2026-12-04: the off-peak run is the worker's own verb, which the scheduled script and
// the queue page's press both start. Its steps run in their order, the labeller before the reports and the reports before the
// review, a step that stops leaves the rest to run, every line a step prints is kept with the moment it was printed, and a second
// run started while one goes starts nothing.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
// see: The off-peak run writes the queued reports before it reviews the nights, and reviews every night holding a listed pick and no review
public partial class NightlyRun
{
    sealed class SteppedClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = start;

        public TimeZoneInfo SessionZone { get; } = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);
    }

    // The scheduled script and the press start the one verb, and the verbs' order is stated here.
    [Fact]
    public void TheOffPeakRunLabelsThenWritesTheReportsAndReviewsLast()
    {
        Assert.Equal(
            [
                "order-changes --missing", "late-bars --live", "tests-end --word", "label-news","analysts-refresh", "short-interest", "names", "drain", "review --pending --word",
            ],
            OffPeakSteps.All.Select(step => string.Join(' ', step.Arguments)));

        // The script runs that verb and no step of its own.
        var script = File.ReadAllLines(Path.Combine(Repository.Root, "tools", "offpeak"));

        Assert.Equal(
            ["exec dotnet \"$built\" " + OffPeakSteps.Verb],
            script.Where(line => line.Contains("dotnet \"$built\"", StringComparison.Ordinal)).Select(line => line.Trim()));
    }

    // Constructed: the run starts at 15:00:00 UTC and each step takes ten seconds. The late bars' ask ends with 4 and the short
    // interest's process does not start; the other seven run as they should, and the drain ends with 7, which the run answers.
    [Fact]
    public async Task AStepThatStopsLeavesTheRestToRunAndEveryLineIsKeptWithItsTime()
    {
        using var root = new TemporaryDirectory();

        var clock = new SteppedClock(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var printed = new StringWriter();
        var ran = new List<string>();
        OffPeakRead? during = null;

        var desk = new OffPeakDesk(clock, root.Path, printed, (step, said) =>
        {
            ran.Add(step.Name);

            if (step.Name == "short-interest")
            {
                throw new InvalidOperationException("no such program");
            }

            said($"{step.Name}: began");
            clock.UtcNow = clock.UtcNow.AddSeconds(10);

            if (step.Name == "label-news")
            {
                during = OffPeakLog.Newest(root.Path);
            }

            return Task.FromResult(step.Name switch { "late-bars" => 4, OffPeakSteps.Drain => 7, _ => 0 });
        });

        Assert.Equal(7, await desk.RunAsync());
        Assert.Equal(OffPeakSteps.All.Select(step => step.Name), ran);

        // Read while the fourth step ran: going, on that step, the three before it ended and the five after it not started.
        Assert.NotNull(during);
        Assert.True(during.Going);
        Assert.Null(during.Ended);
        Assert.Equal("label-news", during.Now!.Step.Name);
        Assert.Equal([0, 4, 0, null, null, null, null, null, null], during.Steps.Select(step => step.ExitCode));

        // Read after it: ended 80 seconds on, eight steps of ten seconds and one that never started.
        var after = OffPeakLog.Newest(root.Path)!;

        Assert.False(after.Going);
        Assert.Null(after.Now);
        Assert.Equal((new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 4, 15, 1, 20, TimeSpan.Zero)), (after.Started, after.Ended!.Value));
        Assert.Equal([0, 4, 0, 0, 0, 1, 0, 7, 0], after.Steps.Select(step => step.ExitCode));
        Assert.Equal(
            [
                "15:00:00 order-changes: began",
                "15:00:10 late-bars: began",
                "15:00:20 off-peak: late-bars stopped with 4, and the rest runs",
                "15:00:20 tests-end: began",
                "15:00:30 label-news: began",
                "15:00:40 analysts-refresh: began",
                "15:00:50 short-interest: its process did not start: no such program",
                "15:00:50 off-peak: short-interest stopped with 1, and the rest runs",
                "15:00:50 names: began",
                "15:01:00 drain: began",
                "15:01:10 off-peak: drain stopped with 7, and the rest runs",
                "15:01:10 review: began",
            ],
            after.Lines.Select(line => line.At.ToString("HH:mm:ss ", System.Globalization.CultureInfo.InvariantCulture) + line.Text));

        // What the run printed is what it kept.
        Assert.Equal(after.Lines.Select(line => line.Text), printed.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')));
    }

    [Fact]
    public async Task ASecondRunStartsNothingAndOneThatDiedReadsAsStoppedPartWay()
    {
        using var root = new TemporaryDirectory();

        var clock = new SteppedClock(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));

        // None kept yet.
        Assert.Null(OffPeakLog.Newest(root.Path));
        Assert.False(OffPeakLog.IsGoing(root.Path));
        Assert.Equal(string.Empty, OffPeakLog.StandingOn(root.Path));

        using (var going = OffPeakLog.Begin(root.Path, clock.UtcNow)!)
        {
            going.StepStarted(clock.UtcNow, OffPeakSteps.All[0]);
            going.Line(clock.UtcNow, "two\r\nlines\tin one");

            var said = new StringWriter();
            var second = new OffPeakDesk(clock, root.Path, said, (_, _) => throw new InvalidOperationException("a second run starts no step"));

            Assert.Equal(OffPeakDesk.Refused, await second.RunAsync());
            Assert.Equal("off-peak: an off-peak run is going already, so nothing was started", said.ToString().Trim());
            Assert.True(OffPeakLog.IsGoing(root.Path));
            Assert.Equal("20261204T150000Z order-changes", OffPeakLog.StandingOn(root.Path));
        }

        // Its lock given up with a step begun and no end written, as a machine that stopped leaves it.
        var died = OffPeakLog.Newest(root.Path)!;

        Assert.Equal((false, (DateTimeOffset?)null, (OffPeakStepRead?)null), (died.Going, died.Ended, died.Now));
        Assert.NotNull(died.Steps[0].Started);
        Assert.Equal(["two lines\tin one"], died.Lines.Select(line => line.Text));
        Assert.Equal(string.Empty, OffPeakLog.StandingOn(root.Path));

        // The next run is a file of its own and the newest, the one that died kept.
        clock.UtcNow = clock.UtcNow.AddHours(1);

        Assert.Equal(0, await new OffPeakDesk(clock, root.Path, TextWriter.Null, (_, _) => Task.FromResult(0)).RunAsync());
        Assert.Equal(clock.UtcNow, OffPeakLog.Newest(root.Path)!.Started);
        Assert.Equal(["20261204T150000Z", "20261204T160000Z"], Kept());

        string[] Kept() => [.. Directory.GetFiles(Path.Combine(root.Path, OffPeakLog.FolderName), "*.log").Select(file => Path.GetFileNameWithoutExtension(file)).Order(StringComparer.Ordinal)];

        // That run ended with every step at nought, so it goes as the next starts; that next one's first step stops, so it stays as
        // the one after it starts, beside the run that died.
        clock.UtcNow = clock.UtcNow.AddHours(1);

        var step = 0;

        Assert.Equal(0, await new OffPeakDesk(clock, root.Path, TextWriter.Null, (_, _) => Task.FromResult(step++ == 0 ? 5 : 0)).RunAsync());
        Assert.Equal(["20261204T150000Z", "20261204T170000Z"], Kept());

        clock.UtcNow = clock.UtcNow.AddHours(1);

        Assert.Equal(0, await new OffPeakDesk(clock, root.Path, TextWriter.Null, (_, _) => Task.FromResult(0)).RunAsync());
        Assert.Equal(["20261204T150000Z", "20261204T170000Z", "20261204T180000Z"], Kept());

        // Thirty days and an hour after the first began, it goes and the one of two hours later stays.
        clock.UtcNow = new DateTimeOffset(2027, 1, 3, 16, 0, 0, TimeSpan.Zero);

        Assert.Equal(0, await new OffPeakDesk(clock, root.Path, TextWriter.Null, (_, _) => Task.FromResult(0)).RunAsync());
        Assert.Equal(["20261204T170000Z", "20270103T160000Z"], Kept());
    }

    // A step's process for itself, over the platform's own program and no worker, so no store is near: what it prints on either
    // stream comes back a line at a time and what it exits with is answered.
    [Fact]
    public async Task AStepIsAProcessOfItsOwnWhoseLinesComeBackFromEitherStream()
    {
        async Task<(int Ended, string Said)> Ran(string assembly, params string[] arguments)
        {
            var said = new List<string>();
            var ended = await OffPeakDesk.StepAsync(assembly, new OffPeakStep("none", arguments, "Nothing"), line => { lock (said) { said.Add(line); } });

            return (ended, string.Join('\n', said));
        }

        var printed = await Ran("--version");

        Assert.Equal(0, printed.Ended);
        Assert.Matches(@"^10\.0\.\d+", printed.Said);

        // An assembly that is not there is said on the error stream alone, and named there only where the argument was handed on.
        var refused = await Ran("exec", "no-such-assembly.dll");

        Assert.NotEqual(0, refused.Ended);
        Assert.Contains("no-such-assembly.dll", refused.Said, StringComparison.Ordinal);
    }
}
