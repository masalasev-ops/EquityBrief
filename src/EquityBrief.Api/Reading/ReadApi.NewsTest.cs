using System.Globalization;
using EquityBrief.Core.OrderNews;
using EquityBrief.Data;
using EquityBrief.Web.Marks;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Api.Reading;

// The newest reading of the marked stories, and every story the operator marked and has not taken back with what that changed, for the
// row of the news lines' test on Run.
// see: A change of the news question or its model goes live only after the marked stories are read again
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public sealed partial class ReadApi
{
    const string StoriesMarked = @"
        SELECT ticker, story_key, title, link, direction, pressed_at FROM news_press
        WHERE wrong = 1 AND id IN (SELECT MAX(id) FROM news_press GROUP BY ticker, story_key)
        ORDER BY id DESC;";

    const string AnswersAround = @"
        SELECT index_code, who, listed, session_date, read_at, detail,
               session_date < (SELECT MAX(session_date) FROM order_news WHERE slot = $slot) OR (stops = 1 AND price IS NULL AND last_day <= session_date)
        FROM order_news
        WHERE session_date BETWEEN $from AND $to AND slot = $slot AND ticker = $ticker
        ORDER BY rowid;";

    // Nothing over a store behind this checkout, which holds neither.
    public async Task<NewsTestView?> NewsTestAsync()
    {
        if (await SchemaBehindAsync() is not null)
        {
            return null;
        }

        await using var connection = Open();

        var marked = new List<(string Ticker, string? Direction, MarkedStory Story)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = StoriesMarked;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                marked.Add((reader.GetString(0), Stated(reader, 4), new MarkedStory(reader.GetString(1), reader.GetString(2), Stated(reader, 3), PublishedAt(reader.GetString(5)))));
            }
        }

        var rows = new List<MarkedStoryRow>();

        foreach (var (ticker, direction, story) in marked)
        {
            rows.Add(new MarkedStoryRow(ticker, story.Key, story.Title, story.Link, story.At, MarkedChange.Of(story, direction, await AnswersAroundAsync(connection, ticker, OrderNewsDays.DayOf(story.At)))));
        }

        return new NewsTestView(await NewsTested.NewestAsync(connection), rows);
    }

    static async Task<IReadOnlyList<OrderAnswer>> AnswersAroundAsync(SqliteConnection connection, string ticker, DateOnly day)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = AnswersAround;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$slot", OrderNewsDays.MorningSlot);
        command.Parameters.AddWithValue("$from", Stamp(day.AddDays(-MarkedChange.DaysBefore)));
        command.Parameters.AddWithValue("$to", Stamp(day.AddDays(MarkedChange.DaysAfter)));

        var answers = new List<OrderAnswer>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            answers.Add(new OrderAnswer(
                reader.GetString(0),
                reader.GetString(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                PublishedAt(reader.GetString(4)),
                OrderMorning.FromJson(reader.GetString(5)),
                reader.GetInt64(6) == 1));
        }

        return answers;
    }
}
