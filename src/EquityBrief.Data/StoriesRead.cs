using System.Globalization;
using EquityBrief.Core.News;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// The stored stories anything that reads news may read, and what all of them come to. Every story and label is kept for good, and
// a page, the labeller, the AI stock picker's facts and every count read the newest 31 days of them alone, so an older one changes
// nothing any of them says.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
public static class StoriesRead
{
    // The first session read, counted back from the newest night any story was stored on, as a value inside a statement.
    public static readonly string From = FormattableString.Invariant($"(SELECT date(MAX(session_date), '-{NewsReach.Days} day') FROM news_article)");

    // The condition every statement over the stories carries, for the name the statement gives their table. Its last term is always
    // true and lets a statement reading one stock's stories take the index by stock and session, so it reads no older story to pass
    // it over. The labeller and the picker's facts carry it beside the pages: neither is a rule's or the night's read, and each puts
    // its rows in an order of its own.
    // see: The pages' slowest reads after the night come off five more indexes that no rule or night reads
    public static string Of(string alias) => $"{alias}.session_date >= {From} AND {alias}.article_id <> ''";

    // The condition of the one reader that goes back past those days: the news study's read of a stock's stories from a day up to the
    // open of a buy of its own, however old they are. Nothing it reads is drawn on a page or picks a stock.
    // see: The news study reads a trade's news up to the open of the day it was bought, and its industry's through the largest other company of it
    public static string Before(string alias) => $"{alias}.published_at >= $from AND {alias}.published_at < $before";

    // The first night any story was stored on.
    public const string FirstNight = "SELECT MIN(session_date) FROM news_article;";

    const string Stories = @"
        SELECT COUNT(*), MIN(session_date), MAX(session_date), COUNT(CASE WHEN session_date > $after THEN 1 END)
        FROM news_article;";

    const string StoryBytes = @"
        SELECT COALESCE(SUM(LENGTH(CAST(ticker AS BLOB)) + LENGTH(CAST(article_id AS BLOB)) + LENGTH(CAST(link AS BLOB)) + LENGTH(CAST(title AS BLOB))
            + LENGTH(CAST(source AS BLOB)) + LENGTH(CAST(published_at AS BLOB)) + LENGTH(CAST(text AS BLOB)) + LENGTH(CAST(length AS BLOB))
            + LENGTH(CAST(admissibility AS BLOB)) + LENGTH(CAST(session_date AS BLOB))), 0)
        FROM news_article WHERE session_date > $after;";

    const string Labels = @"
        SELECT COUNT(*), COALESCE(SUM(LENGTH(CAST(ticker AS BLOB)) + LENGTH(CAST(article_id AS BLOB)) + LENGTH(CAST(profile AS BLOB))
            + LENGTH(CAST(instruction_version AS BLOB)) + LENGTH(CAST(model AS BLOB)) + LENGTH(CAST(outcome AS BLOB)) + COALESCE(LENGTH(CAST(cause AS BLOB)), 0)
            + COALESCE(LENGTH(CAST(kind AS BLOB)), 0) + COALESCE(LENGTH(CAST(direction AS BLOB)), 0) + COALESCE(LENGTH(CAST(reason AS BLOB)), 0)
            + LENGTH(CAST(labelled_at AS BLOB)) + LENGTH(CAST(run_id AS BLOB))), 0)
        FROM news_label;";

    const string Stated = "SELECT detail FROM run_log WHERE stage = $stage AND detail IS NOT NULL ORDER BY rowid DESC LIMIT 30;";

    // The newest size a night stated on its row, or none where no night has stated one.
    public static async Task<NewsSize?> StatedAsync(SqliteConnection connection, string stage, CancellationToken cancellation = default)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = Stated;
        command.Parameters.AddWithValue("$stage", stage);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (NewsSize.Read(reader.GetString(0)) is { } size)
            {
                return size;
            }
        }

        return null;
    }

    // What every stored story and label comes to now, or none where no story is stored. Handed the size an earlier night stated, it
    // reads the stories stored since alone and adds them, since a story never changes and none is removed; where the count then
    // differs from what is stored, as after stories were filled in by hand for an earlier day, every story is read again.
    public static async Task<NewsSize?> MeasuredAsync(SqliteConnection connection, NewsSize? before = null, CancellationToken cancellation = default)
    {
        static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        static DateOnly DayOf(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        int stories;
        DateOnly from;
        DateOnly through;
        bool adds;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = Stories;
            command.Parameters.AddWithValue("$after", before is null ? string.Empty : Day(before.Through));

            await using var reader = await command.ExecuteReaderAsync(cancellation);
            await reader.ReadAsync(cancellation);

            stories = reader.GetInt32(0);

            if (stories == 0)
            {
                return null;
            }

            (from, through) = (DayOf(reader.GetString(1)), DayOf(reader.GetString(2)));
            adds = before is not null && before.Stories + reader.GetInt32(3) == stories;
        }

        long bytes;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = StoryBytes;
            command.Parameters.AddWithValue("$after", adds ? Day(before!.Through) : string.Empty);

            bytes = (adds ? before!.StoryBytes : 0) + Convert.ToInt64(await command.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture);
        }

        await using var labelled = connection.CreateCommand();

        labelled.CommandText = Labels;

        await using var labels = await labelled.ExecuteReaderAsync(cancellation);
        await labels.ReadAsync(cancellation);

        return new NewsSize(from, through, stories, bytes, labels.GetInt32(0), labels.GetInt64(1));
    }
}
