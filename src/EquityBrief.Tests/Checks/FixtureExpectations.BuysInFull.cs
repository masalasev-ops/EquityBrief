using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Verdicts;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: another plan put live for a price strategy on the operator's yes, over the register Strong earnings' live rules
// stood on. One command an index starts the new version under a name of its own and leaves none of the old one running; one command
// takes that back, before its first night or after; one stops a version left running beside the new one; and each refusal writes
// nothing.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
// see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
public partial class FixtureExpectations
{
    const string PutLive = "2026-12-28-strong-earnings-buys-in-full.txt";

    const string TakenBack = "2026-12-28-strong-earnings-waits-for-a-dip-again.txt";

    const string OldVersionClosed = "2026-12-29-the-old-strong-earnings-version-closed.txt";

    // The evening the change is made on, two hours before the night that first runs it.
    static readonly DateTimeOffset TheChange = new(2026, 12, 28, 22, 0, 0, TimeSpan.Zero);

    static readonly string[] StrongEarnings = ["drift-400", "drift-600"];

    static string[] RemedySteps(string file) =>
        [.. File.ReadAllLines(Path.Combine(Repository.Root, "tools", "remedies", file)).Where(line => line.Length > 0 && line[0] != '#')];

    // A remedy's steps run over a store in order, each a second after the one before it since a command's run id is its instant.
    static async Task RunSteps(TemporaryStore store, DateTimeOffset at, string file)
    {
        foreach (var (step, second) in RemedySteps(file).Select((step, second) => (step, second)))
        {
            var (code, said) = await RegisterVerbAt(store, at.AddSeconds(second), Arguments(step)[1..]);

            Assert.True(code == 0, said);
        }
    }

    // The live rules of the captured register, each registration retiring the one before it at its own instant and the newest written
    // again at the pin move of 10 December. Beside each of the two on the S&P 400 and 600 stand a variant whose one change is its market
    // check, one whose one change is the plan it had before the restart, and an older setting in the background; and beside the S&P
    // 400's Bounce a variant stating a plan and a market check of its own.
    static TemporaryStore StrongEarningsRegister()
    {
        var store = new TemporaryStore().Migrated();
        var pinned = new DateTimeOffset(2026, 12, 10, 15, 17, 6, TimeSpan.Zero);
        var rows = new List<(DateTimeOffset At, string Candidate, string Evaluator, IReadOnlyDictionary<string, double> Parameters, bool Retired)>();
        var newest = new SortedDictionary<string, (string Candidate, IReadOnlyDictionary<string, double> Parameters)>(StringComparer.Ordinal);

        void Live(string evaluator, DateTimeOffset at, string candidate, IReadOnlyDictionary<string, double> parameters)
        {
            if (newest.TryGetValue(evaluator, out var before))
            {
                rows.Add((at, before.Candidate, evaluator, before.Parameters, true));
            }

            rows.Add((at, candidate, evaluator, parameters, false));
            newest[evaluator] = (candidate, parameters);
        }

        using (var captured = JsonDocument.Parse(File.ReadAllText(Path.Combine(SumsFixture, "register-2026-12-11.json"))))
        {
            foreach (var row in captured.RootElement.GetProperty("registrations").EnumerateArray())
            {
                if (row.GetProperty("evaluator").GetString() is { } evaluator && (StrongEarnings.Contains(evaluator) || evaluator is "pullback-400" or "heavyweight-400" or "swing-filter"))
                {
                    Live(evaluator, DateTimeOffset.Parse(row.GetProperty("registered_at").GetString()!, CultureInfo.InvariantCulture), row.GetProperty("candidate").GetString()!, CandidateEvaluator.Read(row.GetProperty("parameters").GetRawText()));
                }
            }
        }

        var first = rows.Where(row => StrongEarnings.Contains(row.Evaluator)).GroupBy(row => row.Evaluator).ToDictionary(group => group.Key, group => group.First().Parameters);

        foreach (var (evaluator, live) in newest.ToArray())
        {
            Live(evaluator, pinned, live.Candidate, live.Parameters);
        }

        void Beside(string evaluator, string candidate, IReadOnlyDictionary<string, double> parameters) => rows.Add((pinned, candidate, evaluator, parameters, false));

        static IReadOnlyDictionary<string, double> WithNoPlan(IReadOnlyDictionary<string, double> parameters) =>
            Moved(
                parameters.Where(pair => !PlanHook.Parameters.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
                (PlanHook.EntryParameter, 0), (PlanHook.WindowParameter, 0), (PlanHook.StopParameter, 0), (PlanHook.SaleParameter, 0));

        foreach (var (evaluator, index, check) in new[] { ("drift-400", "S&P 400", (Name: "its market check on the S&P 500's breadth", Large: 2.0, Floor: 0.0)), ("drift-600", "S&P 600", (Name: "its market check on the index's own breadth", Large: 0.0, Floor: 0.4)) })
        {
            Beside(evaluator, $"the {index} drift rule, {check.Name}", Moved(newest[evaluator].Parameters, ("largeBreadth", check.Large), ("breadthFloor", check.Floor)));
            Beside(evaluator, $"the {index} drift rule, {CandidateRegistrar.TodaysPlan}", WithNoPlan(newest[evaluator].Parameters));
            Beside(evaluator, $"{FamilyRecords.BackgroundPrefix}{index} drift rule of 20 October", first[evaluator]);
        }

        Beside("pullback-400", "the S&P 400 pullback rule, its market check at 45% and bought at the next open", Moved(WithNoPlan(newest["pullback-400"].Parameters), ("breadthFloor", 0.45)));

        store.Execute(string.Join("\n", rows.OrderBy(row => row.At).Select((row, at) => Laid(
            "candidate_register",
            ("id", at + 1), ("candidate", row.Candidate), ("rule", "the rule"), ("test", "its record"), ("evaluator", row.Evaluator), ("parameters", CandidateEvaluator.Write(row.Parameters)),
            ("evaluator_version", CandidateEvaluators.Find(row.Evaluator)!.Version), ("event", row.Retired ? CandidateFamily.Retired : CandidateFamily.Registered), ("retires", row.Retired ? row.Candidate : null),
            ("registered_at", row.At.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)), ("evidence", row.Retired ? "constructed" : null)))));

        return store;
    }

