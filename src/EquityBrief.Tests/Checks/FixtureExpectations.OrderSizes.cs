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
        Assert.Equal("66 shares, about $7,348, risking $996", OrderChanges.OnYourAccount(AccountSettings.Example, 111.33m, 96.24m));

        // AIZ at 328.18 over 316.58 risks 11.60 a share, so $1,000 would buy 86 shares; the tenth of the account, $10,000 /
        // 328.18, caps it at 30: about $9,845, risking 30 x 11.60 = $348.
        Assert.Equal("30 shares at $328.18, about $9,845, capped at 10% of the account; risking $348", OrderChanges.SizeWords(AccountSettings.Example, 100_000m, 328.18m, 316.58m));
        Assert.Equal("30 shares, about $9,845, risking $348", OrderChanges.OnYourAccount(AccountSettings.Example, 328.18m, 316.58m));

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

        Assert.Equal("DLTR, the AI stock picker on the S&P 500: sold at $148.06 at the next open after closing under its stop of $149.00, -4.8%; 60 shares, -$446.40", sold.Shown);
        Assert.Equal(("Closed under its stop, sold at $148.06: 60 shares, -$446.40", true), ReachRecords.Of(ReachChecks.Stop, ReachChecks.Below, false, 149m, 147m, new TimeOnly(15, 0), book.Of(sold.Who, "DLTR", new DateOnly(2026, 11, 17))) is var record ? (record.Words, record.Sold) : default);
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
