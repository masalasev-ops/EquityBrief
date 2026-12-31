using System.Globalization;
using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// One line of a night's order changes: its list, the index, who placed it, the stock and its words, every price in it
// read from the paper account's own rows.
public sealed record OrderChange(string List, string Index, string Who, string Ticker, string Words)
{
    // The line with its shares and money, which the page and the stored rows draw; the phone message keeps `Words`, which
    // carries no account's size.
    // see: Phone messages go through ntfy on a topic only the secrets file holds and carry tickers, prices and dates alone
    public string? Sized { get; init; }

    public string Shown => Sized ?? Words;

    // The line as its table draws it, none for a line written before the tables.
    // see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker
    public OrderRow? Row { get; init; }

    // The company the page names beneath the stock, read when the page reads the line.
    public string? Company { get; init; }
}

// One account's orders as the night's order changes read them: who it is, by its setup and index; whether a book's; each
// trade the account's walk took, a trade it skipped for want of cash being no order; and each stock it kept that no fill
// bought, with the night that listed it and why.
public sealed record AccountOrders(string Who, bool Book, IReadOnlyList<PaperTrade> Taken, IReadOnlyList<(string Ticker, DateOnly Listed, string Why)> Unfilled, string? Family = null)
{
    // The account's walk, each trade with the shares it bought or why it bought none, which every line reads, and the
    // settings and worth a new order is sized on.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    public IReadOnlyList<PaperTaken> Walked { get; init; } = [];

    // Its rule's earlier revisions' trades as each revision's own account took them, the shares each bought or why it bought none.
    // see: Every open trade states the shares and money of the account that bought it, an earlier revision's walked as its own
    public IReadOnlyList<PaperTaken> EarlierWalked { get; init; } = [];

    // Each of its earlier revisions' trades that the running revision's walk does not hold, with the revision that listed it,
    // which the fill checks watch, the night raises a trailing stop on and the order changes name a buy or a sale of, as the
    // running revision's own.
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    public IReadOnlyList<(PaperTaken Taken, string Revision)> Earlier()
    {
        var own = Walked.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet();

        return [.. EarlierWalked.Where(one => !own.Contains((one.Trade.Ticker, one.Trade.ListedOn))).Select(one => (one, PaperBooks.VersionAt(Revisions, one.Trade.ListedOn)))];
    }

    // Every trade the running revision's walk bought, and after them each its earlier revisions' own accounts bought apart from it.
    public IReadOnlyList<PaperTrade> EveryTaken() =>
        [.. Taken, .. Earlier().Where(one => one.Taken.Skipped is null).Select(one => one.Taken.Trade)];

    // Its rule's revisions up to the running one, the running one last, which every state names the revision that listed it by.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    public IReadOnlyList<RevisionView> Revisions { get; init; } = [];

    public AccountSettings? Settings { get; init; }

    public decimal? Worth { get; init; }

    // The shares the walk bought of a trade, none where it bought none.
    public long? SharesOf(PaperTrade trade) =>
        Walked.FirstOrDefault(one => one.Trade.Ticker == trade.Ticker && one.Trade.Bought == trade.Bought && one.Trade.Place == trade.Place) is { Skipped: null } taken ? taken.Shares : null;
}

// One of the AI stock picker's picks as its account trades it: the stock, its night, the range it buys in or none for one
// bought at the open, the trade its range made or none, and the side of its range it opened on with the session that was
// known, where its range did not buy it; the shares its account bought, or why its account bought none where its range
// bought it; and the stop it is placed with.
public sealed record PickerOrder(string Ticker, DateOnly Night, BuyRange? Range, PaperTrade? Trade, string? NotBought, DateOnly? NotBoughtOn)
{
    public long? Shares { get; init; }

    public string? Skipped { get; init; }

    public decimal? Stop { get; init; }

    // The first open after its run stored it, which it buys from, none where it buys at the open after its night.
    public DateOnly? BuysFrom { get; init; }
}

// One of the picker's accounts on an index: who it is, its orders, and the settings and worth a new order is sized on. The
// running version's, each paper version's and the trained partner's are each an account of their own.
// see: The order changes and Reached today draw each account in a section of its own, the rules first
public sealed record PickerAccountOrders(string Who, IReadOnlyList<PickerOrder> Orders, AccountSettings? Settings = null, decimal? Worth = null);

// One index's orders on a night: its code and name, its live rules' orders at a price, each live account's, the picker's,
// each stock's close on the night, and the trailing stops the nights stored. A waiting order's distance is read in the typical
// daily move its plan was placed with, as its fill odds read the ledger's past orders.
public sealed record IndexOrders(
    string Index,
    string Name,
    IReadOnlyList<PlannedTradeRow> Planned,
    IReadOnlyList<AccountOrders> Accounts,
    IReadOnlyList<PickerOrder> Picker,
    IReadOnlyDictionary<string, decimal> Closes,
    IReadOnlyList<TrailStopRow>? Raised = null)
{
    // The picker's accounts on the index, each its own: its running version's, read from `Picker` where this is not given,
    // each paper version's and the trained partner's.
    // see: The order changes and Reached today draw each account in a section of its own, the rules first
    public IReadOnlyList<PickerAccountOrders>? PickerAccounts { get; init; }

    // The accounts the AI stock picker's page draws beside those, each earlier version of its running standing, worked by the same
    // function and answered by the one read of each order's state, and never listed among the order changes, which place none of
    // their orders. The fixed 5 that was stopped is none of them.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public IReadOnlyList<PickerAccountOrders> PageAccounts { get; init; } = [];

    // Each stock's typical daily move on the night, which a live book's buy in its range reads its range from.
    public IReadOnlyDictionary<string, double> Moves { get; init; } = new Dictionary<string, double>(StringComparer.Ordinal);

    // The stop and the take-profit the rules restart gave each book's holding after the night, by its family, stock and the night
    // that chose it.
    public IReadOnlyDictionary<(string Family, string Ticker, DateOnly Listed), AddedExit> AddedLater { get; init; } = new Dictionary<(string, string, DateOnly), AddedExit>();

    // The close and the typical daily move each book's order placed before the night and still waiting was placed on, its own
    // night's as the stock traded then on the shares it trades in now; none where that night stores either no close or no move.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public IReadOnlyDictionary<(string Ticker, DateOnly Night), (double Close, double Move)?> PlacedOn { get; init; } = new Dictionary<(string, DateOnly), (double, double)?>();

    // A live book's buy as its range from the close of the night that placed it, that night's own and never a later one's; none
    // before the first ranged night or with no close or move read.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    public BuyRange? RangeOf(string? family, string ticker, DateOnly night) =>
        family is null || !BookRanges.RangedFamily(family, night) ? null
        : PlacedOn.TryGetValue((ticker, night), out var placed) ? placed is { } on ? BookRanges.Of(on.Close, on.Move) : null
        : Closes.TryGetValue(ticker, out var close) && Moves.TryGetValue(ticker, out var move) ? BookRanges.Of(Statistic.FromPrice(close), move)
        : null;
}

// One order the 4:30 pm check read as filled, or one it watched and read no quote for: the index, who placed it, the stock, the
// night it was placed, its buy price and the day's low the live quote read, none where none was read.
// see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
public sealed record FillCheckRow(string Index, string Who, string Ticker, DateOnly Listed, decimal Price, decimal? Low)
{
    // That morning's news kept it from buying, so its price reached is no fill the night owes.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public bool Held { get; init; }
}

// One order or trade a check of the session first read as reached: the index, what it watched, who placed it, the stock,
// the night that picked it, its price, the low or high that reached it and the check that first saw it.
public sealed record ReachedRow(string Index, string Kind, string Who, string Ticker, DateOnly Listed, decimal Price, decimal Seen, TimeOnly Slot);

// A night's order changes over the three indices, list by list.
public sealed record OrderSummary(DateOnly Night, IReadOnlyList<OrderChange> Changes, bool Checked)
{
    public IReadOnlyList<OrderChange> Of(string list) => [.. Changes.Where(change => change.List == list)];

    // The night as its message tells it: without what an earlier revision's trades did, but for one the operator marked as bought, and
    // of that one nothing where it was closed with the settings that bought it, since the operator's own trade goes on.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public OrderSummary Told(IReadOnlyList<TakenTradeRow> taken) =>
        this with
        {
            Changes =
            [
                .. Changes.Where(change => !OrderChanges.OfAnEarlierRevision(change.Words)
                    || (taken.Any(own => own.Is(change.Index, change.Who, change.Ticker)) && !change.Words.Contains(ReplacedTrades.Why, StringComparison.Ordinal))),
            ],
        };
}

// From the operator's order of 2026-11-28 each night ends with the order changes on the three indices for every live rule,
// book and the AI stock picker: the new orders to place, the fills with the exits to set, the sales, the orders that expired
// or were cancelled, and the waiting orders within one typical daily move of their buy price, each list saying none tonight
// where it holds none; and where the 4:30 pm check ran, each order it read otherwise than the night, by name. Worked from
// the paper account's own rows, one function for the page and the worker, its words holding tickers, prices and dates and
// never an account's size.
// see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
public static class OrderChanges
{
    public const string NewOrders = "new";

    public const string Filled = "filled";

    public const string Sold = "sold";

    public const string Ended = "ended";

    public const string CouldFill = "could-fill";

    public const string Differs = "differs";

    // A trade a check of the session read rising past its take-profit, said by its close; never a difference.
    public const string RoseOver = "rose-over";

    // The lists in the order the section and the message draw them, each with its heading.
    public static IReadOnlyList<(string List, string Heading)> Lists { get; } =
    [
        (NewOrders, "New orders: place these"),
        (Filled, "Filled today: their exits"),
        (Sold, "Sold today"),
        (RoseOver, "Rose past its take-profit during the day: sells only after a close at or above it"),
        (Ended, "Expired or cancelled: remove these"),
        (CouldFill, "Could fill tomorrow"),
    ];

