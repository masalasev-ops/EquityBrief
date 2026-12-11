using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Sweep;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the verdict sums' same-sector line. Over seven constructed members in three sectors and one with none,
// worked by hand, each member's result under the pick's plan, each pick's sector's other members' mean with the pick left out
// and every member's mean, a pick alone in its sector and one with no sector counted apart, the half's line over the rest; each
// sector as it stood off the funds' headings through the map and the filed sector after; and over a constructed store a run
// whose every member's mean for each pick equals the benchmark the record reads, its line counting every closed pick once.
// see: The same-sector comparison buys the same plan on the index's other stocks of the pick's sector that night
public partial class FixtureExpectations
{
    static JsonElement SectorExpected => SumsExpected("sector");

    static PlanCombination SectorPlan => PlanPoints.Combinations.First(one => one.Entry == PlanPoints.NextOpen && one.Stop == PlanPoints.RuleStop && one.Exit == PlanPoints.RuleSale);

    [Fact]
    public void EachPicksSectorMeanAndTheHalfsSameSectorLineAreTheOnesWorkedByHand()
    {
        var expected = SectorExpected;
        var constructed = expected.GetProperty("constructed");
        var night = constructed.GetProperty("night").GetInt32();
        var sessions = Enumerable.Range(0, 60).Select(day => new DateOnly(2020, 1, 6).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Take(40).ToArray();
        var sessionAt = sessions.Select((day, at) => (day, at)).ToDictionary(pair => pair.day, pair => pair.at);
        var series = new List<SweepSeries>();
        var filed = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var member in constructed.GetProperty("members").EnumerateArray())
        {
            var ticker = member.GetProperty("ticker").GetString()!;
            decimal[] opens = [.. member.GetProperty("opens").EnumerateArray().Select(one => SumsMoney(one.GetString()!))];
            decimal[] closes = [.. member.GetProperty("closes").EnumerateArray().Select(one => SumsMoney(one.GetString()!))];
            var bars = new SweepBar[sessions.Length];

            for (var at = 0; at < sessions.Length; at++)
            {
                var after = at - night - 1;
                var open = at <= night ? 100m : after < opens.Length ? opens[after] : opens[^1];
                var close = at <= night ? 100m : after < closes.Length ? closes[after] : open;

                bars[at] = new SweepBar(sessions[at], Math.Max(open, close) + 0.5m, Math.Min(open, close) - 0.5m, close, 1_000_000, open);
            }

            series.Add(SweepColumns.Series(new SweepName(ticker, bars, [(null, null)], []), sessionAt));

            if (member.GetProperty("filed").ValueKind == JsonValueKind.String)
            {
                filed[ticker] = member.GetProperty("filed").GetString()!;
            }
        }

        // The hand working reads every member's typical move on the night as 1.00.
        Assert.All(series, one => Assert.Equal(1.0, one.Atr[night], 12));

        var plan = constructed.GetProperty("plan");
        var place = new VerdictPlace(night, plan.GetProperty("stopMoves").GetDouble(), plan.GetProperty("reward").GetDouble(), null, plan.GetProperty("cap").GetInt32(), SectorPlan);

        Assert.Null(SectorPlan.TakeProfit);

        var map = new VerdictSectorMap(new Dictionary<string, List<(DateOnly, string)>>(), filed);
        var walk = new VerdictSectors(series, sessions, session => Enumerable.Range(0, series.Count).Select(name => (name, session)), map);
        var results = expected.GetProperty("members");
        var picks = constructed.GetProperty("picks").EnumerateArray().Select(one => one.GetString()!).Select(ticker =>
            new VerdictPick(ticker, sessions[night], sessions[night + 1], sessions[night + 2], results.GetProperty(ticker).GetDouble(), null, null, 100m, 99m, 101m) { Place = place }).ToList();

        // An open pick is no closed pick and is read against nothing.
        picks.Add(new VerdictPick("BBB", sessions[night], null, null, null, null, null, null, null, null, "open: the history ends before its sale") { Place = place });

        var line = VerdictSums.Sectors(
            VerdictLine.Unwalked("GSPC", "pullback", VerdictHalf.Recent, VerdictLine.Walked, "constructed", 100_000m) with { Rows = [.. picks.Select(pick => (pick, (Core.Cards.PaperTaken?)null))] },
            walk,
            null);

        // Each pick's sector, its sector's other members holding a result, their mean, and every member's mean.
        var rows = expected.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Equal(rows.Length + 1, line.RowSectors.Count);

        for (var at = 0; at < rows.Length; at++)
        {
            var read = line.RowSectors[at]!;

            Assert.Equal(rows[at].GetProperty("sector").ValueKind == JsonValueKind.Null ? null : rows[at].GetProperty("sector").GetString(), read.Sector);
            Assert.Equal(rows[at].GetProperty("others").GetInt32(), read.Others);
            SumsEqual(Number(rows[at].GetProperty("sectorMean")), read.SectorMean);
            SumsEqual(Number(rows[at].GetProperty("everyMean")), read.EveryMean);
        }

        Assert.Null(line.RowSectors[^1]);

        // The half's line: the picks held against their sector, the lone pick and the one with no sector counted apart.
        var half = expected.GetProperty("half");

        Assert.Equal(new VerdictSector(half.GetProperty("picks").GetInt32(), half.GetProperty("lone").GetInt32(), half.GetProperty("noSector").GetInt32(), null, null), line.Sector! with { Edge = null, EveryEdge = null });
        Assert.Equal(half.GetProperty("edge").GetDouble(), line.Sector!.Edge!.Value, 12);
        Assert.Equal(half.GetProperty("everyEdge").GetDouble(), line.Sector.EveryEdge!.Value, 12);

        // A sector heavyweight's line says it is held against its sector already and reads no figure.
        var heavy = VerdictSums.Sectors(
            VerdictLine.Unwalked("GSPC", Core.Families.HeavyweightRule.Name, VerdictHalf.Recent, VerdictLine.Walked, "constructed", 100_000m) with { Rows = [.. picks.Select(pick => (pick, (Core.Cards.PaperTaken?)null))] },
            walk,
            walk);

        Assert.Equal(new VerdictSector(0, 0, 0, null, null, VerdictSums.HeldAgainstItsSector), heavy.Sector);
        Assert.Empty(heavy.RowSectors);

        // Each sector as it stood: a heading through the map to the schedules' end, the filed sector after.
        var stood = expected.GetProperty("asItStood");
        var headings = new Dictionary<string, List<(DateOnly Period, string Heading)>>(StringComparer.Ordinal);

        foreach (var heading in stood.GetProperty("headings").EnumerateArray())
        {
            var ticker = heading.GetProperty("ticker").GetString()!;

            (headings.TryGetValue(ticker, out var list) ? list : headings[ticker] = []).Add((SumsDay(heading.GetProperty("period").GetString()!), heading.GetProperty("heading").GetString()!));
        }

        var asItStood = new VerdictSectorMap(headings, stood.GetProperty("filed").EnumerateObject().ToDictionary(one => one.Name, one => one.Value.GetString()!, StringComparer.Ordinal));

        foreach (var on in stood.GetProperty("on").EnumerateArray())
        {
            var sector = on.GetProperty("sector");

            Assert.Equal(sector.ValueKind == JsonValueKind.Null ? null : sector.GetString(), asItStood.On(on.GetProperty("ticker").GetString()!, SumsDay(on.GetProperty("day").GetString()!)));
        }
    }

