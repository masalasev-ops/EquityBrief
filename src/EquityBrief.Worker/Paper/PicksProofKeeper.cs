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

    // The file under the data root the night's proof keeps the account audit's whole list in, a breach a line.
    public const string AuditFile = "account-audit.txt";

    // How a new breach opens its line among the proof's.
    public const string AuditLead = "Account audit: ";

    // Every breach the account audit finds over the store as of a night, every account on the three indices replayed from its
    // first day against the new orders each night's order changes told. It writes nothing.
    // see: Every account is audited from its first day against each sizing and gate rule from the day it began, and a new breach fails the night's proof
    public static async Task<IReadOnlyList<AccountAudit.Breach>> AuditAsync(string databaseFile, string dataRoot, DateOnly night, CancellationToken cancellation = default)
    {
        var accounts = await AccountAudit.AccountsAsync(new PaperReads(databaseFile), night, PaperFiguresRun.SettingsOf(dataRoot));
        var told = new List<AccountAudit.ToldOrder>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await using var select = connection.CreateCommand();

            select.CommandText = @"
                SELECT o.index_code, o.who, o.ticker, o.session_date FROM order_change o
                WHERE o.list = $new AND o.place >= 0 AND o.session_date <= $night
                  AND o.run_id = (SELECT n.run_id FROM order_change n WHERE n.session_date = o.session_date ORDER BY n.written_at DESC, n.run_id DESC LIMIT 1);";
            select.Parameters.AddWithValue("$new", OrderChanges.NewOrders);
            select.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await using var rows = await select.ExecuteReaderAsync(cancellation);

            while (await rows.ReadAsync(cancellation))
            {
                told.Add(new AccountAudit.ToldOrder(rows.GetString(0), rows.GetString(1), rows.GetString(2), DateOnly.ParseExact(rows.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture)));
            }
        }

        // Every order and trade held to the first session its prices as traded cross its price, and each line of the night's order
        // changes saying its bars did not act held to the walk's four reasons.
        // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
        var crossed = await CrossingsAsync(databaseFile, accounts, night, cancellation);

        return [.. AccountAudit.Check(accounts, told), .. crossed.Crossings, .. crossed.Differs.Where(one => one.Breach is not null).Select(one => one.Breach!)];
    }

    // The orders and trades crossed and the night's lines saying its bars did not act, each with its breach or its reason.
    public static async Task<(IReadOnlyList<AccountAudit.Breach> Crossings, IReadOnlyList<(AccountAudit.Breach? Breach, string Reason)> Differs, IReadOnlyList<DiffersLine> Lines)> CrossingsAsync(string databaseFile, IReadOnlyList<AccountAudit.Account> accounts, DateOnly night, CancellationToken cancellation = default)
    {
        var reads = new PaperReads(databaseFile);
        var planned = new List<PlannedTradeRow>();

        foreach (var index in AccountOrderWork.Indices)
        {
            planned.AddRange(await reads.PlannedTradesAsync(index, night));
        }

        var lines = new List<DiffersLine>();
        var checks = new List<CheckRead>();
        var bars = new Dictionary<string, List<StoredSession>>(StringComparer.Ordinal);
        var day = night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using (var select = connection.CreateCommand())
        {
            select.CommandText = @"
                SELECT o.index_code, o.who, o.ticker, o.words FROM order_change o
                WHERE o.list = $differs AND o.place >= 0 AND o.session_date = $night
                  AND o.run_id = (SELECT n.run_id FROM order_change n WHERE n.session_date = o.session_date ORDER BY n.written_at DESC, n.run_id DESC LIMIT 1);";
            select.Parameters.AddWithValue("$differs", OrderChanges.Differs);
            select.Parameters.AddWithValue("$night", day);

            await using var rows = await select.ExecuteReaderAsync(cancellation);

            while (await rows.ReadAsync(cancellation))
            {
                if (OrderChanges.SaysTheBarsDidNotAct(rows.GetString(3)))
                {
                    lines.Add(new DiffersLine(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3)));
                }
            }
        }

        await using (var select = connection.CreateCommand())
        {
            select.CommandText = @"
                SELECT who, ticker, kind, price, held_since, low, high, last FROM reach_check
                WHERE session_date = $night AND state = $reached ORDER BY run_id;";
            select.Parameters.AddWithValue("$night", day);
            select.Parameters.AddWithValue("$reached", Core.Quotes.ReachChecks.Reached);

            await using var rows = await select.ExecuteReaderAsync(cancellation);

            while (await rows.ReadAsync(cancellation))
            {
                checks.Add(new CheckRead(
                    rows.GetString(0),
                    rows.GetString(1),
                    rows.GetString(2),
                    Core.Prices.Statistic.FromPrice(Money.FromStorage(rows.GetString(3))),
                    rows.IsDBNull(4) ? null : DateOnly.ParseExact(rows.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    PriceOrNone(rows, 5),
                    PriceOrNone(rows, 6),
                    PriceOrNone(rows, 7)));
            }
        }

        var pickers = accounts.Where(account => account.Kind == AccountAudit.PickerAccount).SelectMany(account => account.Walked).Select(taken => (taken.Trade.Ticker, taken.Trade.Bought)).ToList();
        var tickers = planned.Select(row => row.Ticker).Concat(pickers.Select(one => one.Ticker)).Concat(lines.Select(line => line.Ticker)).Distinct(StringComparer.Ordinal).ToList();
        var from = planned.Select(row => row.Listed).Concat(pickers.Select(one => one.Bought)).Append(night).Min().AddDays(-7);

        await using (var select = connection.CreateCommand())
        {
            select.CommandText = @"
                SELECT ticker, session_date, open, high, low, close, raw_close FROM bar
                WHERE session_date >= $from AND session_date <= $night AND ticker IN (SELECT value FROM json_each($tickers))
                ORDER BY ticker, session_date;";
            select.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            select.Parameters.AddWithValue("$night", day);
            select.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(tickers));

            await using var rows = await select.ExecuteReaderAsync(cancellation);

            while (await rows.ReadAsync(cancellation))
            {
                var ticker = rows.GetString(0);

                if (!bars.TryGetValue(ticker, out var held))
                {
                    bars[ticker] = held = [];
                }

                held.Add(new StoredSession(
                    DateOnly.ParseExact(rows.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Core.Prices.Statistic.FromPrice(Money.FromStorage(rows.GetString(2))),
                    Core.Prices.Statistic.FromPrice(Money.FromStorage(rows.GetString(3))),
                    Core.Prices.Statistic.FromPrice(Money.FromStorage(rows.GetString(4))),
                    Core.Prices.Statistic.FromPrice(Money.FromStorage(rows.GetString(5))),
                    PriceOrNone(rows, 6) ?? 0));
            }
        }

        var stored = bars.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<StoredSession>)pair.Value, StringComparer.Ordinal);

        return (AccountAudit.Crossings(planned, accounts, stored, night, await reads.HeldMorningsAsync()), AccountAudit.Explained(lines, checks, stored, night), lines);

        static double? PriceOrNone(SqliteDataReader rows, int at) => rows.IsDBNull(at) ? null : Core.Prices.Statistic.FromPrice(Money.FromStorage(rows.GetString(at)));
    }

    // The proof with each breach the kept list did not hold as a line of its own that fails it, or with no list kept, each dated
    // on the night; the proof as it was where there is none.
    public static PicksProofResult WithAudit(PicksProofResult result, IReadOnlyList<AccountAudit.Breach> breaches, IReadOnlyCollection<string>? known, DateOnly night)
    {
        var fresh = AccountAudit.New(breaches, known, night);

        return fresh.Count == 0
            ? result
            : result with
            {
                Outcome = PicksProofResult.Failed,
                Mismatches = result.Mismatches + fresh.Count,
                Lines = [.. result.Lines, .. fresh.Select(breach => new PicksProofLine(breach.Index, breach.Ticker, AuditLead + breach.Line))],
            };
    }

    // The newest night the store holds, none where it holds none.
    public static async Task<DateOnly?> NewestNightAsync(string databaseFile, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT MAX(session_date) FROM listing;";

        return await select.ExecuteScalarAsync(cancellation) is string day
            ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
    }

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Listing, Touch.Read),
            .. OrderChangesRun.Access.Stores.Where(touch => touch.Store is not (Store.RunLog or Store.Listing or Store.PicksProof or Store.PlanState)).Select(touch => touch with { Touch = Touch.Read }),
            new StoreTouch(Store.PicksProof, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.PhoneMessages]);

    // A proof started at a time named is kept only where the surface worked it since then, so one stopped before it kept a
    // result never keeps an earlier one of the same night.
    public async Task<PicksProofResult?> KeepAsync(TextWriter output, DateTimeOffset? provedFrom = null, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var newest = await NewestNightAsync(databaseFile, cancellation);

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

            // The account audit: every account replayed from its first day, the proof failing on a breach the list kept by the
            // night before did not hold, and the night's whole list kept for the next.
            // see: Every account is audited from its first day against each sizing and gate rule from the day it began, and a new breach fails the night's proof
            var breaches = await AuditAsync(databaseFile, dataRoot, night, cancellation);
            var audited = Path.Combine(dataRoot, AuditFile);
            HashSet<string>? known = File.Exists(audited) ? [.. (await File.ReadAllLinesAsync(audited, cancellation)).Where(line => line.Length > 0)] : null;

            result = WithAudit(result, breaches, known, night);

            await File.WriteAllTextAsync(audited, string.Concat(breaches.Select(breach => breach.Line + "\n")), cancellation);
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

        var sent = result.Warns
            ? await PhoneMessages.SendAsync(phone, PicksProofResult.PhoneTitle + ", " + result.Night.ToString("d MMM", CultureInfo.InvariantCulture), result.Message(), cancellation)
            : null;

        var detail = FormattableString.Invariant($"the proof of {result.Night:yyyy-MM-dd} {result.Outcome}, {result.Mismatches} mismatch(es) over {result.Stocks} stock(s){PhoneMessages.After(sent)}");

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
        var news = await new PaperReads(databaseFile).OrderNewsOnAsync(night, clock.UtcNow, startSet: false);

        foreach (var (index, who, ticker, state, price, slot, listed) in checks)
        {
            reached.Add(new AccountProof.ReachedBuy(index, who, ticker, AccountProof.RecordedOf(state, price, slot, books.TryGetValue(index, out var book) ? book.Of(who, ticker, listed) : null, news.Of(index, who, ticker, listed) is { Held: true })));
        }

        return AccountProof.Check(night, indices, stored, reached);
    }

    sealed class NoPhones : IPhoneMessageFeed
    {
        public bool CanSend => false;

        public Task<bool> SendAsync(string title, string message, CancellationToken cancellation = default) => Task.FromResult(false);
    }

    async Task<SqliteConnection> OpenAsync(CancellationToken cancellation)
    {
        var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        return connection;
    }

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
