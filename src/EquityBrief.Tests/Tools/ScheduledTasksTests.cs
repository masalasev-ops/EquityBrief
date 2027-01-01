using System.Globalization;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Tools;

// The 24.56 correction of 2026-12-04: every task the system needs, read off what tools/schedule wrote, worked by hand at 8 am in New
// York on Friday 4 December 2026 over a machine whose copy of the store was switched off, whose afternoon fill check did not start
// the day before, and whose Sunday research is in no scheduler. The fill checks are one task of
// three times, each drawn as a row of its own, the local run one task, and the verdict sums a row that follows the monthly run.
// see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
// see: Ten scheduled tasks do the system's work, the fill checks one task of three times and the local run one of its late slot
public class ScheduledTasksTests
{
    internal static readonly TimeZoneInfo NewYork = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

    internal static DateTimeOffset At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    // Windows keeps a weekly task at its wall clock and a daily one at its UTC time: the night was registered in daylight time, so its
    // 23:00 UTC then is 7 pm in New York and 00:00 UTC in December. The fill check's three times and its start before the open are
    // written out of the order of the day, as the scheduler may give them.
    internal static readonly string[] Tasks =
    [
        "read\t2026-12-04T10:05:02Z\twindows",
        "task\tEquityBrief backup\toff\t2026-11-21T07:00:01Z\t0\tweekly|2026-11-20T07:00:00Z|124",
        "task\tEquityBrief fill check\ton\t2026-12-03T21:30:01Z\t0\tweekly|2026-11-30T21:30:00Z|62;weekly|2026-12-01T14:00:00Z|62;weekly|2026-12-01T19:00:00Z|62;weekly|2026-12-02T13:30:00Z|62",
        "task\tEquityBrief localrun\ton\t2026-12-03T21:40:01Z\t0\tdaily|2026-10-18T21:40:00Z|0",
        "task\tEquityBrief monthly\ton\t2026-11-28T12:00:00Z\t0\tweekly|2026-11-07T12:00:00Z|64",
        "task\tEquityBrief nightly\ton\t2026-12-04T00:00:02Z\t0\tweekly|2026-09-14T23:00:00Z|62",
        "task\tEquityBrief offpeak\ton\t2026-12-04T10:05:01Z\t267009\tdaily|2026-10-14T04:05:00Z|0;daily|2026-10-14T10:05:00Z|0",
        "task\tEquityBrief picker\ton\t2026-12-04T07:05:01Z\t0\tweekly|2026-11-24T07:05:00Z|124",
        "task\tEquityBrief publish\ton\t2026-12-04T06:50:00Z\t1\tweekly|2026-10-29T05:50:00Z|126",
        "task\tEquityBrief site sweep\ton\t-\t267011\tweekly|2026-12-06T23:00:00Z|1",
    ];

    internal static readonly string[] Changes =
    [
        "2026-12-02T20:11:00Z\tEquityBrief backup\toff",
        "2026-12-03T21:30:02Z\tEquityBrief research\tgone",
    ];

    internal static readonly string[] Starts =
    [
        "2026-11-28T18:40:00Z\tverdict-sums",
        "2026-12-02T19:00:01Z\tfill-check --word",
        "2026-12-03T10:05:01Z\toffpeak",
        "2026-12-03T13:30:01Z\tfill-check --word",
        "2026-12-03T14:00:01Z\tfill-check --word",
        "2026-12-03T21:30:01Z\tfill-check --word",
        "2026-12-03T21:40:01Z\tlocalrun --slot late",
        "2026-12-04T00:00:02Z\tnightly",
        "2026-12-04T04:05:01Z\toffpeak",
        "2026-12-04T06:50:00Z\tpublish-site --upload",
        "2026-12-04T07:05:01Z\tjudge-pick",
        "2026-12-04T10:05:01Z\toffpeak",
    ];

