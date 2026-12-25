using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: each change still being judged on the Improvement loop over a constructed store, opening on the one line its
// state needs, its newest run's test drawn first with every earlier run's beneath it and what changed between them, and each
// year's difference in dollars on the account set.
// see: Each change on the Improvement loop says first whether anything is needed from the operator, and draws its newest run first
public partial class ReadSurface
{
    const string FailedSince = "the change the newest run did not pass";

    const string PassedAgain = "the change the newest run passed again";

    static string VolumeOf(double multiple) =>
        LoopChange.OfHooks(new Dictionary<string, double>(StringComparer.Ordinal) { [BreakoutCandidate.VolumeMultipleParameter] = multiple }).Json;

    // Two changes to the S&P 500's breakout that passed September's run and run on paper since, each tested again in October: one
    // short there and the other passing again.
    static async Task<TemporaryStore> ChangesOnPaperStore()
    {
        var store = await LoopRedesignStore();

        foreach (var (id, proposal, multiple) in new[] { (9101L, FailedSince, 2.5), (9102L, PassedAgain, 3.0) })
        {
            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
                + $"({id}, 'the breakout rule, volume at {multiple.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} times its average', 'rule', 'test', '{BreakoutCandidate.EvaluatorName}', '{CandidateEvaluator.Write(BreakoutCandidate.ParametersOf(BreakoutRule.Live with { VolumeMultiple = multiple }))}', 'v', '{CandidateFamily.Registered}', NULL, '2026-10-02T11:30:00Z', NULL);");

            var again = proposal == PassedAgain;

            foreach (var (month, passed, units, better, adjusted, trimmed, left) in new[]
            {
                ("2026-09", true, 400, 3, "0.001", "1.5", "NULL, NULL"),
                ("2026-10", again, 420, again ? 4 : 2, again ? "0.002" : "0.05", again ? "2" : "-0.5", "14, 9"),
            })
            {
                store.Execute(
                    "INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change, rule_left_out, change_left_out) "
                    + $"VALUES ('{RedesignRun("GSPC", month)}', 'GSPC', 'breakout', '{proposal}', 'volume at {multiple.ToString(System.Globalization.CultureInfo.InvariantCulture)} times', 'the breakout rule today', 'risks', {units}, 19, {adjusted}, {(passed ? 1 : 0)}, {(passed ? 1 : 0)}, 5, {better}, {trimmed}, 1, 0.1, 3, {(passed ? 1 : 0)}, NULL, '{VolumeOf(multiple)}', {left});");
            }

            // Each year's total today, then with the change, in gain for each $1 risked.
            store.Execute(
                "INSERT INTO loop_test (run_id, index_code, family, proposal, year, complete, chosen, current_units, proposed_units, current_total, proposed_total) VALUES "
                + $"('{RedesignRun("GSPC", "2026-09")}', 'GSPC', 'breakout', '{proposal}', 2024, 1, 'a', 60, 55, 2.5, 4.0), "
                + $"('{RedesignRun("GSPC", "2026-10")}', 'GSPC', 'breakout', '{proposal}', 2024, 1, 'a', 60, 55, 2.5, {(again ? "2.75" : "1.0")}), "
                + $"('{RedesignRun("GSPC", "2026-10")}', 'GSPC', 'breakout', '{proposal}', 2025, 1, 'a', 60, 55, -1.25, -1.25);");
        }

