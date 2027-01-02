using System.Globalization;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker;
using EquityBrief.Worker.Bars;
using EquityBrief.Worker.Indicators;

namespace EquityBrief.Tests.Bars;

// The history pull: which names it asks for and over which span, what it stores and how each row is
// marked, what it names rather than stores, what a purge removes, what it refuses, and that no night
// reads what it stores.
//
// The population is stated where a figure is. The store's membership holds four names: AAA a member
// throughout, BBB leaving on 2026-08-03, CCC joining on 2026-08-17, and DDD leaving on 2026-06-30,
// before any span below begins, so it is never asked for. Every bar and print is constructed here,
// and every count is derived from the exchange's calendar over the span rather than read back.
// see: The history pulled before the store's year sits apart from its bars under the pull that wrote it, read for the name and chart pages' figures alone and removed whole by that pull
public class HistoryPullTests
{
    const string Index = "GSPC";

    // A Friday evening in New York, so tonight's session, where every span ends, is 2026-09-04.
    static readonly DateTimeOffset Instant = new(2026, 9, 4, 21, 10, 0, TimeSpan.Zero);

    static readonly DateOnly Tonight = new(2026, 9, 4);

    static readonly DateOnly From = new(2026, 7, 1);

    // The one weekday between the span's ends the exchange did not trade: Independence Day, observed
    // on the Friday.
    static readonly DateOnly Closure = new(2026, 7, 3);

    // 48 weekdays from 2026-07-01 to 2026-09-04, less the closure: July's 23 less 1, August's 21 and
    // September's 4. Stated so the derivation reads as a number without running anything.
    const int SessionsInTheSpan = 47;

    static IClock Clock() => FixedClock.At(Instant, SessionZones.UnitedStates);