    // The list of the orders the 4:30 pm check read otherwise than the night, drawn only where it ran.
    public const string DiffersHeading = "Where the 4:30 pm check read it otherwise";

    // Every list a line is stored in: the lists drawn every night and the check's differences.
    // see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page
    public static IReadOnlyList<string> Stored { get; } = [.. Lists.Select(list => list.List), Differs];

    public const string NoneTonight = "None tonight";

    // How a fill's and a sale's line names its price, which Reached today reads back as what the night recorded.
    public const string BoughtAt = "bought at $";

    public const string SoldAt = "sold at $";

    // How near a waiting order's buy price stands to the night's close to be listed as able to fill tomorrow: one typical
    // daily move.
    public const double CouldFillWithin = 1.0;

    public const string Picker = "the AI stock picker";

    // A buy no night's order changes told the operator to place before the open it was bought at is marked on Paper trading,
    // from the first night the order changes were owed; a buy listed before that night is never marked, since no list was
    // owed for it.
    // see: A buy no night's order changes listed before the open it was bought at is marked so on Paper trading
    public const string Untold = "Not in the order changes before the open";

    public static DateOnly FirstOwed { get; } = new(2026, 11, 27);

    // Whether a buy was told: a new order for its stock on its index in a list of the night that listed it, written before
    // the open of the session it was bought at. `told` holds each night's new orders by index and stock with the first instant
    // one was written. A buy listed before the first night owed counts as told.
    public static bool WasTold(string index, string ticker, DateOnly listed, DateTimeOffset boughtOpen, IReadOnlyDictionary<(string Index, string Ticker, DateOnly Night), DateTimeOffset> told) =>
        listed < FirstOwed
        || (told.TryGetValue((index, ticker, listed), out var written) && written < boughtOpen);

    // Whether a buy on an index was untold, given its stock, the night that listed it and the session it was bought at, that
    // session's open read in the exchange's zone; a day the exchange did not open is never untold. Every account's trades on
    // every page read it, the rules', the AI stock picker's and the trained partner's.
    public static Func<string, DateOnly, DateOnly, bool> UntoldOn(string index, IReadOnlyDictionary<(string Index, string Ticker, DateOnly Night), DateTimeOffset> told, TimeZoneInfo zone) =>
        (ticker, listed, bought) => Quotes.RegularSession.On(bought, zone) is { } session && !WasTold(index, ticker, listed, session.Open, told);

    public static OrderSummary Of(DateOnly night, DateOnly previous, IReadOnlyList<IndexOrders> indices, IReadOnlyList<FillCheckRow>? checks = null, IReadOnlyList<ReachedRow>? reached = null)
    {
        var changes = new List<OrderChange>();

        foreach (var index in indices)
        {
            changes.AddRange(OfIndex(night, previous, index));
        }

        if (checks is not null)
        {
            changes.AddRange(Compared(night, indices, checks));
        }

        if (reached is not null)
        {
            changes.AddRange(Unsold(night, indices, reached));
        }

        // A line with no figures of its own draws its rule and its words.
        return new OrderSummary(night, [.. changes.Select(change => change.Row is null ? change with { Row = new OrderRow { Rule = RuleOf(change.Who), Note = NoteOf(change.Shown, change.Ticker, change.Who) } } : change)], checks is not null);
    }

    // The rule a line names in its table: who placed it, its index and "paper only" left to the tab and the index column.
    // see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
    public static string RuleOf(string who)
    {
        if (Judge.PickerNames.Skips(who))
        {
            return Judge.PickerNames.Skipping;
        }

        var rule = who.EndsWith(PaperOnly, StringComparison.Ordinal) ? who[..^PaperOnly.Length] : who;
        var on = rule.IndexOf(" on the S&P ", StringComparison.Ordinal);

        rule = on > 0 ? rule[..on] : rule;

        return rule.Length == 0 ? rule : char.ToUpperInvariant(rule[0]) + rule[1..];
    }

    // A line's words less the stock and who placed it, which open every line.
    public static string NoteOf(string words, string ticker, string who)
    {
        var opening = ticker + ", " + who + ": ";
        var said = words.StartsWith(opening, StringComparison.Ordinal) ? words[opening.Length..] : words;

        return said.Length == 0 ? said : char.ToUpperInvariant(said[0]) + said[1..];
    }

    // An order's size on its account: its shares, what they cost, the money at risk at its stop and whether the account's cap
    // of a tenth in one stock cut it; none where the account is not read or the plan sizes no shares.
    internal static PositionPlan? PlanOf(AccountSettings? settings, decimal? worth, decimal buy, decimal? stop, int? bookHoldings = null) =>
        settings is null || worth is not { } size || size <= 0m
            ? null
            : PositionSize.Of(settings with { Size = size, PositionCap = PaperAccount.AccountCap }, buy, stop, bookHoldings, null) is { Shares: > 0 } plan ? plan : null;

    static OrderRow Sized(OrderRow row, PositionPlan? plan) =>
        plan is null
            ? row
            : row with
            {
                Shares = plan.Shares,
                Cost = plan.Value,
                Capped = plan.Capped,
                AtRisk = plan.WholeAtRisk ? null : plan.AtRisk,
                AtRiskWords = plan.WholeAtRisk ? row.AtRiskWords ?? OrderRow.SellsByItsRule : null,
            };

    // A ranged buy's small line: the limit it stands at above its top for the days after the open, or for its last day alone, and
    // its floor.
    static string RangeNote(BuyRange range, int days = BuyRanges.OrderSessions)
    {
        var top = OrderRow.Money(Statistic.ToPrice(range.Ceiling));

        return $"above it, a limit at {top} " + (days > 1 ? $"for {days.ToString(CultureInfo.InvariantCulture)} days" : "that day")
            + (range.Floor is { } floor ? $"; under {OrderRow.Money(Statistic.ToPrice(floor))}, no trade" : string.Empty);
    }

    // A waiting order as it stands on a later morning than the one its night placed it for, by its state: its price, what its
    // account would buy tonight at it, and for a book's order in its range the trading days left to it.
    // see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker
    public static OrderRow WaitingRow(OrderStatus waiting, BuyRange? range, DateOnly morning) => new()
    {
        Rule = RuleOf(waiting.Who),
        Order = waiting.Price is null ? OrderRow.BuyAtTheOpen : waiting.Ranged ? OrderRow.BuyRanged : OrderRow.BuyLimit,
        Price = waiting.Price,
        OrderNote = waiting.Ranged && range is { } placed ? RangeNote(placed, Bars.ExchangeClosures.SessionsUntil(morning, waiting.LastDay ?? morning) is { } left ? left + 1 : 1) : null,
        Shares = waiting.Shares,
        AtTheTop = waiting.Ranged,
        Cost = waiting.Shares * waiting.Price,
        AtRisk = waiting.Shares * (waiting.Price - waiting.Stop),
        AtRiskWords = waiting.Stop is null ? OrderRow.SellsByItsRule : null,
        GoodUntil = waiting.LastDay,
    };

    // A fill's row: its price, its shares and the stop and the take-profit to set, or where it places neither, the words its
    // own exit sells by with no order to place.
    static OrderRow FilledRow(string rule, PaperTrade trade, long? shares, decimal? firstPart)
    {
        var stop = PaperAccount.StopNow(trade);

        return new OrderRow
        {
            Rule = rule,
            Bought = trade.Buy,
            Shares = shares,
            Stop = stop,
            TakeProfit = trade.Target,
            TakeProfitPart = trade.Target is null || firstPart is not { } part ? null : PartSales.ShareWords(part),
            TakeProfitShares = trade.Target is null || firstPart is not { } share || shares is not { } held ? null : PartSales.SoldOf(held, share),
            ExitWords = stop is null && trade.Target is null ? NoteOf(Exits(trade), string.Empty, string.Empty) + ". " + OrderRow.NoOrderToPlace : null,
        };
    }

    // How much of a trade its first take-profit sells, none where that price sells the whole or it names none: half for a pick
    // that trails the rest, half for a book whose exit sells half, and for a rule's trade the part its plan's walk sells there.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    static decimal? FirstPartOf(IndexOrders index, AccountOrders account, PaperTrade trade) =>
        account.Book
            ? account.Family is { } book && BookExits.Of(book, index.Index).Half ? 0.5m : null
            : index.Planned.FirstOrDefault(row => row.Family == account.Family && row.Ticker == trade.Ticker && row.Listed == trade.ListedOn && row.FilledOn == trade.Bought) is { } row && PlannedTrades.ExitOf(row) is { FirstIsPart: true } exit
                ? exit.First == exit.Half ? 0.5m : 1m / (exit.Staged.Count + 1)
                : null;

    static decimal? FirstPartOf(PaperTrade pick) => pick.Trail is not null && pick.Target is not null ? 0.5m : null;

