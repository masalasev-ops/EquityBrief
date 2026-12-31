using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Cards;

// Who a shared account's cash goes to on a day it cannot buy every order: the strategies in turn, each with its best pick first;
// the stock that rose most over six months, as the account on paper hands it out; an order drawn by chance from a seed; or as the
// accounts buy, by place and then by stock, a stock they held or waited on when it was picked never ordered.
// see: A shared account's short cash goes to the stock that rose most over six months first
public enum SharedCash
{
    Turns,
    Rise,
    Chance,
    AsTheAccounts,
}

// One order a strategy placed that reached its price: the trade it makes, its strategy by its place in the order they take turns
// in, its own ranking's two readings, the higher first, its stock's rise over the six months to the close before it buys, its
// stock's industry, whether it buys at the open rather than at its price later in the day, and whether what it sells is sold at a
// close rather than at an open.
public sealed record SharedOrder(
    PaperTrade Trade,
    int Strategy,
    double Order = double.NaN,
    double ThenBy = double.NaN,
    double? Rise = null,
    string? Industry = null,
    bool AtTheOpen = true,
    bool SellsAtTheClose = false)
{
    // What its first take-profit would gain over what its stop would lose at the price paid, none where it names either nowhere, and
    // how many typical daily moves the open it bought at stood under the price it was ordered at.
    public double? Reward { get; init; }

    public double? Under { get; init; }

    // Whether the parts it sold while the rest was held were sold at a close, where that is not how it ended.
    public bool? PartsAtTheClose { get; init; }

    // Of a holding bought in parts, how many there are and the night its strategy chose the stock on, which each of them carries.
    public int Parts { get; init; } = 1;

    public DateOnly? ChosenOn { get; init; }
}

// The checks a trade is put to before a shared account buys it, each none where it is not asked: the least its first take-profit must
// gain over what its stop would lose at the price paid; the most typical daily moves an open may stand under the price ordered; and
// the most of the account one industry may hold, each stock's industry read as it stood on the day. An order a check cannot read, with
// no take-profit or no stop, no open under its price or no industry, passes it.
// see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
// see: Each of the four trade checks is read at the price paid and lets through a trade it cannot read
public sealed record SharedChecks(double? LeastReward = null, double? MostUnder = null, decimal? MostInOneIndustry = null)
{
    public const string GainsTooLittle = "less to gain than the check asks at the price paid";

    public const string OpenedTooLow = "opened too far under the price ordered";

    public const string IndustryFull = "its industry already held as much as the check allows";

    [System.Text.Json.Serialization.JsonIgnore]
    public Func<string, DateOnly, string?>? IndustryOn { get; init; }

    public static bool Refused(string? skipped) => skipped is GainsTooLittle or OpenedTooLow or IndustryFull;
}

// What a shared account did with one order: the shares it bought, none where it bought nothing, why it did not, and what the
// account was worth as it was sized.
public sealed record SharedTaken(SharedOrder Order, long Shares, string? Skipped, decimal Worth)
{
    // What an order passed over for lack of cash would have cost, and the cash left as it came up.
    public decimal Cost { get; init; }

    public decimal Cash { get; init; }

    // The order whose trade held the stock as this one came up, on one passed over for that; none on every other.
    public SharedOrder? HeldBy { get; init; }
}

// One day of a shared account at its close: what it was worth, how much of that stood in stocks, and the industry holding the
// most of it with how much.
public readonly record struct SharedDay(DateOnly Session, decimal Value, decimal InStocks, string? Industry, decimal InIndustry);

// A shared account's walk: its value on each day, each order as it took or passed over it in the order it was offered, and the
// cash it ended with.
public sealed record SharedWalk(IReadOnlyList<SharedDay> Days, IReadOnlyList<SharedTaken> Orders, decimal Cash)
{
    public IEnumerable<SharedTaken> Bought => Orders.Where(one => one.Skipped is null);

    public int Passed(string why) => Orders.Count(one => one.Skipped == why);

    public decimal? Value => Days.Count > 0 ? Days[^1].Value : null;
}

// One account taking the orders of several strategies, followed day by day on daily prices. Each strategy's trade is sized by its
// own rule from what this account is worth. A day runs in order: the dividends of what it holds and what sells at the open are paid
// in, the orders buying at the open buy, those reaching their price later in the day buy, and what sells at the close is sold, its
// money free from the next day. A stock the account holds is not bought again. A trade off the stored prices of past years carries no
// dividend of its own, since those prices count every one.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
public static class SharedAccount
{
    // The sessions of six months, which a stock's rise before its buy is read over.
    public const int RiseSessions = 126;

