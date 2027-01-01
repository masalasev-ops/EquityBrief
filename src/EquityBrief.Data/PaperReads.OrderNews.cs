using System.Globalization;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;

namespace EquityBrief.Data;

// Every order's news on a trading day as the reads before a buy stored it, the one read of it every page and message has.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed partial class PaperReads
{
    // The answers the scheduled reads of a day gave, the newest of each last; one asked for by hand or tried on a past trade is
    // none of them.
    const string DaysAnswers = @"
        SELECT index_code, who, ticker, listed, slot, detail FROM order_news
        WHERE session_date = $day AND slot NOT IN ('hand', 'trade') ORDER BY rowid;";

    // The check that first read each order's price reached on the day, with its quote's own time.
    const string FirstReached = @"
        SELECT index_code, who, ticker, listed, slot, quoted_at FROM reach_check
        WHERE session_date = $day AND kind = 'buy' AND state = 'reached' AND quoted_at IS NOT NULL ORDER BY slot, run_id;";

    // The orders a morning read that buy at the open, whose day is over before any check of it.
    const string AtTheOpen = @"
        SELECT index_code, who, ticker, listed, slot, '' FROM order_news
        WHERE session_date = $day AND slot = '08:30' AND stops = 1 AND price IS NULL;";

    // The orders a morning read on the last day they could buy.
    const string OnTheirLastDay = @"
        SELECT index_code, who, ticker, listed, slot, '' FROM order_news
        WHERE session_date = $day AND slot = '08:30' AND last_day <= session_date;";

    // A trading day's news of every order as it stands at an instant: read that morning, still to be read, or not read. Before the
    // first morning whose read stops a buy it says a read is to come only where the scheduler holds a start for one.
    public async Task<OrderNewsBook> OrderNewsOnAsync(DateOnly day, DateTimeOffset now, bool startSet)
    {
        await using var connection = Open();
        await using var first = connection.CreateCommand();

        first.CommandText = FirstBinding;
        first.Parameters.AddWithValue("$slot", OrderNewsDays.MorningSlot);

        var binds = await first.ExecuteScalarAsync() is string from && Day(from) <= day;
        var toCome = (binds || startSet) && OrderNewsDays.StillToRead(day, now);

        if (!binds)
        {
            return toCome ? new OrderNewsBook(day, false, true, new Dictionary<(string, string, string, DateOnly), OrderDayNews>()) : OrderNewsBook.None(day);
        }

        var answers = new Dictionary<(string Index, string Who, string Ticker, DateOnly Listed), OrderDayNews>();
        var wrong = await WrongStories.ReadAsync(connection);
        var next = NextCheck(day, now);

        await foreach (var (order, slot, detail) in DaysRowsAsync(connection, DaysAnswers, day))
        {
            var read = answers.GetValueOrDefault(order) ?? new OrderDayNews(null) { NextCheck = next };
            var answer = OrderMorning.FromJson(detail);

            // A story marked since is told as marked on every order an answer of the day told of it for, one worked again without it too.
            // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
            if (wrong.Of(order.Ticker) is { Count: > 0 } marked)
            {
                var told = answer.Told.Select(story => story.Key).Concat(read.Marked.Select(story => story.Key)).ToHashSet(StringComparer.Ordinal);

                read = read with { Marked = [.. marked.Where(story => told.Contains(story.Key))] };
            }

            answers[order] = slot == OrderNewsDays.MorningSlot ? read with { Morning = answer } : read with { Later = answer };
        }

        await foreach (var (order, _, _) in DaysRowsAsync(connection, AtTheOpen, day))
        {
            answers[order] = answers[order] with { NextCheck = null };
        }

        if (answers.Values.Any(read => read.Marked.Count > 0))
        {
            await foreach (var (order, _, _) in DaysRowsAsync(connection, OnTheirLastDay, day))
            {
                answers[order] = answers[order] with { LastDay = true };
            }
        }

        await foreach (var (order, slot, at) in DaysRowsAsync(connection, FirstReached, day))
        {
            if (answers.TryGetValue(order, out var read) && read.Seen is null)
            {
                answers[order] = read with { Seen = new PriceSeen(ReachChecks.SlotOf(slot), DateTimeOffset.Parse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)) };
            }
        }

        return new OrderNewsBook(day, true, toCome, answers);
    }

    // The next of a day's checks that can still free an order, none once the last one before the close has run.
    static TimeOnly? NextCheck(DateOnly day, DateTimeOffset now)
    {
        var zone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

        return ReachChecks.Slots.Where(slot => slot != ReachChecks.Confirmation && OrderNewsDays.At(day, slot, zone) > now).Select(slot => (TimeOnly?)slot).FirstOrDefault();
    }

    static async IAsyncEnumerable<((string Index, string Who, string Ticker, DateOnly Listed) Order, string Slot, string Said)> DaysRowsAsync(Microsoft.Data.Sqlite.SqliteConnection connection, string sql, DateOnly day)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.Parameters.AddWithValue("$day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            yield return ((reader.GetString(0), reader.GetString(1), reader.GetString(2), Day(reader.GetString(3))), reader.GetString(4), reader.GetString(5));
        }
    }
}
