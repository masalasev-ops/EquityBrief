using System.Globalization;
using System.Reflection;
using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Families;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Indices;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, every closed trade compared or saying why it never will be, each figure in compared.json worked by
// hand: one closed trade in each table a rule's account reads on each index, each book's size cut written by its own index's
// writer, all holding a comparison once the fill step has run; a short-term dip's comparison with and without a plan, waiting
// until its sessions have passed and leaving the dip's own table as it stood; a trade no other stock can be compared with and
// a pick from before its rule had a plan each saying so; and the count's words.
// see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
// see: A short-term dip's trade is compared by the fill step and no rule, pick or trade moves because of it
// see: Every book's size cut is read in the spelling its own index stores it in
public partial class FixtureExpectations
{
    static JsonElement ComparedExpected => SumsExpected("compared");

    static readonly string[] ComparedIndexes = ["GSPC", "MID", "SML"];

    // 21 flat sessions and the sessions the expectation states after them, the night the 21st. Worked as it is read, since the
    // first day is another file's field and the order two files' fields are set in is not stated.
    static DateOnly[] ComparedDays =>
        [.. Enumerable.Range(0, 60).Select(NextOpenDay.AddDays).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Take(25)];

    const int ComparedNight = 20;

    static string ComparedStamp(int at) => ComparedDays[at].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static void ComparedBars(TemporaryStore store, int from, int through)
    {
        foreach (var stock in ComparedExpected.GetProperty("bars").EnumerateObject())
        {
            for (var at = from; at <= through; at++)
            {
                var (open, close) = at <= ComparedNight
                    ? (100m, 100m)
                    : (stock.Value[at - ComparedNight - 1][0].GetDecimal(), stock.Value[at - ComparedNight - 1][1].GetDecimal());

                store.Execute(string.Create(CultureInfo.InvariantCulture, $"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('{stock.Name}', '{ComparedStamp(at)}', '{open}', '{Math.Max(open, close) + 1}', '{Math.Min(open, close) - 1}', '{close}', 1000000, 'constructed', '{ComparedStamp(at)}T21:00:00Z', '{close}');"));
            }
        }
    }

    // The three stocks in each index, their bars through a session and their typical move on the night.
    static TemporaryStore ComparedStore(int through)
    {
        var store = new TemporaryStore().Migrated();

        ComparedBars(store, 0, through);

        foreach (var stock in ComparedExpected.GetProperty("bars").EnumerateObject())
        {
            foreach (var index in ComparedIndexes)
            {
                store.Execute($"INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('{index}', '{stock.Name}', NULL, NULL, '{ComparedStamp(0)}T21:10:00Z');");
            }

            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{stock.Name}', '{ComparedStamp(ComparedNight)}', 'atr14', 2, 21);");
        }

        return store;
    }

    // One ended dip of AAA as the dip's step stores it: without a plan sold at the open after its second close, and under a
    // plan at its third session's close.
    static void ComparedDip(TemporaryStore store, string index, string rule, bool planned)
    {
        var combination = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.TimeLimit);
        var plan = new PlanOrder(combination.Words, PlanPoints.NextOpen, null, 0, PlanPoints.RuleStop, 96, null, 2, null, [], null, null, 3).Json();

