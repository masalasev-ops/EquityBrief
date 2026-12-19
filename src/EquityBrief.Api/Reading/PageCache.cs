using System.Collections.Concurrent;
using System.Globalization;
using EquityBrief.Core.Time;

namespace EquityBrief.Api.Reading;

// From the operator's answer of 2026-12-02 on the sweep's slow pages: the store changes after a night, the picker and a fill
// check, so the screens drawn right after each are kept and answer at once while nothing has been written since, saying when
// they were drawn. A screen written over since is drawn from the store as it stands, and where that drawing passes the wait
// below its newest drawing answers instead, saying so, and the new one replaces it once done. A screen never drawn waits for
// its drawing. One drawing of a screen runs at a time, and at most two of all screens behind answers already given, so a page
// left open never piles drawings onto the night's disk. A press that writes drops every drawing, so no screen answers a press
// with how it stood before it. It keeps drawings in memory alone and writes no store.
// see: A screen answers with its newest drawing and says when it was drawn, and the main screens are drawn again after each night and fill check
// While the night writes, a kept drawing answers at once and none is drawn behind it.
// see: A press has its page drawn afresh before the page shows again, and every page says when it was drawn
// see: A page waiting for a newer drawing names the run it waits for, and none is drawn behind a kept page while the night writes
// Each drawing names the newest night as its drawing began, and once no night holds its lock a drawing naming another night than
// the newest is never the answer: the page is drawn for the ask however long that takes, and says it was drawn just now.
// see: A page is never answered from a drawing of an earlier night than the newest, and the sweep fails one that is
public sealed class PageCache(IClock clock, TimeZoneInfo zone, Func<string?>? standing = null, TimeSpan? waits = null, Func<(string Words, bool Night)?>? going = null, Func<Task<DateOnly?>>? newest = null)
{
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(2.5);

    // The screens kept beside those drawn again after each night and fill check, the newest drawn first.
    public const int Kept = 128;

    public const int Behind = 2;

    readonly ConcurrentDictionary<string, Drawing> drawings = new(StringComparer.Ordinal);

    readonly ConcurrentDictionary<string, Lazy<Task<Drawing?>>> drawing = new(StringComparer.Ordinal);

    readonly ConcurrentDictionary<string, bool> main = new(StringComparer.Ordinal);

    readonly SemaphoreSlim behind = new(Behind, Behind);

    int presses;

    // One screen as drawn: its status, its type, its body, when it was drawn and what it was drawn from, as `standing` named
    // the store, the files beside it and the day before its drawing began, and the newest night then, none where a night held its
    // lock or no night was read.
    public sealed record Drawing(int Status, string? ContentType, byte[] Body, DateTimeOffset DrawnAt, string? Standing = null, DateOnly? Night = null);

    // A screen's answer: its drawing; whether it was drawn before it was asked for; whether nothing has been written since; and
    // where something has, the run its newer drawing waits for, none where none is going.
    public sealed record Answered(Drawing Answer, bool Earlier, bool Stands, (string Words, bool Night)? Going = null);

    // How many presses have written since the surface started.
    public int Presses => Volatile.Read(ref presses);

    // A press that wrote, told before its answer leaves, since the page asks for itself again the moment it has that answer: no
    // drawing made before it answers again, and one being drawn when it landed is not kept.
    public void Pressed()
    {
        Interlocked.Increment(ref presses);
        drawings.Clear();
    }

    // A screen's newest drawing as it is kept, whatever has been written since: a part of a page opened is read out of it, so the
    // page and what opens in it are one reading of the store.
    // see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
    public Drawing? Newest(string key) => drawings.GetValueOrDefault(key);

