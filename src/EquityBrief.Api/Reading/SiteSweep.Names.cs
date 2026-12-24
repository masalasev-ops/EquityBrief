using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;

namespace EquityBrief.Api.Reading;

// One name for each strategy on every page, and each page the menu opens headed with the words its entry carries.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
public static partial class SiteSweep
{
    // A page called Tonight and the model without AI called the partner, which no stored row says and a page's own words might.
    static IEnumerable<string> OldNames(string html, IReadOnlyList<string> texts)
    {
        // What someone else wrote names a partner and a Tonight of its own.
        var text = string.Join(' ', texts);

        if (OldPage().Match(text) is { Success: true } page)
        {
            yield return $"it draws \"{Around(text, page)}\", and no page is called Tonight";
        }

        if (OldPageNamed().IsMatch(html))
        {
            yield return "a link or a heading calls a page Tonight, and no page is called so";
        }

        if (OldPartner().Match(text) is { Success: true } partner)
        {
            yield return $"it draws \"{Around(text, partner)}\", and the model without AI is named {Core.Paper.StrategyNames.Of(Core.Paper.StrategyNames.Partner)} on every page";
        }

        // One the names' own list puts right is found with the name it takes, so what is left here has none in that list.
        var named = Core.Paper.StrategyNames.Read(text);

        if (OldPicker().Match(named) is { Success: true } picker)
        {
            yield return $"it draws \"{Around(named, picker)}\", and each of the AI stock picker's accounts has one name, its versions never revisions";
        }

        foreach (var said in texts.Select(CaseAsStrategy).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            yield return $"it draws \"{said}\", and a stock a strategy found on one day is a past case or a pick";
        }
    }

    // A stock on one day called a strategy, in the shapes no strategy itself is written in: more of them than the strategies
    // there are, a middle or a settled one, a strategy's own strategies, and one with a path or a day it was read on. How many
    // strategies the researcher asked about counts each on every index, so a count of those answered is none of them.
    internal static string? CaseAsStrategy(string text) =>
        CaseNamedStrategy().Match(text) is { Success: true } found ? Around(text, found) : null;

    [GeneratedRegex(@"\b(?:[1-9]\d|\d{3,}|\d{1,3}(?:,\d{3})+) strategies\b(?!,? (?:\d+ )?answered)|\b(?:[Mm]iddle|[Ss]ettled|[Ff]inished|[Rr]esolved|[Pp]ast) strateg(?:y|ies)\b|\bstrateg(?:y['’]s|ies['’]?|y of (?:the|a)|ies of (?:the|a)) strategy\b|\bstrategy['’]s strategies\b|\bstrategies (?:have settled|have ended|the night wrote|that must reach|of each night)\b|\bstrateg(?:y|ies) (?:whose (?:path|whole)|was read on)\b|\bstrategy['’]s path\b|\bstrategies['’] trading days\b|\b[Ee]very strategy (?:its|the strategy['’]s) loose (?:gates|steps)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CaseNamedStrategy();

    // The menu's entries as the shell draws them: the address each opens, as the sweep names a page, and its words.
    public static IReadOnlyList<(string Address, string Words)> MenuEntries(string shell) =>
        MenuOf().Match(shell) is { Success: true } menu
            ? [.. MenuEntry().Matches(menu.Value).Select(entry => (SiteCopy.Canonical(WebUtility.HtmlDecode(entry.Groups["href"].Value)), Plain(entry.Groups["words"].Value)))]
            : [];

    // What heads a page the menu opens, where none of its headings carries the entry's words.
    public static string? HeadingApart(Drawn page, IReadOnlyList<(string Address, string Words)> menu)
    {
        if (menu.FirstOrDefault(entry => Opens(entry.Address, page.Address)).Words is not { } words)
        {
            return null;
        }

        string[] headings = [.. Heading().Matches(page.Html).Select(heading => Plain(heading.Groups["words"].Value))];

        return headings.Any(heading => heading.Contains(words, StringComparison.Ordinal))
            ? null
            : $"the menu opens it as \"{words}\", and it is headed \"{(headings.Length == 0 ? "nothing" : Shortened(headings[0]))}\"";
    }

    // A page whose first drawing names no title, which the browser's tab then reads the tool's name alone for.
    public static string? Untitled(string opens) =>
        Titled().IsMatch(opens) ? null : "its browser tab reads EquityBrief alone, since the page as it opens names no title";

    [GeneratedRegex("<div class=\"screen-mast\" data-title=\"[^\"]+\"", RegexOptions.CultureInvariant)]
    private static partial Regex Titled();

    // Whether an address is the one an entry opens, as it stands or on an index chosen.
    static bool Opens(string entry, string address) =>
        address == entry || Universes.Offered.Any(index => address == OnIndex(entry, index));

    // "Tonight" as a page's name, which Plans and Home are, in a sentence and as a link's or a heading's own words: the night
    // itself is "tonight", which opens a sentence and heads a column in a capital.
    [GeneratedRegex(@"\b(?:and|on|as|sets|in) Tonight\b", RegexOptions.CultureInvariant)]
    private static partial Regex OldPage();

    [GeneratedRegex("(?:<a\\b[^>]*>|class=\"m-screen\">|<h[12]\\b[^>]*>)\\s*Tonight(?:'s page|&#39;s page)?\\s*(?::|</)", RegexOptions.CultureInvariant)]
    private static partial Regex OldPageNamed();

    [GeneratedRegex(@"\b[Tt]he partner\b|\b[Tt]rained partner\b", RegexOptions.CultureInvariant)]
    private static partial Regex OldPartner();

    // A version of the picker under the words its orders are stored by, a version called a revision, and the early account under
    // a version's number: "Version 1 of the AI stock picker", "The AI stock picker, revision 2", "Revision 2's fixed-5 variant".
    // One marked paper only in place of what it is there to test is found too, the running version never being one: "Version 1
    // (paper only)", "AI picker version 1", "The AI stock picker, version 2 (paper only)".
    // see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
    // see: The picker's versions read as versions on every page, each account of the picker's by its one name
    [GeneratedRegex(@"\b(?:[Vv]er|[Rr]evi)sion \d+ of the AI stock picker|\bpicker(?:,|['’]s)? revisions?\b|\b[Rr]evision \d+['’]s fixed-5|\b(?:[Vv]er|[Rr]evi)sion 1, (?:across )?all 1,500|\bAI picker(?: version \d|, skipping)|\b(?:[Vv]er|[Rr]evi)sion \d+(?:['’]s fixed-5 variant)? \(paper only\)|\bno AI \(paper only\)|\bAI stock picker(?:, version \d+)? \(paper only\)", RegexOptions.CultureInvariant)]
    private static partial Regex OldPicker();

    [GeneratedRegex("<nav class=\"m-nav\".*?</nav>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex MenuOf();

    [GeneratedRegex("<a href=\"(?<href>#/[^\"]*)\"[^>]*>(?<words>.*?)</a>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex MenuEntry();

    [GeneratedRegex("<(?:span class=\"m-screen\"|h[12]\\b)[^>]*>(?<words>.*?)</(?:span|h1|h2)>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Heading();
}
