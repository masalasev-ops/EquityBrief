using System.Diagnostics;
using System.Globalization;

namespace EquityBrief.Core.Configuration;

// What every long job and every run started by hand runs under, so the machine stays free for the operator's own work:
// below-normal priority and at most half the machine's processors. A process one of them starts is under both already and says so
// through its environment, so it is not halved again. macOS holds no process to some of its processors, so a job there is held by
// its priority alone.
// see: Every long job runs below the operator's own work, at below-normal priority on at most half the machine's cores
// see: Every worker run started by hand keeps to half the cores below the operator's own work
public static class JobLimits
{
    // The long jobs by the verb each runs under, held whoever starts them: the verdict sums, the AI stock picker, the off-peak
    // run, the local run with the research run, the monthly run and the site sweep.
    public static readonly IReadOnlyList<string> Verbs = ["verdict-sums", RunningWork.Picker, "off-peak", "local-run", RunningWork.Monthly, "site-sweep"];

    // The first instant every long job ran held, so one recorded as started before it had every processor.
    public static readonly DateTimeOffset HeldFrom = new(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);

    // The night and a merge's own migrations, which keep their pace whoever starts them.
    static readonly string[] OwnPace = ["nightly", "migrate"];

    const string HeldAlready = "EquityBrief__JobHeld";

    // Whether a run under a verb is held: a long job always, and any other started by hand but the night, a merge's migrations and
    // what a page asks for by itself, which ends in seconds.
    public static bool Holds(string verb, bool byHand) =>
        Verbs.Contains(verb, StringComparer.Ordinal)
        || (byHand && !OwnPace.Contains(verb, StringComparer.Ordinal) && !RunningWork.IsAsk(verb));

    public static int Half(int processors) => Math.Max(1, processors / 2);

    // The upper half of the processors, so the first of them, which the system uses most, stay free.
    public static nint MaskOf(int processors) => processors is < 2 or > 64
        ? 0
        : (nint)(((1UL << Half(processors)) - 1) << (processors - Half(processors)));

    // This process held where its verb is a long job's or it was started by hand, with what it now runs under read back off the
    // process; none for any other.
    public static string? Hold(string verb)
    {
        if (!Holds(verb, HandRuns.ByHand()) || Environment.GetEnvironmentVariable(HeldAlready) is not null)
        {
            return null;
        }

        using var process = Process.GetCurrentProcess();
        var processors = Environment.ProcessorCount;

        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;

            if ((OperatingSystem.IsWindows() || OperatingSystem.IsLinux()) && MaskOf(processors) is var mask and not 0)
            {
                process.ProcessorAffinity = mask;
            }
        }
        catch (Exception refused) when (refused is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return $"{verb}: the system refused to hold this run below your own work: {refused.Message}";
        }

        Environment.SetEnvironmentVariable(HeldAlready, "1");

        return $"{verb}: runs at {Said(process, processors)}";
    }

    // What a process runs under, read off the process itself.
    public static string Said(Process process, int processors)
    {
        process.Refresh();

        var held = OperatingSystem.IsWindows() || OperatingSystem.IsLinux()
            ? System.Numerics.BitOperations.PopCount((ulong)process.ProcessorAffinity)
            : processors;

        return string.Create(CultureInfo.InvariantCulture, $"{(process.PriorityClass == ProcessPriorityClass.BelowNormal ? "below-normal" : process.PriorityClass.ToString().ToLowerInvariant())} priority on {held} of {processors} processors");
    }
}
