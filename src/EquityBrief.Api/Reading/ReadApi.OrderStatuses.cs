using System.Collections.Concurrent;
using System.Globalization;
using EquityBrief.Core.Analysts;
using EquityBrief.Core.Cards;
using EquityBrief.Core.News;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// The one read every page draws an order's or a trade's state from: every account on an index as of a day, worked by the
// core's one function over the one reader the night's order changes read, each order and trade answered as waiting, bought,
// not bought, sold or not recorded yet. A day is recorded once the night's order changes have written it or a later night,
// so a page read while the night runs says not recorded yet and never not bought. The accounts are worked once for a day
// until a run that can change an account writes its row on the run log, a page records or forgets a trade taken or presses a
// promotion, or ten minutes pass, every page and request sharing that one answer.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
public sealed partial class ReadApi
{
    // The answers kept, by index, day, the account settings and what the accounts were last written by; a handful kept.
    const int StatusesKept = 12;

    // The longest an answer is kept, so a writer that wrote an account and no row on the run log is read within it.
    public static readonly TimeSpan StatusesKeptAtMost = TimeSpan.FromMinutes(10);

    // The stages of the runs that write no table an account is worked from: the off-peak run's labeller, ratings, short interest
    // and reports, the store's copy, the read surface's own start, the local run, the live quotes, the picks proof and the site
    // sweep that read the pages, a line under a night, and the verdict sums. A row of any other stage is a run that may have
    // changed an account.
    public static IReadOnlyList<string> QuietStages { get; } =
    [
        NewsLabelling.Stage, NewsLabelling.NightStage, AnalystLimits.AnalystsStage, AnalystLimits.RatingsStage, AnalystLimits.RefreshStage,
        "short-interest", "research", "store-backup", "store-backup-started", "read-api", "local-run", "quote", "picks-proof", "site-sweep",
        "night-note", EquityBrief.Core.Verdicts.VerdictWait.Verb,
    ];

    // The paid passes' rows, each a stage of its own under a report's run.
    public static IReadOnlyList<string> QuietStagePrefixes { get; } = ["research call:", "section trial:", "section review:"];

    static readonly ConcurrentDictionary<(string File, string Index, DateOnly Day, AccountSettings Settings, string Written), Lazy<Task<OrderStatusBook>>> Statuses = new();

    public async Task<OrderStatusBook> OrderStatusesAsync(string index, DateOnly day, AccountSettings settings)
    {
        var key = (databaseFile, index, day, settings, await AccountsWrittenAsync());
        var kept = Statuses.GetOrAdd(key, _ => new Lazy<Task<OrderStatusBook>>(() => WorkStatusesAsync(index, day, settings)));

        foreach (var stale in Statuses.Keys.Where(other => other.File == databaseFile && other.Written != key.Item5).ToArray())
        {
            Statuses.TryRemove(stale, out _);
        }

        foreach (var oldest in Statuses.Keys.Where(other => other != key).Take(Math.Max(0, Statuses.Count - StatusesKept)).ToArray())
        {
            Statuses.TryRemove(oldest, out _);
        }

        try
        {
            return await kept.Value;
        }
        catch
        {
            // An answer that failed is not kept, so the next read works it again.
            Statuses.TryRemove(key, out _);

            throw;
        }
    }

    // What the accounts were last written by: the newest run log row of a run that can change one, the newest fill and order
    // change, which say whether a night has finished writing, the trades taken as the pages record and forget them, the
    // promotions pressed, and the ten minutes the clock is in.
    const string AccountsWritten = @"
        SELECT (SELECT rowid FROM run_log
                WHERE stage NOT IN (SELECT value FROM json_each($quiet))
                  AND NOT EXISTS (SELECT 1 FROM json_each($prefixes) WHERE substr(run_log.stage, 1, length(value)) = value)
                ORDER BY rowid DESC LIMIT 1),
               (SELECT IFNULL(MAX(rowid), 0) FROM trade_fill) || '.' || (SELECT IFNULL(MAX(rowid), 0) FROM order_change) || '.' ||
               (SELECT COUNT(*) || '.' || IFNULL(MAX(rowid), 0) || '.' || COUNT(exit_price) FROM taken_trade),
               (SELECT IFNULL(MAX(rowid), 0) FROM promotion_press);";

    internal async Task<string> AccountsWrittenAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = AccountsWritten;
        command.Parameters.AddWithValue("$quiet", System.Text.Json.JsonSerializer.Serialize(QuietStages));
        command.Parameters.AddWithValue("$prefixes", System.Text.Json.JsonSerializer.Serialize(QuietStagePrefixes));

        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();