    // A stock's rise over the six months to the last of its closes, the oldest first; none where it holds no price that far back.
    public static double? RiseOf(IReadOnlyList<decimal> closes) =>
        closes.Count > RiseSessions && closes[^(RiseSessions + 1)] is > 0m and var from ? Statistic.FromRatio((closes[^1] / from) - 1m) : null;

    // One trade the account holds: its shares and what the parts it sold have paid in.
    sealed class Position(SharedOrder order, long shares)
    {
        public SharedOrder Order { get; } = order;

        public PaperTrade Trade => Order.Trade;

        public long Shares { get; } = shares;

        public long Left { get; private set; } = shares;

        decimal paid;

        public decimal Cost => (Shares * Trade.Buy) + (Trade.RoundTrip is { } trip ? Shares * trip / 2m : 0m);

        // The parts sold by a day and not paid in yet, paid in now.
        public decimal PayParts(DateOnly session)
        {
            if (PartSales.Of(Trade).Count == 0)
            {
                return 0m;
            }

            var by = PartSales.Paid(Trade, Shares, session);
            var now = by - paid;

            (paid, Left) = (by, PartSales.Left(Trade, Shares, session));

            return now;
        }

        decimal dividends;

        // The dividends its stock paid by a day and not paid in yet, paid in now.
        // see: Paper trades count their dividends as the funds do
        public decimal PayDividends(DateOnly session)
        {
            var by = TradeDividends.Paid(Trade, Shares, session);
            var now = by - dividends;

            dividends = by;

            return now;
        }

        // What the rest pays in on the day the trade ends, none on any other.
        public decimal? PayRest(DateOnly session) =>
            Trade.Ended == session && PartSales.Proceeds(Trade, Shares) is { } proceeds ? proceeds - paid : null;
    }

