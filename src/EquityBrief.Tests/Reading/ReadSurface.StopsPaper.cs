using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Reading;

// read-surface: a stop and a trailing price selling during the day as they trade on paper and as the operator reads them. The step
// after the night enters each account's two versions once, the chosen one from the first night after a long test is stored, and
// stores each trade once ended, worked by hand over the picker's store and a book's; and the standing entry and the deciding run's
// report draw each version beside the take-profit's, with no control added.
// see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
public partial class ReadSurface
{
    internal static string[] StopsDuringTheDayRows => [.. Checks.SchemaColumns.StopStoreRows, .. StopEntryRows];

    internal static string[] StopEntryRows => [CheckReach.Key("15.27 The case for promotion", "The stops tested beside the decision")];

    const string StopTrades = "SELECT v.index_code, v.account, v.kind, t.ticker, t.side, t.sold_on, t.sale, ROUND(t.result, 6), t.in_the_day FROM stop_trade AS t JOIN stop_variant AS v ON v.id = t.variant_id ORDER BY v.id, t.ticker, t.side;";

    // A long test of a breakout whose earlier half ranks a trail 3% under the highest price best, sold at during the day.
    static void StopTest(TemporaryStore store, string index, string run = "sums-stops")
    {
        store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('{run}', 'verdict-sums', '2026-10-05T20:00:00Z', '2026-10-05T21:00:00Z', 'ok', 4, 0, 0, '0', '');");
        store.Execute(
            "INSERT INTO stop_day (run_id, index_code, family, half, setting, trail, begins, sells, takes, counted, edge, in_the_day, held_both, read_as_calm, left_out, unread, calm_sessions, no_beta) VALUES "
            + string.Join(", ", new[]
            {
                ("long", 0, "today's", "the buy", "today", "close", 1200, 0.12, 0, 0),
                ("long", 19, "today's", "the buy", "day", "close", 1200, 0.09, 900, 11),
                ("long", 21, "3%", "the buy", "day", "close", 1190, 0.18, 1100, 12),
                ("recent", 0, "today's", "the buy", "today", "close", 300, 0.05, 0, 0),
                ("recent", 19, "today's", "the buy", "day", "close", 300, 0.04, 200, 2),
                ("recent", 21, "3%", "the buy", "day", "close", 298, -0.02, 270, 3),
            }.Select(row => FormattableString.Invariant($"('{run}', '{index}', 'breakout', '{row.Item1}', {row.Item2}, '{row.Item3.Replace("'", "''", StringComparison.Ordinal)}', '{row.Item4}', '{row.Item5}', '{row.Item6}', {row.Item7}, {row.Item8}, {row.Item9}, {row.Item10}, 0, 37, 0, 0, 0)"))) + ";");
    }

    // BBB, bought at 100 on 20 Nov with its stop at 98, trades up to 102 that day and down to 97.50 on the 23rd, closing at 100:
    // selling at its stop during the day it loses the 2 it risked; following 3% under 102 it sells at 98.94, 1.06 of the 2; its
    // account sells it on its time at 100. AAA stands over both through its sale, so each version sells it where its account does.
    [Fact]
    public async Task ThePickersTwoVersionsSellAtTheStopAndAtTheChosenTrailBesideTheirAccount()
    {
        using var store = PickerIndexStore();

        store.Execute("UPDATE bar SET high = '102' WHERE ticker = 'BBB' AND session_date = '2026-11-20';");
        store.Execute("UPDATE bar SET low = '97.5' WHERE ticker = 'BBB' AND session_date = '2026-11-23';");

        await TakeProfitNight(store, new DateOnly(2026, 11, 18));

        // Before a long test is stored no setting is chosen, so the stop's version is entered alone and the row says so.
        Assert.Equal(
            ["GSPC|picker|stop|today's|the buy|day|close|2026-11-18", "MID|picker|stop|today's|the buy|day|close|2026-11-18", "SML|picker|stop|today's|the buy|day|close|2026-11-18"],
            TakeProfitRows(store, "SELECT index_code, account, kind, trail, begins, sells, takes, starts FROM stop_variant ORDER BY index_code;"));
        Assert.Contains("no setting chosen yet for 3 account(s)", Assert.Single(TakeProfitRows(store, $"SELECT detail FROM run_log WHERE stage = '{TakeProfitPaper.Stage}';")), StringComparison.Ordinal);

        StopTest(store, "GSPC");

        await TakeProfitNight(store, new DateOnly(2026, 11, 19));

        Assert.Equal(["GSPC|picker|chosen|3%|the buy|day|close|2026-11-19"], TakeProfitRows(store, "SELECT index_code, account, kind, trail, begins, sells, takes, starts FROM stop_variant WHERE kind = 'chosen';"));

        await TakeProfitNight(store, new DateOnly(2026, 11, 27));

        string[] stored =
        [
            "GSPC|picker|stop|AAA|account|2026-11-24|107|3|0", "GSPC|picker|stop|AAA|version|2026-11-24|107|3|0",
            "GSPC|picker|stop|BBB|account|2026-11-27|100|0|0", "GSPC|picker|stop|BBB|version|2026-11-23|98|-1|1",
            "SML|picker|stop|ZZZ|account|2026-11-27|100|0|0", "SML|picker|stop|ZZZ|version|2026-11-27|100|0|0",
            "GSPC|picker|chosen|AAA|account|2026-11-24|107|3|0", "GSPC|picker|chosen|AAA|version|2026-11-24|107|3|0",
            "GSPC|picker|chosen|BBB|account|2026-11-27|100|0|0", "GSPC|picker|chosen|BBB|version|2026-11-23|98.94|-0.53|1",
        ];

        Assert.Equal(stored, TakeProfitRows(store, StopTrades));

        // Another night enters no version again and stores no ended trade twice, and the take-profit's own variant stands as it did.
        await TakeProfitNight(store, new DateOnly(2026, 11, 27), daysLater: 1);

        Assert.Equal(stored, TakeProfitRows(store, StopTrades));
        Assert.Equal(["4|3|6"], TakeProfitRows(store, "SELECT (SELECT COUNT(*) FROM stop_variant), (SELECT COUNT(*) FROM take_profit_variant), (SELECT COUNT(*) FROM take_profit_trade);"));
        Assert.Equal(["ok"], TakeProfitRows(store, $"SELECT DISTINCT outcome FROM run_log WHERE stage = '{TakeProfitPaper.Stage}';"));
        Assert.Empty(TakeProfitRows(store, "SELECT * FROM candidate_register;"));

        foreach (var table in new[] { "stop_day", "stop_variant", "stop_trade" })
        {
            Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute($"UPDATE {table} SET run_id = 'moved';"));
            Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute($"DELETE FROM {table};"));
        }

        var accounts = await new PaperReads(store.DatabaseFile).StopAccountsAsync();
        var picker = accounts.Single(account => account.Index == "GSPC" && account.IsPicker);

        Assert.Equal("+$1.00 over 2 ended, against +$1.50 over 2 ended as it sells today, since 18 Nov 2026.", StopsSaid.Paper(picker, StopVariants.Stop, new DateOnly(2026, 11, 27)));
    }

    // A version counts the trades listed from its own first night: the one at the chosen setting, entered on 20 Nov, holds neither
    // of the picks of 19 Nov the stop's version, entered on the 18th, holds both of.
    [Fact]
    public async Task AVersionEnteredLaterHoldsNoTradeListedBeforeItsFirstNight()
    {
        using var store = PickerIndexStore();

        await TakeProfitNight(store, new DateOnly(2026, 11, 18));

        StopTest(store, "GSPC");

        await TakeProfitNight(store, new DateOnly(2026, 11, 20));
        await TakeProfitNight(store, new DateOnly(2026, 11, 27));

        Assert.Equal(["chosen|2026-11-20"], TakeProfitRows(store, "SELECT kind, starts FROM stop_variant WHERE index_code = 'GSPC' AND kind = 'chosen';"));
        Assert.Equal(
            ["stop|AAA", "stop|BBB"],
            TakeProfitRows(store, "SELECT DISTINCT v.kind, t.ticker FROM stop_trade AS t JOIN stop_variant AS v ON v.id = t.variant_id WHERE v.index_code = 'GSPC' ORDER BY v.kind, t.ticker;"));
    }

    // Every account is entered once in versions of its own, and nothing else of the store moves: the register, the orders and every
    // account stand as they did.
    [Fact]
    public async Task EachAccountsVersionsAreEnteredOnceAndNothingElseOfTheStoreMoves()
    {
        using var store = StatesStore();
        var night = DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture);

        StopTest(store, "MID");

        string Others() =>
            string.Join("\n", TakeProfitRows(store, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('take_profit_variant', 'take_profit_trade', 'stop_variant', 'stop_trade', 'run_log') ORDER BY name;")
                .Select(table => table + "|" + string.Join("|", TakeProfitRows(store, $"SELECT * FROM {table};"))));

        var before = Others();

        await TakeProfitNight(store, night);
        await TakeProfitNight(store, night, daysLater: 1);

        var accounts = TakeProfitRows(store, "SELECT index_code, account FROM take_profit_variant ORDER BY id;");

        Assert.Equal(accounts, TakeProfitRows(store, "SELECT index_code, account FROM stop_variant WHERE kind = 'stop' ORDER BY id;"));
        Assert.Equal(accounts.Where(account => account.StartsWith("MID", StringComparison.Ordinal)), TakeProfitRows(store, "SELECT index_code, account FROM stop_variant WHERE kind = 'chosen' ORDER BY id;"));
        Assert.Equal(before, Others());
    }

    // M2, a book's holding bought on 2 Oct at 50 under a stop of 49.50, trades down to 49 that day and closes at 50: at its stop
    // during the day it sells at 49.50, a hundredth of its buy lost, where its book, whose close never fell under it, holds on.
    [Fact]
    public async Task ABooksVersionSellsAtTheStopItsBookStoredDuringTheDay()
    {
        using var store = await FrozenQualityStore();

        store.Execute("UPDATE quality_holding SET stop = CASE ticker WHEN 'M2' THEN '49.5' ELSE '40' END, take_profit = '60';");

        await TakeProfitNight(store, new DateOnly(2026, 10, 1));
        await TakeProfitNight(store, DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture));

        Assert.Equal(["MID|quality|stop|M2|version|2026-10-02|49.5|-0.01|1"], TakeProfitRows(store, StopTrades));
    }

