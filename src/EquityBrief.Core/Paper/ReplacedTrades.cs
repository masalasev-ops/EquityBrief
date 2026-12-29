using EquityBrief.Core.Bars;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.Paper;

// What is closed of the settings a strategy has replaced: every trade one of them still holds, sold at the first open after it was
// replaced, and every order one still waits with, cancelled. Each row keeps all it held and gains its end in the words below, which
// nothing reads as its rule's own sale.
// see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
public static class ReplacedTrades
{
    // Why such a trade ended, as its row stores it, and as a sentence says it after the sale's price.
    public const string Closed = "closed " + Why;

    public const string Why = "because its version was replaced";

    // The first session any is closed at the open of. The trades and orders of every version replaced before it are closed on it.
    // see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
    public static DateOnly ClosesFrom { get; } = new(2026, 12, 28);

    // The night's step that closes them, by its name on the run log, and how it ends where it closed some. What it closed is of the
    // replaced settings alone, so no page draws that row, and a night it could not close them is drawn as any step's failure is.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public const string Step = "replaced-closing";

    public const string StepDone = "ok";

    public static bool Is(string? ended) => string.Equals(ended, Closed, StringComparison.Ordinal);

    // The settings that took the place of the ones a row was listed under, none where those run still and where no rule of the strategy
    // stands. A row of the version that ran on beside them is one of its own whatever night listed it.
    public static RunningSetting? ReplacedBy(IReadOnlyList<RunningSetting> running, string index, string family, string owner, DateOnly listed) =>
        running.FirstOrDefault(one => string.Equals(one.Index, index, StringComparison.Ordinal) && RunningSettings.FamiliesOf(one.Strategy).Contains(family, StringComparer.Ordinal)) is { } now
            && (listed < now.From || string.Equals(owner, now.RanOn?.Candidate, StringComparison.Ordinal))
                ? now
                : null;

    // The session such a row is closed at the open of: the first to open once its version had stopped, which is when the one in its
    // place was registered or its change of code first ran, and for a version that ran on beside it when that one was stopped. None
    // while it runs on still.
    public static DateOnly? ClosesOn(RunningSetting now, string owner, DateOnly listed, DateOnly? from = null)
    {
        var stopped = now.RanOn is { } ran && ran.Listed(owner, listed) ? ran.Stopped : now.Began;

        return stopped is { } at ? Later(from ?? ClosesFrom, NextOpen(at)) : null;
    }

    // The session the market next opens for after an instant.
    public static DateOnly NextOpen(DateTimeOffset at)
    {
        var there = TimeZoneInfo.ConvertTime(at, SessionZones.ResolveSessionZone(SessionZones.UnitedStates)).DateTime;
        var day = DateOnly.FromDateTime(there).AddDays(TimeOnly.FromDateTime(there) < RegularSession.Opens ? 0 : 1);

        while (day >= ExchangeClosures.CoveredFrom && day < ExchangeClosures.CoveredThrough && !ExchangeClosures.IsSession(day))
        {
            day = day.AddDays(1);
        }

        return day;
    }

    static DateOnly Later(DateOnly one, DateOnly other) => one > other ? one : other;
}
