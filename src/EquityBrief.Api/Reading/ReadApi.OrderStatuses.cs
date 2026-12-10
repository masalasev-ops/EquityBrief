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

    async Task<OrderStatusBook> WorkStatusesAsync(string index, DateOnly day, AccountSettings settings)
    {
        var reads = Paper;
        var (first, newest) = await reads.WrittenNightsAsync();
        var recorded = OrderStatuses.Recorded(day, first, newest);
        var (orders, _) = await AccountOrderWork.IndexAsync(reads, index, day, settings);

        return new OrderStatusBook(day, recorded, OrderStatuses.Of(orders, day, recorded));
    }
}
