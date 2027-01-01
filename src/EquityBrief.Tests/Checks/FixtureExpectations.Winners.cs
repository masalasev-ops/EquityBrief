using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Winners;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Winners;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a month's ten and the one reason for each, worked by hand from the prices, the orders and the trades of two
// constructed months: March 2019 on the S&P 400, whose ten hold every reason a past month can have before the 8:30 check, and December
// 2026 on the S&P 500, which holds that one too, a price an order waited at and a holding half sold.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
// see: A month to December 2026 shows what today's settings would have done and a later one what the paper accounts did
public partial class FixtureExpectations
{
    internal static readonly string[] WinnerClaims =
    [
        CheckReach.Key("15.31 The month's winners", "The ten stocks that rose most"),
        CheckReach.Key("15.31 The month's winners", "The reasons and their counts"),
        CheckReach.Key("15.31 The month's winners", "The months of a year"),
    ];

    static readonly DateOnly WinnerMarch = new(2019, 3, 1);

    static readonly DateOnly WinnerDecember = new(2026, 12, 1);

    // A stock at one price until the day of each step, which opens at the first price and closes at the second and stands there until the
    // next; every day trades a dollar above and a dollar under its own open and close, so a flat stock's typical daily move is $2.00.
    sealed record WinnerPath(string Ticker, decimal From, params (string Day, decimal Open, decimal Close)[] Steps)
    {
        public (decimal Open, decimal Close) On(DateOnly day)
        {
            var last = Steps.LastOrDefault(step => string.CompareOrdinal(step.Day, Text(day)) <= 0);

            return last.Day is null ? (From, From) : last.Day == Text(day) ? (last.Open, last.Close) : (last.Close, last.Close);
        }

        public string Row(DateOnly day)
        {
            var (open, close) = On(day);

            return FormattableString.Invariant($"('{Ticker}', '{Text(day)}', '{open}', '{Math.Max(open, close) + 1m}', '{Math.Min(open, close) - 1m}', '{close}', '{close}', 1000, 'r')");
        }
    }

    // An order as the sums store it: taken where it holds shares, else why it bought nothing.
    sealed record SummedOrder(string Family, string Ticker, string Listed, string? Bought = null, decimal? Buy = null, decimal? Stop = null, long Shares = 0, string? Sold = null, decimal? Sale = null, string Taken = "taken", string? Why = null, string Half = "recent");

    static void SumsStored(TemporaryStore store, string run, string index, string through, IReadOnlyDictionary<string, decimal> ends, IReadOnlyList<SummedOrder> orders, string outcome = "ok")
    {
        static object[] Cell(object? value) => value is null ? [] : [value];

        var rows = new List<string>
        {
            RowOf("run_log", ("run_id", run), ("stage", "verdict-sums"), ("started_at", "2027-01-02T12:00:00Z"), ("outcome", outcome)),
        };

        rows.AddRange(ends.Select(one => RowOf(
            "verdict_account",
            ("run_id", run), ("index_code", index), ("family", one.Key), ("half", "recent"), ("state", "walked"), ("first_session", "2019-01-02"), ("last_session", through),
            ("picks", 1), ("counted", 1), ("taken", 1), ("no_cash", 0), ("skipped", 0), ("no_trade", 0), ("weeks", 1), ("start_value", "100000"),
            ("end_value", one.Value.ToString(CultureInfo.InvariantCulture)), ("fund", "the fund"), ("worked_at", "2027-01-02T12:00:00Z"))));
        rows.AddRange(orders.Select((order, at) => RowOf(
            "verdict_trade",
            [
                ("run_id", run), ("index_code", index), ("family", order.Family), ("half", order.Half), ("ordinal", at), ("ticker", order.Ticker), ("listed", order.Listed),
                ("share_count", order.Shares), ("taken", order.Taken),
                .. Cell(order.Bought).Select(value => ("bought", value)), .. Cell(order.Sold).Select(value => ("sold", value)),
                .. Cell(order.Buy is { } buy ? AtMost(buy) : null).Select(value => ("buy", value)), .. Cell(order.Stop is { } stop ? AtMost(stop) : null).Select(value => ("stop", value)),
                .. Cell(order.Sale is { } sale ? AtMost(sale) : null).Select(value => ("sale", value)), .. Cell(order.Why).Select(value => ("why", value)),
            ])));
        store.Execute(string.Join("\n", rows));
    }

    static string AtMost(decimal price) => price.ToString("0.####", CultureInfo.InvariantCulture);

    static void WinnerHistory(TemporaryStore store, string index, IReadOnlyList<DateOnly> calendar, IReadOnlyList<WinnerPath> paths, Func<WinnerPath, DateOnly, bool>? trades = null, Func<WinnerPath, DateOnly>? joined = null) =>
        ChangeStore(
            store,
            calendar,
            paths.Select(path => ChangeSpan(index, path.Ticker, joined?.Invoke(path) ?? calendar[0], null)),
            paths.SelectMany(path => calendar.Where(day => trades?.Invoke(path, day) ?? true).Select(path.Row)));

