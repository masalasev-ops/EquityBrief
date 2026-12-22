using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// One stored session of a stock: its open, high, low and close as stored and its close as traded.
public readonly record struct StoredSession(DateOnly Session, double Open, double High, double Low, double Close, double RawClose);

// One line of a night's order changes saying the session's bars did not act where a check read the price reached, and what
// that night's checks read of it: the price watched, the trade's buy session where it holds one, and the day's low, high and
// last trade.
public sealed record DiffersLine(string Index, string Who, string Ticker, string Words);

public sealed record CheckRead(string Who, string Ticker, string Kind, double Price, DateOnly? HeldSince, double? Low, double? High, double? Last);

// Every order and trade held to the first session its prices as traded cross its price, by its own rule: a buy at a level
// on the session's low, bought at the open where it opens at or under it, and not where the level's floor or its stop refuses
// the fill; a stop on a close under it and a take-profit on a close at or over it, each sold at the next session's open. An
// account that did not act on that session is a breach naming the stock, the account and the session. A take-profit selling
// in parts is held to its stop until its first part's price is reached, since the account's row books one sale for the whole.
// see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
// see: The account audit holds each order and trade to the first session its prices as traded cross its price, and each line saying the bars did not act names one of the walk's four reasons
public static partial class AccountAudit
{
    public const string Crossed = "An order or trade acts on the first session its prices as traded cross its price";

    public static IReadOnlyList<Breach> Crossings(IReadOnlyList<PlannedTradeRow> planned, IReadOnlyList<Account> accounts, IReadOnlyDictionary<string, IReadOnlyList<StoredSession>> bars, DateOnly night)
    {
        var breaches = new List<Breach>();

        foreach (var row in planned)
        {
            if (bars.TryGetValue(row.Ticker, out var stored) && Crossing(row, stored, night) is { } breach)
            {
                breaches.Add(breach);
            }
        }

        foreach (var account in accounts.Where(account => account.Kind == PickerAccount))
        {
            foreach (var taken in account.Walked.Where(taken => taken.Skipped is null))
            {
                if (bars.TryGetValue(taken.Trade.Ticker, out var stored) && PickerCrossing(account, taken.Trade, stored, night) is { } breach)
                {
                    breaches.Add(breach);
                }
            }
        }

        return breaches;
    }

    // The session's prices as traded on the shares of the session named.
    static (DateOnly[] Sessions, double[] Opens, double[] Lows, double[] Closes) Traded(IReadOnlyList<StoredSession> stored, int on, DateOnly night)
    {
        var through = stored.Where(one => one.Session <= night).ToArray();
        var multipliers = AsTraded.Multipliers([.. through.Select(one => (one.Close, one.RawClose))], on);

        return (
            [.. through.Select(one => one.Session)],
            [.. through.Select((one, at) => one.Open * multipliers[at])],
            [.. through.Select((one, at) => one.Low * multipliers[at])],
            [.. through.Select((one, at) => one.Close * multipliers[at])]);
    }

    static Breach? Crossing(PlannedTradeRow row, IReadOnlyList<StoredSession> stored, DateOnly night)
    {
        var order = row.Order;
        var pick = stored.Select(one => one.Session).ToList().IndexOf(row.Listed);

        if (pick < 0 || order.PlacesNoPrice())
        {
            return null;
        }

        var (sessions, opens, lows, closes) = Traded(stored, pick, night);
        var ended = row.FilledOn is null ? CancelledOn(row.Why, row.Listed) ?? row.WhyOn : null;
        var last = ended is { } on ? Math.Min(sessions.Length - 1, Array.FindLastIndex(sessions, session => session <= on)) : sessions.Length - 1;

        if (order.Window > 0 && order.Level is { } level && order.Range is null && order.Entry != PlanPoints.FirstPullback)
        {
            for (var bar = pick + 1; bar <= Math.Min(pick + order.Window, last); bar++)
            {
                if (!(opens[bar] > 0) || (opens[bar] > level && lows[bar] > level))
                {
                    continue;
                }

                var fill = opens[bar] <= level ? opens[bar] : level;
                var refused = (order.LevelFloor is { } floor && fill < floor)
                    || PlanPoints.StopOf(order.Stop, fill, order.RuleStop, order.ZoneStop, order.TypicalDay) is not { } stop || !(fill > stop);

                if (!refused && (row.FilledOn is not { } filledOn || filledOn > sessions[bar]))
                {
                    return new Breach(row.Index, row.Owner, row.Ticker, sessions[bar], Crossed, Invariant($"its buy at {Money(level)}, the session opening at {Money(opens[bar])} and trading down to {Money(lows[bar])} as it traded, and the account did not buy"));
                }

                break;
            }
        }

        if (row.FilledOn is not { } filled || row.Fill is not { } paid)
        {
            return null;
        }

        var fillBar = Array.IndexOf(sessions, filled);
        var price = Statistic.FromPrice(paid);

        // A buy at or under its stop buys nothing, so nothing is held to sell.
        if (fillBar < 0 || PlanPoints.StopOf(order.Stop, price, order.RuleStop, order.ZoneStop, order.TypicalDay) is not { } placed || !(price > placed))
        {
            return null;
        }

        var takeProfitFrom = order.TakeProfitAddedOn is { } added ? Array.FindIndex(sessions, session => session > added) is var at && at >= 0 ? at : sessions.Length : 0;

        return Sold(row.Index, row.Owner, row.Ticker, sessions, closes, fillBar, price, placed, order.SaleWalked(price, placed, takeProfitFrom), row.EndedOn);
    }

