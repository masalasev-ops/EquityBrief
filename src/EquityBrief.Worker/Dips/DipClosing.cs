using System.Globalization;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Dips;

// What a night closed of a stopped strategy: the session its open trades are sold from, each at the first open stored from it on,
// the trades sold there, the orders cancelled, the trades their own plans had ended before it, and those still held for a stock
// with no open stored since; or the failure that left them all as they stood; and nothing on a night with none left to close.
public sealed record DipClosed(DateOnly? At, int Sold, int Cancelled, int Ended, int Held, string? Fault = null)
{
    public static DipClosed Nothing { get; } = new(null, 0, 0, 0, 0);
}

// The short-term dip once the operator has stopped it, in the place of its own step of the night: every trade it still holds,
// under its live rules and its versions alike, sold at the first open after the stop, and every order it still has waiting
// cancelled that session, so a night on which the open is stored leaves none of its trades open and no night after it has
// anything to do. A trade its own plan ended before that open ends as its plan ended it. It is one transaction over the three
// indices, a failure in it is named and never stops the night, and the next night closes what a failure left.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
public sealed class DipClosing : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.DipTrade, Touch.Read | Touch.Update),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    // The dip's own step's name, which its rows on the run log are kept under and left out of the pages by.
    public const string Stage = DipFamily.Stage;

    const string NewestSession = "SELECT MAX(session_date) FROM bar;";

    const string OpenTrades = @"
        SELECT rule, index_code, ticker, session_date, entry, stop, bought_on, fill, plan FROM dip_trade
        WHERE end_reason = 'open'
        ORDER BY session_date, index_code, ticker, rule;
    ";

    const string ValueOn = "SELECT company_value FROM member_reading WHERE index_code = $index AND session_date = $session AND ticker = $ticker;";

    const string EndTrade = @"
        UPDATE dip_trade SET bought_on = $bought_on, fill = $fill, past = NULL, ended_on = $ended_on, sale = $sale,
            end_reason = $end, sessions = $sessions, result = $result, cost = $cost
        WHERE rule = $rule AND index_code = $index AND ticker = $ticker AND session_date = $session AND end_reason = 'open';
    ";

    const string AppendRun = @"
        INSERT INTO run_log (
            run_id, stage, started_at, ended_at, outcome,
            rows_written, model_calls, network_requests, spend, detail)
        VALUES (
            $run_id, $stage, $started_at, $ended_at, $outcome,
            $rows_written, 0, 0, '0', $detail);
    ";

    readonly IClock clock;
    readonly string databaseFile;

    public DipClosing(IClock clock, string databaseFile)
    {
        this.clock = clock;
        this.databaseFile = databaseFile;
    }

    // The session a strategy stopped at an instant is sold at the open of: the first the exchange opens after it, and none past
    // the end of the closures table.
    public static DateOnly? ClosesAt(DateTimeOffset stopped, TimeZoneInfo zone)
    {
        for (var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(stopped, zone).DateTime); day <= ExchangeClosures.CoveredThrough; day = day.AddDays(1))
        {
            if (RegularSession.On(day, zone) is { } session && session.Open > stopped)
            {
                return day;
            }
        }

        return null;
    }

    public async Task<DipClosed> RunAsync(string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

            var closed = await CloseAsync(connection, transaction, cancellation);

            if (closed.Sold + closed.Cancelled + closed.Ended > 0)
            {
                await AppendAsync(connection, transaction, runId, startedAt, closed.Sold + closed.Cancelled + closed.Ended, DipFamily.Ok, Detail(closed), cancellation);
            }

            await transaction.CommitAsync(cancellation);

            return closed;
        }
        catch (Exception failure) when (!cancellation.IsCancellationRequested)
        {
            var fault = IndexFamilies.Cause(failure);

            await AppendAfterAFailureAsync(runId, startedAt, fault, cancellation);

            return DipClosed.Nothing with { Fault = fault };
        }
    }

    public static string Detail(DipClosed closed) =>
        FormattableString.Invariant($"stopped by the operator: {closed.Sold} trade(s) sold at the first open from {closed.At:yyyy-MM-dd}, {closed.Cancelled} waiting order(s) cancelled")
        + (closed.Ended > 0 ? FormattableString.Invariant($", {closed.Ended} already ended by their own plans") : string.Empty)
        + (closed.Held > 0 ? FormattableString.Invariant($", {closed.Held} still held with no open stored since") : string.Empty);

    async Task<DipClosed> CloseAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellation)
    {
        var stop = StoppedStrategies
            .In(await PlanTrades.RegisterRowsAsync(connection, transaction, cancellation), clock.UtcNow)
            .FirstOrDefault(one => one.Name == DipRule.Name);

        if (stop is null
            || ClosesAt(stop.At, clock.SessionZone) is not { } at
            || await ScalarAsync(connection, transaction, NewestSession, [], cancellation) is not string newest
            || Date(newest) is var night && night < at)
        {
            return DipClosed.Nothing;
        }

        var trades = new List<Open>();

        await using (var command = Command(connection, transaction, OpenTrades, []))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                trades.Add(new Open(
                    reader.GetString(0), reader.GetString(1), reader.GetString(2), Date(reader.GetString(3)), Money.FromStorage(reader.GetString(4)), Money.FromStorage(reader.GetString(5)),
                    reader.IsDBNull(6) ? null : Date(reader.GetString(6)), reader.IsDBNull(7) ? null : Money.FromStorage(reader.GetString(7)),
                    reader.IsDBNull(8) ? null : PlanOrder.FromJson(reader.GetString(8))));
            }
        }

        if (trades.Count == 0)
        {
            return DipClosed.Nothing;
        }

        var (sold, cancelled, ended, held) = (0, 0, 0, 0);

        foreach (var trade in trades)
        {
            var bars = await PlanTrades.BarsAsync(connection, transaction, trade.Ticker, night, cancellation);
            var before = PlanBars.Of([.. bars.Where(bar => bar.Session < at)]);
            var where = trade.Plan is { } order ? PlanTrades.Where(order, trade.Entry, trade.Stop, trade.Session, before) : null;

            if (where?.End is { } over)
            {
                await EndAsync(connection, transaction, trade, new Ended(
                    over.FilledOn, Price(over.Fill), over.SoldOn ?? over.On, Price(over.Sold), EndOf(over),
                    over.FilledOn is { } from ? Math.Max(0, before.IndexOf(over.On) - before.IndexOf(from) + 1) : 0, over.Result), cancellation);
                ended++;

                continue;
            }

            var (boughtOn, paid) = where is { FilledOn: { } filledOn, Fill: { } fill } ? (filledOn, Price(fill)) : (trade.BoughtOn, trade.Fill);

            if (boughtOn is not { } bought || paid is not { } price)
            {
                await EndAsync(connection, transaction, trade, new Ended(null, null, at, null, DipEnd.Limit, 0, null), cancellation);
                cancelled++;

                continue;
            }

            // The prices the stock has traded at on the shares of the night its order was placed, which its buy, its stop and its
            // risk stand at.
            var through = PlanBars.Of(bars);
            var traded = through.AsTradedOn(through.IndexOf(trade.Session));
            var leaves = Array.FindIndex(traded.Sessions, session => session >= at);

            if (leaves < 0 || !(traded.Opens[leaves] > 0))
            {
                held++;

                continue;
            }

            var on = traded.Sessions[leaves];
            var whole = Whole(trade.Plan, bought, price, on, traded, Statistic.ToPrice(traded.Opens[leaves]));

            await EndAsync(connection, transaction, trade, new Ended(
                bought, price, on, whole, DipEnd.Limit, Math.Max(0, leaves - Array.BinarySearch(traded.Sessions, bought)),
                trade.Entry > trade.Stop ? Statistic.FromRatio((whole - price) / (trade.Entry - trade.Stop)) : null), cancellation);
            sold++;
        }

        return new DipClosed(at, sold, cancelled, ended, held);
    }

    // The one price a trade came to whole: each part its plan sold before the last open by its share at its own price, and the
    // rest at that open.
    internal static decimal Whole(PlanOrder? order, DateOnly bought, decimal paid, DateOnly on, PlanBars traded, decimal open)
    {
        var parts = order is null
            ? []
            : PlanParts.Of(order, bought, paid, on, [.. traded.Sessions.Select((session, at) => new TradedSession(session, traded.Opens[at], traded.Closes[at]))], on).Sold;
        var (came, before) = (0m, 0m);

        foreach (var part in parts)
        {
            came += (part.Sold - before) * part.Price;
            before = part.Sold;
        }

        return came + ((1m - before) * open);
    }

    async Task EndAsync(SqliteConnection connection, SqliteTransaction transaction, Open trade, Ended end, CancellationToken cancellation)
    {
        double? cost = null;

        if (end is { Fill: { } bought, Sale: { } sold } && trade.Entry > trade.Stop)
        {
            decimal? value = await ScalarAsync(connection, transaction, ValueOn, [("$index", trade.Index), ("$session", Stamp(trade.Session)), ("$ticker", trade.Ticker)], cancellation) is string stored ? Money.FromStorage(stored) : null;

            cost = Statistic.FromRatio(TradeCost.RoundTrip(value, bought, sold) / (trade.Entry - trade.Stop));
        }

        await using var command = Command(connection, transaction, EndTrade,
        [
            ("$rule", trade.Rule), ("$index", trade.Index), ("$ticker", trade.Ticker), ("$session", Stamp(trade.Session)),
            ("$bought_on", end.BoughtOn is { } day ? Stamp(day) : DBNull.Value), ("$fill", end.Fill is { } fill ? Money.ToStorage(fill) : DBNull.Value),
            ("$ended_on", Stamp(end.On)), ("$sale", end.Sale is { } sale ? Money.ToStorage(sale) : DBNull.Value),
            ("$end", end.Reason), ("$sessions", end.Sessions),
            ("$result", (object?)end.Result ?? DBNull.Value), ("$cost", (object?)cost ?? DBNull.Value),
        ]);

        await command.ExecuteNonQueryAsync(cancellation);
    }

    // The row a failure leaves, on a connection of its own, and none where the store will not take it.
    async Task AppendAfterAFailureAsync(string runId, DateTimeOffset startedAt, string fault, CancellationToken cancellation)
    {
        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await AppendAsync(connection, null, runId, startedAt, 0, DipFamily.NotComputed, "stopped by the operator: its open trades are not closed tonight, " + fault, cancellation);
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
        }
    }

    async Task AppendAsync(SqliteConnection connection, SqliteTransaction? transaction, string runId, DateTimeOffset startedAt, int rows, string outcome, string detail, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, AppendRun,
        [
            ("$run_id", runId), ("$stage", Stage), ("$outcome", outcome),
            ("$started_at", startedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$ended_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$rows_written", rows), ("$detail", detail),
        ]);

        await command.ExecuteNonQueryAsync(cancellation);
    }

    static string EndOf(PlanEnd end) => end.End switch
    {
        PlanPoints.Stopped => DipEnd.Stop,
        PlanPoints.Reached or PlanPoints.Trailed => DipEnd.Exit,
        _ => DipEnd.Limit,
    };

    static decimal? Price(double? statistic) => statistic is { } price ? Statistic.ToPrice(price) : null;

    static async Task<object?> ScalarAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, sql, parameters);

        return await command.ExecuteScalarAsync(cancellation);
    }

    static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters)
    {
        var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    static string Stamp(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Date(string stamp) => DateOnly.ParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // A trade the dip still holds open: its rule, its order's night and prices, and its buy as its own step stored it.
    sealed record Open(string Rule, string Index, string Ticker, DateOnly Session, decimal Entry, decimal Stop, DateOnly? BoughtOn, decimal? Fill, PlanOrder? Plan);

    sealed record Ended(DateOnly? BoughtOn, decimal? Fill, DateOnly On, decimal? Sale, string Reason, int Sessions, double? Result);
}
