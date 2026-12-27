using System.Globalization;
using EquityBrief.Core.History;
using EquityBrief.Core.Sweep;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.History;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the stored prices found false by hand, one of each kind put right as the long history reads it, worked over
// prices made up around the day the list names, and no stored bar changed.
// see: A stored price found false is put right as the long history reads it from a list by hand, and no stored bar is changed
public partial class FixtureExpectations
{
    static DateOnly FaultDay(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static SweepBar FaultBar(string day, decimal traded, decimal stored, long volume = 1000) =>
        new(FaultDay(day), stored, stored, stored, volume, stored, traded);

    static decimal[] FaultRead(string ticker, IReadOnlyList<SweepBar> bars, params SweepBar[] own) =>
        [.. LongPriceFaults.Mended(ticker, bars, _ => own).Select(bar => bar.Close)];

    // Each stock's traded and stored close the day before and the day itself, and what the day before has to read. HR's was marked down
    // a tenth on a day its price never moved. MSGS paid $7 that was never taken off. BERY's traded prices change scale by 1.089, and
    // ENSG gave half a share of another company, 1.111 in all. Each reads its own day as it stands, and once its provider has put the day
    // before right it is read as it stands too.
    [Fact]
    public void EachFalseStepIsPutRightBeforeItsDayAndOneTheProviderHasPutRightIsReadAsItStands()
    {
        (string Ticker, string Before, string Day, decimal TradedBefore, decimal StoredBefore, decimal Traded, decimal Right)[] faults =
        [
            ("HR", "2022-07-20", "2022-07-21", 30m, 27m, 30m, 30m),
            ("MSGS", "2022-10-13", "2022-10-14", 150m, 150m, 143m, 143m),
            ("BERY", "2024-10-25", "2024-10-28", 65.34m, 65.34m, 60m, 60m),
            ("ENSG", "2019-09-30", "2019-10-01", 55.55m, 55.55m, 50m, 50m),
        ];

        Assert.All(faults, one =>
        {
            Assert.Contains(LongPriceFaults.Steps, step => step.Ticker == one.Ticker && step.Day == FaultDay(one.Day));
            Assert.Equal([one.Right, one.Traded], FaultRead(one.Ticker, [FaultBar(one.Before, one.TradedBefore, one.StoredBefore), FaultBar(one.Day, one.Traded, one.Traded)]));
            Assert.Equal([one.Right, one.Traded], FaultRead(one.Ticker, [FaultBar(one.Before, one.TradedBefore, one.Right), FaultBar(one.Day, one.Traded, one.Traded)]));
        });

        // Its open, high and low move with its close, its traded price and its volume stay, and another stock's same step is its own.
        var mended = LongPriceFaults.Mended("HR", [new(FaultDay("2022-07-20"), 27.9m, 26.1m, 27m, 5000, 26.55m, 30m), FaultBar("2022-07-21", 30m, 30m)], _ => [])[0];

        Assert.Equal(new SweepBar(FaultDay("2022-07-20"), 31m, 29m, 30m, 5000, 29.5m, 30m), mended);
        Assert.Equal([27m, 30m], FaultRead("HRX", [FaultBar("2022-07-20", 30m, 27m), FaultBar("2022-07-21", 30m, 30m)]));
    }

    // Days that are another security's are left out: one false day of JWN's, HOT's without a trade, NST's under $10, and TRH's over $70
    // from 2 March 2010. ASRT's to 14 August 2018 are another company's, so its own are read from DEPO, at half, since the store holds
    // ASRT's next day at half what it traded at.
    [Fact]
    public void DaysThatAreAnotherSecuritysAreLeftOutAndTheStocksOwnReadWhereAnotherCodeHoldsThem()
    {
        Assert.Equal([49m, 51m], FaultRead("JWN", [FaultBar("2018-03-23", 49m, 49m), FaultBar("2018-03-26", 5m, 5m), FaultBar("2018-03-27", 51m, 51m)]));
        Assert.Equal([70m, 71m], FaultRead("HOT", [FaultBar("2016-09-20", 70m, 70m), FaultBar("2016-09-21", 77m, 77m, volume: 0), FaultBar("2016-09-22", 71m, 71m)]));
        Assert.Equal([40m, 10m], FaultRead("NST", [FaultBar("2008-03-03", 40m, 40m), FaultBar("2008-03-04", 9.99m, 9.99m), FaultBar("2008-03-05", 10m, 10m)]));
        Assert.Equal([80m, 60m], FaultRead("TRH", [FaultBar("2010-03-01", 80m, 80m), FaultBar("2010-03-02", 80m, 80m), FaultBar("2010-03-03", 60m, 60m)]));
        Assert.Equal(
            [15m, 15.5m, 17.5m],
            FaultRead(
                "ASRT",
                [FaultBar("2018-08-13", 9m, 9m), FaultBar("2018-08-14", 9m, 9m), FaultBar("2018-08-15", 35m, 17.5m)],
                FaultBar("2018-08-13", 30m, 30m), FaultBar("2018-08-14", 31m, 31m), FaultBar("2018-08-15", 9m, 9m)));
    }

    // Over a constructed store HR reads $30 through the reader on the days the store holds at $27, and the store's own prices are what a
    // second source's prices are held to, unchanged. VTOL's days before 12 June 2020 stand under ERA, one filer's two codes: its split of
    // one for three was never taken off, so ERA's $5 is VTOL's $15. FSB's days from 17 August 2020 are another security's, and none of
    // them is read.
    [Fact]
    public async Task TheReaderReadsThePricePutRightAndTheStoreKeepsItsOwn()
    {
        using var store = new TemporaryStore().Migrated();
        string[] days = [.. Weekdays(new DateOnly(2020, 5, 1), 640).Select(Text)];
        static string Row(string ticker, string day, decimal traded, decimal stored) =>
            FormattableString.Invariant($"('{ticker}', '{day}', '{stored}', '{stored}', '{stored}', '{stored}', '{traded}', 1000, 'r')");
        static bool Before(string day, string other) => string.CompareOrdinal(day, other) < 0;

        store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES " + string.Join(", ", days.Select(day => $"('GSPC', '{day}', '1000', '1000', '1000', '1000', 'r')")) + ";");
        store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('SML', 'HR', '{days[0]}', NULL, 'fund', 'r'), ('SML', 'VTOL', '{days[0]}', NULL, 'fund', 'r'), ('SML', 'FSB', '{days[0]}', NULL, 'fund', 'r');");
        store.Execute("INSERT INTO company (ticker, fetched_at, cik) VALUES ('ERA', '2020-01-02T00:00:00Z', '0001525221'), ('VTOL', '2026-01-02T00:00:00Z', '0001525221');");
        store.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES "
            + string.Join(", ", days.Select(day => Row("HR", day, 30m, Before(day, "2022-07-21") ? 27m : 30m))
                .Concat(days.Select(day => Before(day, "2020-06-12") ? Row("ERA", day, 5m, 5m) : Row("VTOL", day, 15m, 15m)))
                .Concat(days.Select(day => Before(day, "2020-08-17") ? Row("FSB", day, 30m, 30m) : Row("FSB", day, 9m, 9m)))) + ";");

        var reader = new LongHistoryReader(store.DatabaseFile);
        var through = FaultDay(days[^1]);
        var names = (await reader.ReadAsync("SML", through)).Names;

        Assert.Equal((days.Length, 30m, 30m), names.Single(name => name.Ticker == "HR").Bars is var hr ? (hr.Length, hr.Min(bar => bar.Close), hr.Max(bar => bar.Close)) : default);
        Assert.Equal((days.Length, 15m, 15m), names.Single(name => name.Ticker == "VTOL").Bars is var vtol ? (vtol.Length, vtol.Min(bar => bar.Close), vtol.Max(bar => bar.Close)) : default);
        Assert.Equal((days.Count(day => Before(day, "2020-08-17")), 30m, 30m), names.Single(name => name.Ticker == "FSB").Bars is var fsb ? (fsb.Length, fsb.Min(bar => bar.Close), fsb.Max(bar => bar.Close)) : default);

        Assert.Equal(27m, (await reader.CodeSeriesAsync("HR", through)).Series[0].Close);
        Assert.Equal("27", Text(store, "SELECT close FROM long_bar WHERE ticker = 'HR' ORDER BY session_date LIMIT 1;"));
    }
}