    // The session before the day an order was cancelled with its revision, as its row's words name the day, the year its
    // listing's or the next where the day falls before it; none for an order not cancelled.
    internal static DateOnly? CancelledOn(string? words, DateOnly listed)
    {
        if (words is not { } why || !why.StartsWith(PlanOrderWords.ReplacedOpening, StringComparison.Ordinal)
            || !DateOnly.TryParseExact(why[PlanOrderWords.ReplacedOpening.Length..].TrimEnd('.') + " " + listed.Year.ToString(CultureInfo.InvariantCulture), "d MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return null;
        }

        return (day < listed ? day.AddYears(1) : day).AddDays(-1);
    }

    static Breach? PickerCrossing(Account account, PaperTrade trade, IReadOnlyList<StoredSession> stored, DateOnly night)
    {
        var pick = stored.Select(one => one.Session).ToList().IndexOf(trade.Bought);

        if (pick < 0 || trade.Stop is not { } stop)
        {
            return null;
        }

        var (sessions, _, _, closes) = Traded(stored, stored.Count - 1, night);
        var sale = trade.Trail is null
            ? new PlanSale(trade.Target is { } whole ? Statistic.FromPrice(whole) : null, null, [])
            : new PlanSale(null, Statistic.FromPrice(trade.Trail.Value), []) { HalfAt = trade.Target is { } half ? Statistic.FromPrice(half) : null };

        return Sold(account.Index, account.Who, trade.Ticker, sessions, closes, pick, Statistic.FromPrice(trade.Buy), Statistic.FromPrice(stop), sale, trade.Ended);
    }

    // The first close from the fill's session under the stop or at or over the take-profit, sold at the next session's open, and
    // a breach where the account held the trade past that open; none where it sold before, or where a part of the take-profit
    // was reached first.
    static Breach? Sold(string index, string who, string ticker, DateOnly[] sessions, double[] closes, int fillBar, double fill, double stop, PlanSale sale, DateOnly? ended)
    {
        var parts = new List<double>();

        if (sale.HalfAt is { } half)
        {
            parts.Add(half);
        }

        parts.AddRange(sale.Staged.Where(level => level > fill));
        parts.AddRange(sale.Parts);

        for (var bar = fillBar; bar + 1 < sessions.Length; bar++)
        {
            if (ended is { } sold && sold <= sessions[bar + 1])
            {
                return null;
            }

            if (closes[bar] < stop)
            {
                return new Breach(index, who, ticker, sessions[bar], Crossed, Invariant($"its stop at {Money(stop)}, the session closing at {Money(closes[bar])} as it traded, and the account did not sell at the next open"));
            }

            if (parts.Count > 0 && closes[bar] >= parts.Min() && bar >= sale.TakeProfitFromBar)
            {
                return null;
            }

            if (sale.Target is { } target && closes[bar] >= target && (!sale.TargetIsTakeProfit || bar >= sale.TakeProfitFromBar))
            {
                return new Breach(index, who, ticker, sessions[bar], Crossed, Invariant($"its take-profit at {Money(target)}, the session closing at {Money(closes[bar])} as it traded, and the account did not sell at the next open"));
            }
        }

        return null;
    }

    public const string Differs = "A line saying the night's bars did not act gives one of the walk's four reasons";

    // Each line of the night's order changes saying its bars did not act, held to the four reasons the walk gives: the
    // provider's bar and the check's quote disagree, both prices stated; the close reached the price and the sale waits for the
    // next open; a take-profit already reached on an earlier close, which sold its part then; or the day's prices crossed the
    // price and the close did not, the rule acting on the close. A book sells at the close that reaches its take-profit, so
    // such a close it did not sell at waits for nothing. A line none of the four explains is a breach naming the stock and the
    // session.
    public static IReadOnlyList<(Breach? Breach, string Reason)> Explained(IReadOnlyList<DiffersLine> lines, IReadOnlyList<CheckRead> reads, IReadOnlyDictionary<string, IReadOnlyList<StoredSession>> bars, DateOnly night)
    {
        var told = new List<(Breach?, string)>();

        foreach (var line in lines)
        {
            var kind = line.Words.Contains("its buy", StringComparison.Ordinal) ? Quotes.ReachChecks.Buy : line.Words.Contains(Quotes.ReachChecks.TakeProfit, StringComparison.Ordinal) ? Quotes.ReachChecks.TakeProfit : Quotes.ReachChecks.Stop;
            var read = reads.LastOrDefault(one => one.Who == line.Who && one.Ticker == line.Ticker && one.Kind == kind);
            var stored = bars.GetValueOrDefault(line.Ticker) ?? [];
            var at = stored.Select(one => one.Session).ToList().IndexOf(night);

            if (read is null || at < 0)
            {
                told.Add((new Breach(line.Index, line.Who, line.Ticker, night, Differs, "no check read or stored session of it on the night"), string.Empty));

                continue;
            }

            var through = stored.Take(at + 1).ToArray();
            var multipliers = AsTraded.Multipliers([.. through.Select(one => (one.Close, one.RawClose))]);
            var (open, high, low, close) = (through[at].Open * multipliers[at], through[at].High * multipliers[at], through[at].Low * multipliers[at], through[at].Close * multipliers[at]);
            var price = read.Price;
            var book = SetupNames.IsBook(line.Who);
            string? reason = null;

            if (kind == Quotes.ReachChecks.Buy)
            {
                reason = low > price ? Invariant($"the provider's bar reads its low at {Money(low)} and the check read {Money(read.Low ?? low)}") : null;
            }
            else if (kind == Quotes.ReachChecks.TakeProfit)
            {
                var earlier = read.HeldSince is { } since ? Array.FindIndex(through, one => one.Session >= since) : -1;
                var used = earlier >= 0 ? Enumerable.Range(earlier, at - earlier).FirstOrDefault(bar => through[bar].Close * multipliers[bar] >= price, -1) : -1;

                reason = used >= 0 ? Invariant($"its take-profit at {Money(price)} was already reached on the close of {through[used].Session:yyyy-MM-dd}, which sold its part {HowItSells.Short(book)}")
                    : close >= price ? book ? null : Invariant($"it closed at {Money(close)}, at or over its take-profit at {Money(price)}, and sells at the next open")
                    : high >= price ? Invariant($"its high reached {Money(high)} and it closed at {Money(close)}, under its take-profit at {Money(price)}, and the rule sells on the close")
                    : Invariant($"the provider's bar reads its high at {Money(high)} and the check read {Money(read.High ?? high)}");
            }
            else
            {
                reason = close < price ? Invariant($"it closed at {Money(close)}, under its stop at {Money(price)}, and {HowItSells.Then(book)}")
                    : low < price ? Invariant($"its low reached {Money(low)} and it closed at {Money(close)}, over its stop at {Money(price)}, and the rule sells on the close")
                    : Invariant($"the provider's bar reads its low at {Money(low)} and the check read {Money(read.Low ?? low)}");
            }

            told.Add(reason is null
                ? (new Breach(line.Index, line.Who, line.Ticker, night, Differs, kind == Quotes.ReachChecks.TakeProfit
                    ? Invariant($"its take-profit at {Money(price)}, the session closing at {Money(close)} as it traded, and its account did not sell at that close")
                    : Invariant($"its buy at {Money(price)}, the session opening at {Money(open)} and trading down to {Money(low)} as it traded, and the walk did not buy")), string.Empty)
                : (null, reason));
        }

        return told;
    }

    static string Money(double price) => Statistic.ToPrice(price).ToString("$#,##0.00", CultureInfo.InvariantCulture);

    static string Invariant(FormattableString text) => FormattableString.Invariant(text);
}
