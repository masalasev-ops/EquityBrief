using System.Globalization;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker;
using EquityBrief.Worker.Nights;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// nightly-run: a night started on the clock for a session whose night has finished writes nothing, and a night run again on
// purpose adds no row to any table but the run log, which holds a line a step a run.
// see: A night started on the clock writes nothing where its session's night has finished already
public partial class NightlyRun
{
    const string FirstOfTheEvening = "night-20260908T211000Z";

    const string SecondOfTheEvening = "night-20260908T221435Z";

    static async Task<(int Code, string Output, string Error)> EveningAsync(TemporaryStore store, string runId, bool onceASession)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = await Nightly.RunAsync(
            new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            NightFeeds.FromFixture(FixtureFolder()),
            "GSPC",
            FixedClock.At(Night, SessionZones.UnitedStates),
            output,
            error,
            runId,
            onceASession: onceASession);

        return (code, output.ToString(), error.ToString());
    }

    // Every table's rows as they are stored, in the order they are stored.
    static Dictionary<string, string[]> Held(TemporaryStore store)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile};Mode=ReadOnly");
        connection.Open();

        return StoreRows(store, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;")
            .ToDictionary(
                table => table[0],
                table =>
                {
                    using var reading = connection.CreateCommand();
                    reading.CommandText = $"SELECT * FROM \"{table[0]}\";";

                    var rows = new List<string>();
                    using var reader = reading.ExecuteReader();

                    while (reader.Read())
                    {
                        rows.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(at => reader.IsDBNull(at) ? "null" : Convert.ToString(reader.GetValue(at), CultureInfo.InvariantCulture))));
                    }

                    return rows.ToArray();
                },
                StringComparer.Ordinal);
    }

    [Fact]
    public async Task ANightStartedOnTheClockAfterItsSessionsNightFinishedWritesNothing()
    {
        using var store = new TemporaryStore();

        var (first, said, error) = await EveningAsync(store, FirstOfTheEvening, onceASession: true);

        Assert.True(first == 0, error + said);

        var after = Held(store);

        Assert.True(after.Values.Count(rows => rows.Length > 0) >= 10, "A whole night fills ten tables and more.");

        // The evening's second start, as a script read on into its own edit made one: refused with the night it found, the store
        // holding the same rows in every table, the run log's among them, and the lock let go.
        var (second, refused, _) = await EveningAsync(store, SecondOfTheEvening, onceASession: true);

        Assert.Equal(0, second);
        Assert.Contains($"the night of 2026-09-08 has finished already as {FirstOfTheEvening}, so this run wrote nothing", refused, StringComparison.Ordinal);
        Assert.Contains("nightly --session 2026-09-08", refused, StringComparison.Ordinal);
        Assert.Null(NightLock.Holder(Path.GetDirectoryName(store.DatabaseFile)!));

        var still = Held(store);

        Assert.Equal(after.Keys.Order(StringComparer.Ordinal), still.Keys.Order(StringComparer.Ordinal));

        foreach (var (table, rows) in after)
        {
            Assert.True(rows.SequenceEqual(still[table]), $"{table} holds {still[table].Length} row(s) where it held {rows.Length}, or rows of other words.");
        }

        // The next session's night is another night, and the one before it has none.
        var clock = FixedClock.At(Night, SessionZones.UnitedStates);

        Assert.NotNull(await NightResume.FinishedAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 8)));
        Assert.Null(await NightResume.FinishedAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 9)));
        Assert.Null(await NightResume.FinishedAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 4)));
    }

    [Fact]
    public async Task ANightThatStoppedBeforeItsCloseIsNoFinishedNight()
    {
        using var empty = new TemporaryStore();

        var clock = FixedClock.At(Night, SessionZones.UnitedStates);

        Assert.Null(await NightResume.FinishedAsync(empty.DatabaseFile, clock, new DateOnly(2026, 9, 8)));

        using var store = new TemporaryStore();

        store.Migrated();
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('{FirstOfTheEvening}', 'fetch', '2026-09-08T21:10:00Z', '2026-09-08T21:11:00Z', 'ok', 1, 0, 1, '0', NULL), " +
            $"('{FirstOfTheEvening}', '{NightClose.Stage}', '2026-09-08T21:12:00Z', '2026-09-08T21:13:00Z', '{NightClose.Failed}', 0, 0, 0, '0', 'stopped');");

        Assert.Null(await NightResume.FinishedAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 8)));

        // Its close held by a later try, and a newer night of another session beside it: the session's night is finished still.
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('{NightClose.TryId(FirstOfTheEvening, 2)}', '{NightClose.Stage}', '2026-09-08T21:30:00Z', '2026-09-08T21:31:00Z', 'ok', 0, 0, 0, '0', NULL), " +
            "('night-20260909T211000Z', 'fetch', '2026-09-09T21:10:00Z', '2026-09-09T21:11:00Z', 'ok', 1, 0, 1, '0', NULL);");

        Assert.Equal(FirstOfTheEvening, (await NightResume.FinishedAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 8)))?.FirstTry);
        Assert.Null(await NightResume.FinishedAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 9)));
    }

    [Fact]
    public async Task ANightRunAgainOnPurposeAddsNoRowToAnyTableButTheRunLog()
    {
        using var store = new TemporaryStore();

        var (first, said, error) = await EveningAsync(store, FirstOfTheEvening, onceASession: false);

        Assert.True(first == 0, error + said);

        var once = Held(store);
        var (second, again, failed) = await EveningAsync(store, SecondOfTheEvening, onceASession: false);

        Assert.True(second == 0, failed + again);

        var twice = Held(store);
        var grown = twice.Where(table => table.Value.Length != once[table.Key].Length).Select(table => $"{table.Key} from {once[table.Key].Length} to {table.Value.Length}").ToArray();

        Assert.Equal([$"run_log from {once["run_log"].Length} to {once["run_log"].Length * 2}"], grown);
    }

    [Fact]
    public void TheWorkersOwnVerbRefusesANightItsSessionHoldsFinishedAndRunsOneNamedOnPurpose()
    {
        using var store = new TemporaryStore();

        store.Migrated();

        var clock = SystemClock.ForUnitedStatesSessions();
        var id = FormattableString.Invariant($"night-{clock.UtcNow:yyyyMMddTHHmmssZ}");

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('{id}', '{NightClose.Stage}', '2026-09-08T21:12:00Z', '2026-09-08T21:13:00Z', 'ok', 0, 0, 0, '0', NULL);");

        var dotnet = Shell.Locate("dotnet");
        var worker = Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll");

        Assert.NotNull(dotnet);

        var run = Shell.Run(dotnet!, [worker, "nightly", "--fixture", FixtureFolder()], store.Root, store.WorkerEnvironment());

        Assert.True(run.ExitCode == 0, run.Output);
        Assert.Contains($"has finished already as {id}, so this run wrote nothing", run.StandardOutput, StringComparison.Ordinal);
        Assert.Equal([[id]], StoreRows(store, "SELECT run_id FROM run_log;"));
    }
}
