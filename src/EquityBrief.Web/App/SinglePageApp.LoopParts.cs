using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// The Improvement loop's pages of their own beside the month's: the researcher's week, your ideas, every idea ever tested and
// the tests on the long history, each at the loop's address naming its part, listed in the menu under the Improvement loop and
// linked from the foot of the month's page.
// see: The Improvement loop opens on the changes still being judged and then the month's changes as one table nearest the bar first
public sealed partial class SinglePageApp
{
    public const string LoopResearchPart = "research";

    public const string LoopIdeasPart = "ideas";

    public const string LoopNotebookPart = "notebook";

    // The pages in the order the menu lists them, each with its name and what it holds; the long history's is the part the
    // month's page has linked to as the long view.
    public static IReadOnlyList<(string Part, string Name, string Holds)> LoopPages { get; } =
    [
        (LoopResearchPart, "The researcher's week", "What the researcher proposed this week and whether the loop is finding anything"),
        (LoopIdeasPart, "Your ideas", "The ideas you entered and what the tester made of each"),
        (LoopNotebookPart, "Every idea ever tested", "Every idea from every source, its verdict and why"),
        (LoopLongPart, "Tests on the long history", "The searches, buy and sell points, buy ranges and new readings tested back to 2005"),
    ];

    public static bool IsLoopPage(string? part) => part is not null && LoopPages.Any(page => page.Part == part);

    // A page of its own: its name and index at the top, the index's choice, the way back to the month's page and its cards,
    // which say their own words and keep each idea's line as tested.
    public static string LoopPartPage(UniverseChoice reading, string selector, string part, string cards)
    {
        var name = LoopPages.First(page => page.Part == part).Name;
        var heading = name + ": " + reading.Titled;
        var html = new StringBuilder(Invariant($"<section class=\"loop\" data-universe=\"{reading.Word}\" data-shown=\"{Escaped(part)}\">"));

        html.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", Escaped(LoopPages.First(page => page.Part == part).Holds)));
        html.Append(selector);
        html.Append($"<p class=\"cu-back\"><a href=\"{LoopRoute}?universe={reading.Word}\" data-back>Back to the {Escaped(MarkRenderer.CheckUpName)}</a></p>");

        return ReaderText.Page(html.ToString()) + cards + "</section>";
    }
}
