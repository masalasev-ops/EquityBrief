using System.Globalization;
using System.Text.Json;
using EquityBrief.Api.Passes;
using EquityBrief.Core.Judge;

namespace EquityBrief.Api.Reading;

// One of an index's picker versions as the page reads it: the order it was made in, its rule's line, the version it was made
// from, the day it was made, each closed trade's result over its tested years in the order it closed, and its test's figures
// as the notebook holds them.
public sealed record PickerVersionStored(string Index, int Made, string? RuleLine, int? ParentMade, DateOnly MadeOn, IReadOnlyList<double> Tested)
{
    public int? EarlyTrades { get; init; }

    public double? EarlyEdge { get; init; }

    public int? LateTrades { get; init; }

    public double? LateEdge { get; init; }

    // The month's lessons a version made from them carries, none on any other.
    public IReadOnlyList<string>? Lessons { get; init; }

    // What it was made from: a rule, the month's lessons, the past cases, or the running version with its account's stocks
    // struck out.
    public string MadeFrom { get; init; } = PickerVersions.FromRule;
}

// Where a version stood from a night, in the order written.
public sealed record PickerVersionStanding(string Index, int Made, string Standing, DateOnly From, int Order);

// A press on a version that counted, with the night that answers it and what the page said of it.
public sealed record PickerVersionPressed(string Index, int Made, DateOnly FirstNight, string Said);

// The picker's versions, where they stood and how many of its rules each index has tried.
public sealed record PickerVersionsRead(IReadOnlyList<PickerVersionStored> Versions, IReadOnlyList<PickerVersionStanding> Standings, IReadOnlyDictionary<string, int> Tried, DateOnly Today)
{
    public IReadOnlyList<PickerVersionPressed> Presses { get; init; } = [];

    public static readonly PickerVersionsRead None = new([], [], new Dictionary<string, int>(StringComparer.Ordinal), DateOnly.MinValue);

    // Where each of an index's versions stands on a day: its newest standing from that day or before, a stopped one among them.
    public IReadOnlyDictionary<int, string> On(string index, DateOnly day) =>
        Standings.Where(one => one.Index == index && one.From <= day).OrderBy(one => one.Order)
            .GroupBy(one => one.Made).ToDictionary(group => group.Key, group => group.Last().Standing);

    // The index's running version on a day: the one whose newest standing says so, else the first, made 0.
    public int RunningOn(string index, DateOnly day) =>
        Standings.Where(one => one.Index == index && one.From <= day).OrderBy(one => one.Order).GroupBy(one => one.Made)
            .Select(group => group.Last()).Where(one => one.Standing == "running").OrderByDescending(one => one.Order).Select(one => one.Made).DefaultIfEmpty(0).First();
}

// From 24.33 the picker's versions, where each stood and the presses on their cases, read from the store; and a press of
// Promote or Stop, written as the operator's word for the night to answer.
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
public sealed partial class ReadApi
{
    const string PickerVersionRows = @"
        SELECT v.index_code, v.made, v.rule_line, (SELECT p.made FROM picker_version p WHERE p.id = v.parent_id), v.made_on, v.tested,
               n.early_picks, n.early_edge, n.late_picks, n.late_edge, l.lessons, v.made_from
        FROM picker_version v LEFT JOIN notebook n ON n.id = v.notebook_id LEFT JOIN picker_lesson l ON l.id = v.lesson_id
        ORDER BY v.index_code, v.made;";

    const string PickerVersionStandings = "SELECT index_code, made, standing, from_session FROM picker_version_event ORDER BY id;";

    const string PickerRulesTried = "SELECT index_code, COUNT(*) FROM notebook WHERE source = 'the picker' AND index_code IS NOT NULL GROUP BY index_code;";

    const string PickerPressesCounted = "SELECT index_code, made, first_night, said FROM picker_version_press WHERE counted = 1 ORDER BY id;";

