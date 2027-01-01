using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: Paper trading's Closed trades holds the three lists Accounts drew, every row of each, under a tab a strategy and ten
// rows a page, the line above each adding up the tab shown off the statement's own rows and every strategy's equal to the
// statement's closed results; and its tabs and arrows turn a list with no page asked for again.
// see: Closed trades is a page of its own whose tabs and pages turn with no server and whose sums are the statement's own rows
public partial class ReadSurface
{
    // One closed trade of the constructed accounts: the rule, its stock, the day in November it was bought and the day it sold, its
    // shares and its sale, every buy at $10 with no cost to trade, and whether its account held the stock already.
    sealed record Sold(string Family, string Ticker, int Bought, int Ended, long Shares, decimal Sale, bool LeftOut = false)
    {
        public decimal Made => Shares * (Sale - 10m);
    }

    // Twelve of the pullback's, its third left out of the results; five of the breakout's; and none of the drift's.
    static readonly Sold[] SoldTrades =
    [
        .. Enumerable.Range(1, 12).Select(at => new Sold("pullback", "P" + at, at, at + 12, 10, at % 3 == 0 ? 8m : 11m, at == 3)),
        new("breakout", "B1", 2, 20, 100, 12m),
        new("breakout", "B2", 3, 26, 100, 9m),
        new("breakout", "B3", 4, 27, 100, 10m),
        new("breakout", "B4", 1, 6, 5, 14m),
        new("breakout", "B5", 1, 7, 5, 7m),
    ];

    static PaperPageView SoldPage()
    {
        static DateOnly Day(int day) => new(2026, 11, day);

        DateOnly[] days = [.. Enumerable.Range(1, 30).Select(Day)];

        PaperTaken Taken(Sold one, int place) => new(new PaperTrade(one.Ticker, Day(one.Bought), 10m, 9m, Day(one.Ended), one.Sale, null, place, Listed: Day(one.Bought)), one.Shares, null) { LeftOut = one.LeftOut };

        PaperStatementRow Row(string family)
        {
            Sold[] own = [.. SoldTrades.Where(one => one.Family == family)];
            var now = 10_000m + own.Sum(one => one.Made);
            var walk = new PaperWalk([.. days.Select(day => (day, now))], [.. own.Select((one, at) => Taken(one, at + 1))], 0, own.Length, 0, null, null, null, null, null, []) { Cash = now };

            return new PaperStatementRow(family, "list-" + family, "revision 2", PaperStatement.Of(walk, 10_000m, (_, _) => 10m));
        }

        PaperAccountView Head(string family) =>
            new("list-" + family, family, PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, Day(1));

        PaperBoughtView Bought(Sold one) =>
            new("list-" + one.Family, one.Family, one.Ticker, null, Day(one.Bought), Day(one.Bought), 10m, 9m, 12m, false, 20, Day(one.Ended), null, new PaperEnded(one.Sale, (double)(one.Sale - 10m), (double)((one.Sale - 10m) / 10m), "its time limit", one.Ended - one.Bought, null), [], null) { Shares = one.Shares, LeftOut = one.LeftOut };

        var held =new PaperBoughtView("list-pullback", "pullback", "H1", null, Day(28), Day(28), 10m, 9m, 12m, false, 20, null, new PaperPosition(11m, 11m, 9m, 1, 0.1, 2, "on track"), null, [], null) { Shares = 10 };
        var averaged = new PaperWalk([(Day(30), 10_000m)], [], 1, SoldTrades.Length, 0, null, null, null, null, null, []);

        return new PaperPageView(
            [Head("drift"), Head("pullback"), Head("breakout")],
            [held],
            [.. SoldTrades.Select(Bought)],
            new PaperNotBought([]),
            [],
            null,
            new PaperCombinedView(averaged, Day(1), 1, SoldTrades.Length, 3, [.. SoldTrades.Select(one => new PaperCombinedTradeView(one.Family, one.Ticker, Day(one.Bought), 10m, one.Shares, null, Day(one.Ended), (double)((one.Sale - 10m) / 10m), false)), new PaperCombinedTradeView("pullback", "H1", Day(28), 10m, 10, null, null, 0.1, true)]) { Size = 10_000m })
        {
            Statement = [Row("pullback"), Row("breakout"), Row("drift")],
        };
    }

