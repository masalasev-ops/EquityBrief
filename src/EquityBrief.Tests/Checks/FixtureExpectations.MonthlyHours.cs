using System.Globalization;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Core.Verdicts;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Research;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the hours the operator may give the monthly run and its sums. When a step may start, worked by hand over
// nights of the winter, of the summer and of the two on which the clocks change. Over a constructed clock and December's own
// lengths, a run given the hours starts each step where the hand working puts it, finishes one under way at their close, and names
// itself as running only while it works; given none, each step starts as the one before it ends. A step also waits for a run that
// follows a night, is not started late by a wait for the drain's lock, and starts at the next look once the hours are taken back.
// A sums run waits for the same hours and stops at a safe point where they close.
// see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days
public partial class FixtureExpectations
{
    static readonly TimeZoneInfo HoursZone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

    static string InEastern(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, HoursZone).ToString("ddd d MMM h:mm tt", CultureInfo.InvariantCulture).Replace("AM", "am", StringComparison.Ordinal).Replace("PM", "pm", StringComparison.Ordinal);

    static void GiveHours(TemporaryStore store, string word = MonthlyHours.Nights) =>
        File.WriteAllText(Path.Combine(store.Root, MonthlyHours.FileName), word + "\n");

    // A run of another process, holding or waiting under the data root.
    static FileStream OtherRun(string root, string folder, string verb)
    {
        Directory.CreateDirectory(Path.Combine(root, folder));

        return new FileStream(Path.Combine(root, folder, verb + "-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
    }

    [Theory]
    // Saturday morning after Friday's night: open from the proof's end to 8 am, so a step ending by then starts at once and one a
    // minute longer waits for the night.
    [InlineData("2027-01-02T07:00-05:00", 46, false, "2027-01-02T07:00-05:00")]
    [InlineData("2027-01-02T07:00-05:00", 60, false, "2027-01-02T07:00-05:00")]
    [InlineData("2027-01-02T07:00-05:00", 61, false, "2027-01-02T22:00-05:00")]
    [InlineData("2027-01-02T12:00-05:00", 1, false, "2027-01-02T22:00-05:00")]
    // Saturday and Sunday nights, ten hours: a step as long as the stretch starts as it opens, and one longer in its first hour.
    [InlineData("2027-01-02T22:00-05:00", 600, false, "2027-01-02T22:00-05:00")]
    [InlineData("2027-01-02T22:01-05:00", 600, false, "2027-01-03T22:00-05:00")]
    [InlineData("2027-01-02T22:59-05:00", 601, false, "2027-01-02T22:59-05:00")]
    [InlineData("2027-01-02T23:00-05:00", 601, false, "2027-01-03T22:00-05:00")]
    [InlineData("2027-01-03T08:00-05:00", 0, false, "2027-01-03T22:00-05:00")]
    // A night of the week, open from the proof's end, 285 minutes.
    [InlineData("2027-01-04T08:00-05:00", 1, false, "2027-01-05T03:15-05:00")]
    [InlineData("2027-01-05T02:00-05:00", 1, false, "2027-01-05T03:15-05:00")]
    [InlineData("2027-01-05T03:15-05:00", 285, false, "2027-01-05T03:15-05:00")]
    [InlineData("2027-01-05T03:16-05:00", 285, false, "2027-01-06T03:15-05:00")]
    [InlineData("2027-01-05T04:14-05:00", 286, false, "2027-01-05T04:14-05:00")]
    [InlineData("2027-01-05T04:15-05:00", 286, false, "2027-01-06T03:15-05:00")]
    [InlineData("2027-01-08T08:30-05:00", 30, false, "2027-01-09T03:15-05:00")]
    // A step asking the local model ends by 5 am where the news is read before the open, Monday to Friday, and no other day.
    [InlineData("2027-01-05T04:18-05:00", 42, true, "2027-01-05T04:18-05:00")]
    [InlineData("2027-01-05T04:18-05:00", 43, true, "2027-01-06T03:15-05:00")]
    [InlineData("2027-01-09T04:51-05:00", 39, true, "2027-01-09T04:51-05:00")]
    [InlineData("2027-01-03T22:00-05:00", 420, true, "2027-01-03T22:00-05:00")]
    [InlineData("2027-01-03T22:00-05:00", 421, true, "2027-01-09T03:15-05:00")]
    // The summer, where the jobs beside it start an hour later by the clock and the stretch still closes at 8 am.
    [InlineData("2027-07-06T03:15-04:00", 10, false, "2027-07-06T04:15-04:00")]
    [InlineData("2027-07-06T04:15-04:00", 225, false, "2027-07-06T04:15-04:00")]
    [InlineData("2027-07-06T04:16-04:00", 225, false, "2027-07-07T04:15-04:00")]
    [InlineData("2027-07-06T05:30-04:00", 30, true, "2027-07-06T05:30-04:00")]
    [InlineData("2027-07-06T05:30-04:00", 31, true, "2027-07-07T04:15-04:00")]
    [InlineData("2027-07-03T21:59-04:00", 0, false, "2027-07-03T22:00-04:00")]
    // The night the clocks go forward holds nine hours, and the night they go back eleven.
    [InlineData("2027-03-13T22:30-05:00", 510, false, "2027-03-13T22:30-05:00")]
    [InlineData("2027-03-13T22:30-05:00", 511, false, "2027-03-14T22:00-04:00")]
    [InlineData("2027-11-06T22:00-04:00", 660, false, "2027-11-06T22:00-04:00")]
    [InlineData("2027-11-06T23:00-04:00", 601, false, "2027-11-07T22:00-05:00")]
    public void AStepMayStartWhereTheNightsHoursTakeIt(string now, int minutes, bool asksTheModel, string starts) =>
        Assert.Equal(
            DateTimeOffset.Parse(starts, CultureInfo.InvariantCulture),
            MonthlyHours.StartsAt(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture), HoursZone, TimeSpan.FromMinutes(minutes), asksTheModel));

    // December's steps with the minutes each one's newest run took, which every processor worked, so January's are put at twice
    // that but for the local model's; and where the hand working starts each from Saturday 2 January at 7 am: each is laid end to
    // end while it ends by the close, and at the next stretch's opening where it would not.
    static readonly (string Step, int Took, string Starts)[] January =
    [
        ("facts", 23, "Sat 2 Jan 7:00 am"),
        ("dividends", 1, "Sat 2 Jan 7:46 am"),
        ("history", 167, "Sat 2 Jan 10:00 pm"),
        ("check-GSPC", 123, "Sun 3 Jan 3:34 am"),
        ("check-MID", 122, "Sun 3 Jan 10:00 pm"),
        ("check-SML", 157, "Mon 4 Jan 2:04 am"),
        ("links-GSPC", 14, "Mon 4 Jan 7:18 am"),
        ("links-MID", 9, "Tue 5 Jan 3:15 am"),
        ("links-SML", 13, "Tue 5 Jan 3:33 am"),
        ("ideas-GSPC", 19, "Tue 5 Jan 3:59 am"),
        ("ideas-MID", 33, "Tue 5 Jan 4:18 am"),
        ("ideas-SML", 39, "Wed 6 Jan 3:15 am"),
        ("test-GSPC", 59, "Wed 6 Jan 3:54 am"),
        ("test-MID", 42, "Wed 6 Jan 5:52 am"),
        ("test-SML", 74, "Thu 7 Jan 3:15 am"),
        ("rules-GSPC", 62, "Thu 7 Jan 5:43 am"),
        ("rules-MID", 41, "Fri 8 Jan 3:15 am"),
        ("rules-SML", 58, "Fri 8 Jan 4:37 am"),
        ("pooled", 0, "Fri 8 Jan 6:33 am"),
        ("report", 0, "Fri 8 Jan 6:33 am"),
        ("cases", 0, "Fri 8 Jan 6:33 am"),
        ("long", 169, "Sat 9 Jan 3:15 am"),
    ];

    static bool AsksTheLocalModel(string step) => step.StartsWith("ideas-", StringComparison.Ordinal);

    static TimeSpan InJanuary((string Step, int Took, string Starts) one) => TimeSpan.FromMinutes(AsksTheLocalModel(one.Step) ? one.Took : 2 * one.Took);

    static void HeldStep(TemporaryStore store, string step, DateTimeOffset started, int minutes, string outcome = "ok") =>
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
            FormattableString.Invariant($"VALUES ('loop-month-{started:yyyy-MM}-{started:yyyyMMddTHHmmssZ}', 'loop-month-{step}', '{started:yyyy-MM-ddTHH:mm:ss.fffZ}', '{started.AddMinutes(minutes):yyyy-MM-ddTHH:mm:ss.fffZ}', '{outcome}', 0, 0, 0, '0', 'as stored');"));

