using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Every record box a page draws, on a pick's card, above a setup's cards on Home and beside a plan, held to its strategy's own page as
// the sweep drew that page: as many trades in each of its two periods, and the same lead in the same words.
// see: A card draws its rule's record through the one piece its rule's page reads
public static partial class SiteSweep
{
    public static bool DrawsRecord(string html) => html.Contains("<div class=\"setup-record\"", StringComparison.Ordinal);

    // The address the sweep draws a strategy's own page at on an index.
    public static string RulePageOf(string family, UniverseChoice index) => OnIndex(SinglePageApp.PaperRuleRoute + family, index);

    public static IEnumerable<string> RecordsAcross(Drawn page, IReadOnlyDictionary<string, Drawn> drawn)
    {
        foreach (var box in RecordBoxMark().Matches(page.Html).DistinctBy(match => match.Value, StringComparer.Ordinal))
        {
            var family = WebUtility.HtmlDecode(box.Groups["family"].Value);

            if (Universes.Offered.FirstOrDefault(one => one.Code == box.Groups["index"].Value) is not { } index
                || drawn.GetValueOrDefault(RulePageOf(family, index)) is not { Status: 200 } ruled)
            {
                continue;
            }

            var pages = RulesOwnYearsMark().Matches(ruled.Html).ToDictionary(line => line.Groups["side"].Value, line => WebUtility.HtmlDecode(line.Groups["said"].Value), StringComparer.Ordinal);

            foreach (var (period, side, years) in new[] { ("long", "never seen", "to 2018"), ("standing", "chosen on", "from 2019") })
            {
                var own = pages.GetValueOrDefault(side, string.Empty);
                var units = int.Parse(box.Groups[period].Value, CultureInfo.InvariantCulture);
                var said = Plain(box.Groups[period + "said"].Value);
                var stated = LeadingCount().Match(own) is { Success: true } count ? int.Parse(count.Value.Replace(",", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture) : 0;

                if (units != stated)
                {
                    yield return string.Create(CultureInfo.InvariantCulture, $"{MarkRenderer.FamilyName(family)}'s record on the {index.Name} counts {units:N0} {years} where its own page counts {stated:N0}");
                }
                else if (WithCosts().Match(said) is { Success: true } lead && !own.StartsWith(lead.Value, StringComparison.Ordinal))
                {
                    yield return $"{MarkRenderer.FamilyName(family)}'s record on the {index.Name} says \"{lead.Value}\" {years} where its own page says \"{own}\"";
                }
            }
        }
    }

    [GeneratedRegex("<div class=\"setup-record\" data-record=\"[a-z]+\" data-family=\"(?<family>[^\"]*)\" data-index=\"(?<index>[^\"]*)\" data-periods><span class=\"rec-h\">[^<]*</span><div class=\"rec-periods\"><div class=\"rec-period\" data-period=\"long\" data-units=\"(?<long>\\d+)\"><span class=\"rec-ph\">[^<]*</span><span>(?<longsaid>.*?)</span></div><div class=\"rec-period\" data-period=\"standing\" data-units=\"(?<standing>\\d+)\"><span class=\"rec-ph\">[^<]*</span><span>(?<standingsaid>.*?)</span></div>", RegexOptions.Singleline)]
    private static partial Regex RecordBoxMark();

    public static bool SaysNoRecord(string html) => html.Contains("No record yet", StringComparison.Ordinal);

    // A strategy a page says has no record yet and draws the record of, each by the strategy its place on the page is marked with. A
    // record short of the trades it needs is no record beside such words.
    // see: A card draws its rule's record through the one piece its rule's page reads
    public static IEnumerable<string> NoRecordBesideOne(string html)
    {
        var families = FamilyAtMark().Matches(html);

        string? FamilyAt(int at) => families.LastOrDefault(family => family.Index < at)?.Groups["family"].Value;

        var drawn = RecordDrawnMark().Matches(html)
            .Select(record => record.Groups["own"] is { Success: true } own ? own.Value : FamilyAt(record.Index))
            .ToHashSet(StringComparer.Ordinal);

        return NoRecordMark().Matches(html)
            .Select(said => FamilyAt(said.Index))
            .Distinct(StringComparer.Ordinal)
            .Where(family => family is not null && drawn.Contains(family))
            .Select(family => $"{MarkRenderer.FamilyName(WebUtility.HtmlDecode(family!))} is said to have no record yet beside its record");
    }

    [GeneratedRegex(" data-(?:family|setup)=\"(?<family>[^\"]+)\"")]
    private static partial Regex FamilyAtMark();

    [GeneratedRegex("No record yet")]
    private static partial Regex NoRecordMark();

    [GeneratedRegex("<div class=\"setup-record\" data-record=\"(?:made|lost|same)\" data-family=\"(?<own>[^\"]*)\"|<section class=\"card-record\" data-trades=\"[1-9]|<span class=\"tile-record\" data-record=\"(?:made|lost|same)\"")]
    private static partial Regex RecordDrawnMark();

    [GeneratedRegex("<p data-long-years=\"(?<side>never seen|chosen on)\">[^<:]*: (?<said>[^<]*)</p>")]
    private static partial Regex RulesOwnYearsMark();

    [GeneratedRegex("^[\\d,]+")]
    private static partial Regex LeadingCount();

    // A period's sentence through the words its lead ends on, before what a book's says of a year.
    [GeneratedRegex("^.*?, after costs")]
    private static partial Regex WithCosts();
}
