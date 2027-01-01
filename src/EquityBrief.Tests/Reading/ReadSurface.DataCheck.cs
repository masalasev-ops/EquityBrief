using System.Globalization;
using System.Net;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.History;
using Xunit;

namespace EquityBrief.Tests.Reading;

// 23.1's History page: the data check's counts by class and era and the findings a person reads, read back off the page over a
// store the check wrote, and the page over a store it has not run over.
// see: The data check classifies every stock's pulled sessions by stated rules into a table of its own, and moves no price row
public partial class ReadSurface
{
    internal static string[] DataCheckPageRows =>
    [
        CheckReach.Key("15.25 History", "Counts by class and era"),
        CheckReach.Key("15.25 History", "To read against the filings"),
    ];

    static void PulledOf(TemporaryStore store, string ticker, IEnumerable<(DateOnly Session, decimal Close, long Volume)> rows)
    {
        using var connection = store.Open();

        foreach (var (session, close, volume) in rows)
        {
            using var command = connection.CreateCommand();
            command.CommandText = @"INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull)
                VALUES ($ticker, $session, $close, $close, $close, $close, $close, $volume, 'pull-1');";
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$close", close.ToString(CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$volume", volume);
            command.ExecuteNonQuery();
        }
    }

    [Fact]
    public async Task TheHistoryPageDrawsTheDataChecksCountsByClassAndEraAndTheFindingsToRead()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 6, 23, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        using (var host = new Host(store.Root))
        {
            using var client = host.CreateClient();
            var empty = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=check"));

            Assert.Contains("The data check has not run.", empty, StringComparison.Ordinal);
            Assert.Contains("<tr data-part=\"check\"><td><a href=\"#/history?part=check\">The data check</a></td><td class=\"says\">Every stock's pulled sessions sorted by fixed rules, and the findings to read against the filings</td><td>Not run yet</td></tr>", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history")), StringComparison.Ordinal);
        }

        // Two stocks over the same eight days of 2019 and 2020: FLAT holds no volume on its fifth, liquid; JUMP falls from 100 to 60 on
        // its fifth and stays, on its usual volume, with nothing to explain it.
        var days = Enumerable.Range(0, 8).Select(at => new DateOnly(2019, 12, 26).AddDays(at)).ToArray();

        PulledOf(store, "FLAT", days.Select((day, at) => (day, at == 4 ? 101m : 100m, at == 4 ? 0L : 200_000L)));
        PulledOf(store, "JUMP", days.Select((day, at) => (day, at >= 4 ? 60m : 100m, 200_000L)));

        var outcome = await new DataChecker(clock, store.DatabaseFile).RunAsync("data-check-1");

        Assert.Equal(2, outcome.Findings.Count);

        using (var host = new Host(store.Root))
        {
            using var client = host.CreateClient();
            var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=check"));

            // The two findings fall on 2019-12-30, so in 2015 to 2019, and each class's row and its kind's carry them.
            Assert.Contains("<th class=\"r\">2005 to 2009</th><th class=\"r\">2010 to 2014</th><th class=\"r\">2015 to 2019</th><th class=\"r\">2020 on</th><th class=\"r\">Every era</th>", page, StringComparison.Ordinal);
            Assert.Contains("<tr data-class=\"no volume\" data-kind=\"liquid\"><td class=\"kind\">liquid</td><td class=\"n\">0</td><td class=\"n\">0</td><td class=\"n\">1 <span class=\"on\">on 1</span></td><td class=\"n\">0</td><td class=\"n\">1 <span class=\"on\">on 1</span></td></tr>", page, StringComparison.Ordinal);
            Assert.Contains("<tr class=\"cls\" data-class=\"jump\"><td>Jump</td><td class=\"n\">0</td><td class=\"n\">0</td><td class=\"n\">1 <span class=\"on\">on 1</span></td>", page, StringComparison.Ordinal);
            Assert.Contains("2 stock(s) and 16 session(s) read from 2019-12-26 to 2020-01-02, 2 finding(s)", page, StringComparison.Ordinal);

            // The unexplained jump is listed to read, linking to its chart; the four other folds count none.
            Assert.Contains("<summary>Jump, unexplained: 1</summary>", page, StringComparison.Ordinal);
            Assert.Contains($"<a href=\"{SinglePageApp.ChartRoute}JUMP\">JUMP</a>", page, StringComparison.Ordinal);
            Assert.Contains("On 2019-12-30 the close fell 40.0% in a day, from $100.00 to $60.00, on no more than usual volume", page, StringComparison.Ordinal);
            Assert.Contains("<summary>When-issued start: 0</summary>", page, StringComparison.Ordinal);

            // The shell reaches it from the Records menu.
            var shell = await client.GetStringAsync("/");
            Assert.Contains($"<a href=\"{SinglePageApp.HistoryRoute}\" data-view=\"history\">History</a>", shell, StringComparison.Ordinal);
            Assert.Contains("fetch('/screens/history' + (query ? '?' + query : ''))", shell, StringComparison.Ordinal);
        }
    }

    // The check over the long prices from 2005 logs its run under a stage of its own and its rows stand in the table in the pull's
    // place, so the page draws them under that run rather than saying the check has not run.
    [Fact]
    public async Task TheHistoryPageDrawsTheLongChecksCountsUnderItsOwnRun()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(@"
            INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES
                ('data-check-1', 'data-check', '2026-11-06T21:11:37Z', '2026-11-06T21:13:29Z', 'ok', 1, 0, 0, '0', '1 stock(s) and 8 session(s) read from 2019-12-26 to 2020-01-02, 1 finding(s)'),
                ('data-check-long-1', 'data-check-long', '2026-11-08T05:29:04Z', '2026-11-08T05:30:04Z', 'ok', 2, 0, 0, '0', '2 stock(s) and 40 session(s) read from 2004-01-02 to 2026-11-06, 2 finding(s)');
            INSERT INTO data_check (ticker, session_date, class, kind, era, says, run_id) VALUES
                ('OLD', '2008-10-10', 'jump', 'unexplained', '2005 to 2009', 'On 2008-10-10 the close rose 40.0% in a day, from 0.00 to 0.00, with no session the operator marked.', 'data-check-long-1'),
                ('NEW', '2021-03-04', 'no volume', 'thin', '2020 on', 'no volume on a thin day', 'data-check-long-1');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=check"));

        Assert.DoesNotContain("The data check has not run.", page, StringComparison.Ordinal);
        Assert.Contains("Data check of 2026-11-08", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history")), StringComparison.Ordinal);
        Assert.Contains("<span class=\"run\">data-check-long-1</span>", page, StringComparison.Ordinal);
        Assert.Contains("2 stock(s) and 40 session(s) read from 2004-01-02 to 2026-11-06, 2 finding(s)", page, StringComparison.Ordinal);
        Assert.Contains("<tr class=\"cls\" data-class=\"jump\"><td>Jump</td><td class=\"n\">1 <span class=\"on\">on 1</span></td>", page, StringComparison.Ordinal);

        // A finding stored in older words is said as it is said now.
        Assert.Contains("the close rose 40.0% in a day, both closes under a cent, with no day you marked.", page, StringComparison.Ordinal);
    }
}
