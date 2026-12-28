using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Data;

public sealed partial class PaperReads
{
    // The S&P 500's registered rules' trades kept under a plan, their fill and sale as the fill step stored them, and from
    // 23.10's second part the swing filter's rules' the same; the S&P 400's and 600's the same; and every index's dip rules',
    // the dip's own step storing a fill and an end once the trade ends. A fill or an end after the night asked for is read as
    // not yet come.
    // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
    const string PlannedUpTo = @"
        SELECT t.candidate, 'GSPC', t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, t.target, NULL, t.cap, t.plan,
               CASE WHEN f.filled_on <= $on THEN f.filled_on END, CASE WHEN f.filled_on <= $on THEN f.fill END,
               CASE WHEN f.reason IS NOT NULL AND f.filled_on IS NULL THEN 1 ELSE 0 END,
               CASE WHEN f.sold_on <= $on THEN f.sold_on END, CASE WHEN f.sold_on <= $on THEN f.result END, CASE WHEN f.sold_on <= $on THEN f.sale END,
               CASE WHEN f.filled_on IS NULL THEN f.reason END, CASE WHEN f.filled_on IS NULL THEN f.filled_at END, CASE WHEN f.filled_on IS NOT NULL AND f.sold_on <= $on THEN f.reason END
        FROM family_trade t
        LEFT JOIN trade_fill f ON f.source = 'family_trade' AND f.index_code = 'GSPC' AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE $index = 'GSPC' AND t.plan IS NOT NULL AND t.session_date <= $on
        UNION ALL
        SELECT t.rule, t.index_code, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, t.target, NULL, t.cap, t.plan,
               CASE WHEN f.filled_on <= $on THEN f.filled_on END, CASE WHEN f.filled_on <= $on THEN f.fill END,
               CASE WHEN f.reason IS NOT NULL AND f.filled_on IS NULL THEN 1 ELSE 0 END,
               CASE WHEN f.sold_on <= $on THEN f.sold_on END, CASE WHEN f.sold_on <= $on THEN f.result END, CASE WHEN f.sold_on <= $on THEN f.sale END,
               CASE WHEN f.filled_on IS NULL THEN f.reason END, CASE WHEN f.filled_on IS NULL THEN f.filled_at END, CASE WHEN f.filled_on IS NOT NULL AND f.sold_on <= $on THEN f.reason END
        FROM rule_pick t
        LEFT JOIN trade_fill f ON f.source = 'rule_pick' AND f.index_code = t.index_code AND f.owner = t.rule AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.index_code = $index AND t.plan IS NOT NULL AND t.session_date <= $on
        UNION ALL
        SELECT t.candidate, t.index_code, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, t.target, t.trail, t.cap, t.plan,
               CASE WHEN f.filled_on <= $on THEN f.filled_on END, CASE WHEN f.filled_on <= $on THEN f.fill END,
               CASE WHEN f.reason IS NOT NULL AND f.filled_on IS NULL THEN 1 ELSE 0 END,
               CASE WHEN f.sold_on <= $on THEN f.sold_on END, CASE WHEN f.sold_on <= $on THEN f.result END, CASE WHEN f.sold_on <= $on THEN f.sale END,
               CASE WHEN f.filled_on IS NULL THEN f.reason END, CASE WHEN f.filled_on IS NULL THEN f.filled_at END, CASE WHEN f.filled_on IS NOT NULL AND f.sold_on <= $on THEN f.reason END
        FROM index_rule_trade t
        LEFT JOIN trade_fill f ON f.source = 'index_rule_trade' AND f.index_code = t.index_code AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.index_code = $index AND t.plan IS NOT NULL AND t.session_date <= $on
        UNION ALL
        SELECT t.rule, t.index_code, 'dip', t.ticker, t.session_date, t.place, t.entry, t.stop, NULL, NULL, t.time_limit, t.plan,
               CASE WHEN t.bought_on <= $on THEN t.bought_on END, CASE WHEN t.bought_on <= $on THEN t.fill END,
               CASE WHEN t.ended_on <= $on AND t.fill IS NULL THEN 1 ELSE 0 END,
               CASE WHEN t.ended_on <= $on AND t.fill IS NOT NULL THEN t.ended_on END, CASE WHEN t.ended_on <= $on THEN t.result END, CASE WHEN t.ended_on <= $on THEN t.sale END,
               CASE WHEN t.ended_on <= $on AND t.fill IS NULL THEN t.end_reason END, CASE WHEN t.ended_on <= $on AND t.fill IS NULL THEN t.ended_on END, NULL
        FROM dip_trade t
        WHERE t.index_code = $index AND t.plan IS NOT NULL AND t.session_date <= $on
        ORDER BY 5, 3, 6, 4;
    ";

    // Every registered rule's trade an index's plan keeps through a night, a rule's stock its family listed once a night
    // read once.
    public Task<IReadOnlyList<PlannedTradeRow>> PlannedTradesAsync(string index, DateOnly on) => PlannedAsync(index, on, null);

    // From the operator's order of 2026-11-25, item 3, the same trades of the stocks given alone, which a page's cards read
    // without reading every trade the index holds.
    public Task<IReadOnlyList<PlannedTradeRow>> PlannedTradesOfAsync(string index, DateOnly on, IReadOnlyCollection<string> tickers) =>
        tickers.Count == 0 ? Task.FromResult<IReadOnlyList<PlannedTradeRow>>([]) : PlannedAsync(index, on, tickers);

