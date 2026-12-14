using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A code of twelve or more hexadecimal characters, a fitted score's, a commit's, a model file's or a prompt's: in no page's
// words and beneath no pointer but in a field that copies it, the sweep failing a page that draws one elsewhere.
// see: No page draws a code of twelve or more hexadecimal characters outside a field that copies it, and the sweep fails one that does
public partial class ReadSurface
{
    const string ScoreCode = "378e1c91b779860e";

    [Fact]
    public void TheSweepFailsACodeOutsideAFieldThatCopiesItAndPassesOneInsideAndEveryOtherFigure()
    {
        foreach (var drawn in new[]
        {
            $"<p>orders tonight's picks by the score fitted to past setups {ScoreCode}.</p>",
            "<td>file a586dac572e6, prompt 6961b8788e0c</td>",
            $"<p title=\"{ScoreCode}\">The learned score.</p>",
            "<td>built from 00e14aa0a641, build reused</td>",
        })
        {
            Assert.EndsWith(": a code outside a field that copies it", Assert.Single(SiteSweep.Leftovers(drawn)), StringComparison.Ordinal);
            Assert.Empty(SiteSweep.Leftovers(CopyFields.Drawn(Regex.Replace(drawn, " title=\"[^\"]*\"", string.Empty))));
        }

        // Eleven characters, a figure with no letter in it, a word, a longer mark of letters past f, and a code a page keeps on
        // an attribute and draws nowhere.
        foreach (var passed in new[] { "<td>a586dac572e</td>", "<td>0.4003984063745 of 123456789012</td>", "<p>acknowledged</p>", "<td>x586dac572e6f1</td>", $"<p data-hash=\"{ScoreCode}\">The learned score.</p>" })
        {
            Assert.Empty(SiteSweep.Leftovers(passed));
        }
    }

    [Fact]
    public void ACodeIsPutInItsFieldWithTheWordsAroundItAsTheyWereAndNothingInATagIsTouched()
    {
        const string Page = "<p class=\"ns-built\" data-commit=\"00e14aa0a641\">Built from 00e14aa0a641, build reused.</p><script>const at = 'd4d4308bf11d';</script>";

        Assert.Equal(
            "<p class=\"ns-built\" data-commit=\"00e14aa0a641\">Built from <button type=\"button\" class=\"copy-field\" data-copy=\"00e14aa0a641\" title=\"Press to copy\">00e14aa0a641</button>, build reused.</p><script>const at = 'd4d4308bf11d';</script>",
            CopyFields.Drawn(Page));
        Assert.Equal(CopyFields.Drawn(Page), CopyFields.Drawn(CopyFields.Drawn(Page)));
    }

    // A change whose order is a fitted score's, stored with the score's code in its words and in each test year's chosen
    // setting, on all three indices: the strategy's page draws the score by name and its code nowhere, the stored words kept.
    [Fact]
    public async Task AFittedScoresCodeIsDrawnNowhereOnByStrategy()
    {
        using var store = new TemporaryStore().Migrated();
        var words = $"orders tonight's picks by the score fitted to past setups {ScoreCode}";

        foreach (var (index, _) in Indices)
        {
            var run = $"loop-code-{index}-20261107T120000Z";

            store.Execute($"INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds) VALUES ('{run}', '2026-11', '{index}', '2026-11-06', '2026-11-07T12:00:00Z', '2026-11-07T12:30:00Z', 5);");
            store.Execute(
                "INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change) "
                + $"VALUES ('{run}', '{index}', '{DipRule.Name}', 'the learned order', '{words.Replace("'", "''", StringComparison.Ordinal)}', 'the dip rule today', 'risks', 400, 19, 0.5, 0, 0, 5, 2, 1.0, 1, 0.2, 5, 0, NULL, NULL);");

            foreach (var year in Enumerable.Range(2021, 5))
            {
                store.Execute(
                    "INSERT INTO loop_test (run_id, index_code, family, proposal, year, complete, chosen, current_units, proposed_units, current_total, proposed_total) "
                    + string.Create(CultureInfo.InvariantCulture, $"VALUES ('{run}', '{index}', '{DipRule.Name}', 'the learned order', {year}, 1, '{words.Replace("'", "''", StringComparison.Ordinal)}', 30, 1181, 1.5, 1503.95);"));
            }
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        // The app's page carries the press that copies a field.
        Assert.Contains("closest('[data-copy]')", await client.GetStringAsync("/"), StringComparison.Ordinal);

        foreach (var universe in new[] { "500", "400", "600" })
        {
            var page = await client.GetStringAsync($"/screens/loop?universe={universe}&month=2026-11&strategy={DipRule.Name}");
            var seen = WebUtility.HtmlDecode(Regex.Replace(page, "<[^>]+>", " "));

            Assert.Contains("by the score fitted to past setups", seen, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(ScoreCode, seen, StringComparison.Ordinal);
            Assert.DoesNotMatch("title=\"[^\"]*" + ScoreCode, page);
            Assert.Matches("data-(words|chosen)=\"[^\"]*" + ScoreCode + "\"", page);
        }
    }
}
