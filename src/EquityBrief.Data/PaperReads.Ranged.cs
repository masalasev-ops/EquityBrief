using EquityBrief.Core.Paper;

namespace EquityBrief.Data;

// What each account of Quality at a fair price and of Fundamentals did with an order whose stock opened outside the price range the
// order states, and each account of Fundamentals with a trade a close sold in its rule's own record, laid over that record in every
// read an account is worked from, before anything the news did to it. That record buys at the open whatever it is and sells at the
// close that decides it, so a row stands only where the two differ.
// see: Quality at a fair price and Fundamentals buy only in the range their pages state
// see: Fundamentals sells at the next open after the close that decides it
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public sealed partial class PaperReads
{
    // The rows to lay in place of the stored ones: those the accounts' own step has worked and not stored yet, and none at all where
    // the rules' records are asked for as their steps wrote them.
    public IReadOnlyList<HeldFill>? RangeFills { get; init; }

    const string StoredRangeFills = @"
        SELECT index_code, owner, family, ticker, session_date, night, state, filled_on, fill, stop, take_profit, takes_half, half_sold_on, ended_on, sale, result, reason, take_profit_from,
               fired_on, half_fired_on, half_sale, edge
        FROM range_fill ORDER BY rowid;";

    // Every row the account step stored of them, in the order written.
    public Task<IReadOnlyList<HeldFill>> RangeFillsAsync() => RowsOfAsync(
        StoredRangeFills,
        reader => new HeldFill(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), Day(reader.GetString(4)), Day(reader.GetString(5)), reader.GetString(6), HeldFill.NeverHeld, HeldFill.NeverHeld)
        {
            FilledOn = DayAt(reader, 7),
            Fill = PriceAt(reader, 8),
            Stop = PriceAt(reader, 9),
            TakeProfit = PriceAt(reader, 10),
            TakesHalf = reader.GetInt32(11) == 1,
            HalfSoldOn = DayAt(reader, 12),
            EndedOn = DayAt(reader, 13),
            Sale = PriceAt(reader, 14),
            Result = Optional(reader, 15),
            Reason = TextAt(reader, 16),
            TakeProfitFrom = TextAt(reader, 17),
            FiredOn = DayAt(reader, 18),
            HalfFiredOn = DayAt(reader, 19),
            HalfSale = PriceAt(reader, 20),
            Edge = Optional(reader, 21),
        });

    // Each such order as its account holds it on a night, by its index, its rule, its stock and the night that chose it.
    async Task<IReadOnlyDictionary<(string Index, string Owner, string Ticker, DateOnly Listed), HeldFill>> RangedOnAsync(DateOnly night) =>
        HeldFill.On(RangeFills ?? await OnceAsync("bought in their range", RangeFillsAsync), night);
}
