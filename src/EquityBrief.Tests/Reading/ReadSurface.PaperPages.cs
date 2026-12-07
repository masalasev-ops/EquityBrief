using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-02, Stage D: Paper trading as four pages, each at its own address; the old addresses
// each opening the page that holds what they named; every section the one page drew on one of the four; a rule's card counting
// every trade it holds whatever revision bought it and saying why a quiet rule is quiet; and every row's shares.
// see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
public partial class ReadSurface
{
    internal static string[] PaperFourPageRows =>
    [
        CheckReach.Key("15.21 Paper trading", "Four pages and their addresses"),
        CheckReach.Key("15.21 Paper trading", "A rule's card on Accounts"),
        CheckReach.Key("15.21 Paper trading", "Every trade open now"),
        CheckReach.Key("15.21 Paper trading", "A rule's lists"),
    ];

    // Every section the one page drew, by the card it stands in, and the page of the four it stands on.
    static readonly (string Card, string Part)[] PaperSections =
    [
        ("data-card=\"order-changes\"", "orders"),
        ("data-card=\"account\"", "accounts"),
        ("data-card=\"paper-chart\"", "accounts"),
        ("class=\"running-line\"", "accounts"),
        ("class=\"setup-tiles\"", "accounts"),
        ("data-card=\"paper-open-now\"", "accounts"),
        ("class=\"paper-combined-fold\"", "accounts"),
        ("class=\"paper-bought-fold\"", "accounts"),
        ("class=\"guide paper-guide\"", "accounts"),
        ("data-card=\"paper-revision\"", "rule/breakout"),
        ("data-card=\"paper-scorecard\"", "rule/breakout"),
        ("data-card=\"paper-variants\"", "rule/breakout"),
        ("class=\"earlier-revisions\"", "rule/breakout"),
        ("data-card=\"paper-yours\"", "mine"),
    ];

    [Fact]
    public async Task EverySectionOfTheOnePageStandsOnOneOfTheFourAndOnNoOther()
    {
        using var store = await PaperVariantsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var pages = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var part in new[] { "orders", "accounts", "rule/breakout", "mine" })
        {
            pages[part] = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/" + part));
        }

        foreach (var (card, part) in PaperSections)
        {
            foreach (var (name, html) in pages)
            {
                Assert.True(html.Contains(card, StringComparison.Ordinal) == (name == part), $"{card} on {name}, expected on {part} alone");
            }
        }

        // Each page names itself at its top, a rule's by its rule, and its index menu opens the same page on the index chosen.
        Assert.Contains("<span class=\"m-screen\">Orders: S&P 500", pages["orders"], StringComparison.Ordinal);
        Assert.Contains("<span class=\"m-screen\">Accounts: S&P 500", pages["accounts"], StringComparison.Ordinal);
        Assert.Contains("<span class=\"m-screen\">Breakout: S&P 500", pages["rule/breakout"], StringComparison.Ordinal);
        Assert.Contains("<span class=\"m-screen\">Your trades: S&P 500", pages["mine"], StringComparison.Ordinal);

        foreach (var (name, html) in pages)
        {
            Assert.Contains($"<select data-universe-route=\"#/paper/{name}\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<select data-merge-key", html, StringComparison.Ordinal);
            Assert.DoesNotContain("data-oc-index", html, StringComparison.Ordinal);
        }

