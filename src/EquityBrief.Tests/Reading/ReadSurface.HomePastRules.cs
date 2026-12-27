using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: Home's past ideas, a row for each running rule's revision. Over the constructed S&P 400 store, on each of the three
// indexes, every row of Home's table reads the figures Accounts draws for the same revision: its first day, its closed and open
// trades, its result and the index's fund over its own days; a rule with nothing bought reads No trades yet; Home draws no average
// while Accounts keeps its averaged tile; and the line on every strategy counts what Closed trades adds up for the index. The
// pullback's account bought two stocks again while it held them, as MO and MSCI on the S&P 500 were: C1 a second time, sold, and
// O1 a second time, still held, so its statement counts C1 twice and C2 closed and O1 twice, S1 and O2 open: 3 closed and 4 open,
// where the account's own count of what it holds leaves C1's second trade out of the closed and keeps O1's among the open.
// see: Home's past ideas card draws a row for each running rule's revision with its index's fund over its own days and no average
// see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
public partial class ReadSurface
{
    // The two second trades, each bought at its own close on the night it was listed while the first was held.
    static void BoughtAgainWhileHeld(TemporaryStore store)
    {
        store.Execute(
            "INSERT INTO index_family_trade (index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, ended_on, result, cost, benchmark, members) VALUES " +
            "('MID', 'pullback', 'C1', '2026-09-30', 2, '22', '21', '24', NULL, 20, '2026-10-01', 2.0, 0, NULL, NULL), " +
            "('MID', 'pullback', 'O1', '2026-09-30', 3, '105', '100', '125', NULL, 20, NULL, NULL, 0, NULL, NULL);");
        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at) " +
            "SELECT 'index_family_trade', index_code, family, ticker, session_date, session_date, entry, NULL, result, benchmark, members, result - benchmark, NULL, '2026-01-01T00:00:00Z' " +
            "FROM index_family_trade WHERE family = 'pullback' AND session_date = '2026-09-30' AND ticker IN ('C1', 'O1');");
    }

    static string PastCardOf(string home) =>
        Assert.Single(Regex.Matches(home, "<section class=\"card\" id=\"past\">.*?</section>", RegexOptions.Singleline).Select(match => match.Value));

    static string AttributeOf(string markup, string name) =>
        Regex.Match(markup, $" {name}=\"([^\"]*)\"").Groups[1].Value;

    [Fact]
    public async Task HomesPastIdeasDrawEachRunningRulesRevisionAsAccountsDrawsItAndNoAverage()
    {
        using var store = await PaperIndexStore();

        BoughtAgainWhileHeld(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var traded = 0;
        var twice = false;

        foreach (var (word, fund) in new[] { ("500", "SPY"), ("400", "IJH"), ("600", "IJR") })
        {
            var past = PastCardOf(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/home?universe={word}")));
            var accounts = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/paper?universe={word}"));
            var closed = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/paper/closed?universe={word}"));
            string[] tiles = [.. Regex.Matches(accounts, "<tr data-statement=\"[^\"]*\" data-adds=\"[^\"]*\" data-family=\"[^\"]*\" data-standing=[^>]*>").Select(match => match.Value)];
            string[] rows = [.. Regex.Matches(past, "<tr data-family=.*?</tr>", RegexOptions.Singleline).Select(match => match.Value)];

            // The card draws no average and no bars, and Accounts keeps its averaged tile wherever it drew one before.
            Assert.DoesNotContain("averaged", past, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("home-bar", past, StringComparison.Ordinal);

            if (rows.Length == 0)
            {
                Assert.Contains("data-past=\"none\"", past, StringComparison.Ordinal);
                continue;
            }

            // The fund's column names the index's own fund and the index it is the fund of, short to the column's limit with its
            // whole wording on its meaning.
            var named = $"{fund}, the S&P {word}'s fund";

            Assert.Contains($"<th>Rule and revision</th><th>Running since</th><th class=\"r\">Trades closed / open</th><th class=\"r\">Result so far</th><th class=\"r tipped\" tabindex=\"0\" data-heading=\"{named}, over the same days\"><span class=\"th-t\">{named}</span><span class=\"head-tip\" role=\"tooltip\">{named}, over the same days.</span></th>", past, StringComparison.Ordinal);
            Assert.True(named.Length <= 30, named);
            Assert.Equal(tiles.Select(tile => AttributeOf(tile, "data-family")), rows.Select(row => AttributeOf(row, "data-family")));

            foreach (var row in rows)
            {
                var family = AttributeOf(row, "data-family");
                var tile = tiles.Single(one => AttributeOf(one, "data-family") == family);

                Assert.Contains($"<a href=\"#/paper/rule/{family}?universe={word}\">{MarkRenderer.FamilyName(family)}</a>", row, StringComparison.Ordinal);

                // An account that has walked no session stands at what it started with, so it has made nothing.
                Assert.Equal(Regex.Replace(AttributeOf(tile, "data-return"), "^none$", "0"), AttributeOf(row, "data-return"));
                Assert.Equal(AttributeOf(tile, "data-since"), AttributeOf(row, "data-running-since"));

                // The revision's own open and closed trades as Accounts writes them on its row, a stock bought again while held among
                // them; a count Accounts leaves out is none.
                twice |= Regex.IsMatch(accounts, $"data-held-twice[^>]*>[^<]*</span>") && family == "pullback" && word == "400";
                foreach (var (count, held) in new[] { ("open", "data-open"), ("closed", "data-closed") })
                {
                    var written = Regex.Match(accounts, $"data-count-of=\"statement-{count}-{Regex.Escape(AttributeOf(tile, "data-account"))}\" data-count=\"(\\d+)\"");

                    Assert.Equal(written.Success ? written.Groups[1].Value : "0", AttributeOf(row, held));
                }

                if (AttributeOf(row, "data-open") == "0" && AttributeOf(row, "data-closed") == "0")
                {
                    Assert.Contains($"<td colspan=\"6\" data-no-trades data-same=\"{Universes.Of(word).Code} {family} trades\">No trades yet</td>", row, StringComparison.Ordinal);
                    continue;
                }

                // The fund over the rule's own days, as Accounts draws it in the head of the rule chosen.
                var chosen = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/paper?universe={word}&rule={family}"));
                var fundTile = Regex.Match(chosen, "<div data-tile=\"fund\"><b>(.*?)</b>").Groups[1].Value;
                var fundCell = Regex.Match(row, $"<td class=\"r num\" data-h=\"{fund}, the S&P {word}'s fund, over the same days\">(.*?)</td>").Groups[1].Value;

                traded++;
                Assert.NotEmpty(fundTile);
                Assert.Equal(Regex.Replace(fundTile, "<[^>]+>", string.Empty), Regex.Replace(fundCell, "<[^>]+>", string.Empty));
                Assert.Equal(
                    $"{AttributeOf(row, "data-closed")} / {AttributeOf(row, "data-open")}",
                    Regex.Replace(Regex.Match(row, "data-h=\"Trades closed / open\">(.*?)</td>").Groups[1].Value, "<[^>]+>", string.Empty));
                Assert.DoesNotContain("No trades yet", row, StringComparison.Ordinal);
            }

            // Accounts keeps its averaged account.
            Assert.Contains("averaged", accounts, StringComparison.OrdinalIgnoreCase);

            // The line on every strategy counts the trades Closed trades adds up under every strategy.
            var line = Assert.Single(Regex.Matches(past, "<p class=\"home-system\".*?</p>", RegexOptions.Singleline).Select(match => match.Value));
            var every = Regex.Match(closed, "<p class=\"ct-sum\" data-ct-sum=\"\".*?</p>", RegexOptions.Singleline).Value;
            var sum = every.Length == 0 ? null : every;

            Assert.Equal(sum is null ? "0" : StatedFigure(sum, "closed"), AttributeOf(line, "data-system-closed"));

            if (sum is not null)
            {
                Assert.Equal(StatedFigure(sum, "gained"), AttributeOf(line, "data-made-money"));
                Assert.Equal(StatedFigure(sum, "lost"), AttributeOf(line, "data-lost"));
                Assert.Equal(StatedFigure(sum, "together"), AttributeOf(line, "data-together"));
            }

            // It names the first day any of them began, and none where none has.
            string[] began = [.. tiles.Select(tile => AttributeOf(tile, "data-since")).Where(day => day != "none").Order(StringComparer.Ordinal)];
            var from = began.Length == 0 ? string.Empty : " since " + DateOnly.ParseExact(began[0], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture);

            Assert.Matches($"^Every strategy{from}: \\d+ closed, \\d+ made money, \\d+ lost, [^ ]+ together\\. Closed trades lists each\\.$", Regex.Replace(line, "<[^>]+>", string.Empty));
            Assert.EndsWith($" <a href=\"#/paper/closed?universe={word}\">Closed trades</a> lists each.</p>", line, StringComparison.Ordinal);
        }

        // At least one rule on the S&P 400 traded, so a row's figures were read and not only its absence, and its account holds a
        // stock bought again while held, so the counts were read where the rule's results and the statement count apart.
        Assert.True(traded > 0);
        Assert.True(twice, "no account on the S&P 400 held a stock bought again while held");

        using var counted = new Host(store.Root);
        var pullback = Regex.Match(PastCardOf(WebUtility.HtmlDecode(await counted.CreateClient().GetStringAsync("/screens/home?universe=400"))), "<tr data-family=\"pullback\"[^>]*>").Value;

        Assert.Equal(("3", "4"), (AttributeOf(pullback, "data-closed"), AttributeOf(pullback, "data-open")));
    }

    // The table's row, the line beneath it and the line on every strategy, in the operator's words. The account made $1,230 on $100,000,
    // 1.23%, where its fund made 2.1%: its whole account is $1,230 less $2,100 behind, $870, and its stocks are $310 ahead.
    [Fact]
    public void HomesPastIdeasSayItIsStillEarlyAndCountEveryClosedTradeWithItsResult()
    {
        var past = new HomePast(new DateOnly(2025, 9, 25), 84, 20, 63, -1234.5m, true, "SPY",
        [
            new HomeRuleRow("pullback", "Revision 7", new DateOnly(2026, 11, 16), StoodAt(12, 3, 1_230m, 0.021, 310m)),
            new HomeRuleRow("breakout", "Revision 3", new DateOnly(2026, 12, 1), StoodAt(0, 0, 0m)),
        ]);
        var home = WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Past = past }, string.Empty));
        var card = PastCardOf(home);
        var row = Regex.Match(card, "<tr data-family=\"pullback\".*?</tr>", RegexOptions.Singleline).Value;

        Assert.Contains("Every strategy since 25 Sep: 84 closed, 20 made money, 63 lost, -$1,235 together. Closed trades lists each.", Regex.Replace(card, "<[^>]+>", string.Empty), StringComparison.Ordinal);
        Assert.Contains(" <a href=\"#/paper/closed?universe=500\">Closed trades</a> lists each.</p>", card, StringComparison.Ordinal);
        Assert.Contains("<p class=\"home-early\">Still early: each rule needs about 300 finished trades for a fair verdict. Each rule's page compares it with the same plan bought on every stock that night.</p>", card, StringComparison.Ordinal);
        Assert.Equal(
            ["16 Nov", "12 / 3", "+1.2%+$1,230", "+2.1%", "+$310", "-$870"],
            Regex.Matches(row, "<td[^>]*data-h=\"[^\"]*\">(.*?)</td>").Select(cell => Regex.Replace(cell.Groups[1].Value, "<[^>]+>", string.Empty)));
        Assert.Contains("<td colspan=\"6\" data-no-trades data-same=\"GSPC breakout trades\">No trades yet</td>", card, StringComparison.Ordinal);
        Assert.DoesNotContain("averaged", card, StringComparison.OrdinalIgnoreCase);
    }
}
