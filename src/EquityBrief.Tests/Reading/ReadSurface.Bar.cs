using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: the bar every page stands beneath, in the machine's browser over the shell as it is served: the search over an
// index worked by hand, the index menu on a page reading an index, on one reading none and on a stock's page, the light's words
// and what it says with no answer, and the read-only copy's bar.
// see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
// see: The search puts the exact ticker first and shows at most eight
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public partial class ReadSurface
{
    internal static string[] BarRows =>
    [
        CheckReach.Key("15.7 Tonight", "The night's state, on a night that did not finish that a plan on the page may be from the night before it with a link opening the night's row of the Run page"),
        CheckReach.Key("15.10 Run", "A task the operator paused"),
        CheckReach.Key("15.10 Run", "What a run overnight did not do"),
        CheckReach.Key("15.30 The bar", "The index menu"),
        CheckReach.Key("15.30 The bar", "The search"),
        CheckReach.Key("15.30 The bar", "The status light"),
        CheckReach.Key("15.30 The bar", "A page whose own figures may be wrong"),
        CheckReach.Key("15.30 The bar", "A newer version running"),
        CheckReach.Key("15.30 The bar", "On the read-only copy"),
        CheckReach.Key(Scope.LimitsTable, "The bar's search and light"),
        CheckReach.Key(Scope.FailureTable, "The bar's light gets no answer"),
        CheckReach.Key(Scope.FailureTable, "The search's list of stocks is not read"),
    ];

    // The rows of Home and Plans that stated a warning of the machine's, gone from the document once each warning stood as a row of
    // the Run page's list alone.
    internal static string[] RetiredWarningRows =>
    [
        CheckReach.Key("15.7 Tonight", "The night's state, each try so far with the step it stopped at and its reason while the night waits to try again or is left unfinished"),
        CheckReach.Key("15.7 Tonight", "The night's state, a press running the rest of a night left unfinished"),
        CheckReach.Key("15.7 Tonight", "The night's state, a refusal before its first step with its reason"),
        CheckReach.Key("15.24 Home", "The picks proof's banner"),
        CheckReach.Key("15.24 Home", "The site sweep's banner"),
        CheckReach.Key("15.24 Home", "What a run overnight did not do"),
    ];

    // The search's list as the bar takes it: how many members each index holds by its word, in the menu's order, and each stock's
    // ticker, short name, index and the day its report was written.
    static (IReadOnlyList<(string Index, int Members)> Members, IReadOnlyList<(string Ticker, string? Name, string? Index, string? Report)> Stocks) SearchList(string json)
    {
        using var list = JsonDocument.Parse(json);

        return (
            [.. list.RootElement.GetProperty("members").EnumerateObject().Select(index => (index.Name, index.Value.GetInt32()))],
            [.. list.RootElement.GetProperty("stocks").EnumerateArray().Select(stock => (stock[0].GetString()!, stock[1].GetString(), stock[2].GetString(), stock[3].GetString()))]);
    }

    const string BarOrigin = "http://bar.equitybrief.invalid";

    // The swept night with thirteen more members, so ten match "ca": CA is it; CAG, CAH and CAT begin with it; a word of Boise
    // Cascade, Carnival, Capital One and CarMax begins with it; and it stands inside American Express and PCAR. A report was
    // written for AAA on 2 October 2026.
    static TemporaryStore SearchedStore() => SweptNight(store => store.Execute(
        "INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at, sector, name) VALUES "
        + string.Join(", ", new (string Index, string Ticker, string Name)[]
        {
            ("GSPC", "PCAR", "PACCAR Inc"),
            ("GSPC", "AXP", "American Express Company"),
            ("GSPC", "KMX", "CarMax, Inc."),
            ("GSPC", "COF", "Capital One Financial Corporation"),
            ("GSPC", "CCL", "Carnival Corporation & plc"),
            ("SML", "BCC", "Boise Cascade Company"),
            ("GSPC", "CAT", "Caterpillar Inc."),
            ("GSPC", "CAH", "Cardinal Health, Inc."),
            ("GSPC", "CAG", "Conagra Brands, Inc."),
            ("GSPC", "CA", "CA, Inc."),
            ("GSPC", "BRK-B", "Berkshire Hathaway Inc. Class B"),
            ("GSPC", "MCD", "McDonald's Corporation"),
            ("GSPC", "EL", "Estée Lauder Companies Inc."),
        }.Select(stock => $"('{stock.Index}', '{stock.Ticker}', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', '{stock.Name.Replace("'", "''", StringComparison.Ordinal)}')"))
        + ";"));

    // The shell and each address it asks for, answered by the surface over a store, with what a test plants standing in an answer's
    // place. The browser hands over an address alone, so the watch list's press is sent on here as the page's own.
    static Func<string, Task<(int Status, string Type, byte[] Body)?>> BarServed(HttpClient client, Func<string, (int Status, string Type, string Body)?>? planted = null) => async url =>
    {
        if (!url.StartsWith(BarOrigin + "/", StringComparison.Ordinal))
        {
            return null;
        }

        var path = new Uri(url).PathAndQuery;

        if (planted?.Invoke(path) is { } plant)
        {
            return (plant.Status, plant.Type, Encoding.UTF8.GetBytes(plant.Body));
        }

        using var asked = new HttpRequestMessage(path.StartsWith(SinglePageApp.WatchPostRoute, StringComparison.Ordinal) ? HttpMethod.Post : HttpMethod.Get, path);

        if (asked.Method == HttpMethod.Post)
        {
            asked.Headers.Add(SinglePageApp.PassHeader, SinglePageApp.PassHeaderValue);
        }

        using var answered = await client.SendAsync(asked);

        return ((int)answered.StatusCode, answered.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await answered.Content.ReadAsByteArrayAsync());
    };

    static async Task<PageBrowser> BarBrowserAsync(Func<string, Task<(int Status, string Type, byte[] Body)?>> answer)
    {
        var browser = await PageBrowser.OpenAsync(answer);

        Assert.True(browser is not null, "no browser was found to open the bar in, so nothing of it was read");

        return browser;
    }

    // What each script opens with: typing in the search, pressing its keys and choosing in the index menu as a person does, and
    // what the bar draws, read by the elements' own names.
    const string BarHand = """
        const until = async (holds) => { const end = Date.now() + 20000; while (!holds() && Date.now() < end) { await new Promise((done) => setTimeout(done, 25)); } return holds(); };
        const box = document.getElementById('find');
        const menu = document.getElementById('index-menu');
        const type = (words) => { box.focus(); box.value = words; box.dispatchEvent(new InputEvent('input', { bubbles: true })); };
        const press = (key) => box.dispatchEvent(new KeyboardEvent('keydown', { key: key, bubbles: true, cancelable: true }));
        const choose = (word) => { menu.value = word; menu.dispatchEvent(new Event('change', { bubbles: true })); };
        const reads = (word) => { const page = document.querySelector('#screen .page-index'); return page !== null && page.getAttribute('data-page-index') === word; };
        const stands = (view) => document.querySelector('.m-nav a[data-view="' + view + '"][aria-current="page"]') !== null;
        const results = () => [...document.querySelectorAll('#found [role="option"]')];
        const bar = () => ({
          at: location.hash,
          index: menu.value,
          named: document.getElementById('index-now').textContent,
          choices: [...menu.options].map((one) => one.textContent),
          home: document.querySelector('.m-nav a[data-view="home"]').getAttribute('href'),
          open: !document.getElementById('found-box').hidden,
          found: results().map((one) => one.getAttribute('data-ticker')),
          cells: results().map((one) => [...one.children].map((cell) => cell.textContent).join(' | ')),
          links: results().map((one) => one.getAttribute('href')),
          marked: results().findIndex((one) => one.getAttribute('aria-selected') === 'true'),
          none: document.getElementById('found-none').hidden ? null : document.getElementById('found-none').textContent,
          typed: box.value
        });
        const said = {};
        """;

    sealed record BarDrawn(string At, string Index, string Named, string[] Choices, string? Home, bool Open, string[] Found, string[] Cells, string[] Links, int Marked, string? None, string Typed);

    static Dictionary<string, BarDrawn> BarSaid(string said) =>
        JsonSerializer.Deserialize<Dictionary<string, BarDrawn>>(said, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    // Typed in the two windows over the index worked by hand: nothing before typing and nothing for spaces; "ca" draws eight of
    // its ten, each kind of match in its turn and A to Z within each; the arrow keys go round the eight; a ticker typed without its
    // mark and a name without its own are found; and Enter opens the one marked and nothing where nothing matches.
    [Fact]
    public async Task TheSearchDrawsTheExactTickerFirstThenEachKindOfMatchAtMostEightAndItsKeysOpenTheOneMarked()
    {
        const string Searched = "(async () => {" + BarHand + """
              await until(() => reads('500'));
              await stocksRead;
              box.focus();
              said.before = bar();
              type('   ');
              said.spaces = bar();
              type('ca');
              said.ca = bar();
              press('ArrowDown');
              press('ArrowDown');
              said.down = bar();
              press('ArrowUp');
              press('ArrowUp');
              press('ArrowUp');
              said.round = bar();
              press('Escape');
              said.closed = bar();
              press('ArrowDown');
              said.again = bar();
              for (const [step, words] of [['car', 'car'], ['inside', 'american'], ['unmarked', 'brkb'], ['dotted', 'BRK.B'], ['apostrophe', 'mcdonalds'], ['accent', 'estee'], ['whole', 'Cardinal Health Inc'], ['report', 'triple'], ['none', 'zzqq']]) {
                type(words);
                said[step] = bar();
              }
              press('Enter');
              await new Promise((done) => setTimeout(done, 200));
              said.nowhere = bar();
              type('cat');
              press('Enter');
              await until(() => location.hash !== '#/');
              said.exact = bar();
              type('ca');
              press('ArrowDown');
              press('ArrowDown');
              press('Enter');
              await until(() => location.hash !== said.exact.at);
              said.chosen = bar();
              return JSON.stringify(said);
            })()
            """;

        using var store = SearchedStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        await using var browser = await BarBrowserAsync(BarServed(client));

        foreach (var window in SiteCopy.Windows)
        {
            var said = BarSaid(await browser.EvaluateAsync(BarOrigin + "/#/", window, Searched));

            Assert.Equal((false, 0), (said["before"].Open, said["before"].Found.Length));
            Assert.False(said["spaces"].Open);

            // CA's ticker; CAG's, CAH's and CAT's; then Boise Cascade, Carnival, Capital One and CarMax by their tickers. American
            // Express and PCAR match too and are past the eight.
            Assert.Equal(["CA", "CAG", "CAH", "CAT", "BCC", "CCL", "COF", "KMX"], said["ca"].Found);
            Assert.Equal(SinglePageApp.FoundShown, said["ca"].Found.Length);
            Assert.Equal((true, 0), (said["ca"].Open, said["ca"].Marked));
            Assert.Equal("CA | CA | S&P 500", said["ca"].Cells[0]);
            Assert.Equal("CAG | Conagra Brands | S&P 500", said["ca"].Cells[1]);
            Assert.Equal("BCC | Boise Cascade | S&P 600", said["ca"].Cells[4]);
            Assert.Equal(SinglePageApp.ChartRoute + "CAG", said["ca"].Links[1]);

            Assert.Equal((2, 7), (said["down"].Marked, said["round"].Marked));
            Assert.Equal((false, "ca"), (said["closed"].Open, said["closed"].Typed));
            Assert.Equal((true, 0), (said["again"].Open, said["again"].Marked));

            Assert.Equal(["CAH", "CCL", "KMX", "PCAR"], said["car"].Found);
            Assert.Equal(["AXP"], said["inside"].Found);
            Assert.Equal(["BRK-B"], said["unmarked"].Found);
            Assert.Equal(["BRK-B"], said["dotted"].Found);
            Assert.Equal(["MCD | McDonald's | S&P 500"], said["apostrophe"].Cells);
            Assert.Equal(["EL | Estée Lauder Companies | S&P 500"], said["accent"].Cells);
            Assert.Equal(["CAH"], said["whole"].Found);
            Assert.Equal(["AAA | Triple A | S&P 500 | Report of 2 Oct 2026"], said["report"].Cells);

            Assert.Equal((true, 0, "No stock in the S&P 500, 400 or 600 matches zzqq."), (said["none"].Open, said["none"].Found.Length, said["none"].None));
            Assert.Equal(("#/", "zzqq"), (said["nowhere"].At, said["nowhere"].Typed));

            // An exact ticker opened by Enter, then the third of eight, the box empty and shut after each.
            Assert.Equal((SinglePageApp.ChartRoute + "CAT", false, string.Empty), (said["exact"].At, said["exact"].Open, said["exact"].Typed));
            Assert.Equal((SinglePageApp.ChartRoute + "CAH", false, string.Empty), (said["chosen"].At, said["chosen"].Open, said["chosen"].Typed));
        }
    }

    // On the watch list the stock chosen is sent to the list as a press of the page's own, the page stays, and the list drawn again
    // holds it with what the surface answered.
    [Fact]
    public async Task AStockChosenInTheSearchOnTheWatchListIsAddedToItAndThePageStays()
    {
        const string Added = "(async () => {" + BarHand + """
              await until(() => stands('watch'));
              await stocksRead;
              type('cardinal');
              press('Enter');
              await until(() => document.querySelector('#screen .watch-said-line') !== null);
              said.after = bar();
              said.after.none = document.querySelector('#screen .watch-said-line').textContent;
              said.after.found = [...document.querySelectorAll('#screen [data-ticker="CAH"]')].map((one) => one.getAttribute('data-ticker')).slice(0, 1);
              return JSON.stringify(said);
            })()
            """;

        using var store = SearchedStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        await using var browser = await BarBrowserAsync(BarServed(client));
        var asked = new ConcurrentQueue<(string Method, string Path, string? Header)>();

        browser.Heard = heard =>
        {
            if (heard.TryGetProperty("method", out var method) && method.GetString() == "Fetch.requestPaused")
            {
                var request = heard.GetProperty("params").GetProperty("request");
                var header = request.GetProperty("headers").EnumerateObject().Where(one => string.Equals(one.Name, SinglePageApp.PassHeader, StringComparison.OrdinalIgnoreCase)).Select(one => one.Value.GetString()).FirstOrDefault();

                asked.Enqueue((request.GetProperty("method").GetString()!, new Uri(request.GetProperty("url").GetString()!).PathAndQuery, header));
            }
        };

        var after = BarSaid(await browser.EvaluateAsync(BarOrigin + "/" + SinglePageApp.WatchRoute, SiteCopy.Windows[0], Added))["after"];

        Assert.Contains(("POST", SinglePageApp.WatchPostRoute + "CAH", SinglePageApp.PassHeaderValue), asked);
        Assert.Equal((SinglePageApp.WatchRoute, string.Empty), (after.At, after.Typed));
        Assert.Contains("CAH", after.None, StringComparison.Ordinal);
        Assert.Equal(["CAH"], after.Found);
    }

    // The search's list answering an error: a ticker typed draws no result, and Enter opens that ticker's page.
    [Fact]
    public async Task WithNoListToSearchATickerTypedStillOpensItsPage()
    {
        const string Typed = "(async () => {" + BarHand + """
              await until(() => reads('500'));
              await stocksRead;
              type('cah');
              said.typed = bar();
              press('Enter');
              await until(() => location.hash !== '#/');
              said.entered = bar();
              return JSON.stringify(said);
            })()
            """;

        using var store = SearchedStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        await using var browser = await BarBrowserAsync(BarServed(client, path => path == SinglePageApp.FindRoute ? (500, "text/plain", "the list could not be read") : null));

        var said = BarSaid(await browser.EvaluateAsync(BarOrigin + "/#/", SiteCopy.Windows[0], Typed));

        Assert.Equal((false, 0, null), (said["typed"].Open, said["typed"].Found.Length, said["typed"].None));
        Assert.Equal(SinglePageApp.ChartRoute + "CAH", said["entered"].At);
    }

    // The menu over the constructed night, whose S&P 500 holds AAA and BBB with the twelve added, its S&P 400 three and its S&P 600
    // two with the one added. On Home it shows the index read and a choice opens Home on it; on the Queue, which reads none, a
    // choice is kept, the page stays and the links carry it; M1's page shows the S&P 400 M1 is in, changes nothing of the choice
    // kept, and a choice there opens Home.
    [Fact]
    public async Task TheIndexMenuShowsThePagesIndexAStocksOwnAndTheOneKeptWhereAPageReadsNone()
    {
        const string Chosen = "(async () => {" + BarHand + """
              await until(() => reads('500'));
              said.home = bar();
              choose('400');
              await until(() => reads('400'));
              said.opened = bar();
              location.hash = '#/queue';
              await until(() => stands('queue'));
              said.queue = bar();
              choose('600');
              await new Promise((done) => setTimeout(done, 300));
              said.kept = bar();
              location.hash = '#/chart/M1';
              await until(() => reads('400'));
              said.stock = bar();
              location.hash = '#/queue';
              await until(() => stands('queue'));
              said.after = bar();
              location.hash = '#/chart/M1';
              await until(() => reads('400'));
              choose('500');
              await until(() => reads('500'));
              said.fromStock = bar();
              return JSON.stringify(said);
            })()
            """;

        using var store = SearchedStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var window in SiteCopy.Windows)
        {
            // A browser of its own a window, since the choice is kept for the browser's session.
            await using var browser = await BarBrowserAsync(BarServed(client));
            var said = BarSaid(await browser.EvaluateAsync(BarOrigin + "/#/", window, Chosen));

            Assert.Equal(("#/", "500", "S&P 500"), (said["home"].At, said["home"].Index, said["home"].Named));
            Assert.Equal(["S&P 500 · large cap · 14 members", "S&P 400 · mid cap · 3 members", "S&P 600 · small cap · 3 members"], said["home"].Choices);
            Assert.Equal(("#/?universe=400", "400", "S&P 400"), (said["opened"].At, said["opened"].Index, said["opened"].Named));
            Assert.Equal(("#/queue", "400"), (said["queue"].At, said["queue"].Index));
            Assert.Equal(("#/queue", "600", "S&P 600", "#/?universe=600"), (said["kept"].At, said["kept"].Index, said["kept"].Named, said["kept"].Home));
            Assert.Equal(("#/chart/M1", "400", "S&P 400"), (said["stock"].At, said["stock"].Index, said["stock"].Named));
            Assert.Equal(("#/queue", "600"), (said["after"].At, said["after"].Index));
            Assert.Equal(("#/?universe=500", "500"), (said["fromStock"].At, said["fromStock"].Index));
        }
    }

    sealed record LightDrawn(string Words, string Needs, string Opens);

    const string LightRead = """
        const light = () => ({ words: document.getElementById('light-words').textContent, needs: document.getElementById('status-light').getAttribute('data-needs'), opens: document.getElementById('status-light').getAttribute('href') });
        """;

    // The bar laid out in windows either side of the width its links fold into the Menu button at, and down to a phone, its light
    // saying its longest count: in each the page is no wider than its window, each part of the bar stands inside it, apart from
    // the next and wide enough to use, and the links stand in the bar or beneath the button. Each is read again with its letters set
    // wider, as a machine whose own font is wider draws it; and the palette's toggle drops to a row beneath only where the bar's parts
    // with the search at its least leave it no room.
    [Fact]
    public async Task TheBarFitsItsWindowWithEachPartWholeAtEveryWidthFromAPhoneToAWideScreen()
    {
        static string Laid(string wider) => "(async () => {" + BarHand + LightRead + $"const wider = '{wider}';" + """
              await until(() => light().words !== 'Checking' && stands('queue'));
              const spaced = document.createElement('style');
              spaced.textContent = '.mast, .mast * { letter-spacing: ' + wider + ' !important }';
              document.head.append(spaced);
              const parts = ['index-menu', 'find', 'status-light', 'theme'].map((id) => document.getElementById(id)).filter((one) => one.getClientRects().length > 0).map((one) => one.getBoundingClientRect());
              const apart = parts.every((one, at) => parts.every((other, next) => next <= at || one.right <= other.left + 0.5 || other.right <= one.left + 0.5 || one.bottom <= other.top + 0.5 || other.bottom <= one.top + 0.5));
              const inside = parts.every((one) => one.left >= 0 && one.right <= document.documentElement.clientWidth);
              const links = document.querySelector('.m-nav a[data-view="home"]').getBoundingClientRect().width > 0;
              const button = document.getElementById('menu-button').getBoundingClientRect().width > 0;
              const wrap = document.querySelector('.mast .wrap');
              const padding = getComputedStyle(wrap);
              const theme = document.getElementById('theme').getBoundingClientRect();
              const row = ['.m-brand', '.m-nav', '#index-menu', '#status-light', '#theme'].map((one) => document.querySelector(one).getBoundingClientRect().width).reduce((sum, one) => sum + one, 100 + 5 * 12);
              const early = links && theme.top >= parts[1].bottom - 1 && row + 24 <= wrap.clientWidth - parseFloat(padding.paddingLeft) - parseFloat(padding.paddingRight);
              return JSON.stringify({ early: early, row: row, wide: document.documentElement.scrollWidth > document.documentElement.clientWidth, apart: apart, inside: inside, search: parts[1].width, links: links, button: button });
            })()
            """;

        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        await using var browser = await BarBrowserAsync(BarServed(client, path => path == SinglePageApp.LightRoute ? (200, "application/json", SinglePageApp.LightSaid(88)) : null));

        foreach (var (wider, width, inTheBar) in new[] { "normal", "0.1em" }.SelectMany(wider => new[] { (1920, true), (1440, true), (1400, true), (1399, false), (1280, false), (1024, false), (768, false), (561, false), (560, false), (390, false), (360, false) }.Select(one => (wider, one.Item1, one.Item2))))
        {
            var laid = JsonDocument.Parse(await browser.EvaluateAsync(BarOrigin + "/#/queue", ("a window " + width, width, 900, 1, width <= 560), Laid(wider))).RootElement;

            Assert.True(
                !laid.GetProperty("early").GetBoolean() && !laid.GetProperty("wide").GetBoolean() && laid.GetProperty("apart").GetBoolean() && laid.GetProperty("inside").GetBoolean()
                    && laid.GetProperty("search").GetDouble() >= 100
                    && laid.GetProperty("links").GetBoolean() == inTheBar && laid.GetProperty("button").GetBoolean() != inTheBar,
                $"at {width}, letters {wider}: {laid}");
        }
    }

    // The light answered with none, one and several, then with an error, with words that are no answer and with no count: it draws
    // each count in words, and each answer it cannot read as not read with no count, the count it stood at gone, and it opens the
    // Run page's list in every one.
    [Fact]
    public async Task TheLightSaysItsCountInWordsAndThatItWasNotReadWhereItsAnswerCannotBe()
    {
        const string Lit = "(async () => {" + BarHand + LightRead + """
              await until(() => light().words !== 'Checking');
              return JSON.stringify(light());
            })()
            """;
        const string Lost = "(async () => {" + BarHand + LightRead + """
              await until(() => light().words === '2 need a look');
              document.dispatchEvent(new Event('visibilitychange'));
              await until(() => light().words !== '2 need a look');
              return JSON.stringify(light());
            })()
            """;

        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var answers = new ConcurrentQueue<(int Status, string Type, string Body)>();
        var last = (Status: 200, Type: "application/json", Body: SinglePageApp.LightSaid(0));

        await using var browser = await BarBrowserAsync(BarServed(client, path => path != SinglePageApp.LightRoute ? null : answers.TryDequeue(out var next) ? last = next : last));

        async Task<LightDrawn> Drawn(string script, params (int Status, string Type, string Body)[] answered)
        {
            answers.Clear();
            last = answered[^1];

            foreach (var one in answered)
            {
                answers.Enqueue(one);
            }

            return JsonSerializer.Deserialize<LightDrawn>(await browser.EvaluateAsync(BarOrigin + "/#/queue", SiteCopy.Windows[1], script), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        }

        static (int, string, string) Counted(int needs) => (200, "application/json", SinglePageApp.LightSaid(needs));

        Assert.Equal(new LightDrawn("All running", "0", SinglePageApp.RunRoute), await Drawn(Lit, Counted(0)));
        Assert.Equal(new LightDrawn("1 needs a look", "1", SinglePageApp.RunRoute), await Drawn(Lit, Counted(1)));
        Assert.Equal(new LightDrawn("2 need a look", "2", SinglePageApp.RunRoute), await Drawn(Lit, Counted(2)));

        var unread = new LightDrawn("Not read", string.Empty, SinglePageApp.RunRoute);

        Assert.Equal(unread, await Drawn(Lit, (500, "text/plain", "the light could not be read")));
        Assert.Equal(unread, await Drawn(Lit, (200, "application/json", "no answer")));
        Assert.Equal(unread, await Drawn(Lit, (200, "application/json", "{\"words\":\"All running\"}")));
        Assert.Equal(unread, await Drawn(Lost, Counted(2), (500, "text/plain", "the light could not be read")));
    }

    // The copy's shell over three files it holds: Home, M1's chart and AAA's report. Its bar holds the index menu and the search and
    // no light; M1 opens its chart, AAA, whose chart the copy does not hold, its report, and a stock the app knows and the copy
    // does not is said as not held.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    [Fact]
    public async Task TheReadOnlyCopysBarHoldsTheIndexMenuAndASearchOverTheStocksItHoldsAndNoLight()
    {
        const string Copied = "(async () => {" + BarHand + """
              await until(() => reads('500'));
              said.home = bar();
              type('triple');
              said.found = bar();
              type('cah');
              said.none = bar();
              type('mid one');
              press('Enter');
              await until(() => location.hash === '#/chart/M1' && reads('400'));
              said.chart = bar();
              type('aaa');
              press('Enter');
              await until(() => location.hash === '#/name/AAA');
              said.report = bar();
              return JSON.stringify(said);
            })()
            """;

        static string Page(UniverseChoice index) => Cards.Universe(index, new Dictionary<string, int> { ["GSPC"] = 14, ["MID"] = 3, ["SML"] = 3 }, SinglePageApp.HomeRoute);

        var files = new Dictionary<string, string>(StringComparer.Ordinal) { ["#/"] = "screens/home.html", ["#/chart/M1"] = "screens/chart-m1.html", ["#/name/AAA"] = "screens/name-aaa.html" };
        var held = new Dictionary<string, string>(StringComparer.Ordinal) { ["/screens/home.html"] = Page(Universes.Large), ["/screens/chart-m1.html"] = Page(Universes.Mid), ["/screens/name-aaa.html"] = Page(Universes.Large) };
        var list = SinglePageApp.FindList(
            new Dictionary<string, int> { ["GSPC"] = 14, ["MID"] = 3, ["SML"] = 3 },
            [new Findable("AAA", "Triple A Inc.", new DateOnly(2026, 10, 2), "500"), new Findable("M1", "Mid One", null, "400")]);
        var shell = SiteCopy.Shell(new DateOnly(2026, 10, 5), files, list);

        Assert.Contains(SinglePageApp.IndexMenu + SinglePageApp.SearchBox, shell, StringComparison.Ordinal);
        Assert.Contains("takeStocks(" + list + ");", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"status-light\"", shell, StringComparison.Ordinal);
        Assert.DoesNotContain(SinglePageApp.LightRoute, shell, StringComparison.Ordinal);
        Assert.DoesNotContain(SinglePageApp.FindRoute, shell, StringComparison.Ordinal);

        Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            var path = url.StartsWith(BarOrigin, StringComparison.Ordinal) ? new Uri(url).AbsolutePath : string.Empty;
            var body = path == "/" ? shell : held.GetValueOrDefault(path);

            return Task.FromResult<(int Status, string Type, byte[] Body)?>(body is null ? null : (200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(body)));
        }

        await using var browser = await BarBrowserAsync(Answer);

        foreach (var window in SiteCopy.Windows)
        {
            var said = BarSaid(await browser.EvaluateAsync(BarOrigin + "/#/", window, Copied));

            Assert.Equal(("500", "S&P 500 · large cap · 14 members"), (said["home"].Index, said["home"].Choices[0]));
            Assert.Equal(["AAA | Triple A | S&P 500 | Report of 2 Oct 2026"], said["found"].Cells);
            Assert.Equal(["#/name/AAA"], said["found"].Links);
            Assert.Equal("This copy holds no stock matching cah.", said["none"].None);
            Assert.Equal(("#/chart/M1", "400"), (said["chart"].At, said["chart"].Index));
            Assert.Equal("#/name/AAA", said["report"].At);
        }

        // The copy's own check passes the shell, and refuses one that asks for the light.
        using var folder = new TemporaryDirectory();

        IReadOnlyList<string> Refusals(string drawn)
        {
            File.WriteAllText(Path.Combine(folder.Path, SiteCopy.ShellFile), drawn);

            return EquityBrief.Worker.Cloudflare.SiteChecks.Read(folder.Path, []).Refusals;
        }

        Assert.Empty(Refusals(shell));
        Assert.Contains(Refusals(shell.Replace("</body>", $"<script>fetch('{SinglePageApp.LightRoute}');</script></body>", StringComparison.Ordinal)), refusal => refusal.Contains("/screens/", StringComparison.Ordinal));
    }
}
