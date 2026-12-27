using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Judge;

namespace EquityBrief.Api.Reading;

// The AI judge's weekly reviews of the AI stock picker as their page reads them: every index's review of every week, newest
// week first and each week's indices in the page's order, each with its asks in their places and the picker's rule that
// answered each, none until a Sunday run has.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public sealed partial class ReadApi
{
    const string JudgeReviewRows = @"
        SELECT id, index_code, week, figures, counted, outcome, cause, sentence
        FROM judge_review
        ORDER BY week DESC, CASE index_code WHEN 'GSPC' THEN 0 WHEN 'MID' THEN 1 ELSE 2 END;";

    const string JudgeReviewAskRows = @"
        SELECT a.review_id, a.place, a.kind, a.made, a.words, a.reason, p.words, p.outcome, p.written_at
        FROM judge_review_ask a LEFT JOIN picker_rule p ON p.review_ask_id = a.id
        ORDER BY a.review_id, a.place;";

    // The picker's versions whose rule's test over past years stands on a page.
    const string VersionsTested = "SELECT index_code, made FROM picker_version WHERE tested IS NOT NULL;";

    // A review copied what the test of each of the picker's own rules had promised as it was written, so what it copied of a test
    // left out is left out with it.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public async Task<IReadOnlyList<ReviewStored>> JudgeReviewsAsync()
    {
        var asks = new Dictionary<long, List<ReviewAskStored>>();
        var tested = new HashSet<(string Index, int Made)>();

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = VersionsTested;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                tested.Add((reader.GetString(0), reader.GetInt32(1)));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = JudgeReviewAskRows;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var review = reader.GetInt64(0);

                if (!asks.TryGetValue(review, out var held))
                {
                    asks[review] = held = [];
                }

                held.Add(new ReviewAskStored(
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.IsDBNull(8) ? null : DateThere(reader.GetString(8))));
            }
        }

        var reviews = new List<ReviewStored>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = JudgeReviewRows;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (JsonSerializer.Deserialize<ReviewFigures>(reader.GetString(3)) is not { } figures)
                {
                    continue;
                }

                var index = reader.GetString(1);

                reviews.Add(new ReviewStored(
                    index,
                    DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    OldResults.Now is null
                        ? figures
                        : figures with { Rules = [.. figures.Rules.Select(rule => tested.Contains((index, rule.Made)) ? rule : rule with { Promised = null, PromisedTrades = 0 })] },
                    JsonSerializer.Deserialize<ReviewCounted[]>(reader.GetString(4)) ?? [],
                    reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    asks.TryGetValue(reader.GetInt64(0), out var made) ? made : []));
            }
        }

        return reviews;
    }
}