    static readonly IReadOnlyDictionary<string, decimal> NothingTraded = SharedPaper.Turns.ToDictionary(family => family, _ => 100_000m, StringComparer.Ordinal);

    // Each of the ten in the words the page gives it, with what it came to.
    static string[] WinnersSaid(IEnumerable<MonthWinner> rows) =>
    [
        .. rows.Select(row => FormattableString.Invariant($"{row.Place} {row.Ticker} {Math.Round(row.Rose * 100, 4)}% {row.Reason}")
            + (row.Made is { } made ? " " + AtMost(made) : string.Empty)
            + (WinnerWords.Said(row) is { } said ? " | " + said : string.Empty)
            + (WinnerWords.Picker(row) is { } picker ? " | " + picker : string.Empty)),
    ];

    // Each stock stands at $100.00 as March 2019 begins but XPEN, at $12,000. JOIN joined the index on 11 March and GAPP traded nothing
    // from February to 11 March, so neither is counted; SLOW is the eleventh.
    static readonly WinnerPath[] WinnerMarchPaths =
    [
        new("CATC", 100m, ("2019-03-04", 102m, 103m), ("2019-03-15", 125m, 125m), ("2019-03-29", 138m, 140m)),
        new("NONE", 100m, ("2019-03-05", 120m, 120m), ("2019-03-29", 135m, 135m)),
        new("NEAR", 100m, ("2019-03-01", 104m, 104m), ("2019-03-04", 103.50m, 103.50m), ("2019-03-11", 120m, 120m), ("2019-03-29", 130m, 130m)),
        new("UNDR", 100m, ("2019-03-01", 95m, 99m), ("2019-03-04", 110m, 110m), ("2019-03-29", 128m, 128m)),
        new("CASH", 100m, ("2019-03-05", 104m, 104m), ("2019-03-29", 125m, 125m)),
        new("LATE", 100m, ("2019-03-11", 110m, 110m), ("2019-03-20", 115m, 116m), ("2019-03-29", 122m, 122m), ("2019-04-05", 121m, 119m)),
        new("EARL", 100m, ("2019-03-01", 101m, 101m), ("2019-03-08", 105m, 109m), ("2019-03-29", 120m, 120m)),
        new("TWOS", 100m, ("2019-03-01", 101m, 101m), ("2019-03-04", 103m, 103m), ("2019-03-05", 102m, 102m), ("2019-03-29", 118m, 118m)),
        new("TWIC", 100m, ("2019-03-01", 100.50m, 100.50m), ("2019-03-06", 104m, 104m), ("2019-03-11", 106m, 106m), ("2019-03-20", 111m, 111m), ("2019-03-29", 116m, 116m)),
        new("XPEN", 12_000m, ("2019-03-06", 12_300m, 12_300m), ("2019-03-29", 13_680m, 13_680m)),
        new("SLOW", 100m, ("2019-03-29", 110m, 110m)),
        new("BIGG", 100m),
        new("JOIN", 100m, ("2019-03-20", 150m, 150m)),
        new("GAPP", 100m, ("2019-03-12", 160m, 160m), ("2019-03-29", 170m, 170m)),
    ];

    // What each strategy's past account did by the sums of 10 April. Bounce pays 0.2% a round trip and its stored sales hold it, EARL's
    // 105.00 less 0.202. CATC split two for one since the sums, which hold it at $204.00 and 49 shares. Breakout's 910 shares of BIGG
    // and 80 of TWOS leave $760.00 on 5 March.
    static readonly SummedOrder[] WinnerMarchOrders =
    [
        new(SetupFamilies.Pullback, "EARL", "2019-02-28", "2019-03-01", 101m, 95m, 99, "2019-03-08", 104.798m),
        new(SetupFamilies.Pullback, "TWOS", "2019-02-28", "2019-03-01", 101m, 95m, 99, "2019-03-05", 101.798m),
        new(SetupFamilies.Pullback, "TWIC", "2019-02-28", "2019-03-01", 100.50m, 95m, 99, "2019-03-06", 103.799m),
        new(SetupFamilies.Pullback, "CATC", "2019-03-01", "2019-03-04", 204m, 192m, 49),
        new(SetupFamilies.Pullback, "TWIC", "2019-03-08", "2019-03-11", 106m, 100m, 94, "2019-03-20", 110.788m),
        new(BreakoutRule.Name, "BIGG", "2019-02-01", "2019-02-04", 100m, 90m, 910),
        new(BreakoutRule.Name, "TWOS", "2019-03-01", "2019-03-04", 103m, 97m, 80),
        new(BreakoutRule.Name, "CASH", "2019-03-04", "2019-03-05", 104m, 98m, Taken: "no cash", Why: PaperAccount.UnderTheCash),
        new(DriftRule.Name, "XPEN", "2019-03-05", "2019-03-06", 12_300m, 12_000m, Taken: "skipped", Why: PaperAccount.NotSized),
        new(DriftRule.Name, "LATE", "2019-03-19", "2019-03-20", 115m, 109m, 86, "2019-04-05", 120.77m),
        new(QualityRule.Name, "NEAR", "2019-02-28", Taken: "no trade", Why: "its price never came"),
        new(ImprovingRule.Name, "UNDR", "2019-02-28", Taken: "no trade", Why: "its price never came"),
        new(PickerWalked.Running, "NONE", "2019-03-05", "2019-03-06", 120m, 110m, 50, Half: "live"),
    ];

