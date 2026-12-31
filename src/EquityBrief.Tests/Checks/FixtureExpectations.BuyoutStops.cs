using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a pick of the AI stock picker's, or of any account it is compared with, whose company is being bought out,
// and the fixed 5's end, each worked by hand over constructed sessions: a buyout standing on a morning a pick could buy ends its order
// before that open and leaves a trade bought already as it was, the random picks leave out a stock being bought out that morning, and
// the account that was stopped sells what it holds at the open it closed on and cancels what waits.
public partial class FixtureExpectations
{
    static DealDay Stands(int day) => new(RangeNight.AddDays(day), true);

    static DealDay NoLonger(int day) => new(RangeNight.AddDays(day), false);

    static JudgePlaced PlacedOver(JudgeBars bars, params DealDay[] deals) =>
        JudgeAccounts.Placed("AAA", 1, "1 week", JudgeMenu.Whole, 2.0, bars with { Deals = deals }, _ => null, JudgeAccounts.Widths);

    // The bars of the range's own expectations: one opening at 100.5 inside its range of 96 to 101 and buying there the day after its
    // night; one opening over it and buying at 101 on the second day; one opening over it and never back; and one still waiting.
    static JudgeBars BuysTheFirstDay => RangeBars([100, 100.5, 101, 102, 103], [100, 101, 101, 102, 103], [100, 100, 100.5, 101, 102]);

    static JudgeBars BuysTheSecondDay => RangeBars([100, 103, 102, 104, 107], [100, 103, 102, 106, 107], [100, 102, 100.8, 103, 107]);

    static JudgeBars NeverComesBack => RangeBars([100, 103, 104, 105], [100, 103, 104, 105], [100, 102, 103, 104]);

    static JudgeBars StillWaits => RangeBars([100, 103], [100, 103], [100, 102]);

    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    [Fact]
    public void ABuyoutStandingOnAMorningAPickCouldBuyEndsItsOrderBeforeThatOpenAndLeavesABoughtTradeAsItWas()
    {
        (string?, DateOnly?) Ends(JudgeBars bars, params DealDay[] deals) => PlacedOver(bars, deals) is { Trade: null } placed ? (placed.NotBought, placed.DecidedOn) : ("bought", null);

        (string?, DateOnly?) buyout = (PickerNotBought.Buyout, RangeNight.AddDays(1));

        // A deal told before the first morning, or on it, stops the buy that morning; one that had ended by then stops none, and one
        // that ended after it had stopped it leaves the order ended.
        Assert.Equal(buyout, Ends(BuysTheFirstDay, Stands(1)));
        Assert.Equal(buyout, Ends(BuysTheFirstDay, Stands(-400)));
        Assert.Equal(buyout, Ends(BuysTheFirstDay, Stands(1), NoLonger(2)));
        Assert.Equal(("bought", null), Ends(BuysTheFirstDay, Stands(-5), NoLonger(1)));

        // Told and ended for the same morning, the later of the two stands.
        Assert.Equal(("bought", null), Ends(BuysTheFirstDay, Stands(1), NoLonger(1)));

        // Told the day after the buy, the trade is the one it was with no deal at all, sale and stop and dates.
        Assert.Equal(PlacedOver(BuysTheFirstDay), PlacedOver(BuysTheFirstDay, Stands(2)));
        Assert.Equal((RangeNight.AddDays(1), 100.5m), PlacedOver(BuysTheFirstDay, Stands(2)).Trade is { } bought ? (bought.Bought, bought.Buy) : default);

        // An order at the top of its range is stopped on its second morning, before the price that would have filled it, and told on
        // the third its trade stands.
        Assert.Equal((PickerNotBought.Buyout, RangeNight.AddDays(2)), Ends(BuysTheSecondDay, Stands(2)));
        Assert.Equal(PlacedOver(BuysTheSecondDay), PlacedOver(BuysTheSecondDay, Stands(3)));

        // An order that would never have filled ends on the buyout where that came first, and by its range where it did not.
        Assert.Equal((PickerNotBought.Buyout, RangeNight.AddDays(2)), Ends(NeverComesBack, Stands(2)));
        Assert.Equal((BuyRanges.Above, RangeNight.AddDays(2)), Ends(NeverComesBack, Stands(3)));

        // An order still waiting ends at once, and waits on where the deal is told from a day not yet come.
        Assert.Equal(buyout, Ends(StillWaits, Stands(1)));
        Assert.Equal((null, null), Ends(StillWaits, Stands(2)));

        // A pick with no range, as every pick before the ranges, is stopped the same way.
        var open = JudgeAccounts.Placed("AAA", 1, "1 week", JudgeMenu.Whole, 2.0, NeverComesBack with { Deals = [Stands(1)] }, _ => null);

        Assert.Equal((null, PickerNotBought.Buyout, RangeNight.AddDays(1)), (open.Trade, open.NotBought, open.DecidedOn));

        // What each page and list says of it.
        Assert.Equal("its company is being bought out", PickerNotBought.Why(PickerNotBought.Buyout));
        Assert.Equal("not bought: its company is being bought out", PickerNotBought.Words(PickerNotBought.Buyout));
        Assert.False(PickerNotBought.OutsideItsRange(PickerNotBought.Why(PickerNotBought.Buyout)));
        Assert.True(PickerNotBought.OutsideItsRange(PickerNotBought.Why(BuyRanges.Above)));
    }

