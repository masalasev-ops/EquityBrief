using System.Globalization;

namespace EquityBrief.Core.Configuration;

// The store's copies: the folder the setting names, absolute or under the data root, and `backups` under the
// data root where it names none; each copy named by the instant it was made, which orders them; and the folder
// as a store row carries it, relative to the data root with forward separators, since no absolute path is
// written into a store row, or by its name alone where it lies on a volume no relative path reaches; and the copy's
// own run, which the scheduler starts at 07:00 UTC on the mornings after the weekday nights.
// see: The store is copied by a scheduled run of its own holding the drain's lock for the copy alone, and the oldest beyond two is removed once the new copy is opened and read
public static class StoreCopies
{
    public const string FolderKey = "EquityBrief:Backup:Folder";

    public const string DefaultFolder = "backups";

    // The stage the copy's ending row is written under, and the stage of the row it writes as it starts: two
    // stages under one run, since the run log holds one row a run and stage.
    public const string Stage = "store-backup";

    public const string StartStage = "store-backup-started";

    // How many copies are kept, the newest.
    public const int Kept = 2;

    // How long a copy waits for the night, its drain and its labeller before it gives up, which ends it well
    // before the next night is built.
    public static readonly TimeSpan WaitsAtMost = TimeSpan.FromHours(20);

    // How long after a copy started its ending row is waited for before the copy is read as ended before it
    // finished: its longest wait, and an hour for the copy itself and its reading back.
    public static readonly TimeSpan EndsBy = WaitsAtMost + TimeSpan.FromHours(1);

    // The copy's own run, as the scheduler starts it: 07:00 UTC, between the off-peak run's two slots, on the mornings
    // after the weekday nights.
    public static readonly TimeOnly RunsAt = new(7, 0);

    public static readonly IReadOnlySet<DayOfWeek> RunsOn = new HashSet<DayOfWeek>
    {
        DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday,
    };

    // The first instant the copy's own run starts after the one given.
    public static DateTimeOffset RunAfter(DateTimeOffset instant)
    {
        var day = DateOnly.FromDateTime(instant.UtcDateTime);

        while (true)
        {
            var run = new DateTimeOffset(day.ToDateTime(RunsAt, DateTimeKind.Utc));

            if (run > instant && RunsOn.Contains(day.DayOfWeek))
            {
                return run;
            }

            day = day.AddDays(1);
        }
    }

    // The newest instant at or before the one given at which the copy's own run was due.
    public static DateTimeOffset? DueBy(DateTimeOffset instant)
    {
        var day = DateOnly.FromDateTime(instant.UtcDateTime);

        for (var back = 0; back <= 7; back++, day = day.AddDays(-1))
        {
            var run = new DateTimeOffset(day.ToDateTime(RunsAt, DateTimeKind.Utc));

            if (run <= instant && RunsOn.Contains(day.DayOfWeek))
            {
                return run;
            }
        }

        return null;
    }

    // A copy written and not yet checked and named, which a copy that did not finish leaves behind.
    public const string Unfinished = ".partial";

    const string Prefix = "equitybrief-";
    const string Extension = ".db";
    const string Stamp = "yyyyMMdd'T'HHmmss'Z'";

    public static string Folder(string? configured, string dataRoot)
    {
        var root = Path.GetFullPath(dataRoot);

        return string.IsNullOrWhiteSpace(configured) ? Path.Combine(root, DefaultFolder) : Path.GetFullPath(configured.Trim(), root);
    }

    public static string NameAt(DateTimeOffset at) => Prefix + at.UtcDateTime.ToString(Stamp, CultureInfo.InvariantCulture) + Extension;

    // The instant a copy's name states, or none for a file that is not a copy.
    public static DateTimeOffset? MadeAt(string fileName) =>
        fileName.StartsWith(Prefix, StringComparison.Ordinal)
        && fileName.EndsWith(Extension, StringComparison.Ordinal)
        && DateTime.TryParseExact(fileName[Prefix.Length..^Extension.Length], Stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var made)
            ? new DateTimeOffset(made, TimeSpan.Zero)
            : null;

    // The copies a folder holds, newest first.
    public static IReadOnlyList<(string File, DateTimeOffset MadeAt)> In(string folder) =>
        Directory.Exists(folder)
            ?
            [
                .. Directory.EnumerateFiles(folder)
                    .Select(file => (File: file, MadeAt: MadeAt(Path.GetFileName(file))))
                    .Where(copy => copy.MadeAt is not null)
                    .Select(copy => (copy.File, copy.MadeAt!.Value))
                    .OrderByDescending(copy => copy.Item2),
            ]
            : [];

    // The folder as a store row carries it, relative to the data root with forward separators, or none where
    // no relative path reaches it.
    public static string? AsStored(string folder, string dataRoot)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(dataRoot), Path.GetFullPath(folder));

        return Path.IsPathRooted(relative) ? null : relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    // The folder a store row names, read against the data root of whoever reads it.
    public static string FromStored(string stored, string dataRoot) =>
        Path.GetFullPath(Path.Combine(Path.GetFullPath(dataRoot), stored.Replace('/', Path.DirectorySeparatorChar)));
}
