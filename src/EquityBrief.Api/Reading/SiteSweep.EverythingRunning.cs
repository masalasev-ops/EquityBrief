using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The page of everything running held to the store: its totals are what the register, the picker's versions and the waiting tests hold,
// every test stored is drawn and none else, and the index it shows is the one the bar's menu does. What it says each strategy does is
// held to the settings that strategy runs with, in the statements file beside this one.
// see: Everything running lists each test as what its rule does and what the test does instead
public static partial class SiteSweep
{
    const int RunningAssertions = 7;

    public static bool IsRunningPage(string html) => html.Contains("<section class=\"everything-running\"", StringComparison.Ordinal);

    public static IEnumerable<string> RunningCounts(string html, RunningHeld held)
    {
        if (RunningMark().Match(html) is not { Success: true } page)
        {
            yield break;
        }

        int Marked(string name) => int.Parse(page.Groups[name].Value, CultureInfo.InvariantCulture);

        var stored = new (string Mark, string Named, int Held)[]
        {
            ("paper", "on paper", held.Accounts + held.Shared.Count + held.Tests + held.Waits),
            ("accounts", "main accounts", held.Accounts),
            ("shared", "shared accounts", held.Shared.Count),
            ("tests", "tests", held.Tests),
            ("waiting", "waiting", held.Waits),
        };

        foreach (var (mark, named, holds) in stored.Where(one => Marked(one.Mark) != one.Held))
        {
            yield return $"it counts {Marked(mark)} {named}, and the store holds {holds}";
        }

        var said = Regex.Match(Plain(html), "(?<paper>[0-9,]+) on paper: (?<accounts>[0-9,]+) main accounts?, (?<shared>[0-9,]+) shared accounts?, (?<tests>[0-9,]+) tests? and (?<waiting>[0-9,]+) waiting", RegexOptions.CultureInvariant);

        if (!said.Success)
        {
            yield return "it says no total of what runs on paper";
        }

        foreach (var (mark, named, _) in stored.Where(one => said.Success && Whole(said.Groups[one.Mark].Value) != Marked(one.Mark)))
        {
            yield return $"its words say {said.Groups[mark].Value} {named}, and it counts {Marked(mark)}";
        }

        var (picked, shown) = (page.Groups["of"].Value, page.Groups["index"].Value);

        if (ToldIndex().Match(html) is { Success: true } bar && bar.Groups["index"].Value.Length > 0 && Universes.Of(bar.Groups["index"].Value).Code != shown)
        {
            yield return $"it shows the {NameOfIndex(shown)}, and the menu above it the {Universes.Of(bar.Groups["index"].Value).Name}";
        }

        IReadOnlyList<string> TestsOf(string strategy, string index) =>
            strategy == EverythingRunning.Picker
                ? held.Pickers.FirstOrDefault(one => one.Index == index)?.Tests ?? []
                : held.Rules.FirstOrDefault(one => one.Strategy == strategy && one.Index == index)?.Tests ?? [];

        // The list of strategies: each one running once, with the tests it has on every index together.
        string[] strategies = [.. held.Rules.Select(rule => rule.Strategy).Distinct(StringComparer.Ordinal), .. held.Pickers.Count > 0 ? [EverythingRunning.Picker] : Array.Empty<string>()];
        var picks = RunningPickMark().Matches(html).ToLookup(pick => pick.Groups["key"].Value, pick => Plain(pick.Groups["count"].Value), StringComparer.Ordinal);

        foreach (var strategy in strategies.Where(one => !picks[one].Any()))
        {
            yield return $"its list of strategies leaves out {RunningNamed(strategy)}, which runs";
        }

        foreach (var strategy in picks.Select(pick => pick.Key).Where(key => key is not (EverythingRunningView.TheShared or EverythingRunningView.TheWaiting) && !strategies.Contains(key, StringComparer.Ordinal)))
        {
            yield return $"its list of strategies names {RunningNamed(strategy)}, which does not run";
        }

        if (picks[EverythingRunningView.TheWaiting].Any() != held.Waits > 0)
        {
            yield return held.Waits > 0 ? $"its list leaves out {RunningNamed(EverythingRunningView.TheWaiting)}, and the store holds {held.Waits}" : $"its list names {RunningNamed(EverythingRunningView.TheWaiting)}, and none waits";
        }

        foreach (var (key, holds) in strategies.Select(strategy => (strategy, Universes.Offered.Sum(index => TestsOf(strategy, index.Code).Count))).Append((EverythingRunningView.TheWaiting, held.Waits)))
        {
            foreach (var count in picks[key].Where(count => count != RunningMany(holds, "test")))
            {
                yield return $"its list of strategies says {count} beside {RunningNamed(key)}, and the store holds {holds}";
            }
        }

        var boxes = RunningBox().Matches(html);

        foreach (Match box in boxes)
        {
            var index = box.Groups["index"].Value;
            var holds = TestsOf(picked, index).Count;
            var words = RunningTestsSaid().Match(Plain(box.Groups["body"].Value));

            if (Whole(box.Groups["tests"].Value) != holds || (words.Success && Whole(words.Groups["count"].Value) != holds))
            {
                yield return $"its box for the {NameOfIndex(index)} says {(words.Success ? words.Groups["count"].Value : box.Groups["tests"].Value)} tests of {RunningNamed(picked)}, and the store holds {holds}";
            }

            if (box.Groups["attrs"].Value.Contains("aria-current", StringComparison.Ordinal) != (index == shown))
            {
                yield return $"its boxes mark the {NameOfIndex(index)} {(index == shown ? "as not shown" : "as shown")}, and it shows the {NameOfIndex(shown)}";
            }
        }

        if (strategies.Contains(picked, StringComparer.Ordinal) && boxes.Count != Universes.Offered.Count)
        {
            yield return $"it draws {boxes.Count} boxes for {Universes.Offered.Count} indexes";
        }

        // The rows: each test stored drawn once, and no other.
        var (drawn, kept) = picked switch
        {
            EverythingRunningView.TheShared => (Keys(RunningSharedRow().Matches(html)), held.Shared),
            EverythingRunningView.TheWaiting => (Keys(RunningWaitingRow().Matches(html)), (IReadOnlyList<string>)[.. held.Waiting.Select(one => one.Strategy + " " + one.Index), .. held.Ideas]),
            _ => (Keys(RunningTestRow().Matches(html)), TestsOf(picked, shown)),
        };

        foreach (var key in kept.Concat(drawn).Distinct(StringComparer.Ordinal))
        {
            var (here, there) = (drawn.Count(one => one == key), kept.Count(one => one == key));

            if (here != there)
            {
                yield return $"it draws {RunningNamed(picked)}'s {key} {RunningMany(here, "time")}, and the store holds it {RunningMany(there, "time")}";
            }
        }

        if (html.Contains(WebUtility.HtmlEncode(TestWords.NoWords), StringComparison.Ordinal))
        {
            yield return "it draws a setting no words are written for";
        }

        static IReadOnlyList<string> Keys(MatchCollection rows) => [.. rows.Select(row => WebUtility.HtmlDecode(row.Groups["key"].Value))];
    }

