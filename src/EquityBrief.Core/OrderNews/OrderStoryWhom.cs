using System.Text.RegularExpressions;

namespace EquityBrief.Core.OrderNews;

// Whether the words the third look gives for whom a sentence is about name another company than the stock's. The text it reads has
// the company's name out, so its own reads [company]; but a name it is also known by can stand in the text, and a sentence can
// speak of the maker, its sales or a region. So the words are another's only where a capitalised word of theirs is none of its own
// name, no place, no figure of a report and no more than the opening of a phrase. The answer names one company, so where the
// sentence as written names the stock's in one list with it, the sentence is about the stock's too.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public static class OrderStoryWhom
{
    public static bool IsAnothers(string ticker, string? company, string whom, string sentence) =>
        NamesAnother(ticker, company, whom) && !InOneList(ticker, company, whom, sentence);

    static bool NamesAnother(string ticker, string? company, string whom)
    {
        var said = whom.Trim();

        if (AnotherAfterItsTicker.IsMatch(said))
        {
            return true;
        }

        if (Marks.Any(mark => said.Contains(mark, StringComparison.OrdinalIgnoreCase)) || said.StartsWith("the company", StringComparison.OrdinalIgnoreCase) || NamesItself(ticker, company, said))
        {
            return false;
        }

        string[] words = [.. Words.Matches(said).Select(word => word.Value)];

        return words.Where((word, at) =>
            char.IsUpper(word[0])
            && Plain(word) is var plain
            && !Small.Contains(plain)
            && !Places.Contains(plain)
            && !(at == 0 && (words.Length == 1 ? Figures.Contains(plain) : !words.Skip(1).Any(later => char.IsUpper(later[0]))))).Any();
    }

    // Whether the sentence names the company in one list with the one the answer names, as "SpaceX, Booz Allen and Firefly were
    // dropped" does, so it says of each what it says of one. Two names with a comma alone between them are no list, being as often
    // the end of one clause and the start of the next, and a name in the possessive opens what is the company's.
    static bool InOneList(string ticker, string? company, string whom, string sentence)
    {
        var other = Aside.Replace(whom, string.Empty).Split(',')[0].Trim();

        return other.Length > 0 && Lists.Matches(Aside.Replace(sentence, string.Empty)).Select(list => list.Value).Any(list =>
            JoinedByAWord.IsMatch(list)
            && list.Contains(other, StringComparison.Ordinal)
            && BetweenNames.Split(list).Any(name => !name.EndsWith("'s", StringComparison.Ordinal) && !name.EndsWith("’s", StringComparison.Ordinal) && NamesItself(ticker, company, name)));
    }

    // The company by its ticker, by the first word of its name that is not a common one, or by its name cut short or run together,
    // as Pepsi stands for PepsiCo. A common word of its name stands for it only beside no other than common ones: General alone
    // names General Mills, and General Motors is another.
    static bool NamesItself(string ticker, string? company, string said)
    {
        string[] words = [.. Parts.Matches(said.ToLowerInvariant()).Select(word => word.Value)];

        if (words.Contains(ticker.ToLowerInvariant(), StringComparer.Ordinal))
        {
            return true;
        }

        string[] name = [.. Parts.Matches((company ?? string.Empty).ToLowerInvariant()).Select(word => word.Value)];
        var allCommon = words.All(Common.Contains);

        return name.FirstOrDefault(word => !Common.Contains(word)) is { } lead
            && words.Any(word => word == lead
                || (word.Length >= ShortestStart && (allCommon || !Common.Contains(word)) && (lead.StartsWith(word, StringComparison.Ordinal) || string.Concat(name).StartsWith(word, StringComparison.Ordinal))));
    }

    // The fewest letters of a name's start that stand for the name.
    const int ShortestStart = 4;

    static string Plain(string word) => word.Trim('.', '\'', '’').ToLowerInvariant();

    static readonly string[] Marks = ["[company", "[ticker", "[address"];

    static readonly Regex AnotherAfterItsTicker = new(@"\[ticker\]\s+[A-Z][a-z]+", RegexOptions.CultureInvariant);

    static readonly Regex Words = new(@"[A-Za-z0-9&'.’-]+", RegexOptions.CultureInvariant);

    static readonly Regex Parts = new("[a-z0-9]+", RegexOptions.CultureInvariant);

    // A name of capitalised words, and what stands between two names of one list.
    internal const string Name = @"[A-Z0-9][\w&.'’-]*(?:\s+[A-Z0-9&][\w&.'’-]*)*";

    const string Between = @"(?:\s*,\s*(?:(?:and|or)\s+)?|\s+(?:and|or|as\s+well\s+as|along\s+with)\s+)";

    static readonly Regex Lists = new(Name + "(?:" + Between + Name + ")+", RegexOptions.CultureInvariant);

    static readonly Regex BetweenNames = new(Between, RegexOptions.CultureInvariant);

    static readonly Regex JoinedByAWord = new(@"\s(?:and|or|as\s+well\s+as|along\s+with)\s", RegexOptions.CultureInvariant);

    // What a sentence sets aside in round brackets, such as a ticker beside its company.
    static readonly Regex Aside = new(@"\s*\([^()]*\)", RegexOptions.CultureInvariant);

    static readonly HashSet<string> Small = Set("the a an its of in for and at on to by from with");

    static readonly HashSet<string> Places = Set(
        "europe european asia asian pacific china chinese japan korea india america american americas north south east west latin canada canadian mexico brazil germany france italy spain uk britain " +
        "us u.s usa emea apac international eu middle africa african australia");

    // A figure of a report, which stands alone where a sentence is about the figure and names nobody.
    static readonly HashSet<string> Figures = Set(
        "guidance outlook forecast earnings revenue revenues sales margin margins profit profits eps results growth estimate estimates management its bookings income expense");

    // Words so many companies' names open on that they name none.
    static readonly HashSet<string> Common = Set(
        "the inc corp corporation company companies co group holdings holding international first american united national general new global energy financial bancorp technologies technology systems " +
        "industries resources partners trust class plc ltd and of");

    static HashSet<string> Set(string words) => new(words.Split(' '), StringComparer.Ordinal);
}
