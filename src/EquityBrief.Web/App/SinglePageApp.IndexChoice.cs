namespace EquityBrief.Web.App;

// The index chosen in the bar, held for the browser's session and carried by every link the app draws to a page that reads
// one. A page that reads none leaves the choice standing, and an address naming an index wins and becomes the choice.
// see: The index chosen in the bar stands for the session and every link to a page that reads one carries it
public sealed partial class SinglePageApp
{
    // The addresses that read an index, whole and by how they begin.
    public static IReadOnlyList<string> IndexRoutes { get; } =
    [
        HomeRoute, TonightRoute, ReachedRoute, LedgerRoute, LoopRoute, CaseRoute, ReviewRoute, ResearchedRoute,
        PickerTabRoute, PickerTradesRoute, PickerNightsRoute, PickerLearnsRoute,
        PaperOrdersRoute, PaperAccountsRoute, PaperMineRoute,
    ];

    public static IReadOnlyList<string> IndexRoutesUnder { get; } =
        [HomeNightRoute, Marks.MarkRenderer.PlanRoute, NightRoute, RunRoute, UniverseRoute, PaperRuleRoute];

    // Where the browser's session keeps the choice.
    public const string IndexKept = "eb-index";

    public static bool ReadsIndex(string address)
    {
        var path = address.IndexOf('?', StringComparison.Ordinal) is var cut and >= 0 ? address[..cut] : address;

        return path is "" or "#" || IndexRoutes.Contains(path) || IndexRoutesUnder.Any(one => path.StartsWith(one, StringComparison.Ordinal));
    }

    // The index an address names, none where it names none or one the menu does not offer.
    public static string? IndexNamed(string address) =>
        (address.IndexOf('?', StringComparison.Ordinal) is var cut and >= 0 ? address[(cut + 1)..] : string.Empty)
            .Split('&')
            .Where(pair => pair.StartsWith(Universes.Query + "=", StringComparison.Ordinal))
            .Select(pair => pair[(Universes.Query.Length + 1)..])
            .FirstOrDefault(word => Universes.Offered.Any(choice => choice.Word == word));

    // An address as the shell opens it with a choice standing: the choice added where the page reads an index and the address
    // names none.
    public static string Carried(string address, string? choice)
    {
        if (choice is null || !ReadsIndex(address) || IndexNamed(address) is not null)
        {
            return address;
        }

        var cut = address.IndexOf('?', StringComparison.Ordinal);
        var path = cut < 0 ? address : address[..cut];
        var kept = (cut < 0 ? string.Empty : address[(cut + 1)..]).Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(pair => !pair.StartsWith(Universes.Query + "=", StringComparison.Ordinal));

        return (path is "" or "#" ? HomeRoute : path) + "?" + string.Join("&", kept.Append(Universes.Query + "=" + choice));
    }

    static string ScriptList(IEnumerable<string> values) => System.Text.Json.JsonSerializer.Serialize(values);

    // The same in the browser, over the addresses the caller draws. A caller defines carries(address): the app opens every
    // address, and the read-only copy only those it holds, whose script names no other. Each link keeps the address it was drawn with, so a choice changed later is carried by it too.
    public static string IndexScript(Func<string, bool>? drawn = null) =>
        $$$"""
        const indexRoutes = {{{ScriptList(IndexRoutes.Where(route => drawn?.Invoke(route) ?? true))}}};
        const indexRoutesUnder = {{{ScriptList(IndexRoutesUnder.Where(route => drawn?.Invoke(route) ?? true))}}};
        const indexWords = {{{ScriptList(Universes.Offered.Select(choice => choice.Word))}}};
        let indexHeld = null;
        try { indexHeld = sessionStorage.getItem('{{{IndexKept}}}'); } catch (error) { }
        function readsIndex(address) {
          const path = address.split('?')[0];
          return path === '' || path === '#' || indexRoutes.includes(path) || indexRoutesUnder.some((one) => path.startsWith(one));
        }
        function indexNamed(address) {
          const cut = address.indexOf('?');
          const word = new URLSearchParams(cut < 0 ? '' : address.slice(cut + 1)).get('{{{Universes.Query}}}');
          return indexWords.includes(word) ? word : null;
        }
        function withIndex(address, word) {
          const cut = address.indexOf('?');
          const path = cut < 0 ? address : address.slice(0, cut);
          const kept = (cut < 0 ? '' : address.slice(cut + 1)).split('&').filter((pair) => pair !== '' && !pair.startsWith('{{{Universes.Query}}}='));
          return (path === '' || path === '#' ? '{{{HomeRoute}}}' : path) + '?' + kept.concat('{{{Universes.Query}}}=' + word).join('&');
        }
        function carried(address) {
          if (!indexWords.includes(indexHeld) || !readsIndex(address) || indexNamed(address)) { return address; }
          const next = withIndex(address, indexHeld);
          return carries(next) ? next : address;
        }
        // The address the page stands at: the index it names becomes the choice, and one naming none takes the choice held.
        function keepIndex() {
          const named = indexNamed(location.hash);
          if (named) {
            indexHeld = named;
            try { sessionStorage.setItem('{{{IndexKept}}}', named); } catch (error) { }
            return;
          }
          const next = carried(location.hash);
          if (next !== location.hash) { history.replaceState(null, '', next); }
        }
        function carryLinks() {
          for (const link of document.querySelectorAll('a[href^="#/"]')) {
            const drawn = link.getAttribute('data-drawn-href') || link.getAttribute('href');
            const next = carried(drawn);
            if (next !== link.getAttribute('href')) { link.setAttribute('data-drawn-href', drawn); link.setAttribute('href', next); }
          }
        }
        // The index chosen in the bar's menu: the address left names the index it drew, so going back opens it as it stood.
        function chooseIndex(select) {
          const pick = select.closest('label.universe-pick');
          if (pick && readsIndex(location.hash) && !indexNamed(location.hash)) { history.replaceState(null, '', withIndex(location.hash, pick.getAttribute('data-universe'))); }
          const route = select.getAttribute('data-universe-route');
          location.hash = route + (route.includes('?') ? '&' : '?') + '{{{Universes.Query}}}=' + encodeURIComponent(select.value);
        }
        """;
}
