using EquityBrief.Core.Paper;

namespace EquityBrief.Core.Candidates;

// A test stopped: the name it was registered under, the evaluator it ran on, the instant it was stopped, why in the words its page
// says, and whether its own rule stopped it or the operator did.
public sealed record StoppedTest(string Candidate, string Evaluator, DateTimeOffset At, string Why, bool ByItself);

// The tests stopped, read off the register and nowhere else: each is retired on evidence opening with one of the two openings below,
// and stays stopped until the same name is registered again. What it bought is sold at the first open after its stop, as a replaced
// version's is, and every row of it stays stored. Only the older versions page draws it from then on, on whatever night is opened.
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
public static class StoppedTests
{
    public const string ByTheOperator = "test stopped on the operator's word: ";

    public const string ByItsRule = "test stopped by its own rule: ";

    // What a retirement's evidence says of why its test stopped, none where the row stopped no test.
    public static string? WhyOf(string rowsEvent, string? evidence) =>
        !string.Equals(rowsEvent, CandidateFamily.Retired, StringComparison.Ordinal) || evidence is null ? null
        : evidence.StartsWith(ByTheOperator, StringComparison.Ordinal) ? evidence[ByTheOperator.Length..]
        : evidence.StartsWith(ByItsRule, StringComparison.Ordinal) ? evidence[ByItsRule.Length..]
        : null;

    public static bool IsStop(CandidateRow row) => WhyOf(row.Event, row.Evidence) is not null;

    // The tests stopped as of an instant, in the order they were stopped.
    public static IReadOnlyList<StoppedTest> In(IReadOnlyList<CandidateRow> register, DateTimeOffset at) =>
    [
        .. register
            .Where(row => row.RegisteredAt <= at)
            .GroupBy(row => row.Candidate, StringComparer.Ordinal)
            .Select(rows => rows.MaxBy(row => row.Id)!)
            .Where(IsStop)
            .OrderBy(row => row.Id)
            .Select(row => new StoppedTest(row.Candidate, row.Evaluator, row.RegisteredAt, WhyOf(row.Event, row.Evidence)!, row.Evidence!.StartsWith(ByItsRule, StringComparison.Ordinal))),
    ];

    // The session a stopped test's trades are sold at the open of: the first to open after it was stopped.
    public static DateOnly ClosesOn(StoppedTest test) => ReplacedTrades.NextOpen(test.At);
}