    static IReadOnlyList<DateOnly> Sessions(DateOnly from, DateOnly to)
    {
        var sessions = new List<DateOnly>();

        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && day != Closure)
            {
                sessions.Add(day);
            }
        }

        return sessions;
    }

    // A bar whose every price says which session it is, so a row read back names the bar it came from:
    // the n-th session of the span opens at 100 + n, trades a point either side, closes half a point
    // above its open, and its unadjusted close is twice its close.
    static ProviderBar Bar(DateOnly session)
    {
        var n = Sessions(From, Tonight).ToList().IndexOf(session) + (session < From ? -1000 : 0);
        var open = 100m + n;

        return new ProviderBar(session, open, open + 1m, open - 1m, open + 0.5m, (open + 0.5m) * 2m, 1_000 + n);
    }

    static TemporaryStore Seeded(params string[] alsoHeld)
    {
        var store = new TemporaryStore().Migrated();

        store.Execute(@"
            INSERT INTO membership (index_code, ticker, joined, ""left"", observed_at) VALUES
                ('GSPC', 'AAA', NULL, NULL, '2026-09-04T21:10:00Z'),
                ('GSPC', 'BBB', NULL, '2026-08-03', '2026-09-04T21:10:00Z'),
                ('GSPC', 'CCC', '2026-08-17', NULL, '2026-09-04T21:10:00Z'),
                ('GSPC', 'DDD', NULL, '2026-06-30', '2026-09-04T21:10:00Z');

            INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES
                ('AAA', '2026-09-03', '10', '11', '9', '10.5', 500, 'bulk', '2026-09-03T21:10:00Z', '10.5'),
                ('AAA', '2026-09-04', '11', '12', '10', '11.5', 600, 'bulk', '2026-09-04T21:10:00Z', '11.5');

            INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES
                ('AAA', '2026-10-29', 'earnings', 'after', '{}', '2026-09-04T21:10:00Z');");

        foreach (var ticker in alsoHeld)
        {
            store.Execute($"INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', '{ticker}', NULL, NULL, '2026-09-04T21:10:00Z');");
        }

        return store;
    }

    static IReadOnlyList<string> Rows(TemporaryStore store, string sql)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;

        var rows = new List<string>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(string.Join("|", Enumerable.Range(0, reader.FieldCount).Select(at => reader.IsDBNull(at) ? "null" : Convert.ToString(reader.GetValue(at), CultureInfo.InvariantCulture))));
        }

        return rows;
    }

    static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static readonly IReadOnlyList<CalendarEvent> Prints =
    [
        new("AAA", new DateOnly(2026, 7, 30), EventTiming.After, null, null, null),
        new("BBB", new DateOnly(2026, 8, 5), EventTiming.Before, null, null, null),
        new("AAA", new DateOnly(2026, 8, 20), EventTiming.Unstated, null, null, null),
        // A print for a name the index never held, which the calendar answers with and no pull keeps.
        new("ZZZ", new DateOnly(2026, 7, 15), EventTiming.Before, null, null, null),
    ];

    [Fact]
    public async Task APullStatesItsWeightedCallsBeforeItsFirstRequestAndOnePastTheStopIsRefusedWithNothingAsked()
    {
        // The stop is a quarter of the day's allowance, 25,000 weighted calls; a statement at it goes and one past it is
        // refused, in words naming the count, the stop and the word that goes past it.
        Assert.Equal(25_000, ProviderStop.WeightedCalls);
        Assert.Equal(ProviderWeights.DailyAllowance / 4, ProviderStop.WeightedCalls);
        ProviderStop.Hold("constructed", 25_000, false);

        var refusal = Assert.Throws<ArgumentException>(() => ProviderStop.Hold("constructed", 25_001, false));

        Assert.Contains("25,001 weighted calls", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("past the stop of 25,000", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("'--past-the-stop'", refusal.Message, StringComparison.Ordinal);
        ProviderStop.Hold("constructed", 25_001, true);

        // The bars pull states its names at the historical weight and the calendar's months before its first request:
        // three names and three months, 6 weighted calls, the statement the first line the pull prints.
        using var store = Seeded();
        var bars = new ConstructedBars(new Dictionary<string, IReadOnlyList<DateOnly>> { ["AAA"] = Sessions(From, Tonight), ["BBB"] = Sessions(From, Tonight), ["CCC"] = Sessions(From, Tonight) });
        var lines = new List<string>();

        await new HistoryPull(bars, new ConstructedPrints(Prints), Clock(), store.DatabaseFile).PullAsync(Index, From, "history-pull-stated", lines.Add);

        Assert.Equal(ProviderStop.Stated("3 name(s) and 3 month(s) of the earnings calendar", 6), lines[0]);
        Assert.StartsWith("asks about 6 weighted call(s) of the provider's 100,000 a day", lines[0], StringComparison.Ordinal);

        // The surprises pull states the calendar's months whatever the names, and the companies pull its names at the
        // fundamentals weight; a companies pull of 2,501 names states 25,010 and is refused before any request.
        var surpriseLines = new List<string>();

        await new HistoryPull(bars, new ConstructedPrints(Prints), Clock(), store.DatabaseFile).PullSurprisesAsync(Index, From, "history-pull-surprises", surpriseLines.Add);

        Assert.Equal(ProviderStop.Stated("3 month(s) of the earnings calendar for 3 name(s)", 3), surpriseLines[0]);

        using var wide = Seeded([.. Enumerable.Range(0, 2_498).Select(at => "N" + at.ToString("0000", CultureInfo.InvariantCulture))]);
        var companies = new CountingCompanies();
        var companyLines = new List<string>();
        var held = await Assert.ThrowsAsync<ArgumentException>(() => HistoryPull.PullCompaniesAsync(companies, Clock(), wide.DatabaseFile, Index, From, "history-pull-companies", companyLines.Add));

        Assert.Equal(ProviderStop.Stated("2,501 name(s) at the fundamentals weight of 10", 25_010), companyLines[0]);
        Assert.Contains("25,010 weighted calls", held.Message, StringComparison.Ordinal);
        Assert.Equal(0, companies.Requests);
        Assert.Empty(Rows(wide, "SELECT * FROM pulled_company;"));
    }

    sealed class CountingCompanies : ICompanyFeed
    {
        public int Requests { get; private set; }

        public Task<CompanyAnswer> CompanyAsync(string ticker, CancellationToken cancellationToken = default)
        {
            Requests++;

            throw new InvalidOperationException("No company is asked for past the stop.");
        }
    }

    [Fact]
    public async Task APullAsksEveryNameTheIndexHeldOverTheSpanOnceAndStoresEachRowMarkedByItsRunAndNothingElse()
    {
        using var store = Seeded();

        var bars = new ConstructedBars(new Dictionary<string, IReadOnlyList<DateOnly>>
        {
            ["AAA"] = Sessions(From, Tonight),
            ["BBB"] = Sessions(From, Tonight),
            ["CCC"] = Sessions(From, Tonight),
        });
        var prints = new ConstructedPrints(Prints);

        var barsBefore = Rows(store, "SELECT * FROM bar ORDER BY ticker, session_date;");
        var calendarBefore = Rows(store, "SELECT * FROM calendar ORDER BY ticker, event_date;");

        var outcome = await new HistoryPull(bars, prints, Clock(), store.DatabaseFile).PullAsync(Index, From, "history-pull-one");

        // AAA throughout, BBB until it left and CCC from when it joined, each asked once for the whole
        // span however much of it the name was a member for; DDD left before the span and is not asked.
        Assert.Equal(
            ["AAA 2026-07-01 2026-09-04", "BBB 2026-07-01 2026-09-04", "CCC 2026-07-01 2026-09-04"],
            bars.Asked);

        // Each calendar month the span touches, cut to it at both ends.
        Assert.Equal(["2026-07-01 2026-07-31", "2026-08-01 2026-08-31", "2026-09-01 2026-09-04"], prints.Windows);

        Assert.Equal(47, SessionsInTheSpan);
        Assert.Equal(SessionsInTheSpan, Sessions(From, Tonight).Count);
        Assert.Equal(3 * SessionsInTheSpan, outcome.BarsWritten);
        Assert.Equal(3, outcome.EarningsWritten);
        Assert.Equal(3 + 3, outcome.Requests);
        Assert.Equal((From, Tonight, 3, 3), (outcome.From, outcome.Through, outcome.Names, outcome.Stored));
        Assert.Empty(outcome.Unanswered);
        Assert.Empty(outcome.Holes);
        Assert.Empty(outcome.Strays);

        Assert.Equal(["history-pull-one"], Rows(store, "SELECT DISTINCT pull FROM pulled_bar UNION SELECT DISTINCT pull FROM pulled_earnings;"));
        Assert.Equal(
            [$"AAA|{SessionsInTheSpan}", $"BBB|{SessionsInTheSpan}", $"CCC|{SessionsInTheSpan}"],
            Rows(store, "SELECT ticker, COUNT(*) FROM pulled_bar GROUP BY ticker ORDER BY ticker;"));

        // The first and the last session of the span as they were sent, the unadjusted close beside them.
        Assert.Equal(
            ["2026-07-01|100|101|99|100.5|201.0|1000", "2026-09-04|146|147|145|146.5|293.0|1046"],
            Rows(store, "SELECT session_date, open, high, low, close, raw_close, volume FROM pulled_bar WHERE ticker = 'AAA' AND session_date IN ('2026-07-01', '2026-09-04') ORDER BY session_date;"));

        // The index's own names only, in the words the calendar stores its timing in.
        Assert.Equal(
            ["AAA|2026-07-30|after", "AAA|2026-08-20|unstated", "BBB|2026-08-05|before"],
            Rows(store, "SELECT ticker, event_date, timing FROM pulled_earnings ORDER BY ticker, event_date;"));

        // Nothing a night reads was touched.
        Assert.Equal(barsBefore, Rows(store, "SELECT * FROM bar ORDER BY ticker, session_date;"));
        Assert.Equal(calendarBefore, Rows(store, "SELECT * FROM calendar ORDER BY ticker, event_date;"));

        Assert.Equal(
            [$"history-pull|ok|{(3 * SessionsInTheSpan) + 3}|6"],
            Rows(store, "SELECT stage, outcome, rows_written, network_requests FROM run_log WHERE run_id = 'history-pull-one';"));

        // The run page draws a pull and a purge as runs by hand.
        Assert.Contains(HistoryPull.RunPrefix, RunScreen.RunsByHand);
        Assert.Contains(HistoryPull.PurgePrefix, RunScreen.RunsByHand);
    }

    [Fact]
    public async Task ANameTheProviderDoesNotAnswerAndASessionOneNameMissesAreNamedAndEverythingElseIsStoredAsSent()
    {
        // And FFF, a departed name whose year the provider sends with a session closing at nothing, which the reader
        // refuses whole: it is named as a refusal is, and stops nothing, where until 15.3's correction it stopped the
        // pull of the S&P 400's history at PACW and the S&P 600's at AEL.
        using var store = Seeded("EEE", "FFF");

        var missing = new DateOnly(2026, 8, 12);
        var bars = new ConstructedBars(
            new Dictionary<string, IReadOnlyList<DateOnly>>
            {
                ["AAA"] = Sessions(From, Tonight),
                ["CCC"] = [.. Sessions(From, Tonight).Where(session => session != missing)],
                ["EEE"] = [],
                ["FFF"] = Sessions(From, Tonight),
            },
            refused: ["BBB"],
            unreadable: ["FFF"]);

        var outcome = await new HistoryPull(bars, new ConstructedPrints([]), Clock(), store.DatabaseFile).PullAsync(Index, From, "history-pull-two");

        Assert.Equal(
            [
                "BBB: the provider answered 404",
                "EEE: the provider sent no session",
                "FFF: FFF carries a close of 0, and the adjustment factor divides by it. A session with no positive close is not a session.",
            ],
            outcome.Unanswered);
        Assert.Equal((5, 2), (outcome.Names, outcome.Stored));

        // CCC's hole is a session AAA holds, stored as sent rather than refused or filled: one of the two
        // names spanning it holds it, which is half.
        Assert.Equal([new Gap("CCC", missing)], outcome.Holes);
        Assert.Empty(outcome.Strays);
        Assert.Equal(
            [$"AAA|{SessionsInTheSpan}", $"CCC|{SessionsInTheSpan - 1}"],
            Rows(store, "SELECT ticker, COUNT(*) FROM pulled_bar GROUP BY ticker ORDER BY ticker;"));

        var logged = Assert.Single(Rows(store, "SELECT outcome || '|' || detail FROM run_log WHERE run_id = 'history-pull-two';"));

        Assert.StartsWith(HistoryPull.Partial + "|", logged, StringComparison.Ordinal);
        Assert.Contains("BBB: the provider answered 404", logged, StringComparison.Ordinal);
        Assert.Contains("EEE: the provider sent no session", logged, StringComparison.Ordinal);
        Assert.Contains("FFF: FFF carries a close of 0", logged, StringComparison.Ordinal);
        Assert.Contains("CCC is missing 1 session(s), the first 2026-08-12", logged, StringComparison.Ordinal);

        var said = HistoryPull.Detail(outcome);

        Assert.Contains("2 of 5 name(s) answered", said, StringComparison.Ordinal);
        Assert.Contains("1 name(s) with a missing session, 0 day(s) held by fewer than half the names spanning them", said, StringComparison.Ordinal);
        Assert.Contains("unanswered: BBB: the provider answered 404", said, StringComparison.Ordinal);
    }

    // A day is a session where at least half the names whose series span it hold it. Five names answer,
    // FFF's series starting on 2026-08-17, so four span every day before it: EEE alone holds a bar on
    // Independence Day observed, 2026-07-03, one of the four, which is a stray and nobody's missing
    // session; AAA and EEE alone hold 2026-08-12, two of the four, exactly half, which is a session BBB
    // and CCC each miss. Against every date any name held, AAA, BBB and CCC would each miss 2026-07-03:
    // three names with a missing session where two miss a session the exchange traded.
    [Fact]
    public async Task ADayFewerThanHalfTheNamesSpanningItHoldIsNamedApartAndNoOtherNameReadsAsMissingIt()
    {
        using var store = Seeded("EEE", "FFF");

        var missing = new DateOnly(2026, 8, 12);
        var later = new DateOnly(2026, 8, 17);
        var bars = new ConstructedBars(new Dictionary<string, IReadOnlyList<DateOnly>>
        {
            ["AAA"] = Sessions(From, Tonight),
            ["BBB"] = [.. Sessions(From, Tonight).Where(session => session != missing)],
            ["CCC"] = [.. Sessions(From, Tonight).Where(session => session != missing)],
            ["EEE"] = [.. Sessions(From, Tonight), Closure],
            ["FFF"] = Sessions(later, Tonight),
        });

        var outcome = await new HistoryPull(bars, new ConstructedPrints([]), Clock(), store.DatabaseFile).PullAsync(Index, From, "history-pull-stray");

        Assert.Equal((5, 5), (outcome.Names, outcome.Stored));
        Assert.Equal([new Gap("BBB", missing), new Gap("CCC", missing)], outcome.Holes);

        var stray = Assert.Single(outcome.Strays);

        Assert.Equal((Closure, 4), (stray.Day, stray.Spanning));
        Assert.Equal(["EEE"], stray.Holders);

        // Every bar stored as it was sent, the stray among them: 47, 46, 46, 48 and FFF's 15.
        Assert.Equal(
            [$"AAA|{SessionsInTheSpan}", $"BBB|{SessionsInTheSpan - 1}", $"CCC|{SessionsInTheSpan - 1}", $"EEE|{SessionsInTheSpan + 1}", "FFF|15"],
            Rows(store, "SELECT ticker, COUNT(*) FROM pulled_bar GROUP BY ticker ORDER BY ticker;"));

        var logged = Assert.Single(Rows(store, "SELECT detail FROM run_log WHERE run_id = 'history-pull-stray';"));

        Assert.Contains("BBB is missing 1 session(s), the first 2026-08-12", logged, StringComparison.Ordinal);
        Assert.Contains("CCC is missing 1 session(s), the first 2026-08-12", logged, StringComparison.Ordinal);
        Assert.DoesNotContain("AAA is missing", logged, StringComparison.Ordinal);
        Assert.Contains("2026-07-03 held by 1 of the 4 name(s) spanning it: EEE", logged, StringComparison.Ordinal);
        Assert.Contains("2 name(s) with a missing session, 1 day(s) held by fewer than half the names spanning them", HistoryPull.Detail(outcome), StringComparison.Ordinal);
    }

    // From the 22.11 ruling a second pull keeps its whole span beside the first's rows, so a pull reaching further back
    // holds every session it is sent at its own scale and the first is removed whole by its own purge.
    // see: A pull keeps its whole span beside an earlier pull's rows, and every reader reads the newest pull holding what it reads
    [Fact]
    public async Task ASecondPullKeepsItsWholeSpanBesideTheFirstsRowsAndAPurgeRemovesItsOwnPullWholeAndNothingElse()
    {
        using var store = Seeded();

        var all = new Dictionary<string, IReadOnlyList<DateOnly>>
        {
            ["AAA"] = Sessions(From, Tonight),
            ["BBB"] = Sessions(From, Tonight),
            ["CCC"] = Sessions(From, Tonight),
        };

        // From 2026-08-17 the index held AAA and CCC, BBB having left: 15 sessions each, August's 11
        // from the 17th and September's 4.
        var later = new DateOnly(2026, 8, 17);
        var first = await new HistoryPull(new ConstructedBars(all), new ConstructedPrints(Prints), Clock(), store.DatabaseFile).PullAsync(Index, later, "history-pull-a");

        Assert.Equal(15, Sessions(later, Tonight).Count);
        Assert.Equal((2 * 15, 1), (first.BarsWritten, first.EarningsWritten));

        // From 2026-07-01 all three are asked for the whole span and each keeps all of it beside the first pull's rows:
        // 47 sessions for each of the three, and all three prints, AAA's of 2026-08-20 again among them.
        var second = await new HistoryPull(new ConstructedBars(all), new ConstructedPrints(Prints), Clock(), store.DatabaseFile).PullAsync(Index, From, "history-pull-b");

        Assert.Equal((3 * SessionsInTheSpan, 3), (second.BarsWritten, second.EarningsWritten));
        Assert.Equal(
            ["history-pull-a|30|1", $"history-pull-b|{3 * SessionsInTheSpan}|3"],
            Rows(store, "SELECT pull, (SELECT COUNT(*) FROM pulled_bar b WHERE b.pull = p.pull), (SELECT COUNT(*) FROM pulled_earnings e WHERE e.pull = p.pull) FROM (SELECT DISTINCT pull FROM pulled_bar) p ORDER BY pull;"));
        Assert.Equal(["2"], Rows(store, "SELECT COUNT(*) FROM pulled_bar WHERE ticker = 'AAA' AND session_date = '2026-09-04';"));

        var barsBefore = Rows(store, "SELECT * FROM bar ORDER BY ticker, session_date;");
        var survivors = Rows(store, "SELECT ticker, session_date, pull FROM pulled_bar WHERE pull = 'history-pull-b' ORDER BY ticker, session_date;");

        var purged = await HistoryPull.PurgeAsync(Clock(), store.DatabaseFile, "history-pull-a", "history-purge-a");

        Assert.Equal(("history-pull-a", 30, 1), (purged.Pull, purged.Bars, purged.Earnings));
        Assert.Equal(survivors, Rows(store, "SELECT ticker, session_date, pull FROM pulled_bar ORDER BY ticker, session_date;"));
        Assert.Equal(["AAA|2026-07-30|history-pull-b", "AAA|2026-08-20|history-pull-b", "BBB|2026-08-05|history-pull-b"], Rows(store, "SELECT ticker, event_date, pull FROM pulled_earnings ORDER BY ticker, event_date;"));
        Assert.Equal(barsBefore, Rows(store, "SELECT * FROM bar ORDER BY ticker, session_date;"));
        Assert.Equal(
            ["history-purge|ok|0|0|{\"pull\":\"history-pull-a\",\"bars\":30,\"earnings\":1,\"surprises\":0,\"market\":0,\"companies\":0,\"counts\":0,\"splits\":0,\"revenue\":0,\"members\":0,\"income\":0,\"snapshots\":0,\"holdings\":0}"],
            Rows(store, "SELECT stage, outcome, rows_written, network_requests, detail FROM run_log WHERE run_id = 'history-purge-a';"));

        // A pull no row carries any longer is refused, and the refusal writes nothing.
        var logged = Rows(store, "SELECT COUNT(*) FROM run_log;");

        await Assert.ThrowsAsync<ArgumentException>(() => HistoryPull.PurgeAsync(Clock(), store.DatabaseFile, "history-pull-a", "history-purge-again"));

        Assert.Equal(logged, Rows(store, "SELECT COUNT(*) FROM run_log;"));
        Assert.Equal(survivors, Rows(store, "SELECT ticker, session_date, pull FROM pulled_bar ORDER BY ticker, session_date;"));
    }

    // Migration 111 copies every pulled bar and print across into the tables keyed by the pull as well, so a store
    // pulled before it keeps every row, and a second pull's row for the same session now stands beside the first's.
    [Fact]
    public void TheMigrationKeepsEveryPulledBarAndPrintAndLetsASecondPullHoldTheSameSession()
    {
        using var store = new TemporaryStore();

        new MigrationRunner([.. SchemaMigrations.All.Where(migration => migration.Version < 111)]).Apply(store.DatabaseFile);

        store.Execute(@"
            INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES
                ('AAA', '2018-01-02', '10', '11', '9', '10.5', '21', 100, 'history-pull-a'),
                ('BBB', '2018-01-02', '20', '21', '19', '20.5', '20.5', 200, 'history-pull-a');
            INSERT INTO pulled_earnings (ticker, event_date, timing, pull) VALUES ('AAA', '2018-01-25', 'after', 'history-pull-a');");

        MigrationRunner.Standard().Apply(store.DatabaseFile);

        Assert.Equal(
            ["AAA|2018-01-02|10|11|9|10.5|21|100|history-pull-a", "BBB|2018-01-02|20|21|19|20.5|20.5|200|history-pull-a"],
            Rows(store, "SELECT ticker, session_date, open, high, low, close, raw_close, volume, pull FROM pulled_bar ORDER BY ticker;"));
        Assert.Equal(["AAA|2018-01-25|after|history-pull-a"], Rows(store, "SELECT ticker, event_date, timing, pull FROM pulled_earnings;"));

        store.Execute(@"
            INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES
                ('AAA', '2018-01-02', '5', '5.5', '4.5', '5.25', '21', 100, 'history-pull-b');
            INSERT INTO pulled_earnings (ticker, event_date, timing, pull) VALUES ('AAA', '2018-01-25', 'after', 'history-pull-b');");

        Assert.Equal(["2", "2"], Rows(store, "SELECT COUNT(*) FROM pulled_bar WHERE ticker = 'AAA' UNION ALL SELECT COUNT(*) FROM pulled_earnings WHERE ticker = 'AAA';"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES ('AAA', '2018-01-02', '1', '1', '1', '1', '1', 1, 'history-pull-b');"));
    }

    // Where two pulls hold the same sessions, the chart page reads the newest pull holding a stock's first stored session
    // and that pull's sessions before it, and the sweeps' history each session from the newest pull holding it. AAA's first
    // stored session is 2026-09-03, at 10.5; the older pull closes the three sessions to it at 10, 10 and 10.5, the newer,
    // reaching a session further back, at 19, 20, 20 and 21, its own scale twice the store's, so read at the store's scale
    // the newer's four come to 9.5, 10, 10 and 10.5.
    // see: A pull keeps its whole span beside an earlier pull's rows, and every reader reads the newest pull holding what it reads
    [Fact]
    public async Task TheChartPageAndTheSweepsHistoryReadTheNewestPullWhereTwoHoldTheSameSessions()
    {
        using var store = Seeded();

        store.Execute(@"
            INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES
                ('AAA', '2026-09-01', '10', '10', '10', '10', '10', 1, 'history-pull-a'),
                ('AAA', '2026-09-02', '10', '10', '10', '10', '10', 1, 'history-pull-a'),
                ('AAA', '2026-09-03', '10.5', '10.5', '10.5', '10.5', '10.5', 1, 'history-pull-a'),
                ('AAA', '2026-08-31', '19', '19', '19', '19', '9.5', 1, 'history-pull-b'),
                ('AAA', '2026-09-01', '20', '20', '20', '20', '10', 1, 'history-pull-b'),
                ('AAA', '2026-09-02', '20', '20', '20', '20', '10', 1, 'history-pull-b'),
                ('AAA', '2026-09-03', '21', '21', '21', '21', '10.5', 1, 'history-pull-b');");

        var chart = await new ReadApi(store.DatabaseFile, Clock()).PulledSeriesAsync("AAA", new DateOnly(2026, 9, 3));

        Assert.Equal(("history-pull-b", 21m), (chart.Pull, chart.PulledClose));
        Assert.Equal([new DateOnly(2026, 8, 31), new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 2)], chart.Sessions.Select(bar => bar.Session));
        Assert.Equal([19m, 20m, 20m], chart.Sessions.Select(bar => bar.Close));

        var history = await new EquityBrief.Worker.Sweep.SweepHistory(store.DatabaseFile).ReadAsync(Tonight);
        var aaa = history.Names.Single(name => name.Ticker == "AAA");

        Assert.Equal([new DateOnly(2026, 8, 31), new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 2), new DateOnly(2026, 9, 3), new DateOnly(2026, 9, 4)], aaa.Bars.Select(bar => bar.Session));
        Assert.Equal([9.5m, 10m, 10m, 10.5m, 11.5m], aaa.Bars.Select(bar => bar.Close));
    }

    // The comparison worked by hand over two older and two newer series and a stock each side alone holds. AAA's store
    // close on its first stored session, 2026-09-03, is 10.5; the older pull closes it at 21, a factor of 0.5, the newer
    // at 20.58, a factor of 10.5 / 20.58. On 2026-09-01 the older's 20 and the newer's 19.6 both read 10 at the store's
    // scale; on 2026-09-02 the older's 21 reads 10.5 and the newer's 21 reads 10.71, 2.04 per cent apart, its close as
    // traded 21.5 against 21. The older's 2026-08-31 falls inside the newer's span from 2026-08-28 and the newer lacks it.
    // BBB, which the store holds no session of, closes at 50 and 52 in the older and 25 and 26 in the newer, a median
    // ratio of 2, so its two sessions read alike. DDD only the older holds; EEE only the newer. Of the older's three
    // prints, AAA's of 2026-09-02 falls inside AAA's newer span and no newer pull holds it; AAA's of 2026-08-20 and BBB's
    // of 2026-07-15 fall outside their newer spans.
    // see: A pull keeps its whole span beside an earlier pull's rows, and every reader reads the newest pull holding what it reads
    [Fact]
    public async Task TheComparisonReadsEverySharedSessionAtTheStoresScaleAndNamesWhatTheNewerPullsLack()
    {
        using var store = Seeded();

        store.Execute(@"
            INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES
                ('AAA', '2026-08-31', '20', '20', '20', '20', '20', 1, 'history-pull-20261001T000000Z'),
                ('AAA', '2026-09-01', '20', '20', '20', '20', '20', 1, 'history-pull-20261001T000000Z'),
                ('AAA', '2026-09-02', '21', '21', '21', '21', '21', 1, 'history-pull-20261001T000000Z'),
                ('AAA', '2026-09-03', '21', '21', '21', '21', '21', 1, 'history-pull-20261001T000000Z'),
                ('BBB', '2026-07-01', '50', '50', '50', '50', '50', 1, 'history-pull-20261001T000000Z'),
                ('BBB', '2026-07-02', '52', '52', '52', '52', '52', 1, 'history-pull-20261001T000000Z'),
                ('DDD', '2026-06-01', '5', '5', '5', '5', '5', 1, 'history-pull-20261001T000000Z'),
                ('AAA', '2026-08-28', '19.6', '19.6', '19.6', '19.6', '19.6', 1, 'history-pull-20261025T000000Z'),
                ('AAA', '2026-09-01', '19.6', '19.6', '19.6', '19.6', '20', 1, 'history-pull-20261025T000000Z'),
                ('AAA', '2026-09-02', '21', '21', '21', '21', '21.5', 1, 'history-pull-20261025T000000Z'),
                ('AAA', '2026-09-03', '20.58', '20.58', '20.58', '20.58', '21', 1, 'history-pull-20261025T000000Z'),
                ('BBB', '2026-07-01', '25', '25', '25', '25', '50', 1, 'history-pull-20261025T000000Z'),
                ('BBB', '2026-07-02', '26', '26', '26', '26', '52', 1, 'history-pull-20261025T000000Z'),
                ('EEE', '2015-10-01', '7', '7', '7', '7', '7', 1, 'history-pull-20261025T000000Z');
            INSERT INTO pulled_earnings (ticker, event_date, timing, pull) VALUES
                ('AAA', '2026-08-20', 'after', 'history-pull-20261001T000000Z'),
                ('AAA', '2026-09-02', 'after', 'history-pull-20261001T000000Z'),
                ('BBB', '2026-07-15', 'before', 'history-pull-20261001T000000Z');");

        var held = Rows(store, "SELECT COUNT(*) FROM pulled_bar UNION ALL SELECT COUNT(*) FROM pulled_earnings UNION ALL SELECT COUNT(*) FROM run_log;");
        var compared = await PullComparison.CompareAsync(store.DatabaseFile, new DateOnly(2026, 10, 25));

        Assert.Equal((3, 3), (compared.OlderStocks, compared.NewerStocks));
        Assert.Equal(["DDD"], compared.NotPulledAgain);
        Assert.Equal((5, 3, 1, 1, 1), (compared.Shared, compared.AtTheStoreScale, compared.ApartByACent, compared.ApartByOnePerCent, compared.TradedApart));
        Assert.Equal(["AAA 2026-09-02"], compared.Largest.Select(line => line[..14]));
        Assert.Equal(1, compared.Missing);
        Assert.Equal(["AAA 1 session(s), the first 2026-08-31"], compared.MissingNamed);
        Assert.Equal((3, 1), (compared.OlderPrints, compared.PrintsMissing));
        Assert.StartsWith("compared the pulls made from 2026-10-25 with those made before it: the older hold 3 stock(s) and the newer 3; 1 the older hold and no newer pull does: DDD", PullComparison.Lines(compared, new DateOnly(2026, 10, 25))[0], StringComparison.Ordinal);

        // It writes nothing.
        Assert.Equal(["14", "3"], held.Take(2));
        Assert.Equal(held, Rows(store, "SELECT COUNT(*) FROM pulled_bar UNION ALL SELECT COUNT(*) FROM pulled_earnings UNION ALL SELECT COUNT(*) FROM run_log;"));
    }

    [Fact]
    public async Task APullFromTonightOrLaterAnUnknownPullAndAMissingDateAreEachRefusedWithNothingAskedOrWritten()
    {
        using var store = Seeded();

        var bars = new ConstructedBars(new Dictionary<string, IReadOnlyList<DateOnly>> { ["AAA"] = Sessions(From, Tonight) });
        var prints = new ConstructedPrints(Prints);

        await Assert.ThrowsAsync<ArgumentException>(() => new HistoryPull(bars, prints, Clock(), store.DatabaseFile).PullAsync(Index, Tonight, "history-pull-late"));

        Assert.Equal((0, 0), (bars.Requests, prints.Requests));
        Assert.Equal(["0|0|0"], Rows(store, "SELECT (SELECT COUNT(*) FROM pulled_bar), (SELECT COUNT(*) FROM pulled_earnings), (SELECT COUNT(*) FROM run_log);"));

        // The verb a person runs, over the same refusals. A purge never asks for the feeds, so it needs
        // no key and reaches no provider.
        var asked = 0;

        NightFeeds Feeds()
        {
            asked++;

            return NightFeeds.FromFixture(Path.Combine(Repository.Root, "fixtures", "membership-2026-09-05")) with { Historical = bars, Calendar = prints };
        }

        async Task<(int Code, string Output, string Error)> Verb(params string[] args)
        {
            var output = new StringWriter();
            var error = new StringWriter();
            var code = await HistoryPull.RunAsync(["history-pull", .. args], Feeds, Clock(), store.DatabaseFile, output, error);

            return (code, output.ToString(), error.ToString());
        }

        var none = await Verb();

        Assert.Equal(2, none.Code);
        Assert.Contains("'--from <yyyy-MM-dd>'", none.Error, StringComparison.Ordinal);

        var late = await Verb("--from", Day(Tonight));

        Assert.Equal(1, late.Code);
        Assert.Contains("2026-09-04 is not before it", late.Error, StringComparison.Ordinal);

        var unknown = await Verb("--purge", "history-pull-none");

        Assert.Equal(1, unknown.Code);
        Assert.Contains("No pulled row carries the pull 'history-pull-none'", unknown.Error, StringComparison.Ordinal);

        Assert.Equal(1, asked);
        Assert.Equal((0, 0), (bars.Requests, prints.Requests));
        Assert.Equal(["0|0|0"], Rows(store, "SELECT (SELECT COUNT(*) FROM pulled_bar), (SELECT COUNT(*) FROM pulled_earnings), (SELECT COUNT(*) FROM run_log);"));

        // And a pull through the verb prints its run id first, then what it did: the feed answers AAA
        // alone of the three names the index held over the span.
        var pulled = await Verb("--from", Day(From));

        Assert.Equal(0, pulled.Code);
        Assert.Equal(2, asked);
        Assert.StartsWith("pull " + HistoryPull.RunPrefix, pulled.Output, StringComparison.Ordinal);
        Assert.Contains($"1 of 3 name(s) answered, {SessionsInTheSpan} bar(s) and 3 earnings print(s) stored", pulled.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCalendarIsAskedForEachMonthTheSpanTouchesCutToTheSpanAtBothEnds()
    {
        Assert.Equal(
            [(new DateOnly(2025, 12, 15), new DateOnly(2025, 12, 31)), (new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)), (new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 3))],
            HistoryPull.MonthsOf(new DateOnly(2025, 12, 15), new DateOnly(2026, 2, 3)));

        Assert.Equal([(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28))], HistoryPull.MonthsOf(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28)));
        Assert.Equal([(new DateOnly(2026, 2, 27), new DateOnly(2026, 2, 27))], HistoryPull.MonthsOf(new DateOnly(2026, 2, 27), new DateOnly(2026, 2, 27)));
    }

    // The ruling's own claim, asserted by behaviour: a night run over a store already holding pulled
    // history computes what it computes over a store holding none, but the chart's averages, each name's
    // typical earnings move and its long view, the figures the night reads through the pulled history for
    // the name page alone. The pulled rows are built to move everything a reader of them would compute: the
    // years before the fixture's at a price of one, every session of its year again at a price no name
    // trades at, and a print on every tenth weekday. The two stores are compared table by table, every
    // table a night writes and the run log's rows aside, the three page tables read from the hostile pull
    // in the one and from none in the other. The year's return less its last month and its strength, which read the
    // sessions before a short year from the pull, are set aside in the readings and the setups' columns and shown to read
    // it.
    // see: The history pulled before the store's year sits apart from its bars under the pull that wrote it, read for the name and chart pages' figures alone and removed whole by that pull
    // see: The year's return less its last month reads the sessions before a short year from the pulled history on every index
    [Fact]
    public async Task ANightOverAStoreHoldingPulledHistoryComputesExactlyWhatItComputesWithoutIt()
    {
        var tickers = Directory
            .GetFiles(Path.Combine(Repository.Root, "fixtures", "membership-2026-09-05"), "bars-*.json")
            .Select(path => Path.GetFileNameWithoutExtension(path)["bars-".Length..])
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(tickers.Length >= 4, $"The fixture captures {tickers.Length} names' bars, expected at least 4.");

        void Hostile(TemporaryStore store)
        {
            foreach (var ticker in tickers)
            {
                store.Execute($@"
                    WITH RECURSIVE day(d) AS (SELECT '2024-01-02' UNION ALL SELECT date(d, '+1 day') FROM day WHERE d < '2026-09-08')
                    INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull)
                    SELECT '{ticker}', d,
                           CASE WHEN d < '2025-09-04' THEN '1' ELSE '99999' END,
                           CASE WHEN d < '2025-09-04' THEN '1.5' ELSE '99999.5' END,
                           CASE WHEN d < '2025-09-04' THEN '0.5' ELSE '99998.5' END,
                           CASE WHEN d < '2025-09-04' THEN '1' ELSE '99999' END,
                           '1', 999999999, 'history-pull-hostile'
                    FROM day WHERE strftime('%w', d) NOT IN ('0', '6');

                    WITH RECURSIVE day(d, n) AS (SELECT '2024-01-02', 0 UNION ALL SELECT date(d, '+1 day'), n + 1 FROM day WHERE d < '2026-09-08')
                    INSERT INTO pulled_earnings (ticker, event_date, timing, pull)
                    SELECT '{ticker}', d, 'before', 'history-pull-hostile' FROM day WHERE n % 10 = 0 AND strftime('%w', d) NOT IN ('0', '6');

                    INSERT INTO pulled_company (ticker, cik, sector, industry_group, industry, sub_industry, delisted_on, pull)
                    VALUES ('{ticker}', '9999999999', 'Utilities', 'Utilities', 'Water Utilities', 'Water Utilities', '2025-01-02', 'history-pull-hostile');

                    INSERT INTO pulled_shares (ticker, period_end, filing_date, shares, basis_session, pull)
                    VALUES ('{ticker}', '2026-06-30', '2026-07-31', '1', '2026-09-08', 'history-pull-hostile');

                    INSERT INTO pulled_split (ticker, ex_date, new_shares, old_shares, pull)
                    VALUES ('{ticker}', '2026-09-01', '100', '1', 'history-pull-hostile');

                    INSERT INTO pulled_revenue (cik, concept, period_start, period_end, accession, dollars, filed, form, pull)
                    VALUES ('9999999999', 'Revenues', '2026-04-01', '2026-06-30', 'hostile-{ticker}', '1', '2026-07-31', '10-Q', 'history-pull-hostile');

                    INSERT INTO pulled_member (index_code, ticker, exchange, name, sector, industry, pull)
                    VALUES ('MID', '{ticker}', 'US', 'Hostile', 'Utilities', 'Water Utilities', 'history-pull-hostile');

                    INSERT INTO pulled_income (ticker, period_end, filing_date, net_income, operating_income, interest_expense, pull)
                    VALUES ('{ticker}', '2026-06-30', '2026-07-31', '-99999999', '-99999999', '99999999', 'history-pull-hostile');

                    INSERT INTO pulled_snapshot (index_code, period, accession, filed, holdings, equity, pull)
                    VALUES ('SML', '2026-06-30', 'hostile-{ticker}', '2026-08-27', 1, 1, 'history-pull-hostile')
                    ON CONFLICT (index_code, period) DO NOTHING;

                    INSERT INTO pulled_holding (index_code, period, holding, name, cusip, isin, ticker, matched_by, pull)
                    VALUES ('SML', '2026-06-30', 'hostile-{ticker}', 'Hostile', NULL, NULL, '{ticker}', 'name', 'history-pull-hostile');");
            }

            store.Execute(@"
                INSERT INTO pulled_surprise (ticker, event_date, timing, eps_actual, eps_estimate, surprise_percent, pull)
                SELECT ticker, '2026-09-01', 'before', '99', '1', 9800, 'history-pull-hostile' FROM pulled_company;

                WITH RECURSIVE day(d) AS (SELECT '2024-01-02' UNION ALL SELECT date(d, '+1 day') FROM day WHERE d < '2026-09-08')
                INSERT INTO pulled_market_bar (series, session_date, open, high, low, close, pull)
                SELECT series, d, '1', '1', '1', '1', 'history-pull-hostile' FROM day, (SELECT 'GSPC' AS series UNION ALL SELECT 'VIX' UNION ALL SELECT 'XLK')
                WHERE strftime('%w', d) NOT IN ('0', '6');");
        }

        var (plain, plainCode, _, _) = await FixtureReplay.NightAsync();
        var (pulled, pulledCode, _, _) = await FixtureReplay.NightAsync(before: Hostile);

        using (plain)
        using (pulled)
        {
            Assert.Equal(plainCode, pulledCode);

            var held = Rows(pulled, "SELECT COUNT(*) FROM pulled_bar;");

            Assert.True(int.Parse(held[0], CultureInfo.InvariantCulture) > tickers.Length * 600, $"The hostile store holds {held[0]} pulled bars, expected more than {tickers.Length * 600}.");

            var tables = Rows(plain, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'pulled\\_%' ESCAPE '\\' AND name NOT IN ('run_log', 'sqlite_sequence') ORDER BY name;");

            // Every one of the twelve pulled tables holds hostile rows, so no night can read one and compute the same.
            Assert.All(
                ["pulled_bar", "pulled_earnings", "pulled_surprise", "pulled_market_bar", "pulled_company", "pulled_shares", "pulled_split", "pulled_revenue", "pulled_member", "pulled_income", "pulled_snapshot", "pulled_holding"],
                table => Assert.True(int.Parse(Rows(pulled, $"SELECT COUNT(*) FROM {table};")[0], CultureInfo.InvariantCulture) > 0, $"The hostile store holds no row in {table}."));
            Assert.Equal(12, Rows(pulled, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name LIKE 'pulled\\_%' ESCAPE '\\';").Select(count => int.Parse(count, CultureInfo.InvariantCulture)).Single());

            Assert.True(tables.Count >= 30, $"Compared {tables.Count} tables, expected at least 30.");
            Assert.True(
                int.Parse(Rows(plain, "SELECT COUNT(*) FROM level;")[0], CultureInfo.InvariantCulture) > 0,
                "The fixture night stored no band, so a comparison of bands would pass on nothing.");

            string[] pageTables = ["chart_average", "chart_check", "earnings_move", "entry_reading", "long_view"];
            string[] readingTables = ["ledger_reading", "session_reading"];
            int[] yearBefore = [Core.Ledger.LedgerReadings.IndexOf("return_twelve_less_one"), Core.Ledger.LedgerReadings.IndexOf("strength_twelve_less_one")];

            string Aside(string row) => string.Join("|", row.Split('|').Select(part => part.StartsWith('[')
                ? Worker.Ledger.SetupLedger.ReadingsText([.. System.Text.Json.JsonSerializer.Deserialize<double?[]>(part)!.Select((reading, at) => yearBefore.Contains(at) ? null : reading)])
                : part));

            string[] yearBeforeColumns = ["return_twelve_less_one", "strength_twelve_less_one"];

            foreach (var table in tables.Where(table => !pageTables.Contains(table)))
            {
                var sql = $"SELECT {string.Join(", ", Rows(plain, $"SELECT name FROM pragma_table_info('{table}') ORDER BY cid;").Where(column => !yearBeforeColumns.Contains(column)))} FROM {table};";
                IEnumerable<string> Written(TemporaryStore store) => readingTables.Contains(table) ? Rows(store, sql).Select(Aside) : Rows(store, sql);

                Assert.True(
                    Written(plain).Order(StringComparer.Ordinal).SequenceEqual(Written(pulled).Order(StringComparer.Ordinal)),
                    $"The night over the store holding pulled history wrote {table} differently.");
            }

            // The year's return less its last month, the two readings set aside, reads the hostile pull before the fixture's
            // short year on the one store and nothing before it on the other.
            IReadOnlyList<string> TwelveLessOne(TemporaryStore store) =>
                [.. Rows(store, "SELECT readings FROM ledger_reading ORDER BY index_code, session_date, ticker;")
                    .Select(text => System.Text.Json.JsonSerializer.Deserialize<double?[]>(text)![yearBefore[0]]?.ToString("R", CultureInfo.InvariantCulture) ?? "null")];

            Assert.NotEqual(TwelveLessOne(plain), TwelveLessOne(pulled));

            // The chart's averages, the one table set aside, read the hostile pull on the one store and no pull on the
            // other, three averages a name on each.
            const string Averages = "SELECT ticker || '|' || name || '|' || COALESCE(pull, '') || '|' || COALESCE(reason, '') FROM chart_average ORDER BY ticker, name;";

            Assert.Equal(
                [.. tickers.SelectMany(ticker => ChartAverager.Averages.Order(StringComparer.Ordinal).Select(name => $"{ticker}|{name}||{ChartAverager.NoPull}"))],
                Rows(plain, Averages));
            Assert.All(Rows(pulled, Averages), row => Assert.Contains("|history-pull-hostile|", row, StringComparison.Ordinal));
            Assert.Equal(tickers.Length * ChartAverager.Averages.Count, Rows(pulled, Averages).Count);

            // The typical earnings moves and the long views the same: read over the stored year alone on the one store
            // and through the hostile pull on the other, a row of each a name.
            foreach (var table in new[] { "earnings_move", "long_view" })
            {
                var read = $"SELECT ticker || '|' || COALESCE(pull, '') || '|' || COALESCE(reason, '') FROM {table} ORDER BY ticker;";

                Assert.Equal([.. tickers.Select(ticker => $"{ticker}||{ChartAverager.NoPull}")], Rows(plain, read));
                Assert.Equal([.. tickers.Select(ticker => $"{ticker}|history-pull-hostile|")], Rows(pulled, read));
            }

            // And the night left the pulled rows as it found them.
            Assert.Equal(held, Rows(pulled, "SELECT COUNT(*) FROM pulled_bar;"));

            // The pages read nothing else of them: with the three page tables set aside on both stores, each name's page,
            // its chart among it, and tonight's list and the universe drawn over the two stores are the same pages.
            foreach (var table in pageTables)
            {
                plain.Execute($"DELETE FROM {table};");
                pulled.Execute($"DELETE FROM {table};");
            }

            // And the two readings that read the pull, cleared on both stores in the setups and in the readings.
            foreach (var store in new[] { plain, pulled })
            {
                store.Execute($"UPDATE setup SET {string.Join(", ", yearBeforeColumns.Select(column => column + " = NULL"))};");

                foreach (var table in readingTables)
                {
                    store.Execute($"UPDATE {table} SET readings = json_set(readings, {string.Join(", ", yearBefore.Select(at => $"'$[{at}]', NULL"))}) WHERE readings IS NOT NULL;");
                }
            }

            using var plainHost = new Reading.ReadSurface.Host(plain.Root);
            using var pulledHost = new Reading.ReadSurface.Host(pulled.Root);
            using var plainClient = plainHost.CreateClient();
            using var pulledClient = pulledHost.CreateClient();

            string[] routes = ["/screens/tonight", "/screens/universe", .. tickers.Select(ticker => $"/screens/name/{ticker}")];

            foreach (var route in routes)
            {
                var drawn = await plainClient.GetStringAsync(route);

                Assert.True(drawn.Length > 1000, $"{route} drew {drawn.Length} characters, too few to compare.");
                Assert.True(drawn == await pulledClient.GetStringAsync(route), $"{route} draws differently over the store holding pulled history.");
            }
        }
    }

    // What no night reads, no shipped source but the pull and the one measurement that reads it names: the
    // history pull, the migration that creates its two tables and the sweep's history, which reads them by
    // hand and never from a night, are the only files outside the suite that name either table or its store,
    // so no stage, score, record or page can read them without this failing first.
    // see: The bar store holds one year for every night's work, and the history pulled beside it is read by measurements and the name and chart pages' figures alone
    [Fact]
    public void NoShippedSourceButThePullAndItsMigrationNamesThePulledTables()
    {
        var naming = new System.Text.RegularExpressions.Regex(@"pulled_(bar|earnings|surprise|market_bar|company|shares|split|revenue|member)\b|Store\.Pulled(Bar|Earnings|Surprise|MarketBar|Company|Shares|Split|Revenue|Member)\b");

        var files = Repository.SourceFiles()
            .Where(file => !file.Contains(Path.DirectorySeparatorChar + "EquityBrief.Tests" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .ToArray();

        Assert.True(files.Length > 100, $"Read {files.Length} shipped source files, expected more than 100.");

        var found = files
            .Where(file => naming.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(Repository.Root, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal)
            .ToArray();

        // The rule recorder declares the pulled tables its replay reads through the sweep's history, by hand and never on
        // the night; the setup ledger reads the pulled market series and companies in its history build, by hand, and on
        // the night the night's own tables; and the filings refresher reads the pulled companies' filers in its whole
        // refresh by hand, and on the night the night's own companies; and the walk-forward tester declares the pulled
        // tables its procedures read through the sweep's history, by hand and never on the night. The chart averager and
        // the page history reader are the readers on the night, of the pulled bars and the pulled earnings, for figures
        // only the name and chart pages draw; and from 19.11 the read API declares the pulled bars and reads one stock's
        // when the chart page draws a weekly or monthly chart, never on a night; and from 19.13 the insiders' trades read
        // the pulled companies' filers when their history reads the SEC's data sets, by hand, and on the night the filers
        // the refresh hands them; and from 20.2 the release fetch reads the pulled companies' filers when its history
        // fetches the ledger's results releases, by hand, and in the local run's slots the night's own companies' alone;
        // and from 20.3 the local run reads the tickers the pulled companies hold for a release's filer, so the anonymiser
        // removes every ticker the filer has listed under from the text it reads, in its slots, its history read and its
        // probes and never on a night, and its samples read the pulled companies' filers to place a release under an
        // index; and the release accuracy report reads the pulled companies' filers and the pulled surprises by hand. And
        // on a night whose store's year holds fewer sessions than they read, the index families read the pulled bars
        // before the year for the S&P 400's and 600's breakout's year's high and their heavyweights' closes, the rule
        // cards for the forming list's high, the S&P 500's heavyweights' book for its closes, and the read API whether the
        // pull reaches before the year for the books' next rebalance; and the member readings the same for each member's
        // year's high, which a breakout rule's checks read through the index families' read. And from the 20.3 correction
        // of 2026-10-22 the local run's pin reads when each such ticker of a release's filer was first stored, the pull's
        // start for a pulled company's, as it carries a reading version's readings, by hand and never on a night. And from
        // the 22.11 ruling the pull's comparison reads the pulled bars and prints of two pulls by hand, writing nothing. And
        // from 21.14 the drift surprises check counts the pulled surprises the history reads, by hand, writing nothing. And
        // from 22.44 the entry check's measurement reads the pulled surprises for each release's beat, by hand, writing nothing.
        // And from 23.1 the data check reads every stock's pulled bars and splits by hand, writing its own table alone. And
        // from 23.9 the sector splits read the pulled companies' filed sectors by hand, writing nothing. And from the 23.8
        // correction of the drift's checks the plan point test reads the pulled companies' filers and the pulled revenue for
        // the drift's sales check by hand, writing nothing. And from the operator's order of 2026-11-14 every step placing a
        // take-profit reads one stock's highs and lows from the newest pull holding its first stored session for the prices
        // it turned down at, on the night: the cards, the dip, the family recorder, the two books and Fundamentals, the
        // plan's order and the match check. And from the operator's answer of 2026-11-17 the night's share check, the
        // fundamental scorer's and the Improving family's, reads the pulled splits' days for the steps in its closes it takes
        // for a split, and the Run page lists them. And from 24.11 the split causes verb reads the pulled splits beside the
        // other two tables by hand, writing nothing. And from 24.38 the recipe desk reads the pulled companies' filed industries
        // for a recipe reading a stock's industry as it stood, by hand, writing its own table alone, and a night whose standing
        // rules name such a recipe in what they also require reads them through the same reader. And the verdict sums read the
        // pulled companies' filed sectors outside the night, as the sector splits read them, writing their own tables alone. And
        // the take-profit paper step reads one stock's pulled bars for its beta on the night that listed it, for a paper version
        // whose trailing price widens on a rough day alone, writing that version's own trades and deciding nothing. And the read
        // before a buy reads the pulled companies' filers for a stock's number at the SEC and the tickers its filer has listed
        // under, on its mornings and by hand and never on a night, writing its own tables alone, and their industries, so an
        // order is read by its industry's news too. And the account filler reads one
        // stock's pulled bars on the night for the prices it turned down at, as every step placing a take-profit does, for a
        // book's order its account bought on a later morning than its strategy did. And the shared account test reads the
        // pulled bars and the pulled companies' filed sectors for an index's past picks, by hand, writing nothing to the store.
        // And the news study declares the pulled companies, whose filed industries place a trade's stock, by hand, writing its
        // own tables alone.
        // see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
        // see: The same-sector comparison buys the same plan on the index's other stocks of the pick's sector that night
        // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
        // see: A split is read only where a split table holds it and the closes step by it, and a step no table holds is listed and never read
        Assert.Equal(["src/EquityBrief.Api/Reading/ReadApi.Chart.cs", "src/EquityBrief.Api/Reading/ReadApi.cs", "src/EquityBrief.Data/Migrations/SchemaMigrations.cs", "src/EquityBrief.Worker/Bars/HistoryPull.SplitCarry.cs", "src/EquityBrief.Worker/Bars/HistoryPull.cs", "src/EquityBrief.Worker/Bars/PullComparison.cs", "src/EquityBrief.Worker/Bars/SplitDays.cs", "src/EquityBrief.Worker/Cards/DecisionCards.cs", "src/EquityBrief.Worker/Cards/RuleCards.cs", "src/EquityBrief.Worker/Cards/RuleRecorder.cs", "src/EquityBrief.Worker/Charts/ChartChecker.cs", "src/EquityBrief.Worker/Dips/DipFamily.cs", "src/EquityBrief.Worker/EntryCheck/EntryReader.cs", "src/EquityBrief.Worker/Families/DriftSurprises.cs", "src/EquityBrief.Worker/Families/FamilyRecorder.cs", "src/EquityBrief.Worker/Families/HeavyweightBook.cs", "src/EquityBrief.Worker/Fills/AccountFiller.cs", "src/EquityBrief.Worker/Fundamentals/FundamentalScorer.cs", "src/EquityBrief.Worker/History/DataChecker.cs", "src/EquityBrief.Worker/History/LongFactPull.cs", "src/EquityBrief.Worker/History/LongFirstYearReader.cs", "src/EquityBrief.Worker/History/LongHistoryReader.cs", "src/EquityBrief.Worker/History/LongPricePull.cs", "src/EquityBrief.Worker/History/SectorSplitsReader.cs", "src/EquityBrief.Worker/History/SplitCausesRun.cs", "src/EquityBrief.Worker/Improving/ImprovingFamily.cs", "src/EquityBrief.Worker/Indicators/ChartAverager.cs", "src/EquityBrief.Worker/Indices/IndexFamilies.cs", "src/EquityBrief.Worker/Insiders/InsiderTrades.cs", "src/EquityBrief.Worker/Ledger/FilingsRefresher.cs", "src/EquityBrief.Worker/Ledger/SetupLedger.EntryCheck.cs", "src/EquityBrief.Worker/Ledger/SetupLedger.cs", "src/EquityBrief.Worker/Local/LocalRun.Carry.cs", "src/EquityBrief.Worker/Local/LocalRun.Probes.cs", "src/EquityBrief.Worker/Local/LocalRun.Reading.cs", "src/EquityBrief.Worker/Local/LocalRun.cs", "src/EquityBrief.Worker/Local/ReleaseAccuracy.cs", "src/EquityBrief.Worker/Local/ReleaseFetch.cs", "src/EquityBrief.Worker/Loop/MatchCheck.cs", "src/EquityBrief.Worker/Loop/PlanPointTest.cs", "src/EquityBrief.Worker/Loop/PlanTrades.cs", "src/EquityBrief.Worker/Loop/RecipeDesk.cs", "src/EquityBrief.Worker/Loop/RecipeNight.cs", "src/EquityBrief.Worker/Loop/WalkForwardTester.cs", "src/EquityBrief.Worker/Members/MemberReader.cs", "src/EquityBrief.Worker/Moves/PageHistoryReader.cs", "src/EquityBrief.Worker/News/TradeNewsStudy.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Fetch.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Industry.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Model.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.cs", "src/EquityBrief.Worker/Paper/TakeProfitPaper.cs", "src/EquityBrief.Worker/Quality/QualityFamily.cs", "src/EquityBrief.Worker/SharedAccounts/SharedAccountTest.cs", "src/EquityBrief.Worker/Sweep/SweepHistory.cs", "src/EquityBrief.Worker/Verdicts/VerdictSectors.cs", "src/EquityBrief.Worker/Verdicts/VerdictSums.cs"], found);

        // The reader is shown to find what it looks for: a query, a declaration of either store, and not a
        // word that only begins the same way.
        Assert.Matches(naming, "SELECT close FROM pulled_bar WHERE ticker = $ticker;");
        Assert.Matches(naming, "new StoreTouch(Store.PulledEarnings, Touch.Read)");
        Assert.Matches(naming, "SELECT surprise_percent FROM pulled_surprise;");
        Assert.Matches(naming, "SELECT close FROM pulled_market_bar WHERE series = 'VIX';");
        Assert.Matches(naming, "new StoreTouch(Store.PulledMarketBar, Touch.Read)");
        Assert.Matches(naming, "SELECT sector FROM pulled_company WHERE ticker = $ticker;");
        Assert.Matches(naming, "SELECT shares FROM pulled_shares WHERE ticker = $ticker;");
        Assert.Matches(naming, "SELECT new_shares FROM pulled_split;");
        Assert.Matches(naming, "SELECT dollars FROM pulled_revenue WHERE cik = $cik;");
        Assert.Matches(naming, "new StoreTouch(Store.PulledRevenue, Touch.Read)");
        Assert.Matches(naming, "SELECT DISTINCT ticker FROM pulled_member ORDER BY ticker;");
        Assert.Matches(naming, "new StoreTouch(Store.PulledMember, Touch.Read)");
        Assert.DoesNotMatch(naming, "var pulled_barrier = 1; Store.PulledBarrier");
        Assert.DoesNotMatch(naming, "var pulled_companyish = 1; Store.PulledSharesOut");
    }

    // The surprise pull: the calendar asked once a calendar month of the span, each print of a held name stored
    // with the figures as filed and the provider's surprise where the answer carries an estimate and an actual,
    // marked by its pull, removed whole with it, and refused for a date on or after tonight.
    // see: The surprises pulled before the store's year sit beside the pulled prints and are read by no night
    [Fact]
    public async Task ASurprisePullStoresEachHeldNamesPrintsWithTheSurpriseAsFiledAndAPurgeRemovesThemWithThePull()
    {
        using var store = Seeded();

        var prints = new ConstructedPrints(
        [
            new("AAA", new DateOnly(2026, 7, 30), EventTiming.After, new DateOnly(2026, 6, 30), "1.20", "1.32", "10"),
            new("AAA", new DateOnly(2026, 8, 20), EventTiming.Unstated, null, "0.50", "0.45", "-10"),
            // A print with an estimate and no actual has not happened, and one with neither carries no surprise.
            new("BBB", new DateOnly(2026, 8, 5), EventTiming.Before, null, "2.00", null, null),
            new("CCC", new DateOnly(2026, 8, 25), EventTiming.After, null, null, null, null),
            new("ZZZ", new DateOnly(2026, 7, 15), EventTiming.Before, null, "1", "2", "100"),
        ]);
        var pull = new HistoryPull(new ConstructedBars(new Dictionary<string, IReadOnlyList<DateOnly>>()), prints, Clock(), store.DatabaseFile);
        var outcome = await pull.PullSurprisesAsync(Index, From, "history-pull-surprises");

        Assert.Equal(["2026-07-01 2026-07-31", "2026-08-01 2026-08-31", "2026-09-01 2026-09-04"], prints.Windows);
        Assert.Equal((3, 3, 4, 2, 4, 3), (outcome.Names, outcome.Months, outcome.Prints, outcome.WithASurprise, outcome.Written, outcome.Requests));
        Assert.Equal(
            ["AAA|2026-07-30|after|1.32|1.20|10|history-pull-surprises", "AAA|2026-08-20|unstated|0.45|0.50|-10|history-pull-surprises", "BBB|2026-08-05|before|null|2.00|null|history-pull-surprises", "CCC|2026-08-25|after|null|null|null|history-pull-surprises"],
            Rows(store, "SELECT ticker, event_date, timing, eps_actual, eps_estimate, surprise_percent, pull FROM pulled_surprise ORDER BY ticker, event_date;"));
        Assert.Equal(["history-pull-surprises|ok|4|3"], Rows(store, "SELECT stage, outcome, rows_written, network_requests FROM run_log WHERE run_id = 'history-pull-surprises';"));

        // A second pull adds only the prints no earlier pull holds.
        var again = await pull.PullSurprisesAsync(Index, From, "history-pull-surprises-again");

        Assert.Equal(0, again.Written);
        Assert.Equal(["history-pull-surprises"], Rows(store, "SELECT DISTINCT pull FROM pulled_surprise;"));

        // The provider's surprise is read as the statistic it is, and none without an estimate and an actual.
        Assert.Equal(10, HistoryPull.SurprisePercent(new CalendarEvent("AAA", new DateOnly(2026, 7, 30), EventTiming.After, null, "1.20", "1.32", "10")));
        Assert.Null(HistoryPull.SurprisePercent(new CalendarEvent("AAA", new DateOnly(2026, 7, 30), EventTiming.After, null, null, "1.32", "10")));
        Assert.Null(HistoryPull.SurprisePercent(new CalendarEvent("AAA", new DateOnly(2026, 7, 30), EventTiming.After, null, "1.20", "1.32", null)));

        // A purge removes the pull's surprises with its bars and prints, and says how many.
        var purged = await HistoryPull.PurgeAsync(Clock(), store.DatabaseFile, "history-pull-surprises", "history-purge-surprises");

        Assert.Equal((0, 0, 4), (purged.Bars, purged.Earnings, purged.Surprises));
        Assert.Empty(Rows(store, "SELECT * FROM pulled_surprise;"));

        // A date on or after tonight is refused before any request: the two pulls' six requests stand.
        await Assert.ThrowsAsync<ArgumentException>(() => pull.PullSurprisesAsync(Index, Tonight, "history-pull-refused"));
        Assert.Equal(6, prints.Requests);
    }

    // The market pull: the index and the VIX asked for once each over the span, every session stored as sent
    // and marked by its pull, removed whole by its purge, refused before any request for a date on or after
    // tonight, and a series the provider refuses storing nothing and failing the command.
    // see: The index's and the VIX's daily series are pulled beside the pulled bars, marked by their pull and read by no night
    [Fact]
    public async Task AMarketPullAsksForTheIndexAndTheVixOnceEachAndStoresEverySessionMarkedByItsRunAndNothingElse()
    {
        using var store = Seeded();

        var market = new ConstructedSeries(new Dictionary<string, IReadOnlyList<DateOnly>>
        {
            ["GSPC"] = Sessions(From, Tonight),
            ["VIX"] = Sessions(From, Tonight),
        });
        var barsBefore = Rows(store, "SELECT * FROM bar ORDER BY ticker, session_date;");

        var outcome = await HistoryPull.PullMarketAsync(market, Clock(), store.DatabaseFile, From, "history-pull-market");

        // One request a series over the whole span, the index first.
        Assert.Equal(["GSPC 2026-07-01 2026-09-04", "VIX 2026-07-01 2026-09-04"], market.Asked);
        Assert.Equal((2, 2 * SessionsInTheSpan, 0), (outcome.Requests, outcome.Written, outcome.Refused.Count));
        Assert.Equal(
            [new MarketSeriesStored("GSPC", SessionsInTheSpan, From, Tonight), new MarketSeriesStored("VIX", SessionsInTheSpan, From, Tonight)],
            outcome.Stored);

        // Each session as sent: the first and the last of each series, the 47th being the 46th after the first.
        Assert.Equal(
            [
                "GSPC|2026-07-01|6000|6002|5998|6001|history-pull-market",
                "GSPC|2026-09-04|6046|6048|6044|6047|history-pull-market",
                "VIX|2026-07-01|15.25|17.25|13.25|16.25|history-pull-market",
                "VIX|2026-09-04|61.25|63.25|59.25|62.25|history-pull-market",
            ],
            Rows(store, "SELECT series, session_date, open, high, low, close, pull FROM pulled_market_bar WHERE session_date IN ('2026-07-01', '2026-09-04') ORDER BY series, session_date;"));
        Assert.Equal([$"GSPC|{SessionsInTheSpan}", $"VIX|{SessionsInTheSpan}"], Rows(store, "SELECT series, COUNT(*) FROM pulled_market_bar GROUP BY series ORDER BY series;"));

        // Its own row on the run log, and no other table moved.
        Assert.Equal(
            [$"history-pull-market|ok|{2 * SessionsInTheSpan}|2"],
            Rows(store, "SELECT stage, outcome, rows_written, network_requests FROM run_log WHERE run_id = 'history-pull-market';"));
        Assert.Equal(["0|0|0"], Rows(store, "SELECT (SELECT COUNT(*) FROM pulled_bar), (SELECT COUNT(*) FROM pulled_earnings), (SELECT COUNT(*) FROM pulled_surprise);"));
        Assert.Equal(barsBefore, Rows(store, "SELECT * FROM bar ORDER BY ticker, session_date;"));

        // A second pull adds only the sessions no pull holds, which here is none.
        var again = await HistoryPull.PullMarketAsync(market, Clock(), store.DatabaseFile, From, "history-pull-market-again");

        Assert.Equal(0, again.Written);
        Assert.Equal(["history-pull-market"], Rows(store, "SELECT DISTINCT pull FROM pulled_market_bar;"));
    }

    [Fact]
    public async Task APurgeRemovesAMarketPullsSessionsWholeSaysHowManyAndLeavesEveryOtherPullsRows()
    {
        using var store = Seeded();

        var all = Sessions(From, Tonight);
        var bars = new ConstructedBars(new Dictionary<string, IReadOnlyList<DateOnly>> { ["AAA"] = all, ["BBB"] = all, ["CCC"] = all });
        var market = new ConstructedSeries(new Dictionary<string, IReadOnlyList<DateOnly>> { ["GSPC"] = all, ["VIX"] = all });

        await new HistoryPull(bars, new ConstructedPrints(Prints), Clock(), store.DatabaseFile).PullAsync(Index, From, "history-pull-bars");
        await HistoryPull.PullMarketAsync(market, Clock(), store.DatabaseFile, From, "history-pull-market");

        var barsKept = Rows(store, "SELECT ticker, session_date, pull FROM pulled_bar ORDER BY ticker, session_date;");
        var purged = await HistoryPull.PurgeAsync(Clock(), store.DatabaseFile, "history-pull-market", "history-purge-market");

        Assert.Equal(("history-pull-market", 0, 0, 0, 2 * SessionsInTheSpan), (purged.Pull, purged.Bars, purged.Earnings, purged.Surprises, purged.MarketBars));
        Assert.Empty(Rows(store, "SELECT * FROM pulled_market_bar;"));
        Assert.Equal(barsKept, Rows(store, "SELECT ticker, session_date, pull FROM pulled_bar ORDER BY ticker, session_date;"));
        Assert.Equal(
            [$"history-purge|ok|{{\"pull\":\"history-pull-market\",\"bars\":0,\"earnings\":0,\"surprises\":0,\"market\":{2 * SessionsInTheSpan},\"companies\":0,\"counts\":0,\"splits\":0,\"revenue\":0,\"members\":0,\"income\":0,\"snapshots\":0,\"holdings\":0}}"],
            Rows(store, "SELECT stage, outcome, detail FROM run_log WHERE run_id = 'history-purge-market';"));

        // And a purge of the bars' pull leaves the market series it did not write.
        await HistoryPull.PullMarketAsync(market, Clock(), store.DatabaseFile, From, "history-pull-market-again");
        await HistoryPull.PurgeAsync(Clock(), store.DatabaseFile, "history-pull-bars", "history-purge-bars");

        Assert.Equal([$"history-pull-market-again|{2 * SessionsInTheSpan}"], Rows(store, "SELECT pull, COUNT(*) FROM pulled_market_bar GROUP BY pull;"));
    }

    [Fact]
    public async Task AMarketPullFromTonightOrLaterIsRefusedBeforeAnyRequestAndWritesNothing()
    {
        using var store = Seeded();

        var market = new ConstructedSeries(new Dictionary<string, IReadOnlyList<DateOnly>> { ["GSPC"] = Sessions(From, Tonight), ["VIX"] = Sessions(From, Tonight) });

        await Assert.ThrowsAsync<ArgumentException>(() => HistoryPull.PullMarketAsync(market, Clock(), store.DatabaseFile, Tonight, "history-pull-late"));
        await Assert.ThrowsAsync<ArgumentException>(() => HistoryPull.PullMarketAsync(market, Clock(), store.DatabaseFile, Tonight.AddDays(3), "history-pull-later"));

        // Through the verb a person runs, with the night's feeds never resolved, since a market pull asks none of them.
        var output = new StringWriter();
        var error = new StringWriter();
        var code = await HistoryPull.RunAsync(
            ["history-pull", "--market", "--from", Day(Tonight)],
            () => throw new InvalidOperationException("a market pull resolves none of the night's feeds"),
            Clock(),
            store.DatabaseFile,
            output,
            error,
            () => market);

        Assert.Equal(1, code);
        Assert.Contains("2026-09-04 is not before it", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, market.Requests);
        Assert.Equal(["0|0"], Rows(store, "SELECT (SELECT COUNT(*) FROM pulled_market_bar), (SELECT COUNT(*) FROM run_log);"));
    }

    [Fact]
    public async Task ASeriesTheProviderRefusesStoresNothingIsNamedAndTheCommandFails()
    {
        using var store = Seeded();

        var market = new ConstructedSeries(
            new Dictionary<string, IReadOnlyList<DateOnly>> { ["GSPC"] = Sessions(From, Tonight), ["VIX"] = Sessions(From, Tonight) },
            refused: ["VIX"]);
        var output = new StringWriter();
        var error = new StringWriter();

        var code = await HistoryPull.RunAsync(
            ["history-pull", "--market", "--from", Day(From), "--live"],
            () => throw new InvalidOperationException("a market pull resolves none of the night's feeds"),
            Clock(),
            store.DatabaseFile,
            output,
            error,
            () => market);

        Assert.Equal(1, code);
        Assert.Equal(["GSPC 2026-07-01 2026-09-04", "VIX 2026-07-01 2026-09-04"], market.Asked);
        Assert.Equal([$"GSPC|{SessionsInTheSpan}"], Rows(store, "SELECT series, COUNT(*) FROM pulled_market_bar GROUP BY series;"));
        Assert.StartsWith("pull " + HistoryPull.RunPrefix, output.ToString(), StringComparison.Ordinal);
        Assert.Contains("1 of 2 series answered", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("refused: VIX: the provider answered 404", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(
            [$"history-pull-market|partial|{SessionsInTheSpan}|2"],
            Rows(store, "SELECT stage, outcome, rows_written, network_requests FROM run_log WHERE stage = 'history-pull-market';"));

        // A series the provider answers with no session is refused the same way.
        var silent = new ConstructedSeries(new Dictionary<string, IReadOnlyList<DateOnly>> { ["GSPC"] = Sessions(From, Tonight) });
        var outcome = await HistoryPull.PullMarketAsync(silent, Clock(), store.DatabaseFile, From, "history-pull-market-silent");

        Assert.Equal(["VIX: the provider sent no session"], outcome.Refused);
    }

    // A series answered in a form that cannot be read, a page or an array of anything but sessions read by the
    // feeds' own reader, or not answered in time on any try, is named and stores nothing, the other series is
    // stored and the pull returns with its row partial, where any of the three ended the pull.
    // see: The index's and the VIX's daily series are pulled beside the pulled bars, marked by their pull and read by no night
    [Fact]
    public async Task ASeriesAnsweredInAFormThatCannotBeReadOrNotInTimeIsNamedAndTheOtherSeriesStored()
    {
        const string Served = """
            [
              {"date":"2026-09-02","open":6040,"high":6042,"low":6038,"close":6041,"adjusted_close":6041,"volume":0},
              {"date":"2026-09-03","open":6041,"high":6043,"low":6039,"close":6042,"adjusted_close":6042,"volume":0},
              {"date":"2026-09-04","open":6042,"high":6044,"low":6040,"close":6043,"adjusted_close":6043,"volume":0}
            ]
            """;

        var feeds = new (IMarketSeriesFeed Feed, string Said, string Run)[]
        {
            (new RecordedMarketSeriesFeed(new Dictionary<string, string> { ["GSPC"] = Served, ["VIX"] = "<html><body>Service busy</body></html>" }), "VIX: its answer could not be read: ", "history-pull-market-page"),
            (new RecordedMarketSeriesFeed(new Dictionary<string, string> { ["GSPC"] = Served, ["VIX"] = "[\"busy\"]" }), "VIX: its answer could not be read: ", "history-pull-market-array"),
            (new TimingOut("VIX", new RecordedMarketSeriesFeed(new Dictionary<string, string> { ["GSPC"] = Served })), "VIX: the provider did not answer in time on any try", "history-pull-market-slow"),
        };

        foreach (var (feed, said, run) in feeds)
        {
            using var store = Seeded();

            var outcome = await HistoryPull.PullMarketAsync(feed, Clock(), store.DatabaseFile, From, run);

            Assert.StartsWith(said, Assert.Single(outcome.Refused), StringComparison.Ordinal);
            Assert.Equal((2, 3), (outcome.Requests, outcome.Written));
            Assert.Equal(["GSPC|3"], Rows(store, "SELECT series, COUNT(*) FROM pulled_market_bar GROUP BY series;"));
            Assert.Equal(["history-pull-market|partial|3|2"], Rows(store, $"SELECT stage, outcome, rows_written, network_requests FROM run_log WHERE run_id = '{run}';"));
        }
    }

    // A market series feed timing out on every try for one series, as the provider's request does once its time
    // limit passes, and answering the others from the feed it is handed.
    sealed class TimingOut(string slow, IMarketSeriesFeed served) : IMarketSeriesFeed
    {
        public int Requests { get; private set; }

        public Task<IReadOnlyList<ProviderBar>> SeriesAsync(string name, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        {
            Requests++;

            return name == slow
                ? throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.")
                : served.SeriesAsync(name, from, to, cancellationToken);
        }
    }

    // A market series feed answering from constructed sessions, the index around 6,000 and the VIX around 15,
    // each price saying which session it is, refusing the series it is told to and recording each series asked
    // for with its span, in the order asked.
    sealed class ConstructedSeries(IReadOnlyDictionary<string, IReadOnlyList<DateOnly>> series, IReadOnlyList<string>? refused = null) : IMarketSeriesFeed
    {
        public int Requests { get; private set; }

        public List<string> Asked { get; } = [];

        public Task<IReadOnlyList<ProviderBar>> SeriesAsync(string name, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        {
            Requests++;
            Asked.Add($"{name} {Day(from)} {Day(to)}");

            if (refused?.Contains(name) == true)
            {
                throw new ProviderRefusal("the provider answered 404", transient: false);
            }

            return Task.FromResult<IReadOnlyList<ProviderBar>>(
                series.TryGetValue(name, out var sessions)
                    ? [.. sessions.Where(session => session >= from && session <= to).Select(session => Level(name, session))]
                    : []);
        }

        // The n-th session of the span opens at the series' base plus n, trades two either side and closes one above.
        static ProviderBar Level(string name, DateOnly session)
        {
            var open = (name == "VIX" ? 15.25m : 6000m) + Sessions(From, Tonight).ToList().IndexOf(session);

            return new ProviderBar(session, open, open + 2m, open - 2m, open + 1m, open + 1m, 0);
        }
    }

    // A historical feed answering from constructed sessions, refusing the names it is told to, and
    // recording what it was asked for in the order asked.
    sealed class ConstructedBars(IReadOnlyDictionary<string, IReadOnlyList<DateOnly>> series, IReadOnlyList<string>? refused = null, IReadOnlyList<string>? unreadable = null) : IHistoricalBarFeed
    {
        public int Requests { get; private set; }

        public List<string> Asked { get; } = [];

        public Task<IReadOnlyList<ProviderBar>> BarsAsync(string ticker, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        {
            Requests++;
            Asked.Add($"{ticker} {Day(from)} {Day(to)}");

            if (refused?.Contains(ticker) == true)
            {
                throw new ProviderRefusal("the provider answered 404", transient: false);
            }

            // A year the provider sends with a session closing at nothing, which its reader refuses whole.
            if (unreadable?.Contains(ticker) == true)
            {
                throw new FormatException($"{ticker} carries a close of 0, and the adjustment factor divides by it. A session with no positive close is not a session.");
            }

            return Task.FromResult<IReadOnlyList<ProviderBar>>(
                series.TryGetValue(ticker, out var sessions)
                    ? [.. sessions.Where(session => session >= from && session <= to).Select(Bar)]
                    : []);
        }
    }

    // An earnings calendar answering every window with the prints it holds inside it, as the provider
    // answers for every market at once, and recording each window asked.
    sealed class ConstructedPrints(IReadOnlyList<CalendarEvent> prints) : IEarningsCalendarFeed
    {
        public int Requests { get; private set; }

        public List<string> Windows { get; } = [];

        public Task<IReadOnlyList<CalendarEvent>> EventsAsync(DateOnly from, DateOnly to, CancellationToken cancellation = default)
        {
            Requests++;
            Windows.Add($"{Day(from)} {Day(to)}");

            return Task.FromResult<IReadOnlyList<CalendarEvent>>([.. prints.Where(print => print.EventDate >= from && print.EventDate <= to)]);
        }
    }
}
