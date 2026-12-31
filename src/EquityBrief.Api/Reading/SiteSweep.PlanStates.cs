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
        [.. books.SelectMany(book => book.WithTheShared().States).Select(state => state.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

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

    // Each link of a page that opens a stock's page at one of its plans or trades, with the word it names it by, each once.
    public static IReadOnlyList<(string Link, string Plan)> PlanLinks(string html) =>
    [
        .. PlanLinkMark().Matches(html)
            .Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value))
            .Select(link => (Link: link, Plan: Regex.Match(link, "[?&]" + MarkRenderer.PlanKey + "=(?<plan>[^&]*)", RegexOptions.CultureInvariant)))
            .Where(one => one.Plan.Success)
            .Select(one => (one.Link, Uri.UnescapeDataString(one.Plan.Groups["plan"].Value)))
            .Distinct(),
    ];

    // Whether a stock's page stands open on the tab a plan's card is under, one account alone drawing no tabs: none where the page
    // draws no such card.
    public static bool? OpenAt(string html, string plan)
    {
        var card = html.IndexOf("data-plan-card=\"" + WebUtility.HtmlEncode(plan) + "\"", StringComparison.Ordinal);
        var tab = card < 0 ? -1 : html.LastIndexOf("<div class=\"sk-acct\"", card, StringComparison.Ordinal);

        return tab < 0 ? null : !html[tab..html.IndexOf('>', tab)].EndsWith(" hidden", StringComparison.Ordinal);
    }

    // Every link to a stock's page at one of its plans or trades held to the page it opens: the stock's page as drawn, which holds every
    // account's cards, and where that one's tab is not the one it opens on by itself, the page the address with its name opens, asked
    // once. A pick that came to no trade is a row of the times it qualified and has no tab to open.
    // see: A trade's link opens the page of the account that holds it, at that trade
    static async Task<(IReadOnlyList<SiteSweepFinding> Found, int Made)> PlansOpenedAsync(IReadOnlyList<Drawn> pages, IReadOnlyDictionary<string, Drawn> drawn, bool every, Func<string, Task<(int Status, string Body)>> asked)
    {
        var found = new List<SiteSweepFinding>();
        var answers = new Dictionary<string, string?>(StringComparer.Ordinal);
        var made = 0;

        foreach (var page in pages.Where(page => page.Status == 200))
        {
            foreach (var (link, plan) in PlanLinks(page.Html))
            {
                var stock = Web.Cloudflare.SiteCopy.Canonical(link);
                var there = drawn.GetValueOrDefault(stock);

                if (there is not { Status: 200 } && !every)
                {
                    continue;
                }

                if (!answers.TryGetValue(stock + "|" + plan, out var wrong))
                {
                    answers[stock + "|" + plan] = wrong = await WrongAsync(there, link, plan);
                }

                made++;

                if (wrong is not null)
                {
                    found.Add(Finding(page, SiteSweepResult.Links, $"it links to {ChartTicker(link)}'s page at \"{plan}\", {wrong}"));
                }
            }
        }

        return (found, made);

        async Task<string?> WrongAsync(Drawn? there, string link, string plan)
        {
            if (there is not { Status: 200 })
            {
                return "which was not drawn";
            }

            if (OpenAt(there.Html, plan) is not { } open)
            {
                return there.Html.Contains("data-plan-of=\"" + WebUtility.HtmlEncode(plan) + "\"", StringComparison.Ordinal) ? null : "which draws no such order or trade";
            }

            return open || SinglePageApp.ServerRouteOf(link) is { } route && await asked(route) is { Status: 200, Body: var body } && OpenAt(body, plan) == true
                ? null
                : "which opens on another account's tab";
        }
    }

    [GeneratedRegex("\\bhref=\"(?<href>#/(?:chart|name)/[^\"]*[?&;]plan=[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex PlanLinkMark();

    // Each plan inside its window the record holds of the stock that its chart page does not draw with the record's state and
    // words, a comparison account's and the shared account's under their tabs as any other's, and the page's line saying it has none where
    // the record holds one.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    public static IEnumerable<string> PlansDrawn(string ticker, string html, OrderStatusBook book)
    {
        OrderStatus[] live = [.. StockPlans.WithATab(book).WithTheShared().States.Where(state => state.Ticker == ticker && InWindow(state))];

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
            if (card is null)
            {
                yield return $"{ticker}: {state.Who}'s plan placed {placed} is not drawn; the record says \"{state.Words}\"";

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
