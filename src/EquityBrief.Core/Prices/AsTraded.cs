namespace EquityBrief.Core.Prices;

// A stock's stored prices brought to the prices they traded at, on the shares of its newest session: each session's prices
// times its close as traded over its close as stored, and times the ratio of every split after it, a split being a step of
// that ratio from one session to the next of the split step or more. A dividend adjustment moves no price, and a split moves
// every price before it by its own ratio, so an order's price is read against the session as it traded and follows a split
// exactly. A plan trade's walk applies the same rule on its night's shares.
// see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
public static class AsTraded
{
    // What each session's stored prices are multiplied by, from each session's close as stored and its close as traded,
    // oldest first, on the shares of the session named or the newest; one for a session holding no close as traded.
    public static double[] Multipliers(IReadOnlyList<(double Close, double RawClose)> closes, int? on = null)
    {
        var traded = closes.Select(one => one.Close > 0 && one.RawClose > 0 ? one.RawClose / one.Close : 1.0).ToArray();
        var multipliers = new double[traded.Length];
        var splits = new double[traded.Length];
        var basis = 1.0;

        for (var at = traded.Length - 1; at >= 0; at--)
        {
            multipliers[at] = traded[at] * basis;
            splits[at] = basis;
            basis *= SplitAt(traded, at);
        }

        return on is { } session && session >= 0 && session < traded.Length
            ? [.. multipliers.Select(multiplier => multiplier / splits[session])]
            : multipliers;
    }

    // What carries each session's prices as they traded on its own shares onto the newest session's shares: the ratio of every
    // split after it, oldest first; one where none came after it.
    public static double[] SplitsAfter(IReadOnlyList<(double Close, double RawClose)> closes)
    {
        var traded = closes.Select(one => one.Close > 0 && one.RawClose > 0 ? one.RawClose / one.Close : 1.0).ToArray();
        var splits = new double[traded.Length];
        var basis = 1.0;

        for (var at = traded.Length - 1; at >= 0; at--)
        {
            splits[at] = basis;
            basis *= SplitAt(traded, at);
        }

        return splits;
    }

    // A stock's sessions, oldest first, with its open, close and low as stored and its close as traded, brought to the prices
    // they traded at.
    public static IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)> Rows(IReadOnlyList<(DateOnly Session, double Open, double Close, double Low, double RawClose)> rows)
    {
        var multipliers = Multipliers([.. rows.Select(row => (row.Close, row.RawClose))]);

        return [.. rows.Select((row, at) => (row.Session, row.Open * multipliers[at], row.Close * multipliers[at], row.Low * multipliers[at]))];
    }

    // The step of the ratio into a session where it is a split's, one where it is not.
    public static double SplitAt(double[] traded, int at)
    {
        if (at <= 0 || !(traded[at - 1] > 0) || !(traded[at] > 0))
        {
            return 1;
        }

        var step = traded[at] / traded[at - 1];

        return step >= Ledger.FundamentalScorecard.SplitStep || step <= 1 / Ledger.FundamentalScorecard.SplitStep ? step : 1;
    }
}
