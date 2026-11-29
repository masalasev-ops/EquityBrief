using EquityBrief.Core.Judge;

namespace EquityBrief.Core.Loop;

// A rule the AI stock picker writes for one index: every member of the index each night, at most three bands of a reading's
// tenths, a reading it ranks the stocks they keep by, highest or lowest first, and one plan of its own menu.
public sealed record PickerRule(string Index, IReadOnlyList<IdeaCondition> Conditions, string Ranking, bool Highest, string Hold, string Shape)
{
    // The one spelling of the rule, its parts in the grammar's order and its conditions by reading.
    public string Canonical => string.Join(IdeaGrammar.Separator, Parts());

    public IEnumerable<string> Parts()
    {
        yield return FormattableString.Invariant($"event {PickerRules.Event}({IdeaGrammar.WordOf(Index)})");

        foreach (var condition in Conditions.OrderBy(one => one.Reading, StringComparer.Ordinal))
        {
            yield return condition.Line;
        }

        yield return FormattableString.Invariant($"rank by {Ranking} {(Highest ? "highest" : "lowest")}");
        yield return "hold " + Hold;
        yield return "take profit " + Shape;
    }

    // The rule in plain words.
    public string Words
    {
        get
        {
            var only = Conditions.Count == 0 ? string.Empty : ", only where " + string.Join(" and ", Conditions.OrderBy(one => one.Reading, StringComparer.Ordinal).Select(one => one.Words));

            return FormattableString.Invariant($"Every member of the {IdeaGrammar.IndexWords(Index)} each night{only}, ranked by {Ranking} {(Highest ? "highest" : "lowest")} first, the best quarter of them bought, rounded up and at most {PickerRules.MostPicks}, at the next open, held {Hold} with {Shape}.");
        }
    }
}

// The rules the AI stock picker writes for each index, on the operator's order of 2026-11-21 and their amendment of
// 2026-11-22: a line of the grammar over a new event, every member of an index each night, read and refused as the grammar
// reads a line; at most 3 an index a run; a copy of a rule running on paper, one of its variants with one setting changed and
// a line the notebook holds refused with the reason; each tested on its own index alone, picking as it will be traded, the
// best quarter of the stocks it qualifies each night, rounded up and at most 5, by its own ranking.
// see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
public static class PickerRules
{
    public const string Event = "every";

    // The family the notebook and the tester read a picker's rule under, which names no setup.
    public const string Family = "every member";

    // The notebook's source for every rule the picker writes.
    public const string Source = "the picker";

    // The most rules an index takes from one run, and the most stocks a rule buys a night.
    public const int MostAnIndex = 3;

    public const int MostPicks = 5;

    // The closed trades from 2019 a rule needs before it can pass.
    public const int ClosedTrades = 50;

    // How many of the stocks a rule qualifies on a night it buys: the best quarter, rounded up, at most 5.
    public static int Picks(int qualified) => qualified <= 0 ? 0 : Math.Min(MostPicks, (qualified + 3) / 4);

    public const string RankedFinding = "ranked";

    public const string GridFinding = "grid";

    // The partner's findings a rule's line reads, worked by code from the line: each reading it bands or ranks by that the
    // partner ranked among the readings that mattered most, with its rank, and each grid the partner wrote whose two readings the
    // line both reads; each finding "ranked:reading:rank" or "grid:reading:reading", in the partner's order, joined by a
    // semicolon, and empty where it reads none of them.
    // see: Each of the picker's own rules records the partner findings its line reads, worked by code from the line
    public static string Findings(PickerRule rule, IReadOnlyList<string> ranked, IReadOnlyList<(string First, string Second)> grids)
    {
        var reads = rule.Conditions.Select(condition => condition.Reading).Append(rule.Ranking).ToHashSet(StringComparer.Ordinal);

        return string.Join(
            ";",
            [
                .. ranked.Select((reading, at) => (reading, at)).Where(one => reads.Contains(one.reading)).Select(one => FormattableString.Invariant($"{RankedFinding}:{one.reading}:{one.at + 1}")),
                .. grids.Where(grid => reads.Contains(grid.First) && reads.Contains(grid.Second)).Select(grid => $"{GridFinding}:{grid.First}:{grid.Second}"),
            ]);
    }