    static string Laid(string table, params (string Column, object? Value)[] cells) =>
        RowOf(table, [.. cells.Where(cell => cell.Value is not null).Select(cell => (cell.Column, cell.Value!))]);

    // A stock a rule of the S&P 400 or 600 listed on a night, as its own step and the fill step write it: waiting, bought and held, ended,
    // or let go with the reason.
    static void ListedBy(TemporaryStore store, string candidate, string index, string ticker, string session, string? bought = null, string? ended = null, string? reason = null)
    {
        store.Execute(Laid(
            "index_rule_trade",
            ("candidate", candidate), ("index_code", index), ("family", DriftRule.Name), ("ticker", ticker), ("session_date", session), ("place", 2), ("entry", "50.25"), ("stop", "46.5"),
            ("target", "61.5"), ("trail", "3.1"), ("cap", 63), ("risk_moves", 1.9), ("reward_to_risk", 3.1), ("ended_on", ended), ("result", ended is null ? null : 1.6), ("cost", ended is null ? null : 0.02),
            ("benchmark", ended is null ? null : 0.3), ("members", ended is null ? null : 398), ("exit", 4), ("plan", "{\"Words\": \"as " + ticker + " was placed\"}")));

        if (bought is not null || reason is not null)
        {
            store.Execute(Laid(
                "trade_fill",
                ("source", "index_rule_trade"), ("index_code", index), ("owner", candidate), ("ticker", ticker), ("session_date", session), ("filled_on", bought), ("fill", bought is null ? null : "49.75"),
                ("past", ended is null ? null : "target"), ("result", ended is null ? null : 1.7), ("benchmark", ended is null ? null : 0.4), ("members", ended is null ? null : 397), ("edge", ended is null ? null : 1.3),
                ("reason", reason), ("filled_at", (bought ?? session) + "T23:30:00Z"), ("sold_on", ended), ("sale", ended is null ? null : "55.5")));
        }
    }

    static void ListedNight(TemporaryStore store, string rule, string index, string session, string source) =>
        store.Execute(Laid(
            "rule_night",
            ("index_code", index), ("session_date", session), ("family", DriftRule.Name), ("rule", rule), ("evaluated", 400), ("listed", 1), ("gates", "[]"), ("stretch", 3), ("mark", 9), ("flagged", 0), ("completed", 41),
            ("sessions", 1200), ("source", source)));

