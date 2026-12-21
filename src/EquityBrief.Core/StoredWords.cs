using System.Text.RegularExpressions;

namespace EquityBrief.Core;

// What a text still says in the build's own words or the store's own forms, read by one reader for the pages, the sweep and the
// check a written account is held to: a word of the build's list that a page puts into the reader's words, and a date, a time or a
// zone as the store keeps them, which a page draws as 11 Dec 2026 and 3:00 pm ET. A web address is a document's own and is passed
// over whole.
// see: The build's own words are put into the reader's words from one list as a page is sent
// see: Every date and price on a page reads in one form, put there as the page is sent
public static partial class StoredWords
{
    // A word of the build's a text still draws, with the word as it stands.
    public static string? Left(string text) => Still().Match(Address().Replace(text, " ")) is { Success: true } found ? found.Value : null;

    // A date as the store keeps it, a zone or a time of day not said as New York's, where a text draws one.
    public static Match StoredForm(string text) => Stored().Match(text);

    [GeneratedRegex(@"https?://[^\s""<>]+", RegexOptions.CultureInvariant)]
    public static partial Regex Address();

    // What is left of the build's words list in small letters or at a sentence's start, as a word of its own.
    [GeneratedRegex(@"(?<![\w’-])(?:[Ss]etups?|famil(?:y|ies)|[Ww]alk(?:s|ed|ing)?|[Ss]wing filter|[Tt]ester|books?(?! value)|[Gg]rammar|[Hh]undredths?|(?:member|stock|name)-sessions?|lanes?|null|logarithm)(?![\w-])|\w\((?:s|es|ies)\)|\b(?:GSPC|MID|SML)\b|\b[A-Z]+_old\d*\b|\b[\w-]+\.html?\b|\b[a-z]+-(?:[A-Za-z]+-)*\d{8}T\d{6}(?:\.\d+)?Z(?!\.db)", RegexOptions.CultureInvariant)]
    private static partial Regex Still();

    [GeneratedRegex(@"(?<![\w./-])(?:19|20)\d\d-(?:0[1-9]|1[0-2])(?:-(?:0[1-9]|[12]\d|3[01]))?(?![\w/-]|\.\w)|\bUTC\b|\b[AP]M ET\b|(?<![\d:.])(?:[01]\d|2[0-3]):[0-5]\d(?::[0-5]\d)?(?![\d:]| ?[ap]m\b)", RegexOptions.CultureInvariant)]
    private static partial Regex Stored();
}
