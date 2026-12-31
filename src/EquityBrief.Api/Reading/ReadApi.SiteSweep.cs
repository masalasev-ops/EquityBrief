using System.Globalization;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// What the sweeps' rows of the Run page's list, the bar's light and a page's line on its own figures read: the newest site
// sweeps of the main pages and of every page, newest first by when each ran.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
public sealed partial class ReadApi
{
    // The pages the sweep after each night draws, the rules running on each index as a rule's own page links them.
    public async Task<IReadOnlyList<(string Address, string Index)>> MainPagesAsync(DateOnly night, EquityBrief.Core.Cards.AccountSettings settings)
    {
        var running = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var index in EquityBrief.Web.App.Universes.Offered)
        {
            var worked = await PaperWorkedAsync(index.Code, index.Name, index == EquityBrief.Web.App.Universes.Large, night, settings, yours: true);

            running[index.Code] = [.. EquityBrief.Web.Marks.MarkRenderer.RunningRules(worked.Views).Select(account => account.Family)];
        }

        return SiteSweep.MainPages(running);
    }

    // The newest row of the runs whose writing changes what the pages draw: the night's order changes, its last writer after the
    // picker, its proof and its sweep after them, the morning's news read, which companies are being bought out and a fill check. The main screens are drawn again once
    // it moves; the night's close moves nothing, since the picker and the order changes have still to write.
    // see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs
    const string NewestWork = @"
        SELECT run_id || ' ' || stage FROM run_log
        WHERE stage IN ('order-changes', 'picks-proof', 'site-sweep', 'order-news', 'member-deals', 'fill-check')
        ORDER BY rowid DESC
        LIMIT 1;";

    public async Task<string?> NewestWorkAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestWork;

        return await command.ExecuteScalarAsync() as string;
    }

    // When the last of those runs that has finished ended, read off their newest rows, the sweep's own left out: a page the
    // sweep answers from a drawing made before it is one drawn before what it draws last changed.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    const string LastJobEnded = @"
        SELECT ended_at FROM run_log
        WHERE stage IN ('order-changes', 'picks-proof', 'order-news', 'member-deals', 'fill-check') AND ended_at IS NOT NULL
        ORDER BY rowid DESC
        LIMIT 20;";

    public async Task<DateTimeOffset?> LastJobEndedAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = LastJobEnded;

        await using var reader = await command.ExecuteReaderAsync();
        DateTimeOffset? newest = null;

        while (await reader.ReadAsync())
        {
            var ended = DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

            newest = newest is { } before && before >= ended ? before : ended;
        }

        return newest;
    }

    const string SiteSweepRows = @"
        SELECT session_date, worked_at, outcome, screens, assertions, findings FROM site_sweep
        WHERE reach = $reach
        ORDER BY worked_at DESC
        LIMIT $take;";

    // The newest sweeps of each reach, every one kept, so two over one night each stand and neither hides the other.
    public async Task<IReadOnlyList<SiteSweepResult>> SiteSweepsAsync(int take = SiteSweepResult.RunNights)
    {
        var rows = new List<SiteSweepResult>();

        await using var connection = Open();

        foreach (var reach in SiteSweepResult.Reaches)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = SiteSweepRows;
            command.Parameters.AddWithValue("$reach", reach);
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
                    SiteSweepResult.FindingsOf(reader.GetString(5)))
                { Reach = reach });
            }
        }

        return [.. rows.OrderByDescending(row => row.WorkedAt)];
    }

    // The build a kept sweep drew, as the step that kept it named it on its run log row, the first written once it had run, or
    // none where that row names none.
    const string SweepDetail = @"
        SELECT detail FROM run_log
        WHERE stage = 'site-sweep' AND started_at >= $worked
        ORDER BY started_at
        LIMIT 1;";

    public async Task<string?> SweepBuildAsync(SiteSweepResult sweep)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SweepDetail;
        command.Parameters.AddWithValue("$worked", sweep.WorkedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync() is string detail && detail.IndexOf(SiteSweepResult.BuiltFrom, StringComparison.Ordinal) is var at and >= 0
            ? detail[at..]
            : null;
    }
}
