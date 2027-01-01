using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a stock that leaves its index in the AI stock picker's accounts, worked by hand: the session it is sold on,
// what is held of it sold at its last stored close, an order still waiting cancelled, and a trade ended before then left as it was.
// see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
public partial class FixtureExpectations
{
    // A pick of Wednesday 30 December, the exchange shut on New Year's Day.
    static readonly DateOnly[] LeaverDays = [new(2026, 12, 30), new(2026, 12, 31), new(2027, 1, 4), new(2027, 1, 5), new(2027, 1, 6), new(2027, 1, 7)];

    static JudgeBars LeaverBars(double[] opens, double[] closes, double[] lows, DateOnly? leavesOn) =>
        new([.. LeaverDays.Take(opens.Length)], opens, closes, lows) { LeavesOn = leavesOn };

    static JudgePlaced PlacedLeaving(JudgeBars bars, string shape = JudgeMenu.Whole) =>
        JudgeAccounts.Placed("AAA", 1, "1 week", shape, 2.0, bars, _ => null, JudgeAccounts.Widths);

    // Opens at 100.50 on the first day, inside its range of 96 to 101, and buys there, its stop 2 under and its take-profit 4 over.
    static JudgeBars HeldAndLeaving(DateOnly? leavesOn, int days = 5) =>
        LeaverBars([.. new[] { 100, 100.5, 101, 102, 103 }.Take(days)], [.. new[] { 100, 101, 101.5, 102.5, 103 }.Take(days)], [.. new[] { 100, 100, 100.5, 101, 102 }.Take(days)], leavesOn);

    [Fact]
    public void AStockThatLeavesItsIndexIsSoldOnTheFirstSessionItIsNoMemberFromTheFirstNightOn()
    {
        Assert.Equal(new DateOnly(2027, 1, 4), LeftItsIndex.FirstNight);

        // One that left before the first night is sold on that night, and one that leaves later on the day it leaves, or the first
        // session after it where the exchange is shut that day.
        Assert.Equal(LeaverDays[2], LeftItsIndex.SoldOn(new(2026, 12, 10), LeaverDays));
        Assert.Equal(LeaverDays[2], LeftItsIndex.SoldOn(new(2027, 1, 4), LeaverDays));
        Assert.Equal(LeaverDays[3], LeftItsIndex.SoldOn(new(2027, 1, 5), LeaverDays));
        Assert.Equal(LeaverDays[2], LeftItsIndex.SoldOn(new(2027, 1, 2), LeaverDays));

        // A member, a stock whose leaving is still to come, and one that left where no session from the first night is stored yet.
        Assert.Null(LeftItsIndex.SoldOn(null, LeaverDays));
        Assert.Null(LeftItsIndex.SoldOn(new(2027, 1, 8), LeaverDays));
        Assert.Null(LeftItsIndex.SoldOn(new(2026, 12, 10), LeaverDays[..2]));
        Assert.Null(LeftItsIndex.SoldOn(new(2026, 12, 10), []));
    }

