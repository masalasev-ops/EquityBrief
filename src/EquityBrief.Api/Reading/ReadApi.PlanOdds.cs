using System.Globalization;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// How each card's plan tends to end as the plan odds step wrote it, keyed by its index, night, family and stock.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public sealed record PlanOddsHeld(IReadOnlyDictionary<(string Index, DateOnly Night, string Family, string Ticker), PlanOddsView> Held)
{
    public static PlanOddsHeld None { get; } = new(new Dictionary<(string, DateOnly, string, string), PlanOddsView>());

    public PlanOddsView? For(string index, DateOnly night, string family, string ticker) =>
        Held.GetValueOrDefault((index, night, family, ticker));
}

public sealed partial class ReadApi
{
    const string PlanOddsRead = @"
        SELECT index_code, session_date, family, ticker, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean
        FROM plan_odds;";

    // Every card's odds the step wrote.
    public async Task<PlanOddsHeld> PlanOddsAsync()
    {
        var odds = new Dictionary<(string, DateOnly, string, string), PlanOddsView>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PlanOddsRead;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            odds[(reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture), reader.GetString(2), reader.GetString(3))] = new PlanOddsView(
                reader.GetDouble(4),
                reader.GetDouble(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.GetInt32(7),
                reader.GetInt32(8),
                reader.GetInt32(9),
                reader.GetInt32(10),
                reader.GetInt32(11),
                reader.IsDBNull(12) ? null : reader.GetDouble(12));
        }

        return new PlanOddsHeld(odds);
    }
}
