using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Reading;

// read-surface: selling at the take-profit during the day as it trades on paper and as the operator reads and decides it. The
// step after the night enters one variant an account and stores each trade once it has ended, its own and its account's, worked
// by hand over the picker's store; the standing entry, the Improvement loop and the deciding run's report draw the two ways of
// selling beside each other; and the entry's one press is refused until the monthly run that decides it.
// see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
// see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
public partial class ReadSurface
{
    // The rows the stage adds: the paper step's, its stores' and the decision's entry.
    internal static string[] TakeProfitDayRows => [.. Checks.ComponentAccess.TakeProfitPaperRows, .. Checks.SchemaColumns.TakeProfitStoreRows, .. TakeProfitEntryRows];

    internal static string[] TakeProfitEntryRows => [CheckReach.Key("15.27 The case for promotion", "The decision on selling at the take-profit during the day")];

    static FixedClock TakeProfitClock(DateOnly day) => FixedClock.At(new DateTimeOffset(day.ToDateTime(new TimeOnly(23, 30)), TimeSpan.Zero), SessionZones.UnitedStates);

    static Task<int> TakeProfitNight(TemporaryStore store, DateOnly night, int daysLater = 0) =>
        new TakeProfitPaper(TakeProfitClock(night.AddDays(daysLater)), store.DatabaseFile, store.Root).RunAsync(night, TextWriter.Null);

    static IReadOnlyList<string> TakeProfitRows(TemporaryStore store, string sql)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        using var reader = command.ExecuteReader();
        var rows = new List<string>();

        while (reader.Read())
        {
            rows.Add(string.Join("|", Enumerable.Range(0, reader.FieldCount).Select(at => Convert.ToString(reader.GetValue(at), CultureInfo.InvariantCulture))));
        }

