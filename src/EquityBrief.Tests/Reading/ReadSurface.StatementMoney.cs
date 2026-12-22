using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Every place a page draws a trade's money draws its account's statement's money and per cent of cost under the trade's key, an
// earlier revision's trade and a picker's among them, and the sweep holds the dollar figure drawn beside each mark to it.
// see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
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

    const string EarlierKey = "New high on the S&amp;P 400|E1|2026-09-14";

    const string RunningKey = "New high on the S&amp;P 400|R1|2026-09-28";

    // Each element opening with the words given, up to the first end after it.
    static string[] Places(string html, string opens, string ends) =>
        [.. Regex.Matches(html, Regex.Escape(opens) + ".*?" + Regex.Escape(ends), RegexOptions.Singleline).Select(one => one.Value)];

    // The places a page draws one trade: its statement's row, its line where the open trades stand, its report's line coming up,
    // and on its stock's page its plan and its report's line, which the page draws for its own stock alone.
    static string[] PlacesOf(string html, string key, string ticker) =>
    [
        .. Places(html, "<tr", "</tr>").Where(row => row.Contains("data-row-of=\"statement-open", StringComparison.Ordinal) && row.Contains($"href=\"#/chart/{ticker}\"", StringComparison.Ordinal)),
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

    // The S&P 400's live breakout with E1, bought before its registration and so in its earlier row, and R1, bought by its
    // running revision: Accounts' statement, where the open trades stand and what is coming up, and each stock's page with its
    // plan and its line coming up, each draw the trade's money and per cent of cost as the account's statement holds them under
    // its key. E1 is walked with no trading cost, 20 shares at $50.00, $1,000.00, worth $1,056.00 at $52.80, +$56.00 and 5.6%;
    // R1 pays a tenth of its $3 risk, half at the buy: 25 shares at $40.00 and $3.75, $1,003.75, worth $1,050.00 at $42.00,
    // +$46.25 and 4.6% of cost where its price moved 5.0%. A money moved where it is drawn, and a mark moved on Accounts'
    // statement alone, are each found.
    [Fact]
    public async Task AnEarlierRevisionsOpenTradeDrawsItsStatementsMoneyUnderOneKeyOnEveryPage()
    {
        using var store = EarlierRevisionStore();

        var accounts = SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Mid);
        var pages = await MoneyPagesAsync(store, Universes.Mid, accounts, SiteSweep.OnIndex(SinglePageApp.PaperClosedRoute, Universes.Mid));
        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);

        foreach (var (key, ticker, mark) in new[]
        {
            (EarlierKey, "E1", "data-oc-result=\"56.00\" data-oc-cost=\"1000.00\" data-oc-buy=\"50.00\""),
            (RunningKey, "R1", "data-oc-result=\"46.25\" data-oc-cost=\"1003.75\" data-oc-buy=\"40.00\""),
        })
        {
            var onAccounts = PlacesOf(pages[accounts].Html, key, ticker);
            var onItsPage = PlacesOf(pages[SiteSweep.OnIndex(SinglePageApp.ChartRoute + ticker, Universes.Mid)].Html, key, ticker);

            Assert.Equal(3, onAccounts.Length);
            Assert.Equal(2, onItsPage.Length);
            Assert.All(onAccounts.Concat(onItsPage), place => Assert.Contains($"data-oc-key=\"{key}\" {mark}", place, StringComparison.Ordinal));
        }

        Assert.All(PlacesOf(pages[accounts].Html, RunningKey, "R1"), place => Assert.Contains("4.6%</span> of cost, with trading costs, so far", place, StringComparison.Ordinal));

        // E1's money moved where its statement draws it, and its mark moved on that row alone.
        for (var nth = 0; nth < 3; nth++)
        {
            var moved = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [accounts] = pages[accounts] with { Html = PlantedDrawnMoney(pages[accounts].Html, EarlierKey, nth) } });

            Assert.Contains(moved, one => one.StartsWith(accounts + ": ", StringComparison.Ordinal) && one.Contains("stands beside", StringComparison.Ordinal));
        }

        var statementRow = PlacesOf(pages[accounts].Html, EarlierKey, "E1")[0];
        var planted = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [accounts] = pages[accounts] with { Html = pages[accounts].Html.Replace(statementRow, statementRow.Replace("data-oc-result=\"56.00\"", "data-oc-result=\"57.00\"", StringComparison.Ordinal), StringComparison.Ordinal) } });

        Assert.Contains(planted, one => one.StartsWith(accounts + ": ", StringComparison.Ordinal) && one.Contains("drawn two ways on this page", StringComparison.Ordinal));
    }

    // Closed trades' table of every running revision's trades and its table of the earlier versions' trades, and the breakout
    // page's open trades, its closed tab and its last five days: each draws the trade's money and per cent of cost as its
    // account's statement holds them, under its key. R1 open at +$46.25 on $1,003.75, 4.6% of cost where its price moved 5.0%;
    // R2 sold at $31.00, 33 shares at $30.00 and $4.95 to trade, $994.95, and $4.95 to sell, +$23.10 and 2.3% of
    // cost where its price moved 3.3%; E1 in the earlier versions, walked with no trading cost, +$56.00 on $1,000.00. A mark
    // moved in any one of the five is found.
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
            (closed, "<table class=\"paper-combined-table\"", RunningKey, open, "4.6%"),
            (closed, "<details class=\"paper-earlier\" data-earlier=", EarlierKey, "data-oc-result=\"56.00\" data-oc-cost=\"1000.00\" data-oc-buy=\"50.00\"", "5.6%"),
            (rule, "<table class=\"list-table revision-open\"", RunningKey, open, "4.6%"),
            (rule, "<table class=\"list-table revision-closed\"", soldKey, sold, "2.3%"),
            (rule, "<table class=\"paper-bought paper-recent\"", soldKey, sold, "2.3%"),
        })
        {
            var table = Assert.Single(Places(pages[address].Html, opens, "</table>"));

            Assert.Contains($"data-oc-key=\"{key}\" {mark}", table, StringComparison.Ordinal);
            Assert.Contains($"{share}</span> of cost, with trading costs", table, StringComparison.Ordinal);

            var result = Regex.Match(mark, "data-oc-result=\"(?<at>[\\d.]+)\"").Groups["at"].Value;
            var moved = table.Replace(mark, mark.Replace(result, (decimal.Parse(result, CultureInfo.InvariantCulture) + 1m).ToString("0.00", CultureInfo.InvariantCulture), StringComparison.Ordinal), StringComparison.Ordinal);
            var found = await TradeMoneyFound(new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [address] = pages[address] with { Html = pages[address].Html.Replace(table, moved, StringComparison.Ordinal) } });

            Assert.True(found.Any(one => one.StartsWith(address + ": ", StringComparison.Ordinal)), $"{opens}: {string.Join(" / ", found)}");
        }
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
