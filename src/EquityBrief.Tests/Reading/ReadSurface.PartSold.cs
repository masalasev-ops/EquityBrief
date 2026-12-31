using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: a trade that has sold part of itself as the pages draw it: the shares sold and left, what the rest is worth, the
// cash its sale paid in, its result over both, the stop the rest stands at and what sells it; and a pick that trails drawn with
// the stop it stands at.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
// see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
public partial class ReadSurface
{
    static string PartSoldRow(string html, string ticker)
    {
        var row = Regex.Match(html, $"<tr[^>]*data-ticker=\"{ticker}\"");

        Assert.True(row.Success, ticker + " is drawn");

        return html[row.Index..html.IndexOf("</tr>", row.Index, StringComparison.Ordinal)];
    }

    static string PartSoldWords(string row) => Regex.Replace(WordsOf(row), @"\s+", " ");

    // A bounce's 100 shares bought at $100 on 1 Oct with their stop at $90, half of them sold at $120 on 5 Oct, the stock at $105
    // on 8 Oct: Accounts and the rule's page draw 50 sold and 50 left, $5,250 held with $6,000 in cash from the sale, $1,250 up on
    // the $10,000 they cost, $1.25 per $1 risked, the rule's page drawing the statement's money and per cent of cost beneath it,
    // the stop at the buy and so nothing at risk, and no price on the rest. WHL, held whole, draws none of it.
    [Fact]
    public void ATradeThatSoldHalfIsDrawnWithItsSharesLeftItsCashAndItsResultOverBoth()
    {
        var half = new PaperTrade("PRT", LeftOutDays[0], 100m, 90m, null, null, null, 1, Listed: new DateOnly(2026, 9, 30)) { Parts = [new PartSale(LeftOutDays[4], 120m, 0.5m, true)], StandsAt = 100m };
        var whole = new PaperTrade("WHL", LeftOutDays[0], 100m, 90m, null, null, null, 2, Listed: new DateOnly(2026, 9, 30), Target: 120m);
        var night = LeftOutDays[^1];
        var source = new PaperAccountSource("list-pullback", SetupFamilies.Pullback, PaperAccountView.Live, "Live", "the live rule", null, false, [(half, null), (whole, null)], LeftOutDays[0]);
        var view = Assert.Single(PaperBooks.Views([source], [], [], AccountSettings.Example, LeftOutDays, night, LeftOutClose, _ => null));
        var page = PaperScreen.Page([source], [view], night, LeftOutDays, LeftOutClose, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, SetupFamilies.Pullback, "SPY", _ => null, settings: AccountSettings.Example);
        var open = WebUtility.HtmlDecode(MarkRenderer.StatementOpen(page));
        var rule = WebUtility.HtmlDecode(new MarkRenderer().RevisionCard(page, view, new PaperLink("500")));

        Assert.Equal((86_000m, 101_750m), (view.Walk!.Cash, view.Walk.Values[^1].Value));

        var stated = PartSoldRow(open, "PRT");

        Assert.Contains("data-shares=\"100\" data-fact=\"shares\">100<span class=\"row-note\" data-half-left>50 sold, 50 left</span>", stated, StringComparison.Ordinal);
        Assert.Contains("$5,250<span class=\"row-note\" data-paid-in=\"6000.00\">and $6,000 in cash from what it sold</span>", stated, StringComparison.Ordinal);
        Assert.Contains("data-result=\"1250.00\"", stated, StringComparison.Ordinal);
        Assert.Contains("+$1,250 +12.5%", PartSoldWords(stated), StringComparison.Ordinal);

        var ruled = PartSoldRow(rule, "PRT");

        Assert.Contains("data-shares=\"100\" data-fact=\"shares\">100<span class=\"row-note\" data-half-left>50 sold, 50 left</span></td><td class=\"r\">-</td>", ruled, StringComparison.Ordinal);
        Assert.Contains("data-half-taken>50 sold on 5 Oct at $120.00, no price on the rest</td>", ruled, StringComparison.Ordinal);
        Assert.Contains("<span class=\"row-note\" data-half-sold>50 sold on 5 Oct at $120.00, 50 left</span>", ruled, StringComparison.Ordinal);
        Assert.Contains("+$1.25 per $1 risked +$1,250 +12.5% of cost, before trading costs, so far", PartSoldWords(ruled), StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num\" data-fact=\"stop\">$100.00</td>", ruled, StringComparison.Ordinal);

        var (kept, keeps) = (PartSoldRow(open, "WHL"), PartSoldRow(rule, "WHL"));

        Assert.DoesNotContain("data-half-left", kept + keeps, StringComparison.Ordinal);
        Assert.DoesNotContain("data-paid-in", kept, StringComparison.Ordinal);
        Assert.Contains("+$500 +5.0%", PartSoldWords(kept), StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num\">$1,000</td>", keeps, StringComparison.Ordinal);
    }

