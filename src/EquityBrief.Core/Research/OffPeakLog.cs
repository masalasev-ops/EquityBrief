using System.Globalization;
using System.Text;

namespace EquityBrief.Core.Research;

// One step as a run's log holds it: when it started and ended, and what it exited with, none where it has not.
public sealed record OffPeakStepRead(OffPeakStep Step, DateTimeOffset? Started, DateTimeOffset? Ended, int? ExitCode);

// The newest off-peak run as its log holds it. Going is whether a process holds the run's lock now, so a run that died reads as
// stopped and never as going.
public sealed record OffPeakRead(DateTimeOffset Started, DateTimeOffset? Ended, bool Going, IReadOnlyList<OffPeakStepRead> Steps, IReadOnlyList<(DateTimeOffset At, string Text)> Lines)
{
    // The step running now, none between two and none in a run that is not going.
    public OffPeakStepRead? Now => Going ? Steps.LastOrDefault(step => step.Started is not null && step.Ended is null) : null;

    // Whether the run ended and every step it started ended at nought.
    public bool WithoutError => Ended is not null && Steps.All(step => step.Started is null || step.ExitCode == 0);
}

// The off-peak run's own log, a file a run under the data root, appended to as the run goes, and the lock that
// keeps two from running at once. A line is an instant, a kind and its text, apart by tabs. It is a file and not a store, since
// nothing is worked from it: each step's own rows are in the run log.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
public sealed class OffPeakLog : IDisposable
{
    public const string FolderName = "offpeak";

    public const string LockName = "offpeak.lock";

    // How long a run that ended in an error is kept, the scheduled jobs' own logs the same.
    public static readonly TimeSpan KeptWithAnError = TimeSpan.FromDays(30);

    const string Extension = ".log";
    const string Stamp = "yyyyMMdd'T'HHmmss'Z'";
    const string Instant = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    const string StepKind = "step";
    const string DoneKind = "done";
    const string LineKind = "line";
    const string EndKind = "end";

    // How many times the lock is tried, a fifth of a second apart, since a page reading whether a run is going opens it for as
    // long as the read takes.
    const int Attempts = 10;
    static readonly TimeSpan Apart = TimeSpan.FromMilliseconds(200);

    readonly FileStream held;
    readonly StreamWriter writer;
    readonly Lock writing = new();

    OffPeakLog(FileStream held, StreamWriter writer)
    {
        this.held = held;
        this.writer = writer;
    }

    static string FolderIn(string dataRoot) => Path.Combine(dataRoot, FolderName);

    // The run begun at an instant, or none where another is going.
    public static OffPeakLog? Begin(string dataRoot, DateTimeOffset at)
    {
        Directory.CreateDirectory(FolderIn(dataRoot));

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var held = new FileStream(Path.Combine(FolderIn(dataRoot), LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var file = Path.Combine(FolderIn(dataRoot), at.UtcDateTime.ToString(Stamp, CultureInfo.InvariantCulture) + Extension);

                RemoveDone(dataRoot, at);

                return new OffPeakLog(held, new StreamWriter(new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" });
            }
            catch (IOException) when (attempt < Attempts)
            {
                Thread.Sleep(Apart);
            }
            catch (IOException)
            {
                return null;
            }
        }
    }

    // As a run starts, the runs before it that ended with every step at nought are removed, and one a step of which stopped, or
    // that never ended, once it started more than 30 days before. The lock is held, so none of them is going.
    // see: A scheduled job's log is removed as its next run starts, and one that ended in an error is kept 30 days
    static void RemoveDone(string dataRoot, DateTimeOffset at)
    {
        foreach (var earlier in Directory.GetFiles(FolderIn(dataRoot), "*" + Extension))
        {
            if (Read(earlier, false) is { } run && (run.Started < at - KeptWithAnError || run.WithoutError))
            {
                try
                {
                    File.Delete(earlier);
                }
                catch (Exception held) when (held is IOException or UnauthorizedAccessException)
                {
                    // Read by a page this moment; the next run removes it.
                }
            }
        }
    }

    public void StepStarted(DateTimeOffset at, OffPeakStep step) => Write(at, StepKind, step.Name);

    public void StepEnded(DateTimeOffset at, OffPeakStep step, int exitCode) =>
        Write(at, DoneKind, FormattableString.Invariant($"{step.Name} {exitCode}"));

    public void Line(DateTimeOffset at, string text) => Write(at, LineKind, text);

    public void Ended(DateTimeOffset at) => Write(at, EndKind, string.Empty);

    void Write(DateTimeOffset at, string kind, string text)
    {
        // A step prints on two streams at once.
        lock (writing)
        {
            writer.WriteLine(at.UtcDateTime.ToString(Instant, CultureInfo.InvariantCulture) + "\t" + kind + "\t" + text.ReplaceLineEndings(" "));
        }
    }

    public void Dispose()
    {
        writer.Dispose();
        held.Dispose();
    }

    // Whether a process holds the run's lock now.
    public static bool IsGoing(string dataRoot)
    {
        var path = Path.Combine(FolderIn(dataRoot), LockName);

        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

            return false;
        }
        catch (Exception gone) when (gone is FileNotFoundException or UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    // The run going now and the step it is on, which a drawing kept of the queue page stands on; empty where none is going.
    public static string StandingOn(string dataRoot) =>
        IsGoing(dataRoot) && Newest(dataRoot) is { } run
            ? run.Started.UtcDateTime.ToString(Stamp, CultureInfo.InvariantCulture) + " " + (run.Now?.Step.Name ?? string.Empty)
            : string.Empty;

    // The newest run, or none where none has been kept. A line still being written, or one this build does not know, is left out.
    public static OffPeakRead? Newest(string dataRoot)
    {
        var folder = FolderIn(dataRoot);

        if (!Directory.Exists(folder) || Directory.EnumerateFiles(folder, "*" + Extension).Max(StringComparer.Ordinal) is not { } newest)
        {
            return null;
        }

        // Asked before the file is read, so a run that ends between the two reads as going with every line and never as one that died.
        return Read(newest, IsGoing(dataRoot));
    }

    // One run's file, or none where its name is no run's.
    static OffPeakRead? Read(string file, bool going)
    {
        if (!DateTimeOffset.TryParseExact(Path.GetFileNameWithoutExtension(file), Stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var started))
        {
            return null;
        }

        var steps = OffPeakSteps.All.ToDictionary(step => step.Name, step => new OffPeakStepRead(step, null, null, null), StringComparer.Ordinal);
        var lines = new List<(DateTimeOffset At, string Text)>();
        DateTimeOffset? ended = null;

        using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), Encoding.UTF8);

        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('\t', 3);

            if (parts.Length < 3 || !DateTimeOffset.TryParseExact(parts[0], Instant, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at))
            {
                continue;
            }

            switch (parts[1])
            {
                case StepKind when steps.TryGetValue(parts[2], out var begun):
                    steps[parts[2]] = begun with { Started = at };
                    break;
                case DoneKind when parts[2].Split(' ') is [var name, var code] && steps.TryGetValue(name, out var done) && int.TryParse(code, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var exit):
                    steps[name] = done with { Ended = at, ExitCode = exit };
                    break;
                case LineKind:
                    lines.Add((at, parts[2]));
                    break;
                case EndKind:
                    ended = at;
                    break;
            }
        }

        return new OffPeakRead(started, ended, going && ended is null, [.. OffPeakSteps.All.Select(step => steps[step.Name])], lines);
    }
}
