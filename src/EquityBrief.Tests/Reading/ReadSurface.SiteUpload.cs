using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cloudflare;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;

namespace EquityBrief.Tests.Reading;

// The public copy's newest upload, said in its own row of the Run page's list and on no other page: a failed attempt needs a look, and
// a copy behind the newest night says so and needs none.
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public partial class ReadSurface
{
    const string UploadRow = "task-equitybrief-publish";

    // The copy sent at 00:58 in New York on 12 November with the night of the 11th, and an attempt on the 17th the check refused,
    // beside the upload's own task where the scheduler has been read and as a row of its own where it has not.
    // see: The read-only copy states no multiple of the risk and retries an upload only the network failed, and Home says when it was last uploaded
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheRunPagesListSaysWhenThePublicCopyWasLastUploadedAndNeedsALookWhereTheNewestAttemptFailed(bool schedulerRead)
    {
        using var root = new TemporaryDirectory();

        Tools.ScheduledTasksTests.Written(
            root.Path,
            [.. Tools.ScheduledTasksTests.Tasks.Select(line => line.Replace("EquityBrief publish\ton\t2026-12-04T06:50:00Z\t1", "EquityBrief publish\ton\t2026-12-04T06:50:00Z\t0", StringComparison.Ordinal))],
            Tools.ScheduledTasksTests.Changes,
            Tools.ScheduledTasksTests.Starts);

        const string LastSent = "The public copy was last uploaded at 12:58 am ET on 12 Nov 2026, with the night of 11 Nov 2026.";
        var zone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);
        var schedule = schedulerRead ? ScheduledTasks.Read(root.Path) : null;
        var ended = schedulerRead ? "Ended well. " : string.Empty;
        var sent = SiteUpload.Succeeded(new DateTimeOffset(2026, 11, 12, 5, 58, 0, TimeSpan.Zero), new DateOnly(2026, 11, 11), "https://a.equitybrief.pages.dev");
        var refused = SiteUpload.FailedAfter(sent, new DateTimeOffset(2026, 11, 17, 20, 48, 0, TimeSpan.Zero), "the check found words of the method on 9 pages of the copy, so nothing was sent");

        (string Found, bool Warns) Row(SiteUpload? record, int night)
        {
            var row = Assert.Single(
                StatusScreen.Rows(schedule, [], [], [], UtcAt("2026-12-04T13:00:00Z"), zone, upload: (new SiteUploadView(record, zone), new DateOnly(2026, 11, night))),
                row => row.Key == UploadRow);

            return (row.Found, row.Warns);
        }

        Assert.Equal((ended + LastSent, false), Row(sent, 11));
        Assert.Equal((ended + LastSent + " It is behind the newest night, 17 Nov 2026.", false), Row(sent, 17));
        Assert.Equal((ended + "No upload of the public copy is recorded yet.", false), Row(null, 17));
        Assert.Equal(
            (ended + LastSent + " It is behind the newest night, 17 Nov 2026. The newest attempt, at 3:48 pm ET on 17 Nov 2026, failed: the check found words of the method on 9 pages of the copy, so nothing was sent.", true),
            Row(refused, 17));
    }

    // A failed upload recorded beside the store: said in its row of Run's list and on neither Home nor Plans.
    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    [Fact]
    public async Task AFailedUploadOfThePublicCopyIsSaidOnTheRunPageAlone()
    {
        using var store = SweptNight();

        SiteUpload.FailedAfter(null, UtcAt("2026-12-04T06:50:00Z"), "Cloudflare could not be reached").Write(store.Root);

        using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-12-04T13:00:00Z"), SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

        Assert.Contains("No upload of the public copy is recorded yet. The newest attempt, at 1:50 am ET on 4 Dec 2026, failed: Cloudflare could not be reached.", Blocks(run, $"<details class=\"sb-row sb-warns\" id=\"status-{UploadRow}\".*?</details>").Single(), StringComparison.Ordinal);

        foreach (var route in new[] { "/screens/home", "/screens/tonight" })
        {
            Assert.DoesNotContain("Cloudflare could not be reached", WebUtility.HtmlDecode(await client.GetStringAsync(route)), StringComparison.Ordinal);
        }
    }
}
