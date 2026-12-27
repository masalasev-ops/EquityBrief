using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A stock's pages held to the night's record of every plan's state on all three indices: every plan inside its window, an
// order still waiting or a trade still held, is drawn on its stock's chart page with the record's state and words, and no
// page says it has no plan where the record holds one. Each one missing or drawn otherwise is named with its stock, its page
// and the record's words.
// see: Every plan's state is stored by the night, and every page reads it from that record alone
public static partial class SiteSweep
{
    // The stocks the record holds a plan or trade of on any index, each one's chart page swept whether or not a list links it.
    public static IReadOnlyList<string> RecordedStocks(IEnumerable<OrderStatusBook> books) =>
        [.. books.SelectMany(book => book.States).Select(state => state.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    // Whether a state is inside its window: an order still waiting for its price or a trade still held.
    public static bool InWindow(OrderStatus state) =>
        state.Kind is OrderStatus.Waiting or OrderStatus.Bought || state is { Kind: OrderStatus.NotRecorded };

    // The stock a chart page draws, from its address.
    public static string? ChartTicker(string address)
    {
        var path = Web.Cloudflare.SiteCopy.PathOf(address);

        return path.StartsWith(SinglePageApp.ChartRoute, StringComparison.Ordinal) && path.Length > SinglePageApp.ChartRoute.Length
            ? Uri.UnescapeDataString(path[SinglePageApp.ChartRoute.Length..].Split('/')[0])
            : null;
    }

    // Each plan inside its window the record holds of the stock that its chart page does not draw with the record's state and
    // words, and the page's line saying it has none where the record holds one; and each card it draws of a version of the picker
    // kept on paper, which the picker's own pages alone draw.
    // see: A stock's page draws the rules' trades and the AI stock picker's running version alone
    public static IEnumerable<string> PlansDrawn(string ticker, string html, OrderStatusBook book)
    {
        foreach (var kept in book.States.Where(state => state.Ticker == ticker && StockPlans.KeptBeside(state)))
        {
            if (CardOf(html, WebUtility.HtmlEncode(OrderStatuses.Key(kept.Who, kept.Ticker, kept.Listed))) is not null)
            {
                yield return $"{ticker}: it draws a card of {kept.Who}'s plan placed {kept.Listed.ToString("d MMM", CultureInfo.InvariantCulture)}, a version kept on paper that the picker's own pages alone draw";
            }
        }

        OrderStatus[] live = [.. StockPlans.OnAStocksPage(book).States.Where(state => state.Ticker == ticker && InWindow(state))];

        if (live.Length == 0)
        {
            yield break;
        }

        if (html.Contains(MarkRenderer.NoLivePlan, StringComparison.Ordinal))
        {
            yield return string.Create(CultureInfo.InvariantCulture, $"{ticker}: the page says \"{MarkRenderer.NoLivePlan}\" while the record holds {live.Length} {(live.Length == 1 ? "plan" : "plans")}: {string.Join("; ", live.Select(state => state.Who + ", " + state.Words))}");

            yield break;
        }

        foreach (var state in live)
        {
            var key = WebUtility.HtmlEncode(OrderStatuses.Key(state.Who, state.Ticker, state.Listed));
            var placed = state.Listed.ToString("d MMM", CultureInfo.InvariantCulture);
            var card = CardOf(html, key);

            // A line of the plan's shares names its order too, and draws nothing of the state it is in.
            if (card is null && !Regex.IsMatch(html, "data-state=\"[^\"]*\" data-key=\"" + Regex.Escape(key) + "\"", RegexOptions.CultureInvariant))
            {
                yield return $"{ticker}: {state.Who}'s plan placed {placed} is not drawn; the record says \"{state.Words}\"";

                continue;
            }

            // A buy several accounts hold alike is drawn once, each other account named on a line of its own beneath it.
            if (card is null)
            {
                continue;
            }

            // A trade's buy is drawn as a row, its label the sentence's first word and its words the rest.
            var said = Regex.Match(card, "(?:<dt>(?<label>[^<]*)</dt><dd|<p class=\"sk-words\") data-words>(?<words>.*?)</(?:dd|p)>", RegexOptions.Singleline | RegexOptions.CultureInvariant);
            var drawn = WebUtility.HtmlDecode(said.Groups["label"].Success ? said.Groups["label"].Value + " " + said.Groups["words"].Value : said.Groups["words"].Value);

            if (!string.Equals(drawn, state.Words, StringComparison.Ordinal))
            {
                yield return drawn.Length == 0
                    ? $"{ticker}: {state.Who}'s plan placed {placed} is drawn with no words; the record says \"{state.Words}\""
                    : $"{ticker}: {state.Who}'s plan placed {placed} is drawn \"{drawn}\"; the record says \"{state.Words}\"";
            }
        }
    }

    // The card a stock's page draws a plan in, by its key, none where no card carries it.
    static string? CardOf(string html, string key)
    {
        var marked = html.IndexOf("data-key=\"" + key + "\"", StringComparison.Ordinal);

        while (marked >= 0)
        {
            var open = html.LastIndexOf('<', marked);

            if (open >= 0 && html.AsSpan(open).StartsWith("<article class=\"sk-plan", StringComparison.Ordinal))
            {
                var close = html.IndexOf("</article>", marked, StringComparison.Ordinal);

                return close < 0 ? html[open..] : html[open..close];
            }

            marked = html.IndexOf("data-key=\"" + key + "\"", marked + 1, StringComparison.Ordinal);
        }

        return null;
    }
}
