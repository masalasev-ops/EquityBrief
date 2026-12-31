using System.Text.RegularExpressions;
using EquityBrief.Core.Components;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From 24.32, the AI stock picker's own rules for each index, on the operator's order of 2026-11-21 and their amendment of
// 2026-11-22: each worked by hand or over a constructed store with recorded answers.
// see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
public partial class FixtureExpectations
{
    internal static readonly string[] PickerRuleClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The picker's own rules"),
        CheckReach.Key(Scope.FailureTable, "A rule the picker gives refused"),
    ];

    internal static string[] PickerRuleRows => [.. ComponentAccess.PickerRuleDeskRows, .. SchemaColumns.PickerRuleStoreRows, .. PickerRuleClaims];

    static readonly string Hold = JudgeMenu.Holds[1].Words;

    static PickerRule Rule(string index, string reading, int from, int to, string ranking, bool highest, string? hold = null, string? shape = null) =>
        new(index, [new IdeaCondition(reading, from, to)], ranking, highest, hold ?? Hold, shape ?? JudgeMenu.Whole);

    // A rule's line read and refused by hand: two spellings read as one line; a hold off the menu, a second band on one reading,
    // a fourth condition and a missing ranking each refused with the part it could not read.
    [Fact]
    public void APickersRuleIsParsedRefusedOutsideItsGrammarAndReadAsOneLineForTwoSpellings()
    {
        var line = $"event every(500) · if strength above tenth 7 · if rsi below tenth 4 · rank by strength highest · hold {Hold} · take profit {JudgeMenu.Whole}";
        var (rule, refused) = PickerRules.Parse(line);

        Assert.Null(refused);
        Assert.Equal("GSPC", rule!.Index);
        Assert.Equal($"event every(500) · if rsi below tenth 4 · if strength above tenth 7 · rank by strength highest · hold {Hold} · take profit {JudgeMenu.Whole}", rule.Canonical);
        Assert.Equal(rule.Canonical, PickerRules.Parse($"take profit {JudgeMenu.Whole};  HOLD {Hold}; rank by strength highest; if rsi below tenth 4; if strength above tenth 7; event every(500)").Rule!.Canonical);
        Assert.StartsWith("Every member of the S&P 500 each night, only where rsi in its lowest 3 tenths and strength in its highest 3 tenths, ranked by strength highest first", rule.Words, StringComparison.Ordinal);

        Assert.Contains("the hold is one of", PickerRules.Parse(line.Replace(Hold, "6 weeks", StringComparison.Ordinal)).Refused, StringComparison.Ordinal);
        Assert.Contains("two conditions read rsi", PickerRules.Parse(line + " · if rsi above tenth 8").Refused, StringComparison.Ordinal);
        Assert.Contains("4 conditions", PickerRules.Parse(line + " · if beta above tenth 2 · if breadth above tenth 2").Refused, StringComparison.Ordinal);
        Assert.Equal("the line names no ranking", PickerRules.Parse(line.Replace(" · rank by strength highest", string.Empty, StringComparison.Ordinal)).Refused);
        Assert.Contains("the event is every member", PickerRules.Parse(line.Replace("every(500)", "pullback(500)", StringComparison.Ordinal)).Refused, StringComparison.Ordinal);
    }

    // A night's picks by hand: the best quarter of those qualified, rounded up and at most 5, by the rule's ranking, a stock
    // without the ranking's reading last and ties by ticker.
    [Fact]
    public void ARulesTestPicksTheBestQuarterRoundedUpAtMostFiveByItsRanking()
    {
        Assert.Equal([0, 1, 1, 2, 3, 5, 5], new[] { 0, 1, 4, 5, 9, 17, 40 }.Select(PickerRules.Picks));

        var night = new DateOnly(2010, 3, 4);
        double[] cuts = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        var cutsOf = new Dictionary<string, double[]>(StringComparer.Ordinal) { ["rsi"] = cuts };

        // Twelve members; nine hold rsi in its lowest three tenths (3 or under), so the best quarter of nine, three, ranked by
        // strength highest: N8 at 0.9, then N5 and N7 tied at 0.7 by ticker; N9 holds no strength and stands last.
        var members = Enumerable.Range(1, 12).Select(at => new IdeaSetup(
            $"N{at}", night,
            at == 9 ? new Dictionary<string, double> { ["rsi"] = 1 } : new Dictionary<string, double> { ["rsi"] = at <= 9 ? 1 : 9, ["strength"] = at switch { 8 => 0.9, 5 or 7 => 0.7, _ => 0.1 * at / 2 } })).ToArray();
        var rule = new PickerRule("GSPC", [new IdeaCondition("rsi", 1, 3)], "strength", true, Hold, JudgeMenu.Whole);

        Assert.Equal(["N8", "N5", "N7"], PickerRules.Selected(rule, members, cutsOf).Select(one => one.Ticker));

        // Lowest first: N1 at 0.05, N2 at 0.1 and N3 at 0.15.
        Assert.Equal(["N1", "N2", "N3"], PickerRules.Selected(rule with { Highest = false }, members, cutsOf).Select(one => one.Ticker));
    }

    // A copy of a rule running on paper, a variant of it with one setting changed and a line the notebook holds are each refused
    // with why; one two settings apart is not; and a rule past the cap of 3 an index in one run is refused.
    [Fact]
    public void ACopyOfARunningRuleAVariantWithOneSettingChangedANotebookLineAndARulePastTheCapAreRefused()
    {
        var running = Rule("GSPC", "rsi", 1, 3, "strength", true);
        var noted = new HashSet<string>(StringComparer.Ordinal) { Rule("GSPC", "beta", 8, 10, "rsi", false).Canonical };

        Assert.StartsWith("a copy of a rule running on paper", PickerRules.Refusal(running, [running], noted), StringComparison.Ordinal);
        Assert.StartsWith("a variant of a rule running on paper with one setting changed", PickerRules.Refusal(running with { Hold = JudgeMenu.Holds[2].Words }, [running], noted), StringComparison.Ordinal);
        Assert.StartsWith("a variant of a rule running on paper with one setting changed", PickerRules.Refusal(Rule("GSPC", "rsi", 1, 4, "strength", true), [running], noted), StringComparison.Ordinal);
        Assert.Null(PickerRules.Refusal(Rule("GSPC", "rsi", 1, 4, "strength", false), [running], noted));
        Assert.Equal("the notebook holds this line already", PickerRules.Refusal(Rule("GSPC", "beta", 8, 10, "rsi", false), [running], noted));
        Assert.Null(PickerRules.Refusal(running with { Index = "MID" }, [running], new HashSet<string>(StringComparer.Ordinal)));

        PickerRuleDesk.Asked Answered(int ask, PickerRule rule) => new("SML", "p", ask, PickerRuleDesk.Answered, null, "{}", 1, new PickerAnswer(rule, "A sentence naming rsi.", null));

        var four = Enumerable.Range(1, 4).Select(at => Answered(at, Rule("SML", "rsi", at, 10, "beta", true))).ToArray();
        var placed = PickerRuleDesk.Place(four, new Dictionary<string, IReadOnlyList<PickerRule>>(), new HashSet<string>(StringComparer.Ordinal));

        Assert.Equal([PickerRuleDesk.Tested, PickerRuleDesk.Tested, PickerRuleDesk.Tested, PickerRuleDesk.Refused], placed.Select(one => one.Outcome));
        Assert.Equal(PickerRuleDesk.PastTheCap, placed[3].Why);
    }

    // A pass by hand on both sides of the fund, random picks, the 50 closed trades and the bar: the one tester's pass stands only
    // where all three hold, and a near miss is told failed.
    [Fact]
    public void APassIsWorkedByHandOnBothSidesOfTheFundRandomPicksTheFiftyTradesAndTheBar()
    {
        var passed = new IdeaVerdict(0.0001, IdeaTester.Bar, IdeaTester.Passed, "Cleared the bar.");
        var nearMiss = new IdeaVerdict(0.01, IdeaTester.Bar, IdeaTester.NearMiss, "Reached 1 in 100.");
        var failed = new IdeaVerdict(0.5, IdeaTester.Bar, IdeaTester.Failed, "Passed the early years, above nothing from 2019.");
        var strong = new PickerRuleFigures(400, 0.12, 50, 0.08, 0.05);

        Assert.Equal(IdeaTester.Passed, PickerRuleVerdict.Of(strong, passed).Verdict);
        Assert.Equal("49 closed trades from 2019, under the 50 a pass needs.", PickerRuleVerdict.Of(strong with { LateTrades = 49 }, passed).Why);
        Assert.Equal(IdeaTester.Failed, PickerRuleVerdict.Of(strong with { LateTrades = 49 }, passed).Verdict);
        Assert.Equal("Did not beat random picks from the index from 2019.", PickerRuleVerdict.Of(strong with { LateEdge = 0 }, passed).Why);
        Assert.Equal("Did not beat the index's fund from 2019.", PickerRuleVerdict.Of(strong with { LateFundEdge = -0.01 }, passed).Why);
        Assert.Equal("Did not beat the index's fund from 2019.", PickerRuleVerdict.Of(strong with { LateFundEdge = null }, passed).Why);
        Assert.Equal(IdeaTester.Failed, PickerRuleVerdict.Of(strong, nearMiss).Verdict);
        Assert.Equal(IdeaTester.Failed, PickerRuleVerdict.Of(strong, failed).Verdict);

        // The later years reach the picker as one word: passed, or failed for a near miss and a failure alike.
        Assert.Equal([IdeaTester.Passed, IdeaTester.Failed, IdeaTester.Failed], new[] { IdeaTester.Passed, IdeaTester.NearMiss, IdeaTester.Failed }.Select(PickerRules.Told));
    }

    // A summary by hand over constructed rows of the early years, and the prompt it makes holding no name, ticker, date or figure
    // of the later years, a rule tested before shown its early figure and the later years as one word.
    [Fact]
    public void ASummaryIsWorkedByHandAndThePromptHoldsNoNameTickerDateOrLaterFigure()
    {
        // Twenty rows, rsi 1 to 20 and beta 20 to 1: the tenths' cut points fall at 2, 4, ..., 18, so each tenth holds two rows;
        // each row's month after is its rsi over a thousand, so rsi's first tenth's mean is 0.0015 and its tenth's 0.0195; a row
        // with no month after is counted in no cell.
        var rows = Enumerable.Range(1, 20).Select(at => new SummaryRow(new Dictionary<string, double> { ["rsi"] = at, ["beta"] = 21 - at }, at / 1000.0))
            .Append(new SummaryRow(new Dictionary<string, double>(), null)).ToArray();
        var summaries = PickerSummaries.Of(rows, ["rsi", "beta"]);
        var rsi = summaries.Single(one => one.Reading == "rsi" && one.Second is null);

        Assert.Equal(Enumerable.Repeat(2, 10), rsi.Cells.Select(cell => cell.Cases));
        Assert.Equal(0.0015, rsi.Cells[0].Mean!.Value, 9);
        Assert.Equal(0.0195, rsi.Cells[9].Mean!.Value, 9);

        // The two readings stand equally far apart, so beta, first by name, leads their pair: its lowest tenth, beta 1 and 2,
        // holds rsi 20 and 19, its highest tenth.
        var pair = summaries.Single(one => one.Second is not null);

        Assert.Equal(("beta", "rsi"), (pair.Reading, pair.Second));
        Assert.Equal(2, pair.Cells.Single(cell => cell.Tenth == 1 && cell.SecondTenth == 10).Cases);
        Assert.Equal(0, pair.Cells.Single(cell => cell.Tenth == 1 && cell.SecondTenth == 1).Cases);
        Assert.StartsWith("rsi by tenth, the mean return over the month after: 1: +0.15% over 2; 2: +0.35% over 2;", PickerSummaries.Words(rsi), StringComparison.Ordinal);

        var input = new PickerRuleInput("MID", summaries, ["rsi ranked 1 of the readings that mattered most"], [new PickerNoted(Rule("MID", "rsi", 1, 3, "beta", true).Canonical, 0.0712, PickerRules.Told(IdeaTester.NearMiss))]);
        var prompt = PickerRulePrompt.For(input, [Rule("MID", "beta", 8, 10, "rsi", false).Canonical]);

        Assert.StartsWith("Index: the S&P 400. A rule buys the best quarter of the stocks it keeps each night, at most 5.", prompt, StringComparison.Ordinal);
        Assert.Contains("| the early years, per $1 risked against random picks: +0.07 | the later years: failed", prompt, StringComparison.Ordinal);
        Assert.Contains("Rules you have already given this week, which you must not give again:\n- event every(400)", prompt, StringComparison.Ordinal);
        Assert.Empty(Regex.Matches(prompt, @"(?<![0-9])(19|20)[0-9]{2}(?![0-9])"));
        Assert.All(new[] { "GSPC", "MID", "SML" }.Select(index => PickerRulePrompt.For(PickerRuleDesk.Constructed(index))), one => Assert.Empty(Regex.Matches(one, @"(?<![0-9])(19|20)[0-9]{2}(?![0-9])")));
    }

    // The partner's check reaches the picker by hand: its verdict and shuffle count stated on every index; where it was not told
    // apart from luck its findings each handed over labelled as not shown to beat luck; a fit written before its check said so;
    // and over a store the check read off the newest fit alone, none where the newest holds no check or no fit stands.
    // see: The picker's ask states the trained partner's verdict and shuffle count, and labels findings not shown to beat luck
    [Fact]
    public async Task ThePickersAskStatesThePartnersVerdictAndShuffleCountAndLabelsFindingsNotShownToBeatLuck()
    {
        var input = new PickerRuleInput("MID", [], ["rsi ranked 1 of the readings that mattered most", "beta fifth 5: +0.40% over the 2 weeks after, 900 cases"], []);
        var luck = PickerRulePrompt.For(input with { Check = new PartnerCheck(Partner.NotToldFromLuck, 1000, 187) });
        var found = PickerRulePrompt.For(input with { Check = new PartnerCheck(Partner.FoundSomething, 1000, 0) });
        var none = PickerRulePrompt.For(input);
        const string Said = "The trained model's check on the early years it never trained on: ";

        Assert.Contains(Said + "Not told apart from luck, 187 of 1000 shuffled scorings of the same years did as well.\n", luck, StringComparison.Ordinal);
        Assert.Contains("What the trained model found, not shown to beat luck:\n- rsi ranked 1 of the readings that mattered most (not shown to beat luck)\n- beta fifth 5: +0.40% over the 2 weeks after, 900 cases (not shown to beat luck)\n", luck, StringComparison.Ordinal);
        Assert.Contains(Said + "Found something, 0 of 1000 shuffled scorings of the same years did as well.\n", found, StringComparison.Ordinal);
        Assert.Contains("What the trained model found:\n- rsi ranked 1 of the readings that mattered most\n- beta fifth 5: +0.40% over the 2 weeks after, 900 cases\n", found, StringComparison.Ordinal);
        Assert.Contains(Said + "not checked against luck.\n", none, StringComparison.Ordinal);
        Assert.DoesNotContain(PickerRulePrompt.NotShownToBeatLuck, found, StringComparison.Ordinal);
        Assert.DoesNotContain(PickerRulePrompt.NotShownToBeatLuck, none, StringComparison.Ordinal);

        // The S&P 400's newest fit, +0.22% with 187 of 1,000 doing as well, is not told apart from luck, and the older fit no
        // shuffle beat is not read; the S&P 600's fit read over the month after holds no check; the S&P 500 holds no fit.
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        store.Execute("INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, ran_at, horizon, top_less_rest, shuffles, beaten) VALUES ('old', 'MID', 1, 1, '2026-11-20T00:00:00Z', 10, 0.003, 1000, 0), ('new', 'MID', 1, 1, '2026-11-29T00:00:00Z', 10, 0.0022, 1000, 187), ('month', 'SML', 1, 1, '2026-11-22T00:00:00Z', NULL, NULL, NULL, NULL);");

        var desk = new PickerRuleDesk(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => "{}"), settings), settings, clock, store.DatabaseFile, store.Root, NoWait);

        Assert.Equal(new PartnerCheck(Partner.NotToldFromLuck, 1000, 187), await desk.CheckAsync("MID"));
        Assert.Null(await desk.CheckAsync("SML"));
        Assert.Null(await desk.CheckAsync("GSPC"));
    }

    // The schema holds the free sentence last, the reading wanted before it, every field required and none added: a field
    // after the sentence is one the local model never reaches, running on in blank space to its budget.
    [Fact]
    public void ThePickersAnswerHoldsItsSentenceLastWithTheReadingItWantsBeforeIt()
    {
        var schema = PickerRulePrompt.Schema();
        string[] fields = [.. ((System.Text.Json.Nodes.JsonObject)schema["properties"]!).Select(property => property.Key)];

        Assert.Equal("reason", fields[^1]);
        Assert.Equal("wants", fields[^2]);
        Assert.Equal(fields, ((System.Text.Json.Nodes.JsonArray)schema["required"]!).Select(field => field!.GetValue<string>()));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
    }

    // An answer read by hand: one of none; one whose sentence holds a digit, names none of its readings, or whose choices write no
    // line refused with its cause; and one read into its rule on its own index with the reading it wants.
    [Fact]
    public void AnAnswerIsReadIntoItsRuleOnItsOwnIndexOrRefusedWithItsCause()
    {
        Assert.True(PickerRulePrompt.Read("""{"has_rule": false}""", "stop", "SML").None);
        Assert.Equal(PickerRulePrompt.HoldsDigit, PickerRulePrompt.Read(PickerAnswerJson("rsi", "Its lowest 3 tenths rsi bounce."), "stop", "SML").Cause);
        Assert.Equal(PickerRulePrompt.NamesNoReading, PickerRulePrompt.Read(PickerAnswerJson("rsi", "Cheap stocks bounce."), "stop", "SML").Cause);
        Assert.Equal(PickerRulePrompt.NotInGrammar, PickerRulePrompt.Read(PickerAnswerJson("no_such_reading", "A low rsi bounces."), "stop", "SML").Cause);

        var read = PickerRulePrompt.Read(PickerAnswerJson("rsi", "A low rsi with high strength bounces.", wants: "change of rsi over 5 sessions"), "stop", "SML").Answer!;

        Assert.Equal("SML", read.Rule.Index);
        Assert.Equal($"event every(600) · if rsi below tenth 4 · rank by strength highest · hold {Hold} · take profit {JudgeMenu.Whole}", read.Rule.Canonical);
        Assert.Equal("change of rsi over 5 sessions", read.Wants);
        Assert.Null(PickerRulePrompt.Read(PickerAnswerJson("rsi", "A low rsi bounces."), "stop", "SML").Answer!.Wants);
    }

    static string PickerAnswerJson(string reading, string reason, string wants = "none") =>
        $$"""{"has_rule": true, "condition_1_reading": "{{reading}}", "condition_1_band": "tenths 1 to 3", "condition_2_reading": "none", "condition_2_band": "tenths 1 to 3", "condition_3_reading": "none", "condition_3_band": "tenths 1 to 3", "ranking": "strength", "ranking_highest": true, "hold": "{{Hold}}", "take_profit": "{{JudgeMenu.Whole}}", "reason": "{{reason}}", "wants": "{{wants}}"}""";

    // The run over a constructed store with recorded answers: an index the partner has not fitted is not asked; the S&P 500 is
    // asked three times; a variant of the rule running on paper is refused with why, a line the notebook holds is held, and the
    // new rule alone goes to the one tester on its own index; every ask and rule is written, the tables taking inserts alone;
    // the desk asks the local model alone and no paid model.
    [Fact]
    public async Task ARunAsksEachFittedIndexThriceRefusesAVariantHoldsANotebookLineAndTestsTheRestOnItsOwnIndex()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        await new LocalRun(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), settings, clock, store.DatabaseFile, store.Root, NoWait).PinAsync(TextWriter.Null);

        var running = Rule("GSPC", "rsi", 1, 3, "strength", true, JudgeMenu.Holds[2].Words);
        var failedBefore = Rule("GSPC", "beta", 8, 10, "rsi", false);

        store.Execute($"INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2026-11-22T00:00:00Z', 'the picker', 'GSPC', 'every member', 'w', '{running.Canonical}', 'passed', 'y', '2026-11-20', 'r');");
        store.Execute($"INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2026-11-22T00:00:00Z', 'the picker', 'GSPC', 'every member', 'w', '{failedBefore.Canonical}', 'failed', 'y', '2026-11-20', 'r');");

        string Json(PickerRule rule, string reason) =>
            $$"""{"has_rule": true, "condition_1_reading": "{{rule.Conditions[0].Reading}}", "condition_1_band": "tenths {{rule.Conditions[0].From}} to {{rule.Conditions[0].To}}", "condition_2_reading": "none", "condition_2_band": "tenths 1 to 3", "condition_3_reading": "none", "condition_3_band": "tenths 1 to 3", "ranking": "{{rule.Ranking}}", "ranking_highest": {{(rule.Highest ? "true" : "false")}}, "hold": "{{rule.Hold}}", "take_profit": "{{rule.Shape}}", "reason": "{{reason}}", "wants": "none"}""";

        var fresh = Rule("GSPC", "strength", 8, 10, "rsi", false, JudgeMenu.Holds[0].Words, JudgeMenu.HalfThenGiveUp);
        var answers = new Queue<string>([Json(running with { Hold = Hold }, "A low rsi with strength."), Json(fresh, "High strength and a low rsi first."), Json(failedBefore, "A high beta with a low rsi.")]);
        var feed = new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the answers are the test's own")), settings), _ => Reply(answers.Dequeue()));
        var tested = new List<(string Index, IReadOnlyList<PickerRule> Rules)>();

        Task<IReadOnlyList<PickerRuleTested>> Tester(string index, IReadOnlyList<PickerRule> rules, CancellationToken _)
        {
            tested.Add((index, rules));

            return Task.FromResult<IReadOnlyList<PickerRuleTested>>([.. rules.Select(rule => new PickerRuleTested(rule, 77L, new IdeaVerdict(null, IdeaTester.Bar, IdeaTester.Failed, "w"), new PickerRuleFigures(0, null, 0, null, null), new Dictionary<string, double[]> { ["strength"] = [0.1, 0.4] }, new DateOnly(2026, 11, 27)) { Tested = [1.5, -1.0] })]);
        }

        // The S&P 500's partner fit: beta ranked 1st of the readings that mattered most, strength 2nd and rsi 5th, and a grid of
        // strength against rsi; an older fit ranking rsi 1st, which no rule reads against.
        store.Execute("INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, ran_at, horizon) VALUES ('older', 'GSPC', 1, 1, '2026-11-20T00:00:00Z', NULL), ('newest', 'GSPC', 1, 1, '2026-11-28T00:00:00Z', 10);");
        store.Execute("INSERT INTO partner_cell (run_id, index_code, kind, reading, fifth, cases) VALUES ('older', 'GSPC', 'importance', 'rsi', 1, 1);");

        foreach (var (reading, rank) in new[] { ("beta", 1), ("strength", 2), ("volume_ratio", 3), ("return_month", 4), ("rsi", 5) })
        {
            store.Execute($"INSERT INTO partner_cell (run_id, index_code, kind, reading, fifth, cases) VALUES ('newest', 'GSPC', 'importance', '{reading}', {rank}, 1);");
        }

        store.Execute("INSERT INTO partner_cell (run_id, index_code, kind, reading, fifth, second, second_fifth, cases) VALUES ('newest', 'GSPC', 'grid', 'strength', 1, 'rsi', 1, 1), ('newest', 'GSPC', 'grid', 'strength', 1, 'rsi', 2, 1);");

        var said = new StringWriter();

        await new PickerRuleDesk(feed, settings, clock, store.DatabaseFile, store.Root, NoWait, Tester, (index, _) => Task.FromResult(index == "GSPC" ? PickerRuleDesk.Constructed(index) : null)).RunAsync(said);

        // Each rule records the newest fit's findings its line reads: the first and second band rsi and rank by strength, so
        // strength 2nd, rsi 5th and their grid; the third bands beta and ranks by rsi, so beta 1st and rsi 5th and no grid.
        // see: Each of the picker's own rules records the partner findings its line reads, worked by code from the line
        Assert.Equal(
            ["1|ranked:strength:2;ranked:rsi:5;grid:strength:rsi", "2|ranked:strength:2;ranked:rsi:5;grid:strength:rsi", "3|ranked:beta:1;ranked:rsi:5"],
            Query(store, "SELECT ask || '|' || COALESCE(findings, 'none') FROM picker_rule ORDER BY ask;"));

        Assert.Contains("the trained partner has not fitted the S&P 400 yet, so it is not asked", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(3, feed.Requests);
        Assert.All(feed.Asked, request => Assert.Equal((PickerRulePrompt.Instruction, PickerRulePrompt.AnswerTokens), (request.Instruction, request.AnswerTokens)));
        Assert.Equal(["GSPC|3"], Query(store, "SELECT index_code || '|' || COUNT(*) FROM picker_rule_ask WHERE outcome = 'answered' GROUP BY index_code;"));
        Assert.Equal(
            [$"1|refused|a variant of a rule running on paper with one setting changed: {running.Canonical}|", $"2|tested||77", "3|held|the notebook holds this line already|"],
            Query(store, "SELECT ask || '|' || outcome || '|' || COALESCE(why, '') || '|' || COALESCE(notebook_id, '') FROM picker_rule ORDER BY ask;"));
        Assert.Equal(("GSPC", fresh.Canonical), (tested.Single().Index, tested.Single().Rules.Single().Canonical));

        // The one tested keeps the values its test measured by and what each of its trades made, which starting it later needs; the
        // refused one and the held one were tested by nothing here and keep neither.
        Assert.Equal(
            ["1|none|none", "2|{\"strength\":[0.1,0.4]}|[1.5,-1]", "3|none|none"],
            Query(store, "SELECT ask || '|' || COALESCE(cuts, 'none') || '|' || COALESCE(tested, 'none') FROM picker_rule ORDER BY ask;"));
        Assert.Contains("1 of 3 indices asked, 3 of 3 asks answered, 1 rule(s) tested, 0 passed, 1 refused, 1 the notebook held", Query(store, $"SELECT detail FROM run_log WHERE stage = '{PickerRuleDesk.Stage}';").Single(), StringComparison.Ordinal);

        foreach (var write in new[] { "UPDATE picker_rule SET outcome = 'tested';", "DELETE FROM picker_rule;", "UPDATE picker_rule_ask SET outcome = 'answered';", "DELETE FROM picker_rule_ask;" })
        {
            Assert.Throws<SqliteException>(() => store.Execute(write));
        }

        Assert.Equal([Feed.LocalModel], PickerRuleDesk.Access.Feeds);
        Assert.DoesNotContain(Feed.ResearchModel, IdeaTestRun.Access.Feeds);
    }

    // One of the picker's own rules starts on the operator's yes alone. Four are refused, each with why, and leave no version: one no
    // row holds, one that failed its test, one that passed before the values it needs were kept, and one that runs already. Without
    // the word the fifth says what it would start and starts nothing. With it, it makes the index's next version from the values its
    // own test left, following the newest version made from a rule and not the one made from lessons after it, stands on paper from
    // that day, and leaves the S&P 400 as it was.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    [Fact]
    public async Task OneOfThePickersOwnRulesStartsOnTheOperatorsYesAloneAndFourAreRefusedWithWhy()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2027, 1, 11, 19, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var line = Rule("GSPC", "strength", 8, 10, "rsi", false).Canonical;

        foreach (var (id, verdict) in new[] { (61, "failed"), (62, "passed"), (63, "passed"), (64, "passed") })
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO notebook (id, entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ({id}, '2027-01-10T00:00:00Z', '{PickerRules.Source}', 'GSPC', '{PickerRules.Family}', 'w', 'line {id}', '{verdict}', 'y', '2027-01-08', 'r');"));
        }

        void Written(int id, int notebook, string? cuts, string? tested) =>
            store.Execute(FormattableString.Invariant($"INSERT INTO picker_rule (id, run_id, index_code, ask, line, words, reason, outcome, notebook_id, written_at, cuts, tested) VALUES ({id}, 'r', 'GSPC', {id}, '{line}', 'w', 'y', 'tested', {notebook}, '2027-01-10T00:00:00Z', {(cuts is null ? "NULL" : $"'{cuts}'")}, {(tested is null ? "NULL" : $"'{tested}'")});"));

        Written(1, 61, "{}", "[1]");
        Written(2, 62, null, null);
        Written(3, 63, "{\"strength\":[0.1,0.4]}", "[1.5,-1]");
        Written(4, 64, "{}", "[2]");
        store.Execute(
            "INSERT INTO picker_version (id, index_code, made, rule_line, cuts, tested, made_from, notebook_id, made_on, run_id, written_at) VALUES "
            + $"(11, 'GSPC', 1, '{line}', '{{}}', '[2]', 'rule', 64, '2026-12-06', 'r', '2026-12-06T00:00:00Z'), (12, 'GSPC', 2, NULL, NULL, NULL, 'lessons', NULL, '2026-12-07', 'r', '2026-12-07T00:00:00Z');");

        var desk = new Worker.Judge.JudgeVersionDesk(clock, store.DatabaseFile);

        async Task<(int Code, string Said)> Start(long rule, bool word)
        {
            var output = new StringWriter();
            var code = await desk.StartRuleAsync(rule, word, output);

            return (code, output.ToString().ReplaceLineEndings("\n"));
        }

        Assert.Equal((1, "picker-versions: no rule 9 is stored, so nothing is started\n"), await Start(9, true));
        Assert.Equal((1, "picker-versions: rule 1 did not pass its test, so nothing is started\n"), await Start(1, true));
        Assert.Equal((1, "picker-versions: rule 2 was tested before the values it needs were kept, so it has to be tested again first, so nothing is started\n"), await Start(2, true));
        Assert.Equal((1, "picker-versions: rule 4 runs as version 1 already, so nothing is started\n"), await Start(4, true));
        Assert.Equal(
            (0, $"picker-versions: the GSPC index's version on the picker's own rule 3, to start on paper from 2027-01-11: {line}\npicker-versions: nothing written; give '--word', which is your yes to starting it\n"),
            await Start(3, false));
        Assert.Equal(2L, Scalar(store, "SELECT COUNT(*) FROM picker_version;"));
        Assert.Empty(Query(store, "SELECT run_id FROM run_log;"));

        Assert.Equal(
            (0, $"picker-versions: the GSPC index's version on the picker's own rule 3, started on paper from 2027-01-11: {line}\npicker-versions: version 3 of the GSPC index stands on paper from 2027-01-11\n"),
            await Start(3, true));
        Assert.Equal(
            [$"GSPC|3|{line}|{{\"strength\":[0.1,0.4]}}|[1.5,-1]|11|rule|63|2027-01-11"],
            Query(store, "SELECT index_code || '|' || made || '|' || rule_line || '|' || cuts || '|' || tested || '|' || parent_id || '|' || made_from || '|' || notebook_id || '|' || made_on FROM picker_version WHERE made > 2 OR index_code <> 'GSPC';"));
        Assert.Equal(
            ["picker-versions|ok|1|GSPC version 3 made from the picker's own rule 3, on the operator's yes"],
            Query(store, "SELECT stage || '|' || outcome || '|' || rows_written || '|' || detail FROM run_log;"));
        Assert.Equal((1, "picker-versions: rule 3 runs as version 3 already, so nothing is started\n"), await Start(3, true));
    }

    // The one tester takes one index's rules alone, a rule for another index refused before it walks anything; and the notebook
    // takes a rule under the picker's source and family.
    [Fact]
    public async Task TheTesterTakesOneIndexsRulesAloneAndTheNotebookTakesThemUnderThePicker()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var tester = new IdeaTestRun(clock, store.DatabaseFile, store.Root, TextWriter.Null);

        await Assert.ThrowsAsync<ArgumentException>(() => tester.RunPickerAsync("GSPC", [Rule("GSPC", "rsi", 1, 3, "beta", true), Rule("MID", "rsi", 1, 3, "beta", true)]));
        await Assert.ThrowsAsync<ArgumentException>(() => tester.RunPickerAsync("GSPC", []));

        store.Execute($"INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2026-11-29T00:00:00Z', '{PickerRules.Source}', 'GSPC', '{PickerRules.Family}', 'w', 'l', 'failed', 'y', '2026-11-27', 'r');");

        Assert.Equal(1L, Scalar(store, "SELECT COUNT(*) FROM notebook WHERE source = 'the picker' AND family = 'every member';"));
        Assert.Contains(PickerRules.Source, IdeaTestRun.Sources);
    }

    // No source a rule's version pins is one 24.32 writes, so no rule's code version moves.
    [Fact]
    public void NoSourceARulesVersionPinsIsOneThePickersRulesWrite()
    {
        string[] written =
        [
            "src/EquityBrief.Core/Loop/PickerRules.cs", "src/EquityBrief.Core/Loop/PickerSummaries.cs", "src/EquityBrief.Core/Loop/PickerRulePrompt.cs",
            "src/EquityBrief.Core/Loop/IdeaGrammar.cs", "src/EquityBrief.Worker/Loop/PickerRuleDesk.cs", "src/EquityBrief.Worker/Loop/IdeaTestRun.cs",
            "src/EquityBrief.Worker/Loop/PlanPointTest.cs",
        ];
        var pinned = Core.Candidates.CandidateEvaluators.All
            .SelectMany(evaluator => evaluator.OwnSources)
            .Concat(Core.Candidates.CandidateEvaluator.EvaluationSources)
            .Concat(RuleHooks.Sources)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        Assert.True(pinned.Length >= 30, $"Read {pinned.Length} pinned source(s), expected at least 30.");
        Assert.All(written, path => Assert.True(File.Exists(Path.Combine(Repository.Root, path)), path));
        Assert.Empty(written.Intersect(pinned, StringComparer.Ordinal));
    }
}
