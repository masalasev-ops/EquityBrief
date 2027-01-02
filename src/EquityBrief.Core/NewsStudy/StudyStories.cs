using System.Text.RegularExpressions;
using EquityBrief.Core.News;
using EquityBrief.Core.Providers;

namespace EquityBrief.Core.NewsStudy;

// Which of the stories found are handed to the model of a trade. Nothing published at or after the open of the day it was bought is
// among them, whatever is handed in. A company whose name is also an exchange's, as Nasdaq's is, has its name in the news of every
// company listed there, so of its stories only those giving its own ticker or its whole name are its own.
//
// A large company has hundreds of stories in thirty days, so its own are taken a day at a time, the newest day first, until each day
// has given one or the number is full, and then round again: thirty days are read and never only the last one. Its industry's are
// those a story tags two or more of its companies in, those of the most companies first.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
public static class StudyStories
{
    // How many days of news before a buy are read.
    public const int Days = 30;

    // The days asked for: the thirty before the buy's own, and that day for what came out before its open.
    public static (DateOnly From, DateOnly To) WindowOf(DateOnly bought) => (bought.AddDays(-Days), bought);

    // A company's own stories: named in the title or the opening, and not another's by what its words settle.
    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    public static IReadOnlyList<StudyStory> Own(IEnumerable<NewsArticle> found, IReadOnlyList<(string Ticker, string Company)> names, MemberNames members, DateOnly bought, DateTimeOffset open, int most = StudyQuestion.Stories) =>
        Between(found, names, members, WindowOf(bought).From, open, most);

    // The same of any days: from the first of them to an instant nothing from is handed over. The company may be named by more than one
    // ticker and name, where it changed them.
    public static IReadOnlyList<StudyStory> Between(IEnumerable<NewsArticle> found, IReadOnlyList<(string Ticker, string Company)> names, MemberNames members, DateOnly from, DateTimeOffset before, int most)
    {
        var days = Before(found, from, before)
            .Where(story => names.Any(name => ItsOwn(story, name.Ticker, name.Company, members)))
            .OrderByDescending(story => names.Any(name => WhoseNews.TitleNames(story.Title, name.Ticker, name.Company, members)))
            .ThenByDescending(story => story.Published)
            .ThenBy(story => story.Title, StringComparer.Ordinal)
            .GroupBy(story => DateOnly.FromDateTime(story.Published.UtcDateTime))
            .OrderByDescending(day => day.Key)
            .Select(day => day.ToArray())
            .ToArray();
        var rounds = days.Length == 0 ? 0 : days.Max(day => day.Length);

        return [.. Enumerable.Range(0, rounds).SelectMany(round => days.Where(day => day.Length > round).Select(day => day[round])).Take(most).Select(story => Handed(story, StudyStory.Company))];
    }

    // The exchanges whose name a company's own opens on.
    static readonly string[] Exchanges = ["Nasdaq", "NYSE", "Cboe"];

    static bool ItsOwn(NewsArticle story, string ticker, string company, MemberNames members) =>
        StoryMatch.IsAbout(story.Title, story.Text, ticker, company)
        && WhoseNews.Settled(story.Title, story.Text, ticker, company, members) is not { Own: false }
        && (!Exchanges.Any(exchange => StoryMatch.Holds(company.Split(' ', ',')[0], exchange)) || GivesItWhole(story.Title + " " + StoryMatch.OpeningOf(story.Text), ticker, company));

    // Whether words give a company by its ticker, by its whole name as filed whatever its punctuation, or by a name of more words than the
    // exchange's.
    static bool GivesItWhole(string words, string ticker, string company) =>
        Regex.IsMatch(words, $@"(?<![A-Za-z0-9]){Regex.Escape(ticker)}(?![A-Za-z0-9])")
        || StoryMatch.Holds(Bare(words), Bare(company))
        || StoryMatch.NameKeys(company).Any(name => name.Contains(' ', StringComparison.Ordinal) && StoryMatch.Holds(words, name));

    static string Bare(string words) => Regex.Replace(StoryMatch.Plain(words), @"[,.\s]+", " ").Trim();

    // Its industry's main stories, of those found for the industry's largest other company: each tagged with two or more of the
    // industry's companies, and none already handed over as the company's own.
    public static IReadOnlyList<StudyStory> Industry(IEnumerable<NewsArticle> found, IReadOnlySet<string> companies, IReadOnlyList<StudyStory> own, DateOnly bought, DateTimeOffset open, int most = StudyQuestion.IndustryStories)
    {
        var held = own.Select(story => story.Key).ToHashSet(StringComparer.Ordinal);

        return
        [
            .. Before(found, WindowOf(bought).From, open)
                .Select(story => (Story: story, Tagged: (story.American ?? story.Symbols).Count(companies.Contains)))
                .Where(one => one.Tagged >= 2 && !held.Contains(StudyStory.KeyOf(one.Story.Url, one.Story.Title, one.Story.Published)))
                .OrderByDescending(one => one.Tagged)
                .ThenByDescending(one => one.Story.Published)
                .ThenBy(one => one.Story.Title, StringComparer.Ordinal)
                .Take(most)
                .Select(one => Handed(one.Story, StudyStory.Industry)),
        ];
    }

    // A story of the market as it is kept for every trade whose days it falls in.
    public static StudyStory OfTheMarket(NewsArticle story) => Handed(story, StudyStory.Market, StudyMarket.Characters);

    // The stories of the days asked that came out before an instant, each once whichever sites carried it.
    static IReadOnlyList<NewsArticle> Before(IEnumerable<NewsArticle> found, DateOnly from, DateTimeOffset before) =>
        NewsDuplicates.Once(
            found.Where(story => story.Published < before && DateOnly.FromDateTime(story.Published.UtcDateTime) >= from).OrderBy(story => story.Published),
            story => story.Title,
            story => story.Published.UtcDateTime.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));

    static StudyStory Handed(NewsArticle story, string of, int most = StudyQuestion.StoryCharacters) => new(story.Title, story.Published, StudyQuestion.Opening(story.Text, most), story.Channel, of) { Link = story.Url.Length == 0 ? null : story.Url };
}
