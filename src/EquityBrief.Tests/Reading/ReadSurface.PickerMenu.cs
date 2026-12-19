using System.Globalization;
using System.Text.Json;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The AI stock picker's own menu laid out in the machine's browser at 1440 and at a true 390 in both palettes over a constructed
// store: at 1440 the bar holds one row with the menu in it, and at 390 the menu sits in the menu panel; and none of the picker's
// three pages scrolls sideways. Where EQUITYBRIEF_LAYOUT_SHOTS names a folder, each page laid out is saved there.
// see: The AI stock picker has a menu of its own, and Tonight and Paper trading show the rules alone
public partial class ReadSurface
{
    // The picker's twelve nights with the trained partner's picks beside them, and a fit of the partner over the 2 weeks after
    // on the S&P 500: its check, trees splitting three readings and two grids of 5 by 5 fifths, and an earlier fit read over the
    // month after.
    internal static TemporaryStore PickerLearnsStore()
    {
        var store = PickerTabsStore();
        var rsi = LedgerReadings.IndexOf("rsi");
        var volume = LedgerReadings.IndexOf("volume_ratio");
        var month = LedgerReadings.IndexOf("return_month");

        for (var night = 0; night < TabNights.Length; night++)
        {
            var on = TabNights[night].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            store.Execute($"INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES ('{on}', 'GSPC', 1, '{TabTicker(night, 1)}', 2.0, '100', 2.0, 'fit', 'partner-account', '{on}T23:20:00Z'), ('{on}', 'GSPC', 2, '{TabTicker(Math.Max(0, night - 1), 2)}', 1.0, '{(night == 0 ? "100" : "101")}', 2.0, 'fit', 'partner-account', '{on}T23:20:00Z');");
        }

        var model = new TreeModel(
            [rsi, volume, month],
            0,
            [new ScoreTree([0, 1, 0, 2], [50f, 1f, 70f, 0f], [1, ~0, ~2, ~3], [2, ~1, 3, ~4], [0, 1, 2, 3, 4], 1), new ScoreTree([0, 2], [40f, 0.02f], [~0, ~1], [1, ~2], [0, 1, 2], 1)],
            120_000,
            -1,
            1,
            "constructed",
            new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal));

        store.Execute($"INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, spread, model_hash, model, ran_at, horizon, top_less_rest, shuffles, beaten) VALUES ('partner-GSPC-month', 'GSPC', 60000, 24000, 0.012, 'h1', NULL, '2026-11-28T00:00:00Z', NULL, NULL, NULL, NULL), ('partner-GSPC-weeks', 'GSPC', 120000, 48000, 0.011, 'h2', '{model.Canonical()}', '2026-11-29T20:00:00Z', 10, 0.0042, 1000, 3);");

        foreach (var (first, second) in new[] { ("rsi", "volume_ratio"), ("rsi", "return_month"), ("volume_ratio", "return_month") })
        {
            for (var down = 1; down <= Partner.Parts; down++)
            {
                for (var across = 1; across <= Partner.Parts; across++)
                {
                    var mean = ((down - 3) * 0.004) + ((across - 3) * 0.002);

                    store.Execute(FormattableString.Invariant($"INSERT INTO partner_cell (run_id, index_code, kind, reading, fifth, second, second_fifth, cases, figure) VALUES ('partner-GSPC-weeks', 'GSPC', 'grid', '{first}', {down}, '{second}', {across}, {1800 + (down * 40) + across}, {mean});"));
                }
            }
        }

