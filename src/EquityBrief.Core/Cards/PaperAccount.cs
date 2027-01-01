using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Cards;

// One trade a paper account may take: its stock, the session it was bought on and its price, its stop or none for a book's
// holding, the session it ended on and its price or none while it is open, its round trip in dollars a share or none where
// no cost could be read, its place among the session's buys, for a holding with no stop the most holdings its book can
// hold, and from 19.10, for a trade a list or a book kept, the close its plan was set at, which it is sized from the night
// before, and its buy on the shares the bar store holds now, set only where a split since its buy moved it. Paper trading's page
// reads besides its target, the distance its stop trails where it trails, the sessions it is given, which end of its plan
// its fill opened past, its edge over the same plan on every member or a holding's over its size cut as its fill stored
// it, how a page list's trade ended or why a holding was sold, as stored, and the exit of the menu it is walked under by
// its number, none for its rule's own, with its stop's distance in the night's typical moves, which a trail is counted in.
// see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
// see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
public sealed record PaperTrade(
    string Ticker,
    DateOnly Bought,
    decimal Buy,
    decimal? Stop,
    DateOnly? Ended,
    decimal? Sale,
    decimal? RoundTrip,
    int Place,
    int? BookHoldings = null,
    decimal? Planned = null,
    decimal? MarkedFrom = null,
    DateOnly? Listed = null,
    decimal? Target = null,
    decimal? Trail = null,
    int? Cap = null,
    string? Past = null,
    double? Edge = null,
    string? Outcome = null,
    int? Exit = null,
    double? RiskMoves = null,
    bool Halved = false,
    DateOnly? FiredOn = null,
    string? FiredWhy = null)
{
    // The price the trade is sized from: the price it bought at, and for a trade bought before the first session that rule
    // binds, the close its plan was set at where it was set the night before.
    // see: A trade is sized from the price it buys at and an order from the price it buys at with the stop its plan places from it
    public decimal SizedAt => Bought >= PaperAccount.SizedAtTheBuyFrom ? Buy : Planned ?? Buy;

    // The price every account marks the open trade from against the bar store's closes: its own buy, on the shares the store
    // holds now where a split since moved them, so a close is read against what it paid and never against its buy session's
    // open or close.
    // see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
    public decimal MarkedAt => MarkedFrom ?? Buy;

    // From 24.49 how a walked plan ended, its stop, its take-profit, its trail or its time limit, as the walk names it, none
    // where the walk names none.
    public string? EndedBy { get; init; }

    // The trailing price a walked plan's last close was under, where it stood above its stop; none where it did not.
    // see: A sale on a close says when it sold and names the stop it closed under
    public decimal? GaveUpAt { get; init; }

    // A plan selling half at its take-profit: the session and the open its half sold at, and the open the rest sold at once
    // its walk ended, each as it traded; none where no half sold.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public DateOnly? HalfSoldOn { get; init; }

    public decimal? HalfSale { get; init; }

    // The take-profit a book's half was sold for, which its half's price stands apart from where it sold at the next open; and the close
    // that decided that sale while its open has not come.
    // see: Fundamentals sells at the next open after the close that decides it
    public decimal? HalfAim { get; init; }

    public DateOnly? HalfFiredOn { get; init; }

    // Whether it is a book's that sells at the next open after the close that decides its sale, as every trade of no book does.
    public bool AtTheNextOpen { get; init; }

    public decimal? RestSale { get; init; }

    // The parts a plan's own walk sold of the trade while it held the rest, oldest first; none for a trade selling whole and
    // for a book's or a pick's, whose one half stands above.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public IReadOnlyList<PartSale> Parts { get; init; } = [];

    // The price an open trade's next close is held to where a trailing price has risen over the stop it was placed with; none
    // for any other.
    // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
    public decimal? StandsAt { get; init; }

    // A plan's trade's typical daily move, which the gate on a stop too close to its buy reads, and for an order that waited at a
    // price that price and the stop its plan places from it; none for an order buying at the open and a trade no plan placed.
    // see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
    public double? TypicalDay { get; init; }

    public decimal? OrderPrice { get; init; }

    public decimal? OrderStop { get; init; }

    // The dividends its stock paid while the trade was held, oldest first; none for a trade off the stored prices of past years.
    // see: Paper trades count their dividends as the funds do
    public IReadOnlyList<TradeDividend> Dividends { get; init; } = [];

    // The round trip the accounts charged it before its stored one was read over its own rule's risk, where that came to other money;
    // none for every other trade.
    // see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
    public decimal? ChargedBefore { get; init; }

    // The trade at the round trip a buy decided before then was sized and paid for with.
    public PaperTrade AsCharged() => ChargedBefore is { } was ? this with { RoundTrip = was } : this;

    // From 21.9 the share of the account's risk setting the trade is sized at: half on a night its rule's graded exposure
    // held one of its two switches, and the whole otherwise.
    // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
    public decimal RiskShare => Halved ? 0.5m : 1m;

    // The night that listed it, which an account's start and its versions are read by.
    public DateOnly ListedOn => Listed ?? Bought;

    // A book holding's stop as its own exit placed it, which its orders name and its sizing never reads.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public decimal? ExitStop { get; init; }

    // The stop a book's holding was bought with where half of it has sold and its stop was raised, which its result per $1 risked
    // is still measured from; none for a trade whose stop stands where it was placed.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    public decimal? FirstStop { get; init; }

    // Why its comparison with the index's other stocks never comes, none while it holds one or waits on it.
    // see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
    public string? Uncompared { get; init; }

    // The trade as its account sells it, which every page draws: a book holding whose own exit placed a stop carries that stop,
    // the one the account's walk sells it by, where the walk's sizing reads none.
    // see: Every page draws the stop an account sells a trade by, a book holding's the one its own exit placed
    public PaperTrade AsSold() => Stop is null && ExitStop is { } exit ? this with { Stop = exit } : this;
}

