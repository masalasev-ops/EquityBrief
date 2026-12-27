using System.Text.Json;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Worker.Cards;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Home, Tonight and the picker's picks, Paper trading and the picker's trades, what the picker learns and a plan, laid out in the
// machine's browser at 1440 and at a true 390 in both palettes over constructed stores, every block on its page column or its
// card's inner edges within a pixel, a running paragraph held to a reading width excepted; each block that is not is named. Where
// EQUITYBRIEF_LAYOUT_SHOTS names a folder, each page laid out is saved there as a screenshot.
// see: Every block sits on its page column or its card's inner edges as a browser lays the pages out at 1440 and 390
public partial class ReadSurface
{
    const string PlansOrigin = "http://plans.equitybrief.invalid";

    const string PickerOrigin = "http://picker.equitybrief.invalid";

    const string PaperOrigin = "http://paper.equitybrief.invalid";

    const string ReachedOrigin = "http://reached.equitybrief.invalid";

    const string StockOrigin = "http://stock.equitybrief.invalid";

    // Reached today at 11 am in New York on a constructed trading day, its 10 am check having read a buy reached, a take-profit
    // reached, a trade under its stop and an order not reached, the night before the newest the store holds.
    static readonly DateTimeOffset ReachedNow = new(2026, 12, 2, 16, 0, 0, TimeSpan.Zero);

    internal static TemporaryStore ReachedStore()
    {
        var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '2026-12-01', '50', '51', '49', '50.5', 1000000, 'constructed', '2026-12-01T21:00:00Z', '50.5');");
        store.Execute(
            "INSERT INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, held_since, price, floor_price, open, low, high, last, quoted_at, state, asked, checked_at) VALUES "
            + "('fill-check-1', '2026-12-02', '10:00', 'GSPC', 'buy', 'Bounce in an uptrend on the S&P 500', 'AAA', '2026-12-01', NULL, '50', NULL, '51', '49.5', '52', '50.5', '2026-12-02T14:45:00Z', 'reached', 1, '2026-12-02T15:00:00Z'), "
            + "('fill-check-1', '2026-12-02', '10:00', 'GSPC', 'buy', 'the AI stock picker on the S&P 500', 'DDD', '2026-12-01', NULL, '30', '28', '32', '31', '33', '31.5', '2026-12-02T14:45:00Z', 'not-yet', 1, '2026-12-02T15:00:00Z'), "
            + "('fill-check-1', '2026-12-02', '10:00', 'GSPC', 'buy', 'Quality at a fair price on the S&P 500', 'EEE', '2026-12-01', NULL, '100', '98', '97', '96', '99', '98', '2026-12-02T14:45:00Z', 'not-yet', 1, '2026-12-02T15:00:00Z'), "
            + "('fill-check-1', '2026-12-02', '10:00', 'GSPC', 'take-profit', 'New high on the S&P 500', 'BBB', '2026-11-25', '2026-11-26', '80', NULL, '78.5', '78', '81', '80.2', '2026-12-02T14:45:00Z', 'reached', 1, '2026-12-02T15:00:00Z'), "
            + "('fill-check-1', '2026-12-02', '10:00', 'GSPC', 'stop', 'New high on the S&P 500', 'BBB', '2026-11-25', '2026-11-26', '70', NULL, '78.5', '78', '81', '80.2', '2026-12-02T14:45:00Z', 'not-yet', 1, '2026-12-02T15:00:00Z'), "
            + "('fill-check-1', '2026-12-02', '10:00', 'GSPC', 'stop', 'Short-term dip on the S&P 500', 'CCC', '2026-11-27', '2026-11-30', '40', NULL, '41', '38.5', '41.5', '39', '2026-12-02T14:45:00Z', 'below', 1, '2026-12-02T15:00:00Z'), "
            + "('fill-check-1', '2026-12-02', '10:00', 'GSPC', 'take-profit', 'Short-term dip on the S&P 500', 'CCC', '2026-11-27', '2026-11-30', '48', NULL, '41', '38.5', '41.5', '39', '2026-12-02T14:45:00Z', 'not-yet', 1, '2026-12-02T15:00:00Z');");

