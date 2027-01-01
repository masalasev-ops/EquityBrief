using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The proof that every page's count is the one function's for the group it names: each count read back off the words its
// page draws and held to `TradeGroups`, an index at a time, as a restart leaves them or any other night does. A page that
// draws no such count is unexamined rather than passed.
// see: Every count of trades names its group and one function works the four groups
public static partial class CountsProof
{
    public const string Route = "/proof/counts";

    const string Pass = "pass";
    const string Fail = "fail";
    const string Unexamined = "unexamined";

    // The count the group of orders still waiting is headed with, from the operator's answers of 2026-11-16.
    const string StillWaitingCount = @"Waiting to buy \((\d+)\)";

    // On the operator's answers of 2026-11-16 a count of tonight's picks to buy names those at the next open and those bought
    // only on a dip apart: the first number, and the second where both are drawn.
    const string MoreOnADip = @"(?:[^,.]*?, (\d+) more bought only on a dip)?";

    // The counts of the boxes at the top of Plans as a reader reads them, each after its box's name and never read past the next box;
    // and the open a sale is made at, named from the trading calendar.
    // see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
    const string TonightOpen = @"Open trades (\d+)";
    const string TonightWaiting = @"Waiting to buy (\d+)";
    const string NextOpen = @"(?:tomorrow's|the next trading day's|[A-Z][a-z]+day's)";

    // Home's two rows read its line on every strategy, held to the
    // closed trades of the accounts' statements Closed trades lists, as Home works them; a caller working no statement holds them
    // to the system's closed trades, which a constructed group sets alike.
    public static IReadOnlyList<ProofVerdict> Check(TradeGroupsView groups, string home, string tonight, string paper, (int Closed, int MadeMoney)? statement = null)
    {
        var (onHome, onTonight, onPaper) = (Text(home), Text(tonight), Text(paper));
        var (closed, madeMoney) = statement ?? (groups.System.Closed, groups.System.MadeMoney);

        return
        [
            Same("Home's closed trades are those Closed trades lists", Read(onHome, HomeClosed), closed),
            Same("Home's closed trades that made money are those Closed trades lists", Read(onHome, @"Every strategy since [^:]+: \d+ closed ?, (\d+) made money"), madeMoney),
            Same("Home's ideas to buy and picks watched are the new picks", HomeIdeas(onHome) is { } ideas && Read(onHome, @"Watching, not buying: (\d+) picks?", "Latest ideas:") is { } watched ? ideas + watched : null, groups.NewPicks),
            Same("Tonight's open trades are the system's", Read(onTonight, TonightOpen), groups.System.Open),
            Same("Tonight's open trades bought under the current rules are this version's", Read(onTonight, @"(\d+) of them " + TradeGroupsView.CurrentWords) ?? Read(onTonight, TonightOpen + @"(?:(?!Last \d+ trading days).)*?(?:All b|B)" + TradeGroupsView.CurrentWords[1..]) ?? (groups.Unregistered > 0 || Read(onTonight, TonightOpen) == 0 ? 0 : null), groups.Registered),
            Same("Tonight's open trades selling at the next open are the system's", Sum(onTonight, @"(\d+) (?:reached|hit|ran|ended|sells?)[^.:]*? at " + NextOpen + " open", TonightOpen), groups.System.Selling),
            Same("Paper trading's open trades selling at the next open are the system's", Read(onPaper, @"The system has bought [^:]*: \d+ open, (\d+) of them sells? at " + NextOpen + " open", "The system has bought"), groups.System.Selling),
            Same("Tonight's new picks are those to buy less the reshuffle", NewIdeas(onTonight), groups.NewPicks),
            // From 24.46 the list of every plan counts tonight's new ideas, the monthly books' reshuffle named apart.
            Same("Tonight's plans count the same new picks", NewPlans(onTonight), groups.NewPicks),
            Same("Paper trading's bought are the system's", Read(onPaper, @"The system has bought (\d+)"), groups.System.Bought),
            Same("Paper trading's open are the system's", Read(onPaper, @"The system has bought [^:]*: (\d+) open"), groups.System.Open),
            Same("Paper trading's reached target are the system's", Read(onPaper, @"(\d+) reached their target"), groups.System.AtTarget),
            Same("Paper trading's hit their stop are the system's", Read(onPaper, @"(\d+) hit their stop"), groups.System.AtStop),
            // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
            Same("Paper trading counts no trade of an earlier version", Read(onPaper, @"Earlier versions: (\d+) trades?", "The system has bought"), 0),
            Same("Paper trading's same trades before this version are that group's", Read(onPaper, @"(\d+) of them (?:is|are) the same trades? before this version", "The system has bought"), groups.SameTrades.Bought),
            new("The system's trades are this version's and the same before it", groups.System.Bought == groups.ThisVersion.Bought + groups.SameTrades.Bought && groups.System.Open == groups.ThisVersion.Open + groups.SameTrades.Open ? Pass : Fail),

            // From the 23.10 correction of 2026-11-13 the orders earlier nights placed still waiting for their price, a group
            // of their own on Home beneath its heading and on Tonight beneath the open trades. Home's holds the monthly books' orders
            // of the night's own reshuffle too, which Plans counts among its new plans.
            // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
            Same("Home's orders waiting are those earlier nights placed and tonight's reshuffle's", Read(onHome, StillWaitingCount, "Latest ideas:"), groups.StillWaiting + groups.ToBuyFromReshuffles),
            // An order bought on the night waits no longer, and Plans counts it apart.
            // see: A stock bought on the night is drawn as bought on every page that night and never as waiting
            Same("Tonight's orders still waiting are those earlier nights placed", Read(onTonight, @"(\d+) waiting to buy, \d+ bought today", NoPlans), groups.StillWaiting),
            Same("Tonight's box of waiting orders counts the same", Read(onTonight, TonightWaiting), groups.StillWaiting),
        ];
    }

