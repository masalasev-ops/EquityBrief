using System.Globalization;
using System.Text.Json;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Api.Passes;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cloudflare;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Research;
using EquityBrief.Core.Rules;
using EquityBrief.Core.Shortlist;
using EquityBrief.Core.Spending;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;

// The read surface and the one page it hosts.
//
// Everything served here is stored or drawn. Nothing is computed and nothing is
// fetched: ReadApi selects, MarkRenderer turns what it selected into SVG, and
// SinglePageApp writes the shell. api-isolation asserts from the compiled
// dependency file that no path from here reaches the worker.

var builder = WebApplication.CreateBuilder(args);

// The settings file beside this build, read under every other source as the worker reads
// its own. Started through its launch settings the surface runs in its project directory and
// otherwise wherever it was started, and only the first holds a settings file; the
// environment and the command line still win.
builder.Configuration.Sources.Insert(0, new JsonConfigurationSource
{
    FileProvider = new PhysicalFileProvider(AppContext.BaseDirectory),
    Path = "appsettings.json",
    Optional = true,
});

// The checkout this build sits in, which a relative data root and the phase report are read
// against, so the store and the report are the checkout's wherever the surface was started.
var checkout = Checkout.Of(AppContext.BaseDirectory);

// The worker's own settings in the checkout, beneath everything the surface reads, so the
// queue page states the peak windows the drain waits out from the one file that states them
// rather than from a second copy of them.
if (checkout is not null && Directory.Exists(Path.Combine(checkout, "src", "EquityBrief.Worker")))
{
    builder.Configuration.Sources.Insert(0, new JsonConfigurationSource
    {
        FileProvider = new PhysicalFileProvider(Path.Combine(checkout, "src", "EquityBrief.Worker")),
        Path = "appsettings.json",
        Optional = true,
    });
}

// The comparison command: started with its verb the surface writes the comparison files into the checkout's folder
// for them, from the checkout's store, and exits without listening.
// see: The drafts compared beside a report and the research template's before and after counts are written to files by a command, and drawn on no page
if (args.Length > 0 && args[0] == ComparisonFiles.Verb)
{
    var store = StoreLocation.Within(checkout, builder.Configuration[StoreLocation.DataRootKey]);

    foreach (var line in await ComparisonCommand.WriteAsync(
        new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions()),
        new ComparisonFiles(new MarkRenderer()),
        Path.Combine(checkout ?? Directory.GetCurrentDirectory(), ComparisonFiles.Folder)))
    {
        Console.WriteLine("comparisons: " + line);
    }

    return;
}

// Started with the read-only copy's verb, the surface draws every screen as an export draws a report: no account
// setting, none of the operator's own trades, no live quote and no TipRanks ratings, and no control asking for any.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
var copying = args.Length > 0 && args[0] == PublishedSite.Verb;

// From the operator's correction of 2026-11-24, item 1, started with the picks proof's verb the surface runs on the same
// server inside its own process, reads the proof as text, prints it and exits non-zero on any mismatch; the night's script
// runs it once the night has finished.
// see: The reconciliation holds every live rule's order and trade to what Home, Tonight and Paper trading draw, and fails on any mismatch
var proving = args.Length > 0 && args[0] == PicksProof.Verb;

// From the operator's order of 2026-12-02, Stage C, started with the sweep's verb the surface draws every screen inside its own
// process as the operator's surface draws it, holds each to the sweep's rules, keeps the result under the data root and exits.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
var sweeping = args.Length > 0 && args[0] == SiteSweep.Verb;

// The sweep runs below the operator's own work, and says first what it runs at.
// see: Every long job runs below the operator's own work, at below-normal priority on at most half the machine's cores
if (sweeping && EquityBrief.Core.Configuration.JobLimits.Hold(SiteSweep.Verb) is { } heldAt)
{
    Console.WriteLine(heldAt);
}

// The sweep after the night draws the main pages alone; the job of its own on Sunday, and one by hand, every page of the newest
// night and of each of the twenty nights before it.
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
var sweepReach = SiteSweepResult.ReachOf(args);
var copyServer = copying || proving || sweeping ? new InProcessServer() : null;

if (copyServer is not null)
{
    builder.WebHost.UseServer(copyServer);
}

builder.Services.AddSingleton<IClock>(SystemClock.ForUnitedStatesSessions());
builder.Services.AddSingleton(_ =>
    StoreLocation.Within(checkout, builder.Configuration[StoreLocation.DataRootKey]));
builder.Services.AddSingleton(new OldResultsDrawn(false));
builder.Services.AddSingleton(services => new ReadApi(
    services.GetRequiredService<StoreLocation>().DatabaseFile,
    services.GetRequiredService<IClock>())
{
    LeavesOldResultsOut = !services.GetRequiredService<OldResultsDrawn>().Here,
    // The industry an operator sets for a stock in place of the provider's, by its ticker, from the machine's settings.
    // see: A stock's industry group is checked against the company's own segments and revenue lines and not its description
    IndustryOverrides = builder.Configuration.GetSection(ReadApi.IndustryOverridesKey).GetChildren()
        .Where(entry => entry.Value is { Length: > 0 })
        .ToDictionary(entry => entry.Key.ToUpperInvariant(), entry => entry.Value!, StringComparer.Ordinal),
    // The model profiles the worker's settings name, paid and local, and the profile each research section is written
    // under, which each job of a page is labelled by.
    // see: Every report names the profile each of its jobs ran under and whether it is paid or local, read off the job's own row
    ModelProfiles =
    [
        .. builder.Configuration.GetSection(ReadApi.PaidProfilesKey).GetChildren()
            .Where(profile => profile["Model"] is { Length: > 0 })
            .Select(profile => new JobProfile(profile.Key, profile["Model"]!, false)),
        .. builder.Configuration.GetSection(ReadApi.LocalProfilesKey).GetChildren()
            .Where(profile => profile["Model"] is { Length: > 0 })
            .Select(profile => new JobProfile(profile.Key, profile["Model"]!, true)),
    ],
    SectionProfiles = builder.Configuration.GetSection(ReadApi.SectionProfilesKey).GetChildren()
        .Where(entry => entry.Value is { Length: > 0 })
        .ToDictionary(entry => entry.Key, entry => entry.Value!, StringComparer.Ordinal),
});
builder.Services.AddSingleton(new MarkRenderer { Copying = copying });

// The two spend caps, read once at startup so a cap that is not an amount of money
// refuses the surface rather than a page, and handed to the screens that state them.
builder.Services.AddSingleton(_ => SpendCaps.From(
    builder.Configuration[SpendCaps.DayKey],
    builder.Configuration[SpendCaps.MonthKey]));
builder.Services.AddSingleton<SinglePageApp>();
builder.Services.AddSingleton(new SentPage(PageWords.Sent));
builder.Services.AddSingleton<ReportExporter>();
builder.Services.AddSingleton<RouteTimes>();

// From 21.13 Yahoo's quotes of the market strip's symbols, asked while the regular session is open and kept five minutes.
// see: The market strip draws each market's close and its change on the day from the night's store, and Yahoo's delayed quote in the session
builder.Services.AddSingleton<EquityBrief.Core.Providers.IStripQuoteFeed>(_ => EquityBrief.Core.Providers.YahooSparkFeed.Live());
builder.Services.AddSingleton<StripQuotes>();

// What a press starts once its request is written: the worker's drain, from a copy of the
// worker's build beside the surface's own. A surface running from any build but its own,
// as the suite hosts it, finds no worker beside it and starts nothing.
// The drain and the rest of a night start from the newest night's own build where the night's script left
// one under the data root, so they run the build the night made and never a newer one.
// see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
builder.Services.AddSingleton<IDrainLauncher>(services =>
{
    var dataRoot = services.GetRequiredService<StoreLocation>().DataRoot;

    // A sweep presses every press, and none of them starts anything.
    // see: The sweep makes every press of a stock no list holds, and one past 3 seconds is a finding as a slow page is
    if (sweeping)
    {
        return new NothingStarted();
    }

    return new WorkerDrainLauncher(
        checkout,
        WorkerDrainLauncher.WorkerBuildBeside(checkout, AppContext.BaseDirectory),
        dataRoot,
        services.GetRequiredService<IClock>(),
        nightBuild: () => EquityBrief.Core.Configuration.NightBuild.NewestWorkerBuild(dataRoot));
});

var app = builder.Build();

// Every request's route and its server time, from 19.11, kept in memory for the Run page and written to no store, timed
// around everything after it so a page's time is the whole of what the server did for it.
// see: Each request's route and server time is kept in memory for the read surface's life and drawn on the Run page, and no store holds it
app.Use(async (context, next) =>
{
    var watch = System.Diagnostics.Stopwatch.StartNew();

    await next();

    context.RequestServices.GetRequiredService<RouteTimes>().Record(RouteTimes.Of(context), watch.Elapsed.TotalMilliseconds);
});

// Every request holds from its start to its end the strategies the operator stopped, the settings each strategy runs now and
// which past results are old, so nothing it reads, lists or counts is of a stopped strategy, of a replaced setting or of a
// test made another way, the pages warmed at the start among them.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
app.Use(async (context, next) =>
{
    using var leftOut = context.RequestServices.GetRequiredService<ReadApi>().LeavingOut();

    await next();
});

// Every answer is drawn from the store as it stands, so the browser keeps none: a screen drawn again
// after a press, or after a night, reads the store again rather than an earlier answer.
// Each answer also names the build the surface runs, which a tab drawn from another build says it is behind.
// see: A tab drawn from an older build than the surface runs says a newer version is running, with its reload on a press
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers[SinglePageApp.BuildHeader] = SinglePageApp.Build;

    await next();
});

// From the second 23.10 correction of 2026-11-13 a request that writes, any but a read, is refused where it names no
// person's browser: a script, a headless browser or nothing at all, so no read-back, sweep or test run against the read
// surface writes; a person's press on a page carries its browser's own name.
// see: A write reaches the store only from a person's press on a page, and the read surface refuses one from a script or a headless browser
app.Use(async (context, next) =>
{
    if (!WriteGuard.Reads(context.Request.Method) && !WriteGuard.FromAPersonsBrowser(context.Request.Headers.UserAgent.ToString()))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(WriteGuard.Refusal);

        return;
    }

    await next();
});

// A store behind this checkout is named on every screen rather than failing on the first column
// it lacks, and the run page still draws its run log, which is where a refused night is.
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;

    if (path.StartsWith("/screens/", StringComparison.Ordinal) || path.StartsWith(ReportExporter.Route, StringComparison.Ordinal))
    {
        var read = context.RequestServices.GetRequiredService<ReadApi>();

        if (await read.SchemaBehindAsync() is { } behind)
        {
            var body = context.RequestServices.GetRequiredService<SinglePageApp>().StoreBehind(behind.Store, behind.Checkout);
            var asked = path.StartsWith("/screens/run/", StringComparison.Ordinal)
                && DateOnly.TryParseExact(path["/screens/run/".Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var named)
                    ? named
                    : (DateOnly?)null;

            if (path.StartsWith("/screens/run", StringComparison.Ordinal) && (asked ?? await read.RunNightAsync()) is { } night)
            {
                var marks = context.RequestServices.GetRequiredService<MarkRenderer>();
                var stages = RunScreen.Stages(await read.RunLogAsync(night));

                body += marks.OperationalHeader(night, stages) + marks.FailedStages(RunScreen.Failed(stages));
            }

            await Results.Content(body, "text/html; charset=utf-8").ExecuteAsync(context);

            return;
        }

        // see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
        using var tests = EquityBrief.Core.Judge.PickerNames.Use(await read.PickerTestsAsync());

        await next();

        return;
    }

    await next();
});

// From the operator's answer of 2026-12-02: the operator's surface, started with `EquityBrief:Pages:WarmOnStart` true, answers
// a screen with its kept drawing while nothing has been written since it was drawn, and with its newest drawing where a new one
// passes the wait, saying when it was drawn; never the read-only copy's, the picks proof's or a press's. The sweep runs so too,
// since it times what the operator waits for.
// see: A screen answers with its newest drawing and says when it was drawn, and the main screens are drawn again after each night and fill check
var answering = sweeping || (!copying && !proving && string.Equals(builder.Configuration["EquityBrief:Pages:WarmOnStart"], "true", StringComparison.OrdinalIgnoreCase));
var pages = new PageCache(
    app.Services.GetRequiredService<IClock>(),
    app.Services.GetRequiredService<IClock>().SessionZone,
    () => MainScreens.Standing(app.Services.GetRequiredService<StoreLocation>().DataRoot, PhaseReportFile(builder, checkout), app.Services.GetRequiredService<IClock>(), QueuePrices(builder.Configuration)),
    // Set by the suite alone, which holds the surface to no wait at all, as a busy disk does.
    double.TryParse(builder.Configuration["EquityBrief:Pages:WaitSeconds"], NumberStyles.Float, CultureInfo.InvariantCulture, out var waits) ? TimeSpan.FromSeconds(waits) : null,
    // The sweep holds a run of its own and times every page, so it names none.
    sweeping ? null : () => EquityBrief.Core.Configuration.RunningWork.TheRedrawWaitsFor(app.Services.GetRequiredService<StoreLocation>().DataRoot),
    // The newest night each drawing names, and no drawing of an earlier one answers.
    // see: A page is never answered from a drawing of an earlier night than the newest, and the sweep fails one that is
    () => app.Services.GetRequiredService<ReadApi>().RunNightAsync());
var sent = app.Services.GetRequiredService<SentPage>();

async Task<PageCache.Drawing> DrawAsync(RouteEndpoint endpoint, string path, QueryString query, RouteValueDictionary values)
{
    // see: A screen's drawing asks each read once, and keeps nothing once it is drawn
    using var once = ReadApi.OneDrawing();
    using var scope = app.Services.CreateScope();
    using var leftOut = scope.ServiceProvider.GetRequiredService<ReadApi>().LeavingOut();
    using var tests = EquityBrief.Core.Judge.PickerNames.Use(await scope.ServiceProvider.GetRequiredService<ReadApi>().PickerTestsAsync());
    using var body = new MemoryStream();
    var drawn = new DefaultHttpContext { RequestServices = scope.ServiceProvider };

    drawn.Request.Method = HttpMethods.Get;
    drawn.Request.Path = path;
    drawn.Request.QueryString = query;
    drawn.Response.Body = body;

    foreach (var (name, value) in values)
    {
        drawn.Request.RouteValues[name] = value;
    }

    drawn.SetEndpoint(endpoint);
    await endpoint.RequestDelegate!(drawn);

    var page = body.ToArray();

    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    if (drawn.Response.StatusCode == StatusCodes.Status200OK && await OwnFigures.OfAsync(scope.ServiceProvider.GetRequiredService<ReadApi>(), path) is { } doubted)
    {
        page = doubted.Marked(path, query.Value, page);
    }

    return new PageCache.Drawing(drawn.Response.StatusCode, drawn.Response.ContentType, sent.Of(page, drawn.Response.ContentType), pages.Now);
}

// An answer held until it is drawn, so the line on its own figures stands at its top and its words are every page's as it leaves.
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
async Task HeldAsync(HttpContext context, Func<Task> next, OwnFigures? doubted)
{
    var answers = context.Response.Body;
    using var held = new MemoryStream();

    context.Response.Body = held;

    try
    {
        await next();
    }
    finally
    {
        context.Response.Body = answers;
    }

    var page = held.ToArray();

    if (page.Length == 0)
    {
        return;
    }

    if (doubted is not null && context.Response.StatusCode == StatusCodes.Status200OK)
    {
        page = doubted.Marked(context.Request.Path.Value ?? string.Empty, context.Request.QueryString.Value, page);
    }

    page = sent.Whole(page, context.Response.ContentType);
    context.Response.ContentLength = page.Length;
    await answers.WriteAsync(page);
}

app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;

    // A press that wrote drops every drawing, once it has written and before its answer leaves. The quote, the analysts and the
    // ratings a page asks for by itself are no press, and their answers are drawn by their own routes.
    if (answering && !WriteGuard.Reads(context.Request.Method))
    {
        if (!path.StartsWith(SinglePageApp.QuoteRoute, StringComparison.Ordinal) && !path.StartsWith(SinglePageApp.AnalystsRoute, StringComparison.Ordinal) && !path.StartsWith(SinglePageApp.RatingsRoute, StringComparison.Ordinal))
        {
            context.Response.OnStarting(() =>
            {
                pages.Pressed();

                return Task.CompletedTask;
            });
        }

        await HeldAsync(context, next, null);

        return;
    }

    if (!answering || !HttpMethods.IsGet(context.Request.Method) || !path.StartsWith("/screens/", StringComparison.Ordinal) || context.GetEndpoint() is not RouteEndpoint endpoint)
    {
        // A screen drawn as it is asked for asks each read once too; a press draws in none.
        using var once = ReadApi.DrawsOnce(context.Request.Method, path) ? ReadApi.OneDrawing() : null;

        // The picks proof reads its figures off the pages as they are composed.
        if (proving)
        {
            await next();

            return;
        }

        await HeldAsync(context, next, copying || !HttpMethods.IsGet(context.Request.Method) ? null : await OwnFigures.OfAsync(context.RequestServices.GetRequiredService<ReadApi>(), path));

        return;
    }

    var values = new RouteValueDictionary(context.Request.RouteValues);
    var key = MainScreens.KeyOf(path, context.Request.QueryString.Value);
    var asked = OpenedParts.Without(context.Request.QueryString.Value);

    // A part a reader opened, cut out of the drawing its page was sent from.
    // see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
    if (context.Request.Query[OpenedParts.Key].FirstOrDefault() is { Length: > 0 } part)
    {
        var whole = pages.Newest(key) ?? (await pages.AnswerAsync(key, () => DrawAsync(endpoint, path, new QueryString(asked), values))).Answer;
        var inside = whole.Status == StatusCodes.Status200OK ? OpenedParts.Of(System.Text.Encoding.UTF8.GetString(whole.Body), part, path, asked) : null;

        context.Response.StatusCode = inside is null ? StatusCodes.Status404NotFound : StatusCodes.Status200OK;
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(inside ?? string.Empty);

        return;
    }

    var answered = await pages.AnswerAsync(key, () => DrawAsync(endpoint, path, context.Request.QueryString, values));
    var answer = answered.Answer;

    context.Response.StatusCode = answer.Status;
    context.Response.ContentType = answer.ContentType;

    // The search's list of stocks and the light's count are no pages and carry no line.
    if (answer.Status == StatusCodes.Status200OK && answer.ContentType?.StartsWith("text/html", StringComparison.Ordinal) == true)
    {
        await context.Response.WriteAsync(pages.DrawnLine(answered));
        await context.Response.WriteAsync(OpenedParts.AsItOpens(System.Text.Encoding.UTF8.GetString(answer.Body), path, asked));

        return;
    }

    await context.Response.Body.WriteAsync(answer.Body);
});

// Every main screen drawn one after another where anything it was drawn from has been written since, with how long each took.
// The rows read for one night's screens are let go once its last, the Run page, is drawn, and those read for the screens the
// menu opens are kept, since every plan of the newest night reads them. Where only some are named, those alone are drawn. Drawn
// again, each is drawn anew and timed, its drawing kept as it stood, which is the sweep's second timing of a main screen.
async Task<(IReadOnlyList<(string Address, TimeSpan Took)> Took, bool Finished)> RedrawMainScreensAsync(Func<bool> running, IReadOnlyList<string>? only = null, bool drawnAgain = false)
{
    // The operator's surface says it draws them under a file of its own, which a sweep waits on before it times a page; the
    // sweep's own drawing is the one it times.
    // see: The sweep times no page until every redraw of the operator's surface has ended, and states when that redraw ended
    using var redrawing = sweeping ? null : EquityBrief.Core.Configuration.RunningWork.Redrawing(app.Services.GetRequiredService<StoreLocation>().DataRoot);
    var took = new List<(string Address, TimeSpan Took)>();
    var read = app.Services.GetRequiredService<ReadApi>();
    var endpoints = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
    IReadOnlySet<string>? newest = null;
    IReadOnlyList<DateOnly> nights = only is null ? await read.NightsAsync() : [];
    var stocks = new Dictionary<string, string>(StringComparer.Ordinal);

    foreach (var index in Universes.Offered)
    {
        if (nights.Count > 0 && (await read.UniverseAsync(index.Code, nights.Max())).FirstOrDefault() is { } member)
        {
            stocks[index.Code] = member.Ticker;
        }
    }

    var finished = await MainScreens.EachAsync(only ?? MainScreens.Addresses(nights, stocks), running, async address =>
    {
        if (address.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal))
        {
            newest ??= read.KeptNow();
            read.LetGo(newest);
        }

        if (SinglePageApp.ServerRouteOf(address) is not { } route)
        {
            return;
        }

        var cut = route.IndexOf('?', StringComparison.Ordinal);
        var (path, query) = cut < 0 ? (route, string.Empty) : (route[..cut], route[cut..]);

        if (MainScreens.EndpointOf(endpoints, path) is not { } drawn)
        {
            return;
        }

        var timer = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            Task<PageCache.Drawing> Draw() => DrawAsync(drawn.Endpoint, path, new QueryString(query.Length == 0 ? null : query), drawn.Values);

            // see: A main screen is held to 3 seconds as drawn again with nothing else running, and a page first drawn past 10 seconds is kept for later
            if (drawnAgain)
            {
                await Draw();
            }
            else
            {
                await pages.RedrawAsync(MainScreens.KeyOf(path, query), Draw);
            }
        }
        catch (Exception)
        {
            // A screen that cannot be drawn now is drawn when it is next opened, and fails there as it always has.
        }

        took.Add((address, timer.Elapsed));
    });

    if (newest is not null)
    {
        read.LetGo(newest);
    }

    return (took, finished);
}

// The proof and the sweep named while they read the store, as each worker run names itself, so the operator's surface draws no
// screen beneath them.
// see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs
using var readingTheStore = proving || sweeping ? EquityBrief.Core.Configuration.RunningWork.Begin(app.Services.GetRequiredService<StoreLocation>().DataRoot, args[0], waited: true) : null;

// The main screens drawn as the operator's surface starts, and again once a night's order changes, a fill check or a press has
// written and the store has been left alone for two minutes, never while a run is going. Where the work after the night waits on
// it, its order changes written, the night's Home, Plans and Run are drawn at once and the surface says so under its own file,
// which it holds for as long as it serves.
// see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
if (answering && !sweeping)
{
    app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        var clock = app.Services.GetRequiredService<IClock>();
        var location = app.Services.GetRequiredService<StoreLocation>();
        using var serving = EquityBrief.Core.Configuration.RunningWork.Serving(location.DataRoot);
        var firstDrawn = DateTimeOffset.MinValue;
        bool Running() => EquityBrief.Core.Configuration.RunningWork.DelaysTheRedraw(location.DataRoot);

        async Task DrawFirstAsync()
        {
            var written = EquityBrief.Core.Configuration.RunningWork.LastWritten(location.DatabaseFile);

            await RedrawMainScreensAsync(Running, only: MainScreens.FirstPages);
            firstDrawn = written;
            serving?.Drew(written);
        }

        await MainScreens.KeepDrawnAsync(
            Running,
            () => clock.UtcNow - File.GetLastWriteTimeUtc(location.DatabaseFile),
            async () => (await app.Services.GetRequiredService<ReadApi>().NewestWorkAsync(), pages.Presses),
            async () => (await RedrawMainScreensAsync(Running)).Finished,
            stopping => Task.Delay(MainScreens.Asked, stopping),
            app.Lifetime.ApplicationStopping,
            () => EquityBrief.Core.Configuration.RunningWork.WaitsOnTheSurface(location.DataRoot) && firstDrawn < EquityBrief.Core.Configuration.RunningWork.LastWritten(location.DatabaseFile),
            DrawFirstAsync);
    }));
}

app.MapGet("/", (SinglePageApp page) =>
    Results.Content(page.Shell("EquityBrief", Lane(builder.Configuration)), "text/html; charset=utf-8"));

// The mark, drawn on the server and handed over as SVG. The date range defaults
// to the whole stored series, which is a year by the retention limit.
app.MapGet("/marks/level-chart/{ticker}", async (
    string ticker,
    ReadApi read,
    MarkRenderer marks,
    DateOnly? from,
    DateOnly? to) =>
{
    var bars = await read.BarsAsync(
        ticker,
        from ?? DateOnly.MinValue,
        to ?? DateOnly.MaxValue);

    var drawn = bars
        .Select(bar => new ChartBar(bar.SessionDate, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume))
        .ToArray();

    // The averages the chart draws, aligned to the bars session by session
    // rather than by position. The two queries are ordered the same way and
    // over the same window, so the sequences agree today; aligning on the date
    // is what keeps them agreeing when one of them does not, and a line drawn
    // one slot out would look entirely plausible.
    var indicators = await read.IndicatorsAsync(
        ticker,
        from ?? DateOnly.MinValue,
        to ?? DateOnly.MaxValue);

    var bySession = indicators
        .GroupBy(row => row.Name)
        .ToDictionary(
            group => group.Key,
            group => group.ToDictionary(row => row.SessionDate, row => row.Value));

    var averages = new[] { "sma20", "sma50", "sma200" }
        .Where(bySession.ContainsKey)
        .Select(name => new ChartAverage(
            name,
            drawn.Select(bar => bySession[name].GetValueOrDefault(bar.SessionDate)).ToArray()))
        .ToArray();

    return Results.Content(marks.LevelChart(ticker, drawn, averages), "image/svg+xml; charset=utf-8");
});

// The name screen's chart region, read here and composed by the app.
//
// The composition is in EquityBrief.Web rather than in this route so the suite
// asserts the shipped path rather than a copy of it. A route that assembled the
// region itself would be a second composer, and the one thing a test could then
// prove is that the test agrees with itself.
app.MapGet("/screens/name/{ticker}", async (string ticker, ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock, StoreLocation store) =>
{
    var name = await NameAsync(read, marks, page, caps, clock, ticker, builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC", export: copying, cardContext: await CardContextAsync(read, copying, StatusSettings(), await read.IndexOfAsync(ticker, clock.SessionDateAt(clock.UtcNow))), live: !copying, statusSettings: StatusSettings());

    var on = name.AsOf ?? clock.SessionDateAt(clock.UtcNow);

    // The link to the file, outside the region, so the file does not carry it.
    return Results.Content(await OwnIndexAsync(read, ticker, on) + ReportExporter.Link(ticker) + name.Region, "text/html; charset=utf-8");
});

// What a stock's page tells the bar's index menu: the stock's own index on the page's night, none where no index holds it, and
// Home the page an index chosen there opens; and, on a night before a strategy of that index began its running settings, the one
// sentence saying so.
// see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
static async Task<string> OwnIndexAsync(ReadApi read, string ticker, DateOnly on)
{
    var own = Universes.ByCode(await read.IndexOfAsync(ticker, on));

    return Cards.Universe(own, await read.MembersByIndexAsync(on), SinglePageApp.HomeRoute) + (own is null ? string.Empty : MarkRenderer.NewSettingsLine(own.Code, on));
}

// One name as the store held it on an earlier night, section 15.9's second route.
//
// Every read the page makes is bounded by that night, so what it draws is what the night
// computed rather than tonight's figures under an older date, and the evening it draws is the
// newest the listings hold on or before the date asked for, so a Saturday or a night that
// never ran answers with the evening before it. No control is offered and the file is not
// linked: a pass writes about the company now and the file is tonight's report. A date that
// cannot be read is tonight's page with a line saying what was asked for, as an unknown route
// is tonight's list with one.
// see: A name's page for an earlier night draws what the store held that night and nothing it learned after
app.MapGet("/screens/name/{ticker}/{date}", async (string ticker, string date, ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock, StoreLocation store) =>
{
    var index = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";

    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var asked))
    {
        var tonight = await NameAsync(read, marks, page, caps, clock, ticker, index, export: copying, cardContext: await CardContextAsync(read, copying, StatusSettings(), await read.IndexOfAsync(ticker, clock.SessionDateAt(clock.UtcNow))), live: !copying, statusSettings: StatusSettings());

        return Results.Content(
            SinglePageApp.NotANight(date) + await OwnIndexAsync(read, ticker, tonight.AsOf ?? clock.SessionDateAt(clock.UtcNow)) + ReportExporter.Link(ticker) + tonight.Region,
            "text/html; charset=utf-8");
    }

    var on = await read.NewestNightAsync(asked) ?? asked;
    var name = await NameAsync(read, marks, page, caps, clock, ticker, index, export: false, on: on);

    return Results.Content(await OwnIndexAsync(read, ticker, on) + name.Region, "text/html; charset=utf-8");
});

// A stock's chart page, section 15.22, which every link that opens a stock opens first: the name page's masthead, the
// chart at the interval the link names and the grid of stored figures, each read as tonight's page reads it so the two
// pages draw one figure alike. Only the interval shown is read, so the daily chart reads no pulled bar.
// see: Every link that opens a stock opens its chart page first, and the chart page links to its report with the controls that write it again
app.MapGet("/screens/chart/{ticker}", async (string ticker, string? interval, string? universe, string? plan, string? from, string? tab, ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock, StoreLocation store) =>
{
    var shown = EquityBrief.Core.Chart.ChartSeries.Read(interval);
    var today = clock.SessionDateAt(clock.UtcNow);
    var session = RegularSession.On(today, clock.SessionZone);
    var bars = await read.BarsAsync(ticker, DateOnly.MinValue, DateOnly.MaxValue);
    var night = await read.NewestNightAsync();
    var through = night ?? (bars.Count > 0 ? bars[^1].SessionDate : today);
    var indexCode = await read.IndexOfAsync(ticker, night ?? today);
    var member = indexCode is null ? null : (await read.UniverseAsync(indexCode, night)).FirstOrDefault(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal));
    var quote = !copying && session is { } open ? await read.NewestQuoteAsync(ticker, open.Open, open.Close) : null;
    var quoteSession = session is { } window ? new QuoteSession(window.Open, window.Close, RegularSession.IsOpen(clock.UtcNow, clock.SessionZone)) : null;
    var live = SinglePageApp.QuoteDrawn(quote, quoteSession, null, bars.Count > 0 ? bars[^1].SessionDate : null);
    var reportInputs = await read.ReportInputsAsync(ticker, null, through);
    var fundamentals = await read.FundamentalsAsync(ticker);
    var reactions = await read.ReactionsAsync(ticker);
    var priceDrawn = live?.Price ?? (bars.Count > 0 ? bars[^1].Close : null);
    var indicators = await read.IndicatorsAsync(ticker, DateOnly.MinValue, DateOnly.MaxValue);
    IReadOnlyList<DecisionCardRow> cards = night is { } listed ? await CardsOfTheName(read, ticker, listed) : [];
    var report = NameScreen.Report(
        ticker,
        reportInputs,
        fundamentals,
        await read.FundamentalReadingAsync(ticker),
        priceDrawn,
        await read.ForwardRateAsync(ticker, null),
        bars,
        night ?? (bars.Count > 0 ? bars[^1].SessionDate : DateOnly.MinValue));

    var view = ChartScreen.View(new ChartInputs(
        ticker,
        shown,
        bars,
        indicators,
        await read.ChartAveragesAsync(ticker),
        shown != EquityBrief.Core.Chart.ChartInterval.Daily && bars.Count > 0 ? await read.PulledSeriesAsync(ticker, bars[0].SessionDate) : null,
        await read.LevelsAsync(ticker),
        cards,
        NameScreen.Events(bars, reactions, reportInputs.Dividends, await read.RawClosesAsync(ticker)),
        member,
        Universes.ByCode(indexCode ?? string.Empty)?.Name,
        fundamentals,
        await read.FiledFactsAsync(ticker, through.AddDays(-EquityBrief.Core.Report.FiguresChecked.DaysRead)),
        report,
        await read.YearExtremesAsync(ticker),
        await read.LongViewAsync(ticker),
        NameScreen.PickedPeers(ticker, await read.PeerReadingsAsync()),
        // see: A name's next dated event is the first after the night, and the earnings soon reason alone counts the night's own
        // see: Earnings soon, the sessions to earnings and a page's next report read the calendar's earnings alone
        await read.NextReportAsync(ticker, bars.Count > 0 && (night is null || bars[^1].SessionDate >= night) ? bars[^1].SessionDate : night ?? DateOnly.MinValue),
        member?.Researched,
        await read.ProviderSharesAsync(ticker),
        reactions,
        priceDrawn,
        await read.ChartNotesAsync(ticker),
        (await read.MemberReadingAsync(ticker, night))?.CompanyValue,
        await read.SharesFiledOnAsync(ticker, night)));

    // From 20.13 the analysts as Yahoo and TipRanks last answered for the stock, the month's TipRanks calls, and whether
    // the page asks Yahoo again, which it does where no answer of this New York day is stored.
    // see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
    if (view.Graphs is { } graphs)
    {
        var now = clock.UtcNow;
        var yahoo = await read.NewestAnalystsAsync(ticker);

        view = view with
        {
            Graphs = graphs with
            {
                NewestReport = await read.NewestReportAsync(ticker, night ?? (bars.Count > 0 ? bars[^1].SessionDate : DateOnly.MinValue)),
                Yahoo = yahoo,
                AsksYahoo = !copying && indexCode is not null && (yahoo is null || yahoo.AskedAt < EquityBrief.Core.Analysts.AnalystLimits.DayOf(now, clock.SessionZone).From),
                TipRanks = copying ? null : await read.NewestRatingsAsync(ticker),
                Calls = await read.TipRanksCallsAsync(),
                Now = now,
            },
        };
    }

    // A written report's standing with the controls that write it again, read as the name page reads them, the day its
    // industry section was written read off its theme as the name page reads it.
    if (view.ReportWritten is { } written)
    {
        view = view with { Standing = NameScreen.Standing(await read.StalenessAsync(ticker), NameScreen.Pass(await read.NewestPassAsync(ticker)), await SpendNow(read, caps, clock), await read.PaidCallSpendsAsync(), today, written, (await read.ThemeCycleAsync(ticker))?.AsOf, await PassCostsAsync(read)) };
    }

    // From 22.4 the brief read atop the page, on a night the store holds, and from 22.8 the fundamentals card beneath it,
    // its scorecard the newest the nights stored on or before it.
    // see: The chart page opens on a brief read written by code from stored figures, and no rule reads it
    // see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it
    if (night is { } briefed)
    {
        var score = await read.FundamentalScoreAsync(ticker, briefed);

        view = view with
        {
            Brief = await BriefAsync(read, store, ticker, indexCode, briefed, member, indicators, report, reactions, cards, score, sized: !copying, copying: copying),
            Fundamentals = FundamentalsScreen.Of(
                score,
                Universes.ByCode(indexCode ?? string.Empty)?.Name,
                indexCode is { } code ? await read.OwnLedgerReadingsAsync(code, briefed, ticker) : null,
                report.Analysts,
                report.Insiders,
                report.Stated),
            Grid = ChartScreen.WithFiledMultiple(view.Grid, score),
        };
    }

    // From 24.58 the stock's plans and trades in every account, off the one read of every order's state, with its rules' past orders
    // beside a waiting one; and only where none is live the closest the stock came. Every index's accounts are read, so a plan
    // or trade an account on an index the stock has left holds is drawn, and a stock in no index still draws its plans. The
    // read-only copy draws none of it.
    // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    var plansBooks = new List<(string Code, UniverseChoice Index, EquityBrief.Core.Paper.OrderStatusBook Book)>();

    if (!copying && night is { } booksOn)
    {
        foreach (var code in EquityBrief.Core.Paper.AccountOrderWork.Indices)
        {
            if (Universes.ByCode(code) is { } held
                && StockPlans.WithATab(await read.StatusesWithTheSharedAsync(held, booksOn, StatusSettings())) is var heldBook
                && (code == indexCode || heldBook.WithTheShared().States.Any(state => state.Ticker == ticker)))
            {
                plansBooks.Add((code, held, heldBook));
            }
        }
    }

    if (night is { } plansOn && (plansBooks.FirstOrDefault(one => one.Code == indexCode) is { Book: not null } home ? home : plansBooks.FirstOrDefault()) is { Book: not null } main)
    {
        var (plansCode, plansIndex) = (main.Code, main.Index);
        var statuses = new EquityBrief.Core.Paper.OrderStatusBook(plansOn, plansBooks.All(one => one.Book.Recorded), [.. plansBooks.SelectMany(one => one.Book.States.Where(state => state.Ticker == ticker))])
        {
            Shared = [.. plansBooks.SelectMany(one => one.Book.Shared.Where(state => state.Ticker == ticker))],
        };
        decimal? closedAt = bars.Count > 0 ? bars[^1].Close : null;
        var waiting = new List<WaitingOrderView>();
        var metAgain = new List<MetAgainNight>();
        var named = new List<Func<string, string?>>();
        var plannedOf = new List<EquityBrief.Core.Paper.PlannedTradeRow>();
        IReadOnlyList<JudgePickRow> picksOf = plansBooks.Any(one => one.Book.States.Any(state => state.Ticker == ticker && state.Family is null)) ? await read.JudgePicksAsync() : [];

        foreach (var (code, heldIndex, book) in plansBooks)
        {
            var fillOdds = await read.FillOddsAsync(code);
            var planned = await read.PlannedTradesAsync(code, plansOn);

            plannedOf.AddRange(planned.Where(row => row.Ticker == ticker));
            waiting.AddRange(PlanScreen.StillWaiting(planned, plansOn, book)
                .Where(order => order.Ticker == ticker)
                .Select(order => PlanScreen.WithOdds(order with { LastClose = closedAt }, plansOn, fillOdds)));
            metAgain.AddRange(await read.MetAgainNightsAsync(code, ticker, plansOn));

            var accountNames = book.States.Any(state => state.Ticker == ticker && state.Family is null)
                ? JudgeScreen.VersionNumbers(code, heldIndex.Name, await read.JudgeRunsAsync(), picksOf, await read.PickerVersionsAsync())
                : PickerAccountNames.None;

            named.Add(who => StockPlans.AccountName(who, heldIndex.Name, accountNames));
        }

        // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
        // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
        var closedOf = new Dictionary<string, IReadOnlyList<(string Family, EquityBrief.Core.Paper.StatementTrade Trade)>>(StringComparer.Ordinal);
        var openOf = new Dictionary<string, IReadOnlyList<(string Family, EquityBrief.Core.Paper.StatementTrade Trade)>>(StringComparer.Ordinal);
        var pickersOf = new Dictionary<string, Func<EquityBrief.Core.Paper.OrderStatus, EquityBrief.Core.Paper.StatementTrade?>>(StringComparer.Ordinal);
        var resultSettings = StatusSettings();

        bool Traded(string code, bool rule) =>
            statuses.States.Any(state => state.Index == code && state.Ticker == ticker && state.Kind is EquityBrief.Core.Paper.OrderStatus.Sold or EquityBrief.Core.Paper.OrderStatus.Bought && (state.Family is not null) == rule);

        foreach (var (code, heldIndex, _) in plansBooks.Where(one => Traded(one.Code, true)))
        {
            var accounts = await PaperAccountsAsync(read, heldIndex, plansOn, resultSettings);

            closedOf[code] = PaperScreen.ClosedStatementTrades(accounts, resultSettings);
            openOf[code] = PaperScreen.OpenStatementTrades(accounts, resultSettings);
        }

        foreach (var (code, heldIndex, _) in plansBooks.Where(one => !copying && Traded(one.Code, false)))
        {
            pickersOf[code] = SinglePageApp.PickerStatedTrades(await JudgeViewAsync(read, store, heldIndex, withRules: false));
        }

        var sharedOf = new Dictionary<string, EquityBrief.Core.Paper.SharedPaper>(StringComparer.Ordinal);

        foreach (var (code, heldIndex, _) in plansBooks.Where(one => statuses.Shared.Any(state => state.Index == one.Code)))
        {
            if (await read.SharedAsync(heldIndex, plansOn, resultSettings) is { } own)
            {
                sharedOf[code] = own;
            }
        }

        EquityBrief.Core.Paper.StatementTrade? StatedOf(EquityBrief.Core.Paper.OrderStatus state) =>
            EquityBrief.Core.Paper.SharedPaper.Holds(state.Who) ? sharedOf.GetValueOrDefault(state.Index)?.StatedOf(state)
            : state.Family is null ? pickersOf.TryGetValue(state.Index, out var picker) ? picker(state) : null
            : (state.Kind == EquityBrief.Core.Paper.OrderStatus.Sold ? closedOf : openOf).TryGetValue(state.Index, out var held) ? PaperScreen.HeldTrade(held, state) : null;

        // What a strategy or the running picker has live, which its coming dates, its own provisional plan and how close it came turn on.
        // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
        var isLive = StockPlans.OfItsOwn(statuses).States.Any(state => state.Kind is EquityBrief.Core.Paper.OrderStatus.Waiting or EquityBrief.Core.Paper.OrderStatus.Bought or EquityBrief.Core.Paper.OrderStatus.NotRecorded);
        var stock = StockPlans.Of(
            ticker,
            statuses,
            closedAt,
            metAgain,
            isLive ? null : await read.NearestSetupAsync(plansCode, ticker, plansOn),
            plan,
            state => waiting.FirstOrDefault(order => order.Family == state.Family && order.Listed == state.Listed)?.Odds is { } line ? MarkRenderer.OddsAfterTheDistance(line, true) : null,
            plansIndex.Word,
            who => named.Select(name => name(who)).FirstOrDefault(one => one is not null),
            state => Universes.ByCode(state.Index)?.Word ?? plansIndex.Word,
            state => StockPlans.LimitOf(state, plannedOf, picksOf),
            StatedOf);

        view = view with
        {
            Stock = stock,
            Coming = isLive
                ? await ComingAsync(read, plansOn, [.. plansBooks.Select(one => (one.Index, StockPlans.OfItsOwn(one.Book)))], ticker, state => StockPlans.LimitOf(state, plannedOf, picksOf), state => StockPlans.AccountNamed(state, who => named.Select(name => name(who)).FirstOrDefault(one => one is not null))) with { Stated = StatedOf }
                : null,
            From = from,
            Plans = !stock.Accounts.Any(account => account.Live.Count > 0)
                ? view.Plans
                : [.. stock.Accounts.SelectMany(account => account.Live).Where(one => one.Buy is not null).Select(one => new ChartPlan(one.Rule, one.Buy!.Value, one.Stop, one.TakeProfit) { Key = one.Key, Shown = one.Key == stock.Chosen, BuyWords = $"{one.Rule}: {one.BuyLabel.ToLowerInvariant()} {one.BuyWords}" })],
        };
    }

    var mast = new NameMast(member?.Name, member?.Sector, member?.Industry, NameScreen.DayChange(ticker, bars), Universes.ByCode(indexCode ?? string.Empty)?.Name);
    var drawn = bars.Select(bar => new ChartBar(bar.SessionDate, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume)).ToArray();

    // The stock's one page: the report's sections composed by the name page's own code, each under its tab.
    // see: A stock has one page at both of its addresses with its plans and trades first and the report's sections under four tabs
    var tabs = new Dictionary<string, System.Text.StringBuilder>(StringComparer.Ordinal);
    var cardContext = await CardContextAsync(read, copying, StatusSettings(), indexCode);
    var name = await NameAsync(read, marks, page, caps, clock, ticker, builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC", export: copying, cardContext: cardContext, live: !copying, statusSettings: StatusSettings(), tabs: tabs);

    // The entry check of the stock's own card, drawn where the report drew none, its stop the one of the plan that card draws.
    var entryChecked = cards.FirstOrDefault(card => card.EntryCheck is not null) is { } picked && night is { } pickedOn
        ? marks.EntryCheck(picked.EntryCheck, CardScreen.View(picked, cardContext with { Held = indexCode is { } heldOn ? (heldOn, await read.OrderStatusesAsync(heldOn, pickedOn, StatusSettings())) : null }))
        : null;

    return Results.Content(
        await OwnIndexAsync(read, ticker, night ?? today) + page.ChartRegion(
            marks,
            view,
            drawn,
            mast,
            quote,
            quoteSession,
            NameScreen.Suspect((await read.SuspectSeriesAsync()).FirstOrDefault(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal))),
            (await read.WatchedAsync()).Any(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal)),
            universe,
            await read.DividendWaitsAsync(ticker),
            entryChecked,
            report: tabs.ToDictionary(held => held.Key, held => held.Value.ToString(), StringComparer.Ordinal),
            reportRest: (copying ? string.Empty : ReportExporter.Link(ticker)) + name.Region,
            tab: tab),
        "text/html; charset=utf-8");
});

// One name's report as a file to hand to someone, section 15.4's second surface: the name
// screen's region composed by the same code from the same reads, less the research controls
// and the pause, which are the application asking the operator something rather than the
// report. Offered as a download, so where the file is kept is the operator's choice.
// see: A single report is exported as one self-contained file in the page's design, opening light with a dark toggle and stamped with the price it was exported at
app.MapGet(ReportExporter.Route + "{ticker}", async (string ticker, ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock, ReportExporter exporter) =>
{
    var name = await NameAsync(read, marks, page, caps, clock, ticker, builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC", export: true);

    return Results.File(
        System.Text.Encoding.UTF8.GetBytes(exporter.Document(ticker, name.AsOf, name.Region, clock.UtcNow)),
        "text/html; charset=utf-8",
        ReportExporter.FileName(ticker, name.AsOf));
});

// The report page's rules held over every member's page of an index as the read surface draws it for tonight, each rule
// answering passed, failed or unexamined on each page: a page to read, or with format=json the same answers to keep.
// see: Every report page rule is held over every name's drawn page and each page's answer reported with the pages each rule failed or left open on
app.MapGet(ReportProof.Route, async (string? index, string? format, ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock) =>
{
    var listed = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";
    var code = index ?? listed;
    var night = await read.NewestNightAsync();
    var pages = new List<ProofPage>();

    // What each page is read against beyond itself: the settings' profiles, and the run page's table of the seven nights'
    // research passes as that page draws it by default.
    (DateOnly, DateOnly, int, decimal, decimal)? runTable = null;

    if (night is { } tableNight && await WeekOf(read, tableNight) is { Count: > 0 } week)
    {
        var drawn = RunScreen.Reports(await read.ReportRowsAsync(), await read.ReportVersionsAsync(), week[0].Night, tableNight).Reports;

        runTable = (week[0].Night, week[^1].Night, drawn.Count, drawn.Count > 0 ? drawn.Min(report => report.Cost) : 0m, drawn.Count > 0 ? drawn.Max(report => report.Cost) : 0m);
    }

    var context = new ProofContext(read.ModelProfiles, runTable);

    foreach (var member in await read.UniverseAsync(code, night))
    {
        pages.Add(ReportProof.Evaluate(member.Ticker, (await NameAsync(read, marks, page, caps, clock, member.Ticker, listed, export: false)).Region, context));
    }

    var report = new ProofReport(clock.UtcNow, code, night, ReportProof.Counted(pages), pages);

    return string.Equals(format, "json", StringComparison.Ordinal)
        ? Results.Json(report)
        : Results.Content(ReportProof.Html(report), "text/html; charset=utf-8");
});

// The name screen's region, read here and composed by the app, for the page and for the file.
static async Task<(string Region, DateOnly? AsOf)> NameAsync(ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock, string ticker, string index, bool export, DateOnly? on = null, CardContext? cardContext = null, bool live = true, EquityBrief.Core.Cards.AccountSettings? statusSettings = null, IDictionary<string, System.Text.StringBuilder>? tabs = null)
{
    var session = RegularSession.On(clock.SessionDateAt(clock.UtcNow), clock.SessionZone);
    var newestNight = await read.NewestNightAsync();
    var earlierNight = on is { } asked && newestNight is { } newestHeld && asked < newestHeld;
    var stored = await read.BarsAsync(ticker, DateOnly.MinValue, on ?? DateOnly.MaxValue);

    // An earlier night's page sets its prices beside the levels, the plan and the cards stored that night, so every stored price
    // and every figure in a price's units is drawn as it stood at that night's close.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    var then = earlierNight && stored.Count > 0 ? (await read.TradedThenAsync(stored[^1].SessionDate)).GetValueOrDefault(ticker, TradedThen.AsStored) : TradedThen.AsStored;
    var bars = then.Bars(stored);
    var indicators = then.Indicators(await read.IndicatorsAsync(ticker, DateOnly.MinValue, on ?? DateOnly.MaxValue));
    var levels = await read.LevelsAsync(ticker, on);
    var profile = await read.ProfileAsync(ticker, on);
    var ladder = await read.PlanLadderAsync(ticker, on);
    var moves = await read.MovesAsync(ticker, on);

    // The night's listing for this name, and its neighbours on the list, so the
    // page can say why it is here and the walk is one pass through.
    var night = on ?? newestNight;
    var listings = night is { } dated ? await read.ListingsAsync(dated) : [];

    // The index on the night the list is from, so the neighbours are that
    // night's members rather than today's.
    var universe = await read.UniverseAsync(index, night);

    // The name's own index, whose members its masthead names it from and its group is read within: an S&P 400 or 600
    // member is no member of the index the page's list is drawn from, and its group was read within its own.
    var own = await read.IndexOfAsync(ticker, night ?? clock.SessionDateAt(clock.UtcNow)) ?? index;
    var members = own == index ? universe : await read.UniverseAsync(own, night);

    // The newest night, which every move's group was read on whatever night the page is for, and
    // the index on it, which says whether the name was a member when its groups were read.
    var groupsReadOn = newestNight;
    var membersThen = groupsReadOn == night ? members : await read.UniverseAsync(own, groupsReadOn);

    // The neighbours on the list, in the order the list itself is drawn in. The
    // walk is about position, so it takes the same ordering with the same inputs
    // rather than a cheaper one that could order differently. Those inputs are the
    // night walked's own listing rows, which on a page opened with no night is the
    // newest night the listings hold and not the newest plans the store holds: a
    // night can store plans and stop before it lists.
    var ordered = night is { } evening
        ? TonightScreen.Rows(
            evening,
            listings,
            UniverseScreen.Rows(universe).ToDictionary(cell => cell.Ticker, StringComparer.Ordinal),
            await read.ClosesToTheNightAsync(evening),
            gates: await read.ListRuleAsync(evening) == ListRules.Filter ? await read.GateResultsAsync(evening) : null,
            readings: await read.FundamentalReadingsAsync(evening))
        : [];

    // On a night the families drew the page's list, the neighbours are the stocks the page lists, in its order.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    if (night is { } drawn && await read.FamilyNightAsync(drawn) is not null)
    {
        ordered = TonightScreen.ListedByFamilies(
            drawn,
            await read.FamilyPicksAsync(drawn),
            listings,
            UniverseScreen.Rows(universe).ToDictionary(cell => cell.Ticker, StringComparer.Ordinal),
            await read.ClosesToTheNightAsync(drawn),
            readings: await read.FundamentalReadingsAsync(drawn));
    }

    var at = ordered.Select((row, position) => (row.Ticker, position))
        .Where(pair => pair.Ticker == ticker)
        .Select(pair => (int?)pair.position)
        .FirstOrDefault();

    // After the night and the last stored session, so the strip states what is coming rather than what has been.
    // see: A name's next dated event is the first after the night, and the earnings soon reason alone counts the night's own
    var nextEvent = await read.NextEventAsync(
        ticker,
        NameScreen.NextEventFrom(bars.Count > 0 ? bars[^1].SessionDate : null, night));

    // Every filing this name holds, which the numbers section draws five of. A
    // name nobody has opened holds none and the section says so, because the
    // computed sections render from the nightly store whatever this read returns.
    var fundamentals = await read.FundamentalsAsync(ticker, on);

    // The night's readings of the member's reported quarters and the quarters behind them, which the
    // numbers open with; a night before the readings existed has none and the numbers draw as they did.
    var reading = await read.FundamentalReadingAsync(ticker, on);
    var readQuarters = reading?.FetchedAt is { } fetched ? await read.QuartersOfAFetchAsync(ticker, fetched) : [];

    // The newest fetch the night holds, which the night's readings ran before when it fetched the member's new quarter.
    // see: A page names a company's newest report from the night its quarter is stored, which the night's readings ran before
    var reportedQuarters = await read.QuartersToTheNightAsync(ticker, on);

    // The year's high and low among the stored bars up to the night, each with its
    // session, which the fact strip states beside the close. A name holding no bar
    // has none, and the strip says so rather than drawing a blank.
    var year = then.Year(await read.YearExtremesAsync(ticker, on));

    // The written sections and the documents they cite, which the dates-and-sources
    // region draws with the calendar from the newest stored session on. The industry
    // cycle among them is the theme's, read for the industry the index names the member in.
    var written = await read.WrittenSectionsAsync(ticker, on);

    // The index on the page's night and every name's two readings, which the peers table draws for the
    // members of the name's group the night chose, and those members' stored closes, which the picture
    // beside each one's ticker draws. The readings are the newest night's alone, so an earlier night reads none.
    var peerReadings = on is null ? await read.PeerReadingsAsync() : [];
    var peerCloses = await read.ClosesAsync([.. NameScreen.PickedPeers(ticker, peerReadings).Select(pick => pick.Ticker)]);

    // The name's swing filter result for the page's night, or its newest where the page is tonight's, and
    // where the night's list is the swing filter's and the name missed exactly one gate of it with nothing
    // excluding it, the gate it missed and by how much. None on a night before the running settings of the setup that reads those
    // gates began: they are an older setting's, which no page draws.
    // see: A member that missed exactly one gate and no exclusion is drawn close to a buy point nearest first, and recommends nothing
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    var gate = night is { } gatesOn && RunningSettings.NewSince(Universes.Large.Code, EquityBrief.Core.Families.SetupFamilies.Pullback, gatesOn) is not null ? null : await read.GateResultAsync(ticker, on);
    var missed = gate is not null && night is { } shown && gate.SessionDate == shown && CloseScreen.MissedOne(gate) && await read.ListRuleAsync(shown) == ListRules.Filter
        ? CloseScreen.MissOf(
            gate,
            await FilterSettingsOf(read, gate.Version),
            gate.Trigger ? null : EquityBrief.Core.Filter.NearMiss.FiredSessionsBefore(await read.TriggerEventsAsync(ticker, shown)))
        : null;

    // The stored stories of the thirty days before the night with their labels, which the news region draws and each move's cause
    // reads: the company's own, those still to be asked whose they are drawn as that alone, and those marked wrong as marked.
    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    var stories = night is { } storiedOn ? await read.NewsAsync(ticker, storiedOn) : [];

    // What the typical earnings move, the long view, the chart's marks and the moves' causes read. The typical move and
    // the long view are the newest night's alone, so a page for an earlier night draws neither.
    var historyInputs = new HistoryInputs(
        on is null ? await read.EarningsMoveAsync(ticker) : null,
        on is null ? await read.LongViewAsync(ticker) : null,
        bars.Count > 0 ? await read.FiledBetweenAsync(ticker, bars[0].SessionDate, bars[^1].SessionDate) : [],
        await read.RawClosesAsync(ticker, on),
        stories,
        clock.SessionZone,
        Newest: on is null)
    {
        KeptOn = earlierNight ? newestNight : null,
    };

    // The chart of what is behind the stock, from the readings its index's night stored and, where a family's card lists
    // it on the night, that family's learned score on the index.
    // see: A pick's card and a stock's page draw what is behind it by heading, its percentiles always and its push where the score passed
    var behindNight = night ?? (bars.Count > 0 ? bars[^1].SessionDate : (DateOnly?)null);
    BehindItView? behind = null;

    if (behindNight is { } behindOn && await read.IndexOfAsync(ticker, behindOn) is { } behindCode && Universes.ByCode(behindCode) is { } behindIndex)
    {
        var listedBy = (await CardsOfTheName(read, ticker, behindOn)).FirstOrDefault()?.Family;
        var (behindModel, behindPassed, behindUnread) = listedBy is null ? (null, false, null) : await read.RidgeScoreAsync(behindCode, listedBy, behindOn);

        behind = BehindScreen.Of(ticker, behindIndex.Name, await read.LedgerReadingsAsync(behindCode, behindOn), behindModel, behindPassed, behindUnread);
    }

    // Every night the live list picked the name before the page's own, each trade as it stood on the page's night; the cards
    // the night stored for the name; and where it lists the name under none, the cards the night of the newest trade still
    // open on it stored, which the page draws the trade it is held on from.
    // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
    // From the 23.10 correction of 2026-11-13 each held trade a live rule's plan buying at a price made drawn as it made it.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    // And each read as its account took it, a pick the account never bought held by none.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    // Each account's trades of the stock as those reads give them, which the held trade's box draws its exits and every other
    // trade its account holds in the stock from.
    // see: The held trade's box draws the exits its account sells by and every trade that account holds in the stock
    var accountStates = new List<EquityBrief.Core.Paper.OrderStatus>();

    async Task<OrderStatusBook> TakenOn(string listedOn, DateOnly stood)
    {
        var book = await read.OrderStatusesAsync(listedOn, stood, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example);

        accountStates.AddRange(book.States.Where(state => string.Equals(state.Ticker, ticker, StringComparison.Ordinal)));

        return book;
    }

    IReadOnlyList<PickCell>? before = night is { } picked
        ? [.. PlannedTrades.Cells(PicksScreen.Before(await read.PicksAsync(picked, ticker), picked), await read.PlannedTradesAsync(Universes.Large.Code, picked), picked, ticker).Where(pick => pick.Night < picked)]
        : null;
    before = before is { Count: > 0 } && night is { } stoodOn ? PickCells.AsTaken(before, await TakenOn(Universes.Large.Code, stoodOn)) : before;
    var nightCards = night is { } cardsOn ? await CardsOfTheName(read, ticker, cardsOn) : null;

    // What the accounts of the stock's own index held and waited on at the end of the page's night, which a card of a stock met
    // the rules again draws its trade or its order from.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    var heldThen = nightCards is { Count: > 0 } && night is { } heldBy && await read.IndexOfAsync(ticker, heldBy) is { } heldOf
        ? (heldOf, await read.OrderStatusesAsync(heldOf, heldBy, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example))
        : ((string Index, OrderStatusBook Orders)?)null;

    // What each rule's account of that index was worth that night, which a plan's size is worked on; none on a page whose cards draw no
    // size.
    // see: Every page gives an order the shares its strategy's own account buys
    var accountsThen = !export && cardContext is not null && night is { } sizedBy && Universes.ByCode(heldThen?.Index ?? string.Empty) is { } sizedIn
        ? await read.RuleAccountsAsync(sizedIn, sizedBy, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example, yours: true)
        : null;

    // From the 22.1 correction of 2026-11-11 the short-term dip's open trade on the stock's own index, on any index, drawn as
    // a held trade where it is the newest open.
    var heldDip = nightCards is { Count: > 0 } || night is not { } dipOn || await read.IndexOfAsync(ticker, dipOn) is not { } dipIndex
        ? null
        : PicksScreen.HeldDip(PicksScreen.TakenOnly(PlanScreen.DipRows(await read.DipTradesAsync(dipIndex, dipOn), await read.PlannedTradesAsync(dipIndex, dipOn)), await TakenOn(dipIndex, dipOn)), ticker, dipOn) is { } dipTrade
            ? PicksScreen.HeldDipCell(dipTrade, members.FirstOrDefault(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal))?.Name)
            : null;

    // The open trade of the S&P 400's or 600's own pullback, breakout or drift the stock is held on, drawn as a held trade
    // where it is the newest open.
    var heldIndex = nightCards is { Count: > 0 } || night is not { } indexOn || await read.IndexOfAsync(ticker, indexOn) is not { } heldIndexCode || heldIndexCode == Universes.Large.Code
        ? null
        : PicksScreen.HeldIndexTrade(PicksScreen.TakenOnly(PlanScreen.SwingRows(await read.IndexTradesAsync(heldIndexCode, indexOn), await read.PlannedTradesAsync(heldIndexCode, indexOn)), await TakenOn(heldIndexCode, indexOn)), ticker, indexOn) is { } indexTrade
            ? PicksScreen.HeldIndexCell(indexTrade, members.FirstOrDefault(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal))?.Name)
            : null;
    var heldOpen = nightCards is { Count: > 0 } ? null : (before ?? []).Where(pick => pick.Status == PickStatus.Open && pick.RepeatOf is null).Concat(heldDip is { } dip ? [dip] : []).Concat(heldIndex is { } indexHeld ? [indexHeld] : []).OrderByDescending(pick => pick.Night).FirstOrDefault();
    var heldCards = heldOpen is { } openTrade ? await CardsOfTheName(read, ticker, openTrade.Night) : null;

    // The newest results release accepted by the night: its opening line, which the management box quotes, and its text,
    // which a quarter it reports before its filing is stored reads its segments from.
    var newest = (night ?? (bars.Count > 0 ? bars[^1].SessionDate : (DateOnly?)null)) is { } releasedBy ? await read.NewestReleaseAsync(ticker, releasedBy) : null;

    var region = NameScreen.Region(
        page, marks, ticker, bars, indicators, levels, profile, ladder, nextEvent, moves,
        fundamentals,
        year,
        listings.FirstOrDefault(listing => listing.Ticker == ticker),
        at is > 0 ? ordered[at.Value - 1].Ticker : null,
        at is { } position && position + 1 < ordered.Count ? ordered[position + 1].Ticker : null,
        await read.SectionStatesAsync(ticker, on ?? DateOnly.MaxValue),
        // The staleness verdict, the newest pass and what research has spent are the
        // application asking about the company now, so a page about an earlier night carries
        // none of them and offers no control, as the exported file carries none.
        on is null ? await read.StalenessAsync(ticker) : null,
        written,
        on is null ? await read.NewestPassAsync(ticker) : null,
        export || on is not null ? null : await SpendNow(read, caps, clock),
        await read.CitedDocumentsAsync(NameScreen.Cited(written)),
        await read.EventsAsync(ticker, bars.Count > 0 ? bars[^1].SessionDate : DateOnly.MinValue),
        export || on is not null ? null : await read.PaidCallSpendsAsync(),
        on ?? clock.SessionDateAt(clock.UtcNow),
        // Whether the name's stored series is suspect, which the page opens with and the
        // file carries, since it is a statement about the figures rather than a question
        // the application asks.
        (await read.SuspectSeriesAsync()).FirstOrDefault(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal)),
        // Where the name holds no bar, whether the backfill asked for its year and none came back.
        bars.Count == 0 ? await read.NoYearAsync(ticker) : null,
        // The membership row the masthead names the company, its sector and industry from, in the name's own index.
        members.FirstOrDefault(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal)),
        on,
        members,
        peerReadings,
        // The name's earnings reaction record as of the page's night.
        await read.ReactionsAsync(ticker, on),
        NameScreen.NotAMemberOn(ticker, groupsReadOn, membersThen),
        // The name's swing readings for the page's night, or its newest where the page is tonight's.
        await read.SwingReadingAsync(ticker, on),
        gate,
        // Whether the operator watches the name, which its header's press says. An exported file carries
        // no press, because nothing it is opened beside can answer one.
        export ? null : (await read.WatchedAsync()).Any(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal)),
        // Every night the live list picked the name before the page's own, each trade as it stood on the page's night.
        before,
        reading,
        readQuarters,
        peerCloses,
        missed,
        // The plan the gate row's version reads, by its word, naming the plan the night's live rule read where
        // the row stores no input.
        gate is null ? null : await VersionPlanOf(read, gate.Version),
        // What was written about the company in the thirty days before the night, each article with the newest
        // label the labeller wrote for it, whether the name was on the night's list and the labeller's own run
        // for the night, which say why a name holds no label.
        news: night is { } storied
            ? NewsScreen.Build(ticker, storied, stories, gate is not null && gate.SessionDate == storied && gate.Passed, NewsScreen.RunFor(await read.LabellerRunsAsync(), storied), earlierNight ? EquityBrief.Core.News.NewsReach.From(newestNight!.Value) : null)
            : null,
        // The name's rows on the page's list for the night, where the setup families drew it, and the short-term dip's on
        // the name's own index beside them.
        familyPicks: night is { } drawnOn ? await PicksOfTheName(read, ticker, drawnOn) : null,
        // What the page says where the sector heavyweights hold the name as of the night, or chose it and have still to buy it.
        heavyweight: night is { } heldOn ? await BookOrders.HeavyweightNoteAsync(read, ticker, heldOn, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example) : null,
        // The name's member readings for the page's night, or its newest where the page is tonight's, with the quarters its
        // cover reads where they are older than its profit check's, and its company's rating counts as its newest fetch on
        // or before that night filed them.
        memberReading: await read.MemberReadingWithCoverAsync(ticker, on),
        ratings: await read.RatingsAsync(ticker, on),
        decisionCards: nightCards,
        // The plan's size and the taken trades on tonight's page alone: an export and an earlier night's page draw neither, and
        // every page, those handed no context among them, draws the setup's record over the long history.
        cardContext: (export || cardContext is null ? CardContext.None with { LongRecords = cardContext?.LongRecords ?? await read.SetupRecordsAsync(), Register = cardContext?.Register ?? await read.RegisteredCandidatesAsync() } : cardContext) with { Held = heldThen, Accounts = accountsThen },
        warmed: then.Averages(await read.ChartAveragesAsync(ticker)),
        // The regular session of the day the page is opened on and the newest quote stored inside it, which tonight's
        // page draws in its masthead while the session is open; an earlier night's page and the file draw the close.
        quote: live && on is null && session is { } open ? await read.NewestQuoteAsync(ticker, open.Open, open.Close) : null,
        quoteSession: session is { } window ? new QuoteSession(window.Open, window.Close, RegularSession.IsOpen(clock.UtcNow, clock.SessionZone)) : null,
        tileQuarters: await read.TileQuartersAsync(ticker, on),
        forwardRate: await read.ForwardRateAsync(ticker, on),
        indexCode: await read.IndexOfAsync(ticker, night ?? clock.SessionDateAt(clock.UtcNow)),
        asksForQuotes: !export && on is null,
        // What the latest quarter, the margins, the analysts, the dividend and the valuation read, as of the page's night.
        reportInputs: await read.ReportInputsAsync(ticker, on, night ?? (bars.Count > 0 ? bars[^1].SessionDate : clock.SessionDateAt(clock.UtcNow))),
        historyInputs: historyInputs,
        // The filer's facts as first filed over the year before the page's night, which the sources check the latest
        // quarter's lines against.
        filedFacts: await read.FiledFactsAsync(ticker, (night ?? clock.SessionDateAt(clock.UtcNow)).AddDays(-EquityBrief.Core.Report.FiguresChecked.DaysRead), on),
        behind: behind,
        // From 22.8 the fundamentals scorecard the newest night on or before the page's stored, and the stock's own
        // readings its index's night stored, which the card in the business section is written from.
        // see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it
        score: behindNight is { } scoredOn ? await read.FundamentalScoreAsync(ticker, scoredOn) : null,
        scoreReadings: behindNight is { } readOn && await read.IndexOfAsync(ticker, readOn) is { } scoreIndex ? await read.OwnLedgerReadingsAsync(scoreIndex, readOn, ticker) : null,
        // Where the Fundamentals family chose the name on the night, keeps a trade in it or flagged it.
        improving: night is { } improvedOn && await read.IndexOfAsync(ticker, improvedOn) is { } improvingIndex
            ? await BookOrders.FundamentalsNoteAsync(read, improvingIndex, ticker, improvedOn, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example)
            : null,
        // From the 22.9 correction of 2026-11-01 where Quality at a fair price holds the name at the night's close or chose
        // it to buy at the next open, under the rule its card draws.
        quality: night is { } qualityOn && await read.IndexOfAsync(ticker, qualityOn) is { } qualityIndex
            ? await BookOrders.QualityNoteAsync(read, qualityIndex, ticker, qualityOn, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example)
            : null,
        // The profile each job ran under from the settings' profiles, and the models the spend cap priced for a model no
        // profile names now, so each job's model is named paid or local.
        paidModels: await read.PaidModelsAsync(),
        calendarReports: await read.ReportDaysOnTheCalendarAsync(ticker),
        reportedQuarters: reportedQuarters,
        profiles: read.ModelProfiles,
        sectionProfiles: read.SectionProfiles,
        // Every research pass's cost as the run page's table counts it, and the seven nights that table reads.
        passCosts: export || on is not null ? null : await PassCostsAsync(read),
        // What a page waiting on its newest quarter reads the day it is expected to read it from.
        quarterWaitInputs: newest is { } released ? (released.AcceptedOn, await read.QuarterWaitInputsAsync(ticker, released.AcceptedOn)) : null,
        // The two newest swing lows the night confirmed, which say in plain words why the trend rule read the stock as it did.
        swingLows: (night ?? (bars.Count > 0 ? bars[^1].SessionDate : (DateOnly?)null)) is { } swungBy ? then.Lows(await read.SwingLowsAsync(ticker, swungBy)) : null,
        // The newest results release accepted by the night, whose opening line the management box quotes.
        newestRelease: newest?.Opening,
        newestReleaseText: newest?.Text,
        // The history pulled before the store's year, read where the stored year holds no band on a side of the close, and
        // where a family picked or holds the name, whose stop and target the older bands are read out to.
        // see: Older bands are read out as far as a pick's stop and target, marked older and read by nothing else
        pulled: bars.Count > 0
            && (!levels.Any(level => level.Role == EquityBrief.Core.Levels.LevelSeries.Resistance && level.LowEdge > bars[^1].Close)
                || !levels.Any(level => level.Role == EquityBrief.Core.Levels.LevelSeries.Support && level.HighEdge < bars[^1].Close)
                || nightCards is { Count: > 0 }
                || heldCards is { Count: > 0 })
            ? await read.PulledSeriesAsync(ticker, bars[0].SessionDate)
            : null,
        // The newest pass that wrote one section asked for alone, which the research region says what came of, and the dividends
        // the provider's answer does not carry yet: both of the stock as it stands now, so an earlier night's page reads neither.
        aloneDetail: on is null ? await read.NewestAloneAsync(ticker) : null,
        heldCards: heldCards,
        heldDip: heldDip,
        heldIndex: heldIndex,
        heldStates: accountStates,
        heldReached: export || on is not null || heldCards is not { Count: > 0 } ? null : await read.ExitsReachedAsync(ticker),
        heldOn: export || on is not null || heldCards is not { Count: > 0 }
            ? null
            : await read.TakeProfitsHeldOnAsync(accountStates.Where(state => state.Kind == EquityBrief.Core.Paper.OrderStatus.Bought && state.BoughtOn is not null && state.TakeProfit is not null).Select(state => (state.Ticker, state.BoughtOn!.Value, state.TakeProfit!.Value))),
        // Whether the segment commentary drawn was written from the release's own segment table, which one written before
        // the table was read for its facts was not.
        commentaryFromRelease: written.FirstOrDefault(section => string.Equals(section.Section, EquityBrief.Core.Research.Evidence.Segments, StringComparison.Ordinal)) is { } commentary
            ? await read.WrittenFromReleaseSegmentsAsync(ticker, commentary.AsOf)
            : null,
        dividendWaits: on is null ? await read.DividendWaitsAsync(ticker) : null,
        lateBar: bars.Count > 0 ? await read.LateBarOfAsync(ticker, bars[^1].SessionDate) : null,
        secFiled: await read.SecFiledDaysAsync(ticker, on),
        fetchedOn: await read.SnapshotFetchedOnAsync(ticker, on),
        sharesFiledOn: await read.SharesFiledOnAsync(ticker, on),
        entryCheck: bars.Count > 0 ? await read.EntryReadingOfAsync(ticker, bars[^1].SessionDate) : null,
        // From the operator's order of 2026-11-14 an order from an earlier night still waiting to buy the stock, with tonight's
        // close, which the page's opening line names.
        waitingOrder: night is { } waitingOn && await read.IndexOfAsync(ticker, waitingOn) is { } waitingIndex
            && PlanScreen.StillWaiting(await read.PlannedTradesAsync(waitingIndex, waitingOn), waitingOn, await read.OrderStatusesAsync(waitingIndex, waitingOn, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example)).FirstOrDefault(order => order.Ticker == ticker) is { } stillWaiting
            ? stillWaiting with { LastClose = bars.Count > 0 ? bars[^1].Close : null }
            : null,
        tabs: tabs,
        newer: night is { } settingsOn && RunningSettings.NewSince(own, settingsOn).Count > 0);

    // The page opens on the stock's open trades and waiting orders in every rule's and book's account on every index, each named
    // by the revision that placed it, above its opening lines, read off the night's record of every plan's state; the read-only
    // copy names none, and the stock's one page draws them in its plans and trades.
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    if (tabs is null && !marks.Copying && !export && on is null && night is { } tradesOn)
    {
        var tradeStates = new List<EquityBrief.Core.Paper.OrderStatus>();
        var tradePlans = new List<EquityBrief.Core.Paper.PlannedTradeRow>();

        foreach (var code in EquityBrief.Core.Paper.AccountOrderWork.Indices)
        {
            var held = StockPlans.OfItsOwn(await read.OrderStatusesAsync(code, tradesOn, statusSettings ?? EquityBrief.Core.Cards.AccountSettings.Example)).States.Where(state => state.Ticker == ticker).ToArray();

            if (held.Length > 0)
            {
                tradeStates.AddRange(held);
                tradePlans.AddRange((await read.PlannedTradesAsync(code, tradesOn)).Where(row => row.Ticker == ticker));
            }
        }

        var card = MarkRenderer.NameTradesCard(ticker, RevisionScreen.NameTrades(ticker, tradeStates, tradePlans, tradesOn, bars.Count > 0 ? bars[^1].Close : null));
        var lead = region.IndexOf("<section class=\"lead\"", StringComparison.Ordinal);

        region = card.Length == 0 ? region : lead >= 0 ? region.Insert(lead, card) : card + region;
    }

    return (region, bars.Count > 0 ? bars[^1].SessionDate : null);
}

// The settings a filter version holds, which a gate result stored under it was decided by, and the proposed
// settings for a result stored under no opened version.
static async Task<EquityBrief.Core.Filter.FilterSettings> FilterSettingsOf(ReadApi read, string version) =>
    await read.FilterSettingsAsync(version) is { } json
        ? EquityBrief.Core.Filter.FilterSettings.Read(json)
        : EquityBrief.Core.Filter.FilterSettings.Proposed;

// A name's rows on the page's list for a night: the S&P 500's own families', the families its own index's step drew,
// and the short-term dip's on that index, its label on the row of the family it gave way to; from 22.13 none of the
// fundamentals-first family's and its label on no row, its rule running out of sight.
// see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades
// see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight
static async Task<IReadOnlyList<FamilyPickRow>> PicksOfTheName(ReadApi read, string ticker, DateOnly night)
{
    var index = await read.IndexOfAsync(ticker, night);

    return
    [
        .. TonightScreen.WithDipPicks(
                [.. await read.FamilyPicksAsync(night), .. index is null ? [] : await read.IndexPicksAsync(index, night)],
                index is null ? [] : await read.DipPicksAsync(index, night),
                ticker)
            .Where(pick => pick.Family != EquityBrief.Core.Families.FundamentalsRule.Name)
            .Select(pick => pick with { Also = [.. pick.Also.Where(name => name != EquityBrief.Core.Families.FundamentalsRule.Name)] }),
    ];
}

// A stock's cards on a night as its page and its chart page draw them: from 22.13 none of the fundamentals-first family's,
// its rule running out of sight.
// see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight
// The filter and the entry of a stock the address of Plans names, and the earlier night whose page it is with the first session
// whose news is still shown.
static PlansAsked PlansAskedOf(HttpRequest request, DateOnly night, DateOnly? newest) =>
    new(
        request.Query[MarkRenderer.ListKey].FirstOrDefault(),
        request.Query[MarkRenderer.EntryKey].FirstOrDefault(),
        night == newest ? null : night,
        newest is { } last && night < last ? EquityBrief.Core.News.NewsReach.From(last) : null);

static async Task<IReadOnlyList<DecisionCardRow>> CardsOfTheName(ReadApi read, string ticker, DateOnly night) =>
    [.. (await read.DecisionCardsOfAsync(ticker, night)).Where(card => card.Family != EquityBrief.Core.Families.FundamentalsRule.Name)];

// The plan a filter version's trade gate reads, by its word, read off the version's stored settings as Past
// picks reads it, and section 17's proposed input where no version row is stored, which is what the filter
// ran on.
// see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads
static async Task<string> VersionPlanOf(ReadApi read, string version)
{
    if (await read.FilterSettingsAsync(version) is { } json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);

        if (document.RootElement.TryGetProperty("trade", out var trade) && trade.GetString() is { } word)
        {
            return word;
        }
    }

    return EquityBrief.Core.Filter.FilterSettings.Word(EquityBrief.Core.Filter.FilterSettings.Proposed.Trade);
}

// Where the pass a page started stands, which the page asks for while it watches one.
//
// It reads the run log and the name's own sections and writes nothing, as every screen does.
// The instant comes from the reply to the press, so the rows read are that pass's and not an
// earlier one's, and a request carrying no instant or one that cannot be read answers for
// nothing rather than for whatever ran last.
// see: A pass the page starts is watched until it ends and the page redraws as each section lands
app.MapGet(SinglePageApp.PassRoute + "{ticker}", async (string ticker, string? since, ReadApi read, MarkRenderer marks) =>
{
    if (!DateTimeOffset.TryParseExact(since ?? string.Empty, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var started))
    {
        return Results.Content(
            "<p class=\"pass-progress\" role=\"status\" data-state=\"unasked\" data-sections=\"0\">no pass was named, so nothing is watched</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status400BadRequest);
    }

    return Results.Content(
        marks.PassProgressLine(
            ticker,
            NameScreen.Progress(
                await read.PassRowsAsync(ticker, started),
                await read.SectionStatesAsync(ticker, DateOnly.MaxValue))),
        "text/html; charset=utf-8");
});

// A press asking for a report, from a row of tonight's list or a name's own page: write
// the request, start the worker's drain, and return at once with the line the page puts
// beside the control.
//
// Refused without the page's own header, so another site's page cannot start a pass, and
// refused for a name the index does not hold, before anything is written or started. The
// request is the one row written here: the pass is the worker's, and its rows are what
// the page reads next. A press that wrote nothing starts nothing, since what it asked for
// is already waiting.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
// see: A pass is started only by a request carrying the name page's own header
app.MapPost(SinglePageApp.PassRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read, IClock clock, IDrainLauncher launcher) =>
{
    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Results.Content(
            "<p class=\"pass-refused\" data-refused=\"header\">no pass was started: the request did not come from the name page</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden);
    }

    var index = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";

    if (!await read.IsMemberAsync(index, ticker))
    {
        return Results.Content(
            $"<p class=\"pass-refused\" data-refused=\"membership\">no pass was started: {System.Net.WebUtility.HtmlEncode(ticker)} is not a member of the index</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status404NotFound);
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    // The instant before the pass is started, which the reply carries and the page hands back
    // while it watches: the pass's own run is the first one of this name to start at or after
    // it, so an earlier pass's rows are never read as this one's.
    var watchFrom = clock.UtcNow;

    var from = string.Equals(form?["from"].FirstOrDefault(), ResearchRequests.FromList, StringComparison.Ordinal)
        ? ResearchRequests.FromList
        : ResearchRequests.FromName;

    // A press asking for every section to be written again, which the page offers once a name's
    // research stands and no pass has run for it today.
    var refresh = string.Equals(form?["refresh"].FirstOrDefault(), "true", StringComparison.Ordinal);

    // A press asking for one of the name's own sections to be written again alone on the local model, which the page
    // offers beneath each section left out; the industry cycle, its theme's, and a name no section carries are refused.
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    var section = form?["section"].FirstOrDefault();

    if (section is not null
        && (!EquityBrief.Core.Research.ClaimRules.Sections.Contains(section, StringComparer.Ordinal)
            || string.Equals(section, EquityBrief.Core.Research.ClaimRules.CycleSection, StringComparison.Ordinal)))
    {
        return Results.Content(
            $"<p class=\"pass-refused\" data-refused=\"section\">no pass was started: {System.Net.WebUtility.HtmlEncode(section)} is not one of {System.Net.WebUtility.HtmlEncode(ticker)}'s own sections, which are the ones written again alone</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status400BadRequest);
    }

    var started = await read.AskAsync(ticker, from, Lane(builder.Configuration), refresh, section);
    var drain = started.Written ? launcher.Start() : null;
    var line = drain is null ? started.Line : started.Line + " " + drain.Line;

    return Results.Content(
        $"<p class=\"pass-started\" data-started=\"{(started.Written ? "true" : "false")}\" data-drain=\"{(drain?.Started == true ? "true" : "false")}\" data-watch-from=\"{watchFrom.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}\">{System.Net.WebUtility.HtmlEncode(line)}</p>",
        "text/html; charset=utf-8",
        statusCode: started.Written ? StatusCodes.Status202Accepted : StatusCodes.Status409Conflict);
});

// A name page's ask for its delayed quote, which its script makes at most every five minutes while the page is shown in
// the regular session: refused without the page's own header and outside the session, writing nothing either way. An
// ask inside the interval of the name's newest writes nothing and starts nothing, and otherwise the request is written and
// the quote job started as a process of its own, as a report press starts the drain.
// see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
app.MapPost(SinglePageApp.QuoteRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read, IClock clock, IDrainLauncher launcher) =>
{
    var named = ticker.ToUpperInvariant();

    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Results.Content(
            "<p class=\"quote-refused\" data-refused=\"header\">no quote was asked: the request did not come from the name page</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (!RegularSession.IsOpen(clock.UtcNow, clock.SessionZone))
    {
        return Results.Content(
            "<p class=\"quote-refused\" data-refused=\"closed\">no quote was asked: the regular session is closed, so the page draws the last close</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status409Conflict);
    }

    var asked = await read.AskQuoteAsync(named);
    var started = asked.Written ? launcher.StartTheQuote(named, asked.AskedAt) : null;
    var line = started is null ? asked.Line : asked.Line + " " + started.Line;

    return Results.Content(
        $"<p class=\"quote-asked\" data-asked=\"{(asked.Written ? "true" : "false")}\" data-started=\"{(started?.Started == true ? "true" : "false")}\" data-asked-at=\"{asked.AskedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}\">{System.Net.WebUtility.HtmlEncode(line)}</p>",
        "text/html; charset=utf-8",
        statusCode: asked.Written ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
});

// The newest quote stored for the name inside today's session, its price as the masthead draws it, the line beneath it
// and each band's distance at its price as the levels draw it, which the page's script swaps in. Outside the session, or
// where none is stored, the reply says there is none and the page keeps the close.
// see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
app.MapGet(SinglePageApp.QuoteRoute + "{ticker}", async (string ticker, ReadApi read, MarkRenderer marks, IClock clock) =>
{
    var now = clock.UtcNow;
    var named = ticker.ToUpperInvariant();

    if (RegularSession.On(clock.SessionDateAt(now), clock.SessionZone) is not { } session
        || await read.NewestQuoteAsync(named, session.Open, session.Close) is not { } quote)
    {
        return Results.Json(new { live = false });
    }

    // Once the session has closed, its last quote where the bars hold no close of the session yet, marked closed, which
    // the page's script draws once and asks no more.
    if (!RegularSession.IsOpen(now, clock.SessionZone))
    {
        var window = new QuoteSession(session.Open, session.Close, false);

        return (await read.BarsAsync(named, window.Day, DateOnly.MaxValue)).Count > 0
            ? Results.Json(new { live = false })
            : Results.Json(new
            {
                live = false,
                closed = true,
                askedAt = quote.AskedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                price = PageWords.Sent(SinglePageApp.PriceNow([], null, quote, closed: true)),
                asOf = PageWords.Sent(SinglePageApp.QuoteAsOf(quote, quote.Night, closed: true)),
            });
    }

    // The tiles at the quote's price, worked by the functions the page's own tiles are.
    // see: Four tiles under the headline are worked by code from stored figures at the price the page draws
    var quarters = await read.TileQuartersAsync(named, null);
    var year = await read.YearExtremesAsync(named, null);
    var today = clock.SessionDateAt(now);
    var inputs = await read.ReportInputsAsync(named, null, today);
    var forwardRate = await read.ForwardRateAsync(named, null);
    var tiles = new TilesView(
        EquityBrief.Core.Tiles.NameTiles.Earnings(quarters),
        EquityBrief.Core.Tiles.NameTiles.Growth(inputs.Trend, inputs.TrendFetchedOn, quarters),
        EquityBrief.Core.Report.DividendSafety.TileYield(forwardRate, inputs.Dividends, quote.Price, inputs.TenYears, today),
        year is { } extremes ? EquityBrief.Core.Tiles.NameTiles.High(quote.Price, extremes.High, extremes.HighOn, extremes.Low, extremes.LowOn) : null,
        quote.Price,
        Live: true,
        PaysNone: EquityBrief.Core.Report.DividendSafety.PaysNone(forwardRate, inputs.Dividends, today),
        NewestReport: await read.NewestReportAsync(named, today));

    return Results.Json(new
    {
        live = true,
        askedAt = quote.AskedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
        price = PageWords.Sent(SinglePageApp.PriceNow([], null, quote)),
        asOf = PageWords.Sent(SinglePageApp.QuoteAsOf(quote, quote.Night)),
        tiles = PageWords.Sent(marks.LeadTiles(tiles)),
        // The price as the ladder figure writes it, and each band's distance in the level table's words and the figure's,
        // on the side of the quote's price the band stands.
        // see: Distances are stated as typical days' moves
        priceText = Figures.Dollars(quote.Price),
        distances = quote.Distances.Select(band => new
        {
            low = band.Low.ToString(CultureInfo.InvariantCulture),
            high = band.High.ToString(CultureInfo.InvariantCulture),
            away = band.Days is { } days ? days.ToString("0.0", CultureInfo.InvariantCulture) + " typical days" : "not measured",
            ladder = MarkRenderer.Away(band.Days, band.Low > quote.Price),
            value = band.Days is { } held ? held.ToString(CultureInfo.InvariantCulture) : "none",
        }),
    });
});

// A chart page's ask for its stock's analysts, which its script makes as the page opens where no answer of the New York
// day is stored: refused without the page's own header and for a stock no index the night reads holds, writing nothing
// either way. An answer of the day or an ask inside the minutes between two asks writes nothing and starts nothing, and
// otherwise the ask is written and the analyst job started as a process of its own, as a name page's ask starts the quote
// job.
// see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
app.MapPost(SinglePageApp.AnalystsRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read, IClock clock, IDrainLauncher launcher) =>
{
    var named = ticker.ToUpperInvariant();

    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Results.Content(
            "<p class=\"analysts-refused\" data-refused=\"header\">nothing was asked: the request did not come from the chart page</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (await read.IndexOfAsync(named, clock.SessionDateAt(clock.UtcNow)) is null)
    {
        return Results.Content(
            $"<p class=\"analysts-refused\" data-refused=\"membership\">nothing was asked: {System.Net.WebUtility.HtmlEncode(named)} is in no index the night reads</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status404NotFound);
    }

    var asked = await read.AskAnalystsAsync(named);
    var started = asked.Written ? launcher.StartTheAnalysts(named, asked.AskedAt) : null;
    var line = started is null ? asked.Line : asked.Line + " " + started.Line;

    return Results.Content(
        $"<p class=\"analysts-asked\" data-asked=\"{(asked.Written ? "true" : "false")}\" data-started=\"{(started?.Started == true ? "true" : "false")}\">{System.Net.WebUtility.HtmlEncode(line)}</p>",
        "text/html; charset=utf-8",
        statusCode: asked.Written ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
});

// The newest answer Yahoo gave for the stock drawn as the chart page's analysts section, which the page's script swaps
// in once it is newer than the one drawn, at the price the page draws; and the newest run of the analyst job for the
// stock, which the page states where it stored nothing.
// see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
app.MapGet(SinglePageApp.AnalystsRoute + "{ticker}", async (string ticker, ReadApi read, MarkRenderer marks, IClock clock) =>
{
    var named = ticker.ToUpperInvariant();
    var run = await read.NewestAnalystRunAsync(EquityBrief.Core.Analysts.AnalystLimits.AnalystsStage, named);
    var ran = run is { } last ? new { startedAt = last.StartedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), outcome = last.Outcome, detail = last.Detail } : null;

    if (await read.NewestAnalystsAsync(named) is not { } yahoo)
    {
        return Results.Json(new { answered = false, run = ran });
    }

    var now = clock.UtcNow;
    var today = clock.SessionDateAt(now);
    var quote = RegularSession.On(today, clock.SessionZone) is { } session && RegularSession.IsOpen(now, clock.SessionZone) ? await read.NewestQuoteAsync(named, session.Open, session.Close) : null;
    var price = quote?.Price ?? (await read.BarsAsync(named, today.AddDays(-14), today)).LastOrDefault()?.Close;
    var graphs = new ChartGraphs([], null, [], string.Empty, null, price, yahoo);

    return Results.Json(new
    {
        answered = true,
        answeredAt = yahoo.AskedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
        html = PageWords.Sent(SinglePageApp.AnalystsSection(marks, named, graphs)),
        run = ran,
    });
});

// A chart page's press asking TipRanks for its stock's ratings: refused without the page's own header and for a stock no
// index the night reads holds, writing nothing either way. An answer TipRanks gave for the stock in the 15 days before or a
// spent month writes nothing and starts nothing, saying which, and otherwise the ask is written and the ratings job started
// as a process of its own.
// see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer
app.MapPost(SinglePageApp.RatingsRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read, IClock clock, IDrainLauncher launcher) =>
{
    var named = ticker.ToUpperInvariant();

    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Results.Content(
            "no call was made: the request did not come from the chart page",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (await read.IndexOfAsync(named, clock.SessionDateAt(clock.UtcNow)) is null)
    {
        return Results.Content(
            $"no call was made: {System.Net.WebUtility.HtmlEncode(named)} is in no index the night reads",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status404NotFound);
    }

    var asked = await read.AskRatingsAsync(named);
    var started = asked.Written ? launcher.StartTheRatings(named, asked.AskedAt) : null;
    var line = started is null ? asked.Line : asked.Line + " " + started.Line;

    return Results.Content(
        System.Net.WebUtility.HtmlEncode(line),
        "text/html; charset=utf-8",
        statusCode: asked.Written && started?.Started == true ? StatusCodes.Status202Accepted : asked.Written ? StatusCodes.Status200OK : StatusCodes.Status409Conflict);
});

// The newest answer TipRanks gave for the stock drawn as the chart page's ratings section with the month's calls used
// and left, which the page's script swaps in once it is newer than its press; and the newest run of the ratings job for
// the stock, which the page states where it stored nothing.
// see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer
app.MapGet(SinglePageApp.RatingsRoute + "{ticker}", async (string ticker, ReadApi read, MarkRenderer marks, IClock clock) =>
{
    var named = ticker.ToUpperInvariant();
    var run = await read.NewestAnalystRunAsync(EquityBrief.Core.Analysts.AnalystLimits.RatingsStage, named);
    var tipranks = await read.NewestRatingsAsync(named);

    return Results.Json(new
    {
        answered = tipranks is not null,
        answeredAt = tipranks?.AskedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
        html = PageWords.Sent(SinglePageApp.RatingsSection(marks, named, tipranks, await read.TipRanksCallsAsync(), clock.UtcNow)),
        run = run is { } last ? new { startedAt = last.StartedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), outcome = last.Outcome, detail = last.Detail } : null,
    });
});

// The press running the rest of a night left unfinished, from tonight's notice or the Run page: refused
// without the page's own header, refused while a night holds the lock, refused where the newest night is
// not left unfinished, and otherwise starting the worker's run of the rest of the newest night, as the
// report press starts the drain. The reply is the line the page puts beside the press.
// see: A night left unfinished is run to its end from the step it stopped at by a press or a command, and one night runs at a time under a lock file
app.MapPost(SinglePageApp.NightResumeRoute, async (HttpRequest request, ReadApi read, IClock clock, StoreLocation store, IDrainLauncher launcher) =>
{
    static IResult Said(string state, string line, int status) =>
        Results.Content(
            $"<p class=\"night-said\" data-resume=\"{state}\">{System.Net.WebUtility.HtmlEncode(line)}</p>",
            "text/html; charset=utf-8",
            statusCode: status);

    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Said("refused", "The rest of the night was not started: the request did not come from the page.", StatusCodes.Status403Forbidden);
    }

    if (NightLock.Holder(store.DataRoot) is { } holder)
    {
        return Said("held", $"The rest of the night was not started: {holder} holds the night's lock and is still running.", StatusCodes.Status409Conflict);
    }

    var newest = await read.RunNightAsync();
    var state = newest is { } ran ? NightFrom(await read.RunLogAsync(ran), ran, clock, store).State : null;

    if (state != NightStates.Unfinished)
    {
        return Said("not-unfinished", $"The rest of the night was not started: the newest night is {state ?? "not on the run log"}, not left unfinished.", StatusCodes.Status409Conflict);
    }

    var started = launcher.StartTheRestOfTheNight();

    return Said(started.Started ? "started" : "not-started", started.Line, started.Started ? StatusCodes.Status202Accepted : StatusCodes.Status409Conflict);
});

// A press on the queue screen taking a report out before anybody started writing it.
//
// Refused without the page's own header, as the press that asks for one is, and refused
// once the worker has claimed the request, because what the operator asked to remove is a
// report that has not been generated.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
// see: A pass is started only by a request carrying the name page's own header
app.MapPost(SinglePageApp.WithdrawRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read) =>
{
    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Results.Content(
            "<p class=\"pass-refused\" data-refused=\"header\">nothing was taken out: the request did not come from the queue screen</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden);
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    if (!DateTimeOffset.TryParseExact(form?["askedAt"].FirstOrDefault() ?? string.Empty, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var askedAt))
    {
        return Results.Content(
            "<p class=\"pass-refused\" data-refused=\"instant\">nothing was taken out: no request was named</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status400BadRequest);
    }

    var taken = await read.WithdrawAsync(ticker, askedAt);

    return Results.Content(
        $"<p class=\"pass-withdrawn\" data-withdrawn=\"{(taken.Written ? "true" : "false")}\">{System.Net.WebUtility.HtmlEncode(taken.Line)}</p>",
        "text/html; charset=utf-8",
        statusCode: taken.Written ? StatusCodes.Status200OK : StatusCodes.Status409Conflict);
});

// The queue page's Write now press: one outstanding report started at once, ahead of the queue, by the drain
// writing that request alone. Refused without the page's own header and for a stock holding no request
// nobody has started. Inside a peak window it is refused, with the window's end and the price's multiple,
// unless the press says the operator confirmed the peak price, and then the drain writes it at that price.
// The press writes nothing: the drain claims and settles the request as it claims any other.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
// see: A pass is started only by a request carrying the name page's own header
app.MapPost(SinglePageApp.WriteNowRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read, IClock clock, IDrainLauncher launcher) =>
{
    static IResult Said(string state, string line, int status) =>
        Results.Content(
            $"<p class=\"pass-now\" data-now=\"{state}\">{System.Net.WebUtility.HtmlEncode(line)}</p>",
            "text/html; charset=utf-8",
            statusCode: status);

    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Said("header", "Nothing was started: the request did not come from the queue screen.", StatusCodes.Status403Forbidden);
    }

    var named = ticker.ToUpperInvariant();

    if (!(await read.QueueAsync()).Any(row => row.Ticker == named && row.State == ResearchRequests.Outstanding))
    {
        return Said("state", $"Nothing was started: {named} has no request nobody has started, so there is nothing to write now.", StatusCodes.Status409Conflict);
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
    var peak = QueueTimes.Peak(QueuePrices(builder.Configuration), clock.UtcNow);

    if (peak is not null && !string.Equals(form?["confirm"].FirstOrDefault(), SinglePageApp.WriteNowAtPeak, StringComparison.Ordinal))
    {
        return Said(
            "peak",
            $"Nothing was started: the research model is at its peak price, {QueueTimes.Times(peak.Multiple)} its off-peak price, until {DateWords.At(peak.Ends)}, and writing {named} now needs that price confirmed.",
            StatusCodes.Status409Conflict);
    }

    var started = launcher.StartNow(named, peak is not null);

    return Said(started.Started ? "started" : "not-started", started.Line, started.Started ? StatusCodes.Status202Accepted : StatusCodes.Status409Conflict);
});

// The off-peak run as it stands now, which the open queue page asks for every few seconds. It is no screen, so no drawing of it is
// ever kept: it reads the run's own log and the queue's states.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
OffPeakPanel OffPeakNow(IReadOnlyList<RequestRow> rows, StoreLocation store, IClock clock)
{
    var prices = QueuePrices(builder.Configuration);

    return OffPeakScreen.Read(
        OffPeakLog.Newest(store.DataRoot),
        clock.UtcNow,
        clock.SessionZone,
        QueueTimes.Peak(prices, clock.UtcNow),
        NightLock.Holder(store.DataRoot),
        rows.Any(row => row.State == ResearchRequests.Writing),
        OffPeakRun.NextAt(prices, clock.UtcNow),
        RunningWork.Held(store.DataRoot).Any(work => work.Verb == WorkerDrainLauncher.RunTheJudge[0]));
}

app.MapGet(SinglePageApp.OffPeakRoute, async (ReadApi read, StoreLocation store, IClock clock) =>
    Results.Content(SinglePageApp.OffPeakRegion(OffPeakNow(await read.QueueAsync(), store, clock)), "text/html; charset=utf-8"));

// The press starting the off-peak run. Refused without the page's own header, while one is going, while a night runs and inside a
// peak window; otherwise the worker's verb is started as a process of its own.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
// see: A pass is started only by a request carrying the name page's own header
app.MapPost(SinglePageApp.OffPeakStartRoute, async (HttpRequest request, ReadApi read, StoreLocation store, IClock clock, IDrainLauncher launcher) =>
{
    static IResult Said(string state, string line, int status) =>
        Results.Content(
            $"<p class=\"pass-now\" data-off-peak-said=\"{state}\">{System.Net.WebUtility.HtmlEncode(line)}</p>",
            "text/html; charset=utf-8",
            statusCode: status);

    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Said("header", "Nothing was started: the request did not come from the queue screen.", StatusCodes.Status403Forbidden);
    }

    var panel = OffPeakNow(await read.QueueAsync(), store, clock);

    if (!panel.CanStart)
    {
        return Said(
            panel.Going ? "going" : "wait",
            "Nothing was started. " + (panel.Going ? "An off-peak run is going already." : panel.Wait),
            StatusCodes.Status409Conflict);
    }

    var started = launcher.StartTheOffPeakRun();

    return Said(started.Started ? "started" : "not-started", started.Line, started.Started ? StatusCodes.Status202Accepted : StatusCodes.Status409Conflict);
});

// The queue with each request's time, as the queue page states them and tonight's rows read
// them, worked out once for both.
async Task<(IReadOnlyList<RequestRow> Rows, IReadOnlyList<RequestTime> Times, PassEstimate Estimate)> QueueRead(ReadApi read, IClock clock)
{
    var rows = await read.QueueAsync();
    var estimate = QueueTimes.Estimate(await read.FinishedPassesAsync());

    return (
        rows,
        QueueTimes.For(
            rows,
            await read.PassStartsAsync(rows.Where(row => row.State == ResearchRequests.Writing)),
            estimate,
            QueuePrices(builder.Configuration),
            clock.UtcNow,
            OffPeakLog.Newest(app.Services.GetRequiredService<StoreLocation>().DataRoot)),
        estimate);
}

// The peak windows the queue page states, read from the profile the research job uses and
// never its key, or none where the prices cannot be read, which the page says rather than
// refusing to draw the queue.
static EquityBrief.Core.Providers.ResearchPricing? QueuePricing(IConfiguration configuration) =>
    Profile(configuration, EquityBrief.Core.Providers.ModelProfiles.ResearchJob)?.Pricing;

// The windows the drain waits out, the job's profile's and each its sections name, read as the
// drain reads them, or none where they cannot be read.
static IReadOnlyList<EquityBrief.Core.Providers.ResearchPricing> QueuePrices(IConfiguration configuration)
{
    try
    {
        return EquityBrief.Core.Providers.ModelProfiles.PricesFor(
            key => configuration[key],
            key => configuration.GetSection(key).GetChildren().Select(child => child.Value),
            EquityBrief.Core.Providers.ModelProfiles.ResearchJob);
    }
    catch (InvalidOperationException)
    {
        return [];
    }
}

// A paid job's profile as configuration names it, without its key, or none where the job
// names no profile or one that cannot be read.
static EquityBrief.Core.Providers.ModelProfile? Profile(IConfiguration configuration, string job)
{
    try
    {
        return EquityBrief.Core.Providers.ModelProfiles.Describe(
            key => configuration[key],
            key => configuration.GetSection(key).GetChildren().Select(child => child.Value),
            job);
    }
    catch (InvalidOperationException)
    {
        return null;
    }
}

// Which lane would write a report, read off configuration at the press rather than
// chosen per request, so a queue drained a day later writes under the lane the press
// meant. The local lane is drawn and refused until the two lanes' reports have been
// compared, so a setting naming it is not honoured and the paid lane is what a request
// carries.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
static string Lane(IConfiguration configuration)
{
    var asked = configuration["EquityBrief:Research:Lane"];

    // The lanes a press may be written under. The local lane is drawn beside this one and
    // is not among them, so a setting naming it is read and not honoured rather than
    // silently taken: a request carries the lane that would write it, and nothing writes
    // the local lane's sections on their own until the two have been compared.
    string[] offered = [SinglePageApp.PaidLane];

    return Array.Exists(offered, lane => string.Equals(lane, asked, StringComparison.Ordinal))
        ? asked!
        : SinglePageApp.PaidLane;
}

// Where research stands against the caps now, which is what a name page states a
// pause from. The month's rows to this instant, judged by the rule the spend cap
// refuses a call by, with no call in hand.
static async Task<SpendVerdict> SpendNow(ReadApi read, SpendCaps caps, IClock clock)
{
    var now = clock.UtcNow;

    return NameScreen.Spend(await read.SpentRowsAsync(SpendLedger.MonthStart(now), now.AddSeconds(1)), caps, now);
}

// A night's spend rows, over its UTC month to the end of its UTC day.
static async Task<IReadOnlyList<SpentRow>> SpentOn(ReadApi read, DateOnly night)
{
    var (from, to) = TonightScreen.SpendWindow(night);

    return await read.SpentRowsAsync(from, to);
}

// Each pick's card on a page with the chart of what is behind it, the index's stored readings read once and each family's
// learned score once.
// see: A pick's card and a stock's page draw what is behind it by heading, its percentiles always and its push where the score passed
static async Task<IReadOnlyList<FamilyCardView>> WithBehindAsync(ReadApi read, IReadOnlyList<FamilyCardView> cards, UniverseChoice universe, DateOnly night)
{
    if (!cards.Any(card => card.Picks.Any(pick => pick.Card is not null)))
    {
        return cards;
    }

    var readings = await read.LedgerReadingsAsync(universe.Code, night);
    var drawn = new List<FamilyCardView>();

    foreach (var card in cards)
    {
        var (model, passed, unread) = card.Picks.Any(pick => pick.Card is not null) ? await read.RidgeScoreAsync(universe.Code, card.Family, night) : (null, false, null);

        drawn.Add(card with
        {
            Picks = [.. card.Picks.Select(pick => pick.Card is { } decision ? pick with { Card = decision with { Behind = BehindScreen.Of(pick.Row.Ticker, universe.Name, readings, model, passed, unread) } } : pick)],
        });
    }

    return drawn;
}

// Every name's next report on or after a night in one read, which the sessions to it are counted to on the Watch list
// and on Tonight's card of the stocks one gate short, as the universe's column counts them.
static async Task<IReadOnlyDictionary<string, DateOnly>> NextReportsAsync(ReadApi read, DateOnly night) =>
    (await read.NextReportsAsync(night)).ToDictionary(row => row.Ticker, row => row.EventDate, StringComparer.Ordinal);

// Each card with its own rows close to a buy point and the numbers its rows draw in place of sentences, for each stock a
// chosen variant picks or that stands close to a buy point: on the S&P 500, whose family results are handed in, off the
// stored answer holding them, the swing filter's for the pullback and the night's result for the breakout and the
// drift; and otherwise a family's own reading off the stock's setup of the family the ledger stored on the night, a
// drift's, where its index's window is handed in, off the one stored on its report day within that window, and every
// other off its ledger readings on the night, each read once and each number they do not hold saying why.
// see: A pick's card and a stock's page draw what is behind it by heading, its percentiles always and its push where the score passed
// see: A member that missed exactly one gate and no exclusion is drawn close to a buy point nearest first, and recommends nothing
static async Task<IReadOnlyList<FamilyCardView>> WithNumbersAsync(ReadApi read, IReadOnlyList<FamilyCardView> cards, UniverseChoice universe, DateOnly night, IReadOnlyList<CloseToBuyCell>? close = null, IReadOnlyList<FamilyResultRow>? results = null, int? driftWindow = null)
{
    var drawn = cards.Select(card =>
    {
        var own = (close ?? []).Where(row => row.Family == card.Family).ToArray();

        return (Card: card, Own: own, Tickers: own.Select(row => row.Ticker).Concat((card.RuleChoice?.Picks ?? []).Select(pick => pick.Ticker)).Distinct(StringComparer.Ordinal).ToArray());
    }).ToArray();
    var readings = await read.LedgerReadingsAsync(universe.Code, night);
    var setups = await read.NightSetupReadingsAsync(universe.Code, night);
    var reportDays = driftWindow is null
        ? null
        : await read.NewestSetupsAsync(universe.Code, EquityBrief.Core.Families.DriftRule.Name, night, [.. drawn.Where(one => one.Card.Family == EquityBrief.Core.Families.DriftRule.Name).SelectMany(one => one.Tickers).Distinct(StringComparer.Ordinal)]);
    var swing = results is null ? new Dictionary<string, string>(StringComparer.Ordinal) : await read.SwingGatesAsync(night);
    var answers = (results ?? []).GroupBy(result => (result.Family, result.Ticker)).ToDictionary(group => group.Key, group => group.First().Gates);

    IReadOnlyList<EquityBrief.Core.Filter.Gate>? AnswerOf(string family, string ticker) =>
        family == EquityBrief.Core.Families.SetupFamilies.Pullback && swing.TryGetValue(ticker, out var filtered)
            ? EquityBrief.Core.Families.FamilyRule.GatesOf(filtered)
            : answers.TryGetValue((family, ticker), out var stored) ? EquityBrief.Core.Families.FamilyRule.GatesOf(stored) : null;

    IReadOnlyList<double?>? SetupOf(string family, string ticker) =>
        family == EquityBrief.Core.Families.DriftRule.Name && driftWindow is { } window
            ? reportDays!.TryGetValue(ticker, out var newest) ? EquityBrief.Core.Cards.CardNumbers.AtReportDay(newest.Session, newest.Readings, night, window) : null
            : setups.GetValueOrDefault((family, ticker));

    return
    [
        .. drawn.Select(one => one.Card with
        {
            Close = one.Own,
            Numbers = one.Tickers.ToDictionary(
                ticker => ticker,
                ticker => EquityBrief.Core.Cards.CardNumbers.Cells(one.Card.Family, AnswerOf(one.Card.Family, ticker), SetupOf(one.Card.Family, ticker), readings.GetValueOrDefault(ticker)),
                StringComparer.Ordinal),
        }),
    ];
}

// From 22.4 a stock's brief read on its chart page, its inputs each read as the full page or the decision card reads them:
// each setup's answer and pick of the night on the stock's index and whether the heavyweights' book holds it, the card of
// the rule listing it, its levels plan and the trade step's reading of it on the S&P 500, the account, its reported
// quarters' readings, its six-month return's place among its index's members off the ledger's readings of the night, and
// its next report after the night.
// see: The chart page opens on a brief read written by code from stored figures, and no rule reads it
// From 22.17 the read-only copy's brief names no setup a stock is a step short of, since that names the step and its reading.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
static async Task<BriefView> BriefAsync(ReadApi read, StoreLocation store, string ticker, string? indexCode, DateOnly night, UniverseRow? member, IReadOnlyList<IndicatorRow> indicators, ReportView report, IReadOnlyList<ReactionRow> reactions, IReadOnlyList<DecisionCardRow> cards, FundamentalScoreRow? score = null, bool sized = true, bool copying = false)
{
    var large = indexCode == Universes.Large.Code;
    var planned = await read.PlanLadderAsync(ticker, night);
    var tooShort = planned is { ShortNote: not null } or { ShortWhy: not null };
    var saved = sized ? EquityBrief.Core.Cards.AccountFile.Read(store.DataRoot) : null;
    var gate = large ? await read.GateResultAsync(ticker, night) : null;
    IReadOnlyList<BriefStanding> standing = [];
    IReadOnlyDictionary<string, IReadOnlyList<double?>>? readings = null;
    DateOnly? fundamentalsHeldThrough = null;
    BriefHeld? heldDip = null;
    BriefHeld? heldIndex = null;
    CardContext? sizing = null;

    if (indexCode is { } index)
    {
        bool held;

        // From the 23.10 correction of 2026-11-13 a live rule's trade under a plan buying at a price held as its plan made it.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        var plannedHere = await read.PlannedTradesAsync(index, night);

        // A pick the account never bought holds no stock.
        // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
        var takenHere = await read.OrderStatusesAsync(index, night, saved ?? EquityBrief.Core.Cards.AccountSettings.Example);

        // What a picked stock's card sizes it on: its order as its rule's account placed it, and what that account was worth that night.
        // see: Every page gives an order the shares its strategy's own account buys
        if (sized && cards.Count > 0 && Universes.ByCode(index) is { } sizedIn)
        {
            sizing = CardContext.None with { Held = (index, takenHere), Accounts = await read.RuleAccountsAsync(sizedIn, night, saved ?? EquityBrief.Core.Cards.AccountSettings.Example, yours: true) };
        }

        // From the 22.1 correction of 2026-11-11 the short-term dip's open trade the stock is held on, on any index, with the
        // card its listing night stored and the exit its dial read that night.
        // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
        if (PicksScreen.HeldDip(PicksScreen.TakenOnly(PlanScreen.DipRows(await read.DipTradesAsync(index, night), plannedHere), takenHere), ticker, night) is { } dipTrade
            && (await CardsOfTheName(read, ticker, dipTrade.Listed)).FirstOrDefault(card => card.Family == EquityBrief.Core.Families.DipRule.Name && card.Index == index) is { } dipCard)
        {
            heldDip = PlanScreen.Held(
                new BriefHeld(
                    EquityBrief.Core.Families.DipRule.Name,
                    dipCard,
                    await read.DipNightAsync(index, dipTrade.Listed) is { } dipListedNight ? TonightScreen.SettingOf(dipListedNight).Setting.ExitLevel : null,
                    dipTrade.Listed,
                    dipTrade.Fill),
                ticker,
                plannedHere);
        }

        // The open trade of the S&P 400's or 600's own pullback, breakout or drift the stock is held on, with the card its
        // listing night stored.
        if (!large
            && PicksScreen.HeldIndexTrade(PicksScreen.TakenOnly(PlanScreen.SwingRows(await read.IndexTradesAsync(index, night), plannedHere), takenHere), ticker, night) is { } indexTrade
            && (await CardsOfTheName(read, ticker, indexTrade.Listed)).FirstOrDefault(card => card.Family == indexTrade.Family && card.Index == index) is { } indexCard)
        {
            heldIndex = PlanScreen.Held(new BriefHeld(indexTrade.Family, indexCard, null, indexTrade.Listed, indexTrade.Fill), ticker, plannedHere);
        }

        if (large)
        {
            held = TonightScreen.OpenHoldings(await read.HeavyweightHoldingsAsync(night)).Contains(ticker, StringComparer.Ordinal);
        }
        else
        {
            var heavyweightRule = await read.IndexNightAsync(index, night) is { } indexNight
                ? TonightScreen.IndexLiveRule(index, EquityBrief.Core.Families.HeavyweightRule.Name, await read.RegisteredCandidatesAsync(), indexNight)
                : null;
            var book = heavyweightRule is null ? await read.IndexHoldingsAsync(index, night) : await read.IndexRuleHoldingsAsync(heavyweightRule, night);

            held = book.Any(row => row.Ticker == ticker && row.EndedOn is null);
        }

        var improvingRule = await read.ImprovingCardRuleAsync(index, night);
        var qualityRule = await read.QualityCardRuleAsync(index, night);
        var improvingTrades = await read.ImprovingTradesAsync(index, night, improvingRule);

        // From the 22.13 correction of 2026-11-01 the last session the Fundamentals family's open trade in the stock can be
        // held to at its rule's own sessions.
        if (improvingTrades.FirstOrDefault(trade => trade.Ticker == ticker && trade.EndReason == EquityBrief.Core.Families.ImprovingRule.Open) is { } kept)
        {
            fundamentalsHeldThrough = BriefScreen.FundamentalsHeldThrough(
                night,
                kept.BoughtOn,
                TonightScreen.SettingOf((await read.ImprovingNightAsync(index, night, improvingRule))?.Settings).Sessions);
        }

        standing = BriefScreen.Standing(new BriefAnswers(
            ticker,
            large,
            gate,
            large ? await read.FamilyResultsAsync(night) : [],
            large ? await read.FamilyPicksAsync(night) : [],
            await read.IndexResultsAsync(index, night),
            await read.IndexPicksAsync(index, night),
            await read.DipResultsAsync(index, night),
            await read.DipPicksAsync(index, night),
            held,
            await read.ImprovingResultsAsync(index, night, improvingRule),
            improvingTrades,
            await read.QualityNightAsync(index, night, qualityRule) is null ? null : await read.QualityHoldingsAsync(index, night, night, qualityRule),
            heldDip is not null,
            heldIndex?.Family)
        {
            StillToBuy = takenHere.WaitingOfBooks.Any(order => order.Ticker == ticker) ? BookOrders.StillToBuyIn(ticker, takenHere, await read.NewsAfterAsync(night)) : new Dictionary<string, StillToBuy>(),
        });
        readings = await read.LedgerReadingsAsync(index, night);
    }

    BriefListed? listed = null;

    if (standing.FirstOrDefault(one => one.State == BriefStates.Listed) is { } onTheList)
    {
        int? exitLevel = onTheList.Family == EquityBrief.Core.Families.DipRule.Name && indexCode is { } dipIndex && await read.DipNightAsync(dipIndex, night) is { } dipNight
            ? TonightScreen.SettingOf(dipNight).Setting.ExitLevel
            : null;

        listed = new BriefListed(onTheList.Family, cards.FirstOrDefault(card => card.Family == onTheList.Family && card.Index == indexCode), exitLevel);
    }

    var halfYearAt = EquityBrief.Core.Ledger.LedgerReadings.IndexOf("return_half_year");
    var halfYear = readings is not null && readings.TryGetValue(ticker, out var own)
        ? EquityBrief.Core.Ledger.LedgerHeadings.Percentile(own[halfYearAt], [.. readings.Values.Select(one => one[halfYearAt])])
        : null;
    var fundamental = await read.FundamentalReadingAsync(ticker);
    var booked = standing.FirstOrDefault(one => one.State == BriefStates.Bought) is { } bought ? cards.FirstOrDefault(card => card.Family == bought.Family && card.Index == indexCode) : null;

    return BriefScreen.Of(new BriefInputs(
        ticker,
        Universes.ByCode(indexCode ?? string.Empty)?.Name,
        night,
        member,
        indicators.GroupBy(row => row.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.OrderBy(row => row.SessionDate).Last().Value, StringComparer.Ordinal),
        fundamental is null ? null : report.Stated is { } stated ? NameScreen.DrawnDates(EquityBrief.Core.Quarters.Readings.FromJson(fundamental.Readings), stated) : EquityBrief.Core.Quarters.Readings.FromJson(fundamental.Readings),
        halfYear,
        report.Analysts,
        listed,
        large || tooShort ? NameScreen.PlanRows(planned) : [],
        large || tooShort,
        sized ? saved ?? EquityBrief.Core.Cards.AccountSettings.Example : null,
        copying ? [.. standing.Where(one => one.State is not BriefStates.Short)] : standing,
        await read.NextReportAsync(ticker, night),
        [.. reactions.Select(row => row.MovePct)],
        report.Insiders,
        gate?.LadderRewardToRisk,
        score,
        fundamentalsHeldThrough,
        sized && saved is null,
        planned?.ShortWhy,
        await read.NewestReportAsync(ticker, night),
        listed is null ? new[] { heldDip, heldIndex }.OfType<BriefHeld>().MaxBy(held => held.Listed) : null)
    {
        Booked = booked,
        Fundamentals = RuleRegister.FundamentalsSettingOn(indexCode ?? Universes.Large.Code, night, await read.RegisteredCandidatesAsync()),
        Money = sizing is not null && (listed is null ? booked : listed.Card) is { } picked ? CardScreen.View(picked, sizing).Money : null,
    });
}

// A heavyweights card with its standing tonight, read off tonight's closes once: each holding's and each sector fund's
// close tonight, a look-back before and at the last rebalance, and, where the book reads a sector's members' mean, every
// member's of the index with its sector.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
static async Task<HeavyweightCardView> WithStandingAsync(
    ReadApi read,
    HeavyweightCardView card,
    UniverseChoice universe,
    DateOnly night,
    IReadOnlyDictionary<string, double?> growth,
    bool fundReturn,
    Func<string, string?> reason,
    bool designB = false)
{
    var largeFunds = universe != Universes.Large;
    var funds = await read.FundStandingClosesAsync([.. EquityBrief.Core.Families.GicsSectors.Funds.Values], night, card.LookBack, card.LastRebalance);
    var held = card.Holdings.Select(holding => holding.Ticker).ToArray();
    var sectors = fundReturn || designB ? new Dictionary<string, string?>(StringComparer.Ordinal) : await read.MemberSectorsAsync(universe.Code, night);
    var stocks = await read.StockStandingClosesAsync([.. held.Concat(sectors.Keys).Distinct(StringComparer.Ordinal)], night, card.LookBack, card.LastRebalance);

    double? SectorReturn(string sector) =>
        fundReturn
            ? EquityBrief.Core.Families.GicsSectors.Funds.TryGetValue(sector, out var fund) && funds.TryGetValue(fund, out var closes) ? TonightScreen.ReturnOf(closes) : null
            : EquityBrief.Core.Families.HeavyweightStandings.MembersMean(sectors.Where(member => member.Value == sector).Select(member => stocks.TryGetValue(member.Key, out var closes) ? TonightScreen.ReturnOf(closes) : null));

    var standing = TonightScreen.WithStanding(card, night, stocks, funds, growth, SectorReturn, reason, designB, largeFunds);

    // Each holding's standing is worked from its closes and average as stored, and its close drawn as it traded that night.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    var traded = await read.TradedThenAsync(night);

    HeavyweightHoldingCell AsTraded(HeavyweightHoldingCell holding) =>
        traded.TryGetValue(holding.Ticker, out var then)
            ? holding with { Close = holding.Close is { } close ? then.Price(close) : null, Average200 = holding.Average200 is { } average ? then.Figure(average) : null }
            : holding;

    return standing with
    {
        Holdings = [.. standing.Holdings.Select(AsTraded)],
        CarriedPast = await read.HeavyweightsCarriedPastAsync(universe.Code, night) ? night : null,
    };
}

// Each open holding's growth carried to the night, the newest buy of a stock taking it.
static IReadOnlyDictionary<string, double?> Growths(IEnumerable<(string Ticker, DateOnly EnteredOn, double? Growth)> open) =>
    open.GroupBy(holding => holding.Ticker, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.MaxBy(holding => holding.EnteredOn).Growth, StringComparer.Ordinal);

// What the cards a page draws are handed beyond the night's rows: the operator's taken trades, what the page's index's accounts
// made of each order by the newest night, and the card's presses, which a page the operator reads draws and an export and the
// read-only copy never do.
static async Task<CardContext> CardContextAsync(ReadApi read, bool copying, EquityBrief.Core.Cards.AccountSettings settings, string? index) =>
    copying
        ? CardContext.None with { OpenFloor = await read.OpenFloorAsync(), LongRecords = await read.SetupRecordsAsync(), Register = await read.RegisteredCandidatesAsync() }
        : new(await read.OpenTakenTradesAsync(), await read.TakenTradesAsync(), Pressable: true, await read.TakenRecordsAsync(), OpenFloor: await read.OpenFloorAsync())
        {
            LongRecords = await read.SetupRecordsAsync(),
            Reviews = await read.PickReviewsAsync(),
            Became = index is { } within && await read.NewestNightAsync() is { } newest ? (within, await read.OrderStatusesAsync(within, newest, settings)) : null,
            Odds = await read.PlanOddsAsync(),
            Register = await read.RegisteredCandidatesAsync(),
        };

// How a night went, the one view the Run page's headline and tonight's notice are both handed, read off the
// night's run log rows and the night holding the lock, if one does.
// see: A night's state is read off its own run log rows and its tries, and the pages that state it read that one state
static NightView NightFrom(IReadOnlyList<RunStageRow> log, DateOnly night, IClock clock, StoreLocation store) =>
    RunScreen.Night(log, night, clock.UtcNow, EquityBrief.Core.Providers.RetryPolicy.Standard.Deadline, NightLock.Holder(store.DataRoot), RefusalOf(night, clock, store));

// The reason the night's script refused the night of a session before any worker existed, read off the file
// it left under the data root where that refusal fell on the session's own evening, and none otherwise.
// see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
static string? RefusalOf(DateOnly night, IClock clock, StoreLocation store) =>
    EquityBrief.Core.Configuration.NightBuild.Refusal(store.DataRoot) is { } refusal && clock.SessionDateAt(refusal.At) == night
        ? refusal.Reason
        : null;

// The session tonight's notice is about: the date the page was asked for, and with none the session the clock
// is in where the exchange trades it, whose night may not have drawn its list yet, and otherwise the night the
// page draws.
static DateOnly NoticeSession(string? asked, DateOnly drawn, IClock clock)
{
    if (asked is { Length: > 0 })
    {
        return drawn;
    }

    var now = clock.SessionDateAt(clock.UtcNow);

    return Traded(now) && now >= drawn ? now : drawn;
}

// The run log of each of the seven nights up to a night that the store holds an evening for, oldest first,
// which the Run page's research region counts over.
static async Task<IReadOnlyList<(DateOnly Night, IReadOnlyList<RunStageRow> Log)>> WeekOf(ReadApi read, DateOnly night)
{
    var week = new List<(DateOnly, IReadOnlyList<RunStageRow>)>();

    foreach (var held in (await read.NightsAsync()).Where(one => one <= night).OrderDescending().Take(7).Order())
    {
        week.Add((held, await read.RunLogAsync(held)));
    }

    return week;
}

// Every research pass's cost as the run page's table counts it, and the first and last of the seven newest nights the store
// holds an evening for, which that table reads by default; none where the store holds no night.
// see: The report page states its research passes' cost over the seven nights the run page counts and the most any pass cost, each with its scope
static async Task<(IReadOnlyList<PassCost> Passes, DateOnly From, DateOnly Through)?> PassCostsAsync(ReadApi read)
{
    var week = (await read.NightsAsync()).OrderDescending().Take(7).ToArray();

    return week.Length == 0 ? null : (RunScreen.PassCosts(await read.ReportRowsAsync(), read.ModelProfiles), week.Min(), week.Max());
}

// The phase report the harness last wrote, read as text and handed to the
// projection rather than opened by it, so nothing on the read surface reaches
// the filesystem for a store it does not own. A machine with no report says so
// rather than showing four zeros.
//
// Two screens read it since 5.8: section 15.10 gives the harness a region of its
// own on the run page, and section 15.7 states the verdict in tonight's header.
// One function rather than one per route, so the two cannot come to disagree
// about which file is the report.
static string? PhaseReport(WebApplicationBuilder builder, string? checkout)
{
    var path = PhaseReportFile(builder, checkout);

    return File.Exists(path) ? File.ReadAllText(path) : null;
}

static string PhaseReportFile(WebApplicationBuilder builder, string? checkout) =>
    builder.Configuration["EquityBrief:PhaseReport"]
        ?? Path.Combine(checkout ?? builder.Environment.ContentRootPath, "artifacts", "phase-report.json");

// Whether the exchange traded on a day, for tonight's notice, and a day the closure table
// cannot place is one it did not, rather than a page that fails to draw for a night nobody
// asked about.
static bool Traded(DateOnly day)
{
    try
    {
        return EquityBrief.Core.Bars.ExchangeClosures.IsSession(day);
    }
    catch (InvalidOperationException)
    {
        return false;
    }
}

// Tonight's list, section 15.7, read here and composed by the app.
//
// `/screens/tonight` resolves to the newest night the listings hold and
// `/screens/tonight/<date>` to an earlier one, which is the pair 15.3's routes
// name. From 22.16 `/screens/home` is Home, drawn from the newest night by the same reads Tonight is drawn from.
// see: Home is the landing page for a reader new to investing, drawn by code from the newest night's figures in plain words
// Tonight draws the rules alone, with one box in its row saying how many the AI stock picker picked on the index on the night, which
// presses to them. The read-only copy, which holds no page of the picker's, draws none.
// see: The AI stock picker has a menu of its own, and Tonight and Paper trading show the rules alone
// see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
app.MapGet("/screens/tonight/{night?}", async (string? night, HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock, StoreLocation store, StripQuotes stripQuotes) =>
{
    var screen = await TonightScreenAsync(night, request, read, marks, page, caps, clock, store, stripQuotes, false);
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());

    if (screen is not Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult drawn)
    {
        return screen;
    }

    return Results.Content(SinglePageApp.WithPickerBox(drawn.ResponseContent ?? string.Empty, copying ? string.Empty : await PickerBoxAsync(read, within, night)), drawn.ContentType);
});

// The AI stock picker's box on Plans for the night the page draws. On the newest night, the morning the picker failed for it, the
// failure in place of its count; and once it has stored the night's picks on the index, those and the open they are for, whatever a
// later run of the night came to. An earlier night says what it picked that night.
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
// see: An earlier night's Plans says how many the AI stock picker picked that night and never that it has yet to pick
async Task<string> PickerBoxAsync(ReadApi read, UniverseChoice within, string? night)
{
    var (runs, picks, newestNight) = (await read.JudgeRunsAsync(), await read.JudgePicksAsync(), await read.NewestNightAsync());

    if (DateOnly.TryParseExact(night, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var past) && past < newestNight)
    {
        return SinglePageApp.PickerNightBox(PickedOn(runs, picks, within.Code, past), past, within);
    }

    var stored = newestNight is { } latest && runs.Any(run => run.Index == within.Code && ReadApi.HasPicked(run, latest));

    return !stored && await read.PickerFailedAsync() is not null
        ? SinglePageApp.PickerNotRunBox(MarkRenderer.StatusRowAddress(SinglePageApp.RunRoute, StatusScreen.PickerKey), within)
        : SinglePageApp.PickerTonightBox(PickedTonight(runs, picks, within.Code, newestNight), (await read.PickerOpenAsync(within.Code))?.Open, within);
}

// How many the AI stock picker picked on an index on an earlier night, off the newest run of the version running that night;
// none where it did not pick that night.
static int? PickedOn(IReadOnlyList<JudgeRunRow> runs, IReadOnlyList<JudgePickRow> picks, string index, DateOnly night) =>
    runs.Where(run => !run.Replayed && run.Index == index && run.Session == night && run.Standing is null or "running").MaxBy(run => run.RunId, StringComparer.Ordinal) is { } ran
        ? picks.Count(pick => pick.RunId == ran.RunId && pick.InQuarter)
        : null;

// How many the AI stock picker picked on an index on the newest night: the picks of the newest run of the index's running
// version where that run is of the newest night, none where it has not run, and no count where its newest run is of an
// earlier night, since it picks the night's stocks once the store's copy ends.
// see: The AI stock picker's tonight line is drawn only once it has picked the page's night, and says it has not picked yet before
static int? PickedTonight(IReadOnlyList<JudgeRunRow> runs, IReadOnlyList<JudgePickRow> picks, string index, DateOnly? night) =>
    runs.Where(run => !run.Replayed && run.Index == index && run.Standing is null or "running").MaxBy(run => run.Session) is { } newest
        ? night is { } tonight && newest.Session < tonight ? null : picks.Count(pick => pick.RunId == newest.RunId && pick.InQuarter)
        : 0;
app.MapGet("/screens/home/{night?}", (string? night, HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, SpendCaps caps, IClock clock, StoreLocation store, StripQuotes stripQuotes) =>
    TonightScreenAsync(night, request, read, marks, page, caps, clock, store, stripQuotes, true));

async Task<IResult> TonightScreenAsync(
    string? night,
    HttpRequest request,
    ReadApi read,
    MarkRenderer marks,
    SinglePageApp page,
    SpendCaps caps,
    IClock clock,
    StoreLocation store,
    StripQuotes stripQuotes,
    bool home)
{
    var index = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";

    var asOf = night is { Length: > 0 }
        ? DateOnly.ParseExact(night, "yyyy-MM-dd", CultureInfo.InvariantCulture)
        : await read.NewestNightAsync();

    if (asOf is not { } dated)
    {
        return Results.Content(
            "<p class=\"degraded\" data-night=\"none\">no night has been recorded yet</p>",
            "text/html; charset=utf-8");
    }

    // The notice at the top, from the same view the Run page's headline is handed, for the night the page
    // was asked for or with none for the night the clock is in, whose list may not be drawn yet.
    // see: A night's state is read off its own run log rows and its tries, and the pages that state it read that one state
    var about = NoticeSession(night, dated, clock);
    var aboutNight = NightFrom(await read.RunLogAsync(about), about, clock, store);
    var notice = page.NightNotice(marks, aboutNight);

    // A page of cards says when its own night finished beside what ran, and draws the notice of a night in any other state.
    var finished = aboutNight.State == NightStates.Finished && aboutNight.Session == dated ? aboutNight.LastWritten : null;
    var overCards = finished is null ? notice : string.Empty;

    // A night not yet run draws no notice, and the date line says when it starts.
    // see: The date line names tonight's night by the start the most of the newest seven nights share
    var due = SinglePageApp.NightDue(aboutNight, EquityBrief.Core.Time.NightTime.Usual(await read.NightRunIdsAsync()), clock.SessionZone);

    // The index the page reads, chosen under Universe and kept in the link, the S&P 500 where it names none.
    // see: Every page reads one index at a time chosen under Universe, and every figure names its index
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var selector = Cards.Universe(reading, await read.MembersByIndexAsync(dated), night is { Length: > 0 } ? SinglePageApp.NightRoute + night : SinglePageApp.TonightRoute);

    // From 21.13 the market strip atop the page on every index: the night's closes, and on the newest night while the
    // regular session is open Yahoo's quotes, asked at most once every five minutes.
    // see: The market strip draws each market's close and its change on the day from the night's store, and Yahoo's delayed quote in the session
    var (quoted, quotedAt) = !copying && await read.NewestNightAsync() == dated ? await stripQuotes.AskAsync(clock.UtcNow, clock.SessionZone) : (null, null);
    var strip = SinglePageApp.MarketsBox(await MarketStripScreen.DrawAsync(read, marks, dated, quoted, quotedAt));

    // The live alarm's flag on each family of the index chosen, as its newest period stands, drawn on the newest night.
    // see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running
    if (night is not { Length: > 0 })
    {
        var alarm = SinglePageApp.LoopAlarmNotice(reading, await read.LoopFlagsAsync(reading.Code));

        notice += alarm;
        overCards += alarm;
    }

    if (reading != Universes.Large)
    {
        var indexNight = await read.IndexNightAsync(reading.Code, dated);
        var indexHeld = await read.IndexNightsAsync(reading.Code);

        if (indexNight is null)
        {
            if (home)
            {
                return await HomeAsync(read, page, marks, store, reading, dated, aboutNight, null, [], null, new Dictionary<string, UniverseCell>(StringComparer.Ordinal), (_, _) => null, beforeStrategies: indexHeld.Count > 0 && dated < indexHeld.Min());
            }

            return Results.Content(
                notice + strip + page.IndexTonightRegion(marks, dated, reading, selector, indexHeld, null, [], null, due: due),
                "text/html; charset=utf-8");
        }

        var members = await read.IndexMembersAsync(reading.Code, dated);
        var indexResults = await read.IndexResultsAsync(reading.Code, dated);
        var (indexQueued, indexTimes, _) = await QueueRead(read, clock);
        // Each card with its family's recorded sweep answers on the index, each line kept at the freeze made on its answer
        // and gone with the family's next freeze or its next passing sweep, a frozen family's card live with its rule's
        // words and the figures of the sweep its freeze followed; the register and the answers read as of the instant the
        // night read the register at where a night run again read it later.
        // see: No family on any index is set aside or hidden by a test result without the operator's word
        // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
        var indexAsOf = TonightScreen.ReadAsOf(indexNight, dated);
        var indexAnswers = await read.SweepAnswersAsync(reading.Code, indexAsOf);
        var indexRegister = await read.RegisteredCandidatesAsync();
        var indexAccounts = await RuleAccountsAsync(read, reading, dated);
        var indexCardContext = await CardContextAsync(read, copying, StatusSettings(), reading.Code) with { NewestReports = await read.NewestReportsAsync(dated), ReportDays = await read.ReportDaysToAsync(dated), Held = (reading.Code, await read.OrderStatusesAsync(reading.Code, dated, StatusSettings())), Accounts = copying ? null : indexAccounts };
        // The short-term dip's own rows, its card drawn after every swing family's with its pick cards, funnel and numbers as
        // every family's, and its label on an earlier family's row where it gave way to that family.
        // see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades
        var indexDipNight = await read.DipNightAsync(reading.Code, dated);
        var indexDipPicks = await read.DipPicksAsync(reading.Code, dated);
        var indexDipResults = await read.DipResultsAsync(reading.Code, dated);
        var indexReadings = await read.FundamentalReadingsAsync(dated);
        var researchedRows = await read.ResearchedAsync();
        var indexPicks = await read.IndexPicksAsync(reading.Code, dated);

        // A dip pick's card words its management by the setting the dip's night ran on.
        if (indexDipNight is not null)
        {
            indexCardContext = indexCardContext with { Dip = TonightScreen.SettingOf(indexDipNight).Setting };
        }

        var queueStates = QueueTimes.States(indexQueued, indexTimes);
        // Each card drawn by the rule the link chooses for it, the provisional rule or the live rule where it names none,
        // with its funnel, its stretch line and, under the breakout card, the breakouts forming.
        // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
        var indexCards = RuleScreen.WithRules(
            CardScreen.WithCards(
                TonightScreen.WithSweepLines(
                    TonightScreen.WithIndexFreezes(
                        TonightScreen.WithDip(
                            TonightScreen.IndexCards(
                                reading,
                                indexNight,
                                indexPicks,
                                indexResults,
                                members,
                                researchedRows,
                                queueStates,
                                indexReadings,
                                await read.NewsCountsAsync(dated, indexPicks.Select(pick => pick.Ticker))),
                            TonightScreen.DipCard(reading, indexDipNight, indexDipPicks, indexDipResults, members, researchedRows, queueStates, indexReadings)),
                        reading,
                        indexRegister,
                        indexNight),
                    indexAnswers,
                    family => TonightScreen.IndexFreezesOf(reading.Code, family, indexRegister, indexNight)),
                await read.DecisionCardsAsync(reading.Code, dated),
                indexCardContext),
            reading.Name,
            false,
            dated,
            indexRegister,
            family => request.Query[RuleScreen.QueryKey(family)].FirstOrDefault(),
            await read.RuleNightsAsync(reading.Code, dated),
            [.. await read.RulePicksAsync(reading.Code, dated), .. await read.DipVersionPicksAsync(reading.Code, dated)],
            await read.FormingRowsAsync(reading.Code, dated),
            // The breakouts forming read against the breakout's own market check, as each family reads its own.
            // see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose
            TonightScreen.FamilyOpen(indexNight, indexResults, EquityBrief.Core.Families.BreakoutRule.Name),
            IndexRuleSettings.Read(indexNight.Settings),
            indexAsOf);
        // From 20.11 the stocks one gate short read off every part's answer the night stored, the market check among them,
        // and the short-term dip's beside them, which its own rows hold on a night the index families stored none.
        // see: The S&P 400's and 600's nights store every part's answer for every member, the market check its own
        var indexDipClose = TonightScreen.DipCloseAcross(indexDipResults, members);
        IReadOnlyList<EquityBrief.Web.Marks.CloseToBuyCell>? indexClose = TonightScreen.IndexCloseAcross(indexResults, members) is { } indexSwingClose
            ? TonightScreen.OfTheRunningSettings(reading.Code, dated, [.. indexSwingClose, .. indexDipClose])
            : indexDipResults.Count > 0 ? indexDipClose : null;
        var indexCloseHref = indexClose is null ? null : MarkRenderer.CloseToBuyHref(night is { Length: > 0 } ? SinglePageApp.NightRoute + night : SinglePageApp.TonightRoute, reading.Word);

        indexCards = await WithBehindAsync(read, indexCards, reading, dated);
        // A drift's numbers read off the setup the ledger stored on its report day, within the window its rule states.
        var indexSettings = IndexRuleSettings.Read(indexNight.Settings);
        var (liveDrift, _) = RuleRegister.Accounts(EquityBrief.Core.Families.DriftRule.Name, false, reading.Name, indexRegister, dated, indexSettings, indexAsOf);
        indexCards = await WithNumbersAsync(read, indexCards, reading, dated, indexClose, driftWindow: TonightScreen.DriftWindow(liveDrift, indexSettings));
        indexCards = TonightScreen.WithDipChips(TonightScreen.WithDipLabels(indexCards, indexDipPicks), indexDipNight, reading.Code);
        // From 22.3 the dip's card where a frozen rule drew its night, with the line every frozen card draws.
        // see: Each index's dip is frozen at the setting its sweep would run with the neighbours meeting the floors and the market variant as versions
        indexCards = TonightScreen.WithDipFreeze(indexCards, reading.Code, indexRegister, indexAnswers, indexDipNight, indexAsOf);

        // Each setup's record so far as Paper trading counts it, its finished trades against what a verdict needs.
        indexCards = WithRecords(indexCards, await PaperProgressAsync(read, reading, dated));

        // The fundamentals-first family's card, passes and trades are drawn no more, its rule running out of sight, and the
        // cards left are numbered in the page's order.
        // see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight
        var shownCards = indexCards.Where(card => card.Family != EquityBrief.Core.Families.FundamentalsRule.Name).ToArray();

        indexCards = [.. shownCards.Select((card, at) => card with { Place = at + 1, Of = shownCards.Length })];
        indexResults = [.. indexResults.Where(result => result.Family != EquityBrief.Core.Families.FundamentalsRule.Name)];
        indexClose = indexClose is null ? null : [.. indexClose.Where(cell => cell.Family != EquityBrief.Core.Families.FundamentalsRule.Name)];

        // The trades its accounts bought, a pick one never bought in no count of open or ended trades.
        // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
        var indexTrades = PicksScreen.TakenOnly([.. (await read.IndexTradesAsync(reading.Code, dated)).Where(trade => trade.Family != EquityBrief.Core.Families.FundamentalsRule.Name), .. await read.DipTradesAsync(reading.Code, dated)], await read.OrderStatusesAsync(reading.Code, dated, StatusSettings()));
        var indexOpen = indexTrades.Count(trade => trade.Listed < dated && trade.EndedOn is null);

        // The heavyweights' card drawn from the index's own book, or from its live rule's book where a freeze stands and the
        // night kept it.
        // see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step
        var heavyweightRule = TonightScreen.IndexLiveRule(reading.Code, EquityBrief.Core.Families.HeavyweightRule.Name, indexRegister, indexNight);
        var boughtCards = await read.BoughtCardsAsync(reading.Code, dated);
        var bookRows = heavyweightRule is null ? await read.IndexHoldingsAsync(reading.Code, dated) : await read.IndexRuleHoldingsAsync(heavyweightRule, dated);
        var readsBefore = await read.PulledBeforeTheYearAsync(dated);
        var heavyweightCard = heavyweightRule is null
            ? TonightScreen.IndexHeavyweights(
                reading,
                indexNight,
                bookRows,
                await read.IndexLastRebalanceAsync(reading.Code, dated),
                await read.IndexHoldingClosesAsync(reading.Code, dated),
                members,
                readsBefore)
            : TonightScreen.WithIndexHeavyweightFreeze(
                TonightScreen.IndexHeavyweights(
                    reading,
                    indexNight,
                    bookRows,
                    await read.IndexRuleLastRebalanceAsync(heavyweightRule, dated),
                    await read.IndexRuleHoldingClosesAsync(heavyweightRule, dated),
                    members,
                    readsBefore),
                reading,
                indexRegister,
                indexNight,
                readsBefore);

        // The card's selector, as the S&P 500's: the provisional or live rule first and each registered variant after
        // it, a chosen variant's own book drawn under the band.
        // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
        var (indexHeavyweightChoice, indexHeavyweightVariant) = RuleScreen.Heavyweights(
            reading.Name,
            false,
            dated,
            indexRegister,
            request.Query[RuleScreen.QueryKey(EquityBrief.Core.Families.HeavyweightRule.Name)].FirstOrDefault(),
            heavyweightCard.Rule,
            await read.SixSettingsAsync(reading.Code),
            IndexRuleSettings.Read(indexNight.Settings),
            indexAsOf);
        var liveHoldings = heavyweightCard.Holdings.Select(holding => holding.Ticker).ToArray();

        if (indexHeavyweightVariant is { } chosenBook)
        {
            bookRows = await read.IndexRuleHoldingsAsync(chosenBook, dated);
            heavyweightCard = TonightScreen.IndexHeavyweights(
                reading,
                indexNight,
                bookRows,
                await read.IndexRuleLastRebalanceAsync(chosenBook, dated),
                await read.IndexRuleHoldingClosesAsync(chosenBook, dated),
                members,
                readsBefore);
        }

        heavyweightCard = heavyweightCard with
        {
            RuleChoice = indexHeavyweightVariant is null
                ? indexHeavyweightChoice
                : indexHeavyweightChoice with { Share = RuleScreen.ShareOf(heavyweightRule is not null, liveHoldings, [.. heavyweightCard.Holdings.Select(holding => holding.Ticker)]) },
        };

        // The live book's stocks as its account holds them, a variant's own book being on paper alone and read by no morning's news.
        // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
        var indexNews = await read.NewsAfterAsync(dated);

        if (indexHeavyweightVariant is null)
        {
            heavyweightCard = BookOrders.WithNews(heavyweightCard, await read.OrderStatusesAsync(reading.Code, dated, StatusSettings()), indexNews);
        }

        // The book's standing tonight, its sectors read over the index's own members' mean, an empty sector saying the book
        // stores no reading of it, and a design (b) book reading no lead of its own.
        heavyweightCard = await WithStandingAsync(
            read,
            heavyweightCard,
            reading,
            dated,
            Growths(bookRows.Where(holding => holding.EndedOn is null).Select(holding => (holding.Ticker, holding.EnteredOn, holding.Growth))),
            false,
            _ => TonightScreen.StoresNoSectorReading,
            RuleRegister.DesignB(indexHeavyweightVariant ?? heavyweightRule, indexRegister)) with
        {
            // How the book sells, read as each pick's own card reads it.
            // see: One function states how an account sells and every page states an exit by it
            Sales = indexHeavyweightVariant is null ? RuleRegister.HeavyweightSalesOn(reading.Code, dated, indexRegister) : RuleRegister.HeavyweightSales(indexHeavyweightVariant, indexRegister),
        };

        // On the operator's ruling of 2026-11-16 the live book's own exit beside it, a record only.
        // see: Each book's own exit is walked beside its live book as a record on its card, and registers no version and draws no pick
        if (heavyweightRule is not null && indexHeavyweightVariant is null && OwnExitCards.IndexHeavyweightLive(indexRegister, heavyweightRule) is { } heavyweightLive)
        {
            heavyweightCard = heavyweightCard with
            {
                OwnExit = await OwnExitCards.HeavyweightsAsync(read, reading.Code, heavyweightRule, heavyweightLive.Since, dated, heavyweightLive.SoldOnLeading, heavyweightLive.SoldUnderAverage),
            };
        }

        var indexCells = UniverseScreen.Rows(await read.UniverseAsync(reading.Code, dated)).ToDictionary(cell => cell.Ticker, StringComparer.Ordinal);
        var indexLine = TonightScreen.IndexLine(reading, indexNight, indexCards, indexResults, indexOpen, indexClose) with
        {
            CloseHref = indexCloseHref,
            Groups = indexNews.On((await PaperAccountsAsync(read, reading, dated, null)).Groups),
            FirstLive = TradeGroups.FirstLiveByFamily(await read.RegisteredCandidatesAsync(), reading.Code),
            // The members a setup passed, the dip's among them, as its buy points are among the line's.
            Passed = TonightScreen.PassedWithDip(indexResults.Where(result => result.Passed).Select(result => result.Ticker), indexDipResults),
            Dip = indexDipNight is null ? null : TonightScreen.DipSettingWords(indexDipNight),
            DipOpen = indexDipNight?.MarketOpen ?? false,
        };

        if (home)
        {
            var indexGates = indexResults.Concat(indexDipResults).GroupBy(result => (result.Family, result.Ticker)).ToDictionary(group => group.Key, group => group.First().Gates);

            var high = indexSettings.Breakout.GetValueOrDefault("high") is { } sessions && int.TryParse(sessions, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : (int?)null;

            return await HomeAsync(read, page, marks, store, reading, dated, aboutNight, indexLine, indexCards, await ImprovingCardAsync(read, reading.Code, dated, indexCells), indexCells, (family, ticker) => indexGates.GetValueOrDefault((family, ticker)), indexNight.Breadth, high, heavyweightCard, await QualityCardAsync(read, reading.Code, dated, indexCells), indexCardContext.Odds);
        }

        // From the operator's order of 2026-11-26 the strip beneath the tiles, each waiting order's plan read off the card the night
        // it was placed stored, the plan the address names and the setup the link opens.
        // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
        var indexMoves = await read.TypicalMovesAsync(dated);
        var indexExtras = new SinglePageApp.TonightExtras(strip, await PlacedCardsAsync(read, reading.Code, dated, indexLine.Groups, indexCardContext), request.Query["plan"].FirstOrDefault(), request.Query[SinglePageApp.HomeSetupKey].FirstOrDefault())
        {
            Watching = (await read.WatchedAsync()).Count,
            Finished = finished,
            Asked = PlansAskedOf(request, dated, await read.NewestNightAsync()),
            Accounts = indexAccounts,
            OddsOf = buy => indexCardContext.Odds.For(reading.Code, dated, buy),
            TypicalOf = ticker => indexMoves.TryGetValue(ticker, out var move) ? move : null,
            OnTest = copying ? [] : await read.OnTestAsync(reading.Code, dated),
            HeldOf = await HeldOfAsync(read, reading.Code, dated),
            PlacedOn = await PlacedOnAsync(read, reading.Code, dated),
            NewsOf = indexNews.Of,
            WaitingCash = await WaitingCashAsync(read, reading, dated),
        };

        return Results.Content(
            overCards + page.IndexTonightRegion(
                marks,
                dated,
                reading,
                selector,
                indexHeld,
                indexLine,
                indexCards,
                CardScreen.WithCards(
                    TonightScreen.WithSweepLine(
                        heavyweightCard,
                        indexAnswers,
                        TonightScreen.IndexFreezesOf(reading.Code, EquityBrief.Core.Families.HeavyweightRule.Name, indexRegister, indexNight)),
                    boughtCards,
                    indexCardContext),
                indexNight.Fault is null ? null : TonightScreen.NotComputed(reading),
                due,
                request.Query["name"].FirstOrDefault(),
                indexClose is null ? null : TonightScreen.IndexCloseToBuy(indexClose, await NextReportsAsync(read, dated), dated),
                request.Query[MarkRenderer.CloseToBuyKey].FirstOrDefault() == MarkRenderer.CloseToBuyOpen,
                quality: await QualityCardAsync(read, reading.Code, dated, indexCells),
                improving: await ImprovingCardAsync(read, reading.Code, dated, indexCells),
                longRecords: indexCardContext.LongRecords,
                extras: indexExtras),
            "text/html; charset=utf-8");
    }

    // The record starts on the swing filter's first night, and an evening before it is not drawn.
    // see: The dated screens open from the swing filter's first night, and no evening before it is drawn
    var first = await read.FirstFilterNightAsync();
    var held = (await read.NightsAsync()).Where(one => first is not { } from || one >= from).ToArray();

    if (home && ((first is { } begins && dated < begins) || (await read.ListingsAsync(dated)).Count == 0))
    {
        return await HomeAsync(read, page, marks, store, reading, dated, aboutNight, null, [], null, new Dictionary<string, UniverseCell>(StringComparer.Ordinal), (_, _) => null, beforeStrategies: first is { } started && dated < started);
    }

    if (first is { } start && dated < start)
    {
        return Results.Content(
            notice + strip + SinglePageApp.BeforeTheRecord(dated, start, SinglePageApp.PlansEntry, SinglePageApp.NightRoute, SinglePageApp.TonightRoute, held),
            "text/html; charset=utf-8");
    }

    var listings = await read.ListingsAsync(dated);

    // Section 18's banner. A night the store has no listings for shows the data
    // date it does have rather than a list built from older bars.
    if (listings.Count == 0)
    {
        return Results.Content(
            notice + strip + page.StaleBanner(dated, await read.NewestNightAsync()),
            "text/html; charset=utf-8");
    }

    // The index on the night shown, so a name on that night's list has the close
    // that night stored even after it has left.
    var universe = await read.UniverseAsync(index, dated);

    // The plan's reward to risk the ordering breaks ties on is read off the
    // night shown's own listing rows, which kept the plan as it stood that night,
    // so an earlier night is ordered by its own plans and not by the newest. The
    // close each row shows comes from the night's own bar, beside the session
    // before it, because a close from one session and a change computed from
    // another is one row saying two things.
    //
    // The three the row states beside the name, the close and the reasons. The
    // distance mark takes the universe screen's own cell, so tonight's list and
    // the universe table draw one shape from one set of numbers; the day change
    // needs the session before the night, which is a second read rather than a
    // column on any row.
    var cells = UniverseScreen.Rows(universe).ToDictionary(cell => cell.Ticker, StringComparer.Ordinal);

    // The rule the night's list was drawn by, and on a night the swing filter drew it, each member's gates,
    // which order the list and say why each row is on it.
    // see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it
    var rule = await read.ListRuleAsync(dated);
    var gates = rule == ListRules.Filter ? await read.GateResultsAsync(dated) : null;
    var market = await read.MarketReadingAsync(dated);

    // The names whose stored series is suspect, which a row says beside the name.
    var closes = await read.ClosesToTheNightAsync(dated);
    var suspects = await read.SuspectSeriesAsync();
    var researched = await read.ResearchedAsync();
    var readings = await read.FundamentalReadingsAsync(dated);

    // On a night the families drew the page's list, its rows are drawn from their picks below, so the listing's rows read no
    // stories.
    var onThePage = gates is null ? null : await read.FamilyNightAsync(dated);
    var listed = TonightScreen.Rows(
        dated,
        listings,
        cells,
        closes,
        suspects,
        researched,
        gates,
        readings,
        news: onThePage is null ? await read.NewsCountsAsync(dated, listings.Select(listing => listing.Ticker)) : null);

    // Every trade the live list recommended up to the night, which "Still open" reads and the list's rows
    // are marked from where one repeats a trade still open.
    // see: A stock holds one open trade on each rule's list, and it is free the night after its trade ends
    IReadOnlyList<PickRow> picks = gates is null ? [] : await read.PicksAsync(dated);

    listed = TonightScreen.MarkedAsRepeats(dated, listed, picks);

    // On a night the families drew the page's list, the rows are the stocks the page lists, in its order,
    // and the list is drawn as a card a family.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    IReadOnlyList<FamilyPickRow> familyPicks = onThePage is null ? [] : await read.FamilyPicksAsync(dated);

    if (onThePage is not null)
    {
        listed = TonightScreen.ListedByFamilies(
            dated,
            familyPicks,
            listings,
            cells,
            closes,
            suspects,
            researched,
            gates,
            readings,
            await read.NewsCountsAsync(dated, familyPicks.Select(pick => pick.Ticker)));
    }

    // The members one gate short, on a night the swing filter listed, each measured against the settings of
    // the version its result was stored under, and a missed trigger against the firings its own results show.
    // see: A member that missed exactly one gate and no exclusion is drawn close to a buy point nearest first, and recommends nothing
    IReadOnlyList<EquityBrief.Web.Marks.ListingCell>? near = null;

    if (gates is not null)
    {
        var settings = new Dictionary<string, EquityBrief.Core.Filter.FilterSettings>(StringComparer.Ordinal);

        foreach (var version in gates.Where(CloseScreen.MissedOne).Select(gate => gate.Version).Distinct(StringComparer.Ordinal))
        {
            settings[version] = await FilterSettingsOf(read, version);
        }

        var fired = new Dictionary<string, int?>(StringComparer.Ordinal);

        foreach (var gate in gates.Where(gate => CloseScreen.MissedOne(gate) && !gate.Trigger))
        {
            fired[gate.Ticker] = EquityBrief.Core.Filter.NearMiss.FiredSessionsBefore(await read.TriggerEventsAsync(gate.Ticker, dated));
        }

        near = TonightScreen.Close(
            dated,
            listings,
            cells,
            closes,
            gates,
            version => settings.TryGetValue(version, out var held) ? held : EquityBrief.Core.Filter.FilterSettings.Proposed,
            fired,
            suspects,
            researched,
            readings);
    }

    // What the queue holds for each listed name, from the times the queue page states, so a
    // row and the selected name say a report is queued or being written and when.
    // see: The queue page states when each request will be written in New York's time alone
    var (queued, times, _) = await QueueRead(read, clock);
    var states = QueueTimes.States(queued, times);
    IReadOnlyList<EquityBrief.Web.Marks.ListingCell> rows = [.. listed.Select(row => states.TryGetValue(row.Ticker, out var state) ? row with { Queue = state } : row)];
    IReadOnlyList<EquityBrief.Web.Marks.ListingCell>? nearRows = near is null ? null : [.. near.Select(row => states.TryGetValue(row.Ticker, out var state) ? row with { Queue = state } : row)];

    // The record beside each reason and the evening's own totals, which are
    // 15.7's two halves that need a reason to have a history. The record is
    // over every night the store holds rather than over this one, for the
    // reason the run page states: it is a property of the reason and not of the
    // evening.
    var records = await read.ReasonRecordsAsync();

    // On a night the families drew: each family's card, the shared list of stocks a single gate short under
    // any setup, and the line the page opens them on.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    var ruleView = TonightScreen.RuleView(rule, gates, market);
    var familyResults = onThePage is null ? [] : await read.FamilyResultsAsync(dated);
    var pullbackSettings = gates?.FirstOrDefault() is { } stored ? await FilterSettingsOf(read, stored.Version) : null;
    // Each card with the line its family's recorded sweep answers draw, read against its freezes and its live rule as of
    // the night.
    // see: No family on any index is set aside or hidden by a test result without the operator's word
    var register = await read.RegisteredCandidatesAsync();
    var answers = await read.SweepAnswersAsync(reading.Code, TonightScreen.PastTheNight(dated));
    // Each pick with the card the night stored for it, opened in place beneath its row.
    // see: A pick's card advises on the trade and removes no pick, and code computes every figure on it
    var ruleAccounts = await RuleAccountsAsync(read, reading, dated);
    var cardContext = await CardContextAsync(read, copying, StatusSettings(), reading.Code) with { NewestReports = await read.NewestReportsAsync(dated), ReportDays = await read.ReportDaysToAsync(dated), Held = (reading.Code, await read.OrderStatusesAsync(reading.Code, dated, StatusSettings())), Accounts = copying ? null : ruleAccounts };
    // Each card drawn by the rule the link chooses for it, the live rule where it names none, with its funnel, its
    // stretch line and, under a breakout card, the breakouts forming.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    var cards = onThePage is null || gates is null
        ? null
        : RuleScreen.WithRules(
            CardScreen.WithCards(
                TonightScreen.WithSweepLines(
                    TonightScreen.Families(dated, onThePage, familyPicks, rows, gates, register, ruleView, familyResults, pullbackSettings, await read.LoopSettingsAsync(reading.Code)),
                    answers,
                    family => TonightScreen.FreezesOf(family, register, dated)),
                await read.DecisionCardsAsync(reading.Code, dated),
                cardContext),
            reading.Name,
            true,
            dated,
            register,
            family => request.Query[RuleScreen.QueryKey(family)].FirstOrDefault(),
            await read.RuleNightsAsync(reading.Code, dated),
            await read.RulePicksAsync(reading.Code, dated),
            await read.FormingRowsAsync(reading.Code, dated),
            ruleView.MarketOpen,
            qualifiers: await read.VersionQualifiersAsync(reading.Code, dated));

    // The fundamentals-first family, which the index families' step reads on the S&P 500 under its own rows, draws no card
    // and counts no pass on the page, its rule running out of sight.
    // see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight
    IReadOnlyList<IndexResultRow> largeIndexResults = [];

    // The short-term dip's card after every swing family's, read from its own rows on the S&P 500 with its pick cards and
    // funnel as every family's, and its label on an earlier family's row where it gave way to that family.
    // see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades
    var dipNight = await read.DipNightAsync(reading.Code, dated);
    var dipPicks = await read.DipPicksAsync(reading.Code, dated);
    var dipResults = await read.DipResultsAsync(reading.Code, dated);
    var dipMembers = await read.IndexMembersAsync(reading.Code, dated);

    if (cards is not null && dipNight is not null && TonightScreen.DipCard(reading, dipNight, dipPicks, dipResults, dipMembers, researched, states, await read.FundamentalReadingsAsync(dated)) is { } dipCard)
    {
        // The register and the answers read as of the instant the night read the register at where a night run again
        // read it later, as the S&P 400's and 600's cards read them.
        // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
        var dipAsOf = TonightScreen.ReadAsOf(await read.IndexNightAsync(reading.Code, dated), dated);

        // A dip pick's card words its management by the setting the dip's night ran on.
        var dips = RuleScreen.WithRules(
            CardScreen.WithCards([dipCard], await read.DecisionCardsAsync(reading.Code, dated), cardContext with { Dip = TonightScreen.SettingOf(dipNight).Setting }),
            reading.Name,
            false,
            dated,
            register,
            family => request.Query[RuleScreen.QueryKey(family)].FirstOrDefault(),
            await read.RuleNightsAsync(reading.Code, dated),
            [.. await read.RulePicksAsync(reading.Code, dated), .. await read.DipVersionPicksAsync(reading.Code, dated)],
            await read.FormingRowsAsync(reading.Code, dated),
            dipNight.MarketOpen,
            asOf: dipAsOf);

        // From 22.3 the dip's card where a frozen rule drew its night, with the line every frozen card draws.
        // see: Each index's dip is frozen at the setting its sweep would run with the neighbours meeting the floors and the market variant as versions
        cards = TonightScreen.WithDip(cards, TonightScreen.WithDipFreeze(TonightScreen.WithDipChips(dips, dipNight, reading.Code), reading.Code, register, await read.SweepAnswersAsync(reading.Code, dipAsOf), dipNight, dipAsOf)[0]);
    }

    IReadOnlyList<EquityBrief.Web.Marks.CloseToBuyCell>? closeAcross = cards is null ? null : TonightScreen.CloseAcross(onThePage!, nearRows, familyResults, cells) is { } swingClose ? TonightScreen.OfTheRunningSettings(reading.Code, dated, [.. swingClose, .. TonightScreen.DipCloseAcross(dipResults, dipMembers)]) : null;

    if (cards is not null)
    {
        cards = await WithBehindAsync(read, cards, reading, dated);
        cards = await WithNumbersAsync(read, cards, reading, dated, closeAcross, familyResults);
        cards = TonightScreen.WithDipLabels(cards, dipPicks);

        // Each setup's record so far as Paper trading counts it, its finished trades against what a verdict needs.
        cards = WithRecords(cards, await PaperProgressAsync(read, reading, dated));
    }

    // A plan and its bands as the night shown stored them, drawn against that night's close.
    async Task<string> PlanOf(string ticker)
    {
        var member = universe.FirstOrDefault(row => row.Ticker == ticker);

        return NameScreen.PlanRegion(
            page,
            marks,
            ticker,
            await read.LadderAsync(ticker, dated),
            member?.Close ?? 0m,
            await read.LevelsAsync(ticker, dated),
            member?.TypicalMove,
            member?.Close is not null);
    }

    // On a night the families drew the list, every buy point folds its pick's card beneath its row, the one the hash names
    // open, and no row is selected where it names none; from the 22.6 correction of 2026-10-25 the card draws the stock's
    // entry and exit plan beneath its setup's own, the plan the night shown stored against that night's close. On a night
    // before them, whichever row the reader selected, and the first row where they selected none: section 15.7's region
    // is for whichever row is selected, and a row of either list can be selected.
    // see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
    var asked = request.Query["name"].FirstOrDefault();
    var pointed = cards is null ? [] : cards.SelectMany(card => card.Picks).Select(pick => pick.Row.Ticker).Distinct(StringComparer.Ordinal).ToArray();
    var opened = asked is { } named && pointed.Contains(named, StringComparer.Ordinal) ? named : null;
    var selection = cards is null ? TonightScreen.Selected(rows, asked, nearRows) : null;
    var selected = selection is { } chosen ? await PlanOf(chosen.Ticker) : string.Empty;
    var plans = new Dictionary<string, string>(StringComparer.Ordinal);
    var bandsOf = new Dictionary<string, IReadOnlyList<EquityBrief.Core.Cards.FlagBand>>(StringComparer.Ordinal);

    foreach (var ticker in pointed)
    {
        var (family, pick) = cards!.SelectMany(card => card.Picks.Select(one => (card.Family, Pick: one))).First(one => one.Pick.Row.Ticker == ticker);

        // The stop its trade sells below is the one of the plan its card draws, which a night's list does not hold.
        // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
        bandsOf[ticker] = NameScreen.FlagBands(await read.LevelsAsync(ticker, dated));
        plans[ticker] = NameScreen.EntryAndExitPlan(marks, ticker, await read.PlanLadderAsync(ticker, dated), universe.FirstOrDefault(row => row.Ticker == ticker)?.Close, MarkRenderer.SetupOf(pick.Card?.PlanFamily ?? family), pick.Card is { } own ? own.Stop : pick.Stop, bandsOf[ticker], trades: pick.Card is not { Unplaced: true });
    }

    // Each pick's card with its plan's flags, read off the night's bands of its stock.
    // see: A plan's arithmetic is flagged beside it as information and changes nothing the plan does
    cards = cards is null ? null : [.. cards.Select(card => card with { Picks = [.. card.Picks.Select(pick => pick with { Card = NameScreen.WithPlanFlags(pick.Card, bandsOf.GetValueOrDefault(pick.Row.Ticker) ?? []) })] })];

    // The sector heavyweights' card, drawn after the swing families' on a night they drew the page, whatever the
    // market check read.
    // see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none
    // The card drawn by the rule its selector chooses, a registered variant's own book under the band where one is.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    var (heavyweightChoice, heavyweightVariant) = RuleScreen.Heavyweights(
        reading.Name,
        true,
        dated,
        register,
        request.Query[RuleScreen.QueryKey(EquityBrief.Core.Families.HeavyweightRule.Name)].FirstOrDefault(),
        RuleWords.Heavyweights(EquityBrief.Core.Families.HeavyweightRule.Live, dated));
    var heavyweightHoldings = await read.HeavyweightHoldingsAsync(dated, heavyweightVariant);
    var heavyweightRead = await read.HeavyweightReadAsync(dated, heavyweightVariant);
    var heavyweightSettings = RuleRegister.HeavyweightSettingsOf(heavyweightVariant, register) ?? EquityBrief.Core.Families.HeavyweightRule.Live;
    var heavyweights = cards is null
        ? null
        : CardScreen.WithCards(
            TonightScreen.WithSweepLine(
                TonightScreen.Heavyweights(dated, heavyweightHoldings, heavyweightRead, await read.HeavyweightClosesAsync(dated, heavyweightVariant), cells, register, await read.PulledBeforeTheYearAsync(dated)),
                answers,
                TonightScreen.FreezesOf(EquityBrief.Core.Families.HeavyweightRule.Name, register, dated)) with
            {
                RuleChoice = heavyweightVariant is null
                    ? heavyweightChoice
                    : heavyweightChoice with
                    {
                        Share = RuleScreen.ShareOf(
                            true,
                            TonightScreen.OpenHoldings(await read.HeavyweightHoldingsAsync(dated, null)),
                            TonightScreen.OpenHoldings(heavyweightHoldings)),
                    },
            },
            heavyweightVariant is null ? await read.BoughtCardsAsync(reading.Code, dated) : [],
            cardContext);

    // The night's trades as their accounts took them, a pick one never bought in no count of open or ended trades, and what the next
    // morning's news says of each order.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    var taken = await read.OrderStatusesAsync(reading.Code, dated, StatusSettings());
    var largeNews = await read.NewsAfterAsync(dated);

    if (heavyweights is not null)
    {
        // The live book's stocks as its account holds them, a variant's own book being on paper alone and read by no morning's news.
        // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
        if (heavyweightVariant is null)
        {
            heavyweights = BookOrders.WithNews(heavyweights, taken, largeNews);
        }

        heavyweights = await WithStandingAsync(
            read,
            heavyweights,
            reading,
            dated,
            Growths(heavyweightHoldings.Where(holding => holding.EndedOn is null).Select(holding => (holding.Ticker, holding.EnteredOn, holding.Growth))),
            heavyweightSettings.FundReturn,
            sector => TonightScreen.EmptySectorReason(sector, heavyweightRead, heavyweightSettings.FundReturn, heavyweightSettings.HighBeta, heavyweightSettings.LookBack, heavyweightHoldings, heavyweights.NextRebalance, heavyweights.NeverBought)) with { Sales = RuleRegister.HeavyweightSales(heavyweightVariant, register) };

        // On the operator's ruling of 2026-11-16 the live book's own exit beside it, a record only.
        // see: Each book's own exit is walked beside its live book as a record on its card, and registers no version and draws no pick
        if (heavyweightVariant is null)
        {
            heavyweights = heavyweights with
            {
                OwnExit = await OwnExitCards.HeavyweightsAsync(read, reading.Code, null, heavyweights.LiveSince, dated, heavyweightSettings.SoldOnLeading, heavyweightSettings.SoldUnderAverage),
            };
        }
    }

    var takenCells = PickCells.AsTaken(PicksScreen.Cells(picks, dated), taken);
    var takenDips = PicksScreen.TakenOnly(await read.DipTradesAsync(reading.Code, dated), taken);
    var line = cards is null
        ? null
        : TonightScreen.Line(
            ruleView,
            cards,
            closeAcross!.Count,
            // A trade listed on the night itself is one of its buy points; the open trades are the earlier ones, the
            // short-term dip's among them.
            takenCells.Count(trade => trade.Night < dated && trade.Status == EquityBrief.Web.Marks.PickStatus.Open && trade.RepeatOf is null)
                + takenDips.Count(trade => trade.Listed < dated && trade.EndedOn is null),
            // The members a setup passed: the swing filter's passes, which are the pullback's, every other family's, the
            // fundamentals-first family's under the index families' own rows, and the short-term dip's.
            TonightScreen.PassedWithDip(
                gates!.Where(gate => gate.Passed).Select(gate => gate.Ticker)
                    .Concat(familyResults.Where(result => result.Passed).Select(result => result.Ticker))
                    .Concat(largeIndexResults.Where(result => result.Passed).Select(result => result.Ticker)),
                dipResults),
            universe.Count,
            TonightScreen.LargeChecks(ruleView, familyResults)) with
        {
            Dip = dipNight is null ? null : TonightScreen.DipSettingWords(dipNight),
            DipOpen = dipNight?.MarketOpen ?? false,
        };

    // From 19.8 the stocks one gate short across every setup in one card, open where the link keeps it open, its presses
    // and its Universe link on the newest night alone, as a stock's page for an earlier night offers no press.
    // see: A member that missed exactly one gate and no exclusion is drawn close to a buy point nearest first, and recommends nothing
    var watchedNames = await read.WatchedAsync();
    var closeToBuy = closeAcross is null
        ? null
        : TonightScreen.CloseToBuy(
            closeAcross,
            UniverseScreen.Rows(universe, null, await NextReportsAsync(read, dated), dated).ToDictionary(cell => cell.Ticker, StringComparer.Ordinal),
            watchedNames.Select(row => row.Ticker).ToHashSet(StringComparer.Ordinal));

    if (home)
    {
        var homeGates = new Dictionary<(string Family, string Ticker), string?>();

        foreach (var result in familyResults)
        {
            homeGates.TryAdd((result.Family, result.Ticker), result.Gates);
        }

        foreach (var result in largeIndexResults.Concat(dipResults))
        {
            homeGates.TryAdd((result.Family, result.Ticker), result.Gates);
        }

        return await HomeAsync(read, page, marks, store, reading, dated, aboutNight, line, cards ?? [], cards is null ? null : await ImprovingCardAsync(read, reading.Code, dated, cells), cells, (family, ticker) => homeGates.GetValueOrDefault((family, ticker)), heavyweights: heavyweights, quality: cards is null ? null : await QualityCardAsync(read, reading.Code, dated, cells), odds: cardContext.Odds, beforeStrategies: line is null, earlyShare: market?.Breadth);
    }

    // From the operator's order of 2026-11-26, on a night the families drew the page, the strip beneath the tiles and each
    // waiting order's plan read off the card the night it was placed stored.
    // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
    var largeGroups = line is null ? null : largeNews.On((await PaperAccountsAsync(read, reading, dated, null)).Groups);
    var largeMoves = await read.TypicalMovesAsync(dated);
    var largeExtras = cards is null || line is null
        ? null
        : new SinglePageApp.TonightExtras(strip, await PlacedCardsAsync(read, reading.Code, dated, largeGroups, cardContext), request.Query["plan"].FirstOrDefault(), request.Query[SinglePageApp.HomeSetupKey].FirstOrDefault())
        {
            Finished = finished,
            Asked = PlansAskedOf(request, dated, await read.NewestNightAsync()),
            OddsOf = buy => cardContext.Odds.For(reading.Code, dated, buy),
            TypicalOf = ticker => largeMoves.TryGetValue(ticker, out var move) ? move : null,
            OnTest = copying ? [] : await read.OnTestAsync(reading.Code, dated),
            HeldOf = await HeldOfAsync(read, reading.Code, dated),
            PlacedOn = await PlacedOnAsync(read, reading.Code, dated),
            NewsOf = largeNews.Of,
            WaitingCash = await WaitingCashAsync(read, reading, dated),
            Accounts = ruleAccounts,
        };

    return Results.Content(
        (largeExtras is null ? notice + strip : overCards) + page.TonightRegion(
            marks,
            dated,
            universe.Count,
            TonightScreen.Fired(listings),
            rows,
            watchedNames.Count,
            selected,
            opened ?? selection?.Ticker,
            records,
            TonightScreen.WrittenBeforeTheCorrection(listings),
            RunScreen.Market(market),
            ruleView,
            TonightScreen.Listed(listings),
            held: held,
            close: nearRows,
            stillOpen: gates is null ? null : [.. TonightScreen.StillOpen(dated, gates, picks).Where(cell => taken.OfFamily(cell.Trade.Family, cell.Ticker, cell.Trade.Night)?.Untaken is null)],
            families: cards,
            line: line is null ? null : line with { Groups = largeGroups, FirstLive = TradeGroups.FirstLiveByFamily(await read.RegisteredCandidatesAsync(), reading.Code) },
            closeAcross: closeAcross,
            heavyweights: heavyweights,
            selector: selector,
            due: due,
            closeToBuy: closeToBuy,
            closeOpen: request.Query[MarkRenderer.CloseToBuyKey].FirstOrDefault() == MarkRenderer.CloseToBuyOpen,
            newest: await read.NewestNightAsync() == dated,
            closeHref: closeToBuy is null ? null : MarkRenderer.CloseToBuyHref(night is { Length: > 0 } ? SinglePageApp.NightRoute + night : SinglePageApp.TonightRoute, reading.Word),
            plans: plans,
            quality: cards is null ? null : await QualityCardAsync(read, reading.Code, dated, cells),
            improving: cards is null ? null : await ImprovingCardAsync(read, reading.Code, dated, cells),
            longRecords: cardContext.LongRecords,
            extras: largeExtras),
        "text/html; charset=utf-8");
}

// Each order Plans draws, still waiting, bought that day or reached that day, with the card the night it was placed stored for it,
// matched by its setup and stock, none where that night stored no card; its plan and its checks are that night's, and the close its
// price is held to is the one of the night drawn.
// see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
static async Task<IReadOnlyDictionary<string, DecisionCardView>> PlacedCardsAsync(ReadApi read, string index, DateOnly drawn, TradeGroupsView? groups, CardContext context)
{
    var placed = new Dictionary<string, DecisionCardView>(StringComparer.Ordinal);
    IReadOnlyList<WaitingOrderView> orders = groups is null ? [] : [.. groups.StillWaitingOrders, .. groups.BoughtTodayOrders, .. groups.ReachedTodayOrders];

    foreach (var night in orders.Select(order => order.Listed).Distinct())
    {
        var stored = await read.DecisionCardsAsync(index, night);

        foreach (var order in orders.Where(order => order.Listed == night))
        {
            // The night's card of the stock under the order's setup, a card of a stock met again among them where the rule
            // ordered it while another setup held it, a plain card first where the night stored both.
            if (stored.Where(row => row.Family == order.Family && row.Ticker == order.Ticker).OrderBy(row => row.HeldAgain is null ? 0 : 1).FirstOrDefault() is { } row)
            {
                placed[SinglePageApp.TonightExtras.Key(order.Family, order.Ticker, night)] = CardScreen.View(row, context).DrawnAt(drawn, order.LastClose);
            }
        }
    }

    return placed;
}

// The watch list page, section 15.16: the names the operator follows on the newest night, each drawn from
// that night's own rows whether or not the list holds it, with what the swing filter said of it.
// see: The watch list is the operator's own, up to twenty names of the index, on a page of its own
// The chart check's findings of the newest night, those new since the night before first.
// see: The chart check reads every member's chart after the bars land and asks nothing of the network, and lists what it finds the morning it appears
app.MapGet(ChartProof.Route, async (ReadApi read) => Results.Content(ChartProof.Page(await read.ChartChecksAsync()), "text/html; charset=utf-8"));

// Each page's count of trades read back off its rendered markup against the one function, an index at a time.
// see: Every count of trades names its group and one function works the four groups
app.MapGet(CountsProof.Route, async (HttpRequest request, ReadApi read, EndpointDataSource routes, StoreLocation store) =>
{
    var indexes = new List<(string, IReadOnlyList<ProofVerdict>)>();
    var night = await read.NewestNightAsync();

    // A page as its own route draws it, with no request leaving the process.
    async Task<string> Drawn(string pattern, string query)
    {
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = request.HttpContext.RequestServices };

        context.Request.Method = HttpMethods.Get;
        context.Request.QueryString = new QueryString(query);
        context.Response.Body = body;
        await routes.Endpoints.OfType<RouteEndpoint>().First(one => one.RoutePattern.RawText == pattern).RequestDelegate!(context);

        return System.Text.Encoding.UTF8.GetString(body.ToArray());
    }

    if (night is { } newest)
    {
        foreach (var universe in Universes.Offered)
        {
            var query = FormattableString.Invariant($"?{Universes.Query}={universe.Word}");
            var accounts = await PaperAccountsAsync(read, universe, newest, null);

            // Home's line counts the closed trades of the accounts' statements under the account's settings, as Home works them.
            var settings = EquityBrief.Core.Cards.AccountFile.Read(store.DataRoot) ?? EquityBrief.Core.Cards.AccountSettings.Example;
            var (closedTrades, madeMoney, _, _) = PaperScreen.ClosedTrades(await PaperAccountsAsync(read, universe, newest, settings), settings);
            var verdicts = CountsProof.Check(
                accounts.Groups!,
                await Drawn("/screens/home/{night?}", query),
                await Drawn("/screens/tonight/{night?}", query),
                await Drawn(SinglePageApp.PaperServerPattern, query),
                (closedTrades, madeMoney)).ToList();

            // The S&P 500's three swing setups, which the Run page's counts are held to.
            var register = await read.RegisteredCandidatesAsync();
            var listed = PicksScreen.Tabled(universe).Select(family => TradeGroups.Of(accounts.Sources, newest, accounts.Close, register, universe.Code, family, accounts.Sessions, accounts.Raised)).ToArray();

            if (universe == Universes.Large)
            {
                verdicts.AddRange(CountsProof.CheckRun(listed[0], await Drawn("/screens/run/{night?}", string.Empty)));
            }

            indexes.Add((universe.Name, verdicts));
        }
    }

    return Results.Content(CountsProof.Page(indexes), "text/html; charset=utf-8");
});

// From the operator's correction of 2026-11-24, item 1, every live rule's order and trade since the rules restart beside what
// Home, Tonight and Paper trading draw for it, an index at a time; as text with `format=text` for the step after each night.
// see: The reconciliation holds every live rule's order and trade to what Home, Tonight and Paper trading draw, and fails on any mismatch
app.MapGet(PicksProof.Route, async (HttpRequest request, string? format, string? fresh, ReadApi read, EndpointDataSource routes, StoreLocation store, IClock clock) =>
{
    // From the operator's order of 2026-11-25, item 3, the proof the night's step worked and kept is read as stored; worked
    // again only where none is kept or one is asked for fresh.
    var kept = Path.Combine(store.DataRoot, PicksProof.StoredFile);

    if (fresh is null && format is null && File.Exists(kept))
    {
        return Results.Content(await File.ReadAllTextAsync(kept), "text/html; charset=utf-8");
    }

    var indexes = new List<(string, IReadOnlyList<PicksProof.PickLine>, IReadOnlyList<string>)>();
    var plain = new List<(string, IReadOnlyList<PicksProof.PickLine>, IReadOnlyList<string>, IReadOnlyList<EquityBrief.Core.Paper.PicksProofLine>)>();
    var night = await read.NewestNightAsync();
    var since = EquityBrief.Core.Candidates.RuleFreezeDates.From;
    var replacedOn = EquityBrief.Core.Paper.PlanOrderWords.ReplacedOn(await read.RegisteredCandidatesAsync());

    // A page as its own route draws it, with no request leaving the process.
    async Task<string> Drawn(string pattern, string query, DateOnly? on = null, string? rule = null, string? part = null)
    {
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = request.HttpContext.RequestServices };

        context.Request.Method = HttpMethods.Get;
        context.Request.QueryString = new QueryString(query);
        context.Response.Body = body;

        if (on is { } routed)
        {
            context.Request.RouteValues["night"] = routed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (rule is not null || part is not null)
        {
            context.Request.RouteValues["part"] = part ?? SinglePageApp.RulePartName;
            context.Request.RouteValues["ruled"] = rule;
        }

        await routes.Endpoints.OfType<RouteEndpoint>().First(one => one.RoutePattern.RawText == pattern).RequestDelegate!(context);

        return System.Text.Encoding.UTF8.GetString(body.ToArray());
    }

    if (night is { } newest)
    {
        var worth = await Drawn(SinglePageApp.WorthScreen, string.Empty);

        foreach (var universe in Universes.Offered)
        {
            var query = FormattableString.Invariant($"?{Universes.Query}={universe.Word}");
            var planned = await read.PlannedTradesAsync(universe.Code, newest);
            var accounts = await PaperAccountsAsync(read, universe, newest, null);
            var sessions = accounts.Sessions ?? [];
            var nights = new Dictionary<DateOnly, string>();

            foreach (var on in sessions.Where(session => session >= since && session <= newest))
            {
                nights[on] = await Drawn("/screens/tonight/{night?}", query, on);
            }

            var waiting = new Dictionary<string, string>(StringComparer.Ordinal);

            // A list of a rule's page read over every page of it.
            async Task<string> TabRows(string family, string tabName)
            {
                var rows = new System.Text.StringBuilder();

                for (var page = 1; page < 50; page++)
                {
                    var drawn = await Drawn(SinglePageApp.PaperServerPattern, FormattableString.Invariant($"{query}&tab={tabName}&page={page}"), rule: family);
                    var from = drawn.IndexOf(FormattableString.Invariant($" data-list=\"{tabName}\""), StringComparison.Ordinal);
                    var section = from < 0 ? string.Empty : drawn[from..(new[] { " data-list=\"", " data-card=\"" }.Select(next => drawn.IndexOf(next, from + 1, StringComparison.Ordinal)).Where(next => next > 0).DefaultIfEmpty(drawn.Length).Min())];

                    rows.Append(section);

                    if (System.Text.RegularExpressions.Regex.Match(section, @"Showing \d+ to (\d+) of (\d+)") is not { Success: true } shown || int.Parse(shown.Groups[1].Value, CultureInfo.InvariantCulture) >= int.Parse(shown.Groups[2].Value, CultureInfo.InvariantCulture))
                    {
                        break;
                    }
                }

                return rows.ToString();
            }

            foreach (var family in planned.Where(row => row.Live).Select(row => row.Family).Distinct(StringComparer.Ordinal))
            {
                waiting[family] = await TabRows(family, MarkRenderer.WaitingTab);
            }

            var pages = new PicksProof.DrawnPages(
                await Drawn("/screens/home/{night?}", query),
                nights.TryGetValue(newest, out var tonight) ? tonight : await Drawn("/screens/tonight/{night?}", query),
                nights,
                waiting,
                await TabRows(SinglePageApp.FirstRule, MarkRenderer.RecentTab));
            var book = await read.OrderStatusesAsync(universe.Code, newest, StatusSettings());
            var lines = PicksProof.Check(universe.Code, newest, since, planned, sessions, replacedOn, pages, out var extras, out var plainExtras, book);

            // Every state each page marks held to the one read of each order's state as of the night.
            // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
            var states = PicksProof.States(universe.Code,
            [
                ("Home", pages.Home),
                ("Plans", pages.Plans),
                ("Paper trading's waiting tabs", string.Concat(waiting.Values)),
                ("Paper trading's last 5 trading days", pages.PaperRecent),
                (PicksProof.ReachedPage, await Drawn("/screens/reached", query)),
                ("The AI stock picker", await Drawn("/screens/judge/{night?}", query)),
            ], book);

            // Every page's figures of each strategy, and the shares of each order, held to each other.
            // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
            string[] strategies = [.. accounts.Views.Where(view => view.Head).Select(view => view.Family)];
            var own = new List<string>();

            foreach (var family in strategies)
            {
                own.Add(await Drawn(SinglePageApp.PaperServerPattern, query, rule: family));
            }

            var apart = FiguresProof.Of(universe.Code, strategies, new FiguresProof.DrawnPages(
                await Drawn(SinglePageApp.PaperServerPattern, query, part: SinglePageApp.AccountsPartName),
                own,
                pages.Home,
                worth,
                await Drawn(SinglePageApp.PaperServerPattern, query, part: SinglePageApp.OrdersPart),
                pages.Plans,
                await Drawn(SinglePageApp.PaperServerPattern, query, part: SinglePageApp.ClosedPartName),
                await Drawn("/screens/run/{night?}", query, on: newest)));

            extras = [.. extras, .. states.Select(line => line.Words), .. apart.Select(line => line.Words)];
            plainExtras = [.. plainExtras, .. states, .. apart];

            indexes.Add((universe.Name, lines, extras));
            plain.Add((universe.Code, lines, extras, plainExtras));
        }
    }

    // The proof as the worker keeps it: its night, its count and each stock's
    // line in plain words.
    // see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
    var worked = clock.UtcNow;

    return format switch
    {
        "text" => Results.Text(PicksProof.Page(indexes, text: true), "text/plain; charset=utf-8"),
        "both" => Results.Json(new { text = PicksProof.Page(indexes, text: true), html = PicksProof.Page(indexes, text: false, worked: worked), result = night is { } proved ? PicksProof.Result(proved, worked, plain).Json() : null }),
        _ => Results.Content(PicksProof.Page(indexes, text: false), "text/html; charset=utf-8"),
    };
});

app.MapGet("/screens/watch", async (ReadApi read, SinglePageApp page, MarkRenderer marks) =>
{
    var index = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";
    var watched = await read.WatchedAsync();

    if (await read.NewestNightAsync() is not { } night)
    {
        return Results.Content(page.WatchRegion(null, [], ReadApi.WatchLimit), "text/html; charset=utf-8");
    }

    var universe = await read.UniverseAsync(index, night);

    return Results.Content(
        page.WatchRegion(
            night,
            TonightScreen.Watched(
                night,
                watched,
                await read.ListingsAsync(night),
                UniverseScreen.Rows(universe, null, await NextReportsAsync(read, night), night).ToDictionary(cell => cell.Ticker, StringComparer.Ordinal),
                await read.ClosesToTheNightAsync(night),
                universe,
                await read.GateResultsAsync(night),
                await read.ResearchedAsync(),
                await read.FamilyResultsAsync(night)),
            ReadApi.WatchLimit,
            marks),
        "text/html; charset=utf-8");
});

// A name put on the watch list, or taken off it, by the operator's press. Refused without the page's own
// header, as every press is, and a name that is not a member of the index tonight, or one past the list's
// limit, is refused with the line saying why.
// see: The watch list is the operator's own, up to twenty names of the index, on a page of its own
// see: A pass is started only by a request carrying the name page's own header
app.MapPost(SinglePageApp.WatchPostRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read) =>
{
    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Results.Content(
            "<p class=\"watch-refused\" data-refused=\"header\">nothing was added: the request did not come from a page of this tool</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden);
    }

    var index = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";
    var members = (await read.UniverseAsync(index, await read.NewestNightAsync())).Select(row => row.Ticker).ToHashSet(StringComparer.Ordinal);
    var written = await read.WatchAsync(ticker, members);

    return Results.Content(
        $"<p class=\"watch-said-line\" data-written=\"{(written.Written ? "true" : "false")}\">{System.Net.WebUtility.HtmlEncode(written.Line)}</p>",
        "text/html; charset=utf-8",
        statusCode: written.Written ? StatusCodes.Status200OK : StatusCodes.Status409Conflict);
});

app.MapPost(SinglePageApp.UnwatchPostRoute + "{ticker}", async (string ticker, HttpRequest request, ReadApi read) =>
{
    if (!string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal))
    {
        return Results.Content(
            "<p class=\"watch-refused\" data-refused=\"header\">nothing was taken out: the request did not come from a page of this tool</p>",
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden);
    }

    var written = await read.UnwatchAsync(ticker);

    return Results.Content(
        $"<p class=\"watch-said-line\" data-written=\"{(written.Written ? "true" : "false")}\">{System.Net.WebUtility.HtmlEncode(written.Line)}</p>",
        "text/html; charset=utf-8",
        statusCode: written.Written ? StatusCodes.Status200OK : StatusCodes.Status409Conflict);
});

// The account's page and its press: the settings read from their own file under the data root and written whole by
// the press, never into the store, a log or the run log.
// see: The account settings live in a file of their own under the data root and in nothing the store or the logs hold
app.MapGet("/screens/account", (SinglePageApp page, StoreLocation store) =>
{
    var held = EquityBrief.Core.Cards.AccountFile.Read(store.DataRoot);

    return Results.Content(
        page.AccountRegion(held?.Size, held?.RiskPercent, held?.PositionCap, EquityBrief.Core.Cards.AccountSettings.ProposedCap),
        "text/html; charset=utf-8");
});

// Paper trading, section 15.21: every account on the index the link names, walked from the account settings by the
// core's one function as the page is read, and every figure each part draws beside the walk worked in the core with it,
// each part's choice kept in the link.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
// Each of the pages at its own route, a rule's naming the rule and, where the address does, the variant or the
// earlier revision drawn; the route naming none draws them one after another, which the pages' proofs read in one.
// see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
app.MapGet(SinglePageApp.PaperServerPattern, async (string? part, string? ruled, string? shown, HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, StoreLocation store, IClock clock) =>
{
    part = part is not null && SinglePageApp.PaperParts.Contains(part) ? part : null;
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var night = await read.NewestNightAsync();
    var held = copying ? null : EquityBrief.Core.Cards.AccountFile.Read(store.DataRoot);
    var walkedOn = held ?? EquityBrief.Core.Cards.AccountSettings.Example;
    var paper = night is { } on ? await PaperAccountsAsync(read, reading, on, walkedOn) : null;

    // The index menu at the top of the site opens the same page on the index chosen: a rule's page the same rule's, and never a
    // variant's or an earlier revision's, which are its own index's.
    var opened = part switch
    {
        SinglePageApp.OrdersPart => SinglePageApp.PaperOrdersRoute,
        SinglePageApp.RulePartName => SinglePageApp.PaperRuleRoute + (Named(ruled) ?? SinglePageApp.FirstRule),
        SinglePageApp.MinePartName => SinglePageApp.PaperMineRoute,
        SinglePageApp.ClosedPartName => SinglePageApp.PaperClosedRoute,
        _ => SinglePageApp.PaperAccountsRoute,
    };
    var selector = night is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), opened) : string.Empty;

    // A family a key names, none where it names no family; from 22.11 Quality at a fair price's among them, whose accounts
    // the page keeps after the setups', and from 22.3 the short-term dip's, whose accounts it keeps after the swing
    // families'; none for a strategy the operator stopped.
    // see: A quality rule is registered as the family on its index and kept by the family's own step alone
    // see: A dip rule is registered as the family on its index and kept by the dip's own step alone
    static string? Named(string? named) =>
        named is not null
            && (EquityBrief.Core.Candidates.StoppedStrategies.Running(EquityBrief.Core.Families.SetupFamilies.PageOrder).Contains(named) || named is EquityBrief.Core.Families.QualityRule.Name or EquityBrief.Core.Families.ImprovingRule.Name)
            ? named
            : null;

    string? Family(string key) => Named(request.Query[key].FirstOrDefault());

    var link = new PaperLink(
        reading.Word,
        Family(PaperLink.FamilyKey),
        request.Query[PaperLink.BoughtKey].FirstOrDefault() == PaperLink.ClosedValue,
        Family(PaperLink.ShowKey),
        Family(PaperLink.VariantsKey),
        Named(ruled) ?? Family(PaperLink.RuleKey))
    {
        Recent = request.Query[PaperLink.SpanKey].FirstOrDefault() == PaperLink.RecentValue,
        Pick = shown is { Length: > 0 } ? shown : request.Query[PaperLink.PickKey].FirstOrDefault() is { Length: > 0 } pick ? pick : null,
        Tab = request.Query[PaperLink.TabKey].FirstOrDefault() is { } tab && MarkRenderer.RevisionTabs.Contains(tab) ? tab : null,
        Page = int.TryParse(request.Query[PaperLink.PageKey].FirstOrDefault(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var pageNumber) && pageNumber > 0 ? pageNumber : 1,
        Trade = request.Query[SinglePageApp.TradeKey].FirstOrDefault(),
    };
    var variants = link.Variants ?? EquityBrief.Core.Families.SetupFamilies.Order[0];
    var rule = link.Rule ?? EquityBrief.Core.Families.SetupFamilies.Order[0];
    var drawn = paper is { } accounts && night is { } walked
        ? PaperScreen.Page(
            accounts.Sources,
            accounts.Views,
            walked,
            accounts.Sessions ?? [],
            accounts.Close,
            accounts.Stocks ?? new Dictionary<string, PaperStockRow>(StringComparer.Ordinal),
            ticker => accounts.Standings?.GetValueOrDefault(ticker),
            variants,
            PaperBooks.Fund(reading.Code),
            accounts.Fund ?? (_ => null),
            accounts.Combined,
            accounts.Books,
            accounts.Raised,
            walkedOn,
            accounts.Traded)
        : new PaperPageView([], [], [], new EquityBrief.Core.Cards.PaperNotBought([]), [], null);

    // From 24.47 the night's order changes on the three indices, as the night wrote them.
    // see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
    if (night is { } changedOn)
    {
        drawn = drawn with
        {
            OrderChanges = await read.OrderChangesAsync(changedOn),
            Morning = !copying && part is null or SinglePageApp.OrdersPart ? await read.MorningOrdersAsync(changedOn, walkedOn) : null,
        };
    }

    // What the past cases like each trade made, and the day each strategy selling at a reshuffle next holds one, which Accounts'
    // card of where the open trades stand reads.
    // see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
    if (!copying && part is null or SinglePageApp.AccountsPartName)
    {
        drawn = drawn with
        {
            Odds = await read.OddsOnAsync(reading.Code),
            Reshuffles = (paper?.Books ?? new Dictionary<string, PaperBookLine>()).Where(one => one.Value.Next is not null).ToDictionary(one => one.Key, one => one.Value.Next!.Value, StringComparer.Ordinal),
        };
    }

    // The newest finished run of the verdict sums on the index, which each rule's page draws its four cards from.
    drawn = drawn with { Sums = await read.VerdictSumsAsync(reading.Code) };

    // Each strategy's one set of figures, which Accounts and its own page draw as Home and the worth page do.
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    if (part is null or SinglePageApp.AccountsPartName or SinglePageApp.RulePartName && night is { } standingOn)
    {
        drawn = drawn with { Standings = await read.StandingsAsync(reading, standingOn, walkedOn, yours: !copying) };
    }

    if (part is null or SinglePageApp.OrdersPart or SinglePageApp.RulePartName && night is { } waitingOn)
    {
        drawn = drawn with { WaitingCash = await WaitingCashAsync(read, reading, waitingOn) };
    }

    // Each strategy's account beside the same account with no news read before a buy, which its own page draws.
    // see: Each strategy runs on paper without the news check beside its account
    if (!copying && part is null or SinglePageApp.RulePartName && night is { } comparedOn)
    {
        drawn = drawn with { News = await read.NewsComparedAsync(reading.Code, comparedOn, walkedOn, yours: !copying) };
    }

    // Each buy no night's order changes told the operator to place before the open it was bought at, marked so.
    // see: A buy no night's order changes listed before the open it was bought at is marked so on Paper trading
    var untold = EquityBrief.Core.Paper.OrderChanges.UntoldOn(reading.Code, await read.ToldAsync(reading.Code), clock.SessionZone);
    // And each open trade a check of the day saw past its take-profit or under its stop, said so until the night records it.
    // see: A take-profit or stop a check saw is stated on the stock's page and on Accounts as on Reached today until the night records it
    var exitsSeen = await read.ExitsReachedAsync();
    // And each open trade whose high reached its take-profit on a stored session while its account held on, said as a sell
    // order at a broker would have done.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    var heldOn = await read.TakeProfitsHeldOnAsync(drawn.Open.Where(trade => trade.Ended is null && trade.Target is not null).Select(trade => (trade.Ticker, trade.Bought, trade.Target!.Value)));
    PaperBoughtView Marked(PaperBoughtView trade) =>
        (untold(trade.Ticker, trade.Listed, trade.Bought) ? trade with { Untold = true } : trade) is var told && trade.Ended is null
            && exitsSeen.FirstOrDefault(row => row.Ticker == trade.Ticker && row.Listed == trade.Listed && string.Equals(row.Who, trade.Status?.Who, StringComparison.Ordinal)) is { } seen
            ? told with { Reached = seen.TradeWords }
            : trade.Ended is null && trade.Target is { } target && heldOn.TryGetValue((trade.Ticker, trade.Bought, target), out var reachedOn)
                ? told with { Broker = EquityBrief.Core.Paper.TakeProfitDue.BrokerWords(target, reachedOn) }
                : told;

    drawn = drawn with { Open = [.. drawn.Open.Select(Marked)], Closed = [.. drawn.Closed.Select(Marked)] };

    // Each rule's and variant's waiting orders and those that left its list.
    if (paper is { } ordered && night is { } orderedOn)
    {
        drawn = RevisionScreen.WithOrders(drawn, ordered.Sources, ordered.Planned, orderedOn, ordered.Sessions ?? [], ordered.Close, ticker => ordered.Stocks?.GetValueOrDefault(ticker)?.Company, ordered.Statuses);
        var registered = await read.RegisteredCandidatesAsync();

        drawn = drawn with { Plans = RevisionScreen.Plans(ordered.Sources, registered, reading.Code, walkedOn.RiskPercent), Changed = RevisionScreen.Changed(ordered.Sources, registered, reading.Code) };

        // From the operator's correction of 2026-11-25 the rows Home's line counts, the one list Home's line reads.
        // see: Home counts the last five trading days' buys and sales and orders left unbought in one line, and Paper trading lists them in a tab
        drawn = drawn with { Recent = ordered.Groups?.LeftOrders ?? [], IndexName = reading.Name, Revisions = ordered.Groups?.Revisions ?? new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal), Statuses = ordered.Statuses };

        // What the next morning's news says of each order still to buy, which sets those it holds back apart.
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        if (ordered.Statuses is { } standing && drawn.Unbought.Count > 0)
        {
            var orderNews = await read.NewsAfterAsync(orderedOn);

            drawn = drawn with { OrderNews = (family, ticker, listed) => standing.OfFamily(family, ticker, listed) is { } state ? orderNews.Of(state) : null };
        }
    }

    // What is due over the next ten trading days, which Accounts' second card draws.
    // see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
    if (!copying && part is null or SinglePageApp.AccountsPartName && night is { } dueFrom && paper?.Statuses is { } dueOf)
    {
        var picksDue = await read.JudgePicksAsync();
        var dueNames = JudgeScreen.VersionNumbers(reading.Code, reading.Name, await read.JudgeRunsAsync(), picksDue, await read.PickerVersionsAsync());

        // An open trade's money and per cent are its account's statement's: a rule's from every row of the rules' statement, an
        // earlier revision's account's among them, and the picker's from its own account's.
        // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
        (string Family, EquityBrief.Core.Paper.StatementTrade Trade)[] heldOpen = [.. drawn.Statement.SelectMany(row => row.Statement.Trades.Where(trade => trade.Open).Select(trade => (row.Family, trade)))];
        var pickerOpen = dueOf.States.Any(state => state.Family is null && state.Kind == EquityBrief.Core.Paper.OrderStatus.Bought)
            ? SinglePageApp.PickerStatedTrades(await JudgeViewAsync(read, store, reading, withRules: false))
            : null;

        drawn = drawn with
        {
            Due = await ComingAsync(read, dueFrom, [(reading, dueOf)], null, state => StockPlans.LimitOf(state, paper.Planned, picksDue), state => NightChangesScreen.Named(StockPlans.AccountName(state.Who, reading.Name, dueNames) ?? EquityBrief.Core.Paper.OrderChanges.AsDrawn(state.Who), reading.Name), drawn.Reshuffles)
                with { Stated = state => state.Family is null ? pickerOpen?.Invoke(state) is { Open: true } held ? held : null : PaperScreen.HeldTrade(heldOpen, state) },
        };
    }

    // From 21.20 the variants registered after the newest night, which no night has read yet.
    // see: A variant registered after the newest night is shown on Paper trading at once with the night that first reads it
    if (night is { } newest)
    {
        var indexNight = await read.IndexNightAsync(reading.Code, newest);

        drawn = drawn with
        {
            Groups = paper?.Groups,
            Coming = PaperScreen.Coming(
                reading == Universes.Large,
                reading.Name,
                newest,
                await read.RegisteredCandidatesAsync(),
                indexNight is null ? null : IndexRuleSettings.Read(indexNight.Settings),
                EquityBrief.Core.Time.NightTime.Usual(await read.NightRunIdsAsync()),
                TonightScreen.ReadAsOf(indexNight, newest)),
        };
    }

    // From 23.2 the newest verdicts across the three indices, which the scorecard draws beside the index's own.
    // see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule
    drawn = drawn with { Pooled = await read.PooledAsync() };

    // From 23.7 the newest per-rule test over the long history on the index with its years, and the newest verdicts across the
    // three over it, which the scorecard draws beneath.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    drawn = drawn with
    {
        Long = await read.LongVerdictsAsync(reading.Code),
        LongPooled = await read.PooledAsync(history: EquityBrief.Core.Loop.LongTest.Long),
    };

    // Your trades name the rule whose card each was taken from, its take-profit, its trailing stop, its time limit and the shares you
    // recorded, as the trade you took stores them.
    if (drawn.Yours.Count > 0)
    {
        var taken = (await read.TakenTradesAsync()).Where(trade => trade.Index == reading.Code).ToArray();

        drawn = drawn with
        {
            Yours = [.. drawn.Yours.Select(trade => taken.FirstOrDefault(one => one.Ticker == trade.Ticker && one.FillDate == trade.Bought && one.Fill == trade.Buy) is { } own
                ? trade with { Family = own.Family, Listed = own.Night, Target = own.Target, Trails = own.Trail is not null, Cap = own.Cap, TakenAt = own.TakenAt, OwnShares = own.Shares, SoldByYou = own is { EndedOn: null, ExitDate: not null } }
                : trade)],
        };
    }

    // Accounts' own figures: the AI accounts' cards, and the nights each family's market check let it buy since the earliest
    // revision running started, which a quiet rule's card reads.
    if (!copying && night is { } accountsOn && part is null or SinglePageApp.AccountsPartName)
    {
        var from = drawn.Accounts.Where(account => account.Head).Select(account => account.Revision?.From ?? account.Since).Min() ?? accountsOn;

        drawn = drawn with
        {
            Pickers = [.. SinglePageApp.TradesAccounts(await JudgeViewAsync(read, store, reading, tiles: true)).Where(one => !one.Across).Select(one => new PickerCardView(
                one.Key,
                one.Words,
                one.Version.Walk?.Return,
                one.Version.Walk?.FundReturn,
                one.Version.Walk?.Open ?? 0,
                !one.Record))],
            MarketNights = await read.MarketNightsAsync(reading.Code, from, accountsOn),
            Shared = await read.SharedAsync(reading, accountsOn, walkedOn),
        };
    }

    return Results.Content(
        (part is null || (part == SinglePageApp.AccountsPartName && drawn.Pickers.Count == 0) ? SinglePageApp.PickerPaperLine(reading) : string.Empty) + page.PaperRegion(
            marks,
            reading,
            night,
            drawn,
            link,
            variants,
            rule,
            held is { } settings ? (settings.Size, settings.RiskPercent, settings.PositionCap) : null,
            EquityBrief.Core.Cards.AccountSettings.ProposedCap,
            selector,
            held is null ? (walkedOn.Size, walkedOn.RiskPercent, walkedOn.PositionCap) : null,
            part),
        "text/html; charset=utf-8");
});

// The line of a book's history test on its card: the day its settings were fixed and the newest answer recorded for its family
// by its rule's newest registration, whose figures are the test of those settings.
async Task<QualityFixedView?> BookFixedAsync(ReadApi read, string index, string family, CandidateRow registered, DateOnly night) =>
    TonightScreen.QualityFixed(
        DateOnly.FromDateTime(TonightScreen.FixedAt(registered, await read.RegisteredCandidatesAsync(), night).At.UtcDateTime),
        (await read.SweepAnswersAsync(index, registered.RegisteredAt.AddSeconds(1))).Where(one => one.Family == family).OrderBy(one => one.RecordedAt).LastOrDefault());

// Quality at a fair price's card on an index as of a night, read off its own rows: its night, its last reshuffle, its
// holdings open on the night or sold since that reshuffle, tonight's answers, and the answers of the last reshuffle and of
// each night a holding was chosen on, which each change since is read from. From 22.11 the card draws the live rule's
// rows where the night kept one, with the day it went live and the line its history test's recorded answer gives it.
// see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session
// see: A quality rule is registered as the family on its index and kept by the family's own step alone
async Task<QualityCardView> QualityCardAsync(ReadApi read, string index, DateOnly night, IReadOnlyDictionary<string, UniverseCell> cells)
{
    var rule = await read.QualityCardRuleAsync(index, night);
    var last = await read.QualityLastReshuffleAsync(index, night, rule);
    var holdings = await read.QualityHoldingsAsync(index, night, last ?? night, rule);
    var answersOn = new Dictionary<DateOnly, IReadOnlyList<QualityResultRow>>();

    foreach (var on in holdings.Select(holding => holding.ChosenOn).Append(last ?? night).Distinct())
    {
        answersOn[on] = await read.QualityResultsAsync(index, on, rule);
    }

    DateOnly? liveSince = null;
    QualityFixedView? fixedView = null;

    if (rule != ReadApi.QualityProvisional
        && (await read.RegisteredCandidatesAsync()).Where(row => row.Candidate == rule && row.Event == EquityBrief.Core.Candidates.CandidateFamily.Registered).OrderBy(row => row.RegisteredAt).LastOrDefault() is { } registered)
    {
        liveSince = DateOnly.FromDateTime(registered.RegisteredAt.UtcDateTime);

        fixedView = await BookFixedAsync(read, index, EquityBrief.Core.Families.QualityRule.Name, registered, night);
    }

    // On the operator's ruling of 2026-11-15 on the review of PR 699 each stock chosen tonight with the stop and take-profit its card placed.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    // On the operator's ruling of 2026-11-16 the book's own exit beside it, a record only.
    // see: Each book's own exit is walked beside its live book as a record on its card, and registers no version and draws no pick
    var qualityNight = await read.QualityNightAsync(index, night, rule);
    var card = CardScreen.WithBookCards(
        TonightScreen.Quality(index, night, qualityNight, last, holdings, await read.QualityResultsAsync(index, night, rule), answersOn, cells, liveSince, fixedView) with
        {
            OwnExit = await OwnExitCards.QualityAsync(read, index, rule, liveSince, night, qualityNight?.Settings),
        },
        await read.DecisionCardsAsync(index, night));

    return BookOrders.WithNews(card, await read.OrderStatusesAsync(index, night, StatusSettings()), await read.NewsAfterAsync(night));
}

// The Fundamentals family's row among an index's strategies on its Run page, read under the rule its night was kept under.
static async Task<IReadOnlyList<FamilyRunRow>> WithImprovingRunAsync(ReadApi read, IReadOnlyList<FamilyRunRow> rows, string index, DateOnly night)
{
    var rule = await read.ImprovingCardRuleAsync(index, night);

    return TonightScreen.WithImprovingRun(rows, index, night, rule, await read.ImprovingNightAsync(index, night, rule), await read.ImprovingTradeCountsAsync(index, night, rule), await read.RegisteredCandidatesAsync());
}

// The Fundamentals family's card on an index as of a night, read off its own rows: its night, tonight's answers, the
// answers of each night an open trade was chosen on, its trades, the index's scorecards and ledger readings, what the
// quality card's rule says of each stock, and the next report of each of the index's stocks.
// see: The Fundamentals family buys a company whose newly read filing lifts its scorecard to eight in nine, and flags one whose release reads better
async Task<ImprovingCardView> ImprovingCardAsync(ReadApi read, string index, DateOnly night, IReadOnlyDictionary<string, UniverseCell> cells)
{
    // From 22.15 the card's rows are its live rule's where a freeze stands, with the day it went live and the line its
    // history test's recorded answer gives it.
    // see: A Fundamentals rule is registered as the family on its index and kept by the family's own step alone
    var rule = await read.ImprovingCardRuleAsync(index, night);
    var trades = await read.ImprovingTradesAsync(index, night, rule);
    var answersOn = new Dictionary<DateOnly, IReadOnlyList<ImprovingResultRow>>();

    foreach (var on in trades.Select(trade => trade.ChosenOn).Distinct())
    {
        answersOn[on] = await read.ImprovingResultsAsync(index, on, rule);
    }

    DateOnly? liveSince = null;
    QualityFixedView? fixedView = null;

    if (rule != ReadApi.ImprovingProvisional
        && (await read.RegisteredCandidatesAsync()).Where(row => row.Candidate == rule && row.Event == EquityBrief.Core.Candidates.CandidateFamily.Registered).OrderBy(row => row.RegisteredAt).LastOrDefault() is { } registered)
    {
        liveSince = DateOnly.FromDateTime(registered.RegisteredAt.UtcDateTime);

        fixedView = await BookFixedAsync(read, index, EquityBrief.Core.Families.ImprovingRule.Name, registered, night);
    }

    // A stock the quality card's rule holds tonight, or answered as dearer than its own usual price.
    var qualityRule = await read.QualityCardRuleAsync(index, night);
    var qualityHeld = (await read.QualityHoldingsAsync(index, night, night, qualityRule)).Where(holding => holding.EndedOn is null).Select(holding => holding.Ticker).ToHashSet(StringComparer.Ordinal);
    var quality = new Dictionary<string, string>(StringComparer.Ordinal);

    foreach (var row in await read.QualityResultsAsync(index, night, qualityRule))
    {
        if (qualityHeld.Contains(row.Ticker))
        {
            quality[row.Ticker] = MarkRenderer.InTheQualityBook;
        }
        else if (row.Reason == EquityBrief.Core.Families.QualityRule.TooDear)
        {
            quality[row.Ticker] = MarkRenderer.AboveItsUsualPrice;
        }
    }

    var improvingCard = TonightScreen.Improving(
        index,
        night,
        await read.ImprovingNightAsync(index, night, rule),
        await read.ImprovingResultsAsync(index, night, rule),
        answersOn,
        trades,
        await read.ImprovingScoresAsync(index, night),
        await read.LedgerReadingsAsync(index, night),
        quality,
        cells,
        await read.ImprovingReportsAsync(night, TonightScreen.ReportingThrough(night)),
        liveSince,
        fixedView,
        await read.EntryReadingsOnAsync(night));

    // How many of the family's holdings its current version bought, the rest being an earlier version's.
    // see: Every count of trades names its group and one function works the four groups
    var accounts = await PaperAccountsAsync(read, Universes.ByCode(index) ?? Universes.Large, night, null);

    // On the operator's ruling of 2026-11-15 on the review of PR 699 each buy tonight with the stop and take-profit its card placed.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    var card = CardScreen.WithBookCards(improvingCard, await read.DecisionCardsAsync(index, night)) with
    {
        HeldByThisVersion = TradeGroups.Of(accounts.Sources, night, accounts.Close, await read.RegisteredCandidatesAsync(), index, EquityBrief.Core.Families.ImprovingRule.Name).ThisVersion.Open,

        // On the operator's ruling of 2026-11-16 the book's own exit beside it, a record only.
        // see: Each book's own exit is walked beside its live book as a record on its card, and registers no version and draws no pick
        OwnExit = await OwnExitCards.ImprovingAsync(read, index, rule, liveSince, night, (await read.ImprovingNightAsync(index, night, rule))?.Settings),
    };

    return BookOrders.WithNews(card, await read.OrderStatusesAsync(index, night, StatusSettings()), await read.NewsAfterAsync(night));
}

// Home on an index as of the newest night, from 22.16: the figures Tonight's own reads produced, the line, the cards and
// the Fundamentals card, with the strip's stored closes for each index's move and the VIX against its median of the 252
// sessions before, tonight's buys in Tonight's order with the Fundamentals family's after the drift's and before the dip's,
// and the combined paper account against an equal-weight hold of the index's stocks from the day it counts from.
// see: Home is the landing page for a reader new to investing, drawn by code from the newest night's figures in plain words
async Task<IResult> HomeAsync(
    ReadApi read,
    SinglePageApp page,
    MarkRenderer marks,
    StoreLocation store,
    UniverseChoice reading,
    DateOnly dated,
    NightView aboutNight,
    MarketLineView? line,
    IReadOnlyList<FamilyCardView> families,
    ImprovingCardView? improving,
    IReadOnlyDictionary<string, UniverseCell> cells,
    Func<string, string, string?> gatesOf,
    double? ownShare = null,
    int? highSessions = null,
    HeavyweightCardView? heavyweights = null,
    QualityCardView? quality = null,
    PlanOddsHeld? odds = null,
    bool beforeStrategies = false,
    double? earlyShare = null)
{
    var running = aboutNight.Session > dated && aboutNight.State is NightStates.Running or NightStates.Waiting or NightStates.Unfinished;
    var stored = await read.StripAsync(dated, MarketStripScreen.Series, MarketStripScreen.VixSessions);

    double? Moved(string? series) =>
        series is not null && stored.Closes.GetValueOrDefault(series) is { Before: > 0 } held
            ? EquityBrief.Core.Prices.Statistic.FromRatio((held.Close - held.Before!.Value) / held.Before.Value) * 100
            : null;

    string? SeriesOf(UniverseChoice choice) =>
        EquityBrief.Core.Quotes.MarketStrip.Tiles[Universes.Offered.ToList().IndexOf(choice)].Series;

    var vix = stored.Closes.GetValueOrDefault(EquityBrief.Core.Families.MarketCloses.Vix);
    var median = MarketStripScreen.Median(stored.VixYear);

    // From the 22.6 correction of 2026-11-09 each idea's setup's record over the long history on the index.
    var longRecords = await read.SetupRecordsAsync();

    // What each idea's own rule's account would buy of it that night, which its card states where that account placed no order.
    // see: Every page gives an order the shares its strategy's own account buys
    var ruleAccounts = await RuleAccountsAsync(read, reading, dated);

    string? WouldBuy(string family, decimal? buy, decimal? stop, int? holdings) =>
        ruleAccounts.SizeOf(family, null, buy, stop, EquityBrief.Core.Paper.PaperBooks.HoldingsOf(family, holdings)) is { } size ? EquityBrief.Core.Paper.OrderStatuses.MoneyOf(size) : null;

    // The buys in Tonight's order, the Fundamentals family's in its slot after the drift's and before the dip's.
    var shown = families.Where(card => card.Family != EquityBrief.Core.Families.FundamentalsRule.Name).ToArray();
    var (_, points) = SinglePageApp.TopOf(shown, null, line?.Open ?? false, dated, line?.Checks, line?.DipOpen);

    // A drift's surprise and report day where its gates hold none, an S&P 400's or 600's, read off the newest earnings
    // reaction stored on or before the night.
    var reactions = new Dictionary<string, ReactionRow?>(StringComparer.Ordinal);

    foreach (var point in points.Where(point => point.Family == EquityBrief.Core.Families.DriftRule.Name))
    {
        reactions[point.Pick.Row.Ticker] = (await read.ReactionsAsync(point.Pick.Row.Ticker, dated)).LastOrDefault();
    }

    HomeIdea IdeaOf(BuyPointView point)
    {
        var pick = point.Pick;
        var (surprise, report, window) = TonightScreen.HomeFigures(gatesOf(point.Family, pick.Row.Ticker));

        if (surprise is null && report is null && reactions.GetValueOrDefault(pick.Row.Ticker) is { } reaction)
        {
            (surprise, report) = (reaction.SurprisePct, reaction.ReportDate);
        }

        window ??= highSessions;
        var why = point.Family switch
        {
            EquityBrief.Core.Families.BreakoutRule.Name => window is { } sessions
                ? FormattableString.Invariant($"Closed above its highest price of the last {Math.Max(1, (int)Math.Round(sessions / 21.0))} months on heavy buying, after a quiet spell.")
                : "Closed above its highest price of recent months on heavy buying, after a quiet spell.",
            EquityBrief.Core.Families.DriftRule.Name => (surprise is { } by ? FormattableString.Invariant($"Beat what analysts expected by {by:0.#}%") : "Beat what analysts expected")
                + (report is { } day ? " on " + day.ToString("d MMM", CultureInfo.InvariantCulture) : string.Empty)
                + " and jumped on heavy buying. Stocks like this often keep rising for a few weeks.",
            EquityBrief.Core.Families.DipRule.Name => "A rising stock that fell hard for a few days; bought for the bounce.",
            _ => "A strong stock that dipped to a price where buyers have stepped in before, and turned back up today.",
        };

        // From 22.18 a plan selling on a rising give-up price carries its distance, the night's or the buy less the stop, and
        // its rule's winning trades off its card.
        decimal? trail = pick.Trailing && pick.Target is null && pick.Buy is { } buy && pick.Stop is { } stop && buy > stop ? pick.Card?.Trail ?? buy - stop : null;

        return new HomeIdea(point.Family, pick.Row.Ticker, cells.GetValueOrDefault(pick.Row.Ticker)?.Name, why, pick.Buy, pick.Stop, pick.Target, pick.Trailing, pick.RewardToRisk, trail, pick.Card?.Winners, EntryCheck: pick.Card?.EntryCheck, StopMoves: MarkRenderer.ApprovedExitMovesTheStop(pick.Card?.Approved), LongRecord: longRecords.Of(reading.Code, point.Family), Odds: pick.Card?.Odds)
        {
            TakeProfit = pick.Card?.TakeProfit,
            OnItsAccount = WouldBuy(point.Family, pick.Buy, pick.Stop, null),
        };
    }

    // A buy no plan sells, the Fundamentals family's or a monthly book's, as Tonight's buys draw it; from a live book's first
    // ranged night its range from its close, its buy the most it pays.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    var homeMoves = await read.TypicalMovesAsync(dated);

    HomeIdea PlanlessIdeaOf(PlanlessBuyView chosen) => PlanlessRangedOf(chosen.Ranged(dated, homeMoves.TryGetValue(chosen.Ticker, out var move) ? move : null));

    HomeIdea PlanlessRangedOf(PlanlessBuyView buy) => new(
        buy.Family,
        buy.Ticker,
        buy.Company ?? cells.GetValueOrDefault(buy.Ticker)?.Name,
        buy.Why,
        buy.Buy ?? cells.GetValueOrDefault(buy.Ticker)?.Close,
        buy.Stop,
        null,
        false,
        null,
        EntryCheck: buy.EntryCheck,
        Setting: buy.Family == EquityBrief.Core.Families.ImprovingRule.Name && improving?.Setting is { } setting ? setting with { SoldUnderAverage = improving.Rule.Contains(EquityBrief.Core.Families.ImprovingRule.UnderItsAverage, StringComparison.Ordinal) } : null,
        LongRecord: longRecords.Of(reading.Code, buy.Family),
        Odds: odds?.For(reading.Code, dated, buy))
    {
        // On the operator's ruling of 2026-11-15 on the review of PR 699 the take-profit its book's card placed.
        // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
        TakeProfit = buy.TakeProfit,
        SellsWhen = buy.SellsWhen,
        Ranged = buy.Ceiling is not null,
        Floor = buy.Floor,
        OnItsAccount = WouldBuy(buy.Family, buy.Buy ?? cells.GetValueOrDefault(buy.Ticker)?.Close, buy.Stop, buy.Holdings),
    };

    // Every buy in Tonight's order, read by the one function Tonight's buys draw them in; each is an idea to buy unless its
    // setup's record over the long history lost, and then it is watched.
    // see: Home draws every pick as a card in Tonight's order, the ideas to buy first and the watched after them with each card saying why
    HomeIdea[] ideas =
    [
        .. MarkRenderer.BuysInOrder(points, SinglePageApp.PlanlessBuys(reading.Word, improving, null, null))
            .Select(buy => buy.Point is { } point ? IdeaOf(point) : PlanlessIdeaOf(buy.Planless!)),
    ];

    // From 23.10 each idea whose family's live rule trades a plan buying at a level draws that level, how long it waits and the
    // plan's stop and target, as its card does.
    // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
    var zones = await read.CardZonesAsync(reading.Code, dated);

    // From the 23.10 correction of 2026-11-10 its buy is the price the zone waits for, so what it risks for what it aims at reads
    // from that price, and one whose plan sets no buy price tonight draws no prices.
    ideas =
    [
        .. ideas.Select(idea => !zones.TryGetValue((idea.Family, idea.Ticker), out var zoned)
            ? idea
            : zoned.Zone.NoBuy
                ? idea with { Zone = zoned.Zone, Buy = null, Stop = null, Target = null, Trail = null, RewardPerRisk = null }
                : idea with { Zone = zoned.Zone, Buy = zoned.Zone.Price, Stop = zoned.Stop ?? idea.Stop, Target = zoned.Target, RewardPerRisk = null }),
    ];

    // On the operator's answers of 2026-11-16 a pick whose live rule's own order placed tonight waits for a price, where no card
    // carries its plan, draws that order's zone, so the heading counts it among those bought only on a dip.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    var placedTonight = PlanScreen.PlacedTonight(await read.PlannedTradesAsync(reading.Code, dated), dated);

    ideas =
    [
        .. ideas.Select(idea => idea.Zone is null && placedTonight.TryGetValue((idea.Family, idea.Ticker), out var order) && CardScreen.ZoneOfOrder(order.Order, order.Entry) is { } placed
            ? placed.Zone.NoBuy
                ? idea with { Zone = placed.Zone, Buy = null, Stop = null, Target = null, Trail = null, RewardPerRisk = null }
                : idea with { Zone = placed.Zone, Buy = placed.Zone.Price, Stop = placed.Stop ?? idea.Stop, Target = placed.Target, RewardPerRisk = null }
            : idea),
    ];

    // Each idea its rule's account placed an order for names that order, whose stop and take-profit and shares it draws.
    // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
    var placedOn = await PlacedOnAsync(read, reading.Code, dated);

    // What was read of each order's news for the morning after the night, read as the page is drawn and never kept.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    var news = await read.NewsAfterAsync(dated);

    ideas = [.. ideas.Select(idea => placedOn(idea.Family, idea.Ticker) is { } order ? idea with { OrderKey = EquityBrief.Core.Paper.OrderStatuses.Key(order.Who, order.Ticker, order.Listed), OnItsAccount = order.Money } : idea)];

    var (carded, watched) = SinglePageApp.Split(ideas);

    // Each watched pick handed the plan its kind's test recommends, as the night priced it on its card.
    // see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded
    if (watched.Length > 0)
    {
        var alternatives = await read.CardAlternativesAsync(reading.Code, dated);

        watched = [.. watched.Select(idea => idea with { Alternative = alternatives.GetValueOrDefault((idea.Family, idea.Ticker)) })];
    }
    var opens = MarkRenderer.OpenDay(dated);

    // Each running rule's revision with the one set of figures Accounts draws of its account, and the closed trades Closed trades
    // lists since the first of those accounts began.
    // see: Home's past ideas card draws a row for each running rule's revision with its index's fund over its own days and no average
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    var held = copying ? null : EquityBrief.Core.Cards.AccountFile.Read(store.DataRoot);
    var settings = held ?? EquityBrief.Core.Cards.AccountSettings.Example;
    var paper = await PaperAccountsAsync(read, reading, dated, settings);
    var heads = paper.Views.Where(view => view.Head).OrderBy(view => EquityBrief.Core.Families.SetupFamilies.OrderOf(view.Family)).ToArray();
    HomePast? past = null;

    if (heads.Length > 0 && paper.Groups is not null)
    {
        var (closedTrades, won, lost, together) = PaperScreen.ClosedTrades(paper, settings);
        var progress = await PaperProgressAsync(read, reading, dated);
        var standings = await read.StandingsAsync(reading, dated, settings, yours: !copying);

        past = new HomePast(
            standings.From,
            closedTrades,
            won,
            lost,
            together,
            progress.Values.Any(one => one.Progress.Counted < one.Progress.Needed),
            PaperBooks.Fund(reading.Code),
            [.. standings.Strategies.Select(one => (Stands: one, Head: heads.FirstOrDefault(head => head.Family == one.Family))).Select(one => new HomeRuleRow(one.Stands.Family, one.Head?.Revision?.Name ?? "its starting settings", one.Stands.Since, one.Stands.Account) { NewFrom = one.Head?.NewFrom })]);
    }

    // The strategies' own market checks, the ones Plans' box counts; each with a level of its own where the night's line draws none
    // for them all.
    // see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
    IReadOnlyList<EquityBrief.Core.Paper.StrategyCheck> checks = line is null ? [] : MarkRenderer.ChecksOf(line);

    // From 24.15 Home drawn for a past night: its picks as they were listed, each with what has happened since, read off the
    // live rules' trades as the newest night stores them and the newest close of each stock still held.
    // see: Home shows a past night's picks as they were listed with what has happened since, and tonight's as before
    var newestNight = await read.NewestNightAsync();
    var pastNight = newestNight is { } newestHeld && dated < newestHeld ? newestHeld : (DateOnly?)null;
    IReadOnlyDictionary<string, string> since = new Dictionary<string, string>(StringComparer.Ordinal);

    if (pastNight is { } through)
    {
        var tradesSince = await read.PlannedTradesAsync(reading.Code, through);

        since = HomeSince.Of(tradesSince, dated, await read.OrderStatusesAsync(reading.Code, through, StatusSettings()), await read.ClosesOnAsync([.. tradesSince.Where(row => row.Listed == dated).Select(row => row.Ticker).Distinct()], through));
    }

    // From the operator's correction of 2026-11-23 the company of each stock met again while a bought trade holds it, which its
    // one-line row names.
    var heldAgain = families.SelectMany(family => family.HeldAgain).ToArray();
    string[] heldAgainOn = [.. heldAgain.Select(card => card.Ticker).Distinct(StringComparer.Ordinal)];
    var heldNamed = heldAgainOn.Length == 0 ? null : await read.PaperStocksAsync(heldAgainOn, dated);

    var picker = copying ? null : await JudgeViewAsync(read, store, reading, withRules: false, drawnNight: pastNight is null ? null : dated);

    var view = new HomeView(
        reading,
        dated,
        running,
        ownShare ?? line?.Breadth ?? (beforeStrategies ? earlyShare : null),
        line?.Checks is null ? line?.Floor : null,
        Moved(SeriesOf(reading)),
        [.. Universes.Offered.Where(choice => choice != reading).Select(choice => (choice.Name, Moved(SeriesOf(choice))))],
        Moved(EquityBrief.Core.Families.MarketCloses.Vix),
        vix is not null && median is { } middle ? vix.Close > middle : null,
        carded,
        carded.Length + heldAgain.Count(card => card.HeldAgain is { Ordered: true }),
        opens.EndsWith("'s", StringComparison.Ordinal) ? opens[..^2] : opens,
        checks.Count > 0 && checks.All(check => !check.CanBuy) ? "The market was too weak for the rules to buy tonight." : "No stock met every rule tonight.",
        past)
    {
        Checks = checks,
        Watching = watched,
        BeforeStrategies = beforeStrategies,

        // The monthly books' holdings bought at tonight's reshuffle, named apart from the new picks.
        // see: On a night the monthly books reshuffle Home names their buys apart from the new picks and says they come from the reshuffle
        Reshuffled = [.. SinglePageApp.PlanlessBuys(reading.Word, null, heavyweights, quality, waiting: paper.StillWaiting).Select(buy => (buy.Family, buy.Ticker))],
        StillWaiting = [.. paper.StillWaiting.Select(news.On)],
        MonthlyOrders = [.. (paper.Groups?.ReshuffledOrders ?? []).Select(news.On)],
        WaitingCash = await WaitingCashAsync(read, reading, dated),
        NewsOf = (family, ticker) => placedOn(family, ticker) is { } order ? news.Of(order) : null,
        BoughtToday = paper.BoughtToday,
        LeftOrders = paper.Groups?.LeftOrders ?? [],
        Revisions = RevisionTags.Of(paper.Views),
        Judge = picker,
        Newest = pastNight,
        Held = copying ? [] : await read.NightsAsync(),
        Since = since,

        // What the session's checks saw reach its price today, on the app's newest Home alone and never the copy's, whose
        // own Reached today is published again after each check.
        // see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
        Reached = copying || pastNight is not null ? null : await read.ReachedAsync(reading.Code, app.Services.GetRequiredService<IClock>().UtcNow, app.Services.GetRequiredService<IClock>().SessionZone, settings: StatusSettings()),
        Today = copying ? null : app.Services.GetRequiredService<IClock>().SessionDateAt(app.Services.GetRequiredService<IClock>().UtcNow),
        TakeProfitDecided = !copying && await read.TakeProfitWordAsync() is not null,

        // From the operator's order of 2026-11-14 the cards of the stocks a setup's rules met again while a trade holds them.
        HeldAgain = heldAgain,
        HeldCompanies = heldAgainOn.Where(ticker => heldNamed is not null && heldNamed.TryGetValue(ticker, out var stock) && stock.Company is not null).ToDictionary(ticker => ticker, ticker => heldNamed![ticker].Company!, StringComparer.Ordinal),
    };

    return Results.Content(
        page.HomeRegion(marks, view, Cards.Universe(reading, await read.MembersByIndexAsync(dated), SinglePageApp.HomeRoute)),
        "text/html; charset=utf-8");
}

// What is due over the ten trading days after a night for what the accounts of the books given hold and wait to buy, or for one
// stock of them: each stock's next report, the calendar's or the one estimate every page draws, its declared ex-dividend dates,
// each trade's time limit, each order's last day, and the next reshuffle of each strategy that holds one, as Accounts draws it
// where it is given, on one stock's page only where the stock is held by it.
// see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
async Task<ComingUpView> ComingAsync(
    ReadApi read,
    DateOnly night,
    IReadOnlyList<(UniverseChoice Index, EquityBrief.Core.Paper.OrderStatusBook Book)> books,
    string? ticker,
    Func<EquityBrief.Core.Paper.OrderStatus, int?> limit,
    Func<EquityBrief.Core.Paper.OrderStatus, string> account,
    IReadOnlyDictionary<string, DateOnly>? next = null)
{
    EquityBrief.Core.Paper.OrderStatus[] held = [.. books.SelectMany(one => one.Book.States).Where(state => state.Kind is EquityBrief.Core.Paper.OrderStatus.Waiting or EquityBrief.Core.Paper.OrderStatus.Bought && (ticker is null || state.Ticker == ticker))];
    string[] tickers = [.. held.Select(state => state.Ticker).Distinct(StringComparer.Ordinal)];
    var reports = (await read.NextReportsAsync(night.AddDays(1))).ToDictionary(row => row.Ticker, StringComparer.Ordinal);
    var reported = await read.ReportDaysToAsync(night);
    var newest = await read.NewestReportsAsync(night);
    var dividends = await read.ExDividendsAfterAsync(night);
    var closes = await read.ClosesOnAsync(tickers, night);
    var news = await read.NewsAfterAsync(night);
    var reshuffles = new Dictionary<string, DateOnly>(StringComparer.Ordinal);

    EquityBrief.Core.Paper.ComingReport? Report(string of) =>
        reports.TryGetValue(of, out var row) ? new(row.EventDate, row.Timing)
        : reported.TryGetValue(of, out var days) && EquityBrief.Core.Cards.CardLines.EstimatedReport(days, night, newest.TryGetValue(of, out var last) ? last : null) is { } estimate ? new(estimate.Estimated, null, estimate.From)
        : null;

    foreach (var (index, book) in books)
    {
        foreach (var family in new[] { EquityBrief.Core.Families.HeavyweightRule.Name, EquityBrief.Core.Families.QualityRule.Name }.Where(family => book.States.Any(state => state.Family == family && (ticker is null || (state.Ticker == ticker && state.Kind == EquityBrief.Core.Paper.OrderStatus.Bought)))))
        {
            if ((next is null ? await NextReshuffleAsync(read, index.Code, night, family, book) : next.TryGetValue(family, out var drawn) ? (DateOnly?)drawn : null) is { } on)
            {
                reshuffles.TryAdd(family, on);
            }
        }
    }

    return new ComingUpView(
        night,
        EquityBrief.Core.Paper.ComingUp.Of(night, held, limit, Report, of => [.. dividends[of]], reshuffles),
        account,
        (await read.PaperStocksAsync(tickers, night)).ToDictionary(one => one.Key, one => one.Value.Company, StringComparer.Ordinal),
        of => closes.TryGetValue(of, out var close) ? close : null)
    {
        News = state => state.Kind == EquityBrief.Core.Paper.OrderStatus.Waiting ? news.Of(state) : null,
    };
}

// The session a strategy that reshuffles next does so on after a night, by the rule live on the index.
async Task<DateOnly?> NextReshuffleAsync(ReadApi read, string index, DateOnly night, string family, EquityBrief.Core.Paper.OrderStatusBook book) =>
    family == EquityBrief.Core.Families.QualityRule.Name
        ? EquityBrief.Core.Families.QualityRule.NextReshuffle(night, await read.QualityLastReshuffleAsync(index, night, await read.QualityCardRuleAsync(index, night)))
        : EquityBrief.Core.Families.HeavyweightRule.NextRebalance(night, book.States.Where(state => state.Family == family).Select(state => (DateOnly?)state.Listed).Max(), RuleRegister.HeavyweightSettingsOn(index, night, await read.RegisteredCandidatesAsync()));

// One of the two pages of what changed since yesterday: the night asked for where both it and the one before it stored their orders
// and trades, else the newest that did.
// see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
async Task<IResult> ChangedPageAsync(HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, StoreLocation store, bool pickers)
{
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var nights = await read.ComparedNightsAsync(reading.Code, StatusSettings());
    var asked = DateOnly.TryParseExact(request.Query[JudgeTradesLink.NightKey].FirstOrDefault(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var named) && nights.Contains(named) ? named : (DateOnly?)null;
    var view = nights.Count == 0 ? null : await ChangedAsync(read, store, reading, asked ?? nights[^1], pickers, nights[^1]);
    var selector = await read.NewestNightAsync() is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), SinglePageApp.ChangedRoute(pickers)) : string.Empty;

    return Results.Content(page.ChangedRegion(marks, view, reading, pickers, copying ? [] : nights, selector), "text/html; charset=utf-8");
}

// A finished trade replayed: the trade the address names as the newest night recorded it sold, its days, what its index's fund made
// over them, the days its plan let it be held and its account in words where one was asked for.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
async Task<IResult> ReplayPageAsync(HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, StoreLocation store)
{
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var night = await read.NewestNightAsync();
    var asked = request.Query[SinglePageApp.TradeKey].FirstOrDefault();
    var state = night is { } on
        ? SinglePageApp.TradeAt(
            (await read.OrderStatusesAsync(reading.Code, on, StatusSettings())).States.Where(one => one.Kind == EquityBrief.Core.Paper.OrderStatus.Sold),
            asked,
            request.Query[SinglePageApp.RevisionKey].FirstOrDefault())
        : null;
    var replay = state is null ? null : await read.ReplayAsync(state);
    var picker = state is not null && state.Family is null;
    var selector = night is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), picker ? SinglePageApp.PickerTradesRoute : SinglePageApp.PaperClosedRoute) : string.Empty;

    if (replay is null || night is not { } newest)
    {
        return Results.Content(page.ReplayRegion(marks, null, reading, selector), "text/html; charset=utf-8");
    }

    var picks = picker ? await read.JudgePicksAsync() : [];
    var named = picker ? JudgeScreen.VersionNumbers(reading.Code, reading.Name, await read.JudgeRunsAsync(), picks, await read.PickerVersionsAsync()) : PickerAccountNames.None;
    var settings = StatusSettings();

    // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    var held = picker
        ? copying ? null : SinglePageApp.PickerStatedTrades(await JudgeViewAsync(read, store, reading, withRules: false))(state!) is { Open: false } sold ? sold : null
        : PaperScreen.HeldTrade(PaperScreen.ClosedStatementTrades(await PaperAccountsAsync(read, reading, newest, settings), settings), state!);

    return Results.Content(
        page.ReplayRegion(
            marks,
            new ReplayView(
                replay,
                (await read.PaperStocksAsync([state!.Ticker], newest)).GetValueOrDefault(state.Ticker)?.Company,
                picker ? NightChangesScreen.Named(StockPlans.AccountName(state.Who, reading.Name, named) ?? EquityBrief.Core.Paper.OrderChanges.AsDrawn(state.Who), reading.Name) : string.Empty,
                reading.Name,
                await read.IndexOverAsync(replay),
                StockPlans.LimitOf(state with { Kind = EquityBrief.Core.Paper.OrderStatus.Bought }, picker ? [] : await read.PlannedTradesAsync(reading.Code, newest), picks),
                await read.StoryAsync(state)) { Result = held?.Result, Cost = held?.AtItsPrice, Stated = held },
            reading,
            selector),
        "text/html; charset=utf-8");
}

// What changed on an index between a night and the one stored before it, over the picker's accounts or over the rules' and the
// operator's own trades: the lines off the orders and trades each night stored, and the day's money off the walks of the rules'
// accounts, each earlier revision's among them, or of the picker's running one alone. None where either night stored nothing.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
async Task<NightChangesView?> ChangedAsync(ReadApi read, StoreLocation store, UniverseChoice reading, DateOnly night, bool pickers, DateOnly newest)
{
    var settings = StatusSettings();
    var past = night != newest;

    if (await read.NightBeforeAsync(reading.Code, night, settings) is not { } previous)
    {
        return null;
    }

    var yours = copying || pickers ? [] : await read.TakenTradesAsync();
    var before = await read.OrderStatusesAsync(reading.Code, previous, settings);
    var now = await read.OrderStatusesAsync(reading.Code, night, settings);

    EquityBrief.Core.Paper.OrderStatus[] Drawn(EquityBrief.Core.Paper.OrderStatusBook book, DateOnly on) =>
        [.. book.States.Where(state => NightChangesScreen.OfThePickers(state) == pickers), .. NightChangesScreen.Yours(yours, reading.Code, on)];

    var changes = EquityBrief.Core.Paper.NightChanges.Between(Drawn(before, previous), Drawn(now, night), previous);
    var standing = past ? (await read.OrderStatusesAsync(reading.Code, newest, settings)).States : null;
    string[] tickers = [.. changes.Select(change => change.State.Ticker).Distinct(StringComparer.Ordinal)];
    var companies = (await read.PaperStocksAsync(tickers, night)).ToDictionary(one => one.Key, one => one.Value.Company, StringComparer.Ordinal);
    var pickerNames = pickers ? JudgeScreen.VersionNumbers(reading.Code, reading.Name, await read.JudgeRunsAsync(), await read.JudgePicksAsync(), await read.PickerVersionsAsync()) : PickerAccountNames.None;

    string Account(EquityBrief.Core.Paper.OrderStatus state) =>
        state.Family is { } family ? MarkRenderer.FamilyName(family)
        : NightChangesScreen.Named(StockPlans.AccountName(state.Who, reading.Name, pickerNames) ?? EquityBrief.Core.Paper.OrderChanges.AsDrawn(state.Who), reading.Name);

    var judged = pickers ? await JudgeViewAsync(read, store, reading, withRules: false, drawnNight: past ? night : null) : null;
    var accounts = pickers ? null : await PaperAccountsAsync(read, reading, night, settings);
    EquityBrief.Core.Cards.PaperWalk[] walks = judged is not null ? judged.Record?.Walk is { } running ? [running] : [] : NightChangesScreen.RulesWalks(accounts!);

    // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
    var closed = accounts is null || !changes.Any(change => change.Kind == EquityBrief.Core.Paper.NightChanges.Sold && change.State.Family is not null)
        ? []
        : PaperScreen.ClosedStatementTrades(accounts, settings);

    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    var pickerStated = judged is not null && changes.Any(change => change.Kind == EquityBrief.Core.Paper.NightChanges.Sold && change.State.Family is null)
        ? SinglePageApp.PickerStatedTrades(judged)
        : null;

    EquityBrief.Core.Paper.StatementTrade? Result(EquityBrief.Core.Paper.OrderStatus state) =>
        state.Family is null ? pickerStated?.Invoke(state) is { Open: false } sold ? sold : null : PaperScreen.HeldTrade(closed, state);
    double? moves = EquityBrief.Core.Quotes.MarketStrip.Tiles[Universes.Offered.ToList().IndexOf(reading)].Series is { } series
        && (await read.StripAsync(night, MarketStripScreen.Series, MarketStripScreen.VixSessions)).Closes.GetValueOrDefault(series) is { Before: > 0 } index
            ? EquityBrief.Core.Prices.Statistic.FromRatio((index.Close - index.Before!.Value) / index.Before.Value)
            : null;

    // The operator's own trades as their account holds them, each with the shares they recorded.
    // see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
    (EquityBrief.Core.Cards.PaperTrade Trade, decimal? Shares)[] owned =
    [
        .. (accounts?.Sources.FirstOrDefault(source => source.Key == PaperScreen.YouKey)?.Trades ?? [])
            .Select(one => (one.Trade, yours.FirstOrDefault(row => row.Index == reading.Code && row.Ticker == one.Trade.Ticker && row.FillDate == one.Trade.Bought && row.Fill == one.Trade.Buy)?.Shares)),
    ];
    string[] held = [.. walks.SelectMany(walk => walk.Trades).Select(taken => taken.Trade.Ticker).Concat(owned.Select(one => one.Trade.Ticker)).Distinct(StringComparer.Ordinal)];
    var closes = new Dictionary<DateOnly, IReadOnlyDictionary<string, decimal>> { [previous] = await read.ClosesOnAsync(held, previous), [night] = await read.ClosesOnAsync(held, night) };

    decimal? CloseOn(string ticker, DateOnly on) => closes.TryGetValue(on, out var day) && day.TryGetValue(ticker, out var close) ? close : null;

    return new NightChangesView(
        reading.Code,
        night,
        previous,
        NightChangesScreen.Lines(changes, Account, companies, Result, standing),
        walks.Length == 0 ? null : EquityBrief.Core.Paper.NightChanges.Day(walks, CloseOn, previous, night),
        moves,
        pickers)
    {
        Own = EquityBrief.Core.Paper.OwnTrades.Day(owned, CloseOn, previous, night),
    };
}

// Each family's live or provisional rule's record so far on an index as of a night, as Paper trading counts it off the
// same accounts: its finished trades against the count a verdict needs, a book's months against its own, and from 22.18
// its winning trades as a breakout idea's record reads them.
async Task<IReadOnlyDictionary<string, (EquityBrief.Core.Cards.PaperProgress Progress, EquityBrief.Core.Cards.PaperWinners Winners)>> PaperProgressAsync(ReadApi read, UniverseChoice reading, DateOnly night)
{
    // An order no price filled counts toward no rule's record, and nor does a trade its account bought while it held the stock,
    // which the account's own walk marks: the accounts are read under the settings every page reads them under, worked once.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    var worked = await read.PaperWorkedAsync(reading.Code, reading.Name, reading == Universes.Large, night, StatusSettings(), yours: !copying);

    return worked.Views
        .Where(view => view.Standing is PaperAccountView.Live or PaperAccountView.Provisional && view.Progress is not null)
        .GroupBy(view => view.Family, StringComparer.Ordinal)
        .ToDictionary(
            group => group.Key,
            group => (group.First().Progress!, group.First().Winners),
            StringComparer.Ordinal);
}

// From 22.18 each family's cards with its progress, and each pick's card with its rule's winning trades.
static IReadOnlyList<FamilyCardView> WithRecords(IReadOnlyList<FamilyCardView> cards, IReadOnlyDictionary<string, (EquityBrief.Core.Cards.PaperProgress Progress, EquityBrief.Core.Cards.PaperWinners Winners)> records) =>
[
    .. cards.Select(card => records.TryGetValue(card.Family, out var record)
        ? card with
        {
            Progress = record.Progress,
            Picks = [.. card.Picks.Select(pick => pick.Card is { } held ? pick with { Card = held with { Winners = record.Winners } } : pick)],
        }
        : card with { Progress = null }),
];

// An index's paper accounts as of a night: its stored trades in one shape, each costed, walked and judged, with the
// sessions they were walked over, each stock's company and night readings, the fund's closes and each open holding's
// standing tonight.
// The AI stock picker's page as the store holds it: its rows, every member's sessions from its first night, each index's live
// rules' accounts and their trades, the three funds and the account the operator saved or the example one; Home's line reads
// it without the rules' accounts, which it does not draw. From 24.24 worked for one index: its members, its live rules and
// its fund alone.
// see: The AI stock picker picks within each index, the best quarter of the stocks it marks and at most 5
// Each of its cards' state is the account's answer from the one read of each order's state as of the newest night.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
async Task<EquityBrief.Web.App.JudgeView> JudgeViewAsync(ReadApi read, StoreLocation store, UniverseChoice within, bool withRules = true, DateOnly? drawnNight = null, bool tiles = false)
{
    var settings = (copying ? null : EquityBrief.Core.Cards.AccountFile.Read(store.DataRoot)) ?? EquityBrief.Core.Cards.AccountSettings.Example;

    // see: The AI stock picker's accounts are walked once for every page that draws them until the store is next written
    var built = await read.PickerViewAsync(within.Code, settings, withRules, drawnNight, tiles, copying, () => JudgeBuiltAsync(read, settings, within, withRules, drawnNight, tiles));

    return await read.NewestNightAsync() is { } newest
        ? JudgeScreen.Stated(built, await read.OrderStatusesAsync(within.Code, newest, StatusSettings()), within.Name)
        : built;
}

async Task<EquityBrief.Web.App.JudgeView> JudgeBuiltAsync(ReadApi read, EquityBrief.Core.Cards.AccountSettings settings, UniverseChoice within, bool withRules, DateOnly? drawnNight, bool tiles)
{
    var runs = await read.JudgeRunsAsync();
    var picks = await read.JudgePicksAsync();
    var newest = await read.NewestNightAsync();
    DateOnly[] nights = [.. runs.Select(run => run.Session).Distinct()];
    var first = nights.DefaultIfEmpty(newest ?? DateOnly.MinValue).Min();
    IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>> bars = new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>>();
    IReadOnlyDictionary<string, IReadOnlyList<double>> splits = new Dictionary<string, IReadOnlyList<double>>();

    if (nights.Length > 0)
    {
        (bars, splits) = await read.JudgeBarsAndSplitsAsync(first);
    }

    var dividends = await read.JudgeDividendsAsync(bars, splits, first);
    var deals = await read.StockDealsAsync();
    var left = new Dictionary<string, IReadOnlyDictionary<string, DateOnly>>(StringComparer.Ordinal);

    foreach (var universe in Universes.Offered)
    {
        left[universe.Code] = await read.LeftAsync(universe.Code);
    }

    var typicals = await read.JudgeTypicalsAsync(nights);
    var members = await read.JudgeMembersAsync(nights);
    var table = await read.DrawsAsync(nights);
    var costs = await read.JudgeCostsAsync(nights);
    var rules = new List<(string, EquityBrief.Core.Cards.PaperWalk)>();
    var ruleTrades = new List<(string, DateOnly, double?)>();
    var funds = new List<Func<DateOnly, decimal?>>();

    foreach (var universe in new[] { within })
    {
        if (withRules && nights.Length > 0 && newest is { } night)
        {
            var accounts = await PaperAccountsAsync(read, universe, night, settings);

            if (accounts.Combined is { } combined)
            {
                rules.Add((universe.Code, combined.Walk));
            }

            ruleTrades.AddRange(accounts.Views
                .Where(view => view.Head && view.Walk is not null)
                .SelectMany(view => view.Walk!.Trades.Where(one => one.Skipped is null && !one.LeftOut && one.Trade.Bought >= first))
                .Select(one => (one.Trade.Ticker, one.Trade.Bought, EquityBrief.Core.Judge.JudgeAccounts.ResultOf(one.Trade))));
        }

        var fund = nights.Length == 0 ? new Dictionary<DateOnly, decimal>() : await read.FundClosesAsync(PaperBooks.Fund(universe.Code), first);

        funds.Add(session => fund.TryGetValue(session, out var close) ? close : null);
    }

    decimal? RoundTrip(string ticker, DateOnly night, decimal buy) =>
        costs.TryGetValue((ticker, night), out var percent) ? EquityBrief.Core.Cards.PaperAccount.RoundTripOf(buy, null, null, null, percent, true, null) : null;

    var view = JudgeScreen.Build(within.Code, runs, picks, bars, typicals, members, rules, ruleTrades, funds, settings, RoundTrip, drawnNight: drawnNight, own: await read.PickerVersionsAsync(), partner: await read.PartnerPicksAsync(), table: table, splits: splits, dividends: dividends, deals: deals, left: left[within.Code]) with
    {
        NewsCorrectedFrom = await read.NewsCorrectedFromAsync(within.Code),
    };

    // The page's three index tiles: the chosen index's from its own view, and each other index's account worked the same
    // way with no random account, rule or fund, which its tile does not draw.
    // see: The AI stock picker picks within each index, the best quarter of the stocks it marks and at most 5
    if (!tiles)
    {
        return view;
    }

    // From the operator's correction of 2026-11-23 on a past night each tile is worked from what stood by that night: the
    // runs, the picks and the closes to it, and that night's picks.
    // see: The AI stock picker's page draws one night at a time, and its count line says what decided the number
    if (view.Past && view.Shown is { } shown)
    {
        JudgeRunRow[] runsThen = [.. runs.Where(run => run.Session <= shown)];
        JudgePickRow[] picksThen = [.. picks.Where(pick => pick.Session <= shown)];
        var barsThen = bars.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(DateOnly, double, double, double)>)[.. pair.Value.Where(row => row.Session <= shown)], StringComparer.Ordinal);

        return view with
        {
            Tiles = [.. Universes.Offered.Select(universe => JudgeScreen.Build(universe.Code, runsThen, picksThen, barsThen, typicals, members, [], [], [], settings, RoundTrip, draws: 0, drawnNight: shown, splits: splits, dividends: dividends, deals: deals, left: left[universe.Code]).Tiles[0])],
            RecordTile = view.Tiles[0],
        };
    }

    // Each index's own accounts, worked once each, are its tile and the statements the trades page sets side by side.
    // see: The AI stock picker's trades page opens on what its account made, and every figure beneath adds up to it
    var partnered = await read.PartnerPicksAsync();
    EquityBrief.Web.App.JudgeView[] each =
    [
        .. Universes.Offered.Select(universe => universe == within
            ? view
            : JudgeScreen.Build(universe.Code, runs, picks, bars, typicals, members, [], [], [], settings, RoundTrip, draws: 0, partner: partnered, splits: splits, dividends: dividends, deals: deals, left: left[universe.Code])),
    ];

    return view with
    {
        Tiles = [.. each.Select(one => one.Tiles[0])],
        Beside = [.. each.Select(one => new SinglePageApp.PickerBeside(one.Index, one.Record?.Statement, one.Partner?.Statement))],
    };
}

// The account settings the one read of each order's state works the accounts on, as the night's order changes work them:
// the operator's own, and the example account's on the read-only copy.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: The account settings live in a file of their own under the data root and in nothing the store or the logs hold
EquityBrief.Core.Cards.AccountSettings StatusSettings() =>
    (copying ? null : EquityBrief.Core.Cards.AccountFile.Read(app.Services.GetRequiredService<StoreLocation>().DataRoot)) ?? EquityBrief.Core.Cards.AccountSettings.Example;

// The trade an account holds in a stock under a family on a night, the newest it listed, from the one read of each order's state.
// see: A held trade's plan card reads the trade its account holds, and sells as its account sells
async Task<Func<string, string, EquityBrief.Core.Paper.OrderStatus?>> HeldOfAsync(ReadApi read, string index, DateOnly night)
{
    var book = await read.OrderStatusesAsync(index, night, StatusSettings());

    return book.HeldOn;
}

// The order a live rule's account placed in a stock on the night drawn, which its new idea's plan states the shares and money of.
// see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
async Task<Func<string, string, EquityBrief.Core.Paper.OrderStatus?>> PlacedOnAsync(ReadApi read, string index, DateOnly night)
{
    var book = await read.OrderStatusesAsync(index, night, StatusSettings());

    return (family, ticker) => book.OfFamily(family, ticker, night) is { StillToBuy: true } placed ? placed : null;
}

// What each strategy's account of an index was worth at the end of a night, which a plan it placed no order on is sized on.
// see: Every page gives an order the shares its strategy's own account buys
Task<EquityBrief.Core.Paper.RuleAccounts> RuleAccountsAsync(ReadApi read, UniverseChoice reading, DateOnly night) =>
    read.RuleAccountsAsync(reading, night, StatusSettings(), yours: !copying);

// Each strategy's free cash beside what every order it has waiting would cost, on the account its orders are sized on.
Task<IReadOnlyList<EquityBrief.Core.Paper.WaitingCash>> WaitingCashAsync(ReadApi read, UniverseChoice reading, DateOnly night) =>
    read.WaitingCashAsync(reading, night, StatusSettings(), yours: !copying);

Task<PaperAccounts> PaperAccountsAsync(ReadApi read, UniverseChoice reading, DateOnly night, EquityBrief.Core.Cards.AccountSettings? settings) =>
    read.AccountsAsync(reading.Code, night, settings, StatusSettings(), copying, () => WorkPaperAccountsAsync(read, reading, night, settings));

async Task<PaperAccounts> WorkPaperAccountsAsync(ReadApi read, UniverseChoice reading, DateOnly night, EquityBrief.Core.Cards.AccountSettings? settings)
{
    // The accounts worked by the core's one function over the one reader, as the worker works them.
    // see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
    var worked = await read.PaperWorkedAsync(reading.Code, reading.Name, reading == Universes.Large, night, settings, yours: !copying);
    var (sources, views, sessions, stocks) = (worked.Sources, worked.Views, worked.Sessions, worked.Stocks);
    var (planned, register, rows, provisional) = (worked.Read.Planned, worked.Read.Register, worked.Read.Rows, worked.Read.Provisional);
    Func<string, DateOnly, decimal?> Close = worked.Close;
    Func<DateOnly, decimal?> Fund = worked.Fund;
    var standings = await HoldingStandingsAsync(read, reading, night, sources, rows, register, provisional, stocks);
    var raised = await read.TrailStopsAsync(reading.Code);

    // Whether each order still waits or was bought on the night is the account's answer from the one read of each order's state.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    var statuses = await read.OrderStatusesAsync(reading.Code, night, StatusSettings());

    sources = PaperBooks.WithUntaken(sources, views, statuses);

    var stillWaiting = PlanScreen.StillWaiting(planned, night, statuses);
    var boughtToday = PlanScreen.BoughtOn(planned, night, statuses);
    var reachedToday = PlanScreen.ReachedOn(planned, night, statuses);

    // The books' orders on both the mornings each waits: an earlier night's among the orders still waiting, and tonight's reshuffle's
    // apart, the Fundamentals family's buys of the night standing among the night's ideas already.
    var ofBooks = await BookOrders.WaitingAsync(read.Paper, statuses, night);
    IReadOnlyList<WaitingOrderView> reshuffled = [.. ofBooks.Where(order => order.Listed == night && order.Family != EquityBrief.Core.Families.ImprovingRule.Name)];

    stillWaiting = [.. stillWaiting, .. ofBooks.Where(order => order.Listed < night)];
    boughtToday = [.. boughtToday, .. await BookOrders.BoughtAsync(read.Paper, statuses, night)];

    // From the operator's order of 2026-11-14 each waiting order named with its company and the night's stored close, which
    // its row states with how far above its price it stands; and each bought on the night named and given its placing card.
    if (stillWaiting.Count + boughtToday.Count + reachedToday.Count + reshuffled.Count > 0)
    {
        WaitingOrderView[] all = [.. stillWaiting, .. boughtToday, .. reachedToday, .. reshuffled];
        string[] waitingOn = [.. all.Select(order => order.Ticker).Distinct(StringComparer.Ordinal)];
        var named = await read.PaperStocksAsync(waitingOn, night);
        var lastCloses = await read.ClosesAsync(waitingOn, night);
        var tradedThen = await read.TradedThenAsync(night);

        // From the operator's correction of 2026-11-24 each with the card the night that placed it stored for the stock under its
        // setup, whose checks its card carries folded.
        var placing = new Dictionary<(DateOnly Night, string Family, string Ticker), DecisionCardView>();

        // From the 24.52 correction of 2026-11-30 the placing card carries how its plan tends to end, as every plan card does,
        // on a page the operator reads and never on the read-only copy.
        // see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked
        var placingContext = CardContext.None with { Odds = copying ? PlanOddsHeld.None : await read.PlanOddsAsync(), Register = register };

        foreach (var placedOn in all.Select(order => order.Listed).Distinct())
        {
            foreach (var row in await read.DecisionCardsAsync(reading.Code, placedOn))
            {
                placing.TryAdd((placedOn, row.Family, row.Ticker), CardScreen.View(row, placingContext));
            }
        }

        WaitingOrderView Named(WaitingOrderView order)
        {
            decimal? lastClose = lastCloses.TryGetValue((order.Ticker, night), out var last) ? tradedThen.GetValueOrDefault(order.Ticker, TradedThen.AsStored).Price(last) : null;

            return order with
            {
                Company = named.TryGetValue(order.Ticker, out var stock) ? stock.Company : null,
                LastClose = lastClose,
                Placing = placing.GetValueOrDefault((order.Listed, order.Family, order.Ticker))?.DrawnAt(night, lastClose),
            };
        }

        stillWaiting = [.. stillWaiting.Where(order => !order.IsBook).Select(Named), .. await BookOrders.WithPlansAsync(read, reading, [.. stillWaiting.Where(order => order.IsBook).Select(Named)], rows)];
        boughtToday = [.. boughtToday.Where(order => !order.IsBook).Select(Named), .. await BookOrders.WithPlansAsync(read, reading, [.. boughtToday.Where(order => order.IsBook).Select(Named)], rows)];
        reachedToday = [.. reachedToday.Select(Named)];
        reshuffled = await BookOrders.WithPlansAsync(read, reading, [.. reshuffled.Select(Named)], rows);

        // From the operator's order of 2026-11-28 each with how often its rule's past orders this far away with as long left
        // filled, or the price it was bought at where it filled on the night.
        // see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day
        var odds = await read.FillOddsAsync(reading.Code);

        stillWaiting = [.. stillWaiting.Select(order => PlanScreen.WithOdds(order, night, odds))];
    }

    var accounts = new PaperAccounts(
        sources,
        views,
        Close,
        sessions,
        stocks,
        Fund,
        standings,
        PaperScreen.Averaged(views, settings, sessions, night, Close, Fund),
        TradeGroups.Of(sources, night, Close, register, reading.Code, sessions: sessions, raised: raised) with { StillWaitingOrders = stillWaiting, ReshuffledOrders = reshuffled, BoughtTodayOrders = boughtToday, ReachedTodayOrders = reachedToday, PlacedTonight = PlanScreen.PlacedTonight(planned, night).Where(placed => placed.Value.Order.Range is null).Select(placed => placed.Key).ToHashSet(), LeftOrders = RevisionScreen.LeftOf(planned, night, sessions, sources, statuses), Revisions = RevisionTags.Of(views) })
    {
        Books = await BookLinesAsync(read, reading, night, sources, register, standings),
        Traded = worked.Traded,
        Raised = raised,
        Planned = planned,
        StillWaiting = stillWaiting,
        BoughtToday = boughtToday,
        Statuses = statuses,
    };

    // Only a page of an earlier night draws an order bought on its night and sold since.
    return boughtToday.Any(order => order.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.Sold })
        ? PaperScreen.WithStated(accounts, settings is null ? await PaperAccountsAsync(read, reading, night, StatusSettings()) : accounts, settings ?? StatusSettings())
        : accounts;
}

// From the 19.4 correction of 2026-11-07 each monthly setup's line on an index as of a night: how its live or provisional
// rule sells a holding, and each open holding's state tonight by that rule. The sector heavyweights sell at the next
// rebalance a holding no longer leading, and on a close under its 200-day average where the settings say so, their standing
// the one worked above; Quality at a fair price sells at its next reshuffle a holding that no longer qualifies, its line
// tonight its card's; and the Fundamentals family sells when a filing drops a holding below its hold score or after its
// sessions, its line tonight read off its rule's row of the night.
// see: A holding with no price stop draws how its rule sells it and whether it still qualifies tonight by its own rule
async Task<IReadOnlyDictionary<string, PaperBookLine>> BookLinesAsync(ReadApi read, UniverseChoice reading, DateOnly night, IReadOnlyList<PaperAccountSource> sources, IReadOnlyList<CandidateRow> register, IReadOnlyDictionary<string, string> standings)
{
    var large = reading == Universes.Large;
    var lines = new Dictionary<string, PaperBookLine>(StringComparer.Ordinal);
    var heads = sources.Where(account => account.Standing is PaperAccountView.Live or PaperAccountView.Provisional).ToArray();

    if (heads.FirstOrDefault(account => account.Family == EquityBrief.Core.Families.HeavyweightRule.Name) is { } heavy)
    {
        var settings = large ? EquityBrief.Core.Families.HeavyweightRule.Live : RuleRegister.HeavyweightSettingsOf(heavy.Listed, register) ?? EquityBrief.Core.Families.HeavyweightRule.Live;
        var last = heavy.Trades.Select(one => (DateOnly?)one.Trade.ListedOn).Max();
        var next = last is null ? null : EquityBrief.Core.Families.HeavyweightRule.NextRebalance(night, last, settings);

        lines[heavy.Family] = new PaperBookLine(PaperBooks.HeavyweightSells(RuleRegister.HeavyweightSales(large ? null : heavy.Listed, register), next), standings) { Next = next };
    }

    if (heads.Any(account => account.Family == EquityBrief.Core.Families.QualityRule.Name))
    {
        var card = await QualityCardAsync(read, reading.Code, night, new Dictionary<string, UniverseCell>(StringComparer.Ordinal));

        lines[EquityBrief.Core.Families.QualityRule.Name] = new PaperBookLine(
            PaperBooks.QualitySells(card.NextReshuffle),
            card.Cells.ToDictionary(cell => cell.Ticker, cell => cell.Tonight, StringComparer.Ordinal))
        {
            Next = card.NextReshuffle,
        };
    }

    if (heads.Any(account => account.Family == EquityBrief.Core.Families.ImprovingRule.Name))
    {
        var rule = await read.ImprovingCardRuleAsync(reading.Code, night);
        var setting = TonightScreen.SettingOf((await read.ImprovingNightAsync(reading.Code, night, rule))?.Settings);

        lines[EquityBrief.Core.Families.ImprovingRule.Name] = new PaperBookLine(
            PaperBooks.FundamentalsSells(setting.HoldInNine, setting.Sessions),
            (await read.ImprovingResultsAsync(reading.Code, night, rule)).ToDictionary(row => row.Ticker, row => PaperBooks.FundamentalsTonight(row.PassedChecks, row.Applied, setting.HoldInNine), StringComparer.Ordinal));
    }

    return lines;
}

// The standing tonight of each holding the family's live or provisional heavyweights account holds open, worked by the
// rule's own functions off tonight's closes as the heavyweights card works it: its return over the book's look-back
// against its sector's, the sector's fund's on the S&P 500 and the index's members' mean on the S&P 400 and 600, and its
// close against its 200-session average; a design (b) book read for no lead of its own.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
static async Task<IReadOnlyDictionary<string, string>> HoldingStandingsAsync(
    ReadApi read,
    UniverseChoice reading,
    DateOnly night,
    IReadOnlyList<PaperAccountSource> sources,
    IReadOnlyList<PaperRow> rows,
    IReadOnlyList<CandidateRow> register,
    IndexRuleSettings? provisional,
    IReadOnlyDictionary<string, PaperStockRow> stocks)
{
    var large = reading == Universes.Large;
    var head = sources.FirstOrDefault(account => account.Family == EquityBrief.Core.Families.HeavyweightRule.Name && account.Standing is PaperAccountView.Live or PaperAccountView.Provisional);
    var open = head is null ? [] : head.Trades.Where(one => one.Trade.Ended is null).Select(one => one.Trade.Ticker).Distinct(StringComparer.Ordinal).ToArray();

    if (head is null || open.Length == 0)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal);
    }

    var settings = large ? null : RuleRegister.HeavyweightSettingsOf(head.Listed, register);
    var lookBack = large
        ? EquityBrief.Core.Families.HeavyweightRule.Live.LookBack
        : settings?.LookBack ?? (provisional is not null && int.TryParse(provisional.Heavyweights.GetValueOrDefault("look-back"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sessions) ? sessions : EquityBrief.Core.Families.HeavyweightRule.LookBack);
    var fundReturn = large && EquityBrief.Core.Families.HeavyweightRule.Live.FundReturn;
    var designB = !large && RuleRegister.DesignB(head.Listed, register);
    var funds = await read.FundStandingClosesAsync([.. EquityBrief.Core.Families.GicsSectors.Funds.Values], night, lookBack, null);
    var members = fundReturn || designB ? new Dictionary<string, string?>(StringComparer.Ordinal) : await read.MemberSectorsAsync(reading.Code, night);
    var closes = await read.StockStandingClosesAsync([.. open.Concat(members.Keys).Distinct(StringComparer.Ordinal)], night, lookBack, null);

    double? SectorReturn(string? sector) =>
        sector is null ? null
        : fundReturn
            ? EquityBrief.Core.Families.GicsSectors.Funds.TryGetValue(sector, out var fund) && funds.TryGetValue(fund, out var held) ? TonightScreen.ReturnOf(held) : null
            : EquityBrief.Core.Families.HeavyweightStandings.MembersMean(members.Where(member => member.Value == sector).Select(member => closes.TryGetValue(member.Key, out var held) ? TonightScreen.ReturnOf(held) : null));

    return open.ToDictionary(
        ticker => ticker,
        ticker =>
        {
            var held = closes.GetValueOrDefault(ticker) ?? new StandingCloses(null, null, null);
            var sector = rows.Where(row => row.Book && row.Ticker == ticker && head.Keeps(row) && row.Ended is null).Select(row => row.Sector).FirstOrDefault();
            var average = stocks.TryGetValue(ticker, out var stock) ? stock.Average200 : null;

            return designB
                ? EquityBrief.Core.Families.HeavyweightStandings.NotForThisDesign
                : EquityBrief.Core.Families.HeavyweightStandings.Of(held.Now is { } now ? EquityBrief.Core.Prices.Statistic.FromPrice(now) : null, held.Back is { } back ? EquityBrief.Core.Prices.Statistic.FromPrice(back) : null, average, SectorReturn(sector)).Word;
        },
        StringComparer.Ordinal);
}

app.MapPost(SinglePageApp.AccountPostRoute, async (HttpRequest request, StoreLocation store) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was saved");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    if (Amount(form?["size"].ToString()) is not { } size || Amount(form?["risk"].ToString()) is not { } risk || Amount(form?["cap"].ToString()) is not { } cap)
    {
        return Said(false, "Nothing was saved: each of the three must be a number.");
    }

    if (EquityBrief.Core.Cards.AccountSettings.Refusal(size, risk, cap) is { } refusal)
    {
        return Said(false, "Nothing was saved: " + refusal);
    }

    EquityBrief.Core.Cards.AccountFile.Write(store.DataRoot, new EquityBrief.Core.Cards.AccountSettings(size, risk, cap));

    return Said(true, "Saved. Every rule's account and your own trades are worked from these.");
});

// A scheduled task the operator says they paused, from its row on the Run page: kept in a file under the data root, in no row of
// the store, and switching nothing in the computer's scheduler.
// see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
app.MapPost(SinglePageApp.TaskPausedRoute, async (HttpRequest request, StoreLocation store, IClock clock) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was marked");
    }

    var task = request.HasFormContentType ? (await request.ReadFormAsync())["task"].ToString() : string.Empty;

    return EquityBrief.Core.Configuration.ScheduledTasks.Pause(store.DataRoot, task, clock.UtcNow)
        ? Said(true, "Marked. Its row needs no look until the task is switched on again.")
        : Said(false, "Nothing was marked: the system needs no scheduled task of that name.");
});

// A pick's card's presses: a trade taken from it, one removed before a night has followed it, and an exit recorded.
// see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then
app.MapPost(SinglePageApp.TakenPostRoute + "{index}/{night}/{family}/{ticker}", async (string index, string night, string family, string ticker, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was taken");
    }

    if (!DateOnly.TryParseExact(night, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on))
    {
        return Said(false, "Nothing was taken: the card's night could not be read.");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
    var price = form?["price"].ToString() is { Length: > 0 } typed ? Amount(typed) : null;
    var date = form?["date"].ToString() is { Length: > 0 } dated ? Day(dated) : null;
    var shares = form?["shares"].ToString() is { Length: > 0 } counted ? Amount(counted) : null;

    if ((form?["price"].ToString() is { Length: > 0 } && price is null) || (form?["date"].ToString() is { Length: > 0 } && date is null))
    {
        return Said(false, "Nothing was taken: a fill must be a number and its date a day.");
    }

    if (form?["shares"].ToString() is { Length: > 0 } && shares is null)
    {
        return Said(false, "Nothing was taken: the shares must be a number, or left empty.");
    }

    var written = await read.TakeAsync(index, on, family, ticker, price, date, shares);

    return Said(written.Written, written.Line);
});

// How many shares a recorded trade is of, added or put right later, whether the trade is held or has ended.
// see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
app.MapPost(SinglePageApp.SharesPostRoute + "{ticker}/{takenAt}", async (string ticker, string takenAt, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("no shares were recorded");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    if (Amount(form?["shares"].ToString()) is not { } shares)
    {
        return Said(false, "No shares were recorded: how many you bought must be a number.");
    }

    var written = await read.SharesAsync(ticker, takenAt, shares);

    return Said(written.Written, written.Line);
});

app.MapPost(SinglePageApp.NotTakenPostRoute + "{ticker}/{takenAt}", async (string ticker, string takenAt, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was removed");
    }

    var written = await read.NotTakenAsync(ticker, takenAt);

    return Said(written.Written, written.Line);
});

app.MapPost(SinglePageApp.ExitPostRoute + "{ticker}/{takenAt}", async (string ticker, string takenAt, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("no exit was recorded");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    if (Amount(form?["price"].ToString()) is not { } price || Day(form?["date"].ToString()) is not { } date)
    {
        return Said(false, "No exit was recorded: its price must be a number and its date a day.");
    }

    var written = await read.ExitAsync(ticker, takenAt, price, date);

    return Said(written.Written, written.Line);
});

// The Loop page's presses: approve or decline of a proposal of an index's newest run, a decline with its reason, and
// approve of a restore of a family the live alarm flagged, each one row of the decisions table, applied by the worker.
// see: An approved change is applied by the night's own build on the index it was approved on alone
app.MapPost(SinglePageApp.LoopDecidePostRoute + "{index}/{run}/{family}", async (string index, string run, string family, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was decided");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
    var decision = form?["decision"].ToString();

    if (form?["proposal"].ToString() is not { Length: > 0 } proposal || decision is not ("approve" or "decline"))
    {
        return Said(false, "Nothing was decided: the press named no proposal or no decision.");
    }

    var written = await read.DecideAsync(index, run, family, proposal, decision == "approve", form["reason"].ToString());

    return Said(written.Written, written.Line);
});

app.MapPost(SinglePageApp.LoopRestorePostRoute + "{index}/{family}/{setting}", async (string index, string family, long setting, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was restored");
    }

    var written = await read.RestoreAsync(index, family, setting);

    return Said(written.Written, written.Line);
});

// Whether a press came from a page of this tool, by the header every press carries.
static bool FromAPage(HttpRequest request) =>
    string.Equals(request.Headers[SinglePageApp.PassHeader].FirstOrDefault(), SinglePageApp.PassHeaderValue, StringComparison.Ordinal);

static IResult Refused(string what) =>
    Results.Content(
        $"<p class=\"card-refused\" data-refused=\"header\">{what}: the request did not come from a page of this tool</p>",
        "text/html; charset=utf-8",
        statusCode: StatusCodes.Status403Forbidden);

static IResult Said(bool written, string line) =>
    Results.Content(
        $"<p class=\"card-said-line\" data-written=\"{(written ? "true" : "false")}\">{System.Net.WebUtility.HtmlEncode(line)}</p>",
        "text/html; charset=utf-8",
        statusCode: written ? StatusCodes.Status200OK : StatusCodes.Status409Conflict);

static decimal? Amount(string? text) =>
    decimal.TryParse(text?.Trim().Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;

static DateOnly? Day(string? text) =>
    DateOnly.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

// The universe screen, section 15.8, read here and composed by the app for the
// reason the name route gives: the composition is in EquityBrief.Web so the
// suite asserts the shipped path rather than a copy of it.
//
// The filters arrive in the query the shell passes through from the hash, so a
// filtered view is a link.
app.MapGet("/screens/universe", async (
    HttpRequest request,
    ReadApi read,
    MarkRenderer marks,
    SinglePageApp page) =>
{
    // The index, from configuration with the same default the worker takes, so
    // the screen and the night are over one universe rather than two, or the S&P 400 or
    // 600 where the link chose one under Universe.
    // see: One universe now, the seam for more built now
    // see: Every page reads one index at a time chosen under Universe, and every figure names its index
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var index = reading == Universes.Large ? builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC" : reading.Code;

    // The index on the newest night the listings hold, which is the night the
    // screen's figures are from.
    var members = await read.UniverseAsync(index, await read.NewestNightAsync());

    // The listing history behind the two right-hand columns and the sector
    // strip's count, over the window section 15.8 states, which the S&P 500's
    // members alone hold.
    var history = new Dictionary<string, IReadOnlyList<ListingRow>>(StringComparer.Ordinal);

    foreach (var member in members)
    {
        history[member.Ticker] = reading == Universes.Large ? await read.ListingsAsync(member.Ticker, UniverseScreen.StripSessions) : [];
    }

    // The night the column counts sessions from, and every name's next report in
    // one read rather than five hundred.
    var night = await read.NewestNightAsync();
    var events = (await read.NextReportsAsync(night ?? DateOnly.MinValue))
        .ToDictionary(row => row.Ticker, row => row.EventDate, StringComparer.Ordinal);

    // Every member's swing readings for the night, which the table's four swing columns draw.
    var readings = night is { } readOn
        ? (await read.SwingReadingsAsync(readOn)).ToDictionary(row => row.Ticker, StringComparer.Ordinal)
        : new Dictionary<string, SwingReadingRow>(StringComparer.Ordinal);

    // The S&P 500's swing filter rows and family answers of the night, which the one gate short chip and the dry-up's
    // ceiling read; from 20.11 the S&P 400's and 600's every part's answer their night stored, the first family in the one
    // order a member is one gate short of taken, and none on a night storing only the first part each member failed.
    // see: The S&P 400's and 600's nights store every part's answer for every member, the market check its own
    var large = reading == Universes.Large;
    IReadOnlyList<GateResultRow> gates = large && night is { } gatesOn ? await read.GateResultsAsync(gatesOn) : [];
    var indexShort = !large && night is { } indexOn
        ? TonightScreen.IndexCloseAcross(await read.IndexResultsAsync(reading.Code, indexOn), await read.IndexMembersAsync(reading.Code, indexOn))
        : null;
    var swingShort = large && night is { } shortOn
        ? UniverseScreen.OneShort(gates, await read.FamilyResultsAsync(shortOn))
        : (indexShort ?? []).GroupBy(cell => cell.Ticker, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (group.First().Family, group.First().Gate), StringComparer.Ordinal);

    // The short-term dip's stocks one gate short beside them, as Tonight's card of those stocks draws them, a stock one
    // gate short of an earlier family in the one order taken under that family.
    // see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades
    var dipShort = night is { } dipOn
        ? TonightScreen.DipCloseAcross(await read.DipResultsAsync(reading.Code, dipOn), await read.IndexMembersAsync(reading.Code, dipOn))
        : [];
    var oneShort = new Dictionary<string, (string Family, string Gate)>(swingShort, StringComparer.Ordinal);

    foreach (var cell in dipShort)
    {
        oneShort.TryAdd(cell.Ticker, (cell.Family, cell.Gate));
    }

    var shortRead = large || indexShort is not null || dipShort.Count > 0;

    IReadOnlyList<UniverseCell> cells =
    [
        .. UniverseScreen.Rows(members, history, events, night, readings)
            .Select(cell => oneShort.TryGetValue(cell.Ticker, out var shortOf) ? cell with { ShortFamily = shortOf.Family, ShortGate = shortOf.Gate } : cell),
    ];

    var trend = request.Query["trend"].FirstOrDefault();
    var sector = request.Query["sector"].FirstOrDefault();
    var near = request.Query["near"].FirstOrDefault();
    var sort = request.Query["sort"].FirstOrDefault();
    var perPage = request.Query["rows"].FirstOrDefault();
    var query = new UniverseScreen.Query(
        trend,
        sector,
        request.Query["q"].FirstOrDefault() is { Length: > 0 } words ? words.Trim() : null,
        near is UniverseScreen.NearSupport or UniverseScreen.NearResistance ? near : null,
        shortRead && request.Query["short"].FirstOrDefault() == "1",
        sort is not null && UniverseScreen.SortKeys.Contains(sort, StringComparer.Ordinal) ? sort : null,
        request.Query["dir"].FirstOrDefault() == "desc",
        perPage == UniverseScreen.AllRows || (int.TryParse(perPage, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) && size != UniverseScreen.PageSize && UniverseScreen.PageSizes.Contains(size)) ? perPage : null,
        int.TryParse(request.Query["page"].FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var asked) ? asked : null);

    // The page, from the hash beside the filters. The filters, the search, the chips and the sort come before the cut,
    // because the order between them is the property: a page taken from the whole table and then filtered is a short
    // page about the wrong names, and nothing on the screen contradicts it.
    var kept = UniverseScreen.Kept(cells, query, oneShort.Keys.ToHashSet(StringComparer.Ordinal));
    var shown = UniverseScreen.Paged(kept, query.Rows, query.Page);

    // The stored closes of the names the page draws and of no other, each drawn as its year line
    // beside its ticker.
    var drawn = UniverseScreen.WithYears(shown.Page, await read.ClosesAsync([.. shown.Page.Select(cell => cell.Ticker)]));

    // A tile a GICS sector: the members tonight's lists hold, the page's list on the S&P 500 and the trades the index's
    // lists kept tonight on the S&P 400 and 600, and each sector fund's return over the live heavyweights look-back.
    // see: Every page names a member's sector by the GICS sector its company fetch files
    var listedTonight = night is not { } listedOn ? new HashSet<string>(StringComparer.Ordinal)
        : large ? cells.Where(cell => cell.LastListed == listedOn).Select(cell => cell.Ticker).ToHashSet(StringComparer.Ordinal)
        : (await read.IndexTradesAsync(reading.Code, listedOn)).Where(trade => trade.Listed == listedOn).Select(trade => trade.Ticker).ToHashSet(StringComparer.Ordinal);
    var funds = night is { } fundsOn
        ? await read.FundStandingClosesAsync([.. EquityBrief.Core.Families.GicsSectors.Funds.Values], fundsOn, EquityBrief.Core.Families.HeavyweightRule.LookBack, null)
        : new Dictionary<string, StandingCloses>(StringComparer.Ordinal);
    var tiles = UniverseScreen.Tiles(
        cells,
        large,
        listedTonight,
        one => EquityBrief.Core.Families.GicsSectors.Funds.TryGetValue(one, out var fund)
            ? (fund, funds.TryGetValue(fund, out var closes) ? TonightScreen.ReturnOf(closes) : null)
            : null);

    var view = new UniverseView(
        new UniverseState(query.Search, query.Near, query.Short, query.Sort, query.Descending, query.Rows),
        kept,
        tiles,
        cells.Count(cell => cell.Sector == UniverseScreen.SectorNotOnFile),
        EquityBrief.Core.Families.HeavyweightRule.LookBack,
        shortRead,
        UniverseScreen.PageSizes,
        gates.Count > 0 ? (await FilterSettingsOf(read, gates[0].Version)).DryUpCeiling : null);

    return Results.Content(
        page.UniverseRegion(
            marks,
            cells,
            UniverseScreen.Sectors(cells),
            trend,
            sector,
            drawn,
            shown.At,
            query.Rows == UniverseScreen.AllRows ? Math.Max(1, kept.Count) : UniverseScreen.SizeOf(query.Rows),
            TonightScreen.WrittenBeforeTheCorrection(history.Values.SelectMany(rows => rows)),
            night,
            reading,
            night is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), SinglePageApp.UniverseRoute) : string.Empty,
            view,
            listedTonight),
        "text/html; charset=utf-8");
});

// The bar's search, section 15.13: every current member of the S&P 500, 400 and 600 by its ticker, whichever index the page
// reads, with its company's short name, its index and the day its research was written, and how many members each index holds.
// see: The search puts the exact ticker first and shows at most eight
app.MapGet(SinglePageApp.FindRoute, async (ReadApi read) =>
{
    var night = await read.NewestNightAsync();
    (string Code, string Word)[] indices = [.. Universes.Offered.Select(choice => (choice == Universes.Large ? builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC" : choice.Code, choice.Word))];
    var stocks = await read.FindableAsync([.. indices.Select(index => index.Code)], night);

    return Results.Content(
        SinglePageApp.FindList(
            night is { } counted ? await read.MembersByIndexAsync(counted) : new Dictionary<string, int>(),
            stocks.Select(stock => new Findable(stock.Ticker, stock.Name, stock.Researched, indices.First(index => index.Code == stock.Index).Word))),
        "application/json; charset=utf-8");
});

// The bar's light: how many rows of the Run page's list need a look, off the one function that draws that list.
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
app.MapGet(SinglePageApp.LightRoute, async (ReadApi read) =>
    Results.Content(SinglePageApp.LightSaid((await BoardAsync(read)).Count(row => row.Warns)), "application/json; charset=utf-8"));

// The sweep's report, section 15.18: the page the newest run wrote beside the store, served as it stands with
// the earlier runs linked above it, and a named run's page under the route. The surface computes none of it;
// where no run has written one, the page says so.
// see: The sweep reads the live store read-only in short reads and writes nothing to it, pausing for every night
app.MapGet(EquityBrief.Core.Sweep.SweepFolder.Route, (StoreLocation store) => SweepReportPage(store, null));
app.MapGet(EquityBrief.Core.Sweep.SweepFolder.Route + "/{run}", (StoreLocation store, string run) => SweepReportPage(store, run));

IResult SweepReportPage(StoreLocation store, string? run)
{
    var root = EquityBrief.Core.Sweep.SweepFolder.Resolve(builder.Configuration[EquityBrief.Core.Sweep.SweepFolder.Key], store.DataRoot);
    var runs = EquityBrief.Core.Sweep.SweepFolder.Runs(root);
    string? report;

    if (run is null)
    {
        report = EquityBrief.Core.Sweep.SweepFolder.NewestReport(root);
    }
    else if (EquityBrief.Core.Sweep.SweepFolder.IsRunName(run) && File.Exists(Path.Combine(root, run, EquityBrief.Core.Sweep.SweepFolder.ReportFile)))
    {
        report = Path.Combine(root, run, EquityBrief.Core.Sweep.SweepFolder.ReportFile);
    }
    else
    {
        return Results.NotFound();
    }

    if (report is null)
    {
        return Results.Content(
            "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Sweep report</title></head><body><p>No sweep has written its report yet. The sweep writes it when it finishes, or where it stopped.</p></body></html>",
            "text/html; charset=utf-8");
    }

    var links = string.Join(" ", runs.Select(name => $"<a href=\"{EquityBrief.Core.Sweep.SweepFolder.Route}/{name}\">{System.Net.WebUtility.HtmlEncode(name)}</a>"));
    var page = File.ReadAllText(report);
    var nav = $"<nav class=\"runs\" data-runs=\"{runs.Count}\">Runs: {links}</nav>";
    var at = page.IndexOf("<main>", StringComparison.Ordinal);

    return Results.Content(at < 0 ? nav + page : page.Insert(at + "<main>".Length, nav), "text/html; charset=utf-8");
}

// The researched names, section 15.8's researched region on a route of its own.
// The names holding research among the members of the index chosen under Universe: an S&P 400's or 600's current
// members where the link names one, and every other name where it names none, the S&P 500's former members among them.
// see: Every page reads one index at a time chosen under Universe, and every figure names its index
// The History page under Records: the data check's counts over the years the pull holds by class and era, the findings a
// person reads against the filings, and from 23.3 each index's members back to 2005 by how they were matched or why left out.
// see: The data check classifies every stock's pulled sessions by stated rules into a table of its own, and moves no price row
// see: The funds' older schedules are read from the trust's N-Q and N-CSR filings at each quarter end from 2004-12-31 to 2018-09-30
// see: The long history's prices are asked once a code from 2004-01-02 and kept apart from the bars, the pull's tables and every night
// see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price
// see: The History page opens on a list of its parts and each part stands on a page of its own with its long lists paged
// A part's own page reads only what it draws, and the opening reads every part for where each stands.
// see: The History page's opening and each part's page read only what they draw, kept until the store is next written
app.MapGet("/screens/history", async (string? part, string? list, int? page, string? family, ReadApi read, SinglePageApp screens) =>
{
    var opening = !SinglePageApp.IsHistoryPage(part);
    bool Draws(string named) => opening || part == named;

    return Results.Content(
        screens.HistoryRegion(
            Draws(SinglePageApp.HistoryCheckPart) ? await read.DataCheckAsync() : new DataCheckView(null, null, null, [], []),
            Draws(SinglePageApp.HistoryMembersPart) ? await read.LongMembershipAsync() : null,
            Draws(SinglePageApp.HistoryPricesPart) ? await read.LongPricesAsync() : null,
            Draws(SinglePageApp.HistoryFamiliesPart) ? await read.LongYearsAsync() : null,
            Draws(SinglePageApp.HistoryMoodPart) ? await read.NewsMoodAsync() : null,
            Draws(SinglePageApp.HistorySessionsPart) ? await read.SessionCoverageAsync() : null,
            Draws(SinglePageApp.HistoryWordsPart) ? await read.FilingWordsAsync() : null,
            part, list, page ?? 1, family),
        "text/html; charset=utf-8");
});

// From 24.6 the AI stock picker's page: its four accounts worked when the page is read, the scoreboard of its live record, the
// newest night's cards, where it looked against the rules' picks, and a replayed record apart; from 24.24 for the index
// the page is read for under Universe.
// see: The AI stock picker's picks set none of Tonight's buys before the monthly run of 2027-02-06, and nothing else of the picker waits for that run
// From the operator's correction of 2026-11-23 for one night a version ran, chosen by the night picker, the newest by default.
// see: The AI stock picker's page draws one night at a time, and its count line says what decided the number
app.MapGet("/screens/judge/{night?}", async (string? night, HttpRequest request, ReadApi read, SinglePageApp page, StoreLocation store) =>
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var selector = await read.NewestNightAsync() is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), SinglePageApp.PickerTabRoute) : string.Empty;
    DateOnly? chosen = DateOnly.TryParseExact(night, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
    var open = chosen is null ? await PickerOpenLineAsync(read, within) : string.Empty;

    return Results.Content(page.JudgeRegion(await JudgeViewAsync(read, store, within, drawnNight: chosen, tiles: true), selector + open), "text/html; charset=utf-8");
});

// The line the picker's pages draw once the picker has stored the newest night's picks on the index: the open they are for, none
// before then.
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
async Task<string> PickerOpenLineAsync(ReadApi read, UniverseChoice within) =>
    await read.PickerOpenAsync(within.Code) is { } open ? SinglePageApp.PickerOpenLine(open.Night, open.Open) : string.Empty;

// The AI stock picker's trades under its own menu: the account chosen, the trained partner's among them, its statement and
// chart, its open, waiting and closed trades beside the partner's, every list a page of ten rows; and its past nights on a
// page of their own, the past night the address names open.
// see: The AI stock picker's trades are drawn on Paper trading's own tab, every list paged at ten rows and one past night open at a time
// see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
app.MapGet("/screens/judge-trades", (HttpRequest request, ReadApi read, SinglePageApp page, StoreLocation store, IClock clock) => JudgeTradesAsync(request, read, page, store, clock, byNight: false));
app.MapGet("/screens/judge-nights", (HttpRequest request, ReadApi read, SinglePageApp page, StoreLocation store, IClock clock) => JudgeTradesAsync(request, read, page, store, clock, byNight: true));

async Task<IResult> JudgeTradesAsync(HttpRequest request, ReadApi read, SinglePageApp page, StoreLocation store, IClock clock, bool byNight)
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var selector = await read.NewestNightAsync() is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), byNight ? SinglePageApp.PickerNightsRoute : SinglePageApp.PickerTradesRoute) : string.Empty;

    int PageAt(string key) =>
        int.TryParse(request.Query[key].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var at) && at > 0 ? at : 1;

    var link = new JudgeTradesLink(
        within.Word,
        request.Query[JudgeTradesLink.AccountKey].FirstOrDefault() is { Length: > 0 } account ? account : null,
        PageAt(JudgeTradesLink.OpenKey),
        PageAt(JudgeTradesLink.WaitingKey),
        PageAt(JudgeTradesLink.ClosedKey),
        PageAt(JudgeTradesLink.NightsKey),
        DateOnly.TryParseExact(request.Query[JudgeTradesLink.NightKey].FirstOrDefault(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var opened) ? opened : null,
        byNight)
    {
        Trade = request.Query[SinglePageApp.TradeKey].FirstOrDefault(),
    };

    // Each of the picker's and the partner's buys no night's order changes listed before the open it was bought at, marked so.
    // see: The AI stock picker's and the trained partner's buys carry the order changes' mark as the rules' do
    var view =await JudgeViewAsync(read, store, within, tiles: true) with
    {
        Untold = EquityBrief.Core.Paper.OrderChanges.UntoldOn(within.Code, await read.ToldAsync(within.Code), clock.SessionZone),
    };

    return Results.Content(page.JudgeTradesRegion(view, link, selector + await PickerOpenLineAsync(read, within), byNight ? null : await read.VerdictSumsAsync(within.Code)), "text/html; charset=utf-8");
}

// What the AI stock picker learns, on the index chosen: how the parts connect, how the trained partner's newest fit held up on
// the years it never saw, the readings that mattered most by their share of its trees' decisions, its grids, the picker's own
// rules with the partner findings each reads and its test, and the weekly reviews, one section at a time.
// see: The trained partner learns the 2 weeks after each session and is judged against a thousand shuffled scorings of the years it never saw
// see: Each of the picker's own rules records the partner findings its line reads, worked by code from the line
// Reached today on the index chosen: every order and trade the session's checks saw reach its price, on the current day or
// the day the address names, the index menu keeping the day; the read-only copy's picker offering the current day and the
// 20 trading days before it.
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
app.MapGet("/screens/reached", async (HttpRequest request, ReadApi read, SinglePageApp page, IClock clock) =>
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    DateOnly? day = DateOnly.TryParseExact(request.Query[SinglePageApp.ReachedDayKey].FirstOrDefault(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var named) ? named : null;
    var route = day is { } shown ? SinglePageApp.ReachedRoute + "?" + SinglePageApp.ReachedDayKey + "=" + Cards.Day(shown) : SinglePageApp.ReachedRoute;
    var selector = await read.NewestNightAsync() is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), route) : string.Empty;

    return Results.Content(page.ReachedRegion(await read.ReachedAsync(within.Code, clock.UtcNow, clock.SessionZone, day, copying ? ReadApi.CopyDays : null, StatusSettings()), within, selector), "text/html; charset=utf-8");
});

// What changed since yesterday, the rules' accounts' and the operator's own trades' page and the AI stock picker's accounts'.
// see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
app.MapGet(SinglePageApp.PaperChangedScreen, (HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, StoreLocation store) => ChangedPageAsync(request, read, marks, page, store, pickers: false));

// The index's shared account: one lot of cash taking the orders of all six strategies, beside their own accounts.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
app.MapGet(SinglePageApp.SharedScreen, async (HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page) =>
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var (night, settings) = (await read.NewestNightAsync(), StatusSettings());
    var selector = night is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), SinglePageApp.SharedRoute) : string.Empty;

    int Page(string key) => int.TryParse(request.Query[key].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var asked) && asked > 0 ? asked : 1;

    return Results.Content(
        page.SharedRegion(marks, night is { } on ? await read.SharedAsync(within, on, settings) : null, night, within, settings.Size, new(Page(SinglePageApp.SharedCashKey), Page(SinglePageApp.SharedHeldKey), Page(SinglePageApp.SharedWaitingKey), Page(SinglePageApp.SharedSoldKey)), selector),
        "text/html; charset=utf-8");
});

// What runs on paper now: a strategy or the AI stock picker with its tests on an index, the shared accounts, or the tests waiting.
// see: Everything running lists each test as what its rule does and what the test does instead
app.MapGet(SinglePageApp.RunningScreen, async (HttpRequest request, ReadApi read, StoreLocation store) =>
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var (night, settings) = (await read.NewestNightAsync(), StatusSettings());
    var view = await read.EverythingRunningAsync(request.Query[SinglePageApp.OlderOfKey].FirstOrDefault(), night, settings, index => JudgeViewAsync(read, store, index, withRules: false), yours: !copying);
    var selector = night is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), SinglePageApp.RunningIndexRoute(view.Picked)) : string.Empty;

    return Results.Content(SinglePageApp.RunningRegion(view, within, settings.Size, selector), "text/html; charset=utf-8");
});

// One older version of a strategy, or an account the operator stopped, drawn once a strategy, an index and a version are picked.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
app.MapGet(SinglePageApp.OlderScreen, async (HttpRequest request, ReadApi read) =>
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var night = await read.NewestNightAsync();
    var strategy = request.Query[SinglePageApp.OlderOfKey].FirstOrDefault();
    var number = int.TryParse(request.Query[SinglePageApp.OlderVersionKey].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var asked) ? asked : (int?)null;
    var view = await read.OlderVersionsAsync(within, strategy, number, night, StatusSettings(), request.Query[SinglePageApp.OlderTestKey].FirstOrDefault());
    var selector = night is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), SinglePageApp.OlderIndexRoute(view.Strategy)) : string.Empty;

    return Results.Content(SinglePageApp.OlderVersionsRegion(view, within, selector, copying), "text/html; charset=utf-8");
});

// The ten stocks that rose most in a month on an index, each with the one reason our strategies did or did not make money of it.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
app.MapGet(SinglePageApp.WinnersScreen, async (HttpRequest request, ReadApi read) =>
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var view = await read.WinnersAsync(within.Code, request.Query[SinglePageApp.WinnersMonthKey].FirstOrDefault());
    var selector = await read.NewestNightAsync() is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), SinglePageApp.WinnersIndexRoute(view.Month)) : string.Empty;

    return Results.Content(SinglePageApp.WinnersRegion(view, within, selector), "text/html; charset=utf-8");
});

// Whether each strategy is worth running, which opens on why the paper trades of the settings running now lost money.
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
app.MapGet(SinglePageApp.WorthScreen, async (ReadApi read) => Results.Content(SinglePageApp.WorthRegion(await read.WorthAsync(StatusSettings())), "text/html; charset=utf-8"));

// A finished trade's replay, opened from its row, its card and the night it sold on.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
app.MapGet(SinglePageApp.ReplayScreen, (HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, StoreLocation store) => ReplayPageAsync(request, read, marks, page, store));

app.MapGet(SinglePageApp.PickerChangedScreen, (HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page, StoreLocation store) => ChangedPageAsync(request, read, marks, page, store, pickers: true));

app.MapGet("/screens/picker-learns", async (HttpRequest request, ReadApi read, SinglePageApp page) =>
{
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var selector = await read.NewestNightAsync() is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), SinglePageApp.PickerLearnsRoute) : string.Empty;
    var part = request.Query[SinglePageApp.LearnsPartKey].FirstOrDefault();
    var pair = int.TryParse(request.Query[SinglePageApp.LearnsPairKey].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var chosen) && chosen > 0 ? chosen : 1;

    var learns = await read.PickerLearnsAsync(within.Code) with { Reviews = await read.JudgeReviewsAsync() };

    return Results.Content(page.PickerLearnsRegion(learns, within, part, pair, selector), "text/html; charset=utf-8");
});

// From 24.17 the case for promotion under the Improvement loop: every running revision on each index against its variants over
// the same nights, from Paper trading's accounts walked as its page walks them, each book's own exit beside it, and a case for
// each variant meeting the rule.
// see: A background version replaces a live rule at a monthly run only where it beat it over the same nights and over the long history and closed 50 trades or a book's 12 months
app.MapGet("/screens/loop/case", async (HttpRequest request, ReadApi read, SinglePageApp page, StoreLocation store) =>
{
    var night = await read.NewestNightAsync();
    var within = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var selector = night is { } counted ? Cards.Universe(within, await read.MembersByIndexAsync(counted), SinglePageApp.CaseRoute) : string.Empty;
    var rows = new List<EquityBrief.Core.Loop.PromotionRowView>();

    if (night is { } on)
    {
        var held = copying ? null : EquityBrief.Core.Cards.AccountFile.Read(store.DataRoot);
        var register = await read.RegisteredCandidatesAsync();

        foreach (var reading in Universes.Offered)
        {
            // The accounts as they were walked are all the case reads, so no order's state and no waiting order's card is read for it; and
            // without the news check on either side, since no morning reads a variant's orders.
            // see: Each strategy runs on paper without the news check beside its account
            var accounts = await read.PaperWorkedWithoutTheNewsAsync(reading.Code, reading.Name, reading == Universes.Large, on, held ?? EquityBrief.Core.Cards.AccountSettings.Example, yours: !copying);
            var (longRules, longYears) = await read.RuleTestsAsync(reading.Code, EquityBrief.Core.Loop.LongTest.Long);

            rows.AddRange(CaseScreen.Rows(reading.Code, reading.Name, accounts, longYears, on, await CaseOwnExitsAsync(read, reading, on, register, accounts), longRules));
        }
    }

    var (tested, passed) = await read.IdeasTestedAsync();
    var (presses, answers) = await read.PromotionSwapsAsync();

    return Results.Content(page.CaseRegion(new PromotionPageView(night, read.RefusesChanges(), rows, tested, passed, await read.CaseWordsAsync(), EquityBrief.Core.Paper.PromotionSwaps.States(presses, answers)) { TakeProfit = new(await read.TakeProfitAccountsAsync(), await read.TakeProfitWordAsync(), read.TakeProfitCanBeDecided) { Stops = await read.StopAccountsAsync() }, NewsUnread = night is { } readOn && await read.NewsCheckedByAsync(readOn) }, within, selector, await LoopFrameAsync(read, within)), "text/html; charset=utf-8");
});

// The operator's word on selling at the take-profit during the day, refused before the monthly run that decides it.
// see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
app.MapPost(SinglePageApp.TakeProfitPostRoute, async (HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was decided");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    if (form?["press"].ToString() is not (EquityBrief.Core.Paper.TakeProfitVariants.DuringTheDay or EquityBrief.Core.Paper.TakeProfitVariants.AfterAClose) || form is null)
    {
        return Said(false, "Nothing was decided: the press named neither way of selling.");
    }

    var written = await read.DecideTakeProfitAsync(form["press"].ToString() == EquityBrief.Core.Paper.TakeProfitVariants.DuringTheDay);

    return Said(written.Written, written.Line);
});

// The AI judge's weekly reviews of the picker under the Improvement loop, for the index the bar's menu reads, newest first.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
app.MapGet("/screens/loop/review", async (HttpRequest request, ReadApi read, SinglePageApp page) =>
{
    var night = await read.NewestNightAsync();
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var selector = night is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), SinglePageApp.ReviewRoute) : string.Empty;

    return Results.Content(page.ReviewRegion(await read.JudgeReviewsAsync(), reading, selector, await LoopFrameAsync(read, reading)), "text/html; charset=utf-8");
});

// A press of Promote, Keep or Undo on a case: refused inside the rule freeze with nothing written, and after it written as the
// operator's word, which the next night that runs answers at its start.
// see: An approval inside the rule freeze is refused and replaces no live rule
// see: A promotion swaps a running revision and its variant at the start of the next night that runs, each carrying its own record
app.MapPost(SinglePageApp.CasePostRoute + "{index}/{family}", async (string index, string family, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was promoted");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
    var press = form?["press"].ToString() switch
    {
        "keep" => EquityBrief.Core.Paper.PromotionSwaps.Keep,
        "undo" => EquityBrief.Core.Paper.PromotionSwaps.Undo,
        _ => EquityBrief.Core.Paper.PromotionSwaps.Promote,
    };
    var undoes = long.TryParse(form?["undoes"].ToString(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var id) ? id : (long?)null;
    var written = await read.PromoteAsync(index, family, form?["variant"].ToString() ?? string.Empty, press, undoes);

    return Said(written.Written, written.Line);
});

// From 24.33 a press of Promote or Stop on one of the picker's own versions, worked against its case as the page reads it
// and always written as the operator's word, with whether it counted; the next night that runs answers one that counted.
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
app.MapPost(SinglePageApp.PickerPressRoute + "{index}/{made:int}", async (string index, int made, HttpRequest request, ReadApi read, StoreLocation store) =>
{
    if (!FromAPage(request) || Universes.ByCode(index) is not { } within)
    {
        return Refused("nothing was switched");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
    var kind = form?["press"].ToString() == "stop" ? "stop" : "promote";
    var view = await JudgeViewAsync(read, store, within);

    if (view.OwnVersions.FirstOrDefault(one => one.Made == made) is not { } version)
    {
        return Said(false, "Nothing was switched: the index holds no such version of the picker.");
    }

    var next = EquityBrief.Core.Paper.PromotionSwaps.NextNight(await read.NewestNightAsync() ?? DateOnly.MinValue);
    var written = await read.PickerPressAsync(within.Code, made, kind, version.Stands && version.Standing == "paper", version.CanStop, next);

    return Said(written.Written, written.Line);
});

// A news story marked as the wrong one for a stock, or that taken back, kept as it stood and answered with what was written.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
app.MapPost(EquityBrief.Web.Marks.WrongStory.Route + "{ticker}", async (string ticker, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was marked");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
    var written = await read.MarkStoryAsync(
        ticker,
        form?[EquityBrief.Web.Marks.WrongStory.Story].ToString() ?? string.Empty,
        form?[EquityBrief.Web.Marks.WrongStory.Wrong].ToString() != EquityBrief.Web.Marks.WrongStory.No);

    return Said(written.Written, written.Line);
});

// From 24.39 the idea box's press: the words typed written and the box's worker started as a process of its own, which reads
// them once the local model is free. Refused from anything but a page of this tool, and with nothing typed.
// see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm
app.MapPost(SinglePageApp.IdeaBoxRoute, async (HttpRequest request, ReadApi read, IDrainLauncher launcher) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was asked");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    if (await read.AskIdeaAsync(form?["words"].ToString()) is not { } press)
    {
        return Said(false, "Nothing was asked: type an idea first.");
    }

    var started = launcher.StartTheIdeaBox(press);

    return Said(true, "Written. " + started.Line);
});

// The idea box's confirm: the line the newest answer was read into written as the operator's word, tested first in the next
// Sunday run. Refused from anything but a page of this tool.
// see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm
app.MapPost(SinglePageApp.IdeaConfirmRoute + "{press}", async (long press, HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was confirmed");
    }

    var written = await read.ConfirmIdeaAsync(press);

    return Said(written.Written, written.Line);
});

// From 24.17 each book's own exit on an index as its card draws it, for the case for promotion's table: Quality at a fair
// price's and the Fundamentals family's as their cards draw them, and the sector heavyweights' from the live book's first night.
// see: Each book's own exit is walked beside its live book as a record on its card, and registers no version and draws no pick
async Task<IReadOnlyDictionary<string, OwnExitView>> CaseOwnExitsAsync(ReadApi read, UniverseChoice reading, DateOnly night, IReadOnlyList<CandidateRow> register, EquityBrief.Core.Paper.PaperWorked accounts)
{
    var exits = new Dictionary<string, OwnExitView>(StringComparer.Ordinal);

    if (await OwnExitCards.QualityOfAsync(read, reading.Code, night, register) is { } quality)
    {
        exits[EquityBrief.Core.Families.QualityRule.Name] = quality;
    }

    if (await OwnExitCards.ImprovingOfAsync(read, reading.Code, night, register) is { } improving)
    {
        exits[EquityBrief.Core.Families.ImprovingRule.Name] = improving;
    }

    if (reading == Universes.Large)
    {
        if (accounts.Views.FirstOrDefault(view => view.Family == EquityBrief.Core.Families.HeavyweightRule.Name && view.Standing == PaperAccountView.Live) is { Since: { } since }
            && await OwnExitCards.HeavyweightsAsync(read, reading.Code, null, since, night, EquityBrief.Core.Families.HeavyweightRule.Live.SoldOnLeading, EquityBrief.Core.Families.HeavyweightRule.Live.SoldUnderAverage) is { } large)
        {
            exits[EquityBrief.Core.Families.HeavyweightRule.Name] = large;
        }
    }
    else if (await read.IndexNightAsync(reading.Code, night) is { } indexNight
        && TonightScreen.IndexLiveRule(reading.Code, EquityBrief.Core.Families.HeavyweightRule.Name, register, indexNight) is { } rule
        && OwnExitCards.IndexHeavyweightLive(register, rule) is { } live
        && await OwnExitCards.HeavyweightsAsync(read, reading.Code, rule, live.Since, night, live.SoldOnLeading, live.SoldUnderAverage) is { } index)
    {
        exits[EquityBrief.Core.Families.HeavyweightRule.Name] = index;
    }

    return exits;
}

// From the 23.4 correction the marking page and its confirm: every unexplained jump and unsettled end with its evidence and a
// proposed mark, and the operator's confirm writing the marks chosen, every one shown or one alone, under the page's header.
// see: The marking page proposes a mark for each unexplained jump and unsettled end from its evidence, and writes none without the operator's confirm
app.MapGet("/screens/marking", async (ReadApi read, SinglePageApp page) =>
    Results.Content(page.MarkingRegion(await read.MarkingAsync()), "text/html; charset=utf-8"));

app.MapPost(SinglePageApp.MarkingPostRoute, async (HttpRequest request, ReadApi read) =>
{
    if (!FromAPage(request))
    {
        return Refused("nothing was marked");
    }

    var form = request.HasFormContentType ? await request.ReadFormAsync() : null;

    if (form is null)
    {
        return Said(false, "Nothing was marked: the confirm carried no marks.");
    }

    var only = form["only"].ToString();
    var marks = form.Keys
        .Where(key => key.StartsWith("m|", StringComparison.Ordinal) && (only.Length == 0 || key == "m|" + only))
        .Select(key => (Key: key[2..], Kind: form[key].ToString()))
        .Where(mark => mark.Kind.Length > 0 && mark.Key.Split('|') is { Length: 2 })
        .Select(mark => (Ticker: mark.Key.Split('|')[0], Session: mark.Key.Split('|')[1], mark.Kind))
        .ToArray();

    // From the 24.19 correction the rulings on the marks the evidence leaves to the operator, each keyed "r|" and its mark.
    // see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices
    var rulings = form.Keys
        .Where(key => key.StartsWith("r|", StringComparison.Ordinal) && (only.Length == 0 || key == "r|" + only))
        .Select(key => (Key: key[2..], Ruling: form[key].ToString()))
        .Where(mark => mark.Ruling.Length > 0 && mark.Key.Split('|') is { Length: 2 })
        .Select(mark => (Ticker: mark.Key.Split('|')[0], Session: mark.Key.Split('|')[1], mark.Ruling))
        .ToArray();

    if (rulings.Length > 0 && marks.Length == 0)
    {
        var ruled = await read.RuleMarksAsync(rulings);

        return Said(ruled.Written, ruled.Line);
    }

    var written = await read.ConfirmMarksAsync(marks);

    if (rulings.Length > 0)
    {
        var ruled = await read.RuleMarksAsync(rulings);

        return Said(written.Written || ruled.Written, written.Line + " " + ruled.Line);
    }

    return Said(written.Written, written.Line);
});

// The setup ledger's page under Universe: the summary the ledger's writers refresh for the index chosen, one family's
// newest settled setups, its first family's where the link names none, and a chosen setup's path, named in the link as
// its stock and its session.
// see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood
app.MapGet("/screens/ledger", async (HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page) =>
{
    var night = await read.NewestNightAsync();
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var selector = night is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), SinglePageApp.LedgerRoute) : string.Empty;
    var years = await read.LedgerYearsAsync(reading.Code);
    // The setup type a link names opens in place; every type's newest settled setups and readings are read for its row.
    var asked = request.Query["family"].FirstOrDefault();
    var family = years.Any(year => year.Family == asked) ? asked : null;
    var settled = new Dictionary<string, IReadOnlyList<EquityBrief.Core.Ledger.LedgerSetupRow>>(StringComparer.Ordinal);
    var links = new Dictionary<string, EquityBrief.Core.Ledger.LinkTable?>(StringComparer.Ordinal);
    var answers = new Dictionary<string, EquityBrief.Core.Ledger.AnswerTable?>(StringComparer.Ordinal);
    EquityBrief.Core.Ledger.LedgerPath? path = null;

    foreach (var one in years.Select(year => year.Family).Distinct(StringComparer.Ordinal))
    {
        settled[one] = await read.LedgerSettledAsync(reading.Code, one, 12);
        links[one] = await read.LedgerLinksAsync(reading.Code, one);
        answers[one] = await read.LedgerAnswersAsync(reading.Code, one);
    }

    // The chosen setup named as its stock and its session, the last full stop parting the two.
    if (family is not null && request.Query["setup"].FirstOrDefault() is { } chosen && chosen.LastIndexOf('.') is var cut and > 0
        && DateOnly.TryParseExact(chosen[(cut + 1)..], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var session))
    {
        path = await read.LedgerPathAsync(reading.Code, family, chosen[..cut], session, night ?? session);
    }

    var sources = await read.LedgerSourcesAsync();

    return Results.Content(page.LedgerRegion(marks, night, reading, selector, years, family, settled, path, links, answers, sources), "text/html; charset=utf-8");
});

// What every page of the Improvement loop stands under on an index: the months it holds a run for, each monthly run's dates and
// how many ideas its notebook holds.
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
static async Task<LoopFrame> LoopFrameAsync(ReadApi read, UniverseChoice reading) =>
    new(await read.LoopMonthsAsync(reading.Code), await read.MonthlyRunsAsync(), Ideas: await read.NotebookCountAsync(reading.Code))
    {
        Night = await read.NewestNightAsync(),
        TakeProfit = [.. (await read.TakeProfitAccountsAsync()).Where(account => account.Index == reading.Code)],
        TakeProfitWord = await read.TakeProfitWordAsync(),
    };

app.MapGet("/screens/loop", async (HttpRequest request, ReadApi read, MarkRenderer marks, SinglePageApp page) =>
{
    var night = await read.NewestNightAsync();
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var loopPart = request.Query["part"].FirstOrDefault();
    var selector = night is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), SinglePageApp.LoopRoute + (SinglePageApp.IsLoopPage(loopPart) ? "?part=" + loopPart : SinglePageApp.LoopFamilies.Contains(request.Query["strategy"].FirstOrDefault() ?? string.Empty) ? "?strategy=" + request.Query["strategy"].FirstOrDefault() : string.Empty)) : string.Empty;

    // The researcher's week, your ideas and every idea ever tested each on a page of its own, reading only what it draws.
    // see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
    // see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
    // see: Every idea ever tested stands open on its own page, its counts first and a search and three choices narrowing it
    if (loopPart is SinglePageApp.LoopResearchPart or SinglePageApp.LoopIdeasPart or SinglePageApp.LoopNotebookPart)
    {
        var notebookPage = int.TryParse(request.Query[NotebookAsk.PageKey].FirstOrDefault(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var askedPage) ? askedPage : 1;

        async Task<string> ResearchPageAsync()
        {
            var week = await read.ResearchAsync(reading.Code);

            return page.NeverStuckRegion(reading, await read.NeverStuckAsync(reading.Code), week?.Ideas.Count) + page.ResearchRegion(reading, week);
        }

        return Results.Content(SinglePageApp.LoopPartPage(reading, selector, loopPart, loopPart switch
        {
            SinglePageApp.LoopResearchPart => await ResearchPageAsync(),
            SinglePageApp.LoopIdeasPart => page.IdeaBoxRegion(await read.IdeaBoxAsync(), reading),
            _ => page.NotebookRegion(reading, await read.NotebookAsync(reading.Code, notebookPage, NotebookAsk.Read(key => request.Query[key].FirstOrDefault()))),
        }, await LoopFrameAsync(read, reading)), "text/html; charset=utf-8");
    }

    var months = await read.LoopMonthsAsync(reading.Code);
    var asked = request.Query["month"].FirstOrDefault();
    var month = months.Contains(asked ?? string.Empty, StringComparer.Ordinal) ? asked : months.FirstOrDefault();
    // The month's newest run, or an earlier one of it the address names.
    // see: A month tested again reads its newest run and keeps each earlier one marked with the old rules it measured
    var monthRuns = month is null ? [] : await read.LoopRunsAsync(reading.Code, month);
    var namedRun = request.Query[SinglePageApp.RunKey].FirstOrDefault();
    var run = monthRuns.FirstOrDefault(one => one.RunId == namedRun) ?? monthRuns.FirstOrDefault();
    var proposals = run is null ? [] : await read.LoopProposalsAsync(run);
    var tests = run is null ? [] : await read.LoopTestsAsync(run);
    var findings = run is null ? [] : await read.LoopFindingsAsync(run);
    var spreads = run is null ? [] : await read.LoopReadingsAsync(run);
    var models = run is null ? [] : await read.LoopModelsAsync(run);
    var ranks = night is { } ranked ? await read.LoopRanksAsync(reading.Code, ranked) : [];
    var decisions = await read.LoopDecisionsAsync(reading.Code);
    var settings = await read.LoopSettingsAsync(reading.Code);
    var alarms = await read.LoopAlarmsAsync(reading.Code);
    var newest = await read.NewestLoopRunAsync(reading.Code);

    // From 19.7 each family's rule standing on the index as its card's chips draw it, for the summary's rule today, and on the
    // S&P 400 and 600 a family standing provisional off the settings its night stored, as its card reads them.
    var large = reading == Universes.Large;
    var register = await read.RegisteredCandidatesAsync();
    var loopNight = night is not { } stored ? null : await read.IndexNightAsync(reading.Code, stored);
    var provisional = loopNight is null ? null : IndexRuleSettings.Read(loopNight.Settings);
    // Each index's rules read as its night's page reads them, as of the instant a night run again read them at, on the
    // S&P 500 off its own index's night as on the S&P 400 and 600.
    // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
    DateTimeOffset? loopAsOf = night is not { } readOn ? null : TonightScreen.ReadAsOf(loopNight, readOn);
    var chips = EquityBrief.Core.Loop.LoopDecisions.LoopFamilies.ToDictionary(
        family => family,
        family =>
        {
            var (live, _) = RuleRegister.Accounts(family, large, reading.Name, register, night ?? DateOnly.MinValue, large ? null : provisional, loopAsOf);

            return (IReadOnlyList<string>)[.. (live is not null ? RuleRegister.ChipsOf(live) : !large && provisional is not null ? RuleRegister.ProvisionalChips(family, provisional) : []).Select(chip => chip.Words)];
        },
        StringComparer.Ordinal);

    // Each strategy's revision trading now and the one that stood when the run started, and whether the run's stored words of the
    // rule it measured leave out the plan that revision buys and sells by.
    // see: A monthly test measures the rule trading at its start and the page names the revision it measured
    var standings = EquityBrief.Core.Loop.LoopDecisions.LoopFamilies.ToDictionary(
        family => family,
        family => EquityBrief.Api.Reading.LoopStandings.Of(family, large, reading.Name, register, night, large ? null : provisional, loopAsOf, run, proposals),
        StringComparer.Ordinal);

    // Each strategy's nearest change of each of the newest runs, the one drawn among them where it is an earlier one.
    var runs = EquityBrief.Core.Loop.LoopDecisions.LoopFamilies.ToDictionary(family => family, _ => new List<EquityBrief.Web.Marks.LoopNearest>(), StringComparer.Ordinal);

    foreach (var one in months.Where(one => run is not null && string.CompareOrdinal(one, run.Month) <= 0).Take(MarkRenderer.RunsDrawn).Reverse())
    {
        var ranThen = run is { } shownRun && one == shownRun.Month ? run : await read.LoopRunAsync(reading.Code, one);
        var tried = ranThen is null ? [] : ranThen == run ? proposals : await read.LoopProposalsAsync(ranThen);

        foreach (var (family, line) in runs)
        {
            line.Add(new EquityBrief.Web.Marks.LoopNearest(one, MarkRenderer.NearestOf(tried.Where(proposal => proposal.Family == family)), ranThen));
        }
    }

    // The running rule's result over the long history's later years, as the case page reads it.
    var (laterRules, laterYears) = await read.RuleTestsAsync(reading.Code, EquityBrief.Core.Loop.LongTest.Long);
    var laterLong = EquityBrief.Core.Loop.PromotionRule.RunningLong(laterRules, laterYears);

    // From 20.8 the local model's cutoff, which a proposal reading a release reading is split at, and from its correction
    // of 2026-10-19 held back by over the run's test years.
    var cutoff = await read.ModelCutoffAsync();

    // From 21.5 the families whose live rule stands registered on the index, which an approval changes by a registration.
    // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
    var standingRules = EquityBrief.Core.Candidates.CandidateFamily.Standing(ReadApi.RegisterRowsOf(register), DateTimeOffset.MaxValue);
    var registered = EquityBrief.Core.Loop.LoopDecisions.LoopFamilies
        .Where(family => EquityBrief.Core.Loop.LoopDecisions.RegistersOn(reading.Code, family, standingRules))
        .ToHashSet(StringComparer.Ordinal);

    // From 21.10 each family's versions chosen by their recent record, as the newest per-rule test on the index walked them.
    // see: A family's version is chosen each month by its recent record as a procedure judged against staying with the live rule, and an approval of it waits on the operator's word
    EquityBrief.Web.Marks.LoopChoiceView[] choices =
    [
        .. (await read.RuleTestsAsync(reading.Code)).Rules
            .Where(row => EquityBrief.Core.Loop.VersionChoices.Is(row.Rule))
            .Select(row => new EquityBrief.Web.Marks.LoopChoiceView(row.Family, row.Rule, row.Words, row.Units, row.Adjusted, row.Passed, row.Why) { Run = row.RunId }),
    ];

    // From 23.2 the month's newest verdicts across the three indices, beside each family's own.
    // see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule
    var pooled = run is null ? [] : await read.PooledAsync(run.Month);

    // From 23.8 the long history's searches and buy and sell points on the index, each a proposal.
    // see: Every price family's traded plan's buy and sell points are tested over the long history and one combination is recommended a family an index
    var longRead = await read.LongSearchAsync(reading.Code);

    // Each search beside the revision it measured and the one trading now, and today's pullback rule as a filter, which the
    // pullback's settings search is read against.
    // see: A monthly test measures the rule trading at its start and the page names the revision it measured
    longRead = ([.. longRead.Searches.Select(row => row with { Standing = EquityBrief.Api.Reading.LoopStandings.Of(row.Family, large, reading.Name, register, night, large ? null : provisional, loopAsOf, row.StartedAt, row.Current) })], longRead.Points);

    var pullbackToday = RuleRegister.Accounts(EquityBrief.Core.Families.SetupFamilies.Pullback, large, reading.Name, register, night ?? DateOnly.MinValue, large ? null : provisional, loopAsOf).Live is { } pullbackLive
        ? EquityBrief.Core.Loop.PullbackDials.Read(EquityBrief.Core.Candidates.CandidateEvaluator.Read(pullbackLive.Parameters))
        : null;

    // The tests on the long history beneath the long searches on their own page: the buy ranges, the pullbacks' search and
    // the new readings.
    var longTests = loopPart == SinglePageApp.LoopLongPart
        ? page.BuyRangeRegion(reading, await read.BuyRangesAsync(reading.Code)) + page.PullbackSearchRegion(reading, await read.PullbackSearchAsync(reading.Code) is { } searched ? searched with { Today = pullbackToday } : null) + page.RecipesRegion(reading, await read.RecipesAsync(reading.Code))
        : string.Empty;

    // The survivors on the index, a registered one's record carried across its registration: its queued picks and its
    // variant's closed trades over the nights it shares with its running revision, as the case page reads them.
    // see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens
    var survivors = await read.SurvivorsAsync(reading.Code, night);

    // The accounts are walked where a survivor is registered or the run drawn passed a change, which draws what it has done on
    // paper since it started beside today's rule.
    // see: Each change the monthly run puts to the operator draws what it has done on paper beside today's rule since it started
    Dictionary<string, PaperSince>? paperSince = null;

    // The changes each month's newest run passed on the index, each with its test years and the later runs' tests of the same change,
    // for those still running as a variant.
    // see: Each change on the Improvement loop says first whether anything is needed from the operator, and draws its newest run first
    // see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
    var earlier = new List<(EquityBrief.Core.Loop.LoopRunRow Run, EquityBrief.Core.Loop.LoopProposalRow Proposal, IReadOnlyList<EquityBrief.Core.Loop.LoopTestRow> Years, IReadOnlyList<EquityBrief.Core.Loop.ChangeTest> Later)>();
    var since = new List<(EquityBrief.Core.Loop.LoopRunRow Run, IReadOnlyList<EquityBrief.Core.Loop.LoopProposalRow> Proposals)>();

    foreach (var other in run is null ? [] : months)
    {
        if (await read.LoopRunAsync(reading.Code, other) is not { } past)
        {
            continue;
        }

        var triedThen = await read.LoopProposalsAsync(past);

        if (triedThen.Where(one => one.Passed).ToArray() is { Length: > 0 } passedThen)
        {
            var years = await read.LoopTestsAsync(past);

            foreach (var one in passedThen)
            {
                var later = new List<EquityBrief.Core.Loop.ChangeTest>();

                foreach (var (laterRun, laterTried) in since)
                {
                    if (EquityBrief.Core.Loop.ChangeNeeds.SameIn(laterTried, one) is { } same)
                    {
                        later.Add(new EquityBrief.Core.Loop.ChangeTest(laterRun, same, [.. (await read.LoopTestsAsync(laterRun)).Where(year => year.Family == same.Family && year.Proposal == same.Proposal)]));
                    }
                }

                earlier.Add((past, one, [.. years.Where(year => year.Family == one.Family && year.Proposal == one.Proposal)], later));
            }
        }

        since.Add((past, triedThen));
    }

    // The changes an earlier month's run passed whose test stands on no page, for those still running on paper.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    var putBefore = await read.PutBeforeAsync(reading.Code);

    List<StillJudged>? still = run is null && !EquityBrief.Core.Paper.OldResults.Waits() ? null : [];

    var sizedOn = StatusSettings();

    if (night is { } walked && (survivors.Any(one => one.Candidate is not null) || proposals.Any(one => one.Passed) || earlier.Count > 0 || putBefore.Count > 0))
    {
        // Without the news check on either side, since no morning reads a variant's orders.
        // see: Each strategy runs on paper without the news check beside its account
        var accounts = await read.PaperWorkedWithoutTheNewsAsync(reading.Code, reading.Name, reading == Universes.Large, walked, sizedOn, yours: !copying);
        var newsUnread = await read.NewsCheckedByAsync(walked);
        var variants = EquityBrief.Core.Loop.PromotionCases.Rows(reading.Code, reading.Name, accounts.Sources, accounts.Views, accounts.Sessions, [], walked)
            .SelectMany(row => row.Variants)
            .ToDictionary(variant => variant.Variant, StringComparer.Ordinal);

        survivors = [.. survivors.Select(one => one.Candidate is { } name && variants.TryGetValue(EquityBrief.Core.Paper.RuleRegister.Slug(name), out var variant)
            ? one with { RegisteredClosed = variant.Same.Closed, RegisteredPerDollar = variant.Same.Figure }
            : one)];

        (DateOnly Session, decimal Close)[] fundCloses = run is null && putBefore.Count == 0 ? [] :
        [
            .. accounts.Sessions.Select(session => (Session: session, Close: accounts.Fund(session))).Where(one => one.Close is not null).Select(one => (one.Session, one.Close!.Value)),
        ];

        PaperSince? OnPaper(EquityBrief.Core.Paper.PaperAccountView variant) =>
            variants.TryGetValue(variant.Key, out var shownCase) && accounts.Views.FirstOrDefault(view => view.Family == variant.Family && view.Head) is { } today
                ? new PaperSince(shownCase, variant, today, fundCloses, EquityBrief.Core.Paper.PaperBooks.Fund(reading.Code)) { NewsUnread = newsUnread }
                : null;

        if (run is { } drawn)
        {
            paperSince = new Dictionary<string, PaperSince>(StringComparer.Ordinal);

            foreach (var passed in proposals.Where(one => one.Passed))
            {
                if (accounts.Views.FirstOrDefault(view => view.Standing == EquityBrief.Core.Paper.PaperAccountView.Variant && view.Passed is { } pass && pass.Run == drawn.RunId && pass.Proposal == passed.Proposal) is { } variant
                    && OnPaper(variant) is { } stood)
                {
                    paperSince[SinglePageApp.PaperSinceKey(passed.Family, passed.Proposal)] = stood;
                }
            }

            foreach (var (past, passed, years, later) in earlier)
            {
                if (accounts.Views.FirstOrDefault(view => view.Standing == EquityBrief.Core.Paper.PaperAccountView.Variant && view.Passed is { } pass && pass.Run == past.RunId && pass.Proposal == passed.Proposal) is { } variant)
                {
                    still!.Add(new StillJudged(passed, years, past.Month, decisions.FirstOrDefault(one => one.Run == past.RunId && one.Family == passed.Family && one.Proposal == passed.Proposal), OnPaper(variant), past.RunId)
                    {
                        Later = later,
                        NextRun = SinglePageApp.NextMonthlyRun(months[0]),
                        Refused = read.RefusesChanges(),
                        Trading = standings.GetValueOrDefault(passed.Family)?.Trading,
                    });
                }
            }
        }

        // A change whose test is left out is told by the settings its variant registered, and draws the later runs' tests of it
        // that stand.
        EquityBrief.Core.Loop.LoopPass[] before = [.. putBefore.Select(one => one.Pass(reading.Code))];

        foreach (var variant in before.Length == 0 ? [] : accounts.Views.Where(view => view.Standing == EquityBrief.Core.Paper.PaperAccountView.Variant))
        {
            if (register.LastOrDefault(row => row.Candidate == variant.Words && row.Event == "registered") is not { } stated
                || EquityBrief.Core.Loop.LoopPass.Of(variant.Family, stated.Parameters, before) is not { } gave)
            {
                continue;
            }

            var put = putBefore[Array.IndexOf(before, gave)];
            var later = new List<EquityBrief.Core.Loop.ChangeTest>();

            foreach (var (laterRun, laterTried) in since.Where(one => string.CompareOrdinal(one.Run.Month, put.Month) > 0))
            {
                if (EquityBrief.Core.Loop.ChangeNeeds.SameIn(laterTried, put.Change) is { } same)
                {
                    later.Add(new EquityBrief.Core.Loop.ChangeTest(laterRun, same, [.. (await read.LoopTestsAsync(laterRun)).Where(year => year.Family == same.Family && year.Proposal == same.Proposal)]));
                }
            }

            (still ??= []).Add(new StillJudged(put.Change, [], put.Month, decisions.FirstOrDefault(one => one.Run == put.Run && one.Family == put.Change.Family && one.Proposal == put.Change.Proposal), OnPaper(variant), put.Run)
            {
                Later = later,
                NextRun = months.Count > 0 ? SinglePageApp.NextMonthlyRun(months[0]) : EquityBrief.Core.Paper.OldResults.Now?.Coming.Run ?? SinglePageApp.NextMonthlyRun(put.Month),
                Refused = read.RefusesChanges(),
                Trading = standings.GetValueOrDefault(put.Change.Family)?.Trading,
            });
        }
    }

    var onMonth = loopPart != SinglePageApp.LoopLongPart;
    var sums = run is null || !onMonth ? null : await read.VerdictSumsAsync(reading.Code);

    return Results.Content(page.LoopRegion(marks, night, reading, selector, months, run, proposals, tests, findings, spreads, models, ranks, new EquityBrief.Web.Marks.LoopDecided(decisions, settings, alarms, newest, cutoff, tests, registered, read.RefusesChanges()) { Own = EquityBrief.Api.Reading.LoopStandings.OnTheirWord(large, reading.Name, register) }, chips, choices, pooled, longRead, request.Query["strategy"].FirstOrDefault(), loopPart, await read.MonthlyRunsAsync(), paperSince, still, run is not null && onMonth, sums, await LoopFrameAsync(read, reading), standings, runs.ToDictionary(one => one.Key, one => (IReadOnlyList<EquityBrief.Web.Marks.LoopNearest>)one.Value, StringComparer.Ordinal), laterLong, loopPart == SinglePageApp.LoopLongPart ? string.Empty : page.SurvivorsRegion(reading, survivors, request.Query["strategy"].FirstOrDefault() is { } strategy && SinglePageApp.LoopFamilies.Contains(strategy, StringComparer.Ordinal) ? strategy : null), longTests, request.Query[SinglePageApp.MonthChangesKey].FirstOrDefault(), await read.MonthTestsAsync(monthRuns), sizedOn), "text/html; charset=utf-8");
});

// The Loop's badge in the menu: the proposals each index's newest run puts to the operator that hold no word yet.
app.MapGet(SinglePageApp.LoopPutRoute, async (ReadApi read) =>
{
    var put = 0;
    var cutoff = await read.ModelCutoffAsync();

    foreach (var index in Universes.Offered)
    {
        if ((await read.LoopMonthsAsync(index.Code)).FirstOrDefault() is { } month && await read.LoopRunAsync(index.Code, month) is { } run)
        {
            put += SinglePageApp.PutWithoutWord(run, await read.LoopProposalsAsync(run), new EquityBrief.Web.Marks.LoopDecided(await read.LoopDecisionsAsync(index.Code), [], [], null, cutoff, await read.LoopTestsAsync(run)));
        }
    }

    return Results.Text(put.ToString(System.Globalization.CultureInfo.InvariantCulture), "text/plain; charset=utf-8");
});

app.MapGet("/screens/researched", async (HttpRequest request, ReadApi read, SinglePageApp page) =>
{
    var reading = Universes.Of(request.Query[Universes.Query].FirstOrDefault());
    var night = await read.NewestNightAsync();
    var wider = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

    foreach (var index in Universes.Offered.Where(choice => choice != Universes.Large))
    {
        wider[index.Code] = night is { } on ? [.. (await read.IndexMembersAsync(index.Code, on)).Select(member => member.Ticker)] : [];
    }

    bool Reads(string ticker) => reading == Universes.Large
        ? !wider.Values.Any(members => members.Contains(ticker))
        : wider[reading.Code].Contains(ticker);

    // From 19.7 each report's staleness by the judge its stock's page calls, the move since it was written off the store's
    // closes, its sections out of the full set and why it was written, the list sorted by the day written or by staleness.
    var researched = (await read.ResearchedAsync()).Where(row => Reads(row.Ticker)).ToArray();
    var requests = await read.WrittenRequestsAsync();
    var closes = researched.Length == 0 ? new Dictionary<(string, DateOnly), decimal>() : await read.ClosesAsync([.. researched.Select(row => row.Ticker)], researched.Min(row => row.Written).AddDays(-10));
    var cells = new List<ResearchedCell>();

    foreach (var row in researched)
    {
        var staleness = await read.StalenessAsync(row.Ticker);

        cells.Add(new ResearchedCell(
            row.Ticker,
            row.Name,
            row.Sector,
            row.Written,
            row.Sections,
            staleness.State == EquityBrief.Core.Research.ResearchState.Stale,
            [.. staleness.Fired.Select(fired => fired.Line)],
            ResearchedScreen.Move(row.Written, closes, row.Ticker),
            EquityBrief.Core.Research.ClaimRules.Sections.Length,
            ResearchedScreen.Why(row.Written, [.. requests.Where(request => request.Ticker == row.Ticker)])));
    }

    var sort = request.Query[ResearchedScreen.SortQuery].FirstOrDefault() == ResearchedScreen.ByStaleness ? ResearchedScreen.ByStaleness : ResearchedScreen.ByWritten;

    return Results.Content(
        page.ResearchedRegion(
            ResearchedScreen.Sorted(cells, sort),
            reading,
            night is { } counted ? Cards.Universe(reading, await read.MembersByIndexAsync(counted), SinglePageApp.ResearchedRoute) : string.Empty,
            sort),
        "text/html; charset=utf-8");
});

// The queue, section 15.15, read here and composed by the app. It reads the request
// store and writes nothing: the presses that write it are the two routes above. When each
// request will be written is worked out from the queue, the passes that ran to their end,
// the peak windows the worker's prices state and the instant the page is drawn at, and
// marked in New York's time. What settled is drawn a row a
// stock and New York day over the window to the page's own day, or over every day where
// `all` asks for them, beside the passes no request names with what they cost.
// see: The queue page states when each request will be written in New York's time alone
// see: The queue page draws settled requests a row a stock and New York day over fourteen days, and the passes no request names a row a day
app.MapGet("/screens/queue", async (string? all, ReadApi read, SinglePageApp page, StoreLocation store, IClock clock) =>
{
    var (rows, times, estimate) = await QueueRead(read, clock);
    var stop = await read.DrainStoppedAsync();

    return Results.Content(
        page.QueueRegion(
        [
            .. rows.Select((row, at) => new QueuedCell(
                row.Ticker,
                row.AskedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                row.AskedFrom,
                row.Lane,
                row.State,
                row.SettledAt?.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                row.RunId,
                row.Reason,
                new QueuedTime(
                    times[at].Basis.ToString(),
                    times[at].Starts?.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    times[at].Ends?.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    QueueTimes.Words(times[at], row)),
                QueueTimes.Marked(row.AskedAt))),
        ],
        QueueScreen.Drawn(rows, await read.PaidCallSpendsAsync(), clock.SessionZone, clock.UtcNow, all is { Length: > 0 }),
        new QueueEstimate(
            estimate.Count,
            estimate.Median is { } median ? QueueTimes.Minutes(median) : null,
            estimate.Longest is { } longest ? QueueTimes.Minutes(longest) : null),
        stop is null
            ? null
            : new QueueStop(
                stop.StartedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                QueueTimes.Marked(stop.StartedAt),
                stop.Error),
        QueueTimes.Peak(QueuePrices(builder.Configuration), clock.UtcNow) is { } peak
            ? new QueuePeak(QueueTimes.Marked(peak.Ends),QueueTimes.Times(peak.Multiple))
            : null,
        OffPeakNow(rows, store, clock)),
        "text/html; charset=utf-8");
});

// The run page, section 15.10, read here and composed by the app.
//
// `/screens/run` resolves to the newest night the run log holds and
// `/screens/run/<date>` to an earlier one, which is the pair the tonight route
// already answers and which keeps `#/run/<date>` a link.
app.MapGet("/screens/run/{night?}", async (
    string? night,
    string? version,
    string? universe,
    ReadApi read,
    MarkRenderer marks,
    SinglePageApp page,
    SpendCaps caps,
    IClock clock,
    StoreLocation store,
    RouteTimes times,
    HttpContext http) =>
{
    var index = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";

    // The newest night that ran rather than the newest that listed, so a night
    // that stopped before its list is the one the page opens on.
    var asOf = night is { Length: > 0 }
        ? DateOnly.ParseExact(night, "yyyy-MM-dd", CultureInfo.InvariantCulture)
        : await read.RunNightAsync();

    if (asOf is not { } dated)
    {
        return Results.Content(
            "<p class=\"degraded\" data-night=\"none\">no night has been recorded yet</p>",
            "text/html; charset=utf-8");
    }

    // The record starts on the swing filter's first night, and a night before it is not drawn.
    // see: The dated screens open from the swing filter's first night, and no evening before it is drawn
    var first = await read.FirstFilterNightAsync();
    var held = (await read.NightsAsync()).Where(one => first is not { } from || one >= from).ToArray();

    if (first is { } start && dated < start)
    {
        return Results.Content(
            SinglePageApp.BeforeTheRecord(dated, start, SinglePageApp.RunEntry, SinglePageApp.RunRoute, SinglePageApp.RunRoute, held),
            "text/html; charset=utf-8");
    }

    // The index the page reads, chosen under Universe and kept in the link: an S&P 400's or 600's own night and setups
    // where it names one, and the S&P 500's page otherwise.
    // see: Every page reads one index at a time chosen under Universe, and every figure names its index
    var reading = Universes.Of(universe);
    var selector = Cards.Universe(reading, await read.MembersByIndexAsync(dated), SinglePageApp.RunRoute + dated.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    // The machine's health, read by one function and handed to every index's page.
    // see: The Run page draws the machine's health once, with the chosen index's night beneath it
    var machine = await RunHealthAsync(read, marks, caps, clock, store, times, dated);

    http.Items[StatusScreen.NightItem] = machine.Health.How;

    // Each strategy's account as Accounts counts it, at the newest night held up to this one; none where no strategy ran on it what it
    // runs now, since the page then counts nothing of any.
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    var standings = RunningSettings.Now.Any(one => one.Index == reading.Code && one.From <= dated)
        ? await read.StandingsAsync(reading, held.Where(one => one <= dated).DefaultIfEmpty(dated).Max(), StatusSettings(), yours: !copying)
        : null;

    if (reading != Universes.Large)
    {
        var indexNight = await read.IndexNightAsync(reading.Code, dated);
        IReadOnlyList<FamilyPickRow> indexPicks = [.. (await read.IndexPicksAsync(reading.Code, dated)).Where(pick => !RunScreen.OfTheEarlierRule(reading.Code, pick.Family))];
        // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
        var runTaken = await read.OrderStatusesAsync(reading.Code, dated, StatusSettings());
        var indexTrades = PicksScreen.TakenOnly(await read.IndexTradesAsync(reading.Code, dated), runTaken);
        var indexHoldings = await read.IndexHoldingsAsync(reading.Code, dated);
        var indexRegister = await read.RegisteredCandidatesAsync();

        // Each registered rule's record, from the index's first freeze on, and its family's setup row live beside it, the
        // register read as of the instant the night read it at where a night run again read it later.
        // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
        var indexAsOf = TonightScreen.ReadAsOf(indexNight, dated);
        var indexRecords = RunScreen.Named(
            TonightScreen.IndexRecordRows(reading, indexRegister, await read.IndexRuleTradesAsync(reading.Code, dated), dated, indexAsOf),
            indexRegister,
            dated,
            false,
            reading.Name,
            (await read.RuleTestsAsync(reading.Code)).Rules,
            indexAsOf);

        // The short-term dip's own rows, its row among the setups and its counts in how the night went.
        var runDipNight = await read.DipNightAsync(reading.Code, dated);
        var runDipPicks = await read.DipPicksAsync(reading.Code, dated);
        var runDipTrades = PicksScreen.TakenOnly(await read.DipTradesAsync(reading.Code, dated), runTaken);
        IReadOnlyList<IndexResultRow> runResults = [.. (await read.IndexResultsAsync(reading.Code, dated)).Where(result => !RunScreen.OfTheEarlierRule(reading.Code, result.Family))];

        var indexUnlisted = await read.UnlistedNamesAsync(reading.Code, dated);

        return Results.Content(
            StatusScreen.NightParts(marks, await read.LateBarsOnAsync(dated), await read.SplitNamesOnAsync(dated), await read.SplitStepsOnAsync(dated), indexUnlisted, await read.WaitingVariantsAsync()) + page.IndexRunRegion(
                marks,
                dated,
                reading,
                selector,
                await read.IndexNightsAsync(reading.Code),
                machine.Health,
                indexNight is null
                    ? null
                    : RunScreen.OfTheAccounts(
                        TonightScreen.WithDipSummary(
                            TonightScreen.IndexRun(indexNight, indexPicks, runResults, indexTrades, indexHoldings),
                            runResults,
                            await read.DipResultsAsync(reading.Code, dated),
                            runDipPicks,
                            runDipTrades,
                            dated),
                        reading.Code,
                        dated,
                        standings,
                        runTaken),
                RunScreen.OfTheAccounts(
                    TonightScreen.WithDipRun(
                        await WithImprovingRunAsync(
                            read,
                            TonightScreen.WithIndexFreezes(TonightScreen.IndexFamilyRun(indexPicks, indexTrades, indexHoldings), reading, indexRegister, indexRecords, indexNight, dated),
                            reading.Code,
                            dated),
                        runDipNight,
                        runDipPicks,
                        runDipTrades,
                        indexRegister,
                        indexAsOf),
                    reading.Code,
                    dated,
                    standings),
                RunScreen.OfTheRunningSettings(indexRecords, reading.Code, dated),
                RuleScreen.Flagged(await read.RuleNightsAsync(reading.Code, dated), dated, indexRegister, indexAsOf)),
            "text/html; charset=utf-8");
    }

    // The page list's trades as their accounts took them, a pick one never bought in no count of open or finished trades.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    var runCells = PickCells.AsTaken(
        PlannedTrades.Cells(PicksScreen.Cells(await read.PicksAsync(dated), dated), await read.PlannedTradesAsync(Universes.Large.Code, dated), dated),
        await read.OrderStatusesAsync(Universes.Large.Code, dated, StatusSettings()));

    // The reason record is over every night the store holds and not over this
    // one. A record is a property of the reason across every name it ever fired
    // for, and a record over one evening would be a statement about that
    // evening wearing the clothes of a verdict.
    var everyListing = machine.Listings;
    var nightListings = await read.ListingsAsync(dated);
    var returns = await read.ForwardReturnsAsync();
    var records = await read.ReasonRecordsAsync();
    var flips = await read.LabelReturnsAsync();

    // The market and the funnel the night drew, each read once and handed to both the pictures at the top and the tables folded
    // beneath them.
    var funnel = RunScreen.Funnel(await read.GateResultsAsync(dated), dated, await read.ListRuleAsync(dated));
    var market = RunScreen.Market(await read.MarketReadingAsync(dated));
    var picture = RunScreen.Pictured(
        dated,
        market,
        funnel is { } ran ? await read.FilterSettingsAsync(ran.Version) : null,
        await read.BreadthLineAsync(dated, MarkRenderer.BreadthLineSessions)) with { Checks = (await read.StrategyChecksAsync(Universes.Large.Code, dated))?.Checks };

    // The versions running beside the live list and tonight's picks beside the one the link names, read
    // off the shadow column: picks only, a version's outcomes waiting for its look.
    // see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
    var register = await read.RegisteredCandidatesAsync();
    var edge = EdgeScreen.Edge(register, await read.CandidateNightsAsync(), await read.CandidateSetupsAsync(), dated, clock.UtcNow);

    // The evenings the list is read over from night to night, and a variant's picks beside its, since the settings that list it now began.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    var listedSince = RunningSettings.From(reading.Code, EquityBrief.Core.Families.SetupFamilies.Pullback) ?? DateOnly.MinValue;
    IReadOnlyList<ListingRow> listedNow = [.. everyListing.Where(listing => listing.SessionDate >= listedSince)];
    IReadOnlyList<ShadowPickRow> shadowPicks = [.. (await read.ShadowPicksAsync(dated)).Where(pick => pick.Session >= listedSince)];
    var versions = RunScreen.Versions(register, edge, shadowPicks);
    var compare = RunScreen.Compare(dated, versions, register, version, shadowPicks, await read.EvaluatedOnAsync(dated), await read.GateResultsAsync(dated));

    var unlisted = await read.UnlistedNamesAsync(reading.Code, dated);

    return Results.Content(
        StatusScreen.NightParts(marks, await read.LateBarsOnAsync(dated), await read.SplitNamesOnAsync(dated), await read.SplitStepsOnAsync(dated), unlisted, await read.WaitingVariantsAsync()) + page.RunRegion(
            marks,
            dated,
            machine.Health,
            records,
            RunScreen.Tracks(records),
            RunScreen.BaseRates(returns),
            RunScreen.Nights(everyListing),
            RunScreen.Shadow(
                await read.RegisteredCandidatesAsync(),
                await read.CandidateNightsAsync(),
                await read.CandidateSetupsAsync(),
                dated,
                clock.UtcNow),
            TonightScreen.WrittenBeforeTheCorrection(await read.ListingsAsync(dated)),
            RunScreen.Orders(everyListing, dated),
            RunScreen.WithoutTheReplaced(RunScreen.Candidates(
                await read.RegisteredCandidatesAsync(),
                await read.CandidateNightsAsync(),
                await read.CandidateSetupsAsync(),
                dated,
                clock.UtcNow)),
            RunScreen.TrendVersions(
                await read.OpenVersionsAsync(LadderRules.TrendRule),
                await read.VersionLabelsAsync(LadderRules.TrendRule, dated),
                await read.LiveLabelsAsync(dated),
                await read.VersionBlocksAsync(LadderRules.TrendRule),
                flips.Returns,
                flips.Nights,
                dated),
            machine.Shape,
            market,
            funnel,
            RunScreen.Triggers(await read.TriggerReadsAsync(), machine.Priced, NewsScreen.Trigger(await read.LabellerRunsAsync())),
            RunScreen.Proposal(
                await read.LatestShapeProposalAsync(),
                await read.RegisteredCandidatesAsync(),
                await read.CandidateNightsAsync(),
                await read.CandidateSetupsAsync(),
                everyListing,
                clock.UtcNow),
            RunScreen.Overlap(listedNow, dated),
            edge,
            await read.OpenFilterVersionAsync() is { } open
                ? EdgeScreen.NearMisses(open, await read.NearMissRowsAsync(open), dated)
                : EdgeScreen.NearMisses(null, [], dated),
            held: held,
            picture: picture,
            // The live rule's own trades: the pullback's, whatever the other setups listed.
            trades: PicksScreen.Summary(PicksScreen.OfSetup(runCells, EquityBrief.Core.Families.SetupFamilies.Pullback), dated),
            fresh: RunScreen.Freshness(listedNow, dated, first),
            compare: compare,
            // The setups the page is drawn from, on a night the families drew its list, and each registered rule
            // of a new setup read over its own picks.
            setupFamilies: await read.FamilyNightAsync(dated) is null
                ? null
                : RunScreen.OfTheAccounts(
                    TonightScreen.WithDipRun(
                        await WithImprovingRunAsync(
                            read,
                            TonightScreen.WithBusinessFirst(
                                TonightScreen.FamilyRun(
                                    dated,
                                    await read.FamilyPicksAsync(dated),
                                    runCells,
                                    await read.RegisteredCandidatesAsync(),
                                    await read.FamilyTradesAsync(dated),
                                    await read.FamilyReplaysAsync()),
                                await read.IndexPicksAsync(Universes.Large.Code, dated),
                                await read.IndexTradesAsync(Universes.Large.Code, dated)),
                            Universes.Large.Code,
                            dated),
                        await read.DipNightAsync(Universes.Large.Code, dated),
                        await read.DipPicksAsync(Universes.Large.Code, dated),
                        await read.DipTradesAsync(Universes.Large.Code, dated),
                        await read.RegisteredCandidatesAsync(),
                        TonightScreen.ReadAsOf(await read.IndexNightAsync(Universes.Large.Code, dated), dated)),
                    reading.Code,
                    dated,
                    standings),
            familyRecords: RunScreen.OfTheRunningSettings(
                RunScreen.Named(
                    TonightScreen.FamilyRecordRows(await read.RegisteredCandidatesAsync(), await read.FamilyTradesAsync(dated), dated, await read.FamilyReplaysAsync()),
                    await read.RegisteredCandidatesAsync(),
                    dated,
                    true,
                    Universes.Large.Name,
                    (await read.RuleTestsAsync(Universes.Large.Code)).Rules),
                reading.Code,
                dated),
            pullback: standings?.Of(EquityBrief.Core.Families.SetupFamilies.Pullback),
            selector: selector,
            totals: RunScreen.Tracks(TonightScreen.Totals(nightListings)),
            fired: TonightScreen.Fired(nightListings),
            listedByFilter: await read.ListRuleAsync(dated) == ListRules.Filter,
            // From 19.5 the sessions written before a correction, folded here once the notice is past its age.
            // see: A correction notice older than thirty days by the newest session it affects is folded onto the Run page
            oldCorrections: [.. (await read.SessionsBeforeTheCorrectionAsync()).Where(session => session <= dated)]),
        "text/html; charset=utf-8");
}).AddEndpointFilter(async (context, next) => await ListedAsync(await next(context), context.HttpContext));

// The machine's health on one night as every index's Run page draws it, with the reads the S&P 500's own night reads again: the
// paid calls with a recorded cost, every stored listing and the shape clock.
// see: The Run page draws the machine's health once, with the chosen index's night beneath it
async Task<(RunHealth Health, PricedCalls Priced, IReadOnlyList<ListingRow> Listings, EquityBrief.Core.Filter.ShapeState? Shape)> RunHealthAsync(ReadApi read, MarkRenderer marks, SpendCaps caps, IClock clock, StoreLocation store, RouteTimes times, DateOnly dated)
{
    var index = builder.Configuration["EquityBrief:IndexCode"] ?? "GSPC";
    var priced = RunScreen.Priced(
        await read.PaidCallSpendsAsync(),
        QueuePricing(builder.Configuration) is { } prices ? (await read.PaidCallAnswersAsync()).Count(prices.IsPeak) : 0);
    var log = await read.RunLogAsync(dated);
    var stages = RunScreen.Stages(log);
    var stale = await read.StaleNamesAsync(index, dated);
    var listings = await read.ListingsAsync();

    // The store's copies as their own rows state them, read once for the checklist's two items and the line beneath it.
    var storeCopy = RunScreen.StoreCopy(await read.StoreBackupsAsync(), store.DataRoot, clock.UtcNow);

    // How the night went, from its own run log rows.
    // see: A night's state is read off its own run log rows and its tries, and the pages that state it read that one state
    var how = NightFrom(log, dated, clock, store) with { Notes = await read.NightNotesAsync(dated) };

    // The seven nights of research, and each report written over them read section by section.
    // see: The run page draws how each report's sections came out and each section's rates over the newest twenty reports, and no trial's drafts
    var week = await WeekOf(read, dated);

    // The news labeller's own rows, for its line on the night.
    var labellerRuns = await read.LabellerRunsAsync();

    // The shape clock, which the monthly run's line reads too, and the S&P 500's newest tester run with its proposals and the
    // operator's words, which the monthly run's region reads what was put from.
    var shape = RunScreen.Calibration(
        await read.GateNightsAsync(),
        await read.MarketRatiosAsync(),
        RunScreen.Firings(listings),
        await read.OpenFilterVersionAsync(),
        dated);
    var monthlyRun = (await read.LoopMonthsAsync(Universes.Large.Code)).FirstOrDefault() is { } newestMonth ? await read.LoopRunAsync(Universes.Large.Code, newestMonth) : null;
    var monthlyProposals = monthlyRun is null ? [] : await read.LoopProposalsAsync(monthlyRun);

    // The local model's cutoff and the run's test years, which a proposal reading a release reading is held back by.
    var monthlyHeld = new LoopDecided(await read.LoopDecisionsAsync(Universes.Large.Code), [], [], null, await read.ModelCutoffAsync(), monthlyRun is null ? [] : await read.LoopTestsAsync(monthlyRun));
    var refused = RunScreen.Refused(await read.RefusedDocumentsAsync(dated));
    var fellBack = RunScreen.FellBack(await read.FellBackAsync(dated));
    var spend = TonightScreen.Spend(dated, await SpentOn(read, dated), caps);

    return (
        new RunHealth(stages, RunScreen.Failed(stages))
        {
            Priced = priced,
            How = how,
            Duration = await read.NightDurationAsync(dated),
            Harness = RunScreen.Harness(PhaseReport(builder, checkout)),
            Worries = RunScreen.Worries(
                stale,
                how,
                refused,
                fellBack,
                log,
                [.. EquityBrief.Core.Providers.ModelProfiles.Jobs.Select(job => Profile(builder.Configuration, job)).OfType<EquityBrief.Core.Providers.ModelProfile>()],
                storeCopy,
                RuleScreen.Flagged(await read.RuleNightsAsync(index, dated), dated, await read.RegisteredCandidatesAsync()),
                await read.NewestMonthlyRunAsync()),
            StoreCopy = storeCopy,
            Monthly = RunScreen.Monthly(
                await read.NewestMonthlyRunAsync(),
                monthlyProposals,
                one => monthlyRun is { } tested && MarkRenderer.HeldBack(tested, one, monthlyHeld),
                (await read.RuleTestsAsync(Universes.Large.Code)).Rules,
                shape),
            Research = new ResearchPicture(
                spend,
                RunScreen.Research(week),
                NewsScreen.Line(dated, NewsScreen.RunFor(labellerRuns, dated)),
                // The quotes the name pages asked for in the night's own session, against the day's cap.
                RegularSession.On(dated, clock.SessionZone) is { } quoted ? await read.QuoteRunsAsync(quoted.Open, quoted.Close) : null),
            Spend = spend,
            Prose = TonightScreen.Prose(dated, await read.WrittenOnOrBeforeAsync(dated)),
            LocalRuns = RunScreen.LocalRuns(await read.LocalRunsAsync()),
            Reports = RunScreen.Reports(await read.ReportRowsAsync(), await read.ReportVersionsAsync(), week.Count > 0 ? week[0].Night : dated, dated),
            Stale = stale,
            Refused = refused,
            FellBack = fellBack,
            // Every page's time since the read surface started, kept in memory alone.
            RouteTimes = times.Slowest(),
            RouteTimesSince = times.Since,
        },
        priced,
        listings,
        shape);
}

// The Run page as its list draws it: each part of what it drew beneath the row it belongs to, and above the list when the newest
// night's last paper version ended.
// see: The Run page shows its board alone and each section opens in place under the row it belongs to
async Task<object?> ListedAsync(object? drawn, HttpContext http)
{
    if (drawn is not Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult { ResponseContent: { } content } page)
    {
        return drawn;
    }

    // Every code the page draws, a commit's or a fingerprint's, stands in a field that copies it. The list names the app's own
    // pages, the Ledger among them, which the read-only copy may not, so the copy draws none of it.
    // see: No page draws a code of twelve or more hexadecimal characters outside a field that copies it, and the sweep fails one that does
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    if (!copying)
    {
        var read = http.RequestServices.GetRequiredService<ReadApi>();
        var paperEnded = await read.PaperEndedAsync() is { } paper
            ? MarkRenderer.PaperVersionEnded(EquityBrief.Core.Judge.PickerMorning.PaperEnded(paper.Night, paper.Ended, app.Services.GetRequiredService<IClock>().SessionZone))
            : string.Empty;

        // The page's own head stands above the list, which the night's row would keep shut with the rest of the night.
        var (mast, night) = Cards.MastheadOf(content);

        content = mast + paperEnded + MarkRenderer.StatusBoard(await BoardAsync(read, http, night), await read.NewsSizeAsync());
    }

    return Results.Content(CopyFields.Drawn(content), page.ContentType, System.Text.Encoding.UTF8, page.StatusCode);
}

// Every row of the Run page's list: over what the page drew where the page asks, and over the newest night where the bar's light
// does, which is the night the page opens on. Both are read here, so the light counts what the list draws.
// see: The Run page opens on one board of everything that runs or checks with the rows needing a look first, and each banner opens its row
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
async Task<IReadOnlyList<StatusRow>> BoardAsync(ReadApi read, HttpContext? http = null, string? content = null)
{
    var (store, clock) = (app.Services.GetRequiredService<StoreLocation>(), app.Services.GetRequiredService<IClock>());
    var (proofs, sweeps, night) = (await read.PicksProofsAsync(), await read.SiteSweepsAsync(), await BoardNightAsync(read, http, store, clock));
    var schedule = EquityBrief.Core.Configuration.ScheduledTasks.Read(store.DataRoot);
    var notices = MorningNotices.Of(
        await read.QueueAsync(),
        OffPeakLog.Newest(store.DataRoot),
        RunScreen.StoreCopy(await read.StoreBackupsAsync(), store.DataRoot, clock.UtcNow),
        QueuePrices(builder.Configuration),
        clock.UtcNow,
        clock.SessionZone,
        await read.OrderChangesFailedAsync(),
        schedule);

    // Whether a change has merged since each sweep whose findings the page draws, by the build the sweep's own row names, or for a
    // sweep kept before its row named one, the build its night recorded.
    // see: The Run page draws the sweep's findings grouped by kind with whether a change has merged since, and its banner only each group's heading and counts
    var mergedSince = new Dictionary<SiteSweepResult, string>(ReferenceEqualityComparer.Instance);

    foreach (var standing in content is null ? [] : SiteSweepResult.Reaches.SelectMany(reach => SiteSweepResult.StandingOf(sweeps, reach)))
    {
        var built = await read.SweepBuildAsync(standing)
            ?? (standing.Night == night?.Session ? night : NightFrom(await read.RunLogAsync(standing.Night), standing.Night, clock, store))?.BuiltFrom;

        mergedSince[standing] = StatusScreen.MergedSince(built, StatusScreen.Running(), standing.Reach);
    }

    return StatusScreen.Rows(
        schedule,
        notices,
        proofs,
        sweeps,
        clock.UtcNow,
        clock.SessionZone,
        new StatusScreen.NightDrawn(night, content ?? string.Empty),
        mergedSince,
        await read.ShortChecksAsync(),
        await read.PickerFailedAsync(),
        await read.NewestNightAsync() is { } newest ? (new SiteUploadView(EquityBrief.Core.Cloudflare.SiteUpload.Read(store.DataRoot), clock.SessionZone), newest) : null,
        await read.NewsTestAsync());
}

// The night the Run page drew, as its headline states it: handed over by the page where it read it, and read off the named
// night's run log, or the newest night's, where it did not.
async Task<NightView?> BoardNightAsync(ReadApi read, HttpContext? http, StoreLocation store, IClock clock)
{
    if (http?.Items[StatusScreen.NightItem] is NightView drawn)
    {
        return drawn;
    }

    var named = http?.GetRouteValue("night") as string;
    var asOf = named is { Length: > 0 } && DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
        ? day
        : await read.RunNightAsync();

    return asOf is { } dated ? NightFrom(await read.RunLogAsync(dated), dated, clock, store) : null;
}

// The read-only copy: started with its verb and the folder to write, the surface runs on a server inside its own process
// with no socket, asks itself for each screen the copy holds as the live shell does, writes the copy into the folder and
// stops, recording no start and writing nothing to the store. Each line it prints is one the worker's report carries.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
if (copyServer is not null && copying)
{
    if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
    {
        Console.Error.WriteLine($"{PublishedSite.Verb}: name the folder the copy is written into.");
        Environment.ExitCode = 1;

        return;
    }

    await app.StartAsync();

    using var leftOut = app.Services.GetRequiredService<ReadApi>().LeavingOut();

    // After each of the session's checks Reached today alone is drawn again into the copy a whole publish wrote.
    // see: The read-only copy holds Reached today and is published again after each check, the one page of it drawing a live quote
    var reachedOnly = args.Length > 2 && args[2] == SiteCopyCommand.ReachedOnly;
    var copied = reachedOnly
        ? await SiteCopyCommand.WriteReachedAsync(copyServer.AskAsync, app.Services.GetRequiredService<ReadApi>(), Path.GetFullPath(args[1]), line => Console.WriteLine($"{PublishedSite.Verb}: {line}"))
        : await SiteCopyCommand.WriteAsync(copyServer.AskAsync, app.Services.GetRequiredService<ReadApi>(), Path.GetFullPath(args[1]), line => Console.WriteLine($"{PublishedSite.Verb}: {line}"));

    // From the operator's correction of 2026-11-26 Home and Tonight laid out in a browser beside the app's on every index,
    // each fault the ending the worker refuses the upload on.
    // see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element
    IReadOnlyList<string> unlike = copied.Files.Count == 0
        ? []
        : reachedOnly
        ? [.. copied.Faults ?? []]
        : [.. copied.Faults ?? [], .. await CopyLayout.FaultsAsync(copyServer.AskAsync, copied.AppPages ?? new Dictionary<string, string>(), Path.GetFullPath(args[1]), line => Console.WriteLine($"{PublishedSite.Verb}: {line}"))];

    await app.StopAsync();

    foreach (var fault in unlike)
    {
        Console.WriteLine(PublishedSite.UnlikeLine + fault);
    }

    foreach (var refusal in copied.Refused)
    {
        Console.WriteLine($"{PublishedSite.Verb}: not held: {refusal}");
    }

    foreach (var (index, reports, versions) in copied.Reports)
    {
        Console.WriteLine($"{PublishedSite.Verb}: reports: {index}: {reports} reports, {versions} versions");
    }

    // From 22.17 each leak of the method by its file and its text, and the ending the worker refuses the upload on.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    foreach (var leak in copied.Leaks ?? [])
    {
        Console.WriteLine($"{PublishedSite.Verb}: leaks the method: {leak}");
    }

    Console.WriteLine(PublishedSite.NightLine(copied.Night, copied.Files.Count));
    Environment.ExitCode = copied.Files.Count == 0 ? 1 : copied.Leaks is { Count: > 0 } ? PublishedSite.Leaked : unlike.Count > 0 ? PublishedSite.Unlike : 0;

    return;
}

// A branch build's server is refused on the live store before it writes a row there or serves a page from it.
// see: A branch build is served over a copy of the store, and its server refuses to start on the live store
if (BranchBuild.Refusal(
        checkout,
        app.Services.GetRequiredService<StoreLocation>().DatabaseFile,
        System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyConfigurationAttribute>(typeof(Program).Assembly)?.Configuration,
        BranchBuild.BranchOf(checkout)) is { } refused)
{
    Console.Error.WriteLine(refused);
    Environment.ExitCode = BranchBuild.Refused;

    return;
}

// The picks proof, read once and printed, recording no start.
if (copyServer is not null && proving)
{
    await app.StartAsync();

    var (status, answer) = await copyServer.AskAsync(PicksProof.Route + "?fresh=1&format=both");

    await app.StopAsync();

    // From the operator's order of 2026-11-25, item 3, the proof worked after the night is kept under the data root, which its
    // page then reads as stored rather than working it again.
    var said = string.Empty;

    if (status == 200)
    {
        using var both = System.Text.Json.JsonDocument.Parse(answer);

        said = both.RootElement.GetProperty("text").GetString() ?? string.Empty;

        var keptProof = Path.Combine(app.Services.GetRequiredService<StoreLocation>().DataRoot, PicksProof.StoredFile);

        File.WriteAllText(keptProof, both.RootElement.GetProperty("html").GetString() ?? string.Empty);

        // The result the worker's step stores, kept beside the page.
        if (both.RootElement.TryGetProperty("result", out var result) && result.ValueKind == System.Text.Json.JsonValueKind.String)
        {
            var keptResult = Path.Combine(app.Services.GetRequiredService<StoreLocation>().DataRoot, EquityBrief.Core.Paper.PicksProofResult.KeptFile);

            File.WriteAllText(keptResult, result.GetString());
        }
    }

    Console.Write(status == 200 ? said : FormattableString.Invariant($"{PicksProof.Verb}: its page answered {status}, so no proof was worked\n"));
    Environment.ExitCode = status == 200 && said.Contains(PicksProof.Tally + " 0\n", StringComparison.Ordinal) ? 0 : PicksProof.Mismatched;

    return;
}

// The site sweep, worked once and kept under the data root with what it reached, recording no start.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
if (copyServer is not null && sweeping)
{
    await app.StartAsync();

    var read = app.Services.GetRequiredService<ReadApi>();

    using var leftOut = read.LeavingOut();

    var clock = app.Services.GetRequiredService<IClock>();
    var worked = clock.UtcNow;
    var newest = await read.NewestNightAsync();
    var books = new Dictionary<string, OrderStatusBook?>(StringComparer.Ordinal);

    async Task<OrderStatusBook?> StatusesAsync(string index)
    {
        if (!books.TryGetValue(index, out var book))
        {
            books[index] = book = newest is not { } night ? null
                : Universes.ByCode(index) is { } size ? await read.StatusesWithTheSharedAsync(size, night, StatusSettings())
                : await read.OrderStatusesAsync(index, night, StatusSettings());
        }

        return book;
    }

    SiteSweepResult result;

    if (newest is not { } swept)
    {
        Console.WriteLine($"{SiteSweep.Verb}: the store holds no night, so no page is swept");
        result = new SiteSweepResult(DateOnly.MinValue, worked, SiteSweepResult.NotRun, 0, 0, []);
    }
    else if (await read.SchemaBehindAsync() is { } behind)
    {
        // A store behind the build draws every screen as the line saying it needs migrating, which is no page to sweep.
        Console.WriteLine($"{SiteSweep.Verb}: the store's schema is behind the build's ({behind.Store} against {behind.Checkout}), so no page is swept");
        result = new SiteSweepResult(swept, worked, SiteSweepResult.NotRun, 0, 0, []);
    }
    else
    {
        // The main screens drawn first, as the operator's surface draws them after the night, so each page is timed as it answers,
        // and each answer held to the end of the last job that finished before they were drawn.
        var lastJobEnded = await read.LastJobEndedAsync();
        var mainPages = sweepReach == SiteSweepResult.MainPages ? await read.MainPagesAsync(swept, StatusSettings()) : null;
        var redrawRoot = app.Services.GetRequiredService<StoreLocation>().DataRoot;
        var redraw = await SiteSweep.RedrawWaitAsync(() => EquityBrief.Core.Configuration.RunningWork.Redraws(redrawRoot), () => clock.UtcNow, wait => Task.Delay(wait), clock.SessionZone);

        Console.WriteLine($"{SiteSweep.Verb}: {redraw.Kind}: {SiteSweepResult.Line(redraw)}");

        var (main, _) = await RedrawMainScreensAsync(() => false, mainPages is null ? null : SiteSweep.MainPagesDrawnFirst);

        Console.WriteLine(FormattableString.Invariant($"{SiteSweep.Verb}: {main.Count} main screens drawn in {main.Sum(one => one.Took.TotalMinutes):0.0} minutes, the slowest ")
            + string.Join(", ", main.OrderByDescending(one => one.Took).Take(5).Select(one => FormattableString.Invariant($"{one.Address} in {one.Took.TotalSeconds:0.0} s"))));

        var sweepRoot = app.Services.GetRequiredService<StoreLocation>().DataRoot;
        var stopFor = SiteSweep.StopFor(sweepRoot, clock, EquityBrief.Core.Time.NightTime.Usual(await read.NightRunIdsAsync()));

        // The wait for every other run to end before the slow pages are timed again, bounded and given up where the night is due.
        // see: A page is held to 3 seconds as timed with nothing else running, its time first drawn after the night kept beside it
        async Task<bool> QuietAsync()
        {
            var until = clock.UtcNow + SiteSweep.QuietWait;

            while (!SiteSweep.NothingElseRuns(EquityBrief.Core.Configuration.RunningWork.Held(sweepRoot)))
            {
                if (clock.UtcNow >= until || stopFor() is not null)
                {
                    return false;
                }

                await Task.Delay(TimeSpan.FromSeconds(30));
            }

            return true;
        }

        var sweep = await SiteSweep.RunAsync(
            copyServer.AskAsync,
            StatusesAsync,
            MainScreens.EarliestNight(await read.NightsAsync()),
            line => Console.WriteLine($"{SiteSweep.Verb}: {line}"),
            mainPages is null ? SitePresses.Of(swept) : null,
            copyServer.PressAsync,
            stopFor,
            lastJobEnded,
            // The newest night as each drawing names it, which every page answered from a drawing is held to.
            await read.RunNightAsync(),
            read.VerdictSumsAsync,
            QuietAsync,
            mainPages,
            figures: read.StoredFiguresAsync,
            nightsPages: SiteSweep.NightsPages(main),
            indexOf: async (ticker, on) => await read.IndexOfAsync(ticker, on is { } asked ? await read.NewestNightAsync(asked) ?? asked : swept),
            rules: RunningRule.Of(await read.RegisteredCandidatesAsync(), swept),
            older: SiteSweep.OlderRule.Of(await read.RegisteredCandidatesAsync(), clock.UtcNow),
            onPaper: await read.RunningHeldAsync(swept),
            marketChecks: read.StrategyChecksAsync);

        // Each main screen past the limit as first drawn, Run and the Homes aside and each night's page opened by its date, drawn
        // again once nothing else runs and held to the limit by that drawing, as every other page is by its second answer.
        // see: A main screen is held to 3 seconds as drawn again with nothing else running, and a page first drawn past 10 seconds is kept for later
        // see: An earlier night's Home, Plans and Run are held to 3 seconds by the page opened as Run and the Homes are
        var opened = sweep.Pages.Select(page => page.Address).ToHashSet(StringComparer.Ordinal);
        var askedAgain = SiteSweep.DrawnAgainAsked(main, opened);
        IReadOnlyList<(string Address, TimeSpan Took)> again = [];
        var alone = true;

        if (askedAgain.Count > 0 && sweep.Stopped is null)
        {
            alone = await QuietAsync();
            Console.WriteLine(FormattableString.Invariant($"{SiteSweep.Verb}: {askedAgain.Count} main screens past {SiteSweep.Limit.TotalSeconds:0} seconds as first drawn, drawn again {(alone ? SiteSweep.Alone : SiteSweep.NotAlone)}"));
            (again, _) = await RedrawMainScreensAsync(() => false, askedAgain, drawnAgain: true);
        }

        var drawnSlow = SiteSweep.DrawnSlow(main, again, alone, sweep.Stopped is not null, opened);
        var drawnTimes = SiteSweep.DrawnTimes(main);
        var later = SiteSweep.Later(main, sweep.Pages);

        foreach (var finding in drawnSlow.Concat(drawnTimes).Concat(later))
        {
            Console.WriteLine($"{SiteSweep.Verb}: {finding.Kind}: {SiteSweepResult.Line(finding)}");
        }

        IReadOnlyList<SiteSweepFinding> findings = [.. drawnSlow, .. sweep.Findings, .. drawnTimes, .. later, redraw];

        result = new SiteSweepResult(swept, worked, SiteSweepResult.OutcomeOf(findings), sweep.Pages.Count, sweep.Assertions + main.Count + again.Count, findings);
    }

    await app.StopAsync();
    result = result with { Reach = sweepReach, Build = StatusScreen.BuildAt(AppContext.BaseDirectory) ?? StatusScreen.Running() };

    if (result.Night != DateOnly.MinValue)
    {
        var keptSweep = Path.Combine(app.Services.GetRequiredService<StoreLocation>().DataRoot, SiteSweepResult.KeptFile);

        File.WriteAllText(keptSweep, result.Json());
    }

    Console.WriteLine(FormattableString.Invariant($"{SiteSweep.Verb}: {result.Night:yyyy-MM-dd} {result.Outcome}, {result.Screens} screens drawn, {result.Assertions} assertions made, {result.Raised.Count} finding(s)"));
    Environment.ExitCode = result.Outcome == SiteSweepResult.Clean ? 0 : SiteSweep.Found;

    return;
}

// One run log row for each start of the surface, which is the grain SCHEMA declares
// and what section 15.10's run page reads. Written after the host is built so a
// store that cannot be opened fails the start rather than a request.
await app.Services.GetRequiredService<ReadApi>().RecordStartAsync(
    ReadApi.StartRunId(app.Services.GetRequiredService<IClock>().UtcNow),
    "the read surface started");

app.Run();

// So the suite can reach the host's composition. A test project referencing a
// top-level program needs the generated class to be visible.
public partial class Program;
