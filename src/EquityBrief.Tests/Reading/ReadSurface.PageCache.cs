using System.Text;
using EquityBrief.Api.Reading;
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
            "<p class=\"page-earlier stands\" data-drawn-at=\"2026-12-02T02:28:00Z\" data-stands=\"true\">Drawn at 9:28 pm. Nothing has changed since.</p>",
            cache.EarlierLine(at, stands: true));
        Assert.Equal(
            "<p class=\"page-earlier\" data-drawn-at=\"2026-12-01T02:28:00Z\" data-stands=\"false\">Drawn at 9:28 pm on 30 Nov. Something has changed since, and a newer page is being drawn; open it again in a minute.</p>",
            cache.EarlierLine(at.AddDays(-1), stands: false));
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
            () => unwritten,
            () => look == 5 ? throw new InvalidOperationException("the store is held") : Task.FromResult(newest),
            () => { drawn.Add(look); return Task.CompletedTask; },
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

    [Fact]
    public async Task TheMainScreensAreEachIndexsScreensTheSharedOnesAndTheLastTwentyNights()
    {
        var nights = Enumerable.Range(1, 25).Select(day => new DateOnly(2026, 10, day)).ToArray();
        var addresses = MainScreens.Addresses(nights);

        // Three indices of thirteen screens, four of them Paper trading's from 24.57, the nine shared, and for the newest night and
        // each of the 20 before it its Home, its Plans on each index and its Run page.
        Assert.Equal((3 * 13) + 9 + (21 * 5), addresses.Count);
        Assert.Equal(addresses.Count, addresses.Distinct().Count());
        Assert.Equal(new DateOnly(2026, 10, 5), MainScreens.EarliestNight(nights));
        Assert.Contains("#/home/2026-10-05", addresses);
        Assert.Contains("#/night/2026-10-24?universe=600", addresses);
        Assert.Contains("#/run/2026-10-24", addresses);
        Assert.Contains("#/home/2026-10-25", addresses);
        Assert.DoesNotContain("#/home/2026-10-04", addresses);
        Assert.DoesNotContain(MainScreens.Addresses([]), address => address.Contains("2026", StringComparison.Ordinal));

        // A night's five follow one another, the newest night's first.
        Assert.Equal(["#/home/2026-10-25", "#/night/2026-10-25", "#/night/2026-10-25?universe=400", "#/night/2026-10-25?universe=600", "#/run/2026-10-25", "#/home/2026-10-24"], addresses.Skip(48).Take(6));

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
            EquityBrief.Worker.Nights.NightClose.Stage, EquityBrief.Worker.Paper.PicksProofKeeper.Stage, EquityBrief.Worker.Paper.OrderChangesRun.Stage,
            EquityBrief.Worker.Paper.FillCheck.Stage, EquityBrief.Worker.Paper.SiteSweepKeeper.Stage,
        ];

        void Row(string run, string stage) =>
            store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome) VALUES ('{run}', '{stage}', '2026-12-02T02:00:00Z', '2026-12-02T02:01:00Z', 'ok');");

        foreach (var stage in stages)
        {
            Row("a-run-of-" + stage, stage);
            Assert.Equal($"a-run-of-{stage} {stage}", await read.NewestWorkAsync());

            Row("an-ask-after-" + stage, "analysts");
            Assert.Equal($"a-run-of-{stage} {stage}", await read.NewestWorkAsync());
        }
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
            Assert.StartsWith("<p class=\"page-earlier stands\"", await client.GetStringAsync("/screens/watch"), StringComparison.Ordinal);
        }

        using (var refused = await WatchPress(client, EquityBrief.Web.App.SinglePageApp.WatchPostRoute + "M2", fromThePage: false))
        {
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal(page, await client.GetStringAsync("/screens/watch"));
        }

        // A press that writes: the next answer is drawn after it, and holds what it wrote.
        var member = (await new ReadApi(store.DatabaseFile, clock).UniverseAsync("GSPC", new DateOnly(2026, 10, 5)))[0].Ticker;

        using var pressed = await WatchPress(client, EquityBrief.Web.App.SinglePageApp.WatchPostRoute + member, fromThePage: true);

        Assert.Equal(System.Net.HttpStatusCode.OK, pressed.StatusCode);

        var after = await client.GetStringAsync("/screens/watch");

        Assert.DoesNotContain("page-earlier", after, StringComparison.Ordinal);
        Assert.DoesNotContain($"data-ticker=\"{member}\"", page, StringComparison.Ordinal);
        Assert.Contains($"data-ticker=\"{member}\"", after, StringComparison.Ordinal);
    }
}
