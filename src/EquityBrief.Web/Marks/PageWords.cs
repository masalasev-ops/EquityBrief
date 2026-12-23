using System.Globalization;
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
// see: Every date and price on a page reads in one form, put there as the page is sent
// see: The build's own words are put into the reader's words from one list as a page is sent
public static partial class PageWords
{
    // What a text is put into the page's words for: a strategy's name, a word of the build's, a date or a time, a price or an amount.
    public enum Of
    {
        Name,
        Word,
        Date,
        Price,
    }

    // A text a page draws that its words would change, as it is drawn and as they say it.
    public sealed record Apart(Of Of, string Was, string Said);

    // The words every page speaks, in the order they are put: the names before the build's other words, which are read by the names
    // beside them, and a price last, by the words about it.
    static readonly (Of Of, Func<string, string> Put)[] Steps = [(Of.Name, StrategyNames.Read), (Of.Word, CodeWords.Read), (Of.Date, DateWords.Read)];

    // How much of a page's text before and after a figure says whether it is a price.
    const int Near = 90;

    // Its words are put first; its headings are then held to their length and its glossary read against the words as they stand.
    public static string Sent(string markup) => Meanings.Read(Explained.Once(Headings.Parted(Walked(markup, null, null))));

    // A price a page draws with no dollar sign which it draws with one elsewhere, and the words about it.
    public sealed record Bare(string Figure, string About);

    // A page as its reader reads it, less what someone else wrote: each text it draws, each the words would change, of which
    // a page as it is sent holds none, and each figure left with no sign that the page draws as a price elsewhere, which no words
    // the step knows say is one.
    public static (IReadOnlyList<string> Texts, IReadOnlyList<Apart> Apart, IReadOnlyList<Bare> Bare) ReadOf(string markup)
    {
        var apart = new List<Apart>();
        var texts = new List<string>();
        var left = new List<Bare>();
        var signed = MoneyWords.Signed(Walked(markup, apart, texts, left));

        return (texts, apart, [.. left.Where(one => signed.Contains(one.Figure))]);
    }

    // Words outside any markup, as a page would send them.
    public static string Said(string text) => MoneyWords.Read(Put(text));

    static string Put(string text) => Steps.Aggregate(text, (read, step) => step.Put(read));

    static void Judged(List<Apart> apart, string was, string said)
    {
        var read = was;

        foreach (var (of, put) in Steps)
        {
            var next = put(read);

            if (next != read)
            {
                apart.Add(new Apart(of, read.Trim(), next.Trim()));
            }

            read = next;
        }

        if (read != said)
        {
            apart.Add(new Apart(Of.Price, read.Trim(), said.Trim()));
        }
    }

    // A page's text between two of its tags, with the block it opens in and the place it holds in a table.
    sealed record Piece(string Raw, bool Read, int Block, string? Table, string? Column, string? Row)
    {
        public string Was { get; init; } = string.Empty;

        public string Words { get; set; } = string.Empty;
    }

    static string Walked(string markup, List<Apart>? apart, List<string>? texts, List<Bare>? left = null)
    {
        var pieces = new List<Piece>();
        var tables = new Stack<Columns>();
        var from = 0;
        string? kept = null;
        var depth = 0;
        var block = 0;

        // The label of the fact the walk stands in, which says what its figure is as a row's first cell does.
        string? term = null;
        var naming = false;

        void Text(string raw)
        {
            if (raw.Length == 0)
            {
                return;
            }

            var read = kept is null && !string.IsNullOrWhiteSpace(raw);
            var was = !read ? string.Empty : raw.Contains('&', StringComparison.Ordinal) ? WebUtility.HtmlDecode(raw) : raw;
            var words = Put(was);
            var place = tables.Count > 0 ? tables.Peek() : null;

            if (read)
            {
                place?.Says(words);
                term = naming ? term ?? words.Trim() : term;
            }

            pieces.Add(new Piece(raw, read, block, place?.Name, place?.Header, place?.RowHeader ?? (naming ? null : term)) { Was = was, Words = words });
        }

        string Attributes(string tag) => Spoken().Replace(tag, said =>
        {
            var raw = said.Groups["said"].Value;
            var words = raw.Contains('&', StringComparison.Ordinal) ? WebUtility.HtmlDecode(raw) : raw;
            var put = Said(words);

            texts?.Add(words);
            left?.AddRange(MoneyWords.Unsigned(put).Select(one => new Bare(one.Figure, one.About)));

            if (put == words)
            {
                return said.Value;
            }

            if (apart is not null)
            {
                Judged(apart, words, put);
            }

            return said.Groups["opens"].Value + WebUtility.HtmlEncode(put) + "\"";
        });

        foreach (Match tag in Tag().Matches(markup))
        {
            var name = tag.Groups["name"].ValueSpan;
            var closes = tag.Groups["closes"].Length > 0;

            Text(markup[from..tag.Index]);
            from = tag.Index + tag.Length;

            if (kept is not null)
            {
                pieces.Add(new Piece(tag.Value, false, block, null, null, null));

                if (name.Equals(kept, StringComparison.OrdinalIgnoreCase) && !tag.ValueSpan.EndsWith("/>", StringComparison.Ordinal))
                {
                    depth += closes ? -1 : 1;
                    kept = depth == 0 ? null : kept;
                }

                continue;
            }

            if (Opens().IsMatch(name))
            {
                block++;
            }

            if (name.Equals("dt", StringComparison.OrdinalIgnoreCase))
            {
                naming = !closes;
                term = closes ? term : null;
            }
            else if (closes && name.Equals("dd", StringComparison.OrdinalIgnoreCase))
            {
                term = null;
            }

            if (name.Equals("table", StringComparison.OrdinalIgnoreCase))
            {
                if (!closes)
                {
                    tables.Push(new Columns(ClassOf().Match(tag.Value).Groups["class"].Value));
                }
                else if (tables.Count > 0)
                {
                    tables.Pop();
                }
            }
            else if (tables.Count > 0)
            {
                tables.Peek().Meets(name, closes, tag.Value);
            }

            if (!closes && AsWritten(tag.Value, name) && !Empty(tag.ValueSpan, name))
            {
                kept = name.ToString();
                depth = 1;
                pieces.Add(new Piece(tag.Value, false, block, null, null, null));
            }
            else
            {
                pieces.Add(new Piece(closes ? tag.Value : Attributes(tag.Value), false, block, null, null, null));
            }
        }

        Text(markup[from..]);

        var sent = new StringBuilder(markup.Length + 256);

        for (var at = 0; at < pieces.Count; at++)
        {
            var piece = pieces[at];

            if (!piece.Read)
            {
                sent.Append(piece.Raw);
                continue;
            }

            if (MoneyWords.Holds(piece.Words))
            {
                var (before, after) = (Beside(pieces, at, -1), Beside(pieces, at, 1));

                piece.Words = MoneyWords.Read(piece.Words, before, after, piece.Table, piece.Column, piece.Row);
                left?.AddRange(MoneyWords.Unsigned(piece.Words, before, after, piece.Row, piece.Column).Select(one => new Bare(one.Figure, one.About)));
            }

            texts?.Add(piece.Was);

            if (piece.Words == piece.Was)
            {
                sent.Append(piece.Raw);
                continue;
            }

            if (apart is not null)
            {
                Judged(apart, piece.Was, piece.Words);
            }

            sent.Append(WebUtility.HtmlEncode(piece.Words));
        }

        return sent.ToString();
    }

