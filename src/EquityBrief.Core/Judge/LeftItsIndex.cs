using EquityBrief.Core.Families;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Judge;

// A stock that leaves its index in the AI stock picker's accounts and in every account they are compared with: what is held of it is
// sold at the last close stored for it, on the first session it is no longer a member, and an order that had not bought it by then is
// cancelled. The sale is made at a close, so it pays for no buy of its own day. A stock that had left before the first night this ran
// is sold on that night, so no buy made before it was sized or paid for with the money.
// see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
public static class LeftItsIndex
{
    // Why it sold and why it was not bought, as the strategies' own monthly rules store it.
    public const string Why = RuleWording.IndexFamilies.LeftTheIndex;

    public static DateOnly FirstNight { get; } = new(2027, 1, 4);

    // The session a stock that left its index on a day is sold on: the first the index trades from that day and from the first night
    // this ran; none while it is a member, and none until that session has come.
    public static DateOnly? SoldOn(DateOnly? left, IEnumerable<DateOnly> sessions) =>
        left is { } day && sessions.Where(session => session >= day && session >= FirstNight).DefaultIfEmpty(DateOnly.MaxValue).Min() is var on && on < DateOnly.MaxValue ? on : null;

    public static JudgePlaced Of(JudgePlaced placed, JudgeBars bars)
    {
        if (bars.LeavesOn is not { } on || bars.Sessions.Count(session => session <= on) is not (> 0 and var held))
        {
            return placed;
        }

        return placed.EndedOn(on, atTheClose: true, Statistic.ToPrice(bars.Closes[held - 1]), Why, Why, bars.Dividends);
    }
}
