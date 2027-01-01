using System.Text;

namespace EquityBrief.Web.Marks;

// One scheduled task in the words the Run page draws it in: the job, its name in the machine's scheduler, its state and whether
// that state needs the operator, its last run and what it came to, and its next.
public sealed record ScheduledTaskView(string Words, string Name, string State, bool Warns, string Says, string LastRun, string CameTo, string Next)
{
    // For a task the operator said they paused, "paused by you since 12 Dec"; none otherwise.
    public string? Paused { get; init; }

    // When its last run started, as the scheduler gave it; none where it has not run.
    public DateTimeOffset? LastRunAt { get; init; }

    // What the row is known by: its task's name, or for one time of a task, or a job started as a task's run ends, its own.
    public string Key { get => key ?? Name; init => key = value; }

    string? key;

    // Whether it is a job no task of its own starts, started as its task's run ends, which has no press of its own.
    public bool Follows { get; init; }

    // The job such a one is started at the end of, where that is not its task's own run.
    public string? After { get; init; }

    // Whether it stands for one of the times of a task holding several, as each fill check does.
    public bool OneTime { get; init; }
}

// The scheduled tasks the system needs, as the machine's scheduler was last read, and the press by which the operator says one
// was paused on purpose.
// see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
public sealed partial class MarkRenderer
{
    public const string ScheduleCardId = "scheduled-tasks";

    public const string ScheduleHeading = "Scheduled tasks";

    // The press in a task's row saying the operator paused it, with what the surface answered beneath it; once it is marked, the
    // line saying so in its place.
    // see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
    public static string PausePress(ScheduledTaskView task, string route) =>
        task.Paused is { } paused
            ? Formatted($"<p class=\"pause-marked\" data-paused>This task is {Escaped(paused)}, so its row needs no look. The mark goes once the task is switched on again.</p><div class=\"pause-said\" role=\"status\"></div>")
            : Formatted($"<form class=\"pause-press\" method=\"post\" action=\"{Escaped(route)}\"><input type=\"hidden\" name=\"task\" value=\"{Escaped(task.Name)}\"><button type=\"submit\" class=\"btn\">I paused this</button><span class=\"muted\">Press it once you have switched the task off yourself. Its row then says so and needs no look until the task is switched on again. The press switches nothing.</span><div class=\"pause-said\" role=\"status\"></div></form>");

    public static string ScheduleCard(IReadOnlyList<ScheduledTaskView> tasks, string? readAt)
    {
        var html = new StringBuilder(Formatted($"<section class=\"card proof-card\" id=\"{ScheduleCardId}\" data-card=\"{ScheduleCardId}\" data-tasks=\"{tasks.Count}\"><div class=\"card-h\"><div><h2>{ScheduleHeading}</h2></div></div><div class=\"card-b\">"));

        html.Append("<p class=\"card-summary\">Every job the computer's scheduler has to start for the system to work, as the scheduler was read when the newest job started. The light at the top of every page counts one that is off, missing or did not start within two hours of its time, unless you said you paused it.</p>");

        // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
        html.Append(Formatted($"<p class=\"card-summary\" data-picker-times>{Escaped(Core.Judge.PickerMorning.Times)}</p>"));

        if (readAt is null)
        {
            return html.Append("<p class=\"degraded\" data-schedule=\"unread\">The scheduler has not been read yet. It is read as the next scheduled job starts.</p></div></section>").ToString();
        }

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"proof-nights schedule-tasks\"><caption>As read at {Escaped(readAt)}</caption><thead><tr><th>Job</th><th>State</th><th>Last run</th><th>Next run</th></tr></thead><tbody>"));

        foreach (var task in tasks)
        {
            html.Append(Formatted($"<tr data-task=\"{Escaped(task.Key)}\" data-state=\"{Escaped(task.State)}\" data-warns=\"{(task.Warns ? "true" : "false")}\"><td>{Escaped(task.Words)}</td><td>"));
            html.Append(task.Warns ? "<b class=\"schedule-warns\">" + Escaped(task.Says) + "</b>" : Escaped(task.Says));
            html.Append(task.Paused is { } paused ? "<br><span class=\"muted\">" + Escaped(char.ToUpperInvariant(paused[0]) + paused[1..]) + "</span>" : string.Empty);
            html.Append(Formatted($"</td><td>{Escaped(task.LastRun)}"));
            html.Append(task.CameTo.Length == 0 ? string.Empty : "<br><span class=\"muted\">" + Escaped(task.CameTo) + "</span>");
            html.Append(Formatted($"</td><td>{Escaped(task.Next)}</td></tr>"));
        }

        return html.Append("</tbody></table></div></div></section>").ToString();
    }
}
