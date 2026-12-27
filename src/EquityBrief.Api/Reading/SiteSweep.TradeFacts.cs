using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// One order or trade stands on Plans, its stock's page, Orders, Accounts, Home and the picker's trades, and each is held here to
// the one record of it: the stop, the take-profit, the shares and the cost read as the page draws them, out of the element
// marked as holding each inside the element naming the trade.
// see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
public static partial class SiteSweep
{
    // A figure a page draws of a trade: the trade's key, what the figure is, and the words drawn in its place.
    public sealed record DrawnFact(string Key, string Fact, string Words);

    static readonly HashSet<string> NeverClosed = new(StringComparer.Ordinal) { "area", "br", "col", "hr", "img", "input", "link", "meta", "source", "wbr" };

    public static IEnumerable<string> TradeFacts(string html, OrderStatusBook book)
    {
        var states = book.States.ToLookup(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal);

        foreach (var (key, fact, words) in FactsDrawn(html).Distinct())
        {
            if (states[key].FirstOrDefault() is not { } own || own.Kind is not (OrderStatus.Waiting or OrderStatus.Bought or OrderStatus.Sold))
            {
                continue;
            }

            var what = own.Kind switch { OrderStatus.Waiting => "waiting order", OrderStatus.Bought => "open trade", _ => "sold trade" };
            var named = FormattableString.Invariant($"the {what} {own.Ticker} of {own.Listed:yyyy-MM-dd}, {own.Who}");

            string? Differs(string said, string? drawn, string? record) =>
                drawn == record ? null : $"{named} is drawn with its {said} at {drawn ?? "none"}, and its account says {record ?? "none"}";

            // A trade sold already keeps the stop its walk sold it under, which its page may draw as the one it was bought with.
            if (fact == SinglePageApp.StopFact && own.Kind != OrderStatus.Sold)
            {
                if (Differs("stop", DollarsIn(words), As(own.Stop, words)) is { } stop)
                {
                    yield return stop;
                }
            }
            else if (fact == SinglePageApp.TakeProfitFact && own.Kind != OrderStatus.Sold)
            {
                if (Differs("take-profit", DollarsIn(words), As(own.TakeProfit, words)) is { } take)
                {
                    yield return take;
                }
            }

            if (fact is SinglePageApp.SharesFact or SinglePageApp.MoneyFact)
            {
                if (Differs("shares", SharesIn(new DrawnFact(key, fact, words)), own.Shares?.ToString("#,0", CultureInfo.InvariantCulture)) is { } shares)
                {
                    yield return shares;
                }
            }

            // What a sold trade's line states beside its shares is what it made, which is no cost.
            if (fact == SinglePageApp.CostFact || (fact == SinglePageApp.MoneyFact && own.Kind != OrderStatus.Sold))
            {
                if (CostOf(own) is { } paid && Differs("cost", DollarsIn(words), As(paid, words)) is { } cost)
                {
                    yield return cost;
                }
            }
        }
    }

    // What a trade cost: its shares at the price paid, or for an order still waiting the cost its account sized it at.
    static decimal? CostOf(OrderStatus own) =>
        own.Kind == OrderStatus.Waiting
            ? own.Money is { } money && DollarFigure().Match(money) is { Success: true } sized ? decimal.Parse(sized.Groups["at"].Value, NumberStyles.Number, CultureInfo.InvariantCulture) : null
            : own is { Shares: { } shares, Paid: { } paid } ? shares * paid : null;

    // The shares a drawn figure states: the count itself where it is the shares, and the one before the word where it is a line of money;
    // none for any other figure.
    public static string? SharesIn(DrawnFact drawn) => drawn.Fact switch
    {
        SinglePageApp.SharesFact => Counted(CountIn().Match(drawn.Words)),
        SinglePageApp.MoneyFact => Counted(CountOfShares().Match(drawn.Words)),
        _ => null,
    };

    static string? Counted(Match match) => match.Success ? match.Groups["count"].Value : null;

    static string? DollarsIn(string words) => DollarFigure().Match(words) is { Success: true } match ? "$" + match.Groups["at"].Value : null;

    // The record's figure to the decimals the page draws its own in, so a price is never found to differ by its rounding.
    static string? As(decimal? figure, string words)
    {
        if (figure is not { } own)
        {
            return null;
        }

        var decimals = DollarFigure().Match(words) is { Success: true } match ? match.Groups["at"].Value.Split('.') is { Length: 2 } parts ? parts[1].Length : 0 : 2;

        return "$" + Math.Round(own, decimals, MidpointRounding.AwayFromZero).ToString(decimals == 0 ? "#,0" : "#,0." + new string('0', decimals), CultureInfo.InvariantCulture);
    }

    // Every marked figure of a page with the key of the nearest element around it naming a trade; one no element names is another
    // account's and held to nothing.
    public static IEnumerable<DrawnFact> FactsDrawn(string html)
    {
        if (!html.Contains("data-fact=\"", StringComparison.Ordinal))
        {
            yield break;
        }

        var open = new List<(string Tag, string? Key, string? Fact, int From)>();

        foreach (Match tag in AnyTag().Matches(html))
        {
            var name = tag.Groups["tag"].Value;

            if (!tag.Groups["close"].Success)
            {
                if (NeverClosed.Contains(name) || tag.Groups["attrs"].Value.EndsWith('/'))
                {
                    continue;
                }

                var attributes = tag.Groups["attrs"].Value;

                open.Add((
                    name,
                    KeyNamed().Match(attributes) is { Success: true } key ? WebUtility.HtmlDecode(key.Groups["key"].Value) : null,
                    FactNamed().Match(attributes) is { Success: true } fact ? fact.Groups["fact"].Value : null,
                    tag.Index + tag.Length));

                continue;
            }

            var at = open.FindLastIndex(one => one.Tag == name);

            if (at < 0)
            {
                continue;
            }

            if (open[at].Fact is { } marked && open.Take(at + 1).LastOrDefault(one => one.Key is not null).Key is { } of)
            {
                yield return new DrawnFact(of, marked, Plain(html[open[at].From..tag.Index]));
            }

            open.RemoveRange(at, open.Count - at);
        }
    }

    [GeneratedRegex("<(?<close>/)?(?<tag>[a-z][a-z0-9]*)\\b(?<attrs>[^<>]*)>", RegexOptions.CultureInvariant)]
    private static partial Regex AnyTag();

    [GeneratedRegex("\\bdata-key=\"(?<key>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex KeyNamed();

    [GeneratedRegex("\\bdata-fact=\"(?<fact>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex FactNamed();

    [GeneratedRegex("\\$(?<at>\\d+(?:,\\d{3})*(?:\\.\\d+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex DollarFigure();

    [GeneratedRegex("(?<count>\\d+(?:,\\d{3})*)", RegexOptions.CultureInvariant)]
    private static partial Regex CountIn();

    [GeneratedRegex("(?<count>\\d+(?:,\\d{3})*) shares?\\b", RegexOptions.CultureInvariant)]
    private static partial Regex CountOfShares();
}
