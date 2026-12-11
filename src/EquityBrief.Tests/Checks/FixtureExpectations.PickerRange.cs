using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: every AI stock picker version buys within the approved range from the night of 2026-11-24, worked
// by hand over constructed sessions: a pick of that night opening inside its range bought at the open, one opening above it
// bought at the ceiling where the price comes back within the order's sessions and not bought above where it does not, one
// opening under the floor not bought below, one whose order is still standing neither; and a pick of an earlier night bought
// at the open as it was.
// see: Every picker version buys within the approved range from the night of 2026-11-24, the picks of earlier nights bought at the open as they were
public partial class FixtureExpectations
{
    static readonly DateOnly RangeNight = new(2026, 11, 24);

    static JudgeBars RangeBars(double[] opens, double[] closes, double[] lows) =>
        new([.. Enumerable.Range(0, opens.Length).Select(at => RangeNight.AddDays(at))], opens, closes, lows);

    [Fact]
    public void APickerPickFromTheRangesFirstNightBuysWithinItsRangeAndOneOutsideItNamesItsSideAsWorkedByHand()
    {
        // The width approved: a ceiling half a typical move above the close and a floor 2 under it. A close of 100 and a move
        // of 2 set a range of 96 to 101; a pick of the night before sets none, and buys at the open.
        Assert.Equal(new RangeWidths(0.5, 2), JudgeAccounts.Widths);
        Assert.Equal(new BuyRange(101, 96), JudgeAccounts.RangeOf(RangeNight, 100m, 2.0));
        Assert.Null(JudgeAccounts.RangeOf(RangeNight.AddDays(-1), 100m, 2.0));
        Assert.Null(JudgeAccounts.WidthsOn(RangeNight.AddDays(-1)));
        Assert.Equal(JudgeAccounts.Widths, JudgeAccounts.WidthsOn(RangeNight));

        var widths = JudgeAccounts.Widths;

        // Inside: an open of 100.5 buys at 100.5, a week's stop 2 under it at 98.5 and its target 4 over it at 104.5.
        var inside = JudgeAccounts.Placed("AAA", 1, "1 week", JudgeMenu.Whole, 2.0, RangeBars([100, 100.5, 101], [100, 101, 101], [100, 100, 100.5]), _ => null, widths);

        Assert.Null(inside.NotBought);
        Assert.Equal((RangeNight.AddDays(1), 100.5m, 98.5m, 104.5m), (inside.Trade!.Bought, inside.Trade.Buy, inside.Trade.Stop!.Value, inside.Trade.Target!.Value));

        // Above and back: an open of 103 over the ceiling of 101 places an order there; the next session opens at 102 and
        // trades down to 100.8, so it fills at 101 on that session, its stop 99 and its target 105 from the price paid. A close
        // of 106 on the session after sells at the next open, 107: 3 risks.
        var back = JudgeAccounts.Placed("BBB", 1, "1 week", JudgeMenu.Whole, 2.0, RangeBars([100, 103, 102, 104, 107], [100, 103, 102, 106, 107], [100, 102, 100.8, 103, 107]), _ => null, widths);

        Assert.Equal((RangeNight.AddDays(2), 101m, 99m, 105m, RangeNight.AddDays(4), 107m), (back.Trade!.Bought, back.Trade.Buy, back.Trade.Stop!.Value, back.Trade.Target!.Value, back.Trade.Ended!.Value, back.Trade.Sale!.Value));
        Assert.Equal(3.0, JudgeAccounts.ResultOf(back.Trade));

        // Above and not back within the 2 sessions: not bought, above; under the floor of 96: not bought, below.
        var above = JudgeAccounts.Placed("CCC", 1, "1 week", JudgeMenu.Whole, 2.0, RangeBars([100, 103, 104, 105], [100, 103, 104, 105], [100, 102, 103, 104]), _ => null, widths);
        var below = JudgeAccounts.Placed("DDD", 1, "1 week", JudgeMenu.Whole, 2.0, RangeBars([100, 95, 95], [100, 95, 95], [100, 94, 94]), _ => null, widths);

        Assert.Equal((null, BuyRanges.Above), (above.Trade, above.NotBought));
        Assert.Equal((null, BuyRanges.Below), (below.Trade, below.NotBought));

        // An order still standing on the last session held is neither bought nor not bought.
        var standing = JudgeAccounts.Placed("EEE", 1, "1 week", JudgeMenu.Whole, 2.0, RangeBars([100, 103], [100, 103], [100, 102]), _ => null, widths);

        Assert.Equal((null, null), (standing.Trade, standing.NotBought));

        // With no widths, the same bars as the pick above its range buy at the open, 103, as a pick of an earlier night does.
        var open = JudgeAccounts.Placed("CCC", 1, "1 week", JudgeMenu.Whole, 2.0, RangeBars([100, 103, 104, 105], [100, 103, 104, 105], [100, 102, 103, 104]), _ => null);

        Assert.Equal((RangeNight.AddDays(1), 103m, (string?)null), (open.Trade!.Bought, open.Trade.Buy, open.NotBought));
    }

