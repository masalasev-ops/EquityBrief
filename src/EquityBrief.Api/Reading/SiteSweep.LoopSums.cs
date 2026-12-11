using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Verdicts;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The Improvement loop's table beside a passed change's four checks held to the newest finished sums run's rows: each row's
// figure for the change and for today's rule as its stored line gives it.
// see: Each change the monthly run passed is walked as the per-rule test walks its variant, beside today's rule over the same test years
public static partial class SiteSweep
{
    // The assertions the loop's tables make on a page drawing any.
    public const int LoopSumsAssertions = 1;

    public static bool IsLoopSumsPage(string html) => html.Contains("data-loop-sums", StringComparison.Ordinal);

    public static IEnumerable<(string Kind, string Words)> LoopSumsFaults(string html, VerdictSumsView? stored)
    {
        foreach (Match table in LoopTableMark().Matches(html))
        {
            var key = WebUtility.HtmlDecode(table.Groups["key"].Value);
            var change = stored?.Of(key)?.Half(VerdictHalves.Recent);
            var today = stored?.Of(key + VerdictChangeKeys.TodaySuffix)?.Half(VerdictHalves.Recent);

            if (change is null)
            {
                continue;
            }

            foreach (Match row in LoopRowMark().Matches(table.Groups["table"].Value))
            {
                foreach (var (side, half) in new[] { ("change", change), ("today", today) })
                {
                    var figure = half?.State != VerdictHalves.Walked ? null : row.Groups["row"].Value switch
                    {
                        "beta" => half.Beta,
                        "after" => half.AfterBeta,
                        "sector" => half.SectorEdge,
                        "sharpe" => half.Sharpe,
                        "fall" => half.Fall,
                        _ => null,
                    };
                    var expected = figure is { } value ? value.ToString("R", CultureInfo.InvariantCulture) : "none";
                    var drawn = row.Groups[side].Value;

                    if (drawn != expected)
                    {
                        yield return (SiteSweepResult.Money, string.Create(CultureInfo.InvariantCulture, $"the loop's table for {key} draws {(side == "change" ? "the change's" : "today's rule's")} {row.Groups["row"].Value} line as {drawn} where its stored row holds {expected}"));
                    }
                }
            }
        }
    }

    [GeneratedRegex("<div class=\"cu-sums\" data-loop-sums data-key=\"(?<key>[^\"]*)\"(?<table>.*?)</table>", RegexOptions.Singleline)]
    private static partial Regex LoopTableMark();

    [GeneratedRegex("<tr data-row=\"(?<row>[a-z]+)\" data-change=\"(?<change>[^\"]*)\" data-today=\"(?<today>[^\"]*)\">")]
    private static partial Regex LoopRowMark();
}
