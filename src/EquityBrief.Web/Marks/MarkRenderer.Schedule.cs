using System.Text;

namespace EquityBrief.Web.Marks;

// One scheduled task in the words the Run page draws it in: the job, its name in the machine's scheduler, its state and whether
// that state needs the operator, its last run and what it came to, and its next.
public sealed record ScheduledTaskView(string Words, string Name, string State, bool Warns, string Says, string LastRun, string CameTo, string Next);

// The scheduled tasks the system needs, as the machine's scheduler was last read, and the line at the top of Home and the Run page
// for one that is off, gone or missed its run.
// see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
public sealed partial class MarkRenderer
{
    public const string ScheduleCardId = "scheduled-tasks";

    public const string ScheduleHeading = "Scheduled tasks";

    public static string ScheduleBanner(string kind, string opening, string says, string? runRoute) =>
        Formatted($"<section class=\"proof-banner\" role=\"alert\" data-morning=\"{Escaped(kind)}\"><p><b>{Escaped(opening)}</b> {Escaped(says)}</p>")
        + (runRoute is null ? string.Empty : Formatted($"<p><a href=\"{Escaped(runRoute)}\">See every scheduled task on the Run page.</a></p>"))
        + "</section>";

    public static string ScheduleCard(IReadOnlyList<ScheduledTaskView> tasks, string? readAt)
    {
        var html = new StringBuilder(Formatted($"<section class=\"card proof-card\" id=\"{ScheduleCardId}\" data-card=\"{ScheduleCardId}\" data-tasks=\"{tasks.Count}\"><div class=\"card-h\"><div><h2>{ScheduleHeading}</h2></div></div><div class=\"card-b\">"));

        html.Append("<p class=\"card-summary\">Every job the computer's scheduler has to start for the system to work, as the scheduler was read when the newest job started. Home says so when one is off, missing or did not start within two hours of its time.</p>");

        // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
        html.Append(Formatted($"<p class=\"card-summary\" data-picker-times>{Escaped(Core.Judge.PickerMorning.Times)}</p>"));

        if (readAt is null)
        {
            return html.Append("<p class=\"degraded\" data-schedule=\"unread\">The scheduler has not been read yet. It is read as the next scheduled job starts.</p></div></section>").ToString();
        }

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"proof-nights schedule-tasks\"><caption>As read at {Escaped(readAt)}</caption><thead><tr><th>Job</th><th>State</th><th>Last run</th><th>Next run</th></tr></thead><tbody>"));

        foreach (var task in tasks)
        {
            html.Append(Formatted($"<tr data-task=\"{Escaped(task.Name)}\" data-state=\"{Escaped(task.State)}\" data-warns=\"{(task.Warns ? "true" : "false")}\"><td>{Escaped(task.Words)}</td><td>"));
            html.Append(task.Warns ? "<b class=\"schedule-warns\">" + Escaped(task.Says) + "</b>" : Escaped(task.Says));
            html.Append(Formatted($"</td><td>{Escaped(task.LastRun)}"));
            html.Append(task.CameTo.Length == 0 ? string.Empty : "<br><span class=\"muted\">" + Escaped(task.CameTo) + "</span>");
            html.Append(Formatted($"</td><td>{Escaped(task.Next)}</td></tr>"));
        }

        return html.Append("</tbody></table></div></div></section>").ToString();
    }
}
