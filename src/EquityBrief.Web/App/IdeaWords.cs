using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Ledger;

namespace EquityBrief.Web.App;

// An idea as the Improvement loop's pages say it: its stored words with every reading named in plain words and each band of
// tenths said as the top, the bottom or a span of them, its grammar line kept beneath in a closed "As tested" line, and the
// tester's chance that its result is luck said in words beside the bar it had to clear. The stored rows are not touched.
// see: Every idea on the Improvement loop's pages is said in plain words first, its readings named plainly and its grammar line kept as tested
public static partial class IdeaWords
{
    // The words a reading's name is followed or led by where the idea's words name it, so a reading whose column is an
    // ordinary word, profit or strength, is named only where it stands as a reading.
    static readonly string[] After = [" in its ", " between its ", " highest", " lowest", " above tenth", " below tenth", " between tenth", " first", " with weight"];

    [GeneratedRegex(@"\b[a-z][a-z0-9]*(?:_[a-z0-9]+)*\b")]
    private static partial Regex Word();

    [GeneratedRegex(@"\bin its (highest|lowest) (\d+) tenths\b")]
    private static partial Regex Band();

    [GeneratedRegex(@"\bbetween its (\d+(?:st|nd|rd|th)) and (\d+(?:st|nd|rd|th)) tenths\b")]
    private static partial Regex Between();

    // The fingerprint the tester stores after a fitted score's name, which tells two fits apart and says nothing to a reader.
    [GeneratedRegex(@" (?=[0-9a-f]*[0-9])[0-9a-f]{16}\b")]
    private static partial Regex Fingerprint();

    // A change's stored words without the code the tester keeps after a fitted score's name.
    // see: No page draws a code of twelve or more hexadecimal characters outside a field that copies it, and the sweep fails one that does
    public static string WithoutCode(string words) => Fingerprint().Replace(words, string.Empty);

    [GeneratedRegex(@"\b[Rr]eached 1 in ([\d,]+), the bar 1 in ([\d,]+)\.?")]
    private static partial Regex Reached();

    // A reading's plain name inside a sentence: its first letter lowered unless the name opens on a capital pair, RSI or VIX.
    public static string Named(string column) =>
        column == Core.Loop.IdeaGrammar.Crowding ? "how its past reports crowded its trading"
        : Core.Loop.IdeaGrammar.RecipeOf(column) is { } recipe ? "recipe " + recipe.ToString(CultureInfo.InvariantCulture)
        : ReadingNames.Plain.TryGetValue(column, out var name) ? (name.Length > 1 && char.IsUpper(name[1]) ? name : char.ToLowerInvariant(name[0]) + name[1..])
        : column;

    static bool IsReading(string column) =>
        ReadingNames.Plain.ContainsKey(column) || column == Core.Loop.IdeaGrammar.Crowding || Core.Loop.IdeaGrammar.RecipeOf(column) is not null;

    // Words an idea's grammar wrote, with each reading named plainly and its bands of tenths said plainly.
    public static string Plain(string words)
    {
        words = WithoutCode(words);

        var named = Word().Replace(words, match =>
        {
            if (!IsReading(match.Value))
            {
                return match.Value;
            }

            var rest = words[(match.Index + match.Length)..];
            var before = words[..match.Index];

            return match.Value.Contains('_', StringComparison.Ordinal) || After.Any(one => rest.StartsWith(one, StringComparison.Ordinal)) || before.EndsWith("by ", StringComparison.Ordinal)
                ? Named(match.Value)
                : match.Value;
        });

        named = Band().Replace(named, match => $"in the {(match.Groups[1].Value == "highest" ? "top" : "bottom")} {match.Groups[2].Value} tenths of the index");

        return Between().Replace(named, match => $"between the {match.Groups[1].Value} and {match.Groups[2].Value} tenths of the index");
    }

    [GeneratedRegex(@"\b[a-z]+=-?\d+(?:\.\d+)?(?:\|[a-z]+=-?\d+(?:\.\d+)?)+")]
    private static partial Regex DipKey();

