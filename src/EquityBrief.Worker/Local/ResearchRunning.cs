using EquityBrief.Core.Research;

namespace EquityBrief.Worker.Local;

// The file the Sunday research run holds open from its start to its end, its tests among them, which hold neither the local
// model's lock nor the drain's for most of their hours; the twenty nights' sweep waits while it is held.
// see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
public static class ResearchRunning
{
    public const string FileName = "research.lock";

    public static string PathUnder(string dataRoot) => Path.Combine(dataRoot, WorkerDrainLauncher.CopiesFolder, FileName);

    // Held for the run, or none where another process holds it, which never stops the run.
    public static FileStream? Hold(string dataRoot)
    {
        Directory.CreateDirectory(Path.Combine(dataRoot, WorkerDrainLauncher.CopiesFolder));

        try
        {
            return new FileStream(PathUnder(dataRoot), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }

    // Whether a research run holds the file now.
    public static bool Held(string dataRoot)
    {
        if (!File.Exists(PathUnder(dataRoot)))
        {
            return false;
        }

        try
        {
            using var probe = new FileStream(PathUnder(dataRoot), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            return false;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }
}