// An order an account could place: its stock, the night that listed it, and the session it was bought on or, where it was not
// bought, its last, so the account waited on it on every night before that one.
// see: An account buys only what it ordered, so a pick of a stock it held or waited on that night is never bought by its walk
public readonly record struct PaperOrder(string Ticker, DateOnly Listed, DateOnly Decided);

// What became of one trade in an account: the shares it bought, none where it was skipped, and why it was skipped; and
// whether it was bought while the account held the stock and so is left out of the rule's results.
// see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
public sealed record PaperTaken(PaperTrade Trade, long Shares, string? Skipped)
{
    public bool LeftOut { get; init; }
}

// An account's walk: its value at the close of each session, each trade as the account took or skipped it, how many were
// taken, skipped and uncosted, its return and its worst drop from a high, the fund's return over the same sessions or the
// first session the fund's series holds where it starts later, the first session its open positions are marked from,
// the value before it realized alone, and each session's return on the account's size, which its chart draws.
public sealed record PaperWalk(
    IReadOnlyList<(DateOnly Session, decimal Value)> Values,
    IReadOnlyList<PaperTaken> Trades,
    int Taken,
    int Skipped,
    int Uncosted,
    double? Return,
    double? WorstDrop,
    double? FundReturn,
    DateOnly? FundFrom,
    DateOnly? MarkedFrom,
    IReadOnlyList<(DateOnly Session, double Return)> Returns)
{
    // The account's return less the fund's over the same sessions, none where either is not read.
    public double? Difference => Return is { } own && FundReturn is { } fund ? own - fund : null;

    // The account as its last session left it: its free cash, what the shares its open trades still hold cost and how many are
    // open, which its header draws.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    public decimal Cash { get; init; }

    public decimal Invested { get; init; }

    public int Open { get; init; }

    // What the account holds at its last session, its cash and its open trades at their marks, and what the trades left out of
    // its rule's results made or lost; its values, return, worst drop and each session's return are its results, which count
    // without them.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    public decimal? Held { get; init; }

    public decimal LeftOut { get; init; }
}

// A paper account walked when a page is read, from the stored trades and the account file: each trade sized off the
// account's value at its buy, its cash and its open positions at cost, by the card's own sizing; a book's holding an
// equal share across the most holdings its book can hold. On each session what sells at the open is paid in first, then the
// trades bought in their stored place order, a trade the free cash cannot buy skipped and counted, and what sells at the
// close is paid in last; until the first night that ends it a sale at the close was paid in with the rest, before the buys. Each
// trade pays its round trip, half at its buy and half at its sale, one with none read uncosted and counted. Each session's
// value marks the shares an open position still holds by the ratio of its stock's closes, so a split moves nothing; before
// its stock's close is read a position stands at its cost and the walk says from when it marks. No store, log or export
// holds a figure of it.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
// see: A rule's scorecard draws its test years and its record since it went live as two halves, and never adds them together
// see: A sale at the close pays for no buy of its own day
public static partial class PaperAccount
{
    public const string UnderTheCash = "the free cash was under its cost";

