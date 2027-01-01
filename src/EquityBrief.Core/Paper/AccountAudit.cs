using System.Globalization;
using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// Every account replayed from its first day, its cash, worth and holdings worked again from the shares each buy took and the
// price each sale made, and every order and buy held to each sizing and gate rule from the day that rule began. A breach comes
// back with the account, the stock, the day, the rule with the day it began, and the amount.
// see: Every account is audited from its first day against each sizing and gate rule from the day it began, and a new breach fails the night's proof
public static partial class AccountAudit
{
    // The kinds of account the rules began on at different days.
    public const string RuleAccount = "rule";

    public const string BookAccount = "book";

    public const string VariantAccount = "variant";

    public const string EarlierAccount = "earlier revision";

    public const string PickerAccount = "picker";

    public const string SharedAccount = "Shared account";

    // One account as its walk took its trades: its index, who it is, its kind, the settings it is sized on with its cap, each
    // trade with the shares it bought or why it bought none, and the orders it waited on that bought nothing.
    public sealed record Account(string Index, string Who, string Kind, AccountSettings Settings, IReadOnlyList<PaperTaken> Walked, IReadOnlyList<PaperOrder> Unbought);

    // One new order the night's order changes told the operator to place.
    public sealed record ToldOrder(string Index, string Who, string Ticker, DateOnly Night);

    public sealed record Breach(string Index, string Account, string Ticker, DateOnly On, string Rule, string Amount)
    {
        // The breach as the list says it: the account, which names its index, the stock, the day, the rule and the amount.
        public string Line => FormattableString.Invariant($"{Account} | {Ticker} | {On:yyyy-MM-dd} | {Rule} | {Amount}");
    }

    // Each rule by its words with the day it began.
    public static DateOnly RulesOneHoldingFrom { get; } = new(2026, 11, 25);

    public static DateOnly CapFrom { get; } = new(2026, 11, 7);

    public static DateOnly BookShareFrom { get; } = new(2026, 10, 5);

    public const string OnePosition = "One position a stock";

    public const string OrderedAgain = "No order for a stock it holds or waits on";

    public const string TenthCap = "At most 10% of the account in one stock, counting what it holds";

    public const string OnePercent = "At most its risk setting a trade, half on a graded night";

    public const string BookShare = "A holding with no stop at an equal share of its book";

    public const string Cash = "No buy without the cash";

    public const string StopTooClose = "No order whose stop is under half a typical day below its buy";

    public const string OpenedUnder = "Nothing bought at or under its stop";

    // A rule's words with the day it began, as the list names it.
    public static string Named(string rule, DateOnly? from) =>
        from is { } day && day > DateOnly.MinValue ? rule + " (from " + day.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + ")" : rule + " (from its first day)";

    // The day one position began for an account of a kind: the AI stock picker's from its first night, and every other's from
    // the night it began placing no order for a stock it holds.
    public static DateOnly OneHoldingFor(string kind) =>
        kind == PickerAccount ? DateOnly.MinValue : OrdersFor(kind);

    // The night an account of a kind began placing no order for a stock it holds or waits on: a live rule's or book's, and an
    // earlier revision's while it was the live one, from the night after the operator ordered it, and every other's from the
    // night every account was held to it.
    public static DateOnly OrdersFor(string kind) =>
        kind is RuleAccount or BookAccount or EarlierAccount ? RulesOneHoldingFrom : OrderChanges.OneHoldingFrom;

    // The day the tenth cap began for an account of a kind.
    public static DateOnly CapFor(string kind) => kind == PickerAccount ? DateOnly.MinValue : CapFrom;

    // A cent's give, which the sizing's whole shares never need and a price's rounding may.
    const decimal Give = 0.01m;