    static void SumsEqual(double? expected, double? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
        }
        else
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Value, actual.Value, 12);
        }
    }

    [Fact]
    public async Task ARunHoldsEachClosedPickAgainstItsSectorAndEveryMembersMeanIsTheBenchmark()
    {
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        using var store = SumsStore(sessions);
        var feed = RecordedTreasuryYieldFeed.FromFolder(SumsFixture);

        Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string first = "verdict-sums-20261207T150000Z";
        const string closedPicks = "half = 'recent' AND taken <> 'no trade' AND result IS NOT NULL AND sold IS NOT NULL AND buy IS NOT NULL AND stop IS NOT NULL";
        var closed = Scalar(store, $"SELECT COUNT(*) FROM verdict_trade WHERE run_id = '{first}' AND {closedPicks};");

        Assert.True(closed >= 3, $"Read {closed} closed pick(s), expected at least 3.");

        // With no sector filed, every closed pick has none and the line holds no figure.
        Assert.Equal([FormattableString.Invariant($"0|0|{closed}|")], Query(store, $"SELECT sector_picks || '|' || sector_lone || '|' || no_sector || '|' || COALESCE(sector_edge, '') FROM verdict_account WHERE run_id = '{first}' AND half = 'recent';"));

        // Every member's mean under the pick's own plan is the benchmark the record reads it against, to the twelfth place.
        var compared = 0;

        foreach (var row in Query(store, $"SELECT every_mean || '|' || benchmark FROM verdict_trade WHERE run_id = '{first}' AND {closedPicks} AND every_mean IS NOT NULL AND benchmark IS NOT NULL;"))
        {
            Assert.Equal(Real(row.Split('|')[1]), Real(row.Split('|')[0]), 12);
            compared++;
        }

        Assert.Equal(closed, (long)compared);

        // Every stock filed in one sector: each closed pick is held against the others, and the line is their mean.
        foreach (var ticker in Query(store, "SELECT DISTINCT ticker FROM bar ORDER BY ticker;"))
        {
            store.Execute($"INSERT INTO company (ticker, fetched_at, sector) VALUES ('{ticker}', '2026-12-01T00:00:00Z', 'Information Technology');");
        }

        Assert.Equal(0, await new VerdictSums(SumsClock(7), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string second = "verdict-sums-20261214T150000Z";
        var account = Query(store, $"SELECT sector_picks || '|' || sector_lone || '|' || no_sector FROM verdict_account WHERE run_id = '{second}' AND half = 'recent';").Single().Split('|').Select(int.Parse).ToArray();

        Assert.Equal(closed, (long)(account[0] + account[1]));
        Assert.Equal(0, account[2]);
        Assert.Equal(0L, Scalar(store, $"SELECT COUNT(*) FROM verdict_trade WHERE run_id = '{second}' AND {closedPicks} AND (sector IS NOT 'Information Technology' OR sector_others IS NULL);"));

        var edges = Query(store, $"SELECT result - sector_mean FROM verdict_trade WHERE run_id = '{second}' AND {closedPicks} AND sector_mean IS NOT NULL;").Select(Real).ToArray();

        Assert.Equal(account[0], edges.Length);
        Assert.True(edges.Length > 0, "No closed pick was held against its sector.");
        Assert.Equal(edges.Average(), SumsReal(store, $"SELECT sector_edge FROM verdict_account WHERE run_id = '{second}' AND half = 'recent';")!.Value, 12);
    }
}
