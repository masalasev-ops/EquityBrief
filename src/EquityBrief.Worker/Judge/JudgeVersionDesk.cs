using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// From 24.33 the AI stock picker's new versions, one of the picker's own components: of the rules the one tester tested for an
// index in a Sunday run, the one that passed ranked best on 2005 to 2018 makes the index's new picker version, with its rule,
// the cut points its test read and the index's newest rule version as its parent. A version no event names stands on paper
// from the day it was made, so the night's picker writes every event and the desk none.
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
public sealed class JudgeVersionDesk(IClock clock, string databaseFile) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.PickerVersion, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    const string InsertVersion = @"
        INSERT INTO picker_version (index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at)
        VALUES ($index, (SELECT COALESCE(MAX(made), 0) + 1 FROM picker_version WHERE index_code = $index), $rule, $cuts, $tested,
            (SELECT id FROM picker_version WHERE index_code = $index AND rule_line IS NOT NULL ORDER BY made DESC LIMIT 1), 'rule', $notebook, $made_on, $run, $at)
        RETURNING made;";

    public const string Stage = "picker-versions";

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run, $stage, $started, $ended, 'ok', $rows, 0, 0, '0', $detail);";

    // Each index's new version from its rules that passed in the run, none where none passed; the versions made, by index.
    public async Task<IReadOnlyList<(string Index, int Made, string Rule)>> MakeAsync(IReadOnlyList<PickerRuleTested> tested, string runId, CancellationToken cancellation = default)
    {
        var made = new List<(string, int, string)>();
        var passed = tested.Where(one => one.Verdict.Verdict == IdeaTester.Passed).ToArray();
        var started = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
        var day = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        foreach (var index in passed.Select(one => one.Rule.Index).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            var own = passed.Where(one => one.Rule.Index == index).ToArray();

            if (PickerVersions.BestPassed(own.Select(one => (one.Rule.Canonical, one.Figures.EarlyEdge))) is not { } best)
            {
                continue;
            }

            var chosen = own.First(one => one.Rule.Canonical == best);
            long version;

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = InsertVersion;
                command.Parameters.AddWithValue("$index", index);
                command.Parameters.AddWithValue("$rule", chosen.Rule.Canonical);
                command.Parameters.AddWithValue("$cuts", JsonSerializer.Serialize(chosen.Cuts));
                command.Parameters.AddWithValue("$tested", JsonSerializer.Serialize(chosen.Tested));
                command.Parameters.AddWithValue("$notebook", chosen.Notebook);
                command.Parameters.AddWithValue("$made_on", day);
                command.Parameters.AddWithValue("$run", runId);
                command.Parameters.AddWithValue("$at", at);
                version = (long)(await command.ExecuteScalarAsync(cancellation))!;
            }

            made.Add((index, (int)version, best));
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertRun;
            command.Parameters.AddWithValue("$run", runId + "-" + Stage);
            command.Parameters.AddWithValue("$stage", Stage);
            command.Parameters.AddWithValue("$started", started);
            command.Parameters.AddWithValue("$ended", at);
            command.Parameters.AddWithValue("$rows", made.Count);
            command.Parameters.AddWithValue("$detail", made.Count == 0
                ? FormattableString.Invariant($"{tested.Count} rule(s) tested, none passed, no version made")
                : string.Join("; ", made.Select(one => FormattableString.Invariant($"{one.Item1} version {one.Item2}"))));
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return made;
    }
}
