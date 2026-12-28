using System.Text.RegularExpressions;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.OrderNews;

// A story or a filing in numbered sentences: each as it was written, which a page prints back, and as the model is sent it, with
// the company's name out. The first is the title, numbered nought. Whole says whether every sentence of it is sent.
public sealed record NumberedText(IReadOnlyList<string> Written, IReadOnlyList<string> Sent, bool Whole)
{
    public string Text => string.Join('\n', Sent.Select((sentence, at) => FormattableString.Invariant($"[{at}] {sentence}")));

    // How many sentences a text sent holds, which one cut to the model's window holds fewer of.
    public static int Held(string sent) =>
        Numbered.Matches(sent) is { Count: > 0 } found ? int.Parse(found[^1].Groups["at"].Value, System.Globalization.CultureInfo.InvariantCulture) + 1 : 0;

    static readonly Regex Numbered = new(@"^\[(?<at>\d+)\] ", RegexOptions.Multiline | RegexOptions.CultureInvariant);
}

// The sentences are numbered on the text as it was written and before any name comes out, so the number the model answers with
// names the same sentence on the page. Names come out of the whole text at once, since a text says early what it will call the
// company later; where that loses a sentence's number, they come out a sentence at a time.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public static class OrderNewsText
{
    // Part of the question's version: a changed way of numbering or cutting a text is a new question.
    public const int Version = 1;

    // The most of a story that is sent, ending on a whole sentence. A filing is sent whole, cut only where the model's window
    // does not hold it.
    public const int StoryCharacters = 8000;

    // The longest a numbered sentence runs, which a table's row with no stop in it is cut at.
    public const int SentenceCharacters = 600;

    public static NumberedText Of(string title, string text, ReleaseFiler filer, bool filing) => Of(title, text, filer, MostOf(filing));

    public static NumberedText Of(string title, string text, ReleaseFiler filer, int? most = null)
    {
        var (written, whole) = WrittenOf(title, text, most);
        var read = ReleaseAnonymiser.Anonymise(string.Join('\n', written.Select((sentence, at) => Mark(at) + sentence)), filer);

        return new NumberedText(written, Parted(read, written.Length) ?? [.. written.Select(sentence => ReleaseAnonymiser.Anonymise(sentence, filer))], whole);
    }

    // The sentences of it the model is sent, as they were written, the title first.
    public static IReadOnlyList<string> Written(string title, string text, bool filing) => Written(title, text, MostOf(filing));

    // The same to so many characters of its text.
    public static IReadOnlyList<string> Written(string title, string text, int? most) => WrittenOf(title, text, most).Written;

    static int? MostOf(bool filing) => filing ? null : StoryCharacters;

    static (string[] Written, bool Whole) WrittenOf(string title, string text, int? most)
    {
        var sentences = Sentences(text);
        var kept = most is { } room ? Within(sentences, room) : sentences;

        return ([Spaced(title), .. kept], kept.Count == sentences.Count);
    }

    // The bar after the number reads as a sentence's opening to what takes the names out, which keeps an ordinary word there.
    static string Mark(int at) => FormattableString.Invariant($"[{at}]| ");

    static IReadOnlyList<string>? Parted(string read, int count)
    {
        var lines = read.Split('\n');

        return lines.Length == count && lines.Select((line, at) => line.StartsWith(Mark(at), StringComparison.Ordinal)).All(held => held)
            ? [.. lines.Select((line, at) => line[Mark(at).Length..])]
            : null;
    }

    static IReadOnlyList<string> Within(IReadOnlyList<string> sentences, int room)
    {
        var length = 0;

        return [.. sentences.TakeWhile((sentence, at) => (length += sentence.Length + 1) <= room || at == 0)];
    }

    // A text's sentences: a stop, a question or an exclamation mark before a space and a capital or a figure ends one, unless the
    // stop closes an initial or a word written short, and a line's end always does.
    public static IReadOnlyList<string> Sentences(string text)
    {
        var sentences = new List<string>();

        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(Spaced))
        {
            var from = 0;

            foreach (Match end in SentenceEnd.Matches(line))
            {
                if (line[end.Index] == '.' && ShortWord.Match(line[from..end.Index]) is { Success: true } word && (word.Length == 1 || Short.Contains(word.Value)))
                {
                    continue;
                }

                Add(sentences, line[from..(end.Index + end.Length)]);
                from = end.Index + end.Length;
            }

            Add(sentences, line[from..]);
        }

        return sentences;
    }

    static void Add(List<string> sentences, string sentence)
    {
        var rest = sentence.Trim();

        while (rest.Length > SentenceCharacters)
        {
            var space = rest.LastIndexOf(' ', SentenceCharacters);
            var cut = space > 0 ? space : SentenceCharacters;

            sentences.Add(rest[..cut].TrimEnd());
            rest = rest[cut..].TrimStart();
        }

        if (rest.Any(char.IsLetterOrDigit))
        {
            sentences.Add(rest);
        }
    }

    // One line of single spaces, a figure in square brackets put in round ones so none reads as a sentence's number.
    static string Spaced(string text) => Bracketed.Replace(Spaces.Replace(text, " ").Trim(), "($1)");

    static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    static readonly Regex Bracketed = new(@"\[(\d+)\]", RegexOptions.CultureInvariant);

    static readonly Regex SentenceEnd = new(@"[.!?][""”’')\]]*\s+(?=[""“‘'(\[]*[\p{Lu}\p{N}])", RegexOptions.CultureInvariant);

    static readonly Regex ShortWord = new(@"\p{L}+$", RegexOptions.CultureInvariant);

    static readonly HashSet<string> Short = new(
        [
            "Inc", "Corp", "Co", "Cos", "Ltd", "Bros", "Jr", "Sr", "St", "Mt", "Ft", "No", "Nos", "vs", "Mr", "Mrs", "Ms", "Dr", "Gen", "Gov", "Sen", "Rep", "Prof",
            "Jan", "Feb", "Mar", "Apr", "Jun", "Jul", "Aug", "Sep", "Sept", "Oct", "Nov", "Dec",
            "Ala", "Ariz", "Ark", "Calif", "Colo", "Conn", "Del", "Fla", "Ga", "Ill", "Ind", "Kan", "Ky", "La", "Mass", "Md", "Mich", "Minn", "Miss", "Mo", "Mont",
            "Neb", "Nev", "Okla", "Ore", "Pa", "Tenn", "Tex", "Va", "Vt", "Wash", "Wis", "Wyo",
        ],
        StringComparer.Ordinal);
}
