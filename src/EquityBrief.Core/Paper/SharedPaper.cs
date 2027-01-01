using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;

namespace EquityBrief.Core.Paper;

// One trade the shared account bought, with the strategy whose order it took.
public sealed record SharedTrade(string Family, StatementTrade Stated)
{
    // Whether its take-profit sells a part of it and keeps the rest, and none of it has sold.
    public bool TakesPartFirst { get; init; }

    // Why it sold, as its own account's record says it; none while it is held.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public string? Why { get; init; }
}

// One order that reached its price and that the shared account did not buy: whose it was, the trade it would have made, why, what it
// would have cost and the cash left then where the cash was short, and the trade that held the stock where it held it already.
public sealed record SharedPass(string Family, PaperTrade Trade, string Why, decimal Cost, decimal Cash)
{
    public string? Holder { get; init; }

    public DateOnly? HeldSince { get; init; }
}

// One strategy's orders in the shared account: how many reached their price, how many of them it bought and passed over and for what,
// how many of those bought it has sold and still holds, and what they made so far.
public sealed record SharedRow(string Family, int Reached, int Bought, int NoCash, int Held, int NoShares, int Sold, int Open, decimal Made);

// One order still waiting for its price and what the shared account would buy of it today; nothing where it holds the stock already.
public sealed record SharedWaiting(string Family, string Ticker, DateOnly Listed, decimal? Price, decimal? Floor, DateOnly? LastDay, long Shares, decimal Cost, bool HeldAlready)
{
    // Its stock's rise over the six months to the night's close, by which the cash goes to it before another; none where not known.
    public double? Rise { get; init; }
}

// What the runs of the test over past prices made of a shared account's start, and what the index's fund made of the same.
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public sealed record SharedPast(string Index, SharedRuns Runs, decimal Fund);

// An index's shared account on paper: one account that takes the orders of all six strategies from the night it opened, beside the six
// strategies' own and in none of their totals. Nothing of it is stored. It is worked from the strategies' own stored trades each time
// it is read, by the walk the test over past prices used, so its page and the night's check of the accounts can never hold two of it.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
public sealed record SharedPaper(string Index, DateOnly Night, PaperStatement Statement, IReadOnlyList<SharedTrade> Trades, IReadOnlyList<SharedPass> Passed)
{
    // The night it opens, whose orders are the first it takes and from whose close it and the fund are counted.
    public static DateOnly Opens { get; } = new(2027, 1, 4);

    public static IReadOnlyList<string> Indexes { get; } = [FundHoldings.MidCapIndex, FundHoldings.SmallCapIndex];

    // Who its cash goes to on a day it cannot buy every order: the stock that rose most over the six months to the close before.
    // see: A shared account's short cash goes to the stock that rose most over six months first
    public const SharedCash CashTo = SharedCash.Rise;

    // The six strategies whose orders it takes, in the order in which the earlier one's stock buys first where two rose alike.
    public static IReadOnlyList<string> Turns { get; } =
        [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, HeavyweightRule.Name, QualityRule.Name, ImprovingRule.Name];

    // The orders still waiting for their price, the stock that rose most over six months first.
    public IReadOnlyList<SharedWaiting> Waiting { get; init; } = [];

    // Each of its trades and of the orders it could buy as the one read of an account's orders states one, by its own shares and money:
    // what a stock's page draws under its tab, and what a trade of its own page links to.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    public IReadOnlyList<OrderStatus> States { get; init; } = [];

    public OrderStatus? StateOf(string family, string ticker, DateOnly listed) =>
        States.FirstOrDefault(state => state.Family == family && state.Ticker == ticker && state.Listed == listed);

    // The statement's own trade of one of its states, whose money every page draws.
    public StatementTrade? StatedOf(OrderStatus state) =>
        Trades.FirstOrDefault(trade => trade.Family == state.Family && trade.Stated.Trade.Ticker == state.Ticker && trade.Stated.Trade.ListedOn == state.Listed)?.Stated;

    // Who its states say placed an order: the account on its index, and after it the strategy whose order it took, two of whose orders
    // may stand in one stock at once.
    public static string AccountOn(string indexName) => Account + " on the " + indexName;