    // What a table holds under a name, every column but the name.
    static IReadOnlyList<string> Under(TemporaryStore store, string table, string name, string candidate, string from = "0001-01-01")
    {
        string[] columns = [.. Query(store, $"SELECT name FROM pragma_table_info('{table}');").Where(column => column != name)];
        var order = string.Join(", ", new[] { "session_date", "ticker" }.Where(columns.Contains));

        return Query(store, $"SELECT {string.Join(", ", columns)} FROM {table} WHERE {name} = '{candidate.Replace("'", "''", StringComparison.Ordinal)}' AND session_date >= '{from}' ORDER BY {order};");
    }

    static async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>> StandingAt(TemporaryStore store, string evaluator, DateTimeOffset at) =>
        CandidateFamily.Standing(await new CandidateRegistrar(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile).RowsAsync(), at)
            .Where(row => row.Evaluator == evaluator)
            .ToDictionary(row => row.Candidate, row => CandidateEvaluator.Read(row.Parameters), StringComparer.Ordinal);

    static async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>>> StrongEarningsStandingAt(TemporaryStore store, DateTimeOffset at)
    {
        var both = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>>(StringComparer.Ordinal);

        foreach (var evaluator in StrongEarnings)
        {
            both[evaluator] = await StandingAt(store, evaluator, at);
        }

        return both;
    }

    // Each setting two registrations state otherwise, "plan_entry 5 to 0", one left out read as none.
    static string[] Otherwise(IReadOnlyDictionary<string, double> from, IReadOnlyDictionary<string, double> to)
    {
        static string Stated(IReadOnlyDictionary<string, double> parameters, string name) => parameters.TryGetValue(name, out var value) ? value.ToString(CultureInfo.InvariantCulture) : "none";

        return [.. from.Keys.Union(to.Keys).Order(StringComparer.Ordinal).Where(name => Stated(from, name) != Stated(to, name)).Select(name => $"{name} {Stated(from, name)} to {Stated(to, name)}")];
    }

    static async Task<IReadOnlyList<RunningSetting>> RunningAt(TemporaryStore store, DateTimeOffset at) =>
        RunningSettings.Of(await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync(), at);

    static RunningSetting StrongEarningsOf(IReadOnlyList<RunningSetting> running, string index) => running.Single(one => one.Index == index && one.Strategy == DriftRule.Name);

    static IReadOnlyList<RuleRevision> RevisionsAt(IReadOnlyList<CandidateRow> register, string evaluator) =>
        PaperBooks.RevisionsOf([.. register.Where(row => row.Event == CandidateFamily.Registered && row.Evaluator == evaluator && FamilyRecords.IsLive(row.Candidate))]);

    // The two rules' stocks as they stood on the evening of the change: on the S&P 400 one an earlier revision listed, one sold, one
    // bought and held, one let go with its reason and one waiting; on the S&P 600 one bought and held. Each has listed on nights of
    // the past, of October and of this month.
    static async Task<(TemporaryStore Store, IReadOnlyDictionary<string, string> Live)> StrongEarningsListed()
    {
        var store = StrongEarningsRegister();
        var live = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var evaluator in StrongEarnings)
        {
            live[evaluator] = (await StandingAt(store, evaluator, TheChange)).Keys.Single(FamilyRecords.IsLive);

            var index = IndexEvaluator(evaluator).Index;

            foreach (var (session, source) in new[] { ("2019-01-02", "history"), ("2026-10-22", "night"), ("2026-12-24", "night") })
            {
                ListedNight(store, live[evaluator], index, session, source);
            }
        }

        ListedBy(store, live["drift-400"], "MID", "OLDR", "2026-11-12", bought: "2026-11-13");
        ListedBy(store, live["drift-400"], "MID", "SOLD", "2026-11-16", bought: "2026-11-18", ended: "2026-12-03");
        ListedBy(store, live["drift-400"], "MID", "HELD", "2026-12-01", bought: "2026-12-04");
        ListedBy(store, live["drift-400"], "MID", "GONE", "2026-12-02", reason: "not bought: its stop was reached first");
        ListedBy(store, live["drift-400"], "MID", "WAIT", "2026-12-09");
        ListedBy(store, live["drift-600"], "SML", "KEPT", "2026-11-19", bought: "2026-11-20");

        return (store, live);
    }

