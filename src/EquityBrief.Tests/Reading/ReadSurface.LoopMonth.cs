using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: the Improvement loop's opening read off its rendered page over a constructed store. The changes still being
// judged stand above the month's changes, an earlier month's pass drawn there only where a variant registered from it runs on
// paper; the month's changes follow under their strategies, passed first and then nearest the bar; and the researcher's week, your
// ideas, every idea ever tested and the tests on the long history each stand on a page of their own, a tab of every page.
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
public partial class ReadSurface
{
    // A learned score's change whose own side held no trade says it was no real test, its readings blank, and that it is tested
    // again after their refill; a change with no score is a verdict as before, and so is a learned score's that held trades,
    // one counting no year among them, which says why no year could be counted.
    // see: A learned score's change is said to be no real test only where its own side held no trade
    [Fact]
    public void ALearnedScoresChangeHoldingNoTradeSaysItWasNoRealTestAndOneHoldingTradesIsJudged()
    {
        const string Scored = "{\"hooks\":{\"score_return_twelve_less_one\":0.4,\"score_strength_twelve_less_one\":0.3,\"score_floor\":0.5}}";
        var blank = new LoopProposalRow("quality", "a learned score", "the change", "today", "points", 0, 19, null, false, false, 0, 0, null, false, null, 0, false, null, Scored);
        var plain = blank with { Proposal = "a wider floor", Change = "{\"hooks\":{\"floor\":2}}" };
        var counted = blank with { Proposal = "a learned score counted", Units = 58, Counted = 4, Better = 1 };
        var few = blank with { Proposal = "a learned score of few trades", Unit = "risks", Units = 41 };
        var table = WebUtility.HtmlDecode(new MarkRenderer().CheckUpMonthTable(new LoopRunRow("run", "2026-12", "MID", new DateOnly(2026, 12, 4), "2026-12-05T12:00:00Z", 5), [blank, plain, counted, few], (_, _) => "#/loop", _ => "#/loop"));

        string Row(string proposal) => Regex.Match(table, $"<tr data-row-of=\"loop-month loop-month-quality\" data-row-key=\"[^\"]*\" data-family=\"quality\" data-proposal=\"{Regex.Escape(proposal)}\".*?</tr>", RegexOptions.Singleline).Value;

        Assert.Contains("data-verdict=\"not-tested\"", Row("a learned score"), StringComparison.Ordinal);
        Assert.Contains($">{MarkRenderer.BlankReadingsWords}</b> <span class=\"row-note\">{MarkRenderer.BlankReadingsAgain}</span>", Row("a learned score"), StringComparison.Ordinal);
        Assert.Equal("Not a real test: its readings were blank", MarkRenderer.BlankReadingsWords);
        Assert.Contains(">Failed: 0 of 4 checks met</b>", Row("a wider floor"), StringComparison.Ordinal);
        Assert.Contains(">Failed: 0 of 4 checks met</b>", Row("a learned score counted"), StringComparison.Ordinal);
        Assert.DoesNotContain(MarkRenderer.BlankReadingsWords, Row("a wider floor"), StringComparison.Ordinal);

        // One that held trades and counted no year was tested, and says why none counted.
        Assert.Contains("data-verdict=\"failed\"", Row("a learned score of few trades"), StringComparison.Ordinal);
        Assert.Contains($"No full year held {LoopScreens.YearTrades} trades on each side, so no year could be counted.", Row("a learned score of few trades"), StringComparison.Ordinal);
        Assert.DoesNotContain("No full year held", Row("a learned score counted"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheMonthsChangesStandNearestTheBarFirstUnderTheirStrategiesBeneathTheChangesStillBeingJudged()
    {
        using var store = CheckUpStore();
        using var host = new Host(store.Root, BeforeTheFreeze);
        using var client = host.CreateClient();

        var opening = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400"));

        // Three changes tested, the pullback's pass first and its near miss beneath it, then the breakout's, though the breakout's is
        // the nearer of the two misses, since a strategy stands where its nearest change does.
        var rows = Regex.Matches(opening, "<tr data-row-of=\"loop-month loop-month-[a-z]+\" data-row-key=\"[^\"]*\" data-family=\"([^\"]+)\" data-proposal=\"([^\"]+)\" data-verdict=\"([a-z]+)\">");

        Assert.Contains("data-count-of=\"loop-month\" data-count=\"3\"", opening, StringComparison.Ordinal);
        Assert.Equal(["winners against losers, ranked 1", "the learned score, ordering the list", "the grid"], rows.Select(row => row.Groups[2].Value));
        Assert.Equal(["passed", "near", "near"], rows.Select(row => row.Groups[3].Value));

        // Each verdict in words, a near miss naming the one check it missed and a failure how many it met.
        Assert.Contains(">Passed</b>", opening, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(opening, $">{MarkRenderer.NearMissWords}: too likely to be luck</b>"));
        Assert.Equal("One check short", MarkRenderer.NearMissWords);
        Assert.DoesNotContain("Looked for something better and found nothing to change", opening, StringComparison.Ordinal);
        Assert.Contains("different selling rules</a> (ranked 1 and 2)", opening, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/loop?universe=400&month=2026-10&strategy=breakout&change=the%20grid\">", opening, StringComparison.Ordinal);

        // No earlier month passed a change, so the changes still being judged say none, and stand above the month's table.
        Assert.Contains("No change that passed an earlier month is still running on paper", opening, StringComparison.Ordinal);
        Assert.True(opening.IndexOf("data-card=\"loop-still\"", StringComparison.Ordinal) < opening.IndexOf("data-card=\"loop-month\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnEarlierMonthsPassStandsUnderStillBeingJudgedOnlyWhileAVariantFromItRunsOnPaper()
    {
        using var store = CheckUpStore();

        Run(store, "loop-MID-20261107T120000Z", "MID", "2026-11");

        using var host = new Host(store.Root, BeforeTheFreeze);
        using var client = host.CreateClient();

        // October's pass is an earlier month's now, and no variant registered from it runs, so it is not drawn as still judged.
        var opening = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400"));

        Assert.Contains("No change that passed an earlier month is still running on paper", opening, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"cu-still\"", opening, StringComparison.Ordinal);
        Assert.Contains("data-count-of=\"loop-month\" data-count=\"0\"", opening, StringComparison.Ordinal);

        // Drawn as one, the change reads the month it passed, its years and checks as that month drew them, and no presses.
        var proposal = new LoopProposalRow("pullback", "winners against losers, ranked 1", "the change", "the pullback rule today", "risks", 400, 19, 0.0001, true, true, 4, 3, 1.5, true, 0.1, 3, true);
        LoopTestRow[] years = [new("pullback", "winners against losers, ranked 1", 2024, true, "a", 60, 55, 2.5, 4.0)];
        var card = WebUtility.HtmlDecode(new SinglePageApp().StillJudgedCard(new MarkRenderer(), Universes.Mid, [new StillJudged(proposal, years, "2026-10", null, null)], new DateOnly(2026, 11, 20)));

        Assert.Contains("One change that passed an earlier month still runs on paper beside today's rule", card, StringComparison.Ordinal);
        Assert.Contains($"data-passed=\"1\">Passed the {MarkRenderer.FittedMonth("2026-10")} run, counting trades the paper accounts would refuse</h4>", card, StringComparison.Ordinal);
        Assert.Contains("<g data-year=\"2024\" data-complete=\"1\">", card, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.SinceOnPaperHeading, card, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"decision\"", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheResearchersWeekYourIdeasEveryIdeaAndTheLongTestsEachStandOnAPageOfTheirOwn()
    {
        using var store = CheckUpStore();
        using var host = new Host(store.Root, BeforeTheFreeze);
        using var client = host.CreateClient();

        var opening = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400"));

        // The opening draws none of the four pages' cards and links each by its tab.
        foreach (var card in new[] { "loop-research", "loop-stuck", "loop-idea-box", "loop-notebook", "loop-recipes", "loop-ranges", "loop-pullbacks" })
        {
            Assert.DoesNotContain($"data-card=\"{card}\"", opening, StringComparison.Ordinal);
        }

        foreach (var (part, _, _) in SinglePageApp.LoopPages)
        {
            Assert.Contains($"href=\"#/loop?universe=400&part={part}\" data-tab=\"{part}\">", opening, StringComparison.Ordinal);
        }

        // Each page draws its own cards under its own name with its tab marked, and none of the month's.
        foreach (var (part, cards) in new[] { (SinglePageApp.LoopResearchPart, new[] { "loop-research" }), (SinglePageApp.LoopIdeasPart, ["loop-idea-box"]), (SinglePageApp.LoopNotebookPart, ["loop-notebook"]) })
        {
            var drawn = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/loop?universe=400&part={part}"));
            var name = SinglePageApp.LoopPages.Single(page => page.Part == part).Name;

            Assert.Contains($"data-shown=\"{part}\"", drawn, StringComparison.Ordinal);
            Assert.Contains($"{name}: ", drawn, StringComparison.Ordinal);
            Assert.Matches($"data-tab=\"{part}\" aria-current=\"page\">", drawn);
            Assert.Contains("href=\"#/loop?universe=400\" data-tab=\"month\">", drawn, StringComparison.Ordinal);
            Assert.All(cards, card => Assert.Contains($"data-card=\"{card}\"", drawn, StringComparison.Ordinal));
            Assert.DoesNotContain("data-card=\"loop-month\"", drawn, StringComparison.Ordinal);
            Assert.DoesNotContain("data-card=\"loop-still\"", drawn, StringComparison.Ordinal);
        }

        var tested = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/loop?universe=400&part={SinglePageApp.LoopLongPart}"));

        Assert.All(new[] { "loop-recipes", "loop-ranges", "loop-pullbacks" }, card => Assert.Contains($"data-card=\"{card}\"", tested, StringComparison.Ordinal));
        Assert.DoesNotContain("data-card=\"loop-survivors\"", tested, StringComparison.Ordinal);

        // The menu lists the four under the Improvement loop.
        var shell = WebUtility.HtmlDecode(await client.GetStringAsync("/"));

        foreach (var (part, name, _) in SinglePageApp.LoopPages)
        {
            Assert.Matches($"href=\"#/loop\\?part={part}\"[^>]*data-view=\"loop-{part}\"[^>]*>{Regex.Escape(name)}<", shell);
        }
    }

    // The page's router holds the address's query as its text until it settles the page, so the Loop's branch reads its part
    // through a parser of its own; a call on the text itself throws, and the first draw's catch leaves the Loop page blank.
    [Fact]
    public async Task TheRouterReadsTheLoopsPartFromTheAddressTextAndCallsNothingOnTheTextItself()
    {
        using var store = CheckUpStore();
        using var host = new Host(store.Root, BeforeTheFreeze);
        using var client = host.CreateClient();

        var shell = await client.GetStringAsync("/");
        var opens = shell.IndexOf("async function show() {", StringComparison.Ordinal);
        var settles = shell.IndexOf("settle(view, hash, new URLSearchParams(query));", opens, StringComparison.Ordinal);

        Assert.True(opens >= 0 && settles > opens);

        var router = shell[opens..settles];

        Assert.Contains("const loop = await fetch('/screens/loop'", router, StringComparison.Ordinal);
        Assert.DoesNotMatch("\\bquery\\.(?:get|has|set|delete|getAll)\\(", router);
    }
}
