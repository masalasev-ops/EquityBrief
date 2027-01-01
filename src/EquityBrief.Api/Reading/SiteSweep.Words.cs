using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Every page saying one thing one way: a strategy by its one name, none of the build's own words, a date as 11 Dec 2026, a time of day in New York and marked so, a
// price with its dollar sign, a figure's unit as its sign, a chance of luck as one in so many, and a heading no longer than its
// limit. Read over what a page sends and never over what someone else wrote.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
// see: Every date and price on a page reads in one form, put there as the page is sent
// see: Every chance is drawn as about 1 in N beside the odds it needs
// see: The sweep holds every page to readable wording, each check with a stated limit
public static partial class SiteSweep
{
    // What a page draws otherwise than every other page says it, each under the kind it is found as.
    public static IEnumerable<(string Kind, string Words)> WordsApart(string html)
    {
        var (texts, apart, unsigned) = PageWords.ReadOf(html);

        foreach (var one in apart.DistinctBy(one => (one.Of, one.Was)))
        {
            yield return (KindOf(one.Of), $"it draws \"{Shortened(one.Was)}\", which every other page says as \"{Shortened(one.Said)}\"");
        }

        foreach (var words in OldNames(html, texts))
        {
            yield return (SiteSweepResult.Names, words);
        }

        foreach (Match label in UnitLabelled().Matches(html))
        {
            yield return (SiteSweepResult.Prices, $"it draws \"{Shortened(WebUtility.HtmlDecode(label.Groups["said"].Value).Trim())}\" beside a box, a unit written out");
        }

        foreach (var text in texts.Select(text => text.Trim()).Distinct(StringComparer.Ordinal))
        {
            if (Core.StoredWords.StoredForm(text) is { Success: true } stored && !apart.Any(one => one.Of == PageWords.Of.Date && one.Was == text))
            {
                yield return (SiteSweepResult.Dates, $"it draws \"{Around(text, stored)}\", a date as the store holds it or a time that is not New York's");
            }

            if (UnitWritten().Match(text) is { Success: true } unit && !apart.Any(one => one.Of == PageWords.Of.Price && one.Was == text))
            {
                yield return (SiteSweepResult.Prices, $"it draws \"{Around(text, unit)}\", a figure with its unit written out");
            }

            if (CodeWords.Left(text) is { } left && !apart.Any(one => one.Of == PageWords.Of.Word && one.Was == text))
            {
                yield return (SiteSweepResult.Words, $"it draws \"{left}\" in \"{Shortened(text)}\", a word of the build's a reader is given none of");
            }

            if (BareRisk().Match(text) is { Success: true } risks)
            {
                yield return (SiteSweepResult.Words, $"it draws \"{Around(text, risks)}\", a result in R, which every page says as dollars for each $1 risked");
            }

            if (RecordQuoted().Match(text) is { Success: true } quoted)
            {
                yield return (SiteSweepResult.Words, $"it draws \"{Around(text, quoted)}\", the build's own record quoted by its heading");
            }

            if (RawChance().Match(text) is { Success: true } chance)
            {
                yield return (SiteSweepResult.Chances, $"it draws \"{Around(text, chance)}\", a chance as a figure, which every page says as about 1 in so many beside the odds it needs");
            }
        }

        // An element holding a price in its own attribute and drawing that price with no sign, whatever the words about it.
        foreach (var bare in BarePrice().Matches(html).Select(found => found.Groups["of"].Value + " of " + found.Groups["n"].Value).Distinct(StringComparer.Ordinal))
        {
            yield return (SiteSweepResult.Prices, $"it draws the {bare} with no dollar sign");
        }

        // A figure no words the step knows say is a price, drawn elsewhere on the page as one: a sentence written since those words were listed.
        foreach (var (figure, about) in unsigned.Distinct())
        {
            yield return (SiteSweepResult.Prices, $"it draws \"{about}\", and the same figure elsewhere as ${figure}");
        }

        var (columns, pages) = Headings.Past(html);

        foreach (var column in columns.Distinct(StringComparer.Ordinal))
        {
            yield return (SiteSweepResult.Headings, $"it heads a column \"{Shortened(column)}\", past {Headings.Column} characters");
        }

        foreach (var heading in pages.Distinct(StringComparer.Ordinal))
        {
            yield return (SiteSweepResult.Headings, $"it draws the heading \"{Shortened(heading)}\", past {Headings.Page} characters");
        }

        // see: A repeated explanation is said once and a grouped row opens to every row it holds
        foreach (var (words, rows) in RepeatedRows.Past(html).DistinctBy(one => one.Words))
        {
            yield return (SiteSweepResult.Repeats, $"its table draws {rows} rows reading \"{Shortened(words)}\", where from {RepeatedRows.Rows} a group with its count holds them once");
        }

        foreach (var (sentence, times) in RepeatedSentences.Past(html))
        {
            yield return (SiteSweepResult.Said, $"it says \"{Shortened(sentence)}\" {times} times, where its list says it once with the same words behind a hover at each card");
        }
    }

