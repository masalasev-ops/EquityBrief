using EquityBrief.Core.Chart;
using EquityBrief.Core.History;
using EquityBrief.Core.Sweep;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Ledger;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a company that took another code is read on under it, over constructed stores: the nine linked by hand, each
// from the day of its change and never at the prices of the company that holds its old code or held its new one; and a company whose
// two codes carried one price series, whose past trades go on under the later code though it is picked under the earlier no more.
// see: A company that took another code is read on under it, and a past trade held at the change goes on there
public partial class FixtureExpectations
{
    static void ChangeStore(TemporaryStore store, IEnumerable<DateOnly> calendar, IEnumerable<string> spans, IEnumerable<string> bars)
    {
        store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES " + string.Join(", ", calendar.Select(day => $"('GSPC', '{Text(day)}', '1000', '1000', '1000', '1000', 'r')")) + ";");
        store.Execute("INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES " + string.Join(", ", spans) + ";");
        store.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES " + string.Join(", ", bars) + ";");
    }

    static string ChangeSpan(string index, string ticker, DateOnly joined, DateOnly? left) =>
        $"('{index}', '{ticker}', '{Text(joined)}', {(left is { } day ? $"'{Text(day)}'" : "NULL")}, 'fund', 'r')";

    // Each company closes at 50 and 50.50 by turns for 60 days, takes its new code and falls to 35 as it gives its holders another
    // company, its index holding it for 20 days more. Its later code carries the same prices at half, or, where its earlier days are
    // another company's, that company's 30. HCP and LB hold nothing of their own, only the prices of the company that took the code
    // years later, at 9; and DLPH's and ARNC's days from the change are another company's, at 9, which another index holds. The S&P 600
    // held TCB too, to the day its code changed.
    [Fact]
    public async Task NineCompaniesAreReadOnUnderTheCodeTheyTookAndNeverAtAnotherCompanysPrices()
    {
        using var store = new TemporaryStore().Migrated();
        var calendar = Weekdays(new DateOnly(2015, 6, 1), new DateOnly(2021, 12, 31));
        (string Index, string Earlier, string Stored, string Later, string From, bool Anothers, string? Next)[] links =
        [
            ("GSPC", "ARNC", "ARNC", "HWM", "2020-04-01", false, "SML"),
            ("SML", "CMN", "CMN", "CMD", "2016-12-05", true, null),
            ("SML", "DEPO", "DEPO", "ASRT", "2018-08-15", true, null),
            ("GSPC", "DLPH", "DLPH", "APTV", "2017-12-05", false, "MID"),
            ("GSPC", "HCP", "HCP_old", "DOC", "2019-11-05", false, null),
            ("GSPC", "LB", "LB_old2", "BBWI", "2021-08-03", false, null),
            ("SML", "ROVI", "ROVI", "TIVO", "2016-09-08", true, null),
            ("SML", "SPF", "SPF", "CAA", "2015-10-01", false, null),
            ("MID", "TCB", "TCB", "TCF", "2017-05-08", true, null),
        ];
        int At(string day) => Array.IndexOf(calendar, FaultDay(day));
        static decimal Own(int at) => at % 2 == 0 ? 50m : 50.5m;
        IEnumerable<string> Bars(string code, int from, int count, Func<int, decimal> close) => Enumerable.Range(from, count).Select(at => LongBarRow(code, Text(calendar[at]), close(at)));
        var letGo = At("2017-05-08");

        ChangeStore(
            store,
            calendar,
            links.Select(link => ChangeSpan(link.Index, link.Earlier, calendar[At(link.From) - 60], calendar[At(link.From) + 20]))
                .Concat(links.Where(link => link.Next is not null).Select(link => ChangeSpan(link.Next!, link.Earlier, calendar[At(link.From) + 25], null)))
                .Append(ChangeSpan("SML", "TCB", calendar[letGo - 60], calendar[letGo])),
            links.SelectMany(link => Bars(link.Stored, At(link.From) - 60, 60, Own)
                .Concat(Bars(link.Later, At(link.From) - 60, 60, at => link.Anothers ? 30m : Own(at) / 2))
                .Concat(Bars(link.Later, At(link.From), 40, _ => link.Anothers ? 35m : 17.5m))
                .Concat(link.Next is null ? [] : Bars(link.Earlier, At(link.From), 40, _ => 9m)))
                .Concat(Bars("HCP", At("2021-12-09"), 10, _ => 9m))
                .Concat(Bars("LB", At("2021-12-09"), 10, _ => 9m)));

        var reader = new LongHistoryReader(store.DatabaseFile);

        foreach (var index in new[] { "GSPC", "MID", "SML" })
        {
            var names = (await reader.ReadAsync(index, calendar[^1])).Names;
            var joins = await reader.JoinsAsync(index, calendar[^1]);

            Assert.All(links.Where(link => link.Index == index), link =>
            {
                var from = At(link.From);
                var read = names.Single(name => name.Ticker == link.Earlier && name.MemberOn(calendar[from]));
                var closes = read.Bars.ToDictionary(bar => bar.Session, bar => bar.Close);

                Assert.Equal(
                    Enumerable.Range(from - 60, 80).Select(at => at < from ? Own(at) : 35m),
                    Enumerable.Range(from - 60, 80).Where(at => read.MemberOn(calendar[at])).Select(at => closes[calendar[at]]));
                Assert.Contains(joins, join => join.Ticker == link.Earlier && join.Other == link.Later && join.Sessions == 20
                    && join.Test is { } test && test.StartsWith(FormattableString.Invariant($"linked by hand from {link.From}"), StringComparison.Ordinal));
            });

            // The company that holds the code since is read at its own prices, on the index that holds it.
            Assert.All(links.Where(link => link.Next == index), link =>
            {
                var next = Assert.Single(names, name => name.Ticker == link.Earlier);

                Assert.Equal([9m], next.Bars.Where(bar => next.MemberOn(bar.Session)).Select(bar => bar.Close).Distinct());
                Assert.True(next.MemberOn(calendar[At(link.From) + 25]));
            });
        }

        // An index that let a company go on the day of the change holds it no more, and a trade of it held then goes on at TCF's prices.
        var gone = Assert.Single((await reader.ReadAsync("SML", calendar[^1])).Names, name => name.Ticker == "TCB");

        Assert.Equal((35m, false), (gone.Bars.Single(bar => bar.Session == calendar[letGo]).Close, gone.MemberOn(calendar[letGo])));
    }

