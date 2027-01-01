using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// A page's own sentences as its reader reads them, one block at a time, each with where it stands in the page's markup, so the
// piece saying an explanation once and the sweep's check of a repeated one read the same sentences.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public static partial class PageSentences
{
    // A sentence of a page: its words as they are read, the block it stands in and its place there, and for each character of it
    // where that character stands in the markup; its end is past the full stop.
    public sealed record Read(string Text, int Block, int Place, IReadOnlyList<int> At, int End, bool Followed)
    {
        public int Start => At[0];
    }

    public static IEnumerable<Read> Of(string markup)
    {
        var text = new StringBuilder();
        var at = new List<int>();
        string? skipping = null;
        var deep = 0;
        var from = 0;
        var block = 0;

        foreach (Match tag in Tag().Matches(markup))
        {
            if (skipping is null)
            {
                Take(markup, from, tag.Index, text, at);
            }

            from = tag.Index + tag.Length;

            var name = tag.Groups["name"].Value.ToLowerInvariant();
            var closes = tag.Groups["closes"].Length > 0;
            var whole = tag.ValueSpan.EndsWith("/>", StringComparison.Ordinal) || Childless().IsMatch(name);

            if (name.Length == 0)
            {
                continue;
            }

            if (skipping is not null)
            {
                deep += name != skipping || whole ? 0 : closes ? -1 : 1;
                skipping = deep == 0 ? null : skipping;

                continue;
            }

            if (!closes && !whole && (NoSentence().IsMatch(name) || Others().IsMatch(tag.Value)))
            {
                skipping = name;
                deep = 1;

                continue;
            }

            if (Block().IsMatch(name) && text.Length > 0)
            {
                foreach (var read in Parted(text.ToString(), at, block))
                {
                    yield return read;
                }

                text.Clear();
                at = [];
                block++;
            }
        }

        if (skipping is null)
        {
            Take(markup, from, markup.Length, text, at);
        }

        foreach (var read in Parted(text.ToString(), at, block))
        {
            yield return read;
        }
    }

    // The text between two tags as it is read, each run of spaces as one, with where each character stands.
    static void Take(string markup, int from, int to, StringBuilder text, List<int> at)
    {
        // Two elements of one line stand apart as they are drawn, so a sentence one ends is not run into the next one's first word.
        if (from < to && char.IsAsciiLetterUpper(markup[from]) && text.Length > 0 && text[^1] == '.')
        {
            text.Append(' ');
            at.Add(from);
        }

        for (var next = from; next < to; next++)
        {
            var read = markup[next].ToString();
            var stands = next;

            if (markup[next] == '&' && markup.IndexOf(';', next, Math.Min(to - next, 10)) is var ends and > 0)
            {
                read = WebUtility.HtmlDecode(markup[next..(ends + 1)]);
                next = ends;
            }

            foreach (var one in read)
            {
                if (char.IsWhiteSpace(one) && (text.Length == 0 || text[^1] == ' '))
                {
                    continue;
                }

                text.Append(char.IsWhiteSpace(one) ? ' ' : one);
                at.Add(stands);
            }
        }
    }

    // A block's words to each full stop that ends them, one followed by a space or the block's end: a point inside a figure ends
    // none, nor does a word's own, a company's, a person's or an initial's. A question and an exclamation open the next.
    static IEnumerable<Read> Parted(string block, List<int> at, int number)
    {
        var (opens, place) = (0, 0);

        for (var next = 0; next < block.Length; next++)
        {
            if (block[next] is '!' or '?' || (next == opens && block[next] is ' ' or '.'))
            {
                opens = next + 1;
            }
            else if (block[next] == '.' && (next + 1 == block.Length || block[next + 1] == ' ') && !Shortened().IsMatch(block.AsSpan(Math.Max(opens, next - 5), Math.Min(next - opens, 5))))
            {
                yield return new Read(block[opens..(next + 1)], number, place++, at.GetRange(opens, next + 1 - opens), at[next] + 1, block.AsSpan(next + 1).Trim().Length > 0);

                opens = next + 1;
            }
        }
    }

    [GeneratedRegex("<(?<closes>/?)(?<name>[a-zA-Z][a-zA-Z0-9-]*)\\b[^>]*>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    // An element whose words are no sentence of the page's: a script, a style, a heading of a column, a label, a menu's choice, the
    // words a fold's summary or a button says, and a drawing's own description, which is not drawn.
    [GeneratedRegex("^(?:script|style|textarea|th|label|option|select|summary|button|title|desc)$", RegexOptions.CultureInvariant)]
    private static partial Regex NoSentence();

    // Words someone else wrote: a filer's or a provider's, a quote of a page, a report's written section and a model's headline.
    // A hover's words, and the few words that open one, are the explanation its list says once. What the watch list says of one stock
    // is that stock's own answer, which another stock's row may share.
    [GeneratedRegex("\\s(?:" + ReaderText.AsFiled + "|" + ReaderText.AsQuoted + "|" + Explained.AtMark + "|" + WatchWords.OfStock + ")(?=[\\s=/>])|\\bclass=\"[^\"]*\\bwritten-section\\b|\\bdata-written=\"model\"|\\brole=\"tooltip\"", RegexOptions.CultureInvariant)]
    private static partial Regex Others();

    [GeneratedRegex("^(?:p|li|ul|ol|dl|tr|td|table|thead|tbody|section|article|aside|header|footer|nav|figure|figcaption|blockquote|details|h[1-6]|dt|dd|div|br|svg|text)$", RegexOptions.CultureInvariant)]
    private static partial Regex Block();

    [GeneratedRegex("^(?:br|hr|img|input|col|wbr|meta|link|source)$", RegexOptions.CultureInvariant)]
    private static partial Regex Childless();

    // A word the point after it belongs to: a company's, a person's, or an initial.
    [GeneratedRegex("(?:^|[^A-Za-z])(?:Inc|INC|Corp|CORP|Cos?|CO|Ltd|LTD|Pte|Jr|JR|Sr|SR|Sec|Bros|[A-Z])$", RegexOptions.CultureInvariant)]
    private static partial Regex Shortened();
}
