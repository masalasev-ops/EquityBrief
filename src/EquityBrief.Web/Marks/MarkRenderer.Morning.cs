namespace EquityBrief.Web.Marks;

// The Run page's line saying when the newest night's last paper version of the picker ended.
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
public sealed partial class MarkRenderer
{
    public static string PaperVersionEnded(string line) =>
        Formatted($"<p class=\"card-summary\" data-picker-paper-ended>{Escaped(line)}</p>");
}
