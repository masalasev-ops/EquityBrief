using System.Security.Cryptography;
using System.Text;
using EquityBrief.Core.News;
using EquityBrief.Core.Research;

namespace EquityBrief.Core.OrderNews;

// One story of a stock's own as the store keeps it, and its place among its copies for being asked: nought where the model has
// answered it, one where it was put to the model, two otherwise.
public sealed record KeptStory(string Id, DateTimeOffset At, string Title, string Text, int Place = 2);

// One story with every copy of it: the one the model is asked, and the first of them to come out, whose date and title it reads
// under.
public sealed record StoryCopies(KeptStory Asked, KeptStory First, IReadOnlyList<KeptStory> All);

// What code makes of a stock's stories before the model is asked one: the feed's own tag, whose news the words settle it is by the one
// check every page rests on, the tool's test of a source, and every copy of a story beside the first of them.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public static class OrderStories
{
    public const string NotListed = "the feed does not tag it with the stock's American listing";

    // Why code keeps a story from the model, or none where the model is asked it: not the stock's by the feed's own tag, another
    // company's by its words, and then whatever the tool's test of a source refuses it for. A story whose words settle neither is
    // the model's to tell. Its own day stands at both ends of the test's window, since the days read are the order's and no date
    // refuses a story here.
    // see: A stored source is not automatically an admissible one
    public static string? Dropped(string title, string text, string? url, DateOnly on, string ticker, string? company, MemberNames members, IReadOnlyList<string>? american = null) =>
        american is not null && !american.Contains(ticker, StringComparer.OrdinalIgnoreCase) ? NotListed
        : WhoseNews.Settled(title, text, ticker, company, members) is { Own: false } another ? another.Said
        : Inadmissible(title, text, url, on);

    // What the tool's test of a source refuses a story for, or none where it stands.
    public static string? Inadmissible(string title, string text, string? url, DateOnly on) =>
        Admissibility.Judge(new FetchedDocument(DocumentChannel.NewsFeed, url ?? string.Empty, title, on, text), on, on) is var verdict && verdict == Admissibility.Accepted ? null : verdict;

    // ---- copies -----------------------------------------------------------------

    // The fewest letters a text holds for the same words to make two stories copies, since a line or two may be a page's own.
    const int EnoughLetters = 200;

    // What two copies of one story share: their title's words, or their text's.
    public static (string Title, string? Text) KeyOf(string title, string text)
    {
        var words = NewsDuplicates.Key(text, string.Empty);

        return (NewsDuplicates.Key(title, string.Empty), words.Length < EnoughLetters ? null : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(words))));
    }

    // Whether one story is a copy of another: the same text on any day, or the same title within a day of it.
    public static bool Copies((string Title, string? Text) one, DateOnly on, (string Title, string? Text) other, DateOnly otherOn) =>
        (one.Text is not null && string.Equals(one.Text, other.Text, StringComparison.Ordinal))
        || (one.Title.Length > 1 && string.Equals(one.Title, other.Title, StringComparison.Ordinal) && Math.Abs(on.DayNumber - otherOn.DayNumber) <= 1);

    // A stock's stories with every copy beside the first of them to come out, the oldest first. Each is held against the first
    // alone, so a column whose title stands every day is not one story from its first day on.
    // see: Bad company news stops a buy for 10 trading days from the story's own date
    public static IReadOnlyList<StoryCopies> Together(IEnumerable<KeptStory> stories)
    {
        var groups = new List<(List<KeptStory> All, (string Title, string? Text) Key, DateOnly On)>();

        foreach (var story in stories.OrderBy(story => story.At).ThenBy(story => story.Id, StringComparer.Ordinal))
        {
            var key = KeyOf(story.Title, story.Text);
            var on = OrderNewsDays.DayOf(story.At);
            var of = groups.FindIndex(group => Copies(key, on, group.Key, group.On));

            if (of >= 0)
            {
                groups[of].All.Add(story);
            }
            else
            {
                groups.Add(([story], key, on));
            }
        }

        return [.. groups.Select(group => new StoryCopies(group.All.MinBy(story => story.Place)!, group.All[0], group.All))];
    }
}
