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
    public const string GroupMark = "data-grouped";

    // The mark a table of records carries with its name: each of its rows a different stored record, one line of a filing or one
    // trade, which this check passes over and every other check holds. A table carrying a name not named here passes nothing.
    // see: A table of records is named in section 17 and passes over the repeated-rows check alone
    public const string RecordsMark = "data-records";

    public const string FilingSegments = "a filing's lines by segment";

    public const string FiledQuarters = "the filed quarters";

    public const string QuarterLines = "a quarter's lines";

    public const string QuartersRead = "the quarters read";

    public const string PeerValues = "the peers' values";

    public const string LedgerSettled = "the Ledger's settled setups";

    public const string Statement = "an account's statement";

    public const string OpenTrades = "an account's open trades";

    public const string ClosedTrades = "an account's closed trades";

    public const string RevisionTrades = "every running revision's trades together";

    public const string Forming = "the stocks forming on Plans";

    public const string Readings = "By strategy's readings";

    public const string Survivors = "the researcher's week's survivors";

    public const string BeforeTheCap = "the picker's trades before the cap correction";

    public const string Reports = "the reports written over the last seven nights";

    public const string Margins = "a stock's margins by quarter";

    public const string Estimates = "the analysts' estimates by period";

    public const string OlderBands = "the older bands";

    public const string Levels = "a stock's levels";

    public const string Years = "a rule's years";

    public const string PickerTrades = "an AI stock picker account's trades and orders";

    public const string Reactions = "the reactions to a stock's reports";

    public const string ReplayDays = "a finished trade's days";

    public const string DataFindings = "the data check's findings";

    public const string MembersByYear = "the indices' members by year";

    // Every table of records, as section 17's row A table's repeated rows names them.
    public static readonly IReadOnlyList<string> RecordTables =
    [
        FilingSegments, FiledQuarters, QuarterLines, QuartersRead, PeerValues, LedgerSettled, Statement, OpenTrades, ClosedTrades, RevisionTrades,
        Forming, Readings, Survivors, BeforeTheCap, Reports, Margins, Estimates, OlderBands, Levels, Years, PickerTrades, Reactions, ReplayDays,
        DataFindings, MembersByYear,
    ];

    // The mark of the line an order's news stands on beneath the order. It belongs to the order's own row, so five orders the morning
    // found nothing bad for are no five rows alike.
    public const string NewsOfMark = "data-news-of";

    // The mark of the line a new test's result on past prices stands on beneath the test, which belongs to the test's own row too.
    public const string PastOfMark = "data-past-of";

    // The mark a table of records opens with, a space before it; no name holds a quote, an ampersand or a bracket.
    public static string Records(string name) => $" {RecordsMark}=\"{name}\"";

    // Each table's words drawn by more rows than the limit, with how many rows draw them.
    public static IEnumerable<(string Words, int Rows)> Past(string markup)
    {
        foreach (var table in Table().Matches(Group().Replace(markup, string.Empty)).Select(found => found.Value))
        {
            if (RecordsName().Match(table) is { Success: true } records && RecordTables.Contains(WebUtility.HtmlDecode(records.Groups["name"].Value), StringComparer.Ordinal))
            {
                continue;
            }

            var said = Row().Matches(table)
                .Where(row => row.Value[..row.Value.IndexOf('>', StringComparison.Ordinal)] is var opens && !opens.Contains(NewsOfMark, StringComparison.Ordinal) && !opens.Contains(PastOfMark, StringComparison.Ordinal))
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

            html.Append($"<tbody class=\"row-group\" {GroupMark} data-group=\"{WebUtility.HtmlEncode(group.Key)}\" data-count=\"{held.Length}\">")
                .Append($"<tr class=\"group-head\"><td colspan=\"{columns}\">{head(group.Key, held.Length)}</td></tr>")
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
    [GeneratedRegex("<(?<tag>details|tbody)\\b[^>]*\\b" + GroupMark + "\\b[^>]*>.*?</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Group();

    [GeneratedRegex("<tr\\b[^>]*>.*?</tr>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Row();

    // The name a table's own opening tag gives it as a table of records.
    [GeneratedRegex("^<table\\b[^>]*\\s" + RecordsMark + "=\"(?<name>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex RecordsName();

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
