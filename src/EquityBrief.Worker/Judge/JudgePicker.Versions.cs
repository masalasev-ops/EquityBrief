using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// From 24.33 the night's picker versions off the version store, for each index on its own. A press the operator made inside
// a case's window switches its index from the case's first night: a promoted version running from it, the version it replaces
// standing replaced; a stop press stopping an older replaced version. Then each index runs its running version, the one it
// most recently replaced and every older replaced version not yet stopped, and its versions waiting on paper within the
// survivors' cap, in the order they were made, the rest queued and not run.
// see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
public sealed partial class JudgePicker
{
    const string Versions = "SELECT v.index_code, v.made, v.rule_line, v.cuts, v.made_from, l.lessons FROM picker_version v LEFT JOIN picker_lesson l ON l.id = v.lesson_id ORDER BY v.index_code, v.made;";

    // Every version stands on paper from the day it was made, and then as its events say, in the order written.
    const string Events = @"
        SELECT index_code, made, standing FROM (
            SELECT index_code, made, 'paper' AS standing, 0 AS id FROM picker_version WHERE made_on <= $session
            UNION ALL
            SELECT index_code, made, standing, id FROM picker_version_event WHERE from_session <= $session)
        ORDER BY id, index_code, made;";

    // The presses that counted on a standing case whose first night is this one, each once.
    const string Counted = @"
        SELECT p.index_code, p.made, p.kind, p.id FROM picker_version_press p
        WHERE p.counted = 1 AND p.stands = 1 AND p.first_night = $session
          AND NOT EXISTS (SELECT 1 FROM picker_version_event e WHERE e.why = 'switched on press ' || p.id)
        ORDER BY p.id;";


    const string NightReadings = "SELECT ticker, readings FROM ledger_reading WHERE index_code = $index AND session_date = $session;";

    // One version's slot on paper, as its replay runs it alone, none where the index holds no such version.
    public static async Task<JudgeSlot?> SlotOfAsync(string databaseFile, string index, int made, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await foreach (var row in Read(connection, Versions, [], cancellation))
        {
            if (row.GetString(0) == index && row.GetInt32(1) == made)
            {
                return new JudgeSlot(index, JudgeStanding.Paper, made)
                {
                    Rule = row.IsDBNull(2) ? null : row.GetString(2),
                    Cuts = row.IsDBNull(3) ? null : JsonSerializer.Deserialize<Dictionary<string, double[]>>(row.GetString(3)),
                    PastCases = row.GetString(4) is PickerVersions.FromPastCases or PickerVersions.FromLessons,
                    Lessons = row.IsDBNull(5) ? null : JsonSerializer.Deserialize<string[]>(row.GetString(5)),
                    HeldDropped = row.GetString(4) == PickerVersions.FromHeldDropped,
                };
            }
        }

        return null;
    }

