using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, 22.16: Home, the landing page for a reader new to investing, its headline's branches and its sentences
// worked by hand from the figures, each region read back off the rendered page, the page drawn over a constructed store on
// every index, and the read-only copy holding it as its landing route.
// see: Home is the landing page for a reader new to investing, drawn by code from the newest night's figures in plain words
public partial class ReadSurface
{
    internal static readonly string[] HomeRows =
    [
        .. new[] { "The day", "Tonight's ideas", "How past ideas have done", "How it works", "The foot", "On the read-only copy" }
            .Select(row => CheckReach.Key("15.24 Home", row)),
    ];

    static readonly DateOnly HomeNight = new(2026, 10, 30);

    // The S&P 500 on a Friday it fell 1.8%: 62% of its stocks above their 200-day average against the 45% the rules buy at,
    // the VIX up and above its median, no ideas and no paper account.
    static HomeView Day(double? share = 0.62, double? floor = 0.45, double? moved = -1.8, double? vix = 2.0, bool? above = true) =>
        new(Universes.Large, HomeNight, false, share, floor, moved, [("S&P 400", -1.2), ("S&P 600", 0.4)], vix, above, [], 0, "Monday", "No stock met every rule tonight.", null)
        {
            Checks = [Checked(SetupFamilies.Pullback, share >= floor, floor), Checked(BreakoutRule.Name, share >= floor, floor), Checked(DriftRule.Name, share >= floor, floor)],
        };

    // The S&P 400, where each rule checks its own market level: its own share and no floor, as many of its three able to buy as said.
    static HomeView Mid(int open, double moved = -0.5, double share = 0.52) =>
        Day(share: share, floor: null, moved: moved) with
        {
            Reading = Universes.Mid,
            Others = [("S&P 500", -1.8), ("S&P 600", 0.4)],
            Checks = [Checked(SetupFamilies.Pullback, open > 0, 0.35), Checked(BreakoutRule.Name, open > 1, 0.40), Checked(DriftRule.Name, open > 2, 0.45)],
        };

