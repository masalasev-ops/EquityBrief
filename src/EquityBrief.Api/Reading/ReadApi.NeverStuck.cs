using System.Globalization;
using EquityBrief.Core.Loop;

namespace EquityBrief.Api.Reading;

// Never stuck as the Improvement loop page reads it for one index: the monthly run before the newest, every try of a month one
// run, or the newest where only one has run; the ideas the one tester passed on the index since; the index's near misses read
// since with the ideas the researcher placed after them; and the researcher's weeks since, those failed counted apart.
// see: A month with no idea passed names its nearest misses and what the researcher tried next, and a failed week is counted and never stops the next
public sealed partial class ReadApi
{
    const string MonthlyRunRows = "SELECT run_id, MIN(started_at), MAX(stage = $report AND outcome = 'ok'), MAX(CASE WHEN stage = $report AND outcome = 'ok' THEN started_at END) FROM run_log WHERE stage LIKE 'loop-month-%' GROUP BY run_id;";

    const string PassedSince = "SELECT COUNT(*) FROM survivor WHERE index_code = $index AND entered_at >= $since;";

    const string NearMissesSince = "SELECT id, index_code, family, words, line, adjusted, bar, entered_at FROM notebook WHERE verdict = 'near miss' AND index_code = $index AND family IS NOT NULL AND entered_at >= $since;";

    const string PlacedSince = "SELECT index_code, family, line, reason, written_at FROM research_idea WHERE index_code = $index AND written_at >= $since;";

    const string WeeksSince = $"SELECT COUNT(*), COALESCE(SUM(outcome = 'failed'), 0) FROM run_log WHERE {ResearcherWeeks} AND started_at >= $since;";

    static DateTimeOffset StampOf(string stamp) => DateTimeOffset.Parse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    // Every month's monthly run, newest first: the day its first try started and the day its report was written, every try of
    // the month read as one run.
    // see: The Improvement loop page says which monthly run it shows and whether the newest has finished
    public async Task<IReadOnlyList<MonthlyRunState>> MonthlyRunsAsync()
    {
        await using var connection = Open();
        var tries = new List<(string Month, DateTimeOffset Started, DateTimeOffset? Reported)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = MonthlyRunRows;
            command.Parameters.AddWithValue("$report", MonthlyRunState.ReportStage);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (MonthlyRunState.MonthOf(reader.GetString(0)) is { } month)
                {
                    tries.Add((month, StampOf(reader.GetString(1)), reader.IsDBNull(3) ? null : StampOf(reader.GetString(3))));
                }
            }
        }

        return
        [
            .. tries
                .GroupBy(one => one.Month, StringComparer.Ordinal)
                .Select(month => new MonthlyRunState(
                    month.Key,
                    DateOnly.FromDateTime(month.Min(one => one.Started).UtcDateTime),
                    month.Where(one => one.Reported is not null).Select(one => (DateOnly?)DateOnly.FromDateTime(one.Reported!.Value.UtcDateTime)).Min()))
                .OrderByDescending(one => one.Month, StringComparer.Ordinal),
        ];
    }

    public async Task<StuckView> NeverStuckAsync(string index)
    {
        var runs = await MonthlyRunsAsync();

        if (runs.Count == 0)
        {
            return NeverStuck.Of(null, 0, [], [], 0, 0, clock.UtcNow);
        }

        var before = runs.Count > 1 ? runs[1] : runs[0];
        var since = before.Started.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var misses = new List<NearMissRow>();
        var placed = new List<PlacedIdea>();
        int passed;
        int weeks;
        int failed;

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PassedSince;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$since", since);
            passed = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NearMissesSince;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$since", since);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                misses.Add(new NearMissRow(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetDouble(5),
                    reader.IsDBNull(6) ? 0 : reader.GetDouble(6),
                    StampOf(reader.GetString(7))));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PlacedSince;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$since", since);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                placed.Add(new PlacedIdea(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), StampOf(reader.GetString(4))));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = WeeksSince;
            command.Parameters.AddWithValue("$since", since);

            await using var reader = await command.ExecuteReaderAsync();

            await reader.ReadAsync();
            (weeks, failed) = (reader.GetInt32(0), reader.GetInt32(1));
        }

        return NeverStuck.Of(before.Started, passed, misses, placed, failed, weeks, clock.UtcNow);
    }
}
