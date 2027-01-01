using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// The strategies' own market checks of one night as its rows store them: the shares of stocks over their 200-day average they read, the
// index's own and, where a rule reads it, the S&P 500's, and each strategy that checks, whether it let the strategy buy and the level it
// needs.
public sealed record StoredMarketChecks(IReadOnlyList<double> Shares, IReadOnlyList<StrategyCheck> Checks);

// The market check's box at the top of Plans held to the strategies' own checks on the page's night, read off the store apart from the
// page's own path and off the box's words as a reader has them: how many of those that check can buy, each one that can't named with the
// level it needs, none named that can, and the share of stocks it reads.
// see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
public static partial class SiteSweep
{
    public const int MarketBoxAssertions = 1;

    static readonly Regex MarketBoxDrawn = new("<button[^>]*data-glance=\"market\"[^>]*>(?<box>.*?)</button>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    static readonly Regex MarketBoxHead = new("<span class=\"g-v[^\"]*\">(?<head>.*?)</span>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    static readonly Regex MarketBoxWords = new("<span class=\"g-s market-line\"[^>]*>(?<words>.*?)</span>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    static readonly Regex PageNightOf = new("<span class=\"night-picker[^\"]*\" data-route=\"[^\"]*\" data-night=\"(?<night>\\d{4}-\\d{2}-\\d{2})\"", RegexOptions.CultureInvariant);

    static readonly Regex CanBuyOf = new("(?:(?<all>all)|(?<none>none|neither) of the|(?<some>\\d+) of the) (?<of>\\d+) strategies that check can buy", RegexOptions.CultureInvariant);

    // How many can buy and out of how many, as the box's own head says it, in figures or in words; none where it says no count.
    static (int Can, int Of)? CountSaid(string head) => head switch
    {
        MarketCheckSaid.NoneChecks => (0, 0),
        _ when head.EndsWith("both strategies that check can buy", StringComparison.Ordinal) => (2, 2),
        _ when head.EndsWith("the one strategy that checks can buy", StringComparison.Ordinal) => (1, 1),
        _ when head.EndsWith("the one strategy that checks can't buy", StringComparison.Ordinal) => (0, 1),
        _ when CanBuyOf.Match(head) is { Success: true } counted && int.Parse(counted.Groups["of"].Value, CultureInfo.InvariantCulture) is var of =>
            (counted.Groups["all"].Success ? of : counted.Groups["none"].Success ? 0 : int.Parse(counted.Groups["some"].Value, CultureInfo.InvariantCulture), of),
        _ => null,
    };

    static readonly Regex NeedOf = new("\\bneeds? (?:at least )?(?<level>\\d+(?:\\.\\d+)?)%", RegexOptions.CultureInvariant);

    static readonly Regex ShareOf = new("(?<share>\\d+(?:\\.\\d+)?)% of ", RegexOptions.CultureInvariant);

    static readonly Regex HomeOn = new("<section class=\"home\" data-universe=\"(?<index>\\d+)\" data-night=\"(?<night>\\d{4}-\\d{2}-\\d{2})\"", RegexOptions.CultureInvariant);

    static readonly Regex HomeHeadlineOf = new("<h2>A (?<word>healthy|mixed|weak) market:", RegexOptions.CultureInvariant);

    static readonly Regex HomeTrendOf = new("data-signal=\"trend\"[^>]*>.*?<span class=\"home-word[^\"]*\">(?<word>[^<]+)</span>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    static readonly Regex RunWordOf = new("<div class=\"market-picture\" data-session=\"(?<night>\\d{4}-\\d{2}-\\d{2})\"[^>]*><p class=\"mp-label\">A (?<word>[a-z]+) market</p>", RegexOptions.CultureInvariant);

    // The word a head or a tile opens on, none where it opens on no word for the market.
    static string? WordOf(string said) => said.Split(':', ' ')[0].ToLowerInvariant() is MarketLabel.Healthy or MarketLabel.Mixed or MarketLabel.Weak ? said.Split(':', ' ')[0].ToLowerInvariant() : null;