    static string SoldRegion(PaperLink? link = null, PaperPageView? held = null) => WebUtility.HtmlDecode(new SinglePageApp().PaperRegion(
        new MarkRenderer(), Universes.Large, new DateOnly(2026, 11, 30), held ?? SoldPage(), link ?? new PaperLink("500"), "pullback", "pullback", (10_000m, 1m, 0.1m), 0.1m, part: SinglePageApp.ClosedPartName));

    // One of the page's three lists by the name it is counted under.
    static string ClosedListOf(string page, string list) =>
        Assert.Single(Regex.Matches(page, $"<div class=\"ct-list\" data-ct-list=\"{list}\".*?</table></div></div>", RegexOptions.Singleline).Select(match => match.Value));

    static IReadOnlyList<(string Ticker, string Family, bool Hidden, string Markup)> ClosedRowsOf(string list) =>
    [
        .. Regex.Matches(list, "<tr(?<attrs>[^>]* data-ct-of=\"(?<family>[a-z]+)\"[^>]*)>.*?</tr>", RegexOptions.Singleline)
            .Select(row => (Regex.Match(row.Groups["attrs"].Value, "data-ticker=\"([^\"]+)\"").Groups[1].Value, row.Groups["family"].Value, Regex.IsMatch(row.Groups["attrs"].Value, "\\shidden$"), row.Value)),
    ];

    // Every trade each list drew on Accounts, one by one: on every rule's list each the statement holds, with its revision, shares,
    // cost, sale and result; on the list of them together each with its return and the one still open; on every rule's own each
    // closed, with the one open beneath; each the newest sale first.
    [Fact]
    public void EveryRowTheThreeListsDrewIsOnClosedTradesNewestSaleFirst()
    {
        var page = SoldRegion();
        var every = ClosedRowsOf(ClosedListOf(page, MarkRenderer.ClosedList));
        var together = ClosedRowsOf(ClosedListOf(page, MarkRenderer.TogetherList));
        var own = ClosedRowsOf(ClosedListOf(page, MarkRenderer.OwnList));

        static string[] NewestFirst(IEnumerable<Sold> sold) => [.. sold.OrderByDescending(one => one.Ended).ThenBy(one => one.Ticker, StringComparer.Ordinal).Select(one => one.Ticker)];

        Assert.Equal(NewestFirst(SoldTrades), every.Select(row => row.Ticker));
        Assert.Equal(NewestFirst(SoldTrades).Append("H1"), together.Select(row => row.Ticker));
        Assert.Equal(NewestFirst(SoldTrades), own.Select(row => row.Ticker));

        foreach (var one in SoldTrades)
        {
            var row = every.Single(row => row.Ticker == one.Ticker);

            Assert.Equal(one.Family, row.Family);
            Assert.Contains("<span class=\"row-note\">revision 2</span>", row.Markup, StringComparison.Ordinal);
            Assert.Contains($" data-shares=\"{one.Shares}\"", row.Markup, StringComparison.Ordinal);
            Assert.Contains($" data-cost=\"{(one.Shares * 10m).ToString("0.00", CultureInfo.InvariantCulture)}\"", row.Markup, StringComparison.Ordinal);
            Assert.Contains($" data-proceeds=\"{(one.Shares * one.Sale).ToString("0.00", CultureInfo.InvariantCulture)}\"", row.Markup, StringComparison.Ordinal);
            Assert.Contains($" data-result=\"{one.Made.ToString("0.00", CultureInfo.InvariantCulture)}\"", row.Markup, StringComparison.Ordinal);
            Assert.Contains("<td data-why-sold", row.Markup, StringComparison.Ordinal);
            Assert.Equal(one.LeftOut, row.Markup.Contains(OrderStatuses.AgainLeftOut, StringComparison.Ordinal));
        }

        Assert.All(SoldTrades, one =>
        {
            Assert.Contains($"<td class=\"r num\">{one.Shares}</td><td class=\"r num\" data-dollars=\"{one.Shares * 10}.00\">", together.Single(row => row.Ticker == one.Ticker).Markup, StringComparison.Ordinal);
            Assert.Contains("data-ended=\"2026-11-" + one.Ended.ToString("00", CultureInfo.InvariantCulture) + "\"", own.Single(row => row.Ticker == one.Ticker).Markup, StringComparison.Ordinal);
        });

        // What every rule's own list held beside its closed trades stands beneath them: the trades open now and what was not bought.
        var beneath = page[page.IndexOf("data-ct-list=\"" + MarkRenderer.OwnList, StringComparison.Ordinal)..];

        Assert.Matches("<details class=\"ct-open\"><summary>[^<]*<span[^>]*data-count=\"1\"[^>]*>1</span>[^<]*</summary>.*?<tr data-ticker=\"H1\"", beneath.ReplaceLineEndings(" "));
        Assert.Contains("class=\"paper-unbought\"", beneath, StringComparison.Ordinal);
        Assert.Contains("class=\"paper-entry\"", beneath, StringComparison.Ordinal);
    }

