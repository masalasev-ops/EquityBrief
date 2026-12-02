using System.Collections.Concurrent;
using System.Globalization;
using EquityBrief.Core.Time;

namespace EquityBrief.Api.Reading;

// From the operator's correction of 2026-12-01, item 6: a screen is drawn from the store as it stands, and while a drawing takes
// longer than the wait below, as it does on a spinning disk while a night writes or just after one, the newest drawing of the
// same screen answers instead, saying when it was drawn, and the new drawing replaces it once done. A screen never drawn waits
// for its drawing. One drawing of a screen runs at a time, and at most two of all screens behind answers already given, so a
// page left open never piles drawings onto the night's disk. It keeps drawings in memory alone, the newest few, and writes no
// store.
// see: A screen whose drawing passes 20 seconds answers with its newest drawing and says when that was drawn, and the new one replaces it
public sealed class PageCache(IClock clock, TimeZoneInfo zone)
{
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(20);

    // The screens kept, the newest drawn first.
    public const int Kept = 64;

    public const int Behind = 2;

    readonly ConcurrentDictionary<string, Drawing> drawings = new(StringComparer.Ordinal);

    readonly ConcurrentDictionary<string, Task<Drawing?>> drawing = new(StringComparer.Ordinal);

    readonly SemaphoreSlim behind = new(Behind, Behind);

    // One screen as drawn: its status, its type, its body and when it was drawn.
    public sealed record Drawing(int Status, string? ContentType, byte[] Body, DateTimeOffset DrawnAt);

    // A screen's answer: its drawing where it comes within the wait; otherwise its newest earlier drawing with the line saying
    // when, the new one going on behind; and with none earlier, its drawing however long it takes.
    public async Task<(Drawing Answer, bool Earlier)> AnswerAsync(string key, Func<Task<Drawing>> draw, TimeSpan? wait = null)
    {
        var running = drawing.GetOrAdd(key, _ => StartAsync(key, draw));
        var kept = drawings.GetValueOrDefault(key);

        if (kept is null)
        {
            return (await running ?? await draw(), false);
        }

        var done = await Task.WhenAny(running, Task.Delay(wait ?? Wait));

        // A drawing that fails within the wait fails the screen as it always has; only one still drawing is answered for.
        if (done == running)
        {
            return await running is { } fresh ? (fresh, false) : (kept, true);
        }

        _ = running.ContinueWith(failed => _ = failed.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        return (kept, true);
    }

    async Task<Drawing?> StartAsync(string key, Func<Task<Drawing>> draw)
    {
        // The drawing is held as running before any of it runs, so one that ends at once is never left behind as running.
        await Task.Yield();

        var limited = drawings.ContainsKey(key);

        if (limited && !await behind.WaitAsync(0))
        {
            drawing.TryRemove(key, out _);

            return null;
        }

        try
        {
            var fresh = await draw();

            if (fresh.Status == 200)
            {
                drawings[key] = fresh;

                foreach (var old in drawings.OrderByDescending(pair => pair.Value.DrawnAt).Skip(Kept).Select(pair => pair.Key).ToArray())
                {
                    drawings.TryRemove(old, out _);
                }
            }

            return fresh;
        }
        finally
        {
            drawing.TryRemove(key, out _);

            if (limited)
            {
                behind.Release();
            }
        }
    }

    public DateTimeOffset Now => clock.UtcNow;

    // The line an earlier drawing answers with, in New York's time.
    public string EarlierLine(DateTimeOffset drawnAt) =>
        "<p class=\"page-earlier\" data-drawn-at=\"" + drawnAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) + "\">"
        + "Drawn at " + TimeZoneInfo.ConvertTime(drawnAt, zone).ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant().Replace(" ", " ", StringComparison.Ordinal)
        + ". The store is busy, so this page is the newest drawing of it while a newer one is drawn; open it again in a minute.</p>";
}
