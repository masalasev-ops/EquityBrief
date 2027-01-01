using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The page of everything running over a register written here by hand: each test listed under its rule with what the rule does and what
// the test does instead, the totals what the register holds, a test added or changed or stopped told so at once, and the sweep's own
// reading of the register finding each line and each total of the page put wrong.
// see: Everything running lists each test as what its rule does and what the test does instead
public partial class ReadSurface
{
    static readonly DateTimeOffset RunsAt = new(2026, 12, 30, 23, 0, 0, TimeSpan.Zero);

    static IReadOnlyDictionary<string, double> Settings(params (string Key, double Value)[] settings) =>
        settings.ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal);

    static IReadOnlyDictionary<string, double> But(IReadOnlyDictionary<string, double> settings, params (string Key, double Value)[] moved)
    {
        var changed = new Dictionary<string, double>(settings, StringComparer.Ordinal);

        foreach (var (key, value) in moved)
        {
            changed[key] = value;
        }

        return changed;
    }

    static IReadOnlyDictionary<string, double> WithoutItsPlan(IReadOnlyDictionary<string, double> settings, params (string Key, double Value)[] moved) =>
        But(settings.Where(one => !one.Key.StartsWith("plan_", StringComparison.Ordinal)).ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal), moved);

    // Bounce on the S&P 500: waits up to 20 days for a further dip of 1.1 normal days' moves, its stop 4 under the price paid, the whole
    // sold at the first price level or at 2 times the risk where there is none.
    static readonly IReadOnlyDictionary<string, double> LargeBounce = Settings(
        ("strengthFloor", 0.5), ("depthLow", 1), ("depthHigh", 5), ("dryUpCeiling", 1e9), ("arrivalSessions", 3), ("earningsWindowSessions", 5), ("rewardToRiskFloor", 1.5), ("stopLow", 0.5), ("stopHigh", 4), ("breadthFloor", 0.45),
        ("marketGate", 1), ("trade", 1), ("plan_entry", 5), ("plan_distance", 1.13), ("plan_window", 20), ("plan_stop", 4), ("plan_sale", 1), ("plan_take_profit", 2), ("plan_take_profit_shape", 1));

    static readonly IReadOnlyDictionary<string, double> SmallBounce = Settings(
        ("strength", 0.5), ("depthLow", 1), ("depthHigh", 3), ("dryUp", 0), ("freshness", 3), ("rewardToRisk", 2.5), ("stopLow", 0.5), ("stopHigh", 2.5), ("band", 2), ("market", 0), ("largeBreadth", 0), ("breadthFloor", 0.35), ("floors", 1),
        ("lowestClose", 5), ("quality", 1), ("plan_entry", 5), ("plan_distance", 1), ("plan_window", 10), ("plan_stop", 3), ("plan_sale", 0), ("plan_take_profit", 1.5), ("plan_take_profit_shape", 3));

    static readonly IReadOnlyDictionary<string, double> LargeBreakout = Settings(
        ("highSessions", 126), ("volumeMultiple", 1.5), ("rangeCeiling", 0.85), ("stopMoves", 2), ("plan_entry", 4), ("plan_window", 20), ("plan_stop", 2.5), ("plan_sale", 2), ("plan_take_profit", 3), ("plan_take_profit_shape", 3));

    static readonly IReadOnlyDictionary<string, double> LargeEarnings = Settings(
        ("windowSessions", 3), ("reactionMoves", 0.5), ("volumeMultiple", 2), ("targetRiskMultiple", 2.5), ("stopFloorMoves", 0), ("plan_entry", 0), ("plan_range_ceiling", 0.5), ("plan_range_floor", 2), ("plan_stop", 2), ("plan_sale", 1), ("plan_take_profit", 3),
        ("plan_take_profit_shape", 2));

    static readonly IReadOnlyDictionary<string, double> SmallEarnings = Settings(
        ("windowSessions", 3), ("reactionMoves", 1), ("volumeMultiple", 2), ("targetMultiple", 2), ("stopFloor", 0), ("largeBreadth", 2), ("breadthFloor", 0), ("floors", 1), ("quality", 1));

    static readonly IReadOnlyDictionary<string, double> LargeHeavyweight = Settings(
        ("largest", 10), ("lookBack", 126), ("leaders", 1), ("fundReturn", 1), ("highBeta", 0), ("weekly", 0), ("soldOnLeading", 1), ("soldUnderAverage", 0));

    static readonly IReadOnlyDictionary<string, double> LargeQuality = Settings(("floor", 7), ("valuation", 1), ("trend", 0), ("book", 10), ("sale", 0));

    static readonly IReadOnlyDictionary<string, double> LargeImproving = Settings(("buy", 8), ("flag", 0), ("rise", 1), ("faster", 1), ("hold", 7), ("limit", 126));

    static CandidateRow Row(long id, string candidate, string evaluator, IReadOnlyDictionary<string, double> settings, DateTimeOffset at) =>
        new(id, candidate, evaluator, CandidateFamily.Registered, null, at, JsonSerializer.Serialize(settings));

    static CandidateRow Stopped(long id, string candidate, string evaluator, DateTimeOffset at) =>
        new(id, candidate + " stopped", evaluator, CandidateFamily.Retired, candidate, at, Evidence: "the operator's word");

    static DateTimeOffset On(int month, int day) => new(2026, month, day, 21, 0, 0, TimeSpan.Zero);

    // Bounce on the S&P 500 with two tests and on the S&P 600 with one, and Quality on the S&P 500 with one.
    static CandidateRow[] RunningRegister() =>
    [
        Row(1, "the live bounce", "swing-filter", LargeBounce, On(12, 1)),
        Row(2, "a stronger bounce", "swing-filter", But(LargeBounce, ("strengthFloor", 0.75)), On(12, 1)),
        Row(3, "a bounce in any market", "swing-filter", But(LargeBounce, ("marketGate", 0), ("depthHigh", 3)), On(12, 2)),
        Row(4, "the live small bounce", "pullback-600", SmallBounce, On(12, 1)),
        Row(5, "a small bounce at 2 to 1", "pullback-600", But(SmallBounce, ("rewardToRisk", 2)), On(12, 3)),
        Row(6, "the live quality", "quality-500", LargeQuality, On(12, 1)),
        Row(7, "a wider quality", "quality-500", But(LargeQuality, ("book", 20)), On(12, 1)),
    ];

    static readonly WaitingVariantRow OneWaits = new("the background bad open", "the live bounce", new DateOnly(2026, 11, 25), false, 0, 0, 0, null, 0, null) { Moves = Settings(("plan_range_floor", 2)) };

    static RunningHeld HeldOf(IReadOnlyList<CandidateRow> register, params WaitingVariantRow[] waiting) => RunningHeld.Of(register, RunsAt, PickerVersionsRead.None, [], [], waiting);

    static string RunningPageOf(IReadOnlyList<CandidateRow> register, string picked, UniverseChoice index, params WaitingVariantRow[] waiting)
    {
        var strategies = EverythingRunning.Of(register, RunsAt);
        var view = new EverythingRunningView(
            new DateOnly(2026, 12, 30),
            EverythingRunningView.Pick(picked, strategies),
            strategies,
            [.. Universes.Offered.Where(one => SharedPaper.RunsOn(one.Code)).Select(one => new RunningShared(one.Code, null))],
            EverythingRunning.Waiting([.. waiting.Where(one => !one.Registered).Select(one => (one.Live, one.Moves, one.WalkedFrom))], register, RunsAt));

        return SinglePageApp.RunningRegion(view, index, 100_000m, $"<span class=\"{Cards.PageIndex}\" data-page-index=\"{index.Word}\"></span>");
    }

    static string[] Miscounted(string page, RunningHeld held) => [.. SiteSweep.RunningCounts(page, held)];

    static string[] Misstated(string page, RunningHeld held) => [.. SiteSweep.RunningStatements(page, held)];

    // A row of the page as its cells' words: the test's name, what the rule does, what the test does and its effect.
    static string[] RunningRow(string page, string key)
    {
        var row = Regex.Match(page, $"<tr data-running-(?:test|waits)=\"{Regex.Escape(key)}\".*?</tr>", RegexOptions.Singleline).Value;

        return [.. Regex.Matches(row, "<td[^>]*>(?<cell>.*?)</td>", RegexOptions.Singleline).Select(cell => Regex.Replace(Regex.Replace(WebUtility.HtmlDecode(cell.Groups["cell"].Value), "<[^>]+>", " "), "\\s+", " ").Trim())];
    }

    [Fact]
    public void EveryTestIsListedUnderItsRuleAndTheTotalsAreWhatTheRegisterHolds()
    {
        var (register, held) = (RunningRegister(), HeldOf(RunningRegister(), OneWaits));
        var page = RunningPageOf(register, SetupFamilies.Pullback, Universes.Large, OneWaits);

        // Three rules, two shared accounts, four tests and one waiting.
        Assert.Contains("<b>10 on paper:</b> 3 main accounts, 2 shared accounts, 4 tests and 1 waiting.", page, StringComparison.Ordinal);
        Assert.Equal((3, 4), (held.Accounts, held.Tests));

        Assert.Equal(["Needs a stronger stock", "Stronger than half of the index", "Stronger than three quarters of it over the past year", "Fewer buys"], RunningRow(page, "a-stronger-bounce")[..4]);
        Assert.Equal("1 Dec", RunningRow(page, "a-stronger-bounce")[4]);

        // A test of two settings says both of each side and that it changes more than one thing.
        var two = RunningRow(page, "a-bounce-in-any-market");

        Assert.EndsWith(TestLine.MoreThanOne, two[0], StringComparison.Ordinal);
        Assert.Equal(("A dip of 1 to 5 normal days' moves", "Buys only while 45% of the index's stocks are above their 200-day average"), (Regex.Match(two[1], "A dip.*?moves").Value, Regex.Match(two[1], "Buys only.*").Value));
        Assert.Contains("Buys in any market", two[2], StringComparison.Ordinal);

        // A smaller range of dips buys fewer and any market more, so the two together buy differently.
        Assert.Equal("Buys differently", two[3]);

        // Each box opens the page on its own index with the strategy kept, and an address naming no strategy opens the first.
        Assert.Equal(
            ["GSPC 500", "MID 400", "SML 600"],
            Regex.Matches(page, "data-running-index=\"(?<code>[^\"]*)\"[^>]* href=\"#/paper/running\\?universe=(?<word>[0-9]+)&amp;of=pullback\"").Select(box => box.Groups["code"].Value + " " + box.Groups["word"].Value));

        foreach (var asked in new[] { null, "no strategy's name" })
        {
            Assert.Equal(SetupFamilies.Pullback, EverythingRunningView.Pick(asked, EverythingRunning.Of(register, RunsAt)));
        }

        Assert.Equal(EverythingRunningView.TheWaiting, EverythingRunningView.Pick("waiting", EverythingRunning.Of(register, RunsAt)));
        Assert.Equal(EverythingRunningView.TheShared, EverythingRunningView.Pick(null, []));

        // Another index and another strategy show their own, and an index with no test says so.
        Assert.Equal("Room to rise at least 2.5 times the risk", RunningRow(RunningPageOf(register, SetupFamilies.Pullback, Universes.Small, OneWaits), "a-small-bounce-at-2-to-1")[1]);
        Assert.Equal(["Holds more stocks", "Holds up to 10 stocks", "Up to 20", "More buys"], RunningRow(RunningPageOf(register, QualityRule.Name, Universes.Large, OneWaits), "a-wider-quality")[..4]);
        Assert.Contains("No tests run on this index.", RunningPageOf(register, QualityRule.Name, Universes.Mid, OneWaits), StringComparison.Ordinal);

        // The waiting one is told the same way, beside the rule as it stands.
        Assert.Equal(["Buys however far below its price it opens", "Doesn't buy if it opens more than 2 normal days' moves below", "25 Nov"], RunningRow(RunningPageOf(register, "waiting", Universes.Large, OneWaits), "pullback GSPC")[1..]);

        // The sweep finds nothing on any of them.
        foreach (var picked in new[] { SetupFamilies.Pullback, QualityRule.Name, EverythingRunningView.TheShared, EverythingRunningView.TheWaiting })
        {
            foreach (var index in Universes.Offered)
            {
                var drawn = RunningPageOf(register, picked, index, OneWaits);

                Assert.Empty(Miscounted(drawn, held));
                Assert.Empty(Misstated(drawn, held));
            }
        }
    }

    // A test registered, registered again at another setting and stopped is told so by the register alone, the page's words and its totals
    // with it; and a waiting test that has registered since is on the list no more.
    [Fact]
    public void ATestAddedOrChangedOrStoppedIsToldSoByItself()
    {
        CandidateRow[] added = [.. RunningRegister(), Row(8, "a patient bounce", "swing-filter", But(LargeBounce, ("arrivalSessions", 5)), On(12, 10))];
        CandidateRow[] changed = [.. added, Row(9, "a patient bounce", "swing-filter", But(LargeBounce, ("arrivalSessions", 8)), On(12, 15))];
        CandidateRow[] stopped = [.. changed, Stopped(10, "a patient bounce", "swing-filter", On(12, 20))];

        string Page(CandidateRow[] register) => RunningPageOf(register, SetupFamilies.Pullback, Universes.Large);

        Assert.Equal(["Accepts a slower turn", "Turns back up within 3 trading days", "Within 5", "More buys", "10 Dec"], RunningRow(Page(added), "a-patient-bounce")[..5]);
        Assert.Contains(" 5 tests and 0 waiting", Page(added), StringComparison.Ordinal);
        Assert.Equal(["Within 8", "15 Dec"], new[] { RunningRow(Page(changed), "a-patient-bounce")[2], RunningRow(Page(changed), "a-patient-bounce")[4] });
        Assert.DoesNotContain("a-patient-bounce", Page(stopped), StringComparison.Ordinal);
        Assert.Contains(" 4 tests and 0 waiting", Page(stopped), StringComparison.Ordinal);

        Assert.All(new[] { added, changed, stopped }, register => Assert.Empty(Miscounted(Page(register), HeldOf(register)).Concat(Misstated(Page(register), HeldOf(register)))));

        // The page as it stood before each is found to miss the change.
        Assert.Contains("it draws Bounce in an uptrend's a-patient-bounce 0 times, and the store holds it 1 time", Miscounted(Page(RunningRegister()), HeldOf(added)));
        Assert.Contains("it draws Bounce in an uptrend's a-patient-bounce 1 time, and the store holds it 0 times", Miscounted(Page(changed), HeldOf(stopped)));

        var registered = OneWaits with { Registered = true };

        Assert.Contains("None is waiting for a place.", RunningPageOf(RunningRegister(), EverythingRunningView.TheWaiting, Universes.Large, registered), StringComparison.Ordinal);
        Assert.Empty(Miscounted(RunningPageOf(RunningRegister(), EverythingRunningView.TheWaiting, Universes.Large, registered), HeldOf(RunningRegister(), registered)));
    }

    // The rule registered again at other settings: each line says what it does now, a test at the settings it moved to tests nothing, and
    // the page as it stood before is found by each line that no longer holds.
    [Fact]
    public void WhatARuleDoesIsWhatTheVersionRunningNowDoes()
    {
        CandidateRow[] moved = [.. RunningRegister(), Row(8, "the live bounce", "swing-filter", But(LargeBounce, ("strengthFloor", 0.75), ("breadthFloor", 0.6)), On(12, 20))];
        var (before, now) = (RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large), RunningPageOf(moved, SetupFamilies.Pullback, Universes.Large));

        Assert.Contains("Buys only while 60% of the index's stocks are above their 200-day average", RunningRow(now, "a-bounce-in-any-market")[1], StringComparison.Ordinal);
        Assert.Contains("Stronger than three quarters of the index", RunningRow(now, "a-bounce-in-any-market")[1], StringComparison.Ordinal);
        Assert.Equal(("Version 1, since 1 Dec", "Version 2, since 21 Dec"), (Began(before), Began(now)));

        // What the S&P 500's own box says of the version running, which the other indexes' boxes beside it say of theirs.
        static string Began(string page) => Regex.Match(page, "data-running-index=\"GSPC\".*?<span class=\"er-itv\">(?<said>[^<]*)</span>", RegexOptions.Singleline).Groups["said"].Value;

        Assert.Empty(Misstated(now, HeldOf(moved)));
        Assert.Equal(
            [
                "it says Bounce in an uptrend on the S&P 500 does this: \"Stronger than half of the index\", and the settings it runs with say otherwise",
                "it says Bounce in an uptrend on the S&P 500 does this: \"Buys only while 45% of the index's stocks are above their 200-day average\", and the settings it runs with say otherwise",
            ],
            Misstated(before, HeldOf(moved)));

        // Registered again at the settings it runs, under its own name or another, it is the same version since the same day.
        Assert.All(
            new[] { "the live bounce", "the live bounce named again" },
            name => Assert.Equal("Version 1, since 1 Dec", Began(RunningPageOf([.. RunningRegister(), Row(8, name, "swing-filter", LargeBounce, On(12, 20))], SetupFamilies.Pullback, Universes.Large))));

        // Another rule put live since is the one running, and the one before it is told beside it.
        CandidateRow[] second = [.. RunningRegister(), Row(8, "the live bounce put in later", "swing-filter", But(LargeBounce, ("breadthFloor", 0.6)), On(12, 20))];
        var later = RunningPageOf(second, SetupFamilies.Pullback, Universes.Large);

        Assert.Equal(
            ("Buys only while 60% of the index's stocks are above their 200-day average", "45% of them"),
            (RunningRow(later, "the-live-bounce")[1], RunningRow(later, "the-live-bounce")[2]));
        Assert.Empty(Misstated(later, HeldOf(second)).Concat(Miscounted(later, HeldOf(second))));
    }

    // What a test alone is called and said to do: a perfect score is said so and any other higher score is not, a nearer stop sells
    // sooner and a further one gives more room. A setting that moves nothing is left out of what a test of another changes, and one
    // no words are written for is said so and never left out.
    [Fact]
    public void ATestIsCalledByWhatItsSettingDoes()
    {
        string[] Told(string evaluator, string strategy, IReadOnlyDictionary<string, double> rule, IReadOnlyDictionary<string, double> test) =>
            RunningRow(RunningPageOf([Row(1, "the live rule", evaluator, rule, On(12, 1)), Row(2, "test 1", evaluator, test, On(12, 1))], strategy, Universes.Large), "test-1");

        Assert.Equal("Needs a perfect score", Told("improving-500", ImprovingRule.Name, LargeImproving, But(LargeImproving, ("buy", 9)))[0]);
        Assert.Equal("Needs a higher score", Told("improving-500", ImprovingRule.Name, But(LargeImproving, ("buy", 7)), LargeImproving)[0]);
        Assert.Equal("Sells a loser sooner", Told("swing-filter", SetupFamilies.Pullback, LargeBounce, But(LargeBounce, ("plan_stop", 2.5)))[0]);
        Assert.Equal("Gives a loser more room", Told("swing-filter", SetupFamilies.Pullback, But(LargeBounce, ("plan_stop", 2.5)), LargeBounce)[0]);

        var patient = Told("drift", DriftRule.Name, LargeEarnings, But(LargeEarnings, ("windowSessions", 5)));

        Assert.Equal(["Buys later after the report", "Within 3 trading days of the report", "Within 5", "More buys"], patient[..4]);
        Assert.Equal(patient, Told("drift", DriftRule.Name, LargeEarnings, But(LargeEarnings, ("windowSessions", 5), ("stopFloorMoves", 1))));

        TestSettings With(string words) => new([new RuleChip("a setting added since", words)], LargeBounce);

        Assert.Equal(new TestLine(TestWords.NoWords, TestWords.NoWords, TestWords.NoWords, TestWords.Buys, 1) { Whole = TestWords.NoWords }, TestWords.Of(SetupFamilies.Pullback, With("at 1"), With("at 2")));
        Assert.Null(TestWords.Of(SetupFamilies.Pullback, With("at 1"), With("at 1")));
    }

    // The money of a rule and of each test: the rule's beside what its fund made over the same days, and each test's beside its rule's,
    // said to be better or worse by which made more.
    [Fact]
    public void ATestsMoneyStandsBesideItsRulesAndTheRulesBesideItsFund()
    {
        var register = RunningRegister();
        var strategies = EverythingRunning.Of(register, RunsAt);

        // Started with 100,000 each: the rule made 900 where its fund moved 0.7%, and the tests made 1,100.40 and 650 over the same days.
        static PaperStatement Holding(decimal now, double? fund = null) => new(100_000m, now, now, [], fund);

        RunningTest[] tests =
        [
            .. strategies[0].Rules[0].Tests.Select((test, at) => at == 0
                ? test with { Account = Holding(101_100.40m), AgainstItsRule = 200.40m }
                : test with { Account = Holding(100_650m), AgainstItsRule = -250m }),
        ];
        var rule = strategies[0].Rules[0] with { Account = Holding(100_900m, 0.007), Tests = tests };
        var view = new EverythingRunningView(new DateOnly(2026, 12, 30), SetupFamilies.Pullback, [strategies[0] with { Rules = [rule, .. strategies[0].Rules.Skip(1)] }, .. strategies.Skip(1)], [], []);
        var page = SinglePageApp.RunningRegion(view, Universes.Large, 100_000m);

        Assert.Equal(700m, rule.FundMade);
        Assert.Equal("Made +$900 · its fund +$700", WebUtility.HtmlDecode(Regex.Replace(Regex.Match(page, "data-running-made=\"900.00\">(?<said>.*?)</span><span class=\"er-itv\">", RegexOptions.Singleline).Groups["said"].Value, "<[^>]+>", string.Empty)));
        Assert.Equal(["+$1,100", "$200 better"], RunningRow(page, "a-stronger-bounce")[5..]);
        Assert.Equal(["+$650", "$250 worse"], RunningRow(page, "a-bounce-in-any-market")[5..]);
    }

    // The sweep of every page reads this one wherever it stands in the site, and finds a total put wrong on it.
    [Fact]
    public async Task TheSweepOfEveryPageHoldsWhatRunsToWhatTheStoreHolds()
    {
        var (page, held) = (RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large, OneWaits), HeldOf(RunningRegister(), OneWaits));

        async Task<string[]> Swept(string html) =>
        [
            .. (await SiteSweep.CheckAsync(
                    new SiteSweep.Drawn("/screens/paper/running?universe=500", "S&P 500", string.Empty, 200, html, TimeSpan.Zero, false),
                    new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal),
                    _ => Task.FromResult<OrderStatusBook?>(null),
                    away: false,
                    onPaper: held))
                .Found.Select(found => found.Words),
        ];

        Assert.DoesNotContain(await Swept(page), words => words.StartsWith("it counts ", StringComparison.Ordinal) || words.StartsWith("it says Bounce", StringComparison.Ordinal));

        var wrong = await Swept(page.Replace("data-running-tests=\"4\"", "data-running-tests=\"5\"", StringComparison.Ordinal).Replace("Stronger than half of the index", "Stronger than two thirds of the index", StringComparison.Ordinal));

        Assert.Contains("it counts 5 tests, and the store holds 4", wrong);
        Assert.Contains("it says Bounce in an uptrend on the S&P 500 does this: \"Stronger than two thirds of the index\", and the settings it runs with say otherwise", wrong);
    }

    // Every setting of every strategy moved one at a time, told from the rule's side and from the test's: no line is without words, no two
    // tests of a strategy are named alike, the check holds each thing said of the rule, and finds each figure in it put wrong.
    public static TheoryData<string> MovedStrategies => new(MovedOf.Keys);

    // What each test beneath moves, in their order, worked by hand from what each setting does: more buys, fewer, fewer or smaller,
    // buys or sells differently, another order, nothing.
    static readonly Dictionary<string, string> EffectsOf = new(StringComparer.Ordinal)
    {
        ["bounce on the large caps"] = "FFFFMFFFFM FFFFFB-OOO SFFBBBBBBB BSSFSSSSSS SBBSS",
        ["bounce on the small caps"] = "FFMFMMMMMB FMFSSSSSB",
        ["breakout on the large caps"] = "FMFMMNFFSS",
        ["strong earnings on the large caps"] = "MFFFNFBBBS BS",
        ["strong earnings on the small caps"] = "SSMFBFFF SSSSSSSSSS",
        ["sector heavyweights on the large caps"] = "MMBBMBFBSS SSBB",
        ["quality on the large caps"] = "FMFFMS",
        ["fundamentals on the large caps"] = "FFMMSS",
    };

    static char EffectLetter(string effect) => effect switch
    {
        TestWords.More => 'M',
        TestWords.Fewer => 'F',
        TestWords.Smaller => '-',
        TestWords.Buys => 'B',
        TestWords.Sells => 'S',
        TestWords.Order => 'O',
        TestWords.Nothing => 'N',
        _ => '?',
    };

    // The older menu's way of selling at a standing target, and one of each kind of that menu, with and without what a trade must be up.
    static readonly double AtTheTouch = ExitMenu.Swing.Single(one => one.Kind == ExitKind.Standing).Number;

    static readonly double[] EachWay = [.. ExitMenu.Swing.GroupBy(one => (one.Kind, one.J > 0, one.X > 0)).Select(ways => (double)ways.First().Number)];

    static readonly Dictionary<string, (string Evaluator, string Strategy, UniverseChoice Index, IReadOnlyDictionary<string, double> Rule, IReadOnlyDictionary<string, double>[] Tests)> MovedOf = new(StringComparer.Ordinal)
    {
        ["bounce on the large caps"] = ("swing-filter", SetupFamilies.Pullback, Universes.Large, LargeBounce,
        [
            But(LargeBounce, ("strengthFloor", 0.6667)), But(LargeBounce, ("depthHigh", 3)), But(LargeBounce, ("depthLow", 2)), But(LargeBounce, ("dryUpCeiling", 0.8)), But(LargeBounce, ("arrivalSessions", 5)),
            But(LargeBounce, ("earningsWindowSessions", 10)), But(LargeBounce, ("rewardToRiskFloor", 2)), But(LargeBounce, ("stopHigh", 3)), But(LargeBounce, ("stopLow", 1)), But(LargeBounce, ("marketGate", 0)), But(LargeBounce, ("breadthFloor", 0.6)),
            But(LargeBounce, ("skipDeteriorating", 1)), But(LargeBounce, ("leaderSectors", 4), ("leaderShareOf", 4)), But(LargeBounce, ("bestOf", 3)), But(LargeBounce, ("raisedEstimates", 1)), But(LargeBounce, ("reward_traded", 2)), But(LargeBounce, ("exposure", 0.4)),
            But(LargeBounce, ("order_expected", 1)), But(LargeBounce, ("ranking", 1)), But(LargeBounce, ("ranking", 2)), But(LargeBounce, ("time_limit", 40)), But(LargeBounce, ("per_night", 3)), But(LargeBounce, ("also_" + LedgerReadings.All[0].Column + "_above", 1)),
            But(LargeBounce, ("plan_window", 10)), But(LargeBounce, ("plan_distance", 0.5)), But(LargeBounce, ("plan_entry", 4), ("plan_distance", 0)), But(LargeBounce, ("plan_entry", 1), ("plan_distance", 0)), But(LargeBounce, ("plan_entry", 2), ("plan_distance", 0)),
            But(LargeBounce, ("plan_entry", 3), ("plan_distance", 0)), But(LargeBounce, ("plan_entry", 1), ("plan_distance", 0), ("plan_stop", -1)), But(LargeBounce, ("plan_entry", 0), ("plan_distance", 0), ("plan_window", 0)), But(LargeBounce, ("plan_stop", 2.5)), But(LargeBounce, ("plan_stop", -2)),
            But(LargeBounce, ("plan_range_floor", 2)), But(LargeBounce, ("plan_sessions", 20)), But(LargeBounce, ("plan_take_profit", 3)), But(LargeBounce, ("plan_take_profit_shape", 2)), But(LargeBounce, ("plan_take_profit_shape", 3)), But(LargeBounce, ("plan_sale", 3)),
            But(LargeBounce, ("plan_sale", 2)), But(LargeBounce, ("plan_sale", 3), ("plan_take_profit", 0), ("plan_take_profit_shape", 0)), WithoutItsPlan(LargeBounce), WithoutItsPlan(LargeBounce, ("trade", 0)), WithoutItsPlan(LargeBounce, ("exit", AtTheTouch)), WithoutItsPlan(LargeBounce, ("exit", 1)),
        ]),
        ["bounce on the small caps"] = ("pullback-600", SetupFamilies.Pullback, Universes.Small, SmallBounce,
        [
            But(SmallBounce, ("strength", 0.6667)), But(SmallBounce, ("strength", 0.6)), But(SmallBounce, ("depthHigh", 5)), But(SmallBounce, ("dryUp", 0.8)), But(SmallBounce, ("freshness", 5)), But(SmallBounce, ("rewardToRisk", 2)), But(SmallBounce, ("stopHigh", 4)), But(SmallBounce, ("band", 0)),
            But(SmallBounce, ("largeBreadth", 2)), But(SmallBounce, ("largeBreadth", 1)), But(SmallBounce, ("breadthFloor", 0.5)), But(SmallBounce, ("quality", 0)), But(SmallBounce, ("quality", 2)), But(SmallBounce, ("plan_sale", 1)), But(SmallBounce, ("plan_sale", 2)),
            But(SmallBounce, ("plan_sale", 3)), But(SmallBounce, ("plan_take_profit_shape", 1)), But(SmallBounce, ("plan_take_profit_shape", 2)), WithoutItsPlan(SmallBounce),
        ]),
        ["breakout on the large caps"] = ("breakout", BreakoutRule.Name, Universes.Large, LargeBreakout,
        [
            But(LargeBreakout, ("highSessions", 251)), But(LargeBreakout, ("highSessions", 63)), But(LargeBreakout, ("volumeMultiple", 2)), But(LargeBreakout, ("rangeCeiling", 1)), But(LargeBreakout, ("rangeCeiling", 0)), But(LargeBreakout, ("stopMoves", 3)),
            But(LargeBreakout, ("indexAverageSessions", 200)), But(LargeBreakout, ("vixLookbackSessions", 10)), But(LargeBreakout, ("plan_sale", 0)), WithoutItsPlan(LargeBreakout, ("stopMoves", 3)),
        ]),
        ["strong earnings on the large caps"] = ("drift", DriftRule.Name, Universes.Large, LargeEarnings,
        [
            But(LargeEarnings, ("windowSessions", 5)), But(LargeEarnings, ("reactionMoves", 1)), But(LargeEarnings, ("reactionMoves", 2)), But(LargeEarnings, ("volumeMultiple", 3)), But(LargeEarnings, ("stopFloorMoves", 1)), But(LargeEarnings, ("readingVersion", 1)),
            But(LargeEarnings, ("plan_range_ceiling", 1)), But(LargeEarnings, ("plan_range_ceiling", 0), ("plan_range_floor", 0)), But(LargeEarnings, ("plan_entry", 6), ("plan_window", 10), ("plan_range_ceiling", 0), ("plan_range_floor", 0)), But(LargeEarnings, ("plan_sale", 0)),
            WithoutItsPlan(LargeEarnings), WithoutItsPlan(LargeEarnings, ("exit", AtTheTouch)),
        ]),
        ["strong earnings on the small caps"] = ("drift-600", DriftRule.Name, Universes.Small, SmallEarnings,
        [
            But(SmallEarnings, ("targetMultiple", 3)), But(SmallEarnings, ("stopFloor", 1)), But(SmallEarnings, ("wideWindow", 10)), But(SmallEarnings, ("peers", 1)), But(SmallEarnings, ("entry", 1)), But(SmallEarnings, ("revenueGrew", 1)),
            But(SmallEarnings, ("largeBreadth", 0), ("breadthFloor", 0.4)), But(SmallEarnings, ("largeBreadth", 1), ("breadthFloor", 0.4)), .. EachWay.Select(way => But(SmallEarnings, ("exit", way))),
        ]),
        ["sector heavyweights on the large caps"] = ("heavyweight", HeavyweightRule.Name, Universes.Large, LargeHeavyweight,
        [
            But(LargeHeavyweight, ("largest", 20)), But(LargeHeavyweight, ("largest", 0)), But(LargeHeavyweight, ("lookBack", 63)), But(LargeHeavyweight, ("lookBack", 251)), But(LargeHeavyweight, ("leaders", 2)), But(LargeHeavyweight, ("fundReturn", 0)),
            But(LargeHeavyweight, ("highBeta", 1)), But(LargeHeavyweight, ("weekly", 1)), But(LargeHeavyweight, ("soldUnderAverage", 1)), But(LargeHeavyweight, ("soldOnLeading", 0), ("soldUnderAverage", 1)), But(LargeHeavyweight, ("book_stop", 2), ("book_take_profit", 3)),
            But(LargeHeavyweight, ("book_stop", 4), ("book_take_profit", 3), ("book_take_profit_half", 1)), But(LargeHeavyweight, ("book_holds", 20)), But(LargeHeavyweight, ("book_reshuffle", 10)),
        ]),
        ["quality on the large caps"] = ("quality-500", QualityRule.Name, Universes.Large, LargeQuality,
        [
            But(LargeQuality, ("floor", 8)), But(LargeQuality, ("valuation", 0)), But(LargeQuality, ("valuation", 2)), But(LargeQuality, ("trend", 1)), But(LargeQuality, ("book", 20)), But(LargeQuality, ("sale", 1)),
        ]),
        ["fundamentals on the large caps"] = ("improving-500", ImprovingRule.Name, Universes.Large, LargeImproving,
        [
            But(LargeImproving, ("buy", 9)), But(LargeImproving, ("flag", 1)), But(LargeImproving, ("rise", 0)), But(LargeImproving, ("faster", 0)), But(LargeImproving, ("hold", 6)), But(LargeImproving, ("limit", 63)),
        ]),
    };

    [Theory]
    [MemberData(nameof(MovedStrategies))]
    public void EachSettingMovedIsToldAndHeldToTheRuleFromEitherSide(string named)
    {
        var (evaluator, strategy, index, rule, tests) = MovedOf[named];
        CandidateRow[] register = [Row(1, "the live rule", evaluator, rule, On(12, 1)), .. tests.Select((test, at) => Row(at + 2, "test " + (at + 1), evaluator, test, On(12, 1)))];
        var (page, held) = (RunningPageOf(register, strategy, index), HeldOf(register));

        Assert.DoesNotContain(TestWords.NoWords, WebUtility.HtmlDecode(page), StringComparison.Ordinal);
        Assert.Empty(Miscounted(page, held));
        Assert.True(Misstated(page, held) is { Length: 0 }, string.Join("\n", Misstated(page, held)));

        var names = Regex.Matches(page, "<td class=\"nm\"><a [^>]*>(?<name>[^<]*)</a>").Select(one => one.Groups["name"].Value).ToArray();

        Assert.Equal(tests.Length, names.Length);
        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());

        var effects = EffectsOf[named].Replace(" ", string.Empty, StringComparison.Ordinal);

        Assert.Equal(effects, string.Concat(tests.Select((_, at) => EffectLetter(RunningRow(page, "test-" + (at + 1))[3]))));
        FindsEachFigurePutWrong(page, held);

        // The rule at each test's settings, and the test at the rule's: what one way buys more the other buys fewer, and neither is told
        // as a test of nothing.
        foreach (var (test, effect) in tests.Zip(effects))
        {
            CandidateRow[] turned = [Row(1, "the live rule", evaluator, test, On(12, 1)), Row(2, "test 1", evaluator, rule, On(12, 1))];
            var (other, holds) = (RunningPageOf(turned, strategy, index), HeldOf(turned));
            var line = RunningRow(other, "test-1");

            Assert.DoesNotContain(TestWords.NoWords, WebUtility.HtmlDecode(other), StringComparison.Ordinal);
            Assert.NotEqual(TestWords.SameAsItsRule.Name, line[0]);
            Assert.True(Misstated(other, holds) is { Length: 0 }, string.Join("\n", Misstated(other, holds)));
            Assert.Contains(EffectLetter(line[3]), effect switch { 'F' or '-' => "M", 'M' => "F", 'N' => "N", _ => "BSO" });
            FindsEachFigurePutWrong(other, holds);
        }

        // Each figure a setting of the rule states, put wrong on the page.
        void FindsEachFigurePutWrong(string drawn, RunningHeld kept)
        {
            foreach (Match cell in Regex.Matches(drawn, "data-rule-does>(?<said>.*?)</td>", RegexOptions.Singleline))
            {
                foreach (Match figure in Regex.Matches(cell.Groups["said"].Value, "(?<![0-9A-Za-z.&#;-])[0-9]+(?:\\.[0-9]+)?(?![0-9.]*-day| out of 9, )"))
                {
                    var at = cell.Groups["said"].Index + figure.Index;
                    var wrong = drawn[..at] + (double.Parse(figure.Value, CultureInfo.InvariantCulture) + 1).ToString("0.##", CultureInfo.InvariantCulture) + drawn[(at + figure.Length)..];

                    Assert.True(Misstated(wrong, kept).Length > 0, $"{named}: {figure.Value} put wrong is not found in \"{WebUtility.HtmlDecode(cell.Groups["said"].Value)}\"");
                }
            }
        }
    }

    // A difference no words are written for is said so, which the check finds, and never told as a test of nothing: two learned scores
    // that differ in their weights alone, and two readings of the market's health.
    [Fact]
    public void ASettingWithNoWordsIsNeverToldAsATestOfNothing()
    {
        var score = RuleHooks.ScorePrefix + LedgerReadings.All[0].Column;

        foreach (var (rule, test) in new[]
        {
            (But(LargeBounce, (score, 1)), But(LargeBounce, (score, 2))),
            (But(LargeBounce, (RuleHooks.ExposureParameter, 0.4)), But(LargeBounce, (RuleHooks.ExposureParameter, 0.5))),
        })
        {
            CandidateRow[] register = [Row(1, "the live rule", "swing-filter", rule, On(12, 1)), Row(2, "test 1", "swing-filter", test, On(12, 1))];
            var page = RunningPageOf(register, SetupFamilies.Pullback, Universes.Large);

            Assert.Equal(TestWords.NoWords, RunningRow(page, "test-1")[0]);
            Assert.Contains("it draws a setting no words are written for", Miscounted(page, HeldOf(register)));
        }

        CandidateRow[] same = [Row(1, "the live rule", "swing-filter", LargeBounce, On(12, 1)), Row(2, "test 1", "swing-filter", LargeBounce, On(12, 1))];

        Assert.Equal([TestWords.SameAsItsRule.Name, TestWords.SameAsItsRule.Rule, TestWords.SameAsItsRule.Test, TestWords.Nothing], RunningRow(RunningPageOf(same, SetupFamilies.Pullback, Universes.Large), "test-1")[..4]);
    }

    // Tests of one name are told apart by what one does that none of the others does, said whole; one that does nothing more than the
    // others keeps the plain name, and where two or more do, each is told by its place. A name no other has is left as it is.
    [Fact]
    public void TestsOfOneNameAreToldApartByWhatEachDoesAlone()
    {
        static TestLine Named(string name, string test, string? whole = null) => new(name, "The rule", test, TestWords.Fewer, 1) { Whole = whole };

        static string[] Names(params TestLine?[] lines) => [.. TestWords.ToldApart(lines).Select(line => line?.Name ?? "none")];

        var high = Named("Needs a one-year high", "Highest in a year", "Highest close in a year");

        Assert.Equal(
            ["Needs a one-year high", "Needs a one-year high: volume at least 2 times usual", "none", "Holds more stocks"],
            Names(high, Named("Needs a one-year high", "Highest close in a year. Volume at least 2 times usual"), null, Named("Holds more stocks", "Up to 20")));
        Assert.Equal(["Needs a one-year high: number 1", "Holds more stocks", "Needs a one-year high: number 2"], Names(high, Named("Holds more stocks", "Up to 20"), high));
        Assert.Equal(["Waits for a dip: waits up to 10 days", "Waits for a dip: waits up to 20 days"], Names(Named("Waits for a dip", "10", "Waits up to 10 days"), Named("Waits for a dip", "20", "Waits up to 20 days")));
        Assert.Equal(["Needs a one-year high"], Names(high));
    }

    // Each total and each choice of the page put wrong is named with what the store holds.
    [Fact]
    public void ATotalOrAChoiceOfThePageThatIsNotTheStoresIsNamed()
    {
        var held = HeldOf(RunningRegister(), OneWaits);
        var page = RunningPageOf(RunningRegister(), SetupFamilies.Pullback, Universes.Large, OneWaits);

        string[] Put(string from, string to)
        {
            Assert.Contains(from, page, StringComparison.Ordinal);

            return Miscounted(page.Replace(from, to, StringComparison.Ordinal), held);
        }

        Assert.Contains("it counts 5 tests, and the store holds 4", Put("data-running-tests=\"4\"", "data-running-tests=\"5\""));
        Assert.Contains("it counts 11 on paper, and the store holds 10", Put("data-running-paper=\"10\"", "data-running-paper=\"11\""));
        Assert.Contains("it counts 0 waiting, and the store holds 1", Put("data-running-waiting=\"1\"", "data-running-waiting=\"0\""));
        Assert.Equal(["its words say 5 tests, and it counts 4"], Put(" 4 tests and 1 waiting", " 5 tests and 1 waiting"));
        Assert.Equal(["it says no total of what runs on paper"], Put(" on paper:</b>", " running:</b>"));
        Assert.Equal(["it shows the S&P 500, and the menu above it the S&P 600"], Put("data-page-index=\"500\"", "data-page-index=\"600\""));
        Assert.Equal(["its list of strategies says 2 tests beside Bounce in an uptrend, and the store holds 3"], Put("<span>3 tests</span></a>", "<span>2 tests</span></a>"));
        Assert.Equal(["its box for the S&P 500 says 1 tests of Bounce in an uptrend, and the store holds 2"], Put("Has not traded yet</span><span class=\"er-itv\">2 tests", "Has not traded yet</span><span class=\"er-itv\">1 tests"));
        Assert.Contains("its list of strategies leaves out Quality at a fair price, which runs", Put("data-running-pick=\"quality\"", "data-running-pick=\"drift\""));
        Assert.Contains("its list of strategies names Strong earnings, which does not run", Put("data-running-pick=\"quality\"", "data-running-pick=\"drift\""));
        Assert.Contains("it draws Bounce in an uptrend's a-stronger-bounce 0 times, and the store holds it 1 time", Put("data-running-test=\"a-stronger-bounce\"", "data-running-test=\"another-bounce\""));

        // The box marked as shown is another index's.
        var marked = Regex.Replace(page, "(?<box><a class=\"er-it\" data-running-index=\"GSPC\"[^>]*?) aria-current=\"true\"", "${box}");

        Assert.Equal(["its boxes mark the S&P 500 as not shown, and it shows the S&P 500"], Miscounted(marked, held));

        // A thing said of a rule that no setting is read for, and one that says the rule leaves out what it asks for.
        Assert.Equal(
            ["it says Bounce in an uptrend on the S&P 500 does this: \"Buys what the operator likes\", and the check reads no setting for it"],
            Misstated(page.Replace("Stronger than half of the index", "Buys what the operator likes", StringComparison.Ordinal), held));
        Assert.Equal(
            ["it says Bounce in an uptrend on the S&P 500 checks nothing where its test asks \"Room to rise at least 1.5 times the risk\", and the settings it runs with ask it"],
            Misstated(page.Replace("Stronger than half of the index", "Doesn't check this", StringComparison.Ordinal).Replace("Stronger than three quarters of it over the past year", "Room to rise at least 1.5 times the risk", StringComparison.Ordinal), held));
    }

    // What a test made against its rule: over the days both ran, each from what it was worth as the later of the two began.
    [Fact]
    public void ATestIsMeasuredAgainstItsRuleOverTheDaysBothRan()
    {
        static PaperWalk Worth(params (int Day, decimal Value)[] values) => new([.. values.Select(one => (new DateOnly(2026, 12, one.Day), one.Value))], [], 0, 0, 0, null, null, null, null, null, []);

        var rule = Worth((1, 100_100m), (2, 100_400m), (3, 100_700m));

        // Both from the 1st: 900 made against 700.
        Assert.Equal(200m, EverythingRunning.Against(Worth((1, 100_000m), (2, 100_500m), (3, 100_900m)), rule, 100_000m));

        // The test from the 3rd: it made 50, and the rule 300 since the close of the 2nd.
        Assert.Equal(-250m, EverythingRunning.Against(Worth((3, 100_050m)), rule, 100_000m));

        // The rule began again on the 3rd: it made 700 since, and the test 400 since the close of the 2nd.
        Assert.Equal(-300m, EverythingRunning.Against(Worth((1, 100_000m), (2, 100_500m), (3, 100_900m)), Worth((3, 100_700m)), 100_000m));
        Assert.Null(EverythingRunning.Against(null, rule, 100_000m));
        Assert.Null(EverythingRunning.Against(rule, Worth(), 100_000m));

        // The rule bought on the 2nd: a test from the 3rd began with it already holding, one from the 2nd or the 1st did not, and none
        // did beside a rule that only passed the stock over.
        PaperWalk Bought(string? passedOver) => rule with { Trades = [new PaperTaken(new PaperTrade("AAA", new DateOnly(2026, 12, 2), 10m, 9m, null, null, null, 1), passedOver is null ? 10 : 0, passedOver)] };

        Assert.True(EverythingRunning.BeganAfter(Worth((3, 100_050m)), Bought(null)));
        Assert.False(EverythingRunning.BeganAfter(Worth((2, 100_050m), (3, 100_060m)), Bought(null)));
        Assert.False(EverythingRunning.BeganAfter(Worth((1, 100_000m), (3, 100_060m)), Bought(null)));
        Assert.False(EverythingRunning.BeganAfter(Worth((3, 100_050m)), Bought("no cash")));
        Assert.False(EverythingRunning.BeganAfter(Worth((3, 100_050m)), null));
    }

    // A test's day is its account's, whatever day it was entered, and the day it was entered only until an account is read for it.
    [Fact]
    public void ATestTakesItsDayFromItsAccount()
    {
        static PaperWalk Worth(IReadOnlyList<PaperTaken> trades, params int[] days) => new([.. days.Select(day => (new DateOnly(2026, 12, day), 100_000m))], trades, trades.Count, 0, 0, null, null, null, null, null, []);

        PaperAccountView View(string key, string standing, int since, PaperWalk? walk) => new(key, SetupFamilies.Pullback, standing, key, key, Core.Loop.RuleVerdict.NotTested, null, "risks", [], walk, 0, 0, null, new DateOnly(2026, 12, since));

        var bought = new PaperTaken(new PaperTrade("AAA", new DateOnly(2026, 12, 2), 10m, 9m, null, null, null, 1), 10, null);
        var worked = new PaperWorked(
            null!,
            [],
            [View("live", PaperAccountView.Live, 1, Worth([bought], 1, 2, 3)), View("later", PaperAccountView.Variant, 3, Worth([], 3)), View("unwalked", PaperAccountView.Variant, 4, null)],
            new Dictionary<(string, DateOnly), decimal> { [("AAA", new DateOnly(2026, 12, 3))] = 10m },
            new Dictionary<DateOnly, decimal>(),
            [new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3)],
            new Dictionary<string, PaperStockRow>());
        var entered = new DateOnly(2026, 11, 2);
        var rule = new RuleWithTests("GSPC", "Version 3", new DateOnly(2026, 12, 1), [new("later", PickerTests.SkipsHeld, entered), new("unwalked", PickerTests.SkipsHeld, entered), new("no account", PickerTests.SkipsHeld, entered)])
            .WithAccounts(SetupFamilies.Pullback, worked, AccountSettings.Example);

        Assert.Equal(
            [(new DateOnly(2026, 12, 3), true, true), (new DateOnly(2026, 12, 4), false, false), (entered, false, false)],
            rule.Tests.Select(test => (test.Since!.Value, test.AfterItsRule, test.Account is not null)));
    }

    // The sweep holds a test's day to its own page once both are drawn, whichever it drew first: a test of Breakout said to have begun
    // on the day it was entered is found, and one said as its own page says it is not.
    [Fact]
    public async Task TheSweepHoldsATestsDayToItsOwnPageOnceEveryPageIsDrawn()
    {
        static string Row(string key, string since) => $"<tr data-running-test=\"{key}\" data-changes=\"1\"><td class=\"nm\"><a href=\"#/home\">Test {key}</a></td><td class=\"nw\" data-l=\"Since\">{since}</td></tr>";
        static string Own(string key) => $"<tr class=\"vrow\" data-account=\"{key}\"><td><a class=\"vbtn\" href=\"#/home\"><b>Test {key}</b></a><span class=\"row-note\">since 28 Dec 2026</span></td></tr>";

        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            SinglePageApp.RunningScreen + "?universe=400" => $"<section class=\"everything-running\" data-index=\"MID\" data-running-of=\"{BreakoutRule.Name}\" data-running-paper=\"0\" data-running-accounts=\"0\" data-running-shared=\"0\" data-running-tests=\"0\" data-running-waiting=\"0\"><table>{Row("one", "2 Nov")}{Row("two", "28 Dec")}</table></section>",
            "/screens/paper/rule/breakout?universe=400" => body + "<table>" + Own("one") + Own("two") + "</table>",
            _ => body,
        })));

        Assert.Equal(
            ["it says Breakout's test \"Test one\" began on 2 Nov, and that test's own page says 28 Dec 2026"],
            sweep.Findings.Where(finding => finding.Words.Contains(" began on ", StringComparison.Ordinal)).Select(finding => finding.Words));
    }

    // Beneath a strategy's tests, why a gap may not be the change's own doing: said of most where more than half began after their rule
    // had bought, by their number where fewer did, and not at all where every one began with it.
    [Theory]
    [InlineData(0, "")]
    [InlineData(1, " One of these tests began after its rule, which already held trades, so part of its gap can come from the start date and not from the change.")]
    [InlineData(2, " 2 of these 4 tests began after their rule, which already held trades, so part of their gap can come from the start date and not from the change.")]
    [InlineData(3, " Most tests began after their rule, which already held trades, so part of the gap can come from the start date and not from the change.")]
    [InlineData(4, " Most tests began after their rule, which already held trades, so part of the gap can come from the start date and not from the change.")]
    public void TheTableSaysWhereAGapCanComeFromTheStartDate(int after, string said)
    {
        var began = new DateOnly(2026, 12, 1);
        var rule = new RuleWithTests("GSPC", "Version 1", began, [.. Enumerable.Range(1, 4).Select(at => new RunningTest("test-" + at, PickerTests.SkipsHeld, began) { AfterItsRule = at <= after })]);
        var page = SinglePageApp.RunningRegion(new EverythingRunningView(began, SetupFamilies.Pullback, [new RunningStrategy(SetupFamilies.Pullback, [rule])], [], []), Universes.Large, 100_000m);

        Assert.Equal("Against the rule counts only the days both have run." + said, WebUtility.HtmlDecode(Regex.Match(page, "<p class=\"er-note\">(?<said>[^<]*)</p>").Groups["said"].Value));
    }

    // The AI stock picker's Statistics only, as its own trades page and the page of everything running date it, over the picker's store;
    // and the sweep finds a day said otherwise.
    [Fact]
    public async Task APickersTestIsDatedAlikeOnItsOwnTradesPage()
    {
        using var store = PickerTabsStore();

        foreach (var (night, at) in TabNights.Select((night, at) => (night, at)).Skip(3))
        {
            var on = night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

            store.Execute($"INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES ('{on}', 'GSPC', 1, '{TabTicker(at, 1)}', 2.0, '100', 2.0, 'fit', 'partner-account', '{on}T23:20:00Z');");
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var running = await client.GetStringAsync("/screens/paper/running?universe=500&of=picker");
        var own = await client.GetStringAsync("/screens/judge-trades?universe=500&account=partner");
        var started = Regex.Match(own, "<dt>Started with<small>on (?<on>[^<]*)</small>").Groups["on"].Value;
        var cell = $"data-l=\"Since\">{started}</td>";
        var drawn = new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal) { ["its own"] = new("its own", "S&P 500", string.Empty, 200, own, TimeSpan.Zero, true) };

        Assert.Equal(TabNights[3].ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture), started);
        Assert.Contains($"data-running-test=\"{SinglePageApp.PartnerKey}\"", running, StringComparison.Ordinal);
        Assert.Contains(cell, running, StringComparison.Ordinal);
        Assert.Contains("This test began after its rule, which already held trades", running, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.RunningDates(running, drawn));
        Assert.Empty(SiteSweep.RunningDates(running.Replace(cell, "data-l=\"Since\">1 Jan</td>", StringComparison.Ordinal), new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal)
        {
            ["another index's"] = drawn["its own"] with { Index = "S&P 400" },
            ["one that failed"] = drawn["its own"] with { Status = 500 },
            ["another page"] = drawn["its own"] with { Html = own.Replace("<section class=\"judge-trades\"", "<section class=\"other\"", StringComparison.Ordinal) },
        }));
        Assert.Equal(
            $"it says the AI stock picker's test \"{PickerTests.Statistics.Name}\" began on 1 Jan, and that test's own page says {started}",
            Assert.Single(SiteSweep.RunningDates(running.Replace(cell, "data-l=\"Since\">1 Jan</td>", StringComparison.Ordinal), drawn)));
    }

    // The AI stock picker's tests are told beside the version it runs: beside the first as each was made, and once one of them runs in its
    // place, what the picker does is what that one does. The sweep holds each to what the running version was made from.
    [Fact]
    public void ThePickersTestsAreToldBesideTheVersionItRuns()
    {
        Assert.Equal("Can pick a stock it already holds", PickerTests.SkipsHeld.Beside(null).Rule);
        Assert.Equal("Can pick a stock it already holds", PickerTests.SkipsHeld.Beside(PickerTests.PastCases).Rule);
        Assert.Equal("Leaves out the stocks it holds", PickerTests.SkipsHeld.Beside(PickerTests.SkipsHeld).Rule);
        Assert.Equal("Reads the facts about each stock and how similar past cases ended", PickerTests.Lessons.Beside(PickerTests.PastCases).Rule);
        Assert.Equal("Reads the facts about each stock, how similar past cases ended and its own lessons", PickerTests.PastCases.Beside(PickerTests.Lessons).Rule);
        Assert.Equal("A rule it wrote marks the stocks worth buying", PickerTests.OwnRule.Beside(PickerTests.OwnRule).Rule);
        Assert.Equal(PickerTests.Statistics, PickerTests.Statistics.Beside(PickerTests.PastCases));

        // Each version is told by what it was made from, and one that trades a rule of its own by that whatever it was made from.
        Assert.Equal(
            [PickerTests.PastCases, PickerTests.SkipsHeld, PickerTests.Lessons, PickerTests.OwnRule, PickerTests.OwnRule],
            new[] { (PickerVersions.FromPastCases, false), (PickerVersions.FromHeldDropped, false), (PickerVersions.FromLessons, false), (PickerVersions.FromRule, true), (PickerVersions.FromLessons, true) }
                .Select(one => PickerTests.Of(one.Item1, one.Item2)));

        PickerVersionStored Made(int number, string from) => new("GSPC", number, null, null, new DateOnly(2026, 12, 1), []) { MadeFrom = from };

        PickerVersionsRead Read(params PickerVersionStanding[] events) => new(
            [Made(1, PickerVersions.FromPastCases), Made(2, PickerVersions.FromHeldDropped), Made(3, PickerVersions.FromPastCases)],
            [new("GSPC", 1, "paper", new DateOnly(2026, 12, 1), 1), new("GSPC", 2, "paper", new DateOnly(2026, 12, 1), 2), new("GSPC", 3, "paper", new DateOnly(2026, 12, 1), 3), .. events],
            new Dictionary<string, int>(StringComparer.Ordinal),
            new DateOnly(2026, 12, 30));

        string PageOf(TestLine? running, params (string Key, TestLine Line)[] tests)
        {
            var rule = new RuleWithTests("GSPC", "Version 1", new DateOnly(2026, 11, 20), [.. tests.Select(test => new RunningTest(test.Key, test.Line.Beside(running), new DateOnly(2026, 12, 1)))]);

            return SinglePageApp.RunningRegion(new EverythingRunningView(new DateOnly(2026, 12, 30), EverythingRunning.Picker, [new RunningStrategy(EverythingRunning.Picker, [rule])], [], []), Universes.Large, 100_000m);
        }

        var first = RunningHeld.Of([], RunsAt, Read(new PickerVersionStanding("GSPC", 3, "stopped", new DateOnly(2026, 12, 10), 4)), ["GSPC"], ["GSPC"], []);
        var page = PageOf(null, (SinglePageApp.PartnerKey, PickerTests.Statistics), (SinglePageApp.PaperKey(2), PickerTests.SkipsHeld), (SinglePageApp.PaperKey(1), PickerTests.PastCases));

        // The stopped version is none of its tests.
        Assert.Equal([SinglePageApp.PartnerKey, SinglePageApp.PaperKey(1), SinglePageApp.PaperKey(2)], Assert.Single(first.Pickers).Tests);
        Assert.Empty(Misstated(page, first));
        Assert.DoesNotContain(Miscounted(page, first), words => words.Contains("it draws the AI stock picker's", StringComparison.Ordinal));

        // The version skipping what it holds runs in its place: the page drawn before says what the picker no longer does.
        var second = RunningHeld.Of([], RunsAt, Read(new PickerVersionStanding("GSPC", 2, "running", new DateOnly(2026, 12, 20), 4)), ["GSPC"], [], []);

        Assert.Equal((PickerVersions.FromHeldDropped, 2), (Assert.Single(second.Pickers).RunsFrom, Assert.Single(second.Pickers).Tests.Count));
        Assert.Equal(["it says the AI stock picker on the S&P 500 does this: \"Can pick a stock it already holds\", and the version running is the one made from: held dropped"], Misstated(page, second));
        Assert.Empty(Misstated(PageOf(PickerTests.SkipsHeld, (SinglePageApp.PaperKey(1), PickerTests.PastCases), (SinglePageApp.PaperKey(3), PickerTests.SkipsHeld)), second));
    }

    // A test's own words are left as they are by the site's table of strategy names, which turns a stored word into the name a page draws.
    [Theory]
    [InlineData("Waits for a dip")]
    [InlineData("Waits up to 20 days for a further dip of 1.1 normal days' moves")]
    [InlineData("Smaller dips only")]
    public void ATestNamedForADipIsNotReadAsTheStrategyOfThatName(string words) => Assert.Equal(words, StrategyNames.Read(words));

    // A phone draws each cell of the page's tables beneath its own label, so each cell but a row's name carries one.
    [Fact]
    public void EachCellOfARowCarriesTheLabelAPhoneDrawsItUnder()
    {
        foreach (var (picked, labels) in new[]
        {
            (SetupFamilies.Pullback, new[] { "The rule", "This test", "Effect", "Since", "Made", "Against the rule" }),
            (EverythingRunningView.TheWaiting, ["The rule", "This test", "Followed since"]),
            (EverythingRunningView.TheShared, ["Opens", "Made", "Its fund", "Trades"]),
        })
        {
            var page = RunningPageOf(RunningRegister(), picked, Universes.Large, OneWaits);
            var rows = Regex.Matches(page, "<tr data-running-.*?</tr>", RegexOptions.Singleline);

            Assert.NotEmpty(rows);
            Assert.All(rows, row => Assert.Equal(labels, Regex.Matches(row.Value, "<td[^>]*\\bdata-l=\"(?<label>[^\"]*)\"").Select(cell => cell.Groups["label"].Value)));
        }
    }
}
