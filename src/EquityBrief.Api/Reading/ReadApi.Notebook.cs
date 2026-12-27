using EquityBrief.Core.Loop;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// The notebook as the Improvement loop page reads it for one index: a page of its ideas in the order asked, the operator's own
// that name no index yet among them, each with its source, its words and grammar line, its figures, its verdict and why; the
// count of every verdict on the index, those that name no index counted apart, the passes by their source, and how many the
// words, the verdict, the strategy and the source asked for leave.
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
// see: A near miss is exactly one check short, read off the stored checks and worded alike on every page
public sealed partial class ReadApi
{
    const string NotebookRead = $@"
        WITH read AS MATERIALIZED (
            SELECT n.id, COALESCE(n.tested_on, substr(n.entered_at, 1, 10)) AS day, COALESCE(n.tested_on, n.entered_at) AS shown, n.source, n.index_code, n.words, n.line,
                   n.early_edge, n.late_edge, n.why, n.family, n.adjusted, n.bar, n.run_id, n.source_key, {OneCheckShort.Verdict} AS verdict
            FROM {OneCheckShort.Rows}
            WHERE n.index_code IS NULL OR n.index_code = $index)";

    const string NotebookAsked = @"
        WHERE ($verdict IS NULL OR (verdict = $verdict AND why <> $nothing))
          AND ($strategy IS NULL OR family = $strategy)
          AND ($source IS NULL OR source = $source)
          AND ($words IS NULL OR instr(lower(words || ' ' || COALESCE(line, '') || ' ' || why), $words) > 0)";

    // Each verdict's count by source, a search that tested no change counted apart from the ideas.
    // see: A repeated explanation is said once and a grouped row opens to every row it holds
    const string NotebookCounts = NotebookRead + " SELECT verdict, source, index_code IS NULL, why = $nothing, COUNT(*) FROM read GROUP BY verdict, source, index_code IS NULL, why = $nothing;";

    const string NotebookMatched = NotebookRead + " SELECT COUNT(*) FROM read" + NotebookAsked + ";";

    static string NotebookRows(string sort) => NotebookRead + " SELECT shown, source, index_code, words, line, early_edge, late_edge, verdict, why, family, adjusted, bar, id, run_id, source_key FROM read" + NotebookAsked + " ORDER BY " + sort switch
    {
        NotebookAsk.ByEarly => "early_edge IS NULL, early_edge DESC, id DESC",
        NotebookAsk.ByLate => "late_edge IS NULL, late_edge DESC, id DESC",
        NotebookAsk.ByOdds => "adjusted IS NULL, adjusted, id DESC",
        _ => "day DESC, id DESC",
    } + " LIMIT $shown OFFSET $skipped;";

    public async Task<NotebookView> NotebookAsync(string index, int page = 1, NotebookAsk? ask = null)
    {
        var asked = ask ?? NotebookAsk.Everything;
        var rows = new List<NotebookRow>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var passed = new Dictionary<string, int>(StringComparer.Ordinal);
        var unindexed = 0;

        await using var connection = Open();

        Microsoft.Data.Sqlite.SqliteCommand Command(string sql, bool narrowed)
        {
            var command = connection.CreateCommand();

            command.CommandText = sql;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$nothing", IdeaTester.ChoseNothing);

            if (narrowed)
            {
                command.Parameters.AddWithValue("$verdict", (object?)asked.Verdict ?? DBNull.Value);
                command.Parameters.AddWithValue("$strategy", (object?)asked.Strategy ?? DBNull.Value);
                command.Parameters.AddWithValue("$source", (object?)asked.Source ?? DBNull.Value);
                command.Parameters.AddWithValue("$words", (object?)asked.Words?.ToLowerInvariant() ?? DBNull.Value);
            }

            return command;
        }

        var nothing = 0;

        await using (var command = Command(NotebookCounts, narrowed: false))
        {
            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var (verdict, source, none, chose, count) = (reader.GetString(0), reader.GetString(1), reader.GetInt32(2) == 1, reader.GetInt32(3) == 0, reader.GetInt32(4));

                if (!chose)
                {
                    nothing += count;

                    continue;
                }

                unindexed += none ? count : 0;
                counts[verdict] = counts.GetValueOrDefault(verdict) + count;

                if (verdict == IdeaTester.Passed && !none)
                {
                    passed[source] = passed.GetValueOrDefault(source) + count;
                }
            }
        }

        int matched;

        await using (var command = Command(NotebookMatched, narrowed: true))
        {
            matched = Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
        }

        var pages = Math.Max(1, (matched + SinglePageApp.NotebookPage - 1) / SinglePageApp.NotebookPage);
        var at = Math.Clamp(page, 1, pages);

        await using (var command = Command(NotebookRows(asked.Sort), narrowed: true))
        {
            command.Parameters.AddWithValue("$shown", SinglePageApp.NotebookPage);
            command.Parameters.AddWithValue("$skipped", (at - 1) * SinglePageApp.NotebookPage);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rows.Add(new NotebookRow(
                    DayThere(reader.GetString(0)),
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
                    Adjusted = reader.IsDBNull(10) ? null : reader.GetDouble(10),
                    Bar = reader.IsDBNull(11) ? null : reader.GetDouble(11),
                    Id = reader.GetInt64(12),
                    Ran = OldResults.RunOf(reader.GetString(13), reader.IsDBNull(14) ? null : reader.GetString(14)),
                });
            }
        }

        return new NotebookView(rows, counts) { Page = at, Unindexed = unindexed, PassedBySource = passed, Ask = asked, Matched = matched, Nothing = nothing };
    }

    // How many ideas the notebook holds on an index, the operator's own that name no index yet among them, beside its page's tab; a
    // search that tested no change is no idea.
    public async Task<int> NotebookCountAsync(string index)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT COUNT(*) FROM notebook WHERE (index_code IS NULL OR index_code = $index) AND why <> $nothing;";
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$nothing", IdeaTester.ChoseNothing);

        return Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }
}
