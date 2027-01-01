using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// A variant's name in Paper trading's words, worked once for every page and for the monthly run's stored cases: the setting
// it was registered to try, which is any it differs in but the plan where it differs in more, as a plain sentence.
// see: The Improvement loop names a setup's revision and its variants in Paper trading's words
public static class PaperNames
{
    // The one change a variant is named by.
    public static ChangeLine? NamedChange(PaperAccountView variant) => NamedChange(variant.Differences);

    public static ChangeLine? NamedChange(IReadOnlyList<ChangeLine> differences) =>
        differences.FirstOrDefault(change => change.Key != "hooks") ?? differences.FirstOrDefault();

    // A test by the name every page gives it, and one with no line of its own by its one change as a sentence, with what tells it from
    // another of its family named by the same one.
    // see: No two variants of a strategy are drawn under one name
    // see: Everything running lists each test as what its rule does and what the test does instead
    public static string VariantName(PaperAccountView variant) =>
        variant.Line?.Name ?? VariantName(variant.Differences, variant.Changes ?? variant.Name, variant.Apart);

    // The same name off what the variant states otherwise, or the words given where it states nothing otherwise.
    public static string VariantName(IReadOnlyList<ChangeLine> differences, string otherwise, string? apart)
    {
        var named = NamedChange(differences)?.Sentence ?? Capitalised(otherwise.Replace(" · ", "; ", StringComparison.Ordinal));

        return apart is not null && apart != named ? RuleSentences.Joined([named, apart]) : named;
    }

    // The settings a variant differs in beside the one it is named by.
    public static IReadOnlyList<ChangeLine> AlsoDiffers(PaperAccountView variant) =>
        NamedChange(variant) is { } named ? [.. variant.Differences.Where(change => !ReferenceEquals(change, named))] : [];

    static string Capitalised(string line) =>
        line.Length == 0 ? line : RuleWording.ScreenName(char.ToUpperInvariant(line[0]) + line[1..]);
}
