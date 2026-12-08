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

        return Word().Replace(ranked, match => IsReading(match.Value) ? "[" + Named(match.Value) + "]" : match.Value);
    }

    // The grammar line beneath an idea's words, closed, as the tester read it.
    public static string AsTested(string codeElement) =>
        $"<details class=\"idea-tested\" data-as-tested><summary>As tested</summary>{codeElement}</details>";
}
