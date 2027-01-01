using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// One piece says when a trade was bought, when and why it sold, what it made and how long it was held. The stock's page draws it
// as a card, Accounts and the AI stock picker's trades in the trade's own row, and each card links to that row on its own index.
// Each sale is worked by hand beside its trade.
// see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
public partial class ReadSurface
{
    static string CardOf(string page, string key) =>
        Blocks(page, "<article class=\"sk-plan.*?</article>").Single(card => card.Contains($"data-key=\"{key}\"", StringComparison.Ordinal));

    // A trade's own row on the page its link opens: a table's row on Accounts, and a line of the AI stock picker's.
    static string RowOfTrade(string page, string key) =>
        Blocks(page, "<tr[^>]*>.*?</tr>").Concat(LinesOf(page)).Single(row => row[..row.IndexOf('>', StringComparison.Ordinal)].Contains($"data-key=\"{key}\"", StringComparison.Ordinal));

    // Every line of the AI stock picker's trades page, each up to the next line or the total beneath the last.
    static string[] LinesOf(string page, string of = "") =>
        [.. Blocks(page, "<div class=\"pk-line\"(?:(?!<div class=\"pk-(?:line|foot)).)*").Where(line => of.Length == 0 || line.Contains($"data-pk-line=\"{of}\"", StringComparison.Ordinal))];

    // A sale's reason as the picker's line opens on it: what happened first, and when it sold after.
    static string WhyFirst(string why) =>
        why.StartsWith("At the next open after closing under ", StringComparison.Ordinal) ? "Closed under " + why["At the next open after closing under ".Length..] + ", sold at the next open" : why;

    static string Rows(string card) =>
        string.Join(" | ",Regex.Matches(card, "<dt>(.*?)</dt><dd[^>]*>(.*?)</dd>", RegexOptions.Singleline)
            .Select(row => Regex.Replace(row.Groups[1].Value + ": " + Regex.Replace(row.Groups[2].Value, "<span class=\"sk-made\"[^>]*>", " / "), "<[^>]+>", string.Empty)));

    // The S&P 400's constructed week with two sales more. T1, listed on Monday 28 Sep at 40 with its stop at 36 and a limit of 3
    // trading days, closes at 40 and 41 and sells on its limit on Thursday at 41: a quarter of its risk of 4 up. B1, which the
    // sector heavyweights chose on 1 Sep at 50, is dropped at the reshuffle of 1 Oct at 55, a tenth up.
    static async Task<TemporaryStore> FourSalesStore()
    {
        var store = await PaperIndexStore();

        store.Execute(
            "INSERT INTO index_family_trade (index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, ended_on, result, cost, benchmark, members) VALUES " +
            "('MID', 'pullback', 'T1', '2026-09-28', 3, '40', '36', '52', NULL, 3, '2026-10-01', 0.25, 0, NULL, NULL);");
        store.Execute(
            "INSERT INTO index_heavyweight_holding (index_code, ticker, entered_on, sector, entry_close, growth, cut, through, ended_on, exit_close, reason, result, cut_return, cost) VALUES " +
            $"('MID', 'B1', '2026-09-01', 'Energy', '50', 1.1, '[]', '2026-10-01', '2026-10-01', '55', '{RuleWording.IndexFamilies.NoLongerTheLeader}', 0.1, 0.0, 0.0);");
        FillAtTheirOwnBuy(store);

        foreach (var (ticker, session, close) in new[]
        {
            ("T1", "2026-09-28", "40"), ("T1", "2026-09-29", "40"), ("T1", "2026-09-30", "40"), ("T1", "2026-10-01", "41"),
            ("B1", "2026-09-01", "50"), ("B1", "2026-09-30", "54"), ("B1", "2026-10-01", "55"),
        })
        {
            PickBar(store, ticker, session, close);
        }

        return store;
    }