    // On a phone each list's trades stand one beneath the other, so its table carries a heading a cell, in the page's words, and the
    // stylesheet has a line that writes each. The total of the first list spans the five columns before its money, so its own lines
    // take the headings of the money.
    [Fact]
    public void EachListOfClosedTradesNamesEveryFigureOnAPhone()
    {
        var page = SoldRegion();

        (string List, string[] Heads)[] lists =
        [
            (MarkRenderer.ClosedList, ["Stock", "Rule", "Bought", "Sold", "Shares", "Cost", "Proceeds", "Profit or loss", "Why it sold"]),
            (MarkRenderer.TogetherList, ["Strategy", "Stock", "Bought", "Buy", "Shares", "Dollars", "Ended", "Result"]),
            (MarkRenderer.OwnList, ["Stock", "Strategy", "Bought", "Sold", "How it ended", "Result", "Against every stock"]),
        ];

        foreach (var (name, heads) in lists)
        {
            var list = ClosedListOf(page, name);

            Assert.Equal(heads, Regex.Matches(list, "--h(\\d+):'([^']*): '").Select((found, at) => (int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture) == at + 1 ? string.Empty : "out of place ") + found.Groups[2].Value));
            Assert.All(ClosedRowsOf(list), row => Assert.Equal(heads.Length, Regex.Count(row.Markup, "<td[ >]")));
            Assert.All(Enumerable.Range(1, heads.Length), at => Assert.Contains($"[data-ct-table] td:nth-child({at})::before{{content:var(--h{at})}}", Stylesheet.Css, StringComparison.Ordinal));
        }

        var total = Regex.Match(ClosedListOf(page, MarkRenderer.ClosedList), "<tr class=\"st-sub st-total\".*?</tr>", RegexOptions.Singleline).Value;

