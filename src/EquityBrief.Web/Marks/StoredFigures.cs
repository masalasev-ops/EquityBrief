using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// A figure a page drew, named by the stored row it was read off and the column, as the page carries it beside the figure, so
// the sweep reads the row again and says where the two differ.
// see: No page of the Improvement loop works out a figure beyond counting stored rows
public sealed record StoredFigure(string Row, string Column, string Held);

public static partial class StoredFigures
{
    public const string None = "none";

    public const string Notebook = "notebook";

    public const string Change = "loop_proposal";

    // A run's changes counted for one strategy or for every one the page draws: how many it tested, how many of them passed, how
    // many searches found nothing better than today's rule, and the names of those.
    public const string RunChanges = "loop_run_changes";

    public const string WholeRun = "all";

    public const string LongSearch = "long_search";

    public const string PlanPoint = "plan_point";

    public const string LongTest = "loop_rule_year";

    public const string TakeProfitDay = "take_profit_day";

    public const string StopDay = "stop_day";

    public const string Failure = "research_failure";

    public const string Review = "judge_review";

    public const string Ideas = "idea_box";

    // A row's name on a page: its table and what finds it there.
    public static string Row(string table, params string[] key) => string.Join("|", [table, .. key]);

    public static string Held(double? figure) => figure is { } value ? value.ToString("R", CultureInfo.InvariantCulture) : None;

    // The attributes a drawn row carries for the sweep: its stored row's name and each figure it draws of it.
    public static string Mark(string row, params (string Column, double? Figure)[] figures) =>
        $" data-stored=\"{WebUtility.HtmlEncode(row)}\" data-figures=\"{string.Join(";", figures.Select(one => one.Column + "=" + Held(one.Figure)))}\"";

    // The same for a row a page draws in words, each figure as it is held.
    public static string MarkHeld(string row, params (string Column, string Held)[] figures) =>
        $" data-stored=\"{WebUtility.HtmlEncode(row)}\" data-figures=\"{WebUtility.HtmlEncode(string.Join(";", figures.Select(one => one.Column + "=" + one.Held)))}\"";

    // Stored names as one figure, in one order whichever order they are read in.
    public static string Names(IEnumerable<string> names) => string.Join("|", names.Order(StringComparer.Ordinal));

    public static IReadOnlyList<StoredFigure> Read(string html) =>
    [
        .. StoredMark().Matches(html).SelectMany(mark => WebUtility.HtmlDecode(mark.Groups["figures"].Value)
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(one => one.Split('=', 2))
            .Select(one => new StoredFigure(WebUtility.HtmlDecode(mark.Groups["row"].Value), one[0], one.Length > 1 ? one[1] : string.Empty))),
    ];

    [GeneratedRegex(" data-stored=\"(?<row>[^\"]*)\" data-figures=\"(?<figures>[^\"]*)\"")]
    private static partial Regex StoredMark();
}
