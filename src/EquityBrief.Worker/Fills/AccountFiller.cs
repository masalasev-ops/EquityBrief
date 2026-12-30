using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// What a night's account step came to: the first morning whose read stops a buy, none before one does; how many orders their
// strategy bought on a morning their account was held; and the rows it wrote. Beside them how many orders of Quality and
// Fundamentals opened outside the range they state, and the rows it wrote of those.
public sealed record AccountFillOutcome(DateOnly? From, int Held, IReadOnlyList<HeldFill> Written, int Outside, IReadOnlyList<HeldFill> Ranged)
{
    public string Detail =>
        (From is not { } from
            ? "no morning's read stops a buy yet" + (Outside == 0 ? ", so every account bought what its strategy did" : string.Empty)
            : FormattableString.Invariant($"{Held} order(s) their strategy bought on a morning the news held them, the reads stopping buys from {Day(from)}; {Written.Count} row(s) written")
                + States(Written)
                + (Written.Count(row => row.LostTo is not null) is > 0 and var lost ? FormattableString.Invariant($"; {lost} of them of picks a stopped buy cost its account") : string.Empty))
        + (Outside == 0 ? string.Empty : FormattableString.Invariant($"; {Outside} order(s) of Quality and Fundamentals opened outside the range they state, {Ranged.Count} row(s) written") + States(Ranged));

    static string States(IReadOnlyList<HeldFill> rows) =>
        rows.Count == 0 ? string.Empty : ": " + string.Join(", ", rows.GroupBy(row => row.State, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => FormattableString.Invariant($"{group.Count()} {group.Key}")));

    static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

// The step that writes what an account did where the news kept it from a buy its strategy made. A strategy's own tables stay as
// their writers left them and are the account without the read before a buy; each night, after every strategy's own step, this one
// reads the orders of each index's live rules that their own record bought on a morning whose read did not answer clear, works
// what the account did instead from the stored bars, and keeps a row for each: waiting still, bought on a later morning, sold
// since, or ended with nothing bought and why. Every order is worked again from its own night until it has sold or ended, and a
// row is written only where the newest stored says otherwise. Before that it works each order of Quality and Fundamentals whose
// stock opened outside the range the order states, which moves both accounts, the one with the read and the one without. It asks
// for nothing, calls no model and moves no rule's version.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: Each strategy runs on paper without the news check beside its account
// see: Quality at a fair price and Fundamentals buy only in the range their pages state
public sealed partial class AccountFiller(IClock clock, string databaseFile) : IComponent
{
    public const string Stage = "account-fill";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.HeavyweightNight, Touch.Read),
            new StoreTouch(Store.HeavyweightHolding, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleNight, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.QualityNight, Touch.Read),
            new StoreTouch(Store.QualityResult, Touch.Read),
            new StoreTouch(Store.ImprovingResult, Touch.Read),
            new StoreTouch(Store.FamilyPick, Touch.Read),
            new StoreTouch(Store.DecisionCard, Touch.Read),
            new StoreTouch(Store.IndexFamilyPick, Touch.Read),
            new StoreTouch(Store.IndexFamilyResult, Touch.Read),
            new StoreTouch(Store.IndexRuleTrade, Touch.Read),
            new StoreTouch(Store.DipPick, Touch.Read),
            new StoreTouch(Store.DipResult, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.AccountFill, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RangeFill, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    const string NewestSession = "SELECT MAX(session_date) FROM bar;";

    const string InsertFill = @"
        INSERT INTO account_fill (run_id, night, index_code, owner, family, ticker, session_date, state, first_held, last_held, placed_on, placed_close,
                                  filled_on, fill, stop, take_profit, takes_half, half_sold_on, ended_on, sale, result, reason, written_at, take_profit_from, lost_to, parts,
                                  fired_on, half_fired_on, half_sale)
        VALUES ($run_id, $night, $index, $owner, $family, $ticker, $session, $state, $first_held, $last_held, $placed_on, $placed_close,
                $filled_on, $fill, $stop, $take_profit, $takes_half, $half_sold_on, $ended_on, $sale, $result, $reason, $written_at, $take_profit_from, $lost_to, $parts,
                $fired_on, $half_fired_on, $half_sale);";

    const string InsertRange = @"
        INSERT INTO range_fill (run_id, night, index_code, owner, family, ticker, session_date, state, filled_on, fill, stop, take_profit, take_profit_from,
                                takes_half, half_sold_on, ended_on, sale, result, reason, written_at, fired_on, half_fired_on, half_sale, edge)
        VALUES ($run_id, $night, $index, $owner, $family, $ticker, $session, $state, $filled_on, $fill, $stop, $take_profit, $take_profit_from,
                $takes_half, $half_sold_on, $ended_on, $sale, $result, $reason, $written_at, $fired_on, $half_fired_on, $half_sale, $edge);";

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows_written, 0, 0, '0', $detail);";

