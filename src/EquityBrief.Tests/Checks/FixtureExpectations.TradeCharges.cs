using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what a finished trade is charged, each worked by hand: its stored round trip over the risk its own row put
// up and never over the stop its plan placed; which trades keep what they were charged before beside it; a buy decided before then
// at the same shares and one after at the shares the right cash buys, whether what it was charged before went out at the buy, at a
// part's sale or at the whole's; the nightly audit reading the same cash; and a sale's money on a line and in a state written
// before then.
// see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
public partial class FixtureExpectations
{
    static readonly DateOnly ChargedListed = new(2026, 12, 7);

    // A stored row of a rule that chose a stock at $50 with its own stop at $47, its round trip a tenth of that $3.
    static PaperRow ChargedRow(string ticker, DateOnly? ended, DateOnly? fired = null, decimal? stop = 47m, double? risks = 0.1) =>
        new("the live Bounce", SetupFamilies.Pullback, ticker, ChargedListed, 1, 50m, stop, ended, ended is null ? null : 1, false, ended is null ? null : risks, null, Fill: 51m, FilledOn: ChargedListed.AddDays(1), FiredOn: fired);

    // Its trade, bought at $51 with the stop its plan placed.
    static PaperTrade ChargedTrade(string ticker, DateOnly? ended, decimal stop) =>
        new(ticker, ChargedListed.AddDays(1), 51m, stop, ended, ended is null ? null : 54m, null, 1, Planned: 50m, Listed: ChargedListed);

    // A tenth of the $3 the rule's own stop put up is 30 cents a share. Over a plan's stop at $43 it was charged 70 cents, and over
    // one at $48.50 15 cents. A trade whose plan kept the rule's stop was charged rightly; one still open is charged the members'
    // half a per cent of $51 as before; and one whose end was first known on the night the right charge began never was charged
    // another, whether its close fired that night or it sold that day.
    [Fact]
    public void AFinishedTradeIsChargedItsRoundTripOverItsOwnRulesRiskWhateverStopItsPlanPlaced()
    {
        var first = TradeCharges.FirstNight;
        var before = first.AddDays(-1);

        (decimal? Now, decimal? Before) Charged(PaperRow row, decimal stop, decimal planned = 50m)
        {
            var account = new PaperAccountSource("key", SetupFamilies.Pullback, PaperAccountView.Live, "Live", "words", null, false, [(ChargedTrade(row.Ticker, row.Ended, stop) with { Planned = planned }, null)], ChargedListed, "the live Bounce");
            var bought = (row.Ticker, ChargedListed.AddDays(1));
            var trade = Assert.Single(Assert.Single(PaperBooks.Costed([account], [row], new Dictionary<(string, DateOnly), (double?, decimal?)> { [bought] = (0.5, null) }, new Dictionary<(string, DateOnly), decimal> { [bought] = 51m })).Trades).Trade;

            return (trade.RoundTrip, trade.ChargedBefore);
        }

        Assert.Equal(new DateOnly(2026, 12, 31), first);
        Assert.Equal((0.3m, 0.7m), Charged(ChargedRow("OVER", new(2026, 12, 21)), 43m));
        Assert.Equal((0.3m, 0.15m), Charged(ChargedRow("UNDER", new(2026, 12, 21)), 48.5m));
        Assert.Equal((0.3m, null), Charged(ChargedRow("SAME", new(2026, 12, 21)), 47m));
        Assert.Equal((0.255m, null), Charged(ChargedRow("OPEN", null), 43m));
        Assert.Equal((0.3m, 0.7m), Charged(ChargedRow("FIRED", first, before), 43m));
        Assert.Equal((0.3m, null), Charged(ChargedRow("TONIGHT", first), 43m));
        Assert.Equal((0.3m, null), Charged(ChargedRow("LATER", first.AddDays(4), first), 43m));

        // The order's price moves what it was charged before, a tenth of the $9 from $52, and never the risk its row put up.
        Assert.Equal((0.3m, 0.9m), Charged(ChargedRow("PRICED", new(2026, 12, 21)), 43m, 52m));

        // A row whose own stop stands at its price put up no risk, and is charged the members' cost as every such trade is.
        Assert.Equal((0.255m, 0.7m), Charged(ChargedRow("FLAT", new(2026, 12, 21), stop: 50m), 43m));
    }