    // Bounce's account holds CATC at $140.00 and its four sales net of their cost: 100,000 - 49,907.50 + 13,720 + 10,375.002 +
    // 10,078.002 + 10,276.101 + 10,414.072. Breakout's holds BIGG at $100.00 and TWOS at $118.00, and Strong earnings' made 86 at 5.77.
    static readonly IReadOnlyDictionary<string, decimal> WinnerMarchEnds = new Dictionary<string, decimal>(NothingTraded, StringComparer.Ordinal)
    {
        [SetupFamilies.Pullback] = 104_955.677m, [BreakoutRule.Name] = 101_200m, [DriftRule.Name] = 100_496.22m,
    };

    static TemporaryStore WinnerMarchStore(IReadOnlyDictionary<string, decimal>? ends = null)
    {
        var store = new TemporaryStore().Migrated();

        WinnerHistory(
            store, "MID", Weekdays(new DateOnly(2018, 10, 1), new DateOnly(2019, 4, 30)), WinnerMarchPaths,
            (path, day) => path.Ticker != "GAPP" || day.Month is not (2 or 3) || day >= new DateOnly(2019, 3, 12),
            path => path.Ticker == "JOIN" ? new DateOnly(2019, 3, 11) : new DateOnly(2018, 10, 1));
        SumsStored(store, "sums", "MID", "2019-04-10", ends ?? WinnerMarchEnds, WinnerMarchOrders);

        return store;
    }

    static readonly string[] WinnerMarchSaid =
    [
        "1 CATC 40% caught 3714.004 | Bounce in an uptrend bought it on 4 Mar at $102.00, when it had risen 2%, and still held it at the end of the month.",
        "2 NONE 35% not-picked | The AI stock picker bought it on 6 Mar.",
        "3 NEAR 30% not-reached | Quality at a fair price picked it on 28 Feb and would pay up to $101.00. Its lowest price that month, while the order stood, was $102.50, on 4 Mar.",
        "4 UNDR 28% not-reached | Fundamentals picked it on 28 Feb and would pay $96.00 to $101.00. It opened at $95.00 on 1 Mar, under the least it would pay.",
        "5 CASH 25% no-cash | Breakout picked it on 4 Mar. When it could have bought on 5 Mar, its account had $760.00 left, too little for the trade.",
        "6 LATE 22% too-late 592.11 | Strong earnings bought it on 20 Mar at $115.00, when it had risen 15%, and still held it at the end of the month.",
        "7 EARL 20% too-early 376.002 | Bounce in an uptrend bought it on 1 Mar at $101.00, when it had risen 1%. It sold it on 8 Mar at $105.00. It rose another 14% after that.",
        "8 TWOS 18% caught 1200 | Breakout bought it on 4 Mar at $103.00, when it had risen 3%, and still held it at the end of the month.",
        "9 TWIC 16% caught 776.673 | Bounce in an uptrend bought it on 11 Mar at $106.00, when it had risen 6%. It sold it on 20 Mar at $111.00. It traded TWIC 2 times that month.",
        "10 XPEN 14% no-cash | Strong earnings picked it on 5 Mar. When it could have bought on 6 Mar, one share cost more than it puts into one stock.",
    ];

    [Fact]
    public async Task AMonthsTenAndTheOneReasonForEachWorkedByHandFromItsPricesAndOrders()
    {
        using var store = WinnerMarchStore();
        var said = new List<string>();
        var rows = await new PastWinners(store.DatabaseFile, said.Add).OfAsync("MID", [WinnerMarch, WinnerMarch.AddMonths(1)], new DateTimeOffset(2019, 5, 2, 12, 0, 0, TimeSpan.Zero), CancellationToken.None);

        Assert.Equal(WinnerMarchSaid, WinnersSaid(rows));
        Assert.All(rows, row => Assert.Equal(("MID", WinnerMarch, new DateOnly(2019, 2, 28), new DateOnly(2019, 3, 29)), (row.Index, row.Month, row.From, row.To)));

        // April is worked by no one: the sums reach its 10th.
        Assert.Contains("month-winners: April 2019 on MID is not worked, the sums reaching 2019-04-10 alone", said);
        Assert.Contains("month-winners: Bounce in an uptrend on MID: 5 trades, its account ends with $104,956 here and $104,956 in the sums", said);
    }

