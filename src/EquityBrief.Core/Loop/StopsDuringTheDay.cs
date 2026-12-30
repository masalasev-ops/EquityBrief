using System.Globalization;

namespace EquityBrief.Core.Loop;

// How far a trailing price stands under the highest high of the sessions before the day: the distance from the buy to its stop, a
// share of that high, a count of typical daily moves, or the moves widened for a high-beta stock on a rough day.
public enum TrailWidth
{
    OneRisk,
    PerCent,
    Moves,
    Widened,
}

// A trailing price: how far behind it stands, and whether it starts at the buy or once a close has stood one risk-width above it.
public sealed record TrailSetting(TrailWidth Width, double Size, bool AfterOneRisk);

// When a stop or a trailing price sells: as its account does today, during the day at its level, or, for a book, whose stop sells
// at the close under it, at the next open after that close.
public enum StopSelling
{
    Today,
    DuringTheDay,
    NextOpen,
}

// One way out tested beside today's: the trailing price it adds, none where the rule keeps the one it has; when its stop and its
// trailing price sell; and whether it sells at the take-profit during the day too.
// see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
public sealed record StopSetting(TrailSetting? Trail, StopSelling Selling, bool TakeProfitDuringTheDay)
{
    // Today's own exits, against which every other setting stands.
    public static StopSetting AsToday { get; } = new(null, StopSelling.Today, false);

    // The stop sold at during the day with nothing else changed.
    public static StopSetting StopAlone { get; } = new(null, StopSelling.DuringTheDay, false);

    public bool IsToday => this == AsToday;
}

// The widths, the starts and the settings tested, in the order they are stored, and the words each is stored and drawn in.
public static class StopSettings
{
    // The widened trail, approved by the operator as proposed: 1.5 typical daily moves, and on a rough day for a high-beta stock
    // 1.5 times its beta, at most 3; a high-beta stock is one whose beta on its night is 1.3 or more, and a rough day a session
    // after one on which the VIX closed at 25 or more.
    public const double WidenedMoves = 1.5;

    public const double WidenedMost = 3;

    public const double HighBeta = 1.3;

    public const double RoughVix = 25;

    public static IReadOnlyList<double> PerCents { get; } = [3, 5, 8, 10];

    public static IReadOnlyList<double> Moves { get; } = [1, 1.5, 2];

    public static IReadOnlyList<TrailSetting> Trails { get; } =
    [
        .. new[] { false, true }.SelectMany(after => (TrailSetting[])
        [
            new(TrailWidth.OneRisk, 1, after),
            .. PerCents.Select(size => new TrailSetting(TrailWidth.PerCent, size, after)),
            .. Moves.Select(size => new TrailSetting(TrailWidth.Moves, size, after)),
            new(TrailWidth.Widened, WidenedMoves, after),
        ]),
    ];

    // Every setting a rule or a book is walked at, today's own first: each trailing price and none, each time a stop sells, with
    // and without the take-profit during the day. A book's stop is walked selling at the next open as well.
    public static IReadOnlyList<StopSetting> Of(bool book) =>
    [
        .. new[] { false, true }.SelectMany(takes => (book ? (StopSelling[])[StopSelling.Today, StopSelling.NextOpen, StopSelling.DuringTheDay] : [StopSelling.Today, StopSelling.DuringTheDay])
            .SelectMany(selling => new TrailSetting?[] { null }.Concat(Trails).Select(trail => new StopSetting(trail, selling, takes)))),
    ];

    // The words a setting's parts are stored in.
    public static string Trail(StopSetting setting) => setting.Trail is not { } trail ? "today's" : trail.Width switch
    {
        TrailWidth.OneRisk => "one risk",
        TrailWidth.PerCent => string.Create(CultureInfo.InvariantCulture, $"{trail.Size:0.##}%"),
        TrailWidth.Moves => string.Create(CultureInfo.InvariantCulture, $"{trail.Size:0.##} moves"),
        _ => "widened",
    };

    public static string Starts(StopSetting setting) => setting.Trail is { AfterOneRisk: true } ? "one risk up" : "the buy";