        Assert.Contains("<td colspan=\"5\">", total, StringComparison.Ordinal);
        Assert.Equal(["data-cost", "data-proceeds", "data-closed-result"], Regex.Matches(total, "<td[^>]*? (data-[a-z-]+)=").Select(found => found.Groups[1].Value).Where(mark => mark is "data-cost" or "data-proceeds" or "data-closed-result"));
        Assert.All([(2, 6), (3, 7), (4, 8)], one => Assert.Contains($"[data-ct-table] tr[data-total] td:nth-child({one.Item1})::before{{content:var(--h{one.Item2})}}", Stylesheet.Css, StringComparison.Ordinal));
    }

    // Each tab of each list with its count and its line worked from the trades by hand, and every strategy's line the statement's
    // closed results with what it left out apart. The drift has closed none, keeps its tab and says so.
    [Fact]
    public void EachTabsLineAddsUpItsRowsAndEveryStrategyEqualsTheStatement()
    {
        var page = SoldRegion();

        foreach (var name in new[] { MarkRenderer.ClosedList, MarkRenderer.TogetherList, MarkRenderer.OwnList })
        {
            var list = ClosedListOf(page, name);

            Assert.Equal(["", "pullback", "breakout", "drift"], Regex.Matches(list, "data-ct-tab=\"([a-z]*)\"").Select(match => match.Groups[1].Value));

            foreach (var tab in new[] { string.Empty, "pullback", "breakout", "drift" })
            {
                Sold[] under = [.. SoldTrades.Where(one => tab.Length == 0 || one.Family == tab)];
                var open = name == MarkRenderer.TogetherList && tab is "" or "pullback" && name == MarkRenderer.TogetherList ? 1 : 0;
                var line = Assert.Single(Regex.Matches(list, $"<p class=\"ct-sum[^\"]*\" data-ct-sum=\"{tab}\".*?</p>", RegexOptions.Singleline).Select(match => match.Value));
                var press = Assert.Single(Regex.Matches(list, $"<button[^>]*data-ct-tab=\"{tab}\".*?</button>").Select(match => match.Value));

                string Said(string mark) => StatedFigure(line, mark);

                Assert.Contains($" data-count=\"{under.Length + open}\"", press, StringComparison.Ordinal);
                Assert.EndsWith($" {under.Length + open}</button>", press, StringComparison.Ordinal);
                Assert.Equal(under.Length.ToString(CultureInfo.InvariantCulture), Said("closed"));
                Assert.Equal(tab.Length > 0, line.Contains(" hidden", StringComparison.Ordinal));

                if (under.Length == 0)
                {
                    Assert.EndsWith(">Strong earnings: no trade closed yet</p>", name == MarkRenderer.ClosedList ? line : ">Strong earnings: no trade closed yet</p>", StringComparison.Ordinal);
                    continue;
                }

                var left = under.Where(one => one.LeftOut).Sum(one => one.Made);

                Assert.Equal(under.Count(one => one.Made > 0).ToString(CultureInfo.InvariantCulture), Said("gained"));
                Assert.Equal(under.Count(one => one.Made < 0).ToString(CultureInfo.InvariantCulture), Said("lost"));
                Assert.Equal(under.Sum(one => one.Made).ToString("0.00", CultureInfo.InvariantCulture), Said("together"));
                Assert.Equal(left.ToString("0.00", CultureInfo.InvariantCulture), Said("left-out"));
                Assert.Equal((under.Sum(one => one.Made) - left).ToString("0.00", CultureInfo.InvariantCulture), Said("counted"));
                Assert.Equal(under.Any(one => one.LeftOut), line.Contains(OrderStatuses.LeftOutWords, StringComparison.Ordinal));
                Assert.Equal(under.Any(one => one.Made == 0), line.Contains(" level</span>", StringComparison.Ordinal));
            }
        }

        // Every strategy's on the first list is the closed results in the statement.
        var statement = SoldPage().Statement;
        var all = Regex.Match(ClosedListOf(page, MarkRenderer.ClosedList), "<p class=\"ct-sum\" data-ct-sum=\"\".*?</p>", RegexOptions.Singleline).Value;

        Assert.Equal(statement.Sum(row => row.Statement.Closed).ToString("0.00", CultureInfo.InvariantCulture), StatedFigure(all, "counted"));
        Assert.Equal(statement.Sum(row => row.Statement.ClosedCount).ToString(CultureInfo.InvariantCulture), StatedFigure(all, "closed"));
        Assert.Equal(statement.Sum(row => row.Statement.LeftOut).ToString("0.00", CultureInfo.InvariantCulture), StatedFigure(all, "left-out"));
        Assert.Contains($"<tr class=\"st-sub st-total\" data-total", ClosedListOf(page, MarkRenderer.ClosedList), StringComparison.Ordinal);

        // The sweep holds every count on the page to the rows drawn under it.
        var address = SiteCopy.Canonical(SinglePageApp.PaperClosedRoute);

        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.Counted(page, address, new Dictionary<string, EquityBrief.Api.Reading.SiteSweep.Drawn>(StringComparer.Ordinal), away: false));
    }

    // The first page of ten, an address naming a strategy opening at its tab, and one naming a trade opening the page that holds it.
    [Fact]
    public void AListOpensTenAtATimeAtTheTabAndTheTradeTheAddressNames()
    {
        string[] Shown(string page, string list) => [.. ClosedRowsOf(ClosedListOf(page, list)).Where(row => !row.Hidden).Select(row => row.Ticker)];

        static string[] NewestFirst(Func<Sold, bool> which) => [.. SoldTrades.Where(which).OrderByDescending(one => one.Ended).ThenBy(one => one.Ticker, StringComparer.Ordinal).Select(one => one.Ticker)];

        var first = SoldRegion();

        Assert.Equal(NewestFirst(_ => true).Take(10), Shown(first, MarkRenderer.ClosedList));
        Assert.Contains("<span data-ct-place aria-live=\"polite\">1 to 10 of 17</span>", ClosedListOf(first, MarkRenderer.ClosedList), StringComparison.Ordinal);
        Assert.Matches("data-ct-step=\"-1\"[^>]* disabled>", ClosedListOf(first, MarkRenderer.ClosedList));
        Assert.DoesNotMatch("data-ct-step=\"1\"[^>]* disabled>", ClosedListOf(first, MarkRenderer.ClosedList));

        var pullback = SoldRegion(new PaperLink("500", Show: "pullback"));

        Assert.Equal(NewestFirst(one => one.Family == "pullback").Take(10), Shown(pullback, MarkRenderer.ClosedList));
        Assert.Contains("1 to 10 of 12</span>", ClosedListOf(pullback, MarkRenderer.OwnList), StringComparison.Ordinal);
        Assert.Matches("data-ct-tab=\"pullback\"[^>]* aria-pressed=\"true\"", ClosedListOf(pullback, MarkRenderer.ClosedList));

        var none = ClosedListOf(SoldRegion(new PaperLink("500", Show: "drift")), MarkRenderer.ClosedList);

        Assert.Matches("<p class=\"ct-sum degraded\" data-ct-sum=\"drift\" data-closed=\"0\">Strong earnings: ", none);
        Assert.Contains("data-ct-pager hidden>", none, StringComparison.Ordinal);
        Assert.Contains("data-ct-table hidden>", none, StringComparison.Ordinal);

        // Every strategy's total stands under its own tab and under no strategy's.
        Assert.Contains(" data-ct-total>", ClosedListOf(first, MarkRenderer.ClosedList), StringComparison.Ordinal);
        Assert.Contains(" data-ct-total hidden>", ClosedListOf(pullback, MarkRenderer.ClosedList), StringComparison.Ordinal);

        // The twelfth newest sale stands on the second page, which a link naming it opens.
        var held = SoldPage();
        var named = held with
        {
            Traded = held.Closed.GroupBy(trade => trade.Account).ToDictionary(account => account.Key, account => (IReadOnlyList<PaperBoughtView>)[.. account]),
            Statuses = new OrderStatusBook(new DateOnly(2026, 11, 30), true, [.. held.Closed.Select(trade => new OrderStatus("GSPC", SetupNames.WhoOf(trade.Family, "S&P 500"), trade.Ticker, trade.Listed, OrderStatus.Sold) { Family = trade.Family, BoughtOn = trade.Bought, On = trade.Ended })]),
        };
        var late = ClosedRowsOf(ClosedListOf(SoldRegion(held: named), MarkRenderer.ClosedList))[11];
        var opened = SoldRegion(new PaperLink("500") { Trade = Regex.Match(late.Markup, " data-key=\"([^\"]+)\"").Groups[1].Value }, named);

        Assert.Equal(NewestFirst(_ => true).Skip(10), Shown(opened, MarkRenderer.ClosedList));
        Assert.Contains(late.Ticker, Shown(opened, MarkRenderer.ClosedList));
        Assert.Contains("<span data-ct-place aria-live=\"polite\">11 to 17 of 17</span>", ClosedListOf(opened, MarkRenderer.ClosedList), StringComparison.Ordinal);
    }

    // Accounts draws, where its lists stood, the statement's count of closed trades, one press from the page that draws as many
    // rows, the menu's own words; the read-only copy holds the page, and opens the account form's entry at Accounts.
    [Fact]
    public void AccountsCountsTheClosedTradesThePageItOpensDrawsAndTheCopyHoldsThatPage()
    {
        var line = WebUtility.HtmlDecode(MarkRenderer.ClosedTradesAt(SoldPage(), "500"));

        Assert.Contains("data-closed-trades=\"17\"", line, StringComparison.Ordinal);
        Assert.Contains("17 closed trades", line, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/paper/closed?universe=500\">Closed trades</a>", line, StringComparison.Ordinal);

        // The sweep holds the count to the rows the page it opens draws, as many as it counts and none beside.
        const string closed = "#/paper/closed?universe=500";

        static SiteSweep.Drawn Opened(int rows) => new(SiteCopy.Canonical(closed), "S&P 500", string.Empty, 200, $"<table>{string.Concat(Enumerable.Range(1, rows).Select(at => $"<tr data-row-of=\"trades-closed\"><td>S{at}</td></tr>"))}</table>", TimeSpan.Zero, true);

        var counted = SinglePageApp.CountAt("trades-closed", 3, closed, "3 closed trades");

        Assert.Empty(CountsOn(counted, SinglePageApp.PaperAccountsRoute, Opened(3)));
        Assert.Equal(["\"3 closed trades\" counts 3, and the page it opens draws 2 rows of it"], CountsOn(counted, SinglePageApp.PaperAccountsRoute, Opened(2)));
        Assert.Equal(["\"3 closed trades\" counts 3, and the page it opens draws 1 row of it"], CountsOn(counted, SinglePageApp.PaperAccountsRoute, Opened(1)));

        Assert.Contains(SiteCopy.Menu, entry => entry.Route == SinglePageApp.PaperClosedRoute && entry.Words == "Closed trades");
        Assert.Equal("#/paper/accounts?universe=400", SiteCopy.Canonical("#/paper/accounts?universe=400&at=account-size"));
    }

    // The page in a browser: each tab shows its own rows and its own line, the arrows turn ten at a time and stop at each end, and no
    // page is asked for again.
    [Fact]
    public async Task TheTabsAndTheArrowsTurnEachListWithNoPageAskedForAgain()
    {
        var asked = new List<string>();
        var shell = new SinglePageApp().Shell("EquityBrief");
        var region = new SinglePageApp().PaperRegion(new MarkRenderer(), Universes.Large, new DateOnly(2026, 11, 30), SoldPage(), new PaperLink("500"), "pullback", "pullback", (10_000m, 1m, 0.1m), 0.1m, part: SinglePageApp.ClosedPartName);

        Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            var path = url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal) ? url[PlansOrigin.Length..] : null;

            if (path is null)
            {
                return Task.FromResult<(int, string, byte[])?>(null);
            }

            asked.Add(path);

            var body = path == "/" ? shell : path.StartsWith("/screens/paper/closed", StringComparison.Ordinal) ? region : string.Empty;

            return Task.FromResult<(int, string, byte[])?>((200, "text/html; charset=utf-8", System.Text.Encoding.UTF8.GetBytes(body)));
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the tabs went undriven");

        const string Read = """
            (async () => {
              for (let tries = 0; tries < 300 && !document.querySelector('[data-ct-list]'); tries++) { await new Promise((done) => setTimeout(done, 50)); }
              const list = document.querySelector('[data-ct-list="ct-closed"]');
              const other = document.querySelector('[data-ct-list="ct-own"]');
              const said = () => ({
                rows: [...list.querySelectorAll('tr[data-ct-of]')].filter((row) => row.getClientRects().length > 0).map((row) => row.getAttribute('data-ticker')),
                line: [...list.querySelectorAll('[data-ct-sum]')].filter((line) => line.getClientRects().length > 0).map((line) => line.getAttribute('data-ct-sum')),
                place: list.querySelector('[data-ct-place]').getClientRects().length > 0 ? list.querySelector('[data-ct-place]').textContent : '',
                total: list.querySelector('[data-ct-total]').getClientRects().length > 0,
                back: list.querySelector('[data-ct-step="-1"]').disabled, on: list.querySelector('[data-ct-step="1"]').disabled,
                other: other.querySelector('[data-ct-place]').textContent });
              const steps = [said()];
              const press = (what) => { list.querySelector(what).click(); steps.push(said()); };
              press('[data-ct-step="1"]');
              press('[data-ct-tab="pullback"]');
              press('[data-ct-step="1"]');
              press('[data-ct-step="-1"]');
              press('[data-ct-tab="breakout"]');
              press('[data-ct-tab="drift"]');
              press('[data-ct-tab=""]');
              return JSON.stringify(steps);
            })()
            """;

        foreach (var window in SiteCopy.Windows)
        {
            asked.Clear();

            using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/#/paper/closed?universe=500", window, Read));

            static string[] NewestFirst(Func<Sold, bool> which) => [.. SoldTrades.Where(which).OrderByDescending(one => one.Ended).ThenBy(one => one.Ticker, StringComparer.Ordinal).Select(one => one.Ticker)];

            var all = NewestFirst(_ => true);
            var pullback = NewestFirst(one => one.Family == "pullback");
            (string[] Rows, string Line, string Place, bool Back, bool On)[] expected =
            [
                (all[..10], "", "1 to 10 of 17", true, false),
                (all[10..], "", "11 to 17 of 17", false, true),
                (pullback[..10], "pullback", "1 to 10 of 12", true, false),
                (pullback[10..], "pullback", "11 to 12 of 12", false, true),
                (pullback[..10], "pullback", "1 to 10 of 12", true, false),
                (NewestFirst(one => one.Family == "breakout"), "breakout", "1 to 5 of 5", true, true),
                ([], "drift", "", true, true),
                (all[..10], "", "1 to 10 of 17", true, false),
            ];

            foreach (var (step, want) in driven.RootElement.EnumerateArray().Zip(expected))
            {
                Assert.Equal(want.Rows, step.GetProperty("rows").EnumerateArray().Select(one => one.GetString()));
                Assert.Equal([want.Line], step.GetProperty("line").EnumerateArray().Select(one => one.GetString()));
                Assert.Equal((want.Place, want.Back, want.On), (step.GetProperty("place").GetString(), step.GetProperty("back").GetBoolean(), step.GetProperty("on").GetBoolean()));
                Assert.Equal(want.Line.Length == 0, step.GetProperty("total").GetBoolean());
                Assert.Equal("1 to 10 of 17", step.GetProperty("other").GetString());
            }

            Assert.Equal(expected.Length, driven.RootElement.GetArrayLength());
            Assert.Single(asked, path => path.StartsWith("/screens/paper/", StringComparison.Ordinal));

            // The account form's address is Accounts', and the menu marks the form's own entry alone.
            foreach (var (address, view) in new[] { (SinglePageApp.PaperSizeRoute, "paper-size"), (SinglePageApp.PaperAccountsRoute, "paper-accounts") })
            {
                Assert.Equal(view, await browser.EvaluateAsync(PlansOrigin + "/" + address, window, """
                    (async () => {
                      const marked = () => [...document.querySelectorAll('.m-nav a[aria-current]')].map((one) => one.getAttribute('data-view')).join(' ');
                      for (let tries = 0; tries < 300 && !marked().startsWith('paper-'); tries++) { await new Promise((done) => setTimeout(done, 50)); }
                      return marked();
                    })()
                    """));
            }
        }
    }
}
