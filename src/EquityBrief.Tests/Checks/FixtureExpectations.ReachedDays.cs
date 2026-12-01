using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: Reached today keeps a day's rows until the next trading day's first check. A constructed Wednesday
// read before its night, after its night with what the night recorded for each row, the next morning before its first check
// and after it; a constructed Friday's rows kept through the weekend until Monday's first check and reached through the
// picker after it; an earlier day read as its checks saw it, a day no check read and a day before the checks began each
// reading its line; the copy's picker offering the current day and the 20 trading days before it; and every check's rows
// kept for good, no source deleting or rewriting them and the store refusing both.
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
public partial class FixtureExpectations
{
    static Watched[] ReachedWatched(DateOnly day) =>
    [
        new("GSPC", ReachChecks.Buy, "Bounce in an uptrend on the S&P 500", "AAA", day.AddDays(-1), null, 50m) { Planned = true },
        new("GSPC", ReachChecks.TakeProfit, "New high on the S&P 500", "BBB", day.AddDays(-6), day.AddDays(-5), 80m),
        new("GSPC", ReachChecks.Stop, "New high on the S&P 500", "BBB", day.AddDays(-6), day.AddDays(-5), 70m),
        new("GSPC", ReachChecks.Stop, "Short-term dip on the S&P 500", "CCC", day.AddDays(-4), day.AddDays(-3), 40m),
        new("GSPC", ReachChecks.TakeProfit, "Short-term dip on the S&P 500", "CCC", day.AddDays(-4), day.AddDays(-3), 48m),
        new("GSPC", ReachChecks.Buy, OrderChanges.Picker + " on the S&P 500", "DDD", day.AddDays(-1), null, 30m),
    ];

    // AAA's low of 49.50 under its buy at 50, BBB's high of 81 over its take-profit at 80, CCC's last of 39 under its stop at
    // 40 and DDD's low of 31 over its buy at 30.
    static RecordedLows ReachedQuotes(DateOnly day) => new(
    [
        new DayLow("AAA", InNewYork(day, 9, 45), 49.5m) { Open = 51m, High = 52m, Last = 50.5m },
        new DayLow("BBB", InNewYork(day, 9, 45), 78m) { Open = 78.5m, High = 81m, Last = 80.2m },
        new DayLow("CCC", InNewYork(day, 9, 45), 38.5m) { Open = 41m, High = 41.5m, Last = 39m },
        new DayLow("DDD", InNewYork(day, 9, 45), 31m) { Open = 32m, High = 33m, Last = 31.5m },
    ]);

