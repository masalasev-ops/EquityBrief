using System.Globalization;
using EquityBrief.Core.Bars;

namespace EquityBrief.Core.Quotes;

// One order or trade a check reads: its index, what it watches (an order's buy price, a trade's take-profit or its stop),
// who placed it, the stock, the night that picked it, the session a trade was bought on, the price, and for a ranged buy on
// the first session after its night the open under which it buys nothing.
public sealed record Watched(string Index, string Kind, string Who, string Ticker, DateOnly Listed, DateOnly? HeldSince, decimal Price, decimal? Floor = null)
{
    // A live rule's order at a price, which the 4:30 pm check also writes for the night's order changes to read.
    public bool Planned { get; init; }
}

// One stock's day so far as the live quote states it: its instant, and its open, low, high and last price where stated.
public sealed record DayQuote(string Ticker, DateTimeOffset At, decimal? Open, decimal? Low, decimal? High, decimal? Last);

// The session's three checks of every order waiting at a price and every open trade's stop and take-profit, on a run of
// their own outside the night: at 10 am, 3 pm and 4:30 pm in New York on each trading day, the 4:30 pm check the day's
// confirmation, two in the session and none more, since the rules trade over days and not within one. Each reads the day so
// far, so a price reached at any time since the open is caught: an order's buy price is reached where the day's low came
// down to it, and a ranged buy on its first session only where it did not open under its floor; a take-profit where the
// day's high came up to it; and a stop is read as below now where the last delayed price stands under it, which sells
// nothing, since a trade sells only on a close below its stop. The night's run stays the record of every fill and sale.
// see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap
public static class ReachChecks
{
    public const string Buy = "buy";

    public const string TakeProfit = "take-profit";

    public const string Stop = "stop";

    public const string Reached = "reached";

    public const string Below = "below";

    public const string NotYet = "not-yet";

    public const string NoQuote = "no-quote";

    // The three checks of a trading day in New York, in order, the last the day's confirmation after the close.
    public static IReadOnlyList<TimeOnly> Slots { get; } = [new(10, 0), new(15, 0), new(16, 30)];

    public static TimeOnly Confirmation => Slots[^1];

    // The live quote's asks a New York day may spend at most, each symbol one, across the day's checks: three checks of 500
    // stocks.
    // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
    public const int DayCap = 1500;

    // The cap the checks ran under before, and the first day they ran under the one above, so a page names an earlier check's
    // own cap and never today's.
    public const int EarlierDayCap = 500;

    public static readonly DateOnly DayCapFrom = new(2026, 12, 16);

    public static int DayCapOn(DateOnly day) => day < DayCapFrom ? EarlierDayCap : DayCap;

    // The slot's key as the store holds it, "10:00", and its words as a page says them, "10 am", "3 pm", "4:30 pm".
    public static string Key(TimeOnly slot) => slot.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Words(TimeOnly slot) =>
        (slot.Hour % 12 == 0 ? 12 : slot.Hour % 12).ToString(CultureInfo.InvariantCulture)
        + (slot.Minute == 0 ? string.Empty : ":" + slot.Minute.ToString("00", CultureInfo.InvariantCulture))
        + (slot.Hour < 12 ? " am" : " pm");

    public static TimeOnly SlotOf(string key) => Slots.First(slot => Key(slot) == key);

    static DateTimeOffset At(DateOnly day, TimeOnly time, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(time, DateTimeKind.Unspecified);

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    // The check a run started at an instant reads as, and the instant it reads at: at once, whatever second it starts, as the
    // newest slot of the New York day its start has passed, or the first where none has; none on a day the exchange does not
    // trade, when nothing is asked. No run waits for a later check.
    // see: A fill check reads at once when it starts as the newest check its start has passed, and no run waits for a later one
    public static (DateOnly Day, TimeOnly Slot, DateTimeOffset ReadsAt)? CheckFor(DateTimeOffset started, TimeZoneInfo zone)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(started, zone).DateTime);