    [Fact]
    public void HomesHeadlineIsChosenByCodeFromTheShareTheFloorTheDaysMoveAndTheRulesOpen()
    {
        // The S&P 500: 62% against 45% after a fall of 1.8%, a shaky day the rules still buy in; a fall of exactly 1% is
        // shaky and one of 0.99% is not.
        Assert.Equal("A shaky day, but still a market our rules will buy in.", SinglePageApp.HomeHeadline(Day()));
        Assert.Equal("shaky", SinglePageApp.HomeMarket(Day(moved: -1.0)));

        // Healthy from 60%, mixed with every check open beneath it down to the 45% the rules need, and weak a hair under that: 52.6%
        // is the share of 31 December, which Home called healthy.
        Assert.Equal("A healthy market: our rules can buy.", SinglePageApp.HomeHeadline(Day(moved: -0.99)));
        Assert.Equal("A healthy market: our rules can buy.", SinglePageApp.HomeHeadline(Day(share: 0.60, moved: 0.3)));
        Assert.Equal("A mixed market: our rules can still buy.", SinglePageApp.HomeHeadline(Day(share: 0.5999, moved: 0.3)));
        Assert.Equal("A mixed market: our rules can still buy.", SinglePageApp.HomeHeadline(Day(share: 0.526, moved: 0.3)));
        Assert.Equal("A mixed market: our rules can still buy.", SinglePageApp.HomeHeadline(Day(share: 0.45, moved: 0.3)));
        Assert.Equal("A weak market: the market check stops some of our rules.", SinglePageApp.HomeHeadline(Day(share: 0.4499, moved: 0.3)));
        Assert.Equal("weak", SinglePageApp.HomeMarket(Day(share: 0.40, moved: -2.5)));

        // The S&P 600, where Breakout alone checks the market: its check closed stops that one and the other five can still buy. Only
        // where all six check it and none can buy are the rules closed.
        var weak = Day(share: 0.30, moved: 0.3);
        Assert.Equal("A weak market: the market check stops some of our rules.", SinglePageApp.HomeHeadline(weak with { Checks = [Checked(BreakoutRule.Name, false, 0.40)] }));
        Assert.Equal("A weak market: the market check stops some of our rules.", SinglePageApp.HomeHeadline(weak with { Checks = [.. SharedPaper.Turns.Skip(1).Select(family => Checked(family, false, 0.40))] }));
        Assert.Equal("A weak market: the market check closed our rules tonight.", SinglePageApp.HomeHeadline(weak with { Checks = [.. SharedPaper.Turns.Select(family => Checked(family, false, 0.40))] }));

        // The S&P 400, where each strategy has a level of its own: two of three able to buy is mixed however many stocks are up, all
        // three healthy from 60% and mixed under it, none weak; and a fall of a percent or more makes a day any can buy in shaky.
        Assert.Equal("A mixed market: some of our rules can buy.", SinglePageApp.HomeHeadline(Mid(2)));
        Assert.Equal("A mixed market: some of our rules can buy.", SinglePageApp.HomeHeadline(Mid(2, share: 0.75)));
        Assert.Equal("A healthy market: our rules can buy.", SinglePageApp.HomeHeadline(Mid(3, share: 0.60)));
        Assert.Equal("A mixed market: our rules can still buy.", SinglePageApp.HomeHeadline(Mid(3)));
        Assert.Equal("A weak market: the market check stops some of our rules.", SinglePageApp.HomeHeadline(Mid(0)));
        Assert.Equal("shaky", SinglePageApp.HomeMarket(Mid(2, moved: -1.2)));
        Assert.Equal("weak", SinglePageApp.HomeMarket(Mid(0, moved: -1.2)));

        // A night no share of stocks could be read on is called none of the three, whatever the day's move.
        Assert.Equal("The market could not be read tonight.", SinglePageApp.HomeHeadline(Day(share: null)));

        // A later night still running names itself in the headline's place, the newest finished night drawn.
        Assert.Equal("Tonight's run hasn't finished yet. Showing Friday's results.", SinglePageApp.HomeHeadline(Day() with { Running = true }));
    }

    [Fact]
    public void HomesSentencesSayWhatEachNumberMeans()
    {
        Assert.Equal(
            "The S&P 500 fell 1.8% today, and investors got more nervous. 62% of stocks are above their average price of the last 200 days. Bounce in an uptrend, Breakout and Strong earnings buy only when at least 45% are. The other three do not check this.",
            SinglePageApp.HomeSummary(Day()));
        Assert.Equal(
            "The S&P 500 rose 0.6% today, and investors were calmer. 53% of stocks are above their average price of the last 200 days. Bounce in an uptrend, Breakout and Strong earnings buy only when at least 45% are. The other three do not check this.",
            SinglePageApp.HomeSummary(Day(share: 0.526, moved: 0.6, vix: -3.1)));
        Assert.Equal(
            "The S&P 500 was flat today. 40% of stocks are above their average price of the last 200 days. Bounce in an uptrend, Breakout and Strong earnings buy only when at least 45% are. The other three do not check this.",
            SinglePageApp.HomeSummary(Day(share: 0.40, moved: 0.04, vix: 0)));
        Assert.Equal(
            "The S&P 400 fell 0.5% today, and investors got more nervous. 52% of stocks are above their average price of the last 200 days. Each rule here that checks the market has a level of its own; tonight 2 of 3 can buy.",
            SinglePageApp.HomeSummary(Mid(2)));
        Assert.Equal(
            "No close of the S&P 500 is stored for today. The share of stocks above their average price of the last 200 days is not stored for today.",
            SinglePageApp.HomeSummary(Day(share: null, moved: null)));

        // A share a hair under the level the rules need, or under the one a market is healthy from, is never written as that level:
        // to a tenth there, on the sentence and on the tile both, and whole anywhere else.
        Assert.Contains(" 44.9% of stocks are above their average price of the last 200 days. ", SinglePageApp.HomeSummary(Day(share: 0.4497)), StringComparison.Ordinal);
        Assert.Contains(" 59.7% of stocks are above their average price of the last 200 days. ", SinglePageApp.HomeSummary(Day(share: 0.597)), StringComparison.Ordinal);
        Assert.Contains(" 39.9% of stocks are above their average price of the last 200 days. ", SinglePageApp.HomeSummary(Mid(1, share: 0.3996)), StringComparison.Ordinal);
        Assert.Contains("44.9% of these companies trade above their 200-day average.", TextOf(new SinglePageApp().HomeRegion(new MarkRenderer(), Day(share: 0.4497), string.Empty)), StringComparison.Ordinal);
    }

