using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, the top of Plans: one row of six boxes and one card of market prices, each fact in one place, and the market check's
// box held to the strategies' own checks on the night.
// see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
public partial class ReadSurface
{
    // The market check's own box on a page, and the sentence in it.
    static string MarketBoxOf(string page) => Assert.Single(Blocks(page, "<button[^>]*data-glance=\"market\".*?</button>"));

    static string MarketLineOf(string page) => Assert.Single(Blocks(page, "<span class=\"g-s market-line\".*?</span>"));

    // The box a line alone draws.
    static string MarketBoxOf(MarketLineView line) =>
        MarketBoxOf(WebUtility.HtmlDecode(new MarkRenderer().Glance(new OneMinuteView(line, [], null, new DateOnly(2026, 10, 2)), 0, [], "#")));

    static StrategyCheck Checked(string strategy, bool canBuy, double? needs) => new(strategy, canBuy, needs);

    // Each state of the box, worked by hand off the checks handed to it: how many can buy, the sentence, and the level its gauge marks.
    [Fact]
    public void TheMarketBoxCountsTheStrategiesWhoseOwnCheckLetsThemBuyAndNamesEachThatCannotWithTheLevelItNeeds()
    {
        const string Lost = " Buying when most stocks are falling has lost money in the past.";
        const string Bounce = SetupFamilies.Pullback;
        const string Breakout = BreakoutRule.Name;
        const string Strong = DriftRule.Name;

        void Says(double? share, StrategyCheck[] checks, string state, string head, string said, double? level) =>
            Assert.Equal(new MarketCheckSaid(state, head, said, level), MarketCheckSaid.Of("S&P 400", share, checks, 6));

        // One level for all three, reached and not: every one can buy on both of the first two nights, healthy from 60% of stocks alone.
        Says(0.526, [Checked(Bounce, true, 0.45), Checked(Breakout, true, 0.45), Checked(Strong, true, 0.45)], "mixed", "Mixed: all 3 strategies that check can buy",
            "52.6% of S&P 400 stocks are above their 200-day average. Bounce in an uptrend, Breakout and Strong earnings need at least 45%. The other three don't check this." + Lost, 0.45);
        Says(0.60, [Checked(Bounce, true, 0.45), Checked(Breakout, true, 0.45), Checked(Strong, true, 0.45)], "healthy", "Healthy: all 3 strategies that check can buy",
            "60.0% of S&P 400 stocks are above their 200-day average. Bounce in an uptrend, Breakout and Strong earnings need at least 45%. The other three don't check this." + Lost, 0.45);
        Says(0.4497, [Checked(Bounce, false, 0.45), Checked(Breakout, false, 0.45), Checked(Strong, false, 0.45)], "weak", "Weak: none of the 3 strategies that check can buy",
            "44.9% of S&P 400 stocks are above their 200-day average. Bounce in an uptrend, Breakout and Strong earnings need at least 45%, so they wait. The other three don't check this and can still buy." + Lost, 0.45);

        // A level of each one's own: one that can't buy, two that can't by one level, and each of the three by its own.
        Says(0.408, [Checked(Bounce, true, 0.35), Checked(Breakout, true, 0.40), Checked(Strong, false, 0.45)], "mixed", "Mixed: 2 of the 3 strategies that check can buy",
            "40.8% of S&P 400 stocks are above their 200-day average. Strong earnings needs 45%, so it can't buy now. Bounce in an uptrend and Breakout can: each checks the market its own way here. The other three don't check this.", 0.45);
        Says(0.36, [Checked(Bounce, true, 0.35), Checked(Breakout, false, 0.40), Checked(Strong, false, 0.40)], "mixed", "Mixed: 1 of the 3 strategies that check can buy",
            "36.0% of S&P 400 stocks are above their 200-day average. Breakout and Strong earnings need 40%, so they can't buy now. Bounce in an uptrend can: it checks the market its own way here. The other three don't check this.", 0.40);
        Says(0.323, [Checked(Bounce, false, 0.35), Checked(Breakout, false, 0.40), Checked(Strong, false, 0.425)], "weak", "Weak: none of the 3 strategies that check can buy",
            "32.3% of S&P 400 stocks are above their 200-day average. Strong earnings needs 42.5%, so it can't buy now. Breakout needs 40%, so it can't buy now. Bounce in an uptrend needs 35%, so it can't buy now. The other three don't check this and can still buy." + Lost, 0.425);
        Says(0.61, [Checked(Bounce, true, 0.35), Checked(Breakout, true, 0.40), Checked(Strong, true, 0.45)], "healthy", "Healthy: all 3 strategies that check can buy",
            "61.0% of S&P 400 stocks are above their 200-day average. Bounce in an uptrend, Breakout and Strong earnings each check the market their own way here. The other three don't check this." + Lost, 0.45);

        // However many stocks are up, a market one strategy's own check closed on is never healthy.
        Says(0.75, [Checked(Bounce, true, 0.45), Checked(Breakout, true, 0.45), Checked(Strong, false, 0.80)], "mixed", "Mixed: 2 of the 3 strategies that check can buy",
            "75.0% of S&P 400 stocks are above their 200-day average. Strong earnings needs 80%, so it can't buy now. Bounce in an uptrend and Breakout can: each checks the market its own way here. The other three don't check this.", 0.80);

        // One whose check lets it buy on a calm VIX with the share under its level is not said to need that level, nor is it marked.
        Says(0.40, [Checked(Bounce, true, 0.45), Checked(Breakout, false, 0.45), Checked(Strong, false, 0.45)], "mixed", "Mixed: 1 of the 3 strategies that check can buy",
            "40.0% of S&P 400 stocks are above their 200-day average. Breakout and Strong earnings need 45%, so they can't buy now. Bounce in an uptrend can: it checks the market its own way here. The other three don't check this.", 0.45);
        Says(0.40, [Checked(Bounce, true, 0.45), Checked(Breakout, true, 0.45)], "mixed", "Mixed: both strategies that check can buy",
            "40.0% of S&P 400 stocks are above their 200-day average. Bounce in an uptrend and Breakout each check the market their own way here. The other four don't check this." + Lost, null);

        // Where two or one check, or none does; and where the share could not be read.
        Says(0.323, [Checked(Bounce, false, 0.35), Checked(Breakout, false, 0.35)], "weak", "Weak: neither of the 2 strategies that check can buy",
            "32.3% of S&P 400 stocks are above their 200-day average. Bounce in an uptrend and Breakout need at least 35%, so they wait. The other four don't check this and can still buy." + Lost, 0.35);
        Says(0.323, [Checked(Breakout, false, 0.35)], "weak", "Weak: the one strategy that checks can't buy",
            "32.3% of S&P 400 stocks are above their 200-day average. Breakout needs at least 35%, so it waits. The other five don't check this and can still buy." + Lost, 0.35);
        Says(0.5, [Checked(Breakout, true, 0.35)], "mixed", "Mixed: the one strategy that checks can buy",
            "50.0% of S&P 400 stocks are above their 200-day average. Breakout needs at least 35%. The other five don't check this." + Lost, 0.35);
        Says(0.5, [], "mixed", "No strategy checks the market here", "50.0% of S&P 400 stocks are above their 200-day average.", null);
        Says(null, [Checked(Bounce, false, 0.45), Checked(Breakout, false, 0.45), Checked(Strong, false, 0.45)], "unread", "Not read: none of the 3 strategies that check can buy",
            "The share of stocks above their 200-day average could not be read tonight. Bounce in an uptrend, Breakout and Strong earnings need at least 45%, so they wait. The other three don't check this and can still buy." + Lost, 0.45);
    }

