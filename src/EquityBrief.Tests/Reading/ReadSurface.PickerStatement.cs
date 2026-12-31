using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: the AI stock picker's trades page draws its accounts as one statement, as Accounts draws the rules', a
// row an account adding up, and the open and closed trades of the account chosen totalled to its row, each pick's named facts
// in its row; read back over the twelve nights' constructed store.
// see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
public partial class ReadSurface
{
    // A figure a statement's cell marks, read off the first element carrying the mark within a block.
    static string StatedFigure(string block, string mark) =>
        Regex.Match(block, $"data-{mark}=\"([^\"]+)\"").Groups[1].Value;

    // AX made a 2-week pick selling half at 2 risks and the rest 3 under its highest close: bought at 100.5, it closes at 105 on
    // 4 and 5 Nov and at 101.5 on the 6th, under 102, and sells at the next open. Its row on the trades page names 102.
    // see: A sale on a close says when it sold and names the stop it closed under
    [Fact]
    public async Task APickersTradeSoldUnderItsTrailingPriceNamesThatPriceInItsRow()
    {
        using var store = PickerTabsStore();

        store.Execute($"UPDATE judge_pick SET hold = '2 weeks', take_profit = '{Core.Judge.JudgeMenu.HalfThenGiveUp}' WHERE ticker = 'AX';");
        store.Execute("UPDATE bar SET high = '105', close = '105' WHERE ticker = 'AX' AND session_date IN ('2026-11-04', '2026-11-05');");
        store.Execute("UPDATE bar SET high = '101.5', close = '101.5' WHERE ticker = 'AX' AND session_date = '2026-11-06';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var trades = new List<string>();

        for (var page = 1; page <= 2; page++)
        {
            trades.Add(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/judge-trades?closed={page}")));
        }

        var row = Assert.Single(trades.SelectMany(page => LinesOf(page, "sold")), line => line.Contains(">AX<", StringComparison.Ordinal));

        Assert.Contains("<b data-why-sold data-as-worded>Closed under its trailing stop of $102.00, sold at the next open</b>", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePickersTradesPageDrawsItsAccountsAsAStatementWhoseTradesAddUpToItsRow()
    {
        using var store = PickerTabsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades"));
        var summary = Regex.Match(page, "<section class=\"card\" data-region=\"picker-statement\">.*?</section>", RegexOptions.Singleline).Value;
        var record = Regex.Match(summary, "<tr data-statement=\"The AI stock picker, version [0-9]+, running since [^\"]+\"[^>]*>.*?</tr>", RegexOptions.Singleline).Value;

        // The record's account: the example account of $100,000 it started with, 6 open and 18 closed as its walk holds them, and
        // its row adding up, so the sweep finds nothing.
        Assert.Contains("data-adds=\"yes\" data-account=\"record\"", record, StringComparison.Ordinal);
        Assert.Equal("100000.00", StatedFigure(record, "started"));
        Assert.Contains("<span data-record-count>6 open, 18 closed</span>", record, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"true\"", record, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.NotAddingUp(page));

        // Its open trades' total is the row's open result and what they are worth; its closed trades' total is its closed result.
        var open = Regex.Match(page, "<section class=\"card\" data-list=\"open\">.*?</section>", RegexOptions.Singleline).Value;
        var closed = Regex.Match(page, "<section class=\"card\" data-list=\"closed\">.*?</section>", RegexOptions.Singleline).Value;
        var openTotal = Regex.Match(open, "<div class=\"pk-foot first\" data-total>.*?</div>", RegexOptions.Singleline).Value;
        var closedTotal = Regex.Match(closed, "<div class=\"pk-foot first sum\" data-total>.*?</div>", RegexOptions.Singleline).Value;

        Assert.Contains("Every open trade, 6", openTotal, StringComparison.Ordinal);
        Assert.Equal((StatedFigure(record, "in-open"), StatedFigure(record, "open-result")), (StatedFigure(openTotal, "in-open"), StatedFigure(openTotal, "open-result")));
        Assert.Contains("Every finished trade, 18", closedTotal, StringComparison.Ordinal);
        Assert.Equal(StatedFigure(record, "closed-result"), StatedFigure(closedTotal, "closed-result"));

        // Each pick's line carries what it named, here its reason, in full and not behind a press.
        Assert.Equal(6, Regex.Count(open, "<p class=\"pk-more\">Picked \\d+ Nov: <span data-as-filed>A reason\\.</span> <a class=\"why\""));
        Assert.Equal(10, Regex.Count(closed, "<p class=\"pk-more\">Picked: <span data-as-filed>A reason\\.</span></p>"));

        // What each trade risks is said as what it loses sold at its stop, on both lists.
        Assert.All(LinesOf(page), line => Assert.Contains(" \u00b7 at risk if sold at its stop $", line, StringComparison.Ordinal));
    }

    // Worked by hand over the twelve nights, each stock opening at $101 from the day after it was bought: each of the 24 buys is a tenth
    // of what the account is worth at $100.50, so 99 shares and $9,949.50 at first and 100 once it is worth $100,500. The 18 sold go at
    // the $101 open after their week, the 6 it holds close at $101, and each made 50 cents a share. What it is worth is what it began
    // with, the finished line and the open line; and its cash and its stocks together.
    // see: The AI stock picker's trades page opens on what its account made, and every figure beneath adds up to it
    [Fact]
    public async Task ThePickersTradesPageOpensOnWhatItMadeAndEveryFigureBeneathAddsUpToIt()
    {
        using var store = PickerTabsStore();

        store.Execute("UPDATE bar SET open = '101' WHERE open = '100.5' AND (SELECT COUNT(*) FROM bar AS before WHERE before.ticker = bar.ticker AND before.session_date < bar.session_date) >= 2;");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades"));
        var top = Regex.Match(page, "<section class=\"card\" data-region=\"picker-money\" data-of=\"record\">.*?</section>", RegexOptions.Singleline).Value;

        decimal Read(string mark) => decimal.Parse(StatedFigure(top, "pk-" + mark), System.Globalization.CultureInfo.InvariantCulture);
        decimal Lines(string of, string mark) => LinesOf(page, of).Sum(line => decimal.Parse(StatedFigure(line, "pk-" + mark), System.Globalization.CultureInfo.InvariantCulture));

        // It is the first card of the page, before any list of trades and any other account's.
        Assert.True(page.IndexOf("data-region=\"picker-money\"", StringComparison.Ordinal) < page.IndexOf("data-list=\"open\"", StringComparison.Ordinal));
        Assert.True(page.IndexOf("data-list=\"open\"", StringComparison.Ordinal) < page.IndexOf("data-list=\"waiting\"", StringComparison.Ordinal));
        Assert.True(page.IndexOf("data-list=\"waiting\"", StringComparison.Ordinal) < page.IndexOf("data-list=\"closed\"", StringComparison.Ordinal));
        Assert.True(page.IndexOf("data-list=\"closed\"", StringComparison.Ordinal) < page.IndexOf("data-region=\"picker-statement\"", StringComparison.Ordinal));
        Assert.DoesNotContain("class=\"ap-ver\"", page, StringComparison.Ordinal);

        Assert.Equal(100_000m, Read("started"));
        Assert.Equal(Read("now"), Read("started") + Read("closed") + Read("still"));
        Assert.Equal(Read("now"), Read("cash") + Read("stocks"));

        // 50 cents a share on 99 or 100 shares a trade: from $49.50 to $50 each, over the 18 and over the 6.
        Assert.InRange(Read("closed"), 18 * 49.50m, 18 * 50m);
        Assert.InRange(Read("still"), 6 * 49.50m, 6 * 50m);
        Assert.Matches("<h2 class=\"pk-verdict\" data-summary>It is <span class=\"gain\">up \\$[0-9,]+</span> since 2 Nov</h2>", top);
        Assert.Contains("The trades it has sold made money; the ones it still holds are ahead.", top, StringComparison.Ordinal);
        Assert.Contains("18 sold</span>, 18 of them for a gain", top, StringComparison.Ordinal);

        // The lines drawn beneath it: all six it holds, and the first ten of the 18 it has sold with their total beneath them.
        Assert.Equal(Read("still"), Lines("open", "result"));
        Assert.Equal(Read("stocks"), Lines("open", "worth"));
        Assert.Equal(10, LinesOf(page, "sold").Length);
        Assert.Equal(Read("closed"), Lines("sold", "result") + LinesOf(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?closed=2")), "sold").Sum(line => decimal.Parse(StatedFigure(line, "pk-result"), System.Globalization.CultureInfo.InvariantCulture)));

        // LX, bought at $100.50 on 18 Nov with its stop at $98 and its take-profit at $104, stands on the one bar at the close of $101.
        var held = Assert.Single(LinesOf(page, "open"), line => line.Contains(">LX<", StringComparison.Ordinal));

        Assert.Contains("bought at $100.50", held, StringComparison.Ordinal);
        Assert.Contains("last close $101.00", held, StringComparison.Ordinal);
        Assert.Contains("day 3 of 5", held, StringComparison.Ordinal);
        Assert.Contains("stop fixed", held, StringComparison.Ordinal);
    }

    // LX has no price for 20 Nov, the account's last session, as a stock that left its index has none. Its trade says since when, counts
    // at what it cost, and gives no day of its hold; its own page says the same and no move, and LY beside it reads as before.
    [Fact]
    public async Task AnOpenTradeWithNoPriceOnItsAccountsLastSessionSaysSoAndCountsAtWhatItCost()
    {
        using var store = PickerTabsStore();

        // A stock's page stands on the newest night and reads the closes as they traded, both of which this store leaves out.
        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AX', '2026-11-20', '[]', 0, '{}', '[]');");
        store.Execute("DELETE FROM bar WHERE ticker = 'LX' AND session_date = '2026-11-20'; UPDATE bar SET raw_close = close WHERE raw_close IS NULL;");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades"));
        var frozen = Assert.Single(LinesOf(page, "open"), line => line.Contains(">LX<", StringComparison.Ordinal));
        var priced = Assert.Single(LinesOf(page, "open"), line => line.Contains(">LY<", StringComparison.Ordinal));

        Assert.Contains("bought at $100.50, no new price since 19 Nov, so it counts at what it cost", frozen, StringComparison.Ordinal);
        Assert.DoesNotContain("last close", frozen, StringComparison.Ordinal);
        Assert.DoesNotMatch("day [0-9]+ of", frozen);
        Assert.Contains("last close $101.00", priced, StringComparison.Ordinal);
        Assert.Contains("day 3 of 5", priced, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.NotAddingUp(page));

        async Task<string> PriceOn(string ticker) =>
            Assert.Single(Regex.Matches(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/chart/{ticker}?universe=500")), "<dd data-now>(.*?)</dd>").Select(row => row.Groups[1].Value));

        Assert.Equal("$101.00, the last price stored for it: its account has no newer one, so it counts at what it cost", await PriceOn("LX"));
        Assert.Equal("$101.00 · +0.5% in price since it was bought", await PriceOn("LY"));
    }

    // The picker went from $100,000 on 23 Nov to $101,000 on 1 Dec, when Statistics only began, and $103,020 on 29 Dec: up 3.0% since the
    // first and 2.0% since the second. Statistics only made 4.0% from its own start, random picks 1.0% and the fund lost 1.0% from either.
    // The picker finished 100 DIV, bought at $100 and sold at $103 with 50 cents a share in dividends: $300 and $50. Beside it the S&P 400's
    // account is down $200 and the S&P 600's up $50, so the three together are worth $300,200.
    [Fact]
    public void ThePickerStandsBesideTheEasyAlternativesFromBothTheirFirstDaysAndBesideItsOtherIndexes()
    {
        var (first, began, last) = (new DateOnly(2026, 11, 23), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 29));

        static Core.Paper.PaperStatement Stated(string ticker, decimal sale, decimal dividends)
        {
            var trade = new Core.Paper.StatementTrade(new Core.Cards.PaperTrade(ticker, new DateOnly(2026, 12, 2), 100m, 95m, new DateOnly(2026, 12, 9), sale, null, 1), 100, 10_000m, 100m * sale, false, true) { Dividends = dividends };

            return new(100_000m, 100_000m + trade.Result, 100_000m + trade.Result, [trade]);
        }

        static Web.App.JudgeVersionView Version(Core.Paper.PaperStatement statement, int closed, params (DateOnly, decimal)[] values)
        {
            static Web.App.JudgeHeld HeldOf(Core.Cards.PaperTrade trade) => new(trade.Bought, trade.Buy, trade.Stop, 110m, null, trade.Ended, trade.Sale, null, null) { Shares = 100 };

            return new(
                2, values[0].Item1, values[^1].Item1,
                [.. statement.Trades.Select((one, at) => new Web.App.JudgeCardView(at + 1, statement.Trades.Count, one.Trade.Ticker, null, null, null, "r", 100m, 95m, 110m, null, "1 week", Core.Judge.JudgeMenu.Whole) { Night = new DateOnly(2026, 12, 1), Held = HeldOf(one.Trade) })],
                new Core.Judge.JudgeScoreboard(closed, 0, null, null, 300), values) { Statement = statement };
        }

        string Drawn(int finished, int others)
        {
            // Its first pick that night was LVL, sold two days before DIV for what it cost.
            var made = Stated("DIV", 103m, 50m);
            var level = Stated("LVL", 100m, 0m).Trades[0];
            var record = Version(made with { Trades = [level with { Trade = level.Trade with { Ended = new DateOnly(2026, 12, 7) } }, .. made.Trades] }, finished, (first, 100_000m), (began, 101_000m), (last, 103_020m));
            var view = new Web.App.JudgeView(last, "picked", "GSPC", record.Picks, record.Score, Core.Judge.JudgeScore.NotToldApart, null, [], [new("Picker", []), new("Rules", []), new("Random", [(first, 100_000m), (began, 100_000m), (last, 101_000m)]), new("Fund", [(first, 100_000m), (began, 100_000m), (last, 99_000m)])], [], null, 0)
            {
                Record = record,
                Partner = Version(Stated("PRT", 101m, 0m), others, (began, 100_000m), (last, 104_000m)) with { Variant = "Statistics only" },
                Beside = [new("GSPC", record.Statement, null), new("MID", Stated("MMM", 98m, 0m), null), new("SML", Stated("SSS", 100.5m, 0m), null)],
            };

            return WebUtility.HtmlDecode(new Web.App.SinglePageApp().JudgeTradesRegion(view, new Web.App.JudgeTradesLink("500")));
        }

        var page = Drawn(54, 40);
        var beside = Regex.Match(page, "<table class=\"list-table\" data-alternatives>.*?</table>", RegexOptions.Singleline).Value;

        Assert.Equal(["Since 23 Nov", "Since 1 Dec"], Regex.Matches(beside, "<th class=\"r\">(.*?)</th>").Select(heading => heading.Groups[1].Value));
        Assert.Contains("<p class=\"pk-note\" data-partner-from>Statistics only began on 1 Dec, so the last column counts every account from that day.</p>", page, StringComparison.Ordinal);
        Assert.Empty(Web.Marks.Headings.Past(page).Columns);
        Assert.Equal(
            ["+3.0% +2.0%", "not running yet +4.0%", "+1.0% +1.0%", "-1.0% -1.0%"],
            Blocks(beside, "<tr[^>]*><td>.*?</tr>").Select(row => string.Join(' ', Regex.Matches(row, "<td class=\"r num\">(.*?)</td>").Select(cell => Regex.Replace(cell.Groups[1].Value, "<[^>]+>", string.Empty)))));

        // It says no verdict before 300 picks of each have finished: its own count until it has that many, and then the other's.
        Assert.Contains("Too early to say which is better: 54 of the 300 finished picks a verdict needs.", page, StringComparison.Ordinal);
        Assert.Contains("Too early to say which is better: 299 of the 300 finished picks a verdict needs.", Drawn(300, 299), StringComparison.Ordinal);
        Assert.DoesNotContain("Too early to say which is better", Drawn(300, 300), StringComparison.Ordinal);

        // The newest sale stands first, whichever was picked first. A finished trade got back its sale and its dividends, which is its
        // cost and what it made.
        var finished = LinesOf(page, "sold").ToArray();
        var sold = finished[0];

        Assert.Equal(["DIV", "LVL"], finished.Select(line => Regex.Match(line, "DIV|LVL").Value));
        Assert.Equal(("10000.00", "10350.00", "350.00"), (StatedFigure(sold, "pk-cost"), StatedFigure(sold, "pk-worth"), StatedFigure(sold, "pk-result")));
        Assert.Contains(", with $50 in dividends", sold, StringComparison.Ordinal);

        // The three indexes, and the row of all of them.
        var indexes = Regex.Match(page, "<section class=\"card\" data-region=\"picker-indexes\">.*?</section>", RegexOptions.Singleline).Value;

        Assert.Equal(
            ["GSPC 100350.00 350.00", "MID 99800.00 -200.00", "SML 100050.00 50.00", "all 300200.00 200.00"],
            Blocks(indexes, "<tr[^>]*data-pk-index=\"[^\"]+\".*?</tr>").Select(row => $"{StatedFigure(row, "pk-index")} {StatedFigure(row, "now")} {StatedFigure(row, "made")}"));
        Assert.Contains("Its three accounts side by side", indexes, StringComparison.Ordinal);
    }

    // What came of an account in a sentence, each side read by its rounded dollars: a side under 50 cents came out level.
    [Fact]
    public void WhereAnAccountsGainCameFromIsSaidByItsFinishedAndItsOpenTrades()
    {
        // Ten shares at $100 each, so a trade made what it is worth over $1,000.
        static Core.Paper.StatementTrade Traded(decimal made, bool open) =>
            new(new Core.Cards.PaperTrade("AAA", new DateOnly(2026, 11, 3), 100m, 98m, open ? null : new DateOnly(2026, 11, 9), open ? null : 100m + (made / 10m), null, 1), 10, 1_000m, 1_000m + made, open, true);

        static Core.Paper.PaperStatement Stated(decimal[] sold, decimal[] held)
        {
            var now = 100_000m + sold.Sum() + held.Sum();
            var statement = new Core.Paper.PaperStatement(100_000m, now, now - held.Sum(made => 1_000m + made), [.. sold.Select(made => Traded(made, false)), .. held.Select(made => Traded(made, true))]);

            Assert.True(statement.AddsUp);

            return statement;
        }

        static string Said(decimal[] sold, decimal[] held) => Web.App.SinglePageApp.WhereItCameFrom(Stated(sold, held));

        static string Headed(decimal[] sold, decimal[] held) => Web.App.SinglePageApp.WhatItMade(Stated(sold, held), "2 Nov");

        // The page's one answer above it: ahead, behind, back where it began by its rounded dollars, or nothing bought.
        Assert.Equal("It is <span class=\"gain\">up $1,230</span> since 2 Nov", Headed([1_500m], [-270.4m]));
        Assert.Equal("It is <span class=\"loss\">down $41</span> since 2 Nov", Headed([], [-40.5m]));
        Assert.Equal("It is where it started on 2 Nov", Headed([20m], [-20.4m]));
        Assert.Equal("It has bought nothing yet", Headed([], []));

        Assert.Equal("It has sold nothing yet; the trade it holds is ahead.", Said([], [30m]));
        Assert.Equal("It has sold nothing yet; the trades it holds are behind.", Said([], [30m, -40m]));
        Assert.Equal("The trade it has sold lost money; the one it still holds is level.", Said([-12m], [0.4m]));
        Assert.Equal("The trades it has sold came out level; the ones it still holds are ahead.", Said([20m, -20m], [5m, 6m]));
        Assert.Equal("The trades it has sold made money; it holds nothing now.", Said([20m, -5m], []));
    }
}