    // The trade every walk below stands on: 50 shares bought at $100 on Tue 1 Dec and sold at it, charged $2.20 a share before and
    // 20 cents rightly, so an account of $10,000 was left $9,890 by it and is left $9,990.
    static PaperTrade ChargedTwice(DateOnly bought, DateOnly ended) =>
        new("FIRST", bought, 100m, 90m, ended, 100m, 0.20m, 1, Listed: bought.AddDays(-1)) { ChargedBefore = 2.20m };

    // The next buy, at $50 and risking a sum a share, which a twentieth of the account's worth is divided by.
    static PaperTrade ChargedNext(DateOnly bought, decimal risk) => new("NEXT", bought, 50m, 50m - risk, null, null, 0m, 1, Listed: bought.AddDays(-1));

    static PaperWalk ChargedWalk(params PaperTrade[] trades) =>
        PaperAccount.Walk(new AccountSettings(10_000m, 5m, 1m), trades, PartSessions(new(2027, 1, 8)), (ticker, _) => ticker == "NEXT" ? 50m : 100m);

    static long NextShares(PaperWalk walk) => walk.Trades.Single(one => one.Trade.Ticker == "NEXT").Shares;

    // A twentieth of $9,890 is $494.50 and of $9,990 is $499.50, so at $4.95 a share at risk the first buys 99 shares and the second
    // 100. A buy before the first session sold parts are cash, one before the first night of the right charge and one on that night
    // each keep the 99; one after it buys 100. The cash itself is the right one in every walk.
    [Fact]
    public void ABuyDecidedBeforeTheRightChargeKeepsItsSharesAndOneAfterItIsSizedOnTheRightCash()
    {
        var first = ChargedTwice(new(2026, 12, 1), new(2026, 12, 14));
        var charged = TradeCharges.FirstNight;
        var next = PlanOrderWords.LastDay(charged, 1);

        Assert.Equal((false, false, true), (TradeCharges.PayFor(charged.AddDays(-1)), TradeCharges.PayFor(charged), TradeCharges.PayFor(next)));

        foreach (var (bought, shares) in new[] { (PaperAccount.PartsPaidInFrom.AddDays(-1), 99L), (PaperAccount.PartsPaidInFrom, 99L), (new(2026, 12, 30), 99L), (charged, 99L), (next, 100L) })
        {
            var walk = ChargedWalk(first, ChargedNext(bought, 4.95m));

            Assert.Equal((bought, shares), (bought, NextShares(walk)));
            Assert.Equal(9_990m - (shares * 50m), walk.Cash);
            Assert.Equal(9_990m, walk.Values[^1].Value);
        }

        // One charged too little before left more than it should have: $10,000 where $9,890 is right.
        var under = first with { RoundTrip = 2.20m, ChargedBefore = 0m };

        Assert.Equal((101L, 99L), (NextShares(ChargedWalk(under, ChargedNext(charged, 4.95m))), NextShares(ChargedWalk(under, ChargedNext(next, 4.95m)))));
    }

