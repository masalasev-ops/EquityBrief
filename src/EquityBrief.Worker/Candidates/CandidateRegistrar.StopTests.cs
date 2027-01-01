using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Candidates;

// A test to stop, by the name it is registered under or waits to be, and why in the words its page will say.
public sealed record TestToStop(string Candidate, string Why);

// The tests stopped together: each registered one retired and each waiting one given its stop, all at one instant or none.
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
public sealed partial class CandidateRegistrar
{
    public const string TestsStopped = "tests stopped";

    const string WaitingStanding = @"
        SELECT id, candidate FROM waiting_variant w
        WHERE NOT EXISTS (SELECT 1 FROM waiting_variant_stop s WHERE s.waiting_id = w.id);";

    // Refused whole where any name is a rule and not a test of one, stands nowhere, is named twice or gives no reason, so a list with
    // one line wrong stops nothing. What each held is closed by the next night, since a stop writes the register alone.
    public async Task<RegistrationOutcome> StopTestsAsync(IReadOnlyList<TestToStop> tests, bool byItself, string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        if (tests.Count == 0)
        {
            return await RefuseAsync("no test was named, so nothing was stopped.");
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt).ToDictionary(row => row.Candidate, StringComparer.Ordinal);
        var waiting = await WaitingToStopAsync(connection, transaction, cancellation);

        foreach (var test in tests)
        {
            var refused = tests.Count(one => one.Candidate == test.Candidate) > 1 ? "is named twice"
                : FamilyRecords.IsLive(test.Candidate) ? "is the rule itself and no test of it"
                : string.IsNullOrWhiteSpace(test.Why) ? "gives no reason, and its page says why it stopped"
                : !standing.ContainsKey(test.Candidate) && !waiting.ContainsKey(test.Candidate) ? "is no test that runs or waits"
                : null;

            if (refused is not null)
            {
                return await RefuseAsync($"'{test.Candidate}' {refused}, so none of the {tests.Count.ToString(CultureInfo.InvariantCulture)} was stopped.");
            }
        }

        var opening = byItself ? StoppedTests.ByItsRule : StoppedTests.ByTheOperator;
        var appended = rows;
        var (stopped, let) = (0, 0);

        foreach (var test in tests)
        {
            var runs = standing.TryGetValue(test.Candidate, out var row);

            // One that waited until its place came runs under the name it waited by, and stops in both, so it is never followed again.
            if (waiting.TryGetValue(test.Candidate, out var number))
            {
                await using var command = connection.CreateCommand();

                command.Transaction = transaction;
                command.CommandText = StopWaiting;
                command.Parameters.AddWithValue("$waiting_id", number);
                command.Parameters.AddWithValue("$stopped_at", startedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$by_itself", byItself ? 1 : 0);
                command.Parameters.AddWithValue("$why", test.Why);
                command.Parameters.AddWithValue("$run_id", runId);
                await command.ExecuteNonQueryAsync(cancellation);
                let += runs ? 0 : 1;
            }

            if (runs)
            {
                var evidence = opening + test.Why;
                var id = await AppendAsync(
                    connection, appended, row!.Candidate, row.Rule, row.Test, row.Evaluator, row.Parameters,
                    row.EvaluatorVersion, Retired, row.Candidate, startedAt, evidence, cancellation);

                appended = [.. appended, row with { Id = id, Event = Retired, Retires = row.Candidate, RegisteredAt = startedAt, Evidence = evidence }];
                stopped++;
            }
        }

        // The tests are named on the older versions page alone, so the run log's row counts them.
        var detail = FormattableString.Invariant($"{stopped} test(s) that ran and {let} that waited stopped {(byItself ? "by their own rule" : "on the operator's word")} at one instant");

        await RecordAsync(connection, runId, startedAt, TestsStopped, tests.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(TestsStopped, null, detail);
    }

    static async Task<IReadOnlyDictionary<string, long>> WaitingToStopAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = WaitingStanding;

        var waiting = new Dictionary<string, long>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            waiting[reader.GetString(1)] = reader.GetInt64(0);
        }

        return waiting;
    }
}
