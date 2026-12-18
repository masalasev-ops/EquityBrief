using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-05, item 3: the sweep stops between two pages where a night is due or running and keeps
// what it drew.
// see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
public partial class ReadSurface
{
    [Fact]
    public async Task TheSweepStopsBetweenTwoPagesWhereANightIsDueAndKeepsThePagesItDrewWithWhyItStopped()
    {
        using var store = SweptNight();

        const string Why = "the night is due to start at 7:00 pm ET";
        var asked = 0;
        var sweep = await SweepAsync(store, stopFor: () => ++asked > 5 ? Why : null);

        Assert.Equal(Why, sweep.Stopped);
        Assert.Equal(5, sweep.Pages.Count);

        var stopped = Assert.Single(sweep.Findings, finding => finding.Page == "the sweep");

        Assert.Equal(SiteSweepResult.Links, stopped.Kind);
        Assert.StartsWith("it stopped at a safe point, 5 of ", stopped.Words, StringComparison.Ordinal);
        Assert.EndsWith("pages found so far drawn, because " + Why, stopped.Words, StringComparison.Ordinal);

        // Asked no more once it answered, so no page is asked for after the stop.
        Assert.Equal(6, asked);

        // Kept as found, and worded as a sweep that stopped short and never as pages that drew something wrong.
        var kept = new SiteSweepResult(new DateOnly(2026, 10, 5), DateTimeOffset.UnixEpoch, SiteSweepResult.Found, sweep.Pages.Count, sweep.Assertions, [.. sweep.Findings.Where(finding => !OfItsTime(finding))]);

        Assert.Equal(("The check of every page stopped before its end on Wednesday 31 Dec.", "Stopped short"), (kept.Opening, kept.Result));
        Assert.Equal("The sweep of every page stopped short after drawing 5 pages and found nothing wrong on them:", kept.Lead);
        Assert.Equal("Not every main page was checked after the night of 5 Oct.", (kept with { Reach = SiteSweepResult.MainPages }).Opening);
        Assert.False(kept.Finished);
        Assert.Equal(SiteSweepResult.Line(stopped), Assert.Single(kept.Shown));
    }

    // A weekday's night is due from ten minutes before its usual start to fifteen after, read on the session's own day, and no
    // night is due on a Saturday or a Sunday in New York.
    [Theory]
    [InlineData("2026-12-07T23:49:00Z", false)]
    [InlineData("2026-12-07T23:50:00Z", true)]
    [InlineData("2026-12-08T00:14:00Z", true)]
    [InlineData("2026-12-08T00:15:00Z", false)]
    [InlineData("2026-12-11T23:55:00Z", true)]
    [InlineData("2026-12-12T00:05:00Z", true)]
    [InlineData("2026-12-12T23:55:00Z", false)]
    [InlineData("2026-12-13T23:55:00Z", false)]
    [InlineData("2026-12-14T00:05:00Z", false)]
    [InlineData("2026-12-08T12:00:00Z", false)]
    public void ANightIsDueFromTenMinutesBeforeItsUsualStartToFifteenAfterOnAWeekday(string at, bool due)
    {
        var zone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

        Assert.Equal(due, SiteSweep.Due(DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture), new TimeOnly(0, 0), zone));
    }

    [Fact]
    public void TheSweepStopsWhileANightHoldsItsLockAndNotOnceItHasLetGo()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var stopFor = SiteSweep.StopFor(store.Root, clock, new TimeOnly(0, 0));

        Assert.Null(stopFor());

        using (NightLock.Take(store.Root, "night-20261208T000000Z-for-2026-12-07"))
        {
            Assert.Equal("the night night-20261208T000000Z-for-2026-12-07 holds its lock", stopFor());
        }

        Assert.Null(stopFor());
        Assert.Equal("the night is due to start at 7:00 pm ET", SiteSweep.StopFor(store.Root, FixedClock.At(new DateTimeOffset(2026, 12, 7, 23, 55, 0, TimeSpan.Zero), SessionZones.UnitedStates), new TimeOnly(0, 0))());
    }
}
