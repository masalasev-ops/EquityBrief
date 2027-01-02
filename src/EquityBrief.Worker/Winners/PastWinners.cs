using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Winners;
using EquityBrief.Data;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Winners;

// One order of a strategy's past account as the newest verdict sums stored it.
public sealed record PastRow(string Family, int Place, string Ticker, DateOnly Listed, DateOnly? Bought, DateOnly? Sold, decimal? Buy, decimal? Stop, decimal? Sale, long Shares, string Taken, string? Why);

// A month to December 2026: each strategy's orders and trades at today's settings as the newest verdict sums stored them, every one the
// strategy would have placed since January 2019 with what its account did with it, beside the prices the sums were worked over. The
// sums keep a trade's whole sale with its cost inside, so what each part sold at is read again from its stock's own prices, and what
// an order waited for is placed again from its night's. Nothing is walked and nothing is written.
// see: A month to December 2026 shows what today's settings would have done and a later one what the paper accounts did
public sealed class PastWinners(string databaseFile, Action<string> say)
{
    const string NewestSums = "SELECT run_id FROM run_log WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial') ORDER BY rowid DESC LIMIT 1;";

    const string LinesOf = @"
        SELECT family, state, last_session, end_value FROM verdict_account
        WHERE run_id = $run AND index_code = $index AND half = 'recent';";

    const string OrdersOf = @"
        SELECT family, ticker, listed, bought, sold, buy, stop, sale, share_count, taken, why, half FROM verdict_trade
        WHERE run_id = $run AND index_code = $index AND (half = 'recent' OR (half = 'live' AND family = $picker))
        ORDER BY family, ordinal;";

    // The mornings whose read stopped a stock's buys, the reasons of the first order stopped standing for the stock.
    const string HeldMornings = @"
        SELECT session_date, ticker, reasons FROM order_news
        WHERE index_code = $index AND binds = 1 AND stops = 1 AND state = 'held' AND family IS NOT NULL AND session_date >= $from AND session_date <= $to
        ORDER BY session_date, rowid;";

    // The most a round trip costs as a share of the price paid. A cost read past it, or under nothing, says the sale was not read again
    // as the sums walked it, and the strategy's middle cost stands for it.
    const decimal DearestTrip = 0.04m;

    // How far past its day's range a stored buy may lie before its stock's prices are taken to have been split since.
    const decimal OffTheDay = 0.05m;

    // The most the accounts worked again here may come out from the sums' own before the months are not written.
    public const decimal Apart = 0.01m;

    // A trade as the month reads it, and what each of its sales paid its account net of its cost, with whether it was paid before that
    // session's buys.
    sealed record Built(PastRow Row, WinnerTrade Trade, IReadOnlyList<(DateOnly On, bool AtOpen, decimal Net)> Paid);

