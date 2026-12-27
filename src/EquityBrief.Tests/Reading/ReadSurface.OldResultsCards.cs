using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: what a card keeps where a result of past years behind it is old. A frozen card keeps the day its settings were fixed and
// whether the operator chose them, with no figure of the search; an idea on paper keeps its record and the day it went on paper; and the
// running revision's own trades stand beside what the sums said of them, with how many had closed by then.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
public partial class ReadSurface
{
    // On the evening of the night itself, when every strategy of the store runs what it ran on it. A result is old by the run that worked
    // it, whatever day its page is opened on.
    static async Task<string> SmallerIndexCards(TemporaryStore store, int minute = 0)
    {
        const string Route = "/screens/tonight/" + IndexNight + "?universe=400";

        return WebUtility.HtmlDecode((await PagesUnder(store, FixedClock.At(OnTheEveningOf(IndexNight).UtcNow.AddMinutes(minute), SessionZones.UnitedStates), [Route]))[Route]);
    }

    [Fact]
    public async Task ACardKeepsTheDayItsSettingsWereFixedWithNoFigureOfTheSearchThatFoundThem()
    {
        const string Fixed = "<p class=\"family-frozen\" data-frozen=\"2026-10-02\" data-ruled=\"none\">Its settings were fixed on 2 Oct 2026 at the setting its search over settings chose.</p>";

        static void Fixes(string card)
        {
            Assert.Contains(Fixed, RuleFoldOf(card), StringComparison.Ordinal);
            Assert.Single(Regex.Matches(card, "class=\"family-frozen"));
            Assert.All(new[] { "1,033", "378", "starting point that has not yet proved itself", "family-sweep" }, figure => Assert.DoesNotContain(figure, card, StringComparison.Ordinal));
        }

        using (var store = UniversesStore())
        {
            RecordFigured(store, "20261001T120000Z", HeavyweightRule.Name, "a", "passed", "2026-10-01T12:00:00Z", MidBreakout with { Setting = "size=10|look-back=251|leaders=2|beta=on|exit=drop" });
            FreezeTheHeavyweights(store, readByIt: true);

            Fixes(HeavyweightCardOf(await SmallerIndexCards(store)));
        }

        using (var store = UniversesStore())
        {
            RecordFigured(store, "20261001T120000Z", BreakoutRule.Name, null, "none passed", "2026-10-01T12:00:00Z", MidBreakout);
            ReadByTheLiveBreakout(store, FreezeTheBreakout(store, "2026-10-02T12:00:00Z"));

            Fixes(FamilyCardOf(await SmallerIndexCards(store), BreakoutRule.Name));

            // The operator's own choice, which no search's figure stands beside either.
            store.Execute("UPDATE sweep_answer SET ruled_on = '2026-10-01';");

            Assert.Contains(
                "data-frozen=\"2026-10-02\" data-ruled=\"2026-10-01\">Its settings were fixed on 2 Oct 2026 at the setting the operator chose on 1 Oct 2026 from among those its search read.</p>",
                RuleFoldOf(FamilyCardOf(await SmallerIndexCards(store, minute: 1), BreakoutRule.Name)),
                StringComparison.Ordinal);
        }

        using (var store = await FrozenQualityStore())
        {
            Held(await SmallerIndexCards(store), QualityRule.Name, "quality-fixed", "412 holdings");
        }

        using (var store = await FrozenImprovingStore())
        {
            Held(await SmallerIndexCards(store), ImprovingRule.Name, "improving-fixed", "517 trades");
        }

        // The two books say it in the fold of their rule, and draw no line of figures.
        static void Held(string page, string strategy, string line, string figure)
        {
            var card = Assert.Single(Blocks(page, $"<section class=\"card setup-card\" id=\"setup-{strategy}\".*?</section></div></section>"));

            Assert.Contains("Its settings were fixed on 30 Sep 2026 after its test over the past. Revision 1 started running on 30 Sep 2026, and its record counts from then.", card, StringComparison.Ordinal);
            Assert.DoesNotContain(line, card, StringComparison.Ordinal);
            Assert.DoesNotContain(figure, card, StringComparison.Ordinal);
        }
    }

    static SurvivorRow OnPaper(long id, string family, string ran, IReadOnlyList<(DateOnly, double, double)>? months = null) =>
        new(id, "Breakouts only where volume runs high", "event breakout(600) · if volume_ratio above tenth 8", new DateOnly(2026, 12, 3), Survivors.Queued, null, "All 9 slots held.", [0.5], null, 17)
        {
            Family = family,
            BookDays = months,
            Ran = ran,
        };