    // Half of the 50 shares sold at the open of Mon 21 Dec and the rest on the 29th. With the buy and half the sale charged
    // before, $82.50, an account of $10,000 is worth $9,917.50 at cost and a twentieth of it $495.875: 99 shares at $4.9625 of risk,
    // where the buy's charge alone would leave $9,945 and 100 of them. Once the rest has sold it is worth $9,890, and at $4.95 of risk
    // 99 are bought where the rest's charge left out would buy 100. Bought and sold on one session, or bought with its half sold on
    // that session, the same is taken out at once.
    [Fact]
    public void WhatATradeWasChargedBeforeStandsInTheCashFromEachSaleItMade()
    {
        var early = ChargedTwice(new(2026, 12, 1), new(2026, 12, 29)) with { HalfSoldOn = new(2026, 12, 21), HalfSale = 100m };

        Assert.Equal(99, NextShares(ChargedWalk(early, ChargedNext(new(2026, 12, 22), 4.9625m))));
        Assert.Equal(99, NextShares(ChargedWalk(early, ChargedNext(new(2026, 12, 30), 4.95m))));
        Assert.Equal(100, NextShares(ChargedWalk(early, ChargedNext(new(2027, 1, 4), 4.95m))));

        var sameDay = ChargedTwice(new(2026, 12, 21), new(2026, 12, 21));
        var halfThatDay = ChargedTwice(new(2026, 12, 21), new(2026, 12, 29)) with { HalfSoldOn = new(2026, 12, 21), HalfSale = 100m };

        Assert.Equal(99, NextShares(ChargedWalk(sameDay, ChargedNext(new(2026, 12, 22), 4.95m))));
        Assert.Equal(99, NextShares(ChargedWalk(halfThatDay, ChargedNext(new(2026, 12, 22), 4.9625m))));

        // Before the first session sold parts are cash, a trade bought and sold on one session came in at once at what it was charged.
        Assert.Equal(99, NextShares(ChargedWalk(ChargedTwice(new(2026, 12, 3), new(2026, 12, 3)), ChargedNext(new(2026, 12, 4), 4.95m))));
    }

    // A buy of the whole account is held to the cash at what it was charged then: 100 shares at $100 cost the $10,000 there is at no
    // charge, and $10,100 at $2 a share, so it was not bought and is not bought now.
    [Fact]
    public void ABuyTheCashDidNotReachAtWhatItWasChargedStaysUnbought()
    {
        var whole = new PaperTrade("WHOLE", new(2026, 12, 21), 100m, 90m, new(2026, 12, 29), 100m, 0m, 1, Listed: new(2026, 12, 18)) { ChargedBefore = 2m };

        PaperTaken Taken(PaperTrade trade) => Assert.Single(PaperAccount.Walk(new AccountSettings(10_000m, 10m, 1m), [trade], PartSessions(new(2026, 12, 30)), (_, _) => 100m).Trades);

        Assert.Equal((0L, PaperAccount.UnderTheCash), (Taken(whole).Shares, Taken(whole).Skipped));
        Assert.Equal((100L, null as string), (Taken(whole with { ChargedBefore = null }).Shares, Taken(whole with { ChargedBefore = null }).Skipped));
    }

    // The audit works the same cash by the same night. An account of $10,000 at a twentieth a trade: FIRST left it $9,890, so 99
    // shares at $4.95 of risk stand on the night the right charge began and 100 are one too many; after it 100 stand. A hundred at
    // $99.50 cost $9,950, over the cash of that night and under the $9,990 there is after it.
    [Fact]
    public void TheAuditReadsWhatATradeWasChargedUpToTheSameNightTheAccountsDo()
    {
        var first = Took(ChargedTwice(new(2026, 12, 1), new(2026, 12, 14)), 50);
        var charged = TradeCharges.FirstNight;
        var next = PlanOrderWords.LastDay(charged, 1);
        var settings = new AccountSettings(10_000m, 5m, 1m);

        string[] Risked(DateOnly on, long shares) =>
            [.. AuditLines(AuditAccount(AccountAudit.PickerAccount, [first, Took(ChargedNext(on, 4.95m), shares)], settings: settings)).Where(line => line.Contains("At most its risk", StringComparison.Ordinal))];

        Assert.Empty(Risked(charged, 99));
        Assert.Equal([FormattableString.Invariant($"{Audited} | NEXT | {charged:yyyy-MM-dd} | At most its risk setting a trade, half on a graded night (from its first day) | $495 at risk, 5.0% of $9,890 where $495 was allowed")], Risked(charged, 100));
        Assert.Empty(Risked(next, 100));

        string[] Paid(DateOnly on, decimal price) =>
            [.. AuditLines(AuditAccount(AccountAudit.PickerAccount, [first, Took(ChargedNext(on, 1m) with { Buy = price, Stop = null }, 100)], settings: settings)).Where(line => line.Contains("No buy without the cash", StringComparison.Ordinal))];

        Assert.Equal([FormattableString.Invariant($"{Audited} | NEXT | {charged:yyyy-MM-dd} | No buy without the cash (from its first day) | cost $9,950 with $9,890 in cash")], Paid(charged, 99.5m));
        Assert.Empty(Paid(next, 99.5m));

        // A buy of its own that a sale since charged is held to the cash at what it was charged when it was bought.
        var own = new PaperTrade("OWN", new(2026, 12, 21), 100m, null, new(2026, 12, 29), 100m, 0m, 1, Listed: new(2026, 12, 18)) { ChargedBefore = 2m };

        Assert.Contains(AuditLines(AuditAccount(AccountAudit.PickerAccount, [Took(own, 100)], settings: settings)), line => line.EndsWith("cost $10,100 with $10,000 in cash", StringComparison.Ordinal));
        Assert.DoesNotContain(AuditLines(AuditAccount(AccountAudit.PickerAccount, [Took(own with { ChargedBefore = null }, 100)], settings: settings)), line => line.Contains("in cash", StringComparison.Ordinal));
    }

