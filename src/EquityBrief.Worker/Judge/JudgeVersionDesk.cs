using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The AI stock picker's new versions, one of the picker's own components, each made on the operator's yes and in no other way: from a
// rule the one tester passed, with its rule, the cut points its test read and the index's newest rule version as its parent, or from a
// month's lessons. A version no event names stands on paper from the day it was made, so the night's picker writes every event and the
// desk none.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
public sealed class JudgeVersionDesk(IClock clock, string databaseFile) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.PickerVersion, Touch.Read | Touch.Insert),
            new StoreTouch(Store.PickerVersionEvent, Touch.Read),
            new StoreTouch(Store.PickerRule, Touch.Read),
            new StoreTouch(Store.PickerLesson, Touch.Read),
            new StoreTouch(Store.Notebook, Touch.Read),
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

    // A month's lessons with the version already made from them, where one was.
    const string LessonRow = @"
        SELECT l.index_code, l.month, l.outcome, (SELECT v.made FROM picker_version v WHERE v.lesson_id = l.id) FROM picker_lesson l WHERE l.id = $id;";

    // An index's version made from a month's lessons on the operator's yes: its running version's rule and cut points, where it trades
    // one, with the lessons on its round-two sheet, its parent the running version and no tested years, standing on paper from the day
    // it is made. Without the word it states what it would make and makes nothing.
    // see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    public async Task<int> StartLessonsAsync(long lesson, bool word, TextWriter output, CancellationToken cancellation = default)
    {
        var day = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        (string Index, string Month, string Outcome, int? Made)? stored = null;

        await using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = LessonRow;
            read.Parameters.AddWithValue("$id", lesson);

            await using var row = await read.ExecuteReaderAsync(cancellation);

            if (await row.ReadAsync(cancellation))
            {
                stored = (row.GetString(0), row.GetString(1), row.GetString(2), row.IsDBNull(3) ? null : row.GetInt32(3));
            }
        }

        if (stored is not { } month || month.Outcome != PickerLessons.Written || month.Made is not null)
        {
            output.WriteLine(stored is not { } held ? FormattableString.Invariant($"{Stage}: no month of lessons {lesson} is stored, so nothing is started")
                : held.Made is { } already ? FormattableString.Invariant($"{Stage}: the lessons of {held.Month} for the {held.Index} index run as version {already} already, so nothing is started")
                : FormattableString.Invariant($"{Stage}: the lessons of {held.Month} for the {held.Index} index were not written ({held.Outcome}), so nothing is started"));

            return 1;
        }

        var index = month.Index;
        var runId = "picker-start-" + clock.UtcNow.UtcDateTime.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);

        output.WriteLine(FormattableString.Invariant($"{Stage}: the {index} index's running version with the lessons of {month.Month}, {(word ? "started" : "to start")} on paper from {day}"));

        if (!word)
        {
            output.WriteLine($"{Stage}: nothing written; give '--word', which is your yes to starting it");

            return 0;
        }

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

        int version;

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
            version = (int)(long)(await insert.ExecuteScalarAsync(cancellation))!;
        }

        await StartedAsync(connection, transaction, runId, at, FormattableString.Invariant($"{index} version {version} made from the lessons of {month.Month}, on the operator's yes"), cancellation);
        await transaction.CommitAsync(cancellation);
        output.WriteLine(FormattableString.Invariant($"{Stage}: version {version} of the {index} index stands on paper from {day}"));

        return 0;
    }

    async Task StartedAsync(SqliteConnection connection, SqliteTransaction transaction, string runId, string at, string detail, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = InsertRun;
        command.Parameters.AddWithValue("$run", runId);
        command.Parameters.AddWithValue("$stage", Stage);
        command.Parameters.AddWithValue("$started", at);
        command.Parameters.AddWithValue("$ended", clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$rows", 1);
        command.Parameters.AddWithValue("$detail", detail);
        await command.ExecuteNonQueryAsync(cancellation);
    }

    // A rule the picker wrote with what its test came to and the version already made from it, where one was.
    const string RuleRow = @"
        SELECT r.index_code, r.line, r.cuts, r.tested, r.notebook_id, n.verdict, (SELECT v.made FROM picker_version v WHERE v.notebook_id = r.notebook_id)
        FROM picker_rule r LEFT JOIN notebook n ON n.id = r.notebook_id WHERE r.id = $id;";

    const string InsertVersion = @"
        INSERT INTO picker_version (index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at)
        VALUES ($index, (SELECT COALESCE(MAX(made), 0) + 1 FROM picker_version WHERE index_code = $index), $rule, $cuts, $tested,
            (SELECT id FROM picker_version WHERE index_code = $index AND rule_line IS NOT NULL ORDER BY made DESC LIMIT 1), 'rule', $notebook, $made_on, $run, $at)
        RETURNING made;";

    public const string Stage = "picker-versions";

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run, $stage, $started, $ended, 'ok', $rows, 0, 0, '0', $detail);";

    // Of an index's rules that passed, the one named first to the operator, none where no early edge was worked.
    public static string? NamedFirst(IEnumerable<(string Line, double? EarlyEdge)> passed) => PickerVersions.BestPassed(passed);

    // An index's version made from one of the picker's own rules on the operator's yes, with the cut points and the tested years its test
    // left; refused where the rule did not pass, runs as a version already or was tested before its cut points were kept. Without the
    // word it states what it would make and makes nothing.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    public async Task<int> StartRuleAsync(long rule, bool word, TextWriter output, CancellationToken cancellation = default)
    {
        var day = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var runId = "picker-start-" + clock.UtcNow.UtcDateTime.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        (string Index, string Line, string? Cuts, string? Tested, long? Notebook, string? Verdict, int? Made)? stored = null;

        await using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = RuleRow;
            read.Parameters.AddWithValue("$id", rule);

            await using var row = await read.ExecuteReaderAsync(cancellation);

            if (await row.ReadAsync(cancellation))
            {
                stored = (row.GetString(0), row.GetString(1), row.IsDBNull(2) ? null : row.GetString(2), row.IsDBNull(3) ? null : row.GetString(3), row.IsDBNull(4) ? null : row.GetInt64(4), row.IsDBNull(5) ? null : row.GetString(5), row.IsDBNull(6) ? null : row.GetInt32(6));
            }
        }

        var refused = stored is not { } held ? FormattableString.Invariant($"no rule {rule} is stored")
            : held.Verdict != IdeaTester.Passed ? FormattableString.Invariant($"rule {rule} did not pass its test")
            : held.Made is { } already ? FormattableString.Invariant($"rule {rule} runs as version {already} already")
            : held.Cuts is null || held.Tested is null ? FormattableString.Invariant($"rule {rule} was tested before the values it needs were kept, so it has to be tested again first")
            : null;

        if (refused is not null)
        {
            output.WriteLine($"{Stage}: {refused}, so nothing is started");

            return 1;
        }

        var (index, line) = (stored!.Value.Index, stored.Value.Line);

        output.WriteLine(FormattableString.Invariant($"{Stage}: the {index} index's version on the picker's own rule {rule}, {(word ? "started" : "to start")} on paper from {day}: {line}"));

        if (!word)
        {
            output.WriteLine($"{Stage}: nothing written; give '--word', which is your yes to starting it");

            return 0;
        }

        long version;

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertVersion;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$rule", line);
            command.Parameters.AddWithValue("$cuts", stored.Value.Cuts!);
            command.Parameters.AddWithValue("$tested", stored.Value.Tested!);
            command.Parameters.AddWithValue("$notebook", stored.Value.Notebook!.Value);
            command.Parameters.AddWithValue("$made_on", day);
            command.Parameters.AddWithValue("$run", runId);
            command.Parameters.AddWithValue("$at", at);
            version = (long)(await command.ExecuteScalarAsync(cancellation))!;
        }

        await StartedAsync(connection, transaction, runId, at, FormattableString.Invariant($"{index} version {version} made from the picker's own rule {rule}, on the operator's yes"), cancellation);
        await transaction.CommitAsync(cancellation);
        output.WriteLine(FormattableString.Invariant($"{Stage}: version {version} of the {index} index stands on paper from {day}"));

        return 0;
    }
}
