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
// stood on. One command an index starts the new version under a name of its own and leaves the old one running beside it on paper with a
// copy of all it listed; one command takes that back, before its first night or after; and each refusal writes nothing.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public partial class FixtureExpectations
{
    const string PutLive = "2026-12-28-strong-earnings-buys-in-full.txt";

    const string TakenBack = "2026-12-28-strong-earnings-waits-for-a-dip-again.txt";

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

    [Fact]
    public async Task OneCommandAnIndexPutsAnotherPlanLiveAndTheOldVersionRunsOnBesideItWithAllItListed()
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

            foreach (var (evaluator, index, number, changed, kept) in new (string, string, int, string[], (int Trades, int Fills))[]
            {
                ("drift-400", "S&P 400", 4, ["plan_distance 2.23 to none", "plan_entry 5 to 0", "plan_range_ceiling none to 0.5", "plan_range_floor none to 2", "plan_window 20 to 0"], (4, 3)),
                ("drift-600", "S&P 600", 2, ["plan_entry 2 to 0", "plan_range_ceiling none to 0.5", "plan_range_floor none to 2", "plan_window 20 to 0"], (1, 1)),
            })
            {
                var standing = await StandingAt(store, evaluator, later);
                var words = live[evaluator]["the live ".Length..];
                var (fresh, beside) = ($"the live {words}, from 2026-12-28", FormattableString.Invariant($"the {words}, as revision {number} ran"));
                var check = before[evaluator].Keys.Single(name => name.Contains("its market check on the", StringComparison.Ordinal) && !name.StartsWith("the live ", StringComparison.Ordinal) && name.StartsWith($"the {index} drift rule, ", StringComparison.Ordinal));

                // One live rule stands, the buy alone changed, the version it replaced beside it at the settings it ran on; the variant
                // with a market check of its own takes the same new plan, and the plan's own variant and the one in the background stand
                // as they stood.
                Assert.Equal([fresh], standing.Keys.Where(FamilyRecords.IsLive));
                Assert.Equal(changed, Otherwise(before[evaluator][live[evaluator]], standing[fresh]));
                Assert.Empty(Otherwise(before[evaluator][live[evaluator]], standing[beside]));
                Assert.Equal(changed, Otherwise(before[evaluator][check], standing[check]));
                Assert.Equal(before[evaluator].Count + 1, standing.Count);
                Assert.All(standing.Keys.Except([fresh, beside, check]), name => Assert.Empty(Otherwise(before[evaluator][name], standing[name])));

                // The new version holds nothing and reads every night its rule listed on. The one beside it holds a copy, column for
                // column, of all it listed since 16 November, and what the rule's own words hold stands as it stood.
                Assert.Empty(Under(store, "index_rule_trade", "candidate", fresh));
                Assert.Empty(Under(store, "trade_fill", "owner", fresh));
                Assert.Equal(stood[evaluator].Nights, Under(store, "rule_night", "rule", fresh));
                Assert.Empty(Under(store, "rule_night", "rule", beside));
                Assert.Equal(kept.Trades, Under(store, "index_rule_trade", "candidate", beside).Count);
                Assert.Equal(kept.Fills, Under(store, "trade_fill", "owner", beside).Count);
                Assert.Equal(Under(store, "index_rule_trade", "candidate", live[evaluator], "2026-11-16"), Under(store, "index_rule_trade", "candidate", beside));
                Assert.Equal(Under(store, "trade_fill", "owner", live[evaluator], "2026-11-16"), Under(store, "trade_fill", "owner", beside));
                Assert.Equal(stood[evaluator].Trades, Under(store, "index_rule_trade", "candidate", live[evaluator]));
                Assert.Equal(stood[evaluator].Fills, Under(store, "trade_fill", "owner", live[evaluator]));
                Assert.Equal(stood[evaluator].Nights, Under(store, "rule_night", "rule", live[evaluator]));

                // The settings running are the new version's from its first session, the old one named beside them by the revision it was.
                var now = StrongEarningsOf(await RunningAt(store, later), IndexEvaluator(evaluator).Index);

                Assert.Equal((new DateOnly(2026, 12, 28), new ReplacedRule(beside, number, new DateOnly(2026, 11, 16), new DateOnly(2026, 12, 28))), (now.From, now.Beside));
                Assert.Equal(FormattableString.Invariant($"Revision {number}, replaced on 28 Dec 2026"), now.Beside!.Name);
                Assert.Equal(number + 1, RevisionsAt(await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync(), evaluator)[^1].Number);

                // What the command writes is said on its own row: five of the register, and each row copied.
                var said = Assert.Single(Query(store, $"SELECT rows_written, detail FROM run_log WHERE detail LIKE '%{index} drift rule%' AND outcome = '{CandidateRegistrar.Registered}';"));

                Assert.StartsWith(FormattableString.Invariant($"{5 + kept.Trades + kept.Fills + 3}|'{live[evaluator]}' replaced by '{fresh}' from 2026-12-28, running on beside it as '{beside}' with a copy of its {kept.Trades} trade(s) and order(s) and {kept.Fills} fill(s) from 2026-11-16, the new version reading its 3 night(s); 1 variant(s) put on its plan: '{check}', on the evidence: "), said, StringComparison.Ordinal);
            }

            // A page's own connection reads what the versions beside the new ones list under their whole names, the apostrophes of the
            // S&P 600's "its print's quarter's revenue" among them, and nothing listed under the names the two rules ran by.
            using (RunningSettings.Use(await RunningAt(store, later)))
            using (var page = OpenedWithoutTheStopped(store))
            using (var read = page.CreateCommand())
            {
                read.CommandText = "SELECT group_concat(ticker, ' ') FROM (SELECT ticker FROM index_rule_trade ORDER BY ticker);";
                Assert.Equal("GONE HELD KEPT SOLD WAIT", read.ExecuteScalar());
            }

            // Every column the two tables hold came across with a figure in it, so none is left out of the copy.
            foreach (var (table, name) in new[] { ("index_rule_trade", "candidate"), ("trade_fill", "owner"), ("rule_night", "rule") })
            {
                Assert.All(Query(store, $"SELECT name FROM pragma_table_info('{table}');"), column => Assert.NotEqual(0, Scalar(store, $"SELECT COUNT({column}) FROM {table} WHERE {name} LIKE '%{(table == "rule_night" ? "from 2026-12-28" : "as revision 4 ran")}';")));
            }

            // And no other strategy's rule moved.
            Assert.Equal(rows + 10, Scalar(store, "SELECT COUNT(*) FROM candidate_register;"));
            Assert.Equal(bounce.Select(rule => rule.Key + CandidateEvaluator.Write(rule.Value)), (await StandingAt(store, "pullback-400", later)).Select(rule => rule.Key + CandidateEvaluator.Write(rule.Value)));
            Assert.Equal(running.Where(one => one.Strategy != DriftRule.Name), (await RunningAt(store, later)).Where(one => one.Strategy != DriftRule.Name));
        }
    }

    // Taken back on the evening it was made, before a night ran it, the change leaves the register's rules, the running settings and every
    // row as they stood; and made again a week later it is the same change with a later first session, what the rule listed in between
    // given to the version it replaces as well.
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

            var copied = Scalar(store, "SELECT COUNT(*) FROM index_rule_trade;");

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
            Assert.Equal(copied, Scalar(store, "SELECT COUNT(*) FROM index_rule_trade;"));
            Assert.Equal(2, Scalar(store, "SELECT COUNT(*) FROM run_log WHERE detail LIKE '%taken back before it ran a night%' AND detail LIKE '%standing again as it stood; 1 variant(s) put on its plan: %';"));

            ListedBy(store, live["drift-400"], "MID", "NEXT", "2026-12-30", bought: "2027-01-04");

            var again = new DateTimeOffset(2027, 1, 5, 22, 0, 0, TimeSpan.Zero);
            var (code, said) = await RegisterVerbAt(store, again, Arguments(RemedySteps(PutLive)[0])[1..]);

            Assert.True(code == 0, said);

            var beside = $"the {live["drift-400"]["the live ".Length..]}, as revision 4 ran";

            Assert.Equal([$"{live["drift-400"]}, from 2027-01-05"], (await StandingAt(store, "drift-400", again.AddMinutes(1))).Keys.Where(FamilyRecords.IsLive));
            Assert.Equal(new ReplacedRule(beside, 4, new DateOnly(2026, 11, 16), new DateOnly(2027, 1, 5)), StrongEarningsOf(await RunningAt(store, again.AddMinutes(1)), "MID").Beside);
            Assert.Equal(["SOLD", "HELD", "GONE", "WAIT", "NEXT"], TextRows(store, $"SELECT ticker FROM index_rule_trade WHERE candidate = '{beside}' ORDER BY session_date;"));
        }
    }

    // Taken back once nights have run, the settings replaced start again as a new version from the next session, the version taken back
    // runs on beside it in its turn with what it listed, and the one that ran beside it is retired with its rows kept.
    [Fact]
    public async Task ANewVersionTakenBackAfterItsNightsRunsOnBesideTheSettingsItReplacedWhichStartAgain()
    {
        var (store, live) = await StrongEarningsListed();

        using (store)
        {
            var old = (await StandingAt(store, "drift-400", TheChange))[live["drift-400"]];
            var check = (await StandingAt(store, "drift-400", TheChange))["the S&P 400 drift rule, its market check on the S&P 500's breadth"];

            await RunSteps(store, TheChange, PutLive);

            var words = live["drift-400"]["the live ".Length..];
            var (fresh, replaced) = ($"the live {words}, from 2026-12-28", $"the {words}, as revision 4 ran");
            var bought = (await StandingAt(store, "drift-400", TheChange.AddMinutes(1)))[fresh];

            ListedBy(store, fresh, "MID", "NEWP", "2026-12-29", bought: "2026-12-30");
            ListedNight(store, fresh, "MID", "2026-12-29", "night");
            ListedBy(store, replaced, "MID", "DIPP", "2026-12-29");

            var kept = Under(store, "index_rule_trade", "candidate", replaced);
            var at = new DateTimeOffset(2027, 1, 5, 22, 0, 0, TimeSpan.Zero);

            await RunSteps(store, at, TakenBack);

            var standing = await StandingAt(store, "drift-400", at.AddMinutes(1));
            var (again, beside) = ($"the live {words}, from 2027-01-05", $"the {words}, from 2026-12-28, as revision 5 ran");

            Assert.Equal([again], standing.Keys.Where(FamilyRecords.IsLive));
            Assert.Empty(Otherwise(old, standing[again]));
            Assert.Empty(Otherwise(bought, standing[beside]));
            Assert.Empty(Otherwise(check, standing["the S&P 400 drift rule, its market check on the S&P 500's breadth"]));
            Assert.DoesNotContain(replaced, standing.Keys);
            Assert.Equal(5, standing.Count);
            Assert.Empty(Under(store, "index_rule_trade", "candidate", again));
            Assert.Equal(Under(store, "index_rule_trade", "candidate", fresh), Under(store, "index_rule_trade", "candidate", beside));
            Assert.Equal(["NEWP"], TextRows(store, $"SELECT ticker FROM index_rule_trade WHERE candidate = '{beside}';"));
            Assert.Equal(kept, Under(store, "index_rule_trade", "candidate", replaced));
            Assert.Equal(4, Under(store, "rule_night", "rule", again).Count);

            var register = await new PaperReads(store.DatabaseFile).RegisteredCandidatesAsync();
            var revisions = RevisionsAt(register, "drift-400");

            Assert.Equal(
                (new DateOnly(2027, 1, 5), new ReplacedRule(beside, 5, new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 5))),
                (StrongEarningsOf(await RunningAt(store, at.AddMinutes(1)), "MID").From, StrongEarningsOf(await RunningAt(store, at.AddMinutes(1)), "MID").Beside));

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

            await Refused($"no version '{live["drift-400"]}' replaced runs beside it", RegisterVerb.GoBack, live["drift-400"], "--evidence", "the operator's word");
            await Refused($"no version '{bounce}' replaced runs beside it", RegisterVerb.GoBack, bounce, "--evidence", "the operator's word");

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
