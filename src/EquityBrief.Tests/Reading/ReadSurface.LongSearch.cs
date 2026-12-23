using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// 23.8's row of the long history on the Loop page: each family's newest search over the long history and each price family's
// newest buy and sell points on the index, a family's newest by the order written, read back over a constructed store, and
// the line drawn where neither is stored.
// see: Every price family's traded plan's buy and sell points are tested over the long history and one combination is recommended a family an index
public partial class ReadSurface
{
    const string LongPage = "/screens/loop?part=long";

    internal static string[] LongSearchPageRows => [CheckReach.Key(Scope.LoopPage, "The long history")];

    [Fact]
    public async Task TheLoopPageDrawsEachFamilysNewestLongSearchAndPlanPoints()
    {
        using var store = new TemporaryStore().Migrated();

        // Two breakout searches on the S&P 500, the later naming a setting and passing; one on the S&P 400, which the S&P 500's
        // page does not draw; and the pullback's buy and sell points beside the traded plan's.
        store.Execute(@"
            INSERT INTO long_search (run_id, index_code, family, through, first_test_year, words, current_words, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, stable_folds, searches, passed, years, fund_units, fund_edge, current_fund_edge, rule_left_out, change_left_out) VALUES
                ('r1', 'GSPC', 'breakout', '2026-11-06', 2008, NULL, 'rule today', 100, 20, 0.5, 0, 0, 10, 4, 0.1, 0, 0, 7, 0, '[]', 0, NULL, NULL, NULL, NULL),
                ('r2', 'GSPC', 'breakout', '2026-11-06', 2008, 'a wider stop', 'rule today', 1619, 60, 0.0123, 1, 1, 14, 9, 2.5, 1, 12, 7, 1, '[]', 1600, 0.4, 0.1, 31, 6),
                ('r3', 'MID', 'drift', '2026-11-06', 2016, 'other', 'rule today', 50, 10, 0.9, 0, 0, 5, 1, 0.1, 0, 0, 4, 0, '[]', 0, NULL, NULL, NULL, NULL);
            INSERT INTO plan_point (run_id, index_code, family, through, setups, combination, picks, fills, fill_rate, hit_rate, break_even, result_per_pick, edge_per_pick, edge_per_fill, days_held, worst_drawdown, traded_fills, traded_edge_per_pick, later_fills, later_edge_per_pick, traded_later_edge_per_pick, fund_edge_per_pick, traded_fund_edge_per_pick, later_fund_edge_per_pick, traded_later_fund_edge_per_pick) VALUES
                ('p1', 'GSPC', 'pullback', '2026-11-06', 3202, 'the second zone within 20 sessions, the rule''s stop, the time limit alone', 3185, 2048, 0.643, 0.5, 0.4, 0.3, 0.292, 0.45, 30.5, 12.0, 3162, -0.135, 900, 0.05, -0.02, 0.15, -0.1, -0.03, -0.2);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(LongPage));

        string Row(string table, string family) => Regex.Replace(
            Regex.Match(Regex.Match(page, $"<table[^>]*data-table=\"{table}\".*?</table>", RegexOptions.Singleline).Value, $"<tr data-family=\"{family}\"[^>]*>(.*?)</tr>", RegexOptions.Singleline).Groups[1].Value,
            "(?:<[^>]+>)+",
            "|");

        Assert.Contains("data-card=\"loop-long\"", page, StringComparison.Ordinal);
        Assert.Equal("|Breakout|2008|rule today|a wider stop|Left out, as your paper accounts would refuse them: 31 of the rule's trades and 6 of the change's.|1,619|about 1 in 81, needs about 1 in 240|9 of 14|+$0.400|the rule +$0.100|Passed|", Row("long-search", "breakout"));
        Assert.Equal(string.Empty, Row("long-search", "drift"));
        // The page reads every stored word through the reader's phrases, sessions among them.
        Assert.Equal("|Bounce in an uptrend|the second zone within 20 trading days, the rule's stop, the time limit alone|2,048|64%|+$0.292| · today -$0.135|+$0.050| · today -$0.020|+$0.150|from 2019 -$0.030|", Row("plan-points", "pullback"));

        // From the second 23.10 correction of 2026-11-13, item (g) of the operator's order: the figures from 2019 were also read
        // in choosing the plans on 2026-11-10, the stop's width and the entry's distance, so the note says they read high and that a
        // plan's own record from its start is its test, and no longer that those years are ones it was not picked on.
        var note = Regex.Match(page, "<p class=\"card-note\" data-long-note=\"chosen\">(.*?)</p>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Contains("its gains from 2019 were also used to choose how far under the close it buys and how far under the buy it gives up, so they look high too", note, StringComparison.Ordinal);
        Assert.Contains("each plan's own record from the day it started trading is its real test", note, StringComparison.Ordinal);
        Assert.DoesNotContain("not picked on", page, StringComparison.Ordinal);

        // The page opens on what it asks and links each of its cards, and a search it measured no revision for draws no note.
        Assert.Equal(
            ["loop-long", "loop-plans", "loop-ranges", "loop-pullbacks", "loop-recipes"],
            Regex.Matches(Regex.Match(page, "<p data-contents>.*?</p>").Value, "&at=([a-z-]+)\"").Select(link => link.Groups[1].Value));
        Assert.Contains("<b data-long-said>1 of 1 searches over the long history passed, and 1 of 1 strategies have a recommended way to buy and sell. None of it changes anything until you say so.</b>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("lp-differs", page, StringComparison.Ordinal);

        // Each span's two stored figures are two bars on the table's one scale, the widest of the four, 0.292, at 90 wide.
        var early = Regex.Match(page, "<td data-span=\"early\">.*?</td>").Value;

        Assert.Contains("<i class=\"lp-hbar\" style=\"width:90px\"></i><i class=\"lp-hbar\" data-today data-loss style=\"width:41.6px\"></i>", early, StringComparison.Ordinal);

        // A search stored before the tester read the accounts' gates says that it counts such trades.
        store.Execute("UPDATE long_search SET rule_left_out = NULL, change_left_out = NULL;");
        page = WebUtility.HtmlDecode(await client.GetStringAsync(LongPage));

        Assert.Contains($"|{LeftOutCounts.CountsThem}.|", Row("long-search", "breakout"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLoopPageSaysWhereNoLongSearchIsStored()
    {
        using var store = new TemporaryStore().Migrated();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(LongPage));

        Assert.Contains("data-long-search=\"none\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-table=\"long-search\"", page, StringComparison.Ordinal);
    }
}
