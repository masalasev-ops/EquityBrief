using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// One test of a strategy as every page names it: what it is called, what its strategy does, what the test does instead, what that
// moves and how many things it changes. Each word is worked from the settings the two registrations state.
// see: Everything running lists each test as what its rule does and what the test does instead
public sealed record TestLine(string Name, string Rule, string Test, string Effect, int Changes)
{
    public const string MoreThanOne = "Changes more than one thing";

    public bool ChangesMore => Changes > 1;

    // Each side as the things it says, in turn.
    public IReadOnlyList<string> RuleSays => Rule.Split(". ");

    public IReadOnlyList<string> TestSays => Test.Split(". ");

    // The second side with each thing said whole, which two tests of one name are told apart by, since a line's own words are shorter
    // where one thing alone is moved.
    public string? Whole { get; init; }

    public IReadOnlyList<string> SaysWhole => (Whole ?? Test).Split(". ");
}

// A strategy's settings, or a test's, as its registration states them: the chips its card draws and the parameters themselves.
public sealed record TestSettings(IReadOnlyList<RuleChip> Chips, IReadOnlyDictionary<string, double> Parameters)
{
    public string? Chip(string key) => Chips.FirstOrDefault(chip => chip.Key == key)?.Words;
}

// The words a test is told in, worked from its settings beside its strategy's, so a test added, changed or stopped is said anew
// wherever it is drawn with no line written for it.
// see: Everything running lists each test as what its rule does and what the test does instead
public static partial class TestWords
{
    public const string More = "More buys";

    public const string Fewer = "Fewer buys";

    public const string Smaller = "Fewer or smaller buys";

    public const string Buys = "Buys differently";

    public const string Sells = "Sells differently";

    public const string Order = "Different order";

    public const string Nothing = "Nothing";

    // What a page draws where no words are written for a setting, which the checks find.
    public const string NoWords = "A setting with no words written for it";

    // A test whose rule came to run at the test's own settings.
    public static TestLine SameAsItsRule { get; } = new("Same settings as the rule", "Its own settings", "The same settings, so it tests nothing now", Nothing, 0);

    const string Unchecked = "Doesn't check this";

    const string AnyMarket = "Buys in any market";

    const string OwnRanking = "Buys in its own ranking";

    // One thing a test changes: the setting, the name a test of it alone has, the two sentences and what it moves.
    sealed record Part(string Key, string Name, string Rule, string Test, string Effect)
    {
        // How the second sentence reads where it stands behind another change, none where it stands as a sentence of its own.
        public string? Behind { get; init; }

        // The second sentence whole, where it stands beside another change and its short form would not say of what.
        public string? Whole { get; init; }

        // How many things the part is: more than one for one that changes several in one setting, and none for one that moves nothing.
        public int Counts { get; init; } = 1;
    }

    // A test's line beside its strategy: one change as its own words, more than one as each in turn, the one the test is registered to
    // try first. None where the two state the same.
    public static TestLine? Of(string family, TestSettings rule, TestSettings test, string? first = null)
    {
        Part[] parts = [.. Parts(family, rule, test).OrderBy(part => part.Key == first ? 0 : 1)];

        if (parts.Length == 0)
        {
            return null;
        }

        var changes = parts.Sum(part => part.Counts);
        Part[] moved = [.. parts.Where(part => part.Counts > 0)];

        if (parts.Length == 1 || moved.Length == 0)
        {
            return new TestLine(parts[0].Name, parts[0].Rule, parts[0].Test, parts[0].Effect, changes) { Whole = Whole(parts[0]) };
        }

        var opens = moved[0];

        return new TestLine(
            Name(family, moved),
            string.Join(". ", moved.Where(part => part.Behind is null || ReferenceEquals(part, opens)).Select(part => part.Rule)),
            moved.Skip(1).Aggregate(moved.Length > 1 && opens.Behind is null && moved.Skip(1).Any(part => part.Behind is null) ? Whole(opens) : opens.Test, (said, part) => said + (part.Behind is { } behind ? ", and " + behind : ". " + Whole(part))),
            Effect(moved),
            changes)
        {
            Whole = string.Join(". ", moved.Select(Whole)),
        };
    }

    static string Whole(Part part) => part.Whole ?? part.Test;

