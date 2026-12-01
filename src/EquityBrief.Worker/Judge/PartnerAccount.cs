using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Research;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The trained partner's account, in the picker's own process after the picker: on each index the partner has fitted, every
// member holding the night's readings scored by code with the newest stored fit and its top 5 stored as that night's picks,
// before the next open or not at all. It asks no model and no network, reads no rule's trade and writes none, and a night is
// stored once and never filled in after it.
// see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
public sealed class PartnerAccount(IClock clock, string databaseFile, string dataRoot, TextWriter output, Func<TimeSpan, CancellationToken, Task>? pause = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.PartnerRun, Touch.Read),
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.PartnerPick, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Stage = "partner-account";

    static readonly TimeSpan Poll = TimeSpan.FromSeconds(30);

    const string Fit = "SELECT run_id, model FROM partner_run WHERE index_code = $index AND model IS NOT NULL AND run_id NOT LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1;";

    const string Members = @"
        SELECT r.ticker, r.readings, b.close, i.value FROM session_reading r
        JOIN bar b ON b.ticker = r.ticker AND b.session_date = r.session_date
        LEFT JOIN indicator i ON i.ticker = r.ticker AND i.session_date = r.session_date AND i.name = $atr
        WHERE r.index_code = $index AND r.session_date = $night
        ORDER BY r.ticker;";

    const string Stored = "SELECT COUNT(*) FROM partner_pick WHERE session_date = $night AND index_code = $index;";

    const string InsertPick = @"
        INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at)
        VALUES ($night, $index, $rank, $ticker, $score, $close, $typical, $fit, $run, $at);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows, 0, 0, '0', $detail);";

    // One index's picks for a night, worked from the store: the newest fit's run and its top 5, none where the partner has not
    // fitted the index or no member holds the night's readings.
    public async Task<(string FitRun, IReadOnlyList<(PartnerPick Pick, string Close, double? Typical)> Picks)?> PicksAsync(string index, DateOnly night, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        string fitRun;
        TreeModel model;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = Fit;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            if (!await reader.ReadAsync(cancellation))
            {
                return null;
            }

            (fitRun, model) = (reader.GetString(0), TreeModel.Parse(reader.GetString(1)));
        }

        var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);
        var members = new List<(string Ticker, IReadOnlyList<double?> Readings)>();
        var held = new Dictionary<string, (string Close, double? Typical)>(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = Members;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$atr", IndicatorSeries.Atr14);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var ticker = reader.GetString(0);
                double?[] readings = [.. System.Text.Json.JsonSerializer.Deserialize<double?[]>(reader.GetString(1)) ?? []];

                // A stock-session the check marked unreliable is skipped.
                // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                if (readings.Length != LedgerReadings.Count || marked.Skips(ticker, night))
                {
                    continue;
                }

                members.Add((ticker, readings));
                held[ticker] = (reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetDouble(3));
            }
        }

        if (members.Count == 0)
        {
            return null;
        }

        return (fitRun, [.. PartnerPicks.Top(model, members).Select(pick => (pick, held[pick.Ticker].Close, held[pick.Ticker].Typical))]);
    }

    // The night's picks on each index stored under the drain's lock, an index already holding the night's picks left as it
    // stands; none stored where the next open comes first. The count stored.
    public async Task<int> RunAsync(DateOnly night, DateTimeOffset nextOpen, string runId, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var worked = new List<(string Index, string FitRun, IReadOnlyList<(PartnerPick Pick, string Close, double? Typical)> Picks)>();
        var words = new List<string>();

        foreach (var index in JudgeNight.Indices)
        {
            if (await PicksAsync(index, night, cancellation) is { } found)
            {
                worked.Add((index, found.FitRun, found.Picks));
            }
            else
            {
                words.Add(FormattableString.Invariant($"{index}: no fit or no member holding the night's readings"));
            }
        }

        IDisposable? drain = null;

        try
        {
            drain = await DrainLock.AcquireAsync(dataRoot, async () =>
            {
                if (clock.UtcNow >= nextOpen)
                {
                    throw new TimeoutException();
                }

                await (pause ?? Task.Delay)(Poll, cancellation);
            }, cancellation);
        }
        catch (TimeoutException)
        {
            worked.Clear();
            words.Add("the drain's lock was held at the next open, so no pick was stored");
        }

        if (drain is not null && clock.UtcNow >= nextOpen)
        {
            worked.Clear();
            words.Add("the next open came before the picks were stored");
        }

        var written = 0;

        using (drain)
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
            var day = night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var at = Instant(clock.UtcNow);

            foreach (var (index, fitRun, picks) in worked)
            {
                await using (var count = connection.CreateCommand())
                {
                    count.Transaction = transaction;
                    count.CommandText = Stored;
                    count.Parameters.AddWithValue("$night", day);
                    count.Parameters.AddWithValue("$index", index);

                    if (Convert.ToInt64(await count.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture) > 0)
                    {
                        words.Add(FormattableString.Invariant($"{index}: the night's picks are stored already"));

                        continue;
                    }
                }

                foreach (var (pick, close, typical) in picks)
                {
                    await using var insert = connection.CreateCommand();

                    insert.Transaction = transaction;
                    insert.CommandText = InsertPick;
                    insert.Parameters.AddWithValue("$night", day);
                    insert.Parameters.AddWithValue("$index", index);
                    insert.Parameters.AddWithValue("$rank", pick.Rank);
                    insert.Parameters.AddWithValue("$ticker", pick.Ticker);
                    insert.Parameters.AddWithValue("$score", pick.Score);
                    insert.Parameters.AddWithValue("$close", close);
                    insert.Parameters.AddWithValue("$typical", (object?)typical ?? DBNull.Value);
                    insert.Parameters.AddWithValue("$fit", fitRun);
                    insert.Parameters.AddWithValue("$run", runId);
                    insert.Parameters.AddWithValue("$at", at);
                    await insert.ExecuteNonQueryAsync(cancellation);
                    written++;
                }

                words.Add(FormattableString.Invariant($"{index}: {picks.Count} pick(s) by fit {fitRun}"));
            }

            await using (var log = connection.CreateCommand())
            {
                log.Transaction = transaction;
                log.CommandText = AppendRun;
                log.Parameters.AddWithValue("$run_id", runId);
                log.Parameters.AddWithValue("$stage", Stage);
                log.Parameters.AddWithValue("$started_at", Instant(started));
                log.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
                log.Parameters.AddWithValue("$outcome", "ok");
                log.Parameters.AddWithValue("$rows", written);
                log.Parameters.AddWithValue("$detail", string.Join("; ", words));
                await log.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
        }

        output.WriteLine(FormattableString.Invariant($"{Stage}: {written} pick(s) stored for {night:yyyy-MM-dd}; {string.Join("; ", words)}"));

        return written;
    }

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
