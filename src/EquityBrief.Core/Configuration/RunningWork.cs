using System.Globalization;

namespace EquityBrief.Core.Configuration;

// What is running over a data root now: each worker run, and the read surface's proof and sweep, holds a file of its own under
// the data root for as long as it runs, named by its verb and its process, so another process reads which runs are going without
// reading any process's command line. The operating system closes the file for a process that ends from outside, so a run that
// dies gives it up; a file left behind on a system that does not remove it on close is held by nothing and names nothing.
// see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs
// see: The merge script refuses while any writer runs and names it, read off the machine's processes and the run log
public sealed class RunningWork : IDisposable
{
    public const string FolderName = "running";

    const string Extension = ".lock";

    // The asks a page makes by itself and the guard's own verb, which write a row or nothing and end in seconds, name no run.
    static readonly string[] Asks = ["quote", "analysts", "analyst-ratings", "idea-box", "writers"];

    // The runs that work through the night at their own pace and wait out the peak hours, which a redraw does not wait for. The
    // off-peak run writes nothing itself: each of its steps names its own. The verdict sums write tables of their own that no
    // drawing reads before their run has finished.
    static readonly string[] Background = ["drain", "label-news", "off-peak", "verdict-sums"];

    // Where a run waiting for its time or for another run says so, holding nothing back: no redraw, no run started by hand and,
    // but for a merge carrying a migration, no merge waits on a file there.
    public const string WaitingFolderName = "waiting";

    // How long before its own work a run waiting by the clock names itself as running.
    // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
    public static readonly TimeSpan Ahead = TimeSpan.FromMinutes(10);

    // The runs that wait for their time or for other runs before they read or write anything, which name themselves only once
    // the wait ends or is within ten minutes of ending, so a wait holds back no other run. The work after the night waits for the
    // night and, its order changes written, for the operator's surface to draw the night's first pages; the AI stock picker waits
    // for every run writing to end; and the monthly run names itself as it begins, and lets that go while it waits for hours it
    // was given.
    // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
    // see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    // see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days
    static readonly string[] WaitFirst = ["fill-check", "site-sweep", "verdict-sums", Picker, AfterNight, Monthly];

    // Where the operator's surface says it serves, under a file of its own held for as long as it does, and when its newest
    // drawing of the night's first pages began, written into that file.
    public const string SurfaceFolderName = "surface";

    // The verb the AI stock picker runs under.
    public const string Picker = "judge-pick";

    // The verb the night starts as its last step: the night's order changes, then the proof and the sweep.
    public const string AfterNight = "after-night";

    // The verb the monthly run works under.
    public const string Monthly = "loop-month";

    // The longest the work after the night waits for the surface to draw the night's first pages; past it the work goes on and
    // says so, and a page drawn before the night is still drawn as it is asked for rather than answered from that drawing.
    public static readonly TimeSpan SurfaceWait = TimeSpan.FromMinutes(15);

    const string Instant = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    readonly FileStream held;

    RunningWork(FileStream held) => this.held = held;

    // The run named, held until it is disposed or the process ends. None for a page's ask, for a run that waits first until it
    // says its wait has ended, where no data root stands, or where the file cannot be made, which never stops a run.
    public static RunningWork? Begin(string dataRoot, string verb, bool waited = false) =>
        Asks.Contains(verb, StringComparer.Ordinal) || (!waited && WaitFirst.Contains(verb, StringComparer.Ordinal))
            ? null
            : Hold(dataRoot, FolderName, verb);

    // A run waiting for its time or for another run, said under the waiting folder until it is disposed or the process ends.
    public static RunningWork? Waiting(string dataRoot, string verb) => Hold(dataRoot, WaitingFolderName, verb);

    // The operator's surface, said under the surface folder for as long as it serves, its file open to be read beside it.
    public static RunningWork? Serving(string dataRoot) => Hold(dataRoot, SurfaceFolderName, "surface", FileShare.Read);

    // Where the operator's surface says it draws the main screens again, under a file of its own held while it draws them.
    public const string RedrawFolderName = "redrawing";

    // The operator's surface drawing the main screens again, said under the redrawing folder until it is disposed.
    public static RunningWork? Redrawing(string dataRoot) => Hold(dataRoot, RedrawFolderName, "redraw", FileShare.Read);

