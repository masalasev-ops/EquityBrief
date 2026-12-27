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
        ("data-statement-summary", "accounts"),
        ("data-card=\"open-outlook\"", "accounts"),
        ("data-card=\"coming-up\"", "accounts"),
        ("data-card=\"paper-statement\"", "accounts"),
        ("data-card=\"closed-every\"", "closed"),
        ("data-card=\"closed-together\"", "closed"),
        ("data-card=\"closed-own\"", "closed"),
        ("class=\"guide paper-guide\"", "accounts"),
        ("data-card=\"paper-revision\"", "rule/breakout"),
        ("data-card=\"paper-scorecard\"", "rule/breakout"),
        ("data-card=\"paper-variants\"", "rule/breakout"),
        ("data-card=\"paper-history\"", "rule/breakout"),
        ("data-card=\"paper-sums-account\"", "rule/breakout"),
        ("data-card=\"paper-sums-years\"", "rule/breakout"),
        ("data-card=\"paper-sums-sources\"", "rule/breakout"),
        ("data-card=\"paper-yours\"", "mine"),
    ];

    [Fact]
    public async Task EverySectionOfTheOnePageStandsOnOneOfTheFourAndOnNoOther()
    {
        using var store = await PaperVariantsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var pages = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var part in new[] { "orders", "accounts", "closed", "rule/breakout", "mine" })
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
        Assert.Contains("<span class=\"m-screen\">Rules · Breakout: S&P 500", pages["rule/breakout"], StringComparison.Ordinal);
        Assert.Contains("<span class=\"m-screen\">Your trades: S&P 500", pages["mine"], StringComparison.Ordinal);

        foreach (var (name, html) in pages)
        {
            Assert.Contains($"<span class=\"page-index\" data-page-index=\"500\" data-index-route=\"#/paper/{name}\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<select data-merge-key", html, StringComparison.Ordinal);
            Assert.DoesNotContain("data-oc-index", html, StringComparison.Ordinal);
        }

        // The menu names the four, each opening its own.
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains("data-group=\"paper\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Paper trading</button><div class=\"m-drop\"><a href=\"#/paper/orders\" data-view=\"paper-orders\">Orders</a><a href=\"#/paper/changed\" data-view=\"paper-changed\">What changed since yesterday</a><a href=\"#/paper/accounts\" data-view=\"paper-accounts\">Accounts</a><a href=\"#/paper/closed\" data-view=\"paper-closed\">Closed trades</a><a href=\"#/paper/rule/pullback\" data-view=\"paper-rule\">Rules</a><a href=\"#/paper/worth\" data-view=\"paper-worth\">Is each strategy worth running?</a><a href=\"#/paper/mine\" data-view=\"paper-mine\">Your trades</a><a href=\"#/paper/accounts?at=account-size\" data-view=\"paper-size\">Account size and risk</a></div>", shell, StringComparison.Ordinal);
    }

    // Each address the one page answered opens the page that holds what it named, in the shell's script and in the
    // map the sweep and the read-only copy read.
    [Theory]
    [InlineData("#/paper", "#/paper/orders", "/screens/paper/orders")]
    [InlineData("#/paper?universe=400", "#/paper/orders?universe=400", "/screens/paper/orders?universe=400")]
    [InlineData("#/account", "#/paper/accounts", "/screens/paper/accounts")]
    [InlineData("#/paper?universe=600&span=30", "#/paper/accounts?universe=600&span=30", "/screens/paper/accounts?universe=600&span=30")]
    [InlineData("#/paper?universe=400&bought=closed&show=drift", "#/paper/closed?universe=400&show=drift", "/screens/paper/closed?universe=400&show=drift")]
    [InlineData("#/paper/accounts?universe=400&bought=closed", "#/paper/closed?universe=400", "/screens/paper/closed?universe=400")]
    [InlineData("#/paper/accounts?universe=400&span=30", "#/paper/accounts?universe=400&span=30", "/screens/paper/accounts?universe=400&span=30")]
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

        Assert.Contains("} else if (path === '#/paper' || path === '#/account' || path === '#/picks' || path === '#/paper/accounts') {", shell, StringComparison.Ordinal);
        Assert.Contains("[path, query] = paperMoved(path, query);", shell, StringComparison.Ordinal);
        Assert.Contains("if (path === '#/account') { return ['#/paper/accounts', held.toString()]; }", shell, StringComparison.Ordinal);
        Assert.Contains("[\"rule\",\"show-rule\",\"tab\",\"page\",\"unfold\",\"vtab\",\"vpage\",\"variants\"].some(key => held.has(key))", shell, StringComparison.Ordinal);
        Assert.Contains("[\"family\",\"span\"].some(key => held.has(key)) ? '#/paper/accounts' : '#/paper/orders'", shell, StringComparison.Ordinal);
        Assert.Contains("return ['#/paper/rule/' + (named || varied || 'pullback') + (drawn ? '/' + encodeURIComponent(drawn) : ''), held.toString()];", shell, StringComparison.Ordinal);
        Assert.Contains("path === '#/paper/orders' || path === '#/paper/accounts' || path === '#/paper/closed' || path === '#/paper/mine' || path.startsWith('#/paper/rule/')", shell, StringComparison.Ordinal);
        Assert.Contains("const paper = await fetch('/screens/' + part + (asked ? '?' + asked : ''));", shell, StringComparison.Ordinal);
        Assert.Contains("const asked = path === '#/paper/accounts' ? query.split('&').filter((pair) => pair && !pair.startsWith('trade=')).join('&') : query;", shell, StringComparison.Ordinal);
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
        var rows = Regex.Matches(page, "<tr class=\"st-trade\" data-on-group=\"[a-z]+\" data-ticker=\"([A-Z0-9]+)\" data-family=\"([a-z]+)\".*?</tr>", RegexOptions.Singleline)
            .Where(match => match.Value.Contains("data-row-of=\"statement-open ", StringComparison.Ordinal))
            .ToDictionary(match => match.Groups[1].Value, match => match.Value, StringComparer.Ordinal);

        Assert.Equal(["O1", "O2", "O3", "S1"], rows.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("data-count=\"4\" data-count-shown=\"4\">Showing 4 of 4 open trades</p>", page, StringComparison.Ordinal);

        // A group a statement row in the menu's order, the pullback's three costing 1,000, 950 and 1,000 and the breakout's one
        // 1,000, each subtotal its row's figures in the summary, and every row adding up.
        Assert.Matches("data-subtotal-of=\"Bounce in an uptrend, [^\"]+\"><td colspan=\"3\">Bounce in an uptrend, <span[^>]*data-count=\"3\" data-count-same>3 open</span></td><td class=\"r num\" data-cost=\"2950.00\">\\$2,950</td>.*?data-subtotal-of=\"Breakout, [^\"]+\"><td colspan=\"3\">Breakout, <span[^>]*data-count=\"1\" data-count-same>1 open</span></td><td class=\"r num\" data-cost=\"1000.00\">\\$1,000</td>", page.ReplaceLineEndings(" "));
        Assert.DoesNotContain("data-adds=\"no\"", page, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.NotAddingUp(page));

        foreach (var (ticker, shares, cost) in new[] { ("O1", "10", "$1,000"), ("S1", "10", "$1,000"), ("O2", "19", "$950"), ("O3", "25", "$1,000") })
        {
            Assert.Contains($"<td class=\"r num\" data-shares=\"{shares}\" data-fact=\"shares\">{shares}</td><td class=\"r num\" data-cost=\"", rows[ticker], StringComparison.Ordinal);
            Assert.Contains($"\" data-fact=\"cost\">{cost}</td>", rows[ticker], StringComparison.Ordinal);
        }

        // The pullback's page: the same three open, O1's 10 shares losing 10 each at its stop of 90; C1 and C2 closed; each list a
        // section with its count and what is closed until a click a fold.
        var rule = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/rule/pullback?universe=400"));

        string List(string name) => Regex.Match(rule, $"<(?:section|details) class=\"rule-list\" data-list=\"{name}\".*?(?=<(?:section|details) class=\"rule-list\"|<section class=\"card)", RegexOptions.Singleline).Value;

        Assert.Contains("<h3>Open</h3><em class=\"count\" data-count-of=\"paper-open\" data-count=\"3\" data-count-shown=\"3\">3</em>", List("open"), StringComparison.Ordinal);
        Assert.Matches("<tr data-ticker=\"O1\".*?<td class=\"r num\" data-shares=\"10\" data-fact=\"shares\">10</td><td class=\"r num\">\\$100</td>", List("open").ReplaceLineEndings(" "));
        Assert.Contains("<h3>Closed</h3><em class=\"count\" data-count-of=\"paper-closed\" data-count=\"2\" data-count-shown=\"2\">2</em>", List("closed"), StringComparison.Ordinal);
        Assert.StartsWith("<section", List("waiting"), StringComparison.Ordinal);

        // Its header states its cash and what it holds, from the walk the tiles' test works by hand: 7,131.20 in cash beside
        // O1's and S1's 1,000 and O2's 950, how many open the counts' tile beside it says. The breakout's: 9,000 in cash beside
        // O3's 1,000.
        Assert.Contains("<div data-tile=\"cash\" data-account-head data-cash=\"7131.20\" data-invested=\"2950.00\" data-open=\"3\"><b><span data-same=\"MID pullback cash\">$7,131</span></b><span>Cash, beside $2,950 invested in its open trades</span></div>", rule, StringComparison.Ordinal);
        Assert.Contains("<div data-tile=\"cash\" data-account-head data-cash=\"9000.00\" data-invested=\"1000.00\" data-open=\"1\"><b><span data-same=\"MID breakout cash\">$9,000</span></b><span>Cash, beside $1,000 invested in its open trades</span></div>", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/rule/breakout?universe=400")), StringComparison.Ordinal);

        foreach (var fold in new[] { "recent", "left", "not-placed" })
        {
            Assert.StartsWith($"<details class=\"rule-list\" data-list=\"{fold}\"><summary>", List(fold), StringComparison.Ordinal);
        }

        Assert.Contains("<summary><b>Picks not placed, and why</b> (", List("not-placed"), StringComparison.Ordinal);
    }

    // Accounts' open trades, a group a statement row in the menu's order. The pullback
    // holds seven, each 10 shares bought at 10, six now at 11 and the newest at 8: $700 cost, $740 worth, $40 made; every row shown.
    // The drift's account bought none of three picks, two for want of cash and one of a stock it held: in no count, total or
    // return, each reason a line of its own beneath the statement opening to its rows, and the one whose plan has ended in none.
    // The breakout holds none. Beside them the chips and the line the script moves, in the app's shell and the read-only copy's
    // alike.
    [Fact]
    public void AccountsGroupsTheOpenTradesByRuleAndShowsEveryRow()
    {
        PaperBoughtView Trade(string family, string ticker, int day, double made, long? shares = 10, string? version = null, string? not = null) =>
            new("list-" + family, family, ticker, null, new DateOnly(2026, 11, day), new DateOnly(2026, 11, day), 10m, 9m, 12m, false, 63, null, new PaperPosition(11m, 11m, 9m, 1, made, 5, "on track"), null, [], null, version) { Shares = shares, NotBought = not };
        PaperAccountView Head(string family) =>
            new("list-" + family, family, PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 11, 16));
        var last = new DateOnly(2026, 11, 30);
        var bought = Enumerable.Range(1, 7).Select(at => (Taken: new PaperTaken(new PaperTrade("P" + at, new DateOnly(2026, 11, at), 10m, 9m, null, null, null, 1), 10, null), Now: at == 7 ? 8m : 11m)).ToArray();
        var walk = new PaperWalk([(last, 10_040m)], [.. bought.Select(one => one.Taken)], 7, 0, 0, null, null, null, null, null, []) { Cash = 9_300m };
        var none = new PaperWalk([(last, 10_000m)], [], 0, 0, 0, null, null, null, null, null, []) { Cash = 10_000m };
        decimal? Close(string ticker, DateOnly day) => day == last ? bought.First(one => one.Taken.Trade.Ticker == ticker).Now : 10m;

        var page = new PaperPageView([Head("drift"), Head("pullback"), Head("breakout")], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement =
            [
                new PaperStatementRow("pullback", "list-pullback", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(walk, 10_000m, Close)),
                new PaperStatementRow("breakout", "list-breakout", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(none, 10_000m, Close)),
                new PaperStatementRow("drift", "list-drift", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(none, 10_000m, Close)),
            ],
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
        var html = WebUtility.HtmlDecode(MarkRenderer.StatementOpen(page));
        var summary = WebUtility.HtmlDecode(MarkRenderer.StatementSummary(page, new PaperLink("600")));

        // Only the pullback holds a trade, so it alone has a group; the chips name it beside every rule.
        Assert.Equal(["pullback"], Regex.Matches(html, "<tr class=\"st-group\" data-on-group=\"([a-z]+)\"").Select(match => match.Groups[1].Value));
        Assert.Equal([string.Empty, "pullback"], Regex.Matches(html, "data-on-rule=\"([a-z]*)\"").Select(match => match.Groups[1].Value));
        Assert.Contains("data-count=\"7\" data-count-shown=\"7\">Showing 7 of 7 open trades</p>", html, StringComparison.Ordinal);
        Assert.Equal(["P7", "P6", "P5", "P4", "P3", "P2", "P1"], Regex.Matches(html, "<tr class=\"st-trade\" data-on-group=\"pullback\" data-ticker=\"([A-Z0-9]+)\"").Select(match => match.Groups[1].Value));
        Assert.DoesNotContain(" hidden", html, StringComparison.Ordinal);
        Assert.Contains("<tr class=\"st-sub\" data-on-group=\"pullback\" data-subtotal-of=\"Bounce in an uptrend, revision 1\"><td colspan=\"3\">Bounce in an uptrend, <span data-count-of=\"statement-open-list-pullback\" data-count=\"7\" data-count-same>7 open</span></td><td class=\"r num\" data-cost=\"700.00\">$700</td><td></td><td class=\"r num\" data-in-open=\"740.00\">$740</td><td class=\"r num\" data-open-result=\"40.00\">", html, StringComparison.Ordinal);

        // The summary: the pullback's 10,000 less 700 in cash and 740 in its trades, 10,040 in all; the breakout and the drift
        // untouched, saying no trade yet and why the drift is quiet where its nights are read; and the running revisions together
        // 30,040, with no replaced revisions' line where no revision is replaced.
        Assert.Contains("<tr data-statement=\"Bounce in an uptrend, revision 1\" data-adds=\"yes\" data-family=\"pullback\" data-standing=", summary, StringComparison.Ordinal);
        Assert.Matches("data-statement=\"Bounce in an uptrend, revision 1\".*?data-started=\"10000.00\".*?data-closed-result=\"0.00\".*?data-open-result=\"40.00\".*?data-now=\"10040.00\".*?data-cash=\"9300.00\".*?data-in-open=\"740.00\"", summary);
        Assert.Contains("<span class=\"row-note\">revision 1, since <span data-same=\"SML drift since\">16 Nov</span> · <span data-same=\"SML drift trades\">no trades yet</span>", summary, StringComparison.Ordinal);
        Assert.Matches("<tr data-statement=\"The running revisions together\" data-adds=\"yes\" data-total>.*?data-started=\"30000.00\".*?data-now=\"30040.00\".*?data-cash=\"29300.00\".*?data-in-open=\"740.00\"", summary);
        Assert.DoesNotContain("data-total-replaced", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("data-adds=\"no\"", summary, StringComparison.Ordinal);

        var drift = WebUtility.HtmlDecode(MarkRenderer.StatementUntaken(page));

        Assert.DoesNotContain("data-result", drift, StringComparison.Ordinal);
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
            Assert.Contains("part.hidden = rule !== '' && part.getAttribute('data-on-group') !== rule;", shell, StringComparison.Ordinal);
            Assert.Contains("const rows = [...box.querySelectorAll('tr.st-trade')];", shell, StringComparison.Ordinal);
        }
    }

    // A statement that does not add up, planted: the pullback's walk says it holds 10,050 where its cash of 9,300 and its trades'
    // 740 come to 10,040, and so do 10,000 started with and 40 made. Its row is marked red, says both misses in figures, the
    // every-rule row beneath it misses too, and the sweep names each as a finding on the page.
    // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
    [Fact]
    public async Task AStatementRowThatDoesNotAddUpIsMarkedRedAndFailsTheSweep()
    {
        var last = new DateOnly(2026, 11, 30);
        var bought = Enumerable.Range(1, 7).Select(at => (Taken: new PaperTaken(new PaperTrade("P" + at, new DateOnly(2026, 11, at), 10m, 9m, null, null, null, 1), 10, null), Now: at == 7 ? 8m : 11m)).ToArray();
        decimal? Close(string ticker, DateOnly day) => day == last ? bought.First(one => one.Taken.Trade.Ticker == ticker).Now : 10m;
        PaperStatementRow Row(decimal now) =>
            new("pullback", "list-pullback", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(new PaperWalk([(last, now)], [.. bought.Select(one => one.Taken)], 7, 0, 0, null, null, null, null, null, []) { Cash = 9_300m }, 10_000m, Close));
        PaperPageView Page(decimal now) => new([], [], [], [], new PaperNotBought([]), [], null) { Statement = [Row(now)] };

        Assert.True(Row(10_040m).Statement.AddsUp);
        Assert.Empty(SiteSweep.NotAddingUp(MarkRenderer.StatementSummary(Page(10_040m), new PaperLink("500"))));

        var planted = MarkRenderer.StatementSummary(Page(10_050m), new PaperLink("500"));

        Assert.False(Row(10_050m).Statement.AddsUp);
        Assert.Contains("<tr data-statement=\"Bounce in an uptrend, revision 1\" data-adds=\"no\" data-family=\"pullback\" class=\"adds-no\">", planted, StringComparison.Ordinal);
        Assert.Equal(
            [
                "its statement row \"Bounce in an uptrend, revision 1\": Does not add up: started with plus its results comes to $10,040.00, not $10,050.00; cash plus its open trades comes to $10,040.00, not $10,050.00.",
                "its statement row \"The running revisions together\": Does not add up: started with plus its results comes to $10,040.00, not $10,050.00; cash plus its open trades comes to $10,040.00, not $10,050.00.",
            ],
            SiteSweep.NotAddingUp(planted));

        var (found, _) = await SiteSweep.CheckAsync(new SiteSweep.Drawn("/screens/paper/accounts", "S&P 500", string.Empty, 200, planted, TimeSpan.FromSeconds(1), false), new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), _ => Task.FromResult<EquityBrief.Core.Paper.OrderStatusBook?>(null));

        Assert.Equal(2, found.Count(finding => finding.Kind == EquityBrief.Core.Paper.SiteSweepResult.Money));
    }

    // Two running revisions, the pullback's 10,000 now 10,040 and the breakout's 10,000 untouched, and the pullback's replaced
    // revision 6 holding one trade of 10 shares bought at 10 and now 12 with 9,900 in cash: the running revisions together start
    // with 20,000 and hold 20,040, the replaced revisions' accounts together 10,000 and 10,020 on a line of their own beneath, each
    // adding up; and the replaced line planted to hold 10,030 is marked and named by the sweep while the running total is not.
    // see: Accounts totals the running revisions' accounts and the replaced revisions' accounts on two rows, each adding up
    [Fact]
    public void AccountsTotalsTheRunningRevisionsAndTheReplacedOnTwoRowsEachAddingUp()
    {
        var last = new DateOnly(2026, 11, 30);
        var bought = Enumerable.Range(1, 7).Select(at => (Taken: new PaperTaken(new PaperTrade("P" + at, new DateOnly(2026, 11, at), 10m, 9m, null, null, null, 1), 10, null), Now: at == 7 ? 8m : 11m)).ToArray();
        var kept = new PaperTaken(new PaperTrade("R1", new DateOnly(2026, 11, 2), 10m, 9m, null, null, null, 1), 10, null);
        decimal? Close(string ticker, DateOnly day) => day != last ? 10m : ticker == "R1" ? 12m : bought.First(one => one.Taken.Trade.Ticker == ticker).Now;
        var walk = new PaperWalk([(last, 10_040m)], [.. bought.Select(one => one.Taken)], 7, 0, 0, null, null, null, null, null, []) { Cash = 9_300m };
        var none = new PaperWalk([(last, 10_000m)], [], 0, 0, 0, null, null, null, null, null, []) { Cash = 10_000m };
        PaperWalk Replaced(decimal now) => new([(last, now)], [kept], 1, 0, 0, null, null, null, null, null, []) { Cash = 9_900m };
        PaperPageView Page(decimal replacedNow) => new([], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement =
            [
                new PaperStatementRow("pullback", "list-pullback", "revision 7", false, EquityBrief.Core.Paper.PaperStatement.Of(walk, 10_000m, Close)),
                new PaperStatementRow("pullback", "list-pullback", "revision 6, its own account", true, EquityBrief.Core.Paper.PaperStatement.Of(Replaced(replacedNow), 10_000m, Close)),
                new PaperStatementRow("breakout", "list-breakout", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(none, 10_000m, Close)),
            ],
        };

        var summary = WebUtility.HtmlDecode(MarkRenderer.StatementSummary(Page(10_020m), new PaperLink("500")));
        var running = summary.IndexOf("data-statement=\"The running revisions together\"", StringComparison.Ordinal);
        var replaced = summary.IndexOf("data-statement=\"The replaced revisions' accounts together\"", StringComparison.Ordinal);

        Assert.True(running > 0 && replaced > running);
        Assert.Matches("<tr data-statement=\"The running revisions together\" data-adds=\"yes\" data-total>.*?data-started=\"20000.00\".*?data-now=\"20040.00\".*?data-cash=\"19300.00\".*?data-in-open=\"740.00\"", summary);
        Assert.Matches("<tr data-statement=\"The replaced revisions' accounts together\" data-adds=\"yes\" data-total-replaced>.*?each runs its trades to their own exits and counts in its own revision's record.*?data-started=\"10000.00\".*?data-now=\"10020.00\".*?data-cash=\"9900.00\".*?data-in-open=\"120.00\"", summary);
        Assert.DoesNotContain("data-adds=\"no\"", summary, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.NotAddingUp(MarkRenderer.StatementSummary(Page(10_020m), new PaperLink("500"))));

        // The line beneath says what fails as the reader's word list leaves it, and never a search over settings.
        var read = WebUtility.HtmlDecode(ReaderText.Page(MarkRenderer.StatementSummary(Page(10_020m), new PaperLink("500"))));

        Assert.Contains("A row that does not add up is marked red and the night's check of every page fails.", read, StringComparison.Ordinal);
        Assert.DoesNotContain("search over settings", read, StringComparison.Ordinal);

        var planted = SiteSweep.NotAddingUp(MarkRenderer.StatementSummary(Page(10_030m), new PaperLink("500")));

        Assert.Contains(planted, line => line.StartsWith("its statement row \"The replaced revisions' accounts together\": Does not add up", StringComparison.Ordinal));
        Assert.DoesNotContain(planted, line => line.Contains("The running revisions together", StringComparison.Ordinal));
    }

    // The words naming an earlier revisions' row: one revision or several, and trades bought before the rule's first registration.
    [Fact]
    public void AnEarlierRevisionsRowNamesTheRevisionsItCovers()
    {
        Assert.Equal("revision 6, its own account", PaperScreen.EarlierCovers(["Revision 6"]));
        Assert.Equal("revisions 5 and 6, each its own account", PaperScreen.EarlierCovers(["Revision 5", "Revision 6"]));
        Assert.Equal("revisions 2, 3 and 4, each its own account", PaperScreen.EarlierCovers(["Revision 2", "Revision 3", "Revision 4"]));
        Assert.Equal("bought before its first registration, its own account", PaperScreen.EarlierCovers([EquityBrief.Core.Paper.PaperBooks.BeforeRegistration]));
        Assert.Equal("bought before its first registration and under revision 1, each its own account", PaperScreen.EarlierCovers([EquityBrief.Core.Paper.PaperBooks.BeforeRegistration, "Revision 1"]));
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

    // A rule's page names the trades its earlier revisions bought and still hold by the revision that bought them.
    [Fact]
    public void ARulesPageNamesATradeBoughtUnderAnEarlierRevision()
    {
        static PaperBoughtView Trade(string ticker, string? version) =>
            new("a", "improving", ticker, null, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 23), 10m, null, null, false, null, null, new PaperPosition(11m, 11m, null, null, 0.1, 5, "still qualifies"), null, [], null, version);

        Assert.Equal(string.Empty, MarkRenderer.EarlierWords([]));
        Assert.Equal(string.Empty, MarkRenderer.EarlierWords([Trade("A", null), Trade("B", null)]));
        Assert.Equal("2 bought under revision 2", MarkRenderer.EarlierWords([Trade("A", null), Trade("B", "Revision 2"), Trade("C", "Revision 2")]));
        Assert.Equal("1 bought under revision 3, 1 bought under revision 2", MarkRenderer.EarlierWords([Trade("A", null), Trade("B", "Revision 2"), Trade("C", "Revision 3")]));
        Assert.Equal("1 bought under revision 1, 1 bought before its first registration", MarkRenderer.EarlierWords([Trade("A", null), Trade("B", EquityBrief.Core.Paper.PaperBooks.BeforeRegistration), Trade("C", "Revision 1")]));
    }

    // The pages over a constructed rule of two revisions, its running one holding twelve trades and having closed twelve and its
    // earlier one holding one, beside a rule that has bought nothing: Accounts' cards and its table of every trade open now; one
    // list's page turned and the other lists at their first; and no page of the earlier revision's own.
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
        var sold = new DateOnly(2026, 12, 1);
        PaperTaken Taken(string ticker, bool open) => new(new PaperTrade(ticker, new DateOnly(2026, 11, 23), 10m, 9m, open ? null : sold, open ? null : 12m, null, 1, Listed: new DateOnly(2026, 11, 20)), 10, null);
        decimal? Close(string ticker, DateOnly day) => day == night ? 11m : 10m;

        // Worked by hand on 100,000: the running revision paid 100 for each of 24, sold twelve at 120 and holds twelve worth 110,
        // so 99,040 in cash beside 1,320 and 100,360 in all; revision 1's own account paid 100 for O99, worth 110.
        var running = new PaperWalk([(sold, 0m), (night, 100_360m)], [.. Enumerable.Range(1, 12).Select(at => Taken("O" + at.ToString("00", System.Globalization.CultureInfo.InvariantCulture), true)), .. Enumerable.Range(1, 12).Select(at => Taken("C" + at.ToString("00", System.Globalization.CultureInfo.InvariantCulture), false))], 24, 0, 0, null, null, null, null, null, []) { Cash = 99_040m };
        var before = new PaperWalk([(night, 100_010m)], [Taken("O99", true)], 1, 0, 0, null, null, null, null, null, []) { Cash = 99_900m };
        var none = new PaperWalk([(night, 100_000m)], [], 0, 0, 0, null, null, null, null, null, []) { Cash = 100_000m };
        var page = new PaperPageView([improving, drift], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement =
            [
                new PaperStatementRow("improving", "list-improving", "revision 2", false, EquityBrief.Core.Paper.PaperStatement.Of(running, 100_000m, Close)),
                new PaperStatementRow("improving", "list-improving", "revision 1, its own account", true, EquityBrief.Core.Paper.PaperStatement.Of(before, 100_000m, Close, "Revision 1")),
                new PaperStatementRow("drift", "list-drift", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(none, 100_000m, Close)),
            ],
            Traded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-improving"] = [.. Enumerable.Range(1, 12).Select(at => Trade(at, true)), .. Enumerable.Range(1, 12).Select(at => Trade(at, false))] },
            EarlierTraded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-improving"] = [Trade(99, true, "Revision 1")] },
            MarketNights = new Dictionary<string, IReadOnlyList<(DateOnly Night, bool LetBuy)>>(StringComparer.Ordinal) { ["drift"] = [(new DateOnly(2026, 11, 30), true), (new DateOnly(2026, 12, 1), false), (new DateOnly(2026, 12, 2), true)] },
        };
        string Drawn(string part, PaperLink link) =>
            WebUtility.HtmlDecode(new SinglePageApp().PaperRegion(new MarkRenderer(), EquityBrief.Web.App.Universes.Large, night, page, link, "improving", "improving", (100_000m, 1m, 10m), 10m, part: part));

        var accounts = Drawn(SinglePageApp.AccountsPartName, new PaperLink("500"));

        Assert.Contains("<span class=\"row-note\">revision 2, since <span data-same=\"GSPC improving since\">16 Nov</span> · <span data-same=\"GSPC improving open\"><span data-count-of=\"statement-open-list-improving\" data-count=\"12\">12 open</span></span>, <span data-same=\"GSPC improving closed\"><span data-count-of=\"statement-closed-list-improving\" data-count=\"12\" data-count-at=\"#/paper/closed?universe=500\">12 closed</span></span></span>", accounts, StringComparison.Ordinal);
        Assert.Contains("<td class=\"st-earlier\"><span class=\"st-rule\">Revision 1, its own account</span><span class=\"row-note\"><span data-count-of=\"statement-open-list-improving-earlier\" data-count=\"1\">1 open</span>, <span data-count-of=\"statement-closed-list-improving-earlier\" data-count=\"0\">0 closed</span></span>", accounts, StringComparison.Ordinal);
        Assert.Matches($"data-statement=\"{Regex.Escape(EquityBrief.Core.Families.ImprovingRule.Label)}, revision 2\".*?data-closed-result=\"240.00\".*?data-open-result=\"120.00\".*?data-now=\"100360.00\".*?data-cash=\"99040.00\".*?data-in-open=\"1320.00\"", accounts);
        Assert.Contains("<span class=\"row-note\" data-quiet>No pick since 1 Dec: its market check let it buy on 1 of 2 nights, and no stock met the rest of its rule.</span>", accounts, StringComparison.Ordinal);
        Assert.DoesNotContain("data-adds=\"no\"", accounts, StringComparison.Ordinal);
        Assert.Equal(13, Regex.Matches(accounts, "<tr class=\"st-trade\" [^>]*data-row-of=\"statement-open ").Count);
        Assert.DoesNotContain("statement-closed\"", Regex.Replace(accounts, "<span [^>]*data-count-at[^>]*>", string.Empty), StringComparison.Ordinal);
        Assert.Equal(12, Regex.Matches(Drawn(SinglePageApp.ClosedPartName, new PaperLink("500")), "<tr class=\"st-trade\" [^>]* statement-closed ").Count);
        Assert.Matches("<tr class=\"st-trade\" data-on-group=\"improving\" data-ticker=\"O99\".*?<span class=\"row-note\">revision 1</span>", accounts);

        // The closed list at its second page and the open list at its first.
        var rule = Drawn(SinglePageApp.RulePartName, new PaperLink("500", Rule: "improving") { Tab = MarkRenderer.ClosedTab, Page = 2 });
        string List(string name) => Regex.Match(rule, $"<section class=\"rule-list\" data-list=\"{name}\".*?</section>", RegexOptions.Singleline).Value;

        Assert.Contains("Showing 11 to 12 of 12", List(MarkRenderer.ClosedTab), StringComparison.Ordinal);
        Assert.Contains("Showing 1 to 10 of 12", List(MarkRenderer.OpenTab), StringComparison.Ordinal);
        Assert.DoesNotContain("O99", rule, StringComparison.Ordinal);

        // Each count names what it covers: Accounts its 13 with the one revision 1 bought,
        // at 10 shares of $10 each, and the rule's page its 12 under revision 2 with that one still open beside them.
        Assert.Contains("data-count=\"13\" data-count-shown=\"13\">Showing 13 of 13 open trades</p>", accounts, StringComparison.Ordinal);
        Assert.Contains("12 open under revision 2 · ", CountMarks.Off(rule), StringComparison.Ordinal);
        Assert.Contains("<span data-earlier-open=\"1\">1 bought under revision 1, still open beside them, $100 invested</span>", rule, StringComparison.Ordinal);

        // An address naming the earlier revision draws the strategy's page as it stands: the running revision's trades and no other's.
        var earlier = Drawn(SinglePageApp.RulePartName, new PaperLink("500", Rule: "improving") { Pick = "revision-1" });

        Assert.Contains("data-ticker=\"O01\"", earlier, StringComparison.Ordinal);
        Assert.DoesNotContain("O99", earlier, StringComparison.Ordinal);
        Assert.DoesNotContain("No longer running", earlier, StringComparison.Ordinal);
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
        Assert.Contains("\n.tiles div>span{display:block;font-size:13px;",Stylesheet.Css, StringComparison.Ordinal);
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
