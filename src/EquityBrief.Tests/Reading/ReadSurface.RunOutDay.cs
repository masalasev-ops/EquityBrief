using EquityBrief.Core.Time;
using EquityBrief.Data;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the phase 24 seventh review's first defect: a fill's reason is written by the night at an instant in UTC, and the
// night of a session writes past 7 pm New York time, which is the next day in UTC from 8 pm in winter. The day an order ran
// out is the session that night was for, never the UTC date of the write, so a Friday night's order is listed on its Friday.
// see: An order that runs out is listed to remove on its own last day, read from the session its night was for
public partial class ReadSurface
{
    [Theory]
    [InlineData("2026-10-06T00:05:00Z", "2026-10-05")]
    [InlineData("2026-10-06T05:10:00Z", "2026-10-05")]
    [InlineData("2026-10-05T21:00:00Z", "2026-10-05")]
    [InlineData("2026-10-03T00:05:00Z", "2026-10-02")]
    [InlineData("2026-10-03T05:10:00Z", "2026-10-02")]
    [InlineData("2026-10-05T14:00:00Z", "2026-10-02")]
    [InlineData("2026-12-16T00:05:00Z", "2026-12-15")]
    // Written on Thanksgiving, on Christmas and on the Monday after it before that day's close: the session is the one before.
    [InlineData("2026-11-27T01:05:00Z", "2026-11-25")]
    [InlineData("2026-12-26T01:05:00Z", "2026-12-24")]
    [InlineData("2026-12-28T14:00:00Z", "2026-12-24")]
    [InlineData("2026-09-08T00:05:00Z", "2026-09-04")]
    [InlineData("2026-10-05", "2026-10-05")]
    public void AWritesInstantIsReadAsTheSessionItsNightWasFor(string stored, string session) =>
        Assert.Equal(DateOnly.Parse(session, System.Globalization.CultureInfo.InvariantCulture), PaperReads.WrittenFor(stored));

    [Fact]
    public async Task AnOrderWhoseReasonTheNightWroteAfterMidnightUtcRanOutOnItsOwnSession()
    {
        using var store = StatesStore();
        var listed = new DateOnly(2026, 9, 30);

        store.Execute(
            "INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at) " +
            $"SELECT 'index_rule_trade', 'MID', candidate, 'M2', session_date, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'its window passed with no fill', '2026-10-06T00:05:00Z' " +
            $"FROM index_rule_trade WHERE ticker = 'M2' AND session_date = '2026-09-30';");

        var rows = await new PaperReads(store.DatabaseFile).PlannedTradesAsync("MID", new DateOnly(2026, 10, 5));
        var m2 = Assert.Single(rows, row => row.Ticker == "M2" && row.Listed == listed);

        Assert.Equal("its window passed with no fill", m2.Why);
        Assert.Equal(new DateOnly(2026, 10, 5), m2.WhyOn);
        Assert.Equal(new DateOnly(2026, 10, 5), SessionZones.SessionWrittenFor(DateTimeOffset.Parse("2026-10-06T00:05:00Z", System.Globalization.CultureInfo.InvariantCulture)));
    }
}
