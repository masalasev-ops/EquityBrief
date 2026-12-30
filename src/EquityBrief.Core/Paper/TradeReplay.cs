using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// One session of a stock at the prices it traded at, on the shares of the day its trade was bought.
public sealed record ReplaySession(DateOnly Day, decimal Open, decimal High, decimal Low, decimal Close);

// The stop a night left a trade standing at, which the next session's close is held to.
public sealed record ReplayStop(DateOnly Night, decimal Stop);

// A part of a trade sold before the rest of it: its share in words and as a share of the trade, the day and the price.
public sealed record ReplayPart(string Share, decimal Of, DateOnly On, decimal Price);

// One day of a replay: the session, where it stands against the trade, its number from the buy where the trade was held, the
// stop and the take-profit it stood at, what happened on it, and what the trade had come to at its close, or at its sale on the
// day it sold, in money where the account's shares are stored and as a share of the price paid.
public sealed record ReplayDay(ReplaySession Prices, string Part, int? Number, decimal? Stop, decimal? TakeProfit, IReadOnlyList<string> Events, decimal? Money, double? Share)
{
    public const string Before = "before";

    public const string Held = "held";

    public const string After = "after";
}

// A finished trade day by day: the trade as the newest night stored it, its days, the day whose close decided the sale with that
// close, none where the sale was decided by no close past a level, and the one sentence saying why it sold.
public sealed record TradeReplay(OrderStatus State, IReadOnlyList<ReplayDay> Days, DateOnly? Decided, decimal? DecidedAt, string Why)
{
    // The parts sold before the rest, and the price the rest sold at; the trade's own sale where it sold whole.
    public IReadOnlyList<ReplayPart> Parts { get; init; } = [];

    public decimal RestAt { get; init; } = State.SoldAt ?? 0m;
}

// A finished trade told day by day from what the store holds: its stock's sessions before it, through it and after it, the stop
// as each night left it, and the sale held to the day whose close decided it. One function, which the replay's page draws and the
// local model's account is written from.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
public static partial class TradeReplays
{
    // The sessions drawn before the buy, and after the sale. The night that picked it is drawn however far before.
    public const int SessionsBefore = 5;

    public const int SessionsAfter = 3;

    // How near a sale stands to a session's open or close to be one, as a share of it.
    const double Near = 0.0005;

    public const string Picked = "Picked on the night";

    public const string Waited = "Its order waited to buy";

    public const string HighestClose = "Its highest close";

    public const string ClosedUnderItsStop = "Closed under its stop";

    public const string ClosedOverItsTakeProfit = "Closed at or over its take-profit";

    public const string HeldThrough = "Held";

    // The parts a sale's reason names before the rest, each with its share, its price and its day; none for a trade sold whole. A
    // trade's record keeps one average price for its whole sale, so the prices its parts sold at are read from the reason.
    static readonly (string Words, decimal Share)[] Shares = [("half", 0.5m), ("two thirds", 2m / 3), ("three quarters", 0.75m), ("a third", 1m / 3), ("a quarter", 0.25m), ("a sixth", 1m / 6), ("an eighth", 0.125m)];

