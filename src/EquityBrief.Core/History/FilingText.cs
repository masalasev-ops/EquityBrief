using System.Net;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.History;

// One 10-Q or 10-K a filer filed, as the long filings name it: its form, the day its period ended and the day it was filed.
public sealed record TextFiling(string Cik, string Accession, string Form, DateOnly Reported, DateOnly Filed);

// A report's figure: the report of the same quarter a year before it was read against, and how much its words moved.
public sealed record TextChange(TextFiling Filing, TextFiling Against, double Change);

// A quarterly or annual report reduced to how much its words moved since the same quarter's report a year before, after
// Cohen, Malloy and Nguyen's "Lazy Prices" (2020): the report's main document read off its submission, its words counted with
// its tags, its hidden figures and its numbers set aside, and one minus the cosine similarity of the two counts, so an
// unchanged text reads nought and one sharing no word reads one.
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
public static class FilingText
{
    // The first day a report filed holds a figure from, and the first its report a year before is read from.
    public static DateOnly From { get; } = new(2018, 1, 1);

    public static DateOnly ReadFrom { get; } = new(2017, 1, 1);

    // How far from a year before a period's end the same quarter's may stand, a year of 52 or 53 weeks' drift.
    public const int DaysApart = 20;

    public const string Quarterly = "10-Q";

    public const string Annual = "10-K";

    public static IReadOnlyList<string> Forms { get; } = [Quarterly, Annual];

    static readonly Regex Document = new(@"<DOCUMENT>\s*<TYPE>(?<type>[^\r\n<]+).*?<TEXT>(?<text>.*?)</TEXT>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex Hidden = new(@"<(?<name>script|style|ix:header)\b[^>]*>.*?</\k<name>\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex Tag = new("<[^>]*>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    static readonly Regex Word = new("[a-z]{2,}", RegexOptions.CultureInvariant);

    // The report's main document off its submission, none where the first document is no quarterly or annual report.
    public static string? MainDocument(string submission) =>
        Document.Match(submission) is { Success: true } first && Forms.Contains(first.Groups["type"].Value.Trim().ToUpperInvariant(), StringComparer.Ordinal) ? first.Groups["text"].Value : null;

    // How many times each word of a document stands in it: its scripts, its styles and its inline figures' hidden header left
    // out, its tags read as spaces, its letters alone in lower case.
    public static IReadOnlyDictionary<string, int> CountsOf(string document)
    {
        var text = WebUtility.HtmlDecode(Tag.Replace(Hidden.Replace(document, " "), " ")).ToLowerInvariant();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (Match word in Word.Matches(text))
        {
            counts[word.Value] = counts.GetValueOrDefault(word.Value) + 1;
        }

        return counts;
    }

    // One minus the cosine similarity of two counts, none where either holds no word.
    public static double? ChangeOf(IReadOnlyDictionary<string, int> now, IReadOnlyDictionary<string, int> before)
    {
        static double Squares(IReadOnlyDictionary<string, int> counts) => counts.Values.Sum(count => 1.0 * count * count);

        var lengths = Math.Sqrt(Squares(now) * Squares(before));

        if (lengths == 0)
        {
            return null;
        }

        var shared = now.Sum(pair => before.TryGetValue(pair.Key, out var count) ? 1.0 * pair.Value * count : 0);

        return Math.Clamp(1 - (shared / lengths), 0, 1);
    }

    // The report of the same quarter a year before a filing: the filer's last of the same form filed before it whose period
    // ended within the days apart of a year before; none where it filed none.
    public static TextFiling? YearBefore(TextFiling filing, IEnumerable<TextFiling> filings) =>
        filings
            .Where(one => one.Cik == filing.Cik && one.Form == filing.Form && one.Filed < filing.Filed
                && Math.Abs(one.Reported.DayNumber - filing.Reported.AddYears(-1).DayNumber) <= DaysApart)
            .OrderByDescending(one => one.Filed)
            .ThenBy(one => one.Accession, StringComparer.Ordinal)
            .FirstOrDefault();

    // A member's reading on a session: the figure of its newest report filed before the session, none before its first.
    public static double? On(IReadOnlyList<(DateOnly Filed, double Change)> changes, DateOnly session)
    {
        double? newest = null;

        foreach (var (filed, change) in changes)
        {
            if (filed >= session)
            {
                break;
            }

            newest = change;
        }

        return newest;
    }
}
