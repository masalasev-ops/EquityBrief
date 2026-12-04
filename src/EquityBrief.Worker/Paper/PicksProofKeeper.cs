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
            .. OrderChangesRun.Access.Stores.Where(touch => touch.Store is not (Store.RunLog or Store.Listing or Store.PicksProof)).Select(touch => touch with { Touch = Touch.Read }),
            new StoreTouch(Store.PicksProof, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.PhoneMessages]);

    // A proof started at a time named is kept only where the surface worked it since then, so one stopped before it kept a
    // result never keeps an earlier one of the same night.
    public async Task<PicksProofResult?> KeepAsync(TextWriter output, DateTimeOffset? provedFrom = null, CancellationToken cancellation = default)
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
        var result = kept is { } read && read.Night == night && (provedFrom is not { } from || read.WorkedAt >= from)
            ? read
            : new PicksProofResult(night, started, PicksProofResult.NotRun, 0, []);

        // The account part: the night's order changes and Reached today held to each account's own walk.
        // see: The picks proof holds the order changes and Reached today to each account's walk, account by account with every share count
        if (result.Outcome != PicksProofResult.NotRun)
        {
            var accounts = await AccountLinesAsync(night, cancellation);

            if (accounts.Count > 0)
            {
                result = result with
                {
                    Outcome = PicksProofResult.Failed,
                    Mismatches = result.Mismatches + accounts.Count,
                    Lines = [.. result.Lines, .. accounts.Select(line => new PicksProofLine(line.Index, line.Ticker, line.Ticker + ": " + line.Words))],
                };
            }
        }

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

    // The night's stored order changes, their newest run, and the day's buy rows of the session checks, held to every
    // account's walk.
    async Task<IReadOnlyList<(string Index, string Ticker, string Words)>> AccountLinesAsync(DateOnly night, CancellationToken cancellation)
    {
        var day = night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var stored = new List<OrderChange>();
        var reached = new List<AccountProof.ReachedBuy>();
        var checks = new List<(string Index, string Who, string Ticker, string State, decimal Price, TimeOnly Slot, DateOnly Listed)>();

        await using (var connection = await OpenAsync(cancellation))
        {
            await using (var select = connection.CreateCommand())
            {
                select.CommandText = @"
                    SELECT list, index_code, who, ticker, words, row FROM order_change
                    WHERE place >= 0 AND run_id = (SELECT run_id FROM order_change WHERE session_date = $night ORDER BY written_at DESC, run_id DESC LIMIT 1);";
                select.Parameters.AddWithValue("$night", day);

                await using var rows = await select.ExecuteReaderAsync(cancellation);

                while (await rows.ReadAsync(cancellation))
                {
                    stored.Add(new OrderChange(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3), rows.GetString(4)) { Row = rows.IsDBNull(5) ? null : OrderRow.FromJson(rows.GetString(5)) });
                }
            }

            await using (var select = connection.CreateCommand())
            {
                select.CommandText = @"
                    SELECT index_code, who, ticker, state, price, slot, listed FROM reach_check
                    WHERE session_date = $night AND kind = $kind AND run_id = (SELECT MAX(run_id) FROM reach_check WHERE session_date = $night);";
                select.Parameters.AddWithValue("$night", day);
                select.Parameters.AddWithValue("$kind", Core.Quotes.ReachChecks.Buy);

                await using var rows = await select.ExecuteReaderAsync(cancellation);

                while (await rows.ReadAsync(cancellation))
                {
                    checks.Add((rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3), Money.FromStorage(rows.GetString(4)), Core.Quotes.ReachChecks.SlotOf(rows.GetString(5)), DateOnly.ParseExact(rows.GetString(6), "yyyy-MM-dd", CultureInfo.InvariantCulture)));
                }
            }
        }

        if (stored.Count == 0)
        {
            return [];
        }

        var (indices, _) = await new OrderChangesRun(clock, databaseFile, dataRoot, new NoPhones()).IndicesAsync(night, cancellation);

        // Reached today's Recorded column as its page reads it, from the one read of each order's state the night has written.
        // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
        var books = indices.ToDictionary(index => index.Index, index => new OrderStatusBook(night, true, OrderStatuses.Of(index, night, true)), StringComparer.Ordinal);

        foreach (var (index, who, ticker, state, price, slot, listed) in checks)
        {
            reached.Add(new AccountProof.ReachedBuy(index, who, ticker, AccountProof.RecordedOf(state, price, slot, books.TryGetValue(index, out var book) ? book.Of(who, ticker, listed) : null)));
        }

        return AccountProof.Check(night, indices, stored, reached);
    }

    sealed class NoPhones : IPhoneMessageFeed
    {
        public bool CanSend => false;

        public Task<bool> SendAsync(string title, string message, CancellationToken cancellation = default) => Task.FromResult(false);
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
