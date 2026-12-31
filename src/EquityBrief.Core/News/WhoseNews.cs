using System.Text.RegularExpressions;

namespace EquityBrief.Core.News;

// Whether a story is a company's own news, and in which words: the model's answer, or what code read in the title and the opening.
public sealed record Whose(bool Own, string Said);

// The names of every company in the three indexes, so a name that is part of a longer one is the longer one's: "Owens Corning" is
// never Corning, and "Dollar Tree" never Dollar General.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
public sealed class MemberNames
{
    readonly Dictionary<string, List<(string Name, string Ticker)>> byWord = new(StringComparer.OrdinalIgnoreCase);

    public static MemberNames None { get; } = new([]);

    public MemberNames(IEnumerable<(string Ticker, string? Company)> members)
    {
        var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (ticker, company) in members)
        {
            if (StoryMatch.NameKeys(company) is not [var whole, ..] || !whole.Contains(' ', StringComparison.Ordinal) || !held.Add(whole))
            {
                continue;
            }

            foreach (var word in whole.Split(' ').Distinct(StringComparer.OrdinalIgnoreCase))
            {
                (byWord.TryGetValue(word, out var longer) ? longer : byWord[word] = []).Add((whole, ticker));
            }
        }
    }

    // A text with every other company's longer name taken out that holds one of this company's names within it.
    public string Without(string text, string ticker, string? company)
    {
        var own = StoryMatch.NameKeys(company);

        foreach (var name in StoryMatch.NamesOf(ticker, company))
        {
            foreach (var (longer, of) in byWord.GetValueOrDefault(name.Split(' ')[0]) ?? [])
            {
                if (of != ticker && !own.Contains(longer, StringComparer.OrdinalIgnoreCase) && longer.Length > name.Length && StoryMatch.Holds(longer, name))
                {
                    text = Regex.Replace(text, $@"(?<![A-Za-z0-9]){Regex.Escape(longer)}(?![A-Za-z0-9])", " ", RegexOptions.IgnoreCase);
                }
            }
        }

        return text;
    }
}

// The one check of whose news a story is, which every story on a page or in a message passes before it is shown on a stock or counts
// for it, whether or not it stops a buy. Code settles what the title and the opening settle by themselves; everything else is asked
// of the local model; and a story nothing has answered yet is not checked, which is another thing from one that failed.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
public static class WhoseNews
{
    // What the model answers of a story and the company its publisher tagged it with.
    public const string Its = "its news";
    public const string NamedOnly = "only named";
    public const string Another = "another company of the same name or ticker";

    public static IReadOnlyList<string> Answers { get; } = [Its, NamedOnly, Another];

    // Why code finds a story another's with no model asked.
    public const string OtherListing = "its ticker is another exchange's";
    public const string LongerName = "the name it gives is part of another company's longer name";
    public const string OfAFund = "it is about a fund";

    // Why code finds it the company's own.
    public const string InTheTitle = "its title gives the company's ticker and no other";

    // What the operator's press says of it.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    public const string Pressed = "you marked it as the wrong story";

    // What a story's words settle of whose it is, none where they do not and the model is asked. A company the title and the opening do
    // not name is not settled here: "Pepsi lowers its outlook" names PepsiCo in no word of its filed name.
    public static Whose? Settled(string title, string text, string ticker, string? company, MemberNames members)
    {
        if (OfAnotherExchange(title + " " + StoryMatch.OpeningOf(text), ticker))
        {
            return new Whose(false, OtherListing);
        }

        var (told, opening) = (StoryMatch.Plain(title), StoryMatch.Plain(StoryMatch.OpeningOf(text)));
        var (own, rest) = (members.Without(told, ticker, company), members.Without(opening, ticker, company));

        return (own != told || rest != opening) && !StoryMatch.IsAbout(own, rest, ticker, company) ? new Whose(false, LongerName)
            : AFund(told, ticker) ? new Whose(false, OfAFund)
            : TitleGivesIt(told, ticker) ? new Whose(true, InTheTitle)
            : null;
    }

    // Whose a story is once the model has answered: as the words settled it, and otherwise as it said.
    public static Whose Of(Whose? settled, string answer) => settled ?? new Whose(answer == Its, answer);

    // The same before a buy, where both looks found bad news and either the story's title or the words they called bad name the company:
    // the story stays the company's, since a buy is held for it until its third look says whose the sentence is.
    public static Whose BeforeABuy(Whose? settled, string answer, string title, string? badWords, string ticker, string? company, MemberNames members) =>
        Of(settled, answer) is { Own: false, Said: NamedOnly } && badWords is not null && (TitleNames(title, ticker, company, members) || Names(badWords, ticker, company, members))
            ? new Whose(true, Its)
            : Of(settled, answer);