    // The day each test's account began, held to the day the strategy's own page says it did, or the AI stock picker's for its tests,
    // as the sweep drew that page.
    public static IEnumerable<string> RunningDates(string html, IReadOnlyDictionary<string, Drawn> drawn)
    {
        if (RunningMark().Match(html) is not { Success: true } page || Universes.ByCode(page.Groups["index"].Value) is not { } index)
        {
            yield break;
        }

        var picked = page.Groups["of"].Value;
        var began = picked == EverythingRunning.Picker ? PickerBegan(index, drawn) : drawn.GetValueOrDefault(RulePageOf(picked, index)) is { Status: 200 } own ? VariantsBegan(own.Html) : [];

        foreach (Match row in RunningSince().Matches(html))
        {
            var (here, there) = (row.Groups["since"].Value, began.GetValueOrDefault(WebUtility.HtmlDecode(row.Groups["key"].Value)));

            if (there is not null && !(there + " ").StartsWith(here + " ", StringComparison.Ordinal))
            {
                yield return $"it says {RunningNamed(picked)}'s test \"{WebUtility.HtmlDecode(row.Groups["name"].Value)}\" began on {here}, and that test's own page says {there}";
            }
        }
    }

    static Dictionary<string, string> VariantsBegan(string html) =>
        VariantSince().Matches(html).DistinctBy(row => row.Groups["key"].Value).ToDictionary(row => WebUtility.HtmlDecode(row.Groups["key"].Value), row => row.Groups["since"].Value, StringComparer.Ordinal);

