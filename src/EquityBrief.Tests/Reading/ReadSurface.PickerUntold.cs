using System.Net;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Tests.Reading;

// read-surface, the operator's correction of 2026-11-30, item 4, carried from 24.53: the AI stock picker's and the trained
// partner's buys are marked "Not in the order changes before the open" as the rules' are, by the one check every page reads.
// see: The AI stock picker's and the trained partner's buys carry the order changes' mark as the rules' do
public partial class ReadSurface
{
    // Worked by hand on the S&P 500, the night of 30 Nov and its buy at the open of 1 Dec, 9:30 am New York, 14:30 UTC: AAA's
    // order was written at 23:40 UTC on 30 Nov, before that open, so it was told; BBB's at 15:00 UTC on 1 Dec, after it, so
    // it was not; CCC's was never written; DDD was listed on 20 Nov, before the first night the order changes were owed, so it
    // is never marked. BBB bought instead at the open of 2 Dec was told, its order written before that open. A Saturday is no
    // session and marks nothing.
    [Fact]
    public void ThePickersBuysAreMarkedWhereNoNightsOrderChangesListedThemBeforeTheOpen()
    {
        var listed = new DateOnly(2026, 11, 30);
        var told = new Dictionary<(string Index, string Ticker, DateOnly Night), DateTimeOffset>
        {
            [("GSPC", "AAA", listed)] = new DateTimeOffset(2026, 11, 30, 23, 40, 0, TimeSpan.Zero),
            [("GSPC", "BBB", listed)] = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero),
        };
        var untold = OrderChanges.UntoldOn("GSPC", told, TimeZoneInfo.FindSystemTimeZoneById(EquityBrief.Core.Time.SessionZones.UnitedStates));
        var first = new DateOnly(2026, 12, 1);

        Assert.Equal([false, true, true], new[] { "AAA", "BBB", "CCC" }.Select(ticker => untold(ticker, listed, first)));
        Assert.False(untold("DDD", new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 21)));
        Assert.False(untold("BBB", listed, new DateOnly(2026, 12, 2)));
        Assert.False(untold("CCC", listed, new DateOnly(2026, 12, 5)));

        // The picker's trades tab draws the mark beside the buy of BBB's closed trade alone.
        JudgeCardView Pick(int rank, string ticker, DateOnly night, DateOnly bought, DateOnly? ended) =>
            new(rank, 3, ticker, null, null, null, "r", 100m, 98m, 104m, null, "1 week", JudgeMenu.Whole)
            {
                Night = night,
                Held = new JudgeHeld(bought, 100m, 98m, 104m, null, ended, ended is null ? null : 104m, ended is null ? null : 2.0, null) { Shares = 10, EndedBy = ended is null ? null : EquityBrief.Core.Loop.PlanPoints.Reached },
            };

        JudgeCardView[] picks = [Pick(1, "AAA", listed, first, null), Pick(2, "BBB", listed, first, new DateOnly(2026, 12, 3)), Pick(3, "DDD", new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 21), null)];
        var record = new JudgeVersionView(2, new DateOnly(2026, 11, 20), listed, picks, new JudgeScoreboard(1, 1, 2.0, 2.0, 300), []);
        var view = new JudgeView(listed, "picked", "GSPC", picks, new JudgeScoreboard(1, 1, 2.0, 2.0, 300), JudgeScore.NotToldApart, null, [], [], [], null, 0) { Record = record, Untold = untold };
        var page = WebUtility.HtmlDecode(new SinglePageApp().JudgeTradesRegion(view, new JudgeTradesLink("500", null, 1, 1, 1, 1, null)));
        string[] marked = [.. LinesOf(page).Where(line => line.Contains("data-untold", StringComparison.Ordinal))];

        Assert.Equal(3, LinesOf(page).Length);

        Assert.Contains("BBB", Assert.Single(marked), StringComparison.Ordinal);
        Assert.Contains($"<span class=\"pill pb-untold\" data-untold>{OrderChanges.Untold}</span>", marked[0], StringComparison.Ordinal);

        // Without the order changes the page marks nothing.
        Assert.DoesNotContain("data-untold", WebUtility.HtmlDecode(new SinglePageApp().JudgeTradesRegion(view with { Untold = null }, new JudgeTradesLink("500", null, 1, 1, 1, 1, null))), StringComparison.Ordinal);
    }
}
