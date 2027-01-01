namespace EquityBrief.Core.Configuration;

// What a run started by hand waits for: the night, the AI stock picker, the picks proof, the site sweep and a fill check, each
// read off the files the runs hold under the data root. A run the scheduler starts is marked by the script that starts it, and
// hands that mark to every process it starts; a run carrying no mark was started by hand, at a command or from a page's press. It
// waits before it begins, and a long one waits again at each of its safe points, where it holds no lock the night needs.
// see: Nothing started by hand runs while the night or the picker or the proof or the sweep or a fill check runs
public static class HandRuns
{
    public const string StartedByKey = "EquityBrief__StartedBy";

    public const string Scheduler = "scheduler";

    // The operator's own data root, named to a run over a copy, which waits for the runs over the store it was copied from.
    public const string BesideKey = "EquityBrief__BesideDataRoot";

    public static readonly TimeSpan Poll = TimeSpan.FromSeconds(15);

    // The runs waited for, which wait for none of the others themselves, and the merge's own migrations, which the merge script
    // applies only once nothing runs. What a page asks for by itself ends in seconds and waits for nothing. The work after the
    // night carries the night's order changes, the proof and the sweep.
    static readonly string[] WaitedFor = ["nightly", "judge-pick", "picks-proof", "site-sweep", "fill-check", RunningWork.AfterNight];

    // The runs that wait and are held as one started by hand, whoever starts them: the month's winners are started as the verdict sums
    // end, at whatever hour that is.
    static readonly string[] AlwaysWait = ["month-winners"];

    // Takes the scheduler's mark off such a run as it begins, before anything reads it.
    public static void TakeTheMarkOff(string verb, Marks? marks = null)
    {
        if (AlwaysWait.Contains(verb, StringComparer.Ordinal))
        {
            (marks ?? Own).Set(StartedByKey, string.Empty);
        }
    }

    // Where a run's marks are read and its own is set, the process's environment wherever none is handed in.
    public sealed record Marks(Func<string, string?> Read, Action<string, string> Set);

    static readonly Marks Own = new(Environment.GetEnvironmentVariable, Environment.SetEnvironmentVariable);

    // Whether this run was started by hand, at a command or from a page's press: it carries no mark of the scheduler's.
    public static bool ByHand(Marks? marks = null) => (marks ?? Own).Read(StartedByKey) is not { Length: > 0 };

    // The run going now that one started by hand waits for, in the words a page names it by; none where none is going.
    public static string? Going(string dataRoot)
    {
        if (NightLock.Holder(dataRoot) is not null)
        {
            return RunningWork.WordsFor(WaitedFor[0]);
        }

        var held = RunningWork.Held(dataRoot).Where(run => run.Process != Environment.ProcessId).Select(run => run.Verb).ToArray();

        return WaitedFor.FirstOrDefault(verb => held.Contains(verb, StringComparer.Ordinal)) is { } going ? RunningWork.WordsFor(going) : null;
    }

    // Before a verb begins. A run among those waited for marks itself as the scheduler's, so what it starts never waits for it.
    // The verdict sums wait by themselves for these and the monthly run, whoever started them, so they wait for nothing here.
    // see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
    public static async Task BeforeAsync(string dataRoot, string verb, TextWriter output, Func<TimeSpan, CancellationToken, Task>? wait = null, Marks? marks = null, CancellationToken cancellation = default)
    {
        if (verb == "migrate" || verb == Verdicts.VerdictWait.Verb || RunningWork.IsAsk(verb))
        {
            return;
        }

        // A run waiting here says so under the waiting folder, and names itself as running only once its wait has ended.
        // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
        if (verb != WaitedFor[0] && MustGiveWay(dataRoot, marks) is not null)
        {
            using (RunningWork.Waiting(dataRoot, verb))
            {
                await GiveWayAsync(dataRoot, verb, output, wait, marks, cancellation);
            }
        }

        if (WaitedFor.Contains(verb, StringComparer.Ordinal))
        {
            (marks ?? Own).Set(StartedByKey, Scheduler);
        }
    }

    // At a safe point of a long run: nothing for the scheduler's, and for one started by hand a wait until none of the runs is
    // going, said once for each it waits for.
    public static async Task GiveWayAsync(string dataRoot, string verb, TextWriter output, Func<TimeSpan, CancellationToken, Task>? wait = null, Marks? marks = null, CancellationToken cancellation = default)
    {
        string? said = null;

        while (MustGiveWay(dataRoot, marks) is { } going)
        {
            if (said != going)
            {
                await output.WriteLineAsync($"{verb}: started by hand, so it waits until {going} has finished");
                said = going;
            }

            await (wait ?? Task.Delay)(Poll, cancellation);
        }
    }

    // The run going now that this one, started by hand, waits for; none for the scheduler's.
    public static string? MustGiveWay(string dataRoot, Marks? marks = null) =>
        !ByHand(marks) ? null
            : Going(dataRoot) ?? (Beside(marks) is { } root ? Going(root) : null);

    // The data root the store a run works on was copied from, where the run was told of one that stands; none for any other run.
    public static string? Beside(Marks? marks = null) =>
        (marks ?? Own).Read(BesideKey) is { Length: > 0 } root && Directory.Exists(root) ? root : null;
}
