using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// One shared account: its index and what it made, none before it opens.
public sealed record RunningShared(string Index, PaperStatement? Account);

// The page of everything running: each strategy with the AI stock picker after them, the shared accounts and the tests waiting for a
// place. The accounts are read for the one picked alone, and every count is of the whole.
// see: Everything running lists each test as what its rule does and what the test does instead
public sealed record EverythingRunningView(DateOnly? Night, string Picked, IReadOnlyList<RunningStrategy> Strategies, IReadOnlyList<RunningShared> Shared, IReadOnlyList<WaitingTest> Waiting)
{
    // The two choices that are no strategy.
    public const string TheShared = "shared";

    public const string TheWaiting = "waiting";

    public int Accounts => Strategies.Sum(strategy => strategy.Rules.Count);

    public int Tests => Strategies.Sum(strategy => strategy.Tests);

    public int OnPaper => Accounts + Shared.Count + Tests + Waiting.Count;

    // What a page's address may pick, the first where it names none of them.
    public static string Pick(string? asked, IReadOnlyList<RunningStrategy> strategies) =>
        asked is TheShared or TheWaiting || strategies.Any(one => one.Strategy == asked) ? asked! : strategies.Count > 0 ? strategies[0].Strategy : TheShared;
}