    // Whether any surface is drawing the main screens again now.
    public static bool Redraws(string dataRoot) => HeldIn(dataRoot, RedrawFolderName).Count > 0;

    // When a run waiting by the clock for its work names itself as running: ten minutes before, or at once where less is left.
    public static DateTimeOffset NamedFrom(DateTimeOffset work, DateTimeOffset now) => work - Ahead > now ? work - Ahead : now;

    static RunningWork? Hold(string dataRoot, string folderName, string verb, FileShare share = FileShare.None)
    {
        if (verb.Length == 0 || !Directory.Exists(dataRoot))
        {
            return null;
        }

        try
        {
            var folder = Path.Combine(dataRoot, folderName);
            var path = Path.Combine(folder, verb + "-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + Extension);

            Directory.CreateDirectory(folder);

            return new RunningWork(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, share, 4096, FileOptions.DeleteOnClose));
        }
        catch (Exception refused) when (refused is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Said by the surface once it has drawn the night's first pages: the instant their drawing began, in place of the one before.
    public void Drew(DateTimeOffset began)
    {
        var said = System.Text.Encoding.UTF8.GetBytes(began.UtcDateTime.ToString(Instant, CultureInfo.InvariantCulture));

        held.Position = 0;
        held.SetLength(0);
        held.Write(said);
        held.Flush(true);
    }

    // Each surface serving now and when its newest drawing of the night's first pages began, none where it has drawn none yet.
    public static IReadOnlyList<DateTimeOffset?> Surfaces(string dataRoot)
    {
        var folder = Path.Combine(dataRoot, SurfaceFolderName);

        if (!Directory.Exists(folder))
        {
            return [];
        }

        var surfaces = new List<DateTimeOffset?>();

        foreach (var file in Directory.EnumerateFiles(folder, "*" + Extension).Order(StringComparer.Ordinal))
        {
            if (!IsHeld(file))
            {
                continue;
            }

            try
            {
                using var reading = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var text = new StreamReader(reading);

                surfaces.Add(DateTimeOffset.TryParseExact(text.ReadToEnd().Trim(), Instant, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var began) ? began : null);
            }
            catch (Exception gone) when (gone is IOException or UnauthorizedAccessException)
            {
                // A surface ending as it is read serves nothing.
            }
        }

        return surfaces;
    }

    // Whether the work after the night waits on the surface now: it says it waits and nothing the redraw waits for is going.
    public static bool WaitsOnTheSurface(string dataRoot) =>
        !DelaysTheRedraw(dataRoot) && Waits(dataRoot).Any(run => run.Verb == AfterNight);

    // The wait for every surface serving to have begun a drawing of the night's first pages at or after the store's last write
    // as the wait begins: none serving, or each having drawn since, ends it at once, and past the bound it ends unmet, answering
    // false.
    public static async Task<bool> WaitForTheSurfaceAsync(string dataRoot, DateTimeOffset since, Func<DateTimeOffset> now, Func<TimeSpan, Task> delay, TimeSpan poll)
    {
        var until = now() + SurfaceWait;

        while (!Surfaces(dataRoot).All(drew => drew >= since))
        {
            if (now() >= until)
            {
                return false;
            }

            await delay(poll);
        }

        return true;
    }

    // The verb the store's copy runs under, which the picker starts after even where the copy still waits to begin.
    public const string StoreCopy = "backup";

    // The picker's wait for every run writing to end, the night's lock among them, a store's copy waiting to begin and any run
    // but the waiting process's own: none going ends it at once. It has no end of its own, since the picker is never skipped.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    public static async Task WaitForEveryWriterAsync(string dataRoot, Func<TimeSpan, Task> delay, TimeSpan poll)
    {
        while (Writing(dataRoot).Count > 0 || Waits(dataRoot).Any(run => run.Verb == StoreCopy))
        {
            await delay(poll);
        }
    }

    // The picker, or the work after the night, saying it waits: each starts only once no run is writing, so a run that can stand
    // aside does so rather than hold it back for hours. In the words a page names it by; none where neither waits.
    // see: A sums run also waits for the work after the night, and for a picker or a monthly run that only says it waits
    public static string? WaitingToFollowTheNight(string dataRoot) =>
        Waits(dataRoot).Where(run => run.Process != Environment.ProcessId && run.Verb is Picker or AfterNight).Select(run => WordsFor(run.Verb)).FirstOrDefault();

    // The runs writing now in the words a page names them by, the night first, the waiting process's own left out.
    public static IReadOnlyList<string> Writing(string dataRoot) =>
    [
        .. NightLock.Holder(dataRoot) is not null ? [NamedOnAPage[0].Words] : Array.Empty<string>(),
        .. Held(dataRoot).Where(run => run.Process != Environment.ProcessId).Select(run => WordsFor(run.Verb)).Distinct(StringComparer.Ordinal),
    ];

    // When the store was last written, which a drawing of the night's first pages has to have begun at or after.
    public static DateTimeOffset LastWritten(string databaseFile) =>
        File.Exists(databaseFile) ? new DateTimeOffset(File.GetLastWriteTimeUtc(databaseFile), TimeSpan.Zero) : DateTimeOffset.MinValue;

    // Every run held now, its verb and its process, in their order.
    public static IReadOnlyList<(string Verb, int Process)> Held(string dataRoot) => HeldIn(dataRoot, FolderName);

    // Every run waiting now, its verb and its process, in their order.
    public static IReadOnlyList<(string Verb, int Process)> Waits(string dataRoot) => HeldIn(dataRoot, WaitingFolderName);

    static IReadOnlyList<(string Verb, int Process)> HeldIn(string dataRoot, string folderName)
    {
        var folder = Path.Combine(dataRoot, folderName);

        if (!Directory.Exists(folder))
        {
            return [];
        }

        var runs = new List<(string Verb, int Process)>();

        foreach (var file in Directory.EnumerateFiles(folder, "*" + Extension).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            var cut = name.LastIndexOf('-');

            if (cut > 0 && int.TryParse(name[(cut + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var process) && IsHeld(file))
            {
                runs.Add((name[..cut], process));
            }
        }

        return runs;
    }

    // Whether a run the screens' redraw waits for is going: any but those in the background, or a night holding its lock.
    public static bool DelaysTheRedraw(string dataRoot) =>
        NightLock.Holder(dataRoot) is not null || Held(dataRoot).Any(run => !Background.Contains(run.Verb, StringComparer.Ordinal));

    // The runs a page waiting for a newer drawing names, in the order they are named where two are going, the night first.
    static readonly (string Verb, string Words)[] NamedOnAPage =
    [
        ("nightly", "the night"),
        ("after-night", "the order changes, proof and sweep after the night"),
        ("judge-pick", "the AI stock picker"),
        ("picks-proof", "the picks proof"),
        ("site-sweep", "the site sweep"),
        ("fill-check", "the fill check"),
        ("monthly", "the monthly run"),
        ("loop-month", "the monthly run"),
        ("backup", "the store's copy"),
    ];

    // The run a redraw waits for now, in the words a page names it by, and whether it is the night itself, whose half-written
    // rows no page is drawn over; none where nothing a redraw waits for is going.
    // see: A page waiting for a newer drawing names the run it waits for, and none is drawn behind a kept page while the night writes
    public static (string Words, bool Night)? TheRedrawWaitsFor(string dataRoot)
    {
        if (NightLock.Holder(dataRoot) is not null)
        {
            return (NamedOnAPage[0].Words, true);
        }

        string[] verbs = [.. Held(dataRoot).Select(run => run.Verb).Where(verb => !Background.Contains(verb, StringComparer.Ordinal))];

        return verbs.Length == 0
            ? null
            : NamedOnAPage.FirstOrDefault(one => verbs.Contains(one.Verb, StringComparer.Ordinal)) is { Words: { } words } named
                ? (words, named.Verb == NamedOnAPage[0].Verb)
                : ("the run going now", false);
    }

    // The words a page or a run names one by.
    public static string WordsFor(string verb) => NamedOnAPage.FirstOrDefault(one => one.Verb == verb).Words ?? "the run going now";

    public static bool IsAsk(string verb) => Asks.Contains(verb, StringComparer.Ordinal);

    static bool IsHeld(string file)
    {
        try
        {
            using var probe = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);

            return false;
        }
        catch (Exception gone) when (gone is FileNotFoundException or UnauthorizedAccessException)
        {
            // Gone, or being removed by the run that held it.
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    public void Dispose() => held.Dispose();
}
