using Xunit;

namespace EquityBrief.Tests.Checks;

// Sentences a later word replaced: a buy at the next open where each plan buys at its price, a page the app no longer draws,
// the picker started by the night where it starts from its own task as the store's copy ends, and a stored fill named as an
// open. None of them comes back, and each decision stating one is narrowed by a decision of its own, since a record is never
// edited.
// see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
// see: Phase 24's worktree stands on the E drive beside the checkout and is removed after its merge
// see: An order reached and not bought stands in a group of its own on Plans and in place of the no-plan line on its stock's page
public class DocumentsBehindTheNewestWord
{
    static readonly (string Document, string Words)[] Replaced =
    [
        ("docs/ARCHITECTURE.html", "the buy at the next trading day's open at about the plan's price"),
        ("docs/ARCHITECTURE.html", "bought at the next trading day's open, at whatever price it opens"),
        ("docs/ARCHITECTURE.html", ">At the next day's open<"),
        ("docs/ARCHITECTURE.html", "the universe, the past picks,"),
        ("docs/ARCHITECTURE.html", "start the AI stock picker, a process of its own that waits until the night has finished"),
        ("docs/ARCHITECTURE.html", "a plan for on the night in four groups"),
        ("docs/HOW_IT_WORKS.html", "Waiting to buy, New, Bought today or Already held"),
        ("docs/HOW_IT_WORKS.html", "bought at the next trading day's open, at whatever price it opens"),
        ("docs/HOW_IT_WORKS.html", "bought at the next trading day's open at about the plan's price"),
        ("docs/HOW_IT_WORKS.html", ">At the next day's open<"),
        ("docs/HOW_IT_WORKS.html", "the trade buying at the next open"),
        ("docs/HOW_IT_WORKS.html", "each new holding is bought at the next day's open"),
        ("docs/HOW_IT_WORKS.html", "A stock is bought at the next day's open"),
        ("docs/HOW_IT_WORKS.html", "buy at the next day's open, sell"),
        ("docs/BUILD_PLAN.md", "Paper trading and Past picks draw both records"),
        ("docs/BUILD_PLAN.md", "Paper trading and Past picks drawing both"),
        ("docs/BUILD_PLAN.md", "The night starts the picker after its last step"),
        ("docs/SCHEMA.md", "whose open it is bought at"),
        ("docs/SCHEMA.md", "that open at the trade's own scale"),
        ("docs/RUNBOOK.md", "every entry is bought at the next session's open"),
    ];

    [Fact]
    public void NoDocumentStatesASentenceTheNewestWordReplaced()
    {
        var found = Replaced
            .Where(one => File.ReadAllText(Path.Combine(Repository.Root, one.Document)).Contains(one.Words, StringComparison.Ordinal))
            .Select(one => one.Document + ": " + one.Words)
            .ToArray();

        Assert.Empty(found);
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
