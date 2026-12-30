namespace EquityBrief.Core.Candidates;

// Why a revision of a live rule was made: the evaluator its registrations run on, the revision's first session, one plain
// sentence, and where the sentence came from, a decision by its name, a PROGRESS entry by its heading or a loop approval by
// its month, index and change.
// see: A revision's reason is a committed line citing the decision, entry or approval it came from
public sealed record RevisionReason(string Evaluator, DateOnly From, string Why, string Source);

public static class RevisionReasons
{
    // What a revision with no line reads, which the sums store and the sweep fails on.
    public const string NoReason = "No reason recorded";

    // A decision's source as a line names it.
    public static string Decision(string name) => "the decision \"" + name + "\"";

    // A PROGRESS entry's source as a line names it.
    public static string Entry(string heading) => "the entry \"" + heading + "\"";

    // A loop approval's source as a line names it: the change in the run's own words, its index and the run's month.
    public static string Approval(string change, string index, string month) =>
        "the monthly run's approval of \"" + change + "\" on the " + index + ", " + month;

    const string SwingVersionTwo =
        "Version 2 of the swing filter lowers the market floor to 45% before the list's first live night, and nothing else moves";
    const string TradeGate =
        "The swing filter's trade gate reads section 10's plan for the swing trade, and the plan at the nearest bands is the variant in the reward to risk variant's place";
    const string PullbacksAlone =
        "The swing filter reads pullbacks alone, and a breakout returns only as a registered candidate built from its measured record";
    const string PullbackBase =
        "The pullback freezes at the base with its reward-to-risk floor raised to 2, and the ideas' run waits until phase 13 is finished";
    const string AnalystsRevisions =
        "The pullback's sector leaders' rule is retired and the analysts' revisions variant registered in its place";
    const string FiledState =
        "The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records";
    const string NewFamilies =
        "The new families freeze at their sweeps' proposals, the breakout's provisional setting and the drift's wider stop registered beside them as variants";
    const string MarketSwitches =
        "The breakout and the earnings drift each register a variant listing only on nights its market switch is open, each family registered again whole and its records replayed";
    const string Heavyweights =
        "The sector heavyweights freeze at their sweep's proposal, the proposal's three passing neighbours registered beside them as variants";
    const string IndexFreezes =
        "The S&P 400's and 600's families freeze at the settings their own sweeps would run, the S&P 400 drift at the setting the operator ruled and business first on the pullback's base";
    const string DipFrozen =
        "Each index's dip is frozen at the setting its sweep would run with the neighbours meeting the floors and the market variant as versions";
    const string QualityFrozen =
        "Each index's quality rule is frozen at its starting setting on the operator's word, with its one-step neighbours as versions";
    const string QualityIndexes =
        "The S&P 400's and 600's quality rules are frozen at their starting settings on the operator's answer, as the S&P 500's was";
    const string FundamentalsFrozen =
        "Each index's Fundamentals rule is frozen on the operator's answers of 2026-10-28 with its one-step neighbours as versions";
    const string NoFlag =
        "The Fundamentals family's live rule on the S&P 400 and 600 asks no flag, the flagged rule standing beside it as a version";
    const string PlanRestart =
        "At phase 23's restart each price family's live rule takes the plan its long test recommends where it beats today's plan from 2019 above the ruled benchmark, today's plan kept beside it as a variant";
    const string TakeProfit =
        "Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at";
    const string Withdrawn =
        "An approval the operator withdraws is drawn as withdrawn on their word and undone by the next restart's remedy";
    const string Ranged =
        "Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone";
    const string BoughtInFull =
        "Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use";
    const string NextOpen =
        "Fundamentals sells at the next open after the close that decides it";
    const string PinsMove =
        "21.4 - the one move of the pins: the exit menu's two new exits, the hooks' three forms read by the swing families, the dip and the two book families, the catalogue's five readings, the two book families' setups in the ledger and business first out of the night, one remedy registering every moved rule again";
    const string SecondRestart =
        "23.10 - the second restart: the parts tabled for phase 24, each rule taking profit in the shape its test chose, each book trading its own exit, and the rule freeze";

