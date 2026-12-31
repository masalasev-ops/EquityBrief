using System.Globalization;
using System.Text;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Components;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.OrderNews;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Paper;

// The session's checks, a process of its own outside the night on each trading day, at 10 am, 3 pm and 4:30 pm in New York:
// every order waiting at a price on the three indices, the live rules', the AI stock picker's and the trained partner's, and
// every open trade's stop and take-profit, each stock's day so far asked of the provider's live quote a page of symbols a
// request within the day's cap, each order and trade written with what it read and the quote's own time, and one phone
// message for each stock the first check to see it reach its price saw. The 4:30 pm check is the day's confirmation: it also
// writes the live rules' orders for the night's order changes to read, and sends the day's message naming the orders whose
// low reached their buy price, to be confirmed by the night, whose run stays the record. A run waits for its check's time,
// and on a day the exchange is closed it asks nothing. Without the word it states what it would ask and asks, writes and
// sends nothing.
// From the first morning whose news stops a buy, each stock an order reached its buy price in has its news read again before the
// check's rows and messages go out, and each message says what was read: an order its morning's news held back reached its price
// and bought nothing. What a check finds stops nothing more that day. Before that, at each check of the open day, an order whose
// price no check has seen reached is answered again as its morning where the operator marked a story of its stock as the wrong one
// since, or took that back, so a hold resting on that story alone is lifted.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
// see: The fill check asks EODHD's live quotes after the close on its own run, one request a page of symbols
// see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed class FillCheck(
    IClock clock,
    string databaseFile,
    IDayLowFeed feed,
    IPhoneMessageFeed phone,
    Func<DateOnly, TimeOnly, IReadOnlySet<string>, CancellationToken, Task<OrderNewsRun>>? newsAgain = null,
    Func<DateOnly, IReadOnlySet<(string Index, string Who, string Ticker, DateOnly Listed)>, CancellationToken, Task<string?>>? afterPresses = null) : IComponent
{
    public const string Stage = "fill-check";

    public const string Title = "Filled today, to be confirmed tonight";

    // The title of each stock's own message when a check first sees it reach its price.
    public const string ReachedTitle = "Reached today";

    // How long a check waits for the news read again before its rows and messages go out with what the morning read.
    public static readonly TimeSpan NewsWithin = TimeSpan.FromMinutes(10);

    // The time in New York the day's confirmation reads at: half an hour after the close.
    public static TimeOnly ReadsAt => ReachChecks.Confirmation;

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.FillCheck, Touch.Insert),
            new StoreTouch(Store.ReachCheck, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.LiveQuotes, Feed.PhoneMessages]);

    // One live rule's order the confirmation reads: its index, who placed it, the stock, its night and its buy price, and for one in
    // a range the open under which it buys nothing that day.
    public sealed record Waiting(string Index, string Who, string Ticker, DateOnly Listed, decimal Price)
    {
        public decimal? Floor { get; init; }
    }

    // The instant the confirmation reads at on a day, in UTC.
    public static DateTimeOffset ReadingAt(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(ReadsAt);

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    // Every live rule's order at a price waiting on the day: placed before it, its last day not before it.
    public static async Task<IReadOnlyList<Waiting>> WaitingAsync(string databaseFile, DateOnly day)
    {
        var waiting = new List<Waiting>();

        foreach (var index in PaperFiguresRun.Indices)
        {
            var name = Core.Candidates.OwnStepCandidate.NameOf(index);
            var planned = await new PaperReads(databaseFile).PlannedTradesAsync(index, day);
            PlannedTradeRow[] orders =
            [
                .. PlannedTrades.LiveBuying(planned)
                    .Where(row => PlannedTrades.IsWaiting(row) && !row.Order.PlacesNoPrice() && row.Listed < day && PlannedTrades.LastDay(row.Listed, row.Order.Window) >= day && PlannedTrades.Price(row) is not null),
            ];
            var mornings = orders.Any(row => row.Order.Range is not null) ? await new PaperReads(databaseFile).HeldMorningsAsync() : null;

            waiting.AddRange(orders.Select(row => new Waiting(index, SetupNames.WhoOf(row.Family, name), row.Ticker, row.Listed, PlannedTrades.Price(row)!.Value) { Floor = FloorOn(row, day, mornings) }));
        }

        return waiting;
    }

    // The floor of an order in a range on a day: read on the first session its account can buy it on, its second where the news held it
    // back on its first, and on no later one.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    static decimal? FloorOn(PlannedTradeRow row, DateOnly day, HeldMornings? mornings)
    {
        for (var session = row.Listed.AddDays(1); session < day; session = session.AddDays(1))
        {
            if (ExchangeClosures.IsSession(session) && mornings?.Of(row.Index, row.Family, row.Ticker).Holds(session) != true)
            {
                return null;
            }
        }

        return PlannedTrades.FloorOf(row);
    }

    public static IReadOnlyList<Watched> AsWatched(IReadOnlyList<Waiting> waiting) =>
        [.. waiting.Select(order => new Watched(order.Index, ReachChecks.Buy, order.Who, order.Ticker, order.Listed, null, order.Price, order.Floor) { Planned = true })];

    // Everything a check of the day watches: the live rules' orders at a price; and as the accounts stood at the newest night
    // before the day, each live account's open trades' take-profits and stops, a trailing trade's at the stop the nights raised
    // it to, and the picker's and the partner's orders still waiting in their range with their open trades. A trade whose
    // sale its night already signalled sells at the open and is not watched.
    public static async Task<IReadOnlyList<Watched>> WatchedAsync(IClock clock, string databaseFile, string dataRoot, DateOnly day, CancellationToken cancellation = default)
    {
        var watched = new List<Watched>(AsWatched(await WaitingAsync(databaseFile, day)));
        var night = await NightBeforeAsync(databaseFile, day, cancellation);

        if (night is not { } before)
        {
            return watched;
        }

        var run = new OrderChangesRun(clock, databaseFile, dataRoot, new NoPhoneMessages());
        var (indices, raisedThatNight) = await run.IndicesAsync(before, cancellation);
        var sessions = await SessionsAfterAsync(databaseFile, before, cancellation);
        var mornings = await new PaperReads(databaseFile).HeldMorningsAsync();

        foreach (var index in indices)
        {
            var raised = (index.Raised ?? []).Concat(raisedThatNight.Where(one => one.Index == index.Index).Select(one => one.Row)).ToArray();

            foreach (var account in index.Accounts)
            {
                watched.AddRange(await RuleTradesWatchedAsync(index.Index, account, raised, day, trade => StoredClosesAsync(databaseFile, trade.Ticker, trade.Listed ?? trade.Bought, before, cancellation)));

                // A live book's buy in its range still waiting: its order at the ceiling, its floor read on the first session its
                // account could have bought it on, which is its second where the news held it back on its first.
                // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
                foreach (var (ticker, listed, why) in account.Unfilled.Where(one => account.Book && one.Why == Core.Cards.PaperAccount.Waiting && account.Family is { } family && BookRanges.RangedFamily(family, one.Listed)))
                {
                    DateOnly[] stood = [.. sessions.Where(session => session > listed && session < day)];
                    var floored = stood.All(session => mornings?.Of(index.Index, account.Family!, ticker).Holds(session) == true);

                    if (stood.Length < BuyRanges.OrderSessions && listed < day && await NightOfAsync(databaseFile, ticker, listed, cancellation) is { } kept && BookRanges.Of(kept.Close, kept.Move) is { } range)
                    {
                        var order = new Watched(index.Index, ReachChecks.Buy, account.Who, ticker, listed, null, Core.Prices.Statistic.ToPrice(range.Ceiling), floored && range.Floor is { } floor ? Core.Prices.Statistic.ToPrice(floor) : null);

                        watched.AddRange(OnNewestShares([order], SplitsSince(await StoredClosesAsync(databaseFile, ticker, listed, before, cancellation))));
                    }
                }
            }

            // The picker's running account and the trained partner's, each named as the order changes name it; a trade its
            // account bought none of is not watched.
            // see: The order changes and Reached today draw each account in a section of its own, the rules first
            foreach (var (who, orders, _, _) in (index.PickerAccounts ?? []).Where(account => !account.Who.EndsWith(OrderChanges.PaperOnly, StringComparison.Ordinal) || account.Who.StartsWith(OrderChanges.PartnerWho, StringComparison.Ordinal)))
            {
                foreach (var order in orders)
                {
                    if (order.Trade is { } trade)
                    {
                        if (trade.Ended is null && order.Skipped is null)
                        {
                            watched.AddRange(PickerTradeWatched(index.Index, who, trade, trade.Trail is not null && trade.Target is not null ? await ClosesAsync(databaseFile, trade.Ticker, trade.Bought, before, cancellation) : []));
                        }

                        continue;
                    }

                    // A ranged order stands on the first and the second session after its night, its floor read on the first; a
                    // pick its account holds or waits on placed no order and is not watched.
                    var at = sessions.Count(session => session > order.Night && session < day);

                    if (order.NotBought is null && order.Range is { } range && at < BuyRanges.OrderSessions && order.Night < day && !OrderChanges.PlacesNoOrder(orders, order, order.Night))
                    {
                        watched.Add(new Watched(index.Index, ReachChecks.Buy, who, order.Ticker, order.Night, null, Core.Prices.Statistic.ToPrice(range.Ceiling), at == 0 && range.Floor is { } floor ? Core.Prices.Statistic.ToPrice(floor) : null));
                    }
                }
            }
        }

        return watched;
    }

    // A live account's open trades as the check watches them: the running revision's and its earlier revisions', each at the levels
    // its own revision's plan placed and a trailing trade's at the stop the nights raised it to, carried onto the newest shares; a
    // stock held by two revisions is still one message, the messages going a stock at a time.
    // see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap
    public static async Task<IReadOnlyList<Watched>> RuleTradesWatchedAsync(string index, AccountOrders account, IReadOnlyList<TrailStopRow> raised, DateOnly day, Func<Core.Cards.PaperTrade, Task<IReadOnlyList<(double Close, double RawClose)>>> sinceListed)
    {
        var watched = new List<Watched>();

        foreach (var trade in account.EveryTaken().Where(trade => trade.Ended is null && trade.FiredOn is null))
        {
            watched.AddRange(RuleTradeWatched(index, account.Who, trade, TrailStops.Before(raised, account.Family, trade, day), await sinceListed(trade)));
        }

        return watched;
    }

    // A picker's open trade as the check watches it: where it sells half at its take-profit and a close as traded since its buy
    // has reached it, the give-up price alone, its take-profit being used; otherwise its take-profit and the stop it stands at.
    public static IEnumerable<Watched> PickerTradeWatched(string index, string who, Core.Cards.PaperTrade trade, IReadOnlyList<decimal> closes) =>
        trade.Trail is { } giveUp && trade.Target is { } half && closes.Any(close => close >= half)
            ? GiveUpWatched(index, who, trade, closes, giveUp)
            : TradeWatched(index, who, trade, null);

    // A trade selling half at its take-profit whose close has reached it: its half sold at the next open, so no take-profit is
    // watched, and the rest is watched at the give-up price its walk sells it by, its distance under the highest close since the
    // buy and never under the buy or the stop.
    public static IEnumerable<Watched> GiveUpWatched(string index, string who, Core.Cards.PaperTrade trade, IReadOnlyList<decimal> closes, decimal giveUp)
    {
        var standing = Math.Max(trade.Stop ?? trade.Buy, trade.Buy);
        var highest = Math.Max(trade.Buy, closes.Max());

        yield return new Watched(index, ReachChecks.Stop, who, trade.Ticker, trade.Listed ?? trade.Bought, trade.Bought, Math.Max(standing, highest - giveUp));
    }

    // A live rule's open trade as the check watches it: its take-profit and its stop, or the stop the nights raised it to, each
    // set on its night's shares and carried onto the newest night's by every split since, as the live quote is read on them.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public static IEnumerable<Watched> RuleTradeWatched(string index, string who, Core.Cards.PaperTrade trade, decimal? raised, IReadOnlyList<(double Close, double RawClose)> sinceListed) =>
        OnNewestShares(TradeWatched(index, who, trade, raised), SplitsSince(sinceListed));

    // What carries a price on the first session's shares onto the last's: the ratio of every split after the first.
    public static double SplitsSince(IReadOnlyList<(double Close, double RawClose)> closes) =>
        closes.Count == 0 ? 1 : Core.Prices.AsTraded.SplitsAfter(closes)[0];

    // Each level watched, and its floor, carried onto the newest shares; as set where no split came.
    public static IEnumerable<Watched> OnNewestShares(IEnumerable<Watched> watched, double splits) =>
        splits == 1
            ? watched
            : watched.Select(one => one with
            {
                Price = Core.Prices.Statistic.ToPrice(Core.Prices.Statistic.FromPrice(one.Price) * splits),
                Floor = one.Floor is { } floor ? Core.Prices.Statistic.ToPrice(Core.Prices.Statistic.FromPrice(floor) * splits) : null,
            });

    // A stock's closes as they traded from a session through a session, on the shares of the last, oldest first.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    static async Task<IReadOnlyList<decimal>> ClosesAsync(string databaseFile, string ticker, DateOnly from, DateOnly through, CancellationToken cancellation)
    {
        var rows = await StoredClosesAsync(databaseFile, ticker, from, through, cancellation);
        var multipliers = Core.Prices.AsTraded.Multipliers(rows);

        return [.. rows.Select((row, at) => Core.Prices.Statistic.ToPrice(row.Close * multipliers[at]))];
    }

    // A stock's closes as stored and as traded from a session through a session, oldest first.
    static async Task<IReadOnlyList<(double Close, double RawClose)>> StoredClosesAsync(string databaseFile, string ticker, DateOnly from, DateOnly through, CancellationToken cancellation)
    {
        var rows = new List<(double Close, double RawClose)>();

        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(EquityBrief.Data.StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT close, raw_close FROM bar WHERE ticker = $ticker AND session_date >= $from AND session_date <= $through ORDER BY session_date;";
        select.Parameters.AddWithValue("$ticker", ticker);
        select.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        select.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));

        await using var reader = await select.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            rows.Add((Core.Prices.Statistic.FromPrice(EquityBrief.Data.Money.FromStorage(reader.GetString(0))), reader.IsDBNull(1) ? 0 : Core.Prices.Statistic.FromPrice(EquityBrief.Data.Money.FromStorage(reader.GetString(1)))));
        }

        return rows;
    }

    static IEnumerable<Watched> TradeWatched(string index, string who, Core.Cards.PaperTrade trade, decimal? raised)
    {
        var listed = trade.Listed ?? trade.Bought;

        if (trade.Target is { } target)
        {
            yield return new Watched(index, ReachChecks.TakeProfit, who, trade.Ticker, listed, trade.Bought, target);
        }

        // A book's holding at the stop its book's exit placed, as at its take-profit; any other trade at the stop it stands at, its
        // buy once a part's sale raised it there and its trailing price where that has risen over it.
        // see: A fill check watches a book's holding at its stop and its take-profit, and Reached today says it sells at that close
        // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
        if ((raised ?? Core.Cards.PaperAccount.StopNow(trade)) is { } stop)
        {
            yield return new Watched(index, ReachChecks.Stop, who, trade.Ticker, listed, trade.Bought, stop);
        }
    }

    // The 4:30 pm confirmation over the live rules' orders alone, as it was first built.
    public Task<int> RunAsync(DateOnly day, IReadOnlyList<Waiting> waiting, bool word, TextWriter output, CancellationToken cancellation = default) =>
        RunAsync(day, ReachChecks.Confirmation, AsWatched(waiting), word, output, cancellation);

    public async Task<int> RunAsync(DateOnly day, TimeOnly slot, IReadOnlyList<Watched> watched, bool word, TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;

        if (!ExchangeClosures.IsSession(day))
        {
            output.WriteLine(FormattableString.Invariant($"{Stage}: {day:yyyy-MM-dd} is no trading day, so nothing is asked"));

            return 0;
        }

        var askedToday = await AskedTodayAsync(day, cancellation);
        var asked = ReachChecks.Asked(watched, askedToday);
        var stocks = watched.Select(one => one.Ticker).Distinct(StringComparer.Ordinal).Count();
        var trades = watched.Where(one => one.Kind != ReachChecks.Buy).Select(one => (one.Who, one.Ticker, one.Listed)).Distinct().Count();

        output.WriteLine(FormattableString.Invariant($"{Stage}: the {ReachChecks.Words(slot)} check on {day:yyyy-MM-dd}: {watched.Count(one => one.Kind == ReachChecks.Buy)} waiting order(s) and {trades} open trade(s), {stocks} stock(s), {asked.Count} asked in {ReachChecks.Requests(asked.Count, EodhdDayLowFeed.Page)} request(s) of the live quote at {EodhdDayLowFeed.Page} symbols a request, {askedToday} asked earlier today of {ReachChecks.DayCap}"));

        if (!word)
        {
            output.WriteLine($"{Stage}: nothing asked, written or sent; give '--word' to ask");

            return 2;
        }

        var quotes = asked.Count == 0 ? [] : (await feed.LowsAsync(asked, cancellation)).GroupBy(low => low.Ticker, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);
        var runId = FormattableString.Invariant($"{Stage}-{day:yyyyMMdd}-{started:yyyyMMddTHHmmssZ}");
        (Watched Watched, string State)[] states = [.. watched.Select(one => (one, ReachChecks.StateOf(one, quotes.TryGetValue(one.Ticker, out var quote) ? quote.Quote : null)))];
        var accounts = new PaperReads(databaseFile);

        // What no page draws no message tells: a trade a replaced setting bought, but for one the operator marked as bought.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        var running = RunningSettings.Of(await accounts.RegisteredCandidatesAsync(), clock.UtcNow);
        var own = await accounts.TakenTradesAsync();

        bool Told(string index, string who, string ticker, DateOnly listed) =>
            !RunningSettings.Replaced(running, index, who, listed) || own.Any(one => one.Is(index, who, ticker));

        var seenBefore = await ReachedEarlierAsync(day, Told, cancellation);
        var readAgain = await AfterPressesAsync(day, slot, states, output, cancellation) + await ReadAgainAsync(accounts, day, slot, states, output, cancellation);

        await WriteAsync(runId, day, slot, states, quotes, asked, slot == ReachChecks.Confirmation, cancellation);

        // The news of each order as its morning and the day's checks, this one among them, have read it.
        var news = await accounts.OrderNewsOnAsync(day, clock.UtcNow, startSet: false);

        OrderNewsSaid? NewsOf(Watched one) => one.Kind == ReachChecks.Buy ? news.Of(one.Index, one.Who, one.Ticker, one.Listed) : null;
        bool HeldBack(Watched one) => NewsOf(one) is { Held: true };

        // see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
        using var named = Core.Judge.PickerNames.Use(await accounts.PickerTestsAsync());

        var sent = new List<string?>();

        // Each stock the first check to see it reach its price saw, one message a stock, a take-profit or a buy price, of an order
        // the news held back only where it held back each the stock reached.
        foreach (var stock in states
            .Where(one => one.State == ReachChecks.Reached && !seenBefore.Contains(one.Watched.Ticker) && Told(one.Watched.Index, one.Watched.Who, one.Watched.Ticker, one.Watched.Listed))
            .GroupBy(one => one.Watched.Ticker, one => one.Watched, StringComparer.Ordinal))
        {
            var first = stock.FirstOrDefault(one => !HeldBack(one)) ?? stock.First();
            string[] alsoHeld = [.. stock.Where(one => one != first && HeldBack(one)).Select(one => OrderChanges.AsDrawn(one.Who)).Distinct(StringComparer.Ordinal)];

            sent.Add(await PhoneMessages.SendAsync(phone, ReachedTitle, ReachChecks.Message(first, IndexNameOf(first.Index), slot, quotes.TryGetValue(first.Ticker, out var seen) ? seen.Quote : null, NewsOf(first), alsoHeld), cancellation));
        }

        Watched[] reached = [.. states.Where(one => one.Watched.Kind == ReachChecks.Buy && one.State == ReachChecks.Reached).Select(one => one.Watched)];
        Watched[] held = [.. reached.Where(HeldBack)];

        if (slot == ReachChecks.Confirmation)
        {
            var message = Message(day, [.. reached.Except(held)], quotes, held);

            output.Write(message);
            sent.Add(await PhoneMessages.SendAsync(phone, Title, message, cancellation));
        }

        var detail = FormattableString.Invariant($"{ReachChecks.Words(slot)} check: {watched.Count} order(s) and trade(s) read on {day:yyyy-MM-dd}, {asked.Count} stock(s) asked, {(ReachChecks.ShortWords(day, stocks, asked.Count) is { } left ? left[..1].ToLowerInvariant() + left[1..] + ", " : string.Empty)}{quotes.Count} answered, {reached.Length} reaching their buy price, {(held.Length == 0 ? string.Empty : FormattableString.Invariant($"{held.Length} of them held back by the news, "))}{states.Count(one => one.Watched.Kind == ReachChecks.TakeProfit && one.State == ReachChecks.Reached)} their take-profit and {states.Count(one => one.State == ReachChecks.Below)} below their stop{readAgain}{PhoneMessages.After(sent)}");

        await LogAsync(runId, started, watched.Count, feed.Requests + (phone.CanSend ? sent.Count : 0), detail, cancellation);
        output.WriteLine($"{Stage}: {detail}");

        return 0;
    }

    // Each order whose stock had a story marked as the wrong one since its morning answered again, while the exchange is still open
    // for it to buy. One whose price this check or an earlier one saw reached keeps its answer, the day's low having said so. A
    // failure is said, and holds back neither a row nor a message.
    async Task<string> AfterPressesAsync(DateOnly day, TimeOnly slot, IReadOnlyList<(Watched Watched, string State)> states, TextWriter output, CancellationToken cancellation)
    {
        if (afterPresses is null || slot == ReachChecks.Confirmation)
        {
            return string.Empty;
        }

        try
        {
            var reached = states.Where(one => one.Watched.Kind == ReachChecks.Buy && one.State == ReachChecks.Reached)
                .Select(one => (one.Watched.Index, one.Watched.Who, one.Watched.Ticker, one.Watched.Listed)).ToHashSet();

            return await afterPresses(day, reached, cancellation) is { } said ? "; " + said : string.Empty;
        }
        catch (Exception broke) when (broke is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            await output.WriteLineAsync($"{Stage}: the orders of a story marked as the wrong one were not answered again: {broke.Message}");

            return "; the orders of a story marked as the wrong one were not answered again, which its log says why";
        }
    }

    // The news of every stock an order reached its buy price in read again, at each check of the day and not the first to see it
    // alone, since a story may come out after that; nothing before the first morning whose news stops a buy. A read that fails or
    // runs out of its time is said, and holds back neither a row nor a message.
    async Task<string> ReadAgainAsync(PaperReads accounts, DateOnly day, TimeOnly slot, IReadOnlyList<(Watched Watched, string State)> states, TextWriter output, CancellationToken cancellation)
    {
        HashSet<string> stocks =
        [
            .. states.Where(one => one.State == ReachChecks.Reached && one.Watched.Kind == ReachChecks.Buy && (OrdersToRead.Stopped(one.Watched.Who) || OrdersToRead.ShownAlone(one.Watched.Who)))
                .Select(one => one.Watched.Ticker),
        ];

        if (newsAgain is null || stocks.Count == 0 || await accounts.HeldMorningsAsync() is not { } mornings || mornings.From > day)
        {
            return string.Empty;
        }

        var read = FormattableString.Invariant($"; the news of {stocks.Count} stock(s) ");

        try
        {
            return read + ((await newsAgain(day, slot, stocks, cancellation)).Stop is { } stop ? "read again in part: " + stop : "read again");
        }
        catch (Exception broke) when (broke is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            await output.WriteLineAsync($"{Stage}: the news was not read again: {broke.Message}");

            return read + "not read again, which its log says why";
        }
    }

    static string IndexNameOf(string index) => index switch
    {
        FundHoldings.MidCapIndex => "S&P 400",
        FundHoldings.SmallCapIndex => "S&P 600",
        _ => "S&P 500",
    };

    // The day's confirmation message: the day, then each order whose low reached its buy price, or none, and apart from them each
    // its morning's news held back, which bought nothing.
    public static string Message(DateOnly day, IReadOnlyList<Watched> filled, IReadOnlyDictionary<string, DayLow> lows, IReadOnlyList<Watched>? held = null)
    {
        var text = new StringBuilder();

        text.Append(Title).Append(", ").Append(OrderChanges.Day(day)).Append('\n');

        if (filled.Count == 0)
        {
            text.Append("None today\n");
        }

        Each(filled);

        if (held is { Count: > 0 })
        {
            text.Append("Reached their price and bought nothing, ").Append(HeldWords.Opening).Append(":\n");
            Each(held);
        }

        return text.ToString();

        void Each(IReadOnlyList<Watched> orders)
        {
            foreach (var order in orders)
            {
                text.Append("- ").Append(order.Ticker).Append(", ").Append(OrderChanges.AsDrawn(order.Who)).Append(": low $").Append(OrderChanges.Price(lows[order.Ticker].Low))
                    .Append(", at or under its buy at $").Append(OrderChanges.Price(order.Price)).Append('\n');
            }
        }
    }

    // The newest stored night before the day, whose accounts the day's checks watch.
    static async Task<DateOnly?> NightBeforeAsync(string databaseFile, DateOnly day, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT MAX(session_date) FROM bar WHERE session_date < $day;";
        select.Parameters.AddWithValue("$day", Text(day));

        return await select.ExecuteScalarAsync(cancellation) is string newest ? DateOnly.ParseExact(newest, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    // A stock's close as it traded that night and its typical daily move, as the fill step reads them, none where either is not
    // stored: the close as traded where one is stored, so a later dividend moves neither end of the range.
    // see: The pages and the fill checks compare an order's level with the session's prices as they traded, as the night's walk does
    static async Task<(double Close, double Move)?> NightOfAsync(string databaseFile, string ticker, DateOnly night, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = @"
            SELECT b.close, i.value, b.raw_close FROM bar b
            JOIN indicator i ON i.ticker = b.ticker AND i.session_date = b.session_date AND i.name = $name
            WHERE b.ticker = $ticker AND b.session_date = $night AND i.value > 0;";
        select.Parameters.AddWithValue("$name", Core.Indicators.IndicatorSeries.Atr14);
        select.Parameters.AddWithValue("$ticker", ticker);
        select.Parameters.AddWithValue("$night", Text(night));

        await using var rows = await select.ExecuteReaderAsync(cancellation);

        if (!await rows.ReadAsync(cancellation))
        {
            return null;
        }

        return (Core.Prices.Statistic.FromPrice(ClosedAsTraded(Money.FromStorage(rows.GetString(0)), rows.IsDBNull(2) ? null : Money.FromStorage(rows.GetString(2)))), rows.GetDouble(1));
    }

    // A night's close as it traded that night, the stored close where no close as traded is stored.
    public static decimal ClosedAsTraded(decimal stored, decimal? traded) => traded is > 0 ? traded.Value : stored;

    // The stored sessions from a fortnight before a night on, which count the sessions a ranged order has stood.
    static async Task<IReadOnlyList<DateOnly>> SessionsAfterAsync(string databaseFile, DateOnly night, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT DISTINCT session_date FROM bar WHERE session_date >= $from ORDER BY 1;";
        select.Parameters.AddWithValue("$from", Text(night.AddDays(-14)));

        var sessions = new List<DateOnly>();

        await using var rows = await select.ExecuteReaderAsync(cancellation);

        while (await rows.ReadAsync(cancellation))
        {
            sessions.Add(DateOnly.ParseExact(rows.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return sessions;
    }

    // How many stocks the day's earlier checks asked the live quote for, each a symbol once a check.
    async Task<int> AskedTodayAsync(DateOnly day, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT COUNT(*) FROM (SELECT DISTINCT run_id, ticker FROM reach_check WHERE session_date = $day AND asked = 1);";
        select.Parameters.AddWithValue("$day", Text(day));

        return Convert.ToInt32(await select.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture);
    }

    // The stocks an earlier check of the day already saw reach their price, each messaged then, but for those no message tells.
    async Task<IReadOnlySet<string>> ReachedEarlierAsync(DateOnly day, Func<string, string, string, DateOnly, bool> told, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT DISTINCT index_code, who, ticker, listed FROM reach_check WHERE session_date = $day AND state = 'reached';";
        select.Parameters.AddWithValue("$day", Text(day));

        var seen = new HashSet<string>(StringComparer.Ordinal);

        await using var rows = await select.ExecuteReaderAsync(cancellation);

        while (await rows.ReadAsync(cancellation))
        {
            if (told(rows.GetString(0), rows.GetString(1), rows.GetString(2), DateOnly.ParseExact(rows.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture)))
            {
                seen.Add(rows.GetString(2));
            }
        }

        return seen;
    }

    async Task WriteAsync(string runId, DateOnly day, TimeOnly slot, IReadOnlyList<(Watched Watched, string State)> states, IReadOnlyDictionary<string, DayLow> quotes, IReadOnlyList<string> asked, bool confirmation, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
        var askedSet = asked.ToHashSet(StringComparer.Ordinal);
        var checkedAt = Instant(clock.UtcNow);

        foreach (var (watched, state) in states)
        {
            quotes.TryGetValue(watched.Ticker, out var quote);

            await using var insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = @"
                INSERT OR IGNORE INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, held_since, price, floor_price, open, low, high, last, quoted_at, state, asked, checked_at)
                VALUES ($run_id, $session, $slot, $index, $kind, $who, $ticker, $listed, $held, $price, $floor, $open, $low, $high, $last, $at, $state, $asked, $checked);";
            insert.Parameters.AddWithValue("$run_id", runId);
            insert.Parameters.AddWithValue("$session", Text(day));
            insert.Parameters.AddWithValue("$slot", ReachChecks.Key(slot));
            insert.Parameters.AddWithValue("$index", watched.Index);
            insert.Parameters.AddWithValue("$kind", watched.Kind);
            insert.Parameters.AddWithValue("$who", watched.Who);
            insert.Parameters.AddWithValue("$ticker", watched.Ticker);
            insert.Parameters.AddWithValue("$listed", Text(watched.Listed));
            insert.Parameters.AddWithValue("$held", watched.HeldSince is { } held ? Text(held) : DBNull.Value);
            insert.Parameters.AddWithValue("$price", Money.ToStorage(watched.Price));
            insert.Parameters.AddWithValue("$floor", watched.Floor is { } floor ? Money.ToStorage(floor) : DBNull.Value);
            insert.Parameters.AddWithValue("$open", quote?.Open is { } open ? Money.ToStorage(open) : DBNull.Value);
            insert.Parameters.AddWithValue("$low", quote is not null ? Money.ToStorage(quote.Low) : DBNull.Value);
            insert.Parameters.AddWithValue("$high", quote?.High is { } high ? Money.ToStorage(high) : DBNull.Value);
            insert.Parameters.AddWithValue("$last", quote?.Last is { } last ? Money.ToStorage(last) : DBNull.Value);
            insert.Parameters.AddWithValue("$at", quote is not null ? Instant(quote.At) : DBNull.Value);
            insert.Parameters.AddWithValue("$state", state);
            insert.Parameters.AddWithValue("$asked", askedSet.Contains(watched.Ticker) ? 1 : 0);
            insert.Parameters.AddWithValue("$checked", checkedAt);
            await insert.ExecuteNonQueryAsync(cancellation);

            // The confirmation writes each live rule's order as the night's order changes read it.
            if (confirmation && watched.Planned)
            {
                await using var order = connection.CreateCommand();

                order.Transaction = transaction;
                order.CommandText = @"
                    INSERT OR IGNORE INTO fill_check (run_id, session_date, index_code, who, ticker, listed, price, low, quoted_at)
                    VALUES ($run_id, $session, $index, $who, $ticker, $listed, $price, $low, $at);";
                order.Parameters.AddWithValue("$run_id", runId);
                order.Parameters.AddWithValue("$session", Text(day));
                order.Parameters.AddWithValue("$index", watched.Index);
                order.Parameters.AddWithValue("$who", watched.Who);
                order.Parameters.AddWithValue("$ticker", watched.Ticker);
                order.Parameters.AddWithValue("$listed", Text(watched.Listed));
                order.Parameters.AddWithValue("$price", Money.ToStorage(watched.Price));
                order.Parameters.AddWithValue("$low", quote is not null ? Money.ToStorage(quote.Low) : DBNull.Value);
                order.Parameters.AddWithValue("$at", quote is not null ? Instant(quote.At) : DBNull.Value);
                await order.ExecuteNonQueryAsync(cancellation);
            }
        }

        await transaction.CommitAsync(cancellation);
    }

    async Task LogAsync(string runId, DateTimeOffset started, int rows, int requests, string detail, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var insert = connection.CreateCommand();

        insert.CommandText = @"
            INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
            VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, $requests, '0', $detail);";
        insert.Parameters.AddWithValue("$run_id", runId);
        insert.Parameters.AddWithValue("$stage", Stage);
        insert.Parameters.AddWithValue("$started_at", Instant(started));
        insert.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
        insert.Parameters.AddWithValue("$rows", rows);
        insert.Parameters.AddWithValue("$requests", requests);
        insert.Parameters.AddWithValue("$detail", detail);
        await insert.ExecuteNonQueryAsync(cancellation);
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    // The order changes' reading of the accounts, handed no way to send a message, since the check sends its own.
    sealed class NoPhoneMessages : IPhoneMessageFeed
    {
        public bool CanSend => false;

        public Task<bool> SendAsync(string title, string message, CancellationToken cancellation = default) => Task.FromResult(false);
    }
}