    // What a text's own block says on one side of it, as the page reads: the words before it as they were put, and those after.
    static string Beside(List<Piece> pieces, int at, int step)
    {
        var words = string.Empty;

        for (var next = at + step; next >= 0 && next < pieces.Count && words.Length < Near; next += step)
        {
            if (pieces[next].Block != pieces[at].Block)
            {
                break;
            }

            if (pieces[next].Read)
            {
                words = step < 0 ? MoneyWords.Joined(pieces[next].Words, words) : MoneyWords.Joined(words, pieces[next].Words);
            }
        }

        return Spaces().Replace(words, " ");
    }

    // A table's columns by the first words of each header, and the row's first cell, as the walk meets them.
    sealed class Columns(string name)
    {
        readonly List<string?> heads = [];
        int column = -1;
        int span = 1;
        bool heading = true;
        bool inCell;
        bool rowHeads;
        string? first;

        public string Name { get; } = name;

        public string? Header => inCell && !heading && column >= 0 && column < heads.Count ? heads[column] : null;

        public string? RowHeader => inCell && !heading && column > 0 ? first : null;

        public void Meets(ReadOnlySpan<char> name, bool closes, string tag)
        {
            if (name.Equals("tr", StringComparison.OrdinalIgnoreCase))
            {
                heading = heading && !(closes && rowHeads);
                column = closes ? column : -1;
                span = 1;
                first = closes ? first : null;
            }
            else if (name.Equals("th", StringComparison.OrdinalIgnoreCase) || name.Equals("td", StringComparison.OrdinalIgnoreCase))
            {
                inCell = !closes;

                if (closes)
                {
                    return;
                }

                var head = name.Equals("th", StringComparison.OrdinalIgnoreCase);

                heading = heading && head;
                rowHeads |= head;
                column += span;
                span = SpanOf().Match(tag) is { Success: true } wide ? int.Parse(wide.Groups["n"].Value, CultureInfo.InvariantCulture) : 1;

                while (heading && heads.Count < column + span)
                {
                    heads.Add(null);
                }
            }
        }

        public void Says(string words)
        {
            if (!inCell)
            {
                return;
            }

            if (heading)
            {
                for (var covered = column; covered < column + span; covered++)
                {
                    heads[covered] ??= words.Trim();
                }
            }
            else if (column == 0)
            {
                first ??= words.Trim();
            }
        }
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

    [GeneratedRegex("<(?<closes>/?)(?<name>[a-zA-Z][a-zA-Z0-9-]*)\\b[^>]*>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    // An element a sentence does not run across.
    [GeneratedRegex("^(?:p|li|ul|ol|tr|td|th|table|section|article|details|summary|h[1-6]|dt|svg|text|div)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Opens();

    // A name a filer or a provider wrote; what a page drew, quoted; a report's written section; the headline a model wrote.
    [GeneratedRegex("\\s(?:" + ReaderText.AsFiled + "|" + ReaderText.AsQuoted + ")(?=[\\s=/>])|\\bclass=\"[^\"]*\\bwritten-section\\b|\\blead-line\\b[^>]*\\bdata-written=\"model\"|\\bdata-written=\"model\"[^>]*\\blead-line\\b", RegexOptions.CultureInvariant)]
    private static partial Regex WrittenByOthers();

    // A page's own heading, which the shell draws in its bar, and what a phone draws beside a cell are spoken as a hover is.
    [GeneratedRegex("(?<opens>\\s(?:title|aria-label|placeholder|alt|data-title|data-h|data-label)=\")(?<said>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Spoken();

    [GeneratedRegex("\\bclass=\"(?<class>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex ClassOf();

    [GeneratedRegex("\\bcolspan=\"(?<n>\\d+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex SpanOf();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
