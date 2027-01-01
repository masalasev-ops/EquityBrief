using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Core.Winners;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Winners;

// Each month's ten and the one reason for each, worked once and kept: the past months on the operator's word, and from then on each
// month that has ended and is not kept yet, started as the verdict sums end. It reads stored rows alone, asks nobody anything, and
// keeps what it worked in one transaction with its own row on the run log.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public sealed class WinnersKeeper(IClock clock, string databaseFile, string dataRoot) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.MonthWinner, Touch.Read | Touch.Insert),
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.VerdictAccount, Touch.Read),
            new StoreTouch(Store.VerdictTrade, Touch.Read),
            new StoreTouch(Store.OrderNews, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: []);

    public const string Verb = "month-winners";

    public static string RunIdFor(DateTimeOffset at) => Verb + "-" + at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    const string MonthsKept = "SELECT DISTINCT month FROM month_winner WHERE index_code = $index;";

    const string InsertWinner = @"
        INSERT INTO month_winner (
            run_id, index_code, month, place, ticker, from_session, from_close, to_session, to_close, rose, reason,
            family, picked_on, price, up_to, floor, nearest, nearest_on, opened_under, stopped_on, held_why, cash_left,
            bought_on, paid, part_on, part_at, sold_on, sold_at, made, trades, picker_bought_on, started, read_from, worked_at)
        VALUES (
            $run_id, $index_code, $month, $place, $ticker, $from_session, $from_close, $to_session, $to_close, $rose, $reason,
            $family, $picked_on, $price, $up_to, $floor, $nearest, $nearest_on, $opened_under, $stopped_on, $held_why, $cash_left,
            $bought_on, $paid, $part_on, $part_at, $sold_on, $sold_at, $made, $trades, $picker_bought_on, $started, $read_from, $worked_at);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows_written, 0, 0, '0', $detail);";

    // Which months are worked: with `past` the ones to December 2026 that are not kept yet, or every one again; and always the ones
    // from January 2027 not kept yet. Once an index's past months are kept, one of them the sums could not reach before is tried
    // again with the new ones. With `print` the months are written to the output and nothing is stored.
    public async Task<int> RunAsync(IReadOnlyList<string> indexes, bool past, bool again, bool print, TextWriter output, CancellationToken cancellation = default)
    {
        var at = clock.UtcNow;
        var ended = WinnerMonths.EndedBy(clock.SessionDateAt(at));
        var worked = new List<(MonthWinner Row, string? Started)>();
        var (months, refused) = (0, new List<string>());

        void Say(string line) => output.WriteLine(line);

        foreach (var index in indexes)
        {
            await HandRuns.GiveWayAsync(dataRoot, Verb, output, cancellation: cancellation);

            var kept = await KeptAsync(index, cancellation);

            try
            {
                DateOnly[] before = [.. ended.Where(month => month < WinnerMonths.PaperFrom && (again || !kept.Contains(month)))];

                if (before.Length > 0 && !past && !kept.Any(month => month < WinnerMonths.PaperFrom))
                {
                    Say(FormattableString.Invariant($"{Verb}: no month to {before[^1]:MMMM yyyy} is kept on {index}, which {Verb} --past works once"));
                }
                else if (before.Length > 0)
                {
                    var rows = await new PastWinners(databaseFile, Say).OfAsync(index, before, at, cancellation);

                    worked.AddRange(rows.Select(row => (row, (string?)null)));
                    months += rows.Select(row => row.Month).Distinct().Count();
                }

                foreach (var month in ended.Where(month => month >= WinnerMonths.PaperFrom && !kept.Contains(month)))
                {
                    await HandRuns.GiveWayAsync(dataRoot, Verb, output, cancellation: cancellation);

                    if (await new AccountWinners(databaseFile, dataRoot).OfAsync(index, month, cancellation) is not { } own)
                    {
                        Say(FormattableString.Invariant($"{Verb}: {month:MMMM yyyy} on {index} is not worked, its last session not in the store"));

                        continue;
                    }

                    worked.AddRange(own.Ten.Select(row => (row, StartedOf(own.Started))));
                    months++;
                }
            }
            catch (InvalidOperationException refusal)
            {
                refused.Add(index + ": " + refusal.Message);
                Say($"{Verb}: nothing is kept on {index}, since {refusal.Message}");
            }
        }

        if (print)
        {
            foreach (var month in worked.Select(one => one.Row).GroupBy(row => (row.Index, row.Month)))
            {
                Say(FormattableString.Invariant($"{month.Key.Index} {month.Key.Month:MMMM yyyy}"));

                foreach (var row in month)
                {
                    Say(FormattableString.Invariant($"  {row.Place,2}. {row.Ticker,-6} {row.Rose,7:P1}  {WinnerReasons.Of(row.Reason).Words}{(WinnerWords.Said(row) is { } said ? ": " + said : ".")}{(WinnerWords.Picker(row) is { } picker ? " " + picker : string.Empty)}"));
                }
            }

            return refused.Count > 0 ? 1 : 0;
        }

        if (months == 0 && refused.Count == 0)
        {
            Say($"{Verb}: no month is left to keep");

            return 0;
        }

        await KeepAsync(worked, months, refused, at, cancellation);
        Say(FormattableString.Invariant($"{Verb}: {months} month(s) kept, {worked.Count} winners"));

        return refused.Count > 0 ? 1 : 0;
    }

    async Task<IReadOnlySet<DateOnly>> KeptAsync(string index, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = MonthsKept;
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var kept = new HashSet<DateOnly>();

        while (await reader.ReadAsync(cancellation))
        {
            kept.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return kept;
    }

    static string? StartedOf(IReadOnlyList<(string Family, DateOnly From)> started) =>
        started.Count == 0 ? null : JsonSerializer.Serialize(started.Select(one => new { family = one.Family, from = Text(one.From) }));

    async Task KeepAsync(IReadOnlyList<(MonthWinner Row, string? Started)> worked, int months, IReadOnlyList<string> refused, DateTimeOffset at, CancellationToken cancellation)
    {
        var runId = RunIdFor(at);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var (row, started) in worked)
        {
            await using var insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = InsertWinner;

            void Bind(string name, object? value) => insert.Parameters.AddWithValue(name, value ?? DBNull.Value);

            Bind("$run_id", runId);
            Bind("$index_code", row.Index);
            Bind("$month", Text(row.Month));
            Bind("$place", row.Place);
            Bind("$ticker", row.Ticker);
            Bind("$from_session", Text(row.From));
            Bind("$from_close", Money.ToStorage(row.FromClose));
            Bind("$to_session", Text(row.To));
            Bind("$to_close", Money.ToStorage(row.ToClose));
            Bind("$rose", row.Rose);
            Bind("$reason", row.Reason);
            Bind("$family", row.Family);
            Bind("$picked_on", Text(row.PickedOn));
            Bind("$price", Stored(row.Price));
            Bind("$up_to", row.UpTo ? 1 : 0);
            Bind("$floor", Stored(row.Floor));
            Bind("$nearest", Stored(row.Nearest));
            Bind("$nearest_on", Text(row.NearestOn));
            Bind("$opened_under", row.OpenedUnder ? 1 : 0);
            Bind("$stopped_on", Text(row.StoppedOn));
            Bind("$held_why", row.HeldWhy);
            Bind("$cash_left", Stored(row.CashLeft));
            Bind("$bought_on", Text(row.BoughtOn));
            Bind("$paid", Stored(row.Paid));
            Bind("$part_on", Text(row.PartOn));
            Bind("$part_at", Stored(row.PartAt));
            Bind("$sold_on", Text(row.SoldOn));
            Bind("$sold_at", Stored(row.SoldAt));
            Bind("$made", Stored(row.Made));
            Bind("$trades", row.Trades);
            Bind("$picker_bought_on", Text(row.PickerBoughtOn));
            Bind("$started", started);
            Bind("$read_from", WinnerMonths.ReadFrom(row.Month));
            Bind("$worked_at", Stamp(at));

            await insert.ExecuteNonQueryAsync(cancellation);
        }

        await using (var log = connection.CreateCommand())
        {
            log.Transaction = transaction;
            log.CommandText = AppendRun;
            log.Parameters.AddWithValue("$run_id", runId);
            log.Parameters.AddWithValue("$stage", Verb);
            log.Parameters.AddWithValue("$started_at", Stamp(at));
            log.Parameters.AddWithValue("$ended_at", Stamp(clock.UtcNow));
            log.Parameters.AddWithValue("$outcome", refused.Count == 0 ? "ok" : worked.Count > 0 ? "partial" : "failed");
            log.Parameters.AddWithValue("$rows_written", worked.Count);
            log.Parameters.AddWithValue("$detail", string.Join("; ", refused.Prepend(FormattableString.Invariant($"{months} month(s) worked"))));

            await log.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }

    static string? Stored(decimal? price) => price is { } value ? Money.ToStorage(Math.Round(value, 4, MidpointRounding.AwayFromZero)) : null;

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string? Text(DateOnly? day) => day is { } value ? Text(value) : null;

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