    // The gauge fills to the share and marks the level the box says, and marks none where it says none.
    [Fact]
    public void TheMarketBoxsGaugeFillsToTheShareAndMarksTheLevelTheBoxSays()
    {
        MarketCheckView[] own =
        [
            new(SetupFamilies.Pullback, "Bounce", true, string.Empty, 0.408, 0.35),
            new(BreakoutRule.Name, "Breakout", true, string.Empty, 0.408, 0.40),
            new(DriftRule.Name, "Drift", false, string.Empty, 0.408, 0.45),
        ];
        var line = new MarketLineView(true, 0.408, null, 0, 0, 3, 0, 0, "S&P 400", 1, 400, true, "400", Checks: own);

        Assert.Contains("<span class=\"g-v mixed\">Mixed: 2 of the 3 strategies that check can buy</span><span class=\"g-gauge\" data-share=\"0.408\" data-floor=\"0.45\"><i class=\"mixed\" style=\"width:40.8%\"></i><b style=\"left:45%\"></b></span>", MarketBoxOf(line), StringComparison.Ordinal);

        // A strategy whose rule reads no check is not one of those that check, and the short-term dip's own is none of theirs.
        var two = MarketBoxOf(line with { Checks = [own[0], own[1], new(DriftRule.Name, "Drift", true, string.Empty), new(DipRule.Name, "Dip", false, string.Empty, 0.408, 0.5)] });

        Assert.Contains("<span class=\"g-v mixed\">Mixed: both strategies that check can buy</span>", two, StringComparison.Ordinal);
        Assert.Contains("The other four don't check this.", two, StringComparison.Ordinal);
        Assert.DoesNotContain("Strong earnings", two, StringComparison.Ordinal);

        var unread = MarketBoxOf(line with { Breadth = null, Checks = null, Open = false, Floor = 0.45 });

        Assert.DoesNotContain("g-gauge", unread, StringComparison.Ordinal);
        Assert.Contains("The share of stocks above their 200-day average could not be read tonight.", unread, StringComparison.Ordinal);
    }