    public async Task<IReadOnlyList<MonthWinner>> OfAsync(string index, IReadOnlyList<DateOnly> months, DateTimeOffset at, CancellationToken cancellation)
    {
        var (run, lines, rows) = await StoredAsync(index, cancellation);
        string[] missing = [.. SharedPaper.Turns.Where(family => !lines.ContainsKey(family))];

        if (run is null || missing.Length > 0)
        {
            throw new InvalidOperationException($"the newest verdict sums hold no past account on {index} of {string.Join(", ", missing.Select(StrategyNames.Of))}, so a stock it bought would read as never picked");
        }

        var through = lines.Values.Min(line => line.Through);
        DateOnly[] worked = [.. months.Where(month => month < WinnerMonths.PaperFrom && month.AddMonths(1) > WinnerMonths.First)];

        // The prices are read to the newest the store holds, so a month the sums reach only part of is known by its later sessions.
        var history = new LongHistoryReader(databaseFile);
        var laid = new Laid(await history.ReadAsync(index, await history.NewestSessionAsync(cancellation), say, cancellation));
        IReadOnlyDictionary<string, PlanCombination?> plans;

        await using (var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            plans = PlanPointTest.LivePlans(await PlanPointTest.RegisterRowsAsync(connection, null, cancellation), at, index);
        }

        var built = new Dictionary<string, IReadOnlyList<Built>>(StringComparer.Ordinal);

        foreach (var family in SharedPaper.Turns)
        {
            cancellation.ThrowIfCancellationRequested();
            built[family] = Trades(index, family, plans.GetValueOrDefault(family), [.. rows.Where(row => row.Family == family && row.Taken == "taken")], laid);

            var (ended, stated) = (Worth(built[family], laid, lines[family].Through), lines[family].Ended);

            say(FormattableString.Invariant($"{WinnersKeeper.Verb}: {StrategyNames.Of(family)} on {index}: {built[family].Count} trades, its account ends with ${ended:N0} here and ${stated:N0} in the sums"));

            if (Math.Abs(ended - stated) > stated * Apart)
            {
                throw new InvalidOperationException($"{StrategyNames.Of(family)}'s past account on {index} does not come out at what the sums stored, so its trades are not read as they were walked");
            }
        }

        var held = await HeldAsync(index, cancellation);
        var winners = new List<MonthWinner>();

        foreach (var month in worked)
        {
            if (laid.SessionsOf(month) is not { } own || own.Last > through)
            {
                say(FormattableString.Invariant($"{WinnersKeeper.Verb}: {month:MMMM yyyy} on {index} is not worked, the sums reaching {through:yyyy-MM-dd} alone"));

                continue;
            }

            // The newest month of all, where the night of its last session has not stored it.
            if (laid.After(own.Last, 1) is null && PlanOrderWords.LastDay(own.Last, 1) < month.AddMonths(1))
            {
                say(FormattableString.Invariant($"{WinnersKeeper.Verb}: {month:MMMM yyyy} on {index} is not worked, its last session not in the store"));

                continue;
            }

            var (first, last) = own;
            var stocks = laid.StocksOf(month, first, last);
            var ten = MonthWinners.Ten(month, stocks).Select(one => one.Ticker).ToHashSet(StringComparer.Ordinal);
            var orders = new List<WinnerOrder>();
            var trades = new List<WinnerTrade>();

            foreach (var family in SharedPaper.Turns)
            {
                foreach (var one in built[family].Where(one => ten.Contains(one.Trade.Ticker)))
                {
                    if (held.TryGetValue((one.Trade.Ticker, one.Trade.Bought), out var why))
                    {
                        orders.Add(Ordered(one.Row, one.Trade.Bought) with { HeldOn = one.Trade.Bought, HeldWhy = why });
                    }
                    else
                    {
                        trades.Add(one.Trade);
                    }
                }

                orders.AddRange(rows
                    .Where(row => row.Family == family && ten.Contains(row.Ticker) && row.Taken != "taken" && (row.Bought ?? row.Listed) <= last && (row.Bought ?? row.Listed.AddDays(60)) >= month)
                    .Select(row => Unbought(index, family, plans.GetValueOrDefault(family), row, built[family], laid, held))
                    .OfType<WinnerOrder>());
            }

            winners.AddRange(MonthWinners.Of(index, month, stocks, orders, trades, Picker(rows, month, last)));
        }

        return winners;
    }

    async Task<(string? Run, IReadOnlyDictionary<string, (DateOnly Through, decimal Ended)> Lines, IReadOnlyList<PastRow> Rows)> StoredAsync(string index, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var newest = connection.CreateCommand();

        newest.CommandText = NewestSums;

        if (await newest.ExecuteScalarAsync(cancellation) is not string run)
        {
            return (null, new Dictionary<string, (DateOnly, decimal)>(), []);
        }

        var lines = new Dictionary<string, (DateOnly, decimal)>(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = LinesOf;
            command.Parameters.AddWithValue("$run", run);
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (reader.GetString(1) == VerdictLine.Walked && !reader.IsDBNull(2) && !reader.IsDBNull(3))
                {
                    lines[reader.GetString(0)] = (Day(reader.GetString(2)), Money.FromStorage(reader.GetString(3)));
                }
            }
        }

        var rows = new List<PastRow>();
        var places = new Dictionary<(string Family, DateOnly Listed), int>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = OrdersOf;
            command.Parameters.AddWithValue("$run", run);
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$picker", PickerWalked.Running);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            DateOnly? On(int at) => reader.IsDBNull(at) ? null : Day(reader.GetString(at));

