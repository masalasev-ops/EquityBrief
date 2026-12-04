using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, the 24.41 correction of 2026-12-04: the reviewer reads an index's stocks on every session from the store
// once, whatever nights, holds and plans the picker's picks are matched under, and writes what it wrote reading them each time.
// see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
public partial class FixtureExpectations
{
    static readonly string[] OnceHolds = ["2 weeks", "1 week"];

    // Daily sessions from January 2010, so the past cases lie in six quarters. The S&P 400 holds twenty stocks and the S&P 600 ten,
    // each with a past case on every 24th session to the 312th, all rising and half of them four times as fast. On the 320th
    // session and the 330th the picker picked three of the S&P 400's, two of one hold under its two shapes and one of a shorter
    // hold, and on the 320th one of the S&P 600's.
    static TemporaryStore OnceStore(DateOnly[] days, params int[] nights)
    {
        var store = new TemporaryStore().Migrated();

        using var connection = store.Open();
        using var transaction = connection.BeginTransaction();

        void Add(string sql)
        {
            using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        foreach (var (index, stocks) in new[] { ("MID", 20), ("SML", 10) })
        {
            Add($"INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, ran_at, horizon) VALUES ('fit-{index}', '{index}', 1, 1, '2011-01-01T00:00:00Z', 10);");
            Add($"INSERT INTO partner_cell (run_id, index_code, kind, reading, fifth, cases) VALUES ('fit-{index}', '{index}', 'importance', 'rsi', 1, 1);");

            for (var at = 0; at < stocks; at++)
            {
                var ticker = $"{index}{at}";

                Add($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('{index}', '{ticker}', '2004-12-31', NULL, 'fund', 'r');");
                Add("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES "
                    + string.Join(", ", days.Select((day, on) => FormattableString.Invariant($"('{ticker}', '{On(day)}', '{100 + (on * (at % 2 == 0 ? 1.0 : 0.25)):0.00}', '{101 + (on * (at % 2 == 0 ? 1.0 : 0.25)):0.00}', '{99 + (on * (at % 2 == 0 ? 1.0 : 0.25)):0.00}', '{100 + (on * (at % 2 == 0 ? 1.0 : 0.25)):0.00}', '100', 1000, 'r')"))) + ";");
                Add("INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES "
                    + string.Join(", ", Enumerable.Range(1, 13).Select(one => one * 24).Append(320).Append(330).Select(on => $"('{index}', '{On(days[on])}', '{ticker}', '{Worker.Ledger.SetupLedger.ReadingsText(ReviewReadings(20 + ((on + (at * 7)) % 60)))}', '{LedgerReadings.Version}', 'night')")) + ";");
            }
        }

        foreach (var night in nights)
        {
            (string Index, int Stock, string Hold, string Shape)[] picks =
            [
                ("MID", 1, OnceHolds[0], JudgeMenu.Whole), ("MID", 2, OnceHolds[0], JudgeMenu.HalfThenGiveUp), ("MID", 3, OnceHolds[1], JudgeMenu.Whole),
                .. night == 320 ? [("SML", 4, OnceHolds[0], JudgeMenu.Whole)] : Array.Empty<(string, int, string, string)>(),
            ];

            foreach (var index in picks.Select(pick => pick.Index).Distinct())
            {
                Add("INSERT INTO judge_run (run_id, session_date, fact_version, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
                    + $"('judge-pick-{index}-{night}', '{On(days[night])}', 'v', 1, 'picked', '2011-05-01T23:00:00Z', '2011-05-01T23:10:00Z', 4, 1, 2, 0, '', '{index}', NULL);");
            }

            foreach (var (pick, rank) in picks.Select((pick, at) => (pick, at + 1)))
            {
                Add("INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields) VALUES "
                    + $"('{On(days[night])}', {rank}, 'judge-pick-{pick.Index}-{night}', '{pick.Index}', '{pick.Index}{pick.Stock}', '{pick.Hold}', '{pick.Shape}', 'r', '100', 2.0, '98', '104', NULL, NULL);");
            }
        }

        Add($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('MID0', '{On(days[^1])}', '100', '100', '100', '100', 1000, 'eod', '2011-05-01T22:00:00Z');");
        transaction.Commit();

        return store;
    }

    [Fact]
    public async Task AnIndexsPastSessionsAreReadOnceForEveryNightAndPlanAndEachPickIsMatchedAsItIsAlone()
    {
        var days = Weekdays(new DateOnly(2010, 1, 4), 340);
        var clock = FixedClock.At(new DateTimeOffset(2011, 5, 2, 4, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        const string Rows = "SELECT night || '|' || index_code || '|' || family || '|' || kind || '|' || ticker || '|' || COALESCE(cases, 'none') || '|' || COALESCE(reached, 'none') || '|' || COALESCE(mean, 'none') FROM review ORDER BY 1;";

        async Task<(IReadOnlyList<string> Written, string Said)> Reviewed(params int[] nights)
        {
            using var store = OnceStore(days, nights);
            var output = new StringWriter();

            Assert.Equal(0, await new ReviewerDesk(clock, store.DatabaseFile, store.Root, output).PendingAsync(word: true, from: days[300]));

            return (Query(store, Rows), output.ToString());
        }

        var both = await Reviewed(320, 330);
        var first = await Reviewed(320);
        var second = await Reviewed(330);

        Assert.Equal(first.Written.Concat(second.Written).Order(StringComparer.Ordinal), both.Written.Order(StringComparer.Ordinal));

        // Each index read once: the S&P 400 for two nights, two holds and two shapes, and then the S&P 600.
        Assert.Equal(
            ["review: reading the S&P 400's stocks on every session, which the AI stock picker's picks are matched among", "review: reading the S&P 600's stocks on every session, which the AI stock picker's picks are matched among"],
            both.Said.Split('\n').Select(line => line.Trim()).Where(line => line.Contains("on every session", StringComparison.Ordinal)));

        // Each pick's cases by hand, its own stock's left out. A 2-week hold's last case is twelve sessions before the night and a
        // 1-week hold's seven, so the case on the 312th session is one of the 320th night's under the shorter hold alone, and one
        // of every plan's on the 330th.
        IEnumerable<string> Cases(int night, string index, int stock) =>
            both.Written.Where(row => row.StartsWith($"{On(days[night])}|{index}|", StringComparison.Ordinal) && row.Contains($"|pick|{index}{stock}|", StringComparison.Ordinal)).Select(row => row.Split('|')[5]);

        Assert.Equal(["228"], Cases(320, "MID", 1));
        Assert.Equal(["228"], Cases(320, "MID", 2));
        Assert.Equal(["247"], Cases(320, "MID", 3));
        Assert.Equal(["108"], Cases(320, "SML", 4));
        Assert.Equal(["247", "247", "247"], new[] { 1, 2, 3 }.SelectMany(stock => Cases(330, "MID", stock)));
    }

    // A match taken nearest first holds what the whole pool sorted would: 1,200 cases over 120 stocks, 13 sessions apart so one
    // keeps another out, on two readings of few values so many stand the same distance away, against a sort of every one of them
    // here. More than the 250 a match keeps could be, so which are nearest is what it holds.
    [Fact]
    public void AMatchTakenNearestFirstIsTheWholePoolSorted()
    {
        SimilarSetup[] cases = [.. Enumerable.Range(0, 1200).Select(at => new SimilarSetup($"C{at * 7 % 120}", at / 120 * 13, [at * 11 % 7, ((at * 3) + (at / 120)) % 5], 0))];

        (double Result, bool Reached)? Walk(int row) => row % 9 == 4 ? null : (row * 37 % 101, row % 3 == 0);

        double Place(int reading, double value) => SimilarSetups.Place([.. cases.Select(one => one.Readings[reading]).Order()], value);

        foreach (var own in new double[][] { [0, 0], [2, 3], [4, 1] })
        {
            var sorted = Enumerable.Range(0, cases.Length)
                .Where(row => cases[row].Ticker != "C3")
                .OrderBy(row => Math.Sqrt(Enumerable.Range(0, 2).Sum(at => Math.Pow(Place(at, cases[row].Readings[at]) - Place(at, own[at]), 2))))
                .ThenBy(row => cases[row].Ticker, StringComparer.Ordinal)
                .ThenBy(row => cases[row].Session);
            var kept = new List<int>();

            foreach (var row in sorted)
            {
                if (kept.Count < SimilarSetups.Nearest && Walk(row) is not null && !kept.Any(one => cases[one].Ticker == cases[row].Ticker && Math.Abs(cases[one].Session - cases[row].Session) < SimilarSetups.TickerSessions))
                {
                    kept.Add(row);
                }
            }

            Assert.Equal(SimilarSetups.Nearest, kept.Count);

            var expected = new PickerCases.Pool(cases, 2).Expect("C3", own, Walk)!;

            Assert.Equal((kept.Count, kept.Count(row => Walk(row)!.Value.Reached)), (expected.Cases, expected.Reached));
            Assert.Equal(kept.Average(row => Walk(row)!.Value.Result), expected.Mean, 9);
        }
    }
}