    public const string NotSized = "the plan sizes no shares";

    // A trade of a stock the account already holds, skipped: no account holds one stock twice.
    // see: No account holds one stock twice or places an order for a stock it holds or waits on
    public const string HeldAlready = "the account holds it already";

    // The first session a trade is sized from the price it bought at; a trade bought before it keeps the shares it bought.
    // see: A trade is sized from the price it buys at and an order from the price it buys at with the stop its plan places from it
    public static DateOnly SizedAtTheBuyFrom { get; } = new(2026, 12, 1);

    // The first session a buy is sized and paid for from an account whose sold parts are cash and whose holdings are the shares
    // left; an earlier buy was decided on every part's money coming in with the trade's end, and stands as it was made.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public static DateOnly PartsPaidInFrom { get; } = new(2026, 12, 18);

    // The night after which a sale at the close pays for no buy of its own day, the first night this account's dividends count: a
    // buy by it was decided on that day's sales at the close, and stands as it was made.
    // see: A sale at the close pays for no buy of its own day
    public static DateOnly ClosesPayLastAfter { get; } = TradeDividends.FirstNight;

    // Whether what a trade sells is sold at a close: a monthly strategy's, a stock leaving its index at its last close as a member, and
    // a trade sold on the day it was bought. Every other sale is made at an open, a monthly strategy's that sells at the next open among
    // them, but for one whose stock never opened again after the close that decided it.
    // see: A sale at the close pays for no buy of its own day
    // see: Fundamentals sells at the next open after the close that decides it
    public static bool SellsAtTheClose(PaperTrade trade) =>
        trade.Ended == trade.Bought
        || (trade.AtTheNextOpen ? trade.Ended is { } ended && trade.FiredOn == ended
            : trade.BookHoldings is not null || trade.Outcome == Families.RuleWording.IndexFamilies.LeftTheIndex);

    // Whether the parts a trade sold while the rest was held were sold at a close, which how the rest ended later says nothing of: a
    // monthly strategy's were, and every other trade's at the open after the close that decided them, but for one whose stock never
    // opened again. A part sold at an open paid for that day's buys, and still does once the rest is sold as its stock leaves its index.
    // see: A sale at the close pays for no buy of its own day
    // see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
    public static bool PartsSellAtTheClose(PaperTrade trade) =>
        trade.BookHoldings is not null && (!trade.AtTheNextOpen || (trade.HalfSoldOn is { } sold && trade.HalfFiredOn == sold));

    // One trade an account holds: the shares it bought, those it still holds and what the parts it sold paid in.
    sealed class HeldTrade(PaperTrade trade, long shares)
    {
        public PaperTrade Trade { get; } = trade;

        public long Shares { get; } = shares;

        public long Left { get; private set; } = shares;

        public decimal Paid { get; private set; }

        public decimal Cost => (Shares * Trade.Buy) + (Trade.RoundTrip is { } trip ? Shares * trip / 2m : 0m);

        // The trade and its cost as a buy by the first night of the right round trips was decided on them.
        // see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
        public PaperTrade Charged { get; } = trade.AsCharged();

        public decimal CostThen => Cost + TradeCharges.Over(Trade, Shares);

        // What its dividends have paid in.
        public decimal Dividends { get; private set; }

        // The dividends its stock paid by a session and not yet paid in, paid in now.
        // see: Paper trades count their dividends as the funds do
        public decimal PayDividends(DateOnly session)
        {
            if (Trade.Dividends.Count == 0)
            {
                return 0m;
            }

            var paid = TradeDividends.Paid(Trade, Shares, session);
            var now = paid - Dividends;

            Dividends = paid;

            return now;
        }

