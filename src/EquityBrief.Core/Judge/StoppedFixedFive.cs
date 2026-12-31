using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Judge;

// The AI stock picker's fixed 5, the account that took the first 5 of each night's ranking, which the operator stopped: it takes
// no pick of a night from the session it closed on, sells what it held at that session's open and cancels what it waited to buy,
// as a version replaced on the operator's approval does. One page draws it, the one of older versions once it is picked there, and
// nothing is counted with it; the picks it was worked from all stay stored.
// see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public static class StoppedFixedFive
{
    // The day the operator stopped it.
    public static DateOnly StoppedOn { get; } = new(2026, 12, 29);

    // The session it closed at the open of.
    public static DateOnly ClosesOn { get; } = new(2027, 1, 4);

    // A pick of its as its stop leaves it: untouched where it was sold or ended before that open, or where that open is still to
    // come; bought by nothing where it had not been bought by then; and otherwise sold at that open, its half's sale before it kept.
    public static JudgePlaced Of(JudgePlaced placed, JudgeBars bars, DateOnly? closesOn = null)
    {
        var closes = bars.Sessions.ToList().FindIndex(session => session >= (closesOn ?? ClosesOn));

        if (closes < 0)
        {
            return placed;
        }

        var on = bars.Sessions[closes];

        if (placed.Trade is not { } trade || trade.Bought >= on)
        {
            return placed.DecidedOn < on ? placed : new JudgePlaced(null, PickerNotBought.Stopped) { DecidedOn = on };
        }

        if (trade.Ended <= on)
        {
            return placed;
        }

        var open = Statistic.ToPrice(bars.Opens[closes]);
        var half = trade.HalfSoldOn < on ? trade.HalfSale : null;

        return placed with
        {
            Trade = trade with
            {
                Ended = on,
                Sale = half is { } sold ? (sold + open) / 2m : open,
                Outcome = ReplacedTrades.Closed,
                EndedBy = null,
                GaveUpAt = null,
                StandsAt = null,
                HalfSoldOn = half is null ? null : trade.HalfSoldOn,
                HalfSale = half,
                RestSale = half is null ? null : open,
                Dividends = TradeDividends.Owed(trade.Bought, on, bars.Dividends),
            },
        };
    }
}
