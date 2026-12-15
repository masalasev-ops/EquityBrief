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
            new StoreTouch(Store.PickerVersionEvent, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    // The index's running version by its newest running event, none where none names one and the first picker runs.
    const string Running = @"
        SELECT v.id, v.made, v.rule_line, v.cuts, v.tested FROM picker_version_event e JOIN picker_version v ON v.index_code = e.index_code AND v.made = e.made
        WHERE e.index_code = $index AND e.standing = 'running' ORDER BY e.id DESC LIMIT 1;";

    const string HeldKind = "SELECT COUNT(*) FROM picker_version WHERE index_code = $index AND made_from = $from;";

    const string InsertFromRunning = @"
        INSERT INTO picker_version (index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at)
        VALUES ($index, (SELECT COALESCE(MAX(made), 0) + 1 FROM picker_version WHERE index_code = $index), $rule, $cuts, $tested, $parent, $from, NULL, $made_on, $run, $at)
        RETURNING made;";

    // Each index's version made from the past cases, once: its running
    // version, the first picker where no event names another, with each stock's past-case line added to its round-two sheet,
    // standing on paper from the day it is made. Without the word it states what it would make and makes nothing.
    // see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan
    public Task<IReadOnlyList<(string Index, int Made)>> MakePastCasesAsync(bool word, TextWriter output, CancellationToken cancellation = default) =>
        MakeFromRunningAsync(PickerVersions.FromPastCases, "picker-past-cases-", "with the past-case line", word, output, cancellation);

    // Each index's version striking out its account's stocks, once: its running version, reusing that version's answers each
    // night and asking again only the rankings a stock its own account holds or waits on won a place in, standing on paper from
    // the day it is made. Without the word it states what it would make and makes nothing.
    // see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through
    public Task<IReadOnlyList<(string Index, int Made)>> MakeHeldDroppedAsync(bool word, TextWriter output, CancellationToken cancellation = default) =>
        MakeFromRunningAsync(PickerVersions.FromHeldDropped, "picker-held-dropped-", "with its account's stocks struck out", word, output, cancellation);

    async Task<IReadOnlyList<(string Index, int Made)>> MakeFromRunningAsync(string from, string prefix, string with, bool word, TextWriter output, CancellationToken cancellation)
    {
        var made = new List<(string, int)>();
        var runId = prefix + clock.UtcNow.UtcDateTime.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var day = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var index in JudgeNight.Indices)
        {
            await using (var held = connection.CreateCommand())
            {
                held.Transaction = transaction;
                held.CommandText = HeldKind;
                held.Parameters.AddWithValue("$index", index);
                held.Parameters.AddWithValue("$from", from);

                if (Convert.ToInt64(await held.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture) > 0)
                {
                    output.WriteLine($"{Stage}: the {index} index holds its version made from the {(from == PickerVersions.FromPastCases ? from : "running version " + with)} already");
                    continue;
                }
            }

            (long? Id, int Made, object Rule, object Cuts, object Tested) running = (null, 0, DBNull.Value, DBNull.Value, DBNull.Value);

            await using (var read = connection.CreateCommand())
            {
                read.Transaction = transaction;
                read.CommandText = Running;
                read.Parameters.AddWithValue("$index", index);

                await using var row = await read.ExecuteReaderAsync(cancellation);

                if (await row.ReadAsync(cancellation))
                {
                    running = (row.GetInt64(0), row.GetInt32(1), row.IsDBNull(2) ? DBNull.Value : row.GetString(2), row.IsDBNull(3) ? DBNull.Value : row.GetString(3), row.IsDBNull(4) ? DBNull.Value : row.GetString(4));
                }
            }

            output.WriteLine(FormattableString.Invariant($"{Stage}: the {index} index's running version {running.Made} {with}, {(word ? "made" : "to make")} on paper from {day}"));

            if (!word)
            {
                continue;
            }

            await using var insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = InsertFromRunning;
            insert.Parameters.AddWithValue("$index", index);
            insert.Parameters.AddWithValue("$from", from);
            insert.Parameters.AddWithValue("$rule", running.Rule);
            insert.Parameters.AddWithValue("$cuts", running.Cuts);
            insert.Parameters.AddWithValue("$tested", running.Tested);
            insert.Parameters.AddWithValue("$parent", (object?)running.Id ?? DBNull.Value);
            insert.Parameters.AddWithValue("$made_on", day);
            insert.Parameters.AddWithValue("$run", runId);
            insert.Parameters.AddWithValue("$at", at);
            made.Add((index, (int)(long)(await insert.ExecuteScalarAsync(cancellation))!));
        }

        if (!word)
        {
            output.WriteLine($"{Stage}: nothing written; give '--word' to make them");

            return made;
        }

        if (made.Count == 0)
        {
            return made;
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertRun;
            command.Parameters.AddWithValue("$run", runId);
            command.Parameters.AddWithValue("$stage", Stage);
            command.Parameters.AddWithValue("$started", at);
            command.Parameters.AddWithValue("$ended", clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$rows", made.Count);
            command.Parameters.AddWithValue("$detail", string.Join("; ", made.Select(one => FormattableString.Invariant($"{one.Item1} version {one.Item2} made from the {(from == PickerVersions.FromPastCases ? from : "running version " + with)}"))));
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return made;
    }

    const string InsertLessons = @"
        INSERT INTO picker_version (index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at, lesson_id)
        VALUES ($index, (SELECT COALESCE(MAX(made), 0) + 1 FROM picker_version WHERE index_code = $index), $rule, $cuts, NULL, $parent, 'lessons', NULL, $made_on, $run, $at, $lesson)
        RETURNING made;";

    // An index's version made from the month's lessons: its running version's rule and cut points, where it trades one, with the
    // lessons on its round-two sheet, its parent the running version and no tested years, standing on paper from the day it
    // is made.
    // see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
    public async Task<int> MakeFromLessonsAsync(string index, long lesson, string runId, CancellationToken cancellation = default)
    {
        var day = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        (long? Id, object Rule, object Cuts) running = (null, DBNull.Value, DBNull.Value);

        await using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = Running;
            read.Parameters.AddWithValue("$index", index);

            await using var row = await read.ExecuteReaderAsync(cancellation);

            if (await row.ReadAsync(cancellation))
            {
                running = (row.GetInt64(0), row.IsDBNull(2) ? DBNull.Value : row.GetString(2), row.IsDBNull(3) ? DBNull.Value : row.GetString(3));
            }
        }

        int made;

        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = InsertLessons;
            insert.Parameters.AddWithValue("$index", index);
            insert.Parameters.AddWithValue("$rule", running.Rule);
            insert.Parameters.AddWithValue("$cuts", running.Cuts);
            insert.Parameters.AddWithValue("$parent", (object?)running.Id ?? DBNull.Value);
            insert.Parameters.AddWithValue("$made_on", day);
            insert.Parameters.AddWithValue("$run", runId);
            insert.Parameters.AddWithValue("$at", at);
            insert.Parameters.AddWithValue("$lesson", lesson);
            made = (int)(long)(await insert.ExecuteScalarAsync(cancellation))!;
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertRun;
            command.Parameters.AddWithValue("$run", runId + "-" + Stage + "-" + index);
            command.Parameters.AddWithValue("$stage", Stage);
            command.Parameters.AddWithValue("$started", at);
            command.Parameters.AddWithValue("$ended", clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$rows", 1);
            command.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{index} version {made} made from the month's lessons"));
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return made;
    }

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