        var run = reader.IsDBNull(0) ? "none" : reader.GetInt64(0).ToString(CultureInfo.InvariantCulture);
        var span = (clock.UtcNow.UtcTicks / StatusesKeptAtMost.Ticks).ToString(CultureInfo.InvariantCulture);

        return string.Join('|', run, reader.GetString(1), reader.GetInt64(2).ToString(CultureInfo.InvariantCulture), span);
    }

    // The night's stored record where it holds the day: the day's own night, or while that night has not finished writing, the
    // newest night written, each state as that night leaves it. A day whose night wrote no record, a night before the record
    // began or one sized on settings it was not worked on, is worked by the one function as the night works it.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    async Task<OrderStatusBook> WorkStatusesAsync(string index, DateOnly day, AccountSettings settings)
    {
        var reads = Paper;
        var (first, newest) = await reads.WrittenNightsAsync();
        var recorded = OrderStatuses.Recorded(day, first, newest);

        if (await StoredStatesAsync(index, day, settings) is { } held)
        {
            var stored = OrderStatuses.WordedBeforeReached(held.States)
                ? held with { States = OrderStatuses.WithReached(held.States, PlannedTrades.LiveBuying(await reads.PlannedTradesAsync(index, held.Night)).Select(row => (row.Family, row.Ticker, row.Listed)).ToHashSet()) }
                : held;

            if (stored.Night == day)
            {
                return new OrderStatusBook(day, true, stored.States);
            }

            if (!recorded && stored.Night == newest)
            {
                return new OrderStatusBook(day, false, OrderStatuses.Unwritten(stored.States, day));
            }
        }

        var (orders, _) = await AccountOrderWork.IndexAsync(reads, index, day, settings);

        return new OrderStatusBook(day, recorded, OrderStatuses.Of(orders, day, recorded));
    }

    // The night stored before one whose own plan states are stored under the settings; none where either stored none, so a night
    // still being written is read against nothing.
    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    public async Task<DateOnly?> NightBeforeAsync(string index, DateOnly night, AccountSettings settings) =>
        await StoredStatesAsync(index, night, settings) is { } held && held.Night == night && await StoredStatesAsync(index, night.AddDays(-1), settings) is { } before
            ? before.Night
            : null;

    // Every night whose own plan states and an earlier night's are stored on an index under the settings, oldest first, which the
    // two pages of what changed can be opened at.
    // see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
    public async Task<IReadOnlyList<DateOnly>> ComparedNightsAsync(string index, AccountSettings settings)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = @"
            WITH RECURSIVE night (day) AS (
                SELECT MIN(session_date) FROM plan_state
                UNION ALL
                SELECT (SELECT MIN(session_date) FROM plan_state WHERE session_date > day) FROM night WHERE day IS NOT NULL)
            SELECT day FROM night
            WHERE day IS NOT NULL AND EXISTS (
                SELECT 1 FROM plan_state
                WHERE session_date = day AND index_code = $index AND account_size = $size AND risk_percent = $risk AND position_cap = $cap)
            ORDER BY day;";
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$size", PlanStateSettings.Text(settings.Size));
        command.Parameters.AddWithValue("$risk", PlanStateSettings.Text(settings.RiskPercent));
        command.Parameters.AddWithValue("$cap", PlanStateSettings.Text(settings.PositionCap));

        var nights = new List<DateOnly>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            nights.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return [.. nights.Skip(1)];
    }

    // The newest run of the newest night at or before the day that stored the index's plan states under the settings, its
    // states in the order the run stored them; none where no night did.
    const string StoredStates = @"
        SELECT session_date, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason,
               raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words
        FROM plan_state
        WHERE run_id = (SELECT run_id FROM plan_state
                        WHERE session_date = (SELECT MAX(session_date) FROM plan_state
                                              WHERE session_date <= $day AND index_code = $index
                                                AND account_size = $size AND risk_percent = $risk AND position_cap = $cap)
                          AND index_code = $index AND account_size = $size AND risk_percent = $risk AND position_cap = $cap
                        ORDER BY written_at DESC, run_id DESC LIMIT 1)
          AND index_code = $index AND account_size = $size AND risk_percent = $risk AND position_cap = $cap
        ORDER BY place;";

    internal async Task<(DateOnly Night, IReadOnlyList<OrderStatus> States)?> StoredStatesAsync(string index, DateOnly day, AccountSettings settings)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = StoredStates;
        command.Parameters.AddWithValue("$day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$size", PlanStateSettings.Text(settings.Size));
        command.Parameters.AddWithValue("$risk", PlanStateSettings.Text(settings.RiskPercent));
        command.Parameters.AddWithValue("$cap", PlanStateSettings.Text(settings.PositionCap));

        var states = new List<OrderStatus>();
        DateOnly? night = null;

        await using var reader = await command.ExecuteReaderAsync();

        static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        while (await reader.ReadAsync())
        {
            string? Text(int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
            decimal? Price(int column) => reader.IsDBNull(column) ? null : EquityBrief.Data.Money.FromStorage(reader.GetString(column));
            DateOnly? On(int column) => reader.IsDBNull(column) ? null : Day(reader.GetString(column));

            night ??= Day(reader.GetString(0));
            states.Add(new OrderStatus(index, reader.GetString(1), reader.GetString(2), Day(reader.GetString(3)), reader.GetString(4))
            {
                Family = Text(5),
                Price = Price(6),
                Ranged = reader.GetInt64(7) == 1,
                LastDay = On(8),
                On = On(9),
                BoughtOn = On(10),
                Paid = Price(11),
                Shares = reader.IsDBNull(12) ? null : reader.GetInt64(12),
                SoldAt = Price(13),
                Reason = Text(14),
                RawReason = Text(15),
                Untaken = Text(16),
                BoughtAgain = reader.GetInt64(17) == 1,
                Revision = Text(18),
                Replaced = reader.GetInt64(19) == 1,
                CloseStop = Price(20),
                Stop = Price(21),
                TakeProfit = Price(22),
                Money = Text(23),
                StoredWords = reader.GetString(24),
                // The night's words name the session a rule's order reached its price unbought, which the record keeps no column for.
                // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
                ReachedOn = reader.GetString(4) == OrderStatus.NotBought && !reader.IsDBNull(16) && reader.GetString(24).StartsWith(OrderStatuses.ReachedWords, StringComparison.Ordinal) ? On(9) : null,
            });
        }

        return night is { } stored ? (stored, await AsTradedAsync(states)) : null;
    }

    // The states a night stored with every buy and sale at the price it traded at, a record written before the accounts read them
    // so among them.
    // see: A closed trade is drawn at the prices it traded at and its result is worked from them
    async Task<IReadOnlyList<OrderStatus>> AsTradedAsync(IReadOnlyList<OrderStatus> states) =>
        await TradedSales.ReadAsync(Paper, [.. states.Select(TradedSales.TradeOf).OfType<PaperTrade>()]) is { } sales ? [.. states.Select(sales.Of)] : states;

    // Every trade the newest night recorded as sold on a night.
    const string SoldStates = @"
        SELECT index_code, who, ticker, listed, family, bought_on, paid, shares, sold_at, reason, money
        FROM plan_state
        WHERE session_date = (SELECT MAX(session_date) FROM plan_state) AND kind = $sold AND on_day = $night;";

    // A night's lines of the trades it sold, each at the price its trade traded at.
    // see: A closed trade is drawn at the prices it traded at and its result is worked from them
    async Task<IReadOnlyList<OrderChange>> AsTradedAsync(DateOnly night, IReadOnlyList<OrderChange> changes)
    {
        if (!changes.Any(change => change.List == OrderChanges.Sold))
        {
            return changes;
        }

        var stored = new List<OrderStatus>();

        await using (var connection = Open())
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SoldStates;
            command.Parameters.AddWithValue("$sold", OrderStatus.Sold);
            command.Parameters.AddWithValue("$night", Stamp(night));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                stored.Add(new OrderStatus(reader.GetString(0), reader.GetString(1), reader.GetString(2), DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture), OrderStatus.Sold)
                {
                    Family = reader.IsDBNull(4) ? null : reader.GetString(4),
                    BoughtOn = DateOnly.ParseExact(reader.GetString(5), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Paid = EquityBrief.Data.Money.FromStorage(reader.GetString(6)),
                    Shares = reader.IsDBNull(7) ? null : reader.GetInt64(7),
                    On = night,
                    SoldAt = EquityBrief.Data.Money.FromStorage(reader.GetString(8)),
                    Reason = reader.IsDBNull(9) ? null : reader.GetString(9),
                    Money = reader.IsDBNull(10) ? null : reader.GetString(10),
                });
            }
        }

        var now = await AsTradedAsync(stored);

        return
        [
            .. changes.Select(change => change.List != OrderChanges.Sold ? change : stored.Zip(now)
                .Where(pair => (pair.First.Index, pair.First.Who, pair.First.Ticker) == (change.Index, change.Who, change.Ticker))
                .Aggregate(change, (line, pair) => TradedSales.Line(line, pair.First, pair.Second))),
        ];
    }
}