    // Each index's versions for the night, and those queued past the cap.
    public async Task<(IReadOnlyList<JudgeSlot> Slots, IReadOnlyList<JudgeSlot> Queued)> NightSlotsAsync(DateOnly session, CancellationToken cancellation = default)
    {
        var day = session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var versions = new Dictionary<(string Index, int Made), (string? Rule, IReadOnlyDictionary<string, double[]>? Cuts, bool PastCases, IReadOnlyList<string>? Lessons, bool HeldDropped)>();

        await foreach (var row in Read(connection, Versions, [], cancellation))
        {
            versions[(row.GetString(0), row.GetInt32(1))] = (
                row.IsDBNull(2) ? null : row.GetString(2),
                row.IsDBNull(3) ? null : JsonSerializer.Deserialize<Dictionary<string, double[]>>(row.GetString(3)),
                row.GetString(4) is PickerVersions.FromPastCases or PickerVersions.FromLessons,
                row.IsDBNull(5) ? null : JsonSerializer.Deserialize<string[]>(row.GetString(5)),
                row.GetString(4) == PickerVersions.FromHeldDropped);
        }

        var standing = await StandingsAsync(connection, day, cancellation);

        // A press that counted switches its index from this night, written once.
        var switches = new List<(string Index, int Made, string Kind, long Case)>();

        await foreach (var row in Read(connection, Counted, [("$session", day)], cancellation))
        {
            switches.Add((row.GetString(0), row.GetInt32(1), row.GetString(2), row.GetInt64(3)));
        }

        if (switches.Count > 0)
        {
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
            var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

            async Task Write(string index, int made, string stands, long id)
            {
                await using var command = connection.CreateCommand();

                command.Transaction = transaction;
                command.CommandText = InsertEvent;
                command.Parameters.AddWithValue("$index", index);
                command.Parameters.AddWithValue("$made", made);
                command.Parameters.AddWithValue("$standing", stands);
                command.Parameters.AddWithValue("$from", day);
                command.Parameters.AddWithValue("$why", "switched on press " + id.ToString(CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$at", at);
                await command.ExecuteNonQueryAsync(cancellation);
            }

            foreach (var (index, made, kind, id) in switches)
            {
                if (kind == "stop")
                {
                    await Write(index, made, "stopped", id);
                    continue;
                }

                await Write(index, RunningOf(standing, index), "replaced", id);
                await Write(index, made, "running", id);
            }

            await transaction.CommitAsync(cancellation);
            standing = await StandingsAsync(connection, day, cancellation);
        }

        var slots = new List<JudgeSlot>();
        var queued = new List<JudgeSlot>();

        JudgeSlot SlotOf(string index, JudgeStanding stands, int made) =>
            versions.TryGetValue((index, made), out var held) ? new JudgeSlot(index, stands, made) { Rule = held.Rule, Cuts = held.Cuts, PastCases = held.PastCases, Lessons = held.Lessons, HeldDropped = held.HeldDropped } : new JudgeSlot(index, stands, made);

        foreach (var index in JudgeNight.Indices)
        {
            var running = RunningOf(standing, index);
            var replaced = standing.Where(one => one.Index == index && one.Standing == "replaced").OrderByDescending(one => one.Order).Select(one => one.Made).ToArray();

            slots.Add(SlotOf(index, JudgeStanding.Running, running));

            if (replaced.Length > 0)
            {
                slots.Add(SlotOf(index, JudgeStanding.Replaced, replaced[0]));
            }

            // An older replaced version runs on paper until the operator stops it.
            slots.AddRange(replaced.Skip(1).Select(made => SlotOf(index, JudgeStanding.Paper, made)));

            var waiting = standing.Where(one => one.Index == index && one.Standing == "paper").Select(one => new PickerVersionRow(0, index, one.Made, null, null, PickerVersions.FromRule)).ToArray();

            foreach (var (version, place) in PickerVersions.Slots(waiting, int.MaxValue))
            {
                (place == PickerSlot.Runs ? slots : queued).Add(SlotOf(index, JudgeStanding.Paper, version.Made));
            }
        }

        return (slots, queued);
    }

    // Where each version stands on a night: its newest event from that night or before, in the order written.
    async Task<List<(string Index, int Made, string Standing, int Order)>> StandingsAsync(SqliteConnection connection, string day, CancellationToken cancellation)
    {
        var newest = new Dictionary<(string Index, int Made), (string Standing, int Order)>();
        var order = 0;

        await foreach (var row in Read(connection, Events, [("$session", day)], cancellation))
        {
            newest[(row.GetString(0), row.GetInt32(1))] = (row.GetString(2), ++order);
        }

        return [.. newest.Where(one => one.Value.Standing != "stopped").Select(one => (one.Key.Index, one.Key.Made, one.Value.Standing, one.Value.Order))];
    }

    // The index's running version: the one whose newest event says so, else the first, made 0.
    static int RunningOf(IEnumerable<(string Index, int Made, string Standing, int Order)> standing, string index) =>
        standing.Where(one => one.Index == index && one.Standing == "running").OrderByDescending(one => one.Order).Select(one => one.Made).DefaultIfEmpty(0).First();

    // The stocks a version's rule qualifies on the night's readings, against the cut points its test read.
    async Task<IReadOnlyList<string>> QualifiedAsync(SqliteConnection connection, JudgeSlot slot, PickerRule rule, string day, CancellationToken cancellation)
    {
        var places = Core.Ledger.LedgerReadings.All.Select((reading, at) => (reading.Column, at)).ToDictionary(one => one.Column, one => one.at, StringComparer.Ordinal);
        var readings = rule.Conditions.Select(condition => condition.Reading).Distinct(StringComparer.Ordinal).ToArray();
        var members = new List<IdeaSetup>();
        var session = DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        await foreach (var row in Read(connection, NightReadings, [("$index", slot.Index), ("$session", day)], cancellation))
        {
            if (row.IsDBNull(1))
            {
                continue;
            }

            using var list = JsonDocument.Parse(row.GetString(1));
            var values = new Dictionary<string, double>(StringComparer.Ordinal);

            foreach (var reading in readings)
            {
                if (places.TryGetValue(reading, out var at) && at < list.RootElement.GetArrayLength() && list.RootElement[at].ValueKind == JsonValueKind.Number)
                {
                    values[reading] = list.RootElement[at].GetDouble();
                }
            }

            members.Add(new IdeaSetup(row.GetString(0), session, values));
        }

        return PickerVersions.Qualified(rule, members, slot.Cuts ?? new Dictionary<string, double[]>());
    }

    static async IAsyncEnumerable<SqliteDataReader> Read(SqliteConnection connection, string sql, IReadOnlyList<(string Name, object Value)> parameters, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            yield return reader;
        }
    }
}
