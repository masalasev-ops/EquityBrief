using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A page's last step before it is sent: the text between its tags, its heading, what a word or a picture says when it is pointed at
// or read aloud and the label a phone draws beside a cell, put into the one set of words every page speaks. What a page composes
// and what a writer stored pass through it alike, so no page can draw a stored word the others do not. A script, a style and every
// other attribute stand as they are, and so do the words someone else wrote: what a filer or a provider wrote, a report's written
// sections and the headline a model wrote.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
public static partial class PageWords
{
    // The words every page speaks, in the order they are put.
    static readonly Func<string, string>[] Put = [StrategyNames.Read];

    public static string Sent(string markup) => Walked(markup, Said);

    // Each text of a page's the words would change, with what they say in its place: none over a page as it is sent.
    public static IReadOnlyList<(string Was, string Said)> Unsaid(string markup)
    {
        var apart = new List<(string Was, string Said)>();

        Walked(markup, text =>
        {
            if (Said(text) is var said && said != text)
            {
                apart.Add((text.Trim(), said.Trim()));
            }

            return text;
        });

        return apart;
    }

    // Each text a page draws, less what someone else wrote.
    public static IReadOnlyList<string> TextsOf(string markup)
    {
        var texts = new List<string>();

        Walked(markup, text =>
        {
            texts.Add(text);

            return text;
        });

        return texts;
    }

    // Words outside any markup, as a page would send them.
    public static string Said(string text) => Put.Aggregate(text, (read, put) => put(read));

    static string Walked(string markup, Func<string, string> read)
    {
        var sent = new StringBuilder(markup.Length + 256);
        var from = 0;
        string? kept = null;
        var depth = 0;

        foreach (Match tag in Tag().Matches(markup))
        {
            var name = tag.Groups["name"].ValueSpan;
            var closes = tag.Groups["closes"].Length > 0;

            sent.Append(kept is null ? Encoded(markup[from..tag.Index], read) : markup.AsSpan(from, tag.Index - from));
            from = tag.Index + tag.Length;

            if (kept is not null)
            {
                sent.Append(tag.ValueSpan);

                if (name.Equals(kept, StringComparison.OrdinalIgnoreCase) && !tag.ValueSpan.EndsWith("/>", StringComparison.Ordinal))
                {
                    depth += closes ? -1 : 1;
                    kept = depth == 0 ? null : kept;
                }
            }
            else if (closes)
            {
                sent.Append(tag.ValueSpan);
            }
            else if (AsWritten(tag.Value, name) && !Empty(tag.ValueSpan, name))
            {
                kept = name.ToString();
                depth = 1;
                sent.Append(tag.ValueSpan);
            }
            else
            {
                sent.Append(Spoken().Replace(tag.Value, said => said.Groups["opens"].Value + Encoded(said.Groups["said"].Value, read) + "\""));
            }
        }

        return sent.Append(kept is null ? Encoded(markup[from..], read) : markup[from..]).ToString();
    }

    // Whether an element's own text stands as it was written.
    static bool AsWritten(string tag, ReadOnlySpan<char> name) =>
        name.Equals("script", StringComparison.OrdinalIgnoreCase)
        || name.Equals("style", StringComparison.OrdinalIgnoreCase)
        || name.Equals("textarea", StringComparison.OrdinalIgnoreCase)
        || WrittenByOthers().IsMatch(tag);

    static bool Empty(ReadOnlySpan<char> tag, ReadOnlySpan<char> name) =>
        tag.EndsWith("/>", StringComparison.Ordinal)
        || name.Equals("input", StringComparison.OrdinalIgnoreCase)
        || name.Equals("img", StringComparison.OrdinalIgnoreCase)
        || name.Equals("br", StringComparison.OrdinalIgnoreCase);

    // The words put over the text as a reader reads it, its entities decoded, and written back as it stood where nothing changed.
    static string Encoded(string text, Func<string, string> read)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        var words = text.Contains('&', StringComparison.Ordinal) ? WebUtility.HtmlDecode(text) : text;
        var said = read(words);

        return said == words ? text : WebUtility.HtmlEncode(said);
    }

    [GeneratedRegex("<(?<closes>/?)(?<name>[a-zA-Z][a-zA-Z0-9-]*)\\b[^>]*>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    // A name a filer or a provider wrote; what a page drew, quoted; a report's written section; the headline a model wrote.
    [GeneratedRegex("\\s(?:" + ReaderText.AsFiled + "|" + ReaderText.AsQuoted + ")(?=[\\s=/>])|\\bclass=\"[^\"]*\\bwritten-section\\b|\\blead-line\\b[^>]*\\bdata-written=\"model\"|\\bdata-written=\"model\"[^>]*\\blead-line\\b", RegexOptions.CultureInvariant)]
    private static partial Regex WrittenByOthers();

    // A page's own heading, which the shell draws in its bar, and what a phone draws beside a cell are spoken as a hover is.
    [GeneratedRegex("(?<opens>\\s(?:title|aria-label|placeholder|alt|data-title|data-h|data-label)=\")(?<said>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Spoken();
}
