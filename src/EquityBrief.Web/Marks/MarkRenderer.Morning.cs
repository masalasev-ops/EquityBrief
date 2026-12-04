namespace EquityBrief.Web.Marks;

// What a run due overnight did not do, at the top of Home and the Run page, with the way to the queue where a report is what waits.
// see: Home says the morning after that an off-peak run wrote no report it was due to or that the store was not copied
public sealed partial class MarkRenderer
{
    public static string MorningBanner(string kind, string opening, string says, string? queueRoute) =>
        Formatted($"<section class=\"proof-banner\" role=\"alert\" data-morning=\"{Escaped(kind)}\"><p><b>{Escaped(opening)}</b> {Escaped(says)}</p>")
        + (queueRoute is null ? string.Empty : Formatted($"<p><a href=\"{Escaped(queueRoute)}\">See the queue and the run's log.</a></p>"))
        + "</section>";
}