    // The new ideas the box at the top of Plans counts, less the monthly books' reshuffle it names apart.
    static int? NewIdeas(string text) =>
        Regex.Match(text, @"New ideas (\d+)((?:(?!Waiting to buy).)*)") is { Success: true } box
            ? int.Parse(box.Groups[1].Value, CultureInfo.InvariantCulture) - (Read(box.Groups[2].Value, @"reshuffle adds (\d+) more") ?? 0)
            : null;

    // Home's line on the closed trades of every strategy, its count of them.
    const string HomeClosed = @"Every strategy since [^:]+: (\d+)";

    // What the list of every plan says where it holds none.
    const string NoPlans = "No stock holds a plan tonight";

    // The new ideas the list of every plan counts, less the monthly books' reshuffle it names apart.
    static int? NewPlans(string text) =>
        Regex.Match(text, @"\d+ plans?: (\d+) new(?:, (\d+) of them from the monthly books' reshuffle)?") is { Success: true } found
            ? int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture) - (found.Groups[2].Success ? int.Parse(found.Groups[2].Value, CultureInfo.InvariantCulture) : 0)
            : Regex.IsMatch(text, NoPlans) ? 0 : null;

    // The Run page's line on the pullback held to the system's trades of the pullback. Each count stands in an element of its own, so the
    // words hold a space before its comma.
    public static IReadOnlyList<ProofVerdict> CheckRun(TradeGroupsView pullback, string run)
    {
        var text = Text(run);

        return
        [
            Same("The Run page's pullback bought are the system's of the pullback", Read(text, @"part of the system's trades: (\d+) bought"), pullback.System.Bought),
            Same("The Run page's pullback open are the system's of the pullback", Read(text, @"part of the system's trades: \d+ bought ?, (\d+) still open"), pullback.System.Open),
        ];
    }

    static ProofVerdict Same(string rule, int? drawn, int counted) =>
        drawn is not { } read
            ? new ProofVerdict(rule, Unexamined, "the page draws no such count")
            : read == counted
                ? new ProofVerdict(rule, Pass)
                : new ProofVerdict(rule, Fail, FormattableString.Invariant($"the page draws {read}, and the function counts {counted}"));

    // Every count the words hold added, nothing where they hold none and the page draws the line the counts belong to, none
    // at all where it draws neither.
    static int? Sum(string text, string pattern, string none) =>
        Regex.Matches(text, pattern) is { Count: > 0 } found
            ? found.Sum(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            : Regex.IsMatch(text, none) ? 0 : null;

    // The first count the words hold, nothing where they hold none, and none at all where the page says in words it has none.
    static int? Read(string text, string pattern, string? none = null) =>
        Regex.Match(text, pattern) is { Success: true } found
            ? int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture)
            : none is not null && Regex.IsMatch(text, none) ? 0 : null;

    // A count of picks to buy as its page splits it, those at the next open and those bought only on a dip added.
    public static int? Split(string text, string pattern, string? none = null) =>
        Regex.Match(text, pattern) is { Success: true } found
            ? int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture) + (found.Groups[2].Success ? int.Parse(found.Groups[2].Value, CultureInfo.InvariantCulture) : 0)
            : none is not null && Regex.IsMatch(text, none) ? 0 : null;

    // The heading on Home in each of its four forms as the proof reads it: the ideas it counts, both kinds added.
    public static int? HomeIdeas(string text) => Split(Text(text), @"Latest ideas: (\d+)" + MoreOnADip);

    // A page's words as a reader reads them.
    static string Text(string page) =>
        Spaces().Replace(WebUtility.HtmlDecode(Tags().Replace(Scripts().Replace(page, " "), " ")), " ");

    [GeneratedRegex(@"<(script|style)[^>]*>.*?</\1>", RegexOptions.Singleline)]
    private static partial Regex Scripts();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    // The proof as a page: an index's verdicts in a row each, failures first.
    public static string Page(IReadOnlyList<(string Index, IReadOnlyList<ProofVerdict> Verdicts)> indexes)
    {
        var page = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>Counts proof</title></head><body><h1>Counts proof</h1>");

        foreach (var (index, verdicts) in indexes)
        {
            page.Append(CultureInfo.InvariantCulture, $"<h2 data-failed=\"{verdicts.Count(one => one.Verdict != Pass)}\">{WebUtility.HtmlEncode(index)}: {verdicts.Count(one => one.Verdict == Pass)} of {verdicts.Count} pass</h2><ul>");

            foreach (var verdict in verdicts.OrderBy(one => one.Verdict == Pass))
            {
                page.Append(CultureInfo.InvariantCulture, $"<li data-verdict=\"{verdict.Verdict}\">{verdict.Verdict}: {WebUtility.HtmlEncode(verdict.Rule)}{(verdict.Why is { } why ? ", " + WebUtility.HtmlEncode(why) : string.Empty)}</li>");
            }

            page.Append("</ul>");
        }

        return page.Append("</body></html>").ToString();
    }
}