    public static IReadOnlyList<Breach> Check(IReadOnlyList<Account> accounts, IReadOnlyList<ToldOrder> told)
    {
        var breaches = new List<Breach>();

        foreach (var account in accounts)
        {
            breaches.AddRange(Replayed(account));

            // The shared account places no order of its own: two strategies may each place one for a stock, and it buys the first alone.
            if (account.Kind != SharedAccount)
            {
                breaches.AddRange(Orders(account, told.Where(order => order.Index == account.Index && order.Who == account.Who)));
            }
        }

        return [.. breaches.Distinct().OrderBy(breach => breach.Index, StringComparer.Ordinal).ThenBy(breach => breach.Account, StringComparer.Ordinal).ThenBy(breach => breach.On).ThenBy(breach => breach.Ticker, StringComparer.Ordinal).ThenBy(breach => breach.Rule, StringComparer.Ordinal)];
    }

    // The account replayed buy by buy in its walk's order, each sale at an open before a session's buys and each at a close after
    // them from the night that began, each buy held to the rules in force.
    // Every trade bought stays on the list with the money it had paid in by a session, so the cash and the shares held on a
    // session are summed over the whole list and never carried from the session before.
    static IEnumerable<Breach> Replayed(Account account)
    {
        var every = new List<(PaperTrade Trade, long Shares)>();
        var oneFrom = OneHoldingFor(account.Kind);
        var capFrom = CapFor(account.Kind);

        static decimal Half(PaperTrade trade, long shares) => trade.RoundTrip is { } trip ? shares * trip / 2m : 0m;

        // Whether what a trade sells on a day was sold as a session's buys were made: a sale at the close is not, on its own day.
        // see: A sale at the close pays for no buy of its own day
        static bool SoldBy(bool atTheClose, DateOnly on, DateOnly session) =>
            on < session || (on == session && !(session > PaperAccount.ClosesPayLastAfter && atTheClose));

        static bool Over(PaperTrade trade, DateOnly session) => trade.Ended is { } ended && SoldBy(PaperAccount.SellsAtTheClose(trade), ended, session) && trade.Sale is not null;

        // What a trade had paid in by a session and the shares it still held: from the first session sold parts are paid in each
        // part at its own sale, and before it the whole at the trade's one sale, as that session's buys were decided.
        // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
        static (decimal In, long Held) Stood(PaperTrade trade, long shares, DateOnly session, bool parts)
        {
            if (!parts)
            {
                return Over(trade, session) ? ((shares * trade.Sale!.Value) - Half(trade, shares), 0) : (0m, shares);
            }

            var (sold, paid) = (0L, 0m);

            foreach (var (_, count, price) in PartSales.Each(trade, shares).Where(part => SoldBy(PaperAccount.PartsSellAtTheClose(trade), part.On, session)))
            {
                (sold, paid) = (sold + count, paid + (count * price) - Half(trade, count));
            }

            return Over(trade, session) ? (paid + ((shares - sold) * PartSales.RestOf(trade)!.Value) - Half(trade, shares - sold), 0) : (paid, shares - sold);
        }

        Breach At(PaperTrade trade, DateOnly on, string rule, DateOnly? from, string amount) =>
            new(account.Index, account.Who, trade.Ticker, on, Named(rule, from), amount);

        var bought = account.Walked
            .Where(one => one.Skipped is null && one.Shares > 0)
            .OrderBy(one => one.Trade.Bought).ThenBy(one => one.Trade.Place).ThenBy(one => one.Trade.Ticker, StringComparer.Ordinal);

        foreach (var (trade, shares, _) in bought)
        {
            // A buy by the first night of the right round trips was decided on the ones charged before it.
            // see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
            PaperTrade Charged(PaperTrade one) => TradeCharges.PayFor(trade.Bought) ? one : one.AsCharged();

            var earlier = every.Select(one => (Trade: Charged(one.Trade), one.Shares)).ToArray();

            // A sale at the open of the session the buy is made on comes first, as the walk sells before it buys.
            var stood = earlier.Select(one => (one.Trade, Shares: Stood(one.Trade, one.Shares, trade.Bought, trade.Bought >= PaperAccount.PartsPaidInFrom))).ToArray();
            var dividends = TradeDividends.PayFor(trade.Bought) ? earlier.Sum(one => TradeDividends.Paid(one.Trade, one.Shares, trade.Bought)) : 0m;
            var cash = account.Settings.Size + stood.Sum(one => one.Shares.In) + dividends - earlier.Sum(one => (one.Shares * one.Trade.Buy) + Half(one.Trade, one.Shares));
            var open = stood.Where(one => !Over(one.Trade, trade.Bought)).Select(one => (one.Trade, Shares: one.Shares.Held)).ToArray();

            var worth = cash + open.Sum(position => position.Shares * position.Trade.Buy);
            var price = trade.SizedAt;
            var held = open.Where(position => position.Trade.Ticker == trade.Ticker).ToArray();

            if (held.Length > 0 && trade.Bought >= oneFrom)
            {
                var first = held[0];

                yield return At(trade, trade.Bought, OnePosition, oneFrom, FormattableString.Invariant($"bought {Shares(shares)} while it held {Shares(held.Sum(position => position.Shares))} bought on {first.Trade.Bought:yyyy-MM-dd}"));
            }

            var inStock = (held.Sum(position => position.Shares) + shares) * price;

            if (trade.Bought >= capFrom && inStock > (worth * PaperAccount.AccountCap) + Give)
            {
                yield return At(trade, trade.Bought, TenthCap, capFrom, FormattableString.Invariant($"{Dollars(inStock)} in the stock, {Percent(inStock, worth)} of {Dollars(worth)}"));
            }

            if (trade.Stop is { } stop && price > stop)
            {
                var atRisk = shares * (price - stop);
                var allowed = worth * account.Settings.RiskPercent / 100m * trade.RiskShare;

                if (atRisk > allowed + Give)
                {
                    yield return At(trade, trade.Bought, OnePercent, null, FormattableString.Invariant($"{Dollars(atRisk)} at risk, {Percent(atRisk, worth)} of {Dollars(worth)} where {Dollars(allowed)} was allowed"));
                }
            }
            else if (trade.Stop is null && trade.BookHoldings is > 0 && trade.Bought >= BookShareFrom)
            {
                var share = worth / trade.BookHoldings.Value;

                if ((shares * price) > share + Give)
                {
                    yield return At(trade, trade.Bought, BookShare, BookShareFrom, FormattableString.Invariant($"{Dollars(shares * price)} where a {trade.BookHoldings}th of the account is {Dollars(share)}"));
                }
            }

            var cost = (shares * trade.Buy) + Half(Charged(trade), shares);

            if (cost > cash + Give)
            {
                yield return At(trade, trade.Bought, Cash, null, FormattableString.Invariant($"cost {Dollars(cost)} with {Dollars(cash)} in cash"));
            }

            if (OrderGates.NeverPlaced(trade))
            {
                yield return At(trade, trade.ListedOn, StopTooClose, OrderGates.TooCloseFrom, FormattableString.Invariant($"stop {Dollars2((trade.OrderStop ?? trade.Stop)!.Value)} under a buy of {Dollars2(trade.OrderPrice!.Value)}, a typical day {trade.TypicalDay:0.00}"));
            }
            else if (OrderGates.PaysTooClose(trade))
            {
                yield return At(trade, trade.ListedOn, StopTooClose, OrderGates.TooCloseFrom, FormattableString.Invariant($"stop {Dollars2(trade.Stop!.Value)} under a buy of {Dollars2(trade.Buy)}, a typical day {trade.TypicalDay:0.00}"));
            }

            if (trade.Bought >= OrderGates.OpenedUnderFrom && OrderGates.OpenedUnderItsStop(trade.Buy, trade.Stop))
            {
                yield return At(trade, trade.Bought, OpenedUnder, OrderGates.OpenedUnderFrom, FormattableString.Invariant($"bought at {Dollars2(trade.Buy)} with its stop at {Dollars2(trade.Stop!.Value)}"));
            }

            every.Add((trade, shares));
        }
    }

