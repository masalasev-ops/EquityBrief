using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.News;
using EquityBrief.Core.Research;

namespace EquityBrief.Core.OrderNews;

// One story of a stock's own as the store keeps it, and its place among its copies for being asked: nought where the model has
// answered it, one where it was put to the model, two otherwise.
public sealed record KeptStory(string Id, DateTimeOffset At, string Title, string Text, int Place = 2);

// One story with every copy of it: the one the model is asked, and the first of them to come out, whose date and title it reads
// under.
public sealed record StoryCopies(KeptStory Asked, KeptStory First, IReadOnlyList<KeptStory> All);

// Whose story one is, held closer than the pages hold it since a story here can stop a buy: a ticker or a name can be another
// company's, as Australia's APA Group beside the American APA. A story passes where its title or opening gives the stock's
// American listing or its company's full name; it is another company's where either stands beside another exchange's mark or a
// company word that is not its own; and otherwise it passes on the name or the ticker written as one.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public static class OrderStories
{
    public const string NotNamed = "its title and opening do not name the company";

    public const string AnotherCompany = "it names another company of the same name or ticker";

    public const string NotListed = "the feed does not tag it with the stock's American listing";

    // Why a story is not the stock's own, or none where it is.
    public static string? Refused(string title, string text, string ticker, string? company, IReadOnlyList<string>? american = null)
    {
        if (american is not null && !american.Contains(ticker, StringComparer.OrdinalIgnoreCase))
        {
            return NotListed;
        }

        var story = (title + " " + (text.Length > StoryMatch.Opening ? text[..StoryMatch.Opening] : text)).Replace('’', '\'').Replace("&amp;", "&", StringComparison.Ordinal);
        var symbol = Regex.Escape(ticker);

        if (Regex.IsMatch(story, $@"(?:\b(?:{American})\s*:\s*|\$){symbol}(?![A-Za-z0-9])|(?<![A-Za-z0-9]){symbol}\.US(?![A-Za-z0-9])") || FullName(story, company))
        {
            return null;
        }

        var names = StoryMatch.NamesOf(ticker, company);

        if (Regex.IsMatch(story, $@"\b(?!(?:{American}|TICKER|SYMBOL)\b)[A-Z]{{2,10}}\s*:\s*{symbol}(?![A-Za-z0-9])|(?<![A-Za-z0-9]){symbol}\.(?!(?:US|N|O|OQ|K|A|B|C)\b)[A-Z]{{1,3}}\b")
            || names.Any(name => Named(story, name).Any(at => Follows(story, at) is { } word && Forms(word) is { } form && !OwnForms(company).Contains(form))))
        {
            return AnotherCompany;
        }

        return names.Any(name => Named(story, name).Any())
            || story.Contains("(" + ticker + ")", StringComparison.Ordinal)
            || (ticker.Length >= 3 && Regex.Matches(story, $@"(?<![A-Za-z0-9:.]){symbol}(?![A-Za-z0-9]|\.[A-Za-z])").Any(at => !AmongCapitals(story, at)))
                ? null
                : NotNamed;
    }

    const string American = "NYSE|NASDAQ|Nasdaq|NasdaqGS|NasdaqGM|NYSE American|NYSEAMERICAN|NYSEARCA|NYSEMKT|AMEX|ARCA|BATS|IEX|Cboe|CBOE";

    // A name wherever the story writes it as a name: whole, and opening on a capital or a figure or written exactly as filed, so
    // the word "block" is never Block.
    static IEnumerable<Match> Named(string story, string name) =>
        Regex.Matches(story, $@"(?<![A-Za-z0-9]){Regex.Escape(name)}(?![A-Za-z0-9])", RegexOptions.IgnoreCase)
            .Where(at => !char.IsLower(at.Value[0]) || string.Equals(at.Value, name, StringComparison.Ordinal));

    // The capitalised word straight after a name, none where a stop or anything but a space or a comma stands between.
    static string? Follows(string story, Match name) =>
        Regex.Match(story[(name.Index + name.Length)..], @"^,?\s+(?<word>\p{Lu}[\p{L}]*)") is { Success: true } next ? next.Groups["word"].Value : null;

    // Whether a ticker stands among words in capitals, as in a headline shouted, where it may be a word like any other.
    static bool AmongCapitals(string story, Match at) =>
        Regex.IsMatch(story[..at.Index], @"(?<![A-Za-z])[A-Z]{2,}\s+$") || Regex.IsMatch(story[(at.Index + at.Length)..], @"^\s+[A-Z]{2,}(?![A-Za-z])");

    // The company's name with a word of its legal form after it, short or long, as "Block, Inc." and "APA Corp".
    static bool FullName(string story, string? company)
    {
        var keys = StoryMatch.NameKeys(company);
        var own = OwnForms(company);

        return keys.Count > 0 && Named(story, keys[0]).Any(at => Follows(story, at) is { } word && Forms(word) is { } form && own.Contains(form));
    }

    // The words a company's name closes on, each beside the shorter or longer way it is written, by the first of them.
    static readonly string[][] Closing =
    [
        ["Group"], ["Holdings", "Holding"], ["Corp", "Corporation"], ["Inc", "Incorporated"], ["Ltd", "Limited"], ["Co", "Company", "Companies"], ["PLC"], ["LLC"], ["LP"],
        ["AG"], ["SA"], ["SE"], ["NV"], ["AB"], ["ASA"], ["SpA"], ["GmbH"], ["Pty"], ["Bhd", "Berhad"], ["Bancorp"], ["Bancshares"],
    ];

    static string? Forms(string word) =>
        Closing.FirstOrDefault(forms => forms.Contains(word, StringComparer.OrdinalIgnoreCase)) is { } found ? found[0] : null;

    static HashSet<string> OwnForms(string? company) =>
        [.. (company ?? string.Empty).Split([' ', ',', '.', '(', ')'], StringSplitOptions.RemoveEmptyEntries).Select(Forms).OfType<string>()];

    // Why code keeps a story from the model, or none where the model is asked it: another company's or nobody's by its title and
    // opening, and then whatever the tool's test of a source refuses it for. Its own day stands at both ends of that test's
    // window, since the days read are the order's and no date refuses a story here.
    // see: A stored source is not automatically an admissible one
    public static string? Dropped(string title, string text, string? url, DateOnly on, string ticker, string? company, IReadOnlyList<string>? american = null) =>
        Refused(title, text, ticker, company, american) ?? Inadmissible(title, text, url, on);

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