    // The standing entry draws each version beneath the take-profit's table with its long test and its paper record, the AI stock
    // picker's beside them, and adds no control; the report of the run that decides it states the same.
    [Fact]
    public async Task TheEntryAndTheDecidingRunsReportDrawEachVersionWithItsLongTestAndItsPaperRecord()
    {
        using var store = await TakeProfitStore();

        StopTest(store, "MID");

        await TakeProfitNight(store, DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture), daysLater: 1);

        using var host = new Host(store.Root, TheDecidingDay(5));
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/case?universe=400"));
        var entry = Blocks(page, "<table class=\"lm-table tp-stops\" data-index=\"S&P 400\">.*?</table>").Single();
        var stop = Blocks(entry, "<tr data-family=\"breakout\" data-version=\"stop\".*?</tr>").Single();
        var chosen = Blocks(entry, "<tr data-family=\"breakout\" data-version=\"chosen\".*?</tr>").Single();

        // What the tables are is said once however many indices stand under it, each table under its own index's name.
        Assert.Single(Regex.Matches(page, Regex.Escape(StopsSaid.Title)));
        Assert.Single(Regex.Matches(page, Regex.Escape(SinglePageApp.StopsLede)));
        Assert.Contains("<h4 class=\"lm-h\">S&P 400</h4><div class=\"tbl-wrap\"><table class=\"lm-table tp-stops\" data-index=\"S&P 400\">", page, StringComparison.Ordinal);
        Assert.Equal(Blocks(page, "<table class=\"lm-table tp-stops\" data-index=\"[^\"]*\">").Distinct().Count(), Regex.Matches(page, "<h4 class=\"lm-h\">S&P \\d{3}</h4><div class=\"tbl-wrap\"><table class=\"lm-table tp-stops\"").Count);

