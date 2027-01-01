using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Every place a page draws a trade's money draws its account's statement's money and per cent of cost under the trade's key, a
// picker's among them, and the sweep holds the dollar figure drawn beside each mark to it; a replaced setting's trade is drawn in none.
// see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public partial class ReadSurface
{
    // The S&P 400's live breakout, each trade paying a tenth of its risk a share to trade. Listed the week before its
    // registration, and so bought before its first registration: E1 at 50 over a stop of 47 trailing by 3, a limit of 20
    // trading days, closing up to 52.80 and still open on the night; and E2 at 20 over 18, sold on its limit of 3 at 22. Listed
    // by the running revision the week after: R1 at 40 over 37, a limit of 20, closing at 42 and open; and R2 at 30 over 27,
    // sold on its limit of 3 at 31. An account of 10,000 risking one per cent, a tenth of it in one stock. E1 and R1 each have
    // a report due in the next week.
    static TemporaryStore EarlierRevisionStore()
    {
        var store = UniversesStore();
        var live = FreezeTheBreakout(store, "2026-09-21T12:00:00Z");

        ReadByTheLiveBreakout(store, live);

        void Trade(string ticker, string session, string entry, string stop, int cap, string? ended, double? result) =>
            store.Execute(
                "INSERT INTO index_rule_trade (candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk, ended_on, result, cost) VALUES " +
                $"('{Doubled(live)}', 'MID', 'breakout', '{ticker}', '{session}', 1, '{entry}', '{stop}', NULL, '3', {cap}, 1.5, NULL, {Quoted(ended)}, {Number(result)}, 0.1);");

        Trade("E1", "2026-09-14", "50", "47", 20, null, null);
        Trade("E2", "2026-09-15", "20", "18", 3, "2026-09-18", 1.0);
        Trade("R1", "2026-09-28", "40", "37", 20, null, null);
        Trade("R2", "2026-09-28", "30", "27", 3, "2026-10-01", 1.0 / 3);
        FillAtTheirOwnBuy(store);

        string[] september = ["2026-09-14", "2026-09-15", "2026-09-16", "2026-09-17", "2026-09-18", "2026-09-21", "2026-09-22", "2026-09-23", "2026-09-24", "2026-09-25"];
        string[] week = ["2026-09-28", "2026-09-29", "2026-09-30", "2026-10-01", "2026-10-02"];

        foreach (var (session, at) in september.Concat(week).Select((session, at) => (session, at)))
        {
            PickBar(store, "E1", session, (50m + (at * 0.2m)).ToString("0.00", CultureInfo.InvariantCulture));
        }

        foreach (var (session, close) in new[] { ("2026-09-15", "20"), ("2026-09-16", "20"), ("2026-09-17", "21"), ("2026-09-18", "22") })
        {
            PickBar(store, "E2", session, close);
        }

        foreach (var (session, at) in week.Select((session, at) => (session, at)))
        {
            PickBar(store, "R1", session, (40m + (at * 0.5m)).ToString("0.00", CultureInfo.InvariantCulture));
            PickBar(store, "R2", session, at < 3 ? "30" : "31");
        }

        store.Execute(
            "INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at, sector, name) VALUES " +
            "('MID', 'E1', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', 'Early One'), ('MID', 'E2', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', 'Early Two'), " +
            "('MID', 'R1', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', 'Running One'), ('MID', 'R2', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', 'Running Two');");
        store.Execute("INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('E1', '2026-10-02', 'atr14', 1, 14), ('R1', '2026-10-02', 'atr14', 1, 14);");
        store.Execute(
            "INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES " +
            "('E1', '2026-10-07', 'earnings', 'after', '{}', '2026-10-02T21:00:00Z'), ('R1', '2026-10-08', 'earnings', 'after', '{}', '2026-10-02T21:00:00Z');");
        AccountFile.Write(store.Root, new AccountSettings(10_000m, 1m, 1m));

        return store;
    }

    const string RunningKey = "New high on the S&amp;P 400|R1|2026-09-28";

    // Each element opening with the words given, up to the first end after it.
    static string[] Places(string html, string opens, string ends) =>
        [.. Regex.Matches(html, Regex.Escape(opens) + ".*?" + Regex.Escape(ends), RegexOptions.Singleline).Select(one => one.Value)];

    // The places a page draws one trade: its statement's row, its line where the open trades stand, its report's line coming up,
    // and on its stock's page its plan and its report's line, which the page draws for its own stock alone.
    static string[] PlacesOf(string html, string key, string ticker) =>
    [
        .. Places(html, "<tr", "</tr>").Where(row => row.Contains("data-row-of=\"statement-open", StringComparison.Ordinal) && Regex.IsMatch(row, $"href=\"#/chart/{ticker}[\"?]")),
        .. Places(html, "<div class=\"ot-line\"", "</div>").Where(line => line.Contains($"data-key=\"{key}\"", StringComparison.Ordinal)),
        .. Places(html, "<div class=\"cg-line\" data-nc-of=\"earnings\"", "</div></div>").Where(line => line.Contains($"data-keys=\"{key}\"", StringComparison.Ordinal)),
        .. Places(html, "<article class=\"sk-plan", "</article>").Where(plan => plan.Contains($"data-key=\"{key}\"", StringComparison.Ordinal)),
        .. Places(html, "<li data-due-kind=\"earnings\"", "</li>"),
    ];

    // The dollar figure drawn last before the nth mark of a trade's key moved by five dollars.
    static string PlantedDrawnMoney(string html, string key, int nth)
    {
        var mark = Regex.Matches(html, $"data-oc-key=\"{Regex.Escape(key)}\"")[nth];
        var money = Regex.Matches(html[..mark.Index], "\\$(?<at>[\\d,]+)").Last().Groups["at"];
        var moved = decimal.Parse(money.Value, NumberStyles.Number, CultureInfo.InvariantCulture) + 5m;

        return html[..money.Index] + moved.ToString("#,0", CultureInfo.InvariantCulture) + html[(money.Index + money.Length)..];
    }

    // The S&P 400's live breakout with R1, bought by its running revision: Accounts' statement, where the open trades stand and what
    // is coming up, and its stock's page with its plan and its line coming up, each draw the trade's money and per cent of cost as
    // the account's statement holds them under its key. R1 pays a tenth of its $3 risk, half at the buy: 25 shares at $40.00 and
    // $3.75, $1,003.75, worth $1,050.00 at $42.00, +$46.25 and 4.6% of cost where its price moved 5.0%. A money moved where it is
    // drawn, and a mark moved on Accounts' statement alone, are each found. E1 and E2, bought before that revision, are on none of
    // the pages, and their rows stay stored.
    [Fact]
    public async Task AnOpenTradeDrawsItsStatementsMoneyUnderOneKeyOnEveryPageAndAReplacedSettingsIsDrawnOnNone()
    {
        using var store = EarlierRevisionStore();

        var accounts = SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Mid);
        var stock = SiteSweep.OnIndex(SinglePageApp.ChartRoute + "R1", Universes.Mid);
        var pages = await MoneyPagesAsync(store, Universes.Mid, accounts, SiteSweep.OnIndex(SinglePageApp.PaperClosedRoute, Universes.Mid));
        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);

        var onAccounts = PlacesOf(pages[accounts].Html, RunningKey, "R1");
        var onItsPage = PlacesOf(pages[stock].Html, RunningKey, "R1");

        Assert.Equal((3, 2), (onAccounts.Length, onItsPage.Length));
        Assert.All(onAccounts.Concat(onItsPage), place => Assert.Contains($"data-oc-key=\"{RunningKey}\" data-oc-result=\"46.25\" data-oc-cost=\"1003.75\" data-oc-buy=\"40.00\"", place, StringComparison.Ordinal));
        Assert.All(onAccounts, place => Assert.Contains("4.6%</span> of cost, with trading costs, so far", place, StringComparison.Ordinal));

        Assert.DoesNotContain(pages.Values, page => Regex.IsMatch(page.Html, "\\bE[12]\\b"));
        Assert.Equal(2, Scalar(store, "SELECT COUNT(*) FROM index_rule_trade WHERE ticker IN ('E1', 'E2');"));

        // R1's money moved where its statement draws it, and its mark moved on that row alone.
        for (var nth = 0; nth < 3; nth++)
        {
            var moved = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [accounts] = pages[accounts] with { Html = PlantedDrawnMoney(pages[accounts].Html, RunningKey, nth) } });

            Assert.Contains(moved, one => one.StartsWith(accounts + ": ", StringComparison.Ordinal) && one.Contains("stands beside", StringComparison.Ordinal));
        }

        var statementRow = onAccounts[0];
        var planted = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [accounts] = pages[accounts] with { Html = pages[accounts].Html.Replace(statementRow, statementRow.Replace("data-oc-result=\"46.25\"", "data-oc-result=\"47.25\"", StringComparison.Ordinal), StringComparison.Ordinal) } });

        Assert.Contains(planted, one => one.StartsWith(accounts + ": ", StringComparison.Ordinal) && one.Contains("drawn two ways on this page", StringComparison.Ordinal));
    }

    // Closed trades' table of every running revision's trades, and the breakout page's open trades, its closed tab and its last five
    // days: each draws the trade's money and per cent of cost as its account's statement holds them, under its key. R1 open at
    // +$46.25 on $1,003.75, 4.6% of cost where its price moved 5.0%; R2 sold at $31.00, 33 shares at $30.00 and $4.95 to trade,
    // $994.95, and $4.95 to sell, +$23.10 and 2.3% of cost where its price moved 3.3%. A mark moved in any one of the four is found.
    [Fact]
    public async Task EachTableOfATradesResultDrawsItsStatementsMoneyAndPerCentOfCostAndAMovedMarkIsFound()
    {
        using var store = EarlierRevisionStore();

        var closed = SiteSweep.OnIndex(SinglePageApp.PaperClosedRoute, Universes.Mid);
        var rule = SiteSweep.OnIndex(SinglePageApp.PaperRuleRoute + "breakout", Universes.Mid);
        var pages = await MoneyPagesAsync(store, Universes.Mid, closed, rule);
        var clean = await TradeMoneyFound(pages);

        Assert.Equal([], clean);

        const string soldKey = "New high on the S&amp;P 400|R2|2026-09-28";
        const string open = "data-oc-result=\"46.25\" data-oc-cost=\"1003.75\" data-oc-buy=\"40.00\"";
        const string sold = "data-oc-result=\"23.10\" data-oc-cost=\"994.95\" data-oc-buy=\"30.00\" data-oc-sale=\"31.00\"";

        foreach (var (address, opens, key, mark, share) in new[]
        {
            (closed, "<table class=\"paper-combined-table\"", RunningKey, open, "4.6%</span> of cost, with trading costs"),
            (rule, "<table class=\"list-table revision-open\"", RunningKey, open, "4.6%</span> of cost, with trading costs"),
            (rule, "<table class=\"list-table revision-closed\"", soldKey, sold, "2.3%</span> of cost, with trading costs"),
            (rule, "<table class=\"paper-bought paper-recent\"", soldKey, sold, "2.3%</span> of cost, with trading costs"),
        })
        {
            var table = Assert.Single(Places(pages[address].Html, opens, "</table>"));

            Assert.Contains($"data-oc-key=\"{key}\" {mark}", table, StringComparison.Ordinal);
            Assert.Contains(share, table, StringComparison.Ordinal);

            var result = Regex.Match(mark, "data-oc-result=\"(?<at>[\\d.]+)\"").Groups["at"].Value;
            var moved = table.Replace(mark, mark.Replace(result, (decimal.Parse(result, CultureInfo.InvariantCulture) + 1m).ToString("0.00", CultureInfo.InvariantCulture), StringComparison.Ordinal), StringComparison.Ordinal);
            var found = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [address] = pages[address] with { Html = pages[address].Html.Replace(table, moved, StringComparison.Ordinal) } });

            Assert.True(found.Any(one => one.StartsWith(address + ": ", StringComparison.Ordinal)), $"{opens}: {string.Join(" / ", found)}");
        }
    }

    // The same store with R3 and R4, listed by the running revision with no round trip stored and no bar held on the session each was
    // bought, so its own account's walk prices them none: R3 at 30 over 27, 33 shares at $30.00, $990.00, worth $1,039.50 at $31.50,
    // +$49.50 and 5.0%, with a report due in the next week; and R4 at 20 over 18, sold on its limit of 3 at 22, 10.0%.
    static TemporaryStore UnchargedTradesStore()
    {
        var store = EarlierRevisionStore();

        store.Execute(
            "INSERT INTO index_rule_trade (candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk, ended_on, result, cost) " +
            "SELECT candidate, 'MID', 'breakout', 'R3', '2026-09-29', 1, '30', '27', NULL, '3', 20, 1.5, NULL, NULL, NULL, NULL FROM index_rule_trade WHERE ticker = 'R1' UNION ALL " +
            "SELECT candidate, 'MID', 'breakout', 'R4', '2026-09-29', 2, '20', '18', NULL, '3', 3, 1.5, NULL, '2026-10-02', 1.0, NULL FROM index_rule_trade WHERE ticker = 'R1';");
        FillAtTheirOwnBuy(store);

        foreach (var (session, close) in new[] { ("2026-09-28", "30"), ("2026-09-30", "30.50"), ("2026-10-01", "31"), ("2026-10-02", "31.50") })
        {
            PickBar(store, "R3", session, close);
        }

        foreach (var (session, close) in new[] { ("2026-09-28", "20"), ("2026-09-30", "20"), ("2026-10-01", "21"), ("2026-10-02", "22") })
        {
            PickBar(store, "R4", session, close);
        }

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at, sector, name) VALUES ('MID', 'R3', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', 'Running Three'), ('MID', 'R4', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', 'Running Four');");
        store.Execute("INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('R3', '2026-10-02', 'atr14', 1, 14);");
        store.Execute("INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES ('R3', '2026-10-08', 'earnings', 'after', '{}', '2026-10-02T21:00:00Z');");

        return store;
    }

    // Four trades of one rule, each read on Accounts, Closed trades, its stock's page and its replay where one is drawn: R1 and R2,
    // whose round trip the rule's walk priced, read their per cent of cost with trading costs; R3 and R4, which it priced none, read
    // theirs before trading costs. An open one adds "so far", the line of its plan on its stock's page reads the same, and no
    // column's meaning says the costs are in.
    // see: A trade its account charged no trading cost has its per cent read as before trading costs on every page
    [Fact]
    public async Task ATradesPerCentOfCostSaysWhetherItsAccountChargedItsTradingCostOnEveryPage()
    {
        using var store = UnchargedTradesStore();

        var accounts = SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Mid);
        var closed = SiteSweep.OnIndex(SinglePageApp.PaperClosedRoute, Universes.Mid);
        var pages = await MoneyPagesAsync(store, Universes.Mid, accounts, closed);
        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);

        const string rule = "New high on the S&P 400";
        const string with = "of cost, with trading costs";
        const string before = "of cost, before trading costs";

        foreach (var (key, words, open) in new[]
        {
            ($"{rule}|R1|2026-09-28", "+4.6% " + with + ", so far", true),
            ($"{rule}|R2|2026-09-28", "+2.3% " + with, false),
            ($"{rule}|R3|2026-09-29", "+5.0% " + before + ", so far", true),
            ($"{rule}|R4|2026-09-29", "+10.0% " + before, false),
        })
        {
            var ticker = key.Split('|')[1];
            var stock = pages[SinglePageApp.ChartRoute + ticker].Html;

            string[] Read(string html) => [.. SiteSweep.CostShares(html).Where(share => share.Key == key).Select(share => share.Words)];

            // Everywhere a page names the trade it reads the same words, on each page the trade is on; its card on its stock's page alone
            // leaves "so far" to the heading its money stands under.
            var card = Assert.Single(Places(stock, "<article class=\"sk-plan", "</article>"), one => one.Contains($"data-key=\"{System.Net.WebUtility.HtmlEncode(key)}\"", StringComparison.Ordinal));

            Assert.Equal([open ? words[..^", so far".Length] : words], Read(card));
            Assert.Equal(open, card.Contains("<dt>So far</dt>", StringComparison.Ordinal));
            Assert.All(pages.Values.SelectMany(page => Read(page.Html.Replace(card, string.Empty, StringComparison.Ordinal))), one => Assert.Equal(words, one));
            Assert.NotEmpty(Read(pages[closed].Html));
            Assert.NotEmpty(Read(stock));

            if (open)
            {
                // Accounts' statement, where the open trades stand, and its report coming up.
                Assert.Equal(3, PlacesOf(pages[accounts].Html, System.Net.WebUtility.HtmlEncode(key), ticker).Count(place => Read(place).Length == 1));
                Assert.Contains(Places(stock, "<tr data-plan-of=", "</tr>"), row => Read(row).Length == 1);
            }
            else
            {
                // A replay is drawn from the day a trade was bought, which R4 has no bar of.
                Assert.Equal(words == "+10.0% " + before ? 0 : 1, pages.Values.Count(page => page.Address.StartsWith(SinglePageApp.ReplayRoute, StringComparison.Ordinal) && Read(page.Html).Length > 0));

                // The money above the per cent on its stock's card says the same of the costs: made before them where the account
                // charged none, and after them where it did.
                var money = System.Net.WebUtility.HtmlDecode(Assert.Single(Regex.Matches(stock, "data-result><span[^>]*>(?<said>[^<]*)</span>")).Groups["said"].Value);

                Assert.EndsWith(words == "+10.0% " + before ? ", " + SinglePageApp.BeforeCosts : ", " + SinglePageApp.AfterCosts, money, StringComparison.Ordinal);
            }
        }

        // Closed trades' own columns of a trade's result, open and closed, each say what it is of and leave the costs to the row.
        Assert.Equal(2, Regex.Count(pages[closed].Html, "with its money and its per cent of cost beneath, as its account's statement holds them"));
        Assert.All(pages.Values, page => Assert.DoesNotContain("per cent of cost with trading costs", page.Html, StringComparison.Ordinal));
    }

    // The words come from the charge alone: a round trip priced at nothing is a charge of nothing and reads with trading costs,
    // whatever revision the trade is of, and none priced reads before them; and a stock's plan's result reads the same words for
    // the trade its account's statement holds, 10 shares at $50.00 worth $550.00, 10.0% over its cost.
    [Fact]
    public void ATradesWordsForItsPerCentOfCostAreReadFromItsOwnCharge()
    {
        static EquityBrief.Core.Paper.StatementTrade Held(decimal? roundTrip, bool open, string? version) =>
            new(new PaperTrade("AAA", Sep(16), 50m, null, open ? null : Sep(23), open ? null : 55m, roundTrip, 0), 10, 500m, 550m, open, true) { Version = version };

        static string PlansResult(EquityBrief.Core.Paper.StatementTrade trade)
        {
            var state = new EquityBrief.Core.Paper.OrderStatus("MID", "New high on the S&P 400", "AAA", Sep(15), trade.Open ? EquityBrief.Core.Paper.OrderStatus.Bought : EquityBrief.Core.Paper.OrderStatus.Sold)
            {
                Family = "breakout", BoughtOn = Sep(16), Paid = 50m, Shares = 10, On = trade.Open ? Sep(16) : Sep(23), SoldAt = trade.Open ? null : 55m,
            };

            return Assert.Single(StockPlans.Of("AAA", new EquityBrief.Core.Paper.OrderStatusBook(Sep(25), true, [state]), 55m, [], null, null, _ => null, "400", statedOf: _ => trade).Every).Result;
        }

        foreach (var version in new[] { null, "breakout-v1" })
        {
            foreach (var (roundTrip, open, words) in new (decimal?, bool, string)[]
            {
                (0m, false, "of cost, with trading costs"),
                (0.4m, true, "of cost, with trading costs, so far"),
                (null, false, "of cost, before trading costs"),
                (null, true, "of cost, before trading costs, so far"),
            })
            {
                var trade = Held(roundTrip, open, version);

                Assert.Equal(words, EquityBrief.Web.Marks.MarkRenderer.OfCostSaid(trade));
                Assert.Equal("+10.0% " + words, PlansResult(trade));
            }
        }
    }

    // Home and Plans of the night of 2 Oct, on which the breakout's account bought M2 at $47.50 on its order of 30 Sep. Sold on
    // 2 Oct itself, the card each draws for it says its money is after its trading costs where the trade has a round trip its
    // account charged, and before them where it has none. Sold on 5 Oct, the night of 2 Oct still shows it as that night left it:
    // held, with no sale named, and its money before the cost of a sale that had not been made.
    // see: A sold trade its account charged no trading cost says its money is before trading costs as its per cent does
    [Theory]
    [InlineData(true, "2026-10-05", "5 Oct")]
    [InlineData(false, "2026-10-05", "5 Oct")]
    [InlineData(true, "2026-10-02", "2 Oct")]
    [InlineData(false, "2026-10-02", "2 Oct")]
    public async Task ACardOfAnEarlierNightsBuyThatHasSoldSaysWhetherItsAccountChargedItsTradingCosts(bool charged, string sold, string said)
    {
        using var store = PlanTradesStore();

        store.Execute($"UPDATE index_rule_trade SET ended_on = '{sold}', result = 2.0 / 3, cost = {(charged ? "0.1" : "NULL")} WHERE ticker = 'M2' AND session_date = '2026-09-30';");
        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at) " +
            $"SELECT 'index_rule_trade', 'MID', candidate, 'M2', session_date, '{IndexNight}', '47.5', NULL, 2.0 / 3, NULL, NULL, NULL, NULL, '2026-10-05T21:00:00Z' FROM index_rule_trade WHERE ticker = 'M2' AND session_date = '2026-09-30';");

        // With no round trip stored and no bar held on the session it was bought, its account's walk prices it none.
        if (!charged)
        {
            store.Execute($"DELETE FROM bar WHERE ticker = 'M2' AND session_date = '{IndexNight}';");
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var home = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/home/{IndexNight}?universe=400"));
        var plans = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));
        var thatNight = string.CompareOrdinal(sold, $"{IndexNight}") <= 0;
        var own = charged && thatNight ? SinglePageApp.AfterCosts : SinglePageApp.BeforeCosts;
        var card = Assert.Single(Places(home, "<article class=\"bt-card fam-edge\" data-family=\"breakout\" data-ticker=\"M2\"", "</article>"));
        var plan = Assert.Single(Places(plans, "<article class=\"pl-plan", "</article>"), one => one.Contains("data-plan=\"M2\" data-g=\"bought\"", StringComparison.Ordinal));

        Assert.Equal(thatNight, card.Contains($"sold on {said}", StringComparison.Ordinal));
        Assert.Matches($"<p class=\"bt-money\"[^>]*>[^<]*, {own}\\.</p>", card);
        Assert.Matches($"<div data-figure=\"rule-account\">.*?<dd[^>]*>[^<]*, {own}</dd>", plan);
    }

    // Two accounts that made one buy and one sale alike, one charged its trading costs and one not, have a card each on the stock's
    // page, under their own tabs: each says of its own money whether its own account charged them, whichever stands first.
    // see: A trade its account charged no trading cost has its per cent read as before trading costs on every page
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EachAccountOfABuyMadeAlikeSaysWhetherItsOwnMoneyIsAfterItsCosts(bool firstCharged)
    {
        static EquityBrief.Core.Paper.OrderStatus Sold(string who, string family) => new("MID", who, "AAA", Sep(15), EquityBrief.Core.Paper.OrderStatus.Sold)
        {
            Family = family, BoughtOn = Sep(16), Paid = 50m, Shares = 10, On = Sep(23), SoldAt = 55m, Money = "10 shares, +$50.00", Stop = 46m,
        };

        EquityBrief.Core.Paper.OrderStatus[] states = [Sold("Bounce in an uptrend on the S&P 400", "pullback"), Sold("New high on the S&P 400", "breakout")];
        var view = StockPlans.Of("AAA", new EquityBrief.Core.Paper.OrderStatusBook(Sep(25), true, states), 55m, [], null, null, _ => null, "400",
            statedOf: state => new(new PaperTrade("AAA", Sep(16), 50m, null, Sep(23), 55m, state.Family == "pullback" == firstCharged ? 0.4m : null, 0), 10, 500m, 550m, false, true));
        var html = System.Net.WebUtility.HtmlDecode(new EquityBrief.Web.Marks.MarkRenderer().StockPlans(view));

        string Said(EquityBrief.Core.Paper.OrderStatus state) =>
            Assert.Single(Regex.Matches(CardOf(html, EquityBrief.Core.Paper.OrderStatuses.Key(state.Who, state.Ticker, state.Listed)), "data-result><span[^>]*>(?<said>[^<]*)</span>")).Groups["said"].Value;

        var (own, other) = firstCharged ? (SinglePageApp.AfterCosts, SinglePageApp.BeforeCosts) : (SinglePageApp.BeforeCosts, SinglePageApp.AfterCosts);

        Assert.Equal(2, view.Accounts.Count);
        Assert.Equal(("10 shares, +$50, " + own, "10 shares, +$50, " + other), (Said(states[0]), Said(states[1])));
    }

    // The replayed RPL sale, 100 shares bought at $50.00, as an account holds it with a round trip of $2.00 a share, half of it,
    // $100.00, paid at the buy: its cost is $5,100.00. Each day draws its money before trading costs over that cost, on its
    // highest close +$440.00 and 8.6% of cost where its price had moved 8.8%, and on the day it sold -$160.00 and -3.1% where
    // its price had moved -3.2%.
    [Fact]
    public void AReplaysDayDrawsItsMoneyOverTheCostWithTradingCostsWhereItsPriceMovedOtherwise()
    {
        var replay = EquityBrief.Core.Paper.TradeReplays.Of(ReplayedSale, ReplayedSessions, ReplayedStops)!;
        var stated = new EquityBrief.Core.Paper.StatementTrade(new PaperTrade("RPL", Sep(16), 50m, 46m, Sep(23), 48.4m, 2m, 1), 100, 5_100m, 4_740m, false, true);
        var page = new EquityBrief.Web.Marks.MarkRenderer().ReplayCards(new EquityBrief.Web.Marks.ReplayView(replay, null, string.Empty, "S&P 400", null, null, null) { Stated = stated });

        string Then(string on) => Regex.Match(page, $"<tr data-rpl-day=\"[^\"]*\" data-on=\"{on}\"[^>]*data-rpl-then=\"(?<then>[^\"]*)\"").Groups["then"].Value;

        Assert.Equal("+$440.00 \u00b7 +8.6% of cost", Then("2026-09-18"));
        Assert.Equal("-$160.00 \u00b7 -3.1% of cost", Then("2026-09-23"));
        Assert.Contains("-3.1% of cost", Regex.Match(page, "data-rpl-box[^>]*>.*?</div>", RegexOptions.Singleline).Value, StringComparison.Ordinal);
    }

    // R1, which pays its trading cost, drawn where the open trades stand, coming up and on its stock's page: its money moved by
    // five dollars beside any one of its marks is found, its marks themselves left as they are.
    [Fact]
    public async Task TheMoneyDrawnBesideACostedOpenTradesMarkIsHeldToItWhereverItIsDrawn()
    {
        using var store = EarlierRevisionStore();

        var accounts = SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Mid);
        var chart = SiteSweep.OnIndex(SinglePageApp.ChartRoute + "R1", Universes.Mid);
        var pages = await MoneyPagesAsync(store, Universes.Mid, accounts, chart);
        var clean = await TradeMoneyFound(pages);

        Assert.Equal([], clean);

        foreach (var address in new[] { accounts, chart })
        {
            var marks = Regex.Matches(pages[address].Html, $"data-oc-key=\"{Regex.Escape(RunningKey)}\"").Count;

            Assert.True(marks >= 3, $"{address} draws R1 {marks} times");

            for (var nth = 0; nth < marks; nth++)
            {
                var html = PlantedDrawnMoney(pages[address].Html, RunningKey, nth);
                var found = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [address] = pages[address] with { Html = html } });

                Assert.Contains(found, one => one.StartsWith(address + ": ", StringComparison.Ordinal) && one.Contains("stands beside", StringComparison.Ordinal));
            }
        }
    }

    // Version 1 of the picker on the S&P 500, kept on paper only, holding DDD for two weeks from its buy at 100 and paying half
    // of 0.5 per cent of its buy each way, with a report due the next week: Accounts' line coming up draws DDD's money and per
    // cent of cost from that version's own statement under its key, 0.0% in price coming to -0.2% of cost, as its trades page
    // draws them; a mark moved on that line is found against that page, and the money drawn beside it moved is found too.
    [Fact]
    public async Task APaperVersionsTradeOnAComingUpLineDrawsItsOwnStatementsMoneyAndADifferenceIsFound()
    {
        using var store = PaperOnlyStore();

        store.Execute("UPDATE judge_pick SET hold = '2 weeks' WHERE run_id = 'pick-19-500-paper-1' AND ticker = 'DDD';");
        store.Execute("INSERT INTO member_reading (index_code, session_date, ticker, cost) VALUES ('GSPC', '2026-11-19', 'DDD', 0.5);");
        store.Execute("INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES ('DDD', '2026-12-02', 'earnings', 'after', '{}', '2026-11-27T21:00:00Z');");

        var key = System.Net.WebUtility.HtmlEncode(EquityBrief.Core.Paper.OrderStatuses.Key(EquityBrief.Core.Paper.OrderChanges.VersionWho(1, "S&P 500"), "DDD", RunningPromptNight));
        var accounts = SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Large);
        var trades = $"{SinglePageApp.PickerTradesRoute}?{Universes.Query}={Universes.Large.Word}&{JudgeTradesLink.AccountKey}=paper-1";
        var pages = await MoneyPagesAsync(store, Universes.Large, accounts, trades);
        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);

        var line = Assert.Single(PlacesOf(pages[accounts].Html, key, "DDD"));

        Assert.Matches($"Open trade, <span class=\"loss\">-\\$\\d+</span> <span data-oc data-oc-key=\"{Regex.Escape(key)}\" data-oc-result=\"-\\d+\\.\\d\\d\"", line);
        Assert.Contains("-0.2%</span> of cost, with trading costs, so far", line, StringComparison.Ordinal);

        var drawn = Assert.Single(SiteSweep.CostShares(line));

        Assert.Contains(InFull(drawn), SiteSweep.CostShares(pages[trades].Html).Select(InFull));

        var otherwise = line.Replace($"data-oc-result=\"{drawn.Result.ToString("0.00", CultureInfo.InvariantCulture)}\"", $"data-oc-result=\"{(drawn.Result - 1m).ToString("0.00", CultureInfo.InvariantCulture)}\"", StringComparison.Ordinal);

        foreach (var (html, said) in new[]
        {
            (pages[accounts].Html.Replace(line, otherwise, StringComparison.Ordinal), "drawn otherwise on"),
            (PlantedDrawnMoney(pages[accounts].Html, key, 0), "stands beside"),
        })
        {
            var planted = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [accounts] = pages[accounts] with { Html = html } });

            Assert.Contains(planted, one => one.StartsWith(accounts + ": ", StringComparison.Ordinal) && one.Contains(said, StringComparison.Ordinal));
        }
    }

    // The picker's running version on the S&P 500 paying half of 0.5 per cent of AAA's buy each way: 9 shares bought at $101.00
    // and $2.27, $911.27, sold at $107.00 less $2.27, +$49.46 and 5.4% of cost where its price moved 5.9%. AAA's card on the
    // picker's nights draws that money and per cent as its account's statement holds them, under its key, as its trades page does;
    // the money drawn beside the per cent moved is found, and so is a mark moved on that page alone.
    [Fact]
    public async Task APickersSoldCardDrawsItsStatementsMoneyAndPerCentOfCostAndADifferenceIsFound()
    {
        using var store = PickerStatesStore();

        store.Execute("INSERT INTO member_reading (index_code, session_date, ticker, cost) VALUES ('GSPC', '2026-11-19', 'AAA', 0.5);");

        var key = System.Net.WebUtility.HtmlEncode(EquityBrief.Core.Paper.OrderStatuses.Key(EquityBrief.Core.Paper.OrderChanges.Picker + " on the S&P 500", "AAA", RunningPromptNight));
        var nights = SiteSweep.OnIndex(SinglePageApp.PickerNightsRoute, Universes.Large);
        var trades = SiteSweep.OnIndex(SinglePageApp.PickerTradesRoute, Universes.Large);
        var pages = await MoneyPagesAsync(store, Universes.Large, nights, trades);
        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);

        var line = Assert.Single(Places(pages[nights].Html, "<p class=\"judge-money\" data-account-shares=\"9\"", "</p>"), one => one.Contains("$909", StringComparison.Ordinal));

        Assert.Contains($"data-oc-key=\"{key}\" data-oc-result=\"49.46\" data-oc-cost=\"911.27\" data-oc-buy=\"101.00\" data-oc-sale=\"107.00\"", line, StringComparison.Ordinal);
        Assert.Contains("+$49</span> <span", line, StringComparison.Ordinal);
        Assert.Contains("+5.4%</span> of cost, with trading costs</span>", line, StringComparison.Ordinal);

        var drawn = Assert.Single(SiteSweep.CostShares(line));

        Assert.Contains(InFull(drawn), SiteSweep.CostShares(pages[trades].Html).Select(InFull));

        foreach (var (html, said) in new[]
        {
            (pages[nights].Html.Replace(line, line.Replace("data-oc-result=\"49.46\"", "data-oc-result=\"50.46\"", StringComparison.Ordinal), StringComparison.Ordinal), "drawn otherwise on"),
            (pages[nights].Html.Replace(line, line.Replace("+$49</span>", "+$54</span>", StringComparison.Ordinal), StringComparison.Ordinal), "stands beside"),
        })
        {
            Assert.NotEqual(pages[nights].Html, html);

            var planted = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [nights] = pages[nights] with { Html = html } });

            Assert.Contains(planted, one => one.StartsWith(nights + ": ", StringComparison.Ordinal) && one.Contains(said, StringComparison.Ordinal));
        }
    }

    // Closed trades draws none of what a rule's earlier revisions bought and no count of it.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public async Task ClosedTradesDrawsNothingEarlierRevisionsBought()
    {
        using var store = EarlierRevisionStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/closed?universe=400"));

        Assert.Contains("R2", page, StringComparison.Ordinal);
        Assert.DoesNotMatch("earlier revision|\\bE[12]\\b", page);
    }

    // The AI stock picker's earlier version on the S&P 500 holding DDD for two weeks from its buy at 100, alone in its account,
    // paying half of 0.5 per cent of its buy each way, with a report due the next week: Accounts' line coming up draws DDD's
    // money and per cent of cost from that account's statement under its key, 0.0% in price coming to -0.2% of cost, and a mark
    // moved on that line is found against the picker's trades.
    [Fact]
    public async Task APickerTradeAloneOnAComingUpLineDrawsItsOwnAccountsStatementsMoney()
    {
        using var store = PickerStatesStore();

        store.Execute("UPDATE judge_pick SET hold = '2 weeks' WHERE run_id = 'pick-18-500' AND ticker = 'DDD';");
        store.Execute("INSERT INTO member_reading (index_code, session_date, ticker, cost) VALUES ('GSPC', '2026-11-18', 'DDD', 0.5);");
        store.Execute("INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES ('DDD', '2026-12-02', 'earnings', 'after', '{}', '2026-11-27T21:00:00Z');");

        var key = System.Net.WebUtility.HtmlEncode(EquityBrief.Core.Paper.OrderStatuses.Key(EquityBrief.Core.Paper.OrderChanges.EarlierWho(EquityBrief.Core.Judge.JudgePrompt.Earlier[^1], "S&P 500"), "DDD", EarlierPromptNight));
        var accounts = SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Large);
        var trades = $"{SinglePageApp.PickerTradesRoute}?{Universes.Query}={Universes.Large.Word}&{JudgeTradesLink.AccountKey}=version-2";
        var pages = await MoneyPagesAsync(store, Universes.Large, accounts, trades);
        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);

        var line = Assert.Single(PlacesOf(pages[accounts].Html, key, "DDD"));

        Assert.Matches($"Open trade, <span class=\"loss\">-\\$\\d+</span> <span data-oc data-oc-key=\"{Regex.Escape(key)}\" data-oc-result=\"-\\d+\\.\\d\\d\"", line);
        Assert.Contains("-0.2%</span> of cost, with trading costs, so far", line, StringComparison.Ordinal);
        Assert.Contains($"data-oc-key=\"{key}\"", pages[trades].Html, StringComparison.Ordinal);

        var result = Regex.Match(line, "data-oc-result=\"(?<at>-\\d+\\.\\d\\d)\"").Groups["at"].Value;
        var movedLine = line.Replace($"data-oc-result=\"{result}\"", $"data-oc-result=\"{decimal.Parse(result, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) - 1m:0.00}\"", StringComparison.Ordinal);
        var planted = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [accounts] = pages[accounts] with { Html = pages[accounts].Html.Replace(line, movedLine, StringComparison.Ordinal) } });

        Assert.Contains(planted, one => one.StartsWith(accounts + ": ", StringComparison.Ordinal) && one.Contains("drawn otherwise on", StringComparison.Ordinal));
    }
}