    public static string WhoOf(string family, string indexName) => AccountOn(indexName) + OrderBy + SetupNames.ShortOf(family);

    public static bool Holds(string who) => who.StartsWith(Account + " on the ", StringComparison.Ordinal);

    // The account alone of who placed a state, which its tab gathers its orders under.
    public static string AccountOf(string who) => Holds(who) && who.IndexOf(OrderBy, StringComparison.Ordinal) is > 0 and var at ? who[..at] : who;

    const string Account = "the shared account";

    const string OrderBy = ", an order of ";

    // The orders the morning's news stopped, which neither it nor the strategy's own account bought.
    public int Stopped { get; init; }

    // The most trading days Fundamentals holds a trade, which its trades do not carry; none where its setting is not read.
    public int? FundamentalsDays { get; init; }

    // What Sector heavyweights' rule on the index sells on beside a trade's stop and its take-profit.
    // see: One function states how an account sells and every page states an exit by it
    public BookSales HeavyweightSales { get; init; } = new();

    // How many of an index's orders the news ended with nothing bought, of those placed from the night the account opened.
    public static int StoppedOn(string index, IEnumerable<HeldFill> held) =>
        held.Count(order => order.Index == index && order.Listed >= Opens && order is { State: HeldFill.Ended, FilledOn: null, HeldBy: not null });

    // The company of each stock it names, by its symbol.
    public IReadOnlyDictionary<string, string?> Companies { get; init; } = new Dictionary<string, string?>(StringComparer.Ordinal);

    public static bool RunsOn(string index) => Indexes.Contains(index, StringComparer.Ordinal);

    public static bool OpenOn(string index, DateOnly night) => RunsOn(index) && night >= Opens;

    public static int TurnOf(string family) => Turns.ToList().IndexOf(family);

    // What it is worth as an order is sized from it: its cash and what the shares it holds cost.
    public decimal SizedFrom => Statement.Cash + Statement.Trades.Where(trade => trade.Open).Sum(trade => trade.Left * trade.Trade.Buy);

    // Each strategy's orders, in the pages' order, one with none among them.
    public IReadOnlyList<SharedRow> Rows =>
    [
        .. Turns.OrderBy(SetupFamilies.OrderOf).ThenBy(TurnOf).Select(family =>
        {
            StatementTrade[] bought = [.. Trades.Where(trade => trade.Family == family).Select(trade => trade.Stated)];
            string[] passed = [.. Passed.Where(pass => pass.Family == family).Select(pass => pass.Why)];

            return new SharedRow(
                family,
                bought.Length + passed.Length,
                bought.Length,
                passed.Count(why => why == PaperAccount.UnderTheCash),
                passed.Count(why => why == PaperAccount.HeldAlready),
                passed.Count(why => why == PaperAccount.NotSized),
                bought.Count(trade => !trade.Open),
                bought.Count(trade => trade.Open),
                bought.Sum(trade => trade.Result));
        }),
    ];

    // The order that buys first of those waiting it could buy; none where it could buy none.
    public SharedWaiting? FirstInLine => Waiting.FirstOrDefault(order => order.Shares > 0);

    // The whole weeks it has run by the night.
    public int Weeks => (Night.DayNumber - Opens.DayNumber) / 7;

    // Every trade of the six strategies' own accounts an order made, those of a version replaced since among them: the shared account's
    // cash bought it, so what it made stays in the account.
    static IEnumerable<(string Family, PaperTaken Taken)> Ordered(PaperWorked worked, AccountSettings settings, DateOnly night)
    {
        var sources = worked.Sources.ToDictionary(source => source.Key, StringComparer.Ordinal);

        return worked.Views
            .Where(view => view.Head && Turns.Contains(view.Family, StringComparer.Ordinal))
            .SelectMany(view => (view.Walk?.Trades ?? [])
                .Concat(sources.TryGetValue(view.Key, out var source) ? PaperBooks.EarlierWalks(source, settings, worked.Sessions, night, worked.Close).SelectMany(one => one.Walk.Trades) : [])
                .GroupBy(taken => (taken.Trade.Ticker, taken.Trade.ListedOn))
                .Select(group => (view.Family, group.First())));
    }

