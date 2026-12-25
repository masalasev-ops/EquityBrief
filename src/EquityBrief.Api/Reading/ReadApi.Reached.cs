using System.Globalization;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// A check of the session that asked about fewer stocks than it watches, in the words the Run page says it.
public sealed record ShortCheck(DateOnly Day, TimeOnly Slot, string Words);

// What Reached today reads: the day shown, the current day unless one is chosen, the current day being the newest the checks
// read, so a day's rows stay until the next trading day's first check; every check of that day on one index, each order and
// trade by what it watched, who placed it, its stock and its night; the check that first saw a buy price or a take-profit
// reached with the low or high that reached it, a stop below by the newest check that read it so, and the rest of the newest
// check as not reached; each order's news that day, a buy it held back drawn apart; the newest night the store holds, and once it
// has written the day what that night's order changes recorded for each row; and the trading days the picker offers, the copy's
// the current day and the 20 before it.
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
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

    const string ChecksAsked = @"
        SELECT session_date, slot, COUNT(DISTINCT ticker), COUNT(DISTINCT CASE WHEN asked = 1 THEN ticker END) FROM reach_check
        WHERE session_date = (SELECT MAX(session_date) FROM reach_check)
        GROUP BY session_date, slot, run_id
        ORDER BY slot, run_id;";

    // Each check of the newest day any check read that asked about fewer stocks than it watches, which the Run page says.
    // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
    public async Task<IReadOnlyList<ShortCheck>> ShortChecksAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ChecksAsked;

        var rows = new List<ShortCheck>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var day = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (ReachChecks.ShortWords(day, reader.GetInt32(2), reader.GetInt32(3)) is { } words)
            {
                rows.Add(new ShortCheck(day,ReachChecks.SlotOf(reader.GetString(1)), words));
            }
        }

        return rows;
    }

    // How many trading days before the current day the read-only copy holds.
    public const int CopyDays = 20;

    // The open trades the newest checked day's checks read past their take-profit or under their stop, until the night has
    // written that day: each by the check that first saw it, with the high or the price it read and the close the 4:30 pm check
    // read after the close, which a stock's page and Accounts state beside the trade until the night records what the close
    // decided; none once the night has written the day, the account's own record then saying it.
    // see: A take-profit or stop a check saw is stated on the stock's page and on Accounts as on Reached today until the night records it
    public async Task<IReadOnlyList<ReachedRowView>> ExitsReachedAsync(string? ticker = null)
    {
        await using var connection = Open();
        static DateOnly? Stored(object? value) => value is string stored ? DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;

        DateOnly? day;
        DateOnly? newest;

        await using (var span = connection.CreateCommand())
        {
            span.CommandText = "SELECT MAX(session_date) FROM reach_check;";
            day = Stored(await span.ExecuteScalarAsync());
        }

        await using (var bars = connection.CreateCommand())
        {
            bars.CommandText = "SELECT MAX(session_date) FROM bar;";
            newest = Stored(await bars.ExecuteScalarAsync());
        }

        if (day is not { } checkedDay || (newest is { } written && written >= checkedDay))
        {
            return [];
        }

        await using var command = connection.CreateCommand();

        command.CommandText = @"
            SELECT r.slot, r.kind, r.who, r.ticker, r.listed, r.held_since, r.price, r.high, r.last, r.state
            FROM reach_check r
            WHERE r.session_date = $day AND r.kind IN ('take-profit', 'stop') AND r.held_since IS NOT NULL" + (ticker is null ? string.Empty : " AND r.ticker = $ticker") + @"
            ORDER BY r.slot, r.run_id;";
        command.Parameters.AddWithValue("$day", Stamp(checkedDay));

        if (ticker is not null)
        {
            command.Parameters.AddWithValue("$ticker", ticker);
        }

        var rows = new List<(TimeOnly Slot, string Kind, string Who, string Ticker, DateOnly Listed, DateOnly Held, decimal Price, decimal? High, decimal? Last, string State)>();

        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                rows.Add((
                    ReachChecks.SlotOf(reader.GetString(0)),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    DateOnly.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    DateOnly.ParseExact(reader.GetString(5), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    EquityBrief.Data.Money.FromStorage(reader.GetString(6)),
                    reader.IsDBNull(7) ? null : EquityBrief.Data.Money.FromStorage(reader.GetString(7)),
                    reader.IsDBNull(8) ? null : EquityBrief.Data.Money.FromStorage(reader.GetString(8)),
                    reader.GetString(9)));
            }
        }

        return
        [
            .. rows
                .Where(row => (row.Kind == ReachChecks.TakeProfit && row.State == ReachChecks.Reached) || (row.Kind == ReachChecks.Stop && row.State == ReachChecks.Below))
                .GroupBy(row => (row.Kind, row.Who, row.Ticker, row.Listed))
                .Select(group => group.First())
                .Select(row => new ReachedRowView(row.Kind, row.Who, row.Ticker, null, row.Listed, row.Held, row.Price, row.Kind == ReachChecks.TakeProfit ? row.High : row.Last, row.Slot, false)
                {
                    Close = rows.LastOrDefault(check => check.Slot == ReachChecks.Confirmation && check.Kind == row.Kind && check.Who == row.Who && check.Ticker == row.Ticker && check.Listed == row.Listed).Last,
                    Day = checkedDay,
                }),
        ];
    }

    public async Task<ReachedView> ReachedAsync(string index, DateTimeOffset now, TimeZoneInfo zone, DateOnly? chosen = null, int? daysBefore = null, EquityBrief.Core.Cards.AccountSettings? settings = null)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var next = ReachChecks.NextAfter(now, zone);
        DateOnly? newest = null;
        DateOnly? first = null;
        DateOnly? checkedLast = null;
        var rows = new List<(string Run, TimeOnly Slot, string Kind, string Who, string Ticker, DateOnly Listed, DateOnly? Held, decimal Price, decimal? Low, decimal? High, decimal? Last, string State, string? Company, decimal? Open, decimal? Floor)>();
        var dayBar = new Dictionary<string, (decimal Open, decimal Low, decimal High, decimal Close)>(StringComparer.Ordinal);
        DateOnly day;

        await using (var connection = Open())
        {
            static DateOnly? Stored(object? value) => value is string stored ? DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;

            // The newest session the night stored bars for: once it has written the day, the page reads what it recorded.
            await using (var bars = connection.CreateCommand())
            {
                bars.CommandText = "SELECT MAX(session_date) FROM bar;";
                newest = Stored(await bars.ExecuteScalarAsync());
            }

            // The first and the newest day any check read: the current day is the newest, until the next trading day's
            // first check reads.
            await using (var span = connection.CreateCommand())
            {
                span.CommandText = "SELECT MIN(session_date), MAX(session_date) FROM reach_check;";

                await using var read = await span.ExecuteReaderAsync();

                if (await read.ReadAsync())
                {
                    first = read.IsDBNull(0) ? null : Stored(read.GetString(0));
                    checkedLast = read.IsDBNull(1) ? null : Stored(read.GetString(1));
                }
            }

            day = chosen ?? checkedLast ?? today;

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

            // Once the night has written the day the day's bar is the record, so each row's open and its day's low and high are
            // read from it.
            // see: Once the night has written the day every figure Reached today draws for a row is read from the day's bar and the night's fill
            if (newest is { } barred && barred >= day && rows.Count > 0)
            {
                await using var dayBars = connection.CreateCommand();

                dayBars.CommandText = "SELECT ticker, open, low, high, close, raw_close FROM bar WHERE session_date = $day;";
                dayBars.Parameters.AddWithValue("$day", Stamp(day));

                await using var read = await dayBars.ExecuteReaderAsync();

                // The day's prices as they traded that day, the stored bar times its close as traded over its close as stored,
                // so a dividend after the day moves none of them.
                // see: The pages and the fill checks compare an order's level with the session's prices as they traded, as the night's walk does
                while (await read.ReadAsync())
                {
                    var close = EquityBrief.Data.Money.FromStorage(read.GetString(4));
                    var raw = read.IsDBNull(5) ? 0m : EquityBrief.Data.Money.FromStorage(read.GetString(5));
                    var traded = raw > 0 && close > 0 ? raw / close : 1m;

                    dayBar[read.GetString(0)] = (
                        Math.Round(EquityBrief.Data.Money.FromStorage(read.GetString(1)) * traded, 4),
                        Math.Round(EquityBrief.Data.Money.FromStorage(read.GetString(2)) * traded, 4),
                        Math.Round(EquityBrief.Data.Money.FromStorage(read.GetString(3)) * traded, 4),
                        raw > 0 && close > 0 ? raw : close);
                }
            }
        }

        var session = ExchangeClosures.IsSession(day);
        var current = checkedLast ?? today;
        var days = PickerDays(current, first, daysBefore);
        var recorded = newest is { } stored && stored >= day;

        if (rows.Count == 0)
        {
            return new ReachedView(day, session, newest, null, next, 0, 0, [], [], [], []) { Today = today, Current = day == current, First = first, Days = days };
        }

        // Once the day's bars are stored, what the account recorded for each row, read from the one read of each order's state:
        // not recorded yet until the night's order changes have written the day.
        // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
        var statuses = recorded ? await OrderStatusesAsync(index, day, settings ?? EquityBrief.Core.Cards.AccountSettings.Example) : null;

        // Until then, each open trade's shares and money as the newest night the account recorded left it.
        // see: Each rule's account states its cash in its header, and Reached today states an open trade's shares before the night writes the day
        var before = !recorded && newest is { } recordedLast && rows.Any(row => row.Held is not null) ? await OrderStatusesAsync(index, recordedLast, settings ?? EquityBrief.Core.Cards.AccountSettings.Example) : null;

        // Each order's news as the day's reads before the open and at its checks found it.
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        var news = await OrderNewsOnAsync(day, now);
        var lastRun = rows[^1].Run;
        var newestRows = rows.Where(row => row.Run == lastRun).ToArray();
        var buys = new List<ReachedRowView>();
        var takeProfits = new List<ReachedRowView>();
        var below = new List<ReachedRowView>();
        var notYet = new List<ReachedRowView>();
        var outside = new List<ReachedRowView>();
        var heldBack = new List<ReachedRowView>();
        var reached = new HashSet<(string, string, string, DateOnly)>();

        // Each row with the open its check read, the delayed price then, what an order placed before the open paid, and once
        // the night has written the day what it recorded for the row, its open, its day's low or high and what it paid read
        // from the day's bar and the night's fill; the price at the check stays the check's own reading.
        // see: Reached today says which check saw a price reached and what an order placed before the open paid beside the price at the check
        // see: Once the night has written the day every figure Reached today draws for a row is read from the day's bar and the night's fill
        decimal? OpenOf((string Run, TimeOnly Slot, string Kind, string Who, string Ticker, DateOnly Listed, DateOnly? Held, decimal Price, decimal? Low, decimal? High, decimal? Last, string State, string? Company, decimal? Open, decimal? Floor) row) =>
            dayBar.TryGetValue(row.Ticker, out var bar) ? bar.Open : row.Open;

        ReachedRowView View((string Run, TimeOnly Slot, string Kind, string Who, string Ticker, DateOnly Listed, DateOnly? Held, decimal Price, decimal? Low, decimal? High, decimal? Last, string State, string? Company, decimal? Open, decimal? Floor) row, decimal? seen, bool opened = false)
        {
            var barred = dayBar.TryGetValue(row.Ticker, out var bar);

            // The day's close a trade sells by: the day's bar's once the night has written the day, and before that the price
            // the 4:30 pm check read after the close; none while the session is still trading.
            // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
            var close = barred ? bar.Close : rows.LastOrDefault(check => check.Slot == ReachChecks.Confirmation && check.Kind == row.Kind && check.Who == row.Who && check.Ticker == row.Ticker && check.Listed == row.Listed).Last;
            var said = row.Kind == ReachChecks.Buy ? news.Of(index, row.Who, row.Ticker, row.Listed) : null;
            var record = statuses is { } book
                ? ReachRecords.Of(row.Kind, row.State, opened, row.Price, seen, row.Slot, book.Recorded ? book.Of(row.Who, row.Ticker, row.Listed) : null, close, said is { Held: true })
                : null;
            var open = OpenOf(row);

            return new(row.Kind, row.Who, row.Ticker, row.Company, row.Listed, row.Held, row.Price, barred ? row.Kind == ReachChecks.TakeProfit ? bar.High : row.Kind == ReachChecks.Buy ? bar.Low : seen : seen, row.Slot, row.Kind == ReachChecks.Buy && !IsAccount(row.Who))
            {
                Close = close,
                Day = day,
                Floor = row.Floor,
                Open = open,
                AtCheck = row.Last,
                FilledAt = record?.Price ?? ReachChecks.FilledAt(row.Kind, row.Price, row.Floor, open),
                Recorded = record,
                Holding = row.Held is not null && before is { Recorded: true } prior && prior.Of(row.Who, row.Ticker, row.Listed) is { Kind: EquityBrief.Core.Paper.OrderStatus.Bought, Money: { } money } ? money : null,
                Account = IsAccount(row.Who),
                FromBar = barred,
                News = said,
            };
        }

        // A ranged buy that opened under its floor on its first session, by the check that first saw it: no trade, read by its
        // open and never by its day's low alone; once the night has written the day, by the day's bar's open. One the news held
        // back that morning is drawn as held, since its floor is read on the first open its account could buy at.
        foreach (var row in rows.Where(row => row.Kind == ReachChecks.Buy && ReachChecks.OpenedUnder(row.Floor, OpenOf(row))))
        {
            if (reached.Add((row.Kind, row.Who, row.Ticker, row.Listed)))
            {
                var drawn = View(row, row.Low, opened: true);

                (drawn.News is { Held: true } ? heldBack : outside).Add(drawn);
            }
        }

        // A buy price or a take-profit reached by the check that first saw it, with the low or high that reached it; a buy the
        // news held back that morning apart.
        foreach (var row in rows.Where(row => row.State == ReachChecks.Reached))
        {
            if (reached.Add((row.Kind, row.Who, row.Ticker, row.Listed)))
            {
                var drawn = View(row, row.Kind == ReachChecks.TakeProfit ? row.High : row.Low);

                (row.Kind == ReachChecks.TakeProfit ? takeProfits : drawn.News is { Held: true } ? heldBack : buys).Add(drawn);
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

        return new ReachedView(day, session, newest, rows[^1].Slot, next, orders, trades, buys, takeProfits, below, notYet)
        {
            Outside = outside,
            HeldBack = heldBack,
            Today = today,
            Current = day == current,
            First = first,
            Days = days,
        };
    }

    // The trading days the picker offers, oldest first, up to the current day: on the live page from the first of the month
    // the checks began in, the days before them reading when they began; on the read-only copy the current day and the given
    // number of trading days before it.
    public static IReadOnlyList<DateOnly> PickerDays(DateOnly current, DateOnly? first, int? daysBefore)
    {
        var days = new List<DateOnly>();
        var from = first is { } began ? new DateOnly(began.Year, began.Month, 1) : new DateOnly(current.Year, current.Month, 1);

        for (var day = current; days.Count <= (daysBefore ?? int.MaxValue) && (daysBefore is not null || day >= from); day = day.AddDays(-1))
        {
            if (ExchangeClosures.IsSession(day) || day == current)
            {
                days.Add(day);
            }
        }

        days.Reverse();

        return days;
    }

    // Every stock's typical daily move on a night as the fill step reads it, which a live book's buy reads its range from.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    public Task<IReadOnlyDictionary<string, double>> TypicalMovesAsync(DateOnly night) =>
        KeptAsync("typical-moves|" + night.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadTypicalMovesAsync(night));

    // see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
    const string TypicalMovesOn = "SELECT ticker, value FROM indicator WHERE name = $name AND session_date = $night AND value > 0 AND session_date <> '';";

    async Task<IReadOnlyDictionary<string, double>> ReadTypicalMovesAsync(DateOnly night)
    {
        var moves = new Dictionary<string, double>(StringComparer.Ordinal);
        var traded = await TradedThenAsync(night);

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TypicalMovesOn;
        command.Parameters.AddWithValue("$name", EquityBrief.Core.Indicators.IndicatorSeries.Atr14);
        command.Parameters.AddWithValue("$night", Stamp(night));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);

            moves[ticker] = traded.GetValueOrDefault(ticker, TradedThen.AsStored).Figure(reader.GetDouble(1));
        }

        return moves;
    }

    // For each open trade, the newest session from its buy whose high as traded reached its take-profit while the close as
    // traded stood under it, so its account held on; a trade with none left out. The stored bars are brought to the prices they
    // traded at on the shares of the buy, so a later dividend moves no session past the level and a split moves it exactly.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    // see: The pages and the fill checks compare an order's level with the session's prices as they traded, as the night's walk does
    public async Task<IReadOnlyDictionary<(string Ticker, DateOnly Bought, decimal Target), DateOnly>> TakeProfitsHeldOnAsync(IEnumerable<(string Ticker, DateOnly Bought, decimal Target)> trades)
    {
        var held = new Dictionary<(string Ticker, DateOnly Bought, decimal Target), DateOnly>();
        var asked = trades.Distinct().ToArray();

        if (asked.Length == 0)
        {
            return held;
        }

        await using var connection = Open();

        foreach (var trade in asked)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = "SELECT session_date, high, close, raw_close FROM bar WHERE ticker = $ticker AND session_date >= $bought ORDER BY session_date;";
            command.Parameters.AddWithValue("$ticker", trade.Ticker);
            command.Parameters.AddWithValue("$bought", Stamp(trade.Bought));

            var stored = new List<(DateOnly Session, double High, double Close, double RawClose)>();

            await using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    stored.Add((
                        DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        EquityBrief.Core.Prices.Statistic.FromPrice(EquityBrief.Data.Money.FromStorage(reader.GetString(1))),
                        EquityBrief.Core.Prices.Statistic.FromPrice(EquityBrief.Data.Money.FromStorage(reader.GetString(2))),
                        reader.IsDBNull(3) ? 0 : EquityBrief.Core.Prices.Statistic.FromPrice(EquityBrief.Data.Money.FromStorage(reader.GetString(3)))));
                }
            }

            var multipliers = EquityBrief.Core.Prices.AsTraded.Multipliers([.. stored.Select(one => (one.Close, one.RawClose))], on: 0);
            var bars = stored.Select((one, at) => (one.Session, EquityBrief.Core.Prices.Statistic.ToPrice(one.High * multipliers[at]), EquityBrief.Core.Prices.Statistic.ToPrice(one.Close * multipliers[at])));

            if (EquityBrief.Core.Paper.TakeProfitDue.NewestReached(bars, trade.Bought, trade.Target) is { } day)
            {
                held[trade] = day;
            }
        }

        return held;
    }

    // The picker's and the trained partner's orders, which have no plan view of their own on Plans.
    static bool IsAccount(string who) =>
        who.StartsWith(EquityBrief.Core.Paper.OrderChanges.Picker, StringComparison.Ordinal)
        || who.StartsWith(EquityBrief.Core.Judge.PartnerPicks.AccountName, StringComparison.Ordinal);
}
