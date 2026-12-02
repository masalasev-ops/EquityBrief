using System.Globalization;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// What Home's and the Run page's banner and the Run page's list of sweeps read: each night's newest site sweep, newest night
// first.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public sealed partial class ReadApi
{
    const string SiteSweepRows = @"
        SELECT session_date, worked_at, outcome, screens, assertions, findings FROM site_sweep AS sweep
        WHERE worked_at = (SELECT MAX(worked_at) FROM site_sweep AS newer WHERE newer.session_date = sweep.session_date)
        ORDER BY session_date DESC
        LIMIT $take;";

    public async Task<IReadOnlyList<SiteSweepResult>> SiteSweepsAsync(int take = SiteSweepResult.RunNights)
    {
        var rows = new List<SiteSweepResult>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SiteSweepRows;
        command.Parameters.AddWithValue("$take", take);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new SiteSweepResult(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                SiteSweepResult.FindingsOf(reader.GetString(5))));
        }

        return rows;
    }
}
