using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: the History page read off its rendered pages over a constructed store. The opening lists every part with where
// it stands and draws none of their tables; each part stands on a page of its own; a list longer than a page is drawn fifty rows
// at a time with the count of all of them; and a family's years stand on a page of their own.
// see: The History page opens on a list of its parts and each part stands on a page of its own with its long lists paged
public partial class ReadSurface
{
    [Fact]
    public async Task TheHistoryPageOpensOnItsPartsAndPagesALongListFiftyRowsAtATime()
    {
        using var store = new TemporaryStore().Migrated();
        var rows = string.Join(", ", Enumerable.Range(0, 120).Select(at => string.Create(CultureInfo.InvariantCulture, $"('J{at:000}', '2008-10-10', 'jump', 'unexplained', '2005 to 2009', 'jump {at:000}', 'data-check-long-1')")));

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
            + "('data-check-long-1', 'data-check-long', '2026-11-08T05:29:04Z', '2026-11-08T05:30:04Z', 'ok', 120, 0, 0, '0', '120 stock(s) read');"
            + $"INSERT INTO data_check (ticker, session_date, class, kind, era, says, run_id) VALUES {rows};"
            + "INSERT INTO long_reading (index_code, family, year, reading, setups, settled, targets, edge_mean, edge_after_cost_mean, crossing, edge_after_cost_without, read_through, run_id) VALUES "
            + "('GSPC', 'pullback', 2008, 'as ruled', 40, 30, 12, 0.12, 0.10, 1, 0.11, '2026-11-06', 'r'), ('GSPC', 'drift', 2008, 'as ruled', 5, 5, 1, 0.2, 0.2, 0, 0.2, '2026-11-06', 'r');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        // The opening: every part in order with where it stands, and no part's table.
        var opening = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history"));

        Assert.Equal(SinglePageApp.HistoryPages.Select(page => page.Part), Regex.Matches(opening, "<tr data-part=\"([a-z]+)\">").Select(match => match.Groups[1].Value));
        Assert.Contains("<td>Run of 2026-11-08: 120 finding(s) to read</td>", opening, StringComparison.Ordinal);
        Assert.Contains("<td>2 families, read through 2026-11-06</td>", opening, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card=\"data-check\"", opening, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card=\"long-years\"", opening, StringComparison.Ordinal);

        // The list's first page: fifty rows, the count of all 120 and the way to the next fifty.
        var first = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=check"));

        Assert.Contains("data-shown=\"check\"", first, StringComparison.Ordinal);
        Assert.Contains("<summary>Jump, unexplained: 120</summary>", first, StringComparison.Ordinal);
        Assert.Contains("<span data-count-of=\"read-unexplained\" data-count=\"120\" data-count-shown=\"50\">Showing 1 to 50 of 120</span>", first, StringComparison.Ordinal);
        Assert.Equal(50, Regex.Count(first, "<tr data-row-of=\"read-unexplained\">"));
        Assert.Contains("href=\"#/history?part=check&list=read-unexplained&page=2\" data-page=\"2\">Next 50</a>", first, StringComparison.Ordinal);

        // The last page holds the twenty left, opened, and a page past the last is held to it.
        foreach (var asked in new[] { 3, 9 })
        {
            var last = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/history?part=check&list=read-unexplained&page={asked}"));

            Assert.Contains("<details data-read=\"unexplained\" open>", last, StringComparison.Ordinal);
            Assert.Contains("Showing 101 to 120 of 120", last, StringComparison.Ordinal);
            Assert.Equal(20, Regex.Count(last, "<tr data-row-of=\"read-unexplained\">"));
            Assert.Contains(">jump 119<", last, StringComparison.Ordinal);
            Assert.DoesNotContain(">Next 50<", last, StringComparison.Ordinal);
        }

        // A family on a page of its own, open, and no other family's years.
        var families = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=families"));

        Assert.Contains("href=\"#/history?part=families&family=drift\" data-family-page=\"drift\">Strong earnings</a>", families, StringComparison.Ordinal);

        var drift = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=families&family=drift"));

        Assert.Contains("<details data-family=\"drift\" open>", drift, StringComparison.Ordinal);
        Assert.DoesNotContain("data-family=\"pullback\"", drift, StringComparison.Ordinal);
    }

    // With the long ledger's table gone, the data check's page still answers, since a part's page reads only its own tables,
    // while the families' page and the opening, which read it, do not. And each read is kept: asked twice over a store left
    // alone it answers the same reading, and once the store is written it reads again.
    // see: The History page's opening and each part's page read only what they draw, kept until the store is next written
    [Fact]
    public async Task EachHistoryPartReadsOnlyItsOwnTablesAndEachReadIsKeptUntilTheStoreIsWritten()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
            + "('data-check-long-1', 'data-check-long', '2026-11-08T05:29:04Z', '2026-11-08T05:30:04Z', 'ok', 1, 0, 0, '0', '1 stock(s) read');"
            + "INSERT INTO data_check (ticker, session_date, class, kind, era, says, run_id) VALUES ('J001', '2008-10-10', 'jump', 'unexplained', '2005 to 2009', 'jump 001', 'data-check-long-1');");

        var read = Api(store);
        var once = await read.DataCheckAsync();

        Assert.Same(once, await read.DataCheckAsync());
        Assert.Same(await read.NewsMoodAsync(), await read.NewsMoodAsync());

        store.Execute("INSERT INTO data_check (ticker, session_date, class, kind, era, says, run_id) VALUES ('J002', '2008-10-11', 'jump', 'unexplained', '2005 to 2009', 'jump 002', 'data-check-long-1');");
        File.SetLastWriteTimeUtc(store.DatabaseFile, File.GetLastWriteTimeUtc(store.DatabaseFile).AddSeconds(1));

        var again = await read.DataCheckAsync();

        Assert.NotSame(once, again);
        Assert.Equal(2, again.ToRead.Count);

        store.Execute("ALTER TABLE long_reading RENAME TO long_reading_kept;");
        File.SetLastWriteTimeUtc(store.DatabaseFile, File.GetLastWriteTimeUtc(store.DatabaseFile).AddSeconds(1));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<bool> Answers(string route)
        {
            try
            {
                return (await client.GetAsync(route)).StatusCode == HttpStatusCode.OK;
            }
            catch (Microsoft.Data.Sqlite.SqliteException)
            {
                return false;
            }
        }

        Assert.True(await Answers("/screens/history?part=check"), "The data check's page reads the long ledger's table.");
        Assert.True(await Answers("/screens/history?part=sessions"), "The sessions' page reads the long ledger's table.");
        Assert.False(await Answers("/screens/history?part=families"), "The families' page does not read the long ledger's table.");
        Assert.False(await Answers("/screens/history"), "The opening does not read the long ledger's table.");

        store.Execute("ALTER TABLE long_reading_kept RENAME TO long_reading;");
    }
}