    // Every order is worked again whatever its newest row says where the strategies' own trades were just priced again.
    public async Task<AccountFillOutcome> RunAsync(string runId, bool again = false, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var night = await DayAsync(connection, NewestSession, [], cancellation);

        // Every order is worked before the write begins, so no lock is held while its bars are walked; and those a range moved first,
        // since the news holds an order on the morning its own range bought it.
        IReadOnlyList<HeldFill> ranged = [];
        IReadOnlyList<HeldFill> moved = [];

        if (night is { } newest)
        {
            (ranged, moved) = await RangedAsync(connection, newest, again, cancellation);
        }

        var without = new PaperReads(databaseFile) { WithoutTheNewsCheck = true, RangeFills = [.. ranged, .. moved] };
        var mornings = await without.HeldMorningsAsync();
        var (held, due) = night is { } on && mornings is { } read && read.From <= on ? await WorkedAsync(connection, without, on, read, again, cancellation) : (0, []);
        var outcome = new AccountFillOutcome(mornings?.From <= night ? mornings?.From : null, held, due, ranged.Concat(moved).Select(row => row.Key).Distinct().Count(), moved);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
        var writtenAt = Stamp(clock.UtcNow);

        await KeepRangedAsync(connection, transaction, runId, writtenAt, moved, cancellation);

        foreach (var row in due)
        {
            await ExecuteAsync(connection, transaction, InsertFill,
            [
                ("$run_id", runId), ("$night", Stamp(row.Night)), ("$index", row.Index), ("$owner", row.Owner), ("$family", row.Family),
                ("$ticker", row.Ticker), ("$session", Stamp(row.Listed)), ("$state", row.State),
                ("$first_held", Stamp(row.FirstHeld)), ("$last_held", Stamp(row.LastHeld)),
                ("$placed_on", Stored(row.PlacedOn)), ("$placed_close", Stored(row.PlacedClose)),
                ("$filled_on", Stored(row.FilledOn)), ("$fill", Stored(row.Fill)), ("$stop", Stored(row.Stop)), ("$take_profit", Stored(row.TakeProfit)),
                ("$takes_half", row.TakesHalf ? 1 : 0), ("$half_sold_on", Stored(row.HalfSoldOn)), ("$ended_on", Stored(row.EndedOn)),
                ("$sale", Stored(row.Sale)), ("$result", (object?)row.Result ?? DBNull.Value), ("$reason", (object?)row.Reason ?? DBNull.Value),
                ("$written_at", writtenAt), ("$take_profit_from", (object?)row.TakeProfitFrom ?? DBNull.Value), ("$lost_to", Stored(row.LostTo)),
                ("$parts", (object?)row.Parts ?? DBNull.Value),
                ("$fired_on", Stored(row.FiredOn)), ("$half_fired_on", Stored(row.HalfFiredOn)), ("$half_sale", Stored(row.HalfSale)),
            ], cancellation);
        }

        await ExecuteAsync(connection, transaction, InsertRun,
        [
            ("$run_id", runId), ("$stage", Stage), ("$started_at", Stamp(started)), ("$ended_at", Stamp(clock.UtcNow)),
            ("$rows_written", due.Count + moved.Count), ("$detail", outcome.Detail),
        ], cancellation);

        await transaction.CommitAsync(cancellation);

        return outcome;
    }

    // Whether an order's newest row is its last: sold, or ended with nothing bought. A book's order held on both its mornings has
    // ended only until the reshuffle that places it again.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    static bool Stands(HeldFill? last) =>
        last is { State: HeldFill.Sold } || (last is { State: HeldFill.Ended } && last.Reason != HeldWords.BothMornings);

