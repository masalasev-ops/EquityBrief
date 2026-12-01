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

    public async Task<IReadOnlyList<ReviewStored>> JudgeReviewsAsync()
    {
        var asks = new Dictionary<long, List<ReviewAskStored>>();

        await using var connection = Open();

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
                    reader.IsDBNull(8) ? null : DateOnly.ParseExact(reader.GetString(8)[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture)));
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

                reviews.Add(new ReviewStored(
                    reader.GetString(1),
                    DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    figures,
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