    // What a page calls the market of its night, each place it says it: Home's headline and its tile, Plans' box and the Run page's
    // picture, which is the S&P 500's.
    public static IEnumerable<(string Index, string Night, string Word)> MarketWordsSaid(string html, string index)
    {
        if (HomeOn.Match(html) is { Success: true } home && Universes.Offered.FirstOrDefault(one => one.Word == home.Groups["index"].Value) is { } own)
        {
            foreach (var word in new[] { HomeHeadlineOf.Match(html) is { Success: true } said ? said.Groups["word"].Value : null, HomeTrendOf.Match(html) is { Success: true } tile ? WordOf(tile.Groups["word"].Value) : null }.OfType<string>())
            {
                yield return (own.Name, home.Groups["night"].Value, word);
            }
        }

        if (MarketBoxDrawn.Match(html) is { Success: true } box && PageNightOf.Match(html) is { Success: true } night && WordOf(Plain(MarketBoxHead.Match(box.Groups["box"].Value).Groups["head"].Value)) is { } boxed)
        {
            yield return (index, night.Groups["night"].Value, boxed);
        }

        if (RunWordOf.Match(html) is { Success: true } run)
        {
            yield return (Universes.Large.Name, run.Groups["night"].Value, run.Groups["word"].Value);
        }
    }

    // The nights two pages call by different words, one line a night, each naming a page that says each word; and how many nights
    // any page named.
    // see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
    public static (IReadOnlyList<(Drawn Page, string Words)> Apart, int Nights) MarketWordsApart(IEnumerable<Drawn> pages)
    {
        var nights = pages
            .SelectMany(page => MarketWordsSaid(page.Html, page.Index).Select(said => (Page: page, said.Index, said.Night, said.Word)))
            .GroupBy(said => (said.Index, said.Night))
            .ToArray();

        return (
            [
                .. nights
                    .Where(night => night.Select(said => said.Word).Distinct(StringComparer.Ordinal).Count() > 1)
                    .Select(night => (night.First().Page, $"the {night.Key.Index}'s market of {night.Key.Night} is called {string.Join(" and ", night.DistinctBy(said => said.Word, StringComparer.Ordinal).Select(said => $"{said.Word} on {NameOf(said.Page.Address)}"))}")),
            ],
            nights.Length);
    }

    public static bool DrawsTheMarketBox(string html) => html.Contains("data-glance=\"market\"", StringComparison.Ordinal);

