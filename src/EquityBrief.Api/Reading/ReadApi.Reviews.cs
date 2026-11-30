using System.Globalization;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Each pick's review as a card draws it: what the reviewer stored for it and the pick's own result once it closed,
// after its cost, read from its family's trades, keyed by its index, night, family and stock.
public sealed record PickReviews(IReadOnlyDictionary<(string Index, DateOnly Night, string Family, string Ticker), PickReviewView> Held)
{
    public static PickReviews None { get; } = new(new Dictionary<(string, DateOnly, string, string), PickReviewView>());

    public PickReviewView? For(string index, DateOnly night, string family, string ticker) =>
        Held.GetValueOrDefault((index, night, family, ticker));
}

public sealed partial class ReadApi
{
    const string PickReviewRows = @"
        SELECT r.index_code, r.night, r.family, r.ticker, r.cases, r.reached, r.mean, r.matched_on, t.result - COALESCE(t.cost, 0), t.ended_on
        FROM review r
        LEFT JOIN (
            SELECT 'GSPC' AS index_code, family, ticker, session_date, result, cost, ended_on FROM family_trade
            UNION ALL SELECT index_code, family, ticker, session_date, result, cost, ended_on FROM index_family_trade
            UNION ALL SELECT index_code, 'dip', ticker, session_date, result, cost, ended_on FROM dip_trade) t
            ON t.index_code = r.index_code AND t.family = r.family AND t.ticker = r.ticker AND t.session_date = r.night
        WHERE r.kind = 'pick'
        ORDER BY r.pass;";

    // Every pick the reviewer stored a review for, with its own result once it closed.
    public async Task<PickReviews> PickReviewsAsync()
    {
        var held = new Dictionary<(string, DateOnly, string, string), PickReviewView>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PickReviewRows;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var night = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            double? real = reader.IsDBNull(8) ? null : reader.GetDouble(8);

            held[(reader.GetString(0), night, reader.GetString(2), reader.GetString(3))] = new PickReviewView(
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                [.. reader.GetString(7).Split(',', StringSplitOptions.RemoveEmptyEntries)],
                null,
                real,
                real is not null && !reader.IsDBNull(9) ? DateOnly.ParseExact(reader.GetString(9), "yyyy-MM-dd", CultureInfo.InvariantCulture) : null)
            {
                Book = EquityBrief.Core.Ledger.BookSetups.IsBook(reader.GetString(2)),
            };
        }

        return new PickReviews(held);
    }
}
