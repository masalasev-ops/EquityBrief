using EquityBrief.Core.Components;
using EquityBrief.Core.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The asks the AI judge's newest review of an index made before the day that no rule of the picker's names as answering, in
// their places, each with the line of the version it replaces or changes, as the picker's Sunday step reads them. The reads
// are declared here, beside the judge's own tables, and the step declares them by spreading these.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public static class JudgeReviewAsks
{
    public static IReadOnlyList<StoreTouch> Reads { get; } =
    [
        new StoreTouch(Store.PickerVersion, Touch.Read),
        new StoreTouch(Store.JudgeReview, Touch.Read),
        new StoreTouch(Store.JudgeReviewAsk, Touch.Read),
    ];

    const string Unanswered = @"
        SELECT a.id, a.kind, a.words, a.reason, (SELECT v.rule_line FROM picker_version v WHERE v.index_code = a.index_code AND v.made = a.made)
        FROM judge_review_ask a
        WHERE a.review_id = (SELECT r.id FROM judge_review r WHERE r.index_code = $index AND r.week < $day ORDER BY r.week DESC LIMIT 1)
          AND NOT EXISTS (SELECT 1 FROM picker_rule p WHERE p.review_ask_id = a.id)
        ORDER BY a.place;";

    public static async Task<IReadOnlyList<PickerReviewAsk>> ReadAsync(SqliteConnection connection, string index, DateTimeOffset at, CancellationToken cancellation = default)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = Unanswered;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$day", JudgeReviewDesk.WeekOf(at));

        var asks = new List<PickerReviewAsk>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            asks.Add(new PickerReviewAsk(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
        }

        return asks;
    }
}
