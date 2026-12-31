using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Parts of the Improvement loop's pages whose states one whole store cannot hold at once: the notebook narrowed each way it
// can be, a withdrawn approval's row with the earlier rule back and before it, the pullbacks' search drawn as what differs,
// and the AI judge's review with its weeks held and its facts' order.
public partial class ReadSurface
{
    // see: Every idea ever tested stands open on its own page, its counts first and a search and three choices narrowing it
    [Fact]
    public async Task TheNotebookIsNarrowedByAWordAVerdictAStrategyAndASourceAndItsCountsStayWhole()
    {
        using var store = new TemporaryStore().Migrated();

        static string Idea(int day, string source, string? family, string words, string early, string late, string adjusted, string verdict) =>
            $"('2026-11-{day:00}T10:00:00Z', '{source}', 'SML', {(family is null ? "NULL" : $"'{family}'")}, '{words}', NULL, 10, {early}, 10, {late}, 12, {adjusted}, 0.004, '{verdict}', 'Constructed.', '2026-11-{day:00}', 'r{day}')";

        store.Execute(
            "INSERT INTO notebook (entered_at, source, index_code, family, words, line, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id) VALUES "
            + string.Join(", ",
                Idea(2, "the researcher", "pullback", "Only where volume runs high.", "0.1", "0.1", "0.02", "near miss"),
                Idea(3, "the monthly run", "breakout", "A later sale after earnings.", "0.2", "0.1", "0.01", "near miss"),
                Idea(4, "the researcher", "breakout", "A closer stop on high volume.", "-0.1", "0.1", "0.5", "near miss"),
                Idea(5, "the operator", "drift", "Hold it longer.", "0.3", "0.2", "0.001", "passed")) + ";");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Notebook(string asked) =>
            Blocks(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=600&part=notebook" + asked)), "<section class=\"card\" data-card=\"loop-notebook\">.*?</section>").Single();

        static string[] Ideas(string page) => [.. Regex.Matches(page, "<td data-h=\"The idea\">(?:<span data-as-filed>)?([^<]+?\\.)").Select(match => match.Groups[1].Value)];

        var whole = await Notebook(string.Empty);

        // The stored word of the third says it came near the bar, and it fell short of two checks, so it is counted as failed.
        // see: A near miss is exactly one check short, read off the stored checks and worded alike on every page
        const string Counts = "4 ideas on the S&P 600: 1 passed (1 of them the kind that could become a test), 2 came one check short, 1 failed.";

        Assert.Contains(Counts, whole, StringComparison.Ordinal);
        Assert.Equal(["Hold it longer.", "A closer stop on high volume.", "A later sale after earnings.", "Only where volume runs high."], Ideas(whole));

        foreach (var (asked, left) in new (string, string[])[]
        {
            ("&words=VOLUME", ["A closer stop on high volume.", "Only where volume runs high."]),
            ("&verdict=near%20miss", ["A later sale after earnings.", "Only where volume runs high."]),
            ("&verdict=failed", ["A closer stop on high volume."]),
            ("&of=breakout", ["A closer stop on high volume.", "A later sale after earnings."]),
            ("&from=the%20researcher", ["A closer stop on high volume.", "Only where volume runs high."]),
            ("&words=volume&of=breakout&from=the%20researcher", ["A closer stop on high volume."]),
            ("&verdict=near%20miss&sort=odds", ["A later sale after earnings.", "Only where volume runs high."]),
            ("&sort=early", ["Hold it longer.", "A later sale after earnings.", "Only where volume runs high.", "A closer stop on high volume."]),
            ("&verdict=unknown", ["Hold it longer.", "A closer stop on high volume.", "A later sale after earnings.", "Only where volume runs high."]),
        })
        {
            var page = await Notebook(asked);

            Assert.Equal(left, Ideas(page));
            Assert.Contains(Counts, page, StringComparison.Ordinal);
            Assert.Contains($"data-count=\"{left.Length}\" data-count-shown=\"{left.Length}\"", page, StringComparison.Ordinal);
        }

        var narrowed = await Notebook("&words=volume&of=breakout&from=the%20researcher");

        Assert.Contains("value=\"volume\" aria-label=\"Search the ideas\"", narrowed, StringComparison.Ordinal);
        Assert.Contains("<option value=\"breakout\" selected>", narrowed, StringComparison.Ordinal);
        Assert.Contains("<option value=\"the researcher\" selected>", narrowed, StringComparison.Ordinal);
        Assert.Equal(4, Regex.Matches(narrowed, "data-question=\"").Count);

        // Each choice opens the first page of what it leaves, since the page it was made on may not be among them.
        Assert.Equal(3, Regex.Matches(narrowed, "<select data-merge-key=\"[a-z]+\" data-first-page").Count);
        Assert.Contains("kept.hasAttribute('data-first-page') ? chosenAt.replace(/([?&])page=", await client.GetStringAsync("/"), StringComparison.Ordinal);
    }