        Assert.Contains("Sells at its stop during the day.", stop, StringComparison.Ordinal);
        Assert.Contains("2005 to 2018, against the index's other stocks: $0.09 more per $1 risked, and $0.12 more as it sells today, over 1,200 picks. From 2019, against the index's other stocks: $0.04 more per $1 risked, and $0.05 more as it sells today, over 300 picks.", stop, StringComparison.Ordinal);
        Assert.Contains("2005 to 2018: 900 sold during a day, 11 met the stop and the take-profit on one day and count as stopped; 37 left out, since the accounts would refuse them.", stop, StringComparison.Ordinal);
        Assert.Contains("Adds a stop that follows the highest price 3% behind, from the buy, and sells during the day. Chosen by its own years 2005 to 2018.", chosen, StringComparison.Ordinal);
        Assert.Contains("From 2019, against the index's other stocks: $0.02 less per $1 risked, and $0.05 more as it sells today, over 298 picks.", chosen, StringComparison.Ordinal);
        Assert.All(new[] { stop, chosen }, row => Assert.Contains("Trading since 5 Oct 2026; no trade has ended yet.", row, StringComparison.Ordinal));

        var picker = Blocks(entry, "<tr data-family=\"picker\" data-version=\"chosen\".*?</tr>").Single();

        Assert.Contains("Adds a stop that follows the highest price 3% behind, from the buy, and sells during the day. Chosen by its index's rules together over 2005 to 2018.", picker, StringComparison.Ordinal);
        Assert.Contains("Since its first night: not tested yet.", picker, StringComparison.Ordinal);