    // The page's box read back against the strategies' own stored checks on all three indexes' nights: one closed, all open, and all
    // closed; and a planted wrong count, a wrong name, a wrong level, a level left out and a wrong share each fail it.
    [Fact]
    public async Task ThePageCheckFailsWhereTheMarketBoxSaysSomethingElseThanTheStrategiesOwnChecksThatNight()
    {
        using var store = UniversesStore();

        store.Execute("UPDATE index_family_night SET breadth = 0.42, market_open = 0 WHERE index_code = 'MID';");
        StoredChecks(store, SetupFamilies.Pullback, Check(true, "the index's own breadth 42.0% at or above its floor of 35%", 0.42, 0.35));
        StoredChecks(store, BreakoutRule.Name, Check(true, "the S&P 500's breadth 55.0% at or above its floor of 45%", 0.55, 0.45));
        StoredChecks(store, DriftRule.Name, Check(false, "the index's own breadth 42.0% below its floor of 45%", 0.42, 0.45));

        using var host = new Host(store.Root, asSent: true);
        using var client = host.CreateClient();
        var read = new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions());
        var night = DateOnly.ParseExact(IndexNight, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var page = await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400");
        var stored = await read.StrategyChecksAsync("MID", night);

        Assert.NotNull(stored);
        Assert.Equal([0.42, 0.55, 0.42], stored.Shares);
        Assert.Equal([new StrategyCheck(SetupFamilies.Pullback, true, 0.35), new StrategyCheck(BreakoutRule.Name, true, 0.45), new StrategyCheck(DriftRule.Name, false, 0.45)], stored.Checks);
        Assert.Equal(night, SiteSweep.NightOfThePage(page));
        Assert.True(SiteSweep.DrawsTheMarketBox(page));
        Assert.Empty(SiteSweep.MarketBoxFaults(page, stored));

        string[] Faults(string was, string now)
        {
            Assert.Contains(was, page, StringComparison.Ordinal);

            return [.. SiteSweep.MarketBoxFaults(page.Replace(was, now, StringComparison.Ordinal), stored)];
        }

        // A wrong count, and a wrong word for the market beside the right count.
        Assert.Equal(
            ["the market check's box says 3 of 3 strategies can buy, and that night's own checks let 2 of 3 buy"],
            Faults("Mixed: 2 of the 3 strategies that check can buy", "Mixed: all 3 strategies that check can buy"));
        Assert.Equal(
            ["the market check's box calls the market healthy, and that night's own share and checks make it mixed"],
            Faults("Mixed: 2 of the 3 strategies that check can buy", "Healthy: 2 of the 3 strategies that check can buy"));

        // A wrong name: one that can buy said to be shut, and the one that is shut left out.
        Assert.Equal(
            [
                "the market check's box says Bounce in an uptrend can't buy, and its own check let it buy",
                "the market check's box says Bounce in an uptrend needs 45%, and its own check needs 35%",
                "the market check's box does not say Strong earnings can't buy, and its own check closed it",
                "the market check's box gives no level for Strong earnings, which can't buy and needs 45%",
            ],
            Faults("Strong earnings needs 45%", "Bounce in an uptrend needs 45%"));

        // A wrong level, and none.
        Assert.Equal(["the market check's box says Strong earnings needs 40%, and its own check needs 45%"], Faults("Strong earnings needs 45%", "Strong earnings needs 40%"));
        Assert.Equal(["the market check's box gives no level for Strong earnings, which can't buy and needs 45%"], Faults("Strong earnings needs 45%, so", "Strong earnings waits, so"));

        // A wrong share, and a head that says no count.
        Assert.Equal(["the market check's box does not say the 42.0% of stocks above their 200-day average its strategies' own checks read"], Faults("42.0% of ", "44.0% of "));
        Assert.Equal(["the market check's box says 'Mixed: the rules buy', which names no count of the strategies that can buy"], Faults("Mixed: 2 of the 3 strategies that check can buy", "Mixed: the rules buy"));

        // The sweep holds every page of Plans to it, the newest night's and the night's own address both.
        var clean = await SweepAsync(store);
        var planted = await SweepAsync(store, (route, status, body) => Task.FromResult((status, body.Replace("Mixed: 2 of the 3 strategies that check can buy", "Healthy: all 3 strategies that check can buy", StringComparison.Ordinal))));

        Assert.DoesNotContain(clean.Findings, finding => finding.Words.Contains("the market check's box", StringComparison.Ordinal) || finding.Words.Contains("'s market of ", StringComparison.Ordinal));
        Assert.Contains(planted.Findings, finding => finding.Page == "Plans (#/plans?universe=400)" && finding.Words == "the market check's box says 3 of 3 strategies can buy, and that night's own checks let 2 of 3 buy");

        // Home of the same night still calls it mixed, so the two pages apart are a finding of their own.
        Assert.Contains(planted.Findings, finding => finding.Words.StartsWith($"the S&P 400's market of {IndexNight} is called ", StringComparison.Ordinal) && finding.Words.Contains("healthy on Plans", StringComparison.Ordinal) && finding.Words.Contains("mixed on Home", StringComparison.Ordinal));
    }