    // see: An approval the operator did not give is never counted as theirs and its entry says so
    [Fact]
    public void TheEntryOfAnApprovalNotGivenSaysWhetherTheEarlierRuleIsBackOrTheChangeStillRuns()
    {
        const string Run = "loop-test-GSPC-20261107T192031Z";
        const string Score = "the learned score, ordering the list";

        var row = new LoopDecisionRow(Run, "quality", Score, LoopDecisions.Approved, null, "2026-11-09T19:46:39Z", LoopDecisions.Applied, "the running revision stands from tonight as ordered", "2026-11-10T21:43:50Z", 19)
        {
            Withdrawal = LoopDecisions.WithdrawalOf("GSPC", Run, "quality", Score),
        };

        Assert.NotNull(row.Withdrawal);

        string Drawn(RevisionView? trading) =>
            WebUtility.HtmlDecode(new MarkRenderer().LoopHistory(new LoopDecided([row], [], [], null), new Dictionary<string, LoopStanding> { ["quality"] = new(trading, trading) }));

        var back = Drawn(new RevisionView(4, new DateOnly(2026, 11, 16), null, null));
        var running = Drawn(new RevisionView(3, new DateOnly(2026, 11, 10), null, null));

        const string Recorded = "Recorded as approved on 9 Nov 2026, though you did not approve it. Undone on your word of 13 Nov";

        Assert.Contains($"{Recorded} and reversed at the next restart of the rules; Quality at a fair price runs revision 4, trading since 16 Nov 2026, without it.</dd>", back, StringComparison.Ordinal);
        Assert.Contains($"{Recorded}; Quality at a fair price still runs it in revision 3 until the rules next restart, when the earlier rule runs again.</dd>", running, StringComparison.Ordinal);
        Assert.Contains($"{Recorded}.</dd>", Drawn(null), StringComparison.Ordinal);

        // Nothing waits on the operator, and neither the old badge nor the words stored as it was applied are drawn.
        Assert.Contains("<p class=\"cu-need\" data-need=\"settled\">Nothing for you to do. It was undone, and no run tests it again on paper.</p>", back, StringComparison.Ordinal);
        Assert.DoesNotContain("ithdrawn<", back, StringComparison.Ordinal);
        Assert.DoesNotContain("stands from tonight", back, StringComparison.Ordinal);

        // The row names its strategy under its mark and its run by the day it started, and no identifier is said.
        Assert.Contains("</span>Quality at a fair price</span><span class=\"pill cu-state\"", back, StringComparison.Ordinal);
        Assert.Contains("ordering the list, the run of 7 Nov 2026</dd>", back, StringComparison.Ordinal);
        Assert.DoesNotContain(Run, System.Text.RegularExpressions.Regex.Replace(back, "<[^>]+>", " "), StringComparison.Ordinal);
    }

