using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the correction of 2026-12-04 to 24.57 the site sweep times every press as it times every page, made of a stock no list
// holds so none writes; and a press writes as soon as the reads under way have ended.
// see: The sweep makes every press of a stock no list holds, and one past 3 seconds is a finding as a slow page is
// see: A press keeps its place in line, so it writes as soon as the reads under way have ended
public partial class ReadSurface
{
    sealed class CountedStarts : IDrainLauncher
    {
        public int Count { get; private set; }

        public DrainStart Start()
        {
            Count++;

            return new(true, "started");
        }
    }

    static async Task<(int Status, string Body)> PressedAsync(HttpClient client, SitePress press)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, press.Route) { Content = new FormUrlEncodedContent(press.Form) };

        request.Headers.Add(SinglePageApp.PassHeader, SinglePageApp.PassHeaderValue);

        using var answer = await client.SendAsync(request);

        return ((int)answer.StatusCode, await answer.Content.ReadAsStringAsync());
    }

    // Every row of every table but the run log, which the surface's own start writes, so a press that wrote anything moves it.
    static string RowsHeld(string file)
    {
        using var connection = new SqliteConnection($"Data Source={file};Mode=ReadOnly;Pooling=False");

        connection.Open();

        IReadOnlyList<string> Read(string sql)
        {
            using var command = connection.CreateCommand();

            command.CommandText = sql;

            using var reader = command.ExecuteReader();
            var rows = new List<string>();

            while (reader.Read())
            {
                rows.Add(string.Join("|", Enumerable.Range(0, reader.FieldCount).Select(at => reader.IsDBNull(at) ? "null" : reader.GetValue(at).ToString())));
            }

            return rows;
        }

        return string.Join("\n", Read("SELECT name FROM sqlite_master WHERE type = 'table' AND name <> 'run_log' ORDER BY name;").Select(table => table + ":" + string.Join(";", Read($"SELECT * FROM \"{table}\";"))));
    }

    // Every press the surface maps is made by the sweep or stands on the list of those left out; each reaches its own refusal and not
    // the page's header, starts nothing, writes no row and leaves the account's file as it was.
    [Fact]
    public async Task TheSweepMakesEveryPressTheSurfaceOffersAndNoneOfThemWritesOrStartsAnything()
    {
        using var store = SweptNight();
        using var factory = new Host(store.Root);
        var launched = new CountedStarts();
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IDrainLauncher>(launched)));
        using var client = host.CreateClient();
        var presses = SitePresses.Of(DateOnly.Parse(StatesDay, System.Globalization.CultureInfo.InvariantCulture));

        string[] mapped =
        [
            .. host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
                .Where(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("POST") == true)
                .Select(endpoint => "/" + endpoint.RoutePattern.RawText!.TrimStart('/')),
        ];

        static string Opening(string route) => route.Split('{')[0];

        // The longest mapped opening a press's route starts with is its route.
        string RouteOf(string press) => mapped.Where(route => press.StartsWith(Opening(route), StringComparison.Ordinal)).OrderByDescending(route => Opening(route).Length).First();

        Assert.Equal(21, mapped.Length);
        Assert.Equal(4, SitePresses.NotMade.Count);
        Assert.Equal(
            mapped.Order(StringComparer.Ordinal),
            presses.Select(press => RouteOf(press.Route)).Concat(SitePresses.NotMade.Select(route => mapped.Single(one => Opening(one) == route))).Order(StringComparer.Ordinal));

        var before = RowsHeld(store.DatabaseFile);

        foreach (var press in presses)
        {
            var (status, body) = await PressedAsync(client, press);

            Assert.True(status is 200 or 400 or 404 or 409, $"{press.Words} answered {status}: {body}");
            Assert.DoesNotContain("data-refused=\"header\"", body, StringComparison.Ordinal);
            Assert.DoesNotContain("data-written=\"true\"", body, StringComparison.Ordinal);
            Assert.DoesNotContain("data-started=\"true\"", body, StringComparison.Ordinal);
        }

        Assert.Equal(before, RowsHeld(store.DatabaseFile));
        Assert.Equal(0, launched.Count);
        Assert.Null(EquityBrief.Core.Cards.AccountFile.Read(store.Root));
    }

    // A press past the limit, one that answers 500 and one that fails are each a finding named by what it does; the rest are none, and
    // a slow press is a slow page's kind.
    [Fact]
    public async Task TheSweepFindsASlowPressAndOneThatFails()
    {
        var presses = SitePresses.Of(new DateOnly(2026, 10, 5));
        var took = new List<string>();

        var found = await SitePresses.TimeAsync(
            presses,
            async press =>
            {
                if (press.Route.StartsWith(SinglePageApp.WithdrawRoute, StringComparison.Ordinal))
                {
                    await Task.Delay(SiteSweep.Limit + TimeSpan.FromMilliseconds(300));
                }

                return press.Route.StartsWith(SinglePageApp.UnwatchPostRoute, StringComparison.Ordinal) ? (500, string.Empty)
                    : press.Route == SinglePageApp.MarkingPostRoute ? throw new InvalidOperationException("the store is locked")
                    : (409, string.Empty);
            },
            (press, _) => took.Add(press.Words));

        Assert.Equal(presses.Select(press => press.Words), took);
        Assert.Equal(3, found.Count);
        Assert.Contains(found, finding => finding is { Kind: SiteSweepResult.Slow } && finding.Page.StartsWith("The press taking a report out of the queue (", StringComparison.Ordinal) && finding.Words.EndsWith("past the 3 allowed", StringComparison.Ordinal));
        Assert.Contains(found, finding => finding is { Kind: SiteSweepResult.Links, Words: "it answered 500" } && finding.Page.StartsWith("The press taking a stock off the watch list (", StringComparison.Ordinal));
        Assert.Contains(found, finding => finding is { Kind: SiteSweepResult.Links, Words: "it answered 500" } && finding.Page.StartsWith("The press confirming marks (", StringComparison.Ordinal));
    }

    // Reads that overlap without a gap, as a page drawn beside another is: a press started among them is written before the last of
    // them begins, the store's own wait holding its place where a retry of its own gives it up between tries.
    [Fact]
    public async Task APressBesideOverlappingReadsIsWrittenAsSoonAsTheReadsUnderWayHaveEnded()
    {
        using var store = SweptNight();
        var read = new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions());
        using var done = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var started = new TaskCompletionSource();
        var reads = 0;

        // Four readers, each holding its read for 200 ms and taking the next at once, so at every moment one of them is under way.
        Task Reader(int at) => Task.Run(async () =>
        {
            await Task.Delay(at * 50);

            while (!done.IsCancellationRequested)
            {
                using var connection = new SqliteConnection($"Data Source={store.DatabaseFile};Mode=ReadOnly;Pooling=False");

                connection.Open();

                using var wait = connection.CreateCommand();

                wait.CommandText = "PRAGMA busy_timeout = 8000;";
                wait.ExecuteNonQuery();

                using var held = connection.BeginTransaction(deferred: true);
                using var command = connection.CreateCommand();

                command.Transaction = held;
                command.CommandText = "SELECT COUNT(*) FROM listing;";
                command.ExecuteScalar();

                if (Interlocked.Increment(ref reads) == 8)
                {
                    started.TrySetResult();
                }

                await Task.Delay(200);
            }
        });

        Task[] readers = [.. Enumerable.Range(0, 4).Select(Reader)];

        await started.Task;

        var timer = System.Diagnostics.Stopwatch.StartNew();
        var written = await read.UnwatchAsync("NONE_SUCH");
        var took = timer.Elapsed;

        await done.CancelAsync();
        await Task.WhenAll(readers);

        Assert.False(written.Written);
        Assert.True(took < TimeSpan.FromSeconds(3), $"the press took {took.TotalSeconds:0.0} s beside reads of 0.2 s");
    }
}