    // Whether a strategy's own account placed the order: it bought it, or had no cash or no size for it. One it placed none of, for a
    // stock it held or waited on or a stop too close, and one that opened under its stop, buys in no account.
    static bool Placed(PaperTaken taken) => taken.Skipped is null or PaperAccount.UnderTheCash or PaperAccount.NotSized;

    // Each stock's rise over the six months to its last close before a day, read off its closes of the year before; none where it holds
    // too few of them.
    // see: A shared account's short cash goes to the stock that rose most over six months first
    public static async Task<IReadOnlyDictionary<(string Ticker, DateOnly Before), double?>> RisesAsync(IPaperReads reads, IReadOnlyCollection<(string Ticker, DateOnly Before)> asked)
    {
        if (asked.Count == 0)
        {
            return new Dictionary<(string, DateOnly), double?>();
        }

        var closes = (await reads.ClosesAsync([.. asked.Select(one => one.Ticker).Distinct(StringComparer.Ordinal)], asked.Min(one => one.Before).AddYears(-1)))
            .OrderBy(one => one.Key.Session)
            .ToLookup(one => one.Key.Ticker, one => (one.Key.Session, Close: one.Value), StringComparer.Ordinal);

        return asked.Distinct().ToDictionary(one => one, one => SharedAccount.RiseOf([.. closes[one.Ticker].Where(close => close.Session < one.Before).Select(close => close.Close)]));
    }

    // The walk itself, off the strategies' accounts as they stand: every order placed from the night it opened that reached its price.
    // Of two of a strategy's stocks that rose alike the one its own night ranked higher buys first, and then the earlier night's.
    public static async Task<SharedWalk> WalkAsync(IPaperReads reads, PaperWorked worked, AccountSettings settings, DateOnly night)
    {
        (string Family, PaperTrade Trade)[] orders =
        [
            .. Ordered(worked, settings, night)
                .Where(one => Placed(one.Taken) && one.Taken.Trade.ListedOn >= Opens && one.Taken.Trade.ListedOn <= night)
                .Select(one => (one.Family, one.Taken.Trade)),
        ];
        var opens = await reads.OpensAsync([.. orders.Where(one => one.Trade.OrderPrice is not null).Select(one => (one.Trade.Ticker, one.Trade.Bought)).Distinct()]);

        var rises = await RisesAsync(reads, [.. orders.Select(one => (one.Trade.Ticker, one.Trade.Bought))]);

        return SharedAccount.Walk(
            settings with { PositionCap = PaperAccount.AccountCap },
            [
                .. orders.Select(one => new SharedOrder(
                    one.Trade,
                    TurnOf(one.Family),
                    -one.Trade.Place,
                    -one.Trade.ListedOn.DayNumber,
                    Rise: rises[(one.Trade.Ticker, one.Trade.Bought)],
                    AtTheOpen: BoughtAtTheOpen(one.Trade, opens.TryGetValue((one.Trade.Ticker, one.Trade.Bought), out var open) ? open : null, worked),
                    SellsAtTheClose: PaperAccount.SellsAtTheClose(one.Trade)) { PartsAtTheClose = PaperAccount.PartsSellAtTheClose(one.Trade) }),
            ],
            [.. worked.Sessions.Where(session => session >= Opens && session <= night)],
            (order, session) => worked.Close(order.Trade.Ticker, session),
            CashTo);
    }

    // Whether a trade bought at its session's open rather than at its price later in the day: every order that waits at no price does,
    // and one that waits at a price does where its stock opened at what it paid. A stored open carries the dividends paid since, so it
    // is read as it traded, by its session's own close.
    static bool BoughtAtTheOpen(PaperTrade trade, decimal? open, PaperWorked worked)
    {
        if (trade.OrderPrice is null)
        {
            return true;
        }

        if (open is not { } stored || worked.Close(trade.Ticker, trade.Bought) is not { } close || close <= 0m || worked.Traded(trade.Ticker, trade.Bought) is not { } traded)
        {
            return false;
        }

        return Math.Abs((stored * traded / close) - trade.Buy) < Cent;
    }

