using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// The notebook as the Improvement loop page reads it for one index: a page of its ideas newest first, the operator's own that
// name no index yet among them, each with its source, its words and grammar line, its figures, its verdict and why; the count
// of every verdict on the index, those that name no index counted apart, and the passes by their source.
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
// see: The notebook opens folded under its counts, its rows paged twenty at a time
public sealed partial class ReadApi
{
    const string NotebookRows = @"
        SELECT COALESCE(tested_on, substr(entered_at, 1, 10)), source, index_code, words, line, early_edge, late_edge, verdict, why, family
        FROM notebook WHERE index_code IS NULL OR index_code = $index
        ORDER BY COALESCE(tested_on, substr(entered_at, 1, 10)) DESC, id DESC LIMIT $shown OFFSET $skipped;";

    const string NotebookCounts = "SELECT verdict, index_code IS NULL, COUNT(*) FROM notebook WHERE index_code IS NULL OR index_code = $index GROUP BY verdict, index_code IS NULL;";

    const string NotebookPassedBySource = "SELECT source, COUNT(*) FROM notebook WHERE index_code = $index AND verdict = 'passed' GROUP BY source;";

    public async Task<NotebookView> NotebookAsync(string index, int page = 1)
    {
        var rows = new List<NotebookRow>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var passed = new Dictionary<string, int>(StringComparer.Ordinal);
        var unindexed = 0;

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NotebookCounts;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (reader.GetInt32(1) == 1)
                {
                    unindexed += reader.GetInt32(2);
                }

                counts[reader.GetString(0)] = counts.GetValueOrDefault(reader.GetString(0)) + reader.GetInt32(2);
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NotebookPassedBySource;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                passed[reader.GetString(0)] = reader.GetInt32(1);
            }
        }

        var total = counts.Values.Sum();
        var pages = Math.Max(1, (total + SinglePageApp.NotebookPage - 1) / SinglePageApp.NotebookPage);
        var at = Math.Clamp(page, 1, pages);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NotebookRows;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$shown", SinglePageApp.NotebookPage);
            command.Parameters.AddWithValue("$skipped", (at - 1) * SinglePageApp.NotebookPage);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rows.Add(new NotebookRow(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2),
                    reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetDouble(5),
                    reader.IsDBNull(6) ? null : reader.GetDouble(6),
                    reader.GetString(7),
                    reader.GetString(8))
                {
                    Family = reader.IsDBNull(9) ? null : reader.GetString(9),
                });
            }
        }

        return new NotebookView(rows, counts) { Page = at, Unindexed = unindexed, PassedBySource = passed };
    }
}
