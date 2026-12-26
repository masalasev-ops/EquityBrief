using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, 22.12: phase 22's pair read off the plan and checked against the actual, every row the phase
// added reached once and passing, and each part's count against the rows it landed with where every difference went.
public partial class ArchitectureConformance
{
    // The rows each part of phase 22 landed, in the plan's order, and the rows it took out, none: none at 22.0; 22.1's
    // dip family, its catalogue and matrix rows, its four stores, section 17's row and section 18's four, its card on
    // Tonight and its trades on Past picks; 22.2's grid, its row for a market series missing a session and the Ledger
    // page's dip counts; none at 22.3; 22.4's brief read; none for the correction on the brief read's track; none at
    // 22.5; 22.6's minute and the words at Tonight's foot; none at 22.7; 22.8's scorecard, its catalogue and matrix rows,
    // its store, section 17's numbers, section 18's three and its card on the chart page and the full page; 22.9's quality
    // family, its catalogue and matrix rows, its three stores, section 17's settings, section 18's two, its card on
    // Tonight and its step in section 14; 22.10's grid; and none at 22.11 and 22.12.
    static (string Checkpoint, string[] Added, string[] Taken)[] PhaseTwentyTwoLanded =>
    [
        ("22.0", [], []),
        ("22.1", [.. ComponentAccess.DipRows, .. SchemaColumns.DipStoreRows, .. FixtureExpectations.DipClaims, .. Reading.ReadSurface.DipPageRows], []),
        ("22.2", [.. FixtureExpectations.DipLedgerClaims, .. Reading.ReadSurface.DipLedgerPageRows], []),
        ("22.3", [], []),
        ("22.4", [.. Reading.ReadSurface.BriefRows], []),
        ("22.4 correction", [], []),
        ("22.5", [], []),
        ("22.6", [.. Reading.ReadSurface.TonightRows], []),
        ("22.7", [], []),
        ("22.8", [.. ComponentAccess.ScorerRows, .. SchemaColumns.ScoreStoreRows, .. FixtureExpectations.ScorecardClaims, .. Reading.ReadSurface.FundamentalsRows], []),
        ("22.9", [.. ComponentAccess.QualityRows, .. SchemaColumns.QualityStoreRows, .. FixtureExpectations.QualityClaims, .. Reading.ReadSurface.QualityPageRows, CheckReach.Key(NightlyRunSteps.Heading, NightlyRun.QualityStep)], []),
        ("22.10", [.. FixtureExpectations.QualityHistoryClaims], []),
        ("22.11", [], []),
        ("22.12", [], []),
    ];

