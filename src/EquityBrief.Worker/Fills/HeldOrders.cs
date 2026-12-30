using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Worker.Fills;

// Where an order's account stands once a held morning made it differ from its strategy's own record: still waiting, bought on a
// later morning that was clear, sold since, or ended with nothing bought and why. A book's holding carries beside it the
// reshuffle its order was placed again on with that night's close, and the stop and the take-profit its own buy placed.
public sealed record HeldStand(string State, DateOnly FirstHeld, DateOnly LastHeld)
{
    public DateOnly? FilledOn { get; init; }

    public double? Fill { get; init; }

    public DateOnly? EndedOn { get; init; }

    public double? Sale { get; init; }

    public double? Result { get; init; }

    public string? Reason { get; init; }

    public DateOnly? PlacedOn { get; init; }

    public double? PlacedClose { get; init; }

    public BookPlaces? Places { get; init; }

    public DateOnly? HalfSoldOn { get; init; }

    // Of a trade sold at the next open: the close that decided its sale, the close that decided its half's, and what that half sold at.
    // see: Fundamentals sells at the next open after the close that decides it
    public DateOnly? FiredOn { get; init; }

    public DateOnly? HalfFiredOn { get; init; }

    public double? HalfSale { get; init; }

    // What a pick lost to a stopped buy sold of itself under its plan while it held the rest.
    public IReadOnlyList<PartSale> Parts { get; init; } = [];
}

// The stop and the take-profit a book's buy places, whether that take-profit sells half, and where it came from as a store keeps it.
public sealed record BookPlaces(double? Stop, double? TakeProfit, bool Half, string? From = null);

// What a book says of one of its stocks: the nights its order was placed on, the night that chose it and then each reshuffle its
// own copy stood through; its price range from a night's close; what a buy at a price places on an order of that night; and why
// it sells the stock on a night for a reason that is no price, with the close that decides it, for a copy bought on a session.
public sealed record BookOrder(
    string Family,
    IReadOnlyList<DateOnly> Placed,
    Func<DateOnly, BuyRange?> Range,
    Func<DateOnly, double, BookPlaces> Places,
    Func<DateOnly, DateOnly, (DateOnly On, string Why)?> Sells)
{
    // The newest night the store holds, whose close no open has followed yet.
    public DateOnly Night { get; init; } = DateOnly.MaxValue;

    // Whether what a close decides is sold at the stock's next open and not at that close.
    public bool AtTheNextOpen => NextOpenSales.Of(Family, Placed[0]);

    // The sector heavyweights read a holding's prices before its average and its reshuffle, and the other two books after them.
    public bool PricesFirst => Family == HeavyweightRule.Name;
}

