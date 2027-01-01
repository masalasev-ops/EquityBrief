using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;

namespace EquityBrief.Core.Paper;

// Every account's orders and trades on an index as of a night, worked once from the store's rows through the one reader: each
// live rule's and book's account walked by Paper trading's own function, each live rule's orders at a price, and each of the
// AI stock picker's accounts, its running version's, each paper version's and the trained partner's, walked as its page walks
// it. The night's order changes, the picks proof and the read surface's one read of each order's state all work the accounts
// here, so no two of them can work an account differently.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
public static class AccountOrderWork
{
    // The indices whose accounts are worked, the S&P 500's first.
    public static IReadOnlyList<string> Indices { get; } = ["GSPC", FundHoldings.MidCapIndex, FundHoldings.SmallCapIndex];

    // The sessions of the picker's picks read back: a pick holds at most a quarter, so half a year of nights covers every pick
    // still open.
    public const int PickerDays = 190;

    // Each index's orders on a night as the paper accounts hold them, with each open trailing trade's stop as the night raised
    // it, which the order changes store.
    public static async Task<(IReadOnlyList<IndexOrders> Indices, IReadOnlyList<(string Index, TrailStopRow Row)> Raised)> IndicesAsync(IPaperReads reads, DateOnly night, AccountSettings settings)
    {
        var indices = new List<IndexOrders>();
        var raised = new List<(string Index, TrailStopRow Row)>();

        foreach (var index in Indices)
        {
            var (orders, tonight) = await IndexAsync(reads, index, night, settings);

            indices.Add(orders);
            raised.AddRange(tonight.Select(row => (index, row)));
        }

        return (indices, raised);
    }

    // One index's orders on a night: the live rules' orders at a price, each live account's trades and the stocks it kept, the
    // picker's accounts and the trailing stops; with each open trailing trade's stop as the night raised it.
    public static async Task<(IndexOrders Orders, IReadOnlyList<TrailStopRow> Raised)> IndexAsync(IPaperReads reads, string index, DateOnly night, AccountSettings settings)
    {
        var name = Candidates.OwnStepCandidate.NameOf(index);
        var worked = await PaperWork.WorkAsync(reads, index, name, index is not (FundHoldings.MidCapIndex or FundHoldings.SmallCapIndex), night, settings, yours: false);
        var sources = worked.Sources.ToDictionary(source => source.Key, StringComparer.Ordinal);
        var accounts = worked.Views
            .Where(view => view.Head)
            .Select(view => new AccountOrders(
                SetupNames.WhoOf(view.Family, name),
                sources.TryGetValue(view.Key, out var source) && source.Book,
                [.. (view.Walk?.Trades ?? []).Where(taken => taken.Skipped is null).Select(taken => taken.Trade)],
                source?.Unfilled ?? [],
                view.Family)
            {
                Walked = view.Walk?.Trades ?? [],
                EarlierWalked = source is null ? [] : [.. PaperBooks.EarlierTaken(source, settings, worked.Sessions, night, worked.Close).Values],
                Revisions = source?.Revisions ?? [],
                Settings = settings,
                Worth = view.Walk is { } walk ? walk.Cash + walk.Invested : null,
            })
            .ToArray();
        var closes = worked.Closes.Where(pair => pair.Key.Session == night).ToDictionary(pair => pair.Key.Ticker, pair => pair.Value, StringComparer.Ordinal);

        // From the operator's answers of 2026-11-28, item 4: each open trailing trade's stop as tonight raised it, and the stops
        // earlier nights stored, which a sale is read against.
        // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
        var calendar = worked.Closes.Keys.Select(key => key.Session).Distinct().Order().ToArray();
        var raised = RaisedTonight(accounts, night, calendar, worked.Close, worked.Traded);
        var pickers = await PickerAccountsAsync(reads, index, name, night, settings);

        return (new IndexOrders(index, name, worked.Read.Planned, accounts, pickers.Count > 0 ? pickers[0].Orders : [], closes, await reads.TrailStopsBeforeAsync(index, night.AddDays(-PickerDays), night))
        {
            Moves = await reads.TypicalMovesAsync(night),
            PlacedOn = await PlacedOnAsync(
                reads,
                accounts
                    .Where(account => account is { Book: true, Family: not null })
                    .SelectMany(account => account.Unfilled.Where(one => one.Why == PaperAccount.Waiting && one.Listed < night && BookRanges.RangedFamily(account.Family!, one.Listed)))
                    .Select(one => (one.Ticker, one.Listed)),
                night),
            AddedLater = worked.Read.Rows
                .Where(row => row.AddedLater is not null)
                .GroupBy(row => (row.Family, row.Ticker, row.Bought))
                .ToDictionary(group => group.Key, group => (group.FirstOrDefault(row => Candidates.FamilyRecords.IsLive(row.Account)) ?? group.First()).AddedLater!),
            PickerAccounts = pickers,
            PageAccounts = await PageAccountsAsync(reads, index, name, night, settings),
        }, raised);
    }

