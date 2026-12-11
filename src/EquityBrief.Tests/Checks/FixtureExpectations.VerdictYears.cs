using System.Text.Json;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Verdicts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the verdict sums' years and markets. Over an index series built to cross its 200-day average twice,
// worked by hand, each night's side and each year's row; the year rows and the three sides of every half summing to the
// half's count and its mean, a price family's half from 2019 and its long half and a book's; and over a constructed store a
// run storing each half's years and sides under its run, a night with fewer than 200 closes before it left out and counted.
// see: Each rule's record is drawn a year at a time and split by its index against its 200-day average on the night
public partial class FixtureExpectations
{
    internal static string[] VerdictSplitsRows => [.. SchemaColumns.VerdictSplitsStoreRows];

    static JsonElement YearsExpected => SumsExpected("years");

    // The constructed series: every weekday of its span closing on the straight line between its anchors, none on the missing
    // session; and the half's units on its nights.
    static (IReadOnlyList<DateOnly> Sessions, IReadOnlyList<(DateOnly Session, decimal Close)> Closes, IReadOnlyList<(DateOnly Listed, double? Edge)> Units) YearsConstructed()
    {
        var constructed = YearsExpected.GetProperty("constructed");
        var sessions = Enumerable.Range(0, 1000)
            .Select(day => new DateOnly(2019, 1, 2).AddDays(day))
            .Where(day => day <= new DateOnly(2021, 6, 30) && day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            .ToArray();
        var closes = SumsCloses(sessions, constructed.GetProperty("anchors"));
        var missing = SumsDay(constructed.GetProperty("missing").GetString()!);

        return (
            sessions,
            [.. sessions.Select((session, at) => (session, closes[at])).Where(one => one.session != missing)],
            [.. constructed.GetProperty("units").EnumerateArray().Select(unit => (SumsDay(unit[0].GetString()!), Number(unit[1])))]);
    }

    [Fact]
    public void EachNightsSideAndEachYearOfAConstructedHalfAreTheOnesWorkedByHand()
    {
        var expected = YearsExpected;
        var (sessions, closes, units) = YearsConstructed();
        var days = closes.Select(one => one.Session).ToArray();
        var values = closes.Select(one => Core.Prices.Statistic.FromPrice(one.Close)).ToArray();

        // Each night's side, the index crossing its average twice: above, below, then above again.
        Assert.Equal(
            expected.GetProperty("nights").EnumerateArray().Select(night => night.GetProperty("night").GetString() + " " + night.GetProperty("side").GetString()),
            units.Select(unit => SumsText(unit.Listed) + " " + VerdictSplits.SideOf(days, values, unit.Listed)));

        // Each side's count and mean.
        var sides = VerdictSplits.Sides(units, closes);
        var wantSides = expected.GetProperty("sides").EnumerateArray().ToArray();

        Assert.Equal(wantSides.Select(side => side.GetProperty("side").GetString()), sides.Select(side => side.Side));

        for (var at = 0; at < wantSides.Length; at++)
        {
            Assert.Equal(wantSides[at].GetProperty("picks").GetInt32(), sides[at].Picks);
            AssertSumsNumber(wantSides[at].GetProperty("edge"), sides[at].Edge, 15);
        }

        // Each year's count, mean, call and whether the half holds it whole, from 2019 the newest year not yet whole.
        var recent = new VerdictHalf(VerdictHalf.Recent, [], VerdictWalks.MeanEdge([.. units.Select(unit => unit.Edge)]), units.Count, sessions, new Dictionary<(string, DateOnly), decimal>()) { Units = units };
        var years = VerdictSplits.Years(recent);
        var wantYears = expected.GetProperty("years").EnumerateArray().ToArray();

        Assert.Equal(wantYears.Length, years.Count);

        for (var at = 0; at < wantYears.Length; at++)
        {
            Assert.Equal(wantYears[at].GetProperty("year").GetInt32(), years[at].Year);
            Assert.Equal(wantYears[at].GetProperty("picks").GetInt32(), years[at].Picks);
            AssertSumsNumber(wantYears[at].GetProperty("edge"), years[at].Edge, 15);
            Assert.Equal(wantYears[at].GetProperty("call").GetString(), years[at].Call);
            Assert.Equal(wantYears[at].GetProperty("complete").GetBoolean(), years[at].Complete);
        }

        Assert.Equal((expected.GetProperty("betterIn").GetProperty("better").GetInt32(), expected.GetProperty("betterIn").GetProperty("complete").GetInt32()), VerdictSplits.BetterIn(years));

        // The long test's every year is whole.
        var longYears = VerdictSplits.Years(recent with { Half = VerdictHalf.Long });

        Assert.Equal((expected.GetProperty("longBetterIn").GetProperty("better").GetInt32(), expected.GetProperty("longBetterIn").GetProperty("complete").GetInt32()), VerdictSplits.BetterIn(longYears));
        AssertSplitsSum(recent.Counted, recent.Edge, years, sides);
    }

    // The year rows and the three sides each sum to the half's count, and their counts times their means to its count times
    // its mean.
    static void AssertSplitsSum(int counted, double? edge, IReadOnlyList<VerdictYear> years, IReadOnlyList<VerdictSide> sides)
    {
        Assert.Equal(counted, years.Sum(year => year.Picks));
        Assert.Equal(counted * (edge ?? 0), years.Sum(year => year.Picks * (year.Edge ?? 0)), 9);

        if (sides.Count > 0)
        {
            Assert.Equal(counted, sides.Sum(side => side.Picks));
            Assert.Equal(counted * (edge ?? 0), sides.Sum(side => side.Picks * (side.Edge ?? 0)), 9);
        }
    }

    // The S&P 400 drift's long half and the S&P 400 quality book's two halves over the constructed tape, each line's years and
    // sides summing to its record box's count and figure.
    [Fact]
    public void EveryHalfsYearsAndSidesSumToItsCountAndItsMean()
    {
        var calendar = RulesCalendar();
        var read = RulesRead("MID", calendar);
        var (_, closes, _) = YearsConstructed();
        (int Entry, double? Edge)[] units = [.. Enumerable.Range(0, calendar.Length).Where(at => at % 21 == 0).Select(at => (at, (double?)((at / 21) % 3 == 0 ? 0.6 : -0.2)))];
        var row = RulesRow(3, "the live S&P 400 drift rule", "drift-400");
        var rule = new RuleUnderTest(DriftRule.Name, row.Candidate, RuleTests.Live, row.Rule, LoopProcedures.Risks, 10, units);
        var drift = VerdictSums.Split(VerdictSums.Line("MID", DriftRule.Name, VerdictWalks.LongHalf(read, [rule], [row], new Dictionary<string, LoopChange>(), DriftRule.Name, _ => { }), [], []), "IJH", closes);

        Assert.True(drift.Years.Count > 1, $"Read {drift.Years.Count} year(s), expected more than one.");
        Assert.All(drift.Years, year => Assert.True(year.Complete));
        AssertSplitsSum(drift.Counted, drift.RecordEdge, drift.Years, drift.Sides);
        Assert.Equal("IJH", drift.SidesSeries);

        var (tape, costed, months) = RulesBook(calendar);
        var holdings = RulesExpected.GetProperty("constructed").GetProperty("book").GetProperty("holdings").GetInt32();
        var (recent, rebuilt) = VerdictWalks.BookHalves(read, QualityRule.Name, tape, (costed, months), holdings, rebuilt: true, _ => { });

        foreach (var half in new[] { recent, rebuilt })
        {
            var line = VerdictSums.Split(VerdictSums.Line("MID", QualityRule.Name, half, [], []), "IJH", closes);

            Assert.Equal(line.Counted, line.Units.Count);
            AssertSplitsSum(line.Counted, line.RecordEdge, line.Years, line.Sides);
        }

        // The live line is split no way.
        Assert.Empty(VerdictSums.Split(VerdictLine.Unwalked("MID", QualityRule.Name, VerdictHalf.Live, VerdictLine.NotWalked, "none", 0m), "IJH", closes).Sides);
    }

    // A run over the constructed S&P 500 stores each walked half's years and sides under its run, summing to its account row,
    // every pick listed on a night before the index's 200th close left out of both sides and counted.
    [Fact]
    public async Task ARunStoresEachHalfsYearsAndSidesUnderItsRunANightBeforeThe200thCloseCounted()
    {
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        using var store = SumsStore(sessions);

        Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, Core.Providers.RecordedTreasuryYieldFeed.FromFolder(SumsFixture)).RunAsync(proof: false, new StringWriter()));