    [Fact]
    public void WhatIsHeldOfAStockThatLeftIsSoldAtItsLastStoredCloseAndWhatEndedBeforeStandsAsItWas()
    {
        static (DateOnly?, decimal?, string?) Sold(JudgePlaced placed) => placed.Trade is { } trade ? (trade.Ended, trade.Sale, trade.Outcome) : default;

        // Bought at 100.50 on 31 December and still held at 103 on 6 January, where it is a member all the while.
        var member = PlacedLeaving(HeldAndLeaving(null));

        Assert.Equal((LeaverDays[1], 100.5m, (DateOnly?)null), (member.Trade!.Bought, member.Trade.Buy, member.Trade.Ended));

        // Sold on the day it leaves at that day's close, and at the last close stored where the store holds no bar of it that day.
        Assert.Equal((LeaverDays[3], 102.5m, "left the index"), Sold(PlacedLeaving(HeldAndLeaving(LeaverDays[3]))));
        Assert.Equal((LeaverDays[3], 101.5m, "left the index"), Sold(PlacedLeaving(HeldAndLeaving(LeaverDays[3], days: 3))));

        // A pick whose night's run ended after the next day's open buys at the open after it, and is sold as its stock leaves all the same.
        Assert.Equal(
            (LeaverDays[2], 101m, (DateOnly?)LeaverDays[3], (decimal?)102.5m, "left the index"),
            PlacedLeaving(PickerMorning.BuyingFrom(HeldAndLeaving(LeaverDays[3]), LeaverDays[2])).Trade is { } later ? (later.Bought, later.Buy, later.Ended, later.Sale, later.Outcome) : default);

        // The dollar a share it made is half the $2 it risked, and its sale at a close pays for no buy of its day.
        var left = PlacedLeaving(HeldAndLeaving(LeaverDays[2])).Trade!;

        Assert.Equal((1.00m, 0.5), (left.Sale!.Value - left.Buy, JudgeAccounts.ResultOf(left)!.Value));
        Assert.True(PaperAccount.SellsAtTheClose(left));
        Assert.Equal((member.Trade.Buy, member.Trade.Stop, member.Trade.Target, member.Trade.Bought), (left.Buy, left.Stop, left.Target, left.Bought));

        // The dividends it was owed by the sale, and none of what was paid after it.
        var paid = PlacedLeaving(HeldAndLeaving(LeaverDays[3]) with { Dividends = [(LeaverDays[2], 0.40m), (LeaverDays[4], 0.30m)] }).Trade!;

        Assert.Equal([0.40m], paid.Dividends.Select(one => one.AShare));

        // One that closed at its take-profit of 104.50 and sold at the next open is the same trade where the stock left that day or
        // after it, and is sold at the close of the day before where it left then.
        JudgeBars Reached(DateOnly? leavesOn) => LeaverBars([100, 100.5, 102, 106, 107], [100, 101, 105, 106, 107], [100, 100, 101, 105, 106], leavesOn);

        Assert.Equal((LeaverDays[3], (decimal?)106m), PlacedLeaving(Reached(null)).Trade is { } taken ? (taken.Ended!.Value, taken.Sale) : default);
        Assert.Equal(PlacedLeaving(Reached(null)), PlacedLeaving(Reached(LeaverDays[3])));
        Assert.Equal(PlacedLeaving(Reached(null)), PlacedLeaving(Reached(LeaverDays[4])));
        Assert.Equal((LeaverDays[2], 105m, "left the index"), Sold(PlacedLeaving(Reached(LeaverDays[2]))));
    }

    [Fact]
    public void AnOrderStillWaitingAsItsStockLeavesIsCancelledAndHalfAHoldingSoldBeforeItKeepsItsSale()
    {
        static (PaperTrade?, string?, DateOnly?) Ends(JudgePlaced placed) => (placed.Trade, placed.NotBought, placed.DecidedOn);

        // Opened at 103, over its range, and waits a second day: cancelled where the stock leaves that day, and bought at 101 where
        // it leaves the day after, then sold at that day's close.
        JudgeBars SecondDay(DateOnly? leavesOn) => LeaverBars([100, 103, 102, 103], [100, 103, 102, 103.5], [100, 102, 100.8, 102], leavesOn);

        Assert.Equal((null, "left the index", LeaverDays[2]), Ends(PlacedLeaving(SecondDay(LeaverDays[2]))));
        Assert.Equal((LeaverDays[2], 101m, (DateOnly?)LeaverDays[3], (decimal?)103.5m), PlacedLeaving(SecondDay(LeaverDays[3])).Trade is { } sold ? (sold.Bought, sold.Buy, sold.Ended, sold.Sale) : default);

        // A pick of a stock with no bar after its night, waiting still, ends the same way; one its range ended first keeps that.
        Assert.Equal((null, "left the index", LeaverDays[1]), Ends(PlacedLeaving(LeaverBars([100], [100], [100], LeaverDays[1]))));
        Assert.Equal((null, null, null), Ends(PlacedLeaving(LeaverBars([100], [100], [100], null))));

        JudgeBars Never(DateOnly? leavesOn) => LeaverBars([100, 103, 104, 105], [100, 103, 104, 105], [100, 102, 103, 104], leavesOn);

        Assert.Equal((null, BuyRanges.Above, LeaverDays[2]), Ends(PlacedLeaving(Never(LeaverDays[3]))));

        // Half sold at the open of 5 January, 105, and the rest at the close of 106.50 on the 6th, which is $105.75 a share together.
        // Leaving on the 5th the half had still sold that morning, and the rest goes at that day's close, 104.50, for $104.75. Leaving
        // on the 4th, whose close of 104 is what would have sold the half, the whole goes at that close.
        JudgeBars Halves(DateOnly? leavesOn) => LeaverBars([100, 100, 102, 105, 106], [100, 100, 104, 104.5, 106.5], [100, 100, 102, 104, 105], leavesOn);

        static (DateOnly, decimal, DateOnly, decimal, decimal, string) Halved(JudgePlaced placed) =>
            placed.Trade is { } half ? (half.Ended!.Value, half.Sale!.Value, half.HalfSoldOn!.Value, half.HalfSale!.Value, half.RestSale!.Value, half.Outcome!) : default;

        Assert.Equal((LeaverDays[4], 105.75m, LeaverDays[3], 105m, 106.5m, "left the index"), Halved(PlacedLeaving(Halves(LeaverDays[4]), JudgeMenu.HalfThenGiveUp)));
        Assert.Equal((LeaverDays[3], 104.75m, LeaverDays[3], 105m, 104.5m, "left the index"), Halved(PlacedLeaving(Halves(LeaverDays[3]), JudgeMenu.HalfThenGiveUp)));
        Assert.Equal(
            (LeaverDays[2], 104m, (DateOnly?)null, (decimal?)null, (decimal?)null),
            PlacedLeaving(Halves(LeaverDays[2]), JudgeMenu.HalfThenGiveUp).Trade is { } whole ? (whole.Ended!.Value, whole.Sale!.Value, whole.HalfSoldOn, whole.HalfSale, whole.RestSale) : default);

        // What each page and list says of it, the rest of a half sold first said as a sale is.
        Assert.Equal(
            "its take-profit for half, at $105.00 on Tue 5 Jan, and the rest as it left the index, at $106.50",
            OrderChanges.SoldWhy(PlacedLeaving(Halves(LeaverDays[4]), JudgeMenu.HalfThenGiveUp).Trade!, false));
        Assert.Equal("it left the index", PickerNotBought.Why(LeftItsIndex.Why));
        Assert.Equal("not bought: it left the index", PickerNotBought.Words(LeftItsIndex.Why));
        Assert.Equal("It had left its index by 4 Jan, so the account no longer buys it. Cancel the order at your broker.", RemoveReasons.Sentence(PickerNotBought.LeftOrder, LeaverDays[2]));
        Assert.Contains(RemoveReasons.Every, one => one.Reason == PickerNotBought.LeftOrder);
        Assert.False(PickerNotBought.OutsideItsRange(PickerNotBought.Why(LeftItsIndex.Why)));
        Assert.Equal(RuleWording.IndexFamilies.LeftTheIndex, LeftItsIndex.Why);
    }

