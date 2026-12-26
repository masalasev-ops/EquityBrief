using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, a stopped strategy: the readers outside the night's own lists, each over a store holding the short-term dip's rows
// beside another strategy's and each worked twice, with the dip running and then with it stopped. The month's: the pool a past
// case is matched among, the score's check, the buy range's widths, the readings that go with winners, and the lists the walks
// take their strategies from. The night's: the live alarm, the waiting survivors, the fills and the reviewer. The week's: the
// setups the researcher asks for, and the lines waiting and confirmed. And a price that arrived late, and the long history.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
public partial class FixtureExpectations
{
    // What a reader says with the dip running, and then with it stopped.
    static async Task<(T Running, T Stopped)> RunningThenStopped<T>(Func<Task<T>> read)
    {
        var running = await read();

        using (StoppedStrategies.Use(TheDipStopped))
        {
            return (running, await read());
        }
    }

    [Fact]
    public async Task TheMonthsReadersOfPastSetupsReadNoRowOfAStoppedStrategy()
    {
        using var store = new TemporaryStore().Migrated();
        var alpha = LedgerReadings.IndexOf("alpha_six");

        // Thirty setups of the dip and thirty of the pullback on the S&P 500 in 2023, alike in every figure but their stocks,
        // each passed by its live rule and settled nine days on.
        foreach (var family in new[] { DipRule.Name, SetupFamilies.Pullback })
        {
            foreach (var (setup, at) in LinkedYear(2023, 30, at => at + 1).Select((setup, at) => (setup, at)))
            {
                store.Execute(
                    "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, trail, cap, result, cost, edge, end, ended_on, settled, source, pin, alpha_six) VALUES "
                    + FormattableString.Invariant($"('GSPC', '{family}', '{family[0]}{at:00}', '{setup.Session:yyyy-MM-dd}', 'the live rule', 1, 1, '100', '95', '110', NULL, 21, {setup.Result}, 0, {setup.Result}, 'target', '{setup.Session.AddDays(9):yyyy-MM-dd}', 1, 'history', 'x', {setup.Readings[alpha]});"));
            }
        }

        LoopRun(store, "loop-test-GSPC-1", "GSPC", "2026-10");
        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('IA', '2026-10-02', '10', '10', '10', '10', 1, 'test', '2026-10-02T21:00:00Z', '10');");

        var minutes = 0;

        FixedClock Clock() => FixedClock.At(new DateTimeOffset(2026, 10, 16, 12, minutes++, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        async Task<string> Said(Func<TextWriter, Task<int>> run)
        {
            var output = new StringWriter();

            Assert.Equal(0, await run(output));

            return output.ToString();
        }

        await using var connection = store.Open();

        Assert.Equal((60, 30), await RunningThenStopped(async () => (await LikePool.ReadAsync(connection, "GSPC", CancellationToken.None)).Count));

        var audited = await RunningThenStopped(() => Said(output => new ScoreAudit(Clock(), store.DatabaseFile, store.Root, output).RunAsync("GSPC")));

        Assert.Contains($"{ScoreAudit.Verb}: 60 settled swing setup(s) on the S&P 500;", audited.Running, StringComparison.Ordinal);
        Assert.Contains($"{ScoreAudit.Verb}: 30 settled swing setup(s) on the S&P 500;", audited.Stopped, StringComparison.Ordinal);

        var widths = await RunningThenStopped(() => Said(output => new RangeWidthTest(Clock(), store.DatabaseFile, store.Root, output).RunAsync("GSPC", picker: true)));

        Assert.Contains("GSPC: 60 stock session(s) the price families flagged walked", widths.Running, StringComparison.Ordinal);
        Assert.Contains("GSPC: 30 stock session(s) the price families flagged walked", widths.Stopped, StringComparison.Ordinal);

        var linked = await RunningThenStopped(() => Said(output => new WalkForwardTester(Clock(), store.DatabaseFile, store.Root, output).LinksAsync("GSPC", "2026-10", print: true)));

        Assert.Contains("dip, alpha_six: goes with winners", linked.Running, StringComparison.Ordinal);
        Assert.DoesNotContain("dip, ", linked.Stopped, StringComparison.Ordinal);
        Assert.All(new[] { linked.Running, linked.Stopped }, said => Assert.Contains("pullback, alpha_six: goes with winners", said, StringComparison.Ordinal));

        // The lists the month's walks take their strategies from: the graded exposure, the ranking and the long history's own search.
        string[] others = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name];
        var lists = await RunningThenStopped(() => Task.FromResult((ExposureProcedures.Families, RankingWalk.Families, LongSearch.SearchedOwn)));

        Assert.Equal([.. others, DipRule.Name], lists.Running.Item1);
        Assert.Equal([.. others, DipRule.Name], lists.Running.Item2);
        Assert.Equal([DipRule.Name], lists.Running.SearchedOwn);
        Assert.Equal(others, lists.Stopped.Item1);
        Assert.Equal(others, lists.Stopped.Item2);
        Assert.Empty(lists.Stopped.SearchedOwn);
    }

    [Fact]
    public async Task TheNightsReadersBesideItsListsLeaveAStoppedStrategyOut()
    {
        // The live alarm, over a month's run whose references hold the dip and the breakout on the S&P 400.
        using var alarm = new TemporaryStore().Migrated();

        alarm.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('IA', '2026-10-02', '10', '10', '10', '10', 1, 'test', '2026-10-02T21:00:00Z', '10');");
        LoopRun(alarm, "loop-test-MID-1", "MID", "2026-10");
        alarm.Execute("INSERT INTO loop_reference (run_id, index_code, family, place, entered, edge) VALUES "
            + string.Join(", ", new[] { DipRule.Name, BreakoutRule.Name }.Select(family => $"('loop-test-MID-1', 'MID', '{family}', 1, '2023-01-09', 0.5)")) + ";");

        var turn = 0;
        var alarmed = await RunningThenStopped(async () =>
            string.Join(", ", (await new LiveAlarmReader(ApprovalClock, alarm.DatabaseFile).RunAsync($"alarm-{turn++}")).Reads.Where(read => read.Index == "MID").Select(read => read.Family).Order(StringComparer.Ordinal)));

        Assert.Equal(("breakout, dip", "breakout"), alarmed);

        // The survivors waiting for a place, one of each.
        using var waiting = new TemporaryStore().Migrated();

        waiting.Execute("INSERT INTO setup_night (index_code, family, session_date, members, setups, live_passes, source) VALUES ('MID', 'pullback', '2026-12-04', 400, 0, 0, 'night');");

        foreach (var (id, family) in new[] { (1, DipRule.Name), (2, SetupFamilies.Pullback) })
        {
            var line = IdeaGrammar.Parse($"event {family}(400) · buy next open · stop 1 typical days · take profit none · sell after 63 sessions").Line!;

            waiting.Execute($"INSERT INTO survivor (id, notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES ({id}, {id}, 'MID', '{family}', '{line.Canonical}', '{{}}', '2026-12-03', '2026-12-03T13:00:00Z', 'r');");
            waiting.Execute($"INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES ({id}, '2026-12-03T13:00:00Z', 'queued', NULL, 'it waits', 'r');");
        }

        var minutes = 0;
        var queued = await RunningThenStopped(() =>
            new SurvivorDesk(FixedClock.At(new DateTimeOffset(2026, 12, 5, 1, minutes++, 0, TimeSpan.Zero), SessionZones.UnitedStates), waiting.DatabaseFile, waiting.Root).NightAsync($"night-{minutes}"));

        Assert.StartsWith("2 survivor(s) queued walked,", queued.Running, StringComparison.Ordinal);
        Assert.StartsWith("1 survivor(s) queued walked,", queued.Stopped, StringComparison.Ordinal);

        // The fills: two ended dips whose sessions have passed, each compared with the same plan on every stock.
        using var ended = ComparedStore(24);

        ComparedDip(ended, "SML", "provisional", planned: false);
        ComparedDip(ended, "MID", "the live MID dip rule", planned: true);

        using var beside = ended.Copy();
        TemporaryStore[] pair = [ended, beside];

        turn = 0;

        var filled = await RunningThenStopped(async () =>
        {
            var outcome = await ComparedFiller(pair[turn++]).RunAsync("fills");

            return (outcome.DipsCompared, outcome.DipsWaiting);
        });

        Assert.Equal(((2, 0), (0, 0)), filled);
        Assert.Equal(["2"], Query(ended, "SELECT COUNT(*) FROM trade_fill;"));
        Assert.Equal(["0"], Query(beside, "SELECT COUNT(*) FROM trade_fill;"));

        // The reviewer: a night the dip and the pullback each listed a stock on the S&P 600, and the dip alone on the S&P 400.
        using var listed = new TemporaryStore().Migrated();

        listed.Execute("INSERT INTO index_family_pick (index_code, session_date, ticker, family, state, place, also, held_index, held_family, held_night) VALUES ('SML', '2026-11-20', 'P1', 'pullback', 'listed', 1, '[]', NULL, NULL, NULL);");
        listed.Execute("INSERT INTO dip_pick (index_code, session_date, ticker, state, place) VALUES ('SML', '2026-11-20', 'D1', 'listed', 1), ('MID', '2026-11-20', 'D2', 'listed', 1);");

        var reviewed = await RunningThenStopped(async () =>
        {
            var output = new StringWriter();

            Assert.Equal(0, await new ReviewerDesk(FixedClock.At(new DateTimeOffset(2026, 11, 21, 4, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates), listed.DatabaseFile, listed.Root, output).PendingAsync(word: false));

            return output.ToString();
        });

        Assert.Contains("review: 2 index-night(s) holding a listed pick and no review", reviewed.Running, StringComparison.Ordinal);
        Assert.Contains("the S&P 600's night of 2026-11-20: 2 pick(s) across 2 family(ies)", reviewed.Running, StringComparison.Ordinal);
        Assert.Contains("the S&P 400's night of 2026-11-20: 1 pick(s)", reviewed.Running, StringComparison.Ordinal);
        Assert.Contains("review: 1 index-night(s) holding a listed pick and no review", reviewed.Stopped, StringComparison.Ordinal);
        Assert.Contains("the S&P 600's night of 2026-11-20: 1 pick(s) across 1 family(ies)", reviewed.Stopped, StringComparison.Ordinal);
        Assert.DoesNotContain("the S&P 400's night", reviewed.Stopped, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheWeeksResearchAsksNothingForAStoppedStrategyAndTakesUpNoLineOfIt()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var sunday = new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero);

        await new LocalRun(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), settings, FixedClock.At(sunday, SessionZones.UnitedStates), store.DatabaseFile, store.Root, NoWait).PinAsync(TextWriter.Null);

        // Two lines an earlier week left waiting and two the operator confirmed in the idea box, one of each strategy.
        using var lines = store.Copy();

        foreach (var (press, family) in new[] { (1, DipRule.Name), (2, SetupFamilies.Pullback) })
        {
            string Line(string index, int stop) =>
                IdeaGrammar.Parse($"event {family}({index}) · buy next open · stop {stop} typical days · take profit none · sell after 63 sessions").Line!.Canonical;

            lines.Execute($"INSERT INTO research_idea (run_id, index_code, family, rank, line, reason, outcome, notebook_id, written_at) VALUES ('earlier', 'MID', '{family}', 1, '{Line("400", 1)}', 'a reason', 'waiting', NULL, '2026-11-22T14:00:00Z');");
            lines.Execute($"INSERT INTO idea_box_confirm (press_id, line, confirmed_at) VALUES ({press}, '{Line("600", 2)}', '2026-11-2{press}T14:00:00Z');");
        }

        var minutes = 0;
        var weeks = await RunningThenStopped(async () =>
        {
            var refusing = new IdeaAnsweringFeed(
                ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the answers are the test's own")), settings),
                _ => throw new ReadingRefused(ReleaseAnswers.RuntimeRefused, "the runtime refused the prompt"));
            var clock = FixedClock.At(sunday.AddMinutes(minutes++), SessionZones.UnitedStates);
            var reader = new Researcher(refusing, settings, clock, lines.DatabaseFile, lines.Root, NoWait);
            var taken = string.Join(", ", (await reader.WaitingAsync()).Select(one => one.Family)) + " | " + string.Join(", ", (await reader.BoxedAsync()).Select(one => one.Family));

            await new Researcher(refusing, settings, clock, store.DatabaseFile, store.Root, NoWait).RunAsync(TextWriter.Null);

            return (refusing.Requests, refusing.Asked.Count(request => request.Instruction == BookPrompt.Instruction), taken);
        });

        // By hand: the four setups of each index and its books asked over two rounds, and with the dip stopped the other three and
        // the books; the dip asked for in the first week alone, and each line of it taken up in that week alone.
        Assert.Equal((2 * 3 * 5, 6, "dip, pullback | dip, pullback"), weeks.Running);
        Assert.Equal((2 * 3 * 4, 6, "pullback | pullback"), weeks.Stopped);
        Assert.Equal(["dip|3", "pullback|6"], Query(store, "SELECT family || '|' || COUNT(DISTINCT run_id || index_code) FROM research_ask WHERE family IN ('dip', 'pullback') GROUP BY family ORDER BY family;"));
    }

    [Fact]
    public async Task APriceThatArrivedLateIsReadAgainstNoRuleOfAStoppedStrategy()
    {
        using var running = DipStore();

        // DA fell by four a session on each of the last two and passes the dip. Its last session is left out of the night's file
        // and answered later, as it stood.
        IReadOnlyList<ProviderBar> answer =
        [
            .. Query(running, "SELECT session_date || '|' || open || '|' || high || '|' || low || '|' || close || '|' || volume FROM bar WHERE ticker = 'DA' ORDER BY session_date DESC LIMIT 2;")
                .Reverse()
                .Select(row => row.Split('|'))
                .Select(row => new ProviderBar(
                    DateOnly.ParseExact(row[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    decimal.Parse(row[1], CultureInfo.InvariantCulture),
                    decimal.Parse(row[2], CultureInfo.InvariantCulture),
                    decimal.Parse(row[3], CultureInfo.InvariantCulture),
                    decimal.Parse(row[4], CultureInfo.InvariantCulture),
                    decimal.Parse(row[4], CultureInfo.InvariantCulture),
                    long.Parse(row[5], CultureInfo.InvariantCulture))),
        ];

        running.Execute($"UPDATE bar SET source = 'bulk' WHERE session_date = '{DipNightSession}';");
        running.Execute($"DELETE FROM bar WHERE ticker = 'DA' AND session_date = '{DipNightSession}';");
        running.Execute($"INSERT INTO late_bar_ask (ticker, session_date, stage, asked_at, outcome, detail, run_id) VALUES ('DA', '{DipNightSession}', 'fetch', '2026-10-03T00:00:40Z', 'still missing', 'x', 'night-test');");
        TheNightFinished(running);

        using var stopped = running.Copy();
        TemporaryStore[] pair = [running, stopped];
        var turn = 0;
        var arrived = await RunningThenStopped(async () =>
        {
            var store = pair[turn++];

            Assert.Equal(1, (await Asker(store, new ScriptedBars(new Dictionary<string, IReadOnlyList<ProviderBar>> { ["DA"] = answer }), InTheOffPeakRun).OffPeakAsync("late-bars-run")).Arrived);

            return Query(store, "SELECT outcome || '|' || IFNULL(qualified, 'not read') FROM late_bar_ask WHERE stage = 'off-peak';").Single();
        });

        Assert.Equal(($"arrived|[\"{SetupFamilies.Dips.Label}\"]", "arrived|[]"), arrived);
        Assert.Equal(Query(running, "SELECT * FROM indicator ORDER BY 1, 2, 3;"), Query(stopped, "SELECT * FROM indicator ORDER BY 1, 2, 3;"));
    }

    [Fact]
    public async Task TheLongHistoryWrittenAgainLeavesAStoppedStrategysRowsAsTheyStood()
    {
        using var running = new TemporaryStore().Migrated();
        string[] sessions = [.. Enumerable.Range(0, 5).Select(at => new DateOnly(2018, 12, 3).AddDays(at).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))];

        // A member of the S&P 600 over one week of December 2018, and on each of its sessions a setup of the dip and one of the
        // breakout, with one row of each in the three tables written whole beside them.
        running.Execute("INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('SML', 'AAA', '2018-01-02', NULL, 'fund', 'r');");
        running.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES " + string.Join(", ", sessions.Select(day => LongBarRow("AAA", day, 100m))) + ";");

        foreach (var family in new[] { DipRule.Name, BreakoutRule.Name })
        {
            foreach (var day in sessions)
            {
                running.Execute(
                    "INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, cap, end, settled, source, pin, last_end, last_settled, run_id) VALUES "
                    + $"('SML', '{family}', 'AAA', '{day}', 'r', 1, 1, '100', '95', '110', 5, 'open', 0, 'long', 'p', 'open', 0, 'earlier');");
            }

            running.Execute($"INSERT INTO departed_setup (index_code, family, ticker, session_date, source, bought_at, last_session, last_close, run_id) VALUES ('SML', '{family}', 'GONE', '2020-03-02', 'history', '10', '2020-03-05', '11', 'earlier');");
            running.Execute($"INSERT INTO long_reading (index_code, family, year, reading, setups, settled, targets, crossing, read_through, run_id) VALUES ('SML', '{family}', 2009, 'as ruled', 7, 7, 3, 0, '2018-12-07', 'earlier');");
            running.Execute($"INSERT INTO long_outlier (index_code, family, ticker, session_date, edge, run_id) VALUES ('SML', '{family}', 'GONE', '2009-03-02', 25.0, 'earlier');");
        }

        using var stopped = running.Copy();

        static string Left(TemporaryStore store, string family) => string.Join(", ", new[] { "long_setup", "departed_setup", "long_reading", "long_outlier" }
            .Select(table => $"{table} {Query(store, $"SELECT COUNT(*) FROM {table} WHERE family = '{family}' AND run_id = 'earlier';").Single()}"));

        const string Whole = "long_setup 5, departed_setup 1, long_reading 1, long_outlier 1";
        const string Cleared = "long_setup 4, departed_setup 0, long_reading 0, long_outlier 0";

        Assert.Equal((Whole, Whole), (Left(running, DipRule.Name), Left(running, BreakoutRule.Name)));

        // One session cleared as a build writing it again clears it, and then a build finding every session written, which writes
        // the three tables beside it again, whole.
        TemporaryStore[] pair = [running, stopped];
        var turn = 0;

        await RunningThenStopped(async () =>
        {
            var store = pair[turn++];

            await using (var connection = store.Open())
            await using (var transaction = (SqliteTransaction)await connection.BeginTransactionAsync())
            {
                await SetupLedger.ClearLongSessionAsync(connection, transaction, "SML", new DateOnly(2018, 12, 5), CancellationToken.None);
                await transaction.CommitAsync();
            }

            store.Execute("INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, cap, end, settled, source, pin, last_end, last_settled, run_id) VALUES "
                + "('SML', 'drift', 'AAA', '2018-12-05', 'r', 1, 1, '100', '95', '110', 5, 'open', 0, 'long', 'p', 'open', 0, 'the test');");

            var output = new StringWriter();
            var code = await new SetupLedger(FixedClock.At(new DateTimeOffset(2026, 12, 27, 20, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile).LongBuildAsync(store.Root, "SML", output);

            Assert.True(code == 0, output.ToString());

            return code;
        });

        Assert.Equal((Cleared, Cleared), (Left(running, DipRule.Name), Left(running, BreakoutRule.Name)));
        Assert.Equal((Whole, Cleared), (Left(stopped, DipRule.Name), Left(stopped, BreakoutRule.Name)));
    }

    // The places of the worker that draw the dip's list, the night, a price that arrived late and the family run by hand, each on
    // the side of its own question that finds the dip running, and the worker holding what the register stopped before it reads
    // which run it was asked for, so a run started by hand leaves the dip out as the night does.
    [Fact]
    public void EveryPlaceThatDrawsTheDipsListAsksFirstWhetherItIsStopped()
    {
        var worker = Path.Combine("src", "EquityBrief.Worker") + Path.DirectorySeparatorChar;
        var drawing = Repository.SourceFiles()
            .Where(path => path.Contains(worker, StringComparison.Ordinal))
            .Select(path => (Name: Path.GetFileName(path), Text: Regex.Replace(File.ReadAllText(path), @"\s+", " ")))
            .SelectMany(file => Regex.Matches(file.Text, @"\bnew (?:[A-Za-z]+\.)*DipFamily\(").Select(match => (file.Name, Before: file.Text[Math.Max(0, match.Index - 160)..match.Index])))
            .OrderBy(site => site.Name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(["LateBarReadings.cs", "Nightly.cs", "Program.cs"], drawing.Select(site => site.Name));
        Assert.EndsWith("var dipping = !StoppedStrategies.Is(DipRule.Name); var dips = dipping ? await ", drawing[0].Before, StringComparison.Ordinal);
        Assert.EndsWith("} else { var drawn = await ", drawing[1].Before, StringComparison.Ordinal);
        Assert.EndsWith("&& !StoppedStrategies.Is(EquityBrief.Core.Families.DipRule.Name)) { var dips = await ", drawing[2].Before, StringComparison.Ordinal);

        var started = Regex.Replace(File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Program.cs")), @"\s+", " ");
        var held = started.IndexOf("using var withoutTheStopped = StoppedStrategies.Use( DataRootNow(args)", StringComparison.Ordinal);

        Assert.InRange(held, 0, started.IndexOf("return (args.Length > 0 ? args[0] : string.Empty) switch", StringComparison.Ordinal));
    }
}