    // Worked by hand on one night of each index, the three pages that name its market read beside one another: 52.6% of the S&P 500's
    // stocks with every check open is mixed on Home, on Plans and on the Run page; a page that says another word is named with the page
    // it differs from, and so is a headline beside its own tile.
    [Fact]
    public void TwoPagesThatCallOneNightsMarketByDifferentWordsAreFound()
    {
        static SiteSweep.Drawn At(string address, string html, string index = "S&P 500") => new(address, index, string.Empty, 200, html, TimeSpan.Zero, true);
        static string Home(string headline, string tile) =>
            $"<section class=\"home\" data-universe=\"500\" data-night=\"2026-12-31\" data-running=\"false\"><h2>{headline}</h2><div class=\"home-signal\" data-signal=\"trend\" data-tone=\"care\"><span class=\"st-label\">Long-term trend</span><span class=\"home-word care\">{tile}</span></div></section>";
        static string Plans(string head) =>
            $"<span class=\"night-picker\" data-route=\"#/night/\" data-night=\"2026-12-31\"></span><button type=\"button\" data-glance=\"market\"><span class=\"g-k\">The market check</span><span class=\"g-v\">{head}</span><span class=\"g-s market-line\">52.6% of S&amp;P 500 stocks are above their 200-day average.</span></button>";
        static string Run(string word) => $"<div class=\"market-picture\" data-session=\"2026-12-31\" data-label=\"{word}\"><p class=\"mp-label\">A {word} market</p></div>";

        var home = At("#/", Home("A mixed market: our rules can still buy.", "Mixed"));
        var plans = At("#/plans", Plans("Mixed: all 3 strategies that check can buy"));
        var run = At("#/run/2026-12-31", Run("mixed"));
        var mid = At("#/plans?universe=400", Plans("Mixed: 2 of the 3 strategies that check can buy"), "S&P 400");

        var (apart, nights) = SiteSweep.MarketWordsApart([home, plans, run, mid]);

        Assert.Empty(apart);
        Assert.Equal(2, nights);
        Assert.Equal([("S&P 500", "2026-12-31", "mixed"), ("S&P 500", "2026-12-31", "mixed")], SiteSweep.MarketWordsSaid(home.Html, home.Index));

        string[] Words(params SiteSweep.Drawn[] pages) => [.. SiteSweep.MarketWordsApart(pages).Apart.Select(one => one.Words)];

        Assert.StartsWith("the S&P 500's market of 2026-12-31 is called healthy on Home", Assert.Single(Words(At("#/", Home("A healthy market: our rules can buy.", "Healthy")), plans, run)), StringComparison.Ordinal);
        Assert.Contains("mixed on Home", Assert.Single(Words(home, plans, At("#/run/2026-12-31", Run("healthy")))), StringComparison.Ordinal);
        Assert.Single(Words(At("#/", Home("A mixed market: our rules can still buy.", "Healthy"))));

        // A day with a sharp fall keeps its own headline, and the tile beneath it still says the word.
        Assert.Empty(Words(At("#/", Home("A shaky day, but still a market our rules will buy in.", "Mixed")), plans, run));
        Assert.Single(Words(At("#/", Home("A shaky day, but still a market our rules will buy in.", "Healthy")), plans, run));
    }

