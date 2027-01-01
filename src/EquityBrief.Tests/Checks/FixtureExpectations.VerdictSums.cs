using System.Globalization;
using System.Net;
using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Core.Verdicts;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Merge;
using EquityBrief.Worker.Verdicts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the verdict sums. A half walked as one account over a constructed index of twelve stocks in three
// sectors through 2020 and the captured year of Treasury bills, worked by hand: each pick's shares and how the account stood
// with it, each week's value, result and bill, the Sharpe ratio and the worst fall with the weeks back, SPY's beside, and the
// live line's figures held back until its wait. Over a constructed store a run stores each bill once and every line under its
// run, a year the Treasury refuses or answers unreadably is named, a proof run writes its page and no row, and a price rule's
// half is its own long test's trades, their count and their mean. A run waits for each run it waits for, stands under the
// waiting folder while it does, stops at a safe point when one appears, and a second run ends at once.
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
// see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock
// see: Sharpe is read off an account's weekly results above the week's Treasury bill
// see: Treasury bills are the three-month par yield the Treasury publishes, read a year a request into a table of their own
public partial class FixtureExpectations
{
    internal static readonly string[] VerdictSumsClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The live line's wait"),
        CheckReach.Key(Scope.FailureTable, "The Treasury refuses a year of bills to the verdict sums, or answers it in a form that cannot be read"),
    ];

    internal static string[] VerdictSumsRows =>
        [.. ComponentAccess.VerdictSumsRows, .. SchemaColumns.VerdictSumsStoreRows, .. VerdictSumsClaims];

    // Every source the verdict sums write or change, the walks and the long history's reading they stand on among them.
    static readonly string[] VerdictSumsSources =
    [
        "src/EquityBrief.Core/History/LongPriceFaults.List.cs",
        "src/EquityBrief.Core/History/LongPriceFaults.cs",
        "src/EquityBrief.Core/History/LongProfit.cs",
        "src/EquityBrief.Core/History/LongRenames.cs",
        "src/EquityBrief.Core/Prices/JoinedCloses.cs",
        "src/EquityBrief.Worker/History/LongHistoryReader.Sizes.cs",
        "src/EquityBrief.Worker/History/LongHistoryReader.cs",
        "src/EquityBrief.Worker/Loop/BookFills.cs",
        "src/EquityBrief.Worker/Loop/BookRisk.cs",
        "src/EquityBrief.Worker/Loop/DayBooks.cs",
        "src/EquityBrief.Worker/Loop/ExitProcedures.cs",
        "src/EquityBrief.Worker/Loop/HeavyweightLay.cs",
        "src/EquityBrief.Worker/Loop/LongSearch.cs",
        "src/EquityBrief.Worker/Loop/PlannedListings.cs",
        "src/EquityBrief.Worker/Loop/WalkForwardTester.Long.cs",
        "src/EquityBrief.Worker/Sweep/ImprovingSweep.cs",
        "src/EquityBrief.Worker/Sweep/IndexSweepRunner.OwnSwing.cs",
        "src/EquityBrief.Worker/Sweep/IndexSweepRunner.cs",
        "src/EquityBrief.Worker/Sweep/QualitySweep.cs",
        "src/EquityBrief.Core/Verdicts/VerdictFigures.cs",
        "src/EquityBrief.Core/Verdicts/VerdictWait.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictSums.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictSums.Reuse.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictInputs.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictPrices.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictWalks.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictWalks.TakeProfitDay.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictWalks.Stops.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictProof.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictSplits.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictBeta.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictSectors.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictRevisions.cs",
        "src/EquityBrief.Core/Candidates/RevisionReasons.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictPicker.cs",
        "src/EquityBrief.Core/Paper/AccountOrderWork.cs",
        "src/EquityBrief.Worker/Verdicts/VerdictLoop.cs",
        "src/EquityBrief.Worker/Loop/RuleTests.cs",
        "src/EquityBrief.Worker/Loop/WalkForwardTester.cs",
        "src/EquityBrief.Worker/Loop/WalkForwardTester.Books.cs",
        "src/EquityBrief.Core/History/LongLedger.cs",
        "src/EquityBrief.Core/Configuration/RunningWork.cs",
        "src/EquityBrief.Core/Configuration/HandRuns.cs",
        "src/EquityBrief.Core/Components/ComponentAccess.cs",
        "src/EquityBrief.Data/Migrations/SchemaMigrations.cs",
        "src/EquityBrief.Worker/Program.cs",
        "src/EquityBrief.Worker/WorkerConfiguration.cs",
        "src/EquityBrief.Web/Marks/MarkRenderer.SetupRecord.cs",
        "src/EquityBrief.Api/Reading/ReadApi.OrderStatuses.cs",
    ];

    static readonly string[] SumsTickers = ["AAA", "BBB", "CCC", "DDD", "EEE", "FFF", "GGG", "HHH"];

    static string SumsFixture => Path.Combine(Repository.Root, "fixtures", "verdict-sums-2020-12-31");

    static JsonElement SumsExpected(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(SumsFixture, "expectations", name + ".json")));

        return document.RootElement.Clone();
    }

    static DateOnly SumsDay(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string SumsText(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static decimal SumsMoney(string text) => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture);

    static string SumsCents(decimal price) => price.ToString("0.00", CultureInfo.InvariantCulture);

    static FixedClock SumsClock(int days) => FixedClock.At(new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero).AddDays(days), SessionZones.UnitedStates);

    // Every weekday of 2020 but the holidays the constructed index names.
    static IReadOnlyList<DateOnly> SumsSessions(JsonElement constructed)
    {
        var words = constructed.GetProperty("sessions").GetString()!;
        var holidays = words[(words.IndexOf(": ", StringComparison.Ordinal) + 2)..].Split(", ").Select(SumsDay).ToHashSet();

        return [.. Enumerable.Range(0, 366)
            .Select(day => new DateOnly(2020, 1, 1).AddDays(day))
            .Where(day => day.Year == 2020 && day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(day))];
    }

    // Each session's close off a series' anchors: the anchor where one stands, between two the line joining them by session to
    // the cent, half up, the first close before the first anchor and the last after the last.
    static decimal[] SumsCloses(IReadOnlyList<DateOnly> sessions, JsonElement anchors)
    {
        var at = sessions.Select((session, place) => (session, place)).ToDictionary(pair => pair.session, pair => pair.place);
        (int At, decimal Close)[] points = [.. anchors.EnumerateArray().Select(anchor => (at[SumsDay(anchor[0].GetString()!)], SumsMoney(anchor[1].GetString()!)))];
        var closes = new decimal[sessions.Count];

        for (var place = 0; place < sessions.Count; place++)
        {
            if (place <= points[0].At || place >= points[^1].At)
            {
                closes[place] = place <= points[0].At ? points[0].Close : points[^1].Close;

                continue;
            }

            var next = Array.FindIndex(points, point => point.At >= place);
            var (from, low) = points[next - 1];
            var (to, high) = points[next];

            closes[place] = Math.Round(low + ((high - low) * (place - from) / (to - from)), 2, MidpointRounding.AwayFromZero);
        }

        return closes;
    }

    // The constructed half: each pick as the walk would give it, its result in its own risk and its edge over its benchmark, the
    // unfilled one no trade of the account, every stock's close on every session, and SPY's closes from the session before.
    static (VerdictHalf Half, IReadOnlyList<(DateOnly Session, decimal Close)> Fund) SumsHalf(JsonElement constructed)
    {
        var sessions = SumsSessions(constructed);
        var closes = new Dictionary<(string Ticker, DateOnly Session), decimal>();

        foreach (var stock in constructed.GetProperty("stocks").EnumerateObject())
        {
            var series = SumsCloses(sessions, stock.Value.GetProperty("anchors"));

            for (var at = 0; at < sessions.Count; at++)
            {
                closes[(stock.Name, sessions[at])] = series[at];
            }
        }

        var listed = SumsDay(constructed.GetProperty("listed").GetString()!);
        var bought = SumsDay(constructed.GetProperty("bought").GetString()!);
        var picks = new List<VerdictPick>();

        foreach (var pick in constructed.GetProperty("picks").EnumerateArray())
        {
            var buy = SumsMoney(pick.GetProperty("buy").GetString()!);
            var stop = SumsMoney(pick.GetProperty("stop").GetString()!);
            var sale = SumsMoney(pick.GetProperty("sale").GetString()!);
            var result = Statistic.FromRatio((sale - buy) / (buy - stop));
            var benchmark = pick.GetProperty("benchmark").GetDouble();

            picks.Add(new VerdictPick(pick.GetProperty("ticker").GetString()!, listed, bought, SumsDay(pick.GetProperty("sold").GetString()!), result, benchmark, result - benchmark, buy, stop, sale));
        }

        var unfilled = constructed.GetProperty("unfilled");

        picks.Add(new VerdictPick(unfilled.GetProperty("ticker").GetString()!, listed, null, null, null, null, null, null, null, null, unfilled.GetProperty("why").GetString()));

        var fund = constructed.GetProperty("fund");
        var before = fund.GetProperty("before");
        var fundCloses = SumsCloses(sessions, fund.GetProperty("anchors"));

        return (
            new VerdictHalf(VerdictHalf.Recent, picks, VerdictWalks.MeanEdge([.. picks.Select(pick => pick.Edge)]), picks.Count, sessions, closes),
            [(SumsDay(before[0].GetString()!), SumsMoney(before[1].GetString()!)), .. sessions.Select((session, at) => (session, fundCloses[at]))]);
    }

    // The captured year's 3-month yields in session order, as the Treasury's table holds them.
    static async Task<IReadOnlyList<(DateOnly Session, double ThreeMonth)>> SumsBillsAsync() =>
        [.. (await RecordedTreasuryYieldFeed.FromFolder(SumsFixture).YearAsync(2020))
            .Where(one => one.ThreeMonth is not null)
            .OrderBy(one => one.Session)
            .Select(one => (one.Session, one.ThreeMonth!.Value))];

    // One of the constructed index's stocks through the sessions, each open midway from the close before so that a wave's low
    // stands under the lows either side of it. The first six climb in waves of 14 sessions, each three sessions ahead of the one
    // before, and the pullback's rule takes them near their lows once 200 closes are stored; the third falls away from the
    // session after its first buy, through its stop. The last two keep to a narrow range and break out of it twice on three
    // times their volume, which the breakout's rule takes.
    static IReadOnlyList<SweepBar> SumsBars(int stock, IReadOnlyList<DateOnly> sessions)
    {
        const int Falls = 205;

        var first = stock == 6 ? 204 : 212;
        double Wave(int at) => 50 + (6 * stock) + (0.25 * at) + (3.75 * Math.Sin(2 * Math.PI * (at + (3 * stock)) / 14));
        double Broken(int at) => stock == 2 && at >= Falls ? Wave(Falls - 1) - (1.6 * Math.Min(at - Falls + 1, 12)) : Wave(at);
        double Range(int at) => (stock == 6 ? 80 : 30) + (at < first ? (0.6 * Math.Sin(at / 2.3)) + (0.01 * at)
            : at < first + 12 ? 4 + (0.9 * (at - first))
            : at < first + 32 ? 14 - (0.25 * Math.Min(at - first - 12, 12)) + (0.4 * Math.Sin(at / 2.1))
            : 18 + (0.7 * Math.Min(at - first - 32, 8)) - (0.9 * Math.Max(0, at - first - 40)));
        decimal Cents(double price) => Math.Round(Statistic.ToPrice(price), 2, MidpointRounding.AwayFromZero);

        decimal[] closes = [.. Enumerable.Range(0, sessions.Count).Select(at => Cents(stock < 6 ? Broken(at) : Range(at)))];

        return
        [
            .. closes.Select((close, at) =>
            {
                var open = Math.Round((closes[Math.Max(0, at - 1)] + close) / 2, 2, MidpointRounding.AwayFromZero);
                var beyond = stock < 6 ? 0.5m : at < first - 20 || (at >= first && at < first + 12) ? 1.2m : 0.6m;

                return new SweepBar(sessions[at], Math.Max(open, close) + beyond, Math.Min(open, close) - beyond, close, stock >= 6 && (at == first || at == first + 32) ? 3_000_000 : 1_000_000, open, close);
            }),
        ];
    }

    // A rule's settings with the plan the constructed index's rules trade by: the next open, the rule's own stop and its own sale,
    // taking profit at twice the risk.
    static string SumsPlanned(IReadOnlyDictionary<string, double> settings) =>
        CandidateEvaluator.Write(new Dictionary<string, double>(
            settings.Concat(Core.Loop.PlanHook.ParametersOf(VerdictWalks.Traded with { TakeProfit = 2, Placing = Core.Loop.TakeProfitPlacing.Risk })),
            StringComparer.Ordinal));

    // A constructed S&P 500 through 2020: eight stocks, each a member from 2004, the index and SPY on every session and SPY on the
    // session before; and the live swing filter registered at its open version's settings, stating its plan.
    static TemporaryStore SumsStore(IReadOnlyList<DateOnly> sessions)
    {
        var store = new TemporaryStore().Migrated();

        for (var stock = 0; stock < SumsTickers.Length; stock++)
        {
            var named = SumsTickers[stock];
            var rows = SumsBars(stock, sessions).Select(bar => FormattableString.Invariant(
                $"('{named}', '{SumsText(bar.Session)}', '{SumsCents(bar.Open)}', '{SumsCents(bar.High)}', '{SumsCents(bar.Low)}', '{SumsCents(bar.Close)}', {bar.Volume}, 'eod', '{SumsText(bar.Session)}T22:00:00Z', '{SumsCents(bar.Close)}')"));

            store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES " + string.Join(", ", rows) + ";");
            store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('GSPC', '{SumsTickers[stock]}', '2004-12-31', NULL, 'fund', 'r');");
        }

        string Market(string series, DateOnly day, decimal close) =>
            $"('{series}', '{SumsText(day)}', '{SumsCents(close)}', '{SumsCents(close)}', '{SumsCents(close)}', '{SumsCents(close)}', 'r')";

        string[] market =
        [
            .. sessions.Select((day, at) => Market(PlanPointTest.Market, day, 3000m + at)),
            Market("SPY", new DateOnly(2019, 12, 31), 300m),
            .. sessions.Select((day, at) => Market("SPY", day, 300m + (at / 10m))),
        ];

        store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES " + string.Join(", ", market) + ";");

        var live = Worker.Candidates.TheSwingFamily.For("1", VersionFive)[0];

        store.Execute($"INSERT INTO filter_version (version, settings, opened_at, closed_at, evidence) VALUES ('1', '{VersionFive.Write()}', '2020-01-02T12:00:00Z', NULL, 'constructed');");
        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) "
            + $"VALUES (1, '{live.Candidate}', 'pullback', 'test', '{live.Evaluator}', '{SumsPlanned(live.Parameters)}', 'v', 'registered', NULL, '2026-11-02T00:00:00Z', 'constructed');");

        return store;
    }

    // The one long read the sums walk a store's live price rules over.
    static async Task<VerdictWalks.LongRead> SumsLongReadAsync(TemporaryStore store)
    {
        await using var connection = store.Open();

        var standing = ShadowColumn.StandingAt(await PlanPointTest.RegisterRowsAsync(connection, null, CancellationToken.None), SumsClock(0).UtcNow);

        return (await VerdictWalks.LongReadAsync(SumsClock(0), store.DatabaseFile, store.Root, WalkForwardTester.LargeIndex, [.. standing.Where(row => FamilyRecords.IsLive(row.Candidate))], TextWriter.Null, CancellationToken.None))!;
    }

    // The half from 2019 as the sums walk it over a store: the family's live rule off the one long read.
    static async Task<VerdictHalf> RecentHalfAsync(TemporaryStore store, string family) =>
        VerdictWalks.PriceHalves(await SumsLongReadAsync(store), family, [VerdictHalf.Recent], _ => { })[VerdictHalf.Recent];

    static double? SumsReal(TemporaryStore store, string sql)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        return command.ExecuteScalar() is double value ? value : null;
    }

    static void AssertSumsNumber(JsonElement expected, double? actual, int places = 12)
    {
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(actual);

            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.GetDouble(), actual.Value, places);
    }

    static void AssertSumsFall(JsonElement expected, VerdictFall? fall)
    {
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(fall);

            return;
        }

        Assert.NotNull(fall);
        Assert.Equal(expected.GetProperty("fall").GetDouble(), fall.Fall, 12);
        Assert.Equal(SumsDay(expected.GetProperty("high").GetString()!), fall.High);
        Assert.Equal(SumsDay(expected.GetProperty("low").GetString()!), fall.Low);
        Assert.Equal(expected.GetProperty("back").ValueKind == JsonValueKind.Null ? (DateOnly?)null : SumsDay(expected.GetProperty("back").GetString()!), fall.Back);
        Assert.Equal(expected.GetProperty("weeks").GetInt32(), fall.Weeks);
    }

    // A series' weeks, each its session, its value to the hundredth of a cent, its result and its bill, then its Sharpe ratio
    // and its worst fall.
    static void AssertSumsFigures(JsonElement expected, VerdictFigures figures)
    {
        var weeks = expected.GetProperty("weeks").EnumerateArray().ToArray();

        Assert.Equal(weeks.Length, figures.Weeks.Count);

        for (var at = 0; at < weeks.Length; at++)
        {
            var week = figures.Weeks[at];

            Assert.Equal(SumsDay(weeks[at][0].GetString()!), week.Session);
            Assert.Equal(SumsMoney(weeks[at][1].GetString()!), VerdictSums.Value(week.Value));
            Assert.Equal(weeks[at][2].GetDouble(), week.Result, 12);
            AssertSumsNumber(weeks[at][3], week.Bill, 15);
        }

        AssertSumsNumber(expected.GetProperty("sharpe"), figures.Sharpe);
        AssertSumsFall(expected.GetProperty("fall"), figures.Fall);
    }

    [Fact]
    public async Task TheAccountTheSumsWalkOverTheConstructedYearIsTheOneWorkedByHand()
    {
        var expected = SumsExpected("account");
        var constructed = expected.GetProperty("constructed");
        var (half, fund) = SumsHalf(constructed);
        var bills = await SumsBillsAsync();
        var line = VerdictSums.Line(WalkForwardTester.LargeIndex, SetupFamilies.Pullback, half, fund, bills);

        // Each pick in its stock's order: its shares and how the account stood with it, the last of a session's buys finding no
        // cash, then its result per $1 risked and its edge over its benchmark.
        var picks = expected.GetProperty("picks").EnumerateArray().ToArray();

        Assert.Equal(picks.Length, line.Rows.Count);

        for (var at = 0; at < picks.Length; at++)
        {
            var (pick, taken) = line.Rows[at];

            Assert.Equal(picks[at].GetProperty("ticker").GetString(), pick.Ticker);
            Assert.Equal(picks[at].GetProperty("shares").GetInt64(), taken?.Shares ?? 0);
            Assert.Equal(picks[at].GetProperty("taken").GetString(), VerdictSums.TakenWords(pick, taken));
            AssertSumsNumber(picks[at].GetProperty("result"), pick.Result);
            AssertSumsNumber(picks[at].GetProperty("edge"), pick.Edge);
        }

        // The constructed half's mean over every pick, an unfilled one counted as nothing, and the account's counts.
        AssertSumsNumber(expected.GetProperty("recordEdge"), line.RecordEdge);
        Assert.Equal(expected.GetProperty("counted").GetInt32(), line.Counted);
        Assert.Equal(expected.GetProperty("taken").GetInt32(), line.Taken);
        Assert.Equal(expected.GetProperty("noCash").GetInt32(), line.NoCash);
        Assert.Equal(expected.GetProperty("noTrade").GetInt32(), line.NoTrade);
        Assert.Equal(0, line.Skipped);
        Assert.Equal(VerdictLine.Walked, line.State);

        // The cash the session of the buys left.
        var bought = SumsDay(constructed.GetProperty("bought").GetString()!);
        var buys = VerdictSums.Line(WalkForwardTester.LargeIndex, SetupFamilies.Pullback, half with { Sessions = [.. half.Sessions.Where(session => session <= bought)] }, fund, bills);

        Assert.Equal(SumsMoney(expected.GetProperty("cashLeft").GetString()!), buys.Walk!.Cash);

        // The account's sessions and value at the end, and its weeks, Sharpe ratio and worst fall.
        var account = expected.GetProperty("account");
        var walk = line.Walk!;
        var values = walk.Values;

        Assert.Equal(SumsDay(account.GetProperty("first").GetString()!), values[0].Session);
        Assert.Equal(SumsDay(account.GetProperty("last").GetString()!), values[^1].Session);
        Assert.Equal(SumsMoney(account.GetProperty("endValue").GetString()!), VerdictSums.Value(values[^1].Value));
        AssertSumsFigures(account, line.Account);

        // SPY held from the close before the account's first session over the same sessions, worked the same way.
        var held = expected.GetProperty("fund");

        Assert.Equal(PaperBooks.Fund(WalkForwardTester.LargeIndex), constructed.GetProperty("fund").GetProperty("series").GetString());
        Assert.Equal(values.Select(value => value.Session), line.FundValues.Select(value => value.Session));
        Assert.Equal(SumsMoney(held.GetProperty("endValue").GetString()!), VerdictSums.Value(line.FundValues[^1].Value));
        AssertSumsFigures(held, line.FundFigures);

        // The live line's figures wait for section 17's weeks: none a week short of its wait, and drawn at it.
        var live = expected.GetProperty("liveLine");

        Assert.Equal(VerdictArithmetic.LiveLineWait, live.GetProperty("wait").GetInt32());

        foreach (var name in new[] { "short", "at" })
        {
            var point = live.GetProperty(name);
            var through = SumsDay(point.GetProperty("through").GetString()!);
            var figures = VerdictArithmetic.Of([.. values.Where(value => value.Session <= through)], VerdictSums.Account.Size, bills, VerdictArithmetic.LiveLineWait);

            Assert.Equal(point.GetProperty("weeks").GetInt32(), figures.Weeks.Count);
            Assert.Equal(through, figures.Weeks[^1].Session);
            AssertSumsNumber(point.GetProperty("sharpe"), figures.Sharpe);
            AssertSumsFall(point.GetProperty("fall"), figures.Fall);
        }

        // The account the sums walk at: the example account's size and risk a trade, at most a tenth of it in one stock.
        var settings = constructed.GetProperty("account");

        Assert.Equal(SumsMoney(settings.GetProperty("size").GetString()!), VerdictSums.Account.Size);
        Assert.Equal(SumsMoney(settings.GetProperty("riskPercent").GetString()!), VerdictSums.Account.RiskPercent);
        Assert.Equal(SumsMoney(settings.GetProperty("cap").GetString()!), VerdictSums.Account.PositionCap);
        Assert.Equal("derived", expected.GetProperty("derivation").GetString());
    }

    [Fact]
    public async Task TheBillsAreTheThreeMonthYieldsOfTheCapturedYearReadOffTheTreasurysTable()
    {
        var expected = SumsExpected("bills");
        var bills = await SumsBillsAsync();

        Assert.Equal("derived", expected.GetProperty("derivation").GetString());
        Assert.True(File.Exists(Path.Combine(SumsFixture, expected.GetProperty("file").GetString()!)));
        Assert.Equal(expected.GetProperty("sessions").GetInt32(), bills.Count);
        Assert.Equal(SumsDay(expected.GetProperty("first").GetString()!), bills[0].Session);
        Assert.Equal(SumsDay(expected.GetProperty("last").GetString()!), bills[^1].Session);

        foreach (var sample in expected.GetProperty("threeMonth").EnumerateArray())
        {
            var session = SumsDay(sample.GetProperty("session").GetString()!);

            Assert.Equal(sample.GetProperty("yield").GetDouble(), Assert.Single(bills, bill => bill.Session == session).ThreeMonth);
        }

        Assert.Equal(2005, VerdictSums.FirstBillYear);
    }

    [Fact]
    public async Task ARunStoresEachBillOnceAndEveryLineUnderItsRunAndAProofRunWritesItsPageAlone()
    {
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        var bills = SumsExpected("bills");
        using var store = SumsStore(sessions);
        var fixture = RecordedTreasuryYieldFeed.FromFolder(SumsFixture);

        // A run started while another sums run waits ends at once, asking nothing and writing nothing.
        var waiting = Path.Combine(store.Root, RunningWork.WaitingFolderName);

        Directory.CreateDirectory(waiting);

        using (new FileStream(Path.Combine(waiting, VerdictWait.Verb + "-999999989.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            var ended = new StringWriter();

            Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, fixture).RunAsync(proof: false, ended));
            Assert.Contains("verdict-sums: another sums run, process 999999989, is waiting or running, so this one ends", ended.ToString(), StringComparison.Ordinal);
            Assert.Equal(0, fixture.Requests);
            Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM run_log WHERE stage = 'verdict-sums';"));
        }

        // The first run: the year the Treasury refuses named, every other year's bills stored once, the long half being rebuilt,
        // the half from 2019 walked, and no live account begun.
        var refusing = new SumsFeed(fixture, refused: 2019);
        var first = new StringWriter();

        Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, refusing).RunAsync(proof: false, first));

        const string firstRun = "verdict-sums-20261207T150000Z";

        Assert.Equal((long)bills.GetProperty("sessions").GetInt32(), Scalar(store, $"SELECT COUNT(*) FROM treasury_bill WHERE run_id = '{firstRun}';"));
        Assert.Equal([$"{bills.GetProperty("first").GetString()}|{bills.GetProperty("last").GetString()}"], Query(store, "SELECT MIN(session_date), MAX(session_date) FROM treasury_bill;"));

        foreach (var sample in bills.GetProperty("threeMonth").EnumerateArray())
        {
            Assert.Equal(1L, Scalar(store, FormattableString.Invariant($"SELECT COUNT(*) FROM treasury_bill WHERE session_date = '{sample.GetProperty("session").GetString()}' AND three_month = {sample.GetProperty("yield").GetDouble():R};")));
        }

        Assert.Equal(16, refusing.Requests);
        Assert.Equal(["partial|16"], Query(store, $"SELECT outcome, network_requests FROM run_log WHERE run_id = '{firstRun}';"));
        Assert.Contains("the Treasury refused 2019: the Treasury answered 503", Text(store, $"SELECT detail FROM run_log WHERE run_id = '{firstRun}';"), StringComparison.Ordinal);
        Assert.Contains("verdict-sums: the Treasury refused a year, so a week with no bill draws no Sharpe ratio: 2019: the Treasury answered 503", first.ToString(), StringComparison.Ordinal);

        Assert.Equal(["live|not walked", "long|rebuilding", "recent|walked"], Query(store, $"SELECT half, state FROM verdict_account WHERE run_id = '{firstRun}' ORDER BY half;"));
        Assert.Equal("no live account of the rule has begun", Text(store, $"SELECT why FROM verdict_account WHERE run_id = '{firstRun}' AND half = 'live';"));

        // The half from 2019 as the walk gives it over the same store: eleven trades ended and one bought on the newest session
        // and held, its count and its mean over the ended, and its account's weeks and its fund's beside them.
        var recent = await RecentHalfAsync(store, SetupFamilies.Pullback);

        Assert.Equal(12, recent.Picks.Count);
        Assert.Equal(11, recent.Counted);
        Assert.Equal([FormattableString.Invariant($"{recent.Picks.Count}|{recent.Counted}")], Query(store, $"SELECT picks, counted FROM verdict_account WHERE run_id = '{firstRun}' AND half = 'recent';"));
        Assert.Equal(recent.Edge!.Value, SumsReal(store, $"SELECT record_edge FROM verdict_account WHERE run_id = '{firstRun}' AND half = 'recent';")!.Value, 12);
        Assert.Equal(1L, Scalar(store, $"SELECT COUNT(*) FROM verdict_account WHERE run_id = '{firstRun}' AND half = 'recent' AND sharpe IS NOT NULL AND fund_sharpe IS NOT NULL AND fund = 'SPY';"));
        Assert.Equal((long)recent.Picks.Count, Scalar(store, $"SELECT COUNT(*) FROM verdict_trade WHERE run_id = '{firstRun}' AND half = 'recent';"));

        // How the eleven were held, counted again off the store's own bars: the first session one was bought on, the middle of the
        // sessions they were held, the ninth shortest of them, by which three in four had ended, and the middle of how far each closed
        // under its buy before its sale, against what it risked; and each part the run walked nothing of says none of them.
        VerdictPick[] closed = [.. recent.Picks.Where(pick => pick.Edge is not null)];
        long[] lengths = [.. closed.Select(pick => Scalar(store, FormattableString.Invariant($"SELECT COUNT(*) FROM bar WHERE ticker = '{pick.Ticker}' AND session_date > '{pick.Bought:yyyy-MM-dd}' AND session_date <= '{pick.Sold:yyyy-MM-dd}';"))).Order()];
        double[] deepest =
        [
            .. closed.Select(pick => Query(store, FormattableString.Invariant($"SELECT close FROM bar WHERE ticker = '{pick.Ticker}' AND session_date >= '{pick.Bought:yyyy-MM-dd}' AND session_date < '{pick.Sold:yyyy-MM-dd}';"))
                    .Select(SumsMoney).Append(pick.Buy!.Value).Min() is var lowest ? (double)((lowest - pick.Buy.Value) / (pick.Buy.Value - pick.Stop!.Value)) : 0)
                .Order(),
        ];

        Assert.Equal(
            [FormattableString.Invariant($"{closed.Min(pick => pick.Bought):yyyy-MM-dd}|11|{lengths[5]}|{lengths[8]}")],
            Query(store, $"SELECT first_bought, held_trades, median_sessions, ended_within FROM verdict_account WHERE run_id = '{firstRun}' AND half = 'recent';"));
        Assert.Equal(deepest[5], SumsReal(store, $"SELECT worst_close FROM verdict_account WHERE run_id = '{firstRun}' AND half = 'recent';")!.Value, 12);
        Assert.Equal(closed.Count(pick => pick.AtItsTarget is true) / 11.0, SumsReal(store, $"SELECT reached_target FROM verdict_account WHERE run_id = '{firstRun}' AND half = 'recent';")!.Value, 12);
        Assert.Contains(closed, pick => pick is { Ticker: "DDD", AtItsTarget: true });
        Assert.Contains(closed, pick => pick is { Ticker: "CCC", AtItsTarget: false });
        Assert.Equal(2L, Scalar(store, $"SELECT COUNT(*) FROM verdict_account WHERE run_id = '{firstRun}' AND half <> 'recent' AND first_bought IS NULL AND held_trades IS NULL AND median_sessions IS NULL AND ended_within IS NULL AND worst_close IS NULL AND reached_target IS NULL;"));
        Assert.Equal(0L, Scalar(store, $"SELECT COUNT(*) FROM verdict_trade WHERE run_id = '{firstRun}' AND half <> 'recent';"));
        Assert.Equal(["account|53", "fund|53"], Query(store, $"SELECT line, COUNT(*) FROM verdict_week WHERE run_id = '{firstRun}' GROUP BY line ORDER BY line;"));
        Assert.Equal(
            Scalar(store, $"SELECT (SELECT COUNT(*) FROM treasury_bill WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM verdict_account WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM verdict_trade WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM verdict_week WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM verdict_year WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM verdict_market WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM verdict_revision WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM take_profit_day WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM stop_day WHERE run_id = '{firstRun}') + (SELECT COUNT(*) FROM verdict_basis WHERE run_id = '{firstRun}');"),
            Scalar(store, $"SELECT rows_written FROM run_log WHERE run_id = '{firstRun}';"));

        // The half walked again selling at the take-profit during the day is stored beside it at each multiple the plan could take
        // profit at, the rule's own first, its figure after a close the half's own since every trade walked again, and no half the
        // run did not walk stores one. Worked by hand, DDD, picked on 16 October at 116.37 over a stop 1.6705 under it, is
        // bought at 117.31 and sells at 119.91, the high of 5 October, which 20 October's high of 120.63 reaches, where its close
        // of 120.13 sold it at the next open of 120.91: 1.00 less, over the 1.6705 its pick risked.
        // see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
        var level = recent.Days!.Levels[0];

        Assert.Equal([2.0, 1.5, 3.0], recent.Days.Levels.Select(one => one.Multiple));
        Assert.Equal(0, recent.Days.Unread);
        Assert.Equal(recent.Edge!.Value, level.Close!.Value, 12);

        var reached = Assert.Single(recent.Picks, pick => pick.Ticker == "DDD").Day!;

        Assert.Equal(["119.91"], Query(store, "SELECT high FROM bar WHERE ticker = 'DDD' AND session_date = '2020-10-05';"));
        Assert.Equal(1.00 / 1.6705, reached.Close!.Value - reached.Levels[0]!.Edge!.Value, 4);
        Assert.Equal(10, level.InTheDay);
        Assert.Equal(recent.Picks.Where(pick => pick.Day is not null).Sum(pick => pick.Day!.Levels[0]!.Edge!.Value) / 11, level.Day!.Value, 12);
        Assert.All(recent.Picks.Where(pick => pick.Day is { } day && !day.Levels[0]!.InTheDay), pick => Assert.Equal(pick.Edge!.Value, pick.Day!.Levels[0]!.Edge!.Value, 12));
        Assert.Equal(
            new[] { "2", "1.5", "3" }.Select((multiple, at) => FormattableString.Invariant($"GSPC|pullback|recent|{at}|{multiple}|{recent.Counted}|10|0|0|{recent.Days.LeftOut}")),
            Query(store, $"SELECT index_code, family, half, level, multiple, counted, in_the_day, held_both, unread, left_out FROM take_profit_day WHERE run_id = '{firstRun}' ORDER BY level;"));
        Assert.Equal(recent.Edge!.Value, SumsReal(store, $"SELECT close_edge FROM take_profit_day WHERE run_id = '{firstRun}' AND level = 0;")!.Value, 12);
        Assert.Equal(level.Day.Value, SumsReal(store, $"SELECT day_edge FROM take_profit_day WHERE run_id = '{firstRun}' AND level = 0;")!.Value, 12);

        // The same half walked at every way a stop and a trailing price sell: today's own figure the record box's, taking profit
        // during the day alone the take-profit test's, and no other setting the two of them.
        // see: A stop sold at during the day fills at its level or at an open under it, and a trailing price rises only from the sessions before the day
        Assert.Equal(["GSPC|pullback|recent|76"], Query(store, $"SELECT index_code, family, half, COUNT(*) FROM stop_day WHERE run_id = '{firstRun}' GROUP BY index_code, family, half;"));
        Assert.Equal(recent.Edge!.Value, SumsReal(store, $"SELECT edge FROM stop_day WHERE run_id = '{firstRun}' AND setting = 0;")!.Value, 12);
        Assert.Equal(level.Day.Value, SumsReal(store, $"SELECT edge FROM stop_day WHERE run_id = '{firstRun}' AND trail = 'today''s' AND sells = 'today' AND takes = 'day';")!.Value, 12);

        // Worked by hand, CCC, picked on 21 October at 111.12 over a stop of 109.4495, 1.6705 at risk, and bought at 112.06, reaches
        // its stop during 26 October, whose low was 109.30, where its first close under it on the 27th sold it at the next open of
        // 107.40: 2.0495 more, over the 1.6705. It alone of the eleven meets its stop in a day.
        // The store holds no VIX close and no index bar a beta could be read against, so every session after the first is read as
        // calm, no beta is read, and the widened trail stands where the 1.5 moves do.
        var stopped = Assert.Single(recent.Picks, pick => pick.Ticker == "CCC").Day!.Stops!(new StopMarket([], new Dictionary<DateOnly, double>()));

        Assert.Equal(2.0495 / 1.6705, stopped.Settings[19]!.Edge!.Value - stopped.Settings[0]!.Edge!.Value, 9);
        Assert.Equal(
            ["0|today's|the buy|today|close|11|0|0|0|0|0|252|11", "19|today's|the buy|day|close|11|1|0|0|0|0|252|11", "21|3%|the buy|day|close|11|2|0|0|0|0|252|11"],
            Query(store, $"SELECT setting, trail, begins, sells, takes, counted, in_the_day, held_both, read_as_calm, left_out, unread, calm_sessions, no_beta FROM stop_day WHERE run_id = '{firstRun}' AND setting IN (0, 19, 21) ORDER BY setting;"));
        Assert.Equal(
            Query(store, $"SELECT begins, sells, takes, edge FROM stop_day WHERE run_id = '{firstRun}' AND trail = '1.5 moves' ORDER BY setting;"),
            Query(store, $"SELECT begins, sells, takes, edge FROM stop_day WHERE run_id = '{firstRun}' AND trail = 'widened' ORDER BY setting;"));

        // A second run a week on stores no bill again and asks the Treasury each year, the one refused before among them.
        Assert.Equal(0, await new VerdictSums(SumsClock(7), store.DatabaseFile, store.Root, fixture).RunAsync(proof: false, new StringWriter()));

        const string secondRun = "verdict-sums-20261214T150000Z";

        Assert.Equal((long)bills.GetProperty("sessions").GetInt32(), Scalar(store, "SELECT COUNT(*) FROM treasury_bill;"));
        Assert.Equal(["ok|16"], Query(store, $"SELECT outcome, network_requests FROM run_log WHERE run_id = '{secondRun}';"));
        Assert.Contains("0 bill(s) new from 16 request(s) to the Treasury; the Treasury answered every year asked", Text(store, $"SELECT detail FROM run_log WHERE run_id = '{secondRun}';"), StringComparison.Ordinal);
        Assert.Equal(["live|not walked", "long|rebuilding", "recent|walked"], Query(store, $"SELECT half, state FROM verdict_account WHERE run_id = '{secondRun}' ORDER BY half;"));

        // A run whose year the Treasury answers in a form that cannot be read names it and keeps every bill it holds.
        Assert.Equal(0, await new VerdictSums(SumsClock(14), store.DatabaseFile, store.Root, new SumsFeed(fixture, unreadable: 2020)).RunAsync(proof: false, new StringWriter()));

        const string thirdRun = "verdict-sums-20261221T150000Z";

        Assert.Equal((long)bills.GetProperty("sessions").GetInt32(), Scalar(store, "SELECT COUNT(*) FROM treasury_bill;"));
        Assert.Equal(["partial|16"], Query(store, $"SELECT outcome, network_requests FROM run_log WHERE run_id = '{thirdRun}';"));
        Assert.Contains("the Treasury refused 2020: The Treasury's answer opens on no header naming a date and a 10-year column", Text(store, $"SELECT detail FROM run_log WHERE run_id = '{thirdRun}';"), StringComparison.Ordinal);
        Assert.Equal(1L, Scalar(store, $"SELECT COUNT(*) FROM verdict_account WHERE run_id = '{thirdRun}' AND half = 'recent' AND sharpe IS NOT NULL;"));

        // Every table of the sums refuses an update and a delete.
        foreach (var table in new[] { "treasury_bill", "verdict_account", "verdict_trade", "verdict_week", "take_profit_day", "stop_day", "verdict_basis" })
        {
            Assert.ThrowsAny<SqliteException>(() => store.Execute($"UPDATE {table} SET run_id = 'moved';"));
            Assert.ThrowsAny<SqliteException>(() => store.Execute($"DELETE FROM {table};"));
        }

        // A proof run writes its page under the data root and no row of the store.
        string Counts() => string.Join(
            "|",
            new[] { "treasury_bill", "verdict_account", "verdict_trade", "verdict_week", "verdict_year", "verdict_market", "verdict_revision", "take_profit_day", "stop_day", "verdict_basis", "run_log" }.Select(table => Scalar(store, $"SELECT COUNT(*) FROM {table};").ToString(CultureInfo.InvariantCulture)));

        var before = Counts();
        var proof = new StringWriter();

        Assert.Equal(0, await new VerdictSums(SumsClock(21), store.DatabaseFile, store.Root, fixture).RunAsync(proof: true, proof));
        Assert.Equal(before, Counts());

        var page = Path.Combine(store.Root, VerdictSums.ProofFolder, "verdict-sums-20261228T150000Z.html");

        Assert.Contains($"verdict-sums: the proof page is written at {page}; no row of the store was written", proof.ToString(), StringComparison.Ordinal);

        var words = WebUtility.HtmlDecode(File.ReadAllText(page));

        Assert.Contains("This page is a proof: no row of the store was written.", words, StringComparison.Ordinal);
        Assert.Contains($"{bills.GetProperty("sessions").GetInt32()} sessions' 3-month par yields, from 2020-01-02 to 2020-12-31", words, StringComparison.Ordinal);
        Assert.Contains("2019 to now, the same long test (2020-01-02 to 2020-12-31)", words, StringComparison.Ordinal);
        Assert.Contains("Being rebuilt.", words, StringComparison.Ordinal);
        Assert.Contains("Better in 0 of 0 complete years.", words, StringComparison.Ordinal);
        Assert.Contains("GSPC against the average of its 200 closes ending on the night", words, StringComparison.Ordinal);
    }

    // A price rule's half from 2019 is its own long test's walk: its trades are the ones the test bought, its count and its mean are
    // over those the test gives a result, and the one still held at the history's end stands in its account and in neither.
    // see: A long test and its account from 2019 trade as the live orders do
    [Fact]
    public async Task AHalfsTradesItsCountAndItsMeanAreItsRulesOwnLongTests()
    {
        using var store = TwoRulesStore();
        var over = await SumsLongReadAsync(store);

        foreach (var (family, picks, counted) in new[] { (SetupFamilies.Pullback, 12, 11), (BreakoutRule.Name, 4, 3) })
        {
            var half = await RecentHalfAsync(store, family);
            var walk = family == SetupFamilies.Pullback ? RuleTests.LargePullbacks(over.Inputs, beside: false) : over.Parts.Single(part => part.Family == family).Walk();
            var tested = walk.Single(rule => rule.Standing == RuleTests.Live).Trades!;
            double[] leads = [.. tested.Select(trade => trade.Edge).OfType<double>()];

            Assert.Equal((picks, counted), (half.Picks.Count, half.Counted));
            Assert.Equal(tested.Select(trade => over.Read.Calendar[trade.Entry]), half.Picks.Select(pick => pick.Listed));
            Assert.Equal(leads, half.Picks.Select(pick => pick.Edge).OfType<double>());
            Assert.Equal(leads.Average(), half.Edge!.Value, 12);
            Assert.Contains(leads, lead => lead < 0);

            var held = Assert.Single(half.Picks, pick => pick.Result is null);

            Assert.NotNull(held.Trade(1));
            Assert.Null(held.Sold);
        }
    }

    [Fact]
    public async Task ASumsRunWaitsForEachRunItWaitsForUnderTheWaitingFolderAndNamesItselfRunningOnlyOnceItsWaitEnds()
    {
        // The last three only say they wait: the picker and the work after the night begin once no run is writing, and a monthly run
        // between its hours has figures still to write that the sums are worked from.
        foreach (var (verb, folder) in new (string?, string)[]
        {
            ("nightly", RunningWork.FolderName), ("judge-pick", RunningWork.FolderName), ("after-night", RunningWork.FolderName), ("picks-proof", RunningWork.FolderName),
            ("site-sweep", RunningWork.FolderName), ("fill-check", RunningWork.FolderName), ("monthly", RunningWork.FolderName), ("loop-month", RunningWork.FolderName), (null, RunningWork.FolderName),
            ("judge-pick", RunningWork.WaitingFolderName), ("after-night", RunningWork.WaitingFolderName), ("loop-month", RunningWork.WaitingFolderName),
        })
        {
            using var root = new TemporaryDirectory();
            var holds = Path.Combine(root.Path, folder);

            Directory.CreateDirectory(holds);

            // Each held by another process, the night by its lock.
            IDisposable held = verb is null
                ? NightLock.Take(root.Path, "2021-01-04")!
                : new FileStream(Path.Combine(holds, verb + "-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            var output = new StringWriter();
            var asked = 0;

            using var run = await VerdictWait.BeginAsync(root.Path, SumsClock(0), output, (_, _) =>
            {
                asked++;

                // While it waits it stands under the waiting folder and names nothing under the running one.
                Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Waits(root.Path));
                Assert.DoesNotContain(RunningWork.Held(root.Path), one => one.Verb == VerdictWait.Verb);
                held.Dispose();

                return Task.CompletedTask;
            });

            Assert.NotNull(run);
            Assert.Equal(1, asked);
            Assert.Contains($"verdict-sums: waits until {(verb is null ? "the night" : RunningWork.WordsFor(verb))} has finished", output.ToString(), StringComparison.Ordinal);
            Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Held(root.Path));
            Assert.DoesNotContain((VerdictWait.Verb, Environment.ProcessId), RunningWork.Waits(root.Path));
        }
    }

    [Fact]
    public async Task ARunUnderWayStopsAtItsNextSafePointWhenARunItWaitsForAppearsAndTheMergeGuardLeavesItOut()
    {
        using var root = new TemporaryDirectory();
        var running = Path.Combine(root.Path, RunningWork.FolderName);
        var output = new StringWriter();
        var guard = new StringWriter();
        var asked = 0;
        FileStream? fill = null;

        // Nothing going: the run begins at once and names itself running, and a safe point goes on.
        using var run = await VerdictWait.BeginAsync(root.Path, SumsClock(0), output, async (_, _) =>
        {
            asked++;

            Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Waits(root.Path));
            Assert.DoesNotContain(RunningWork.Held(root.Path), one => one.Verb == VerdictWait.Verb);
            await new MergeGuard(root.Path, Path.Combine(root.Path, "no-store.db")).RunAsync(guard);
            fill?.Dispose();
        });

        Assert.NotNull(run);
        Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Held(root.Path));

        await run.SafePointAsync();

        Assert.Equal(0, asked);
        Assert.Equal(string.Empty, output.ToString());

        // A fill check appearing: the run stops at its next safe point, waits under the waiting folder, which the merge script's
        // guard leaves out saying so, and names itself running again once the fill check has finished.
        Directory.CreateDirectory(running);
        fill = new FileStream(Path.Combine(running, "fill-check-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        await run.SafePointAsync();

        Assert.Equal(1, asked);
        Assert.Contains("verdict-sums: stops at a safe point until the fill check has finished", output.ToString(), StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"writers: waiting, so not counted: the worker's verdict-sums, process {Environment.ProcessId}"), guard.ToString(), StringComparison.Ordinal);
        Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Held(root.Path));
        Assert.DoesNotContain((VerdictWait.Verb, Environment.ProcessId), RunningWork.Waits(root.Path));
    }

    [Fact]
    public async Task ASecondSumsRunStartedWhileOneWaitsOrRunsEndsAtOnceNamingIt()
    {
        foreach (var folder in new[] { RunningWork.WaitingFolderName, RunningWork.FolderName })
        {
            using var root = new TemporaryDirectory();

            Directory.CreateDirectory(Path.Combine(root.Path, folder));

            using var other = new FileStream(Path.Combine(root.Path, folder, VerdictWait.Verb + "-999999989.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            var output = new StringWriter();
            var asked = 0;

            Assert.Null(await VerdictWait.BeginAsync(root.Path, SumsClock(0), output, (_, _) =>
            {
                asked++;

                return Task.CompletedTask;
            }));
            Assert.Equal("verdict-sums: another sums run, process 999999989, is waiting or running, so this one ends", output.ToString().Trim());
            Assert.Equal(0, asked);
            Assert.DoesNotContain(RunningWork.Waits(root.Path), one => one.Process == Environment.ProcessId);
            Assert.DoesNotContain(RunningWork.Held(root.Path), one => one.Process == Environment.ProcessId);
        }
    }

    [Fact]
    public void BothMonthlyScriptsStartTheSumsOnceTheMonthlyRunHasEndedAndEachWindowsScriptHandsItsStepsToTheOneScript()
    {
        var monthly = File.ReadAllText(Repository.Tool("monthly"));
        var ran = monthly.IndexOf("dotnet \"$built\" loop-month \"${pass[@]}\" || ended=$?", StringComparison.Ordinal);
        var sums = monthly.IndexOf("bash \"$root/tools/scheduled\" verdict-sums", StringComparison.Ordinal);
        var exit = monthly.IndexOf("exit \"$ended\"", StringComparison.Ordinal);

        Assert.True(ran >= 0 && sums > ran && exit > sums, $"Read the monthly run at {ran}, the sums at {sums} and the exit at {exit}.");
        Assert.DoesNotContain("exec dotnet \"$built\" loop-month", monthly, StringComparison.Ordinal);

        // And the sums' script starts the month's winners once the sums have ended, a run over the proof page or a check starting none.
        // see: A month's winner that was missed has one reason of six and the months run from January 2019
        var summing = File.ReadAllText(Repository.Tool("verdict-sums"));
        var summed = summing.IndexOf("dotnet \"$built\" verdict-sums \"${pass[@]}\" || ended=$?", StringComparison.Ordinal);
        var stored = summing.IndexOf("if [ \"${#pass[@]}\" = 0 ]; then", StringComparison.Ordinal);
        var winners = summing.IndexOf("bash \"$root/tools/scheduled\" month-winners > /dev/null 2>&1 < /dev/null &", StringComparison.Ordinal);
        var ends = summing.IndexOf("exit \"$ended\"", StringComparison.Ordinal);

        Assert.True(summed >= 0 && stored > summed && winners > stored && ends > winners, $"Read the sums at {summed}, the winners at {winners} and the exit at {ends}.");
        Assert.DoesNotContain("exec dotnet \"$built\" verdict-sums", summing, StringComparison.Ordinal);
        Assert.DoesNotContain("month-winners", monthly, StringComparison.Ordinal);

        foreach (var (script, steps) in new[] { ("monthly.ps1", "monthly"), ("verdict-sums.ps1", "verdict-sums") })
        {
            var text = File.ReadAllText(Repository.Tool(script));

            Assert.Contains($"& (Join-Path $PSScriptRoot 'run-bash.ps1') '{steps}' @args", text, StringComparison.Ordinal);
            Assert.Contains("exit $LASTEXITCODE", text, StringComparison.Ordinal);
        }
    }

    // The sums ask for nothing needing a key, so their worker reads no secrets file: not one beside its build, and not the one
    // the monthly script names to its own worker and hands on in the environment to the sums it starts.
    [Fact]
    public void TheSumsWorkerReadsNoSecretsFileWhoeverStartedIt()
    {
        using var root = new TemporaryDirectory();

        var build = Path.Combine(root.Path, "build");
        var named = Path.Combine(root.Path, "named.json");

        Directory.CreateDirectory(build);
        File.WriteAllText(Path.Combine(build, "appsettings.json"), "{\"EquityBrief\":{\"DataRoot\":\"data\",\"SumsProbe\":\"beside the build\"}}");
        File.WriteAllText(Path.Combine(build, "appsettings.Secrets.json"), "{ \"EquityBrief\": { \"Key\": ");
        File.WriteAllText(named, "{ \"EquityBrief\": { \"Key\": ");

        // The worker's own configuration reads each of the two, and stops on either as it will not parse.
        Assert.Throws<InvalidOperationException>(() => Worker.WorkerConfiguration.Build(build, named));
        Assert.Throws<InvalidOperationException>(() => Worker.WorkerConfiguration.Build(build, null));

        // The sums' reads neither: the settings file beside the build, and the environment, which still wins, as the data
        // root a script exports does.
        var sums = Worker.WorkerConfiguration.WithoutSecrets(build);

        Assert.Equal("beside the build", sums["EquityBrief:SumsProbe"]);
        Assert.Equal(Environment.GetEnvironmentVariable("EquityBrief__DataRoot") ?? "data", sums[StoreLocation.DataRootKey]);
        Assert.Null(sums["EquityBrief:Key"]);

        // And the verb builds its configuration so, whoever started it.
        var program = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Program.cs"));
        var verb = System.Text.RegularExpressions.Regex.Match(program, @"static async Task<int> VerdictSumsVerb\(string\[\] args\)\s*\{.*?\n\}", System.Text.RegularExpressions.RegexOptions.Singleline).Value;

        Assert.Contains("WorkerConfiguration.WithoutSecrets(AppContext.BaseDirectory)", verb, StringComparison.Ordinal);
        Assert.DoesNotContain("Configuration()", verb, StringComparison.Ordinal);
    }

    [Fact]
    public void NoSourceTheVerdictSumsWriteOrChangeIsOneARulesVersionPins()
    {
        var pinned = CandidateEvaluators.All
            .SelectMany(evaluator => evaluator.OwnSources)
            .Concat(CandidateEvaluator.EvaluationSources)
            .Concat(Core.Loop.RuleHooks.Sources)
            .Concat(Core.Loop.RuleHooks.PlanWalkSources)
            .Concat(Worker.Rules.RuleVersionScorer.CodeVersionSources)
            .Concat(Worker.Filter.SwingFilter.CodeVersionSources)
            .Concat(LedgerSources.Select(path => Path.GetRelativePath(Repository.Root, path).Replace('\\', '/')))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        Assert.True(pinned.Length >= 100, $"Read {pinned.Length} pinned source(s), expected at least 100.");
        Assert.All(VerdictSumsSources, path => Assert.True(File.Exists(Path.Combine(Repository.Root, path)), path));
        Assert.Empty(VerdictSumsSources.Intersect(pinned, StringComparer.Ordinal));
    }

    [Fact]
    public void AWeeksResultIsReadAboveItsOwnBillAndAWeekWithNoBillDrawsNoSharpeRatio()
    {
        (DateOnly, decimal)[] values = [(new(2020, 1, 6), 100.5m), (new(2020, 1, 10), 101m), (new(2020, 1, 13), 100m), (new(2020, 1, 17), 100.495m)];

        // By hand: the weeks end on 10 and 17 January at 101 and 100.495, against 100 before them, so 0.01 and -0.005.
        var once = VerdictArithmetic.Of(values, 100m, [(new DateOnly(2020, 1, 10), 5.2)]);

        Assert.Equal([new DateOnly(2020, 1, 10), new DateOnly(2020, 1, 17)], once.Weeks.Select(week => week.Session));
        Assert.Equal(0.01, once.Weeks[0].Result, 15);
        Assert.Equal(-0.005, once.Weeks[1].Result, 15);
        Assert.Equal(0.001, once.Weeks[0].Bill!.Value, 15);
        Assert.Null(once.Weeks[1].Bill);
        Assert.Null(once.Sharpe);

        // Each week above its bill of 5.2 over 100 and over 52 is 0.009 and -0.006, their mean 0.0015 over their deviation of
        // 0.0075 times the root of 2, which times the root of 52 is the root of 1.04.
        var both = VerdictArithmetic.Of(values, 100m, [(new DateOnly(2020, 1, 10), 5.2), (new DateOnly(2020, 1, 17), 5.2)]);

        Assert.Equal(Math.Sqrt(1.04), both.Sharpe!.Value, 12);

        // The worst fall from 101 on 10 January to 100 on 13 January, not back by 17 January, four days after the low.
        Assert.Equal(1.0 / 101, both.Fall!.Fall, 15);
        Assert.Equal(new DateOnly(2020, 1, 10), both.Fall.High);
        Assert.Equal(new DateOnly(2020, 1, 13), both.Fall.Low);
        Assert.Null(both.Fall.Back);
        Assert.Equal(1, both.Fall.Weeks);

        // Short of a wait, the weeks alone.
        var waited = VerdictArithmetic.Of(values, 100m, [(new DateOnly(2020, 1, 10), 5.2), (new DateOnly(2020, 1, 17), 5.2)], wait: 3);

        Assert.Equal(2, waited.Weeks.Count);
        Assert.Null(waited.Sharpe);
        Assert.Null(waited.Fall);

        // A week's bill is the yield on its last session holding one, and none where its sessions hold none.
        Assert.Equal(new DateOnly(2020, 1, 13), VerdictArithmetic.WeekOf(new DateOnly(2020, 1, 17)));
        Assert.Equal(0.001, VerdictArithmetic.BillFor(new DateOnly(2020, 1, 17), [(new DateOnly(2020, 1, 15), 5.2)])!.Value, 15);
        Assert.Null(VerdictArithmetic.BillFor(new DateOnly(2020, 1, 17), [(new DateOnly(2020, 1, 10), 5.2)]));
    }

    // The captured year as recorded, one year refused and one answered in a form that cannot be read, each counted as asked.
    sealed class SumsFeed(ITreasuryYieldFeed inner, int refused = 0, int unreadable = 0) : ITreasuryYieldFeed
    {
        public int Requests { get; private set; }

        public async Task<IReadOnlyList<TreasuryYield>> YearAsync(int year, CancellationToken cancellation = default)
        {
            Requests++;

            return year == refused ? throw new ProviderRefusal("the Treasury answered 503", transient: true)
                : year == unreadable ? TreasuryYields.Parse("<html>the Treasury's page is being updated</html>")
                : await inner.YearAsync(year, cancellation);
        }
    }
}