    // A tenth of the $3 between $50 and the rule's own stop is 30 cents a share, of the $7 to a plan's stop at $43 it is 70: 40 cents
    // too much. To a stop at $48.50 it is 15 cents, 15 too little. Neither is known where a stop stands at the price or no multiple or
    // stop is stored.
    [Fact]
    public void HowFarAStoredChargeWasOverIsTheMultipleOverTheDistanceBetweenTheTwoStops()
    {
        Assert.Equal((0.4m, -0.15m, 0m), (TradeCharges.OverAShare(0.1, 50m, 47m, 43m), TradeCharges.OverAShare(0.1, 50m, 47m, 48.5m), TradeCharges.OverAShare(0.1, 50m, 47m, 47m)));
        Assert.Equal((0m, 0m, 0m, 0m, 0m), (
            TradeCharges.OverAShare(0.1, 50m, 47m, 50m),
            TradeCharges.OverAShare(0.1, 50m, 50m, 43m),
            TradeCharges.OverAShare(null, 50m, 47m, 43m),
            TradeCharges.OverAShare(0.1, 50m, null, 43m),
            TradeCharges.OverAShare(0.1, 50m, 47m, null)));
    }

    // A hundred shares charged a tenth of the $7 to their plan's stop at $43 and not of the rule's own $3: $40 too much. Every row and
    // plan put before the sale's own is another's in one thing alone, a row charged two tenths and a plan stopping at $40, so any of
    // them read as this sale's comes to another sum. The rule's rows are kept under the filter version they were listed from. A sale no
    // plan placed and one of the S&P 500's page's own list were charged rightly.
    [Fact]
    public async Task OnlyASalesOwnRowAndItsOwnPlanSayWhatItWasChargedOver()
    {
        const string live = "the live Bounce";
        var ended = new DateOnly(2026, 12, 21);
        var row = ChargedRow("OVER", ended) with { Account = live + ", from version 3" };
        var plan = new PlannedTradeRow(live, "MID", SetupFamilies.Pullback, "OVER", ChargedListed, 1, 50m, 43m, null, null, 20, new PlanOrder("words", PlanPoints.NextOpen, null, 1, PlanPoints.RuleStop, 43, null, 2, null, [], null, null, 20), ChargedListed.AddDays(1), 51m, false, ended, 1, 54m);
        var twice = row with { CostRisk = 0.2 };
        var lower = plan with { Order = plan.Order with { RuleStop = 40 } };

        var reads = SharedReads.Keeping(
            [
                twice with { Book = true },
                twice with { Family = "another" },
                twice with { Ticker = "OTHER" },
                twice with { Bought = ChargedListed.AddDays(-1) },
                twice with { Account = "a tested Bounce" },
                row,
                row with { Ticker = "PLANLESS" },
            ],
            [
                lower with { Fill = null, Stop = 40m },
                lower with { Ticker = "OTHER" },
                lower with { Listed = ChargedListed.AddDays(-1) },
                lower with { Owner = "a tested Bounce" },
                plan,
            ]);

        OrderStatus Sold(string index, string ticker) =>
            new(index, "Bounce", ticker, ChargedListed, OrderStatus.Sold) { Family = SetupFamilies.Pullback, On = ended, Shares = 100, Money = "100 shares, +$230.00" };

        var read = await SaleCharges.ReadAsync(reads, [Sold("MID", "OVER"), Sold("MID", "PLANLESS"), Sold("GSPC", "OVER")]);

        Assert.Equal([40m, 0m, 0m], read.Select(state => state.Overcharged));
    }

