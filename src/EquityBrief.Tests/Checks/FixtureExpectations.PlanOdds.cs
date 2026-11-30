using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Xunit;

namespace EquityBrief.Tests.Checks;

// How a plan tends to end, worked by hand: the random walk's odds, the trades out of 10, how long a move takes and the
// distances a card states.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public partial class FixtureExpectations
{
    // The rows the plan odds add: the desk's catalogue and matrix rows, its store's row and Home's row of the block.
    internal static string[] PlanOddsRows => [.. ComponentAccess.PlanOddsDeskRows, .. SchemaColumns.PlanOddsStoreRows, .. Reading.ReadSurface.PlanOddsScreenRows];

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

    // A past case walked under a card's plan scaled to its own typical move, by hand: a stock flat at a close of 100 with a high
    // of 101 and a low of 99, so its typical daily move on the night is 2; bought at the next open of 100, a plan of 1 move under
    // and 2 above stops at 98 and takes profit at 104. UPP closes at 105 on its second session and sells at the take-profit at
    // the next open of 105, as the walks sell; DWN closes at 97 and is stopped at the next open of 97; FLT stays at 100 and runs
    // out of its 3 sessions. Each result is its sale less the buy and the round trip's cost, over the risk of 2.
    [Fact]
    public void APastCaseIsWalkedUnderTheCardsPlanScaledToItsOwnTypicalMove()
    {
        var calendar = Enumerable.Range(0, 60).Select(at => new DateOnly(2010, 1, 4).AddDays(at)).ToArray();
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        const int Night = 40;

        SweepName Member(string ticker, decimal? second) =>
            new(ticker, [.. calendar.Select((session, at) => second is { } close && at >= Night + 2
                ? new SweepBar(session, Math.Max(close, 101m), Math.Min(close, 99m), close, 1_000_000, at == Night + 2 ? 100m : close, close)
                : new SweepBar(session, 101m, 99m, 100m, 1_000_000, 100m, 100m))], [(null, null)], []);

        var series = new[] { SweepColumns.Series(Member("UPP", 105m), sessionAt), SweepColumns.Series(Member("DWN", 97m), sessionAt), SweepColumns.Series(Member("FLT", null), sessionAt) };
        var names = series.Select((one, at) => (one.Name.Ticker, at)).ToDictionary(pair => pair.Ticker, pair => new List<int> { pair.at }, StringComparer.Ordinal);
        var walker = new PlanPointTest.Walker(series, calendar, names, new Dictionary<DateOnly, double>(), new Dictionary<DateOnly, string>());

        Assert.Equal(2, walker.TypicalOn("UPP", calendar[Night]));

        var up = walker.CardCase("UPP", calendar[Night], 1, 2, 3)!.Value;
        var down = walker.CardCase("DWN", calendar[Night], 1, 2, 3)!.Value;
        var flat = walker.CardCase("FLT", calendar[Night], 1, 2, 3)!.Value;

        double Trip(decimal sold) => Core.Prices.Statistic.FromPrice(Core.Readings.TradeCost.RoundTrip(null, 100m, sold));

        Assert.Equal(PlanPoints.Reached, up.End);
        Assert.Equal((105 - 100 - Trip(105m)) / 2, up.Result, 6);
        Assert.Equal(PlanPoints.Stopped, down.End);
        Assert.Equal((97 - 100 - Trip(97m)) / 2, down.Result, 6);
        Assert.Equal(PlanPoints.Timed, flat.End);
        Assert.Null(walker.CardCase("NONE", calendar[Night], 1, 2, 3));
        Assert.Null(walker.CardCase("UPP", calendar[Night], 0, 2, 3));
    }

    // The 250 past cases most like a pick, by hand: 300 closed cases of 300 stocks a reading of 1 to 300 apart, and one of the
    // pick's own stock nearest of all; the pick at 0 takes the 250 nearest, 1 to 250, its own stock left out, a case closed on
    // the night left out. Walked, 100 take profit, 90 run out of time and 60 are stopped: out of 10, 4.0, 3.6 and 2.4, floors 4, 3
    // and 2 and the one left to the time's 0.6, so 4, 4 and 2; their mean result the mean of the 250.
    [Fact]
    public void ThePlansPastCasesAreTheTwoHundredAndFiftyNearestWalkedAndTalliedByHand()
    {
        var night = new DateOnly(2026, 11, 20);
        var cases = Enumerable.Range(1, 300)
            .Select(at => new ReviewCase($"S{at:000}", new DateOnly(2015, 1, 1).AddDays(at * 10), new DateOnly(2015, 3, 1).AddDays(at * 10), [at], 0.1, true))
            .Append(new ReviewCase("OWN", new DateOnly(2016, 1, 1), new DateOnly(2016, 2, 1), [0.5], 0.1, true))
            .Append(new ReviewCase("LATE", new DateOnly(2026, 11, 1), night, [0.1], 0.1, true))
            .ToArray();

        var like = Reviewer.MostLike(cases, night, "OWN", [0], [0]);

        Assert.Equal(250, like.Count);
        Assert.Equal(Enumerable.Range(1, 250).Select(at => $"S{at:000}"), like.Select(one => one.Ticker));

        (string, double)[] walked = [.. Enumerable.Repeat((PlanPoints.Reached, 1.8), 100), .. Enumerable.Repeat((PlanPoints.Timed, 0.1), 90), .. Enumerable.Repeat((PlanPoints.Stopped, -1.05), 60)];
        var odds = PlanOdds.Tally(walked);

        Assert.Equal((250, 100, 90, 60), (odds.Cases, odds.Took, odds.Timed, odds.Stopped));
        Assert.Equal(((100 * 1.8) + (90 * 0.1) - (60 * 1.05)) / 250, odds.Mean!.Value, 9);
        Assert.Equal((4, 4, 2), PlanOdds.OutOfTen(odds.Chance));
    }

    // A card's block as Home draws it: two bars, each piece naming itself, the comparing sentence, how long the move takes and
    // what the setups made; under 30 past setups the past bar says too few and the random bar still shows; a plan with no
    // take-profit names its own exit; and each price's distance from the buy.
    [Fact]
    public void APlanCardDrawsHowItsTradesTendToEndAndEachPricesDistance()
    {
        var odds = new PlanOddsView(2, 2, 4, 20, 250, 100, 90, 60, 0.31);
        var block = PlanOddsMark.Block(odds);

        Assert.Contains("<div class=\"oh\">Out of 10 trades with this plan</div>", block, StringComparison.Ordinal);
        Assert.Contains("<div data-bar=\"past\"><span>Past setups like this one</span>", block, StringComparison.Ordinal);
        Assert.Contains("<b>4 take profit</b>", block, StringComparison.Ordinal);
        Assert.Contains("<b>4 out of time</b>", block, StringComparison.Ordinal);
        Assert.Contains("<b>2 stopped</b>", block, StringComparison.Ordinal);
        Assert.Contains("<div data-bar=\"random\"><span>If prices moved at random</span>", block, StringComparison.Ordinal);
        Assert.Contains("A move of this size usually takes this stock about 3 weeks.", block, StringComparison.Ordinal);
        Assert.Contains("On average, setups like it made $0.31 per $1 risked after costs.", block, StringComparison.Ordinal);

        var few = PlanOddsMark.Block(odds with { Cases = 29 });

        Assert.Contains(PlanOdds.TooFew, few, StringComparison.Ordinal);
        Assert.Contains("data-bar=\"random\"", few, StringComparison.Ordinal);
        Assert.DoesNotContain("data-mean", few, StringComparison.Ordinal);
        Assert.DoesNotContain(PlanOdds.MoreOften, few, StringComparison.Ordinal);
        Assert.DoesNotContain(PlanOdds.NoBetter, few, StringComparison.Ordinal);
        Assert.Contains("sold by its own exit", PlanOddsMark.Block(odds with { TakeMoves = null }), StringComparison.Ordinal);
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

    // The plan sized to the stock by hand: a buy at 100 with a typical move of 2 stops 2 moves under it at 96, or at the band's
    // stop where that stands nearer, 97 over 96, and at 96 where the band's stop stands lower at 94, none above the buy and none
    // read; the order on a close of 100 over zones whose stops are 101, 95.5 and 88 reads the first under the buy, 95.5, and so
    // stops at 96, takes profit on the whole at 2 times its risk of 4, at 108, and holds 20 sessions where its rule holds 10;
    // and its words read back as the same plan.
    // see: The plan sized to the stock stops at the nearer of the support band and 2 typical days under the buy, and takes profit on the whole at 2 times that risk within 20 sessions
    [Fact]
    public void ThePlanSizedToTheStockStopsAtTheNearerOfTheBandAndTwoMovesAndTakesTheWholeAtTwiceItsRisk()
    {
        Assert.Equal(96, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, null, 2)!.Value, 9);
        Assert.Equal(97, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, 97, 2)!.Value, 9);
        Assert.Equal(96, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, 94, 2)!.Value, 9);
        Assert.Equal(96, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, 101, 2)!.Value, 9);

        var live = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.RuleSale);
        var sized = PlanPoints.Sized(live);
        var levels = new PlanLevels([(102, 101), (97, 95.5), (89, 88)], [], []);
        var order = PlanHook.OrderOf(sized, 100, levels, null, 2, 90, new PlanSale(110, null, []), 10)!;
        var stop = PlanPoints.StopOf(order.Stop, 100, order.RuleStop, order.ZoneStop, order.TypicalDay)!.Value;

        Assert.Equal(95.5, order.ZoneStop);
        Assert.Equal(96, stop, 9);
        Assert.Equal(20, order.Cap);
        Assert.Equal(108, order.TakeProfitFrom(100, stop)!.Price, 9);
        Assert.Equal(sized, PlanPrices.Named(sized.Words));
        Assert.EndsWith("; sold after 20 sessions", sized.Words, StringComparison.Ordinal);
        Assert.Equal(sized, PlanHook.Of(PlanHook.ParametersOf(sized)));
        Assert.Equal(PlanHook.NearerStop, PlanHook.ParametersOf(sized)[PlanHook.StopParameter]);
        Assert.Equal(20, PlanHook.ParametersOf(sized)[PlanHook.SessionsParameter]);
        Assert.False(PlanHook.ParametersOf(live).ContainsKey(PlanHook.SessionsParameter));
    }
}