// The strategy's own record is the account without the read before a buy, so the account buys only what that record bought: the
// read keeps a buy back or puts it off, and never adds one. Each function answers none where the two do the same.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: Each strategy runs on paper without the news check beside its account
public static class HeldOrders
{
    // A price strategy's order under its plan. Each held session is passed over by an open of nought, which the plan's own walk
    // buys nothing on, its closes left as they are; and once the buy is known only the held sessions before it are passed over,
    // since every sale after it is at a real open.
    public static HeldStand? OfPlan(PlanOrder order, decimal entry, decimal stop, DateOnly listed, PlanBars bars, HeldDays held, DateOnly? replacedOn)
    {
        if (PlanTrades.Where(order, entry, stop, listed, bars) is not { FilledOn: { } bought, Fill: { } price } own || !held.Holds(bought))
        {
            return null;
        }

        // The floor of an order in a range is read below, on the first open it could buy at.
        var placed = AtItsCeiling(order);
        var pick = bars.IndexOf(listed);
        var last = pick + Math.Max(1, placed.Window);
        var traded = bars.AsTradedOn(pick);
        var broken = PlanPoints.StopOf(placed.Stop, placed.Level ?? price, placed.RuleStop, placed.ZoneStop, placed.TypicalDay);
        var clear = PlanTrades.Where(placed, entry, stop, listed, Without(bars, held.Holds))?.FilledOn;

        HeldStand Ended(int through, DateOnly on, string why) => Stand(HeldFill.Ended, held, bars, pick, through) with { EndedOn = on, Reason = why };

        for (var at = bars.IndexOf(bought); at <= last; at++)
        {
            if (at >= bars.Sessions.Length)
            {
                return Stand(HeldFill.Waiting, held, bars, pick, at - 1);
            }

            var day = bars.Sessions[at];

            if (replacedOn is { } replaced && day >= replaced)
            {
                return Ended(at, replaced, PlanOrderWords.Replaced(replaced));
            }

            var broke = broken is { } under ? held.Ended(day, under, traded.Lows[at], traded.Closes[at]) : null;

            if (own.End is { SoldOn: { } sold } && day >= sold && broke != HeldWords.ClosedUnderItsStop)
            {
                return Ended(at, sold, HeldWords.SoldWithoutIt(sold));
            }

            if (broke is { } why)
            {
                return Ended(at, day, why);
            }

            if (held.Holds(day))
            {
                continue;
            }

            if (clear != day)
            {
                continue;
            }

            if (order.Range?.Floor is { } floor && held.Holds(bars.Sessions[pick + 1]) && traded.Opens[at] < floor)
            {
                return Ended(at, day, BuyRanges.NotBoughtWords(BuyRanges.Below));
            }

            var walked = PlanTrades.Where(placed, entry, stop, listed, Without(bars, one => one < day && held.Holds(one)));
            var stand = Stand(walked?.End is null ? HeldFill.Bought : HeldFill.Sold, held, bars, pick, at) with { FilledOn = day, Fill = walked?.Fill };

            return walked?.End is { } end ? stand with { EndedOn = end.SoldOn ?? end.On, Sale = end.Sold, Result = end.Result } : stand;
        }

        var ended = Ended(last, bars.Sessions[last], HeldWords.ToItsEnd);

        return held.Holds(bars.Sessions[last]) ? ended : ended with { Reason = HeldWords.Passed(ended.LastHeld) };
    }

    // An order and its bars as the plan's own walk buys them on the session the account bought it, for one it bought later than its
    // strategy: every session before that one is passed over.
    public static (PlanOrder Order, PlanBars Bars) BoughtOn(PlanOrder order, PlanBars bars, DateOnly bought) => (AtItsCeiling(order), Without(bars, day => day < bought));

    // An order in a range is an order at its ceiling for its sessions.
    static PlanOrder AtItsCeiling(PlanOrder order) => order.Range is { } range ? order with { Range = null, Level = range.Ceiling, Window = BuyRanges.OrderSessions } : order;

    // A book's order, good for two sessions in a range from its night's close, the floor read on the first open it could buy at.
    // One the news kept out on both its mornings is placed again at each reshuffle its strategy's own copy stands through, the days
    // it was held the mornings of its orders alone, since none is read for it between them.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    public static HeldStand? OfBook(BookOrder book, DateOnly boughtOn, DateOnly? endedOn, PlanBars bars, HeldDays held) =>
        held.Holds(boughtOn) ? Walked(book, boughtOn, endedOn, bars, held) : null;

