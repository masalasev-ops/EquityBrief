using EquityBrief.Core.Configuration;
using EquityBrief.Core.Research;

namespace EquityBrief.Worker.Research;

// One drain at a time over a store.
//
// Every press starts a drain and the night starts one, so without this several could run at
// once, each taking the next request, and the order the queue page states would not be the
// order passes run in. A drain holds a file under the data root open, shared with nobody, for
// as long as it runs but while it waits out a peak window, or started by hand waits for the night
// or the picker, holding no request, and one started while another holds it waits for it to let go and then takes whatever the other left. A
// claim is still one write only one drain can make, so a drain that got past this by any other
// route would still take nothing another holds.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
public static class DrainLock
{
    public const string FileName = "drain.lock";

    // Held until the returned value is disposed. The pause is handed in, so a test decides
    // when the drain holding it ends rather than waiting on the machine.
    public static async Task<IDisposable> AcquireAsync(string dataRoot, Func<Task> pause, CancellationToken cancellation = default)
    {
        var folder = Path.Combine(dataRoot, WorkerDrainLauncher.CopiesFolder);

        Directory.CreateDirectory(folder);

        var path = Path.Combine(folder, FileName);

        while (true)
        {
            cancellation.ThrowIfCancellationRequested();

            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                await pause();
            }
        }
    }

    // The lock a drain holds after its safe point between two reports: the same one where nothing it gives way to is going, and
    // otherwise let go for as long as that runs and taken again, since the AI stock picker takes this lock to write its picks.
    // see: Nothing started by hand runs while the night or the picker or the proof or the sweep or a fill check runs
    public static async Task<IDisposable> GiveWayAsync(
        string dataRoot, IDisposable held, string verb, TextWriter output, Func<Task> pause,
        Func<TimeSpan, CancellationToken, Task>? wait = null, HandRuns.Marks? marks = null, CancellationToken cancellation = default)
    {
        if (HandRuns.MustGiveWay(dataRoot, marks) is null)
        {
            return held;
        }

        held.Dispose();
        await HandRuns.GiveWayAsync(dataRoot, verb, output, wait, marks, cancellation);

        return await AcquireAsync(dataRoot, pause, cancellation);
    }
}
