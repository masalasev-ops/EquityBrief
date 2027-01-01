using System.Globalization;

namespace EquityBrief.Core.Configuration;

// One row of the tasks the system needs: the name of its task in the machine's scheduler, the words a page names it by, the job
// tools/scheduled or tools/nightly is started with, and whether it works in a month's first week alone, its scheduler starting it
// every week. A task with several times stands as a row a time where From and Until name the part of the day, in the scheduler's
// wall clock, its time falls in; and a job no task of its own starts, being started as its named task's run ends, stands as a row
// that follows it, naming the job before it where it is started as that one ends.
// see: Ten scheduled tasks do the system's work, the fill checks one task of three times and the local run one of its late slot
public sealed record NeededTask(string Name, string Words, string Job, bool FirstWeekAlone = false, TimeOnly? From = null, TimeOnly? Until = null, string? Key = null, bool Follows = false, string? After = null)
{
    // Whether the row stands for one time of its task.
    public bool OneTime => From is not null;

    // What a row is known by on the Run page: its task's name, or for one time of a task, or a job that follows one, its own.
    public string Id => Key ?? Name;
}

// One time a task is started at: every day at one UTC time, or on named days of the week at one wall-clock time, as Windows'
// scheduler keeps each across a change of daylight saving.
public sealed record TaskTime(bool Daily, DateTimeOffset Start, int Days);

// A task as the scheduler stated it when it was last read.
public sealed record TaskRead(string Name, bool On, DateTimeOffset? LastRun, long? LastResult, IReadOnlyList<TaskTime> Times)
{
    // The times whose start is switched off in the task, none in a reading made before a reading held them.
    public IReadOnlyList<TaskTime> Held { get; init; } = [];
}

public sealed record ScheduleRead(
    DateTimeOffset ReadAt,
    string System,
    IReadOnlyList<TaskRead> Tasks,
    IReadOnlyList<(DateTimeOffset At, string Name, string State)> Changes,
    IReadOnlyList<(DateTimeOffset At, string Job)> Starts)
{
    // Each job's newest run kept for ending otherwise than at nought, by the job's folder: when it started and the last line it
    // printed.
    public IReadOnlyDictionary<string, (DateTimeOffset Started, string Said)> Kept { get; init; } = new Dictionary<string, (DateTimeOffset, string)>(StringComparer.Ordinal);

    // Each press of the operator's saying they paused a task themselves, oldest first.
    public IReadOnlyList<(DateTimeOffset At, string Name)> Paused { get; init; } = [];

    // Each job that ended, oldest first: when, the start it is of and the code it ended with.
    public IReadOnlyList<(DateTimeOffset At, DateTimeOffset Started, long Code, string Job)> Ends { get; init; } = [];
}

// One task's row: whether it is on, since when a reading found it otherwise, its last run and what that came to, its next, and the
// newest time of the last day it was due at and did not start.
public sealed record TaskRow(NeededTask Task, string State, DateTimeOffset? FoundAt, DateTimeOffset? LastRun, long? LastResult, DateTimeOffset? Next, DateTimeOffset? Missed)
{
    // For a task on, the newest switch back on and the switch off before it, where the back on falls inside the day a missed
    // run is said for: the time it stood off, so no run due inside it reads as missed.
    public (DateTimeOffset Off, DateTimeOffset On)? OffSpell { get; init; }

    // For a last run that ended otherwise than at nought, the last line its job printed, from the log tools/scheduled kept of
    // that run; none where no such log is kept.
    public string? Said { get; init; }

    // For a task the operator said they paused themselves, since when: the reading that first found it off where that came before
    // their press, and the press otherwise; none once it is switched on again.
    // see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
    public DateTimeOffset? PausedSince { get; init; }

    // When its last run ended, as the script that ran it wrote it down; none while it goes, and none for one stopped from outside.
    public DateTimeOffset? EndedAt { get; init; }
}

// The scheduled tasks the system needs, read off the file tools/schedule writes under the data root as each job starts, so the read
// surface asks the machine's scheduler nothing itself.
// see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
public static class ScheduledTasks
{
    public const string FolderName = "schedule";

    public const string TasksFile = "tasks";

    public const string ChangesFile = "changes";

    public const string StartsFile = "starts";

    public const string EndsFile = "ends";

    // The operator's presses saying they paused a task, a line each and added to alone.
    public const string PausedFile = "paused";

