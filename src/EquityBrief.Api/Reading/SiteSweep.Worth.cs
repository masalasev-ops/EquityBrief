using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// The report's page held to its own rows and to the accounts: each count and each sum on it is of the trades whose words it names, each
// trade stands on it once, and its sold trades are those the running settings have on Closed trades and its open ones those they have on
// Accounts, on each index and both ways round.
// see: Only the settings running now are analysed and tested and reported, and a replaced setting's trades stand on the Older settings page alone
public static partial class SiteSweep
{
    const int WorthAssertions = 2;

    public static bool IsWorthPage(string html) => html.Contains("<section class=\"worth-page\">", StringComparison.Ordinal);

    sealed record WorthTrade(IReadOnlySet<string> Words, string Key, decimal Money, decimal? Fund);

    static IReadOnlyList<WorthTrade> WorthTrades(string html) =>
    [
        .. WorthRowMark().Matches(html).Select(row => new WorthTrade(
            WordsIn(row.Groups["words"].Value), WebUtility.HtmlDecode(row.Groups["key"].Value), WorthMoney(row.Groups["money"].Value) ?? 0m, WorthMoney(row.Groups["fund"].Value))),
    ];

    static IReadOnlySet<string> WordsIn(string words) => words.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

    static decimal? WorthMoney(string stated) =>
        stated.Length == 0 ? null : decimal.Parse(stated, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    // A figure that is not the count or the sum of the rows its words name, a figure drawn otherwise than its mark states it, and a trade
    // drawn twice.
    public static IEnumerable<string> WorthAdds(string html)
    {
        var trades = WorthTrades(html);

        foreach (var twice in trades.GroupBy(one => one.Key, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            yield return $"{TradeNamed(twice.Key)} stands on it {twice.Count()} times";
        }

        foreach (Match figure in WorthFigureMark().Matches(html))
        {
            var words = figure.Groups["words"].Value;
            WorthTrade[] of = [.. trades.Where(one => WordsIn(words).IsSubsetOf(one.Words))];
            var named = words.Length == 0 ? "every trade" : $"the trades that are {words}";
            var count = int.Parse(figure.Groups["count"].Value, CultureInfo.InvariantCulture);
            var within = 0.01m * (of.Length + 1);

            if (count != of.Length)
            {
                yield return $"it counts {count} for {named}, and {of.Length} {(of.Length == 1 ? "row is" : "rows are")} drawn";

                continue;
            }

            if (figure.Groups["said"] is { Success: true, Value: var said } && said != figure.Groups["count"].Value)
            {
                yield return $"it reads {said} for {named}, where its mark counts {count}";
            }

            if (Math.Abs(WorthMoney(figure.Groups["money"].Value)!.Value - of.Sum(one => one.Money)) > within)
            {
                yield return $"it says {Dollars(WorthMoney(figure.Groups["money"].Value)!.Value)} for {named}, and their rows add to {Dollars(of.Sum(one => one.Money))}";
            }

            decimal? inTheFund = of.Any(one => one.Fund is null) ? null : of.Sum(one => one.Fund);
            var stated = WorthMoney(figure.Groups["fund"].Value);

            if (stated is null != inTheFund is null || (stated is { } fund && inTheFund is { } added && Math.Abs(fund - added) > within))
            {
                yield return $"it says {(stated is { } at ? Dollars(at) : "no figure")} in their funds for {named}, and their rows add to {(inTheFund is { } sum ? Dollars(sum) : "none, a fund's close missing")}";
            }
        }
    }

    // Each index's trades held to the page that draws them, where the sweep drew it: the sold ones to Closed trades and the open ones to
    // Accounts.
    public static IEnumerable<string> WorthAcross(Drawn page, IReadOnlyDictionary<string, Drawn> drawn)
    {
        var trades = WorthTrades(page.Html);

        foreach (var size in Universes.Offered)
        {
            foreach (var (state, route) in new[] { (WorthWords.Sold, SinglePageApp.PaperClosedRoute), (WorthWords.Open, SinglePageApp.PaperAccountsRoute) })
            {
                if (drawn.GetValueOrDefault(OnIndex(route, size)) is not { Status: 200 } other)
                {
                    continue;
                }

                var here = trades.Where(one => one.Words.Contains(size.Code) && one.Words.Contains(state)).Select(one => one.Key).ToHashSet(StringComparer.Ordinal);
                var there = RunningRowMark().Matches(other.Html).Select(row => OrderStatuses.Key(
                    SetupNames.WhoOf(WebUtility.HtmlDecode(row.Groups["family"].Value), size.Name),
                    WebUtility.HtmlDecode(row.Groups["ticker"].Value),
                    DateOnly.ParseExact(row.Groups["listed"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture))).ToHashSet(StringComparer.Ordinal);

                foreach (var missing in there.Except(here, StringComparer.Ordinal).Order(StringComparer.Ordinal))
                {
                    yield return $"it leaves out {TradeNamed(missing)}, which {NameOf(other.Address)} draws {state}";
                }

                foreach (var extra in here.Except(there, StringComparer.Ordinal).Order(StringComparer.Ordinal))
                {
                    yield return $"it draws {TradeNamed(extra)} {state}, which {NameOf(other.Address)} does not";
                }
            }
        }
    }

    [GeneratedRegex("<tr data-worth=\"(?<words>[^\"]*)\" data-worth-key=\"(?<key>[^\"]*)\" data-worth-money=\"(?<money>-?[0-9.]+)\" data-worth-fund=\"(?<fund>-?[0-9.]*)\">", RegexOptions.CultureInvariant)]
    private static partial Regex WorthRowMark();

    [GeneratedRegex("<(?:span|td|tr)[^<>]* data-worth-of=\"(?<words>[^\"]*)\" data-worth-n=\"(?<count>\\d+)\" data-worth-money=\"(?<money>-?[0-9.]+)\" data-worth-fund=\"(?<fund>-?[0-9.]*)\"[^<>]*>(?<said>\\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex WorthFigureMark();

    [GeneratedRegex("<tr class=\"st-trade\"[^<>]* data-ticker=\"(?<ticker>[^\"]+)\" data-family=\"(?<family>[^\"]+)\" data-listed=\"(?<listed>\\d{4}-\\d{2}-\\d{2})\" data-by-running\\b[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex RunningRowMark();
}