        // The parts sold by a session and not yet paid in, paid in now.
        public decimal Pay(DateOnly session)
        {
            if (PartSales.Of(Trade).Count == 0)
            {
                return 0m;
            }

            var paid = PartSales.Paid(Trade, Shares, session);
            var now = paid - Paid;

            (Paid, Left) = (paid, PartSales.Left(Trade, Shares, session));

            return now;
        }
    }

    // The price a stored trade ended at: a swing trade's buy and its result in multiples of its risk over the distance
    // to its stop, a book's holding its buy grown by its result, so a split since moves neither; none while it is open
    // or where its result was not read. From 19.10 a trade bought at its next session's open states its result in the
    // risk its plan's close put up, or as a fraction of that close for a holding, so the distance is read from that
    // close, `planned`, and the sale is the buy moved by it.
    public static decimal? SaleOf(decimal buy, decimal? stop, DateOnly? ended, double? result, bool book, decimal? planned = null) =>
        ended is null || result is not { } made ? null
        : book ? buy + ((planned ?? buy) * (Statistic.ToPrice(made * 100) / 100m))
        : stop is { } floor && (planned ?? buy) > floor ? buy + (Statistic.ToPrice(made) * ((planned ?? buy) - floor))
        : null;

    // A trade's round trip in dollars a share: the one its own table stores, in multiples of its risk or as a fraction of
    // its buy; else the member readings' cost on its buy session, in per cent of the buy; else the published table at the
    // company value read on its buy session, a company valued at none read in the table's $1 to 2 billion band; none
    // where the store holds no bar for its buy session.
    public static decimal? RoundTripOf(decimal buy, decimal? stop, double? storedRisks, double? storedFraction, double? readPercent, bool barHeld, decimal? value, decimal? planned = null) =>
        storedRisks is { } risks && stop is { } floor && (planned ?? buy) > floor ? Statistic.ToPrice(risks) * ((planned ?? buy) - floor)
        : storedFraction is { } fraction ? Statistic.ToPrice(fraction * 100) / 100m * buy
        : readPercent is { } percent ? Statistic.ToPrice(percent) / 100m * buy
        : barHeld ? EquityBrief.Core.Readings.TradeCost.RoundTrip(value, buy, buy)
        : null;