    // A dip change's key as the monthly run stores it, each dial at its level and the market setting by its place among the
    // index's levels, said in the words a dip rule's name carries; a key naming a dial the dip does not read, or a market place
    // the index does not hold, is left as it stands. A fitted score's name goes without the code the tester stores after it.
    // see: Every idea on the Improvement loop's pages is said in plain words first, its readings named plainly and its grammar line kept as tested
    public static string DipKeys(string words, string? index) => DipKey().Replace(WithoutCode(words), match =>
    {
        var dials = new Dictionary<string, double>(StringComparer.Ordinal);

        foreach (var pair in match.Value.Split('|'))
        {
            var parts = pair.Split('=');
            dials[parts[0] == Core.Candidates.DipCandidate.SellParameterBefore ? Core.Candidates.DipCandidate.SellParameter : parts[0]] = double.Parse(parts[1], CultureInfo.InvariantCulture);
        }

        string[] read = [Core.Candidates.DipCandidate.DropParameter, Core.Candidates.DipCandidate.TrendParameter, Core.Candidates.DipCandidate.SellParameter, Core.Candidates.DipCandidate.LimitParameter, Core.Candidates.DipCandidate.StopParameter, Core.Candidates.DipCandidate.MarketParameter, Core.Candidates.DipCandidate.VolumeParameter];
        var levels = index is null ? [] : Core.Families.DipRule.MarketLevels(index);

        if (dials.Keys.Any(dial => !read.Contains(dial)) || read[..^1].Any(dial => !dials.ContainsKey(dial))
            || dials[Core.Candidates.DipCandidate.MarketParameter] is var place && (place < 0 || place >= levels.Count || place != Math.Floor(place)))
        {
            return match.Value;
        }

        var setting = Core.Families.DipRule.SettingOf(
            dials[Core.Candidates.DipCandidate.DropParameter],
            dials[Core.Candidates.DipCandidate.TrendParameter],
            (int)dials[Core.Candidates.DipCandidate.SellParameter],
            (int)dials[Core.Candidates.DipCandidate.LimitParameter],
            dials[Core.Candidates.DipCandidate.StopParameter],
            levels[(int)place].Key,
            dials.GetValueOrDefault(Core.Candidates.DipCandidate.VolumeParameter));

        return string.Join(
            ", ",
            [
                setting.FallMoves is { } fall ? string.Create(CultureInfo.InvariantCulture, $"a fall of {fall:0.##} moves") : string.Create(CultureInfo.InvariantCulture, $"the RSI under {setting.RsiUnder:0.##}"),
                .. setting.VolumeUnder is { } volume ? [string.Create(CultureInfo.InvariantCulture, $"its volume under {volume:0.##} times")] : Array.Empty<string>(),
                setting.FiftyOverLong ? "the 50-day above the 200-day" : "above its 200-day",
                setting.ExitRsiAbove is { } rsi ? string.Create(CultureInfo.InvariantCulture, $"sold on the RSI over {rsi}") : setting.ExitOnUpClose ? "sold on an up close" : string.Create(CultureInfo.InvariantCulture, $"sold over its {setting.ExitAverage}-day average"),
                string.Create(CultureInfo.InvariantCulture, $"{setting.TimeLimit} days at most"),
                string.Create(CultureInfo.InvariantCulture, $"its stop {setting.StopMoves:0.##} moves under"),
                setting.Market == Core.Families.DipRule.MarketOff ? "the market setting off" : levels[(int)place].Words,
            ]);
    });

    // The chance the tester read that a result is luck, against the bar it had to clear, in words.
    public static string Luck(double adjusted, double bar)
    {
        var odds = adjusted > 0 ? Math.Round(1 / adjusted) : double.PositiveInfinity;
        var needed = Math.Round(1 / bar).ToString("#,0", CultureInfo.InvariantCulture);
        var said = odds <= 2 ? "Its result could easily be luck (about even odds)"
            : odds <= 20 ? string.Create(CultureInfo.InvariantCulture, $"Its result could well be luck (about 1 in {odds:#,0})")
            : string.Create(CultureInfo.InvariantCulture, $"Its result is unlikely to be luck (about 1 in {odds:#,0})");

        return $"{said}; it needed odds under 1 in {needed}.";
    }

    // A verdict's why with its "reached 1 in a, the bar 1 in b" said as the chance of luck in words.
    public static string Why(string why) =>
        Reached().Replace(why, match =>
            double.TryParse(match.Groups[1].Value.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.Float, CultureInfo.InvariantCulture, out var reached) && reached > 0
            && double.TryParse(match.Groups[2].Value.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.Float, CultureInfo.InvariantCulture, out var bar) && bar > 0
                ? Luck(1 / reached, 1 / bar)
                : match.Value);

    // A grammar line said in plain words: a setup's idea, a ranked group's or the AI stock picker's, the line itself where none
    // of the three grammars reads it.
    public static string OfLine(string line) =>
        Plain(line.StartsWith(Core.Loop.BookGrammar.Family + " ", StringComparison.Ordinal) && Core.Loop.BookGrammar.Parse(line).Line is { } book ? book.Words
            : Core.Loop.IdeaGrammar.Parse(line).Line is { } idea ? idea.Words
            : Core.Loop.PickerRules.Parse(line).Rule is { } rule ? rule.Words
            : line);

    [GeneratedRegex(@"\brank\(([a-z][a-z0-9_]*),\s*index\)")]
    private static partial Regex Ranked();

    // A grammar or recipe line as drawn on a page: its shape kept as the tester read it, each reading it names by its plain
    // name and a rank among the index's stocks in words, so no page draws a name the code keeps.
    // see: Every idea on the Improvement loop's pages is said in plain words first, its readings named plainly and its grammar line kept as tested
    public static string NamesPlain(string line)
    {
        var ranked = Ranked().Replace(line, match => $"[{Named(match.Groups[1].Value).Replace('_', ' ')}, ranked among the index's stocks]");

        return Word().Replace(ranked, match => IsReading(match.Value) && !InTakeProfit(ranked, match) ? "[" + Named(match.Value) + "]" : match.Value);
    }

    // Whether a word is the second of a plan's "take profit", which is the sale and not the reading of the company's profit.
    static bool InTakeProfit(string line, Match match) =>
        match.Value == "profit" && line.AsSpan(0, match.Index).TrimEnd().EndsWith("take", StringComparison.OrdinalIgnoreCase);

    // An idea's words as its settings, each a piece of its own in the order the words give them, with nothing left out: the
    // words parted where a comma or a full stop ends a setting, and each put into the reader's words.
    public static IReadOnlyList<string> Chips(string words) =>
        [.. SettingEnds().Split(EquityBrief.Web.Marks.ReaderText.Words(words).Trim().TrimEnd('.')).Select(one => one.Trim()).Where(one => one.Length > 0).Select(one => char.ToUpperInvariant(one[0]) + one[1..])];

    [GeneratedRegex(@"(?:,|\.)\s+")]
    private static partial Regex SettingEnds();

    // The grammar line beneath an idea's words, closed, as the tester read it.
    public static string AsTested(string codeElement) =>
        $"<details class=\"idea-tested\" data-as-tested><summary>As tested</summary>{codeElement}</details>";
}