    const string InstantForm = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    // The scheduler a reading names, on Windows.
    public const string Windows = "windows";

    public const string On = "on";

    public const string Off = "off";

    public const string Gone = "gone";

    // How long after a task is due it is given to start before a page says it did not.
    public static readonly TimeSpan Late = TimeSpan.FromHours(2);

    // How long a missed run is said for.
    public static readonly TimeSpan SaidFor = TimeSpan.FromDays(1);

    // How old the newest reading may be, since a job starts every day: past it nothing scheduled has started.
    public static readonly TimeSpan Stale = TimeSpan.FromHours(26);

    // A scheduler that starts a job a moment early still started it.
    static readonly TimeSpan Early = TimeSpan.FromMinutes(5);

    public static readonly IReadOnlyList<NeededTask> Needed =
    [
        new("EquityBrief nightly", "The night", "nightly"),
        new(OffPeak, "The off-peak run, which writes the reports", "offpeak"),
        new("EquityBrief publish", "The public copy's upload", "publish-site --upload"),
        new("EquityBrief backup", "The store's copy", "backup"),
        new("EquityBrief picker", "The AI stock picker", "judge-pick"),
        new(FillCheck, "The news read before the open", "fill-check --word", From: TimeOnly.MinValue, Until: new(9, 0), Key: FillCheck + " before the open"),
        new(FillCheck, "The morning's fill check", "fill-check --word", From: new(9, 0), Until: new(12, 0), Key: FillCheck + " morning"),
        new(FillCheck, "The afternoon's fill check", "fill-check --word", From: new(12, 0), Until: new(16, 0), Key: FillCheck + " afternoon"),
        new(FillCheck, "The fill check after the close", "fill-check --word", From: new(16, 0), Until: TimeOnly.MaxValue),
        new("EquityBrief localrun", "The local model's run", "localrun --slot late"),
        new("EquityBrief research", "The Sunday research", "localrun --research"),
        new(Monthly, "The monthly run", "monthly", FirstWeekAlone: true),
        new(Monthly, "The verdict sums, after each monthly run", "verdict-sums", FirstWeekAlone: true, Key: "EquityBrief verdict sums", Follows: true),
        new(Monthly, "The month's winners, after the verdict sums", "month-winners", FirstWeekAlone: true, Key: "EquityBrief month winners", Follows: true, After: "the verdict sums"),
        new("EquityBrief site sweep", "The Sunday sweep of the twenty nights", "site-sweep --nights"),
    ];

    public const string OffPeak = "EquityBrief offpeak";

    public const string FillCheck = "EquityBrief fill check";

    public const string Monthly = "EquityBrief monthly";

    // The tasks the machine's scheduler holds, a name each.
    public static IReadOnlyList<string> TaskNames { get; } = [.. Needed.Select(one => one.Name).Distinct(StringComparer.Ordinal)];

    // How far back a row standing for one time of a task looks for the start that was its own.
    static readonly TimeSpan Lookback = TimeSpan.FromDays(8);

