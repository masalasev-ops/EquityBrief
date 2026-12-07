using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// What became of one order or trade of one account as of a day, the one answer every page draws: its index, who placed it, its
// stock, the night that placed it, and exactly one of waiting, bought, not bought, sold, or not recorded yet. A waiting order
// carries its buy price, none where it buys at the next open, and its last day; a bought trade the day it was bought, the
// price paid, its shares and the exits set on it; a sale the day, its price, its shares and what it sold on; a stock not
// bought the account's own reason and the day it was decided; and one the night has not finished writing the night it waits
// on. Only an account says bought, not bought or sold, and no record is never read as not bought.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public sealed record OrderStatus(string Index, string Who, string Ticker, DateOnly Listed, string Kind)
{
    public const string Waiting = "waiting";

    public const string Bought = "bought";

    public const string NotBought = "not-bought";

    public const string Sold = "sold";

    public const string NotRecorded = "not-recorded";

    public static IReadOnlyList<string> Kinds { get; } = [Waiting, Bought, NotBought, Sold, NotRecorded];

    // The live rule's family for a rule's or a book's account, none for an AI stock picker account's.
    public string? Family { get; init; }

    public decimal? Price { get; init; }

    public bool Ranged { get; init; }

    public DateOnly? LastDay { get; init; }

    // The day it was bought, sold or decided not bought; the night it waits on where not recorded yet.
    public DateOnly? On { get; init; }

    public DateOnly? BoughtOn { get; init; }

    public decimal? Paid { get; init; }

    public long? Shares { get; init; }

    public decimal? SoldAt { get; init; }

    public string? Reason { get; init; }

    // A stock not bought's reason as the account's walk names it, which a page matching the walk's own reasons reads.
    public string? RawReason { get; init; }

    // Why its account's walk bought none of a trade its rule's plan filled, as the walk names it, kept while the night is still
    // being written; none for every other order.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    public string? Untaken { get; init; }

    // Whether it is a second trade of a stock its account held already.
    // see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
    public bool BoughtAgain { get; init; }

    public string? AgainNote => BoughtAgain ? OrderStatuses.AgainWords : null;

    // The revision of its rule that listed it, "Revision 7", and whether a later revision has replaced that one; none for an
    // account no revision starts.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    public string? Revision { get; init; }

    public bool Replaced { get; init; }

    // How far its stop sat under the price it bought at, on a trade listed before the night the gate refusing a stop under half
    // a typical day began whose stop the gate would have refused; none for every other.
    public decimal? CloseStop { get; init; }

    public decimal? Stop { get; init; }

    public decimal? TakeProfit { get; init; }

    // The account's own words for its shares and money: what a buy cost and risked, or what a sale made after its round trip.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    public string? Money { get; init; }

    // Whether it is drawn among the orders still to buy: waiting, or not recorded yet while the night writes, a trade an earlier
    // night recorded as bought never.
    public bool StillToBuy => Kind == Waiting || (Kind == NotRecorded && BoughtOn is null);

    public string Words => OrderStatuses.Words(this);

    public string Label => OrderStatuses.Label(Kind);
}

