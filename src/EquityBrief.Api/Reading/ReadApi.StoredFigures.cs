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

    const string StoredFailure = $"SELECT picks, losers, in_band, losers_in_band FROM research_failure WHERE run_id = (SELECT run_id FROM run_log WHERE {ResearcherWeeks} ORDER BY rowid DESC LIMIT 1) AND index_code = $one AND family = $two AND population = $three AND reading || '.' || highest = $four;";

    const string StoredReview = "SELECT closed FROM judge_review WHERE index_code = $one AND week = $two;";

    const string StoredIdeas = "SELECT COUNT(*) AS shown FROM (SELECT id FROM idea_box LIMIT $shown);";

    public async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>> StoredFiguresAsync(IReadOnlyCollection<string> rows)
    {
        var held = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>(StringComparer.Ordinal);
        var tests = new Dictionary<string, IReadOnlyList<(string Family, string Figure)>>(StringComparer.Ordinal);

        await using var connection = Open();

        foreach (var row in rows.Distinct(StringComparer.Ordinal))
        {
            var key = row.Split('|', 5);

            if (key[0] == StoredFigures.LongTest && key.Length > 2)
            {
                if (!tests.TryGetValue(key[1], out var read))
                {
                    read =
                    [
                        .. (await RuleTestsAsync(key[1], LongTest.Long)).Years
                            .GroupBy(year => (year.Family, year.Rule))
                            .Select(rule => (rule.Key.Family, StoredFigures.Held(PromotionRule.Long([.. rule.Select(year => (year.Year, year.Units, year.Total, year.ComparedUnits, year.ComparedTotal))]).Running.Figure))),
                    ];
                    tests[key[1]] = read;
                }

                string[] figures = [.. read.Where(one => one.Family == key[2] && one.Figure != StoredFigures.None).Select(one => one.Figure).Distinct(StringComparer.Ordinal)];

                held[row] = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["running"] = figures.Length > 0 ? figures : [StoredFigures.None] };

                continue;
            }

            var asked = key[0] switch
            {
                StoredFigures.Notebook => StoredIdea,
                StoredFigures.Change => StoredChange,
                StoredFigures.LongSearch => StoredLongSearch,
                StoredFigures.PlanPoint => StoredPlanPoint,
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