    public static ScheduleRead? Read(string dataRoot)
    {
        var folder = Path.Combine(dataRoot, FolderName);
        var lines = Lines(Path.Combine(folder, TasksFile));

        if (lines.FirstOrDefault(line => line[0] == "read" && line.Length >= 3) is not { } read || Instant(read[1]) is not { } at)
        {
            return null;
        }

        return new ScheduleRead(
            at,
            read[2],
            [
                .. lines.Where(line => line[0] == "task" && line.Length >= 6).Select(line => new TaskRead(
                    line[1],
                    line[2] == On,
                    Instant(line[3]),
                    long.TryParse(line[4], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result) ? result : null,
                    Times(line[5]))
                {
                    Held = line.Length >= 7 ? Times(line[6]) : [],
                }),
            ],
            [.. Lines(Path.Combine(folder, ChangesFile)).Where(line => line.Length >= 3 && Instant(line[0]) is not null).Select(line => (Instant(line[0])!.Value, line[1], line[2]))],
            [.. Lines(Path.Combine(folder, StartsFile)).Where(line => line.Length >= 2 && Instant(line[0]) is not null).Select(line => (Instant(line[0])!.Value, line[1]))])
        {
            Kept = Needed.Select(one => JobFolder(one.Job)).Distinct(StringComparer.Ordinal)
                .Select(job => (Job: job, Run: NewestKept(Path.Combine(dataRoot, LogsFolder, job), job)))
                .Where(one => one.Run is not null)
                .ToDictionary(one => one.Job, one => one.Run!.Value, StringComparer.Ordinal),
            Paused = [.. Lines(Path.Combine(folder, PausedFile)).Where(line => line.Length >= 2 && Instant(line[0]) is not null).Select(line => (Instant(line[0])!.Value, line[1]))],
            Ends =
            [
                .. Lines(Path.Combine(folder, EndsFile))
                    .Where(line => line.Length >= 4 && Instant(line[0]) is not null && Instant(line[1]) is not null && long.TryParse(line[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    .Select(line => (Instant(line[0])!.Value, Instant(line[1])!.Value, long.Parse(line[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture), line[3])),
            ],
        };
    }

    // The operator's press saying they paused a task themselves, kept under the data root and in no row of the store; false where
    // the system needs no task of the name. It switches nothing in the scheduler.
    // see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
    public static bool Pause(string dataRoot, string name, DateTimeOffset at)
    {
        if (!TaskNames.Contains(name, StringComparer.Ordinal))
        {
            return false;
        }

        var folder = Path.Combine(dataRoot, FolderName);

        Directory.CreateDirectory(folder);
        File.AppendAllText(Path.Combine(folder, PausedFile), at.UtcDateTime.ToString(InstantForm, CultureInfo.InvariantCulture) + "\t" + name + "\n");

        return true;
    }

    // Since when a task has stood paused by the operator: their newest press on it, until a reading made after the press finds the
    // task on, and from the reading that first found it off where that came before the press. A press made before the scheduler is
    // next read stands, since the newest reading is then older than the switch.
    static DateTimeOffset? PausedSince(ScheduleRead read, string name, string state, DateTimeOffset? foundAt)
    {
        if (read.Paused.Where(one => one.Name == name).Select(one => (DateTimeOffset?)one.At).LastOrDefault() is not { } pressed
            || (state == On && read.ReadAt > pressed)
            || read.Changes.Any(one => one.Name == name && one.State == On && one.At > pressed))
        {
            return null;
        }

        return foundAt is { } found && found < pressed ? found : pressed;
    }

    // The folder under the data root tools/scheduled keeps each job's runs in, one a job by its first word.
    public const string LogsFolder = "logs";

    public static string JobFolder(string job) => job.Split(' ')[0];

    // The longest a run's words are drawn at.
    public const int SaidLength = 300;

    // The newest run of a job kept for ending otherwise than at nought, a file named by the UTC instant it started, and the last
    // line it printed: the host's own lines and the indented lines beneath them left out, and the job's name before its words.
    // see: A scheduled task whose last run ended in an error says on the Run page the last line its run printed
    static (DateTimeOffset Started, string Said)? NewestKept(string folder, string job)
    {
        string[] kept;

        try
        {
            kept = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.log") : [];
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var newest = kept
            .Select(file => (File: file, Started: DateTimeOffset.TryParseExact(Path.GetFileName(file)[..^".log".Length], "yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : (DateTimeOffset?)null))
            .Where(one => one.Started is not null)
            .OrderBy(one => one.Started)
            .LastOrDefault();

        if (newest.Started is not { } started)
        {
            return null;
        }

        var said = Lines(newest.File)
            .Select(line => string.Join('\t', line).TrimEnd())
            .Where(line => line.Length > 0 && !char.IsWhiteSpace(line[0]) && !line.StartsWith("info:", StringComparison.Ordinal) && !line.StartsWith("warn:", StringComparison.Ordinal))
            .Select(line => line.StartsWith(job + ": ", StringComparison.Ordinal) ? line[(job.Length + 2)..] : line)
            .LastOrDefault();

        return said is null ? null : (started, said.Length > SaidLength ? said[..SaidLength] + "..." : said);
    }

    // A row a task the system needs, in their order. The zone is the one the machine's scheduler keeps its wall clock in.
    public static IReadOnlyList<TaskRow> Rows(ScheduleRead read, DateTimeOffset now, TimeZoneInfo zone)
    {
        var rows = new List<TaskRow>();

        // The words of the run kept for the task's last run, which started when the scheduler says it did.
        string? SaidOf(NeededTask needed, DateTimeOffset? last, long? result) =>
            result is null or 0 || last is not { } at ? null
            : read.Kept.TryGetValue(JobFolder(needed.Job), out var run) && (run.Started - at).Duration() <= Early ? run.Said
            : null;

        // A row with the end its last run's own script wrote down, which a reading made while it still ran could not know.
        TaskRow Ended(TaskRow row) =>
            EndOf(read, row.Task.Job, row.LastRun) is not { } end ? row
                : row with { LastResult = end.Code, EndedAt = end.At, Said = SaidOf(row.Task, row.LastRun, end.Code) };

        foreach (var needed in Needed)
        {
            var whole = read.Tasks.FirstOrDefault(one => one.Name == needed.Name);

            if (needed.Follows)
            {
                rows.Add(Ended(Following(read, needed, whole, now, zone)));
                continue;
            }

            // A row standing for one time of its task reads that time alone, and a task holding no such time is none of its.
            var task = needed.OneTime && whole is not null ? Within(whole, needed, zone) : whole;
            var state = task is null ? Gone : task.On ? On : Off;
            var found = state == On ? null : read.Changes.Where(one => one.Name == needed.Name).Select(one => ((DateTimeOffset At, string State)?)(one.At, one.State)).LastOrDefault();

            if (task is null || !task.On)
            {
                var foundAt = found is { } change && change.State == state ? change.At : (DateTimeOffset?)null;

                rows.Add(Ended(new TaskRow(needed, state, foundAt, task?.LastRun, task?.LastResult, null, null) { Said = SaidOf(needed, task?.LastRun, task?.LastResult), PausedSince = PausedSince(read, needed.Name, state, foundAt) }));
                continue;
            }

            // Every time due of the tasks sharing this one's job, so a start is counted to the newest time due before it.
            DateTimeOffset[] SharedOver(DateTimeOffset from) =>
            [
                .. Needed.Where(one => one.Job == needed.Job && !one.Follows).DistinctBy(one => one.Name)
                    .SelectMany(one => read.Tasks.Where(other => other.Name == one.Name && other.On).SelectMany(other => Due(one, other, from, now, zone)))
                    .Distinct()
                    .Order(),
            ];

            var shared = SharedOver(now - SaidFor - Late);

            var known = read.Starts.Count == 0 ? DateTimeOffset.MaxValue : read.Starts.Min(one => one.At);
            var due = Due(needed, task, now - SaidFor - Late, now, zone);

            bool Ran(DateTimeOffset at)
            {
                var until = shared.Where(one => one > at).Select(one => (DateTimeOffset?)one).FirstOrDefault() ?? DateTimeOffset.MaxValue;

                return read.Starts.Where(one => one.Job == needed.Job).Select(one => one.At)
                    .Concat(task.LastRun is { } last && last <= now ? [last] : [])
                    .Any(one => one >= at - Early && one < until - Early);
            }

            // A time due while the task stood switched off is no missed run: the newest change written at or before it says so.
            bool StoodOff(DateTimeOffset at) =>
                read.Changes.Where(one => one.Name == needed.Name && one.At <= at).Select(one => one.State).LastOrDefault() is { } then && then != On;

            // The first time due of a day, the job's, is no missed run where the job started earlier that day: its trigger has
            // moved later since, and the trigger read today is applied to the days before it.
            // see: A scheduled task whose trigger moved later reads its start earlier that day as its run, and never as a missed one
            DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime);

            bool RanBefore(DateTimeOffset at) =>
                !shared.Any(one => one < at && DayOf(one) == DayOf(at))
                && read.Starts.Any(one => one.Job == needed.Job && one.At < at && DayOf(one.At) == DayOf(at));

            var missed = due.Where(at => at >= known && at + Late <= now && !Ran(at) && !RanBefore(at) && !StoodOff(at)).Select(at => (DateTimeOffset?)at).LastOrDefault();

            // A start written since the reading is this task's where its own newest time due is the one before it.
            var newest = due.Count == 0 ? null : read.Starts
                .Where(one => one.Job == needed.Job && one.At >= due[^1] - Early && (task.LastRun is null || one.At > task.LastRun))
                .Select(one => (DateTimeOffset?)one.At).LastOrDefault();

            if (newest is { } since && shared.Any(one => one > due[^1] && since >= one - Early))
            {
                newest = null;
            }

            var changes = read.Changes.Where(one => one.Name == needed.Name).ToArray();
            var backOn = changes.Length > 0 && changes[^1].State == On && changes[^1].At >= now - SaidFor - Late ? changes[^1].At : (DateTimeOffset?)null;
            var wentOff = backOn is null ? null : changes.Where(one => one.At < backOn && one.State != On).Select(one => (DateTimeOffset?)one.At).LastOrDefault();
            var lastRun = newest ?? task.LastRun;
            var lastResult = newest is null ? task.LastResult : null;

            // A row standing for one time of its task: its last run the newest start whose newest time due before it was this time's,
            // read from the starts written down and the scheduler's last run, and what that came to only where the run is the
            // scheduler's last.
            // see: Ten scheduled tasks do the system's work, the fill checks one task of three times and the local run one of its late slot
            if (needed.OneTime)
            {
                var all = SharedOver(now - Lookback);
                var mine = Due(needed, task, now - Lookback, now, zone).ToHashSet();

                lastRun = read.Starts.Where(one => one.Job == needed.Job).Select(one => one.At)
                    .Concat(task.LastRun is { } scheduled ? [scheduled] : [])
                    .Where(at => at <= now && all.Where(due => due <= at + Early).Select(due => (DateTimeOffset?)due).LastOrDefault() is { } before && mine.Contains(before))
                    .Select(at => (DateTimeOffset?)at)
                    .Max();
                lastResult = lastRun is { } own && task.LastRun is { } theirs && (own - theirs).Duration() <= Early ? task.LastResult : null;
                newest = lastRun == task.LastRun ? null : lastRun;
            }

            rows.Add(Ended(new TaskRow(
                needed, state, null,
                lastRun,
                lastResult,
                Due(needed, task, now, now.AddDays(62), zone).Where(at => at > now).Select(at => (DateTimeOffset?)at).FirstOrDefault(),
                missed)
            {
                OffSpell = wentOff is { } off && backOn is { } on ? (off, on) : null,
                Said = SaidOf(needed, lastRun, lastResult),
                PausedSince = PausedSince(read, needed.Name, state, null),
            }));
        }

        return rows;
    }

    // When a job's run that started at an instant ended and with what, the newest where two are written of it; none while it goes.
    static (DateTimeOffset At, long Code)? EndOf(ScheduleRead read, string job, DateTimeOffset? started) =>
        started is not { } at ? null
            : read.Ends.Where(one => one.Job == job && (one.Started - at).Duration() <= Early).Select(one => ((DateTimeOffset, long)?)(one.At, one.Code)).LastOrDefault();

    // A task standing with the times alone that fall in a row's part of the day, in the scheduler's wall clock; none where it holds
    // no such time.
    static TaskRead? Within(TaskRead task, NeededTask needed, TimeZoneInfo zone)
    {
        TaskTime[] times =
        [
            .. task.Times.Where(time => TimeOnly.FromTimeSpan(TimeZoneInfo.ConvertTime(time.Start, zone).TimeOfDay) is var wall && wall >= needed.From && wall < needed.Until),
        ];

        return times.Length == 0 ? null : task with { Times = times };
    }

    // A job no task of its own starts, started as its named task's run ends: its state its task's, its last run the newest start of
    // its job written down, ending in an error where the log kept of a failed run is of that start, and its next the task's next
    // time, after which it starts. It needs no look of its own: its task's row says whatever that task needs.
    // see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
    static TaskRow Following(ScheduleRead read, NeededTask needed, TaskRead? task, DateTimeOffset now, TimeZoneInfo zone)
    {
        var state = task is null ? Gone : task.On ? On : Off;
        var last = read.Starts.Where(one => one.Job == needed.Job && one.At <= now).Select(one => (DateTimeOffset?)one.At).Max();
        var failed = last is { } started && read.Kept.TryGetValue(JobFolder(needed.Job), out var run) && (run.Started - started).Duration() <= Early ? run.Said : null;
        var next = task is { On: true } ? Due(needed, task, now, now.AddDays(62), zone).Where(at => at > now).Select(at => (DateTimeOffset?)at).FirstOrDefault() : null;

        return new TaskRow(needed, state, null, last, failed is null ? null : 1, next, null) { Said = failed };
    }

    // What a kept drawing stands on: which tasks are not on, which missed a run, which the operator paused, which starts of a task
    // are switched off, and whether the reading is stale.
    public static string StandingOn(string dataRoot, DateTimeOffset now, TimeZoneInfo zone) =>
        Read(dataRoot) is not { } read ? "unread"
            : string.Join(',', Rows(read, now, zone).Where(row => !row.Task.Follows && (row.State != On || row.Missed is not null || row.PausedSince is not null)).Select(row => FormattableString.Invariant($"{row.Task.Id}:{row.State}:{row.Missed?.UtcTicks}:{row.PausedSince?.UtcTicks}")))
                + string.Concat(read.Tasks.Where(task => task.Held.Count > 0).Select(task => FormattableString.Invariant($"|{task.Name} without {string.Join(',', task.Held.Select(time => time.Start.UtcTicks))}")))
                + (now - read.ReadAt > Stale ? "|stale" : string.Empty);

    // The time a task would have started at inside a stretch by the starts it holds switched on, and by those switched off, the
    // first of each: none of either where the task holds no start there.
    // see: A warning that a report is late names the start that is switched off
    public static (DateTimeOffset? On, DateTimeOffset? Off) StartIn(TaskRead task, DateTimeOffset from, DateTimeOffset until, TimeZoneInfo zone)
    {
        var needed = Needed.FirstOrDefault(one => one.Name == task.Name) ?? new NeededTask(task.Name, task.Name, task.Name);

        DateTimeOffset? First(IReadOnlyList<TaskTime> times) =>
            Due(needed, task with { Times = times }, from - Early, until - Early, zone).Where(at => at < until - Early).Select(at => (DateTimeOffset?)at).FirstOrDefault();

        return (First(task.Times), First(task.Held));
    }

    // Whether a task is on with a start switched on at a time of the day in a zone.
    public static bool StartsAt(ScheduleRead? read, string name, TimeOnly at, TimeZoneInfo zone) =>
        read?.Tasks.FirstOrDefault(one => one.Name == name) is { On: true } task
        && task.Times.Any(time => TimeOnly.FromTimeSpan(TimeZoneInfo.ConvertTime(time.Start, zone).TimeOfDay) == at);

    // Each time a task is due within a span, both ends in it, oldest first.
    static IReadOnlyList<DateTimeOffset> Due(NeededTask needed, TaskRead task, DateTimeOffset from, DateTimeOffset to, TimeZoneInfo zone)
    {
        var due = new SortedSet<DateTimeOffset>();

        foreach (var time in task.Times)
        {
            var wall = TimeZoneInfo.ConvertTime(time.Start, zone).TimeOfDay;

            for (var day = from.UtcDateTime.Date.AddDays(-1); day <= to.UtcDateTime.Date.AddDays(1); day = day.AddDays(1))
            {
                DateTimeOffset at;

                if (time.Daily)
                {
                    at = new DateTimeOffset(day + time.Start.UtcDateTime.TimeOfDay, TimeSpan.Zero);
                }
                else if ((time.Days & (1 << (int)day.DayOfWeek)) == 0)
                {
                    continue;
                }
                else
                {
                    var local = DateTime.SpecifyKind(day + wall, DateTimeKind.Unspecified);

                    // A wall clock a change of daylight saving skips is the hour after it.
                    local = zone.IsInvalidTime(local) ? local.AddHours(1) : local;
                    at = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
                }

                if (at >= from && at <= to && at >= time.Start && (!needed.FirstWeekAlone || at.Day <= 7))
                {
                    due.Add(at);
                }
            }
        }

        return [.. due];
    }

    static IReadOnlyList<TaskTime> Times(string stated) =>
    [
        .. stated.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(one => one.Split('|'))
            .Where(one => one is ["daily" or "weekly", _, _])
            .Select(one => (Kind: one[0], At: DateTimeOffset.TryParse(one[1], CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var start) ? start : (DateTimeOffset?)null, Days: int.TryParse(one[2], NumberStyles.None, CultureInfo.InvariantCulture, out var days) ? days : 0))
            .Where(one => one.At is not null)
            .Select(one => new TaskTime(one.Kind == "daily", one.At!.Value, one.Days)),
    ];

    static DateTimeOffset? Instant(string stated) =>
        DateTimeOffset.TryParseExact(stated, InstantForm, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;

    // A file's lines by their tabs, none where it is not there or is being replaced as it is read.
    static IReadOnlyList<string[]> Lines(string file)
    {
        try
        {
            using var reading = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));

            return [.. reading.ReadToEnd().Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0).Select(line => line.Split('\t'))];
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
