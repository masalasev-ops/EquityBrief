using System.Text.RegularExpressions;
using EquityBrief.Core.News;

namespace EquityBrief.Core.NewsStudy;

// The market's main news of a trade's thirty days: of each day the subject the most stories of it name, told by the story naming the
// most subjects at once. A month is asked of the provider once and every trade whose days fall in it reads the same stories.
//
// The provider has no feed of the market's news. What it tags with the largest fund of the S&P 500 is that news with much else beside
// it, so a story is kept only where its title names one of the subjects below.
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
public static class StudyMarket
{
    // The fund whose stories are the market's.
    public const string Series = "SPY";

    // How many are handed over at most, which is one a day, and how much of each.
    public const int Stories = 30;
    public const int Characters = 500;

    static readonly (string Subject, Regex Words)[] Subjects =
    [
        Named("the Fed and interest rates", @"(?-i:Fed|FOMC)|Federal Reserve|(?-i:Powell)|interest rates?|rate (?:cuts?|hikes?|decisions?)|bond yields?|Treasury yields?|Treasur(?:y|ies)"),
        Named("prices, jobs and the economy", @"inflation|CPI|PCE|consumer prices?|producer prices?|jobs (?:report|data|market)|payrolls?|unemployment|jobless|GDP|recession|stagflation|consumer (?:confidence|sentiment|spending)|retail sales|(?:the|US|U\.S\.) economy"),
        Named("tariffs and trade", @"tariffs?|trade (?:war|deal|deals|talks|truce|tensions?)|export (?:controls?|curbs?)|Liberation Day"),
        Named("oil and energy", @"oil|crude|OPEC\+?|Brent|gasoline|natural gas|energy prices?"),
        Named("war and conflict", @"wars?|Ukraine|Russia|Israel|Iran|Gaza|Hormuz|ceasefire|missiles?|airstrikes?|Middle East|Taiwan|Venezuela|geopolitical"),
        Named("the government", @"shutdown|Congress|Senate|debt ceiling|tax (?:bill|cuts?)|White House|Supreme Court|Trump|elections?|deficit|Moody's"),
        Named("the market itself", @"S&P 500|Dow(?: Jones)?|Nasdaq(?!\s*:)|Wall Street|stock market|stocks? (?:rally|rallies|rise|rises|rose|surge|surges|jump|jumps|climb|climbs|gain|gains|fall|falls|fell|slide|slides|slump|slumps|sink|sinks|plunge|plunges|tumble|tumbles|drop|drops)|sell-?off|bear market|bull market|correction|volatility|VIX"),
    ];

    // What a title names of the market, in the order the subjects stand in; none for a story of anything else.
    public static IReadOnlyList<string> SubjectsOf(string title)
    {
        var said = StoryMatch.Plain(title);

        return [.. Subjects.Where(one => one.Words.IsMatch(said)).Select(one => one.Subject)];
    }

    // The main ones before an instant: a day at a time from the newest, each day's own main subject first, then round again for each
    // day's second until the number is full. Nothing from that instant on is among them, whatever is handed in.
    public static IReadOnlyList<StudyStory> Main(IEnumerable<StudyStory> found, DateOnly from, DateTimeOffset before, int most = Stories)
    {
        var days = NewsDuplicates.Once(
                found.Where(story => story.Published < before && DateOnly.FromDateTime(story.Published.UtcDateTime) >= from).OrderBy(story => story.Published).ThenBy(story => story.Title, StringComparer.Ordinal),
                story => story.Title,
                story => story.Published.UtcDateTime.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))
            .Select(story => (Story: story, Names: SubjectsOf(story.Title)))
            .GroupBy(one => DateOnly.FromDateTime(one.Story.Published.UtcDateTime))
            .OrderByDescending(day => day.Key)
            .Select(day => OfADay([.. day]))
            .ToArray();
        var rounds = days.Length == 0 ? 0 : days.Max(day => day.Count);

        return [.. Enumerable.Range(0, rounds).SelectMany(round => days.Where(day => day.Count > round).Select(day => day[round])).Take(most)];
    }

    // One story a subject of a day, the subject most of its stories name first.
    static IReadOnlyList<StudyStory> OfADay(IReadOnlyList<(StudyStory Story, IReadOnlyList<string> Names)> day)
    {
        var told = new List<StudyStory>();

        foreach (var subject in Subjects.Select(one => one.Subject).OrderByDescending(subject => day.Count(one => one.Names.Contains(subject))))
        {
            if (day.Where(one => one.Names.Contains(subject) && !told.Contains(one.Story)).OrderByDescending(one => one.Names.Count).Select(one => one.Story).FirstOrDefault() is { } story)
            {
                told.Add(story);
            }
        }

        return told;
    }

    static (string, Regex) Named(string subject, string words) =>
        (subject, new Regex($@"(?<![A-Za-z0-9])(?:{words})(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
}
