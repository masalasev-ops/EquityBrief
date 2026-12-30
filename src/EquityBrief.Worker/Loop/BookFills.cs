using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// Why a book sells one of its stocks at a session's close for a reason that is no price, given the stock, the session and the
// session it was bought on, whether or not the book's own record still holds it; none where it keeps it.
public delegate string? BookSale(int name, int session, int bought);

// Where a book's own record places a holding's stop and take-profit, given the stock and the session it was chosen on: the price
// they are placed from, which the stop moves up to once half has sold, and the two at the tape's prices; none where no price or
// typical daily move is read.
public delegate (double From, (double Stop, double? TakeProfit) Exits)? BookPlacing(int name, int session);

// One of a book's holdings as its account holds it from the order its night placed: the session it was bought on and what it
// paid, the session and the price half of it sold at where half did, the session and the close it sold at and why, none while it
// is held, and its round trip as a fraction of what it paid; or why nothing was bought, neither while its order still waits. Each
// price stands on its stock's own bars.
public sealed record BookFill(HeavyweightTrade Own)
{
    public string? NotBought { get; init; }

    public (int Session, double Price)? Bought { get; init; }

    public (int Session, double Price)? Half { get; init; }

    public (int Session, double Price)? Sold { get; init; }

    // The session whose close decided the sale: the one it sold on, or the one before the open it sold at.
    public int? Decided { get; init; }

    public string? Reason { get; init; }

    public double Cost { get; init; }

    // The night it was ordered on, its book's own or a later one a part of it is bought from; what its first take-profit would gain
    // over what its stop would lose at the price paid, none where it places either nowhere; and, bought at an open, how many typical
    // daily moves that open stood under the night's close it was ordered at, none where it opened at or over it.
    // see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
    public int Night { get; init; }

    public double? Reward { get; init; }

    public double? Under { get; init; }

    // What the stocks it is judged against made over its own days, for a part bought from a later night.
    public double? Cut { get; init; }

    // The same holding bought from a night whole weeks after its own.
    public Func<int, BookFill>? WeeksLater { get; init; }

    // Its result after its round trip as a fraction of what it paid, half counted at each price where half sold first.
    public double? Result =>
        Bought is { } bought && Sold is { } sold
            ? ((Half is { } half ? (half.Price + sold.Price) / 2 : sold.Price) / bought.Price) - 1 - Cost
            : null;
}

// A book's holdings as its live orders buy and sell them. The book's own record chooses the stocks and gives each its place, which
// stays taken whether or not its order fills; the order buys in the range its night set, over two sessions, and nothing where the
// price never comes into it; its stop and take-profit stand from the price paid, or from the night's close for the sector
// heavyweights; and it is sold at a night's close under its stop or at or over its take-profit, half of it at the take-profit
// where its exit sells half, at its last close as a member of its index, and on the night its book sells the stock for any other
// reason, its own record holding it still or not.
// see: A long test and its account from 2019 trade as the live orders do
// see: Quality at a fair price and Fundamentals buy only in the range their pages state
//
// Told so, what a close decides is sold at the stock's next open and not at that close.
// see: Fundamentals sells at the next open after the close that decides it
public sealed class BookFills(HeavyweightTape tape, string family, BookExit? exit, BookSale sells, Func<HeavyweightTrade, double> cost, bool atTheNextOpen = false, Func<HeavyweightTrade, int, int, double?>? cut = null)
{
    public const string NoPrices = "its stock holds no bar on the night it was chosen";

    // Why a later part of a holding buys nothing: its first part was sold, or its book let the stock go, by the night before it buys.
    public const string GoneBefore = "its stock was sold or left the strategy before this part";

    // Why a later part buys nothing yet: its night is after the newest the history holds.
    public const string NightToCome = "the night this part is ordered on is yet to come";

    public const int Week = 5;

    // The sector heavyweights stand on the close they were chosen at and read a holding's prices before its book's other reasons;
    // the other two books stand on the price paid and read their prices after.
    bool FromItsNight => family == HeavyweightRule.Name;

