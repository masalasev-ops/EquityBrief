using EquityBrief.Core.Families;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The dip changes the monthly run stores by their key, worked by hand: the Loop and the notebook say each dial in the words a
// dip rule's name carries, and leave a key the dip does not read as it stands.
public partial class ReadSurface
{
    [Fact]
    public void ADipChangesKeyIsSaidInTheWordsADipRulesNameCarries()
    {
        var levels = DipRule.MarketLevels("GSPC");
        var off = levels.ToList().FindIndex(level => level.Key == DipRule.MarketOff);
        var vix = levels.ToList().FindIndex(level => level.Key == "VIX");

        Assert.True(off >= 0 && vix >= 0);
        Assert.Contains("VIX", levels[vix].Words, StringComparison.Ordinal);

        Assert.Equal(
            "the grid with the market check and its second stage, at the next open: a fall of 3 moves, above its 200-day, sold on the RSI over 65, 10 days at most, its stop 3 moves under, " + levels[vix].Words,
            IdeaWords.DipKeys($"the grid with the market check and its second stage, at the next open: drop=-3|trend=200|exit=65|limit=10|stop=3|market={vix}", "GSPC"));
        Assert.Equal(
            "the RSI under 10, its volume under 1.5 times, the 50-day above the 200-day, sold on an up close, 7 days at most, its stop 4 moves under, the market setting off",
            IdeaWords.DipKeys($"drop=10|trend=50|sell=1|limit=7|stop=4|market={off}|volume=1.5", "GSPC"));
        Assert.Equal(
            "a fall of 4 moves, the 50-day above the 200-day, sold over its 5-day average, 5 days at most, its stop 3 moves under, the market setting off",
            IdeaWords.DipKeys($"drop=-4|trend=50|exit=5|limit=5|stop=3|market={off}", "GSPC"));

        // The Loop's row for the proposal, its short change and its full view, draws the words and never the key.
        var row = new EquityBrief.Core.Loop.LoopProposalRow("dip", "the grid with the market check and its second stage, at the next open", $"drop=-3|trend=200|exit=65|limit=10|stop=3|market={vix}", "the dip rule today", "risks", 400, 19, 0.82, false, false, 4, 1, -0.1, true, 0.1, 0, false, null, null);
        var drawn = System.Net.WebUtility.HtmlDecode(new EquityBrief.Web.Marks.MarkRenderer().LoopProposalRow(row, [], string.Empty, null, "GSPC"));

        Assert.Contains("<span class=\"lr-change\">a fall of 3 moves, above its 200-day, sold on the RSI over 65, 10 days at most", drawn, StringComparison.Ordinal);
        Assert.Contains("<b>Proposed, run on all finished data.</b> A fall of 3 moves, above its 200-day", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("drop=", System.Text.RegularExpressions.Regex.Replace(drawn, "data-words=\"[^\"]*\"", string.Empty), StringComparison.Ordinal);

        // The notebook's line for the same idea on the S&P 500, its index read off the row and else off the page.
        var idea = $"the grid with the market check and its second stage, at the next open: drop=-3|trend=200|exit=65|limit=10|stop=3|market={vix}";
        var noted = System.Net.WebUtility.HtmlDecode(new SinglePageApp().NotebookRegion(
            Universes.ByCode("GSPC")!,
            new NotebookView([new NotebookRow("2026-11-07", "the monthly run", "GSPC", idea, null, null, null, "failed", "fell short"), new NotebookRow("2026-11-07", "the monthly run", null, idea, null, null, null, "failed", "fell short")], new Dictionary<string, int> { ["failed"] = 2 }) { Unindexed = 1 }));

        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(noted, "at the next open: a fall of 3 moves, above its 200-day"));
        Assert.DoesNotContain("drop=", noted, StringComparison.Ordinal);

        // A key the dip does not read, a market place the index does not hold, and an index not named, each left as it stands.
        Assert.Equal("score=3|weight=2", IdeaWords.DipKeys("score=3|weight=2", "GSPC"));
        Assert.Equal($"drop=-3|trend=200|exit=65|limit=10|stop=3|market={levels.Count}", IdeaWords.DipKeys($"drop=-3|trend=200|exit=65|limit=10|stop=3|market={levels.Count}", "GSPC"));
        Assert.Equal("drop=-3|trend=200|exit=65|limit=10|stop=3|market=0", IdeaWords.DipKeys("drop=-3|trend=200|exit=65|limit=10|stop=3|market=0", null));
    }
}