        store.Execute(
            "INSERT INTO dip_trade (rule, index_code, ticker, session_date, place, entry, stop, time_limit, exit_average, risk_moves, bought_on, fill, ended_on, sale, end_reason, sessions, result, plan) VALUES "
            + $"('{rule}', '{index}', 'AAA', '{ComparedStamp(ComparedNight)}', 1, '100', '96', 3, 1, 2, '{ComparedStamp(21)}', '99', "
            + (planned ? $"'{ComparedStamp(23)}', '103', 'limit', 3, 1, '{plan.Replace("'", "''", StringComparison.Ordinal)}');" : $"'{ComparedStamp(23)}', '102', 'exit', 2, 0.75, NULL);"));
    }

    // A book's size cut as its own index's writer stores it: the S&P 500's through the writer itself, and the S&P 400's and
    // 600's as the record their writer hands the same serializer, read off its code so a spelling it moves is the one read here.
    static string ComparedCut(string index, params string[] tickers)
    {
        if (index == "GSPC")
        {
            return HeavyweightBook.Cut([.. tickers.Select(ticker => new HeavyweightBook.CutMember(ticker, 1.0, ComparedDays[ComparedNight]))]);
        }

        var member = typeof(IndexFamilies).Assembly.GetTypes().Single(type => type.Name == "CutMember" && type.DeclaringType?.Namespace == typeof(IndexFamilies).Namespace);
        var cut = Array.CreateInstance(member, tickers.Length);

        for (var at = 0; at < tickers.Length; at++)
        {
            cut.SetValue(Activator.CreateInstance(member, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [tickers[at], 1.0, ComparedStamp(ComparedNight)], CultureInfo.InvariantCulture), at);
        }

        return JsonSerializer.Serialize(cut, cut.GetType());
    }

    static (double Result, double Benchmark, int Members, double Edge) ComparedFigures(JsonElement one) =>
        (one.GetProperty("result").GetDouble(), one.GetProperty("benchmark").GetDouble(), one.GetProperty("members").GetInt32(), one.GetProperty("edge").GetDouble());

    static (double Result, double Benchmark, int Members, double Edge)[] ComparedRows(TemporaryStore store, string where) =>
    [
        .. Query(store, $"SELECT ROUND(result, 6) || '|' || ROUND(benchmark, 6) || '|' || members || '|' || ROUND(edge, 6) FROM trade_fill WHERE {where} ORDER BY source, index_code;")
            .Select(row => row.Split('|'))
            .Select(row => (double.Parse(row[0], CultureInfo.InvariantCulture), double.Parse(row[1], CultureInfo.InvariantCulture), int.Parse(row[2], CultureInfo.InvariantCulture), double.Parse(row[3], CultureInfo.InvariantCulture))),
    ];

    static TradeFiller ComparedFiller(TemporaryStore store) =>
        new(FixedClock.At(new DateTimeOffset(2026, 2, 16, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile);

    [Fact]
    public async Task EveryClosedTradeOfEveryRuleAndBookOnEveryIndexHoldsAComparisonOnceTheFillStepHasRun()
    {
        using var store = ComparedStore(24);
        var night = ComparedStamp(ComparedNight);
        var order = new PlanOrder(new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.TimeLimit).Words, PlanPoints.NextOpen, null, 0, PlanPoints.RuleStop, 96, null, 2, null, [], null, null, 3).Json().Replace("'", "''", StringComparison.Ordinal);

        store.Execute(
            "INSERT INTO family_trade (candidate, ticker, session_date, family, place, entry, stop, target, risk_moves, reward_to_risk, cap, ended_on, result, benchmark, members) "
            + $"VALUES ('the live breakout rule', 'AAA', '{night}', 'breakout', 1, '100', '96', '108', 2, 2, 3, '{ComparedStamp(23)}', 0.75, -0.5, 3);");
        store.Execute(
            "INSERT INTO rule_pick (index_code, rule, ticker, session_date, family, place, entry, stop, target, reward_to_risk, cap, why, plan, ended_on, result, benchmark, members) "
            + $"VALUES ('GSPC', 'the live swing filter', 'AAA', '{night}', 'pullback', 1, '100', '96', '108', 2, 3, '{{}}', '{order}', '{ComparedStamp(23)}', 1, -0.5, 3);");

        string Held(string index) => $"'AAA', '{night}', 'Energy', '100', 1.01, '{ComparedCut(index, "BBB", "CCC")}', '{ComparedStamp(22)}', '{ComparedStamp(22)}', '101', 'rebalance', 0.01, -0.02";

        store.Execute($"INSERT INTO heavyweight_holding (ticker, entered_on, sector, entry_close, growth, cut, through, ended_on, exit_close, reason, result, cut_return, company) VALUES ({Held("GSPC")}, 'A');");
        store.Execute($"INSERT INTO heavyweight_rule_holding (ticker, entered_on, sector, entry_close, growth, cut, through, ended_on, exit_close, reason, result, cut_return, candidate, company) VALUES ({Held("GSPC")}, 'the live sector heavyweights rule', 'A');");

        foreach (var index in new[] { "MID", "SML" })
        {
            store.Execute(
                "INSERT INTO index_family_trade (index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, ended_on, result, cost, benchmark, members) "
                + $"VALUES ('{index}', 'pullback', 'AAA', '{night}', 1, '100', '96', '108', NULL, 3, 2, '{ComparedStamp(23)}', 0.75, 0, -0.5, 3);");
            store.Execute(
                "INSERT INTO index_rule_trade (candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk, ended_on, result, cost, benchmark, members) "
                + $"VALUES ('the live {index} drift rule', '{index}', 'drift', 'AAA', '{night}', 1, '100', '96', '108', NULL, 3, 2, 2, '{ComparedStamp(23)}', 0.75, 0, -0.5, 3);");
            store.Execute($"INSERT INTO index_heavyweight_holding (ticker, entered_on, sector, entry_close, growth, cut, through, ended_on, exit_close, reason, result, cut_return, index_code) VALUES ({Held(index)}, '{index}');");
            store.Execute($"INSERT INTO index_heavyweight_rule_holding (ticker, entered_on, sector, entry_close, growth, cut, through, ended_on, exit_close, reason, result, cut_return, candidate, index_code) VALUES ({Held(index)}, 'the live {index} heavyweights rule', '{index}');");
        }

        foreach (var index in ComparedIndexes)
        {
            ComparedDip(store, index, $"the live {index} dip rule", planned: index == "MID");
        }

        // Before the step every one of them waits: none holds a comparison and none says it never will.
        var reads = new PaperReads(store.DatabaseFile);

        foreach (var index in ComparedIndexes)
        {
            Assert.All(await reads.PaperRowsAsync(index), row => Assert.Equal((null as double?, null as string), (row.Edge, row.Uncompared)));
        }

        await ComparedFiller(store).RunAsync("fill-compared");

        foreach (var index in ComparedIndexes)
        {
            var closed = (await reads.PaperRowsAsync(index)).Where(row => row.Result is not null).ToArray();

            Assert.Equal(ComparedExpected.GetProperty("closedTrades").GetProperty(index).GetInt32(), closed.Length);
            Assert.All(closed, row => Assert.True(row.Edge is not null && row.Uncompared is null, $"{index} {row.Account} {row.Family}: no comparison, {row.Uncompared ?? "no reason"}"));
        }

        // Each book's holding, on each index, against its size cut at the cut's own opens.
        var holding = ComparedFigures(ComparedExpected.GetProperty("holding"));
        var books = ComparedRows(store, "source LIKE '%heavyweight%'");

        Assert.Equal(6, books.Length);
        Assert.All(books, book => Assert.Equal(holding, book));
    }

    [Fact]
    public async Task ADipsTradeIsComparedWithThePlanOnEveryStockOnceItsSessionsHavePassedAndItsOwnTableStands()
    {
        using var store = ComparedStore(23);

        ComparedDip(store, "SML", "provisional", planned: false);
        ComparedDip(store, "MID", "the live MID dip rule", planned: true);

        var before = Query(store, "SELECT * FROM dip_trade ORDER BY index_code;");

        // Three sessions after the night every stock may still wait on the open after its last close, so neither is compared.
        var waiting = await ComparedFiller(store).RunAsync("fill-dips-waiting");

        Assert.Equal((0, 2), (waiting.DipsCompared, waiting.DipsWaiting));
        Assert.Equal("0", Query(store, "SELECT COUNT(*) FROM trade_fill;").Single());
        Assert.Contains("0 short-term dip(s) compared with the index's other stocks and 2 waiting on their sessions", Query(store, "SELECT detail FROM run_log WHERE run_id = 'fill-dips-waiting';").Single(), StringComparison.Ordinal);

        ComparedBars(store, 24, 24);

        var compared = await ComparedFiller(store).RunAsync("fill-dips");

        Assert.Equal((2, 0), (compared.DipsCompared, compared.DipsWaiting));
        Assert.Equal([ComparedFigures(ComparedExpected.GetProperty("dip").GetProperty("planned"))], ComparedRows(store, "source = 'dip_trade' AND index_code = 'MID'"));
        Assert.Equal([ComparedFigures(ComparedExpected.GetProperty("dip").GetProperty("unplanned"))], ComparedRows(store, "source = 'dip_trade' AND index_code = 'SML'"));

        // The buy and the sale are the dip's own step's, its table stands as it stood, and a run again compares none again.
        Assert.Equal(
            [$"MID|{ComparedStamp(21)}|99|{ComparedStamp(23)}|103", $"SML|{ComparedStamp(21)}|99|{ComparedStamp(23)}|102"],
            Query(store, "SELECT index_code || '|' || filled_on || '|' || fill || '|' || sold_on || '|' || sale FROM trade_fill WHERE source = 'dip_trade' ORDER BY index_code;"));
        Assert.Equal(before, Query(store, "SELECT * FROM dip_trade ORDER BY index_code;"));

        var again = await ComparedFiller(store).RunAsync("fill-dips-again");

        Assert.Equal((0, 0), (again.DipsCompared, again.DipsWaiting));

        // The provisional dip reads under the page's list, its comparison beside it.
        var row = Assert.Single(await new PaperReads(store.DatabaseFile).PaperRowsAsync("SML"));

        Assert.Equal((DipRule.Name, 1.333333), (row.Family, Math.Round(row.Edge!.Value, 6)));
    }

    // A holding whose size cut names a stock holding no bar is compared with none, and a page list's trade whose rule stated no
    // plan never is: each says why, and neither reads as still to come.
    [Fact]
    public async Task ATradeNothingWillEverCompareSaysWhyAndNeverReadsAsStillToCome()
    {
        using var store = ComparedStore(24);
        var night = ComparedStamp(ComparedNight);

        store.Execute($"INSERT INTO index_heavyweight_holding (index_code, ticker, entered_on, sector, entry_close, growth, cut, through, ended_on, exit_close, reason, result, cut_return) VALUES ('MID', 'AAA', '{night}', 'Energy', '100', 1.01, '{ComparedCut("MID", "GONE")}', '{ComparedStamp(22)}', '{ComparedStamp(22)}', '101', 'rebalance', 0.01, -0.02);");
        store.Execute($"INSERT INTO rule_pick (index_code, rule, ticker, session_date, family, place, entry, stop, target, reward_to_risk, cap, why, ended_on, result) VALUES ('GSPC', 'a variant', 'AAA', '{night}', 'pullback', 1, '100', '96', '108', 2, 3, '{{}}', '{ComparedStamp(23)}', 0.75);");

        await ComparedFiller(store).RunAsync("fill-never");

        var reads = new PaperReads(store.DatabaseFile);
        var holding = Assert.Single(await reads.PaperRowsAsync("MID"));
        var pick = Assert.Single(await reads.PaperRowsAsync("GSPC"));

        Assert.Equal((true, null as double?, Uncompared.NoStock), (holding.Book, holding.Edge, holding.Uncompared));
        Assert.Equal((false, null as double?, Uncompared.NoPlan), (pick.Book, pick.Edge, pick.Uncompared));
    }

    // The S&P 500's page list of pullbacks: one listed before its rule stated a plan to buy and sell by, one after it that the
    // rule kept no trade of, and one the rule kept whose comparison is still to come.
    [Fact]
    public void APagePickFromBeforeItsRuleHadAPlanIsNeverComparedAndOneAfterItWaitsOnItsRulesOwnTrade()
    {
        var before = new Dictionary<string, double>(SwingFilterRule.ParametersOf(Core.Filter.FilterSettings.Proposed), StringComparer.Ordinal);
        var after = new Dictionary<string, double>(before, StringComparer.Ordinal);

        foreach (var (name, value) in PlanHook.ParametersOf(PlanPrices.Named("0.84 typical days under the close within 5 sessions, 4 typical days under the buy, the rule's sale")!))
        {
            after[name] = value;
        }

        CandidateRow Row(long id, int day, Dictionary<string, double> parameters) =>
            new(id, "the live swing filter", SwingFilterRule.EvaluatorName, CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, day, 12, 0, 0, TimeSpan.Zero), JsonSerializer.Serialize(parameters));

        CandidateRow[] lineage = [Row(1, 2, before), Row(2, 15, after)];
        var from = PaperBooks.PlanFrom(lineage);

        Assert.Equal(new DateOnly(2026, 11, 16), from);

        PaperRow Own(string ticker, int day, double? edge, string? never) =>
            new("the live swing filter", "pullback", ticker, new DateOnly(2026, 11, day), 1, 100, 96, null, null, false, null, null, Edge: edge) { Uncompared = never };

        PaperRow[] own = [Own("KEPT", 17, null, null), Own("DONE", 17, 0.5, null), Own("ALONE", 17, null, Uncompared.NoStock)];

        Assert.Equal(Uncompared.NoPlan, PaperBooks.WhyUncompared("EARLY", new DateOnly(2026, 11, 10), own, from));
        Assert.Equal(Uncompared.NoTrade, PaperBooks.WhyUncompared("LEFT", new DateOnly(2026, 11, 17), own, from));
        Assert.Null(PaperBooks.WhyUncompared("KEPT", new DateOnly(2026, 11, 17), own, from));
        Assert.Null(PaperBooks.WhyUncompared("DONE", new DateOnly(2026, 11, 17), own, from));
        Assert.Equal(Uncompared.NoStock, PaperBooks.WhyUncompared("ALONE", new DateOnly(2026, 11, 17), own, from));

        // A rule that never stated one compares none of its page's picks.
        Assert.Null(PaperBooks.PlanFrom([lineage[0]]));
        Assert.Equal(Uncompared.NoPlan, PaperBooks.WhyUncompared("EARLY", new DateOnly(2026, 11, 17), own, null));

        // A closed trade carries its reason to the page, and the record its count.
        PaperTrade Trade(double? edge, string? never) =>
            new("EARLY", new DateOnly(2026, 11, 11), 100m, 96m, new DateOnly(2026, 11, 13), 104m, 0m, 1, Edge: edge) { Uncompared = never };

        Assert.Equal(Uncompared.NoPlan, PaperAccount.Ended(Trade(null, Uncompared.NoPlan), 1).Uncompared);
        Assert.Null(PaperAccount.Ended(Trade(0.5, null), 1).Uncompared);
        Assert.Equal(
            "1 not compared yet, 1 not compared because it was bought before the rule had a plan to compare with",
            PaperAccount.Progress(false, [Trade(null, Uncompared.NoPlan), Trade(null, null), Trade(0.5, null)], null, new DateOnly(2026, 11, 20)).NeverSaid);
        Assert.Null(PaperAccount.Progress(false, [Trade(null, null), Trade(0.5, null)], null, new DateOnly(2026, 11, 20)).NeverSaid);
    }

    [Fact]
    public void ARecordsCountSaysWhatItsMeanCoversAndYetOnlyOfTradesStillToBeCompared()
    {
        var cases = ComparedExpected.GetProperty("words").EnumerateArray().ToArray();

        Assert.Equal(10, cases.Length);

        foreach (var one in cases)
        {
            var never = one.GetProperty("never").EnumerateObject().ToDictionary(reason => reason.Name, reason => reason.Value.GetInt32(), StringComparer.Ordinal);
            var (closed, compared) = (one.GetProperty("closed").GetInt32(), one.GetProperty("compared").GetInt32());

            // Counted off the trades themselves, and read back from its row as it was stored.
            (double?, string?)[] trades =
            [
                .. Enumerable.Repeat<(double?, string?)>((0.1, null), compared),
                .. never.SelectMany(reason => Enumerable.Repeat<(double?, string?)>((null, reason.Key), reason.Value)),
                .. Enumerable.Repeat<(double?, string?)>((null, null), closed - compared - never.Values.Sum()),
            ];
            var counted = ComparedCount.Of(trades);

            foreach (var count in new[] { counted, ComparedCount.FromStored(closed, counted.Compared, counted.NeverJson()) })
            {
                var words = compared > 0 ? count.Over() : count.None();

                Assert.Equal(one.GetProperty("words").GetString(), words);
                Assert.Equal(count.Waiting > 0, words.Contains(" yet", StringComparison.Ordinal));
            }
        }
    }
}