    // OLDX's stay in the index and its prices end on 31 May 2019 and NEWX, of one filer, has carried its prices at half and carries them
    // on. A trade of OLDX held that day goes on at twice NEWX's, and OLDX is a member no more. TWIN's later code is of the same filer and
    // parts from it by turns, as two share classes do, so TWIN ends at its last price; so does ENDS, whose history is marked as ending.
    [Fact]
    public async Task AStocksPricesGoOnUnderItsLaterCodeWhereTheTwoWereOneSeriesAndItIsPickedNoMore()
    {
        using var store = new TemporaryStore().Migrated();
        var calendar = Weekdays(new DateOnly(2019, 1, 2), 160);
        var change = Array.IndexOf(calendar, new DateOnly(2019, 6, 3));
        static decimal Own(int at) => 40m + (at % 7);
        IEnumerable<string> Bars(string code, int from, int to, Func<int, decimal> close) => Enumerable.Range(from, to - from).Select(at => LongBarRow(code, Text(calendar[at]), close(at)));

        ChangeStore(
            store,
            calendar,
            [
                ChangeSpan("MID", "OLDX", calendar[0], calendar[change]), ChangeSpan("MID", "NEWX", calendar[change], null),
                ChangeSpan("MID", "TWIN", calendar[0], calendar[change]), ChangeSpan("MID", "TWIB", calendar[change], null),
                ChangeSpan("MID", "ENDS", calendar[0], calendar[change]), ChangeSpan("MID", "ENDB", calendar[change], null),
            ],
            Bars("OLDX", 0, change, Own).Concat(Bars("NEWX", 0, calendar.Length, at => Own(at) / 2))
                .Concat(Bars("TWIN", 0, change, Own)).Concat(Bars("TWIB", 0, calendar.Length, at => Own(at) / 2 * (at % 2 == 0 ? 1m : 1.001m)))
                .Concat(Bars("ENDS", 0, change, Own)).Concat(Bars("ENDB", 0, calendar.Length, at => Own(at) / 2)));
        store.Execute("INSERT INTO company (ticker, fetched_at, cik) VALUES ('OLDX', 'a', '1'), ('NEWX', 'a', '1'), ('TWIN', 'a', '2'), ('TWIB', 'a', '2'), ('ENDS', 'a', '3'), ('ENDB', 'a', '3');");
        store.Execute($"INSERT INTO session_mark (ticker, session_date, kind, says, ruled, run_id) VALUES ('ENDS', '{Text(calendar[change - 1])}', '{SessionMarking.HistoryEnds}', 'e', '2026-11-23T21:24:59Z', 'r');");

        var names = (await new LongHistoryReader(store.DatabaseFile).ReadAsync("MID", calendar[^1])).Names;
        var old = names.Single(name => name.Ticker == "OLDX");

        Assert.Equal(Enumerable.Range(0, calendar.Length).Select(Own), old.Bars.Select(bar => bar.Close));
        Assert.True(old.MemberOn(calendar[change - 1]));
        Assert.DoesNotContain(calendar[change..], old.MemberOn);
        Assert.Equal((change, change), (names.Single(name => name.Ticker == "TWIN").Bars.Length, names.Single(name => name.Ticker == "ENDS").Bars.Length));
    }

