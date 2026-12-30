using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// The orders of Quality at a fair price and of Fundamentals whose stock opened outside the price range they state, and the trades of
// Fundamentals a close sold. Each rule's own step buys at the next open whatever it is and sells at the close that decides the sale,
// and its record stays as that step wrote it; this part works what the order says instead: at the most it pays, on its first morning
// or its second, or nothing; and for Fundamentals the sale at the stock's next open. Every rule of the two is worked, the ones running
// and their versions alike, so each is compared with the rest at one price, and every page reads the rows over those records.
// see: Quality at a fair price and Fundamentals buy only in the range their pages state
// see: Fundamentals sells at the next open after the close that decides it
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

                // Whether a close has sold it, or half of it, in its rule's own record, which its account sells at the next open. One closed
                // because its version was replaced sold at an open already.
                var sold = NextOpenSales.Of(row.Family, row.Bought) && ((row.Ended is not null && !ReplacedTrades.Is(row.Reason)) || row.HalfSoldOn is not null);

                if ((!again && Stands(last)) || (last is null && !sold && !await OutsideAsync(row)))
                {
                    continue;
                }

                var bars = await PlanTrades.BarsAsync(connection, null, row.Ticker, night, cancellation);
                var book = await BookOf(connection, index, row, bars, night, register, cancellation);
                var walked = PlanBars.Of(bars);

                if (last is null && !sold && !HeldOrders.OpenedOutside(book, walked))
                {
                    continue;
                }

                if (HeldOrders.InItsRange(book, row is { Ended: { } ended, Reason: { } why } && !SoldByPrice(why) ? ended : null, walked) is { } stand
                    && RowOf(index, row.Account, row.Family, row.Ticker, row.Bought, night, stand) is var worked)
                {
                    var now = worked with { Edge = await LeadToTheOpenAsync(connection, index, row, worked, cancellation) };

                    if (last is null || last with { Night = night } != now)
                    {
                        due.Add(now);
                    }
                }
            }
        }

        return (stored, due);
    }

    // The members its rule answered on the night it chose a trade and how far each had grown by the close that decided the trade's sale,
    // beside that close and the open after it as the store holds them.
    const string MembersToTheOpen = @"
        SELECT s.ticker, s.carried,
            (SELECT e.carried FROM improving_result e WHERE e.rule = s.rule AND e.index_code = s.index_code AND e.ticker = s.ticker AND e.session_date <= $fired ORDER BY e.session_date DESC LIMIT 1),
            (SELECT b.close FROM bar b WHERE b.ticker = s.ticker AND b.session_date = $fired),
            (SELECT b.open FROM bar b WHERE b.ticker = s.ticker AND b.session_date = $sold)
        FROM improving_result s WHERE s.rule = $rule AND s.index_code = $index AND s.session_date = $session;";

    // What a trade sold at the next open made beside the index's other stocks bought and sold the same way: its rule's own lead to the
    // close that decided the sale, moved by what the open changed of its result and of theirs, a stock with no open that day read at that
    // close. None where that record sold it at no such close, or compared it with none.
    static async Task<double?> LeadToTheOpenAsync(SqliteConnection connection, string index, PaperRow own, HeldFill now, CancellationToken cancellation)
    {
        if (now is not { State: HeldFill.Sold, FiredOn: { } fired, EndedOn: { } sold, Result: { } made } || own is not { Edge: { } lead, Result: { } before } || own.FilledOn != now.FilledOn || own.Ended != fired)
        {
            return null;
        }

        var moves = new List<double>();
        var asked = new (string Name, object Value)[] { ("$rule", own.Account), ("$index", index), ("$session", Stamp(own.Bought)), ("$fired", Stamp(fired)), ("$sold", Stamp(sold)) };

        await foreach (var row in RowsAsync(connection, MembersToTheOpen, asked, cancellation))
        {
            if (row.GetDouble(1) is > 0 and var start && !row.IsDBNull(2))
            {
                var opened = sold > fired && !row.IsDBNull(3) && !row.IsDBNull(4) && Money.FromStorage(row.GetString(3)) is > 0m and var close ? Statistic.FromRatio(Money.FromStorage(row.GetString(4)) / close) : 1.0;

                moves.Add(row.GetDouble(2) / start * (opened - 1.0));
            }
        }

        return lead + (made - before) - (moves.Count > 0 ? moves.Average() : 0.0);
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
                ("$fired_on", Stored(row.FiredOn)), ("$half_fired_on", Stored(row.HalfFiredOn)), ("$half_sale", Stored(row.HalfSale)), ("$edge", (object?)row.Edge ?? DBNull.Value),
            ], cancellation);
        }
    }
}