    // A screen's answer: the kept drawing where nothing has been written since; otherwise its drawing where it comes within the
    // wait; otherwise its newest earlier drawing, the new one going on behind; and with none earlier, its drawing however long
    // it takes.
    public async Task<Answered> AnswerAsync(string key, Func<Task<Drawing>> draw, TimeSpan? wait = null)
    {
        if (drawings.GetValueOrDefault(key) is { Standing: { } drawnFrom } stands && drawnFrom == standing?.Invoke())
        {
            return new Answered(stands, true, true);
        }

        var run = going?.Invoke();

        if (run is { Night: true } && drawings.GetValueOrDefault(key) is { } before)
        {
            return new Answered(before, true, false, run);
        }

        if (newest is not null && drawings.GetValueOrDefault(key) is { } earlier && earlier.Night != await newest())
        {
            return new Answered(await Running(key, draw, limited: false) ?? await draw(), false, false);
        }

        var running = Running(key, draw, limited: true);
        var kept = drawings.GetValueOrDefault(key);

        if (kept is null)
        {
            return new Answered(await running ?? await draw(), false, false);
        }

        var done = await Task.WhenAny(running, Task.Delay(wait ?? waits ?? Wait));

        // A drawing that fails within the wait fails the screen as it always has; only one still drawing is answered for.
        if (done == running)
        {
            return await running is { } fresh ? new Answered(fresh, false, false) : new Answered(kept, true, false, run);
        }

        _ = running.ContinueWith(failed => _ = failed.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        return new Answered(kept, true, false, run);
    }

    // One of the main screens drawn again where what it was drawn from has been written since, and kept whatever is drawn after
    // it.
    public async Task RedrawAsync(string key, Func<Task<Drawing>> draw)
    {
        main[key] = true;

        if (drawings.GetValueOrDefault(key) is { Standing: { } drawnFrom } && drawnFrom == standing?.Invoke())
        {
            return;
        }

        await Running(key, draw, limited: false);
    }

    Task<Drawing?> Running(string key, Func<Task<Drawing>> draw, bool limited)
    {
        // A drawing begun before a press is another drawing than one begun after it.
        var pressed = Presses;
        var asked = pressed.ToString(CultureInfo.InvariantCulture) + "|" + key;

        // A drawing starts only once it is held as running, so one that ends at once is removed and never left behind answering
        // every later ask with the page as it stood then.
        return drawing.GetOrAdd(asked, _ => new Lazy<Task<Drawing?>>(() => StartAsync(asked, key, pressed, draw, limited && drawings.ContainsKey(key)))).Value;
    }

    async Task<Drawing?> StartAsync(string asked, string key, int pressed, Func<Task<Drawing>> draw, bool limited)
    {
        // Off the asker's thread, so an answer waits no longer than its wait for a drawing that works before it first awaits.
        await Task.Yield();

        if (limited && !await behind.WaitAsync(0))
        {
            drawing.TryRemove(asked, out _);

            return null;
        }

        try
        {
            var from = standing?.Invoke();
            var night = newest is null || going?.Invoke() is { Night: true } ? null : await newest();
            var fresh = await draw() with { Standing = from, Night = night };

            if (fresh.Status == 200 && pressed == Presses)
            {
                drawings[key] = fresh;

                foreach (var old in drawings.Where(pair => !main.ContainsKey(pair.Key)).OrderByDescending(pair => pair.Value.DrawnAt).Skip(Kept).Select(pair => pair.Key).ToArray())
                {
                    drawings.TryRemove(old, out _);
                }
            }

            return fresh;
        }
        finally
        {
            drawing.TryRemove(asked, out _);

            if (limited)
            {
                behind.Release();
            }
        }
    }

    public DateTimeOffset Now => clock.UtcNow;

    // The line a screen answers with: drawn just now where it was drawn for the ask, and otherwise when it was drawn, in New York's
    // time, its day named where it is not today, and whether anything has been written since; and the night its drawing names.
    public string DrawnLine(Answered answered)
    {
        var drawnAt = answered.Answer.DrawnAt;
        var there = TimeZoneInfo.ConvertTime(drawnAt, zone);
        var now = TimeZoneInfo.ConvertTime(clock.UtcNow, zone);
        var day = there.Date == now.Date ? string.Empty : " on " + there.ToString("ddd d MMM", CultureInfo.InvariantCulture);
        var time = EquityBrief.Web.Marks.DateWords.Clock(drawnAt);

        var named = answered.Answer.Night is { } of ? " data-night=\"" + of.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\"" : string.Empty;

        return "<p class=\"page-earlier" + (!answered.Earlier || answered.Stands ? " stands" : string.Empty) + "\" data-drawn-at=\"" + drawnAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) + "\" data-stands=\"" + (!answered.Earlier ? "now" : answered.Stands ? "true" : "false") + "\"" + named + ">"
            + (!answered.Earlier ? "Drawn just now" : "Drawn at " + time + day)
            + (!answered.Earlier ? ".</p>"
                : answered.Stands ? ". Nothing has changed since.</p>"
                : answered.Going is { Night: true } night ? ". Something has changed since. A newer page will be drawn after " + night.Words + " finishes.</p>"
                : answered.Going is { } run ? ". Something has changed since, and a newer page is being drawn, which takes longer while " + run.Words + " goes; it will be drawn again after that finishes.</p>"
                : ". Something has changed since, and a newer page is being drawn now; open this page again to see it.</p>");
    }
}
