using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// The parts of a page its reader has not opened, left out of it as it opens and sent one at a time when each is: a plan of Plans, a
// night of the picker's, a family of the Ledger's, a row of Run's, a tab of a stock's page. The page is drawn whole and kept whole,
// and a part is cut out of that one drawing, so a part opened is word for word what the page drew there and one reading of the store
// makes both. A part drawn open, and one holding the row the address names, stands in the page.
// see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
public static partial class OpenedParts
{
    // What marks an element whose inside is sent when it is opened, with the name the page knows it by.
    public const string Mark = "data-sent";

    // The address an element left empty asks for its inside at, and the places inside it a link of the page goes to.
    public const string From = "data-sent-from";

    public const string Holds = "data-sent-holds";

    // The key of a page's own address that asks for one of its parts.
    public const string Key = "opens";

    // The most a page may weigh and say as it opens.
    public const int Kilobytes = 600;

    public const int Words = 20_000;

    // The keys of an address naming a row of the page, which stands in the page whatever part holds it.
    static readonly string[] NamesARow = ["reason", "trade", "at", "change"];

    // The mark a drawing puts on such an element.
    public static string On(string name) => $" {Mark}=\"{App.Cards.Escaped(name)}\"";

    // A page sent whole, the marks of its parts taken off, since nothing it is sent to asks for one.
    public static string Unmarked(string page) => page.Contains(Mark + "=\"", StringComparison.Ordinal) ? Marks().Replace(page, string.Empty) : page;

    // A page as it opens: every part left empty with the address it is sent from.
    public static string AsItOpens(string page, string path, string? query)
    {
        if (!page.Contains(Mark + "=\"", StringComparison.Ordinal))
        {
            return page;
        }

        var asked = Without(query);
        var linked = Places().Matches(page).Select(place => WebUtility.HtmlDecode(place.Groups["id"].Value)).ToHashSet(StringComparer.Ordinal);
        string[] named = [.. Pairs(asked).Where(pair => NamesARow.Contains(pair.Key, StringComparer.Ordinal)).Select(pair => "=\"" + App.Cards.Escaped(Uri.UnescapeDataString(pair.Value.Replace('+', ' '))) + "\"")];

        return Cut(page, path + (asked.Length > 0 ? asked + "&" : "?") + Key + "=", linked, named);
    }

    static string Cut(string page, string asks, IReadOnlySet<string> linked, IReadOnlyList<string> named)
    {
        var opens = new StringBuilder(page.Length);
        var from = 0;

        foreach (var (name, tag, inside) in Outermost(page))
        {
            var held = page[inside];

            // The row the address names stands in the page, a part inside this one that does not hold it left out as any other.
            if (named.Any(row => held.Contains(row, StringComparison.Ordinal)))
            {
                opens.Append(page, from, inside.Start.Value - from).Append(Cut(held, asks, linked, named));
                from = inside.End.Value;

                continue;
            }

            string[] places = linked.Count == 0 ? [] : [.. Ids().Matches(held).Select(id => WebUtility.HtmlDecode(id.Groups["id"].Value)).Where(linked.Contains).Distinct(StringComparer.Ordinal)];

            opens.Append(page, from, tag.End.Value - 1 - from);
            opens.Append(places.Length == 0 ? string.Empty : $" {Holds}=\"{App.Cards.Escaped(string.Join(" ", places))}\"");
            opens.Append($" {From}=\"{App.Cards.Escaped(asks + Uri.EscapeDataString(name))}\">");
            from = inside.End.Value;
        }

        return opens.Append(page, from, page.Length - from).ToString();
    }

    // What one part of a page holds, a part standing inside it left empty in its turn; none where the page holds no such part.
    public static string? Of(string page, string name, string path, string? query)
    {
        foreach (var (held, _, inside) in Outermost(page))
        {
            if (held == name)
            {
                return AsItOpens(page[inside], path, query);
            }

            if (Of(page[inside], name, path, query) is { } within)
            {
                return within;
            }
        }

        return null;
    }

    // A page as it opens with each part put back where it stands, as a reader who opened every one holds it. A part that opens on
    // itself is left out still, since it has no end.
    public static Task<string> WholeAsync(string page, Func<string, Task<string>> ask) => WholeAsync(page, ask, []);

