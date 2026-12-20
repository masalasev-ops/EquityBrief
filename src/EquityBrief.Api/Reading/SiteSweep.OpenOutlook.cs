using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace EquityBrief.Api.Reading;

// Accounts' card of where the open trades stand held to the open trades drawn beneath it: the same trades at the same results,
// each once, and the card's three figures and each strategy's the sum of their own trades'.
// see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
public static partial class SiteSweep
{
    static readonly Regex OutlookCard = new("<div data-choices data-outlook=\"(?<open>\\d+)\"(?<sums>[^>]*)>", RegexOptions.CultureInvariant);

    static readonly Regex OutlookGroup = new("<section class=\"ot-group\" data-nc-of=\"(?<family>[^\"]+)\"(?<sums>[^>]*)>", RegexOptions.CultureInvariant);

    static readonly Regex OutlookLine = new("<div class=\"ot-line\" data-row-of=\"[^\"]*\" data-ticker=\"(?<ticker>[^\"]+)\" data-family=\"(?<family>[^\"]+)\" data-listed=\"(?<listed>[^\"]+)\" data-result=\"(?<result>[^\"]+)\"(?<sums>[^>]*)>", RegexOptions.CultureInvariant);

    static readonly Regex OpenTradeRow = new("<tr class=\"st-trade\" data-on-group=\"[^\"]*\" data-ticker=\"(?<ticker>[^\"]+)\" data-family=\"(?<family>[^\"]+)\" data-listed=\"(?<listed>[^\"]+)\"[^>]*>(?<cells>.*?)</tr>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    static readonly Regex ResultDrawn = new(" data-result=\"(?<result>[^\"]+)\"", RegexOptions.CultureInvariant);

    static readonly string[] OutlookFigures = ["at-stop", "likely", "at-take-profit"];

    public static IEnumerable<string> OutlookAdds(string html)
    {
        if (OutlookCard.Match(html) is not { Success: true } card)
        {
            yield break;
        }

        Match[] lines = [.. OutlookLine.Matches(html).Cast<Match>()];
        string[] drawn = [.. lines.Select(line => Trade(line, line.Groups["result"].Value)).Order(StringComparer.Ordinal)];
        string[] beneath = [.. OpenTradeRow.Matches(html).Select(row => Trade(row, ResultDrawn.Match(row.Groups["cells"].Value).Groups["result"].Value)).Order(StringComparer.Ordinal)];

        foreach (var missing in beneath.Except(drawn, StringComparer.Ordinal))
        {
            yield return $"Where the open trades stand leaves out {missing}, which the open trades beneath draw";
        }

        foreach (var extra in drawn.Except(beneath, StringComparer.Ordinal))
        {
            yield return $"Where the open trades stand draws {extra}, which the open trades beneath do not";
        }

        // Each strategy keeps its choice, one holding no open trade too.
        foreach (Match group in OutlookGroup.Matches(html))
        {
            if (!html.Contains($"data-nc-choice=\"{group.Groups["family"].Value}\"", StringComparison.Ordinal))
            {
                yield return $"Where the open trades stand draws no tab for {Core.Paper.StrategyNames.Of(WebUtility.HtmlDecode(group.Groups["family"].Value))}";
            }
        }

        if (lines.Length != int.Parse(card.Groups["open"].Value, CultureInfo.InvariantCulture))
        {
            yield return $"Where the open trades stand says {card.Groups["open"].Value} trades and draws {lines.Length}";
        }

        foreach (var figure in OutlookFigures)
        {
            if (Off(figure, card.Groups["sums"].Value, lines) is { } off)
            {
                yield return $"Where the open trades stand says {off}";
            }

            foreach (Match group in OutlookGroup.Matches(html))
            {
                if (Off(figure, group.Groups["sums"].Value, [.. lines.Where(line => line.Groups["family"].Value == group.Groups["family"].Value)]) is { } apart)
                {
                    yield return $"Where the open trades stand says for {group.Groups["family"].Value} {apart}";
                }
            }
        }
    }

    static string Trade(Match row, string result) =>
        $"{row.Groups["ticker"].Value} of {row.Groups["listed"].Value} ({row.Groups["family"].Value}) at {result}";

    // A total and the sum of its trades' where the two differ by more than their rounding to a cent could; none where they agree.
    static string? Off(string figure, string sums, IReadOnlyCollection<Match> lines)
    {
        var said = Figure(figure, sums) ?? 0m;
        var added = lines.Sum(line => Figure(figure, line.Groups["sums"].Value) ?? 0m);

        return Math.Abs(said - added) <= 0.01m * (lines.Count + 1) ? null : string.Create(CultureInfo.InvariantCulture, $"{said:0.00} {figure.Replace('-', ' ')} and its trades add to {added:0.00}");
    }

    static decimal? Figure(string figure, string sums) =>
        Regex.Match(sums, " data-" + figure + "=\"(?<at>-?[0-9.]+)\"", RegexOptions.CultureInvariant) is { Success: true } match
            ? decimal.Parse(match.Groups["at"].Value, NumberStyles.Number, CultureInfo.InvariantCulture)
            : null;
}
