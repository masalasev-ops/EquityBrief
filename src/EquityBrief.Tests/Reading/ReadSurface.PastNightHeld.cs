using System.Net;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A past night's page draws a stock met again as its order or trade stood that night: an order that night still waited is never
// said to be bought or ended because a later session bought it or ended it.
// see: Home shows a past night's picks as they were listed with what has happened since, and tonight's as before
// see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
public partial class ReadSurface
{
    // M2's order of 30 Sep, at 47.50 for 10 sessions, waits on the night of 2 Oct, on which the breakout's rules met M2 again. It
    // is then bought on 5 Oct, or runs out on 14 Oct, or is cancelled with its revision on 6 Oct; whichever came, and whether
    // the night stored its card as met again or as a new pick, the pages of 2 Oct say its order of 30 Sep still waits.
    [Theory]
    [InlineData(true, "'2026-10-05', '47.5', NULL, '2026-10-05T21:00:00Z'")]
    [InlineData(false, "'2026-10-05', '47.5', NULL, '2026-10-05T21:00:00Z'")]
    [InlineData(true, "NULL, NULL, 'not filled, no trade', '2026-10-14T21:00:00Z'")]
    [InlineData(false, "NULL, NULL, 'not filled, no trade', '2026-10-14T21:00:00Z'")]
    [InlineData(true, "NULL, NULL, 'cancelled: its revision was replaced on 6 Oct', '2026-10-06T21:00:00Z'")]
    public async Task APastNightsPagesSayAStockMetAgainIsStillWaitingWhateverALaterSessionDidWithItsOrder(bool storedAsMetAgain, string later)
    {
        using var store = PlanTradesStore();

        var plan = Doubled(new PlanOrder("2.22 typical days under the close, 1.5 typical days under the buy, the rule's sale", "2.22 typical days under the close", 46.9, 5, PlanPoints.TypicalStop(1.5), 47, null, 2, null, [], 3, null, 63).Json());
        var held = storedAsMetAgain ? "'{\"family\":\"breakout\",\"night\":\"2026-09-30\",\"index\":\"MID\"}'" : "NULL";

        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZ', '2026-10-05', '[]', 0, '{}', '[]');");
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan, held_again) VALUES " +
            $"('MID', '{IndexNight}', 'breakout', 'M2', 2, '50', '47', NULL, 'The breakout on the S&P 400', '{{}}', '[]', NULL, 63, '3', '{plan}', {held});");
        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, reason, filled_at) " +
            $"SELECT 'index_rule_trade', 'MID', candidate, 'M2', session_date, {later} FROM index_rule_trade WHERE ticker = 'M2' AND session_date = '2026-09-30';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var plans = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400&plan=M2"));
        var home = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/home/{IndexNight}?universe=400"));

        Assert.Contains("<b class=\"sp-t\">M2</b><span class=\"sp-why\">order of 30 Sep still waits</span>", plans, StringComparison.Ordinal);
        Assert.Contains("M2 met the breakout rules again tonight. Breakout placed its order on 30 Sep and it has not been filled, so paper trading places no second one.", plans, StringComparison.Ordinal);
        Assert.Contains("data-plan=\"M2\" data-g=\"waiting\" data-family=\"breakout\"", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("data-plan=\"M2\" data-g=\"held\"", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("data-plan=\"M2\" data-g=\"new\"", plans, StringComparison.Ordinal);
        Assert.Contains("data-family=\"breakout\" data-ticker=\"M2\" data-again=\"true\" data-listed=\"2026-09-30\"", home, StringComparison.Ordinal);

        foreach (var page in new[] { plans, home })
        {
            Assert.DoesNotContain("5 Oct at", page, StringComparison.Ordinal);
            Assert.DoesNotContain("bought it on 5 Oct", page, StringComparison.Ordinal);
            Assert.DoesNotContain("eld since 5 Oct", page, StringComparison.Ordinal);
            Assert.DoesNotContain("bought 5 Oct", page, StringComparison.Ordinal);
            Assert.DoesNotContain(HeldAgainView.EndedLabel, page, StringComparison.Ordinal);
            Assert.DoesNotContain("its order bought nothing", page, StringComparison.Ordinal);
        }
    }

    // An order of 20 Nov at $50 for 5 sessions, its last 30 Nov with Thanksgiving out, which ended unfilled: waiting on every
    // night to 27 Nov and ended from its last, whenever its fill was worked again after. One cancelled with its revision on 25
    // Nov waited to 24 Nov alone, one a fill step ended on 24 Nov to 23 Nov, and one whose levels set no price on no night.
    [Fact]
    public void AnOrderThatEndedUnfilledReadsAsWaitingOnEachNightBeforeItEnded()
    {
        var ran = AgreeOrder("pullback", "RAN", new(2026, 11, 20), 50, notFilled: true);

        ran = ran with { Order = ran.Order with { Window = 5 }, Why = "not filled, no trade", WhyOn = new DateOnly(2026, 11, 30) };

        PlannedTradeRow[] rows =
        [
            ran,
            ran with { Ticker = "AGAIN", WhyOn = new DateOnly(2026, 12, 8) },
            ran with { Ticker = "CUT", Why = "cancelled: its revision was replaced on 25 Nov", WhyOn = new DateOnly(2026, 11, 30) },
            ran with { Ticker = "GAP", Why = "it opened under its stop", WhyOn = new DateOnly(2026, 11, 24) },
            ran with { Ticker = "NONE", Order = ran.Order with { Level = null }, Why = "no price", WhyOn = new DateOnly(2026, 11, 30) },
        ];

        string[] Waiting(int month, int day) =>
            [.. rows.Select(row => PlannedTrades.AsOf(row, new DateOnly(2026, month, day))).Where(PlannedTrades.IsWaiting).Select(row => row.Ticker).Order(StringComparer.Ordinal)];

        Assert.Equal(["AGAIN", "CUT", "GAP", "RAN"], Waiting(11, 23));
        Assert.Equal(["AGAIN", "CUT", "RAN"], Waiting(11, 24));
        Assert.Equal(["AGAIN", "RAN"], Waiting(11, 25));
        Assert.Equal(["AGAIN", "RAN"], Waiting(11, 27));
        Assert.Empty(Waiting(11, 30));
        Assert.Equal("not filled, no trade", PlannedTrades.AsOf(ran, new DateOnly(2026, 11, 30)).Why);
    }
}
