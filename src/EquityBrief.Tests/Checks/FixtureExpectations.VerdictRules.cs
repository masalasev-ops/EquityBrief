using System.Globalization;
using System.Text.Json;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Core.Verdicts;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the verdict sums over every live rule on every index, worked by hand. Over a constructed register of
// the three indexes the sums walk each one's live price families and its live book; a book's two halves are its holdings
// walked at its exit and its record box's points a month, the half to 2018 being rebuilt until its index's long ledger is
// and a book whose history holds no year before 2019 saying so; a price family whose long walk keeps no session a trade sold
// on keeps its record box's figure unwalked, the same figure the record box reads once a long run follows the rebuild; and
// the live line holds its figures back until its results reach its wait.
// see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock
// see: A half of the long history reads being rebuilt until a sums run follows its index's long ledger rebuild
public partial class FixtureExpectations
{
    static JsonElement RulesExpected => SumsExpected("rules");

    // Every weekday from 2005-01-03 to 2020-12-31, each read as a session.
    static DateOnly[] RulesCalendar() =>
    [
        .. Enumerable.Range(0, new DateOnly(2020, 12, 31).DayNumber - new DateOnly(2005, 1, 3).DayNumber + 1)
            .Select(day => new DateOnly(2005, 1, 3).AddDays(day))
            .Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday),
    ];

    static LoopRead RulesRead(string index, DateOnly[] calendar) =>
        new(index, null!, [], [], null!, null!, new Dictionary<string, IReadOnlyList<FiledIncome>>(), calendar, 0, LoopFolds.Of(calendar, calendar[^1], LongTest.PriceFirstTestYear), Long: true);

    static RegisterRow RulesRow(long id, string candidate, string evaluator) =>
        new(id, candidate, candidate, "test", evaluator, "{}", "v", "registered", null, new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero), "constructed");

    static IReadOnlyList<RegisterRow> RulesRegister() =>
    [
        .. RulesExpected.GetProperty("constructed").GetProperty("register").EnumerateArray()
            .Select((row, at) => RulesRow(at + 1, row.GetProperty("candidate").GetString()!, row.GetProperty("evaluator").GetString()!)),
    ];

    [Fact]
    public void TheSumsWalkEachIndexsLivePriceFamiliesAndItsLiveBook()
    {
        var register = RulesRegister();

        foreach (var index in WalkForwardTester.Indices)
        {
            var expected = RulesExpected.GetProperty("rules").GetProperty(index);
            var (prices, books) = VerdictSums.Rules(register, new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero), index);

            Assert.Equal(expected.GetProperty("prices").EnumerateArray().Select(one => one.GetString()), prices);
            Assert.Equal(expected.GetProperty("books").EnumerateArray().Select(one => one.GetString()), books.Select(book => book.Family));
        }
    }

    // The constructed book: AAA and BBB's closes, the holdings of its record with what its account did with each, and the five months
    // the expectations state.
    static (HeavyweightTape Tape, (IReadOnlyList<HeavyweightTrade> Costed, IReadOnlyList<(int Opens, double? Edge)> Months, Func<IReadOnlyList<BookFill>>? Fills) Book) RulesBook(DateOnly[] calendar)
    {
        int At(string day) => Array.IndexOf(calendar, DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture));

        var raised = At("2020-06-01");
        double[] aaa = [.. calendar.Select((_, at) => at == calendar.Length - 1 ? 60.50 : at >= raised ? 55.00 : 50.00)];
        double[] bbb = [.. calendar.Select(_ => 20.00)];
        var sessionAt = calendar.Select((day, at) => (day, at)).ToDictionary(one => one.day, one => one.at);

        Lazy<SweepSeries> BarsOf(string ticker, double[] closes) => new(() => SweepColumns.Series(
            new SweepName(ticker, [.. closes.Select((close, at) => Core.Prices.Statistic.ToPrice(close) is var price ? new SweepBar(calendar[at], price, price, price, 1_000, price, price) : default)], [(null, null)], []),
            sessionAt));

        var tape = new HeavyweightTape
        {
            Tickers = ["AAA", "BBB"],
            Calendar = calendar,
            Close = [aaa, bbb],
            Average200 = [aaa, bbb],
            Member = [[.. calendar.Select(_ => true)], [.. calendar.Select(_ => true)]],
            LastMemberClose = [[.. calendar.Select((_, at) => at)], [.. calendar.Select((_, at) => at)]],
            Index = [.. calendar.Select(_ => 1000.0)],
            First = 0,
            Series = [BarsOf("AAA", aaa), BarsOf("BBB", bbb)],
        };
        var book = RulesExpected.GetProperty("constructed").GetProperty("book");
        HeavyweightTrade[] costed =
        [
            .. book.GetProperty("trades").EnumerateArray().Select(trade => new HeavyweightTrade(
                Array.IndexOf(tape.Tickers, trade.GetProperty("ticker").GetString()),
                "Financials",
                At(trade.GetProperty("entry").GetString()!),
                trade.GetProperty("end").ValueKind == JsonValueKind.Null ? null : At(trade.GetProperty("end").GetString()!),
                null,
                Number(trade.GetProperty("result")),
                Number(trade.GetProperty("cut")),
                null,
                null,
                -1)),
        ];
        (int Opens, double? Edge)[] months = [.. book.GetProperty("months").EnumerateArray().Select(month => (At(month[0].GetString()!), Number(month[1])))];

        (int, double)? Priced(JsonElement fill, string day, string price) =>
            fill.TryGetProperty(day, out var on) ? (At(on.GetString()!), fill.GetProperty(price).GetDouble()) : null;

        BookFill[] fills =
        [
            .. book.GetProperty("trades").EnumerateArray().Select(trade => trade.GetProperty("fill")).Select((fill, at) => new BookFill(costed[at])
            {
                NotBought = fill.TryGetProperty("notBought", out var why) ? why.GetString() : null,
                Bought = Priced(fill, "bought", "at"),
                Half = Priced(fill, "half", "halfFor"),
                Sold = Priced(fill, "sold", "for"),
                Cost = fill.TryGetProperty("cost", out var cost) ? cost.GetDouble() : 0,
            }),
        ];

        return (tape, (costed, months, () => fills));
    }

    static double? Number(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetDouble();

    static void AssertRulesPicks(JsonElement expected, VerdictLine line)
    {
        var picks = expected.EnumerateArray().ToArray();

        Assert.Equal(picks.Length, line.Rows.Count);

        for (var at = 0; at < picks.Length; at++)
        {
            var (pick, taken) = line.Rows[at];
            var want = picks[at];
            string? Day(DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string? Text(string name) => want.GetProperty(name).ValueKind == JsonValueKind.Null ? null : want.GetProperty(name).GetString();

            Assert.Equal(Text("ticker"), pick.Ticker);
            Assert.Equal(Text("listed"), Day(pick.Listed));
            Assert.Equal(Text("bought"), Day(pick.Bought));
            Assert.Equal(Text("sold"), Day(pick.Sold));
            AssertSumsNumber(want.GetProperty("result"), pick.Result);
            AssertSumsNumber(want.GetProperty("benchmark"), pick.Benchmark);
            AssertSumsNumber(want.GetProperty("edge"), pick.Edge);
            Assert.Equal(Text("buy"), pick.Buy?.ToString("0.00", CultureInfo.InvariantCulture));
            Assert.Equal(Text("sale"), pick.Sale?.ToString("0.00", CultureInfo.InvariantCulture));
            Assert.Null(pick.Stop);
            Assert.Equal(want.GetProperty("shares").GetInt64(), taken?.Shares ?? 0);
            Assert.Equal(Text("taken"), VerdictSums.TakenWords(pick, taken));
        }
    }

    // A book's two halves over the constructed tape: from 2019 its holdings chosen from then, each bought, sold in part and sold as
    // its own order did and one whose order never filled no trade, and its record box's points a month from the year it is judged
    // from; to 2018, once its index's long ledger is rebuilt, its holdings chosen from its family's first test year and its points
    // a month over those years, and before that the half being rebuilt with no holding walked; the S&P 500's heavyweights, judged
    // from 2023, holding no year before 2019; and a book walked with no order of its account refused.
    [Fact]
    public void ABooksHalvesAreItsHoldingsAsItsOrdersBoughtAndSoldThemAndItsRecordBoxsPointsAMonth()
    {
        var calendar = RulesCalendar();
        var (tape, book) = RulesBook(calendar);
        var months = book.Months;
        var expected = RulesExpected.GetProperty("qualityOnMid");
        var holdings = RulesExpected.GetProperty("constructed").GetProperty("book").GetProperty("holdings").GetInt32();
        var mid = RulesRead("MID", calendar);
        var (recent, rebuilt) = VerdictWalks.BookHalves(mid, QualityRule.Name, tape, book, holdings, rebuilt: true, _ => { });
        var (_, notRebuilt) = VerdictWalks.BookHalves(mid, QualityRule.Name, tape, book, holdings, rebuilt: false, _ => { });

        Assert.Equal([BuyRanges.Above], rebuilt.Picks.Select(pick => pick.NoTrade).OfType<string>());
        Assert.Throws<InvalidOperationException>(() => VerdictWalks.BookHalves(mid, QualityRule.Name, tape, (book.Costed, months, null), holdings, rebuilt: true, _ => { }));

        foreach (var (name, half) in new[] { ("recent", recent), ("longRebuilt", rebuilt) })
        {
            var want = expected.GetProperty(name);
            var line = VerdictSums.Line("MID", QualityRule.Name, half, [], []);

            Assert.Equal(want.GetProperty("state").GetString(), line.State);
            AssertSumsNumber(want.GetProperty("record"), line.RecordEdge);
            Assert.Equal(want.GetProperty("months").GetInt32(), line.Counted);
            AssertRulesPicks(want.GetProperty("picks"), line);
            Assert.Equal(SumsMoney(want.GetProperty("endValue").GetString()!), VerdictSums.Value(line.Walk!.Values[^1].Value));

            // The record box's figure is the books' own test's over the same months.
            var (from, through) = name == "recent" ? (RuleTests.BookSplit(QualityRule.Name, "MID").From, int.MaxValue) : (LongTest.FirstTestYear(QualityRule.Name, "MID"), 2018);

            Assert.Equal(WalkForwardTester.BookRecord(mid, months, from, through), (line.Counted, line.RecordEdge));
        }

        var unbuilt = VerdictSums.Line("MID", QualityRule.Name, notRebuilt, [], []);

        Assert.Equal(expected.GetProperty("longNotRebuilt").GetProperty("state").GetString(), unbuilt.State);
        Assert.Equal(expected.GetProperty("longNotRebuilt").GetProperty("picks").GetInt32(), unbuilt.Rows.Count);
        Assert.Null(unbuilt.Walk);

        var heavyweights = RulesExpected.GetProperty("heavyweightsOnGspc");
        var (gspcRecent, gspcLong) = VerdictWalks.BookHalves(RulesRead("GSPC", calendar), HeavyweightRule.Name, tape, book, holdings, rebuilt: true, _ => { });
        var longLine = VerdictSums.Line("GSPC", HeavyweightRule.Name, gspcLong, [], []);

        Assert.Equal(heavyweights.GetProperty("long").GetProperty("state").GetString(), longLine.State);
        Assert.Equal(heavyweights.GetProperty("long").GetProperty("why").GetString(), longLine.Why);
        AssertSumsNumber(heavyweights.GetProperty("recent").GetProperty("record"), gspcRecent.Edge);
        Assert.Equal(heavyweights.GetProperty("recent").GetProperty("months").GetInt32(), gspcRecent.Counted);
    }

    // The S&P 400 drift's long walk, whose units keep no session a trade sold on: its half is not walked and keeps the record
    // box's figure, a unit past 20 risks counted as none. Its index's long ledger reads rebuilt only once a build of it is
    // followed by a long run of the family, and the figure the record box then reads off that run is the half's.
    [Fact]
    public async Task APriceFamilysLongHalfKeepsTheRecordBoxsFigureAndReadsRebuiltOnlyAfterALongRunFollowsTheBuild()
    {
        var calendar = RulesCalendar();
        var read = RulesRead("MID", calendar);
        var row = RulesRow(3, "the live S&P 400 drift rule", "drift-400");
        (int Entry, double? Edge)[] units = [.. Enumerable.Range(0, calendar.Length).Where(at => at % 21 == 0).Select(at => (at, (double?)((at / 21) % 3 == 0 ? 0.6 : -0.2)))];
        var spiked = Array.FindIndex(units, unit => calendar[unit.Entry].Year == 2017);

        units[spiked] = (units[spiked].Entry, 25.0);

        var rule = new RuleUnderTest(DriftRule.Name, row.Candidate, RuleTests.Live, row.Rule, LoopProcedures.Risks, 10, units);
        var half = VerdictWalks.HalfOf(VerdictHalf.Long, read, [rule], [row], new Dictionary<string, LoopChange>(), DriftRule.Name, _ => { });
        var line = VerdictSums.Line("MID", DriftRule.Name, half, [], []);
        var expected = RulesExpected.GetProperty("driftOnMidLong");

        Assert.Equal(expected.GetProperty("state").GetString(), line.State);
        Assert.Equal(VerdictWalks.NoSaleSession, line.Why);
        AssertSumsNumber(expected.GetProperty("record"), line.RecordEdge);
        Assert.Equal(expected.GetProperty("counted").GetInt32(), line.Counted);

        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var sums = new VerdictSums(clock, store.DatabaseFile, store.Root, RecordedTreasuryYieldFeed.FromFolder(SumsFixture));

        Assert.False(await sums.RebuiltAsync("MID", DriftRule.Name));

        store.Execute(@"
            INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
            VALUES ('ledger-build-long-MID-20261201T000000Z', 'ledger-build-long', '2026-12-01T00:00:00.000Z', '2026-12-01T05:00:00.000Z', 'ok', 1, 0, 0, '0', 'constructed');");

        Assert.False(await sums.RebuiltAsync("MID", DriftRule.Name));

        var tester = new WalkForwardTester(clock, store.DatabaseFile, store.Root, new StringWriter());
        var started = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

        await tester.WriteRulesAsync("loop-rules-long-MID-20261205T120000Z", "2026-12", "MID", calendar[^1], started, read.Folds.Count, RuleTests.JudgeLong(read, [rule]), calendar, 0, history: LongTest.Long);

        Assert.True(await sums.RebuiltAsync("MID", DriftRule.Name));

        store.Execute(@"
            INSERT INTO plan_point (run_id, index_code, family, through, setups, picks, traded_later_edge_per_pick, traded_later_picks)
            VALUES ('plan-points-MID-20261205T130000Z', 'MID', 'drift', '2020-12-31', 1, 1, 0.1, 1);");

        var record = (await new ReadApi(store.DatabaseFile, clock).SetupRecordsAsync()).Of("MID", DriftRule.Name);

        Assert.NotNull(record);
        Assert.Equal(line.Counted, record.LongPicks);
        Assert.Equal(line.RecordEdge!.Value, record.LongEdge!.Value, 12);
    }

    // The live line's results counted from the account's first session, a week a result: a week short of the wait draws no
    // Sharpe ratio and no worst fall, and the week that reaches it draws both.
    [Fact]
    public void TheLiveLinesResultsAreCountedFromItsFirstSessionAndItsFiguresWaitForTheWait()
    {
        var expected = RulesExpected.GetProperty("liveLine");
        var first = DateOnly.ParseExact(expected.GetProperty("firstSession").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var throughs = expected.GetProperty("through").EnumerateArray().Select(one => DateOnly.ParseExact(one.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray();
        var weeks = expected.GetProperty("weeks").EnumerateArray().Select(one => one.GetInt32()).ToArray();
        var drawn = expected.GetProperty("drawn").EnumerateArray().Select(one => one.GetBoolean()).ToArray();

        Assert.Equal(VerdictArithmetic.LiveLineWait, weeks[^1]);

        for (var at = 0; at < throughs.Length; at++)
        {
            (DateOnly Session, decimal Value)[] values =
            [
                .. Enumerable.Range(0, throughs[at].DayNumber - first.DayNumber + 1)
                    .Select(day => first.AddDays(day))
                    .Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                    .Select((day, number) => (day, 100_000m + (number % 2 == 0 ? 250m : -150m) + (number * 10m))),
            ];
            var figures = VerdictArithmetic.Of(values, 100_000m, [.. values.Select(one => (one.Session, 4.5))], VerdictArithmetic.LiveLineWait);

            Assert.Equal(weeks[at], figures.Weeks.Count);
            Assert.Equal(drawn[at], figures.Sharpe is not null);
            Assert.Equal(drawn[at], figures.Fall is not null);
        }
    }
}
