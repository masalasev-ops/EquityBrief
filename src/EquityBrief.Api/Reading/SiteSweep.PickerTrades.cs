using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;

namespace EquityBrief.Api.Reading;

// The AI stock picker's trades page held to its own lines and to the pages beside it: what the account started with and made comes to
// what it is worth, so do its stocks and its cash; its open lines add to the first and its finished ones to the second; its statement
// and its three indexes say what the top of each account's own page says; and every link to a trade, on any page, opens a page drawing it.
// see: The AI stock picker's trades page opens on what its account made, and every figure beneath adds up to it
// see: A trade's link opens the page of the account that holds it, at that trade
public static partial class SiteSweep
{
    const int PickerAssertions = 3;

    // One account's figures as a page states them, at its top or in a row of a table.
    public sealed record PickerFigures(decimal Started, decimal Closed, decimal Still, decimal Now, decimal Cash)
    {
        public string Says => string.Create(CultureInfo.InvariantCulture, $"{Dollars(Started)} to start with, {Dollars(Closed)} on finished trades, {Dollars(Still)} on open ones, {Dollars(Now)} now and {Dollars(Cash)} in cash");
    }

    static decimal? PickerFigure(string html, string figure) =>
        Regex.Match(html, "data-" + figure + "=\"(?<is>-?[0-9.]+)\"", RegexOptions.CultureInvariant) is { Success: true } found ? Read(found.Groups["is"].Value) : null;

    static decimal PickerSum(string html, string line, string figure) =>
        Regex.Matches(html, "data-pk-line=\"" + line + "\".*?data-pk-" + figure + "=\"(?<is>-?[0-9.]+)\"", RegexOptions.CultureInvariant | RegexOptions.Singleline).Sum(one => Read(one.Groups["is"].Value));

    static bool Apart(decimal one, decimal other, int rows = 2) => Math.Abs(one - other) > SharedCent * (rows + 1);

    // The account the page draws, by its index and its key, and its figures at the top; none where it has no statement.
    public static ((string Index, string Account) Of, PickerFigures Said)? PickerTop(string html) =>
        PickerPageMark().Match(html) is { Success: true } page && PickerFigure(html, "pk-now") is { } now
            ? ((page.Groups["index"].Value, WebUtility.HtmlDecode(page.Groups["account"].Value)),
                new PickerFigures(PickerFigure(html, "pk-started") ?? 0m, PickerFigure(html, "pk-closed") ?? 0m, PickerFigure(html, "pk-still") ?? 0m, now, PickerFigure(html, "pk-cash") ?? 0m))
            : null;

    // Every account a table of the page states, by its index and its key: the page's own account on each index, "all" the indexes
    // together, and each account of this index.
    public static IReadOnlyList<((string Index, string Account) Of, PickerFigures Said)> PickerRows(string html) =>
        PickerPageMark().Match(html) is not { Success: true } page ? [] :
        [
            .. PickerStatedRow().Matches(html).Select(row =>
            {
                var (attributes, body) = (row.Groups["attrs"].Value, row.Groups["body"].Value);

                return (
                    (Attribute(attributes, "data-pk-index") ?? page.Groups["index"].Value, Attribute(attributes, "data-account") ?? WebUtility.HtmlDecode(page.Groups["account"].Value)),
                    new PickerFigures(PickerFigure(body, "started") ?? 0m, PickerFigure(body, "closed-result") ?? 0m, PickerFigure(body, "open-result") ?? 0m, PickerFigure(body, "now") ?? 0m, PickerFigure(body, "cash") ?? 0m));
            }),
        ];

