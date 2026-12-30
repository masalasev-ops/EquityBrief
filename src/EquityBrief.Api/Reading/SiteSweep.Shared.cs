using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The shared account's page held to its own rows, and to its card on Accounts: what it started with and made comes to what it is worth,
// so do its stocks and its cash, each strategy's orders are bought or passed over and each it bought is sold or held, every list counts
// what the strategies' rows say, and its card says what the page does.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
public static partial class SiteSweep
{
    const int SharedAssertions = 2;

    // What a figure may be out by: each is written to the cent, and a sum of many rows by a cent a row.
    const decimal SharedCent = 0.01m;

    public static bool IsSharedPage(string html) => html.Contains("<section class=\"shared-account\"", StringComparison.Ordinal);

    static decimal? SharedFigure(string html, string figure) =>
        Regex.Match(html, "data-shared-" + figure + "=\"(?<is>-?[0-9.]+)\"", RegexOptions.CultureInvariant) is { Success: true } found ? Read(found.Groups["is"].Value) : null;

    static decimal Read(string stated) => decimal.Parse(stated, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    public static IEnumerable<string> SharedAdds(string html)
    {
        if (SharedFigure(html, "now") is not { } now)
        {
            yield break;
        }

        var (started, closed, still, stocks, cash) = (SharedFigure(html, "started") ?? 0m, SharedFigure(html, "closed") ?? 0m, SharedFigure(html, "still") ?? 0m, SharedFigure(html, "stocks") ?? 0m, SharedFigure(html, "cash") ?? 0m);

        if (Math.Abs(started + closed + still - now) > 2 * SharedCent)
        {
            yield return $"what it started with and its trades come to {Dollars(started + closed + still)}, and it says {Dollars(now)}";
        }

        if (Math.Abs(stocks + cash - now) > 2 * SharedCent)
        {
            yield return $"its stocks and its cash come to {Dollars(stocks + cash)}, and it says {Dollars(now)}";
        }

        if (SharedFigure(html, "against") is { } against && SharedFigure(html, "fund") is { } fund && Math.Abs(now - started - fund - against) > 2 * SharedCent)
        {
            yield return $"it says it is {Dollars(against)} against the fund, and its {Dollars(now - started)} less the fund's {Dollars(fund)} is {Dollars(now - started - fund)}";
        }

        (string Of, int[] Counts, decimal Made)[] rows = [.. SharedOfMark().Matches(html).Select(row => (WebUtility.HtmlDecode(row.Groups["of"].Value), row.Groups["counts"].Value.Split(' ').Select(count => int.Parse(count, CultureInfo.InvariantCulture)).ToArray(), Read(row.Groups["made"].Value)))];
        string[] named = [.. SharedRowMark().Matches(html).Select(row => row.Groups["row"].Value)];
        (string Family, decimal Worth, decimal Result)[] open = [.. SharedLineMark().Matches(html).Where(row => row.Groups["row"].Value == "open").Select(row => (WebUtility.HtmlDecode(row.Groups["family"].Value), Read(row.Groups["worth"].Value), Read(row.Groups["result"].Value)))];

        foreach (var (of, counts, _) in rows)
        {
            var who = of == "all" ? "every strategy" : MarkRenderer.FamilyName(of);

            if (counts[0] != counts[1] + counts[2] + counts[3] + counts[6])
            {
                yield return $"{who}: {counts[0]} orders reached their price, and {counts[1] + counts[2] + counts[3] + counts[6]} are said to be bought or passed over";
            }

            if (counts[1] != counts[4] + counts[5])
            {
                yield return $"{who}: it bought {counts[1]}, and {counts[4] + counts[5]} are said to be sold or held";
            }

            if (of != "all" && open.Count(row => row.Family == of) is var held && held != counts[5])
            {
                yield return $"{who}: it says {counts[5]} still held, and {held} {(held == 1 ? "line is" : "lines are")} drawn";
            }
        }

        if (rows.FirstOrDefault(row => row.Of == "all") is { Counts: { } all } total)
        {
            var parts = rows.Where(row => row.Of != "all").ToArray();

            for (var at = 0; at < all.Length; at++)
            {
                if (parts.Sum(row => row.Counts[at]) is var added && added != all[at])
                {
                    yield return $"the strategies' rows add to {added} where their total says {all[at]}";
                }
            }

            if (Math.Abs(parts.Sum(row => row.Made) - total.Made) > SharedCent * parts.Length || Math.Abs(total.Made - closed - still) > SharedCent * parts.Length)
            {
                yield return $"the strategies made {Dollars(parts.Sum(row => row.Made))} by their rows and {Dollars(total.Made)} by their total, and its trades made {Dollars(closed + still)}";
            }

            foreach (var (list, said, words) in new[] { ("cash", all[2], "passed over for want of cash"), ("held", all[3], "passed over as held already"), ("small", all[6], "passed over as under one share") })
            {
                if ((Regex.Match(html, "data-shared-list=\"" + list + "\" data-count=\"(?<count>[0-9]+)\"", RegexOptions.CultureInvariant) is { Success: true } drawn ? int.Parse(drawn.Groups["count"].Value, CultureInfo.InvariantCulture) : 0) is var count && count != said)
                {
                    yield return $"its list of the orders {words} counts {count}, and its strategies' rows {said}";
                }
            }

            if ((int)(SharedFigure(html, "finished") ?? 0m) is var finished && finished != all[4])
            {
                yield return $"it lists {finished} finished trades, and its strategies' rows count {all[4]} sold";
            }

            // Each of the paged lists draws as many rows as its page holds.
            foreach (var (row, count, size) in new[] { ("sold", all[4], MarkRenderer.SharedListPage), ("cash", all[2], MarkRenderer.SharedPassedPage), ("held", all[3], MarkRenderer.SharedPassedPage) })
            {
                if (named.Count(one => one == row) is var drawn && (drawn > Math.Min(count, size) || (count > 0 && drawn == 0)))
                {
                    yield return $"it draws {drawn} {row} rows of {count}";
                }
            }
        }

        if (Math.Abs(open.Sum(row => row.Worth) - stocks) > SharedCent * (open.Length + 1))
        {
            yield return $"the trades it holds are worth {Dollars(open.Sum(row => row.Worth))} by their lines, and it says {Dollars(stocks)}";
        }

        if (Math.Abs(open.Sum(row => row.Result) - still) > SharedCent * (open.Length + 1))
        {
            yield return $"the trades it holds made {Dollars(open.Sum(row => row.Result))} by their lines, and it says {Dollars(still)}";
        }
    }

    // The page beside its index's card on Accounts, on the same night: one account, so one figure each.
    static IEnumerable<string> SharedAcross(Drawn page, IReadOnlyDictionary<string, Drawn> drawn)
    {
        if (SharedCardMark().Match(page.Html) is { Success: true } own)
        {
            foreach (var other in drawn.Values.Where(one => one.Index == page.Index && !IsSharedPage(one.Html)))
            {
                if (SharedCardMark().Match(other.Html) is { Success: true } card && card.Groups["said"].Value != own.Groups["said"].Value)
                {
                    yield return $"it says {own.Groups["said"].Value} where {NameOf(other.Address)} says {card.Groups["said"].Value}";
                }
            }
        }
    }

    [GeneratedRegex("<tr data-shared-of=\"(?<of>[^\"]*)\" data-shared-counts=\"(?<counts>[0-9 ]+)\" data-shared-made=\"(?<made>-?[0-9.]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex SharedOfMark();

    [GeneratedRegex("data-shared-row=\"(?<row>[a-z]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex SharedRowMark();

    [GeneratedRegex("data-shared-row=\"(?<row>open|sold)\" data-shared-family=\"(?<family>[^\"]*)\".*?data-shared-worth=\"(?<worth>-?[0-9.]+)\".*?data-shared-result=\"(?<result>-?[0-9.]+)\"", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex SharedLineMark();

    [GeneratedRegex("data-shared-says=\"(?<said>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex SharedCardMark();
}
