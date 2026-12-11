using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.Research;

// What starting the worker's drain came to: whether a process was started, and the words
// the press's reply carries either way.
public sealed record DrainStart(bool Started, string Line);

// What a press starts once its request is written. One implementation starts the worker's
// drain; the suite holds one that records what it was asked, so a route can be hosted
// without a pass reaching a model. Held here rather than in the read surface, because the
// read surface and the worker are the two things that start a drain and neither references
// the other.
public interface IDrainLauncher
{
    DrainStart Start();

    // The rest of the newest night, which the press on tonight's page and the Run page starts.
    // see: A night left unfinished is run to its end from the step it stopped at by a press or a command, and one night runs at a time under a lock file
    DrainStart StartTheRestOfTheNight() =>
        new(false, "The rest of the night was not started, because this surface holds no way to start the worker.");

    // The off-peak run, which the queue page's press starts.
    // see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
    DrainStart StartTheOffPeakRun() =>
        new(false, "The off-peak run was not started, because this surface holds no way to start the worker.");

    // The news labeller, which the night starts after the close as a process of its own.
    // see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own
    DrainStart StartTheLabeller() =>
        new(false, "The labeller was not started, because this surface holds no way to start the worker.");

    // The work after the night, which the night starts as its last step as a process of its own, waiting until the night has
    // finished: the night's order changes, then the proof and the sweep.
    // see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
    DrainStart StartAfterTheNight() =>
        new(false, "The order changes, proof and sweep after the night were not started, because this surface holds no way to start the worker.");

    // The quote job for one name's delayed quote, which a name page's press starts as a process of its own once its
    // request is written, handed the name and the instant the page asked.
    // see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
    DrainStart StartTheQuote(string ticker, DateTimeOffset askedAt) =>
        new(false, "The quote was not asked, because this surface holds no way to start the worker.");

    // The analyst job for one stock's analysts, which a chart page opened starts as a process of its own once its ask is
    // written, handed the stock and the instant the page asked.
    // see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
    DrainStart StartTheAnalysts(string ticker, DateTimeOffset askedAt) =>
        new(false, "Yahoo was not asked, because this surface holds no way to start the worker.");

    // The ratings job for one stock's TipRanks ratings, which a chart page's press starts as a process of its own once its
    // ask is written.
    // see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer
    DrainStart StartTheRatings(string ticker, DateTimeOffset askedAt) =>
        new(false, "TipRanks was not asked, because this surface holds no way to start the worker.");

    // The idea box's worker for one press, which the Improvement loop page's box starts as a process of its own once the idea
    // typed is written.
    // see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm
    DrainStart StartTheIdeaBox(long press) =>
        new(false, "The local model was not asked, because this surface holds no way to start the worker.");

    // The drain writing one named request now, ahead of the queue, which the queue page's Write now press starts,
    // at the peak price where the press confirmed it.
    // see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
    DrainStart StartNow(string ticker, bool atPeak) =>
        new(false, "The report was not started, because this surface holds no way to start the worker.");
}

