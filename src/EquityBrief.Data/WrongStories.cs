using System.Globalization;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// The stories the operator marked as the wrong one for a stock and has not taken back, each by its stock and its key. Every page, the
// AI stock picker's sheet and every read before a buy leave them out by this one list.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public sealed class WrongStories(IReadOnlyDictionary<(string Ticker, string Story), MarkedStory> marked)
{
    const string NewestPresses = @"
        SELECT ticker, story_key, title, link, pressed_at FROM news_press
        WHERE wrong = 1 AND id IN (SELECT MAX(id) FROM news_press GROUP BY ticker, story_key)
        ORDER BY id;
    ";

    public static WrongStories None { get; } = new(new Dictionary<(string, string), MarkedStory>());

    // When a story was marked, none for one that was not or was taken back.
    public DateTimeOffset? At(string ticker, string key) => marked.TryGetValue((ticker, key), out var story) ? story.At : null;

    public DateTimeOffset? At(string ticker, string? link, string title, DateTimeOffset published) => marked.Count > 0 ? At(ticker, StoryKey.Of(link, title, published)) : null;

    public bool Holds(string ticker, string key) => At(ticker, key) is not null;

    public bool Holds(string ticker, string? link, string title, DateTimeOffset published) => At(ticker, link, title, published) is not null;

    // A stock's marked stories, the one marked first at the head.
    public IReadOnlyList<MarkedStory> Of(string ticker) => marked.Count == 0 ? [] : [.. marked.Where(one => one.Key.Ticker == ticker).Select(one => one.Value).OrderBy(story => story.At)];

    public static async Task<WrongStories> ReadAsync(SqliteConnection connection, CancellationToken cancellation = default)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NewestPresses;

        var marked = new Dictionary<(string, string), MarkedStory>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var (ticker, key) = (reader.GetString(0), reader.GetString(1));

            marked[(ticker, key)] = new MarkedStory(
                key,
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));
        }

        return new WrongStories(marked);
    }
}