    // The picker's trades tab over a pick bought at $101 with its stop $3 under and half to sell at $107, trailing: held whole its
    // stop has risen to $100 and its 10 shares lose $10 there; with half sold at $107.50 it draws 5 left, when the half sold, a
    // stop of $104 and nothing at risk. On its nights page its plan says the stop has risen and that a fall sells what it holds.
    [Fact]
    public void APickThatTrailsIsDrawnWithTheStopItStandsAtAndTheSharesItStillHolds()
    {
        var listed = new DateOnly(2026, 11, 30);
        JudgeHeld held = new(new DateOnly(2026, 12, 1), 101m, 98m, 107m, 3m, null, null, null, null) { Shares = 10, Left = 10, StandsAt = 100m };
        JudgeCardView Pick(int rank, string ticker, JudgeHeld on) =>
            new(rank, 2, ticker, null, null, null, "r", 100m, 97m, 106m, 3m, "1 week", JudgeMenu.HalfThenGiveUp) { Night = listed, Held = on };

        JudgeCardView[] picks = [Pick(1, "WWW", held), Pick(2, "HHH", held with { Left = 5, StandsAt = 104m, HalfSoldOn = new DateOnly(2026, 12, 8), HalfSale = 107.5m })];
        var record = new JudgeVersionView(2, listed, listed, picks, new JudgeScoreboard(0, 0, null, null, 300), []);
        var view = new JudgeView(listed, "picked", "GSPC", picks, new JudgeScoreboard(0, 0, null, null, 300), JudgeScore.NotToldApart, null, [], [], [], null, 0) { Record = record };
        var link = new JudgeTradesLink("500");
        var rows = LinesOf(WebUtility.HtmlDecode(new SinglePageApp().JudgeTradesRegion(view, link)), "open");

        Assert.Equal(2, rows.Length);

        var whole = Assert.Single(rows, row => row.Contains(">WWW</a>", StringComparison.Ordinal));
        var half = Assert.Single(rows, row => row.Contains(">HHH</a>", StringComparison.Ordinal));

        Assert.Contains("<b data-fact=\"shares\">10 shares</b> bought at $101.00", whole, StringComparison.Ordinal);
        Assert.Contains("stop trails its highest close \u00b7 at risk if sold at its stop $10", whole, StringComparison.Ordinal);
        Assert.Contains("data-pk-cost=\"1010.00\"", whole, StringComparison.Ordinal);
        Assert.Contains("stop <b class=\"loss\" data-fact=\"stop\">$100.00</b>", whole, StringComparison.Ordinal);
        Assert.Contains("take-profit half at <b class=\"gain\" data-fact=\"take-profit\">$107.00</b>", whole, StringComparison.Ordinal);
        Assert.DoesNotContain("data-part-sold", whole, StringComparison.Ordinal);

        // Its stop risen above the $101 it paid, the bar runs from the stop, so it draws no mark for the buy and says where that was.
        Assert.Contains("<b data-fact=\"shares\">10 shares</b> bought at $101.00", half, StringComparison.Ordinal);
        Assert.Contains("<span data-part-sold>half sold 8 Dec at $107.50, 5 left</span>", half, StringComparison.Ordinal);
        Assert.Contains("stop trails its highest close \u00b7 nothing at risk now: its stop has risen above the price it paid", half, StringComparison.Ordinal);
        Assert.Contains("stop <b class=\"loss\" data-fact=\"stop\">$104.00</b>", half, StringComparison.Ordinal);
        Assert.Contains("no take-profit price", half, StringComparison.Ordinal);
        Assert.Contains("bought 1 Dec at a price under its stop now", half, StringComparison.Ordinal);
        Assert.DoesNotContain("ot-buy", half, StringComparison.Ordinal);

        var nights = WebUtility.HtmlDecode(new SinglePageApp().JudgeTradesRegion(view, link with { ByNight = true }));
        var plans = Blocks(nights, "<article class=\"home-idea judge-card\" data-ticker=\"[A-Z]+\">.*?</article>");
        var plan = Assert.Single(plans, card => card.Contains("data-ticker=\"WWW\"", StringComparison.Ordinal));
        var rest = Assert.Single(plans, card => card.Contains("data-ticker=\"HHH\"", StringComparison.Ordinal));

        Assert.Contains("<b class=\"stop\">$100.00</b><span class=\"sale-note judge-stop\">Risen behind its highest close from $98.00, ", plan, StringComparison.Ordinal);
        Assert.Contains("<span>The rest</span><b class=\"aim\">Trails</b><span class=\"sale-note\">From the buy on, its stop rises behind its highest close, $3.00 under it, and never falls. A close under it sells everything it still holds, so a fall before half has sold sells the whole.</span>", plan, StringComparison.Ordinal);
        Assert.Contains("Half sold on Tue 8 Dec at $107.50.", rest, StringComparison.Ordinal);
        Assert.Contains("The half it still holds sells on a close under it.", rest, StringComparison.Ordinal);
        Assert.DoesNotContain("once the first half sells", nights, StringComparison.Ordinal);
    }

