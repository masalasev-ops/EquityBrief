using System.Globalization;
using EquityBrief.Api.Passes;
using EquityBrief.Core.News;
using EquityBrief.Core.Releases;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Api.Reading;

// A press on a news line that marks its story as the wrong one for its stock, or takes that back. A page sends the stock, what tells
// the story from every other and which of the two it is; the story itself is read here from where it is kept, and written beside the
// press as it stood, so the marked stories read the same whatever the stories they came from are read for later.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public sealed partial class ReadApi
{
    const string NewestPressOf = @"
        SELECT wrong, company, title, link, source, published_at, text, kind, direction FROM news_press
        WHERE ticker = $ticker AND story_key = $story ORDER BY id DESC LIMIT 1;";

    // The story as the news a stock's page draws holds it, with its newest label under the question that says whose news it is.
    static readonly string StoryOnAPage = @"
        SELECT a.title, a.link, a.source, a.published_at, a.text, l.kind, l.direction
        FROM news_article a
        LEFT JOIN news_label l ON l.ticker = a.ticker AND l.article_id = a.article_id AND l.instruction_version >= $version AND l.kind IS NOT NULL
        WHERE a.ticker = $ticker AND a.article_id = $story AND " + StoriesRead.Of("a") + @"
        ORDER BY l.labelled_at DESC LIMIT 1;";

    // The stories read before a buy and an industry's, newest first, which are told apart by their link and so are matched here.
    const string StoriesReadForOrders = @"
        SELECT title, link, site, published_at, text_gzip FROM order_story
        WHERE ticker = $ticker AND source = 'news' AND published_at >= $from
        UNION ALL
        SELECT title, link, site, published_at, text_gzip FROM industry_story
        WHERE published_at >= $from
        ORDER BY published_at DESC;";

    // The days back a line can tell of a story: ten trading days before an order's pick, and the days that order waits.
    const int ReachesBack = 45;

    const string CompanyNamed = "SELECT name FROM membership WHERE ticker = $ticker AND name IS NOT NULL ORDER BY joined DESC LIMIT 1;";

    sealed record PressedStory(string Title, string? Link, string Source, string PublishedAt, string Text, string? Kind = null, string? Direction = null);

    // Whether the press was written and what the page says of it. One of a story already marked, or of none this tool keeps for the
    // stock, writes nothing.
    public async Task<RequestWritten> MarkStoryAsync(string ticker, string story, bool wrong)
    {
        await using var connection = Open();

        var (standing, company, kept) = await NewestPressAsync(connection, ticker, story);

        if (standing == wrong || (standing is null && !wrong))
        {
            return new RequestWritten(false, wrong ? "This story is marked as the wrong one already." : "This story is not marked as the wrong one.");
        }

        if ((kept ?? await OnAPageAsync(connection, ticker, story) ?? await ReadForOrdersAsync(connection, ticker, story)) is not { } found)
        {
            return new RequestWritten(false, $"Nothing was marked: this tool keeps no such story for {ticker}.");
        }

        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertNewsPress;
        insert.Parameters.AddWithValue("$ticker", ticker);
        insert.Parameters.AddWithValue("$company", company ?? await CompanyAsync(connection, ticker) ?? ticker);
        insert.Parameters.AddWithValue("$story_key", story);
        insert.Parameters.AddWithValue("$wrong", wrong ? 1 : 0);
        insert.Parameters.AddWithValue("$title", found.Title);
        insert.Parameters.AddWithValue("$link", (object?)found.Link ?? DBNull.Value);
        insert.Parameters.AddWithValue("$source", found.Source);
        insert.Parameters.AddWithValue("$published_at", found.PublishedAt);
        insert.Parameters.AddWithValue("$text", found.Text);
        insert.Parameters.AddWithValue("$kind", (object?)found.Kind ?? DBNull.Value);
        insert.Parameters.AddWithValue("$direction", (object?)found.Direction ?? DBNull.Value);
        insert.Parameters.AddWithValue("$pressed_at", clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        await insert.ExecuteNonQueryAsync();

        return new RequestWritten(true, wrong ? $"Marked. It no longer counts for {ticker}." : $"Taken back. It counts for {ticker} again.");
    }

    static async Task<(bool? Wrong, string? Company, PressedStory? Story)> NewestPressAsync(SqliteConnection connection, string ticker, string story)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NewestPressOf;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$story", story);

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? (reader.GetInt64(0) == 1, reader.GetString(1), new PressedStory(reader.GetString(2), Stated(reader, 3), reader.GetString(4), reader.GetString(5), reader.GetString(6), Stated(reader, 7), Stated(reader, 8)))
            : (null, null, null);
    }

    static async Task<PressedStory?> OnAPageAsync(SqliteConnection connection, string ticker, string story)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = StoryOnAPage;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$story", story);
        command.Parameters.AddWithValue("$version", NewsInstruction.Version);

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new PressedStory(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), Stated(reader, 5), Stated(reader, 6))
            : null;
    }

    async Task<PressedStory?> ReadForOrdersAsync(SqliteConnection connection, string ticker, string story)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = StoriesReadForOrders;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", clock.UtcNow.UtcDateTime.AddDays(-ReachesBack).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var (title, link, published) = (reader.GetString(0), Stated(reader, 1), reader.GetString(3));

            if (StoryKey.Of(link, title, PublishedAt(published)) == story)
            {
                return new PressedStory(title, link, reader.GetString(2), published, reader.IsDBNull(4) ? string.Empty : ResultsReleases.Decompressed((byte[])reader.GetValue(4)));
            }
        }

        return null;
    }

    static async Task<string?> CompanyAsync(SqliteConnection connection, string ticker)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = CompanyNamed;
        command.Parameters.AddWithValue("$ticker", ticker);

        return await command.ExecuteScalarAsync() as string;
    }

    static string? Stated(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
}
