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

    const string NearMissesSince = $"SELECT n.id, n.index_code, n.family, n.words, n.line, n.adjusted, n.bar, n.entered_at FROM {OneCheckShort.Rows} WHERE ({OneCheckShort.Verdict}) = 'near miss' AND n.index_code = $index AND n.family IS NOT NULL AND n.entered_at >= $since;";

    const string PlacedSince = "SELECT index_code, family, line, reason, written_at FROM research_idea WHERE index_code = $index AND written_at >= $since;";

    const string WeeksSince = $"SELECT COUNT(*), COALESCE(SUM(outcome = 'failed'), 0) FROM run_log WHERE {ResearcherWeeks} AND started_at >= $since;";

    // The bar the newest idea tested on the index had to clear, as the tester stored it on the notebook's row.
    const string NewestBar = "SELECT bar FROM notebook WHERE index_code = $index AND line IS NOT NULL AND bar IS NOT NULL ORDER BY id DESC LIMIT 1;";

    // The researcher's weeks since the newest idea the one tester passed on the index, none where it has passed none.
    const string WeeksSincePassed = $"SELECT CASE WHEN (SELECT MAX(entered_at) FROM survivor WHERE index_code = $index) IS NULL THEN NULL ELSE (SELECT COUNT(*) FROM run_log WHERE {ResearcherWeeks} AND started_at > (SELECT MAX(entered_at) FROM survivor WHERE index_code = $index)) END;";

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

        async Task<object?> One(string sql)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = sql;
            command.Parameters.AddWithValue("$index", index);

            return await command.ExecuteScalarAsync() is { } value and not DBNull ? value : null;
        }

        var bar = await One(NewestBar) as double?;
        var sincePass = await One(WeeksSincePassed) is { } count ? Convert.ToInt32(count, CultureInfo.InvariantCulture) : (int?)null;

        return NeverStuck.Of(before.Started, passed, misses, placed, failed, weeks, clock.UtcNow, bar, sincePass);
    }
}
