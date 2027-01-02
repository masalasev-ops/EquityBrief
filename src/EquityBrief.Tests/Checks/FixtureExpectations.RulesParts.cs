using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Quality;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the rules' parts. A rule naming a recipe in what it also requires lists the members the recipe's
// figure passes on a constructed night, worked from the sessions before the night and its own readings alone, and a rule
// naming none lists as before; a book's line is read from a registration's parameters and refused outside the books'
// grammar, a constructed book ranked, held, sold and reshuffled by hand under two lines on the Quality step, ranking every
// member and applying none of the family's pass test, a line's stop and take-profit taken by a Fundamentals, an S&P 500
// heavyweights and an S&P 400 heavyweights version over constructed stores, and refused on a step that does not read its
// parts; and the two
// take-profit shapes the operator added place their sales by hand on a constructed trade.
// see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
// see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today
// see: The two take-profit shapes the operator added sell in three parts where no turned-down price stands above the buy, or keep the last part on the close reaching the half's price and the last staged level together
public partial class FixtureExpectations
{
    // Bought at 100 with its stop at 90, the risk 10, the parts at 1.5, 2 and 3 times it: 115, 120 and 130. The second session
    // closes at 116 and sells a third at the next open, 117, the stop on what is left moving up to the buy; the third closes at
    // 121 and sells a third at 122; the fourth closes at 105, over the stop at the buy, and sells nothing; the fifth closes at
    // 131 and sells the last third at 132, ending the trade there: (117 + 122 + 132) / 3, 123.67 a share, 2.367 of the risk.
    // Stopped instead after the first third: the third session's close of 99 is under the stop at the buy and sells the two
    // thirds left at the open of 98, (117 + 2 x 98) / 3, 104.33 a share.
    [Fact]
    public void ATakeProfitInThreePartsSellsAThirdAtEachPartsPriceItsStopRaisedToTheBuyAfterTheFirst()
    {
        Assert.Equal([1.5, 2.0, 3.0], TakeProfit.Parts);

        var parts = TakeProfit.Shaped(new PlanSale(null, null, []), 100, 90, [], TakeProfit.Parts[^1], TakeProfitPlacing.Turned, false, thirds: true);

        Assert.Equal([115.0, 120.0, 130.0], parts.Parts);
        Assert.Null(parts.Target);

        var walked = PlanPoints.Walk([100, 116, 121, 105, 131, 131], [100, 101, 117, 122, 106, 132, 132], 0, 100, 90, parts, 10)!;

        Assert.Equal(371.0 / 3, walked.Sold, 6);
        Assert.Equal(((371.0 / 3) - 100) / 10, walked.Result, 6);
        Assert.Equal((5, PlanPoints.Reached), (walked.Sessions, walked.End));

        var stopped = PlanPoints.Walk([100, 116, 99, 99], [100, 101, 117, 98, 98], 0, 100, 90, parts, 10)!;

        Assert.Equal(313.0 / 3, stopped.Sold, 6);
        Assert.Equal((3, PlanPoints.Stopped), (stopped.Sessions, stopped.End));

        // Where a price the stock turned down at stands above the buy, the whole sells at the nearest one, as the full shape at it.
        var turned = TakeProfit.Shaped(new PlanSale(null, null, []), 100, 95, TakeProfit.Before(ProfitSwings(), ProfitNight), TakeProfit.Parts[^1], TakeProfitPlacing.Turned, false, thirds: true);

        Assert.Equal((110.0, 0), (turned.Target!.Value, turned.Parts.Count));

        // The grammar's shape reads into the plan, its parameters read back as stated, and a multiple but the last part's refused.
        var plan = Survivors.PlanOf(PartsLine("take profit thirds"));

        Assert.True(plan.Thirds);
        Assert.Equal((double?)TakeProfit.Parts[^1], plan.TakeProfit);
        Assert.Equal(plan, PlanHook.Of(PlanHook.ParametersOf(plan)));
        Assert.Throws<ArgumentException>(() => PlanHook.Of(new Dictionary<string, double>(PlanHook.ParametersOf(plan), StringComparer.Ordinal) { [PlanHook.TakeProfitParameter] = 2 }));
    }

    // Bought at 100 with its stop at 90, half at 110 and staged levels at 104 and 115, a third each. Kept: the second session's
    // close of 111 sells half at the open of 112, the first level a third at 112 and the last level is not reached; a later
    // close of 116 reaches it alone and sells what is left, a sixth, at 120. Kept: with the last level at 108 instead, the close
    // of 111 reaches the half's price and the last level together, so the last part is kept to the time limit and sold at the
    // open of 100 after it: 0.5 x 112 + 112 / 3 + 100 / 6, 110 a share, ending on time; without keeping it all sells at 112.
    [Fact]
    public void KeepingTheLastPartHoldsItOnlyWhereOneCloseReachesTheHalfsPriceAndTheLastStagedLevelTogether()
    {
        var keeping = new PlanSale(null, null, [104, 108]) { HalfAt = 110, KeepLast = true };
        double[] closes = [100, 111, 111, 111, 100];
        double[] opens = [100, 100, 112, 112, 100];

        var kept = PlanPoints.Walk(closes, opens, 0, 100, 90, keeping, 4)!;
        var sold = PlanPoints.Walk(closes, opens, 0, 100, 90, keeping with { KeepLast = false }, 4)!;

        Assert.Equal(110.0, kept.Sold, 6);
        Assert.Equal(PlanPoints.Timed, kept.End);
        Assert.Equal(112.0, sold.Sold, 6);
        Assert.Equal(PlanPoints.Reached, sold.End);

        var apart = PlanPoints.Walk([100, 111, 105, 116, 116], [100, 100, 112, 106, 120, 120], 0, 100, 90, new PlanSale(null, null, [104, 115]) { HalfAt = 110, KeepLast = true }, 4)!;

        Assert.Equal(56 + (112.0 / 3) + (120.0 / 6), apart.Sold, 6);
        Assert.Equal(PlanPoints.Reached, apart.End);

        // The grammar's shape reads into the plan, half at its multiple with the last part kept, and its parameters read back.
        var plan = Survivors.PlanOf(PartsLine("take profit half at 2 risks then staged sales keeping the last part"));

        Assert.Equal((true, true, 2.0, PlanPoints.StagedSales), (plan.Half, plan.KeepLast, plan.TakeProfit!.Value, plan.Exit));
        Assert.Equal(plan, PlanHook.Of(PlanHook.ParametersOf(plan)));
    }

