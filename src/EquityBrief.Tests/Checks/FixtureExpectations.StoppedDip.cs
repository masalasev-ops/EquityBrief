using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Dips;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, a strategy the operator stops. The command retiring every rule of the short-term dip on the
// three indices at one instant and no other, refused where it cannot be; the session its trades are sold at the open of; each of
// its trades and orders closed by hand over a constructed store, bought and held, half of it sold before, still waiting, ended by
// its own plan before, with no open stored yet and with no plan of its own; a failure named and made good the night after; a
// whole night over the fixture with it stopped, every other row the same; the readers of the pages and the accounts without one
// row of it, and a writer handed the store whole; the lists the loop, the pages and the idea box read; and a past night's stored
// words without the parts that name it.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
public partial class FixtureExpectations
{
    // The document's row this reaches, for ArchitectureConformance to reconcile.
    internal static readonly string[] StoppedDipClaims = [CheckReach.Key(Scope.FailureTable, "A strategy the operator stops")];

    // The Sunday the dip is stopped on in these stores, at 1 pm in New York.
    static readonly DateTimeOffset DipStoppedAt = new(2026, 12, 27, 18, 0, 0, TimeSpan.Zero);

    const string WhyDipStopped = "the operator's order to stop Short-term dip on the S&P 500, 400 and 600";

    static IReadOnlyList<StoppedStrategy> TheDipStopped => [new(DipRule.Name, DipStoppedAt)];

    // The register shaped as the operator's stood after the quality freezes, its three dips frozen on it.
    static async Task<TemporaryStore> RegisterWithEveryDip()
    {
        var store = await RegisterAfterTheQualityFreezes();

        foreach (var (line, at) in DipRegisterLines().Select((line, at) => (line, at)))
        {
            var (code, said) = await RegisterVerbAt(store, DipFrozenAt.AddMinutes(at), Arguments(line)[1..]);

            Assert.True(code == 0, said);
        }

        return store;
    }

    static Task<IReadOnlyList<RegisterRow>> RegisterOf(TemporaryStore store) =>
        new CandidateRegistrar(FixedClock.At(DipStoppedAt, SessionZones.UnitedStates), store.DatabaseFile).RowsAsync();

    [Fact]
    public async Task StoppingTheDipRetiresEveryRuleOfItOnTheThreeIndicesAtOneInstantAndNoOtherRule()
    {
        using var store = await RegisterWithEveryDip();
        var before = await RegisterOf(store);
        var standing = CandidateFamily.Standing(before, DipStoppedAt);
        var dips = standing.Where(row => row.Evaluator.StartsWith("dip-", StringComparison.Ordinal)).Select(row => row.Candidate).Order(StringComparer.Ordinal).ToArray();

        // The remedy's five rules on the S&P 500, four on the S&P 400 and five on the S&P 600.
        Assert.Equal(14, dips.Length);

        // Refused, each writing nothing to the register: a strategy whose trades no step closes, one the register has no word for,
        // and a stop that states no reason.
        foreach (var ((args, expected), at) in new (string[] Args, string Said)[]
        {
            ([RegisterVerb.Stop, BreakoutRule.Name, "--evidence", WhyDipStopped], "'breakout' names no strategy this can stop, which is dip: no step closes another's open trades, so nothing was retired."),
            ([RegisterVerb.Stop, "Short-term dip", "--evidence", WhyDipStopped], "'Short-term dip' names no strategy this can stop"),
            ([RegisterVerb.Stop, DipRule.Name, "--evidence", " "], "'--evidence' was given a blank value"),
        }.Select((one, at) => (one, at)))
        {
            var (code, refused) = await RegisterVerbAt(store, DipStoppedAt.AddMinutes(-10 + at), args);

            Assert.NotEqual(0, code);
            Assert.Contains(expected, refused, StringComparison.Ordinal);
        }

        Assert.StartsWith(
            "'dip' is not stopped on no evidence",
            (await new CandidateRegistrar(FixedClock.At(DipStoppedAt.AddMinutes(-6), SessionZones.UnitedStates), store.DatabaseFile).StopAsync(DipRule.Name, " ", "no-evidence")).Detail,
            StringComparison.Ordinal);
        Assert.NotEqual(0, (await RegisterVerbAt(store, DipStoppedAt.AddMinutes(-5), RegisterVerb.Stop, DipRule.Name)).Code);
        Assert.Equal(before.Count, (await RegisterOf(store)).Count);
        Assert.Empty(PaperReads.StoppedIn(store.DatabaseFile, DipStoppedAt));

        var (done, said) = await RegisterVerbAt(store, DipStoppedAt, RegisterVerb.Stop, DipRule.Name, "--evidence", WhyDipStopped);

        Assert.True(done == 0, said);
        Assert.Contains("stopped 'dip': retired 14 at one instant: ", said, StringComparison.Ordinal);

        var after = await RegisterOf(store);
        var added = after.Skip(before.Count).ToArray();

        // One retirement a rule, all at the one instant and each saying why; every other rule stands as it did.
        Assert.Equal(before, after.Take(before.Count));
        Assert.Equal(dips, added.Select(row => row.Retires!).Order(StringComparer.Ordinal));
        Assert.All(added, row => Assert.Equal((CandidateFamily.Retired, DipStoppedAt, "stopped: " + WhyDipStopped), (row.Event, row.RegisteredAt, row.Evidence)));
        Assert.Equal(
            standing.Where(row => !dips.Contains(row.Candidate)).Select(row => row.Id),
            CandidateFamily.Standing(after, DipStoppedAt).Select(row => row.Id));

        // Stopped from that instant and not a second before it, read off the rows and off the store alike.
        Assert.Empty(StoppedStrategies.In(after, DipStoppedAt.AddSeconds(-1)));
        Assert.Equal(TheDipStopped, StoppedStrategies.In(after, DipStoppedAt));
        Assert.Empty(PaperReads.StoppedIn(store.DatabaseFile, DipStoppedAt.AddSeconds(-1)));
        Assert.Equal(TheDipStopped, PaperReads.StoppedIn(store.DatabaseFile, DipStoppedAt.AddDays(30)));

        // The command's own row on the run log says it, and a second stop finds nothing to stop.
        Assert.StartsWith("stopped 'dip': retired 14 at one instant: ", FamilyRows(store, "SELECT detail FROM run_log WHERE stage = 'candidate-register' AND outcome = 'retired' ORDER BY rowid DESC LIMIT 1;").Single(), StringComparison.Ordinal);

        var (again, nothing) = await RegisterVerbAt(store, DipStoppedAt.AddMinutes(1), RegisterVerb.Stop, DipRule.Name, "--evidence", WhyDipStopped);

        Assert.NotEqual(0, again);
        Assert.Contains("no rule of 'dip' stands registered, so there is nothing to stop", nothing, StringComparison.Ordinal);

        // A rule of it frozen again on one index starts it from that instant, and it stays stopped at every instant before.
        var (code2, frozen) = await RegisterVerbAt(store, DipStoppedAt.AddDays(40), Arguments(DipRegisterLines()[1])[1..]);

        Assert.True(code2 == 0, frozen);
        Assert.Empty(PaperReads.StoppedIn(store.DatabaseFile, DipStoppedAt.AddDays(40)));
        Assert.Equal(TheDipStopped, PaperReads.StoppedIn(store.DatabaseFile, DipStoppedAt.AddDays(39)));
    }