    // What the picker's page is handed of a pick of 20 Nov bought at $101 with its stop $3 under and half to sell at $107: on the
    // night of 24 Nov all 99 shares and a stop of $101, $3 behind its highest close; and on the night of 30 Nov, half sold at $109
    // at the open of 27 Nov, the 50 left and a stop of $107 behind a highest close of $110.
    [Fact]
    public void ThePickersPageIsHandedTheSharesATrailingPickStillHoldsAndTheStopItStandsAt()
    {
        var night = new DateOnly(2026, 11, 20);
        (DateOnly Session, double Open, double Close)[] traded = [(night, 100, 100), (new(2026, 11, 23), 101, 102), (new(2026, 11, 24), 103, 104), (new(2026, 11, 25), 105, 108), (new(2026, 11, 27), 109, 110), (new(2026, 11, 30), 109.5, 109)];

        JudgeHeld Held(int through)
        {
            var bars = new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>>(StringComparer.Ordinal) { ["TRL"] = [.. traded.Take(through).Select(one => (one.Session, one.Open, one.Close, one.Close))] };
            var view = JudgeScreen.Build(
                "GSPC",
                [new JudgeRunRow("judge-n", night, "picked", string.Empty, 503, 1, false) { Index = "GSPC" }],
                [new JudgePickRow(night, 1, "GSPC", "TRL", "2 weeks", JudgeMenu.HalfThenGiveUp, "its reason", 100m, 2.0, 97m, 106m, 3m, null, null, null, false) { RunIndex = "GSPC", RunId = "judge-n" }],
                bars, new Dictionary<(string, DateOnly), double>(), new Dictionary<DateOnly, IReadOnlyList<(string, string)>>(), [], [], [], AccountSettings.Example, (_, _, _) => null, draws: 0);

            return Assert.Single(view.Record!.Picks).Held!;
        }

        var (whole, half) = (Held(3), Held(6));

        Assert.Equal((99L, 99L, 98m, 101m, (DateOnly?)null), (whole.Shares!.Value, whole.Left!.Value, whole.Stop!.Value, whole.StandsAt!.Value, whole.HalfSoldOn));
        Assert.Equal((99L, 50L, 98m, 107m, (DateOnly?)new DateOnly(2026, 11, 27)), (half.Shares!.Value, half.Left!.Value, half.Stop!.Value, half.StandsAt!.Value, half.HalfSoldOn));
    }

    // A stock's brief over the trade it is held on, whose listing night stored a target of $110 and a trail of $4: a plan that sold
    // half and names no further price says so and draws neither, one with a price left draws that price, and one whose own sale
    // trails says by how much.
    // see: A trade under a plan trails its stop only where the plan's own sale does, and a stored raised stop is read for no other
    [Fact]
    public void ABriefDrawsAPlansOwnStopAndPriceAndNoneItsListingStored()
    {
        var card = PullbackListed().Card! with { Trail = 4m };
        var held = new BriefHeld(SetupFamilies.Pullback, card, null, BriefNight, 100m) { Planned = true, PlanStop = 100m, PartSold = true };
        (string Stop, string Exit) Said(BriefHeld one)
        {
            var lines = BriefScreen.Of(BriefOf(BriefMember()) with { Held = one }).Panels.SelectMany(panel => panel.Lines).ToArray();

            return (lines.Single(line => line.Key == "stop").Words, lines.Single(line => line.Key == "exit").Words);
        }

        const string Limit = " Otherwise sell at the close 21 trading days after the buy.";

        Assert.Equal(("Sell at the next trading day's open after a day that closes below 100.00.", Management.NoPriceOnTheRest + Limit), Said(held));
        Assert.Equal("Sell at the next trading day's open after a day that closes at or above 126.00." + Limit, Said(held with { PlanTarget = 126m }).Exit);
        Assert.Equal("Sell at the next trading day's open after a day that closes at or above 110.00." + Limit, Said(held with { PartSold = false }).Exit);
        Assert.Contains("raised after each close to that close less 4.00 and never lowered", Said(held with { PlanTrail = 4m }).Stop, StringComparison.Ordinal);
    }

