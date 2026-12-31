using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: each live rule's revisions as the verdict sums line them, worked by hand. A constructed book's
// registrations and its two changes in code make four revisions, each with its sessions, what changed going into it, its
// reason or none recorded, and whether its change altered a trade; a walked change's answer is counted over the revision's own
// trades and the picks its plan bought none of, and an unwalked one says why; over a constructed store of the dip's trades one
// line's trades and its answer count the same trades, and a past stock the answer read works the line again; each revision's
// trades and result are the ones the rule page's earlier revisions table reads over the same accounts; and the reasons list
// holds one line for each revision of every live rule on the three indexes, read off the store's register, each citing a
// decision, an entry or an approval the record holds.
// see: A revision changed no trade where the revision before it lists the same trades over its sessions
// see: A revision's reason is a committed line citing the decision, entry or approval it came from
public partial class FixtureExpectations
{
    internal static string[] VerdictRevisionRows => [.. SchemaColumns.VerdictRevisionStoreRows];

    static JsonElement RevisionsExpected => SumsExpected("revisions");

    static DateOnly? RevisionDay(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : DateOnly.ParseExact(value.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static Dictionary<string, double> RevisionSettings(JsonElement value) =>
        value.EnumerateObject().ToDictionary(one => one.Name, one => one.Value.GetDouble(), StringComparer.Ordinal);

    [Fact]
    public void ABooksRevisionLinesAreTheOnesWorkedByHand()
    {
        var book = RevisionsExpected.GetProperty("book");
        var evaluator = book.GetProperty("evaluator").GetString()!;
        CandidateRow[] lineage =
        [
            .. book.GetProperty("registrations").EnumerateArray().Select(row => new CandidateRow(
                row.GetProperty("id").GetInt64(),
                "the live sector heavyweights rule",
                evaluator,
                CandidateFamily.Registered,
                null,
                DateTimeOffset.Parse(row.GetProperty("at").GetString()!, CultureInfo.InvariantCulture),
                row.GetProperty("parameters").GetRawText())),
        ];
        RevisionReason[] reasons =
        [
            .. book.GetProperty("reasons").EnumerateArray().Select(day => new RevisionReason(evaluator, RevisionDay(day)!.Value, "line", "the entry \"constructed\"")),
        ];
        var revisions = PaperBooks.RevisionsOf(lineage);
        var drawn = PaperBooks.RevisionViews(lineage);
        var altered = new Dictionary<int, VerdictRevisions.Alteration>();

        foreach (var revision in revisions.Skip(1).Where(one => one.Code is null))
        {
            altered[revision.Number] = VerdictRevisions.Unwalked(book: true, revisions.First(one => one.Number == revision.Number - 1), revision, walkable: true)!;
        }

        var lines = VerdictRevisions.Lines("GSPC", HeavyweightRule.Name, evaluator, drawn, revisions, reasons, new Dictionary<string, (int, ComparedCount, double?, double?)>(), altered);
        var expected = book.GetProperty("lines").EnumerateArray().ToArray();

        Assert.Equal(expected.Length, lines.Count);

        for (var at = 0; at < expected.Length; at++)
        {
            var want = expected[at];
            var line = lines[at];
            var changed = want.GetProperty("changed").GetString()!;

            Assert.Equal(want.GetProperty("number").GetInt32(), line.Number);
            Assert.Equal(RevisionDay(want.GetProperty("from")), line.From);
            Assert.Equal(RevisionDay(want.GetProperty("until")), line.Until);
            Assert.Equal(changed == "settings" ? drawn[at].Changed : changed, line.Changed);
            Assert.Equal(want.GetProperty("why").GetString(), line.Why);
            Assert.Equal(line.Why == RevisionReasons.NoReason ? null : "the entry \"constructed\"", line.WhyFrom);
            Assert.Equal(want.GetProperty("altered").GetString(), line.Altered);
            Assert.Equal(want.GetProperty("words").GetString(), line.AlteredWords);
            Assert.Equal(at + 1 < expected.Length ? drawn[at + 1].Changed : null, line.Next);
        }

        // The settings change's words are its chips', and none of the code changes' is.
        Assert.False(string.IsNullOrEmpty(lines[1].Changed));
        Assert.DoesNotContain("A change in how it trades", lines[1].Changed, StringComparison.Ordinal);
    }

    [Fact]
    public void AWalkedChangesAnswerIsCountedOverItsOwnTradesAndThePicksItBoughtNoneOfAndAnUnwalkedOneSaysWhy()
    {
        static bool? Answer(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetBoolean();
        static int? Count(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();

        foreach (var one in RevisionsExpected.GetProperty("walked").EnumerateArray())
        {
            var answer = VerdictRevisions.Compared(
                one.GetProperty("before").GetInt32(),
                [.. one.GetProperty("trades").EnumerateArray().Select(Answer)],
                [.. one.GetProperty("unbought").EnumerateArray().Select(Answer)],
                one.TryGetProperty("to", out var to) ? RevisionDay(to) : null);

            Assert.Equal(one.GetProperty("altered").GetString(), answer.Altered);
            Assert.Equal(Count(one.GetProperty("walked")), answer.Walked);
            Assert.Equal(Count(one.GetProperty("differing")), answer.Differing);
            Assert.Equal(one.GetProperty("words").GetString(), answer.Words);
        }

        foreach (var one in RevisionsExpected.GetProperty("unwalked").EnumerateArray())
        {
            var before = new RuleRevision(1, new DateOnly(2026, 10, 5), new DateOnly(2026, 11, 9), 1, 1, "the live rule", RevisionSettings(one.GetProperty("before")));
            var now = new RuleRevision(2, new DateOnly(2026, 11, 10), null, 2, 2, "the live rule", RevisionSettings(one.GetProperty("now")));
            var answer = VerdictRevisions.Unwalked(one.GetProperty("book").GetBoolean(), before, now, one.GetProperty("walkable").GetBoolean());

            Assert.Equal(one.GetProperty("words").ValueKind == JsonValueKind.Null ? null : one.GetProperty("words").GetString(), answer?.Words);
            Assert.True(answer is null || answer.Altered == VerdictRevisions.NotWalked);
        }
    }

    // The S&P 500's dip over constructed sessions, its first revision buying at the next open and its second at a price it waits
    // at, with the trades its account made, the picks it bought none of, one order of the first going on beside the second under
    // its own name and the past stocks the ledger's rule passed.
    static TemporaryStore TwoDipRevisionsStore()
    {
        var expected = RevisionsExpected.GetProperty("dips");
        var (first, last) = (RevisionDay(expected.GetProperty("first"))!.Value, RevisionDay(expected.GetProperty("last"))!.Value);
        DateOnly[] sessions = [.. Enumerable.Range(0, last.DayNumber - first.DayNumber + 1).Select(first.AddDays).Where(ExchangeClosures.IsSession)];
        var passed = expected.GetProperty("passed").EnumerateArray().Select(one => (Ticker: one[0].GetString()!, Listed: one[1].GetString()!)).ToArray();
        var store = new TemporaryStore().Migrated();

        string At(string prices, string ticker, DateOnly session, string otherwise) =>
            expected.GetProperty(prices).EnumerateArray().Where(one => one[0].GetString() == ticker && RevisionDay(one[1]) == session).Select(one => one[2].GetString()).SingleOrDefault() ?? otherwise;

        foreach (var ticker in passed.Select(one => one.Ticker).Append("FFF").Distinct())
        {
            store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES "
                + string.Join(", ", sessions.Select(day => $"('{ticker}', '{SumsText(day)}', '{At("opens", ticker, day, "100.00")}', '101.00', '{At("lows", ticker, day, "99.00")}', '100.00', 1000000, 'eod', '{SumsText(day)}T22:00:00Z', '100.00')")) + ";");
            store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('GSPC', '{ticker}', '2004-12-31', NULL, 'fund', 'r');");
        }

        foreach (var series in new[] { PlanPointTest.Market, "SPY" })
        {
            store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES "
                + string.Join(", ", sessions.Prepend(new DateOnly(2026, 9, 30)).Select(day => $"('{series}', '{SumsText(day)}', '500.00', '500.00', '500.00', '500.00', 'r')")) + ";");
        }

        foreach (var (ticker, listed) in passed)
        {
            store.Execute("INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, entry, stop, target, cap, end, settled, source, pin) "
                + $"VALUES ('GSPC', '{DipRule.Name}', '{ticker}', '{listed}', 'the live rule', 1, '100.00', '90.00', NULL, 10, 'open', 0, 'night', '{LedgerReadings.Version}');");
        }

        const string before = FamilyRecords.LivePrefix + "S&P 500 dip rule at the next open";
        const string rule = FamilyRecords.LivePrefix + "S&P 500 dip rule under the close";
        var dials = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [DipCandidate.DropParameter] = -3,
            [DipCandidate.TrendParameter] = 50,
            [DipCandidate.SellParameter] = DipRule.RsiExit,
            [DipCandidate.LimitParameter] = 10,
            [DipCandidate.StopParameter] = 3,
            [DipCandidate.MarketParameter] = 6,
            [DipCandidate.VolumeParameter] = 0,
        };
        var waits = new Dictionary<string, double>(dials, StringComparer.Ordinal)
        {
            [PlanHook.EntryParameter] = PlanHook.Distance,
            [PlanHook.DistanceParameter] = 1,
            [PlanHook.WindowParameter] = 5,
        };
        var evaluator = new DipCandidate(PlanPointTest.Market);

        void Registered(int id, string candidate, IReadOnlyDictionary<string, double> parameters, string at) =>
            store.Execute("INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) "
                + $"VALUES ({id}, '{candidate}', 'dip', 'test', '{evaluator.Name}', '{CandidateEvaluator.Write(parameters)}', '{evaluator.Version}', 'registered', NULL, '{at}', 'constructed');");

        Registered(1, before, dials, "2026-10-05T12:00:00Z");
        Registered(2, rule, waits, "2026-11-02T12:00:00Z");

        var plan = PlanHook.Of(waits)!;
        var order = new PlanOrder(plan.Words, plan.Entry, 98, plan.Window, plan.Stop, 90, null, 2, null, [], null, null, 10).Json().Replace("'", "''", StringComparison.Ordinal);

        void Trade(string owner, string ticker, string listed, string? bought, string? fill, string? ended, string? held) =>
            store.Execute("INSERT INTO dip_trade (rule, index_code, ticker, session_date, place, entry, stop, time_limit, exit_average, risk_moves, bought_on, fill, ended_on, sale, end_reason, sessions, result, cost, plan) "
                + $"VALUES ('{owner}', 'GSPC', '{ticker}', '{listed}', 1, '100.00', '90.00', 10, 1, 5, {Quoted(bought)}, {Quoted(fill)}, {Quoted(ended)}, {(ended is null ? "NULL" : "'100.00'")}, '{(ended is null ? "open" : "exit")}', {(ended is null ? "NULL" : "4")}, {(ended is null ? "NULL" : "0")}, {(ended is null ? "NULL" : "0")}, {Quoted(held)});");

        static string Quoted(string? value) => value is null ? "NULL" : $"'{value}'";

        Trade(before, "FFF", "2026-10-06", "2026-10-07", "100.00", "2026-10-13", null);
        Trade(before, expected.GetProperty("replaced")[0].GetString()!, expected.GetProperty("replaced")[1].GetString()!, null, null, null, order);

        foreach (var one in expected.GetProperty("waited").EnumerateArray())
        {
            Trade(rule, one.GetProperty("ticker").GetString()!, one.GetProperty("listed").GetString()!, one.GetProperty("bought").GetString(), one.GetProperty("fill").GetString(), null, order);
        }

        return store;
    }

    // One line's trades and its answer on whether its change altered one count the same trades, its own account's, and a stock the
    // ledger's rule passed that the account never listed is in neither. A past stock or a pick not bought the answer read moves
    // the line, and a past stock it did not read leaves it as it was.
    // see: Whether a change altered a trade is counted over the trades its revision's account bought and the picks its plan bought none of
    // see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
    [Fact]
    public async Task ARevisionsTradesAndItsAnswerCountTheSameTradesAndAPastStockItReadWorksItsLineAgain()
    {
        using var store = TwoDipRevisionsStore();

        IReadOnlyList<string> Lines(string run) =>
            Query(store, $"SELECT number || '|' || first_session || '|' || COALESCE(last_session, '') || '|' || trades || '|' || altered || '|' || COALESCE(walked, '') || '|' || COALESCE(differing, '') || '|' || altered_words FROM verdict_revision WHERE run_id = '{run}' AND index_code = 'GSPC' AND family = '{DipRule.Name}' ORDER BY number;");

        string Detail(string run) => Text(store, $"SELECT detail FROM run_log WHERE run_id = '{run}';");

        string[] expected =
        [
            .. RevisionsExpected.GetProperty("dips").GetProperty("lines").EnumerateArray().Select(line => string.Join('|', new[] { "number", "from", "until", "trades", "altered", "walked", "differing", "words" }.Select(name => line.GetProperty(name).ToString()))),
        ];

        Assert.Equal(expected, Lines(await SumsRunAsync(store, 0)));

        var again = await SumsRunAsync(store, 1);

        Assert.Equal(expected, Lines(again));
        Assert.Contains("dip revisions kept", WorkedBy(store, again));

        store.Execute("UPDATE setup SET stop = '89.00' WHERE ticker = 'DDD';");

        var other = await SumsRunAsync(store, 2);

        Assert.Contains("dip recent worked", WorkedBy(store, other));
        Assert.Contains("dip revisions kept", WorkedBy(store, other));

        store.Execute("UPDATE setup SET stop = '89.00' WHERE ticker = 'CCC';");

        var moved = await SumsRunAsync(store, 3);

        Assert.Contains("dip revisions worked", WorkedBy(store, moved));
        Assert.Contains("GSPC dip revisions: past stocks", Detail(moved), StringComparison.Ordinal);
        Assert.Equal(expected, Lines(moved));

        // The order of a pick it bought none of waiting a session longer: the line read that pick, and its answer is the same.
        store.Execute("UPDATE dip_trade SET plan = REPLACE(plan, '\"window\":5', '\"window\":6') WHERE ticker = 'CCC';");

        var longer = await SumsRunAsync(store, 4);

        Assert.Contains("dip revisions worked", WorkedBy(store, longer));
        Assert.Contains("GSPC dip revisions: picks not bought", Detail(longer), StringComparison.Ordinal);
        Assert.Equal(expected, Lines(longer));
    }

    // Three revisions of a constructed rule, each listing trades, some closed and one its account had no cash for: each
    // earlier revision's trade count and result are those of its own account's walk, worked by hand beneath, and the running
    // revision's count is the trades the page draws its account bought.
    [Fact]
    public void EachRevisionsTradesAndResultAreThoseOfItsOwnAccount()
    {
        const string rule = "the live breakout rule";
        var night = new DateOnly(2026, 11, 20);
        CandidateRow Row(long id, int month, int day, string parameters) =>
            new(id, rule, "family-breakout", CandidateFamily.Registered, null, new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero), parameters);

        CandidateRow[] lineage = [Row(1, 10, 5, "{\"volumeMultiple\": 1.5}"), Row(2, 10, 19, "{\"volumeMultiple\": 2}"), Row(3, 11, 2, "{\"volumeMultiple\": 2.5}")];
        var sessions = Enumerable.Range(0, 60).Select(day => new DateOnly(2026, 10, 1).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && day <= night).ToArray();

        (PaperTrade, double?) Trade(string ticker, int month, int day, int? endedDay, decimal? sale, double? edge, string? never = null) =>
            (new PaperTrade(ticker, new DateOnly(2026, month, day).AddDays(1), 100m, 95m, endedDay is { } end ? new DateOnly(2026, month, end) : null, sale, 0m, 1, Listed: new DateOnly(2026, month, day), Edge: edge) { Uncompared = never },
             sale is { } sold ? (double)((sold - 100m) / 5m) : null);

        (PaperTrade, double?)[] trades =
        [
            Trade("AAA", 10, 6, 9, 110m, 1.5),
            Trade("BBB", 10, 7, 13, 97m, -0.8),
            Trade("CCC", 10, 8, null, null, null),
            Trade("DDD", 10, 20, 23, 105m, 0.6),
            Trade("EEE", 10, 21, null, null, null),
            Trade("HHH", 10, 22, 26, 105m, null),
            Trade("III", 10, 22, 26, 105m, null, Uncompared.NoPlan),
            Trade("FFF", 11, 3, 6, 104m, 0.2),
            Trade("GGG", 11, 4, null, null, null),
        ];
        var head = new PaperAccountSource("list-breakout", BreakoutRule.Name, PaperAccountView.Live, "Live", rule, null, false, [], null, rule);
        var source = PaperBooks.Started(head, trades, lineage[^1], [], lineage);
        var settings = new AccountSettings(100_000m, 1m, 0.1m);

        decimal? Close(string ticker, DateOnly session) => 100m;

        var walk = PaperAccount.Walk(settings, [.. source.Trades.Select(one => one.Trade)], sessions, Close);
        var view = new PaperAccountView(source.Key, BreakoutRule.Name, PaperAccountView.Live, "Live", rule, "within luck", null, "risks", [], walk, source.Trades.Count, 0, null, source.VersionFrom);
        var counts = VerdictRevisions.Counts(source, view, settings, sessions, night, Close);
        var page = PaperScreen.Page([source], [view], night, sessions, Close, new Dictionary<string, PaperStockRow>(), _ => null, string.Empty, "SPY", _ => null, settings: settings);
        var walks = PaperBooks.EarlierWalks(source, settings, sessions, night, Close);

        Assert.Equal(3, source.Revisions.Count);

        foreach (var revision in source.Revisions)
        {
            var (count, closed, result, _) = counts[revision.Name];

            if (revision.Running)
            {
                Assert.Equal(page.Traded[source.Key].Count, count);

                continue;
            }

            PaperTrade[] bought = [.. walks.Single(walk => walk.Version == revision.Name).Walk.Trades.Where(taken => taken.Skipped is null).Select(taken => taken.Trade)];
            double[] risks = [.. trades.Where(one => bought.Any(trade => trade.Ticker == one.Item1.Ticker)).Select(one => one.Item2).OfType<double>()];

            Assert.Equal(bought.Length, count);
            Assert.Equal(risks.Length > 0 ? risks.Average() : null, result);
            Assert.Equal(bought.Count(trade => trade.Ended is not null), closed.Closed);
        }

        // Revision 1 listed AAA, BBB and CCC; AAA sold at 110 and BBB at 97 on a buy of 100 and a stop of 95, 2 and -0.6
        // per $1 risked, their benchmarks leaving 1.5 and -0.8; CCC is open.
        Assert.Equal((3, 2), (counts["Revision 1"].Trades, counts["Revision 1"].Closed.Closed));
        Assert.Equal(0.7, counts["Revision 1"].Result!.Value, 12);
        Assert.Equal(0.35, counts["Revision 1"].Edge!.Value, 12);
        Assert.Equal("over 2 of 2 closed trades", counts["Revision 1"].Closed.Over());

        // Revision 2 closed DDD, compared at 0.6, HHH, whose comparison is still to come, and III, bought before the rule had a
        // plan: the mean is DDD's alone and the count says so of the other two.
        Assert.Equal((4, 3, 1, 1), (counts["Revision 2"].Trades, counts["Revision 2"].Closed.Closed, counts["Revision 2"].Closed.Compared, counts["Revision 2"].Closed.Waiting));
        Assert.Equal(0.6, counts["Revision 2"].Edge!.Value, 12);
        Assert.Equal("over 1 of 3 closed trades, 1 not compared yet, 1 not compared because it was bought before the rule had a plan to compare with", counts["Revision 2"].Closed.Over());
    }

