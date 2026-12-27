namespace EquityBrief.Core.Loop;

// A tester run as the Loop page reads it: its run, the month it is for, its index, the newest session it read, when it
// started and how many folds it tested.
public sealed record LoopRunRow(string RunId, string Month, string Index, DateOnly Through, string StartedAt, int Folds);

// From 23.2 one verdict across the three indices as the pooled step stored it: its run and month, its family, the kind it
// reads, the family's own rules or a kind of change, the indices and the rules it summed, its unit and units, its blocks,
// its adjusted p-value, the gate's and the screens' parts, whether it passed, the year it was judged from and the index
// that carried a pass.
public sealed record LoopPooledRow(
    string RunId,
    string Month,
    string Family,
    string Kind,
    IReadOnlyList<string> Indices,
    IReadOnlyList<string> Rules,
    string Unit,
    int Units,
    int Blocks,
    double? Adjusted,
    bool Gate,
    bool Stable,
    int Counted,
    int Better,
    double? Trimmed,
    bool Counts,
    bool Passed,
    int? JudgedFrom,
    string? CarriedBy)
{
    public bool Own => Kind == PooledJudge.Own;
}

// A proposal as the run stored it: its family and name, the change in words or none, the rule today in words, its unit
// and units, its blocks, its adjusted p-value and whether it is at or under the bar, the stability screen's counted and
// better years and whether it passed, the paired total with the largest left out, whether its units are enough, the
// smallest difference a unit the gate detects four times in five, the folds choosing within a step, and whether it
// passed the tester.
public sealed record LoopProposalRow(
    string Family,
    string Proposal,
    string? Words,
    string Current,
    string Unit,
    int Units,
    int Blocks,
    double? Adjusted,
    bool Gate,
    bool Stable,
    int Counted,
    int Better,
    double? Trimmed,
    bool Counts,
    double? Detectable,
    int StableFolds,
    bool Passed,
    string? Finding = null,
    string? Change = null)
{
    // How many trades the rule's walk and the change's left out because the paper accounts would refuse them, none on a test
    // stored before the tester read the accounts' gates.
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    public LeftOutCounts? LeftOut { get; init; }

    // Whether its test stands on no page: the change is drawn, and nothing of how it did.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public bool TestLeftOut { get; private init; }

    public static LoopProposalRow Unread(string family, string proposal, string? words, string current, string unit, string change) =>
        new(family, proposal, words, current, unit, 0, 0, null, false, false, 0, 0, null, false, null, 0, false, null, change) { TestLeftOut = true };
}

// A change an earlier month's run passed whose test stands on no page: the month, the run and the change.
public sealed record PutBeforeRow(string Month, string Run, LoopProposalRow Change)
{
    // The change as a variant's registered parameters are matched to it, with no figure of its test.
    public LoopPass Pass(string index) => new(index, Change.Family, Run, Change.Proposal, Change.Words, 0, 0, null, LoopPass.HooksOf(Change.Change));
}

// The operator's word on a proposal or on a restore as the read surface stored it, with what the apply step did with it
// once it answered: the run, family and proposal, approved or declined, the reason given, when, the apply's outcome, its
// words and when, none until it answers, and the blocks the proposal was tested over and its change.
public sealed record LoopDecisionRow(string Run, string Family, string Proposal, string Decision, string? Reason, string DecidedAt, string? Outcome, string? Words, string? AppliedAt, int? Blocks, string? Change = null)
{
    // From the second 23.10 correction of 2026-11-13 the operator's withdrawal of an approval, none where it stands.
    public LoopDecisions.Withdrawal? Withdrawal { get; init; }
}

// A setting an approval stored for a family on an index, a row a change: its id, family, words, when it was set and the
// run and proposal it came from.
public sealed record LoopSettingRow(long Id, string Family, string Words, string SetAt, string Run, string Proposal);

// One period the live alarm read of a family's live rule: its first day, its units, their mean edge, the low it was read
// against, whether it counted, stood under the low, the run of counted periods under it, whether the rule was flagged on
// it, and the tester run whose reference it read.
public sealed record LoopAlarmRow(string Family, DateOnly Period, int Units, double? Edge, double? Low, bool Counted, bool Under, int Streak, bool Flagged, string Reference);

// One figure the autopsy stated of a family's finished trades in a run: the family, the figure, its value, the trades
// it was read over and its words.
public sealed record LoopFindingRow(string Family, string Figure, double? Value, int Trades, string Words);

// One reading's spread over a family's finished listings in a run: the listings holding it, the winners and the losers
// among them, each side's median and the mean edge of each tenth in the reading's order.
public sealed record LoopReadingRow(string Family, string Reading, int Units, int Winners, int Losers, double? WinnersMedian, double? LosersMedian, IReadOnlyList<double?> Deciles);

// A family's learned score as a run stored it, the one fitted on all finished data: the setups ended before the session
// it was cut at, how many it was fitted over, its hash and its weight in words.
public sealed record LoopModelRow(string Family, DateOnly LearnedBefore, int Setups, string Hash, string Words);

// A card's rank under its index's learned score as the night stored it, none until the score passed on the index.
public sealed record LoopRankRow(string Family, string Ticker, int? Rank);

// A proposal's test year as the run stored it: the setting the fold's learning years chose or none, and each side's
// units and total edge after costs.
public sealed record LoopTestRow(
    string Family,
    string Proposal,
    int Year,
    bool Complete,
    string? Chosen,
    int CurrentUnits,
    int ProposedUnits,
    double CurrentTotal,
    double ProposedTotal);
