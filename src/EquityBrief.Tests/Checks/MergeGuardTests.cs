using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Merge;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the 24.47 correction of 2026-11-28: tools/merge asks the worker's writers verb before it merges, which names every worker
// process running by the night copy it runs from, or its own folder, and refuses where any runs.
// see: The merge script refuses while any writer runs and names it, read off the machine's processes and the run log
public class MergeGuardTests
{
    [Fact]
    public void AWorkerUnderANightCopyIsNamedByTheCopyAndOneElsewhereByItsFolder()
    {
        var root = Path.Combine(Path.GetTempPath(), "equitybrief-merge-guard", "data");
        var nights = Path.Combine(root, EquityBrief.Core.Configuration.NightBuild.CopiesFolder);
        var fromCopy = Path.Combine(nights, "57488326ab12", "src", "EquityBrief.Worker", "bin", "Release", "net10.0", "EquityBrief.Worker.exe");
        var elsewhere = Path.Combine(Path.GetTempPath(), "equitybrief-merge-guard", "checkout", "EquityBrief.Worker.exe");

        Assert.Equal("57488326ab12", MergeGuard.CopyOf(fromCopy, nights));
        Assert.Null(MergeGuard.CopyOf(elsewhere, nights));
        Assert.Null(MergeGuard.CopyOf(null, nights));

        // A folder whose name only begins like the nights folder is not under it.
        Assert.Null(MergeGuard.CopyOf(Path.Combine(root, "nights-old", "x", "EquityBrief.Worker.exe"), nights));

        Assert.Equal("a worker, process 41, running from the night copy 57488326ab12", MergeGuard.WriterWords(41, fromCopy, nights));
        Assert.Equal($"a worker, process 42, running from {Path.GetDirectoryName(elsewhere)}", MergeGuard.WriterWords(42, elsewhere, nights));
        Assert.Equal("a worker, process 43, whose file could not be read", MergeGuard.WriterWords(43, null, nights));
    }