    // How many orders their strategy bought on a morning their account was held, and the row of each the store does not hold yet.
    async Task<(int Held, IReadOnlyList<HeldFill> Due)> WorkedAsync(SqliteConnection connection, PaperReads without, DateOnly night, HeldMornings mornings, bool again, CancellationToken cancellation)
    {
        var register = await without.RegisteredCandidatesAsync();
        var replacedOn = PlanOrderWords.ReplacedOn(register);
        var newest = (await without.HeldFillsAsync()).GroupBy(row => row.Key).ToDictionary(group => group.Key, group => group.Last());
        var lost = (await without.LostPicksAsync()).GroupBy(row => row.Key).ToDictionary(group => group.Key, group => group.Last());
        var held = 0;
        var due = new List<HeldFill>();

        async Task KeepAsync(string index, string owner, string family, string ticker, DateOnly listed, DateOnly bought, DateOnly? sold, PaperRow? book, Func<HeldDays, Task<HeldStand?>> work)
        {
            var days = mornings.Of(index, family, ticker);

            if (!days.Holds(bought))
            {
                return;
            }

            held++;

            var last = newest.GetValueOrDefault((index, owner, ticker, listed));
            var now = !again && Stands(last) ? last
                : await work(days) is { } stand ? RowOf(index, owner, family, ticker, listed, night, stand)
                : null;

            if (now is null)
            {
                return;
            }

            if (last is null || last with { Night = night } != now with { Night = night })
            {
                due.Add(now);
            }

            due.AddRange(await LostAsync(connection, now, book, sold, night, register, lost, again, cancellation));
        }

        foreach (var index in WalkForwardTester.Indices)
        {
            foreach (var row in (await without.PlannedTradesAsync(index, night)).Where(row => row.Live))
            {
                if (row.FilledOn is { } bought)
                {
                    await KeepAsync(index, row.Owner, row.Family, row.Ticker, row.Listed, bought, row.EndedOn, null, async days =>
                        HeldOrders.OfPlan(row.Order, row.Entry, row.Stop ?? 0m, row.Listed, PlanBars.Of(await PlanTrades.BarsAsync(connection, null, row.Ticker, night, cancellation)), days, replacedOn(index, row.Owner, row.Listed)));
                }
            }

            foreach (var row in (await without.PaperRowsAsync(index)).Where(row => row.Book && PaperBooks.IsTheAccounts(index, row)))
            {
                if (row.FilledOn is { } bought)
                {
                    await KeepAsync(index, row.Account, row.Family, row.Ticker, row.Bought, bought, row.Ended, row, async days =>
                    {
                        var bars = await PlanTrades.BarsAsync(connection, null, row.Ticker, night, cancellation);

                        return HeldOrders.OfBook(await BookOf(connection, index, row, bars, night, register, cancellation), bought, row.Ended, PlanBars.Of(bars), days);
                    });
                }
            }
        }

        return (held, due);
    }

    static HeldFill RowOf(string index, string owner, string family, string ticker, DateOnly listed, DateOnly night, HeldStand stand) =>
        new(index, owner, family, ticker, listed, night, stand.State, stand.FirstHeld, stand.LastHeld)
        {
            PlacedOn = stand.PlacedOn,
            PlacedClose = Price(stand.PlacedClose),
            FilledOn = stand.FilledOn,
            Fill = Price(stand.Fill),
            Stop = Price(stand.Places?.Stop),
            TakeProfit = Price(stand.Places?.TakeProfit),
            TakeProfitFrom = stand.Places?.From,
            TakesHalf = stand.Places is { TakeProfit: not null, Half: true },
            HalfSoldOn = stand.HalfSoldOn,
            FiredOn = stand.FiredOn,
            HalfFiredOn = stand.HalfFiredOn,
            HalfSale = Price(stand.HalfSale),
            Parts = HeldFill.PartsAs(stand.Parts),
            EndedOn = stand.EndedOn,
            Sale = Price(stand.Sale),
            Result = stand.Result,
            Reason = stand.Reason,
        };

    static decimal? Price(double? statistic) => statistic is { } value ? Statistic.ToPrice(value) : null;

    static async Task<DateOnly?> DayAsync(SqliteConnection connection, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await foreach (var row in RowsAsync(connection, sql, parameters, cancellation))
        {
            return row.IsDBNull(0) ? null : Date(row.GetString(0));
        }

        return null;
    }

    static async IAsyncEnumerable<SqliteDataReader> RowsAsync(SqliteConnection connection, string sql, IReadOnlyList<(string Name, object Value)> parameters, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            yield return reader;
        }
    }

    static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(cancellation);
    }

    static DateOnly Date(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Stamp(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    static object Stored(DateOnly? day) => day is { } at ? Stamp(at) : DBNull.Value;

    static object Stored(decimal? price) => price is { } at ? Money.ToStorage(at) : DBNull.Value;
}
