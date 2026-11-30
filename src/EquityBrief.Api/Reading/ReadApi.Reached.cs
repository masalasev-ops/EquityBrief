using System.Globalization;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// What Reached today reads: every check of the New York day on one index, each order and trade by what it watched, who placed
// it, its stock and its night; the check that first saw a buy price or a take-profit reached with the low or high that reached
// it, a stop below by the newest check that read it so, and the rest of the newest check as not reached; with the newest
// night the store holds, which takes the day's rows off the page once it has written the day.
// see: Reached today lists each order and trade the day's checks saw reach its price with its light until the night writes the day
public sealed partial class ReadApi
{
    const string ReachRows = @"
        SELECT r.run_id, r.slot, r.kind, r.who, r.ticker, r.listed, r.held_since, r.price, r.low, r.high, r.last, r.state,
               COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = r.ticker),
                        (SELECT m.name FROM membership m WHERE m.ticker = r.ticker AND m.name IS NOT NULL ORDER BY m.joined DESC LIMIT 1)),
               r.open, r.floor_price
        FROM reach_check r
        WHERE r.session_date = $day AND r.index_code = $index
        ORDER BY r.slot, r.run_id;";

    public async Task<ReachedView> ReachedAsync(string index, DateTimeOffset now, TimeZoneInfo zone)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var next = ReachChecks.NextAfter(now, zone);
        DateOnly? newest = null;
        var rows = new List<(string Run, TimeOnly Slot, string Kind, string Who, string Ticker, DateOnly Listed, DateOnly? Held, decimal Price, decimal? Low, decimal? High, decimal? Last, string State, string? Company, decimal? Open, decimal? Floor)>();

        await using (var connection = Open())
        {
            // The newest session the night stored bars for: the day's rows leave the page once the night has written the day.
            await using (var bars = connection.CreateCommand())
            {
                bars.CommandText = "SELECT MAX(session_date) FROM bar;";
                newest = await bars.ExecuteScalarAsync() is string stored ? DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
            }

            await using var command = connection.CreateCommand();

            command.CommandText = ReachRows;
            command.Parameters.AddWithValue("$day", Stamp(day));
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                decimal? Money(int at) => reader.IsDBNull(at) ? null : EquityBrief.Data.Money.FromStorage(reader.GetString(at));

                rows.Add((
                    reader.GetString(0),
                    ReachChecks.SlotOf(reader.GetString(1)),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    DateOnly.ParseExact(reader.GetString(5), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    reader.IsDBNull(6) ? null : DateOnly.ParseExact(reader.GetString(6), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    EquityBrief.Data.Money.FromStorage(reader.GetString(7)),
                    Money(8),
                    Money(9),
                    Money(10),
                    reader.GetString(11),
                    reader.IsDBNull(12) ? null : reader.GetString(12),
                    Money(13),
                    Money(14)));
            }
        }

        var session = ExchangeClosures.IsSession(day);

        if (rows.Count == 0)
        {
            return new ReachedView(day, session, newest, null, next, 0, 0, [], [], [], []);
        }

        var lastRun = rows[^1].Run;
        var newestRows = rows.Where(row => row.Run == lastRun).ToArray();
        var buys = new List<ReachedRowView>();
        var takeProfits = new List<ReachedRowView>();
        var below = new List<ReachedRowView>();
        var notYet = new List<ReachedRowView>();
        var outside = new List<ReachedRowView>();
        var reached = new HashSet<(string, string, string, DateOnly)>();

        // Each row with the open its check read, the delayed price then, and what an order placed before the open paid.
        // see: Reached today says which check saw a price reached and what an order placed before the open paid beside the price at the check
        ReachedRowView View((string Run, TimeOnly Slot, string Kind, string Who, string Ticker, DateOnly Listed, DateOnly? Held, decimal Price, decimal? Low, decimal? High, decimal? Last, string State, string? Company, decimal? Open, decimal? Floor) row, decimal? seen) =>
            new(row.Kind, row.Who, row.Ticker, row.Company, row.Listed, row.Held, row.Price, seen, row.Slot, row.Kind == ReachChecks.Buy && !IsAccount(row.Who))
            {
                Floor = row.Floor,
                Open = row.Open,
                AtCheck = row.Last,
                FilledAt = ReachChecks.FilledAt(row.Kind, row.Price, row.Floor, row.Open),
            };

        // A ranged buy that opened under its floor on its first session, by the check that first saw it: no trade, read by its
        // open and never by its day's low alone.
        foreach (var row in rows.Where(row => row.Kind == ReachChecks.Buy && ReachChecks.OpenedUnder(row.Floor, row.Open)))
        {
            if (reached.Add((row.Kind, row.Who, row.Ticker, row.Listed)))
            {
                outside.Add(View(row, row.Low));
            }
        }

        // A buy price or a take-profit reached by the check that first saw it, with the low or high that reached it.
        foreach (var row in rows.Where(row => row.State == ReachChecks.Reached))
        {
            if (reached.Add((row.Kind, row.Who, row.Ticker, row.Listed)))
            {
                (row.Kind == ReachChecks.TakeProfit ? takeProfits : buys).Add(View(row, row.Kind == ReachChecks.TakeProfit ? row.High : row.Low));
            }
        }

        // A stop below by the newest check, with its delayed price then; the rest of that check not reached, an order once and
        // a trade once, neither of its prices reached nor under.
        var shown = new HashSet<(string, string, DateOnly)>();

        foreach (var row in newestRows.Where(row => row.Kind == ReachChecks.Stop && row.State == ReachChecks.Below))
        {
            below.Add(View(row, row.Last));
            shown.Add((row.Who, row.Ticker, row.Listed));
        }

        foreach (var (kind, who, ticker, listed) in reached)
        {
            if (kind == ReachChecks.TakeProfit)
            {
                shown.Add((who, ticker, listed));
            }
        }

        foreach (var row in newestRows.Where(row => row.State != ReachChecks.Reached && row.State != ReachChecks.Below))
        {
            var trade = row.Kind != ReachChecks.Buy;

            if (trade ? shown.Add((row.Who, row.Ticker, row.Listed)) : !reached.Contains((row.Kind, row.Who, row.Ticker, row.Listed)))
            {
                notYet.Add(View(row, null));
            }
        }

        var orders = newestRows.Count(row => row.Kind == ReachChecks.Buy);
        var trades = newestRows.Where(row => row.Kind != ReachChecks.Buy).Select(row => (row.Who, row.Ticker, row.Listed)).Distinct().Count();

        return new ReachedView(day, session, newest, rows[^1].Slot, next, orders, trades, buys, takeProfits, below, notYet) { Outside = outside };
    }

    // Every stock's typical daily move on a night as the fill step reads it, which a live book's buy reads its range from.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    public async Task<IReadOnlyDictionary<string, double>> TypicalMovesAsync(DateOnly night)
    {
        var moves = new Dictionary<string, double>(StringComparer.Ordinal);

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT ticker, value FROM indicator WHERE name = $name AND session_date = $night AND value > 0;";
        command.Parameters.AddWithValue("$name", EquityBrief.Core.Indicators.IndicatorSeries.Atr14);
        command.Parameters.AddWithValue("$night", Stamp(night));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            moves[reader.GetString(0)] = reader.GetDouble(1);
        }

        return moves;
    }

    // The picker's and the trained partner's orders, which have no plan view of their own on Plans.
    static bool IsAccount(string who) =>
        who.StartsWith(EquityBrief.Core.Paper.OrderChanges.Picker, StringComparison.Ordinal)
        || who.StartsWith(EquityBrief.Core.Judge.PartnerPicks.AccountName, StringComparison.Ordinal);
}
