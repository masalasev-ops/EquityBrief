using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;

namespace EquityBrief.Core.Paper;

// Why an order is to be removed, as the order changes' "To remove" list says it: every reason a line can carry, each a plain
// sentence saying what happened and what to do at the broker, the night and the order's buy price filled in where the line
// knows them. A reason no entry names reads as itself and says to cancel the order.
// see: Each order to remove says in a plain sentence what happened and what to do at the broker
public static class RemoveReasons
{
    public const string Lede = "Buy orders you may have placed earlier that the rule no longer wants. Cancel them at your broker before the open.";

    public const string Cancel = "Cancel the order at your broker.";

    // Each reason a line can carry, by the words its source stores, matched whole or, for a dated one, by its opening.
    public static IReadOnlyList<(string Reason, bool Opening)> Every { get; } =
    [
        (PlanOrderWords.NotFilled, false),
        ("its plan's price was not reached within its window", false),
        ("limit", false),
        (PlanOrderWords.NoPrice, false),
        (PlanOrderWords.ReplacedOpening, true),
        (HeldWords.Opening, true),
        (HeldWords.ClosedUnderItsStop, false),
        (RuleWording.BuyRanges.NotBoughtAbove, false),
        (RuleWording.BuyRanges.NotBoughtBelow, false),
        (RuleWording.BuyRanges.NotBoughtLetGo, false),
        (Judge.PickerNotBought.BuyoutOrder, false),
        (Judge.PickerNotBought.LeftOrder, false),
        (Judge.PickerAccounts.NoCashOrder, false),
        (Judge.PickerAccounts.HeldAlreadyOrder, false),
        ("Not bought in your account: " + OrderGates.OpenedUnder, false),
        ("Not bought in your account: " + OrderGates.BoughtTooClose, false),
        (RuleWording.TradeFills.NoNextSession, false),
        (RuleWording.TradeFills.NoOpen, false),
        (RuleWording.TradeFills.NoRisk, false),
    ];

    // A reason as its sentence: what happened on the night, the buy price where the line holds one, and what to do.
    public static string Sentence(string reason, DateOnly night, decimal? price = null)
    {
        var said = reason.Trim();
        var on = night.ToString("d MMM", CultureInfo.InvariantCulture);
        var at = price is { } buy ? "$" + buy.ToString("#,##0.00", CultureInfo.InvariantCulture) : "its buy price";

        bool Is(string words) => string.Equals(said, words, StringComparison.OrdinalIgnoreCase);

        if (Is(PlanOrderWords.NotFilled) || Is("its plan's price was not reached within its window") || Is("limit"))
        {
            return $"Its waiting time ran out on {on} without the price coming down to {at}. {Cancel}";
        }

        if (Is(PlanOrderWords.NoPrice))
        {
            return $"Its levels gave no price to buy at on {on}, so the rule placed no order. If an order of yours for it is still waiting, cancel it at your broker.";
        }

        if (said.StartsWith(PlanOrderWords.ReplacedOpening, StringComparison.OrdinalIgnoreCase))
        {
            return $"The rule's revision that placed it was replaced on {said[PlanOrderWords.ReplacedOpening.Length..]}, and its unfilled orders ended with it. {Cancel}";
        }

        if (HeldWords.Is(said))
        {
            return $"{HeldWords.Sentence(said)} {Cancel}";
        }

        if (Is(RuleWording.BuyRanges.NotBoughtAbove))
        {
            return $"It opened above its buy range on {on}, so the rule did not buy it. {Cancel}";
        }

        if (Is(RuleWording.BuyRanges.NotBoughtBelow))
        {
            return $"It opened below its buy range on {on}, so the rule no longer wants it. {Cancel}";
        }

        if (Is(RuleWording.BuyRanges.NotBoughtLetGo))
        {
            return $"It opened above its buy range on {on}, and the rule let the stock go that night. {Cancel}";
        }

        if (Is(Judge.PickerNotBought.BuyoutOrder))
        {
            return $"Its company is being bought out, so the account did not buy it on {on}. {Cancel}";
        }

        if (Is(Judge.PickerNotBought.LeftOrder))
        {
            return $"It had left its index by {on}, so the account no longer buys it. {Cancel}";
        }

        if (Is(Judge.PickerAccounts.NoCashOrder))
        {
            return $"The account had no cash left for it at the open on {on}, so it did not buy it. {Cancel} If it already filled there, the account holds no such trade.";
        }

        if (Is(Judge.PickerAccounts.HeldAlreadyOrder))
        {
            return $"The account already holds this stock, so it did not buy it again on {on}. {Cancel}";
        }

        if (Is("Not bought in your account: " + OrderGates.OpenedUnder))
        {
            return $"It opened at or under its stop on {on}, so the rule bought nothing. {Cancel}";
        }

        if (Is("Not bought in your account: " + OrderGates.BoughtTooClose))
        {
            return $"Its stop was under half a typical day from the price it would have paid on {on}, so the rule bought nothing. {Cancel}";
        }

        if (Is(RuleWording.TradeFills.NoNextSession))
        {
            return $"The stock held no price for the trading day after it was listed, so the rule could not buy it. {Cancel}";
        }

        if (Is(RuleWording.TradeFills.NoOpen))
        {
            return $"The stock held no opening price on its buy day, so the rule could not buy it. {Cancel}";
        }

        if (Is(RuleWording.TradeFills.NoRisk))
        {
            return $"Its plan put no money at risk at the close it was set at, so the rule did not buy it. {Cancel}";
        }

        return said.Length == 0
            ? Cancel
            : char.ToUpperInvariant(said[0]) + said[1..] + (said.EndsWith('.') ? " " : ". ") + Cancel;
    }
}