    // A worker started through `dotnet`, as the night starts the AI stock picker, runs under that name, so it is named by the file
    // it holds under the data root: constructed as a run of another process, held here, its verb and its process said and the
    // merge refused. On 3 Dec 2026 the picker ran so and the machine's processes named no worker.
    [Fact]
    public async Task ARunHeldUnderTheDataRootIsNamedWhateverItsProcessIsCalled()
    {
        using var root = new TemporaryDirectory();
        var folder = Path.Combine(root.Path, EquityBrief.Core.Configuration.RunningWork.FolderName);

        Directory.CreateDirectory(folder);

        var said = new StringWriter();

        using (new FileStream(Path.Combine(folder, "judge-pick-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(MergeGuard.Refused, await new MergeGuard(root.Path, Path.Combine(root.Path, "no-store.db")).RunAsync(said));
        }

        Assert.Contains("the worker's judge-pick, process 999999999", said.ToString(), StringComparison.Ordinal);

        // The same file held by nothing names nothing.
        said = new StringWriter();
        await new MergeGuard(root.Path, Path.Combine(root.Path, "no-store.db")).RunAsync(said);
        Assert.DoesNotContain("judge-pick", said.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheMergeScriptRefusesWhereTheWritersVerbNamesAWriter()
    {
        var merge = File.ReadAllText(Path.Combine(Repository.Root, "tools", "merge"));
        var migrating = merge.IndexOf("if ! files=\"$(gh pr diff \"$number\" --name-only)\" || grep -q '^src/EquityBrief\\.Data/Migrations/' <<< \"$files\"; then", StringComparison.Ordinal);
        var flagged = merge.IndexOf("    migrating=\"" + MergeGuard.MigratingFlag + "\"", StringComparison.Ordinal);
        var asked = merge.IndexOf("if ! dotnet run --project src/EquityBrief.Worker -- writers $migrating; then", StringComparison.Ordinal);
        var refused = merge.IndexOf("echo \"merge: refused while a writer runs, named above; merge once it has finished\" >&2", StringComparison.Ordinal);

        Assert.True(migrating > 0 && flagged > migrating && asked > flagged, "The merge script does not ask the writers verb with the migrating flag where its pull request carries a migration.");
        Assert.True(asked > 0 && refused > asked, "The merge script does not refuse on the writers verb.");
        Assert.True(refused < merge.IndexOf("gh pr merge", StringComparison.Ordinal), "The merge script merges before it asks.");
        Assert.Equal(3, MergeGuard.Refused);
    }

    // A run saying it waits, for its time or for another run, is no writer: its running file held beside its waiting file is not
    // named and the merge goes on, the waiting run said instead. A merge carrying a migration counts it all the same.
    // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
    [Fact]
    public async Task ARunSayingItWaitsIsNoWriterButForAMergeCarryingAMigration()
    {
        using var root = new TemporaryDirectory();
        var running = Path.Combine(root.Path, EquityBrief.Core.Configuration.RunningWork.FolderName);
        var waiting = Path.Combine(root.Path, EquityBrief.Core.Configuration.RunningWork.WaitingFolderName);
        var store = Path.Combine(root.Path, "no-store.db");

        Directory.CreateDirectory(running);
        Directory.CreateDirectory(waiting);

        using (new FileStream(Path.Combine(running, "drain-999999998.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        using (new FileStream(Path.Combine(running, "off-peak-999999997.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            using (new FileStream(Path.Combine(waiting, "drain-999999998.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                var said = new StringWriter();

                // Another test's worker may run beside this one, so the run is read off what it names and not off its answer.
                await new MergeGuard(root.Path, store).RunAsync(said);
                Assert.Contains("writers: waiting, so not counted: the worker's drain, process 999999998; the worker's off-peak, process 999999997", said.ToString(), StringComparison.Ordinal);
                Assert.DoesNotContain(Named(said), line => line.Contains("99999999", StringComparison.Ordinal));

                said = new StringWriter();

                Assert.Equal(MergeGuard.Refused, await new MergeGuard(root.Path, store, migrating: true).RunAsync(said));
                Assert.Contains("the worker's drain, process 999999998", said.ToString(), StringComparison.Ordinal);
                Assert.Contains("the worker's off-peak, process 999999997", said.ToString(), StringComparison.Ordinal);
            }

            // Its wait over, the drain and the off-peak run it is a step of are writers again.
            var after = new StringWriter();

            Assert.Equal(MergeGuard.Refused, await new MergeGuard(root.Path, store).RunAsync(after));
            Assert.Contains("the worker's drain, process 999999998", after.ToString(), StringComparison.Ordinal);
            Assert.Contains("the worker's off-peak, process 999999997", after.ToString(), StringComparison.Ordinal);
        }
    }

    // A run started through `dotnet` that holds nothing under the running folder while it waits, as the verdict sums and the monthly
    // run between its hours do, is named by no worker process and no running file: said as waiting for any other merge, and counted
    // for one carrying a migration, which its build would then meet unmigrated.
    // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
    [Fact]
    public async Task ARunHoldingAWaitingFileAloneIsCountedForAMergeCarryingAMigration()
    {
        using var root = new TemporaryDirectory();
        var waiting = Path.Combine(root.Path, EquityBrief.Core.Configuration.RunningWork.WaitingFolderName);
        var store = Path.Combine(root.Path, "no-store.db");

        Directory.CreateDirectory(waiting);

        using (new FileStream(Path.Combine(waiting, "loop-month-999999996.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            var said = new StringWriter();

            await new MergeGuard(root.Path, store).RunAsync(said);
            Assert.Contains("writers: waiting, so not counted: the worker's loop-month, process 999999996", said.ToString(), StringComparison.Ordinal);
            Assert.DoesNotContain(Named(said), line => line.Contains("999999996", StringComparison.Ordinal));

            said = new StringWriter();

            Assert.Equal(MergeGuard.Refused, await new MergeGuard(root.Path, store, migrating: true).RunAsync(said));
            Assert.Contains(Named(said), line => line.Contains("the worker's loop-month, process 999999996", StringComparison.Ordinal));
        }
    }

    // The lines naming a writer, the run log's rows aside.
    static string[] Named(StringWriter said) =>
        [.. said.ToString().Split('\n').Where(line => line.StartsWith("writers: running now: ", StringComparison.Ordinal))];
}
