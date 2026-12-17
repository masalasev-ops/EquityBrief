using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Every page saying one thing one way: a strategy by its one name, a date as 11 Dec 2026, a time of day in New York and marked so, a
// price with its dollar sign and a figure's unit as its sign. Read over what a page sends and never over what someone else wrote.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
// see: Every date and price on a page reads in one form, put there as the page is sent
public static partial class SiteSweep
{
    // What a page draws otherwise than every other page says it, each under the kind it is found as.
    public static IEnumerable<(string Kind, string Words)> WordsApart(string html)
    {
        var (texts, apart) = PageWords.ReadOf(html);

        foreach (var one in apart.DistinctBy(one => (one.Of, one.Was)))
        {
            yield return (KindOf(one.Of), $"it draws \"{Shortened(one.Was)}\", which every other page says as \"{Shortened(one.Said)}\"");
        }

        foreach (var words in OldNames(html, texts))
        {
            yield return (SiteSweepResult.Names, words);
        }

        foreach (var text in texts.Select(text => text.Trim()).Distinct(StringComparer.Ordinal))
        {
            if (StoredForm().Match(text) is { Success: true } stored && !apart.Any(one => one.Of == PageWords.Of.Date && one.Was == text))
            {
                yield return (SiteSweepResult.Dates, $"it draws \"{Around(text, stored)}\", a date as the store holds it or a time that is not New York's");
            }

            if (UnitWritten().Match(text) is { Success: true } unit && !apart.Any(one => one.Of == PageWords.Of.Price && one.Was == text))
            {
                yield return (SiteSweepResult.Prices, $"it draws \"{Around(text, unit)}\", a figure with its unit written out");
            }
        }

        // An element holding a price in its own attribute and drawing that price with no sign, whatever the words about it.
        foreach (var bare in BarePrice().Matches(html).Select(found => found.Groups["of"].Value + " of " + found.Groups["n"].Value).Distinct(StringComparer.Ordinal))
        {
            yield return (SiteSweepResult.Prices, $"it draws the {bare} with no dollar sign");
        }
    }

    static string KindOf(PageWords.Of of) => of switch
    {
        PageWords.Of.Name => SiteSweepResult.Names,
        PageWords.Of.Date => SiteSweepResult.Dates,
        _ => SiteSweepResult.Prices,
    };

    [GeneratedRegex(@"(?<![\w./-])(?:19|20)\d\d-(?:0[1-9]|1[0-2])(?:-(?:0[1-9]|[12]\d|3[01]))?(?![\w/-]|\.\w)|\bUTC\b|\b[AP]M ET\b|(?<![\d:.])(?:[01]\d|2[0-3]):[0-5]\d(?::[0-5]\d)?(?![\d:]| ?[ap]m\b)", RegexOptions.CultureInvariant)]
    private static partial Regex StoredForm();

    [GeneratedRegex(@"\d(?: (?:million|billion|thousand))? (?:dollars|per cent|percent)\b", RegexOptions.CultureInvariant)]
    private static partial Regex UnitWritten();

    [GeneratedRegex("<(?:td|dd|span|b|text)\\b[^>]*\\sdata-(?<of>price|close|buy|stop|target|exit|filled|estimate|actual|eps)=\"[+-]?\\d[^\"]*\"[^>]*>\\s*(?<n>[+-]?\\d[\\d,]*\\.\\d\\d)\\s*<", RegexOptions.CultureInvariant)]
    private static partial Regex BarePrice();
}
