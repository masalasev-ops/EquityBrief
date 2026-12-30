using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;

namespace EquityBrief.Data;

// What each account did with an order the news kept from buying on a morning its strategy's own record bought it, laid over that
// record in the two reads every account is worked from, so each page, order, list and check draws the account and none asks for its
// fills another way.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public sealed partial class PaperReads
{
    // Whether the strategies' own records are asked for, the accounts as they would stand with no read before a buy.
    // see: Each strategy runs on paper without the news check beside its account
    public bool WithoutTheNewsCheck { get; init; }

    const string HeldFills = @"
        SELECT index_code, owner, family, ticker, session_date, night, state, first_held, last_held, placed_on, placed_close,
               filled_on, fill, stop, take_profit, takes_half, half_sold_on, ended_on, sale, result, reason, take_profit_from, lost_to, parts, fired_on, half_fired_on, half_sale
        FROM account_fill WHERE lost_to IS NULL ORDER BY rowid;";

    const string LostPicks = @"
        SELECT index_code, owner, family, ticker, session_date, night, state, first_held, last_held, placed_on, placed_close,
               filled_on, fill, stop, take_profit, takes_half, half_sold_on, ended_on, sale, result, reason, take_profit_from, lost_to, parts, fired_on, half_fired_on, half_sale
        FROM account_fill WHERE lost_to IS NOT NULL ORDER BY rowid;";

    // Every row the account step stored of an account's own orders, in the order written.
    public Task<IReadOnlyList<HeldFill>> HeldFillsAsync() => FillsAsync(HeldFills);

    // Every row it stored of a pick a stopped buy cost an account, which no account made and none is worked from.
    // see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
    public Task<IReadOnlyList<HeldFill>> LostPicksAsync() => FillsAsync(LostPicks);

    async Task<IReadOnlyList<HeldFill>> FillsAsync(string sql)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        var rows = new List<HeldFill>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new HeldFill(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), Day(reader.GetString(4)), Day(reader.GetString(5)), reader.GetString(6), Day(reader.GetString(7)), Day(reader.GetString(8)))
            {
                PlacedOn = DayAt(reader, 9),
                PlacedClose = PriceAt(reader, 10),
                FilledOn = DayAt(reader, 11),
                Fill = PriceAt(reader, 12),
                Stop = PriceAt(reader, 13),
                TakeProfit = PriceAt(reader, 14),
                TakesHalf = reader.GetInt32(15) == 1,
                HalfSoldOn = DayAt(reader, 16),
                EndedOn = DayAt(reader, 17),
                Sale = PriceAt(reader, 18),
                Result = Optional(reader, 19),
                Reason = TextAt(reader, 20),
                TakeProfitFrom = TextAt(reader, 21),
                LostTo = DayAt(reader, 22),
                Parts = TextAt(reader, 23),
                FiredOn = DayAt(reader, 24),
                HalfFiredOn = DayAt(reader, 25),
                HalfSale = PriceAt(reader, 26),
            });
        }

        return rows;
    }

    // Each order the news kept its account from as the account holds it on a night: the row the account step stored, and still
    // waiting where that step has not worked it yet, so a step that is late or failed never draws a buy the account did not make.
    sealed class HeldOn(IReadOnlyDictionary<(string Index, string Owner, string Ticker, DateOnly Listed), HeldFill> stored, HeldMornings mornings)
    {
        public IEnumerable<HeldFill> Stored => stored.Values;

        public HeldFill? Of(string index, string owner, string family, string ticker, DateOnly listed, DateOnly? bought) =>
            stored.GetValueOrDefault((index, owner, ticker, listed))
            ?? (bought is { } on && mornings.Of(index, family, ticker).Holds(on)
                ? new HeldFill(index, owner, family, ticker, listed, on, HeldFill.Waiting, on, on) { HeldBy = on }
                : null);

        public PlannedTradeRow Over(PlannedTradeRow row) =>
            row.Live && Of(row.Index, row.Owner, row.Family, row.Ticker, row.Listed, row.FilledOn) is { } own ? own.Over(row) : row;

        public PaperRow Over(string index, PaperRow row) =>
            PaperBooks.IsTheAccounts(index, row) && Of(index, row.Account, row.Family, row.Ticker, row.Bought, row.FilledOn) is { } own ? own.Over(row) : row;
    }

    sealed record HeldRead(IReadOnlyList<HeldFill> Stored, HeldMornings? Mornings);

    // None where the strategies' own records are asked for, and until a morning's read stops a buy.
    async Task<HeldOn?> HeldOnAsync(DateOnly night) =>
        !WithoutTheNewsCheck && await OnceAsync("held by the news", ReadHeldAsync) is { Mornings: { } mornings } held
            ? new HeldOn(HeldFill.On(held.Stored, night), mornings)
            : null;

    async Task<HeldRead> ReadHeldAsync() =>
        await HeldMorningsAsync() is { } mornings ? new HeldRead(await HeldFillsAsync(), mornings) : new HeldRead([], null);

    // Each morning's answer that stops a buy where it is not clear, for a strategy's order on a stock, a morning read twice at its
    // newest answer last. The picker's orders, which it stops never, name no family.
    const string BindingAnswers = @"
        SELECT session_date, index_code, family, ticker, state, reasons FROM order_news
        WHERE slot = $slot AND binds = 1 AND family IS NOT NULL ORDER BY rowid;";

    const string FirstBinding = "SELECT MIN(session_date) FROM order_news WHERE slot = $slot AND binds = 1;";

    // The mornings each strategy's order on a stock was clear to buy, from the first morning whose read stops a buy; none while no
    // morning's does.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public async Task<HeldMornings?> HeldMorningsAsync()
    {
        await using var connection = Open();
        await using var first = connection.CreateCommand();

        first.CommandText = FirstBinding;
        first.Parameters.AddWithValue("$slot", OrderNewsDays.MorningSlot);

        if (await first.ExecuteScalarAsync() is not string from)
        {
            return null;
        }

        await using var command = connection.CreateCommand();

        command.CommandText = BindingAnswers;
        command.Parameters.AddWithValue("$slot", OrderNewsDays.MorningSlot);

        var answers = new Dictionary<(string Index, string Family, string Ticker), Dictionary<DateOnly, (bool Clear, bool ByItsIndustry)>>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var key = (reader.GetString(1), reader.GetString(2), reader.GetString(3));

            if (!answers.TryGetValue(key, out var mornings))
            {
                answers[key] = mornings = [];
            }

            mornings[Day(reader.GetString(0))] = (reader.GetString(4) == OrderMorning.ClearState, reader.GetString(5) == OrderMorning.BadIndustryReason);
        }

        return new HeldMornings(Day(from), Days(morning => morning.Clear)) { ByItsIndustry = Days(morning => morning.ByItsIndustry) };

        IReadOnlyDictionary<(string Index, string Family, string Ticker), IReadOnlySet<DateOnly>> Days(Func<(bool Clear, bool ByItsIndustry), bool> which) =>
            answers.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<DateOnly>)pair.Value.Where(morning => which(morning.Value)).Select(morning => morning.Key).ToHashSet());
    }
}
