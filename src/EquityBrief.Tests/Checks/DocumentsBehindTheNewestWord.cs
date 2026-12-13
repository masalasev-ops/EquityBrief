using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace EquityBrief.Tests.Checks;

// Sentences a later word replaced: a buy at the next open where each plan buys at its price, a page the app no longer draws,
// the picker started by the night where it starts from its own task as the store's copy ends, a stored fill named as an
// open, and an open trade marked by the ratio of its closes with its result in the risk its plan's close put up. None of them
// comes back, and each decision stating one is narrowed by a decision of its own, since a record is never
// edited. Each document and each phrase is read with its tags and emphasis taken out and its spaces and line breaks run
// together, so a phrase put back across a line break or inside a tag is found as one written on one line is.
// see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
// see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
// see: Phase 24's worktree stands on the E drive beside the checkout and is removed after its merge
// see: An order reached and not bought stands in a group of its own on Plans and in place of the no-plan line on its stock's page
public class DocumentsBehindTheNewestWord
{
    static readonly (string Document, string Words)[] Replaced =
    [
        ("docs/ARCHITECTURE.html", "the buy at the next trading day's open at about the plan's price"),
        ("docs/ARCHITECTURE.html", "bought at the next trading day's open, at whatever price it opens"),
        ("docs/ARCHITECTURE.html", "At the next day's open"),
        ("docs/ARCHITECTURE.html", "the universe, the past picks,"),
        ("docs/ARCHITECTURE.html", "start the AI stock picker, a process of its own that waits until the night has finished"),
        ("docs/ARCHITECTURE.html", "a plan for on the night in four groups"),
        ("docs/ARCHITECTURE.html", "by the ratio of its closes"),
        ("docs/ARCHITECTURE.html", "by the ratio of its stock's closes"),
        ("docs/ARCHITECTURE.html", "the risk its plan's close put up"),
        ("docs/HOW_IT_WORKS.html", "Waiting to buy, New, Bought today or Already held"),
        ("docs/HOW_IT_WORKS.html", "bought at the next trading day's open, at whatever price it opens"),
        ("docs/HOW_IT_WORKS.html", "bought at the next trading day's open at about the plan's price"),
        ("docs/HOW_IT_WORKS.html", "At the next day's open"),
        ("docs/HOW_IT_WORKS.html", "the trade buying at the next open"),
        ("docs/HOW_IT_WORKS.html", "each new holding is bought at the next day's open"),
        ("docs/HOW_IT_WORKS.html", "A stock is bought at the next day's open"),
        ("docs/HOW_IT_WORKS.html", "buy at the next day's open, sell"),
        ("docs/HOW_IT_WORKS.html", "by the ratio of its closes"),
        ("docs/HOW_IT_WORKS.html", "by the ratio of its stock's closes"),
        ("docs/HOW_IT_WORKS.html", "the risk its plan's close put up"),
        ("docs/BUILD_PLAN.md", "Paper trading and Past picks draw both records"),
        ("docs/BUILD_PLAN.md", "Paper trading and Past picks drawing both"),
        ("docs/BUILD_PLAN.md", "The night starts the picker after its last step"),
        ("docs/SCHEMA.md", "whose open it is bought at"),
        ("docs/SCHEMA.md", "that open at the trade's own scale"),
        ("docs/RUNBOOK.md", "every entry is bought at the next session's open"),
    ];

    // A text as a reader takes it: each tag a space, each entity read, bold and code marks taken out, a mark of emphasis at a
    // word's edge taken out with the one inside a name left alone, and every run of spaces and line breaks one space.
    public static string AsRead(string text) =>
        Regex.Replace(
            Regex.Replace(
                WebUtility.HtmlDecode(Regex.Replace(text, "</?[A-Za-z!][^>]*>", " "))
                    .Replace("**", string.Empty, StringComparison.Ordinal)
                    .Replace("`", string.Empty, StringComparison.Ordinal),
                @"(?<=\S)[*_]+(?![\p{L}\p{N}*_])|(?<![\p{L}\p{N}*_])[*_]+(?=\S)",
                string.Empty),
            @"\s+",
            " ");

    public static bool States(string document, string words) =>
        AsRead(document).Contains(AsRead(words).Trim(), StringComparison.Ordinal);

    [Fact]
    public void NoDocumentStatesASentenceTheNewestWordReplaced()
    {
        var found = Replaced
            .Where(one => States(File.ReadAllText(Path.Combine(Repository.Root, one.Document)), one.Words))
            .Select(one => one.Document + ": " + one.Words)
            .ToArray();

        Assert.Empty(found);
    }

    // RUNBOOK's replaced sentence put back across a line break, inside a tag, in bold, in emphasis or in code marks is found, and
    // the same sentence with its words changed is not.
    [Fact]
    public void APhrasePutBackAcrossALineBreakOrInsideATagIsFound()
    {
        const string Words = "every entry is bought at the next session's open";

        Assert.True(States("A rule's record: every entry is bought at the next\n  session's open, as the ledger stores it.", Words));
        Assert.True(States("A rule's record: every entry is bought at the next\r\nsession's open.", Words));
        Assert.True(States("<p>A rule's record: <span class=\"held\">every entry is bought at the <b>next</b>\nsession's open</span>.</p>", Words));
        Assert.True(States("A rule's record: every entry is **bought** at the next `session's` open.", Words));
        Assert.True(States("<td>every entry is bought at the next&nbsp;session&#39;s open</td>", Words));
        Assert.True(States("A rule's record: every entry is *bought* at the next session's open.", Words));
        Assert.True(States("A rule's record: every entry is _bought at the next\nsession's open_, as stored.", Words));
        Assert.True(States("A rule's record: *every entry is __bought__ at the next session's open.*", Words));

        // A mark inside a name or between two spaces is no emphasis, and a name with one is another word than one without.
        Assert.Equal("the trail_stop row and 2 * 3", AsRead("the trail_stop row and 2 * 3"));
        Assert.False(States("the trail_stop row", "the trailstop row"));
        Assert.False(States("A rule's record: every entry is bought at its own price after the\nsession's open.", Words));
    }

    [Fact]
    public void EachDecisionTheReviewFoundBehindIsNarrowedByOneOfItsOwn()
    {
        var decisions = File.ReadAllText(Path.Combine(Repository.Root, "docs/DECISIONS.md"));

        Assert.Contains("**Phase 24's worktree stands on the E drive beside the checkout and is removed after its merge**", decisions, StringComparison.Ordinal);
        Assert.Contains("This narrows the entry clause of **A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it**", decisions, StringComparison.Ordinal);
        Assert.Contains("This narrows **A plan's fill its account did not take reads on every page as reached and not bought, with why**, which drew such an order on its stock's page after the line saying no plan or trade stands", decisions, StringComparison.Ordinal);
    }
}