    const string FirstSweep = "Its first live settings, the setting its own sweep proposed.";
    const string FirstIndex = "Its first live settings, the setting its index's own sweep would run.";
    const string Plan = "It trades the plan its long test recommends, which beat the plan it traded before from 2019.";
    const string Profit = "It takes profit in the shape its test chose on the early years.";
    const string ProfitAndPlan =
        "It takes profit in the shape its test chose on the early years, its plan registered again with it at the second restart.";
    const string FirstPlan =
        "It trades a plan for the first time, the one its test chose, taking profit in the shape that test chose on the early years.";
    const string SellRenamed =
        "Its exit dial was renamed sell when the dip began reading the hooks, whose own exit shared the name; its setting did not move.";
    const string OwnExit = "Each book trades its own exit, the stop and take-profit its long test chose, from the second restart.";
    const string BuysRanged = "Each live book buys in a range from its night's close, on the operator's ruling lifting the freeze for this change alone.";
    const string FlagOff = "Its live rule asks no flag, the flagged rule kept beside it as a version.";
    const string InFull = "It buys every pick at the next open, inside a price range, and no longer waits for a lower price, on the operator's word.";

    const string SellsNextOpen = "It sells at the next open and no longer at the close that decides it, a price no one can still trade at, on the operator's word.";

    static DateOnly On(int year, int month, int day) => new(year, month, day);