    public static string Sells(StopSetting setting) => setting.Selling switch
    {
        StopSelling.DuringTheDay => "day",
        StopSelling.NextOpen => "next open",
        _ => "today",
    };

    public static string Takes(StopSetting setting) => setting.TakeProfitDuringTheDay ? "day" : "close";

    // A setting read back from the words it was stored in.
    public static StopSetting Read(string trail, string starts, string sells, string takes) =>
        Of(book: true).First(one => Trail(one) == trail && Starts(one) == starts && Sells(one) == sells && Takes(one) == takes);

    // A setting in a reader's words: what its trailing price follows, when it sells, and whether it takes profit during the day.
    public static string Said(StopSetting setting, bool book)
    {
        var width = setting.Trail?.Width switch
        {
            null => null,
            TrailWidth.OneRisk => "as far behind as its stop was from the buy",
            TrailWidth.PerCent => string.Create(CultureInfo.InvariantCulture, $"{setting.Trail!.Size:0.##}% behind"),
            TrailWidth.Moves => string.Create(CultureInfo.InvariantCulture, $"{setting.Trail!.Size:0.##} typical daily {(setting.Trail.Size == 1 ? "move" : "moves")} behind"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{WidenedMoves:0.##} typical daily moves behind, further for a fast-moving stock on a rough day"),
        };
        var trail = width is null
            ? null
            : $"a stop that follows the highest price {width}, {(setting.Trail!.AfterOneRisk ? "once the stock has closed as far above the buy as its stop was below" : "from the buy")}";
        var when = setting.Selling switch
        {
            StopSelling.DuringTheDay => "during the day",
            StopSelling.NextOpen => "at the next open after a close under it",
            _ => book ? "at the close under it" : "at the next open after a close under it",
        };

        return (trail is null ? $"sells at its stop {when}" : $"adds {trail}, and sells {when}")
            + (setting.TakeProfitDuringTheDay ? "; it takes its profit during the day too" : string.Empty);
    }
}

// What a trailing price reads beside the bars, each by session: the typical daily move known at the session's close; whether the
// session follows one on which the VIX closed at the rough reading or above it, none where the store holds no close for that one;
// and the stock's beta on the night that listed it, none where none was read.
public sealed record TrailReadings(Func<int, double> Typical, Func<int, bool?> Rough, double? Beta)
{
    public static TrailReadings None { get; } = new(_ => double.NaN, _ => false, null);
}

// A trailing price as a trade's sessions raise it: from the highest high of the sessions before the day, never from the day's own,
// and never down. A trade bought during a session counts that session at its close, since its high may have come before the buy.
public sealed class Trailing(TrailSetting setting, double buy, double risk, TrailReadings readings)
{
    readonly double oneRiskUp = buy + risk;
    readonly double behindByRisk = risk;
    double highest = buy;
    double level = double.NegativeInfinity;
    bool started = !setting.AfterOneRisk;

    // Whether any session was read as calm because the store holds no VIX close for the one before it, on a stock it could widen.
    public bool ReadAsCalm { get; private set; }

    // The price it stands at for a session, none while it has not started.
    public double On(int session)
    {
        if (started && Behind(session) is var width && double.IsFinite(width))
        {
            level = Math.Max(level, highest - width);
        }

        return level;
    }

    public void After(double high, double close)
    {
        highest = Math.Max(highest, high);
        started |= close >= oneRiskUp;
    }

    double Behind(int session)
    {
        switch (setting.Width)
        {
            case TrailWidth.OneRisk:
                return behindByRisk;
            case TrailWidth.PerCent:
                return highest * setting.Size / 100;
            case TrailWidth.Moves:
                return setting.Size * readings.Typical(session - 1);
            default:
                var rough = readings.Rough(session);
                var fast = readings.Beta is { } beta && beta >= StopSettings.HighBeta;

                ReadAsCalm |= fast && rough is null;

                return (fast && rough == true ? Math.Min(StopSettings.WidenedMost, setting.Size * readings.Beta!.Value) : setting.Size) * readings.Typical(session - 1);
        }
    }
}

// How a trade walked at a setting ended: the price its shares sold at weighted by their share, the session that ended it, the
// session its last part sold on, how it ended, whether any part sold during a day, whether it ended on a day whose range held both
// what sells it at a loss and its take-profit, and whether a session of its was read as calm for want of a VIX close.
public sealed record StopOutcome(double Sold, int Ended, int SoldOn, string End, bool InTheDay, bool HeldBoth, bool ReadAsCalm);

// A trade walked at a setting. Where it sells during the day, a day opening at or under its stop or its trailing price sells at the
// open, and one whose low reaches it sells at it; a day whose range holds both that and the take-profit counts as the stop; a buy
// made at the open is read that session, and one made during it is read that session only on its close. Everything else is the
// plan's own: what a close decides sells at the next open, or at that close where a book holds the trade. Today's trailing price
// rises from closes as it does today; one the setting adds takes its place and rises from the highs of the sessions before the day,
// its first distance and its start read off the buy, or off the price given where a book placed its stop off another.
// see: A stop sold at during the day fills at its level or at an open under it, and a trailing price rises only from the sessions before the day
public static class StopsDuringTheDay
{
    const double Nothing = 1e-9;

    public static StopOutcome? Walk(
        ReadOnlySpan<double> opens,
        ReadOnlySpan<double> highs,
        ReadOnlySpan<double> lows,
        ReadOnlySpan<double> closes,
        int fillBar,
        double fill,
        bool atTheOpen,
        double stop,
        PlanSale sale,
        int cap,
        StopSetting setting,
        TrailReadings? readings = null,
        ReadOnlySpan<double> rsi = default,
        (int Bar, double Price)? ownEnd = null,
        BookEnds? book = null,
        double? from = null)
    {
        // A book buys at the open whatever it opens at, its stop standing off the close it chose the stock at, so a holding bought at
        // or under its stop is walked as any other; a rule's order is never filled there.
        if ((book is null && !(fill > stop)) || cap <= 0 || fillBar < 0 || fillBar >= closes.Length)
        {
            return null;
        }

        var levels = sale.Staged.Where(level => level > fill).Order().ToArray();
        var share = levels.Length > 0 ? 1.0 / (levels.Length + 1) : 1.0;
        var parts = sale.Parts.Order().ToArray();
        var trailing = setting.Trail is { } asked ? new Trailing(asked, from ?? fill, (from ?? fill) - stop, readings ?? TrailReadings.None) : null;
        var (day, takes) = (setting.Selling == StopSelling.DuringTheDay, setting.TakeProfitDuringTheDay);
        var atThatClose = book is { AtTheNextOpen: false };
        var (held, sold, next, part, highest) = (1.0, 0.0, 0, 0, fill);
        var (halfAt, standing, kept, inTheDay) = (sale.HalfAt, stop, false, false);

        for (var session = fillBar; session < closes.Length && session < fillBar + cap; session++)
        {
            var (open, high, low, close) = (opens[session], highs[session], lows[session], closes[session]);
            var duringTheBuy = session == fillBar && !atTheOpen;
            var trail = trailing?.On(session) ?? (sale.Trail is { } distance ? highest - distance : double.NegativeInfinity);
            var floor = Math.Max(standing, trail);
            var raised = standing;
            var both = false;

            // Sold at a loss or at the trailing price at the open, before anything else the day holds, the open it was bought at among
            // them: a price the stock opened under is no price it traded at.
            if (day && !duringTheBuy && open <= floor)
            {
                return Out(sold + (held * open), session, session, Named(floor, standing), true, false);
            }

            highest = Math.Max(highest, close);
            trailing?.After(duringTheBuy ? close : high, close);

            // What sells at a loss during the day, the trailing price as well where the setting reads it during the day or added it.
            var under = day || trailing is not null ? floor : standing;
            var reached = day && duringTheBuy ? close <= under : low <= under;

            // What a sell order waiting at a price sells at this session, none where the session does not reach it.
            double? At(double level)
            {
                if (!duringTheBuy && open >= level)
                {
                    return open;
                }

                if (!(duringTheBuy ? close >= level : high >= level))
                {
                    return null;
                }

                both |= reached;

                return reached ? null : level;
            }

            // What a close at or past a price sells at: the next open, or that close where a book selling there holds the trade.
            double? later = atThatClose ? close : session + 1 < opens.Length && opens[session + 1] > 0 ? opens[session + 1] : null;
            var wanting = false;

            double? Sells(double level)
            {
                if (takes)
                {
                    return At(level);
                }

                // A book reads its stop before its take-profit, the trailing price the setting adds among them.
                if (close < level || (day && reached) || close < (book is null ? standing : under))
                {
                    return null;
                }

                wanting |= later is null;

                return later;
            }

            var halving = false;

            if (halfAt is { } half && session >= sale.TakeProfitFromBar && Sells(half) is { } halved)
            {
                (sold, held, halfAt, raised, halving) = (sold + (held / 2 * halved), held / 2, null, book?.StopAfterHalf ?? Math.Max(raised, fill), true);
                inTheDay |= takes;
            }

            while (next < levels.Length && Sells(levels[next]) is { } staged)
            {
                if (sale.KeepLast && halving && next == levels.Length - 1)
                {
                    (next, kept) = (levels.Length, true);

                    break;
                }

                var taken = Math.Min(share, held);

                (sold, held, next) = (sold + (taken * staged), held - taken, next + 1);
                inTheDay |= takes;
            }

            while (part < parts.Length && Sells(parts[part]) is { } parted)
            {
                var taken = part == parts.Length - 1 ? held : Math.Min(1.0 / parts.Length, held);

                (sold, held, part, raised) = (sold + (taken * parted), held - taken, part + 1, Math.Max(raised, fill));
                inTheDay |= takes;
            }

            if (held > Nothing && sale.Target is { } target && (!sale.TargetIsTakeProfit || session >= sale.TakeProfitFromBar) && Sells(target) is { } whole)
            {
                (sold, held) = (sold + (held * whole), 0);
                inTheDay |= takes;
            }

            if (wanting)
            {
                return null;
            }

            if (held <= Nothing)
            {
                return Out(sold, session, takes || atThatClose ? session : session + 1, PlanPoints.Reached, inTheDay, false);
            }

            if (day && reached)
            {
                return Out(sold + (held * under), session, session, Named(under, standing), true, both);
            }

            // A book sells what its close ends at that close, or at the next open where it sells there or the setting says so; and the
            // close that sells half ends nothing else.
            // see: A book holding's stop and take-profit sell at the close past them, and its order line says so
            if (book is not null && (both || (!halving && close < under)))
            {
                if (atThatClose && setting.Selling != StopSelling.NextOpen)
                {
                    return Out(sold + (held * close), session, session, Named(under, standing), inTheDay, both);
                }

                return session + 1 < opens.Length && opens[session + 1] > 0
                    ? Out(sold + (held * opens[session + 1]), session, session + 1, Named(under, standing), inTheDay, both)
                    : null;
            }

            // What its own account ended it for beside these, a book's reshuffle or a stock leaving its index.
            if (ownEnd is { } own && session >= own.Bar && !both)
            {
                return Out(sold + (held * own.Price), session, atThatClose ? session : Math.Min(session + 1, closes.Length - 1), DuringTheDay.OwnEnd, inTheDay, false);
            }

            if (book is not null)
            {
                standing = raised;

                continue;
            }

            var end = both || close < standing ? PlanPoints.Stopped
                : sale.RsiAbove is { } reading && session < rsi.Length && rsi[session] > reading ? PlanPoints.Reached
                : (trailing is not null || sale.Trail is not null) && session > fillBar && close < floor ? PlanPoints.Trailed
                : session == fillBar + cap - 1 ? levels.Length > 0 && next == levels.Length && !kept ? PlanPoints.Reached : PlanPoints.Timed
                : null;

            standing = raised;

            if (end is null)
            {
                continue;
            }

            return session + 1 < opens.Length && opens[session + 1] > 0 ? Out(sold + (held * opens[session + 1]), session, session + 1, end, inTheDay, both) : null;
        }

        return null;

        StopOutcome Out(double price, int ended, int soldOn, string end, bool during, bool heldBoth) =>
            new(price, ended, soldOn, end, during, heldBoth, trailing?.ReadAsCalm == true);

        static string Named(double at, double standing) => at > standing ? PlanPoints.Trailed : PlanPoints.Stopped;
    }
}
