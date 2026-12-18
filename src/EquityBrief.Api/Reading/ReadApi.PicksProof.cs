using System.Globalization;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// What the proof's row of the Run page's list, the bar's light and a page's line on its own figures read: each night's newest
// picks proof, newest night first.
// see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
public sealed partial class ReadApi
{
    const string PicksProofRows = @"
        SELECT session_date, worked_at, outcome, mismatches, lines FROM picks_proof AS proof
        WHERE worked_at = (SELECT MAX(worked_at) FROM picks_proof AS newer WHERE newer.session_date = proof.session_date)
        ORDER BY session_date DESC
        LIMIT $take;";

    public async Task<IReadOnlyList<PicksProofResult>> PicksProofsAsync(int take = PicksProofResult.RunNights)
    {
        var rows = new List<PicksProofResult>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PicksProofRows;
        command.Parameters.AddWithValue("$take", take);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new PicksProofResult(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                reader.GetString(2),
                reader.GetInt32(3),
                PicksProofResult.LinesOf(reader.GetString(4))));
        }

        return rows;
    }
}
