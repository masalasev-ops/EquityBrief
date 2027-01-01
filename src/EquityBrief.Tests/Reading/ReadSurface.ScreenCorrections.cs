using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, the corrections of 2026-10-13 to 19.2, 19.3 and 19.4, read back off the rendered page: Tonight's top on a
// night the families drew it holding no night card and no watch list card, its market line carrying what ran and the
// watch list's line, and its buy points one line where none lists; a phone's date line the night's short date; a press
// that redraws the screen to change one card keeping that card where it stood, read off the shell's script; and paper
// trading walking every account on the example account until the operator saves one, writing it nowhere.
// see: The bar's index menu chooses the index every page reads, each choice naming its cap and its members
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
public partial class ReadSurface
{
    // The 19.2 correction of 2026-10-17: a share under its floor is never drawn at or above it, the S&P 600's breadth of
    // 0.4497 under a floor of 0.45 reading 44.9% beside "below its floor of 45%", where a share at or above its floor and
    // one rounding under it are drawn as written; on the market line, on the closed market's lines and on a card's line.
    [Fact]
    public void ABreadthUnderItsFloorIsNeverDrawnAtOrAboveIt()
    {
        Assert.Equal(
            ["44.9", "44.9", "44.9", "44.8", "45.0", "45.0", "55.0"],
            new[] { (0.4497, 0.45), (0.44999, 0.45), (0.4495, 0.45), (0.448, 0.45), (0.45, 0.45), (0.4504, 0.45), (0.55, 0.45) }
                .Select(pair => FloorShare.Percent(pair.Item1, pair.Item2)));

        var closed = MarketBoxOf(new MarketLineView(false, 0.4497, 0.45, 0, 0, 4, 32, 0, "S&P 600", 1, 600, true, "600"));
        var open = MarketBoxOf(new MarketLineView(true, 0.45, 0.45, 0, 0, 4, 32, 0, "S&P 600", 1, 600, true, "600"));

        Assert.Contains("<span class=\"g-v weak\">Weak: none of the 3 strategies that check can buy</span>", closed, StringComparison.Ordinal);
        Assert.Contains("44.9% of S&P 600 stocks are above their 200-day average. Bounce in an uptrend, Breakout and Strong earnings need at least 45%, so they wait. The other three don't check this and can still buy.", closed, StringComparison.Ordinal);
        Assert.DoesNotContain("45.0%", closed, StringComparison.Ordinal);
        Assert.Contains("<span class=\"g-v mixed\">Mixed: all 3 strategies that check can buy</span>", open, StringComparison.Ordinal);
        Assert.Contains("45.0% of S&P 600 stocks are above their 200-day average. Bounce in an uptrend, Breakout and Strong earnings need at least 45%. The other three don't check this.", open, StringComparison.Ordinal);
        Assert.Contains(
            "S&P 600's breadth is 44.9% against its floor of 45%",
            CardLines.Market(new MarketReading(0.4497, 0.45, true), null, "S&P 600", CardSettings.Defaults).Words,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task TonightOnAFamiliesNightDrawsNoNightCardNorWatchCardItsMarketLineCarryingWhatRanAndTheWatchList()
    {
        using var store = await FamilyPagesStore();

        store.Execute("INSERT INTO watch_list (ticker, added_at) VALUES ('F1', '2026-09-01T12:00:00Z'), ('F2', '2026-09-01T12:00:00Z');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}"));

        // Neither card the night drew before the families stands; what ran tonight and the watch list with how many it holds
        // stand at the right of the page's date line, above the row of boxes.
        Assert.DoesNotContain("data-card=\"night\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card=\"watch\"", page, StringComparison.Ordinal);
        var links = Assert.Single(Blocks(page, "<span class=\"m-links\">.*?<span data-drawn-here></span></span>"));

        Assert.StartsWith($"<span class=\"m-links\"><span><a class=\"market-run\" href=\"{SinglePageApp.RunRoute}{TheSwitch}\">What ran tonight</a>", links, StringComparison.Ordinal);
        Assert.EndsWith($"<a class=\"market-watch\" data-watching=\"2\" href=\"{SinglePageApp.WatchRoute}\">Your watch list (2)</a><span data-drawn-here></span></span>", links, StringComparison.Ordinal);
        Assert.True(page.IndexOf(links, StringComparison.Ordinal) < page.IndexOf("data-card=\"one-minute\"", StringComparison.Ordinal));

        // The night drew buy points, so from 24.46 the list of every plan holds them beneath the sentence counting them.
        Assert.Matches("<p class=\"card-summary\" data-summary>[0-9]+ plans: 7 new,", page);
        Assert.Contains("data-g=\"new\" data-ticker=\"F1\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("No stock holds a plan tonight", page, StringComparison.Ordinal);
    }

    // From 22.6 a night no setup picks from draws tomorrow's buys as its one sentence with no table, and tonight in one
    // minute counts the stocks one step from qualifying, linking to their card where the night read some and any stand.
    [Fact]
    public void ANightNoSetupListsDrawsTomorrowsBuysAsItsSentenceAndCountsTheStocksOneStepShort()
    {
        var night = new DateOnly(2026, 10, 12);
        var line = new MarketLineView(true, 0.48, 0.45, 0, 0, 4, 32, 0, "S&P 600", 1, 600, true, "600");
        var region = new SinglePageApp().IndexTonightRegion(new MarkRenderer(), night, Universes.Small, string.Empty, [night], line, [], null);

        // From 24.46 the new ideas' tile says so in a sentence, and the list of every plan holds none and says why.
        Assert.Contains("<span class=\"g-s\">No new picks to buy at tomorrow's open.</span>", region, StringComparison.Ordinal);
        Assert.Contains("<p class=\"card-summary\" data-summary>No stock holds a plan tonight: no setup found a new idea, no order waits for its price and no stock already held met the rules again.</p>", region, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"pl-row", region, StringComparison.Ordinal);
        Assert.Contains("<b>32 stocks are one step from qualifying.</b>", region, StringComparison.Ordinal);

        // The S&P 600's page links what ran on its own Run page and draws no watch list, which is the S&P 500's.
        Assert.Contains($"<span class=\"m-links\"><span><a class=\"market-run\" href=\"{SinglePageApp.RunRoute}2026-10-12?universe=600\">What ran tonight</a></span><span data-drawn-here></span></span>", region, StringComparison.Ordinal);

        // A night whose stocks one step short were not read says so.
        var unread = new SinglePageApp().IndexTonightRegion(new MarkRenderer(), night, Universes.Small, string.Empty, [night], line with { CloseRead = false }, [], null);

        Assert.Contains("<b>Which stocks are one step from qualifying is not read tonight.</b>", unread, StringComparison.Ordinal);

        // A night reading no stock one step short draws no card of them and links nothing, where a night reading some links
        // to the card.
        var href = $"{SinglePageApp.NightRoute}2026-10-12?universe=600&close=open";
        var none = new SinglePageApp().IndexTonightRegion(new MarkRenderer(), night, Universes.Small, string.Empty, [night], line with { Close = 0, CloseHref = href }, [], null);
        var some = new SinglePageApp().IndexTonightRegion(new MarkRenderer(), night, Universes.Small, string.Empty, [night], line with { CloseHref = href }, [], null);

        Assert.Contains("<b>No stock is one step from qualifying.</b>", none, StringComparison.Ordinal);
        Assert.DoesNotContain("close-open", none, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card=\"close-to-buy\"", none, StringComparison.Ordinal);
        Assert.Empty(new MarkRenderer().CloseToBuy([], false, true, "500"));
        Assert.Contains($"<a class=\"close-open\" href=\"{href}\">See which, and the step each is missing</a>", WebUtility.HtmlDecode(some), StringComparison.Ordinal);
    }

    [Fact]
    public void OnAPhoneTheTitleIsDrawnWholeAndTheDateLineIsTheNightsDateBetweenItsArrows()
    {
        var picker = Cards.NightPicker(new DateOnly(2026, 10, 12), [new DateOnly(2026, 10, 9), new DateOnly(2026, 10, 12)], SinglePageApp.NightRoute, "#/");

        Assert.Contains("<summary class=\"np-date\" aria-label=\"Choose a night to view\">12 Oct 2026</summary>", picker, StringComparison.Ordinal);

        var css = Stylesheet.Css;
        var block = css[css.IndexOf("@media (max-width:560px){\n .page-head", StringComparison.Ordinal)..];

        block = block[..(block.IndexOf("\n}", StringComparison.Ordinal) + 2)];

        // The date is drawn once, with no second form of it for a phone.
        Assert.DoesNotContain("np-short", css + picker, StringComparison.Ordinal);
        // No rule holds a page's title to one line or cuts it, on a phone or a wide screen.
        Assert.Contains(" .page-head .m-screen{max-width:100%;line-height:1.25}", block, StringComparison.Ordinal);
        Assert.Empty(Regex.Matches(css, @"\.m-screen[^{]*\{[^}]*(nowrap|overflow:hidden|text-overflow)"));
        Assert.Contains(" .page-head .asof-words{display:none}", block, StringComparison.Ordinal);

        // No rule holds a masthead's date line to one line or cuts it: the night picker's line is one line by its one
        // date, and every line drawing no arrows wraps whole, a screen's sentence ending on its date, as Paper trading's
        // "as of the close of 2026-10-20", and a stock's masthead line with its previous close, its sector's link and the
        // name page's link back to its chart page among them.
        Assert.Empty(Regex.Matches(css, @"\.m-asof[^{]*\{[^}]*(nowrap|overflow:hidden|text-overflow)"));

        var stock = SinglePageApp.Masthead(
            "AAA",
            [new ChartBar(new DateOnly(2026, 10, 9), 100m, 102m, 99m, 101m, 1_000), new ChartBar(new DateOnly(2026, 10, 12), 101m, 104m, 100m, 103.5m, 1_000)],
            new NameMast("Alpha Inc", "Industrials", "Machinery", 0.0248),
            null,
            null,
            false,
            null,
            null,
            null,
            " · <a class=\"m-chart\" href=\"#/chart/AAA\">Its chart</a>");
        var line = Regex.Match(stock, "<span class=\"m-asof\">(.*)</span></div>$", RegexOptions.Singleline).Groups[1].Value;

        Assert.StartsWith("<span class=\"m-when\">As of the close of 2026-10-12", line, StringComparison.Ordinal);
        Assert.EndsWith("<a href=\"#/universe?sector=Industrials\">Industrials</a>, Machinery · <a class=\"m-chart\" href=\"#/chart/AAA\">Its chart</a>", line, StringComparison.Ordinal);
    }

    // The 19.7 correction of 2026-10-21: a date in a cell of Past picks', the Watch list's or Researched's table is drawn
    // whole, where each broke at a hyphen, "2026-10-" above "21", the Watch list's and Researched's even at 1440 px; and on
    // a phone those two tables scroll sideways in their box at a width their words read at, where they squeezed a gate's
    // pill into four lines and a row to 460 px, the pill held to one line.
    [Fact]
    public void ADateInATablesCellIsDrawnWholeAndTheWatchListAndResearchedScrollOnAPhone()
    {
        var css = Stylesheet.Css;

        Assert.Contains(".picks-table td.num:first-child,.watch-table td.num,.researched-table td.num{white-space:nowrap}", css, StringComparison.Ordinal);
        Assert.Contains(".watch-table{min-width:1240px}", css, StringComparison.Ordinal);
        Assert.Contains(".researched-table{min-width:900px}", css, StringComparison.Ordinal);
        Assert.Contains(".tbl-wrap{overflow-x:auto}", css, StringComparison.Ordinal);

        // Each of the two tables is drawn in the box that scrolls it, so its width moves the box and not the page.
        var night = new DateOnly(2026, 10, 9);
        var watch = new SinglePageApp().WatchRegion(night, [new WatchCell(new ListingCell("AAA", night, 0, 0, 10m, []), "Alpha", night, "stopped", false, new NearestSetup("breakout", 1, "volume", "volume under 1.5 times its average"), null)], 20, new MarkRenderer());
        var researched = new SinglePageApp().ResearchedRegion([new ResearchedCell("AAA", "Alpha", "Industrials", night, 8, true, ["a filing arrived after it was written"], 0.052, 10)]);

        Assert.Contains("<div class=\"tbl-wrap\"><table class=\"watch-table stack\">", watch, StringComparison.Ordinal);
        Assert.Contains("<div class=\"tbl-wrap\"><table class=\"researched-table\">", researched, StringComparison.Ordinal);

        // The first cell of a Past picks table, with the stock's column and without, is the night listed as a figure.
        var pick = new PickCell("AAA", "Alpha Inc", new DateOnly(2026, 10, 12), "swing", 100m, 96m, 110m, PickStatus.Open, 2, null, 1.02, null, null, new DateOnly(2026, 10, 14), 102m, 0.3);

        foreach (var named in new[] { true, false })
        {
            Assert.Matches("<tbody><tr [^>]*><td class=\"num\">(?:<a [^>]*>)?2026-10-12(?:</a>)?</td>", new MarkRenderer().PicksTable([pick], named));
        }
    }

    // The 16.2 correction of 2026-10-21: on a phone the account form, which paper trading and the account page both open
    // with, stands each setting's words whole above its box, one setting beneath another, where it ran as one paragraph and
    // broke "Risk a trade, per cent" across two lines; each label holds its words and its box, and the form's rule there
    // outranks the one every posted form is drawn inline by.
    [Fact]
    public void OnAPhoneTheAccountFormStandsEachSettingsWordsWholeAboveItsBox()
    {
        var form = SinglePageApp.AccountForm(null, null, null, 0.2m);

        Assert.Equal(
            ["Account size", "Risk a trade, %", "Your limit on one stock, share of the account"],
            Regex.Matches(form, "<label>([^<]+) <input name=\"(?:size|risk|cap)\"").Select(match => match.Groups[1].Value));

        // The form says what the limit it asks for is used for, and that a rule's account keeps to its own.
        // see: Every page gives an order the shares its strategy's own account buys
        Assert.Contains("data-two-limits>Your limit on one stock is for your own trades, and for a plan on a stock's page that no rule's account has. Every rule's own account keeps to 10% in one stock whatever you set here.</p>", form, StringComparison.Ordinal);

        var css = Stylesheet.Css;
        var block = css[css.IndexOf("@media (max-width:560px){\n form.account-control", StringComparison.Ordinal)..];

        block = block[..(block.IndexOf("\n}", StringComparison.Ordinal) + 2)];

        Assert.Contains(" form.account-control{display:block;margin-right:0}", block, StringComparison.Ordinal);
        Assert.Contains(" .account-control label{display:block;margin:0 0 10px}", block, StringComparison.Ordinal);
        Assert.Contains(" .account-control input{display:block;width:100%;margin-top:4px}", block, StringComparison.Ordinal);
        Assert.Contains("form[method='post']{display:inline-block;", css, StringComparison.Ordinal);

        // The two selectors weigh the same, a class or an attribute on a form, so the phone's rule outranks the posted
        // forms' inline rule only by standing after every rule stating it.
        Assert.True(
            css.IndexOf("@media (max-width:560px){\n form.account-control{display:block", StringComparison.Ordinal) > css.LastIndexOf("form[method='post']{display:inline-block;", StringComparison.Ordinal),
            "The account form's rule on a phone stands before a posted forms' inline rule, which then draws the form inline.");
    }

    [Fact]
    public async Task TonightsDateLineWordsStandApartFromItsPickerSoAPhoneDrawsThePickerAlone()
    {
        using var store = await FamilyPagesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}"));

        Assert.Contains($"<span class=\"m-asof\"><span class=\"asof-words\">Night of {TheSwitch}, computed after the close", page, StringComparison.Ordinal);
        Assert.Contains("</span><span class=\"night-picker\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void APressRedrawingTheScreenToChangeOneCardKeepsThatCardWhereItStoodReadOffTheShellsScript()
    {
        var shell = new SinglePageApp().Shell("EquityBrief");

        // A card's Showing list, from 22.6 in the tabs' place, finds its card again by the family it names; a chip, a
        // sector's tile, a column's heading or the search box by its card's own mark; each keeps how far down the window
        // the card stood.
        Assert.Contains("function keepPlace(control, find) {", shell, StringComparison.Ordinal);
        Assert.Contains("keptPlace = card ? { find: find, top: card.getBoundingClientRect().top, at: Date.now() } : null;", shell, StringComparison.Ordinal);
        Assert.Contains("keepPlace(rule, 'select[data-rule-choice=\"' + CSS.escape(rule.getAttribute('data-rule-choice')) + '\"]');", shell, StringComparison.Ordinal);
        Assert.Contains("const keeper = event.target.closest('a.chip[data-filter], a.sector-tile, a.sort, a.chip.tab, .month-pills a, .pager a.pg-btn, .vdetail .plan-foot a');", shell, StringComparison.Ordinal);
        Assert.Contains("if (keeperCard) { keepPlace(keeper, 'section.card[data-card=\"' + CSS.escape(keeperCard.getAttribute('data-card')) + '\"]'); }", shell, StringComparison.Ordinal);
        Assert.Contains("if (searched) { keepPlace(form, 'section.card[data-card=\"' + CSS.escape(searched.getAttribute('data-card')) + '\"]'); }", shell, StringComparison.Ordinal);

        // The redraw puts the card back where it stood before any other place a screen is scrolled to, within ten seconds
        // of the press, and forgets it after.
        var placed = shell.IndexOf("if (placedCard) { scrollTo(0, placedCard.getBoundingClientRect().top + scrollY - keptPlace.top); }", StringComparison.Ordinal);

        Assert.True(placed >= 0, "The redraw does not put the kept card back.");
        Assert.Contains("const placed = keptPlace && Date.now() - keptPlace.at < 10000 ? screen.querySelector(keptPlace.find) : null;", shell, StringComparison.Ordinal);
        Assert.True(placed < shell.IndexOf("else if (!fresh && scrolls[hash] != null) { scrollTo(0, scrolls[hash]); }", StringComparison.Ordinal));
        Assert.True(shell.IndexOf("keptPlace = null;", placed, StringComparison.Ordinal) > placed);
    }

    [Fact]
    public async Task PaperTradingWalksEveryAccountOnTheExampleUntilOneIsSavedAndWritesTheExampleNowhere()
    {
        Assert.Equal(new AccountSettings(100_000m, 1m, 0.2m), AccountSettings.Example);

        using var store = await FamilyPagesStore();

        var before = Directory.GetFiles(store.Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper"));

        // No settings are kept, so the page names the example at its top, walks the accounts on it and draws the account's
        // line, the statement and the chart, the form in a card of its own that Change the account opens and left empty for the operator's own.
        Assert.Contains("data-walked=\"true\" data-example=\"true\"", page, StringComparison.Ordinal);
        Assert.Contains("<p class=\"notice paper-example\" data-example=\"true\"><b>Example account</b>: each rule's account started with 100,000 dollars. Change the account to save your own, and every account is walked on yours.</p>", page, StringComparison.Ordinal);
        Assert.Contains("<p class=\"paper-line\" data-size=\"example\" data-cap=\"0.1\"><span>Account <b>$100,000</b></span><span>Each rule trades its own copy of this account.</span><span data-sizes>Bounce in an uptrend, Breakout, Strong earnings and Short-term dip put up to 1% of their account at risk on a trade.", page, StringComparison.Ordinal);
        Assert.Contains("<span>Your own trades can take up to 20% in one stock, your own limit.</span></p>", page, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"paper-change\"><a href=\"{SinglePageApp.PaperSizeRoute}&universe=500\">Change the account</a></p>", page, StringComparison.Ordinal);
        Assert.Contains("data-card=\"account-size\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-paper-chart=\"unset\"", page, StringComparison.Ordinal);
        Assert.Contains("class=\"paper-chart\"", page, StringComparison.Ordinal);
        Assert.Matches(StatementHead + " data-family=\"pullback\" data-standing=\"live\"", page);
        Assert.DoesNotContain("set your account to walk it", page, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"100000\"", page, StringComparison.Ordinal);

        // And it is written nowhere: no settings file, and no file under the data root the page's read did not find there,
        // the store's own journal aside.
        Assert.Null(AccountFile.Read(store.Root));
        Assert.False(File.Exists(AccountFile.PathIn(store.Root)));
        string[] written = [.. Directory.GetFiles(store.Root, "*", SearchOption.AllDirectories).Except(before).Where(path => !path.EndsWith("-journal", StringComparison.Ordinal) && !path.EndsWith("-wal", StringComparison.Ordinal) && !path.EndsWith("-shm", StringComparison.Ordinal))];

        Assert.True(written.Length == 0, $"The page wrote under the data root: {string.Join(", ", written)}.");

        // Once the operator saves an account, every account is walked on it and the example is named nowhere.
        AccountFile.Write(store.Root, new AccountSettings(50_000m, 0.5m, 0.1m));

        var saved = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper"));

        Assert.Contains("data-walked=\"true\" data-example=\"false\"", saved, StringComparison.Ordinal);
        Assert.Contains("<p class=\"paper-line\" data-size=\"kept\" data-cap=\"0.1\"><span>Account <b>$50,000</b></span><span>Each rule trades its own copy of this account.</span><span data-sizes>Bounce in an uptrend, Breakout, Strong earnings and Short-term dip put up to 0.5% of their account at risk on a trade.", saved, StringComparison.Ordinal);
        Assert.Contains("<span>Your own trades can take up to 10% in one stock, your own limit.</span></p>", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("paper-example", saved, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAccountsRecordCountsItsTradesAndThoseDecidedAgainstTheTestsCountInOneLine()
    {
        Assert.Equal("12 trades · 4 decided of 300", EquityBrief.Core.Loop.RuleVerdict.CountLine(false, 12, 4, 3, yours: false));
        Assert.Equal("1 trade · 0 decided of 300", EquityBrief.Core.Loop.RuleVerdict.CountLine(false, 1, 0, 0, yours: false));
        Assert.Equal("5 holdings · 2 of 36 months", EquityBrief.Core.Loop.RuleVerdict.CountLine(true, 5, 1, 2, yours: false));
        Assert.Equal("3 trades · 1 decided", EquityBrief.Core.Loop.RuleVerdict.CountLine(false, 3, 1, 0, yours: true));
    }
}
