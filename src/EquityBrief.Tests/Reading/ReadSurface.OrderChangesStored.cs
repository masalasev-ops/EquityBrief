using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Data.Migrations;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Every list a night's order changes name is one the store takes, and a run that could not store them says so.
// see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page
public partial class ReadSurface
{
    // The lists the code names are the lists the table takes, one by one, and no other is taken.
    [Fact]
    public void EveryListTheOrderChangesNameIsOneTheStoreTakes()
    {
        using var store = new TemporaryStore();

        new MigrationRunner(SchemaMigrations.All).Apply(store.DatabaseFile);
        Assert.Equal(["new", "filled", "sold", "rose-over", "ended", "could-fill", "differs"], OrderChanges.Stored);

        foreach (var list in OrderChanges.Stored)
        {
            store.Execute($"INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES ('each-list', '2026-12-15', '{list}', 0, 'GSPC', 'w', 'T', 'words', 1, '2026-12-16T01:00:00Z');");
        }

        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES ('each-list', '2026-12-15', 'another', 0, 'GSPC', 'w', 'T', 'words', 1, '2026-12-16T01:00:00Z');"));
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE order_change SET words = 'x';"));
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("DELETE FROM order_change;"));
    }

    // A night whose trade rose past its take-profit during the day stores the whole of what it works: M1, bought at 48.00 on
    // 5 Oct, read at 49.50 against a take-profit of 49.40 and closed at 49.20, is a line of that list, and its state is stored
    // beside it.
    [Fact]
    public async Task ANightWhoseTradeRosePastItsTakeProfitDuringTheDayIsStoredWhole()
    {
        using var store = StatesStore();
        var day = DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture);
        var clock = EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions();
        var who = SetupNames.WhoOf("breakout", "S&P 400");

        FillM1(store);
        store.Execute(
            "INSERT INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, held_since, price, floor_price, open, low, high, last, quoted_at, state, asked, checked_at) VALUES " +
            $"('fill-check-2', '{StatesDay}', '16:30', 'MID', 'take-profit', '{who}', 'M1', '{IndexNight}', '{StatesDay}', '49.4', NULL, '48.5', '47.8', '49.5', '49.2', '2026-10-05T20:30:00Z', 'reached', 1, '2026-10-05T21:31:00Z');");

        await new OrderChangesRun(clock, store.DatabaseFile, store.Root, new QuietPhone()).RunAsync(day, word: true, TextWriter.Null);

        using var connection = store.Open();
        using var read = connection.CreateCommand();

        read.CommandText = $"SELECT ticker || '|' || words FROM order_change WHERE session_date = '{StatesDay}' AND list = 'rose-over';";
        Assert.Equal($"M1|M1, {who}: rose past its take-profit of $49.40 during the day, the 4:30 pm check reading its high at $49.50; closed at $49.20, under its take-profit: still held", (string)read.ExecuteScalar()!);

        read.CommandText = $"SELECT COUNT(*) FROM plan_state WHERE session_date = '{StatesDay}' AND ticker = 'M1' AND kind = 'bought';";
        Assert.True((long)read.ExecuteScalar()! > 0);
    }

    // The rows a store held before its table was rebuilt stand after it, in the order written, with their figures.
    [Fact]
    public void RebuildingTheOrderChangesKeepsEveryRow()
    {
        using var store = new TemporaryStore();

        new MigrationRunner([.. SchemaMigrations.All.Where(migration => migration.Version < 216)]).Apply(store.DatabaseFile);
        store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('r2', '2026-12-15', 'sold', 0, 'GSPC', 'w', 'B', 'second run', 1, '2026-12-16T01:00:00Z', '{\"a\":1}'), ('r1', '2026-12-14', 'new', -1, '', '', '', 'None tonight', 0, '2026-12-15T01:00:00Z', NULL);");
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES ('r3', '2026-12-15', 'rose-over', 0, 'GSPC', 'w', 'T', 'words', 1, '2026-12-16T01:00:00Z');"));
        new MigrationRunner(SchemaMigrations.All).Apply(store.DatabaseFile);

        using var connection = store.Open();
        using var read = connection.CreateCommand();

        read.CommandText = "SELECT group_concat(run_id || ',' || list || ',' || place || ',' || words || ',' || checked || ',' || COALESCE(row, 'none'), ';') FROM (SELECT * FROM order_change ORDER BY rowid);";
        Assert.Equal("r2,sold,0,second run,1,{\"a\":1};r1,new,-1,None tonight,0,none", (string)read.ExecuteScalar()!);

        read.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE tbl_name = 'order_change' AND name IN ('order_change_by_session', 'order_change_takes_inserts_alone_on_change', 'order_change_takes_inserts_alone_on_removal');";
        Assert.Equal(3L, (long)read.ExecuteScalar()!);
    }

    // A run that stopped before it stored the newest night's order changes is a row of the Run page's list that needs a look, and one
    // line on each page that draws an order's state, until a later run of that night writes them; a run of another night says
    // nothing.
    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    [Fact]
    public async Task ANightWhoseOrderChangesWereNotStoredIsARowOfTheRunPagesListAndALineOnThePagesDrawingOrdersUntilTheyAre()
    {
        using var store = StatesStore();
        var day = DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture);
        var clock = EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions();
        var reads = new ReadApi(store.DatabaseFile, clock);

        await OrderChangesRun.RecordFailureAsync(store.DatabaseFile, day.AddDays(-3), UtcAt("2026-10-06T06:00:00Z"), UtcAt("2026-10-06T06:01:00Z"), "another night's");
        Assert.Null(await reads.OrderChangesFailedAsync());

        await OrderChangesRun.RecordFailureAsync(store.DatabaseFile, day, UtcAt("2026-10-06T07:06:00Z"), UtcAt("2026-10-06T07:07:00Z"), "CHECK constraint failed");

        var failed = await reads.OrderChangesFailedAsync();

        Assert.Equal(new OrderChangesFailure(day, UtcAt("2026-10-06T07:07:00Z")), failed);
        Assert.Equal(
            new MorningNotice(
                MorningNotices.OrderChangesFailed,
                "The order changes of the night of 5 Oct were not stored.",
                "The run writing them stopped at 3:07 am ET, so Orders and every page saying where an order or trade stands may be missing what it would have written. The next off-peak run tries again, and this line goes once a run writes them or the next night is in."),
            Assert.Single(MorningNotices.Of([], null, NeverCopied, [Peaked], UtcAt("2026-10-06T12:00:00Z"), NewYork, failed)));

        using (var host = new Host(store.Root))
        using (var client = host.CreateClient())
        {
            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.Contains("The order changes of the night of 5 Oct were not stored. The run writing them stopped at ", Blocks(run, "<details class=\"sb-row sb-warns\" id=\"status-order-changes-failed\".*?</details>").Single(), StringComparison.Ordinal);
            Assert.DoesNotContain("CHECK constraint", run, StringComparison.Ordinal);

            // A page that draws an order's state carries the line at its top, and one that draws none carries none.
            foreach (var page in new[] { "/screens/home?universe=400", "/screens/tonight?universe=400", "/screens/paper/orders?universe=400", "/screens/universe?universe=400", "/screens/loop" })
            {
                var drawn = WebUtility.HtmlDecode(await client.GetStringAsync(page));

                Assert.Equal(
                    SiteSweep.DrawsAState(drawn),
                    drawn.StartsWith("<p class=\"own-figures\" role=\"note\" data-own-figures=\"orders\">An order here may show an earlier state: the order changes of the night of 5 Oct were not stored. <a href=\"#/run/?row=order-changes-failed\">See why on Run</a>.</p>", StringComparison.Ordinal));
                Assert.DoesNotContain("CHECK constraint", drawn, StringComparison.Ordinal);
            }

            Assert.Contains("data-own-figures", await client.GetStringAsync("/screens/home?universe=400"), StringComparison.Ordinal);
            Assert.DoesNotContain("data-own-figures", await client.GetStringAsync("/screens/universe?universe=400"), StringComparison.Ordinal);
        }

        // A run of the same night that wrote them later takes the line away.
        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('order-changes-20261005-20261006T130000Z', 'order-changes', '2026-10-06T13:00:00Z', '2026-10-06T13:01:00Z', 'ok', 1, 0, 0, '0', 'written');");
        Assert.Null(await reads.OrderChangesFailedAsync());
    }

    // The process that could not write them ends in an error, the picker's whatever its picks came to.
    [Fact]
    public void AProcessThatCouldNotWriteTheOrderChangesEndsInAnError()
    {
        var program = EquityBrief.Tests.Checks.SourceStatements.WithoutComments(File.ReadAllText(Path.Combine(Repository.Root, "src/EquityBrief.Worker/Program.cs")));

        // Every failure but the process being stopped is caught, so no kind of it skips the line or ends what runs after it.
        Assert.Matches(@"catch \(Exception failure\) when \(!cancellation\.IsCancellationRequested\)\s*\{[^}]*if \(word\)\s*\{\s*try\s*\{\s*await EquityBrief\.Worker\.Paper\.OrderChangesRun\.RecordFailureAsync\(store\.DatabaseFile, night, started, clock\.UtcNow, failure\.Message\);", program);
        Assert.Matches(@"changes = await OrderChangesAfter\(session, word: true, quiet: ", program);
        Assert.Matches(@"return changes == 0 \? code : changes;", program);
    }
}
