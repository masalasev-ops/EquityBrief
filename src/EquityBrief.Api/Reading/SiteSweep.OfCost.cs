using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.Marks;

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

    // How far a mark's money and its cost, each stated to the cent, may stand from the figures its per cent was worked from.
    const decimal HalfACent = 0.005m;

    public sealed record CostShare(string? Key, decimal Result, decimal Cost, decimal Buy, decimal? Sale, string Words)
    {
        const string Short = " of cost";

        // What its words say at their whole length, so two pages are held to one meaning: a line whose heading names its money ends on
        // "of cost" for "of cost, with trading costs", and one headed "So far" leaves those words off its per cent.
        public string InFull
        {
            get
            {
                var said = Words.EndsWith(MarkRenderer.SoFarWords, StringComparison.Ordinal) ? Words[..^MarkRenderer.SoFarWords.Length] : Words;

                return said.EndsWith(Short, StringComparison.Ordinal) ? said[..^Short.Length] + " " + MarkRenderer.OfCostWords : said;
            }
        }
    }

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

            var worked = Math.Round(share.Result / share.Cost * 100m, 1, MidpointRounding.AwayFromZero);
            var (least, most) = WorkedBetween(share.Result, share.Cost);

            if (PerCentIn(share.Words) is not { } drawn)
            {
                yield return $"a trade's per cent of its cost reads \"{share.Words}\", with no per cent in it";
            }
            else if (drawn < least - OfCostWithin || drawn > most + OfCostWithin)
            {
                yield return string.Create(CultureInfo.InvariantCulture, $"\"{share.Words}\" stands beside {Dollars(share.Result)} on a cost of {Dollars(share.Cost)}, which comes to {worked:+0.0;-0.0;0.0}%");
            }
        }
    }

    // The least and the most a trade's per cent of its cost may come to, its money and its cost each stated to the cent.
    static (decimal Least, decimal Most) WorkedBetween(decimal result, decimal cost)
    {
        decimal[] ends =
        [
            (result - HalfACent) / (cost - HalfACent), (result - HalfACent) / (cost + HalfACent),
            (result + HalfACent) / (cost - HalfACent), (result + HalfACent) / (cost + HalfACent),
        ];

        return (ends.Min() * 100m, ends.Max() * 100m);
    }

    // The money drawn beside each per cent of cost, read as the page shows it, held to the money its mark states: the last dollar
    // figure before the per cent within the cell, line or tile that holds it, in whole dollars, to the cent or "under $1". A cost
    // drawn beside it, after it as "on $X and $Y to trade" or in its table row's cost cell, is held to the cost its mark states.
    public static IEnumerable<string> OfCostDrawn(string html)
    {
        if (!html.Contains("data-oc-result=\"", StringComparison.Ordinal))
        {
            yield break;
        }

        foreach (Match span in CostShareSpan().Matches(html))
        {
            var marks = span.Groups["marks"].Value;

            if (Marked(marks, "result") is not { } result || Marked(marks, "cost") is not { } cost)
            {
                continue;
            }

            var words = Plain(span.Groups["words"].Value).Trim();
            var (from, to) = BlockAround(html, span.Index, span.Index + span.Length);
            var before = Plain(html[from..span.Index]);

            if (LastMoney(before) is not { } drawn)
            {
                yield return $"\"{words}\" stands with no money beside it, where its mark states {Dollars(result)}";
            }
            else if (!MoneyHolds(drawn, result))
            {
                yield return $"\"{words}\" stands beside {drawn.Said}, where its mark states {Dollars(result)}";
            }

            var after = Plain(html[(span.Index + span.Length)..to]);
            var costs = OnCost().Match(after) is { Success: true } on ? on : RowCost(html, span.Index) is { } row ? OnCost().Match(" on " + row) : null;

            if (costs is { Success: true } && CostDrawn(costs) is { } spent && Math.Abs(spent.Sum - cost) > spent.Within)
            {
                yield return $"\"{words}\" stands on a cost drawn as {costs.Value.Trim()}, where its mark states {Dollars(cost)}";
            }
        }
    }

    // A money figure as drawn: what it reads, its amount, and how far from it the figure it stands for may be.
    sealed record DrawnMoney(string Said, decimal Amount, decimal Within);

    static DrawnMoney? LastMoney(string text)
    {
        var all = DrawnDollars().Matches(text);

        return all.Count == 0 ? null : ReadMoney(all[^1]);
    }

    static DrawnMoney ReadMoney(Match money)
    {
        if (money.Groups["under"].Success)
        {
            return new DrawnMoney(money.Value.Trim(), 0m, 1m);
        }

        var amount = decimal.Parse(money.Groups["at"].Value.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.Number, CultureInfo.InvariantCulture);
        var negative = money.Groups["sign"].Value is "-" or "\u2212";

        return new DrawnMoney(money.Value.Trim(), negative ? -amount : amount, money.Groups["at"].Value.Contains('.', StringComparison.Ordinal) ? 0.005m : 0.5m);
    }

    // A figure in whole dollars stands for an amount within half a dollar of it, to the cent within half a cent, and "under $1"
    // for one under a dollar either way.
    static bool MoneyHolds(DrawnMoney drawn, decimal result) =>
        drawn.Within == 1m ? Math.Abs(result) < 1m : Math.Abs(drawn.Amount - result) <= drawn.Within;

    static (decimal Sum, decimal Within)? CostDrawn(Match on)
    {
        var price = ReadMoney(DrawnDollars().Match(on.Groups["price"].Value));
        var toTrade = on.Groups["trade"].Success ? ReadMoney(DrawnDollars().Match(on.Groups["trade"].Value)) : null;

        return (price.Amount + (toTrade?.Amount ?? 0m), price.Within + (toTrade?.Within ?? 0m));
    }

    // The cell, line or tile holding a per cent: from the nearest block opening before it not closed again, to the end of that block.
    static (int From, int To) BlockAround(string html, int start, int end)
    {
        var back = Math.Max(0, start - 4_000);
        var tags = BlockTag().Matches(html[back..start]);
        var depth = 0;
        var from = back;

        for (var at = tags.Count - 1; at >= 0; at--)
        {
            if (tags[at].Groups["close"].Success)
            {
                depth++;
            }
            else if (depth == 0)
            {
                from = back + tags[at].Index;
                break;
            }
            else
            {
                depth--;
            }
        }

        var ahead = html[end..Math.Min(html.Length, end + 4_000)];
        depth = 0;

        foreach (Match tag in BlockTag().Matches(ahead))
        {
            if (!tag.Groups["close"].Success)
            {
                depth++;
            }
            else if (depth == 0)
            {
                return (from, end + tag.Index);
            }
            else
            {
                depth--;
            }
        }

        return (from, end + ahead.Length);
    }

    // The cost a table row draws in its cost cell, as plain words, where the per cent stands in a row that has one.
    static string? RowCost(string html, int at)
    {
        var row = html.LastIndexOf("<tr", at, StringComparison.Ordinal);
        var closed = html.LastIndexOf("</tr>", at, StringComparison.Ordinal);

        if (row < 0 || closed > row)
        {
            return null;
        }

        var ends = html.IndexOf("</tr>", at, StringComparison.Ordinal);
        var cell = CostCellDrawn().Match(html[row..(ends < 0 ? html.Length : ends)]);

        return cell.Success ? Plain(cell.Groups["drawn"].Value).Replace("+ ", " and ", StringComparison.Ordinal) : null;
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
            ?? (here.InFull == there.InFull ? null : $"its per cent reads \"{here.Words}\" here and \"{there.Words}\" there");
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

    [GeneratedRegex("(?<under>under \\$1\\b)|(?<sign>[+\\-\u2212])?\\$(?<at>\\d{1,3}(?:,\\d{3})+(?:\\.\\d{2})?|\\d+(?:\\.\\d{2})?)(?![\\d.,]*\\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DrawnDollars();

    [GeneratedRegex("\\bon\\s+(?<price>\\$[\\d,]+(?:\\.\\d{2})?)(?:\\s+and\\s+(?<trade>under \\$1|\\$[\\d,]+(?:\\.\\d{2})?)\\s+to trade)?", RegexOptions.CultureInvariant)]
    private static partial Regex OnCost();

    [GeneratedRegex("<(?<close>/)?(?:td|th|dd|dt|li|div|p|tr|article|section|aside)\\b[^>]*>", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex BlockTag();

    [GeneratedRegex("<td\\b[^>]*\\bdata-cost=\"[^\"]*\"[^>]*>(?<drawn>.*?)</td>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex CostCellDrawn();
}
