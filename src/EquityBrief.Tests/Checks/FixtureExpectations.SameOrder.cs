using System.Text.Json;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what a pick bought at a waiting order is judged beside, worked by hand over ten stocks: every member of the
// index is given the same order at its own close, in its own typical days, and one that never came to its order's price, that an
// account would have refused or whose prices stopped is none of them.
// see: A price strategy's picks over past years are judged beside the same waiting order placed on every other stock of its index
public partial class FixtureExpectations
{
    const string OrderedNight = "2022-01-05";

    // A stock that stands at a price with a typical day of a fiftieth of it, and from each day named on at that day's close, the day
    // itself opening and falling to what is given.
    static SweepSeries OrderedStock(string ticker, decimal price, string? ends, params (string Day, decimal Open, decimal Low, decimal Close)[] moves)
    {
        var calendar = ChangeCalendar();
        var close = price;
        var bars = new List<SweepBar>();

        foreach (var day in calendar.Where(day => ends is null || day <= KeptDay(ends)))
        {
            var moved = moves.FirstOrDefault(one => KeptDay(one.Day) == day);
            var half = price / 100m;
            var open = moved.Day is null ? close : moved.Open;

            close = moved.Day is null ? close : moved.Close;
            bars.Add(new SweepBar(day, Math.Max(open, close) + half, moved.Day is null ? close - half : moved.Low, close, 1_000_000, open, close));
        }

        return SweepColumns.Series(new SweepName(ticker, [.. bars], [(null, null)], []), calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at));
    }

    // The order of a pick at $100 with a typical day of $2: bought at $98 within ten days, its stop $95, its sale $106. In every
    // stock's own terms that is one typical day under the close, a stop two and a half under it, and a sale 1.20 times that far over it.
    //
    // PICK falls to 97.50 and rises to 106, so (106 - 98) / 5 is 1.60, and is sold by the time it is back at 100 and then at 104. HALF
    // does the same at half the price: bought at 49 and sold at 53 over a risk of 2.50, 1.60 again. OPEN opens at 97 and pays that, 1.80.
    // STOP closes at 94 and sells there, -0.80. TIME stands at 100 to the end of its 20 days, 0.40. Their mean is 4.60 over five, 0.92.
    //
    // RISE never falls to its price and stands at 120. GAPS opens at 94, under its stop, and stands at 110. ENDS has no price after 7
    // January. HALT is bought at 98 and has none after the 11th. None of the four is in the mean, nor is LEAP, sold at 230 for 26.40.
    [Fact]
    public void EveryMemberIsGivenThePicksOwnWaitingOrderAndOneThatNeverBoughtIsNoneOfThem()
    {
        SweepSeries[] series =
        [
            OrderedStock("PICK", 100m, null, ("2022-01-07", 100m, 97.5m, 100m), ("2022-01-11", 106m, 105m, 106m), ("2022-01-14", 100m, 99m, 100m), ("2022-01-19", 104m, 103m, 104m)),
            OrderedStock("HALF", 50m, null, ("2022-01-07", 50m, 48.75m, 50m), ("2022-01-11", 53m, 52.5m, 53m), ("2022-01-14", 50m, 49.5m, 50m)),
            OrderedStock("OPEN", 100m, null, ("2022-01-07", 97m, 96m, 97m), ("2022-01-11", 106m, 105m, 106m)),
            OrderedStock("STOP", 100m, null, ("2022-01-07", 100m, 97.5m, 100m), ("2022-01-11", 94m, 93m, 94m)),
            OrderedStock("TIME", 100m, null, ("2022-01-07", 100m, 97.5m, 100m)),
            OrderedStock("RISE", 100m, null, ("2022-01-07", 120m, 119m, 120m)),
            OrderedStock("GAPS", 100m, null, ("2022-01-07", 94m, 93m, 94m), ("2022-01-10", 110m, 109m, 110m)),
            OrderedStock("ENDS", 100m, "2022-01-07"),
            OrderedStock("HALT", 100m, "2022-01-11", ("2022-01-07", 100m, 97.5m, 100m)),
            OrderedStock("LEAP", 100m, null, ("2022-01-07", 100m, 97.5m, 100m), ("2022-01-11", 230m, 229m, 230m)),
        ];
        var night = Array.IndexOf(ChangeCalendar(), KeptDay(OrderedNight));

        Assert.All(series, one => Assert.Equal((double)one.Bars[night].Close / 50, one.Atr[night], 12));

        var read = KeptRead(series);
        var plan = PlanHook.Of(JsonSerializer.Deserialize<Dictionary<string, double>>(KeptPlan)!)!;
        var orders = new PlannedListings(read, plan, SetupFamilies.Pullback);
        var pick = new FamilyListing(0, night, night, 0, 0, 100, 95, 106, double.NaN, 20, 2);

        double?[] expected = [1.6, 1.6, 1.8, -0.8, 0.4, null, null, null, null, 26.4];
        var made = series.Select((_, name) => orders.OfMember(name, night, (night, 2.5, 1.2, null, 20))).ToArray();

        for (var name = 0; name < series.Length; name++)
        {
            SumsEqual(expected[name], made[name]);
        }

        Assert.Equal(1.6, orders.Of(pick).Result!.Value, 12);
        Assert.Equal(0.92, orders.Benchmark(pick), 12);

        // Where the rule's stop follows its stock up and no take-profit is set, each member's stands as many of its own typical days under
        // its highest close: two of $2 under PICK's 106 is 102, so it is sold at 100, for (100 - 98) / 5.
        var stated = JsonSerializer.Deserialize<Dictionary<string, double>>(KeptPlan)!.Where(one => !one.Key.StartsWith("plan_take_profit", StringComparison.Ordinal)).ToDictionary(StringComparer.Ordinal);
        var followed = new PlannedListings(read, PlanHook.Of(stated)!, SetupFamilies.Pullback);

        Assert.Equal(0.4, followed.OfMember(0, night, (night, 2.5, null, 2, 20))!.Value, 12);

        // Its own sector's other members are given it too: PICK with HALF, TIME and RISE, which never bought, so 1.60 and 0.40 over two.
        var filed = series.ToDictionary(one => one.Name.Ticker, one => one.Name.Ticker is "PICK" or "HALF" or "TIME" or "RISE" ? "Energy" : "Utilities", StringComparer.Ordinal);
        var sectors = VerdictSectors.OverRead(read, new VerdictSectorMap(new Dictionary<string, List<(DateOnly, string)>>(), filed));
        var place = new VerdictPlace(night, 2.5, 1.2, null, 20, plan);
        var waited = sectors.Of("PICK", place with { Waits = SetupFamilies.Pullback });

        Assert.Equal(("Energy", 2), (waited.Sector, waited.Others));
        Assert.Equal(1.0, waited.SectorMean!.Value, 12);
        Assert.Equal(0.92, waited.EveryMean!.Value, 12);

        // A pick of a rule stating no plan is set beside every member at its own next open, RISE among them.
        Assert.Equal(3, sectors.Of("PICK", place).Others);
    }

    // Where every stock of the index falls and rises as the pick did, the pick did nothing the others did not, and it is behind them by
    // its own round trip alone. Set beside the same stocks at their own next open it would lead them by (106 - 98) / 5 less
    // (106 - 100) / 5, two fifths of its risk, for having waited.
    [Fact]
    public void APickThatDidWhatEveryStockDidLeadsThemByNothing()
    {
        SweepSeries[] series = [.. new[] { "AAA", "BBB", "CCC" }.Select(ticker => OrderedStock(ticker, 100m, null, ("2022-01-07", 100m, 97.5m, 100m), ("2022-01-11", 106m, 105m, 106m)))];
        var night = Array.IndexOf(ChangeCalendar(), KeptDay(OrderedNight));
        var read = KeptRead(series);
        var pick = new FamilyListing(0, night, night, 0, 0, 100, 95, 106, double.NaN, 20, 2);
        var plan = PlanHook.Of(JsonSerializer.Deserialize<Dictionary<string, double>>(KeptPlan)!)!;
        var trade = Assert.Single(ExitProcedures.WalkPlanned(read, new PlannedListings(read, plan, SetupFamilies.Pullback), [pick]));

        Assert.Equal(1.6, trade.Trade.Benchmark, 12);
        Assert.Equal(-IndexSweepRunner.CostInRisk(series[0], pick, 1.6, read.Companies, 1), trade.Edge!.Value, 12);
        Assert.InRange(trade.Edge.Value, -0.1, -0.001);
    }
}
