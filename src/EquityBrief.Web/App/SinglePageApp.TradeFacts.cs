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

    // Whose money a figure is worked on, as every page names it: the rule's own paper account, which starts with the account settings
    // kept on the Account page, or with the example's where none is kept.
    // see: Every page gives an order the shares its strategy's own account buys
    public const string RuleAccountLabel = "On the rule's account";

    public const string OwnAccountLabel = "On its account";

    // A pick of the AI stock picker's, whose money is its own paper account's.
    const string OnItsAccount = "In its account";

    // What is said of the shares of a plan its rule's account holds no order for: ones it would buy, or would have where the order
    // reached its price and nothing was bought.
    public const string IfBought = "if it is bought";

    public const string HadItBought = "had it been bought";

    // A trade's cost is its shares at the price paid on every page, the cost of trading never in it and said so beside it; what a
    // sold trade made has both its trading costs taken off, where its account charged it any.
    public const string BeforeCosts = "before trading costs";

    public const string AfterCosts = "after trading costs";

    public const string CostMeaning = "Cost: its shares at the price it buys or bought at, before trading costs. A line beneath says what the buy cost to trade, which the profit or loss counts";

    // The two limits on one stock: a rule's own account keeps to a tenth whatever the operator sets, and the limit they set is their
    // own trades' alone, with a stock's levels plan, which no rule's account holds.
    // see: Every page gives an order the shares its strategy's own account buys
    static string RuleLimit { get; } = FormattableString.Invariant($"{EquityBrief.Core.Cards.PaperAccount.AccountCap * 100:0.##}%");

    public static string HeldToItsLimit { get; } = $"Fewer shares than its risk a trade allows, because the account holds at most {RuleLimit} in one stock.";

    public static string YourLimit { get; } = $"Your limit on one stock is for your own trades, and for a plan on a stock's page that no rule's account has. Every rule's own account keeps to {RuleLimit} in one stock whatever you set here.";

    public const string SizedForYou = "No rule's account has this plan, so it is sized for you, by your own limit on one stock.";

    // What the three settings of the account are read by, over their form.
    public const string AccountUse = "Every rule's account starts with this size. The rules that size a trade by its risk read the risk here too, and your own trades are sized from all three.";

    // A trade's money as a card says it, read as its per cent beside it is where its account's statement holds the trade.
    // see: A sold trade its account charged no trading cost says its money is before trading costs as its per cent does
    public static string MoneySaid(string money, string? kind, StatementTrade? stated = null) =>
        money.Length == 0 ? money : money + ", " + (kind == OrderStatus.Sold && stated is not { Trade.RoundTrip: null } ? AfterCosts : BeforeCosts);
}