    public static DateOnly? NightOfThePage(string html) =>
        PageNightOf.Match(html) is { Success: true } held ? DateOnly.ParseExact(held.Groups["night"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;

    public static IEnumerable<string> MarketBoxFaults(string html, StoredMarketChecks stored)
    {
        if (MarketBoxDrawn.Match(html) is not { Success: true } drawn)
        {
            yield break;
        }

        var box = drawn.Groups["box"].Value;
        var head = Plain(MarketBoxHead.Match(box).Groups["head"].Value);
        var sentences = Regex.Split(Plain(MarketBoxWords.Match(box).Groups["words"].Value), "(?<=\\.) ");
        var can = stored.Checks.Count(check => check.CanBuy);

        // The count and what it is out of.
        if (CountSaid(head) is not { } counted)
        {
            yield return $"the market check's box says '{head}', which names no count of the strategies that can buy";
        }
        else if (counted != (can, stored.Checks.Count))
        {
            yield return $"the market check's box says {counted.Can} of {counted.Of} strategies can buy, and that night's own checks let {can} of {stored.Checks.Count} buy";
        }

        // The market's word, by the one rule off the share the box reads and the checks.
        // see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
        var words = (stored.Shares.Count == 0 ? [null] : stored.Shares.Cast<double?>()).Select(share => MarketLabel.Of(share, can, stored.Checks.Count)).Distinct(StringComparer.Ordinal).ToArray();

        if (stored.Checks.Count > 0 && WordOf(head) is { } called && !words.Contains(called, StringComparer.Ordinal))
        {
            yield return $"the market check's box calls the market {called}, and that night's own share and checks make it {string.Join(" or ", words)}";
        }

        // Each strategy that can't buy is named as one, and none that can.
        foreach (var check in stored.Checks)
        {
            var name = StrategyNames.Of(check.Strategy);
            var shut = sentences.Any(sentence => sentence.Contains(name, StringComparison.Ordinal) && (sentence.Contains("can't buy", StringComparison.Ordinal) || sentence.Contains("so they wait", StringComparison.Ordinal) || sentence.Contains("so it waits", StringComparison.Ordinal)));

            if (shut == check.CanBuy)
            {
                yield return check.CanBuy
                    ? $"the market check's box says {name} can't buy, and its own check let it buy"
                    : $"the market check's box does not say {name} can't buy, and its own check closed it";
            }

            // The level a sentence gives a strategy is that strategy's own, and one that can't buy is given its level.
            string[] levels = [.. sentences.Where(sentence => sentence.Contains(name, StringComparison.Ordinal)).SelectMany(sentence => NeedOf.Matches(sentence)).Select(level => level.Groups["level"].Value)];
            var own = check.Needs is { } needs ? (needs * 100).ToString("0.#", CultureInfo.InvariantCulture) : null;

            foreach (var level in levels.Where(level => level != own))
            {
                yield return $"the market check's box says {name} needs {level}%, and its own check needs {(own is null ? "no share" : own + "%")}";
            }

            if (!check.CanBuy && own is not null && levels.Length == 0)
            {
                yield return $"the market check's box gives no level for {name}, which can't buy and needs {own}%";
            }
        }

        // The share of stocks, drawn to a tenth and a tenth lower where it would round up to a level it stands under.
        if (stored.Shares.Count > 0
            && (ShareOf.Match(string.Join(" ", sentences)) is not { Success: true } read || stored.Shares.All(share => Math.Abs(double.Parse(read.Groups["share"].Value, CultureInfo.InvariantCulture) - (share * 100)) > 0.1001)))
        {
            yield return FormattableString.Invariant($"the market check's box does not say the {stored.Shares[0] * 100:0.0}% of stocks above their 200-day average its strategies' own checks read");
        }
    }
}

public sealed partial class ReadApi
{
    // One answer of a strategy's rows on a night holds its market check, one answer for every stock: the first by the strategy's own
    // order, a stock it lists before one it does not.
    const string LargeMarketCheckOn = @"
        SELECT gates FROM gate_result
        WHERE session_date = $on AND gates IS NOT NULL
        LIMIT 1;
    ";

    const string FamilyMarketCheckOn = @"
        SELECT gates FROM family_result
        WHERE session_date = $on AND family = $family
        ORDER BY place IS NULL, place, ticker
        LIMIT 1;
    ";

    const string IndexMarketCheckOn = @"
        SELECT gates FROM index_family_result
        WHERE index_code = $index AND session_date = $on AND family = $family AND gates IS NOT NULL
        ORDER BY place IS NULL, place, ticker
        LIMIT 1;
    ";

    // Each strategy's own market check on an index's night, none where the night's rows store no check of any. One whose rule reads no
    // market check stores neither a share nor a level, and is not one that checks.
    // see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
    public async Task<StoredMarketChecks?> StrategyChecksAsync(string index, DateOnly on)
    {
        await using var connection = Open();

        var checks = new List<StrategyCheck>();
        var shares = new List<double>();
        var stored = false;

        foreach (var family in new[] { SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name })
        {
            await using var command = connection.CreateCommand();

            command.CommandText = index != Web.App.Universes.Large.Code ? IndexMarketCheckOn : family == SetupFamilies.Pullback ? LargeMarketCheckOn : FamilyMarketCheckOn;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);
            command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            if (await command.ExecuteScalarAsync() is not string held || FamilyRule.GatesOf(held).FirstOrDefault(gate => gate.Name == FamilyRule.Market) is not { } market)
            {
                // On the large caps the filter's own check stands for a strategy that stored no answer that night.
                if (index == Web.App.Universes.Large.Code && checks is [{ Strategy: SetupFamilies.Pullback } filter, ..])
                {
                    checks.Add(filter with { Strategy = family });
                }

                continue;
            }

            double? Read(string key) => market.Values.TryGetValue(key, out var value) && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var figure) ? figure : null;

            stored = true;

            if (Read("breadth") is null && Read("floor") is null)
            {
                continue;
            }

            if (Read("breadth") is { } share)
            {
                shares.Add(share);
            }

            checks.Add(new StrategyCheck(family, market.Passed, Read("floor")));
        }

        return stored ? new StoredMarketChecks(shares, checks) : null;
    }
}