    // The range each waiting order buys in on a night, its top the price its state names: a price strategy's as its own plan states it,
    // and a book's as the night that placed it gives it. None for an order at one price, or a book's where that night stores no close or
    // no typical move.
    public static async Task<Func<OrderStatus, BuyRange?>> RangesAsync(IPaperReads reads, IEnumerable<OrderStatus> orders, DateOnly night)
    {
        OrderStatus[] ranged = [.. orders.Where(order => order is { Kind: OrderStatus.Waiting, Ranged: true, Family: not null })];
        var books = await RangesAsync(reads, ranged.Where(OfABook).Select(order => (order.Ticker, order.Listed)), night);
        var plans = new Dictionary<(string Index, string Family, string Ticker, DateOnly Listed), BuyRange>();

        foreach (var index in ranged.Where(order => !OfABook(order)).Select(order => order.Index).Distinct(StringComparer.Ordinal))
        {
            foreach (var row in (await reads.PlannedTradesAsync(index, night)).Where(row => row.Live))
            {
                if (row.Order.Range is { } range)
                {
                    plans.TryAdd((index, row.Family, row.Ticker, row.Listed), range);
                }
            }
        }

        return order =>
            order.Family is not { } family ? null
            : OfABook(order) ? books.TryGetValue((order.Ticker, order.Listed), out var placed) ? placed : null
            : plans.TryGetValue((order.Index, family, order.Ticker, order.Listed), out var planned) ? planned : null;

        static bool OfABook(OrderStatus order) => BookRanges.RangedFamily(order.Family!, order.Listed);
    }

    // The range each book's order named buys in, whatever state it stands in, by its stock and the night that placed it.
    public static async Task<IReadOnlyDictionary<(string Ticker, DateOnly Night), BuyRange>> RangesAsync(IPaperReads reads, IEnumerable<(string Ticker, DateOnly Listed)> orders, DateOnly night)
    {
        var placed = await PlacedOnAsync(reads, orders, night);

        return placed
            .Select(pair => (pair.Key, Range: pair.Value is { } on ? BookRanges.Of(on.Close, on.Move) : null))
            .Where(one => one.Range is not null)
            .ToDictionary(one => one.Key, one => one.Range!.Value);
    }

    // What each book's order was placed on: its own night's close as the stock traded that night, and its typical daily move then,
    // both on the shares the stock trades in on the night given.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    static async Task<IReadOnlyDictionary<(string Ticker, DateOnly Night), (double Close, double Move)?>> PlacedOnAsync(IPaperReads reads, IEnumerable<(string Ticker, DateOnly Listed)> waiting, DateOnly night)
    {
        var placed = new Dictionary<(string Ticker, DateOnly Night), (double Close, double Move)?>();

        foreach (var orders in waiting.GroupBy(one => one.Listed, one => one.Ticker))
        {
            string[] tickers = [.. orders.Distinct(StringComparer.Ordinal)];
            var closes = await reads.ClosesAsync(tickers, orders.Key);
            var traded = await reads.TradedClosesAsync(tickers, orders.Key);
            var moves = await reads.TypicalMovesAsync(orders.Key);

            foreach (var ticker in tickers)
            {
                (DateOnly Session, double Close, double Traded)[] since =
                [
                    .. closes.Where(pair => pair.Key.Ticker == ticker && pair.Key.Session <= night).OrderBy(pair => pair.Key.Session)
                        .Select(pair => (pair.Key.Session, Statistic.FromPrice(pair.Value), traded.TryGetValue(pair.Key, out var asTraded) ? Statistic.FromPrice(asTraded) : 0)),
                ];

                if (since.Length == 0 || since[0].Session != orders.Key || !moves.TryGetValue(ticker, out var move))
                {
                    placed[(ticker, orders.Key)] = null;

                    continue;
                }

                var splits = AsTraded.SplitsAfter([.. since.Select(one => (one.Close, one.Traded))])[0];

                placed[(ticker, orders.Key)] = ((since[0].Traded > 0 ? since[0].Traded : since[0].Close) * splits, move * splits);
            }
        }

        return placed;
    }

