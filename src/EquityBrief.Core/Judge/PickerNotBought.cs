using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Judge;

// Why a pick placed no trade, by the word its walk ends it on: the side of its range its stock opened on, its company being
// bought out, or its stock leaving its index. Each is worded in one place for the card, the order's state and the night's list of changes.
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
public static class PickerNotBought
{
    // The word a walk ends a pick on whose company was being bought out on a morning it could have bought.
    public const string Buyout = "buyout";

    public const string BuyoutWhy = "its company is being bought out";

    public const string BuyoutOrder = "not bought: " + BuyoutWhy;

    // The word a pick of an account the operator stopped ends on where it had bought nothing by then.
    public const string Stopped = "stopped";

    public const string StoppedWhy = "cancelled " + Paper.ReplacedTrades.Why;

    // A pick of a stock that left its index before the pick had bought it, which its walk ends on that leaving.
    public const string LeftWhy = "it " + LeftItsIndex.Why;

    public const string LeftOrder = "not bought: " + LeftWhy;

    // As an order's state and a change of the night say it.
    public static string Words(string reason) =>
        reason == Buyout ? BuyoutOrder
        : reason == LeftItsIndex.Why ? LeftOrder
        : reason == Stopped ? StoppedWhy
        : BuyRanges.NotBoughtWords(reason);

    // As the pick's own card says it.
    public static string Why(string reason) =>
        reason == Buyout ? BuyoutWhy
        : reason == LeftItsIndex.Why ? LeftWhy
        : reason == Stopped ? StoppedWhy
        : reason == BuyRanges.Above ? JudgeAccounts.OpenedAbove
        : JudgeAccounts.OpenedBelow;

    // Whether what a card says is that its range did not buy it.
    public static bool OutsideItsRange(string? why) => why is JudgeAccounts.OpenedAbove or JudgeAccounts.OpenedBelow;
}
