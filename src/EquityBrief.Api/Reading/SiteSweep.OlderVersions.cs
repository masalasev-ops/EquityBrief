using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The older versions page held to its own lines and every other page held to draw none of what stands on it: as the page opens it
// names no version, a version's trades add to its result, and the index it shows is the one the bar's menu does; and no other page
// draws a trade of an older version, of a strategy the operator stopped or of the AI stock picker's fixed 5, names one of the two, links
// a version, or draws, names or opens a test that is stopped. A count or a total holding such a trade is one no row of its page adds to, which every page is held to already.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public static partial class SiteSweep
{
    const int OlderAssertions = 6;

    // What a page is told an older version by: the settings each strategy runs on each index now, the strategies stopped, and the tests
    // stopped by the names they were registered under and the keys their accounts' addresses carried.
    public sealed record OlderRule(IReadOnlyList<RunningSetting> Running, IReadOnlyList<string> Stopped)
    {
        public IReadOnlyList<(string Candidate, string Key)> Tests { get; init; } = [];

        public static OlderRule Of(IReadOnlyList<CandidateRow> register, DateTimeOffset at) =>
            new(RunningSettings.Of(register, at), [.. OlderVersions.Strategies(register, at).Where(one => one.Stopped && one.Strategy != OlderVersions.FixedFive).Select(one => one.Strategy)])
            {
                Tests = [.. StoppedTests.In(register, at).Select(test => (test.Candidate, RuleRegister.Slug(test.Candidate)))],
            };
    }

    public static bool IsOlderPage(string html) => html.Contains("<section class=\"older-versions ", StringComparison.Ordinal);

    // Every view its three choices open, each an option of a list and no link, so the sweep of every page draws each version.
    public static IReadOnlyList<string> OlderPicks(string html) =>
        IsOlderPage(html) ? [.. OlderOption().Matches(html).Select(option => SiteCopy.Canonical(WebUtility.HtmlDecode(option.Groups["address"].Value))).Distinct(StringComparer.Ordinal)] : [];

    static decimal? OlderFigure(string html, string figure) =>
        Regex.Match(html, "data-older-" + figure + "=\"(?<is>-?[0-9.]+)\"", RegexOptions.CultureInvariant) is { Success: true } found ? Read(found.Groups["is"].Value) : null;

    public static IEnumerable<string> OlderAdds(string html)
    {
        if (OlderPageMark().Match(html) is not { Success: true } page)
        {
            yield break;
        }

        var shown = OlderIndexPicked().Match(html) is { Success: true } picked
            ? Regex.Match(WebUtility.HtmlDecode(picked.Groups["address"].Value), Universes.Query + "=(?<word>[0-9]+)", RegexOptions.CultureInvariant).Groups["word"].Value
            : null;

        if (shown is not null && ToldIndex().Match(html) is { Success: true } bar && bar.Groups["index"].Value != shown)
        {
            yield return $"its own choice shows the {Universes.Of(shown).Name}, and the menu above it the {Universes.Of(bar.Groups["index"].Value).Name}";
        }

        var rows = OlderRow().Matches(html);

        if (page.Groups["older"].Value == "none")
        {
            if (rows.Count > 0 || OlderFigure(html, "now") is not null || html.Contains(OlderLabel, StringComparison.Ordinal))
            {
                yield return "it draws a version before one is picked";
            }

            if (!OlderStrategyPicked(html) && RevisionNamed().IsMatch(html))
            {
                yield return "it names a version before a strategy is picked";
            }

            yield break;
        }

        // One that bought nothing has no result to add up, and owes its full story all the same.
        foreach (var missing in OlderStoryLacks(html, page.Groups["older"].Value))
        {
            yield return missing;
        }

        if (OlderFigure(html, "now") is not { } now)
        {
            if (rows.Count > 0)
            {
                yield return $"it draws {rows.Count} trades of a version it gives no result of";
            }

            yield break;
        }

        var (started, made) = (OlderFigure(html, "started") ?? 0m, OlderFigure(html, "made") ?? 0m);

        if (Apart(started + made, now))
        {
            yield return $"what it started with and what its trades made come to {Dollars(started + made)}, and it says {Dollars(now)}";
        }

        decimal Of(Match row, string figure) => OlderFigure(row.Groups["body"].Value, figure) ?? 0m;

        if (rows.Sum(row => Of(row, "result")) is var added && Apart(added, made, rows.Count))
        {
            yield return $"its trades made {Dollars(added)} by their lines, and it says {Dollars(made)}";
        }

        if (Regex.Match(html, "data-older-count=\"(?<is>[0-9]+)\"", RegexOptions.CultureInvariant) is { Success: true } count
            && int.Parse(count.Groups["is"].Value, CultureInfo.InvariantCulture) is var counted && counted != rows.Count)
        {
            yield return $"it counts {counted} trades and draws {rows.Count}";
        }

        foreach (var row in rows.Where(row => Apart(Of(row, "cost") + Of(row, "result"), Of(row, "back"))))
        {
            yield return $"{WebUtility.HtmlDecode(row.Groups["ticker"].Value)} cost {Dollars(Of(row, "cost"))} and made {Dollars(Of(row, "result"))}, and it says {Dollars(Of(row, "back"))} came back";
        }
    }

    // What an older version's page lacks of why it was stopped: a part of its full story with no heading or no words under it, and for a
    // version nothing took the place of, the short reason near its top. A stopped test was no version of its rule and says its own.
    // see: An older version's page ends with the full story of why it was stopped in five parts, each taken from the record and from no new run
    static IEnumerable<string> OlderStoryLacks(string html, string picked)
    {
        if (!OlderVersionPicked().IsMatch(picked))
        {
            yield break;
        }

        foreach (var (part, heading) in MarkRenderer.OlderStoryParts)
        {
            var drawn = Regex.Match(html, "<section class=\"ov-part\" data-story-part=\"" + part + "\">(?<body>.*?)</section>", RegexOptions.CultureInvariant | RegexOptions.Singleline);
            var words = drawn.Success ? Plain(drawn.Groups["body"].Value).Trim() : string.Empty;

            if (!words.StartsWith(heading, StringComparison.Ordinal) || words.Length <= heading.Length + 1)
            {
                yield return $"its full story has no part \"{heading}\"";
            }
        }

        if (html.Contains("Nothing took its place.", StringComparison.Ordinal) && !html.Contains("data-why-stopped", StringComparison.Ordinal))
        {
            yield return "nothing took its place, and it does not say near its top why it was stopped";
        }
    }

    static bool OlderStrategyPicked(string html) =>
        OlderIndexPicked().Match(html) is { Success: true } picked && picked.Groups["address"].Value.Contains(SinglePageApp.OlderOfKey + "=", StringComparison.Ordinal);

    const string OlderLabel = "Closed experiment</span>";

    // What another page draws or names of an older version, each once. The Run page is a log of what ran, under the names its steps were
    // stored by, so its words are held to nothing and its rows are.
    public static IReadOnlyList<string> OlderElsewhere(string address, string html, OlderRule rule)
    {
        if (IsOlderPage(html))
        {
            return [];
        }

        // What an earlier check found is listed with each page it was found on, an older version's or a stopped test's among them.
        html = FindingsList().Replace(html, string.Empty);

        var found = new List<string>();

        foreach (var key in DrawnKeyMark().Matches(html).Select(match => WebUtility.HtmlDecode(match.Groups["key"].Value)).Distinct(StringComparer.Ordinal))
        {
            if (key.Split('|') is not [var who, var ticker, var day] || !DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var listed))
            {
                continue;
            }

            if (who.Contains(OrderChanges.FixedFiveUnder, StringComparison.Ordinal))
            {
                found.Add($"it draws {ticker} of {day}, a trade of the AI stock picker's fixed 5, which is stopped");
            }
            else if (rule.Stopped.FirstOrDefault(strategy => Universes.Offered.Any(index => who == SetupNames.WhoOf(strategy, OwnStepCandidate.NameOf(index.Code)))) is { } stopped)
            {
                found.Add($"it draws {ticker} of {day}, a trade of {StrategyNames.Of(stopped)}, which is stopped");
            }
            else if (Universes.Offered.Any(index => RunningSettings.Replaced(rule.Running, index.Code, who, listed)))
            {
                found.Add($"it draws {ticker} of {day}, a trade of an older version of {who}");
            }
        }

        foreach (Match row in RevisionRow().Matches(html))
        {
            if (Attribute(row.Groups["attrs"].Value, "data-running") == "no")
            {
                found.Add($"it draws a row of revision {Attribute(row.Groups["attrs"].Value, "data-revision")}, which runs no more");
            }
        }

        foreach (var link in OlderLink().Matches(html).Select(link => WebUtility.HtmlDecode(link.Groups["address"].Value)).Where(link => link.Contains(SinglePageApp.OlderVersionKey + "=", StringComparison.Ordinal) || link.Contains(SinglePageApp.OlderTestKey + "=", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal))
        {
            found.Add($"it links an older version, {link}");
        }

        // A stopped test's account is drawn, named or opened by its key, which stands whole between the marks an attribute or an address
        // sets beside it.
        // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
        if (rule.Tests.Count > 0)
        {
            var keys = TestKeyMark().Matches(html).Select(match => WebUtility.HtmlDecode(match.Groups["key"].Value)).ToHashSet(StringComparer.Ordinal);

            found.AddRange(rule.Tests.Where(test => keys.Contains(test.Key)).Select(test => $"it draws a test that is stopped, {test.Key}"));
        }

        if (address.StartsWith(SinglePageApp.RunRoute.TrimEnd('/'), StringComparison.Ordinal))
        {
            return found;
        }

        var words = Plain(html);

        found.AddRange(rule.Tests.Where(test => words.Contains(test.Candidate, StringComparison.Ordinal)).Select(test => $"it names a test that is stopped, {test.Candidate}"));
        found.AddRange(rule.Stopped.Select(StrategyNames.Of).Where(name => words.Contains(name, StringComparison.Ordinal)).Select(name => $"it names {name}, which is stopped"));

        if (FixedFiveNamed().Match(words) is { Success: true } five)
        {
            found.Add($"it names the AI stock picker's fixed 5, which is stopped: \"{Around(words, five)}\"");
        }

        if (words.Contains("Closed experiment", StringComparison.Ordinal))
        {
            found.Add("it draws a closed experiment");
        }

        return found;
    }

    [GeneratedRegex("<section class=\"older-versions [^\"]*\" data-index=\"(?<index>[^\"]*)\" data-older=\"(?<older>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex OlderPageMark();

    [GeneratedRegex("<option value=\"(?<address>#/paper/older[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex OlderOption();

    [GeneratedRegex("data-older-pick=\"index\".*?<option value=\"(?<address>[^\"]*)\" selected>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex OlderIndexPicked();

    [GeneratedRegex("<div class=\"pk-line\"[^>]*\\bdata-older-row=\"[^\"]*\" data-ticker=\"(?<ticker>[^\"]*)\">(?<body>.*?)</div>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex OlderRow();

    [GeneratedRegex(" [0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex OlderVersionPicked();

    [GeneratedRegex("\\bRevision [0-9]", RegexOptions.CultureInvariant)]
    private static partial Regex RevisionNamed();

    [GeneratedRegex("<tr(?<attrs>[^>]*\\bdata-revision=\"[^>]*)>", RegexOptions.CultureInvariant)]
    private static partial Regex RevisionRow();

    [GeneratedRegex("(?<=[\"/])(?<key>[a-z0-9]+(?:-[a-z0-9]+)+)(?=[\"?])", RegexOptions.CultureInvariant)]
    private static partial Regex TestKeyMark();

    [GeneratedRegex("\\b(?:href|value)=\"(?<address>#/paper/older\\?[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex OlderLink();

    [GeneratedRegex("<ol class=\"proof-list\">.*?</ol>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex FindingsList();

    [GeneratedRegex("\\bfixed[- ]5(?: account| under prompt|'s)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex FixedFiveNamed();
}
