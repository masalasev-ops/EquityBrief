using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Winners;
using EquityBrief.Data;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Winners;

// One month as the paper accounts had it: its ten, and each strategy whose settings began inside it with the day they did, which was
// trading for only a part of the month.
public sealed record PaperMonth(IReadOnlyList<MonthWinner> Ten, IReadOnlyList<(string Family, DateOnly From)> Started);

// A month from January 2027: what the six strategies' paper accounts did with each of its ten, off the one read of the accounts every
// page draws, as the month's last night had it and under the settings that ran that night. Nothing is written.
// see: A month to December 2026 shows what today's settings would have done and a later one what the paper accounts did
public sealed class AccountWinners(string databaseFile, string dataRoot)
{
    // How many days before a month its first close to count from is looked for in.
    const int DaysBefore = 20;

    const string MembersOn = @"
        SELECT DISTINCT ticker FROM membership
        WHERE index_code = $index AND (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session)
        ORDER BY ticker;";

    // Each morning that stopped an order, by the order it stopped.
    const string HeldMornings = @"
        SELECT family, ticker, listed, session_date, reasons FROM order_news
        WHERE index_code = $index AND binds = 1 AND stops = 1 AND state = 'held' AND family IS NOT NULL AND session_date >= $from AND session_date <= $to
        ORDER BY session_date, rowid;";

