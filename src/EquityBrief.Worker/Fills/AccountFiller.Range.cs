using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// The orders of Quality at a fair price and of Fundamentals whose stock opened outside the price range they state. Each rule's own
// step buys at the next open whatever it is, and its record stays as that step wrote it; this part works what the order says instead:
// at the most it pays, on its first morning or its second, or nothing. Every rule of the two is worked, the ones running and their
// versions alike, so each is compared with the rest at one price, and every page reads the rows over those records.
// see: Quality at a fair price and Fundamentals buy only in the range their pages state
public sealed partial class AccountFiller
{
    // What the store holds of them, and each row it does not hold yet.
    async Task<(IReadOnlyList<HeldFill> Stored, IReadOnlyList<HeldFill> Due)> RangedAsync(SqliteConnection connection, DateOnly night, bool again, CancellationToken cancellation)
    {
        var stored = await new PaperReads(databaseFile).RangeFillsAsync();
        var records = new PaperReads(databaseFile) { WithoutTheNewsCheck = true, RangeFills = [] };
        var register = await records.RegisteredCandidatesAsync();
        var newest = stored.GroupBy(row => row.Key).ToDictionary(group => group.Key, group => group.Last());
        var typical = new Dictionary<(string Ticker, DateOnly Night), double?>();
        var due = new List<HeldFill>();

        // A quick read off the figures its record stored, so no bars are walked for an order bought inside its range.
        async Task<bool> OutsideAsync(PaperRow row)
        {
            if (!typical.TryGetValue((row.Ticker, row.Bought), out var day))
            {
                var read = await ReadingsAsync(connection, IndicatorSeries.Atr14, [("$ticker", row.Ticker), ("$days", System.Text.Json.JsonSerializer.Serialize(new[] { Stamp(row.Bought) }))], cancellation);

                typical[(row.Ticker, row.Bought)] = day = read.TryGetValue(row.Bought, out var value) ? value : null;
            }

            return day is { } move && BookRanges.Of(Statistic.FromPrice(row.Entry), move) is { } range && Statistic.FromPrice(row.Fill!.Value) is var paid && (paid > range.Ceiling || paid < range.Floor);
        }

        foreach (var index in WalkForwardTester.Indices)
        {
            foreach (var row in (await records.PaperRowsAsync(index)).Where(row => row is { FilledOn: not null, Fill: not null, Family: QualityRule.Name or ImprovingRule.Name } && BookRanges.RangedFamily(row.Family, row.Bought)))
            {
                var last = newest.GetValueOrDefault((index, row.Account, row.Ticker, row.Bought));

                if ((!again && Stands(last)) || (last is null && !await OutsideAsync(row)))
                {
                    continue;
                }

                var bars = await PlanTrades.BarsAsync(connection, null, row.Ticker, night, cancellation);
                var book = await BookOf(connection, index, row, bars, night, register, cancellation);
                var walked = PlanBars.Of(bars);

                if (last is null && !HeldOrders.OpenedOutside(book, walked))
                {
                    continue;
                }

                if (HeldOrders.InItsRange(book, row is { Ended: { } ended, Reason: { } why } && !SoldByPrice(why) ? ended : null, walked) is { } stand
                    && RowOf(index, row.Account, row.Family, row.Ticker, row.Bought, night, stand) is var now
                    && (last is null || last with { Night = night } != now))
                {
                    due.Add(now);
                }
            }
        }

        return (stored, due);
    }

    static async Task KeepRangedAsync(SqliteConnection connection, SqliteTransaction transaction, string runId, string writtenAt, IReadOnlyList<HeldFill> due, CancellationToken cancellation)
    {
        foreach (var row in due)
        {
            await ExecuteAsync(connection, transaction, InsertRange,
            [
                ("$run_id", runId), ("$night", Stamp(row.Night)), ("$index", row.Index), ("$owner", row.Owner), ("$family", row.Family), ("$ticker", row.Ticker),
                ("$session", Stamp(row.Listed)), ("$state", row.State), ("$filled_on", Stored(row.FilledOn)), ("$fill", Stored(row.Fill)), ("$stop", Stored(row.Stop)),
                ("$take_profit", Stored(row.TakeProfit)), ("$take_profit_from", (object?)row.TakeProfitFrom ?? DBNull.Value), ("$takes_half", row.TakesHalf ? 1 : 0),
                ("$half_sold_on", Stored(row.HalfSoldOn)), ("$ended_on", Stored(row.EndedOn)), ("$sale", Stored(row.Sale)), ("$result", (object?)row.Result ?? DBNull.Value),
                ("$reason", (object?)row.Reason ?? DBNull.Value), ("$written_at", writtenAt),
            ], cancellation);
        }
    }
}