    // An idea on paper whose test is left out says when it went on paper and what it has done since, and no longer that it passed or what
    // history expected of it. One whose test counts names its run beside the day it passed; a ranked group of stocks counts no stored past
    // setup, so the test of a run since the correction counts at once.
    [Fact]
    public void AnIdeaOnPaperWhoseTestIsLeftOutKeepsItsRecordAndTheDayItWentOnPaper()
    {
        const string Autumn = "idea-test-20261204T131922Z", Sunday = "local-run-20261227T130000Z-ideas";

        var small = Universes.Of("600");
        (DateOnly, double, double)[] nights = [(new DateOnly(2026, 12, 3), 1.0, 1.0), (new DateOnly(2026, 12, 4), 1.01, 1.0)];

        string[] Drawn(params SurvivorRow[] rows)
        {
            var region = new SinglePageApp().SurvivorsRegion(small, rows);

            return [region, .. Regex.Matches(region, "<tr data-survivor=\"queued\">.*?</tr>", RegexOptions.Singleline).Select(row => row.Value)];
        }

        // Read where nothing is left out, both passed.
        Assert.Equal(2, Drawn(OnPaper(1, BreakoutRule.Name, Autumn), OnPaper(2, BookGrammar.Family, Sunday, nights)).Skip(1).Count(row => row.Contains("data-h=\"Passed\"", StringComparison.Ordinal)));

        using var held = OldResults.Use(new PastResultsHeld([], new ComingResults(new DateOnly(2027, 1, 2), null)));

        var both = Drawn(OnPaper(1, BreakoutRule.Name, Autumn), OnPaper(2, BookGrammar.Family, Sunday, nights));

        Assert.Contains("<td data-h=\"On paper since\">3 Dec 2026</td><td data-h=\"Nights walked\">17</td>", both[1], StringComparison.Ordinal);
        Assert.Contains($"<td data-h=\"{SinglePageApp.ExpectedHeading}\">no new results yet</td>", both[1], StringComparison.Ordinal);
        Assert.Contains($"<td data-h=\"On paper since\"><span data-past-run=\"{Sunday}\" data-past-of=\"SML|{QualityRule.Name}\">3 Dec 2026</span></td>", both[2], StringComparison.Ordinal);
        Assert.Contains($"<p class=\"lm-p\" data-none-yet>{OnlyByHand}</p>", WebUtility.HtmlDecode(both[0]), StringComparison.Ordinal);

        var alone = Drawn(OnPaper(2, BookGrammar.Family, Sunday, nights));

        Assert.Contains("<td data-h=\"Passed\"><span data-past-run=", alone[1], StringComparison.Ordinal);
        Assert.DoesNotContain("data-none-yet", alone[0], StringComparison.Ordinal);

        // The earnings premium on Plans, by a run of December and by one since the correction.
        static OnTestView Premium(string ran) => new(1, "Buys before a report", "premium", new DateOnly(2026, 12, 18), 4, [], 12, 3, null, null) { Ran = ran };

        var before = SinglePageApp.OnTestRegion(small, [Premium(Autumn)]);
        var since = SinglePageApp.OnTestRegion(small, [Premium(Sunday)]);

        Assert.Contains(SinglePageApp.OnPaperLede, before, StringComparison.Ordinal);
        Assert.Contains("It went on paper on 18 Dec 2026 and has picked 12 stocks over 4 nights.", before, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.OnTestLede, since, StringComparison.Ordinal);
        Assert.Contains("It passed its test on 18 Dec 2026 and has picked 12 stocks over 4 nights.", since, StringComparison.Ordinal);
    }

    // The running revision's trades as they stand tonight beside what the newest sums said of them. One of its three has closed, so how many
    // had when the sums ran stands beneath only where that was another number.
    [Theory]
    [InlineData(0, "when none of its trades had closed.")]
    [InlineData(1, null)]
    [InlineData(2, "when 2 of its trades had closed.")]
    public async Task TheRunningRevisionsRowSaysHowManyOfItsTradesHadClosedWhenTheSumsReadThem(int closed, string? said)
    {
        using var store = await EveryPastTestOfTheBreakout();

        foreach (var trigger in Strings(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name = 'verdict_revision';"))
        {
            store.Execute($"DROP TRIGGER \"{trigger}\";");
        }

        store.Execute(FormattableString.Invariant($"UPDATE verdict_revision SET closed = {closed} WHERE family = 'breakout';"));

        var history = CardSaid((await PagesUnder(store, BeforeTheNewResults, [RulePageRoute]))[RulePageRoute], "paper-history");

        if (said is null)
        {
            Assert.DoesNotContain("The last two columns were worked out on", history, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("The last two columns were worked out on 5 Dec 2026, " + said, history, StringComparison.Ordinal);
        }
    }

    // The whole site over a constructed night with every past test behind it, as the site draws it: each page passes every check of the
    // sweep, the sentences its emptied cards repeat and the reasons its lists give for holding nothing among them.
    [Fact]
    public async Task TheSweepRunsCleanOverASiteThatLeavesEveryOldResultOut()
    {
        using var store = SweptNight(FixtureExpectations.EveryPastTestOf);

        var sweep = await SweepAsync(store, clock: BeforeTheNewResults, oldResults: false);

        Assert.True(sweep.Findings.Count == 0, string.Join("\n", sweep.Findings.Select(finding => $"{finding.Page} [{finding.Kind}] {finding.Words}")));
        Assert.All(new[] { "#/loop", "#/ledger", "#/paper/accounts", "#/history", "#/run" }, address => Assert.True(sweep.Pages.Any(page => page.Address.StartsWith(address, StringComparison.Ordinal) && Words(page.Html).Contains("ew results come", StringComparison.Ordinal)), address));
    }
}
