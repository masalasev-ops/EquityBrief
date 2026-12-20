using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.Judge;

// The name a page or a message draws a version of the AI stock picker under. The version skipping the stocks its own account
// holds is named for what it does, since its number would stand beside the running version's own; every other version keeps its
// number. The orders, checks and states stored for it stay under the name they were kept by. Which versions those are is handed
// in, an index's name and the version's number each, for the one request or run drawing them.
// see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
public static partial class PickerNames
{
    public const string Skipping = "AI picker, skipping stocks it holds";

    // A version trading on paper, by the number it was made under, which is counted apart from the running version's.
    // see: The picker's versions read as versions on every page, each account of the picker's by its one name
    public static string OnPaper(int made) => string.Create(CultureInfo.InvariantCulture, $"AI picker version {made}");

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

    // Words naming a version trading on paper, with its one name in the stored words' place: what it does where it skips the
    // stocks it holds, its number otherwise.
    public static string Drawn(string words) =>
        !words.Contains(" of the AI stock picker", StringComparison.Ordinal)
            ? words
            : Version().Replace(words, match => (Skips(match.Value) ? (match.Groups["open"].Value == "V" ? string.Empty : "the ") + Skipping : OnPaper(int.Parse(match.Groups["made"].Value, CultureInfo.InvariantCulture))) + match.Groups["on"].Value);

    [GeneratedRegex(@"\b(?:(?<open>[Vv])ersion|[Rr]evision) (?<made>\d+) of the AI stock picker(?<on>(?:(?: \(paper only\))? on the (?<index>S&P \d{3}))?)", RegexOptions.CultureInvariant)]
    private static partial Regex Version();

    sealed class Scope(Action leave) : IDisposable
    {
        public void Dispose() => leave();
    }
}
