using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// Which strategies on the S&P 500 read the share of its stocks above their 200-day average before they buy, in the words every
// page says it in: Bounce, Breakout and Strong earnings, whose lists close together under the floor. The other three read no
// market check, so no page says that every strategy waits on it.
// see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none
// see: A page states the settings its strategy runs with, and a check reads each beside its rule
public static class MarketCheckWords
{
    public static IReadOnlyList<string> Families { get; } = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name];

    public static string Names { get; } =
        string.Join(", ", Families.SkipLast(1).Select(StrategyNames.Of)) + " and " + StrategyNames.Of(Families[^1]);

    public const string OthersDoNot = "The other three do not check this.";

    // After a sentence that said how many stocks stand above their average.
    public static string BuyOnlyAt(string percent) => $"{Names} buy only when at least {percent} are. {OthersDoNot}";

    public static string Need(string percent) => $"{Names} need at least {percent}. {OthersDoNot}";

    public static string Short(string percent) => $"three strategies need at least {percent}";
}
