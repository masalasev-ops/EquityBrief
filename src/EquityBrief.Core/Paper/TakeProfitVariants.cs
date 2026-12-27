using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// A half of a live rule's long test at one take-profit level, as the newest sums run stored it: the level's place, the one its
// rule trades first; the multiple of the risk it stands at, none where its plan's levels are fixed or name none; what it is over;
// its figure selling after a close, which the rule's own level alone holds, and selling during the day; how many sold any part
// during a day and how many ended on a day whose range held both the stop and the take-profit; how many trades the walk left out
// because the accounts would refuse them, none for a book; and how many picks did not walk again.
public sealed record TakeProfitLevel(int Level, double? Multiple, int Counted, double? Close, double? Day, int InTheDay, int HeldBoth, int? LeftOut, int Unread);

// A paper variant's two records over the nights from its start: its trades selling during the day, and its live account's selling
// after a close, each once ended.
public sealed record TakeProfitPaperRecord(DateOnly Starts, IReadOnlyList<PromotionTrade> Day, IReadOnlyList<PromotionTrade> Close, int InTheDay, int HeldBoth);

// What the standing entry draws of one account on one index: the two halves of its long test, none for the AI stock picker, whose
// picks began after the long history's years, and its paper records, none before its variant was entered.
public sealed record TakeProfitAccount(string Index, string Account, IReadOnlyList<TakeProfitLevel> Long, IReadOnlyList<TakeProfitLevel> Recent, TakeProfitPaperRecord? Paper)
{
    public bool IsPicker => Account == TakeProfitVariants.Picker;

    // The run of the sums that worked its long test, none where none did.
    public string? Run { get; init; }

    // The level that tests best selling during the day over a half, the rule's own where none beats it.
    public static TakeProfitLevel? Best(IReadOnlyList<TakeProfitLevel> half) =>
        half.Where(level => level.Day is not null).OrderByDescending(level => level.Day).ThenBy(level => level.Level).FirstOrDefault();
}

// The operator's newest word on selling during the day, and when it was pressed.
public sealed record TakeProfitWord(bool DuringTheDay, DateTimeOffset At);

// The words and keys of the variants selling at the take-profit during the day.
// see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
public static class TakeProfitVariants
{
    public const string Label = "Sells at the take-profit during the day";

    // The AI stock picker's account, beside each live rule's family.
    public const string Picker = "picker";

    // The two sides a variant's trades are stored under.
    public const string DuringTheDay = "day";

    public const string AfterAClose = "close";
}
