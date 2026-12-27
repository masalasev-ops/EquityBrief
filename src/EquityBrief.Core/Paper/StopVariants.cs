using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// A half of a live rule's long test at one way of selling at its stop: the setting and its place, today's own first; what its
// figure is over; its figure, the mean result less the benchmark or a book's points a month; how many sold any part during a day,
// how many ended on a day whose range held both what sells at a loss and the take-profit, and how many held a session read as calm
// because the store holds no VIX close for the one before it.
public sealed record StopLevel(int Place, StopSetting Setting, int Counted, double? Edge, int InTheDay, int HeldBoth, int ReadAsCalm);

// A half walked at every setting, with the trades its walk left out because the accounts would refuse them, none for a book; the
// picks whose plan did not walk again as the test walked it; the half's sessions following one the store holds no VIX close for;
// and its picks, or a book's holdings over every setting, with no beta read for their night, each walked as no high-beta stock.
public sealed record StopHalfTest(IReadOnlyList<StopLevel> Settings, int? LeftOut, int Unread, int CalmSessions, int NoBeta)
{
    public StopLevel? At(StopSetting setting) => Settings.FirstOrDefault(level => level.Setting == setting);
}

// A paper version's two records over the nights from its start, its own trades and its account's, each once ended.
public sealed record StopPaperRecord(string Kind, StopSetting Setting, DateOnly Starts, IReadOnlyList<PromotionTrade> Own, IReadOnlyList<PromotionTrade> Account);

// What the standing entry draws of one account's stops: its long test's two halves, its one half since its first night for the AI
// stock picker, whose picks hold no long history, and its paper versions.
public sealed record StopAccount(string Index, string Account, StopHalfTest? Long, StopHalfTest? Recent, IReadOnlyList<StopPaperRecord> Paper)
{
    public bool IsPicker => Account == StopVariants.Picker;

    // The run of the sums that worked its long test, none where none did.
    public string? Run { get; init; }

    public StopPaperRecord? PaperOf(string kind) => Paper.FirstOrDefault(one => one.Kind == kind);
}

// The words and keys of the versions selling at a stop or a trailing price another way than their accounts do, and the setting a
// version takes from the long test.
// see: A rule's earlier half chooses its stop among the settings other than today's, and one with no earlier half takes its index's rules' best together
public static class StopVariants
{
    public const string Picker = TakeProfitVariants.Picker;

    // The stop during the day with nothing else changed, and the setting the earlier half chose.
    public const string Stop = "stop";

    public const string Chosen = "chosen";

    public static IReadOnlyList<string> Kinds { get; } = [Stop, Chosen];

    // The two sides a version's trades are stored under, its own and its account's.
    public const string Own = "version";

    public const string AsItsAccount = "account";

    // Whether an earlier half may choose a setting: one other than today's that holds a figure; never the stop sold at the next
    // open after a book's close, which measures what selling at that same close is worth; and never the widened trail over a half
    // holding a trade with a session it could not read the VIX for.
    static bool MayChoose(StopLevel level) =>
        !level.Setting.IsToday && level.Setting.Selling != StopSelling.NextOpen && level.Edge is not null
        && (level.Setting.Trail?.Width != TrailWidth.Widened || level.ReadAsCalm == 0);

    // The setting a half ranks best, the first of two that tie; none where it holds none to choose from.
    public static StopSetting? BestOf(StopHalfTest? half) =>
        half?.Settings.Where(MayChoose).OrderByDescending(level => level.Edge).ThenBy(level => level.Place).FirstOrDefault()?.Setting;

    // The setting several halves rank best together: the least mean place over the settings every one of them may choose.
    public static StopSetting? BestTogether(IReadOnlyList<StopHalfTest> halves)
    {
        StopHalfTest[] read = [.. halves.Where(half => half.Settings.Any(MayChoose))];

        if (read.Length == 0)
        {
            return null;
        }

        StopSetting[] common = [.. StopSettings.Of(book: false).Where(setting => read.All(half => half.At(setting) is { } level && MayChoose(level)))];

        double PlaceIn(StopHalfTest half, StopSetting setting) =>
            common.Count(other => half.At(other)!.Edge > half.At(setting)!.Edge);

        return common.Select((setting, at) => (setting, at)).OrderBy(one => read.Average(half => PlaceIn(half, one.setting))).ThenBy(one => one.at).Select(one => one.setting).FirstOrDefault();
    }

    // The setting an account's own earlier half chose; none for the AI stock picker, which holds none, for an account whose earlier
    // half was not walked and for one whose earlier half holds no setting it may choose.
    public static StopSetting? OwnChoice(StopAccount account) => account.IsPicker ? null : BestOf(account.Long);

    // The setting an account's version takes: its own earlier half's, or where that chose none the one its index's rules' earlier
    // halves rank best together.
    public static StopSetting? ChosenFor(IReadOnlyList<StopAccount> accounts, string index, string account) =>
        accounts.FirstOrDefault(one => one.Index == index && one.Account == account) is { } held && OwnChoice(held) is { } own
            ? own
            : BestTogether([.. accounts.Where(one => one.Index == index && !one.IsPicker).Select(one => one.Long).OfType<StopHalfTest>()]);
}
