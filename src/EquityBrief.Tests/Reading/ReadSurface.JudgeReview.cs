using System.Net;
using System.Text.Json;
using EquityBrief.Core.Judge;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The AI judge's review under the Improvement loop: the index the menu reads, its weeks newest first, the newest open and the
// earlier folded; a version failing live leading its week; each part's rows; and each ask with its reason and whether a Sunday
// run has answered it.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public partial class ReadSurface
{
    // Section 15.29's three regions.
    internal static string[] JudgeReviewPageRows =>
    [
        CheckReach.Key("15.29 The AI judge's review", "The newest week"),
        CheckReach.Key("15.29 The AI judge's review", "Earlier weeks"),
        CheckReach.Key("15.29 The AI judge's review", "No review yet"),
    ];

    [Fact]
    public async Task TheReviewPageDrawsTheIndexsWeeksNewestFirstEachFailingVersionFirstAndEachAskWithItsReason()
    {
        using var store = new TemporaryStore().Migrated();
        var field = JudgeFacts.Placed[0];
        var lean = new ReviewLean(field, JudgeReview.LabelOf(field), 9, 2, 36);

        void Review(long id, string index, string week, string? failing, string outcome, string? sentence, int weeks)
        {
            var figures = new ReviewFigures(36, 14, -0.04, [lean], [new ReviewReason(field, lean.Label, 20, 18, 0.12)], [new ReviewRule(1, "a rule of its own", 0.21, 300, 0.1, 6)], failing, failing is null ? null : 2);

            store.Execute(
                "INSERT INTO judge_review (id, run_id, index_code, week, closed, figures, leanings, counted, failing, outcome, sentence, written_at) VALUES "
                + $"({id}, 'r{id}', '{index}', '{week}', 36, '{JsonSerializer.Serialize(figures).Replace("'", "''")}', '[]', '{JsonSerializer.Serialize(new[] { new ReviewCounted(field, weeks, weeks >= JudgeReview.Weeks) })}', {(failing is null ? "NULL" : $"'{failing}'")}, '{outcome}', {(sentence is null ? "NULL" : $"'{sentence}'")}, '{week}T13:00:00Z');");
        }

        Review(1, "GSPC", "2026-11-29", null, JudgeReview.NotAsked, null, 3);
        Review(2, "GSPC", "2026-12-06", "Trailing the S&P 500 fund and random picks over its last 36 closed picks.", JudgeReview.Written, "It loses where this reading stands high.", 4);
        Review(3, "MID", "2026-12-13", null, JudgeReview.NotAsked, null, 1);

        store.Execute(
            "INSERT INTO judge_review_ask (id, review_id, index_code, place, kind, made, reading, words, reason, written_at) VALUES "
            + "(1, 2, 'GSPC', 1, 'a replacement rule', 2, NULL, 'A rule to replace version 2, which is failing live: Trailing.', 'failing live', '2026-12-06T13:00:00Z'), "
            + $"(2, 2, 'GSPC', 2, 'a new rule', NULL, '{field}', 'A new rule that would leave out the stocks highest in it, where its losers sat.', 'The AI judge''s review', '2026-12-06T13:00:00Z');");
        store.Execute(
            "INSERT INTO picker_rule (run_id, index_code, ask, line, words, reason, outcome, written_at, review_ask_id) VALUES "
            + "('p', 'GSPC', 1, 'l', 'Its replacement rule', 'r', 'tested', '2026-12-13T13:05:00Z', 1);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/review?universe=500"));

        Assert.Contains("data-reviews=\"2\"", page, StringComparison.Ordinal);
        Assert.Contains("The week of Sunday 6 Dec 2026, newest first", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("data-week=\"2026-12-06\"", StringComparison.Ordinal) < page.IndexOf("data-week=\"2026-11-29\"", StringComparison.Ordinal), "the newest week is drawn first");
        Assert.Contains("<details class=\"pm-sum\" data-week=\"2026-11-29\"><summary>The week of Sunday 29 Nov 2026</summary>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-12-13", page, StringComparison.Ordinal);

        var newest = page[page.IndexOf("data-week=\"2026-12-06\"", StringComparison.Ordinal)..page.IndexOf("<details", StringComparison.Ordinal)];

        Assert.True(newest.IndexOf("data-failing=\"2\"", StringComparison.Ordinal) < newest.IndexOf("1. Where it loses", StringComparison.Ordinal), "a version failing live leads its week");
        Assert.Contains("\"<span data-as-filed>It loses where this reading stands high.</span>\"", newest, StringComparison.Ordinal);
        Assert.Contains($"data-reading=\"{field}\" data-counts=\"true\"", newest, StringComparison.Ordinal);
        Assert.Contains("tenth 9 of 10", newest, StringComparison.Ordinal);
        Assert.Contains("+$0.12", newest, StringComparison.Ordinal);
        Assert.Contains("Answered on Sunday 13 Dec 2026: \"Its replacement rule\", tested.", newest, StringComparison.Ordinal);
        Assert.Contains("Its reason: The AI judge's review. Enters Sunday 13 Dec 2026's ideas.", newest, StringComparison.Ordinal);
        Assert.Contains("Its reason: failing live.", newest, StringComparison.Ordinal);

        var older = page[page.IndexOf("<details", StringComparison.Ordinal)..];

        Assert.Contains("data-not-asked", older, StringComparison.Ordinal);
        Assert.Contains("Not yet: held 3 of 4 weeks", older, StringComparison.Ordinal);

        var mid = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/review?universe=400"));

        Assert.Contains("data-reviews=\"1\"", mid, StringComparison.Ordinal);
        Assert.Contains("No failure pattern counts yet in the S&P 400", mid, StringComparison.Ordinal);

        var empty = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/review?universe=600"));

        Assert.Contains("data-card=\"review-none\"", empty, StringComparison.Ordinal);

        // What the picker learns draws the index's newest review under its reviews' part, with the link to every week's.
        var learns = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/picker-learns?universe=500&part=reviews"));

        Assert.Contains("<h2>The week of Sunday 6 Dec 2026</h2>", learns, StringComparison.Ordinal);
        Assert.Contains("\"<span data-as-filed>It loses where this reading stands high.</span>\"", learns, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"{SinglePageApp.ReviewRoute}?universe=500\">Every week's review, newest first</a>", learns, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.NoReviewsYet, WebUtility.HtmlDecode(await client.GetStringAsync("/screens/picker-learns?universe=600&part=reviews")), StringComparison.Ordinal);

        var shell = await client.GetStringAsync("/");

        Assert.Contains($"<a href=\"{SinglePageApp.ReviewRoute}\" data-view=\"review\">{SinglePageApp.ReviewName}</a>", WebUtility.HtmlDecode(shell), StringComparison.Ordinal);
        Assert.Contains("fetch('/screens/loop/review'", shell, StringComparison.Ordinal);
    }
}
