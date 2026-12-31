using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.Judge;

// The one list of the names a page or a message draws the AI stock picker's accounts under. The running version says since when
// and is never marked paper only; each version kept beside it is named for what it tests, since its number would stand beside the
// running version's own, and by its number only where what it tests is not handed in. The orders, checks and states stored for an
// account stay under the name they were kept by. What each version tests is handed in, by an index's name and the version's number,
// for the one request or run drawing them.
// see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
// see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
// see: Everything running lists each test as what its rule does and what the test does instead
public static partial class PickerNames
{
    public const string Running = "The AI stock picker";

    const string ToCompare = ", kept on paper to compare";

    const string OnTest = ", a test on paper";

    const string VersionThat = "The version that ";

    public const string Partner = PartnerPicks.AccountName + ToCompare;

    // The running version, by its number and the night it began, each where it is known.
    public static string RunningAs(string? version, DateOnly? since) =>
        Running
        + (version is { Length: > 0 } ? ", " + LowerFirst(version) : string.Empty)
        + (since is { } from ? string.Create(CultureInfo.InvariantCulture, $", running since {from:d MMM}") : string.Empty);

    // A version trading on paper by what it tests, or by the number it was made under, which is counted apart from the running
    // version's.
    // see: The picker's versions read as versions on every page, each account of the picker's by its one name
    public static string OnPaper(string? indexName, int made) =>
        Test(indexName, made) is { } test ? test + OnTest : string.Create(CultureInfo.InvariantCulture, $"Version {made}{ToCompare}");

    // The same read off who placed an order, as it is stored; none for an account that is no version kept on paper, or one whose
    // test is not handed in.
    public static string? Tested(string who) => Test(who) is { } test ? test + OnTest : null;

    // A version the running one was made from, as the running one: what it does, or its number.
    public static string Short(string indexName, int made) =>
        Test(indexName, made) is { } test ? VersionThat + LowerFirst(test) : string.Create(CultureInfo.InvariantCulture, $"Version {made}");

    // The running version's variant taking five picks a night.
    public static string FixedFive(int? version) =>
        (version is { } number ? string.Create(CultureInfo.InvariantCulture, $"Version {number}'s fixed-5 variant") : "The running version's fixed-5 variant") + OnTest;

    // A version the running one took the place of, which picks no more and whose trades run to their ends.
    public static string Replaced(int? version, int? by) =>
        (version is { } number ? string.Create(CultureInfo.InvariantCulture, $"Version {number}") : "An earlier version")
        + (by is { } next ? string.Create(CultureInfo.InvariantCulture, $", replaced by version {next}") : ", replaced");

    static readonly AsyncLocal<IReadOnlyDictionary<(string Index, int Made), string>?> Held = new();

    public static IDisposable Use(IReadOnlyDictionary<(string Index, int Made), string> tests)
    {
        var before = Held.Value;

        Held.Value = tests;

        return new Scope(() => Held.Value = before);
    }

    static string? Test(string? indexName, int made) => indexName is null ? null : Held.Value?.GetValueOrDefault((indexName, made));

    static string? Test(string who) =>
        Version().Match(who) is { Success: true } named && named.Groups["index"].Success
            ? Test(named.Groups["index"].Value, int.Parse(named.Groups["made"].Value, CultureInfo.InvariantCulture))
            : null;

    // Words naming an account kept on paper beside the running version, with its one name in the stored words' place: what a
    // version tests, its number where that is not handed in, and where the words name no number, the account's name without one.
    public static string Drawn(string words)
    {
        var drawn = words.Contains(" of the AI stock picker", StringComparison.Ordinal)
            ? Version().Replace(words, match =>
            {
                var opens = match.Value[0] is 'V' or 'R';

                return Test(match.Value) is { } test
                    ? Placed(match, opens ? test + OnTest : LowerFirst(VersionThat) + LowerFirst(test) + OnTest)
                    : Within(match, opens, OnPaper(null, int.Parse(match.Groups["made"].Value, CultureInfo.InvariantCulture)));
            })
            : words;

        return drawn.Contains("(paper only)", StringComparison.Ordinal)
            ? Beside().Replace(drawn, match => !match.Value.Contains("(paper only)", StringComparison.Ordinal) ? match.Value
                : match.Groups["partner"].Success ? Within(match, match.Value[0] is 'T', Partner)
                : !match.Groups["kind"].Success ? match.Value
                : Within(match, match.Value[0] is 'T', match.Groups["kind"].Value == "a fixed 5" ? FixedFive(null) : Replaced(null, null)))
            : drawn;
    }

    // A name where the sentence puts it, its index after it.
    static string Within(Match match, bool opens, string name) => Placed(match, opens ? name : LowerFirst(name));

    static string Placed(Match match, string name) => name + (match.Groups["index"].Success ? ", on the " + match.Groups["index"].Value : string.Empty);

    static string LowerFirst(string words) => char.ToLowerInvariant(words[0]) + words[1..];

    [GeneratedRegex(@"\b[Tt]he (?:(?<partner>trained partner)(?:'s orders)?|AI stock picker)(?: \(paper only\))?(?: on the (?<index>S&P \d{3}))?(?:, (?<kind>its version|a fixed 5) under prompt [^\s|:,<]+)?(?: \(paper only\))?", RegexOptions.CultureInvariant)]
    private static partial Regex Beside();

    [GeneratedRegex(@"\b(?:[Vv]ersion|[Rr]evision) (?<made>\d+) of the AI stock picker(?: \(paper only\))?(?: on the (?<index>S&P \d{3}))?(?: \(paper only\))?", RegexOptions.CultureInvariant)]
    private static partial Regex Version();

    sealed class Scope(Action leave) : IDisposable
    {
        public void Dispose() => leave();
    }
}
