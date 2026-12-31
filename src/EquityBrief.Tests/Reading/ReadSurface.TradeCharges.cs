using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;

namespace EquityBrief.Tests.Reading;

// read-surface: a finished trade whose plan placed another stop than its rule's own, charged its stored round trip over its rule's
// risk on every page that draws its money, in the state its night stored and on the line it wrote, off a store.
// see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
public partial class ReadSurface
{
    // The S&P 400's breakout with R2, bought on 28 Sep at $30.00 with the rule's own stop at $27.00 and sold at $31.00 on 1 Oct, its
    // round trip a tenth of that $3.00. Its plan placed the stop three typical days of $2.00 under the buy, at $24.00.
    static TemporaryStore PlannedStopStore()
    {
        var store = EarlierRevisionStore();
        var plan = new PlanOrder("the next open, 3 typical days under the buy, the rule's sale", PlanPoints.NextOpen, null, 1, PlanPoints.TypicalStop(3), 27, null, 2, null, [], 3, null, 3);

        store.Execute($"UPDATE index_rule_trade SET plan = '{Doubled(plan.Json())}' WHERE ticker = 'R2';");
        store.Execute("UPDATE trade_fill SET sold_on = '2026-10-01', sale = '31' WHERE source = 'index_rule_trade' AND ticker = 'R2';");

        return store;
    }

    // One per cent of $9,996.25 over the $6.00 to the plan's stop buys 16 shares at $30.00. A tenth of the rule's own $3.00 is 30
    // cents a share, $4.80: +$11.20 on $482.40, 2.3% of cost. Over the plan's $6.00 it would be $9.60, +$6.40 and 1.3%.
    [Fact]
    public async Task AFinishedTradesMoneyIsLessItsRoundTripOverItsRulesOwnRiskOnEachPageThatDrawsIt()
    {
        using var store = PlannedStopStore();

        var closed = SiteSweep.OnIndex(SinglePageApp.PaperClosedRoute, Universes.Mid);
        var rule = SiteSweep.OnIndex(SinglePageApp.PaperRuleRoute + "breakout", Universes.Mid);
        var pages = await MoneyPagesAsync(store, Universes.Mid, closed, rule);
        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);

        const string key = "New high on the S&P 400|R2|2026-09-28";

        foreach (var address in new[] { closed, rule })
        {
            var drawn = SiteSweep.CostShares(pages[address].Html).Where(share => share.Key == key).ToArray();

            Assert.NotEmpty(drawn);
            Assert.All(drawn, share => Assert.Equal("+2.3% of cost, with trading costs", share.Words));
            Assert.Contains("data-oc-result=\"11.20\" data-oc-cost=\"482.40\" data-oc-buy=\"30.00\" data-oc-sale=\"31.00\"", pages[address].Html, StringComparison.Ordinal);
        }
    }

    // The state the night of 2 Oct stored and the line the night of 1 Oct wrote both hold the +$6.40 they were charged to, and read
    // +$11.20 as the account's statement does, with no stored row written. A replaced setting's state stands as it was stored; so
    // does one of the S&P 500's page's own list, whose trades hold no stored round trip, whatever its rule's own row of it holds.
    [Fact]
    public async Task ASaleStoredBeforeTheRightChargeReadsWithItInItsStateAndItsLine()
    {
        using var store = PlannedStopStore();

        const string held = "16 shares, +$6.40";
        var night = new DateOnly(2026, 10, 2);
        var settings = new AccountSettings(10_000m, 1m, 1m);
        var who = SetupNames.WhoOf("breakout", "S&P 400");
        var large = SetupNames.WhoOf("breakout", "S&P 500");

        string Sold(int place, string account, string ticker, int replaced) =>
            $"{place}, '{account}', '{ticker}', '2026-09-28', 'sold', 'breakout', NULL, 0, NULL, '2026-10-01', '2026-09-28', '30', 16, '31', 'its time limit', 'time', NULL, 0, NULL, {replaced}, NULL, '24', NULL, '{held}', 'Sold 1 Oct at $31.00: its time limit'";

        NightStored(store, "MID", "states-charged", "2026-10-02", settings, Sold(0, who, "R2", 0), Sold(1, who, "R9", 0));
        NightStored(store, "GSPC", "states-charged-large", "2026-10-02", settings, Sold(0, large, "R2", 0));
        store.Execute("INSERT INTO family_trade (candidate, ticker, session_date, family, place, entry, stop, target, risk_moves, reward_to_risk, cap, ended_on, result, cost, benchmark, members) SELECT candidate, ticker, session_date, family, place, entry, stop, target, risk_moves, reward_to_risk, cap, ended_on, result, cost, benchmark, members FROM index_rule_trade WHERE ticker = 'R2';");
        store.Execute($"INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-charged', '2026-10-01', 'sold', 0, 'MID', '{who}', 'R2', 'R2, {who}: sold at $31.00 on its time limit; {held}, +1.3% of cost, with trading costs', 0, '2099-01-02T00:00:00Z', NULL);");

        var reads = new PaperReads(store.DatabaseFile);
        var states = (await reads.StoredStatesAsync("MID", night, settings))!.Value.States;

        Assert.Equal([("R2", 4.8m, "16 shares, +$11.20"), ("R9", 0m, held)], states.Select(state => (state.Ticker, state.Overcharged, state.Money!)));
        Assert.Equal([(0m, held)], (await reads.StoredStatesAsync("GSPC", night, settings))!.Value.States.Select(state => (state.Overcharged, state.Money!)));
        Assert.Equal((true, false, false), (PaperBooks.IsAPageList("GSPC", "breakout"), PaperBooks.IsAPageList("GSPC", DipRule.Name), PaperBooks.IsAPageList("MID", "breakout")));

        var changes = (await new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions()).OrderChangesAsync(new DateOnly(2026, 10, 1)))!.Changes;

        Assert.Contains(changes, change => change.Words.EndsWith(": sold at $31.00 on its time limit; 16 shares, +$11.20, +2.3% of cost, with trading costs", StringComparison.Ordinal));
        Assert.Equal(3, Scalar(store, $"SELECT COUNT(*) FROM plan_state WHERE money = '{held}';"));

        // A later night that kept the same trade under a setting its rule had replaced by then charged it nothing.
        NightStored(store, "MID", "states-replaced", "2026-10-05", settings, Sold(0, who, "R2", 1));

        Assert.Equal((4.8m, held), (await reads.StoredStatesAsync("MID", new(2026, 10, 5), settings))!.Value.States.Select(state => (state.Overcharged, state.Money!)).Single());
    }
}
