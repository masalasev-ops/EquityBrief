using System.Globalization;
using EquityBrief.Core.News;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// Whether the marked stories have been read by a question and a model's file, which is what lets that question say whose news a story
// is: the labels are written and a read before a buy asks it only once they have. And what their newest reading came to.
// see: A change of the news question or its model goes live only after the marked stories are read again
public static class NewsTested
{
    const string TestedUnder = @"
        SELECT COUNT(*) FROM news_test_run
        WHERE question_sha256 = $question AND model_sha256 = $sha256;
    ";

    const string NewestReading = @"
        SELECT read_at, drawn_at_random, marked_wrong, shown_before, shown_now, company_before, company_now, label_before, label_now, left_out, bad_news, bad_missed_before, bad_missed_now, newly_missed, not_answered
        FROM news_test_run ORDER BY id DESC LIMIT 1;
    ";

    public static async Task<bool> UnderAsync(SqliteConnection connection, string question, string modelSha256, CancellationToken cancellation = default)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = TestedUnder;
        command.Parameters.AddWithValue("$question", question);
        command.Parameters.AddWithValue("$sha256", modelSha256);

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture) > 0;
    }

    public static async Task<NewsTestResult?> NewestAsync(SqliteConnection connection, CancellationToken cancellation = default)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NewestReading;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation))
        {
            return null;
        }

        int Of(int column) => reader.GetInt32(column);

        return new NewsTestResult(
            DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
            Of(1), Of(2), Of(3), Of(4), Of(5), Of(6), Of(7), Of(8), Of(9), Of(10), Of(11), Of(12), Of(13), Of(14));
    }
}
