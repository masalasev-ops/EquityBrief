using System.Collections.Concurrent;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// The one read every page draws an order's or a trade's state from: every account on an index as of a day, worked by the
// core's one function over the one reader the night's order changes read, each order and trade answered as waiting, bought,
// not bought, sold or not recorded yet. A day is recorded once the night's order changes have written it or a later night,
// so a page read while the night runs says not recorded yet and never not bought. The accounts are worked once for a day
// until the store's file is next written, every page and request sharing that one answer.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public sealed partial class ReadApi
{
    // The answers kept, by index, day, the account settings and the store's last write; a handful, the newest kept.
    const int StatusesKept = 12;

    static readonly ConcurrentDictionary<(string File, string Index, DateOnly Day, AccountSettings Settings, DateTime Written), Lazy<Task<OrderStatusBook>>> Statuses = new();

    public Task<OrderStatusBook> OrderStatusesAsync(string index, DateOnly day, AccountSettings settings)
    {
        var key = (databaseFile, index, day, settings, File.GetLastWriteTimeUtc(databaseFile));
        var kept = Statuses.GetOrAdd(key, _ => new Lazy<Task<OrderStatusBook>>(() => WorkStatusesAsync(index, day, settings)));

        foreach (var stale in Statuses.Keys.Where(other => other.File == databaseFile && other.Written < key.Item5).ToArray())
        {
            Statuses.TryRemove(stale, out _);
        }

        foreach (var oldest in Statuses.Keys.Where(other => other != key).OrderBy(other => other.Written).Take(Math.Max(0, Statuses.Count - StatusesKept)).ToArray())
        {
            Statuses.TryRemove(oldest, out _);
        }

        var worked = kept.Value;

        // An answer that failed is not kept, so the next read works it again.
        _ = worked.ContinueWith(_ => Statuses.TryRemove(key, out var _), CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        return worked;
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
