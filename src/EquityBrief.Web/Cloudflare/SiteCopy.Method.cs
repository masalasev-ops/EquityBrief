using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.Cloudflare;

// One thing the read-only copy must not carry because it is the method: what it is, its text, which is no secret, whether
// it is found in any case, and whether it is read in a report's written prose and a story's title, where the two phrases a
// threshold is stated in are a company's words or a writer's about its business rather than a rule's.
public sealed record MethodNeedle(string Kind, string Text, bool AnyCase = false, bool InProse = true);

// From 22.17 the read-only copy keeps out of search and out of the method. Every page carries the robots meta and the copy
// a robots file refusing every crawler; a target's close the code writes is said in the copy's words; and before anything
// is uploaded every file the copy wrote is read for a route to the Loop or the Ledger, the name of a rule, version or
// variant the register holds, a live rule's setting in its own registration's words, a version's label, a settings line,
// and the two phrases a threshold is stated in outside the words of a report, a story's title or a filer. A leak names its
// file and the text.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
public static partial class SiteCopy
{
    public const string NoIndex = "<meta name=\"robots\" content=\"noindex, nofollow\">";

    public const string RobotsFile = "robots.txt";

    public const string Robots = "User-agent: *\nDisallow: /\n";

    // The needles: the Loop's and the Ledger's routes, a version's label, a settings line and the two threshold phrases,
    // each name the register holds standing, and each setting a live rule's registration states.
    public static IReadOnlyList<MethodNeedle> MethodNeedles(IEnumerable<string> standing, IEnumerable<string> live) =>
    [
        new("a Loop route", SinglePageApp.LoopRoute),
        new("a Ledger route", SinglePageApp.LedgerRoute),
        new("a version's label", "Version: "),
        new("a settings line", "settings: ", AnyCase: true),
        new("a threshold's words", "floor of", AnyCase: true, InProse: false),
        new("a threshold's words", "at or above", AnyCase: true, InProse: false),
        .. standing.Distinct(StringComparer.Ordinal).Select(name => new MethodNeedle("a rule, version or variant name", name)),
        .. live.SelectMany(SettingWords).Distinct(StringComparer.Ordinal).Select(words => new MethodNeedle("a live rule's setting words", words)),
    ];

    // The settings a registration states in its own words: each part between its commas carrying a figure and three words or
    // more, so a part as short as a count of sessions, which plain prose carries, is not read as one.
    public static IEnumerable<string> SettingWords(string registration) =>
        registration.Split(", ")
            .Select(part => part.Trim())
            .Where(part => part.Any(char.IsAsciiDigit) && part.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 3);

