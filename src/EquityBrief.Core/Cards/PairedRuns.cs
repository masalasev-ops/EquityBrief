namespace EquityBrief.Core.Cards;

// What two rules' accounts ended with in one run, and how many trades each bought in it.
public readonly record struct PairedRun(decimal Rule, decimal Test, int RuleTrades, int TestTrades);

// Two rules' accounts walked over the same runs. In each run the orders of a day are taken in an order drawn by chance, and what an
// order draws in a run is its own, by its stock and the night it was listed on, whatever else is placed beside it. So an order both
// rules place draws alike for both, and one rule's runs are the same beside every test of it. Each account buys as its strategy's own
// does: only what it ordered, each stock once, sized from what it is worth.
// see: A new test is worked on past prices in the same 200 runs as its rule, and starts only where that result stands beside the rule's settings now
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public static class PairedRuns
{
    public static IReadOnlyList<PairedRun> Of(
        IReadOnlyList<SharedOrder> rule,
        IReadOnlyList<SharedOrder> test,
        Func<IReadOnlyList<SharedOrder>, bool, SharedWalk> walked,
        int draws = SharedDraws.Draws)
    {
        var runs = new PairedRun[draws];

        Parallel.For(0, draws, at =>
        {
            var (own, other) = (walked(Placed(rule, SharedDraws.FirstSeed + at), false), walked(Placed(test, SharedDraws.FirstSeed + at), true));

            runs[at] = new PairedRun(own.Days[^1].Value, other.Days[^1].Value, own.Bought.Count(), other.Bought.Count());
        });

        return runs;
    }

    // The orders with the place each takes in one run, from one on.
    public static IReadOnlyList<SharedOrder> Placed(IReadOnlyList<SharedOrder> orders, int seed) =>
    [
        .. orders.OrderBy(order => Drawn(order.Trade.ListedOn, order.Trade.Ticker, seed))
            .Select((order, at) => order with { Trade = order.Trade with { Place = at + 1 } }),
    ];

    // What one order draws in one run. The stock's letters, the night and the run are folded into one number, which is then mixed until
    // each bit of it turns on every bit that went in.
    static ulong Drawn(DateOnly listed, string ticker, int seed)
    {
        unchecked
        {
            var drawn = 14695981039346656037UL;

            foreach (var letter in ticker)
            {
                drawn = (drawn ^ letter) * 1099511628211UL;
            }

            drawn += ((ulong)(uint)listed.DayNumber << 32) | (uint)seed;
            drawn = (drawn ^ (drawn >> 30)) * 0xBF58476D1CE4E5B9UL;
            drawn = (drawn ^ (drawn >> 27)) * 0x94D049BB133111EBUL;

            return drawn ^ (drawn >> 31);
        }
    }
}
