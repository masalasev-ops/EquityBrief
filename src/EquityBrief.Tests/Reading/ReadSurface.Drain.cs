using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Passes;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Research;

namespace EquityBrief.Tests.Reading;

// read-surface: a press starting the worker's drain, from a copy of the worker's build, and
// the drain paying the off-peak rate for every pass it runs.
public partial class ReadSurface
{
    // A launcher that records each start and starts nothing, so a route is hosted without a
    // drain reaching a model.
    internal sealed class RecordingLauncher : IDrainLauncher
    {
        public const string Line = "The worker was asked to start by the suite.";

        public int Started { get; private set; }

        public int RestStarted { get; private set; }

        public DrainStart Start()
        {
            Started++;

            return new DrainStart(true, Line);
        }

        public DrainStart StartTheRestOfTheNight()
        {
            RestStarted++;

            return new DrainStart(true, Line);
        }

        // Each quote job asked for, with the name and the instant its page asked.
        public List<(string Ticker, DateTimeOffset AskedAt)> Quotes { get; } = [];

        public DrainStart StartTheQuote(string ticker, DateTimeOffset askedAt)
        {
            Quotes.Add((ticker, askedAt));

            return new DrainStart(true, Line);
        }

        // Each analyst job and ratings job asked for, with the stock and the instant its page asked.
        public List<(string Ticker, DateTimeOffset AskedAt)> Analysts { get; } = [];

        public List<(string Ticker, DateTimeOffset AskedAt)> Ratings { get; } = [];

        public DrainStart StartTheAnalysts(string ticker, DateTimeOffset askedAt)
        {
            Analysts.Add((ticker, askedAt));

            return new DrainStart(true, Line);
        }

        public DrainStart StartTheRatings(string ticker, DateTimeOffset askedAt)
        {
            Ratings.Add((ticker, askedAt));

            return new DrainStart(true, Line);
        }

        // How many times the queue page's press asked for the off-peak run.
        public int OffPeakStarts { get; private set; }

        public DrainStart StartTheOffPeakRun()
        {
            OffPeakStarts++;

            return new DrainStart(true, Line);
        }

        // Each Write now press's drain asked for, with the name and whether at the peak price.
        public List<(string Ticker, bool AtPeak)> Now { get; } = [];

        public DrainStart StartNow(string ticker, bool atPeak)
        {
            Now.Add((ticker, atPeak));

            return new DrainStart(true, Line);
        }
    }

    // A clock the drain's own wait moves on, so the instant a pass starts at is the one the
    // wait chose and never the machine's.
    sealed class WaitedClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = start;

