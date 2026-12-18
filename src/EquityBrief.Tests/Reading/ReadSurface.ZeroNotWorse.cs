using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A difference that rounds to nought at the places it is drawn to is drawn with no sign and is called neither less nor worse;
// and a sweep's finding quoting a sign or a code is drawn as a quote, so the page's own words leave the fault it names as found.
public partial class ReadSurface
{
    [Fact]
    public void ADifferenceRoundingToNoughtIsNoMoreAndNoLessAndAWorseYearAtNoughtReadsEven()
    {
        // -0.004 to two places is nought: no "less" and no sign; -0.006 is 0.01 less.
        Assert.Equal("no more and no less", MarkRenderer.Compared(-0.004, string.Empty));
        Assert.Equal("no more and no less per $1 risked", MarkRenderer.Compared(-0.004, "per $1 risked"));
        Assert.Equal("no more and no less", MarkRenderer.Compared(-0.004, string.Empty, book: true));
        Assert.Equal("$0.01 less per $1 risked", MarkRenderer.Compared(-0.006, "per $1 risked"));
        Assert.Equal("$0.03 more", MarkRenderer.Compared(0.03, string.Empty));
        Assert.Equal("0.25 percentage points a month less", MarkRenderer.Compared(-0.25, string.Empty, book: true));

        // A worse year drawn at nought reads even in the case it was stored in; one a hundredth under stays worse, and a
        // better year keeps its word, since the verdict counts it.
        Assert.Equal(PaperAccount.Even, MarkRenderer.YearWord(PaperAccount.Worse, -0.004));
        Assert.Equal("even", MarkRenderer.YearWord("worse", -0.004));
        Assert.Equal(PaperAccount.Worse, MarkRenderer.YearWord(PaperAccount.Worse, -0.006));
        Assert.Equal(PaperAccount.Better, MarkRenderer.YearWord(PaperAccount.Better, 0.004));
        Assert.Equal(PaperAccount.Worse, MarkRenderer.YearWord(PaperAccount.Worse, null));
    }

    [Fact]
    public void ASweepFindingQuotingASignedNoughtOrACodeIsDrawnAsAQuote()
    {
        Assert.True(SiteSweepResult.Quotes(new SiteSweepFinding("#/run", "S&P 500", string.Empty, SiteSweepResult.Signs, "it draws \"made -$0 on it\": a nought with a loss's sign")));
        Assert.True(SiteSweepResult.Quotes(new SiteSweepFinding("#/run", "S&P 500", string.Empty, SiteSweepResult.Tokens, "it draws \"GSPC\": a code")));
        Assert.False(SiteSweepResult.Quotes(new SiteSweepFinding("#/run", "S&P 500", string.Empty, SiteSweepResult.Slow, "took 4.2 s")));
    }
}
