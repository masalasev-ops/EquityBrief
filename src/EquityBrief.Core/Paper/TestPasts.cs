using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// A new test as it would be registered: the index and the strategy it runs on, its rule as the register holds it, and the settings of
// the test and of its rule, each as the register writes them.
public sealed record NewTest(string Index, string Family, RegisterRow Live, string Settings)
{
    public string RuleSettings { get; } = CandidateEvaluator.Write(CandidateEvaluator.Read(Live.Parameters));

    public static NewTest Of(string index, string family, CandidateRow live, IReadOnlyDictionary<string, double> settings) =>
        new(index, family, new RegisterRow(live.Id, live.Candidate, live.Candidate, string.Empty, live.Evaluator, live.Parameters, live.EvaluatorVersion, live.Event, live.Retires, live.RegisteredAt, live.Evidence), CandidateEvaluator.Write(settings));
}

// A new test's result on past prices over one span of years: the first session and the last, the runs of its rule's account and of its
// own over them with how many trades each bought in the middle, how many of the runs the test ended ahead of its rule in, and what its
// index's fund became over the same days.
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public sealed record TestPastHalf(string Half, DateOnly From, DateOnly To, SharedRuns Rule, int RuleTrades, SharedRuns Test, int TestTrades, int Ahead, decimal FundEnd);

// One such result as the store holds it: the rule it was worked beside and the settings of both.
public sealed record TestPastRow(string Evaluator, string Index, string Family, string Settings, string RuleSettings, DateTimeOffset WorkedAt, TestPastHalf Result)
{
    // Whether it is the result of a test beside its rule's settings as they are now. One worked beside earlier settings says nothing of
    // how the test does beside the rule that runs.
    public bool Is(NewTest test) =>
        Evaluator == test.Live.Evaluator && Index == test.Index && Family == test.Family && Settings == test.Settings && RuleSettings == test.RuleSettings;
}

public static class TestPasts
{
    public const string NotWorked = "it has no result on past prices beside its rule as it runs now, so work it first with test-past";

    // Whether the store holds the result of a test beside its rule's settings as they are now.
    public static bool Holds(IReadOnlyList<TestPastRow> stored, string evaluator, string settings, string ruleSettings) =>
        CandidateEvaluator.Write(CandidateEvaluator.Read(ruleSettings)) is var rule
        && stored.Any(row => row.Evaluator == evaluator && row.Settings == settings && row.RuleSettings == rule);

    // A test's result, each span of years once, the newest worked where it was worked twice; none where it was never worked beside its
    // rule's settings as they are now.
    public static IReadOnlyList<TestPastHalf> Of(IReadOnlyList<TestPastRow> stored, NewTest test) =>
    [
        .. stored.Where(row => row.Is(test))
            .GroupBy(row => row.Result.Half, StringComparer.Ordinal)
            .Select(group => group.OrderBy(row => row.WorkedAt).Last().Result)
            .OrderBy(half => half.From),
    ];
}