    // A version replaced as the register and the store held it while such a one still ran on beside the new one: its settings registered at
    // the change under the name of the revision it was, with a copy of all it had listed from its first session on.
    static string LeftBeside(TemporaryStore store, string live, int number, string since, DateTimeOffset at)
    {
        static string Quoted(string words) => words.Replace("'", "''", StringComparison.Ordinal);

        var name = PromotionSwaps.ReplacedName(live, number);

        string Copied(string table, string owner) =>
            string.Join(", ", Query(store, $"SELECT name FROM pragma_table_info('{table}');").Select(column => column == owner ? $"'{Quoted(name)}'" : column));

        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, registered_at) "
            + $"SELECT (SELECT MAX(id) + 1 FROM candidate_register), '{Quoted(name)}', rule, test, evaluator, parameters, evaluator_version, 'registered', '{at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}' "
            + $"FROM candidate_register WHERE candidate = '{Quoted(live)}' AND event = 'registered' ORDER BY id DESC LIMIT 1;");

        foreach (var (table, owner) in new[] { ("index_rule_trade", "candidate"), ("trade_fill", "owner") })
        {
            store.Execute($"INSERT INTO {table} SELECT {Copied(table, owner)} FROM {table} WHERE {owner} = '{Quoted(live)}' AND session_date >= '{since}';");
        }

        return name;
    }

    [Fact]
    public async Task OneCommandAnIndexPutsAnotherPlanLiveAndNothingOfTheVersionItReplacesRunsOn()
    {
        var (store, live) = await StrongEarningsListed();

        using (store)
        {
            var before = await StrongEarningsStandingAt(store, TheChange);
            var bounce = await StandingAt(store, "pullback-400", TheChange);
            var running = await RunningAt(store, TheChange);
            var rows = Scalar(store, "SELECT COUNT(*) FROM candidate_register;");
            var stood = StrongEarnings.ToDictionary(evaluator => evaluator, evaluator => (
                Trades: Under(store, "index_rule_trade", "candidate", live[evaluator]), Fills: Under(store, "trade_fill", "owner", live[evaluator]), Nights: Under(store, "rule_night", "rule", live[evaluator])));

            await RunSteps(store, TheChange, PutLive);

            var later = TheChange.AddMinutes(10);

            foreach (var (evaluator, index, number, changed) in new (string, string, int, string[])[]
            {
                ("drift-400", "S&P 400", 4, ["plan_distance 2.23 to none", "plan_entry 5 to 0", "plan_range_ceiling none to 0.5", "plan_range_floor none to 2", "plan_window 20 to 0"]),
                ("drift-600", "S&P 600", 2, ["plan_entry 2 to 0", "plan_range_ceiling none to 0.5", "plan_range_floor none to 2", "plan_window 20 to 0"]),
            })
            {
                var standing = await StandingAt(store, evaluator, later);
                var fresh = live[evaluator] + ", from 2026-12-28";
                var check = before[evaluator].Keys.Single(name => name.Contains("its market check on the", StringComparison.Ordinal) && !name.StartsWith("the live ", StringComparison.Ordinal) && name.StartsWith($"the {index} drift rule, ", StringComparison.Ordinal));

                // One live rule stands, the buy alone changed, and none at the settings it replaced; the variant with a market check of its
                // own takes the same new plan, and the plan's own variant and the one in the background stand as they stood.
                Assert.Equal([fresh], standing.Keys.Where(FamilyRecords.IsLive));
                Assert.Equal(changed, Otherwise(before[evaluator][live[evaluator]], standing[fresh]));
                Assert.Equal(changed, Otherwise(before[evaluator][check], standing[check]));
                Assert.Equal(before[evaluator].Count, standing.Count);
                Assert.All(standing.Keys.Except([fresh, check]), name => Assert.Empty(Otherwise(before[evaluator][name], standing[name])));

                // The new version holds nothing and reads every night its rule listed on, and what the rule's own words hold stands as it
                // stood.
                Assert.Empty(Under(store, "index_rule_trade", "candidate", fresh));
                Assert.Empty(Under(store, "trade_fill", "owner", fresh));
                Assert.Equal(stood[evaluator].Nights, Under(store, "rule_night", "rule", fresh));
                Assert.Equal(stood[evaluator].Trades, Under(store, "index_rule_trade", "candidate", live[evaluator]));
                Assert.Equal(stood[evaluator].Fills, Under(store, "trade_fill", "owner", live[evaluator]));
                Assert.Equal(stood[evaluator].Nights, Under(store, "rule_night", "rule", live[evaluator]));

                // The settings running are the new version's from its first session, and none ran on beside them.
                var now = StrongEarningsOf(await RunningAt(store, later), IndexEvaluator(evaluator).Index);

                Assert.Equal((new DateOnly(2026, 12, 28), (RanOnRule?)null), (now.From, now.RanOn));
                Assert.Equal(number + 1, RevisionsAt(await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync(), evaluator)[^1].Number);

                // What the command writes is said on its own row: four of the register, and each night the new version reads.
                var said = Assert.Single(Query(store, $"SELECT rows_written, detail FROM run_log WHERE detail LIKE '%{index} drift rule%' AND outcome = '{CandidateRegistrar.Registered}';"));

                Assert.StartsWith($"7|'{live[evaluator]}' replaced by '{fresh}' from 2026-12-28, which reads its 3 night(s); its trades are closed at the next open and its waiting orders cancelled; 1 variant(s) put on its plan: '{check}', on the evidence: ", said, StringComparison.Ordinal);
            }

            // A page's own connection reads nothing the two rules listed under the names they ran by.
            Assert.Null(await PageTickers(store, later));

            // Every column of the nights came across with a figure in it, so none is left out of the copy.
            Assert.All(Query(store, "SELECT name FROM pragma_table_info('rule_night');"), column => Assert.NotEqual(0, Scalar(store, $"SELECT COUNT({column}) FROM rule_night WHERE rule LIKE '%from 2026-12-28';")));

            // And no other strategy's rule moved.
            Assert.Equal(rows + 8, Scalar(store, "SELECT COUNT(*) FROM candidate_register;"));
            Assert.Equal(bounce.Select(rule => rule.Key + CandidateEvaluator.Write(rule.Value)), (await StandingAt(store, "pullback-400", later)).Select(rule => rule.Key + CandidateEvaluator.Write(rule.Value)));
            Assert.Equal(running.Where(one => one.Strategy != DriftRule.Name), (await RunningAt(store, later)).Where(one => one.Strategy != DriftRule.Name));
        }
    }

    // The stocks of the S&P 400's and 600's own trades a page's connection reads at an instant, none where it reads none.
    static async Task<string?> PageTickers(TemporaryStore store, DateTimeOffset at)
    {
        using (RunningSettings.Use(await RunningAt(store, at)))
        using (var page = OpenedWithoutTheStopped(store))
        using (var read = page.CreateCommand())
        {
            read.CommandText = "SELECT group_concat(ticker, ' ') FROM (SELECT ticker FROM index_rule_trade ORDER BY ticker);";

            return read.ExecuteScalar() as string;
        }
    }

    // A version left running beside the new one is stopped by the file's one line an index, which names it as the register does. Nothing
    // it wrote moves, the new version stands as it stood, and no page reads a trade of it, one it listed since the change among them.
    [Fact]
    public async Task AVersionLeftRunningBesideTheNewOneIsStoppedWithEveryRowKeptAndNoPageReadsOneOfThem()
    {
        var (store, live) = await StrongEarningsListed();

        using (store)
        {
            await RunSteps(store, TheChange, PutLive);

            string[] left = [LeftBeside(store, live["drift-400"], 4, "2026-11-16", TheChange), LeftBeside(store, live["drift-600"], 2, "2026-11-16", TheChange)];

            ListedBy(store, left[0], "MID", "LATE", "2026-12-28");
            ListedBy(store, live["drift-600"] + ", from 2026-12-28", "SML", "NEWP", "2026-12-28", bought: "2026-12-29");

            // The names the store gave them, apostrophes and all, are the ones the file stops.
            Assert.Equal(left, RemedySteps(OldVersionClosed).Select(step => Arguments(step)[2]));
            Assert.All(RemedySteps(OldVersionClosed), step => Assert.Equal(["register", "--retire", "--evidence"], [Arguments(step)[0], Arguments(step)[1], Arguments(step)[3]]));

            var stopped = new DateTimeOffset(2026, 12, 29, 13, 0, 0, TimeSpan.Zero);
            var before = await StrongEarningsStandingAt(store, stopped);
            var rows = Under(store, "index_rule_trade", "candidate", left[0]).Concat(Under(store, "trade_fill", "owner", left[0])).Concat(Under(store, "index_rule_trade", "candidate", left[1])).ToArray();

            Assert.Equal([5, 5], StrongEarnings.Select(evaluator => before[evaluator].Count));
            Assert.Equal(new RanOnRule(left[0], live["drift-400"], new DateOnly(2026, 11, 16), null), StrongEarningsOf(await RunningAt(store, stopped), "MID").RanOn);

            await RunSteps(store, stopped, OldVersionClosed);

            var later = stopped.AddMinutes(1);
            var after = await StrongEarningsStandingAt(store, later);

            foreach (var (evaluator, name) in StrongEarnings.Zip(left))
            {
                Assert.Equal(before[evaluator].Keys.Except([name]).Order(StringComparer.Ordinal), after[evaluator].Keys.Order(StringComparer.Ordinal));
                Assert.All(after[evaluator], rule => Assert.Empty(Otherwise(before[evaluator][rule.Key], rule.Value)));
            }

            Assert.Equal(new RanOnRule(left[0], live["drift-400"], new DateOnly(2026, 11, 16), stopped), StrongEarningsOf(await RunningAt(store, later), "MID").RanOn);
            Assert.Equal(new RanOnRule(left[1], live["drift-600"], new DateOnly(2026, 11, 16), stopped.AddSeconds(1)), StrongEarningsOf(await RunningAt(store, later), "SML").RanOn);
            Assert.Equal(rows, Under(store, "index_rule_trade", "candidate", left[0]).Concat(Under(store, "trade_fill", "owner", left[0])).Concat(Under(store, "index_rule_trade", "candidate", left[1])));
            Assert.Equal("NEWP", await PageTickers(store, later));
        }
    }

    // Taken back on the evening it was made, before a night ran it, the change leaves the register's rules, the running settings and every
    // row as they stood; and made again a week later it is the same change with a later first session.
    [Fact]
    public async Task ANewVersionTakenBackBeforeItsFirstNightNeverWasAndTheRuleStandsAgainAsItStood()
    {
        var (store, live) = await StrongEarningsListed();

        using (store)
        {
            static string[] Written(IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>> both) =>
                [.. both.SelectMany(one => one.Value.Select(rule => $"{one.Key} {rule.Key} {CandidateEvaluator.Write(rule.Value)}")).Order(StringComparer.Ordinal)];

            var before = Written(await StrongEarningsStandingAt(store, TheChange));
            var running = await RunningAt(store, TheChange);
            var trades = StrongEarnings.SelectMany(evaluator => Under(store, "index_rule_trade", "candidate", live[evaluator]).Concat(Under(store, "trade_fill", "owner", live[evaluator]))).ToArray();

            await RunSteps(store, TheChange, PutLive);

            // The Improvement loop says at once that the operator gave their word on it, on the two indexes it was made on.
            Assert.Contains($"{OneWordGiven} Nothing for you to do. It was applied on your word. {TheirWordOnIt(5)}.", await DecidedOn(store, TheChange.AddMinutes(1), "400"), StringComparison.Ordinal);
            Assert.Contains($"{OneWordGiven} Nothing for you to do. It was applied on your word. {TheirWordOnIt(3)}.", await DecidedOn(store, TheChange.AddMinutes(2), "600"), StringComparison.Ordinal);
            Assert.Contains(NoWordGiven, await DecidedOn(store, TheChange.AddMinutes(3), "500"), StringComparison.Ordinal);

            await RunSteps(store, TheChange.AddHours(1), TakenBack);

            var back = TheChange.AddHours(2);
            var register = await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync();

            Assert.Contains(NoWordGiven, await DecidedOn(store, back, "400"), StringComparison.Ordinal);

            Assert.Equal(before, Written(await StrongEarningsStandingAt(store, back)));
            Assert.Equal(running, await RunningAt(store, back));
            Assert.Equal([4, 2], StrongEarnings.Select(evaluator => RevisionsAt(register, evaluator)[^1].Number));
            Assert.Equal(trades, StrongEarnings.SelectMany(evaluator => Under(store, "index_rule_trade", "candidate", live[evaluator]).Concat(Under(store, "trade_fill", "owner", live[evaluator]))));
            Assert.Equal(6, Scalar(store, "SELECT COUNT(*) FROM index_rule_trade;"));
            Assert.Equal(2, Scalar(store, "SELECT COUNT(*) FROM run_log WHERE detail LIKE '%taken back before it ran a night%' AND detail LIKE '%standing again as it stood; 1 variant(s) put on its plan: %';"));

            ListedBy(store, live["drift-400"], "MID", "NEXT", "2026-12-30", bought: "2027-01-04");

            var again = new DateTimeOffset(2027, 1, 5, 22, 0, 0, TimeSpan.Zero);
            var (code, said) = await RegisterVerbAt(store, again, Arguments(RemedySteps(PutLive)[0])[1..]);

            Assert.True(code == 0, said);

            Assert.Equal([$"{live["drift-400"]}, from 2027-01-05"], (await StandingAt(store, "drift-400", again.AddMinutes(1))).Keys.Where(FamilyRecords.IsLive));
            Assert.Equal((new DateOnly(2027, 1, 5), (RanOnRule?)null), StrongEarningsOf(await RunningAt(store, again.AddMinutes(1)), "MID") is { } anew ? (anew.From, anew.RanOn) : default);
            Assert.Equal(["OLDR", "SOLD", "HELD", "GONE", "WAIT", "NEXT"], TextRows(store, $"SELECT ticker FROM index_rule_trade WHERE candidate = '{live["drift-400"]}' ORDER BY session_date;"));

            // A page reads nothing the S&P 400's listed, and the S&P 600's own trade, whose rule stands as it stood.
            Assert.Equal("KEPT", await PageTickers(store, again.AddMinutes(1)));
        }
    }

    // Taken back once nights have run, the settings replaced start again as a new version from the next session, and the version taken
    // back runs no more, every row it wrote kept under its own name.
    [Fact]
    public async Task ANewVersionTakenBackAfterItsNightsRunsNoMoreAndTheSettingsItReplacedStartAgain()
    {
        var (store, live) = await StrongEarningsListed();

        using (store)
        {
            var old = (await StandingAt(store, "drift-400", TheChange))[live["drift-400"]];
            var check = (await StandingAt(store, "drift-400", TheChange))["the S&P 400 drift rule, its market check on the S&P 500's breadth"];

            await RunSteps(store, TheChange, PutLive);

            var (fresh, again) = (live["drift-400"] + ", from 2026-12-28", live["drift-400"] + ", from 2027-01-05");

            ListedBy(store, fresh, "MID", "NEWP", "2026-12-29", bought: "2026-12-30");
            ListedNight(store, fresh, "MID", "2026-12-29", "night");

            string[] Listed() => [.. new[] { live["drift-400"], fresh }.SelectMany(rule => Under(store, "index_rule_trade", "candidate", rule).Concat(Under(store, "trade_fill", "owner", rule)))];

            var listed = Listed();
            var at = new DateTimeOffset(2027, 1, 5, 22, 0, 0, TimeSpan.Zero);

            await RunSteps(store, at, TakenBack);

            var standing = await StandingAt(store, "drift-400", at.AddMinutes(1));

            Assert.Equal([again], standing.Keys.Where(FamilyRecords.IsLive));
            Assert.Empty(Otherwise(old, standing[again]));
            Assert.Empty(Otherwise(check, standing["the S&P 400 drift rule, its market check on the S&P 500's breadth"]));
            Assert.Equal(4, standing.Count);
            Assert.Empty(Under(store, "index_rule_trade", "candidate", again));
            Assert.Equal(listed, Listed());
            Assert.Equal(4, Under(store, "rule_night", "rule", again).Count);

            var register = await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync();
            var revisions = RevisionsAt(register, "drift-400");

            Assert.Equal((new DateOnly(2027, 1, 5), (RanOnRule?)null), StrongEarningsOf(await RunningAt(store, at.AddMinutes(1)), "MID") is { } now ? (now.From, now.RanOn) : default);

            // Each of the two says why it started: the one the operator approved off the reasons list, and the one gone back to by the
            // revision whose settings it states.
            Assert.Equal([5, 6], revisions.TakeLast(2).Select(revision => revision.Number));
            Assert.Equal("It buys every pick at the next open, inside a price range, and no longer waits for a lower price, on the operator's word.", RevisionReasons.Of("drift-400", revisions[^2], revisions)!.Why);
            Assert.Equal("It went back to the settings of revision 4, on the operator's word.", RevisionReasons.Of("drift-400", revisions[^1], revisions)!.Why);

            // So do the sums' own lines of the two.
            var lines = VerdictRevisions.Lines(
                "MID", DriftRule.Name, "drift-400", PaperBooks.RevisionViews([.. register.Where(row => row.Event == CandidateFamily.Registered && row.Evaluator == "drift-400" && FamilyRecords.IsLive(row.Candidate))]), revisions, RevisionReasons.All,
                new Dictionary<string, (int, ComparedCount, double?, double?)>(), new Dictionary<int, VerdictRevisions.Alteration>());

            Assert.Equal(revisions.TakeLast(2).Select(revision => (revision.Number, RevisionReasons.Of("drift-400", revision, revisions)!.Why)), lines.TakeLast(2).Select(line => (line.Number, line.Why)));

            // And the Improvement loop counts both among the changes the operator gave their word on, the newer first.
            var decided = await DecidedOn(store, at.AddMinutes(1), "400");

            Assert.Contains("You gave your word on 2 changes on this index: 2 approved and 0 declined.", decided, StringComparison.Ordinal);
            Assert.Matches(
                "5 Jan 2027 Strong earnings Approved What it changed It went back to the settings of revision 4\\. What came of it Strong earnings runs it as revision 6 from the night of 5 Jan 2027\\..*"
                + "28 Dec 2026 Strong earnings Approved What it changed It buys every pick .* Strong earnings ran it as revision 5 from 28 Dec 2026 to 4 Jan 2027\\.",
                decided);
        }
    }

    const string OneWordGiven = "You gave your word on 1 change on this index: 1 approved and 0 declined.";

    const string NoWordGiven = "You have not yet given your word on any change on this index.";

    static string TheirWordOnIt(int number) => FormattableString.Invariant(
        $"28 Dec 2026 Strong earnings Approved What it changed It buys every pick at the next open, inside a price range, and no longer waits for a lower price. What came of it Strong earnings runs it as revision {number} from the night of 28 Dec 2026");

    // What the Improvement loop's page of an index says the operator decided, at an instant.
    static async Task<string> DecidedOn(TemporaryStore store, DateTimeOffset at, string index)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates), asSent: true);
        using var client = host.CreateClient();
        var card = Regex.Match(await client.GetStringAsync("/screens/loop?universe=" + index), "data-card=\"loop-decisions\".*?</section>", RegexOptions.Singleline).Value;

        return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(card, "^[^>]*>|<[^>]+>", " ")), "\\s+", " ");
    }

    // What the command refuses: each says why, leaves one row on the run log, and writes nothing else.
    [Fact]
    public async Task APlanPutLiveOrTakenBackWhereItCannotStandIsRefusedAndWritesNothing()
    {
        var (store, live) = await StrongEarningsListed();

        using (store)
        {
            var full = Arguments(RemedySteps(PutLive)[0])[4];
            var own = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.RuleSale).Words;
            var today = RuleHooks.Of((await StandingAt(store, "drift-400", TheChange))[live["drift-400"]]).Plan!.Words;
            var bounce = (await StandingAt(store, "pullback-400", TheChange)).Keys.Single(FamilyRecords.IsLive);
            var heavyweights = (await StandingAt(store, "heavyweight-400", TheChange)).Keys.Single();
            var second = 0;

            string[] Held() => [.. new[] { "candidate_register", "index_rule_trade", "trade_fill", "rule_night" }.Select(table => string.Join("\n", Query(store, $"SELECT * FROM {table} ORDER BY 1, 2, 3, 4, 5;")))];

            async Task Refused(string because, params string[] args)
            {
                var held = Held();
                var logged = Scalar(store, "SELECT COUNT(*) FROM run_log;");
                var (code, said) = await RegisterVerbAt(store, TheChange.AddSeconds(second++), args);

                Assert.Equal(1, code);
                Assert.Contains(because, said, StringComparison.Ordinal);
                Assert.Contains("nothing was written", said, StringComparison.Ordinal);
                Assert.Equal(held, Held());
                Assert.Equal(logged + 1, Scalar(store, "SELECT COUNT(*) FROM run_log;"));
            }

            static string[] Change(string rule, string plan) => [RegisterVerb.ReplaceLive, rule, "--combination", plan, "--evidence", "the operator's word"];

            await Refused("'the live S&P 400 drift rule' is no live rule standing registered", Change("the live S&P 400 drift rule", full));
            await Refused("is no live rule standing registered", Change("the S&P 400 drift rule, its market check on the S&P 500's breadth", full));
            await Refused("runs on 'swing-filter', which is no price strategy's on the S&P 400 or 600", Change("the live swing filter, version 5", full));
            await Refused("runs on 'heavyweight-400', which is no price strategy's on the S&P 400 or 600", Change(heavyweights, full));
            await Refused($"the plan '{own}' is the rule's own", Change(live["drift-400"], own));
            await Refused("'whenever it likes' names no plan the test of the buy and sell points walks", Change(live["drift-400"], "whenever it likes"));
            await Refused($"'{live["drift-400"]}' trades that plan already", Change(live["drift-400"], today));

            // The command line takes no blank evidence, and the registrar refuses one handed to it by any other way in.
            var stood = Held();
            var unsaid = await new CandidateRegistrar(FixedClock.At(TheChange, SessionZones.UnitedStates), store.DatabaseFile).ReplaceLiveAsync(live["drift-400"], PlanPrices.Named(full), " ", "register-unsaid");

            Assert.Equal(CandidateRegistrar.Refused, unsaid.Outcome);
            Assert.StartsWith($"'{live["drift-400"]}' was refused, so nothing was written: '{live["drift-400"]}' is not retired on no evidence", unsaid.Detail, StringComparison.Ordinal);
            Assert.Equal(stood, Held());

            await Refused($"'{bounce}' took the place of no other version, so there is nothing to go back to", RegisterVerb.GoBack, bounce, "--evidence", "the operator's word");

            // Made once, it is not made again on another plan before a night has run it.
            await RunSteps(store, TheChange.AddMinutes(1), PutLive);
            second = 120;
            await Refused($"'{live["drift-400"]}, from 2026-12-28' has run no night yet, so it is taken back before it is changed again", Change($"{live["drift-400"]}, from 2026-12-28", today));
        }
    }

    // The two files the change is made and taken back by name the live rules as the register names them, the plan as the test of buying
    // sooner worked it, and the first session the reasons list gives the change.
    [Fact]
    public async Task TheFilesOfTheChangeNameTheLiveRulesTheTestedPlanAndTheDayTheReasonsListGives()
    {
        using var store = StrongEarningsRegister();
        var (made, back) = (RemedySteps(PutLive), RemedySteps(TakenBack));
        var plans = new Dictionary<string, PlanCombination>(StringComparer.Ordinal)
        {
            ["drift-400"] = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.TypicalStop(2), PlanPoints.StagedSales) { Range = new RangeWidths(0.5, 2) }.Halving(3),
            ["drift-600"] = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.TypicalStop(2), PlanPoints.RuleSale) { Range = new RangeWidths(0.5, 2) }.Halving(2),
        };

        Assert.Equal((2, 2), (made.Length, back.Length));

        foreach (var (evaluator, at) in StrongEarnings.Select((evaluator, at) => (evaluator, at)))
        {
            var live = (await StandingAt(store, evaluator, TheChange)).Keys.Single(FamilyRecords.IsLive);
            var from = Assert.Single(RevisionReasons.All, line => line.Evaluator == evaluator && line.Why.StartsWith("It buys every pick at the next open", StringComparison.Ordinal)).From;
            var (change, undo) = (Arguments(made[at]), Arguments(back[at]));

            Assert.Equal(["register", RegisterVerb.ReplaceLive, live, "--combination", plans[evaluator].Words, "--evidence"], change[..^1]);
            Assert.Equal(plans[evaluator], PlanPrices.Named(change[4]));
            Assert.Equal(["register", RegisterVerb.GoBack, ReplacedRules.NameFrom(live, from), "--evidence"], undo[..^1]);
            Assert.All([change[^1], undo[^1]], evidence => Assert.False(string.IsNullOrWhiteSpace(evidence)));
            Assert.Equal(from, FamilyRecords.FirstSession(TheChange));
            Assert.All([PutLive, TakenBack], file => Assert.StartsWith(Day(from), file, StringComparison.Ordinal));
        }
    }
}
