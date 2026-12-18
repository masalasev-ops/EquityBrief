using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// A month's test as one of its runs on an index: the run, the day it started in the exchange's zone, and the strategies whose
// rule today it measured in other words than the month's newest run did.
public sealed record MonthTest(LoopRunRow Run, DateOnly Day, IReadOnlyList<string> OldRules);

// A month tested again: its newest run is the one every page reads, and each earlier one is kept, marked as measured on the old
// rules where its rules were not the newest's, and opened from the status line's menu of runs.
// see: A month tested again reads its newest run and keeps each earlier one marked with the old rules it measured
public sealed partial class SinglePageApp
{
    // The run of a month an address opens, the month's newest where it names none.
    public const string RunKey = "run";

    // A month's runs, the newest first, each earlier one with the strategies whose rule it measured in other words.
    public static IReadOnlyList<MonthTest> MonthTests(IReadOnlyList<(LoopRunRow Run, DateOnly Day, IReadOnlyList<LoopProposalRow> Proposals)> runs)
    {
        static IReadOnlyDictionary<string, string> Rules(IReadOnlyList<LoopProposalRow> proposals) =>
            proposals.GroupBy(one => one.Family, StringComparer.Ordinal).ToDictionary(family => family.Key, family => family.First().Current, StringComparer.Ordinal);

        if (runs.Count == 0)
        {
            return [];
        }

        var newest = Rules(runs[0].Proposals);

        return
        [
            .. runs.Select(one =>
            {
                var then = Rules(one.Proposals);

                return new MonthTest(one.Run, one.Day, [.. LoopFamilies.Where(family => then.TryGetValue(family, out var measured) && newest.TryGetValue(family, out var now) && measured != now)]);
            }),
        ];
    }

    // What an earlier test of a month measured against the newest's rules.
    static string Measured(MonthTest test) => test.OldRules.Count == 0
        ? "measured on the same rules"
        : "measured on the old rules of " + string.Join(", ", test.OldRules.SkipLast(1).Select(MarkRenderer.FamilyName)) + (test.OldRules.Count > 1 ? " and " : string.Empty) + MarkRenderer.FamilyName(test.OldRules[^1]);
}
