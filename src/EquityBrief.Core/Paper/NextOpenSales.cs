using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// The monthly strategy that sells at the next open after the close that decides its sale, as every price strategy does: Fundamentals,
// on all three indexes, for every order listed from the night its change of code first ran. What an earlier night listed sold at that
// close and stays as it sold. The sector heavyweights and Quality at a fair price sell at that close still.
//
// A close decides the sale: under the stop, at or over the take-profit, at the time limit, on the night a filing drops the score, or
// the stock's last as a member of its index. The stock's next open makes it, for the half a take-profit sells as for the whole; and
// where the store holds no later open, as where the stock no longer trades, that close does.
// see: Fundamentals sells at the next open after the close that decides it
public static class NextOpenSales
{
    // The first night whose orders are sold so.
    public static DateOnly From { get; } = new(2026, 12, 31);

    public static bool Of(string? family, DateOnly listed) => family == ImprovingRule.Name && listed >= From;

    // Why a trade waiting on that open sells, as every page says it after "sells at tomorrow's open", from the reason its rule keeps.
    public static string Why(string reason) => reason switch
    {
        RuleWording.TakeProfit.TookProfit => PaperAccount.TargetReached,
        RuleWording.TakeProfit.UnderItsStop => PaperAccount.UnderStop,
        ImprovingRule.TimeLimit => PaperAccount.TimeRanOut,
        ImprovingRule.ScoreFell => "its score fell",
        ImprovingRule.UnderItsAverage => "closed under its 200-day average",
        RuleWording.IndexFamilies.LeftTheIndex => "it left the index",
        _ => reason,
    };
}