    // The S&P 500's strategies each read a check of their own where a setting of one reads the market another way: its box names them as
    // the S&P 400's does, where it said one answer for all before.
    [Fact]
    public async Task OnTheLargeCapsAStrategyWhoseOwnCheckClosedIsNamedThoughTheFilterLeftTheOthersOpen()
    {
        using var store = await FamilyPagesStore();
        var shut = FamilyRule.GatesJson([Check(false, "the breadth 60.0% below its floor of 65%", 0.6, 0.65)]).Replace("'", "''", StringComparison.Ordinal);

        using var host = new Host(store.Root, asSent: true);
        using var client = host.CreateClient();
        var read = new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions());
        var night = DateOnly.ParseExact(TheSwitch, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        // Strong earnings stored no answer that night, so the filter's own stands for it on the page and in what the page is held to.
        Assert.Empty(Strings(store, $"SELECT ticker FROM family_result WHERE session_date = '{TheSwitch}' AND family = '{DriftRule.Name}';"));
        Assert.Equal(3, (await read.StrategyChecksAsync("GSPC", night))!.Checks.Count(check => check is { CanBuy: true, Needs: 0.5 }));
        Assert.Empty(SiteSweep.MarketBoxFaults(await client.GetStringAsync($"/screens/tonight/{TheSwitch}"), (await read.StrategyChecksAsync("GSPC", night))!));

        store.Execute($"INSERT INTO family_result (session_date, ticker, family, passed, missed, place, entry, stop, target, order_by, exclusions, gates) VALUES ('{TheSwitch}', 'K1', '{DriftRule.Name}', 0, 1, NULL, NULL, NULL, NULL, NULL, '[]', '{shut}');");

        var page = await client.GetStringAsync($"/screens/tonight/{TheSwitch}");
        var stored = await read.StrategyChecksAsync("GSPC", night);
        var box = WebUtility.HtmlDecode(MarketBoxOf(page));

        Assert.Contains("Mixed: 2 of the 3 strategies that check can buy", box, StringComparison.Ordinal);
        Assert.Contains("60.0% of S&P 500 stocks are above their 200-day average. Strong earnings needs 65%, so it can't buy now.", box, StringComparison.Ordinal);
        Assert.Equal(3, stored!.Checks.Count);
        Assert.Empty(SiteSweep.MarketBoxFaults(page, stored));
    }