    static IEnumerable<OrderChange> OfIndex(DateOnly night, DateOnly previous, IndexOrders index)
    {
        var buying = PlannedTrades.LiveBuying(index.Planned).ToArray();
        var planned = buying.Select(row => (row.Ticker, row.Listed)).ToHashSet();
        string WhoOf(PlannedTradeRow row) => SetupNames.WhoOf(row.Family, index.Name);

        // New orders: each live rule's order at a price placed tonight, each stock a live account kept tonight for the next
        // open, and each of the picker's picks of tonight with its range.
        AccountOrders? AccountOf(string family) => index.Accounts.FirstOrDefault(account => account.Family == family);

        foreach (var row in buying.Where(row => row.Listed == night && !row.Order.PlacesNoPrice() && PlannedTrades.Price(row) is not null && NotPlacedWhy(index, row) is null).OrderBy(row => row.Place))
        {
            var price = PlannedTrades.Price(row)!.Value;
            var account = AccountOf(row.Family);
            var stop = StopFromTheBuy(row, price);
            var sized = SizeWords(account?.Settings, account?.Worth, price, stop, ranged: row.Order.Range is not null);
            var lastDay = PlannedTrades.LastDay(row.Listed, row.Order.Window);
            var last = Day(lastDay);
            var plan = PlanOf(account?.Settings, account?.Worth, price, stop);

            // One buying at the next open in a range is said as the books' orders are, sized at the most it pays.
            // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
            if (row.Order.Range is { } inRange)
            {
                var ranged = BookRanges.OrderWords(price, PlannedTrades.FloorOf(row));

                yield return new OrderChange(NewOrders, index.Index, WhoOf(row), row.Ticker, $"{row.Ticker}, {WhoOf(row)}: {ranged}")
                {
                    Sized = sized.Length > 0 ? $"{row.Ticker}, {WhoOf(row)}: {ranged}; {sized}" : null,
                    Row = Sized(new OrderRow
                    {
                        Rule = RuleOf(WhoOf(row)),
                        Order = OrderRow.BuyRanged,
                        Price = price,
                        OrderNote = RangeNote(inRange),
                        AtTheTop = true,
                        GoodUntil = lastDay,
                    }, plan),
                };

                continue;
            }

            yield return new OrderChange(NewOrders, index.Index, WhoOf(row), row.Ticker, $"{row.Ticker}, {WhoOf(row)}: buy at ${Price(price)}, last day {last}")
            {
                Sized = sized.Length > 0 ? $"{row.Ticker}, {WhoOf(row)}: buy {sized}, last day {last}" : null,
                Row = Sized(new OrderRow
                {
                    Rule = RuleOf(WhoOf(row)),
                    Order = OrderRow.BuyLimit,
                    Price = price,
                    OrderNote = index.Closes.TryGetValue(row.Ticker, out var close) && close > price
                        ? FormattableString.Invariant($"{Statistic.FromRatio(1m - (price / close)) * 100:0.0}% under the last close")
                        : null,
                    GoodUntil = lastDay,
                }, plan),
            };
        }

        foreach (var account in index.Accounts)
        {
            foreach (var (ticker, _, _) in account.Unfilled.Where(one => one.Listed == night && one.Why == PaperAccount.Waiting && !planned.Contains((one.Ticker, one.Listed))))
            {
                // A stock the account holds, or still waits on an earlier order for, is ordered no second time.
                // see: No account holds one stock twice or places an order for a stock it holds or waits on
                if (night >= OneHoldingFrom
                    && (account.Walked.Any(one => one.Skipped is null && one.Trade.Ticker == ticker && (one.Trade.Ended is null || one.Trade.Ended > night))
                        || account.Walked.Any(one => one.Trade.Ticker == ticker && one.Trade.ListedOn < night && one.Trade.Bought > night && one.Skipped is not PaperAccount.HeldAlready)
                        || account.Unfilled.Any(other => other.Ticker == ticker && other.Listed < night && other.Why == PaperAccount.Waiting)))
                {
                    continue;
                }

                // A live book's buy in its range names its price and its shares at its ceiling.
                // A book's first orders, with no trade taken yet to read its holdings off, are sized across the most holdings a
                // book can hold, as Home sizes the same buy, rather than left unsized.
                var holdings = account.Taken.Select(trade => trade.BookHoldings).FirstOrDefault(held => held is not null)
                    ?? (account.Book ? PaperBooks.BookHoldings : null);
                var ranged = account.Book ? index.RangeOf(account.Family, ticker, night) : null;
                var buy = ranged is { } range
                    ? BookRanges.OrderWords(Statistic.ToPrice(range.Ceiling), range.Floor is { } floor ? Statistic.ToPrice(floor) : null)
                    : "buy at the next open";
                var money = ranged is { } sizedRange
                    ? SizeWords(account.Settings, account.Worth, Statistic.ToPrice(sizedRange.Ceiling), null, holdings, ranged: true)
                    : index.Closes.TryGetValue(ticker, out var close) ? SizeWords(account.Settings, account.Worth, close, null, holdings, "$" + Price(close) + ", its last close") : string.Empty;
                decimal? sizedAt = ranged is { } top ? Statistic.ToPrice(top.Ceiling) : index.Closes.TryGetValue(ticker, out var last) ? last : null;
                var plan = sizedAt is { } at ? PlanOf(account.Settings, account.Worth, at, null, holdings) : null;

                yield return new OrderChange(NewOrders, index.Index, account.Who, ticker, $"{ticker}, {account.Who}: {buy}")
                {
                    Sized = money.Length > 0 ? $"{ticker}, {account.Who}: {buy}; {(ranged is null ? "about " : string.Empty)}{money}" : null,
                    Row = Sized(ranged is { } range2
                        ? new OrderRow
                        {
                            Rule = RuleOf(account.Who),
                            Order = OrderRow.BuyRanged,
                            Price = Statistic.ToPrice(range2.Ceiling),
                            OrderNote = RangeNote(range2),
                            AtTheTop = true,
                            AtRiskWords = OrderRow.SellsByItsRule,
                            GoodUntil = PlanOrderWords.LastDay(night, BuyRanges.OrderSessions),
                        }
                        : new OrderRow
                        {
                            Rule = RuleOf(account.Who),
                            Order = OrderRow.BuyAtTheOpen,
                            OrderNote = sizedAt is { } kept ? "sized at its last close of " + OrderRow.Money(kept) + "; worked again from the price paid" : null,
                            AtRiskWords = OrderRow.SellsByItsRule,
                        }, plan),
                };
            }
        }

        foreach (var picker in PickerAccountsOf(index))
        {
            foreach (var pick in picker.Orders.Where(pick => pick.Night == night && !PlacesNoOrder(picker.Orders, pick, night)))
            {
                var buy = pick.Range is { } range
                    ? BuyRanges.PlanLines(range)[0].Replace("Buys ", "buy ", StringComparison.Ordinal) + ", at the open or on a dip back to its top within " + BuyRanges.OrderSessions.ToString(CultureInfo.InvariantCulture) + " days"
                    : "buy at the next open";
                var money = pick.Range is { } top
                    ? SizeWords(picker.Settings, picker.Worth, Statistic.ToPrice(top.Ceiling), pick.Stop, price: "its top of $" + Price(Statistic.ToPrice(top.Ceiling)), ranged: true)
                    : string.Empty;
                var plan = pick.Range is { } ceiling ? PlanOf(picker.Settings, picker.Worth, Statistic.ToPrice(ceiling.Ceiling), pick.Stop) : null;

                yield return new OrderChange(NewOrders, index.Index, picker.Who, pick.Ticker, $"{pick.Ticker}, {picker.Who}: {buy}")
                {
                    Sized = money.Length > 0 ? $"{pick.Ticker}, {picker.Who}: {buy}; {money}" : null,
                    Row = pick.Range is { } range2
                        ? Sized(new OrderRow
                        {
                            Rule = RuleOf(picker.Who),
                            Order = OrderRow.BuyRanged,
                            Price = Statistic.ToPrice(range2.Ceiling),
                            OrderNote = RangeNote(range2),
                            AtTheTop = true,
                            GoodUntil = PlanOrderWords.LastDay(night, BuyRanges.OrderSessions),
                        }, plan)
                        : new OrderRow { Rule = RuleOf(picker.Who), Order = OrderRow.BuyAtTheOpen },
                };
            }
        }

        // Fills: each trade an account's walk took that bought today, with its shares and money and the stop and the
        // take-profit to set from its price; and each its walk did not buy, with why.
        foreach (var account in index.Accounts)
        {
            foreach (var trade in account.Taken.Where(trade => trade.Bought == night))
            {
                var part = FirstPartOf(index, account, trade);

                yield return new OrderChange(Filled, index.Index, account.Who, trade.Ticker, $"{trade.Ticker}, {account.Who}: {BoughtAt}{Price(trade.Buy)}; {Exits(trade, part)}")
                {
                    Sized = account.SharesOf(trade) is { } shares ? $"{trade.Ticker}, {account.Who}: {BoughtAt}{Price(trade.Buy)}; {BoughtMoney(shares, trade)}; {Exits(trade, part)}" : null,
                    Row = FilledRow(RuleOf(account.Who), trade, account.SharesOf(trade), part),
                };
            }

            foreach (var skipped in account.Walked.Where(one => one.Skipped is PaperAccount.UnderTheCash or PaperAccount.HeldAlready or OrderGates.OpenedUnder or OrderGates.BoughtTooClose && one.Trade.Bought == night))
            {
                yield return new OrderChange(Ended, index.Index, account.Who, skipped.Trade.Ticker, $"{skipped.Trade.Ticker}, {account.Who}: {NotBoughtWords(skipped.Skipped!)}")
                {
                    Row = new OrderRow { Rule = RuleOf(account.Who), Note = NotBoughtWords(skipped.Skipped!) },
                };
            }

            // An order an earlier revision placed fills under that revision's own account, and says so.
            // see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
            foreach (var (taken, revision) in account.Earlier().Where(one => one.Taken.Trade.Bought == night))
            {
                var trade = taken.Trade;

                if (taken.Skipped is null)
                {
                    var bought = $"bought {Under(revision)} at ${Price(trade.Buy)}";
                    var part = FirstPartOf(index, account, trade);

                    yield return new OrderChange(Filled, index.Index, account.Who, trade.Ticker, $"{trade.Ticker}, {account.Who}: {bought}; {Exits(trade, part)}")
                    {
                        Sized = $"{trade.Ticker}, {account.Who}: {bought}; {BoughtMoney(taken.Shares, trade)}; {Exits(trade, part)}",
                        Row = FilledRow(RuleOf(account.Who) + " " + Under(revision), trade, taken.Shares, part),
                    };
                }
                else if (taken.Skipped is PaperAccount.UnderTheCash or PaperAccount.HeldAlready or OrderGates.OpenedUnder or OrderGates.BoughtTooClose)
                {
                    yield return new OrderChange(Ended, index.Index, account.Who, trade.Ticker, $"{trade.Ticker}, {account.Who}: {NotBoughtUnder(revision, taken.Skipped)}")
                    {
                        Row = new OrderRow { Rule = RuleOf(account.Who) + " " + Under(revision), Note = NotBoughtWords(taken.Skipped) },
                    };
                }
            }
        }

        foreach (var picker in PickerAccountsOf(index))
        {
            foreach (var pick in picker.Orders.Where(pick => pick.NotBought is null && pick.Trade is { } trade && trade.Bought == night && !PlacesNoOrder(picker.Orders, pick, pick.Night)))
            {
                yield return pick.Skipped is { } why
                    ? new OrderChange(Ended, index.Index, picker.Who, pick.Ticker, $"{pick.Ticker}, {picker.Who}: {NotBoughtWords(why)}")
                    {
                        Row = new OrderRow { Rule = RuleOf(picker.Who), Note = NotBoughtWords(why) },
                    }
                    : new OrderChange(Filled, index.Index, picker.Who, pick.Ticker, $"{pick.Ticker}, {picker.Who}: {BoughtAt}{Price(pick.Trade!.Buy)}; {Exits(pick.Trade, FirstPartOf(pick.Trade))}")
                    {
                        Sized = pick.Shares is { } shares ? $"{pick.Ticker}, {picker.Who}: {BoughtAt}{Price(pick.Trade!.Buy)}; {BoughtMoney(shares, pick.Trade)}; {Exits(pick.Trade, FirstPartOf(pick.Trade))}" : null,
                        Row = FilledRow(RuleOf(picker.Who), pick.Trade!, pick.Shares, FirstPartOf(pick.Trade!)),
                    };
            }
        }

        // Sales: each trade sold today, at what price, why and what it came to, with its shares and dollars; and each that sold
        // part of itself today and holds the rest, with what it sold and the stop the rest stands at.
        foreach (var account in index.Accounts)
        {
            var parted = account.Walked.Where(one => one.Skipped is null).Select(one => (Taken: one, Revision: (string?)null))
                .Concat(account.Earlier().Where(one => one.Taken.Skipped is null).Select(one => (one.Taken, Revision: (string?)one.Revision)));

            foreach (var change in parted.Select(one => PartSold(night, index.Index, account.Who, one.Taken.Trade, one.Taken.Shares, one.Revision)).OfType<OrderChange>())
            {
                yield return change;
            }

            foreach (var trade in account.Taken.Where(trade => trade.Ended == night && trade.Sale is not null))
            {
                var raised = TrailStops.Before(index.Raised, account.Family, trade, trade.FiredOn ?? night);
                var said = SoldWords(trade, account.Who, account.Book, raised);
                var words = said + MovedInPrice(trade);
                var sized = account.SharesOf(trade) is { } shares ? said + "; " + SoldFigures(shares, trade) : null;

                yield return new OrderChange(Sold, index.Index, account.Who, trade.Ticker, words)
                {
                    Sized = sized,
                    Row = new OrderRow { Rule = RuleOf(account.Who), Shares = account.SharesOf(trade), Note = NoteOf(sized ?? words, trade.Ticker, account.Who) },
                };
            }

            // A trade an earlier revision bought sells by that revision's own plan, and its sale says which revision.
            // see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
            foreach (var (taken, revision) in account.Earlier().Where(one => one.Taken.Skipped is null && one.Taken.Trade.Ended == night && one.Taken.Trade.Sale is not null))
            {
                var trade = taken.Trade;
                var raised = TrailStops.Before(index.Raised, account.Family, trade, trade.FiredOn ?? night);
                var said = SoldWords(trade, account.Who, account.Book, raised, revision);
                var sized = said + "; " + SoldFigures(taken.Shares, trade);

                yield return new OrderChange(Sold, index.Index, account.Who, trade.Ticker, said + MovedInPrice(trade))
                {
                    Sized = sized,
                    Row = new OrderRow { Rule = RuleOf(account.Who) + " " + Under(revision), Shares = taken.Shares, Note = NoteOf(sized, trade.Ticker, account.Who) },
                };
            }
        }

        foreach (var picker in PickerAccountsOf(index))
        {
            foreach (var change in picker.Orders.Where(pick => pick is { NotBought: null, Skipped: null, Shares: not null, Trade: not null }).Select(pick => PartSold(night, index.Index, picker.Who, pick.Trade!, pick.Shares!.Value, null)).OfType<OrderChange>())
            {
                yield return change;
            }

            foreach (var pick in picker.Orders.Where(pick => pick.NotBought is null && pick.Skipped is null && pick.Shares is not null && pick.Trade is { Sale: not null } trade && trade.Ended == night))
            {
                var said = SoldWords(pick.Trade!, picker.Who, false);
                var sized = said + "; " + SoldFigures(pick.Shares!.Value, pick.Trade!);

                yield return new OrderChange(Sold, index.Index, picker.Who, pick.Ticker, said + MovedInPrice(pick.Trade!))
                {
                    Sized = sized,
                    Row = new OrderRow { Rule = RuleOf(picker.Who), Shares = pick.Shares, Note = NoteOf(sized, pick.Ticker, picker.Who) },
                };
            }
        }

        // Ended unfilled: each live rule's order at a price whose window passed or that was cancelled tonight, each stock kept for
        // the next open that its fill step bought nothing of today, and each pick its range or a buyout kept from being bought.
        foreach (var row in buying.Where(row => row.Fill is null && row.NotFilled && (row.WhyOn ?? PlannedTrades.LastDay(row.Listed, row.Order.Window)) == night))
        {
            // The order's buy price is kept beside its reason, which the "To remove" list says the window passed without reaching.
            // see: Each order to remove says in a plain sentence what happened and what to do at the broker
            yield return new OrderChange(Ended, index.Index, WhoOf(row), row.Ticker, $"{row.Ticker}, {WhoOf(row)}: {row.Why ?? PlanOrderWords.NotFilledOf(row.Order)}")
            {
                Row = new OrderRow { Rule = RuleOf(WhoOf(row)), Note = row.Why ?? PlanOrderWords.NotFilledOf(row.Order), Price = PlannedTrades.Price(row) },
            };
        }

        foreach (var account in index.Accounts)
        {
            // One its rule placed no order for had none to end.
            foreach (var (ticker, _, why) in account.Unfilled.Where(one => one.Listed == previous && one.Why is not (PaperAccount.Waiting or PaperBooks.NoOrderPlaced) && !planned.Contains((one.Ticker, one.Listed))))
            {
                yield return new OrderChange(Ended, index.Index, account.Who, ticker, $"{ticker}, {account.Who}: {why}");
            }
        }

        foreach (var picker in PickerAccountsOf(index))
        {
            foreach (var pick in picker.Orders.Where(pick => pick.NotBought is not null && pick.NotBoughtOn == night))
            {
                yield return new OrderChange(Ended, index.Index, picker.Who, pick.Ticker, $"{pick.Ticker}, {picker.Who}: {Judge.PickerNotBought.Words(pick.NotBought!)}");
            }
        }

        // Could fill tomorrow: each order still waiting tomorrow whose buy price stands within one typical daily move under the
        // night's close, nearest first.
        var near = new List<(double Moves, OrderChange Change)>();

        foreach (var row in buying.Where(row => PlannedTrades.IsWaiting(row) && !row.Order.PlacesNoPrice() && row.Listed <= night && PlannedTrades.LastDay(row.Listed, row.Order.Window) > night))
        {
            var typical = row.Order.TypicalDay;

            if (PlannedTrades.Price(row) is not { } price || !index.Closes.TryGetValue(row.Ticker, out var close) || !(typical > 0))
            {
                continue;
            }

            var moves = MovesAbove(close, price, typical);

            // From the operator's answers of 2026-11-28, item 5, the distance said in the one measure every page says it in; the
            // orders chosen are still those within a typical daily move, nearest first.
            // see: A waiting order's distance is said in one measure everywhere, the fall from its last close to its buy price
            if (moves is >= 0 and <= CouldFillWithin)
            {
                near.Add((moves, new OrderChange(CouldFill, index.Index, WhoOf(row), row.Ticker,
                    $"{row.Ticker}, {WhoOf(row)}: {PlanOrderWords.ToFall(price, close)}")));
            }
        }

        foreach (var (_, change) in near.OrderBy(one => one.Moves))
        {
            yield return change;
        }
    }

