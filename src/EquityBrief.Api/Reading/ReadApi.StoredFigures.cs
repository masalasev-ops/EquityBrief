using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Api.Reading;

// The stored rows the Improvement loop's pages name beside their figures, read again for the sweep: each column asked of a
// row as the store holds it now, or the values it may hold where several stored tests measured the one rule.
// see: No page of the Improvement loop works out a figure beyond counting stored rows
public sealed partial class ReadApi
{
    const string StoredIdea = "SELECT early_edge, late_edge, adjusted FROM notebook WHERE id = $one;";

    const string StoredChange = "SELECT adjusted, trimmed FROM loop_proposal WHERE run_id = $one AND index_code = $two AND family = $three AND proposal = $four;";

    const string StoredLongSearch = "SELECT adjusted, fund_edge, current_fund_edge, units FROM long_search WHERE index_code = $one AND family = $two ORDER BY rowid DESC LIMIT 1;";

    const string StoredPlanPoint = "SELECT edge_per_pick, traded_edge_per_pick, later_edge_per_pick, traded_later_edge_per_pick FROM plan_point WHERE index_code = $one AND family = $two ORDER BY rowid DESC LIMIT 1;";

    // The rule's own take-profit level of a half of its long test, as the newest sums run that walked it stored it.
    const string StoredTakeProfitDay = "SELECT day_edge, close_edge FROM take_profit_day WHERE run_id = (" + EquityBrief.Data.PaperReads.NewestTakeProfitRun + ") AND index_code = $one AND family = $two AND half = $three AND level = 0;";

    // One way of selling at a stop in a half of a rule's long test, as the newest sums run that walked it stored it.
    const string StoredStopDay = "SELECT edge FROM stop_day WHERE run_id = (" + EquityBrief.Data.PaperReads.NewestStopRun + ") AND index_code = $one AND family = $two AND half = $three AND setting = CAST($four AS INTEGER);";

    const string StoredFailure = $"SELECT picks, losers, in_band, losers_in_band FROM research_failure WHERE run_id = (SELECT run_id FROM run_log WHERE {ResearcherWeeks} ORDER BY rowid DESC LIMIT 1) AND index_code = $one AND family = $two AND population = $three AND reading || '.' || highest = $four;";

    const string StoredReview = "SELECT closed FROM judge_review WHERE index_code = $one AND week = $two;";

    const string StoredIdeas = "SELECT COUNT(*) AS shown FROM (SELECT id FROM idea_box LIMIT $shown);";

    const string StoredRunChanges = "SELECT family, proposal, words IS NOT NULL, passed FROM loop_proposal WHERE run_id = $run AND index_code = $index;";

    const string StoredRun = "SELECT 1 FROM loop_run WHERE run_id = $run AND index_code = $index;";

    // A run's changes as its stored rows count them, for one strategy or for every one the loop's pages draw; none where the store
    // holds no such run.
    static async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> RunChangesAsync(SqliteConnection connection, string run, string index, string family)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = StoredRun;
        command.Parameters.AddWithValue("$run", run);
        command.Parameters.AddWithValue("$index", index);

        if (await command.ExecuteScalarAsync() is null)
        {
            return null;
        }

        command.CommandText = StoredRunChanges;

        var rows = new List<(string Proposal, bool Tested, bool Passed)>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var own = reader.GetString(0);

            if (family == StoredFigures.WholeRun ? LoopDecisions.LoopFamilies.Contains(own, StringComparer.Ordinal) : own == family)
            {
                rows.Add((reader.GetString(1), reader.GetBoolean(2), reader.GetBoolean(3)));
            }
        }

        return new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["tested"] = [StoredFigures.Held(rows.Count(row => row.Tested))],
            ["passed"] = [StoredFigures.Held(rows.Count(row => row.Tested && row.Passed))],
            ["searches"] = [StoredFigures.Held(rows.Count(row => !row.Tested))],
            ["found_nothing"] = [StoredFigures.Names(rows.Where(row => !row.Tested).Select(row => row.Proposal))],
        };
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>> StoredFiguresAsync(IReadOnlyCollection<string> rows)
    {
        var held = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>(StringComparer.Ordinal);
        var tests = new Dictionary<string, IReadOnlyDictionary<string, PromotionLong>>(StringComparer.Ordinal);

        await using var connection = Open();

        foreach (var row in rows.Distinct(StringComparer.Ordinal))
        {
            var key = row.Split('|', 5);

            if (key[0] == StoredFigures.LongTest && key.Length > 2)
            {
                if (!tests.TryGetValue(key[1], out var read))
                {
                    var (rules, years) = await RuleTestsAsync(key[1], LongTest.Long);

                    tests[key[1]] = read = PromotionRule.RunningLong(rules, years);
                }

                held[row] = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["running"] = [StoredFigures.Held(read.GetValueOrDefault(key[2])?.Figure)] };

                continue;
            }

            if (key[0] == StoredFigures.RunChanges && key.Length > 3)
            {
                if (await RunChangesAsync(connection, key[1], key[2], key[3]) is { } counted)
                {
                    held[row] = counted;
                }

                continue;
            }

            var asked = key[0] switch
            {
                StoredFigures.Notebook => StoredIdea,
                StoredFigures.Change => StoredChange,
                StoredFigures.LongSearch => StoredLongSearch,
                StoredFigures.PlanPoint => StoredPlanPoint,
                StoredFigures.TakeProfitDay => StoredTakeProfitDay,
                StoredFigures.StopDay => StoredStopDay,
                StoredFigures.Failure => StoredFailure,
                StoredFigures.Review => StoredReview,
                StoredFigures.Ideas => StoredIdeas,
                _ => null,
            };

            if (asked is null)
            {
                continue;
            }

            await using var command = connection.CreateCommand();

            command.CommandText = asked;
            command.Parameters.AddWithValue("$shown", IdeasShown);

            foreach (var (name, at) in new[] { "$one", "$two", "$three", "$four" }.Select((name, at) => (name, at + 1)))
            {
                command.Parameters.AddWithValue(name, at < key.Length ? key[at] : (object)DBNull.Value);
            }

            await using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                held[row] = Enumerable.Range(0, reader.FieldCount).ToDictionary(
                    reader.GetName,
                    at => (IReadOnlyList<string>)[reader.IsDBNull(at) ? StoredFigures.None : StoredFigures.Held(reader.GetDouble(at))],
                    StringComparer.Ordinal);
            }
        }

        return held;
    }
}
