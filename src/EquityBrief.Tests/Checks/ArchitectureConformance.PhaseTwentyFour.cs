using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, phase 24: each checkpoint's rows against its count in the plan and where every difference went,
// every row the phase added reached once and passing, and the actual inside the plan's range.
public partial class ArchitectureConformance
{
    // The rows each checkpoint of phase 24 landed so far, in the plan's order, and the rows each took out, none: none at 24.0;
    // none at 24.2, whose refusal landed as clauses of section 15.20's and section 18's rows that stood; 24.3's fact
    // writer and naming test, their stores, section 17's two rows and section 18's row; and 24.4's picker, its four stores,
    // section 14's step, section 17's menu and section 18's two rows; 24.5's section 17 row of the four accounts; and 24.6's
    // page, its five regions and Home's line of it; 24.7's section 18 row; and none at 24.10, the long search's live setting
    // read where its rule stores no range ceiling, landed ahead of 24.8 and 24.9 on the operator's word of 2026-11-20; and
    // 24.11's Run page row of the splits the share check does not read and section 18's row of their causes; and 24.13's
    // row of the judge's page on an empty record; and 24.14's section 17 row of the facts a judge pick names, section 18's row
    // of a pick refused for them and the judge's page's two rows of the facts named and a pick made before, and from its
    // correction the row of an earlier version's picks; and 24.15's two rows of Home's past nights and each card's line on
    // what has happened since; and none at 24.9 or 24.8; and none at 24.16, the Loop page's name and words landing as
    // clauses of section 15.20's route and the renamed row of choosing a variant; and 24.17's three regions of the case for
    // promotion, section 18's row of a press on a case and section 17's row of the rule; and none at 24.18, the AI stock
    // picker's rows renamed where they stood and the word check landing as a clause of banned-prose's roster row; and
    // 24.19's two stores and the History page's row; and 24.27's survivors; and 24.28's researcher; and 24.29's buy range; and 24.39's idea box; and 24.40's never stuck; and
    // 24.46's five rows of Tonight redesigned; and 24.30's reading recipes; and 24.31's trained partner; and 24.36's reviewer;
    // and 24.47's order changes and fill odds; and 24.59's market line linking to Accounts and Past picks' old address, Past picks'
    // rows taken out, and the Run page's board, the Loop page's three parts, a stock's tabs and the History page's parts.
    static (string Checkpoint, string[] Added, string[] Taken)[] PhaseTwentyFourLanded =>
    [
        ("24.0", [], []),
        ("24.2", [], []),
        ("24.3", [.. FixtureExpectations.JudgeFactRows], []),
        ("24.4", [.. FixtureExpectations.JudgePickRows], []),
        ("24.5", [.. FixtureExpectations.JudgeAccountClaims], []),
        ("24.6", [.. Reading.ReadSurface.JudgePageRows], []),
        ("24.7", [.. FixtureExpectations.JudgeReplayClaims], []),
        ("24.10", [], []),
        ("24.11", [.. Reading.ReadSurface.SplitStepRows, .. FixtureExpectations.SplitCauseClaims], []),
        ("24.12", [.. FixtureExpectations.IncomeFallbackRows], []),
        ("24.13", [.. Reading.ReadSurface.JudgeEmptyRecordRows], []),
        ("24.14", [.. FixtureExpectations.JudgeNamedRows, .. Reading.ReadSurface.JudgeVersionRows], []),
        ("24.15", [.. Reading.ReadSurface.HomePastNightRows], []),
        ("24.9", [], []),
        ("24.8", [], []),
        ("24.16", [], []),
        ("24.17", [.. Reading.ReadSurface.PromotionCaseRows, .. FixtureExpectations.PromotionRuleClaims], []),
        ("24.18", [], []),
        ("24.19", [.. FixtureExpectations.SessionReadingRows, .. FixtureExpectations.LongCorrectionRows], []),
        ("24.21", [.. ComponentAccess.PaperReadsRows], []),
        ("24.20", [], []),
        ("24.22", [.. ComponentAccess.CaseRows, .. SchemaColumns.CaseStoreRows, .. FixtureExpectations.CaseClaims], []),
        ("24.23", [.. ComponentAccess.SwapRows, .. SchemaColumns.SwapStoreRows, .. FixtureExpectations.SwapClaims], []),
        ("24.24", [.. FixtureExpectations.JudgeIndexRows], []),
        ("24.25", [.. Reading.ReadSurface.PickerPageRows, .. Reading.ReadSurface.PickerAcrossRows], []),
        ("24.26", [.. ComponentAccess.NotebookRows, .. SchemaColumns.NotebookStoreRows, .. FixtureExpectations.NotebookClaims, .. Reading.ReadSurface.NotebookRows], []),
        ("24.27", [.. FixtureExpectations.SurvivorRows], []),
        ("24.28", [.. FixtureExpectations.ResearchRows], []),
        ("24.29", [.. FixtureExpectations.BuyRangeRows], []),
        ("24.39", [.. FixtureExpectations.IdeaBoxRows], []),
        ("24.40", [.. FixtureExpectations.NeverStuckRows], []),
        ("24.35", [.. FixtureExpectations.PullbackSearchRows], []),
        ("24.46", [.. Reading.ReadSurface.TonightPlanRows], []),
        ("24.30", [.. FixtureExpectations.RecipeRows], []),
        ("24.31", [.. FixtureExpectations.PartnerRows], []),
        ("24.36", [.. FixtureExpectations.ReviewerRows], []),
        ("24.47", [.. FixtureExpectations.OrderChangeRows], []),
        ("24.48", [.. Reading.ReadSurface.SetupPanelRows], []),
        ("24.49", [.. Reading.ReadSurface.PickerTabRows], []),
        ("24.32", [.. FixtureExpectations.PickerRuleRows], []),
        ("24.33", [.. FixtureExpectations.PickerVersionRows], []),
        ("24.51", [.. FixtureExpectations.PartnerAccountRows], []),
        ("24.52", [.. FixtureExpectations.PlanOddsRows], []),
        ("24.53", [.. FixtureExpectations.ReachedRows], []),
        ("24.34", [.. FixtureExpectations.JudgeReviewRows], []),
        ("24.41", [.. Reading.ReadSurface.PickerReviewRows, .. SchemaColumns.PickerDrawStoreRows], []),
        ("24.42", [.. FixtureExpectations.PickerLessonRows], []),
        ("24.43", [], []),
        ("24.54", [], []),
        ("24.55", [], []),
        ("24.56", [.. FixtureExpectations.SiteSweepRows, .. Reading.ReadSurface.OffPeakRunRows], []),
        ("24.57", [.. Reading.ReadSurface.PaperFourPageRows], []),
        ("24.58", [.. Reading.ReadSurface.StockPageRows], []),
        ("24.37", [.. FixtureExpectations.BookResearchRows], []),
        ("24.38", [.. FixtureExpectations.FilingTextRows], []),
        ("24.44", [], []),
        ("24.59", [.. Reading.ReadSurface.PastPicksMovedRows, .. Reading.ReadSurface.PagesMadePlainRows], [.. Reading.ReadSurface.RetiredPastPicksRows]),
        ("24.62", [.. Reading.ReadSurface.LeftOutRows], []),
        ("24.63", [.. Reading.ReadSurface.LoopRedesignRows], []),
        ("24.61", [.. Reading.ReadSurface.TakeProfitDayRows], []),
        ("24.64", [], []),
        ("24.66", [.. Reading.ReadSurface.StopsDuringTheDayRows], []),
    ];

