using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Paper;

// A night's picks proof kept: once the read surface has worked the proof after the night, its result read from the file it
// kept under the data root and stored as one row a night; a night whose proof left no result for the newest night stored as
// not run. Where the proof did not pass, one phone message names it where a topic is saved.
// see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
public sealed class PicksProofKeeper(IClock clock, string databaseFile, string dataRoot, IPhoneMessageFeed phone) : IComponent
{
    public const string Stage = "picks-proof";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Listing, Touch.Read),
            new StoreTouch(Store.PicksProof, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.PhoneMessages]);

    public async Task<PicksProofResult?> KeepAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var newest = await NewestNightAsync(cancellation);

        if (newest is not { } night)
        {
            output.WriteLine($"{Stage}: the store holds no night, so no proof is kept");

            return null;
        }

        var file = Path.Combine(dataRoot, PicksProofResult.KeptFile);
        var kept = File.Exists(file) ? PicksProofResult.Read(await File.ReadAllTextAsync(file, cancellation)) : null;
        var result = kept is { } read && read.Night == night
            ? read
            : new PicksProofResult(night, started, PicksProofResult.NotRun, 0, []);

        await using (var connection = await OpenAsync(cancellation))
        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = @"
                INSERT OR IGNORE INTO picks_proof (session_date, worked_at, outcome, mismatches, stocks, lines, kept_at)
                VALUES ($night, $worked, $outcome, $mismatches, $stocks, $lines, $kept);";
            insert.Parameters.AddWithValue("$night", result.Night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$worked", Instant(result.WorkedAt));
            insert.Parameters.AddWithValue("$outcome", result.Outcome);
            insert.Parameters.AddWithValue("$mismatches", result.Mismatches);
            insert.Parameters.AddWithValue("$stocks", result.Stocks);
            insert.Parameters.AddWithValue("$lines", PicksProofResult.LinesJson(result.Lines));
            insert.Parameters.AddWithValue("$kept", Instant(clock.UtcNow));
            await insert.ExecuteNonQueryAsync(cancellation);
        }

        var sent = "no message: it passed";

        if (result.Warns)
        {
            try
            {
                sent = await phone.SendAsync(PicksProofResult.PhoneTitle + ", " + result.Night.ToString("d MMM", CultureInfo.InvariantCulture), result.Message(), cancellation)
                    ? "the message sent"
                    : "no message sent: no ntfy topic is saved";
            }
            catch (ProviderRefusal refusal)
            {
                sent = "the message not sent: " + refusal.Message;
            }
        }

        var detail = FormattableString.Invariant($"the proof of {result.Night:yyyy-MM-dd} {result.Outcome}, {result.Mismatches} mismatch(es) over {result.Stocks} stock(s); {sent}");

        await using (var connection = await OpenAsync(cancellation))
        await using (var log = connection.CreateCommand())
        {
            log.CommandText = @"
                INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
                VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', 1, 0, $requests, '0', $detail);";
            log.Parameters.AddWithValue("$run_id", FormattableString.Invariant($"{Stage}-{result.Night:yyyyMMdd}-{started:yyyyMMddTHHmmssZ}"));
            log.Parameters.AddWithValue("$stage", Stage);
            log.Parameters.AddWithValue("$started_at", Instant(started));
            log.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
            log.Parameters.AddWithValue("$requests", result.Warns && phone.CanSend ? 1 : 0);
            log.Parameters.AddWithValue("$detail", detail);
            await log.ExecuteNonQueryAsync(cancellation);
        }

        output.WriteLine($"{Stage}: {detail}");

        return result;
    }

    async Task<DateOnly?> NewestNightAsync(CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT MAX(session_date) FROM listing;";

        return await select.ExecuteScalarAsync(cancellation) is string day
            ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
    }

    async Task<SqliteConnection> OpenAsync(CancellationToken cancellation)
    {
        var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        return connection;
    }

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
