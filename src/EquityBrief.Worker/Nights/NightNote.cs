using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Nights;

// A line the operator asked to stand under a night on the Run page, written as one row on the run log under a run of
// its own, its session and its words in the row's detail.
// see: A line the operator asks for under a night is one row on the run log, drawn beneath that night's headline on the Run page
public static class NightNote
{
    public const string Stage = "night-note";
    // Not the night's own prefix, so no reader of a night's runs takes the row for one of its tries.
    public const string RunPrefix = "note-";

    // Refused where the session is not one a night of the store ran for, or the words are empty; otherwise the row written.
    public static async Task<int> WriteAsync(string databaseFile, IClock clock, DateOnly session, string words, TextWriter output)
    {
        words = words.Trim();

        if (words.Length == 0)
        {
            output.WriteLine("night-note: no words given, so nothing was written.");

            return 1;
        }

        if (!(await NightResume.SessionsAsync(databaseFile, clock)).Contains(session))
        {
            output.WriteLine(FormattableString.Invariant($"night-note: the run log holds no night of {session:yyyy-MM-dd}, so nothing was written."));

            return 1;
        }

        var at = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = @"
            INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
            VALUES ($run, $stage, $at, $at, 'ok', 1, 0, 0, '0', $detail);";
        command.Parameters.AddWithValue("$run", RunPrefix + at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss.fffffff'Z'", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$stage", Stage);
        command.Parameters.AddWithValue("$at", at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$detail", JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["session"] = session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["note"] = words,
        }));

        await command.ExecuteNonQueryAsync();

        output.WriteLine(FormattableString.Invariant($"night-note: the line stands under the night of {session:yyyy-MM-dd} on the Run page: {words}"));

        return 0;
    }
}