    const decimal Cent = 0.01m;

    // The walk as its page draws it; the stops earlier nights raised, where they are given, say what a trailing trade sold under.
    public static SharedPaper Of(string index, SharedWalk walk, PaperWorked worked, AccountSettings settings, DateOnly night, IReadOnlyList<TrailStopRow>? raised = null)
    {
        var last = walk.Days.Count > 0 ? walk.Days[^1].Session : (DateOnly?)null;
        var parts = worked.Read.Rows.Where(row => row.TakesHalf).Select(row => (row.Family, row.Ticker, Listed: row.Bought))
            .Concat(worked.Read.Planned.Where(row => row.Live && SellsAPartFirst(row)).Select(row => (row.Family, row.Ticker, row.Listed)))
            .ToHashSet();
        var name = OwnStepCandidate.NameOf(index);
        var filled = worked.Read.Planned.Where(row => row.Fill is not null).GroupBy(row => (row.Family, row.Ticker, row.Listed)).ToDictionary(group => group.Key, group => group.FirstOrDefault(row => row.Live) ?? group.First());

        SharedTrade[] trades =
        [
            .. walk.Bought.Select(one =>
            {
                var (family, trade) = (Turns[one.Order.Strategy], one.Order.Trade);
                var stated = PaperStatement.Stated(new PaperTaken(trade, one.Shares, null), last, on => on >= Opens && on <= last, worked.Close);

                return new SharedTrade(family, stated)
                {
                    TakesPartFirst = stated.Open && PartSales.Of(trade).Count == 0 && parts.Contains((family, trade.Ticker, trade.ListedOn)),
                    Why = stated.Open ? null : OrderChanges.SoldWhy(trade, trade.BookHoldings is not null, TrailStops.Before(raised, family, trade, trade.FiredOn ?? trade.Ended!.Value)),
                };
            }),
        ];

        return new SharedPaper(
            index,
            night,
            new PaperStatement(
                settings.Size,
                walk.Value ?? settings.Size,
                walk.Cash,
                [.. trades.Select(trade => trade.Stated)],
                PaperAccount.FundOver([.. worked.Sessions.Where(session => session >= Opens && session <= night)], worked.Fund).Return),
            trades,
            [
                .. walk.Orders.Where(one => one.Skipped is not null).Select(one => new SharedPass(Turns[one.Order.Strategy], one.Order.Trade, one.Skipped!, one.Cost, one.Cash)
                {
                    Holder = one.HeldBy is { } holder ? Turns[holder.Strategy] : null,
                    HeldSince = one.HeldBy?.Trade.Bought,
                }),
            ])
        {
            States = [.. walk.Bought.Select(one => (Family: Turns[one.Order.Strategy], one.Order.Trade, one.Shares)).Select(one => OrderStatuses.OfTaken(index, WhoOf(one.Family, name), one.Family, new PaperTaken(one.Trade, one.Shares, null), HowItSells.IsBook(one.Family) ? null : filled.GetValueOrDefault((one.Family, one.Trade.Ticker, one.Trade.ListedOn)), raised, night))],
        };
    }

    // Whether a plan's first sale is of a part of the trade, by the price it paid.
    static bool SellsAPartFirst(PlannedTradeRow row) =>
        row.Fill is { } fill && Statistic.FromPrice(fill) is var buy
        && PlanPoints.StopOf(row.Order.Stop, buy, row.Order.RuleStop, row.Order.ZoneStop, row.Order.TypicalDay) is { } stop && buy > stop
        && TradeExit.Of(row.Order, buy, stop).FirstIsPart;