        return ExchangeClosures.IsSession(day) ? (day, Passed(started, zone), started) : null;
    }

    // The newest check of an instant's New York day already passed, the first where none has, which a run by hand reads as.
    public static TimeOnly Passed(DateTimeOffset instant, TimeZoneInfo zone)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);

        return Slots.LastOrDefault(slot => At(day, slot, zone) <= instant, Slots[0]);
    }

    // The next check after an instant: a later slot of its own day where the exchange trades that day, or the first slot of
    // the next trading day.
    public static (DateOnly Day, TimeOnly Slot) NextAfter(DateTimeOffset instant, TimeZoneInfo zone)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);

        if (ExchangeClosures.IsSession(day) && Slots.FirstOrDefault(slot => At(day, slot, zone) > instant) is var later && later != default)
        {
            return (day, later);
        }

        var next = day.AddDays(1);

        while (!ExchangeClosures.IsSession(next))
        {
            next = next.AddDays(1);
        }

        return (next, Slots[0]);
    }

    // A ranged buy on its first session that opened under its floor: no trade, drawn in a group of its own and never as
    // reached; stored as not reached, since its state is read from the open and the floor each check stores.
    // see: Reached today says which check saw a price reached and what an order placed before the open paid beside the price at the check
    public const string Outside = "outside";

    public static bool OpenedUnder(decimal? floor, decimal? open) => floor is { } under && open is { } opened && opened < under;

    // What an order placed before the open as the order changes said paid once its price was reached, which the paper
    // accounts record: a buy the open where it opened at or under its price, a ranged buy's on its first session where it
    // opened inside its range, and the price otherwise, a ranged buy's ceiling where it opened above it; nothing for a ranged
    // buy that opened under its floor; a take-profit the open where it opened at or over its price, a stop the open where it
    // opened at or under it, and the price otherwise.
    public static decimal? FilledAt(string kind, decimal price, decimal? floor, decimal? open) => kind switch
    {
        Buy when OpenedUnder(floor, open) => null,
        Buy => open is { } opened && opened <= price ? opened : price,
        TakeProfit => open is { } opened && opened >= price ? opened : price,
        Stop => open is { } opened && opened <= price ? opened : price,
        _ => throw new ArgumentException($"A check reads a buy, a take-profit or a stop, and '{kind}' is none.", nameof(kind)),
    };

    // The check that first saw a price reached, in the page's words: a check sees the day's low and high so far and never
    // the time they happened.
    public static string SeenBy(TimeOnly slot) => "the " + Words(slot) + " check";

    // What a check reads of one order or trade off its stock's quote.
    public static string StateOf(Watched watched, DayQuote? quote) => watched.Kind switch
    {
        Buy when quote?.Low is not { } low => NoQuote,
        Buy when OpenedUnder(watched.Floor, quote!.Open) => NotYet,
        Buy => quote!.Low <= watched.Price ? Reached : NotYet,
        TakeProfit when quote?.High is not { } => NoQuote,
        TakeProfit => quote!.High >= watched.Price ? Reached : NotYet,
        Stop when quote?.Last is not { } => NoQuote,
        Stop => quote!.Last < watched.Price ? Below : NotYet,
        _ => throw new ArgumentException($"A check reads a buy, a take-profit or a stop, and '{watched.Kind}' is none.", nameof(watched)),
    };

    // The stocks a check asks for, within what the day's cap leaves: each stock once, those with an order waiting first,
    // then those with a take-profit and then those with a stop alone, each in the order watched; none past the cap.
    public static IReadOnlyList<string> Asked(IReadOnlyList<Watched> watched, int askedToday)
    {
        var left = Math.Max(0, DayCap - askedToday);
        var order = new[] { Buy, TakeProfit, Stop };

        return [.. watched
            .OrderBy(one => Array.IndexOf(order, one.Kind))
            .Select(one => one.Ticker)
            .Distinct(StringComparer.Ordinal)
            .Take(left)];
    }

    // What a check that asked about fewer stocks than it watches says of it, none where it asked about every one.
    // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
    public static string? ShortWords(DateOnly day, int watched, int asked) =>
        asked >= watched ? null : FormattableString.Invariant($"It asked about {asked:#,0} of the {watched:#,0} stocks it watches, the day's {DayCapOn(day):#,0} quotes spent");

    // How many requests a list of stocks takes, a page of symbols a request.
    public static int Requests(int stocks, int page) => (stocks + page - 1) / page;

    // The phone message for one stock the first check to see it reach its price saw: its state, the stock, who picked it on
    // which index and night, the check that saw it, what an order placed before the open paid and the price at the check, and an
    // order's news line where one is read for it. An order that morning's news held back bought nothing and says so, and the stock's
    // other orders it held back are named after the one the message is of.
    // see: A phone message may carry an order's news line with its story's title and source, and still no share count or sum of money
    public static string Message(Watched watched, string indexName, TimeOnly slot, DayQuote? quote, OrderNews.OrderNewsSaid? news = null, IReadOnlyList<string>? alsoHeld = null)
    {
        var paid = FilledAt(watched.Kind, watched.Price, watched.Floor, quote?.Open) is { } filled ? FormattableString.Invariant($"${filled:#,##0.00}") : "nothing";
        var now = quote?.Last is { } last ? FormattableString.Invariant($"${last:#,##0.00}") : "not stated";
        var named = Paper.OrderChanges.AsDrawn(watched.Who);
        var who = named.Contains(" on the " + indexName, StringComparison.Ordinal) ? named : $"{named}, {indexName}";
        var (state, prices) = news is { Held: true }
            ? ("Reached its price, " + OrderNews.HeldWords.Opening, $"It buys nothing today; price at the check {now}. Delayed quote.")
            : (watched.Kind == TakeProfit ? "Reached its take-profit" : "Reached its buy price", $"Order filled at {paid}; price at the check {now}. Delayed quote; confirmed by tonight's run.");
        var since = watched.Kind == TakeProfit
            ? FormattableString.Invariant($"held since {watched.HeldSince ?? watched.Listed:d MMM}")
            : FormattableString.Invariant($"picked {watched.Listed:d MMM}");

        return $"{state}: {watched.Ticker} ({who}, {since}), seen by {SeenBy(slot)}. {prices}"
            + (news is null ? string.Empty : " " + news.Text + ".")
            + (alsoHeld is { Count: > 0 } ? " Also " + OrderNews.HeldWords.Opening + ", so not bought: " + string.Join(", ", alsoHeld) + "." : string.Empty);
    }
}