    // An order placed with neither shape is stored as it was before them. The text is ULTA's live drift order of the night of
    // 2026-12-04 as the build before the shapes stored it, its prices turned down at cut to two: read and written again it is
    // the same text, its sale naming neither parts nor keeping the last. With the parts and the keeping set, the order says so
    // and reads both back.
    [Fact]
    public void AnOrderPlacedWithNeitherShapeIsStoredAsItWasBeforeThem()
    {
        // The text as stored writes the apostrophe as its JSON escape.
        var stored ="""{"words":"2.22 typical days under the close within 20 sessions, 4 typical days under the buy, the rule's sale, taking profit at the first price it turned down at 2 times the risk or more above the buy","entry":"2.22 typical days under the close","level":629.3838449725254,"window":20,"stop":"4 typical days under the buy","ruleStop":644.0516,"zoneStop":null,"typicalDay":20.04781757994353,"target":748.486,"staged":[],"trail":null,"rsiAbove":null,"cap":60,"takeProfit":2,"turnedDown":[{"price":702.53,"on":"2026-02-27"},{"price":714.97,"on":"2026-02-18"}],"placing":2,"half":false,"takeProfitAddedOn":null,"sale":{"target":748.486,"trail":null,"staged":[],"rsiAbove":null,"halfAt":null,"takeProfitFromBar":0,"targetIsTakeProfit":false}}""".Replace("'", @"\" + "u0027", StringComparison.Ordinal);

        var order = PlanOrder.FromJson(stored)!;

        Assert.Equal(stored, order.Json());

        var shaped = PlanOrder.FromJson((order with { Thirds = true, KeepLast = true }).Json())!;

        Assert.Equal((true, true), (shaped.Thirds, shaped.KeepLast));
    }

    static readonly double[] ValuePlaceCuts = [0.835, 0.845, 0.855, 0.865, 0.875, 0.885, 0.895, 0.905, 0.915];

    static Dictionary<string, double> BookLineParameters(int weight, int? holds, int? reshuffle)
    {
        var stated = new Dictionary<string, double>(StringComparer.Ordinal) { [BookHook.RankPrefix + "value_place"] = weight };

        for (var place = 1; place <= ValuePlaceCuts.Length; place++)
        {
            stated[FormattableString.Invariant($"{BookHook.CutPrefix}value_place_{place}")] = ValuePlaceCuts[place - 1];
        }

        if (holds is { } held)
        {
            stated[BookHook.HoldsParameter] = held;
        }

        if (reshuffle is { } sessions)
        {
            stated[BookHook.ReshuffleParameter] = sessions;
        }

        return stated;
    }

    // A line's parts read from its parameters and back, each refused outside the books' grammar, and none read where none is
    // stated. Ranked by hand over four members on value_place with its nine cuts from 0.835 to 0.915: a place of 0.83 stands
    // in the first tenth, 0.84 in the second, 0.87 in the fifth and 0.92 in the tenth. Lowest first those score 10, 9, 6 and
    // 1, highest first at a weight of 2 they score 2, 4, 10 and 20; a member with no place is not ranked.
    [Fact]
    public void ABookLineIsReadFromItsParametersRankedByHandAndRefusedOutsideTheBooksGrammar()
    {
        Assert.Null(BookHook.Of(new Dictionary<string, double>(StringComparer.Ordinal) { ["floor"] = 7 }));

        var lowest = BookHook.Of(BookLineParameters(-1, 5, 5))!;
        var highest = BookHook.Of(BookLineParameters(2, null, null))!;

        Assert.Equal((true, (int?)5, (int?)5, (BookExit?)null), (lowest.Ranks, lowest.Holds, lowest.Reshuffle, lowest.Exit));
        Assert.Equal(((int?)null, (int?)null), (highest.Holds, highest.Reshuffle));

        var places = new Dictionary<string, double?>(StringComparer.Ordinal) { ["A"] = 0.92, ["B"] = 0.83, ["C"] = 0.87, ["D"] = 0.84, ["E"] = null };

        Assert.Equal(["B", "D", "C", "A"], lowest.Ranked(places.Keys, ticker => ticker, (ticker, _) => places[ticker]));
        Assert.Equal(["A", "C", "D", "B"], highest.Ranked(places.Keys, ticker => ticker, (ticker, _) => places[ticker]));
        Assert.Equal([10, 9, 6, 1], new[] { 0.83, 0.84, 0.87, 0.92 }.Select(place => BookHook.ScoreOf(lowest.Weights, _ => place, lowest.Cuts)!.Value));
        Assert.Null(BookHook.ScoreOf(lowest.Weights, _ => null, lowest.Cuts));

        // The stop and take-profit stated together, the book's own exit where it states none, and the reshuffle counted in
        // sessions: the Monday a week after a Monday is five sessions on, the Friday before it four and too few.
        var exit = BookHook.Of(new Dictionary<string, double>(StringComparer.Ordinal) { [BookHook.StopParameter] = 2, [BookHook.TakeProfitParameter] = 2, [BookHook.HalfParameter] = 1 })!;

        Assert.Equal(new BookExit(2, 2, TakeProfitPlacing.Risk, true), exit.ExitOr(BookExit.Middle));
        Assert.Equal(BookExit.Middle, lowest.ExitOr(BookExit.Middle));
        Assert.True(lowest.ReshufflesOn(new DateOnly(2026, 11, 2), new DateOnly(2026, 10, 26), Core.Bars.ExchangeClosures.IsSession));
        Assert.False(lowest.ReshufflesOn(new DateOnly(2026, 10, 30), new DateOnly(2026, 10, 26), Core.Bars.ExchangeClosures.IsSession));
        Assert.True(lowest.ReshufflesOn(new DateOnly(2026, 10, 30), null, Core.Bars.ExchangeClosures.IsSession));

        // A line in the books' grammar reads back as its parameters state it.
        var line = BookGrammar.Parse("book 400 · rank by value_place 1 lowest · hold 5 · stop 2 typical days · take profit half at 2 risks · reshuffle weekly").Line!;
        var stated = BookHook.ParametersOf(line, new Dictionary<string, double[]>(StringComparer.Ordinal) { ["value_place"] = ValuePlaceCuts });
        var read = BookHook.Of(stated)!;

        Assert.Equal((5, 5, new BookExit(2, 2, TakeProfitPlacing.Risk, true)), (read.Holds!.Value, read.Reshuffle!.Value, read.Exit!));
        Assert.Equal(["B", "D", "C", "A"], read.Ranked(places.Keys, ticker => ticker, (ticker, _) => places[ticker]));

        foreach (var refused in new Dictionary<string, double>[]
        {
            new(BookLineParameters(4, null, null), StringComparer.Ordinal),
            new(BookLineParameters(1, 7, null), StringComparer.Ordinal),
            new(BookLineParameters(1, null, 6), StringComparer.Ordinal),
            new(BookLineParameters(1, null, null), StringComparer.Ordinal) { [BookHook.CutPrefix + "value_place_4"] = 0.9 },
            new(BookLineParameters(1, null, null), StringComparer.Ordinal) { [BookHook.CutPrefix + "rsi_1"] = 30 },
            new(StringComparer.Ordinal) { [BookHook.RankPrefix + "value_place"] = 1 },
            new(StringComparer.Ordinal) { [BookHook.StopParameter] = 2 },
            new(StringComparer.Ordinal) { [BookHook.StopParameter] = 9, [BookHook.TakeProfitParameter] = 0 },
            new(StringComparer.Ordinal) { [BookHook.StopParameter] = 0, [BookHook.TakeProfitParameter] = 2 },
            new(StringComparer.Ordinal) { [BookHook.StopParameter] = 2, [BookHook.TakeProfitParameter] = 0, [BookHook.HalfParameter] = 1 },
        })
        {
            Assert.Throws<ArgumentException>(() => BookHook.Of(refused));
        }

        // A ranked line is the rule's one order, so a condition or a score beside it is refused; its words say it ranks every
        // member of the index and applies none of the family's pass test.
        Assert.Throws<ArgumentException>(() => RuleHooks.Of(new Dictionary<string, double>(BookLineParameters(-1, 5, 5), StringComparer.Ordinal) { ["also_rsi_above"] = 50 }));
        Assert.Contains("ranks every member of the index by value_place lowest first with weight 1 and does not apply the Quality family's own pass test", RuleHooks.Of(BookLineParameters(-1, 5, 5)).Words(), StringComparison.Ordinal);
        Assert.True(RuleHooks.IsHook(BookHook.HoldsParameter));
        Assert.Null(RuleHooks.Of(new Dictionary<string, double>(StringComparer.Ordinal)).Book);
    }

    static string LineParameters(int weight, int reshuffle) =>
        "floor=7,valuation=1,trend=0,book=10,sale=0,"
        + string.Join(",", BookLineParameters(weight, 5, reshuffle).Select(pair => FormattableString.Invariant($"{pair.Key}={pair.Value}")));

    // The quality store's twelve S&P 400 members ranked by value_place lowest first over the cuts above: Q12 at 0.83 scores
    // 10, Q11 9, Q10 8, Q09 7 and Q08 6, so each of the two versions holds those five on the first night, Q12 among them at 6
    // of 9, under the family's floor, which the line does not apply; the live rule holds its own ten. On the third night Q08's
    // place reads 0.95 and it scores 1: the version reshuffling weekly, five sessions after the first night, sells it at that
    // close, 112, as no longer ranking among the five, and chooses Q07, next at 0.88; the one reshuffling every two weeks
    // keeps it.
    [Fact]
    public async Task AQualityVersionUnderABookLineRanksEveryMemberHoldsItsOwnCountAndReshufflesOnItsOwnSessions()
    {
        using var store = QualityStore();

        var (code, said) = await RegisterVerbAt(store, QualityFrozenAt, RegisterVerb.IndexFamily, QualityRule.Name, "--index", "MID", "--parameters", "floor=7,valuation=1,trend=0,book=10,sale=0");

        Assert.True(code == 0, said);

        // The family's room for two more: one of its frozen variants retired.
        var spare = FamilyRows(store, $"SELECT candidate FROM candidate_register WHERE evaluator = 'quality-400' AND event = 'registered' AND candidate NOT LIKE '{FamilyRecords.LivePrefix}%' ORDER BY id DESC LIMIT 1;").Single();

        Assert.Equal(0, (await RegisterVerbAt(store, QualityFrozenAt.AddSeconds(10), "--retire", spare, "--evidence", "room for the book's two lines")).Code);

        const string Weekly = "the S&P 400 quality rule ranked by value_place lowest, reshuffled weekly";
        const string Fortnightly = "the S&P 400 quality rule ranked by value_place lowest, reshuffled every two weeks";

        // A version whose rule's words leave out what the line does is refused, so its page cannot read as the family's own book.
        var (unworded, refusedWords) = await RegisterWorkedAt(store, QualityFrozenAt.AddSeconds(30), "--candidate", Weekly, "--rule", QualityRules.RuleWords, "--test", QualityRules.Test, "--evaluator", "quality-400", "--parameters", LineParameters(-1, 5));

        Assert.NotEqual(0, unworded);
        Assert.Contains("its rule's words state what the line does", refusedWords, StringComparison.Ordinal);

        foreach (var (name, sessions, minute) in new[] { (Weekly, 5, 1), (Fortnightly, 10, 2) })
        {
            var rule = RuleHooks.Of(BookLineParameters(-1, 5, sessions)).Book!.PartsWords;
            var (registered, words) = await RegisterWorkedAt(store, QualityFrozenAt.AddMinutes(minute), "--candidate", name, "--rule", rule, "--test", QualityRules.Test, "--evaluator", "quality-400", "--parameters", LineParameters(-1, sessions));

            Assert.True(registered == 0, words);
            Assert.Contains("does not apply the Quality family's own pass test", rule, StringComparison.Ordinal);
        }

        var live = FamilyRecords.LivePrefix + "S&P 400 quality rule at " + QualityRules.Short(QualityRule.Starting);

        string Held(string rule) => string.Join(",", FamilyRows(store, $"SELECT ticker FROM quality_holding WHERE index_code = 'MID' AND rule = '{rule.Replace("'", "''", StringComparison.Ordinal)}' AND end_reason = 'open' ORDER BY ticker;"));

        await QualityNightsAsync(store, 2);

        Assert.Equal("Q08,Q09,Q10,Q11,Q12", Held(Weekly));
        Assert.Equal("Q08,Q09,Q10,Q11,Q12", Held(Fortnightly));
        Assert.Equal(string.Join(",", Enumerable.Range(1, 10).Select(number => FormattableString.Invariant($"Q{number:00}"))), Held(live));

        var at = LedgerReadings.IndexOf("value_place");
        var moved = Enumerable.Repeat<double?>(null, LedgerReadings.Count).ToArray();

        moved[at] = 0.95;
        store.Execute($"UPDATE ledger_reading SET readings = '{System.Text.Json.JsonSerializer.Serialize(moved)}' WHERE index_code = 'MID' AND ticker = 'Q08' AND session_date = '{QualityReshuffle}';");

        for (var number = 1; number <= 12; number++)
        {
            QualityBar(store, FormattableString.Invariant($"Q{number:00}"), QualityReshuffle, 102m + number, number == 3 ? 100m : 104m + number);
        }

        await new QualityFamily(QualityClock(QualityReshuffle), store.DatabaseFile).RunAsync("quality-3");

        Assert.Equal(
            [$"{QualityReshuffle}|112|{QualityFamily.NoLongerQualifies}"],
            FamilyRows(store, $"SELECT ended_on || '|' || sale || '|' || end_reason FROM quality_holding WHERE rule = '{Weekly}' AND ticker = 'Q08';"));
        Assert.Equal("Q07,Q09,Q10,Q11,Q12", Held(Weekly));
        Assert.Equal([QualityReshuffle], FamilyRows(store, $"SELECT chosen_on FROM quality_holding WHERE rule = '{Weekly}' AND ticker = 'Q07';"));
        Assert.Equal("Q08,Q09,Q10,Q11,Q12", Held(Fortnightly));
    }

    // Books that passed on the S&P 400 each wait for the operator's yes, however much room the index's Quality step has. The first
    // started by hand registers as a version beside the running revision, never as it: the running revision's five dials with the
    // book's line and its nine cuts, its rule's words what the line does, and the book's own test. Each next one starts while the
    // family has room; once it holds its nine the next is refused, no version stopped for it, and stays queued. The night after a
    // version is retired walks it on paper still and registers nothing, and a second yes starts it.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
    [Fact]
    public async Task APassedBookWaitsForTheOperatorsYesAndStartsOnItWhereTheFamilyHasRoomAndNotWhereItHasNone()
    {
        using var store = QualityStore();

        var (code, said) = await RegisterVerbAt(store, QualityFrozenAt, RegisterVerb.IndexFamily, QualityRule.Name, "--index", "MID", "--parameters", "floor=7,valuation=1,trend=0,book=10,sale=0");

        Assert.True(code == 0, said);

        for (var book = 1; book <= 9; book++)
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2026-10-26T00:00:00Z', 'the researcher', 'MID', 'book', 'w', 'l{book}', 'passed', 'y', '2026-10-26', 'r');"));
        }

        var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal) { ["value_place"] = ValuePlaceCuts };
        var first = DateOnly.ParseExact(QualityFirst, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var desk = new SurvivorDesk(QualityClock(QualityFirst), store.DatabaseFile);
        var printed = new StringWriter();

        BookLine Line(int holds, string reshuffle) => BookGrammar.Parse($"book 400 · rank by value_place 1 lowest · hold {holds} · stop 2 typical days · take profit half at 2 risks · reshuffle {reshuffle}").Line!;

        var name = SurvivorDesk.NameOf(BookGrammar.Family, 1);

        Assert.Equal(new SurvivorAdmission(Survivors.Queued, Survivors.WaitsForAYes), await desk.AdmitBookAsync(1, Line(5, "weekly"), cuts, first, "admit-1"));
        Assert.Empty(FamilyRows(store, $"SELECT id FROM candidate_register WHERE candidate = '{name}';"));

        // The yes starts it once what it made on past prices beside the rule is stored, and not before.
        async Task<int> StartWorked(SurvivorDesk own, long id)
        {
            PastStored(store, (await own.TestOfAsync(id)).Test!);

            return await own.StartAsync(id, printed);
        }

        Assert.Equal(1, await new SurvivorDesk(FixedClock.At(QualityClock(QualityFirst).UtcNow.AddMinutes(-1), SessionZones.UnitedStates), store.DatabaseFile).StartAsync(1, printed));
        Assert.Contains($"survivor-start: survivor 1 was not started and stays queued: the registrar refused it: {TestPasts.NotWorked}", printed.ToString(), StringComparison.Ordinal);
        Assert.Empty(FamilyRows(store, $"SELECT id FROM candidate_register WHERE candidate = '{name}';"));
        Assert.Equal(0, await StartWorked(desk, 1));

        var registered = FamilyRows(store, $"SELECT rule || '|' || test || '|' || evaluator || '|' || parameters FROM candidate_register WHERE candidate = '{name}' AND event = 'registered';").Single().Split('|');
        var stated = CandidateEvaluator.Read(registered[3]);

        Assert.Equal(RuleHooks.Of(stated).Book!.PartsWords, registered[0]);
        Assert.Contains("does not apply the Quality family's own pass test", registered[0], StringComparison.Ordinal);
        Assert.Equal((SurvivorDesk.BookTest, "quality-400"), (registered[1], registered[2]));
        Assert.Equal((7.0, 1.0, 0.0, 10.0, 0.0), (stated["floor"], stated["valuation"], stated["trend"], stated["book"], stated["sale"]));
        Assert.Equal((-1.0, 5.0, 2.0, 2.0, 1.0, 5.0), (stated["book_rank_value_place"], stated[BookHook.HoldsParameter], stated[BookHook.StopParameter], stated[BookHook.TakeProfitParameter], stated[BookHook.HalfParameter], stated[BookHook.ReshuffleParameter]));
        Assert.Equal(ValuePlaceCuts, Enumerable.Range(1, 9).Select(place => stated[FormattableString.Invariant($"{BookHook.CutPrefix}value_place_{place}")]));
        Assert.False(FamilyRecords.IsLive(name));

        // The next books each started fill the family's nine, and the one after is refused and stays queued.
        var lines = new[] { 10, 20 }.SelectMany(holds => new[] { "weekly", "every two weeks", "monthly", "quarterly" }.Select(span => Line(holds, span))).ToArray();
        var at = 0;
        int started;

        do
        {
            await desk.AdmitBookAsync(at + 2, lines[at], cuts, first, FormattableString.Invariant($"admit-{at + 2}"));
            started = await StartWorked(desk, at + 2);
            at++;
        }
        while (started == 0 && at < lines.Length);

        var queued = at + 1;

        Assert.Equal(1, started);
        Assert.Contains(FormattableString.Invariant($"survivor-start: survivor {queued} was not started and stays queued: its strategy runs all 8 tests it has room for, so one has to be stopped first."), printed.ToString(), StringComparison.Ordinal);
        Assert.Equal(0L, Scalar(store, $"SELECT COUNT(*) FROM candidate_register WHERE event = 'retired';"));
        Assert.Equal(1, await desk.StartAsync(1, printed));
        Assert.Contains("survivor-start: survivor 1 is registered, not queued, so nothing was started.", printed.ToString(), StringComparison.Ordinal);

        var spare = FamilyRows(store, $"SELECT candidate FROM candidate_register WHERE evaluator = 'quality-400' AND event = 'registered' AND candidate NOT LIKE '{FamilyRecords.LivePrefix}%' AND candidate NOT LIKE 'the book survivor %' ORDER BY id DESC LIMIT 1;").Single();

        Assert.Equal(0, (await RegisterVerbAt(store, QualityFrozenAt.AddSeconds(10), "--retire", spare, "--evidence", "room for the book")).Code);

        // One that runs, asked for again with a place free and its own row saying it is queued still: the registrar refuses the name, and
        // nothing says it started a second time.
        using (var twice = store.Copy())
        {
            twice.Execute("INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES (1, '2030-01-01T00:00:00Z', 'queued', NULL, 'w', 'r');");

            var second = new StringWriter();

            Assert.Equal(1, await new SurvivorDesk(QualityClock(QualityNext), twice.DatabaseFile).StartAsync(1, second));
            Assert.Contains("survivor-start: survivor 1 was not started and stays queued: the registrar refused it: ", second.ToString(), StringComparison.Ordinal);
            Assert.Equal(1L, Scalar(twice, $"SELECT COUNT(*) FROM survivor_state WHERE survivor_id = 1 AND state = 'registered';"));
        }

        var next = new SurvivorDesk(QualityClock(QualityNext), store.DatabaseFile);

        Assert.Contains("1 book(s) queued walked", await next.NightAsync("night"), StringComparison.Ordinal);
        Assert.Equal(["queued|"], FamilyRows(store, FormattableString.Invariant($"SELECT state || '|' || COALESCE(candidate, '') FROM survivor_state WHERE survivor_id = {queued} ORDER BY rowid;")));
        Assert.Equal(0, await next.StartAsync(queued, printed));
        Assert.Equal(
            [$"queued|", $"registered|{SurvivorDesk.NameOf(BookGrammar.Family, queued)}"],
            FamilyRows(store, FormattableString.Invariant($"SELECT state || '|' || COALESCE(candidate, '') FROM survivor_state WHERE survivor_id = {queued} ORDER BY rowid;")));
        Assert.DoesNotContain("book(s) queued walked", await next.NightAsync("night-2"), StringComparison.Ordinal);

        // Each stands on the ideas' card as a test that runs, and the first stopped since is on it no more, its rows kept.
        var asked = 5;

        async Task<string> Card()
        {
            using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(QualityClock(QualityNext).UtcNow.AddMinutes(asked++), SessionZones.UnitedStates), asSent: true);
            using var client = host.CreateClient();
            var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400"));

            return System.Text.RegularExpressions.Regex.Match(page, "<section class=\"card\" data-card=\"loop-survivors\">.*?</section>", System.Text.RegularExpressions.RegexOptions.Singleline).Value;
        }

        // A page says account where the register's name says book.
        var drawn = $">{name.Replace("book", "account", StringComparison.Ordinal)}<";
        var stands = await Card();

        Assert.Contains(FormattableString.Invariant($"On the S&P 400: {queued} running as tests, 0 waiting for your yes, 0 retired."), stands, StringComparison.Ordinal);
        Assert.Contains(drawn, stands, StringComparison.Ordinal);
        Assert.Equal(CandidateRegistrar.TestsStopped, (await new CandidateRegistrar(QualityClock(QualityNext), store.DatabaseFile).StopTestsAsync([new TestToStop(name, "It repeats its rule.")], byItself: false, "stop")).Outcome);

        stands = await Card();

        Assert.Contains(FormattableString.Invariant($"On the S&P 400: {queued - 1} running as {(queued == 2 ? "a test" : "tests")}, 0 waiting for your yes, 0 retired."), stands, StringComparison.Ordinal);
        Assert.DoesNotContain(drawn, stands, StringComparison.Ordinal);
        Assert.Equal(["queued|", $"registered|{name}"], FamilyRows(store, "SELECT state || '|' || COALESCE(candidate, '') FROM survivor_state WHERE survivor_id = 1 ORDER BY rowid;"));
    }

    // The Fundamentals step reads a line's stop and take-profit alone and the heavyweights' step those and its reshuffle, the
    // S&P 400's and 600's without the half, so a line stating what either does not read is refused, as a line on a rule that is
    // not a book's is, a line that cannot be read and a hook on an S&P 400 or 600 heavyweights rule, and nothing is written.
    [Fact]
    public async Task ABookLineIsRefusedOnAStepThatDoesNotReadItsParts()
    {
        using var store = new TemporaryStore().Migrated();

        foreach (var ((evaluator, parameters, refused), minute) in new (string, string, string)[]
        {
            ("improving-400", "book_holds=5", "parts of a book's line its step does not read"),
            ("improving-400", "book_reshuffle=5", "parts of a book's line its step does not read"),
            ("heavyweight", "book_holds=10", "parts of a book's line its step does not read"),
            ("heavyweight", string.Join(",", BookLineParameters(1, null, null).Select(pair => FormattableString.Invariant($"{pair.Key}={pair.Value}"))), "parts of a book's line its step does not read"),
            ("drift", "book_stop=2,book_take_profit=2", "only a book's rule reads"),
            ("heavyweight-400", Typed(Worker.Indices.IndexRules.Provisional(HeavyweightIndexEvaluator("heavyweight-400"))) + ",book_holds=10", "parts of a book's line its step does not read"),
            ("heavyweight-400", Typed(Worker.Indices.IndexRules.Provisional(HeavyweightIndexEvaluator("heavyweight-400"))) + ",book_stop=1,book_take_profit=2,book_take_profit_half=1", "the take-profit without the half"),
            ("heavyweight-600", Typed(Worker.Indices.IndexRules.Provisional(HeavyweightIndexEvaluator("heavyweight-600"))) + ",book_stop=1", "cannot be read"),
            ("heavyweight-600", Typed(Worker.Indices.IndexRules.Provisional(HeavyweightIndexEvaluator("heavyweight-600"))) + ",also_rsi_above=50", "reads ["),
        }.Select((one, minute) => (one, minute)))
        {
            var (code, said) = await RegisterVerbAt(store, QualityFrozenAt.AddMinutes(minute), "--candidate", "a book line on " + evaluator, "--rule", "the rule", "--test", "the test", "--evaluator", evaluator, "--parameters", parameters);

            Assert.NotEqual(0, code);
            Assert.Contains(refused, said, StringComparison.Ordinal);
        }

        Assert.Empty(FamilyRows(store, "SELECT id FROM candidate_register;"));
    }

    // Recipe 1, rsi's change over 5 sessions, worked on the night after the every-session table's 30 weekdays
    // from the 5 sessions before it and the night's own readings: A's rsi reads 60 on the night against 35
    // five sessions before, 25; B's 40 against 50, -10; C, a member on the night with no session before it, none. A rule requiring the
    // recipe at or above nought lists A alone, and a session written after the night changes no figure. A rule naming no recipe
    // reads a catalogue condition as before, its readings with the recipes beside them or without.
    [Fact]
    public async Task ARuleNamingARecipeListsTheMembersItsFigurePassesWorkedFromTheSessionsBeforeTheNight()
    {
        using var store = new TemporaryStore().Migrated();
        var desk = new RecipeDesk(new SweepClock(new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero)), store.DatabaseFile, store.Root, new StringWriter(), (_, _) => Task.CompletedTask);

        RecipeSessionRows(store);
        Assert.Equal(0, await desk.EnterAsync("change(rsi, 5)", "rsi's change over a week", RecipeDesk.OperatorSource));

        var night = new DateOnly(2010, 2, 15);

        IReadOnlyList<double?> Tonight(double rsi)
        {
            var readings = new double?[LedgerReadings.Count];

            readings[RecipeRsi] = rsi;

            return readings;
        }

        var tonight = new Dictionary<string, IReadOnlyList<double?>>(StringComparer.Ordinal) { ["A"] = Tonight(60), ["B"] = Tonight(40), ["C"] = Tonight(70) };

        async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<long, double?>>> WorkedAsync()
        {
            using var connection = store.Open();

            return await RecipeNight.TonightAsync(connection, "SML", night, [1], tonight, null, CancellationToken.None);
        }

        var figures = await WorkedAsync();

        Assert.Equal<double?>([25, -10, null], new[] { "A", "B", "C" }.Select(ticker => figures[ticker][1]));

        var hooks = RuleHooks.Of(new Dictionary<string, double>(StringComparer.Ordinal) { ["also_recipe_1_above"] = 0 });

        Assert.Equal([1L], hooks.Recipes);
        Assert.Equal([1L], RuleHooks.RecipesNamed(new Dictionary<string, double>(StringComparer.Ordinal) { ["also_recipe_1_above"] = 0, ["floor"] = 7 }));
        Assert.Equal(["A"], new[] { "A", "B", "C" }.Where(ticker => hooks.Passes(new RecipeReadings(tonight[ticker], figures[ticker]))));
        Assert.False(hooks.Passes(tonight["A"]));
        Assert.Contains("recipe_1", hooks.Words(), StringComparison.Ordinal);

        // A session after the night, A's rsi at nought, is never read.
        store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('SML', '2010-02-16', 'A', '{Worker.Ledger.SetupLedger.ReadingsText([.. Tonight(0)])}', '{LedgerReadings.Version}', 'build');");
        Assert.Equal(25, (await WorkedAsync())["A"][1]);

        // A rule naming no recipe: a catalogue condition reads the same readings either way.
        var plain = RuleHooks.Of(new Dictionary<string, double>(StringComparer.Ordinal) { ["also_rsi_above"] = 50 });

        Assert.Empty(plain.Recipes);
        Assert.Equal(["A", "C"], new[] { "A", "B", "C" }.Where(ticker => plain.Passes(tonight[ticker])));
        Assert.Equal(["A", "C"], new[] { "A", "B", "C" }.Where(ticker => plain.Passes(new RecipeReadings(tonight[ticker], figures[ticker]))));
        Assert.False(RuleHooks.IsHook("also_recipe_01_above"));
    }

