namespace EquityBrief.Core.Loop;

// The one way a plan trade takes profit, as its walk sells it from a buy and the stop placed from that buy: the whole at its
// target where one stands above the buy; half at the half's price where that comes before the target, the rest at the
// target, the staged levels, the trail or the time limit; and the staged levels below the target. A half at or above the
// target never sells, since a close at the target sells the whole first, and a staged level at or above it likewise, so
// neither is drawn. A page draws this and no stored target, so a trade or an order names one exit wherever it is drawn.
// see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
public sealed record TradeExit(double? Whole, double? Half, IReadOnlyList<double> Staged, bool Trails, int Cap)
{
    // The first price it takes profit at, which a page draws as its take-profit: the lowest of the half's, the first staged
    // level's and the whole's; none where it sells only on its stop, its trail or its time limit.
    public double? First => new[] { Half, Staged.Count > 0 ? Staged[0] : null, Whole }.Where(price => price is not null).Min();

    // Whether the first price sells part of it, the rest selling later.
    public bool FirstIsPart => First is { } first && first != Whole;

    // Whether it sells on its time limit alone above its stop, naming no price.
    public bool TimeAlone => First is null && !Trails;

    // Each step it takes profit in, lowest price first, as the walk sells it, in the words every page draws where it takes
    // profit in more than one step: "half at $89.31; half of what is left at $101.22, the stop on the rest then moved up to the
    // buy; the rest at its time limit or its stop"; none where it sells whole at one price or names none.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public string? StepsWords()
    {
        if (!FirstIsPart)
        {
            return null;
        }

        var share = Staged.Count > 0 ? 1.0 / (Staged.Count + 1) : 1.0;
        var steps = Staged.Select(level => (Price: level, Half: false)).Concat(Half is { } half ? [(half, true)] : []).OrderBy(step => step.Price).ToArray();
        var parts = new List<string>();

        foreach (var (price, isHalf) in steps)
        {
            parts.Add(isHalf
                ? (parts.Count == 0 ? "half" : "half of what is left") + " at " + Money(price) + ", the stop on the rest then moved up to the buy"
                : Portion(share) + " at " + Money(price));
        }

        parts.Add(Whole is { } whole ? "the rest at " + Money(whole) : Trails ? "the rest on its trailing stop" : "the rest at its time limit or its stop");

        return string.Join("; ", parts);
    }

    static string Portion(double share) => share switch
    {
        0.5 => "half",
        > 0.33 and < 0.34 => "a third",
        0.25 => "a quarter",
        _ => "a part",
    };

    static string Money(double price) => "$" + Prices.Statistic.ToPrice(price).ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture);

    public static TradeExit Of(PlanOrder order, double buy, double stop)
    {
        var sale = order.SaleFrom(buy, stop);
        double? whole = sale.Target is { } own && own > buy ? own : null;
        double? half = sale.HalfAt is { } at && at > buy && !(whole is { } over && at >= over) ? at : null;
        double[] staged = [.. sale.Staged.Where(level => level > buy && !(whole is { } over && level >= over)).Order()];

        return new TradeExit(whole, half, staged, sale.Trail is not null, order.Cap);
    }

    // The price an order waits at: its level, or for one buying at the next open in a range the most that range pays, which its
    // order stands at where the stock opens above it. None for one buying at whatever price it opens.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public static double? WaitsAt(PlanOrder order) => order.Range is { } range ? range.Ceiling : order.Level;

    // The exit of an order still waiting, read from the price it waits at and the stop that price places; none where the order
    // buys at whatever price it opens, which is not known until it fills, or its stop is not placed.
    public static TradeExit? Waiting(PlanOrder order) =>
        WaitsAt(order) is { } level && PlanPoints.StopOf(order.Stop, level, order.RuleStop, order.ZoneStop, order.TypicalDay) is { } stop && level > stop
            ? Of(order, level, stop)
            : null;

    // The exit of a trade filled at a price, from the stop the plan places from it; none where its stop is not placed.
    public static TradeExit? Filled(PlanOrder order, double fill) =>
        PlanPoints.StopOf(order.Stop, fill, order.RuleStop, order.ZoneStop, order.TypicalDay) is { } stop && fill > stop
            ? Of(order, fill, stop)
            : null;
}