        return store;
    }

    const string MenuScript = """
        (async () => {
          const until = Date.now() + 20000;
          const screen = document.getElementById('screen');
          while (Date.now() < until && !(screen && screen.children.length > 0)) { await new Promise((done) => setTimeout(done, 100)); }
          if (document.fonts && document.fonts.ready) { await document.fonts.ready; }
          await new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)));
          const wrap = document.querySelector('.mast .wrap');
          const panel = document.querySelector('.m-panel');
          const picker = document.querySelector('.m-group[data-group="picker"] .m-group-btn');
          const links = [...document.querySelectorAll('.m-nav > a, .m-nav > .m-group > .m-group-btn')].filter(one => one.getClientRects().length > 0);
          const tops = new Set(links.map(one => Math.round(one.getBoundingClientRect().top)));
          // A machine's wider font drops the palette's toggle alone to a row beneath, which the bar's own test holds to the room there is.
          const theme = document.getElementById('theme').getBoundingClientRect();
          const beneath = theme.height > 0 && links.length > 0 && theme.top >= Math.max(...links.map(one => one.getBoundingClientRect().bottom));
          return JSON.stringify({
            drawn: !!(screen && screen.children.length > 0),
            current: !!document.querySelector('.m-group[data-group="picker"].current'),
            barHeight: (beneath ? theme.top : wrap.getBoundingClientRect().bottom) - wrap.getBoundingClientRect().top,
            rows: tops.size,
            pickerShown: picker.getClientRects().length > 0,
            panel: getComputedStyle(panel).display,
            menuButton: getComputedStyle(document.querySelector('.m-menu')).display,
            sideways: document.documentElement.scrollWidth > document.documentElement.clientWidth + 1
          });
        })()
        """;

    sealed record MenuLaid(bool Drawn, bool Current, double BarHeight, int Rows, bool PickerShown, string Panel, string MenuButton, bool Sideways);

    [Fact]
    public async Task ThePickersMenuHoldsOneRowAt1440AndSitsInTheMenuPanelAt390AndItsPagesScrollNoWaySideways()
    {
        using var store = PickerLearnsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            if (!url.StartsWith(PickerOrigin + "/", StringComparison.Ordinal))
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        var pages = new (string Page, string Url)[]
        {
            ("The picker's picks", PickerOrigin + "/" + SinglePageApp.PickerTabRoute),
            ("The picker's trades", PickerOrigin + "/" + SinglePageApp.PickerTradesRoute),
            ("The partner's trades", PickerOrigin + "/" + SinglePageApp.PickerTradesRoute + "?account=partner"),
            ("What it learns", PickerOrigin + "/" + SinglePageApp.PickerLearnsRoute),
            ("Its own rules", PickerOrigin + "/" + SinglePageApp.PickerLearnsRoute + "?part=rules"),
            ("Weekly reviews", PickerOrigin + "/" + SinglePageApp.PickerLearnsRoute + "?part=reviews"),
        };
        var shots = Environment.GetEnvironmentVariable("EQUITYBRIEF_LAYOUT_SHOTS");
        var faults = new List<string>();

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found to lay the menu out, so its fit went unread");

        foreach (var (page, url) in pages)
        {
            foreach (var window in SiteCopy.Windows)
            {
                foreach (var dark in new[] { false, true })
                {
                    var named = $"{page} at {window.Name} in the {(dark ? "dark" : "light")} palette";
                    var laid = JsonSerializer.Deserialize<MenuLaid>(await browser.EvaluateAsync(url, window, MenuScript, dark), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

                    if (!laid.Drawn || !laid.Current)
                    {
                        faults.Add($"{named}: the page {(laid.Drawn ? "is drawn" : "never drew")} and the picker's menu is {(laid.Current ? "marked" : "not marked")} as the page's");
                    }

                    if (window.Width >= 1400 && (laid.Rows != 1 || !laid.PickerShown || laid.BarHeight > 64))
                    {
                        faults.Add($"{named}: the bar holds {laid.Rows} row(s) {laid.BarHeight:0} px high, the picker's menu {(laid.PickerShown ? "shown" : "not shown")}");
                    }

                    if (window.Width < 1400 && (laid.Panel != "none" || laid.MenuButton == "none"))
                    {
                        faults.Add($"{named}: the menu panel is drawn {laid.Panel} with the Menu button {laid.MenuButton}, so the picker's menu is not in the panel");
                    }

                    if (laid.Sideways)
                    {
                        faults.Add($"{named}: the page scrolls sideways");
                    }

                    if (shots is { Length: > 0 })
                    {
                        Directory.CreateDirectory(shots);
                        await File.WriteAllBytesAsync(Path.Combine(shots, $"menu-{Slug(page)}-{window.Name}-{(dark ? "dark" : "light")}.png"), await browser.ScreenshotAsync(window));
                    }
                }
            }
        }

        Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
    }
}