    // A pick whose stock split 2 for 1 after its night, worked by hand: its bars are drawn on the newest shares, half the prices
    // above, and its typical move of 2, read on the night's shares, is carried onto them as 1. The range is 48 to 50.5, the order
    // at 50.5 fills on the second session, its stop 49.5 and its target 52.5, and it sells at the open of 53.5: the same trade
    // as the pick above and back at half its prices, 3 risks. Carried as 2 its range would be 46 to 51 and it would fill at 51.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    [Fact]
    public void APickWhoseStockSplitAfterItsNightIsPlacedWithItsRangeRiskAndStopOnTheSharesItFillsOn()
    {
        var widths = JudgeAccounts.Widths;
        var split = RangeBars([50, 51.5, 51, 52, 53.5], [50, 51.5, 51, 53, 53.5], [50, 51, 50.4, 51.5, 53.5]) with { Splits = 0.5 };
        var placed = JudgeAccounts.Placed("BBB", 1, "1 week", JudgeMenu.Whole, 2.0, split, _ => null, widths);

        Assert.Equal((RangeNight.AddDays(2), 50.5m, 49.5m, 52.5m, RangeNight.AddDays(4), 53.5m), (placed.Trade!.Bought, placed.Trade.Buy, placed.Trade.Stop!.Value, placed.Trade.Target!.Value, placed.Trade.Ended!.Value, placed.Trade.Sale!.Value));
        Assert.Equal(3.0, JudgeAccounts.ResultOf(placed.Trade));

        // The same plan bought on a member that split is read in its own risk on the same shares: its result against the pick's
        // is the same as before the split.
        var unsplit = RangeBars([100, 103, 102, 104, 107], [100, 103, 102, 106, 107], [100, 102, 100.8, 103, 107]);

        Assert.Equal(JudgeAccounts.AgainstEveryMember(0, "1 week", JudgeMenu.Whole, [(unsplit, 2.0)]), JudgeAccounts.AgainstEveryMember(0, "1 week", JudgeMenu.Whole, [(split, 2.0)]));

        // The picker's bars as the store reads them: the night stored at 50 after the split and traded at 100 carries a split of
        // a half after it, and each later session none; drawn at 50 on the newest shares.
        var bars = EquityBrief.Data.PaperReads.PickerBars([(RangeNight, 50, 50, 50, 100), (RangeNight.AddDays(1), 51.5, 51.5, 51, 51.5), (RangeNight.AddDays(2), 51, 51, 50.4, 51)]);

        Assert.Equal([0.5, 1, 1], bars.Select(bar => bar.Splits));
        Assert.Equal([50.0, 51.5, 51], bars.Select(bar => bar.Close));

        // The picker page's walk carries the same splits onto the bars it places a pick over.
        var walk = new PickerWalk(
            new Dictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>> { ["BBB"] = [.. bars.Select(bar => (bar.Session, bar.Open, bar.Close, bar.Low))] },
            (_, _, _) => null,
            new Dictionary<string, IReadOnlyList<double>> { ["BBB"] = [.. bars.Select(bar => bar.Splits)] });

        Assert.Equal(0.5, walk.BarsFrom("BBB", RangeNight)!.Splits);
        Assert.Equal(1, walk.BarsFrom("BBB", RangeNight.AddDays(1))!.Splits);
    }
}