    // The stock page's store with twelve orders more of the live breakout's, each placed on the night as M1's was.
    static TemporaryStore WaitingPagesStore()
    {
        var store = StockPageStore();

        for (var order = 1; order <= 12; order++)
        {
            store.Execute(
                "INSERT INTO index_rule_trade (candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk, plan) " +
                $"SELECT candidate, index_code, family, 'W{order:00}', session_date, {order + 1}, entry, stop, target, trail, cap, risk_moves, reward_to_risk, plan FROM index_rule_trade WHERE ticker = 'M1' AND session_date = '{IndexNight}';");
            PickBar(store, FormattableString.Invariant($"W{order:00}"), IndexNight, "50");
        }

        return store;
    }

    // The picker's store of twelve nights with twelve picks more on its last session, none of whose opens has come.
    static TemporaryStore PickerPagesStore()
    {
        var store = PickerTabsStore();

        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AX', '2026-11-20', '[]', 0, '{}', '[]');");
        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code) VALUES "
            + "('judge-tabs-last', '2026-11-20', 'v', 1, 20261124, 'picked', '2026-11-20T23:00:00Z', '2026-11-20T23:10:00Z', 500, 12, 2, 0, '', 'GSPC');");

        for (var rank = 1; rank <= 12; rank++)
        {
            store.Execute(
                "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance) VALUES "
                + $"('2026-11-20', {rank}, 'judge-tabs-last', 'GSPC', 'Z{rank:00}', '1 week', '{JudgeMenu.Whole}', 'A reason.', '100', 2.0, '98', '104', NULL);");
            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('Z{rank:00}', '2026-11-20', 'atr14', 2.0, 14);");
            PickBar(store, FormattableString.Invariant($"Z{rank:00}"), "2026-11-20", "100");
        }

        return store;
    }

    // Each sold on its stop, its take-profit, its time limit and at a reshuffle. The card on the stock's page and the trade's row
    // on Closed trades give one reason, the days it was held and the price it sold at, and the card's link opens the row's own page.
    [Fact]
    public async Task ATradeSoldEachOfItsFourWaysReadsAlikeOnItsStocksPageAndOnAccounts()
    {
        using var store = await FourSalesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!));

        var closed = await Page("#/paper/closed?universe=400");
        var pullback = SetupNames.WhoOf("pullback", "S&P 400");
        var heavyweight = SetupNames.WhoOf(HeavyweightRule.Name, "S&P 400");

        foreach (var (ticker, who, listed, rows, why, held) in new[]
        {
            ("C2", pullback, new DateOnly(2026, 9, 28),
                "Bought: on 28 Sep at $30.00 | Sold: on 30 Sep at $26.40, 33 shares, at the next open after closing under its stop of $27.00 | Result on the rule's account: 33 shares, -$119, after trading costs / -12.0% of cost, with trading costs / -12.0% in price · -$1.20 per $1 risked | Held: 3 trading days | Its stop · take-profit were: $27.00 · $36.00",
                "At the next open after closing under its stop of $27.00", "3 trading days"),
            ("C1", pullback, new DateOnly(2026, 9, 28),
                "Bought: on 28 Sep at $20.00 | Sold: on 1 Oct at $24.00, 50 shares, on its take-profit | Result on the rule's account: 50 shares, +$200, after trading costs / +20.0% of cost, with trading costs / +20.0% in price · +$2.00 per $1 risked | Held: 4 trading days | Its stop · take-profit were: $18.00 · $24.00",
                "On its take-profit", "4 trading days"),
            ("T1", pullback, new DateOnly(2026, 9, 28),
                "Bought: on 28 Sep at $40.00 | Sold: on 1 Oct at $41.00, 25 shares, on its time limit | Result on the rule's account: 25 shares, +$25, after trading costs / +2.5% of cost, with trading costs / +2.5% in price · +$0.25 per $1 risked | Held: 4 trading days | Its stop · take-profit were: $36.00 · $52.00",
                "On its time limit", "4 trading days"),
            ("B1", heavyweight, new DateOnly(2026, 9, 1),
                "Bought: on 1 Sep at $50.00 | Sold: on 1 Oct at $55.00, 9 shares, as it was no longer the leader | Result on the rule's account: 9 shares, +$45, after trading costs / +10.0% of cost, with trading costs / +10.0% in price | Held: 22 trading days | Its stop · take-profit were: no price stop · sells by its rule",
                "As it was no longer the leader", "22 trading days"),
        })
        {
            var key = OrderStatuses.Key(who, ticker, listed);
            var page = await Page("#/chart/" + ticker);
            var card = CardOf(page, key);
            var row = RowOfTrade(closed, key);

            Assert.Equal(rows, Rows(card));
            Assert.Contains("<dt>Sold</dt><dd data-words>", card, StringComparison.Ordinal);
            // Its rows hold the night's words, so no line repeats them.
            Assert.DoesNotContain("sk-words", card, StringComparison.Ordinal);
            Assert.Matches($"<tr data-plan-of=\"[^\"]+\"><td><a href=\"[^\"]+\" data-its-night=\"{listed.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)}\">{listed.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture)}</a></td><td>{Regex.Escape(who.Split(" on the ")[0])}[^<]*</td><td>[^<]*</td><td class=\"r {(ticker == "C2" ? "loss" : "gain")}\">", page.ReplaceLineEndings(" "));
            Assert.Contains($"<td data-why-sold data-as-worded>{why}<span class=\"row-note\" data-held>held {held}</span> <a class=\"rpl-link\" data-replay-link href=\"#/paper/replay/{Uri.EscapeDataString(key)}?universe=400\">Day by day</a></td>", row, StringComparison.Ordinal);
            Assert.Contains($"<p class=\"sk-row\"><span data-on-index>S&P 400</span> · <a href=\"#/paper/closed?universe=400&trade={Uri.EscapeDataString(key)}\" data-its-row>Its row in Closed trades</a> · <a class=\"rpl-link\" data-replay-link href=\"#/paper/replay/{Uri.EscapeDataString(key)}?universe=400\">Day by day</a></p>", card, StringComparison.Ordinal);
        }
    }

    // The picker's store with version 1 of the S&P 500's made on 20 Nov and run beside the running version on 19 Nov on paper
    // only, buying DDD and BBB.
    static TemporaryStore PaperOnlyStore()
    {
        var store = PickerStatesStore();

        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('GSPC', 1, NULL, NULL, NULL, 'past cases', NULL, '2026-11-18', 'r', '2026-11-18T13:00:00Z');");
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', 1, 'paper', '2026-11-18', 'made', '2026-11-18T13:00:00Z');");
        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
            + "('pick-19-500-paper-1', '2026-11-19', 'w', 2, 20261119, 'picked', '2026-11-20T02:00:00Z', '2026-11-20T02:10:00Z', 5, 2, 2, 0, '', 'GSPC', 'paper');");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) VALUES "
            + $"('2026-11-19', 1, 'pick-19-500-paper-1', 'GSPC', 'DDD', '1 week', '{JudgeMenu.Whole}', 'On paper only.', '100', 2.0, '98', '104', NULL, 'rsi,depth,strength', 1), "
            + $"('2026-11-19', 2, 'pick-19-500-paper-1', 'GSPC', 'BBB', '1 week', '{JudgeMenu.Whole}', 'On paper only.', '100', 2.0, '98', '104', NULL, 'rsi,depth,strength', 1);");

        return store;
    }

    // Every trade and every order on the pages of five constructed stores: the rules' and the books' on the S&P 400; the orders
    // still waiting, fourteen of one rule's over two pages; the AI stock picker's earlier version; a version of its on paper only,
    // whose account the trades page offers where a link opens it; and the picker's eighteen closed trades and twelve picks of its
    // last night, each over two pages. Each card's link opens a page drawn for the trade's own index which holds the trade's own row.
    // see: A trade's link opens the page of the account that holds it, at that trade
    [Theory]
    [InlineData("sales", 4)]
    [InlineData("plans", 14)]
    [InlineData("versions", 2)]
    [InlineData("paper", 4)]
    [InlineData("pages", 36)]
    public async Task EveryCardsLinkOpensThePageHoldingItsRowOnItsOwnIndex(string which, int atLeast)
    {
        using var store = which switch { "sales" => await FourSalesStore(), "plans" => WaitingPagesStore(), "versions" => PickerStatesStore(), "paper" => PaperOnlyStore(), _ => PickerPagesStore() };
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!));

        // Each stock's page reads the closes as they traded, which the picker's stores leave out.
        store.Execute("UPDATE bar SET raw_close = close WHERE raw_close IS NULL;");

        var reads = new ReadApi(store.DatabaseFile, Core.Time.SystemClock.ForUnitedStatesSessions());
        var night = (await reads.NewestNightAsync())!.Value;
        var opened = 0;

        foreach (var code in AccountOrderWork.Indices)
        {
            var book = await reads.OrderStatusesAsync(code, night, AccountFile.Read(store.Root) ?? AccountSettings.Example);

            foreach (var state in book.States.Where(state => state.Kind is OrderStatus.Waiting or OrderStatus.Bought or OrderStatus.Sold))
            {
                var key = OrderStatuses.Key(state.Who, state.Ticker, state.Listed);
                var (words, href) = SinglePageApp.TradeRow(state);
                var stock = await Page("#/chart/" + state.Ticker);
                var index = Universes.ByCode(state.Index)!;

                // On its own card, under its account's own tab; a version of the picker's that picks no more has none.
                var tabbed = !OrderChanges.PicksNoMore(state.Who);

                if (!tabbed)
                {
                    Assert.DoesNotContain($"<a href=\"{href}\" data-its-row>", stock, StringComparison.Ordinal);
                    Assert.DoesNotContain("data-key=\"" + key + "\"", stock, StringComparison.Ordinal);
                }
                else
                {
                    Assert.Contains($"<a href=\"{href}\" data-its-row>{words}</a>", stock, StringComparison.Ordinal);
                }

                Assert.Contains("universe=" + index.Word + "&", href, StringComparison.Ordinal);

                var target = await Page(href);

                var row = RowOfTrade(target, key);

                // The row stands in no fold still closed.
                var folds = new Stack<string>();

                foreach (Match fold in Regex.Matches(target[..target.IndexOf(row, StringComparison.Ordinal)], "<details[^>]*>|</details>"))
                {
                    if (fold.Value[1] == '/')
                    {
                        folds.Pop();
                    }
                    else
                    {
                        folds.Push(fold.Value);
                    }
                }

                Assert.DoesNotContain(folds, fold => !fold.EndsWith(" open>", StringComparison.Ordinal));

                // A sale's reason is one on its stock's page and in its row.
                if (state.Kind == OrderStatus.Sold)
                {
                    var why = TradeWords.Why(state)!;

                    Assert.Contains(state.Family is null ? $"<b data-why-sold data-as-worded>{WhyFirst(why)}</b>" : $"<td data-why-sold data-as-worded>{why}<span class=\"row-note\" data-held>held ", row, StringComparison.Ordinal);

                    if (tabbed)
                    {
                        Assert.Contains($"<dt>Sold</dt><dd data-words>{TradeWords.Sold(state)}</dd>", stock, StringComparison.Ordinal);
                    }
                }

                opened++;
            }
        }

        Assert.True(opened >= atLeast, $"{which} opened {opened}");

        // The version on paper only is offered on the page its link opens, and on no other.
        if (which == "paper")
        {
            var itsOwn = OrderChanges.VersionWho(1, "S&P 500");
            var state = Assert.Single((await reads.OrderStatusesAsync("GSPC", night, AccountFile.Read(store.Root)!)).States, state => state.Who == itsOwn && state.Ticker == "DDD");

            Assert.Contains("data-account=\"paper-1\"", await Page(SinglePageApp.TradeRow(state).Href), StringComparison.Ordinal);
            Assert.DoesNotContain("data-account=\"paper-1\"", await Page("#/picker/trades?universe=500"), StringComparison.Ordinal);
        }
    }

    // BBB, bought on 20 Nov by the running version and by the version on paper, both holding it on the night of 25 Nov: its page gives
    // each a tab, the running version's open and the other marked as kept to compare, and the picker's trades page draws both trades,
    // each under its account's one name. The fixed 5, stopped, holds it nowhere.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    // see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
    // see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled
    [Fact]
    public async Task AStockTwoOfThePickersVersionsHoldHasATabForEachOnItsPageAndBothTradesOnThePickers()
    {
        using var store = PaperOnlyStore();

        store.Execute("UPDATE listing SET session_date = '2026-11-25' WHERE session_date = '2026-11-27';");
        store.Execute("UPDATE bar SET raw_close = close WHERE raw_close IS NULL;");

        using var host = new Host(store.Root, asSent: true);
        using var client = host.CreateClient();

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!));

        const string Running = "The AI stock picker, version 3, running since 19 Nov";
        var night = new DateOnly(2026, 11, 25);
        var book = await new ReadApi(store.DatabaseFile, Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("GSPC", night, AccountFile.Read(store.Root)!);
        OrderStatus[] held = [.. book.States.Where(state => state.Ticker == "BBB")];

        Assert.Equal(
            [OrderChanges.Picker + " on the S&P 500", OrderChanges.VersionWho(1, "S&P 500")],
            held.Select(state => state.Who).Order(StringComparer.Ordinal));
        Assert.All(held, state => Assert.Equal(OrderStatus.Bought, state.Kind));

        var stock = await Page("#/chart/BBB");
        var tabs = Regex.Matches(stock, "<button type=\"button\" class=\"rule-link\" data-acct-tab=\"[^\"]+\" aria-pressed=\"(true|false)\"><span>([^<]+)<small>([^<]+)</small></span></button>", RegexOptions.CultureInvariant);

        Assert.Equal(
            [("true", "The AI stock picker", "still held"), ("false", "Reads how past cases ended", MarkRenderer.KeptToCompare + ", still held")],
            tabs.Select(tab => (tab.Groups[1].Value, tab.Groups[2].Value, tab.Groups[3].Value)));

        // Each card stands in its own account's part, the one not chosen hidden, and the picks beneath are the running version's alone.
        Assert.All(held, state => Assert.NotEmpty(CardOf(stock, OrderStatuses.Key(state.Who, "BBB", state.Listed))));
        Assert.Equal(2, Blocks(stock, "<article class=\"sk-plan.*?</article>").Count);
        Assert.Single(Regex.Matches(stock, "<div class=\"sk-acct\" data-acct=\"[^\"]+\" hidden>"));
        Assert.Contains("data-qualified=\"1\"", stock, StringComparison.Ordinal);
        Assert.DoesNotContain("paper only", Regex.Replace(stock, "<[^>]+>", " "), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fixed-5", stock, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.PlansDrawn("BBB", await client.GetStringAsync(SinglePageApp.ServerRouteOf("#/chart/BBB")!), book));

        foreach (var (who, name) in new[]
        {
            (OrderChanges.Picker + " on the S&P 500", Running),
            (OrderChanges.VersionWho(1, "S&P 500"), "Reads how past cases ended, a test on paper"),
        })
        {
            var state = held.Single(one => one.Who == who);
            var trades = await Page(SinglePageApp.TradeRow(state).Href);

            Assert.Contains("data-key=\"" + OrderStatuses.Key(who, "BBB", state.Listed) + "\"", trades, StringComparison.Ordinal);
            Assert.Contains("aria-current=\"true\">" + name + "</a>", trades, StringComparison.Ordinal);
            Assert.DoesNotContain(Running + " (paper only)", trades, StringComparison.Ordinal);
        }
    }

    // M3, filled on 29 Sep under a plan holding it at most 63 trading days, has stood 4 of them on the night, its card says.
    [Fact]
    public async Task AnOpenTradesCardSaysHowManyOfItsDaysItHasUsed()
    {
        using var store = StockPageStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf("#/chart/M3")!));
        var card = Blocks(page, "<article class=\"sk-plan.*?</article>").Single(one => one.Contains("data-state=\"bought\"", StringComparison.Ordinal));

        Assert.Contains("<dt>Held</dt><dd data-held>4 of 63 trading days</dd>", card, StringComparison.Ordinal);
        Assert.Contains("<dt>Bought</dt><dd data-words>on 29 Sep at $48.20", card, StringComparison.Ordinal);
    }

    // The link of a closed trade Accounts lists and of a closed trade on the second page of the AI stock picker's, opened in a
    // browser at each window's width: the row stands marked and whole within the window, and no other is marked.
    [Fact]
    public async Task ACardsLinkBringsItsRowIntoTheWindowAndMarksItAlone()
    {
        using var sales = await FourSalesStore();
        using var pages = PickerPagesStore();

        foreach (var (store, index, who, ticker, listed) in new[]
        {
            (sales, "MID", SetupNames.WhoOf("pullback", "S&P 400"), "T1", new DateOnly(2026, 9, 28)),
            (pages, "GSPC", OrderChanges.Picker + " on the S&P 500", "AX", TabNights[0]),
        })
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
            {
                if (!url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal))
                {
                    return null;
                }

                using var response = await client.GetAsync(new Uri(url).PathAndQuery);

                return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
            }

            await using var browser = await PageBrowser.OpenAsync(Answer);

            Assert.True(browser is not null, "no browser was found, so the card's link went undriven");

            var state = new OrderStatus(index, who, ticker, listed, OrderStatus.Sold) { Family = index == "MID" ? "pullback" : null, BoughtOn = listed };
            var key = OrderStatuses.Key(who, ticker, listed);

            const string Read = """
                (async () => {
                  for (let tries = 0; tries < 300 && !document.querySelector(':is(tr, .pk-line)[data-key].sel'); tries++) { await new Promise((done) => setTimeout(done, 50)); }
                  await new Promise((done) => setTimeout(done, 200));
                  const marked = [...document.querySelectorAll(':is(tr, .pk-line)[data-key].sel')];
                  const box = marked[0].getBoundingClientRect();
                  return JSON.stringify({ keys: marked.map((row) => row.getAttribute('data-key')), whole: box.top >= 0 && box.bottom <= innerHeight && box.height > 0 });
                })()
                """;

            foreach (var window in SiteCopy.Windows)
            {
                using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/" + SinglePageApp.TradeRow(state).Href, window, Read));

                Assert.Equal([key], driven.RootElement.GetProperty("keys").EnumerateArray().Select(one => one.GetString()));
                Assert.True(driven.RootElement.GetProperty("whole").GetBoolean(), $"{key} stands outside the window");
            }
        }
    }

    // The trade an address names picks a row alone, so the sweep and the read-only copy open its page once, without it.
    [Fact]
    public void TheTradeAnAddressNamesIsNoPageOfItsOwn() =>
        Assert.Equal("#/paper/accounts?universe=400", SiteCopy.Canonical("#/paper/accounts?universe=400&trade=Bounce%20in%20an%20uptrend%7CT1%7C2026-09-28"));

    // An open trade's days beside its limit: a rule's its plan's own, the picker's the hold it chose, and none for a book's, which
    // holds until its rule sells it, nor for one sold. Bought on Friday 27 Nov it has stood 4 trading days on Wednesday 2 Dec.
    [Fact]
    public void AnOpenTradesDaysStandBesideTheLimitItsOwnAccountHoldsItTo()
    {
        var bought = new DateOnly(2026, 11, 27);
        var listed = new DateOnly(2026, 11, 25);
        OrderStatus Held(string? family) => new("GSPC", "its account", "COP", listed, OrderStatus.Bought) { Family = family, BoughtOn = bought, Paid = 100m, Shares = 10 };
        var order = new PlanOrder("a plan", "at the open", 100, 1, PlanPoints.TypicalStop(1.5), 95, null, 2, null, [], 3, null, 63);
        PlannedTradeRow[] planned = [new("its account", "GSPC", "pullback", "COP", listed, 1, 100m, 95m, null, null, 63, order, bought, 100m, false, null, null, null)];
        planned = [.. planned, planned[0] with { Family = HeavyweightRule.Name }];
        OrderStatus Picked(string who) => Held(null) with { Who = who };
        var running = OrderChanges.Picker + " on the S&P 500";
        JudgePickRow[] picks = [new(listed, 1, "GSPC", "COP", "2 weeks", JudgeMenu.Whole, "A reason.", 100m, 2.0, 98m, 104m, null, null, null, null, false) { RunId = "picker-1", RunIndex = "GSPC", Version = "aa11", Standing = "running" }];

        Assert.Equal(63, StockPlans.LimitOf(Held("pullback"), planned, picks));
        Assert.Equal(10, StockPlans.LimitOf(Picked(running), planned, picks));
        Assert.Null(StockPlans.LimitOf(Held(HeavyweightRule.Name), planned, picks));
        Assert.Null(StockPlans.LimitOf(Held("pullback") with { Kind = OrderStatus.Sold }, planned, picks));
        Assert.Null(StockPlans.LimitOf(Picked(running) with { Index = "MID" }, planned, picks));

        // Two versions of the picker on paper picked the same stock on the same night to hold for 1 week and for 4, and a replay of
        // the running version for 3 months: each account's trade is held to its own version's pick, and the trained partner's to
        // the 2 weeks it holds every pick for.
        picks =
        [
            picks[0],
            picks[0] with { Hold = "1 week", RunId = "picker-1-paper-2", Version = "bb22", Standing = "paper" },
            picks[0] with { Hold = "4 weeks", RunId = "picker-1-paper-3", Version = "cc33", Standing = "paper" },
            picks[0] with { Hold = "3 months", RunId = "picker-1-replayed", Replayed = true },
        ];
        Assert.Equal([10, 5, 20, 10], new[] { running, OrderChanges.VersionWho(2, "S&P 500"), OrderChanges.VersionWho(3, "S&P 500"), OrderChanges.PartnerWhoOn("S&P 500") }.Select(who => StockPlans.LimitOf(Picked(who), planned, picks)));
        Assert.Null(StockPlans.LimitOf(Picked(OrderChanges.VersionWho(4, "S&P 500")), planned, picks));
        Assert.Null(StockPlans.LimitOf(Picked(OrderChanges.EarlierWho("dd44", "S&P 500")), planned, picks));
        Assert.Equal(5, StockPlans.LimitOf(Picked(OrderChanges.EarlierWho("dd44", "S&P 500")), planned, [.. picks, picks[0] with { Hold = "1 week", RunId = "picker-0", Version = "dd44" }]));
        Assert.Equal("4 of 63 trading days", TradeWords.Held(Held("pullback"), new DateOnly(2026, 12, 2), 63));
        Assert.Equal("4 trading days", TradeWords.Held(Held(HeavyweightRule.Name), new DateOnly(2026, 12, 2)));
        Assert.Equal("1 trading day", TradeWords.Held(Held(HeavyweightRule.Name), bought));
    }

    // Worked by hand: 10 shares bought at 100 with the stop at 95 and sold at 110 made 10 on a risk of 5, so 2 for each 1 risked.
    // The same trade of a book's, whose stop its rule reads and whose account puts up no such risk, has no such figure.
    [Fact]
    public void ABooksSaleIsReadInItsPriceAloneAndARulesInItsPlansRisk()
    {
        var sold = new OrderStatus("GSPC", "its account", "COP", new DateOnly(2026, 11, 25), OrderStatus.Sold)
        {
            Family = "pullback", BoughtOn = new DateOnly(2026, 11, 27), On = new DateOnly(2026, 12, 2), Paid = 100m, Stop = 95m, SoldAt = 110m, Shares = 10,
        };

        Assert.Equal(2.0, TradeWords.PerDollar(sold)!.Value, 9);
        Assert.Null(TradeWords.PerDollar(sold with { Family = HeavyweightRule.Name }));
        Assert.Equal(0.1, TradeWords.Moved(sold, null)!.Value, 9);
        Assert.Equal(0.1, TradeWords.Moved(sold with { Family = HeavyweightRule.Name }, null)!.Value, 9);
    }
}