        return store;
    }

    static string StillCard(string page, string proposal) =>
        Assert.Single(Blocks(page, $"<li class=\"cu-still\" data-still=\"breakout\\|{Regex.Escape(proposal)}\".*?(?=<li class=\"cu-still\"|</ul></)"));

    // Read while every change of a strategy is refused and before that began: the change its newest run did not pass waits for the
    // next run, the one it passed waits for the page a strategy is changed from, and before that began the same change asks for the
    // operator's word.
    // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
    [Fact]
    public async Task EachChangeStillJudgedOpensOnTheLineItsStateNeeds()
    {
        using var store = await ChangesOnPaperStore();
        using var refusing = new Host(store.Root);
        using var free = new Host(store.Root, BeforeTheFreeze);
        using var within = refusing.CreateClient();
        using var outside = free.CreateClient();

        var page = WebUtility.HtmlDecode(await within.GetStringAsync("/screens/loop?universe=500"));
        var after = WebUtility.HtmlDecode(await outside.GetStringAsync("/screens/loop?universe=500"));

        static string Opens(string card) => Regex.Match(card, "<div class=\"cu-change\"[^>]*>(<p class=\"cu-need\".*?</p>)").Groups[1].Value;

        Assert.Equal(
            "<p class=\"cu-need\" data-need=\"paper\">Nothing for you to do. It runs on paper beside today's rule and is tested again at the run of 7 Nov 2026. If it passes, it comes to you on the case for a promotion.</p>",
            Opens(StillCard(page, FailedSince)));
        Assert.Equal(
            $"<p class=\"cu-need\" data-need=\"passed\">{ReaderText.Words("Nothing for you to do yet. It has passed, but a strategy changes only from the page that explains how its new revision beats the running one, and that page is not built yet.")}</p>",
            Opens(StillCard(page, PassedAgain)));
        Assert.Matches(
            "^<p class=\"cu-need\" data-need=\"word\"><a href=\"#/loop[^\"]*universe=500\">Needs your word</a></p>$",
            Opens(StillCard(after, PassedAgain)));
        Assert.EndsWith("If it passes, it comes to you on the case for a promotion.</p>", Opens(StillCard(after, FailedSince)), StringComparison.Ordinal);

        // Its pill says the same state, and none of its opening lines is a sentence the sweep finds repeated.
        Assert.Contains("data-state=\"paper\">On paper</span>", StillCard(page, FailedSince), StringComparison.Ordinal);
        Assert.Contains("data-state=\"approved\">Passed</span>", StillCard(page, PassedAgain), StringComparison.Ordinal);
        Assert.Contains("data-state=\"waiting\">Waiting for you</span>", StillCard(after, PassedAgain), StringComparison.Ordinal);
        Assert.Empty(RepeatedSentences.Past(PageWords.Sent(page)));
        Assert.Contains("data-count-of", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChangeTestedByTwoRunsDrawsTheNewerFirstWithWhatChangedBetweenThem()
    {
        using var store = await ChangesOnPaperStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var card = StillCard(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=500")), FailedSince);

        Assert.Equal(
            [
                "2026-10 0 Did not pass the October 2026 run",
                "2026-09 1 Passed the September 2026 run, counting trades the paper accounts would refuse",
            ],
            Regex.Matches(card, "<h4 class=\"cu-test\" data-test=\"([0-9-]+)\" data-passed=\"([01])\">(.*?)</h4>").Select(test => $"{test.Groups[1].Value} {test.Groups[2].Value} {test.Groups[3].Value}"));

        // The four checks of each, the newer's first.
        Assert.Equal(
            ["gate false", "stable false", "trimmed false", "counts true", "gate true", "stable true", "trimmed true", "counts true"],
            Regex.Matches(card, "<li data-part=\"([a-z]+)\" data-met=\"(true|false)\"").Select(check => check.Groups[1].Value + " " + check.Groups[2].Value));
        Assert.Single(Blocks(card, "<p class=\"cu-between\".*?</p>"));
        Assert.Contains(
            "<p class=\"cu-between\" data-between=\"2026-09|2026-10\"><b>What changed since the September 2026 run.</b> The chance it is luck went from about 1 in 1,000 to about 1 in 20, its better years went from 3 of 5 to 2 of 5, its lead without its biggest results went from +$1.50 to -$0.50 and the history behind it went from 400 to 420 trades. The October 2026 run leaves out the trades the paper accounts would refuse, which the September 2026 run counted.</p>",
            card,
            StringComparison.Ordinal);

        // The month's own run is not tested twice, and a change no later run tested draws its one run.
        var once = WebUtility.HtmlDecode(new SinglePageApp().StillJudgedCard(new MarkRenderer(), Universes.Mid, [new StillJudged(new LoopProposalRow("pullback", "the grid", "the change", "the pullback rule today", "risks", 400, 19, 0.0001, true, true, 4, 3, 1.5, true, 0.1, 3, true), [], "2026-10", null, null)], new DateOnly(2026, 11, 20)));

        Assert.Single(Blocks(once, "<h4 class=\"cu-test\".*?</h4>"));
        Assert.DoesNotContain("cu-between", once, StringComparison.Ordinal);
    }

    // Each year's figures and dollars worked by hand: 1.0 less 2.5 is -1.5 for each $1 risked, 4.0 less 2.5 is 1.5 and 2.75 less 2.5
    // is 0.25, on the $1,000 an account of $100,000 risks at 1% and on the $1,250 one of $50,000 risks at 2.5%.
    [Theory]
    [InlineData(null, null, -1500, 1500, 250)]
    [InlineData("50000", "2.5", -1875, 1875, 313)]
    public async Task EachYearsDifferenceIsPutInDollarsOnTheAccountSet(string? size, string? percent, int failed, int earlier, int again)
    {
        using var store = await ChangesOnPaperStore();

        if (size is not null)
        {
            AccountFile.Write(store.Root, new AccountSettings(decimal.Parse(size, System.Globalization.CultureInfo.InvariantCulture), decimal.Parse(percent!, System.Globalization.CultureInfo.InvariantCulture), AccountSettings.ProposedCap));
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=500"));

        static int[] Dollars(string card) => [.. Regex.Matches(card, "data-dollars=\"(-?[0-9]+)\"").Select(one => int.Parse(one.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))];

        Assert.Equal([failed, 0, earlier], Dollars(StillCard(page, FailedSince)));
        Assert.Equal([again, 0, earlier], Dollars(StillCard(page, PassedAgain)));
        Assert.Matches($"<text class=\"cu-money loss\" data-dollars=\"{failed}\"[^>]*>-\\${-failed:#,##0}</text>", StillCard(page, FailedSince));
        Assert.Matches($"<text class=\"cu-money gain\" data-dollars=\"{earlier}\"", StillCard(page, FailedSince));

        // What a point or a dollar risked is, said once above them all.
        var note = Assert.Single(Blocks(page, "<p class=\"cu-note\" data-years-notes>.*?</p>"));

        Assert.Contains("each $1 counted as the $" + (size is null ? "1,000 one trade puts at risk on your account of $100,000." : "1,250 one trade puts at risk on your account of $50,000."), note, StringComparison.Ordinal);
    }

    // A change is the same in a later run by the change it holds, and a learned score, which each run fits again, by its name.
    [Fact]
    public void AChangeIsFoundInALaterRunByWhatItChangesAndALearnedScoreByItsName()
    {
        static LoopProposalRow Row(string family, string proposal, string? change) =>
            new(family, proposal, "the change", "today", "risks", 400, 19, 0.2, false, false, 4, 1, 0.1, true, 0.1, 3, false, null, change);

        var score = RidgeScore.Proposal + ", ordering the list";
        var passed = Row("quality", score, "{\"hooks\":{\"score_rsi\":0.5}}");
        LoopProposalRow[] later =
        [
            Row("quality", "the grid", "{\"hooks\":{\"score_rsi\":0.7}}"),
            Row("quality", score, "{\"hooks\":{\"score_rsi\":0.7}}"),
            Row("breakout", "the grid", VolumeOf(2.5)),
            Row("breakout", "ranked 2", VolumeOf(3)),
        ];

        Assert.Same(later[1], ChangeNeeds.SameIn(later, passed));
        Assert.Same(later[3], ChangeNeeds.SameIn(later, Row("breakout", "the grid", VolumeOf(3))));
        Assert.Null(ChangeNeeds.SameIn(later, Row("breakout", "the grid", VolumeOf(4))));
        Assert.Null(ChangeNeeds.SameIn(later, Row("drift", "the grid", VolumeOf(3))));
        Assert.Null(ChangeNeeds.SameIn([Row("quality", score, null)], passed));
    }

    // A change its newest run did not pass names the run it is tested at next and no other date, one that passed asks for the
    // operator's word only while a change of a strategy is not refused, and a word already given asks for nothing.
    [Fact]
    public void AChangesLineNamesItsNextRunAloneAndAsksForAWordOnlyWhileAChangeIsNotRefusedAndAWordGivenAsksNothing()
    {
        var run = new DateOnly(2027, 1, 2);

        foreach (var refused in new[] { true, false })
        {
            Assert.Equal(
                "Nothing for you to do. It runs on paper beside today's rule and is tested again at the run of 2 Jan 2027. If it passes, it comes to you on the case for a promotion.",
                ChangeNeeds.Of(passed: false, run, refused).Words);
        }

        Assert.True(ChangeNeeds.Of(passed: true, run, refused: false).Asks);
        Assert.False(ChangeNeeds.Of(passed: true, run, refused: true).Asks);
        Assert.Equal(
            "Nothing for you to do yet. It has passed, but a strategy changes only from the page that explains how its new revision beats the running one, and that page is not built yet.",
            ChangeNeeds.Of(passed: true, run, refused: true).Words);

        static LoopDecisionRow Given(string decision, string? outcome) => new("run", "drift", "the grid", decision, null, "2026-11-09T15:00:00Z", outcome, null, null, null);

        Assert.Equal("Nothing for you to do. You declined it, and it changed nothing.", ChangeNeeds.Given(Given(LoopDecisions.Declined, null)).Words);
        Assert.Equal("Nothing for you to do. It was applied on your word.", ChangeNeeds.Given(Given(LoopDecisions.Approved, LoopDecisions.Applied)).Words);
        Assert.Equal("Nothing for you to do. It could not be applied, and nothing changed.", ChangeNeeds.Given(Given(LoopDecisions.Approved, LoopDecisions.Refused)).Words);
        Assert.Equal("Nothing for you to do. It is applied before the next night.", ChangeNeeds.Given(Given(LoopDecisions.Approved, null)).Words);
    }

    // A change three runs tested: September passed it, October did not and November passed it again. Its line is read off
    // November's, the runs drawn November, October, September; its word is asked on the case once a case stands for it, and
    // otherwise on the month's page.
    [Fact]
    public void AChangeTestedByThreeRunsOpensOnTheNewestAndDrawsTheRunsNewestFirst()
    {
        static LoopProposalRow Tested(bool passed) =>
            new("breakout", "the grid", "the change", "the breakout rule today", "risks", 400, 19, passed ? 0.001 : 0.05, passed, passed, 4, passed ? 3 : 2, 1.5, true, 0.1, 3, passed, null, VolumeOf(2.5));

        static LoopRunRow Month(string month) => new($"loop-test-GSPC-{month.Replace("-", string.Empty, StringComparison.Ordinal)}07T120000Z", month, "GSPC", new DateOnly(2026, 11, 20), "2026-11-07T12:00:00Z", 10);

        var still = new StillJudged(Tested(true), [], "2026-09", null, null)
        {
            Later = [new ChangeTest(Month("2026-11"), Tested(true), []), new ChangeTest(Month("2026-10"), Tested(false), [])],
            NextRun = new DateOnly(2026, 12, 5),
            Refused = true,
        };

        var card = WebUtility.HtmlDecode(new SinglePageApp().StillJudgedCard(new MarkRenderer(), Universes.Large, [still], new DateOnly(2026, 11, 20)));

        Assert.Contains("<p class=\"cu-need\" data-need=\"passed\">", card, StringComparison.Ordinal);
        Assert.Equal(["2026-11", "2026-10", "2026-09"], Regex.Matches(card, "<h4 class=\"cu-test\" data-test=\"([0-9-]+)\"").Select(test => test.Groups[1].Value));
        Assert.Equal(["2026-10|2026-11", "2026-09|2026-10"], Regex.Matches(card, "data-between=\"([^\"]+)\"").Select(between => between.Groups[1].Value));

        var record = new PromotionRecord(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 4), 3, 0, 0.2, 0);

        PaperSince Since(bool meets)
        {
            var view = new PromotionCaseView("GSPC", "S&P 500", "breakout", true, 4, new DateOnly(2026, 12, 1), "v", "the change", [], record, record with { Figure = 0.1 }, null, null, new PromotionConditions(meets, meets, meets), 4, 1, [], []);
            var account = new PaperAccountView("v", "breakout", PaperAccountView.Variant, "v", "w", RuleVerdict.NotTested, null, "risks", [], null, 3, 0, null, new DateOnly(2026, 12, 1));

            return new PaperSince(view, account, account, [], "SPY");
        }

        Assert.Equal(SinglePageApp.CaseRoute + "?universe=500", (still with { Since = Since(true) }).NeedHref(Universes.Large));
        Assert.Equal(SinglePageApp.LoopRoute + "?universe=500", (still with { Since = Since(false) }).NeedHref(Universes.Large));
    }

    // An approval the operator did not give, on the month's line and under the change it was recorded on, names the revision
    // trading since it was undone.
    [Fact]
    public void AnApprovalNotGivenReadsAsNoChangeOnTheMonthsLineAndNamesTheRevisionTradingWithoutIt()
    {
        const string Run = "loop-test-GSPC-20261107T192031Z";
        const string Score = "the learned score, ordering the list";

        var word = new LoopDecisionRow(Run, "quality", Score, LoopDecisions.Approved, null, "2026-11-09T19:46:39Z", LoopDecisions.Applied, "the setup stands", "2026-11-10T21:43:50Z", 19)
        {
            Withdrawal = LoopDecisions.WithdrawalOf("GSPC", Run, "quality", Score),
        };
        var put = new LoopProposalRow("quality", Score, "the change", "today", "risks", 400, 19, 0.002, true, true, 4, 3, 1.5, true, 0.1, 3, true, null, "{\"hooks\":{\"score_rsi\":0.5}}");

        Assert.Equal(("No change, not approved by you", "none"), MarkRenderer.CheckUpResult(new LoopSummaryRow("quality", [], new LoopTries(3, 0, 1), put, put, string.Empty, null), word));

        var drawn = WebUtility.HtmlDecode(new MarkRenderer().LoopDecision("GSPC", new LoopRunRow(Run, "2026-11", "GSPC", new DateOnly(2026, 11, 6), "2026-11-07T19:20:31Z", 10), put, new LoopDecided([word], [], [], null), trading: new RevisionView(4, new DateOnly(2026, 12, 1), null, null)));

        Assert.Contains("Quality at a fair price runs revision 4, trading since 1 Dec 2026, without it.", drawn, StringComparison.Ordinal);
    }

    // A change the page's own month passed is drawn among that month's changes and not again among those still being judged.
    [Fact]
    public async Task AChangeThePagesOwnMonthPassedIsNotDrawnAmongThoseStillBeingJudged()
    {
        const string ThisMonth = "the change this month passed";

        using var store = await ChangesOnPaperStore();

        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
            + $"(9103, 'the breakout rule, volume at 3.5 times its average', 'rule', 'test', '{BreakoutCandidate.EvaluatorName}', '{CandidateEvaluator.Write(BreakoutCandidate.ParametersOf(BreakoutRule.Live with { VolumeMultiple = 3.5 }))}', 'v', '{CandidateFamily.Registered}', NULL, '2026-10-02T11:30:00Z', NULL);");
        store.Execute(
            "INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change, rule_left_out, change_left_out) "
            + $"VALUES ('{RedesignRun("GSPC", "2026-10")}', 'GSPC', 'breakout', '{ThisMonth}', 'volume at 3.5 times', 'the breakout rule today', 'risks', 420, 19, 0.001, 1, 1, 5, 4, 2, 1, 0.1, 3, 1, NULL, '{VolumeOf(3.5)}', 14, 9);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=500"));

        Assert.Contains(ThisMonth, page, StringComparison.Ordinal);
        Assert.DoesNotContain($"data-still=\"breakout|{ThisMonth}\"", page, StringComparison.Ordinal);
        Assert.Single(Blocks(page, "<li class=\"cu-still\" data-still=\"breakout\\|the change the newest run passed again\""));
    }
}
