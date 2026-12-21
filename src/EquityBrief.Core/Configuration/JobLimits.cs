using System.Diagnostics;
using System.Globalization;

namespace EquityBrief.Core.Configuration;

// What every long job runs under, so the machine stays free for the operator's own work: below-normal priority and at most half
// the machine's processors. A process a long job starts is under both already and says so through its environment, so it is not
// halved again. macOS holds no process to some of its processors, so a job there is held by its priority alone.
// see: Every long job runs below the operator's own work, at below-normal priority on at most half the machine's cores
public static class JobLimits
{
    // The long jobs by the verb each runs under: the weekly sums, the AI stock picker, the off-peak run, the local runs with the
    // research run, the monthly run and the site sweep.
    public static readonly IReadOnlyList<string> Verbs = ["verdict-sums", RunningWork.Picker, "off-peak", "local-run", "loop-month", "site-sweep"];

    const string HeldAlready = "EquityBrief__JobHeld";

    public static int Half(int processors) => Math.Max(1, processors / 2);

    // The upper half of the processors, so the first of them, which the system uses most, stay free.
    public static nint MaskOf(int processors) => processors is < 2 or > 64
        ? 0
        : (nint)(((1UL << Half(processors)) - 1) << (processors - Half(processors)));

    // This process held where its verb is a long job's, with what it now runs under read back off the process; none for any other.
    public static string? Hold(string verb)
    {
        if (!Verbs.Contains(verb, StringComparer.Ordinal) || Environment.GetEnvironmentVariable(HeldAlready) is not null)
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