    // A hundred shares bought at $51 and sold at $54 made $300 before costs: $230 at the 70 cents a share a night before then charged
    // and $270 at the right 30, on a cost of $5,115. A line it wrote and a state it stored are each moved by the $40; the night the
    // right charge began wrote the $270 itself. A line of a replaced setting's trade, charged nothing, is moved by nothing.
    [Fact]
    public void ALineAndAStateWrittenBeforeTheRightChargeReadWithIt()
    {
        var first = TradeCharges.FirstNight;
        OrderStatus Sold(DateOnly on, string money) => new("MID", "Bounce", "OVER", ChargedListed, OrderStatus.Sold) { BoughtOn = ChargedListed.AddDays(1), Paid = 51m, Shares = 100, SoldAt = 54m, On = on, Money = money, Overcharged = 40m };
        const string right = "OVER, Bounce: sold at $54.00 on its stop; 100 shares, +$270.00, +5.3% of cost, with trading costs";

        Assert.Equal(right, OrderChanges.SaleWithItsPerCent("OVER, Bounce: sold at $54.00 on its stop; 100 shares, +$230.00, +4.5% of cost, with trading costs", [Sold(new(2026, 12, 21), "100 shares, +$230.00")]));
        Assert.Equal(right, OrderChanges.SaleWithItsPerCent("OVER, Bounce: sold at $54.00 on its stop, +5.9%; 100 shares, +$230.00", [Sold(first.AddDays(-1), "100 shares, +$230.00")]));
        Assert.Equal(right, OrderChanges.SaleWithItsPerCent("OVER, Bounce: sold at $54.00 on its stop; 100 shares, +$270.00", [Sold(first, "100 shares, +$270.00")]));
        Assert.Equal(
            "OVER, Bounce: sold under revision 2 at $54.00 on its stop; 100 shares, +$300.00, +5.9% of cost, before trading costs",
            OrderChanges.SaleWithItsPerCent("OVER, Bounce: sold under revision 2 at $54.00 on its stop; 100 shares, +$300.00", [Sold(new(2026, 12, 21), "100 shares, +$300.00")]));

        // With $25 of dividends the night did not count either, both go in.
        Assert.Equal(
            "OVER, Bounce: sold at $54.00 on its stop; 100 shares, +$295.00, +5.8% of cost, with trading costs",
            OrderChanges.SaleWithItsPerCent("OVER, Bounce: sold at $54.00 on its stop; 100 shares, +$230.00", [Sold(new(2026, 12, 21), "100 shares, +$230.00") with { Dividends = 25m }]));

        Assert.Equal("100 shares, +$270.00", SaleCharges.Counted(Sold(new(2026, 12, 21), "100 shares, +$230.00"), first.AddDays(-1)).Money);
        Assert.Equal("100 shares, +$270.00", SaleCharges.Counted(Sold(new(2026, 12, 21), "100 shares, +$270.00"), first).Money);
        Assert.Equal("100 shares, +$300.00", SaleCharges.Counted(Sold(new(2026, 12, 21), "100 shares, +$300.00") with { Replaced = true }, first.AddDays(-1)).Money);
        Assert.Equal("100 shares, +$190.00", SaleCharges.Counted(Sold(new(2026, 12, 21), "100 shares, +$230.00") with { Overcharged = -40m }, first.AddDays(-1)).Money);
    }
}
