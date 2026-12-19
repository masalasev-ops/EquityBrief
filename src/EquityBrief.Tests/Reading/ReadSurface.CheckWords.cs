using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Reading;

// Why a stock qualified in plain words, what its rule needed opening on the figure it read. Each sentence is written by the
// rule's own writer at settings no rule runs with, so a hover stating a setting of its own rather than the one written fails.
public partial class ReadSurface
{
    static string WhyDrawn(string family, string step, string reason)
    {
        var card = new MarkRenderer().DecisionCard(new DecisionCardView("GSPC", new DateOnly(2026, 12, 11), family, "F1", "the setup", 50m, 45m, 62m,
            [new CardLineView(1, "Trend and strength", "tick", $"Passed every gate of the setup on the S&P 500: {step}, {reason}.")], null));

        return Regex.Match(card, "<span class=\"card-words\">(.*?)</span></li>", RegexOptions.Singleline).Groups[1].Value;
    }

    static (string Read, string Needs)[] NeedsDrawn(string html) =>
    [
        .. Regex.Matches(html, "<span class=\"tipped\" tabindex=\"0\" data-needs>(?<read>[^<]*)<span class=\"head-tip\" role=\"tooltip\">(?<needs>[^<]*)</span></span>")
            .Select(found => (WebUtility.HtmlDecode(found.Groups["read"].Value), WebUtility.HtmlDecode(found.Groups["needs"].Value))),
    ];

