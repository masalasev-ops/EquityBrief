using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Never stuck on the Improvement loop page, read back over a constructed store: since the monthly run before the newest, no idea
// passed, so the three nearest misses are named closest first, each a chain of what was tried, what the researcher tried next or
// that nothing has been yet, and the next Sunday, a miss from before that run left out and an idea short of two checks no miss; the researcher's failed week counted beside the day the next runs; an idea passed since
// saying so; and a store holding no monthly run saying there is no month to read.
// see: A month with no idea passed names its nearest misses and what the researcher tried next, and a failed week is counted and never stops the next
public partial class ReadSurface
{
    internal static string[] NeverStuckRows =>
    [
        CheckReach.Key("15.20 The Loop page", "Never stuck"),
    ];

    static string Noted(int id, string index, string family, string words, double? adjusted, string entered, string early = "0.1") =>
        $"({id}, '{entered}', 'the researcher', '{index}', '{family}', '{words}', 'line {id}', {(adjusted is { } p ? p.ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")}, {1.0 / 1040}, 'near miss', 'why', '2026-11-27', 'r', {early}, 0.05)";

    [Fact]
    public async Task TheLoopPageNamesTheNearestMissesWhereNoIdeaPassedAndCountsTheFailedWeeksBesideTheNext()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
            + "('loop-month-2026-11', 'loop-month-tester', '2026-11-07T12:00:00Z', '2026-11-07T13:00:00Z', 'ok', 1, 0, 0, '0', 'a'), "
            + "('loop-month-2026-11', 'loop-month-long', '2026-11-07T13:00:00Z', '2026-11-07T15:00:00Z', 'ok', 1, 0, 0, '0', 'a'), "
            + "('loop-month-2026-12', 'loop-month-tester', '2026-12-05T12:00:00Z', '2026-12-05T13:00:00Z', 'ok', 1, 0, 0, '0', 'b'), "
            + "('local-run-20261129T130000Z-research-1', 'research', '2026-11-29T13:00:00Z', '2026-11-29T15:00:00Z', 'ok', 5, 30, 0, '0', 'ok'), "
            // Two reports' passes, which log under the same stage name and are no week of the researcher's.
            + "('research-20261201T103000Z-KO', 'research', '2026-12-01T10:30:00Z', '2026-12-01T10:35:00Z', 'ok', 5, 12, 3, '0.02', '{}'), "
            + "('research-20261207T103000Z-MO', 'research', '2026-12-07T10:30:00Z', '2026-12-07T10:35:00Z', 'failed', 0, 1, 0, '0', '{}'), "
            + "('local-run-20261206T130000Z-research-2', 'research', '2026-12-06T13:00:00Z', '2026-12-06T13:10:00Z', 'failed', 0, 72, 0, '0', 'failed');");
        store.Execute(
            "INSERT INTO notebook (id, entered_at, source, index_code, family, words, line, adjusted, bar, verdict, why, tested_on, run_id, early_edge, late_edge) VALUES "
            + string.Join(", ",
                Noted(1, "SML", "pullback", "Small cap pullbacks with momentum", 0.002, "2026-11-29T15:00:00Z"),
                Noted(2, "MID", "breakout", "Mid cap breakouts on heavy volume", 0.004, "2026-11-29T15:00:00Z"),
                Noted(3, "GSPC", "drift", "Large cap drift after a strong quarter", 0.003, "2026-11-29T15:00:00Z"),
                Noted(4, "SML", "dip", "Small cap dips ordered by the learned score 2ffe5f528f6cfc25, at the lows", 0.01, "2026-11-29T15:00:00Z"),
                Noted(5, "SML", "dip", "An older near miss", 0.001, "2026-11-01T15:00:00Z"),
                Noted(6, "SML", "drift", "Small cap drift two checks short", 0.0015, "2026-11-29T15:00:00Z", "-0.1")) + ";");
        store.Execute(
            "INSERT INTO research_idea (run_id, index_code, family, rank, line, reason, outcome, notebook_id, written_at) VALUES "
            + "('research-3', 'SML', 'pullback', 1, 'event pullback(600) · if rsi above tenth 5 · buy next open · stop 1.5 typical days · take profit none · sell after 63 sessions · cap 5 a night by rsi highest', 'Narrow the band where momentum holds.', 'waiting', NULL, '2026-12-06T15:00:00Z');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        string Stuck(string page) => Blocks(WebUtility.HtmlDecode(page), "<section class=\"card\" data-card=\"loop-stuck\">.*?</section>").Single();
        string Chains(string page) => Blocks(WebUtility.HtmlDecode(page), "<section class=\"card\" data-card=\"loop-misses\">.*?</section>").Single();

        var drawn = await client.GetStringAsync("/screens/loop?universe=600&part=research");
        var chains = Chains(drawn);
        var card = Stuck(drawn);

        Assert.Contains("<h2>Is the loop finding anything</h2>", card, StringComparison.Ordinal);
        Assert.Contains("<p data-summary data-stuck=\"stuck\">No idea of the kind that runs by itself has passed since the monthly run of 7 Nov 2026.</p>", card, StringComparison.Ordinal);

        // The S&P 600's nearest by hand, 1 in 500 and 1 in 100; the older miss before the run, and the S&P 400's and the S&P 500's
        // misses, left out.
        // see: A month with no idea passed names its nearest misses and what the researcher tried next, and a failed week is counted and never stops the next
        Assert.Equal(["1", "4"], [.. Regex.Matches(chains, "<li class=\"lp-chain\" data-miss=\"([0-9]+)\"[ >]").Select(match => match.Groups[1].Value)]);

        string Link(string miss, string link) => Regex.Match(Regex.Match(chains, $"data-miss=\"{miss}\"[ >].*?</li>", RegexOptions.Singleline).Value, $"<div class=\"lp-link\" data-chain=\"{link}\".*?</div>", RegexOptions.Singleline).Value;

        // The first chain by hand: the pullback tried, its luck against the bar, the idea placed on its setup a week later as
        // chips with why, and the next Sunday reading both. The second's setup holds no later idea, so nothing has been tried yet.
        Assert.Contains("Small cap pullbacks with momentum", Link("1", "tried"), StringComparison.Ordinal);
        Assert.Contains("<code class=\"idea-line\">line 1</code></details></dd><dt>The chance its result is luck</dt><dd data-part=\"luck\" data-luck>" + EquityBrief.Web.Marks.ChanceMark.Draw(0.002, 1.0 / 1040), Link("1", "tried"), StringComparison.Ordinal);
        Assert.Contains("data-chain=\"next\" data-next=\"tried\"", Link("1", "next"), StringComparison.Ordinal);

        // Each part of a near miss under its own label and none run into the next: the strategy, what it tried and its luck, then
        // what the researcher tried next and why.
        Assert.Equal(["Strategy", "What it tried", "The chance its result is luck"], Regex.Matches(Link("1", "tried"), "<dt>([^<]+)</dt>").Select(label => label.Groups[1].Value));
        Assert.Equal(["What it tried", "Why"], Regex.Matches(Link("1", "next"), "<dt>([^<]+)</dt>").Select(label => label.Groups[1].Value));

        // A fitted score is named without the fingerprint the tester stores after its name, and the tile beside counts the kind
        // of idea that runs by itself and not every pass the notebook holds.
        Assert.Contains("Small cap dips ordered by the score fitted to past setups</span>", Link("4", "tried"), StringComparison.Ordinal);
        Assert.DoesNotContain("2ffe5f528f6cfc25", chains, StringComparison.Ordinal);
        Assert.Contains("<div class=\"cu-tile\" data-tile=\"since-pass\"><b class=\"cu-figure\">None yet</b><span class=\"cu-label\">no idea of the kind that runs by itself has ever passed on this index</span></div>", card, StringComparison.Ordinal);
        Assert.Contains("<span class=\"chip\">A stop 1.5 typical days under the buy</span>", Link("1", "next"), StringComparison.Ordinal);
        Assert.Contains("<dt>Why</dt><dd data-part=\"why\" data-why-tried><span data-as-filed>Narrow the band where momentum holds.</span></dd>", Link("1", "next"), StringComparison.Ordinal);
        Assert.Contains("<code class=\"idea-line\">event pullback(600) · if [momentum (RSI)] above tenth 5", Link("1", "next"), StringComparison.Ordinal);
        Assert.Matches("On [A-Z][a-z]{2} [0-9]{1,2} [A-Z][a-z]{2} the researcher reads both among the strategy's tested ideas", Link("1", "sunday"));
        Assert.Contains("data-next=\"waiting\"><p class=\"lp-label\">What the researcher tried next</p><p class=\"lm-small\">Nothing yet.</p>", Link("4", "next"), StringComparison.Ordinal);
        Assert.Matches("the researcher reads it among the strategy's tested ideas", Link("4", "sunday"));

        foreach (var left in new[] { "An older near miss", "Mid cap breakouts on heavy volume", "Large cap drift after a strong quarter", "Small cap drift two checks short" })
        {
            Assert.DoesNotContain(left, drawn, StringComparison.Ordinal);
        }

        // The tiles by hand: two ideas one check short, none passed and none ever, the newest test's bar of 1 in 1,040 and the
        // one week the model answered nothing.
        Assert.Equal(
            [("ideas", "0"), ("misses", "2"), ("passed", "0"), ("since-pass", "None yet"), ("bar", "1 in 1,040"), ("failed", "1")],
            Regex.Matches(card, "data-tile=\"([a-z-]+)\"><b class=\"cu-figure\">([^<]+)<").Select(tile => (tile.Groups[1].Value, tile.Groups[2].Value)));

        // The failed week counted beside the next, which runs regardless.
        Assert.Matches("data-stuck=\"failed\">1 of the researcher's 2 weeks since failed: each was asked once more before it was counted. The next week runs [A-Z][a-z]{2} [0-9]{1,2} [A-Z][a-z]{2} regardless.</p>", card);

        // An idea passed since: the summary says so and names no miss.
        store.Execute("INSERT INTO survivor (notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES (1, 'SML', 'pullback', 'line 1', '{}', '2026-11-27', '2026-12-06T15:00:00Z', 'r');");

        var after = await client.GetStringAsync("/screens/loop?universe=600&part=research");
        var passed = Stuck(after);

        Assert.Contains("<p data-summary data-stuck=\"passed\">1 idea passed since the monthly run of 7 Nov 2026, each running as its setup's variant or queued for a slot.</p>", passed, StringComparison.Ordinal);
        Assert.DoesNotContain("data-miss=", after, StringComparison.Ordinal);
        Assert.Contains("data-tile=\"since-pass\"><b class=\"cu-figure\">0<", passed, StringComparison.Ordinal);

        // A store holding no monthly run has no month to read.
        using var empty = new TemporaryStore().Migrated();
        using var emptyHost = new Host(empty.Root);
        using var emptyClient = emptyHost.CreateClient();

        Assert.Contains("No monthly run has been stored yet, so there is no month to read.", Stuck(await emptyClient.GetStringAsync("/screens/loop?universe=400&part=research")), StringComparison.Ordinal);
    }
}
