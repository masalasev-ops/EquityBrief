using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.Verdicts;

// What a sums run waits for, whoever started it: the night, the work after it, the AI stock picker, the picks proof, the site
// sweep, a fill check and the monthly run, each read off the files the runs hold under the data root; and, where the operator gave
// the monthly run and its sums hours to work in, those. It waits before it begins and at each safe point between two rules, saying
// so under the waiting folder and naming itself as running only once none of them is going, so a run under way stops at its next
// safe point when one appears. A second sums run started while one waits or runs ends at once, naming it.
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
// see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days
// see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
public sealed class VerdictWait : IDisposable
{
    public const string Verb = "verdict-sums";

    // The runs waited for, the night first, the monthly run under the verb of its script and of its worker alike.
    static readonly string[] WaitedFor = ["nightly", RunningWork.Picker, RunningWork.AfterNight, "picks-proof", "site-sweep", "fill-check", "monthly", RunningWork.Monthly];

    // Those waited for though they only say they wait: the picker and the work after the night, which begin once no run is writing
    // and so would wait for the sums to end, and a monthly run between its hours, whose figures the sums are worked from.
    // see: A sums run also waits for the work after the night, and for a picker or a monthly run that only says it waits
    static readonly string[] WaitedForAsTheyWait = [RunningWork.Picker, RunningWork.AfterNight, RunningWork.Monthly];

    readonly string dataRoot;
    readonly IClock clock;
    readonly TextWriter output;
    readonly Func<TimeSpan, CancellationToken, Task> wait;
    RunningWork? named;

    VerdictWait(string dataRoot, IClock clock, TextWriter output, Func<TimeSpan, CancellationToken, Task> wait)
    {
        this.dataRoot = dataRoot;
        this.clock = clock;
        this.output = output;
        this.wait = wait;
    }

    // The run going now that a sums run waits for, in the words a page names it by; none where none is going.
    public static string? Going(string dataRoot)
    {
        if (NightLock.Holder(dataRoot) is not null)
        {
            return RunningWork.WordsFor(WaitedFor[0]);
        }

        string[] held =
        [
            .. RunningWork.Held(dataRoot)
                .Concat(RunningWork.Waits(dataRoot).Where(run => WaitedForAsTheyWait.Contains(run.Verb, StringComparer.Ordinal)))
                .Where(run => run.Process != Environment.ProcessId)
                .Select(run => run.Verb),
        ];

        return WaitedFor.FirstOrDefault(verb => held.Contains(verb, StringComparer.Ordinal)) is { } going ? RunningWork.WordsFor(going) : null;
    }

    // What this run waits for now, a run going before its own hours, in the words its log says; none where it may work.
    string? Until() => Going(dataRoot) is { } going ? going + " has finished" : MonthlyHours.Until(dataRoot, clock, TimeSpan.Zero);

    // The lowest process of another sums run waiting or running now; none where this is the only one.
    public static int? Another(string dataRoot) =>
        RunningWork.Held(dataRoot).Concat(RunningWork.Waits(dataRoot))
            .Where(run => run.Verb == Verb && run.Process != Environment.ProcessId)
            .Select(run => (int?)run.Process)
            .Min();

    // A sums run begun: none where another waits or runs, which it says; otherwise this one, once none of the runs it waits for
    // is going, named as running until it is disposed.
    public static async Task<VerdictWait?> BeginAsync(string dataRoot, IClock clock, TextWriter output, Func<TimeSpan, CancellationToken, Task>? wait = null, CancellationToken cancellation = default)
    {
        if (Another(dataRoot) is { } other)
        {
            await output.WriteLineAsync(Ends(other));

            return null;
        }

        var waiting = RunningWork.Waiting(dataRoot, Verb);

        // Two started together each read the other once both say they wait, and the one of the higher process gives way.
        if (Another(dataRoot) is { } beside && beside < Environment.ProcessId)
        {
            waiting?.Dispose();
            await output.WriteLineAsync(Ends(beside));

            return null;
        }

        var run = new VerdictWait(dataRoot, clock, output, wait ?? Task.Delay);

        await run.WaitAsync(waiting, "waits", cancellation);

        return run;
    }

    // At a safe point between two rules: where a run waited for has appeared or this run's hours have closed, it stops there, says
    // so under the waiting folder until neither holds it, and names itself as running again.
    public async Task SafePointAsync(CancellationToken cancellation = default)
    {
        if (Until() is null)
        {
            return;
        }

        var waiting = RunningWork.Waiting(dataRoot, Verb);

        named?.Dispose();
        named = null;

        await WaitAsync(waiting, "stops at a safe point", cancellation);
    }

    // The waiting file is let go only once the running one is held, so another sums run never finds neither.
    async Task WaitAsync(RunningWork? waiting, string words, CancellationToken cancellation)
    {
        using (waiting)
        {
            string? said = null;

            while (Until() is { } until)
            {
                if (said != until)
                {
                    await output.WriteLineAsync($"{Verb}: {words} until {until}");
                    said = until;
                }

                await wait(HandRuns.Poll, cancellation);
            }

            named = RunningWork.Begin(dataRoot, Verb, waited: true);
        }
    }

    static string Ends(int other) => FormattableString.Invariant($"{Verb}: another sums run, process {other}, is waiting or running, so this one ends");

    public void Dispose() => named?.Dispose();
}