    // A pick a stopped buy cost a price strategy, its order walked with no morning held: none where the accounts would have placed
    // no order for it, its stop too close under the price it waits at, and one they would refuse at its buy ends that session.
    // see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
    public static HeldStand? Lost(PlanOrder order, decimal entry, decimal stop, DateOnly listed, PlanBars bars, HeldFill to)
    {
        var pick = bars.IndexOf(listed);

        if (pick < 0
            || order.PlacesNoPrice()
            || (order.Level is { } level && Statistic.ToPrice(level) is var price && OrderGates.StopTooClose(price, OrderGates.StopFromTheBuy(order, price, stop), order.TypicalDay)))
        {
            return null;
        }

        var traded = bars.AsTradedOn(pick);

        HeldStand Of(string state) => new(state, to.FirstHeld, to.LastHeld);

        if (RefusedTrades.Waited(order, traded.Closes[pick], Statistic.FromPrice(stop), traded.Opens, traded.Lows, traded.Closes, pick) is { } waited)
        {
            var at = pick + waited + 1;
            var under = PlanPoints.StopOf(order.Stop, traded.Opens[at], order.RuleStop, order.ZoneStop, order.TypicalDay) is { } floor && traded.Opens[at] <= floor;

            return Of(HeldFill.Ended) with { EndedOn = bars.Sessions[at], Reason = under ? OrderGates.OpenedUnder : OrderGates.BoughtTooClose };
        }

        if (PlanTrades.Where(order, entry, stop, listed, bars) is not { } where)
        {
            return Of(HeldFill.Waiting);
        }

        if (where is not { FilledOn: { } bought, Fill: { } paid })
        {
            return Of(HeldFill.Ended) with { EndedOn = where.End!.On, Reason = PlanEnd.Unfilled };
        }

        double? placed = OrderGates.StopFromTheBuy(order, Statistic.ToPrice(paid), stop) is { } from ? Statistic.FromPrice(from) : null;
        var soldOn = where.End is { } over ? over.SoldOn ?? over.On : (DateOnly?)null;
        TradedSession[] sessions = [.. bars.Sessions.Select((day, on) => new TradedSession(day, traded.Opens[on], traded.Closes[on]))];
        var stand = Of(where.End is null ? HeldFill.Bought : HeldFill.Sold) with
        {
            FilledOn = bought,
            Fill = paid,
            Places = new BookPlaces(placed, null, false),
            Parts = PlanParts.Of(order, bought, Statistic.ToPrice(paid), soldOn, sessions, bars.Sessions[^1]).Sold,
        };

        return where.End is { } end ? stand with { EndedOn = soldOn, Sale = end.Sold, Result = end.Result } : stand;
    }

    // The same of a book that has no reshuffle to place its order again, walked in its price range with no morning held.
    public static HeldStand? Lost(BookOrder book, PlanBars bars, HeldFill to) =>
        Walked(book, book.Placed[0], null, bars, NoneHeld) is { } stand ? stand with { FirstHeld = to.FirstHeld, LastHeld = to.LastHeld } : null;

    // Whether a book's own record, which buys at the first open after its night whatever it is, bought at one outside the range the
    // order states.
    // see: Quality at a fair price and Fundamentals buy only in the range their pages state
    public static bool OpenedOutside(BookOrder book, PlanBars bars)
    {
        var next = bars.IndexOf(book.Placed[0]) + 1;

        return next > 0 && next < bars.Sessions.Length
            && book.Range(book.Placed[0]) is { } range
            && bars.AsTradedOn(next - 1).Opens[next] is > 0 and var open
            && (open > range.Ceiling || open < range.Floor);
    }

    // Such an order as its account buys it, in its range on either of its two mornings, and holds it from there. It is placed once,
    // since a reshuffle places none for a stock its rule's record still holds; and it waits for no second morning where that record let
    // the stock go at the close of the first for a reason that is no price.
    public static HeldStand? InItsRange(BookOrder book, DateOnly? letGoOn, PlanBars bars)
    {
        if (Walked(book, book.Placed[0], letGoOn, bars, NoneHeld) is not { } stand)
        {
            return null;
        }

        var letGo = letGoOn is { } on && (stand.State == HeldFill.Waiting || (stand.State == HeldFill.Ended && stand.EndedOn == on && stand.Reason == HeldWords.SoldWithoutIt(on)));

        return (letGo ? stand with { State = HeldFill.Ended, EndedOn = letGoOn, Reason = RuleWording.BuyRanges.NotBoughtLetGo } : stand) with { FirstHeld = HeldFill.NeverHeld, LastHeld = HeldFill.NeverHeld };
    }

