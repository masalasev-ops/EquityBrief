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

    // A plan whose window passed with its price never traded.
    public const string Expired = "expired";

    // A plan its rule's revision stopped before it filled, a later revision replacing that one.
    public const string Cancelled = "cancelled";

    public static IReadOnlyList<string> Kinds { get; } = [Waiting, Bought, NotBought, Sold, Expired, Cancelled, NotRecorded];

    // The kinds the night's record stores; not recorded yet is only ever read off a record of an earlier night.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public static IReadOnlyList<string> StoredKinds { get; } = [Waiting, Bought, NotBought, Sold, Expired, Cancelled];

    // Whether it ended with nothing bought: not bought for a reason, expired or cancelled.
    public bool Unbought => Kind is NotBought or Expired or Cancelled;

    // The kind an order nothing bought ended as, from the reason its account or its plan gives.
    public static string UnboughtKind(string? why) =>
        PlanOrderWords.IsReplaced(why) ? Cancelled
        : string.Equals(why, PlanOrderWords.NotFilled, StringComparison.Ordinal) ? Expired
        : NotBought;

    // The live rule's family for a rule's or a book's account, none for an AI stock picker account's.
    public string? Family { get; init; }

    public decimal? Price { get; init; }

    public bool Ranged { get; init; }

    public DateOnly? LastDay { get; init; }

    // The day it was bought, sold or decided not bought; the night it waits on where not recorded yet.
    public DateOnly? On { get; init; }

    // The day it sold or ended with nothing bought, none while it waits or is held. A cancelled order's record names its last
    // day, which it never reached, so the day its reason names is read instead.
    public DateOnly? EndedOn => Kind == Sold || Unbought ? (Kind == Cancelled ? PlanOrderWords.ReplacedDay(RawReason ?? Reason, Listed) : null) ?? On : null;

    public DateOnly? BoughtOn { get; init; }

    public decimal? Paid { get; init; }

    public long? Shares { get; init; }

    // What its shares cost at the price it waits for, the most it pays where it buys in a range; none where it buys at whatever price
    // its stock opens at.
    public decimal? AtItsPrice => Price is { } at ? (Shares ?? 0) * at : null;

    // What a book's open trade whose half has sold says after its buy, which its words carry; none for every other.
    public string? HalfSold { get; init; }

    public decimal? SoldAt { get; init; }

    public string? Reason { get; init; }

    // A stock not bought's reason as the account's walk names it, which a page matching the walk's own reasons reads.
    public string? RawReason { get; init; }

    // Why its account's walk bought none of a trade its rule's plan filled, as the walk names it, kept while the night is still
    // being written; none for every other order.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    public string? Untaken { get; init; }

    // The session a rule's order at a price reached its price where its account bought none of it, which every page names.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    public DateOnly? ReachedOn { get; init; }

    // Whether it is a second trade of a stock its account held already.
    // see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
    public bool BoughtAgain { get; init; }

    public string? AgainNote => BoughtAgain ? OrderStatuses.AgainLeftOut : null;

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

    // The account's own words for its shares and money: what a buy cost and risked, or what a sale made after its round trip with
    // the dividends its trade was paid.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    public string? Money { get; init; }

    // What a sold trade's dividends came to in dollars, which no night stores and which is worked as the state is read; nothing for
    // every other state.
    // see: Paper trades count their dividends as the funds do
    public decimal Dividends { get; init; }

    // What a sold trade was charged over its right round trip in dollars by the nights before one read it over its own rule's risk,
    // worked as the state is read; nothing for every other state.
    // see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
    public decimal Overcharged { get; init; }

    // The trade as the day left it, bought and open, where its account sold it on a later day, so an earlier night's page draws
    // the trade that night held; none for every other state.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    public OrderStatus? HeldThatDay { get; init; }

    // The order as the day left it: the trade it held then where its account sold it on a later day, and itself otherwise.
    public OrderStatus AsThatDayLeftIt() => HeldThatDay is { } open ? open with { Revision = Revision, Replaced = Replaced, BoughtAgain = BoughtAgain } : this;

    // What the rules restart gave it after the day, which an earlier night's page says apart from the exits it held; none for every
    // other.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    public AddedExit? AddedLater { get; init; }

    // Whether it is drawn among the orders still to buy: waiting, or not recorded yet while the night writes, a trade an earlier
    // night recorded as bought never.
    public bool StillToBuy => Kind == Waiting || (Kind == NotRecorded && BoughtOn is null);

    // The words the night's record stored for it, which every page draws rather than working them again; none for a state the
    // one function answers here.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public string? StoredWords { get; init; }

    public string Words => StoredWords is { } stored ? OrderChanges.SaleAsDrawn(stored, StopAtSale, AtThatClose) : OrderStatuses.Words(this);

    public bool Books => HowItSells.IsBook(Family);

    // Whether its account sells it at the close that decides it.
    public bool AtThatClose => HowItSells.AtThatClose(Family, Listed);

    // The stop a sold trade closed under: the one it was bought with, or its buy for a rule's once half had sold; none for a book's
    // rest, whose stop its reason names.
    public decimal? StopAtSale => HalfSoldFirst ? Books || Stop is not { } stop || Paid is not { } paid ? null : Math.Max(stop, paid) : Stop;

    bool HalfSoldFirst => Reason is { } why && OrderChanges.SaysTheStopWasRaised(why);

    // Why it sold, as a sentence says it after its price.
    public string? SoldOn => Reason is { } why ? OrderChanges.SoldOn(why, StopAtSale, AtThatClose) : null;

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

    public const string ExpiredLabel = "Expired";

    public const string CancelledLabel = "Cancelled";

    // Why an account bought none of an order its free cash could not pay for, as every page says it.
    public const string NoFreeCash = "no free cash in the account";

    // How every page opens the line of an order that reached its price and was not bought.
    public const string ReachedWords = "Reached its price on ";

    // What every page says of a second trade of a stock its account held already.
    public const string AgainWords = "Bought again while the account already held this stock";

    // What every page says beside it: the rule's results count without it.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    public const string LeftOutWords = "left out of the rule's results";

    public const string AgainLeftOut = AgainWords + "; " + LeftOutWords;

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
        OrderStatus.Expired => ExpiredLabel,
        OrderStatus.Cancelled => CancelledLabel,
        _ => NotRecordedLabel,
    };

    // The state an element draws a stock nothing bought as: the state's own where it expired or was cancelled, not bought
    // otherwise.
    public static string Unbought(OrderStatus? status) =>
        status is { Kind: OrderStatus.Expired or OrderStatus.Cancelled } ? status.Kind : OrderStatus.NotBought;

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

        // Every rule's plan its fill bought, an earlier revision's as well, by its family, stock and night, its live rule's where
        // a variant filled the same stock that night too.
        var filledPlans = index.Planned.Where(row => row.Fill is not null).GroupBy(row => (row.Family, row.Ticker, row.Listed)).ToDictionary(group => group.Key, group => group.FirstOrDefault(row => row.Live) ?? group.First());

        // Each live rule's order at a price: the account's walk where it holds the trade, else its plan's own fate.
        foreach (var row in buying)
        {
            var who = SetupNames.WhoOf(row.Family, index.Name);
            var account = index.Accounts.FirstOrDefault(one => one.Family == row.Family);
            var walked = account?.Walked.Concat(account.EarlierWalked).FirstOrDefault(one => one.Trade.Ticker == row.Ticker && one.Trade.ListedOn == row.Listed);
            var state = new OrderStatus(index.Index, who, row.Ticker, row.Listed, OrderStatus.Waiting) { Family = row.Family, AddedLater = PlannedTrades.AddedSince(row) };

            if (walked is not null)
            {
                var traded = Levelled(Traded(state, walked, account!.Book, index.Raised, row.Family, day), row, day);

                // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
                states.Add(traded is { Kind: OrderStatus.NotBought, Untaken: not null } && PlannedTrades.BuysAtAPrice(row) ? traded with { ReachedOn = walked.Trade.Bought } : traded);
            }
            else if (OrderChanges.NotPlacedWhy(index, row) is { } unplaced)
            {
                states.Add(state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(unplaced), RawReason = unplaced, On = row.Listed });
            }
            else if (row.Fill is { } fill && row.FilledOn is { } filled)
            {
                states.Add(row.EndedOn is { } sold && row.Sale is { } sale
                    ? state with { Kind = OrderStatus.Sold, BoughtOn = filled, Paid = fill, On = sold, SoldAt = sale }
                    : state with { Kind = OrderStatus.Bought, BoughtOn = filled, Paid = fill, On = filled, Stop = PlannedTrades.StopNow(row), TakeProfit = PlannedTrades.TakeProfitNow(row) });
            }
            else if (PlannedTrades.Unfilled(row))
            {
                var why = row.Why ?? PlanOrderWords.NotFilledOf(row.Order);

                // see: An order whose levels set no price reads as not bought from its own night on every page, and never as buying at the open
                states.Add(state with { Kind = OrderStatus.UnboughtKind(why), Reason = why, RawReason = why, On = row.WhyOn ?? (row.NotFilled ? PlannedTrades.LastDay(row.Listed, row.Order.Window) : row.Listed) });
            }
            else
            {
                var price = PlannedTrades.Price(row);

                states.Add(Sized(
                    state with { Price = price, Ranged = row.Order.Range is not null, LastDay = PlannedTrades.LastDay(row.Listed, row.Order.Window), TakeProfit = PlannedTrades.TakeProfitOf(row) },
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
                var plan = account.Book ? null : filledPlans.GetValueOrDefault((account.Family ?? string.Empty, walked.Trade.Ticker, walked.Trade.ListedOn));
                var traded = Traded(
                    new OrderStatus(index.Index, account.Who, walked.Trade.Ticker, walked.Trade.ListedOn, OrderStatus.Waiting)
                    {
                        Family = account.Family,
                        AddedLater = plan is not null ? PlannedTrades.AddedSince(plan) : account.Book ? index.AddedLater.GetValueOrDefault((account.Family ?? string.Empty, walked.Trade.Ticker, walked.Trade.ListedOn)) : null,
                    },
                    walked,
                    account.Book,
                    index.Raised,
                    account.Family,
                    day);

                states.Add(plan is not null ? Levelled(traded, plan, day) : traded);
            }

            foreach (var (ticker, listed, why) in account.Unfilled.Where(one => one.Listed <= day && !planned.Contains((account.Family ?? string.Empty, one.Ticker, one.Listed))))
            {
                var state = new OrderStatus(index.Index, account.Who, ticker, listed, OrderStatus.Waiting) { Family = account.Family };

                // A pick its rule placed no order for is not bought from its own night, and the list's own fill of it is nobody's.
                // see: The S&P 500's Bounce and Breakout and Strong earnings accounts buy only a stock their running rule placed an order for
                if (why == PaperBooks.NoOrderPlaced)
                {
                    states.Add(state with { Kind = OrderStatus.NotBought, Reason = why, RawReason = why, On = listed, Untaken = why });

                    continue;
                }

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
                    : state with { Kind = OrderStatus.UnboughtKind(why), Reason = ReasonOf(why), RawReason = why, On = PlanOrderWords.LastDay(listed, StoodToItsEnd(why) ? BuyRanges.OrderSessions : 1) });
            }
        }

        // Each of the AI stock picker's accounts: a pick its account holds or waits on places no order; a pick its range or a buyout
        // kept from being bought; one its account had no cash for or held already; and the rest bought or sold.
        foreach (var picker in (index.PickerAccounts ?? [new PickerAccountOrders(OrderChanges.Picker + " on the " + index.Name, index.Picker)]).Concat(index.PageAccounts))
        {
            foreach (var pick in picker.Orders.Where(pick => pick.Night <= day))
            {
                var state = new OrderStatus(index.Index, picker.Who, pick.Ticker, pick.Night, OrderStatus.Waiting);

                if (OrderChanges.PlacesNoOrder(picker.Orders, pick, pick.Night))
                {
                    states.Add(state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(PaperAccount.HeldAlready), RawReason = PaperAccount.HeldAlready, On = pick.Night });
                }
                else if (pick.NotBought is { } reason)
                {
                    states.Add(state with { Kind = OrderStatus.NotBought, Reason = Judge.PickerNotBought.Words(reason), RawReason = Judge.PickerNotBought.Why(reason), On = pick.NotBoughtOn ?? PlanOrderWords.LastDay(pick.Night, 1) });
                }
                else if (pick.Trade is { } trade && trade.Bought <= day)
                {
                    states.Add(pick.Skipped is { } why
                        ? state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(why), RawReason = why, On = trade.Bought }
                        : trade.Ended is { } ended && ended <= day && trade.Sale is { } sale
                            ? state with { Kind = OrderStatus.Sold, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = pick.Shares, On = ended, SoldAt = sale, Stop = trade.Stop, TakeProfit = trade.Target, Reason = OrderChanges.SoldWhy(trade, false), Money = pick.Shares is { } sold ? OrderChanges.SoldMoney(sold, trade) : null, Dividends = TradeDividends.Paid(trade, pick.Shares ?? 0) }
                            : state with { Kind = OrderStatus.Bought, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = pick.Shares, On = trade.Bought, Stop = PaperAccount.StopNow(trade), TakeProfit = trade.HalfSoldOn is null ? trade.Target : null, Money = pick.Shares is { } held ? OrderChanges.BoughtMoney(held, trade) : null, HalfSold = pick.Shares is { } bought ? HalfSoldOf(trade, bought) : null });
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
        OrderStatus[] revised = [.. states.Select(state => Revised(state, accounts.GetValueOrDefault(state.Who)))];
        OrderStatus[] marked = [.. revised.Select(state => state with { BoughtAgain = IsBoughtAgain(state, revised) })];

        return recorded ? marked : [.. marked.Select(state => Unrecorded(state, day))];
    }

    // The states a night's record stored, read on a later day whose night has not finished writing: each as that night leaves
    // it, waiting on it where it waits.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public static IReadOnlyList<OrderStatus> Unwritten(IReadOnlyList<OrderStatus> stored, DateOnly day) => [.. stored.Select(state => Unrecorded(state, day))];

    // A state with the revision of its rule that listed it and whether a later one replaced it.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    static OrderStatus Revised(OrderStatus state, AccountOrders? account) =>
        account is { Revisions.Count: > 0 } && account.Revisions.LastOrDefault(revision => revision.From <= state.Listed) is { } listed
            ? state with { Revision = listed.Name, Replaced = !listed.Running }
            : state;

    // Whether a trade was bought while the same account held the stock already, on a trade an earlier night listed. Each revision of a
    // rule has an account of its own, so what an earlier one still holds is not held by the one running now.
    // see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
    static bool IsBoughtAgain(OrderStatus state, IReadOnlyList<OrderStatus> states) =>
        state is { Kind: OrderStatus.Bought or OrderStatus.Sold, BoughtOn: { } bought }
        && states.Any(held => held.Who == state.Who
            && held.Revision == state.Revision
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
                Money = MoneyOf(plan),
            }
            : state with { Stop = stop };

    // A plan's shares, what they cost and what they lose at its stop, as an order's record words them.
    public static string MoneyOf(PositionPlan plan) =>
        plan.Shares.ToString("#,0", CultureInfo.InvariantCulture) + (plan.Shares == 1 ? " share, " : " shares, ") + OrderChanges.Dollars(plan.Value) + (plan.WholeAtRisk ? string.Empty : ", risking " + OrderChanges.Dollars(plan.AtRisk));

    // A trade an account standing beside the strategies' own bought of one of their orders, as of a day, by its own shares: its exits
    // those its strategy sells it by, off the plan that placed it where it has one.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    public static OrderStatus OfTaken(string index, string who, string family, PaperTaken taken, PlannedTradeRow? plan, IReadOnlyList<TrailStopRow>? raised, DateOnly day)
    {
        var traded = Traded(
            new OrderStatus(index, who, taken.Trade.Ticker, taken.Trade.ListedOn, OrderStatus.Waiting) { Family = family, AddedLater = plan is null ? null : PlannedTrades.AddedSince(plan) },
            taken,
            HowItSells.IsBook(family),
            raised,
            family,
            day);

        return plan is null ? traded : Levelled(traded, plan, day);
    }

    // A trade an account's walk holds: none of it bought and why, bought and open, or sold, one sold after the day kept beside
    // its sale as that day left it.
    static OrderStatus Traded(OrderStatus state, PaperTaken walked, bool book, IReadOnlyList<TrailStopRow>? stops, string? family, DateOnly day)
    {
        var trade = walked.Trade;

        if (walked.Skipped is { } why)
        {
            return state with { Kind = OrderStatus.NotBought, Reason = ReasonOf(why), RawReason = why, On = trade.Bought, Untaken = why };
        }

        if (trade.Ended is { } ended && trade.Sale is { } sale)
        {
            var raised = family is null ? null : TrailStops.Before(stops, family, trade, trade.FiredOn ?? ended);

            // A sold trade states the exits it was bought with, which its result is measured from; its reason says where a half
            // sold first and what sold the rest.
            return state with { Kind = OrderStatus.Sold, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = walked.Shares, On = ended, SoldAt = sale, Stop = trade.FirstStop ?? trade.Stop ?? trade.ExitStop, TakeProfit = trade.Target ?? (book ? trade.HalfAim ?? trade.HalfSale : null), Reason = OrderChanges.SoldWhy(trade, book, raised), Money = OrderChanges.SoldMoney(walked.Shares, trade), Dividends = TradeDividends.Paid(trade, walked.Shares), CloseStop = CloseStopOf(trade), HeldThatDay = trade.Bought <= day && ended > day ? Held(state, HeldOn(trade, day, book, family is null ? null : TrailStops.Before(stops, family, trade, day.AddDays(1)), book && state.AddedLater is not null), walked.Shares) : null };
        }

        return Held(state, trade, walked.Shares);
    }

    static OrderStatus Held(OrderStatus state, PaperTrade trade, long shares) =>
        state with { Kind = OrderStatus.Bought, BoughtOn = trade.Bought, Paid = trade.Buy, Shares = shares, On = trade.Bought, Stop = PaperAccount.StopNow(trade), TakeProfit = trade.Target, Money = OrderChanges.BoughtMoney(shares, trade), CloseStop = CloseStopOf(trade), HalfSold = HalfSoldOf(trade, shares) };

    // A sold trade as an earlier day left it, bought and open: its sale and all that names it taken off, a part or a half sold
    // after the day whole again, its stop the one that day's night had raised it to, and a book's exits off where they were given
    // later.
    static PaperTrade HeldOn(PaperTrade trade, DateOnly day, bool book, decimal? raised, bool exitsGivenLater)
    {
        var whole = trade.HalfSoldOn is null || trade.HalfSoldOn > day;

        return trade with
        {
            Ended = null,
            Sale = null,
            RestSale = null,
            Outcome = null,
            EndedBy = null,
            Exit = null,
            FiredOn = null,
            FiredWhy = null,
            GaveUpAt = null,
            ExitStop = exitsGivenLater ? null : trade.ExitStop,
            StandsAt = raised ?? (whole && !exitsGivenLater ? trade.FirstStop : null),
            Target = exitsGivenLater ? null : trade.Target ?? (book && whole ? trade.HalfAim ?? trade.HalfSale : null),
            HalfSoldOn = whole ? null : trade.HalfSoldOn,
            HalfSale = whole ? null : trade.HalfSale,
            HalfAim = whole ? null : trade.HalfAim,
            HalfFiredOn = trade.HalfFiredOn <= day ? trade.HalfFiredOn : null,
            Parts = [.. trade.Parts.Where(part => part.On <= day)],
        };
    }

    // What an open trade says once part of it has sold: for a book's, that half sold at its take-profit, when, at what price and
    // the shares left, whose stop the state draws; for every other, the shares each part sold, when and at what price, and the
    // shares left; none for one holding the whole.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public static string? HalfSoldOf(PaperTrade trade, long shares) =>
        HalfSoldNote(trade, shares) is { } note ? "; h" + note[1..]
        : PartsSoldNote(trade, shares) is { } parts ? "; " + parts
        : null;

    // The parts a swing trade or a pick has sold while it holds the rest: "20 sold on 12 Dec at $235.48, 21 left"; none for a
    // book's, which says it in the words above, and for one holding the whole.
    public static string? PartsSoldNote(PaperTrade trade, long shares)
    {
        (DateOnly On, long Shares, decimal Price)[] sold = trade.BookHoldings is null ? [.. PartSales.Each(trade, shares).Where(part => part.Shares > 0)] : [];

        return sold.Length == 0 ? null : string.Join(" and ", sold.Select(part => Count(part.Shares) + " sold on " + Day(part.On) + " at $" + Dollars(part.Price))) + ", " + LeftWords(shares - sold.Sum(part => part.Shares));
    }

    static string LeftWords(long left) => left > 0 ? Count(left) + " left" : "none left";

    static string Count(long shares) => shares.ToString("#,0", CultureInfo.InvariantCulture);

    // The same as a line of its own beneath where the trade stands.
    public static string? HalfSoldNote(PaperTrade trade, long? shares) =>
        trade is { BookHoldings: not null, HalfSoldOn: { } on, HalfSale: { } at }
            ? "Half sold on " + Day(on) + " at $" + Dollars(at) + (shares is { } held ? Shares(LeftAfterHalf(held)) + " left" : string.Empty)
            : null;

    static long LeftAfterHalf(long held) => held - (held / 2);

    // What stands beneath the shares a trade that has sold part of itself was bought with; none for one holding the whole.
    public static string? HalfLeft(PaperTrade trade, long shares) =>
        HalfSoldNote(trade, shares) is not null ? FormattableString.Invariant($"half sold, {LeftAfterHalf(shares):#,0} left")
        : PartsSoldNote(trade, shares) is not null && PartSales.Left(trade, shares, DateOnly.MaxValue) is var left ? Count(shares - left) + " sold, " + LeftWords(left)
        : null;

    // What stands in such a trade's take-profit's place where it names no further price, read off its note or its state's words,
    // stored or worked: when and at what price its half or its parts sold, and that no price sells the rest at a profit; none
    // for one holding the whole.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public static string? HalfTaken(string? words) =>
        words is null ? null
        : HalfSale.Match(words) is { Success: true } said ? "half sold " + said.Groups["when"].Value + ", no price on the rest"
        : PartsSale.Match(words) is { Success: true } parts ? parts.Groups["parts"].Value + (parts.Groups["left"].Value == "none" ? ", none left" : ", no price on the rest")
        : null;

    // The parts an open trade's words say it has sold, with the shares left, as a line of its own; none for one holding the whole.
    public static string? SoldSoFar(string? words) =>
        words is not null && SoldPart.Match(words) is { Success: true } said ? char.ToUpperInvariant(said.Groups["said"].Value[0]) + said.Groups["said"].Value[1..] : null;

    // What a share of an open trade comes to at a close, the parts its words say it sold counted at the prices they sold at by
    // their own shares; the close itself for one holding the whole.
    public static decimal AtClose(OrderStatus state, decimal close)
    {
        if (state.Shares is not { } shares || shares <= 0)
        {
            return close;
        }

        var sold = SoldBy(state, shares);

        return (sold.Sum(part => part.Sold * decimal.Parse(part.Price, NumberStyles.Number, CultureInfo.InvariantCulture)) + ((shares - sold.Sum(part => part.Sold)) * close)) / shares;
    }

    // The shares an open trade still holds, those its words say it sold left out; none for one naming no shares.
    public static long? HeldNow(OrderStatus state) => state.Shares is { } shares ? shares - SoldBy(state, shares).Sum(part => part.Sold) : null;

    static (long Sold, string Price)[] SoldBy(OrderStatus state, long shares) =>
        HalfSale.Match(state.Words) is { Success: true } half
            ? [(shares - LeftAfterHalf(shares), half.Groups["at"].Value)]
            : [.. OnePart.Matches(PartsSale.Match(state.Words).Groups["parts"].Value).Select(part => (long.Parse(part.Groups["shares"].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture), part.Groups["at"].Value))];

    const string SoldAPart = @"[\d,]+ sold on \d+ \w+ at \$[\d,]+\.\d\d";

    static readonly System.Text.RegularExpressions.Regex HalfSale = new(@"(?:^H|; h)alf sold (?<when>on \d+ \w+ at \$(?<at>[\d,]+\.\d\d))", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    static readonly System.Text.RegularExpressions.Regex PartsSale = new($@"(?:^|; )(?<parts>{SoldAPart}(?: and {SoldAPart})*), (?<left>none|[\d,]+) left", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    static readonly System.Text.RegularExpressions.Regex OnePart = new(@"(?<shares>[\d,]+) sold on \d+ \w+ at \$(?<at>[\d,]+\.\d\d)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    static readonly System.Text.RegularExpressions.Regex SoldPart = new($@"(?:^|; )(?<said>(?:[Hh]alf sold on \d+ \w+ at \$[\d,]+\.\d\d|{SoldAPart}(?: and {SoldAPart})*), (?:none|[\d,]+)(?: shares?)? left)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A rule's trade its plan's fill bought, with the stop its plan placed from that fill and the price its plan first takes
    // profit at, as its walk sells it, in place of the levels its listing stored; a trailing rule's keeps the stop its nights
    // raised.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    static OrderStatus Levelled(OrderStatus state, PlannedTradeRow row, DateOnly day)
    {
        if (state.Kind is not (OrderStatus.Bought or OrderStatus.Sold) || row.Fill is null)
        {
            return state;
        }

        var open = PlannedTrades.OpenOn(row, day);

        if (Families.SetupFamilies.Named(row.Family) is { Trails: true })
        {
            return state.HeldThatDay is { } trailing ? state with { HeldThatDay = trailing with { TakeProfit = PlannedTrades.TakeProfitNow(open) } } : state;
        }

        var sells = state.Kind == OrderStatus.Sold ? PlannedTrades.AsSold(row) : row;

        return state with { Stop = PlannedTrades.StopNow(sells), TakeProfit = PlannedTrades.TakeProfitNow(sells), HeldThatDay = state.HeldThatDay is { } held ? Levelled(held, open, day) : null };
    }

    // How far a trade's stop sat under its buy where the gate refusing a stop under half a typical day would have refused its
    // order, on a trade listed before that gate began. A plan places its stop from the fill, so the distance the gate reads is
    // the buy's to the stop and never the order's price to it. A buy at or under its stop has no distance to name.
    public static decimal? CloseStopOf(PaperTrade trade) =>
        trade.ListedOn < OrderGates.TooCloseFrom && trade.Stop is { } stop && trade.Buy > stop && OrderGates.StopTooClose(trade.Buy, stop, trade.TypicalDay)
            ? trade.Buy - stop
            : null;

    // A record a night wrote before it named the session an order reached its price unbought: a state its account skipped for want
    // of cash in the words it read then.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    public static bool WordedBeforeReached(IReadOnlyList<OrderStatus> states) =>
        states.Any(state => state is { Kind: OrderStatus.NotBought, Untaken: not null, ReachedOn: null } && state.Reason == EarlierNoCash);

    const string EarlierNoCash = "no cash at the open";

    // Such a record's states, each one a live rule's order at a price its account skipped named by the session it reached its
    // price, as the night now writes it.
    public static IReadOnlyList<OrderStatus> WithReached(IReadOnlyList<OrderStatus> states, IReadOnlySet<(string Family, string Ticker, DateOnly Listed)> atAPrice) =>
    [
        .. states.Select(state => state is { Kind: OrderStatus.NotBought, Untaken: { } why, ReachedOn: null, Family: { } family, On: { } reached } && atAPrice.Contains((family, state.Ticker, state.Listed))
            ? state with { ReachedOn = reached, Reason = ReasonOf(why), StoredWords = null }
            : state),
    ];

    // Whether a book's order that bought nothing stood for both the mornings it could buy on: its price opened above its range and never
    // came to it, or the news held it back. One that opened under its range ended on its first.
    public static bool StoodToItsEnd(string? why) => why == BuyRanges.NotBoughtWords(BuyRanges.Above) || OrderNews.HeldWords.Is(why);

    // Whether it bought nothing for its range or its news, which its strategy's own record knows nothing of. One that opened over its
    // range and was let go that night ended on its first morning.
    public static bool StoodOrOpenedOutside(string? why) =>
        StoodToItsEnd(why) || why == BuyRanges.NotBoughtWords(BuyRanges.Below) || why == Families.RuleWording.BuyRanges.NotBoughtLetGo;

    // An account's reason in the words its state reads.
    public static string ReasonOf(string why) => why switch
    {
        PaperAccount.UnderTheCash => NoFreeCash,
        PaperAccount.HeldAlready => "the account holds this stock already",
        OrderGates.OpenedUnder => "it opened at or under its stop",
        OrderGates.BoughtTooClose => "its stop was under half a typical day from the price it would have paid",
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
        OrderStatus.Bought => "Bought on " + Day(state.BoughtOn!.Value) + " at $" + Dollars(state.Paid!.Value) + Shares(state.Shares) + state.HalfSold,
        OrderStatus.Sold => "Sold on " + Day(state.On!.Value) + " at $" + Dollars(state.SoldAt!.Value) + Shares(state.Shares) + (state.SoldOn is { } why ? ", " + why : string.Empty),
        OrderStatus.NotBought => (state.ReachedOn is { } reached ? ReachedWords + Day(reached) + ", not bought: " : "Not bought: ") + (state.Reason is { } unbought ? OrderNews.HeldWords.Because(unbought) : "no reason recorded"),
        OrderStatus.Expired => "Expired: its price never traded by its last day" + (state.On is { } ended ? ", " + Day(ended) : string.Empty),
        OrderStatus.Cancelled => "Cancelled: " + (state.Reason is { } cancelled && PlanOrderWords.IsReplaced(cancelled) ? cancelled["cancelled: ".Length..] : state.Reason ?? "no reason recorded"),
        _ => "Not recorded yet: the night of " + Day(state.On!.Value) + " has not finished writing it",
    };

    static string Shares(long? shares) =>
        shares is { } held ? ", " + held.ToString("#,0", CultureInfo.InvariantCulture) + (held == 1 ? " share" : " shares") : string.Empty;

    static string Dollars(decimal price) => price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}

// The account settings a night's stored plan states were worked on, each figure as the record stores and matches it: the
// invariant digits with no trailing zero, so one setting saved as 1 and as 1.0 is the same.
// see: Every plan's state is stored by the night, and every page reads it from that record alone
public static class PlanStateSettings
{
    public static string Text(decimal figure) => figure.ToString("0.############################", CultureInfo.InvariantCulture);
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

    // What the index's shared account made of the strategies' orders, which stands apart from their states and is in no count of them;
    // none where the reader asks for no account but the night's record's.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    public IReadOnlyList<OrderStatus> Shared { get; init; } = [];

    // The two together, which a stock's page and what holds that page to its accounts read.
    public OrderStatusBook WithTheShared() => Shared.Count == 0 ? this : new(Day, Recorded, [.. States, .. Shared]);

    public OrderStatus? Of(string who, string ticker, DateOnly listed) => byWho.GetValueOrDefault((who, ticker, listed));

    public OrderStatus? OfFamily(string family, string ticker, DateOnly listed) => byFamily.GetValueOrDefault((family, ticker, listed));

    // The trade a live rule's account held in a stock at the end of the day, the newest it listed, one it sold on a later day
    // among them; none where it held none.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    public OrderStatus? HeldOn(string family, string ticker) =>
        States
            .Where(state => state.Family == family && state.Ticker == ticker)
            .Select(state => state.AsThatDayLeftIt())
            .Where(state => state.Kind is OrderStatus.Bought or OrderStatus.NotRecorded && state.BoughtOn <= Day)
            .MaxBy(state => state.Listed);

    // Whether an order still waited to buy at the end of the day, one bought, ended or replaced on a later day among them.
    // see: An order a fill step ended unfilled is drawn as ended on every page and never as waiting
    public bool StillWaited(OrderStatus state) => state.BoughtOn is { } bought ? bought > Day : !state.Unbought || state.EndedOn > Day;

    // The books' orders that can still buy after the day, each on both the mornings it stands. One whose last day has gone by buys
    // nothing more, whatever record of it its account still waits on.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public IReadOnlyList<OrderStatus> WaitingOfBooks =>
        [.. States.Where(state => HowItSells.IsBook(state.Family) && state.Listed <= Day && StillWaited(state) && (state.LastDay ?? BookRanges.LastDay(state.Family!, state.Listed)) > Day)];

    // The books' orders of earlier nights their accounts bought on the day, each as the day left it.
    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
    public IReadOnlyList<OrderStatus> BoughtOfBooks =>
        [.. States
            .Where(state => HowItSells.IsBook(state.Family) && state.Listed < Day && state.Kind is OrderStatus.Bought or OrderStatus.Sold && state.BoughtOn == Day)
            .Select(state => state.AsThatDayLeftIt())
            .OrderBy(state => state.Listed)
            .ThenBy(state => state.Ticker, StringComparer.Ordinal)];

    // The orders a book's account ended by the day with nothing bought, for the news or for its range, which its card names among no
    // holding.
    public IReadOnlyList<OrderStatus> NeverBoughtOf(string family) =>
        [.. States
            .Where(state => state.Family == family && state.Listed <= Day && state.Unbought && !StillWaited(state) && OrderStatuses.StoodOrOpenedOutside(state.RawReason))
            .OrderBy(state => state.Listed)
            .ThenBy(state => state.Ticker, StringComparer.Ordinal)];
}
