using System.Text;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's correction of 2026-12-01, item 6: a screen is drawn from the store as it stands, and where that drawing
// passes the wait it answers with its newest drawing and the line saying when that was drawn, the new drawing replacing it
// once done; a screen never drawn waits for its own; and no more than two drawings run behind answers already given.
// see: A screen whose drawing passes 20 seconds answers with its newest drawing and says when that was drawn, and the new one replaces it
public partial class ReadSurface
{
    static PageCache.Drawing Drawn(string body, DateTimeOffset at) => new(200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(body), at);

    [Fact]
    public async Task AScreenWhoseDrawingPassesTheWaitAnswersWithItsNewestDrawingAndSaysWhenItWasDrawn()
    {
        // 02:28 UTC on 2 Dec is 9:28 pm in New York.
        var at = new DateTimeOffset(2026, 12, 2, 2, 28, 0, TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var cache = new PageCache(clock, clock.SessionZone);
        var wait = TimeSpan.FromMilliseconds(200);

        // A screen never drawn waits for its drawing, however long.
        var first = await cache.AnswerAsync("/screens/home", async () => { await Task.Delay(400); return Drawn("first", at); }, wait);

        Assert.Equal(("first", false), (Encoding.UTF8.GetString(first.Answer.Body), first.Earlier));

        // A drawing within the wait is the answer.
        var quick = await cache.AnswerAsync("/screens/home", () => Task.FromResult(Drawn("second", at)), wait);

        Assert.Equal(("second", false), (Encoding.UTF8.GetString(quick.Answer.Body), quick.Earlier));

        // One past the wait answers with the newest drawing, and replaces it once done.
        var slowDone = new TaskCompletionSource();
        var slow = await cache.AnswerAsync("/screens/home", async () => { await slowDone.Task; return Drawn("third", at.AddMinutes(5)); }, wait);

        Assert.Equal(("second", true), (Encoding.UTF8.GetString(slow.Answer.Body), slow.Earlier));
        slowDone.SetResult();
        await Task.Delay(100);

        var after = await cache.AnswerAsync("/screens/home", async () => { await Task.Delay(1000); return Drawn("fourth", at); }, wait);

        Assert.Equal(("third", true), (Encoding.UTF8.GetString(after.Answer.Body), after.Earlier));

        // A drawing that fails within the wait fails the screen, and is never hidden behind the earlier drawing.
        await Task.Delay(1100);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.AnswerAsync("/screens/home", () => Task.FromException<PageCache.Drawing>(new InvalidOperationException("no table")), wait));

        // The line names when the drawing was made, in New York's time.
        Assert.Equal(
            "<p class=\"page-earlier\" data-drawn-at=\"2026-12-02T02:28:00Z\">Drawn at 9:28 pm. The store is busy, so this page is the newest drawing of it while a newer one is drawn; open it again in a minute.</p>",
            cache.EarlierLine(at));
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
            var answer = await cache.AnswerAsync(screen, async () => { Interlocked.Increment(ref started); await held.Task; return Drawn(screen + " again", at); }, wait);

            Assert.Equal((screen, true), (Encoding.UTF8.GetString(answer.Answer.Body), answer.Earlier));
        }

        Assert.Equal(PageCache.Behind, started);
        held.SetResult();
    }
}