    public static SharedWalk Walk(
        AccountSettings account,
        IReadOnlyList<SharedOrder> orders,
        IReadOnlyList<DateOnly> sessions,
        Func<SharedOrder, DateOnly, decimal?> close,
        SharedCash cashTo,
        int seed = 0,
        SharedChecks? checks = null)
    {
        var cash = account.Size;
        var held = new Dictionary<string, List<Position>>(StringComparer.Ordinal);
        var open = new List<Position>();
        var offered = new List<SharedTaken>();
        var days = new List<SharedDay>(sessions.Count);
        var byDay = Drawn(orders, cashTo, seed).ToLookup(one => one.Order.Trade.Bought);
        var ordered = cashTo == SharedCash.AsTheAccounts ? orders.ToLookup(order => order.Trade.Ticker, StringComparer.Ordinal) : null;
        var turn = 0;

        // Whether the accounts would have placed no order for a stock on a night: the account held it that night, or waited on an
        // earlier order for it.
        // see: An account buys only what it ordered, so a pick of a stock it held or waited on that night is never bought by its walk
        bool NotOrdered(string ticker, DateOnly listed) =>
            ordered is not null
            && (offered.Any(one => one.Skipped is null && one.Order.Trade is var trade && trade.Ticker == ticker && trade.Bought <= listed && (trade.Ended is not { } ended || ended > listed))
                || ordered[ticker].Any(order => order.Trade.ListedOn < listed && order.Trade.Bought > listed && !NotOrdered(ticker, order.Trade.ListedOn)));

        void Sell(DateOnly session, bool atTheClose)
        {
            foreach (var position in open.ToArray())
            {
                if (atTheClose || !(position.Order.PartsAtTheClose ?? position.Order.SellsAtTheClose))
                {
                    cash += position.PayParts(session);
                }

                if ((atTheClose || !position.Order.SellsAtTheClose) && position.PayRest(session) is { } rest)
                {
                    cash += rest;
                    open.Remove(position);
                    held[position.Trade.Ticker].Remove(position);
                }
            }
        }

        // Whether the account bought an order offered to it, each one kept with what became of it.
        bool Buy(SharedOrder order, DateOnly session)
        {
            var trade = order.Trade;
            var worth = cash + open.Sum(position => position.Left * position.Trade.Buy);

            bool Pass(string why, SharedOrder? heldBy = null, decimal cost = 0m)
            {
                offered.Add(new SharedTaken(order, 0, why, worth) { Cash = cash, Cost = cost, HeldBy = heldBy });

                return false;
            }

            // A part of a holding is bought beside the parts of it bought before.
            if ((held.TryGetValue(trade.Ticker, out var same) && same.Any(one => order.ChosenOn is null || one.Order.ChosenOn != order.ChosenOn || one.Order.Strategy != order.Strategy)) || NotOrdered(trade.Ticker, trade.ListedOn))
            {
                return Pass(PaperAccount.HeldAlready, same is { Count: > 0 } ? same[0].Order : null);
            }

            if (OrderGates.NeverPlaced(trade))
            {
                return Pass(OrderGates.TooClose);
            }

            if (OrderGates.OpenedUnderItsStop(trade.Buy, trade.Stop))
            {
                return Pass(OrderGates.OpenedUnder);
            }

            if (OrderGates.PaysTooClose(trade))
            {
                return Pass(OrderGates.BoughtTooClose);
            }

            if (checks is { LeastReward: { } least } && order.Reward < least)
            {
                return Pass(SharedChecks.GainsTooLittle);
            }

            if (checks is { MostUnder: { } most } && order.Under > most)
            {
                return Pass(SharedChecks.OpenedTooLow);
            }

            var plan = PositionSize.Of(account with { Size = worth, RiskPercent = account.RiskPercent * trade.RiskShare }, trade.SizedAt, trade.Stop, trade.BookHoldings * order.Parts, null);

            if (plan is not { Shares: > 0 })
            {
                return Pass(PaperAccount.NotSized);
            }

            var position = new Position(order, plan.Shares);

            if (checks is { MostInOneIndustry: { } share, IndustryOn: { } industryOn } && industryOn(trade.Ticker, session) is { } industry
                && open.Where(one => industryOn(one.Trade.Ticker, session) == industry).Sum(one => one.Left * one.Trade.Buy) + (plan.Shares * trade.Buy) > share * worth)
            {
                return Pass(SharedChecks.IndustryFull);
            }

            if (position.Cost > cash)
            {
                return Pass(PaperAccount.UnderTheCash, cost: position.Cost);
            }

            cash -= position.Cost;
            offered.Add(new SharedTaken(order, plan.Shares, null, worth));
            open.Add(position);
            (held.TryGetValue(trade.Ticker, out var list) ? list : held[trade.Ticker] = []).Add(position);

            return true;
        }

        // Each strategy buys one of its orders in its turn, its best first and the next where that one is not bought, and the turn
        // goes on from day to day with the strategy after the last that bought.
        void Take(IEnumerable<SharedOrder> due, DateOnly session)
        {
            if (cashTo != SharedCash.Turns)
            {
                foreach (var order in due)
                {
                    Buy(order, session);
                }

                return;
            }

            var waiting = new SortedDictionary<int, Queue<SharedOrder>>(due.GroupBy(order => order.Strategy).ToDictionary(group => group.Key, group => new Queue<SharedOrder>(group)));

            while (waiting.Count > 0)
            {
                var next = waiting.Keys.Where(strategy => strategy >= turn).DefaultIfEmpty(waiting.Keys.First()).First();
                var queue = waiting[next];
                var bought = false;

                while (!bought && queue.Count > 0)
                {
                    bought = Buy(queue.Dequeue(), session);
                }

                if (bought)
                {
                    turn = next + 1;
                }

                if (queue.Count == 0)
                {
                    waiting.Remove(next);
                }
            }
        }

        foreach (var session in sessions)
        {
            cash += open.Sum(position => position.PayDividends(session));
            Sell(session, atTheClose: false);

            var due = byDay[session].Select(one => one.Order).ToArray();

            if (cashTo == SharedCash.AsTheAccounts)
            {
                Take(due, session);
            }
            else
            {
                Take(due.Where(order => order.AtTheOpen), session);
                Take(due.Where(order => !order.AtTheOpen), session);
            }

            Sell(session, atTheClose: true);

            days.Add(At(session, cash, open, close));
        }

        return new SharedWalk(days, offered, cash);
    }

