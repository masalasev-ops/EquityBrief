using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Verdicts;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Verdicts;

using Microsoft.Data.Sqlite;

using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the verdict sums working only what moved. Over a constructed index of two live rules a run straight after
// a full one keeps every line, its rows the same but for the run they stand under; a change to one rule's registration works that
// rule's lines alone; a close that traded at another price moves what reads it and one restated for a dividend moves nothing; and
// the sources the sums work by are the ones the stored hash names.
// see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
public partial class FixtureExpectations
{
    internal static readonly string[] VerdictReuseClaims = [];

    // The tables a line's rows stand in, each a row's columns but the run it stands under.
    static readonly string[] SumsTables = ["verdict_account", "verdict_trade", "verdict_week", "verdict_year", "verdict_market", "verdict_revision", "take_profit_day", "stop_day"];

    static string[] RowsUnder(TemporaryStore store, string table, string run, string family = "%")
    {
        string[] columns = [.. Query(store, $"SELECT name FROM pragma_table_info('{table}') WHERE name <> 'run_id' ORDER BY cid;")];

        return [.. Query(store, $"SELECT {string.Join(" || '|' || ", columns.Select(column => $"quote(\"{column}\")"))} FROM {table} WHERE run_id = '{run}' AND family LIKE '{family}' ORDER BY 1;")];
    }

    // The constructed index with a second live rule, the breakout, its setups on the same stocks trailing a twentieth under.
    internal static TemporaryStore TwoRulesStore()
    {
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        var store = SumsStore(sessions);

        for (var one = 0; one < 9; one++)
        {
            var (ticker, day) = (SumsTickers[(one + 3) % SumsTickers.Length], SumsText(sessions[48 + (18 * one)]));

            store.Execute(
                "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, entry, stop, target, trail, cap, end, settled, source, pin) "
                + $"SELECT 'GSPC', 'breakout', ticker, session_date, 'the live rule', 1, close, printf('%.2f', close * 0.95), NULL, printf('%.2f', close * 0.05), 20, 'open', 0, 'night', '{LedgerReadings.Version}' FROM bar WHERE ticker = '{ticker}' AND session_date = '{day}';");
        }

        BreakoutRegistered(store, 2, "registered", null, BreakoutRule.Live.VolumeMultiple, "2026-11-03T00:00:00Z");

        return store;
    }