    // UPP is held at its cost and leaves at 102 for half its risk; the member beside it, MEM, is still held. Each random pick and
    // member is sold by the same rule as the pick itself, so a pick that left is read against one that did not only once both ended.
    [Fact]
    public void TheRandomPicksSellAStockThatLeftTheSameWay()
    {
        static IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)> Rows(double[] opens, double[] closes) =>
            [.. opens.Select((open, at) => (LeaverDays[at], open, closes[at], Math.Min(open, closes[at])))];

        var bars = new Dictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>>
        {
            // UPP's bars stop as it leaves on 5 January, a session the index still trades by MEM's.
            ["UPP"] = Rows([100, 100, 101], [100, 101, 102]),
            ["MEM"] = Rows([100, 100, 99, 100, 101], [100, 99, 100, 101, 101]),
        };

        PaperTrade? Of(string ticker, IReadOnlyDictionary<string, DateOnly>? left) =>
            new PickerWalk(bars, (_, _, _) => null, left: left).TradeOf(ticker, LeaverDays[0], "1 week", JudgeMenu.Whole, 1, 2.0);

        var gone = new Dictionary<string, DateOnly> { ["UPP"] = LeaverDays[3] };

        Assert.Equal((LeaverDays[3], 102m), Of("UPP", gone) is { } sold ? (sold.Ended!.Value, sold.Sale!.Value) : default);
        Assert.Null(Of("UPP", null)!.Ended);
        Assert.Null(Of("MEM", gone)!.Ended);
    }

    // An account of $10,000 with all of it in 100 shares at $100, half sold at the open of a day for $120 a share and the rest sold as
    // the stock leaves its index four days later: that day's buy is decided on the half's $6,000 whether or not the rest has gone yet,
    // so the shares it bought are the same before the stock leaves and after. Fifty shares at cost and $6,000 are worth $11,000, a
    // tenth of it at risk buys 110 shares at $50 over a stop of $40, and $500 is left.
    // see: A sale at the close pays for no buy of its own day
    [Fact]
    public void AHalfSoldAtAnOpenStillPaysForThatDaysBuyOnceTheRestIsSoldAsTheStockLeaves()
    {
        var gone = PlanOrderWords.LastDay(ClosesNext, 4);
        PaperTrade held = AllIn() with { HalfSoldOn = ClosesNext, HalfSale = 120m };
        PaperTrade left = held with { Ended = gone, Sale = 115m, RestSale = 110m, Outcome = LeftItsIndex.Why };

        Assert.True(PaperAccount.SellsAtTheClose(left));
        Assert.False(PaperAccount.PartsSellAtTheClose(left));
        Assert.Equal((110L, (string?)null, 500m), BoughtOn(ClosesNext, held));
        Assert.Equal((110L, (string?)null, 500m), BoughtOn(ClosesNext, left));

        // A monthly strategy's half is sold at a close, and one that sells at the next open sells its half there but where its stock
        // never opened again.
        PaperTrade monthly = held with { BookHoldings = 1 };

        Assert.True(PaperAccount.PartsSellAtTheClose(monthly));
        Assert.False(PaperAccount.PartsSellAtTheClose(monthly with { AtTheNextOpen = true }));
        Assert.False(PaperAccount.PartsSellAtTheClose(monthly with { AtTheNextOpen = true, HalfFiredOn = ClosesFirst }));
        Assert.True(PaperAccount.PartsSellAtTheClose(monthly with { AtTheNextOpen = true, HalfFiredOn = ClosesNext }));

        // The rest, sold at a close, pays for no buy of its own day: a buy the day the stock leaves finds the half's $6,000 and no more.
        Assert.Equal((110L, (string?)null), BoughtOn(gone, left) is var last ? (last.Shares, last.Skipped) : default);

        // The audit works the buy's cash again the same way: the half's $6,000 pays for 110 shares at $50 where the stock has left since
        // as where it has not, and for none where the half was a monthly strategy's, sold at that day's close.
        bool Unpaid(PaperTrade trade) =>
            AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(trade, 100), Took(TheBuy(ClosesNext), 110)], settings: AuditSettings(10_000m))).Any(line => line.Contains(AccountAudit.Cash, StringComparison.Ordinal));

        Assert.Equal((false, false, true), (Unpaid(held), Unpaid(left), Unpaid(monthly)));
    }

    // The same half and leaving in a shared account: the half's money pays for the buy of the day it was sold at the open of.
    // see: A sale at the close pays for no buy of its own day
    [Fact]
    public void ASharedAccountsHalfSoldAtAnOpenPaysForThatDaysBuyOnceItsStockHasLeft()
    {
        PaperTrade left = AllIn() with { HalfSoldOn = ClosesNext, HalfSale = 120m, Ended = PlanOrderWords.LastDay(ClosesNext, 4), Sale = 115m, RestSale = 110m, Outcome = LeftItsIndex.Why };

        long Shares(bool? partsAtTheClose) =>
            SharedAccount.Walk(
                new AccountSettings(10_000m, 10m, 1m),
                [new SharedOrder(left, 0, SellsAtTheClose: true) { PartsAtTheClose = partsAtTheClose }, new SharedOrder(TheBuy(ClosesNext), 1)],
                PartSessions(left.Ended!.Value),
                (order, _) => order.Trade.Buy,
                SharedCash.Turns).Orders.Single(one => one.Order.Trade.Ticker == "NEXT").Shares;

        Assert.Equal((110L, 0L, 0L), (Shares(PaperAccount.PartsSellAtTheClose(left)), Shares(true), Shares(null)));
    }

    // Ten stocks at $300, 33 shares of each, leave the shared account on paper $1,000. Half of the first sells at the open of the 6th and
    // its rest at the close of the 8th, as it leaves its index. An order at $50 over a stop of $35 costs more than $1,000 and less than
    // $5,000, so the half's money buys AAA on the 6th, and nothing is left to buy BBB on the 8th, whose sale comes at that day's close.
    // see: A sale at the close pays for no buy of its own day
    [Fact]
    public async Task TheSharedAccountOnPaperIsPaidForAHalfThatMorningAndForTheRestOnlyAtTheCloseItsStockLeftOn()
    {
        var held = Enumerable.Range(0, 10).Select(at => SharedOrderOf("QQ" + at, at + 1, buy: 300m, stop: 270m)).ToArray();

        held[0] = held[0] with { HalfSoldOn = SharedDays[3], HalfSale = 300m, Ended = SharedLast, Sale = 300m, RestSale = 300m, Outcome = LeftItsIndex.Why };

        var worked = SharedWorkedOf(SharedViewOf(
            SetupFamilies.Pullback,
            PaperAccountView.Live,
            [.. held.Append(SharedOrderOf("AAA", day: 6, stop: 35m)).Append(SharedOrderOf("BBB", day: 8, stop: 35m)).Select(trade => (trade, (string?)null))]));
        var walk = await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast);

        Assert.All(walk.Orders.Take(10), one => Assert.Equal(33L, one.Shares));
        Assert.Equal(["AAA bought", "BBB " + PaperAccount.UnderTheCash], OfferedBy(walk)[10..]);
        Assert.InRange(walk.Orders[10].Shares * 50m, 1_000.01m, 5_000m);
    }
}