        // Each figure of the long test names the stored row it was read off, and the row read again holds it.
        var drawn = Web.Marks.StoredFigures.Read(WebUtility.HtmlEncode(entry).Replace("&lt;", "<", StringComparison.Ordinal).Replace("&gt;", ">", StringComparison.Ordinal).Replace("&quot;", "\"", StringComparison.Ordinal)).Where(one => one.Row.StartsWith("stop_day|MID|breakout", StringComparison.Ordinal)).ToArray();

        Assert.Equal(["0.04", "0.05", "0.09", "0.12", "0.18", "-0.02"], drawn.Select(one => one.Held).Distinct().OrderByDescending(held => held[0]).ThenBy(held => held, StringComparer.Ordinal));
        Assert.Contains(drawn, one => one is { Row: "stop_day|MID|breakout|recent|21", Column: "edge", Held: "-0.02" });

        // One control for the take-profit's decision and none for a stop.
        Assert.Single(Blocks(page, "<div class=\"loop-decision\" data-loop-key=\"take-profit\""));
        Assert.DoesNotContain("<form", Blocks(page, "<div class=\"tp-stops-of\".*?</table>").First(), StringComparison.Ordinal);

        await new MonthlyRun(TheDecidingDay(6), store.DatabaseFile, store.Root, TextWriter.Null, []).ReportAsync("2027-02");

        var report = await File.ReadAllTextAsync(Path.Combine(store.Root, MonthlyRun.Folder, "2027-02", MonthlyRun.ReportFile));

        Assert.Contains(StopsSaid.Title, report, StringComparison.Ordinal);
        Assert.True(report.IndexOf(TakeProfitDue.Title, StringComparison.Ordinal) < report.IndexOf(StopsSaid.Title, StringComparison.Ordinal));
        Assert.Contains("From 2019, against the index's other stocks: $0.02 less per $1 risked, and $0.05 more as it sells today, over 298 picks.", report, StringComparison.Ordinal);
    }
}