    public static IEnumerable<string> PickerAdds(string html)
    {
        if (PickerTop(html) is not { } top)
        {
            yield break;
        }

        var said = top.Said;
        var stocks = PickerFigure(html, "pk-stocks") ?? 0m;

        if (Apart(said.Started + said.Closed + said.Still, said.Now))
        {
            yield return $"what it started with and its trades come to {Dollars(said.Started + said.Closed + said.Still)}, and it says {Dollars(said.Now)}";
        }

        if (Apart(stocks + said.Cash, said.Now))
        {
            yield return $"its stocks and its cash come to {Dollars(stocks + said.Cash)}, and it says {Dollars(said.Now)}";
        }

        var open = Regex.Count(html, "data-pk-line=\"open\"", RegexOptions.CultureInvariant);

        if (Apart(PickerSum(html, "open", "worth"), stocks, open))
        {
            yield return $"the trades it holds are worth {Dollars(PickerSum(html, "open", "worth"))} by their lines, and it says {Dollars(stocks)}";
        }

        if (Apart(PickerSum(html, "open", "result"), said.Still, open))
        {
            yield return $"the trades it holds made {Dollars(PickerSum(html, "open", "result"))} by their lines, and it says {Dollars(said.Still)}";
        }

        // A total under a list is the list's own, and a list this page draws whole adds to it line by line.
        foreach (var (line, total, words, top_) in new[] { ("open", "open-result", "open", said.Still), ("sold", "closed-result", "finished", said.Closed) })
        {
            if (PickerTotal(html, line) is not { } foot)
            {
                continue;
            }

            if (PickerFigure(foot, total) is { } made && Apart(made, top_))
            {
                yield return $"its {words} trades made {Dollars(made)} by the total under them, and {Dollars(top_)} at the top of the page";
            }

            var drawn = Regex.Count(html, "data-pk-line=\"" + line + "\"", RegexOptions.CultureInvariant);
            var listed = Counts(html).FirstOrDefault(count => count.Of == (line == "open" ? SinglePageApp.OpenCounted : SinglePageApp.ClosedCounted) && count is { Away: null, Same: false });

            foreach (var (figure, under, of) in new[] { ("cost", "cost", "cost"), ("worth", line == "open" ? "in-open" : "proceeds", line == "open" ? "are worth" : "brought back"), ("result", total, "made") })
            {
                if (listed?.Figure == drawn && drawn > 0 && PickerFigure(foot, under) is { } whole && PickerSum(html, line, figure) is var lines && Apart(lines, whole, drawn))
                {
                    yield return $"its {words} trades {of} {Dollars(lines)} by their lines, and {Dollars(whole)} by the total under them";
                }
            }
        }

        var rows = PickerRows(html);

        foreach (var (of, row) in rows.Where(one => one.Of == top.Of && Differs(one.Said, said)))
        {
            yield return $"a table says {row.Says}, and the top of the page {said.Says}";
        }

        if (rows.Where(one => one.Of.Index == "all").Select(one => one.Said).FirstOrDefault() is { } all)
        {
            PickerFigures[] each = [.. rows.Where(one => one.Of.Index != "all" && html.Contains("data-pk-index=\"" + one.Of.Index + "\"", StringComparison.Ordinal) && one.Of.Account == top.Of.Account).DistinctBy(one => one.Of).Select(one => one.Said)];
            var added = new PickerFigures(each.Sum(one => one.Started), each.Sum(one => one.Closed), each.Sum(one => one.Still), each.Sum(one => one.Now), each.Sum(one => one.Cash));

            if (Differs(added, all, each.Length))
            {
                yield return $"its indexes add to {added.Says}, and the row of all of them says {all.Says}";
            }
        }
    }

    static bool Differs(PickerFigures one, PickerFigures other, int rows = 1) =>
        Apart(one.Started, other.Started, rows) || Apart(one.Closed, other.Closed, rows) || Apart(one.Still, other.Still, rows) || Apart(one.Now, other.Now, rows) || Apart(one.Cash, other.Cash, rows);

    // The total standing under a list of the page.
    static string? PickerTotal(string html, string line)
    {
        var last = html.LastIndexOf("data-pk-line=\"" + line + "\"", StringComparison.Ordinal);
        var foot = last < 0 ? -1 : html.IndexOf("<div class=\"pk-foot", last, StringComparison.Ordinal);
        var end = foot < 0 ? -1 : html.IndexOf("</div>", foot, StringComparison.Ordinal);

        return end < 0 ? null : html[foot..end];
    }

