using EquityBrief.Core.Configuration;
using EquityBrief.Worker.Research;
using Xunit;

namespace EquityBrief.Tests.Tools;

// The 24.56 correction of 2026-12-04: a run started by hand waits while the night, the AI stock picker, the picks proof, the site
// sweep or a fill check runs, before it begins and at each of its safe points, and one the scheduler started waits for none.
// see: Nothing started by hand runs while the night or the picker or the proof or the sweep or a fill check runs
public class HandRunsTests
{
    // Marks of a test's own, so no run of the suite beside it reads them.
    static HandRuns.Marks Marked(params (string Key, string Value)[] marks)
    {
        var held = marks.ToDictionary(mark => mark.Key, mark => mark.Value, StringComparer.Ordinal);

        return new HandRuns.Marks(key => held.GetValueOrDefault(key), (key, value) => held[key] = value);
    }

    // Another process's run, held here: the verb's file under the data root, by a process of no number here.
    static FileStream Run(string root, string verb)
    {
        var folder = Path.Combine(root, RunningWork.FolderName);

        Directory.CreateDirectory(folder);

        return new FileStream(Path.Combine(folder, verb + "-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
    }

    [Fact]
    public async Task ARunStartedByHandWaitsForEachOfTheFiveAndTheSchedulersOwnDoesNot()
    {
        using var root = new TemporaryDirectory();
        var byHand = Marked();
        var schedulers = Marked((HandRuns.StartedByKey, HandRuns.Scheduler));

        foreach (var (verb, words) in new[] { ("nightly", "the night"), ("judge-pick", "the AI stock picker"), ("picks-proof", "the picks proof"), ("site-sweep", "the site sweep"), ("fill-check", "the fill check") })
        {
            var run = Run(root.Path, verb);
            var waits = 0;
            var said = new StringWriter();

            Assert.Equal(words, HandRuns.Going(root.Path));
            Assert.Equal(words, HandRuns.MustGiveWay(root.Path, byHand));
            Assert.Null(HandRuns.MustGiveWay(root.Path, schedulers));

            // It ends at the third look, and the run begins there, having said once what it waits for.
            await HandRuns.BeforeAsync(root.Path, "backup", said, (span, _) =>
            {
                Assert.Equal(TimeSpan.FromSeconds(15), span);

                // While it waits it says so and names itself as running nowhere, so no merge refuses on it.
                // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
                Assert.Equal([("backup", Environment.ProcessId)], RunningWork.Waits(root.Path));

                if (++waits == 3)
                {
                    run.Dispose();
                }

                return Task.CompletedTask;
            }, byHand);

            Assert.Equal(3, waits);
            Assert.Equal($"backup: started by hand, so it waits until {words} has finished", said.ToString().Trim());
            Assert.Null(byHand.Read(HandRuns.StartedByKey));
            Assert.Null(HandRuns.Going(root.Path));
            Assert.Empty(RunningWork.Waits(root.Path));
        }

        // With nothing to wait for it waits for nothing.
        await HandRuns.BeforeAsync(root.Path, "backup", TextWriter.Null, (_, _) =>
        {
            Assert.Fail("Nothing was going.");

            return Task.CompletedTask;
        }, byHand);

        // Any other run is none of them, and the lock a night holds is the night whatever file names it.
        using (Run(root.Path, "drain"))
        {
            Assert.Null(HandRuns.MustGiveWay(root.Path, byHand));
        }

        using (NightLock.Take(root.Path, "night-20261204T000000Z"))
        {
            Assert.Equal("the night", HandRuns.MustGiveWay(root.Path, byHand));
        }
    }

    // What a page asks for by itself and the merge's migrations wait for nothing; the night never waits; and each of the five marks
    // itself as the scheduler's, so what it starts never waits for it.
    [Fact]
    public async Task APagesAskWaitsForNothingAndARunWaitedForHandsItsOwnMarkOn()
    {
        using var root = new TemporaryDirectory();

        static Task Never(TimeSpan span, CancellationToken cancellation) => throw new InvalidOperationException("It waited.");

        using (Run(root.Path, "judge-pick"))
        {
            foreach (var verb in new[] { "quote", "analysts", "analyst-ratings", "idea-box", "writers", "migrate", "nightly" })
            {
                await HandRuns.BeforeAsync(root.Path, verb, TextWriter.Null, Never, Marked());
            }

            await Assert.ThrowsAsync<InvalidOperationException>(() => HandRuns.BeforeAsync(root.Path, "fill-check", TextWriter.Null, Never, Marked()));
        }

        foreach (var verb in new[] { "nightly", "judge-pick", "picks-proof", "site-sweep", "fill-check" })
        {
            var marks = Marked();

            await HandRuns.BeforeAsync(root.Path, verb, TextWriter.Null, Never, marks);

            Assert.Equal(HandRuns.Scheduler, marks.Read(HandRuns.StartedByKey));
        }
    }

    // A run over a copy waits for the runs over the store it was copied from, named to it by the replay's script.
    [Fact]
    public void ARunOverACopyWaitsForTheRunsOverTheStoreItCameFrom()
    {
        using var copy = new TemporaryDirectory();
        using var root = new TemporaryDirectory();

        using (Run(root.Path, "site-sweep"))
        {
            Assert.Null(HandRuns.MustGiveWay(copy.Path, Marked()));
            Assert.Equal("the site sweep", HandRuns.MustGiveWay(copy.Path, Marked((HandRuns.BesideKey, root.Path))));
            Assert.Null(HandRuns.MustGiveWay(copy.Path, Marked((HandRuns.BesideKey, root.Path), (HandRuns.StartedByKey, HandRuns.Scheduler))));
        }

        Assert.Null(HandRuns.MustGiveWay(copy.Path, Marked((HandRuns.BesideKey, Path.Combine(root.Path, "gone")))));
        Assert.Contains("export EquityBrief__BesideDataRoot=\"$data\"", File.ReadAllText(Repository.Tool("replay")), StringComparison.Ordinal);
    }

    // A drain by hand lets the drain's lock go for as long as it gives way and takes it again after, since the picker writes its picks
    // under that lock and would otherwise wait on a drain that waits on the picker; where nothing is going it keeps the one it holds.
    [Fact]
    public async Task ADrainByHandLetsItsLockGoWhileItGivesWay()
    {
        using var root = new TemporaryDirectory();

        static Task NoPause() => throw new InvalidOperationException("The lock was held by another.");

        var held = await DrainLock.AcquireAsync(root.Path, NoPause);

        Assert.Same(held, await DrainLock.GiveWayAsync(root.Path, held, "drain", TextWriter.Null, NoPause, marks: Marked()));

        var picker = Run(root.Path, "judge-pick");

        Assert.Same(held, await DrainLock.GiveWayAsync(root.Path, held, "drain", TextWriter.Null, NoPause, marks: Marked((HandRuns.StartedByKey, HandRuns.Scheduler))));

        var waits = 0;
        var after = await DrainLock.GiveWayAsync(root.Path, held, "drain", TextWriter.Null, NoPause, async (_, _) =>
        {
            // The picker takes the lock, writes under it and lets it go, and ends.
            (await DrainLock.AcquireAsync(root.Path, NoPause)).Dispose();
            waits++;
            picker.Dispose();
        }, Marked());

        Assert.Equal(1, waits);
        Assert.NotSame(held, after);

        // Held again: another asking for it is told to wait.
        await Assert.ThrowsAsync<InvalidOperationException>(() => DrainLock.AcquireAsync(root.Path, NoPause));
        after.Dispose();
    }

    // Both scripts the scheduler calls mark what they start before they start it, and every long run stands at its safe points.
    // The month's winners are started as the verdict sums end, by the scheduler's script at no hour of their own, and wait for a fill
    // check going then as a run started by hand does; the sums and every other run keep the mark they were started with. The worker
    // takes it off before it reads what started it.
    // see: A month's winner that was missed has one reason of six and the months run from January 2019
    [Fact]
    public void TheMonthsWinnersWaitAsARunStartedByHandWhoeverStartsThem()
    {
        using var root = new TemporaryDirectory();
        using var check = Run(root.Path, "fill-check");

        foreach (var (verb, waits) in new[] { (EquityBrief.Worker.Winners.WinnersKeeper.Verb, true), ("verdict-sums", false), ("off-peak", false) })
        {
            var marks = Marked((HandRuns.StartedByKey, HandRuns.Scheduler));

            Assert.Null(HandRuns.MustGiveWay(root.Path, marks));
            HandRuns.TakeTheMarkOff(verb, marks);
            Assert.Equal((waits, waits ? "the fill check" : null), (HandRuns.ByHand(marks), HandRuns.MustGiveWay(root.Path, marks)));
        }

        var worker = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Program.cs"));
        var taken = worker.IndexOf("HandRuns.TakeTheMarkOff(args[0]);", StringComparison.Ordinal);

        Assert.True(taken > 0 && taken < worker.IndexOf("HandRuns.BeforeAsync(", StringComparison.Ordinal));
    }

    [Fact]
    public void TheSchedulersScriptsMarkWhatTheyStart()
    {
        foreach (var (script, starts) in new[] { ("scheduled", "bash \"$root/tools/$job\" \"$@\""), ("nightly", "rm -rf \"$copy\" \"$copy.partial\"") })
        {
            var text = File.ReadAllText(Repository.Tool(script));
            var marked = text.IndexOf("export " + HandRuns.StartedByKey + "=" + HandRuns.Scheduler, StringComparison.Ordinal);

            Assert.True(marked > 0 && marked < text.IndexOf(starts, StringComparison.Ordinal), $"tools/{script} does not mark what it starts.");
        }
    }
}
