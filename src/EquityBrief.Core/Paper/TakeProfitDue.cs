using System.Globalization;

namespace EquityBrief.Core.Paper;

// Selling at the take-profit during the day is decided by the operator at the monthly run they set, and the pages bring it
// to them: a trade whose day's high reached its take-profit while its account held on says what a sell order at a broker
// would have done; the case for promotion carries the decision as a standing entry, and the Improvement loop's page opens
// with it; and Home names it from two weeks before the run until the operator decides.
// see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
public static class TakeProfitDue
{
    // The monthly run the decision is due at, and the first day Home names it.
    public static DateOnly DecidedAt { get; } = new(2027, 2, 6);

    public static DateOnly HomeFrom { get; } = new(2027, 1, 23);

    public const string Title = "Due at the run of 6 Feb 2027: every account sells at the take-profit during the day, like a broker order";

    public const string HomeLine = "A decision is due at the run of 6 Feb: selling at the take-profit during the day.";

    // What a column of the entry says while the long test and the paper variants selling during the day are still to come.
    public const string NotTested = "Not tested yet.";

    public const string NotTrading = "Not trading yet.";

    // What the AI stock picker's long test cell says, its picks having no long history to walk.
    public const string NoLongTest = "No long test: its picks begin in November 2026.";

    // Before the run the press is refused, and from it the operator's word is written; no account changes on the press itself,
    // since the live accounts sell by the code the night is built from.
    public const string Refused = "Nothing was decided: the run of 6 Feb 2027 decides it, so no press counts before that day.";

    public const string Chosen = "Your word is stored: every account sells at the take-profit during the day. The accounts change with the build made on it, and until then they sell after a close as today.";

    public const string KeptAsItIs = "Your word is stored: every account keeps selling after a close.";

    // Whether a press of the entry's control counts on a day.
    public static bool CanDecide(DateOnly day) => day >= DecidedAt;

    // Whether Home names the decision on a day: from two weeks before the run, while it is not decided.
    public static bool OnHome(DateOnly day, bool decided) => !decided && day >= HomeFrom;

    // The newest session from the buy whose high reached the take-profit while its close stood under it, so the account held
    // on; none where no session did.
    public static DateOnly? NewestReached(IEnumerable<(DateOnly Session, decimal High, decimal Close)> bars, DateOnly bought, decimal target)
    {
        DateOnly? newest = null;

        foreach (var (session, high, close) in bars)
        {
            if (session >= bought && high >= target && close < target && (newest is null || session > newest))
            {
                newest = session;
            }
        }

        return newest;
    }

    // What a sell order at a broker would have done on that session, and why the account still holds.
    public static string BrokerWords(decimal target, DateOnly day) =>
        string.Create(CultureInfo.InvariantCulture, $"At a broker, a sell order at ${OrderChanges.Price(target)} would have filled on {day:d MMM yyyy}. This paper account sells only after a close at or above it, so it still holds.");
}
