using System.Globalization;
using EquityBrief.Core.History;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.History;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the operator's order of 2026-11-29 the wild closes settled from the store alone, each worked by hand.
// see: Every wild close is settled from the store alone, kept within its session's range on half its 50-day volume and marked otherwise
public partial class FixtureExpectations
{
    // By hand on both sides of each test: a close at its high or its low is within its range and one a cent past either is not;
    // a volume of exactly half the 50 sessions' mean before it passes and one share under it does not; the 50 sessions read are
    // those before the close and never its own.
    [Fact]
    public void TheStoreKeepsAWildCloseWithinItsRangeOnHalfItsFiftySessionVolumeAndMarksTheRest()
    {
        SweepBar Bar(int at, decimal close, decimal high, decimal low, long volume) => new(new DateOnly(2010, 1, 4).AddDays(at), high, low, close, volume);
        SweepBar[] Series(decimal close, decimal high, decimal low, long volume) =>
            [.. Enumerable.Range(0, 60).Select(at => Bar(at, 10m, 10.5m, 9.5m, at < 10 ? 9_000 : 1_000)), Bar(60, close, high, low, volume)];

        // The 50 sessions before the 61st hold 1,000 shares each; the ten before them, 9,000, are not read.
        Assert.Equal(StoreSettling.Kept, StoreSettling.Judge(Series(15m, 15m, 14m, 500), 60));
        Assert.Equal(StoreSettling.Kept, StoreSettling.Judge(Series(14m, 15m, 14m, 500), 60));
        Assert.Equal(StoreSettling.OutsideRange, StoreSettling.Judge(Series(15.01m, 15m, 14m, 5_000), 60));
        Assert.Equal(StoreSettling.OutsideRange, StoreSettling.Judge(Series(13.99m, 15m, 14m, 5_000), 60));
        Assert.Equal(StoreSettling.ThinVolume, StoreSettling.Judge(Series(15m, 15m, 14m, 499), 60));

        Assert.True(StoreSettling.BySource("kept: yahoo agrees"));
        Assert.True(StoreSettling.BySource("replaced from tiingo"));
        Assert.False(StoreSettling.BySource("marked: no source agrees with it or replaces it"));
        Assert.False(StoreSettling.BySource(StoreSettling.Kept));
    }

