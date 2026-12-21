namespace EquityBrief.Tests.Tools;

// tools/scheduled, which the scheduler calls for every job but the night: what a job prints is a file of its own run, a run that
// ended at nought is removed as the job's next run starts, one that ended otherwise or was stopped is kept 30 days, another job's
// files are left alone, and the script ends with what the job ended with.
// see: A scheduled job's log is removed as its next run starts, and one that ended in an error is kept 30 days
public class ScheduledTests
{
    static string Forward(string path) => path.Replace('\\', '/');

    // The script beside two jobs of its own, one that prints and ends at nought and one that prints on both streams and ends at 3.
    static string Checkout(string root)
    {
        var tools = Path.Combine(root, "checkout", "tools");

        Directory.CreateDirectory(tools);
        File.Copy(Repository.Tool("scheduled"), Path.Combine(tools, "scheduled"));
        File.WriteAllText(Path.Combine(tools, "quiet"), "#!/usr/bin/env bash\necho \"quiet: $*\"\n");
        File.WriteAllText(Path.Combine(tools, "broken"), "#!/usr/bin/env bash\necho 'broken: began'\necho 'broken: failed' >&2\nexit 3\n");

        return Path.Combine(tools, "scheduled");
    }

    static string[] Files(string folder) =>
        Directory.Exists(folder) ? [.. Directory.GetFiles(folder).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)] : [];

    [Fact]
    public void ACleanRunsLogGoesAsTheNextStartsAndAFailedRunsStays30Days()
    {
        var bash = Shell.Bash();

        if (bash is null)
        {
            Assert.False(OperatingSystem.IsWindows(), "Windows machines here carry a bash.");
            return;
        }

        using var root = new TemporaryDirectory();
        var script = Checkout(root.Path);
        var data = Path.Combine(root.Path, "data");
        var quiet = Path.Combine(data, "logs", "quiet");
        var broken = Path.Combine(data, "logs", "broken");
        var store = Path.Combine(data, "equitybrief.db");

        ShellResult Run(params string[] arguments) =>
            Shell.Run(bash, [Forward(script), .. arguments], environment: new Dictionary<string, string> { ["EquityBrief__DataRoot"] = Forward(data) });

        // Runs the jobs kept before: a clean one, one that ended in an error 29 days ago and one 31 days ago, and beside the
        // folder of logs the store and an older file of the data root's own.
        Directory.CreateDirectory(quiet);
        Directory.CreateDirectory(broken);

        void Kept(string file, double days)
        {
            File.WriteAllText(file, "kept");
            File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddDays(-days));
        }

        Kept(store, 90);
        Kept(Path.Combine(data, "other.log"), 90);
        Kept(Path.Combine(quiet, "20260101T000000Z.clean.log"), 1);
        Kept(Path.Combine(quiet, "20260102T000000Z.log"), 29);
        Kept(Path.Combine(quiet, "20260103T000000Z.log"), 32);
        Kept(Path.Combine(broken, "20260104T000000Z.clean.log"), 1);

        // The clean run's job alone: its earlier clean run and its failed run of 32 days go, the one of 29 days stays.
        Assert.Equal(0, Run("quiet", "--slot", "early").ExitCode);

        var first = Assert.Single(Files(quiet), file => file.EndsWith(".clean.log", StringComparison.Ordinal));

        Assert.Equal(2, Files(quiet).Length);
        Assert.Contains("20260102T000000Z.log", Files(quiet));
        Assert.Matches(@"^20\d{6}T\d{6}Z\.clean\.log$", first);
        Assert.Equal("quiet: --slot early", File.ReadAllText(Path.Combine(quiet, first)).Trim());
        Assert.Equal(["20260104T000000Z.clean.log"], Files(broken));

        // A run that ends at 3 says so, keeps both streams under its plain name, and stays through the job's next run.
        Assert.Equal(3, Run("broken").ExitCode);

        var failed = Assert.Single(Files(broken));

        Assert.Matches(@"^20\d{6}T\d{6}Z\.log$", failed);
        Assert.Equal(["broken: began", "broken: failed"], File.ReadAllLines(Path.Combine(broken, failed)));

        File.Move(Path.Combine(broken, failed), Path.Combine(broken, "20260105T000000Z.log"));

        Assert.Equal(3, Run("broken").ExitCode);
        Assert.Equal(2, Files(broken).Length);
        Assert.Contains("20260105T000000Z.log", Files(broken));

        // Nothing beside the folder of logs is touched, and a name that is no job's runs nothing.
        Assert.Equal(["equitybrief.db", "other.log"], Files(data));
        Assert.Equal(1, Run("../quiet").ExitCode);
        Assert.Equal(1, Run().ExitCode);
        Assert.Equal(["broken", "quiet"], Directory.GetDirectories(Path.Combine(data, "logs")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    // Every task the runbook registers but the night's hands its job to the script, and none writes a file of its own.
    [Fact]
    public void EveryTaskTheRunbookRegistersKeepsItsLogThroughTheScript()
    {
        var runbook = File.ReadAllText(Path.Combine(Repository.Root, "docs", "RUNBOOK.md"));

        Assert.DoesNotContain("*>>", runbook, StringComparison.Ordinal);
        Assert.DoesNotContain("&gt;&gt;", runbook, StringComparison.Ordinal);

        foreach (var job in new[] { "publish-site --upload", "monthly", "offpeak", "localrun --slot late", "localrun --research", "backup", "fill-check --word", "site-sweep --nights" })
        {
            Assert.Contains($"tools\\scheduled.ps1' {job}", runbook, StringComparison.Ordinal);
        }

        // The verdict sums have no task of their own: the monthly script starts them through the same script.
        Assert.DoesNotContain("tools\\scheduled.ps1' verdict-sums", runbook, StringComparison.Ordinal);
        Assert.Contains("\"$root/tools/scheduled\" verdict-sums", File.ReadAllText(Repository.Tool("monthly")), StringComparison.Ordinal);
    }

    // Bash reads a script a piece at a time as it runs it, so a script edited while its job ran went on into the edit where the old
    // one had ended. Each script is one group of commands that ends by leaving, so it is read whole before any of it runs.
    // see: A script is read whole before it runs, so an edit to it never reaches a run already going
    [Fact]
    public void EveryScriptIsReadWholeBeforeAnyOfItRunsAndEndsByLeaving()
    {
        // The sourced file holds functions alone, and the probes print a line and end.
        string[] apart = ["flood-probe", "nights-keep", "wrapper-probe"];
        var read = 0;

        foreach (var script in Repository.ToolScripts().Where(path => Path.GetExtension(path) != ".ps1" && !apart.Contains(Path.GetFileName(path), StringComparer.Ordinal)))
        {
            var lines = File.ReadAllLines(script).Where(line => line.Length > 0 && !line.StartsWith('#')).ToArray();

            Assert.True(lines[0] is "set -euo pipefail" or "set -uo pipefail", $"{script} opens with '{lines[0]}'.");
            Assert.True(lines[1] == "{" && lines[^1] == "}" && (lines[^2].StartsWith("exec ", StringComparison.Ordinal) || lines[^2].StartsWith("exit ", StringComparison.Ordinal)), $"{script} is not one group of commands that ends by leaving.");
            read++;
        }

        Assert.Equal(20, read);
    }

    [Fact]
    public void AJobWhoseScriptIsWrittenOverWhileItRunsEndsAsItBegan()
    {
        var bash = Shell.Bash();

        if (bash is null)
        {
            Assert.False(OperatingSystem.IsWindows(), "Windows machines here carry a bash.");
            return;
        }

        using var root = new TemporaryDirectory();
        var script = Checkout(root.Path);
        var data = Path.Combine(root.Path, "data");
        var ran = Forward(Path.Combine(root.Path, "ran-on"));

        // The job writes a longer file over the script that started it, every line of which leaves a mark where bash reads on.
        File.WriteAllText(
            Path.Combine(Path.GetDirectoryName(script)!, "edit"),
            $"#!/usr/bin/env bash\nfor line in $(seq 2000); do echo 'touch \"{ran}\"'; done > '{Forward(script)}'\necho edited\n");

        var run = Shell.Run(bash, [Forward(script), "edit"], environment: new Dictionary<string, string> { ["EquityBrief__DataRoot"] = Forward(data) });

        Assert.True(run.ExitCode == 0, run.Output);
        Assert.Equal("edited", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(data, "logs", "edit"), "*.clean.log"))).Trim());
        Assert.Contains("touch", File.ReadAllText(script), StringComparison.Ordinal);
        Assert.False(File.Exists(ran), "The script read on into what was written over it.");
    }
}