    [System.Text.RegularExpressions.GeneratedRegex(@" for (?<share>[a-z ]+), at \$(?<price>[\d,]+\.\d\d) on (?<day>\w{3} \d{1,2} \w{3})", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex PartSold();

    [System.Text.RegularExpressions.GeneratedRegex(@", at \$(?<price>[\d,]+\.\d\d)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex RestSold();

    [System.Text.RegularExpressions.GeneratedRegex(@", and (?<why>its [a-z ]+?) for the rest", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex RestWhy();

    static (IReadOnlyList<ReplayPart> Parts, decimal Last) PartsOf(OrderStatus state, IReadOnlyList<ReplaySession> sessions, decimal at)
    {
        var parts = new List<ReplayPart>();

        foreach (System.Text.RegularExpressions.Match match in PartSold().Matches(state.Reason ?? string.Empty))
        {
            if (Shares.FirstOrDefault(one => one.Words == match.Groups["share"].Value) is { Share: > 0m } share
                && sessions.FirstOrDefault(one => one.Day >= state.BoughtOn && OrderChanges.Day(one.Day) == match.Groups["day"].Value) is { } on)
            {
                parts.Add(new ReplayPart(share.Words, share.Share, on.Day, Figure(match)));
            }
        }

        return (parts, parts.Count > 0 && RestSold().Match(state.Reason!) is { Success: true } rest ? Figure(rest) : at);
    }

    static decimal Figure(System.Text.RegularExpressions.Match match) => decimal.Parse(match.Groups["price"].Value, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    // A trade replayed; none for a trade not sold or whose sessions the store no longer holds through its sale. Where the trade's
    // stop followed the highest close at a distance, that distance is given, and a night whose raised stop was not stored draws
    // the stop its walk raised it to: the highest close so far, or the price paid, less the distance, and never lowered. A dividend
    // paid while it was held is named on its day and counted from it.
    // see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
    // see: Paper trades count their dividends as the funds do
    public static TradeReplay? Of(OrderStatus state, IReadOnlyList<ReplaySession> stored, IReadOnlyList<ReplayStop> stops, decimal? follows = null, IReadOnlyList<TradeDividend>? dividends = null)
    {
        if (state is not { Kind: OrderStatus.Sold, BoughtOn: { } bought, On: { } sold, Paid: { } paid, SoldAt: { } average } || paid <= 0m)
        {
            return null;
        }

        ReplaySession[] sessions = [.. stored.OrderBy(one => one.Day)];
        var buy = Array.FindIndex(sessions, one => one.Day == bought);
        var sale = Array.FindIndex(sessions, one => one.Day == sold);

        if (buy < 0 || sale < buy)
        {
            return null;
        }

        var picked = Array.FindIndex(sessions, one => one.Day == state.Listed);
        var first = Math.Max(0, Math.Min(buy - SessionsBefore, picked < 0 ? buy : picked));
        var last = Math.Min(sessions.Length - 1, sale + SessionsAfter);
        var raised = stops.Where(one => one.Night >= state.Listed && one.Night <= sold).OrderBy(one => one.Night).ToArray();

        var (parts, at) = PartsOf(state, sessions, average);

        // The stop a day's close was held to; a part's sale at its take-profit raised it to the price paid from that day.
        decimal? StopOn(DateOnly day) =>
            NightsStop(day) is { } standing && parts.Any(part => part.On <= day) && OrderChanges.SaysTheStopWasRaised(state.Reason!) ? Math.Max(standing, paid) : NightsStop(day);

        decimal? NightsStop(DateOnly day)
        {
            var standing = raised.LastOrDefault(one => one.Night < day);

            if (follows is { } distance && (state.Stop ?? raised.FirstOrDefault()?.Stop) is { } placed)
            {
                ReplaySession[] before = [.. sessions[buy..sale].Where(one => one.Day < day)];

                return before.Length > 0 && standing?.Night == before[^1].Day
                    ? standing.Stop
                    : Math.Max(Math.Max(placed, standing?.Stop ?? placed), before.Select(one => one.Close).Append(paid).Max() - distance);
            }

            return standing?.Stop ?? raised.FirstOrDefault()?.Stop ?? state.Stop;
        }

        // A sale at the open was decided by the close before it, and one at the close by that close. A book that sold a stock its
        // rule dropped sold it for that, wherever the day's close stood, so no close past a price decided it.
        var atOpen = SoldAtTheOpen(bought, sold, state.AtThatClose, at, sessions[sale].Open);
        var decided = atOpen ? sale - 1 : Is(at, sessions[sale].Close) ? sale : -1;
        decimal? level = decided < buy || (state.Books && OrderChanges.SoldForAReasonOfItsOwn(state.Reason)) ? null
            : StopOn(sessions[decided].Day) is { } under && sessions[decided].Close < under ? under
            : parts.Count == 0 && state.TakeProfit is { } over && sessions[decided].Close >= over ? over
            : null;
        var peak = buy;

        for (var one = buy; one < sale || (one == sale && !atOpen); one++)
        {
            peak = sessions[one].Close > sessions[peak].Close ? one : peak;
        }

        var days = new List<ReplayDay>();

        for (var one = first; one <= last; one++)
        {
            var session = sessions[one];
            var held = one >= buy && one <= sale;
            var close = one == sale ? at : session.Close;
            var events = new List<string>();

            if (one == picked)
            {
                events.Add(Picked);
            }
            else if (picked >= 0 && one > picked && one < buy)
            {
                events.Add(Waited);
            }

            if (one == buy)
            {
                events.Add((Is(paid, session.Open) ? "Bought at the open, " : "Bought at its price, ") + Dollars(paid));
            }

            if (held && StopOn(session.Day) is { } standing && one > buy && StopOn(sessions[one - 1].Day) is { } stood && standing > stood)
            {
                events.Add("Its stop had risen to " + Dollars(standing));
            }

            if (held)
            {
                events.AddRange((dividends ?? []).Where(paid => paid.On == session.Day).Select(paid => $"Paid a dividend of {Dollars(paid.AShare)} a share"));
            }

            if (one == peak && (one != sale || !atOpen))
            {
                events.Add(HighestClose);
            }

            if (one == decided && level is { } past)
            {
                events.Add(session.Close < past ? ClosedUnderItsStop : ClosedOverItsTakeProfit);
            }

            else if (held && one < sale && parts.Any(part => part.On == sessions[one + 1].Day) && state.TakeProfit is { } taken && session.Close >= taken)
            {
                events.Add(ClosedOverItsTakeProfit);
            }

            events.AddRange(parts.Where(part => part.On == session.Day).Select(part => $"Sold {part.Share} at {Dollars(part.Price)}"));

            if (one == sale)
            {
                events.Add((parts.Count > 0 ? "Sold the rest at " + (atOpen ? "the open, " : decided == sale ? "the close, " : string.Empty) : atOpen ? "Sold at the open, " : decided == sale ? "Sold at the close, " : "Sold at ") + Dollars(at));
            }

            if (held && events.Count == 0)
            {
                events.Add(HeldThrough);
            }

            // The trade then: each part sold by the day at its own price, what was left at the close, and the dividends paid by it, each
            // on the shares held as its day opened.
            var whole = state.Shares is > 0 ? state.Shares : null;
            var made = MadeBy(parts.Where(part => part.On <= session.Day), whole, paid, close)
                + (dividends ?? []).Where(came => came.On <= session.Day).Sum(came => LeftOf(parts.Where(part => part.On < came.On), whole) * came.AShare);

            days.Add(new ReplayDay(
                session,
                held ? ReplayDay.Held : one < buy ? ReplayDay.Before : ReplayDay.After,
                held ? PaperAccount.HeldDays(bought, session.Day) : null,
                held ? StopOn(session.Day) : null,
                held && !parts.Any(part => part.On < session.Day) ? state.TakeProfit : null,
                events,
                held && whole is not null ? made : null,
                held ? Statistic.FromRatio(made / ((whole ?? 1m) * paid)) : null));
        }

        return new TradeReplay(state, days, level is null ? null : sessions[decided].Day, level is null ? null : sessions[decided].Close, WhyOf(state, sessions, decided, atOpen, level, at, parts)) { Parts = parts, RestAt = at };
    }

    // What a trade had made at a close: each part it had sold at its own price, in the whole shares its account sold, and the
    // shares left at the close; for one share where the trade names none.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    static decimal MadeBy(IEnumerable<ReplayPart> sold, long? shares, decimal paid, decimal close)
    {
        var (share, counted, made) = (0m, 0m, 0m);

        foreach (var part in sold)
        {
            share += part.Of;

            var through = shares is { } whole ? PartSales.SoldOf(whole, share) : share;

            made += (through - counted) * (part.Price - paid);
            counted = through;
        }

        return made + (((shares ?? 1m) - counted) * (close - paid));
    }

    // The shares left once the parts given have sold, of one share where the trade names none.
    static decimal LeftOf(IEnumerable<ReplayPart> sold, long? shares) =>
        sold.Sum(part => part.Of) is var share && shares is { } whole ? whole - PartSales.SoldOf(whole, share) : 1m - share;

    // Why it sold: the close that decided it, the level it was past and the price it sold at, and what selling past the level came
    // to against selling at it; for a sale no close past a level decided, the trade's own words.
    static string WhyOf(OrderStatus state, ReplaySession[] sessions, int decided, bool atOpen, decimal? level, decimal at, IReadOnlyList<ReplayPart> parts)
    {
        if (level is not { } past || decided < 0)
        {
            return parts.Count == 0
                ? "It sold " + TradeWords.Sold(state) + "."
                : string.Concat(parts.Select(part => $"It sold {part.Share} on {Day(part.On)} at {Dollars(part.Price)}, {PartSoldAt(state)}. "))
                    + $"The rest sold on {Day(state.On!.Value)} at {Dollars(at)}{(RestReason(state) is { } why ? ", on " + why : string.Empty)}.";
        }

        var close = sessions[decided].Close;
        var under = close < past;
        var name = under ? StopName(state, past) : "take-profit";
        var said = string.Concat(parts.Select(part => $"It sold {part.Share} on {Day(part.On)} at {Dollars(part.Price)}. "))
            + $"It closed at {Dollars(close)} on {Day(sessions[decided].Day)}, {(under ? Dollars(close) == Dollars(past) ? "less than a cent under its " : "under its " : "at or over its ")}{name} of {Dollars(past)}, and sold "
            + (parts.Count > 0 ? "the rest " : string.Empty) + (atOpen ? $"at the next open, {Dollars(at)}." : $"at that close, {Dollars(at)}.");

        // Worked from the sale and the level as the sentence draws them, to the cent.
        // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
        var bought = state.Shares ?? 0;
        var gap = decimal.Round((bought - PartSales.SoldOf(bought, parts.Sum(part => part.Of))) * (DrawnPrices.Cent(at) - DrawnPrices.Cent(past)), 2);

        if (gap == 0m)
        {
            return said;
        }

        var who = parts.Count > 0 ? "The rest" : "It";
        var (lost, wouldLose) = (at < state.Paid, past < state.Paid);

        // A trade that lost where its level would have gained, or gained where it would have lost, is told by the difference alone.
        return said + " " + (lost == wouldLose, lost, gap < 0m) switch
        {
            (true, true, true) => $"{who} lost {Dollars(-gap)} more than it would have at its {name}.",
            (true, true, false) => $"{who} lost {Dollars(gap)} less than it would have at its {name}.",
            (true, false, true) => $"{who} made {Dollars(-gap)} less than it would have at its {name}.",
            (true, false, false) => $"{who} made {Dollars(gap)} more than it would have at its {name}.",
            _ => $"{who} ended {Dollars(Math.Abs(gap))} {(gap < 0m ? "worse" : "better")} than it would have at its {name}.",
        };
    }

    // What the rest of a trade sold in parts sold on, "its time limit"; none where its reason names none.
    public static string? RestReason(OrderStatus state) => RestWhy().Match(state.Reason ?? string.Empty) is { Success: true } why ? why.Groups["why"].Value : null;

    // What a part sold at: its take-profit, or a plan's earlier sale price, which leaves the stop where it stood.
    public static string PartSoldAt(OrderStatus state) => OrderChanges.SaysTheStopWasRaised(state.Reason ?? string.Empty) ? "after closing at or over its take-profit" : "after closing at or over its plan's first sale price";

    // What a stop is called: a trailing one where it stood over the stop the trade was placed with.
    public static string StopName(OrderStatus state, decimal at) => state.Stop is { } first && at > first && !state.Books ? "trailing stop" : "stop";

    // Whether a trade sold at its session's open: never one whose account sells at the close that decides it, nor one sold the day it
    // was bought.
    public static bool SoldAtTheOpen(DateOnly bought, DateOnly sold, bool atThatClose, decimal at, decimal open) => sold > bought && !atThatClose && Is(at, open);

    static bool Is(decimal one, decimal other) => other > 0m && Math.Abs(Statistic.FromRatio(one / other) - 1) < Near;

    // A stock's stored sessions at the prices they traded at on the shares of the day named, oldest first; none where that day is
    // not among them.
    // see: A closed trade is drawn at the prices it traded at and its result is worked from them
    public static IReadOnlyList<ReplaySession> Sessions(IReadOnlyList<StoredSession> stored, DateOnly on)
    {
        StoredSession[] sessions = [.. stored.OrderBy(one => one.Session)];
        var day = Array.FindIndex(sessions, one => one.Session == on);

        if (day < 0)
        {
            return [];
        }

        var multipliers = AsTraded.Multipliers([.. sessions.Select(one => (one.Close, one.RawClose))], day);

        decimal Price(double price, int at) => Math.Round(Statistic.ToPrice(price * multipliers[at]), 2);

        return [.. sessions.Select((one, at) => new ReplaySession(one.Session, Price(one.Open, at), Price(one.High, at), Price(one.Low, at), Price(one.Close, at)))];
    }

    static string Dollars(decimal price) => "$" + price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}