    [Fact]
    public async Task GivenHoursTheMonthlyRunStartsNoStepOutsideThemAndGivenNoneEachStartsAsTheOneBeforeItEnds()
    {
        Assert.Equal(MonthlyRun.StepNames, January.Select(one => one.Step));

        foreach (var given in new[] { true, false })
        {
            using var store = new TemporaryStore().Migrated();
            using var output = new StringWriter();
            var clock = new CallClock(new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero));
            var december = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
            var starts = new List<string>();

            foreach (var (step, took, _) in January)
            {
                HeldStep(store, step, december, took);
                december = december.AddMinutes(took);
            }

            if (given)
            {
                GiveHours(store);
            }

            MonthlyStep[] steps =
            [
                .. January.Select(one => new MonthlyStep(
                    one.Step,
                    (_, _) =>
                    {
                        starts.Add(InEastern(clock.UtcNow));
                        Assert.Contains((MonthlyRun.Verb, Environment.ProcessId), RunningWork.Held(store.Root));
                        Assert.Empty(RunningWork.Waits(store.Root));
                        clock.Advance(InJanuary(one));

                        return Task.FromResult((true, one.Step + " held"));
                    },
                    AsksTheModel: AsksTheLocalModel(one.Step))),
            ];

            // Between its hours it holds nothing: it says it waits and is named by no running file, read once an hour.
            Task Waited(TimeSpan by, CancellationToken _)
            {
                clock.Advance(by);

                if (clock.UtcNow.Minute == 0)
                {
                    Assert.Contains((MonthlyRun.Verb, Environment.ProcessId), RunningWork.Waits(store.Root));
                    Assert.Empty(RunningWork.Held(store.Root));
                }

                return Task.CompletedTask;
            }

            var outcome = await new MonthlyRun(clock, store.DatabaseFile, store.Root, output, steps, Waited).RunAsync("2027-01");
            var waits = output.ToString().Split(Environment.NewLine).Where(line => line.Contains("waits until", StringComparison.Ordinal)).ToArray();

            Assert.Null(outcome.Stopped);
            Assert.Empty(RunningWork.Held(store.Root));
            Assert.Empty(RunningWork.Waits(store.Root));

            if (given)
            {
                Assert.Equal(January.Select(one => one.Starts), starts);
                Assert.Equal("Sat 9 Jan 8:53 am", InEastern(clock.UtcNow));
                Assert.Equal(
                    [
                        "loop-month: history, put at 334 min, waits until its hours open at 10:00 pm ET on Sat 2 Jan",
                        "loop-month: check-MID, put at 244 min, waits until its hours open at 10:00 pm ET on Sun 3 Jan",
                        "loop-month: links-MID, put at 18 min, waits until its hours open at 3:15 am ET on Tue 5 Jan",
                        "loop-month: ideas-SML, put at 39 min, waits until its hours open at 3:15 am ET on Wed 6 Jan",
                        "loop-month: test-SML, put at 148 min, waits until its hours open at 3:15 am ET on Thu 7 Jan",
                        "loop-month: rules-MID, put at 82 min, waits until its hours open at 3:15 am ET on Fri 8 Jan",
                        "loop-month: long, put at 338 min, waits until its hours open at 3:15 am ET on Sat 9 Jan",
                    ],
                    waits);

                continue;
            }

            // End to end from 7 am on Saturday: 2,359 minutes, so to 10:19 pm on Sunday.
            var at = new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);
            var expected = new List<string>();

