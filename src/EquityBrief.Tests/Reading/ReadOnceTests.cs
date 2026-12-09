using EquityBrief.Api.Reading;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

public class ReadOnceTests
{
    const string Bar = "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '{0}', '10', '10', '10', '10', 1000, 'bulk', '2026-10-09T21:10:00Z', '10');";

    // AAA holds one bar when a drawing first asks for its bars, and a second is written before the drawing asks again: the
    // second ask is answered with the first's rows, the same answer; an ask with other arguments reads the store; and once the
    // drawing ends, as with none open, the store is read again and both bars are drawn.
    // see: A screen's drawing asks each read once, and keeps nothing once it is drawn
    [Fact]
    public async Task ADrawingAsksEachReadOnceAndKeepsNothingAfter()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(string.Format(System.Globalization.CultureInfo.InvariantCulture, Bar, "2026-10-08"));

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 10, 10, 2, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));

        Assert.False(ReadApi.DrawingOpen);

        using (ReadApi.OneDrawing())
        {
            var first = await read.BarsAsync("AAA", DateOnly.MinValue, DateOnly.MaxValue);

            store.Execute(string.Format(System.Globalization.CultureInfo.InvariantCulture, Bar, "2026-10-09"));

            var again = await read.BarsAsync("AAA", DateOnly.MinValue, DateOnly.MaxValue);

            Assert.True(ReadApi.DrawingOpen);
            Assert.Same(first, again);
            Assert.Single(again);
            Assert.Equal(2, (await read.BarsAsync("AAA", DateOnly.MinValue, new DateOnly(2026, 12, 31))).Count);
        }

        Assert.False(ReadApi.DrawingOpen);
        Assert.Equal(2, (await read.BarsAsync("AAA", DateOnly.MinValue, DateOnly.MaxValue)).Count);

        using (ReadApi.OneDrawing())
        {
            Assert.Equal(2, (await read.BarsAsync("AAA", DateOnly.MinValue, DateOnly.MaxValue)).Count);
        }

        // A screen asked for draws in one; a press, and an address that is no screen, in none.
        Assert.True(ReadApi.DrawsOnce("GET", "/screens/chart/AAA"));
        Assert.False(ReadApi.DrawsOnce("POST", "/screens/chart/AAA"));
        Assert.False(ReadApi.DrawsOnce("GET", "/marks/level-chart/AAA"));
    }
}
