using System.Net;
using EquityBrief.Api.Passes;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: the Run page's list says the morning after that an off-peak run wrote no
// report it was due to, or could not write one, and that the store was not copied, and no
// reading page says any of it.
// see: Home says the morning after that an off-peak run wrote no report it was due to or that the store was not copied
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public partial class ReadSurface
{
    static readonly StoreCopyRead NeverCopied = new(null);

    static StoreCopyRead Copied(string madeAt) => new(new StoreCopyView(UtcAt(madeAt), "a copy", "backups", 2, null, null));

    // AMZN asked for by the night of Tuesday 1 December 2026, at 8:03 in the evening in New York, with the research model's peak
    // windows ending at 04:00 and 10:00 UTC: its run is due at 04:05 UTC, 11:05 that night, and it is late two hours after.
    [Fact]
    public void AReportNoOffPeakRunWroteIsSaidTheMorningAfterWithWhy()
    {
        using var root = new TemporaryDirectory();

        var amzn = FromTheNight("AMZN", "2026-12-02T01:03:12Z");
        var ko = FromTheNight("KO", "2026-12-02T01:03:12Z");
        var morning = UtcAt("2026-12-02T13:00:00Z");

        IReadOnlyList<MorningNotice> Of(DateTimeOffset now, params RequestRow[] rows) =>
            MorningNotices.Of(rows, OffPeakLog.Newest(root.Path), NeverCopied, [Peaked], now, NewYork);

        Assert.Empty(Of(UtcAt("2026-12-02T06:04:59Z"), amzn));
        Assert.Equal(
            new MorningNotice(MorningNotices.ReportWaits, "A research report is late.", "AMZN was due in the off-peak run at 11:05 pm ET on 1 Dec. No off-peak run has been kept, so its scheduled task may be switched off."),
            Assert.Single(Of(UtcAt("2026-12-02T06:05:00Z"), amzn)));

        // A run before it was asked for is none since; two reports are named together; one being written, or a run going, says nothing.
        RunKept(root.Path, "2026-12-01T10:05:00Z", [], []).Dispose();

        var two = Assert.Single(Of(morning, amzn, ko));

        Assert.Equal(("2 research reports are late.", "AMZN and KO were due in the off-peak run at 11:05 pm ET on 1 Dec. No off-peak run has started since the one due at 11:05 pm ET on 1 Dec, so its scheduled task may be switched off."), (two.Opening, two.Says));
        Assert.Empty(Of(morning, amzn, FromTheNight("KO", "2026-12-02T01:03:12Z", ResearchRequests.Writing)));
        Assert.Empty(Of(morning, FromTheNight("AMZN", "2026-12-02T01:03:12Z", ResearchRequests.Withdrawn)));

        using (RunKept(root.Path, "2026-12-02T04:05:00Z", [(OffPeakSteps.Drain, "2026-12-02T05:00:00Z", null, 0)], []))
        {
            Assert.Empty(Of(morning, amzn));
        }

        Assert.EndsWith("The off-peak run started at 11:05 pm ET on 1 Dec was stopped before its end.", Assert.Single(Of(morning, amzn)).Says, StringComparison.Ordinal);

        using (var failed = RunKept(root.Path, "2026-12-02T10:05:00Z", [(OffPeakSteps.Drain, "2026-12-02T10:30:00Z", "2026-12-02T10:31:00Z", 4)], []))
        {
            failed.Ended(UtcAt("2026-12-02T11:00:00Z"));
        }

        Assert.EndsWith("The off-peak run started at 5:05 am ET stopped on an error, 4, while writing the queued reports.", Assert.Single(Of(morning, amzn)).Says, StringComparison.Ordinal);

        using (var clean = RunKept(root.Path, "2026-12-02T10:06:00Z", [(OffPeakSteps.Drain, "2026-12-02T10:30:00Z", "2026-12-02T10:31:00Z", 0)], []))
        {
            clean.Ended(UtcAt("2026-12-02T11:00:00Z"));
        }

        Assert.EndsWith("The off-peak run started at 5:06 am ET ended without writing it.", Assert.Single(Of(morning, amzn)).Says, StringComparison.Ordinal);
    }

    // The off-peak task of a machine whose scheduler starts it at 04:10 and 10:10 UTC, 11:10 pm and 5:10 am in New York: the lines of
    // a reading holding it with the starts named, and none of it where none is.
    static string[] OffPeakTaskRead(string? starts, string system = "windows") =>
        [$"read\t2026-12-02T12:00:02Z\t{system}", .. starts is null ? Array.Empty<string>() : [$"task\tEquityBrief offpeak\t{starts}"]];

    const string TenPastEleven = "daily|2026-10-14T04:10:00Z|0";

    const string TenPastFive = "daily|2026-10-14T10:10:00Z|0";

    // AMZN asked for by the night of 1 December, due in the run of 11:05 pm, which no run has started since: the warning names the
    // start switched off by its own time, and says what the scheduler's last reading says where the whole task is off, gone, holds
    // no start for that run, or holds it switched on. A reading naming no starts, and none at all, leave it at what it may be.
    // see: A warning that a report is late names the start that is switched off
    [Fact]
    public void TheWarningThatAReportIsLateNamesTheStartThatIsSwitchedOff()
    {
        using var root = new TemporaryDirectory();

        string Says(string[]? reading, bool kept = true)
        {
            if (reading is not null)
            {
                Tools.ScheduledTasksTests.Written(root.Path, reading, [], []);
            }

            return Assert.Single(MorningNotices.Of(
                [FromTheNight("AMZN", "2026-12-02T01:03:12Z")],
                kept ? OffPeakLog.Newest(root.Path) : null,
                NeverCopied,
                [Peaked],
                UtcAt("2026-12-02T13:00:00Z"),
                NewYork,
                schedule: ScheduledTasks.Read(root.Path))).Says;
        }

        const string Since = "AMZN was due in the off-peak run at 11:05 pm ET on 1 Dec. No off-peak run has started since the one due at 11:05 pm ET on 1 Dec, ";
        const string Ran = "2026-12-01T10:10:01Z\t0\t";

        RunKept(root.Path, "2026-12-01T10:10:00Z", [], []).Dispose();

        Assert.Equal(Since + "so its scheduled task may be switched off.", Says(null));
        Assert.Equal(Since + "and its 11:10 pm start is switched off.", Says(OffPeakTaskRead($"on\t{Ran}{TenPastFive}\t{TenPastEleven}")));
        Assert.Equal("AMZN was due in the off-peak run at 11:05 pm ET on 1 Dec. No off-peak run has been kept, and its 11:10 pm start is switched off.", Says(null, kept: false));

        // The morning's start switched off is not the one this report waited for.
        Assert.Equal(Since + "though its 11:10 pm start is switched on.", Says(OffPeakTaskRead($"on\t{Ran}{TenPastEleven}\t{TenPastFive}")));
        Assert.Equal(Since + "though its 11:10 pm start is switched on.", Says(OffPeakTaskRead($"on\t{Ran}{TenPastEleven};{TenPastFive}\t-")));
        Assert.Equal(Since + "and its scheduled task is switched off.", Says(OffPeakTaskRead($"off\t{Ran}{TenPastEleven};{TenPastFive}\t-")));
        Assert.Equal(Since + "and its scheduled task is not in the scheduler.", Says(OffPeakTaskRead(null)));

        // A line of a reading made before a reading named the starts switched off.
        Assert.Equal(Since + "and its scheduled task has no start switched on for it.", Says(OffPeakTaskRead($"on\t{Ran}{TenPastFive}")));
        Assert.Equal(Since + "so its scheduled task may be switched off.", Says(OffPeakTaskRead("on\t-\t0\t-", "launchd")));
    }

    // The same on the Run page, off the reading kept under the data root; and a page kept with the start on is drawn again once a
    // reading finds it switched off.
    [Fact]
    public async Task TheRunPageNamesTheOffPeakStartThatIsSwitchedOff()
    {
        using var store = SweptNight();

        FinishTheNight(store);
        store.Execute("INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES ('AMZN', '2026-12-02T01:03:12Z', 'night', 'paid', 'outstanding');");

        string? Standing() => MainScreens.Standing(store.Root, Path.Combine(store.Root, "none.json"), FixedClock.At(UtcAt("2026-12-02T13:00:00Z"), SessionZones.UnitedStates), [Peaked]);

        Tools.ScheduledTasksTests.Written(store.Root, OffPeakTaskRead($"on\t2026-12-02T10:10:01Z\t0\t{TenPastEleven};{TenPastFive}\t-"), [], []);

        var both = Standing();

        Tools.ScheduledTasksTests.Written(store.Root, OffPeakTaskRead($"on\t2026-12-02T10:10:01Z\t0\t{TenPastFive}\t{TenPastEleven}"), [], []);

        Assert.NotEqual(both, Standing());

        using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-12-02T13:00:00Z"), SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

        Assert.Contains(
            "<p>A research report is late. AMZN was due in the off-peak run at 11:05 pm ET on 1 Dec. No off-peak run has been kept, and its 11:10 pm start is switched off.</p>",
            Blocks(run, $"<details class=\"sb-row sb-warns\" id=\"status-{MorningNotices.ReportWaits}\".*?</details>").Single(),
            StringComparison.Ordinal);
    }

    // SEZL's pass stopped on an error at 05:35 UTC on 1 December, half past midnight in New York: said for a day, and not once it is
    // asked for again.
    [Fact]
    public void AReportARunCouldNotWriteIsSaidForADay()
    {
        var sezl = new RequestRow("SEZL", UtcAt("2026-12-01T00:57:52Z"), ResearchRequests.FromNight, "paid", ResearchRequests.Refused, UtcAt("2026-12-01T05:35:41Z"), null, "the pass stopped on an error.");

        IReadOnlyList<MorningNotice> Of(string now, params RequestRow[] rows) => MorningNotices.Of(rows, null, NeverCopied, [Peaked], UtcAt(now), NewYork);

        Assert.Equal(
            new MorningNotice(MorningNotices.ReportRefused, "A research report was not written.", "SEZL, tried at 12:35 am ET: the pass stopped on an error."),
            Assert.Single(Of("2026-12-01T13:00:00Z", sezl)));
        Assert.Single(Of("2026-12-02T05:35:41Z", sezl));
        Assert.Empty(Of("2026-12-02T05:35:42Z", sezl));
        Assert.Empty(Of("2026-12-01T13:00:00Z", sezl, FromTheNight("SEZL", "2026-12-01T12:00:00Z", ResearchRequests.Written)));
    }

    // The store's copy is due at 07:00 UTC from Tuesday to Saturday, 2 in the morning in New York. Copied last on 21 November, it is
    // said from 09:00 UTC on Tuesday the 24th, the first morning a copy was missed, until one is made.
    [Fact]
    public void AStoreNotCopiedAtItsRunIsSaidTheFirstMorning()
    {
        static IReadOnlyList<MorningNotice> Of(string now, StoreCopyRead copies) => MorningNotices.Of([], null, copies, [Peaked], UtcAt(now), NewYork);

        var last = Copied("2026-11-21T07:04:00Z");

        Assert.Empty(Of("2026-11-24T08:59:59Z", last));
        Assert.Equal(
            new MorningNotice(MorningNotices.StoreNotCopied, "The store was not copied.", "Its copy was due at 2:00 am ET. No copy has started since, so its scheduled task may be switched off. The newest copy is from 21 Nov 2026."),
            Assert.Single(Of("2026-11-24T09:00:00Z", last)));
        Assert.Empty(Of("2026-11-24T13:00:00Z", Copied("2026-11-24T07:20:00Z")));

        // No copy is due on a Sunday or a Monday, so Saturday's stands for both.
        Assert.Empty(Of("2026-11-23T20:00:00Z", last));

        // One waiting or copying is no notice; one ended before it finished, and one that made none, are said with why.
        var view = last.Newest!;

        Assert.Empty(Of("2026-11-24T13:00:00Z", new(view with { StartedAt = UtcAt("2026-11-24T07:00:00Z") })));
        Assert.Contains("The copy started at 2:00 am ET was ended before it finished. ", Assert.Single(Of("2026-11-24T13:00:00Z", new(view with { StartedAt = UtcAt("2026-11-24T07:00:00Z"), Gone = true }))).Says, StringComparison.Ordinal);
        Assert.Contains("The copy tried at 2:01 am ET was not made: the disk was full. ", Assert.Single(Of("2026-11-24T13:00:00Z", new(view with { FailedAt = UtcAt("2026-11-24T07:01:00Z"), Failed = "the disk was full" }))).Says, StringComparison.Ordinal);

        // A store no copy has been recorded of is the Run page's own line.
        Assert.Empty(Of("2026-11-24T13:00:00Z", NeverCopied));
    }

    // Both notices as rows of the Run page's list that need a look, counted by the bar's light and said on neither Home nor Plans, and
    // neither once AMZN is written and a copy made; and a page kept before a run's time is drawn again after it though nothing was
    // written between.
    [Fact]
    public async Task TheRunPagesListHoldsWhatARunOvernightDidNotDoAndNoReadingPageSaysIt()
    {
        using var store = SweptNight();

        FinishTheNight(store);
        store.Execute("INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES ('AMZN', '2026-12-02T01:03:12Z', 'night', 'paid', 'outstanding');");
        CopyRow(store, "2026-11-21T07:04:00Z");

        // Each surface starts a minute after the one before, since a start is a row of its own instant.
        var starts = 0;

        async Task<string> Page(string route)
        {
            using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-12-02T13:00:00Z").AddMinutes(starts++), SessionZones.UnitedStates));
            using var client = host.CreateClient();

            return WebUtility.HtmlDecode(await client.GetStringAsync(route));
        }

        const string Late = "<p>A research report is late. AMZN was due in the off-peak run at 11:05 pm ET on 1 Dec. ";
        var run = await Page("/screens/run");
        var looked = LookedAt(run);

        Assert.Equal([MorningNotices.ReportWaits, MorningNotices.StoreNotCopied], looked);

        var late = Blocks(run, $"<details class=\"sb-row sb-warns\" id=\"status-{MorningNotices.ReportWaits}\".*?</details>").Single();

        Assert.Contains(Late, late, StringComparison.Ordinal);
        Assert.Contains("<p><a href=\"#/queue\">See the queue and the run's log.</a></p>", late, StringComparison.Ordinal);
        Assert.Contains("<p>The store was not copied. Its copy was due at 2:00 am ET. ", Blocks(run, $"<details class=\"sb-row sb-warns\" id=\"status-{MorningNotices.StoreNotCopied}\".*?</details>").Single(), StringComparison.Ordinal);
        Assert.Equal("{\"needs\":2,\"words\":\"2 need a look\"}", await Page(SinglePageApp.LightRoute));

        foreach (var route in new[] { "/screens/home", "/screens/tonight" })
        {
            var page = await Page(route);

            Assert.DoesNotContain("AMZN was due", page, StringComparison.Ordinal);
            Assert.DoesNotContain("The store was not copied", page, StringComparison.Ordinal);
            Assert.DoesNotContain("role=\"alert\"", page, StringComparison.Ordinal);
        }

        store.Execute("UPDATE research_request SET state = 'written', settled_at = '2026-12-02T12:00:00Z' WHERE ticker = 'AMZN';");
        CopyRow(store, "2026-12-02T07:04:00Z");

        Assert.Empty(LookedAt(await Page("/screens/run")));
        Assert.Equal("{\"needs\":0,\"words\":\"All running\"}", await Page(SinglePageApp.LightRoute));

        string? At(string instant) => MainScreens.Standing(store.Root, Path.Combine(store.Root, "none.json"), FixedClock.At(UtcAt(instant), SessionZones.UnitedStates), [Peaked]);

        Assert.Equal(At("2026-12-02T06:06:00Z"), At("2026-12-02T08:59:00Z"));
        Assert.NotEqual(At("2026-12-02T06:04:00Z"), At("2026-12-02T06:06:00Z"));
        Assert.NotEqual(At("2026-12-02T08:59:00Z"), At("2026-12-02T09:01:00Z"));
    }

    // The rows of the Run page's list that need a look, by their keys in the order drawn.
    static IReadOnlyList<string> LookedAt(string run) =>
        [.. System.Text.RegularExpressions.Regex.Matches(run, "<details class=\"sb-row sb-warns\" id=\"status-([^\"]+)\"").Select(row => row.Groups[1].Value)];

    // The scheduled tasks on the Run page in a table, and a row of its list for each that needs the operator, over the machine worked
    // by hand in the tests of the reading: the public copy's upload ended in an error, the store's copy off, the afternoon's fill
    // check not started and the Sunday research in no scheduler. Home says none of it.
    // see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
    [Fact]
    public async Task TheRunPageListsEveryScheduledTaskAndEachThatNeedsTheOperatorAsARowOfItsList()
    {
        using var store = SweptNight();
        var starts = 0;

        async Task<string> Page(string route)
        {
            using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-12-04T13:00:00Z").AddMinutes(starts++), SessionZones.UnitedStates));
            using var client = host.CreateClient();

            return WebUtility.HtmlDecode(await client.GetStringAsync(route));
        }

        // A machine whose scheduler was never read says so, and no task of it needs a look.
        var unread = await Page("/screens/run");

        Assert.Contains("<p class=\"degraded\" data-schedule=\"unread\">The scheduler has not been read yet. It is read as the next scheduled job starts.</p>", unread, StringComparison.Ordinal);
        Assert.DoesNotContain(LookedAt(unread), row => row.StartsWith("task-", StringComparison.Ordinal));

        Tools.ScheduledTasksTests.Written(store.Root, Tools.ScheduledTasksTests.Tasks, Tools.ScheduledTasksTests.Changes, Tools.ScheduledTasksTests.Starts);

        var (home, run) = (await Page("/screens/home"), await Page("/screens/run"));

        Assert.Equal(
            ["task-equitybrief-publish", "task-equitybrief-backup", "task-equitybrief-fill-check-afternoon", "task-equitybrief-research"],
            LookedAt(run).Where(row => row.StartsWith("task-", StringComparison.Ordinal)));
        Assert.Contains("<b>Switched off, found so at 3:11 pm ET on 2 Dec</b>", Blocks(run, "<details class=\"sb-row sb-warns\" id=\"status-task-equitybrief-backup\".*?</details>").Single(), StringComparison.Ordinal);

        Assert.DoesNotContain("witched off", home, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card=\"scheduled-tasks\"", home, StringComparison.Ordinal);

        var card = Blocks(run, "<section class=\"card proof-card\" id=\"scheduled-tasks\".*?</section>").Single();

        Assert.Contains("data-tasks=\"14\"", card, StringComparison.Ordinal);
        Assert.Contains("<caption>As read at 5:05 am ET</caption>", card, StringComparison.Ordinal);
        Assert.Equal(14, System.Text.RegularExpressions.Regex.Matches(card, "<tr data-task=").Count);

        // The news read before the open and each fill check a row of its own with its own last and next time, read from the time that
        // started it, and the local run one row.
        // see: Ten scheduled tasks do the system's work, the fill checks one task of three times and the local run one of its late slot
        Assert.Contains("<tr data-task=\"EquityBrief fill check before the open\" data-state=\"on\" data-warns=\"false\"><td>The news read before the open</td><td>On</td><td>8:30 am ET on 3 Dec</td><td>8:30 am ET</td></tr>", card, StringComparison.Ordinal);
        Assert.Contains("<tr data-task=\"EquityBrief fill check morning\" data-state=\"on\" data-warns=\"false\"><td>The morning's fill check</td><td>On</td><td>9:00 am ET on 3 Dec</td><td>9:00 am ET</td></tr>", card, StringComparison.Ordinal);
        Assert.Contains("<tr data-task=\"EquityBrief fill check afternoon\" data-state=\"on\" data-warns=\"true\"><td>The afternoon's fill check</td><td><b class=\"schedule-warns\">On, but did not start at 2:00 pm ET on Thu 3 Dec</b></td><td>2:00 pm ET on 2 Dec</td><td>2:00 pm ET</td></tr>", card, StringComparison.Ordinal);
        Assert.Contains("<tr data-task=\"EquityBrief fill check\" data-state=\"on\" data-warns=\"false\"><td>The fill check after the close</td><td>On</td><td>4:30 pm ET on 3 Dec<br><span class=\"muted\">ended well</span></td><td>4:30 pm ET</td></tr>", card, StringComparison.Ordinal);
        Assert.Contains("<tr data-task=\"EquityBrief localrun\" data-state=\"on\" data-warns=\"false\"><td>The local model's run</td><td>On</td><td>4:40 pm ET on 3 Dec<br><span class=\"muted\">ended well</span></td><td>4:40 pm ET</td></tr>", card, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(card, "<tr data-task=\"EquityBrief localrun"));
        Assert.Equal("<tr data-task=\"EquityBrief picker\" data-state=\"on\" data-warns=\"false\"><td>The AI stock picker</td><td>On</td><td>2:05 am ET<br>", System.Text.RegularExpressions.Regex.Match(card, "<tr data-task=\"EquityBrief picker\".*?<br>").Value);
        Assert.Contains("<tr data-task=\"EquityBrief nightly\" data-state=\"on\" data-warns=\"false\"><td>The night</td><td>On</td><td>7:00 pm ET on 3 Dec<br><span class=\"muted\">ended well</span></td><td>7:00 pm ET</td></tr>", card, StringComparison.Ordinal);
        Assert.Contains("<tr data-task=\"EquityBrief backup\" data-state=\"off\" data-warns=\"true\"><td>The store's copy</td><td><b class=\"schedule-warns\">Switched off, found so at 3:11 pm ET on 2 Dec</b></td>", card, StringComparison.Ordinal);
        Assert.Contains("<b class=\"schedule-warns\">On, but did not start at 2:00 pm ET on Thu 3 Dec</b>", card, StringComparison.Ordinal);
        Assert.Contains("<b class=\"schedule-warns\">Not in the scheduler, found so at 4:30 pm ET on 3 Dec</b>", card, StringComparison.Ordinal);
        Assert.Contains("<span class=\"muted\">ended in an error, code 1, and no log of the run was found</span>", card, StringComparison.Ordinal);
        Assert.Contains("<td>The Sunday sweep of the twenty nights</td><td>On</td><td>Not run yet</td><td>6:00 pm ET on 6 Dec</td>", card, StringComparison.Ordinal);
    }

    // The Run page opens on one board over the same machine: the tasks needing a look first, the night's row holding the night's own
    // page and its task, each card beneath its own row, and nothing above it.
    // see: The Run page opens on one board of everything that runs or checks with the rows needing a look first, and each banner opens its row
    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    [Fact]
    public async Task TheRunPageOpensOnOneBoardWithTheRowsNeedingALookFirstAndNothingAboveIt()
    {
        using var store = SweptNight();
        var starts = 0;

        async Task<string> Page(string route)
        {
            using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-12-04T13:00:00Z").AddMinutes(starts++), SessionZones.UnitedStates));
            using var client = host.CreateClient();

            return WebUtility.HtmlDecode(await client.GetStringAsync(route));
        }

        Tools.ScheduledTasksTests.Written(store.Root, Tools.ScheduledTasksTests.Tasks, Tools.ScheduledTasksTests.Changes, Tools.ScheduledTasksTests.Starts);

        var (home, run) = (await Page("/screens/home"), await Page("/screens/run"));
        var rows = System.Text.RegularExpressions.Regex.Matches(run, "<details class=\"sb-row( sb-warns)?\" id=\"status-([^\"]+)\" data-status-row=\"\\2\" data-warns=\"(true|false)\" role=\"row\"( open)?>")
            .Select(match => (Key: match.Groups[2].Value, Warns: match.Groups[3].Value == "true", Open: match.Groups[4].Success, Marked: match.Groups[1].Success))
            .ToList();

        // A row needing a look is shaded by its class, never by a selector on its flag, which an exported file's stylesheet
        // would state as a value.
        Assert.All(rows, row => Assert.Equal(row.Warns, row.Marked));

        // The page's title alone stands above the board.
        var (titled, beneath) = Cards.MastheadOf(run);

        Assert.StartsWith(titled, run, StringComparison.Ordinal);
        Assert.StartsWith($"<section class=\"card status-board\" id=\"{MarkRenderer.StatusBoardId}\" data-card=\"{MarkRenderer.StatusBoardId}\" data-rows=\"{rows.Count}\" data-warns=\"{rows.Count(row => row.Warns)}\">", beneath.TrimStart(), StringComparison.Ordinal);
        Assert.Subset(rows.TakeWhile(row => row.Warns).Select(row => row.Key).ToHashSet(), new HashSet<string> { "task-equitybrief-backup", "task-equitybrief-fill-check-afternoon", "task-equitybrief-research" });
        Assert.DoesNotContain(rows.SkipWhile(row => row.Warns), row => row.Warns);
        Assert.DoesNotContain(rows, row => row.Open);
        Assert.Equal(14 - 1 + 5 + rows.Count(row => row.Key is MarkRenderer.PricesPart or MarkRenderer.VariantsPart), rows.Count);
        Assert.Contains(rows, row => row.Key is MarkRenderer.PricesPart or MarkRenderer.VariantsPart);
        Assert.DoesNotContain(rows, row => row.Key == "task-equitybrief-nightly");

        // Nothing of the page stands outside the board: the night's own page and every card sit beneath a row.
        var board = Blocks(run, $"<section class=\"card status-board\" id=\"{MarkRenderer.StatusBoardId}\".*").Single();

        Assert.EndsWith("</div></div></section>", run, StringComparison.Ordinal);
        Assert.Equal(run.IndexOf(board, StringComparison.Ordinal) + board.Length, run.Length);
        Assert.Contains("<div class=\"night-status\"", board, StringComparison.Ordinal);
        Assert.Matches($"<details class=\"sb-row( sb-warns)?\" id=\"status-night\" data-status-row=\"night\" data-warns=\"(true|false)\" role=\"row\"><summary><span class=\"sb-what\" role=\"cell\"><i class=\"sb-dot (warn|ok)\" aria-label=\"[A-Za-z ]+\"></i>{StatusScreen.NightWhat}</span><span role=\"cell\" data-cell=\"Last\">Night of [0-9]+ [A-Z][a-z]{{2}}</span>", board);
        Assert.Contains("<div class=\"sb-detail\"><p>Its task in the computer's scheduler is EquityBrief nightly.", board, StringComparison.Ordinal);

        foreach (var (key, card) in new[] { (StatusScreen.SchedulerKey, "scheduled-tasks"), (StatusScreen.ProofKey, MarkRenderer.ProofCardId), (StatusScreen.SweepKey, MarkRenderer.SweepCardId), (StatusScreen.MainSweepKey, MarkRenderer.MainSweepCardId) })
        {
            Assert.Contains($"id=\"{card}\"", Blocks(run, $"<details class=\"sb-row(?: sb-warns)?\" id=\"status-{key}\".*?</details>").Single(), StringComparison.Ordinal);
        }

        Assert.DoesNotContain(MarkRenderer.StatusBoardId, home, StringComparison.Ordinal);

        // A night named in the address opens no row: the page is the board alone until a row is opened.
        // see: The Run page shows its board alone and each section opens in place under the row it belongs to
        var night = System.Text.RegularExpressions.Regex.Match(run, "<div class=\"night-status\" data-state=\"[^\"]+\" data-tone=\"[^\"]+\" data-session=\"([0-9-]+)\"").Groups[1].Value;
        var dated = await Page("/screens/run/" + night);

        Assert.Contains("data-status-row=\"night\"", dated, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"row\" open>", dated, StringComparison.Ordinal);
    }

    // A night's page carrying every part the board lifts: the prices and the variants become rows of their own saying what they
    // found, the comparison stands under the variants, the pages' times under the sweep, a part whose job the scheduler was not
    // read for under the night, and what is left of the page under the night alone; no row is open, and no marker is left.
    // see: The Run page shows its board alone and each section opens in place under the row it belongs to
    [Fact]
    public void EachPartOfTheRunPageStandsUnderItsOwnRowAndNoRowOpens()
    {
        var page = "<section id=\"night-own\">the night</section>"
            + MarkRenderer.BoardPart(MarkRenderer.PricesPart, "<p id=\"prices\">late</p>", "2 members missing from the day file, 1 step - not a split")
            + MarkRenderer.BoardPart(MarkRenderer.VariantsPart, "<p id=\"variants\">waiting</p>", "3 variants walked every night")
            + MarkRenderer.BoardPart(MarkRenderer.ComparePart, "<p id=\"compare\">compared</p>")
            + MarkRenderer.BoardPart(MarkRenderer.PageTimesPart, "<p id=\"times\">times</p>")
            + MarkRenderer.BoardPart(MarkRenderer.MonthlyPart, "<p id=\"monthly\">month</p>")
            + MarkRenderer.BoardPart(MarkRenderer.ReportsPart, string.Empty)
            + "<section id=\"night-tail\">tail</section>";
        var rows = StatusScreen.Rows(null, [], [], [], UtcAt("2026-12-04T13:00:00Z"), TimeZoneInfo.FindSystemTimeZoneById(SessionZones.UnitedStates), new StatusScreen.NightDrawn(null, page));
        StatusRow Row(string key) => rows.Single(row => row.Key == key);

        Assert.DoesNotContain(rows, row => row.Open);
        Assert.Equal("2 members missing from the day file, 1 step - not a split", Row(MarkRenderer.PricesPart).Found);
        Assert.Equal(StatusScreen.PricesWhat, Row(MarkRenderer.PricesPart).What);
        Assert.Equal("<p id=\"prices\">late</p>", Row(MarkRenderer.PricesPart).Detail);
        Assert.Equal("3 variants walked every night", Row(MarkRenderer.VariantsPart).Found);
        Assert.Equal("<p id=\"variants\">waiting</p><p id=\"compare\">compared</p>", Row(MarkRenderer.VariantsPart).Detail);
        Assert.EndsWith("<p id=\"times\">times</p>", Row(StatusScreen.SweepKey).Detail, StringComparison.Ordinal);
        Assert.Equal("<section id=\"night-own\">the night</section><section id=\"night-tail\">tail</section><p id=\"monthly\">month</p>", Row(StatusScreen.NightKey).Detail);
        Assert.DoesNotContain(rows, row => row.Detail.Contains("<!--board:", StringComparison.Ordinal) || row.Detail.Contains("<!--/board:", StringComparison.Ordinal));

        var board = MarkRenderer.StatusBoard(rows);

        Assert.DoesNotContain(" open>", board, StringComparison.Ordinal);
        Assert.Equal(rows.Count, System.Text.RegularExpressions.Regex.Matches(board, "<details class=\"sb-row").Count);
    }

    // The constructed night of 5 Oct run to its end, so its own row of the Run page's list needs no look.
    static void FinishTheNight(TemporaryStore store) =>
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
            $"VALUES ('night-20261005T230000Z', '{RunScreen.CloseStage}', '{StatesDay}T23:40:00Z', '{StatesDay}T23:41:00Z', 'ok', 0, 0, 0, '0', '3 name(s) computed');");

    static void CopyRow(TemporaryStore store, string at)
    {
        var name = StoreCopies.NameAt(UtcAt(at));

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
            $"VALUES ('backup-{at}', '{StoreCopies.Stage}', '{at}', '{at}', 'ok', 0, 0, 0, '0', '{{\"copy\":\"{name}\",\"folder\":\"backups\",\"kept\":[\"{name}\"]}}');");
    }
}
