using System.Globalization;

namespace EquityBrief.Core.Paper;

// What the rules restart gave an order or a trade after the night read, which held none of it that night: the stop it was given,
// none where its own stood; its take-profit, and whether half sells there; and the day. A page of that night draws the plan as it
// stood and says this apart.
// see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
public sealed record AddedExit(decimal? Stop, decimal? TakeProfit, bool OnHalf, DateOnly On)
{
    public string Words
    {
        get
        {
            var stop = Stop is { } floor ? "a stop at " + Money(floor) : null;
            var takes = TakeProfit is { } aim ? (OnHalf ? "a take-profit on half at " : "a take-profit at ") + Money(aim) : null;

            return string.Join(" and ", new[] { stop, takes }.OfType<string>())
                + (stop is not null && takes is not null ? " were" : " was")
                + " added at the rules restart of " + On.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + ".";
        }
    }

    static string Money(decimal price) => "$" + price.ToString("#,0.00", CultureInfo.InvariantCulture);
}
