using EquityBrief.Core.Paper;

namespace EquityBrief.Web.App;

// The figures a page draws of one order or trade, each marked where it stands with what it is: its stop, its take-profit, its
// shares, what it cost, or the line holding its shares and cost together. The mark stands inside the element naming the trade,
// so the sweep reads the figure as the page draws it and holds it to the trade's own record on every page alike.
// see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
public sealed partial class SinglePageApp
{
    public const string StopFact = "stop";

    public const string TakeProfitFact = "take-profit";

    public const string SharesFact = "shares";

    public const string CostFact = "cost";

    public const string MoneyFact = "money";

    public static string FactMark(string fact) => $" data-fact=\"{fact}\"";

    // Whose money a figure is worked on, as every page names it: the rule's own paper account, or the account settings kept on
    // the Account page, said to be the example's where none is kept.
    public const string RuleAccountLabel = "On the rule's account";

    public const string OwnAccountLabel = "On its account";

    // A pick of the AI stock picker's, whose money is its own paper account's.
    const string OnItsAccount = "In its account";

    public const string ExampleAccountNote= "on the example account";

    public static string? SizedNote(EquityBrief.Core.Cards.AccountSettings sizedOn) =>
        ReferenceEquals(sizedOn, EquityBrief.Core.Cards.AccountSettings.Example) ? ExampleAccountNote : null;

    // A trade's cost is its shares at the price paid on every page, the cost of trading never in it and said so beside it; what a
    // sold trade made has both its trading costs taken off, where its account charged it any.
    public const string BeforeCosts = "before trading costs";

    public const string AfterCosts = "after trading costs";

    public const string CostMeaning = "Cost: its shares at the price it buys or bought at, before trading costs. A line beneath says what the buy cost to trade, which the profit or loss counts";

    // The two limits on one stock: a rule's own account keeps to a tenth whatever the operator sets, and a card sizing a trade for
    // the operator keeps to the limit they set.
    // see: The two limits on one stock are explained wherever both are drawn, and neither is changed
    static string RuleLimit { get; } = FormattableString.Invariant($"{EquityBrief.Core.Cards.PaperAccount.AccountCap * 100:0.##}%");

    public static string TwoLimits { get; } = $"This is more than a rule's own account buys: it is sized for you, by your own limit on one stock, and a rule's account keeps to {RuleLimit}.";

    public static string YourLimit { get; } = $"Your limit on one stock is used only where a card sizes a trade for you. Every rule's own account keeps to {RuleLimit} in one stock whatever you set here.";

    // A trade's money as a card says it, read as its per cent beside it is where its account's statement holds the trade.
    // see: A sold trade its account charged no trading cost says its money is before trading costs as its per cent does
    public static string MoneySaid(string money, string? kind, StatementTrade? stated = null) =>
        money.Length == 0 ? money : money + ", " + (kind == OrderStatus.Sold && stated is not { Trade.RoundTrip: null } ? AfterCosts : BeforeCosts);
}
