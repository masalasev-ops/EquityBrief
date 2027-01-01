using System.Text;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's answer of 2026-12-02: a screen answers with its kept drawing while nothing has been written since, saying
// when it was drawn; one written over since is drawn from the store as it stands, and where that drawing passes the wait its
// newest drawing answers; a press that wrote drops every drawing; and the main screens are drawn as the surface starts and
// again after each night, the picker and each fill check.
// see: A screen answers with its newest drawing and says when it was drawn, and the main screens are drawn again after each night and fill check
public partial class ReadSurface
{
    static PageCache.Drawing Drawn(string body, DateTimeOffset at) => new(200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(body), at);

    static (string Body, bool Earlier, bool Stands) Said(PageCache.Answered answered) => (Encoding.UTF8.GetString(answered.Answer.Body), answered.Earlier, answered.Stands);

    [Fact]
    public async Task AScreenWhoseDrawingPassesTheWaitAnswersWithItsNewestDrawingAndSaysWhenItWasDrawn()
    {
        // 02:28 UTC on 2 Dec is 9:28 pm on 1 Dec in New York.
        var at = new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var cache = new PageCache(clock, clock.SessionZone);
        var wait = TimeSpan.FromMilliseconds(200);

        // A screen never drawn waits for its drawing, however long.
        Assert.Equal(("first", false, false), Said(await cache.AnswerAsync("/screens/home", async () => { await Task.Delay(400); return Drawn("first", at); }, wait)));

        // A drawing within the wait is the answer.
        Assert.Equal(("second", false, false), Said(await cache.AnswerAsync("/screens/home", () => Task.FromResult(Drawn("second", at)), wait)));

        // One past the wait answers with the newest drawing, and replaces it once done.
        var slowDone = new TaskCompletionSource();

        Assert.Equal(("second", true, false), Said(await cache.AnswerAsync("/screens/home", async () => { await slowDone.Task; return Drawn("third", at.AddMinutes(5)); }, wait)));
        slowDone.SetResult();
        await Task.Delay(100);

        Assert.Equal(("third", true, false), Said(await cache.AnswerAsync("/screens/home", async () => { await Task.Delay(1000); return Drawn("fourth", at); }, wait)));

        // A drawing that fails within the wait fails the screen, and is never hidden behind the earlier drawing.
        await Task.Delay(1100);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.AnswerAsync("/screens/home", () => Task.FromException<PageCache.Drawing>(new InvalidOperationException("no table")), wait));

        // The wait leaves half a second of the sweep's three.
        Assert.Equal(TimeSpan.FromSeconds(2.5), PageCache.Wait);
        Assert.True(PageCache.Wait < SiteSweep.Limit);

        // The line names when the drawing was made, in New York's time, its day where that is not today, and whether anything
        // has been written since.
        Assert.Equal(
            "<p class=\"page-earlier stands\" data-drawn-at=\"2026-12-02T02:28:00Z\" data-stands=\"true\">Drawn at 9:28 pm ET. Nothing has changed since.</p>",
            cache.DrawnLine(new PageCache.Answered(Drawn("x", at), Earlier: true, Stands: true)));
        Assert.Equal(
            "<p class=\"page-earlier\" data-drawn-at=\"2026-12-01T02:28:00Z\" data-stands=\"false\">Drawn at 9:28 pm ET on Mon 30 Nov. Something has changed since, and a newer page is being drawn now; open this page again to see it.</p>",
            cache.DrawnLine(new PageCache.Answered(Drawn("x", at.AddDays(-1)), Earlier: true, Stands: false)));

        // One drawn as it was asked for says so, and nothing more; a drawing naming its night carries it.
        Assert.Equal(
            "<p class=\"page-earlier stands\" data-drawn-at=\"2026-12-02T02:28:00Z\" data-stands=\"now\">Drawn just now.</p>",
            cache.DrawnLine(new PageCache.Answered(Drawn("x", at), Earlier: false, Stands: false)));
        Assert.Equal(
            "<p class=\"page-earlier stands\" data-drawn-at=\"2026-12-02T02:28:00Z\" data-stands=\"true\" data-night=\"2026-12-01\">Drawn at 9:28 pm ET. Nothing has changed since.</p>",
            cache.DrawnLine(new PageCache.Answered(Drawn("x", at) with { Night = new DateOnly(2026, 12, 1) }, Earlier: true, Stands: true)));

