using EquityBrief.Core.Candidates;

namespace EquityBrief.Core.Paper;

// What is closed of the settings a strategy has replaced: every trade one of them still holds, sold at the first open from the day
// they are closed, and every order one still waits with, cancelled. Each row keeps all it held and gains its end in the words below,
// which nothing reads as its rule's own sale.
// see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
public static class ReplacedTrades
{
    // Why such a trade ended, as its row stores it, and as a sentence says it after the sale's price.
    public const string Closed = "closed " + Why;

    public const string Why = "because its version was replaced";

    // The session they are closed at the open of. It is done once: the settings closed are those the register holds replaced when that
    // session's night starts, and the trades of one replaced later finish under the version that bought them.
    // see: Trades open at an approval finish under the revision that bought them
    public static DateOnly ClosesOn { get; } = new(2026, 12, 28);

    // The night's step that closes them, by its name on the run log, and how it ends where it closed some. What it closed is of the
    // replaced settings alone, so no page draws that row, and a night it could not close them is drawn as any step's failure is.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public const string Step = "replaced-closing";

    public const string StepDone = "ok";

    public static bool Is(string? ended) => string.Equals(ended, Closed, StringComparison.Ordinal);

    // The settings that took the place of the ones a row was listed under, none where those run still, where no rule of the strategy
    // stands, and where the row is of the version they replaced, which runs on beside them.
    public static RunningSetting? ReplacedBy(IReadOnlyList<RunningSetting> running, string index, string family, string owner, DateOnly listed) =>
        running.FirstOrDefault(one => string.Equals(one.Index, index, StringComparison.Ordinal) && RunningSettings.FamiliesOf(one.Strategy).Contains(family, StringComparer.Ordinal)) is { } now
            && listed < now.From
            && !RunsOn(now.Beside, owner, listed)
                ? now
                : null;

    // Whether a row is of a version that runs on beside the one that replaced it: under the name it runs on by, or under the name its
    // live rule went by, whose rows since its first session are the ones it was copied from.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    static bool RunsOn(ReplacedRule? beside, string owner, DateOnly listed) =>
        beside is not null
        && (string.Equals(owner, beside.Candidate, StringComparison.Ordinal)
            || (listed >= beside.Since && string.Equals(PromotionSwaps.ReplacedName(owner, beside.Number), beside.Candidate, StringComparison.Ordinal)));
}
