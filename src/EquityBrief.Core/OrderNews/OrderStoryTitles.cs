using System.Text.RegularExpressions;
using EquityBrief.Core.News;

namespace EquityBrief.Core.OrderNews;

// What a story's title alone says of whose news it is, for a rule that reads no more of it: a story of several companies, or one
// that sets two against each other, can come out on the day a stock fell and say nothing of why.
// see: A fall of three typical days or more on a company's own news stops a buy whatever the check makes of the words
public static class OrderStoryTitles
{
    // Whether the title gives the story as the stock's own: it names the company, in no list with another and against none. A name
    // is read with its apostrophe and without, as BJ's Wholesale Club is filed as BJs.
    public static bool OwnNews(string title, string ticker, string? company, MemberNames members)
    {
        var said = JoiningWords.Replace(Straight(title), word => word.Value.ToLowerInvariant());
        (string Title, string? Company)[] written = [(said, company), (Unmarked(said), company is null ? null : Unmarked(Straight(company)))];

        return written.Any(one => WhoseNews.TitleNames(one.Title, ticker, one.Company, members))
            && !written.Any(one => AmongOthers(one.Title, [.. StoryMatch.NamesOf(ticker, one.Company), ticker]));
    }

    // Whether a title says that something fell, which tells of several stories out on the day of one fall the one to draw.
    public static bool SaysAFall(string title) => Falls.IsMatch(title);

    // Whether the title names one of these in a list with another, or against it. A list is three names or more, or two joined by a
    // word: two with a comma alone between them are as often the end of one clause and the start of the next. The words before a
    // list run into its first name and those after it into its last, so the first is read by what it ends on and the last by what it
    // opens on, where a possessive opens what is the company's.
    static bool AmongOthers(string title, string[] names) =>
        Lists.Matches(Aside.Replace(title, string.Empty)).Select(list => list.Value).Any(list =>
            BetweenNames.Split(list) is var listed
            && (listed.Length > 2 || JoinedByAWord.IsMatch(list))
            && listed.Select((item, at) => names.Select(Regex.Escape).Any(name =>
                Is(item, "^" + name + "$")
                || (at == 0 && Is(item, "(?<![A-Za-z0-9])" + name + "$"))
                || (at == listed.Length - 1 && Is(item, "^" + name + "(?![A-Za-z0-9'])")))).Any(one => one));

    static bool Is(string item, string name) => Regex.IsMatch(item, name, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static string Straight(string text) => text.Replace('’', '\'').Replace('‘', '\'').Replace("&amp;", "&", StringComparison.Ordinal);

    static string Unmarked(string text) => text.Replace("'", string.Empty, StringComparison.Ordinal);

    // A headline writes a joining word with a capital as it writes a name.
    static readonly Regex JoiningWords = new(@"\b(?:And|Or|Vs|Versus)\b", RegexOptions.CultureInvariant);

    const string Between = @"(?:\s*,\s*(?:(?:and|or)\s+)?|\s+(?:and|or|as\s+well\s+as|along\s+with|vs\.?|versus)\s+)";

    static readonly Regex Lists = new(OrderStoryWhom.Name + "(?:" + Between + OrderStoryWhom.Name + ")+", RegexOptions.CultureInvariant);

    static readonly Regex BetweenNames = new(Between, RegexOptions.CultureInvariant);

    static readonly Regex JoinedByAWord = new(@"\s(?:and|or|as\s+well\s+as|along\s+with|vs\.?|versus)\s", RegexOptions.CultureInvariant);

    static readonly Regex Aside = new(@"\s*\([^()]*\)", RegexOptions.CultureInvariant);

    static readonly Regex Falls = new(
        @"\b(?:falls?|fell|falling|drops?|dropped|dropping|plunges?|plunged|tumbles?|tumbled|sinks?|sank|slides?|slid|slumps?|slumped|dives?|dived|down|lower|low|declines?|declined|weighs?|misses|missed|cuts?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