    // Every holding of the book's record in its order.
    public IReadOnlyList<BookFill> Over(IReadOnlyList<HeavyweightTrade> trades)
    {
        var fills = new BookFill[trades.Count];

        Parallel.For(0, trades.Count, at => fills[at] = Of(trades[at]));

        return fills;
    }

    public BookFill Of(HeavyweightTrade own)
    {
        var whole = On(own, own.Entry);

        return whole with { WeeksLater = weeks => Later(own, whole, own.Entry + (weeks * Week)) };
    }

    // A part of a holding ordered on a later night as an order of its own: in the range that night's close sets, its stop and its
    // take-profit placed as the book places them, and none where the stock was sold or left the book by then.
    // see: A monthly reshuffle bought in two or four parts a week apart is tested against buying it all on the day
    BookFill Later(HeavyweightTrade own, BookFill whole, int night) =>
        night >= tape.Calendar.Length ? new BookFill(own) { Night = night, NotBought = NightToCome }
        : own.End <= night || whole.Decided <= night || whole.Sold is { } sold && sold.Session <= night ? new BookFill(own) { Night = night, NotBought = GoneBefore }
        : On(own with { Entry = night }, night) is var part && part.Decided is { } decided ? part with { Cut = cut?.Invoke(own, night, decided) }
        : part;

    BookFill On(HeavyweightTrade own, int night)
    {
        if (tape.Series is not { } laid)
        {
            return new BookFill(own) { Night = night, NotBought = NoPrices };
        }

        var (name, series) = (own.Name, laid[own.Name].Value);
        var pick = Array.BinarySearch(series.SessionAt, own.Entry);

        if (pick < 0 || series.Bars[pick].Close <= 0m)
        {
            return new BookFill(own) { Night = night, NotBought = NoPrices };
        }

        var chosenAt = Statistic.FromPrice(series.Bars[pick].Close);
        var filled = Filled(series, pick, chosenAt);

        if (filled.Fill is not { } fill)
        {
            return new BookFill(own) { Night = night, NotBought = filled.NotBought };
        }

        var (at, paid) = (pick + fill.Bar, fill.Price);
        var bought = series.SessionAt[at];
        var from = FromItsNight ? chosenAt : paid;
        var places = exit is null ? null : Placed(series, pick, from, exit);
        var (stop, takesAt, halves) = (places?.Stop, places?.TakeProfit, exit is { Half: true } && places?.TakeProfit is not null);
        var held = new BookFill(own)
        {
            Night = night,
            Bought = (bought, paid),
            Reward = places is { TakeProfit: { } aim } set && paid > set.Stop ? (aim - paid) / (paid - set.Stop) : null,
            Under = Statistic.FromPrice(series.Bars[at].Open) == paid && series.Atr[pick] > 0 && paid < chosenAt ? (chosenAt - paid) / series.Atr[pick] : null,
        };

        // The stock's first bar after one that it opened on, none where its history holds none.
        int? NextOpen(int after)
        {
            for (var next = after + 1; next < series.Bars.Length; next++)
            {
                if (series.Bars[next].Open > 0m)
                {
                    return next;
                }
            }

            return null;
        }

        // At the close that decided it, or at the stock's next open where its book sells there: still held where that open is yet to
        // come, and sold at that close where the stock left its index and never opened again.
        BookFill Sold(int session, string why)
        {
            var bar = Array.BinarySearch(series.SessionAt, Math.Max(session, bought));

            if (atTheNextOpen && NextOpen(bar) is { } next)
            {
                return held with
                {
                    Decided = series.SessionAt[bar],
                    Sold = (series.SessionAt[next], Statistic.FromPrice(series.Bars[next].Open)),
                    Reason = why,
                    Cost = cost(own with { End = series.SessionAt[next] }),
                };
            }

            if (atTheNextOpen && tape.Member[name][tape.Calendar.Length - 1])
            {
                return held with { Cost = cost(own with { End = null }) };
            }

            return held with
            {
                Decided = series.SessionAt[bar],
                Sold = (series.SessionAt[bar], Statistic.FromPrice(series.Bars[bar].Close)),
                Reason = why,
                Cost = cost(own with { End = series.SessionAt[bar] }),
            };
        }

        var halved = false;

        for (var session = bought; session < tape.Calendar.Length; session++)
        {
            if (!tape.Member[name][session])
            {
                return Sold(tape.LastMemberClose[name][session], RuleWording.IndexFamilies.LeftTheIndex);
            }

            var bar = Array.BinarySearch(series.SessionAt, session);

            if (bar < 0 || double.IsNaN(tape.Close[name][session]))
            {
                continue;
            }

            var close = Statistic.FromPrice(series.Bars[bar].Close);
            var step = TakeProfit.BookStepOf(close, stop, takesAt, halves, halved);
            var other = sells(name, session, bought)
                ?? (own.End <= session && own.Reason is { } reason && reason is not (TakeProfit.UnderItsStop or TakeProfit.TookProfit) ? reason : null);

            if (other is not null && !(FromItsNight && step.Ended is not null))
            {
                return Sold(session, other);
            }

            if (step.Ended is { } ended)
            {
                return Sold(session, ended);
            }

            if (step.SellsHalf)
            {
                (halved, stop) = (true, from);
                held = !atTheNextOpen ? held with { Half = (session, takesAt!.Value) }
                    : NextOpen(bar) is { } next ? held with { Half = (series.SessionAt[next], Statistic.FromPrice(series.Bars[next].Open)) }
                    : held;
            }
        }

        return held with { Cost = cost(own with { End = null }) };
    }

