using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// What Paper trading's Order changes section and the waiting cards read: the newest order changes written for a night, list by
// list in their order, and each live rule's fill odds on an index from the newest run over the ledger's past orders.
// see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
public sealed partial class ReadApi
{
    // The night's newest run as the store holds it, and of its lines those a page reads: a night whose every line is a replaced
    // setting's was written and names none.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    const string OrderChangeRows = @"
        SELECT told.list, told.index_code, told.who, told.ticker, told.words, wrote.checked, told.place, told.row,
               (SELECT l.name FROM listed_name l WHERE l.ticker = told.ticker)
        FROM (SELECT run_id, checked FROM main.order_change WHERE session_date = $night ORDER BY written_at DESC, run_id DESC LIMIT 1) wrote
        LEFT JOIN order_change told ON told.run_id = wrote.run_id
        ORDER BY told.list, told.place;";

    const string FillOddsRows = @"
        SELECT family, band, days_left, orders, filled FROM fill_odds
        WHERE run_id = (SELECT run_id FROM fill_odds WHERE index_code = $index ORDER BY run_id DESC LIMIT 1);";

    const string TrailStopRows = @"
        SELECT family, ticker, listed_on, session_date, first_stop, stop FROM trail_stop
        WHERE index_code = $index
        ORDER BY session_date, run_id;";

    // From the operator's answers of 2026-11-28, item 4: every trailing stop the nights stored on an index, which a closed
    // trade's sale is read against.
    // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
    public async Task<IReadOnlyList<TrailStopRow>> TrailStopsAsync(string index)
    {
        var rows = new List<TrailStopRow>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TrailStopRows;
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new TrailStopRow(
                reader.GetString(0),
                reader.GetString(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                EquityBrief.Data.Money.FromStorage(reader.GetString(4)),
                EquityBrief.Data.Money.FromStorage(reader.GetString(5))));
        }

        return rows;
    }

    const string ToldRows = @"
        SELECT index_code, ticker, session_date, MIN(written_at) FROM order_change
        WHERE list = 'new' AND index_code = $index
        GROUP BY index_code, ticker, session_date;";

    // Each night's new orders on an index by stock, with the first instant a run wrote one, which Paper trading reads a buy
    // against the open it was bought at.
    // see: A buy no night's order changes listed before the open it was bought at is marked so on Paper trading
    public async Task<IReadOnlyDictionary<(string Index, string Ticker, DateOnly Night), DateTimeOffset>> ToldAsync(string index)
    {
        var told = new Dictionary<(string Index, string Ticker, DateOnly Night), DateTimeOffset>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ToldRows;
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            told[(reader.GetString(0), reader.GetString(1), DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))] =
                DateTimeOffset.Parse(reader.GetString(3), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);
        }

        return told;
    }

    // The night's order changes as written, none where no run wrote them for the night.
    public async Task<OrderSummary?> OrderChangesAsync(DateOnly night)
    {
        var changes = new List<OrderChange>();
        var written = false;
        var checkedOn = false;

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = OrderChangeRows;
        command.Parameters.AddWithValue("$night", Stamp(night));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            written = true;
            checkedOn = reader.GetInt32(5) == 1;

            if (!reader.IsDBNull(6) && reader.GetInt32(6) >= 0)
            {
                changes.Add(new OrderChange(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4))
                {
                    Row = reader.IsDBNull(7) ? null : OrderRow.FromJson(reader.GetString(7)),
                    Company = reader.IsDBNull(8) ? null : reader.GetString(8),
                });
            }
        }

        return written ? new OrderSummary(night, await AsTradedAsync(night, changes), checkedOn) : null;
    }

    // Each live rule's fill odds on an index, by its family, from the newest run; none where no run wrote them.
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<FillOddsCell>>> FillOddsAsync(string index)
    {
        var cells = new Dictionary<string, List<FillOddsCell>>(StringComparer.Ordinal);

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FillOddsRows;
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var family = reader.GetString(0);

            if (!cells.TryGetValue(family, out var list))
            {
                cells[family] = list = [];
            }

            list.Add(new FillOddsCell(reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4)));
        }

        return cells.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<FillOddsCell>)pair.Value, StringComparer.Ordinal);
    }
}
