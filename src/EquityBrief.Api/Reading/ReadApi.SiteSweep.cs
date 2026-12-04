using System.Globalization;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// What Home's and the Run page's banner and the Run page's list of sweeps read: each night's newest site sweep, newest night
// first.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public sealed partial class ReadApi
{
    // The newest row of the runs whose writing changes what the pages draw: the night's order changes, its last writer after the
    // picker, its proof and its sweep after them, and a fill check. The main screens are drawn again once it moves; the night's
    // close moves nothing, since the picker and the order changes have still to write.
    // see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs
    const string NewestWork = @"
        SELECT run_id || ' ' || stage FROM run_log
        WHERE stage IN ('order-changes', 'picks-proof', 'site-sweep', 'fill-check')
        ORDER BY rowid DESC
        LIMIT 1;";

    public async Task<string?> NewestWorkAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestWork;

        return await command.ExecuteScalarAsync() as string;
    }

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