    // Every revision of every live rule on the three indexes, by evaluator and first session.
    public static IReadOnlyList<RevisionReason> All { get; } =
    [
        new("swing-filter", On(2026, 9, 25),
            "Its first live settings, version 2 lowering the market floor to 45% before the list's first live night.",
            Decision(SwingVersionTwo)),
        new("swing-filter", On(2026, 9, 28),
            "Its trade gate reads the plan for the swing trade, the plan at the nearest bands moving to a variant.",
            Decision(TradeGate)),
        new("swing-filter", On(2026, 9, 30),
            "It reads pullbacks alone, so the breakout's volume and tightness settings were taken off.",
            Decision(PullbacksAlone)),
        new("swing-filter", On(2026, 10, 2),
            "The pullback froze at its base with its reward-to-risk floor raised to 2, the ideas' dials added switched off.",
            Decision(PullbackBase)),
        new("swing-filter", On(2026, 10, 5),
            "The analysts' revisions variant replaced the sector leaders, its dial added switched off on the live rule.",
            Decision(AnalystsRevisions)),
        new("swing-filter", On(2026, 10, 30),
            "The version leaving off a deteriorating business reads the SEC's facts as first filed, its dial added switched off on the live rule.",
            Decision(FiledState)),
        new("swing-filter", On(2026, 11, 16), FirstPlan, Entry(SecondRestart)),

        new("breakout", On(2026, 10, 2), FirstSweep, Decision(NewFamilies)),
        new("breakout", On(2026, 10, 5),
            "The family was registered again whole to add its market switch variant, the live rule's switch left off.",
            Decision(MarketSwitches)),
        new("breakout", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("breakout", On(2026, 11, 16), Profit, Decision(TakeProfit)),
        new("drift", On(2026, 10, 2), FirstSweep, Decision(NewFamilies)),
        new("drift", On(2026, 10, 5),
            "The family was registered again whole to add its market switch variant, the live rule's switch left off.",
            Decision(MarketSwitches)),
        new("drift", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("drift", On(2026, 11, 16), Profit, Decision(TakeProfit)),
        new("dip-500", On(2026, 10, 26), FirstIndex, Decision(DipFrozen)),
        new("dip-500", On(2026, 10, 30), SellRenamed, Entry(PinsMove)),
        new("dip-500", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("dip-500", On(2026, 11, 16), Profit, Decision(TakeProfit)),
        new("heavyweight", On(2026, 10, 5), FirstSweep, Decision(Heavyweights)),
        new("heavyweight", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("heavyweight", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("quality-500", On(2026, 10, 26),
            "Its first live settings, its starting setting on the operator's word.",
            Decision(QualityFrozen)),
        new("quality-500", On(2026, 11, 10),
            "The monthly run's change ordering its list by the learned score was applied, an approval the operator later said they had not given.",
            Approval("the learned score, ordering the list", "S&P 500", "November 2026")),
        new("quality-500", On(2026, 11, 16),
            "The learned score's order was taken off at the second restart, the approval withdrawn on the operator's word, and the book trades its own exit from then.",
            Decision(Withdrawn)),
        new("quality-500", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("improving-500", On(2026, 10, 29),
            "Its first live settings, on the operator's answers.",
            Decision(FundamentalsFrozen)),
        new("improving-500", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("improving-500", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("improving-500", Paper.NextOpenSales.From, SellsNextOpen, Decision(NextOpen)),

        new("pullback-400", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("pullback-400", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("pullback-400", On(2026, 11, 16), ProfitAndPlan, Entry(SecondRestart)),
        new("breakout-400", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("breakout-400", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("breakout-400", On(2026, 11, 16), Profit, Decision(TakeProfit)),
        new("drift-400", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("drift-400", On(2026, 10, 21),
            "It was frozen again at the setting the operator ruled, entering on the first pullback.",
            Decision(IndexFreezes)),
        new("drift-400", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("drift-400", On(2026, 11, 16), ProfitAndPlan, Entry(SecondRestart)),
        new("drift-400", On(2026, 12, 28), InFull, Decision(BoughtInFull)),
        new("dip-400", On(2026, 10, 26), FirstIndex, Decision(DipFrozen)),
        new("dip-400", On(2026, 10, 30), SellRenamed, Entry(PinsMove)),
        new("dip-400", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("dip-400", On(2026, 11, 16), Profit, Decision(TakeProfit)),
        new("heavyweight-400", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("heavyweight-400", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("heavyweight-400", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("quality-400", On(2026, 10, 26),
            "Its first live settings, its starting setting on the operator's answer.",
            Decision(QualityIndexes)),
        new("quality-400", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("quality-400", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("improving-400", On(2026, 10, 29),
            "Its first live settings, on the operator's answers.",
            Decision(FundamentalsFrozen)),
        new("improving-400", On(2026, 11, 2), FlagOff, Decision(NoFlag)),
        new("improving-400", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("improving-400", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("improving-400", Paper.NextOpenSales.From, SellsNextOpen, Decision(NextOpen)),

        new("pullback-600", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("pullback-600", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("pullback-600", On(2026, 11, 16), ProfitAndPlan, Entry(SecondRestart)),
        new("breakout-600", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("breakout-600", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("breakout-600", On(2026, 11, 16), Profit, Decision(TakeProfit)),
        new("drift-600", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("drift-600", On(2026, 11, 16), FirstPlan, Entry(SecondRestart)),
        new("drift-600", On(2026, 12, 28), InFull, Decision(BoughtInFull)),
        new("dip-600", On(2026, 10, 26), FirstIndex, Decision(DipFrozen)),
        new("dip-600", On(2026, 10, 30), SellRenamed, Entry(PinsMove)),
        new("dip-600", On(2026, 11, 10), Plan, Decision(PlanRestart)),
        new("dip-600", On(2026, 11, 16), Profit, Decision(TakeProfit)),
        new("heavyweight-600", On(2026, 10, 20), FirstIndex, Decision(IndexFreezes)),
        new("heavyweight-600", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("heavyweight-600", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("quality-600", On(2026, 10, 26),
            "Its first live settings, its starting setting on the operator's answer.",
            Decision(QualityIndexes)),
        new("quality-600", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("quality-600", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("improving-600", On(2026, 10, 29),
            "Its first live settings, on the operator's answers.",
            Decision(FundamentalsFrozen)),
        new("improving-600", On(2026, 11, 2), FlagOff, Decision(NoFlag)),
        new("improving-600", On(2026, 11, 16), OwnExit, Entry(SecondRestart)),
        new("improving-600", On(2026, 12, 1), BuysRanged, Decision(Ranged)),
        new("improving-600", Paper.NextOpenSales.From, SellsNextOpen, Decision(NextOpen)),
    ];

    // A revision's line, none where the list holds none for it.
    public static RevisionReason? Of(string evaluator, DateOnly from) =>
        All.FirstOrDefault(line => line.Evaluator == evaluator && line.From == from);

    // Why a revision was made: its line, or for one stating the settings an earlier one ran, that it went back to them. A change is
    // undone on the operator's word at any time, so no line can be committed ahead of it.
    public static RevisionReason? Of(string evaluator, RuleRevision revision, IReadOnlyList<RuleRevision> revisions, IReadOnlyList<RevisionReason>? lines = null) =>
        (lines ?? All).FirstOrDefault(line => line.Evaluator == evaluator && line.From == revision.From)
        ?? (revision.Code is null && revisions.LastOrDefault(one => one.Number < revision.Number && RuleRevisions.Changed(one.Settings, revision.Settings).Count == 0) is { } earlier
            ? new RevisionReason(evaluator, revision.From, FormattableString.Invariant($"It went back to the settings of revision {earlier.Number}, on the operator's word."), Decision(BoughtInFull))
            : null);
}