    // PlanTradesStore's M3 again, its plan now selling half at twice its risk and the rest at its time limit: bought at 48.20 on
    // 29 Sep with its stop 3.00 under at 45.20, a close of 55.00 on 30 Sep over the 54.20 its half sells at, so half sold at the
    // open of 1 Oct, 54.80, and the rest stands at 48.20 with no further price. The store keeps none of it, so it is read off the
    // stored sessions: by the plan's trades, by the account and by every page that draws the trade, none of which draws the stop
    // it was bought with, the 58.00 its card took profit at or a stop raised by the 3.00 its listing trails.
    [Fact]
    public async Task ATradeWhosePlanSoldHalfIsReadSoFromTheStoredSessionsByTheAccountAndEveryPage()
    {
        using var store = PlanTradesStore();
        var night = DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture);
        var first = new DateOnly(2026, 10, 1);
        var plan = new PlanOrder("2.22 typical days under the close, 1.5 typical days under the buy, half at 2 times the risk", "2.22 typical days under the close", 48.2, 10, PlanPoints.TypicalStop(1.5), 47, null, 2, null, [], null, null, 63) { TakeProfit = 2, Placing = TakeProfitPlacing.Risk, Half = true };

        store.Execute($"UPDATE index_rule_trade SET plan = '{Doubled(plan.Json())}' WHERE ticker = 'M3' AND session_date = '2026-09-28';");
        store.Execute("UPDATE decision_card SET target = '58' WHERE ticker = 'M3' AND session_date = '2026-09-28';");

        foreach (var (session, open, close) in new[] { ("2026-09-28", "50", "50"), ("2026-09-29", "48.5", "49"), ("2026-09-30", "49.5", "55"), ("2026-10-01", "54.8", "53"), (IndexNight, "53", "52") })
        {
            store.Execute($"INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('M3', '{session}', '{open}', '56', '48', '{close}', '{close}', 1000, 'eod', '{session}T22:00:00Z');");
        }