    // The tests of one strategy on one index, two named alike told apart by what each does that the others do not. One that does nothing
    // the others don't keeps the name as it is, and two or more such are told by their place.
    // see: No two variants of a strategy are drawn under one name
    public static IReadOnlyList<TestLine?> ToldApart(IReadOnlyList<TestLine?> lines)
    {
        var named = lines.ToArray();

        foreach (var alike in lines.OfType<TestLine>().GroupBy(line => line.Name, StringComparer.Ordinal).Where(group => group.Count() > 1).ToArray())
        {
            string? Own(TestLine line) => line.SaysWhole.FirstOrDefault(one => alike.Count(other => other.SaysWhole.Contains(one, StringComparer.Ordinal)) == 1);

            var (place, plain) = (0, alike.Count(line => Own(line) is null) == 1);

            for (var at = 0; at < named.Length; at++)
            {
                if (lines[at] is not { } line || line.Name != alike.Key)
                {
                    continue;
                }

                place++;

                named[at] = Own(line) is { } own ? line with { Name = line.Name + ": " + LowerFirst(own) }
                    : plain ? line
                    : line with { Name = FormattableString.Invariant($"{line.Name}: number {place}") };
            }
        }

        return named;
    }

    // Two changes named together where the pair has a name of its own, else the first's.
    static string Name(string family, IReadOnlyList<Part> parts)
    {
        bool Has(string name) => parts.Any(part => part.Name == name);

        return Has(OneYearHigh) && Has(LessQuiet) ? "One-year high, less quiet"
            : family == SetupFamilies.Pullback && Has(FurtherStop) && Has(AnySupport) ? "Accepts more kinds of support"
            : parts[0].Name;
    }

    // What several changes move together: the first's word, and where one buys more and another fewer, that it buys differently.
    static string Effect(IReadOnlyList<Part> parts) =>
        parts.Any(part => part.Effect == More) && parts.Any(part => part.Effect is Fewer or Smaller) ? Buys : parts[0].Effect;

    static IEnumerable<Part> Parts(string family, TestSettings rule, TestSettings test)
    {
        var (own, tried) = (HooksOf(rule), HooksOf(test));
        var older = own.Plan is not null && tried.Plan is null;

        foreach (var key in test.Chips.Concat(rule.Chips).Select(chip => chip.Key).Where(key => key != "hooks").Distinct(StringComparer.Ordinal))
        {
            // A window made wider stands beside the window it is read in place of, which the side without it still states.
            var plain = key == "wideWindow" ? "windowSessions" : key;
            var (stated, instead) = (rule.Chip(key) ?? rule.Chip(plain), test.Chip(key) ?? test.Chip(plain));

            // The older plan's own levels are said with the plan the test leaves out.
            if (stated == instead || (key == "trade" && older))
            {
                continue;
            }

            yield return Setting(family, key, stated, instead, own, tried) ?? new Part(key, NoWords, NoWords, NoWords, Buys);
        }

        foreach (var part in Hooks(family, rule, test, own, tried))
        {
            yield return part;
        }
    }

    static RuleHooks HooksOf(TestSettings settings)
    {
        try
        {
            return RuleHooks.Of(settings.Parameters);
        }
        catch (ArgumentException)
        {
            return RuleHooks.Off;
        }
    }

    // The market check as a sentence, off either of the two settings that state one.
    static string MarketWords(TestSettings settings) => MarketWords(settings.Chip("market") ?? settings.Chip("largeBreadth"));

    static string MarketWords(string? words)
    {
        var read = MarketRead(words);
        var whose = read.Large ? "the S&P 500's" : "the index's";

        return read.Off ? AnyMarket : $"Buys only while {(read.Share is { } share ? Figure(share) + "%" : "enough")} of {whose} stocks are above their 200-day average";
    }

    static (bool Off, double? Share, bool Large) MarketRead(string? words) =>
        words is null || words.Contains("market check off", StringComparison.Ordinal)
            ? (true, null, false)
            : (false, Numbers(words.Replace("S&P 500", string.Empty, StringComparison.Ordinal)) is { Count: > 0 } read ? read[0] : null, words.Contains("S&P 500", StringComparison.Ordinal));

    static string Moves(double? count) => count == 1 ? "1 normal day's move" : $"{Figure(count)} normal days' moves";

    static string Days(double? count) => $"{Figure(count)} trading {(count == 1 ? "day" : "days")}";

    static string Figure(double? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;

    static string UpperFirst(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    static string LowerFirst(string words) => words.Length == 0 ? words : char.ToLowerInvariant(words[0]) + words[1..];

    static IReadOnlyList<double> Numbers(string? words) =>
        words is null ? [] : [.. Regex.Matches(words, @"(?<![0-9A-Za-z.])[0-9]+(?:\.[0-9]+)?").Select(one => double.Parse(one.Value, CultureInfo.InvariantCulture))];
}
