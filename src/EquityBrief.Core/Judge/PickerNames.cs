using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.Judge;

// The one list of the names a page or a message draws the AI stock picker's accounts under. The running version says since when
// and is never marked paper only; each version kept beside it says what it is there to test. The version skipping the stocks its
// own account holds is named for what it does, since its number would stand beside the running version's own; every other keeps
// its number. The orders, checks and states stored for an account stay under the name they were kept by. Which versions skip is
// handed in, an index's name and the version's number each, for the one request or run drawing them.
// see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
// see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
public static partial class PickerNames
{
    public const string Running = "The AI stock picker";

    const string ToCompare = ", kept on paper to compare";

    const string OnTest = ", a test on paper";

    public const string Skipping = "Skipping stocks it holds" + OnTest;

    public const string Partner = PartnerPicks.AccountName + ToCompare;

    // The running version, by its number and the night it began, each where it is known.
    public static string RunningAs(string? version, DateOnly? since) =>
        Running
        + (version is { Length: > 0 } ? ", " + char.ToLowerInvariant(version[0]) + version[1..] : string.Empty)
        + (since is { } from ? string.Create(CultureInfo.InvariantCulture, $", running since {from:d MMM}") : string.Empty);

    // A version trading on paper, by the number it was made under, which is counted apart from the running version's.
    // see: The picker's versions read as versions on every page, each account of the picker's by its one name
    public static string OnPaper(int made) => string.Create(CultureInfo.InvariantCulture, $"Version {made}{ToCompare}");

    // A version the running one was made from, as the running one: its number, or what it does.
    public static string Short(string indexName, int made) =>
        Skips(indexName, made) ? "The version skipping stocks it holds" : string.Create(CultureInfo.InvariantCulture, $"Version {made}");

    // The running version's variant taking five picks a night.
    public static string FixedFive(int? version) =>
        (version is { } number ? string.Create(CultureInfo.InvariantCulture, $"Version {number}'s fixed-5 variant") : "The running version's fixed-5 variant") + OnTest;

    // A version the running one took the place of, which picks no more and whose trades run to their ends.
    public static string Replaced(int? version, int? by) =>
        (version is { } number ? string.Create(CultureInfo.InvariantCulture, $"Version {number}") : "An earlier version")
        + (by is { } next ? string.Create(CultureInfo.InvariantCulture, $", replaced by version {next}") : ", replaced");

    static readonly AsyncLocal<IReadOnlySet<(string Index, int Made)>?> Held = new();

    public static IDisposable Use(IReadOnlySet<(string Index, int Made)> skipping)
    {
        var before = Held.Value;

        Held.Value = skipping;

        return new Scope(() => Held.Value = before);
    }

    public static bool Skips(string indexName, int made) => Held.Value?.Contains((indexName, made)) == true;

    // The same read off who placed an order, as it is stored.
    public static bool Skips(string who) =>
        Version().Match(who) is { Success: true } named && Skips(named.Groups["index"].Value, int.Parse(named.Groups["made"].Value, CultureInfo.InvariantCulture));

    // Words naming an account kept on paper beside the running version, with its one name in the stored words' place: what a
    // version made from another does where it skips the stocks it holds and its number otherwise, and where the words name no
    // number, the account's name without one.
    public static string Drawn(string words)
    {
        var drawn = words.Contains(" of the AI stock picker", StringComparison.Ordinal)
            ? Version().Replace(words, match => Within(match, match.Value[0] is 'V' or 'R', Skips(match.Value) ? Skipping : OnPaper(int.Parse(match.Groups["made"].Value, CultureInfo.InvariantCulture))))
            : words;

        return drawn.Contains("(paper only)", StringComparison.Ordinal)
            ? Beside().Replace(drawn, match => !match.Value.Contains("(paper only)", StringComparison.Ordinal) ? match.Value
                : match.Groups["partner"].Success ? Within(match, match.Value[0] is 'T', Partner)
                : !match.Groups["kind"].Success ? match.Value
                : Within(match, match.Value[0] is 'T', match.Groups["kind"].Value == "a fixed 5" ? FixedFive(null) : Replaced(null, null)))
            : drawn;
    }

    // A name where the sentence puts it, its index after it.
    static string Within(Match match, bool opens, string name) =>
        (opens ? name : (name == Skipping ? "the version " : string.Empty) + char.ToLowerInvariant(name[0]) + name[1..])
        + (match.Groups["index"].Success ? ", on the " + match.Groups["index"].Value : string.Empty);

    [GeneratedRegex(@"\b[Tt]he (?:(?<partner>trained partner)(?:'s orders)?|AI stock picker)(?: \(paper only\))?(?: on the (?<index>S&P \d{3}))?(?:, (?<kind>its version|a fixed 5) under prompt [^\s|:,<]+)?(?: \(paper only\))?", RegexOptions.CultureInvariant)]
    private static partial Regex Beside();

    [GeneratedRegex(@"\b(?:[Vv]ersion|[Rr]evision) (?<made>\d+) of the AI stock picker(?: \(paper only\))?(?: on the (?<index>S&P \d{3}))?(?: \(paper only\))?", RegexOptions.CultureInvariant)]
    private static partial Regex Version();

    sealed class Scope(Action leave) : IDisposable
    {
        public void Dispose() => leave();
    }
}