        var read = new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions());
        var planned = Assert.Single(await read.PlannedTradesAsync("MID", night), row => row.Ticker == "M3");

        Assert.Equal([new PartSale(first, 54.8m, 0.5m, true)], planned.Parts.Sold);
        Assert.Equal((48.2m, (decimal?)null), (PlannedTrades.StopNow(planned)!.Value, PlannedTrades.TakeProfitNow(planned)));

        // On the night of 30 Sep half is set to sell at the next open and none has.
        var before = Assert.Single(await read.PlannedTradesAsync("MID", new DateOnly(2026, 9, 30)), row => row.Ticker == "M3").Parts;

        Assert.Equal((0, 0.5m), (before.Sold.Count, before.Firing));

        var state = (await read.OrderStatusesAsync("MID", night, AccountSettings.Example)).OfFamily("breakout", "M3", new DateOnly(2026, 9, 28))!;
        var shares = state.Shares!.Value;
        var (sold, left) = (shares / 2, shares - (shares / 2));
        var said = FormattableString.Invariant($"{sold:#,0} sold on 1 Oct at $54.80");

        Assert.True(shares > 2);
        Assert.Equal(FormattableString.Invariant($"{said}, {left:#,0} left"), OrderStatuses.SoldSoFar(state.Words));
        Assert.Equal((48.2m, (decimal?)null), (state.Stop!.Value, state.TakeProfit));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Page(string path) => WebUtility.HtmlDecode(await client.GetStringAsync(path));

        // Accounts: the shares left at their close and the cash the half paid in, less its share of the round trip.
        var accounts = PartSoldRow(await Page("/screens/paper/accounts?universe=400"), "M3");

        Assert.Contains(FormattableString.Invariant($"data-half-left>{sold:#,0} sold, {left:#,0} left</span>"), accounts, StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"data-value=\"{left * 52m:0.00}\""), accounts, StringComparison.Ordinal);
        Assert.InRange(decimal.Parse(Regex.Match(accounts, "data-paid-in=\"([0-9.]+)\"").Groups[1].Value, CultureInfo.InvariantCulture), sold * 54.5m, sold * 54.8m);

        // The rule's page: the stop at the buy, what sold in its take-profit's place and the shares left.
        var rule = PartSoldRow(await Page("/screens/paper/rule/breakout?universe=400"), "M3");

        Assert.Contains("<td class=\"r num\" data-fact=\"stop\">$48.20</td>", rule, StringComparison.Ordinal);
        Assert.Contains($"{said}, no price on the rest", rule, StringComparison.Ordinal);

        // The stock's page and its chart's.
        var held = Assert.Single(Blocks(await Page($"/screens/name/M3/{IndexNight}"), "<section class=\"held-card\".*?</section>"));

        Assert.Contains("<dt>Stop</dt><dd>sells at the next open after a close below 48.20</dd>", held, StringComparison.Ordinal);
        Assert.Contains($"<dt>Target</dt><dd>{said}, no price on the rest</dd>", held, StringComparison.Ordinal);

        var brief = Assert.Single(Blocks(await Page("/screens/chart/M3?universe=400"), "<div class=\"brief-read\".*?class=\"brief-chips\">"));

        Assert.Contains("Sell at the next trading day's open after a day that closes below 48.20.", brief, StringComparison.Ordinal);
        Assert.Contains(Management.NoPriceOnTheRest, brief, StringComparison.Ordinal);
        Assert.All([held, brief], page => Assert.DoesNotContain("58.00", page, StringComparison.Ordinal));
        Assert.DoesNotContain("raised from", await Page("/screens/paper?universe=400"), StringComparison.Ordinal);
    }

    // What a closed pick made in dollars counts each share at the price it sold at: 11 bought at $100, 5 sold at $110 and 6 at
    // $102, $62 where the middle of the two prices over all 11 would say $66.
    [Fact]
    public void AClosedPicksDollarsCountEachShareAtThePriceItSoldAt()
    {
        var sold = new JudgeHeld(new DateOnly(2026, 12, 1), 100m, 97m, 106m, 3m, new DateOnly(2026, 12, 10), 106m, 2.0, null) { Shares = 11, HalfSoldOn = new DateOnly(2026, 12, 8), HalfSale = 110m, RestSale = 102m };

        Assert.Equal((62m, 33m), (sold.Dollars, sold.Risk));
        Assert.Equal(66m, (sold with { HalfSoldOn = null, HalfSale = null, RestSale = null }).Dollars);
    }

    // The box of the trade a stock is held on, over an account holding 10 of 20 shares once half sold at $530: what it has sold,
    // the stop the rest stands at, no price on it and no reward against a risk its plan no longer carries; and the stock's plans
    // count the half at its own price, $447.06 a share at a close of $460 where the 10 left alone would read $460.
    [Fact]
    public void TheHeldBoxAndAStocksPlansCountThePartItHasSold()
    {
        var family = DriftRule.Name;
        var listed = new DateOnly(2026, 10, 26);
        var own = new OrderStatus("GSPC", SetupNames.WhoOf(family, "S&P 500"), "ROP", listed, OrderStatus.Bought) { Family = family, BoughtOn = new DateOnly(2026, 10, 27), Paid = 434.12m, Shares = 20, Stop = 434.12m, HalfSold = "; 10 sold on 5 Nov at $530.00, 10 left" };
        string Box(OrderStatus state) => WebUtility.HtmlDecode(new MarkRenderer().HeldCard(NameScreen.HeldOf(null, [RopHeldPick()], [RopHeldCardRow()], [], states: [state])!));
        var drawn = Box(own);

        Assert.Contains("<dt>Target</dt><dd>10 sold on 5 Nov at $530.00, no price on the rest</dd>", drawn, StringComparison.Ordinal);
        Assert.Contains("<dt>Sold so far</dt><dd>10 sold on 5 Nov at $530.00, 10 left</dd>", drawn, StringComparison.Ordinal);
        Assert.Contains("below 434.12</dd>", drawn, StringComparison.Ordinal);
        Assert.Contains("<dt>Reward to risk planned at the close</dt><dd>not stated, part of it has sold</dd>", drawn, StringComparison.Ordinal);
        Assert.Contains("<dt>Reward to risk at the fill</dt><dd>not stated, part of it has sold</dd>", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("Sold so far", Box(own with { HalfSold = null, TakeProfit = 529.64m, Stop = 406.46m }), StringComparison.Ordinal);

        StockPlanView Planned(OrderStatus state) => Assert.Single(StockPlans.Of("ROP", new OrderStatusBook(new DateOnly(2026, 11, 6), true, [state]), 460m, [], null, null, _ => null, "500").Every);

        Assert.Equal((495 / 434.12) - 1, Planned(own).SoFar!.Value, 6);
        Assert.Equal((460 / 434.12) - 1, Planned(own with { HalfSold = null }).SoFar!.Value, 6);
    }
}
