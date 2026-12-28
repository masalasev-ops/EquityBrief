using System.Globalization;

namespace EquityBrief.Core.Loop;

// What a change needs from the operator today: its state, the one line its card opens on, and whether the line ends at the place
// the word is given.
public sealed record ChangeNeed(string State, string Words)
{
    public bool Asks => State == ChangeNeeds.Word;
}

// One monthly run's test of a change, with the years it was tested over.
public sealed record ChangeTest(LoopRunRow Run, LoopProposalRow Proposal, IReadOnlyList<LoopTestRow> Years);

// What each change on the Improvement loop needs from the operator, read from its newest run's verdict, whether every change of a
// strategy is refused and the word given on it.
// see: Each change on the Improvement loop says first whether anything is needed from the operator, and draws its newest run first
public static class ChangeNeeds
{
    public const string OnPaper = "paper";

    public const string Passed = "passed";

    public const string Word = "word";

    public const string Settled = "settled";

    public const string NeedsYourWord = "Needs your word";

    // A change running on paper beside today's rule: its newest run's pass waits for the page a strategy is changed from while every
    // change is refused and for the operator's word once none is, and one its newest run did not pass waits for the next run.
    // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
    public static ChangeNeed Of(bool passed, DateOnly nextRun, bool refused) =>
        !passed ? new(OnPaper, Again(nextRun) + ".")
        : refused ? new(Passed, "Nothing for you to do yet. It has passed, but " + Candidates.RuleFreezeDates.ChangeRefused + ".")
        : new(Word, NeedsYourWord);

    // How each sentence of an opening line starts, which the sweep's check of a repeated sentence passes over.
    public static IReadOnlyList<string> Openings { get; } =
        ["Nothing for you to do", "It runs on paper beside today's rule and is tested again", "If it passes, it comes to you on the case for a promotion", "It has passed, but a strategy changes only from "];

    static string Again(DateOnly nextRun) =>
        FormattableString.Invariant($"Nothing for you to do. It runs on paper beside today's rule and is tested again at the run of {nextRun.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}. If it passes, it comes to you on the case for a promotion");

    // A word already given on a change that runs on paper no longer, or never did: nothing waits, and why.
    public static ChangeNeed Given(LoopDecisionRow word) => word switch
    {
        { Decision: LoopDecisions.Declined } => Nothing("You declined it, and it changed nothing."),
        { Withdrawal: not null } => Nothing("It was undone, and no run tests it again on paper."),
        { Outcome: LoopDecisions.Applied } => OnTheirWord,
        { Outcome: LoopDecisions.Refused } => Nothing("It could not be applied, and nothing changed."),
        _ => Nothing("It is applied before the next night."),
    };

    // A change applied on the operator's word, put to them by a monthly run or given by itself.
    public static ChangeNeed OnTheirWord => Nothing("It was applied on your word.");

    static ChangeNeed Nothing(string why) => new(Settled, "Nothing for you to do. " + why);

    // The test of a change among a later run's proposals: the proposal holding the same change, and for a learned score, which each
    // run fits again, the one of the same name; none where the run did not test it.
    public static LoopProposalRow? SameIn(IEnumerable<LoopProposalRow> proposals, LoopProposalRow change)
    {
        LoopProposalRow[] own = [.. proposals.Where(one => one.Family == change.Family)];

        return own.FirstOrDefault(one => one.Change is not null && one.Change == change.Change)
            ?? own.FirstOrDefault(one => one.Proposal == change.Proposal && one.Change is not null && Refitted(one));
    }

    static bool Refitted(LoopProposalRow proposal) => proposal.Proposal.StartsWith(RidgeScore.Proposal, StringComparison.Ordinal);
}