    // The account with the orders still waiting for their price, off the one record of each order's state: those placed from the night it
    // opened, each sized as it would be bought today, with the range one that buys in a range buys in, and the one whose stock rose most
    // to the night's close first.
    public SharedPaper WithWaiting(OrderStatusBook book, PaperWorked worked, AccountSettings settings, Func<OrderStatus, BuyRange?> ranges, IReadOnlyDictionary<(string Ticker, DateOnly Before), double?> rises)
    {
        var (worth, held) = (SizedFrom, Trades.Where(trade => trade.Stated.Open).Select(trade => trade.Stated.Trade.Ticker).ToHashSet(StringComparer.Ordinal));

        int? Places(string family) => !HowItSells.IsBook(family) ? null
            : worked.Views.Where(view => view.Head && view.Family == family).SelectMany(view => view.Walk?.Trades ?? []).Select(one => one.Trade.BookHoldings).FirstOrDefault(places => places is not null) ?? PaperBooks.BookHoldings;

        var (name, ordered) = (OwnStepCandidate.NameOf(Index), book.States.Where(state => state.Family is { } family && Turns.Contains(family, StringComparer.Ordinal) && state.Listed >= Opens).ToArray());

        (OrderStatus State, PositionPlan? Plan)[] waiting =
        [
            .. ordered
                .Where(state => state.Kind == OrderStatus.Waiting)
                .OrderByDescending(state => rises.GetValueOrDefault((state.Ticker, Night.AddDays(1))) ?? double.NegativeInfinity).ThenBy(state => TurnOf(state.Family!)).ThenBy(state => state.Listed).ThenBy(state => state.Ticker, StringComparer.Ordinal)
                .Select(state => (state, (state.Price ?? worked.Close(state.Ticker, Night)) is { } at && !held.Contains(state.Ticker)
                    ? OrderChanges.PlanOf(settings, worth, at, state.Stop, Places(state.Family!))
                    : null)),
        ];

        OrderStatus Its(OrderStatus state) => state with { Who = WhoOf(state.Family!, name), Revision = null, Replaced = false };

        return this with
        {
            Waiting =
            [
                .. waiting.Select(one => new SharedWaiting(
                    one.State.Family!,
                    one.State.Ticker,
                    one.State.Listed,
                    one.State.Price,
                    ranges(one.State) is { Floor: { } floor } ? Statistic.ToPrice(floor) : null,
                    one.State.LastDay,
                    one.Plan?.Shares ?? 0,
                    one.Plan?.Value ?? 0m,
                    held.Contains(one.State.Ticker))
                {
                    Rise = rises.GetValueOrDefault((one.State.Ticker, Night.AddDays(1))),
                }),
            ],

            // An order it would buy nothing of is no order of its own; and while the night is still being written its trades and the orders
            // placed for it are not recorded yet, as every account's are.
            States =
            [
                .. book.Recorded ? States : OrderStatuses.Unwritten(States, Night),
                .. waiting.Where(one => one.Plan is not null).Select(one => Its(one.State) with { Shares = one.Plan!.Shares, Money = OrderStatuses.MoneyOf(one.Plan) }),
                .. ordered.Where(state => state is { Kind: OrderStatus.NotRecorded, BoughtOn: null } && !held.Contains(state.Ticker)).Select(Its),
            ],
        };
    }

    // The test over past prices ran from the start of 2019 through this day.
    public static DateOnly PastFrom { get; } = new(2019, 1, 1);

    public static DateOnly PastThrough { get; } = new(2026, 12, 29);

    // The day the last of the settings that test used began to run.
    public static DateOnly PastSettings { get; } = new(2026, 12, 31);

    // What $100,000 became in the test on each index over its 200 runs, each handing out the cash in an order drawn by chance.
    // see: A test of an account is judged by the middle of at least 100 runs and never by one
    public static decimal PastStart => 100_000m;

    public static IReadOnlyList<SharedPast> Past { get; } =
    [
        new("GSPC", new SharedRuns(200, 196_014.23m, 133_873.67m, 279_418.31m), 331_214.82m),
        new(FundHoldings.MidCapIndex, new SharedRuns(200, 281_707.20m, 170_251.62m, 437_388.28m), 242_879.62m),
        new(FundHoldings.SmallCapIndex, new SharedRuns(200, 325_411.76m, 207_671.03m, 534_030.72m), 218_463.51m),
    ];

    // The test's result on an index, none once a strategy there runs settings the test did not use.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public static SharedPast? PastOn(string index) =>
        RunningSettings.Now.Any(running => running.Index == index && Turns.Contains(running.Strategy, StringComparer.Ordinal) && running.From > PastSettings)
            ? null
            : Past.FirstOrDefault(one => one.Index == index);
}
