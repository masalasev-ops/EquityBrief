using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Cards;

namespace EquityBrief.Tests.Reading;

// read-surface, what a review found wrong on a stock's card: whose stop a note names, whose close a waiting order's
// distance is read from, which trade a stock met again is drawn on and to what day it is held, and what a card says of a price its
// order did not hold on the night drawn.
public partial class ReadSurface
{
    const string DayAfterTheSwitch = "2026-10-05";

    static Task StoreCards(TemporaryStore store, string run = "cards") =>
        new DecisionCards(new WaitedClock(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero)), store.DatabaseFile).RunAsync(run);

    // The breakout's order as its plan places it at a level for a count of trading days, a typical day being $2.00 and its stop 1.5
    // of them under the buy.
    static PlanOrder BreakoutOrder(double level, int window) =>
        new("2.22 typical days under the close, 1.5 typical days under the buy, the rule's sale", "2.22 typical days under the close", level, window, PlanPoints.TypicalStop(1.5), 47, null, 2, null, [], 3, null, 63);

    // The S&P 500's pullback bought HELD on 2 Oct at $98.50 on its pick of 1 Oct, with a stop at $94.00, a take-profit at $106.00 and
    // 63 trading days to run, and its rules met HELD again on the night of 2 Oct.
    static async Task<TemporaryStore> HeldMetAgainStore()
    {
        const string Live = FamilyRecords.LivePrefix + "S&P 500 pullback rule";

        var store = await FamilyPagesStore();

        store.Execute(
            "INSERT INTO family_trade (candidate, ticker, session_date, family, place, entry, stop, target, risk_moves, reward_to_risk, cap, ended_on, result, benchmark, members) VALUES " +
            $"('{Live}', 'HELD', '2026-10-01', 'pullback', 1, '98', '94', '106', 2.0, 2.0, 63, NULL, NULL, NULL, NULL);");
        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, filled_at) VALUES " +
            $"('family_trade', 'GSPC', '{Live}', 'HELD', '2026-10-01', '2026-10-02', '98.5', '2026-10-02T23:00:00Z');");
        await StoreCards(store, "cards-held-again");

        return store;
    }

    // Worked by hand: the pullback's rule stops F3 at $96.00, and its plan buys it at $97.00 with a stop 3 typical days of $2.00 under
    // that, $91.00. The way in F3's own levels give stops at $94.00. The note beneath that way in, on Plans and on the stock's page,
    // and the entry check's line on the gap from $90.00 to $95.00 name the plan's $91.00, inside the gap, and never the rule's stop.
    // Under a card no order was placed on, the note names the way in's stop and no trade's.
    // see: A card labels the rule's checks and the plan it trades apart, each with its own figures and its own reward against risk
    [Fact]
    public async Task ANoteAndTheEntryCheckNameTheStopOfThePlanAPickTradesAndNotItsRulesOwn()
    {
        using var store = await FamilyPagesStore();

        await StoreCards(store);
        store.Execute(
            "INSERT INTO ladder (ticker, as_of, trend_state, plan) VALUES " +
            $"('F3', '{TheSwitch}', 'uptrend', '{{\"tranches\":[{{\"lowEdge\":\"95.5\",\"highEdge\":\"97.25\",\"condition\":\"ReachesTheZone\",\"stop\":\"94\"}}],\"exits\":[{{\"lowEdge\":\"110\",\"highEdge\":\"112\",\"traded\":true,\"trailing\":false,\"fraction\":\"1/1\",\"reason\":null}}],\"invalidation\":\"94\",\"events\":[],\"arithmetic\":{{\"absent\":\"No sizing is stored for it.\"}},\"earningsRule\":[]}}');");
        store.Execute(
            "INSERT INTO level (ticker, as_of, low_edge, high_edge, role, immediate, strength, has_non_average_anchor, members) VALUES " +
            $"('F3', '{TheSwitch}', '95.5', '97.25', 'support', 1, 3, 1, '[]'), ('F3', '{TheSwitch}', '110', '112', 'resistance', 1, 2, 1, '[]');");
        PickBar(store, "F3", TheSwitch, "100");
        store.Execute(
            "UPDATE decision_card SET plan = '"
            + Doubled(new PlanOrder($"1.5 typical days under the close within 20 sessions, {PlanPoints.TypicalStop(3)}, {PlanPoints.RuleSale}", "1.5 typical days under the close", 97, 20, PlanPoints.TypicalStop(3), 96, null, 2, 110, [], null, null, 63).Json())
            + "' WHERE ticker = 'F3';");
        store.Execute(
            "INSERT INTO entry_reading (ticker, session_date, close, stretch_percent, typical_day, gap_high, gap_low, highest_since, wait_low, wait_high, wait_stop, wait_exit, wait_reward, zone_days, run_id) VALUES " +
            $"('F3', '{TheSwitch}', '100', 9.5, 2, '90', '95', '2024-08-20', '95.5', '97.25', '94', '110', 5.5, 1.4, 'r');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var plan = PlanArticle(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?plan=F3")), "new", "F3");
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/F3"));

        foreach (var drawn in new[] { plan, page })
        {
            Assert.Contains("Its stop, 94.00, is its own: the pullback's trade is sold on a close below 91.00.", drawn, StringComparison.Ordinal);
            Assert.DoesNotContain("sold on a close below 96.00", drawn, StringComparison.Ordinal);
        }

        Assert.Contains("a gap of $5.00. The pullback rule's stop is $91.00, 3.0 typical days under the buy. A fall back into the gap would reach it.", page, StringComparison.Ordinal);
        Assert.Equal("Its stop, 54.70, is its own.", PlanWords.OwnStops([54.7m], 138.05m, null));
    }

    // Worked by hand: the breakout's order of 30 Sep waits for M2 at $47.50. M2 closed that night at $52.00 and on the page's night,
    // 2 Oct, at $50.00, so it must fall $2.50 of $50.00, 5.0%, where the placing night's close would say 8.7%. The order lives 10
    // trading days from 30 Sep, and every check beneath it is said to be of that night.
    // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
    [Fact]
    public async Task AWaitingOrdersPlanReadsThePagesOwnCloseAndSaysWhichNightItsChecksAreOf()
    {
        using var store = PlanTradesStore();

        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan) VALUES " +
            "('MID', '2026-09-30', 'breakout', 'M2', 1, '52', '49', NULL, 'The breakout on the S&P 400', '{}', " +
            "'[{\"line\":1,\"name\":\"Trend and strength\",\"verdict\":\"pass\",\"words\":\"Passed every step: closed above its 200-day average, 52.00 above 45.00.\"}]', " +
            $"NULL, 63, '3', '{Doubled(BreakoutOrder(47.5, 10).Json())}');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var plan = PlanArticle(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400&plan=M2")), "waiting", "M2");
        var falls = Regex.Matches(plan, "Needs to fall (?<by>[0-9.]+%) from its last close of \\$(?<close>[0-9.]+) to reach its buy price of \\$(?<buy>[0-9.]+)\\.").Select(match => $"{match.Groups["by"].Value} {match.Groups["close"].Value} {match.Groups["buy"].Value}").ToArray();

        Assert.Equal(["5.0% 50.00 47.50", "5.0% 50.00 47.50"], falls);
        Assert.Contains("within 10 trading days of 30 Sep", plan, StringComparison.Ordinal);
        Assert.Contains("The rule's checks on the night of 30 Sep 2026, when its order was placed, each against its floor.", plan, StringComparison.Ordinal);
        Assert.Contains("The rule's checks, at the close of 30 Sep", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("The rule's checks at tonight's close", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("The rule's checks, at tonight's close", plan, StringComparison.Ordinal);
    }

    // Worked by hand: HELD's trade was bought on Friday 2 Oct and is held for 63 trading days, that day its first: 20 more in October,
    // 20 in November without Thanksgiving's and 22 in December without Christmas's make the 63rd Thursday 31 Dec. Counted from the
    // night after which nothing buys it, the last day would be Monday 4 Jan. The card of the night its rules met it again draws that
    // trade, at the price paid and with its own exits, and states no order.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    [Fact]
    public async Task AStockMetAgainWhileItsTradeIsOpenDrawsThatTradeHeldFromItsBuyAndNoOrder()
    {
        using var store = await HeldMetAgainStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var plan = PlanArticle(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?plan=HELD")), "held", "HELD");
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/HELD"));

        foreach (var drawn in new[] { PlainText(plan), PlainText(page) })
        {
            Assert.Contains("Bought at 98.50 on 2 Oct 2026", drawn, StringComparison.Ordinal);
            Assert.Contains("Otherwise sell after 63 trading days about 31 Dec 2026", drawn, StringComparison.Ordinal);
            Assert.Contains("The trade below was bought on 2 Oct at 98.50 and sells by its own stop and take-profit.", drawn, StringComparison.Ordinal);
            Assert.DoesNotContain("4 Jan", drawn, StringComparison.Ordinal);
            Assert.DoesNotMatch("Buy at the next open|Buy if it dips|Not bought unless|The buy waits", drawn);
        }

        Assert.Contains("Bought on 2 Oct at $98.50. Tonight's close was $100.00. It is sold by its own exits; nothing buys it again until that trade ends.", PlainText(plan), StringComparison.Ordinal);
        Assert.Contains("HELD met the pullback rules again on 2 Oct 2026. The pullback bought it on 2 Oct 2026 at 98.50 and still holds it, so nothing buys it again until that trade ends.", page, StringComparison.Ordinal);
    }

    // Worked by hand: the breakout's rules met M2 again on 2 Oct, on a plan that would buy at $46.90, while its order of 30 Sep still
    // waits at $47.50 with its stop at $44.50. The stock's page draws the order that waits, names no last day for a trade not bought
    // yet, and never the plan no order was placed on.
    [Fact]
    public async Task AStockMetAgainWhileItsOrderWaitsDrawsTheOrderThatWaitsAndNamesNoLastDay()
    {
        using var store = PlanTradesStore();

        MetAgainCard(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/M2?universe=400"));
        var plan = PlainText(Assert.Single(Blocks(page, "<section class=\"card-plan\".*?</section>")));

        Assert.Contains("M2 met the breakout rules again on 2 Oct 2026. The breakout's order of 30 Sep 2026, to buy if the price dips to about 47.50, still waits, so no second one was placed.", page, StringComparison.Ordinal);
        Assert.Contains("Buy if it dips to about 47.50 within 10 trading days of 30 Sep", plan, StringComparison.Ordinal);
        Assert.Contains("Sell if it falls to $44.50", plan, StringComparison.Ordinal);
        Assert.Contains("Otherwise sell after 63 trading days counted from the day it buys", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("46.90", page, StringComparison.Ordinal);
    }

    // Worked by hand: strong earnings' list has held UP since its pick of 27 Oct, and its account bought none of it, having no cash
    // free on the 28th. The bounce's rules met UP again on 4 Nov on a plan of their own. No trade and no order stands behind that
    // card, so it says so with the account's reason and states no price to buy or sell at, no size and no last day.
    // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
    [Fact]
    public void AStockItsStrategysListHoldsAndItsAccountNeverBoughtDrawsNoPlanAndSaysWhy()
    {
        var listed = new DateOnly(2026, 10, 27);
        var row = new DecisionCardRow("GSPC", EntryNight, "pullback", "UP", 0, 104m, 100m, 112m, "the pullback rule", "{}", "[]", null, Cap: 20)
        {
            Plan = new PlanOrder("the next open, the rule's stop, the rule's sale", "the next open", null, 1, PlanPoints.RuleStop, 100, null, 2, 112, [], null, null, 20).Json(),
            HeldAgain = "{\"family\":\"drift\",\"night\":\"2026-10-27\",\"index\":\"GSPC\"}",
            HeldTrade = new HeldTradeFigures(105.39m, new DateOnly(2026, 10, 28), 99m, 120m),
        };
        var refused = new OrderStatus("GSPC", SetupNames.WhoOf("drift", "S&P 500"), "UP", listed, OrderStatus.NotBought) { Family = "drift", On = new DateOnly(2026, 10, 28), Reason = PaperAccount.UnderTheCash };
        var view = CardScreen.View(row, CardContext.None with { Held = ("GSPC", new OrderStatusBook(EntryNight, true, [refused])) });
        var card = PlainText(new MarkRenderer().DecisionCard(view));

        Assert.True(view.Unplaced);
        Assert.Equal((null, null, null, null, null), (view.Trade, view.Waits, view.Stop, view.Target, view.Buys));
        Assert.Contains("its account's order of that night bought nothing: " + PaperAccount.UnderTheCash + ". No order waits for it.", card, StringComparison.Ordinal);
        Assert.Contains("No order was placed for it tonight, so no plan is drawn.", card, StringComparison.Ordinal);
        Assert.DoesNotMatch("105\\.39|Bought at|Buy at the next open|What could go wrong|Otherwise sell after", card);
        Assert.False(view.HeldAgain!.OnPlans);

        // The same card on a page handed the account's own open trade draws that trade.
        var held = refused with { Kind = OrderStatus.Bought, Reason = null, BoughtOn = new DateOnly(2026, 10, 28), Paid = 105.39m, On = new DateOnly(2026, 10, 28), Stop = 99m, TakeProfit = 120m };
        var bought = CardScreen.View(row, CardContext.None with { Held = ("GSPC", new OrderStatusBook(EntryNight, true, [held])) });

        Assert.Equal((105.39m, 99m, 120m, false), (bought.Buys, bought.Stop, bought.Target, bought.Unplaced));
    }

    // Worked by hand: strong earnings' order in UP of 27 Oct still waits at $90.00, its stop $3.00 under it, when the bounce's rules meet
    // the stock again on 4 Nov. The card draws that order at the size strong earnings' own account of $50,000 buys, 55 shares, a tenth of
    // it, and not at the 111 the bounce's $100,000 would.
    // see: Every page gives an order the shares its strategy's own account buys
    [Fact]
    public void AnOrderOfAnotherStrategyThatWaitsBehindACardIsSizedOnThatStrategysOwnAccount()
    {
        var listed = new DateOnly(2026, 10, 27);
        var row = new DecisionCardRow("GSPC", EntryNight, "pullback", "UP", 0, 104m, 100m, 112m, "the pullback rule", "{}", "[]", null, Cap: 20)
        {
            Plan = new PlanOrder("the next open, the rule's stop, the rule's sale", "the next open", null, 1, PlanPoints.RuleStop, 100, null, 2, 112, [], null, null, 20).Json(),
            HeldAgain = "{\"family\":\"drift\",\"night\":\"2026-10-27\",\"index\":\"GSPC\"}",
            Planned = [new PlannedTradeRow("the live drift", "GSPC", "drift", "UP", listed, 1, 94.44m, 87m, null, null, 63, BreakoutOrder(90, 20), null, null, false, null, null, null)],
        };
        var waiting = new OrderStatus("GSPC", SetupNames.WhoOf("drift", "S&P 500"), "UP", listed, OrderStatus.Waiting) { Family = "drift", Price = 90m, Stop = 87m };
        var accounts = new RuleAccounts(AccountSettings.Example, new Dictionary<string, decimal>(StringComparer.Ordinal) { ["pullback"] = 100_000m, ["drift"] = 50_000m });
        var view = CardScreen.View(row, CardContext.None with { Held = ("GSPC", new OrderStatusBook(EntryNight, true, [waiting])), Accounts = accounts });

        Assert.Equal((waiting, 55L, 4_950m, 0.099m), (view.Waits, view.Money!.Shares, view.Money.Value, view.Money.ShareOfAccount));
    }

    // Worked by hand: an account bought UP on 28 Oct at $105.39 on an order placed under no plan, with its stop at $99.00 and its
    // take-profit at $120.00: $14.61 up for $6.39 down, 2.29 times its risk and no multiple a plan placed. The plan of the night its
    // rules met it again takes profit at $116.00, three times the $4.00 from that night's close of $104.00 to its stop, on the whole or
    // on half, and nothing of it is said of the trade.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATradePlacedUnderNoPlanIsNeverSaidToTakeItsProfitAsTheNightItMetTheRulesAgainWould(bool half)
    {
        var bought = new DateOnly(2026, 10, 28);
        var row = new DecisionCardRow("GSPC", EntryNight, "pullback", "UP", 0, 104m, 100m, null, "the pullback rule", "{}", "[]", null, Cap: 20)
        {
            Plan = (new PlanOrder("the next open, the rule's stop, the rule's sale", "the next open", null, 1, PlanPoints.RuleStop, 100, null, 2, null, [], null, null, 20) { TakeProfit = 3, Half = half, Placing = TakeProfitPlacing.Risk }).Json(),
        };
        var tonight = CardScreen.View(row, CardContext.None).TakeProfit!;

        Assert.Equal((116m, half ? null : 3d, half), (tonight.Price, tonight.Multiple, tonight.Steps is not null));

        var trade = new OrderStatus("GSPC", SetupNames.WhoOf("pullback", "S&P 500"), "UP", new DateOnly(2026, 10, 27), OrderStatus.Bought) { Family = "pullback", BoughtOn = bought, Paid = 105.39m, On = bought, Stop = 99m, TakeProfit = 120m };
        var again = row with { HeldAgain = "{\"family\":\"pullback\",\"night\":\"2026-10-27\",\"index\":\"GSPC\"}" };
        var view = CardScreen.View(again, CardContext.None with { Held = ("GSPC", new OrderStatusBook(EntryNight, true, [trade])) });
        var card = PlainText(new MarkRenderer().DecisionCard(view));

        Assert.Equal((120m, null, null), (view.TakeProfit!.Price, view.TakeProfit.Multiple, view.TakeProfit.Line));
        Assert.Contains("a reward of 2.29 times its risk", card, StringComparison.Ordinal);
        Assert.DoesNotMatch("[0-9] times the risk|[Hh]alf|116\\.00", card);
    }

    // A run that has written since, as the pages read it off the run log: they work the accounts again after it.
    static void WrittenSince(TemporaryStore store, string run) =>
        store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('{run}', 'fill', '2026-10-06T23:30:00Z', '2026-10-06T23:31:00Z', 'ok', 1, 0, 0, '0', '');");

    // The S&P 400's breakout account bought M3 on 29 Sep at $48.20 on its pick of 28 Sep, and a background version of the rule bought
    // it on 1 Oct at $49.10 on its own pick of 30 Sep. The rules met M3 again on 2 Oct, and that night's mark names the pick of 30 Sep.
    static void MetAgainOnAnothersBuy(TemporaryStore store)
    {
        var plan = Doubled(BreakoutOrder(49.1, 10).Json());

        store.Execute(
            "INSERT INTO index_rule_trade (candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk, plan) VALUES " +
            $"('a wider breakout', 'MID', 'breakout', 'M3', '2026-09-30', 1, '50', '47', NULL, '3', 63, 1.5, NULL, '{plan}');");
        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, filled_at) VALUES " +
            "('index_rule_trade', 'MID', 'a wider breakout', 'M3', '2026-09-30', '2026-10-01', '49.1', '2026-10-01T21:00:00Z');");
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan, held_again) VALUES " +
            $"('MID', '{IndexNight}', 'breakout', 'M3', 0, '50', '47', NULL, 'The breakout on the S&P 400', '{{}}', '[]', NULL, 63, '3', '{plan}', '{{\"family\":\"breakout\",\"night\":\"2026-09-30\",\"index\":\"MID\"}}');");
    }

    // The account's trade in M3 closed under its stop and sold on 6 Oct at $44.00.
    static void SoldSince(TemporaryStore store)
    {
        const string Trade = "ticker = 'M3' AND session_date = '2026-09-28'";

        store.Execute($"UPDATE index_rule_trade SET ended_on = '2026-10-06', result = -1.4, benchmark = 0.1, members = 5 WHERE {Trade};");
        store.Execute($"UPDATE trade_fill SET sold_on = '2026-10-06', sale = '44', result = -1.4, benchmark = 0.1, members = 5, edge = -1.5 WHERE source = 'index_rule_trade' AND {Trade};");
        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '2026-10-06', '[]', 0, '[]', '[]');");
        PickBar(store, "M3", "2026-10-06", "44");
        WrittenSince(store, "the night of 6 Oct");
    }

    // Worked by hand over those two buys: the page of 2 Oct draws one, the account's own of 29 Sep at $48.20 with its stop $3.00
    // under it, on Plans and on Home alike, while the trade is open and after it has sold on 6 Oct. It is held for 63 trading days
    // from its buy: 2 in September, 22 in October, 20 in November without Thanksgiving's, and 19 in December without Christmas's end
    // on Monday 28 Dec.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    [Fact]
    public async Task AHoldingsBuyIsReadOffItsAccountsOwnTradeWhetherHeldOrSoldSince()
    {
        using var store = PlanTradesStore();

        MetAgainOnAnothersBuy(store);

        async Task DrawsItsAccountsBuy()
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            var plan = PlainText(PlanArticle(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400&plan=M3")), "held", "M3"));
            var home = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/home/{IndexNight}?universe=400"));

            Assert.Contains("Bought on 29 Sep at $48.20.", plan, StringComparison.Ordinal);
            Assert.Contains("Bought at $48.20 on 29 Sep", plan, StringComparison.Ordinal);
            Assert.Contains("Sell if it closes below $45.20", plan, StringComparison.Ordinal);
            Assert.Contains("Otherwise sell after 63 trading days about 28 Dec", plan, StringComparison.Ordinal);
            Assert.DoesNotMatch("49\\.10|1 Oct|not stored", plan);
            Assert.Contains("data-ticker=\"M3\" data-family=\"breakout\" data-held-by=\"breakout\" data-bought=\"true\"", home, StringComparison.Ordinal);
            Assert.Contains("Breakout, bought 29 Sep", home, StringComparison.Ordinal);
        }

        await DrawsItsAccountsBuy();
        SoldSince(store);
        await DrawsItsAccountsBuy();
    }

    // Worked by hand: the S&P 400's heavyweights bought M2 at the reshuffle of 2 Oct at $50.00 with a stop at $47.00 and a take-profit
    // 3 times that $3.00 above, $59.00. The page of the next night, 5 Oct, draws those prices on its card, says its checks are of the
    // night it was picked, and never says that nothing sells it. A holding with neither price says that nothing sells it at one.
    // see: One function states how an account sells and every page states an exit by it
    [Fact]
    public async Task AHeavyweightsCardSaysNothingSellsItOnlyWhereNoPriceDoesAndNamesTheNightItWasPicked()
    {
        const string Nothing = "nothing sells it at a price set in advance";

        using var store = UniversesStore();

        await StoreCards(store);
        store.Execute($"UPDATE index_heavyweight_holding SET stop = '47', take_profit = '59', take_profit_from = 'risk 3', through = '{DayAfterTheSwitch}', growth = 1.04 WHERE ticker = 'M2';");
        store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '{DayAfterTheSwitch}', '[]', 0, '[]', '[]');");
        store.Execute($"INSERT INTO index_family_night (index_code, session_date, members, breadth, market_open, settings, rebalanced) SELECT index_code, '{DayAfterTheSwitch}', members, breadth, market_open, settings, 0 FROM index_family_night WHERE session_date = '{IndexNight}';");
        PickBar(store, "M2", DayAfterTheSwitch, "52");

        async Task<string> PlanDrawn()
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            return PlanArticle(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{DayAfterTheSwitch}?universe=400&plan=M2")), "held", "M2");
        }

        var plan = await PlanDrawn();
        var said = PlainText(plan);

        Assert.Contains("Bought at $50.00 on 2 Oct", said, StringComparison.Ordinal);
        Assert.Contains("Sell if it closes below $47.00", said, StringComparison.Ordinal);
        Assert.Contains("Take profit at $59.00", said, StringComparison.Ordinal);
        Assert.DoesNotContain(Nothing, plan, StringComparison.Ordinal);
        Assert.Contains("The rule's checks on the night of 2 Oct 2026, when it was picked, each against its floor.", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("The rule's checks at tonight's close", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("The rule's checks, at tonight's close", plan, StringComparison.Ordinal);

        store.Execute("UPDATE index_heavyweight_holding SET stop = NULL, take_profit = NULL, take_profit_from = NULL WHERE ticker = 'M2';");
        WrittenSince(store, "neither price");

        Assert.Contains(Nothing, await PlanDrawn(), StringComparison.Ordinal);

        // Its card on the night it was picked is sized on the example's $100,000 as one of 22 equal shares, 90 shares at $50.00.
        string Sized(decimal? stop, decimal? target) => PlainText(new MarkRenderer().DecisionCard(CardScreen.View(
            new DecisionCardRow("MID", new DateOnly(2026, 10, 2), EquityBrief.Core.Families.HeavyweightRule.Name, "M2", 1, 50m, stop, target, "the live rule", "{}", "[]", null, BookHoldings: 22),
            CardContext.None with { Pressable = true, Accounts = new RuleAccounts(AccountSettings.Example, new Dictionary<string, decimal>(StringComparer.Ordinal) { [EquityBrief.Core.Families.HeavyweightRule.Name] = 100_000m }) })));

        var sized = Sized(47m, 59m);

        Assert.Contains("90 shares at $50.00", sized, StringComparison.Ordinal);
        Assert.Contains("It buys a fixed share of the account in each stock, so the stop at $47.00 does not change how many shares it buys.", sized, StringComparison.Ordinal);
        Assert.DoesNotContain(Nothing, sized, StringComparison.Ordinal);
        Assert.Contains($"The whole position is at risk: {Nothing}.", Sized(null, null), StringComparison.Ordinal);
    }

    // Worked by hand: the pullback's rule would buy DCX at its close of $100.00 with $3.00 to its stop, and the night stored what
    // could hit it on that: 4 reports moving it 1.50 of the risk at the middle, 2 past the stop, a dividend at 0.08 of the risk and
    // a round trip at 0.100 of it, warned on. Its plan buys at $96.00 with its stop at $90.00, $6.00 away. The same 4 reports moved it
    // 3%, 6%, 1.5% and 8%, on $96.00 $2.88, $5.76, $1.44 and $7.68, so 0.48, 0.96, 0.24 and 1.28 of that risk: 0.72 at the middle and 1
    // past the stop. The dividend's $0.24 is 0.04 of it, and the round trip's $0.30 at the close is $0.288 at the buy, 0.048 of it and
    // under the 0.10 a card warns at.
    // see: A card labels the rule's checks and the plan it trades apart, each with its own figures and its own reward against risk
    static DecisionCardView DcxWaits() => CardScreen.View(new DecisionCardRow(
        "MID",
        EntryNight,
        "pullback",
        "DCX",
        1,
        100m,
        97m,
        110m,
        "the pullback rule",
        "{}",
        $"[{{\"line\":4,\"name\":\"{CardLines.EarningsName}\",\"verdict\":\"note\",\"words\":\"Its next report, on 2026-11-09 after the close, 3 sessions after the night, inside this trade's hold.\"}},"
            + $"{{\"line\":9,\"name\":\"{CardLines.CostName}\",\"verdict\":\"warn\",\"words\":\"Its mean dollar volume over 50 sessions is $80,000,000 a day; its round trip at the published table is 0.100 of the trade's risk, at or over the card's 0.10.\"}}]",
        null,
        Cap: 20,
        RoundTrip: 0.30m,
        Hits: "{\"through\":\"2026-12-03\",\"reactions\":{\"count\":4,\"medianTypical\":2.25,\"medianRisks\":1.5,\"pastTheStop\":2},"
            + "\"dividend\":{\"date\":\"2026-11-10\",\"declared\":true,\"amount\":\"0.24\",\"inRisks\":0.08,\"inPercent\":null},"
            + "\"events\":[{\"date\":\"2026-11-10\",\"name\":\"CPI release\"}],\"pastTheTable\":[]}")
    {
        Plan = new PlanOrder("2 typical days under the close within 10 sessions, 3 typical days under the buy, the rule's sale", "2 typical days under the close", 96, 10, PlanPoints.TypicalStop(3), 97, null, 2, 110, [], null, null, 20).Json(),
        ReportMoves = [3.0, -6.0, 1.5, -8.0],
    });

    [Fact]
    public void WhatCouldHitATradeAndItsCostAreWorkedOnThePlanItsCardDraws()
    {
        var view = DcxWaits();
        var ahead = view.Ahead!;
        var card = PlainText(new MarkRenderer().DecisionCard(view));

        Assert.Equal((4, 2.25, 0.72, 1), (ahead.Reactions, ahead.MedianTypical, Math.Round(ahead.MedianRisks!.Value, 9), ahead.PastTheStop));
        Assert.Equal((new DateOnly(2026, 11, 10), 0.04), (ahead.DividendDate, Math.Round(ahead.DividendRisks!.Value, 9)));
        Assert.Equal([(new DateOnly(2026, 11, 10), "CPI release")], ahead.Events.Select(one => (one.Date, one.Name)));
        Assert.Contains("0.72 times the plan's risk; 1 moved it further than the stop is from the buy.", card, StringComparison.Ordinal);
        Assert.Contains("0.04 of the plan's risk", card, StringComparison.Ordinal);

        var cost = view.Checked(view.Lines.Single(line => line.Name == CardLines.CostName));

        Assert.EndsWith("its round trip at the published table is 0.048 of the trade's risk", cost.Words, StringComparison.Ordinal);
        Assert.Contains("buying and selling it costs 0.05 of the plan's risk", card, StringComparison.Ordinal);
        Assert.NotEqual(view.Lines.Single(line => line.Name == CardLines.CostName).Verdict, cost.Verdict);

        // A rule trading no plan of its own keeps the night's figures.
        Assert.Equal(1.5, CardScreen.View(new DecisionCardRow("MID", EntryNight, "pullback", "DCX", 1, 100m, 97m, 110m, "the pullback rule", "{}", "[]", null, Cap: 20,
            Hits: "{\"through\":\"2026-12-03\",\"reactions\":{\"count\":4,\"medianTypical\":2.25,\"medianRisks\":1.5,\"pastTheStop\":2},\"events\":[],\"pastTheTable\":[]}") { ReportMoves = [3.0, -6.0, 1.5, -8.0] }).Ahead!.MedianRisks!.Value, 9);
    }

    // On 2026-12-10 3M's card said its stop was 0.86 typical days below the buy, the rule's first stop of $180.79 under the close of
    // $184.46, where the plan it trades buys at $179.61 and sells below $162.45. On 2026-12-21 Carnival's said its target made 0.42 to
    // 1, $33.90 read from the close of $31.09 over a stop placed from the $28.68 it waits for. Worked by hand on each plan: 17.16 over
    // 4.29 is 4 typical days, and 5.22 over 4.35 is 1.20 to 1, so neither is flagged. The plan is flagged where its own prices raise
    // one, the rule's stop kept at $175.75, 0.9 typical days under the buy, and a target at $31.00, 2.32 over 4.35; and it passed no
    // gate, its own 2.05 to 1 to $37.60 beside the rule's floor of 2.
    // see: A card labels the rule's checks and the plan it trades apart, each with its own figures and its own reward against risk
    [Fact]
    public void APickThatBuysAtItsOwnPriceIsFlaggedOnThePlanItTradesAndNeverOnItsRulesStop()
    {
        static DecisionCardView Card(double close, double ruleStop, double buys, double typical, string stop, double? target) => NameScreen.WithPlanFlags(
            CardScreen.View(new DecisionCardRow(
                "GSPC",
                new DateOnly(2026, 12, 10),
                "pullback",
                "MMM",
                1,
                (decimal)close,
                (decimal)ruleStop,
                null,
                "the pullback rule",
                "{}",
                $"[{{\"line\":1,\"name\":\"{CardLines.TrendName}\",\"verdict\":\"tick\",\"words\":\"Passed every gate of the pullback on the S&P 500: trade, reward to risk 2.7139 at or above 2; the stop 0.86 typical moves below the entry, inside 0.5 to 4.\"}},"
                    + $"{{\"line\":4,\"name\":\"{CardLines.EarningsName}\",\"verdict\":\"note\",\"words\":\"Its next report, on 2027-01-20 before the open, 26 sessions after the night, inside this trade's hold.\"}}]",
                null,
                Cap: 63,
                Hits: "{\"through\":\"2027-03-15\",\"reactions\":{\"count\":4,\"medianTypical\":2.74,\"medianRisks\":3.19,\"pastTheStop\":4},\"events\":[],\"pastTheTable\":[]}")
            {
                Plan = new PlanOrder("under the close within 20 sessions, its own stop, the rule's sale", "1.13 typical days under the close", buys, 20, stop, ruleStop, null, typical, target, [], null, null, 63).Json(),
            }, CardContext.None),
            [])!;

        var four = PlanPoints.TypicalStop(4);
        var plan = Card(184.46, 180.79, 179.61, 4.29, four, null);

        Assert.Equal((162.45m, 4.0), (plan.Stop, Math.Round(plan.StopInTypicalDays!.Value, 9)));
        Assert.Equal([], plan.PlanFlags!);
        Assert.Equal([], Card(31.09, 29.97, 28.68, 1.0875, four, 33.90).PlanFlags!);
        Assert.Equal([], Card(31.09, 29.97, 28.68, 1.0875, four, 37.60).PlanFlags!);
        Assert.Equal(["Its reward to risk to its target is 0.53 to 1, under one to one: it risks more than it makes there."], Card(31.09, 29.97, 28.68, 1.0875, four, 31.00).PlanFlags!);
        Assert.Equal(["Its stop is 0.90 typical days below the buy while a report falls inside the hold, and its median report-day move of 2.74 typical days is wider than that."], Card(184.46, 175.75, 179.61, 4.29, PlanPoints.RuleStop, null).PlanFlags!);
    }

    // Worked by hand: the same order drawn on the page of 11 Nov. Its report of the 9th and its dividend of the 10th have come, and
    // so has the inflation report of the 10th: none is listed as ahead, each is said to have passed. Twenty trading days after the
    // 11th end on Thursday 10 Dec, so the rate decision of 9 Dec and the inflation report of the 10th come into the days read.
    [Fact]
    public void ACardOnALaterNightsPageListsOnlyWhatIsStillAheadOfThatNight()
    {
        var later = DcxWaits().DrawnAt(new DateOnly(2026, 11, 11), 101m);
        var ahead = later.Ahead!;
        var card = PlainText(new MarkRenderer().DecisionCard(later));

        Assert.Equal((null, new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 10)), (ahead.DividendDate, ahead.DividendPassed, ahead.Through));
        Assert.Equal([new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 10)], ahead.Events.Select(one => one.Date));
        Assert.Contains("Its ex-dividend date of 10 Nov has passed, and this card holds no later one.", card, StringComparison.Ordinal);
        Assert.Contains("The next report kept on the night of 2026-11-04, about 2026-11-09, has passed, and this card holds no later date.", card, StringComparison.Ordinal);
        Assert.DoesNotContain("after the night,", card, StringComparison.Ordinal);
        Assert.Contains("Needs to fall 5.0% from its last close of $101.00 to reach its buy price of $96.00.", card, StringComparison.Ordinal);
    }

    // Worked by hand: the S&P 400's breakout placed M1's new order of 2 Oct at $48.00 and M2's waiting one of 30 Sep at $47.50, each
    // with its stop $3.00 under its buy and no take-profit. The rules restart of 5 Oct gave each one 3 times that risk above, $57.00
    // and $56.50. The page of 2 Oct draws each plan as it stood that night, with what was added on a line of its own, and the page
    // of the 5th draws M2's and no such line.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    [Fact]
    public async Task APastNightsPlanDrawsNoTakeProfitItWasGivenLaterAndSaysWhatWasAddedSince()
    {
        using var store = PlanTradesStore();

        await StoreCards(store);
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan) VALUES " +
            $"('MID', '2026-09-30', 'breakout', 'M2', 1, '50', '47', NULL, 'The breakout on the S&P 400', '{{}}', '[]', NULL, 63, '3', '{Doubled(BreakoutOrder(47.5, 10).Json())}');");

        foreach (var (ticker, listed, level, window) in new[] { ("M1", IndexNight, 48.0, 5), ("M2", "2026-09-30", 47.5, 10) })
        {
            store.Execute($"UPDATE index_rule_trade SET plan = '{Doubled((BreakoutOrder(level, window) with { TakeProfit = 3, TakeProfitAddedOn = new DateOnly(2026, 10, 5) }).Json())}' WHERE ticker = '{ticker}' AND session_date = '{listed}';");
        }

        store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '{DayAfterTheSwitch}', '[]', 0, '[]', '[]');");
        store.Execute($"INSERT INTO index_family_night (index_code, session_date, members, breadth, market_open, settings, rebalanced) SELECT index_code, '{DayAfterTheSwitch}', members, breadth, market_open, settings, 0 FROM index_family_night WHERE session_date = '{IndexNight}';");
        PickBar(store, "M2", DayAfterTheSwitch, "50");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> PlanOn(string night, string group, string ticker) => PlanArticle(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{night}?universe=400&plan={ticker}")), group, ticker);

        foreach (var (group, ticker, added) in new[] { ("new", "M1", "57.00"), ("waiting", "M2", "56.50") })
        {
            var plan = await PlanOn(IndexNight, group, ticker);

            Assert.Contains("Take profit at None", PlainText(plan), StringComparison.Ordinal);
            Assert.Equal($"Since then: a take-profit at ${added} was added at the rules restart of 5 Oct 2026.", PlainText(Assert.Single(Blocks(plan, "<p class=\"pp-note\" data-since>.*?</p>"))));
            Assert.Single(Regex.Matches(plan, Regex.Escape(added)));
        }

        var after = await PlanOn(DayAfterTheSwitch, "waiting", "M2");

        Assert.Contains("Take profit at $56.50", PlainText(after), StringComparison.Ordinal);
        Assert.DoesNotContain("data-since", after, StringComparison.Ordinal);
    }

    // Worked by hand: the S&P 400's heavyweights bought M2 on 1 Oct at $50.00 with no price to sell at, and the rules restart of
    // 5 Oct gave it a stop at $47.00 and a take-profit at $59.00. The page of 2 Oct draws its buy, neither price, and says that both
    // were added since, while the account holds it and after it sold there on 6 Oct; the sale itself keeps the exits it was sold by.
    [Fact]
    public async Task ABooksHoldingOnAPastNightDrawsItsBuyAndNoExitItWasGivenLaterWhetherHeldOrSoldSince()
    {
        using var store = UniversesStore();

        store.Execute($"UPDATE index_heavyweight_holding SET entered_on = '{BeforeTheSwitch}', stop = '47', take_profit = '59', take_profit_from = 'risk 3', exit_added_on = '{DayAfterTheSwitch}' WHERE ticker = 'M2';");
        store.Execute($"UPDATE trade_fill SET session_date = '{BeforeTheSwitch}', filled_on = '{BeforeTheSwitch}' WHERE source = 'index_heavyweight_holding' AND ticker = 'M2';");
        PickBar(store, "M2", BeforeTheSwitch, "50");
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record) VALUES " +
            $"('MID', '{BeforeTheSwitch}', 'heavyweight', 'M2', 1, '50', NULL, NULL, 'The sector heavyweights on the S&P 400', '{{}}', '[]', NULL);");

        async Task<string> PlanDrawn()
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            return PlanArticle(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400&plan=M2")), "held", "M2");
        }

        void DrawsNeither(string plan)
        {
            var said = PlainText(plan);

            Assert.Contains("Bought on 1 Oct at $50.00", said, StringComparison.Ordinal);
            Assert.Contains("Bought at $50.00 on 1 Oct", said, StringComparison.Ordinal);
            Assert.Contains("Sell if it closes below None", said, StringComparison.Ordinal);
            Assert.Contains("Take profit at None", said, StringComparison.Ordinal);
            Assert.Equal("Since then: a stop at $47.00 and a take-profit at $59.00 were added at the rules restart of 5 Oct 2026.", PlainText(Assert.Single(Blocks(plan, "<p class=\"pp-note\" data-since>.*?</p>"))));
            Assert.Single(Regex.Matches(plan, "47\\.00"));
            Assert.Single(Regex.Matches(plan, "59\\.00"));
        }

        DrawsNeither(await PlanDrawn());

        store.Execute("UPDATE index_heavyweight_holding SET ended_on = '2026-10-06', through = '2026-10-06', reason = 'its take-profit', exit_close = '59.5', result = 0.19 WHERE ticker = 'M2';");
        store.Execute("UPDATE trade_fill SET sold_on = '2026-10-06', sale = '59.5', result = 0.19 WHERE source = 'index_heavyweight_holding' AND ticker = 'M2';");
        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '2026-10-06', '[]', 0, '[]', '[]');");
        WrittenSince(store, "the night of 6 Oct");

        var night = DateOnly.ParseExact(IndexNight, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var orders = await new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("MID", night, AccountSettings.Example);
        var sold = orders.OfFamily("heavyweight", "M2", night.AddDays(-1))!;

        Assert.Equal((OrderStatus.Sold, 59.5m, 47m, 59m), (sold.Kind, sold.SoldAt, sold.Stop, sold.TakeProfit));
        DrawsNeither(await PlanDrawn());
    }

    // Worked by hand: 250 past cases of a plan with a stop 1.5 typical days under its buy and no take-profit, 75 of them stopped, 3 in
    // 10. The line under its two bars compares the stops alone and says nothing of a take-profit it has none of.
    // see: The sentence under a plan's two bars compares the whole bar, take-profits and stops each in tenths
    [Fact]
    public void APlanWithNoTakeProfitComparesItsPastCasesByTheirStopsAlone()
    {
        var bars = PlainText(PlanOddsMark.Block(new PlanOddsView(2, 1.5, null, 63, 250, 0, 175, 75, 0.31)));

        Assert.Matches("Past (setups|cases) like it were stopped (more often, )?3 in 10 against [0-9]+ in 10 at random\\.", bars);
        Assert.DoesNotContain("reached the take-profit", bars, StringComparison.Ordinal);
    }
}
