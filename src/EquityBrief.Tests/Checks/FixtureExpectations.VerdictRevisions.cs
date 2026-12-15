using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: each live rule's revisions as the verdict sums line them, worked by hand. A constructed book's
// registrations and its two changes in code make four revisions, each with its sessions, what changed going into it, its
// reason or none recorded, and whether its change altered a trade; a walked change's answer is counted off each setup's two
// answers, and an unwalked one says why; each revision's trades and result are the ones the rule page's earlier revisions
// table reads over the same accounts; and the reasons list holds one line for each revision of every live rule on the three
// indexes, read off the store's register, each citing a decision, an entry or an approval the record holds.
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
    public void AWalkedChangesAnswerIsCountedOffEachSetupsTwoAnswersAndAnUnwalkedOneSaysWhy()
    {
        foreach (var one in RevisionsExpected.GetProperty("walked").EnumerateArray())
        {
            var bought = one.GetProperty("bought").EnumerateArray().Select(pair => (pair[0].GetBoolean(), pair[1].GetBoolean())).ToArray();
            var answer = VerdictRevisions.Compared(one.GetProperty("before").GetInt32(), bought);

            Assert.Equal(one.GetProperty("altered").GetString(), answer.Altered);
            Assert.Equal(one.GetProperty("walked").GetInt32(), answer.Walked);
            Assert.Equal(one.GetProperty("differing").GetInt32(), answer.Differing);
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

    // Three revisions of a constructed rule, each listing trades, some closed and one its account had no cash for: each
    // earlier revision's trade count and result are the ones the rule page's earlier revisions table reads, and the running
    // revision's count is the trades the page draws its account bought.
    [Fact]
    public void EachRevisionsTradesAndResultAreTheOnesTheRulePagesEarlierRevisionsTableReads()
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
        var page = PaperScreen.Page([source], [view], night, sessions, Close, new Dictionary<string, PaperStockRow>(), _ => null, null, string.Empty, "SPY", _ => null, settings: settings);
        var earlier = page.EarlierTraded[source.Key];

        Assert.Equal(3, source.Revisions.Count);

        foreach (var revision in source.Revisions)
        {
            var (count, closed, result, _) = counts[revision.Name];

            if (revision.Running)
            {
                Assert.Equal(page.Traded[source.Key].Count, count);

                continue;
            }

            PaperBoughtView[] drawn = [.. earlier.Where(trade => trade.Version == revision.Name)];
            double[] risks = [.. drawn.Where(trade => trade.Closed?.Risks is not null).Select(trade => trade.Closed!.Risks!.Value)];

            Assert.Equal(drawn.Length, count);
            Assert.Equal(risks.Length > 0 ? risks.Average() : null, result);
            Assert.Equal(drawn.Count(trade => trade.Closed is not null), closed.Closed);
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
    // holds one line for each and none for any other.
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

        string[] listed = [.. read.SelectMany(rule => rule.Value.Select(day => rule.Key + " " + day)).Order(StringComparer.Ordinal)];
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
