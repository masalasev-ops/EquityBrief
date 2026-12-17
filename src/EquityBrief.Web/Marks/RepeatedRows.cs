using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// Rows of one table that say the same thing. A row's words are read with its figures, its dates and the stocks it names set aside,
// and a table drawing past the limit of rows that read alike holds them in a group with its count instead, which opens to every
// row it holds, the newest first.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public static partial class RepeatedRows
{
    // The most rows of one table that may read the same.
    public const int Rows = 5;

    // The fewest words a row keeps, its figures, dates and stocks set aside, for it to read as words at all; a row of figures alone
    // repeats nothing.
    public const int Words = 3;

    // The mark a group of rows carries; the rows inside it share their words by design.
    public const string Grouped = "data-grouped";

    // Each table's words drawn by more rows than the limit, with how many rows draw them.
    public static IEnumerable<(string Words, int Rows)> Past(string markup)
    {
        foreach (var table in Table().Matches(Group().Replace(markup, string.Empty)).Select(found => found.Value))
        {
            var said = Row().Matches(table)
                .Select(row => Said(row.Value))
                .Where(words => words.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= Words)
                .GroupBy(words => words, StringComparer.Ordinal)
                .Where(alike => alike.Count() >= Rows);

            foreach (var alike in said)
            {
                yield return (alike.Key, alike.Count());
            }
        }
    }

    // A table's rows, each with the key it is grouped by, drawn in the order given, the newest first: a key two rows or more share
    // is one group opening with its count, every row of it inside, the groups in the order of each one's first row; a key one row
    // holds stands as its row.
    public static string Grouped(IEnumerable<(string Key, string Row)> rows, int columns, Func<string, int, string> head)
    {
        var html = new StringBuilder();

        foreach (var group in rows.GroupBy(row => row.Key, StringComparer.Ordinal))
        {
            var held = group.ToArray();

            if (held.Length == 1)
            {
                html.Append("<tbody>").Append(held[0].Row).Append("</tbody>");

                continue;
            }

            html.Append($"<tbody class=\"row-group\" {Grouped} data-group=\"{WebUtility.HtmlEncode(group.Key)}\" data-count=\"{held.Length}\">")
                .Append($"<tr class=\"group-head\"><th colspan=\"{columns}\" scope=\"rowgroup\">{head(group.Key, held.Length)}</th></tr>")
                .Append(string.Concat(held.Select(row => row.Row)))
                .Append("</tbody>");
        }

        return html.ToString();
    }

    // A row's words with its figures, dates, tickers and the stocks it names set aside, in lower case.
    public static string Said(string row)
    {
        var text = WebUtility.HtmlDecode(Tags().Replace(Named().Replace(row, " "), " "));
        var kept = new StringBuilder();

        foreach (var word in Spaces().Split(text))
        {
            var bare = word.Trim('(', ')', ',', '.', ';', ':', '"', '\'', '·', '-', '–');

            if (bare.Length == 0 || bare.Any(char.IsDigit) || Ticker().IsMatch(bare) || Months.Contains(bare))
            {
                continue;
            }

            kept.Append(kept.Length == 0 ? string.Empty : " ").Append(bare.ToLowerInvariant());
        }

        return kept.ToString();
    }

    static readonly HashSet<string> Months = new(StringComparer.Ordinal)
    {
        "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec",
        "January", "February", "March", "April", "June", "July", "August", "September", "October", "November", "December",
        "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday",
        "am", "pm", "ET",
    };

    // A table that holds no table inside it.
    [GeneratedRegex("<table\\b(?:(?!<table\\b).)*?</table>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Table();

    // A group of rows, its own rows inside, to its end.
    [GeneratedRegex("<(?<tag>details|tbody)\\b[^>]*\\b" + Grouped + "\\b[^>]*>.*?</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Group();

    [GeneratedRegex("<tr\\b[^>]*>.*?</tr>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Row();

    // A stock a row names: a link to its page, or an element marked with its ticker or its company.
    [GeneratedRegex("<a\\b[^>]*href=\"#/(?:name|chart)/[^\"]*\"[^>]*>.*?</a>|<(?<tag>[a-z]+)\\b[^>]*\\bdata-(?:ticker|company)=\"[^\"]*\"[^>]*>[^<]*</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Named();

    [GeneratedRegex("<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    // A ticker: capitals, with a dot or a dash inside, as BRK.B, to six letters.
    [GeneratedRegex("^[A-Z]{1,5}(?:[.-][A-Z]{1,2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex Ticker();
}
