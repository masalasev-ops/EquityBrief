namespace EquityBrief.Core.Loop;

// How a trade selling at its take-profit during the day ended: the price its shares sold at weighted by their share, the
// session that ended it, the session its last part sold on, how it ended, whether a price it takes profit at sold any part of
// it during a day or at an open past it, and whether it ended on a day whose range held both its stop and its take-profit.
public sealed record DayOutcome(double Sold, int Ended, int SoldOn, string End, bool InTheDay, bool HeldBoth);

// A book's holding walked the same way: its stop sells at the close past it, or at the next open where its book sells there, and once
// half has sold the stop stands at the price its book moves it up to.
// see: A book's paper variant selling during the day ends at the close its book sells at and never at the next open
// see: Fundamentals sells at the next open after the close that decides it
public sealed record BookEnds(double StopAfterHalf, bool AtTheNextOpen = false);

// A trade walked as a sell order at its take-profit would fill: a day opening at or past a price it takes profit at sells there
// at the open; a day whose high reaches that price sells at it; and a day whose range holds both its stop and that price counts
// as its stop, since the bar does not say which came first. Every other way out is the plan's own: the stop, the trail, the
// bounce's reading and the time limit are read from the close and sell at the next open, or at that close where a book holds the
// trade. A trade bought during a session, its order waiting at a price, takes profit that session only where it closes at or past
// the price, since its high may have come before the buy.
// see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
public static class DuringTheDay
{
    const double Nothing = 1e-9;

    // How a walk names a trade its own account ended for a reason no price gives.
    public const string OwnEnd = "its account's own";

    public static DayOutcome? Walk(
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
        ReadOnlySpan<double> rsi = default,
        (int Bar, double Price)? ownEnd = null,
        BookEnds? book = null)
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
        var (held, sold, next, part, highest) = (1.0, 0.0, 0, 0, fill);
        var (halfAt, standing, kept, inTheDay) = (sale.HalfAt, stop, false, false);

        for (var session = fillBar; session < closes.Length && session < fillBar + cap; session++)
        {
            var (open, high, low, close) = (opens[session], highs[session], lows[session], closes[session]);
            var floor = sale.Trail is { } distance ? Math.Max(standing, highest - distance) : standing;
            var duringTheBuy = session == fillBar && !atTheOpen;
            var raised = standing;
            var both = false;

            highest = Math.Max(highest, close);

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

                both |= low <= standing;

                return low <= standing ? null : level;
            }

            var halving = false;

            if (halfAt is { } half && session >= sale.TakeProfitFromBar && At(half) is { } halved)
            {
                (sold, held, halfAt, raised, halving, inTheDay) = (sold + (held / 2 * halved), held / 2, null, book?.StopAfterHalf ?? Math.Max(raised, fill), true, true);
            }

            while (next < levels.Length && At(levels[next]) is { } staged)
            {
                if (sale.KeepLast && halving && next == levels.Length - 1)
                {
                    (next, kept) = (levels.Length, true);

                    break;
                }

                var taken = Math.Min(share, held);

                (sold, held, next, inTheDay) = (sold + (taken * staged), held - taken, next + 1, true);
            }

            while (part < parts.Length && At(parts[part]) is { } parted)
            {
                var taken = part == parts.Length - 1 ? held : Math.Min(1.0 / parts.Length, held);

                (sold, held, part, raised, inTheDay) = (sold + (taken * parted), held - taken, part + 1, Math.Max(raised, fill), true);
            }

            if (held > Nothing && sale.Target is { } target && (!sale.TargetIsTakeProfit || session >= sale.TakeProfitFromBar) && At(target) is { } whole)
            {
                (sold, held, inTheDay) = (sold + (held * whole), 0, true);
            }

            if (held <= Nothing)
            {
                return new DayOutcome(sold, session, session, PlanPoints.Reached, inTheDay, false);
            }

            // A book sells what its close ends at that close, where every other account waits for the next open, as a book selling there
            // does; and the close that sells half ends nothing else, as the book's own step reads it.
            // see: A book holding's stop and take-profit sell at the close past them, and its order line says so
            if (book is not null && (both || (!halving && close < standing)))
            {
                if (book.AtTheNextOpen)
                {
                    return session + 1 < opens.Length && opens[session + 1] > 0
                        ? new DayOutcome(sold + (held * opens[session + 1]), session, session + 1, PlanPoints.Stopped, inTheDay, both)
                        : null;
                }

                return new DayOutcome(sold + (held * close), session, session, PlanPoints.Stopped, inTheDay, both);
            }

            // What its own account ended it for beside these, a book's reshuffle or a stock leaving its index: what is still held
            // sells where the account sold it.
            if (ownEnd is { } own && session >= own.Bar && !both)
            {
                return new DayOutcome(sold + (held * own.Price), session, book is null or { AtTheNextOpen: true } ? Math.Min(session + 1, closes.Length - 1) : session, OwnEnd, inTheDay, false);
            }

            if (book is not null)
            {
                standing = raised;

                continue;
            }

            var end = both || close < standing ? PlanPoints.Stopped
                : sale.RsiAbove is { } level && session < rsi.Length && rsi[session] > level ? PlanPoints.Reached
                : sale.Trail is not null && session > fillBar && close < floor ? PlanPoints.Trailed
                : session == fillBar + cap - 1 ? levels.Length > 0 && next == levels.Length && !kept ? PlanPoints.Reached : PlanPoints.Timed
                : null;

            standing = raised;

            if (end is null)
            {
                continue;
            }

            return session + 1 < opens.Length && opens[session + 1] > 0
                ? new DayOutcome(sold + (held * opens[session + 1]), session, session + 1, end, inTheDay, both)
                : null;
        }

        return null;
    }
}
