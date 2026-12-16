using System.Globalization;
using EquityBrief.Api.Passes;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Research;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// One thing a run due overnight did not do, in the words Home and the Run page say it in at their tops.
public sealed record MorningNotice(string Kind, string Opening, string Says);

// A run of the newest night's order changes that stopped before it stored them, no later run having written them: the night and
// when the run stopped.
public sealed record OrderChangesFailure(DateOnly Night, DateTimeOffset At);

// What Home and the Run page say at their tops the morning after a run due overnight did not do its work: the newest night's
// order changes a run could not store, a research report no off-peak run wrote though one was due since it was asked for, a
// report a run tried and could not write in the last day, and a copy of the store not made at its own run. Each is worked from
// the run log, the queue, the off-peak run's own log and the copies' rows, and leaves the page once the order changes are
// written, the report is written or taken out, a day has passed, or a copy is made.
// see: Home says the morning after that an off-peak run wrote no report it was due to or that the store was not copied
// see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page
public static class MorningNotices
{
    public const string OrderChangesFailed = "order-changes-failed";

    public const string ReportWaits = "report-waits";

    public const string ReportRefused = "report-refused";

    public const string StoreNotCopied = "store-not-copied";

    public const string TaskOff = "task-off";

    public const string TaskMissed = "task-missed";

    public const string NothingScheduled = "nothing-scheduled";

    // How long after a run is due it is given to start before a page says it did not.
    public static readonly TimeSpan Late = TimeSpan.FromHours(2);

    // How long a report a run could not write is said for.
    public static readonly TimeSpan SaidFor = TimeSpan.FromDays(1);

    public static IReadOnlyList<MorningNotice> Of(
        IReadOnlyList<RequestRow> queue,
        OffPeakRead? run,
        StoreCopyRead copies,
        IReadOnlyList<ResearchPricing> pricings,
        DateTimeOffset now,
        TimeZoneInfo zone,
        OrderChangesFailure? changes = null)
    {
        var notices = new List<MorningNotice>();

        if (changes is { } failed)
        {
            notices.Add(new MorningNotice(
                OrderChangesFailed,
                string.Create(CultureInfo.InvariantCulture, $"The order changes of the night of {failed.Night:d MMM} were not stored."),
                $"The run writing them stopped at {OffPeakScreen.Stated(failed.At, now, zone)}, so Orders and every page saying where an order or trade stands may be missing what it would have written. The next off-peak run tries again, and this line goes once a run writes them or the next night is in."));
        }

        if (Waiting(queue, run, pricings, now, zone) is { } waiting)
        {
            notices.Add(waiting);
        }

        if (Refused(queue, now, zone) is { } refused)
        {
            notices.Add(refused);
        }

        if (NotCopied(copies, now, zone) is { } uncopied)
        {
            notices.Add(uncopied);
        }

        return notices;
    }

    // What the machine's scheduler did not do, as it was last read: a task the system needs switched off or gone, one whose run of
    // the last day was due and did not start, and nothing scheduled having started for longer than a day.
    // see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
    public static IReadOnlyList<MorningNotice> Scheduled(ScheduleRead? read, DateTimeOffset now, TimeZoneInfo zone)
    {
        // launchd says neither when a job ran nor when it runs next, and holds one job where Windows holds several, so nothing is said
        // of it here and the Run page's card states what it does say.
        if (read is not { System: ScheduledTasks.Windows })
        {
            return [];
        }

        var notices = new List<MorningNotice>();

        if (now - read.ReadAt > ScheduledTasks.Stale)
        {
            notices.Add(new MorningNotice(NothingScheduled, "No scheduled job has started for more than a day.", $"The newest started at {OffPeakScreen.Stated(read.ReadAt, now, zone)}, so the computer or its scheduler may have been off since."));
        }

        foreach (var row in ScheduledTasks.Rows(read, now, zone))
        {
            if (row.State != ScheduledTasks.On)
            {
                var found = row.FoundAt is { } at ? $" It was first found so at {OffPeakScreen.Stated(at, now, zone)}." : string.Empty;

                notices.Add(row.State == ScheduledTasks.Off
                    ? new MorningNotice(TaskOff, $"{Named(row.Task)} is switched off.", $"Its scheduled task, \"{row.Task.Name}\", does not run until it is switched on in Windows' Task Scheduler.{found}")
                    : new MorningNotice(TaskOff, $"{Named(row.Task)} has no scheduled task.", $"No task named \"{row.Task.Name}\" is in the machine's scheduler, so it does not run.{found}"));
            }
            else if (row.Missed is { } due)
            {
                notices.Add(new MorningNotice(TaskMissed, $"{Named(row.Task)} missed its run.", $"It was due at {OffPeakScreen.StatedWithDay(due, zone)} and did not start.{(row.Next is { } next ? $" It runs next at {OffPeakScreen.Stated(next, now, zone)}." : string.Empty)}"));
            }
        }

        return notices;

        static string Named(NeededTask task) => task.Words.Split(',')[0];
    }