    // Why a live rule's order at a price listed on its night was not placed, none where it was: from the first night the rule
    // binds its account holds the stock or waits on an earlier order for it; or its stop sits too close under its buy price. An
    // order kept under other words is a version's a change replaced, with an account of its own, and stands against none of these.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    // see: No account holds one stock twice or places an order for a stock it holds or waits on
    // see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
    public static string? NotPlacedWhy(IndexOrders index, PlannedTradeRow row)
    {
        var night = row.Listed;

        if (night >= OneHoldingFrom
            && ((index.Accounts.FirstOrDefault(account => account.Family == row.Family) is { } account && account.Walked.Any(one => one.Skipped is null && one.Trade.Ticker == row.Ticker && one.Trade.Bought <= night && (one.Trade.Ended is null || one.Trade.Ended > night)))
                || PlannedTrades.LiveBuying(index.Planned).Any(other => other.Owner == row.Owner && other.Family == row.Family && other.Ticker == row.Ticker && other.Listed < row.Listed && DecidedOn(other) > night && !other.Order.PlacesNoPrice() && NotPlacedWhy(index, other) is null)))
        {
            return PaperAccount.HeldAlready;
        }

        return PlannedTrades.Price(row) is { } price && row.Listed >= OrderGates.TooCloseFrom && OrderGates.StopTooClose(price, StopFromTheBuy(row, price), row.Order.TypicalDay)
            ? OrderGates.TooClose
            : null;
    }