    // The rows the document gains after phase 22's report, named beside the pair and never counted in it: 22.13's ten, the
    // Fundamentals family's catalogue and matrix rows, its three stores, its step in section 14, its card on Tonight,
    // section 17's starting settings and section 18's two; 22.14's one, section 17's grid of its history test; and from
    // phase 21, built after phase 22, 21.3's two, the score audit's catalogue and matrix rows, 21.4's three, the
    // exposure's, the ranking's and the chosen readings' rows in section 17, and its correction's one, section 18's row
    // for a history build asked for a session the night wrote; and 21.6's fifteen, the trends fetcher's, the ratings
    // refresh's and the short interest reader's catalogue and matrix rows, their two stores, section 17's three rows,
    // section 18's two, the Run page's count of the refresh's runs and the Ledger page's line on the readings' sources;
    // and 21.7's one, the setups' chance on a pick's card; and 21.8's one, section 17's ranking variant; and 21.9's two,
    // section 17's graded exposure variant and paper trading's trade sized at half; and 21.10's two, section 17's windows
    // and floors of choosing a version and the Loop page's row of it; which phase 21's own pair counts when its report
    // reads them.
    internal static string[] AfterPhaseTwentyTwo =>
    [
        .. ComponentAccess.ImprovingRows,
        .. SchemaColumns.ImprovingStoreRows,
        .. FixtureExpectations.ImprovingClaims,
        .. Reading.ReadSurface.ImprovingPageRows,
        CheckReach.Key(NightlyRunSteps.Heading, NightlyRun.ImprovingStep),
        .. FixtureExpectations.ImprovingHistoryClaims,
        CheckReach.Key(Scope.CatalogueTable, "Score audit"),
        CheckReach.Key(Scope.MatrixTable, "Score audit"),
        .. FixtureExpectations.HookFormClaims,
        .. FixtureExpectations.ChosenReadingClaims,
        CheckReach.Key(Scope.FailureTable, "A history build asked for a session the night wrote"),
        .. ComponentAccess.NewReadingSourceRows,
        .. SchemaColumns.NewReadingStoreRows,
        .. FixtureExpectations.NewReadingClaims,
        .. Reading.ReadSurface.NewReadingSourceClaims,
        .. Reading.ReadSurface.ChanceClaims,
        .. FixtureExpectations.RankingClaims,
        .. FixtureExpectations.ExposureClaims,
        .. Reading.ReadSurface.HalvedClaims,
        .. FixtureExpectations.VersionChoiceClaims,
        .. Reading.ReadSurface.VersionChoicePageClaims,
        .. Reading.ReadSurface.CombinedPageClaims,
        .. Reading.ReadSurface.StripRows,
        .. FixtureExpectations.HousekeepingClaims,
        .. FixtureExpectations.ExitFillRows,
        .. Reading.ReadSurface.ToneLineClaims,

        // 22.16's Home, after phase 21's report as well.
        .. Reading.ReadSurface.HomeRows,

        // The 18.4 correction of 2026-11-02, section 17's row of the report page's day limits, after phase 21's as well.
        .. Reading.ReadSurface.PageDayLimitRows,

        // 22.33's ticker joins, after phase 21's as well.
        .. FixtureExpectations.TickerJoinRows,

        // 22.36's line on the chart and 22.37's chart checker and two stores, after phase 21's as well.
        .. FixtureExpectations.ChartCheckRows,

        // 22.38's session marks and 22.40's dividend waits, after phase 21's as well.
        .. FixtureExpectations.SessionMarkRows,
        .. SchemaColumns.DividendWaitStoreRows,

        // 22.40's late bars' two components, their store and the two page rows, after phase 21's as well.
        .. ComponentAccess.LateBarRows,
        .. SchemaColumns.LateBarAskStoreRows,
        .. Reading.ReadSurface.LateBarRows,

        // What the PR 640 read-back left open: five rows of the name page.
        .. Reading.ReadSurface.ReadBackRows,

        // 22.41's reader, its store and its five rows of the pages.
        .. ComponentAccess.EntryReaderRows,
        .. SchemaColumns.EntryReadingStoreRows,
        .. Reading.ReadSurface.EntryCheckRows,

        // 22.42's reader of split names, its store and its row of the run page.
        .. ComponentAccess.SplitNameRows,
        .. SchemaColumns.SplitNameStoreRows,
        .. Reading.ReadSurface.SplitNameRows,

        // Phase 23's from 23.1: the data checker and the history end filings, their store, section 17's four rows, section 18's
        // row and the History page's two.
        .. FixtureExpectations.DataCheckRows,

        // From 23.2: the pooled test, its two stores, section 17's row, section 18's row and the three page rows.
        .. FixtureExpectations.PooledRows,

        // From 23.3: the long history's three components, its three stores, section 17's four rows, section 18's row and the
        // History page's row.
        .. FixtureExpectations.LongMembershipRows,

        // From 23.4: the long price pull, its six stores, section 17's row, section 18's two rows and the History page's row.
        .. FixtureExpectations.LongPricesRows,

        // From 23.5: the long fact pull and the long first-year reader, their store and section 17's row.
        .. FixtureExpectations.LongFactsRows,

        // From 23.6: the long history reader and the long ledger reader, their three stores, section 17's row, section 18's
        // row and the History page's row.
        .. FixtureExpectations.LongLedgerRows,

        // From 23.7: section 17's row of the long test and paper trading's row of the verdict over the long history.
        .. FixtureExpectations.LongTestRows,

        // From 23.9: the sector splits reader, section 17's two rows and the History page's labels row.
        .. FixtureExpectations.SectorSplitsRows,

        // From 23.8: the long search and the plan point test, their stores, section 17's two rows and the Loop page's row.
        .. FixtureExpectations.LongSearchRows,

        // From the 23.4 correction: the History page's marks owed.
        .. Reading.ReadSurface.MarkingPageRows,

        // From the 22.6 correction of 2026-11-09: the setup's record over the long history on a pick's card, on Home's idea and on
        // a tile.
        .. Reading.ReadSurface.SetupRecordRows,

        // From the 22.16 correction of 2026-11-09: Home's picks watched and not drawn; and from its next a plan that buys at a zone.
        .. Reading.ReadSurface.HomeWatchingRows,
        .. Reading.ReadSurface.ZonePlanRows,

        // From the 22.17 correction of 2026-11-09: the records and the picks watched on the read-only copy.
        .. Reading.ReadSurface.CopyRecordRows,

        // From 23.10's second part: the match check's catalogue and matrix rows.
        .. MatchCheckRows,

        // From 23.10's replay fix: the replay's catalogue and matrix rows.
        .. ComponentAccess.ReplayRows,

        // From the operator's ruling of 2026-11-16: Tonight's row of a book's own exit.
        .. Reading.ReadSurface.OwnExitRows,

        // From the 23.10 correction of 2026-11-17: the names refresh's catalogue and matrix rows and section 17's row of its
        // names.
        .. ComponentAccess.NamesRows,
        .. SchemaColumns.NamesStoreRows,
        .. FixtureExpectations.NamesClaims,

        // Phase 24's from 24.3: the AI stock picker's fact writer and naming test, their stores, section 17's two rows and section 18's.
        .. FixtureExpectations.JudgeFactRows,

        // And from 24.4: the AI stock picker's picker, its four stores, section 14's step, section 17's menu and section 18's two rows.
        .. FixtureExpectations.JudgePickRows,

        // And from 24.5: section 17's row of the AI stock picker's four accounts.
        .. FixtureExpectations.JudgeAccountClaims,

        // And from 24.6: the AI stock picker's page's five regions and Home's line of it.
        .. Reading.ReadSurface.JudgePageRows,

        // And from 24.7: section 18's row of the judge's replay.
        .. FixtureExpectations.JudgeReplayClaims,

        // And from 24.11: the Run page's row of the splits the share check does not read and section 18's row of their causes.
        .. Reading.ReadSurface.SplitStepRows,
        .. FixtureExpectations.SplitCauseClaims,

        // And from 24.12: the fallback facts fill's rows, its store's and section 18's row of a filer filing no operating income.
        .. FixtureExpectations.IncomeFallbackRows,

        // And from 24.13: the judge's page on an empty record.
        .. Reading.ReadSurface.JudgeEmptyRecordRows,

        // And from 24.14: the facts a judge pick names, a pick refused for them and the page's two rows.
        .. FixtureExpectations.JudgeNamedRows,

        // And from the 24.14 correction: the page's row of an earlier version's picks in an account of their own.
        .. Reading.ReadSurface.JudgeVersionRows,

        // And from 24.15: Home's past nights and each card's line on what has happened since.
        .. Reading.ReadSurface.HomePastNightRows,

        // And from 24.17: the case for promotion's three regions, a press on it and the rule's row.
        .. Reading.ReadSurface.PromotionCaseRows,
        .. FixtureExpectations.PromotionRuleClaims,

        // And every member's readings on every session: its two stores and the History page's row.
        .. FixtureExpectations.SessionReadingRows,

        // And the one reader Paper trading's accounts are read through: its catalogue and matrix rows.
        .. ComponentAccess.PaperReadsRows,

        // And the stored cases and their words: their catalogue, matrix and store rows and section 18's row of an answer refused.
        .. ComponentAccess.CaseRows,
        .. SchemaColumns.CaseStoreRows,
        .. FixtureExpectations.CaseClaims,

        // And the promotion swap: its catalogue, matrix and store rows and section 18's row of a Promote no longer standing.
        .. ComponentAccess.SwapRows,
        .. SchemaColumns.SwapStoreRows,
        .. FixtureExpectations.SwapClaims,

        // And the picker within each index: section 17's and section 18's rows and the page's four rows.
        .. FixtureExpectations.JudgeIndexRows,

        // And the picker's page from its mockup: its four rows, and from its correction the earlier version's.
        .. Reading.ReadSurface.PickerPageRows,
        .. Reading.ReadSurface.PickerAcrossRows,

        // And the notebook, the grammar and the one tester: two components' catalogue and matrix rows, the notebook's store,
        // section 17's row and the Loop page's row.
        .. ComponentAccess.NotebookRows,
        .. SchemaColumns.NotebookStoreRows,
        .. FixtureExpectations.NotebookClaims,
        .. Reading.ReadSurface.NotebookRows,

        // And the survivors: the desk's catalogue and matrix rows, its three stores, section 14's step, section 17's and
        // section 18's rows and the Loop page's row.
        .. FixtureExpectations.SurvivorRows,

        // And the researcher: its catalogue and matrix rows, its three stores, section 17's and section 18's rows and the
        // Loop page's research card.
        .. FixtureExpectations.ResearchRows,

        // And the buy range: the widths test's catalogue and matrix rows, its store, section 17's and section 18's rows and the
        // Loop page's card.
        .. FixtureExpectations.BuyRangeRows,

        // And the idea box: its worker's catalogue and matrix rows, its three stores, section 18's row and the Loop page's card.
        .. FixtureExpectations.IdeaBoxRows,

        // And never stuck: the Loop page's card and section 18's row.
        .. FixtureExpectations.NeverStuckRows,

        // And the 24.19 correction: the marks ruled's store and the History page's row of the marks to rule.
        .. FixtureExpectations.LongCorrectionRows,

        // And the pullbacks' search: its catalogue and matrix rows, section 17's grid and the Loop page's card.
        .. FixtureExpectations.PullbackSearchRows,

        // And Tonight redesigned: section 15.7's rows of the tiles, every plan, a plan, a waiting order's plan and the setups'
        // table.
        .. Reading.ReadSurface.TonightPlanRows,

        // And the reading recipes: the desk's catalogue and matrix rows, its four stores, section 17's row and the Loop page's
        // card.
        .. FixtureExpectations.RecipeRows,

        // And the trained partner: the desk's catalogue and matrix rows, its two stores and section 17's row.
        .. FixtureExpectations.PartnerRows,

        // And the reviewer's first part: the desk's catalogue and matrix rows, its store and section 17's row.
        .. FixtureExpectations.ReviewerRows,

        // And the order changes and fill odds: three components' catalogue and matrix rows, three stores, section 17's three
        // rows and Paper trading's row.
        .. FixtureExpectations.OrderChangeRows,

        // And Tonight's setup panel.
        .. Reading.ReadSurface.SetupPanelRows,

        // And the AI stock picker's two tabs and its trades.
        .. Reading.ReadSurface.PickerTabRows,

        // And the AI stock picker's own rules: the picker rule desk's catalogue and matrix rows, its two stores and section
        // 17's and 18's rows.
        .. FixtureExpectations.PickerRuleRows,

        // And the AI stock picker's versions: the judge version desk's catalogue and matrix rows, its three stores and section
        // 17's and 18's rows.
        .. FixtureExpectations.PickerVersionRows,

        // And the trained partner's account and what the picker learns: the account's catalogue and matrix rows, its store's
        // row and the page's.
        .. FixtureExpectations.PartnerAccountRows,

        // And the plan odds: the desk's catalogue and matrix rows and its store's row.
        .. FixtureExpectations.PlanOddsRows,

        // And the session's checks and Reached today: the reach checks' store, section 17's two rows, Reached today's rows, Home's
        // line and Paper trading's mark.
        .. FixtureExpectations.ReachedRows,

        // And the AI judge's weekly review: the desk's catalogue and matrix rows, its two stores, section 17's and 18's rows and
        // the page's three regions.
        .. FixtureExpectations.JudgeReviewRows,

        // And a pick's past cases on the picker's card.
        .. Reading.ReadSurface.PickerReviewRows,

        // And the picker's lessons: the desk's catalogue and matrix rows, its store, section 17's and 18's rows and the page's row.
        .. FixtureExpectations.PickerLessonRows,

        // And the store of the picker's draw of each night.
        .. SchemaColumns.PickerDrawStoreRows,

        // And the site sweep: the keeper's catalogue and matrix rows, its store, Home's banner and the Run page's list.
        .. FixtureExpectations.SiteSweepRows,

        // And the queue page's off-peak run and Home's line of what a run overnight did not do.
        .. Reading.ReadSurface.OffPeakRunRows,

        // And Paper trading's four pages.
        .. Reading.ReadSurface.PaperFourPageRows,

        // And a plan's place in its list and a stock's one page.
        .. Reading.ReadSurface.StockPageRows,

        // And the books in the loop.
        .. FixtureExpectations.BookResearchRows,

        // And the reports' words and the stocks about to report.
        .. FixtureExpectations.FilingTextRows,

        // And Tonight's market line linking to Accounts and Past picks' old address.
        .. Reading.ReadSurface.PastPicksMovedRows,

        // And the Run page's board, the Loop page's three parts, a stock's tabs and the History page's parts.
        .. Reading.ReadSurface.PagesMadePlainRows,

        // And the verdict sums, their years and markets, and each rule's revisions.
        .. FixtureExpectations.VerdictSumsRows,
        .. FixtureExpectations.VerdictSplitsRows,
        .. FixtureExpectations.VerdictRevisionRows,
        .. Reading.ReadSurface.VerdictPageRows,
        .. Reading.ReadSurface.PickerSumsRows,
        .. Reading.ReadSurface.LoopSumsRows,

        // And what a change's test left out because the paper accounts would refuse it.
        .. Reading.ReadSurface.LeftOutRows,

        // And the Loop page's tabs, its month in one line, its changes placed and its strategies a pill each.
        .. Reading.ReadSurface.LoopRedesignRows,

        // And selling at the take-profit during the day, its step, its stores and the decision's entry.
        .. Reading.ReadSurface.TakeProfitDayRows,

        // And selling at a stop during the day, its long test's store, its paper versions' two and the case page's row of it.
        .. Reading.ReadSurface.StopsDuringTheDayRows,

        // And what landed after all of these.
        .. AfterPhaseTwentyFive,
    ];

