using System.Globalization;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EquityBrief.Tests.Checks;

// A night's stored readings shorter than the list, worked by hand: read as its first readings with the rest unknown, so the
// matcher and the reviewer find the same past cases as from a whole row, now and when the list grows; and a night reviewed
// from short rows reviewed again as a second pass beside the first, which the page reads in its place.
// see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first
public partial class FixtureExpectations
{
    // Forty cases closed before the night, each a whole row; a pick whose rsi is 51. Matched on rsi, the cases most like it and
    // what they made are the same from its whole row, from a row stored before nine readings joined the list, and with the list
    // lengthened by five constructed readings that neither the cases nor the pick hold; a row longer than the list reads none.
    [Fact]
    public void AShortStoredRowFindsTheSameCasesNowAndWhenTheListGrows()
    {
        var night = new DateOnly(2026, 11, 20);
        var cases = Enumerable.Range(0, 40)
            .Select(at => new ReviewCase($"C{at}", new DateOnly(2018, 1, 2).AddDays(at * 30), new DateOnly(2018, 1, 9).AddDays(at * 30), ReviewReadings(50 + (at % 5)), at % 3 == 0 ? -1.0 : 1.0, at % 3 != 0))
            .ToArray();
        var whole = ReviewReadings(51);
        double?[] stored = [.. whole.Take(LedgerReadings.Count - 9)];

        Assert.True(ReviewRsi < stored.Length, "the reading matched on lies within the short row");

        var fromWhole = Reviewer.MostLike(cases, night, "PICK", whole, [ReviewRsi]).Select(one => one.Ticker).ToArray();
        var fromShort = Reviewer.MostLike(cases, night, "PICK", Reviewer.AsListed(stored, LedgerReadings.Count)!, [ReviewRsi]).Select(one => one.Ticker).ToArray();

        Assert.Equal(40, fromWhole.Length);
        Assert.Equal(fromWhole, fromShort);
        Assert.Equal(
            Reviewer.Expect(cases, night, "PICK", whole, [ReviewRsi], ["rsi"], ChanceForm.Target),
            Reviewer.Expect(cases, night, "PICK", Reviewer.AsListed(stored, LedgerReadings.Count)!, [ReviewRsi], ["rsi"], ChanceForm.Target));

        // The list lengthened by five readings: every stored row, the cases' and the pick's, is now shorter than it.
        var longer = LedgerReadings.Count + 5;
        var grown = cases.Select(one => one with { Readings = Reviewer.AsListed(one.Readings, longer)! }).ToArray();

        Assert.Equal(fromWhole, Reviewer.MostLike(grown, night, "PICK", Reviewer.AsListed(whole, longer)!, [ReviewRsi]).Select(one => one.Ticker));
        Assert.Equal(fromWhole, Reviewer.MostLike(grown, night, "PICK", Reviewer.AsListed(stored, longer)!, [ReviewRsi]).Select(one => one.Ticker));
        Assert.Equal(new double?[] { 1, 2, null, null }, Reviewer.AsListed([1, 2], 4));
        Assert.Null(Reviewer.AsListed([1, 2, 3], 2));
    }

    // Over a constructed store: the S&P 600 pullback's learned score weighs rsi alone, forty setups closed before the night
    // each made $1, and the night's 120 members' rows were stored before nine readings joined the list. The night was reviewed
    // once with no figure, as before the fix. Reworked, it is reviewed again as the second pass, each pick drawn from the forty;
    // the first pass stands as written, the page reads the second, and reworked again nothing is pending.
    [Fact]
    public async Task ANightReviewedFromShortRowsIsReviewedAgainBesideTheFirstAndThePageReadsTheSecond()
    {
        using var store = new TemporaryStore().Migrated();
        var night = new DateOnly(2026, 11, 20);
        var model = new RidgeModel([ReviewRsi], [1.0], [50.0], [5.0], [0.0, 0.0], 0, 400, -1, 1, new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal));

        store.Execute("INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds) VALUES ('loop-test-SML-1', '2026-11', 'SML', '2026-11-06', '2026-11-07T12:00:00Z', '2026-11-07T12:01:00Z', 5);");
        store.Execute(
            "INSERT INTO loop_model (run_id, index_code, family, kind, year, learned_from, learned_before, setups, readings, parameters, hash, pin, words) " +
            $"VALUES ('loop-test-SML-1', 'SML', 'pullback', 'ridge', 2026, '2005-01-03', '2026-01-02', 400, 'rsi', '{model.Canonical()}', '{model.Hash}', '{RidgeScore.Version}', 'the score weighs most rsi higher');");

