using System.Diagnostics;
using System.Text;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;

namespace EquityBrief.Worker.Research;

// The worker's off-peak verb, which the scheduled script and the queue page's press both start. It runs the steps one after
// another, each a process of its own started from the build this one runs from, so each takes its own locks and writes its own rows
// as it does run by hand; a step that stops leaves the rest to run; and every line a step prints is kept with the moment it was
// printed, beside the step it came from and how long that took. One run at a time: a second started while one is going says so and
// starts nothing. It answers what the drain answered.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
// see: The night queues its report requests and starts neither the drain nor the labeller, and the off-peak run starts both five minutes after each peak window ends
public sealed class OffPeakDesk(IClock clock, string dataRoot, TextWriter output, Func<OffPeakStep, Action<string>, Task<int>> run)
{
    // What a run answers where another is going.
    public const int Refused = 3;

    public async Task<int> RunAsync()
    {
        using var log = OffPeakLog.Begin(dataRoot, clock.UtcNow);

        if (log is null)
        {
            output.WriteLine($"{OffPeakSteps.Verb}: an off-peak run is going already, so nothing was started");

            return Refused;
        }

        var drained = 0;

        foreach (var step in OffPeakSteps.All)
        {
            int ended;

            void Say(string line)
            {
                output.WriteLine(line);
                log.Line(clock.UtcNow, line);
            }

            log.StepStarted(clock.UtcNow, step);

            try
            {
                ended = await run(step, Say);
            }
            catch (Exception failure) when (failure is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                Say($"{step.Name}: its process did not start: {failure.Message}");
                ended = 1;
            }

            if (ended != 0)
            {
                Say(FormattableString.Invariant($"{OffPeakSteps.Verb}: {step.Name} stopped with {ended}{(step == OffPeakSteps.All[^1] ? string.Empty : ", and the rest runs")}"));
            }

            log.StepEnded(clock.UtcNow, step, ended);

            if (step.Name == OffPeakSteps.Drain)
            {
                drained = ended;
            }
        }

        log.Ended(clock.UtcNow);

        return drained;
    }

    // One step run to its end from the worker's assembly named, each line it prints on either stream handed on as it comes. It
    // inherits this process's settings, the data root's and the secrets file's among them.
    public static async Task<int> StepAsync(string assembly, OffPeakStep step, Action<string> said)
    {
        var start = new ProcessStartInfo(WorkerDrainLauncher.Executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        start.ArgumentList.Add(assembly);

        foreach (var argument in step.Arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };

        process.OutputDataReceived += (_, line) => { if (line.Data is { Length: > 0 } text) { said(text); } };
        process.ErrorDataReceived += (_, line) => { if (line.Data is { Length: > 0 } text) { said(text); } };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();

        return process.ExitCode;
    }
}
