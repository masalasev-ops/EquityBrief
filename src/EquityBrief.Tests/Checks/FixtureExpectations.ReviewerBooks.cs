using System.Globalization;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, the reviewer's books and survivors: a book's holding is matched among its book's past holdings that
// closed before its night as a pick is, each judged on its edge over the index's stocks a month, and its line is worked by
// hand; the sector heavyweights' card says their past holdings are stored nowhere where the line would be; a queued
// survivor's pick is matched among the setups its own line keeps, each walked under its own plan, and its row on the
// Improvement loop page says what history expected of its picks; and a night reviewed before its books were is reviewed for
// them alone.
// see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks
// see: A queued survivor's picks are matched among the setups its own line keeps, walked under its own plan
public partial class FixtureExpectations
{
    // A book's holding held 61 days with an edge of 3 points over the index's stocks: 61 / 30.4375 = 2.0041 months, so
    // 3 / 2.0041 = 1.4969 points a month.
    [Fact]
    public void ABooksHoldingIsJudgedInPointsAMonthAgainstTheIndexsStocksAndItsLineIsWorkedByHand()
    {
        var bought = new DateOnly(2020, 3, 2);

        Assert.Equal(1.4969, Reviewer.PointsAMonth(0.03, bought, bought.AddDays(61))!.Value, 4);
        Assert.Equal(-0.75, Reviewer.PointsAMonth(-0.03, bought, bought.AddDays(122))!.Value, 2);
        Assert.Null(Reviewer.PointsAMonth(0.03, bought, bought));

        Assert.Equal("Past holdings most like this one: of the 40 most like it, 30 (75%) beat the index's stocks over the hold; on average +1.5 points a month against them.", Reviewer.BookLine(new Expectation(40, 30, 1.4969)));
        Assert.Equal("Past holdings most like this one: of the 32 most like it, 8 (25%) beat the index's stocks over the hold; on average -0.8 points a month against them.", Reviewer.BookLine(new Expectation(32, 8, -0.76)));
        Assert.Equal(Reviewer.TooFewHoldings, Reviewer.BookLine(null));

        // The card's section: a book's line in holdings and points a month, the readings under a fold and no result of its own;
        // the line names no stock and no date.
        var drawn = MarkRenderer.ReviewedPart(new PickReviewView(40, 30, 1.4969, ["rsi"], null, null, null) { Book = true }, "S&P 500");

        Assert.Contains("beat the index's stocks over the hold; on average +1.5 points a month against them.", drawn, StringComparison.Ordinal);
        Assert.Contains("The readings the past holdings were matched on", drawn, StringComparison.Ordinal);
        Assert.Contains("These are past holdings like this one on the S&amp;P 500, not this stock's chance.", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("per $1 risked", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("This pick", drawn, StringComparison.Ordinal);
        Assert.DoesNotMatch("[0-9]{4}-[0-9]{2}|[A-Z]{3,}", Reviewer.BookLine(new Expectation(40, 30, 1.4969)).Replace("Past", "past", StringComparison.Ordinal));

        // The sector heavyweights' card, where the line would be: the fixed sentence, never a blank.
        var heavy = new MarkRenderer().DecisionCard(new DecisionCardView("GSPC", new DateOnly(2026, 11, 20), Core.Families.HeavyweightRule.Name, "XYZ", "The sector heavyweights on the S&P 500", 50m, 47m, null, [], null), linked: true);

        Assert.Contains(Reviewer.NoHoldings, heavy, StringComparison.Ordinal);

        var pullback = new MarkRenderer().DecisionCard(new DecisionCardView("GSPC", new DateOnly(2026, 11, 20), "pullback", "XYZ", "The pullback on the S&P 500", 50m, 47m, 56m, [], null), linked: true);

        Assert.DoesNotContain(Reviewer.NoHoldings, pullback, StringComparison.Ordinal);
    }

    // Over a constructed store: the S&P 500's Quality at a fair price weighs rsi alone; forty of its past holdings closed before
    // the night of 2026-11-20, thirty beating the index's stocks by 3 points over 61 days and ten trailing them by 3 points over
    // 122 days, and five more closed on the night, trailing by 50 points. The night chose Q1 at its reshuffle, and its pullback
    // pick was reviewed already. The night is pending only from a first night on or before it; reviewed, Q1 is written with
    // what its forty past holdings made a month against the index's stocks, the night's draw beside it, and the pullback not
    // again.
    [Fact]
    public async Task ABooksHoldingIsReviewedAmongItsBooksPastHoldingsOnANightReviewedBeforeItsBooksWere()
    {
        using var store = new TemporaryStore().Migrated();
        var night = new DateOnly(2026, 11, 20);
        var model = new RidgeModel([ReviewRsi], [1.0], [50.0], [5.0], [0.0, 0.0], 0, 400, -1, 1, new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal));

        store.Execute("INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds) VALUES ('loop-test-GSPC-1', '2026-11', 'GSPC', '2026-11-06', '2026-11-07T12:00:00Z', '2026-11-07T12:01:00Z', 5);");
        store.Execute(
            "INSERT INTO loop_model (run_id, index_code, family, kind, year, learned_from, learned_before, setups, readings, parameters, hash, pin, words) " +
            $"VALUES ('loop-test-GSPC-1', 'GSPC', 'quality', 'ridge', 2026, '2005-01-03', '2026-01-02', 400, 'rsi', '{model.Canonical()}', '{model.Hash}', '{RidgeScore.Version}', 'the score weighs most rsi higher');");

        using (var connection = store.Open())
        using (var transaction = connection.BeginTransaction())
        {
            void Holding(string ticker, DateOnly session, DateOnly ended, double edge)
            {
                using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = "INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, cap, result, cost, edge, end, ended_on, settled, source, pin, last_end, last_settled, run_id, rsi) VALUES ('GSPC', 'quality', $ticker, $session, 'r', 1, 1, '100', '0', NULL, 252, $edge, 0, $edge, 'rebalance', $ended, 1, 'long', 'p', 'rebalance', 1, 'r', 51);";
                insert.Parameters.AddWithValue("$ticker", ticker);
                insert.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                insert.Parameters.AddWithValue("$ended", ended.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                insert.Parameters.AddWithValue("$edge", edge);
                insert.ExecuteNonQuery();
            }

            for (var at = 0; at < 30; at++)
            {
                Holding($"W{at}", new DateOnly(2010, 1, 4).AddDays(at * 90), new DateOnly(2010, 1, 4).AddDays(at * 90 + 61), 0.03);
            }

            for (var at = 0; at < 10; at++)
            {
                Holding($"L{at}", new DateOnly(2016, 1, 4).AddDays(at * 150), new DateOnly(2016, 1, 4).AddDays(at * 150 + 122), -0.03);
            }

            for (var at = 0; at < 5; at++)
            {
                Holding($"N{at}", night.AddDays(-61), night, -0.5);
            }

            using var chosen = connection.CreateCommand();

            chosen.Transaction = transaction;
            chosen.CommandText =
                "INSERT INTO quality_holding (rule, index_code, ticker, chosen_on, buy_close, growth, through, end_reason) VALUES ('provisional', 'GSPC', 'Q1', '2026-11-20', '100', 1.0, '2026-11-20', 'open'), ('a variant', 'GSPC', 'Q1', '2026-11-20', '100', 1.0, '2026-11-20', 'open');" +
                "INSERT INTO family_pick (session_date, ticker, family, state, place, also) VALUES ('2026-11-20', 'P1', 'pullback', 'listed', 1, '[]');" +
                "INSERT INTO review (night, index_code, family, kind, ticker, cases, reached, mean, matched_on, run_id) VALUES ('2026-11-20', 'GSPC', 'pullback', 'pick', 'P1', NULL, NULL, NULL, '', 'earlier');";
            chosen.ExecuteNonQuery();

            using var reading = connection.CreateCommand();

            reading.Transaction = transaction;
            reading.CommandText = "INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('GSPC', '2026-11-20', $ticker, $readings, $pin, 'night');";
            reading.Parameters.AddWithValue("$ticker", string.Empty);
            reading.Parameters.AddWithValue("$readings", Worker.Ledger.SetupLedger.ReadingsText(ReviewReadings(51)));
            reading.Parameters.AddWithValue("$pin", LedgerReadings.Version);

            foreach (var ticker in Enumerable.Range(0, 119).Select(at => $"M{at}").Append("Q1"))
            {
                reading.Parameters["$ticker"].Value = ticker;
                reading.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 21, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var output = new StringWriter();
        var desk = new ReviewerDesk(clock, store.DatabaseFile, store.Root, output);

        // Before the first night the pending review reads books on, the night is not pending; from a first night on or
        // before it, it is.
        Assert.True(night < ReviewerDesk.BooksAndSurvivorsFrom);
        Assert.Equal(0, await desk.PendingAsync(word: false));
        Assert.Contains("review: 0 index-night(s)", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, await desk.PendingAsync(word: false, from: night));
        Assert.Contains("review: 1 index-night(s)", output.ToString(), StringComparison.Ordinal);

        Assert.Equal(0, await desk.PendingAsync(word: true, from: night));

        // Q1 once, though two rules chose it: 40 past holdings, 30 beating the index's stocks by 3 points over 61 days,
        // 91.3125 / 61 = 1.49693 a month, and 10 trailing by 3 over 122 days, -0.74846 a month; their mean (44.90779 -
        // 7.48463) / 40 = 0.9356 points a month; the five closed on the night never counted.
        Assert.Equal(["Q1|40|30|0.9356"], Query(store, "SELECT ticker || '|' || cases || '|' || reached || '|' || printf('%.4f', mean) FROM review WHERE family = 'quality' AND kind = 'pick';"));
        Assert.Equal([Reviewer.RandomMembers.ToString(CultureInfo.InvariantCulture)], Query(store, "SELECT COUNT(*) FROM review WHERE family = 'quality' AND kind = 'random';"));
        Assert.Equal(["P1|earlier"], Query(store, "SELECT ticker || '|' || run_id FROM review WHERE family = 'pullback';"));

        var again = new StringWriter();

        Assert.Equal(0, await new ReviewerDesk(clock, store.DatabaseFile, store.Root, again).RunAsync("GSPC", night, word: true));
        Assert.Contains("is reviewed already", again.ToString(), StringComparison.Ordinal);
    }

    // A survivor's past cases: of fifty S&P 600 pullbacks, the forty its line keeps at its cut points, their rsi in its
    // lowest tenths, are walked under its own plan for its own time limit, thirty-five closing before the night of 2026-11-20
    // and reaching their sale at $1 per $1 risked and five on the night; the ten its line does not keep, which would lose
    // $9, are never walked. Its pick is matched among the thirty-five alone.
    [Fact]
    public async Task AQueuedSurvivorsPickIsMatchedAmongTheSetupsItsOwnLineKeepsWalkedUnderItsOwnPlan()
    {
        using var store = new TemporaryStore().Migrated();
        var night = new DateOnly(2026, 11, 20);
        var line = IdeaGrammar.Parse("event pullback(600) · if rsi below tenth 4 · buy next open · stop 2 typical days · take profit whole at 2 risks · sell after 63 sessions").Line!;
        IReadOnlyDictionary<string, double[]> cuts = new Dictionary<string, double[]>(StringComparer.Ordinal) { ["rsi"] = [10, 20, 30, 40, 50, 60, 70, 80, 90] };
        var sessions = new List<DateOnly>();

        using (var connection = store.Open())
        using (var transaction = connection.BeginTransaction())
        {
            void Setup(string table, string ticker, DateOnly session, double rsi)
            {
                using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = table == "long_setup"
                    ? "INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, cap, result, cost, edge, end, ended_on, settled, source, pin, last_end, last_settled, run_id, rsi) VALUES ('SML', 'pullback', $ticker, $session, 'r', 1, 1, '100', '95', '110', 63, NULL, 0, NULL, 'open', NULL, 0, 'long', 'p', 'open', 0, 'r', $rsi);"
                    : "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, trail, cap, result, cost, edge, end, ended_on, settled, source, pin, rsi) VALUES ('SML', 'pullback', $ticker, $session, 'r', 1, 1, '100', '95', '110', NULL, 63, NULL, 0, NULL, 'open', NULL, 0, 'night', 'p', $rsi);";
                insert.Parameters.AddWithValue("$ticker", ticker);
                insert.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                insert.Parameters.AddWithValue("$rsi", rsi);
                insert.ExecuteNonQuery();
                sessions.Add(session);
                sessions.Add(session.AddDays(7));
            }

            for (var at = 0; at < 35; at++)
            {
                Setup(at % 2 == 0 ? "long_setup" : "setup", $"K{at}", (at % 2 == 0 ? new DateOnly(2010, 1, 4) : new DateOnly(2021, 1, 4)).AddDays(at * 30), 25);
            }

            for (var at = 0; at < 5; at++)
            {
                Setup("setup", $"N{at}", night.AddDays(-7), 25);
            }

            for (var at = 0; at < 10; at++)
            {
                Setup("setup", $"X{at}", new DateOnly(2022, 1, 4).AddDays(at * 30), 95);
            }

            transaction.Commit();
        }

        DateOnly[] calendar = [.. sessions.Distinct().Order()];
        var capped = new List<int>();

        PlanPick? Walk(PlanPointTest.FlaggedSetup flagged)
        {
            lock (capped)
            {
                capped.Add(flagged.Cap);
            }

            var lost = flagged.Ticker.StartsWith('X');

            return new PlanPick(flagged.Session.Year, "era", "calm", true, lost ? -9.0 : 1.0, null, 5, lost ? "stop" : "target", Array.BinarySearch(calendar, flagged.Session.AddDays(7)), null) { Hit = !lost };
        }

        IReadOnlyList<ReviewCase> cases;

        using (var connection = new SqliteConnection(Data.StoreConnection.For(store.DatabaseFile)))
        {
            await connection.OpenAsync();
            cases = await ReviewerDesk.SurvivorCasesAsync(connection, line, cuts, Walk, calendar);
        }

        Assert.Equal(40, cases.Count);
        Assert.All(capped, cap => Assert.Equal(line.Sessions, cap));
        Assert.DoesNotContain(cases, one => one.Ticker.StartsWith('X'));
        Assert.Equal(new Expectation(35, 35, 1.0), Reviewer.Expect(cases, night, "PICK", ReviewReadings(25), [ReviewRsi], ["rsi"], ChanceForm.Target));

        // The page's row: what history expected of its picks, worked by hand.
        Assert.Equal("no pick reviewed yet", SinglePageApp.ExpectedWords(0, 0, null));
        Assert.Equal("too few past cases like its picks to count", SinglePageApp.ExpectedWords(3, 0, null));
        Assert.Equal("+$1.00 per $1, over 2 of its 3 picks", SinglePageApp.ExpectedWords(3, 2, 1.0));
        Assert.Equal("-$0.25 per $1, over 1 of its 1 pick", SinglePageApp.ExpectedWords(1, 1, -0.25));
    }

    // Over a constructed store: a queued S&P 600 pullback survivor picked S1 on the night of 2026-11-20, and its setup has no
    // learned score, so its pick is written under its own name with no figure and none of its family's rows; the night is
    // pending only from a first night on or before it.
    [Fact]
    public async Task AQueuedSurvivorsPickIsWrittenUnderItsOwnNameAndPendingFromItsFirstNight()
    {
        using var store = new TemporaryStore().Migrated();
        var night = new DateOnly(2026, 11, 20);

        store.Execute(
            "INSERT INTO survivor (id, notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES (7, 70, 'SML', 'pullback', 'event pullback(600) · if rsi below tenth 4 · buy next open · stop 2 typical days · take profit whole at 2 risks · sell after 63 sessions', '{\"rsi\":[10,20,30,40,50,60,70,80,90]}', '2026-11-13', '2026-11-14T12:00:00Z', 'r');" +
            "INSERT INTO survivor_pick (survivor_id, session_date, ticker, last_close, typical_move, run_id) VALUES (7, '2026-11-20', 'S1', '40', 1.2, 'r');");

        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 21, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var output = new StringWriter();
        var desk = new ReviewerDesk(clock, store.DatabaseFile, store.Root, output);

        Assert.Equal(0, await desk.PendingAsync(word: false));
        Assert.Contains("review: 0 index-night(s)", output.ToString(), StringComparison.Ordinal);

        Assert.Equal(0, await desk.PendingAsync(word: true, from: night));
        Assert.Contains("1 queued survivor pick(s)", output.ToString(), StringComparison.Ordinal);
        Assert.Equal([$"{SurvivorDesk.NameOf("pullback", 7)}|S1|none"], Query(store, "SELECT family || '|' || ticker || '|' || COALESCE(cases, 'none') FROM review;"));
    }
}