    // An account that does not come out at what the sums stored, a line the sums never walked and a store no sums ran on each leave the
    // months unworked, and a run of the sums that failed is passed over for the one before it.
    [Fact]
    public async Task APastMonthIsRefusedWhereItsAccountsDoNotComeOutAtWhatTheSumsStored()
    {
        static Task<IReadOnlyList<MonthWinner>> Worked(TemporaryStore store) =>
            new PastWinners(store.DatabaseFile, _ => { }).OfAsync("MID", [WinnerMarch], new DateTimeOffset(2019, 5, 2, 12, 0, 0, TimeSpan.Zero), CancellationToken.None);

        using (var apart = WinnerMarchStore(new Dictionary<string, decimal>(WinnerMarchEnds, StringComparer.Ordinal) { [SetupFamilies.Pullback] = 106_100m }))
        {
            Assert.StartsWith("Bounce in an uptrend's past account on MID does not come out at what the sums stored", (await Assert.ThrowsAsync<InvalidOperationException>(() => Worked(apart))).Message, StringComparison.Ordinal);
        }

        using (var without = WinnerMarchStore(WinnerMarchEnds.Where(one => one.Key != QualityRule.Name).ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal)))
        {
            Assert.StartsWith("the newest verdict sums hold no past account on MID of Quality at a fair price,", (await Assert.ThrowsAsync<InvalidOperationException>(() => Worked(without))).Message, StringComparison.Ordinal);
        }

        using var store = WinnerMarchStore();