    // The rows the document gains after phase 24's report, named beside its pair and never counted in it: the verdict sums,
    // their years and markets, each rule's revisions, the rule page's four cards and the picker's accounts' card, and what phase
    // 26 landed.
    internal static string[] AfterPhaseTwentyFour => [.. FixtureExpectations.VerdictSumsRows, .. FixtureExpectations.VerdictSplitsRows, .. FixtureExpectations.VerdictRevisionRows, .. Reading.ReadSurface.VerdictPageRows, .. Reading.ReadSurface.PickerSumsRows, .. Reading.ReadSurface.LoopSumsRows, .. AfterPhaseTwentyFive];

    // How many more rows each checkpoint landed than its count in the plan, a negative figure where it landed fewer. 24.0,
    // none as counted. 24.2, none of two: its refusal landed as clauses of two rows that stood. 24.3, nine of six: each
    // component's catalogue and matrix rows and each store a row of its own, section 17's settings two rows, and section 1's
    // line and the check's row landing as words where the plan counted them as rows. 24.4, ten of eight: each of its four
    // stores a row of its own where the plan counted them as one. 24.5, one of four: the accounts are worked by the core when
    // the judge's page is read, so their rows land with the page at 24.6 and the guide's words are no claim. 24.6, six of six.
    // 24.7, one of two: the replay is a verb over the judge's own components, so it lands as section 18's row and the
    // runbook's words where the plan counted a row of its own. 24.10, none as counted. 24.11, two of two. 24.12, four of four:
    // the fill's catalogue and matrix rows and its store's row where the plan counted the Run page's row and section 17's,
    // and section 18's row, the cards' line naming the line used landing as its words. 24.13, one of two: a replayed night drawn
    // labelled is 24.6's row, which stood. 24.14, five of four: the store's column landing as words in its store's row, and
    // its correction of 2026-11-21 adding the judge's page's row of an earlier version's picks in an account of their own. 24.15,
    // two of four: the night picker, the banner, the waiting cards as they stood and the judge's line that night landing as
    // clauses of one row where the plan counted the picker and the judge's line as rows of their own. 24.9, none of one: the
    // roster's row of the nightly run stood, its words gaining the build across the cores. 24.8, none of two: the History page
    // draws no book's years, which each book's record box draws off the monthly run's lines, and the long test's years landed
    // as clauses of section 17's paragraph and the runbook's line, which stood. 24.16, none as counted. 24.17, five of five.
    // 24.18, none as counted. 24.19, three of six: the table's two stores and the History page's row, the setup ledger's
    // catalogue and matrix rows standing with its new work landing as clauses of them; and from its correction two the plan
    // counted under the correction, the marks ruled's store and the History page's row of the marks the evidence leaves to the
    // operator, counted here since the correction lands under 24.19's heading, and from its second part section 17's row of
    // the renames and spans, which the plan did not count, so six of six, and from its fetch the store of the sessions the
    // provider holds no price for, which the plan did not count either, so seven of six; from the January pin move section
    // 17's four rows, so eleven of six; and from its background variants of 2026-11-27 the waiting step's catalogue and matrix
    // rows, its two stores, section 14's step and the Run page's row, which the plan did not count, so seventeen of six; and
    // from its closing plan of 2026-11-27 the second source fill's catalogue and matrix rows, its three stores and section 17's
    // row, which the plan did not count either, so twenty-three of six; and its check's settling's three stores and section
    // 17's row, which it did not count, so twenty-seven of six. 24.21,
    // two of two: the shared reader's
    // catalogue and matrix rows, its check's row landing as a clause of read-surface's roster row where the plan counted it.
    // The stored cases, seven of six: two writers' catalogue and matrix rows and two stores where the plan counted one pair.
    // The swap, five of three: its writer's catalogue and matrix rows, its two stores and section 18's row, where the plan
    // counted the register's form, Paper trading's row and section 18's, the first two landing as words in rows that stood.
    // The picker within each index, six of four: section 17's row, section 18's row of a night with no stock marked and the
    // picker page's four, where the plan counted the accounts' row and the count of picks as one. The picker's page from its
    // mockup, four of three: where each fact stands a row of its own beside the carousel's, where the plan counted them as one;
    // and from its correction of 2026-11-22 the row of the earlier version's picks across the three indices, and from its
    // correction of 2026-11-23 the row of the page one night at a time, so six of three.
    // The notebook, the grammar and the one tester, seven of eight: the two components' catalogue and matrix rows, the
    // notebook's store, section 17's row and the Loop page's row, the tester's store landing as the notebook it writes.
    // The survivors, nine of six: the desk's catalogue and matrix rows, its three stores, section 14's step, section 17's
    // row, section 18's row and the Loop page's row, where the plan counted the survivors' rows as one pair and one store.
    // The researcher, eight of eight: its catalogue and matrix rows, its three stores, section 17's and section 18's rows and
    // the Loop page's research card, its schedule landing as the runbook's words where the plan counted its store as one.
    // The buy range, six of seven: the widths test's catalogue and matrix rows, its store, section 17's and section 18's rows
    // and the Loop page's card, the cards' plan rows waiting for the operator's approval of a width and the one pin move, which
    // land as words in rows that stand.
    // The idea box, seven of four: its worker's catalogue and matrix rows, its three stores, section 18's row and the Loop
    // page's card, where the plan counted the press's route, the card's two rows and section 18's.
    // Never stuck, two of three: the Loop page's card and section 18's row, the count of failed weeks and the next week's day
    // landing in the card's one row where the plan counted them as a row of their own.
    // The pullbacks' search, four of three: its catalogue and matrix rows, section 17's grid and the Loop page's card, where
    // the plan counted the search's report rows.
    // The reading recipes, eight of six: the desk's catalogue and matrix rows, its four stores, section 17's row and the Loop
    // page's card, where the plan counted the recipes' store as one and no card.
    // The trained partner, five of four: the desk's catalogue and matrix rows, its two stores and section 17's row, where the
    // plan counted its store as one.
    // The reviewer's first part, four of six: the desk's catalogue and matrix rows, its store and section 17's row, its step and
    // the card's row waiting for 24.36b, whose measured time sets where the step runs.
    // The order changes and fill odds, thirteen of thirteen: three components' catalogue and matrix rows, three stores,
    // section 17's three rows and Paper trading's row; and from its corrections of 2026-11-28 three more, the merge guard's
    // catalogue and matrix rows and the trailing stops' store.
    // The AI stock picker's own rules, six of six: the picker rule desk's catalogue and matrix rows, its two stores, section
    // 17's row and section 18's, the summaries landing as the desk's own work where the plan counted their rows apart and its
    // two stores where the plan counted one.
    static readonly (string Checkpoint, int More)[] PhaseTwentyFourMore =
    [
        ("24.0", 0),
        ("24.2", -2),
        ("24.3", 3),
        ("24.4", 2),
        ("24.5", -3),
        ("24.6", 0),
        ("24.7", -1),
        ("24.10", 0),
        ("24.11", 0),
        ("24.12", 0),
        ("24.13", -1),
        ("24.14", 1),
        ("24.15", -2),
        ("24.9", -1),
        ("24.8", -2),
        ("24.16", 0),
        ("24.17", 0),
        ("24.18", 0),
        ("24.19", 21),
        ("24.21", 0),
        ("24.20", 0),
        ("24.22", 1),
        ("24.23", 2),
        ("24.24", 2),
        ("24.25", 3),
        ("24.26", -1),
        ("24.27", 3),
        ("24.28", 0),
        ("24.29", -1),
        ("24.39", 3),
        ("24.40", -1),
        ("24.35", 1),
        ("24.46", 0),
        ("24.30", 2),
        ("24.31", 1),
        ("24.36", -1),
        ("24.47", 3),
        ("24.48", 0),
        ("24.49", 0),
        ("24.32", 0),

        // The AI stock picker's versions, seven of seven: the judge version desk's catalogue and matrix rows and its three
        // stores, landing where the plan counted the version's store, the card's row and the slots and queue's row, and
        // section 17's and 18's rows, where it counted the failing line's, the case page's and the monthly run's time table.
        ("24.33", 0),

        // The AI stock picker's own menu, what it learns and the trained partner as an account, four of four: the partner
        // account's catalogue and matrix rows, its store's row and the page of what it learns, the menu's row standing in the
        // place of the two tabs' row.
        ("24.51", 0),

        // The plan sized to the stock and how each plan tends to end, three of three: the plan odds desk's catalogue and matrix
        // rows and its store's row.
        ("24.52", 0),

        // Every buy a price, the order changes every night, the latest ideas and Reached today, thirteen of thirteen: the reach
        // checks' store, section 17's two rows, Reached today's eight, Home's line and Paper trading's mark; and one past the
        // plan, its correction's group of the ranged buys that opened outside their range; and two more, its day shown and what
        // the night recorded; and five more, the picks proof keeper's catalogue and matrix rows, its store, Home's banner and the
        // Run page's list.
        ("24.53", 8),

        // The AI judge's weekly review, nine of six: the desk's catalogue and matrix rows, its two stores, section 17's and 18's
        // rows and the page's three regions, where the plan counted its store as one and the page's rows as one.
        ("24.34", 3),

        // The picker's reviewer, two of three: the card's row of a pick's past cases and, on its correction of 2026-12-01, the
        // store of each night's draw; the reviewer's and the review desk's work landing as clauses of their rows and the
        // picker's page rows as words of the card's.
        ("24.41", -1),

        // The picker's lessons, six of four: the lesson desk's catalogue and matrix rows, its store, section 17's and 18's rows
        // and 15.26's row of a version made from them, where the plan counted the version's store and the page's rows as one.
        ("24.42", 2),

        // The picker feeding the rules, none of two: the researcher's work and the notebook's built-on landing as clauses of
        // their rows.
        ("24.43", -2),

        // One source for every order's and trade's state, none as counted: the one read landing as clauses of the rows that
        // stood.
        ("24.54", 0),

        // Each live rule's trading beside its history, none as counted: a report that lands no row.
        ("24.55", 0),

        // The site sweep, five of three: the keeper's catalogue and matrix rows, its store, Home's banner and the Run page's
        // list, where the plan counted the roster's row, which landed as a clause of ci-parity's, and the two pages' rows; and from
        // its corrections of 2026-12-04 the queue page's row of the off-peak run and Home's of what a run overnight did not do,
        // which the plan did not count, so seven of three.
        ("24.56", 4),

        // Paper trading's four pages, four of four.
        ("24.57", 0),

        // A plan's place in its list and a stock's one page, four of four.
        ("24.58", 0),

        // The books' grammar, five of six: the book test run's catalogue and matrix rows, the passed books' nights' store and
        // section 17's rows of the grammar and of the researcher's books, the survivor desk's and the researcher's rows and the
        // Loop page's two cards gaining clauses where the plan counted rows.
        ("24.37", -1),

        // The new readings, eight of nine: the filing text pull's catalogue and matrix rows, its store, section 17's rows of the
        // reports' words and of the stocks about to report, section 18's row, Tonight's card and the History page's coverage, the
        // industries landing as clauses of the recipes' rows where the plan counted a store.
        ("24.38", -1),

        // The phase report, none of one: what it holds landing as words of the roster's row.
        ("24.44", -1),

        // The pages made user friendly, nine added and forty-four taken out where the plan counted eight added: Past picks'
        // forty-three rows and Tonight's market line's part naming it taken out, the market line's part linking to Accounts,
        // Paper trading's row of Past picks' old address, the Run page's board, the Loop page's three parts, a stock's tabs,
        // the History page's parts and section 17's row of the Ledger page's verdict added, and the accounts' statement landing
        // as words in the rows of Accounts that stood.
        ("24.59", -43),

        // What a change's test left out, two of two: the Loop page's row and section 18's row of a change whose test counts such
        // trades, the tester's row gaining clauses where the plan counted a row.
        ("24.62", 0),

        // The Improvement loop redesigned for a researcher, four of four: the tabs and the strip, the month in one line, every
        // change placed and one strategy at a time.
        ("24.63", 0),

        // Selling at the take-profit during the day, seven of three: the paper step's catalogue and matrix rows, its four stores
        // and the decision's entry on the case for promotion, where the plan counted the stores as one row and the step as none.
        ("24.61", 4),

        // The corrections before the sign-off's sweep, none as counted: each a clause of a row that stands.
        ("24.64", 0),

        // Stops selling during the day, four of three: the long test's store, the paper versions' two stores and the case page's
        // row, where the plan counted the versions' two stores as one row.
        ("24.66", 1),
    ];