    // The tile beneath the headline says the market's own word in its colour, on a day with a sharp fall too, and never another than
    // the headline's.
    [Theory]
    [InlineData(0.62, "Healthy", "good")]
    [InlineData(0.526, "Mixed", "care")]
    [InlineData(0.40, "Weak", "bad")]
    public void HomesTrendTileSaysTheMarketsWord(double share, string word, string tone)
    {
        foreach (var moved in new[] { 0.3, -1.8 })
        {
            var page = new SinglePageApp().HomeRegion(new MarkRenderer(), Day(share: share, moved: moved), string.Empty);

            Assert.Contains($"data-signal=\"trend\" data-tone=\"{tone}\"", page, StringComparison.Ordinal);
            Assert.Contains($"<span class=\"home-word {tone}\">{word}</span>", page, StringComparison.Ordinal);
            Assert.Equal(moved > 0 ? 2 : word == "Weak" ? 2 : 1, EquityBrief.Api.Reading.SiteSweep.MarketWordsSaid(page, "S&P 500").Count(said => said.Word == word.ToLowerInvariant()));
        }
    }

    // The visible text of a fragment, its tags, scripts and styles taken out.
    static string TextOf(string fragment) =>
        WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(fragment, "<(script|style|svg)\\b.*?</\\1>", " ", RegexOptions.Singleline), "<[^>]+>", " "));

    // A line of an idea's card opening mid-sentence is found wherever it stands, and a company or ticker written in lower case is
    // no line.
    [Fact]
    public void AHomeCardLineStartingMidSentenceIsFound()
    {
        static string Card(string lines) =>
            $"<article class=\"home-idea fam-edge\" data-family=\"breakout\" data-ticker=\"ETSY\"><div class=\"home-idea-h\"><div><div class=\"home-ticker\">ETSY</div><div class=\"home-co\">eBay Inc</div></div></div>{lines}</article><p class=\"elsewhere\">outside any card.</p>";

        Assert.Empty(SinglePageApp.HomeLinesStartingMidSentence(Card("<p class=\"home-why\">A strong stock that dipped.</p><div class=\"home-odds\">Risks $1 to make about $2.50</div>")));
        Assert.Equal(
            ["rising as the stock makes new highs; it never moves down."],
            SinglePageApp.HomeLinesStartingMidSentence(Card("<div class=\"home-prices\"><div><span>Sell if it falls to</span><b>$46.00</b></div><p class=\"home-rising\">rising as the stock makes new highs; it never moves down.</p></div>")));
        Assert.Equal(["and sells at a loss."], SinglePageApp.HomeLinesStartingMidSentence(Card("<div class=\"home-odds\">and sells at a loss.</div>")));
        Assert.Equal([", so a winner runs."], SinglePageApp.HomeLinesStartingMidSentence(Card("<p class=\"home-why\"><b></b>, so a winner runs.</p>")));
        Assert.Equal(string.Empty, SinglePageApp.HomeLinesStartingMidSentence(Card("<p class=\"home-why\">Closed high.</p>")).FirstOrDefault() ?? string.Empty);
    }

    [Fact]
    public void HomesRegionsDrawTheDayTheIdeasThePastTheWayItWorksAndTheFoot()
    {
        var ideas = new HomeIdea[]
        {
            // A plan buying at 100 with its give-up price at 90 and its target at 125: it risks 10 to make 25, $2.50 a dollar.
            new(SetupFamilies.Pullback, "AAA", "Alpha Inc", "A strong stock that dipped.", 100m, 90m, 125m, false, null),
            // From 22.18 a breakout buying at 50 with its give-up price 4 beneath: it can no longer lose once a close reaches 54.
            new(BreakoutRule.Name, "BBB", null, "Closed above its highest price of the last 6 months.", 50m, 46m, null, true, null, 4m, new EquityBrief.Core.Cards.PaperWinners(3, 300, null)),
            new(ImprovingRule.Name, "CCC", "Gamma Co", "Its newest filing shows the business getting stronger: 8 of 9 checks, up from 6.", 20m, null, null, false, null),
        };
        var view = Day() with
        {
            Ideas = ideas,
            IdeasCount = 7,
            Past = new HomePast(new DateOnly(2026, 10, 2), 4, 3, 1, 12.5m, true, "SPY", [new HomeRuleRow(SetupFamilies.Pullback, "Revision 3", new DateOnly(2026, 10, 2), StoodAt(4, 1, 3_100m, 0.012, 2_000m))]),
        };
        var page = new SinglePageApp().HomeRegion(new MarkRenderer(), view, string.Empty);
        var text = TextOf(page);

        // The day: its label, its headline's branch, the bar with the floor marked at 45 and filled to 62, and the tiles.
        Assert.Contains("<section class=\"home\" data-universe=\"500\" data-night=\"2026-10-30\" data-running=\"false\">", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"screen-mast\" data-title=\"Home: S&amp;P 500 large cap\">", page, StringComparison.Ordinal);
        Assert.Contains("Friday 30 Oct · after the market closed", text, StringComparison.Ordinal);
        Assert.Contains("data-headline=\"shaky\"", page, StringComparison.Ordinal);
        Assert.Contains("<rect class=\"bar-fill open\" x=\"0\" y=\"1\" width=\"62\"", page, StringComparison.Ordinal);
        Assert.Contains("<rect class=\"bar-floor\" x=\"45\"", page, StringComparison.Ordinal);
        Assert.Contains("data-signal=\"trend\" data-tone=\"good\"", page, StringComparison.Ordinal);
        Assert.Contains("62% of these companies trade above their 200-day average. Bounce in an uptrend, Breakout and Strong earnings need at least 45%. The other three do not check this.", text, StringComparison.Ordinal);
        Assert.Contains("data-signal=\"vix\" data-tone=\"care\"", page, StringComparison.Ordinal);
        Assert.Contains("The market's fear gauge is above its typical level for the past year. Expect bigger swings.", text, StringComparison.Ordinal);
        Assert.Contains("S&P 500 down 1.8%", text, StringComparison.Ordinal);
        Assert.Contains("S&P 400 down 1.2% and S&P 600 up 0.4%.", text, StringComparison.Ordinal);

        // The ideas: the count and the session, each card's prices, the bar sized 10 to 25, a trailing plan's line in the
        // target's place, and a Fundamentals buy selling when its filings weaken.
        Assert.Contains("Latest ideas: 7 stocks to buy at Monday's open", text, StringComparison.Ordinal);
        Assert.Equal(["AAA", "BBB", "CCC"], Regex.Matches(page, "<article class=\"home-idea fam-edge\" data-family=\"[a-z]+\" data-ticker=\"([A-Z]+)\"").Select(match => match.Groups[1].Value));
        Assert.Contains("Bounce in an uptrend", text, StringComparison.Ordinal);
        Assert.Contains("<b>$100.00</b>", page, StringComparison.Ordinal);
        Assert.Contains("<b class=\"stop\" data-fact=\"stop\">$90.00</b>", page, StringComparison.Ordinal);
        Assert.Contains("<b class=\"aim\" data-fact=\"take-profit\">$125.00</b>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"home-rr\" role=\"img\" aria-label=\"Risks $1 to make about $2.50\"><div class=\"risk\" style=\"flex:10\"></div><div class=\"reward\" style=\"flex:25\"></div></div>", page, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(page, "class=\"home-rr\""));
        Assert.Contains("<span>Sell on a close under</span><b class=\"aim\" data-fact=\"take-profit\">a give-up price that rises</b>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("No fixed target", page, StringComparison.Ordinal);

        // The breakout alone says the one line, and nothing else of how it rises.
        Assert.Single(Regex.Matches(text, Regex.Escape("The give-up price rises as the stock climbs, so a winner can keep running.")));
        Assert.DoesNotContain("rising as the stock", text, StringComparison.Ordinal);
        Assert.DoesNotContain("home-rising", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Breakouts earn most", text, StringComparison.Ordinal);
        Assert.Empty(SinglePageApp.HomeLinesStartingMidSentence(page));

        // The read-only copy's Home says the same.
        var copied = new SinglePageApp().HomeRegion(new MarkRenderer { Copying = true }, view, string.Empty);

        Assert.Single(Regex.Matches(TextOf(copied), Regex.Escape("The give-up price rises as the stock climbs, so a winner can keep running.")));
        Assert.DoesNotContain("rising as the stock", TextOf(copied), StringComparison.Ordinal);
        Assert.DoesNotContain("Breakouts earn most", TextOf(copied), StringComparison.Ordinal);
        Assert.Empty(SinglePageApp.HomeLinesStartingMidSentence(copied));

        // From 22.18 the close past which the breakout can no longer lose, 50 and its distance of 4, and its rule's record below
        // the count it needs.
        Assert.Contains("<b class=\"stop\" data-fact=\"stop\">$46.00</b><small class=\"dist\" data-distance>8.0% down</small></div>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"home-odds home-noloss\" data-no-loss=\"54\">The trade can no longer lose once the stock reaches about $54.00.</div>", page, StringComparison.Ordinal);
        Assert.Contains("The Breakout rule has 3 of the 300 finished trades its record needs.", text, StringComparison.Ordinal);
        Assert.Contains("<div><span>Sell when</span><b class=\"stop\">its filings weaken</b></div>", page, StringComparison.Ordinal);
        Assert.Contains("<a class=\"home-plan\" href=\"#/plans/AAA?universe=500\">See the plan</a>", page, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/plans?universe=500\">See all 7 of the latest ideas with their full plans</a>", page, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.IdeasNote, text, StringComparison.Ordinal);

        // The past: the pullback's revision on its own row at 3.1%, $3,100 on $100,000, beside SPY's 1.2% over its days, its two
        // comparisons with the fund each under its name, the whole account's $3,100 less $1,200, every closed trade counted with its
        // result, and no average.
        Assert.Contains("Every strategy since 2 Oct: 4 closed, 3 made money, 1 lost, +$13 together. Closed trades lists each.", Regex.Replace(WebUtility.HtmlDecode(page), "<[^>]+>", string.Empty), StringComparison.Ordinal);
        Assert.Contains(" <a href=\"#/paper/closed?universe=500\">Closed trades</a> lists each.</p>", WebUtility.HtmlDecode(page), StringComparison.Ordinal);
        Assert.Contains("Still early: each rule needs about 300 finished trades for a fair verdict.", text, StringComparison.Ordinal);
        Assert.Matches("<tr data-family=\"pullback\"[^>]*><td><a href=\"#/paper/rule/pullback\\?universe=500\">Bounce in an uptrend</a><span class=\"row-note\">Revision 3</span></td>", page);
        Assert.Equal(
            [
                "Running since: 2 Oct",
                "Trades closed / open: 4 / 1",
                "Result so far: +3.1% +$3,100",
                "SPY, the S&P 500's fund, over the same days: +1.2%",
                "Its stocks against the fund: +$2,000",
                "Its whole account, idle cash included, against the fund: +$1,900",
            ],
            HomeRowSaid(page, SetupFamilies.Pullback));
        Assert.DoesNotContain("averaged", page, StringComparison.Ordinal);

        // How it works: each tile opening Tonight at its family's card; and the foot with the disclaimer beneath it.
        Assert.Equal(
            ["#/plans?universe=500&setup=pullback", "#/plans?universe=500&setup=breakout", "#/plans?universe=500&setup=drift", "#/plans?universe=500&setup=improving"],
            Regex.Matches(Regex.Match(page, "<div class=\"card-b home-learn\">.*?</section>", RegexOptions.Singleline).Value, "<a href=\"([^\"]+)\"").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value)));
        Assert.Contains("<div class=\"home-foot\"><span>Want every number, every rule and every change to one being tested?</span><a class=\"go\" href=\"#/plans?universe=500\">Open the full Plans page</a></div>", page, StringComparison.Ordinal);
        Assert.EndsWith($"<p class=\"home-disclaimer\">{SinglePageApp.Disclaimer}</p></section>", page, StringComparison.Ordinal);

        // No word Home bans reaches the reader, the card's line in the operator's words of 2026-11-24, item 7, "Its setup's
        // record", and the chips' count in their words of that evening, "4 ideas tonight in 3 setups", set aside.
        Assert.DoesNotMatch(new Regex("\\b(breadth|stops?|setups?|variants?|edges?|R|risk units|typical days' moves)\\b", RegexOptions.IgnoreCase), Regex.Replace(text.Replace("Its setup's record", string.Empty, StringComparison.Ordinal), "(ideas?|picks?)( watched)? (tonight )?in \\d+ setups?", string.Empty));
    }

    [Fact]
    public void HomeWithNoIdeasAndNoFiguresSaysSoAndTheS400sLinksKeepItsIndex()
    {
        var weak = Day(share: 0.40) with { NoIdeas = "The market was too weak for the rules to buy tonight." };
        var page = new SinglePageApp().HomeRegion(new MarkRenderer(), weak, string.Empty);

        Assert.Contains("<p class=\"card-summary\" data-ideas=\"none\">No new ideas from the latest night. The market was too weak for the rules to buy tonight.</p>", page, StringComparison.Ordinal);
        Assert.Contains("Latest ideas: 0 stocks to buy Monday morning", TextOf(page), StringComparison.Ordinal);
        Assert.Contains("No idea has been bought on paper on this index yet.", TextOf(page), StringComparison.Ordinal);

        // Nothing stored: each tile says so and draws no blank.
        var bare = new SinglePageApp().HomeRegion(new MarkRenderer(), Day(share: null, moved: null, vix: null, above: null), string.Empty);

        Assert.Equal(3, Regex.Matches(bare, "<span class=\"home-meaning\">No figure stored for today</span>").Count);
        Assert.DoesNotContain("class=\"market-bar\"", bare, StringComparison.Ordinal);

        // The S&P 400: its own share with no floor marked, the rules open in the tile, and every link to Tonight keeping it.
        var mid = new SinglePageApp().HomeRegion(new MarkRenderer(), Mid(2), string.Empty);

        Assert.Contains("data-headline=\"mixed\"", mid, StringComparison.Ordinal);
        Assert.DoesNotContain("bar-floor", mid, StringComparison.Ordinal);
        Assert.Contains("52% of these companies trade above their 200-day average. Each rule here that checks the market has a level of its own; tonight 2 of 3 can buy.", TextOf(mid), StringComparison.Ordinal);
        Assert.Contains("data-signal=\"trend\" data-tone=\"care\"", mid, StringComparison.Ordinal);
        Assert.Contains("<a class=\"go\" href=\"#/plans?universe=400\">", mid, StringComparison.Ordinal);
        Assert.Contains("href=\"#/plans?universe=400&amp;setup=drift\"", mid, StringComparison.Ordinal);
    }

    // A rule's result rounding to nought draws no sign, either side of nought and at nought, and any other its own: what an account
    // of $100,000 made, and its return.
    [Theory]
    [InlineData(5_000, "+5.0% +$5,000")]
    [InlineData(-5_000, "-5.0% -$5,000")]
    [InlineData(40, "0.0% +$40")]
    [InlineData(-40, "0.0% -$40")]
    [InlineData(0, "0.0% $0")]
    public void AHomeRulesResultDrawsNoSignOnANought(int made, string shown)
    {
        var table = SinglePageApp.RulesTable(new HomePast(new DateOnly(2026, 10, 2), 1, 0, 0, 0m, false, "SPY", [new HomeRuleRow(SetupFamilies.Pullback, "Revision 3", new DateOnly(2026, 10, 2), StoodAt(1, 0, made))]), "500");

        Assert.Contains("Result so far: " + shown, HomeRowSaid(table, SetupFamilies.Pullback));
    }

    [Fact]
    public async Task HomeIsDrawnAtItsRouteOnEveryIndexAndTheBarOpensItBeforeTonight()
    {
        using var store = await FixtureExpectations.WithListings();
        using var host = new PassHost(store.Root) { Clock = FixedClock.At(DateTimeOffset.Parse("2026-10-10T16:00:00Z", CultureInfo.InvariantCulture), SessionZones.UnitedStates) };
        using var client = host.CreateClient();

        foreach (var index in Universes.Offered)
        {
            var page = await client.GetStringAsync("/screens/home" + (index == Universes.Large ? string.Empty : "?universe=" + index.Word));

            Assert.Contains(WebUtility.HtmlEncode("Home: " + index.Titled), page, StringComparison.Ordinal);
            Assert.Contains("<p class=\"home-disclaimer\">", page, StringComparison.Ordinal);
        }

        // The shell's bar: Home first, then Tonight at its own route, and the brand opening Home.
        var shell = await client.GetStringAsync("/");

        Assert.Contains("<a class=\"m-brand\" href=\"#/\">", shell, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/\" data-view=\"home\">Home</a><div class=\"m-group\" data-group=\"latest\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Latest ideas</button><div class=\"m-drop\"><a href=\"#/plans\" data-view=\"tonight\">Plans</a>", shell, StringComparison.Ordinal);
        Assert.Contains("fetch('/screens/home'", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReadOnlyCopyHoldsHomeAsItsLandingRouteAndTonightAtItsOwn()
    {
        Assert.Equal([("#/", "Home"), ("#/plans", "Plans"), ("#/reached", "Reached today")], SiteCopy.Menu.Take(3).Select(entry => (entry.Route, entry.Words)));
        Assert.Equal("/screens/home?universe=400", SiteCopy.ServerRoute(SiteCopy.Canonical("#/?universe=400")));
        Assert.Equal("/screens/tonight", SiteCopy.ServerRoute(SiteCopy.Canonical("#/plans?setup=drift")));
        Assert.Equal(["#/", "#/plans"], EquityBrief.Api.Cloudflare.SiteCopyCommand.IndexScreens.Take(2));

        // Home and Tonight are written to files of their own, so neither is drawn over the other.
        Assert.Equal("screens/home.html", SiteCopy.FileOf("#/"));
        Assert.Equal("screens/plans.html", SiteCopy.FileOf("#/plans"));
        Assert.Equal("screens/home~universe-400.html", SiteCopy.FileOf(SiteCopy.Canonical("#/?universe=400")));

        // Home's head carries the copy's own mark, the night's close, and no second line.
        var marked = SiteCopy.HomeMarked("<span class=\"m-asof\">Night of 2026-10-30, computed after the close</span>", HomeNight);

        Assert.Equal("<span class=\"m-asof\">As of the close of 30 Oct</span>", marked);
    }
}
