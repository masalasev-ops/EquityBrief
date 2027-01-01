using System.Globalization;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Data;

// What every account's orders and trades are worked from besides the rules' rows: the AI stock picker's picks of each of its
// accounts on an index, the paper versions' runs, the trained partner's picks, the day bars and round trips they are walked
// over, each stock's typical daily move on a night, the trailing stops earlier nights stored, and the nights the order
// changes wrote, which say whether a night has finished writing its records. The worker's order changes and the read
// surface's one read of each order's state read them here alone, so both work the same accounts from the same rows.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public sealed partial class PaperReads
{
    const string PickerPicksRead = @"
        SELECT p.session_date, p.rank, p.ticker, p.hold, p.take_profit, p.last_close, p.typical_move, n.prompt_version, r.ended_at
        FROM judge_pick p
        JOIN judge_run r ON r.run_id = p.run_id
        LEFT JOIN judge_pin n ON n.id = r.pin_id
        WHERE r.index_code = $index AND p.session_date >= $from AND p.session_date <= $night AND p.run_id NOT LIKE 'judge-replay-%' AND p.in_quarter = 1
          AND (($suffix IS NULL AND (r.standing IS NULL OR r.standing = 'running')) OR ($suffix IS NOT NULL AND r.run_id LIKE '%' || $suffix))
        ORDER BY p.session_date, p.rank;";

    const string PickerRankedRead = @"
        SELECT p.session_date, p.rank, p.ticker, p.hold, p.take_profit, p.last_close, p.typical_move, n.prompt_version, p.in_quarter, r.ended_at
        FROM judge_pick p
        JOIN judge_run r ON r.run_id = p.run_id
        LEFT JOIN judge_pin n ON n.id = r.pin_id
        WHERE r.index_code = $index AND p.session_date >= $from AND p.session_date <= $night AND p.run_id NOT LIKE 'judge-replay-%'
          AND (r.standing IS NULL OR r.standing = 'running')
        ORDER BY p.session_date, p.rank;";

    static readonly string PartnerPicksRead = $@"
        SELECT session_date, rank, ticker, '{PartnerPicks.Hold}', '{PartnerPicks.Shape}', last_close, typical_move, '', written_at
        FROM partner_pick
        WHERE index_code = $index AND session_date >= $from AND session_date <= $night
        ORDER BY session_date, rank;";

    const string PaperVersionRuns = @"
        SELECT DISTINCT run_id FROM judge_run
        WHERE index_code = $index AND standing = 'paper' AND session_date >= $from AND session_date <= $night AND run_id NOT LIKE 'judge-replay-%';";

    const string PickerBarRows = @"
        SELECT ticker, session_date, open, close, low, raw_close FROM bar
        WHERE session_date >= $from AND session_date <= $night AND ticker IN (SELECT value FROM json_each($tickers))
        ORDER BY ticker, session_date;";

    // Each read off the index the pages' reads carry its last term for, and each into a table keyed by stock and night; an index
    // holds one stock's rows of a night in the order they were written, so the row each key keeps is the one a scan kept.
    // see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
    const string PickerCostRows = @"
        SELECT ticker, session_date, cost FROM member_reading
        WHERE cost IS NOT NULL AND session_date >= $from AND ticker IN (SELECT value FROM json_each($tickers)) AND ticker <> '';";

    const string TypicalMoveRows = "SELECT ticker, value FROM indicator WHERE name = $name AND session_date = $night AND value > 0 AND session_date <> '';";

    const string TrailStopsBefore = @"
        SELECT family, ticker, listed_on, session_date, first_stop, stop FROM trail_stop
        WHERE index_code = $index AND session_date >= $from AND session_date < $night
        ORDER BY session_date, run_id;";

    // Off the store's own table and no view of it, since a night whose every line a page leaves out was written all the same.
    const string WrittenNights = "SELECT MIN(session_date), MAX(session_date) FROM main.order_change;";

    // One account's stored picks on an index from a night to a night: the running version's, a paper version's by its run's
    // ending, or with `partner` the trained partner's; each with its night, rank, stock, hold, take-profit shape, close, typical
    // daily move and the prompt version it was made under, a pick with no typical move left out.
    public async Task<IReadOnlyList<StoredPick>> PickerPicksAsync(string index, DateOnly from, DateOnly night, string? suffix, bool partner)
    {
        var picks = new List<StoredPick>();

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = partner ? PartnerPicksRead : PickerPicksRead;
        select.Parameters.AddWithValue("$index", index);
        select.Parameters.AddWithValue("$from", Text(from));
        select.Parameters.AddWithValue("$night", Text(night));
        select.Parameters.AddWithValue("$suffix", (object?)suffix ?? DBNull.Value);

        await using var rows = await select.ExecuteReaderAsync();

        while (await rows.ReadAsync())
        {
            if (rows.IsDBNull(6))
            {
                continue;
            }

            picks.Add(new StoredPick(Day(rows.GetString(0)), rows.GetInt32(1), rows.GetString(2), rows.GetString(3), rows.GetString(4), Money.FromStorage(rows.GetString(5)), rows.GetDouble(6), rows.IsDBNull(7) ? string.Empty : rows.GetString(7))
            {
                BuysFrom = BuysFrom(Day(rows.GetString(0)), rows, 8),
            });
        }

        return picks;
    }

    // The first open after a pick's run stored it, read off the instant stored in the column given, none where none is stored.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    static DateOnly? BuysFrom(DateOnly night, System.Data.Common.DbDataReader rows, int column) =>
        rows.IsDBNull(column) || !DateTimeOffset.TryParse(rows.GetString(column), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var stored)
            ? null
            : PickerMorning.OpenFor(night, stored, NewYork);

    static readonly TimeZoneInfo NewYork = Core.Time.SessionZones.ResolveSessionZone(Core.Time.SessionZones.UnitedStates);

    // Every pick the running standing's versions ranked on an index from a night to a night, whatever its prompt version and
    // whether or not it was in the best quarter, each marked so: what the picker page's earlier versions and its fixed 5 are
    // worked from, a pick with no typical move left out.
    public async Task<IReadOnlyList<StoredPick>> PickerRankedPicksAsync(string index, DateOnly from, DateOnly night)
    {
        var picks = new List<StoredPick>();

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = PickerRankedRead;
        select.Parameters.AddWithValue("$index", index);
        select.Parameters.AddWithValue("$from", Text(from));
        select.Parameters.AddWithValue("$night", Text(night));

        await using var rows = await select.ExecuteReaderAsync();

        while (await rows.ReadAsync())
        {
            if (rows.IsDBNull(6))
            {
                continue;
            }

            picks.Add(new StoredPick(Day(rows.GetString(0)), rows.GetInt32(1), rows.GetString(2), rows.GetString(3), rows.GetString(4), Money.FromStorage(rows.GetString(5)), rows.GetDouble(6), rows.IsDBNull(7) ? string.Empty : rows.GetString(7), rows.GetInt64(8) == 1)
            {
                BuysFrom = BuysFrom(Day(rows.GetString(0)), rows, 9),
            });
        }

        return picks;
    }

    // What each of the picker's versions tests, by index name and number, which every page and message names it for.
    // see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
    // see: Everything running lists each test as what its rule does and what the test does instead
    public async Task<IReadOnlyDictionary<(string Index, int Made), string>> PickerTestsAsync()
    {
        var tests = new Dictionary<(string Index, int Made), string>();

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT index_code, made, made_from, rule_line IS NOT NULL FROM picker_version ORDER BY id;";

        await using var rows = await select.ExecuteReaderAsync();

        while (await rows.ReadAsync())
        {
            tests[(Core.Candidates.OwnStepCandidate.NameOf(rows.GetString(0)), rows.GetInt32(1))] =
                Core.Judge.PickerTests.Of(rows.GetString(2), ownRule: rows.GetInt64(3) == 1).Name;
        }

        return tests;
    }

    // The numbers of the picker's paper versions that ran on an index over the nights given.
    public async Task<IReadOnlyList<int>> PaperVersionsAsync(string index, DateOnly from, DateOnly night)
    {
        var made = new SortedSet<int>();

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = PaperVersionRuns;
        select.Parameters.AddWithValue("$index", index);
        select.Parameters.AddWithValue("$from", Text(from));
        select.Parameters.AddWithValue("$night", Text(night));

        await using var rows = await select.ExecuteReaderAsync();

        while (await rows.ReadAsync())
        {
            var run = rows.GetString(0);

            if (int.TryParse(run[(run.LastIndexOf('-') + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                made.Add(number);
            }
        }

        return [.. made];
    }

    // Each stock's day bars from a night to a night, its open, close and low at the prices they traded at, oldest first.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<PickerBar>>> PickerBarsAsync(IReadOnlyCollection<string> tickers, DateOnly from, DateOnly night)
    {
        var bars = new Dictionary<string, List<(DateOnly Session, double Open, double Close, double Low, double RawClose)>>(StringComparer.Ordinal);

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = PickerBarRows;
        select.Parameters.AddWithValue("$from", Text(from));
        select.Parameters.AddWithValue("$night", Text(night));
        select.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(tickers));

        await using var rows = await select.ExecuteReaderAsync();

        while (await rows.ReadAsync())
        {
            var ticker = rows.GetString(0);

            if (!bars.TryGetValue(ticker, out var list))
            {
                bars[ticker] = list = [];
            }

            list.Add((Day(rows.GetString(1)), Statistic.FromPrice(Money.FromStorage(rows.GetString(2))), Statistic.FromPrice(Money.FromStorage(rows.GetString(3))), Statistic.FromPrice(Money.FromStorage(rows.GetString(4))), rows.IsDBNull(5) ? 0 : Statistic.FromPrice(Money.FromStorage(rows.GetString(5)))));
        }

        return bars.ToDictionary(pair => pair.Key, pair => PickerBars(pair.Value), StringComparer.Ordinal);
    }

    // A stock's day bars at the prices they traded at on the shares of the newest, each with the splits after it.
    public static IReadOnlyList<PickerBar> PickerBars(IReadOnlyList<(DateOnly Session, double Open, double Close, double Low, double RawClose)> stored)
    {
        var splits = AsTraded.SplitsAfter([.. stored.Select(row => (row.Close, row.RawClose))]);

        return [.. AsTraded.Rows(stored).Select((row, at) => new PickerBar(row.Session, row.Open, row.Close, row.Low, splits[at]))];
    }

    // Each stock's round trip on each session from a night, in per cent of its price, as the member readings store it.
    public async Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), double>> PickerCostsAsync(IReadOnlyCollection<string> tickers, DateOnly from)
    {
        var costs = new Dictionary<(string, DateOnly), double>();

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = PickerCostRows;
        select.Parameters.AddWithValue("$from", Text(from));
        select.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(tickers));

        await using var rows = await select.ExecuteReaderAsync();

        while (await rows.ReadAsync())
        {
            costs[(rows.GetString(0), Day(rows.GetString(1)))] = rows.GetDouble(2);
        }

        return costs;
    }

    // Every stock's typical daily move on a night, as the fill step reads it.
    public async Task<IReadOnlyDictionary<string, double>> TypicalMovesAsync(DateOnly night)
    {
        var moves = new Dictionary<string, double>(StringComparer.Ordinal);

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = TypicalMoveRows;
        select.Parameters.AddWithValue("$name", Core.Indicators.IndicatorSeries.Atr14);
        select.Parameters.AddWithValue("$night", Text(night));

        await using var rows = await select.ExecuteReaderAsync();

        while (await rows.ReadAsync())
        {
            moves[rows.GetString(0)] = rows.GetDouble(1);
        }

        return moves;
    }

    // The trailing stops the nights from a night up to the one given stored for an index's trailing trades.
    public async Task<IReadOnlyList<TrailStopRow>> TrailStopsBeforeAsync(string index, DateOnly from, DateOnly night)
    {
        var rows = new List<TrailStopRow>();

        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = TrailStopsBefore;
        select.Parameters.AddWithValue("$index", index);
        select.Parameters.AddWithValue("$from", Text(from));
        select.Parameters.AddWithValue("$night", Text(night));

        await using var read = await select.ExecuteReaderAsync();

        while (await read.ReadAsync())
        {
            rows.Add(new TrailStopRow(read.GetString(0), read.GetString(1), Day(read.GetString(2)), Day(read.GetString(3)), Money.FromStorage(read.GetString(4)), Money.FromStorage(read.GetString(5))));
        }

        return rows;
    }

    // The first and the newest night the order changes wrote, none where they wrote none: a night is written once the order
    // changes, the night's last writer after the AI stock picker, have written it or a later night.
    public async Task<(DateOnly? First, DateOnly? Newest)> WrittenNightsAsync()
    {
        await using var connection = Open();
        await using var select = connection.CreateCommand();

        select.CommandText = WrittenNights;

        await using var read = await select.ExecuteReaderAsync();

        return await read.ReadAsync() && !read.IsDBNull(0) ? (Day(read.GetString(0)), Day(read.GetString(1))) : (null, null);
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