            decimal? Price(int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

            while (await reader.ReadAsync(cancellation))
            {
                var (family, listed) = (reader.GetString(0), Day(reader.GetString(2)));

                // A night's orders of a price strategy are bought in the order it listed them and a monthly one's in their stocks', as
                // the sums place them.
                var place = HowItSells.IsBook(family) ? 1 : places[(family, listed)] = places.GetValueOrDefault((family, listed)) + 1;

                rows.Add(new PastRow(family, place, reader.GetString(1), listed, On(3), On(4), Price(5), Price(6), Price(7), reader.GetInt64(8), reader.GetString(9), reader.IsDBNull(10) ? null : reader.GetString(10)));
            }
        }

        return (run, lines, rows);
    }

    async Task<IReadOnlyDictionary<(string Ticker, DateOnly Day), string>> HeldAsync(string index, CancellationToken cancellation)
    {
        var held = new Dictionary<(string, DateOnly), string>();

        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = HeldMornings;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$from", Text(WinnerMonths.CheckedFrom));
        command.Parameters.AddWithValue("$to", Text(WinnerMonths.PaperFrom.AddDays(-1)));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            held.TryAdd((reader.GetString(1), Day(reader.GetString(0))), reader.GetString(2));
        }

        return held;
    }

    // The day the AI stock picker's running account bought each stock it held in the month, the earliest where it bought it twice.
    static IReadOnlyDictionary<string, DateOnly> Picker(IReadOnlyList<PastRow> rows, DateOnly month, DateOnly last) =>
        rows.Where(row => row is { Family: PickerWalked.Running, Taken: "taken", Bought: { } bought } && bought <= last && (row.Sold is not { } sold || sold >= month))
            .GroupBy(row => row.Ticker, StringComparer.Ordinal)
            .ToDictionary(own => own.Key, own => own.Min(row => row.Bought!.Value), StringComparer.Ordinal);

    // Every trade an account took with what each of its sales brought in, its cost what the prices it sold at leave over the sale the
    // sums stored.
    static IReadOnlyList<Built> Trades(string index, string family, PlanCombination? plan, IReadOnlyList<PastRow> rows, Laid laid)
    {
        var built = new (Built One, decimal? Trip)[rows.Count];

        Parallel.For(0, rows.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, at => built[at] = Read(index, family, plan, rows[at], laid));

        // A trade still held has been charged no sale yet, so its strategy's middle cost stands for its own.
        decimal[] trips = [.. built.Where(one => one.Trip is > 0m).Select(one => one.Trip!.Value).Order()];
        var middle = trips.Length > 0 ? trips[trips.Length / 2] : 0m;

        return [.. built.Select(one => one.One with { Trade = one.One.Trade with { Charge = (one.Trip ?? middle) * one.One.Trade.Paid } })];
    }

    static (Built One, decimal? Trip) Read(string index, string family, PlanCombination? plan, PastRow row, Laid laid)
    {
        var (bought, buy) = (row.Bought!.Value, row.Buy!.Value);

        if (laid.At(row.Ticker, bought) is not { } held)
        {
            throw new InvalidOperationException($"{row.Ticker} holds no price on {Text(bought)}, the day {StrategyNames.Of(family)} bought it in the sums");
        }

        // A split since the sums moves a stock's prices and its shares, and the trade with them.
        var day = held.Name.Bars[held.Bar];
        var moved = day.Open > 0m && (buy > day.High * (1m + OffTheDay) || buy < day.Low * (1m - OffTheDay)) ? day.Open / buy : 1m;
        var (paid, shares) = (buy * moved, moved == 1m ? row.Shares : (long)Math.Round(row.Shares / moved, MidpointRounding.AwayFromZero));
        var atTheClose = HowItSells.AtThatClose(family);
        var trade = new WinnerTrade(row.Ticker, family, row.Listed, bought, paid, shares);
        var parts = Parts(index, family, plan, row with { Buy = paid, Stop = row.Stop * moved }, held, laid);
        var partly = new PaperTrade(row.Ticker, bought, paid, null, row.Sold, row.Sale * moved, 0m, row.Place) { Parts = parts };
        var each = PartSales.Each(partly, shares).Where(part => part.Shares > 0).ToArray();
        WinnerSale[] sales = [.. each.Select(part => new WinnerSale(part.On, part.Shares, part.Price))];
        var net = each.Select(part => (part.On, AtOpen: !atTheClose, Net: part.Shares * part.Price)).ToList();
        var left = shares - each.Sum(part => part.Shares);

        if (row.Sold is not { } sold || row.Sale is not { } sale || PartSales.Proceeds(partly, shares) is not { } proceeds)
        {
            return (new Built(row, trade with { Sales = sales }, net), null);
        }

        // The price the rest sold at, at its strategy's own time of the day, or at the last close where its stock traded no more.
        var ended = laid.At(row.Ticker, sold) is { } end ? end.Name.Bars[end.Bar] : default;
        decimal[] candidates = [.. (atTheClose ? new[] { ended.Close, ended.Open } : [ended.Open, ended.Close]).Append(laid.CloseBefore(held, sold)).Where(price => price > 0m)];
        decimal? Trip(decimal price) => (PartSales.Blended(parts, price) - (sale * moved)) / paid is var trip && trip >= -0.0001m && trip <= DearestTrip ? Math.Max(0m, trip) : null;
        var at = candidates.Cast<decimal?>().FirstOrDefault(price => Trip(price!.Value) is not null);

        if (left > 0)
        {
            sales = [.. sales, new WinnerSale(sold, left, at ?? PartSales.RestOf(partly) ?? sale * moved)];
        }

        net.Add((sold, !atTheClose, proceeds - net.Sum(one => one.Net)));

        // A sale no price of its day gives keeps the sums' own, its cost inside it already.
        return (new Built(row, trade with { Sales = sales }, net), at is { } price ? Trip(price) : 0m);
    }

    // The parts a trade sold while it held the rest: a price strategy's as its plan sells them, and a monthly one's half at its first
    // close at its take-profit, where its exit sells half.
    static IReadOnlyList<PartSale> Parts(string index, string family, PlanCombination? plan, PastRow row, (SweepName Name, int Bar) held, Laid laid)
    {
        var bars = held.Name.Bars;
        var end = row.Sold is { } sold ? Array.FindIndex(bars, held.Bar, bar => bar.Session >= sold) is >= 0 and var at ? at : bars.Length - 1 : bars.Length - 1;

        if (HowItSells.IsBook(family))
        {
            var exit = BookExits.Of(family, index);

            if (!exit.Half || laid.Series(held.Name) is not { } series || IndexOf(series, row.Listed) is not { } pick)
            {
                return [];
            }

            // The sector heavyweights place their prices from the close they were chosen at, and the other two from what they paid.
            var from = family == HeavyweightRule.Name ? Statistic.FromPrice(series.Bars[pick].Close) : Statistic.FromPrice(row.Buy!.Value);

            if (TakeProfit.StopUnder(from, series.Atr[pick], exit.Moves) is not { } stop)
            {
                return [];
            }

            var (takes, atTheClose) = (from + (exit.Multiple * (from - stop)), HowItSells.AtThatClose(family));

            // The session whose close decided the sale of the whole sold no half first, and one still held may have sold its half on any.
            var before = row.Sold is null ? (atTheClose ? end + 1 : end) : atTheClose ? end : end - 1;

            for (var bar = held.Bar; bar < before; bar++)
            {
                if (Statistic.FromPrice(bars[bar].Close) >= takes)
                {
                    return atTheClose ? [new PartSale(bars[bar].Session, Statistic.ToPrice(takes), 0.5m, true)] : [new PartSale(bars[bar + 1].Session, bars[bar + 1].Open, 0.5m, true)];
                }
            }

            return [];
        }

        if (plan is null || !(plan.Half || plan.Thirds || plan.Exit == PlanPoints.StagedSales) || laid.Series(held.Name) is not { } read || IndexOf(read, row.Listed) is not { } listed)
        {
            return [];
        }

        var close = Statistic.FromPrice(read.Bars[listed].Close);

        // The order as its night placed it, its own stop the one the sums stored; the prices it sells a part at are read from that stop
        // and what it paid alone.
        if (PlanTrades.Place(plan, family, read, listed, row.Stop is { } under ? Statistic.FromPrice(under) : close, null, null, int.MaxValue) is not { } order)
        {
            return [];
        }

        TradedSession[] traded = [.. bars[held.Bar..(end + 1)].Select(bar => new TradedSession(bar.Session, Statistic.FromPrice(bar.Open), Statistic.FromPrice(bar.Close)))];

        return PlanParts.Of(order, row.Bought!.Value, row.Buy!.Value, row.Sold, traded, traded[^1].Session).Sold;
    }

    // What an account comes to at its last session: what it began with, less every buy, with every sale and what it still holds at its
    // last close.
    static decimal Worth(IReadOnlyList<Built> built, Laid laid, DateOnly through) =>
        VerdictSums.Account.Size
            + built.Sum(one => one.Paid.Sum(paid => paid.Net) - (one.Trade.Shares * one.Trade.Paid)
                + (one.Trade.LeftAfter(through) is > 0 and var left && laid.At(one.Trade.Ticker, one.Trade.Bought) is { } held ? left * laid.CloseBefore(held, through.AddDays(1)) : 0m));

    // What an account had left when an order came to be bought: what it began with, less every buy before it, with every sale paid in
    // by then, one made at a close paying nothing bought that day.
    static decimal CashBefore(IReadOnlyList<Built> built, PastRow refused)
    {
        var on = refused.Bought!.Value;

        return VerdictSums.Account.Size
            - built.Where(one => one.Trade.Bought < on || (one.Trade.Bought == on && (one.Row.Place, one.Row.Ticker).CompareTo((refused.Place, refused.Ticker)) < 0)).Sum(one => one.Trade.Shares * one.Trade.Paid)
            + built.SelectMany(one => one.Paid).Where(paid => paid.On < on || (paid.On == on && paid.AtOpen)).Sum(paid => paid.Net);
    }

    static WinnerOrder Ordered(PastRow row, DateOnly on) => new(row.Ticker, row.Family, row.Listed, on, on) { Price = row.Buy, UpTo = false };

    // An order that bought nothing: short of cash, held back that morning, or waiting for a price that never came. One for a stock its
    // account held already is answered for by the trade it held.
    static WinnerOrder? Unbought(string index, string family, PlanCombination? plan, PastRow row, IReadOnlyList<Built> built, Laid laid, IReadOnlyDictionary<(string Ticker, DateOnly Day), string> held)
    {
        if (row.Bought is { } on)
        {
            return held.TryGetValue((row.Ticker, on), out var why) ? Ordered(row, on) with { HeldOn = on, HeldWhy = why }
                : row.Why == PaperAccount.UnderTheCash ? Ordered(row, on) with { ShortOn = on, CashLeft = Math.Max(0m, CashBefore(built, row)) }
                : row.Why == PaperAccount.NotSized ? Ordered(row, on) with { ShortOn = on }
                : null;
        }

        if (laid.At(row.Ticker, row.Listed) is not { } night || laid.After(row.Listed, 1) is not { } first)
        {
            return null;
        }

        var series = laid.Series(night.Name);

        if (series is null || IndexOf(series, row.Listed) is not { } bar)
        {
            return null;
        }

        var close = Statistic.FromPrice(series.Bars[bar].Close);

        if (HowItSells.IsBook(family))
        {
            return BookRanges.Of(close, series.Atr[bar]) is { } range
                ? new WinnerOrder(row.Ticker, family, row.Listed, first, laid.After(row.Listed, BuyRanges.OrderSessions)!.Value) { Price = Statistic.ToPrice(range.Ceiling), UpTo = true, Floor = range.Floor is { } least ? Statistic.ToPrice(least) : null }
                : new WinnerOrder(row.Ticker, family, row.Listed, first, first) { UpTo = true };
        }

        // One its walk left out is one the accounts refuse, its stop too close to its buy.
        if (row.Why == RefusedTrades.End || PlanTrades.Place(plan ?? VerdictWalks.Traded, family, series, bar, row.Stop is { } under ? Statistic.FromPrice(under) : close, null, null, int.MaxValue) is not { } order)
        {
            return new WinnerOrder(row.Ticker, family, row.Listed, first, first);
        }

        var last = laid.After(row.Listed, Math.Max(1, order.Window) + (order.Entry == PlanPoints.FirstPullback ? 1 : 0))!.Value;

        return new WinnerOrder(row.Ticker, family, row.Listed, first, last)
        {
            Price = order.Range is { } within ? Statistic.ToPrice(within.Ceiling) : order.Level is { } level ? Statistic.ToPrice(level) : null,
            UpTo = order.Range is not null || order.Level is null,
            Floor = order.Range?.Floor is { } floor ? Statistic.ToPrice(floor) : null,
        };
    }

    static int? IndexOf(SweepSeries series, DateOnly session) =>
        Array.FindIndex(series.Bars, bar => bar.Session == session) is >= 0 and var at ? at : null;

    static DateOnly Day(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The index's history laid by its stocks' codes and its sessions.
    internal sealed class Laid
    {
        readonly SweepHistoryInputs inputs;

        readonly Dictionary<string, List<SweepName>> named = new(StringComparer.Ordinal);

        readonly Dictionary<DateOnly, int> sessionAt;

        readonly System.Collections.Concurrent.ConcurrentDictionary<SweepName, Lazy<SweepSeries>> read = new(ReferenceEqualityComparer.Instance);

        public Laid(SweepHistoryInputs inputs)
        {
            this.inputs = inputs;
            sessionAt = inputs.Sessions.Select((session, at) => (session, at)).ToDictionary(one => one.session, one => one.at);

            foreach (var name in inputs.Names)
            {
                (named.TryGetValue(name.Ticker, out var held) ? held : named[name.Ticker] = []).Add(name);
            }
        }

        // The company a code stood for on a session and its bar that day, none where it holds none.
        public (SweepName Name, int Bar)? At(string ticker, DateOnly session)
        {
            foreach (var name in named.GetValueOrDefault(ticker) ?? [])
            {
                if (BarAt(name, session) is >= 0 and var bar)
                {
                    return (name, bar);
                }
            }

            return null;
        }

        public SweepSeries? Series(SweepName name) => read.GetOrAdd(name, one => new Lazy<SweepSeries>(() => SweepColumns.Series(one, sessionAt))).Value;

        // The session so many after one, or the newest where the history ends first; none where it holds none after it.
        public DateOnly? After(DateOnly session, int count) =>
            sessionAt.TryGetValue(session, out var at) && at + 1 < inputs.Sessions.Length ? inputs.Sessions[Math.Min(at + count, inputs.Sessions.Length - 1)] : null;

        // Whether the history holds so many whole sessions after one.
        public bool Ends(DateOnly session, int count) => sessionAt.TryGetValue(session, out var at) && at + count < inputs.Sessions.Length;

        // A stock's last close before a session, nought where it holds none from its buy on.
        public decimal CloseBefore((SweepName Name, int Bar) held, DateOnly session)
        {
            var at = BarAt(held.Name, session);
            var before = (at >= 0 ? at : ~at) - 1;

            return before >= held.Bar ? held.Name.Bars[before].Close : 0m;
        }

        // A month's first session and its last, none where the history holds no session of it.
        public (DateOnly First, DateOnly Last)? SessionsOf(DateOnly month)
        {
            DateOnly[] own = [.. inputs.Sessions.Where(session => WinnerMonths.Of(session) == month)];

            return own.Length > 0 ? (own[0], own[^1]) : null;
        }

        // The index's stocks as the month began, each with its bars from a few sessions before it to its last.
        public IReadOnlyList<WinnerStock> StocksOf(DateOnly month, DateOnly first, DateOnly last)
        {
            var from = inputs.Sessions[Math.Max(0, sessionAt[first] - MonthWinners.SessionsBefore)];

            return
            [
                .. inputs.Names
                    .Where(name => name.MemberOn(first))
                    .Select(name => new WinnerStock(name.Ticker, Between(name, from, last)))
                    .Where(stock => stock.Bars.Count > 0),
            ];
        }

        static IReadOnlyList<WinnerBar> Between(SweepName name, DateOnly from, DateOnly to)
        {
            var at = BarAt(name, from);
            var bars = new List<WinnerBar>();

            for (var bar = at >= 0 ? at : ~at; bar < name.Bars.Length && name.Bars[bar].Session <= to; bar++)
            {
                bars.Add(new WinnerBar(name.Bars[bar].Session, name.Bars[bar].Open, name.Bars[bar].Low, name.Bars[bar].Close));
            }

            return bars;
        }

        static int BarAt(SweepName name, DateOnly session)
        {
            var (low, high) = (0, name.Bars.Length - 1);

            while (low <= high)
            {
                var middle = (low + high) / 2;
                var order = name.Bars[middle].Session.CompareTo(session);

                if (order == 0)
                {
                    return middle;
                }

                (low, high) = order < 0 ? (middle + 1, high) : (low, middle - 1);
            }

            return ~low;
        }
    }
}