    static string KindOf(PageWords.Of of) => of switch
    {
        PageWords.Of.Name => SiteSweepResult.Names,
        PageWords.Of.Word => SiteSweepResult.Words,
        PageWords.Of.Date => SiteSweepResult.Dates,
        _ => SiteSweepResult.Prices,
    };

    // A figure with its unit written after it.
    [GeneratedRegex(@"\d(?: (?:million|billion|thousand))? (?:dollars|per cent|percent)\b", RegexOptions.CultureInvariant)]
    private static partial Regex UnitWritten();

    // A result counted in risks by its letter: "+0.10 R". A resistance a chart labels "3 R" carries no sign.
    [GeneratedRegex(@"[+\-−]\d+(?:\.\d+)? ?R\b", RegexOptions.CultureInvariant)]
    private static partial Regex BareRisk();

    // Where a revision's reason came from as its stored row says it: a decision or an entry by its heading, or a month's approval.
    [GeneratedRegex("\\bthe (?:decision|entry) \"|\\brun's approval of \"", RegexOptions.CultureInvariant)]
    private static partial Regex RecordQuoted();

    // A form's label naming the unit of the figure typed in beside it: "Risk a trade, per cent". A filer's own words and a
    // reading's definition end on a unit too, and label no figure.
    [GeneratedRegex("<label\\b[^>]*>\\s*(?:<span\\b[^>]*>\\s*)?(?<said>[^<]*\\b(?:dollars|per cent|percent)\\s*:?)\\s*<", RegexOptions.CultureInvariant)]
    private static partial Regex UnitLabelled();

    // A p-value by its name or its letter, a chance or a level said as a share of one, and what either is read against. A result in
    // points, one month's set against another's, or a count of passes beside the word luck is none of these.
    [GeneratedRegex(@"\badjusted p\b|\bp-values?\b|(?<![\w'’-])(?-i:p)(?: of| =|:)? 0?\.\d|\b(?:chance|luck|sign-flip|probability)\b[^.;$%]{0,40}?(?<![\d$+−-])0?\.\d{2,}(?![\d%]| (?:points|passes)\b)|\b(?:level|bar)(?: of)? 0?\.0\d+|(?<!\bpoints a month )\bagainst (?:the )?0?\.0\d+(?! points\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RawChance();

    [GeneratedRegex("<(?:td|dd|span|b|text)\\b[^>]*\\sdata-(?<of>price|close|buy|stop|target|exit|filled|estimate|actual|eps)=\"[+-]?\\d[^\"]*\"[^>]*>\\s*(?<n>[+-]?\\d[\\d,]*\\.\\d\\d)\\s*<", RegexOptions.CultureInvariant)]
    private static partial Regex BarePrice();
}
