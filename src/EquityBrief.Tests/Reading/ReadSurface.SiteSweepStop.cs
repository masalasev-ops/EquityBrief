using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-05, item 3: the sweep stops between two pages where a night is due or running and keeps
// what it drew, the night's sweep draws the newest night's views alone, and the twenty nights' are drawn by the Sunday job.
// see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
public partial class ReadSurface
{
    [Fact]
    public async Task TheSweepStopsBetweenTwoPagesWhereANightIsDueAndKeepsThePagesItDrewWithWhyItStopped()
    {
        using var store = SweptNight();

        const string Why = "the night is due to start at 00:00 UTC";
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

        // Kept as found, and worded as a sweep that stopped short and never as pages that drew something wrong; how long a page
        // took is the machine's while the suite runs beside it, so slow pages are left out here.
        var kept = new SiteSweepResult(new DateOnly(2026, 10, 5), DateTimeOffset.UnixEpoch, SiteSweepResult.Found, sweep.Pages.Count, sweep.Assertions, [.. sweep.Findings.Where(finding => finding.Kind != SiteSweepResult.Slow)]);

        Assert.Equal((SiteSweepResult.NotAllSwept, "Stopped short"), (kept.Opening, kept.Result));
        Assert.Equal("The sweep stopped short after drawing 5 pages and found nothing wrong on them:", kept.Lead);
        Assert.Equal(SiteSweepResult.Line(stopped), Assert.Single(kept.Shown));
    }

    [Fact]
    public async Task TheNightsSweepDrawsTheNewestNightsViewsAloneAndTheSundaySweepEachOfTheTwentyBefore()
    {
        using var store = SweptNight();

        var newest = (await new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions()).NewestNightAsync())!.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        static bool Earlier(SiteSweep.Drawn page, string newest) =>
            !page.Newest && System.Text.RegularExpressions.Regex.Matches(page.Address, @"\d{4}-\d{2}-\d{2}").Any(day => string.CompareOrdinal(day.Value, newest) < 0);

        var night = await SweepAsync(store, newestAlone: true);
        var sunday = await SweepAsync(store);

        Assert.DoesNotContain(night.Pages, page => Earlier(page, newest));
        Assert.Contains(sunday.Pages, page => Earlier(page, newest));
        Assert.True(sunday.Pages.Count > night.Pages.Count, $"{sunday.Pages.Count} against {night.Pages.Count}");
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
        Assert.Equal("the night is due to start at 00:00 UTC", SiteSweep.StopFor(store.Root, FixedClock.At(new DateTimeOffset(2026, 12, 7, 23, 55, 0, TimeSpan.Zero), SessionZones.UnitedStates), new TimeOnly(0, 0))());
    }
}