    // A pick its account holds or still waits on from the first night the rule binds places no order, so no list names it
    // and no check of the sessions after watches it.
    // see: No account holds one stock twice or places an order for a stock it holds or waits on
    public static bool PlacesNoOrder(IReadOnlyList<PickerOrder> orders, PickerOrder pick, DateOnly night) =>
        pick.Night >= OneHoldingFrom
        && orders.Any(other => other != pick && other.Ticker == pick.Ticker && other.Night < pick.Night
            && ((other.Shares is not null && other.Trade is { } held && held.Bought <= night && (held.Ended is null || held.Ended > night))
                || (DecidedOn(other) > night && !PlacesNoOrder(orders, other, other.Night))));

    // The session a pick's order was bought or ended unbought on, its last while it waits, so every night before it the account
    // waited on it whatever came of it after.
    // see: An account buys only what it ordered, so a pick of a stock it held or waited on that night is never bought by its walk
    public static DateOnly DecidedOn(PickerOrder order) =>
        order.Trade?.Bought ?? order.NotBoughtOn ?? Judge.PickerAccounts.LastDay(order.Night, order.Range is not null, order.BuysFrom);

    public static DateOnly DecidedOn(PlannedTradeRow row) =>
        row.FilledOn ?? (row.NotFilled ? row.WhyOn : null) ?? PlannedTrades.LastDay(row.Listed, row.Order.Window);

    // The stop a rule's order is sized against: the one its plan places from the price the order buys at, as its fill places
    // it; the stop its listing stored where its plan places none from the buy.
    // see: A trade is sized from the price it buys at and an order from the price it buys at with the stop its plan places from it
    public static decimal? StopFromTheBuy(PlannedTradeRow row, decimal price) => OrderGates.StopFromTheBuy(row.Order, price, row.Stop);

    // An order's shares, what it costs and its money at risk, sized on its account's
    // worth that night under its risk setting and the account's cap of a tenth in one stock: "66 shares at $111.33, about
    // $7,348, risking $996 (1% of the account)", or where the cap cuts the size "30 shares at $328.18, about $9,845, capped
    // at 10% of the account; risking $348"; a ranged buy sized at its ceiling and said to be worked again from the price
    // paid; a book's order, whose stop and take-profit are placed as it is bought, sized at its share of the account. Empty where the
    // account is not read.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public static string SizeWords(AccountSettings? settings, decimal? worth, decimal buy, decimal? stop, int? bookHoldings = null, string? price = null, bool ranged = false)
    {
        if (settings is null || worth is not { } size || size <= 0m)
        {
            return string.Empty;
        }

        var plan = PositionSize.Of(settings with { Size = size, PositionCap = PaperAccount.AccountCap }, buy, stop, bookHoldings, null);

        if (plan is not { Shares: > 0 })
        {
            return string.Empty;
        }

        var at = price ?? "$" + Price(buy);
        var shares = plan.Shares.ToString("#,0", CultureInfo.InvariantCulture);
        var cost = Dollars(plan.Value);
        var cap = (PaperAccount.AccountCap * 100).ToString("0.##", CultureInfo.InvariantCulture);
        var risk = Dollars(plan.AtRisk);
        var again = ranged ? "; the count is worked again from the price paid" : string.Empty;

        return plan.WholeAtRisk
            ? $"{shares} shares at {at}, about {cost}, {(plan.Capped ? $"capped at {cap}% of the account" : "its share of the account")}; {(bookHoldings is null ? "it places no stop" : "its stop and take-profit are " + HowItSells.SetOnceBought)}{again}"
            : plan.Capped
                ? $"{shares} shares at {at}, about {cost}, capped at {cap}% of the account; risking {risk}{again}"
                : $"{shares} shares at {at}, about {cost}, risking {risk} ({settings.RiskPercent.ToString("0.##", CultureInfo.InvariantCulture)}% of the account){again}";
    }

    // A whole-dollar figure with its thousands comma.
    public static string Dollars(decimal amount) => "$" + Math.Round(amount, 0, MidpointRounding.AwayFromZero).ToString("#,0", CultureInfo.InvariantCulture);

    // A filled trade's shares, cost and the money at risk at the stop it stands at on the shares it still holds, after its price.
    public static string BoughtMoney(long shares, PaperTrade trade) =>
        $"{shares.ToString("#,0", CultureInfo.InvariantCulture)} shares, {Dollars(shares * trade.Buy)}"
        + (PaperAccount.AtRisk(trade, shares) is { } risk ? $", risking {Dollars(risk)}" : string.Empty);

    // A sold trade's shares and what they made in dollars after the round trip, a part sold before the rest at its own price.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public static string SoldMoney(long shares, PaperTrade trade)
    {
        if (PartSales.Made(trade, shares) is not { } made)
        {
            return string.Empty;
        }

        return $"{shares.ToString("#,0", CultureInfo.InvariantCulture)} shares, {SignedFigure.Of(made, SignedFigure.Money)}";
    }

    // The same with that money over what the trade cost, the one per cent that stands beside a trade's money.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    static string SoldFigures(long shares, PaperTrade trade) =>
        SoldMoney(shares, trade) + (PartSales.Made(trade, shares) is { } made ? OfItsCost(made, StatementTrade.CostOf(trade, shares), trade.RoundTrip is not null) : string.Empty);

    static string OfItsCost(decimal made, decimal cost, bool charged) =>
        cost > 0m ? ", " + SignedFigure.Of(Statistic.FromRatio(made / cost) * 100, "0.0") + "% " + (charged ? StatementTrade.OfCostWords : StatementTrade.OfCostBeforeWords) : string.Empty;

    // A line's sale with no money beside it: how far its price moved from the buy, named so.
    static string MovedInPrice(PaperTrade trade) =>
        ", " + SignedFigure.Of(trade.Buy > 0 ? Statistic.FromRatio((trade.Sale!.Value / trade.Buy) - 1m) * 100 : 0, "0.0") + InPriceWords;

    const string InPriceWords = "% in price";

