using System.Net;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// How long a page's headings run. A table's column is headed by a few words, whose whole wording its meaning opens; a page's or a
// card's heading says one thing, and what it goes on to say stands on the line beneath it.
// see: The sweep holds every page to readable wording, each check with a stated limit
public static partial class Headings
{
    // The most characters a table's column heading runs to.
    public const int Column = 30;

    // The most characters a page's heading runs to, one a model wrote left out.
    public const int Page = 80;

    // Where a heading is parted: at the end of a sentence or after a colon, failing those between two of its parts, and failing
    // those before the words saying where or when, which open the line beneath it.
    static readonly string[][] Parts = [[". ", ": "], [", and ", "; ", " · ", ", "], [OnThe]];

    const string OnThe = " on the ";

    // A page with each heading past its limit parted, its first part left as the heading and the rest on the line beneath. A word
    // the heading marks after its text, as a rule's "(retired)", stays in the heading, and so does the company's name it opens on,
    // whose letters count with its own. A heading someone else wrote stands as they wrote it, and so does one with nowhere to part.
    public static string Parted(string markup) => Heading().Replace(markup, heading =>
    {
        var name = WebUtility.HtmlDecode(Tags().Replace(heading.Groups["name"].Value, string.Empty));
        var text = WebUtility.HtmlDecode(heading.Groups["text"].Value);
        var marked = heading.Groups["marked"].Value.Trim();
        var mark = marked.Length == 0 ? string.Empty : " " + WebUtility.HtmlDecode(Tags().Replace(marked, string.Empty));

        if (((name + text).Trim() + mark).Length <= Page || ByOthers().IsMatch(heading.Groups["opens"].Value) || PartedAt(text, Page - mark.Length - name.Length) is not { } at)
        {
            return heading.Value;
        }

        var rest = text[(at.Place + (at.Part == OnThe ? 0 : at.Part.Length))..].Trim();
        var more = string.Concat(rest[..1].ToUpperInvariant(), rest.AsSpan(1));

        return heading.Groups["opens"].Value + heading.Groups["name"].Value + WebUtility.HtmlEncode(text[..at.Place]) + (marked.Length == 0 ? string.Empty : " " + marked) + heading.Groups["shuts"].Value
            + "<span class=\"head-more\">" + WebUtility.HtmlEncode(more) + "</span>";
    });

    static (int Place, string Part)? PartedAt(string text, int within)
    {
        foreach (var parts in Parts)
        {
            var last = parts
                .Select(part => (Place: text.LastIndexOf(part, Math.Clamp(within + part.Length - 1, 0, text.Length - 1), StringComparison.Ordinal), Part: part))
                .MaxBy(found => found.Place);

            if (last.Place > 0)
            {
                return last;
            }
        }

        return null;
    }

    // The column headings and the page headings of a page as its reader reads it that run past their limits, each as it is drawn.
    // A heading's meaning is no part of it, and the company's name its own sentence opens on is.
    public static (IReadOnlyList<string> Columns, IReadOnlyList<string> Pages) Past(string markup)
    {
        markup = Named().Replace(markup, "$1");

        static string Said(string inner) => Spaces().Replace(WebUtility.HtmlDecode(Tags().Replace(Meaning().Replace(inner, string.Empty), string.Empty)), " ").Trim();

        return (
            [
                .. Cell().Matches(markup)
                    .Where(cell => !ByOthers().IsMatch(cell.Groups["opens"].Value))
                    .Select(cell => Said(cell.Groups["inner"].Value))
                    .Where(said => said.Length > Column),
            ],
            [
                .. Any().Matches(markup)
                    .Where(heading => !ByOthers().IsMatch(heading.Groups["opens"].Value) && !ByOthers().IsMatch(heading.Groups["inner"].Value))
                    .Select(heading => Said(heading.Groups["inner"].Value))
                    .Where(said => said.Length > Page),
            ]);
    }

    const string OpensNamed = "<span class=\"" + CompanyName.InAHeading + "\"" + ReaderText.AsFiledMark + ">";

    [GeneratedRegex("(?<opens><h(?<level>[1-4])\\b[^>]*>)(?:(?<name>" + OpensNamed + "[^<]*</span>)(?<text>[^<]+)|(?<text>[^<]{41,}))(?<marked>(?:\\s*<(?<mark>b|i|em|strong)>[^<]*</\\k<mark>>)?)(?<shuts></h\\k<level>>)", RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    [GeneratedRegex(OpensNamed + "([^<]*)</span>", RegexOptions.CultureInvariant)]
    private static partial Regex Named();

    [GeneratedRegex("(?<opens><h(?<level>[1-4])\\b[^>]*>)(?<inner>.*?)</h\\k<level>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Any();

    [GeneratedRegex("(?<opens><th\\b[^>]*>)(?<inner>.*?)</th>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Cell();

    // What a heading's meaning stands in, whose figures may be marked within it.
    [GeneratedRegex("<span\\b[^>]*\\brole=\"tooltip\"[^>]*>(?:[^<]|<(?<inner>span)\\b[^>]*>[^<]*</span>)*</span>", RegexOptions.CultureInvariant)]
    private static partial Regex Meaning();

    [GeneratedRegex("\\s(?:" + ReaderText.AsFiled + "|" + ReaderText.AsQuoted + ")(?=[\\s=/>])|\\bdata-written=\"model\"", RegexOptions.CultureInvariant)]
    private static partial Regex ByOthers();

    [GeneratedRegex("<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