        return store;
    }

    const string ReachedNightOrigin = "http://reached-night.equitybrief.invalid";

    const string ReachedNextOrigin = "http://reached-next.equitybrief.invalid";

    // The same day once the night has written it, at 9 pm in New York: AAA bought at $50.00, BBB's take-profit not sold, CCC
    // closed above its stop, DDD's and EEE's ranges not buying them.
    static readonly DateTimeOffset ReachedNightNow = new(2026, 12, 3, 2, 0, 0, TimeSpan.Zero);

    internal static TemporaryStore ReachedWrittenStore()
    {
        var store = ReachedStore();

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '2026-12-02', '51', '52', '49.5', '50.5', 1000000, 'constructed', '2026-12-02T21:00:00Z', '50.5');");
        store.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES "
            + "('order-changes-1', '2026-12-02', 'filled', 1, 'GSPC', 'Bounce in an uptrend on the S&P 500', 'AAA', 'AAA, Bounce in an uptrend on the S&P 500: bought at $50.00; set the stop at $46.00 and the take-profit at $58.00', 1, '2026-12-03T01:00:00Z'), "
            + "('order-changes-1', '2026-12-02', 'ended', 1, 'GSPC', 'the AI stock picker on the S&P 500', 'DDD', 'DDD, the AI stock picker on the S&P 500: not bought: opened above its range', 1, '2026-12-03T01:00:00Z'), "
            + "('order-changes-1', '2026-12-02', 'ended', 2, 'GSPC', 'Quality at a fair price on the S&P 500', 'EEE', 'EEE, Quality at a fair price on the S&P 500: not bought: opened below its range', 1, '2026-12-03T01:00:00Z');");

        return store;
    }

    // The next trading day at 11 am in New York, its 10 am check having read: the page starts the new day, the day before
    // reached through the picker.
    static readonly DateTimeOffset ReachedNextNow = new(2026, 12, 3, 16, 0, 0, TimeSpan.Zero);

    internal static TemporaryStore ReachedNextStore()
    {
        var store = ReachedWrittenStore();

        store.Execute(
            "INSERT INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, held_since, price, floor_price, open, low, high, last, quoted_at, state, asked, checked_at) VALUES "
            + "('fill-check-2', '2026-12-03', '10:00', 'GSPC', 'take-profit', 'Bounce in an uptrend on the S&P 500', 'AAA', '2026-12-01', '2026-12-02', '58', NULL, '50.8', '50.1', '58.4', '58.1', '2026-12-03T14:45:00Z', 'reached', 1, '2026-12-03T15:00:00Z'), "
            + "('fill-check-2', '2026-12-03', '10:00', 'GSPC', 'stop', 'Bounce in an uptrend on the S&P 500', 'AAA', '2026-12-01', '2026-12-02', '46', NULL, '50.8', '50.1', '58.4', '58.1', '2026-12-03T14:45:00Z', 'not-yet', 1, '2026-12-03T15:00:00Z'), "
            + "('fill-check-2', '2026-12-03', '10:00', 'GSPC', 'take-profit', 'New high on the S&P 500', 'BBB', '2026-11-25', '2026-11-26', '80', NULL, '80.5', '79.6', '80.9', '80.1', '2026-12-03T14:45:00Z', 'reached', 1, '2026-12-03T15:00:00Z'), "
            + "('fill-check-2', '2026-12-03', '10:00', 'GSPC', 'stop', 'New high on the S&P 500', 'BBB', '2026-11-25', '2026-11-26', '70', NULL, '80.5', '79.6', '80.9', '80.1', '2026-12-03T14:45:00Z', 'not-yet', 1, '2026-12-03T15:00:00Z'), "
            + "('fill-check-2', '2026-12-03', '10:00', 'GSPC', 'stop', 'Short-term dip on the S&P 500', 'CCC', '2026-11-27', '2026-11-30', '40', NULL, '40.2', '39.8', '41', '40.6', '2026-12-03T14:45:00Z', 'not-yet', 1, '2026-12-03T15:00:00Z'), "
            + "('fill-check-2', '2026-12-03', '10:00', 'GSPC', 'take-profit', 'Short-term dip on the S&P 500', 'CCC', '2026-11-27', '2026-11-30', '48', NULL, '40.2', '39.8', '41', '40.6', '2026-12-03T14:45:00Z', 'not-yet', 1, '2026-12-03T15:00:00Z');");

        return store;
    }

    const string UntilDrawn = "const until = Date.now() + 20000; const screen = document.getElementById('screen'); while (Date.now() < until && !(screen && screen.children.length > 0)) { await new Promise((done) => setTimeout(done, 100)); } await new Promise((done) => setTimeout(done, 300));";

    [Fact]
    public async Task EveryBlockOfHomeTonightPaperTradingAndAPlanSitsOnItsColumnInBothWindowsAndBothPalettes()
    {
        using var plans = await FamilyPagesStore();

        await new DecisionCards(new WaitedClock(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero)), plans.DatabaseFile).RunAsync("cards");

        // Every card carries how its plan tends to end, so the block is laid out with the rest.
        plans.Execute("INSERT INTO plan_odds (session_date, index_code, family, ticker, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean, end_median, end_low, end_high, run_id, written_at) SELECT session_date, index_code, family, ticker, 2.0, 2.0, 4.0, 20, 250, 100, 90, 60, 0.31, 0.5, -0.75, 1.75, 'layout', '2026-10-03T00:00:00.000Z' FROM decision_card;");

        // The night's picks proof found four stocks drawn otherwise, so Home opens on the banner.
        var proofLines = EquityBrief.Core.Paper.PicksProofResult.LinesJson(
        [
            new("GSPC", "EBAY", "EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33."),
            new("GSPC", "CINF", "CINF: Paper trading's last 5 trading days do not say which revision sold it; Paper trading shows it sold on 23 Nov."),
            new("MID", "M3", "M3: Home shows it waiting to buy; Plans shows it waiting to buy; the night's records say it is bought at $48.20."),
            new("SML", "S9", "S9: Plans of 1 Oct does not show it as a new plan; the night's records say it is waiting to buy."),
        ]).Replace("'", "''", StringComparison.Ordinal);

        plans.Execute($"INSERT INTO picks_proof (session_date, worked_at, outcome, mismatches, stocks, lines, kept_at) VALUES ('2026-10-01', '2026-10-02T01:30:00Z', 'passed', 0, 0, '[]', '2026-10-02T01:31:00Z'), ('2026-10-02', '2026-10-03T01:30:00Z', 'failed', 4, 4, '{proofLines}', '2026-10-03T01:31:00Z');");

        // The night's order changes on two indices, so Orders is laid out over rows in each table.
        var whose = EquityBrief.Core.Paper.SetupNames.WhoOf("pullback", "S&P 500").Replace("'", "''", StringComparison.Ordinal);

        plans.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES "
            + $"('order-changes-1', '{TheSwitch}', 'new', 0, 'GSPC', '{whose}', 'F3', 'Buy F3', 0, '2026-10-03T02:00:00Z', '{new Core.Paper.OrderRow { Rule = "Pullback", Order = Core.Paper.OrderRow.BuyLimit, Price = 98.50m, Shares = 10, Cost = 985m, AtRisk = 25m, GoodUntil = new DateOnly(2026, 10, 30) }.Json()}'), "
            + $"('order-changes-1', '{TheSwitch}', 'filled', 1, 'GSPC', '{whose}', 'F1', 'Bought F1', 0, '2026-10-03T02:00:00Z', '{new Core.Paper.OrderRow { Rule = "Pullback", Bought = 100m, Shares = 10, Stop = 96m, TakeProfit = 110m }.Json()}'), "
            + $"('order-changes-1', '{TheSwitch}', 'new', 2, 'MID', '{whose}', 'M2', 'Buy M2', 0, '2026-10-03T02:00:00Z', '{new Core.Paper.OrderRow { Rule = "Pullback", Order = Core.Paper.OrderRow.BuyLimit, Price = 30m, Shares = 10, Cost = 300m, AtRisk = 20m }.Json()}');");

        using var picker = PickerLearnsStore();
        using var reached = ReachedStore();
        using var plansHost = new Host(plans.Root);
        using var plansClient = plansHost.CreateClient();
        using var pickerHost = new Host(picker.Root);
        using var pickerClient = pickerHost.CreateClient();
        using var reachedHost = new Host(reached.Root, FixedClock.At(ReachedNow, SessionZones.UnitedStates));
        using var reachedClient = reachedHost.CreateClient();
        using var written = ReachedWrittenStore();
        using var writtenHost = new Host(written.Root, FixedClock.At(ReachedNightNow, SessionZones.UnitedStates));
        using var writtenClient = writtenHost.CreateClient();
        using var next = ReachedNextStore();
        using var nextHost = new Host(next.Root, FixedClock.At(ReachedNextNow, SessionZones.UnitedStates));
        using var nextClient = nextHost.CreateClient();

        using var paper = await PaperVariantsStore();

        paper.Execute(YourTrade);
        PickBar(paper, "YT", "2026-09-30", "50");
        PickBar(paper, "YT", TheSwitch, "52");

        using var paperHost = new Host(paper.Root);
        using var paperClient = paperHost.CreateClient();
        using var stock = StockPageStore();
        using var stockHost = new Host(stock.Root);
        using var stockClient = stockHost.CreateClient();

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            var client = url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal) ? plansClient
                : url.StartsWith(PaperOrigin + "/", StringComparison.Ordinal) ? paperClient
                : url.StartsWith(StockOrigin + "/", StringComparison.Ordinal) ? stockClient
                : url.StartsWith(PickerOrigin + "/", StringComparison.Ordinal) ? pickerClient
                : url.StartsWith(ReachedOrigin + "/", StringComparison.Ordinal) ? reachedClient
                : url.StartsWith(ReachedNightOrigin + "/", StringComparison.Ordinal) ? writtenClient
                : url.StartsWith(ReachedNextOrigin + "/", StringComparison.Ordinal) ? nextClient
                : null;

            if (client is null)
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        var pages = new (string Page, string Url)[]
        {
            ("Home", PlansOrigin + "/" + SinglePageApp.HomeRoute),
            ("Plans", PlansOrigin + "/" + SinglePageApp.TonightRoute),
            ("The picker's picks", PickerOrigin + "/" + SinglePageApp.PickerTabRoute),
            ("Paper trading's orders", PlansOrigin + "/" + SinglePageApp.PaperOrdersRoute),
            ("Paper trading's accounts", PaperOrigin + "/" + SinglePageApp.PaperAccountsRoute),
            ("Paper trading, a rule", PaperOrigin + "/" + SinglePageApp.PaperRuleRoute + "breakout"),
            ("Paper trading, a variant", PaperOrigin + "/" + SinglePageApp.PaperRuleRoute + "breakout/" + EquityBrief.Api.Reading.RunScreen.Slug(ProvisionalBreakout)),
            ("Paper trading, your trades", PaperOrigin + "/" + SinglePageApp.PaperMineRoute),
            ("The picker's trades", PickerOrigin + "/" + SinglePageApp.PickerTradesRoute),
            ("What the picker learns", PickerOrigin + "/" + SinglePageApp.PickerLearnsRoute),
            ("F3's plan", PlansOrigin + "/" + Web.Marks.MarkRenderer.PlanRoute + "F3"),
            ("Plans on a filter", StockOrigin + "/#/plans/M2?universe=400"),
            ("A stock picked several times", StockOrigin + "/#/chart/M2?plan=new-high-on-the-s-p-400-2026-09-30&from=" + Uri.EscapeDataString("#/plans/M2?universe=400&list=waiting")),
            ("A stock picked once", StockOrigin + "/#/chart/M1?from=" + Uri.EscapeDataString("#/")),
            ("A stock never picked", StockOrigin + "/#/chart/S1?from=" + Uri.EscapeDataString("#/universe?sector=Energy")),
            ("A stock picked that night", PlansOrigin + "/#/chart/F3"),
            ("Reached today", ReachedOrigin + "/" + SinglePageApp.ReachedRoute),
            ("Reached today after the night", ReachedNightOrigin + "/" + SinglePageApp.ReachedRoute),
            ("Reached today after the next first check", ReachedNextOrigin + "/" + SinglePageApp.ReachedRoute),
            ("Reached on an earlier day", ReachedNextOrigin + "/" + SinglePageApp.ReachedDayRoute(new DateOnly(2026, 12, 2), Universes.Large)),
        };
        var shots = Environment.GetEnvironmentVariable("EQUITYBRIEF_LAYOUT_SHOTS");
        var faults = new List<string>();

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found to lay the pages out, so their alignment went unread");

        // In a browser each old address of Paper trading opens the page that holds what it named and takes its address, as the map
        // the sweep reads moves it, with the index chosen before it where it names none; the S&P 500 is chosen last, which the
        // pages laid out below are read on.
        // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
        string? choice = null;

        foreach (var old in new[] { "#/paper", "#/account", "#/paper?universe=400&rule=drift&show-rule=revision-3&tab=closed", "#/paper?bought=closed&span=30", "#/paper?tab=recent", "#/paper?universe=500" })
        {
            var cut = old.IndexOf('?', StringComparison.Ordinal);
            var (path, query) = SinglePageApp.PaperMoved(cut < 0 ? old : old[..cut], cut < 0 ? string.Empty : old[(cut + 1)..]);

            (var opened, choice) = Opened(path + (query.Length == 0 ? string.Empty : "?" + query), choice);

            Assert.Equal(opened, await browser.EvaluateAsync(PaperOrigin + "/" + old, SiteCopy.Windows[0], "location.hash", false));
        }

        // On a phone each table of Reached today stands whole in its box, its last cell the way to the plan, and the accounts chart's
        // names stay in view beneath it however far the chart is scrolled.
        var phone = SiteCopy.Windows.Single(window => window.Width == 390);

        foreach (var (page, url) in pages.Where(one => one.Page.StartsWith("Reached", StringComparison.Ordinal)))
        {
            var cut = await browser.EvaluateAsync(url, phone, "(async () => { " + UntilDrawn + " document.querySelectorAll('.reached details').forEach((one) => { one.open = true; }); const rows = [...document.querySelectorAll('.reached .rt tbody tr')]; return JSON.stringify([rows.length > 0, rows.filter((row) => [...row.children].some((cell) => cell.getBoundingClientRect().right > row.closest('.grp').getBoundingClientRect().right + 1)).length]); })()");

            Assert.True(cut == "[true,0]", $"{page} at a phone's width: {cut}");
        }

        Assert.Equal("true", await browser.EvaluateAsync(
            PaperOrigin + "/" + SinglePageApp.PaperAccountsRoute,
            phone,
            "(async () => { " + UntilDrawn + " const chart = document.querySelector('.paper-chart'); chart.scrollLeft = 10000; await new Promise((done) => requestAnimationFrame(done)); const key = chart.querySelector('.paper-key').getBoundingClientRect(); return String(chart.scrollLeft > 0 && key.left >= 0 && key.right <= innerWidth); })()"));

        foreach (var (page, url) in pages)
        {
            foreach (var window in SiteCopy.Windows)
            {
                foreach (var dark in new[] { false, true })
                {
                    var named = $"{page} at {window.Name} in the {(dark ? "dark" : "light")} palette";
                    var laid = JsonSerializer.Deserialize<PageColumn.Laid>(await browser.EvaluateAsync(url, window, PageColumn.Script, dark))!;

                    faults.AddRange(PageColumn.Faults(named, laid));
                    faults.AddRange(PageColumn.BoxFaults(named, laid));

                    if (shots is { Length: > 0 })
                    {
                        Directory.CreateDirectory(shots);
                        await File.AppendAllTextAsync(Path.Combine(shots, "blocks.txt"), $"{named}: {laid.Blocks.Count} block(s) read, {laid.Blocks.Count(block => block.Within != "the page column")} of them inside a card; boxes {string.Join(", ", (laid.Boxes ?? []).Select(box => FormattableString.Invariant($"{box.Box} {box.Inset:0.#}/{box.TopBorder:0.#}")))}{Environment.NewLine}");
                        await File.WriteAllBytesAsync(Path.Combine(shots, $"{Slug(page)}-{window.Name}-{(dark ? "dark" : "light")}.png"), await browser.ScreenshotAsync(window));
                    }
                }
            }
        }

        Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
    }

    // From 24.50 a plan says each thing once: the card's sentence and the traded plan's reward line are not drawn in it, the
    // header, the buy condition, the price line's caption and why it is here saying their facts; the stock's own page, which
    // counts as a plan view, keeps its full card.
    // see: A plan view says each thing once, the card's sentence and the traded plan's reward line left to the parts above that say them
    [Fact]
    public async Task APlanSaysEachThingOnceItsCardsSentenceAndRewardLineLeftToThePartsAboveThatSayThem()
    {
        using var store = await FamilyPagesStore();

        await new DecisionCards(new WaitedClock(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero)), store.DatabaseFile).RunAsync("cards");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?name=F3"));
        var opened = System.Text.RegularExpressions.Regex.Match(page, "<article class=\"pl-plan[^\"]*\" id=\"[^\"]*\" data-plan=\"F3\"");

        Assert.True(opened.Success, "F3's plan is not drawn.");

        var plan = page[opened.Index..page.IndexOf("</article>", opened.Index, StringComparison.Ordinal)];
        Assert.DoesNotContain("Picked by the", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("pp-said", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("The plan it trades:", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("You risk $1 to make", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("card-break-even", plan, StringComparison.Ordinal);

        // Each fact the sentence said stands above the tabs: the setup in the header, the buy in the buy condition, and what the
        // setup buys in why it is here; the reward against the risk in the price line's caption.
        Assert.Contains("<span class=\"pp-fam\">", plan, StringComparison.Ordinal);
        Assert.Contains("<p class=\"pp-cond\">Buys at the next open, at whatever price it opens.", plan, StringComparison.Ordinal);
        Assert.Contains("<b>Why it's here.</b>", plan, StringComparison.Ordinal);
        Assert.Matches("<figcaption data-reward-to-risk=\"2.50\">From the last close, the stop is \\$4.00 down and the take-profit \\$10.00 up: 2.50 times the risk.", plan);
        Assert.True(plan.IndexOf("<b>Why it's here.</b>", StringComparison.Ordinal) < plan.IndexOf("<nav class=\"pp-tabs\"", StringComparison.Ordinal));

        // The card drawn anywhere else keeps its sentence first.
        var card = System.Net.WebUtility.HtmlDecode(new EquityBrief.Web.Marks.MarkRenderer().DecisionCard(new EquityBrief.Web.Marks.DecisionCardView("GSPC", new DateOnly(2026, 10, 2), "pullback", "F3", "the pullback rule", 100m, 96m, 110m, [], null)));

        Assert.Contains("<p class=\"card-summary\" data-summary>Picked by the", card, StringComparison.Ordinal);
    }

    static string Slug(string page) => new([.. page.ToLowerInvariant().Select(one => char.IsLetterOrDigit(one) ? one : '-')]);

    // The rule by hand over constructed placements: a block a pixel off passes, two off is named, a running paragraph held short
    // passes where one wider does not, and a page wider than its window is named.
    [Fact]
    public void TheColumnRuleNamesABlockOffItsEdgesAndLetsARunningParagraphStopShort()
    {
        PageColumn.Placed Block(string name, double left, double right, bool reading = false) => new(name, "the page column", left, right, 20, 1420, reading);

        Assert.Empty(PageColumn.Faults("Tonight", new(1440, 1440, [Block("nav.folder-tabs", 20, 1420), Block("section.tonight", 19.2, 1420.8)])));
        Assert.Equal(
            ["Tonight: nav.folder-tabs in the page column runs 40 to 1420, where its edges are 20 to 1420"],
            PageColumn.Faults("Tonight", new(1440, 1440, [Block("nav.folder-tabs", 40, 1420)])));
        Assert.Equal(
            ["Tonight: div.decision-card in the page column runs 20 to 1348, where its edges are 20 to 1420"],
            PageColumn.Faults("Tonight", new(1440, 1440, [Block("div.decision-card", 20, 1348)])));
        Assert.Empty(PageColumn.Faults("Tonight", new(1440, 1440, [Block("p.lede", 20, 900, reading: true)])));
        Assert.Single(PageColumn.Faults("Tonight", new(1440, 1440, [Block("p.lede", 24, 900, reading: true)])));
        Assert.Single(PageColumn.Faults("Tonight", new(1440, 1440, [Block("p.lede", 20, 1430, reading: true)])));
        // A table in a box scrolling sideways may run wider than the box, never narrower and never off its left edge.
        Assert.Empty(PageColumn.Faults("Tonight", new(390, 390, [new("table.list-table", "section.card", 31, 851, 31, 359, false, Scrolls: true)])));
        Assert.Single(PageColumn.Faults("Tonight", new(390, 390, [new("table.list-table", "section.card", 31, 300, 31, 359, false, Scrolls: true)])));
        Assert.Single(PageColumn.Faults("Tonight", new(390, 390, [new("table.list-table", "section.card", 40, 851, 31, 359, false, Scrolls: true)])));
        Assert.Equal(["Tonight: the page runs 1500 px wide in a window of 1440 px"], PageColumn.Faults("Tonight", new(1440, 1500, [Block("section.tonight", 20, 1420)])));
        Assert.Equal(["Tonight: the page runs 1500 px wide in a window of 1440 px, past it span.tag to 1500"], PageColumn.Faults("Tonight", new(1440, 1500, [Block("section.tonight", 20, 1420)], ["span.tag to 1500"])));
        Assert.Equal(["Tonight: the script read no block"], PageColumn.Faults("Tonight", new(1440, 1440, [])));
        Assert.Equal(
            ["Home: table.home-rules draws 57 px of words in a cell of 44 px, over what stands beneath it"],
            PageColumn.Faults("Home", new(390, 390, [Block("section.tonight", 20, 1420)], Under: ["table.home-rules draws 57 px of words in a cell of 44 px"])));

        // The boxes by hand: three tiles 15 px in under 3 px pass, half a pixel off
        // passes, a card 25 px in under 4 px is named against the page's 15 and 3, and a page with no box says so.
        PageColumn.Laid Boxes(params PageColumn.Boxed[] boxes) => new(1440, 1440, [Block("section.tonight", 20, 1420)], Boxes: boxes);

        Assert.Empty(PageColumn.BoxFaults("Tonight", Boxes(new("a.g-tile", 15, 3), new("a.g-tile", 15.5, 3), new("section.card", 15, 3))));
        Assert.Equal(
            ["Tonight: section.card starts its text 25 px in under a 4 px top border, where the page's boxes start 15 px in under 3 px"],
            PageColumn.BoxFaults("Tonight", Boxes(new("a.g-tile", 15, 3), new("a.g-tile", 15, 3), new("section.card", 25, 4))));
        Assert.Equal(["Tonight: the script read no top-level box"], PageColumn.BoxFaults("Tonight", Boxes()));
    }
}
