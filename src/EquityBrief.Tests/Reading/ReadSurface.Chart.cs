using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Chart;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, 19.11: the chart page every link that opens a stock opens first, its candles rolled up in the core and
// worked by hand, its averages and returns as the name page's figures, the daily chart reading no pulled bar, the page
// asking for nothing but the delayed quote, and every page's time kept in memory and drawn on the Run page.
// see: Every link that opens a stock opens its chart page first, and the chart page links to its report with the controls that write it again
// see: Each request's route and server time is kept in memory for the read surface's life and drawn on the Run page, and no store holds it
public partial class ReadSurface
{
    // The rows 19.11 adds that this check reaches: the chart page's ten and the Run page's time of every page.
    internal static readonly string[] ChartRows =
    [
        .. new[] { "Masthead", "The report line", "The interval and the levels", "The chart", "The averages", "Volume", "The marks", "Tonight's plan", "Under the pointer", "The figures" }
            .Select(row => CheckReach.Key("15.22 Chart", row)),
        CheckReach.Key("15.10 Run", "Every page's time"),
    ];

    // 22.36's row: the line on the chart for each real event.
    internal static readonly string[] WhatHappenedRows = [CheckReach.Key("15.22 Chart", "What happened")];

    static DateOnly Day(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static SessionBar Session(string day, decimal open, decimal high, decimal low, decimal close, long volume) =>
        new(Day(day), open, high, low, close, volume);

    // A week from Monday to Friday and a calendar month each roll their sessions into one candle, the first session's
    // open, the highest high, the lowest low, the last close and the volume summed, worked by hand over sessions on both
    // sides of a holiday Monday; a stretch of weeks holding no session is named and a month holding one is not.
    [Fact]
    public void AWeekAndAMonthRollTheirSessionsIntoOneCandleAndAStretchHoldingNoneIsNamed()
    {
        SessionBar[] series =
        [
            Session("2026-09-02", 10m, 12m, 9m, 11m, 100),
            Session("2026-09-03", 11m, 13m, 10m, 12m, 200),
            Session("2026-09-04", 12m, 12.5m, 8m, 9m, 300),
            Session("2026-09-08", 9m, 10m, 8.5m, 9.5m, 400),
            Session("2026-09-09", 9.5m, 11m, 9m, 10.5m, 500),
            Session("2026-10-01", 10.5m, 11m, 10m, 10.8m, 600),
        ];

        Assert.Equal(6, ChartSeries.Candles(series, ChartInterval.Daily).Count);

        var weeks = ChartSeries.Candles(series, ChartInterval.Weekly);

        Assert.Equal(
            [
                new Candle(Day("2026-09-02"), Day("2026-09-04"), 10m, 13m, 8m, 9m, 600),
                new Candle(Day("2026-09-08"), Day("2026-09-09"), 9m, 11m, 8.5m, 10.5m, 900),
                new Candle(Day("2026-10-01"), Day("2026-10-01"), 10.5m, 11m, 10m, 10.8m, 600),
            ],
            weeks);
        Assert.Equal([new ChartHole(Day("2026-09-09"), Day("2026-10-01"))], ChartSeries.Holes(weeks, ChartInterval.Weekly));

        var months = ChartSeries.Candles(series, ChartInterval.Monthly);

        Assert.Equal(
            [
                new Candle(Day("2026-09-02"), Day("2026-09-09"), 10m, 13m, 8m, 10.5m, 1500),
                new Candle(Day("2026-10-01"), Day("2026-10-01"), 10.5m, 11m, 10m, 10.8m, 600),
            ],
            months);
        Assert.Empty(ChartSeries.Holes(months, ChartInterval.Monthly));
        Assert.Equal(ChartInterval.Daily, ChartSeries.Read(null));
        Assert.Equal(ChartInterval.Daily, ChartSeries.Read("hourly"));
        Assert.Equal(ChartInterval.Monthly, ChartSeries.Read("monthly"));
    }

    // The pulled sessions before the store's first come to the store's scale by the ratio of the two closes on that
    // session, rounded to the store's four places with the volume as pulled, and the store's bar is read wherever it
    // holds the session.
    [Fact]
    public void ThePulledSessionsComeToTheStoresScaleByTheCloseBothHoldAndTheStoreReadsWhereItHoldsTheSession()
    {
        SessionBar[] stored = [Session("2026-09-08", 50m, 52m, 49m, 51m, 1000), Session("2026-09-09", 51m, 53m, 50m, 52m, 1100)];
        SessionBar[] pulled =
        [
            Session("2026-09-03", 98m, 104m, 96m, 100m, 10),
            Session("2026-09-04", 100.0003m, 102m, 99m, 101m, 20),
            Session("2026-09-08", 100m, 104m, 98m, 102m, 30),
        ];

        var ratio = ChartSeries.Ratio(51m, 102m);

        Assert.Equal(0.5m, ratio);

        var joined = ChartSeries.Joined(stored, pulled, ratio);

        Assert.Equal([Day("2026-09-03"), Day("2026-09-04"), Day("2026-09-08"), Day("2026-09-09")], joined.Select(bar => bar.Session));
        Assert.Equal(Session("2026-09-03", 49m, 52m, 48m, 50m, 10), joined[0]);
        Assert.Equal(50.0002m, joined[1].Open);
        Assert.Equal(stored[0], joined[2]);
        Assert.Throws<ArgumentOutOfRangeException>(() => ChartSeries.Ratio(51m, 0m));
        Assert.Empty(ChartSeries.Joined([], pulled, ratio));
    }

    // Each span is the newest close over the close it reaches back to, less one, worked by hand: the sessions spans over
    // the stored sessions, the year to date over the last close of the year before, one year over the store's own session
    // a year back where it holds one and over the month-end closes where it does not, and three and five years over them,
    // none where they reach no further. Five years is the longest, the one the history pulled from 2018 reaches, and no
    // ten years is drawn.
    [Fact]
    public void EachSpanIsTheNewestCloseOverTheCloseItReachesBackToAndNoneWhereTheStoredFiguresAreShort()
    {
        // 130 weekday sessions from 2025-12-01, the close a session its place plus 100.
        var stored = new List<SessionBar>();

        for (var day = Day("2025-12-01"); stored.Count < 130; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
            {
                stored.Add(new SessionBar(day, 100m + stored.Count, 100m + stored.Count, 100m + stored.Count, 100m + stored.Count, 1));
            }
        }

        var newest = stored[^1];
        (DateOnly, decimal)[] monthEnds =
        [
            (Day("2021-04-30"), 30m),
            (Day("2022-06-30"), 40m),
            (Day("2023-04-28"), 48m),
            (Day("2023-05-31"), 50m),
            (Day("2025-05-30"), 80m),
            (Day("2025-06-30"), 85m),
        ];

        var spans = ChartSeries.Performance(stored, monthEnds).ToDictionary(span => span.Span, StringComparer.Ordinal);
        var lastOf2025 = stored.Last(bar => bar.Session.Year == 2025);

        double Over(decimal from) => (double)((newest.Close / from) - 1);

        Assert.Equal(["week", "month", "quarter", "half year", "year to date", "one year", "three years", "five years"], ChartSeries.Performance(stored, monthEnds).Select(span => span.Span));
        Assert.Equal(Over(224m), spans["week"].Return!.Value, 12);
        Assert.Equal(stored[124].Session, spans["week"].From);
        Assert.Equal(Over(208m), spans["month"].Return!.Value, 12);
        Assert.Equal(Over(166m), spans["quarter"].Return!.Value, 12);
        Assert.Equal(Over(103m), spans["half year"].Return!.Value, 12);
        Assert.Equal(Over(lastOf2025.Close), spans["year to date"].Return!.Value, 12);
        Assert.Equal(lastOf2025.Session, spans["year to date"].From);

        // The newest session is 2026-05-29. A year back the last month ended is April 2025's, which the month-ends do not
        // hold, May 2025's ending after the day: none for one year, and not the older 2023 close standing before it.
        // Three years back April 2023's is held, 2023-04-28; five years back April 2021's, 2021-04-30.
        Assert.Equal(Day("2026-05-29"), newest.Session);
        Assert.Null(spans["one year"].Return);
        Assert.Equal(Over(48m), spans["three years"].Return!.Value, 12);
        Assert.Equal(Day("2023-04-28"), spans["three years"].From);
        Assert.Equal(Over(30m), spans["five years"].Return!.Value, 12);
        Assert.Equal(Day("2021-04-30"), spans["five years"].From);
        Assert.DoesNotContain("ten years", spans.Keys);
        Assert.Equal(Over(80m), ChartSeries.Performance(stored, [.. monthEnds, (Day("2025-04-30"), 80m)]).Single(span => span.Span == "one year").Return!.Value, 12);

        // A store holding the day a year back reads one year off its own close of that session, as the store keeps a year
        // to the day, and one starting the session after it reads the month-ends.
        var year = new List<SessionBar>();

        for (var day = Day("2025-05-29"); day <= Day("2026-05-29"); day = day.AddDays(1))
        {
            if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
            {
                year.Add(new SessionBar(day, 100m + year.Count, 100m + year.Count, 100m + year.Count, 100m + year.Count, 1));
            }
        }

        var reached = ChartSeries.Performance(year, monthEnds).Single(span => span.Span == "one year");
        var after = ChartSeries.Performance(year.Skip(1).ToList(), [.. monthEnds, (Day("2025-04-30"), 80m)]).Single(span => span.Span == "one year");

        Assert.Equal(Day("2025-05-29"), reached.From);
        Assert.Equal((double)((year[^1].Close / year[0].Close) - 1), reached.Return!.Value, 12);
        Assert.Equal(Day("2025-04-30"), after.From);
        Assert.Equal((double)((year[^1].Close / 80m) - 1), after.Return!.Value, 12);
    }

    // From the 20.13 correction of 2026-10-24: a member's chart page names the delayed quote's route on Friday 2026-10-23,
    // a day the exchange trades, and not on Saturday 2026-10-24, read under a clock fixed at 15:00 UTC on each, where the
    // fixture's page was held to the quote's route whatever the machine's day and so failed on a Saturday.
    [Fact]
    public async Task TheChartPageNamesTheQuotesRouteOnADayTheExchangeTradesAndNotOnOneItDoesNot()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', 'AAA', '2020-01-02', NULL, '2020-01-02T21:00:00Z');");

        var day = new DateOnly(2026, 9, 1);

        for (var held = 0; held < 30; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            var stamp = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '{stamp}', '100', '101', '99', '100', 1000000, 'constructed', '{stamp}T21:00:00Z', '100');");
            held++;
        }

