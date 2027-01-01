using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Candidates;

namespace EquityBrief.Tests.Reading;

// read-surface, a stock a strategy's running rule passed while a trade of settings replaced since still held it, which kept it off the
// night's list: a page names nothing of that trade and says no order waits, says once why the list leaves the stock out, and draws what
// the running rule's own account did.
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public partial class ReadSurface
{
    // Bounce in an uptrend and Strong earnings run new settings from 30 Sep. On the night of 2 Oct Bounce's rule passed three stocks a
    // trade of 28 Sep still held, each trade made by older settings: HELD by Strong earnings', F6 and F7 by its own. Bounce's own account
    // ordered F6 that night at $97.00, had an order of 1 Oct waiting for F7 at $97.00, and did nothing with HELD.
    static async Task<TemporaryStore> HeldByOlderStore()
    {
        const string Live = FamilyRecords.LivePrefix + "S&P 500 pullback rule";
        const string Older = "2026-09-28";

        var store = await FamilyPagesStore();
        var drift = TheSetupFamilies.Drifts[0];
        var plan = Doubled(new PlanOrder(
            $"1.5 typical days under the close within 10 sessions, {PlanPoints.TypicalStop(3)}, {PlanPoints.RuleSale}", "1.5 typical days under the close", 97, 10, PlanPoints.TypicalStop(3), 96, null, 2, 110, [], null, null, 63).Json());

        RegisteredRule(store, 41, drift, "2026-09-30T02:00:00Z");
        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
            + "(6, 'the live swing filter, version 1', 'rule', 'test', 'swing-filter', '{}', 'v', 'retired', 'the live swing filter, version 1', '2026-09-30T02:00:00Z', 'constructed'), "
            + "(7, 'the live swing filter, version 1', 'rule', 'test', 'swing-filter', '{\"strengthFloor\": 0.6}', 'v', 'registered', NULL, '2026-09-30T02:00:00Z', NULL);");
        store.Execute(string.Join("\n", new[] { ("HELD", DriftRule.Name), ("F6", SetupFamilies.Pullback), ("F7", SetupFamilies.Pullback) }.Select(held =>
            $"UPDATE family_pick SET state = '{FamilyList.OpenTrade}', place = NULL, held_family = '{held.Item2}', held_night = '{Older}', held_index = NULL WHERE session_date = '{TheSwitch}' AND family = 'pullback' AND ticker = '{held.Item1}';")));
        store.Execute(
            "INSERT INTO family_trade (candidate, ticker, session_date, family, place, entry, stop, target, risk_moves, reward_to_risk, cap, plan) VALUES "
            + $"('{Doubled(drift.Candidate)}', 'HELD', '{Older}', 'drift', 1, '98', '94', '106', 2.0, 2.0, 63, NULL), "
            + $"('{Live}', 'F6', '{Older}', 'pullback', 1, '98', '94', '106', 2.0, 2.0, 63, NULL), "
            + $"('{Live}', 'F7', '{Older}', 'pullback', 2, '98', '94', '106', 2.0, 2.0, 63, NULL), "
            + $"('{Live}', 'F6', '{TheSwitch}', 'pullback', 6, '100', '96', '110', 2.0, 2.5, 63, '{plan}'), "
            + $"('{Live}', 'F7', '{BeforeTheSwitch}', 'pullback', 1, '100', '96', '110', 2.0, 2.5, 63, '{plan}');");
        store.Execute(string.Join("\n", new[] { (drift.Candidate, "HELD"), (Live, "F6"), (Live, "F7") }.Select(held =>
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, filled_at) VALUES "
            + $"('family_trade', 'GSPC', '{Doubled(held.Item1)}', '{held.Item2}', '{Older}', '2026-09-29', '98.5', '2026-09-29T23:00:00Z');")));
        await StoreCards(store, "cards-held-by-older");

        return store;
    }

    [Fact]
    public async Task AStockAnOlderSettingsTradeHeldIsDrawnByWhatItsOwnRuleDidAndSaidOnceToBeLeftOffTheList()
    {
        using var store = await HeldByOlderStore();
        using var host = new Host(store.Root, OnTheEveningOf(TheSwitch));
        using var client = host.CreateClient();

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync("/screens/" + address));

        var home = await Page("home");
        var plans = await Page("tonight/" + TheSwitch);
        var stocks = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var ticker in new[] { "HELD", "F6", "F7" })
        {
            stocks[ticker] = await Page("name/" + ticker);
        }

        // Nothing of the older settings' trades, and no order said to wait that does not.
        foreach (var page in stocks.Values.Prepend(plans).Prepend(home))
        {
            Assert.DoesNotContain("data-ticker=\"HELD\" data-family=\"pullback\" data-held-by", page, StringComparison.Ordinal);
            Assert.DoesNotContain("listed 28 Sep", page, StringComparison.Ordinal);
            Assert.DoesNotContain("order placed 28 Sep", page, StringComparison.Ordinal);
            Assert.DoesNotContain("order of 28 Sep", page, StringComparison.Ordinal);
            Assert.DoesNotContain("trade from 2026-09-28", page, StringComparison.Ordinal);
            Assert.DoesNotContain("29 Sep", page, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("HELD", home, StringComparison.Ordinal);
        Assert.DoesNotContain("data-plan=\"HELD\"", plans, StringComparison.Ordinal);

        // HELD, said once on Plans under the strategy that passed it and once on its own page.
        const string Left = "HELD also qualified here tonight and is not listed, because the older settings of Strong earnings had listed it before.";
        var panel = SetupCardOf(plans, SetupFamilies.Pullback);

        Assert.Single(Regex.Matches(plans, Regex.Escape(Left)));
        Assert.Contains(Left, panel, StringComparison.Ordinal);
        Assert.Contains("passed it on 2026-10-02 and does not list it: the older settings of Strong earnings had listed it before.</p>", stocks["HELD"], StringComparison.Ordinal);

        // Its page never says it was on the list: its short version and the part on why say the checks passed it and the list left it out.
        Assert.Contains("Not on the list on 2026-10-02, though the swing filter passed it on all five gates. ", stocks["HELD"], StringComparison.Ordinal);
        Assert.Contains("<summary>Not on the list on 2026-10-02, though the swing filter passed it</summary>", stocks["HELD"], StringComparison.Ordinal);
        Assert.Contains("data-left-out>HELD passed every gate on 2026-10-02 and was not listed.</p>", stocks["HELD"], StringComparison.Ordinal);
        Assert.DoesNotMatch("(?<!Not )[Oo]n the list on 2026-10-02", stocks["HELD"]);
        Assert.DoesNotContain("data-left-out>", stocks["F6"], StringComparison.Ordinal);

        // F6, a new idea its own rule ordered, with no holder named, and F7, whose own order still waits: neither is said to be left out.
        const string Ordered = "F6 met the pullback rules tonight and its order was placed: it buys if it falls to $97.00.";

        Assert.Contains("data-family=\"pullback\" data-ticker=\"F6\" data-also-held=\"\">", home, StringComparison.Ordinal);
        Assert.Contains(Ordered, home, StringComparison.Ordinal);
        Assert.Contains(Ordered, plans, StringComparison.Ordinal);
        Assert.Matches("<a class=\"pl-row[^>]*data-g=\"new\" data-ticker=\"F6\"[^>]*data-listed=\"2026-10-02\"", plans);
        Assert.Contains($"<div class=\"sp-again\" data-ordered-alone=\"1\"><p class=\"sp-h\">{MarkRenderer.OrderedHeading} (1)</p>", panel, StringComparison.Ordinal);
        Assert.Matches("data-ticker=\"F6\"[^>]*><b class=\"sp-t\">F6</b><span class=\"sp-why\">buys if it falls to \\$97.00</span>", panel);

        Assert.Matches("<a class=\"pl-row[^>]*data-g=\"waiting\" data-ticker=\"F7\"[^>]*data-listed=\"2026-10-01\"", plans);
        Assert.Contains($"<div class=\"sp-again\" data-held-again=\"1\"><p class=\"sp-h\">{MarkRenderer.MetAgainHeading} (1)</p>", panel, StringComparison.Ordinal);
        Assert.Matches("data-ticker=\"F7\"[^>]*><b class=\"sp-t\">F7</b><span class=\"sp-why\">order of 1 Oct still waits</span>", panel);

        // F6 is one of the night's new picks in every count of them, bought only on a dip: the list of plans says 8, five pullbacks and
        // two breakouts beside it, and so does the sentence, seven at the open and one on a dip.
        Assert.Matches("[0-9]+ plans: 8 new, 1 waiting to buy, 0 bought today and 0 already held", plans);
        Assert.Contains("From Bounce in an uptrend and Breakout. 7 bought at Monday's open, 1 only if the price dips to the buy price.", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("F6 met the Bounce in an uptrend rules again", plans, StringComparison.Ordinal);

        foreach (var ticker in new[] { "F6", "F7" })
        {
            Assert.DoesNotContain($"{ticker} also qualified here tonight and is not listed", plans, StringComparison.Ordinal);
            Assert.DoesNotContain("does not list it", stocks[ticker], StringComparison.Ordinal);
        }

        Assert.Contains("Picked by the pullback on 2 Oct 2026, bought only if the price dips to about 97.00 within 10 trading days.", stocks["F6"], StringComparison.Ordinal);
        Assert.Contains("The pullback's order of 1 Oct 2026, to buy if the price dips to about 97.00, still waits, so no second one was placed.", stocks["F7"], StringComparison.Ordinal);

        // Every row of the older trades stays stored.
        Assert.Equal(["3"], Strings(store, "SELECT COUNT(*) FROM family_trade WHERE session_date = '2026-09-28';"));
        Assert.Equal(["3"], Strings(store, "SELECT COUNT(*) FROM family_pick WHERE held_night = '2026-09-28';"));
    }

    // The same night with no stock on Bounce's own list: the one order its account placed is a pick of the night in the page's sentence, and
    // its panel says so in the place of "nothing passed".
    [Fact]
    public async Task AStrategyWhoseOneOrderOfTheNightIsOnNoListIsSaidToHavePickedIt()
    {
        using var store = await HeldByOlderStore();

        store.Execute($"DELETE FROM family_pick WHERE session_date = '{TheSwitch}' AND family = 'pullback' AND state = '{FamilyList.Listed}';");

        using var host = new Host(store.Root, OnTheEveningOf(TheSwitch));
        using var client = host.CreateClient();

        var plans = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/tonight/" + TheSwitch));

        Assert.Contains("From Bounce in an uptrend and Breakout. 2 bought at Monday's open, 1 only if the price dips to the buy price.", plans, StringComparison.Ordinal);
        Assert.Contains("1 stock ordered tonight, named beneath.", SetupCardOf(plans, SetupFamilies.Pullback), StringComparison.Ordinal);
    }

    // Worked by hand: a trade of an earlier night holds back FREE and KEPT, and the strategy's own rule ordered FREE on the night. Its panel
    // counts KEPT alone among those held back, and of the two notes the read-only copy draws whole, KEPT's alone stands.
    [Fact]
    public void AStockTheStrategysOwnRuleOrderedIsNotCountedAsHeldBackAndHasNoNoteSayingSo()
    {
        const string Pointer = "; its card is under Met the rules again.";
        static HeldBackView Back(string ticker) => new(ticker, "drift", $"{ticker} is open{Pointer}", $"{ticker} waits{Pointer}", $"{ticker} bought nothing{Pointer}");

        HeldBackView[] back = [Back("FREE"), Back("KEPT")];
        var panel = new FamilyCardView("pullback", "Bounce", "h", "e", "r", 1, 1, null, 0, [], [.. back.Select(held => held.Open)], null, HeldBack: 2) { HeldBackBy = back };
        var ordered = new DecisionCardRow("GSPC", HomeNight, "pullback", "FREE", 0, 104m, 100m, 112m, "the pullback rule", "{}", "[]", null, Cap: 20)
        {
            HeldAgain = $"{{\"family\":\"drift\",\"night\":\"2026-10-20\",\"index\":\"GSPC\",\"{HeldAgainView.OrderedKey}\":\"96.5\"}}",
        };
        var card = Assert.Single(CardScreen.WithCards([panel], [ordered]));

        Assert.Equal((1, "KEPT"), (card.HeldBack, Assert.Single(card.HeldBackBy).Ticker));
        Assert.Equal(
            ["<p class=\"family-note\">KEPT is open.</p>"],
            Blocks(WebUtility.HtmlDecode(new MarkRenderer { Copying = true }.FamilyCard(card)), "<p class=\"family-note\">.*?</p>"));
    }

    // What a night's page says of a strategy that found nothing, of a night nothing was picked on, and of the orders and trades there are
    // none of: as it is where every strategy ran what it runs now, and of the settings running now alone where Bounce's began later.
    [Fact]
    public void ANightBeforeOneStrategysSettingsSaysNothingOfWhatItsOlderOnesFound()
    {
        var groups = RestartGroups();
        SetupTileView bounce = new(SetupFamilies.Pullback, "pullback", 0, "picks", "live"), breakout = new(BreakoutRule.Name, "breakout", 2, "picks", "live"), drift = new(DriftRule.Name, "drift", 0, "picks", "live");

        OneMinuteView View(int picks, bool newer, params SetupTileView[] tiles) =>
            new(TheMarketLine(groups) with { BuyPoints = picks }, tiles, null, RestartNight, groups) { Newer = newer ? [SetupFamilies.Pullback] : [] };

        Assert.Equal(
            ["Bounce in an uptrend and Strong earnings found nothing tonight.", "Every setup found something new tonight.", "No setup found anything new."],
            new[] { View(2, false, bounce, breakout, drift), View(2, false, breakout), View(0, false, bounce, drift) }.Select(MarkRenderer.QuietWords));
        Assert.Equal(
            ["Strong earnings found nothing tonight.", string.Empty, string.Empty],
            new[] { View(2, true, bounce, breakout, drift), View(2, true, bounce, breakout), View(0, true, bounce, drift) }.Select(MarkRenderer.QuietWords));

        string Glance(bool newer) => WebUtility.HtmlDecode(new MarkRenderer().Glance(View(2, newer, bounce, breakout), 2, [], "#/paper"));

        Assert.Contains("No order from an earlier night waits for its price.", Glance(newer: false), StringComparison.Ordinal);
        Assert.Contains("None ended tonight.", Glance(newer: false), StringComparison.Ordinal);
        Assert.Contains("No order of the settings running now waits for its price.", Glance(newer: true), StringComparison.Ordinal);
        Assert.Contains("None ended tonight. Bought by the settings running now; older settings' trades are not counted.", Glance(newer: true), StringComparison.Ordinal);
    }

    // Fundamentals keeps its picks as a word on its answer of each stock and in no list of picks. On the night of 2 Oct its rule chose M1;
    // in December, its settings running from the 1st, that night's pages name no idea, plan or buy of it, and say from which day the new
    // settings run.
    [Fact]
    public async Task APickFundamentalsOlderSettingsMadeIsOnNoPageOfItsNightOnceItsNewOnesRun()
    {
        using var store = await FrozenImprovingStore();

        string[] addresses = [$"home/{IndexNight}?universe=400", $"tonight/{IndexNight}?universe=400", $"name/M1/{IndexNight}?universe=400"];
        string[] idea = ["data-family=\"improving\" data-ticker=\"M1\"", "an-new-improving-m1", "buys it at the next open: its filing of"];

        async Task<string[]> Pages(string evening)
        {
            using var host = new Host(store.Root, OnTheEveningOf(evening));
            using var client = host.CreateClient();
            var pages = new List<string>();

            foreach (var address in addresses)
            {
                pages.Add(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/" + address)));
            }

            return [.. pages];
        }

        var then = await Pages(IndexNight);

        Assert.All(idea.Zip(then), one => Assert.Contains(one.First, one.Second, StringComparison.Ordinal));
        Assert.All(then, page => Assert.DoesNotContain("New settings run from", page, StringComparison.Ordinal));

        var since = await Pages("2026-12-02");

        Assert.All(since, page =>
        {
            Assert.All(idea, words => Assert.DoesNotContain(words, page, StringComparison.Ordinal));
            Assert.Contains("New settings run from 1 Dec for Fundamentals. What its older settings picked and bought is not shown.", page, StringComparison.Ordinal);
        });

        // The answers all stay stored.
        Assert.Equal(["2"], Strings(store, $"SELECT COUNT(*) FROM improving_result WHERE session_date = '{IndexNight}' AND ticker = 'M1' AND status = 'bought';"));
    }
}
