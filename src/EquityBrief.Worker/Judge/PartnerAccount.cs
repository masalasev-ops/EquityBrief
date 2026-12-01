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
        var members = new List<(string Ticker, double?[] Readings)>();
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

        await FillTheShortYearAsync(connection, members, night, cancellation);

        return (fitRun, [.. PartnerPicks.Top(model, members.Select(member => (member.Ticker, (IReadOnlyList<double?>)member.Readings))).Select(pick => (pick, held[pick.Ticker].Close, held[pick.Ticker].Typical))]);
    }

    static readonly int TwelvePlace = LedgerReadings.IndexOf("return_twelve_less_one");

    static readonly int StrengthTwelvePlace = LedgerReadings.IndexOf("strength_twelve_less_one");

    // The sessions a return over the year less the last month reads: the year's 252 back from the night and the night itself.
    static readonly int TwelveSessions = Core.Sweep.SweepAxes.TwelveMonthSessions + 1;

    const string YearBars = @"
        SELECT ticker, session_date, high, low, close FROM bar
        WHERE session_date <= $night AND ticker IN (SELECT value FROM json_each($tickers))
        ORDER BY ticker, session_date;";

    // A night's copied readings leave out a member's return over the year less the last month, and its place among the index's
    // members by it, wherever the store's year holds too few sessions for it, and a fit weighing either then scores no member.
    // Each member lacking the return has it worked over the store's year with the sessions before it from the pulled history at
    // the store's scale, as the night's readings of a short year read them, and as the ledger works it; each member lacking its
    // place has it worked among every member holding the return, as the ledger places it. A member the pull holds too little
    // of keeps none and is not scored.
    // see: The trained partner works the year's return less the last month over the pulled history where the store's year is short, so its top 5 are stored every night
    public static async Task FillTheShortYearAsync(SqliteConnection connection, IReadOnlyList<(string Ticker, double?[] Readings)> members, DateOnly night, CancellationToken cancellation = default)
    {
        var lacking = members.Where(member => member.Readings[TwelvePlace] is null).Select(member => member.Ticker).ToHashSet(StringComparer.Ordinal);

        if (lacking.Count > 0)
        {
            var bars = new Dictionary<string, List<Core.Sweep.SweepBar>>(StringComparer.Ordinal);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = YearBars;
                command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(lacking.Order(StringComparer.Ordinal)));

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    if (!bars.TryGetValue(reader.GetString(0), out var held))
                    {
                        held = [];
                        bars[reader.GetString(0)] = held;
                    }

                    held.Add(new Core.Sweep.SweepBar(DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture), Money.FromStorage(reader.GetString(2)), Money.FromStorage(reader.GetString(3)), Money.FromStorage(reader.GetString(4)), 0));
                }
            }

            foreach (var (ticker, readings) in members.Where(member => lacking.Contains(member.Ticker)))
            {
                if (!bars.TryGetValue(ticker, out var held) || held.Count == 0)
                {
                    continue;
                }

                if (held.Count < TwelveSessions)
                {
                    held.InsertRange(0, await Indices.IndexFamilies.BeforeTheYearAsync(connection, null, ticker, held[0], TwelveSessions - held.Count, cancellation));
                }

                readings[TwelvePlace] = Core.Sweep.SweepReadings.ReturnOver(held, held.Count - 1, Core.Sweep.SweepAxes.TwelveMonthSessions, Core.Sweep.SweepAxes.LatestMonthSessions);
            }
        }

        if (members.All(member => member.Readings[StrengthTwelvePlace] is not null))
        {
            return;
        }

        var places = Core.Sweep.SweepReadings.Places([.. members.Select((member, at) => (Member: at, Return: member.Readings[TwelvePlace])).Where(pair => pair.Return is not null).Select(pair => (pair.Member, pair.Return!.Value))]);

        for (var at = 0; at < members.Count; at++)
        {
            if (members[at].Readings[StrengthTwelvePlace] is null && places.TryGetValue(at, out var place))
            {
                members[at].Readings[StrengthTwelvePlace] = place;
            }
        }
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