    // Every leak in one file, each needle its text carries as a reader reads it, its entities decoded; a needle read outside
    // prose is read with every part the tool did not word taken out first.
    public static IReadOnlyList<string> Leaks(string file, string text, IReadOnlyList<MethodNeedle> needles)
    {
        var read = WebUtility.HtmlDecode(text);
        var outside = WebUtility.HtmlDecode(WithoutProse(text));

        return
        [
            .. needles
                .Where(needle => Forms(needle.Text).Any(form => (needle.InProse ? read : outside).Contains(form, needle.AnyCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
                .Select(needle => $"{file} carries {needle.Kind}: \"{needle.Text}\""),
        ];
    }

    // A needle's text as it is registered and as a page sends it, a page's words being put into every page's one set as it
    // leaves; a text sent as a strategy's name alone is the name every page says and no leak.
    // see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
    static IEnumerable<string> Forms(string needle)
    {
        yield return needle;

        if (PageWords.Said(needle) is var said && said != needle && StrategyNames.All.All(one => one.Name != said))
        {
            yield return said;
        }
    }

    // The class a report's written section is drawn in, its prose the model's under the claim checker.
    public const string WrittenSection = "written-section";

    // A report's headline as the page marks it, the model's under the claim checker and code's where none was accepted.
    static bool IsModelsHeadline(string start) => HasClass(start, "lead-line") && AttributeOf(start, "data-written") == "model";

    // A page with each part the tool did not word taken out, or another text put in its place: a report's written section, the
    // headline a model wrote, and a story's title or a filer's name as its writer wrote it.
    // see: A headline the model wrote is prose to the copy's method check, and one code wrote is read as the page is
    // see: A story's title is its writer's words to the read-only copy, left as written and read for no rule's wording
    static string WithoutProse(string html, Func<string, string>? replacement = null)
    {
        var read = Removed(Removed(html, "section", start => HasClass(start, WrittenSection), replacement), "h1", IsModelsHeadline, replacement);

        return Removed(Removed(read, "a", IsAsFiled, replacement), "span", IsAsFiled, replacement);
    }

    static bool IsAsFiled(string start) => AsFiled().IsMatch(start);

    [GeneratedRegex("\\s" + ReaderText.AsFiled + "(?=[\\s=/>])", RegexOptions.CultureInvariant)]
    private static partial Regex AsFiled();

    // A screen with the target's close the code writes said in the copy's words: "a close at or above 22.13" as "a close at
    // 22.13 or higher", the words list's "at or above it" as "at it or higher", "at or above its take-profit price" as "at
    // its take-profit price or higher" and the take-profit's column heading as the copy words it, and every multiple of the risk code wrote left out, a take-profit said by the dollars
    // up and down alone; every part the tool did not word is left as it was written.
    // see: The read-only copy states no multiple of the risk and retries an upload only the network failed, and Home says when it was last uploaded
    public static string Worded(string fragment)
    {
        var kept = new List<string>();

        string Kept(string prose)
        {
            kept.Add(prose);

            return "\u0001" + (kept.Count - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + "\u0001";
        }

        // A part kept inside another is restored with it.
        string Restored(string text) =>
            Regex.Replace(text, "\u0001(?<at>[0-9]+)\u0001", held => Restored(kept[int.Parse(held.Groups["at"].Value, System.Globalization.CultureInfo.InvariantCulture)]));

        var marked = WithoutProse(fragment, Kept);
        var worded = WithoutRiskMultiples(AtOrAbove().Replace(marked, "at ${what} or higher")
            .Replace("The price a close at or above ends it at a gain", "The price at which a close ends it at a gain", StringComparison.Ordinal)
            .Replace(Marks.MarkRenderer.TakesProfitAt, TakesProfitWorded, StringComparison.Ordinal));

        return Restored(worded);
    }

    // The take-profit's column heading in the copy's words.
    // see: A publish after a check draws into a whole copy only where that copy's own check passed, and a heading is worded as the copy words it
    public const string TakesProfitWorded = "Takes profit after a close at this price or higher";

    // The copy's words for each multiple of the risk the app states: a take-profit's line by its dollars alone, "2 times the
    // risk: $94.69 up for $47.35 down." as "$94.69 up for $47.35 down.", the line of a take-profit no earlier high reached as
    // "No earlier high far enough above the buy, so its take-profit is" its dollars, a reward short of its floor as too small
    // for the risk with neither figure, and any other as a set multiple of the risk.
    static string WithoutRiskMultiples(string text) =>
        RiskMultiple().Replace(
            RewardShortOfRisk().Replace(
                RiskMultipleBeforeDollars().Replace(
                    NoEarlierHigh().Replace(text, "No earlier high far enough above ${from}, so its take-profit is "),
                    string.Empty),
                "the reward is too small for the risk"),
            "a set multiple of the risk");

    [GeneratedRegex(@"at or above (?<what>it\b|its take-profit price\b|the target of [0-9][0-9,.]*[0-9]|\$?[0-9][0-9,]*(?:\.[0-9]+)?)")]
    private static partial Regex AtOrAbove();

    [GeneratedRegex(@"No earlier high (?:[0-9]+(?:\.[0-9]+)? times the risk or more )?above (?<from>the buy|the close it was chosen at), so it aims for [0-9]+(?:\.[0-9]+)? times the risk: ")]
    private static partial Regex NoEarlierHigh();

    [GeneratedRegex(@"\b[0-9]+(?:\.[0-9]+)? times the risk(?: from the close it was chosen at)?: (?=\$)")]
    private static partial Regex RiskMultipleBeforeDollars();

    [GeneratedRegex(@"the reward is [0-9]+(?:\.[0-9]+)? times the risk, needs [0-9]+(?:\.[0-9]+)?")]
    private static partial Regex RewardShortOfRisk();

    [GeneratedRegex(@"\b[0-9]+(?:\.[0-9]+)? times the risk\b")]
    private static partial Regex RiskMultiple();
}
