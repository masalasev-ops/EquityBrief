using System.Net;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The AI stock picker's morning as the pages say it: the open the newest night's picks are for on Plans and the picker's pages,
// the failure in its row of the Run page's list where it failed, with the night's having no picks said on Plans, when the last
// paper version ended on the Run page, and when it starts and which open its picks are for stated on the Run page and in RUNBOOK.
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
public partial class ReadSurface
{
    // The night of Monday 5 Oct 2026 and its morning, Tuesday 6 Oct, in New York at four hours behind UTC, worked by hand: picks
    // stored at 9:29 am, 13:29 UTC, are for Tuesday's open, and stored at 9:30 am, 13:30 UTC, for Wednesday's; a paper version
    // ending at 11:42 UTC ended at 7:42 am; and a row saying the picker failed puts the failure in its row of the Run page's list
    // and the way to it on Plans.
    [Fact]
    public async Task PlansAndThePickersPagesSayWhichOpenThePicksAreForAndTheRunPageSaysAFailureAndWhenThePaperVersionsEnded()
    {
        using var store = SweptNight();
        var starts = 0;

        async Task<string> Page(string route)
        {
            using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-10-06T15:00:00Z").AddMinutes(starts++), SessionZones.UnitedStates));
            using var client = host.CreateClient();

            return WebUtility.HtmlDecode(await client.GetStringAsync(route));
        }

        void Ran(string run, string ended, string standing) =>
            store.Execute($"INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES ('{run}', '{StatesDay}', '{JudgeFacts.Version}', NULL, 20261005, 'picked', '2026-10-06T08:35:00Z', '{ended}', 10, 2, 2, 0, '', 'GSPC', '{standing}');");

        // Stored before 9:30 am: for that morning's open, in Plans' box, over the picker's picks and over its trades.
        Ran("judge-pick-20261006T083500Z-500", "2026-10-06T13:29:00Z", "running");

        var before = "<p class=\"picker-line\" data-picker-open=\"2026-10-06\">The AI stock picker's picks of Mon 5 Oct are for the open of Tue 6 Oct.</p>";

        static string Box(string open, string day) =>
            $"data-glance=\"picker\" data-picker-box=\"tonight\" data-picked=\"0\" data-picker-open=\"{open}\"><span class=\"g-k\">AI stock picker</span><span class=\"g-v small\">No picks</span><span class=\"g-s\">None for the open of {day}. See its page.</span></a>";

        Assert.Contains(Box("2026-10-06", "Tue 6 Oct"), await Page("/screens/tonight"), StringComparison.Ordinal);
        Assert.Contains(before, await Page("/screens/judge"), StringComparison.Ordinal);
        Assert.Contains(before, await Page("/screens/judge-trades"), StringComparison.Ordinal);

        // Stored at 9:30 am: for the next market day's.
        Ran("judge-pick-20261006T083600Z-500", "2026-10-06T13:30:00Z", "running");

        Assert.Contains("<p class=\"picker-line\" data-picker-open=\"2026-10-07\">The AI stock picker's picks of Mon 5 Oct are for the open of Wed 7 Oct.</p>", await Page("/screens/judge"), StringComparison.Ordinal);
        Assert.Contains(Box("2026-10-07", "Wed 7 Oct"), await Page("/screens/tonight"), StringComparison.Ordinal);

        // A paper version that ended at 7:42 am, which the Run page states with when the picker starts and its picks' open, as
        // RUNBOOK does; no failure line while the picker has not failed.
        Ran("judge-pick-20261006T083500Z-500-paper-1", "2026-10-06T11:42:00Z", "paper");

        var run = await Page("/screens/run");

        Assert.Contains("<p class=\"card-summary\" data-picker-paper-ended>The AI stock picker's last paper version of Mon 5 Oct ended at 7:42 am ET.</p>", run, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"card-summary\" data-picker-times>{PickerMorning.Times}</p>", run, StringComparison.Ordinal);
        Assert.Contains(PickerMorning.Times, File.ReadAllText(Path.Combine(Repository.Root, "docs/RUNBOOK.md")), StringComparison.Ordinal);
        Assert.DoesNotContain("did not run this morning", run, StringComparison.Ordinal);
        Assert.Contains("data-picker-box=\"tonight\"", await Page("/screens/tonight"), StringComparison.Ordinal);

        // The morning after a holiday finds the night picked already and is refused: no failure on either page, the night's picks as
        // they stood.
        store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('judge-pick-20261006T143000Z', 'judge-pick', '2026-10-06T13:40:00Z', '2026-10-06T13:41:00Z', 'refused', 0, 0, 0, '0', '{{\"night\":\"{StatesDay}\",\"why\":\"the night has its run already\"}}');");

        var again = await Page("/screens/tonight");

        Assert.Contains("data-picker-box=\"tonight\"", again, StringComparison.Ordinal);
        Assert.DoesNotContain("data-picker-box=\"not-run\"", again, StringComparison.Ordinal);
        Assert.DoesNotContain("did not run this morning", await Page("/screens/run"), StringComparison.Ordinal);

        // A morning it failed with nothing picked: that the night has no picks in place of its count on Plans, and the failure in its
        // row of the Run page's list.
        // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
        store.Execute("DELETE FROM judge_run WHERE standing = 'running';");
        store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('judge-pick-20261006T150000Z', 'judge-pick', '2026-10-06T14:00:00Z', '2026-10-06T14:01:00Z', 'failed', 0, 0, 0, '0', '{{\"night\":\"{StatesDay}\",\"why\":\"the local model did not answer\"}}');");

        var line = "The AI stock picker did not run this morning: the local model did not answer.";

        var plans = await Page("/screens/tonight");

        Assert.Contains("data-picker-box=\"not-run\"><span class=\"g-k\">AI stock picker</span><span class=\"g-v small\">No picks</span><span class=\"g-s\">Its run did not finish. <a href=\"#/run/?row=task-equitybrief-picker\">See why on Run</a> · <a href=\"#/picker?universe=500\">See its last picks</a></span></div>", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("data-picker-box=\"tonight\"", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("the local model did not answer", plans, StringComparison.Ordinal);
        Assert.Contains($"<b>{line}</b>", Blocks(await Page("/screens/run"), "<details class=\"sb-row sb-warns\" id=\"status-task-equitybrief-picker\".*?</details>").Single(), StringComparison.Ordinal);
    }

    // The evening of Monday 5 Oct 2026 after its night and before the picker has picked it, its newest run of Friday 2 Oct:
    // Plans and Home say it has not picked tonight's stocks yet and give no count of Friday's; once it has picked Monday's,
    // each counts Monday's picks.
    // see: The AI stock picker's tonight line is drawn only once it has picked the page's night, and says it has not picked yet before
    [Fact]
    public async Task BeforeThePickerHasPickedTheNewestNightPlansAndHomeSayItHasNotPickedYet()
    {
        using var store = SweptNight();
        var starts = 0;

        async Task<string> Page(string route)
        {
            using var host = new Host(store.Root, FixedClock.At(UtcAt("2026-10-06T01:00:00Z").AddMinutes(starts++), SessionZones.UnitedStates));
            using var client = host.CreateClient();

            return WebUtility.HtmlDecode(await client.GetStringAsync(route));
        }

        void Ran(string run, string night) =>
            store.Execute($"INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES ('{run}', '{night}', '{JudgeFacts.Version}', NULL, 20261005, 'picked', '2026-10-03T08:35:00Z', '2026-10-03T09:35:00Z', 10, 2, 2, 0, '', 'GSPC', 'running');");

        Ran("judge-pick-20261003T083500Z-500", "2026-10-02");

        var plans = await Page("/screens/tonight");
        var home = await Page("/screens/home");

        Assert.Contains("href=\"#/picker?universe=500\" data-glance=\"picker\" data-picker-box=\"waiting\"><span class=\"g-k\">AI stock picker</span><span class=\"g-v small\">Not yet</span><span class=\"g-s\">It starts once the store's copy ends. See its last picks.</span></a>", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("data-picker-box=\"tonight\"", plans, StringComparison.Ordinal);
        Assert.Contains($"data-picked=\"not-yet\"><b>AI stock picker</b> {EquityBrief.Web.App.SinglePageApp.PickerNotYet}", home, StringComparison.Ordinal);
        Assert.DoesNotContain("tonight in its own paper account", home, StringComparison.Ordinal);

        Ran("judge-pick-20261006T083500Z-500", StatesDay);

        Assert.Contains("data-picker-box=\"tonight\" data-picked=\"0\"", await Page("/screens/tonight"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-picked=\"not-yet\"", await Page("/screens/home"), StringComparison.Ordinal);
    }
}