    static string PlainOf(string html) => WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html, "<span class=\"head-tip\".*?</span>", string.Empty), "<[^>]+>", string.Empty));

    // see: A check a stock passed is said in plain words and what its rule needed opens on the figure it read
    [Fact]
    public void EachCheckAStockPassedIsInPlainWordsAndItsHoverStatesTheSettingItsRuleRead()
    {
        // The market share: 57.3% read against a floor of 41.5%, no rule's floor.
        var market = WhyDrawn(SetupFamilies.Pullback, "market", RuleWording.SwingGates.BreadthAgainstFloor(0.573, true, 0.415));

        Assert.Equal([("57.3%", "Needs at least 41.5%")], NeedsDrawn(market));
        Assert.EndsWith("57.3% of its index's stocks stand above their 200-day average.", PlainOf(market), StringComparison.Ordinal);

        // The strength: a place of 0.688 is stronger than about 69 in a hundred, against a floor of 0.350.
        var strength = WhyDrawn(SetupFamilies.Pullback, "trend and strength", RuleWording.SwingGates.TrendAndStrength(true, "uptrend", 0.688, true, 0.35));

        Assert.Equal([("69%", "Needs at least 35%")], NeedsDrawn(strength));
        Assert.Contains("stronger than about 69% of its index's stocks", PlainOf(strength), StringComparison.Ordinal);

        // The reward and the stop, two figures in one sentence, each opening its own need.
        var trade = WhyDrawn(SetupFamilies.Pullback, "trade", RuleWording.SwingGates.RewardAndStop(4.1667m, true, 2.75, 0.97, true, 0.3, 3.6));

        Assert.Equal([("$4.17", "Needs at least $2.75"), ("0.97 typical days' moves", "Needs between 0.3 and 3.6")], NeedsDrawn(trade));
        Assert.Contains("it can make $4.17 for every $1 at risk", PlainOf(trade), StringComparison.Ordinal);

        // A breakout's volume and its ranges: 1.23% of the close over 15 days against 2.01% over the 15 before them.
        var volume = WhyDrawn(BreakoutRule.Name, "volume", RuleWording.Breakout.Volume(3.21, true, 1.7));
        var ranges = WhyDrawn(BreakoutRule.Name, "tightened", RuleWording.Breakout.Ranges(15, 0.0123, true, 0.77, 0.0201));

        Assert.Equal([("3.21 times", "Needs at least 1.7 times")], NeedsDrawn(volume));
        Assert.Equal([("1.23% of the close", "Needs no wider than 0.77 times theirs")], NeedsDrawn(ranges));
        Assert.EndsWith("is 1.23% of the close, against 2.01% over the 15 before them.", PlainOf(ranges), StringComparison.Ordinal);

        // An earnings report's move and its volume.
        var reaction = WhyDrawn(DriftRule.Name, "reaction", RuleWording.Drift.Reaction(true, 2.06, true, 0.9));
        var heavy = WhyDrawn(DriftRule.Name, "volume", RuleWording.Drift.Volume(2.96, true, 1.35));

        Assert.Equal([("2.06 typical days' moves", "Needs at least 0.9 up")], NeedsDrawn(reaction));
        Assert.Equal([("2.96 times", "Needs at least 1.35 times")], NeedsDrawn(heavy));

        // None of them still says the stored words for a setting, and a sentence stating none opens nothing.
        foreach (var drawn in new[] { market, strength, trade, volume, ranges, reaction, heavy })
        {
            Assert.DoesNotContain("at or above", PlainOf(drawn), StringComparison.Ordinal);
            Assert.DoesNotContain("its floor of", PlainOf(drawn), StringComparison.Ordinal);
            Assert.DoesNotContain("no wider than", PlainOf(drawn), StringComparison.Ordinal);
        }

        Assert.Empty(NeedsDrawn(WhyDrawn(BreakoutRule.Name, "new high", RuleWording.Breakout.NewHigh(50m, true, 251, 49m))));
    }

    // A check saying nothing the stock read stands alike on every card, as a label without a full stop, and one stating a figure of
    // the stock's own is a sentence still.
    // see: A fact many cards state alike stays on each card as a label without its full stop
    [Theory]
    [InlineData("Price and trading high enough: a close of at least $5 and $10 million a trading day.", "Price and trading high enough")]
    [InlineData("A sharp drop: a fall of at least 3 typical days' moves over its 3 trading days.", "A sharp drop")]
    [InlineData("Its rule, 1.5 times the volume.", "Passed every setting its strategy runs with on its index")]
    [InlineData("The market check open: the VIX above its own median of the 252 trading days before.", "The market check open: the VIX stands above its usual level")]
    [InlineData("On heavy volume: the report day's volume was 2.24 times its 50-day average, at or above 2.0.", "On heavy volume: the report day's volume was 2.24 times its 50-day average.")]
    public void ACheckThatReadsAlikeOnEveryCardIsALabel(string stored, string plain)
        => Assert.Equal(plain, PlainOf(CheckWords.Drawn(stored)));

    // Each night COP was picked links to that night: a rule's, met again or first listed, to its index's Plans of the night, and
    // the AI stock picker's to its own night, naming the trade so the account holding it is the one opened.
    // see: A link to a night opens that night, and one of the picker's opens on the account whose list holds it
    [Fact]
    public void EachNightAStockQualifiedLinksToItsOwnNightAndThePickersToItsOwnList()
    {
        var stock = StockOf(StockBook());
        var drawn = WebUtility.HtmlDecode(new MarkRenderer().EveryTimeItQualified(stock));
        var links = Regex.Matches(drawn, "<a href=\"(?<to>[^\"]+)\" data-its-night=\"(?<night>[^\"]+)\">(?<said>[^<]+)</a>").Select(found => (found.Groups["said"].Value, found.Groups["to"].Value)).ToArray();

        Assert.Equal(
            [
                ("2 Dec", "#/night/2026-12-02?universe=500"),
                ("1 Dec", "#/night/2026-12-01?universe=500"),
                ("27 Nov", "#/night/2026-11-27?universe=500"),
                ("12 Nov", "#/night/2026-11-12?universe=500"),
                ("25 Nov", "#/picker/nights?universe=500&night=2026-11-25&trade=" + Uri.EscapeDataString("the AI stock picker on the S&P 500|COP|2026-11-25")),
                ("10 Nov", "#/night/2026-11-10?universe=500"),
                ("3 Nov", "#/night/2026-11-03?universe=500"),
            ],
            links);

        // A night another index's rule met it on opens that index's Plans and not the page's own.
        var middle = new OrderStatus("MID", SetupNames.WhoOf("pullback", "S&P 400"), "COP", new(2026, 11, 24), OrderStatus.Waiting) { Family = "pullback", Price = 50m };
        var both = StockPlans.Of("COP", new OrderStatusBook(StockNight, true, [middle]), 60m, [new MetAgainNight("pullback", new(2026, 11, 27), "MID")], null, null, _ => null, "500");

        Assert.Equal(["#/night/2026-11-27?universe=400", "#/night/2026-11-24?universe=400"], both.Every.Select(plan => plan.NightHref));
    }

    // The first picker, all 1,500 stocks, alone picked on 20 Nov and each index's own version on 23 Nov. An address naming a night
    // and no account opens the account whose list holds it, the night open; one naming an account keeps to it.
    [Fact]
    public async Task ANightOfThePickersOpensOnTheAccountWhoseListHoldsIt()
    {
        using var store = AcrossStore(ownNights: true);
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<(string Account, string[] Open)> At(string query)
        {
            var page = await client.GetStringAsync("/screens/judge-nights?universe=500" + query);

            return (Regex.Match(page, "<section class=\"judge-trades\"[^>]* data-account=\"([^\"]+)\"").Groups[1].Value,
                [.. Regex.Matches(page, "<details class=\"ap-night\"[^>]* data-night=\"([^\"]+)\" open>").Select(found => found.Groups[1].Value)]);
        }

        var first = await At("&night=2026-11-20");
        var own = await At("&night=2026-11-23");

        Assert.Equal("across", first.Account);
        Assert.Equal(["2026-11-20"], first.Open);
        Assert.Equal("record", own.Account);
        Assert.Equal(["2026-11-23"], own.Open);
        Assert.Equal("record", (await At(string.Empty)).Account);
        Assert.Equal("record", (await At("&night=2026-11-20&account=record")).Account);
    }

    // What the picks made beside the same plans on every stock says its side once, by the word and not by a sign as well.
    [Theory]
    [InlineData(-0.21, "<b>$0.21</b> less")]
    [InlineData(2.25, "<b>$2.25</b> more")]
    [InlineData(-0.004, "<b>No more</b> and no less")]
    public void ThePicksBesideTheSamePlansSayTheirSideOnce(double over, string drawn)
        => Assert.Equal(drawn, SinglePageApp.OverThePlans(over));

    // see: The picker's record stands beside how its picks compare with the rules'
    [Fact]
    public async Task ThePickersRecordAndItsComparisonWithTheRulesStandInOneRowAboveTheFourAccounts()
    {
        using var store = AcrossStore(ownNights: true);
        var page = (await PickerPagesAsync(store))["GSPC"];
        var beside = Regex.Match(page, "<div class=\"judge-beside\">(.*?</section>)(.*?</section>)</div>", RegexOptions.Singleline);

        Assert.Contains("data-card=\"judge-score\"", beside.Groups[1].Value, StringComparison.Ordinal);
        Assert.Contains("data-card=\"judge-looked\"", beside.Groups[2].Value, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(page, "data-card=\"judge-looked\""));
        Assert.True(beside.Index < page.IndexOf("data-card=\"judge-chart\"", StringComparison.Ordinal));
        Assert.Contains(".judge-beside{display:grid;", Stylesheet.Css, StringComparison.Ordinal);
    }

    // A picked stock's page holds its entry check once, opening Value and technicals, with every line the report's drew and the
    // report's section beneath it; a page about an earlier night draws it where it stood.
    [Fact]
    public async Task APickedStocksPageHeadsItsEntryCheckOnce()
    {
        using var store = StockPageStore();

        store.Execute("INSERT OR REPLACE INTO entry_reading (ticker, session_date, close, typical_day, stretch_percent, stretch_days, stretch_share, highest_since, history_start, wait_low, wait_high, wait_stop, wait_exit, wait_reward, wait_why, run_id) SELECT DISTINCT ticker, '2026-10-02', '50', 2.0, 4.0, 1.0, 40.0, '2026-10-01', '2025-01-02', '46', '47', '44', '53', 2.6, 'band', 'test' FROM decision_card WHERE session_date = '2026-10-02';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = await client.GetStringAsync("/screens/chart/M2");
        var from = page.IndexOf("<div class=\"sp-panel\" data-tab=\"value\">", StringComparison.Ordinal);

        Assert.Single(Regex.Matches(page, "<h3>Entry check</h3>"));
        Assert.Contains(" id=\"card\"", page, StringComparison.Ordinal);
        Assert.StartsWith("<div class=\"sp-panel\" data-tab=\"value\"><section class=\"entry-check\" id=\"entry-check\" data-ticker=\"M2\">", page[from..], StringComparison.Ordinal);
        Assert.Single(Regex.Matches(await client.GetStringAsync("/screens/name/M2/2026-10-02"), "<h3>Entry check</h3>"));
    }

    // The report's entry check carries the flags its own bands raise, so it is the one kept where the page could draw both, and
    // the page's own stands only where no report drew one.
    [Fact]
    public void TheReportsEntryCheckIsTheOneAStocksPageKeeps()
    {
        var brief = new BriefView("Summary.", [new BriefPanel("chart", "The chart says", [new BriefLine("trend", "Trend.")])], [], null);

        string Page(IReadOnlyDictionary<string, string> report) => new SinglePageApp().ChartRegion(
            new MarkRenderer(), new ChartPageView("COP", "daily", [], [], [], [], [], null, [], null, Brief: brief) { Stock = StockOf(StockBook()) },
            [], null, null, null, null, null, null, entryCheck: "<p>the page's own</p>", report: report);

        var both = Page(new Dictionary<string, string> { ["entry-check"] = "<p>the report's</p>" });

        Assert.Contains("<p>the report's</p>", both, StringComparison.Ordinal);
        Assert.DoesNotContain("<p>the page's own</p>", both, StringComparison.Ordinal);
        Assert.Contains("<p>the page's own</p>", Page(new Dictionary<string, string>()), StringComparison.Ordinal);
    }

    // The press stands straight beneath the plan it records and above everything the card says after it, and posts where it did.
    // see: A trade is recorded beside the plan it was bought on
    [Fact]
    public void TheTradePressStandsStraightBeneathThePlanAndPostsWhereItDid()
    {
        var card = new MarkRenderer().DecisionCard(new DecisionCardView("MID", new DateOnly(2026, 10, 2), "breakout", "M1", "the breakout", 50m, 47.30m, 58m,
            [new CardLineView(1, "Trend and strength", "tick", "Passed every gate of the breakout on the S&P 400: " + "volume, volume 3.21 times its 50-session average, at or above 1.5.")], null) { Pressable = true });
        var plan = card.IndexOf("<section class=\"card-plan\"", StringComparison.Ordinal);
        var taken = card.IndexOf("<section class=\"card-taken\">", StringComparison.Ordinal);

        Assert.True(plan > 0);
        Assert.Equal(taken, card.IndexOf("</section>", plan, StringComparison.Ordinal) + "</section>".Length);
        Assert.Single(Regex.Matches(card, "class=\"card-taken\""));
        Assert.Contains("<form class=\"card-press\" method=\"post\" action=\"/taken/MID/2026-10-02/breakout/M1\">", card, StringComparison.Ordinal);
    }
}