    // Each live rule's open trailing trades with the stop tonight raised each to, its earlier revisions' trades among them under the
    // rule's family, as each is sold by.
    // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
    public static IReadOnlyList<TrailStopRow> RaisedTonight(IEnumerable<AccountOrders> accounts, DateOnly night, IReadOnlyList<DateOnly> calendar, Func<string, DateOnly, decimal?> close, Func<string, DateOnly, decimal?>? traded) =>
        [.. accounts.Where(account => !account.Book && account.Family is not null).SelectMany(account => TrailStops.Of(account.Family!, account.EveryTaken(), night, calendar, close, traded))];

    // The picker's accounts on the index, each its own: its running version's under "the AI stock picker", each paper
    // version's under its own name and the trained partner's, each walked as its page walks it; an account with no pick none.
    // see: The order changes and Reached today draw each account in a section of its own, the rules first
    // From a night given in place of the window, every pick from it is read; and each account walked is handed to the list given
    // with its picks, its orders and its walk.
    public static async Task<IReadOnlyList<PickerAccountOrders>> PickerAccountsAsync(IPaperReads reads, string index, string name, DateOnly night, AccountSettings settings, DateOnly? from = null, ICollection<PickerWalked>? walked = null)
    {
        var accounts = new List<PickerAccountOrders>();
        var (running, worth) = await PickerWalkedAsync(reads, index, night, settings: settings, from: from, key: PickerWalked.Running, walked: walked);

        accounts.Add(new PickerAccountOrders(OrderChanges.Picker + " on the " + name, running, settings, worth));

        foreach (var number in await reads.PaperVersionsAsync(index, from ?? night.AddDays(-PickerDays), night))
        {
            var (orders, paperWorth) = await PickerWalkedAsync(reads, index, night, suffix: Suffix(number), settings: settings, from: from, key: PickerWalked.PaperKey(number), walked: walked);

            if (orders.Count > 0)
            {
                accounts.Add(new PickerAccountOrders(OrderChanges.VersionWho(number, name), orders, settings, paperWorth));
            }
        }

        var (partner, partnerWorth) = await PickerWalkedAsync(reads, index, night, partner: true, settings: settings, from: from, key: PickerWalked.PartnerKey, walked: walked);

        if (partner.Count > 0)
        {
            accounts.Add(new PickerAccountOrders(OrderChanges.PartnerWhoOn(name), partner, settings, partnerWorth));
        }

        return accounts;
    }

    // The run ending a paper version's picks are stored under.
    public static string Suffix(int number) => FormattableString.Invariant($"-paper-{number}");

    // One picker account's picks, the running version's, a paper version's by its run's ending, or the partner's, each placed
    // in its range with its round trip read off the member readings' cost; and where settings are given the account walked as
    // its page walks it, each pick's shares or why it bought none, with the account's worth after its last session.
    // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
    public static async Task<(IReadOnlyList<PickerOrder> Orders, decimal? Worth)> PickerWalkedAsync(IPaperReads reads, string index, DateOnly night, bool partner = false, string? suffix = null, AccountSettings? settings = null, Action<PaperWalk, PaperWalk>? walks = null, DateOnly? from = null, string? key = null, ICollection<PickerWalked>? walked = null)
    {
        var picks = await reads.PickerPicksAsync(index, from ?? night.AddDays(-PickerDays), night, suffix, partner);

        if (picks.Count == 0)
        {
            return ([], null);
        }

        var live = picks.OrderByDescending(pick => pick.Night).First().Key;

        return await WalkedAsync(reads, index, [.. picks.Where(pick => pick.Key == live)], night, partner, settings, walks, key, walked);
    }

