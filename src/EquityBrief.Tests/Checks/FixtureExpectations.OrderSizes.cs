using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: an order's shares, cost and money at risk worked by hand with and without the account's cap of a tenth
// in one stock, the same on the order changes, a plan card, the fill's line and Reached today's record; the phone message
// carrying none of it; and an account never placing an order for a stock it holds.
// see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
public partial class FixtureExpectations
{
    [Fact]
    public void AnOrdersSharesCostAndRiskAreWorkedByHandAndAgreeOnEveryLine()
    {
        // EBAY on the example $100,000 risking 1%: a buy at 111.33 over a stop at 96.24 risks 15.09 a share, so $1,000 buys 66
        // shares, under the cap's 89; 66 x 111.33 = $7,347.78, about $7,348, risking 66 x 15.09 = $995.94, about $996.
        Assert.Equal("66 shares at $111.33, about $7,348, risking $996 (1% of the account)", OrderChanges.SizeWords(AccountSettings.Example, 100_000m, 111.33m, 96.24m));

        // A plan the account placed no order on is sized as that account would buy it, whatever limit the operator sets for their own
        // trades.
        // see: Every page gives an order the shares its strategy's own account buys
        var accounts = new RuleAccounts(AccountSettings.Example, new Dictionary<string, decimal>(StringComparer.Ordinal) { ["pullback"] = 100_000m });

        string? WouldBuy(decimal buy, decimal stop) => accounts.SizeOf("pullback", null, buy, stop, null) is { } plan ? OrderStatuses.MoneyOf(plan) : null;

        Assert.Equal("66 shares, $7,348, risking $996", WouldBuy(111.33m, 96.24m));

        // AIZ at 328.18 over 316.58 risks 11.60 a share, so $1,000 would buy 86 shares; the tenth of the account, $10,000 /
        // 328.18, caps it at 30: about $9,845, risking 30 x 11.60 = $348.
        Assert.Equal("30 shares at $328.18, about $9,845, capped at 10% of the account; risking $348", OrderChanges.SizeWords(AccountSettings.Example, 100_000m, 328.18m, 316.58m));
        Assert.Equal("30 shares, $9,845, risking $348", WouldBuy(328.18m, 316.58m));

        // The same on a constructed night: the order to place, its fill's line and what Reached today reads back from it. The
        // order is sized at the price it buys at with the stop its plan places from it, 2 typical days of 7.545 under 111.33,
        // 96.24, though its listing stored the rule's own stop of 113.27's night above it.
        var listed = new DateOnly(2026, 11, 20);
        var row = new PlannedTradeRow("the live Bounce in an uptrend on the S&P 500", "GSPC", "pullback", "EBAY", ChangeNight, 1, 115.59m, 113.63m, null, null, 10,
            new PlanOrder("the average within 3 sessions", PlanPoints.Average, 111.33, 3, PlanPoints.TypicalStop(2), 113.63, null, 7.545, null, [], null, null, 10),
            null, null, false, null, null, null);
        var bought = new PaperTrade("EBAY", ChangeNight, 111.33m, 96.24m, null, null, null, 1, Listed: listed, Target: 141.50m);
        var account = new AccountOrders("Bounce in an uptrend on the S&P 500", false, [bought], [], "pullback")
        {
            Walked = [new PaperTaken(bought, 66, null)],
            Settings = AccountSettings.Example,
            Worth = 100_000m,
        };
        IndexOrders index = new("GSPC", "S&P 500", [row], [account], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var summary = OrderChanges.Of(ChangeNight, ChangePrevious, [index]);
        var book = new OrderStatusBook(ChangeNight, true, OrderStatuses.Of(index, ChangeNight, true));

        Assert.Equal(
            "EBAY, Bounce in an uptrend on the S&P 500: buy 66 shares at $111.33, about $7,348, risking $996 (1% of the account), last day Tue 1 Dec",
            summary.Of(OrderChanges.NewOrders).Single().Shown);

        var fill = summary.Of(OrderChanges.Filled).Single();

        Assert.Equal("EBAY, Bounce in an uptrend on the S&P 500: bought at $111.33; 66 shares, $7,348, risking $996; sells at the next open after a close below $96.24 or at or above $141.50", fill.Shown);
        Assert.Equal("Bought at $111.33: 66 shares, $7,348, risking $996", ReachRecords.Of(ReachChecks.Buy, ReachChecks.Reached, false, 111.33m, 111.00m, new TimeOnly(10, 0), book.Of(fill.Who, "EBAY", listed)).Words);

        // The phone message carries the plain words alone, never an account's size.
        Assert.DoesNotContain("shares", OrderChanges.Message(summary), StringComparison.Ordinal);
        Assert.DoesNotContain("$7,348", OrderChanges.Message(summary), StringComparison.Ordinal);
    }

    [Fact]
    public void AnOrderItsAccountHadNoCashForReadsNotBoughtAndASaleReadsSoldOnEveryLine()
    {
        // The picker's IDXX filled at 730.11 tonight, its account with no cash for it; its DLTR, bought earlier with 60 shares,
        // sold tonight on its stop at 148.06, 60 x (148.06 - 155.50) = -$446.40.
        var idxx = new PaperTrade("IDXX", ChangeNight, 730.11m, 686.60m, null, null, null, 2, Target: 817.13m);
        var dltr = new PaperTrade("DLTR", new DateOnly(2026, 11, 18), 155.50m, 149m, ChangeNight, 148.06m, null, 1, Target: 168m);
        var picker = new PickerAccountOrders(
            OrderChanges.Picker + " on the S&P 500",
            [
                new PickerOrder("IDXX", ChangePrevious, null, idxx, null, null) { Skipped = PaperAccount.UnderTheCash },
                new PickerOrder("DLTR", new DateOnly(2026, 11, 17), null, dltr, null, null) { Shares = 60 },
            ]);
        IndexOrders index = new("GSPC", "S&P 500", [], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [picker] };
        var summary = OrderChanges.Of(ChangeNight, ChangePrevious, [index]);
        var book = new OrderStatusBook(ChangeNight, true, OrderStatuses.Of(index, ChangeNight, true));

        Assert.Empty(summary.Of(OrderChanges.Filled));
        var ended = Assert.Single(summary.Of(OrderChanges.Ended));

        Assert.Equal("IDXX, the AI stock picker on the S&P 500: Not bought in your account: no cash at the open", ended.Shown);
        Assert.Equal("Not bought: " + OrderStatuses.NoFreeCash, ReachRecords.Of(ReachChecks.Buy, ReachChecks.Reached, false, 730.11m, 729m, new TimeOnly(10, 0), book.Of(ended.Who, "IDXX", ChangePrevious)).Words);

        var sold = Assert.Single(summary.Of(OrderChanges.Sold));

        // Charged no trading cost, its money over what its shares cost: 446.40 / 9,330 = 4.8%.
        Assert.Equal("DLTR, the AI stock picker on the S&P 500: sold at $148.06 at the next open after closing under its stop of $149.00; 60 shares, -$446.40, -4.8% of cost, before trading costs", sold.Shown);
        Assert.Equal(("Closed under its stop, sold at $148.06: 60 shares, -$446.40", true), ReachRecords.Of(ReachChecks.Stop, ReachChecks.Below, false, 149m, 147m, new TimeOnly(15, 0), book.Of(sold.Who, "DLTR", new DateOnly(2026, 11, 17))) is var record ? (record.Words, record.Sold) : default);
    }

    // ABC, 99 shares bought at 100.00 and sold at 91.00, its round trip 0.4579 a share: the price fell 9.0%, and the trade made
    // 99 x (91 - 100) - 99 x 0.4579 = -$936.33 on a cost of 99 x 100 + 99 x 0.4579 / 2 = $9,922.67, which is -9.4%. The money's
    // own per cent stands beside it, and the price's move stands alone in the phone message, which carries no account's size.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    [Fact]
    public void ASalesPerCentBesideItsMoneyIsThatMoneyOverItsCostAndAMoveAloneSaysInPrice()
    {
        const string Who = "Breakout on the S&P 400";

        var listed = ChangeNight.AddDays(-10);
        var abc = new PaperTrade("ABC", listed.AddDays(1), 100m, 95m, ChangeNight, 91m, null, 1, Listed: listed) { RoundTrip = 0.4579m };
        var index = new IndexOrders("MID", "S&P 400", [], [new AccountOrders(Who, false, [abc], [], "breakout") { Walked = [new PaperTaken(abc, 99, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var summary = OrderChanges.Of(ChangeNight, ChangePrevious, [index]);
        var sold = Assert.Single(summary.Of(OrderChanges.Sold));

        const string Closed = "sold at $91.00 at the next open after closing under its stop of $95.00";

        Assert.Equal($"ABC, {Who}: {Closed}; 99 shares, -$936.33, -9.4% of cost, with trading costs", sold.Shown);
        Assert.Equal("S" + Closed[1..] + "; 99 shares, -$936.33, -9.4% of cost, with trading costs", sold.Row!.Note);
        Assert.Contains($"- ABC, {Who}: {Closed}, -9.0% in price\n", OrderChanges.Message(summary), StringComparison.Ordinal);

        // The lines earlier nights stored, each read beside the state its trade sold in: the price's move beside the money is
        // taken off and the money's own per cent put after it, worked with what the trade was charged; a trade charged nothing
        // says so; one a part of which sold first is read from the revision its line names, as its one stored price cannot say.
        static OrderStatus State(long shares, decimal paid, decimal at, string reason) =>
            new("MID", Who, "ABC", new DateOnly(2026, 11, 9), OrderStatus.Sold) { BoughtOn = new DateOnly(2026, 11, 10), Paid = paid, Shares = shares, SoldAt = at, On = ChangeNight, Reason = reason };

        var states = new[] { State(99, 100m, 91m, "its stop"), State(10, 50m, 48.5m, "its stop"), State(40, 20m, 21m, "its take-profit for half, at $23.00 on 1 Dec, and the rest on its stop") };

        Assert.Equal(
            [
                "Sold at $91.00 on its stop; 99 shares, -$936.33, -9.4% of cost, with trading costs",
                "Sold under revision 2 at $48.50 on its stop; 10 shares, -$15.00, -3.0% of cost, before trading costs",
                "Sold under revision 2 at $21.00 on its stop; 40 shares, +$39.50, +4.9% of cost, before trading costs",
                "Sold at $21.00 on its stop; 40 shares, +$38.00, +4.7% of cost, with trading costs",
                "Sold at $91.00 on its stop; 99 shares, -$936.33, -9.4% of cost, with trading costs",
                "Sold at $91.00 on its stop; 98 shares, -$900.00",
                "Sold at $91.00 on its stop, -9.0% in price",
                "Sold at $91.00 on its stop, -9.0% in price",
                "Sold half at $23.00 on its take-profit, and holds the rest with its stop at $20.00; 20 of 40 shares, +$60.00",
            ],
            new[]
            {
                "Sold at $91.00 on its stop, -9.0%; 99 shares, -$936.33",
                "Sold under revision 2 at $48.50 on its stop, -3.0%; 10 shares, -$15.00",
                "Sold under revision 2 at $21.00 on its stop, +5.0%; 40 shares, +$39.50",
                "Sold at $21.00 on its stop, +5.0%; 40 shares, +$38.00",
                "Sold at $91.00 on its stop; 99 shares, -$936.33, -9.1% of cost, with trading costs",
                "Sold at $91.00 on its stop, -9.0%; 98 shares, -$900.00",
                "Sold at $91.00 on its stop, -9.0%",
                "Sold at $91.00 on its stop, -9.0% in price",
                "Sold half at $23.00 on its take-profit, and holds the rest with its stop at $20.00; 20 of 40 shares, +$60.00",
            }.Select(words => OrderChanges.SaleWithItsPerCent(words, states)));
    }

    [Fact]
    public void AnAccountPlacesNoOrderForAStockItHolds()
    {
        // An order for EBAY while its account holds EBAY is not placed on the first night the rule binds; the night before it
        // is.
        var night = OrderChanges.OneHoldingFrom;
        var held = new PaperTrade("EBAY", night.AddDays(-7), 100m, 95m, null, null, null, 1);

        PlannedTradeRow Order(DateOnly on) => new("the live Bounce in an uptrend on the S&P 500", "GSPC", "pullback", "EBAY", on, 1, 101m, 95m, null, null, 10,
            new PlanOrder("the average within 3 sessions", PlanPoints.Average, 100, 3, PlanPoints.TypicalStop(2), 95, null, 2, null, [], null, null, 10),
            null, null, false, null, null, null);

        IndexOrders Night(DateOnly on) => new("GSPC", "S&P 500", [Order(on)], [new AccountOrders("Bounce in an uptrend on the S&P 500", false, [held], [], "pullback") { Walked = [new PaperTaken(held, 10, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal));

        Assert.Empty(OrderChanges.Of(night, night.AddDays(-1), [Night(night)]).Of(OrderChanges.NewOrders));
        Assert.Single(OrderChanges.Of(night.AddDays(-1), night.AddDays(-2), [Night(night.AddDays(-1))]).Of(OrderChanges.NewOrders));
    }
}