        // The menu names the four, each opening its own.
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains("data-group=\"paper\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Paper trading</button><div class=\"m-drop\"><a href=\"#/paper/orders\" data-view=\"paper-orders\">Orders</a><a href=\"#/paper/accounts\" data-view=\"paper-accounts\">Accounts</a><a href=\"#/paper/rule/pullback\" data-view=\"paper-rule\">Rules</a><a href=\"#/paper/mine\" data-view=\"paper-mine\">Your trades</a></div>", shell, StringComparison.Ordinal);
    }

    // Each address the one page answered opens the page of the four that holds what it named, in the shell's script and in the
    // map the sweep and the read-only copy read.
    [Theory]
    [InlineData("#/paper", "#/paper/orders", "/screens/paper/orders")]
    [InlineData("#/paper?universe=400", "#/paper/orders?universe=400", "/screens/paper/orders?universe=400")]
    [InlineData("#/account", "#/paper/accounts", "/screens/paper/accounts")]
    [InlineData("#/paper?universe=600&span=30", "#/paper/accounts?universe=600&span=30", "/screens/paper/accounts?universe=600&span=30")]
    [InlineData("#/paper?universe=400&bought=closed&show=drift", "#/paper/accounts?universe=400&bought=closed&show=drift", "/screens/paper/accounts?universe=400&bought=closed&show=drift")]
    [InlineData("#/paper?universe=400&rule=breakout", "#/paper/rule/breakout?universe=400", "/screens/paper/rule/breakout?universe=400")]
    [InlineData("#/paper?tab=recent", "#/paper/rule/pullback?tab=recent", "/screens/paper/rule/pullback?tab=recent")]
    [InlineData("#/paper?universe=400&rule=drift&show-rule=revision-3&tab=closed&page=2", "#/paper/rule/drift/revision-3?universe=400&tab=closed&page=2", "/screens/paper/rule/drift/revision-3?universe=400&tab=closed&page=2")]
    [InlineData("#/paper?rule=drift&unfold=v-1&tab=open&page=3&vtab=closed&vpage=2", "#/paper/rule/drift/v-1?tab=closed&page=2", "/screens/paper/rule/drift/v-1?tab=closed&page=2")]
    public void EachOldAddressOpensThePageThatHoldsWhatItNamed(string old, string moved, string server)
    {
        var cut = old.IndexOf('?', StringComparison.Ordinal);
        var (path, query) = SinglePageApp.PaperMoved(cut < 0 ? old : old[..cut], cut < 0 ? string.Empty : old[(cut + 1)..]);

        Assert.Equal(moved, path + (query.Length == 0 ? string.Empty : "?" + query));
        Assert.Equal(server, SinglePageApp.ServerRouteOf(old));
        Assert.Equal(server, SinglePageApp.ServerRouteOf(moved));
    }

    [Fact]
    public void TheShellMovesAnOldAddressByTheSameListsAndAsksForEachPageAtItsOwnRoute()
    {
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains("} else if (path === '#/paper' || path === '#/account') {", shell, StringComparison.Ordinal);
        Assert.Contains("[path, query] = paperMoved(path, query);", shell, StringComparison.Ordinal);
        Assert.Contains("if (path === '#/account') { return ['#/paper/accounts', held.toString()]; }", shell, StringComparison.Ordinal);
        Assert.Contains("[\"rule\",\"show-rule\",\"tab\",\"page\",\"unfold\",\"vtab\",\"vpage\",\"variants\"].some(key => held.has(key))", shell, StringComparison.Ordinal);
        Assert.Contains("[\"show\",\"bought\",\"family\",\"span\"].some(key => held.has(key)) ? '#/paper/accounts' : '#/paper/orders'", shell, StringComparison.Ordinal);
        Assert.Contains("return ['#/paper/rule/' + (named || varied || 'pullback') + (drawn ? '/' + encodeURIComponent(drawn) : ''), held.toString()];", shell, StringComparison.Ordinal);
        Assert.Contains("path === '#/paper/orders' || path === '#/paper/accounts' || path === '#/paper/mine' || path.startsWith('#/paper/rule/')", shell, StringComparison.Ordinal);
        Assert.Contains("const paper = await fetch('/screens/' + part + (query ? '?' + query : ''));", shell, StringComparison.Ordinal);
    }

    // The S&P 400's accounts over the walk worked by hand beside the tiles' test: the pullback's O1 and S1 of 10 shares at 100
    // and O2 of 19 at 50, and the breakout's O3 of 25 at 40, each row its shares, what they cost and what they lose at the stop.
    [Fact]
    public async Task AccountsDrawsEveryTradeOpenNowWithItsSharesAndWhatTheyCost()
    {
        using var store = await PaperIndexStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/accounts?universe=400"));
        var rows = Regex.Matches(page, "<tr class=\"held-now\" data-ticker=\"([A-Z0-9]+)\" data-family=\"([a-z]+)\".*?</tr>", RegexOptions.Singleline)
            .ToDictionary(match => match.Groups[1].Value, match => match.Value, StringComparer.Ordinal);

        Assert.Equal(["O1", "O2", "O3", "S1"], rows.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("data-count=\"4\" data-count-shown=\"4\">Showing 4 of 4 open trades</p>", page, StringComparison.Ordinal);

        // A group a rule in the menu's order, the pullback's three costing 1,000, 950 and 1,000 and the breakout's one 1,000.
        Assert.Matches("data-on-group=\"pullback\" data-open=\"3\">.*?<span data-count-of=\"held-pullback\" data-count=\"3\">3 open trades</span><span data-invested=\"2950\">\\$2,950 invested</span>.*?data-on-group=\"breakout\" data-open=\"1\">.*?<span data-count-of=\"held-breakout\" data-count=\"1\">1 open trade</span><span data-invested=\"1000\">\\$1,000 invested</span>", page.ReplaceLineEndings(" "));

        foreach (var (ticker, shares, cost) in new[] { ("O1", "10", "$1,000"), ("S1", "10", "$1,000"), ("O2", "19", "$950"), ("O3", "25", "$1,000") })
        {
            Assert.Contains($"<td class=\"r num\" data-shares=\"{shares}\">{shares}</td><td class=\"r num\">{cost}</td>", rows[ticker], StringComparison.Ordinal);
        }

        // The pullback's page: the same three open, O1's 10 shares losing 10 each at its stop of 90; C1 and C2 closed; each list a
        // section with its count and what is closed until a click a fold.
        var rule = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/rule/pullback?universe=400"));

        string List(string name) => Regex.Match(rule, $"<(?:section|details) class=\"rule-list\" data-list=\"{name}\".*?(?=<(?:section|details) class=\"rule-list\"|<section class=\"card)", RegexOptions.Singleline).Value;

        Assert.Contains("<h3>Open</h3><em class=\"count\" data-count-of=\"paper-open\" data-count=\"3\" data-count-shown=\"3\">3</em>", List("open"), StringComparison.Ordinal);
        Assert.Matches("<tr data-ticker=\"O1\".*?<td class=\"r num\" data-shares=\"10\">10</td><td class=\"r num\">\\$100</td>", List("open").ReplaceLineEndings(" "));
        Assert.Contains("<h3>Closed</h3><em class=\"count\" data-count-of=\"paper-closed\" data-count=\"2\" data-count-shown=\"2\">2</em>", List("closed"), StringComparison.Ordinal);
        Assert.StartsWith("<section", List("waiting"), StringComparison.Ordinal);

        // Its header states its cash and what it holds, from the walk the tiles' test works by hand: 7,131.20 in cash beside
        // O1's and S1's 1,000 and O2's 950, how many open the counts' tile beside it says. The breakout's: 9,000 in cash beside
        // O3's 1,000.
        Assert.Contains("<div data-tile=\"cash\" data-account-head data-cash=\"7131.20\" data-invested=\"2950.00\" data-open=\"3\"><b>$7,131</b><span>Cash, beside $2,950 invested in its open trades</span></div>", rule, StringComparison.Ordinal);
        Assert.Contains("<div data-tile=\"cash\" data-account-head data-cash=\"9000.00\" data-invested=\"1000.00\" data-open=\"1\"><b>$9,000</b><span>Cash, beside $1,000 invested in its open trades</span></div>", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/rule/breakout?universe=400")), StringComparison.Ordinal);

        foreach (var fold in new[] { "recent", "left", "not-placed" })
        {
            Assert.StartsWith($"<details class=\"rule-list\" data-list=\"{fold}\"><summary>", List(fold), StringComparison.Ordinal);
        }

        Assert.Contains("<summary><b>Picks not placed, and why</b> (", List("not-placed"), StringComparison.Ordinal);
    }

    // From the operator's order of 2026-12-04: Accounts' open trades, a group a rule in the menu's order. The pullback holds seven,
    // each 10 shares at 10 up 10% but the newest down 20%: 100 less 20 and six of 10, $700 invested and $40 made, 5.7%; its sixth
    // and seventh stand behind the press. The drift's account bought none of three picks, two for want of cash and one of a stock
    // it held: in no count, total or return, each reason a line of its own beneath the group opening to its rows, and the one whose
    // plan has ended in none. The breakout holds none. Beside them the chips and the line the script moves, in
    // the app's shell and the read-only copy's alike.
    [Fact]
    public void AccountsGroupsTheOpenTradesByRuleWithTheFirstFiveOfEachShown()
    {
        PaperBoughtView Trade(string family, string ticker, int day, double made, long? shares = 10, string? version = null, string? not = null) =>
            new("list-" + family, family, ticker, null, new DateOnly(2026, 11, day), new DateOnly(2026, 11, day), 10m, 9m, 12m, false, 63, null, new PaperPosition(11m, 11m, 9m, 1, made, 5, "on track"), null, [], null, version) { Shares = shares, NotBought = not };
        PaperAccountView Head(string family) =>
            new("list-" + family, family, PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 11, 16));

        var page = new PaperPageView([Head("drift"), Head("pullback"), Head("breakout")], [], [], [], new PaperNotBought([]), [], null)
        {
            Traded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-pullback"] = [.. Enumerable.Range(1, 7).Select(at => Trade("pullback", "P" + at, at, at == 7 ? -0.2 : 0.1))] },
            NotTaken = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal)
            {
                ["list-drift"] =
                [
                    Trade("drift", "D1", 3, 0.5, null, "Revision 2", PaperAccount.UnderTheCash),
                    Trade("drift", "D2", 4, 0.5, null, "Revision 2", PaperAccount.UnderTheCash),
                    Trade("drift", "D3", 5, 0.5, null, null, PaperAccount.HeldAlready),
                    Trade("drift", "D4", 2, 0.5, null, null, PaperAccount.UnderTheCash) with { Open = null },
                ],
            },
        };
        var html = WebUtility.HtmlDecode(MarkRenderer.OpenNow(page, new PaperLink("600")));
        string Group(string family) => Regex.Match(html, $"<section class=\"on-group\" data-on-group=\"{family}\".*?</section>", RegexOptions.Singleline).Value;

        Assert.Equal(["pullback", "breakout", "drift"], Regex.Matches(html, "data-on-group=\"([a-z]+)\"").Select(match => match.Groups[1].Value));
        Assert.Equal([string.Empty, "pullback", "breakout", "drift"], Regex.Matches(html, "data-on-rule=\"([a-z]*)\"").Select(match => match.Groups[1].Value));
        Assert.Contains("data-count=\"7\" data-count-shown=\"7\">Showing 5 of 7 open trades</p>", html, StringComparison.Ordinal);

        var pullback = Group("pullback");

        Assert.Contains("<span data-count-of=\"held-pullback\" data-count=\"7\">7 open trades</span><span data-invested=\"700\">$700 invested</span>", pullback, StringComparison.Ordinal);
        Assert.Matches("data-result=\"[0-9.]+\"><[^>]+>\\+\\$40</[^>]+> \\(<[^>]+>\\+5\\.7%</[^>]+>\\) so far", pullback);
        Assert.Contains("<a href=\"#/paper/rule/pullback?universe=600\">This rule's page</a>", pullback, StringComparison.Ordinal);
        Assert.Equal(["P7", "P6", "P5", "P4", "P3", "P2 hidden", "P1 hidden"], Regex.Matches(pullback, "<tr class=\"held-now\" data-ticker=\"([A-Z0-9]+)\"[^>]*?( data-on-more hidden)?>").Select(match => match.Groups[1].Value + (match.Groups[2].Success ? " hidden" : string.Empty)));
        Assert.Contains("data-on-all aria-expanded=\"false\" data-all=\"Show all 7\" data-few=\"Show the newest 5\">Show all 7</button>", pullback, StringComparison.Ordinal);

        Assert.Contains("<span class=\"on-none\" data-count-of=\"held-breakout\" data-count=\"0\">No open trades</span><a href=", Group("breakout"), StringComparison.Ordinal);
        Assert.DoesNotContain("<table", Group("breakout"), StringComparison.Ordinal);

        var drift = Group("drift");

        Assert.Contains("data-open=\"0\"", drift, StringComparison.Ordinal);
        Assert.Contains("<span class=\"on-none\" data-count-of=\"held-drift\" data-count=\"0\">No open trades</span>", drift, StringComparison.Ordinal);
        Assert.DoesNotContain("data-result", drift, StringComparison.Ordinal);
        Assert.DoesNotContain("held-now", drift, StringComparison.Ordinal);
        Assert.DoesNotContain("data-on-all", drift, StringComparison.Ordinal);
        Assert.DoesNotContain("%", drift, StringComparison.Ordinal);
        Assert.DoesNotContain("$0", drift, StringComparison.Ordinal);

        (string Says, string[] Stocks)[] lines =
        [
            .. Regex.Matches(drift, "<details class=\"on-untaken\" data-untaken=\"[0-9]+\"><summary data-count-of=\"([a-z0-9-]+)\" data-count=\"([0-9]+)\" data-count-shown=\"\\2\">([^<]+)</summary>(.*?)</details>", RegexOptions.Singleline)
                .Select(match => (match.Groups[3].Value, Regex.Matches(match.Groups[4].Value, "<tr class=\"not-taken\" data-ticker=\"([A-Z0-9]+)\"[^>]*data-row-of=\"" + match.Groups[1].Value + "\">").Select(row => row.Groups[1].Value).ToArray())),
        ];

        Assert.Equal(["2 picks it had no cash to buy", "1 pick of a stock it held already"], lines.Select(line => line.Says));
        Assert.Equal(["D2", "D1"], lines[0].Stocks);
        Assert.Equal(["D3"], lines[1].Stocks);
        Assert.Contains("<span class=\"row-note\">revision 2</span>", drift, StringComparison.Ordinal);

        foreach (var shell in new[] { new SinglePageApp().Shell("EquityBrief"), EquityBrief.Web.Cloudflare.SiteCopy.Shell(new DateOnly(2026, 12, 3), new Dictionary<string, string>(StringComparer.Ordinal)) })
        {
            Assert.Contains("screen.addEventListener('click', openNow);", shell, StringComparison.Ordinal);
            Assert.Contains("group.hidden = rule !== '' && group.getAttribute('data-on-group') !== rule;", shell, StringComparison.Ordinal);
            Assert.Contains("row.hidden = !open;", shell, StringComparison.Ordinal);
        }
    }

    // Each earlier revision's trades as that revision's own account took them, worked by hand on 100,000 dollars at 1% a trade and a
    // tenth of the account in one stock. Revision 1's book bought TGT at 100 for its share of one part in 22, 45 shares; revision
    // 2's account bought eleven trades at 100 over a stop at 99.9, each wanting 10,000 shares and capped at a tenth, until its cash
    // was gone, and the eleventh says so. Neither revision's trades touch the other's cash, nor the running revision's.
    [Fact]
    public void AnEarlierRevisionsTradesStateTheSharesItsOwnAccountBought()
    {
        var days = Enumerable.Range(2, 20).Select(day => new DateOnly(2026, 11, day)).ToArray();
        PaperTrade Capped(int at) => new("T" + at.ToString("00", System.Globalization.CultureInfo.InvariantCulture), days[at], 100m, 99.9m, null, null, null, 1, Listed: days[at].AddDays(-1));
        var target = new PaperTrade("TGT", days[3], 100m, null, null, null, null, 1, BookHoldings: 22, Listed: days[2]);
        var running = new PaperTrade("RUN", days[15], 100m, 90m, null, null, null, 1, Listed: days[14]);
        var account = new PaperAccountSource("list-improving", "improving", PaperAccountView.Live, "Live", "words", null, true, [(running, null)], days[14])
        {
            Earlier = [(target, null, "Revision 1"), .. Enumerable.Range(1, 11).Select(at => (Capped(at), (double?)null, "Revision 2"))],
        };

        var taken = PaperBooks.EarlierTaken(account, AccountSettings.Example, days, days[^1], (_, _) => 100m);

        Assert.Equal(12, taken.Count);
        Assert.Equal((45L, null), (taken[("TGT", days[2])].Shares, taken[("TGT", days[2])].Skipped));
        Assert.Equal(Enumerable.Repeat((100L, (string?)null), 10), Enumerable.Range(1, 10).Select(at => taken[(Capped(at).Ticker, Capped(at).ListedOn)]).Select(one => (one.Shares, one.Skipped)));
        Assert.Equal((0L, PaperAccount.UnderTheCash), (taken[("T11", days[10])].Shares, taken[("T11", days[10])].Skipped));
        Assert.False(taken.ContainsKey(("RUN", days[14])));
        Assert.Empty(PaperBooks.EarlierTaken(account, null, days, days[^1], (_, _) => 100m));
    }

    // A card counts every trade its rule holds whatever revision bought it, those an earlier one bought named by it.
    [Fact]
    public void ARulesCardCountsATradeBoughtUnderAnEarlierRevision()
    {
        static PaperBoughtView Trade(string ticker, string? version) =>
            new("a", "improving", ticker, null, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 23), 10m, null, null, false, null, null, new PaperPosition(11m, 11m, null, null, 0.1, 5, "still qualifies"), null, [], null, version);

        Assert.Equal("0 open", MarkRenderer.TileHeldWords([]));
        Assert.Equal("2 open", MarkRenderer.TileHeldWords([Trade("A", null), Trade("B", null)]));
        Assert.Equal("3 open (2 bought under revision 2)", MarkRenderer.TileHeldWords([Trade("A", null), Trade("B", "Revision 2"), Trade("C", "Revision 2")]));
        Assert.Equal("3 open (1 bought under revision 3, 1 bought under revision 2)", MarkRenderer.TileHeldWords([Trade("A", null), Trade("B", "Revision 2"), Trade("C", "Revision 3")]));
        Assert.Equal("3 open (1 bought under revision 1, 1 bought before its first registration)", MarkRenderer.TileHeldWords([Trade("A", null), Trade("B", EquityBrief.Core.Paper.PaperBooks.BeforeRegistration), Trade("C", "Revision 1")]));
    }

    // The pages over a constructed rule of two revisions, its running one holding twelve trades and having closed twelve and its
    // earlier one holding one, beside a rule that has bought nothing: Accounts' cards and its table of every trade open now; one
    // list's page turned and the other lists at their first; and the earlier revision on a page of its own.
    [Fact]
    public void AccountsAndARulesPageDrawWhatEachRevisionHoldsAndTurnOneListAtATime()
    {
        var night = new DateOnly(2026, 12, 2);
        PaperBoughtView Trade(int at, bool open, string? version = null) =>
            new("list-improving", "improving", (open ? "O" : "C") + at.ToString("00", System.Globalization.CultureInfo.InvariantCulture), null, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 23), 10m, 9m, 12m, false, 63,
                open ? null : new DateOnly(2026, 12, 1),
                open ? new PaperPosition(11m, 11m, 9m, 1, 0.1, 5, "on track") : null,
                open ? null : new PaperEnded(12m, 2, 0.2, "took profit", 5, null), [], null, version) { Shares = 10 };
        PaperAccountView Head(string family, params RevisionView[] revisions) =>
            new("list-" + family, family, PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, revisions[^1].From) { Revisions = revisions };

        var improving = Head("improving", new RevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 13), null), new RevisionView(2, new DateOnly(2026, 11, 16), null, "Its stop sits two typical moves under"));
        var drift = Head("drift", new RevisionView(1, new DateOnly(2026, 12, 1), null, null));
        var page = new PaperPageView([improving, drift], [], [], [], new PaperNotBought([]), [], null)
        {
            Traded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-improving"] = [.. Enumerable.Range(1, 12).Select(at => Trade(at, true)), .. Enumerable.Range(1, 12).Select(at => Trade(at, false))] },
            EarlierTraded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-improving"] = [Trade(99, true, "Revision 1")] },
            MarketNights = new Dictionary<string, IReadOnlyList<(DateOnly Night, bool LetBuy)>>(StringComparer.Ordinal) { ["drift"] = [(new DateOnly(2026, 11, 30), true), (new DateOnly(2026, 12, 1), false), (new DateOnly(2026, 12, 2), true)] },
        };
        string Drawn(string part, PaperLink link) =>
            WebUtility.HtmlDecode(new SinglePageApp().PaperRegion(new MarkRenderer(), EquityBrief.Web.App.Universes.Large, night, page, link, "improving", "improving", (100_000m, 1m, 10m), 10m, part: part));

        var accounts = Drawn(SinglePageApp.AccountsPartName, new PaperLink("500"));

        Assert.Contains("<span class=\"tile-held\">13 open (1 bought under revision 1) · 12 closed</span>", CountMarks.Off(accounts), StringComparison.Ordinal);
        Assert.Contains("<span class=\"tile-quiet\" data-quiet>No pick since 1 Dec: its market check let it buy on 1 of 2 nights, and no stock met the rest of its rule.</span>", accounts, StringComparison.Ordinal);
        Assert.Equal(13, Regex.Matches(accounts, "<tr class=\"held-now\" ").Count);
        Assert.Contains("<tr class=\"held-now\" data-ticker=\"O99\"", accounts, StringComparison.Ordinal);

        // The closed list at its second page and the open list at its first.
        var rule = Drawn(SinglePageApp.RulePartName, new PaperLink("500", Rule: "improving") { Tab = MarkRenderer.ClosedTab, Page = 2 });
        string List(string name) => Regex.Match(rule, $"<section class=\"rule-list\" data-list=\"{name}\".*?</section>", RegexOptions.Singleline).Value;

        Assert.Contains("Showing 11 to 12 of 12", List(MarkRenderer.ClosedTab), StringComparison.Ordinal);
        Assert.Contains("Showing 1 to 10 of 12", List(MarkRenderer.OpenTab), StringComparison.Ordinal);
        Assert.DoesNotContain("O99", rule, StringComparison.Ordinal);

        // On the operator's audit of 2026-12-06 each count names what it covers: Accounts its 13 with the one revision 1 bought,
        // at 10 shares of $10 each, and the rule's page its 12 under revision 2 with that one still open beside them.
        Assert.Contains("13 open trades</span><span data-earlier>1 bought under revision 1</span><span data-invested=\"1300\">$1,300 invested</span>", CountMarks.Off(accounts), StringComparison.Ordinal);
        Assert.Contains("12 open under revision 2 · ", CountMarks.Off(rule), StringComparison.Ordinal);
        Assert.Contains("<span data-earlier-open=\"1\">1 bought under revision 1, still open beside them, $100 invested</span>", rule, StringComparison.Ordinal);

        // The earlier revision on its own page: its one trade and none of the running revision's.
        var earlier = Drawn(SinglePageApp.RulePartName, new PaperLink("500", Rule: "improving") { Pick = "revision-1" });

        Assert.Contains("No longer running", earlier, StringComparison.Ordinal);
        Assert.Contains("data-ticker=\"O99\"", earlier, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ticker=\"O01\"", earlier, StringComparison.Ordinal);
    }

    // Why a quiet rule is quiet: the nights since its revision started on which a check of the market let it buy, read off the
    // stored nights, a night no row of the family reads the market on left out, and nothing said of a rule holding anything.
    [Fact]
    public async Task AQuietRuleSaysHowManyNightsItsMarketCheckLetItBuy()
    {
        using var store = await PaperIndexStore();

        void Night(string night, string rule, string? gates) =>
            store.Execute($"INSERT OR REPLACE INTO rule_night (index_code, session_date, family, rule, evaluated, listed, gates, stretch, mark, flagged, completed, sessions, source) VALUES ('MID', '{night}', 'drift', '{rule}', 1, 0, {(gates is null ? "NULL" : "'" + gates + "'")}, NULL, NULL, 0, 0, 0, 'night');");

        store.Execute("DELETE FROM rule_night WHERE index_code = 'MID' AND family = 'drift';");
        Night("2026-09-28", "a", RuleRows.GatesJson([("market", 400), ("report", 3)]));
        Night("2026-09-29", "a", RuleRows.GatesJson([("market", 0), ("report", 0)]));
        Night("2026-09-30", "a", RuleRows.GatesJson([("market", 0), ("report", 0)]));
        Night("2026-09-30", "b", RuleRows.GatesJson([("market", 398), ("report", 1)]));
        Night("2026-10-01", "a", RuleRows.GatesJson([("report", 2)]));
        Night("2026-10-02", "a", null);

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 10, 3, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var nights = (await read.MarketNightsAsync("MID", new DateOnly(2026, 9, 28), new DateOnly(2026, 10, 2)))["drift"];

        Assert.Equal([(new DateOnly(2026, 9, 28), true), (new DateOnly(2026, 9, 29), false), (new DateOnly(2026, 9, 30), true)], nights);

        var head = new PaperAccountView("list-drift", "drift", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 9, 29));

        Assert.Equal("No pick since 29 Sep: its market check let it buy on 1 of 2 nights, and no stock met the rest of its rule.", MarkRenderer.QuietWords(head, 0, 0, 0, nights));
        Assert.Null(MarkRenderer.QuietWords(head, 1, 0, 0, nights));
        Assert.Null(MarkRenderer.QuietWords(head, 0, 1, 0, nights));
        Assert.Null(MarkRenderer.QuietWords(head, 0, 0, 1, nights));
        Assert.Null(MarkRenderer.QuietWords(head, 0, 0, 0, null));
        Assert.Null(MarkRenderer.QuietWords(head with { Since = new DateOnly(2026, 10, 2) }, 0, 0, 0, nights));
    }

    // The chart marks each day a rule's running revision started after its first session with a dotted line naming the rule, and
    // none at the first session itself.
    [Fact]
    public void TheChartMarksEachDayARevisionStartedAfterItsFirstDay()
    {
        var early = ChartAccount("heavyweight", PaperAccountView.Live, new DateOnly(2026, 10, 1), 0.0, 0.01, 0.02, 0.01) with { Revisions = [new RevisionView(1, new DateOnly(2026, 10, 1), null, null)] };
        var late = ChartAccount("breakout", PaperAccountView.Live, new DateOnly(2026, 11, 2), 0.0, -0.01) with { Revisions = [new RevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 30), null), new RevisionView(2, new DateOnly(2026, 11, 2), null, "changed")] };
        var chart = WebUtility.HtmlDecode(new MarkRenderer().PaperChart([early, late], null, null, new PaperLink("500")));
        var mark = Assert.Single(Regex.Matches(chart, "<line class=\"paper-began\" data-revision-from=\"([^\"]+)\".*?<title>(.*?)</title></line>"));

        Assert.Equal(("2026-11-02", "Breakout, revision 2 from 2 Nov"), (mark.Groups[1].Value, mark.Groups[2].Value));
    }

    // A count's mark reads as the words around it: every rule that draws the spans inside a tile as lines of their own, or smaller
    // than the figure they stand in, leaves the marks inline at the size and colour of their line.
    [Fact]
    public void ACountsMarkInsideATileIsDrawnAsTheWordsAroundIt()
    {
        var blocks = Regex.Matches(Stylesheet.Css, "^(?<tile>\\.[a-z-]*tiles(?: \\.tile| a)?) span\\{display:block", RegexOptions.Multiline).Select(match => match.Groups["tile"].Value).Order(StringComparer.Ordinal).ToArray();
        var marks = Assert.Single(Regex.Matches(Stylesheet.Css, "^(?<tiles>\\S.*) :is\\(span,b\\) \\[data-count-of\\]\\{display:inline;font-size:inherit;color:inherit\\}", RegexOptions.Multiline)).Groups["tiles"].Value;

        Assert.Equal([".idx-tiles", ".judge-tiles .tile", ".setup-tiles a"], blocks);
        Assert.Equal(blocks, marks.Split(" :is(span,b) [data-count-of],").Order(StringComparer.Ordinal));
        Assert.Contains("\n.tiles div>span{font-size:13px;", Stylesheet.Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".tiles span{font-size", Stylesheet.Css, StringComparison.Ordinal);
    }

    // The AI accounts' cards, each opening its own trades on its own page on the index.
    [Fact]
    public void EachAiAccountsCardOpensItsOwnTrades()
    {
        var cards = CountMarks.Off(MarkRenderer.PickerCards([new PickerCardView("record", "The AI stock picker", 0.012, 0.004, 6, false), new PickerCardView("partner", "The trained partner", null, null, 0, true)], "400"));

        Assert.Contains("data-account=\"record\" data-open=\"6\" data-return=\"0.012\" href=\"#/picker/trades?universe=400&amp;account=record\"><span class=\"picker-name\">The AI stock picker</span><b><span class=\"gain\">+1.2%</span></b><span>6 open</span><span class=\"tile-open\">Its trades</span></a>", cards, StringComparison.Ordinal);
        Assert.Contains("<span class=\"picker-name\">The trained partner</span><b>no return yet</b><span>paper only · 0 open</span>", cards, StringComparison.Ordinal);
        Assert.Empty(MarkRenderer.PickerCards([], "400"));
    }
}
