using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the trade-by-trade read of a line's figures. On the operator's order of 2026-12-05 the one tester given a
// picks file walks each line given, one the notebook already holds among them, writes each pick it walked to the file a row and
// writes nothing to the store; without one, the line the notebook holds is refused before anything is walked.
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
public partial class FixtureExpectations
{
    // By hand over the premium test's store: AAA stands 10 weekdays before its report expected on 29 January 2026 on the 15th
    // alone, so the line with no condition buys it once, and the file holds that one row under its header.
    [Fact]
    public async Task ARunGivenAPicksFileWritesEachPickItWalkedThereAndNothingToTheStore()
    {
        using var store = new TemporaryStore().Migrated();
        var sessions = PremiumSessions;
        var text = PremiumReadings();

        foreach (var ticker in new[] { "AAA", "BBB" })
        {
            store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('SML', '{ticker}', '2004-12-31', NULL, 'fund', 'r');");
            store.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES " + string.Join(", ", sessions.Select(day => $"('{ticker}', '{On(day)}', '100', '101', '99', '100', '100', 1000, 'r')")) + ";");
            store.Execute("INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES " + string.Join(", ", sessions.Select(day => $"('SML', '{On(day)}', '{ticker}', '{text}', '{LedgerReadings.Version}', 'build')")) + ";");
        }

        foreach (var day in ReportedOn)
        {
            store.Execute($"INSERT INTO long_print (ticker, event_date, timing, read_from, run_id) VALUES ('AAA', '{On(day)}', 'after', 'provider', 'r');");
        }

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('AAA', '2026-01-21', '100', '101', '99', '100', 1000, 'eod', '2026-01-21T22:00:00Z');");

        var line = PremiumLine.Replace(" · if report_crowding above tenth 8", string.Empty, StringComparison.Ordinal);
        var canonical = IdeaGrammar.Parse(line).Line!.Canonical;

        store.Execute($"INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2026-12-01T00:00:00Z', 'the operator', 'SML', '{IdeaGrammar.Premium}', 'w','{canonical.Replace("'", "''", StringComparison.Ordinal)}', 'failed', 'y', '2026-11-20', 'r');");

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var file = Path.Combine(store.Root, "picks.csv");
        var said = new StringWriter();

        Assert.Equal(0, await new IdeaTestRun(clock, store.DatabaseFile, store.Root, said) { PicksFile = file }.RunAsync([line], "the operator"));

        var rows = File.ReadAllLines(file);

        Assert.Equal(2, rows.Length);
        Assert.Equal(IdeaTestRun.PicksHeader, rows[0]);
        Assert.StartsWith($"\"{canonical}\",AAA,2026-01-15,", rows[1], StringComparison.Ordinal);
        Assert.Contains("idea-test: 1 pick(s) of 1 line(s) written to", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(1L, Scalar(store, "SELECT COUNT(*) FROM notebook;"));
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM run_log;"));

        // Without the file the line the notebook holds is refused, and nothing is walked.
        Assert.Equal(2, await new IdeaTestRun(clock, store.DatabaseFile, store.Root, said).RunAsync([line], "the operator"));
        Assert.Contains($"idea-test: the notebook already holds this idea, tested 2026-11-20: {canonical}", said.ToString(), StringComparison.Ordinal);
    }
}