    // The S&P 500 held Arconic under ARNC until it became Howmet, and for three days after it the new Arconic that took the code. The
    // first is read to its last day and the second from its first, so no day of ARNC is two companies', which a setup's row is found by.
    [Fact]
    public async Task ACodeAnotherCompanyTookAtOnceIsReadAsOneCompanyOnEveryDay()
    {
        using var store = new TemporaryStore().Migrated();
        var calendar = Weekdays(new DateOnly(2020, 1, 2), 120);
        var change = Array.IndexOf(calendar, new DateOnly(2020, 4, 1));
        static decimal Own(int at) => 40m + (at % 7);
        IEnumerable<string> Bars(string code, int from, int to, Func<int, decimal> close) => Enumerable.Range(from, to - from).Select(at => LongBarRow(code, Text(calendar[at]), close(at)));

        ChangeStore(
            store,
            calendar,
            [ChangeSpan("GSPC", "ARNC", calendar[0], calendar[change]), ChangeSpan("GSPC", "ARNC", calendar[change], calendar[change + 3]), ChangeSpan("GSPC", "HWM", calendar[0], null)],
            Bars("ARNC", 0, change, Own).Concat(Bars("ARNC", change, calendar.Length, _ => 9m)).Concat(Bars("HWM", 0, calendar.Length, at => Own(at) / 2)));
        store.Execute("INSERT INTO company (ticker, fetched_at, cik) VALUES ('ARNC', 'a', '4281'), ('HWM', 'a', '4281');");

        var names = (await new LongHistoryReader(store.DatabaseFile).ReadAsync("GSPC", calendar[^1])).Names;
        var read = names.Where(name => name.Ticker == "ARNC").Select(name => name.Bars.Select(bar => Array.IndexOf(calendar, bar.Session)).ToArray()).ToArray();

        int[][] each = [[.. Enumerable.Range(0, change)], [.. Enumerable.Range(change, calendar.Length - change)]];

        Assert.Equal(each.Select(days => string.Join(" ", days)), read.Select(days => string.Join(" ", days)));
        Assert.Empty(LedgerParts.SharingASession(LedgerParts.Of([.. names.Select(name => name.Ticker)]), place => [.. names[place].Bars.Select(bar => Array.IndexOf(calendar, bar.Session))]));
        Assert.Equal([9m], names.Where(name => name.Ticker == "ARNC").SelectMany(name => name.Bars.Where(bar => bar.Session >= calendar[change] && name.MemberOn(bar.Session))).Select(bar => bar.Close).Distinct());
    }

    // L Brands is one company under two codes the index's lists both name. While LB trades it is counted there alone, and from its
    // change under BBWI alone, so no night holds it twice and none leaves it out.
    [Fact]
    public async Task ACompanyListedUnderBothItsCodesIsCountedOnceOnEveryDay()
    {
        using var store = new TemporaryStore().Migrated();
        var calendar = Weekdays(new DateOnly(2021, 4, 1), 180);
        var change = Array.IndexOf(calendar, new DateOnly(2021, 8, 3));
        static decimal Own(int at) => 60m + (at % 7);
        IEnumerable<string> Bars(string code, int from, int to, Func<int, decimal> close) => Enumerable.Range(from, to - from).Select(at => LongBarRow(code, Text(calendar[at]), close(at)));

        ChangeStore(
            store,
            calendar,
            [ChangeSpan("GSPC", "LB", calendar[0], calendar[change]), ChangeSpan("GSPC", "BBWI", calendar[0], null), ChangeSpan("GSPC", "AAA", calendar[0], null)],
            Bars("LB_old2", 0, change, Own).Concat(Bars("BBWI", 0, calendar.Length, at => Own(at) * 0.8m)).Concat(Bars("AAA", 0, calendar.Length, Own)));
        store.Execute("INSERT INTO company (ticker, fetched_at, cik) VALUES ('LB_old2', 'a', '701985'), ('BBWI', 'a', '701985'), ('LB', 'a', '701985');");

        var names = (await new LongHistoryReader(store.DatabaseFile).ReadAsync("GSPC", calendar[^1])).Names;
        bool Counted(string code, DateOnly day) => names.Any(name => name.Ticker == code && name.MemberOn(day));

        Assert.All(calendar, day => Assert.Equal((day < calendar[change], day >= calendar[change]), (Counted("LB", day), Counted("BBWI", day))));
    }
}
