using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// A sentence a page says again and again. An explanation is said once at the top of its list, its card holding the same words
// behind a hover, so a sentence drawn past the limit on one page is a finding. A label, a column's heading, a menu's choice and the
// words someone else wrote are no sentence of the page's; the sentence the hard rule asks of each pick's card stands once on each.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public static partial class RepeatedSentences
{
    // The fewest characters a sentence runs to for its repeats to count.
    public const int Length = 25;

    // How many times one sentence may stand on a page before it is a finding: fewer than this.
    public const int Times = 3;

    // How the sentence the hard rule asks each pick's card to say ends, in each of its wordings, the rule's record and the setups
    // like the pick alike; it stands once on each card, however many cards a page holds.
    public const string OnEachCard = "not this stock's chance.";

    // Each sentence a page draws past the limit, with how many times.
    public static IEnumerable<(string Sentence, int Times)> Past(string markup) =>
        Sentences(markup)
            .Where(sentence => !sentence.EndsWith(OnEachCard, StringComparison.Ordinal))
            .GroupBy(sentence => sentence, StringComparer.Ordinal)
            .Where(said => said.Count() >= Times)
            .Select(said => (said.Key, said.Count()));

    // The page's own sentences as its reader reads them, one block at a time.
    public static IEnumerable<string> Sentences(string markup)
    {
        foreach (var block in Blocks(markup))
        {
            foreach (var sentence in Sentence().Matches(block).Select(found => found.Value.Trim()))
            {
                if (sentence.Length >= Length)
                {
                    yield return sentence;
                }
            }
        }
    }

    static IEnumerable<string> Blocks(string markup)
    {
        var text = new StringBuilder();
        string? skipping = null;
        var deep = 0;
        var from = 0;

        foreach (Match tag in Tag().Matches(markup))
        {
            if (skipping is null)
            {
                text.Append(markup, from, tag.Index - from);
            }

            from = tag.Index + tag.Length;

            var name = tag.Groups["name"].Value.ToLowerInvariant();
            var closes = tag.Groups["closes"].Value.Length > 0;

            if (name.Length == 0)
            {
                continue;
            }

            if (skipping is not null)
            {
                deep += name != skipping || tag.Value.EndsWith("/>", StringComparison.Ordinal) ? 0 : closes ? -1 : 1;

                if (deep == 0)
                {
                    skipping = null;
                }

                continue;
            }

            if (!closes && (NoSentence().IsMatch(name) || Others().IsMatch(tag.Value)) && !tag.Value.EndsWith("/>", StringComparison.Ordinal) && name is not ("br" or "input" or "img"))
            {
                skipping = name;
                deep = 1;

                continue;
            }

            if (Block().IsMatch(name) && text.Length > 0)
            {
                yield return Spaces().Replace(WebUtility.HtmlDecode(text.ToString()), " ").Trim();
                text.Clear();
            }
        }

        if (skipping is null && from < markup.Length)
        {
            text.Append(markup, from, markup.Length - from);
        }

        if (text.Length > 0)
        {
            yield return Spaces().Replace(WebUtility.HtmlDecode(text.ToString()), " ").Trim();
        }
    }

    [GeneratedRegex("<(?<closes>/?)(?<name>[a-zA-Z][a-zA-Z0-9-]*)\\b[^>]*>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    // An element whose words are no sentence of the page's: a script, a style, a heading of a column, a label, a menu's choice and
    // the words a fold's summary or a button says.
    [GeneratedRegex("^(?:script|style|textarea|th|label|option|select|summary|button|title)$", RegexOptions.CultureInvariant)]
    private static partial Regex NoSentence();

    // Words someone else wrote: a filer's or a provider's, a quote of a page, a report's written section and a model's headline.
    // A hover's words are the same explanation the list says once, and are read only when asked for.
    [GeneratedRegex("\\sdata-as-(?:filed|quoted)(?=[\\s=/>])|\\bclass=\"[^\"]*\\bwritten-section\\b|\\bdata-written=\"model\"|\\brole=\"tooltip\"", RegexOptions.CultureInvariant)]
    private static partial Regex Others();

    [GeneratedRegex("^(?:p|li|ul|ol|tr|td|table|section|article|details|h[1-6]|dt|dd|div|br)$", RegexOptions.CultureInvariant)]
    private static partial Regex Block();

    // A sentence: words to a full stop that ends it, followed by a space or the block's end; a point inside a figure ends none.
    [GeneratedRegex("(?:[^.!?]|[.](?!\\s|$))+?[.](?=\\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex Sentence();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