    // Every fact, link and press that stood above the list, each in its one place: the head's links, the six boxes in their order, the
    // card of prices and then the list; and none of the lines that said one of them twice.
    [Theory]
    [InlineData("500")]
    [InlineData("400")]
    [InlineData("600")]
    public async Task TheTopOfPlansIsSixBoxesAndOneCardOfPricesAndSaysEachFactOnce(string universe)
    {
        using var store = universe == "500" ? await FamilyPagesStore() : UniversesStore();

        if (universe == "600")
        {
            store.Execute($"INSERT INTO index_family_night (index_code, session_date, members, breadth, market_open, settings, rebalanced) VALUES ('SML', '{IndexNight}', 2, 0.32, 0, '{EquityBrief.Worker.Indices.IndexFamilies.Settings("SML")}', 1);");
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var address in new[] { $"/screens/tonight?universe={universe}", $"/screens/tonight/{IndexNight}?universe={universe}" })
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync(address));
            var top = page[..page.IndexOf("Every plan from the latest night", StringComparison.Ordinal)];

            Assert.Equal(["market", "new", "waiting", "open", "recent", "picker"], Regex.Matches(top, " data-glance=\"([a-z]+)\"").Select(match => match.Groups[1].Value));
            Assert.Equal(["The market check", "New ideas", "Waiting to buy", "Open trades", "Last 5 trading days", "AI stock picker"], Regex.Matches(top, "<span class=\"g-k\">([^<]+)</span>").Select(match => match.Groups[1].Value));

            // The presses: the market's to the card of prices, three to their group of the list, and the links out of the other boxes.
            Assert.Contains("data-scroll=\"mk\" data-glance=\"market\"", top, StringComparison.Ordinal);
            Assert.Single(Blocks(top, "<section class=\"card tn-markets\" id=\"mk\""));
            Assert.Equal(["new", "waiting", "held"], Regex.Matches(top, "data-ld-list=\"([a-z]+)\"").Select(match => match.Groups[1].Value));
            Assert.Single(Blocks(top, "<a class=\"g-more\" href=\"#/paper/accounts(?:\\?universe=\\d+)?\">See them on Paper trading</a>"));
            Assert.Single(Blocks(top, "<a class=\"g-tile\" href=\"#/paper[^\"]*\" data-glance=\"recent\""));
            Assert.Single(Blocks(top, "data-glance=\"picker\""));

            // The head: what ran that night, the watch list with how many it holds, and where the line of when the page was drawn goes.
            Assert.Single(Blocks(top, $"<a class=\"market-run\" href=\"#/run/{IndexNight}(?:\\?universe=\\d+)?\">What ran tonight</a>"));
            Assert.Single(Blocks(top, "<a class=\"market-watch\" data-watching=\"\\d+\" href=\"#/watch\">Your watch list \\(\\d+\\)</a>"));
            Assert.Single(Blocks(top, "<span data-drawn-here></span>"));
            Assert.Single(Blocks(top, "<span class=\"night-picker"));

            // What said one of these a second time is drawn no more.
            foreach (var gone in new[] { "class=\"market-line\"", "tn-check", "tn-open", "data-still-buys", "class=\"picker-line\"", "tonight-links", "data-strip=\"breadth\"", "over its median", "under its median" })
            {
                Assert.DoesNotContain(gone, top, StringComparison.Ordinal);
            }

