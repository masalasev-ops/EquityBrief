using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Quality;
using EquityBrief.Tests.Checks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Every page of a past night names a rule's revision as of that night: a new idea's card and the rule's own line the one
// running on it, and the card of an order placed earlier the one that placed it, whatever was registered since.
// see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
public partial class ReadSurface
{
    // The breakout's revision 1 ran 2 Jan to 2 Oct 2026 and revision 2 has run since 5 Oct 2026.
    static readonly IReadOnlyDictionary<string, IReadOnlyList<RevisionView>> TwoRevisions = new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal)
    {
        [BreakoutRule.Name] = [new RevisionView(1, new DateOnly(2026, 1, 2), new DateOnly(2026, 10, 2), null), new RevisionView(2, new DateOnly(2026, 10, 5), null, null)],
    };

    [Fact]
    public void EachPlanCardNamesTheRevisionThatPlacedItsOrderAndANewIdeasTheOneRunningOnItsNight()
    {
        var (placed, night, later) = (new DateOnly(2026, 9, 30), new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 6));

        static string Tag(PlanEntryView entry, DateOnly drawn)
        {
            using var scope = RevisionTags.Use("400", TwoRevisions, drawn);
            var tag = Regex.Match(WebUtility.HtmlDecode(new MarkRenderer().PlanArticle(entry, drawn, shown: true)), "<a class=\"vtag\"[^>]*>(?<words>[^<]*)</a>");

            return tag.Success ? tag.Groups["words"].Value : string.Empty;
        }

        // An order revision 1 placed says so on a night after revision 2 began, in every group a card stands in, whatever of its
        // order the card holds: the night its order was listed, its account's trade, or the day a book's holding was bought.
        foreach (var group in new[] { PlanEntryView.Waiting, PlanEntryView.BoughtToday, PlanEntryView.Reached, PlanEntryView.Held })
        {
            Assert.Equal("Placed by revision 1, ran 2 Jan to 2 Oct 2026", Tag(new PlanEntryView(group, BreakoutRule.Name, "M2") { Listed = placed, Since = later }, later));
            Assert.Equal("Revision 2, running since 5 Oct 2026", Tag(new PlanEntryView(group, BreakoutRule.Name, "M2") { Listed = new DateOnly(2026, 10, 5), Since = later }, later));
        }

        Assert.Equal(
            "Placed by revision 1, ran 2 Jan to 2 Oct 2026",
            Tag(new PlanEntryView(PlanEntryView.Held, BreakoutRule.Name, "M2") { Since = later, Trade = new OrderStatus("MID", "Breakout on the S&P 400", "M2", placed, OrderStatus.Bought) { Family = BreakoutRule.Name, BoughtOn = later, Paid = 48m } }, later));
        Assert.Equal("Placed by revision 1, ran 2 Jan to 2 Oct 2026", Tag(new PlanEntryView(PlanEntryView.Held, BreakoutRule.Name, "M2") { Since = placed, Holding = true }, later));

        // A new idea of a night revision 1 ran on names revision 1 though revision 2 is registered, and one of a later night
        // names revision 2; on a night before the first of them it names none.
        Assert.StartsWith("Revision 1, ran 2 Jan to 2 Oct 2026", Tag(new PlanEntryView(PlanEntryView.New, BreakoutRule.Name, "M1"), night), StringComparison.Ordinal);
        Assert.Equal("Revision 2, running since 5 Oct 2026", Tag(new PlanEntryView(PlanEntryView.New, BreakoutRule.Name, "M1"), later));
        Assert.Equal(string.Empty, Tag(new PlanEntryView(PlanEntryView.New, BreakoutRule.Name, "M1"), new DateOnly(2025, 12, 31)));
    }

    [Fact]
    public void ARulesOwnLineNamesTheRevisionRunningOnThePagesNight()
    {
        var registered = new DateOnly(2026, 10, 5);

        // On a night revision 1 ran, on one revision 2 runs, before the first, and on a page of no one night.
        foreach (var (night, running, started) in new (DateOnly?, string, string)[]
        {
            (new DateOnly(2026, 10, 2), "Revision 1, ran 2 Jan to 2 Oct 2026", "Revision 1 started running on 2 Jan 2026"),
            (new DateOnly(2026, 10, 6), "Revision 2, running since 5 Oct 2026", "Revision 2 started running on 5 Oct 2026"),
            (new DateOnly(2025, 12, 31), "First ran 2 Jan 2026", "It started running on 2 Jan 2026"),
            (null, "Revision 2, running since 5 Oct 2026", "Revision 2 started running on 5 Oct 2026"),
        })
        {
            using var scope = RevisionTags.Use("400", TwoRevisions, night);

            Assert.Equal(running, RevisionTags.RunningThen(BreakoutRule.Name, registered));
            Assert.Equal(started, RevisionTags.StartedRunning(BreakoutRule.Name, registered));
            Assert.Equal(night is { Year: 2025 }, RevisionTags.ForThen(BreakoutRule.Name).Length == 0);
        }

        // A page handed no revision says the day its rule was registered, as before.
        using (RevisionTags.Use("400", new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal), new DateOnly(2026, 10, 2)))
        {
            Assert.Equal("Running since 5 Oct 2026", RevisionTags.RunningThen(BreakoutRule.Name, registered));
            Assert.Equal("It started running on 5 Oct 2026", RevisionTags.StartedRunning(BreakoutRule.Name, registered));
        }
    }

    [Fact]
    public void ARulesFinishedTradesAreThoseSoldByTheNightRead()
    {
        // One sold for +2.0 on the fourth session and one for -1.0 on the sixth, the last night read the seventh.
        var (soon, late) = (HeldTwice[0] with { Ticker = "MSCI", Ended = LeftOutDays[3], Sale = 110m, Edge = 0.5 }, HeldTwice[0] with { Ended = LeftOutDays[5], Sale = 90m, Edge = -0.5 });
        (PaperTrade Trade, double? Result)[] trades = [(soon, 2.0), (late, -1.0)];
        var source = new PaperAccountSource("list-breakout", BreakoutRule.Name, PaperAccountView.Live, "Live", "the live rule", null, false, trades, LeftOutDays[0]);

        PaperAccountView On(DateOnly night) => Assert.Single(PaperBooks.Views([source], [], [], AccountSettings.Example, LeftOutDays, night, LeftOutClose, _ => null));

        // None before the first was sold, the one from the session it was sold on, and both from the other's.
        foreach (var (at, finished, edge) in new (int, int, double?)[] { (2, 0, null), (3, 1, 0.5), (4, 1, 0.5), (5, 2, 0.0), (6, 2, 0.0) })
        {
            var view = On(LeftOutDays[at]);

            Assert.Equal((finished, finished, finished, edge), (view.Ended, view.Progress!.Counted, view.Winners.Finished, view.Progress.MeanEdge));
        }
    }

    [Fact]
    public async Task APastNightsPagesCountOnlyTheTradesARuleHadFinishedByIt()
    {
        // The breakout's rule sold M3 on 1 Oct and M1 on 6 Oct, after the night of 2 Oct, so on that night one had finished.
        using var store = PlanTradesStore();
        var live = Doubled(Assert.Single(Query(store, "SELECT candidate FROM candidate_register WHERE id = 200;")));

        store.Execute(
            "INSERT INTO index_rule_trade (candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk, ended_on, result, cost) VALUES " +
            $"('{live}', 'MID', 'breakout', 'M3', '2026-09-03', 1, '50', '47', NULL, '3', 63, 1.5, NULL, '2026-10-01', 1.0, 0), " +
            $"('{live}', 'MID', 'breakout', 'M1', '2026-09-08', 1, '50', '47', NULL, '3', 63, 1.5, NULL, '2026-10-06', -1.0, 0);");
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail) VALUES " +
            $"('MID', '{IndexNight}', 'breakout', 'M1', 1, '50', '47', NULL, 'The breakout on the S&P 400', '{{}}', '[]', NULL, 63, '3');");
        FillAtTheirOwnBuy(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var plans = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400&plan=M1"));
        var home = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/home/{IndexNight}?universe=400"));
        var card = Assert.Single(Blocks(plans, "<section class=\"card setup-card\" id=\"setup-breakout\".*?</section></div></section>"));

        Assert.Contains("Since then it has finished 1 of the 300 trades a verdict needs.", card, StringComparison.Ordinal);
        Assert.Contains("The Breakout rule has 1 of the 300 finished trades its record needs.", plans, StringComparison.Ordinal);
        Assert.Contains("The Breakout rule has 1 of the 300 finished trades its record needs.", home, StringComparison.Ordinal);
    }

    [Fact]
    public void ARuleIsSaidFrozenOnlyOnANightInsideTheFreezeAndBesideTheRevisionStillRunning()
    {
        // The rule was registered again on the settings it had once the freeze began, so its registration's day alone would say
        // it was frozen on every night it ran.
        var registered = new DateOnly(2026, 12, 1);
        const string Frozen = "; rules frozen until 6 Feb 2027";

        static string Beside(DateOnly registered, DateOnly? night, params RevisionView[] revisions)
        {
            using var scope = RevisionTags.Use("400", new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal) { [BreakoutRule.Name] = revisions }, night);

            return RevisionTags.FrozenThen(BreakoutRule.Name, registered);
        }

        var running = new RevisionView(1, new DateOnly(2026, 10, 26), null, null);

        // From the freeze's first day to the day before the run that ends it, and on a page of no one night.
        Assert.Equal(string.Empty, Beside(registered, new DateOnly(2026, 10, 26), running));
        Assert.Equal(string.Empty, Beside(registered, new DateOnly(2026, 11, 14), running));
        Assert.Equal(Frozen, Beside(registered, new DateOnly(2026, 11, 15), running));
        Assert.Equal(Frozen, Beside(registered, new DateOnly(2027, 2, 5), running));
        Assert.Equal(string.Empty, Beside(registered, new DateOnly(2027, 2, 6), running));
        Assert.Equal(Frozen, Beside(registered, null, running));

        // A revision replaced inside the freeze, the one that replaced it, and a night before the first of them.
        RevisionView[] replaced = [new RevisionView(1, new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 30), null), new RevisionView(2, registered, null, null)];

        Assert.Equal(string.Empty, Beside(registered, new DateOnly(2026, 11, 20), replaced));
        Assert.Equal(Frozen, Beside(registered, registered, replaced));
        Assert.Equal(string.Empty, Beside(registered, new DateOnly(2026, 11, 20), replaced[1]));

        // A page handed no revision says it by the day the rule was registered, as before.
        using (RevisionTags.Use("400", new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal), new DateOnly(2026, 12, 2)))
        {
            Assert.Equal(Frozen, RevisionTags.FrozenThen(BreakoutRule.Name, registered));
        }
    }

    // The S&P 400's breakout registered again under four times the volume on Saturday 3 Oct, after the night of 2 Oct closed and
    // before its next session, the night reading its rules after it.
    static void RegisteredAgainBeforeTheNextSession(TemporaryStore store, string? retires)
    {
        const string At = "2026-10-03T11:00:00Z";

        var breakout = (IndexRuleCandidate)CandidateEvaluators.Find("breakout-400")!;
        var (registrations, refusal) = IndexRules.Freeze(
            "breakout",
            "MID",
            new Dictionary<string, double>(IndexRules.Provisional(breakout), StringComparer.Ordinal) { [IndexBreakoutCandidate.HighVolumeParameter] = 3 },
            [],
            [],
            new DateTimeOffset(2026, 10, 3, 11, 0, 0, TimeSpan.Zero));

        Assert.Null(refusal);

        if (retires is not null)
        {
            RegisteredRule(store, 230, registrations![0] with { Candidate = retires }, At, retires);
        }

        RegisteredRule(store, 231, registrations![0], At);

        if (retires is null)
        {
            ReadByTheLiveBreakout(store, registrations[0].Candidate);
        }

        store.Execute($"UPDATE index_family_night SET settings = json_set(settings, '$.registerAt', '2026-10-03T12:00:00Z') WHERE index_code = 'MID' AND session_date = '{IndexNight}';");
    }

    [Fact]
    public async Task APastNightsPlansNameTheRevisionThatRanThatNightWhereAnotherWasRegisteredBeforeTheNextSession()
    {
        // The night of 2 Oct as PlanTradesStore lists it: M1 its new idea, M2 waiting from 30 Sep. Revision 1 ran 2 Jan to
        // 2 Oct and revision 2 starts on 5 Oct, so no card and no line of the night's page may name revision 2.
        using var store = PlanTradesStore();

        RegisteredAgainBeforeTheNextSession(store, Assert.Single(Query(store, "SELECT candidate FROM candidate_register WHERE id = 200;")));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var stock in new[] { "M1", "M2" })
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400&plan={stock}"));
            var tags = Regex.Matches(page, "<a class=\"vtag\" data-revision=\"(?<number>\\d+)\" data-family=\"breakout\"[^>]*>(?<words>[^<]*)</a>");

            Assert.NotEmpty(tags);
            Assert.All(tags, tag => Assert.Equal("1", tag.Groups["number"].Value));
            Assert.DoesNotContain("Revision 2", page, StringComparison.Ordinal);
        }
    }

    // A book's live rule registered again under its own name and settings, as a remedy does where its code moves: retired and
    // registered at one instant inside the freeze, after the night drawn.
    static void RegisteredAgainInTheFreeze(TemporaryStore store, string candidate, long id)
    {
        const string At = "2026-12-10T12:00:00Z";

        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) " +
            $"SELECT {id}, candidate, rule, test, evaluator, parameters, 'moved', '{CandidateFamily.Retired}', candidate, '{At}', 'its code moved' FROM candidate_register WHERE candidate = '{Doubled(candidate)}' AND event = '{CandidateFamily.Registered}';");
        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) " +
            $"SELECT {id + 1}, candidate, rule, test, evaluator, parameters, 'moved', '{CandidateFamily.Registered}', NULL, '{At}', NULL FROM candidate_register WHERE candidate = '{Doubled(candidate)}' AND event = '{CandidateFamily.Registered}';");
    }

    static string RunningCellOf(string page, string family) =>
        Regex.Replace(Regex.Matches(Regex.Match(page, $"<tr class=\"st-row[^>]*data-setup=\"{family}\".*?</tr>", RegexOptions.Singleline).Value, "<td>.*?</td>", RegexOptions.Singleline)[1].Value, "<[^>]+>", string.Empty);

    [Theory]
    [InlineData(QualityRule.Name, "holdings")]
    [InlineData(ImprovingRule.Name, "trades")]
    public async Task ABooksCardOfAPastNightSaysTheDayItsSettingsWereFixedAndNotTheDayItsRuleWasRegisteredAgain(string family, string counted)
    {
        using var store = family == QualityRule.Name ? await FrozenQualityStore() : await FrozenImprovingStore();

        RegisteredAgainInTheFreeze(store, family == QualityRule.Name ? MidLive : MidImprovingLive, 900);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));
        var section = Assert.Single(Blocks(page, $"<section class=\"card setup-card\" id=\"setup-{family}\".*?</section></div></section>"));

        // Fixed the day it was first frozen on that name, its record counted from its revision's first session, and never said
        // frozen on a night before the freeze began.
        Assert.Matches($"data-fixed=\"2026-09-30\"[^>]*>Its settings were fixed on 30 Sep after its history test from 2019: \\d+ {counted}", section);
        Assert.Contains("Its settings were fixed on 30 Sep 2026 after its test over the past. Revision 1 started running on 30 Sep 2026, and its record counts from then.", section, StringComparison.Ordinal);
        Assert.Equal("Revision 1, running since 30 Sep 2026", RunningCellOf(page, family));
        Assert.DoesNotContain("10 Dec", page, StringComparison.Ordinal);
    }

    // The Fundamentals rule registered on Saturday 31 Oct and first run on Monday 2 Nov: a card of the night of 30 Oct holds no
    // test of its settings and says the day it first ran, never that they were fixed on a day after the night; from 2 Nov it
    // says both.
    [Fact]
    public void ABooksCardOfANightBeforeItsRuleWasRegisteredNamesNoLaterDayItsSettingsWereFixed()
    {
        var card = FundamentalsCard([Improver("AIG", 6, 6, MarkRenderer.BoughtWords)]) with { LiveSince = new DateOnly(2026, 10, 31) };
        var families = new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal) { [ImprovingRule.Name] = [new RevisionView(1, new DateOnly(2026, 11, 2), null, null)] };

        string On(DateOnly night)
        {
            using var scope = RevisionTags.Use("600", families, night);

            return WebUtility.HtmlDecode(new MarkRenderer().ImprovingCard(card with { Night = night }));
        }

        var before = On(new DateOnly(2026, 10, 30));

        Assert.DoesNotContain("Its settings were fixed on", before, StringComparison.Ordinal);
        Assert.Contains(", and its record counts from then.", before, StringComparison.Ordinal);
        Assert.Contains("Its settings were fixed on 31 Oct 2026 after its test over the past. Revision 1 started running on 2 Nov 2026, and its record counts from then.", On(new DateOnly(2026, 11, 2)), StringComparison.Ordinal);
    }

    [Fact]
    public void ABooksSettingsWereFixedAtTheLastFreezeByTheNightAndAtItsFirstOnANightBeforeThemAll()
    {
        static DateTimeOffset At(int month, int day) => new(2026, month, day, 12, 0, 0, TimeSpan.Zero);

        static CandidateRow Row(long id, string candidate, DateTimeOffset at, string? retires = null) =>
            new(id, candidate, "quality-500", retires is null ? CandidateFamily.Registered : CandidateFamily.Retired, retires, at);

        const string First = FamilyRecords.LivePrefix + "S&P 500 quality rule at a floor of 7";
        const string Second = FamilyRecords.LivePrefix + "S&P 500 quality rule at a score";

        // The first rule fixed on 25 Oct and registered again at once on 30 Oct, replaced on 10 Nov by a second, and back from
        // 14 Nov, registered again at once on 10 Dec. The S&P 400's own registration between them is not read.
        CandidateRow[] register =
        [
            Row(1, First, At(10, 25)),
            Row(2, First, At(10, 30), retires: First),
            Row(3, First, At(10, 30)),
            Row(4, First, At(11, 10), retires: First),
            Row(5, Second, At(11, 10)),
            new(6, FamilyRecords.LivePrefix + "S&P 400 quality rule", "quality-400", CandidateFamily.Registered, null, At(11, 12)),
            Row(7, Second, At(11, 14), retires: Second),
            Row(8, First, At(11, 14)),
            Row(9, First, At(12, 10), retires: First),
            Row(10, First, At(12, 10)),
        ];

        DateTimeOffset Fixed(int row, int month, int day) => TonightScreen.FixedAt(register[row], register, new DateOnly(2026, month, day)).At;

        Assert.Equal(At(10, 25), Fixed(9, 10, 26));
        Assert.Equal(At(10, 25), Fixed(9, 11, 9));
        Assert.Equal(At(11, 10), Fixed(4, 11, 12));
        Assert.Equal(At(11, 14), Fixed(9, 11, 16));
        Assert.Equal(At(11, 14), Fixed(9, 12, 21));
        Assert.Equal(At(10, 25), Fixed(9, 10, 23));
    }

    [Fact]
    public async Task TheSp500sPlansOfAPastNightSayNoRuleFrozenBeforeTheFreezeBegan()
    {
        using var store = await FamilyPagesStore();

        var (code, said) = await FixtureExpectations.RegisterVerbAt(store, new DateTimeOffset(2026, 9, 30, 12, 0, 0, TimeSpan.Zero), RegisterVerb.IndexFamily, QualityRule.Name, "--index", "GSPC", "--parameters", "floor=7,valuation=1,trend=0,book=10,sale=0");

        Assert.True(code == 0, said);

        var live = Core.Candidates.FamilyRecords.LivePrefix + "S&P 500 quality rule at " + QualityRules.Short(QualityRule.Starting);
        var settings = Doubled(QualityFamily.Settings(QualityRule.Starting, live));

        RegisteredAgainInTheFreeze(store, live, 900);
        store.Execute($"INSERT INTO quality_night (rule, index_code, session_date, members, scored, qualified, held, reshuffle, settings, fault) VALUES ('{Doubled(live)}', 'GSPC', '{TheSwitch}', 3, 3, 0, 0, 1, '{settings}', NULL);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}"));

        Assert.Equal("Revision 1, running since 30 Sep 2026", RunningCellOf(page, QualityRule.Name));
        Assert.DoesNotContain("rules frozen until", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APastNightsPlansBeforeARulesFirstRevisionSayWhenItFirstRanAndNameNoRevision()
    {
        // The rule's one registration is of Saturday 3 Oct and its first session 5 Oct, so on the night of 2 Oct no revision had run.
        using var store = UniversesStore();

        RegisteredAgainBeforeTheNextSession(store, null);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));

        Assert.Contains("<b>Breakout</b></td><td><span class=\"status-pill live\">First ran 5 Oct 2026</span>", page, StringComparison.Ordinal);
        Assert.Contains("It started running on 5 Oct 2026.", page, StringComparison.Ordinal);
        Assert.Contains("data-plan=\"M1\" data-g=\"new\" data-family=\"breakout\"", page, StringComparison.Ordinal);
        Assert.DoesNotMatch("<a class=\"vtag\"[^>]*data-family=\"breakout\"", page);
        Assert.DoesNotContain("unning since 5 Oct 2026", page, StringComparison.Ordinal);
    }
}