    // see: The pullbacks' search walks the swing filter's dials as grammar lines, chosen on 2005 to 2018 and judged together from 2019
    [Fact]
    public void ASearchedSettingIsDrawnAsWhatDiffersFromTheRuleTradingNow()
    {
        static string Line(string strength, string depth) =>
            $"event pullback(500) loose · filter strength {strength}, breadth 0.45, depth {depth}, dry-up 1.5, arrival 3, reward 2, stop 0.5 to 4, band 0 · buy next open · stop 4 typical days · take profit none · sell after 63 sessions";

        static PullbackSearchRow Row(string line, double early) => new("the words", line, 900, early, 700, 0.01, 0.5, "failed", "Constructed.");

        var today = IdeaGrammar.Parse(Line("0.5", "1 to 5")).Line!.Filter!;
        var view = new PullbackSearchView("GSPC", new DateOnly(2026, 12, 5), 3, 0, 0, [Row(Line("0.5", "1 to 5"), 0.3), Row(Line("0.4", "1 to 5"), 0.2), Row(Line("0.4", "1 to 3"), 0.1)]) { Today = today };
        var drawn = WebUtility.HtmlDecode(new SinglePageApp().PullbackSearchRegion(Universes.Of("500"), view));
        var rows = Blocks(drawn, "<tr data-verdict=\"failed\">.*?</tr>").ToArray();

        Assert.Equal(3, rows.Length);
        Assert.Contains("<span data-differs=\"0\">Nothing: this is today's rule.</span>", rows[0], StringComparison.Ordinal);
        Assert.Contains("data-differs=\"1\"", rows[1], StringComparison.Ordinal);
        Assert.Contains("data-differs=\"2\"", rows[2], StringComparison.Ordinal);
        Assert.Equal(PullbackDials.Settings(today).Count, Regex.Matches(Blocks(drawn, "<div data-today-rule>.*?</div>").Single(), "class=\"chip\"").Count);

        // Only the setting that moved is said, so the strength the first differs by is on its row and the depth it shares is not.
        var strength = PullbackDials.Settings(IdeaGrammar.Parse(Line("0.4", "1 to 5")).Line!.Filter!).Single(one => one.Key == "strength floor").Words;
        var depth = PullbackDials.Settings(today).Single(one => one.Key == "depth band").Words;
        var chips = Blocks(rows[1], "<div data-differs=\"1\">.*?</div>").Single();

        Assert.Contains(strength[1..], chips, StringComparison.Ordinal);
        Assert.DoesNotContain(depth[1..], chips, StringComparison.Ordinal);
    }

    // see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
    [Fact]
    public void TheReviewDrawsTheWeeksHeldTheCountAPatternNeedsAndItsFactsClosedFirst()
    {
        EquityBrief.Core.Judge.ReviewFigures Figures(int closed) => new(
            closed, 4, -0.79,
            [new("a", "Reading one", 9, 1, 15)],
            [new("b", "Named and open", 30, 0, null), new("c", "Named and closed", 20, 5, -0.5), new("d", "Closed and gained", 10, 2, 0.25)],
            [], null, null);

        string Drawn(int closed) => WebUtility.HtmlDecode(new SinglePageApp().ReviewRegion(
            [new("GSPC", new DateOnly(2026, 12, 13), Figures(closed), [new("a", 3, false)], EquityBrief.Core.Judge.JudgeReview.NotAsked, null, null, [])],
            Universes.Of("500"),
            string.Empty));

        var page = Drawn(22);

        // Its picks' mean is worked from their prices alone, as every pick's result is, and the tile says so.
        // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
        Assert.Contains("<b class=\"cu-figure\">-$0.79</b><span class=\"cu-label\">per $1 risked, before trading costs</span>", page, StringComparison.Ordinal);
        Assert.Contains("<b class=\"cu-figure\">22 of 30</b>", page, StringComparison.Ordinal);
        Assert.Contains("<b class=\"cu-figure\">Reached</b>", Drawn(30), StringComparison.Ordinal);
        Assert.Equal(3, Regex.Matches(page, "<i data-held></i>").Count);
        Assert.Single(Regex.Matches(page, "<i></i>"));
        Assert.Equal(["c", "d", "b"], Regex.Matches(page, "data-fact=\"([a-z])\"").Select(match => match.Groups[1].Value));
        Assert.Contains("<span class=\"lp-hbar\" data-loss style=\"width:100%\"></span>-$0.50", page, StringComparison.Ordinal);
        Assert.Contains("<span class=\"lp-hbar\" style=\"width:50%\"></span>+$0.25", page, StringComparison.Ordinal);
        Assert.Contains("<p class=\"lm-small\" data-facts=\"3\">All 3 facts are listed, those with closed picks first.</p>", page, StringComparison.Ordinal);
    }
}