    async Task<IReadOnlyList<PlannedTradeRow>> PlannedAsync(string index, DateOnly on, IReadOnlyCollection<string>? tickers)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = tickers is null ? PlannedUpTo : PlannedUpTo.Replace("t.session_date <= $on", "t.session_date <= $on AND t.ticker IN (SELECT value FROM json_each($tickers))", StringComparison.Ordinal);
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        if (tickers is not null)
        {
            command.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(tickers));
        }

        var rows = new List<PlannedTradeRow>();
        var seen = new HashSet<(string, string, string, DateOnly)>();

        await using var reader = await command.ExecuteReaderAsync();

        decimal? Price(int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

        DateOnly? DayOf(int at) => reader.IsDBNull(at) ? null : DateOnly.ParseExact(reader.GetString(at), "yyyy-MM-dd", CultureInfo.InvariantCulture);

        while (await reader.ReadAsync())
        {
            var listed = DateOnly.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (PlanOrder.FromJson(reader.GetString(11)) is not { } order || !seen.Add((reader.GetString(0), reader.GetString(2), reader.GetString(3), listed)))
            {
                continue;
            }

            rows.Add(PlannedTrades.AsOf(new PlannedTradeRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                listed,
                reader.GetInt32(5),
                Money.FromStorage(reader.GetString(6)),
                Price(7),
                Price(8),
                Price(9),
                reader.GetInt32(10),
                order,
                DayOf(12),
                Price(13),
                reader.GetInt32(14) == 1,
                DayOf(15),
                reader.IsDBNull(16) ? null : reader.GetDouble(16),
                Price(17))
            {
                // From the operator's correction of 2026-11-24 why an order holds no fill, and the day that was written.
                Why = reader.IsDBNull(18) ? null : reader.GetString(18),
                WhyOn = reader.IsDBNull(19) ? null : WrittenFor(reader.GetString(19)),
                ClosedAs = reader.IsDBNull(20) ? null : reader.GetString(20),
            }, on));
        }

        var held = await HeldOnAsync(on);

        return await FiredAsync(connection, held is null ? rows : [.. rows.Select(held.Over)], on);
    }

    // The session an order's reason was written for: a fill's write, an instant in UTC, read as the session its night was for, and
    // a dip's ending, a session already.
    // see: An order that runs out is listed to remove on its own last day, read from the session its night was for
    public static DateOnly WrittenFor(string stored) =>
        stored.Length == 10
            ? DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : Core.Time.SessionZones.SessionWrittenFor(DateTimeOffset.Parse(stored, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));

    const string FiredCloses = "SELECT ticker, session_date, open, close, raw_close FROM bar WHERE session_date >= $from AND session_date <= $on AND ticker IN (SELECT value FROM json_each($tickers)) ORDER BY ticker, session_date;";

    // Each filled trade with the parts it has sold of itself, the session whose close fired its exit and what fired, read off
    // its stock's sessions as they traded on its night's shares. No close fired one closed because its version was replaced.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    static async Task<IReadOnlyList<PlannedTradeRow>> FiredAsync(Microsoft.Data.Sqlite.SqliteConnection connection, List<PlannedTradeRow> rows, DateOnly on)
    {
        PlannedTradeRow[] filled = [.. rows.Where(row => row.FilledOn is not null)];

        if (filled.Length == 0)
        {
            return rows;
        }

        var stored = await ClosesStoredAsync(connection, filled.Min(row => row.Listed), on, filled.Select(row => row.Ticker));

        PlannedTradeRow Read(PlannedTradeRow row)
        {
            if (row.FilledOn is null || !stored.TryGetValue(row.Ticker, out var list))
            {
                return row;
            }

            var traded = OnNightShares(list, row.Listed);
            var parted = row with { Parts = PlanParts.Of(row, traded, on) };

            return row.ClosedAs is null && PlannedTrades.Fired(parted, [.. traded.Select(one => (one.Session, Core.Prices.Statistic.ToPrice(one.Close)))], on) is { } fired
                ? parted with { FiredOn = fired.On, FiredAs = fired.As }
                : parted;
        }

        return [.. rows.Select(Read)];
    }

    // The stocks' stored opens and closes over a span, each with the price its close traded at, none read as nought.
    static async Task<IReadOnlyDictionary<string, List<(DateOnly Session, double Open, double Close, double RawClose)>>> ClosesStoredAsync(Microsoft.Data.Sqlite.SqliteConnection connection, DateOnly from, DateOnly on, IEnumerable<string> tickers)
    {
        var stored = new Dictionary<string, List<(DateOnly Session, double Open, double Close, double RawClose)>>(StringComparer.Ordinal);

        await using var command = connection.CreateCommand();

        command.CommandText = FiredCloses;
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(tickers.Distinct(StringComparer.Ordinal)));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);

            if (!stored.TryGetValue(ticker, out var list))
            {
                stored[ticker] = list = [];
            }

            double Read(int at) => reader.IsDBNull(at) ? 0 : Core.Prices.Statistic.FromPrice(Money.FromStorage(reader.GetString(at)));

            list.Add((Day(reader.GetString(1)), Read(2), Read(3), Read(4)));
        }

        return stored;
    }

    // A stock's sessions from a night on as they traded, on that night's shares.
    static IReadOnlyList<TradedSession> OnNightShares(IReadOnlyList<(DateOnly Session, double Open, double Close, double RawClose)> stored, DateOnly night)
    {
        (DateOnly Session, double Open, double Close, double RawClose)[] from = [.. stored.Where(one => one.Session >= night)];
        var multipliers = Core.Prices.AsTraded.Multipliers([.. from.Select(one => (one.Close, one.RawClose))], on: 0);

        return [.. from.Select((one, at) => new TradedSession(one.Session, one.Open * multipliers[at], one.Close * multipliers[at]))];
    }
}
