using System.Diagnostics;
using EquityBrief.Core.Components;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Merge;

// From the 24.47 correction of 2026-11-28 what tools/merge asks before it merges anything: whether a writer is running, read
// off the machine's processes and the run log. Every worker process but its own is a writer, the night, the off-peak run,
// the local run, the monthly run, a ledger or folded build and the store's copy each running as one, named by the copy of a
// commit it runs from under the data root's nights folder, or by its own folder where it runs from elsewhere; the night's lock
// held names the night; and with any writer running the run log's newest rows are named beside them, the run and the stage
// each wrote, so the operator reads which run it is. It writes nothing.
// see: The merge script refuses while any writer runs and names it, read off the machine's processes and the run log
// A run that says it waits, for its time or for another run, is no writer until its wait ends, but for a merge carrying a
// migration, which the waiting run's build would then meet unmigrated.
// see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
public sealed class MergeGuard(string dataRoot, string databaseFile, bool migrating = false) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.RunLog, Touch.Read),
        ],
        Feeds: []);

    public const string Verb = "writers";

    // What tools/merge passes where the pull request carries a migration.
    public const string MigratingFlag = "--migrating";

    const string OffPeakRun = "off-peak";

    // The off-peak run's steps, each a process of its own.
    static readonly string[] OffPeakSteps = ["drain", "label-news"];

    // What the verb answers where a writer runs, which tools/merge refuses on.
    public const int Refused = 3;

    // The run log's rows named beside a running writer.
    public const int NewestRows = 3;

    // The name every worker process runs under, whatever copy or build it runs from.
    public const string WorkerProcess = "EquityBrief.Worker";

    const string Newest = "SELECT run_id, stage, COALESCE(ended_at, started_at) FROM run_log ORDER BY COALESCE(ended_at, started_at) DESC LIMIT $rows;";

    // The copy of a commit a worker's file runs from: the folder under the data root's nights folder holding it, none where it
    // runs from elsewhere or its file could not be read.
    public static string? CopyOf(string? executable, string nightsFolder)
    {
        if (executable is null)
        {
            return null;
        }

        var relative = Path.GetRelativePath(Path.GetFullPath(nightsFolder), Path.GetFullPath(executable));

        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative)
            ? null
            : relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
    }

    // One running worker in words: the copy it runs from, or its own folder, or that its file could not be read.
    public static string WriterWords(int process, string? executable, string nightsFolder) =>
        CopyOf(executable, nightsFolder) is { } copy
            ? FormattableString.Invariant($"a worker, process {process}, running from the night copy {copy}")
            : executable is { } file
                ? FormattableString.Invariant($"a worker, process {process}, running from {Path.GetDirectoryName(file)}")
                : FormattableString.Invariant($"a worker, process {process}, whose file could not be read");

    public async Task<int> RunAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var nights = Path.Combine(dataRoot, EquityBrief.Core.Configuration.NightBuild.CopiesFolder);
        var writers = new List<string>();
        var waits = Core.Configuration.RunningWork.Waits(dataRoot);
        var held = Core.Configuration.RunningWork.Held(dataRoot);
        HashSet<int> waiting = migrating ? [] : [.. waits.Select(run => run.Process)];

        // The off-peak run writes nothing itself and waits on its step, so it waits while its step does.
        if (!migrating && waits.Any(run => OffPeakSteps.Contains(run.Verb, StringComparer.Ordinal))
            && !held.Any(run => OffPeakSteps.Contains(run.Verb, StringComparer.Ordinal) && !waiting.Contains(run.Process)))
        {
            waiting.UnionWith(held.Where(run => run.Verb == OffPeakRun).Select(run => run.Process));
        }

        if (waiting.Count > 0)
        {
            output.WriteLine("writers: waiting, so not counted: " + string.Join("; ", waits.Concat(held.Where(run => run.Verb == OffPeakRun && waiting.Contains(run.Process)))
                .Select(run => FormattableString.Invariant($"the worker's {run.Verb}, process {run.Process}"))));
        }

        foreach (var process in Process.GetProcessesByName(WorkerProcess))
        {
            using (process)
            {
                if (process.Id == Environment.ProcessId || waiting.Contains(process.Id))
                {
                    continue;
                }

                string? file = null;

                try
                {
                    file = process.MainModule?.FileName;
                }
                catch (Exception fault) when (fault is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
                {
                }

                writers.Add(WriterWords(process.Id, file, nights));
            }
        }

        // A worker started through `dotnet`, as the night and the AI stock picker are, runs under that name and not its own, so each
        // run is also read off the file it holds under the data root; its verb is read there too. A run that waits holds none of
        // those, so a merge carrying a migration reads the files the waiting ones hold beside them.
        // see: A sums run also waits for the work after the night, and for a picker or a monthly run that only says it waits
        var named = writers.Count;

        writers.AddRange(held.Concat(migrating ? waits : []).Distinct()
            .Where(run => run.Process != Environment.ProcessId && !waiting.Contains(run.Process) && !writers.Take(named).Any(words => words.StartsWith(FormattableString.Invariant($"a worker, process {run.Process},"), StringComparison.Ordinal)))
            .Select(run => FormattableString.Invariant($"the worker's {run.Verb}, process {run.Process}")));

        if (Core.Configuration.NightLock.Holder(dataRoot) is { } holder)
        {
            writers.Add($"the night, holding its lock ({holder})");
        }

        if (writers.Count == 0)
        {
            output.WriteLine("writers: none running");

            return 0;
        }

        output.WriteLine("writers: running now: " + string.Join("; ", writers));

        if (File.Exists(databaseFile))
        {
            var opened = StoreConnection.Builder(databaseFile);

            opened.Mode = SqliteOpenMode.ReadOnly;

            await using var connection = new SqliteConnection(opened.ConnectionString);
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = Newest;
            command.Parameters.AddWithValue("$rows", NewestRows);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                output.WriteLine($"writers: the run log's newest row: {reader.GetString(0)}, {reader.GetString(1)}, at {reader.GetString(2)}");
            }
        }

        return Refused;
    }
}