        async Task<string[]> RoutesAsync(DateTimeOffset at)
        {
            using var host = new Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates));
            using var client = host.CreateClient();
            var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/chart/AAA"));

            return [.. Regex.Matches(page, "data-([a-z-]+)-route=").Select(match => match.Groups[1].Value).Distinct()];
        }

        Assert.Contains("quote", await RoutesAsync(new DateTimeOffset(2026, 10, 23, 15, 0, 0, TimeSpan.Zero)));
        Assert.DoesNotContain("quote", await RoutesAsync(new DateTimeOffset(2026, 10, 24, 15, 0, 0, TimeSpan.Zero)));
    }

    // 22.36: the newest night's notes in view are drawn beneath the chart newest first, a move before the candles only on the
    // daily chart and only as far as its longest average reads, and a flag and an older night's note on neither. 22.37: the proof
    // page draws the same rows' flags by the route the runbook gives.
    // see: A real event the chart check confirms is a line beneath the chart saying what happened on that date
    [Fact]
    public async Task TheChartPageSaysWhatHappenedOverWhatItShowsAndTheProofPageListsTheFlags()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', 'AAA', '2020-01-02', NULL, '2020-01-02T21:00:00Z');");

        var day = new DateOnly(2026, 9, 1);

        for (var held = 0; held < 30; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            var stamp = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '{stamp}', '100', '101', '99', '100', 1000, 'eodhd', '{stamp}T21:00:00Z', '100');");
            held++;
        }

        void Row(string night, string flag, string kind, string session, string says) =>
            store.Execute($"INSERT INTO chart_check (night, ticker, flag, kind, session_date, says, run_id) VALUES ('{night}', 'AAA', '{flag}', '{kind}', '{session}', '{says}', 'night');");

        // 290 days before the first candle, 2026-09-01, is 2025-11-15.
        Row("2026-10-12", "note", "move", "2026-09-15", "the move in view");
        Row("2026-10-12", "note", "ticker change", "2026-09-22", "the change in view");
        Row("2026-10-12", "note", "move", "2025-11-15", "the move its averages read");
        Row("2026-10-12", "note", "move", "2025-11-14", "the move past its averages");
        Row("2026-10-12", "note", "spin-off", "2026-08-20", "the spin-off before the candles");
        Row("2026-10-12", "e", "copied candle", "2026-09-16", "the flag on the proof");
        Row("2026-10-11", "note", "move", "2026-09-17", "the older night");
        Row("2026-10-11", "e", "zero volume", "2026-09-18", "the older flag");

        using var host = new Host(store.Root, FixedClock.At(new DateTimeOffset(2026, 10, 13, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        using var client = host.CreateClient();

        var daily = await client.GetStringAsync("/screens/chart/AAA");
        var says = Regex.Matches(daily, "<li class=\"chart-note\" data-kind=\"([^\"]*)\" data-on=\"([^\"]*)\">([^<]*)</li>").Select(match => match.Groups[3].Value).ToArray();

        Assert.Equal(["the change in view", "the move in view", "the move its averages read"], says);

        var weekly = await client.GetStringAsync("/screens/chart/AAA?interval=weekly");

        Assert.Equal(
            ["the change in view", "the move in view"],
            Regex.Matches(weekly, "<li class=\"chart-note\"[^>]*>([^<]*)</li>").Select(match => match.Groups[1].Value));

        var proof = await client.GetStringAsync(ChartProof.Route);

        Assert.Contains("Over the night of 2026-10-12: 1 finding(s) on 1 stock(s), 0 of them in the pulled years, 1 new since the night before.", proof, StringComparison.Ordinal);
        Assert.Contains("the flag on the proof", proof, StringComparison.Ordinal);
        Assert.DoesNotContain("the move in view", proof, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheChartPageStartsWhereTheOperatorSaidAndMarksABadPrintAndSaysSoInWords()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', 'AAA', '2020-01-02', NULL, '2020-01-02T21:00:00Z');");

        var day = new DateOnly(2026, 9, 1);

        for (var held = 0; held < 30; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            var stamp = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '{stamp}', '100', '101', '99', '100', 1000, 'bulk', '{stamp}T21:00:00Z', '100');");
            held++;
        }

        foreach (var (stamp, close) in new[] { ("2025-03-03", "900"), ("2025-03-04", "900"), ("2025-03-05", "100"), ("2025-03-06", "60"), ("2025-03-07", "100"), ("2026-09-01", "100") })
        {
            store.Execute($"INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES ('AAA', '{stamp}', '{close}', '{close}', '{close}', '{close}', '{close}', 1000, 'pull-1');");
        }

        void Mark(string session, string kind, string says) =>
            store.Execute($"INSERT INTO session_mark (ticker, session_date, kind, says, ruled, run_id) VALUES ('AAA', '{session}', '{kind}', '{says}', '2026-11-04T00:00:00Z', 'mark-1');");

        Mark("2025-03-05", SessionMarking.StartsHere, "its history starts here");
        Mark("2025-03-06", SessionMarking.BadPrint, "a bad print");
        store.Execute("INSERT INTO dividend_wait (ticker, ex_date, amount, asked_on, retries, run_id) VALUES ('AAA', '2026-09-15', '0.50', '2026-10-12', 1, 'night-1');");

        using var host = new Host(store.Root, FixedClock.At(new DateTimeOffset(2026, 10, 13, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        using var client = host.CreateClient();

        var weekly = await client.GetStringAsync("/screens/chart/AAA?interval=weekly");

        // The sessions before the start are out of the chart, the bad print's week holds its mark and the lines say both.
        Assert.DoesNotContain("data-first=\"2025-03-03\"", weekly, StringComparison.Ordinal);
        Assert.DoesNotContain("900.00", weekly, StringComparison.Ordinal);
        Assert.Contains("class=\"ev-mark ev-bad\" data-kind=\"bad print\" data-session=\"2025-03-06\"", weekly, StringComparison.Ordinal);
        Assert.Equal(
            ["a bad print", "its history starts here"],
            Regex.Matches(weekly, "<li class=\"chart-note\"[^>]*>([^<]*)</li>").Select(match => match.Groups[1].Value));

        // The daily chart shows neither session, so says neither.
        var daily = await client.GetStringAsync("/screens/chart/AAA");

        Assert.DoesNotContain("its history starts here", daily, StringComparison.Ordinal);
        Assert.DoesNotContain("ev-bad", daily, StringComparison.Ordinal);

        const string Wait = "<p class=\"dividend-waits\" data-ticker=\"AAA\" data-ex-date=\"2026-09-15\" data-asked-on=\"2026-10-12\">";

        Assert.Contains(Wait, daily, StringComparison.Ordinal);
        Assert.Contains(Wait, await client.GetStringAsync("/screens/name/AAA"), StringComparison.Ordinal);

        store.Execute("DELETE FROM dividend_wait;");

        Assert.DoesNotContain("dividend-waits", await client.GetStringAsync("/screens/chart/AAA"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryScreensGuideSaysHowToReadItInWordsAndNoFoldReadsAsAQuestionMark()
    {
        using var store = await FixtureExpectations.WithListings();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        // The four the fixture's night draws a guide on. The Ledger and Loop pages draw theirs through the same fold once each holds
        // a row, and the fixture holds none, so they are held only to drawing no question mark.
        foreach (var route in new[] { "/screens/researched", "/screens/watch", "/screens/universe" })
        {
            Assert.Contains("<details class=\"guide\"><summary>" + SinglePageApp.GuideWords + "</summary>", await client.GetStringAsync(route), StringComparison.Ordinal);
        }

        // Paper trading's stands at the foot of Accounts from 24.57, closed, and names the accounts it reads.
        Assert.Contains("<details class=\"guide paper-guide\"><summary>How to read these accounts</summary>", await client.GetStringAsync("/screens/paper/accounts"), StringComparison.Ordinal);

        foreach (var route in new[] { "/screens/paper", "/screens/researched", "/screens/watch", "/screens/universe", "/screens/ledger", "/screens/loop", "/screens/tonight", "/screens/home", "/screens/queue" })
        {
            Assert.DoesNotContain(">?</summary>", await client.GetStringAsync(route), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AChartHoldingMoreThanItsLinesSaysHowManyMoreAreOnFile()
    {
        var notes = Enumerable.Range(0, SinglePageApp.NotesShown + 2).Select(at => new ChartNote(new DateOnly(2026, 9, 1 + at), "move", FormattableString.Invariant($"line {at}"))).ToArray();
        var region = SinglePageApp.ChartNotes(notes);

        Assert.Equal(SinglePageApp.NotesShown, Regex.Matches(region, "<li class=\"chart-note\" ").Count);
        Assert.Contains("line 0", region, StringComparison.Ordinal);
        Assert.DoesNotContain("line 6", region, StringComparison.Ordinal);
        Assert.Contains("And 2 earlier.", region, StringComparison.Ordinal);
        Assert.Empty(SinglePageApp.ChartNotes([]));
    }

    // The fixture's night: AAPL's chart page draws a week worked by hand from the daily bars it rolls up, its 50-session
    // average at the newest session worked by hand from the 50 newest closes, its quarter's return worked by hand, a
    // figure the store holds none of as not stored; it asks for nothing but the delayed quote; its figures are the name
    // page's own; and the daily chart reads no pulled bar while the weekly one reads them.
    [Fact]
    public async Task TheChartPageDrawsAFixtureNamesWeekAverageAndQuarterAsWorkedByHandAndTheNamePagesFigures()
    {
        var (store, code, _, _) = await FixtureReplay.NightAsync();

        using (store)
        {
            Assert.Equal(0, code);

            var bars = new List<(DateOnly Session, decimal Open, decimal High, decimal Low, decimal Close, long Volume)>();

            using (var connection = store.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT session_date, open, high, low, close, volume FROM bar WHERE ticker = 'AAPL' ORDER BY session_date;";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    bars.Add((
                        Day(reader.GetString(0)),
                        decimal.Parse(reader.GetString(1), CultureInfo.InvariantCulture),
                        decimal.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                        decimal.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                        decimal.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
                        reader.GetInt64(5)));
                }
            }

            Assert.True(bars.Count > 100, $"The fixture holds {bars.Count} of AAPL's sessions.");

            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            var daily = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/chart/AAPL"));
            var weekly = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/chart/AAPL?interval=weekly"));

            // No chart page draws a span longer than the history pulled from 2018 reaches: every fixture name's page at every
            // interval ends its performance on five years and draws no ten-year row.
            var names = new List<string>();

            using (var connection = store.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT DISTINCT ticker FROM bar ORDER BY ticker;";

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    names.Add(reader.GetString(0));
                }
            }

            Assert.True(names.Count >= 4, $"The fixture holds {names.Count} names' bars.");

            foreach (var held in names)
            {
                foreach (var interval in new[] { "daily", "weekly", "monthly" })
                {
                    var page = await client.GetStringAsync($"/screens/chart/{held}?interval={interval}");

                    Assert.Contains("<dt>Five years</dt>", page, StringComparison.Ordinal);
                    Assert.DoesNotContain("<dt>Ten years</dt>", page, StringComparison.Ordinal);
                }
            }

            // A week of the stored year worked by hand from its daily bars: a whole week whose highest high and lowest low
            // fall on neither its first session nor its last, so a candle reading either end's figures for the week's is
            // another candle.
            static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

            var week = bars
                .GroupBy(bar => Monday(bar.Session))
                .Select(days => days.ToArray())
                .First(days => days.Length == 5
                    && days.Max(bar => bar.High) is var high && days[0].High != high && days[^1].High != high
                    && days.Min(bar => bar.Low) is var low && days[0].Low != low && days[^1].Low != low);

            Assert.Contains(
                FormattableString.Invariant($"data-first=\"{week[0].Session:yyyy-MM-dd}\" data-last=\"{week[^1].Session:yyyy-MM-dd}\" data-open=\"{week[0].Open}\" data-high=\"{week.Max(bar => bar.High)}\" data-low=\"{week.Min(bar => bar.Low)}\" data-close=\"{week[^1].Close}\" data-volume=\"{week.Sum(bar => bar.Volume)}\""),
                weekly,
                StringComparison.Ordinal);

            // The 50-session average at the newest session, the mean of the 50 newest closes.
            var mean = bars.TakeLast(50).Average(bar => (double)bar.Close);
            var drawn = double.Parse(Regex.Matches(daily, "<g class=\"candle\"[^>]*data-average50=\"([^\"]+)\"")[^1].Groups[1].Value, CultureInfo.InvariantCulture);

            Assert.Equal(mean, drawn, 6);

            // The quarter's return, the newest close over the close 63 sessions back, less one.
            var quarter = double.Parse(Regex.Match(daily, "<dt>Quarter</dt><dd[^>]*data-value=\"([^\"]+)\"").Groups[1].Value, CultureInfo.InvariantCulture);

            Assert.Equal((double)((bars[^1].Close / bars[^64].Close) - 1), quarter, 12);

            // The fixture files no fact for AAPL's filer, so its shares are the provider's balance sheet's, from the newest
            // quarter its newest quarters fetch holds them for, read off the store by the suite's own query and named as the
            // provider's, from the 19.11 correction of 2026-10-16.
            Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM filed_fact WHERE cik = (SELECT cik FROM company WHERE ticker = 'AAPL' AND cik IS NOT NULL ORDER BY fetched_at DESC LIMIT 1);"));

            var provided = Assert.Single(Rows(store, "SELECT period_end, shares FROM reported_quarter WHERE ticker = 'AAPL' AND shares IS NOT NULL AND fetched_at = (SELECT MAX(fetched_at) FROM reported_quarter WHERE ticker = 'AAPL') ORDER BY period_end DESC LIMIT 1;"));
            var shares = decimal.Parse(provided[1], NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture);

            Assert.Matches(
                $"<dt>Shares outstanding</dt><dd data-value=\"{Regex.Escape(shares.ToString(CultureInfo.InvariantCulture))}\">[^<]+ at <span class=\"nw\">{provided[0]}</span>, the provider's balance sheet, the filer filing none</dd>",
                daily);

            // The page asks for nothing but the delayed quote and from 20.13 the analysts: no picture or script it loads,
            // and no route on it but Yahoo's and TipRanks', each asked through a worker job, and the quote's, which the
            // page names only on a day the exchange trades and the shell's script asks inside the session alone, each read under a
            // clock fixed on either side by a test of its own. The page the bar's index
            // menu opens from here is named beside them and asked for by no script.
            Assert.DoesNotContain(" src=\"", daily, StringComparison.Ordinal);
            Assert.DoesNotContain("<script", daily, StringComparison.Ordinal);
            Assert.Equal(["analysts", "ratings"], Regex.Matches(daily, "data-([a-z-]+)-route=").Select(match => match.Groups[1].Value).Distinct().Where(route => route is not ("quote" or "index")).Order(StringComparer.Ordinal));

            // Its figures are the name page's: the year's high and low, the market value and the relative strength.
            var name = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/AAPL"));

            string Fact(string attribute) => Regex.Match(name, $"<p class=\"fact-strip\"[^>]* {attribute}=\"([^\"]+)\"").Groups[1].Value;

            string Grid(string label) => Regex.Match(daily, $"<dt>{Regex.Escape(label)}</dt><dd[^>]*data-value=\"([^\"]+)\"").Groups[1].Value;

            Assert.Equal(Fact("data-year-high"), Grid("Year's high"));
            Assert.Equal(Fact("data-year-low"), Grid("Year's low"));

            // The fixture's capture of AAPL files no market value, which the name page states as none and the chart page
            // as not stored.
            Assert.Equal("none", Fact("data-market-capitalisation"));
            Assert.Contains($"<dt>Market value</dt><dd class=\"degraded\">{SinglePageApp.NotStored}</dd>", daily, StringComparison.Ordinal);
            Assert.Contains(
                FormattableString.Invariant($"<dt>Relative strength</dt><dd>{double.Parse(Grid("Relative strength"), CultureInfo.InvariantCulture):0.0}</dd>"),
                Regex.Match(name, "<dl class=\"facts\">.*?</dl>", RegexOptions.Singleline).Value.Replace("<div>", string.Empty, StringComparison.Ordinal).Replace("</div>", string.Empty, StringComparison.Ordinal),
                StringComparison.Ordinal);

            // The name page's masthead links back to the chart, and the chart page opens the report or offers its request.
            Assert.Contains("<a class=\"m-chart\" href=\"#/chart/AAPL\">Its chart</a>", name, StringComparison.Ordinal);
            Assert.Matches("<p class=\"report-line\" data-report=\"written\"[^>]*><a class=\"btn open-report\" href=\"#/name/AAPL\">Open the report</a>|<div class=\"report-line\" data-report=\"none\">.*<form class=\"research-control ask\" method=\"post\" action=\"/passes/AAPL\"", daily);

            // The chart page's masthead is the name page's, drawn by the one function, less the name page's link back.
            static string Mast(string page) => Regex.Match(page, "<div class=\"screen-mast\".*?<span class=\"m-asof\">.*?</span></div>", RegexOptions.Singleline).Value;

            Assert.StartsWith("<div class=\"screen-mast\" data-title=\"AAPL\"", Mast(daily), StringComparison.Ordinal);
            Assert.Equal(Mast(name).Replace(" · <a class=\"m-chart\" href=\"#/chart/AAPL\">Its chart</a>", string.Empty, StringComparison.Ordinal), Mast(daily));

            // Each volume bar in the hue of its candle's close on the one before it, worked from the stored closes, the
            // first flat.
            Assert.Equal(
                bars.Select((bar, at) => at == 0 ? "flat" : bar.Close > bars[at - 1].Close ? "up" : bar.Close < bars[at - 1].Close ? "down" : "flat"),
                Regex.Matches(daily, "<rect class=\"volume vol-([a-z]+)\"").Select(match => match.Groups[1].Value));

            // Each report and ex-dividend mark on the candle holding its session, the marks the name page's chart draws
            // over the same sessions: AAPL's four reports and four ex-dividend dates in the fixture's stored year.
            var spans = Regex.Matches(daily, "<g class=\"candle\" data-at=\"([0-9]+)\" data-first=\"([0-9-]+)\" data-last=\"([0-9-]+)\"")
                .ToDictionary(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), match => (First: Day(match.Groups[2].Value), Last: Day(match.Groups[3].Value)));
            var marks = Regex.Matches(daily, "<g class=\"ev-mark (ev-[a-z]+)\" data-kind=\"[^\"]+\" data-session=\"([0-9-]+)\" data-at=\"([0-9]+)\"")
                .Select(match => (Kind: match.Groups[1].Value, Session: Day(match.Groups[2].Value), At: int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture)))
                .ToArray();

            Assert.Equal(4, marks.Count(mark => mark.Kind == "ev-report"));
            Assert.Equal(4, marks.Count(mark => mark.Kind == "ev-dividend"));
            Assert.All(marks, mark => Assert.InRange(mark.Session, spans[mark.At].First, spans[mark.At].Last));
            Assert.Equal(
                Regex.Matches(name, "<g class=\"ev-mark (ev-[a-z]+)\" data-kind=\"[^\"]+\" data-session=\"([0-9-]+)\"").Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}").Order(StringComparer.Ordinal),
                marks.Select(mark => FormattableString.Invariant($"{mark.Kind} {mark.Session:yyyy-MM-dd}")).Order(StringComparer.Ordinal));

            // The line above the chart reads the newest candle, worked from its stored bar, as the candle's own reading
            // carries it; and the shell's script reads the candle under the pointer and the newest once the pointer leaves.
            var raw = await client.GetStringAsync("/screens/chart/AAPL");
            var newest = bars[^1];
            var reading = Regex.Match(raw, "<p class=\"chart-reading\" aria-live=\"polite\">(.*?)</p>").Groups[1].Value;

            Assert.StartsWith(FormattableString.Invariant($"{newest.Session:d MMM yyyy}: open ${newest.Open:#,##0.00}, high ${newest.High:#,##0.00}, low ${newest.Low:#,##0.00}, close ${newest.Close:#,##0.00}, volume {newest.Volume:N0}"), reading, StringComparison.Ordinal);
            Assert.Equal(reading, WebUtility.HtmlDecode(Regex.Matches(raw, "<g class=\"candle\"[^>]* data-reading=\"([^\"]*)\"")[^1].Groups[1].Value));

            var shell = await client.GetStringAsync("/");

            Assert.Contains("reading.innerHTML = candle.getAttribute('data-reading');", shell, StringComparison.Ordinal);
            Assert.Contains("event.target.closest('.candle-chart .candle')", shell, StringComparison.Ordinal);

            // The night's bands behind the candles, hidden until the page's toggle shows them in the browser.
            Assert.Equal(
                Scalar(store, "SELECT COUNT(*) FROM level WHERE ticker = 'AAPL' AND as_of = (SELECT MAX(as_of) FROM level WHERE ticker = 'AAPL');"),
                long.Parse(Regex.Match(daily, "<g class=\"level-bands\" data-bands=\"([0-9]+)\">").Groups[1].Value, CultureInfo.InvariantCulture));
            Assert.Contains("data-bands-toggle aria-pressed=\"false\">Show the night's levels</button>", daily, StringComparison.Ordinal);
            Assert.Contains(".candle-chart .level-bands{display:none} .chart-fig.bands-on .candle-chart .level-bands{display:inline}", shell, StringComparison.Ordinal);
            Assert.Contains("figure.classList.toggle('bands-on', on);", shell, StringComparison.Ordinal);

            // The daily chart reads no pulled bar: with sessions pulled before the store's first, the daily chart draws
            // the stored sessions alone and the weekly chart reads the pulled ones; with the pulled bars' table renamed
            // the daily chart still answers and the weekly one does not.
            var first = bars[0];

            for (var at = 1; at <= 30; at++)
            {
                var day = first.Session.AddDays(-at);

                if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                {
                    store.Execute(FormattableString.Invariant($"INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES ('AAPL', '{day:yyyy-MM-dd}', '{first.Close}', '{first.Close}', '{first.Close}', '{first.Close}', '{first.Close}', 1000, 'history-pull-chart');"));
                }
            }

            store.Execute(FormattableString.Invariant($"INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES ('AAPL', '{first.Session:yyyy-MM-dd}', '{first.Close}', '{first.Close}', '{first.Close}', '{first.Close}', '{first.Close}', 1000, 'history-pull-chart');"));

            var dailyAgain = await client.GetStringAsync("/screens/chart/AAPL?interval=daily");
            var monthly = await client.GetStringAsync("/screens/chart/AAPL?interval=monthly");

            // The chart's own card, apart from the report's chart of its levels under Value and technicals.
            Assert.Equal(bars.Count, Regex.Matches(Regex.Match(dailyAgain, "<section class=\"card\"[^>]*data-card=\"chart-page-chart\".*?</section>", RegexOptions.Singleline).Value, "<g class=\"candle\"").Count);
            Assert.Contains(FormattableString.Invariant($"<g class=\"candle\" data-at=\"0\" data-first=\"{first.Session:yyyy-MM-dd}\""), dailyAgain, StringComparison.Ordinal);
            Assert.True(
                Day(Regex.Match(monthly, "<g class=\"candle\" data-at=\"0\" data-first=\"([0-9-]+)\"").Groups[1].Value) < first.Session,
                "The monthly chart reads the sessions pulled before the store's first.");
            Assert.Contains("the pull history-pull-chart", WebUtility.HtmlDecode(monthly), StringComparison.Ordinal);

            store.Execute("ALTER TABLE pulled_bar RENAME TO pulled_bar_kept;");

            // A route the store cannot answer either fails its request or is refused, which the host may raise instead.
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

            Assert.True(await Answers("/screens/chart/AAPL"), "The daily chart answers with no pulled bars' table.");
            Assert.False(await Answers("/screens/chart/AAPL?interval=weekly"), "The weekly chart reads the pulled bars' table.");

            store.Execute("ALTER TABLE pulled_bar_kept RENAME TO pulled_bar;");
        }
    }

    // Every link that opens a stock opens its chart page: no stock link on Tonight, Universe, Researched, the Queue, the
    // Watch list or paper trading opens the name page, the shell's search opens the chart page, and the
    // report links the selected name and a row carry still open the report.
    [Fact]
    public async Task EveryLinkThatOpensAStockOpensItsChartPageAndAReportLinkItsReport()
    {
        using var store = await FixtureExpectations.WithListings();

        // A name watched, one holding a written section and one waiting in the queue, so the Watch list, Researched and
        // the Queue each draw a stock.
        store.Execute("INSERT INTO watch_list (ticker, added_at) VALUES ('AAPL', '2026-09-08T22:00:00Z');");
        store.Execute($"INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) VALUES ('MSFT', '{MarkRenderer.TheRisks}', 1, '2026-09-08', 'a writer', 'accepted', 'A sentence.', '[]', NULL);");
        store.Execute("INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES ('NFLX', '2026-09-08T22:30:00Z', 'name', 'paid', 'outstanding');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var screens = new[] { "/screens/tonight", "/screens/universe", "/screens/researched", "/screens/queue", "/screens/watch", "/screens/paper" };
        var counts = new List<string>();

        foreach (var route in screens)
        {
            var markup = WebUtility.HtmlDecode(await client.GetStringAsync(route));

            Assert.DoesNotMatch("<a class=\"(name-link|tk|nm|peer-link)\" href=\"#/name/", markup);

            // From the 19.3 correction of 2026-10-17 no link names a stock to select its row: a row selects itself, and its
            // ticker opens the chart page.
            Assert.DoesNotMatch("<a [^>]*href=\"#/night/[^\"]*\\?name=", markup);
            counts.Add($"{route} {Regex.Matches(markup, "href=\"#/chart/[A-Z.]+(\"|\\?(?!tab=business\"))").Count}");
        }

        // Tonight's four names and Universe's four, the one each of Researched, the Queue and the Watch list hold here;
        // paper trading holds no trade in this store, and its tests read each trade's link.
        Assert.Equal(
            ["/screens/tonight 4", "/screens/universe 4", "/screens/researched 1", "/screens/queue 1", "/screens/watch 1", "/screens/paper 0"],
            counts);

        var shell = await client.GetStringAsync("/");

        // A result of the search links the stock's page and opens it, in the one address.
        Assert.Contains("function stockHref(ticker) { return '#/chart/' + encodeURIComponent(ticker); }", shell, StringComparison.Ordinal);
        Assert.Contains("location.hash = stockHref(ticker);", shell, StringComparison.Ordinal);
        Assert.Contains("const response = await fetch('/screens/chart/' + ticker + (query ? '?' + query : ''));", shell, StringComparison.Ordinal);

        // The report links on a row of the list keep opening the report, under The business on the stock's one page, and none
        // opens the name page that stood apart.
        // see: A stock's one page holds its plans and trades alone under the first tab and every link to the stock's name opens it
        var tonight = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/tonight"));

        Assert.Matches("<a class=\"open[^\"]*\" href=\"#/chart/[A-Z.]+\\?tab=business\"", tonight);
        Assert.DoesNotMatch("<a class=\"open[^\"]*\" href=\"#/chart/[A-Z.]+\"", tonight);
        Assert.DoesNotMatch("<a class=\"open[^\"]*\" href=\"#/name/", tonight);
    }

    // The column naming the newest close and each plan price is as wide as the longest of them, so every label ends inside
    // the picture at the legend's measure of a character, 7.2: a target of 129.57 and one of 1,234.56 each stand whole,
    // and a chart naming its close alone keeps the name page's column of 86.
    [Fact]
    public void TheColumnNamingThePlansPricesHoldsTheLongestOfThemInsideThePicture()
    {
        var marks = new MarkRenderer();
        var first = new DateOnly(2026, 9, 1);

        IReadOnlyList<ChartCandle> Candles(decimal close) =>
        [
            .. Enumerable.Range(0, 30).Select(at => new ChartCandle(first.AddDays(at), first.AddDays(at), close, close * 1.25m, close * 0.85m, close, 1_000, null, null, null)),
        ];

        foreach (var (close, plan, target) in new[]
        {
            (109.52m, new ChartPlan("Earnings drift", 109.52m, 101.50m, 129.57m), "target 129.57"),
            (1_150m, new ChartPlan("Earnings drift", 1_150m, 1_111.11m, 1_234.56m), "target 1,234.56"),
        })
        {
            var svg = marks.CandleChart("T", "daily", Candles(close), [], [plan], []);
            var wide = double.Parse(Regex.Match(svg, "<svg [^>]*viewBox=\"0 0 ([0-9.]+) ").Groups[1].Value, CultureInfo.InvariantCulture);
            var labels = Regex.Matches(svg, "<text class=\"(?:m-tick plan-tick-[a-z]+|m-nowtag-t)\" x=\"([0-9.]+)\"[^>]*>([^<]+)</text>");

            Assert.Contains(target, labels.Select(label => label.Groups[2].Value));
            Assert.All(labels, label => Assert.True(
                double.Parse(label.Groups[1].Value, CultureInfo.InvariantCulture) + (label.Groups[2].Value.Length * 7.2) <= wide,
                $"\"{label.Groups[2].Value}\" runs past the chart's edge at {wide}."));
        }

        Assert.Equal(86, MarkRenderer.PriceColumn(54m, []));

        // What a line says when it is pointed at carries its price's dollar sign.
        Assert.Contains(
            "<title>Earnings drift buys at the next open, planned from $1,150.00</title>",
            marks.CandleChart("T", "daily", Candles(1_150m), [], [new ChartPlan("Earnings drift", 1_150m, 1_111.11m, 1_234.56m)], []),
            StringComparison.Ordinal);
    }

    // Tonight's plan: where a rule lists the stock on the newest night, its buy, stop and target drawn as lines across the
    // chart with the rule's name, read off the night's decision cards over the universes' store: the S&P 400's breakout
    // listing M1 at a buy of 50 and a stop of 47 with a trail and no target, the S&P 600's pullback listing S2 at 50, 48
    // and 54, and a stock no rule lists drawing no line.
    [Fact]
    public async Task TheChartPageDrawsTonightsPlanAsLinesWithTheRulesNameAndAStockNoRuleListsNone()
    {
        using var store = UniversesStore();

        // The session before the night for every member, so each chart holds the two candles it draws from.
        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
            "SELECT ticker, '2026-10-01', '49', '50', '48', '49', 900000, 'test', '2026-10-01T21:00:00Z', '49' FROM membership;");
        store.Execute(
            "INSERT INTO index_family_night (index_code, session_date, members, breadth, market_open, settings, rebalanced) VALUES " +
            $"('SML', '{IndexNight}', 2, 0.5, 1, '{EquityBrief.Worker.Indices.IndexFamilies.Settings("SML")}', 0);");
        store.Execute(
            "INSERT INTO index_family_result (index_code, session_date, ticker, family, passed, place, entry, stop, target, trail, cap, order_by, reason) VALUES " +
            $"('SML', '{IndexNight}', 'S2', 'pullback', 1, 1, '50', '48', '54', NULL, 20, 2.0, NULL);");
        store.Execute(
            "INSERT INTO index_family_pick (index_code, session_date, ticker, family, state, place, also, held_index, held_family, held_night) VALUES " +
            $"('SML', '{IndexNight}', 'S2', 'pullback', 'listed', 1, '[]', NULL, NULL, NULL);");

        await new EquityBrief.Worker.Cards.DecisionCards(new WaitedClock(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero)), store.DatabaseFile).RunAsync("cards");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string[]> Lines(string ticker) =>
        [
            .. Regex.Matches(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/chart/{ticker}")), "<line class=\"plan-line plan-([a-z]+)\" data-rule=\"([^\"]+)\" data-kind=\"[a-z]+\" data-price=\"([^\"]+)\"")
                .Select(match => $"{match.Groups[1].Value} {match.Groups[3].Value} {match.Groups[2].Value}"),
        ];

        // From 24.58 M1's lines are its live order's, named as every page names the rule; S2's card stands with no account's order
        // behind it, and its lines are the card's.
        var breakout = EquityBrief.Core.Paper.SetupNames.ShortOf("breakout");
        const string pullback = "Bounce in an uptrend";

        Assert.Equal([$"buy 50 {breakout}", $"stop 47 {breakout}"], await Lines("M1"));
        Assert.Equal([$"buy 50 {pullback}", $"stop 48 {pullback}", $"target 54 {pullback}"], await Lines("S2"));
        Assert.Empty(await Lines("AAA"));
    }

    // The read surface keeps each route's times in memory: the median over an odd and an even count, the newest times
    // alone once a route holds more than it keeps, the chart page's route named by its interval, and the Run page drawing
    // the slowest routes with their counts, medians and slowest times since the surface started.
    [Fact]
    public async Task TheReadSurfaceTimesEveryRequestAndTheRunPageDrawsTheSlowestSinceItStarted()
    {
        Assert.Equal(2d, RouteTimes.Median([3d, 1d, 2d]));
        Assert.Equal(2.5d, RouteTimes.Median([4d, 1d, 2d, 3d]));

        var times = new RouteTimes(FixedClock.At(new DateTimeOffset(2026, 10, 16, 7, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));

        for (var at = 0; at < RouteTimes.KeptARoute + 5; at++)
        {
            times.Record("/screens/tonight/{night?}", at < 5 ? 10_000d : 1d);
        }

        times.Record("/screens/chart/{ticker} weekly", 40d);
        times.Record("/screens/chart/{ticker} weekly", 60d);

        var slowest = times.Slowest();

        Assert.Equal(
            [new RouteTime("/screens/chart/{ticker} weekly", 2, 50d, 60d), new RouteTime("/screens/tonight/{night?}", RouteTimes.KeptARoute, 1d, 1d)],
            slowest);
        Assert.Equal(new DateTimeOffset(2026, 10, 16, 7, 0, 0, TimeSpan.Zero), times.Since);

        using var store = await FixtureExpectations.WithListings();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        await client.GetStringAsync("/screens/chart/AAPL?interval=monthly");
        await client.GetStringAsync("/screens/tonight");

        var replayed = Stamp(((IClock)FixedClock.At(Instant, SessionZones.UnitedStates)).SessionDateAt(Instant));
        var run = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/run/{replayed}"));
        var table = Regex.Match(run, "<table class=\"list-table route-times\".*?</table>", RegexOptions.Singleline).Value;

        Assert.Matches("<tr data-route=\"/screens/chart/\\{ticker\\} monthly\" data-requests=\"1\" data-median=\"[0-9.]+\" data-slowest=\"[0-9.]+\">", table);
        Assert.Matches("<tr data-route=\"/screens/tonight/\\{night\\?\\}\" data-requests=\"1\"", table);
        Assert.Contains("<td>A stock's chart, monthly</td>", table, StringComparison.Ordinal);
        Assert.Contains("<td>Plans</td>", table, StringComparison.Ordinal);
        Assert.DoesNotContain("{", SiteSweep.Visible(table), StringComparison.Ordinal);
        Assert.Contains("Every page's time", run, StringComparison.Ordinal);

        // The times are the app's since it started, which the card says in the reader's own time.
        Assert.Matches("<p class=\"card-summary\" data-route-times-since>Every page asked for since the app started at [0-9]{1,2}:[0-9]{2}.[ap]m ET on [0-9]{1,2} [A-Z][a-z]{2}\\.</p>", run);
    }
}
