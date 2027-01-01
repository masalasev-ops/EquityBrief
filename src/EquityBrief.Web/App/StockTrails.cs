using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// The trail at the top of a stock's page: the page its address says it was opened from, as the menu names it, a page inside a
// group after the group's own, and what of that page was shown, each with the address that opens it again. The shell puts where a
// link to a stock was pressed into the address, so every list and card on the site opens the same page and none states a trail.
// see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
public static class StockTrails
{
    // The pages of one name, each by its route.
    static readonly (string Route, string Words)[] Pages =
    [
        (SinglePageApp.ReachedRoute, SinglePageApp.ReachedEntry),
        (SinglePageApp.WatchRoute, "Watch list"),
        (SinglePageApp.QueueRoute, "Queue"),
        (SinglePageApp.ResearchedRoute, "Researched"),
        (SinglePageApp.LedgerRoute, "Ledger"),
        (SinglePageApp.HistoryRoute, "History"),
        (SinglePageApp.WinnersRoute, SinglePageApp.WinnersEntry),
        (SinglePageApp.LoopRoute, "Improvement loop"),
    ];

    // The filters of Plans as its trail names them.
    static readonly (string List, string Words)[] Filters =
    [
        (PlanEntryView.New, MarkRenderer.NewWords),
        (PlanEntryView.Waiting, "Waiting to buy"),
        (PlanEntryView.Held, "Already held"),
        (PlanEntryView.BoughtToday, "Bought today"),
    ];

    public static IReadOnlyList<(string Words, string Href)> Of(string? from)
    {
        if (from is not { Length: > 1 } || !from.StartsWith("#/", StringComparison.Ordinal))
        {
            return [];
        }

        var cut = from.IndexOf('?', StringComparison.Ordinal);
        var path = cut < 0 ? from : from[..cut];
        var query = (cut < 0 ? string.Empty : from[(cut + 1)..]).Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .GroupBy(pair => pair[0], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => Uri.UnescapeDataString(group.First().Length > 1 ? group.First()[1] : string.Empty), StringComparer.Ordinal);
        var kept = query.TryGetValue(Universes.Query, out var index) ? "?" + Universes.Query + "=" + Uri.EscapeDataString(index) : string.Empty;

        if (path == SinglePageApp.HomeRoute || path.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal))
        {
            return [("Home", from)];
        }

        // Plans: the list, then the filter the plan stood on, the address of the plan opened being the way back to both.
        if (path == SinglePageApp.TonightRoute || path.StartsWith(MarkRenderer.PlanRoute, StringComparison.Ordinal) || path.StartsWith(SinglePageApp.NightRoute, StringComparison.Ordinal))
        {
            var plans = (SinglePageApp.PlansEntry, SinglePageApp.TonightRoute + kept);
            var list = Filters.FirstOrDefault(filter => filter.List == query.GetValueOrDefault(MarkRenderer.ListKey)).Words;

            return list is not null ? [plans, (list, from)]
                : path == SinglePageApp.TonightRoute ? [plans]
                : path.StartsWith(SinglePageApp.NightRoute, StringComparison.Ordinal) ? [plans, (path[SinglePageApp.NightRoute.Length..], from)]
                : [plans, ("All", from)];
        }

        if (path == SinglePageApp.UniverseRoute)
        {
            return query.GetValueOrDefault("sector") is { Length: > 0 } sector ? [("Universe", SinglePageApp.UniverseRoute + kept), (sector, from)] : [("Universe", from)];
        }

        if (path.StartsWith(SinglePageApp.PaperRuleRoute, StringComparison.Ordinal))
        {
            return [(SinglePageApp.PaperMenu, SinglePageApp.PaperAccountsRoute + kept), (MarkRenderer.FamilyName(path[SinglePageApp.PaperRuleRoute.Length..].Split('/')[0]), from)];
        }

        foreach (var (route, words) in new[] { (SinglePageApp.PaperOrdersRoute, SinglePageApp.PaperOrdersEntry), (SinglePageApp.PaperChangedRoute, SinglePageApp.ChangedEntry), (SinglePageApp.PaperAccountsRoute, SinglePageApp.PaperAccountsEntry), (SinglePageApp.SharedRoute, SinglePageApp.SharedEntry), (SinglePageApp.RunningRoute, SinglePageApp.RunningEntry), (SinglePageApp.PaperClosedRoute, SinglePageApp.PaperClosedEntry), (SinglePageApp.WorthRoute, SinglePageApp.WorthEntry), (SinglePageApp.PaperMineRoute, SinglePageApp.PaperMineEntry), (SinglePageApp.OlderRoute, SinglePageApp.OlderEntry) })
        {
            if (path == route)
            {
                return [(SinglePageApp.PaperMenu, SinglePageApp.PaperAccountsRoute + kept), (words, from)];
            }
        }

        if (path == SinglePageApp.PickerTabRoute || path.StartsWith(SinglePageApp.PickerTabRoute + "/", StringComparison.Ordinal))
        {
            return path == SinglePageApp.PickerTabRoute ? [("AI stock picker", from)] : [("AI stock picker", SinglePageApp.PickerTabRoute + kept), (path == SinglePageApp.PickerTradesRoute ? "Trades" : path == SinglePageApp.PickerNightsRoute ? SinglePageApp.PickerNightsEntry : path == SinglePageApp.PickerChangedRoute ? SinglePageApp.ChangedEntry : "What it learns", from)];
        }

        if (path.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal))
        {
            return [("Run", from)];
        }

        // Another stock's page, as a peer's link on it opens this one.
        foreach (var stock in new[] { SinglePageApp.ChartRoute, SinglePageApp.NameRoute })
        {
            if (path.StartsWith(stock, StringComparison.Ordinal))
            {
                return [(Uri.UnescapeDataString(path[stock.Length..].Split('/')[0]), path)];
            }
        }

        var page = Pages.FirstOrDefault(one => path == one.Route || path.StartsWith(one.Route + "/", StringComparison.Ordinal));

        return page.Words is null ? [] : [(page.Words, from)];
    }
}