    // A retirement that states another reason stops nothing, however many rules of a strategy it takes away; and the word a stop
    // opens with is read at the opening alone.
    [Fact]
    public void ARetirementForAnotherReasonStopsNoStrategy()
    {
        static RegisterRow Row(long id, string named, string? retires, string? evidence, DateTimeOffset at) =>
            new(id, named, "the rule", "the test", "dip-400", "{}", "v", retires is null ? CandidateFamily.Registered : CandidateFamily.Retired, retires, at, evidence);

        var registered = Row(1, "the live S&P 400 dip rule", null, null, DipFrozenAt);

        Assert.Empty(StoppedStrategies.In([registered, Row(2, registered.Candidate, registered.Candidate, "retired: replaced", DipStoppedAt)], DipStoppedAt));
        Assert.Empty(StoppedStrategies.In([registered, Row(2, registered.Candidate, registered.Candidate, "never stopped: replaced", DipStoppedAt)], DipStoppedAt));
        Assert.Equal(TheDipStopped, StoppedStrategies.In([registered, Row(2, registered.Candidate, registered.Candidate, "stopped: by the operator", DipStoppedAt)], DipStoppedAt));

        // Each strategy's rules are told by their evaluators, on every index, and no evaluator is of none but those registered
        // before the strategies were.
        Assert.Equal(["dip-400", "dip-500", "dip-600"], StoppedStrategies.EvaluatorsOf(DipRule.Name).Order(StringComparer.Ordinal));
        Assert.Equal(DriftRule.Name, StoppedStrategies.StrategyOf("drift"));
        Assert.Equal(QualityRule.Name, StoppedStrategies.StrategyOf("quality-600"));
        Assert.Null(StoppedStrategies.StrategyOf("no such evaluator"));
    }

    [Fact]
    public void AStoppedStrategysTradesAreSoldFromTheFirstOpenAfterItsStop()
    {
        var newYork = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

        DateOnly? Closes(int year, int month, int day, int hour, int minute, int second = 0) =>
            DipClosing.ClosesAt(new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero), newYork);

        var monday = new DateOnly(2026, 12, 28);

        // Sunday at 1 pm, and Monday at 8 am, an hour and a half before it opens at 9:30: Monday's open, 14:30 in UTC.
        Assert.Equal(monday, Closes(2026, 12, 27, 18, 0));
        Assert.Equal(monday, Closes(2026, 12, 28, 13, 0));
        Assert.Equal(monday, Closes(2026, 12, 28, 14, 29, 59));

        // As it opens and later that day: Tuesday's.
        Assert.Equal(monday.AddDays(1), Closes(2026, 12, 28, 14, 30));
        Assert.Equal(monday.AddDays(1), Closes(2026, 12, 28, 20, 0));

        // Christmas Eve's afternoon, after that day's early close: past Christmas Day and the weekend to Monday.
        Assert.Equal(monday, Closes(2026, 12, 24, 20, 0));

        // Just after midnight in UTC, still Sunday evening in New York.
        Assert.Equal(monday, Closes(2026, 12, 28, 0, 30));

        // In summer the open stands an hour earlier in UTC.
        Assert.Equal(new DateOnly(2026, 7, 6), Closes(2026, 7, 6, 13, 29));
        Assert.Equal(new DateOnly(2026, 7, 7), Closes(2026, 7, 6, 13, 30));