    // Each order the account placed on a night it held the stock or waited on an earlier order for it. An order was placed where
    // it bought, where the order changes told it, or where it was listed before the order changes were owed; an account the
    // order changes never told places what its walk reads as ordered.
    static IEnumerable<Breach> Orders(Account account, IEnumerable<ToldOrder> told)
    {
        var from = OrdersFor(account.Kind);
        var toldNights = told.Select(order => (order.Ticker, order.Night)).ToHashSet();
        var decided = new Dictionary<(string Ticker, DateOnly Night), DateOnly>();

        foreach (var one in account.Walked)
        {
            decided.TryAdd((one.Trade.Ticker, one.Trade.ListedOn), one.Trade.Bought);
        }

        foreach (var order in account.Unbought)
        {
            decided.TryAdd((order.Ticker, order.Listed), order.Decided);
        }

        var placed = new HashSet<(string Ticker, DateOnly Night)>(toldNights);

        foreach (var one in account.Walked.Where(one => (one.Skipped is null && one.Shares > 0) || one.Trade.ListedOn < OrderChanges.FirstOwed))
        {
            placed.Add((one.Trade.Ticker, one.Trade.ListedOn));
        }

        foreach (var order in account.Unbought.Where(order => order.Listed < OrderChanges.FirstOwed))
        {
            placed.Add((order.Ticker, order.Listed));
        }

        string? Holding(string ticker, DateOnly night)
        {
            if (account.Walked.FirstOrDefault(one => one.Skipped is null && one.Shares > 0 && one.Trade.Ticker == ticker && one.Trade.Bought <= night && (one.Trade.Ended is not { } ended || ended > night)) is { } held)
            {
                return FormattableString.Invariant($"ordered while it held {Shares(held.Shares)} bought on {held.Trade.Bought:yyyy-MM-dd}");
            }

            return placed.Where(order => order.Ticker == ticker && order.Night < night && decided.GetValueOrDefault(order, order.Night) > night).OrderBy(order => order.Night).Select(order => (DateOnly?)order.Night).FirstOrDefault() is { } waited
                ? FormattableString.Invariant($"ordered while its order of {waited:yyyy-MM-dd} still waited")
                : null;
        }

        if (toldNights.Count == 0)
        {
            // Never told, the account placed each order its walk read as ordered: every trade but one skipped as held or with its
            // stop too close, and each order that bought nothing unless it was listed while the account held the stock or waited.
            foreach (var one in account.Walked.Where(one => one.Skipped is not (PaperAccount.HeldAlready or OrderGates.TooClose)))
            {
                placed.Add((one.Trade.Ticker, one.Trade.ListedOn));
            }

            foreach (var order in account.Unbought.OrderBy(order => order.Listed))
            {
                if (order.Listed < OrderChanges.OneHoldingFrom || Holding(order.Ticker, order.Listed) is null)
                {
                    placed.Add((order.Ticker, order.Listed));
                }
            }
        }

        foreach (var (ticker, night) in placed.Where(order => order.Night >= from).OrderBy(order => order.Night).ThenBy(order => order.Ticker, StringComparer.Ordinal).ToArray())
        {
            if (Holding(ticker, night) is { } why)
            {
                yield return new Breach(account.Index, account.Who, ticker, night, Named(OrderedAgain, from), why);
            }
        }
    }

    // The breaches a night's proof fails on: those its newest earlier list did not hold, or, with no earlier list, those dated
    // on the night.
    public static IReadOnlyList<Breach> New(IReadOnlyList<Breach> breaches, IReadOnlyCollection<string>? known, DateOnly night) =>
        [.. breaches.Where(breach => known is null ? breach.On >= night : !known.Contains(breach.Line))];

    static string Shares(long shares) => shares.ToString("#,0", CultureInfo.InvariantCulture) + (shares == 1 ? " share" : " shares");

    static string Dollars(decimal amount) => "$" + Math.Round(amount, 0, MidpointRounding.AwayFromZero).ToString("#,0", CultureInfo.InvariantCulture);

    static string Dollars2(decimal amount) => "$" + amount.ToString("#,0.00", CultureInfo.InvariantCulture);

    static string Percent(decimal part, decimal whole) => whole > 0m ? (part / whole * 100m).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "none";
}
