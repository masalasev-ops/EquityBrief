using EquityBrief.Core.Configuration;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: from the operator's order of 2026-12-05 the twenty nights' sweep, a job of its own on Sunday, waits up to
// 4 hours for a night, a drain, a monthly step or a run on the local model to let go of its lock, and sweeps nothing where one
// still holds.
// see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
public partial class FixtureExpectations
{
    sealed class NightsWaitClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = start;

        public TimeZoneInfo SessionZone { get; } = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);
    }

    [Fact]
    public async Task TheTwentyNightsSweepWaitsForTheLocalModelsLockAndTheNightsAndGivesUpPastFourHours()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = new NightsWaitClock(new DateTimeOffset(2026, 12, 6, 23, 0, 0, TimeSpan.Zero));
        var waits = 0;
        var output = new StringWriter();

        Task Pause(TimeSpan wait)
        {
            waits++;
            clock.UtcNow += wait;

            return Task.CompletedTask;
        }

        // Nothing holds a lock: it begins at once.
        Assert.Null(SiteSweepKeeper.NightsHeldBy(store.Root));
        Assert.Null(await SiteSweepKeeper.WaitForNightsAsync(store.Root, clock, Pause, output));
        Assert.Equal(0, waits);

        // A run on the local model holds its lock past the wait: it asks each minute for 4 hours and answers what holds.
        var copies = Path.Combine(store.Root, WorkerDrainLauncher.CopiesFolder);

        Directory.CreateDirectory(copies);

        using (new FileStream(Path.Combine(copies, LocalLocks.FileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var held = await SiteSweepKeeper.WaitForNightsAsync(store.Root, clock, Pause, output);

            Assert.Equal("a run on the local model", held);
            Assert.Equal((int)(SiteSweepKeeper.NightsWait / SiteSweepKeeper.NightsAsked), waits);
            Assert.Contains("the twenty nights' sweep waits for a run on the local model", output.ToString(), StringComparison.Ordinal);
        }

        // The research run holds a file of its own from its start to its end, through tests that hold neither the local model's
        // lock nor the drain's; a second research run never stops for it.
        using (var research = ResearchRunning.Hold(store.Root))
        {
            Assert.NotNull(research);
            Assert.Null(ResearchRunning.Hold(store.Root));
            Assert.Null(LocalLocks.Holder(store.Root));
            Assert.Equal("the Sunday research run", SiteSweepKeeper.NightsHeldBy(store.Root));
        }

        Assert.Null(SiteSweepKeeper.NightsHeldBy(store.Root));

        var researcher = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Loop", "Researcher.cs"));
        var run = researcher.IndexOf("public async Task<LocalRunOutcome> RunAsync(", StringComparison.Ordinal);

        Assert.True(researcher.IndexOf("await using var running = ResearchRunning.Hold(dataRoot);", run, StringComparison.Ordinal) is var held2 && held2 > run && held2 < researcher.IndexOf("var inputs = new List<ResearchInput>();", run, StringComparison.Ordinal), "the research run holds its file before its first read");

        // A night holding its lock lets go after three minutes: it waits those and begins.
        waits = 0;

        var night = NightLock.Take(store.Root, "night-20261207T000000Z-for-2026-12-07");

        Assert.Equal("night-20261207T000000Z-for-2026-12-07", SiteSweepKeeper.NightsHeldBy(store.Root));
        Assert.Null(await SiteSweepKeeper.WaitForNightsAsync(store.Root, clock, wait =>
        {
            if (++waits == 3)
            {
                night!.Dispose();
            }

            clock.UtcNow += wait;

            return Task.CompletedTask;
        }, output));
        Assert.Equal(3, waits);
    }
}
