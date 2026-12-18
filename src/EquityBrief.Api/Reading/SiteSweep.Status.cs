using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// A page of the Improvement loop says what it reads, when it was drawn and the decision due in one status line, and a list of the
// strategies holds each of them, one with nothing to show saying why.
// see: A loop page stands under one status line, and a list of strategies says why one holds nothing
public static partial class SiteSweep
{
    // What a page draws above its cards in more than one line, and each strategy a list leaves out without a word on why.
    public static IEnumerable<string> StatusApart(string html)
    {
        var lines = StatusLine().Matches(html);

        if (lines.Count > 1)
        {
            yield return $"it draws {lines.Count} status lines, where a page of the Improvement loop draws one";
        }

        var outside = lines.Count == 0 ? html : html.Remove(lines[0].Index, lines[0].Length);

        foreach (var kind in StatusPart().Matches(outside).Select(part => part.Groups["part"].Value).Distinct(StringComparer.Ordinal))
        {
            yield return $"it draws {PartWords(kind)} outside its status line, which holds it";
        }

        foreach (var list in StrategyList().Matches(html).Select(found => found.Groups["body"]))
        {
            var held = Regex.Matches(list.Value,"data-strategy=\"(?<key>[^\"]+)\"").Select(one => one.Groups["key"].Value).ToHashSet(StringComparer.Ordinal);
            var said = Regex.Matches(list.Value, "data-strategy=\"(?<key>[^\"]+)\"[^>]*\\bdata-empty-why=\"[^\"]+\"").Select(one => one.Groups["key"].Value).ToHashSet(StringComparer.Ordinal);
            var empty = Regex.Matches(list.Value, "data-strategy=\"(?<key>[^\"]+)\"[^>]*\\bdata-empty=\"true\"").Select(one => one.Groups["key"].Value);

            foreach (var key in EquityBrief.Core.Loop.LoopDecisions.LoopFamilies.Where(key => !held.Contains(key)))
            {
                yield return $"its list of strategies leaves out {StrategyNames.Of(key)} without saying why";
            }

            foreach (var key in empty.Where(key => !said.Contains(key)))
            {
                yield return $"its list of strategies draws {StrategyNames.Of(key)} with nothing and no word on why";
            }
        }
    }

    static string PartWords(string part) => part switch
    {
        "class=\"loop-monthly" => "the run it reads",
        "data-run-picker" => "the menu of runs",
        "class=\"loop-due" => "the decision due",
        _ => "when it was drawn",
    };

    // The status line holds no element of its own kind inside it, so it ends at its first closing division.
    [GeneratedRegex("<div[^>]*\\bdata-status-line\\b[^>]*>.*?</div>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex StatusLine();

    [GeneratedRegex("(?<part>class=\"loop-monthly|data-run-picker|class=\"loop-due|data-drawn-slot)", RegexOptions.CultureInvariant)]
    private static partial Regex StatusPart();

    // A list naming each strategy, by its mark, to the note that ends it; a strategy nothing holds stands in it marked empty with why.
    [GeneratedRegex("\\bdata-strategy-list\\b[^>]*>(?<body>.*?)" + StrategyListEnd, RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex StrategyList();

    public const string StrategyListEnd = EquityBrief.Web.Marks.MarkRenderer.StrategyListEnd;
}