            Assert.Single(Regex.Matches(top, "200-day average"));
            Assert.Single(Regex.Matches(top, ">Open trades<"));
        }
    }

    // The words of one of the boxes a night's view draws.
    static string BoxOf(string key, OneMinuteView view, params PlanEntryView[] plans)
    {
        var box = Assert.Single(Blocks(new MarkRenderer().Glance(view, 0, plans, "#/paper"), $"<(button|div)[^>]*data-glance=\"{key}\".*?(</button>|</div>)"));

        return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(box, "<[^>]+>", " ")), "\\s+", " ").Trim();
    }

    // Three orders of earlier nights: one whose stock closed on its price, one 2.0% over it and one 10.0% over it. The nearest one
    // still to fall is said only where none is there.
    [Fact]
    public void TheWaitingBoxCountsTheOrdersAtTheirPriceAndElseSaysHowFarTheNearestHasToFall()
    {
        var groups = RestartGroups();
        var view = new OneMinuteView(TheMarketLine(groups), [], null, RestartNight, groups);
        PlanEntryView Waits(string ticker, decimal price) =>
            new(PlanEntryView.Waiting, BreakoutRule.Name, ticker) { Order = new WaitingOrderView(BreakoutRule.Name, ticker, RestartNight.AddDays(-5), price, RestartNight.AddDays(20), LastClose: 100m) };

        Assert.Equal("Waiting to buy 3 From earlier nights. 1 of them stands at or below its buy price now.", BoxOf("waiting", view, Waits("THERE", 100m), Waits("NEAR", 98m), Waits("FAR", 90m)));
        Assert.Equal("Waiting to buy 3 From earlier nights. 2 of them stand at or below their buy price now.", BoxOf("waiting", view, Waits("THERE", 100m), Waits("UNDER", 101m), Waits("FAR", 90m)));
        Assert.Equal("Waiting to buy 2 From earlier nights. The nearest needs to fall 2.0% to reach its price.", BoxOf("waiting", view, Waits("FAR", 90m), Waits("NEAR", 98m)));
    }

    // Worked by hand: two of Bounce's on the list, one of Fundamentals' and one Strong earnings ordered for itself while another trade
    // kept it off the list are four new picks of three strategies, two of them bought only on a dip.
    [Fact]
    public void TheNewIdeasBoxNamesEveryStrategyThatFoundOneAndHowEachIsBought()
    {
        var groups = RestartGroups() with { ToBuyFromReshuffles = 0 };
        SetupTileView[] tiles =
        [
            new(SetupFamilies.Pullback, "Bounce", 2, "2 new", "picks"), new(BreakoutRule.Name, "Breakout", 0, "none", "none"), new(DriftRule.Name, "Drift", 0, "none", "none"),
        ];
        var view = new OneMinuteView(TheMarketLine(groups) with { BuyPoints = 2 }, tiles, null, RestartNight, groups, Fundamentals: 1) { AlsoOrdered = [DriftRule.Name], OnDip = 2 };

        string Said(OneMinuteView one) => BoxOf("new", one)["New ideas 0 ".Length..];

        Assert.Equal("From Bounce in an uptrend, Strong earnings and Fundamentals. 2 bought at tomorrow's open, 2 only if the price dips to the buy price.", Said(view));
        Assert.Equal("From Bounce in an uptrend, Strong earnings and Fundamentals. Bought only if the price dips to the buy price.", Said(view with { OnDip = 4 }));
        Assert.Equal("From Bounce in an uptrend, Strong earnings and Fundamentals. Bought at tomorrow's open.", Said(view with { OnDip = 0 }));
        Assert.Equal("No new picks to buy at tomorrow's open.", Said(new OneMinuteView(TheMarketLine(groups), [], null, RestartNight, groups)));
        Assert.EndsWith(" The monthly books' reshuffle adds 3 more.", Said(view with { Groups = groups with { ToBuyFromReshuffles = 3 } }), StringComparison.Ordinal);

        // On a night the market check closed, what is still bought is of strategies whose own check let them.
        var shut = view with { Line = view.Line with { Open = false } };

        Assert.EndsWith(" Their strategies' own market checks let them buy.", Said(shut), StringComparison.Ordinal);
        Assert.EndsWith(
            " Its strategy's own market check let it buy.",
            Said(shut with { Line = shut.Line with { BuyPoints = 1 }, Tiles = [tiles[0] with { Count = 1 }], Fundamentals = null, AlsoOrdered = [], OnDip = 0 }),
            StringComparison.Ordinal);
    }

    // The open trades' box says how many of the trades held met their rules again tonight, and says nothing of it where none did.
    [Fact]
    public void TheOpenBoxCountsTheTradesThatMetTheRulesAgain()
    {
        var groups = RestartGroups();
        var view = new OneMinuteView(TheMarketLine(groups), [], null, RestartNight, groups);

        Assert.Contains(" 2 met the rules again.", BoxOf("open", view, new PlanEntryView(PlanEntryView.Held, BreakoutRule.Name, "ONE"), new PlanEntryView(PlanEntryView.Held, DriftRule.Name, "TWO")), StringComparison.Ordinal);
        Assert.DoesNotContain("met the rules again", BoxOf("open", view), StringComparison.Ordinal);
    }

    // A night with no row of boxes draws the AI stock picker's alone at its head, and a page read by the copy, which holds no page of the
    // picker's, draws none.
    [Fact]
    public void ThePickersBoxIsSetIntoTheRowAndStandsAloneOnANightThatDrawsNone()
    {
        const string Box = "<a class=\"g-tile g-ai\">the box</a>";

        Assert.Equal($"<section>{Box}</section>", SinglePageApp.WithPickerBox($"<section>{MarkRenderer.PickerBoxAt}</section>", Box));
        Assert.Equal("<section></section>", SinglePageApp.WithPickerBox($"<section>{MarkRenderer.PickerBoxAt}</section>", string.Empty));
        Assert.Equal($"<section class=\"tn-glance g-alone\" aria-label=\"AI stock picker\">{Box}</section><p>an early night</p>", SinglePageApp.WithPickerBox("<p>an early night</p>", Box));
        Assert.Equal("<p>an early night</p>", SinglePageApp.WithPickerBox("<p>an early night</p>", string.Empty));

        // What the box says of a night: its picks and the open they are for, none, none yet, and an earlier night it did not pick on.
        static string Words(string box) => WebUtility.HtmlDecode(Regex.Replace(box, "<[^>]+>", " ")).Trim();

        Assert.Equal("AI stock picker  4 picks  For the open of Mon 4 Jan. See its picks.", Words(SinglePageApp.PickerTonightBox(4, new DateOnly(2027, 1, 4), Universes.Large)));
        Assert.Equal("AI stock picker  1 pick  Picked tonight. See its picks.", Words(SinglePageApp.PickerTonightBox(1, null, Universes.Large)));
        Assert.Equal("AI stock picker  No picks  None for the open of Mon 4 Jan. See its page.", Words(SinglePageApp.PickerTonightBox(0, new DateOnly(2027, 1, 4), Universes.Large)));
        Assert.Equal("AI stock picker  Not yet  It starts once the store's copy ends. See its last picks.", Words(SinglePageApp.PickerTonightBox(null, null, Universes.Large)));
        Assert.Equal("AI stock picker  3 picks  On the night of 30 Dec. See its picks.", Words(SinglePageApp.PickerNightBox(3, new DateOnly(2026, 12, 30), Universes.Large)));
        Assert.Equal("AI stock picker  No picks  None on the night of 30 Dec. See that night.", Words(SinglePageApp.PickerNightBox(0, new DateOnly(2026, 12, 30), Universes.Large)));
        Assert.Equal("AI stock picker  No picks  It did not pick on this night. See its last picks.", Words(SinglePageApp.PickerNightBox(null, new DateOnly(2026, 12, 30), Universes.Large)));
        Assert.Contains("href=\"#/picker/2026-12-30?universe=400\"", SinglePageApp.PickerNightBox(3, new DateOnly(2026, 12, 30), Universes.Mid), StringComparison.Ordinal);
    }
}
