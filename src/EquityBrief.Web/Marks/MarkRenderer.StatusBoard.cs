using System.Text;

namespace EquityBrief.Web.Marks;

// One thing that runs or checks, as the Run page's board draws it: what it is, when it last ran, what it found, what is next,
// whether it needs looking at, and the detail its row opens to in place.
public sealed record StatusRow(string Key, string What, string Last, string Found, string Next, bool Warns, string Detail)
{
    // Drawn open, as the night's row is where the address named the night.
    public bool Open { get; init; }

    // Left out of what needs a look because the operator said they paused it.
    // see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
    public bool Paused { get; init; }
}

// The top of the Run page: one table of everything that runs or checks, the rows needing a look first, each opening in place to
// its detail; and the address another page links one row by, which opens it.
// see: The Run page opens on one board of everything that runs or checks with the rows needing a look first, and each banner opens its row
public sealed partial class MarkRenderer
{
    public const string StatusBoardId = "status-board";

    public const string StatusBoardHeading = "Is everything running";

    // The key of the address naming the row to open, and the night's own row.
    public const string StatusRowKey = "row";

    public const string NightRow = "night";

    public static string StatusRowId(string key) => "status-" + key;

    public static string StatusRowAddress(string runRoute, string key) => runRoute + "?" + StatusRowKey + "=" + Uri.EscapeDataString(key);

    // The board's parts: a section of the Run page marked with the row it stands under and what that row says it found, which
    // the board lifts out of the night's page and draws under its row.
    // see: The Run page shows its board alone and each section opens in place under the row it belongs to
    public const string PricesPart = "prices";

    public const string VariantsPart = "variants";

    public const string ComparePart = "compare";

    public const string MonthlyPart = "monthly";

    public const string ReportsPart = "reports";

    public const string LocalModelPart = "local-model";

    public const string PageTimesPart = "page-times";

    public static string BoardPart(string key, string html, string? found = null) =>
        html.Length == 0
            ? string.Empty
            : "<!--board:" + key + "|" + System.Net.WebUtility.HtmlEncode(found ?? string.Empty).Replace("-", "&#45;", StringComparison.Ordinal) + "-->" + html + "<!--/board:" + key + "-->";

    static readonly System.Text.RegularExpressions.Regex Part = new(@"<!--board:(?<key>[a-z-]+)\|(?<found>[^>]*?)-->(?<html>.*?)<!--/board:\k<key>-->", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // The page less its parts, and each part with what its row says it found.
    public static (string Remaining, IReadOnlyList<(string Key, string Found, string Html)> Parts) BoardParts(string page)
    {
        var parts = new List<(string Key, string Found, string Html)>();
        var rest = Part.Replace(page, match =>
        {
            parts.Add((match.Groups["key"].Value, System.Net.WebUtility.HtmlDecode(match.Groups["found"].Value), match.Groups["html"].Value));

            return string.Empty;
        });

        return (rest, parts);
    }

    // The rows needing a look first, each kind in the order given.
    public static IReadOnlyList<StatusRow> WorstFirst(IEnumerable<StatusRow> rows) =>
        [.. rows.Select((row, at) => (row, at)).OrderBy(one => one.row.Warns ? 0 : 1).ThenBy(one => one.at).Select(one => one.row)];

    // What the stored news comes to, in one line beneath the list, or nothing where no story is stored.
    // see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
    public static string NewsSizeLine(EquityBrief.Core.News.NewsSize? size) =>
        size is null
            ? string.Empty
            : FormattableString.Invariant($"<p class=\"sb-news-size\" data-since=\"{size.From:yyyy-MM-dd}\" data-stories=\"{size.Stories}\" data-labels=\"{size.Labels}\" data-bytes=\"{size.Bytes}\">{Escaped(size.Said)}</p>");

    public static string StatusBoard(IReadOnlyList<StatusRow> rows, EquityBrief.Core.News.NewsSize? news = null)
    {
        var warns = rows.Count(row => row.Warns);
        var html = new StringBuilder(Formatted($"<section class=\"card status-board\" id=\"{StatusBoardId}\" data-card=\"{StatusBoardId}\" data-rows=\"{rows.Count}\" data-warns=\"{warns}\"><div class=\"card-h\"><div><h2>{StatusBoardHeading}</h2></div></div><div class=\"card-b\">"));

        html.Append(warns > 0
            ? Formatted($"<p class=\"card-summary\"><b>{Counted(warns, "thing needs", "things need")} a look</b>, listed first. Open a row to see its detail.</p>")
            : rows.Any(row => row.Paused)
            ? "<p class=\"card-summary\" data-all-well>Nothing needs a look, with what you paused left out. Open a row to see its detail.</p>"
            : "<p class=\"card-summary\" data-all-well>Everything ran and every check passed. Open a row to see its detail.</p>");

        html.Append("<div class=\"sb-table\" role=\"table\" aria-label=\"Everything that runs or checks\"><div class=\"sb-head\" role=\"row\"><span role=\"columnheader\">What</span><span role=\"columnheader\">Last</span><span role=\"columnheader\">What it found</span><span role=\"columnheader\">Next</span></div>");

        foreach (var row in rows)
        {
            var (dot, stands) = row.Warns ? ("warn", "Needs a look") : row.Paused ? ("paused", "Paused by you") : ("ok", "Well");

            html.Append(Formatted($"<details class=\"sb-row{(row.Warns ? " sb-warns" : string.Empty)}\" id=\"{Escaped(StatusRowId(row.Key))}\" data-status-row=\"{Escaped(row.Key)}\" data-warns=\"{(row.Warns ? "true" : "false")}\" role=\"row\"{(row.Open ? " open" : string.Empty)}><summary>"));
            html.Append(Formatted($"<span class=\"sb-what\" role=\"cell\"><i class=\"sb-dot {dot}\" aria-label=\"{stands}\"></i>{Escaped(row.What)}</span>"));
            html.Append(Formatted($"<span role=\"cell\" data-cell=\"Last\">{Escaped(row.Last)}</span><span role=\"cell\">{(row.Warns ? "<b>" + Escaped(row.Found) + "</b>" : Escaped(row.Found))}</span><span role=\"cell\" data-cell=\"Next\">{Escaped(row.Next)}</span>"));
            html.Append(Formatted($"</summary><div class=\"sb-detail\"{(row.Open ? string.Empty : OpenedParts.On("row-" + row.Key))}>{row.Detail}</div></details>"));
        }

        return html.Append("</div>").Append(NewsSizeLine(news)).Append("</div></section>").ToString();
    }
}