    internal static void Written(string dataRoot, string[] tasks, string[] changes, string[] starts)
    {
        var folder = Path.Combine(dataRoot, ScheduledTasks.FolderName);

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ScheduledTasks.TasksFile), string.Join('\n', tasks) + "\n");
        File.WriteAllText(Path.Combine(folder, ScheduledTasks.ChangesFile), string.Join('\n', changes) + "\n");
        File.WriteAllText(Path.Combine(folder, ScheduledTasks.StartsFile), string.Join('\n', starts) + "\n");
    }

    static TaskRow Row(IReadOnlyList<TaskRow> rows, string name) => Assert.Single(rows, row => row.Task.Id == name);

    [Fact]
    public void EachTaskIsReadWithItsStateItsLastRunAndItsNext()
    {
        using var root = new TemporaryDirectory();

        Assert.Null(ScheduledTasks.Read(root.Path));
        Written(root.Path, Tasks, Changes, Starts);

        var now = At("2026-12-04T13:00:00Z");
        var rows = ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork);

        (string Name, string State, string? Found, string? Last, string? Next, string? Missed)[] expected =
        [
            ("EquityBrief nightly", "on", null, "2026-12-04T00:00:02Z", "2026-12-05T00:00:00Z", null),
            ("EquityBrief offpeak", "on", null, "2026-12-04T10:05:01Z", "2026-12-05T04:05:00Z", null),
            ("EquityBrief publish", "on", null, "2026-12-04T06:50:00Z", "2026-12-05T06:50:00Z", null),
            ("EquityBrief backup", "off", "2026-12-02T20:11:00Z", "2026-11-21T07:00:01Z", null, null),
            ("EquityBrief picker", "on", null, "2026-12-04T07:05:01Z", "2026-12-05T07:05:00Z", null),
            ("EquityBrief fill check before the open", "on", null, "2026-12-03T13:30:01Z", "2026-12-04T13:30:00Z", null),
            ("EquityBrief fill check morning", "on", null, "2026-12-03T14:00:01Z", "2026-12-04T14:00:00Z", null),
            ("EquityBrief fill check afternoon", "on", null, "2026-12-02T19:00:01Z", "2026-12-04T19:00:00Z", "2026-12-03T19:00:00Z"),
            ("EquityBrief fill check", "on", null, "2026-12-03T21:30:01Z", "2026-12-04T21:30:00Z", null),
            ("EquityBrief localrun", "on", null, "2026-12-03T21:40:01Z", "2026-12-04T21:40:00Z", null),
            ("EquityBrief research", "gone", "2026-12-03T21:30:02Z", null, null, null),
            ("EquityBrief monthly", "on", null, "2026-11-28T12:00:00Z", "2026-12-05T12:00:00Z", null),
            ("EquityBrief verdict sums", "on", null, "2026-11-28T18:40:00Z", "2026-12-05T12:00:00Z", null),
            ("EquityBrief month winners", "on", null, null, "2026-12-05T12:00:00Z", null),
            ("EquityBrief site sweep", "on", null, null, "2026-12-06T23:00:00Z", null),
        ];

        static string? Said(DateTimeOffset? at) => at?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        Assert.Equal(expected, rows.Select(row => (row.Task.Id, row.State, Said(row.FoundAt), Said(row.LastRun), Said(row.Next), Said(row.Missed))));

        // Of the fill check's four runs the scheduler's last run is the one after the close's alone, so only its row says what its
        // run came to; each other's run is read from the start written down at its time.
        Assert.Equal([null, null, null, 0L], rows.Where(row => row.Task.Name == ScheduledTasks.FillCheck).Select(row => row.LastResult));

        // The monthly run works in a month's first week alone, so after Saturday the 5th it is next due on 2 January.
        Assert.Equal("2027-01-02T12:00:00Z", Said(Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At("2026-12-05T12:30:00Z"), NewYork), "EquityBrief monthly").Next));

        // In daylight time the night's 7 pm is 23:00 UTC again, where the off-peak run keeps its UTC time.
        var spring = ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At("2027-03-15T13:00:00Z"), NewYork);

        Assert.Equal("2027-03-15T23:00:00Z", Said(Row(spring, "EquityBrief nightly").Next));
        Assert.Equal("2027-03-16T04:05:00Z", Said(Row(spring, "EquityBrief offpeak").Next));
    }

    // The morning fill check's trigger moved from 9:00 to 10:00 am in New York between 9 and 10 Dec: read at 8 am on 10 Dec, its
    // start at 9:00:01 am on 9 Dec is its run that day and no missed one; with no start that morning, its run is still missed.
    // see: A scheduled task whose trigger moved later reads its start earlier that day as its run, and never as a missed one
    [Fact]
    public void ATaskWhoseTriggerMovedLaterReadsItsStartEarlierThatDayAsItsRun()
    {
        string[] tasks =
        [
            "read\t2026-12-10T13:00:00Z\twindows",
            "task\tEquityBrief fill check\ton\t2026-12-09T21:30:01Z\t0\tweekly|2026-12-01T10:00:00-05:00|62;weekly|2026-12-01T19:00:00Z|62;weekly|2026-11-30T21:30:00Z|62",
        ];
        string[] starts = ["2026-12-08T21:30:01Z\tfill-check --word", "2026-12-09T14:00:01Z\tfill-check --word", "2026-12-09T19:00:01Z\tfill-check --word", "2026-12-09T21:30:01Z\tfill-check --word"];
        static DateTimeOffset? Missed(string[] tasks, string[] starts)
        {
            using var root = new TemporaryDirectory();

            Written(root.Path, tasks, [], starts);

            return Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At("2026-12-10T13:00:00Z"), NewYork), "EquityBrief fill check morning").Missed;
        }

        Assert.Null(Missed(tasks, starts));
        Assert.Equal(At("2026-12-09T15:00:00Z"), Missed(tasks, [.. starts.Where(one => !one.StartsWith("2026-12-09T14", StringComparison.Ordinal))]));
    }

    // Whether a task starts at a time of the day, which is what a page promises a read by: only while the task is on, with that start
    // switched on, at its wall clock whichever side of a clock change it was registered on.
    // see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
    [Fact]
    public void ATaskStartsAtATimeOnlyWhileItIsOnWithThatStartSwitchedOn()
    {
        using var root = new TemporaryDirectory();

        bool Starts(string line, int hour = 8, int minute = 30)
        {
            Written(root.Path, ["read\t2026-12-24T12:40:00Z\twindows", line], [], []);

            return ScheduledTasks.StartsAt(ScheduledTasks.Read(root.Path), ScheduledTasks.FillCheck, new TimeOnly(hour, minute), NewYork);
        }

        const string Three = "weekly|2026-11-30T21:30:00Z|62;weekly|2026-12-01T10:00:00-05:00|62;weekly|2026-12-01T20:00:00Z|62";
        const string Winter = "weekly|2026-12-24T13:30:00Z|62";

        Assert.False(ScheduledTasks.StartsAt(ScheduledTasks.Read(root.Path), ScheduledTasks.FillCheck, new TimeOnly(8, 30), NewYork));
        Assert.False(Starts("task\tEquityBrief fill check\ton\t-\t0\t" + Three));
        Assert.True(Starts("task\tEquityBrief fill check\ton\t-\t0\t" + Three, 10, 0));
        Assert.True(Starts("task\tEquityBrief fill check\ton\t-\t0\t" + Three + ";" + Winter));
        Assert.True(Starts("task\tEquityBrief fill check\ton\t-\t0\t" + Three + ";weekly|2026-10-05T12:30:00Z|62"));
        Assert.False(Starts("task\tEquityBrief fill check\ton\t-\t0\t" + Three + "\t" + Winter));
        Assert.False(Starts("task\tEquityBrief fill check\toff\t-\t0\t" + Three + ";" + Winter));
        Assert.False(Starts("task\tEquityBrief picker\ton\t-\t0\t" + Winter));
    }

    // A run is late two hours after it was due and is said for a day; a start by the task sharing its job is not its own.
    [Fact]
    public void ATaskThatDidNotStartIsSaidFromTwoHoursAfterItsTimeForADay()
    {
        using var root = new TemporaryDirectory();

        DateTimeOffset? Missed(string now, params string[] more)
        {
            Written(root.Path, Tasks, Changes, [.. Starts.Where(start => string.CompareOrdinal(start, now) < 0), .. more]);

            return Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At(now), NewYork), "EquityBrief fill check afternoon").Missed;
        }

        Assert.Null(Missed("2026-12-03T20:59:59Z"));
        Assert.Equal(At("2026-12-03T19:00:00Z"), Missed("2026-12-03T21:00:00Z"));
        Assert.Equal(At("2026-12-03T19:00:00Z"), Missed("2026-12-04T13:00:00Z"));
        Assert.Null(Missed("2026-12-04T21:00:01Z", "2026-12-04T19:00:01Z\tfill-check --word"));
        Assert.Null(Missed("2026-12-04T13:00:00Z", "2026-12-03T19:00:02Z\tfill-check --word"));

        // A time due before the first start ever written down is not called missed.
        Written(root.Path, Tasks, Changes, ["2026-12-03T21:30:01Z\tfill-check --word"]);
        Assert.Null(Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At("2026-12-04T13:00:00Z"), NewYork), "EquityBrief fill check afternoon").Missed);
    }

    // A run's time that fell while its task stood switched off was called missed with no day, so it read as the next
    // morning's. A time due while the task stood off is no missed run, the row says when it stood off, and a run that is
    // missed names its day.
    [Fact]
    public void ATimeDueWhileTheTaskStoodSwitchedOffIsNoMissedRunAndAMissedRunNamesItsDay()
    {
        using var root = new TemporaryDirectory();
        string[] spell = [.. Changes, "2026-12-03T18:30:00Z\tEquityBrief fill check\toff", "2026-12-03T19:30:00Z\tEquityBrief fill check\ton"];

        Written(root.Path, Tasks, spell, [.. Starts.Where(start => string.CompareOrdinal(start, "2026-12-03T21:00:00Z") < 0)]);

        var row = Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At("2026-12-03T21:00:00Z"), NewYork), "EquityBrief fill check afternoon");

        Assert.Null(row.Missed);
        Assert.Equal((At("2026-12-03T18:30:00Z"), At("2026-12-03T19:30:00Z")), row.OffSpell);
        Assert.Equal(
            "On again since 2:30 pm ET on Thu 3 Dec, switched off from 1:30 pm ET on Thu 3 Dec, so no run due between was missed",
            ScheduleScreen.View(row, At("2026-12-03T21:00:00Z"), NewYork).Says);

        // Switched off after the time it was due, the run is still missed, and said with its day on the same day.
        Written(root.Path, Tasks, [.. Changes, "2026-12-03T19:30:00Z\tEquityBrief fill check\toff", "2026-12-03T20:00:00Z\tEquityBrief fill check\ton"], [.. Starts.Where(start => string.CompareOrdinal(start, "2026-12-03T21:00:00Z") < 0)]);

        var late = Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At("2026-12-03T21:00:00Z"), NewYork), "EquityBrief fill check afternoon");

        Assert.Equal(At("2026-12-03T19:00:00Z"), late.Missed);
        Assert.Equal("On, but did not start at 2:00 pm ET on Thu 3 Dec", ScheduleScreen.View(late, At("2026-12-03T21:00:00Z"), NewYork).Says);
    }

    // The rows of the Run page's list that need a look over a reading: each by what it is, what it found and its next run.
    static (string What, string Found, string Next)[] Needing(ScheduleRead? read, string now) =>
        [.. StatusScreen.Rows(read, [], [], [], At(now), NewYork).Where(row => row.Warns).Select(row => (row.What, row.Found, row.Next))];

    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    [Fact]
    public void TheRunPagesListHoldsEachTaskOffGoneMissedOrStoppedAndNothingHavingStartedForADay()
    {
        using var root = new TemporaryDirectory();

        Written(root.Path, Tasks, Changes, Starts);

        var read = ScheduledTasks.Read(root.Path)!;
        const string Morning = "2026-12-04T13:00:00Z";

        Assert.Equal(
            [
                ("The public copy's upload", "Ended in an error, code 1, and no log of the run was found", "1:50 am ET on 5 Dec"),
                ("The store's copy", "Switched off, found so at 3:11 pm ET on 2 Dec", "None while it is off"),
                ("The afternoon's fill check", "On, but did not start at 2:00 pm ET on Thu 3 Dec", "2:00 pm ET"),
                ("The Sunday research", "Not in the scheduler, found so at 4:30 pm ET on 3 Dec", "None while it is off"),
            ],
            Needing(read, Morning));

        // Every task on, none missed and none ended in an error says nothing, and neither does a machine whose scheduler has not been
        // read; a task off, gone or missed is said of Windows' scheduler alone, and a run that ended in an error of either.
        var well = read with
        {
            Tasks = [.. read.Tasks.Select(task => task with { On = true, LastResult = 0 }), read.Tasks[0] with { Name = "EquityBrief research", On = true, LastRun = null, Times = [] }],
            Starts = [.. read.Starts, (At("2026-12-03T19:00:01Z"), "fill-check --word"), (At("2026-12-04T07:00:01Z"), "backup")],
        };

        Assert.Empty(Needing(well, Morning));
        Assert.Empty(Needing(null, Morning));
        Assert.Equal("The public copy's upload", Assert.Single(Needing(read with { System = "launchd" }, Morning)).What);

        // The newest job started at 10:05 UTC on the 4th; from 26 hours after it nothing has started for more than a day.
        Assert.DoesNotContain(Needing(read, "2026-12-05T12:05:02Z"), row => row.What == StatusScreen.SchedulerWhat);
        Assert.Equal(
            (StatusScreen.SchedulerWhat, "No scheduled job has started for more than a day. The newest started at 5:05 am ET on 4 Dec, so the computer or its scheduler may have been off since.", "As the next job starts"),
            Assert.Single(Needing(read, "2026-12-05T12:05:03Z"), row => row.What == StatusScreen.SchedulerWhat));

        // A kept drawing of the list stands on all three, so each is drawn the moment it is so.
        var off = ScheduledTasks.StandingOn(root.Path, At(Morning), NewYork);

        Assert.Equal(off, ScheduledTasks.StandingOn(root.Path, At(Morning).AddMinutes(5), NewYork));
        Assert.NotEqual(off, ScheduledTasks.StandingOn(root.Path, At("2026-12-03T20:59:59Z"), NewYork));
        Assert.EndsWith("|stale", ScheduledTasks.StandingOn(root.Path, At("2026-12-05T12:05:03Z"), NewYork), StringComparison.Ordinal);
    }

    // The store's copy, first found switched off at 3:11 pm in New York on 2 Dec, marked by its row's press at 8 am on the 4th: its row
    // says paused since the 2nd and needs no look while the other three still do, until a reading finds it switched on, after which
    // it warns again the next time it is found off. A task marked while the newest reading still finds it on stands paused from the
    // press, and one never switched off loses its mark at the next reading.
    // see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
    [Fact]
    public void ATaskTheOperatorPausedReadsSoAndNeedsNoLookUntilItIsSwitchedOnAgain()
    {
        using var root = new TemporaryDirectory();
        var paused = Path.Combine(root.Path, ScheduledTasks.FolderName, ScheduledTasks.PausedFile);

        Written(root.Path, Tasks, Changes, Starts);

        TaskRow Task(string name, string now) => Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, At(now), NewYork), name);
        string[] Looked(string now) => [.. Needing(ScheduledTasks.Read(root.Path), now).Select(row => row.What)];

        Assert.Equal(["The public copy's upload", "The store's copy", "The afternoon's fill check", "The Sunday research"], Looked("2026-12-04T13:00:00Z"));

        // A name the system needs no task of marks nothing.
        Assert.False(ScheduledTasks.Pause(root.Path, "EquityBrief none such", At("2026-12-04T13:00:00Z")));
        Assert.False(File.Exists(paused));

        var before = ScheduledTasks.StandingOn(root.Path, At("2026-12-04T13:00:00Z"), NewYork);

        Assert.True(ScheduledTasks.Pause(root.Path, "EquityBrief backup", At("2026-12-04T13:00:00Z")));
        Assert.Equal("2026-12-04T13:00:00Z\tEquityBrief backup\n", File.ReadAllText(paused));
        Assert.NotEqual(before, ScheduledTasks.StandingOn(root.Path, At("2026-12-04T13:00:00Z"), NewYork));

        var copy = Task("EquityBrief backup", "2026-12-04T13:00:00Z");

        Assert.Equal(At("2026-12-02T20:11:00Z"), copy.PausedSince);

        var view = ScheduleScreen.View(copy, At("2026-12-04T13:00:00Z"), NewYork);

        Assert.Equal(("paused by you since 2 Dec", false, "Switched off, found so at 3:11 pm ET on 2 Dec"), (view.Paused, view.Warns, view.Says));

        var row = StatusScreen.Rows(ScheduledTasks.Read(root.Path), [], [], [], At("2026-12-04T13:00:00Z"), NewYork).Single(one => one.What == "The store's copy");

        Assert.Equal(("Paused by you since 2 Dec", false, true), (row.Found, row.Warns, row.Paused));
        Assert.Equal(["The public copy's upload", "The afternoon's fill check", "The Sunday research"], Looked("2026-12-04T13:00:00Z"));

        // Its last run having ended in an error makes no difference while it is paused.
        Written(root.Path, [.. Tasks.Select(line => line.Replace("2026-11-21T07:00:01Z\t0", "2026-11-21T07:00:01Z\t1", StringComparison.Ordinal))], Changes, Starts);
        Assert.StartsWith("ended in an error", ScheduleScreen.View(Task("EquityBrief backup", "2026-12-04T13:00:00Z"), At("2026-12-04T13:00:00Z"), NewYork).CameTo, StringComparison.Ordinal);
        Assert.Equal(["The public copy's upload", "The afternoon's fill check", "The Sunday research"], Looked("2026-12-04T13:00:00Z"));

        // A later reading finding it still off leaves the mark; one finding it on ends it for good, so found off again it warns.
        Written(root.Path, [.. Tasks.Select(line => line.Replace("read\t2026-12-04T10:05:02Z", "read\t2026-12-05T10:05:02Z", StringComparison.Ordinal))], Changes, Starts);
        Assert.Equal(At("2026-12-02T20:11:00Z"), Task("EquityBrief backup", "2026-12-05T11:00:00Z").PausedSince);

        string[] on = [.. Changes, "2026-12-05T14:00:02Z\tEquityBrief backup\ton"];

        Written(root.Path, [.. Tasks.Select(line => line.Replace("read\t2026-12-04T10:05:02Z", "read\t2026-12-05T14:00:02Z", StringComparison.Ordinal).Replace("EquityBrief backup\toff", "EquityBrief backup\ton", StringComparison.Ordinal))], on, Starts);
        Assert.Null(Task("EquityBrief backup", "2026-12-05T14:30:00Z").PausedSince);

        Written(root.Path, Tasks, [.. on, "2026-12-06T13:00:02Z\tEquityBrief backup\toff"], Starts);

        var again = Task("EquityBrief backup", "2026-12-06T14:00:00Z");

        Assert.Equal((null, At("2026-12-06T13:00:02Z")), (again.PausedSince, again.FoundAt));
        Assert.True(ScheduleScreen.View(again, At("2026-12-06T14:00:00Z"), NewYork).Warns);

        // The off-peak run switched off and marked at once, before any job has read the scheduler again.
        Written(root.Path, Tasks, Changes, Starts);
        Assert.True(ScheduledTasks.Pause(root.Path, "EquityBrief offpeak", At("2026-12-04T13:30:00Z")));
        Assert.Equal((ScheduledTasks.On, At("2026-12-04T13:30:00Z")), (Task("EquityBrief offpeak", "2026-12-04T13:31:00Z").State, Task("EquityBrief offpeak", "2026-12-04T13:31:00Z").PausedSince));

        Written(root.Path, [.. Tasks.Select(line => line.Replace("read\t2026-12-04T10:05:02Z", "read\t2026-12-04T14:00:02Z", StringComparison.Ordinal))], Changes, Starts);
        Assert.Null(Task("EquityBrief offpeak", "2026-12-04T14:30:00Z").PausedSince);
    }

    // The scheduler is read as a job starts, so it says of that job only that it is running, and of one started since nothing. The
    // job's own script writes down when it ended and with what: the off-peak run of 5:05 am ended well at 5:41 am, the upload of
    // 1:50 am ended in an error at 1:52 am, and the news read of 8:30 am, started after the reading, at 9:03 am. An end of another
    // start is none of theirs, and a run with no end written still reads as running.
    [Fact]
    public void AJobThatEndedSinceTheSchedulerWasReadSaysWhenItEndedAndHow()
    {
        using var root = new TemporaryDirectory();
        var ends = Path.Combine(root.Path, ScheduledTasks.FolderName, ScheduledTasks.EndsFile);
        var now = At("2026-12-04T14:05:00Z");

        string CameTo(string name) => ScheduleScreen.View(Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), name), now, NewYork).CameTo;

        Written(root.Path, Tasks, Changes, [.. Starts, "2026-12-04T13:30:01Z\tfill-check --word"]);
        File.WriteAllText(ends, "2026-12-04T04:31:00Z\t2026-12-04T04:05:01Z\t0\toffpeak\n");
        Assert.Equal(
            ("was running when read", "ended in an error, code 1, and no log of the run was found", string.Empty),
            (CameTo("EquityBrief offpeak"), CameTo("EquityBrief publish"), CameTo("EquityBrief fill check before the open")));

        File.AppendAllText(ends, "2026-12-04T06:52:30Z\t2026-12-04T06:50:01Z\t1\tpublish-site --upload\n2026-12-04T10:41:07Z\t2026-12-04T10:05:02Z\t0\toffpeak\n2026-12-04T14:03:00Z\t2026-12-04T13:30:02Z\t0\tfill-check --word\n");
        Assert.Equal(
            ("ended well at 5:41 am ET", "ended in an error at 1:52 am ET, code 1, and no log of the run was found", "ended well at 9:03 am ET"),
            (CameTo("EquityBrief offpeak"), CameTo("EquityBrief publish"), CameTo("EquityBrief fill check before the open")));

        // The same job ending in an error says the last line it printed after the time.
        var logs = Path.Combine(root.Path, ScheduledTasks.LogsFolder, "offpeak");

        Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs, "20261204T100502Z.log"), "offpeak: The drain stopped at its deadline.\n");
        File.WriteAllText(ends, "2026-12-04T10:41:07Z\t2026-12-04T10:05:02Z\t1\toffpeak\n");
        Assert.Equal("ended in an error at 5:41 am ET: The drain stopped at its deadline.", CameTo("EquityBrief offpeak"));

        // An end written twice of one run is read as its later one, and another job's end of the same minute is none of its.
        File.WriteAllText(ends, "2026-12-04T10:30:00Z\t2026-12-04T10:05:02Z\t1\toffpeak\n2026-12-04T10:41:07Z\t2026-12-04T10:05:02Z\t0\toffpeak\n2026-12-04T10:50:00Z\t2026-12-04T10:05:02Z\t7\tlabel-news\n");
        Assert.Equal("ended well at 5:41 am ET", CameTo("EquityBrief offpeak"));
    }

    // A run that ended in an error says the last line its job printed in the log kept of that run, not its bare code: the host's
    // lines and the indented lines under them left out, the job's name before its words dropped, and an older kept run, a clean
    // one and a run of another start saying none of its words.
    // see: A scheduled task whose last run ended in an error says on the Run page the last line its run printed
    [Fact]
    public void ATaskWhoseLastRunEndedInAnErrorSaysTheLastLineItsRunPrinted()
    {
        using var root = new TemporaryDirectory();
        var logs = Path.Combine(root.Path, ScheduledTasks.LogsFolder, "publish-site");

        Written(root.Path, Tasks, Changes, Starts);
        Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs, "20261203T065001Z.log"), "publish-site: an older run's words\n");
        File.WriteAllText(Path.Combine(logs, "20261204T065000Z.log"), "info: Microsoft.Hosting.Lifetime[0]\r\n      Application started.\r\npublish-site: The check refuses the upload, 1 reasons:\r\npublish-site:   the read surface found the method in the copy\r\npublish-site: Nothing was uploaded, since the check refused it.\r\ninfo: Microsoft.Hosting.Lifetime[0]\r\n      Application is shutting down...\r\n\r\n");
        File.WriteAllText(Path.Combine(logs, "20261205T065000Z.clean.log"), "publish-site: a clean run's words\n");

        var now = At("2026-12-04T13:00:00Z");
        var row = Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), "EquityBrief publish");

        Assert.Equal("Nothing was uploaded, since the check refused it.", row.Said);
        Assert.Equal("ended in an error: Nothing was uploaded, since the check refused it.", ScheduleScreen.View(row, now, NewYork).CameTo);

        // A run that ended well, or a kept log of a start other than the last run's, says none.
        Assert.Null(Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), "EquityBrief nightly").Said);
        File.Move(Path.Combine(logs, "20261204T065000Z.log"), Path.Combine(logs, "20261204T071000Z.log"));

        var other = Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), "EquityBrief publish");

        Assert.Null(other.Said);
        Assert.Equal("ended in an error, code 1, and no log of the run was found", ScheduleScreen.View(other, now, NewYork).CameTo);

        // Words past the length drawn, 300 characters, end where it does.
        Assert.Equal(300, ScheduledTasks.SaidLength);

        using var wide = new TemporaryDirectory();
        var wideLogs = Path.Combine(wide.Path, ScheduledTasks.LogsFolder, "publish-site");

        Written(wide.Path, Tasks, Changes, Starts);
        Directory.CreateDirectory(wideLogs);
        File.WriteAllText(Path.Combine(wideLogs, "20261204T065000Z.log"), "publish-site: " + new string('x', ScheduledTasks.SaidLength + 20) + "\n");
        Assert.Equal(new string('x', ScheduledTasks.SaidLength) + "...", Row(ScheduledTasks.Rows(ScheduledTasks.Read(wide.Path)!, now, NewYork), "EquityBrief publish").Said);
    }

    // The ten tasks are the ones the runbook registers, each with the job it is started with, and the ones tools/register-tasks
    // brings the scheduler to; the fifteen rows are those ten, the fill check's three times and its start before the open, the sums
    // after the monthly run and the month's winners after them.
    // The four tasks the ten replace are registered nowhere in the runbook.
    // see: Ten scheduled tasks do the system's work, the fill checks one task of three times and the local run one of its late slot
    [Fact]
    public void EveryTaskTheRunbookRegistersIsOneTheSystemNeeds()
    {
        var runbook = File.ReadAllText(Path.Combine(Repository.Root, "docs", "RUNBOOK.md"));
        var script = File.ReadAllText(Repository.Tool("register-tasks"));

        Assert.Equal((10, 15), (ScheduledTasks.TaskNames.Count, ScheduledTasks.Needed.Count));
        Assert.Equal(
            ScheduledTasks.TaskNames.Order(StringComparer.Ordinal),
            System.Text.RegularExpressions.Regex.Match(script, @"\$ten = @\(([^)]*)\)").Groups[1].Value.Split(", ").Select(one => one.Trim('\'')).Order(StringComparer.Ordinal));

        foreach (var task in ScheduledTasks.Needed.Where(one => !one.Follows))
        {
            Assert.Contains($"| `{task.Name}` |", runbook, StringComparison.Ordinal);
            Assert.Contains(task.Job == "nightly" ? "tools\\nightly.ps1" : $"tools\\scheduled.ps1' {task.Job}", runbook, StringComparison.Ordinal);
        }

        foreach (var gone in new[] { "EquityBrief verdict sums", "EquityBrief month winners", "EquityBrief localrun early", "EquityBrief localrun late", "EquityBrief fill check morning", "EquityBrief fill check afternoon" })
        {
            Assert.DoesNotContain($"-TaskName '{gone}' -Action", runbook, StringComparison.Ordinal);
            Assert.DoesNotContain($"| `{gone}` |", runbook, StringComparison.Ordinal);
        }

        Assert.Contains("--slot late", ScheduledTasks.Needed.Single(one => one.Name == "EquityBrief localrun").Job, StringComparison.Ordinal);
    }

    // A stand-in scheduler ahead of the script's own words: each task a line of a file, its name, its limit and each time it starts
    // from, a task set again writing its line, and anything else asked of the scheduler refused.
    const string StandInScheduler = """
        function Get-ScheduledTask($TaskPath, $TaskName, $ErrorAction) {
            foreach ($line in Get-Content $env:STUB_TASKS) {
                $name, $limit, $times = $line -split '\|'
                if (-not $TaskName -or $name -eq $TaskName) {
                    $triggers = @(([string]$times -split ',') | Where-Object { $_ } | ForEach-Object { [pscustomobject]@{ StartBoundary = $_; Enabled = $true; DaysOfWeek = 62; CimClass = [pscustomobject]@{ CimClassName = 'MSFT_TaskWeeklyTrigger' } } })
                    [pscustomobject]@{ TaskName = $name; State = 'Ready'; Triggers = $triggers; Settings = [pscustomobject]@{ Priority = 7; ExecutionTimeLimit = $limit } }
                }
            }
        }
        function Set-ScheduledTask($InputObject) {
            $lines = @(Get-Content $env:STUB_TASKS | ForEach-Object { if (($_ -split '\|')[0] -eq $InputObject.TaskName) { $InputObject.TaskName + '|' + $InputObject.Settings.ExecutionTimeLimit } else { $_ } })
            Set-Content $env:STUB_TASKS $lines
        }
        function Register-ScheduledTask { throw 'a task registered' }
        function Unregister-ScheduledTask { throw 'a task removed' }
        function Export-ScheduledTask { throw 'a task read whole' }

        """;

    // The fill check's task handed out whole and taken back whole, as the scheduler keeps it, and no other task's.
    const string StandInWhole = """
        function Export-ScheduledTask($TaskPath, $TaskName) {
            if ($TaskName -ne 'EquityBrief fill check') { throw 'another task read whole' }
            [string](Get-Content $env:STUB_WHOLE -Raw)
        }
        function Register-ScheduledTask($Xml, $TaskPath, $TaskName, [switch]$Force) {
            if ($TaskName -ne 'EquityBrief fill check') { throw 'another task registered' }
            Set-Content $env:STUB_WHOLE $Xml
            $times = @(([xml]$Xml).Task.Triggers.ChildNodes | ForEach-Object { $_.StartBoundary }) -join ','
            $lines = @(Get-Content $env:STUB_TASKS | ForEach-Object { $name, $limit, $held = $_ -split '\|'; if ($name -eq $TaskName) { $name + '|' + $limit + '|' + $times } else { $_ } })
            Set-Content $env:STUB_TASKS $lines
        }

        """;

    const string FillCheckTimes = "2026-11-30T16:30:00-05:00,2026-12-28T08:30:00-05:00,2026-12-01T10:00:00-05:00,2026-12-01T15:00:00-05:00";

    // What tools/register-tasks asks of PowerShell, run over the stand-in with its tasks as the file holds them: how it ended and
    // each line it said of a change, less each task read back.
    static Func<bool, (int Exit, string[] Said)>? Registering(TemporaryDirectory root, string standIn, string[] held)
    {
        var host = Shell.PowerShellHost();

        if (host is null)
        {
            Assert.False(OperatingSystem.IsWindows(), "Windows machines carry a PowerShell.");
            return null;
        }

        var (tasks, script) = (Path.Combine(root.Path, "tasks"), Path.Combine(root.Path, "asked.ps1"));
        var whole = File.ReadAllText(Repository.Tool("register-tasks")).ReplaceLineEndings("\n");
        var asked = whole[(whole.IndexOf("<<'PS' || true\n", StringComparison.Ordinal) + "<<'PS' || true\n".Length)..whole.IndexOf("\nPS\n", StringComparison.Ordinal)];

        // Handed to PowerShell as one argument, which a double quote would end and a slash would have rewritten.
        Assert.DoesNotContain("\"", asked, StringComparison.Ordinal);
        Assert.DoesNotContain("/", asked, StringComparison.Ordinal);

        File.WriteAllText(script, standIn.ReplaceLineEndings("\n") + asked + "\n");
        File.WriteAllLines(tasks, held);

        return check =>
        {
            var ran = Shell.Run(host, ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script], environment: new Dictionary<string, string> { ["STUB_TASKS"] = tasks, ["STUB_WHOLE"] = Path.Combine(root.Path, "whole.xml"), ["EquityBrief__RegisterCheck"] = check ? "1" : "0" });

            Assert.True(ran.StandardError.Length == 0, ran.Output);

            return (ran.ExitCode, [.. ran.StandardOutput.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries)]);
        };
    }

    static string[] ChangesSaid(string[] said) => [.. said.Where(line => !line.StartsWith("task\t", StringComparison.Ordinal) && !line.Contains("core limit", StringComparison.Ordinal))];

    static string ReadBack(string[] said, string name, int cell) => Assert.Single(said, line => line.StartsWith("task\t" + name + "\t", StringComparison.Ordinal)).Split('\t')[cell];

    // The script's own words to the scheduler over ten stand-in tasks: with --check it names the monthly task's limit as the one
    // thing it would change and changes nothing; run, it sets that limit to 6 days and no other task's, and reads each one's back;
    // run again it finds nothing to change.
    // see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days
    [Fact]
    public void TheMonthlyTasksLimitIsSetToSixDaysAndEveryTasksLimitIsReadBack()
    {
        using var root = new TemporaryDirectory();
        var tasks = Path.Combine(root.Path, "tasks");

        string LimitOf(string name) => name switch
        {
            "EquityBrief monthly" => "PT18H",
            "EquityBrief nightly" => "PT6H",
            "EquityBrief fill check" => "PT30M|" + FillCheckTimes,
            "EquityBrief backup" => "PT1H",
            "EquityBrief picker" => "PT0S",
            _ => "P1D",
        };

        string[] held = [.. ScheduledTasks.TaskNames.Order(StringComparer.Ordinal).Select(name => name + "|" + LimitOf(name))];

        if (Registering(root, StandInScheduler, held) is not { } registering)
        {
            return;
        }

        string[] Ran(bool check)
        {
            var (exit, said) = registering(check);

            Assert.Equal(0, exit);

            return said;
        }

        string[] Changes(string[] said) => ChangesSaid(said);
        string Back(string[] said, string name) => ReadBack(said, name, 4);

        var checkedRun = Ran(check: true);

        Assert.Equal(["register-tasks: would set the limit of EquityBrief monthly to 6 days, now 18 hours"], Changes(checkedRun));
        Assert.Equal(held, File.ReadAllLines(tasks));
        Assert.Equal(
            ("limit 18 hours", "limit 6 hours", "limit 30 minutes", "limit 1 hour", "limit none", "limit 24 hours"),
            (Back(checkedRun, "EquityBrief monthly"), Back(checkedRun, "EquityBrief nightly"), Back(checkedRun, "EquityBrief fill check"), Back(checkedRun, "EquityBrief backup"), Back(checkedRun, "EquityBrief picker"), Back(checkedRun, "EquityBrief offpeak")));

        var changed = Ran(check: false);

        Assert.Equal(["register-tasks: set the limit of EquityBrief monthly to 6 days, before 18 hours"], Changes(changed));
        Assert.Equal(held.Select(line => line.Replace("monthly|PT18H", "monthly|P6D", StringComparison.Ordinal)), File.ReadAllLines(tasks));
        Assert.Equal("limit 6 days", Back(changed, "EquityBrief monthly"));
        Assert.Empty(Changes(Ran(check: false)));
        Assert.Empty(Changes(Ran(check: true)));
    }

    // The start before the open, over the same stand-in: with --check the script names it as the one thing it would change and
    // changes nothing; run, it gives the fill check's task a start at 8:30 made from the 10 am one, switched on, with that one's
    // days and its zone, counting from the day after, and leaves every other start and task as they stood; run again it finds nothing
    // to change. A task holding no start at 10 am is named and left alone, and the script ends at 1.
    // see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
    [Fact]
    public void TheFillCheckIsGivenAStartBeforeTheOpenMadeFromItsTenOClockOne()
    {
        const string space = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        using var root = new TemporaryDirectory();
        var (tasks, kept) = (Path.Combine(root.Path, "tasks"), Path.Combine(root.Path, "whole.xml"));

        string Trigger(string from, bool on, string days) => $"<CalendarTrigger>{(on ? string.Empty : "<Enabled>false</Enabled>")}<StartBoundary>{from}</StartBoundary><ScheduleByWeek><WeeksInterval>1</WeeksInterval><DaysOfWeek>{days}</DaysOfWeek></ScheduleByWeek></CalendarTrigger>";
        string Whole(params string[] triggers) => $"<Task version=\"1.3\" xmlns=\"{space}\"><Settings><StartWhenAvailable>true</StartWhenAvailable></Settings><Triggers>{string.Concat(triggers)}</Triggers></Task>";
        string Line(string times) => "EquityBrief fill check|PT2H|" + times;

        var after = Trigger("2026-11-30T16:30:00-05:00", on: true, "<Friday />");
        var morning = Trigger("2026-12-01T10:00:00-05:00", on: false, "<Monday /><Tuesday />");
        var afternoon = Trigger("2026-12-01T15:00:00-05:00", on: true, "<Thursday />");
        string[] others = [.. ScheduledTasks.TaskNames.Where(name => name != "EquityBrief fill check").Order(StringComparer.Ordinal).Select(name => name + "|" + (name == "EquityBrief monthly" ? "P6D" : "P1D"))];

        if (Registering(root, StandInScheduler + StandInWhole, [Line("2026-11-30T16:30:00-05:00,2026-12-01T10:00:00-05:00,2026-12-01T15:00:00-05:00"), .. others]) is not { } registering)
        {
            return;
        }

        File.WriteAllText(kept, Whole(after, morning, afternoon));

        var (asked, would) = registering(true);

        Assert.Equal((0, "register-tasks: would give EquityBrief fill check a start at 8:30 for the news read, beside its start at 10:00"), (asked, Assert.Single(ChangesSaid(would))));
        Assert.Equal(Whole(after, morning, afternoon), File.ReadAllText(kept));

        // The machine's own next day, read as the script reads it.
        static string NextDay() => Shell.Run(Shell.PowerShellHost()!, ["-NoProfile", "-NonInteractive", "-Command", "(Get-Date).AddDays(1).ToString('yyyy-MM-dd')"]).StandardOutput.Trim();

        var before = NextDay();
        var (ended, gave) = registering(false);
        string[] tomorrow = [before, NextDay()];

        Assert.All(tomorrow, day => Assert.Matches("^20[0-9]{2}-[0-9]{2}-[0-9]{2}$", day));

        Assert.Equal((0, "register-tasks: gave EquityBrief fill check a start at 8:30 for the news read, beside its start at 10:00"), (ended, Assert.Single(ChangesSaid(gave))));

        var starts = System.Xml.Linq.XDocument.Parse(File.ReadAllText(kept)).Descendants(System.Xml.Linq.XName.Get("CalendarTrigger", space)).ToArray();
        var (made, first) = (starts[1], starts[2]);

        string Of(System.Xml.Linq.XElement trigger, string part) => trigger.Element(System.Xml.Linq.XName.Get(part, space))?.ToString(System.Xml.Linq.SaveOptions.DisableFormatting) ?? string.Empty;
        string Said(System.Xml.Linq.XElement trigger, string part) => trigger.Element(System.Xml.Linq.XName.Get(part, space))?.Value ?? string.Empty;

        Assert.Equal(["2026-11-30T16:30:00-05:00", Said(made, "StartBoundary"), "2026-12-01T10:00:00-05:00", "2026-12-01T15:00:00-05:00"], starts.Select(one => Said(one, "StartBoundary")));
        Assert.Contains(Said(made, "StartBoundary"), tomorrow.Select(day => day + "T08:30:00-05:00"));
        Assert.Equal(("true", "false"), (Said(made, "Enabled"), Said(first, "Enabled")));
        Assert.Equal(Of(first, "ScheduleByWeek"), Of(made, "ScheduleByWeek"));
        Assert.Equal(others, File.ReadAllLines(tasks)[1..]);
        Assert.Contains("T08:30:00-05:00", ReadBack(gave, "EquityBrief fill check", 5), StringComparison.Ordinal);

        Assert.Empty(ChangesSaid(registering(false).Said));
        Assert.Empty(ChangesSaid(registering(true).Said));

        File.WriteAllLines(tasks, [Line("2026-11-30T16:30:00-05:00"), .. others]);
        File.WriteAllText(kept, Whole(after));

        var (refused, none) = registering(false);

        Assert.Equal((1, "register-tasks: EquityBrief fill check holds no start at 10:00 to make its start at 8:30 from: register it as the runbook part naming it says"), (refused, Assert.Single(ChangesSaid(none))));
        Assert.Equal(Whole(after), File.ReadAllText(kept));
    }

    // No comment says a script or a task starts the local run's early slot, which tools/localrun refuses and no task runs: the
    // local run's class, the worker's verb, the scripts that start it and the scheduled job's own examples, each read whole, and a
    // planted line saying so is found.
    // see: The local run runs at its late slot alone, and no task or script starts its early slot
    [Fact]
    public void NoCommentSaysAScriptOrATaskStartsTheEarlySlot()
    {
        string[] places =
        [
            Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Local", "LocalRun.cs"),
            Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Program.cs"),
            Repository.Tool("scheduled"),
            Repository.Tool("localrun"),
            Repository.Tool("register-tasks"),
        ];

        Assert.All(places, place => Assert.Empty(EarlySlotStarted(File.ReadAllText(place))));
        Assert.Equal(
            ["#   tools/scheduled localrun --slot early   run tools/localrun with its own arguments", "// The local run, as tools/localrun starts it at its two slots and by hand:"],
            EarlySlotStarted("#!/usr/bin/env bash\n#   tools/scheduled localrun --slot early   run tools/localrun with its own arguments\n// The local run, as tools/localrun starts it at its two slots and by hand:\n// no task or script starts the early slot\n"));
    }

    // A comment line naming the early slot as something a script or a task runs: started at two slots, or the early slot's form
    // given as a job to run. A line citing a decision by its name says nothing of its own and is passed over.
    internal static string[] EarlySlotStarted(string text) =>
    [
        .. text.ReplaceLineEndings("\n").Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("//", StringComparison.Ordinal) || (line.StartsWith('#') && !line.StartsWith("#!", StringComparison.Ordinal)))
            .Where(line => !line.TrimStart('/', '#', ' ').StartsWith("see:", StringComparison.Ordinal))
            .Where(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"\btwo slots\b|localrun --slot early|starts? (it )?at (its|the) early slot")),
    ];

    // The verdict sums have no task of their own: their row reads the monthly task's state and next time, its last run off the start
    // written down as the monthly script started them, and says it starts as each monthly run ends. It needs no look of its own, the
    // monthly run's row saying whatever its task needs, and has no press; a sums run kept for ending in an error still says so.
    // see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
    [Fact]
    public void TheVerdictSumsFollowTheMonthlyRunAndNeedNoLookOfTheirOwn()
    {
        using var root = new TemporaryDirectory();
        var now = At("2026-12-04T13:00:00Z");

        Written(root.Path, Tasks, Changes, Starts);

        var sums = Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), "EquityBrief verdict sums");
        var view = ScheduleScreen.View(sums, now, NewYork);

        Assert.Equal(
            ("The verdict sums, after each monthly run", "EquityBrief verdict sums", "Starts as each monthly run ends", "After the monthly run at 7:00 am ET on 5 Dec", false, true),
            (view.Words, view.Key, view.Says, view.Next, view.Warns, view.Follows));
        Assert.Equal(ScheduledTasks.Monthly, view.Name);

        var row = StatusScreen.Rows(ScheduledTasks.Read(root.Path), [], [], [], now, NewYork).Single(one => one.What == view.Words);

        Assert.False(row.Warns);
        Assert.DoesNotContain("pause-press", row.Detail, StringComparison.Ordinal);
        Assert.Contains("It has no task of its own in the computer's scheduler: EquityBrief monthly starts it as the monthly run ends.", System.Net.WebUtility.HtmlDecode(row.Detail), StringComparison.Ordinal);

        // The monthly run switched off: its row needs a look and the sums' row says why it waits, needing none.
        Written(root.Path, [.. Tasks.Select(line => line.Replace("EquityBrief monthly\ton", "EquityBrief monthly\toff", StringComparison.Ordinal))], Changes, Starts);

        var waiting = ScheduleScreen.View(Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), "EquityBrief verdict sums"), now, NewYork);

        Assert.Equal(("Waits on the monthly run, whose task is switched off", "None while it is off", false), (waiting.Says, waiting.Next, waiting.Warns));
        Assert.Contains(Needing(ScheduledTasks.Read(root.Path), "2026-12-04T13:00:00Z"), one => one.What == "The monthly run");
        Assert.DoesNotContain(Needing(ScheduledTasks.Read(root.Path), "2026-12-04T13:00:00Z"), one => one.What == view.Words);

        // A sums run kept for ending in an error, started as the start written down says, is said and needs a look.
        Written(root.Path, Tasks, Changes, Starts);

        var logs = Path.Combine(root.Path, ScheduledTasks.LogsFolder, "verdict-sums");

        Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs, "20261128T184000Z.log"), "verdict-sums: the Treasury refused the year 2020\n");

        var failed = Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), "EquityBrief verdict sums");

        Assert.Equal("ended in an error: the Treasury refused the year 2020", ScheduleScreen.View(failed, now, NewYork).CameTo);
        Assert.Contains(Needing(ScheduledTasks.Read(root.Path), "2026-12-04T13:00:00Z"), one => one.What == view.Words);
    }

    // The month's winners follow the verdict sums as those follow the monthly run: a row with no press whose state and next time are the
    // monthly task's, saying it starts as the sums end and which task starts those, its last run the newest start written down for it.
    // see: A month's winner that was missed has one reason of six and the months run from January 2019
    [Fact]
    public void TheMonthsWinnersFollowTheVerdictSumsAndSaySo()
    {
        using var root = new TemporaryDirectory();
        var now = At("2026-12-04T13:00:00Z");

        Written(root.Path, Tasks, Changes, [.. Starts, "2026-11-29T03:10:00Z\tmonth-winners"]);

        ScheduledTaskView Seen() => ScheduleScreen.View(Row(ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork), "EquityBrief month winners"), now, NewYork);

        var view = Seen();

        Assert.Equal(
            ("The month's winners, after the verdict sums", "EquityBrief month winners", "Starts as the verdict sums end", "After the monthly run at 7:00 am ET on 5 Dec", false, true),
            (view.Words, view.Key, view.Says, view.Next, view.Warns, view.Follows));
        Assert.Equal((ScheduledTasks.Monthly, At("2026-11-29T03:10:00Z")), (view.Name, view.LastRunAt));

        var row = StatusScreen.Rows(ScheduledTasks.Read(root.Path), [], [], [], now, NewYork).Single(one => one.What == view.Words);

        Assert.False(row.Warns);
        Assert.DoesNotContain("pause-press", row.Detail, StringComparison.Ordinal);
        Assert.Contains("It has no task of its own in the computer's scheduler: it starts as the verdict sums end, and EquityBrief monthly starts those.", System.Net.WebUtility.HtmlDecode(row.Detail), StringComparison.Ordinal);

        Written(root.Path, [.. Tasks.Select(line => line.Replace("EquityBrief monthly\ton", "EquityBrief monthly\toff", StringComparison.Ordinal))], Changes, Starts);

        Assert.Equal(("Waits on the monthly run, whose task is switched off", "None while it is off", false), (Seen().Says, Seen().Next, Seen().Warns));
    }

    // The fill checks are one task of three times beside its start before the open, which reads the news, and the Run page draws each
    // as a row of its own under its own key, each naming the one task and pausing it whole.
    // see: Ten scheduled tasks do the system's work, the fill checks one task of three times and the local run one of its late slot
    [Fact]
    public void EachFillCheckIsARowOfItsOwnOnTheRunPage()
    {
        using var root = new TemporaryDirectory();
        var now = At("2026-12-04T13:00:00Z");

        Written(root.Path, Tasks, Changes, Starts);

        var rows = StatusScreen.Rows(ScheduledTasks.Read(root.Path), [], [], [], now, NewYork).Where(one => one.Detail.Contains("value=\"EquityBrief fill check\"", StringComparison.Ordinal)).ToArray();

        string[] named = ["The news read before the open", "The morning's fill check", "The afternoon's fill check", "The fill check after the close"];

        Assert.Equal(named, rows.Select(one => one.What).OrderBy(one => Array.IndexOf(named, one)));
        Assert.Equal(4, rows.Select(one => one.Key).Distinct(StringComparer.Ordinal).Count());

        // Whose task they share is one sentence for the four: the board as it is sent says it once in its visible text, over the
        // rows, and each one's detail opens those same words on a hover.
        // see: A repeated explanation is said once and a grouped row opens to every row it holds
        const string shared = "Its task in the computer's scheduler is EquityBrief fill check, which starts the news read and each of the day's fill checks at its own time.";

        var board = PageWords.Sent(MarkRenderer.StatusBoard(rows));
        var visible = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(board, "<[^>]*>", " "));

        Assert.Equal(2, visible.Split(shared).Length);
        Assert.Empty(RepeatedSentences.Past(board));

        var said = System.Text.RegularExpressions.Regex.Match(board, "<dd id=\"(?<id>said-[0-9a-f]+)\">(?<words>[^<]*)</dd>");

        Assert.Equal(shared, System.Net.WebUtility.HtmlDecode(said.Groups["words"].Value));
        Assert.All(rows, one => Assert.Matches($"id=\"{MarkRenderer.StatusRowId(one.Key)}\"(?:(?!</details>).)*<div class=\"sb-detail\"[^>]*><p><span class=\"tipped\" tabindex=\"0\" data-explains aria-describedby=\"{said.Groups["id"].Value}\">Its task in the scheduler</span>", board));

        // A task holding no time in the afternoon stands with the afternoon's row not in the scheduler, and the others as they were;
        // one holding no time before the open, as before the script that adds it has run, with the news read's alone.
        string[] keys = ["EquityBrief fill check before the open", "EquityBrief fill check morning", "EquityBrief fill check afternoon", "EquityBrief fill check"];

        string[] Without(string time)
        {
            Written(root.Path, [.. Tasks.Select(line => line.Replace(time, string.Empty, StringComparison.Ordinal))], Changes, Starts);

            var read = ScheduledTasks.Rows(ScheduledTasks.Read(root.Path)!, now, NewYork);

            return [.. keys.Select(name => Row(read, name).State)];
        }

        Assert.Equal([ScheduledTasks.On, ScheduledTasks.On, ScheduledTasks.Gone, ScheduledTasks.On], Without(";weekly|2026-12-01T19:00:00Z|62"));
        Assert.Equal([ScheduledTasks.Gone, ScheduledTasks.On, ScheduledTasks.On, ScheduledTasks.On], Without(";weekly|2026-12-02T13:30:00Z|62"));
    }

    // The script over a stand-in scheduler: what it reads, the job that started, and a line each time a task is found otherwise than
    // the reading before found it; a scheduler that answers nothing leaves the reading before it as it stood.
    [Fact]
    public void TheScriptKeepsEachReadingEachStartAndEachChange()
    {
        var bash = Shell.Bash();

        if (bash is null)
        {
            Assert.False(OperatingSystem.IsWindows(), "Windows machines here carry a bash.");
            return;
        }

        using var root = new TemporaryDirectory();
        var stands = Path.Combine(root.Path, "bin");
        var answer = Path.Combine(root.Path, "answer");
        var data = Path.Combine(root.Path, "data");
        var kept = Path.Combine(data, ScheduledTasks.FolderName);

        Directory.CreateDirectory(stands);

        foreach (var (name, body) in new[] { ("uname", "echo MINGW64_NT"), ("timeout", "shift\nexec \"$@\""), ("powershell.exe", "cat \"$STUB_TASKS\"") })
        {
            var file = Path.Combine(stands, name);

            File.WriteAllText(file, "#!/usr/bin/env bash\n" + body + "\n");

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        ShellResult Read(string[] tasks, params string[] arguments)
        {
            File.WriteAllText(answer, string.Concat(tasks.Select(task => task + "\r\n")));

            return Shell.Run(bash, [Repository.Tool("schedule").Replace('\\', '/'), .. arguments], environment: new Dictionary<string, string>
            {
                ["PATH"] = stands + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["STUB_TASKS"] = answer.Replace('\\', '/'),
                ["EquityBrief__DataRoot"] = data.Replace('\\', '/'),
            });
        }

        string[] Lines(string file) => [.. File.ReadAllLines(Path.Combine(kept, file))];

        const string Copy = "task\tEquityBrief backup\ton\t2026-12-04T07:00:01Z\t0\tweekly|2026-11-20T07:00:00Z|124";
        const string Night = "task\tEquityBrief nightly\ton\t2026-12-04T00:00:02Z\t0\tweekly|2026-09-14T23:00:00Z|62";

        // First read with both on: a reading, the job that started, and no change.
        var first = Read([Copy, Night], "started", "fill-check", "--word");

        Assert.True(first.ExitCode == 0, first.Output);
        Assert.Equal([Copy, Night], Lines(ScheduledTasks.TasksFile).Skip(1));
        Assert.Matches(@"^read\t20\d\d-\d\d-\d\dT\d\d:\d\d:\d\dZ\twindows$", Lines(ScheduledTasks.TasksFile)[0]);
        Assert.Matches(@"^20\d\d-\d\d-\d\dT\d\d:\d\d:\d\dZ\tfill-check --word$", Assert.Single(Lines(ScheduledTasks.StartsFile)));
        Assert.Empty(Lines(ScheduledTasks.ChangesFile));

        // The copy switched off, the same again, then on with the night's task gone: a line each time one is found otherwise.
        var off = Copy.Replace("\ton\t", "\toff\t", StringComparison.Ordinal);

        Assert.Equal(0, Read([off, Night]).ExitCode);
        Assert.Equal(0, Read([off, Night]).ExitCode);
        Assert.EndsWith("\tEquityBrief backup\toff", Assert.Single(Lines(ScheduledTasks.ChangesFile)), StringComparison.Ordinal);
        Assert.Equal(0, Read([Copy]).ExitCode);
        Assert.Equal(
            ["EquityBrief backup\toff", "EquityBrief backup\ton", "EquityBrief nightly\tgone"],
            Lines(ScheduledTasks.ChangesFile).Select(line => line[(line.IndexOf('\t', StringComparison.Ordinal) + 1)..]));
        Assert.Single(Lines(ScheduledTasks.StartsFile));

        // Nothing answered: refused, and the reading before it stands.
        var stood = Lines(ScheduledTasks.TasksFile);

        Assert.Equal(1, Read([]).ExitCode);
        Assert.Equal(stood, Lines(ScheduledTasks.TasksFile));
        Assert.Equal([ScheduledTasks.ChangesFile, ScheduledTasks.StartsFile, ScheduledTasks.TasksFile], Directory.GetFiles(kept).Select(Path.GetFileName).Order(StringComparer.Ordinal));

        // A job's end written down with its start and its code, and the scheduler asked nothing: one that answers nothing would refuse it.
        Assert.Equal(0, Read([], "ended", "2026-12-04T13:30:01Z", "3", "fill-check", "--word").ExitCode);
        Assert.Equal(stood, Lines(ScheduledTasks.TasksFile));
        Assert.Single(Lines(ScheduledTasks.StartsFile));
        Assert.Matches(@"^20\d\d-\d\d-\d\dT\d\d:\d\d:\d\dZ\t2026-12-04T13:30:01Z\t3\tfill-check --word$", Assert.Single(Lines(ScheduledTasks.EndsFile)));

        var (_, started, code, job) = Assert.Single(ScheduledTasks.Read(data)!.Ends);

        Assert.Equal((At("2026-12-04T13:30:01Z"), 3L, "fill-check --word"), (started, code, job));
        Assert.Equal((1, 1), (ScheduledTasks.Read(data)!.Tasks.Count, ScheduledTasks.Read(data)!.Starts.Count));
    }

    // The script's own words to the scheduler over two stand-in tasks: the off-peak run with its 11:10 pm start switched off and its
    // 5:10 am one on, and the night with its one start on. Each line names the starts on and, last, the starts off, and is read back
    // as both.
    // see: A warning that a report is late names the start that is switched off
    [Fact]
    public void TheReadingNamesTheStartsOfATaskThatAreSwitchedOff()
    {
        var host = Shell.PowerShellHost();

        if (host is null)
        {
            Assert.False(OperatingSystem.IsWindows(), "Windows machines carry a PowerShell.");
            return;
        }

        const string StandIn = """
            function New-Start($Kind, $At, $Days, $On) { [pscustomobject]@{ Enabled = $On; StartBoundary = $At; DaysOfWeek = $Days; CimClass = [pscustomobject]@{ CimClassName = 'MSFT_Task' + $Kind + 'Trigger' } } }
            function Get-ScheduledTask($TaskPath) {
                [pscustomobject]@{ TaskName = 'EquityBrief offpeak'; State = 'Ready'; Triggers = @((New-Start 'Daily' '2026-10-14T04:10:00Z' 0 $false), (New-Start 'Daily' '2026-10-14T10:10:00Z' 0 $true)) }
                [pscustomobject]@{ TaskName = 'EquityBrief nightly'; State = 'Ready'; Triggers = @(New-Start 'Weekly' '2026-09-14T23:00:00Z' 62 $true) }
                [pscustomobject]@{ TaskName = 'EquityBrief publish'; State = 'Ready'; Triggers = @(New-Start 'Weekly' '2026-10-29T05:50:00Z' 126 $false) }
            }
            function Get-ScheduledTaskInfo { process { [pscustomobject]@{ LastRunTime = ([datetimeoffset]'2026-12-04T10:10:01Z').LocalDateTime; LastTaskResult = 0 } } }

            """;

        using var root = new TemporaryDirectory();
        var script = Path.Combine(root.Path, "asked.ps1");
        var whole = File.ReadAllText(Repository.Tool("schedule")).ReplaceLineEndings("\n");
        var asked = whole[(whole.IndexOf("<<'PS' || true\n", StringComparison.Ordinal) + "<<'PS' || true\n".Length)..whole.IndexOf("\nPS\n", StringComparison.Ordinal)];

        // Handed to PowerShell as one argument, which a double quote would end and a slash would have rewritten.
        Assert.DoesNotContain("\"", asked, StringComparison.Ordinal);
        Assert.DoesNotContain("/", asked, StringComparison.Ordinal);

        File.WriteAllText(script, StandIn.ReplaceLineEndings("\n") + asked + "\n");

        var ran = Shell.Run(host, ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script]);

        Assert.True(ran.ExitCode == 0, ran.Output);

        string[] lines = [.. ran.StandardOutput.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries)];

        Assert.Equal(
            [
                "task\tEquityBrief nightly\ton\t2026-12-04T10:10:01Z\t0\tweekly|2026-09-14T23:00:00Z|62\t-",
                "task\tEquityBrief offpeak\ton\t2026-12-04T10:10:01Z\t0\tdaily|2026-10-14T10:10:00Z|0\tdaily|2026-10-14T04:10:00Z|0",
                "task\tEquityBrief publish\toff\t2026-12-04T10:10:01Z\t0\t-\tweekly|2026-10-29T05:50:00Z|126",
            ],
            lines);

        Written(root.Path, ["read\t2026-12-04T10:10:02Z\twindows", .. lines], [], []);

        var offpeak = Assert.Single(ScheduledTasks.Read(root.Path)!.Tasks, task => task.Name == ScheduledTasks.OffPeak);

        Assert.Equal((At("2026-10-14T10:10:00Z"), At("2026-10-14T04:10:00Z")), (Assert.Single(offpeak.Times).Start, Assert.Single(offpeak.Held).Start));
    }

    // The script the scheduler calls hands the job's words on as it starts and as it ends, and the night's script its own, whichever
    // way the night ends.
    [Fact]
    public void EachScheduledJobWritesDownThatItStartedAndThatItEnded()
    {
        var (scheduled, nightly) = (File.ReadAllText(Repository.Tool("scheduled")), File.ReadAllText(Repository.Tool("nightly")));

        Assert.Contains("bash \"$root/tools/schedule\" started \"$job${*:+ $*}\"", scheduled, StringComparison.Ordinal);
        Assert.Contains("bash \"$root/tools/schedule\" ended \"$began\" \"$ended\" \"$job${*:+ $*}\"", scheduled, StringComparison.Ordinal);
        Assert.Contains("bash \"$root/tools/schedule\" started nightly ", nightly, StringComparison.Ordinal);
        Assert.Matches("trap '[^']*tools/schedule\" ended \"\\$began\" \"\\$ended\" nightly [^']*exit \"\\$ended\"' EXIT", nightly);
    }

    // The Sunday sweep's run of 6 Dec started at 6 pm in New York, 23:00 UTC, and ended with code 1 over the 15 findings it
    // stored at 6:49 pm: it ran, says when, over which nights and what it found over how many pages and checks, needs a look
    // and opens to its findings. A clean run says so and needs none; a run that stored no sweep ended in an error.
    [Fact]
    public void TheSundaySweepThatFinishedWithFindingsSaysItRanAndNeedsALookAndOneThatStoredNoSweepEndedInAnError()
    {
        using var root = new TemporaryDirectory();

        string[] Ended(long code) =>
        [
            .. Tasks.Select(line => line.StartsWith("task\tEquityBrief site sweep\t", StringComparison.Ordinal)
                ? $"task\tEquityBrief site sweep\ton\t2026-12-06T23:00:01Z\t{code}\tweekly|2026-12-06T23:00:00Z|1"
                : line.Replace("read\t2026-12-04T10:05:02Z", "read\t2026-12-07T12:00:00Z", StringComparison.Ordinal)),
        ];

        var now = At("2026-12-07T13:00:00Z");
        Web.Marks.StatusRow Row(long code, params Core.Paper.SiteSweepResult[] sweeps)
        {
            Written(root.Path, Ended(code), Changes, [.. Starts, "2026-12-06T23:00:01Z\tsite-sweep --nights"]);

            return Assert.Single(StatusScreen.Rows(ScheduledTasks.Read(root.Path), [], [], sweeps, now, NewYork), one => one.What == "The Sunday sweep of the twenty nights");
        }

        Core.Paper.SiteSweepFinding[] fifteen = [.. Enumerable.Range(1, 15).Select(at => new Core.Paper.SiteSweepFinding("#/name/T" + at, "S&P 500", string.Empty, Core.Paper.SiteSweepResult.Counts, "a count"))];
        var found = new Core.Paper.SiteSweepResult(new DateOnly(2026, 12, 4), At("2026-12-06T23:49:00Z"), Core.Paper.SiteSweepResult.Found, 3771, 21838, fifteen);

        var ran = Row(1, found);

        Assert.Equal("Ran Sun 6 Dec at 6:00 pm ET over the nights to Fri 4 Dec: 15 findings over 3,771 pages and 21,838 checks.", ran.Found);
        Assert.True(ran.Warns);
        Assert.DoesNotContain("ended in an error", ran.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"<a href=\"{System.Net.WebUtility.HtmlEncode(Web.Marks.MarkRenderer.StatusRowAddress(Web.App.SinglePageApp.RunRoute, StatusScreen.SweepKey))}\">See what it found</a>", ran.Detail, StringComparison.Ordinal);

        var clean = Row(0, found with { Outcome = Core.Paper.SiteSweepResult.Clean, Findings = [] });

        Assert.Equal("Ran Sun 6 Dec at 6:00 pm ET over the nights to Fri 4 Dec: no findings over 3,771 pages and 21,838 checks.", clean.Found);
        Assert.False(clean.Warns);

        // A sweep of every page begun by hand at 12:26 am on 7 Dec, inside the run's span, with 75 findings: the row still reads the
        // run's own 15, whichever order the store reads them in.
        Core.Paper.SiteSweepFinding[] seventyFive = [.. Enumerable.Range(1, 75).Select(at => new Core.Paper.SiteSweepFinding("#/name/T" + at, "S&P 500", string.Empty, Core.Paper.SiteSweepResult.Slow, "slow"))];
        var byHand = new Core.Paper.SiteSweepResult(new DateOnly(2026, 12, 4), At("2026-12-07T05:26:12Z"), Core.Paper.SiteSweepResult.Found, 3771, 21838, seventyFive);

        foreach (var both in new[] { Row(1, found, byHand), Row(1, byHand, found) })
        {
            Assert.Equal("Ran Sun 6 Dec at 6:00 pm ET over the nights to Fri 4 Dec: 15 findings over 3,771 pages and 21,838 checks.", both.Found);
        }

        // A sweep stored before the run began, or none, is no sweep of this run's; and where the run's own sweep did not run, one
        // begun by hand after it is not taken in its place.
        foreach (var stopped in new[] { Row(1), Row(1, found with { WorkedAt = At("2026-12-06T22:00:00Z") }), Row(1, found with { Outcome = Core.Paper.SiteSweepResult.NotRun, Screens = 0, Assertions = 0, Findings = [] }, byHand) })
        {
            Assert.Equal("Ended in an error, code 1, and no log of the run was found", stopped.Found);
            Assert.True(stopped.Warns);
        }
    }
}