// Every order and trade of every account on an index as of a day, worked from the accounts the night's order changes work,
// and the words every page draws each in. A night is recorded once its order changes, the night's last writer after the AI
// stock picker, are written for it or a later night; until then every order still waiting or placed that night and everything
// bought, sold or not bought on the day reads as not recorded yet, whatever the bars already stored say, and a page saying
// whether a trade bought earlier is still open on the day says not recorded yet too.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public static class OrderStatuses
{
    public const string WaitingLabel = "Waiting";

    public const string BoughtLabel = "Bought";

    public const string NotBoughtLabel = "Not bought";

    public const string SoldLabel = "Sold";

    public const string NotRecordedLabel = "Not recorded yet";

    // What every page says of a second trade of a stock its account held already.
    public const string AgainWords = "Bought again while the account already held this stock";

    // The key a page marks an order's or a trade's element with beside its state, which the picks proof reads back: who
    // placed it, its stock and the night that placed it.
    public static string Key(string who, string ticker, DateOnly listed) =>
        who + "|" + ticker + "|" + listed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The word a stock's page names one of its plans by in its address: who placed it, then the night it was placed.
    public static string PlanWord(string who, DateOnly listed)
    {
        var word = new System.Text.StringBuilder();

        foreach (var letter in who.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(letter))
            {
                word.Append(letter);
            }
            else if (word.Length > 0 && word[^1] != '-')
            {
                word.Append('-');
            }
        }

        return word.ToString().TrimEnd('-') + "-" + listed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public static string Label(string kind) => kind switch
    {
        OrderStatus.Waiting => WaitingLabel,
        OrderStatus.Bought => BoughtLabel,
        OrderStatus.NotBought => NotBoughtLabel,
        OrderStatus.Sold => SoldLabel,
        _ => NotRecordedLabel,
    };

    // Whether the night of a day has finished writing its records, from the first and newest nights the order changes wrote:
    // a day before the first was written before the order changes existed, and a store that never wrote them has no night
    // waiting on them.
    public static bool Recorded(DateOnly day, DateOnly? first, DateOnly? newest) =>
        newest is not { } written || day < first || day <= written;

    public static IReadOnlyList<OrderStatus> Of(IndexOrders index, DateOnly day, bool recorded)
    {
        var states = new List<OrderStatus>();
        var buying = PlannedTrades.LiveBuying(index.Planned).Where(row => row.Listed <= day).ToArray();
        var planned = buying.Select(row => (row.Family, row.Ticker, row.Listed)).ToHashSet();

        // Each live rule's order at a price: the account's walk where it holds the trade, else its plan's own fate.
        foreach (var row in buying)
        {
            var who = SetupNames.WhoOf(row.Family, index.Name);
            var account = index.Accounts.FirstOrDefault(one => one.Family == row.Family);
            var walked = account?.Walked.Concat(account.EarlierWalked).FirstOrDefault(one => one.Trade.Ticker == row.Ticker && one.Trade.ListedOn == row.Listed);
            var state = new OrderStatus(index.Index, who, row.Ticker, row.Listed, OrderStatus.Waiting) { Family = row.Family };

            if (walked is not null)
            {
                states.Add(Traded(state, walked, account!.Book, index, row.Family));
            }
            else if (OrderChanges.NotPlacedWhy(index, row) is { } unplaced)
            {
                states.Add(state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(unplaced), RawReason = unplaced, On = row.Listed });
            }
            else if (row.Fill is { } fill && row.FilledOn is { } filled)
            {
                states.Add(row.EndedOn is { } sold && row.Sale is { } sale
                    ? state with { Kind = OrderStatus.Sold, BoughtOn = filled, Paid = fill, On = sold, SoldAt = sale }
                    : state with { Kind = OrderStatus.Bought, BoughtOn = filled, Paid = fill, On = filled, Stop = PlannedTrades.StopOf(row), TakeProfit = PlannedTrades.TakeProfitOf(row) });
            }
            else if (row.NotFilled)
            {
                states.Add(state with { Kind = OrderStatus.NotBought, Reason = row.Why ?? PlanOrderWords.NotFilledOf(row.Order), RawReason = row.Why ?? PlanOrderWords.NotFilledOf(row.Order), On = row.WhyOn ?? PlannedTrades.LastDay(row.Listed, row.Order.Window) });
            }
            else
            {
                var price = PlannedTrades.Price(row);

                states.Add(Sized(
                    state with { Price = price, LastDay = PlannedTrades.LastDay(row.Listed, row.Order.Window), TakeProfit = PlannedTrades.TakeProfitOf(row) },
                    account?.Settings,
                    account?.Worth,
                    price,
                    price is { } at ? OrderChanges.StopFromTheBuy(row, at) : null));
            }
        }

        // Each live account's trades, its rule's earlier revisions' after them, and the stocks it kept for the next open or a book's
        // range, its orders at a price above.
        foreach (var account in index.Accounts)
        {
            var own = account.Walked.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet();

            foreach (var walked in account.Walked.Concat(account.EarlierWalked.Where(one => !own.Contains((one.Trade.Ticker, one.Trade.ListedOn)))).Where(one => one.Trade.ListedOn <= day && !planned.Contains((account.Family ?? string.Empty, one.Trade.Ticker, one.Trade.ListedOn))))
            {
                states.Add(Traded(new OrderStatus(index.Index, account.Who, walked.Trade.Ticker, walked.Trade.ListedOn, OrderStatus.Waiting) { Family = account.Family }, walked, account.Book, index, account.Family));
            }

            foreach (var (ticker, listed, why) in account.Unfilled.Where(one => one.Listed <= day && !planned.Contains((account.Family ?? string.Empty, one.Ticker, one.Listed))))
            {
                var state = new OrderStatus(index.Index, account.Who, ticker, listed, OrderStatus.Waiting) { Family = account.Family };
                var range = account.Book ? index.RangeOf(account.Family, ticker, listed) : null;

                states.Add(why == PaperAccount.Waiting
                    ? Sized(
                        state with
                        {
                            Price = range is { } top ? Statistic.ToPrice(top.Ceiling) : null,
                            Ranged = range is not null,
                            LastDay = PlanOrderWords.LastDay(listed, range is null ? 1 : BuyRanges.OrderSessions),
                        },
                        account.Settings,
                        account.Worth,
                        range is { } ceiling ? Statistic.ToPrice(ceiling.Ceiling) : index.Closes.TryGetValue(ticker, out var closed) ? closed : null,
                        null,
                        account.Taken.Select(trade => trade.BookHoldings).FirstOrDefault(held => held is not null) ?? (account.Book ? PaperBooks.BookHoldings : null))
                    : state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(why), RawReason = why, On = PlanOrderWords.LastDay(listed, 1) });
            }
        }

        // Each of the AI stock picker's accounts: a pick its account holds or waits on places no order; a pick its range did
        // not buy; one its account had no cash for or held already; and the rest bought or sold.
        foreach (var picker in (index.PickerAccounts ?? [new PickerAccountOrders(OrderChanges.Picker + " on the " + index.Name, index.Picker)]).Concat(index.PageAccounts))
        {
            foreach (var pick in picker.Orders.Where(pick => pick.Night <= day))
            {
                var state = new OrderStatus(index.Index, picker.Who, pick.Ticker, pick.Night, OrderStatus.Waiting);

                if (OrderChanges.PlacesNoOrder(picker.Orders, pick, pick.Night))
                {
                    states.Add(state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(PaperAccount.HeldAlready), RawReason = PaperAccount.HeldAlready, On = pick.Night });
                }
                else if (pick.NotBought is { } side)
                {
                    states.Add(state with { Kind = OrderStatus.NotBought, Reason = BuyRanges.NotBoughtWords(side), RawReason = side == BuyRanges.Above ? Judge.JudgeAccounts.OpenedAbove : Judge.JudgeAccounts.OpenedBelow, On = pick.NotBoughtOn ?? PlanOrderWords.LastDay(pick.Night, 1) });
                }
                else if (pick.Trade is { } trade && trade.Bought <= day)
                {
                    states.Add(pick.Skipped is { } why
                        ? state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(why), RawReason = why, On = trade.Bought }
                        : trade.Ended is { } ended && ended <= day && trade.Sale is { } sale
                            ? state with { Kind = OrderStatus.Sold, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = pick.Shares, On = ended, SoldAt = sale, Stop = trade.Stop, TakeProfit = trade.Target, Reason = OrderChanges.SoldWhy(trade, false), Money = pick.Shares is { } sold ? OrderChanges.SoldMoney(sold, trade) : null }
                            : state with { Kind = OrderStatus.Bought, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = pick.Shares, On = trade.Bought, Stop = trade.Stop, TakeProfit = trade.Target, Money = pick.Shares is { } held ? OrderChanges.BoughtMoney(held, trade) : null });
                }
                else
                {
                    states.Add(Sized(
                        state with
                        {
                            Price = pick.Range is { } range ? Statistic.ToPrice(range.Ceiling) : null,
                            Ranged = pick.Range is not null,
                            LastDay = PlanOrderWords.LastDay(pick.Night, pick.Range is null ? 1 : BuyRanges.OrderSessions),
                        },
                        picker.Settings,
                        picker.Worth,
                        pick.Range is { } top ? Statistic.ToPrice(top.Ceiling) : null,
                        pick.Stop));
                }
            }
        }

        var accounts = index.Accounts.GroupBy(account => account.Who, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        OrderStatus[] marked = [.. states.Select(state => Revised(state with { BoughtAgain = IsBoughtAgain(state, states) }, accounts.GetValueOrDefault(state.Who)))];

        return recorded ? marked : [.. marked.Select(state => Unrecorded(state, day))];
    }

    // A state with the revision of its rule that listed it and whether a later one replaced it.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    static OrderStatus Revised(OrderStatus state, AccountOrders? account) =>
        account is { Revisions.Count: > 0 } && account.Revisions.LastOrDefault(revision => revision.From <= state.Listed) is { } listed
            ? state with { Revision = listed.Name, Replaced = !listed.Running }
            : state;

    // Whether a trade was bought while the same rule or account held the stock already, on a trade an earlier night listed.
    // see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
    static bool IsBoughtAgain(OrderStatus state, IReadOnlyList<OrderStatus> states) =>
        state is { Kind: OrderStatus.Bought or OrderStatus.Sold, BoughtOn: { } bought }
        && states.Any(held => held.Who == state.Who
            && held.Ticker == state.Ticker
            && held.Listed < state.Listed
            && held is { Kind: OrderStatus.Bought or OrderStatus.Sold, BoughtOn: { } first }
            && first <= bought
            && (held.Kind == OrderStatus.Bought || held.On > bought));

    // A state as a night not yet finished writing leaves it: anything still waiting on the day or placed on it, or bought, sold
    // or decided not bought on it, waits on that night; a trade bought on an earlier night stays bought, and one of those sold on
    // the day keeps the day it was bought, what it paid and its shares, which that earlier night recorded, so no page takes it for
    // an order still to buy.
    static OrderStatus Unrecorded(OrderStatus state, DateOnly day) =>
        state.Kind is not OrderStatus.Waiting && state.On != day
            ? state
            : new OrderStatus(state.Index, state.Who, state.Ticker, state.Listed, OrderStatus.NotRecorded) { Family = state.Family, On = day } is var unwritten && state.BoughtOn is { } bought && bought < day
                ? unwritten with { BoughtOn = bought, Paid = state.Paid, Shares = state.Shares, BoughtAgain = state.BoughtAgain, Revision = state.Revision, Replaced = state.Replaced, CloseStop = state.CloseStop }
                : unwritten with { Untaken = state.Untaken, Revision = state.Revision, Replaced = state.Replaced };

    // A waiting order with its stop and what its account would buy at its price: its shares, what they cost and what they lose at
    // its stop, sized as the night's order changes size it; none where its price or its account is not read.
    static OrderStatus Sized(OrderStatus state, AccountSettings? settings, decimal? worth, decimal? buy, decimal? stop, int? holdings = null) =>
        buy is { } price && OrderChanges.PlanOf(settings, worth, price, stop, holdings) is { } plan
            ? state with
            {
                Stop = stop,
                Shares = plan.Shares,
                Money = plan.Shares.ToString("#,0", CultureInfo.InvariantCulture) + (plan.Shares == 1 ? " share, " : " shares, ") + OrderChanges.Dollars(plan.Value) + (plan.WholeAtRisk ? string.Empty : ", risking " + OrderChanges.Dollars(plan.AtRisk)),
            }
            : state with { Stop = stop };

    // A trade an account's walk holds: none of it bought and why, bought and open, or sold.
    static OrderStatus Traded(OrderStatus state, PaperTaken walked, bool book, IndexOrders index, string? family)
    {
        var trade = walked.Trade;

        if (walked.Skipped is { } why)
        {
            return state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(why), RawReason = why, On = trade.Bought, Untaken = why };
        }

        if (trade.Ended is { } ended && trade.Sale is { } sale)
        {
            var raised = family is null ? null : TrailStops.Before(index.Raised, family, trade.Ticker, trade.ListedOn, trade.FiredOn ?? ended);

            return state with { Kind = OrderStatus.Sold, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = walked.Shares, On = ended, SoldAt = sale, Stop = trade.Stop ?? trade.ExitStop, TakeProfit = trade.Target, Reason = OrderChanges.SoldWhy(trade, book, raised), Money = OrderChanges.SoldMoney(walked.Shares, trade), CloseStop = CloseStopOf(trade) };
        }

        return state with { Kind = OrderStatus.Bought, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = walked.Shares, On = trade.Bought, Stop = trade.Stop ?? trade.ExitStop, TakeProfit = trade.Target, Money = OrderChanges.BoughtMoney(walked.Shares, trade), CloseStop = CloseStopOf(trade) };
    }

    // How far a trade's stop sat under its buy where the gate refusing a stop under half a typical day would have refused its
    // order, on a trade listed before that gate began. A plan places its stop from the fill, so the distance the gate reads is
    // the buy's to the stop and never the order's price to it.
    static decimal? CloseStopOf(PaperTrade trade) =>
        trade.ListedOn < OrderGates.TooCloseFrom && trade.Stop is { } stop && OrderGates.StopTooClose(trade.Buy, stop, trade.TypicalDay)
            ? trade.Buy - stop
            : null;

    // An account's reason in the words its state reads.
    public static string ReasonOf(string why) => why switch
    {
        PaperAccount.UnderTheCash => "no cash at the open",
        PaperAccount.HeldAlready => "the account holds this stock already",
        OrderGates.OpenedUnder => "it opened at or under its stop",
        OrderGates.TooClose => "its stop was too close to its buy price, so it was not placed",
        _ => why,
    };

    // A state in the words every page draws it in.
    public static string Words(OrderStatus state) => state.Kind switch
    {
        OrderStatus.Waiting => (state.Price is { } price
            ? (state.Ranged ? "Waiting: buys in its range up to $" : "Waiting: buys at $") + Dollars(price)
            : "Waiting: buys at the next open")
            + (state.LastDay is { } last ? ", last day " + Day(last) : string.Empty),
        OrderStatus.Bought => "Bought on " + Day(state.BoughtOn!.Value) + " at $" + Dollars(state.Paid!.Value) + Shares(state.Shares),
        OrderStatus.Sold => "Sold on " + Day(state.On!.Value) + " at $" + Dollars(state.SoldAt!.Value) + Shares(state.Shares) + (state.Reason is { } why ? ", on " + why : string.Empty),
        OrderStatus.NotBought => "Not bought: " + (state.Reason ?? "no reason recorded"),
        _ => "Not recorded yet: the night of " + Day(state.On!.Value) + " has not finished writing it",
    };

    static string Shares(long? shares) =>
        shares is { } held ? ", " + held.ToString("#,0", CultureInfo.InvariantCulture) + (held == 1 ? " share" : " shares") : string.Empty;

    static string Dollars(decimal price) => price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}

// One index's states as of a day, looked up by who placed it, its stock and its night, or for a live rule by its family.
public sealed class OrderStatusBook(DateOnly day, bool recorded, IReadOnlyList<OrderStatus> states)
{
    readonly Dictionary<(string Who, string Ticker, DateOnly Listed), OrderStatus> byWho = states
        .GroupBy(state => (state.Who, state.Ticker, state.Listed))
        .ToDictionary(group => group.Key, group => group.First());

    readonly Dictionary<(string Family, string Ticker, DateOnly Listed), OrderStatus> byFamily = states
        .Where(state => state.Family is not null)
        .GroupBy(state => (state.Family!, state.Ticker, state.Listed))
        .ToDictionary(group => group.Key, group => group.First());

    public static OrderStatusBook Empty(DateOnly day) => new(day, true, []);

    public DateOnly Day { get; } = day;

    public bool Recorded { get; } = recorded;

    public IReadOnlyList<OrderStatus> States { get; } = states;

    public OrderStatus? Of(string who, string ticker, DateOnly listed) => byWho.GetValueOrDefault((who, ticker, listed));

    public OrderStatus? OfFamily(string family, string ticker, DateOnly listed) => byFamily.GetValueOrDefault((family, ticker, listed));
}