    // The rows the document loses after phase 22's report: from 23.10's second part section 14's step asking for the reported
    // quarters, whose fetch asks inside the swing filter's step; and what phase 23's report names after it.
    internal static string[] TakenOutAfterPhaseTwentyTwo => [CheckReach.Key(NightlyRunSteps.Heading, RetiredQuartersStep), .. TakenOutAfterPhaseTwentyThree];

    // 23.10's second part's rows: the match check over the five sessions after a restart.
    internal static string[] MatchCheckRows => [CheckReach.Key(Scope.CatalogueTable, "Match check"), CheckReach.Key(Scope.MatrixTable, "Match check")];

    // Section 14's step asking for the reported quarters as it stood until 23.10's second part retired it, word for word.
    internal const string RetiredQuartersStep =
        "Ask the provider for the reported quarters of the members due, one request for a member's fundamentals and one for three years of its closes where the answer is stored: every member once at the start, at most 260 a night; a member on the first night after it reports; a member whose new quarter the answer does not yet carry on each of the five nights after and weekly after that; and a member joining the index on its first night; bounded by its own limit and by the day's allowance and never by the night's deadline (see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted).";

    // The part whose measured figure the pair after 22.12 starts from: the plan restated the pair at 22.7 from the claims
    // measured after 22.6, so the parts after it are counted from that figure and the parts up to it are each read
    // against their count and the rows they landed.
    const string PairMeasuredAfter = "22.6";

