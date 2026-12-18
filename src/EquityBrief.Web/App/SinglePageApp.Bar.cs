using System.Globalization;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// What the bar draws beside its links on every page: the index menu, the search and, on the operator's own surface, the light
// standing for the machine's warnings. The read-only copy's bar draws the first two from here and no light.
// see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
// see: The search puts the exact ticker first and shows at most eight
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public sealed partial class SinglePageApp
{
    // The search's list of stocks and each index's count of members, which the bar asks for once the first page is drawn.
    public const string FindRoute = "/screens/find";

    // What needs a look on the Run page's list, which the bar's light asks for.
    public const string LightRoute = "/screens/light";

    // The most results the search shows.
    public const int FoundShown = 8;

    // How often the light asks again while a page stays open and in view, in milliseconds.
    public const int LightEvery = 300_000;

    // The index menu: closed it names the index alone, and opened each choice carries the size of company it holds and how many
    // members, once a page or the search's list has said how many.
    public static string IndexMenu { get; } =
        $"<div class=\"m-index\" id=\"index-slot\"><span class=\"m-index-now\" id=\"index-now\" aria-hidden=\"true\">{Escaped(Universes.Large.Name)}</span><select id=\"index-menu\" aria-label=\"Index\">"
        + string.Concat(Universes.Offered.Select(choice => $"<option value=\"{choice.Word}\" data-name=\"{Escaped(choice.Name)}\" data-titled=\"{Escaped(choice.Name)} · {Escaped(choice.Cap)}\">{Escaped(choice.Name)} · {Escaped(choice.Cap)}</option>"))
        + "</select></div>";

    // The search: its box, the results beneath it once something is typed, and the line saying nothing matches. It is no form
    // element, since the read-only copy's check refuses a page carrying one.
    public static string SearchBox { get; } =
        "<div class=\"m-search\" id=\"search\" role=\"search\"><input id=\"find\" type=\"search\" role=\"combobox\" aria-autocomplete=\"list\" aria-expanded=\"false\" aria-controls=\"found\" enterkeyhint=\"go\" placeholder=\"Find a stock\" aria-label=\"Find a stock by its ticker or its company's name\" autocomplete=\"off\" autocapitalize=\"off\" spellcheck=\"false\">"
        + "<div class=\"m-found\" id=\"found-box\" hidden><div id=\"found\" role=\"listbox\" aria-label=\"Stocks found\"></div><p id=\"found-none\" role=\"status\" hidden></p></div></div>";

    // The light, which opens the Run page's list. Until the surface has answered it says it is checking and never that all is well.
    static string StatusLight { get; } =
        $"<a class=\"m-light\" id=\"status-light\" href=\"{RunRoute}\" data-needs=\"\"><i class=\"m-dot\" aria-hidden=\"true\"></i><span id=\"light-words\">Checking</span></a>";

    // The header every answer of the surface carries, naming the build it runs: the commit the build stamps, or where it stamps
    // none the app's own module, which a build of other code changes.
    // see: A tab drawn from an older build than the surface runs says a newer version is running, with its reload on a press
    public const string BuildHeader = "X-EquityBrief-Build";

    public static string Build { get; } =
        typeof(SinglePageApp).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false) is [System.Reflection.AssemblyInformationalVersionAttribute { InformationalVersion: { } version }, ..]
        && version.IndexOf('+', StringComparison.Ordinal) is var plus and >= 0 && plus < version.Length - 1
            ? version[(plus + 1)..]
            : typeof(SinglePageApp).Module.ModuleVersionId.ToString("N");

    public const string NewerWords = "A newer version is running: ";

    // The line saying the surface runs a newer build than the tab was drawn from, holding the build the tab was drawn from and
    // hidden until an answer names another.
    static string NewerLine { get; } =
        $"<div class=\"m-newer\" id=\"newer\" role=\"status\" data-build=\"{Escaped(Build)}\" hidden>{NewerWords}<button type=\"button\" id=\"newer-reload\">reload</button></div>";

    // The light's words for how many rows of the Run page's list need a look.
    public static string LightWords(int needs) =>
        needs == 0 ? "All running" : string.Create(CultureInfo.InvariantCulture, $"{needs} {(needs == 1 ? "needs" : "need")} a look");

    public static string LightSaid(int needs) =>
        System.Text.Json.JsonSerializer.Serialize(new { needs, words = LightWords(needs) });

    // The search's list: how many members each index holds, by its word, and every stock by its ticker with its company's short
    // name, its index's word and the day its report was written, each none where there is none.
    public static string FindList(IReadOnlyDictionary<string, int> members, IEnumerable<Findable> stocks) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            members = Universes.Offered.Where(choice => members.ContainsKey(choice.Code)).ToDictionary(choice => choice.Word, choice => members[choice.Code]),
            stocks = stocks.Select(stock => new[]
            {
                stock.Ticker,
                stock.Name is { Length: > 0 } company ? CompanyWords.Short(company) : null,
                stock.Index,
                stock.Researched?.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
            }),
        });

    // The index menu and the search in the browser, the same in both shells. A caller defines `screen`, the index's own script,
    // `stockHref(ticker)`, the address a result links, and `openStock(ticker)`, what a result chosen does; and hands the list to
    // `takeStocks(list)`, none where it could not be read.
    public static string BarScript { get; } =
        $$$"""
        // The index the bar's menu shows: the one the page drawn reads, or a stock's own, and where a page reads none the one
        // chosen, each choice with how many members its index held on the page's night.
        const indexMenu = document.getElementById('index-menu');
        const indexNow = document.getElementById('index-now');
        let membersNow = {};
        function placeIndex() {
          const page = screen.querySelector('.page-index');
          const own = page ? page.getAttribute('data-page-index') : null;
          indexMenu.value = indexWords.includes(own) ? own : indexWords.includes(indexHeld) ? indexHeld : indexWords[0];
          indexNow.textContent = indexMenu.selectedOptions[0].getAttribute('data-name');
          const said = page ? page.getAttribute('data-members') : null;
          const counts = said ? Object.fromEntries(said.split(' ').map((one) => one.split(':'))) : membersNow;
          for (const option of indexMenu.options) {
            option.textContent = option.getAttribute('data-titled') + (counts[option.value] ? ' · ' + counts[option.value] + ' members' : '');
          }
        }
        // An index chosen opens the page drawn on it, or Home from a stock's page; a page that reads none stays where it is, and
        // the next page opened reads the choice. The address left names the index it drew, so going back opens it as it stood.
        function chooseIndex(word) {
          const page = screen.querySelector('.page-index');
          const route = page ? page.getAttribute('data-index-route') : null;
          if (!route) {
            indexHeld = word;
            try { sessionStorage.setItem('{{{IndexKept}}}', word); } catch (error) { }
            carryLinks();
            placeIndex();
            return;
          }
          if (readsIndex(location.hash) && !indexNamed(location.hash)) { history.replaceState(null, '', withIndex(location.hash, page.getAttribute('data-page-index'))); }
          location.hash = route + (route.includes('?') ? '&' : '?') + '{{{Universes.Query}}}=' + encodeURIComponent(word);
        }
        indexMenu.addEventListener('change', () => chooseIndex(indexMenu.value));
        indexHeld = indexNamed(location.hash) || indexHeld;
        placeIndex();
        // The search. Its list is read once the first page is drawn, so the first page never waits on it.
        const find = document.getElementById('find');
        const foundBox = document.getElementById('found-box');
        const foundList = document.getElementById('found');
        const foundNone = document.getElementById('found-none');
        let stocks = null;
        let results = [];
        let marked = -1;
        // Words as the search compares them: in small letters, accents and apostrophes dropped and any other mark a space.
        function plainWords(text) {
          return (text || '').normalize('NFD').replace(/[\p{M}\p{Pf}']/gu, '').toLowerCase().replace(/[^\p{L}\p{N}]+/gu, ' ').trim();
        }
        function takeStocks(list) {
          if (!list) { return; }
          membersNow = list.members;
          stocks = list.stocks.map(([ticker, name, index, report]) => {
            const words = plainWords(name);
            return { ticker: ticker, name: name, index: index, report: report, letters: plainWords(ticker), words: words, run: words.replaceAll(' ', '') };
          });
          placeIndex();
          if (document.activeElement === find) { showFound(); }
        }
        // How near a stock is to what is typed: its ticker, a ticker starting with it, a word of its company's name starting with
        // it, then anywhere in either or the company's whole name typed with more after it. None where it matches nowhere.
        function rankOf(stock, typed) {
          const joined = typed.replaceAll(' ', '');
          const letters = [stock.letters, stock.letters.replaceAll(' ', '')];
          if (letters.includes(typed)) { return 0; }
          if (letters.some((one) => one.startsWith(typed))) { return 1; }
          if ((' ' + stock.words).includes(' ' + typed) || stock.run.startsWith(joined)) { return 2; }
          if (stock.letters.includes(typed) || stock.words.includes(typed) || (stock.words !== '' && typed.startsWith(stock.words + ' '))) { return 3; }
          return null;
        }
        function matching(text) {
          const typed = plainWords(text).replace(/^the (?=.)/, '');
          if (typed === '') { return []; }
          return stocks
            .map((stock) => ({ stock: stock, rank: rankOf(stock, typed) }))
            .filter((one) => one.rank !== null)
            .sort((left, right) => left.rank - right.rank || (left.stock.ticker < right.stock.ticker ? -1 : 1))
            .slice(0, {{{FoundShown}}})
            .map((one) => one.stock);
        }
        function closeFound() {
          foundBox.hidden = true;
          find.setAttribute('aria-expanded', 'false');
          markFound(-1);
        }
        function markFound(at) {
          marked = at;
          [...foundList.children].forEach((one, place) => one.setAttribute('aria-selected', place === at ? 'true' : 'false'));
          if (at >= 0) { find.setAttribute('aria-activedescendant', foundList.children[at].id); } else { find.removeAttribute('aria-activedescendant'); }
        }
        function showFound() {
          if (find.value.trim() === '' || stocks === null) { closeFound(); return; }
          results = matching(find.value);
          foundList.replaceChildren(...results.map((stock, at) => {
            const one = document.createElement('a');
            one.id = 'found-' + at;
            one.setAttribute('role', 'option');
            one.setAttribute('href', stockHref(stock.ticker));
            one.setAttribute('tabindex', '-1');
            one.setAttribute('data-ticker', stock.ticker);
            const index = [...indexMenu.options].find((option) => option.value === stock.index);
            for (const [part, words] of [['f-tk', stock.ticker], ['f-nm', stock.name], ['f-ix', index ? index.getAttribute('data-name') : null], ['f-rp', stock.report ? 'Report of ' + stock.report : null]]) {
              if (!words) { continue; }
              const cell = document.createElement('span');
              cell.className = part;
              cell.textContent = words;
              one.append(cell);
            }
            return one;
          }));
          foundNone.hidden = results.length > 0;
          foundNone.textContent = results.length > 0 ? '' : noStock(find.value.trim());
          foundBox.hidden = false;
          find.setAttribute('aria-expanded', 'true');
          markFound(results.length > 0 ? 0 : -1);
        }
        function chooseStock(ticker) {
          find.value = '';
          closeFound();
          find.blur();
          openStock(ticker);
        }
        // Enter chooses the result marked, the first as typed; with no list to read, what is typed is opened as a ticker.
        async function chooseMarked() {
          if (find.value.trim() === '') { return; }
          await stocksRead;
          if (stocks === null) { chooseStock(find.value.trim().toUpperCase()); return; }
          if (foundBox.hidden) { showFound(); }
          if (results[marked]) { chooseStock(results[marked].ticker); }
        }
        find.addEventListener('input', showFound);
        find.addEventListener('focus', showFound);
        find.addEventListener('keydown', (event) => {
          if (event.isComposing) { return; }
          if (event.key === 'Enter') { event.preventDefault(); chooseMarked(); return; }
          if (event.key === 'Escape' && !foundBox.hidden) { event.preventDefault(); closeFound(); return; }
          if (event.key !== 'ArrowDown' && event.key !== 'ArrowUp') { return; }
          event.preventDefault();
          if (foundBox.hidden) { showFound(); return; }
          if (results.length > 0) { markFound((marked + (event.key === 'ArrowDown' ? 1 : -1) + results.length) % results.length); }
        });
        document.getElementById('search').addEventListener('focusout', (event) => { if (!event.currentTarget.contains(event.relatedTarget)) { closeFound(); } });
        foundBox.addEventListener('mousedown', (event) => event.preventDefault());
        foundList.addEventListener('pointermove', (event) => {
          const at = [...foundList.children].indexOf(event.target.closest('[role="option"]'));
          if (at >= 0 && at !== marked) { markFound(at); }
        });
        // A result pressed plainly is chosen, and one opened in a tab of its own is the link it is.
        foundList.addEventListener('click', (event) => {
          const one = event.target.closest('[role="option"]');
          if (!one || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) { return; }
          event.preventDefault();
          chooseStock(one.getAttribute('data-ticker'));
        });
        """;

    // The light in the browser: asked for as each page is drawn, as the tab is looked at again and while a page stays open. An
    // answer that cannot be read says so and never that all is well.
    static string LightScript { get; } =
        $$$"""
        const light = document.getElementById('status-light');
        async function readLight() {
          let said = null;
          try {
            const answer = await fetch('{{{LightRoute}}}');
            said = answer.ok ? await answer.json() : null;
          } catch (error) { }
          const read = said !== null && Number.isInteger(said.needs);
          light.setAttribute('data-needs', read ? String(said.needs) : '');
          document.getElementById('light-words').textContent = read ? said.words : 'Not read';
        }
        document.addEventListener('visibilitychange', () => { if (!document.hidden) { readLight(); } });
        setInterval(() => { if (!document.hidden) { readLight(); } }, {{{LightEvery}}});
        """;

    // Every answer the tab is given held against the build it was drawn from: one naming another build shows the line, and the
    // reload waits for a press. An answer naming no build, as the read-only copy's never do, leaves it hidden.
    static string NewerScript { get; } =
        $$$"""
        const newer = document.getElementById('newer');
        const askedOwn = window.fetch.bind(window);
        window.fetch = async (...asked) => {
          const answer = await askedOwn(...asked);
          const serving = answer.headers.get('{{{BuildHeader}}}');
          if (serving && serving !== newer.getAttribute('data-build')) { newer.hidden = false; }
          return answer;
        };
        document.getElementById('newer-reload').addEventListener('click', () => location.reload());
        """;
}