    // A sale's figures as a stored line ends on them: the move of its price an older night wrote before the money, its shares and
    // its money, and the per cent of cost a later one writes after.
    static readonly System.Text.RegularExpressions.Regex SaleFigures = new(
        @"(?:, [+-]?\d+\.\d%)?; (?<held>(?<shares>\d[\d,]*) shares, (?<made>[+-]?\$\d[\d,]*(?:\.\d{2})?))(?:, [+-]?\d+\.\d% (?<of>of cost, (?:with|before) trading costs))?$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    static readonly System.Text.RegularExpressions.Regex MoveAlone = new(@", [+-]?\d+\.\d%$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public static OrderChange SaleWithItsPerCent(OrderChange change, IReadOnlyList<OrderStatus> sold) =>
        change with
        {
            Words = SaleWithItsPerCent(change.Words, sold),
            Row = change.Row is { Note: { } note } row ? row with { Note = SaleWithItsPerCent(note, sold) } : change.Row,
        };

    // A sale's line a night stored, its per cent worded as every page words one: beside its money, that money over what the trade
    // cost, worked from the line's own money and the prices its state holds; the move of its price where the line holds no money.
    // What the trade was charged is what its money stands under the two prices and its dividends by, and a trade a part of which sold first says it
    // was charged unless a replaced revision bought it, since its one stored price cannot say. A line whose state is not found
    // among the ones its account sold of the stock that night keeps its money alone.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public static string SaleWithItsPerCent(string words, IReadOnlyList<OrderStatus> sold)
    {
        if (SaleFigures.Match(words) is not { Success: true } figures)
        {
            return MoveAlone.IsMatch(words) ? words[..^1] + InPriceWords : words;
        }

        var opening = words[..figures.Index] + "; ";
        var money = figures.Groups["held"].Value;
        var shares = long.Parse(figures.Groups["shares"].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);
        var made = decimal.Parse(figures.Groups["made"].Value.Replace("$", string.Empty, StringComparison.Ordinal), NumberStyles.Number, CultureInfo.InvariantCulture);

        if ((sold.FirstOrDefault(one => one.Shares == shares) ?? (sold.Count == 1 ? sold[0] : null)) is not { Paid: { } paid, SoldAt: { } at } state)
        {
            return opening + money;
        }

        // A night before the first that counts a trade's dividends wrote its line without them.
        // see: Paper trades count their dividends as the funds do
        var moved = state.On < TradeDividends.FirstNight ? state.Dividends : 0m;

        decimal Charge() => Math.Max(0m, (shares * (at - paid)) + state.Dividends - made - moved);

        var charged = figures.Groups["of"].Success ? figures.Groups["of"].Value == StatementTrade.OfCostWords
            : state.Reason is { } why && SaysAPartSoldFirst(why) ? !words.Contains("sold under ", StringComparison.OrdinalIgnoreCase)
            : Charge() >= LeastCharge;

        // One before the first that reads a trade's stored round trip over its own rule's risk wrote it less what it was charged then.
        // see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
        if (charged && state.On < TradeCharges.FirstNight)
        {
            moved += state.Overcharged;
        }

        return opening + TradedSales.MoneyMoved(money, moved) + OfItsCost(made + moved, (shares * paid) + (Charge() / 2m), charged);
    }

    // A stored line's money stands to the cent, so what its trade was charged is read to one.
    const decimal LeastCharge = 0.01m;

    // A trade that sold part of itself on the night and holds the rest: the price, what the part came to over the buy after its
    // round trip, the shares left and the stop they stand at; none where it sold no part that night or sold the whole.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    static OrderChange? PartSold(DateOnly night, string index, string who, PaperTrade trade, long shares, string? revision)
    {
        if (trade.Ended <= night || PartSales.Each(trade, shares).FirstOrDefault(part => part.On == night) is not { Shares: > 0 } sold)
        {
            return null;
        }

        var parts = PartSales.Of(trade);
        var share = parts.First(part => part.On == night).Sold - parts.Where(part => part.On < night).Select(part => part.Sold).DefaultIfEmpty(0m).Max();
        var left = PartSales.Left(trade, shares, night);
        var stop = PaperAccount.StopNow(trade) is { } stands ? $" with its stop at ${Price(stands)}" : string.Empty;
        var words = $"{trade.Ticker}, {who}: sold {PartSales.ShareWords(share)}{(revision is null ? string.Empty : " " + Under(revision))} at ${Price(sold.Price)} on its take-profit, and holds {(left > 0 ? "the rest" + stop : "none of it")}";
        var made = (sold.Shares * (sold.Price - trade.Buy)) - (trade.RoundTrip is { } trip ? sold.Shares * trip : 0m);
        var sized = words + FormattableString.Invariant($"; {sold.Shares:#,0} of {shares:#,0} shares, {SignedFigure.Of(made, SignedFigure.Money)}");

        return new OrderChange(Sold, index, who, trade.Ticker, words)
        {
            Sized = sized,
            Row = new OrderRow { Rule = RuleOf(who) + (revision is null ? string.Empty : " " + Under(revision)), Shares = sold.Shares, Note = NoteOf(sized, trade.Ticker, who) },
        };
    }

    // The first night an account places no order for a stock it holds or waits on.
    // see: No account holds one stock twice or places an order for a stock it holds or waits on
    public static DateOnly OneHoldingFrom { get; } = new(2026, 12, 1);

    // The picker's accounts on an index: those given, else its running version's from `Picker`.
    static IReadOnlyList<PickerAccountOrders> PickerAccountsOf(IndexOrders index) =>
        index.PickerAccounts ?? [new PickerAccountOrders(Picker + " on the " + index.Name, index.Picker)];

    // Why an account bought none of a trade its order filled, in the words every page reads.
    public static string NotBoughtWords(string skipped) => skipped switch
    {
        PaperAccount.UnderTheCash => Judge.PickerAccounts.NoCashOrder,
        PaperAccount.HeldAlready => Judge.PickerAccounts.HeldAlreadyOrder,
        _ => NotBoughtOpening + skipped,
    };

    const string NotBoughtOpening = "Not bought in your account: ";

    // The same for an order an earlier revision placed, its revision before the reason as its buys and sales name it: "not
    // bought under revision 1: no cash at the open".
    // see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
    public static string NotBoughtUnder(string revision, string skipped) =>
        $"not bought {Under(revision)}: {NotBoughtWords(skipped)[NotBoughtOpening.Length..]}";

    // How far a close stands above a buy price, in the stock's typical daily moves.
    public static double MovesAbove(decimal close, decimal price, double typical) => Statistic.FromPrice(close - price) / typical;

    // The close of a line where a check read an order's price reached and the night's bars did not fill it.
    public const string BarsDidNotFill = ", and tonight's bars did not fill it";

    // The close of a line where a check read a take-profit reached, the stock closed at or over it and its account did not sell.
    public const string NotSetToSell = ", and its account did not set it to sell at tomorrow's open";

    // The same line of a book, which sells at that close.
    public const string NotSoldAtThatClose = ", and its account did not sell it at that close";

    // A line of the night's order changes saying its bars did not act where a check read a price reached, which the account
    // audit holds to the walk's four reasons; a line naming a fill is not one.
    // see: The account audit holds each order and trade to the first session its prices as traded cross its price, and each line saying the bars did not act names one of the walk's four reasons
    public static bool SaysTheBarsDidNotAct(string words) =>
        words.EndsWith(BarsDidNotFill, StringComparison.Ordinal) || words.EndsWith(NotSetToSell, StringComparison.Ordinal) || words.EndsWith(NotSoldAtThatClose, StringComparison.Ordinal);

    // Where the 4:30 pm check read an order otherwise than the night: one it read filled that the night's bars did not fill, one
    // the night's walk filled on an earlier session's bar, and one the night filled that it did not read, each by name.
    // see: An order a night's walk fills on an earlier session is counted filled by the night's order changes, which name that session
    static IEnumerable<OrderChange> Compared(DateOnly night, IReadOnlyList<IndexOrders> indices, IReadOnlyList<FillCheckRow> checks)
    {
        foreach (var index in indices)
        {
            var buying = PlannedTrades.LiveBuying(index.Planned).ToArray();
            var watched = checks.Where(check => check.Index == index.Index).ToArray();

            foreach (var check in watched)
            {
                // A stock the check read no quote for says nothing about the night's fill, and one the news held back bought nothing
                // whatever its price did, so neither is a difference.
                if (check.Low is not { } low || check.Held)
                {
                    continue;
                }

                var filled = buying.FirstOrDefault(row => row.Ticker == check.Ticker && row.Listed == check.Listed && row.FilledOn is { } on && on <= night);
                var seen = $"{check.Ticker}, {check.Who}: the 4:30 pm check read its low at ${Price(low)}, at or under its buy at ${Price(check.Price)}";

                if (filled is null)
                {
                    yield return new OrderChange(Differs, index.Index, check.Who, check.Ticker, seen + BarsDidNotFill);
                }
                else if (filled is { FilledOn: { } earlier, Fill: { } fill } && earlier < night)
                {
                    yield return new OrderChange(Differs, index.Index, check.Who, check.Ticker,
                        FormattableString.Invariant($"{seen}; the night's walk filled it on {earlier:d MMM}'s bar at ${Price(fill)}"));
                }
            }

            foreach (var row in buying.Where(row => row.FilledOn == night && !watched.Any(check => check.Ticker == row.Ticker && check.Listed == row.Listed)))
            {
                var who = SetupNames.WhoOf(row.Family, index.Name);

                yield return new OrderChange(Differs, index.Index, who, row.Ticker, $"{row.Ticker}, {who}: filled tonight at ${Price(row.Fill!.Value)}, which the 4:30 pm check did not read");
            }
        }
    }

    // Each take-profit a check of the session read as reached that tonight's bars did not sell, by name, said by its close: a
    // trade sells only at the next open after a close at or above its take-profit, so one that closed under it is still held
    // and one that closed at or over it sells at tomorrow's open, and neither is a difference; only one that closed at or over
    // it and that its account neither sold nor set to sell is named where the night and the check differ. A trade is read off
    // its own account, by who placed it and the night that listed it, so no other account's sale of the same stock, an earlier
    // revision's among them, silences its line. The picker's walk keeps no night its exit fired on, so its trade is read off
    // that close, which is what sells it. A book selling at that close sells the whole or the half its exit sells there, so one
    // holding the rest after its half is no difference, and one that sold neither is; one selling at the next open says its half.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    static IEnumerable<OrderChange> Unsold(DateOnly night, IReadOnlyList<IndexOrders> indices, IReadOnlyList<ReachedRow> reached)
    {
        foreach (var row in reached.Where(row => row.Kind == Quotes.ReachChecks.TakeProfit))
        {
            IndexOrders[] on = [.. indices.Where(index => index.Index == row.Index)];
            PaperTrade[] picked =
            [
                .. on.SelectMany(index => PickerAccountsOf(index).Where(picker => picker.Who == row.Who).SelectMany(picker => picker.Orders).Where(pick => pick.NotBought is null && pick.Skipped is null).Select(pick => pick.Trade).OfType<PaperTrade>())
                    .Where(trade => trade.Ticker == row.Ticker && trade.ListedOn == row.Listed),
            ];
            PaperTrade[] trades =
            [
                .. on.SelectMany(index => index.Accounts.Where(account => account.Who == row.Who).SelectMany(account => account.EveryTaken()))
                    .Where(trade => trade.Ticker == row.Ticker && trade.ListedOn == row.Listed),
                .. picked,
            ];

            if (trades.Any(trade => trade.Ended == night && trade.Sale is not null))
            {
                continue;
            }

            var under = on.SelectMany(index => index.Accounts.Where(account => account.Who == row.Who).SelectMany(account => account.Earlier()))
                .FirstOrDefault(one => one.Taken.Trade.Ticker == row.Ticker && one.Taken.Trade.ListedOn == row.Listed).Revision;
            var bought = under is null ? string.Empty : $"bought {Under(under)}, ";
            var rose = $"{row.Ticker}, {row.Who}: {bought}rose past its take-profit of ${Price(row.Price)} during the day, the {Quotes.ReachChecks.Words(row.Slot)} check reading its high at ${Price(row.Seen)}";

            if (on.FirstOrDefault(index => index.Closes.ContainsKey(row.Ticker)) is not { } closedOn)
            {
                continue;
            }

            var closed = closedOn.Closes[row.Ticker];

            if (closed < row.Price)
            {
                yield return new OrderChange(RoseOver, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, under its take-profit: still held");
            }
            else if (picked.Length > 0)
            {
                yield return new OrderChange(RoseOver, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, at or over it: {PickerSells(picked[0], night)}");
            }
            else if (trades.FirstOrDefault(trade => trade.AtTheNextOpen && (trade.HalfFiredOn == night || (trade.HalfSoldOn <= night && (trade.FiredOn is null || trade.FiredOn > night)))) is { } halved)
            {
                yield return new OrderChange(RoseOver, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, at or over it: {(halved.HalfSoldOn is { } sold && sold <= night ? HalfSold(sold, null) : "half of it sells at tomorrow's open")}");
            }
            else if (HowItSells.WhoAtThatClose(row.Who, row.Listed))
            {
                yield return trades.Select(trade => trade.HalfSoldOn).FirstOrDefault(sold => sold <= night) is { } half
                    ? new OrderChange(RoseOver, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, at or over it: {HalfSold(half, night)}")
                    : new OrderChange(Differs, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, at or over it" + NotSoldAtThatClose);
            }
            else if (PartsOf(on, row) is { } parts && !trades.Any(trade => trade.FiredOn == night || trade.Ended > night))
            {
                yield return new OrderChange(RoseOver, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, at or over it: {(parts.Firing > 0m ? PartSales.ShareWords(parts.Firing) + " of it sells at tomorrow's open" : PlannedTrades.SoldInParts(parts.Sold) + ", the rest still held")}");
            }
            else if (trades.Any(trade => trade.FiredOn == night || trade.Ended > night))
            {
                yield return new OrderChange(RoseOver, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, at or over it: sells at tomorrow's open");
            }
            else
            {
                yield return new OrderChange(Differs, row.Index, row.Who, row.Ticker, $"{rose}; closed at ${Price(closed)}, at or over it" + NotSetToSell);
            }
        }
    }

    // What a rule's trade a check read has sold of itself or sells at the next open while it holds the rest, read off its plan's
    // own row; none for one that has sold no part and sells none.
    static PlanParts? PartsOf(IEnumerable<IndexOrders> on, ReachedRow read) =>
        on.SelectMany(index => index.Planned.Where(row => row.Ticker == read.Ticker && row.Listed == read.Listed && SetupNames.WhoOf(row.Family, index.Name) == read.Who))
            .OrderByDescending(row => row.Live)
            .Select(row => row.Parts)
            .FirstOrDefault(parts => parts.Sold.Count > 0 || parts.Firing > 0m);

    // What a picker's trade does after a close at or over its take-profit: a plan selling the whole sells at tomorrow's open, as
    // does any on its last day; one selling half there sells half, and holds the rest where its half has sold already.
    static string PickerSells(PaperTrade trade, DateOnly night) =>
        trade.HalfSoldOn is { } sold && sold <= night ? HalfSold(sold, null)
        : trade.Trail is not null && !(trade.Cap is { } cap && PaperAccount.HeldDays(trade.Bought, night) >= cap) ? "half of it sells at tomorrow's open"
        : "sells at tomorrow's open";

    // A trade whose half has sold, the rest still held: a book's half sold tonight sold at tonight's close.
    static string HalfSold(DateOnly sold, DateOnly? night) =>
        sold == night ? "half sold at that close, the rest still held" : $"half sold on {Day(sold)}, the rest still held";

    // A trade with no take-profit says how it sells instead: its stop raised as the price climbs, its own exit signal, or its
    // time limit; a book's that has sold half says so and what sells the rest.
    // see: One function states how an account sells and every page states an exit by it
    // see: A book holding's stop and take-profit sell at the close past them, and its order line says so
    //
    // A trade whose take-profit sells part of it says which part, and one that trails from its buy that its stop rises.
    // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
    public static string Exits(PaperTrade trade, decimal? firstPart = null)
    {
        var book = trade.BookHoldings is not null;
        var once = HowItSells.Once(book && !trade.AtTheNextOpen);
        var sells = "sells " + once;

        return (PaperAccount.StopNow(trade), trade.Target) switch
        {
            ({ } stop, null) when book && trade.HalfSoldOn is { } half => $"half sold on {Day(half)}; the rest {sells} below ${Price(stop)}",
            ({ } stop, { } target) when firstPart is { } part => $"{sells} below ${Price(stop)}{(trade.Trail is null ? string.Empty : ", a stop raised as the price climbs and never lowered")}, and {PartSales.ShareWords(part)} of it {once} at or above ${Price(target)}",
            ({ } stop, { } target) => $"{sells} below ${Price(stop)} or at or above ${Price(target)}",
            ({ } stop, null) when book => $"{sells} below ${Price(stop)}, with no take-profit",
            ({ } stop, null) when trade.Trail is not null => $"{sells} below ${Price(stop)}, a stop raised as the price climbs and never lowered, with no take-profit",
            ({ } stop, null) when trade.Exit is not null => $"{sells} below ${Price(stop)} or on its own exit signal, with no take-profit",
            ({ } stop, null) => $"{sells} below ${Price(stop)} or by its time limit, with no take-profit",
            (null, { } target) => $"{sells} at or above ${Price(target)}; it has no stop",
            _ => "it places no stop and no take-profit; its setup's own rule sells it",
        };
    }

    // Why a sale came: from the operator's answers of 2026-11-28, item 4, a trailing trade's trailing stop where it sold above
    // its first stop or a night stored its stop above that, with the stop stored the night before its sale fired; its stop
    // where it sold at or under it, its take-profit where at or over it, a book's own reason, and its time limit otherwise.
    // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
    static string SoldWords(PaperTrade trade, string who, bool book, decimal? raised = null, string? revision = null)
    {
        var sold = revision is null ? SoldAt : "sold " + Under(revision) + " at $";

        return $"{trade.Ticker}, {who}: {sold}{Price(trade.Sale!.Value)} {SoldOn(SoldWhy(trade, book, raised), PaperAccount.StopAtSale(trade), book && !trade.AtTheNextOpen)}";
    }

    // The revision a line of an earlier revision's trade names, as Paper trading's five days name it: "under revision 2". No line
    // of the running revision's says it, which is how the pages and the night's message tell the two apart.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public const string UnderRevision = "under revision ";

    public static string Under(string revision) =>
        revision.StartsWith("Revision ", StringComparison.Ordinal) ? UnderRevision + revision["Revision ".Length..] : revision;

    // Whether a line's words are of a trade an earlier revision bought or ordered.
    public static bool OfAnEarlierRevision(string words) =>
        words.Contains(UnderRevision, StringComparison.Ordinal) || words.Contains(PaperBooks.BeforeRegistration, StringComparison.Ordinal);

    // What a sold trade sold on, as its sale's line and its state name it: what its walk or the close that fired it says it
    // sold on where that is known, since a stop or a take-profit sells at the next open, which can open past it; and read off
    // its sale's price where nothing says. A trade that sold half at its take-profit names that part, its session and its
    // price, and then the rest.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public static string SoldWhy(PaperTrade trade, bool book, decimal? raised = null)
    {
        var sale = trade.Sale!.Value;

        // A walked plan's own trailing price, where no night stored its stop: one whose walk says it closed under its stop, and
        // not under a trailing price above it, sold on its stop whatever it opened at.
        raised ??= trade.GaveUpAt;

        var onItsStop = trade.EndedBy == PlanPoints.Stopped && raised is null;
        var trailing = raised is { } at ? $"its trailing stop of ${Price(at)}" : "its trailing stop";
        // A book's sale at the next open can open past the price its close was read against, so its close's own reason says which.
        // see: Fundamentals sells at the next open after the close that decides it
        var known = book ? !trade.AtTheNextOpen ? null : trade.Outcome switch
        {
            RuleWording.TakeProfit.UnderItsStop => ItsStop,
            RuleWording.TakeProfit.TookProfit => "its take-profit",
            _ => null,
        }
        : (trade.EndedBy, trade.Outcome) switch
        {
            (_, ReplacedTrades.Closed or RuleWording.IndexFamilies.LeftTheIndex) => trade.Outcome,
            (PlanPoints.Trailed, _) or (_, PaperAccount.UnderTrail) => trailing,
            (PlanPoints.Stopped, _) when trade.GaveUpAt is not null => trailing,
            (PlanPoints.Stopped, _) or (_, PaperAccount.UnderStop) => "its stop",
            (PlanPoints.Reached, _) or (_, PaperAccount.ReachedTarget) => "its take-profit",
            (PlanPoints.Timed, _) or (_, PaperAccount.TimeLimit) => "its time limit",
            (_, PaperAccount.OnItsSignal) => "its own exit signal",
            _ => null,
        };
        // A book sells a stock its rule drops wherever its close stands, so the reason its own row stores comes before one read off
        // the price: a stock that left the index at a price past its take-profit sold as it left the index.
        var why = book && SoldForAReasonOfItsOwn(trade.Outcome) ? trade.Outcome!
            : !onItsStop && PaperAccount.SoldOnItsTrail(trade, raised) && !(trade.Target is { } goal && sale >= goal) && known is null or "its stop"
            ? trailing
            : known
            ?? ((trade.Stop ?? trade.ExitStop) is { } stop && (book ? trade.RestSale ?? sale : sale) <= stop ? "its stop"
            : trade.Target is { } target && sale >= target ? "its take-profit"
            : book ? trade.Outcome is { Length: > 0 } reason ? reason : "an exit of its own"
            : trade is { Cap: { } cap, Ended: { } end } && Bars.ExchangeClosures.SessionsUntil(trade.ListedOn, trade.FiredOn ?? end) < cap ? "an exit of its own"
            : "its time limit");

        // A book's reason for the rest is a phrase of its own, "as it left the index", so it is said as a sale's is, and so is a
        // picker's account's that sold for that one.
        if ((book || why == RuleWording.IndexFamilies.LeftTheIndex) && trade is { HalfSoldOn: { } first, HalfSale: { } part })
        {
            return $"its take-profit for half, at ${Price(part)} on {Day(first)}, and the rest {SoldOn(why, PaperAccount.StopAtSale(trade), !trade.AtTheNextOpen)}" + (trade.RestSale is { } last ? $", at ${Price(last)}" : string.Empty);
        }

        if (trade.Parts.Count > 0)
        {
            return PartsWords(trade.Parts) + (trade.Parts[^1].Sold < 1m ? $", and {why} for the rest" + (PartSales.RestOf(trade) is { } left ? $", at ${Price(left)}" : string.Empty) : string.Empty);
        }

        return trade.HalfSoldOn is { } halfOn && trade.HalfSale is { } half
            ? $"its take-profit for half, at ${Price(half)} on {Day(halfOn)}, and {why} for the rest" + (trade.RestSale is { } rest ? $", at ${Price(rest)}" : string.Empty)
            : why;
    }

    // The parts a plan sold before the rest, each by its share, its price and its day. A part whose sale moves the stop on the
    // rest up to the buy is its take-profit, and one that leaves the stop where it stands is a sale price of its plan's, so a
    // reader of the words knows which stop the rest stood at.
    static string PartsWords(IReadOnlyList<PartSale> parts)
    {
        var (before, said) = (0m, new List<string>());

        foreach (var part in parts)
        {
            said.Add($"{(part.Raises ? OnItsTakeProfitFor : said.Count == 0 ? OnItsFirstPriceFor : "its next sale price for ")}{PartSales.ShareWords(part.Sold - before)}, at ${Price(part.Price)} on {Day(part.On)}");
            before = part.Sold;
        }

        return string.Join(", then ", said);
    }

    const string OnItsTakeProfitFor = "its take-profit for ";

    const string OnItsFirstPriceFor = "its first sale price for ";

    // Whether a sale's reason says a part sold that moved the stop on the rest up to the buy.
    public static bool SaysTheStopWasRaised(string why) => why.Contains(OnItsTakeProfitFor, StringComparison.Ordinal);

    public static bool SaysAPartSoldFirst(string why) => SaysTheStopWasRaised(why) || why.Contains(OnItsFirstPriceFor, StringComparison.Ordinal);

    // A book's own reasons for a sale, as its store keeps them, that "sold at $x on" does not read before, each with the words
    // that do.
    static readonly (string Reason, string Words)[] BookReasons =
    [
        (RuleWording.IndexFamilies.LeftTheIndex, "as it left the index"),
        (RuleWording.IndexFamilies.NoLongerTheLeader, "as it was no longer the leader"),
        (RuleWording.IndexFamilies.NoLongerBought, "as it was no longer among those it buys"),
        (RuleWording.IndexFamilies.RuleRetired, "as its rule retired"),
        (RuleWording.QualityFamily.NoLongerQualifies, "as it no longer qualified"),
        (RuleWording.QualityFamily.OnAFiling, "as a filing dropped its score"),
        (RuleWording.QualityFamily.UnderItsAverage, "on a close under its 200-day average"),
        (ImprovingRule.ScoreFell, "as its score fell"),
        (ImprovingRule.TimeLimit, "on its time limit"),
        (RuleWording.TakeProfit.TookProfit, "on its take-profit"),
        (ReplacedTrades.Closed, ReplacedTrades.Why),
    ];

    // Whether a book sold a stock, or the rest of one, because its rule dropped it, the stock leaving the index or the list among
    // them, and not at a price its exit placed.
    public static bool SoldForAReasonOfItsOwn(string? why) =>
        why is not null && BookReasons.Any(one => one.Reason != RuleWording.TakeProfit.TookProfit
            && (one.Reason == why || why.Contains(", and the rest " + one.Words, StringComparison.Ordinal)));

    // Why a sale came as a sentence says it after its price: "at the next open after closing under its stop of $98.50", "on its
    // take-profit", "as it left the index". The level is the stop the sale's close was under, none where the reader holds none; a
    // trailing stop's reason names its own.
    // see: A sale on a close says when it sold and names the stop it closed under
    public static string SoldOn(string why, decimal? level = null, bool atThatClose = false) =>
        ClosedUnder(why, level, atThatClose)
        ?? (RestOnAStop.Match(why) is { Success: true } half ? "on " + half.Groups["half"].Value + ClosedUnder(half.Groups["why"].Value, level, atThatClose) + half.Groups["rest"].Value
            : BookReasons.Where(one => one.Reason == why).Select(one => one.Words).FirstOrDefault() ?? "on " + why);

    static string? ClosedUnder(string why, decimal? level, bool atThatClose) =>
        why == ItsStop ? HowItSells.SoldUnder(atThatClose, why, level)
        : why == RuleWording.TakeProfit.UnderItsStop ? HowItSells.SoldUnder(atThatClose, ItsStop, level)
        : why.StartsWith(ItsTrailingStop, StringComparison.Ordinal) ? HowItSells.SoldUnder(atThatClose, why)
        : null;

    const string ItsStop = "its stop";

    const string ItsTrailingStop = "its trailing stop";

    const string StopNamed = @"(?<why>a close under its stop|its stop|its trailing stop(?: of \$[\d,]+\.\d\d)?)";

    const string PartFirst = "its (?:take-profit|first sale price) for [a-z ]+, ";

    // A part sold first and the rest on a stop, the two ways a reason has been kept saying it.
    static readonly System.Text.RegularExpressions.Regex RestOnAStop = new(@"^(?<half>" + PartFirst + @".*, and (?:the rest (?=on ))?)(?:on )?" + StopNamed + "(?<rest> for the rest.*|, at .*|)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    static readonly System.Text.RegularExpressions.Regex StoredOnAStop = new("^(?<head>.*?), on (?<why>its stop|its trailing stop.*|a close under its stop|" + PartFirst + ".*)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    static readonly System.Text.RegularExpressions.Regex LineOnAStop = new("(?<= )on " + StopNamed + "(?=[,;]|$)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A sale's stored words with such a reason after "on" said as SoldOn says it, for a record a night wrote before it did.
    public static string SaleAsDrawn(string words, decimal? level = null, bool atThatClose = false) =>
        StoredOnAStop.Match(words) is { Success: true } stopped ? stopped.Groups["head"].Value + ", " + SoldOn(stopped.Groups["why"].Value, level, atThatClose)
        : BookReasons.FirstOrDefault(one => words.EndsWith(", on " + one.Reason, StringComparison.Ordinal)) is { Reason: { } reason } found
            ? words[..^("on " + reason).Length] + found.Words
            : words;

    // The same for a sale's line a night stored, which names no level its line did not.
    public static string LineAsDrawn(string words, bool atThatClose) =>
        LineOnAStop.Replace(words, match => ClosedUnder(match.Groups["why"].Value, null, atThatClose)!);

    public const string RulesHeading = "The rules' orders";

    public const string PickerHeading = "The AI stock picker's orders";

    public const string PartnerHeading = "The trained partner's orders (paper only)";

    public const string PaperOnly = " (paper only)";

    // Words naming an account as a page or a message says them: "(paper only)" before the index, "version 1 of the AI stock
    // picker (paper only) on the S&P 600". The name an order, a check and a stored row are kept under ends with it instead,
    // and stays as it is.
    // see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
    public static string AsDrawn(string words) => Judge.PickerNames.Drawn(PaperOnlyAfterTheIndex.Replace(words, PaperOnly + "${on}"));

    static readonly System.Text.RegularExpressions.Regex PaperOnlyAfterTheIndex = new(
        @"(?<on> on the S&P \d{3}(?:, (?:its version|a fixed 5) under prompt [^\s|:]+)?) \(paper only\)",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled);

    public const string PartnerWho = "the trained partner";

    // Who a paper version of the picker is on an index, and the trained partner.
    public static string VersionWho(int made, string indexName) =>
        string.Create(CultureInfo.InvariantCulture, $"version {made} of the AI stock picker on the {indexName}{PaperOnly}");

    public static string PartnerWhoOn(string indexName) => $"{PartnerWho} on the {indexName}{PaperOnly}";

    // The picker's other accounts, each by the prompt version its picks were made under: an earlier version of the running standing,
    // and the fixed 5 that was stopped.
    public static string EarlierWho(string prompt, string indexName) => $"{Picker} on the {indexName}{EarlierUnder}{prompt}{PaperOnly}";

    public static string FixedFiveWho(string prompt, string indexName) => $"{Picker} on the {indexName}{FixedFiveUnder}{prompt}{PaperOnly}";

    // What names each in the words it is kept under.
    public const string FixedFiveUnder = ", a fixed 5 under prompt ";

    public const string EarlierUnder = ", its version under prompt ";

    // Whether an account of the picker's picks no more: a version the running one took the place of, and the fixed 5, which was stopped.
    public static bool PicksNoMore(string who) => who.Contains(FixedFiveUnder, StringComparison.Ordinal) || who.Contains(EarlierUnder, StringComparison.Ordinal);

    // The account a line belongs to, by who placed it: the rules', the picker's running versions', the trained partner's, or
    // a paper version's own under its name.
    // see: The order changes and Reached today draw each account in a section of its own, the rules first
    public static string AccountOf(string who) =>
        who.StartsWith(Picker + " on the ", StringComparison.Ordinal) ? PickerHeading
        : who.StartsWith(PartnerWho, StringComparison.Ordinal) ? PartnerHeading
        : who.EndsWith(PaperOnly, StringComparison.Ordinal) ? char.ToUpperInvariant(who[0]) + who[1..]
        : RulesHeading;

    // Each account in its own section, the rules' and the picker's always and every other where it holds a line, each with
    // every list in its order, "None tonight" under one holding none, and the check's list where it ran.
    public static IReadOnlyList<(string Account, IReadOnlyList<(string Heading, IReadOnlyList<string> Lines)> Lists)> Sections(OrderSummary summary, bool plain = false)
    {
        var others = summary.Changes.Select(change => AccountOf(change.Who)).Where(account => account is not (RulesHeading or PickerHeading)).Distinct(StringComparer.Ordinal)
            .OrderBy(account => account == PartnerHeading ? 0 : 1).ThenBy(account => account, StringComparer.Ordinal);
        string[] accounts = [RulesHeading, PickerHeading, .. others];

        return
        [
            .. accounts.Select(account =>
            {
                IReadOnlyList<string> LinesOf(string list) => [.. summary.Of(list).Where(change => AccountOf(change.Who) == account).Select(change => plain ? change.Words : change.Shown)];

                var lists = Lists.Select(list => (list.Heading, Lines: LinesOf(list.List))).ToList();

                if (summary.Checked)
                {
                    lists.Add((DiffersHeading, LinesOf(Differs)));
                }

                return (account, (IReadOnlyList<(string, IReadOnlyList<string>)>)[.. lists.Select(one => (one.Heading, one.Lines.Count == 0 ? (IReadOnlyList<string>)[NoneTonight] : one.Lines))]);
            }),
        ];
    }

    // The one phone message: the night, then each account and each of its lists under its heading.
    public static string Message(OrderSummary summary)
    {
        var text = new StringBuilder();

        text.Append("Order changes, ").Append(Day(summary.Night)).Append('\n');

        foreach (var (account, lists) in Sections(summary, plain: true))
        {
            text.Append("\n== ").Append(account).Append(" ==\n");

            foreach (var (heading, lines) in lists)
            {
                text.Append(heading).Append('\n');

                foreach (var line in lines)
                {
                    text.Append(line == NoneTonight ? line : "- " + line).Append('\n');
                }
            }
        }

        return AsDrawn(text.ToString());
    }

    public static string Price(decimal price) => price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    public static string Day(DateOnly day) => day.ToString("ddd d MMM", CultureInfo.InvariantCulture);
}