    // How many more rows each part landed than its count in the plan, a negative figure where it landed fewer. 22.0, none
    // as counted. 22.1, thirteen as counted. 22.2, three as counted. 22.3, none as counted. 22.4, one of two: its row of
    // chips landing as words in the brief read's row. The correction on its track, none as counted. 22.5, none of forty:
    // section 15.23's four tables of plain words are placed whole and held word for word by the plain-words check, a claim
    // no row. 22.6, two of six: Tonight in one minute and the words at its foot, its table of tomorrow's buys, its tiles,
    // the versions' dropdown and its folds landing as clauses in the rows section 15.7 extends. 22.7, none as counted.
    // 22.8, nine of eighteen: the parts its count named came to seventeen, ten of them the readings it adds to the
    // ledger's catalogue, which are no rows of a table the harness reads, and its catalogue and matrix rows, which the count
    // left out, landed. 22.9, ten as counted. 22.10, one as counted. 22.11 and 22.12, none as counted.
    static readonly (string Checkpoint, int More)[] PhaseTwentyTwoMore =
    [
        ("22.0", 0),
        ("22.1", 0),
        ("22.2", 0),
        ("22.3", 0),
        ("22.4", -1),
        ("22.4 correction", 0),
        ("22.5", -40),
        ("22.6", -4),
        ("22.7", 0),
        ("22.8", -9),
        ("22.9", 0),
        ("22.10", 0),
        ("22.11", 0),
        ("22.12", 0),
    ];

