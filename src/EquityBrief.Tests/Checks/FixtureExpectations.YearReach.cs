using EquityBrief.Core.Ledger;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a night whose stored year holds fewer sessions than the year's high, its low and beta reach reads
// them over the sessions it read before the year, each the figure the whole series gives at the same session, and none
// where it read none.
// see: The year's high and low and beta on a night's ledger rows read the sessions before a short year
public partial class FixtureExpectations
{
    [Fact]
    public void ANightsLedgerRowReadsTheYearsHighLowAndBetaOverTheSessionsBeforeAShortYear()
    {
        // Four hundred sessions of one member whose close saws from 100 up to 160 and back every sixty, its high a dollar
        // over it, over an index whose
        // close saws on a week of its own, so the year's high and low and beta are each a figure and none is flat.
        var calendar = Enumerable.Range(0, 400).Select(at => new DateOnly(2025, 1, 6).AddDays(at)).ToArray();
        var bars = calendar.Select((session, at) =>
        {
            var close = 100m + (at % 60) + ((at % 3) * 0.5m);

            return new SweepBar(session, close + 1m, close - 1m, close, 1_000_000, close, close);
        }).ToArray();
        var market = new LedgerMarket(new Dictionary<string, IReadOnlyList<(DateOnly, double)>>(StringComparer.Ordinal)
        {
            [LedgerMarket.Index] = [.. calendar.Select((session, at) => (session, 100.0 + (at % 7)))],
        });

        double?[] Newest(DateOnly[] days, SweepBar[] held, SweepBar[]? before)
        {
            var sessionAt = days.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
            var series = new[] { SweepColumns.Series(new SweepName("AAA", held, [(null, null)], [], YearBefore: before), sessionAt) };
            var sessions = SweepColumns.Sessions(series, days);
            var members = SweepBenchmark.On(series, days.Length);
            var closes = series[0].Bars.Select(one => Statistic.FromPrice(one.Close)).ToArray();
            var (highs, lows) = SweepIdeas.HighsAndLows(series, members, days.Length);
            var at = days.Length - 1;

            return LedgerSetups.Readings("GSPC", 0, series[0], closes, at, sessions[at], members, days, at, market,
                new LedgerContext(new Dictionary<string, IReadOnlyList<FiledIncome>>(), new Dictionary<string, string?>(), highs, lows));
        }

        static double? Of(double?[] readings, string column) => readings[LedgerReadings.IndexOf(column)];

        string[] reached = ["high_ratio", "low_ratio", "beta"];

        // The whole series, and its newest 250 sessions alone with and without the 50 before them.
        var whole = Newest(calendar, bars, null);
        var shortYear = Newest(calendar[150..], bars[150..], bars[100..150]);
        var unread = Newest(calendar[150..], bars[150..], null);

        // The newest close, 139 on the 400th session, over the year's highest high, 161 at each top of the saw.
        Assert.Equal(139.0 / 161.0, Of(whole, "high_ratio")!.Value, 9);

        Assert.All(reached, column =>
        {
            Assert.NotNull(Of(whole, column));
            Assert.Equal(Of(whole, column)!.Value, Of(shortYear, column)!.Value, 12);
            Assert.Null(Of(unread, column));
        });
    }
}
