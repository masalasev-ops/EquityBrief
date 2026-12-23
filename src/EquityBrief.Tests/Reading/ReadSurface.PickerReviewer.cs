using System.Net;
using EquityBrief.Core.Judge;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A pick's card on the AI stock picker's page drawing the reviewer's past cases under the pick's own plan, with what the night's
// random picks from its index made beside them.
// see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
public partial class ReadSurface
{
    // Section 15.26's row of a pick's past cases.
    internal static string[] PickerReviewRows => [CheckReach.Key("15.26 The AI stock picker", "A pick's past cases")];

    [Fact]
    public async Task APicksCardDrawsTheReviewersPastCasesUnderItsOwnPlanWithTheNightsRandomPicksBeside()
    {
        using var store = new TemporaryStore().Migrated();
        var hold = JudgeMenu.Holds[0].Words;
        var family = PickerReviewed.FamilyOf(hold, JudgeMenu.Whole);

        store.Execute(
            "INSERT INTO judge_pin (id, reading_pin_id, model, file, sha256, size, modified, context, prompt_version, written_at) VALUES "
            + $"(1, 1, 'm', 'f', 's', 1, '2026-11-01T00:00:00Z', 8192, '{JudgePrompt.Version}', '2026-12-03T01:00:00Z');");
        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code) VALUES "
            + "('judge-pick-1', '2026-12-03', 'v', 1, 20261203, 'picked', '2026-12-03T23:00:00Z', '2026-12-03T23:10:00Z', 4, 2, 2, 0, '', 'GSPC');");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields) VALUES "
            + $"('2026-12-03', 1, 'judge-pick-1', 'GSPC', 'BBB', '{hold}', '{JudgeMenu.Whole}', 'Buying back its shares.', '100', 2.0, '98', '104', NULL, NULL), "
            + $"('2026-12-03', 2, 'judge-pick-1', 'GSPC', 'CCC', '{hold}', '{JudgeMenu.HalfThenGiveUp}', 'Raised its outlook.', '100', 2.0, '98', '104', '2', NULL);");
        store.Execute(
            "INSERT INTO judge_fact (index_code, session_date, ticker, version, fields, row_text, sheet_text, written_at, run_id) VALUES "
            + "('GSPC', '2026-12-03', 'BBB', 'v', '{\"sector\":\"Energy\"}', 'r', 's', '2026-12-03T23:00:00Z', 'f'), ('GSPC', '2026-12-03', 'CCC', 'v', '{\"sector\":\"Energy\"}', 'r', 's', '2026-12-03T23:00:00Z', 'f');");
        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES "
            + "('BBB', '2026-12-03', '100', '100', '100', '100', 1000, 'eod', '2026-12-03T22:00:00Z'), ('CCC', '2026-12-03', '100', '100', '100', '100', 1000, 'eod', '2026-12-03T22:00:00Z');");
        store.Execute(
            "INSERT INTO review (night, index_code, family, kind, ticker, pass, cases, reached, mean, matched_on, run_id) VALUES "
            + $"('2026-12-03', 'GSPC', '{family}', 'pick', 'BBB', 1, 48, 24, 0.5, 'rsi', 'r'), "
            + $"('2026-12-03', 'GSPC', '{PickerReviewed.FamilyOf(hold, JudgeMenu.HalfThenGiveUp)}', 'pick', 'CCC', 1, 40, 26, 0.25, 'rsi', 'r'), "
            + $"('2026-12-03', 'GSPC', '{family}', 'random', 'R1', 1, 40, 10, 0.1, 'rsi', 'r'), "
            + $"('2026-12-03', 'GSPC', '{family}', 'random', 'R2', 1, 40, 10, 0.3, 'rsi', 'r');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge"));
        var card = Assert.Single(Blocks(page, "<article class=\"home-idea judge-card\" data-ticker=\"BBB\">.*?</article>"));

        Assert.Contains("data-cases=\"48\"", card, StringComparison.Ordinal);
        Assert.Contains($"of the 48 most like it under {Core.Loop.PickerCases.PlanWords(hold, JudgeMenu.Whole)}, 24 (50%) reached the take-profit before the stop; on average $0.50 made or lost per $1 risked after trading costs.", card, StringComparison.Ordinal);
        Assert.Contains("data-random=\"0.2\"", card, StringComparison.Ordinal);
        Assert.Contains("Random picks, 100 of the night's members drawn at random of the S&P 500, under the same plan and matched the same way, made $0.20 per $1 risked on average by their past cases after trading costs.", card, StringComparison.Ordinal);

        // The night's other pick sells half and trails the rest, so a case of its sold at its risen stop counts beside one at its
        // take-profit, and its line says so.
        var trailing = Assert.Single(Blocks(page, "<article class=\"home-idea judge-card\" data-ticker=\"CCC\">.*?</article>"));

        Assert.Contains($"of the 40 most like it under {Core.Loop.PickerCases.PlanWords(hold, JudgeMenu.HalfThenGiveUp)}, 26 (65%) reached the take-profit or were sold at a stop that had risen; on average $0.25 made or lost per $1 risked after trading costs.", trailing, StringComparison.Ordinal);
    }
}
