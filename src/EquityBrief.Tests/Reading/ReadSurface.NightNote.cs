using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Worker.Nights;

namespace EquityBrief.Tests.Reading;

// read-surface, the line the operator asks for under a night: one row on the run log under a run by hand, refused for a session
// the run log holds no night of and for no words, and drawn beneath that night's headline on the Run page and under no other night.
// see: A line the operator asks for under a night is one row on the run log, drawn beneath that night's headline on the Run page
public partial class ReadSurface
{
    const string AskedLine = "The night ran a second time at 8:04 pm by mistake. The second run read DG's new 10-Q and did not buy it, which the first run had.";

    [Fact]
    public async Task ALineAskedForUnderANightIsOneRowAndTheRunPageDrawsItBeneathThatNightsHeadlineAlone()
    {
        using var store = Logged(FinishedNight);

        var clock = FixedClock.At(DateTimeOffset.Parse("2026-09-11T02:00:00Z", CultureInfo.InvariantCulture), SessionZones.UnitedStates);
        var said = new StringWriter();

        // No night of the session before, and no words: each refused, and nothing written.
        Assert.Equal(1, await NightNote.WriteAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 9), AskedLine, said));
        Assert.Equal(1, await NightNote.WriteAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 10), "  ", said));
        Assert.Contains("the run log holds no night of 2026-09-09, so nothing was written", said.ToString(), StringComparison.Ordinal);
        Assert.Empty(Query(store, $"SELECT run_id FROM run_log WHERE stage = '{NightNote.Stage}';"));

        Assert.Equal(0, await NightNote.WriteAsync(store.DatabaseFile, clock, new DateOnly(2026, 9, 10), AskedLine, said));

        var written = Query(store, $"SELECT run_id FROM run_log WHERE stage = '{NightNote.Stage}';");

        Assert.Equal(["note-20260911T020000.0000000Z"], written);
        Assert.True(RunScreen.IsByHand(written[0]));
        Assert.False(written[0].StartsWith(RunScreen.NightPrefix, StringComparison.Ordinal));

        // A line for another session, written by hand beside it, is drawn under that night and not this one.
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('note-20260911T020500.0000000Z', '{NightNote.Stage}', '2026-09-11T02:05:00Z', '2026-09-11T02:05:00Z', 'ok', 1, 0, 0, '0', '{{\"session\":\"2026-09-09\",\"note\":\"another night\"}}');");

        var (run, _) = await BothPagesAsync(store, "2026-09-11T03:00:00Z");

        var said1 = run.IndexOf("class=\"ns-said\"", StringComparison.Ordinal);
        var note = run.IndexOf($"<p class=\"ns-note\">{AskedLine}</p>", StringComparison.Ordinal);
        var tries = run.IndexOf("class=\"ns-figures\"", StringComparison.Ordinal);

        Assert.True(said1 > 0 && note > said1 && note < tries, "The line stands beneath the night's headline and its line, inside the night's region.");
        Assert.Single(Regex.Matches(run, "<p class=\"ns-note\">"));
        Assert.DoesNotContain("<p class=\"ns-note\">another night", run, StringComparison.Ordinal);
        Assert.Contains("Finished", run, StringComparison.Ordinal);
    }
}
