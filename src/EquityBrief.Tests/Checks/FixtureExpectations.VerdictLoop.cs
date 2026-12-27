using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the changes the monthly run passed, worked by hand. Over a constructed standing history of one test
// year a pullback change running as a variant is found by the hooks its registration holds, walked over the per-rule test's
// test year as the per-rule test walks it, and today's rule of its family beside it; each is one account with its beta, its
// same-sector line, its Sharpe ratio and its worst fall, and the change's count is its per-rule test row's units.
// see: Each change the monthly run passed is walked as the per-rule test walks its variant, beside today's rule over the same test years
public partial class FixtureExpectations
{
    static JsonElement ChangeExpected => SumsExpected("loop");

    const string ChangeRun = "loop-GSPC-20220101T000000Z";

    // Every weekday from 2021-12-01 to 2022-02-28, each read as a session.
    static DateOnly[] ChangeCalendar() =>
    [
        .. Enumerable.Range(0, new DateOnly(2022, 2, 28).DayNumber - new DateOnly(2021, 12, 1).DayNumber + 1)
            .Select(day => new DateOnly(2021, 12, 1).AddDays(day))
            .Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday),
    ];

    static (LoopRead Read, DateOnly[] Calendar) ChangeRead()
    {
        var calendar = ChangeCalendar();
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        SweepSeries[] series =
        [
            .. new[] { "AAA", "BBB", "CCC" }.Select(ticker => SweepColumns.Series(
                new SweepName(ticker, [.. calendar.Select(session => new SweepBar(session, 101m, 99m, 100m, 1_000_000, 100m, 100m))], [(null, null)], []),
                sessionAt)),
        ];
        var members = new SweepBenchmark.Members(
            [.. calendar.Select(_ => new[] { 0, 1, 2 })],
            [.. calendar.Select((_, at) => new[] { at, at, at })]);

        return (new LoopRead("GSPC", null!, series, [], members, null!, new Dictionary<string, IReadOnlyList<FiledIncome>>(), calendar, 0, LoopFolds.Of(calendar, calendar[^1])), calendar);
    }

    static RegisterRow ChangeRow(long id, string candidate, string parameters) =>
        new(id, candidate, candidate, "test", "swing-filter", parameters, "v", "registered", null, new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero), "constructed");

    static RuleUnderTest ChangeRule(DateOnly[] calendar, string candidate, string standing, params (int Name, string Listed, string? Sold, double? Result, double Benchmark)[] trades)
    {
        int At(string day) => Array.IndexOf(calendar, DateOnly.Parse(day, CultureInfo.InvariantCulture));

        var walked = new RuleTests.WalkedUnits(trades.Select(trade => new ExitProcedures.Walked(
            At(trade.Listed),
            trade.Sold is null ? null : At(trade.Sold),
            new FamilyTrade(new FamilyListing(trade.Name, At(trade.Listed), At(trade.Listed), 0, 0, 100, 98, double.NaN, double.NaN, 10), 2022, trade.Result, trade.Benchmark),
            string.Empty)));

        return new RuleUnderTest(SetupFamilies.Pullback, candidate, standing, candidate, LoopProcedures.Risks, 10, walked);
    }

    static (IReadOnlyList<RuleUnderTest> Walked, IReadOnlyList<RegisterRow> Standing, IReadOnlyList<LoopPass> Passes) ChangeRegister(DateOnly[] calendar)
    {
        var today = ChangeRule(calendar, "the live pullback rule", RuleTests.Live, (0, "2021-12-15", "2021-12-22", 1.0, 0.0), (0, "2022-01-05", "2022-01-12", 1.5, 0.5), (1, "2022-01-19", "2022-01-26", -1.0, 0.0));
        var passed = ChangeRule(calendar, "the pullback variant at 2 a night", RuleTests.Variant, (0, "2022-01-05", "2022-01-12", 1.5, 0.5), (1, "2022-02-02", "2022-02-09", 2.0, 0.25), (0, "2022-02-16", null, null, 0.0));
        var other = ChangeRule(calendar, "the pullback variant at 3 a night", RuleTests.Variant, (2, "2022-01-05", "2022-01-12", 1.0, 0.0));

        return (
            [today, passed, other],
            [ChangeRow(1, today.Rule, "{}"), ChangeRow(2, passed.Rule, "{\"per_night\": 2}"), ChangeRow(3, other.Rule, "{\"per_night\": 3}")],
            [new LoopPass("GSPC", SetupFamilies.Pullback, ChangeRun, "p1", "keep at most 2 a night", 1, 1, 0.01, new Dictionary<string, double> { [RuleHooks.PerNightParameter] = 2 })]);
    }

    static (VerdictLine Change, VerdictLine Today, VerdictLoop.Change Found) ChangeLines()
    {
        var (read, calendar) = ChangeRead();
        var (walked, standing, passes) = ChangeRegister(calendar);
        var found = Assert.Single(VerdictLoop.Changes(walked, standing, passes));
        var (own, today) = VerdictLoop.Halves(read, found, new Dictionary<string, LoopChange>(), null);
        (DateOnly Session, decimal Close)[] fund = [.. calendar.Select(session => (session, session < new DateOnly(2022, 1, 10) ? 400m : 404m))];
        (DateOnly Session, double ThreeMonth)[] bills = [.. calendar.Select(session => (session, 0.0))];
        var readings = new Dictionary<(DateOnly Night, string Ticker), double>
        {
            [(new DateOnly(2022, 1, 5), "AAA")] = 1.2,
            [(new DateOnly(2022, 2, 2), "BBB")] = 0.8,
        };
        var map = new VerdictSectorMap(new Dictionary<string, List<(DateOnly, string)>>(), new Dictionary<string, string> { ["AAA"] = "Energy", ["BBB"] = "Energy", ["CCC"] = "Materials" });
        var sectors = VerdictSectors.OverRead(read, map);

        VerdictLine Worked(string key, VerdictHalf half) =>
            VerdictSums.Sectors(VerdictSums.Betas(VerdictSums.Line("GSPC", key, half, fund, bills), readings, fund), sectors);

        return (Worked(VerdictLoop.Key(found.Pass), own), Worked(VerdictLoop.TodayKey(found.Pass), today), found);
    }

    // Of the two variants only the one whose registration holds the change's hooks is the change, today's rule beside it.
    [Fact]
    public void APassedChangeIsTheVariantHoldingItsHooksWithTodaysRuleOfItsFamilyBesideIt()
    {
        var expected = ChangeExpected.GetProperty("changes");
        var (_, calendar) = ChangeRead();
        var (walked, standing, passes) = ChangeRegister(calendar);
        var changes = VerdictLoop.Changes(walked, standing, passes);

        Assert.Equal(expected.GetProperty("count").GetInt32(), changes.Count);
        Assert.Equal(expected.GetProperty("key").GetString(), VerdictLoop.Key(changes[0].Pass));
        Assert.Equal(expected.GetProperty("todayKey").GetString(), VerdictLoop.TodayKey(changes[0].Pass));
        Assert.Equal(expected.GetProperty("variant").GetString(), changes[0].Variant.Rule);
        Assert.Equal(expected.GetProperty("today").GetString(), changes[0].Today!.Rule);
        Assert.True(VerdictLoop.IsToday(VerdictLoop.TodayKey(changes[0].Pass)));
        Assert.False(VerdictLoop.IsToday(VerdictLoop.Key(changes[0].Pass)));

        // A family with no rule but its variants stands its change beside no rule, and a book's change is not walked.
        var alone = VerdictLoop.Changes([walked[1]], standing, passes).Single();
        var (read, _) = ChangeRead();

        Assert.Equal(VerdictLoop.NoToday, VerdictLoop.Halves(read, alone, new Dictionary<string, LoopChange>(), null).Today.Why);
        Assert.Equal(VerdictLoop.BookChange, VerdictLoop.Halves(read, alone with { Variant = alone.Variant with { Unit = LoopProcedures.Points } }, new Dictionary<string, LoopChange>(), null).Change.Why);
    }

    // The change's picks over the test year and its account, and today's rule's beside it, as worked by hand.
    [Fact]
    public void AChangesAccountAndTodaysRuleBesideItAreTheOnesWorkedByHand()
    {
        var (change, today, _) = ChangeLines();
        var expected = ChangeExpected;
        var own = expected.GetProperty("change");

        Assert.Equal(VerdictLine.Walked, change.State);
        Assert.Equal(own.GetProperty("counted").GetInt32(), change.Counted);
        AssertSumsNumber(own.GetProperty("recordEdge"), change.RecordEdge);

        var picks = own.GetProperty("picks").EnumerateArray().ToArray();

        Assert.Equal(picks.Length, change.Rows.Count);

        for (var at = 0; at < picks.Length; at++)
        {
            var pick = change.Rows[at].Pick;
            var one = picks[at];

            Assert.Equal(one.GetProperty("ticker").GetString(), pick.Ticker);
            Assert.Equal(DateOnly.Parse(one.GetProperty("listed").GetString()!, CultureInfo.InvariantCulture), pick.Listed);

            Assert.Null(pick.NoTrade);
            Assert.Equal(DateOnly.Parse(one.GetProperty("bought").GetString()!, CultureInfo.InvariantCulture), pick.Bought);
            Assert.Equal((decimal)one.GetProperty("buy").GetDouble(), pick.Buy);
            Assert.Equal((decimal)one.GetProperty("stop").GetDouble(), pick.Stop);

            // A trade held where the history ends stands in the account at its close and gives no lead.
            if (one.TryGetProperty("held", out _))
            {
                Assert.Null(pick.Sold);
                Assert.Null(pick.Sale);
                Assert.Null(pick.Edge);
                Assert.Null(change.RowBetas[at].After);

                continue;
            }

            Assert.Equal(DateOnly.Parse(one.GetProperty("sold").GetString()!, CultureInfo.InvariantCulture), pick.Sold);
            Assert.Equal((decimal)one.GetProperty("sale").GetDouble(), pick.Sale);
            AssertSumsNumber(one.GetProperty("edge"), pick.Edge);
            AssertSumsNumber(one.GetProperty("beta"), change.RowBetas[at].Beta);
            AssertSumsNumber(one.GetProperty("afterBeta"), change.RowBetas[at].After);
            Assert.Equal(one.GetProperty("sector").GetString(), change.RowSectors[at]!.Sector);
            Assert.Equal(one.GetProperty("others").GetInt32(), change.RowSectors[at]!.Others);
        }

        Assert.Equal(own.GetProperty("taken").GetInt32(), change.Taken);
        Assert.Equal((decimal)own.GetProperty("last").GetDouble(), change.Walk!.Values[^1].Value);
        Assert.Equal(own.GetProperty("weeks").GetInt32(), change.Account.Weeks.Count);
        AssertSumsNumber(own.GetProperty("sharpe"), change.Account.Sharpe);
        Assert.Null(change.Account.Fall);
        AssertSumsNumber(own.GetProperty("beta"), change.Beta!.Beta);
        AssertSumsNumber(own.GetProperty("afterBeta"), change.Beta.AfterBeta);

        var beside = expected.GetProperty("today");

        Assert.Equal(beside.GetProperty("counted").GetInt32(), today.Counted);
        AssertSumsNumber(beside.GetProperty("recordEdge"), today.RecordEdge);
        Assert.Equal(beside.GetProperty("taken").GetInt32(), today.Taken);
        Assert.Equal((decimal)beside.GetProperty("last").GetDouble(), today.Walk!.Values[^1].Value);
        Assert.Equal(beside.GetProperty("weeks").GetInt32(), today.Account.Weeks.Count);
        AssertSumsNumber(beside.GetProperty("sharpe"), today.Account.Sharpe);
        AssertSumsNumber(beside.GetProperty("fall"), today.Account.Fall!.Fall);
        Assert.Equal(DateOnly.Parse(beside.GetProperty("fallHigh").GetString()!, CultureInfo.InvariantCulture), today.Account.Fall.High);
        Assert.Equal(DateOnly.Parse(beside.GetProperty("fallLow").GetString()!, CultureInfo.InvariantCulture), today.Account.Fall.Low);
        Assert.Null(today.Account.Fall.Back);

        var fund = expected.GetProperty("fund");

        Assert.Equal(fund.GetProperty("weeks").GetInt32(), change.FundFigures.Weeks.Count);
        AssertSumsNumber(fund.GetProperty("sharpe"), change.FundFigures.Sharpe);
    }

    // The change's count over the test year is the units its per-rule test row states, the row the per-rule test writes for it.
    [Fact]
    public async Task AChangesCountIsItsPerRuleTestRowsUnits()
    {
        var (change, _, found) = ChangeLines();
        var (read, calendar) = ChangeRead();
        var tested = RuleTests.Judge(read, [found.Today!, found.Variant]);

        Assert.Equal(change.Counted, tested.Single(one => one.Rule.Rule == found.Variant.Rule).Verdict!.Units);

        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2022, 3, 5, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var tester = new WalkForwardTester(clock, store.DatabaseFile, store.Root, new StringWriter());

        await tester.WriteRulesAsync("loop-rules-GSPC-20220305T120000Z", "2022-03", "GSPC", calendar[^1], new DateTimeOffset(2022, 3, 5, 12, 0, 0, TimeSpan.Zero), read.Folds.Count, tested, calendar, 0);

        using var connection = store.Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT units FROM loop_rule WHERE rule = $rule AND standing = 'variant';";
        command.Parameters.AddWithValue("$rule", found.Variant.Rule);

        Assert.Equal((long)change.Counted, Assert.IsType<long>(await command.ExecuteScalarAsync()));
    }
}
