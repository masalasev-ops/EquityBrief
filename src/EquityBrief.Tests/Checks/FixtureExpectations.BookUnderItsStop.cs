using EquityBrief.Core.Loop;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the phase 24 seventh review's mutation m7, which survived: a book buys at the open whatever it opens at, its stop standing
// off the close it chose the stock at, so a holding bought at or under its stop is walked as any other, where a rule's order is
// never filled there. Worked by hand: bought at 94.00 under its stop of 95.00, the day closes at 94.50, under the stop, so the book
// sells at that close, the whole holding at 94.50 on the day it bought; a rule's order filled at the same price is no trade.
// see: A book holding's stop and take-profit sell at the close past them, and its order line says so
public partial class FixtureExpectations
{
    [Fact]
    public void ABookBoughtAtOrUnderItsStopIsWalkedAndARulesOrderThereIsNot()
    {
        double[] opens = [94.0, 95.0];
        double[] highs = [96.0, 96.0];
        double[] lows = [93.0, 94.0];
        double[] closes = [94.5, 95.5];
        var sale = new PlanSale(null, null, []);

        var book = DuringTheDay.Walk(opens, highs, lows, closes, 0, 94.0, true, 95.0, sale, 10, default, null, new BookEnds(95.0));

        Assert.NotNull(book);
        Assert.Equal((0, PlanPoints.Stopped), (book.Ended, book.End));
        Assert.Equal(94.5, book.Sold, 9);

        Assert.Null(DuringTheDay.Walk(opens, highs, lows, closes, 0, 94.0, true, 95.0, sale, 10));
        Assert.NotNull(DuringTheDay.Walk(opens, highs, lows, closes, 0, 95.0, true, 95.0, sale, 10, default, null, new BookEnds(95.0)));
    }
}
