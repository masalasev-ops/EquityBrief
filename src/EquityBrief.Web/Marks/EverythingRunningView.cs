using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// One shared account: its index and what it made, none before it opens.
public sealed record RunningShared(string Index, PaperStatement? Account);

// The page of everything running: each strategy with the AI stock picker after them, the shared accounts and what waits for the operator's
// yes. The accounts are read for the one picked alone, and every count is of the whole.
// see: Everything running lists each test as what its rule does and what the test does instead
public sealed record EverythingRunningView(DateOnly? Night, string Picked, IReadOnlyList<RunningStrategy> Strategies, IReadOnlyList<RunningShared> Shared, IReadOnlyList<WaitingTest> Waiting)
{
    // The two choices that are no strategy.
    public const string TheShared = "shared";

    public const string TheWaiting = "waiting";

    public int Accounts => Strategies.Sum(strategy => strategy.Rules.Count);

    public int Tests => Strategies.Sum(strategy => strategy.Tests);

    // What else could become a test and waits for the operator's yes.
    public IReadOnlyList<WaitingIdea> Ideas { get; init; } = [];

    public int Waits => Waiting.Count + Ideas.Count;

    public int OnPaper => Accounts + Shared.Count + Tests + Waits;

    // What a page's address may pick, the first where it names none of them; what waits only while something does, since its choice goes
    // with the last of it.
    public static string Pick(string? asked, IReadOnlyList<RunningStrategy> strategies, int waits) =>
        asked is TheShared || (asked is TheWaiting && waits > 0) || strategies.Any(one => one.Strategy == asked) ? asked! : strategies.Count > 0 ? strategies[0].Strategy : TheShared;
}
