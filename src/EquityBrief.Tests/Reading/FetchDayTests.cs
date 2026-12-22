using EquityBrief.Api.Reading;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A fetch is named by the New York day it was made on and read by that day's night: one made at 01:18 UTC on 19 Dec was made at
// 8:18 pm on 18 Dec there, so it is the fetch of 18 Dec and the night of 18 Dec reads it. One at 04:32 UTC keeps its day under
// daylight time, at 12:32 am there, and falls on the day before under standard time, at 11:32 pm, so either side of the clock
// change of 1 Nov reads it by its own New York day; one at 05:32 UTC keeps its day in December.
// see: An analyst figure is dated by the New York day it was fetched on, and its revisions by that day against the newest report
public class FetchDayTests
{
    static readonly DateOnly Dec18 = new(2026, 12, 18);

    static string Company(string ticker, string at) =>
        $"INSERT INTO company (ticker, fetched_at, cik, strong_buy, buy, hold, sell, strong_sell) VALUES ('{ticker}', '{at}', '0000000001', 1, 2, 3, 0, 0);";

    [Fact]
    public async Task AFetchIsNamedAndReadByTheNewYorkDayItWasMadeOn()
    {
        using var store = new TemporaryStore().Migrated();

        foreach (var (ticker, at) in new[]
        {
            ("EVE", "2026-12-19T01:18:00.000Z"),
            ("LATE", "2026-12-19T04:32:00.000Z"),
            ("KEEP", "2026-12-19T05:32:00.000Z"),
            ("SUMMER", "2026-10-31T04:32:00.000Z"),
            ("WINTER", "2026-11-02T04:32:00.000Z"),
        })
        {
            store.Execute(Company(ticker, at));
        }

        store.Execute("INSERT INTO fundamentals_snapshot (ticker, fetched_at, payload) VALUES ('EVE', '2026-12-19T01:18:00Z', '{}');");
        store.Execute("INSERT INTO reported_quarter (ticker, fetched_at, session_date, period_end, filing_date, revenue) VALUES ('EVE', '2026-12-19T01:18:00Z', '2026-12-18', '2026-09-30', '2026-10-30', '100');");
        store.Execute("INSERT INTO dividend_reading (ticker, fetched_at, forward_rate, last_ex_date, by_year) VALUES ('EVE', '2026-12-19T01:18:00Z', '1.08', NULL, '[]');");

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 21, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));

        Assert.Equal(Dec18, (await read.RatingsAsync("EVE", Dec18))!.Fetched);
        Assert.Null(await read.RatingsAsync("EVE", Dec18.AddDays(-1)));
        Assert.Equal(Dec18, await read.SnapshotFetchedOnAsync("EVE", Dec18));
        Assert.Null(await read.SnapshotFetchedOnAsync("EVE", Dec18.AddDays(-1)));

        // The report's quarters and the dividend's forward rate, each fetched at 8:18 pm in New York, are that day's.
        Assert.Equal(Dec18, (await read.ReportInputsAsync("EVE", Dec18, Dec18)).FetchedOn);
        Assert.Equal(1.08m, await read.ForwardRateAsync("EVE", Dec18));
        Assert.Null(await read.ForwardRateAsync("EVE", Dec18.AddDays(-1)));

        Assert.Equal(Dec18, (await read.RatingsAsync("LATE", Dec18))!.Fetched);

        Assert.Null(await read.RatingsAsync("KEEP", Dec18));
        Assert.Equal(Dec18.AddDays(1), (await read.RatingsAsync("KEEP", Dec18.AddDays(1)))!.Fetched);

        Assert.Null(await read.RatingsAsync("SUMMER", new DateOnly(2026, 10, 30)));
        Assert.Equal(new DateOnly(2026, 10, 31), (await read.RatingsAsync("SUMMER", new DateOnly(2026, 10, 31)))!.Fetched);

        Assert.Equal(new DateOnly(2026, 11, 1), (await read.RatingsAsync("WINTER", new DateOnly(2026, 11, 1)))!.Fetched);
    }
}
