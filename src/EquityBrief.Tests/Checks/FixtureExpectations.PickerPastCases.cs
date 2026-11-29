using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Judge;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: each index's picker version made from the past cases,
// once, from its running version; the night's slots carrying the line for it alone; and the card's one section of setups most
// like the pick drawing the stored line, the readings it was matched on under a fold and the pick's own result once it closed.
public partial class FixtureExpectations
{
    // Over a constructed store: the S&P 500 runs its version 1, made from a rule, and the S&P 400 and 600 the first picker. The
    // desk states the three it would make and makes none without the word; with it the S&P 500's is version 2 with version 1's
    // rule and version 1 as its parent, and the others' version 1 with no rule; made again, it makes none.
    [Fact]
    public async Task EachIndexsPickerVersionMadeFromThePastCasesIsMadeOnceFromItsRunningVersion()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('GSPC', 1, 'the rule', '{}', NULL, 'rule', 7, '2026-11-22', 'r', '2026-11-22T13:00:00Z');");
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', 1, 'running', '2026-11-24', 'switched on press 1', '2026-11-23T13:00:00Z');");

        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new JudgeVersionDesk(clock, store.DatabaseFile);
        var said = new StringWriter();

        Assert.Empty(await desk.MakePastCasesAsync(false, said));
        Assert.Contains("the GSPC index's running version 1 with the past-case line, to make on paper from 2026-11-30", said.ToString(), StringComparison.Ordinal);
        Assert.Contains("the SML index's running version 0 with the past-case line, to make", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(["1"], Query(store, "SELECT COUNT(*) FROM picker_version;"));

        Assert.Equal([("GSPC", 2), ("MID", 1), ("SML", 1)], await desk.MakePastCasesAsync(true, TextWriter.Null));
        Assert.Equal(
            ["GSPC|2|the rule|1|past cases|2026-11-30", "MID|1||none|past cases|2026-11-30", "SML|1||none|past cases|2026-11-30"],
            Query(store, "SELECT index_code || '|' || made || '|' || COALESCE(rule_line, '') || '|' || COALESCE(parent_id, 'none') || '|' || made_from || '|' || made_on FROM picker_version WHERE made_from = 'past cases' ORDER BY index_code;"));

        var again = new StringWriter();

        Assert.Empty(await desk.MakePastCasesAsync(true, again));
        Assert.Contains("the SML index holds its version made from the past cases already", again.ToString(), StringComparison.Ordinal);
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('SML', 9, NULL, NULL, NULL, 'no such kind', NULL, '2026-11-30', 'r', 'x');"));

        // A past-case line takes inserts alone.
        store.Execute("INSERT INTO picker_past_case (session_date, index_code, plan, ticker, cases, reached, mean, matched_on, run_id) VALUES ('2026-11-30', 'SML', 'a plan', 'T', 48, 24, 0.5, 'rsi', 'r');");
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE picker_past_case SET mean = 0;"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("DELETE FROM picker_past_case;"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE picker_version SET made = 7;"));
    }

    // The card's part, worked by hand: 48 cases, 24 reaching the take-profit and $0.50 made on average under the picker's plan;
    // the pick closed at $1.25 per $1 risked; matched on two readings, named under the fold. A rule's pick, still open, reads its
    // line under its own plan and says it is open.
    [Fact]
    public void TheCardsSectionDrawsTheReviewersStoredLineTheReadingsUnderAFoldAndThePicksOwnResultOnceItClosed()
    {
        var plan = PickerCases.PlanWords(PickerCases.Hold, PickerCases.Shape);
        var closed = MarkRenderer.ReviewedPart(new PickReviewView(48, 24, 0.5, ["rsi", "return_quarter"], plan, 1.25, new DateOnly(2026, 12, 14)), "S&P 600");

        Assert.Contains("of the 48 most like it under a 2-week plan taking profit at 2 times the risk, 24 (50%) reached the take-profit before the stop; on average $0.50 made or lost per $1 risked.", closed, StringComparison.Ordinal);
        Assert.Contains("This pick closed on 14 Dec 2026: it came to $1.25 per $1 risked, against the $0.50 the past cases like it made on average.", closed, StringComparison.Ordinal);
        Assert.Contains("<details class=\"fold card-push\"><summary>The readings the past cases were matched on</summary>", closed, StringComparison.Ordinal);
        Assert.Contains("Matched on 2 readings", closed, StringComparison.Ordinal);
        Assert.Contains("not this stock's chance", closed, StringComparison.Ordinal);

        var open = MarkRenderer.ReviewedPart(new PickReviewView(null, null, null, [], null, null, null), "S&P 500");

        Assert.Contains(Core.Loop.Reviewer.TooFew, open, StringComparison.Ordinal);
        Assert.Contains("This pick is still open", open, StringComparison.Ordinal);
        Assert.DoesNotContain("<details", open, StringComparison.Ordinal);
    }
}