    // The stop and take-profit a book line states, a typical day under the buy and twice the risk over it.
    static string LineExit => FormattableString.Invariant($"{BookHook.StopParameter}=1,{BookHook.TakeProfitParameter}=2");

    static decimal Price(string stored) => decimal.Parse(stored, CultureInfo.InvariantCulture);

    // The S&P 400's Fundamentals rule frozen at its starting setting over the improving store, a version at the same setting
    // registered with the line's exit in place of the 9-of-9 version: I01, chosen on the first night with a typical daily
    // move of $2 that night, is bought at the next open of 102 under both. The version's stop stands one move under the buy,
    // 100, and its take-profit twice that risk over it, 106; the live rule's stop stands its book's own moves under the buy.
    [Fact]
    public async Task AFundamentalsVersionUnderABookLineTakesTheLinesStopAndTakeProfitAndTheLiveRuleItsBooksOwn()
    {
        using var store = ImprovingStore();
        var frozenAt = new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
        const string Setting = "buy=8,flag=0,rise=1,faster=1,hold=7,limit=126";

        var (code, said) = await RegisterVerbAt(store, frozenAt, RegisterVerb.IndexFamily, ImprovingRule.Name, "--index", "MID", "--parameters", Setting);

        Assert.True(code == 0, said);

        var live = ImprovingLive("S&P 400", ImprovingGrid.Starting);
        var spare = ImprovingVersion("S&P 400", ImprovingGrid.Starting with { BuyInNine = 9 });
        var stated = FamilyRows(store, $"SELECT rule, test FROM candidate_register WHERE candidate = '{live.Replace("'", "''", StringComparison.Ordinal)}';").Single().Split('|');
        const string Line = "the S&P 400 Fundamentals rule at its starting setting, stopped a typical day under the buy and taking profit at twice the risk";

        Assert.Equal(0, (await RegisterVerbAt(store, frozenAt.AddSeconds(10), "--retire", spare, "--evidence", "room for the line")).Code);

        var (registered, words) = await RegisterWorkedAt(store, frozenAt.AddMinutes(1), "--candidate", Line, "--rule", stated[0], "--test", stated[1], "--evaluator", "improving-400", "--parameters", Setting + "," + LineExit);

        Assert.True(registered == 0, words);
        store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('I01', '{ImprovingFirst}', '{Core.Indicators.IndicatorSeries.Atr14}', 2.0, 252);");

        await ImprovingNightsAsync(store, 2);

        string[] Exit(string rule) => FamilyRows(store, $"SELECT fill, stop, take_profit FROM improving_trade WHERE index_code = 'MID' AND ticker = 'I01' AND rule = '{rule.Replace("'", "''", StringComparison.Ordinal)}';").Single().Split('|');

        var line = Exit(Line);
        var book = Exit(live);
        var moves = BookExits.Of(ImprovingRule.Name, "MID").Moves;

        Assert.Equal((102m, 100m, 106m), (Price(line[0]), Price(line[1]), Price(line[2])));
        Assert.Equal((102m, 102m - (decimal)(moves * 2)), (Price(book[0]), Price(book[1])));
        Assert.NotEqual(1.0, moves);
    }

    // The S&P 500's sector heavyweights frozen, a version at the live setting registered with the line's exit: C01, bought
    // at its close of 130 on October's first session with a typical daily move of $2, stands one move under it, 128, and
    // takes profit at twice that risk over it, 134, under the version; the live rule's stop stands its book's own moves
    // under the buy.
    [Fact]
    public async Task AHeavyweightsVersionUnderABookLineTakesTheLinesStopAndTakeProfitAndTheLiveRuleItsBooksOwn()
    {
        using var store = FreezeStore();

        Assert.Equal(0, (await RegisterVerbAt(store, FreezeRegisteredAt, RegisterVerb.Family, HeavyweightRule.Name)).Code);

        var live = TheSetupFamilies.Heavyweights[0];
        var setting = string.Join(",", live.Parameters.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => FormattableString.Invariant($"{pair.Key}={pair.Value}")));
        const string Line = "the sector heavyweights rule at the live setting, stopped a typical day under the buy and taking profit at twice the risk";

        var (registered, words) = await RegisterWorkedAt(store, FreezeRegisteredAt.AddMinutes(1), "--candidate", Line, "--rule", live.Rule, "--test", live.Test, "--evaluator", live.Evaluator, "--parameters", setting + "," + LineExit);

        Assert.True(registered == 0, words);
        store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('C01', '{FreezeNight.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}', '{Core.Indicators.IndicatorSeries.Atr14}', 2.0, 252);");

        var register = await new CandidateRegistrar(FreezeClock(FreezeNight), store.DatabaseFile).RowsAsync();
        var rules = Worker.Families.HeavyweightBook.Standing(register, new DateTimeOffset(2026, 10, 1, 23, 30, 0, TimeSpan.Zero));

        await new Worker.Families.HeavyweightBook(FreezeClock(FreezeNight), store.DatabaseFile).RunAsync("GSPC", "night-line-1", default, rules);

        string[] Exit(string candidate) => FamilyRows(store, $"SELECT entry_close, stop, take_profit FROM heavyweight_rule_holding WHERE ticker = 'C01' AND candidate = '{candidate.Replace("'", "''", StringComparison.Ordinal)}';").Single().Split('|');

        var line = Exit(Line);
        var book = Exit(live.Candidate);
        var moves = BookExits.Of(HeavyweightRule.Name, "GSPC").Moves;

        Assert.Equal((130m, 128m, 134m), (Price(line[0]), Price(line[1]), Price(line[2])));
        Assert.Equal((130m, 130m - (decimal)(moves * 2)), (Price(book[0]), Price(book[1])));
        Assert.NotEqual(1.0, moves);
    }

    // The S&P 400's sector heavyweights frozen at its own book's settings, a version at the same settings registered with the
    // line's exit: L1, bought on October's first session at its close with a typical daily move of $2 that night, stands one
    // move under the buy and takes profit at twice that risk over it under the version; the live rule's stop stands its book's
    // own moves under the buy.
    [Fact]
    public async Task AnSP400HeavyweightsVersionUnderABookLineTakesTheLinesStopAndTakeProfitAndTheLiveRuleItsBooksOwn()
    {
        var (store, closes) = HeavyweightRuleStore();

        using (store)
        {
            var freezeAt = new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);
            var setting = Typed(Worker.Indices.IndexRules.Provisional(HeavyweightIndexEvaluator("heavyweight-400")));

            Assert.Equal(0, (await RegisterVerbAt(store, freezeAt, RegisterVerb.IndexFamily, "heavyweight", "--index", "MID", "--parameters", setting)).Code);

            var stated = FamilyRows(store, "SELECT rule, test FROM candidate_register WHERE id = 1;").Single().Split('|');
            const string Line = "the S&P 400 sector heavyweights rule at its book's settings, stopped a typical day under the buy and taking profit at twice the risk";
            var (registered, words) = await RegisterWorkedAt(store, freezeAt.AddMinutes(1), "--candidate", Line, "--rule", stated[0], "--test", stated[1], "--evaluator", "heavyweight-400", "--parameters", setting + "," + LineExit);

            Assert.True(registered == 0, words);
            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('L1', '2026-10-01', '{Core.Indicators.IndicatorSeries.Atr14}', 2.0, 252);");

            var register = await new CandidateRegistrar(FixedClock.At(freezeAt, SessionZones.UnitedStates), store.DatabaseFile).RowsAsync();

            await new Worker.Indices.IndexFamilies(FixedClock.At(new DateTimeOffset(2026, 10, 1, 23, 40, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync("night-line-400", default, register, freezeAt.AddHours(1));

            string[] Exit(long id) => FamilyRows(store, FormattableString.Invariant($"SELECT h.entry_close, h.stop, h.take_profit FROM index_heavyweight_rule_holding h JOIN candidate_register r ON r.candidate = h.candidate WHERE h.ticker = 'L1' AND r.id = {id};")).Single().Split('|');

            var buy = closes["L1"][260];
            var line = Exit(2);
            var book = Exit(1);
            var moves = BookExits.Of(HeavyweightRule.Name, "MID").Moves;

            Assert.Equal((buy, buy - 2m), (Price(line[0]), Price(line[1])));
            Assert.True(Math.Abs(Price(line[2]) - (buy + 4m)) < 0.0001m, line[2]);
            Assert.Equal((buy, buy - (decimal)(moves * 2)), (Price(book[0]), Price(book[1])));
            Assert.NotEqual(1.0, moves);
        }
    }

    // A pullback idea in the rules' grammar taking profit in the shape given.
    static IdeaLine PartsLine(string takeProfit)
    {
        var sessions = IdeaGrammar.FamilyTimeLimit(SetupFamilies.Pullback);
        var (line, refused) = IdeaGrammar.Parse($"event pullback(400) loose · buy 2.16 typical days under the close within 20 sessions · stop 3 typical days · {takeProfit} · sell after {sessions} sessions");

        Assert.True(line is not null, refused);

        return line!;
    }
}
