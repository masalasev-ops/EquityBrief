using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The operator's review of the Improvement loop's pages of 2026-12-06, read back over the pages' own functions: the page saying
// which monthly run it shows and that the newest has not finished; an idea's words with every reading named plainly and its
// chance of luck in words; a variant from a change the monthly run passed found by its settings and named as that change, its
// past years the run's where no per-rule test read it; the case page's own exit said as one figure against the book's; a
// change's stand on paper against the count a case needs; and every reason an order is removed said as what happened and what
// to do at the broker.
public partial class ReadSurface
{
    static readonly MonthlyRunState November = new("2026-11", new DateOnly(2026, 11, 7), new DateOnly(2026, 11, 7));

    // The page's one status line says the run it reads, when that run finished and how the newest stands where it is another's.
    [Fact]
    public void TheLoopPageSaysWhichMonthlyRunItShowsAndThatTheNewestHasNotFinished()
    {
        var running = new MonthlyRunState("2026-12", new DateOnly(2026, 12, 5), null);

        string Line(string? month, params MonthlyRunState[] runs) => WebUtility.HtmlDecode(Regex.Match(
            SinglePageApp.LoopTop(Universes.Large, SinglePageApp.LoopMonthTab, new LoopFrame([.. runs.Select(run => run.Month)], runs) { Month = month }),
            "<span class=\"loop-monthly[^>]*>.*?</span>",
            RegexOptions.Singleline).Value);

        var line = Line("2026-11", running, November);

        Assert.Contains("November 2026's run, finished 7 Nov 2026 · December 2026's run started 5 Dec 2026 and has not finished", line, StringComparison.Ordinal);
        Assert.Contains("data-monthly-finished=\"no\"", line, StringComparison.Ordinal);

        // The newest finished and shown says only the run it shows.
        var shown = Line("2026-12", running with { Finished = new DateOnly(2026, 12, 7) }, November);

        Assert.Contains(">December 2026's run, finished 7 Dec 2026.</span>", shown, StringComparison.Ordinal);
        Assert.Contains("data-monthly-finished=\"yes\"", shown, StringComparison.Ordinal);
        Assert.Contains("No monthly run's tests are stored for this index", Line(null), StringComparison.Ordinal);

        // A page that reads no run says none and offers none, and every page draws one line.
        foreach (var tab in new[] { SinglePageApp.LoopMonthTab, SinglePageApp.LoopStrategyTab, SinglePageApp.LoopCaseTab, SinglePageApp.LoopReviewTab, SinglePageApp.LoopResearchPart })
        {
            var top = SinglePageApp.LoopTop(Universes.Large, tab, new LoopFrame([November.Month], [November]));
            var readsRun = tab == SinglePageApp.LoopMonthTab || tab == SinglePageApp.LoopStrategyTab;

            Assert.Single(Regex.Matches(top, "data-status-line"));
            Assert.Equal(readsRun, top.Contains("data-run-picker", StringComparison.Ordinal));
            Assert.Equal(readsRun, top.Contains("loop-monthly", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void AnIdeasWordsNameEveryReadingPlainlyAndItsLuckInWords()
    {
        var said = IdeaWords.Plain("Pullbacks to support, S&P 400, only where relative_strength_high in its highest 4 tenths and volume_ratio in its lowest 3 tenths, ordered by highest_since_years");

        Assert.DoesNotMatch(@"\b[a-z]+_[a-z_]+\b", said);
        Assert.Contains("in the top 4 tenths of the index", said, StringComparison.Ordinal);
        Assert.Contains("in the bottom 3 tenths of the index", said, StringComparison.Ordinal);
        Assert.Equal("The chance its result is luck is more than 1 in 2, and it needs about 1 in 1,040.", IdeaWords.Luck(1.0, 1.0 / 1040));
        Assert.Equal("The chance its result is luck is more than 1 in 2, and it needs about 1 in 1,040.", IdeaWords.Why("Reached 1 in 1, the bar 1 in 1040."));
    }

    [Fact]
    public void AVariantFromAChangeTheMonthlyRunPassedIsFoundByItsSettingsAndNamedAsThatChange()
    {
        IReadOnlyList<LoopPass> passes =
        [
            new("GSPC", "quality", "loop-test-GSPC-20261107T192031Z", "the learned score, its lowest fifth left off", "w", 4, 4, 0.0029, LoopPass.HooksOf("{\"hooks\":{\"score_rsi\":0.5,\"score_floor\":0.2}}")),
            new("GSPC", "quality", "loop-test-GSPC-20261107T192031Z", "the learned score, ordering the list", "w", 4, 4, 0.00245, LoopPass.HooksOf("{\"hooks\":{\"score_rsi\":0.5}}")),
        ];

        Assert.Equal("the learned score, ordering the list", LoopPass.Of("quality", "{\"book\":10,\"score_rsi\":0.5}", passes)?.Proposal);
        Assert.Equal("the learned score, its lowest fifth left off", LoopPass.Of("quality", "{\"book\":10,\"score_rsi\":0.5,\"score_floor\":0.2}", passes)?.Proposal);
        Assert.Null(LoopPass.Of("quality", "{\"book\":10,\"score_rsi\":0.4}", passes));
        Assert.Null(LoopPass.Of("pullback", "{\"score_rsi\":0.5}", passes));
        Assert.Equal("Passed the monthly run of 7 Nov 2026: better than the rule it was tested against in 4 of 4 complete years. The chance that luck alone would do as well is about 1 in 408, and it needs about 1 in 240.", passes[1].Said());

        // The order by a learned score said plainly, its readings named apart behind a closed line.
        Assert.Equal("buys in the order set by a score learned from past results", RuleSentences.OrderWords("ordered by a score over rsi, volume_ratio"));
        Assert.Equal(["rsi", "volume_ratio"], RuleSentences.ScoreReadings("10 held; ordered by a score over rsi, volume_ratio"));

        var reads = WebUtility.HtmlDecode(MarkRenderer.ScoreReads("ordered by a score over rsi, volume_ratio"));

        Assert.Contains("<summary>What the score reads</summary>", reads, StringComparison.Ordinal);
        Assert.DoesNotContain("volume_ratio", reads, StringComparison.Ordinal);
        Assert.DoesNotContain(" open", reads.Split('>')[0], StringComparison.Ordinal);

        // The variant's row reads one result: a per-rule test that walked it as the
        // rule it varies, even in every year, or could not walk it, read nothing of its change, so the monthly run's pass
        // stands; a per-rule test that told them apart stands in its place.
        var variant = new PaperAccountView("v", "quality", PaperAccountView.Variant, "v", "w", Core.Loop.RuleVerdict.WithinLuck, null, "points", [], null, 0, 0, null, null, Better: 0, Counted: 4)
        {
            Passed = passes[1],
        };
        IReadOnlyList<Core.Cards.PaperYear> even = [.. Enumerable.Range(2022, 4).Select(year => Core.Cards.PaperAccount.Year(year, true, 12, -0.03, -0.03))];
        IReadOnlyList<Core.Cards.PaperYear> worse = [.. even.Take(3), Core.Cards.PaperAccount.Year(2025, true, 12, -0.05, -0.03)];

        Assert.Contains("passed the monthly run</span>", MarkRenderer.PastCell(variant with { Boxes = even }), StringComparison.Ordinal);
        Assert.Contains("The per-rule test cannot walk what it changes, so it has not read it.", MarkRenderer.PastCell(variant with { Boxes = even }), StringComparison.Ordinal);
        Assert.Contains("passed the monthly run</span>", MarkRenderer.PastCell(variant with { Verdict = Core.Loop.RuleVerdict.NotTestable(RuleTestsWhy) }), StringComparison.Ordinal);
        Assert.Contains("better in 0 of 4 years", MarkRenderer.PastCell(variant with { Boxes = worse }), StringComparison.Ordinal);
        Assert.DoesNotContain("better in 0 of 4 years", MarkRenderer.PastCell(variant with { Boxes = even }), StringComparison.Ordinal);
    }

    const string RuleTestsWhy = "the books' history walks its setting and none of the hooks it chooses its stocks by";

    [Fact]
    public void TheCasePagesOwnExitIsOneFigureAgainstTheBooksAndAChangeOnPaperSaysWhenItCanFirstBePut()
    {
        Assert.Equal(
            "Sold the old way, with no stop and no take-profit, the book's holdings would have made +0.50 points a month against -0.25 points a month as the book trades now, over the same nights. It is a record kept beside the book, not a variant, and it is brought to you after its first 12 months if it leads.",
            SinglePageApp.OwnExitWords((0.5, -0.25)));

        var record = new PromotionRecord(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 4), 3, 0, 0.2, 0);
        var view = new PromotionCaseView("GSPC", "S&P 500", "quality", true, 4, new DateOnly(2026, 12, 1), "v", "Buys in the order set by a score learned from past results", [], record, record with { Figure = 0.1 }, null, null, new PromotionConditions(true, false, false), 4, 1, [], []);
        var account = new PaperAccountView("v", "quality", PaperAccountView.Variant, "v", "w", RuleVerdict.NotTested, null, "points", [], null, 3, 0, null, new DateOnly(2026, 12, 1));
        var stands = SinglePageApp.Stands(new PaperSince(view, account, account, [], "SPY"));

        Assert.Equal(
            "So far it is ahead of today's rule over the same nights. It has 0 of the 12 months on paper it needs before it can be put to you, so the first monthly run that can put it to you is the one in December 2027, and only if it is then ahead over the same nights and over the long history.",
            stands);
    }

    // The second of three pages of 45 ideas: rows 21 to 40, and the pages before and after linked on the same index, with what
    // the page was narrowed to carried by both.
    // see: Every idea ever tested stands open on its own page, its counts first and a search and three choices narrowing it
    [Fact]
    public void TheNotebookPagesItsRowsTwentyAtATimeUnderItsCounts()
    {
        NotebookRow Row(int at) => new("2026-11-20", "the researcher", "SML", $"idea {at}", null, null, null, "failed", "Fell short.");
        var counts = new Dictionary<string, int> { ["failed"] = 45 };
        var second = WebUtility.HtmlDecode(new SinglePageApp().NotebookRegion(Universes.Small, new NotebookView([.. Enumerable.Range(21, 20).Select(Row)], counts) { Page = 2 }));

        Assert.DoesNotContain("data-notebook-fold", second, StringComparison.Ordinal);
        Assert.Contains("Showing 21 to 40 of 45</span>, newest first, 20 a page.", second, StringComparison.Ordinal);
        Assert.Equal(20, Regex.Matches(second, "data-row-of=\"notebook\"").Count);
        Assert.Contains("<nav class=\"notebook-paging\" data-page=\"2\" data-pages=\"3\">", second, StringComparison.Ordinal);
        Assert.Contains("href=\"" + SinglePageApp.LoopRoute + "?universe=600&part=notebook\">previous</a>", second, StringComparison.Ordinal);
        Assert.Contains("href=\"" + SinglePageApp.LoopRoute + "?universe=600&part=notebook&page=3\">next</a>", second, StringComparison.Ordinal);

        var first = WebUtility.HtmlDecode(new SinglePageApp().NotebookRegion(Universes.Small, new NotebookView([.. Enumerable.Range(1, 20).Select(Row)], counts)));

        Assert.Contains("data-page=\"none\" rel=\"prev\">previous</span>", first, StringComparison.Ordinal);

        var narrowed = WebUtility.HtmlDecode(new SinglePageApp().NotebookRegion(Universes.Small, new NotebookView([.. Enumerable.Range(1, 20).Select(Row)], counts) { Matched = 30, Ask = new NotebookAsk(Verdict: "failed") }));

        Assert.Contains("href=\"" + SinglePageApp.LoopRoute + "?universe=600&part=notebook&verdict=failed&page=2\">next</a>", narrowed, StringComparison.Ordinal);
    }

    // A setup with three variants, the best meeting the rule, one from a change the monthly run passed and one not: each on a row
    // of its own under the running revision's, the passed one above the other and named as that change, and none folded.
    // see: The case page draws every variant of each running revision on a row of its own and folds none
    [Fact]
    public void TheCasePageDrawsEveryVariantOnARowOfItsOwnThePassedChangesUnderTheBest()
    {
        var best = ConstructedCase();
        var pass = new LoopPass("SML", best.Family, "loop-test-SML-20261107T192031Z", "p", "w", 4, 4, 0.0029, new Dictionary<string, double>());
        var passed = best with { Variant = "passed", VariantName = "the passed one", Conditions = best.Conditions with { Enough = false }, Passed = pass };
        var plain = best with { Variant = "plain", VariantName = "the plain one", Conditions = best.Conditions with { Enough = false } };
        PromotionRowView[] rows = [new("SML", "S&P 600", best.Family, false, 7, new DateOnly(2026, 11, 16), best.RunningSame, [plain, passed, best])];
        var page = WebUtility.HtmlDecode(new SinglePageApp().CaseRegion(new PromotionPageView(new DateOnly(2027, 1, 4), false, rows, 1214, 3)));

        Assert.Single(Regex.Matches(page, "data-passed-variant>"));
        Assert.Contains("data-passed-variant><td data-h=\"Setup\"></td><td data-h=\"Running revision\"></td><td data-h=\"Its best variant\">the passed one, the change that passed in November 2026:", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-all-variants", page, StringComparison.Ordinal);
        Assert.DoesNotContain("case-variants", page, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(page, "data-variant=\"plain\"><td data-h=\"Setup\"></td><td data-h=\"Running revision\"></td><td data-h=\"Its best variant\">the plain one: "));

        var table = page[page.IndexOf("<h3 class=\"lm-h\">S&P 600</h3>", StringComparison.Ordinal)..];

        Assert.True(table.IndexOf(best.VariantName + ":", StringComparison.Ordinal) < table.IndexOf("the passed one", StringComparison.Ordinal));
        Assert.True(table.IndexOf("the passed one", StringComparison.Ordinal) < table.IndexOf("the plain one", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryReasonAnOrderIsRemovedSaysWhatHappenedAndWhatToDoAtTheBroker()
    {
        var night = new DateOnly(2026, 12, 4);

        Assert.Equal(EquityBrief.Worker.Fills.TradeFiller.NotFilled, RemoveReasons.Every[1].Reason);
        Assert.Equal("Its waiting time ran out on 4 Dec without the price coming down to $123.45. Cancel the order at your broker.", RemoveReasons.Sentence("Limit", night, 123.45m));

        foreach (var (reason, opening) in RemoveReasons.Every)
        {
            var sentence = RemoveReasons.Sentence(opening ? reason + "16 Nov" : reason, night);

            Assert.Contains("broker", sentence, StringComparison.Ordinal);

            // One reason is stored in the operator's own words for it, which are the sentence.
            if (reason != HeldWords.ClosedUnderItsStop)
            {
                Assert.DoesNotContain(reason, sentence, StringComparison.OrdinalIgnoreCase);
            }
        }

        Assert.Equal("Closed below its stop while held back by the news. Cancel the order at your broker.", RemoveReasons.Sentence(HeldWords.ClosedUnderItsStop, night));

        Assert.Equal("Something new. Cancel the order at your broker.", RemoveReasons.Sentence("something new", night));
    }
}
