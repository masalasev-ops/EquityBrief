using System.Text.Json;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: the bar's line saying the surface runs a newer build than the tab was drawn from, in the machine's browser over
// the shell as it is served, every answer naming its build as the surface sends it or as a test plants it.
// see: A tab drawn from an older build than the surface runs says a newer version is running, with its reload on a press
public partial class ReadSurface
{
    // The shell and each address it asks for, answered by the surface over a store with the headers the surface sent, the build an
    // answer names put in place of the surface's own where a test plants one, and taken away where it plants an empty one.
    static Func<string, Task<(int Status, string Type, byte[] Body, IReadOnlyList<KeyValuePair<string, string>> Headers)?>> BuildServed(HttpClient client, Func<string, string?> planted, Action<string>? asked = null) => async url =>
    {
        if (!url.StartsWith(BarOrigin + "/", StringComparison.Ordinal))
        {
            return null;
        }

        var path = new Uri(url).PathAndQuery;

        asked?.Invoke(path);

        using var answered = await client.GetAsync(path);

        var build = planted(path) ?? (answered.Headers.TryGetValues(SinglePageApp.BuildHeader, out var named) ? named.Single() : string.Empty);

        return (
            (int)answered.StatusCode,
            answered.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8",
            await answered.Content.ReadAsByteArrayAsync(),
            build.Length == 0 ? [] : [new(SinglePageApp.BuildHeader, build)]);
    };

    const string NewerRead = """
        const newerLine = () => ({ shown: !document.getElementById('newer').hidden, words: document.getElementById('newer').textContent, press: document.getElementById('newer-reload').tagName });
        """;

    // Every answer of the surface names the build it runs, the shell's line holds that build and is hidden, and the read-only
    // copy's shell carries neither the line nor the header's name.
    [Fact]
    public async Task EveryAnswerOfTheSurfaceNamesItsBuildAndTheShellsLineHoldsItHidden()
    {
        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        Assert.False(string.IsNullOrWhiteSpace(SinglePageApp.Build));

        foreach (var path in new[] { "/", "/screens/queue", SinglePageApp.LightRoute })
        {
            using var answered = await client.GetAsync(path);

            Assert.True(answered.Headers.TryGetValues(SinglePageApp.BuildHeader, out var named), $"{path} names no build");
            Assert.Equal([SinglePageApp.Build], named);
        }

        var shell = await client.GetStringAsync("/");

        Assert.Contains($"<div class=\"m-newer\" id=\"newer\" role=\"status\" data-build=\"{SinglePageApp.Build}\" hidden>A newer version is running: <button type=\"button\" id=\"newer-reload\">reload</button></div></header>", shell, StringComparison.Ordinal);

        var copy = SiteCopy.Shell(CopyNight, new Dictionary<string, string>(StringComparer.Ordinal) { ["#/"] = "screens/tonight.html" });

        Assert.DoesNotContain("id=\"newer\"", copy, StringComparison.Ordinal);
        Assert.DoesNotContain(SinglePageApp.BuildHeader, copy, StringComparison.Ordinal);
    }

    // The tab over answers naming its own build draws no line; over answers naming another it draws the one line and reloads only on
    // the press, the shell asked again once pressed; and over answers naming none, as the read-only copy's, it draws no line.
    [Fact]
    public async Task ATabSaysANewerVersionIsRunningWhereAnAnswerNamesAnotherBuildAndReloadsOnlyOnThePress()
    {
        const string Read = "(async () => {" + BarHand + LightRead + NewerRead + """
              await until(() => light().words !== 'Checking' && stands('queue'));
              await new Promise((done) => setTimeout(done, 300));
              const drawn = newerLine();
              if (drawn.shown) { setTimeout(() => document.getElementById('newer-reload').click(), 1000); }
              return JSON.stringify(drawn);
            })()
            """;

        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var (case_, planted, shown) in new (string, Func<string, string?>, bool)[]
        {
            ("its own build", _ => null, false),
            ("another build", path => path.StartsWith("/screens/", StringComparison.Ordinal) ? "a-newer-build" : null, true),
            ("no build", path => path.StartsWith("/screens/", StringComparison.Ordinal) ? string.Empty : null, false),
        })
        {
            var shells = 0;

            await using var browser = await PageBrowser.OpenWithHeadersAsync(BuildServed(client, planted, path => { if (path == "/") { Interlocked.Increment(ref shells); } }));

            Assert.True(browser is not null, "no browser was found to open the bar in, so nothing of it was read");

            var line = JsonDocument.Parse(await browser.EvaluateAsync(BarOrigin + "/" + SinglePageApp.QueueRoute, SiteCopy.Windows[0], Read)).RootElement;

            Assert.True(line.GetProperty("shown").GetBoolean() == shown, $"{case_}: {line}");
            Assert.Equal(1, Volatile.Read(ref shells));

            if (shown)
            {
                Assert.Equal(("A newer version is running: reload", "BUTTON"), (line.GetProperty("words").GetString(), line.GetProperty("press").GetString()));

                var waited = System.Diagnostics.Stopwatch.StartNew();

                while (Volatile.Read(ref shells) < 2 && waited.Elapsed < TimeSpan.FromSeconds(20))
                {
                    await Task.Delay(50);
                }

                // The shell asked once more, for the reload the press asked for.
                Assert.Equal(2, Volatile.Read(ref shells));
            }
        }
    }
}