    // None where the store does not hold the month's last session yet.
    public async Task<PaperMonth?> OfAsync(string index, DateOnly month, CancellationToken cancellation)
    {
        var reads = new PaperReads(databaseFile);
        DateOnly[] sessions = [.. (await reads.FundClosesAsync(PaperBooks.Fund(index), month.AddDays(-DaysBefore))).Keys.Where(day => day < month.AddMonths(1)).Order()];
        DateOnly[] own = [.. sessions.Where(day => day >= month)];

        if (own.Length == 0 || PlanOrderWords.LastDay(own[^1], 1) < month.AddMonths(1))
        {
            return null;
        }

        var (first, night) = (own[0], own[^1]);
        var from = sessions[Math.Max(0, sessions.Length - own.Length - MonthWinners.SessionsBefore)];

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        // The settings that ran on the month's last night, so a change made since leaves the month as its accounts had it.
        var settings = PaperReads.RunningOn(connection, databaseFile, RunningSetting.StartOf(night));

        using var running = RunningSettings.Use(settings);

        var members = await MembersAsync(connection, index, first, cancellation);
        var bars = (await reads.PickerBarsAsync(members, from, night)).ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<WinnerBar>)[.. pair.Value.Select(bar => new WinnerBar(bar.Session, Statistic.ToPrice(bar.Open), Statistic.ToPrice(bar.Low), Statistic.ToPrice(bar.Close)))],
            StringComparer.Ordinal);
        WinnerStock[] stocks = [.. bars.Select(pair => new WinnerStock(pair.Key, pair.Value))];
        var ten = MonthWinners.Ten(month, stocks).Select(one => one.Ticker).ToHashSet(StringComparer.Ordinal);
        var (accounts, _) = await AccountOrderWork.IndexAsync(reads, index, night, PaperFiguresRun.SettingsOf(dataRoot));
        var held = await HeldAsync(connection, index, month, night, cancellation);
        var (trades, orders) = (new List<WinnerTrade>(), new List<WinnerOrder>());
        var walked = new HashSet<(string Family, string Ticker, DateOnly Listed)>();

        foreach (var account in accounts.Accounts.Where(account => account.Family is { } family && SharedPaper.Turns.Contains(family)))
        {
            foreach (var taken in account.Walked.Where(one => ten.Contains(one.Trade.Ticker)))
            {
                walked.Add((account.Family!, taken.Trade.Ticker, taken.Trade.ListedOn));

                if (taken.Skipped is null)
                {
                    trades.Add(Bought(account.Family!, taken));
                }
                else
                {
                    orders.Add(Refused(account, taken));
                }
            }
        }

        OrderStatus[] unbought =
        [
            .. OrderStatuses.Of(accounts, night, recorded: true).Where(state =>
                state is { Family: { } family, Replaced: false, Kind: OrderStatus.Waiting or OrderStatus.NotBought or OrderStatus.Expired }
                && ten.Contains(state.Ticker) && SharedPaper.Turns.Contains(family) && !walked.Contains((family, state.Ticker, state.Listed))),
        ];
        var ranges = await AccountOrderWork.RangesAsync(reads, unbought.Where(state => BookRanges.RangedFamily(state.Family!, state.Listed)).Select(state => (state.Ticker, state.Listed)).Distinct(), night);
        var plans = accounts.Planned.Where(row => row.Live).GroupBy(row => (row.Family, row.Ticker, row.Listed)).ToDictionary(group => group.Key, group => group.First());

        orders.AddRange(unbought
            .Select(state => Unbought(state, plans.GetValueOrDefault((state.Family!, state.Ticker, state.Listed)), ranges.TryGetValue((state.Ticker, state.Listed), out var range) ? range : null, bars[state.Ticker], held))
            .OfType<WinnerOrder>());

        return new PaperMonth(
            MonthWinners.Of(index, month, stocks, orders, trades, Picker(accounts, month)),
            [.. settings.Where(one => one.Index == index && one.From > month && one.From <= night && SharedPaper.Turns.Contains(one.Strategy)).Select(one => (one.Strategy, one.From))]);
    }

    // A trade an account holds or has sold, on the shares its stock's prices are read on here: a split since moves its prices and its
    // shares together and its money not at all.
    public static WinnerTrade Bought(string family, PaperTaken taken)
    {
        var (trade, shares) = (taken.Trade, taken.Shares);
        var moved = trade.Buy > 0m ? trade.MarkedAt / trade.Buy : 1m;

        long Shares(long held) => moved == 1m ? held : (long)Math.Round(held / moved, MidpointRounding.AwayFromZero);

        var sales = PartSales.Each(trade, shares).Where(part => part.Shares > 0).Select(part => new WinnerSale(part.On, Shares(part.Shares), part.Price * moved)).ToList();
        var bought = Shares(shares);

        if (trade.Ended is { } ended && PartSales.RestOf(trade) is { } rest && bought - sales.Sum(sale => sale.Shares) is > 0 and var left)
        {
            sales.Add(new WinnerSale(ended, left, rest * moved));
        }

        return new WinnerTrade(trade.Ticker, family, trade.ListedOn, trade.Bought, trade.Buy * moved, bought)
        {
            Sales = sales,
            Charge = (trade.RoundTrip ?? 0m) * moved,
            Dividends = [.. trade.Dividends.Select(one => (one.On, one.AShare * PartSales.Left(trade, shares, one.On.AddDays(-1))))],
        };
    }

    // An order whose price came and that its account did not buy: short of cash, or with its stop too close to what it would have paid
    // or over it. One for a stock its account held already is answered for by the trade it held.
    static WinnerOrder Refused(AccountOrders account, PaperTaken taken)
    {
        var on = taken.Trade.Bought;
        var order = new WinnerOrder(taken.Trade.Ticker, account.Family!, taken.Trade.ListedOn, on, on);

        return taken.Skipped switch
        {
            PaperAccount.UnderTheCash => order with { Price = taken.Trade.MarkedAt, ShortOn = on, CashLeft = account.Settings is { } settings ? Math.Max(0m, CashBefore(settings, account.Walked, taken)) : null },
            PaperAccount.NotSized => order with { Price = taken.Trade.MarkedAt, ShortOn = on },
            OrderGates.OpenedUnder => order with { UpTo = true },
            _ => order,
        };
    }

    // What an account had left as an order came to be bought: what it began with, less every buy before it, with the dividends paid and
    // every sale made by then, one made at a close paying nothing bought that day.
    // see: A sale at the close pays for no buy of its own day
    public static decimal CashBefore(AccountSettings settings, IReadOnlyList<PaperTaken> walked, PaperTaken refused)
    {
        var day = refused.Trade.Bought;
        var cash = settings.Size;

        foreach (var (trade, shares, _) in walked.TakeWhile(one => !ReferenceEquals(one, refused)).Where(one => one.Skipped is null))
        {
            cash += TradeDividends.Paid(trade, shares, day) - (shares * (trade.Buy + ((trade.RoundTrip ?? 0m) / 2m)));
            cash += trade.Ended is { } ended && (ended < day || (ended == day && !PaperAccount.SellsAtTheClose(trade))) && PartSales.Proceeds(trade, shares) is { } whole
                ? whole
                : PartSales.Paid(trade, shares, PaperAccount.PartsSellAtTheClose(trade) ? day.AddDays(-1) : day);
        }

        return cash;
    }

    // An order that waits or ended with nothing bought: the price it waited for or the most it would pay, and the morning that stopped
    // it; none for one its rule placed nothing of, its account holding the stock.
    static WinnerOrder? Unbought(OrderStatus state, PlannedTradeRow? plan, BuyRange? range, IReadOnlyList<WinnerBar> bars, IReadOnlyDictionary<(string Family, string Ticker, DateOnly Listed), List<(DateOnly On, string Why)>> held)
    {
        if (state.RawReason is PaperAccount.HeldAlready or PaperBooks.NoOrderPlaced)
        {
            return null;
        }

        var order = new WinnerOrder(state.Ticker, state.Family!, state.Listed, PlanOrderWords.LastDay(state.Listed, 1), PlanOrderWords.LastDay(state.Listed, 1));

        if (range is { } book)
        {
            order = order with { To = PlanOrderWords.LastDay(state.Listed, BuyRanges.OrderSessions), Price = Statistic.ToPrice(book.Ceiling), UpTo = true, Floor = book.Floor is { } least ? Statistic.ToPrice(least) : null };
        }
        else if (plan is not null && state.RawReason is not (OrderGates.TooClose or PlanOrderWords.NoPrice))
        {
            var level = PlannedTrades.Price(plan);

            order = order with { To = PlannedTrades.LastDay(state.Listed, plan.Order.Window), Price = level, UpTo = plan.Order.Range is not null || level is null, Floor = PlannedTrades.FloorOf(plan) };
        }
        else if (plan is null)
        {
            order = order with { UpTo = true };
        }

        var mornings = held.GetValueOrDefault((state.Family!, state.Ticker, state.Listed)) ?? [];

        // One the news ended, and one still waiting or passed whose price stood within what it would pay on a morning it was stopped.
        var stopped = HeldWords.Is(state.RawReason)
            ? mornings.Cast<(DateOnly On, string Why)?>().LastOrDefault() ?? (state.EndedOn ?? order.To, string.Empty)
            : mornings.Cast<(DateOnly On, string Why)?>().LastOrDefault(one => bars.FirstOrDefault(bar => bar.Session == one!.Value.On) is { Low: > 0m } day && (order.Price is not { } price || day.Low <= price));

        return stopped is { } morning ? order with { HeldOn = morning.On, HeldWhy = morning.Why } : order;
    }

    // The day the AI stock picker's running account bought each stock it held in the month, the earliest where it bought it twice.
    static IReadOnlyDictionary<string, DateOnly> Picker(IndexOrders accounts, DateOnly month) =>
        accounts.Picker
            .Where(pick => pick is { Trade: { } trade, Skipped: null, Shares: > 0 } && trade.Bought < month.AddMonths(1) && (trade.Ended is not { } ended || ended >= month))
            .GroupBy(pick => pick.Ticker, StringComparer.Ordinal)
            .ToDictionary(own => own.Key, own => own.Min(pick => pick.Trade!.Bought), StringComparer.Ordinal);

    static async Task<IReadOnlyList<string>> MembersAsync(SqliteConnection connection, string index, DateOnly on, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = MembersOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$session", Text(on));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var members = new List<string>();

        while (await reader.ReadAsync(cancellation))
        {
            members.Add(reader.GetString(0));
        }

        return members;
    }

    static async Task<IReadOnlyDictionary<(string Family, string Ticker, DateOnly Listed), List<(DateOnly On, string Why)>>> HeldAsync(SqliteConnection connection, string index, DateOnly month, DateOnly night, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = HeldMornings;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$from", Text(month));
        command.Parameters.AddWithValue("$to", Text(night));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var held = new Dictionary<(string, string, DateOnly), List<(DateOnly, string)>>();

        while (await reader.ReadAsync(cancellation))
        {
            var key = (reader.GetString(0), reader.GetString(1), Day(reader.GetString(2)));

            (held.TryGetValue(key, out var mornings) ? mornings : held[key] = []).Add((Day(reader.GetString(3)), reader.GetString(4)));
        }

        return held;
    }

    static DateOnly Day(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