    // Whether a line of a story names the company, by its name or its ticker standing as a word.
    public static bool Names(string words, string ticker, string? company, MemberNames members) =>
        members.Without(StoryMatch.Plain(words), ticker, company) is var said
        && (StoryMatch.NamesOf(ticker, company).Any(name => StoryMatch.Written(said, name)) || Regex.IsMatch(said, $@"(?<![A-Za-z]){Regex.Escape(ticker)}(?![A-Za-z])"));

    // Whether a title names the company and stands under no other exchange's listing of its ticker, for a rule that reads the title alone.
    // The name counts where it is written as one, so the word "block" is never Block, and the ticker alone where it is three letters or
    // more and stands among no other words in capitals, as NOW does in a headline shouted.
    public static bool TitleNames(string title, string ticker, string? company, MemberNames members)
    {
        if (OfAnotherExchange(title, ticker))
        {
            return false;
        }

        var said = members.Without(StoryMatch.Plain(title), ticker, company);

        return StoryMatch.NamesOf(ticker, company).Any(name => StoryMatch.Written(said, name))
            || OnAnAmericanExchange(said, ticker)
            || said.Contains("(" + ticker + ")", StringComparison.Ordinal)
            || (ticker.Length >= 3 && Regex.Matches(said, $@"(?<![A-Za-z0-9:.]){Regex.Escape(ticker)}(?![A-Za-z0-9]|\.[A-Za-z])").Any(at => !AmongCapitals(said, at)));
    }

    static bool AmongCapitals(string said, Match at) =>
        Regex.IsMatch(said[..at.Index], @"(?<![A-Za-z])[A-Z]{2,}\s+$") || Regex.IsMatch(said[(at.Index + at.Length)..], @"^\s+[A-Z]{2,}(?![A-Za-z])");

    // The exchanges an American listing is written under.
    const string American = "NYSE|NASDAQ|Nasdaq|NasdaqGS|NasdaqGM|NYSE American|NYSEAMERICAN|NYSEARCA|NYSEMKT|AMEX|ARCA|BATS|IEX|Cboe|CBOE";

    static bool OnAnAmericanExchange(string story, string ticker) =>
        Regex.IsMatch(story, $@"(?:\b(?:{American})\s*:\s*|\$){Regex.Escape(ticker)}(?![A-Za-z0-9])|(?<![A-Za-z0-9]){Regex.Escape(ticker)}\.US(?![A-Za-z0-9])");

    // The ticker beside another exchange's mark, as TSXV:AEP or AEP.V, and beside no American one.
    static bool OfAnotherExchange(string story, string ticker) =>
        !OnAnAmericanExchange(story, ticker)
        && Regex.IsMatch(story, $@"\b(?!(?:{American}|TICKER|SYMBOL)\b)[A-Z]{{2,10}}\s*:\s*{Regex.Escape(ticker)}(?![A-Za-z0-9])|(?<![A-Za-z0-9]){Regex.Escape(ticker)}\.(?!(?:US|N|O|OQ|K|A|B|C)\b)[A-Z]{{1,3}}\b");

    static readonly Regex Fund = new(@"\bETFs?\b|\b(?:Index|Mutual|Money Market|Bond|Income|Growth|Value) Fund\b", RegexOptions.CultureInvariant);

    static readonly Regex InBrackets = new(@"\([A-Z]{2,5}\)", RegexOptions.CultureInvariant);

    // A title telling of a fund by its own ticker, whose maker or holdings the feed tagged it with.
    static bool AFund(string title, string ticker) =>
        Fund.IsMatch(title) && InBrackets.IsMatch(title) && !Regex.IsMatch(title, $@"(?<![A-Za-z0-9:.]){Regex.Escape(ticker)}(?![A-Za-z0-9])");

    static readonly Regex TickersInBrackets = new($@"\(\s*(?:(?:{American})\s*:\s*)?([A-Z]{{1,5}}(?:[.-][A-Z])?)\s*\)", RegexOptions.CultureInvariant);

    // The company's own ticker in the title's brackets and nobody else's.
    static bool TitleGivesIt(string title, string ticker) =>
        TickersInBrackets.Matches(title).Select(found => found.Groups[1].Value.Replace('.', '-')).ToArray() is { Length: > 0 } given
        && given.All(one => string.Equals(one, ticker.Replace('.', '-'), StringComparison.Ordinal));
}