    // The requests an off-peak run was due to have written: each asked for before a run whose start is past by more than the time
    // it is given, with nothing being written now. The oldest one's first run is the one named.
    static MorningNotice? Waiting(IReadOnlyList<RequestRow> queue, OffPeakRead? run, IReadOnlyList<ResearchPricing> pricings, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (run is { Going: true } || queue.Any(row => row.State == ResearchRequests.Writing))
        {
            return null;
        }

        (RequestRow Row, DateTimeOffset Due)[] late =
        [
            .. queue
                .Where(row => row.State == ResearchRequests.Outstanding)
                .Select(row => (Row: row, Due: OffPeakRun.NextAt(pricings, row.AskedAt)))
                .Where(one => one.Due is { } due && due + Late <= now)
                .Select(one => (one.Row, one.Due!.Value))
                .OrderBy(one => one.Value),
        ];

        if (late.Length == 0)
        {
            return null;
        }

        var due = late[0].Due;
        var why = run switch
        {
            null => "No off-peak run has been kept, so its scheduled task may be switched off.",
            _ when run.Started < late[0].Row.AskedAt => $"No off-peak run has started since the one due at {OffPeakScreen.Stated(due, now, zone)}, so its scheduled task may be switched off.",
            { Ended: null } => $"The off-peak run started at {OffPeakScreen.Stated(run.Started, now, zone)} was stopped before its end.",
            _ when run.Steps.FirstOrDefault(step => step.Step.Name == OffPeakSteps.Drain) is { ExitCode: { } exit and not 0 } =>
                string.Create(CultureInfo.InvariantCulture, $"The off-peak run started at {OffPeakScreen.Stated(run.Started, now, zone)} stopped on an error, {exit}, while writing the queued reports."),
            _ => $"The off-peak run started at {OffPeakScreen.Stated(run.Started, now, zone)} ended without writing {(late.Length == 1 ? "it" : "them")}.",
        };

        return new MorningNotice(
            ReportWaits,
            late.Length == 1 ? "A research report is late." : $"{late.Length.ToString(CultureInfo.InvariantCulture)} research reports are late.",
            $"{Named(late.Select(one => one.Row.Ticker))} {(late.Length == 1 ? "was" : "were")} due in the off-peak run at {OffPeakScreen.Stated(due, now, zone)}. {why}");
    }

    static MorningNotice? Refused(IReadOnlyList<RequestRow> queue, DateTimeOffset now, TimeZoneInfo zone)
    {
        // A report asked for again since is said by its own request and not by the one refused.
        RequestRow[] refused =
        [
            .. queue
                .Where(row => row.State == ResearchRequests.Refused && row.SettledAt is { } at && now - at <= SaidFor)
                .Where(row => !queue.Any(later => later.Ticker == row.Ticker && later.AskedAt > row.AskedAt)),
        ];

        return refused.Length == 0
            ? null
            : new MorningNotice(
                ReportRefused,
                refused.Length == 1 ? "A research report was not written." : $"{refused.Length.ToString(CultureInfo.InvariantCulture)} research reports were not written.",
                string.Join(' ', refused.Select(row => $"{row.Ticker}, tried at {OffPeakScreen.Stated(row.SettledAt!.Value, now, zone)}: {(row.Reason ?? "no reason was recorded").TrimEnd('.')}.")));
    }

    // The store's newest copy run due, past by more than the time it is given, and no copy made or still going since: a store no
    // copy has ever been recorded of is the Run page's own line and no morning's notice.
    static MorningNotice? NotCopied(StoreCopyRead copies, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (copies.Newest is not { } copy || StoreCopies.DueBy(now - Late) is not { } due || copy.MadeAt >= due || (copy.StartedAt >= due && !copy.Gone))
        {
            return null;
        }

        var why = copy.StartedAt >= due ? $"The copy started at {OffPeakScreen.Stated(copy.StartedAt!.Value, now, zone)} was ended before it finished."
            : copy.FailedAt >= due ? $"The copy tried at {OffPeakScreen.Stated(copy.FailedAt!.Value, now, zone)} was not made: {(copy.Failed ?? "no reason was recorded").TrimEnd('.')}."
            : "No copy has started since, so its scheduled task may be switched off.";
        var last = copy.MadeAt is { } made ? $" The newest copy is from {TimeZoneInfo.ConvertTime(made, zone).ToString("d MMM yyyy", CultureInfo.InvariantCulture)}." : " No copy has been made yet.";

        return new MorningNotice(StoreNotCopied, "The store was not copied.", $"Its copy was due at {OffPeakScreen.Stated(due, now, zone)}. {why}{last}");
    }

    // What a kept drawing of either page stands on beside what the store holds, since a notice begins when a run's time passes with
    // nothing written: how many of the day's runs are past the time each is given.
    public static int PastToday(IReadOnlyList<ResearchPricing> pricings, DateTimeOffset now)
    {
        var day = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);

        return OffPeakRun.Times(pricings).Append(StoreCopies.RunsAt.ToTimeSpan()).Count(time => day + time + Late <= now);
    }

    static string Named(IEnumerable<string> tickers)
    {
        string[] all = [.. tickers.Distinct(StringComparer.Ordinal)];

        return all.Length == 1 ? all[0] : string.Join(", ", all[..^1]) + " and " + all[^1];
    }
}