    // A line read into a rule, or the reason it is refused. Its parts may come in any order, separated by the middle dot or a
    // semicolon, in any case and spacing.
    public static (PickerRule? Rule, string? Refused) Parse(string text)
    {
        var parts = text.Replace(';', '·').Split('·', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => string.Join(' ', part.Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .Where(part => part.Length > 0)
            .ToArray();

        string? index = null, ranking = null, hold = null, shape = null;
        var highest = false;
        var conditions = new List<IdeaCondition>();

        foreach (var part in parts)
        {
            var lower = part.ToLowerInvariant();
            var words = lower.Split(' ');

            switch (words[0])
            {
                case "event" when index is null:
                    if (words.Length != 2 || !words[1].StartsWith(Event + "(", StringComparison.Ordinal) || !words[1].EndsWith(')')
                        || !IdeaGrammar.Indices.Contains(words[1][(Event.Length + 1)..^1]))
                    {
                        return (null, $"the event is every member of 500, 400 or 600: \"{part}\"");
                    }

                    index = IdeaGrammar.CodeOf(words[1][(Event.Length + 1)..^1]);
                    break;

                case "if":
                {
                    if (IdeaGrammar.ConditionOf(words) is not { } condition)
                    {
                        return (null, $"a condition is a catalogue reading above, below or between tenths 1 to {IdeaGrammar.Tenths}: \"{part}\"");
                    }

                    if (conditions.Any(one => one.Reading == condition.Reading))
                    {
                        return (null, $"two conditions read {condition.Reading}; a band of its tenths is one condition: \"{part}\"");
                    }

                    conditions.Add(condition);
                    break;
                }

                case "rank" when ranking is null:
                    if (words.Length != 4 || words[1] != "by" || !IdeaGrammar.Readings.Contains(words[2]) || words[3] is not ("highest" or "lowest"))
                    {
                        return (null, $"the ranking is a catalogue reading, highest or lowest first: \"{part}\"");
                    }

                    (ranking, highest) = (words[2], words[3] == "highest");
                    break;

                case "hold" when hold is null:
                {
                    var named = part[5..];

                    if (JudgeMenu.HoldOf(named) is null)
                    {
                        return (null, $"the hold is one of {string.Join(", ", JudgeMenu.Holds.Select(one => one.Words))}: \"{part}\"");
                    }

                    hold = named;
                    break;
                }

                case "take" when shape is null && lower.StartsWith("take profit ", StringComparison.Ordinal):
                {
                    var named = part["take profit ".Length..];

                    if (!JudgeMenu.IsShape(named))
                    {
                        return (null, $"the take-profit is {string.Join(" or ", JudgeMenu.Shapes)}: \"{part}\"");
                    }

                    shape = named;
                    break;
                }

                default:
                    return (null, $"no part of the picker's rules reads \"{part}\", or it is named twice");
            }
        }

        if (conditions.Count > IdeaGrammar.MostConditions)
        {
            return (null, $"{conditions.Count} conditions; a rule holds at most {IdeaGrammar.MostConditions}");
        }

        var missing = index is null ? "event" : ranking is null ? "ranking" : hold is null ? "hold" : shape is null ? "take-profit" : null;

        return missing is not null
            ? (null, $"the line names no {missing}")
            : (new PickerRule(index!, [.. conditions.OrderBy(one => one.Reading, StringComparer.Ordinal)], ranking!, highest, hold!, shape!), null);
    }

    // The stocks a rule buys over the nights given: each night those holding every condition's band, ranked by its reading, a
    // stock without it last and ties by ticker, the best quarter of them, rounded up and at most 5.
    public static IReadOnlyList<IdeaSetup> Selected(PickerRule rule, IEnumerable<IdeaSetup> members, IReadOnlyDictionary<string, double[]> cuts)
    {
        double Order(IdeaSetup member) =>
            member.Readings.TryGetValue(rule.Ranking, out var value) && double.IsFinite(value) ? (rule.Highest ? -value : value) : double.PositiveInfinity;

        return
        [
            .. members.Where(member => rule.Conditions.All(condition =>
                    cuts.TryGetValue(condition.Reading, out var levels)
                    && IdeaGrammar.Holds(condition, member.Readings.TryGetValue(condition.Reading, out var value) ? value : null, levels)))
                .GroupBy(member => member.Session).OrderBy(night => night.Key)
                .SelectMany(night =>
                {
                    var qualified = night.ToArray();

                    return qualified.OrderBy(Order).ThenBy(member => member.Ticker, StringComparer.Ordinal).Take(Picks(qualified.Length));
                }),
        ];
    }

    // How many of their parts two rules on one index differ in: a condition counted by its reading, the ranking, the hold and
    // the take-profit each one part.
    public static int PartsApart(PickerRule one, PickerRule other)
    {
        var mine = one.Parts().Skip(1).ToHashSet(StringComparer.Ordinal);
        var theirs = other.Parts().Skip(1).ToHashSet(StringComparer.Ordinal);
        var readings = one.Conditions.Select(condition => condition.Reading).Union(other.Conditions.Select(condition => condition.Reading), StringComparer.Ordinal)
            .Count(reading => one.Conditions.FirstOrDefault(condition => condition.Reading == reading) != other.Conditions.FirstOrDefault(condition => condition.Reading == reading));
        var rest = mine.Where(part => !part.StartsWith("if ", StringComparison.Ordinal)).Count(part => !theirs.Contains(part));

        return one.Index != other.Index ? int.MaxValue : readings + rest;
    }

    // Why a rule is refused before it is tested, none where it is not: a copy of a rule running on paper or one of its
    // variants with one setting changed, or a line the notebook holds.
    public static string? Refusal(PickerRule rule, IEnumerable<PickerRule> running, IReadOnlySet<string> noted)
    {
        foreach (var held in running)
        {
            switch (PartsApart(rule, held))
            {
                case 0:
                    return "a copy of a rule running on paper: " + held.Canonical;
                case 1:
                    return "a variant of a rule running on paper with one setting changed: " + held.Canonical;
            }
        }

        return noted.Contains(rule.Canonical) ? "the notebook holds this line already" : null;
    }

    // What the picker is told of a rule tested before: its early figure and the later years as one word, passed or failed.
    public static string Told(string verdict) => verdict == IdeaTester.Passed ? IdeaTester.Passed : IdeaTester.Failed;
}

// A rule the one tester tested: the rule, the notebook's row of its test, its verdict and figures, the cut points between its
// readings' tenths its test read over 2005 to 2018, and the newest session its test read.
public sealed record PickerRuleTested(PickerRule Rule, long Notebook, IdeaVerdict Verdict, PickerRuleFigures Figures, IReadOnlyDictionary<string, double[]> Cuts, DateOnly Through)
{
    // From 24.33 each closed trade's result per $1 risked over the years it was tested, in the order it closed, which a version's
    // failing check reads its worst stretch from.
    public IReadOnlyList<double> Tested { get; init; } = [];
}

// A rule's figures over the early years and from 2019: its closed trades, their mean edge after costs per $1 risked against
// the same plan bought on every member of the index that night, which random picks from the index make on average, and
// against the index's own fund held over the same sessions.
public sealed record PickerRuleFigures(int EarlyTrades, double? EarlyEdge, int LateTrades, double? LateEdge, double? LateFundEdge);

// A rule's verdict: passed where it made money on the early years against random picks and from 2019 beat both random picks
// and the index's fund over at least 50 closed trades, clearing the week's bar the one tester held every rule of its index's
// week to; failed otherwise, with why in words.
public static class PickerRuleVerdict
{
    public static IdeaVerdict Of(PickerRuleFigures figures, IdeaVerdict tested)
    {
        string? Short() =>
            figures.LateTrades < PickerRules.ClosedTrades ? FormattableString.Invariant($"{figures.LateTrades} closed trades from 2019, under the {PickerRules.ClosedTrades} a pass needs.")
            : figures.LateEdge is not > 0 ? "Did not beat random picks from the index from 2019."
            : figures.LateFundEdge is not > 0 ? "Did not beat the index's fund from 2019."
            : null;

        return tested.Verdict == IdeaTester.Passed && Short() is { } why
            ? tested with { Verdict = IdeaTester.Failed, Why = why }
            : tested.Verdict == IdeaTester.NearMiss ? tested with { Verdict = IdeaTester.Failed }
            : tested;
    }
}