        // The time is in the one form every page says a time in, which the sweep passes, an hour of two figures among them.
        Assert.Empty(SiteSweep.WordsApart(cache.DrawnLine(new PageCache.Answered(Drawn("x", at.AddMinutes(70)), Earlier: true, Stands: true))));
    }

    // Once no night holds its lock, a kept drawing naming another night than the newest
    // is never the answer, however long the page takes to draw for the ask, and the page says it was drawn just now; while a night
    // holds its lock the kept drawing still answers, its night not yet finished; a drawing begun while a night holds its lock names
    // no night, so it answers for none once the night has ended; and the newest night is read only where the drawing does not stand.
    // see: A page is never answered from a drawing of an earlier night than the newest, and the sweep fails one that is
    [Fact]
    public async Task APageIsNeverAnsweredFromADrawingOfAnEarlierNightThanTheNewest()
    {
        var at = new DateTimeOffset(2026, 12, 11, 0, 20, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        using var root = new TemporaryDirectory();
        var written = "a";
        DateOnly? newest = new DateOnly(2026, 12, 9);
        var asked = 0;
        var cache = new PageCache(
            clock,
            clock.SessionZone,
            () => written,
            TimeSpan.Zero,
            () => RunningWork.TheRedrawWaitsFor(root.Path),
            () => { asked++; return Task.FromResult(newest); });
        var drawings = 0;

        async Task<PageCache.Drawing> Draw()
        {
            drawings++;
            var body = "drawing " + drawings;
            await Task.Delay(50);

            return Drawn(body, at);
        }

        var first = await cache.AnswerAsync("/screens/home", Draw);

        Assert.Equal(("drawing 1", false, false), Said(first));
        Assert.Equal(new DateOnly(2026, 12, 9), first.Answer.Night);
        Assert.Contains("data-night=\"2026-12-09\"", cache.DrawnLine(first), StringComparison.Ordinal);

        // Nothing written since: the drawing stands and no night is read.
        var reads = asked;

        Assert.Equal(("drawing 1", true, true), Said(await cache.AnswerAsync("/screens/home", Draw)));
        Assert.Equal(reads, asked);

        // Written since, the same night newest, no wait at all: the kept drawing answers while the new one is drawn behind it.
        written = "b";
        Assert.Equal(("drawing 1", true, false), Said(await cache.AnswerAsync("/screens/home", Draw)));
        await Task.Delay(200);

        // The night of 10 Dec writing: the kept drawing of 9 Dec answers, the night not yet finished, and a page never drawn is
        // drawn naming no night.
        using (NightLock.Take(root.Path, "night-20261211T000000Z"))
        {
            written = "c";
            newest = new DateOnly(2026, 12, 10);

            var during = await cache.AnswerAsync("/screens/home", Draw);

            Assert.True(during.Earlier);
            Assert.Equal(new DateOnly(2026, 12, 9), during.Answer.Night);

            var never = await cache.AnswerAsync("/screens/run", Draw);

            Assert.False(never.Earlier);
            Assert.Null(never.Answer.Night);
        }

        // The night ended: no drawing of 9 Dec answers, nor the one drawn while the night wrote; each page is drawn for the ask,
        // with no wait at all, and says it was drawn just now.
        written = "d";

        foreach (var screen in new[] { "/screens/home", "/screens/run" })
        {
            var after = await cache.AnswerAsync(screen, Draw);

            Assert.False(after.Earlier, screen);
            Assert.Equal(new DateOnly(2026, 12, 10), after.Answer.Night);
            Assert.Matches("data-stands=\"now\" data-night=\"2026-12-10\">Drawn just now\\.</p>$", cache.DrawnLine(after));
        }
    }

    // While the night writes, a page written over since answers with its kept drawing and none is drawn behind it, and its line
    // names the night; while any other run goes it is drawn as ever, and its line names that run where the drawing passes the wait.
    // see: A page waiting for a newer drawing names the run it waits for, and none is drawn behind a kept page while the night writes
    [Fact]
    public async Task APageWaitingForANewerDrawingNamesTheRunItWaitsForAndNoneIsDrawnBehindItWhileTheNightWrites()
    {
        var at = new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        using var root = new TemporaryDirectory();
        var written = "a";
        var cache = new PageCache(clock, clock.SessionZone, () => written, going: () => RunningWork.TheRedrawWaitsFor(root.Path));
        var drawings = 0;

        async Task<PageCache.Drawing> Draw(TimeSpan takes)
        {
            drawings++;
            var body = "drawing " + drawings;
            await Task.Delay(takes);

            return Drawn(body, at);
        }

        Assert.Null(RunningWork.TheRedrawWaitsFor(root.Path));
        Assert.Equal(("drawing 1", false, false), Said(await cache.AnswerAsync("/screens/home", () => Draw(TimeSpan.Zero))));

        written = "b";

        using (NightLock.Take(root.Path, "night-20261202T000000Z"))
        {
            var during = await cache.AnswerAsync("/screens/home", () => Draw(TimeSpan.Zero));

            Assert.Equal(("drawing 1", true, false), Said(during));
            Assert.Equal(1, drawings);
            Assert.EndsWith(" data-stands=\"false\">Drawn at 9:28 pm ET. Something has changed since. A newer page will be drawn after the night finishes.</p>", cache.DrawnLine(during), StringComparison.Ordinal);

            // A page never drawn is drawn even so, since there is nothing to answer with.
            Assert.Equal(("drawing 2", false, false), Said(await cache.AnswerAsync("/screens/run", () => Draw(TimeSpan.Zero))));
        }

        foreach (var (verb, words) in new[] { ("judge-pick", "the AI stock picker"), ("site-sweep", "the site sweep"), ("picks-proof", "the picks proof"), ("fill-check", "the fill check"), ("backup", "the store's copy"), ("loop-month", "the monthly run"), ("filter-sweep", "the run going now") })
        {
            using (RunningWork.Begin(root.Path, verb, waited: true))
            {
                Assert.Equal((words, false), RunningWork.TheRedrawWaitsFor(root.Path));
            }
        }

        using (RunningWork.Begin(root.Path, "judge-pick", waited: true))
        {
            var slow = await cache.AnswerAsync("/screens/home", () => Draw(TimeSpan.FromMilliseconds(800)), TimeSpan.FromMilliseconds(50));

            Assert.Equal(("drawing 1", true, false), Said(slow));
            Assert.Equal(3, drawings);
            Assert.EndsWith(">Drawn at 9:28 pm ET. Something has changed since, and a newer page is being drawn, which takes longer while the AI stock picker goes; it will be drawn again after that finishes.</p>", cache.DrawnLine(slow), StringComparison.Ordinal);
        }

        // With neither going it is the page's own drawing the line names, and no line says how long it takes.
        Assert.Null(RunningWork.TheRedrawWaitsFor(root.Path));
        Assert.DoesNotContain("minute", cache.DrawnLine(new PageCache.Answered(Drawn("x", at), Earlier: true, Stands: false)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AKeptDrawingAnswersAtOnceWhileNothingHasBeenWrittenSince()
    {
        var at = new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        string? written = "a";
        var cache = new PageCache(clock, clock.SessionZone, () => written);
        var drawings = 0;

        Task<PageCache.Drawing> Draw()
        {
            drawings++;

            return Task.FromResult(Drawn("drawing " + drawings, at));
        }

        Assert.Equal(("drawing 1", false, false), Said(await cache.AnswerAsync("/screens/home", Draw)));

        // Nothing written since: the drawing answers and none is made.
        Assert.Equal(("drawing 1", true, true), Said(await cache.AnswerAsync("/screens/home", Draw)));
        Assert.Equal(1, drawings);

        // Written since: the screen is drawn again.
        written = "b";
        Assert.Equal(("drawing 2", false, false), Said(await cache.AnswerAsync("/screens/home", Draw)));

        // While a live quote may be drawn nothing stands, so every ask is drawn.
        written = null;
        Assert.Equal(("drawing 3", false, false), Said(await cache.AnswerAsync("/screens/home", Draw)));
        Assert.Equal(("drawing 4", false, false), Said(await cache.AnswerAsync("/screens/home", Draw)));

        // A main screen is drawn again only where something was written since its drawing.
        written = "c";
        await cache.RedrawAsync("/screens/home", Draw);
        await cache.RedrawAsync("/screens/home", Draw);
        Assert.Equal(5, drawings);
        Assert.Equal(("drawing 5", true, true), Said(await cache.AnswerAsync("/screens/home", Draw)));

        // A write that lands while a screen is being drawn leaves that drawing standing on what it was begun from.
        await cache.AnswerAsync("/screens/paper", () => { written = "d"; return Draw(); });
        Assert.Equal(("drawing 7", false, false), Said(await cache.AnswerAsync("/screens/paper", Draw)));

        // A main screen is kept whatever is drawn after it, and only the newest of the others are.
        await cache.RedrawAsync("/screens/home", Draw);

        for (var other = 0; other <= PageCache.Kept; other++)
        {
            await cache.AnswerAsync("/screens/chart/" + other, () => Task.FromResult(Drawn("a chart", at.AddSeconds(other + 1))));
        }

        Assert.True((await cache.AnswerAsync("/screens/home", Draw)).Stands);
        Assert.False((await cache.AnswerAsync("/screens/chart/0", Draw)).Stands);
        Assert.True((await cache.AnswerAsync("/screens/chart/" + PageCache.Kept, Draw)).Stands);
    }

    [Fact]
    public async Task APressDropsEveryDrawingAndOneBeingDrawnWhenItLandsIsNotKept()
    {
        var at = new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var cache = new PageCache(clock, clock.SessionZone, () => "a");
        var wait = TimeSpan.FromMilliseconds(50);

        await cache.AnswerAsync("/screens/watch", () => Task.FromResult(Drawn("before", at)), wait);

        var held = new TaskCompletionSource();
        var drawingPast = cache.AnswerAsync("/screens/paper", async () => { await held.Task; return Drawn("begun before", at); }, wait);

        cache.Pressed();

        // The screen waits for its drawing however long it takes, rather than answering with how it stood before the press.
        Assert.Equal(("after", false, false), Said(await cache.AnswerAsync("/screens/watch", async () => { await Task.Delay(300); return Drawn("after", at); }, wait)));

        var since = cache.AnswerAsync("/screens/paper", () => Task.FromResult(Drawn("begun after", at)), wait);

        Assert.Equal(("begun after", false, false), Said(await since));
        held.SetResult();
        await drawingPast;
        Assert.Equal(("begun after", true, true), Said(await cache.AnswerAsync("/screens/paper", () => Task.FromResult(Drawn("again", at)), wait)));
    }

    // A screen whose drawing ends at once is drawn afresh the next time it is asked for, however the threads fall: a drawing
    // that ended before it was held as running stayed held, and the screen answered with it until the surface restarted.
    [Fact]
    public async Task ADrawingThatEndsAtOnceIsNeverLeftAnsweringEveryLaterAsk()
    {
        var at = new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var cache = new PageCache(clock, clock.SessionZone);
        var stale = 0;

        await Parallel.ForAsync(0, 250_000, new ParallelOptions { MaxDegreeOfParallelism = 4 * Environment.ProcessorCount }, async (screen, _) =>
        {
            var key = "/screens/" + screen.ToString(System.Globalization.CultureInfo.InvariantCulture);

            await cache.AnswerAsync(key, () => Task.FromResult(Drawn("before", at)), TimeSpan.FromSeconds(30));

            if (Said(await cache.AnswerAsync(key, () => Task.FromResult(Drawn("after", at)), TimeSpan.FromSeconds(30))) == ("before", false, false))
            {
                Interlocked.Increment(ref stale);
            }
        });

        Assert.Equal(0, stale);
    }

    [Fact]
    public async Task NoMoreThanTwoDrawingsRunBehindAnswersAlreadyGiven()
    {
        var at = new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var cache = new PageCache(clock, clock.SessionZone);
        var wait = TimeSpan.FromMilliseconds(50);
        string[] screens = ["/screens/a", "/screens/b", "/screens/c"];

        foreach (var screen in screens)
        {
            await cache.AnswerAsync(screen, () => Task.FromResult(Drawn(screen, at)), wait);
        }

        var held = new TaskCompletionSource();
        var started = 0;

        foreach (var screen in screens)
        {
            Assert.Equal((screen, true, false), Said(await cache.AnswerAsync(screen, async () => { Interlocked.Increment(ref started); await held.Task; return Drawn(screen + " again", at); }, wait)));
        }

        Assert.Equal(PageCache.Behind, started);
        held.SetResult();
    }

    [Fact]
    public async Task TheMainScreensAreDrawnAtTheStartAndAgainOnceARunHasWrittenAndTheStoreHasSettled()
    {
        using var stopping = new CancellationTokenSource();
        var unwritten = TimeSpan.Zero;
        (string?, int) newest = ("night-1 close", 0);
        var drawn = new List<int>();
        var look = 0;

        await MainScreens.KeepDrawnAsync(
            () => false,
            () => unwritten,
            () => look == 5 ? throw new InvalidOperationException("the store is held") : Task.FromResult(newest),
            () => { drawn.Add(look); return Task.FromResult(true); },
            _ =>
            {
                look++;

                // Nothing new at the first look; a fill check still writing at the second; settled at the third; nothing new at the
                // fourth; the store held at the fifth, with a press waiting, which the sixth draws.
                (unwritten, newest) = look switch
                {
                    1 => (TimeSpan.FromHours(1), newest),
                    2 => (TimeSpan.FromSeconds(119), ("fill-check-2 fill-check", 0)),
                    3 => (MainScreens.Settled, newest),
                    4 => (TimeSpan.FromHours(1), newest),
                    5 => (TimeSpan.FromHours(1), ("fill-check-2 fill-check", 1)),
                    _ => (TimeSpan.FromHours(1), newest),
                };

                if (look == 8)
                {
                    stopping.Cancel();
                }

                return Task.CompletedTask;
            },
            stopping.Token);

        Assert.Equal([0, 3, 6], drawn);
        Assert.Equal(TimeSpan.FromMinutes(2), MainScreens.Settled);
    }

    // No redraw starts while a run is going, not the first as the surface starts and not one a fill check left to do, and one a run
    // begins beneath stops unfinished and is taken up again once the run has ended and the store has settled.
    // see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs
    [Fact]
    public async Task NoRedrawStartsWhileARunIsGoingAndOneARunBeginsBeneathIsTakenUpOnceItHasEnded()
    {
        using var stopping = new CancellationTokenSource();
        var (running, unwritten, finishes) = (true, TimeSpan.FromHours(1), true);
        (string?, int) newest = ("night-1 order-changes", 0);
        var drawn = new List<int>();
        var look = 0;

        await MainScreens.KeepDrawnAsync(
            () => running,
            () => unwritten,
            () => Task.FromResult(newest),
            () =>
            {
                drawn.Add(look);

                return Task.FromResult(finishes);
            },
            _ =>
            {
                look++;

                // The picker still going at the start and the first look; ended a minute ago at the second; settled at the third,
                // where a run begins beneath the redraw and stops it; going at the fourth; ended at the fifth, where the redraw is
                // taken up though nothing has been written since; nothing left to draw at the sixth; a fill check going at the
                // seventh and the eighth, its row written and the store left alone; and ended at the ninth.
                (running, unwritten, finishes) = look switch
                {
                    1 or 4 or 7 or 8 => (true, TimeSpan.FromHours(1), true),
                    2 => (false, TimeSpan.FromMinutes(1), true),
                    3 => (false, MainScreens.Settled, false),
                    _ => (false, TimeSpan.FromHours(1), true),
                };
                newest = look >= 7 ? ("fill-check-2 fill-check", 0) : newest;

                if (look == 11)
                {
                    stopping.Cancel();
                }

                return Task.CompletedTask;
            },
            stopping.Token);

        Assert.Equal([3, 5, 9], drawn);

        // Beneath one redraw: a run beginning while the second screen is drawn leaves the third and the fourth.
        var screens = new List<string>();
        var begun = false;

        Task Draw(string screen)
        {
            screens.Add(screen);
            begun = screen == "b";

            return Task.CompletedTask;
        }

        Assert.False(await MainScreens.EachAsync(["a", "b", "c", "d"], () => begun, Draw));
        Assert.Equal(["a", "b"], screens);
        begun = false;
        screens.Clear();
        Assert.True(await MainScreens.EachAsync(["c", "d"], () => begun, Draw));
        Assert.Equal(["c", "d"], screens);
    }

    // Each run's own file: held while it goes and named by its verb and process, given up as it ends; a file nothing holds names
    // nothing; a page's own ask holds none; and the drain and the labeller, which work through the night, delay no redraw where
    // every other run does.
    [Fact]
    public void ARunIsNamedUnderTheDataRootWhileItGoesAndTheRedrawWaitsForEveryRunButTheDrainAndTheLabeller()
    {
        using var root = new TemporaryDirectory();
        var process = Environment.ProcessId;

        Assert.Empty(RunningWork.Held(root.Path));
        Assert.False(RunningWork.DelaysTheRedraw(root.Path));

        foreach (var verb in new[] { "nightly", "judge-pick", "order-changes", "picks-proof", "site-sweep", "fill-check", "local-run", "loop-month" })
        {
            using (RunningWork.Begin(root.Path, verb, waited: true))
            {
                Assert.Equal([(verb, process)], RunningWork.Held(root.Path));
                Assert.True(RunningWork.DelaysTheRedraw(root.Path), verb);
            }

            Assert.Empty(RunningWork.Held(root.Path));
            Assert.False(RunningWork.DelaysTheRedraw(root.Path), verb);
        }

        // A fill check waiting by the clock for its check's time names no run, so it holds nothing back; the same verb's
        // reading does, and every other run is named from its start.
        // see: A fill check is named as running only once its wait for its check's time has ended
        Assert.Null(RunningWork.Begin(root.Path, "fill-check"));
        Assert.Empty(RunningWork.Held(root.Path));
        Assert.False(RunningWork.DelaysTheRedraw(root.Path));

        // The twenty nights' sweep the same, and a run waiting says so under a folder of its own that no redraw, no run started by
        // hand and no merge but one carrying a migration reads, named as running ten minutes before its work or at once where less
        // is left.
        // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
        Assert.Null(RunningWork.Begin(root.Path, "site-sweep"));

        foreach (var verb in new[] { "fill-check", "site-sweep", "drain", "picks-proof" })
        {
            using (RunningWork.Waiting(root.Path, verb))
            {
                Assert.Equal([(verb, process)], RunningWork.Waits(root.Path));
                Assert.Empty(RunningWork.Held(root.Path));
                Assert.False(RunningWork.DelaysTheRedraw(root.Path), verb);
                Assert.Null(RunningWork.TheRedrawWaitsFor(root.Path));
                Assert.Null(HandRuns.Going(root.Path));
            }

            Assert.Empty(RunningWork.Waits(root.Path));
        }

        var reads = new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);

        Assert.Equal(TimeSpan.FromMinutes(10), RunningWork.Ahead);
        Assert.Equal(reads.AddMinutes(-10), RunningWork.NamedFrom(reads, reads.AddHours(-1)));
        Assert.Equal(reads.AddMinutes(-4), RunningWork.NamedFrom(reads, reads.AddMinutes(-4)));
        Assert.Equal(reads.AddMinutes(1), RunningWork.NamedFrom(reads, reads.AddMinutes(1)));

        using (RunningWork.Begin(root.Path, "nightly"))
        {
            Assert.Equal([("nightly", process)], RunningWork.Held(root.Path));
        }

        // The off-peak run with them, which writes nothing itself while each of its steps names its own.
        foreach (var verb in new[] { "drain", "label-news", "off-peak" })
        {
            using (RunningWork.Begin(root.Path, verb))
            {
                Assert.Equal([(verb, process)], RunningWork.Held(root.Path));
                Assert.False(RunningWork.DelaysTheRedraw(root.Path), verb);
            }
        }

        foreach (var verb in new[] { "quote", "analysts", "analyst-ratings", "idea-box", "writers", string.Empty })
        {
            Assert.Null(RunningWork.Begin(root.Path, verb));
        }

        Assert.Null(RunningWork.Begin(Path.Combine(root.Path, "nowhere"), "nightly"));

        // A file a run that died left behind, and a night started by a build from before runs named themselves.
        File.WriteAllText(Path.Combine(root.Path, RunningWork.FolderName, "nightly-7.lock"), string.Empty);
        Assert.Empty(RunningWork.Held(root.Path));
        Assert.False(RunningWork.DelaysTheRedraw(root.Path));

        using (NightLock.Take(root.Path, "night-1"))
        {
            Assert.True(RunningWork.DelaysTheRedraw(root.Path));
        }
    }

    // The surface started as the runbook starts it while the picker's run goes: ten seconds on, Home, the first screen it draws,
    // has not been drawn for it, where with no run going it has; and once the run ends the surface draws it.
    [Fact]
    public async Task TheOperatorsSurfaceDrawsNoMainScreenWhileAWriterRuns()
    {
        using var store = SweptNight();
        var evening = new DateTimeOffset(2026, 10, 6, 3, 0, 0, TimeSpan.Zero);
        var clock = FixedClock.At(evening, SessionZones.UnitedStates);
        var picker = RunningWork.Begin(store.Root, "judge-pick", waited: true)!;

        using var factory = new Host(store.Root, clock);
        using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("EquityBrief:Pages:WarmOnStart", "true"));
        using var client = host.CreateClient();

        await Task.Delay(TimeSpan.FromSeconds(10));

        Assert.Contains("data-stands=\"now\"", await client.GetStringAsync("/screens/home"), StringComparison.Ordinal);

        // The run ended, and the store, which the surface wrote its own start to, last written an hour before by the fixed clock.
        picker.Dispose();
        File.SetLastWriteTimeUtc(store.DatabaseFile, evening.UtcDateTime.AddHours(-1));

        // The S&P 400's Home was asked by nobody, so a drawing of it is the surface's own.
        var drawn = string.Empty;

        for (var tries = 0; tries < 300 && !drawn.Contains("data-stands=\"true\"", StringComparison.Ordinal); tries++)
        {
            await Task.Delay(tries == 0 ? MainScreens.Asked + TimeSpan.FromSeconds(10) : TimeSpan.FromMilliseconds(500));
            drawn = await client.GetStringAsync("/screens/home?universe=400");
        }

        Assert.Contains("data-stands=\"true\"", drawn, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheMainScreensAreEachIndexsScreensTheSharedOnesAndTheLastTwentyNights()
    {
        var nights = Enumerable.Range(1, 25).Select(day => new DateOnly(2026, 10, day)).ToArray();
        var addresses = MainScreens.Addresses(nights);

        // Three indices of twenty screens, nine of them Paper trading's, the older versions' as it opens with none picked among
        // them, none of them Past picks, one the picker's nights and one the month's winners, the ten shared, and for the newest night and each of the 20
        // before it its Home and its Plans on each index and its Run page.
        // see: An earlier night's Home is drawn ahead and swept on every index, since its night picker opens the index being read
        Assert.Equal((3 * 20) + 10 + (21 * 7), addresses.Count);
        Assert.Equal(addresses.Count, addresses.Distinct().Count());
        Assert.Equal(new DateOnly(2026, 10, 5), MainScreens.EarliestNight(nights));
        Assert.Contains("#/home/2026-10-05", addresses);
        Assert.Contains("#/night/2026-10-24?universe=600", addresses);
        Assert.Contains("#/run/2026-10-24", addresses);
        Assert.Contains("#/home/2026-10-25", addresses);
        Assert.DoesNotContain("#/home/2026-10-04", addresses);
        Assert.DoesNotContain(MainScreens.Addresses([]), address => address.Contains("2026", StringComparison.Ordinal));

        // A night's seven follow one another, the newest night's first.
        Assert.Equal(
            ["#/home/2026-10-25", "#/night/2026-10-25", "#/home/2026-10-25?universe=400", "#/night/2026-10-25?universe=400", "#/home/2026-10-25?universe=600", "#/night/2026-10-25?universe=600", "#/run/2026-10-25", "#/home/2026-10-24"],
            addresses.Skip(70).Take(8));

        // One stock's page on each index holding a member, before the nights.
        var stocks = MainScreens.Addresses(nights, new Dictionary<string, string> { ["GSPC"] = "A", ["SML"] = "AAP" });

        Assert.Equal(["#/chart/A", "#/chart/AAP", "#/home/2026-10-25"], stocks.Skip(70).Take(3));
        Assert.Equal(addresses.Count + 2, stocks.Count);

        // Each is asked for under the name the shell's own ask is kept under, and by the endpoint that answers it.
        Assert.Equal("/screens/home", MainScreens.KeyOf("/screens/home", "?universe=500"));
        Assert.Equal("/screens/home?universe=400", MainScreens.KeyOf("/screens/home", "?universe=400"));
        Assert.Equal("/screens/run", MainScreens.KeyOf("/screens/run/", null));
        Assert.Equal("/screens/tonight?plan=AAPL", MainScreens.KeyOf("/screens/tonight", "?universe=500&plan=AAPL"));

        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var endpoints = host.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints.OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>().ToArray();

        foreach (var address in addresses)
        {
            var route = EquityBrief.Web.App.SinglePageApp.ServerRouteOf(address)!;
            var path = route.Split('?')[0];

            Assert.True(MainScreens.EndpointOf(endpoints, path) is not null, address);
        }

        var dated = MainScreens.EndpointOf(endpoints, "/screens/home/2026-10-05")!.Value;

        Assert.Equal(("/screens/home/{night?}", "2026-10-05"), (dated.Endpoint.RoutePattern.RawText, dated.Values["night"]));
        Assert.Equal("/screens/loop/case", MainScreens.EndpointOf(endpoints, "/screens/loop/case")!.Value.Endpoint.RoutePattern.RawText);

        // A page of its own address beside one whose pattern takes any part is answered by its own, as the server answers it.
        Assert.Equal("/screens/paper/changed", MainScreens.EndpointOf(endpoints, "/screens/paper/changed")!.Value.Endpoint.RoutePattern.RawText);
        Assert.Equal("/screens/paper/worth", MainScreens.EndpointOf(endpoints, "/screens/paper/worth")!.Value.Endpoint.RoutePattern.RawText);
        Assert.Equal("/screens/paper/shared", MainScreens.EndpointOf(endpoints, "/screens/paper/shared")!.Value.Endpoint.RoutePattern.RawText);
    }

    // The Run page's row is read by the app alone, which opens it on the page it was handed, so an address naming one is kept
    // under the Run page's own drawing and answered from it, and the server draws the same page with it or without it.
    // see: A screen answers with its newest drawing and says when it was drawn, and the main screens are drawn again after each night and fill check
    [Fact]
    public async Task TheRunPagesRowIsReadByTheAppAloneAndAnsweredFromTheRunPagesOwnDrawing()
    {
        Assert.Equal("/screens/run", MainScreens.KeyOf("/screens/run", "?row=store-not-copied"));
        Assert.Equal("/screens/run", MainScreens.KeyOf("/screens/run/", "?universe=500&row=backup"));
        Assert.Equal("/screens/run/2026-10-25?universe=400", MainScreens.KeyOf("/screens/run/2026-10-25", "?row=sweep&universe=400"));
        Assert.Equal("/screens/tonight?plan=AAPL&rows=50", MainScreens.KeyOf("/screens/tonight", "?plan=AAPL&rows=50"));

        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        Assert.Contains("query.get('" + EquityBrief.Web.Marks.MarkRenderer.StatusRowKey + "')", await client.GetStringAsync("/"), StringComparison.Ordinal);

        // The page's table of the surface's own answer times counts every ask, this one among them, so it is set aside.
        static string Drawn(string page) =>
            System.Text.RegularExpressions.Regex.Replace(page, "<table[^>]*data-route-times=\"\\d+\">.*?</table>", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline);

        var plain = await client.GetStringAsync("/screens/run");

        Assert.Contains("data-route-times=", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("data-route-times=", Drawn(plain), StringComparison.Ordinal);

        foreach (var row in (string[])["store-not-copied", "backup", "sweep"])
        {
            Assert.Equal(Drawn(plain), Drawn(await client.GetStringAsync("/screens/run?" + EquityBrief.Web.Marks.MarkRenderer.StatusRowKey + "=" + row)));
        }
    }

    // What a drawing stands on: the newest write to any file of the data root's folder or to the phase report, and the day; and
    // nothing while the exchange's session is open, when a page may draw a live quote.
    [Fact]
    public void ADrawingStandsOnTheStoreTheFilesBesideItTheReportAndTheDayAndOnNothingInTheSession()
    {
        using var folder = new TemporaryDirectory();
        var report = Path.Combine(folder.Path, "elsewhere", "phase-report.json");
        var file = Path.Combine(folder.Path, "equitybrief.db");

        Directory.CreateDirectory(Path.GetDirectoryName(report)!);
        File.WriteAllText(file, "a");
        File.WriteAllText(report, "{}");

        // 9:28 pm on 2 Dec 2026 in New York, the next day's 9:28 pm, 11 am on the Thursday, and 11 am on the Saturday after.
        FixedClock At(int month, int day, int hour, int minute) => FixedClock.At(new DateTimeOffset(2026, month, day, hour, minute, 0, TimeSpan.FromHours(-5)), SessionZones.UnitedStates);

        string? On(FixedClock clock) => MainScreens.Standing(folder.Path, report, clock);

        var evening = On(At(12, 2, 21, 28));

        Assert.NotNull(evening);
        Assert.Equal(evening, On(At(12, 2, 22, 0)));
        Assert.NotEqual(evening, On(At(12, 3, 21, 28)));
        Assert.Null(On(At(12, 3, 11, 0)));
        Assert.NotNull(On(At(12, 5, 11, 0)));

        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddSeconds(5));
        var stored = On(At(12, 2, 21, 28));
        Assert.NotEqual(evening, stored);

        File.WriteAllText(Path.Combine(folder.Path, "account.json"), "{}");
        File.SetLastWriteTimeUtc(Path.Combine(folder.Path, "account.json"), File.GetLastWriteTimeUtc(file).AddSeconds(5));
        var saved = On(At(12, 2, 21, 28));
        Assert.NotEqual(stored, saved);

        File.SetLastWriteTimeUtc(report, File.GetLastWriteTimeUtc(report).AddSeconds(5));
        Assert.NotEqual(saved, On(At(12, 2, 21, 28)));
    }

    // The runs whose rows move the main screens' redraw are the worker's own stages, and no other row moves it.
    [Fact]
    public async Task TheMainScreensAreDrawnAgainAfterEachRunThatChangesThePages()
    {
        using var store = SweptNight();
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        string[] stages =
        [
            EquityBrief.Worker.Paper.OrderChangesRun.Stage, EquityBrief.Worker.Paper.PicksProofKeeper.Stage,
            EquityBrief.Worker.OrderNews.OrderNewsReader.Stage, EquityBrief.Worker.OrderNews.OrderNewsReader.MembersStage,
            EquityBrief.Worker.Paper.FillCheck.Stage, EquityBrief.Worker.Paper.SiteSweepKeeper.Stage,
        ];

        void Row(string run, string stage) =>
            store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome) VALUES ('{run}', '{stage}', '2026-12-02T02:00:00Z', '2026-12-02T02:01:00Z', 'ok');");

        foreach (var stage in stages)
        {
            Row("a-run-of-" + stage, stage);
            Assert.Equal($"a-run-of-{stage} {stage}", await read.NewestWorkAsync());

            // Neither an ask a page makes nor a night's close, which the picker and the order changes write after, moves it.
            Row("an-ask-after-" + stage, "analysts");
            Row("a-close-after-" + stage, EquityBrief.Worker.Nights.NightClose.Stage);
            Assert.Equal($"a-run-of-{stage} {stage}", await read.NewestWorkAsync());
        }
    }

    // The last job's end, which the sweep holds every page's drawing to, is the newest end of the order changes', the proof's, the
    // news read's and a fill check's rows, whichever was written last; the sweep's own rows and every other stage's move it not.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    [Fact]
    public async Task TheLastJobsEndIsTheNewestEndOfTheRunsThatChangeThePages()
    {
        using var store = SweptNight();
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2090, 1, 3, 0, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));

        void Row(string run, string stage, string ended) =>
            store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome) VALUES ('{run}', '{stage}', '2090-01-01T00:00:00Z', '{ended}', 'ok');");

        Row("a-proof", EquityBrief.Worker.Paper.PicksProofKeeper.Stage, "2090-01-02T03:04:05Z");
        Assert.Equal(new DateTimeOffset(2090, 1, 2, 3, 4, 5, TimeSpan.Zero), await read.LastJobEndedAsync());

        // A fill check written after it that ended before it, the sweep's own row and a page's ask leave it where it was.
        Row("a-check", EquityBrief.Worker.Paper.FillCheck.Stage, "2090-01-02T03:00:00Z");
        Row("a-sweep", EquityBrief.Worker.Paper.SiteSweepKeeper.Stage, "2090-01-02T09:00:00Z");
        Row("an-ask", "analysts", "2090-01-02T09:00:00Z");
        Assert.Equal(new DateTimeOffset(2090, 1, 2, 3, 4, 5, TimeSpan.Zero), await read.LastJobEndedAsync());

        Row("the-changes", EquityBrief.Worker.Paper.OrderChangesRun.Stage, "2090-01-02T05:00:00Z");
        Assert.Equal(new DateTimeOffset(2090, 1, 2, 5, 0, 0, TimeSpan.Zero), await read.LastJobEndedAsync());

        Row("a-news-read", EquityBrief.Worker.OrderNews.OrderNewsReader.Stage, "2090-01-02T13:51:00Z");
        Assert.Equal(new DateTimeOffset(2090, 1, 2, 13, 51, 0, TimeSpan.Zero), await read.LastJobEndedAsync());
    }

    // The surface started as the runbook starts it, at an hour past any the closures table holds, so no session is open: each
    // main screen answers from a drawing made before it was asked for, with the page it would have drawn beneath the line; a
    // write makes the next answer a new drawing; and a press that wrote is drawn at once.
    [Fact]
    public async Task TheOperatorsSurfaceAnswersItsMainScreensFromDrawingsAndDrawsAgainAfterAWrite()
    {
        using var store = SweptNight();
        var clock = FixedClock.At(new DateTimeOffset(2090, 1, 2, 3, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        using var plain = new Host(store.Root, clock);
        using var asked = plain.CreateClient();
        var page = await asked.GetStringAsync("/screens/watch");

        // Started any other way it draws each screen as it is asked for.
        Assert.DoesNotContain("page-earlier", page, StringComparison.Ordinal);
        Assert.DoesNotContain("page-earlier", await asked.GetStringAsync("/screens/watch"), StringComparison.Ordinal);

        using var later = new Host(store.Root, FixedClock.At(new DateTimeOffset(2090, 1, 2, 3, 1, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        using var host = later.WithWebHostBuilder(builder => builder.UseSetting("EquityBrief:Pages:WarmOnStart", "true"));
        using var client = host.CreateClient();

        async Task<string> StandingAsync(string route)
        {
            for (var tries = 0; tries < 600; tries++)
            {
                var answer = await client.GetStringAsync(route);

                if (answer.StartsWith("<p class=\"page-earlier stands\"", StringComparison.Ordinal) && answer.Contains("data-stands=\"true\"", StringComparison.Ordinal))
                {
                    return answer;
                }

                await Task.Delay(200);
            }

            return string.Empty;
        }

        var answered = await StandingAsync("/screens/watch");

        Assert.Equal(page, answered[(answered.IndexOf("</p>", StringComparison.Ordinal) + 4)..]);
        Assert.Contains("Nothing has changed since.", answered, StringComparison.Ordinal);

        // An ask a page makes by itself is no press, and the drawing stands through one that writes nothing; any other post drops
        // it whatever it came to, so the next answer is drawn after it.
        using (await WatchPress(client, EquityBrief.Web.App.SinglePageApp.AnalystsRoute + "M2", fromThePage: false))
        {
            Assert.Contains("data-stands=\"true\"", await client.GetStringAsync("/screens/watch"), StringComparison.Ordinal);
        }

        using (var refused = await WatchPress(client, EquityBrief.Web.App.SinglePageApp.WatchPostRoute + "M2", fromThePage: false))
        {
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, refused.StatusCode);

            var anew = await client.GetStringAsync("/screens/watch");

            Assert.Contains("data-stands=\"now\"", anew, StringComparison.Ordinal);
            Assert.Equal(page, anew[(anew.IndexOf("</p>", StringComparison.Ordinal) + 4)..]);
        }

        // A press that writes: the next answer is drawn after it, and holds what it wrote.
        var member = (await new ReadApi(store.DatabaseFile, clock).UniverseAsync("GSPC", new DateOnly(2026, 10, 5)))[0].Ticker;

        using var pressed = await WatchPress(client, EquityBrief.Web.App.SinglePageApp.WatchPostRoute + member, fromThePage: true);

        Assert.Equal(System.Net.HttpStatusCode.OK, pressed.StatusCode);

        var after = await client.GetStringAsync("/screens/watch");

        Assert.Contains("data-stands=\"now\"", after, StringComparison.Ordinal);
        Assert.DoesNotContain($"data-ticker=\"{member}\"", page, StringComparison.Ordinal);
        Assert.Contains($"data-ticker=\"{member}\"", after, StringComparison.Ordinal);
    }
}