    public static PaperWalk Walk(
        AccountSettings account,
        IReadOnlyList<PaperTrade> trades,
        IReadOnlyList<DateOnly> sessions,
        Func<string, DateOnly, decimal?> close,
        Func<DateOnly, decimal?>? fund = null,
        DateOnly? oneHoldingFrom = null,
        IReadOnlyList<PaperOrder>? unbought = null,
        bool leaveOutHeldTwice = false)
    {
        var cash = account.Size;

        // The free cash a buy before the first session sold parts are paid in was decided on, each trade's whole sale coming in as
        // it ended.
        var decidedOn = account.Size;

        // What every trade's dividends have paid in, which a buy by the first night that counts them was not decided on.
        var dividends = 0m;

        // What the right round trips have left in the cash that the ones charged before took out, which a buy by their first night was
        // not decided on.
        // see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
        var spared = 0m;
        var open = new List<HeldTrade>();
        var taken = new List<PaperTaken>();
        var values = new List<(DateOnly, decimal)>();
        DateOnly? markedFrom = null;

        // A rule's trade bought while its account held the stock stays in the account, its cash spent and its sale paid in, and
        // what it made or lost is taken out of each session's value, which is the rule's results.
        // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
        var twice = new HashSet<PaperTrade>(ReferenceEqualityComparer.Instance);
        var leftOutSold = 0m;
        var leftOutOpen = 0m;
        var holds = account.Size;

        // The first night whose order the account places none of for a stock it holds or waits on that night, and every order it
        // could have placed, bought or not.
        DateOnly? ordersFrom = oneHoldingFrom is { } holdingFrom ? (holdingFrom > Paper.OrderChanges.OneHoldingFrom ? holdingFrom : Paper.OrderChanges.OneHoldingFrom) : null;
        var orders = (ordersFrom is null ? [] : trades.Where(trade => !Paper.OrderGates.NeverPlaced(trade)).Select(trade => new PaperOrder(trade.Ticker, trade.ListedOn, trade.Bought)).Concat(unbought ?? []))
            .ToLookup(order => order.Ticker, StringComparer.Ordinal);

        // Whether the account placed no order for a stock on a night: it held the stock that night, or waited on an earlier order
        // for it.
        // see: An account buys only what it ordered, so a pick of a stock it held or waited on that night is never bought by its walk
        bool NotOrdered(string ticker, DateOnly listed) =>
            listed >= ordersFrom
            && (taken.Any(one => one.Skipped is null && one.Trade.Ticker == ticker && one.Trade.Bought <= listed && (one.Trade.Ended is not { } ended || ended > listed))
                || orders[ticker].Any(order => order.Listed < listed && order.Decided > listed && !NotOrdered(ticker, order.Listed)));

        // The parts sold by a session are paid in and the trades ending on it sold at their price: what was sold at an open before the
        // session's buys, and what was sold at its close with them; a holding's dividend is paid in as its day opens, whenever it sells.
        // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
        void PayIn(DateOnly session, bool closed)
        {
            foreach (var position in open.ToArray())
            {
                var paid = position.PayDividends(session);

                dividends += paid;
                cash += paid;

                if (closed || !PartsSellAtTheClose(position.Trade))
                {
                    var before = position.Left;

                    cash += position.Pay(session);
                    spared += TradeCharges.Over(position.Trade, before - position.Left);
                }

                if ((!closed && SellsAtTheClose(position.Trade)) || position.Trade.Ended != session || PartSales.Proceeds(position.Trade, position.Shares) is not { } proceeds)
                {
                    continue;
                }

                cash += proceeds - position.Paid;
                spared += TradeCharges.Over(position.Trade, position.Left);
                decidedOn += PartSales.PaidFor(position.Charged, position.Shares, position.Trade.Sale!.Value);
                open.Remove(position);

                if (twice.Contains(position.Trade))
                {
                    leftOutSold += proceeds + position.Dividends - position.Cost;
                }
            }
        }

        foreach (var session in sessions)
        {
            var closesLast = session > ClosesPayLastAfter;

            PayIn(session, closed: !closesLast);

            foreach (var trade in trades.Where(trade => trade.Bought == session).OrderBy(trade => trade.Place).ThenBy(trade => trade.Ticker, StringComparer.Ordinal))
            {
                // A trade listed from the night given, of a stock the account holds, is skipped.
                // see: No account holds one stock twice or places an order for a stock it holds or waits on
                if ((oneHoldingFrom is { } from && trade.ListedOn >= from && open.Any(position => position.Trade.Ticker == trade.Ticker)) || NotOrdered(trade.Ticker, trade.ListedOn))
                {
                    taken.Add(new PaperTaken(trade, 0, HeldAlready));

                    continue;
                }

                // An order waiting at a price its stop sits too close under is never placed; a buy at or under its stop buys
                // nothing, and nor does one whose stop sits too close under the price it pays.
                // see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
                // see: An account reads a stop for being too close from the price it pays, and an order waiting at a price is also read from that price before it is placed
                if (Paper.OrderGates.NeverPlaced(trade))
                {
                    taken.Add(new PaperTaken(trade, 0, Paper.OrderGates.TooClose));

                    continue;
                }

                if (trade.Bought >= Paper.OrderGates.OpenedUnderFrom && Paper.OrderGates.OpenedUnderItsStop(trade.Buy, trade.Stop))
                {
                    taken.Add(new PaperTaken(trade, 0, Paper.OrderGates.OpenedUnder));

                    continue;
                }

                if (Paper.OrderGates.PaysTooClose(trade))
                {
                    taken.Add(new PaperTaken(trade, 0, Paper.OrderGates.BoughtTooClose));

                    continue;
                }

                var partsPaid = trade.Bought >= PartsPaidInFrom;
                var free = !partsPaid ? decidedOn : cash - (TradeDividends.PayFor(trade.Bought) ? 0m : dividends) - (TradeCharges.PayFor(trade.Bought) ? 0m : spared);

                long Held(HeldTrade position) => partsPaid ? position.Left : position.Shares;

                var worth = free + open.Sum(position => Held(position) * position.Trade.Buy);
                var sized = account with { Size = worth };

                // What the account already holds in the stock counts against its cap, from the night no account holds one stock twice.
                // see: No buy takes a stock past a tenth of its account, counting every open trade and waiting order in it
                var holding = trade.ListedOn >= Paper.OrderChanges.OneHoldingFrom ? open.Where(position => position.Trade.Ticker == trade.Ticker).Sum(Held) * trade.SizedAt : 0m;
                var plan = PositionSize.Of(sized with { RiskPercent = sized.RiskPercent * trade.RiskShare }, trade.SizedAt, trade.Stop, trade.BookHoldings, null, holding);

                if (plan is not { Shares: > 0 })
                {
                    taken.Add(new PaperTaken(trade, 0, NotSized));

                    continue;
                }

                var bought = new HeldTrade(trade, plan.Shares);

                if (bought.CostThen > free)
                {
                    taken.Add(new PaperTaken(trade, 0, UnderTheCash));

                    continue;
                }

                var again = leaveOutHeldTwice && open.Any(position => position.Trade.Ticker == trade.Ticker);

                cash -= bought.Cost;
                spared += TradeCharges.Over(trade, plan.Shares);
                decidedOn -= bought.CostThen;
                taken.Add(new PaperTaken(trade, plan.Shares, null) { LeftOut = again });

                if (again)
                {
                    twice.Add(trade);
                }

                // A trade bought and ended on one session is sold at once, and a part sold on it paid in, or both at the close where
                // that is paid in last.
                if (closesLast)
                {
                    open.Add(bought);
                }
                else if (trade.Ended == session && PartSales.Proceeds(trade, plan.Shares) is { } came)
                {
                    cash += came;
                    spared += TradeCharges.Over(trade, plan.Shares);
                    decidedOn += PartSales.PaidFor(bought.Charged, plan.Shares, trade.Sale!.Value);

                    if (again)
                    {
                        leftOutSold += came - bought.Cost;
                    }
                }
                else
                {
                    cash += bought.Pay(session);
                    spared += TradeCharges.Over(trade, bought.Shares - bought.Left);
                    open.Add(bought);
                }
            }

            PayIn(session, closed: true);

            var marked = true;
            var value = cash;

            leftOutOpen = 0m;

            foreach (var position in open)
            {
                var trade = position.Trade;
                var mark = position.Left * trade.Buy;

                if (close(trade.Ticker, session) is { } now && trade.MarkedAt is var then && then > 0m)
                {
                    mark = position.Left * trade.Buy * (now / then);
                }
                else
                {
                    marked = false;
                }

                value += mark;

                if (twice.Contains(trade))
                {
                    leftOutOpen += mark + position.Paid + position.Dividends - position.Cost;
                }
            }

            if (!marked)
            {
                markedFrom = null;
            }
            else
            {
                markedFrom ??= session;
            }

            holds = value;
            values.Add((session, value - leftOutSold - leftOutOpen));
        }

        var peak = account.Size;
        var worst = 0m;

        foreach (var (_, value) in values)
        {
            peak = Math.Max(peak, value);
            worst = Math.Max(worst, peak > 0m ? (peak - value) / peak : 0m);
        }

        var held = fund is null ? new PaperFund(null, null) : FundOver(sessions, fund);

        return new PaperWalk(
            values,
            taken,
            taken.Count(one => one.Skipped is null),
            taken.Count(one => one.Skipped is not null),
            taken.Count(one => one.Skipped is null && one.Trade.RoundTrip is null),
            values.Count > 0 ? Statistic.FromRatio((values[^1].Item2 / account.Size) - 1m) : null,
            values.Count > 0 ? Statistic.FromRatio(worst) : null,
            held.Return,
            held.From,
            markedFrom,
            [.. values.Select(one => (one.Item1, Statistic.FromRatio((one.Item2 / account.Size) - 1m)))])
        {
            Cash = cash,
            Invested = open.Sum(position => position.Left * position.Trade.Buy),
            Open = open.Count,
            Held = holds,
            LeftOut = leftOutSold + leftOutOpen,
        };
    }