        SumsStored(store, "sums-failed", "MID", "2019-04-10", NothingTraded, [], "failed");
        Assert.Equal(WinnerMarchSaid, WinnersSaid(await Worked(store)));
    }

    // HALF, WAIT and NEWS stand at $100.00 as December 2026 begins. HALF closes at $107.00 on the 8th, past the $106.00 that sells half
    // of it, and the rest sells at $104.00 on the 15th. WAIT falls to $98.50 at the lowest.
    static readonly WinnerPath[] WinnerDecemberPaths =
    [
        new("HALF", 100m, ("2026-12-08", 103m, 107m), ("2026-12-09", 108m, 105m), ("2026-12-15", 104m, 102m), ("2026-12-31", 140m, 140m)),
        new("WAIT", 100m, ("2026-12-04", 103m, 103m), ("2026-12-10", 99.50m, 99.50m), ("2026-12-11", 110m, 110m), ("2026-12-31", 130m, 130m)),
        new("NEWS", 100m, ("2026-12-09", 101m, 101m), ("2026-12-31", 125m, 125m)),
        new("DOWN", 100m, ("2026-12-14", 90m, 90m)),
        new("FLAT", 100m),
    ];

    // Bounce buys a little over a typical day under the close within 20 sessions, which is $97.74; Fundamentals sells half once it has made
    // half as much again as its risk of two typical days; and Strong earnings bought NEWS in the sums on a morning its news held it.
    static TemporaryStore WinnerDecemberStore(DateOnly through)
    {
        var store = new TemporaryStore().Migrated();
        var plan = PlanPrices.Named("1.13 typical days under the close within 20 sessions, 4 typical days under the buy, the first band above")!;
        var parameters = new Dictionary<string, double>(SwingFilterRule.ParametersOf(VersionFive), StringComparer.Ordinal);

        foreach (var (name, value) in PlanHook.ParametersOf(plan))
        {
            parameters[name] = value;
        }

        WinnerHistory(store, "GSPC", Weekdays(new DateOnly(2026, 8, 3), through), WinnerDecemberPaths);
        store.Execute(string.Join("\n",
            RowOf(
                "candidate_register",
                ("id", 1), ("candidate", SwingFamily.LiveCandidate("1")), ("rule", "pullback"), ("test", "constructed"), ("evaluator", SwingFilterRule.EvaluatorName),
                ("parameters", CandidateEvaluator.Write(parameters)), ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2026-11-15T20:00:00Z")),
            RowOf(
                "order_news",
                ("session_date", "2026-12-09"), ("slot", OrderNewsDays.MorningSlot), ("index_code", "GSPC"), ("who", "strong earnings on the S&P 500"), ("ticker", "NEWS"), ("listed", "2026-12-08"),
                ("run_id", "morning"), ("family", DriftRule.Name), ("last_day", "2026-12-31"), ("stops", 1), ("binds", 1), ("state", "held"), ("reasons", "bad-news, results"), ("detail", "{}"), ("pin", 1),
                ("read_at", "2026-12-09T13:31:00Z"))));
        SumsStored(
            store, "sums", "GSPC", Text(through),
            new Dictionary<string, decimal>(NothingTraded, StringComparer.Ordinal) { [ImprovingRule.Name] = 100_580m, [DriftRule.Name] = through.Day == 31 ? 102_400m : 100_000m },
            [
                new(ImprovingRule.Name, "HALF", "2026-12-01", "2026-12-02", 100m, 96m, 100, "2026-12-15", 105.80m),
                new(SetupFamilies.Pullback, "WAIT", "2026-12-03", Taken: "no trade", Why: "its price never came"),
                new(DriftRule.Name, "NEWS", "2026-12-08", "2026-12-09", 101m, 95m, 100),
            ]);

        return store;
    }

    [Fact]
    public async Task APastMonthReadsAPriceAnOrderWaitedAtAHalfSoldAndAMorningTheNewsHeld()
    {
        using var store = WinnerDecemberStore(new DateOnly(2026, 12, 31));
        var at = new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(
            [
                "1 HALF 40% too-early 580 | Fundamentals bought it on 2 Dec at $100.00. It sold part of it on 9 Dec at $108.00 and the rest on 15 Dec at $104.00. It rose another 35% after that.",
                "2 WAIT 30% not-reached | Bounce in an uptrend picked it on 3 Dec and waited for $97.74. The lowest it fell was $98.50, on 10 Dec.",
                "3 NEWS 25% held-back | Strong earnings was set to buy it at $101.00. The 8:30 check stopped the order on 9 Dec: bad news of its company and its results were due.",
            ],
            WinnersSaid(await new PastWinners(store.DatabaseFile, _ => { }).OfAsync("GSPC", [WinnerDecember], at, CancellationToken.None)));

        // A store whose newest night is the 30th holds all of December but its last day, so the month is not worked from it.
        using var unfinished = WinnerDecemberStore(new DateOnly(2026, 12, 30));
        var said = new List<string>();

        Assert.Empty(await new PastWinners(unfinished.DatabaseFile, said.Add).OfAsync("GSPC", [WinnerDecember], at, CancellationToken.None));
        Assert.Contains("month-winners: December 2026 on GSPC is not worked, its last session not in the store", said);
    }

    // Each stands at $100.00 as August 2021 begins. HALV closes at $110.50 on the 10th, past the $110.00 that sells half of it, so half
    // sells at the 11th's open of $111.00 and the rest at the 20th's of $108.00. CLOS opens at $104.30 on the 16th and closes at $104.00.
    static readonly WinnerPath[] WinnerAugustPaths =
    [
        new("HALV", 100m, ("2021-08-10", 109m, 110.50m), ("2021-08-11", 111m, 112m), ("2021-08-20", 108m, 107m), ("2021-08-31", 150m, 150m)),
        new("CLOS", 100m, ("2021-08-16", 104.30m, 104m), ("2021-08-31", 140m, 140m)),
        new("SHRT", 100m, ("2021-08-31", 130m, 130m)),
        new("SECD", 100m, ("2021-08-31", 125m, 125m)),
        new("PICK", 100m, ("2021-08-31", 120m, 120m)),
        new("FRST", 100m),
        new("BIGQ", 100m),
    ];

    // Strong earnings risks $5.00 a share and sells half at twice that. Quality sells at the close, so the $10,380.00 CLOS brings on the
    // 16th pays for nothing bought that day: $100,000 less 895 shares of BIGQ and 100 of CLOS is $500.00. Breakout's first order of 5
    // August is 990 shares of FRST, which leaves its second $1,000.00. The AI stock picker bought PICK twice.
    [Fact]
    public async Task APastMonthReadsAPriceStrategysHalfSoldASaleAtTheCloseAndTheCashAnEarlierBuyTook()
    {
        using var store = new TemporaryStore().Migrated();
        var parameters = new Dictionary<string, double>(StringComparer.Ordinal) { ["withinSessions"] = 10 };

        foreach (var (name, value) in PlanHook.ParametersOf(new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.RuleSale).Halving(2)))
        {
            parameters[name] = value;
        }

        WinnerHistory(store, "MID", Weekdays(new DateOnly(2021, 3, 1), new DateOnly(2021, 9, 30)), WinnerAugustPaths);
        store.Execute(RowOf(
            "candidate_register",
            ("id", 1), ("candidate", "the live S&P 400 drift rule"), ("rule", "drift"), ("test", "constructed"), ("evaluator", "drift-400"), ("parameters", CandidateEvaluator.Write(parameters)),
            ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2021-02-15T20:00:00Z")));
        SumsStored(
            store, "sums", "MID", "2021-09-15",
            new Dictionary<string, decimal>(NothingTraded, StringComparer.Ordinal) { [DriftRule.Name] = 100_930m, [QualityRule.Name] = 100_380m },
            [
                new(DriftRule.Name, "HALV", "2021-08-02", "2021-08-03", 100m, 95m, 100, "2021-08-20", 109.30m),
                new(QualityRule.Name, "BIGQ", "2021-07-30", "2021-08-02", 100m, 94m, 895),
                new(QualityRule.Name, "CLOS", "2021-07-30", "2021-08-02", 100m, 94m, 100, "2021-08-16", 103.80m),
                new(QualityRule.Name, "SHRT", "2021-08-13", "2021-08-16", 100m, 94m, Taken: "no cash", Why: PaperAccount.UnderTheCash),
                new(BreakoutRule.Name, "FRST", "2021-08-04", "2021-08-05", 100m, 94m, 990),
                new(BreakoutRule.Name, "SECD", "2021-08-04", "2021-08-05", 100m, 94m, Taken: "no cash", Why: PaperAccount.UnderTheCash),
                new(PickerWalked.Running, "PICK", "2021-08-03", "2021-08-04", 100m, 90m, 50, "2021-08-10", 99.80m, Half: "live"),
                new(PickerWalked.Running, "PICK", "2021-08-16", "2021-08-17", 100m, 90m, 50, Half: "live"),
            ]);

        Assert.Equal(
            [
                "1 HALV 50% too-early 930 | Strong earnings bought it on 3 Aug at $100.00. It sold part of it on 11 Aug at $111.00 and the rest on 20 Aug at $108.00. It rose another 39% after that.",
                "2 CLOS 40% too-early 380 | Quality at a fair price bought it on 2 Aug at $100.00. It sold it on 16 Aug at $104.00. It rose another 35% after that.",
                "3 SHRT 30% no-cash | Quality at a fair price picked it on 13 Aug. When it could have bought on 16 Aug, its account had $500.00 left, too little for the trade.",
                "4 SECD 25% no-cash | Breakout picked it on 4 Aug. When it could have bought on 5 Aug, its account had $1,000.00 left, too little for the trade.",
                "5 PICK 20% not-picked | The AI stock picker bought it on 4 Aug.",
            ],
            WinnersSaid(await new PastWinners(store.DatabaseFile, _ => { }).OfAsync("MID", [new DateOnly(2021, 8, 1)], new DateTimeOffset(2021, 10, 2, 12, 0, 0, TimeSpan.Zero), CancellationToken.None)));
    }

    // ---- the rule on its own, over a month of three sessions ------------------------

    static readonly DateOnly WinnerMay = new(2020, 5, 1);

    static WinnerStock Stood(string ticker, decimal before, params decimal[] closes)
    {
        DateOnly[] days = [new(2020, 4, 30), new(2020, 5, 1), new(2020, 5, 12), new(2020, 5, 29)];

        return new(ticker, [.. closes.Prepend(before).Select((close, at) => new WinnerBar(days[at], close, close - 1m, close))]);
    }

    static MonthWinner OfMay(string ticker, IReadOnlyList<WinnerOrder> orders, params WinnerTrade[] trades) =>
        MonthWinners.Of("GSPC", WinnerMay, [Stood(ticker, 100m, 105m, 109m, 120m)], orders, trades).Single();

    // The stock rises from $100.00 to $120.00, so $10.00 a share is half of it.
    [Fact]
    public void ATradeMadeHalfTheRiseOrBoughtPastHalfOfItOrSoldBeforeItWorkedByHand()
    {
        static WinnerTrade Bought(DateOnly on, decimal paid, params WinnerSale[] sales) => new("AAA", BreakoutRule.Name, on.AddDays(-1), on, paid, 100) { Sales = sales };

        static (string, decimal?) Of(params WinnerTrade[] trades) => OfMay("AAA", [], trades) is var row ? (row.Reason, row.Made) : default;

        var (first, twelfth, before) = (new DateOnly(2020, 5, 1), new DateOnly(2020, 5, 12), new DateOnly(2020, 4, 10));

        // Bought at $110.00 half the rise is left to make, and a cent dearer it is not.
        Assert.Equal((WinnerReasons.Caught, 1_000m), Of(Bought(twelfth, 110m)));
        Assert.Equal((WinnerReasons.TooLate, 999m), Of(Bought(twelfth, 110.01m)));

        // Sold at $110.00 from $100.00 it made half, and a cent cheaper it did not.
        Assert.Equal((WinnerReasons.Caught, 1_000m), Of(Bought(first, 100m, new WinnerSale(twelfth, 100, 110m))));
        Assert.Equal((WinnerReasons.TooEarly, 999m), Of(Bought(first, 100m, new WinnerSale(twelfth, 100, 109.99m))));

        // One held since April counts the month's own rise from April's close, though it had paid $80.00, and is never bought too late.
        Assert.Equal((WinnerReasons.Caught, 3_000m), Of(Bought(before, 80m, new WinnerSale(twelfth, 100, 110m))));
        Assert.Equal((WinnerReasons.TooEarly, 2_900m), Of(Bought(before, 80m, new WinnerSale(twelfth, 100, 109m))));
        Assert.Equal((WinnerReasons.Caught, 500m), Of(Bought(before, 115m)));

        // Of 100 shares 90 sold in April at $101.00 and 10 in May at $120.00: the 10 it held in May made the whole rise, and all of them
        // $290.00. One sold whole in April is no trade of May's.
        Assert.Equal((WinnerReasons.Caught, 290m), Of(Bought(before, 100m, new WinnerSale(new DateOnly(2020, 4, 20), 90, 101m), new WinnerSale(new DateOnly(2020, 5, 29), 10, 120m))));
        Assert.Equal((WinnerReasons.NotPicked, null), Of(Bought(before, 80m, new WinnerSale(new DateOnly(2020, 4, 30), 100, 99m))));

        // Half sold at $112.00 and half kept to $120.00 is $16.00 a share: 50 at 12 and 50 at 20, with $10.00 of dividends, less half the
        // $0.20 round trip on the 100 bought and the 50 sold.
        var half = Bought(first, 100m, new WinnerSale(twelfth, 50, 112m)) with { Charge = 0.20m, Dividends = [(twelfth, 10m), (new DateOnly(2020, 6, 2), 99m)] };

        Assert.Equal((WinnerReasons.Caught, 1_595m), Of(half));
        Assert.Equal(
            "Breakout bought it on 1 May at $100.00. It sold part of it on 12 May at $112.00 and still held the rest at the end of the month.",
            WinnerWords.Said(OfMay("AAA", [], half)));

        // The rest sold in June, which is no sale of May's.
        Assert.Equal(
            "Breakout bought it on 1 May at $100.00. It sold part of it on 12 May at $112.00 and still held the rest at the end of the month.",
            WinnerWords.Said(OfMay("AAA", [], Bought(first, 100m, new WinnerSale(twelfth, 50, 112m), new WinnerSale(new DateOnly(2020, 6, 2), 50, 130m)))));
        Assert.Equal(
            "Breakout had held it since 10 Apr, from $80.00. It sold it on 12 May at $109.00. It rose another 10% after that.",
            WinnerWords.Said(OfMay("AAA", [], Bought(before, 80m, new WinnerSale(twelfth, 100, 109m)))));
        Assert.Equal(
            "Breakout had held it since 10 Dec 2019, from $80.00, and still held it at the end of the month.",
            WinnerWords.Said(OfMay("AAA", [], Bought(new DateOnly(2019, 12, 10), 80m))));
    }

    // One reason a stock, the strategy's that got furthest: caught, sold too early, bought too late, no cash, held back, never reached.
    [Fact]
    public void AStockSeveralStrategiesAnswerForTakesTheReasonOfTheOneThatGotFurthest()
    {
        var (listed, first, twelfth, last) = (new DateOnly(2020, 4, 30), new DateOnly(2020, 5, 1), new DateOnly(2020, 5, 12), new DateOnly(2020, 5, 29));

        WinnerOrder Order(string family) => new("AAA", family, listed, first, twelfth);

        WinnerTrade Trade(string family, DateOnly on, decimal paid, params WinnerSale[] sales) => new("AAA", family, listed, on, paid, 10) { Sales = sales };

        var caught = Trade(BreakoutRule.Name, first, 105m);
        var early = Trade(DriftRule.Name, first, 105m, new WinnerSale(twelfth, 10, 109m));
        var late = Trade(SetupFamilies.Pullback, last, 119m);
        var noCash = Order(QualityRule.Name) with { ShortOn = first, CashLeft = 5m };
        var held = Order(ImprovingRule.Name) with { HeldOn = first, HeldWhy = "results" };
        var waited = Order(HeavyweightRule.Name) with { Price = 90m };

        (string Reason, string? Family) Of(WinnerOrder[] orders, params WinnerTrade[] trades) => OfMay("AAA", orders, trades) is var row ? (row.Reason, row.Family) : default;

        Assert.Equal((WinnerReasons.Caught, BreakoutRule.Name), Of([noCash, held, waited], late, early, caught));
        Assert.Equal((WinnerReasons.TooEarly, DriftRule.Name), Of([noCash, held, waited], late, early));
        Assert.Equal((WinnerReasons.TooLate, SetupFamilies.Pullback), Of([noCash, held, waited], late));
        Assert.Equal((WinnerReasons.NoCash, QualityRule.Name), Of([waited, held, noCash]));
        Assert.Equal((WinnerReasons.HeldBack, ImprovingRule.Name), Of([waited, held]));
        Assert.Equal((WinnerReasons.NotReached, HeavyweightRule.Name), Of([waited]));
        Assert.Equal((WinnerReasons.NotPicked, null), Of([]));

        // Of two whose price never came the nearer is told: $104.00 was the lowest, 4% over $100.00 and 15.6% over $90.00. An order that
        // ended in April or begins in June is none of May's.
        Assert.Equal((WinnerReasons.NotReached, DriftRule.Name), Of([waited, Order(DriftRule.Name) with { Price = 100m }]));
        Assert.Equal((WinnerReasons.NotPicked, null), Of([waited with { From = listed, To = listed }, waited with { From = new(2020, 6, 1), To = new(2020, 6, 3) }]));

        // A shortage or a hold of another month is none of this one's, and what the order did in May stands.
        Assert.Equal((WinnerReasons.NotReached, QualityRule.Name), Of([noCash with { ShortOn = new(2020, 6, 1) }]));
        Assert.Equal((WinnerReasons.NotReached, ImprovingRule.Name), Of([held with { HeldOn = new(2020, 6, 1) }]));
    }

    [Fact]
    public void TenStocksAtMostAreNamedByHowFarTheyRoseAndNoneThatDidNotRise()
    {
        var stocks = Enumerable.Range(0, 12).Select(at => Stood("S" + (char)('A' + at), 100m, 100m, 100m, 101m + at))
            .Append(Stood("TIEB", 200m, 200m, 200m, 224m)).Append(Stood("FLAT", 100m, 100m, 100m, 100m)).Append(Stood("FELL", 100m, 100m, 100m, 90m))
            .Append(new WinnerStock("LATE", [.. Stood("LATE", 100m, 100m, 100m, 150m).Bars.Skip(1)]))
            .Append(new WinnerStock("GONE", [.. Stood("GONE", 100m, 150m, 150m, 150m).Bars.Take(1)]))
            .ToArray();

        // TIEB rose 12% as SL did, and the two stand in the order of their codes.
        Assert.Equal(
            ["SL", "TIEB", "SK", "SJ", "SI", "SH", "SG", "SF", "SE", "SD"],
            MonthWinners.Of("SML", WinnerMay, stocks, [], []).Select(row => row.Ticker));
        Assert.Equal(Enumerable.Range(1, 10), MonthWinners.Of("SML", WinnerMay, stocks, [], []).Select(row => row.Place));
        Assert.Equal(["SB", "SA"], MonthWinners.Ten(WinnerMay, [.. stocks.Take(2)]).Select(one => one.Ticker));
    }

    // Every sentence an order that bought nothing is told in, and each reason a morning stores.
    [Fact]
    public void AnOrderThatBoughtNothingSaysWhatItWaitedForAndHowNearItCame()
    {
        static string? Said(WinnerOrder order) => WinnerWords.Said(OfMay("AAA", [order]));

        var order = new WinnerOrder("AAA", BreakoutRule.Name, new(2020, 4, 30), new(2020, 5, 1), new(2020, 5, 12));

        Assert.Equal("Breakout picked it on 30 Apr, but no order could be placed: its chart gave no price to buy at, or its stop would have stood too close.", Said(order));
        Assert.Equal("Breakout picked it on 30 Apr, and its order ended with nothing bought.", Said(order with { UpTo = true }));
        Assert.Equal("Breakout picked it on 30 Apr and waited for $90.00. Its lowest price that month, while the order stood, was $104.00, on 1 May.", Said(order with { Price = 90m }));
        Assert.Equal("Breakout picked it on 1 May and waited for $90.00. The lowest it fell was $104.00, on 1 May.", Said(order with { PickedOn = new(2020, 5, 1), Price = 90m }));
        Assert.Equal("Breakout picked it on 30 Apr and waited for $104.00, and its order ended with nothing bought.", Said(order with { Price = 104m }));
        Assert.Equal("Breakout picked it on 30 Apr and would pay $106.00 to $112.00. It opened at $105.00 on 1 May, under the least it would pay.", Said(order with { Price = 112m, UpTo = true, Floor = 106m }));
        Assert.Equal("Breakout picked it on 30 Apr and would pay up to $102.00. Its lowest price that month, while the order stood, was $104.00, on 1 May.", Said(order with { Price = 102m, UpTo = true, Floor = 95m }));
        Assert.Equal("Breakout was set to buy it at up to $112.00. The 8:30 check stopped the order on 12 May: its news.", Said(order with { Price = 112m, UpTo = true, HeldOn = new(2020, 5, 12), HeldWhy = string.Empty }));

        // A day that fell to $103.00 and closed at $109.00 came nearer than the one that closed lower, at $105.00.
        var dipped = new WinnerStock("AAA", [new(new(2020, 4, 30), 100m, 99m, 100m), new(new(2020, 5, 1), 105m, 104m, 105m), new(new(2020, 5, 12), 109m, 103m, 109m), new(new(2020, 5, 29), 120m, 119m, 120m)]);

        Assert.Equal(
            "Breakout picked it on 30 Apr and waited for $90.00. Its lowest price that month, while the order stood, was $103.00, on 12 May.",
            WinnerWords.Said(MonthWinners.Of("GSPC", WinnerMay, [dipped], [order with { Price = 90m }], []).Single()));

        // What the AI stock picker held as the month began it had held, and what it bought inside it it bought.
        string? Picked(DateOnly on) => WinnerWords.Picker(MonthWinners.Of("GSPC", WinnerMay, [dipped], [], [], new Dictionary<string, DateOnly>(StringComparer.Ordinal) { ["AAA"] = on }).Single());

        Assert.Equal("The AI stock picker had held it since 10 Apr.", Picked(new(2020, 4, 10)));
        Assert.Equal("The AI stock picker bought it on 1 May.", Picked(new(2020, 5, 1)));

        Assert.Equal(
            "you held it back, its news could not be read, its company was being bought out, bad news of its company, its news had not settled yet, bad news of its industry and its results were due",
            WinnerWords.Held(string.Join(", ", OrderMorning.YourWordReason, OrderMorning.NotReadReason, OrderMorning.BoughtOutReason, OrderMorning.BadNewsReason, OrderMorning.NotSettledReason, OrderMorning.BadIndustryReason, OrderMorning.ResultsReason)));
        Assert.Throws<ArgumentException>(() => WinnerWords.Held("another"));
    }

    [Fact]
    public void TheMonthsRunFromJanuary2019AndReadThePaperAccountsFromJanuary2027()
    {
        Assert.Empty(WinnerMonths.EndedBy(new(2019, 1, 31)));
        Assert.Equal([new DateOnly(2019, 1, 1)], WinnerMonths.EndedBy(new(2019, 2, 1)));
        Assert.Equal((96, new DateOnly(2026, 12, 1)), WinnerMonths.EndedBy(new(2027, 1, 2)) is var ended ? (ended.Count, ended[^1]) : default);
        Assert.Equal((WinnerMonths.Past, WinnerMonths.Paper), (WinnerMonths.ReadFrom(new(2026, 12, 1)), WinnerMonths.ReadFrom(new(2027, 1, 1))));
        Assert.Equal(7, WinnerReasons.All.Select(reason => WinnerReasons.Reach(reason.Name)).Distinct().Count());
    }
}