        // Past the last day the exchange's closures are known to, none.
        Assert.Null(DipClosing.ClosesAt(new DateTimeOffset(ExchangeClosures.CoveredThrough.ToDateTime(new TimeOnly(20, 0)), TimeSpan.Zero), newYork));
    }

    // An order of the constructed dips: at a level within its window, or at the next open where none is given; its stop four
    // typical days of a dollar under the buy; held ten sessions at most.
    static PlanOrder StoppedOrder(double? level, int window) =>
        new("a constructed plan", level is null ? PlanPoints.NextOpen : "0.52 typical days under the close", level, level is null ? 0 : window, PlanPoints.TypicalStop(4), 113.52, null, 1, null, [], null, null, 10);

    static void StoreDip(TemporaryStore store, string rule, string index, string ticker, string picked, decimal entry, decimal stop, PlanOrder? plan, string? boughtOn = null, decimal? fill = null) =>
        store.Execute(FormattableString.Invariant(
            $"INSERT INTO dip_trade (rule, index_code, ticker, session_date, place, entry, stop, time_limit, exit_average, risk_moves, bought_on, fill, end_reason, plan) VALUES ('{rule.Replace("'", "''", StringComparison.Ordinal)}', '{index}', '{ticker}', '{picked}', 1, '{entry}', '{stop}', 10, 5, 4.0, {(boughtOn is null ? "NULL" : $"'{boughtOn}'")}, {(fill is null ? "NULL" : $"'{fill}'")}, 'open', {(plan is null ? "NULL" : $"'{plan.Json().Replace("'", "''", StringComparison.Ordinal)}'")});"));

    static void StoreSession(TemporaryStore store, string ticker, string session, decimal open, decimal close) =>
        store.Execute(FormattableString.Invariant(
            $"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('{ticker}', '{session}', '{open}', '{Math.Max(open, close) + 1m}', '{Math.Min(open, close) - 1m}', '{close}', 1000000, 'test', '{session}T21:00:00Z', '{close}');"));

    static string DipRowOf(TemporaryStore store, string rule, string index, string ticker) =>
        FamilyRows(store, $"SELECT bought_on, fill, ended_on, sale, end_reason, sessions FROM dip_trade WHERE rule = '{rule.Replace("'", "''", StringComparison.Ordinal)}' AND index_code = '{index}' AND ticker = '{ticker}';").Single();

    static (double Result, double Cost) DipMoneyOf(TemporaryStore store, string rule, string index, string ticker) =>
        FamilyRows(store, $"SELECT result, cost FROM dip_trade WHERE rule = '{rule.Replace("'", "''", StringComparison.Ordinal)}' AND index_code = '{index}' AND ticker = '{ticker}';").Single().Split('|') is [var result, var cost]
            ? (double.Parse(result, CultureInfo.InvariantCulture), double.Parse(cost, CultureInfo.InvariantCulture))
            : throw new InvalidOperationException("No such trade.");

    static readonly DateTimeOffset StoppedOnSunday = new(2026, 10, 4, 18, 0, 0, TimeSpan.Zero);

    static FixedClock AtTheNightOf(int day) => FixedClock.At(new DateTimeOffset(2026, 10, day, 23, 40, 0, TimeSpan.Zero), SessionZones.UnitedStates);

    // The constructed S&P 400 of the dip's tests to Friday 2 Oct 2026, each stock closing at 119.52 on Monday 28 Sep and opening
    // at 119.68 on the Tuesday, trading down to 118.68 that day; the dip stopped on the Sunday. Every price beneath is worked by
    // hand from there. DN goes on rising 0.16 a session to 120.16 on the Friday.
    static async Task<(TemporaryStore Store, string[] Rules)> DipsHeldAtTheirStop()
    {
        var (store, rules) = await FrozenDipStore(0.45);
        var atLevel = StoppedOrder(119.00, 5);

        // Bought at its level of 119.00 on the Tuesday and held, under the live rule and, the same stock, on the S&P 500.
        StoreDip(store, rules[0], "MID", "DN", "2026-09-28", 119.52m, 113.52m, atLevel);
        StoreDip(store, "the live S&P 500 dip rule", "GSPC", "DN", "2026-09-28", 119.52m, 113.52m, atLevel);

        // The same buy, half of it sold a quarter of its $4 risk over the buy: Thursday closes at 120.00, so half sells at
        // Friday's open of 120.16.
        StoreDip(store, rules[1], "MID", "DN", "2026-09-28", 119.52m, 113.52m, atLevel with { TakeProfit = 0.25, Placing = TakeProfitPlacing.Risk, Half = true });

        // Waiting at 110.00 for twenty sessions, which DN never trades near; and picked on Friday's own night to buy at Monday's
        // open.
        StoreDip(store, rules[2], "MID", "DN", "2026-09-28", 119.52m, 113.52m, StoppedOrder(110.00, 20));
        StoreDip(store, rules[0], "MID", "DA", "2026-10-02", 111.84m, 107.84m, StoppedOrder(null, 0));

        // DH falls 5 a session from Thursday on: it closes at 114.84, under its stop of 115.00, and its plan sold it at Friday's
        // open of 109.84, which no night stored.
        StoreDip(store, rules[0], "MID", "DH", "2026-09-28", 119.52m, 113.52m, atLevel);

        // DE falls 2 a session and holds over its stop. DF, bought at Tuesday's open by a rule stating no plan.
        StoreDip(store, rules[0], "MID", "DE", "2026-09-28", 119.52m, 113.52m, atLevel);
        StoreDip(store, rules[3], "MID", "DF", "2026-09-28", 119.52m, 113.52m, null, "2026-09-29", 119.68m);

        var (code, said) = await RegisterVerbAt(store, StoppedOnSunday, RegisterVerb.Stop, DipRule.Name, "--evidence", WhyDipStopped);

        Assert.True(code == 0, said);

        return (store, rules);
    }

    [Fact]
    public async Task EveryTradeAndOrderOfAStoppedDipIsClosedAtTheFirstOpenAfterItsStopWorkedByHand()
    {
        var (store, rules) = await DipsHeldAtTheirStop();

        using (store)
        {
            var before = FamilyRows(store, "SELECT * FROM dip_trade ORDER BY rule, index_code, ticker;");

            // The night of the Friday run again after the stop: its open has not come, so nothing moves and no row is written.
            Assert.Equal(DipClosed.Nothing, await new DipClosing(AtTheNightOf(4), store.DatabaseFile).RunAsync("friday-again"));
            Assert.Equal(before, FamilyRows(store, "SELECT * FROM dip_trade ORDER BY rule, index_code, ticker;"));
            Assert.Empty(FamilyRows(store, $"SELECT detail FROM run_log WHERE stage = '{DipClosing.Stage}';"));

            // Monday: DN opens at 121.00, DF at 118.00 and DA at 112.00; DE holds no bar that day.
            StoreSession(store, "DN", "2026-10-05", 121.00m, 121.50m);
            StoreSession(store, "DF", "2026-10-05", 118.00m, 117.00m);
            StoreSession(store, "DA", "2026-10-05", 112.00m, 113.00m);
            StoreSession(store, "DH", "2026-10-05", 100.00m, 101.00m);

            // The night DN's company was valued at $3 billion, which its trade's cost is read at.
            store.Execute("INSERT INTO member_reading (index_code, session_date, ticker, close, company_value) VALUES ('GSPC', '2026-09-28', 'DN', '119.52', '3000000000');");

            var closed = await new DipClosing(AtTheNightOf(5), store.DatabaseFile).RunAsync("monday");

            Assert.Equal(new DipClosed(new DateOnly(2026, 10, 5), Sold: 4, Cancelled: 2, Ended: 1, Held: 1), closed);

            // Held Tuesday to Friday, four sessions, and sold at 121.00: $2.00 on the $6.00 its pick risked. Its round trip costs
            // half the spread of its value and price at each end: 0.129 per cent with no value on file, 0.072 at $3 billion.
            Assert.Equal("2026-09-29|119|2026-10-05|121|limit|4", DipRowOf(store, rules[0], "MID", "DN"));
            Assert.Equal(2.0 / 6, DipMoneyOf(store, rules[0], "MID", "DN").Result, 9);
            Assert.Equal(0.129 / 200 * (119.00 + 121.00) / 6, DipMoneyOf(store, rules[0], "MID", "DN").Cost, 9);
            Assert.Equal("2026-09-29|119|2026-10-05|121|limit|4", DipRowOf(store, "the live S&P 500 dip rule", "GSPC", "DN"));
            Assert.Equal(0.072 / 200 * (119.00 + 121.00) / 6, DipMoneyOf(store, "the live S&P 500 dip rule", "GSPC", "DN").Cost, 9);

            // Half at 120.16 and half at 121.00 came to 120.58 a share, $1.58 on the same $6.00.
            Assert.Equal("2026-09-29|119|2026-10-05|120.580|limit|4", DipRowOf(store, rules[1], "MID", "DN"));
            Assert.Equal(1.58 / 6, DipMoneyOf(store, rules[1], "MID", "DN").Result, 9);

            // The two orders cancelled that session, never bought, with nothing made or lost.
            Assert.Equal("null|null|2026-10-05|null|limit|0", DipRowOf(store, rules[2], "MID", "DN"));
            Assert.Equal("null|null|2026-10-05|null|limit|0", DipRowOf(store, rules[0], "MID", "DA"));
            Assert.Equal(["null|null", "null|null"], FamilyRows(store, "SELECT result, cost FROM dip_trade WHERE bought_on IS NULL AND ended_on IS NOT NULL;"));

            // DH ended as its own plan ended it, at Friday's open and not at Monday's 100.00: held three sessions, $9.16 lost.
            Assert.Equal("2026-09-29|119|2026-10-02|109.84|stop|3", DipRowOf(store, rules[0], "MID", "DH"));
            Assert.Equal((109.84 - 119.00) / 6, DipMoneyOf(store, rules[0], "MID", "DH").Result, 9);

            // The one with no plan by the buy its own step stored: 118.00 against 119.68.
            Assert.Equal("2026-09-29|119.68|2026-10-05|118|limit|4", DipRowOf(store, rules[3], "MID", "DF"));
            Assert.Equal((118.00 - 119.68) / 6, DipMoneyOf(store, rules[3], "MID", "DF").Result, 9);

            // DE is held still, and the night says so.
            Assert.Equal(["open|null|null"], FamilyRows(store, "SELECT end_reason, ended_on, sale FROM dip_trade WHERE ticker = 'DE';"));
            Assert.Equal(
                ["ok|7|stopped by the operator: 4 trade(s) sold at the first open from 2026-10-05, 2 waiting order(s) cancelled, 1 already ended by their own plans, 1 still held with no open stored since"],
                FamilyRows(store, $"SELECT outcome, rows_written, detail FROM run_log WHERE stage = '{DipClosing.Stage}';"));

            // Tuesday stores a bar of DE opening at 117.00, and the night sells it there, four of its sessions held.
            StoreSession(store, "DE", "2026-10-06", 117.00m, 116.00m);

            Assert.Equal(new DipClosed(new DateOnly(2026, 10, 5), Sold: 1, Cancelled: 0, Ended: 0, Held: 0), await new DipClosing(AtTheNightOf(6), store.DatabaseFile).RunAsync("tuesday"));
            Assert.Equal("2026-09-29|119|2026-10-06|117|limit|4", DipRowOf(store, rules[0], "MID", "DE"));
            Assert.Equal(-2.0 / 6, DipMoneyOf(store, rules[0], "MID", "DE").Result, 9);

            // Nothing is left, so the nights after it do nothing and write no row.
            var ended = FamilyRows(store, "SELECT * FROM dip_trade ORDER BY rule, index_code, ticker;");

            Assert.Empty(FamilyRows(store, "SELECT rule FROM dip_trade WHERE end_reason = 'open';"));
            Assert.Equal(DipClosed.Nothing, await new DipClosing(AtTheNightOf(7), store.DatabaseFile).RunAsync("wednesday"));
            Assert.Equal(ended, FamilyRows(store, "SELECT * FROM dip_trade ORDER BY rule, index_code, ticker;"));
            Assert.Equal(["2"], FamilyRows(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{DipClosing.Stage}';"));
        }
    }

    // A failure closes nothing, is named on the run log and never thrown, and the next night closes every trade at the price the
    // failed one would have; and a dip no one stopped is not touched.
    [Fact]
    public async Task AFailedClosingOfAStoppedDipLeavesEveryTradeAsItStoodAndTheNextNightClosesThemAtTheSameOpen()
    {
        var (store, rules) = await DipsHeldAtTheirStop();

        using (store)
        {
            StoreSession(store, "DN", "2026-10-05", 121.00m, 121.50m);
            store.Execute("UPDATE bar SET open = 'unreadable' WHERE ticker = 'DF' AND session_date = '2026-10-01';");

            var before = FamilyRows(store, "SELECT * FROM dip_trade ORDER BY rule, index_code, ticker;");
            var failed = await new DipClosing(AtTheNightOf(5), store.DatabaseFile).RunAsync("monday");

            Assert.NotNull(failed.Fault);
            Assert.Equal(before, FamilyRows(store, "SELECT * FROM dip_trade ORDER BY rule, index_code, ticker;"));
            Assert.StartsWith(
                "not computed|0|stopped by the operator: its open trades are not closed tonight, ",
                FamilyRows(store, $"SELECT outcome, rows_written, detail FROM run_log WHERE stage = '{DipClosing.Stage}';").Single(),
                StringComparison.Ordinal);

            store.Execute("UPDATE bar SET open = '118.34' WHERE ticker = 'DF' AND session_date = '2026-10-01';");
            StoreSession(store, "DN", "2026-10-06", 130.00m, 131.00m);

            Assert.Null((await new DipClosing(AtTheNightOf(6), store.DatabaseFile).RunAsync("tuesday")).Fault);
            Assert.Equal("2026-09-29|119|2026-10-05|121|limit|4", DipRowOf(store, rules[0], "MID", "DN"));
        }

        var (running, _) = await FrozenDipStore(0.45);

        using (running)
        {
            StoreDip(running, "the live S&P 400 dip rule", "MID", "DN", "2026-09-28", 119.52m, 113.52m, StoppedOrder(119.00, 5));
            StoreSession(running, "DN", "2026-10-05", 121.00m, 121.50m);

            Assert.Equal(DipClosed.Nothing, await new DipClosing(AtTheNightOf(5), running.DatabaseFile).RunAsync("monday"));
            Assert.Equal(["open"], FamilyRows(running, "SELECT end_reason FROM dip_trade;"));
        }
    }

    // The S&P 500's live dip and one version of it registered on the Sunday before the fixture's night, and one trade each holds
    // of KEYS from the Thursday, bought at the Friday's open; and the same rules retired on the morning of the night, before the
    // exchange opened, as the stop retires them.
    static readonly (long Id, string Candidate)[] FixtureDips = [(1, "the live S&P 500 dip rule"), (2, "the S&P 500 dip rule at a stop of 4")];

    static void DipsRunning(TemporaryStore migrated)
    {
        var evaluator = new DipCandidate(MarketCloses.Index);

        foreach (var (id, candidate) in FixtureDips)
        {
            var parameters = CandidateEvaluator.Write(new Dictionary<string, double>
            {
                [DipCandidate.DropParameter] = -3,
                [DipCandidate.TrendParameter] = 50,
                [DipCandidate.SellParameter] = DipRule.RsiExit,
                [DipCandidate.LimitParameter] = 10,
                [DipCandidate.StopParameter] = id == 1 ? 3 : 4,
                [DipCandidate.MarketParameter] = 0,
                [DipCandidate.VolumeParameter] = 0,
            });

            migrated.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES " +
                $"({id}, '{candidate}', 'rule', 'test', '{evaluator.Name}', '{parameters}', '{evaluator.Version}', '{CandidateFamily.Registered}', NULL, '2026-09-06T12:00:00Z', NULL);");
        }
    }

    static void DipsRetired(TemporaryStore store, string at)
    {
        foreach (var (id, candidate) in FixtureDips)
        {
            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) " +
                $"SELECT {id + 10}, candidate, rule, test, evaluator, parameters, evaluator_version, '{CandidateFamily.Retired}', candidate, '{at}', 'stopped: {WhyDipStopped.Replace("'", "''", StringComparison.Ordinal)}' FROM candidate_register WHERE id = {id} AND candidate = '{candidate}';");
        }
    }

    // Every row of every table as the readers of the pages and the accounts read it with the dip left out, each without the
    // numbers a store gives its rows in turn; and the run log by its steps and how each ended, since a step counts what it did in
    // words of its own.
    static IReadOnlyDictionary<string, string[]> WithoutTheDip(TemporaryStore store)
    {
        using var held = StoppedStrategies.Use(TheDipStopped);
        using var connection = OpenedWithoutTheStopped(store);

        IReadOnlyList<string> Column(string sql)
        {
            using var command = connection.CreateCommand();

            command.CommandText = sql;

            using var reader = command.ExecuteReader();
            var rows = new List<string>();

            while (reader.Read())
            {
                rows.Add(string.Join("|", Enumerable.Range(0, reader.FieldCount)
                    .Where(at => reader.GetName(at) is not ("rowid" or "id"))
                    .Select(at => reader.IsDBNull(at) ? "null" : Convert.ToString(reader.GetValue(at), CultureInfo.InvariantCulture))));
            }

            return rows;
        }

        return Column("SELECT name FROM main.sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;")
            .ToDictionary(
                table => table,
                table => Column(table == "run_log" ? "SELECT stage, outcome FROM run_log;" : $"SELECT * FROM {table};").Order(StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);
    }

    static SqliteConnection OpenedWithoutTheStopped(TemporaryStore store)
    {
        var connection = new SqliteConnection(PaperReads.OpenedBy(StoreConnection.For(store.DatabaseFile)));

        connection.Open();
        PaperReads.LeaveOut(connection, store.DatabaseFile);

        return connection;
    }

    [Fact]
    public async Task AWholeNightWithTheDipStoppedClosesItsTradeAndWritesNoRowOfItAndEveryOtherRowTheSame()
    {
        var (running, ran, output, error) = await FixtureReplay.NightAsync(before: DipsRunning);

        using (running)
        {
            Assert.True(ran == 0, output + error);
            Assert.Equal(["1"], FamilyRows(running, "SELECT COUNT(*) FROM dip_night WHERE index_code = 'GSPC';"));
            Assert.Contains(" dip list", output, StringComparison.Ordinal);

            // KEYS as the fixture's year has it, bought at Friday's open and opening on the Tuesday of the night, Monday a holiday.
            var opens = FamilyRows(running, "SELECT session_date, open, close FROM bar WHERE ticker = 'KEYS' AND session_date IN ('2026-09-03', '2026-09-04', '2026-09-08') ORDER BY session_date;").Select(row => row.Split('|')).ToArray();

            Assert.Equal(["2026-09-03", "2026-09-04", "2026-09-08"], opens.Select(row => row[0]));

            decimal At(int day, int column) => decimal.Parse(opens[day][column], CultureInfo.InvariantCulture);

            void Held(TemporaryStore store)
            {
                DipsRunning(store);
                StoreDip(store, FixtureDips[0].Candidate, "GSPC", "KEYS", "2026-09-03", At(0, 2), At(0, 2) - 5m, null, "2026-09-04", At(1, 1));
                StoreDip(store, FixtureDips[1].Candidate, "GSPC", "KEYS", "2026-09-03", At(0, 2), At(0, 2) - 5m, null);
            }

            var (stopped, code, said, wrong) = await FixtureReplay.NightAsync(before: store =>
            {
                Held(store);
                DipsRetired(store, "2026-09-08T12:00:00Z");
            });

            using (stopped)
            {
                Assert.True(code == 0, said + wrong);

                // The trade sold at Tuesday's open and the order cancelled, said once, and no list, answer or night of the dip.
                Assert.Equal(
                    [$"2026-09-04|{opens[1][1]}|2026-09-08|{opens[2][1]}|limit|1", "null|null|2026-09-08|null|limit|0"],
                    FixtureDips.Select(dip => DipRowOf(stopped, dip.Candidate, "GSPC", "KEYS")));
                Assert.Contains("; stopped by the operator: 1 trade(s) sold at the first open from 2026-09-08, 1 waiting order(s) cancelled", said, StringComparison.Ordinal);
                Assert.DoesNotContain(" dip list", said, StringComparison.Ordinal);
                Assert.Equal(["0|0|0"], FamilyRows(stopped, "SELECT (SELECT COUNT(*) FROM dip_night), (SELECT COUNT(*) FROM dip_result), (SELECT COUNT(*) FROM dip_pick);"));
                Assert.Equal(["0"], FamilyRows(stopped, "SELECT COUNT(*) FROM setup_night WHERE family = 'dip';"));

                // Every other row of every table is the running night's.
                var (with, without) = (WithoutTheDip(running), WithoutTheDip(stopped));

                Assert.True(with.Count > 200, $"{with.Count} tables read, expected over 200.");
                Assert.Equal(with.Keys, without.Keys);
                Assert.True(with.Count(table => table.Value.Length > 0) > 25, "The night fills more tables than that.");

                foreach (var (table, rows) in with)
                {
                    Assert.True(rows.SequenceEqual(without[table]), $"{table} differs: {rows.Except(without[table]).FirstOrDefault()} against {without[table].Except(rows).FirstOrDefault()}");
                }
            }

            // A night run again for an earlier session after the stop, its rules standing on that night: the run holds the stop from
            // its own start, so the night works nothing of the dip, and the trade waits for the night that stores the first open.
            using var held = StoppedStrategies.Use(TheDipStopped);
            var (again, exit, told, failed) = await FixtureReplay.NightAsync(before: Held);

            using (again)
            {
                Assert.True(exit == 0, told + failed);
                Assert.Equal(["0"], FamilyRows(again, "SELECT COUNT(*) FROM dip_night;"));
                Assert.Equal(["open", "open"], FamilyRows(again, "SELECT end_reason FROM dip_trade;"));
                Assert.DoesNotContain("stopped by the operator", told, StringComparison.Ordinal);
            }
        }
    }

    // The tables no reader leaves the dip out of: the operator's own trades and presses.
    static readonly string[] ReadWithTheStopped = ["loop_decision", "promotion_press", "taken_record", "taken_trade"];

    [Fact]
    public async Task EveryTableThatHoldsAStoppedStrategysRowsIsReadWithoutThemAndTheStoreKeepsThemAll()
    {
        using var store = await RegisterWithEveryDip();

        StoreDip(store, "the live S&P 400 dip rule", "MID", "DN", "2026-09-28", 119.52m, 113.52m, null);
        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('night', 'dip-family', '2026-12-23T00:00:00Z', '2026-12-23T00:01:00Z', 'ok', 1, 0, 0, '0', '1 on the list'), ('night', 'fills', '2026-12-23T00:00:00Z', '2026-12-23T00:01:00Z', 'ok', 1, 0, 0, '0', '1 fill');");
        store.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES " +
            $"('changes', '2026-12-23', '{OrderChanges.NewOrders}', 0, 'GSPC', 'Short-term dip on the S&P 500', 'AFL', 'Buy AFL', 0, '2026-12-23T02:00:00Z', '{{}}')," +
            $"('changes', '2026-12-23', '{OrderChanges.NewOrders}', 1, 'GSPC', 'Breakout on the S&P 500', 'CB', 'Buy CB', 0, '2026-12-23T02:00:00Z', '{{}}');");

        var (code, said) = await RegisterVerbAt(store, DipStoppedAt, RegisterVerb.Stop, DipRule.Name, "--evidence", WhyDipStopped);

        Assert.True(code == 0, said);

        static string Read(SqliteConnection connection, string sql)
        {
            using var command = connection.CreateCommand();

            command.CommandText = sql;

            return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!;
        }

        const string Dips = "SELECT (SELECT COUNT(*) FROM candidate_register WHERE evaluator LIKE 'dip-%') || ' ' || (SELECT COUNT(*) FROM dip_trade) || ' ' || (SELECT COUNT(*) FROM run_log WHERE stage = 'dip-family') || ' ' || (SELECT COUNT(*) FROM order_change WHERE who LIKE 'Short-term dip%');";
        const string Others = "SELECT (SELECT COUNT(*) FROM candidate_register WHERE evaluator NOT LIKE 'dip-%') || ' ' || (SELECT COUNT(*) FROM run_log WHERE stage = 'fills') || ' ' || (SELECT COUNT(*) FROM order_change WHERE who = 'Breakout on the S&P 500');";

        // Held by nobody the readers read every row, the stop's own retirements among them.
        using (var whole = OpenedWithoutTheStopped(store))
        {
            Assert.Equal("28 1 1 1", Read(whole, Dips));
        }

        string others;

        using (StoppedStrategies.Use(TheDipStopped))
        {
            using var reader = OpenedWithoutTheStopped(store);

            Assert.Equal("0 0 0 0", Read(reader, Dips));

            others = Read(reader, Others);

            // Every table of the schema that names a strategy a row of its own is of, by its family, its evaluator or whose order it
            // is, or that the dip's own step writes, is read without it; and a table naming one in another column is one of these.
            using var command = reader.CreateCommand();

            command.CommandText = "SELECT held.name, own.name FROM pragma_table_list held JOIN pragma_table_info(held.name, 'main') own WHERE held.schema = 'main' AND held.type = 'table' AND held.name NOT LIKE 'sqlite_%';";

            var columns = new List<(string Table, string Column)>();

            using (var read = command.ExecuteReader())
            {
                while (read.Read())
                {
                    columns.Add((read.GetString(0), read.GetString(1)));
                }
            }

            var naming = columns.Where(one => one.Column is "family" or "evaluator" or "who" || one.Table.StartsWith("dip_", StringComparison.Ordinal)).Select(one => one.Table).Append("trade_fill").Append("run_log").Distinct().ToArray();

            command.CommandText = $"SELECT group_concat(name, ' ') FROM (SELECT name FROM temp.sqlite_master WHERE type = 'view' AND name <> '{PaperReads.LeftOut}' ORDER BY name);";

            var hidden = Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!.Split(' ');

            Assert.True(hidden.Length > 70, $"{hidden.Length} tables read without the dip, expected over 70.");
            Assert.Equal(naming.Except(ReadWithTheStopped).Order(StringComparer.Ordinal), hidden);
            Assert.Equal(ReadWithTheStopped, naming.Intersect(ReadWithTheStopped).Order(StringComparer.Ordinal));
            Assert.Equal(
                ["family_night"],
                columns.Where(one => Regex.IsMatch(one.Column, "famil|strateg")).Select(one => one.Table).Distinct().Except(naming).Order(StringComparer.Ordinal));

            // Whatever writes opens the store by its own text and is never handed a connection that leaves rows out.
            using var writer = new SqliteConnection(StoreConnection.For(store.DatabaseFile));

            writer.Open();

            Assert.Equal("28 1 1 1", Read(writer, Dips));
            Assert.Equal(others, Read(writer, Others));

            // The read surface and the accounts' reader both answer without it.
            var surface = new Api.Reading.ReadApi(store.DatabaseFile, FixedClock.At(DipStoppedAt.AddDays(1), SessionZones.UnitedStates));

            Assert.Equal(TheDipStopped, surface.Stopped());
            Assert.DoesNotContain(await surface.RegisteredCandidatesAsync(), row => row.Evaluator.StartsWith("dip-", StringComparison.Ordinal));
        }

        // Let go, the next connection reads the whole store again.
        using (var whole = OpenedWithoutTheStopped(store))
        {
            Assert.Equal("28 1 1 1", Read(whole, Dips));
            Assert.Equal(others, Read(whole, Others));
        }
    }

    // A write of the read surface's into a table read without the stopped strategies names the store's own table, since a write into
    // the name alone would meet the reader's view.
    [Fact]
    public void EveryWriteOfTheReadSurfacesIntoATableReadWithoutTheStoppedNamesTheStoresOwn()
    {
        using var store = new TemporaryStore().Migrated();
        using var held = StoppedStrategies.Use(TheDipStopped);
        using var reader = OpenedWithoutTheStopped(store);
        using var command = reader.CreateCommand();

        command.CommandText = "SELECT group_concat(name, ' ') FROM temp.sqlite_master WHERE type = 'view';";

        var hidden = Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!.Split(' ').ToHashSet(StringComparer.Ordinal);
        var written = new Regex(@"\b(?:INSERT(?:\s+OR\s+\w+)?\s+INTO|REPLACE\s+INTO|UPDATE|DELETE\s+FROM)\s+(?<table>(?:main\.)?[a-z_]+)\b");

        string[] Unnamed(string source) =>
            [.. written.Matches(source).Select(match => match.Groups["table"].Value).Where(table => hidden.Contains(table))];

        string[] sources =
        [
            .. Directory.EnumerateFiles(Path.Combine(Repository.Root, "src", "EquityBrief.Api"), "*.cs", SearchOption.AllDirectories),
            .. Directory.EnumerateFiles(Path.Combine(Repository.Root, "src", "EquityBrief.Data"), "PaperReads*.cs"),
        ];
        var own = sources.Where(path => !Regex.IsMatch(path, @"[\\/](?:obj|bin)[\\/]")).Select(File.ReadAllText).ToArray();

        Assert.True(own.Sum(source => written.Matches(source).Count) >= 14, "The read surface writes more tables than that.");
        Assert.Contains(own, source => source.Contains("INSERT INTO main.run_log (", StringComparison.Ordinal));
        Assert.Empty(own.SelectMany(Unnamed));

        // The scan is shown to find a write into the name alone, and passes one naming the store's.
        Assert.Equal(["run_log"], Unnamed("INSERT INTO run_log (run_id) VALUES (1);"));
        Assert.Equal(["order_change"], Unnamed("DELETE FROM order_change WHERE run_id = $run;"));
        Assert.Empty(Unnamed("INSERT INTO main.run_log (run_id) VALUES (1);"));
    }

    // Every list the loop, the pages and the idea box read leaves the dip out while it is stopped, in its own order, and holds it
    // again once nothing holds the stop; and the box's question is the one it asked before to the letter while none is stopped.
    [Fact]
    public async Task EveryListOfStrategiesLeavesAStoppedOneOutAndTheIdeaBoxAsksForItNoMore()
    {
        string[] loop = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, ImprovingRule.Name, DipRule.Name, HeavyweightRule.Name, QualityRule.Name];

        Assert.Equal(loop, LoopDecisions.LoopFamilies);
        Assert.Equal("a2ca2b7e495a", IdeaBoxPrompt.Version);
        Assert.Contains("the pullback, the breakout, the drift or the dip, and the index", IdeaBoxPrompt.Instruction, StringComparison.Ordinal);

        var ofTheDip = Boxed.Replace("\"pullback\"", "\"dip\"", StringComparison.Ordinal);

        Assert.NotNull(IdeaBoxPrompt.Read(ofTheDip, "stop").Line);

        using (StoppedStrategies.Use(TheDipStopped))
        {
            Assert.True(StoppedStrategies.Is(DipRule.Name));
            Assert.False(StoppedStrategies.Is(BreakoutRule.Name));
            Assert.False(StoppedStrategies.Is(null));
            Assert.Equal(loop.Where(name => name != DipRule.Name), LoopDecisions.LoopFamilies);
            Assert.DoesNotContain(DipRule.Name, LoopDecisions.Families);
            Assert.Equal(6, LoopDecisions.Families.Count);
            Assert.Equal((5, 7), (LoopDecisions.LoopOrderOf(HeavyweightRule.Name), LoopDecisions.LoopOrderOf(DipRule.Name)));
            Assert.Equal(LoopDecisions.LoopFamilies, Web.App.SinglePageApp.LoopFamilies);
            Assert.DoesNotContain(DipRule.Name, Api.Reading.PicksScreen.Tabled(Web.App.Universes.Mid));
            Assert.Equal([SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name], StoppedStrategies.Running(PlanPoints.Families));
            Assert.Equal("[\"pullback\",\"breakout\",\"drift\"]", StoppedStrategies.RunningJson(PlanPoints.Families));
            Assert.Equal("[\"dip\"]", StoppedStrategies.NamesJson);
            Assert.DoesNotContain(StoppedStrategies.Running(SetupFamilies.OnEveryIndex.Append(SetupFamilies.Dips)), family => family.Name == DipRule.Name);

            Assert.Contains("the pullback, the breakout or the drift, and the index", IdeaBoxPrompt.Instruction, StringComparison.Ordinal);
            Assert.DoesNotContain("dip", IdeaBoxPrompt.Instruction, StringComparison.Ordinal);
            Assert.DoesNotContain("\"dip\"", IdeaBoxPrompt.Schema().ToJsonString(), StringComparison.Ordinal);
            Assert.Equal(IdeaBoxPrompt.Unknown, IdeaBoxPrompt.Read(ofTheDip, "stop").Cause);
            Assert.NotNull(IdeaBoxPrompt.Read(Boxed, "stop").Line);
        }

        Assert.Equal(loop, LoopDecisions.LoopFamilies);
        Assert.Equal("[]", StoppedStrategies.NamesJson);
        Assert.Equal("a2ca2b7e495a", IdeaBoxPrompt.Version);

        // A stop held in one piece of work is not held in another beside it.
        using var inside = new ManualResetEventSlim();
        using var looked = new ManualResetEventSlim();
        var holding = Task.Run(() =>
        {
            using var held = StoppedStrategies.Use(TheDipStopped);

            inside.Set();
            looked.Wait(TimeSpan.FromSeconds(30));

            return StoppedStrategies.Is(DipRule.Name);
        });

        inside.Wait(TimeSpan.FromSeconds(30));

        Assert.False(StoppedStrategies.Is(DipRule.Name));

        looked.Set();

        Assert.True(await holding);
    }

    // The shapes the night's steps store their words in, each before the dip was stopped, and what each says once it is.
    [Theory]
    [InlineData(
        "2 period(s) written, 0 rule(s) flagged: GSPC breakout, no period has closed with its units settled; GSPC dip, no period has closed with its units settled; GSPC drift, 1 period(s) read",
        "2 period(s) written, 0 rule(s) flagged: GSPC breakout, no period has closed with its units settled; GSPC drift, 1 period(s) read")]
    [InlineData(
        "the live S&P 500 dip rule at a fall of 3 moves, no market: 1 of 1 pick(s) matched the plan it was registered with; the live S&P 500 breakout rule: 2 of 2 pick(s) matched",
        "the live S&P 500 breakout rule: 2 of 2 pick(s) matched")]
    [InlineData(
        "breakout: 2 pick(s), 0 with a figure, the random draw's mean none; dip: 2 pick(s), 1 with a figure, the random draw's mean -0.1",
        "breakout: 2 pick(s), 0 with a figure, the random draw's mean none")]
    [InlineData(
        "27 fill(s) written, 304 selling at the next open, 0 short-term dip(s) compared with the index's other stocks and 11 waiting on their sessions",
        "27 fill(s) written, 304 selling at the next open")]
    [InlineData(
        "each line worked: GSPC dip long, 554 pick(s); MID dip long, 201 pick(s); GSPC drift long, 296 pick(s)",
        "each line worked: GSPC drift long, 296 pick(s)")]
    [InlineData(
        "14 rule(s) walked on the S&P 400: the live S&P 400 dip rule, the live S&P 400 breakout rule",
        "14 rule(s) walked on the S&P 400")]
    [InlineData("dip: 2 pick(s), 1 with a figure, the random draw's mean none", "")]
    [InlineData("stopped 'dip': retired 2 at one instant: 'the live S&P 500 dip rule'; 'the live S&P 400 dip rule'; on the evidence: the operator's order to stop Short-term dip", "")]
    [InlineData("3 picks; the price dipped under its stop; a dipole", "3 picks; the price dipped under its stop; a dipole")]
    [InlineData("{\"dip\": 3, \"words\": \"dip; dip\"}", "{\"dip\": 3, \"words\": \"dip; dip\"}")]
    [InlineData("", "")]
    public void APastNightsStoredWordsAreDrawnWithoutThePartsThatNameAStoppedStrategy(string stored, string said)
    {
        Assert.Equal(stored, StoppedStrategies.Unsaid(stored));

        using var held = StoppedStrategies.Use(TheDipStopped);

        Assert.Equal(said, StoppedStrategies.Unsaid(stored));
    }

    // Run's rows of a past night without a row whose every word is of the stopped strategy, its own step's, and its parts of the
    // others; and the night's count of its steps without the dip's.
    [Fact]
    public async Task ANightsRunLogIsDrawnWithoutAStoppedStrategysRowsAndItsStepIsCountedInNoGroup()
    {
        using var store = await RegisterWithEveryDip();

        void Ran(string stage, string detail) =>
            store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('night-1223', '{stage}', '2026-12-24T00:10:00Z', '2026-12-24T00:11:00Z', 'ok', 1, 0, 0, '0', '{detail.Replace("'", "''", StringComparison.Ordinal)}');");

        Ran("dip-family", "2 on the S&P 500 list");
        Ran("review", "dip: 2 pick(s), 1 with a figure, the random draw's mean none");
        Ran("live-alarm", "1 period(s) written, 0 rule(s) flagged: GSPC dip, none; GSPC drift, none");
        Ran("fills", "3 fill(s) written, 2 short-term dip(s) compared with the index's other stocks");

        var surface = new Api.Reading.ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 28, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var night = new DateOnly(2026, 12, 23);

        // The steps of the night that read the market and drew its lists, 22 of them with the dip's own, and how many had run.
        (int Steps, int Reached) Listing(IReadOnlyList<Api.Reading.RunStageRow> log)
        {
            var group = Api.Reading.RunScreen.Night(log, night, new DateTimeOffset(2026, 12, 24, 1, 0, 0, TimeSpan.Zero), TimeSpan.FromMinutes(15)).Groups.Single(one => one.Name == "Readings and the list");

            return (group.Steps, group.Reached);
        }

        var before = await surface.RunLogAsync(night);

        Assert.Equal(4, before.Count);
        Assert.Equal((22, 2), Listing(before));

        using var held = StoppedStrategies.Use(TheDipStopped);
        var rows = await surface.RunLogAsync(night);

        Assert.Equal(
            [("fills", "3 fill(s) written"), ("live-alarm", "1 period(s) written, 0 rule(s) flagged: GSPC drift, none")],
            rows.Select(row => (row.Stage, row.Detail)).Order());
        Assert.Equal((21, 1), Listing(rows));
    }
}
