using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;
using Xunit;

namespace EquityBrief.Tests.Checks;

// The reviewer covering the AI stock picker's picks for each index: each pick read among its own index's rows of the
// every-session table, and its random picks drawn from that table in place of the same plan on every stock.
// see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
public partial class FixtureExpectations
{
    // The switch by hand: where the table holds the pick's index on its night, a seeded draw of 100 of its members there, the
    // same draw every time and none of another index's; where it holds none, every member the facts were written for, as
    // before the table stood. A plan's family names the picker and its plan.
    [Fact]
    public void APicksRandomPicksAreASeededDrawFromItsOwnIndexsTableRowsAndEveryMemberWhereTheTableHoldsNone()
    {
        var night = new DateOnly(2026, 12, 3);
        IReadOnlyList<string> large = [.. Enumerable.Range(0, 150).Select(at => $"L{at}")];
        IReadOnlyList<string> every = [.. Enumerable.Range(0, 500).Select(at => $"E{at}")];

        var drawn = PickerReviewed.Compared(large, every, "GSPC", night);

        Assert.Equal(Reviewer.RandomMembers, drawn.Count);
        Assert.All(drawn, ticker => Assert.StartsWith("L", ticker, StringComparison.Ordinal));
        Assert.Equal(drawn, PickerReviewed.Compared(large, every, "GSPC", night));
        Assert.NotEqual(drawn, PickerReviewed.Compared(large, every, "GSPC", night.AddDays(1)));
        Assert.Equal(every, PickerReviewed.Compared(null, every, "GSPC", night));
        Assert.Equal(every, PickerReviewed.Compared([], every, "GSPC", night));

        var family = PickerReviewed.FamilyOf(JudgeMenu.Holds[1].Words, JudgeMenu.Whole);

        Assert.Equal(PickerReviewed.Family + " under " + PickerCases.PlanWords(JudgeMenu.Holds[1].Words, JudgeMenu.Whole), family);
        Assert.True(PickerReviewed.IsPicker(family));
        Assert.False(PickerReviewed.IsPicker("pullback"));
    }

    // Over a constructed store: the S&P 600's running picker picked S1 on a night the table holds 120 of its members and 40 of the
    // S&P 400's, the first replay's pick and a paper version's left out. The reviewer writes S1's row under the picker's family for
    // its plan, and its draw of 100 from the S&P 600's own rows alone; with no past cases closed before the night none draws a
    // figure. The pending pass finds the night from the picker's first night or the night given, and a second run writes nothing.
    [Fact]
    public async Task TheReviewerWritesThePickersPickUnderItsPlanAndDrawsItsRandomPicksFromItsOwnIndexsTableRows()
    {
        using var store = new TemporaryStore().Migrated();
        var night = new DateOnly(2026, 12, 3);
        var hold = JudgeMenu.Holds[0].Words;

        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
            + "('judge-pick-sml', '2026-12-03', 'v', 1, 'picked', '2026-12-03T23:00:00Z', '2026-12-03T23:10:00Z', 4, 1, 2, 0, '', 'SML', NULL), "
            + "('judge-paper-sml-2', '2026-12-03', 'v', 1, 'picked', '2026-12-03T23:00:00Z', '2026-12-03T23:10:00Z', 4, 1, 2, 0, '', 'SML', 'paper'), "
            + "('judge-replay-sml', '2026-12-03', 'v', 1, 'picked', '2026-12-03T23:00:00Z', '2026-12-03T23:10:00Z', 4, 1, 2, 0, '', 'SML', NULL);");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields) VALUES "
            + $"('2026-12-03', 1, 'judge-pick-sml', 'SML', 'S1', '{hold}', '{JudgeMenu.Whole}', 'r', '40', 1.0, '39', '42', NULL, NULL), "
            + $"('2026-12-03', 1, 'judge-paper-sml-2', 'SML', 'S2', '{hold}', '{JudgeMenu.Whole}', 'r', '40', 1.0, '39', '42', NULL, NULL), "
            + $"('2026-12-03', 1, 'judge-replay-sml', 'SML', 'S3', '{hold}', '{JudgeMenu.Whole}', 'r', '40', 1.0, '39', '42', NULL, NULL);");

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('S1', '2026-12-03', '40', '40', '40', '40', 1000, 'eod', '2026-12-03T22:00:00Z');");
        store.Execute("INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, ran_at, horizon) VALUES ('fit', 'SML', 1, 1, '2026-11-30T00:00:00Z', 10);");
        store.Execute("INSERT INTO partner_cell (run_id, index_code, kind, reading, fifth, cases) VALUES ('fit', 'SML', 'importance', 'rsi', 1, 1);");

        using (var connection = store.Open())
        using (var transaction = connection.BeginTransaction())
        using (var reading = connection.CreateCommand())
        {
            reading.Transaction = transaction;
            reading.CommandText = "INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ($index, '2026-12-03', $ticker, $readings, $pin, 'night');";
            reading.Parameters.AddWithValue("$index", string.Empty);
            reading.Parameters.AddWithValue("$ticker", string.Empty);
            reading.Parameters.AddWithValue("$readings", Worker.Ledger.SetupLedger.ReadingsText(ReviewReadings(51)));
            reading.Parameters.AddWithValue("$pin", LedgerReadings.Version);

            foreach (var (index, ticker) in Enumerable.Range(0, 119).Select(at => ("SML", $"M{at}")).Append(("SML", "S1")).Concat(Enumerable.Range(0, 40).Select(at => ("MID", $"X{at}"))))
            {
                reading.Parameters["$index"].Value = index;
                reading.Parameters["$ticker"].Value = ticker;
                reading.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 4, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var output = new StringWriter();
        var desk = new ReviewerDesk(clock, store.DatabaseFile, store.Root, output);
        var family = PickerReviewed.FamilyOf(hold, JudgeMenu.Whole);

        Assert.Equal(0, await desk.PendingAsync(word: false, from: new DateOnly(2026, 12, 4)));
        Assert.Contains("review: 0 index-night(s)", output.ToString(), StringComparison.Ordinal);

        Assert.Equal(0, await desk.PendingAsync(word: true, from: night));
        Assert.Contains("1 pick(s) of the AI stock picker", output.ToString(), StringComparison.Ordinal);
        Assert.Equal([$"{family}|pick|S1|none"], Query(store, "SELECT family || '|' || kind || '|' || ticker || '|' || COALESCE(cases, 'none') FROM review WHERE kind = 'pick';"));

        var drawn = Query(store, "SELECT ticker FROM review WHERE kind = 'random' ORDER BY ticker;");

        Assert.Equal(Reviewer.RandomMembers, drawn.Count);
        Assert.All(drawn, ticker => Assert.True(ticker.StartsWith('M') || ticker == "S1", ticker));
        Assert.Equal(["SML"], Query(store, "SELECT DISTINCT index_code FROM review;"));

        var again = new StringWriter();

        Assert.Equal(0, await new ReviewerDesk(clock, store.DatabaseFile, store.Root, again).PendingAsync(word: true, from: night));
        Assert.Contains("review: 0 index-night(s)", again.ToString(), StringComparison.Ordinal);
    }
}