    // Over a constructed store of six codes, each with one wild close on its 31st session: KEEP within its range on its usual
    // volume is kept; OUTS above its high and THIN on a fifth of its volume are marked; SRCE, which Yahoo confirmed in an
    // earlier settling, stands as it was; LIFT, marked in an earlier settling, is kept and its mark lifted; and TWIC, marked
    // before and outside its range again, is not marked twice. Without the word nothing is written; no source is asked.
    [Fact]
    public async Task TheStoresSettlingKeepsLiftsAndMarksEachWildCloseAndLeavesASourcesAsItStands()
    {
        using var store = new TemporaryStore().Migrated();
        var days = Enumerable.Range(0, 90).Select(at => new DateOnly(2010, 1, 4).AddDays(at)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Take(60).ToArray();
        string Day(int at) => days[at].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string[] codes = ["KEEP", "LIFT", "OUTS", "SRCE", "THIN", "TWIC"];

        string Row(string ticker, int at)
        {
            var close = 10m + (at * 0.1m);
            var wild = at == 30;
            var shown = wild ? close * 1.5m : close;
            var high = wild && ticker is not ("OUTS" or "TWIC") ? shown + 0.5m : close + 0.05m;
            var volume = wild && ticker == "THIN" ? 200 : 1_000;

            return FormattableString.Invariant($"('{ticker}', '{Day(at)}', '{close}', '{high}', '{close - 0.05m}', '{shown}', '{shown}', {volume}, 'r')");
        }

        store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES " + string.Join(", ", days.Select((_, at) => $"('GSPC', '{Day(at)}', '1000', '1000', '1000', '1000', 'r')")) + ";");
        store.Execute("INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES " + string.Join(", ", codes.Select(code => $"('MID', '{code}', '{Day(0)}', NULL, 'fund', 'r')")) + ";");
        store.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES " + string.Join(", ", codes.SelectMany(code => Enumerable.Range(0, 60).Select(at => Row(code, at)))) + ";");
        store.Execute($"INSERT INTO check_settled (run_id, index_code, kind, family, ticker, session_date, reading, table_value, other_value, grouped, outcome, source) VALUES ('earlier', 'all', 'wild', '', 'SRCE', '{Day(30)}', 'close', NULL, NULL, 'd', 'kept: yahoo agrees', 'yahoo'), ('earlier', 'all', 'wild', '', 'LIFT', '{Day(30)}', 'close', NULL, NULL, 'd', 'marked: no source agrees with it or replaces it', NULL);");
        store.Execute($"INSERT INTO unreliable_mark (run_id, ticker, first_session, last_session, reading, kind, why, marked_at) VALUES ('earlier', 'LIFT', '{Day(30)}', '{Day(30)}', 'close', 'unreliable', 'w', '2026-11-29T03:00:00.000Z'), ('earlier', 'TWIC', '{Day(30)}', '{Day(30)}', 'close', 'unreliable', 'w', '2026-11-29T03:00:00.000Z');");

        var feed = new KeyedSources(NoBars, NoBars);
        var fill = new SecondSourceFill(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 11, 29, 6, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), feed, tiingo: false);
        var said = new StringWriter();

        var dry = await fill.SettleFromStoreAsync(false, said);

        Assert.Equal(5, dry.Count);
        Assert.Contains("6 wild close(s) on 6 code(s): 1 settled by a source and left as they are; of the 5 settled from the store, 2 kept and 3 marked (2 outside their high and low, 1 under half their 50-day volume); 1 earlier mark(s) lifted, 2 newly marked; no source asked", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(2L, (long)One(store, "SELECT COUNT(*) FROM unreliable_mark;")!);

        var settled = await fill.SettleFromStoreAsync(true, TextWriter.Null);

        Assert.Equal(
            [("KEEP", StoreSettling.Kept), ("LIFT", StoreSettling.Kept), ("OUTS", StoreSettling.OutsideRange), ("THIN", StoreSettling.ThinVolume), ("TWIC", StoreSettling.OutsideRange)],
            settled.Select(one => (one.Ticker, one.Outcome)).Order());
        Assert.Equal(["LIFT|lifted", "OUTS|unreliable", "THIN|unreliable"], Query(store, "SELECT ticker || '|' || kind FROM unreliable_mark WHERE run_id LIKE 'check-settle-store%' ORDER BY ticker;"));
        Assert.Empty(feed.Asked);

        using var connection = new Microsoft.Data.Sqlite.SqliteConnection(Data.StoreConnection.For(store.DatabaseFile));
        connection.Open();
        var marks = await Worker.Ledger.UnreliableMarkRows.ReadAsync(connection);

        Assert.Equal((false, true, true, true, false, false), (marks.Skips("LIFT", days[30]), marks.Skips("OUTS", days[30]), marks.Skips("THIN", days[30]), marks.Skips("TWIC", days[30]), marks.Skips("KEEP", days[30]), marks.Skips("SRCE", days[30])));
        Assert.Equal(0L, (long)One(store, "SELECT network_requests FROM run_log WHERE stage = 'check-settle-store';")!);

        // The proof drawn from the store: KEEP's 46th session corrected from Yahoo at twice its close, shown with the provider's
        // close and the close Yahoo sent when it was settled, asking no source.
        store.Execute($"INSERT INTO long_fill_bar (ticker, session_date, open, high, low, close, raw_close, volume, source, ratio, volume_proportion, kind, run_id) VALUES ('KEEP', '{Day(45)}', '14.5', '14.6', '14.4', '14.5', '14.5', 1000, 'yahoo', '2', '1', 'correction', 'earlier');");
        store.Execute($"INSERT INTO price_check (run_id, purpose, index_code, ticker, session_date, stored_close, source, source_close, scaled_close, agrees) VALUES ('earlier', 'settle', 'MID', 'KEEP', '{Day(45)}', '14.5', 'yahoo', '7.25', '14.5', 1);");

        var proofSaid = new StringWriter();
        var proof = await fill.ProofFromStoreAsync(20, "24.19", proofSaid);

        Assert.Equal(("KEEP", days[45], 14.5m, 7.25m), Assert.Single(proof) is var one ? (one.Ticker, one.Session, one.Provider, one.Recorded["yahoo"].Own) : default);
        Assert.Contains($"proof {Day(45)} KEEP: the provider's close 14.5; yahoo's 7.25, at the store's scale 14.5", proofSaid.ToString(), StringComparison.Ordinal);
        Assert.Empty(feed.Asked);
    }
}