        const string run = "verdict-sums-20261207T150000Z";

        Assert.Equal(["2020|11|0"], Query(store, $"SELECT year, picks, complete FROM verdict_year WHERE run_id = '{run}' AND half = 'recent';"));
        Assert.Equal(
            Scalar(store, $"SELECT counted FROM verdict_account WHERE run_id = '{run}' AND half = 'recent';"),
            Scalar(store, $"SELECT SUM(picks) FROM verdict_year WHERE run_id = '{run}' AND half = 'recent';"));
        Assert.Equal(
            SumsReal(store, $"SELECT record_edge FROM verdict_account WHERE run_id = '{run}' AND half = 'recent';")!.Value,
            SumsReal(store, $"SELECT SUM(picks * COALESCE(edge, 0)) / SUM(picks) FROM verdict_year WHERE run_id = '{run}' AND half = 'recent';")!.Value,
            12);
        Assert.Equal(
            ["above|0|GSPC", "below|0|GSPC", "no average|11|GSPC"],
            Query(store, $"SELECT side, picks, series FROM verdict_market WHERE run_id = '{run}' AND half = 'recent' ORDER BY side;"));
        Assert.Equal(0L, Scalar(store, $"SELECT COUNT(*) FROM verdict_year WHERE run_id = '{run}' AND half <> 'recent';"));
        Assert.Equal(0L, Scalar(store, $"SELECT COUNT(*) FROM verdict_market WHERE run_id = '{run}' AND half <> 'recent';"));

        foreach (var table in new[] { "verdict_year", "verdict_market" })
        {
            Assert.ThrowsAny<SqliteException>(() => store.Execute($"UPDATE {table} SET run_id = 'moved';"));
            Assert.ThrowsAny<SqliteException>(() => store.Execute($"DELETE FROM {table};"));
        }
    }
}