    [Fact]
    public void ThePhaseTwentyFourPairIsCheckedAgainstTheActualWithEveryClaimThatMovedNamed()
    {
        // The pair and each landed checkpoint's count read off the plan, so the figures checked are the ones it carries.
        var plan = Corpus.Read("docs/BUILD_PLAN.md");
        var pair = Regex.Match(plan, @"([\d,]+)\s+claims\s+and\s+\1\s+PASS\s+on\s+main\s+at\s+[0-9a-f]{8}\.\s+After\s+24\.\d+\s+about\s+([\d,]+),\s+within\s+([\d,]+)\s+to\s+([\d,]+):");

        Assert.True(pair.Success, "The plan states no pair for phase 24.");

        int Figure(Match match, int group) => int.Parse(match.Groups[group].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);

        int Counted(string checkpoint)
        {
            if (Regex.IsMatch(plan, $@"-\s+none\s+at\s+{Regex.Escape(checkpoint)},"))
            {
                return 0;
            }

            var count = Regex.Match(plan, $@"-\s+about\s+(\d+)\s+at\s+{Regex.Escape(checkpoint)},");

            Assert.True(count.Success, $"The plan states no count at {checkpoint}.");

            return Figure(count, 1);
        }

        var (before, low, high) = (Figure(pair, 1), Figure(pair, 3), Figure(pair, 4));
        var landed = PhaseTwentyFourLanded;

        Assert.Equal(landed.Select(part => part.Checkpoint), PhaseTwentyFourMore.Select(part => part.Checkpoint));

        // What each checkpoint landed: its count in the plan and the rows it landed beyond it.
        int Net((string Checkpoint, string[] Added, string[] Taken) part) => part.Added.Length - part.Taken.Length;

        Assert.Equal(landed.Select((part, at) => Counted(part.Checkpoint) + PhaseTwentyFourMore[at].More), landed.Select(Net));

        // The actual past the pair's first figure by the net of what each checkpoint landed, and inside the plan's range with its
        // last stage, 24.45, still to come.
        var actual = before + landed.Sum(Net);

        Assert.InRange(actual, low, high);

        // Every row the phase added that no later phase took out reached once and passing, and the report holding them over what
        // stood before it and the rows the document gained and lost after it, none out of scope and none unexamined.
        var rows = landed.SelectMany(part => part.Added).ToArray();
        var report = Report();
        var total = actual + AfterPhaseTwentyFour.Length - TakenOutAfterPhaseTwentyFive.Length;

        Assert.Equal(rows.Length, rows.Distinct(StringComparer.Ordinal).Count());
        Assert.All(rows.Except(TakenOutAfterPhaseTwentyFive), key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
        Assert.Equal((total, 0, 0, total), (report.Claims.Count, report.Count(Verdict.OutOfScope), report.Count(Verdict.Unexamined), report.Count(Verdict.Pass)));

        // Stated, so a claim added or lost without being named here moves this rather than the sum. 1867 with Past picks'
        // claims taken out and the pages' new parts added, and 1868 with the Ledger page's verdict, and 1870 with what a
        // change's test left out, and 1874 with the loop's tabs, its month in one line, its scatter and its pills, and
        // 1881 with selling at the take-profit during the day, and 1885 with selling at a stop during the day.
        Assert.Equal((1632, 1720, 1960, 1885), (before, low, high, actual));
    }
}
