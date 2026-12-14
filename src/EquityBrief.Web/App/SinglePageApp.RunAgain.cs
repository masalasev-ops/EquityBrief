using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// A month's test as one of its runs on an index: the run, the day it started in the exchange's zone, and the strategies whose
// rule today it measured in other words than the month's newest run did.
public sealed record MonthTest(LoopRunRow Run, DateOnly Day, IReadOnlyList<string> OldRules);

// A month tested again: its newest run is the one every page reads, and each earlier one is kept, marked as measured on the old
// rules where its rules were not the newest's, and opened from the line beneath the month's.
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

    // Nothing where the month was tested once.
    public static string RunAgainLine(UniverseChoice reading, LoopRunRow? drawn, IReadOnlyList<MonthTest> tests)
    {
        if (drawn is null || tests.Count < 2)
        {
            return string.Empty;
        }

        var month = MonthlyRunState.Words(drawn.Month);
        var to = $"{LoopRoute}?universe={reading.Word}&amp;month={Uri.EscapeDataString(drawn.Month)}";

        static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        static string Measured(MonthTest test) => test.OldRules.Count == 0
            ? "measured on the same rules"
            : "measured on the old rules of " + string.Join(", ", test.OldRules.SkipLast(1).Select(MarkRenderer.FamilyName)) + (test.OldRules.Count > 1 ? " and " : string.Empty) + MarkRenderer.FamilyName(test.OldRules[^1]);

        if (drawn.RunId != tests[0].Run.RunId)
        {
            var shown = tests.First(test => test.Run.RunId == drawn.RunId);

            return $"<p class=\"lp-differs\" data-run-again=\"earlier\" data-old-rules=\"{Escaped(string.Join(' ', shown.OldRules))}\">This is the earlier test of {Escaped(month)}, of {Day(shown.Day)}, {Escaped(Measured(shown))}. It was run again on {Day(tests[0].Day)}, and every page reads that run. <a href=\"{to}\">Open the newest run.</a></p>";
        }

        return $"<p class=\"loop-monthly\" data-run-again=\"newest\">{Escaped(month)} was tested again on {Day(tests[0].Day)}, and this page reads that run. "
            + string.Concat(tests.Skip(1).Select(test => $"<span data-earlier-run=\"{Escaped(test.Run.RunId)}\" data-old-rules=\"{Escaped(string.Join(' ', test.OldRules))}\">The test of {Day(test.Day)} is kept, {Escaped(Measured(test))}. <a href=\"{to}&amp;{RunKey}={Uri.EscapeDataString(test.Run.RunId)}\">Open it.</a></span> "))
            + "</p>";
    }
}
