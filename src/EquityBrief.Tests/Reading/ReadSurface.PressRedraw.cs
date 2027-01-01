using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Cards;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-04: every control that changes the store has its page drawn afresh before the page shows
// again. The surface is started as the runbook starts it, each page is kept as a drawing nothing has been written since, the clock
// moves on five minutes, the control is pressed, and the page is asked for at the instant the press's answer starts to leave, which
// is the soonest a page can ask: what was pressed stands in its new place and the page says it was drawn at the new time.
// see: A press has its page drawn afresh before the page shows again, and every page says when it was drawn
public partial class ReadSurface
{
    // The page asked for as the answer to a press starts to leave, its headers sent and none of its body.
    sealed class AskedAsItLeaves : IStartupFilter
    {
        public Func<Task>? Ask { get; set; }

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, pass) =>
            {
                if (!HttpMethods.IsPost(context.Request.Method) || Ask is not { } ask)
                {
                    await pass();

                    return;
                }

                var body = context.Response.Body;
                await using var leaving = new Leaving(body, async () =>
                {
                    await context.Response.StartAsync();
                    await ask();
                });

                context.Response.Body = leaving;

                try
                {
                    await pass();
                    await leaving.FlushAsync();
                }
                finally
                {
                    context.Response.Body = body;
                }
            });

            next(app);
        };
    }

    sealed class Leaving(Stream body, Func<Task> first) : Stream
    {
        bool left;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        async Task LeaveAsync()
        {
            if (!left)
            {
                left = true;
                await first();
            }
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await LeaveAsync();
            await body.WriteAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override Task FlushAsync(CancellationToken cancellationToken) => body.FlushAsync(cancellationToken);

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    sealed class MovedClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = start;

        public TimeZoneInfo SessionZone { get; } = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);
    }

    // The worker as Write now starts it, which claims the request before anything else.
    sealed class ClaimsAtOnce(TemporaryStore store) : IDrainLauncher
    {
        public DrainStart Start() => new(true, "The worker was asked to start.");

        public DrainStart StartTheRestOfTheNight() => Start();

        public DrainStart StartNow(string ticker, bool atPeak)
        {
            store.Execute($"UPDATE research_request SET state = 'writing' WHERE ticker = '{ticker}' AND state = 'outstanding';");

            return Start();
        }
    }

    sealed class PressedSurface : IDisposable
    {
        readonly Host plain;
        readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<EquityBrief.Api.Reading.ReadApi> host;
        readonly AskedAsItLeaves leaves = new();
        readonly MovedClock clock;

        public HttpClient Client { get; }

        public PressedSurface(TemporaryStore store, string at)
        {
            clock = new MovedClock(UtcAt(at));
            plain = new Host(store.Root, clock);
            host = plain.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("EquityBrief:Pages:WarmOnStart", "true");

                // An earlier drawing, where one is kept, answers for any drawing still going, as it does past 2.5 seconds on a busy
                // disk.
                builder.UseSetting("EquityBrief:Pages:WaitSeconds", "0");
                builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton<IStartupFilter>(leaves);
                    services.AddSingleton<IDrainLauncher>(new ClaimsAtOnce(store));
                });
            });
            Client = host.CreateClient();
        }

        // The page kept as a drawing that stands, then pressed on five minutes later and asked for as the answer starts to leave: the
        // page before and after, the second saying it was drawn at the new time.
        public async Task<(string Before, string After)> PressAsync(string page, string route, params (string Name, string Value)[] fields)
        {
            var before = string.Empty;

            for (var tries = 0; tries < 600 && !before.Contains("data-stands=\"true\"", StringComparison.Ordinal); tries++)
            {
                before = await Client.GetStringAsync(page);
                await Task.Delay(tries == 0 ? 0 : 100);
            }

            Assert.Contains("data-stands=\"true\"", before, StringComparison.Ordinal);

            clock.UtcNow = clock.UtcNow.AddMinutes(5);

            var after = string.Empty;

            leaves.Ask = async () => after = await Client.GetStringAsync(page);

            var (status, said) = await CardPress(Client, route, fields);

            leaves.Ask = null;
            Assert.True(status is HttpStatusCode.OK or HttpStatusCode.Accepted, $"{route} answered {status}: {said}");

            Assert.StartsWith(
                $"<p class=\"page-earlier stands\" data-drawn-at=\"{clock.UtcNow.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}\" data-stands=\"now\"",
                after,
                StringComparison.Ordinal);
            Assert.Contains("\">Drawn just now.</p>", after[..after.IndexOf("</p>", StringComparison.Ordinal)] + "</p>", StringComparison.Ordinal);

            return (WebUtility.HtmlDecode(before), WebUtility.HtmlDecode(after));
        }

        public void Dispose()
        {
            Client.Dispose();
            host.Dispose();
            plain.Dispose();
        }
    }

    static string InRegion(string page, string region) =>
        string.Join(' ', DrawnRequests(page).Where(row => row.Region == region).Select(row => row.Ticker).Order(StringComparer.Ordinal));

    [Fact]
    public async Task AReportAskedForWrittenNowOrTakenOutStandsInItsNewPlaceOnTheNextDraw()
    {
        using var store = await FixtureReplay.ReplayedAsync();

        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES "
            + "('GWW', '2026-10-14T01:00:00Z', 'night', 'paid', 'outstanding'), ('H', '2026-10-14T01:00:00Z', 'night', 'paid', 'outstanding');");

        // Nine in the evening in New York on 14 October, off-peak.
        using var surface = new PressedSurface(store, "2026-10-15T00:30:00Z");

        var out1 = await surface.PressAsync("/screens/queue", SinglePageApp.WithdrawRoute + "GWW", ("askedAt", "2026-10-14T01:00:00Z"));

        Assert.Equal(("GWW H", "H"), (InRegion(out1.Before, "outstanding"), InRegion(out1.After, "outstanding")));
        Assert.Equal((string.Empty, "GWW"), (InRegion(out1.Before, "settled"), InRegion(out1.After, "settled")));

        var now = await surface.PressAsync("/screens/queue", SinglePageApp.WriteNowRoute + "H", ("confirm", SinglePageApp.WriteNowAtPeak));

        Assert.Equal(("H", string.Empty), (InRegion(now.Before, "outstanding"), InRegion(now.After, "outstanding")));
        Assert.Equal((string.Empty, "H"), (InRegion(now.Before, "writing"), InRegion(now.After, "writing")));

        // A report asked for from a stock's page joins the queue.
        var asked = await surface.PressAsync("/screens/queue", SinglePageApp.PassRoute + "KEYS", ("from", "list"));

        Assert.Equal((string.Empty, "KEYS"), (InRegion(asked.Before, "outstanding"), InRegion(asked.After, "outstanding")));
    }

    [Fact]
    public async Task AStockWatchedOrTakenOffTheListIsThereOrGoneOnTheNextDraw()
    {
        using var store = SweptNight();
        using var surface = new PressedSurface(store, "2026-10-06T01:00:00Z");

        var member = (await new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, FixedClock.At(UtcAt("2026-10-06T01:00:00Z"), SessionZones.UnitedStates)).UniverseAsync("GSPC", new DateOnly(2026, 10, 5)))[0].Ticker;
        var row = $"data-ticker=\"{member}\"";

        var on = await surface.PressAsync("/screens/watch", SinglePageApp.WatchPostRoute + member);

        Assert.DoesNotContain(row, on.Before, StringComparison.Ordinal);
        Assert.Contains(row, on.After, StringComparison.Ordinal);

        var off = await surface.PressAsync("/screens/watch", SinglePageApp.UnwatchPostRoute + member);

        Assert.Contains(row, off.Before, StringComparison.Ordinal);
        Assert.DoesNotContain(row, off.After, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAccountAndEachTakenTradesFormStandsAsSavedOnTheNextDraw()
    {
        using var store = TakenStore();

        await new DecisionCards(new WaitedClock(UtcAt("2026-10-02T23:50:00Z")), store.DatabaseFile).RunAsync("cards");

        // The Sunday after the pick's Friday, no session open.
        using var surface = new PressedSurface(store, "2026-10-04T22:00:00Z");

        var account = await surface.PressAsync("/screens/account", SinglePageApp.AccountPostRoute, ("size", "54321"), ("risk", "1"), ("cap", "0.2"));

        Assert.DoesNotContain("value=\"54321\"", account.Before, StringComparison.Ordinal);
        Assert.Contains("value=\"54321\"", account.After, StringComparison.Ordinal);

        var page = TonightOf("MID", IndexNight);
        var taken = await surface.PressAsync(page, $"{SinglePageApp.TakenPostRoute}MID/{IndexNight}/breakout/M1");

        Assert.DoesNotContain("data-taken-at=", taken.Before, StringComparison.Ordinal);

        var at = Regex.Match(taken.After, "data-taken-at=\"([^\"]+)\"").Groups[1].Value;

        Assert.NotEqual(string.Empty, at);

        var removed = await surface.PressAsync(page, $"{SinglePageApp.NotTakenPostRoute}M1/{at}");

        Assert.Contains($"data-taken-at=\"{at}\"", removed.Before, StringComparison.Ordinal);
        Assert.DoesNotContain("data-taken-at=", removed.After, StringComparison.Ordinal);

        var again = await surface.PressAsync(page, $"{SinglePageApp.TakenPostRoute}MID/{IndexNight}/breakout/M1", ("price", "51.25"), ("date", "2026-10-05"));
        var held = Regex.Match(again.After, "data-taken-at=\"([^\"]+)\"").Groups[1].Value;
        var counted = await surface.PressAsync(page, $"{SinglePageApp.SharesPostRoute}M1/{held}", ("shares", "12.5"));

        Assert.Contains(MarkRenderer.SharesNotRecorded, counted.Before, StringComparison.Ordinal);
        Assert.Contains("You bought 12.5 shares at 51.25 for", counted.After, StringComparison.Ordinal);
        Assert.DoesNotContain(MarkRenderer.SharesNotRecorded, counted.After, StringComparison.Ordinal);

        var sold = await surface.PressAsync(page, $"{SinglePageApp.ExitPostRoute}M1/{held}", ("price", "55"), ("date", "2026-10-06"));

        Assert.DoesNotContain("you sold at 55.00 on 2026-10-06", sold.Before, StringComparison.Ordinal);
        Assert.Contains("you sold at 55.00 on 2026-10-06", sold.After, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachOfTheLoopsPressesStandsDecidedOnTheNextDraw()
    {
        using var store = new TemporaryStore().Migrated();

        Run(store, SmallOctober, "SML", "2026-10");
        Proposed(store, SmallOctober, "SML", "breakout", "the autopsy's exit, ranked 1", true, Exit(7));
        Decided(store, SmallOctober, "SML", "drift", "the autopsy's exit, ranked 1", LoopDecisions.Approved);
        store.Execute($"INSERT INTO provisional_setting (id, index_code, family, change, words, set_at, run_id, proposal) VALUES (1, 'SML', 'drift', '{Exit(8)}', 'exit: the eighth', '2026-10-09T23:30:00Z', '{SmallOctober}', 'the autopsy''s exit, ranked 1');");
        store.Execute(
            "INSERT INTO loop_alarm (index_code, family, period, trades, edge, edge_floor, counted, under, streak, flagged, reference, run_id) VALUES "
            + $"('SML', 'drift', '2026-07-01', 6, -0.4, -0.1, 1, 1, 1, 0, '{SmallOctober}', 'night-1'), ('SML', 'drift', '2026-08-01', 5, -0.3, -0.1, 1, 1, 2, 1, '{SmallOctober}', 'night-2');");
        store.Execute("INSERT INTO idea_box (id, words, pressed_at) VALUES (1, 'an understood idea', '2026-10-08T10:00:00Z');");
        store.Execute($"INSERT INTO idea_box_answer (press_id, attempt, outcome, cause, line, reason, prompt_key, pin, version, answer, seconds, asked_at) VALUES (1, 1, 'understood', NULL, '{BoxLine}', 'A reading.', 'k', 1, 'v', '{{}}', 3.1, '2026-10-08T10:01:00Z');");

        using var surface = new PressedSurface(store, "2026-10-09T23:35:00Z");
        const string Breakout = "/screens/loop?universe=600&strategy=breakout";
        const string Drift = $"/screens/loop?universe=600&part={SinglePageApp.LoopAlarmPart}";
        const string Loop = $"/screens/loop?universe=600&part={SinglePageApp.LoopIdeasPart}";

        var decided = await surface.PressAsync(Breakout, Decide("SML", SmallOctober, "breakout"), ("proposal", "the autopsy's exit, ranked 1"), ("decision", "approve"));

        Assert.DoesNotContain("you have decided on it", decided.Before, StringComparison.Ordinal);
        Assert.Contains("one passed, and you have decided on it", decided.After, StringComparison.Ordinal);
        Assert.Contains("Passed, approved", decided.After, StringComparison.Ordinal);

        var restored = await surface.PressAsync(Drift, $"{SinglePageApp.LoopRestorePostRoute}SML/drift/1");

        Assert.DoesNotContain("data-restore=\"waiting\"", restored.Before, StringComparison.Ordinal);
        Assert.Contains("data-restore=\"waiting\"", restored.After, StringComparison.Ordinal);

        var typed = await surface.PressAsync(Loop, SinglePageApp.IdeaBoxRoute, ("words", "buy dips in the strongest sectors"));

        Assert.DoesNotContain("buy dips in the strongest sectors", typed.Before, StringComparison.Ordinal);
        Assert.Contains("buy dips in the strongest sectors", typed.After, StringComparison.Ordinal);

        var confirmed = await surface.PressAsync(Loop, SinglePageApp.IdeaConfirmRoute + "1");

        Assert.DoesNotContain("data-idea=\"confirmed\"", confirmed.Before, StringComparison.Ordinal);
        Assert.Contains("data-idea=\"confirmed\"", confirmed.After, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APressOnACaseAndOneOnAPickersVersionEachStandWaitingOnTheNextDraw()
    {
        using (var store = await PaperVariantsStore())
        {
            var standing = await StandingCaseAsync(store);

            using var surface = new PressedSurface(store, "2026-11-07T14:00:00Z");

            var promoted = await surface.PressAsync("/screens/loop/case", SinglePageApp.CasePostRoute + "GSPC/breakout", ("variant", standing.Variant), ("press", "promote"));

            Assert.DoesNotContain("Waiting: becomes revision 2 from the night of ", promoted.Before, StringComparison.Ordinal);
            Assert.Contains("Waiting: becomes revision 2 from the night of ", promoted.After, StringComparison.Ordinal);
        }

        // Two of the picker's versions replaced on the S&P 500, the first before the second: a stop of the first waits for the next
        // night, drawn in the place of its button, and is gone once that night has run.
        using var versions = new TemporaryStore().Migrated();

        foreach (var (made, replaced) in new[] { (1, "2026-12-07"), (2, "2026-12-14") })
        {
            versions.Execute($"INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('GSPC', {made}, 'event every(500) · if rsi below tenth 4 · rank by strength highest · hold 2 weeks · take profit the whole at 2 times the risk', '{{}}', NULL, 'rule', NULL, '2026-11-29', 'r', '2026-11-29T13:00:00Z');");
            versions.Execute($"INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', {made}, 'replaced', '{replaced}', 'w', '{replaced}T23:00:00Z');");
        }

        versions.Execute("INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES ('judge-1', '2026-12-18', 'f', 1, 1, 'none', '2026-12-19T01:00:00Z', '2026-12-19T02:00:00Z', 500, 10, 1, 0, '{}', 'GSPC', 'running');");
        versions.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '2026-12-18', '[]', 0, '{}', '[]');");

        using var picker = new PressedSurface(versions, "2026-12-19T15:00:00Z");
        const string Stop = "<input type=\"hidden\" name=\"press\" value=\"stop\">";
        const string Waits = "<p class=\"loop-decided\" data-decision=\"waiting\"><b>Waiting</b>: Version 1 stops from the night of 21 Dec, its record kept.</p>";

        var stopped = await picker.PressAsync("/screens/judge?universe=500", SinglePageApp.PickerPressRoute + "GSPC/1", ("press", "stop"));

        Assert.Equal((1, 0), (Regex.Matches(stopped.Before, Regex.Escape(Stop)).Count, Regex.Matches(stopped.After, Regex.Escape(Stop)).Count));
        Assert.DoesNotContain(Waits, stopped.Before, StringComparison.Ordinal);
        Assert.Contains(Waits, stopped.After, StringComparison.Ordinal);

        versions.Execute("INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES ('judge-2', '2026-12-21', 'f', 1, 1, 'none', '2026-12-22T01:00:00Z', '2026-12-22T02:00:00Z', 500, 10, 1, 0, '{}', 'GSPC', 'running');");

        using var later = new Host(versions.Root, FixedClock.At(UtcAt("2026-12-22T15:00:00Z"), SessionZones.UnitedStates));
        using var client = later.CreateClient();

        Assert.DoesNotContain("<b>Waiting</b>: Version 1 stops", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge?universe=500")), StringComparison.Ordinal);
    }

    // The shell's own half: every press says beside its control what it came to and draws the page through the one function that
    // says the page is being drawn again, no press draws it any other way, and the queue is drawn again until the worker has
    // claimed a report started now.
    [Fact]
    public async Task EveryPressIsSaidBesideItsControlAndThePageSaysItIsBeingDrawnAgain()
    {
        using var store = new TemporaryStore().Migrated();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var shell = await client.GetStringAsync("/");
        var redrawn = shell[shell.IndexOf("async function redrawn(control, said)", StringComparison.Ordinal)..];

        redrawn = redrawn[..redrawn.IndexOf("// Reached today", StringComparison.Ordinal)];

        Assert.Contains("control.after(beside)", redrawn, StringComparison.Ordinal);
        Assert.Contains("line.textContent = 'Drawing this page again after your press.'", redrawn, StringComparison.Ordinal);
        Assert.True(redrawn.IndexOf("line.textContent", StringComparison.Ordinal) < redrawn.IndexOf("await show()", StringComparison.Ordinal));

        // The watch list's two, a card's and the account's, the marking page's, the loop's, a report asked for, taken out and
        // written now, the off-peak run's, and a task the operator paused.
        Assert.Equal(9,Regex.Matches(shell, @"await redrawn\(form, ").Count);
        // A stock added from the bar's search and a news story marked as the wrong one, each with no form of its own.
        Assert.Equal(2, Regex.Matches(shell, @"await redrawn\(null, said\)").Count);

        // Drawn without it: by the function itself, as the queue is followed, as a pass's sections land and as the off-peak
        // run moves to another step.
        Assert.Equal(4,Regex.Matches(shell, @"await show\(\);").Count);
        Assert.Contains("if (response.status === 202) { claimed(form.dataset.writes); }", shell, StringComparison.Ordinal);
        Assert.Contains($"tick < {SinglePageApp.ClaimTicks} && waiting()", shell, StringComparison.Ordinal);
    }
}