    public async Task<PickerVersionsRead> PickerVersionsAsync()
    {
        var versions = new List<PickerVersionStored>();
        var standings = new List<PickerVersionStanding>();
        var tried = new Dictionary<string, int>(StringComparer.Ordinal);

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PickerVersionRows;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                versions.Add(new PickerVersionStored(
                    reader.GetString(0),
                    reader.GetInt32(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    Day(reader.GetString(4)),
                    reader.IsDBNull(5) ? [] : JsonSerializer.Deserialize<double[]>(reader.GetString(5)) ?? [])
                {
                    EarlyTrades = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    EarlyEdge = reader.IsDBNull(7) ? null : reader.GetDouble(7),
                    LateTrades = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                    LateEdge = reader.IsDBNull(9) ? null : reader.GetDouble(9),
                    Lessons = reader.IsDBNull(10) ? null : JsonSerializer.Deserialize<string[]>(reader.GetString(10)),
                    MadeFrom = reader.GetString(11),
                });
            }
        }

        // Every version stands on paper from the day it was made, and then as its events say.
        var order = 0;

        standings.AddRange(versions.Select(version => new PickerVersionStanding(version.Index, version.Made, "paper", version.MadeOn, ++order)));

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PickerVersionStandings;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                standings.Add(new PickerVersionStanding(reader.GetString(0), reader.GetInt32(1), reader.GetString(2), Day(reader.GetString(3)), ++order));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PickerRulesTried;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                tried[reader.GetString(0)] = reader.GetInt32(1);
            }
        }

        var presses = new List<PickerVersionPressed>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PickerPressesCounted;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                presses.Add(new PickerVersionPressed(reader.GetString(0), reader.GetInt32(1), Day(reader.GetString(2)), reader.GetString(3)));
            }
        }

        return new PickerVersionsRead(versions, standings, tried, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime)) { Presses = presses };
    }

    // A press of Promote or Stop on a version: always written, as the operator's word, with whether it counted and what it
    // said. Promote counts only on a case that stands at the newest monthly run, pressed from that run until the night after
    // it; Stop only on a replaced version older than the most recent, from the next night. The night's run answers a press that
    // counted at its start.
    public async Task<RequestWritten> PickerPressAsync(string index, int made, string kind, bool stands, bool stoppable, DateOnly nextNight)
    {
        var now = clock.UtcNow.UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var run = PickerVersions.NewestMonthlyRun(today);
        var first = PickerVersions.FirstNightAfter(run);

        // A press on the first night's own day counts until that night is stored.
        var before = await NewestNightAsync() is not { } stored || stored < first;
        var counted = kind == "stop" ? stoppable : stands && PickerVersions.ClickCounts(run, first, today, before);
        var night = kind == "stop" ? nextNight : first;
        var said = kind == "stop"
            ? counted ? PickerVersions.StopWords(made, night) : PickerVersions.NotStoppable
            : !stands ? PickerVersions.NoCaseWords
            : counted ? PickerVersions.SwitchWords(made, first)
            : PickerVersions.LateWords(first, PickerVersions.NextMonthlyRun(today));

        await using var connection = Open();
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertPickerPress;
        insert.Parameters.AddWithValue("$index", index);
        insert.Parameters.AddWithValue("$made", made);
        insert.Parameters.AddWithValue("$kind", kind);
        insert.Parameters.AddWithValue("$run", Stamp(run));
        insert.Parameters.AddWithValue("$night", Stamp(night));
        insert.Parameters.AddWithValue("$stands", kind == "stop" ? (counted ? 1 : 0) : stands ? 1 : 0);
        insert.Parameters.AddWithValue("$counted", counted ? 1 : 0);
        insert.Parameters.AddWithValue("$said", said);
        insert.Parameters.AddWithValue("$at", now.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        await insert.ExecuteNonQueryAsync();

        return new RequestWritten(counted, said);
    }
}
