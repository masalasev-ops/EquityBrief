using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// One name for each strategy on every page, and each page the menu opens headed with the words its entry carries.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
public static partial class SiteSweep
{
    // Each old name a page draws for a strategy or for a page, with the words about it.
    public static IEnumerable<string> OldNames(string html)
    {
        foreach (var (was, said) in PageWords.Unsaid(html).DistinctBy(one => one.Was))
        {
            yield return $"it draws \"{Shortened(was)}\", which every other page says as \"{Shortened(said)}\"";
        }

        // What someone else wrote names a partner and a Tonight of its own.
        var text = string.Join(' ', PageWords.TextsOf(html));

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
    }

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

    [GeneratedRegex("<nav class=\"m-nav\".*?</nav>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex MenuOf();

    [GeneratedRegex("<a href=\"(?<href>#/[^\"]*)\"[^>]*>(?<words>.*?)</a>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex MenuEntry();

    [GeneratedRegex("<(?:span class=\"m-screen\"|h[12]\\b)[^>]*>(?<words>.*?)</(?:span|h1|h2)>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Heading();
}