        using (var connection = store.Open())
        using (var transaction = connection.BeginTransaction())
        {
            using var insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, trail, cap, result, cost, edge, end, ended_on, settled, source, pin, rsi) VALUES ('SML', 'pullback', $ticker, $session, 'r', 1, 1, '100', '95', '110', NULL, 63, 1.0, 0, 1.0, 'target', $ended, 1, 'night', 'p', $rsi);";
            insert.Parameters.AddWithValue("$ticker", string.Empty);
            insert.Parameters.AddWithValue("$session", string.Empty);
            insert.Parameters.AddWithValue("$ended", string.Empty);
            insert.Parameters.AddWithValue("$rsi", 0.0);

            for (var at = 0; at < 40; at++)
            {
                insert.Parameters["$ticker"].Value = $"B{at}";
                insert.Parameters["$session"].Value = new DateOnly(2021, 1, 4).AddDays(at * 30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                insert.Parameters["$ended"].Value = new DateOnly(2021, 1, 11).AddDays(at * 30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                insert.Parameters["$rsi"].Value = 50.0 + (at % 5);
                insert.ExecuteNonQuery();
            }

            using var pick = connection.CreateCommand();

            pick.Transaction = transaction;
            pick.CommandText = "INSERT INTO index_family_pick (index_code, session_date, ticker, family, state, place, also, held_index, held_family, held_night) VALUES " +
                "('SML', '2026-11-20', 'P1', 'pullback', 'listed', 1, '[]', NULL, NULL, NULL), ('SML', '2026-11-20', 'P2', 'pullback', 'listed', 2, '[]', NULL, NULL, NULL);";
            pick.ExecuteNonQuery();

            using var reading = connection.CreateCommand();

            reading.Transaction = transaction;
            reading.CommandText = "INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('SML', '2026-11-20', $ticker, $readings, $pin, 'night');";
            reading.Parameters.AddWithValue("$ticker", string.Empty);
            reading.Parameters.AddWithValue("$readings", Worker.Ledger.SetupLedger.ReadingsText([.. ReviewReadings(51).Take(LedgerReadings.Count - 9)]));
            reading.Parameters.AddWithValue("$pin", LedgerReadings.Version);

            foreach (var ticker in Enumerable.Range(0, 118).Select(at => $"M{at}").Concat(["P1", "P2"]))
            {
                reading.Parameters["$ticker"].Value = ticker;
                reading.ExecuteNonQuery();
            }

            using var first = connection.CreateCommand();

            first.Transaction = transaction;
            first.CommandText = "INSERT INTO review (night, index_code, family, kind, ticker, cases, reached, mean, matched_on, run_id) VALUES " +
                "('2026-11-20', 'SML', 'pullback', 'pick', 'P1', NULL, NULL, NULL, 'rsi', 'before'), ('2026-11-20', 'SML', 'pullback', 'pick', 'P2', NULL, NULL, NULL, 'rsi', 'before');";
            first.ExecuteNonQuery();
            transaction.Commit();
        }

        long Count(string sql)
        {
            using var connection = store.Open();
            using var command = connection.CreateCommand();

            command.CommandText = sql;

            return (long)command.ExecuteScalar()!;
        }

        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var output = new StringWriter();
        var desk = new ReviewerDesk(clock, store.DatabaseFile, store.Root, output);

        Assert.Equal(0, await desk.ReworkAsync(word: false));
        Assert.Contains("review: 1 index-night(s) reviewed from readings shorter than the list", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, Count("SELECT COUNT(*) FROM review WHERE pass = 2;"));

        Assert.Equal(0, await desk.ReworkAsync(word: true));
        Assert.Equal(2, Count("SELECT COUNT(*) FROM review WHERE pass = 2 AND kind = 'pick' AND cases = 40 AND reached = 40 AND mean = 1.0;"));
        Assert.Equal(Reviewer.RandomMembers, Count("SELECT COUNT(*) FROM review WHERE pass = 2 AND kind = 'random' AND cases = 40;"));
        Assert.Equal(2, Count("SELECT COUNT(*) FROM review WHERE pass = 1 AND cases IS NULL AND run_id = 'before';"));

        var reviews = await new Api.Reading.ReadApi(store.DatabaseFile, clock).PickReviewsAsync();

        Assert.Equal(40, reviews.For("SML", night, "pullback", "P1")!.Cases);

        var again = new StringWriter();

        Assert.Equal(0, await new ReviewerDesk(clock, store.DatabaseFile, store.Root, again).ReworkAsync(word: true));
        Assert.Contains("review: 0 index-night(s) reviewed from readings shorter than the list", again.ToString(), StringComparison.Ordinal);
        Assert.Throws<SqliteException>(() => store.Execute("UPDATE review SET pass = 3;"));
    }
}
