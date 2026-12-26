using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Time;
using EquityBrief.Worker.Ledger;

namespace EquityBrief.Tests.Checks;

// nightly-run, a stopped strategy: the setup ledger with the short-term dip stopped, over the constructed S&P 600 its comparisons are proved
// on. A history built again leaves every row of the dip as it stood, marks of the test's own among them, and writes every other
// row as the same build with none stopped writes it; one built for the first time writes none of the dip; the monthly rebuild
// counts none of its rows as lost, so it writes; and a night settles, removes and writes none of them.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
public partial class NightlyRun
{
    static IReadOnlyList<StoppedStrategy> DipStoppedForTheLedger => [new(DipRule.Name, new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero))];

    static SetupLedger LedgerAt(TemporaryStore store, int hour, int minute = 0) =>
        new(FixedClock.At(new DateTimeOffset(2026, 7, 21, hour, minute, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile);

    static Task<int> BuildTheComparison(TemporaryStore store, int hour, bool again) =>
        LedgerAt(store, hour).BuildAsync(store.Root, "SML", LedgerSession(ComparisonFrom), LedgerSession(ComparisonThrough), new StringWriter(), again: again);

    // Every row of the ledger's three tables, the history's and the nights' alike, and the summary's without the time it was worked.
    static string[] LedgerRowsOf(TemporaryStore store)
    {
        using var connection = store.Open();

        var rows = new List<string>();

        foreach (var table in new[] { "setup", "setup_night", "ledger_summary" })
        {
            using var command = connection.CreateCommand();

            command.CommandText = $"SELECT * FROM {table};";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                rows.Add(table + "|" + string.Join("|", Enumerable.Range(0, reader.FieldCount)
                    .Where(at => reader.GetName(at) != "refreshed_at")
                    .Select(at => reader.IsDBNull(at) ? "null" : Convert.ToString(reader.GetValue(at), CultureInfo.InvariantCulture))));
            }
        }

        return [.. rows.Order(StringComparer.Ordinal)];
    }

    // Each of the three opens on its index and its strategy.
    static string[] OfTheDip(TemporaryStore store) => [.. LedgerRowsOf(store).Where(row => row.Split('|')[2] == DipRule.Name)];

    static string[] OfEveryOther(TemporaryStore store) => [.. LedgerRowsOf(store).Where(row => row.Split('|')[2] != DipRule.Name)];

    [Fact]
    public async Task AHistoryBuiltAgainWithAStrategyStoppedLeavesItsRowsAsTheyStoodAndWritesEveryOtherRowTheSame()
    {
        using var running = ComparisonStore();

        Assert.Equal(0, await BuildTheComparison(running, 12, again: false));

        // Marks of the test's own on the dip's rows, so a row left is told from one removed and written again; and eleven more of
        // its setups with a benchmark, which no build gives again.
        ComparisonExecute(running,
        [
            "UPDATE setup SET cost = 7.25 WHERE family = 'dip';",
            "UPDATE setup_night SET members = 99 WHERE family = 'dip';",
            "UPDATE ledger_summary SET night_rows = 99 WHERE family = 'dip';",
            .. Enumerable.Range(1, 11).Select(place =>
                "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, entry, stop, cap, end, settled, source, pin, result, benchmark, edge) "
                + FormattableString.Invariant($"VALUES ('SML', 'dip', 'ZZ{place:00}', '{LedgerStamp(100)}', 'the dip', 0, '100', '97', 5, 'stop', 1, 'history', '{LedgerReadings.Version}', -1.0, 0.0, -1.0);")),
        ]);

        using var stopped = running.Copy();
        using var fresh = ComparisonStore();

        var standing = OfTheDip(running);

        // Two setups of its own, the eleven, a row a session built and one for the year.
        Assert.Equal(2 + 11 + (ComparisonThrough - ComparisonFrom + 1) + 1, standing.Length);
        Assert.Equal(0, await BuildTheComparison(running, 13, again: true));

        using (StoppedStrategies.Use(DipStoppedForTheLedger))
        {
            Assert.Equal(0, await BuildTheComparison(stopped, 13, again: true));
            Assert.Equal(0, await BuildTheComparison(fresh, 13, again: false));
        }

        Assert.Empty(standing.Intersect(OfTheDip(running)));
        Assert.Equal(standing, OfTheDip(stopped));
        Assert.Empty(OfTheDip(fresh));

        var others = OfEveryOther(running);

        Assert.True(others.Length > 400, $"{others.Length} other rows, expected over 400.");
        Assert.Equal(others, OfEveryOther(stopped));
        Assert.Equal(others, OfEveryOther(fresh));

        // The monthly rebuild reads the dip's thirteen as no loss: it is written, on the two breakouts it gives again.
        using (StoppedStrategies.Use(DipStoppedForTheLedger))
        {
            var (written, words) = await LedgerAt(stopped, 14).RebuildAsync(stopped.Root, ["SML"], new StringWriter());

            Assert.True(written, words);
            Assert.Equal("every index's history written again: the S&P 600 2 with a benchmark against the standing 2", words);
        }

        Assert.Equal(standing, OfTheDip(stopped));
        Assert.Equal(others, OfEveryOther(stopped));
    }

    [Fact]
    public async Task ANightWithAStrategyStoppedSettlesRemovesAndWritesNoRowOfIt()
    {
        using var running = ComparisonStore();

        // The night every price halves, on which every member meets the dip; and two setups of an earlier night, one of the dip and
        // one the breakout's, alike to the cent: listed at 100 where every close stands until the night, so each runs to the last
        // of its five sessions, as every other member's trade beside it does.
        ComparisonExecute(running,
        [
            .. new[] { "AAA", "BBB", "CCC", "EEE", "GGG" }.Select(ticker => ComparisonBar("bar", ticker, ComparisonNight, 50m, 50m, 1_000_000, "constructed")),
            .. new[] { "dip", "breakout" }.Select(family =>
                "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, entry, stop, trail, cap, risk_moves, end, settled, source, pin) "
                + $"VALUES ('SML', '{family}', 'AAA', '{LedgerStamp(131)}', 'the {family}', 0, '100', '97', '3', 5, 3.0, '{SetupEnds.Open}', 0, '{SetupLedger.NightSource}', '{LedgerReadings.Version}');"),
        ]);

        using var stopped = running.Copy();

        var standing = OfTheDip(stopped);

        Assert.Single(standing);
        Assert.All((await LedgerAt(running, 21, 10).NightAsync("night")).Indices, index => Assert.Null(index.Fault));

        using (StoppedStrategies.Use(DipStoppedForTheLedger))
        {
            Assert.All((await LedgerAt(stopped, 21, 10).NightAsync("night")).Indices, index => Assert.Null(index.Fault));
        }

        // With none stopped the night closes the dip's setup at its last session as it closes the breakout's, and writes its own.
        static string[] Ends(TemporaryStore store) => [.. Texts(store, $"SELECT family || '|' || end || '|' || IFNULL(sessions, 'none') FROM setup WHERE session_date = '{LedgerStamp(131)}' ORDER BY family;")];

        Assert.Equal([$"breakout|{SetupEnds.Cap}|5", $"dip|{SetupEnds.Cap}|5"], Ends(running));
        Assert.Equal(["5"], Texts(running, $"SELECT COUNT(*) FROM setup WHERE family = 'dip' AND session_date = '{LedgerStamp(ComparisonNight)}';"));

        // Stopped, the night leaves its one setup open, and writes nothing of it.
        Assert.Equal([$"breakout|{SetupEnds.Cap}|5", $"dip|{SetupEnds.Open}|none"], Ends(stopped));
        Assert.Equal(standing, OfTheDip(stopped));
        Assert.Equal(OfEveryOther(running), OfEveryOther(stopped));

        // A night run again removes its own rows before it writes them, and the dip's still stand: a setup of the night, the
        // night's count of them, and the figures of the year.
        ComparisonExecute(stopped, [
            "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, entry, stop, trail, cap, risk_moves, end, settled, source, pin) "
            + $"VALUES ('SML', 'dip', 'CCC', '{LedgerStamp(ComparisonNight)}', 'the dip', 0, '50', '47', '3', 5, 3.0, '{SetupEnds.Open}', 0, '{SetupLedger.NightSource}', '{LedgerReadings.Version}');",
            $"INSERT INTO setup_night (index_code, family, session_date, members, setups, live_passes, source) VALUES ('SML', 'dip', '{LedgerStamp(ComparisonNight)}', 5, 1, 0, '{SetupLedger.NightSource}');",
            $"INSERT INTO ledger_summary (index_code, family, year, setups, live_passes, night_rows, picked, settled, refreshed_at) VALUES ('SML', 'dip', {LedgerSession(ComparisonNight).Year}, 2, 0, 2, 0, 0, '2026-07-21T21:10:00Z');"]);

        var left = OfTheDip(stopped);

        Assert.Equal(standing.Length + 3, left.Length);

        using (StoppedStrategies.Use(DipStoppedForTheLedger))
        {
            Assert.All((await LedgerAt(stopped, 22).NightAsync("night-again")).Indices, index => Assert.Null(index.Fault));
        }

        Assert.Equal(left, OfTheDip(stopped));
        Assert.Equal(OfEveryOther(running), OfEveryOther(stopped));
    }

    // A night with nothing of a stopped strategy left to close writes no row of its step, and is finished all the same: asked for
    // the rest of it, it runs nothing.
    [Fact]
    public async Task ANightWithAStrategyStoppedIsFinishedWithNoRowOfItsStep()
    {
        using var store = new TemporaryStore();
        using var held = StoppedStrategies.Use(DipStoppedForTheLedger);
        var (code, output, error, _) = await TriedNightAsync(store, failures: 0);

        Assert.True(code == 0, error + output);
        Assert.DoesNotContain(Stages(store, Tried), row => row[0] == EquityBrief.Worker.Dips.DipFamily.Stage);

        var (after, said, _, _) = await TriedNightAsync(store, failures: 0, tryNumber: 2, resume: true);

        Assert.Equal(0, after);
        Assert.Contains($"every step of {Tried} has finished, so there is nothing to run", said, StringComparison.Ordinal);
    }
}
