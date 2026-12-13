using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Paper;

// A site sweep kept: once the read surface has swept the main pages after the night and the picker, or every page on Sunday and
// by hand, its result read from the file it kept under the data root and stored as one row a sweep, naming what it reached; one
// that left no result for the newest night stored as not run, under what it was asked to reach. Where the sweep was not clean,
// one phone message names it where a topic is saved.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
public sealed class SiteSweepKeeper(IClock clock, string databaseFile, string dataRoot, IPhoneMessageFeed phone) : IComponent
{
    public const string Stage = "site-sweep";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Listing, Touch.Read),
            new StoreTouch(Store.SiteSweep, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.PhoneMessages]);

    // A sweep started at a time named is kept only where the surface worked it since then, so a sweep stopped before it kept a
    // result never keeps an earlier one of the same night; and one asked to reach the main pages, or every page, only where the
    // surface reached that.
    public async Task<SiteSweepResult?> KeepAsync(TextWriter output, DateTimeOffset? sweptFrom = null, string? reach = null, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var newest = await NewestNightAsync(cancellation);

        if (newest is not { } night)
        {
            output.WriteLine($"{Stage}: the store holds no night, so no sweep is kept");

            return null;
        }

        var file = Path.Combine(dataRoot, SiteSweepResult.KeptFile);
        var kept = File.Exists(file) ? SiteSweepResult.Read(await File.ReadAllTextAsync(file, cancellation)) : null;
        var result = kept is { } read && read.Night == night && (sweptFrom is not { } from || read.WorkedAt >= from) && (reach is null || read.Reach == reach)
            ? read
            : new SiteSweepResult(night, started, SiteSweepResult.NotRun, 0, 0, []) { Reach = reach ?? SiteSweepResult.EveryPage };

        await using (var connection = await OpenAsync(cancellation))
        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = @"
                INSERT OR IGNORE INTO site_sweep (session_date, worked_at, outcome, screens, assertions, found, findings, kept_at, reach)
                VALUES ($night, $worked, $outcome, $screens, $assertions, $found, $findings, $kept, $reach);";
            insert.Parameters.AddWithValue("$night", result.Night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$worked", Instant(result.WorkedAt));
            insert.Parameters.AddWithValue("$outcome", result.Outcome);
            insert.Parameters.AddWithValue("$screens", result.Screens);
            insert.Parameters.AddWithValue("$assertions", result.Assertions);
            insert.Parameters.AddWithValue("$found", result.Raised.Count);
            insert.Parameters.AddWithValue("$findings", SiteSweepResult.FindingsJson(result.Findings));
            insert.Parameters.AddWithValue("$kept", Instant(clock.UtcNow));
            insert.Parameters.AddWithValue("$reach", result.Reach);
            await insert.ExecuteNonQueryAsync(cancellation);
        }

        var sent = result.Warns
            ? await PhoneMessages.SendAsync(phone, result.Named + ", " + result.Night.ToString("d MMM", CultureInfo.InvariantCulture), result.Message(), cancellation)
            : null;

        var detail = FormattableString.Invariant($"{result.Named} over the night of {result.Night:yyyy-MM-dd}: {result.Outcome}, {result.Raised.Count} finding(s) over {result.Screens} screen(s) and {result.Assertions} assertion(s){PhoneMessages.After(sent)}{(result.Build is { } build ? ", " + SiteSweepResult.BuiltFrom + build : string.Empty)}");

        await using (var connection = await OpenAsync(cancellation))
        await using (var log = connection.CreateCommand())
        {
            log.CommandText = @"
                INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
                VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', 1, 0, $requests, '0', $detail);";
            log.Parameters.AddWithValue("$run_id", FormattableString.Invariant($"{Stage}-{result.Night:yyyyMMdd}-{started:yyyyMMddTHHmmssZ}"));
            log.Parameters.AddWithValue("$stage", Stage);
            log.Parameters.AddWithValue("$started_at", Instant(started));
            log.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
            log.Parameters.AddWithValue("$requests", result.Warns && phone.CanSend ? 1 : 0);
            log.Parameters.AddWithValue("$detail", detail);
            await log.ExecuteNonQueryAsync(cancellation);
        }

        output.WriteLine($"{Stage}: {detail}");

        return result;
    }

    // The longest the surface's sweep may run; past it the sweep's process is stopped and the night is kept as not run.
    public static readonly TimeSpan Longest = TimeSpan.FromHours(4);

    // The longest the twenty nights' sweep waits to begin for the run it may not overlap, and how often it asks.
    public static readonly TimeSpan NightsWait = TimeSpan.FromHours(4);
    public static readonly TimeSpan NightsAsked = TimeSpan.FromMinutes(1);

    // What the twenty nights' sweep may not begin beside, or none: a night, the drain's lock, which a drain and each step of the
    // monthly run hold, the Sunday research run for the whole of its run, and the local model's lock, which the AI stock picker
    // holds. The fill checks run on weekdays and the job on Sunday.
    // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
    public static string? NightsHeldBy(string dataRoot)
    {
        if (Local.LocalLocks.Holder(dataRoot) is { } held)
        {
            return held;
        }

        if (Local.ResearchRunning.Held(dataRoot))
        {
            return "the Sunday research run";
        }

        var local = Path.Combine(dataRoot, EquityBrief.Core.Research.WorkerDrainLauncher.CopiesFolder, Local.LocalLocks.FileName);

        if (!File.Exists(local))
        {
            return null;
        }

        try
        {
            using var probe = new FileStream(local, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            return null;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (IOException)
        {
            return "a run on the local model";
        }
    }

    // Waits up to its bound for what the twenty nights' sweep may not overlap to end, and answers what still holds once it has
    // waited that long, or none.
    public static async Task<string?> WaitForNightsAsync(string dataRoot, IClock clock, Func<TimeSpan, Task> pause, TextWriter output)
    {
        var until = clock.UtcNow + NightsWait;
        var said = false;

        while (NightsHeldBy(dataRoot) is { } held)
        {
            if (clock.UtcNow >= until)
            {
                return held;
            }

            if (!said)
            {
                output.WriteLine($"{Stage}: the twenty nights' sweep waits for {held} to end");
                said = true;
            }

            await pause(NightsAsked);
        }

        return null;
    }

    // The read surface built beside this worker in the same copy, the same configuration and framework under the surface's
    // project; none where this worker is not running from its own project's build or the surface is not built there.
    public static string? SurfaceBeside(string workerBuild) =>
        Cloudflare.SitePublisher.SurfaceBuildBeside(workerBuild) is { } build && File.Exists(Path.Combine(build, "EquityBrief.Api.dll")) ? build : null;

    // The read surface this worker's proof and sweep run on: the one built beside it, or, for the AI stock picker's process,
    // which runs from a copy of the worker alone, the one in the newest night's copy.
    // see: The picks proof and the site sweep run from the picker's process once the order changes are written, on the read surface of the newest night's copy
    public static string? SurfaceFor(string workerBuild, string dataRoot) =>
        SurfaceBeside(workerBuild) ?? EquityBrief.Core.Configuration.NightBuild.NewestSurfaceBuild(dataRoot);

    // The surface run over the store this worker writes with the verb named and its flags, the sweep's or the picks proof's,
    // stopped past the longest, its lines printed once it ends. The sweep stops itself before that between two pages where a
    // night is due or running.
    public static int Run(string surfaceBuild, string dataRoot, IReadOnlyList<string> arguments, TextWriter output)
    {
        var (exit, lines) = Cloudflare.SitePublisher.RunSurface(surfaceBuild, dataRoot, [.. arguments], Longest);

        foreach (var line in lines)
        {
            output.WriteLine(line);
        }

        return exit;
    }

    async Task<DateOnly?> NewestNightAsync(CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT MAX(session_date) FROM listing;";

        return await select.ExecuteScalarAsync(cancellation) is string day
            ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
    }

    async Task<SqliteConnection> OpenAsync(CancellationToken cancellation)
    {
        var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        return connection;
    }

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