            foreach (var one in January)
            {
                expected.Add(InEastern(at));
                at += InJanuary(one);
            }

            Assert.Equal(expected, starts);
            Assert.Equal("Sun 3 Jan 10:19 pm", InEastern(clock.UtcNow));
            Assert.Empty(waits);
        }
    }

    // How long a step is put at: its newest run that held, twice that where the run began before every long job was held to half the
    // processors and the step asks no model, and half an hour where none is stored.
    [Fact]
    public async Task AStepIsPutAtWhatItsNewestHeldRunTookTwiceThatWhereItHadEveryProcessorAndHalfAnHourWhereNoneIsStored()
    {
        var november = new DateTimeOffset(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);
        var december = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.Zero);
        var january = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);

        foreach (var (rows, asksTheModel, minutes) in new ((DateTimeOffset, int, string)[], bool, int)[]
        {
            ([], false, 30),
            ([(november, 90, "ok")], false, 180),
            ([(november, 90, "ok"), (december, 60, "ok")], false, 120),
            ([(november, 90, "ok"), (december, 60, "ok")], true, 60),
            ([(december, 60, "ok"), (january, 75, "ok")], false, 75),
            ([(november, 90, "ok"), (january, 5, "failed")], false, 180),
        })
        {
            using var store = new TemporaryStore().Migrated();
            using var output = new StringWriter();
            var clock = new CallClock(new DateTimeOffset(2027, 2, 6, 17, 0, 0, TimeSpan.Zero));

            GiveHours(store);

            foreach (var (started, took, outcome) in rows)
            {
                HeldStep(store, "history", started, took, outcome);
            }

            Task Waited(TimeSpan by, CancellationToken _)
            {
                clock.Advance(TimeSpan.FromHours(1));

                return Task.CompletedTask;
            }

            await new MonthlyRun(clock, store.DatabaseFile, store.Root, output, [new MonthlyStep("history", (_, _) => Task.FromResult((true, "held")), AsksTheModel: asksTheModel)], Waited).RunAsync("2027-02");

            Assert.Contains(FormattableString.Invariant($"loop-month: history, put at {minutes} min, waits until its hours open at 10:00 pm ET on Sat 6 Feb"), output.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task GivenHoursAStepWaitsForARunThatFollowsANightIsNotStartedLateByTheDrainsLockAndStartsOnceTheHoursAreTakenBack()
    {
        async Task<(string Started, string Said)> Run(string now, bool given, Func<TemporaryStore, IDisposable?> beside, Action<TemporaryStore, CallClock, IDisposable?> look)
        {
            using var store = new TemporaryStore().Migrated();
            using var output = new StringWriter();
            var clock = new CallClock(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture).ToUniversalTime());
            var started = string.Empty;

            if (given)
            {
                GiveHours(store);
            }

            using var other = beside(store);

            Task Waited(TimeSpan by, CancellationToken _)
            {
                clock.Advance(by);
                look(store, clock, other);

                return Task.CompletedTask;
            }

            MonthlyStep step = new("facts", (_, _) =>
            {
                started = InEastern(clock.UtcNow);
                Assert.True(IsHeld(Path.Combine(store.Root, WorkerDrainLauncher.CopiesFolder, DrainLock.FileName)));

                return Task.FromResult((true, "facts held"));
            });

            await new MonthlyRun(clock, store.DatabaseFile, store.Root, output, [step], Waited).RunAsync("2027-01");

            return (started, output.ToString());
        }

        // The picker says it waits until no run is writing: the step waits for it, holding no running file, and starts at the look
        // after it has finished. Given no hours the step starts at once, as before.
        static void Ends(TemporaryStore store, CallClock clock, IDisposable? other)
        {
            Assert.DoesNotContain(RunningWork.Held(store.Root), run => run.Process == Environment.ProcessId);

            if (InEastern(clock.UtcNow) == "Tue 5 Jan 3:40 am")
            {
                other!.Dispose();
            }
        }

        var picker = await Run("2027-01-05T03:20-05:00", true, store => OtherRun(store.Root, RunningWork.WaitingFolderName, RunningWork.Picker), Ends);

        Assert.Equal("Tue 5 Jan 3:40 am", picker.Started);
        Assert.Contains("loop-month: facts, put at 30 min, waits until the AI stock picker has finished", picker.Said, StringComparison.Ordinal);

        var none = await Run("2027-01-05T03:20-05:00", false, store => OtherRun(store.Root, RunningWork.WaitingFolderName, RunningWork.Picker), Ends);

        Assert.Equal("Tue 5 Jan 3:20 am", none.Started);
        Assert.DoesNotContain("waits", none.Said, StringComparison.Ordinal);

        // The proof still going past its usual end, whoever started the monthly run.
        var proof = await Run("2027-01-05T03:20-05:00", true, store => OtherRun(store.Root, RunningWork.FolderName, "picks-proof"), (_, clock, other) =>
        {
            if (InEastern(clock.UtcNow) == "Tue 5 Jan 3:40 am")
            {
                other!.Dispose();
            }
        });

        Assert.Equal("Tue 5 Jan 3:40 am", proof.Started);

        // The drain holds its lock from before the step was due to a minute past the close: the step does not start then, holds
        // the lock through none of the day, and starts as the next night opens.
        var drain = await Run(
            "2027-01-05T07:00-05:00",
            true,
            store => DrainLock.AcquireAsync(store.Root, () => Task.CompletedTask).GetAwaiter().GetResult(),
            (store, clock, other) =>
            {
                if (InEastern(clock.UtcNow) == "Tue 5 Jan 8:01 am")
                {
                    other!.Dispose();
                }
                else if (InEastern(clock.UtcNow) == "Tue 5 Jan 12:00 pm")
                {
                    Assert.False(IsHeld(Path.Combine(store.Root, WorkerDrainLauncher.CopiesFolder, DrainLock.FileName)));
                }
            });

        Assert.Equal("Wed 6 Jan 3:15 am", drain.Started);

        // The hours taken back at noon: the step starts at that look.
        var back = await Run("2027-01-02T11:00-05:00", true, _ => null, (store, clock, _) =>
        {
            if (InEastern(clock.UtcNow) == "Sat 2 Jan 12:00 pm")
            {
                GiveHours(store, "all");
            }
        });

        Assert.Equal("Sat 2 Jan 12:00 pm", back.Started);
        Assert.Contains("loop-month: facts, put at 30 min, waits until its hours open at 10:00 pm ET on Sat 2 Jan", back.Said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenHoursASumsRunBeginsAsTheyOpenStopsAtASafePointWhereTheyCloseAndGoesOnOnceTheyAreTakenBack()
    {
        using var store = new TemporaryStore();
        var output = new StringWriter();
        var clock = new CallClock(new DateTimeOffset(2027, 1, 9, 14, 0, 0, TimeSpan.Zero));
        var looks = 0;

        GiveHours(store);

        // Each look an hour on, the run named by its waiting file alone.
        Task Waited(TimeSpan by, CancellationToken _)
        {
            looks++;
            clock.Advance(TimeSpan.FromHours(1));
            Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Waits(store.Root));
            Assert.Empty(RunningWork.Held(store.Root));

            return Task.CompletedTask;
        }

        using var run = await VerdictWait.BeginAsync(store.Root, clock, output, Waited);

        Assert.NotNull(run);
        Assert.Equal("Sat 9 Jan 10:00 pm", InEastern(clock.UtcNow));
        Assert.Equal(13, looks);
        Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Held(store.Root));
        Assert.Equal("verdict-sums: waits until its hours open at 10:00 pm ET on Sat 9 Jan", output.ToString().Trim());

        // A minute before they close it goes on, and at their close it stops until they open again.
        clock.Advance(new TimeSpan(9, 59, 0));
        await run.SafePointAsync();
        Assert.Equal(13, looks);

        clock.Advance(TimeSpan.FromMinutes(1));
        await run.SafePointAsync();
        Assert.Equal("Sun 10 Jan 10:00 pm", InEastern(clock.UtcNow));
        Assert.Equal("verdict-sums: stops at a safe point until its hours open at 10:00 pm ET on Sun 10 Jan", output.ToString().TrimEnd().Split(Environment.NewLine)[^1]);
        Assert.Contains((VerdictWait.Verb, Environment.ProcessId), RunningWork.Held(store.Root));

        // Taken back, it goes on through the day as it does given none.
        GiveHours(store, "all");
        clock.Advance(TimeSpan.FromHours(14));
        looks = 0;
        await run.SafePointAsync();
        Assert.Equal(0, looks);
    }
}