    // The picker page's own accounts on the index: each earlier prompt version of its running standing, its picks in the best
    // quarter, each worked by the function the running version's account is, under the settings it is sized on.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public static async Task<IReadOnlyList<PickerAccountOrders>> PageAccountsAsync(IPaperReads reads, string index, string name, DateOnly night, AccountSettings settings, DateOnly? from = null, ICollection<PickerWalked>? walked = null)
    {
        var picks = await reads.PickerRankedPicksAsync(index, from ?? night.AddDays(-PickerDays), night);

        if (picks.Count == 0)
        {
            return [];
        }

        var newest = picks.OrderByDescending(pick => pick.Night).First().Key;
        var accounts = new List<PickerAccountOrders>();

        foreach (var earlier in picks.Where(pick => pick.Key != newest && pick.InQuarter).GroupBy(pick => pick.Key, StringComparer.Ordinal).OrderBy(group => group.Min(pick => pick.Night)))
        {
            var (orders, worth) = await WalkedAsync(reads, index, [.. earlier], night, false, settings, null, PickerWalked.EarlierKey(earlier.Key), walked);

            accounts.Add(new PickerAccountOrders(OrderChanges.EarlierWho(earlier.Key, name), orders, settings, worth));
        }

        return accounts;
    }

    // The fixed 5 of the version that ran as it was stopped, every pick its second round ranked, as its stop left it: none where that
    // version picked nothing before the session it closed on. The nightly audit reads it and so does the one page of older versions,
    // which is handed its walk, and no count does.
    // see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled
    // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
    public static async Task<PickerAccountOrders?> StoppedFixedFiveAsync(IPaperReads reads, string index, string name, DateOnly night, AccountSettings settings, DateOnly? from = null, ICollection<PickerWalked>? walked = null)
    {
        StoredPick[] picks = [.. (await reads.PickerRankedPicksAsync(index, from ?? night.AddDays(-PickerDays), night)).Where(pick => pick.Night < StoppedFixedFive.ClosesOn)];

        if (picks.Length == 0)
        {
            return null;
        }

        var newest = picks.OrderByDescending(pick => pick.Night).First().Key;
        var (orders, worth) = await WalkedAsync(reads, index, [.. picks.Where(pick => pick.Key == newest)], night, false, settings, null, walked: walked, stopped: StoppedFixedFive.ClosesOn);

        return new PickerAccountOrders(OrderChanges.FixedFiveWho(newest, name), orders, settings, worth);
    }