    // Where the order of a night fills over the sessions after it: in the range its close and typical daily move set, and at the
    // next open where the night reads no typical move.
    static RangeFill Filled(SweepSeries series, int pick, double close)
    {
        var bars = series.Bars.AsSpan(pick, Math.Min(BuyRanges.OrderSessions + 1, series.Bars.Length - pick));
        var (opens, lows) = (new double[bars.Length], new double[bars.Length]);

        for (var at = 0; at < bars.Length; at++)
        {
            (opens[at], lows[at]) = (Statistic.FromPrice(bars[at].Open), Statistic.FromPrice(bars[at].Low));
        }

        return BookRanges.Of(close, series.Atr[pick]) is { } range ? BuyRanges.FillOf(opens, lows, 0, range)
            : opens.Length > 1 && opens[1] > 0 ? new RangeFill(new WaitFill(1, opens[1]), null)
            : new RangeFill(null, null);
    }

    // A book's stop and take-profit from a price on a night, as TakeProfit.ForBook places them, read off the swings its stock had
    // confirmed by then; none where its typical daily move is not read.
    static (double Stop, double? TakeProfit)? Placed(SweepSeries series, int bar, double from, BookExit exit)
    {
        if (TakeProfit.StopUnder(from, series.Atr[bar], exit.Moves) is not { } stop)
        {
            return null;
        }

        if (exit.Half)
        {
            return (stop, from + (exit.Multiple * (from - stop)));
        }

        var nearest = TakeProfit.NearestFor(
            price => TakeProfit.NearestAbove(price, series.Swings, series.Confirmed[bar], series.Bars[bar].Session), exit.Placing, from, stop, exit.Multiple);

        return (stop, TakeProfit.Of(from, stop, null, nearest, exit.Multiple)?.Price);
    }

    // The stop and the take-profit of Quality's and Fundamentals' own records, which buy at the next open whatever it is and place
    // both from it.
    public static BookPlacing FromTheNextOpen(HeavyweightTape tape, BookExit exit) => (name, session) =>
    {
        if (tape.Series is not { } laid || laid[name].Value is not { } series)
        {
            return null;
        }

        var bar = Array.BinarySearch(series.SessionAt, session);

        if (bar < 0 || series.Bars[bar].Close <= 0m || OpenFills.OpenAfter(series, bar) is not { } open || Placed(series, bar, open, exit) is not { } placed)
        {
            return null;
        }

        var scale = tape.Close[name][session] / Statistic.FromPrice(series.Bars[bar].Close);

        return (open * scale, (placed.Stop * scale, placed.TakeProfit * scale));
    };
}