    // Two stocks bought at 100 the day after the night with a stop at 98 and a take-profit at 104: UPP closes at 104 and sells at the
    // next open, 105, for 2.5 times its risk; DWN closes at 97 and sells at the next open, 96, for 2 times lost. A pick that broke even
    // is 0.25 behind the two, and 2.5 behind UPP alone.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    [Fact]
    public void TheRandomPicksLeaveOutAStockBeingBoughtOutThatMorning()
    {
        static IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)> Rows(double[] opens, double[] closes) =>
            [.. opens.Select((open, at) => (RangeNight.AddDays(at), open, closes[at], Math.Min(open, closes[at])))];

        var bars = new Dictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>>
        {
            ["UPP"] = Rows([100, 100, 101, 105, 106], [100, 101, 104, 105, 106]),
            ["DWN"] = Rows([100, 100, 99, 96, 96], [100, 99, 97, 96, 96]),
        };

        double? Over(params (string Ticker, DealDay Day)[] told) =>
            new PickerWalk(bars, (_, _, _) => null, deals: told.GroupBy(one => one.Ticker).ToDictionary(own => own.Key, own => (IReadOnlyList<DealDay>)[.. own.Select(one => one.Day)]))
                .OverOf("UPP", RangeNight, "1 week", JudgeMenu.Whole, 1, 0, ["UPP", "DWN"], (_, _) => 2.0);

        Assert.Equal(-0.25, Over()!.Value, 10);
        Assert.Equal(-2.5, Over(("DWN", Stands(1)))!.Value, 10);
        Assert.Equal(-0.25, Over(("DWN", Stands(2)))!.Value, 10);
        Assert.Null(Over(("DWN", Stands(1)), ("UPP", Stands(0))));
    }

    // The fixed 5's stop, over the sessions above and the open it closed on moved along them.
    // see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled
    [Fact]
    public void AStoppedAccountSellsWhatItHoldsAtTheOpenItClosedOnCancelsWhatWaitsAndLeavesWhatEndedBefore()
    {
        Assert.Equal(new DateOnly(2027, 1, 4), StoppedFixedFive.ClosesOn);

        static JudgePlaced Stopped(JudgeBars bars, int closesOn) => StoppedFixedFive.Of(PlacedOver(bars), bars, RangeNight.AddDays(closesOn));

        // Bought at 100.50 on the first day and closed on the third: sold at that open, $102, with the $0.40 a share paid on the second
        // day and none of what was paid after the sale.
        var paid = BuysTheFirstDay with { Dividends = [(RangeNight.AddDays(2), 0.40m), (RangeNight.AddDays(4), 0.30m)] };
        var closed = Stopped(paid, 3).Trade!;

        Assert.Equal((RangeNight.AddDays(1), 100.5m, RangeNight.AddDays(3), 102m, ReplacedTrades.Closed), (closed.Bought, closed.Buy, closed.Ended, closed.Sale, closed.Outcome));
        Assert.Equal([0.40m], closed.Dividends.Select(one => one.AShare));

        // An order still waiting that morning is cancelled, one filled before it is sold at that open, and one its range had ended by
        // then stays as it ended.
        var waiting = Stopped(BuysTheSecondDay, 2);

        Assert.Equal((null, PickerNotBought.Stopped, RangeNight.AddDays(2)), (waiting.Trade, waiting.NotBought, waiting.DecidedOn));
        Assert.Equal((RangeNight.AddDays(3), 104m), Stopped(BuysTheSecondDay, 3).Trade is { } sold ? (sold.Ended!.Value, sold.Sale!.Value) : default);
        Assert.Equal((null, BuyRanges.Above, RangeNight.AddDays(2)), Stopped(NeverComesBack, 3) is var ended ? (ended.Trade, ended.NotBought, ended.DecidedOn) : default);
        Assert.Equal("cancelled because its version was replaced", PickerNotBought.Words(PickerNotBought.Stopped));

        // A trade sold on its take-profit at the open of the fourth day is the same trade where the account closed at that open or
        // after it, and everything stands as it was until the open comes.
        Assert.Equal(PlacedOver(BuysTheSecondDay), Stopped(BuysTheSecondDay, 4));
        Assert.Equal(PlacedOver(BuysTheFirstDay), Stopped(BuysTheFirstDay, 5));

        // Bought at 100 with half to sell at 104: its close of 104 on the second day sells half at the third day's open, 105, and the
        // rest goes at the fourth's, 106, which is $105.50 a share together. Closed on the third day, the whole goes at 105.
        var halves = RangeBars([100, 100, 102, 105, 106, 107], [100, 100, 104, 104, 106, 107], [100, 100, 102, 104, 105, 106]);

        Core.Cards.PaperTrade Halved(int closesOn) =>
            StoppedFixedFive.Of(JudgeAccounts.Placed("AAA", 1, "1 week", JudgeMenu.HalfThenGiveUp, 2.0, halves, _ => null), halves, RangeNight.AddDays(closesOn)).Trade!;

        Assert.Equal((RangeNight.AddDays(4), 105.5m, RangeNight.AddDays(3), 105m, 106m), Halved(4) is var half ? (half.Ended, half.Sale, half.HalfSoldOn, half.HalfSale, half.RestSale) : default);
        Assert.Equal((RangeNight.AddDays(3), 105m, null, null, null), Halved(3) is var whole ? (whole.Ended, whole.Sale, whole.HalfSoldOn, whole.HalfSale, whole.RestSale) : default);
    }
}