    // The page beside each other account's page drawn so far: a table's row of an account says what the top of that account's page does,
    // whichever of the two is drawn first.
    static IEnumerable<string> PickerAcross(Drawn page, IReadOnlyDictionary<string, Drawn> drawn)
    {
        if (PickerTop(page.Html) is not { } own)
        {
            yield break;
        }

        var rows = PickerRows(page.Html);

        foreach (var other in drawn.Values.Where(one => one.Address != page.Address && one.Status == 200 && IsPickerTradesPage(one.Html)))
        {
            if (PickerTop(other.Html) is not { } top || top.Of == own.Of)
            {
                continue;
            }

            foreach (var (_, row) in rows.Where(one => one.Of == top.Of && Differs(one.Said, top.Said)).Take(1))
            {
                yield return $"it says {row.Says} of an account whose own page, {NameOf(other.Address)}, says {top.Said.Says}";
            }

            foreach (var (_, row) in PickerRows(other.Html).Where(one => one.Of == own.Of && Differs(one.Said, own.Said)).Take(1))
            {
                yield return $"{NameOf(other.Address)} says {row.Says} of this account, and its own page says {own.Said.Says}";
            }
        }
    }

    // Each link of a page that names a trade, with the trade it names, each once.
    public static IReadOnlyList<(string Link, string Trade)> TradeLinks(string html) =>
    [
        .. TradeLinkMark().Matches(html)
            .Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value))
            .Select(link => (Link: link, Trade: Regex.Match(link, "[?&]" + SinglePageApp.TradeKey + "=(?<trade>[^&]*)", RegexOptions.CultureInvariant)))
            .Where(one => one.Trade.Success)
            .Select(one => (one.Link, Uri.UnescapeDataString(one.Trade.Groups["trade"].Value)))
            .Distinct(),
    ];

    public static bool DrawsTrade(string html, string trade) => html.Contains("data-key=\"" + WebUtility.HtmlEncode(trade) + "\"", StringComparison.Ordinal)
        || DrawnKeyMark().Matches(html).Any(match => WebUtility.HtmlDecode(match.Groups["key"].Value) == trade);

    // Every link to a trade held to the page it opens: the page as drawn, and where the trade is on another page of its list or in
    // another account, the page the address with the trade's name opens, asked once. A sweep of the main pages holds those it drew.
    static async Task<(IReadOnlyList<SiteSweepFinding> Found, int Made)> TradesOpenedAsync(IReadOnlyList<Drawn> pages, IReadOnlyDictionary<string, Drawn> drawn, bool every, Func<string, Task<(int Status, string Body)>> asked)
    {
        var found = new List<SiteSweepFinding>();
        var answers = new Dictionary<string, bool>(StringComparer.Ordinal);
        var made = 0;

        foreach (var page in pages.Where(page => page.Status == 200))
        {
            foreach (var (link, trade) in TradeLinks(page.Html))
            {
                var there = drawn.GetValueOrDefault(SiteCopy.Canonical(link));

                if (there is null && !every)
                {
                    continue;
                }

                if (!answers.TryGetValue(link, out var draws))
                {
                    draws = there is { Status: 200 } && DrawsTrade(there.Html, trade);

                    if (!draws && SinglePageApp.ServerRouteOf(link) is { } route && await asked(route) is { Status: 200, Body: var body })
                    {
                        draws = DrawsTrade(body, trade);
                    }

                    answers[link] = draws;
                }

                made++;

                if (!draws)
                {
                    var named = trade.Split('|') is { Length: 3 } parts ? parts[1] + " of " + parts[2] + ", " + parts[0] : trade;

                    found.Add(Finding(page, SiteSweepResult.Links, $"it links to the trade {named}, and {NameOf(link)} opens without it"));
                }
            }
        }

        return (found, made);
    }

    [GeneratedRegex("<section class=\"judge-trades\" data-index=\"(?<index>[^\"]*)\" data-account=\"(?<account>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex PickerPageMark();

    [GeneratedRegex("<tr(?<attrs>[^>]*\\bdata-(?:pk-index|account)=\"[^>]*)>(?<body>.*?)</tr>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex PickerStatedRow();

    [GeneratedRegex("\\bhref=\"(?<href>#/[^\"]*[?&;]trade=[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex TradeLinkMark();

    [GeneratedRegex("\\bdata-key=\"(?<key>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex DrawnKeyMark();
}