    // Over a constructed store holding one stock's sessions of November 2026 and the live swing filter registered on its
    // second, with no line in the reasons list: a run stores its one revision reading no reason recorded, and the proof page
    // counts it.
    [Fact]
    public async Task ARunStoresEachRevisionAndOneWithNoLineReadsNoReasonRecorded()
    {
        using var store = new TemporaryStore().Migrated();
        var feed = RecordedTreasuryYieldFeed.FromFolder(SumsFixture);
        var days = Enumerable.Range(2, 19).Select(day => new DateOnly(2026, 11, day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES "
            + string.Join(", ", days.Select(day => $"('AAA', '{SumsText(day)}', '50.00', '50.50', '49.50', '50.00', 1000000, 'eod', '{SumsText(day)}T22:00:00Z', '50.00')")) + ";");
        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) "
            + $"VALUES (1, 'the live swing filter', 'pullback', 'test', '{SwingFilterRule.EvaluatorName}', '{{}}', 'v', 'registered', NULL, '2026-11-02T00:00:00Z', 'constructed');");

        Assert.Null(RevisionReasons.Of(SwingFilterRule.EvaluatorName, new DateOnly(2026, 11, 2)));
        Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));
        Assert.Equal(
            [$"GSPC|pullback|1|2026-11-02||{VerdictRevisions.FirstSettings}|{RevisionReasons.NoReason}||{VerdictRevisions.First}|{VerdictRevisions.FirstWords}"],
            Query(store, "SELECT index_code || '|' || family || '|' || number || '|' || first_session || '|' || COALESCE(last_session, '') || '|' || changed || '|' || why || '|' || COALESCE(why_from, '') || '|' || altered || '|' || altered_words FROM verdict_revision WHERE run_id = 'verdict-sums-20261207T150000Z';"));

        Assert.Equal(["0|0|{}"], Query(store, "SELECT closed || '|' || compared || '|' || never_compared FROM verdict_revision;"));

        Assert.Equal(0, await new VerdictSums(SumsClock(1), store.DatabaseFile, store.Root, feed).RunAsync(proof: true, new StringWriter()));

        var words = System.Net.WebUtility.HtmlDecode(File.ReadAllText(Path.Combine(store.Root, VerdictSums.ProofFolder, "verdict-sums-20261208T150000Z.html")));

        Assert.Contains($"1 revision(s) of 1 live rule(s); 1 read \"{RevisionReasons.NoReason}\".", words, StringComparison.Ordinal);
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE verdict_revision SET run_id = 'moved';"));
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("DELETE FROM verdict_revision;"));
    }

    // The store's register as it stood on 2026-12-11, its live rules' registrations whose settings changed: every live rule's
    // revisions on the three indexes, read by the rule page's own reading, are the ones worked by hand, and the reasons list
    // holds one line for each and for each change a remedy file has put live since, and none for any other.
    [Fact]
    public void TheReasonsListHoldsOneLineForEachRevisionOfEveryLiveRuleOnTheStoresRegister()
    {
        using var captured = JsonDocument.Parse(File.ReadAllText(Path.Combine(SumsFixture, "register-2026-12-11.json")));
        CandidateRow[] register =
        [
            .. captured.RootElement.GetProperty("registrations").EnumerateArray().Select(row => new CandidateRow(
                row.GetProperty("id").GetInt64(),
                row.GetProperty("candidate").GetString()!,
                row.GetProperty("evaluator").GetString()!,
                CandidateFamily.Registered,
                null,
                DateTimeOffset.Parse(row.GetProperty("registered_at").GetString()!, CultureInfo.InvariantCulture),
                row.GetProperty("parameters").GetRawText())),
        ];
        var families = SetupFamilies.PageOrder.Where(family => family != FundamentalsRule.Name).Append(QualityRule.Name).Append(ImprovingRule.Name).Distinct().ToArray();
        var read = new SortedDictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var index in WalkForwardTester.Indices)
        {
            foreach (var family in families)
            {
                CandidateRow[] lineage = [.. RuleRegister.Registrations(family, index == WalkForwardTester.LargeIndex, OwnStepCandidate.NameOf(index), register).Where(row => FamilyRecords.IsLive(row.Candidate))];

                if (lineage.Length == 0)
                {
                    continue;
                }

                Assert.Single(lineage.Select(row => row.Evaluator).Distinct());
                read.Add(lineage[0].Evaluator, [.. PaperBooks.RevisionsOf(lineage).Select(revision => revision.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))]);
            }
        }

        var store = RevisionsExpected.GetProperty("store");

        Assert.Equal(store.EnumerateObject().Select(one => one.Name).Order(StringComparer.Ordinal).ToArray(), read.Keys.ToArray());

        foreach (var rule in store.EnumerateObject())
        {
            Assert.Equal(rule.Value.EnumerateArray().Select(day => day.GetString()!).ToArray(), read[rule.Name]);
        }

        Assert.Equal(RevisionsExpected.GetProperty("revisions").GetInt32(), read.Values.Sum(days => days.Length));

        // The two rules put on another plan on the operator's word since, each registered as the file that makes the change states it.
        foreach (var step in RemedySteps(PutLive).Select(Arguments))
        {
            var live = register.Last(row => row.Candidate == step[2]);
            var changed = CandidateEvaluator.Read(live.Parameters)
                .Where(pair => !PlanHook.Parameters.Contains(pair.Key))
                .Concat(PlanHook.ParametersOf(PlanPrices.Named(step[4])!))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

            read[live.Evaluator] =
            [
                .. PaperBooks.RevisionsOf(
                [
                    .. register.Where(row => row.Evaluator == live.Evaluator),
                    live with
                    {
                        Id = register.Max(row => row.Id) + 1,
                        Candidate = ReplacedRules.NameFrom(live.Candidate, FamilyRecords.FirstSession(TheChange)),
                        RegisteredAt = TheChange,
                        Parameters = CandidateEvaluator.Write(changed),
                    },
                ]).Select(revision => revision.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ];
        }

        string[] listed =[.. read.SelectMany(rule => rule.Value.Select(day => rule.Key + " " + day)).Order(StringComparer.Ordinal)];
        string[] lines = [.. RevisionReasons.All.Select(line => line.Evaluator + " " + line.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Order(StringComparer.Ordinal)];

        Assert.Equal(lines.Length, lines.Distinct().Count());
        Assert.Equal(listed, lines);
        Assert.All(RevisionReasons.All, line => Assert.False(string.IsNullOrWhiteSpace(line.Why)));
    }

    // Each line's source is in the record: a decision by its name among the decisions and those previously decided, an entry
    // by its heading in PROGRESS or its archives, and an approval by its change, index and month among the store's approvals.
    [Fact]
    public void EveryReasonsSourceIsADecisionAnEntryOrAnApprovalTheRecordHolds()
    {
        var decisions = string.Concat(
            File.ReadAllText(Path.Combine(Repository.Root, "docs", "DECISIONS.md")),
            File.ReadAllText(Path.Combine(Repository.Root, "docs", "archive", "DECISIONS-previously-decided.md")));
        var headings = new[] { Path.Combine(Repository.Root, "docs", "PROGRESS.md") }
            .Concat(Directory.GetFiles(Path.Combine(Repository.Root, "docs", "archive"), "PROGRESS-*.md"))
            .SelectMany(File.ReadAllLines)
            .Where(line => line.StartsWith("### ", StringComparison.Ordinal))
            .ToArray();

        using var captured = JsonDocument.Parse(File.ReadAllText(Path.Combine(SumsFixture, "register-2026-12-11.json")));
        var approvals = captured.RootElement.GetProperty("approvals").EnumerateArray()
            .Where(one => one.GetProperty("decision").GetString() == "approved")
            .Select(one => RevisionReasons.Approval(
                one.GetProperty("proposal").GetString()!,
                OwnStepCandidate.NameOf(one.GetProperty("index_code").GetString()!),
                DateOnly.ParseExact(Regex.Match(one.GetProperty("run_id").GetString()!, @"-(\d{8})T").Groups[1].Value, "yyyyMMdd", CultureInfo.InvariantCulture).ToString("MMMM yyyy", CultureInfo.InvariantCulture)))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var line in RevisionReasons.All)
        {
            var decision = Regex.Match(line.Source, "^the decision \"(.+)\"$");
            var entry = Regex.Match(line.Source, "^the entry \"(.+)\"$");

            if (decision.Success)
            {
                Assert.Contains("**" + decision.Groups[1].Value + "**", decisions, StringComparison.Ordinal);
            }
            else if (entry.Success)
            {
                Assert.Contains(headings, heading => heading.StartsWith("### " + entry.Groups[1].Value + " ", StringComparison.Ordinal));
            }
            else
            {
                Assert.Contains(line.Source, approvals);
            }
        }
    }
}
