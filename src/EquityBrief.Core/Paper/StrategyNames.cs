using System.Text.RegularExpressions;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// The one name a reader meets for each strategy, on every page. The writers keep the words they store, which the order changes'
// accounts and the registered rules are matched by, and Read puts each of those words into its strategy's name as a page is sent.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
public static partial class StrategyNames
{
    // The trained partner, which holds no family's word of its own.
    public const string Partner = "partner";

    // The AI stock picker's early account, which picked from every index's stocks at once and is no index's version.
    // see: Each index's card names its running version and the night it began, and the picker's early account is The first picker
    public const string FirstPicker = "across";

    public static IReadOnlyList<(string Key, string Name)> All { get; } =
    [
        (SetupFamilies.Pullback, "Bounce in an uptrend"),
        (BreakoutRule.Name, "Breakout"),
        (DriftRule.Name, "Strong earnings"),
        (DipRule.Name, "Short-term dip"),
        (ImprovingRule.Name, "Fundamentals"),
        (HeavyweightRule.Name, "Sector heavyweights"),
        (QualityRule.Name, "Quality at a fair price"),
        (Partner, "Statistics only, no AI"),
        (FundamentalsRule.Name, "Fundamentals, the earlier rule"),
        (FirstPicker, "The first picker, all 1,500 stocks"),
    ];

    static readonly Dictionary<string, string> Named = new(All.ToDictionary(one => one.Key, one => one.Name), StringComparer.Ordinal)
    {
        // A variant of the pullback's starting point, named still for the picks it listed before.
        // see: The sector leaders are a variant of the pullback's starting point and not a family of their own
        [LeaderRule.Name] = All[0].Name,
    };

    // A strategy's name by the word the store keeps its family under, and any other word as it stands.
    public static string Of(string family) => Named.GetValueOrDefault(family) ?? family;

    // The name as an owner: "Breakout's", and "Sector heavyweights'" where it ends on an s.
    public static string Owning(string family) => Of(family) is var name && name.EndsWith('s') ? name + "'" : Of(family) + "'s";

    // Each word a page may draw for a strategy and the family it is of, the longer and the more particular first. Words in capitals
    // are labels and are put wherever they stand; a word in small letters is the strategy only where the sentence says so, since a
    // price pulls back and a share price drifts without any strategy.
    static readonly (string Words, string Family)[] Labels =
    [
        ("Pullbacks to support", SetupFamilies.Pullback),
        ("Breakouts to a new high", BreakoutRule.Name),
        ("Improving businesses in an uptrend", FundamentalsRule.Name),
        ("Short dips in an uptrend", DipRule.Name),
        ("Fundamentals first", FundamentalsRule.Name),
        ("Growing and profitable", FundamentalsRule.Name),
        ("Getting stronger as a business", ImprovingRule.Name),
        ("Leader of its sector", HeavyweightRule.Name),
        ("Strong business at a fair price", QualityRule.Name),
        ("Sector heavyweight", HeavyweightRule.Name),
        ("Earnings drift", DriftRule.Name),
        ("Sector leaders?", LeaderRule.Name),
        ("Pullbacks?", SetupFamilies.Pullback),
        ("The trained partner", Partner),
        ("the trained partner", Partner),
        ("The earlier version, version 1, across all 1,500 stocks", FirstPicker),
        ("Version 1, all 1,500 stocks", FirstPicker),
    ];

    // The words in small letters that name a strategy whatever stands beside them.
    static readonly (string Words, string Family)[] Anywhere =
    [
        ("short-term dips?", DipRule.Name),
        ("earnings drift", DriftRule.Name),
        ("sector heavyweights?", HeavyweightRule.Name),
        ("quality at a fair price", QualityRule.Name),
    ];

    // The words in small letters that name a strategy where the sentence says so, by the rules of Rules below.
    static readonly (string Words, string Family)[] InPlace =
    [
        ("pullbacks?", SetupFamilies.Pullback),
        ("breakouts?", BreakoutRule.Name),
        ("drift", DriftRule.Name),
        ("dip", DipRule.Name),
        ("heavyweights?", HeavyweightRule.Name),
        ("improving", ImprovingRule.Name),
        ("quality", QualityRule.Name),
        ("fundamentals", ImprovingRule.Name),
    ];

    [GeneratedRegex("New high|Improving businesses|Short dips|Growing and|Getting stronger|Leader of|Strong business|[Pp]ullback|[Bb]reakout|[Dd]rift|[Dd]ip\\b|[Hh]eavyweight|improving|[Qq]uality|[Ff]undamentals|[Ss]hort-term|Sector leader|trained partner|ersion 1, a|s's\\b|(?:ersion|evision) \\d+ of the AI|under prompt", RegexOptions.CultureInvariant)]
    private static partial Regex Any();

    [GeneratedRegex("pullback|breakout|drift|dip", RegexOptions.CultureInvariant)]
    private static partial Regex SwingWord();

    static readonly Func<string, string>[] Rules = [.. Built()];