    static readonly HeldDays NoneHeld = new(DateOnly.MaxValue, new HashSet<DateOnly>());

    static HeldStand? Walked(BookOrder book, DateOnly boughtOn, DateOnly? endedOn, PlanBars bars, HeldDays held)
    {
        HeldStand? stand = null;
        var mornings = new List<DateOnly>();

        foreach (var placed in book.Placed)
        {
            var pick = bars.IndexOf(placed);

            if (pick < 0)
            {
                return stand;
            }

            var traded = bars.AsTradedOn(pick);
            var range = book.Range(placed);
            var broken = book.Places(placed, range?.Ceiling ?? traded.Closes[pick]).Stop;
            var again = placed == book.Placed[0] ? (DateOnly?)null : placed;
            var last = pick + BuyRanges.OrderSessions;
            var clear = false;

            HeldStand Of(string state) =>
                new(state, mornings.FirstOrDefault(boughtOn), mornings.LastOrDefault(boughtOn)) { PlacedOn = again, PlacedClose = again is null ? null : traded.Closes[pick] };

            HeldStand Ended(DateOnly on, string why) => Of(HeldFill.Ended) with { EndedOn = on, Reason = why };

            for (var at = pick + 1; at <= last; at++)
            {
                if (at >= bars.Sessions.Length)
                {
                    return Of(HeldFill.Waiting);
                }

                var day = bars.Sessions[at];

                if (endedOn is { } sold && day > sold)
                {
                    return Ended(sold, HeldWords.SoldWithoutIt(sold));
                }

                if (held.Holds(day))
                {
                    mornings.Add(day);

                    if (broken is { } under && held.Ended(day, under, traded.Lows[at], traded.Closes[at]) is { } why)
                    {
                        return Ended(day, why);
                    }

                    continue;
                }

                if (range?.Floor is { } floor && !clear && traded.Opens[at] < floor)
                {
                    return Ended(day, BuyRanges.NotBoughtWords(BuyRanges.Below));
                }

                clear = true;

                if (PriceOf(range, traded.Opens[at], traded.Lows[at]) is { } paid)
                {
                    return Kept(book, Of(HeldFill.Bought), placed, pick, at, paid, bars, traded);
                }
            }

            stand = Ended(bars.Sessions[last], clear ? held.Holds(bars.Sessions[last]) ? HeldWords.ToItsEnd : BuyRanges.NotBoughtWords(BuyRanges.Above) : HeldWords.BothMornings);

            if (clear)
            {
                return stand;
            }
        }

        return stand;
    }

    // The price an order in a range pays on a session: its open at or under the ceiling, the ceiling where the price comes back to
    // it, and none where the session stays above it; its open where the night set no range.
    static double? PriceOf(BuyRange? range, double open, double low) =>
        !(open > 0) ? null
        : range is not { } within || open <= within.Ceiling ? open
        : low <= within.Ceiling ? within.Ceiling
        : null;