// The worker's drain, started as a process of its own from a copy of the worker's build
// output made for it, and not waited for.
//
// A copy and never the build output itself, because the night builds that output again
// from the checkout, and a drain still writing when the night starts would hold its files
// open, which stops the night's build on Windows. The copy is named by a fingerprint of the
// files it was made from, so a press copies once for each build rather than once for each
// press, and every drain started from one build shares it. A copy nothing has been started
// from for a week is removed at the next press, and one a drain may still be running from
// never is, since no drain runs for a week.
//
// The surface holds no reference to the worker: it starts the worker's own verb, by path,
// as `RUNBOOK.md` shows it run by hand, with the arguments passed as a list and never
// through a shell, and names the store it reads in the environment, which the worker's
// configuration reads over its own file, so the drain writes the store this surface reads.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
public sealed class WorkerDrainLauncher(
    string? checkout,
    string? workerBuild,
    string dataRoot,
    IClock clock,
    Func<ProcessStartInfo, bool>? start = null,
    Func<string?>? nightBuild = null,
    Action<string, string>? move = null,
    Action<TimeSpan>? pause = null) : IDrainLauncher
{
    // How many times a finished copy is moved into place, half a second apart, since the system refuses the move for as
    // long as something still holds a file the copy just wrote, as a scan of new files does for a few seconds.
    public const int MoveAttempts = 20;

    public static readonly TimeSpan MoveApart = TimeSpan.FromMilliseconds(500);

    public const string Executable = "dotnet";

    // The worker's assembly inside a build, which `dotnet` runs.
    public const string Assembly = "EquityBrief.Worker.dll";

    public const string Verb = "drain";

    // The verb and its flag that run the rest of the newest night.
    public static readonly IReadOnlyList<string> RestOfTheNight = ["nightly", "--resume"];

    // The verb that labels tonight's news.
    public static readonly IReadOnlyList<string> LabelTheNews = ["label-news"];

    // The verb that runs the AI stock picker over the newest night.
    public static readonly IReadOnlyList<string> RunTheJudge = ["judge-pick"];

    // The verb that writes the night's order changes and then runs the proof and the sweep.
    public static readonly IReadOnlyList<string> AfterTheNight = [RunningWork.AfterNight];

    // The verb that asks one name's delayed quote, and its two flags.
    public const string QuoteVerb = "quote";

    public static IReadOnlyList<string> AskTheQuote(string ticker, DateTimeOffset askedAt) =>
        [QuoteVerb, "--ticker", ticker, "--asked", askedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)];

    // The verbs that ask one stock's analysts of Yahoo and its ratings of TipRanks, and their two flags.
    public const string AnalystsVerb = "analysts";

    public const string RatingsVerb = "analyst-ratings";

    public static IReadOnlyList<string> AskTheAnalysts(string ticker, DateTimeOffset askedAt) =>
        [AnalystsVerb, "--ticker", ticker, "--asked", askedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)];

    public static IReadOnlyList<string> AskTheRatings(string ticker, DateTimeOffset askedAt) =>
        [RatingsVerb, "--ticker", ticker, "--asked", askedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)];

    // The folder under the data root the copies are made in.
    public const string CopiesFolder = "drains";

    // How long a copy nothing has been started from is kept.
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(7);

    // The configuration key as an environment variable, which is how the worker is told
    // which store to write.
    public static readonly string DataRootVariable = StoreLocation.DataRootKey.Replace(":", "__", StringComparison.Ordinal);

    const string SurfaceProject = "EquityBrief.Api";
    const string WorkerProject = "EquityBrief.Worker";

    // The worker's build output beside the surface's own: the same configuration and
    // framework under the worker's project. None where the surface is not running from its
    // own project's build, which is how a surface hosted by the suite, whose build is the
    // suite's, finds no worker to start.
    public static string? WorkerBuildBeside(string? checkout, string surfaceBuild)
    {
        if (checkout is null)
        {
            return null;
        }

        var relative = Path.GetRelativePath(Path.Combine(checkout, "src", SurfaceProject), surfaceBuild);

        return relative == "." || relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative)
            ? null
            : Path.Combine(checkout, "src", WorkerProject, relative);
    }

    public DrainStart Start() =>
        Launch([Verb], "The worker has started on the queue, and a pass asked at peak waits for the off-peak rate.", "the request waits for the drain run by hand");

    public DrainStart StartTheRestOfTheNight() =>
        Launch(RestOfTheNight, "The rest of the night has started from the first step its tries have not finished.", "the rest of the night waits for tools/nightly --resume run by hand");

    // From the build beside the surface, which is main's as the surface is, and not the newest night's, which the off-peak run is
    // not a part of: its own script builds main's commit too.
    public DrainStart StartTheOffPeakRun() =>
        Launch([OffPeakSteps.Verb], "The off-peak run has started.", "the queued work waits for tools/offpeak run by hand", WorkerBuilt());

    public DrainStart StartTheLabeller() =>
        Launch(LabelTheNews, "The labeller has started on tonight's list as a process of its own.", "tonight's news waits for the label-news verb run by hand");

    public DrainStart StartAfterTheNight() =>
        Launch(AfterTheNight, "The order changes, proof and sweep after the night have started as a process of its own, and wait until the night has finished; the AI stock picker starts from its own task as the store's copy ends.", "the night's order changes wait for the after-night verb run by hand");

    public DrainStart StartTheQuote(string ticker, DateTimeOffset askedAt) =>
        Launch(AskTheQuote(ticker, askedAt), "The quote has been asked as a process of its own.", "the page keeps the last stored price");

    public DrainStart StartTheAnalysts(string ticker, DateTimeOffset askedAt) =>
        Launch(AskTheAnalysts(ticker, askedAt), "Yahoo is being asked as a process of its own.", "the page keeps the analysts it drew");

    public DrainStart StartTheRatings(string ticker, DateTimeOffset askedAt) =>
        Launch(AskTheRatings(ticker, askedAt), "TipRanks is being asked as a process of its own.", "the page keeps the ratings it drew");

    // The verb that reads one press of the idea box, and its flag.
    public const string IdeaBoxVerb = "idea-box";

    public static IReadOnlyList<string> ReadTheIdea(long press) => [IdeaBoxVerb, "--press", press.ToString(CultureInfo.InvariantCulture)];

    public DrainStart StartTheIdeaBox(long press) =>
        Launch(ReadTheIdea(press), "The local model reads it as a process of its own, once it is free.", "the idea waits for the idea-box verb run by hand");

    // The flags match the worker's own, which this project cannot reference.
    public static IReadOnlyList<string> WriteNow(string ticker, bool atPeak) =>
        atPeak ? [Verb, "--now", ticker, "--at-peak"] : [Verb, "--now", ticker];

    public DrainStart StartNow(string ticker, bool atPeak) =>
        Launch(
            WriteNow(ticker, atPeak),
            atPeak
                ? $"The worker has started writing {ticker} now, at the peak price."
                : $"The worker has started writing {ticker} now.",
            "the report waits in the queue for the off-peak run");

    // The build a drain or the rest of the night is started from: the newest night's own build where the
    // night's script left one holding the worker, so the drain and the rest of a night run the build the
    // night made and never a newer one, and the build beside the surface otherwise.
    // see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
    public string? BuildToStart()
    {
        if (nightBuild?.Invoke() is { } made && File.Exists(Path.Combine(made, Assembly)))
        {
            return made;
        }

        return WorkerBuilt();
    }

    // The worker's build beside the surface's own, or none where no worker is built there.
    string? WorkerBuilt() => workerBuild is not null && File.Exists(Path.Combine(workerBuild, Assembly)) ? workerBuild : null;

    DrainStart Launch(IReadOnlyList<string> verb, string started, string waits, string? from = null)
    {
        if (checkout is null || workerBuild is null)
        {
            return new DrainStart(false, $"The worker was not started, because the read surface is not running from its own build inside a checkout, so {waits}.");
        }

        if ((from ?? BuildToStart()) is not { } build)
        {
            return new DrainStart(false, $"The worker was not started, because no worker is built beside the read surface, so {waits}.");
        }

        string copy;

        try
        {
            copy = CopyOf(build);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return new DrainStart(false, $"The worker was not started, because its build could not be copied to start from: {Unrooted(failure.Message)}");
        }

        try
        {
            return (start ?? Started)(StartInfo(copy, verb))
                ? new DrainStart(true, started)
                : new DrainStart(false, "The worker was not started, because its process did not start.");
        }
        catch (System.ComponentModel.Win32Exception failure)
        {
            return new DrainStart(false, $"The worker was not started: {Unrooted(failure.Message)}");
        }
    }

    // The system's own words with the data root's and the checkout's paths taken out, so a path in them is named under the
    // data root and the line, which the night's row and the press's reply carry, holds no path a machine roots.
    // see: The whole system is a checkout and one database file
    string Unrooted(string said)
    {
        foreach (var root in new[] { dataRoot, checkout }.OfType<string>().Where(root => root.Length > 0).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(root => root.Length))
        {
            said = said.Replace(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        return said;
    }

    // How the process is started, stated apart from starting it so what a press would run is
    // asserted without running it: the drain, or the verb named.
    public ProcessStartInfo StartInfo(string copy, IReadOnlyList<string>? verb = null)
    {
        var info = new ProcessStartInfo(Executable)
        {
            UseShellExecute = false,

            // Its own process with no window of its own, so an interrupt sent to the
            // surface's console is not sent to a drain partway through a pass.
            CreateNoWindow = true,
            WorkingDirectory = checkout ?? string.Empty,
        };

        info.ArgumentList.Add(Path.Combine(copy, Assembly));

        foreach (var argument in verb ?? [Verb])
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment[DataRootVariable] = dataRoot;

        // A copy of the night's clean build holds no secrets file, so the worker is handed the checkout's by path,
        // as the night's script hands its own; a path the surface's own environment names is kept.
        // see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
        if (checkout is not null
            && !(info.Environment.TryGetValue(NightBuild.SecretsFileVariable, out var named) && !string.IsNullOrEmpty(named)))
        {
            info.Environment[NightBuild.SecretsFileVariable] = NightBuild.SecretsFileIn(checkout);
        }

        return info;
    }

    // The copy for this build, made where none is held yet. Made beside its final name and
    // moved into it, so a drain never starts from a copy another press is still writing, and
    // two presses copying the same build at once keep one and discard the other. A move the
    // system refuses is tried again, half a second apart, and one refused every time removes
    // its partial copy and says why.
    public string CopyOf(string build)
    {
        var copies = Path.Combine(dataRoot, CopiesFolder);
        var copy = Path.Combine(copies, Fingerprint(build));

        if (!Directory.Exists(copy))
        {
            var partial = copy + "." + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".partial";

            foreach (var file in Directory.EnumerateFiles(build, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(partial, Path.GetRelativePath(build, file));

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    if (move is not null)
                    {
                        move(partial, copy);
                    }
                    else
                    {
                        Directory.Move(partial, copy);
                    }

                    break;
                }
                catch (Exception refused) when (refused is IOException or UnauthorizedAccessException)
                {
                    // Another press's copy of the same build moved into place first: this one is discarded.
                    if (Directory.Exists(copy))
                    {
                        Discard(partial);

                        break;
                    }

                    if (attempt == MoveAttempts)
                    {
                        Discard(partial);

                        throw;
                    }

                    (pause ?? Thread.Sleep)(MoveApart);
                }
            }
        }

        var now = clock.UtcNow.UtcDateTime;

        Directory.SetLastWriteTimeUtc(copy, now);
        Removed(copies, copy, now);

        return copy;
    }

    // A fingerprint of a build: every file's path inside it, its length and when it was last
    // written, so a build the night made again is a different build and one nothing touched
    // is the same one.
    public static string Fingerprint(string build)
    {
        var listed = new StringBuilder();

        foreach (var file in Directory.EnumerateFiles(build, "*", SearchOption.AllDirectories)
                     .Select(file => (Relative: Path.GetRelativePath(build, file).Replace(Path.DirectorySeparatorChar, '/'), Full: file))
                     .OrderBy(file => file.Relative, StringComparer.Ordinal))
        {
            var info = new FileInfo(file.Full);

            listed.Append(file.Relative).Append('|')
                .Append(info.Length.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(listed.ToString())))[..16];
    }

    // Every copy other than this one that nothing has been started from for longer than a
    // copy is kept. One that cannot be removed is left for the next press, since a file a
    // process still holds is the reason a removal fails.
    static void Removed(string copies, string keep, DateTime now)
    {
        foreach (var other in Directory.EnumerateDirectories(copies))
        {
            if (string.Equals(other, keep, StringComparison.Ordinal) || now - Directory.GetLastWriteTimeUtc(other) <= KeptFor)
            {
                continue;
            }

            try
            {
                Directory.Delete(other, recursive: true);
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    // A partial copy removed, and left for a later press to remove once nothing holds it where one of its files is still
    // held.
    static void Discard(string partial)
    {
        try
        {
            Directory.Delete(partial, recursive: true);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
        }
    }

    static bool Started(ProcessStartInfo info)
    {
        using var process = Process.Start(info);

        return process is not null;
    }
}