    static async Task<string> WholeAsync(string page, Func<string, Task<string>> ask, IReadOnlyList<string> inside)
    {
        var whole = new StringBuilder();
        var from = 0;

        foreach (Match left in Left().Matches(page))
        {
            var at = WebUtility.HtmlDecode(left.Groups["from"].Value);

            if (inside.Contains(at, StringComparer.Ordinal))
            {
                continue;
            }

            whole.Append(page, from, left.Groups["put"].Index - from).Append('>');
            whole.Append(await WholeAsync(await ask(at), ask, [.. inside, at]));
            from = left.Index + left.Length;
        }

        return whole.Append(page, from, page.Length - from).ToString();
    }

    // An address's query with the key asking for a part taken out, a question mark before it, nothing where no key is left.
    public static string Without(string? query)
    {
        var kept = string.Join("&", Pairs(query).Where(pair => pair.Key != Key).Select(pair => pair.Whole));

        return kept.Length == 0 ? string.Empty : "?" + kept;
    }

    // What a page past its size or its count of words as it opens says of itself.
    public static IEnumerable<string> Past(string page)
    {
        var bytes = Encoding.UTF8.GetByteCount(page);
        var words = Spaces().Split(Tags().Replace(page, " ")).Count(word => word.Length > 0);

        if (bytes > Kilobytes * 1024)
        {
            yield return string.Create(CultureInfo.InvariantCulture, $"it opens at {bytes / 1024.0:N0} KB, past {Kilobytes}");
        }

        if (words > Words)
        {
            yield return string.Create(CultureInfo.InvariantCulture, $"it opens with {words:N0} words, past {Words:N0}");
        }
    }

    // What a page with its parts put back says of one that opens on itself.
    public static IEnumerable<string> Endless(string whole) =>
        Left().Matches(whole).Select(left => "a part of it opens on itself: " + WebUtility.HtmlDecode(left.Groups["from"].Value)).Distinct(StringComparer.Ordinal);

    static IEnumerable<(string Key, string Value, string Whole)> Pairs(string? query) =>
        (query ?? string.Empty).TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair => (pair.Split('=')[0], pair.Contains('=', StringComparison.Ordinal) ? pair[(pair.IndexOf('=', StringComparison.Ordinal) + 1)..] : string.Empty, pair));

    static IEnumerable<(string Name, Range Tag, Range Inside)> Outermost(string page)
    {
        var from = 0;

        while (Marked().Match(page, from) is { Success: true } open)
        {
            var at = open.Index + open.Length;
            var ends = Ends(page, open.Groups["element"].Value, at);

            yield return (WebUtility.HtmlDecode(open.Groups["name"].Value), open.Index..at, at..ends);
            from = ends;
        }
    }

    // Where an element opened just before a place closes.
    static int Ends(string page, string element, int at)
    {
        var depth = 1;
        var from = at;

        while (true)
        {
            var closes = page.IndexOf("</" + element + ">", from, StringComparison.Ordinal);

            if (closes < 0)
            {
                return page.Length;
            }

            for (var opens = page.IndexOf("<" + element, from, closes - from, StringComparison.Ordinal); opens >= 0; opens = page.IndexOf("<" + element, opens + 1, closes - opens - 1, StringComparison.Ordinal))
            {
                if (page[opens + element.Length + 1] is ' ' or '>')
                {
                    depth++;
                }
            }

            if (--depth == 0)
            {
                return closes;
            }

            from = closes + element.Length + 3;
        }
    }

    [GeneratedRegex("<(?<element>[a-z]+)\\b[^>]*\\s" + Mark + "=\"(?<name>[^\"]+)\"[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Marked();

    [GeneratedRegex(" " + Mark + "=\"[^\"]+\"", RegexOptions.CultureInvariant)]
    private static partial Regex Marks();

    [GeneratedRegex("<[a-z]+\\b[^>]*?(?<put>(?: " + Holds + "=\"[^\"]*\")? " + From + "=\"(?<from>[^\"]+)\">)", RegexOptions.CultureInvariant)]
    private static partial Regex Left();

    [GeneratedRegex("(?:href=\"#(?!/)|data-scroll=\")(?<id>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Places();

    [GeneratedRegex("\\sid=\"(?<id>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Ids();

    [GeneratedRegex("<(?:script|style)\\b.*?</(?:script|style)>|<[^>]+>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
