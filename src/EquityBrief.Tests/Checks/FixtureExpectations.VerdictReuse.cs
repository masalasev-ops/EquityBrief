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
using EquityBrief.Core.History;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Verdicts;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Sweep;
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

    // The constructed index with a second live rule, the breakout.
    internal static TemporaryStore TwoRulesStore(double stop = BreakoutRule.StopMoves)
    {
        var store = SumsStore(SumsSessions(SumsExpected("account").GetProperty("constructed")));

        BreakoutRegistered(store, 2, "registered", null, BreakoutRule.Live.VolumeMultiple, "2026-11-03T00:00:00Z", stop);

        return store;
    }

    static void BreakoutRegistered(TemporaryStore store, int id, string happened, int? retires, double multiple, string at, double stop = BreakoutRule.StopMoves) =>
        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) "
            + $"VALUES ({id}, 'the live breakout rule', 'breakout', 'test', '{BreakoutCandidate.EvaluatorName}', '{SumsPlanned(BreakoutCandidate.ParametersOf(BreakoutRule.Live with { VolumeMultiple = multiple, StopMoves = stop }))}', 'v', '{happened}', {(retires is { } one ? one.ToString(CultureInfo.InvariantCulture) : "NULL")}, '{at}', 'constructed');");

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
                var head = new PaperAccountView("live-" + family, family, PaperAccountView.Live, family, "the live rule", Core.Loop.RuleVerdict.NotTested, null, "risks", [], null, 0, 0, null, null) { Revisions = [new RevisionView(1, Day("2026-10-01"), null, null)] };
                var page = new PaperPageView([head], [], [], new PaperNotBought([]), [], null) { Sums = sums };

                return new[] { MarkRenderer.HistoryCard(page, head), MarkRenderer.AccountCard(page, head), MarkRenderer.YearsCard(page, head), MarkRenderer.SourcesCard(page, head) };
            }),
        ];
    }

    static string[] WorkedBy(TemporaryStore store, string run) =>
        [.. Query(store, $"SELECT family || ' ' || half || ' ' || CASE WHEN worked_run = run_id THEN 'worked' ELSE 'kept' END FROM verdict_basis WHERE run_id = '{run}' AND family <> '{VerdictBasis.Prices}' ORDER BY family, half;")];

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

        // The running version's account and the trained partner's, the partner's judged last; the stopped fixed 5's is not summed.
        Assert.Equal(["picker live worked", "picker partner live worked"], pickers);

        // On the same session every account is kept, and a typical move, a beta or a high its lines read, each restated in its own
        // row, works them again and nothing else that does not read it.
        string[] kept = [.. pickers.Select(line => line.Replace(" worked", " kept", StringComparison.Ordinal))];

        async Task WorksAgainAsync(int day, string statement, string moved)
        {
            store.Execute(statement);

            var again = await SumsRunAsync(store, day);

            Assert.Equal(pickers, WorkedBy(store, again).Where(line => line.StartsWith("picker", StringComparison.Ordinal)));
            Assert.Contains("GSPC picker live: " + moved, Text(store, $"SELECT detail FROM run_log WHERE run_id = '{again}';"), StringComparison.Ordinal);
            Assert.Contains("breakout live kept", WorkedBy(store, again));
        }

        store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('DDD', '{first}', 'atr14', 1, 14);");
        store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('GSPC', '{first}', 'AAA', '{BetaReadings(1.25)}', '{LedgerReadings.Version}', 'night');");
        await SumsRunAsync(store, 2);
        Assert.Equal(kept, WorkedBy(store, await SumsRunAsync(store, 3)).Where(line => line.StartsWith("picker", StringComparison.Ordinal)));
        await WorksAgainAsync(4, "UPDATE indicator SET value = 1.5 WHERE name = 'atr14';", "typical moves");
        await WorksAgainAsync(5, $"UPDATE session_reading SET readings = '{BetaReadings(0.75)}';", "betas");
        store.Execute("DROP TRIGGER IF EXISTS bar_no_update;");
        await WorksAgainAsync(6, "UPDATE bar SET low = printf('%.2f', low - 0.05) WHERE ticker = 'CCC' AND session_date = '2020-06-15';", VerdictBasis.Months);

        store.Execute(
            "INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) "
            + $"SELECT session_date, 'GSPC', 1, ticker, 2.0, close, 2.0, 'fit', 'partner-account', '{later}T23:20:00Z' FROM bar WHERE ticker = 'CCC' AND session_date = '{later}';");

        var run = await SumsRunAsync(store, 7);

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

        var first = await SumsRunAsync(store, 0);

        store.Execute("DROP TRIGGER IF EXISTS bar_no_update;");
        store.Execute("UPDATE bar SET open = printf('%.4f', open / 2), high = printf('%.4f', high / 2), low = printf('%.4f', low / 2), close = printf('%.4f', close / 2) WHERE ticker = 'CCC';");

        var restated = await SumsRunAsync(store, 1);

        Assert.All(WorkedBy(store, restated), line => Assert.EndsWith(" kept", line, StringComparison.Ordinal));

        // The prices the kept lines were worked on are kept with them, not said again off the restated ones.
        string Prices(string run) => string.Join('\n', Query(store, $"SELECT half || through || basis || worked_run FROM verdict_basis WHERE run_id = '{run}' AND family = '{VerdictBasis.Prices}' ORDER BY half;"));

        Assert.NotEmpty(Prices(first));
        Assert.Equal(Prices(first), Prices(restated));

        store.Execute("UPDATE bar SET raw_close = printf('%.2f', raw_close + 0.01) WHERE ticker = 'CCC' AND session_date = '2020-06-15';");

        var moved = WorkedBy(store, await SumsRunAsync(store, 2));

        Assert.Contains("breakout recent worked", moved);
        Assert.Contains("pullback recent worked", moved);
    }

    // A high the provider restates with its close as it was, and a beta written again in its own row, each work the halves that
    // read them, and a run after each keeps every line on what it was then worked from.
    [Fact]
    public async Task AHighOrABetaRestatedInPlaceWorksTheHalvesThatReadIt()
    {
        using var store = TwoRulesStore();

        var first = await SumsRunAsync(store, 0);

        string Detail(string run) => Text(store, $"SELECT detail FROM run_log WHERE run_id = '{run}';");

        store.Execute("DROP TRIGGER IF EXISTS bar_no_update;");
        store.Execute("UPDATE bar SET high = printf('%.2f', high + 0.05) WHERE ticker = 'CCC' AND session_date = '2020-06-15';");

        var high = await SumsRunAsync(store, 1);

        Assert.Contains("breakout recent worked", WorkedBy(store, high));
        Assert.Contains("pullback recent worked", WorkedBy(store, high));
        Assert.Contains("breakout live kept", WorkedBy(store, high));
        Assert.Contains($"GSPC breakout recent: {VerdictBasis.Months}", Detail(high), StringComparison.Ordinal);
        Assert.Contains($"GSPC breakout revisions: {VerdictBasis.Months}", Detail(high), StringComparison.Ordinal);

        var closed = Query(store, $"SELECT listed || '|' || ticker FROM verdict_trade WHERE run_id = '{first}' AND family = 'breakout' AND half = 'recent' AND result IS NOT NULL AND taken <> 'no trade' ORDER BY ordinal LIMIT 1;").Single().Split('|');

        string Beta(string run) => Text(store, $"SELECT CAST(beta AS TEXT) FROM verdict_trade WHERE run_id = '{run}' AND family = 'breakout' AND half = 'recent' AND listed = '{closed[0]}' AND ticker = '{closed[1]}';");

        store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('GSPC', '{closed[0]}', '{closed[1]}', '{BetaReadings(1.25)}', '{LedgerReadings.Version}', 'build');");

        var stored = await SumsRunAsync(store, 2);

        Assert.Equal("1.25", Beta(stored));
        store.Execute($"UPDATE session_reading SET readings = '{BetaReadings(0.75)}';");

        var written = await SumsRunAsync(store, 3);

        Assert.Equal("0.75", Beta(written));
        Assert.Contains("GSPC breakout recent: betas", Detail(written), StringComparison.Ordinal);
        Assert.Contains("breakout recent worked", WorkedBy(store, written));
        Assert.Contains("pullback live kept", WorkedBy(store, written));
        Assert.All(WorkedBy(store, await SumsRunAsync(store, 4)), line => Assert.EndsWith(" kept", line, StringComparison.Ordinal));
    }

    // Each value a line reads, restated in its own row with the count of rows as it was, moves the lines that read it and no
    // other. A volume, a filed figure, a release's words, a stock's filed share count, a split of it, the company it is on file
    // under, a build of the long prices and a pull of the earlier years each move both halves and the books, which are all read off
    // the long history; the changes read no company's size; and a sector fund's close moves the books and the changes alone. One
    // filed or traded after the last session of a half moves nothing of it, so the half to 2018 stands over every value of 2020.
    [Fact]
    public async Task AValueRestatedInItsOwnRowMovesTheLinesThatReadItAndNoOther()
    {
        using var store = TwoRulesStore();
        var newest = SumsSessions(SumsExpected("account").GetProperty("constructed"))[^1];

        store.Execute("DROP TRIGGER IF EXISTS bar_no_update;");
        store.Execute("INSERT INTO reading_pin (model, model_file, sha256, size, modified, runtime_name, runtime_version, prompt_version, temperature, seed, answer_tokens, context, cutoff, written_at, history_completed_at, run_id) VALUES ('m', 'f', 'h', 1, '2026-10-18T00:00:00.0000000Z', 'r', 'v', 'p', 0, 1, 1, 1, '2025-01-31', '2026-10-18T00:00:00Z', '2026-10-19T00:00:00Z', 'constructed');");
        ImprovingRelease(store, "0000000801", "0000000801-20-000001", "2020-05-05T20:10:00Z", "raised");
        store.Execute("INSERT INTO filed_fact (cik, concept, period_start, period_end, dollars, filed, form, accession, run_id) VALUES ('0000000801', 'Revenues', '2020-01-01', '2020-03-31', '1000', '2020-05-05', '10-Q', 'a', 'constructed');");
        store.Execute("INSERT INTO long_fact (cik, concept, period_start, period_end, dollars, filed, form, accession, run_id) VALUES ('0000000801', 'Revenues', '2018-01-01', '2018-03-31', '900', '2018-05-05', '10-Q', 'b', 'constructed');");
        store.Execute("INSERT INTO market_bar (series, session_date, open, high, low, close, run_id) VALUES ('XLE', '2020-05-05', '40', '40', '40', '40', 'constructed');");
        store.Execute("INSERT INTO reported_quarter (ticker, fetched_at, session_date, period_end, filing_date, shares, basis_session) VALUES ('ZZZ', '2026-12-01T00:00:00Z', '2026-12-01', '2018-03-31', '2018-05-05', '1000', '2026-12-01'), ('ZZZ', '2026-12-01T00:00:00Z', '2026-12-01', '2020-03-31', '2020-05-05', '1000', '2026-12-01');");
        store.Execute("INSERT INTO long_split (ticker, ex_date, new_shares, old_shares, run_id) VALUES ('ZZZ', '2017-06-01', '2', '1', 'constructed');");
        store.Execute("INSERT INTO split_event (ticker, ex_date, new_shares, old_shares, run_id) VALUES ('ZZZ', '2020-08-31', '4', '1', 'constructed');");
        store.Execute("INSERT INTO company (ticker, fetched_at, cik) VALUES ('ZZZ', '2026-11-01T00:00:00Z', '0000000900'), ('ZZZ', '2026-12-01T00:00:00Z', '0000000901');");

        async Task<(string Late, string Early, string Book, string Changes, string Months)> SaidAsync()
        {
            await using var connection = store.Open();

            var map = await VerdictSectorMap.ReadAsync(connection, "GSPC", CancellationToken.None);
            var inputs = await VerdictInputs.ReadAsync(
                store.DatabaseFile, "GSPC", newest, VerdictSums.Account, [], [(HeavyweightRule.Name, "the live heavyweights")], new Dictionary<string, bool>(), [], [], new Dictionary<DateOnly, double>(), [], map,
                await VerdictFacts.ReadAsync(store.DatabaseFile, CancellationToken.None), _ => { }, CancellationToken.None);

            return (inputs.OfHalf("breakout", VerdictHalf.Recent, newest, "b"), inputs.OfHalf("breakout", VerdictHalf.Long, LongLedger.Through, "b"), inputs.OfHalf(HeavyweightRule.Name, VerdictHalf.Recent, newest, "b"), inputs.OfChanges([], [], newest, "b"), inputs.Months(newest));
        }

        var before = await SaidAsync();

        async Task MovesAsync(string statement, string late, string early, string book, string changes)
        {
            store.Execute(statement);

            var now = await SaidAsync();

            Assert.Equal((statement, late), (statement, VerdictBasis.Moved(before.Late, now.Late)));
            Assert.Equal((statement, early), (statement, VerdictBasis.Moved(before.Early, now.Early)));
            Assert.Equal((statement, book), (statement, VerdictBasis.Moved(before.Book, now.Book)));
            Assert.Equal((statement, changes), (statement, VerdictBasis.Moved(before.Changes, now.Changes)));
            Assert.True(VerdictPrices.Alike(before.Months, now.Months));

            before = now;
        }

        await MovesAsync("UPDATE bar SET volume = volume + 1 WHERE ticker = 'CCC' AND session_date = '2020-06-15';", "volumes", "", "volumes", "volumes");
        await MovesAsync("UPDATE filed_fact SET dollars = '1001';", "facts", "", "facts", "facts");
        await MovesAsync("UPDATE long_fact SET dollars = '901';", "facts", "facts", "facts", "facts");
        await MovesAsync("UPDATE release_reading SET outlook = 'cut';", "facts", "", "facts", "facts");
        await MovesAsync("UPDATE reported_quarter SET shares = '1001' WHERE period_end = '2020-03-31';", "sizes", "", "sizes", "");
        await MovesAsync("UPDATE reported_quarter SET shares = '1001' WHERE period_end = '2018-03-31';", "sizes", "sizes", "sizes", "");
        await MovesAsync("UPDATE long_split SET new_shares = '3';", "sizes", "sizes", "sizes", "");
        await MovesAsync("UPDATE split_event SET new_shares = '5';", "sizes", "", "sizes", "");
        await MovesAsync("UPDATE company SET cik = '0000000902' WHERE fetched_at = '2026-12-01T00:00:00Z';", "sizes", "sizes", "sizes", "");
        await MovesAsync("UPDATE company SET cik = '0000000903' WHERE fetched_at = '2026-11-01T00:00:00Z';", "", "", "", "");
        await MovesAsync("UPDATE market_bar SET close = '40.01' WHERE series = 'XLE';", "", "", "sector funds", "sector funds");
        await MovesAsync("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written) VALUES ('history-pull-20261207T000000Z', 'history-pull', '2026-12-07T00:00:00Z', '2026-12-07T01:00:00Z', 'ok', 1);", "pulls", "pulls", "pulls", "pulls");
        await MovesAsync("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written) VALUES ('long-prices-20261208T000000Z', 'long-prices', '2026-12-08T00:00:00Z', '2026-12-08T01:00:00Z', 'ok', 1);", "long history", "long history", "long history", "long history");
        await MovesAsync($"INSERT INTO filed_fact (cik, concept, period_start, period_end, dollars, filed, form, accession, run_id) VALUES ('0000000801', 'Revenues', '2020-04-01', '2020-06-30', '5', '{SumsText(newest.AddDays(1))}', '10-Q', 'c', 'constructed');", "", "", "", "");
        await MovesAsync($"INSERT INTO reported_quarter (ticker, fetched_at, session_date, period_end, filing_date, shares, basis_session) VALUES ('ZZZ', '2026-12-01T00:00:00Z', '2026-12-01', '2020-12-31', '{SumsText(newest.AddDays(1))}', '1000', '2026-12-01');", "", "", "", "");
        await MovesAsync($"INSERT INTO market_bar (series, session_date, open, high, low, close, run_id) VALUES ('XLE', '{SumsText(newest.AddDays(1))}', '40', '40', '40', '40', 'constructed');", "", "", "", "");
    }

    // Two years of 150 stocks as they traded, held once and then scaled back for two dividends paid since, each reading rounded to
    // four places three times as the store and its reader round it: every month reads the same, and any one open, high or low
    // moved by two cents does not.
    [Fact]
    public void APriceRestatedForADividendReadsAsItTradedAndOneMovedByTwoCentsDoesNot()
    {
        var random = new Random(20261222);
        DateOnly[] sessions = [.. Enumerable.Range(0, 730).Select(day => new DateOnly(2024, 1, 1).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];
        var traded = Enumerable.Range(0, 150).Select(_ =>
        {
            var price = 5m + (decimal)(random.NextDouble() * 900);

            return sessions.Select(day =>
            {
                decimal At(double least, double most) => Math.Round(price * (decimal)(least + (random.NextDouble() * (most - least))), 2);

                return new SweepBar(day, At(1.01, 1.03), At(0.97, 0.99), At(0.99, 1.01), 1_000, At(0.99, 1.01));
            }).ToArray();
        }).ToArray();

        // Each reading's own three factors, all but a stock's first within three tenths of one.
        SweepName[] Read(SweepBar[][] stocks, Random factors) =>
        [
            .. stocks.Select((bars, stock) =>
            {
                decimal[] scales = [.. Enumerable.Range(0, 3).Select(_ => 0.9m + (decimal)(factors.NextDouble() / 10))];

                SweepBar Held(SweepBar bar) => scales.Aggregate(bar with { RawClose = bar.Close }, (held, scale) => held with
                {
                    Open = Math.Round(held.Open * scale, 4),
                    High = Math.Round(held.High * scale, 4),
                    Low = Math.Round(held.Low * scale, 4),
                    Close = Math.Round(held.Close * scale, 4),
                });

                return new SweepName(FormattableString.Invariant($"S{stock:000}"), [.. bars.Select(Held)], [], []);
            }),
        ];

        var held = VerdictPrices.Months(Read(traded, new Random(1)), sessions[^1]);

        for (var reading = 2; reading < 12; reading++)
        {
            Assert.True(VerdictPrices.Alike(held, VerdictPrices.Months(Read(traded, new Random(reading)), sessions[^1])), $"Reading {reading} of the same prices read as others.");
        }

        for (var one = 0; one < 60; one++)
        {
            var (stock, day) = (random.Next(traded.Length), random.Next(sessions.Length));
            var bar = traded[stock][day];

            traded[stock][day] = (one % 3) switch
            {
                0 => bar with { Open = bar.Open + 0.02m },
                1 => bar with { High = bar.High + 0.02m },
                _ => bar with { Low = bar.Low - 0.02m },
            };

            Assert.False(VerdictPrices.Alike(held, VerdictPrices.Months(Read(traded, new Random(100 + one)), sessions[^1])), $"{(one % 3) switch { 0 => "An open", 1 => "A high", _ => "A low" }} moved two cents and read as the same.");
            traded[stock][day] = bar;
        }

        // A high up and a low down by the same amount on one day do not cancel, and a session past the one asked is not read.
        var first = traded[0][10];
        var cut = VerdictPrices.Months(Read(traded, new Random(1)), sessions[^2]);

        traded[0][10] = first with { High = first.High + 0.25m, Low = first.Low - 0.25m };
        Assert.False(VerdictPrices.Alike(held, VerdictPrices.Months(Read(traded, new Random(1)), sessions[^1])));
        traded[0][10] = first;
        traded[0][^1] = traded[0][^1] with { High = traded[0][^1].High + 5m };
        Assert.Equal(cut, VerdictPrices.Months(Read(traded, new Random(1)), sessions[^2]));
        Assert.False(VerdictPrices.Alike(held, held[..^4]));
    }

    // The pages name the one run that worked every line, whatever run the prices they stand on were read under.
    [Fact]
    public async Task ThePagesNameTheRunThatWorkedEveryLineWhateverRunItsPricesWereReadUnder()
    {
        using var store = TwoRulesStore();
        var worked = await SumsRunAsync(store, 0);
        var kept = await SumsRunAsync(store, 1);

        // The second run kept every line, so its pages name the first, and prices it read itself leave them so.
        store.Execute($"INSERT INTO verdict_basis (run_id, index_code, family, half, through, basis, worked_run) VALUES ('{kept}', 'GSPC', '{VerdictBasis.Prices}', '2020-01-02', '2020-01-02', '', '{kept}');");

        Assert.All(await SumsPagesAsync(store), page => Assert.Contains($"data-sums-run=\"{worked}\"", page, StringComparison.Ordinal));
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

    // Where the sums are worked: the run, the price rules' halves off the one long walk, the books', the live line from the rule's
    // account, the picker's lines and the changes', and the account each live line is walked by.
    static readonly MethodBase?[] WhereTheLinesAreWorked =
    [
        typeof(VerdictSums).GetMethod(nameof(VerdictSums.RunAsync)),
        typeof(VerdictSums).GetMethod(nameof(VerdictSums.RebuiltAsync)),
        .. new[] { "PriceLines", "LiveLine", "BookLinesAsync", "PickersAsync", "PickerLinesAsync", "ChangeLinesAsync" }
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

    // What a process held to half the machine's processors says it runs at.
    static string HeldToHalf => $"runs at below-normal priority on {(OperatingSystem.IsWindows() || OperatingSystem.IsLinux() ? JobLimits.Half(Environment.ProcessorCount) : Environment.ProcessorCount)} of {Environment.ProcessorCount} processors";

    static Process StartedOver(TemporaryStore store, string built, string verb)
    {
        var started = new ProcessStartInfo(Shell.Locate("dotnet")!, [built, verb]) { WorkingDirectory = store.Root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        foreach (var (name, value) in store.WorkerEnvironment())
        {
            started.Environment[name] = value;
        }

        return Process.Start(started)!;
    }

    // Every long job by its verb, each held as it starts: each of the worker's, waiting for the night, reads back from its own
    // process below-normal priority and half the machine's processors and says so first, and the site sweep's process says the
    // same as it starts.
    // see: Every long job runs below the operator's own work, at below-normal priority on at most half the machine's cores
    [Fact]
    public async Task ALongJobsOwnProcessRunsBelowNormalOnHalfTheProcessors()
    {
        using var store = new TemporaryStore().Migrated();
        using var night = NightLock.Take(store.Root, "2021-01-04")!;

        var held = HeldToHalf;

        Process Start(string built, string verb) => StartedOver(store, built, verb);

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

        // Each long job's script starts its verb through the worker, so each is held by the one call at its top.
        Assert.Equal(["judge-pick", "local-run", "loop-month", "off-peak", "site-sweep", "verdict-sums"], JobLimits.Verbs.Order(StringComparer.Ordinal));
    }

    // A build of the ledger started by hand, waiting for the night, reads back from its own process what a long job does. It says so
    // on the error stream, so its output opens on its own words, as a replay's record has to. The same run carrying the scheduler's
    // mark says nothing of it. The night, a merge's migrations and what a page asks for by itself are held by neither.
    // see: Every worker run started by hand keeps to half the cores below the operator's own work
    [Fact]
    public async Task ARunStartedByHandRunsBelowNormalOnHalfTheProcessorsAndTheSchedulersRunsAsItWasStarted()
    {
        using var store = new TemporaryStore().Migrated();

        var worker = Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll");

        using (NightLock.Take(store.Root, "2021-01-04")!)
        {
            using var byHand = StartedOver(store, worker, "ledger-build");

            try
            {
                Assert.Equal($"ledger-build: {HeldToHalf}", await byHand.StandardError.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60)));
                Assert.Equal("ledger-build: started by hand, so it waits until the night has finished", await byHand.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60)));
                Assert.Equal(HeldToHalf["runs at ".Length..], JobLimits.Said(byHand, Environment.ProcessorCount));
            }
            finally
            {
                byHand.Kill(entireProcessTree: true);
                await byHand.WaitForExitAsync();
            }
        }

        // Refused for naming no index, so each ends at once with its own words.
        string[] Said(IReadOnlyDictionary<string, string> environment) =>
            [.. Shell.Run(Shell.Locate("dotnet")!, [worker, "ledger-build", "--codes", "AAA"], store.Root, environment).StandardError.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

        const string Refused = "ledger-build: give '--codes <code,code> --index <GSPC, MID or SML>', with '--word' to write.";

        Assert.Equal([$"ledger-build: {HeldToHalf}", Refused], Said(store.WorkerEnvironment()));

        var scheduled = store.WorkerEnvironment();

        scheduled[HandRuns.StartedByKey] = HandRuns.Scheduler;
        Assert.Equal([Refused], Said(scheduled));

        string[] byHandAlone = ["ledger-build", "ledger-check", "loop-rules", "loop-long", "loop-pooled", "plan-points", "fill-odds", "rule-record", "replay-night", "replay-compare", "drain", "backup", "fill-check"];

        Assert.All(byHandAlone, verb => Assert.Equal((true, false), (JobLimits.Holds(verb, byHand: true), JobLimits.Holds(verb, byHand: false))));
        Assert.All(JobLimits.Verbs, verb => Assert.Equal((true, true), (JobLimits.Holds(verb, byHand: true), JobLimits.Holds(verb, byHand: false))));
        Assert.All(["nightly", "migrate", "quote", "analysts", "analyst-ratings", "idea-box", "writers"], verb => Assert.False(JobLimits.Holds(verb, byHand: true), verb));
    }

    // The accounts' printed check as the operator starts it: over a store holding no account it reads none, writes no row and ends
    // clean, and any other option is refused by name before the accounts are asked for.
    // see: An account naming another stock or giving another reason than its page is refused
    [Fact]
    public void TheAccountsCheckRunsByItsOwnOptionAloneAndAnyOtherIsRefused()
    {
        using var store = new TemporaryStore().Migrated();
        var worker = Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll");

        ShellResult Ran(params string[] options) => Shell.Run(Shell.Locate("dotnet")!, [worker, "trade-stories", .. options], store.Root, store.WorkerEnvironment());

        var check = Ran("--check");

        Assert.True(check.ExitCode == 0, check.StandardError);
        Assert.Contains("trade-stories --check: 0 stored account(s) read and 0 refused. Nothing was asked of the model and nothing was written.", check.StandardOutput, StringComparison.Ordinal);
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM run_log;"));

        foreach (var options in new[] { new[] { "--chek" }, ["--check", "--word"] })
        {
            var refused = Ran(options);

            Assert.Equal(2, refused.ExitCode);
            Assert.Contains("trade-stories: it takes '--check' alone, or nothing.", refused.StandardError, StringComparison.Ordinal);
        }
    }
}
