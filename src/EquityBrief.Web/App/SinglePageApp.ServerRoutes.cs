namespace EquityBrief.Web.App;

// The server route the shell's script asks for when it opens an address of the app, read as its show() reads it: the old
// addresses moved first, then each screen's fragment with the address's query. An address the script answers with Plans and a
// line saying what was asked for answers null here, as does anything that is not an address of the app.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public sealed partial class SinglePageApp
{
    // An address as the app opens it: an old one as the page that holds it now, and any other as it stands.
    public static string Opened(string address)
    {
        var (path, query) = OpenedAt(address);

        return query.Length > 0 ? path + "?" + query : path;
    }

    static (string Path, string Query) OpenedAt(string address)
    {
        var cut = address.IndexOf('?', StringComparison.Ordinal);
        var path = cut < 0 ? address : address[..cut];
        var query = cut < 0 ? string.Empty : address[(cut + 1)..];

        if (path is JudgeOldRoute or OldPickerTabRoute)
        {
            path = PickerTabRoute;
        }
        else if (path == OldPickerTradesRoute)
        {
            path = PickerTradesRoute;
        }
        else if (path.StartsWith(JudgeNightRoute, StringComparison.Ordinal) && path != PickerTradesRoute && path != PickerLearnsRoute && path != PickerNightsRoute && path != PickerChangedRoute)
        {
            query = (query.Length > 0 ? query + "&" : string.Empty) + JudgeTradesLink.NightKey + "=" + Uri.EscapeDataString(path[JudgeNightRoute.Length..]);
            path = PickerNightsRoute;
        }
        else if (path == OldTonightRoute)
        {
            path = TonightRoute;
        }
        else if (path.StartsWith(Marks.MarkRenderer.OldPlanRoute, StringComparison.Ordinal))
        {
            path = Marks.MarkRenderer.PlanRoute + path[Marks.MarkRenderer.OldPlanRoute.Length..];
        }

        return PaperMoved(path, query);
    }

    public static string? ServerRouteOf(string address)
    {
        if (!address.StartsWith('#'))
        {
            return null;
        }

        var (path, query) = OpenedAt(address);
        var asked = query.Length > 0 ? "?" + query : string.Empty;

        return PaperServerRoute(path, asked) ?? path switch
        {
            ReachedRoute => "/screens/reached" + asked,
            PaperChangedRoute => PaperChangedScreen + asked,
            SharedRoute => SharedScreen + asked,
            RunningRoute => RunningScreen + asked,
            OlderRoute => OlderScreen + asked,
            WorthRoute => WorthScreen,
            PickerChangedRoute => PickerChangedScreen + asked,
            PickerTabRoute => "/screens/judge" + asked,
            PickerTradesRoute => "/screens/judge-trades" + asked,
            PickerNightsRoute => "/screens/judge-nights" + asked,
            PickerLearnsRoute => "/screens/picker-learns" + asked,
            "#" or HomeRoute => "/screens/home" + asked,
            _ when path.StartsWith(HomeNightRoute, StringComparison.Ordinal) => "/screens/home/" + Uri.EscapeDataString(Uri.UnescapeDataString(path[HomeNightRoute.Length..])) + asked,
            _ when path.StartsWith(Marks.MarkRenderer.PlanRoute, StringComparison.Ordinal) => "/screens/tonight" + PlansShared(query),
            TonightRoute => "/screens/tonight" + asked,
            _ when path.StartsWith(NightRoute, StringComparison.Ordinal) => "/screens/tonight/" + Uri.EscapeDataString(Uri.UnescapeDataString(path[NightRoute.Length..])) + asked,
            _ when path.StartsWith(RunRoute, StringComparison.Ordinal) => "/screens/run/" + Uri.EscapeDataString(Uri.UnescapeDataString(path[RunRoute.Length..])) + asked,
            _ when path.StartsWith(UniverseRoute, StringComparison.Ordinal) => "/screens/universe" + asked,
            LedgerRoute => "/screens/ledger" + asked,
            HistoryRoute => "/screens/history" + asked,
            WinnersRoute => WinnersScreen + asked,
            MarkingRoute => "/screens/marking",
            CaseRoute => "/screens/loop/case" + asked,
            ReviewRoute => "/screens/loop/review" + asked,
            LoopRoute => "/screens/loop" + asked,
            _ when path.StartsWith(ChartRoute, StringComparison.Ordinal) => "/screens/chart/" + Uri.EscapeDataString(Uri.UnescapeDataString(path[ChartRoute.Length..])) + asked,
            _ when path.StartsWith(NameRoute, StringComparison.Ordinal) => NameServerRoute(path[NameRoute.Length..], asked),
            ResearchedRoute => "/screens/researched" + asked,
            WatchRoute => "/screens/watch",
            QueueRoute => "/screens/queue" + asked,
            _ => null,
        };
    }

    // Every plan's address reads the one drawing of the plans on its index, which the shell marks the plan and its list on.
    // see: Every plan's address shares one drawing of the plans on its index, the plan named marked in the browser
    static string PlansShared(string query) =>
        query.Split('&').FirstOrDefault(pair => pair.StartsWith(Universes.Query + "=", StringComparison.Ordinal)) is { Length: > 0 } index ? "?" + index : string.Empty;

    // A name alone is the stock's one page, and a name and a date is that evening's page.
    static string NameServerRoute(string named, string query)
    {
        var cut = named.IndexOf('/', StringComparison.Ordinal);
        var ticker = Uri.EscapeDataString(Uri.UnescapeDataString(cut < 0 ? named : named[..cut]));

        return cut < 0
            ? "/screens/chart/" + ticker + query
            : "/screens/name/" + ticker + "/" + Uri.EscapeDataString(Uri.UnescapeDataString(named[(cut + 1)..]));
    }
}
