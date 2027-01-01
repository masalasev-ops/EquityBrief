using System.Globalization;
using EquityBrief.Core.Configuration;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The Run page's card of the scheduled tasks, from the files tools/schedule writes as each job starts and as it ends.
// see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
public static class ScheduleScreen
{
    // What Windows' scheduler answers for a task going now, never started, and ended from outside.
    const long Running = 267009;

    const long NotYetRun = 267011;

    const long Ended = 267014;

    public static string Card(ScheduleRead? read, DateTimeOffset now, TimeZoneInfo zone) =>
        read is null
            ? MarkRenderer.ScheduleCard([], null)
            : MarkRenderer.ScheduleCard([.. ScheduledTasks.Rows(read, now, zone).Select(row => View(row, now, zone))], OffPeakScreen.Stated(read.ReadAt, now, zone));

    public static ScheduledTaskView View(TaskRow row, DateTimeOffset now, TimeZoneInfo zone)
    {
        var found = row.FoundAt is { } at ? ", found so at " + OffPeakScreen.Stated(at, now, zone) : string.Empty;
        var follows = row.Task.Follows;
        var ended = row.EndedAt is { } end ? " at " + OffPeakScreen.Stated(end, now, zone) : string.Empty;

        return new ScheduledTaskView(
            row.Task.Words,
            row.Task.Name,
            row.State,
            !follows && row.PausedSince is null && (row.State != ScheduledTasks.On || row.Missed is not null),
            row.State switch
            {
                // see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
                _ when follows && row.State == ScheduledTasks.On => row.Task.After is { } before ? $"Starts as {before} end" : "Starts as each monthly run ends",
                _ when follows => "Waits on the monthly run, whose task is " + (row.State == ScheduledTasks.Off ? "switched off" : "not in the scheduler"),
                ScheduledTasks.Off => "Switched off" + found,
                ScheduledTasks.Gone => "Not in the scheduler" + found,
                _ when row.Missed is { } missed => "On, but did not start at " + OffPeakScreen.StatedWithDay(missed, zone),
                _ when row.OffSpell is { } spell => "On again since " + OffPeakScreen.StatedWithDay(spell.On, zone) + ", switched off from " + OffPeakScreen.StatedWithDay(spell.Off, zone) + ", so no run due between was missed",
                _ => "On",
            },
            row.LastRun is { } last ? OffPeakScreen.Stated(last, now, zone) : "Not run yet",
            row.LastResult switch
            {
                null or NotYetRun => string.Empty,
                0 => "ended well" + ended,
                Running => "was running when read",
                Ended => "was stopped before it ended",
                // see: A scheduled task whose last run ended in an error says on the Run page the last line its run printed
                _ when row.Said is { } said => "ended in an error" + ended + ": " + said,
                { } code => "ended in an error" + ended + ", code " + code.ToString(CultureInfo.InvariantCulture) + ", and no log of the run was found",
            },
            row.Next is { } next ? (follows ? "After the monthly run at " : string.Empty) + OffPeakScreen.Stated(next, now, zone) : row.State == ScheduledTasks.On ? "Not stated by this computer's scheduler" : "None while it is off")
        {
            Key = row.Task.Id,
            Follows = follows,
            After = row.Task.After,
            OneTime = row.Task.OneTime,
            Paused = row.PausedSince is { } since ? "paused by you since " + TimeZoneInfo.ConvertTime(since, zone).ToString("d MMM", CultureInfo.InvariantCulture) : null,
            LastRunAt = row.LastRun,
        };
    }
}
