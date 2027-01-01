using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Winners;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// The page of a month's winners held to itself: every stock drawn once with one reason, each box counting the rows that say it, the
// open month's line in the year's table reading as the boxes do, every line adding up to its month's stocks and the year's to its
// lines', and the index it shows the one its boxes and the menu above it mark.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public static partial class SiteSweep
{
    const int WinnersAssertions = 7;

    public static bool IsWinnersPage(string html) => html.Contains("<section class=\"winners\"", StringComparison.Ordinal);

    public static IEnumerable<string> WinnersFaults(string html)
    {
        if (WinnersMark().Match(html) is not { Success: true } page)
        {
            yield break;
        }

        var (shown, month) = (page.Groups["index"].Value, page.Groups["month"].Value);

        if (ToldIndex().Match(html) is { Success: true } bar && bar.Groups["index"].Value.Length > 0 && Universes.Of(bar.Groups["index"].Value).Code != shown)
        {
            yield return $"it shows the {NameOfIndex(shown)}, and the menu above it the {Universes.Of(bar.Groups["index"].Value).Name}";
        }

        foreach (Match box in WinnersIndex().Matches(html))
        {
            if (box.Groups["attrs"].Value.Contains("aria-current", StringComparison.Ordinal) != (box.Groups["index"].Value == shown))
            {
                yield return $"its boxes mark the {NameOfIndex(box.Groups["index"].Value)} {(box.Groups["index"].Value == shown ? "as not shown" : "as shown")}, and it shows the {NameOfIndex(shown)}";
            }
        }

        if (month == "none")
        {
            yield break;
        }

        var rows = WinnersRow().Matches(html).Select(row => (Ticker: row.Groups["ticker"].Value, Place: Whole(row.Groups["place"].Value), Reason: row.Groups["reason"].Value, Rose: double.Parse(row.Groups["rose"].Value, CultureInfo.InvariantCulture))).ToArray();

        if (rows.Length is 0 or > WinnerMonths.Ten || rows.Select(row => row.Ticker).Distinct(StringComparer.Ordinal).Count() != rows.Length)
        {
            yield return $"it draws {rows.Length} winners, {rows.Select(row => row.Ticker).Distinct(StringComparer.Ordinal).Count()} of them different stocks";
        }

        for (var at = 0; at < rows.Length; at++)
        {
            if (rows[at].Place != at + 1 || (at > 0 && rows[at].Rose > rows[at - 1].Rose))
            {
                yield return $"{rows[at].Ticker} stands at place {rows[at].Place} on line {at + 1}, and its winners are not in the order they rose";
            }
        }

        foreach (var row in rows.Where(row => WinnerReasons.All.All(reason => reason.Name != row.Reason)))
        {
            yield return $"{row.Ticker} carries no reason of the seven, but {row.Reason}";
        }

        var boxes = WinnersBox().Matches(html).ToDictionary(box => box.Groups["reason"].Value, box => box.Groups["count"].Value, StringComparer.Ordinal);

        foreach (var reason in WinnerReasons.All)
        {
            var said = rows.Count(row => row.Reason == reason.Name);

            if (!boxes.TryGetValue(reason.Name, out var count))
            {
                yield return $"it draws no box for {reason.Words}";
            }
            else if (WinnersWhole(count) != said)
            {
                yield return $"its box says {(count.Length == 0 ? "nothing" : count)} for {reason.Words}, and {said} of its rows say it";
            }
        }

        var lines = WinnersMonthLine().Matches(html).Select(line => (Month: line.Groups["month"].Value, Counts: WinnersCounts(line.Groups["body"].Value))).ToArray();
        var open = lines.Where(line => line.Month == month).ToArray();

        if (open.Length != 1)
        {
            yield return $"its table of the year draws {month} {open.Length} times";
        }

        foreach (var reason in WinnerReasons.All.Where(reason => open.Length == 1 && boxes.TryGetValue(reason.Name, out var count) && WinnersWhole(count) != open[0].Counts.GetValueOrDefault(reason.Name)))
        {
            yield return $"its box says {WinnersWhole(boxes[reason.Name])} for {reason.Words}, and its table of the year {open[0].Counts.GetValueOrDefault(reason.Name)}";
        }

        foreach (var (line, all) in lines.Select(line => (line, line.Counts.Values.Sum())).Where(one => one.Item2 is 0 or > WinnerMonths.Ten))
        {
            yield return $"its line for {line.Month} adds up to {all}";
        }

        var year = WinnersAll().Match(html) is { Success: true } foot ? WinnersCounts(foot.Groups["body"].Value) : null;

        foreach (var reason in WinnerReasons.All.Where(reason => year is null || year.GetValueOrDefault(reason.Name) != lines.Sum(line => line.Counts.GetValueOrDefault(reason.Name))))
        {
            yield return $"its year says {year?.GetValueOrDefault(reason.Name) ?? 0} for {reason.Words}, and its months add up to {lines.Sum(line => line.Counts.GetValueOrDefault(reason.Name))}";
        }
    }

    static IReadOnlyDictionary<string, int> WinnersCounts(string cells) =>
        WinnersCell().Matches(cells).ToDictionary(cell => cell.Groups["reason"].Value, cell => WinnersWhole(cell.Groups["count"].Value), StringComparer.Ordinal);

    // A count as the page draws it, nought where its month can't show the reason.
    static int WinnersWhole(string count) => count.Length == 0 ? 0 : Whole(count);

    [GeneratedRegex("<section class=\"winners\" data-index=\"(?<index>[A-Z]+)\" data-month=\"(?<month>none|[0-9]{4}-[0-9]{2})\"", RegexOptions.CultureInvariant)]
    private static partial Regex WinnersMark();

    [GeneratedRegex("<a data-winners-index=\"(?<index>[A-Z]+)\"(?<attrs>[^>]*)>", RegexOptions.CultureInvariant)]
    private static partial Regex WinnersIndex();

    [GeneratedRegex("<div class=\"w-line\" data-winner=\"(?<ticker>[^\"]+)\" data-place=\"(?<place>[0-9]+)\" data-reason=\"(?<reason>[^\"]*)\" data-rose=\"(?<rose>[0-9.]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex WinnersRow();

    [GeneratedRegex("data-winners-box=\"(?<reason>[a-z-]+)\" data-count=\"(?<count>[0-9]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex WinnersBox();

    [GeneratedRegex("<tr data-winners-month=\"(?<month>[0-9]{4}-[0-9]{2})\"[^>]*>(?<body>.*?)</tr>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex WinnersMonthLine();

    [GeneratedRegex("<tr data-winners-all>(?<body>.*?)</tr>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex WinnersAll();

    [GeneratedRegex("data-reason=\"(?<reason>[a-z-]+)\">(?<count>[0-9]*)-?</td>", RegexOptions.CultureInvariant)]
    private static partial Regex WinnersCell();
}