    // One picker account's picks placed and walked, and for one that was stopped each as its stop left it.
    static async Task<(IReadOnlyList<PickerOrder> Orders, decimal? Worth)> WalkedAsync(IPaperReads reads, string index, IReadOnlyList<StoredPick> kept, DateOnly night, bool partner, AccountSettings? settings, Action<PaperWalk, PaperWalk>? walks, string? key = null, ICollection<PickerWalked>? walked = null, DateOnly? stopped = null)
    {
        string[] tickers = [.. kept.Select(pick => pick.Ticker).Distinct(StringComparer.Ordinal)];
        var bars = await reads.PickerBarsAsync(tickers, kept.Min(pick => pick.Night), night);
        var costs = await reads.PickerCostsAsync(tickers, kept.Min(pick => pick.Night));
        var dividends = await reads.DividendsAsync(tickers, kept.Min(pick => pick.Night));
        var deals = await reads.StockDealsAsync();
        var left = await reads.LeftAsync(index);
        var sessions = bars.Values.SelectMany(list => list.Select(row => row.Session)).Distinct().Order().ToArray();

        decimal? RoundTrip(string ticker, DateOnly on, decimal buy) =>
            costs.TryGetValue((ticker, on), out var percent) ? PaperAccount.RoundTripOf(buy, null, null, null, percent, true, null) : null;

        var orders = new List<PickerOrder>();

        foreach (var pick in kept)
        {
            var picked = bars.TryGetValue(pick.Ticker, out var rows) ? rows.ToList().FindIndex(row => row.Session == pick.Night) : -1;

            // The pick's close and typical move are read on its night's shares, and its bars on the newest's: a split since the
            // night carries the two onto the bars' shares, so the range, the risk and the stop stand on the shares it fills on.
            // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
            var splits = picked < 0 ? 1 : rows![picked].Splits;
            var close = splits == 1 ? pick.Close : Statistic.ToPrice(Statistic.FromPrice(pick.Close) * splits);
            var typical = pick.Typical * splits;
            var range = JudgeAccounts.RangeOf(pick.Night, close, typical);
            var distance = partner ? PartnerPicks.StopMoves * typical : JudgeAccounts.RiskOf(pick.Hold, typical);
            decimal? stop = range is { } at && distance is { } away ? Statistic.ToPrice(at.Ceiling - away) : null;

            if (picked < 0)
            {
                orders.Add(new PickerOrder(pick.Ticker, pick.Night, range, null, null, null) { Stop = stop, BuysFrom = pick.BuysFrom });

                continue;
            }

            // Bought from the first open after its run stored it.
            // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
            var after = rows!.Skip(picked).ToArray();
            var held = PickerMorning.BuyingFrom(new JudgeBars([.. after.Select(row => row.Session)], [.. after.Select(row => row.Open)], [.. after.Select(row => row.Close)], [.. after.Select(row => row.Low)])
            {
                Splits = splits,
                Dividends = TradeDividends.OnTheNewestShares(dividends.GetValueOrDefault(pick.Ticker), [.. rows!.Select(row => row.Session)], [.. rows!.Select(row => row.Splits)]),
                Deals = OrderNews.StockDeals.Of(deals, pick.Ticker),
                LeavesOn = left.TryGetValue(pick.Ticker, out var day) ? LeftItsIndex.SoldOn(day, sessions) : null,
            }, pick.BuysFrom);
            var placed = JudgeAccounts.Placed(pick.Ticker, pick.Rank, pick.Hold, pick.Shape, pick.Typical, held, buy => RoundTrip(pick.Ticker, pick.Night, buy), JudgeAccounts.WidthsOn(pick.Night), partner ? PartnerPicks.StopMoves : null);

            placed = stopped is { } closesOn ? StoppedFixedFive.Of(placed, held, closesOn) : placed;

            orders.Add(new PickerOrder(pick.Ticker, pick.Night, range, placed.Trade, placed.NotBought, placed.DecidedOn) { Stop = placed.Trade?.Stop ?? stop, BuysFrom = pick.BuysFrom });
        }

        if (settings is null)
        {
            return (orders, null);
        }

        // The account walked over every session its stocks' bars hold from its first night, as its page walks it.
        var closes = bars.ToDictionary(pair => pair.Key, pair => pair.Value.ToDictionary(row => row.Session, row => row.Close), StringComparer.Ordinal);

        decimal? Close(string ticker, DateOnly session) =>
            closes.TryGetValue(ticker, out var held) && held.TryGetValue(session, out var close) ? Statistic.ToPrice(close) : null;

        PaperTrade[] trades = [.. orders.Where(order => order.NotBought is null).Select(order => order.Trade).OfType<PaperTrade>()];
        var walk = PickerAccounts.Walk(settings, trades, sessions, Close, [.. orders.Where(order => order.Trade is null).Select(order => new PaperOrder(order.Ticker, order.Night, OrderChanges.DecidedOn(order)))]);

        PickerOrder Walked(PickerOrder order) =>
            order.Trade is { } trade && walk.Trades.FirstOrDefault(one => one.Trade.Ticker == trade.Ticker && one.Trade.Bought == trade.Bought && one.Trade.Place == trade.Place) is { } taken
                ? order with { Shares = taken.Skipped is null ? taken.Shares : null, Skipped = taken.Skipped }
                : order;

        walks?.Invoke(walk, PickerAccounts.Before(settings, trades, sessions, Close));

        IReadOnlyList<PickerOrder> placedOrders = [.. orders.Select(Walked)];

        walked?.Add(new PickerWalked(key ?? PickerWalked.Running, kept, placedOrders, walk, partner));

        return (placedOrders, walk.Cash + walk.Invested);
    }
}

// One AI stock picker account as the night works it: its key, its picks, each pick's order in the same order, and its walk.
public sealed record PickerWalked(string Key, IReadOnlyList<StoredPick> Picks, IReadOnlyList<PickerOrder> Orders, PaperWalk Walk, bool Partner)
{
    public const string Running = "picker";

    public const string PartnerKey = "picker partner";

    public static string PaperKey(int number) => FormattableString.Invariant($"picker paper {number}");

    // An earlier prompt version's account by its prompt, the key the page names its version by.
    public static string EarlierKey(string prompt) => "picker earlier " + prompt;
}
