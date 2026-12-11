using System.Text.Json;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Sweep;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the verdict sums' picking against trading. Over eight constructed members, worked by hand, each pick's
// move from its night's close to the close of the session it ended against the median of every other member's move over the
// same closes, a member holding no close on the second left out, a pick level with the middle not beating it, the half's share
// that beat it, and the median's rule for an odd and an even count; and over a constructed store a run storing each closed
// pick's move, the middle and whether it beat it, its share the count that did over the count read.
// see: Picking against trading counts the picks that rose more than the index's middle stock over the days held
public partial class FixtureExpectations
{
    static JsonElement PickingExpected => SumsExpected("picking");

    [Fact]
    public void EachPicksMoveAgainstTheMiddleMemberAndTheHalfsShareAreTheOnesWorkedByHand()
    {
        var expected = PickingExpected;
        var constructed = expected.GetProperty("constructed");
        var night = constructed.GetProperty("night").GetInt32();
        var ended = constructed.GetProperty("ended").GetInt32();
        var sessions = Enumerable.Range(0, 60).Select(day => new DateOnly(2020, 1, 6).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Take(40).ToArray();
        var sessionAt = sessions.Select((day, at) => (day, at)).ToDictionary(pair => pair.day, pair => pair.at);
        var series = new List<SweepSeries>();

        SweepSeries Member(string ticker, decimal after, int bars) =>
            SweepColumns.Series(
                new SweepName(ticker, [.. Enumerable.Range(0, bars).Select(at => at <= night ? new SweepBar(sessions[at], 100.5m, 99.5m, 100m, 1_000_000, 100m) : new SweepBar(sessions[at], after + 0.5m, after - 0.5m, after, 1_000_000, after))], [(null, null)], []),
                sessionAt);

        foreach (var close in constructed.GetProperty("closes").EnumerateObject())
        {
            series.Add(Member(close.Name, SumsMoney(close.Value.GetString()!), sessions.Length));
        }

        foreach (var cut in constructed.GetProperty("endsBefore").EnumerateObject())
        {
            series.Add(Member(cut.Name, 100m, cut.Value.GetInt32() + 1));
        }

        var walk = new VerdictSectors(series, sessions, session => Enumerable.Range(0, series.Count).Where(name => IndexNightRead.BarOf(series[name], session) >= 0).Select(name => (name, IndexNightRead.BarOf(series[name], session))), VerdictSectorMap.Empty);
        var picks = constructed.GetProperty("picks").EnumerateArray().Select(one => one.GetString()!)
            .Select(ticker => new VerdictPick(ticker, sessions[night], sessions[night + 1], sessions[ended], 1.0, null, null, 100m, 99m, 101m))
            .Append(new VerdictPick("BBB", sessions[night], null, null, null, null, null, null, null, null, "open: the history ends before its sale"))
            .ToList();
        var line = VerdictSums.Picking(
            VerdictLine.Unwalked("GSPC", "pullback", VerdictHalf.Recent, VerdictLine.Walked, "constructed", 100_000m) with { Rows = [.. picks.Select(pick => (pick, (Core.Cards.PaperTaken?)null))] },
            walk,
            null);

        // Each pick's move, the middle of the others' and whether it beat it, a pick level with the middle not.
        var rows = expected.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Equal(rows.Length + 1, line.RowPicking.Count);

        for (var at = 0; at < rows.Length; at++)
        {
            var read = line.RowPicking[at]!;

            Assert.Equal(rows[at].GetProperty("move").GetDouble(), read.Move, 15);
            Assert.Equal(rows[at].GetProperty("middle").GetDouble(), read.Middle!.Value, 15);
            Assert.Equal(rows[at].GetProperty("others").GetInt32(), read.Others);
            Assert.Equal(rows[at].GetProperty("beat").GetBoolean(), read.Beat);
        }

        Assert.Null(line.RowPicking[^1]);

        var half = expected.GetProperty("half");

        Assert.Equal(half.GetProperty("picks").GetInt32(), line.Picking!.Picks);
        Assert.Equal(half.GetProperty("beat").GetInt32(), line.Picking.Beat);
        Assert.Equal(half.GetProperty("share").GetDouble(), line.Picking.Share!.Value, 15);

        foreach (var median in expected.GetProperty("medians").EnumerateArray())
        {
            Assert.Equal(median.GetProperty("middle").GetDouble(), VerdictSectors.Median([.. median.GetProperty("values").EnumerateArray().Select(value => value.GetDouble())])!.Value, 15);
        }

        Assert.Null(VerdictSectors.Median([]));
    }

    [Fact]
    public async Task ARunStoresEachClosedPicksMoveAgainstTheMiddleMemberAndTheHalfsShare()
    {
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        using var store = SumsStore(sessions);
        var feed = RecordedTreasuryYieldFeed.FromFolder(SumsFixture);

        Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string first = "verdict-sums-20261207T150000Z";
        const string closedPicks = "half = 'recent' AND taken <> 'no trade' AND result IS NOT NULL AND sold IS NOT NULL AND buy IS NOT NULL AND stop IS NOT NULL";
        var read = Query(store, $"SELECT move || '|' || middle_move || '|' || beat FROM verdict_trade WHERE run_id = '{first}' AND {closedPicks} AND middle_move IS NOT NULL ORDER BY ordinal;");

        Assert.True(read.Count >= 3, $"Read {read.Count} closed pick(s) against the middle member, expected at least 3.");
        Assert.All(read, row => Assert.Equal(Real(row.Split('|')[0]) > Real(row.Split('|')[1]) ? "1" : "0", row.Split('|')[2]));
        Assert.Equal(0L, Scalar(store, $"SELECT COUNT(*) FROM verdict_trade WHERE run_id = '{first}' AND NOT ({closedPicks}) AND (move IS NOT NULL OR beat IS NOT NULL);"));

        var beat = read.Count(row => row.EndsWith("|1", StringComparison.Ordinal));

        Assert.Equal([FormattableString.Invariant($"{read.Count}|{beat}")], Query(store, $"SELECT picking_picks || '|' || picking_beat FROM verdict_account WHERE run_id = '{first}' AND half = 'recent';"));
        Assert.Equal((double)beat / read.Count, SumsReal(store, $"SELECT picking_share FROM verdict_account WHERE run_id = '{first}' AND half = 'recent';")!.Value, 12);
    }
}
