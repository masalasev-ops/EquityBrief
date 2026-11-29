using EquityBrief.Core.Loop;
using Xunit;

namespace EquityBrief.Tests.Checks;

// How a plan tends to end, worked by hand: the random walk's odds, the trades out of 10, how long a move takes and the
// distances a card states.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public partial class FixtureExpectations
{
    // One day, a stop and a take-profit each one typical move from the buy: the day's close falls a move or more with the normal
    // curve's tail beyond one, 0.1586553, rises a move or more as often, and stays between the rest, 0.6826895. Out of 10: 1.59,
    // 6.83 and 1.59, floors 1, 6 and 1, the two left to the largest remainders, the time's 0.83 and then the take-profit's 0.59
    // before the stop's equal one: 2, 7 and 1.
    [Fact]
    public void TheRandomOddsOfAOneDayPlanAreTheNormalCurvesTails()
    {
        Assert.Equal(0.5, PlanOdds.Normal(0), 7);
        Assert.Equal(0.975002, PlanOdds.Normal(1.96), 5);
        Assert.Equal(0.1586553, PlanOdds.Normal(-1), 6);

        var day = PlanOdds.Random(1, 1, 1)!;

        Assert.Equal(0.1586553, day.Take, 6);
        Assert.Equal(0.1586553, day.Stop, 6);
        Assert.Equal(0.6826895, day.Time, tolerance: 1e-6);
        Assert.Equal((2, 7, 1), PlanOdds.OutOfTen(day));

        Assert.Null(PlanOdds.Random(0, 1, 1));
        Assert.Null(PlanOdds.Random(1, 1, 0));
        Assert.Null(PlanOdds.Random(1, -1, 5));
    }

    // Two days, the stop 2 moves under the buy and the take-profit 4 above: stopped on the first day with the tail beyond 2, and
    // on the second where the first close stood at x between the two and the next step fell past the stop, the first day's
    // density times the tail beyond 2 plus x, worked here by Simpson's rule over 4,000 intervals, independent of the grid; the
    // take-profit the same way above. The grid agrees to within a thousandth.
    [Fact]
    public void TheRandomOddsOfATwoDayPlanMatchTheIntegralWorkedApart()
    {
        double Density(double x) => Math.Exp(-x * x / 2) / Math.Sqrt(2 * Math.PI);

        double Simpson(Func<double, double> f, double from, double to, int intervals = 4000)
        {
            var width = (to - from) / intervals;
            var sum = f(from) + f(to);

            for (var at = 1; at < intervals; at++)
            {
                sum += f(from + (at * width)) * (at % 2 == 1 ? 4 : 2);
            }

            return sum * width / 3;
        }

        var stop = PlanOdds.Normal(-2) + Simpson(x => Density(x) * PlanOdds.Normal(-2 - x), -2, 4);
        var take = 1 - PlanOdds.Normal(4) + Simpson(x => Density(x) * (1 - PlanOdds.Normal(4 - x)), -2, 4);
        var worked = PlanOdds.Random(2, 4, 2)!;

        Assert.Equal(stop, worked.Stop, 3);
        Assert.Equal(take, worked.Take, 3);
        Assert.Equal(1, worked.Take + worked.Time + worked.Stop, 6);

        // Over 20 days the same plan stops nearer twice as often as it takes profit, the stop being half as far: no drift.
        var month = PlanOdds.Random(2, 4, 20)!;

        Assert.True(month.Stop > month.Take, $"stop {month.Stop}, take {month.Take}");
        Assert.True(month.Stop > 0.3 && month.Stop < 0.6, $"stop {month.Stop}");
    }

    // A move of 4 typical days usually takes 16 trading days, about 3 weeks; one of 2, 4 days, about 1 week, at least one; none
    // with no take-profit. The distances: from a buy of $100 with a typical move of $2, a stop at $96 is 4.0% down and 2 typical
    // days' moves, a take-profit at $108 8.0% up and 4; with a move of $4 the stop is 1 typical day's move; with none, the
    // percentage alone.
    [Fact]
    public void HowLongAMoveTakesAndADistanceInPercentAndTypicalMovesAreWorkedByHand()
    {
        Assert.Equal(3, PlanOdds.Weeks(4));
        Assert.Equal(1, PlanOdds.Weeks(2));
        Assert.Equal(1, PlanOdds.Weeks(0.5));
        Assert.Null(PlanOdds.Weeks(null));
        Assert.Equal("A move of this size usually takes this stock about 3 weeks.", PlanOdds.WeeksLine(3));
        Assert.Equal("A move of this size usually takes this stock about 1 week.", PlanOdds.WeeksLine(1));

        Assert.Equal("4.0% down, 2 typical days' moves", PlanOdds.DistanceWords(100m, 96m, 2));
        Assert.Equal("8.0% up, 4 typical days' moves", PlanOdds.DistanceWords(100m, 108m, 2));
        Assert.Equal("4.0% down, 1 typical day's move", PlanOdds.DistanceWords(100m, 96m, 4));
        Assert.Equal("4.0% down", PlanOdds.DistanceWords(100m, 96m, null));

        Assert.Equal("On average, setups like it made $0.31 per $1 risked after costs.", PlanOdds.MeanLine(0.3149));
        Assert.Equal("On average, setups like it made -$0.12 per $1 risked after costs.", PlanOdds.MeanLine(-0.1151));
        Assert.Equal(PlanOdds.MoreOften, PlanOdds.Compared(PlanOdds.Of(5, 3, 2), new PlanChance(0.3, 0.4, 0.3)));
        Assert.Equal(PlanOdds.NoBetter, PlanOdds.Compared(PlanOdds.Of(3, 4, 3), new PlanChance(0.3, 0.4, 0.3)));
    }
}