    static async Task CheckAt(TemporaryStore store, DateOnly day, TimeOnly slot)
    {
        var phone = new NtfyMessages(new HttpClient(new RecordedNtfy(HttpStatusCode.OK)) { BaseAddress = new Uri(NtfyMessages.Address) }, null);

        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(day, slot.Hour, slot.Minute), SessionZones.UnitedStates), store.DatabaseFile, ReachedQuotes(day), phone).RunAsync(day, slot, ReachedWatched(day), true, TextWriter.Null));
    }

    // The night writing a day: its bar, and its order changes as it writes them, AAA bought at $50.00, DDD's range not buying
    // it, and nothing sold.
    static void NightWrites(TemporaryStore store, DateOnly day)
    {
        var stamp = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '{stamp}', '51', '52', '49.5', '50.5', 1000000, 'constructed', '{stamp}T21:00:00Z', '50.5');");
        store.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES "
            + $"('order-changes-{stamp}', '{stamp}', 'filled', 1, 'GSPC', 'Bounce in an uptrend on the S&P 500', 'AAA', 'AAA, Bounce in an uptrend on the S&P 500: bought at $50.00; set the stop at $46.00 and the take-profit at $58.00', 1, '{stamp}T23:59:00Z'), "
            + $"('order-changes-{stamp}', '{stamp}', 'ended', 1, 'GSPC', 'the AI stock picker on the S&P 500', 'DDD', 'DDD, the AI stock picker on the S&P 500: not bought: opened above its range', 1, '{stamp}T23:59:00Z');");
    }

    static string Read(ReachedView view) => new SinglePageApp().ReachedRegion(view, Universes.Large);

    // Wednesday 2 Dec: before its night the page reads today with the last check; after it the same rows stay under "Reached
    // on 2 Dec" with what the night recorded for each, worked by hand; the next morning before its first check the page still
    // reads 2 Dec; and once Thursday's 10 am check has read, the page starts Thursday and 2 Dec is reached through the picker.
    [Fact]
    public async Task ADaysRowsStayAfterItsNightWithWhatItRecordedUntilTheNextTradingDaysFirstCheck()
    {
        using var store = new TemporaryStore().Migrated();
        var day = new DateOnly(2026, 12, 2);
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(day, 11, 0), SessionZones.UnitedStates));

        await CheckAt(store, day, new TimeOnly(10, 0));

        var before = await read.ReachedAsync("GSPC", InNewYork(day, 11, 0), NewYork);
        var shownBefore = Read(before);

        Assert.Equal((day, false, true), (before.Day, before.Written, before.Current));
        Assert.Contains("<h1 class=\"rt-h\">Reached today</h1>", shownBefore, StringComparison.Ordinal);
        Assert.Contains("Last checked at <b>10 am</b> · next check at 3 pm", shownBefore, StringComparison.Ordinal);
        Assert.DoesNotContain("<th>Recorded</th>", shownBefore, StringComparison.Ordinal);

        // The night writes the day: the rows stay, each with what it recorded.
        NightWrites(store, day);

        var after = await read.ReachedAsync("GSPC", InNewYork(day, 21, 0), NewYork);
        var shownAfter = Read(after);

        Assert.Equal((day, true, true), (after.Day, after.Written, after.Current));
        Assert.Equal("AAA|BBB|CCC|DDD", string.Join("|", string.Concat(after.Buys.Select(row => row.Ticker)), string.Concat(after.TakeProfits.Select(row => row.Ticker)), string.Concat(after.Below.Select(row => row.Ticker)), string.Concat(after.NotYet.Select(row => row.Ticker))));
        Assert.Contains("<h1 class=\"rt-h\">Reached on 2 Dec</h1>", shownAfter, StringComparison.Ordinal);
        Assert.Contains("Recorded by the night's run. The next check is 3 Dec at 10 am ET.", shownAfter, StringComparison.Ordinal);
        Assert.DoesNotContain("Last checked at", shownAfter, StringComparison.Ordinal);
        Assert.Contains("<th>Recorded</th>", shownAfter, StringComparison.Ordinal);

        // AAA bought at its price, linking to Paper trading's last five trading days; BBB's take-profit read reached and not
        // sold, said in plain words; CCC under its stop at the check and closed above it; DDD not bought, by the night's reason.
        Assert.Equal(("Bought at $50.00", 50m, (string?)null), (after.Buys[0].Recorded!.Words, after.Buys[0].Recorded!.Price!.Value, after.Buys[0].Recorded!.Otherwise));
        Assert.Contains("<td class=\"rt-rec\" data-recorded=\"bought\"><a href=\"#/paper?universe=500&amp;tab=recent\">Bought at $50.00</a></td>", shownAfter, StringComparison.Ordinal);
        Assert.Equal(
            ("Still open", "The 10 am check read its day's high at $81.00, at or over its take-profit of $80.00, and the night's bars did not sell it."),
            (after.TakeProfits[0].Recorded!.Words, after.TakeProfits[0].Recorded!.Otherwise));
        Assert.Contains("<td class=\"rt-rec\" data-recorded=\"open\">Still open<small class=\"rt-differs\" data-differs>The 10 am check read its day's high at $81.00", shownAfter, StringComparison.Ordinal);
        Assert.Equal("Still open: closed above its stop", after.Below[0].Recorded!.Words);
        Assert.Equal("Not bought: opened above its range", after.NotYet[0].Recorded!.Words);
        Assert.Equal(string.Empty, SinglePageApp.HomeReachedLine(after, Universes.Large));

        // Thursday before its first check: still Wednesday's rows.
        var morning = await read.ReachedAsync("GSPC", InNewYork(day.AddDays(1), 9, 30), NewYork);

        Assert.Equal((day, true, 1), (morning.Day, morning.Written, morning.Buys.Count));
        Assert.Contains("<h1 class=\"rt-h\">Reached on 2 Dec</h1>", Read(morning), StringComparison.Ordinal);

        // Thursday's 10 am check: the page starts Thursday, and Wednesday is reached through the picker as its checks saw it.
        await CheckAt(store, day.AddDays(1), new TimeOnly(10, 0));

        var thursday = await read.ReachedAsync("GSPC", InNewYork(day.AddDays(1), 11, 0), NewYork);
        var wednesday = await read.ReachedAsync("GSPC", InNewYork(day.AddDays(1), 11, 0), NewYork, day);
        var shownWednesday = Read(wednesday);

        Assert.Equal((day.AddDays(1), false, true), (thursday.Day, thursday.Written, thursday.Current));
        Assert.Contains("<h1 class=\"rt-h\">Reached today</h1>", Read(thursday), StringComparison.Ordinal);
        Assert.Contains($"href=\"#/reached?day=2026-12-02\"", Read(thursday), StringComparison.Ordinal);
        Assert.Equal((day, true, false, "AAA", "Bought at $50.00"), (wednesday.Day, wednesday.Written, wednesday.Current, wednesday.Buys[0].Ticker, wednesday.Buys[0].Recorded!.Words));
        Assert.Contains("<span>Recorded by the night's run.</span>", shownWednesday, StringComparison.Ordinal);
        Assert.Contains("<h1 class=\"rt-h\">Reached on 2 Dec</h1>", shownWednesday, StringComparison.Ordinal);
    }

    // Friday 4 Dec's rows stay through Saturday, Sunday and Monday morning, and leave the current page at Monday's 10 am check,
    // reached through the picker after it.
    [Fact]
    public async Task AFridaysRowsStayThroughTheWeekendAndLeaveTheCurrentPageAtMondaysFirstCheck()
    {
        using var store = new TemporaryStore().Migrated();
        var friday = new DateOnly(2026, 12, 4);
        var monday = new DateOnly(2026, 12, 7);
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(friday, 11, 0), SessionZones.UnitedStates));

        Assert.Equal(DayOfWeek.Friday, friday.DayOfWeek);

        await CheckAt(store, friday, new TimeOnly(10, 0));
        NightWrites(store, friday);

        foreach (var instant in new[] { InNewYork(friday.AddDays(1), 12, 0), InNewYork(friday.AddDays(2), 20, 0), InNewYork(monday, 9, 30) })
        {
            var view = await read.ReachedAsync("GSPC", instant, NewYork);
            var shown = Read(view);

            Assert.Equal((friday, true, "AAA"), (view.Day, view.Current, view.Buys.Single().Ticker));
            Assert.Contains("<h1 class=\"rt-h\">Reached on 4 Dec</h1>", shown, StringComparison.Ordinal);
            Assert.Contains("Recorded by the night's run. The next check is 7 Dec at 10 am ET.", shown, StringComparison.Ordinal);
        }

        await CheckAt(store, monday, new TimeOnly(10, 0));

        var current = await read.ReachedAsync("GSPC", InNewYork(monday, 11, 0), NewYork);
        var kept = await read.ReachedAsync("GSPC", InNewYork(monday, 11, 0), NewYork, friday);

        Assert.Equal(monday, current.Day);
        Assert.Contains(friday, current.Days);
        Assert.Equal((friday, false, "AAA"), (kept.Day, kept.Current, kept.Buys.Single().Ticker));
    }

    // The picker over checks on 2 and 4 Dec: an earlier day as its checks saw it, the day between with no check reading its
    // line, a day before the checks began reading when they began; each day at its own address, the index menu keeping it;
    // and the read-only copy offering the current day and the 20 trading days before it, its picker kept.
    [Fact]
    public async Task ThePickerOpensAnEarlierDayAsItsChecksSawItAndADayWithNoCheckReadsItsLine()
    {
        using var store = new TemporaryStore().Migrated();
        var first = new DateOnly(2026, 12, 2);
        var current = new DateOnly(2026, 12, 4);
        var now = InNewYork(current, 11, 0);
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(now, SessionZones.UnitedStates));

        await CheckAt(store, first, new TimeOnly(10, 0));
        await CheckAt(store, first, new TimeOnly(15, 0));
        NightWrites(store, first);
        await CheckAt(store, current, new TimeOnly(10, 0));

        var today = await read.ReachedAsync("GSPC", now, NewYork);

        Assert.Equal(
            [new DateOnly(2026, 12, 1), first, new DateOnly(2026, 12, 3), current],
            today.Days);

        // 2 Dec as its checks saw it: its buy first seen by the 10 am check, its not reached from the newest, 3 pm, check.
        var earlier = await read.ReachedAsync("GSPC", now, NewYork, first);

        Assert.Equal((new TimeOnly(10, 0), new TimeOnly(15, 0), "Bought at $50.00"), (earlier.Buys[0].Slot, earlier.Last!.Value, earlier.Buys[0].Recorded!.Words));

        var between = Read(await read.ReachedAsync("GSPC", now, NewYork, new DateOnly(2026, 12, 3)));
        var beforeAny = Read(await read.ReachedAsync("GSPC", now, NewYork, new DateOnly(2026, 12, 1)));

        Assert.Contains("<p class=\"rt-none\" data-reached-state=\"none-ran\">No checks ran on 3 Dec 2026.</p>", between, StringComparison.Ordinal);
        Assert.Contains("<p class=\"rt-none\" data-reached-state=\"before\">Checks began on 2 Dec 2026.</p>", beforeAny, StringComparison.Ordinal);

        // The picker's arrows and calendar name each day at its own address, the index's word kept.
        var shown = new SinglePageApp().ReachedRegion(earlier, Universes.Mid);

        Assert.Contains("data-move=\"earlier\" href=\"#/reached?day=2026-12-01&universe=400\"", shown, StringComparison.Ordinal);
        Assert.Contains("data-move=\"later\" href=\"#/reached?day=2026-12-03&universe=400\"", shown, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"The trading day before, 2026-12-01\"", shown, StringComparison.Ordinal);
        Assert.Contains("<a class=\"np-newest\" href=\"#/reached?universe=400\">newest</a>", shown, StringComparison.Ordinal);
        Assert.Equal("#/reached?day=2026-12-02&universe=400", SinglePageApp.ReachedDayRoute(first, Universes.Mid));
        Assert.Equal("#/reached", SinglePageApp.ReachedDayRoute(null, Universes.Large));

        // The page at a day's address, its index menu keeping the day, and both shells adding the index after it.
        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '2026-12-02', '[]', 0, '{}', '[]');");

        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(now, SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var page = await client.GetStringAsync("/screens/reached?day=2026-12-02");

        Assert.Contains("data-day=\"2026-12-02\"", page, StringComparison.Ordinal);
        Assert.Contains("<select data-universe-route=\"#/reached?day=2026-12-02\"", page, StringComparison.Ordinal);

        foreach (var shell in new[] { new SinglePageApp().Shell("T"), SiteCopy.Shell(current, new Dictionary<string, string>()) })
        {
            Assert.Contains("location.hash = route + (route.includes('?') ? '&' : '?') + 'universe=' + encodeURIComponent(universe.value);", shell, StringComparison.Ordinal);
        }

        // The copy: the current day and the 20 trading days before it, Thanksgiving left out, and its picker kept.
        var held = ReadApi.PickerDays(current, first, ReadApi.CopyDays);

        Assert.Equal((21, new DateOnly(2026, 11, 5), current), (held.Count, held[0], held[^1]));
        Assert.DoesNotContain(new DateOnly(2026, 11, 26), held);
        Assert.Contains("<span class=\"night-picker day-picker\"", SiteCopy.Clean(shown), StringComparison.Ordinal);
        Assert.DoesNotContain("night-picker", SiteCopy.Clean(Web.App.Cards.NightPicker(first, [first], "#/night/", "#/")), StringComparison.Ordinal);
    }

    // Every check's rows are kept for good: no shipped source or migration deletes, rewrites, replaces or drops them or the
    // triggers refusing both, and over a migrated store a delete and an update are each refused.
    [Fact]
    public void EveryChecksRowsAreKeptForGoodAndNoSourceOrStoreDeletesOrRewritesThem()
    {
        var sources = Repository.SourceFiles()
            .Where(file => !file.Contains(Path.DirectorySeparatorChar + "EquityBrief.Tests" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .ToArray();

        Assert.True(sources.Length >= 100, $"Scanned {sources.Length} shipped source files, expected at least 100.");

        var offences = sources
            .Select(file => (Name: Path.GetFileName(file), Text: SourceStatements.WithoutComments(File.ReadAllText(file))))
            .Concat(SchemaMigrations.All.Select(migration => (Name: migration.Name, Text: migration.Sql)))
            .SelectMany(source => ReachCheckRewrites(source.Text).Select(statement => source.Name + ": " + statement))
            .ToArray();

        Assert.Empty(offences);

        // The reader finds each shape it is asked for.
        Assert.Equal(5, ReachCheckRewrites("DELETE FROM reach_check WHERE session_date < $day; UPDATE reach_check SET state = 'x'; INSERT OR REPLACE INTO reach_check (run_id) VALUES (1); DROP TRIGGER reach_check_takes_inserts_alone_on_delete; DROP TABLE reach_check;").Count);
        Assert.Empty(ReachCheckRewrites("CREATE TRIGGER reach_check_takes_inserts_alone_on_delete BEFORE DELETE ON reach_check BEGIN SELECT 1; END; INSERT OR IGNORE INTO reach_check (run_id) VALUES (1);"));

        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, held_since, price, floor_price, open, low, high, last, quoted_at, state, asked, checked_at) VALUES ('fill-check-1', '2026-11-30', '10:00', 'GSPC', 'buy', 'Bounce in an uptrend on the S&P 500', 'AAA', '2026-11-27', NULL, '50', NULL, '51', '49.5', '52', '50.5', NULL, 'reached', 1, '2026-11-30T15:00:00Z');");

        Assert.ThrowsAny<Exception>(() => store.Execute("DELETE FROM reach_check WHERE session_date < '2026-12-01';"));
        Assert.ThrowsAny<Exception>(() => store.Execute("UPDATE reach_check SET state = 'not-yet';"));
        Assert.Equal(1L, Convert.ToInt64(One(store, "SELECT COUNT(*) FROM reach_check WHERE state = 'reached';"), CultureInfo.InvariantCulture));
    }

    // Each statement that would take a check's row away or write over it, or the triggers that refuse both.
    static IReadOnlyList<string> ReachCheckRewrites(string text) =>
    [
        .. Regex.Matches(
                text,
                @"\b(?:delete\s+from|update(?:\s+or\s+\w+)?|(?:insert\s+or\s+replace|replace)\s+into|drop\s+table(?:\s+if\s+exists)?|drop\s+trigger(?:\s+if\s+exists)?)\s+reach_check\w*",
                RegexOptions.IgnoreCase)
            .Select(match => match.Value),
    ];
}
