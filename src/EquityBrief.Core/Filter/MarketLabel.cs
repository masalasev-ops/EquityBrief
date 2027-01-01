namespace EquityBrief.Core.Filter;

// The market in one word, read from the night's breadth by a stated rule: weak below the open filter
// version's breadth floor, where the market gate lists nobody; healthy at the healthy point or above;
// mixed between. A night whose breadth could not be read carries no word.
//
// The weak point is the market gate's own floor, read from the settings the night ran under rather than
// stated here, so the word and the gate cannot disagree. The healthy point is proposed in section 17 and
// moves no gate: it names a market, and nothing is listed or left off by it. Home, the market box on Plans
// and the Run page each take their word here, so no two of them name one night's market differently.
// see: The market on the Run page is named in one word by a stated rule that moves no gate
// see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
public static class MarketLabel
{
    public const double HealthyFrom = 0.60;

    public const string Weak = "weak";
    public const string Mixed = "mixed";
    public const string Healthy = "healthy";
    public const string NotRead = "not read";

    public static string For(double? breadth, double floor) =>
        Of(breadth, breadth >= floor ? 1 : 0, 1);

    // The word where each strategy's own check is known: weak where none of those that check can buy, and healthy only where
    // every one can.
    public static string Of(double? share, int open, int checks) =>
        share is not { } read ? NotRead
        : checks > 0 && open == 0 ? Weak
        : open == checks && read >= HealthyFrom ? Healthy
        : Mixed;
}