    static void BreakoutRegistered(TemporaryStore store, int id, string happened, int? retires, double multiple, string at) =>
        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) "
            + $"VALUES ({id}, 'the live breakout rule', 'breakout', 'test', '{BreakoutCandidate.EvaluatorName}', '{CandidateEvaluator.Write(BreakoutCandidate.ParametersOf(BreakoutRule.Live with { VolumeMultiple = multiple }))}', 'v', '{happened}', {(retires is { } one ? one.ToString(CultureInfo.InvariantCulture) : "NULL")}, '{at}', 'constructed');");

    internal static async Task<string> SumsRunAsync(TemporaryStore store, int days)
    {
        var said = new StringWriter();

        Assert.Equal(0, await new VerdictSums(SumsClock(days), store.DatabaseFile, store.Root, RecordedTreasuryYieldFeed.FromFolder(SumsFixture)).RunAsync(proof: false, said));

        return "verdict-sums-" + SumsClock(days).UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
    }

    // The four cards each rule's page draws from the sums, over the figures the read surface reads anew.
    static async Task<string[]> SumsPagesAsync(TemporaryStore store)
    {
        var sums = await new Api.Reading.ReadApi(store.DatabaseFile, SumsClock(2)).VerdictSumsAsync("GSPC");

        return
        [
            .. new[] { "pullback", "breakout" }.SelectMany(family =>
            {
                var head = new PaperAccountView("live-" + family, family, PaperAccountView.Live, family, "the live rule", Core.Loop.RuleVerdict.NotTested, null, "risks", [], null, 0, 0, null, null);
                var page = new PaperPageView([head], [], [], [], new PaperNotBought([]), [], null) { Sums = sums };

                return new[] { MarkRenderer.HistoryCard(page, head, new PaperLink("500", Rule: family)), MarkRenderer.AccountCard(page, head), MarkRenderer.YearsCard(page, head), MarkRenderer.SourcesCard(page, head) };
            }),
        ];
    }

    static string[] WorkedBy(TemporaryStore store, string run) =>
        [.. Query(store, $"SELECT family || ' ' || half || ' ' || CASE WHEN worked_run = run_id THEN 'worked' ELSE 'kept' END FROM verdict_basis WHERE run_id = '{run}' ORDER BY family, half;")];

    [Fact]
    public async Task ARunStraightAfterAFullOneKeepsEveryLineAndEveryRowIsTheSameButForItsRun()
    {
        using var store = TwoRulesStore();
        var full = await SumsRunAsync(store, 0);
        var pages = await SumsPagesAsync(store);
        var again = await SumsRunAsync(store, 1);

        // The pages the sums feed read the same, byte for byte, each naming the run that worked its figures.
        Assert.Equal(pages, await SumsPagesAsync(store));
        Assert.All(pages, page => Assert.Contains($"data-sums-run=\"{full}\"", page, StringComparison.Ordinal));
        Assert.All(pages, page => Assert.DoesNotContain("data-sums=\"none\"", page, StringComparison.Ordinal));

        string[] lines = ["breakout live", "breakout long", "breakout recent", "breakout revisions", "pullback live", "pullback long", "pullback recent", "pullback revisions"];

        Assert.Equal(lines.Select(line => line + " worked"), WorkedBy(store, full));
        Assert.Equal(lines.Select(line => line + " kept"), WorkedBy(store, again));
        Assert.Equal([full], Query(store, $"SELECT DISTINCT worked_run FROM verdict_basis WHERE run_id = '{again}';"));

        foreach (var table in SumsTables)
        {
            Assert.Equal(RowsUnder(store, table, full), RowsUnder(store, table, again));
        }

        Assert.NotEmpty(RowsUnder(store, "verdict_trade", again, "breakout"));
        Assert.Contains("8 of 8 lines kept from the run before", Text(store, $"SELECT detail FROM run_log WHERE run_id = '{again}';"), StringComparison.Ordinal);
        Assert.Contains("0 of 8 lines kept from the run before", Text(store, $"SELECT detail FROM run_log WHERE run_id = '{full}';"), StringComparison.Ordinal);

        // What each line was worked from is inserted once and never changed.
        Assert.ThrowsAny<SqliteException>(() => store.Execute("UPDATE verdict_basis SET basis = 'x';"));
        Assert.ThrowsAny<SqliteException>(() => store.Execute("DELETE FROM verdict_basis;"));
    }

    [Fact]
    public async Task AChangeToOneRulesRegistrationWorksThatRulesLinesAlone()
    {
        using var store = TwoRulesStore();

        await SumsRunAsync(store, 0);
        BreakoutRegistered(store, 3, "retired", 2, BreakoutRule.Live.VolumeMultiple, "2026-12-07T16:00:00Z");
        BreakoutRegistered(store, 4, "registered", null, BreakoutRule.Live.VolumeMultiple + 0.25, "2026-12-07T16:00:01Z");

        var run = await SumsRunAsync(store, 1);

        Assert.Equal(
            ["breakout live worked", "breakout long worked", "breakout recent worked", "breakout revisions worked", "pullback live kept", "pullback long kept", "pullback recent kept", "pullback revisions kept"],
            WorkedBy(store, run));

        var detail = Text(store, $"SELECT detail FROM run_log WHERE run_id = '{run}';");

        Assert.Contains("4 of 8 lines kept", detail, StringComparison.Ordinal);
        Assert.Contains("GSPC breakout recent: registration", detail, StringComparison.Ordinal);
        Assert.DoesNotContain("GSPC pullback", detail, StringComparison.Ordinal);
    }

    // The AI stock picker's accounts are worked as one: where one of them moved, every one is worked again and none is kept.
    [Fact]
    public async Task APickerAccountThatMovedWorksEveryPickerAccountAndKeepsNone()
    {
        using var store = TwoRulesStore();
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        var (first, later) = (SumsText(sessions[^12]), SumsText(sessions[^6]));

        store.Execute($"INSERT INTO judge_pin (id, reading_pin_id, model, file, sha256, size, modified, context, prompt_version, written_at) VALUES (1, 1, 'm', 'f', 's', 1, '2026-11-01T00:00:00Z', 8192, '{Core.Judge.JudgePrompt.Version}', '{first}T23:00:00Z');");
        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) "
            + $"VALUES ('pick-first', '{first}', 'v', 1, 1, 'picked', '{first}T23:00:00Z', '{first}T23:10:00Z', 8, 1, 2, 0, '', 'GSPC', 'running');");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) "
            + $"SELECT session_date, 1, 'pick-first', 'GSPC', ticker, '1 week', '{Core.Judge.JudgeMenu.Whole}', 'A reason.', close, 2.0, printf('%.2f', close * 0.95), printf('%.2f', close * 1.1), NULL, NULL, 1 FROM bar WHERE ticker = 'AAA' AND session_date = '{first}';");
        store.Execute(
            "INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) "
            + $"SELECT session_date, 'GSPC', 1, ticker, 2.0, close, 2.0, 'fit', 'partner-account', '{first}T23:20:00Z' FROM bar WHERE ticker = 'BBB' AND session_date = '{first}';");

        var full = await SumsRunAsync(store, 0);
        string[] pickers = [.. WorkedBy(store, full).Where(line => !line.StartsWith("breakout ", StringComparison.Ordinal) && !line.StartsWith("pullback ", StringComparison.Ordinal))];

        // The running version's account, its fixed 5 and the trained partner's, the partner's judged last.
        Assert.Equal(["picker live worked", "picker fixed 5 live worked", "picker partner live worked"], pickers);

        store.Execute(
            "INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) "
            + $"SELECT session_date, 'GSPC', 1, ticker, 2.0, close, 2.0, 'fit', 'partner-account', '{later}T23:20:00Z' FROM bar WHERE ticker = 'CCC' AND session_date = '{later}';");

        var run = await SumsRunAsync(store, 1);

        var lines = WorkedBy(store, run);

        Assert.Equal(pickers, lines.Where(line => pickers.Contains(line)));
        Assert.All(lines.Except(pickers), line => Assert.EndsWith(" kept", line, StringComparison.Ordinal));
    }

    // A stock's closes halved back through a dividend or a split are the same closes as they traded, so nothing is worked again;
    // one close that traded a cent apart works every line that read it.
    [Fact]
    public async Task ACloseRestatedForADividendMovesNothingAndOneThatTradedAtAnotherPriceMovesEveryHalfThatReadIt()
    {
        using var store = TwoRulesStore();

        await SumsRunAsync(store, 0);
        store.Execute("DROP TRIGGER IF EXISTS bar_no_update;");
        store.Execute("UPDATE bar SET open = printf('%.4f', open / 2), high = printf('%.4f', high / 2), low = printf('%.4f', low / 2), close = printf('%.4f', close / 2) WHERE ticker = 'CCC';");

        Assert.All(WorkedBy(store, await SumsRunAsync(store, 1)), line => Assert.EndsWith(" kept", line, StringComparison.Ordinal));

        store.Execute("UPDATE bar SET raw_close = printf('%.2f', raw_close + 0.01) WHERE ticker = 'CCC' AND session_date = '2020-06-15';");

        var moved = WorkedBy(store, await SumsRunAsync(store, 2));

        Assert.Contains("breakout recent worked", moved);
        Assert.Contains("pullback recent worked", moved);
    }

    // Every source a line is worked by, read without its comments: a change to any of them changes the hash the sums hold, and a
    // run under another hash works every line again. A red here is answered by setting VerdictCode.Sources to the hash it names.
    [Fact]
    public void TheHashTheSumsHoldIsTheirOwnSourcesSo()
    {
        // The files are read off what the compiled code of the run reaches, with the folders named below beside them, so a file a
        // line is worked through is in the hash however the code moves, and no list can leave one out.
        Assert.All(WhereTheLinesAreWorked, Assert.NotNull);

        string[] reached = [.. SourcesReached.From(WhereTheLinesAreWorked.OfType<MethodBase>()).Where(path => !path.Contains("/obj/", StringComparison.Ordinal))];

        var sources = Repository.SourceFiles()
            .Select(file => (Path: Path.GetRelativePath(Repository.Root, file).Replace('\\', '/'), File: file))
            .Where(one => (reached.Contains(one.Path, StringComparer.Ordinal) || VerdictCodeOf.Any(part => one.Path.StartsWith(part, StringComparison.Ordinal))) && !one.Path.EndsWith("/VerdictCode.cs", StringComparison.Ordinal))
            .OrderBy(one => one.Path, StringComparer.Ordinal)
            .ToArray();

        string[] unread = [.. reached.Where(path => !path.EndsWith("/VerdictCode.cs", StringComparison.Ordinal) && !sources.Any(one => one.Path == path))];

        Assert.True(unread.Length == 0, "Reached by the sums and read by no hash: " + string.Join(", ", unread));
        Assert.True(sources.Length >= 200, $"Read {sources.Length} source(s) of the sums, expected at least 200.");
        Assert.All(VerdictCodeOf, part => Assert.Contains(sources, one => one.Path.StartsWith(part, StringComparison.Ordinal)));
        Assert.All(AccountArithmetic, path => Assert.Contains(sources, one => one.Path == path));

        var text = string.Join('\n', sources.Select(one => one.Path + "\n" + string.Join('\n', SourceStatements.WithoutComments(File.ReadAllText(one.File)).ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0))));

        Assert.Equal(VerdictCode.Sources, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16]);
    }

    // Where the sums are worked: the run, which works the half lines over the early and recent years, the books', the live line
    // from the rule's account, the picker's lines and the changes', and the account each live line is walked by.
    static readonly MethodBase?[] WhereTheLinesAreWorked =
    [
        typeof(VerdictSums).GetMethod(nameof(VerdictSums.RunAsync)),
        typeof(VerdictSums).GetMethod(nameof(VerdictSums.RebuiltAsync)),
        .. new[] { "LongLine", "LiveLine", "BookLinesAsync", "PickersAsync", "PickerLinesAsync", "ChangeLinesAsync" }
            .Select(name => typeof(VerdictSums).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)),
        typeof(PaperWork).GetMethod(nameof(PaperWork.WorkAsync)),
    ];

    // The account's arithmetic every live line and every half line's trades are worked by.
    static readonly string[] AccountArithmetic =
    [
        "src/EquityBrief.Core/Cards/PaperAccount.cs",
        "src/EquityBrief.Core/Cards/PaperAccount.Figures.cs",
        "src/EquityBrief.Core/Cards/PartSales.cs",
        "src/EquityBrief.Core/Cards/TradeEndings.cs",
        "src/EquityBrief.Core/Cards/AccountPlan.cs",
        "src/EquityBrief.Core/Readings/TradeCost.cs",
    ];

    static readonly string[] VerdictCodeOf =
    [
        "src/EquityBrief.Core/Verdicts/",
        "src/EquityBrief.Worker/Verdicts/",
        "src/EquityBrief.Worker/Loop/PlanPointTest",
        "src/EquityBrief.Worker/Loop/RuleTests",
        "src/EquityBrief.Worker/Loop/WalkForwardTester",
        "src/EquityBrief.Worker/History/LongHistoryReader",
        "src/EquityBrief.Core/Loop/Book",
        "src/EquityBrief.Core/Loop/DuringTheDay",
        "src/EquityBrief.Core/Loop/LoopPass",
        "src/EquityBrief.Core/Loop/Plan",
        "src/EquityBrief.Core/Loop/RuleHooks",
        "src/EquityBrief.Core/Loop/StopsDuringTheDay",
        "src/EquityBrief.Core/Loop/TakeProfit",
        "src/EquityBrief.Core/Loop/TradeExit",
        "src/EquityBrief.Core/History/LongLedger",
        "src/EquityBrief.Core/Candidates/RevisionReasons",
        "src/EquityBrief.Core/Paper/",
        "src/EquityBrief.Data/PaperReads",
        "src/EquityBrief.Core/Prices/",
        "src/EquityBrief.Core/Cards/PaperAccount",
        "src/EquityBrief.Core/Cards/PartSales",
        "src/EquityBrief.Core/Cards/TradeEndings",
        "src/EquityBrief.Core/Cards/AccountPlan",
        "src/EquityBrief.Core/Readings/TradeCost",
    ];

    // Every long job by its verb, each held as it starts: each of the worker's, started by hand and waiting for the night, reads
    // back from its own process below-normal priority and half the machine's processors and says so first, and the site sweep's
    // process says the same as it starts; a verb that is no long job runs as it was started, the night's among them.
    // see: Every long job runs below the operator's own work, at below-normal priority on at most half the machine's cores
    [Fact]
    public async Task ALongJobsOwnProcessRunsBelowNormalOnHalfTheProcessorsAndNoOtherVerbIsHeld()
    {
        using var store = new TemporaryStore().Migrated();
        using var night = NightLock.Take(store.Root, "2021-01-04")!;

        var held = $"runs at below-normal priority on {(OperatingSystem.IsWindows() || OperatingSystem.IsLinux() ? JobLimits.Half(Environment.ProcessorCount) : Environment.ProcessorCount)} of {Environment.ProcessorCount} processors";

        Process Start(string built, string verb)
        {
            var started = new ProcessStartInfo(Shell.Locate("dotnet")!, [built, verb]) { WorkingDirectory = store.Root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

            foreach (var (name, value) in store.WorkerEnvironment())
            {
                started.Environment[name] = value;
            }

            return Process.Start(started)!;
        }

        foreach (var verb in JobLimits.Verbs.Where(verb => verb != "site-sweep"))
        {
            using var process = Start(Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll"), verb);

            try
            {
                var said = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60)) ?? string.Empty;

                Assert.Equal($"{verb}: {held}", said);
                Assert.Equal(held["runs at ".Length..], JobLimits.Said(process, Environment.ProcessorCount));
                Assert.Equal(ProcessPriorityClass.BelowNormal, process.PriorityClass);
            }
            finally
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
        }

        using (var sweep = Start(Repository.BuildOutput("EquityBrief.Api", "EquityBrief.Api.dll"), "site-sweep"))
        {
            try
            {
                Assert.Equal($"site-sweep: {held}", await sweep.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60)));
            }
            finally
            {
                sweep.Kill(entireProcessTree: true);
                await sweep.WaitForExitAsync();
            }
        }

        Assert.Equal((4, 1, 1), (JobLimits.Half(8), JobLimits.Half(2), JobLimits.Half(1)));
        Assert.Equal((0xF0, 0b10, 0), ((int)JobLimits.MaskOf(8), (int)JobLimits.MaskOf(2), (int)JobLimits.MaskOf(1)));
        Assert.Null(JobLimits.Hold("nightly"));
        Assert.Null(JobLimits.Hold("fill-check"));

        // Each long job's script starts its verb through the worker, so each is held by the one call at its top.
        Assert.Equal(["judge-pick", "local-run", "loop-month", "off-peak", "site-sweep", "verdict-sums"], JobLimits.Verbs.Order(StringComparer.Ordinal));
    }
}