    // The orders in the order they are offered on a day, each day's kept in it.
    static IEnumerable<(SharedOrder Order, int At)> Drawn(IReadOnlyList<SharedOrder> orders, SharedCash cashTo, int seed)
    {
        var each = orders.Select((order, at) => (Order: order, At: at)).ToArray();

        // Each strategy's own ranking: its two readings, the higher first and one without a reading last, then its stock.
        static double Read(double reading) => double.IsNaN(reading) ? double.NegativeInfinity : reading;

        if (cashTo == SharedCash.AsTheAccounts)
        {
            return each.OrderBy(one => one.Order.Trade.Place).ThenBy(one => one.Order.Trade.Ticker, StringComparer.Ordinal);
        }

        if (cashTo == SharedCash.Chance)
        {
            // A holding's later parts are offered where its first part is, so the orders the two rules share draw alike whether the parts
            // stand among them or not; a holding whose first part made no trade draws after every order that did.
            // see: A test of an account is judged by the middle of at least 100 runs and never by one
            static bool IsLater(SharedOrder order) => order.ChosenOn is { } chosen && chosen != order.Trade.ListedOn;
            static (int, string, DateOnly?) HoldingOf(SharedOrder order) => (order.Strategy, order.Trade.Ticker, order.ChosenOn);

            var random = new Random(seed);
            var (drawn, holdings) = (new double[each.Length], new Dictionary<(int, string, DateOnly?), double>());

            foreach (var (order, at) in each.Where(one => !IsLater(one.Order)))
            {
                drawn[at] = holdings[HoldingOf(order)] = random.NextDouble();
            }

            foreach (var (order, at) in each.Where(one => IsLater(one.Order)))
            {
                drawn[at] = holdings.TryGetValue(HoldingOf(order), out var own) ? own : holdings[HoldingOf(order)] = random.NextDouble();
            }

            return each.OrderBy(one => drawn[one.At]);
        }

        var ranked = each
            .OrderByDescending(one => Read(one.Order.Order))
            .ThenByDescending(one => Read(one.Order.ThenBy))
            .ThenBy(one => one.Order.Trade.Ticker, StringComparer.Ordinal)
            .ThenBy(one => one.At);

        return cashTo == SharedCash.Turns
            ? ranked
            : ranked.ToArray().OrderByDescending(one => one.Order.Rise ?? double.NegativeInfinity).ThenBy(one => one.Order.Strategy);
    }

    // What an order the account bought made by a day: its sales less its cost where it ended by then, and otherwise what its sold
    // parts paid in with what is left at that day's price.
    public static decimal Made(SharedTaken taken, DateOnly by, Func<SharedOrder, DateOnly, decimal?> close)
    {
        var (trade, shares) = (taken.Order.Trade, taken.Shares);

        if (trade.Ended is { } ended && ended <= by && PartSales.Made(trade, shares) is { } made)
        {
            return made + TradeDividends.Paid(trade, shares);
        }

        return PartSales.Paid(trade, shares, by) + TradeDividends.Paid(trade, shares, by) + Marked(taken.Order, PartSales.Left(trade, shares, by), by, close) - new Position(taken.Order, shares).Cost;
    }

    // Shares still held at a day's close, at the stock's close that day against their own buy, and at their cost where it holds none.
    static decimal Marked(SharedOrder order, long shares, DateOnly session, Func<SharedOrder, DateOnly, decimal?> close) =>
        close(order, session) is { } now && order.Trade.MarkedAt is > 0m and var from
            ? shares * order.Trade.Buy * (now / from)
            : shares * order.Trade.Buy;

    // The account at a day's close, each holding at its stock's close against its own buy, one with no close that day at its cost.
    static SharedDay At(DateOnly session, decimal cash, IReadOnlyList<Position> open, Func<SharedOrder, DateOnly, decimal?> close)
    {
        var inStocks = 0m;
        var industries = new Dictionary<string, decimal>(StringComparer.Ordinal);

        foreach (var position in open)
        {
            var mark = Marked(position.Order, position.Left, session, close);

            inStocks += mark;

            if (position.Order.Industry is { } industry)
            {
                industries[industry] = industries.GetValueOrDefault(industry) + mark;
            }
        }

        var most = industries.OrderByDescending(one => one.Value).ThenBy(one => one.Key, StringComparer.Ordinal).FirstOrDefault();

        return new SharedDay(session, cash + inStocks, inStocks, most.Key, most.Value);
    }
}
