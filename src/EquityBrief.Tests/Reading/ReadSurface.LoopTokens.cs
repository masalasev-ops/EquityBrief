using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The Improvement loop's pages as the site sweep reads them: every month and every strategy on all three indices, served over a
// constructed store whose dip change and each test year's chosen setting are stored by the key the monthly run keeps them under,
// each drawn page held to the sweep's own words a page should never draw.
// see: Every idea on the Improvement loop's pages is said in plain words first, its readings named plainly and its grammar line kept as tested
public partial class ReadSurface
{
    // Three indices, two months each and each strategy's page beside the month's own: 3 x 2 x (1 + the strategies) pages, every
    // one drawing the dip's change and its five years with no key and its value, no name joined by underscores and no blank.
    [Fact]
    public async Task EveryLoopPageOnEveryIndexMonthAndStrategyDrawsNoWordTheSiteSweepFails()
    {
        using var store = new TemporaryStore().Migrated();
        string[] months = ["2026-10", "2026-11"];
        const string Key = "drop=-3|trend=200|exit=65|limit=10|stop=3|market=0";

        foreach (var (index, _) in Indices)
        {
            foreach (var month in months)
            {
                var run = $"loop-test-{index}-{month.Replace("-", string.Empty, StringComparison.Ordinal)}07T120000Z";

                store.Execute($"INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds) VALUES ('{run}', '{month}', '{index}', '{month}-06', '{month}-07T12:00:00Z', '{month}-07T12:30:00Z', 5);");
                store.Execute(
                    "INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change) "
                    + $"VALUES ('{run}', '{index}', '{DipRule.Name}', 'the grid with the market check, at the next open', 'the grid with the market check, at the next open: {Key}', 'the dip rule today', 'risks', 400, 19, 0.82, 0, 0, 4, 2, -0.5, 1, 0.1, 3, 0, 'the top fifth''s 24256 at -+0.000 risks against the bottom fifth''s 24255 at +0.021 risks', NULL);");

                foreach (var year in Enumerable.Range(2021, 5))
                {
                    store.Execute(
                        "INSERT INTO loop_test (run_id, index_code, family, proposal, year, complete, chosen, current_units, proposed_units, current_total, proposed_total) "
                        + string.Create(CultureInfo.InvariantCulture, $"VALUES ('{run}', '{index}', '{DipRule.Name}', 'the grid with the market check, at the next open', {year}, 1, '{Key}', 30, 1181, 1.5, 1503.95);"));
                }
            }
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var read = 0;
        var drewTheYears = 0;
        var drewTheNought = 0;
        var drewTheThousands = 0;

        foreach (var (_, universe) in Indices)
        {
            foreach (var month in months)
            {
                foreach (var strategy in new string?[] { null }.Concat(LoopDecisions.LoopFamilies))
                {
                    var address = $"/screens/loop?universe={universe}&month={month}" + (strategy is null ? string.Empty : "&strategy=" + strategy);
                    var page = await client.GetStringAsync(address);

                    Assert.Empty(SiteSweep.Leftovers(page).Select(found => address + ": " + found));
                    read++;
                    drewTheNought += Regex.Replace(WebUtility.HtmlDecode(page), "<[^>]+>", string.Empty).Contains("top fifth's 24256 at $0.000 per $1 risked against the bottom fifth's 24255 at +0.021 per $1 risked", StringComparison.Ordinal) ? 1 : 0;
                    drewTheThousands += Regex.Count(WithoutPhoneHeads(WebUtility.HtmlDecode(page)), Regex.Escape("+$1,503.95</span> in all, risking $1 on each of 1,181 trades</td>")) == 5 ? 1 : 0;
                    drewTheYears +=WithoutPhoneHeads(WebUtility.HtmlDecode(page)).Contains("<td data-chosen=\"" + Key + "\">A fall of 3 moves", StringComparison.Ordinal) ? 1 : 0;
                }
            }
        }

        Assert.Equal(3 * months.Length * (1 + LoopDecisions.LoopFamilies.Count), read);
        Assert.Equal(3 * months.Length, drewTheYears);
        Assert.Equal(3 * months.Length, drewTheNought);
        Assert.Equal(3 * months.Length, drewTheThousands);
    }

    static readonly (string Index, string Universe)[] Indices = [("GSPC", "500"), ("MID", "400"), ("SML", "600")];
}
