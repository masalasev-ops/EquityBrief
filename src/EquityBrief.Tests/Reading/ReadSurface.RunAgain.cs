using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Reading;

// read-surface: a month tested again on an index, over a constructed store. The pages read the newer run; the earlier is a choice
// of the status line's menu of runs with its day and the strategies whose rule it measured in other words, opens from there with
// its own changes under the line in red, and every stored row of it stands; a month tested once says nothing of it.
// see: A month tested again reads its newest run and keeps each earlier one marked with the old rules it measured
public partial class ReadSurface
{
    [Fact]
    public async Task AMonthTestedAgainReadsItsNewestRunAndOpensTheEarlierOneMarkedWithTheOldRulesItMeasured()
    {
        using var store = await LoopRedesignStore();
        var first = RedesignRun("GSPC", "2026-10");
        const string again = "loop-test-GSPC-20261014T163000Z";

        // The test run again a fortnight on: the pullback and the breakout measured on rules whose words moved, the rest on the same.
        store.Execute($"INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds) VALUES ('{again}', '2026-10', 'GSPC', '2026-10-13', '2026-10-14T16:30:00Z', '2026-10-14T17:30:00Z', 5);");
        store.Execute(
            "INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change, rule_left_out, change_left_out) "
            + $"SELECT '{again}', index_code, family, proposal, words, CASE WHEN family IN ('pullback', 'breakout') THEN current_words || ', with its plan' ELSE current_words END, unit, units, blocks, CASE WHEN family = 'breakout' THEN 0.2 ELSE adjusted END, 0, stable, counted, better, trimmed, counts, detectable, stable_folds, 0, finding, change, rule_left_out, change_left_out "
            + $"FROM loop_proposal WHERE run_id = '{first}';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync("/screens" + address));

        var newest = await Page("/loop?universe=500");
        var opened = $"#/loop?universe=500&month=2026-10&run={first}";

        Assert.Contains($"data-run=\"{again}\"", newest, StringComparison.Ordinal);
        Assert.Equal(
            "October 2026's run, tested again 14 Oct 2026.",
            PlainText(Regex.Match(newest, "<span class=\"loop-monthly\"[^>]*data-run-again=\"newest\">.*?</span>", RegexOptions.Singleline).Value));
        Assert.Contains(
            $"<option value=\"{opened}\" data-earlier-run=\"{first}\" data-old-rules=\"pullback breakout\">October 2026, the earlier test of 1 Oct 2026, measured on the old rules of Bounce in an uptrend and Breakout</option>",
            newest,
            StringComparison.Ordinal);
        Assert.Equal("Breakout 1 change tested · nearest about 1 in 5, needs about 1 in 240 · none passed Open Breakout's page", MonthGroupsOf(newest).Single(group => group.Family == "breakout").Head);

        // The earlier run opened: its own changes as it stored them, marked in red, with the way to the newest, and every link of the
        // page's own keeping it.
        var earlier = await Page(opened[1..]);

        Assert.Contains($"data-run=\"{first}\"", earlier, StringComparison.Ordinal);
        Assert.Contains(" data-run-again=\"earlier\" data-old-rules=\"pullback breakout\">October 2026's earlier test, of 1 Oct 2026, measured on the old rules of Bounce in an uptrend and Breakout; every page reads the newest, of 14 Oct 2026. <a href=\"#/loop?universe=500&month=2026-10\">Open the newest.</a></span>", earlier, StringComparison.Ordinal);
        Assert.Contains("<span class=\"loop-monthly lp-differs\"", earlier, StringComparison.Ordinal);
        Assert.Equal("Breakout 1 change tested · nearest about 1 in 100, needs about 1 in 240 · none passed Open Breakout's page", MonthGroupsOf(earlier).Single(group => group.Family == "breakout").Head);
        Assert.Contains($"{opened}&strategy=breakout\"", earlier, StringComparison.Ordinal);
        Assert.Contains($"{opened}&changes=breakout\"", earlier, StringComparison.Ordinal);
        Assert.Contains($"data-run=\"{first}\"", await Page($"{opened[1..]}&strategy=breakout"), StringComparison.Ordinal);

        // Both runs' rows stand, a run no month holds reads the newest, and a month tested once says nothing of it.
        Assert.Equal(["7", "7"], Query(store, $"SELECT COUNT(*) FROM loop_proposal WHERE run_id IN ('{first}', '{again}') GROUP BY run_id;"));
        Assert.Contains($"data-run=\"{again}\"", await Page("/loop?universe=500&run=nothing"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-run-again", await Page("/loop?universe=400"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-run-again", await Page("/loop?universe=500&month=2026-09"), StringComparison.Ordinal);
    }
}