    // Each account of the picker on an index whose own trades page the sweep drew, with the day that page says it started on.
    static Dictionary<string, string> PickerBegan(UniverseChoice index, IReadOnlyDictionary<string, Drawn> drawn) =>
        drawn.Values.Where(one => one.Status == 200 && one.Index == index.Name && IsPickerTradesPage(one.Html))
            .Select(one => PickerStarted().Match(one.Html))
            .Where(one => one.Success)
            .DistinctBy(one => one.Groups["key"].Value)
            .ToDictionary(one => WebUtility.HtmlDecode(one.Groups["key"].Value), one => one.Groups["since"].Value, StringComparer.Ordinal);

    static int Whole(string figure) => int.Parse(figure, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);

    static string RunningMany(int count, string one) => count.ToString("#,0", CultureInfo.InvariantCulture) + " " + one + (count == 1 ? string.Empty : "s");

    static string NameOfIndex(string code) => Universes.ByCode(code)?.Name ?? code;

    static string RunningNamed(string key) => key switch
    {
        EverythingRunning.Picker => "the AI stock picker",
        EverythingRunningView.TheShared => "the shared accounts",
        EverythingRunningView.TheWaiting => "the tests waiting",
        _ => StrategyNames.Of(key),
    };

    [GeneratedRegex("<section class=\"everything-running\" data-index=\"(?<index>[^\"]*)\" data-running-of=\"(?<of>[^\"]*)\" data-running-paper=\"(?<paper>[0-9]+)\" data-running-accounts=\"(?<accounts>[0-9]+)\" data-running-shared=\"(?<shared>[0-9]+)\" data-running-tests=\"(?<tests>[0-9]+)\" data-running-waiting=\"(?<waiting>[0-9]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex RunningMark();

    [GeneratedRegex("<a class=\"er-pick\" data-running-pick=\"(?<key>[^\"]*)\"[^>]*><b>[^<]*</b><span>(?<count>[^<]*)</span>", RegexOptions.CultureInvariant)]
    private static partial Regex RunningPickMark();

    [GeneratedRegex("<a class=\"er-it\" data-running-index=\"(?<index>[^\"]*)\" data-tests=\"(?<tests>[0-9]+)\"(?<attrs>[^>]*)>(?<body>.*?)</a>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex RunningBox();

    [GeneratedRegex("(?<![0-9,])(?<count>[0-9,]+) tests?\\b", RegexOptions.CultureInvariant)]
    private static partial Regex RunningTestsSaid();

    [GeneratedRegex("<tr data-running-test=\"(?<key>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex RunningTestRow();

    [GeneratedRegex("<tr data-running-test=\"(?<key>[^\"]*)\"[^>]*><td class=\"nm\"><a [^>]*>(?<name>[^<]*)</a>(?:(?!</tr>).)*?data-l=\"Since\">(?<since>[0-9][^<]*)</td>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex RunningSince();

    [GeneratedRegex("<tr class=\"vrow\" data-account=\"(?<key>[^\"]*)\"[^>]*><td><a class=\"vbtn\"[^>]*><b>[^<]*</b></a><span class=\"row-note\">since (?<since>[^<]*)</span>", RegexOptions.CultureInvariant)]
    private static partial Regex VariantSince();

    [GeneratedRegex("data-region=\"picker-money\" data-of=\"(?<key>[^\"]*)\".*?<dt>Started with<small>on (?<since>[^<]*)</small>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex PickerStarted();

    [GeneratedRegex("<tr data-running-shared-of=\"(?<key>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex RunningSharedRow();

    [GeneratedRegex("<tr data-running-waits=\"(?<key>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex RunningWaitingRow();
}
