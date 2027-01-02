using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.SharedAccounts;
using EquityBrief.Worker.Verdicts;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what a new test made on past prices, before it may start. Two orders for one place's cash worked by hand, the
// test and its rule taking them in the same order in each run; a constructed index's rule and a test of it walked from the store to
// their row, the rule's coming out at the account the sums work for it; and a start refused until that row stands, and again once the
// rule's settings have moved.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public partial class FixtureExpectations
{
    static SharedWalk PastWalked(IReadOnlyList<SharedOrder> orders, bool tested) => SharedAccount.Walk(SharedWhole, orders, SharedWeek, (_, _) => null, SharedCash.AsTheAccounts);

    // One stock takes the whole $100,000 at $100. AAA makes a tenth, $110,000. BBB makes a fifth for the rule, $120,000, and three
    // tenths for the test, which sells it later, $130,000. In each run whichever comes first is bought by both, so a run ends at
    // 110 and 110 or at 120 and 130 and never any other way, and over 200 runs each comes first about as often as the other.
    [Fact]
    public void ARunTakesAnOrderTheTestAndItsRuleShareAtOnePlaceForBoth()
    {
        SharedOrder[] rule = [ByPlaces("AAA", 0, 1, 1, ends: 3, sale: 110m), ByPlaces("BBB", 0, 1, 1, ends: 3, sale: 120m)];
        SharedOrder[] test = [ByPlaces("BBB", 0, 1, 1, ends: 5, sale: 130m), ByPlaces("AAA", 0, 1, 1, ends: 3, sale: 110m)];

        var runs = PairedRuns.Of(rule, test, PastWalked);
        PairedRun first = new(110_000m, 110_000m, 1, 1), second = new(120_000m, 130_000m, 1, 1);

        Assert.Equal(SharedDraws.Draws, runs.Count);
        Assert.All(runs, run => Assert.Contains(run, new[] { first, second }));
        Assert.InRange(runs.Count(run => run == first), 70, 130);

        // The same runs come out the same again, and the rule's are its own whatever stands beside it, another stock's order too.
        Assert.Equal(runs, PairedRuns.Of(rule, test, PastWalked));
        Assert.Equal(runs.Select(run => run.Rule), PairedRuns.Of(rule, [ByPlaces("CCC", 0, 1, 1, ends: 3, sale: 90m)], PastWalked).Select(run => run.Rule));

        // A test that ordered nothing keeps its $100,000.
        Assert.All(PairedRuns.Of(rule, [], PastWalked), run => Assert.Equal((100_000m, 0), (run.Test, run.TestTrades)));
    }

    // The place an order takes is drawn from its stock, its night and the run: each from one on, none twice, and the same stock listed on
    // another night or taken in another run drawn anew.
    [Fact]
    public void AnOrdersPlaceIsDrawnFromItsStockItsNightAndItsRun()
    {
        SharedOrder Listed(string ticker, int night) => ByPlaces(ticker, 0, 5, 1) is var order ? order with { Trade = order.Trade with { Listed = SharedDayOf(night) } } : order;

        SharedOrder[] orders = [.. Enumerable.Range(0, 20).SelectMany(at => new[] { Listed($"S{at:00}", 1), Listed($"S{at:00}", 2) })];

        string[] Order(int seed) => [.. PairedRuns.Placed(orders, seed).OrderBy(order => order.Trade.Place).Select(order => FormattableString.Invariant($"{order.Trade.Ticker} {order.Trade.ListedOn:dd}"))];

        Assert.Equal(Enumerable.Range(1, orders.Length), PairedRuns.Placed(orders, 1).Select(order => order.Trade.Place).Order());
        Assert.Equal(orders.Length, Order(1).Distinct(StringComparer.Ordinal).Count());
        Assert.NotEqual(Order(1), Order(2));

        string[] nights = [.. new[] { "04", "05" }.Select(night => string.Join(' ', Order(1).Where(one => one.EndsWith(night, StringComparison.Ordinal)).Select(one => one[..3])))];

        Assert.NotEqual(nights[0], nights[1]);
    }

    // The breakout of a constructed index, which buys four stocks over 2020, beside itself with its stop twice as far: the rule's runs end
    // where the sums' own account of it does, the cash never being short, and the test's where the sums' account of another store ends,
    // whose rule runs at the test's own stop. A setting the long history is walked at no value of is refused and stores no result.
    [Fact]
    public async Task ANewTestIsWorkedOverTheLongHistoryBesideItsRuleAndTheFund()
    {
        const double Wider = 3;

        using var store = TwoRulesStore();
        using var moved = TwoRulesStore(Wider);
        var run = await SumsRunAsync(store, 0);
        var said = new StringWriter();
        var past = new TestPast(SumsClock(1), store.DatabaseFile, store.Root, said);

        static (decimal End, decimal Fund, string First, string Last, int Taken) AccountIn(TemporaryStore held, string run) =>
            Query(
                held,
                $"SELECT end_value || '|' || fund_end_value || '|' || first_session || '|' || last_session || '|' || taken FROM verdict_account WHERE run_id = '{run}' AND family = 'breakout' AND half = 'recent';")
                .Select(line => line.Split('|')).Select(line => (Money.FromStorage(line[0]), Money.FromStorage(line[1]), line[2], line[3], int.Parse(line[4], System.Globalization.CultureInfo.InvariantCulture))).Single();

        Assert.Equal(1, await past.RunMovedAsync("the breakout", ["volumeMultiple=2"]));
        Assert.Contains("test-past: 'the breakout' is no rule that runs now.", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, await past.RunMovedAsync("the live breakout rule", ["volumeMultiple"]));
        Assert.Equal(2, await past.RunMovedAsync("the live breakout rule", [FormattableString.Invariant($"volumeMultiple={BreakoutRule.Live.VolumeMultiple}")]));
        Assert.Contains("test-past: nothing given moves 'the live breakout rule', so there is no test to work.", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM test_past;"));

        var registered = Scalar(store, "SELECT COUNT(*) FROM candidate_register;");

        Assert.Equal(1, await new TestPast(SumsClock(2), store.DatabaseFile, store.Root, said).RunMovedAsync("the live breakout rule", ["volumeMultiple=100"]));
        Assert.Contains("test-past: recent was not walked: ", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM test_past;"));

        Assert.True(await past.RunMovedAsync("the live breakout rule", [FormattableString.Invariant($"{BreakoutCandidate.StopMovesParameter}={Wider}")]) == 0, said.ToString());

        var row = Assert.Single(await new PaperReads(store.DatabaseFile).TestPastsAsync());
        var (end, fund, first, last, taken) = AccountIn(store, run);
        var test = AccountIn(moved, await SumsRunAsync(moved, 0));

        Assert.Equal((BreakoutCandidate.EvaluatorName, "GSPC", BreakoutRule.Name, "recent"), (row.Evaluator, row.Index, row.Family, row.Result.Half));
        Assert.Equal((first, last), (SumsText(row.Result.From), SumsText(row.Result.To)));
        Assert.True(taken > 0);
        Assert.Equal(new SharedRuns(200, decimal.Round(end, 2), decimal.Round(end, 2), decimal.Round(end, 2)), new SharedRuns(row.Result.Rule.Count, decimal.Round(row.Result.Rule.Middle, 2), decimal.Round(row.Result.Rule.Low, 2), decimal.Round(row.Result.Rule.High, 2)));
        Assert.NotEqual(decimal.Round(end, 2), decimal.Round(test.End, 2));
        Assert.Equal(new SharedRuns(200, decimal.Round(test.End, 2), decimal.Round(test.End, 2), decimal.Round(test.End, 2)), new SharedRuns(row.Result.Test.Count, decimal.Round(row.Result.Test.Middle, 2), decimal.Round(row.Result.Test.Low, 2), decimal.Round(row.Result.Test.High, 2)));
        Assert.Equal((taken, test.Taken, test.End > end ? 200 : 0), (row.Result.RuleTrades, row.Result.TestTrades, row.Result.Ahead));
        Assert.Equal(decimal.Round(fund, 2), decimal.Round(row.Result.FundEnd, 2));
        Assert.Equal(Wider, CandidateEvaluator.Read(row.Settings)[BreakoutCandidate.StopMovesParameter]);
        Assert.Equal(BreakoutRule.Live.StopMoves, CandidateEvaluator.Read(row.RuleSettings)[BreakoutCandidate.StopMovesParameter]);

        // It starts nothing, and what it stored stays as it is.
        Assert.Equal(registered, Scalar(store, "SELECT COUNT(*) FROM candidate_register;"));
        Assert.Equal(["ok|1", "stopped|0"], Query(store, "SELECT outcome, rows_written FROM run_log WHERE stage = 'test-past' ORDER BY outcome;"));
        Assert.ThrowsAny<SqliteException>(() => store.Execute("UPDATE test_past SET ahead = 0;"));
        Assert.ThrowsAny<SqliteException>(() => store.Execute("DELETE FROM test_past;"));
        Assert.ThrowsAny<SqliteException>(() => store.Execute("INSERT INTO test_past SELECT evaluator, index_code, family, settings, rule_settings, half, '2026-12-09T00:00:00Z', from_session, to_session, 99, rule_middle, rule_low, rule_high, rule_trades, test_middle, test_low, test_high, test_trades, ahead, fund_end, run_id FROM test_past;"));
    }

    // One week worked by hand over four spans, one stock taking the whole $100,000 at $100. In the first the rule holds AAA to the end at
    // $110 and the test holds BBB at $120, each at its own stock's close. In the second both hold AAA, and a run the two end alike in is
    // none the test ended ahead in. In the third the test's sale at Wednesday's close pays for no buy of that morning. The fourth was not
    // walked, and says why.
    [Fact]
    public void WhatATestMadeIsItsOwnTradesAtItsOwnCloses()
    {
        static SharedPick Pick(string ticker, int buys, int? ends = null, decimal? sale = null) =>
            new(ticker, SharedDayOf(1).AddDays(-3), SharedDayOf(buys), 100m, null, ends is { } day ? SharedDayOf(day) : null, sale, 1, 1, true, null, null, null, null, null, null, []);

        static SharedHalf Half(string name, decimal close, params SharedPick[] picks) =>
            new(name, null, SharedWeek, picks, picks.ToDictionary(pick => pick.Ticker, _ => (IReadOnlyList<SharedClose>)[new SharedClose(SharedWeek[^1], close)], StringComparer.Ordinal), null, null);

        (DateOnly, decimal)[] fund = [(SharedWeek[0].AddDays(-3), 100m), .. SharedWeek.Select((day, at) => (day, 101m + at))];
        SharedHalf fourth = Half("fourth", 100m);

        TestPast.Walked rule = new(
            [Half("first", 110m, Pick("AAA", 1)), Half("second", 110m, Pick("AAA", 1)), Half("third", 100m, Pick("BBB", 1, 5, 130m)), fourth], fund);
        TestPast.Walked test = new(
            [Half("first", 120m, Pick("BBB", 1)), Half("second", 110m, Pick("AAA", 1)), Half("third", 100m, Pick("AAA", 1, 3, 110m), Pick("BBB", 3, 5, 200m)), fourth with { Why = "its settings are off the grid" }], fund);

        static SharedRuns Alike(decimal end) => new(SharedDraws.Draws, end, end, end);

        TestPastHalf Made(string half, decimal own, decimal changed, int ahead) => new(half, SharedWeek[0], SharedWeek[^1], Alike(own), 1, Alike(changed), 1, ahead, 105_000m);

        var said = new List<string>();

        Assert.Equal(
            [Made("first", 110_000m, 120_000m, SharedDraws.Draws), Made("second", 110_000m, 110_000m, 0), Made("third", 130_000m, 110_000m, 0)],
            TestPast.Results(rule, test, SharedWhole, said.Add));
        Assert.Equal(["test-past: fourth was not walked: its settings are off the grid"], said);
    }

    // A clock a minute further on each time it is read, so one idea worked after another begins at a time of its own.
    sealed class TickingClock(DateTimeOffset start) : Core.Time.IClock
    {
        DateTimeOffset now = start;

        public DateTimeOffset UtcNow => now += TimeSpan.FromMinutes(1);

        public TimeZoneInfo SessionZone { get; } = Core.Time.SessionZones.ResolveSessionZone(Core.Time.SessionZones.UnitedStates);
    }

    // Two ideas of the breakout wait beside one of a strategy that runs no rule here, and a fourth has started. Each of the two is worked
    // over the long history with their rule walked once for both, and the third is told why it is not. What stands is not worked again,
    // and one that does not wait is not worked.
    [Fact]
    public async Task EachIdeaThatWaitsIsWorkedBesideTheOneWalkOfItsRuleAndNotTwice()
    {
        using var store = TwoRulesStore();
        var said = new StringWriter();

        async Task<string> Worked(int days, int expected, long? idea = null)
        {
            var from = said.GetStringBuilder().Length;
            var code = await new TestPast(new TickingClock(SumsClock(days).UtcNow), store.DatabaseFile, store.Root, said).RunAsync(idea);
            var told = said.ToString()[from..];

            Assert.True(expected == code, told);

            return told;
        }

        Assert.Contains("test-past: no idea waits for a yes, so nothing was worked.", await Worked(1, 0), StringComparison.Ordinal);

        foreach (var (id, family, takes, state) in new[] { (11, "breakout", "whole at 2 risks", "queued"), (12, "breakout", "none", "queued"), (13, "drift", "none", "queued"), (14, "breakout", "whole at 3 risks", "registered") })
        {
            var line = IdeaGrammar.Parse($"event {family}(500) · buy next open · stop 2 typical days · take profit {takes} · sell after 63 sessions · cap 5 a night by strength highest").Line!.Canonical;

            store.Execute(FormattableString.Invariant($"INSERT INTO survivor (id, notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES ({id}, {id}, 'GSPC', '{family}', '{line}', '{{}}', '2026-12-03', '2026-12-03T23:00:00Z', 'r');"));
            store.Execute(FormattableString.Invariant($"INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES ({id}, '2026-12-03T23:00:00Z', '{state}', NULL, 'w', 'r');"));
        }

        var all = await Worked(2, 1);

        Assert.Contains("test-past: idea 13 was not worked: its strategy runs no rule on its index to test it beside.", all, StringComparison.Ordinal);
        Assert.DoesNotContain("idea 14", all, StringComparison.Ordinal);

        var stored = await new PaperReads(store.DatabaseFile).TestPastsAsync();
        var desk = new EquityBrief.Worker.Loop.SurvivorDesk(SumsClock(2), store.DatabaseFile);

        Assert.Equal(2, stored.Count);

        foreach (var idea in new[] { 11, 12 })
        {
            var test = (await desk.TestOfAsync(idea)).Test!;

            Assert.Single(stored, past => past.Is(test));
        }

        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(all, "the heavyweights' lay on the GSPC"));

        Assert.Contains("test-past: idea 11 is worked already beside its rule's settings as they are now.", await Worked(3, 0, 11), StringComparison.Ordinal);
        Assert.Contains("test-past: idea 14 was not worked: it does not wait.", await Worked(4, 1, 14), StringComparison.Ordinal);
        Assert.Contains("test-past: idea 99 was not worked: no such idea is stored.", await Worked(5, 1, 99), StringComparison.Ordinal);
        Assert.Equal(2L, Scalar(store, "SELECT COUNT(*) FROM test_past;"));
    }

    // A monthly test is walked as its rule is, the earlier years first, at the number of holdings its own row states.
    [Fact]
    public void AMonthlyTestIsWalkedAtItsOwnNumberOfHoldings()
    {
        var calendar = RulesCalendar();
        var (tape, book) = RulesBook(calendar);

        IReadOnlyList<VerdictHalf> At(int holdings) => SharedGather.BookHalvesOf(
            RulesRead("MID", calendar), null, null, "MID", QualityRule.Name,
            RulesRow(1, "the live quality rule", "quality-400") with { Parameters = FormattableString.Invariant($"{{\"floor\":7,\"valuation\":1,\"trend\":0,\"book\":{holdings},\"sale\":0}}") },
            tape, (_, _, _, _) => book, TextWriter.Null);

        Assert.Equal([VerdictHalf.Long, VerdictHalf.Recent], At(10).Select(half => half.Half));
        Assert.All(new[] { 10, 20 }, holdings => Assert.All(At(holdings).SelectMany(half => half.Picks), pick => Assert.Equal(holdings, pick.BookHoldings)));
        Assert.All(At(10), half => Assert.NotEmpty(half.Picks));
    }

    // A test's past result as the store keeps one, for a start that asks for it: made up, the test a tenth ahead of its rule.
    internal static void PastStored(TemporaryStore store, NewTest test, string half = "recent", string workedAt = "2026-10-01T00:00:00Z") =>
        store.Execute(
            "INSERT INTO test_past (evaluator, index_code, family, settings, rule_settings, half, worked_at, from_session, to_session, runs, rule_middle, rule_low, rule_high, rule_trades, test_middle, test_low, test_high, test_trades, ahead, fund_end, run_id) VALUES "
            + FormattableString.Invariant($"('{test.Live.Evaluator}', '{test.Index}', '{test.Family}', '{test.Settings}', '{test.RuleSettings}', '{half}', '{workedAt}', '{(half == "recent" ? "2019-01-02" : "2005-01-03")}', '{(half == "recent" ? "2026-12-31" : "2018-12-31")}', 200, '300000', '200000', '400000', 900, '330000', '210000', '450000', 800, 150, '240000', 'r');"));

    // The register command over a store where each test it would start was worked on past prices first, as the operator works one before
    // starting it. A test the store holds a result of already is left as it is, and a live rule has none.
    internal static async Task<(int Code, string Said)> RegisterWorkedAt(TemporaryStore store, DateTimeOffset at, params string[] args)
    {
        var rows = await new CandidateRegistrar(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile).RowsAsync();
        string? Given(string name) => VerbArguments.Value(["register", .. args], name);

        async Task<long> NewestReadAsync()
        {
            await using var connection = new SqliteConnection(StoreConnection.For(store.DatabaseFile));
            await connection.OpenAsync();

            return (await ReleaseReadings.CompleteVersionsAsync(connection)).FirstOrDefault();
        }

        static IEnumerable<(string Evaluator, IReadOnlyDictionary<string, double> Parameters)> One((Registration? Registration, string? Refusal) variant) =>
            variant.Registration is { } moved ? [(moved.Evaluator, moved.Parameters)] : [];

        IEnumerable<(string Evaluator, IReadOnlyDictionary<string, double> Parameters)> starting = args[0] switch
        {
            RegisterVerb.FamilyAgain => TheSetupFamilies.For(args[1], await NewestReadAsync())!.Select(one => (one.Evaluator, one.Parameters)),
            RegisterVerb.IndexVariants => (Worker.Indices.IndexRules.VariantsAgain(args[1], Given("--index")!, [.. Given("--variants")!.Split(';').Select(VerbArguments.Parameters)], rows, at).Registrations ?? [])
                .Select(one => (one.Evaluator, one.Parameters)),
            RegisterVerb.Exposed => One(RegisterVerb.ExposedVariant(args[1], Given("--index")!, rows, at)),
            RegisterVerb.Ordered => One(RegisterVerb.OrderedVariant(args[1], Given("--index")!, rows, at)),
            RegisterVerb.Ranked => One(RegisterVerb.RankedVariant(args[1], Given("--index")!, Given("--by")!, rows, at)),
            _ => [(Given("--evaluator")!, VerbArguments.Parameters(Given("--parameters")))],
        };

        var stored = (await new PaperReads(store.DatabaseFile).TestPastsAsync()).ToList();

        foreach (var (evaluator, parameters) in starting)
        {
            if (CandidateFamily.Standing(rows, at).LastOrDefault(row => row.Evaluator == evaluator && FamilyRecords.IsLive(row.Candidate)) is not { } live)
            {
                continue;
            }

            var index = evaluator.EndsWith("-400", StringComparison.Ordinal) ? "MID" : evaluator.EndsWith("-600", StringComparison.Ordinal) ? "SML" : "GSPC";
            var test = new NewTest(index, evaluator.Split('-')[0], live, CandidateEvaluator.Write(parameters));

            if (!TestPasts.Holds(stored, evaluator, test.Settings, live.Parameters))
            {
                PastStored(store, test);
                stored = [.. await new PaperReads(store.DatabaseFile).TestPastsAsync()];
            }
        }

        return await RegisterVerbAt(store, at, args);
    }

    // A command that starts a test refuses one whose result is not worked, starts it where it is, and refuses it again once its rule
    // runs at other settings, since a result beside those it ran at before says nothing of it. A live rule asks for none.
    [Fact]
    public async Task ATestStartsOnlyWhereItsPastResultStandsBesideItsRuleAsItRunsNow()
    {
        using var store = new TemporaryStore().Migrated();
        var at = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
        var settings = BreakoutCandidate.ParametersOf(BreakoutRule.Live);

        Dictionary<string, double> Moved(double volume) => new(settings, StringComparer.Ordinal) { [BreakoutCandidate.VolumeMultipleParameter] = volume };

        Task<(int Code, string Said)> Started(string candidate, IReadOnlyDictionary<string, double> parameters, int minutes) =>
            RegisterVerbAt(store, at.AddMinutes(minutes), "--candidate", candidate, "--rule", "the rule", "--test", "a test", "--evaluator", BreakoutCandidate.EvaluatorName, "--parameters", string.Join(',', parameters.Select(one => FormattableString.Invariant($"{one.Key}={one.Value:R}"))));

        var live = await Started("the live breakout rule", settings, 0);

        Assert.True(live.Code == 0, live.Said);

        var refused = await Started("more volume", Moved(3), 1);

        Assert.Equal(1, refused.Code);
        Assert.Contains(TestPasts.NotWorked, refused.Said, StringComparison.Ordinal);

        async Task<NewTest> Asked(double volume) =>
            RunningSettings.RuleNamed(await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync(), at.AddHours(1), "the live breakout rule") is { } rule
                ? NewTest.Of(rule.Index, rule.Strategy, rule.Live, Moved(volume))
                : throw new InvalidOperationException("the rule does not run");

        // Another test's result is not its own.
        PastStored(store, await Asked(4));
        Assert.Contains(TestPasts.NotWorked, (await Started("more volume", Moved(3), 2)).Said, StringComparison.Ordinal);

        PastStored(store, await Asked(3));

        var started = await Started("more volume", Moved(3), 3);

        Assert.True(started.Code == 0, started.Said);

        // Its rule moves: what the next test was worked beside is no longer how the rule runs.
        PastStored(store, await Asked(5));
        Assert.Equal(0, (await RegisterVerbAt(store, at.AddMinutes(4), "--retire", "the live breakout rule", "--evidence", "moved")).Code);
        Assert.Equal(0, (await Started("the live breakout", Moved(2), 5)).Code);
        Assert.Contains(TestPasts.NotWorked, (await Started("much more volume", Moved(5), 6)).Said, StringComparison.Ordinal);
    }

    // Each span of years once, the newest worked where it was worked twice, the earlier years first.
    [Fact]
    public async Task APastResultIsReadAsTheNewestOfEachSpanOfYears()
    {
        using var store = TwoRulesStore();
        var rule = RunningSettings.RuleNamed(await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync(), SumsClock(0).UtcNow, "the live breakout rule")!.Value;
        var test = NewTest.Of(rule.Index, rule.Strategy, rule.Live, new Dictionary<string, double>(CandidateEvaluator.Read(rule.Live.Parameters), StringComparer.Ordinal) { ["volumeMultiple"] = 3 });

        PastStored(store, test, workedAt: "2026-12-05T00:00:00Z");
        PastStored(store, test, half: "long");
        PastStored(store, test);

        var stored = await new PaperReads(store.DatabaseFile).TestPastsAsync();

        Assert.Equal(3, stored.Count);
        Assert.Equal(["long", "recent"], TestPasts.Of(stored, test).Select(half => half.Half));
        Assert.Equal(
            500m,
            TestPasts.Of([.. stored.Select(row => row.WorkedAt.Month == 12 ? row with { Result = row.Result with { FundEnd = 500m } } : row)], test)[1].FundEnd);
        Assert.Empty(TestPasts.Of(stored, test with { Settings = "{}" }));
    }
}
