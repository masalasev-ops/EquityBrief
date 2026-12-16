using EquityBrief.Core.Families;

namespace EquityBrief.Core.Cards;

// Which kind an ending is, read off the words a trade's ending carries, a rule's own and a monthly book's alike: it took its
// profit, it was stopped, it ran out of time, or its rule sold it another way. A trade whose half sold at its take-profit is
// counted once, by how the rest of it ended. Every count of endings a page draws is made here, so its kinds add up to the
// trades that closed.
// see: One function says which kind every trade's ending is and the kinds a page counts add up to the trades closed
public static class TradeEndings
{
    public const string TookProfit = "profit";

    public const string Stopped = "stopped";

    public const string RanOut = "time";

    public const string AnotherWay = "another";

    public static IReadOnlyList<string> Kinds { get; } = [TookProfit, Stopped, RanOut, AnotherWay];

    // How a book's trade's ending opens, before the reason its book sold it for.
    public const string BookOpening = "sold: ";

    static readonly Dictionary<string, string> ByWords = new(StringComparer.Ordinal)
    {
        [PaperAccount.ReachedTarget] = TookProfit,
        [PaperAccount.OpenedOverTarget] = TookProfit,
        [PaperAccount.TargetReached] = TookProfit,
        [RuleWording.TakeProfit.TookProfit] = TookProfit,
        [PaperAccount.UnderStop] = Stopped,
        [PaperAccount.UnderTrail] = Stopped,
        [PaperAccount.OpenedUnderStop] = Stopped,
        [RuleWording.TakeProfit.UnderItsStop] = Stopped,
        [PaperAccount.TimeLimit] = RanOut,
        [PaperAccount.TimeExit] = RanOut,
        [PaperAccount.TimeRanOut] = RanOut,
        [ImprovingRule.TimeLimit] = RanOut,
    };

    public static string Of(string ending) =>
        ByWords.GetValueOrDefault(ending.StartsWith(BookOpening, StringComparison.Ordinal) ? ending[BookOpening.Length..] : ending) ?? AnotherWay;

    public static int Count(IEnumerable<string> endings, string kind) => endings.Count(ending => Of(ending) == kind);

    // The count of each kind as a rule's page and its closed list say it, the fourth only where there is one: "5 took profit,
    // 3 stopped, 1 ran out of time, 2 sold another way".
    public static string Words(IReadOnlyList<string> endings) =>
        FormattableString.Invariant($"{Count(endings, TookProfit)} took profit, {Count(endings, Stopped)} stopped, {Count(endings, RanOut)} ran out of time{(Count(endings, AnotherWay) is > 0 and var other ? FormattableString.Invariant($", {other} sold another way") : string.Empty)}");
}