    // A page's words with each strategy in its one name.
    public static string Read(string text) => !Any().IsMatch(text) ? text : Rules.Aggregate(text, (read, rule) => rule(read));

    static IEnumerable<Func<string, string>> Built()
    {
        const string Before = @"(?<![\w'’-])";
        const string Alone = Before + "(?<!Sector |Short-term )";
        const string After = @"(?![\w-])";
        const string Article = @"(?:(?:[Tt]he|[Aa]n?) )?";

        static Func<string, string> Put(string pattern, Func<Match, string> words)
        {
            var found = new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled);

            return text => found.Replace(text, match => words(match));
        }

        // "New high" is the breakout's old label where it stands alone, opens a label or names who traded, and a price's own new
        // high everywhere else.
        yield return Put(@"(?:(?<=^\s*)|(?<=· )|(?<=== )|(?<=\()|(?<= by )|(?<=, ))New high(?='s\b|\s*$| on the S&P|\)| \(|,| revision)", _ => Of(BreakoutRule.Name));

        // Three or more of the swing strategies' words in one list, each put and the list's article gone.
        yield return Put(
            Before + @"(?:[Tt]he )?(?:(?:pullback|breakout|drift|dip), )+(?:pullback|breakout|drift|dip) and (?:the )?(?:pullback|breakout|drift|dip)" + After,
            match => SwingWord().Replace(Regex.Replace(match.Value, @"\b[Tt]he ", string.Empty, RegexOptions.CultureInvariant), word => Of(word.Value)));

        // One of the AI stock picker's versions trading on paper, whose rows keep "version 1 of the AI stock picker".
        // see: The picker's versions read as versions on every page, each account of the picker's by its one name
        yield return Judge.PickerNames.Drawn;

        foreach (var (words, family) in Labels)
        {
            yield return Put(Before + words + @"(?<own>'s?(?!\w))?" + After, match => match.Groups["own"].Success ? Owning(family) : Of(family));
        }

        foreach (var (words, family) in Anywhere)
        {
            // The rule's own words keep their article, "the sector heavyweights rule", and every other sentence takes the name alone.
            yield return Put(Before + words + @"(?= (?:rules?|family|families|setups?|revisions?|variants?|trade)\b)", _ => Of(family));
            yield return Put(Before + Article + words + @"(?:\(s\))?(?<own>'s?(?!\w))?" + After, match => match.Groups["own"].Success ? Owning(family) : Of(family));
        }

        foreach (var (words, family) in InPlace)
        {
            var name = Of(family);
            var swings = family is SetupFamilies.Pullback or BreakoutRule.Name or DriftRule.Name or DipRule.Name;

            // A cell holding the word alone, a run's own line naming an index and the strategy on it, and a list of strategies.
            if (swings || family == HeavyweightRule.Name)
            {
                yield return Put(@"^\s*" + words + @"\s*$", _ => name);
            }

            yield return Put(@"(?<=(?:GSPC|MID|SML) )" + words + @"(?=[,:;])", _ => name);
            yield return Put(@"(?:(?<=^\s*)|(?<=; ))" + words + @"(?=: \d)", _ => name);

            // A run's own list of the plans it names, "dip CVX, pullback FLT".
            yield return Put(@"(?<=[:,] )" + words + @"(?= [A-Z][A-Z.]{0,5}(?:[,;]|\s*$))", _ => name);

            yield return Put(Alone + @"(?<the>[Tt]he )?" + words + @"(?= (?:rules?|family|families|setups?|revisions?|variants?|survivors?|picks|trades?|at the setting)\b)", match => match.Groups["the"].Value + name);
            // A test that waits for a dip waits for a price.
            yield return Put(Before + @"(?<said>(?:[Ww]hy|[Pp]ick of|[Ss]hort of|(?<![Ww]aits )for|from|by|of the \d+) )(?:the|an?) " + words + @"(?= (?:picked|on|the|found|family|and)\b|[.,;:)]|\s*$)", match => match.Groups["said"].Value + name);

            if (swings)
            {
                yield return Put(Before + @"by " + words + @"(?=[.,;)]|\s*$| on \d)", _ => "by " + name);
                yield return Put(Before + @"the " + words + @"(?= and the (?:pullback|breakout|drift|dip)\b| read at their\b| in the top \d| and the two holdings setups\b)", _ => name);
            }

            yield return Put(Before + @"(?:[Tt]he|[Aa]n?) (?<!Sector |Short-term )" + words + @"(?= (?:picked|made|bought|placed|listed|passed|carried|sells?|found|uses|could|froze|began|reads)\b)", _ => name);
            yield return Put(Before + Article + @"(?<!Sector |Short-term )" + words + @"(?:'s|(?<=s)')(?=\.| (?!dry-up\b|depth\b|low\b|high\b))", _ => Owning(family));
        }

        // A name ending on an s owns with the mark alone, where a page wrote an s after it.
        foreach (var (family, name) in All.Where(one => one.Name.EndsWith('s')))
        {
            yield return Put(Before + Regex.Escape(name) + @"'s(?!\w)", _ => Owning(family));
        }
    }
}