    [Fact]
    public void ThePhaseTwentyTwoPairIsCheckedAgainstTheActualWithEveryClaimThatMovedNamed()
    {
        // The pair and each part's count read off the plan, so the figures checked are the ones it carries.
        const string pair = @"([\d,]+) claims and \1 PASS on main at [0-9a-f]{8}, and ([\d,]+) on main at [0-9a-f]{8} after 22\.6\. After 22\.12 about ([\d,]+), within ([\d,]+) to ([\d,]+):\s*- none at 22\.0, [^;]*;\s*- about (\d+) at 22\.1, [^;]*;\s*- about (\d+) at 22\.2, [^;]*;\s*- none at 22\.3, [^;]*;\s*- about (\d+) at 22\.4, [^;]*;\s*- none for the correction on the brief read's track, [^;]*;\s*- about (\d+) at 22\.5, [^;]*;\s*- about (\d+) at 22\.6, [^;]*;\s*- none at 22\.7, [^;]*;\s*- about (\d+) at 22\.8, [^;]*;\s*- about (\d+) at 22\.9, [^;]*;\s*- about (\d+) at 22\.10, [^;]*;\s*- none at 22\.11, [^;]*;\s*- none at 22\.12\.";
        var stated = Regex.Match(Corpus.Read("docs/BUILD_PLAN.md"), pair.Replace(" ", @"\s+", StringComparison.Ordinal));

        Assert.True(stated.Success, "The plan states no pair for phase 22.");

        int Figure(int group) => int.Parse(stated.Groups[group].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);

        var (before, afterSix, predicted, low, high) = (Figure(1), Figure(2), Figure(3), Figure(4), Figure(5));
        int[] counted = [0, Figure(6), Figure(7), 0, Figure(8), 0, Figure(9), Figure(10), 0, Figure(11), Figure(12), Figure(13), 0, 0];

        var landed = PhaseTwentyTwoLanded;

        Assert.Equal(landed.Select(part => part.Checkpoint), PhaseTwentyTwoMore.Select(part => part.Checkpoint));
        Assert.Equal(counted.Length, landed.Length);

        // What each part landed: its count in the plan and the rows it landed beyond it.
        Assert.Equal(
            counted.Select((count, at) => count + PhaseTwentyTwoMore[at].More),
            landed.Select(part => part.Added.Length - part.Taken.Length));

        // The figure the pair starts from: phase 20's actual less 20.11 to 20.13's rows, which landed after it was measured.
        var lateTwenty = PhaseTwentyLanded[^1];

        Assert.Equal("20.11 to 20.13", lateTwenty.Checkpoint);
        Assert.Equal(1405 - lateTwenty.Added.Length, before);

        // The figure measured after 22.6: the figure before the phase, 20.11 to 20.13's rows and what the parts up to 22.6
        // landed.
        var six = Array.FindIndex(landed, part => part.Checkpoint == PairMeasuredAfter);
        int Net((string Checkpoint, string[] Added, string[] Taken) part) => part.Added.Length - part.Taken.Length;

        Assert.Equal(afterSix, before + lateTwenty.Added.Length + landed.Take(six + 1).Sum(Net));

        // The pair after 22.12: the figure measured after 22.6 and the counts of the parts after it.
        Assert.Equal(predicted, afterSix + counted.Skip(six + 1).Sum());

        // The rows the lists the rest of the harness reads name, the same rows: what phase 20's report names after it, less
        // what phase 22's own report names after it, and what it takes out.
        Assert.Equal(
            AfterPhaseTwenty.Except(AfterPhaseTwentyTwo, StringComparer.Ordinal).Order(StringComparer.Ordinal),
            landed.SelectMany(part => part.Added).Order(StringComparer.Ordinal));
        Assert.Equal(
            TakenOutAfterPhaseTwenty.Except(TakenOutAfterPhaseTwentyTwo, StringComparer.Ordinal).Order(StringComparer.Ordinal),
            landed.SelectMany(part => part.Taken).Order(StringComparer.Ordinal));

        var rows = landed.SelectMany(part => part.Added).ToArray();
        var taken = landed.SelectMany(part => part.Taken).ToArray();
        var actual = afterSix + landed.Skip(six + 1).Sum(Net);

        // The actual stands inside the range the plan stated, short of the pair by the rows each part after 22.6 landed
        // fewer than its count, named above.
        Assert.Equal(predicted + PhaseTwentyTwoMore.Skip(six + 1).Sum(part => part.More), actual);
        Assert.InRange(actual, low, high);

        // Every row the phase added reached once and passing, and the report holding the phase's rows over what stood
        // before it, none out of scope and none unexamined.
        var report = Report();
        var total = actual + AfterPhaseTwentyTwo.Length - TakenOutAfterPhaseTwentyTwo.Length;

        Assert.Equal(rows.Length, rows.Distinct(StringComparer.Ordinal).Count());
        // A row a later checkpoint took out, as Past picks' going took out the dip's trades on it that 22.1 landed, is counted where it
        // landed and is in no claim now.
        Assert.All(rows.Except(TakenOutAfterPhaseTwentyTwo), key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
        Assert.All(taken.Concat(rows.Intersect(TakenOutAfterPhaseTwentyTwo)), key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
        Assert.Equal(
            (total, 0, 0, total),
            (report.Claims.Count, report.Count(Verdict.OutOfScope), report.Count(Verdict.Unexamined), report.Count(Verdict.Pass)));

        // Stated, so a claim added or lost without being named here moves this rather than the sum.
        Assert.Equal((1383, 1424, 1453, 1438, 1468, 1444), (before, afterSix, predicted, low, high, actual));
    }
}