    // A book's stock bought by its account alone, walked over each close from its buy's own under the stop and the take-profit its
    // own price placed, and sold on the night its strategy would sell it for a reason that is no price: at that close, or at the
    // stock's next open where its strategy sells there.
    // see: Fundamentals sells at the next open after the close that decides it
    static HeldStand Kept(BookOrder book, HeldStand bought, DateOnly placed, int pick, int at, double paid, PlanBars bars, PlanBars traded)
    {
        var places = book.Places(placed, paid);
        var (stop, half) = (places.Stop, (int?)null);
        var stand = bought with { FilledOn = bars.Sessions[at], Fill = paid, Places = places };

        for (var night = at; night < bars.Sessions.Length; night++)
        {
            var day = bars.Sessions[night];
            var step = TakeProfit.BookStepOf(traded.Closes[night], stop, places.TakeProfit, places.Half, half is not null);
            var sells = book.Sells(day, bars.Sessions[at]);

            if (sells is { } other && (other.On < day || !book.PricesFirst || step.Ended is null))
            {
                return Sold(bars.IndexOf(other.On), other.Why);
            }

            if (step.Ended is { } why)
            {
                return Sold(night, why);
            }

            if (step.SellsHalf)
            {
                half = night;
                stop = Statistic.FromPrice(PaperRow.StopAfterHalf(book.Family, Statistic.ToPrice(traded.Closes[pick]), Statistic.ToPrice(paid)));
            }
        }

        return WithItsHalf(stand, bars.Sessions.Length);

        // The first session after a close the stock opened on, none where the store holds none.
        int? NextOpen(int after) =>
            Array.FindIndex(traded.Opens, after + 1, open => open > 0) is var next && next > after ? next : null;

        // Where the half a take-profit sold went: at the close that reached it, counted at the take-profit's price; or at the next open,
        // which has not come where that close is the newest.
        HeldStand WithItsHalf(HeldStand now, int by) =>
            half is not { } reached ? now
            : !book.AtTheNextOpen ? now with { HalfSoldOn = bars.Sessions[reached] }
            : NextOpen(reached) is { } sold && sold <= by ? now with { HalfFiredOn = bars.Sessions[reached], HalfSoldOn = bars.Sessions[sold], HalfSale = traded.Opens[sold] }
            : now with { HalfFiredOn = bars.Sessions[reached] };

        // The result over the close the order was placed at, as every book works its own: the sale less the buy, each at the bars'
        // own scale, and with half sold at its take-profit the mean of the two halves. A trade closed because its version was replaced
        // sells at that day's open. One its strategy sells at the next open waits on it where the close that decided the sale is the
        // newest the store holds, and sells at that close only where the stock left its index and never opened again.
        HeldStand Sold(int end, string why)
        {
            var next = book.AtTheNextOpen && !ReplacedTrades.Is(why) ? NextOpen(end) : null;

            var gone = bars.Sessions[end] < book.Night
                && (why == RuleWording.IndexFamilies.LeftTheIndex || book.Sells(book.Night, bars.Sessions[at]) is { Why: RuleWording.IndexFamilies.LeftTheIndex });

            if (book.AtTheNextOpen && next is null && !ReplacedTrades.Is(why) && !gone)
            {
                return WithItsHalf(stand, end) with { FiredOn = bars.Sessions[end], Reason = why };
            }

            var opens = next is not null || ReplacedTrades.Is(why);
            var on = next ?? end;
            var made = WithItsHalf(stand, on);
            var (sale, scaled) = opens ? (traded.Opens[on], bars.Opens[on]) : (traded.Closes[on], bars.Closes[on]);
            var buy = paid * bars.Closes[at] / traded.Closes[at];
            var whole = (scaled - buy) / bars.Closes[pick];
            double? first = made.HalfSoldOn is null ? null
                : made.HalfSale is { } half ? (half / paid) - 1.0
                : places.TakeProfit is not { } aim ? null
                : book.PricesFirst ? (aim - paid) / traded.Closes[pick]
                : (aim / paid) - 1.0;

            return made with
            {
                State = HeldFill.Sold,
                EndedOn = bars.Sessions[on],
                FiredOn = book.AtTheNextOpen && !ReplacedTrades.Is(why) ? bars.Sessions[end] : null,
                Sale = sale,
                Result = first is { } taken ? (0.5 * taken) + (0.5 * whole) : whole,
                Reason = why,
            };
        }
    }

    // The first and the last held session among those from the night's next through one, both the last where none is.
    static HeldStand Stand(string state, HeldDays held, PlanBars bars, int pick, int through) =>
        held.Among(bars.Sessions[(pick + 1)..(through + 1)]) is var (first, last)
            ? new HeldStand(state, first, last)
            : new HeldStand(state, bars.Sessions[through], bars.Sessions[through]);

    static PlanBars Without(PlanBars bars, Func<DateOnly, bool> passed) =>
        bars with { Opens = [.. bars.Opens.Select((open, at) => passed(bars.Sessions[at]) ? 0 : open)] };
}