        return rows;
    }

    // AAA, picked on 19 Nov, bought at 101 on the 20th with its stop at 99 and its take-profit at 105: its third session, the
    // 23rd, opens at 104, reaches 106 and closes there. During the day it sells at 105 that session, 2 for 1 risked; its account
    // sells at the next open, 107 on the 24th, 3 for 1. BBB stands at 100 throughout and both sell it on its time at 100.
    [Fact]
    public async Task ThePickersVariantSellsAtTheTakeProfitDuringTheDayBesideItsAccountAndStoresEachTradeOnce()
    {
        using var store = PickerIndexStore();

        await TakeProfitNight(store, new DateOnly(2026, 11, 18));

        Assert.Equal(["GSPC|picker|2026-11-18", "MID|picker|2026-11-18", "SML|picker|2026-11-18"], TakeProfitRows(store, "SELECT index_code, account, starts FROM take_profit_variant ORDER BY index_code;"));
        Assert.Empty(TakeProfitRows(store, "SELECT * FROM take_profit_trade;"));

        await TakeProfitNight(store, new DateOnly(2026, 11, 23));

        string[] first = ["GSPC|AAA|2026-11-19|day|2026-11-20|101|2026-11-23|2026-11-23|105|2|1|0"];

        Assert.Equal(first, TakeProfitRows(store, "SELECT v.index_code, t.ticker, listed, side, bought, buy, ended_on, sold_on, sale, result, in_the_day, held_both FROM take_profit_trade AS t JOIN take_profit_variant AS v ON v.id = t.variant_id;"));

        await TakeProfitNight(store, new DateOnly(2026, 11, 27));

        Assert.Equal(
            ["GSPC|AAA|close|107|3|0", "GSPC|AAA|day|105|2|1", "GSPC|BBB|close|100|0|0", "GSPC|BBB|day|100|0|0", "SML|ZZZ|close|100|0|0", "SML|ZZZ|day|100|0|0"],
            TakeProfitRows(store, "SELECT v.index_code, t.ticker, side, sale, result, in_the_day FROM take_profit_trade AS t JOIN take_profit_variant AS v ON v.id = t.variant_id ORDER BY v.index_code, t.ticker, side;"));

        // Another night enters no account again and stores no ended trade twice.
        await TakeProfitNight(store, new DateOnly(2026, 11, 27), daysLater: 1);

        Assert.Equal(["3|6"], TakeProfitRows(store, "SELECT (SELECT COUNT(*) FROM take_profit_variant), (SELECT COUNT(*) FROM take_profit_trade);"));
        Assert.Equal(["ok"], TakeProfitRows(store, $"SELECT DISTINCT outcome FROM run_log WHERE stage = '{TakeProfitPaper.Stage}';"));

        foreach (var table in new[] { "take_profit_variant", "take_profit_trade" })
        {
            Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute($"UPDATE {table} SET run_id = 'moved';"));
            Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute($"DELETE FROM {table};"));
        }

        var picker = (await new PaperReads(store.DatabaseFile).TakeProfitAccountsAsync()).Single(account => account.Index == "GSPC");

        Assert.Equal(
            "+$1.00 over 2 ended selling during the day, against +$1.50 over 2 ended after a close, since 18 Nov 2026.",
            TakeProfitSaid.Paper(picker, new DateOnly(2026, 11, 27)));
    }

    // The register, the picks and every account of the store stand as they did before the step ran: it writes its own four tables
    // and its run's row alone.
    [Fact]
    public async Task EachLiveRuleIsEnteredOnceInASlotOfItsOwnAndNothingElseOfTheStoreMoves()
    {
        using var store = StatesStore();
        var night = DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture);

        string Others()
        {
            var tables = TakeProfitRows(store, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('take_profit_variant', 'take_profit_trade', 'stop_variant', 'stop_trade', 'run_log') ORDER BY name;");

            return string.Join("\n", tables.Select(table => table + "|" + string.Join("|", TakeProfitRows(store, $"SELECT * FROM {table};"))));
        }

        var before = Others();

        await TakeProfitNight(store, night);

        var entered = TakeProfitRows(store, "SELECT index_code, account FROM take_profit_variant ORDER BY id;");
        var worked = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile), "MID", "S&P 400", false, night, AccountSettings.Example);
        var live = worked.Views.Where(view => view is { Standing: PaperAccountView.Live, Walk: not null }).Select(view => "MID|" + view.Family).ToArray();

        Assert.NotEmpty(live);
        Assert.Equal([.. live, "MID|picker"], entered.Where(row => row.StartsWith("MID", StringComparison.Ordinal)));
        Assert.Equal(entered.Count, entered.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(before, Others());
    }

    // A book's holding is walked to the stop and the take-profit its book stored at its fill, which no page's read of the account
    // carries: M2, bought on 2 Oct at 50 with its take-profit at 50.80, whose day reaches 51, makes 0.80 of 50; M1 aims at 60 and
    // is held.
    [Fact]
    public async Task ABooksHoldingIsWalkedToTheStopAndTheTakeProfitItsBookStored()
    {
        using var store = await FrozenQualityStore();

        store.Execute("UPDATE quality_holding SET stop = '40', take_profit = CASE ticker WHEN 'M2' THEN '50.8' ELSE '60' END;");

        await TakeProfitNight(store, new DateOnly(2026, 10, 1));
        await TakeProfitNight(store, DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture));

        Assert.Equal(
            [$"MID|quality|M2|day|50.8|0.016|1|{PlanPoints.Reached}"],
            TakeProfitRows(store, "SELECT v.index_code, v.account, t.ticker, side, sale, ROUND(result, 9), in_the_day, ended_by FROM take_profit_trade AS t JOIN take_profit_variant AS v ON v.id = t.variant_id;"));

        // With its stop at 49.50 instead, which the same day's low of 49 is under, the day counts as the stop, so it sells at that
        // day's close of 50, the price it was bought at, where an account that is no book waits for the next open.
        // see: A book's paper variant selling during the day ends at the close its book sells at and never at the next open
        using var stopped = await FrozenQualityStore();

        stopped.Execute("UPDATE quality_holding SET stop = '49.5', take_profit = CASE ticker WHEN 'M2' THEN '50.8' ELSE '60' END;");

        await TakeProfitNight(stopped, new DateOnly(2026, 10, 1));
        await TakeProfitNight(stopped, DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture));

        Assert.Equal(
            [$"MID|quality|M2|day|2026-10-02|50|0|0|{PlanPoints.Stopped}"],
            TakeProfitRows(stopped, "SELECT v.index_code, v.account, t.ticker, side, ended_on, sale, ROUND(result, 9), in_the_day, ended_by FROM take_profit_trade AS t JOIN take_profit_variant AS v ON v.id = t.variant_id;"));

        // Entered on the night after both were chosen, the variant counts neither.
        using var later = await FrozenQualityStore();

        later.Execute("UPDATE quality_holding SET stop = '40', take_profit = '50.8';");

        await TakeProfitNight(later, DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture));

        Assert.Contains("MID|quality", TakeProfitRows(later, "SELECT index_code, account FROM take_profit_variant;"));
        Assert.Empty(TakeProfitRows(later, "SELECT * FROM take_profit_trade;"));
        Assert.DoesNotContain("not walked", Assert.Single(TakeProfitRows(later, $"SELECT detail FROM run_log WHERE stage = '{TakeProfitPaper.Stage}';")), StringComparison.Ordinal);
    }

    // A listing bought under its order: the plan buys at 100 at the next open with its stop two typical days of 2.50 under and
    // takes profit at twice the risk, 110; its second session reaches 110 and closes at 104. Sold at 110 for 10 on the 5 the rule
    // set at risk, 2 for 1, where its account still holds it. A book's holding bought at 50 with half sold at 56 during the day
    // and the rest ended by its book at 54 makes (28 + 27 - 50) / 50.
    [Fact]
    public void AnOrderAndAHoldingAreEachWalkedFromWhatTheirAccountBought()
    {
        DateOnly[] days = [.. Enumerable.Range(0, 5).Select(day => new DateOnly(2026, 12, 14).AddDays(day))];

        Core.Sweep.SweepBar Bar(int at, decimal open, decimal high, decimal low, decimal close) => new(days[at], high, low, close, 1000, open, close);

        var order = new PlanOrder("the next open", PlanPoints.NextOpen, null, 0, PlanPoints.TypicalStop(2), 95, null, 2.5, null, [], null, null, 10) { TakeProfit = 2 };
        var sold = TakeProfitPaper.OfOrder(order, 100, 95, days[0], [Bar(0, 100, 101, 99, 100), Bar(1, 100, 102, 99, 101), Bar(2, 101, 110, 100, 104), Bar(3, 104, 105, 103, 104)]);

        Assert.NotNull(sold);
        Assert.Equal((days[2], days[2], 110m, true, false), (sold.On, sold.SoldOn, sold.Sale, sold.InTheDay, sold.HeldBoth));
        Assert.Equal(2.0, sold.Result, 9);

        var trade = new PaperTrade("M", days[0], 50m, 46m, days[2], 54m, null, 1, Planned: 50m, Target: 56m);
        var held = TakeProfitPaper.OfHolding(trade, half: true, 50m, [Bar(0, 50, 51, 49, 50), Bar(1, 51, 56, 50, 52), Bar(2, 53, 55, 52, 54), Bar(3, 54, 55, 53, 54)]);

        Assert.NotNull(held);
        Assert.Equal((0.1, true, DuringTheDay.OwnEnd), (Math.Round(held.Result, 9), held.InTheDay, held.End));
    }

    // A book sells at the close past its stop and never at the next open. By hand: bought at 50 with its stop at 46, a close of 45
    // sells it there, 5 of 50 lost, where the next session opens at 48; with half sold at 56 its stop stands at 50, so a close of
    // 49 sells the rest there for (28 + 24.5 - 50) / 50, where the next session opens at 53; a rest whose stop a book leaves at 48
    // is still held at that close.
    // see: A book holding's stop and take-profit sell at the close past them, and its order line says so
    [Fact]
    public void ABooksVariantSellsAtTheClosePastItsStopAndNeverAtTheNextOpen()
    {
        DateOnly[] days = [.. Enumerable.Range(0, 4).Select(day => new DateOnly(2026, 12, 14).AddDays(day))];

        Core.Sweep.SweepBar Bar(int at, decimal open, decimal high, decimal low, decimal close) => new(days[at], high, low, close, 1000, open, close);

        var trade = new PaperTrade("M", days[0], 50m, 46m, null, null, null, 1, Planned: 50m, Target: 56m);
        var stopped = TakeProfitPaper.OfHolding(trade, half: true, 50m, [Bar(0, 50, 51, 49, 50), Bar(1, 49, 50, 44, 45), Bar(2, 48, 49, 47, 48)]);

        Assert.NotNull(stopped);
        Assert.Equal((days[1], days[1], 45m, -0.1), (stopped.On, stopped.SoldOn, stopped.Sale, Math.Round(stopped.Result, 9)));

        Core.Sweep.SweepBar[] halved = [Bar(0, 50, 51, 49, 50), Bar(1, 51, 56, 50, 52), Bar(2, 52, 52, 48, 49), Bar(3, 53, 54, 52, 53)];
        var rest = TakeProfitPaper.OfHolding(trade, half: true, 50m, halved);

        Assert.NotNull(rest);
        Assert.Equal((days[2], days[2], 0.05), (rest.On, rest.SoldOn, Math.Round(rest.Result, 9)));
        Assert.Null(TakeProfitPaper.OfHolding(trade, half: true, 48m, halved));
    }

    // The S&P 400's breakout over StatesStore with its variant entered on the night of 5 Oct, and the sums run that walked its long
    // test: over the years to 2018 the rule's own multiple of 1.5 makes 0.12 a pick after a close and 0.10 during the day, and 2
    // tests better at 0.16; from 2019 its own tests best.
    static async Task<TemporaryStore> TakeProfitStore()
    {
        var store = StatesStore();

        await TakeProfitNight(store, DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture));

        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('sums-1', 'verdict-sums', '2026-10-05T20:00:00Z', '2026-10-05T21:00:00Z', 'ok', 4, 0, 0, '0', '');");
        store.Execute(
            "INSERT INTO take_profit_day (run_id, index_code, family, half, level, multiple, counted, close_edge, day_edge, in_the_day, held_both, left_out, unread) VALUES "
            + "('sums-1', 'MID', 'breakout', 'long', 0, 1.5, 1200, 0.12, 0.10, 640, 11, 37, 0), ('sums-1', 'MID', 'breakout', 'long', 1, 2, 1180, NULL, 0.16, 520, 12, 37, 0), "
            + "('sums-1', 'MID', 'breakout', 'recent', 0, 1.5, 300, 0.05, 0.07, 150, 2, 4, 3), ('sums-1', 'MID', 'breakout', 'recent', 1, 2, 290, NULL, 0.01, 120, 2, 4, 3);");

        return store;
    }

    static FixedClock TheDecidingDay(int day) => FixedClock.At(new DateTimeOffset(2027, 2, day, 23, 30, 0, TimeSpan.Zero), SessionZones.UnitedStates);

    // The standing entry over the constructed store: the two ways beside each other, the level that tests best, the picker's own
    // row, and the same sentences on the Improvement loop's page beside today's rule.
    [Fact]
    public async Task TheEntryAndTheLoopDrawBothWaysOfSellingBesideEachOtherAndNameTheLevelThatTestsBest()
    {
        using var store = await TakeProfitStore();

        Checks.FixtureExpectations.LoopRun(store, "loop-test-MID-20261003T120000Z", "MID", "2026-10");

        using var host = new Host(store.Root, TheDecidingDay(5));
        using var client = host.CreateClient();
        var entry = Blocks(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/case?universe=400")), "<table class=\"lm-table tp-due\" data-index=\"S&P 400\">.*?</table>").Single();
        var breakout = Blocks(entry, "<tr data-family=\"breakout\".*?</tr>").Single();

        Assert.Contains("data-during=\"tested\"", breakout, StringComparison.Ordinal);
        Assert.Contains("data-during=\"trading\"", breakout, StringComparison.Ordinal);
        Assert.Contains("2005 to 2018, against the index's other stocks: $0.10 more per $1 risked selling during the day, and $0.12 more after a close, over 1,200 picks. Over 2005 to 2018 a take-profit at 2 times the risk tests better during the day, $0.16 more per $1 risked, where the rule's own stands at 1.5. From 2019, against the index's other stocks: $0.07 more per $1 risked selling during the day, and $0.05 more after a close, over 300 picks.", breakout, StringComparison.Ordinal);
        Assert.Contains("<td data-h=\"Long test, selling after a close\" data-past-run=\"sums-1\" data-past-of=\"MID|breakout\">2005 to 2018: $0.12 more per $1 risked than the index's other stocks bought the same way, over 1,200 picks. From 2019: $0.05 more per $1 risked than the index's other stocks bought the same way, over 300 picks.</td>", breakout, StringComparison.Ordinal);
        Assert.DoesNotContain("From 2019 a take-profit", breakout, StringComparison.Ordinal);
        Assert.Contains("2005 to 2018: 640 sold during a day, 11 met the stop and the take-profit on one day and count as stopped; 37 left out, since the accounts would refuse them.", breakout, StringComparison.Ordinal);
        Assert.Contains("; 3 not walked again, in neither figure.", breakout, StringComparison.Ordinal);
        Assert.Contains("Trading since 5 Oct 2026; no trade has ended yet.", breakout, StringComparison.Ordinal);

        var picker = Blocks(entry, "<tr data-family=\"picker\".*?</tr>").Single();

        Assert.Equal(2, Blocks(picker, TakeProfitDue.NoLongTest).Count);
        Assert.Contains("Trading since 5 Oct 2026; no trade has ended yet.", picker, StringComparison.Ordinal);

        var loop = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400&strategy=breakout"));
        var rule = Blocks(loop, "<div class=\"cu-today\" data-take-profit=\"breakout\">.*?</div>").Single();

        Assert.Contains($"<h4>{TakeProfitVariants.Label}</h4>", rule, StringComparison.Ordinal);
        Assert.Contains("$0.10 more per $1 risked selling during the day, and $0.12 more after a close", rule, StringComparison.Ordinal);
        Assert.Single(Blocks(rule, TakeProfitVariants.Label));
        Assert.All(new[] { rule, breakout }, drawn => Assert.Single(Blocks(drawn, "<small class=\"tp-counts\">2005 to 2018: 640 sold during a day")));
        Assert.Contains(TakeProfitDue.Title, loop, StringComparison.Ordinal);
    }

    // The one press: refused, its buttons off and nothing written, on the day before the run that decides it; counted from the
    // run's own day, the newest press standing; and once given, Home's line is gone and the loop's strip says the word.
    [Fact]
    public async Task ThePressIsRefusedBeforeTheRunThatDecidesItAndStoresTheOperatorsWordFromIt()
    {
        using var store = await TakeProfitStore();

        static string ControlOf(string page) => Blocks(page, "<div class=\"loop-decision\" data-loop-key=\"take-profit\".*?<p class=\"loop-said\"").Single();

        using (var host = new Host(store.Root, TheDecidingDay(5)))
        using (var client = host.CreateClient())
        {
            var control = ControlOf(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/case?universe=400")));

            Assert.Contains("data-take-profit-control=\"refused\"", control, StringComparison.Ordinal);
            Assert.Equal(2, Blocks(control, "<button type=\"submit\"[^>]* disabled>").Count);
            Assert.Contains("Refused until the monthly run of 6 Feb 2027.", control, StringComparison.Ordinal);
            Assert.Contains(TakeProfitDue.HomeLine, WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home?universe=400")), StringComparison.Ordinal);
            Assert.Contains(TakeProfitDue.Refused, (await CardPress(client, SinglePageApp.TakeProfitPostRoute, [("press", "day")])).Said, StringComparison.Ordinal);
            Assert.Empty(TakeProfitRows(store, "SELECT * FROM take_profit_decision;"));
        }

        using (var host = new Host(store.Root, TheDecidingDay(6)))
        using (var client = host.CreateClient())
        {
            var control = ControlOf(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/case?universe=400")));

            Assert.Contains("data-take-profit-control=\"open\"", control, StringComparison.Ordinal);
            Assert.DoesNotContain(" disabled>", control, StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.Forbidden, (await CardPress(client, SinglePageApp.TakeProfitPostRoute, [("press", "day")], fromThePage: false)).Status);
            Assert.Contains("named neither way", (await CardPress(client, SinglePageApp.TakeProfitPostRoute, [("press", "both")])).Said, StringComparison.Ordinal);
            Assert.Empty(TakeProfitRows(store, "SELECT * FROM take_profit_decision;"));

            Assert.Contains(TakeProfitDue.KeptAsItIs, (await CardPress(client, SinglePageApp.TakeProfitPostRoute, [("press", "close")])).Said, StringComparison.Ordinal);
            Assert.Contains(TakeProfitDue.Chosen, (await CardPress(client, SinglePageApp.TakeProfitPostRoute, [("press", "day")])).Said, StringComparison.Ordinal);
            Assert.Equal(["close|2027-02-06T23:30:00Z", "day|2027-02-06T23:30:00Z"], TakeProfitRows(store, "SELECT press, pressed_at FROM take_profit_decision ORDER BY id;"));

            var decided = ControlOf(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop/case?universe=400")));

            Assert.Contains($"data-take-profit-word=\"day\"><b>Pressed on 6 Feb 2027.</b> {TakeProfitDue.Chosen}", decided, StringComparison.Ordinal);
            Assert.DoesNotContain(TakeProfitDue.HomeLine, WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home?universe=400")), StringComparison.Ordinal);
            Assert.Contains("You chose that every account sells at the take-profit during the day.", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400")), StringComparison.Ordinal);
        }
    }

    // The report of the monthly run that decides it opens with the entry, and no other month's names it.
    [Fact]
    public async Task TheReportOfTheRunThatDecidesItOpensWithTheEntry()
    {
        using var store = await TakeProfitStore();

        async Task<string[]> ReportAsync(string month)
        {
            await new MonthlyRun(TheDecidingDay(6), store.DatabaseFile, store.Root, TextWriter.Null, []).ReportAsync(month);

            return await File.ReadAllLinesAsync(Path.Combine(store.Root, MonthlyRun.Folder, month, MonthlyRun.ReportFile));
        }

        var report = await ReportAsync("2027-02");
        var opens = Array.IndexOf(report, TakeProfitDue.Title + ".");
        var breakout = Array.IndexOf(report, "  S&P 400, New high:");

        Assert.InRange(opens, 0, 2);
        Assert.True(breakout > opens);
        Assert.StartsWith("    Long test. 2005 to 2018, against the index's other stocks: $0.10 more per $1 risked selling during the day, and $0.12 more after a close", report[breakout + 1], StringComparison.Ordinal);
        Assert.Equal("    On paper. Trading since 5 Oct 2026; no trade has ended yet.", report[breakout + 2]);
        Assert.DoesNotContain(TakeProfitDue.Title + ".", await ReportAsync("2027-01"));
    }
}
