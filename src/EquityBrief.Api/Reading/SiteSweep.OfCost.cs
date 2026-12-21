using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace EquityBrief.Api.Reading;

// A trade's per cent beside its money, held to that money over its cost with trading costs to the tenth; and each trade's money,
// cost, buy, sale and per cent held alike wherever the newest night's pages draw it, a replay against its Closed trades row and
// the picker's against its trades row among them.
// see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
public static partial class SiteSweep
{
    // One per cent of cost as a page draws it: the key of the trade it stands for where the page names one, and the money, cost,
    // buy and sale it marks, with the words it reads.
    // How far in points a per cent drawn to the tenth may stand from its money over its cost: half a tenth, whichever way a half rounds.
    public const decimal OfCostWithin = 0.05m;

    public sealed record CostShare(string? Key, decimal Result, decimal Cost, decimal Buy, decimal? Sale, string Words);

    public static IEnumerable<CostShare> CostShares(string html)
    {
        if (!html.Contains("data-oc-result=\"", StringComparison.Ordinal))
        {
            yield break;
        }

        foreach (Match span in CostShareSpan().Matches(html))
        {
            var marks = span.Groups["marks"].Value;

            if (Marked(marks, "result") is { } result && Marked(marks, "cost") is { } cost && Marked(marks, "buy") is { } buy)
            {
                yield return new CostShare(
                    OcKey().Match(marks) is { Success: true } key ? WebUtility.HtmlDecode(key.Groups["key"].Value) : null,
                    result,
                    cost,
                    buy,
                    Marked(marks, "sale"),
                    Plain(span.Groups["words"].Value).Trim());
            }
        }
    }

    // A per cent of cost that is not its money over its cost, to the tenth.
    public static IEnumerable<string> OfCostFaults(string html)
    {
        foreach (var share in CostShares(html))
        {
            if (share.Cost <= 0m)
            {
                continue;
            }

            var exact = share.Result / share.Cost * 100m;
            var worked = Math.Round(exact, 1, MidpointRounding.AwayFromZero);

            if (PerCentIn(share.Words) is not { } drawn)
            {
                yield return $"a trade's per cent of its cost reads \"{share.Words}\", with no per cent in it";
            }
            else if (Math.Abs(drawn - exact) > OfCostWithin)
            {
                yield return string.Create(CultureInfo.InvariantCulture, $"\"{share.Words}\" stands beside {Dollars(share.Result)} on a cost of {Dollars(share.Cost)}, which comes to {worked:+0.0;-0.0;0.0}%");
            }
        }
    }

    // Each trade drawn on this page held to itself and to every other page of the newest night drawing it; a difference between
    // two pages is said on the one of them whose address sorts first, so it is said once.
    public static IEnumerable<string> OfCostAcross(Drawn page, IReadOnlyDictionary<string, Drawn> drawn)
    {
        if (!page.Newest)
        {
            yield break;
        }

        CostShare[] mine = [.. CostShares(page.Html).Where(one => one.Key is not null)];

        if (mine.Length == 0)
        {
            yield break;
        }

        foreach (var group in mine.GroupBy(one => one.Key!, StringComparer.Ordinal))
        {
            foreach (var other in group.Skip(1))
            {
                if (CostDiffers(group.First(), other) is { } words)
                {
                    yield return $"{TradeNamed(group.Key)} is drawn two ways on this page: {words}";
                }
            }
        }

        var keys = mine.Select(one => one.Key!).ToHashSet(StringComparer.Ordinal);

        foreach (var other in drawn.Values.Where(other => other.Newest && other.Status == 200 && string.CompareOrdinal(page.Address, other.Address) < 0 && other.Html.Contains("data-oc-key=\"", StringComparison.Ordinal)))
        {
            foreach (var theirs in CostShares(other.Html).Where(one => one.Key is { } key && keys.Contains(key)).DistinctBy(one => one.Key, StringComparer.Ordinal))
            {
                if (CostDiffers(mine.First(one => one.Key == theirs.Key), theirs) is { } words)
                {
                    yield return $"{TradeNamed(theirs.Key!)} is drawn otherwise on {NameOf(other.Address)}: {words}";
                }
            }
        }
    }

    static string? CostDiffers(CostShare here, CostShare there)
    {
        string? Differs(string what, decimal? one, decimal? other) =>
            one == other ? null : $"its {what} is {(one is { } a ? Dollars(a) : "not drawn")} here and {(other is { } b ? Dollars(b) : "not drawn")} there";

        return Differs("profit or loss", here.Result, there.Result)
            ?? Differs("cost", here.Cost, there.Cost)
            ?? Differs("buy", here.Buy, there.Buy)
            ?? Differs("sale", here.Sale, there.Sale)
            ?? (here.Words == there.Words ? null : $"its per cent reads \"{here.Words}\" here and \"{there.Words}\" there");
    }

    // The trade a key stands for in words: its stock and the night it was listed.
    static string TradeNamed(string key) =>
        key.Split('|') is [var who, var ticker, var listed, ..]
            ? $"{ticker}'s trade listed {(DateOnly.TryParseExact(listed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) ? on.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : listed)} in {who}"
            : key;

    static decimal? Marked(string marks, string name) =>
        Regex.Match(marks, "\\bdata-oc-" + name + "=\"(?<at>-?\\d+(?:\\.\\d+)?)\"", RegexOptions.CultureInvariant) is { Success: true } match
            ? decimal.Parse(match.Groups["at"].Value, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)
            : null;

    static decimal? PerCentIn(string words) =>
        OfCostPerCent().Match(words) is { Success: true } match
            ? decimal.Parse(match.Groups["at"].Value.Replace('\u2212', '-'), NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)
            : null;

    static string Dollars(decimal money) => (money < 0m ? "-$" : "$") + Math.Abs(money).ToString("#,0.00", CultureInfo.InvariantCulture);

    [GeneratedRegex("<span(?<marks>[^<>]*\\bdata-oc\\b[^<>]*)>(?<words>(?:(?!</?span\\b).|<span\\b[^<>]*>[^<>]*</span>)*)</span>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex CostShareSpan();

    [GeneratedRegex("\\bdata-oc-key=\"(?<key>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex OcKey();

    [GeneratedRegex("(?<at>[+\\-\u2212]?\\d+(?:\\.\\d+)?)%", RegexOptions.CultureInvariant)]
    private static partial Regex OfCostPerCent();
}