        public TimeZoneInfo SessionZone { get; } = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);
    }

    static DateTimeOffset UtcAt(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    static TemporaryStore RequestsFor(params string[] tickers)
    {
        var store = new TemporaryStore().Migrated();

        // One second apart in the order given, which is the order the drain takes them in.
        for (var at = 0; at < tickers.Length; at++)
        {
            store.Execute(
                "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES "
                + $"('{tickers[at]}', '2026-09-20T12:00:0{at}Z', 'list', 'paid', 'outstanding');");
        }

        return store;
    }

    [Fact]
    public async Task APressOverEitherRouteWritesOneRequestAndAsksOneLauncherToStartOneDrain()
    {
        using var store = await FixtureReplay.ReplayedAsync();

        var launcher = new RecordingLauncher();

        using var host = new PassHost(store.Root) { Launcher = launcher };
        using var client = host.CreateClient();

        Assert.Contains("KEYS", await client.GetStringAsync("/screens/name/KEYS"), StringComparison.Ordinal);

        // From a row of tonight's list and from a name's own page, the two places a press is made.
        var fromList = await client.SendAsync(Press(SinglePageApp.PassRoute, "KEYS", SinglePageApp.PassHeaderValue, ("from", "list")));

        Assert.Equal(HttpStatusCode.Accepted, fromList.StatusCode);
        Assert.Equal(1, launcher.Started);

        var fromName = await client.SendAsync(Press(SinglePageApp.PassRoute, "AAPL", SinglePageApp.PassHeaderValue, ("from", "name")));

        Assert.Equal(HttpStatusCode.Accepted, fromName.StatusCode);
        Assert.Equal(2, launcher.Started);

        Assert.Equal(
            [["AAPL", "name", "outstanding"], ["KEYS", "list", "outstanding"]],
            Rows(store, "SELECT ticker, asked_from, state FROM research_request ORDER BY ticker;"));

        // The reply says what the launcher came to, after the line saying the name is queued.
        var said = WebUtility.HtmlDecode(await fromList.Content.ReadAsStringAsync());

        Assert.Contains("data-drain=\"true\"", said, StringComparison.Ordinal);
        Assert.Contains("KEYS is in the queue. " + RecordingLauncher.Line, said, StringComparison.Ordinal);

        // A press that wrote nothing starts nothing: a name already waiting, a press without
        // the page's header and a name the index does not hold.
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(Press(SinglePageApp.PassRoute, "KEYS", SinglePageApp.PassHeaderValue, ("from", "name")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Press(SinglePageApp.PassRoute, "MSFT", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(Press(SinglePageApp.PassRoute, "ZZZZ", SinglePageApp.PassHeaderValue))).StatusCode);

        Assert.Equal(2, launcher.Started);
    }

    [Fact]
    public void TheShippedSourceStartsAProcessInFourPlacesTheLauncherAPressAsksThePublishVerbTheCopysLayoutCheckAndTheOffPeakRun()
    {
        // No shipped file started a process from 9.2 until 11.1 made a press start the worker's
        // drain. The launcher the press asks starts the worker at one call, and from the 18.4 correction of 2026-10-28 the
        // worker's publish verb starts the read surface built beside it with the copy's verb at one call and waits for it,
        // since the worker cannot reference the surface that draws the screens; and from the correction of 2026-11-26 the
        // copy's verb starts a browser the machine has at one call to lay Home and Tonight out beside the app's, from 24.50 the
        // one call the suite's alignment check starts it by as well; and from the 24.56 correction of 2026-12-04 the worker's
        // off-peak verb starts each of its steps at one call from its own build; a fifth
        // place starting a process, for a pass or anything else, fails here. It reads the source because what it asserts is
        // where a thing is not.
        // see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element
        var started = Directory
            .EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains(Path.Combine("src", "EquityBrief.Tests"), StringComparison.Ordinal))
            .Where(file => Regex.IsMatch(File.ReadAllText(file), @"Process\.Start|ProcessStartInfo"))
            .Select(file => Path.GetRelativePath(Repository.Root, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal([LayoutSource, LauncherSource, PublisherSource, OffPeakSource], started);

        var launcher = File.ReadAllText(Path.Combine(Repository.Root, LauncherSource));

        Assert.Single(Regex.Matches(launcher, @"Process\.Start\("));
        Assert.Single(Regex.Matches(File.ReadAllText(Path.Combine(Repository.Root, LayoutSource)), @"Process\.Start\("));
        Assert.Single(Regex.Matches(File.ReadAllText(Path.Combine(Repository.Root, PublisherSource)), @"\.Start\(\)"));
        Assert.Single(Regex.Matches(File.ReadAllText(Path.Combine(Repository.Root, OffPeakSource)), @"\.Start\(\)"));

        // And the page's own script sends the header the route requires.
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains($"'{SinglePageApp.PassHeader}': '{SinglePageApp.PassHeaderValue}'", shell, StringComparison.Ordinal);
        Assert.Contains("research-control", shell, StringComparison.Ordinal);
    }

    const string LauncherSource = "src/EquityBrief.Core/Research/DrainLauncher.cs";

    const string LayoutSource = "src/EquityBrief.Api/Cloudflare/PageBrowser.cs";

    const string PublisherSource = "src/EquityBrief.Worker/Cloudflare/SitePublisher.cs";

    const string OffPeakSource = "src/EquityBrief.Worker/Research/OffPeakDesk.cs";

    [Fact]
    public void TheDrainIsStartedFromACopyOfTheWorkersBuildAndNeverFromTheBuildItself()
    {
        using var root = new TemporaryDirectory();

        var build = Path.Combine(root.Path, "build");
        var data = Path.Combine(root.Path, "data-root");

        Directory.CreateDirectory(Path.Combine(build, "runtimes"));
        File.WriteAllText(Path.Combine(build, WorkerDrainLauncher.Assembly), "the worker");
        File.WriteAllText(Path.Combine(build, "appsettings.json"), "{}");
        File.WriteAllText(Path.Combine(build, "runtimes", "native.bin"), "native");

        var now = UtcAt("2026-09-23T19:01:00Z");
        var asked = new List<ProcessStartInfo>();
        var launcher = new WorkerDrainLauncher(root.Path, build, data, FixedClock.At(now, SessionZones.UnitedStates), info =>
        {
            asked.Add(info);

            return true;
        });

        // A copy nothing has been started from for longer than a copy is kept, and one inside it.
        var copies = Path.Combine(data, WorkerDrainLauncher.CopiesFolder);
        var old = Path.Combine(copies, "old");
        var recent = Path.Combine(copies, "recent");

        Directory.CreateDirectory(old);
        Directory.CreateDirectory(recent);
        Directory.SetLastWriteTimeUtc(old, (now - WorkerDrainLauncher.KeptFor - TimeSpan.FromMinutes(1)).UtcDateTime);
        Directory.SetLastWriteTimeUtc(recent, (now - WorkerDrainLauncher.KeptFor + TimeSpan.FromMinutes(1)).UtcDateTime);

        var first = launcher.Start();

        Assert.True(first.Started);

        var info = Assert.Single(asked);
        var assembly = info.ArgumentList[0];
        var copy = Path.GetDirectoryName(assembly)!;

        // Started from a copy under the data root, and never from the build it was made from.
        Assert.Equal(copies, Path.GetDirectoryName(copy));
        Assert.False(assembly.StartsWith(build, StringComparison.Ordinal));
        Assert.Equal(Path.Combine(copy, WorkerDrainLauncher.Assembly), assembly);
        Assert.Equal([assembly, WorkerDrainLauncher.Verb], info.ArgumentList);
        Assert.Equal(WorkerDrainLauncher.Executable, info.FileName);
        Assert.Equal(root.Path, info.WorkingDirectory);
        Assert.Equal(data, info.Environment[WorkerDrainLauncher.DataRootVariable]);

        // Handed the checkout's secrets file by path, unless the surface's own environment names one.
        Assert.Equal(
            Environment.GetEnvironmentVariable(NightBuild.SecretsFileVariable) is { Length: > 0 } named ? named : NightBuild.SecretsFileIn(root.Path),
            info.Environment[NightBuild.SecretsFileVariable]);
        Assert.False(info.UseShellExecute);
        Assert.True(info.CreateNoWindow);

        // The copy holds every file of the build, byte for byte.
        foreach (var file in Directory.EnumerateFiles(build, "*", SearchOption.AllDirectories))
        {
            Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(Path.Combine(copy, Path.GetRelativePath(build, file))));
        }

        // The copy nothing started from for longer than a copy is kept is gone, and the one
        // inside it stays, since a drain may still be running from it.
        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(recent));

        // A second press over the same build starts from the same copy, and a build made again
        // is copied again.
        Assert.True(launcher.Start().Started);
        Assert.Equal(assembly, asked[1].ArgumentList[0]);

        File.SetLastWriteTimeUtc(Path.Combine(build, WorkerDrainLauncher.Assembly), (now + TimeSpan.FromHours(4)).UtcDateTime);

        Assert.True(launcher.Start().Started);

        var again = Path.GetDirectoryName(asked[2].ArgumentList[0])!;

        Assert.NotEqual(copy, again);
        Assert.Equal(
            new[] { copy, again, recent }.Order(StringComparer.Ordinal),
            Directory.GetDirectories(copies).Order(StringComparer.Ordinal));

        // A build holding no worker starts nothing and says why.
        File.Delete(Path.Combine(build, WorkerDrainLauncher.Assembly));

        var none = launcher.Start();

        Assert.False(none.Started);
        Assert.Contains("no worker is built", none.Line, StringComparison.Ordinal);
        Assert.Equal(3, asked.Count);
    }

    [Fact]
    public void ACopyTheSystemRefusesToMoveIntoPlaceIsMovedAgainAndARefusalNamesNoRootedPath()
    {
        using var root = new TemporaryDirectory();

        var build = Path.Combine(root.Path, "build");

        Directory.CreateDirectory(build);
        File.WriteAllText(Path.Combine(build, WorkerDrainLauncher.Assembly), "the worker");

        var now = UtcAt("2026-10-07T01:35:14Z");

        (WorkerDrainLauncher Launcher, List<ProcessStartInfo> Started, List<TimeSpan> Waits, string Copies) Over(string data, Action<string, string> move)
        {
            var started = new List<ProcessStartInfo>();
            var waits = new List<TimeSpan>();
            var launcher = new WorkerDrainLauncher(root.Path, build, Path.Combine(root.Path, data), FixedClock.At(now, SessionZones.UnitedStates), info =>
            {
                started.Add(info);

                return true;
            }, move: move, pause: waits.Add);

            return (launcher, started, waits, Path.Combine(root.Path, data, WorkerDrainLauncher.CopiesFolder));
        }

        static Exception Denied(string from) => new UnauthorizedAccessException($"Access to the path '{from}' is denied.");

        // Refused twice, as the move of the night of 2026-10-06 was, and then made: the worker starts from the copy, the
        // move asked three times with two waits of half a second between, and no partial copy is left.
        var moves = 0;
        var twice = Over("refused-twice", (from, to) =>
        {
            if (++moves <= 2)
            {
                throw Denied(from);
            }

            Directory.Move(from, to);
        });

        Assert.True(twice.Launcher.Start().Started);
        Assert.Equal((3, 2), (moves, twice.Waits.Count));
        Assert.All(twice.Waits, wait => Assert.Equal(WorkerDrainLauncher.MoveApart, wait));
        Assert.Equal(twice.Copies, Path.GetDirectoryName(Path.GetDirectoryName(Assert.Single(twice.Started).ArgumentList[0])));
        Assert.Single(Directory.GetDirectories(twice.Copies));

        // Refused every time: nothing starts, the move asked as many times as it is tried with a wait between each, the
        // partial copy removed, and the line naming the copy under the data root with no path the machine roots.
        moves = 0;

        var always = Over("refused-always", (from, _) =>
        {
            moves++;

            throw Denied(from);
        });
        var refused = always.Launcher.Start();

        Assert.False(refused.Started);
        Assert.Equal((WorkerDrainLauncher.MoveAttempts, WorkerDrainLauncher.MoveAttempts - 1, 0), (moves, always.Waits.Count, always.Started.Count));
        Assert.Empty(Directory.GetDirectories(always.Copies));
        Assert.StartsWith($"The worker was not started, because its build could not be copied to start from: Access to the path '{WorkerDrainLauncher.CopiesFolder}{Path.DirectorySeparatorChar}", refused.Line, StringComparison.Ordinal);
        Assert.EndsWith(".partial' is denied.", refused.Line, StringComparison.Ordinal);
        Assert.DoesNotContain(root.Path, refused.Line, StringComparison.OrdinalIgnoreCase);

        // Refused because another launch's copy of the same build moved into place first: the worker starts from that
        // copy at once, and this launch's partial copy is removed.
        moves = 0;

        var beaten = Over("beaten", (from, to) =>
        {
            moves++;
            Directory.CreateDirectory(to);
            File.WriteAllText(Path.Combine(to, WorkerDrainLauncher.Assembly), "the other launch's copy");

            throw new IOException($"Cannot create '{to}' because a file or directory with the same name already exists.");
        });

        Assert.True(beaten.Launcher.Start().Started);
        Assert.Equal((1, 0), (moves, beaten.Waits.Count));
        Assert.Equal("the other launch's copy", File.ReadAllText(Assert.Single(beaten.Started).ArgumentList[0]));
        Assert.Single(Directory.GetDirectories(beaten.Copies));
    }

    [Fact]
    public void TheWorkersBuildIsFoundBesideTheSurfacesOwnAndNeverBesideTheSuites()
    {
        var checkout = Repository.Root;
        var surface = Path.Combine(checkout, "src", "EquityBrief.Api", "bin", "Debug", "net10.0");

        Assert.Equal(
            Path.Combine(checkout, "src", "EquityBrief.Worker", "bin", "Debug", "net10.0"),
            WorkerDrainLauncher.WorkerBuildBeside(checkout, surface));

        // The suite hosts the surface from its own build, so a press under test finds no worker
        // beside it, and neither does a surface outside any checkout or at its project's root.
        Assert.Null(WorkerDrainLauncher.WorkerBuildBeside(checkout, AppContext.BaseDirectory));
        Assert.Null(WorkerDrainLauncher.WorkerBuildBeside(checkout, Path.Combine(checkout, "src", "EquityBrief.Api")));
        Assert.Null(WorkerDrainLauncher.WorkerBuildBeside(null, surface));

        // And the shipped launcher handed no build starts nothing.
        var asked = 0;
        var refused = new WorkerDrainLauncher(checkout, null, Path.Combine(checkout, "data-ci"), FixedClock.At(UtcAt("2026-09-23T19:01:00Z"), SessionZones.UnitedStates), _ =>
        {
            asked++;

            return true;
        }).Start();

        Assert.False(refused.Started);
        Assert.Equal(0, asked);
    }

    // The windows the shipped prices state, 01:00 to 04:00 and 06:00 to 10:00 UTC on weekdays,
    // worked by hand at both edges of each, on a Friday, and on a Saturday and a Sunday, which
    // name no window.
    [Theory]
    [InlineData("2026-09-21T00:59:59Z", null)]
    [InlineData("2026-09-21T01:00:00Z", "2026-09-21T04:00:00Z")]
    [InlineData("2026-09-21T03:59:59Z", "2026-09-21T04:00:00Z")]
    [InlineData("2026-09-21T04:00:00Z", null)]
    [InlineData("2026-09-21T05:59:59Z", null)]
    [InlineData("2026-09-21T06:00:00Z", "2026-09-21T10:00:00Z")]
    [InlineData("2026-09-21T09:59:59Z", "2026-09-21T10:00:00Z")]
    [InlineData("2026-09-21T10:00:00Z", null)]
    [InlineData("2026-09-25T06:30:00Z", "2026-09-25T10:00:00Z")]
    [InlineData("2026-09-26T02:00:00Z", null)]
    [InlineData("2026-09-20T07:00:00Z", null)]
    public async Task ADrainStartedInsideAPeakWindowWaitsForItsEndAndOneStartedOutsideBeginsAtOnce(string started, string? waitsUntil)
    {
        using var store = RequestsFor("KEYS");

        var clock = new WaitedClock(UtcAt(started));
        var waits = new List<DateTimeOffset>();
        var passes = new List<DateTimeOffset>();

        await RequestDrain.DrainAsync(
            store.DatabaseFile,
            clock,
            _ =>
            {
                passes.Add(clock.UtcNow);

                return Task.CompletedTask;
            },
            [Providers.ResearchModelFeedTests.Pinned().Pricing],
            until =>
            {
                waits.Add(until);
                clock.UtcNow = until;

                return Task.CompletedTask;
            });

        var begins = waitsUntil is null ? UtcAt(started) : UtcAt(waitsUntil);

        Assert.Equal(waitsUntil is null ? [] : [begins], waits);
        Assert.Equal([begins], passes);
    }

    // The bound worked by hand at each window's edges, on a weekday and on a Saturday. The longest
    // pass the store holds is twenty-six minutes, so a request taken at the last second whose pass
    // would end before a window opens starts then, and one a second later waits for the window to
    // end. The median, fifteen minutes, would have let the second run into the window. The queue
    // page states the same instant, from the one function the drain calls.
    // see: A pass starts only where the longest pass the store holds would end before a peak window opens
    [Theory]
    [InlineData("2026-09-24T00:33:59Z", "2026-09-24T00:33:59Z")]
    [InlineData("2026-09-24T00:34:00Z", "2026-09-24T04:00:00Z")]
    [InlineData("2026-09-24T05:33:59Z", "2026-09-24T05:33:59Z")]
    [InlineData("2026-09-24T05:34:00Z", "2026-09-24T10:00:00Z")]
    [InlineData("2026-09-26T00:34:00Z", "2026-09-26T00:34:00Z")]
    [InlineData("2026-09-26T05:34:00Z", "2026-09-26T05:34:00Z")]
    public async Task ADrainTakesARequestOnlyWhereTheLongestPassItHoldsWouldEndBeforeTheNextPeakWindow(string now, string begins)
    {
        using var store = RequestsFor("KEYS");

        // Two passes that ran to their end, twenty-six minutes and four.
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome) VALUES "
            + "('research-20260919T030000Z-NVDA', 'research', '2026-09-19T03:25:00Z', '2026-09-19T03:26:00Z', 'ok'),"
            + "('research-20260920T100000Z-DGX', 'research', '2026-09-20T10:03:00Z', '2026-09-20T10:04:00Z', 'ok');");

        var pricing = Providers.ResearchModelFeedTests.Pinned().Pricing;
        var clock = new WaitedClock(UtcAt(now));
        var waits = new List<DateTimeOffset>();
        var passes = new List<DateTimeOffset>();

        await RequestDrain.DrainAsync(
            store.DatabaseFile,
            clock,
            _ =>
            {
                passes.Add(clock.UtcNow);

                return Task.CompletedTask;
            },
            [pricing],
            until =>
            {
                waits.Add(until);
                clock.UtcNow = until;

                return Task.CompletedTask;
            });

        Assert.Equal([UtcAt(begins)], passes);
        Assert.Equal(now == begins ? [] : [UtcAt(begins)], waits);

        var time = Assert.Single(
            QueueTimes.For(
                [Request("KEYS", "2026-09-20T12:00:00Z", ResearchRequests.Outstanding)],
                new Dictionary<RequestRow, DateTimeOffset?>(),
                QueueTimes.Estimate([TimeSpan.FromMinutes(26), TimeSpan.FromMinutes(4)]),
                [pricing],
                UtcAt(now)));

        Assert.Equal((now == begins ? TimeBasis.Now : TimeBasis.PeakEnds, UtcAt(begins)), (time.Basis, time.Starts!.Value));
    }

    [Fact]
    public async Task ADrainWithNothingOutstandingEndsWithoutWaitingEvenInsideAPeakWindow()
    {
        using var store = RequestsFor();

        // Inside the first window on a Monday, with nothing asked for.
        var clock = new WaitedClock(UtcAt("2026-09-21T02:00:00Z"));
        var waits = new List<DateTimeOffset>();

        var (taken, written) = await RequestDrain.DrainAsync(
            store.DatabaseFile,
            clock,
            _ => throw new InvalidOperationException("nothing is outstanding, so no pass runs"),
            [Providers.ResearchModelFeedTests.Pinned().Pricing],
            until =>
            {
                waits.Add(until);
                clock.UtcNow = until;

                return Task.CompletedTask;
            });

        Assert.Equal((0, 0), (taken, written));
        Assert.Empty(waits);
    }

    [Fact]
    public async Task ADrainThatReachesAPeakWindowBetweenPassesWaitsThereBeforeTheNext()
    {
        using var store = RequestsFor("KEYS", "AAPL");

        // Started off-peak at 00:40 on a Monday, and the first pass takes half an hour, so it
        // ends at 01:10, inside the first window.
        var clock = new WaitedClock(UtcAt("2026-09-21T00:40:00Z"));
        var waits = new List<DateTimeOffset>();
        var passes = new List<(string Ticker, DateTimeOffset At)>();

        await RequestDrain.DrainAsync(
            store.DatabaseFile,
            clock,
            verb =>
            {
                passes.Add((verb[2], clock.UtcNow));
                clock.UtcNow += TimeSpan.FromMinutes(30);

                return Task.CompletedTask;
            },
            [Providers.ResearchModelFeedTests.Pinned().Pricing],
            until =>
            {
                waits.Add(until);
                clock.UtcNow = until;

                return Task.CompletedTask;
            });

        Assert.Equal([("KEYS", UtcAt("2026-09-21T00:40:00Z")), ("AAPL", UtcAt("2026-09-21T04:00:00Z"))], passes);
        Assert.Equal([UtcAt("2026-09-21T04:00:00Z")], waits);

        // The second request waited as outstanding and was claimed at the window's end, which
        // is the instant its settle is bounded by.
        Assert.Empty(Rows(store, "SELECT ticker FROM research_request WHERE state IN ('outstanding', 'writing');"));
    }

    [Fact]
    public async Task ASecondDrainStartedWhileOneRunsClaimsNoRequestTheFirstHolds()
    {
        using var store = RequestsFor("KEYS", "AAPL");

        // A Sunday, which names no peak window, so neither drain waits.
        var clock = FixedClock.At(UtcAt("2026-09-20T12:00:05Z"), SessionZones.UnitedStates);
        var pricing = Providers.ResearchModelFeedTests.Pinned().Pricing;
        var first = new List<string>();
        var second = new List<string>();
        var held = new List<string>();

        static Task NoWait(DateTimeOffset _) => throw new InvalidOperationException("nothing here is at peak, so nothing waits");

        var (taken, _) = await RequestDrain.DrainAsync(
            store.DatabaseFile,
            clock,
            async verb =>
            {
                first.Add(verb[2]);

                // While the first drain holds its request, a second is started and runs to its end.
                if (first.Count == 1)
                {
                    held.AddRange(Rows(store, "SELECT ticker FROM research_request WHERE state = 'writing';").Select(row => row[0]));

                    await RequestDrain.DrainAsync(
                        store.DatabaseFile,
                        clock,
                        other =>
                        {
                            second.Add(other[2]);

                            return Task.CompletedTask;
                        },
                        [pricing],
                        NoWait);
                }
            },
            [pricing],
            NoWait);

        Assert.Equal(["KEYS"], held);
        Assert.Equal(["KEYS"], first);
        Assert.Equal(["AAPL"], second);
        Assert.Equal(1, taken);

        // Each request settled once, by the drain that claimed it, and nothing is left waiting.
        Assert.Empty(Rows(store, "SELECT ticker FROM research_request WHERE state IN ('outstanding', 'writing');"));
    }

    // A pass that ends on an error it wrote no run for, as QCOM's did on 2026-10-03 on a news window that timed out on
    // every try: its request is settled as refused with the error and the drain goes on to the next, where the drain had
    // ended there and left the request being written.
    // see: A request a drain left being written is put back as outstanding by the next drain, and a pass that fails settles its request as refused
    [Fact]
    public async Task APassThatEndsOnAnErrorSettlesItsRequestAsRefusedAndTheDrainGoesOn()
    {
        using var store = RequestsFor("QCOM", "AAPL");

        // A Sunday, which names no peak window, so the drain waits for nothing.
        var clock = FixedClock.At(UtcAt("2026-09-20T12:00:05Z"), SessionZones.UnitedStates);
        var passes = new List<string>();

        var (taken, _) = await RequestDrain.DrainAsync(
            store.DatabaseFile,
            clock,
            verb =>
            {
                passes.Add(verb[2]);

                return verb[2] == "QCOM" ? throw new TaskCanceledException("The operation was canceled.") : Task.CompletedTask;
            },
            [Providers.ResearchModelFeedTests.Pinned().Pricing],
            _ => throw new InvalidOperationException("nothing here is at peak, so nothing waits"));

        Assert.Equal(["QCOM", "AAPL"], passes);
        Assert.Equal(2, taken);
        Assert.Equal(
            "refused|the pass stopped on an error before it wrote its run: The operation was canceled.",
            Assert.Single(Rows(store, "SELECT state || '|' || reason FROM research_request WHERE ticker = 'QCOM';"))[0]);
        Assert.Empty(Rows(store, "SELECT ticker FROM research_request WHERE state IN ('outstanding', 'writing');"));
    }

    // A request a drain left being written when it ended is put back as outstanding before the next drain claims, which
    // the drain verb does once it holds the lock, and is taken in its turn; no request in another state moves.
    // see: A request a drain left being written is put back as outstanding by the next drain, and a pass that fails settles its request as refused
    [Fact]
    public async Task ARequestADrainLeftBeingWrittenIsPutBackByTheNextDrainAndTakenInItsTurn()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state, settled_at, run_id, reason) VALUES " +
            "('QCOM', '2026-10-03T00:26:14Z', 'night', 'paid', 'writing', NULL, NULL, NULL), " +
            "('KEYS', '2026-10-03T01:00:00Z', 'list', 'paid', 'outstanding', NULL, NULL, NULL), " +
            "('AAPL', '2026-10-01T10:00:00Z', 'name', 'paid', 'written', '2026-10-01T10:05:00Z', 'research-20261001T100100Z-AAPL', NULL), " +
            "('MO', '2026-10-01T11:00:00Z', 'name', 'paid', 'refused', '2026-10-01T11:05:00Z', NULL, 'the pass left no run at all'), " +
            "('IT', '2026-10-01T12:00:00Z', 'list', 'paid', 'withdrawn', '2026-10-01T12:01:00Z', NULL, NULL);");

        Assert.Equal(1, await RequestDrain.PutBackAsync(store.DatabaseFile));
        Assert.Equal(
            ["AAPL|written", "IT|withdrawn", "KEYS|outstanding", "MO|refused", "QCOM|outstanding"],
            Rows(store, "SELECT ticker || '|' || state FROM research_request ORDER BY ticker;").Select(row => row[0]));

        // The next drain takes it first, as the oldest outstanding, on a Saturday, which names no peak window.
        var clock = FixedClock.At(UtcAt("2026-10-03T02:00:00Z"), SessionZones.UnitedStates);
        var passes = new List<string>();

        await RequestDrain.DrainAsync(
            store.DatabaseFile,
            clock,
            verb =>
            {
                passes.Add(verb[2]);

                return Task.CompletedTask;
            },
            [Providers.ResearchModelFeedTests.Pinned().Pricing],
            _ => throw new InvalidOperationException("nothing here is at peak, so nothing waits"));

        Assert.Equal(["QCOM", "KEYS"], passes);

        // The drain verb puts back once it holds the lock and before it claims, read off its own source.
        var program = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Program.cs"));
        var drainVerb = program[program.IndexOf("static async Task<int> Drain(string[] args)", StringComparison.Ordinal)..];
        var locked = drainVerb.IndexOf("DrainLock.AcquireAsync", StringComparison.Ordinal);
        var putBack = drainVerb.IndexOf("RequestDrain.PutBackAsync", StringComparison.Ordinal);
        var drained = drainVerb.IndexOf("RequestDrain.DrainAsync", StringComparison.Ordinal);

        Assert.True(locked >= 0 && putBack > locked && drained > putBack, "The drain verb does not put back after taking the lock and before it drains.");
    }

    // A drain counts the requests outstanding or being written before it waits for the lock, and with none ends there:
    // a settled request counts for nothing, and one a drain left being written counts, since only a drain holding the
    // lock puts it back.
    // see: A drain finding no request outstanding or being written ends without waiting for the lock
    [Fact]
    public async Task ADrainFindingNoRequestOutstandingOrBeingWrittenEndsBeforeItWaitsForTheLock()
    {
        using var store = new TemporaryStore().Migrated();

        Assert.Equal(0, await RequestDrain.QueuedAsync(store.DatabaseFile));

        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state, settled_at, run_id, reason) VALUES " +
            "('AAPL', '2026-10-01T10:00:00Z', 'name', 'paid', 'written', '2026-10-01T10:05:00Z', 'research-20261001T100100Z-AAPL', NULL), " +
            "('MO', '2026-10-01T11:00:00Z', 'name', 'paid', 'refused', '2026-10-01T11:05:00Z', NULL, 'the pass left no run at all'), " +
            "('IT', '2026-10-01T12:00:00Z', 'list', 'paid', 'withdrawn', '2026-10-01T12:01:00Z', NULL, NULL);");

        Assert.Equal(0, await RequestDrain.QueuedAsync(store.DatabaseFile));

        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state, settled_at, run_id, reason) VALUES " +
            "('QCOM', '2026-10-03T00:26:14Z', 'night', 'paid', 'writing', NULL, NULL, NULL);");

        Assert.Equal(1, await RequestDrain.QueuedAsync(store.DatabaseFile));

        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state, settled_at, run_id, reason) VALUES " +
            "('KEYS', '2026-10-03T01:00:00Z', 'list', 'paid', 'outstanding', NULL, NULL, NULL);");

        Assert.Equal(2, await RequestDrain.QueuedAsync(store.DatabaseFile));

        // The drain verb reads the queue and ends on none before it waits for the lock, read off its own source.
        var program = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Program.cs"));
        var drainVerb = program[program.IndexOf("static async Task<int> Drain(string[] args)", StringComparison.Ordinal)..];
        var queued = drainVerb.IndexOf("RequestDrain.QueuedAsync", StringComparison.Ordinal);
        var none = drainVerb.IndexOf("if (queued == 0)", StringComparison.Ordinal);
        var locked = drainVerb.IndexOf("DrainLock.AcquireAsync", StringComparison.Ordinal);

        Assert.True(queued >= 0 && none > queued && locked > none, "The drain verb does not read the queue and end on none before it waits for the lock.");
        Assert.Contains("return 0;", drainVerb[none..locked], StringComparison.Ordinal);
    }
}