    // The most of an account's value a position holds in a rule's paper account, from the 19.4 correction of 2026-11-07 each
    // rule's own, whatever a pick's card is capped at: a position risks the risk setting and holds at most a tenth, so an
    // account holds ten before the free cash runs out.
    // see: Each rule's paper account sizes a position by its risk and caps it at a tenth of the account, whatever a pick's card is capped at
    public const decimal AccountCap = 0.1m;

    // From the 21.11 correction of 2026-11-07 the live setups' accounts, averaged: each live rule's own account given an equal
    // share of one account of the settings' size from the day every one of them counts, so it holds what each holds and
    // skips what each skips, and no pick twice. Each account's growth is read from its value at the close of the session
    // before that day, or the account's size where it starts on it; the averaged account's value on each session is its size
    // times the mean of those growths. Its trades are each account's bought on or after that day or still open on it, its
    // skips each account's from that day. Nothing is walked again and nothing is stored.
    // see: The averaged account gives each live rule's own account an equal share, from the day every one of them counts
    public static AveragedWalk Averaged(decimal size, IReadOnlyList<(string Family, PaperWalk Walk)> accounts, IReadOnlyList<DateOnly> sessions, Func<DateOnly, decimal?>? fund = null)
    {
        var values = new List<(DateOnly Session, decimal Value)>();
        var trades = new List<(string Family, PaperTaken Taken)>();

        if (sessions.Count > 0 && accounts.Count > 0)
        {
            var since = sessions[0];
            var bases = accounts.Select(account => account.Walk.Values.Where(one => one.Session < since).Select(one => one.Value).DefaultIfEmpty(size).Last()).ToArray();

            foreach (var session in sessions)
            {
                var growth = accounts.Select((account, at) =>
                    account.Walk.Values.Where(one => one.Session <= session).Select(one => one.Value).DefaultIfEmpty(bases[at]).Last() / (bases[at] > 0m ? bases[at] : size));

                values.Add((session, size * growth.Average()));
            }

            trades.AddRange(accounts.SelectMany(account => account.Walk.Trades
                .Where(one => one.Skipped is null ? one.Trade.Bought >= since || one.Trade.Ended is null || one.Trade.Ended >= since : one.Trade.Bought >= since)
                .Select(one => (account.Family, one))));
        }

        var peak = size;
        var worst = 0m;

        foreach (var (_, value) in values)
        {
            peak = Math.Max(peak, value);
            worst = Math.Max(worst, peak > 0m ? (peak - value) / peak : 0m);
        }

        var held = fund is null ? new PaperFund(null, null) : FundOver(sessions, fund);
        var marked = accounts.Select(account => account.Walk.MarkedFrom).ToArray();

        return new AveragedWalk(
            new PaperWalk(
                values,
                [.. trades.Select(one => one.Taken)],
                trades.Count(one => one.Taken.Skipped is null),
                trades.Count(one => one.Taken.Skipped is not null),
                trades.Count(one => one.Taken.Skipped is null && one.Taken.Trade.RoundTrip is null),
                values.Count > 0 && size > 0m ? Statistic.FromRatio((values[^1].Value / size) - 1m) : null,
                values.Count > 0 ? Statistic.FromRatio(worst) : null,
                held.Return,
                held.From,
                marked.Length > 0 && marked.All(one => one is not null) ? marked.Max() : null,
                [.. values.Select(one => (one.Session, size > 0m ? Statistic.FromRatio((one.Value / size) - 1m) : 0.0))]),
            trades,
            accounts.Count);
    }

    // A fund's return over sessions, its close on the last over its close on the first; where its series holds no close on
    // the first, no return and the first session it holds one.
    public static PaperFund FundOver(IReadOnlyList<DateOnly> sessions, Func<DateOnly, decimal?> fund)
    {
        if (sessions.Count == 0)
        {
            return new PaperFund(null, null);
        }

        if (fund(sessions[0]) is { } first && first > 0m && fund(sessions[^1]) is { } last)
        {
            return new PaperFund(Statistic.FromRatio((last / first) - 1m), null);
        }

        return new PaperFund(null, sessions.FirstOrDefault(session => fund(session) is not null) is var held && held != default ? held : null);
    }
}

// A fund's return over an account's sessions, or where its series starts later the first session it holds a close.
public sealed record PaperFund(double? Return, DateOnly? From);

// From the 21.11 correction of 2026-11-07 the live setups' accounts, averaged: its walk, each trade and each skip of the
// accounts it averages over its days with the family whose account took it, and how many accounts it averages.
public sealed record AveragedWalk(PaperWalk Walk, IReadOnlyList<(string Family, PaperTaken Taken)> Trades, int Accounts);
