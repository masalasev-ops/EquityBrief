using System.Text.RegularExpressions;
using EquityBrief.Core.Components;
using EquityBrief.Tests.Harness;
using DataStore = EquityBrief.Core.Components.Store;

namespace EquityBrief.Tests.Checks;

// component-access.
//
// Section 7 says the name is the key: the harness looks for a class of each
// catalogue name with spaces removed and asserts it reads and writes only what
// the row lists. Section 16 says a blank cell in the read and write matrix is a
// claim as much as a filled one. Section 19.2 asks for both, in both directions.
//
// The declaration lives in the component rather than in a list here, because a
// declaration written beside the check that reads it is a second statement of one
// fact and nothing keeps the two together.
//
// What is assertable at 1.1 and what is only counted is stated per test rather
// than left to be worked out. Most of the document-against-document directions
// hold over the whole catalogue today; the class-against-document ones hold over
// the components that exist, which is one.
public partial class ComponentAccess
{
    // The rows 18.1 adds that this check reaches: the quote job's catalogue and matrix rows.
    internal static string[] QuoteJobRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Quote job"),
        CheckReach.Key(Scope.MatrixTable, "Quote job"),
    ];

    // The rows 20.13 adds that this check reaches: the analyst job's and the ratings job's catalogue and matrix rows.
    internal static string[] AnalystJobRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Analyst job"),
        CheckReach.Key(Scope.MatrixTable, "Analyst job"),
        CheckReach.Key(Scope.CatalogueTable, "Ratings job"),
        CheckReach.Key(Scope.MatrixTable, "Ratings job"),
    ];

    // 22.33's one: the ticker joins.
    internal static string[] TickerJoinRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Ticker joins"),
        CheckReach.Key(Scope.MatrixTable, "Ticker joins"),
    ];

    // 22.41's one: the entry check's reader.
    internal static string[] EntryReaderRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Entry reader"),
        CheckReach.Key(Scope.MatrixTable, "Entry reader"),
    ];

    // 22.42's one: the reader of split names.
    internal static string[] SplitNameRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Split name reader"),
        CheckReach.Key(Scope.MatrixTable, "Split name reader"),
    ];

    // 22.40's two: the late bars' ask and their readings.
    internal static string[] LateBarRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Late bar asker"),
        CheckReach.Key(Scope.MatrixTable, "Late bar asker"),
        CheckReach.Key(Scope.CatalogueTable, "Late bar readings"),
        CheckReach.Key(Scope.MatrixTable, "Late bar readings"),
    ];

    // 23.1's two: the data checker and the history end filings.
    internal static string[] DataCheckerRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Data checker"),
        CheckReach.Key(Scope.MatrixTable, "Data checker"),
        CheckReach.Key(Scope.CatalogueTable, "History end filings"),
        CheckReach.Key(Scope.MatrixTable, "History end filings"),
    ];

    // 23.2's one: the pooled test.
    internal static string[] PooledTestRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Pooled test"),
        CheckReach.Key(Scope.MatrixTable, "Pooled test"),
    ];

    // 23.3's three: the long history's schedule filings, its day files and its members.
    internal static string[] LongMembershipRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Long schedule filings"),
        CheckReach.Key(Scope.MatrixTable, "Long schedule filings"),
        CheckReach.Key(Scope.CatalogueTable, "Long day files"),
        CheckReach.Key(Scope.MatrixTable, "Long day files"),
        CheckReach.Key(Scope.CatalogueTable, "Long members"),
        CheckReach.Key(Scope.MatrixTable, "Long members"),
    ];

    // 23.4's one: the long price pull.
    internal static string[] LongPricesRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Long price pull"),
        CheckReach.Key(Scope.MatrixTable, "Long price pull"),
    ];

    // 23.5's two: the long fact pull and the long first-year reader.
    internal static string[] LongFactsRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Long fact pull"),
        CheckReach.Key(Scope.MatrixTable, "Long fact pull"),
        CheckReach.Key(Scope.CatalogueTable, "Long first-year reader"),
        CheckReach.Key(Scope.MatrixTable, "Long first-year reader"),
    ];

    // 23.6's two: the long history reader and the long ledger reader.
    internal static string[] LongLedgerRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Long history reader"),
        CheckReach.Key(Scope.MatrixTable, "Long history reader"),
        CheckReach.Key(Scope.CatalogueTable, "Long ledger reader"),
        CheckReach.Key(Scope.MatrixTable, "Long ledger reader"),
    ];

    // 23.8's two: the long search and the plan point test.
    internal static string[] LongSearchRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Long search"),
        CheckReach.Key(Scope.MatrixTable, "Long search"),
        CheckReach.Key(Scope.CatalogueTable, "Plan point test"),
        CheckReach.Key(Scope.MatrixTable, "Plan point test"),
    ];

    // 23.9's one: the sector splits reader.
    internal static string[] SectorSplitsRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Sector splits reader"),
        CheckReach.Key(Scope.MatrixTable, "Sector splits reader"),
    ];

    // 22.38's one: the session marks.
    internal static string[] SessionMarkRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Session marks"),
        CheckReach.Key(Scope.MatrixTable, "Session marks"),
    ];

    // 22.37's one: the chart checker.
    internal static string[] ChartCheckRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Chart checker"),
        CheckReach.Key(Scope.MatrixTable, "Chart checker"),
    ];

    // 18.2's two: the dividend keeper and the Treasury reader.
    internal static string[] ReportComponentRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Dividend keeper"),
        CheckReach.Key(Scope.MatrixTable, "Dividend keeper"),
        CheckReach.Key(Scope.CatalogueTable, "Treasury reader"),
        CheckReach.Key(Scope.MatrixTable, "Treasury reader"),
    ];

    // 18.3's one: the page history reader.
    internal static string[] PageHistoryRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Page history reader"),
        CheckReach.Key(Scope.MatrixTable, "Page history reader"),
    ];

    // 19.13's one: the insiders' trades.
    internal static string[] InsiderTradeRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Insider trades"),
        CheckReach.Key(Scope.MatrixTable, "Insider trades"),
    ];

    // The 17.3 correction of 2026-10-16, the SEC's own ticker file read by a step of its own.
    internal static string[] SecTickerRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "SEC tickers"),
        CheckReach.Key(Scope.MatrixTable, "SEC tickers"),
    ];

    // 20.1's one: the local run.
    internal static string[] LocalRunRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Local run"),
        CheckReach.Key(Scope.MatrixTable, "Local run"),
    ];

    // 20.2's one: the release fetch.
    internal static string[] ReleaseFetchRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Release fetch"),
        CheckReach.Key(Scope.MatrixTable, "Release fetch"),
    ];

    // 20.3's one: the accuracy report.
    internal static string[] ReleaseAccuracyRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Release accuracy"),
        CheckReach.Key(Scope.MatrixTable, "Release accuracy"),
    ];

    // 20.5's one: the local model set against paid work already stored.
    internal static string[] LocalComparisonRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Local comparison"),
        CheckReach.Key(Scope.MatrixTable, "Local comparison"),
    ];

    // 23.10's replay fix: the replay over two copies of the store, a row no shipped class stands for.
    internal static string[] ReplayRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Replay over copies"),
        CheckReach.Key(Scope.MatrixTable, "Replay over copies"),
    ];

    // 20.9's one: the idea generator, the local model asked over the loop's tables.
    internal static string[] IdeaGeneratorRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Idea generator"),
        CheckReach.Key(Scope.MatrixTable, "Idea generator"),
    ];

    // 22.1's one: the short-term dip's step.
    internal static string[] DipRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Dip family"),
        CheckReach.Key(Scope.MatrixTable, "Dip family"),
    ];

    // 22.8's one: the fundamentals scorecard's step.
    internal static string[] ScorerRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Fundamental scorer"),
        CheckReach.Key(Scope.MatrixTable, "Fundamental scorer"),
    ];

    // 22.9's one: Quality at a fair price's step.
    internal static string[] QualityRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Quality family"),
        CheckReach.Key(Scope.MatrixTable, "Quality family"),
    ];

    // 22.13's one: the Fundamentals family's step.
    internal static string[] ImprovingRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Improving family"),
        CheckReach.Key(Scope.MatrixTable, "Improving family"),
    ];

    // 21.6's three: the night's trends fetcher, the ratings refresh and the short interest reader.
    internal static string[] NewReadingSourceRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Trends fetcher"),
        CheckReach.Key(Scope.MatrixTable, "Trends fetcher"),
        CheckReach.Key(Scope.CatalogueTable, "Ratings refresh"),
        CheckReach.Key(Scope.MatrixTable, "Ratings refresh"),
        CheckReach.Key(Scope.CatalogueTable, "Short interest reader"),
        CheckReach.Key(Scope.MatrixTable, "Short interest reader"),
    ];

    // The 23.10 correction of 2026-11-17, on the operator's answer to item 6: the names refresh.
    internal static string[] NamesRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Names refresh"),
        CheckReach.Key(Scope.MatrixTable, "Names refresh"),
    ];

    // 24.12: the fill of the two lines a filer's operating income falls back to.
    internal static string[] FallbackRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Fallback facts fill"),
        CheckReach.Key(Scope.MatrixTable, "Fallback facts fill"),
    ];

    // 24.3: the AI stock picker's fact writer and its naming test.
    internal static string[] JudgeRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Judge fact writer"),
        CheckReach.Key(Scope.MatrixTable, "Judge fact writer"),
        CheckReach.Key(Scope.CatalogueTable, "Judge naming test"),
        CheckReach.Key(Scope.MatrixTable, "Judge naming test"),
    ];

    // 24.4: the AI stock picker's picker.
    internal static string[] JudgePickerRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Judge picker"),
        CheckReach.Key(Scope.MatrixTable, "Judge picker"),
    ];

    // The one reader Paper trading's accounts are read through.
    internal static string[] PaperReadsRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Paper reads"),
        CheckReach.Key(Scope.MatrixTable, "Paper reads"),
    ];

    // The monthly run's store of each case standing and the local run's words over each case's figures.
    internal static string[] CaseRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Promotion case store"),
        CheckReach.Key(Scope.MatrixTable, "Promotion case store"),
        CheckReach.Key(Scope.CatalogueTable, "Case words"),
        CheckReach.Key(Scope.MatrixTable, "Case words"),
    ];

    // The late slot's account of each finished trade.
    internal static string[] TradeStoryRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Trade story writer"),
        CheckReach.Key(Scope.MatrixTable, "Trade story writer"),
    ];

    // The read of a stock's news, filings and results date before an order for it could buy.
    internal static string[] OrderNewsReaderRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Order news reader"),
        CheckReach.Key(Scope.MatrixTable, "Order news reader"),
    ];

    // The reading of the stories marked by hand, before a news question or its model goes live.
    internal static string[] NewsQuestionTestRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "News question test"),
        CheckReach.Key(Scope.MatrixTable, "News question test"),
    ];

    // What the news before a buy said of our own finished trades, by hand.
    internal static string[] TradeNewsStudyRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Trade news study"),
        CheckReach.Key(Scope.MatrixTable, "Trade news study"),
    ];

    // Each month's ten stocks that rose most and the one reason for each.
    internal static string[] WinnersKeeperRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Winners keeper"),
        CheckReach.Key(Scope.MatrixTable, "Winners keeper"),
    ];

    // What each strategy's account did with an order the news held back.
    internal static string[] AccountFillerRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Account filler"),
        CheckReach.Key(Scope.MatrixTable, "Account filler"),
    ];

    // The night's closing of a stopped short-term dip.
    internal static string[] DipClosingRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Dip closing"),
        CheckReach.Key(Scope.MatrixTable, "Dip closing"),
    ];

    // The test of one account taking an index's six strategies' orders.
    internal static string[] SharedAccountTestRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Shared account test"),
        CheckReach.Key(Scope.MatrixTable, "Shared account test"),
    ];

    // What a new test made on past prices beside its rule and the fund.
    internal static string[] TestPastRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Test past"),
        CheckReach.Key(Scope.MatrixTable, "Test past"),
    ];

    // The night's closing of what replaced settings still held.
    internal static string[] ReplacedClosingRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Replaced closing"),
        CheckReach.Key(Scope.MatrixTable, "Replaced closing"),
    ];

    // The night's swap of a running revision and its variant on the operator's press.
    internal static string[] SwapRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Promotion swap"),
        CheckReach.Key(Scope.MatrixTable, "Promotion swap"),
    ];

    // The one tester and the notebook's fill.
    internal static string[] NotebookRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Idea test run"),
        CheckReach.Key(Scope.MatrixTable, "Idea test run"),
        CheckReach.Key(Scope.CatalogueTable, "Notebook fill"),
        CheckReach.Key(Scope.MatrixTable, "Notebook fill"),
    ];

    // The one tester's run over book ideas.
    internal static string[] BookTestRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Book test run"),
        CheckReach.Key(Scope.MatrixTable, "Book test run"),
    ];

    // 24.38's read of the quarterly and annual reports' words.
    internal static string[] FilingTextRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Filing text pull"),
        CheckReach.Key(Scope.MatrixTable, "Filing text pull"),
    ];

    // The verdict sums, a job of their own outside the night.
    internal static string[] VerdictSumsRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Verdict sums"),
        CheckReach.Key(Scope.MatrixTable, "Verdict sums"),
    ];

    // The paper variants selling at the take-profit during the day.
    internal static string[] TakeProfitPaperRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Take-profit paper"),
        CheckReach.Key(Scope.MatrixTable, "Take-profit paper"),
    ];

    // The step that walks the background variants waiting for the operator's yes, which registers none.
    internal static string[] WaitingVariantRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Waiting variants"),
        CheckReach.Key(Scope.MatrixTable, "Waiting variants"),
    ];

    // 24.30's desk that enters the reading recipes and works them over the every-session table.
    internal static string[] RecipeDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Recipe desk"),
        CheckReach.Key(Scope.MatrixTable, "Recipe desk"),
    ];

    // 24.32's desk that asks the AI stock picker for its own rules.
    internal static string[] PickerRuleDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Picker rule desk"),
        CheckReach.Key(Scope.MatrixTable, "Picker rule desk"),
    ];

    // The desk that writes the AI stock picker's monthly lessons.
    internal static string[] PickerLessonDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Picker lesson desk"),
        CheckReach.Key(Scope.MatrixTable, "Picker lesson desk"),
    ];

    // The desk that writes the AI judge's weekly review of the picker.
    internal static string[] JudgeReviewDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Judge review desk"),
        CheckReach.Key(Scope.MatrixTable, "Judge review desk"),
    ];

    // 24.33's desk that makes the AI stock picker's versions from its rules that passed.
    internal static string[] VersionDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Judge version desk"),
        CheckReach.Key(Scope.MatrixTable, "Judge version desk"),
    ];

    // 24.31's desk that fits the trained partner and writes its tables.
    internal static string[] PartnerDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Partner desk"),
        CheckReach.Key(Scope.MatrixTable, "Partner desk"),
    ];

    // The trained partner's own account, which stores its top 5 a night.
    internal static string[] PartnerAccountRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Partner account"),
        CheckReach.Key(Scope.MatrixTable, "Partner account"),
    ];

    // The plan odds desk, which walks each card's past cases under its plan.
    internal static string[] PlanOddsDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Plan odds desk"),
        CheckReach.Key(Scope.MatrixTable, "Plan odds desk"),
    ];

    // The 24.19 closing plan's fill of the holes inside a code's own prices from second sources.
    internal static string[] SecondSourceFillRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Second source fill"),
        CheckReach.Key(Scope.MatrixTable, "Second source fill"),
    ];

    // 24.47's order changes, the 4:30 pm check and the fill odds test, and from its correction of 2026-11-28 the merge guard.
    internal static string[] OrderChangesRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Order changes run"),
        CheckReach.Key(Scope.MatrixTable, "Order changes run"),
        CheckReach.Key(Scope.CatalogueTable, "Fill check"),
        CheckReach.Key(Scope.MatrixTable, "Fill check"),
        CheckReach.Key(Scope.CatalogueTable, "Fill odds test"),
        CheckReach.Key(Scope.MatrixTable, "Fill odds test"),
        CheckReach.Key(Scope.CatalogueTable, "Merge guard"),
        CheckReach.Key(Scope.MatrixTable, "Merge guard"),
    ];

    // The step that keeps each night's picks proof.
    internal static string[] PicksProofKeeperRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Picks proof keeper"),
        CheckReach.Key(Scope.MatrixTable, "Picks proof keeper"),
    ];

    // From 24.56 the step that keeps each night's site sweep.
    internal static string[] SiteSweepKeeperRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Site sweep keeper"),
        CheckReach.Key(Scope.MatrixTable, "Site sweep keeper"),
    ];

    // 24.36's desk that writes what history expected of each pick of a night and of its random draw.
    internal static string[] ReviewerDeskRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Reviewer desk"),
        CheckReach.Key(Scope.MatrixTable, "Reviewer desk"),
    ];

    // The desk that admits and walks the survivors.
    internal static string[] SurvivorRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Survivor desk"),
        CheckReach.Key(Scope.MatrixTable, "Survivor desk"),
    ];

    // The weekly researcher.
    internal static string[] ResearcherRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Researcher"),
        CheckReach.Key(Scope.MatrixTable, "Researcher"),
    ];

    // The buy range's widths test.
    internal static string[] RangeWidthRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Buy range widths test"),
        CheckReach.Key(Scope.MatrixTable, "Buy range widths test"),
    ];

    // The pullbacks' search.
    internal static string[] PullbackSearchRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Pullback search"),
        CheckReach.Key(Scope.MatrixTable, "Pullback search"),
    ];

    // The idea box's worker.
    internal static string[] IdeaBoxRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Idea box reader"),
        CheckReach.Key(Scope.MatrixTable, "Idea box reader"),
    ];

    internal static CheckReach Reach => new(
        "component-access",
        ["docs/ARCHITECTURE.html", "docs/SCHEMA.md"],
        [
            // 18.1, the quote job.
            .. QuoteJobRows,

            // 20.13, the analyst job and the ratings job.
            .. AnalystJobRows,

            // 18.2, the dividend keeper and the Treasury reader.
            .. ReportComponentRows,

            // 18.3, the page history reader.
            .. PageHistoryRows,

            // 19.10, the fill step.
            CheckReach.Key(Scope.CatalogueTable, "Trade filler"),
            CheckReach.Key(Scope.MatrixTable, "Trade filler"),

            // 19.13, the insiders' trades.
            .. InsiderTradeRows,

            // The 17.3 correction, the SEC's ticker file.
            .. SecTickerRows,

            // 20.1, the local run.
            .. LocalRunRows,

            // 20.2, the release fetch.
            .. ReleaseFetchRows,

            // 20.3, the accuracy report.
            .. ReleaseAccuracyRows,

            // 20.5, the local comparison.
            .. LocalComparisonRows,

            // 20.9, the idea generator.
            .. IdeaGeneratorRows,

            // 22.1, the short-term dip.
            .. DipRows,

            // 22.8, the fundamentals scorecard.
            .. ScorerRows,

            // 22.33, the ticker joins.
            .. TickerJoinRows,

            // 22.38, the session marks.
            .. SessionMarkRows,

            // 23.1, the data checker and the history end filings.
            .. DataCheckerRows,

            // 23.2, the pooled test.
            .. PooledTestRows,

            // 23.10's replay fix, the replay over copies.
            .. ReplayRows,

            // 23.3, the long history's schedule filings, day files and members.
            .. LongMembershipRows,

            // 23.4, the long price pull.
            .. LongPricesRows,

            // 23.5, the long fact pull and the long first-year reader.
            .. LongFactsRows,

            // 23.6, the long history reader and the long ledger reader.
            .. LongLedgerRows,

            // 23.9, the sector splits reader.
            .. SectorSplitsRows,

            // 23.8, the long search and the plan point test.
            .. LongSearchRows,
            .. LateBarRows,
            .. EntryReaderRows,
            .. SplitNameRows,

            // 22.37, the chart checker.
            .. ChartCheckRows,

            // 22.9, Quality at a fair price.
            .. QualityRows,

            // 22.13, the Fundamentals family.
            .. ImprovingRows,

            // 21.6, the new readings' sources.
            .. NewReadingSourceRows,
            .. NamesRows,
            .. JudgeRows,
            .. FallbackRows,
            .. JudgePickerRows,
            .. PaperReadsRows,
            .. CaseRows,
            .. TradeStoryRows,
            .. OrderNewsReaderRows,
            .. NewsQuestionTestRows,
            .. TradeNewsStudyRows,
            .. WinnersKeeperRows,
            .. AccountFillerRows,
            .. DipClosingRows,
            .. ReplacedClosingRows,
            .. SharedAccountTestRows,
            .. TestPastRows,
            .. SwapRows,
            .. NotebookRows,
            .. BookTestRows,
            .. FilingTextRows,
            .. SurvivorRows,
            .. WaitingVariantRows,
            .. ResearcherRows,
            .. RangeWidthRows,
            .. PullbackSearchRows,
            .. IdeaBoxRows,
            .. RecipeDeskRows,
            .. PartnerDeskRows,
            .. PartnerAccountRows,
            .. PlanOddsDeskRows,
            .. PickerRuleDeskRows,
            .. VersionDeskRows,
            .. JudgeReviewDeskRows,
            .. PickerLessonDeskRows,
            .. SecondSourceFillRows,
            .. OrderChangesRows,
            .. PicksProofKeeperRows,
            .. SiteSweepKeeperRows,
            .. ReviewerDeskRows,
            .. VerdictSumsRows,
            .. TakeProfitPaperRows,

            // The 3.1 correction, the chart's averages from the history pulled before the store's year.
            CheckReach.Key(Scope.CatalogueTable, "Chart averager"),
            CheckReach.Key(Scope.MatrixTable, "Chart averager"),

            // 12.4, the shape proposer and the shape command.
            CheckReach.Key(Scope.CatalogueTable, "Shape proposer"),
            CheckReach.Key(Scope.MatrixTable, "Shape proposer"),
            CheckReach.Key(Scope.CatalogueTable, "Shape command"),
            CheckReach.Key(Scope.MatrixTable, "Shape command"),

            // 12.2, the swing filter and the counts.
            CheckReach.Key(Scope.CatalogueTable, "Swing filter"),
            CheckReach.Key(Scope.MatrixTable, "Swing filter"),
            CheckReach.Key(Scope.CatalogueTable, "Filter counts"),
            CheckReach.Key(Scope.MatrixTable, "Filter counts"),

            // 12.6's correction, the filter history.
            CheckReach.Key(Scope.CatalogueTable, "Filter history"),
            CheckReach.Key(Scope.MatrixTable, "Filter history"),

            // 12.2's correction, the history pull.
            CheckReach.Key(Scope.CatalogueTable, "History pull"),
            CheckReach.Key(Scope.MatrixTable, "History pull"),

            // 12.6's correction giving each section a profile, the section trial.
            CheckReach.Key(Scope.CatalogueTable, "Section trial"),
            CheckReach.Key(Scope.MatrixTable, "Section trial"),
            // 12.5's correction, the sweep history, and its rerun's point-in-time check.
            CheckReach.Key(Scope.CatalogueTable, "Sweep history"),
            CheckReach.Key(Scope.MatrixTable, "Sweep history"),
            CheckReach.Key(Scope.CatalogueTable, "Sweep point in time"),
            CheckReach.Key(Scope.MatrixTable, "Sweep point in time"),

            // 12.1, the swing reader.
            CheckReach.Key(Scope.CatalogueTable, "Swing reader"),
            CheckReach.Key(Scope.MatrixTable, "Swing reader"),

            // 12.2's correction, the fundamentals item: the readings and the fetch after the close.
            CheckReach.Key(Scope.CatalogueTable, "Fundamental reader"),
            CheckReach.Key(Scope.MatrixTable, "Fundamental reader"),
            CheckReach.Key(Scope.CatalogueTable, "Quarter fetcher"),
            CheckReach.Key(Scope.MatrixTable, "Quarter fetcher"),

            // 9.2, the request drain, the worker's half of the request store.
            CheckReach.Key(Scope.CatalogueTable, "Request drain"),
            CheckReach.Key(Scope.MatrixTable, "Request drain"),

            // 8.6, the rule version scorer.
            CheckReach.Key(Scope.CatalogueTable, "Rule version scorer"),
            CheckReach.Key(Scope.MatrixTable, "Rule version scorer"),

            // 8.3, the candidate registrar.
            CheckReach.Key(Scope.CatalogueTable, "Candidate registrar"),
            CheckReach.Key(Scope.MatrixTable, "Candidate registrar"),

            // 12.6, the comparison files.
            CheckReach.Key(Scope.CatalogueTable, "Comparison files"),
            CheckReach.Key(Scope.MatrixTable, "Comparison files"),

            // 6.11, the report exporter, and the harness's own matrix row.
            CheckReach.Key(Scope.CatalogueTable, "Report exporter"),
            CheckReach.Key(Scope.MatrixTable, "Report exporter"),
            CheckReach.Key(Scope.MatrixTable, "Verification harness"),

            // 6.9, the theme research runner.
            CheckReach.Key(Scope.CatalogueTable, "Theme research runner"),
            CheckReach.Key(Scope.MatrixTable, "Theme research runner"),

            // 6.8, the research runner.
            CheckReach.Key(Scope.CatalogueTable, "Research runner"),
            CheckReach.Key(Scope.MatrixTable, "Research runner"),

            // 5.5, the forward returns and the news pulse.
            CheckReach.Key(Scope.CatalogueTable, "Forward return filler"),
            CheckReach.Key(Scope.CatalogueTable, "News pulse counter"),
            CheckReach.Key(Scope.CatalogueTable, "Night close"),
            CheckReach.Key(Scope.MatrixTable, "Forward return filler"),
            CheckReach.Key(Scope.MatrixTable, "News pulse counter"),
            CheckReach.Key(Scope.MatrixTable, "Night close"),

            // 12.6's correction, the news labeller.
            CheckReach.Key(Scope.CatalogueTable, "News labeller"),
            CheckReach.Key(Scope.MatrixTable, "News labeller"),
            // The store's copy, on the operator's ruling of 2026-10-02.
            CheckReach.Key(Scope.CatalogueTable, "Store backup"),
            CheckReach.Key(Scope.MatrixTable, "Store backup"),

            // 13.1, the family lister.
            CheckReach.Key(Scope.CatalogueTable, "Family lister"),
            CheckReach.Key(Scope.MatrixTable, "Family lister"),

            // 13.2, the family evaluator.
            CheckReach.Key(Scope.CatalogueTable, "Family evaluator"),
            CheckReach.Key(Scope.MatrixTable, "Family evaluator"),

            // 13.9, the family recorder.
            CheckReach.Key(Scope.CatalogueTable, "Family recorder"),
            CheckReach.Key(Scope.MatrixTable, "Family recorder"),

            // 14.3, the heavyweight book.
            CheckReach.Key(Scope.CatalogueTable, "Heavyweight book"),
            CheckReach.Key(Scope.MatrixTable, "Heavyweight book"),

            // 15.1's second half, the index families.
            CheckReach.Key(Scope.CatalogueTable, "Index families"),
            CheckReach.Key(Scope.MatrixTable, "Index families"),

            // 15.4, the sweep answers.
            CheckReach.Key(Scope.CatalogueTable, "Sweep answers"),
            CheckReach.Key(Scope.MatrixTable, "Sweep answers"),
            CheckReach.Key(Scope.CatalogueTable, "Member reader"),
            CheckReach.Key(Scope.MatrixTable, "Member reader"),

            // 14.6, the estimates fetcher.
            CheckReach.Key(Scope.CatalogueTable, "Estimates fetcher"),
            CheckReach.Key(Scope.MatrixTable, "Estimates fetcher"),

            // 16.1, the decision cards and the rule recorder.
            CheckReach.Key(Scope.CatalogueTable, "Decision cards"),
            CheckReach.Key(Scope.MatrixTable, "Decision cards"),
            CheckReach.Key(Scope.CatalogueTable, "Rule cards"),
            CheckReach.Key(Scope.MatrixTable, "Rule cards"),
            CheckReach.Key(Scope.CatalogueTable, "Match check"),
            CheckReach.Key(Scope.MatrixTable, "Match check"),
            CheckReach.Key(Scope.CatalogueTable, "Rule recorder"),

            // 17.3, the setup ledger and the filings refresher.
            CheckReach.Key(Scope.CatalogueTable, "Setup ledger"),
            CheckReach.Key(Scope.MatrixTable, "Setup ledger"),
            CheckReach.Key(Scope.CatalogueTable, "Filings refresher"),
            CheckReach.Key(Scope.MatrixTable, "Filings refresher"),
            CheckReach.Key(Scope.MatrixTable, "Rule recorder"),

            // 17.9, the apply step and the live alarm.
            CheckReach.Key(Scope.CatalogueTable, "Loop apply"),
            CheckReach.Key(Scope.MatrixTable, "Loop apply"),
            CheckReach.Key(Scope.CatalogueTable, "Live alarm reader"),
            CheckReach.Key(Scope.MatrixTable, "Live alarm reader"),

            // 17.10, the monthly run.
            CheckReach.Key(Scope.CatalogueTable, "Monthly run"),
            CheckReach.Key(Scope.MatrixTable, "Monthly run"),

            // 17.4, the walk-forward tester.
            CheckReach.Key(Scope.CatalogueTable, "Walk-forward tester"),
            CheckReach.Key(Scope.MatrixTable, "Walk-forward tester"),

            // 21.3, the score audit.
            CheckReach.Key(Scope.CatalogueTable, "Score audit"),
            CheckReach.Key(Scope.MatrixTable, "Score audit"),

            // 21.14, the drift surprises check.
            CheckReach.Key(Scope.CatalogueTable, "Drift surprises"),
            CheckReach.Key(Scope.MatrixTable, "Drift surprises"),

            // 16.3, the taken trades' follower.
            CheckReach.Key(Scope.CatalogueTable, "Taken follower"),
            CheckReach.Key(Scope.MatrixTable, "Taken follower"),

            // The market switches' ruling of 2026-10-03, the market series fetcher.
            CheckReach.Key(Scope.CatalogueTable, "Market series fetcher"),
            CheckReach.Key(Scope.MatrixTable, "Market series fetcher"),

            // 14.1, the family replay.
            CheckReach.Key(Scope.CatalogueTable, "Family replay"),
            CheckReach.Key(Scope.MatrixTable, "Family replay"),

            // 5.4, tonight's list.
            CheckReach.Key(Scope.CatalogueTable, "Shortlist builder"),
            CheckReach.Key(Scope.MatrixTable, "Shortlist builder"),

            // 5.3, the facts file.
            CheckReach.Key(Scope.CatalogueTable, "Facts assembler"),
            CheckReach.Key(Scope.CatalogueTable, "Change detector"),
            CheckReach.Key(Scope.MatrixTable, "Facts assembler"),
            CheckReach.Key(Scope.MatrixTable, "Change detector"),

            // 5.2, the move annotator.
            CheckReach.Key(Scope.CatalogueTable, "Move annotator"),
            CheckReach.Key(Scope.MatrixTable, "Move annotator"),

            CheckReach.Key(Scope.CatalogueTable, "Membership loader"),
            CheckReach.Key(Scope.MatrixTable, "Membership loader"),
            CheckReach.Key(Scope.MatrixTable, "Migration runner"),
            CheckReach.Key(Scope.CatalogueTable, "Backfill"),
            CheckReach.Key(Scope.MatrixTable, "Backfill"),
            CheckReach.Key(Scope.CatalogueTable, "Read API"),
            CheckReach.Key(Scope.MatrixTable, "Read API"),
            CheckReach.Key(Scope.CatalogueTable, "Mark renderer"),
            CheckReach.Key(Scope.MatrixTable, "Mark renderer"),
            CheckReach.Key(Scope.CatalogueTable, "Single page app"),
            CheckReach.Key(Scope.MatrixTable, "Single page app"),
            CheckReach.Key(Scope.CatalogueTable, "Bar fetcher"),
            CheckReach.Key(Scope.MatrixTable, "Bar fetcher"),
            CheckReach.Key(Scope.CatalogueTable, "Indicator engine"),
            CheckReach.Key(Scope.MatrixTable, "Indicator engine"),
            CheckReach.Key(Scope.CatalogueTable, "Corporate action checker"),
            CheckReach.Key(Scope.MatrixTable, "Corporate action checker"),
            CheckReach.Key(Scope.CatalogueTable, "Swing finder"),
            CheckReach.Key(Scope.MatrixTable, "Swing finder"),
            CheckReach.Key(Scope.CatalogueTable, "Volume profile builder"),
            CheckReach.Key(Scope.MatrixTable, "Volume profile builder"),
            CheckReach.Key(Scope.CatalogueTable, "Level builder"),
            CheckReach.Key(Scope.MatrixTable, "Level builder"),
            // 6.1, the fundamentals fetcher: its catalogue row and its matrix row,
            // reconciled against the class's own declaration in both directions.
            CheckReach.Key(Scope.CatalogueTable, "Fundamentals fetcher"),
            CheckReach.Key(Scope.MatrixTable, "Fundamentals fetcher"),
            // 6.7, the spend cap, and the run log's row it makes true.
            CheckReach.Key(Scope.CatalogueTable, "Spend cap"),
            CheckReach.Key(Scope.MatrixTable, "Spend cap"),
            CheckReach.Key(Scope.CatalogueTable, "Run log"),
            // 6.6, the prose writer.
            CheckReach.Key(Scope.CatalogueTable, "Prose writer"),
            CheckReach.Key(Scope.MatrixTable, "Prose writer"),
            // 6.5, the staleness judge.
            CheckReach.Key(Scope.CatalogueTable, "Staleness judge"),
            CheckReach.Key(Scope.MatrixTable, "Staleness judge"),
            // 6.4, the claim checker, whose catalogue row was repaired to name the
            // theme store SCHEMA and the matrix already gave it.
            CheckReach.Key(Scope.CatalogueTable, "Claim checker"),
            CheckReach.Key(Scope.MatrixTable, "Claim checker"),
            CheckReach.Key(Scope.CatalogueTable, "Calendar fetcher"),
            CheckReach.Key(Scope.MatrixTable, "Calendar fetcher"),
            CheckReach.Key(Scope.CatalogueTable, "Trend classifier"),
            CheckReach.Key(Scope.MatrixTable, "Trend classifier"),
            CheckReach.Key(Scope.CatalogueTable, "Ladder builder"),
            CheckReach.Key(Scope.MatrixTable, "Ladder builder"),
        ]);

    static IReadOnlyList<ArchitectureTable> Tables() =>
        ArchitectureTables.In(File.ReadAllText(Repository.Architecture));

    static ArchitectureTable Table(string heading) =>
        Tables().Single(table => table.Heading == heading);

    // Section 7's rows: Component, Layer, Runs, Reads, Writes, What it does.
    internal sealed record CatalogueRow(string Component, string Layer, string Reads, string Writes);

    internal static IReadOnlyList<CatalogueRow> Catalogue() =>
        Table(Scope.CatalogueTable).Body
            .Where(row => row.Count >= 5 && row[0].Length > 0)
            .Select(row => new CatalogueRow(row[0], row[1], row[3], row[4]))
            .ToArray();

    [Fact]
    public void EveryMatrixColumnIsAStoreAndEveryStoreHasAColumn()
    {
        var header = Table(Scope.MatrixTable).Rows[0];
        var columns = header.Skip(1).Where(cell => cell.Length > 0).ToArray();

        Assert.True(columns.Length >= 11, $"Read {columns.Length} matrix columns, expected at least 11.");

        // Forwards: every column maps to at least one store, and StoresIn throws
        // on one that does not, so an added column fails rather than being read
        // as a row touching nothing.
        var mapped = columns.SelectMany(ComponentVocabulary.StoresIn).Distinct().ToArray();

        // Backwards: every store has a column, except the ones declared not to.
        var missing = Enum.GetValues<DataStore>()
            .Except(mapped)
            .Except(ComponentVocabulary.WithoutAColumn)
            .ToArray();

        Assert.Empty(missing);

        // And every store is a table SCHEMA describes, both ways, which is what
        // makes the enum the shared vocabulary rather than a third one.
        var declared = StoreSchema.DeclaredTables(Corpus.Read("docs/SCHEMA.md"));

        Assert.True(declared.Count >= 15, $"Read {declared.Count} tables from SCHEMA, expected at least 15.");

        var names = Enum.GetValues<DataStore>().Select(ComponentVocabulary.TableName).ToArray();

        Assert.Empty(names.Except(declared, StringComparer.Ordinal));
        Assert.Empty(declared.Except(names, StringComparer.Ordinal));
    }

    [Fact]
    public void EveryCatalogueTermResolvesAndEveryLexiconTermIsUsed()
    {
        var catalogue = Catalogue();

        Assert.True(catalogue.Count >= 25, $"Read {catalogue.Count} catalogue rows, expected at least 25.");

        var unresolved = catalogue
            .SelectMany(row => new[] { row.Reads, row.Writes }
                .SelectMany(cell => ComponentVocabulary.Read(cell).Unresolved)
                .Select(term => $"{row.Component}: '{term}'"))
            .ToArray();

        // Nothing is unresolved. Until 4.0 this assertion permitted between one
        // and six unresolved calendar reads and asserted that every unresolved
        // term was one of them, because four components read a store SCHEMA did
        // not declare and nothing wrote, which is contradiction E. 4.0 gave the
        // calendar a table, an owner, a column and a fetcher, so the exemption
        // went with the contradiction rather than outliving it.
        //
        // The calendar is still named here, in the other direction: it now has
        // to resolve, so deleting the table or the alias fails this rather than
        // returning the check to the state it was allowed to be in.
        Assert.Empty(unresolved);
        Assert.Contains(
            catalogue,
            row => row.Reads.Contains("calendar", StringComparison.OrdinalIgnoreCase)
                && ComponentVocabulary.Read(row.Reads).Stores.Contains(DataStore.Calendar));

        // The other direction. A phrase the lexicon carries that no cell uses is
        // a translation nobody keeps current.
        var text = string.Join(" | ", catalogue.SelectMany(row => new[] { row.Reads, row.Writes }));

        var unused = ComponentVocabulary.Lexicon()
            .Where(phrase => !text.Contains(phrase, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.Empty(unused);
    }

    [Fact]
    public void EveryDeclaringTypeHasACatalogueRowAndDeclaresWhatItLists()
    {
        var components = ShippedComponents.All();
        var catalogue = Catalogue();

        Assert.True(components.Count >= 1, $"Found {components.Count} declaring components, expected at least 1.");

        var faults = new List<string>();

        foreach (var component in components)
        {
            var row = catalogue.FirstOrDefault(entry => Matches(entry.Component, component.Name));

            if (row is null)
            {
                faults.Add(
                    $"{component.Name} declares a ComponentAccess and section 7 carries no row of " +
                    "that name. A component the catalogue does not list is one the matrix asserts " +
                    "nothing about.");

                continue;
            }

            var reads = ComponentVocabulary.Read(row.Reads);
            var writes = ComponentVocabulary.Read(row.Writes);

            foreach (var touch in component.Access.Stores)
            {
                var wanted = touch.Touch.HasFlag(Touch.Read) ? reads.Stores : [];
                var written = touch.Touch is not Touch.Read and not Touch.None;

                if (touch.Touch.HasFlag(Touch.Read) && !wanted.Contains(touch.Store))
                {
                    faults.Add($"{component.Name} declares it reads {touch.Store} and its Reads cell does not list it.");
                }

                // The run log is the exception the catalogue states once rather
                // than in every row: its own Reads cell says "every component
                // appends", and no component's Writes cell lists it. The matrix
                // fills the column for each of them, and that is where the claim
                // is asserted.
                if (written && touch.Store != DataStore.RunLog && !writes.Stores.Contains(touch.Store))
                {
                    faults.Add($"{component.Name} declares it writes {touch.Store} and its Writes cell does not list it.");
                }
            }

            foreach (var store in writes.Stores.Where(store => store != DataStore.RunLog && component.Access.On(store) is Touch.None or Touch.Read))
            {
                faults.Add($"{row.Component}'s Writes cell lists {store} and the class declares no write to it.");
            }

            foreach (var feed in reads.Feeds.Where(feed => !component.Access.Feeds.Contains(feed)))
            {
                faults.Add($"{row.Component}'s Reads cell lists {feed} and the class does not declare it.");
            }

            foreach (var feed in component.Access.Feeds.Where(feed => !reads.Feeds.Contains(feed)))
            {
                faults.Add($"{component.Name} declares it reads {feed} and its Reads cell does not list it.");
            }
        }

        Assert.Empty(faults);
    }

    [Fact]
    public void EveryDeclarationMatchesItsMatrixRowCellByCellIncludingTheBlanks()
    {
        var matrix = Table(Scope.MatrixTable);
        var header = matrix.Rows[0].Skip(1).Where(cell => cell.Length > 0).ToArray();
        var components = ShippedComponents.All();

        var faults = new List<string>();
        var cells = 0;
        var blanks = 0;

        foreach (var component in components)
        {
            var row = matrix.Body.FirstOrDefault(entry => entry.Count > 0 && Matches(entry[0], component.Name));

            if (row is null)
            {
                faults.Add($"{component.Name} has no row in the read and write matrix.");

                continue;
            }

            for (var index = 0; index < header.Length && index + 1 < row.Count; index++)
            {
                var stores = ComponentVocabulary.StoresIn(header[index]);
                var cell = row[index + 1];
                var claimsRead = cell.Contains('R', StringComparison.Ordinal);
                var claimsWrite = cell.Contains('W', StringComparison.Ordinal);

                var declaredRead = stores.Any(store => component.Access.On(store).HasFlag(Touch.Read));
                var declaredWrite = stores.Any(store => component.Access.On(store) is not (Touch.None or Touch.Read));

                cells++;

                if (!claimsRead && !claimsWrite)
                {
                    blanks++;
                }

                if (claimsRead != declaredRead)
                {
                    faults.Add($"{component.Name}, {header[index]}: the matrix says {(claimsRead ? "R" : "no read")} and the class declares {(declaredRead ? "a read" : "none")}.");
                }

                if (claimsWrite != declaredWrite)
                {
                    faults.Add($"{component.Name}, {header[index]}: the matrix says {(claimsWrite ? "W" : "no write")} and the class declares {(declaredWrite ? "a write" : "none")}.");
                }
            }
        }

        Assert.Empty(faults);

        // Two scopes. The cells compared is the population carrying the property
        // and the blanks among them are what section 16 says are asserted as
        // much as the filled ones, so both are stated.
        Assert.True(cells >= 11, $"Compared {cells} matrix cells against a declaration, expected at least 11.");
        Assert.True(blanks >= 9, $"{blanks} of those cells are blank, expected at least 9.");
    }

    [Fact]
    public void EveryDeclaredWriteMatchesSchemaOwnershipAndTheCodeBehindIt()
    {
        var declared = StoreWrites.Declared();
        var components = ShippedComponents.All();
        var sources = Repository.SourceFiles();

        var faults = new List<string>();
        var checkedWrites = 0;

        foreach (var component in components)
        {
            var file = sources.FirstOrDefault(path =>
                Path.GetFileNameWithoutExtension(path) == component.Name);

            var statements = file is null ? [] : StoreWrites.WritesIn(File.ReadAllText(file));

            foreach (var touch in component.Access.Stores)
            {
                var table = ComponentVocabulary.TableName(touch.Store);

                foreach (var operation in new[] { SourceStatements.Insert, SourceStatements.Update, SourceStatements.Delete })
                {
                    if (!touch.Touch.HasFlag(Enum.Parse<Touch>(operation)))
                    {
                        continue;
                    }

                    checkedWrites++;

                    if (!StoreWrites.AnyComponentMay(table, operation)
                        && !declared.Any(row => row.Table == table && row.Operation == operation && row.Owner == component.Name))
                    {
                        faults.Add($"{component.Name} declares {operation} on {table} and SCHEMA does not give it that.");
                    }

                    if (!statements.Any(write => write.Operation == operation && write.Table.Equals(table, StringComparison.OrdinalIgnoreCase)))
                    {
                        faults.Add($"{component.Name} declares {operation} on {table} and its source carries no statement that does.");
                    }
                }
            }
        }

        Assert.Empty(faults);
        Assert.True(checkedWrites >= 2, $"Checked {checkedWrites} declared writes, expected at least 2.");
    }

    // The direction a declaration cannot give by itself: what a component's own queries read,
    // held to what it declares it reads. A read the code makes and the declaration leaves out
    // passes every assertion above, because each of them starts from the declaration, and the
    // catalogue row and the matrix row are then written from the same declaration.
    //
    // The population is the queries in the file named after the component. A read made through
    // a helper in another file is outside it.
    [Fact]
    public void EveryTableAComponentsOwnQueriesReadIsOneItDeclaresItReads()
    {
        var components = ShippedComponents.All();
        var sources = Repository.SourceFiles();
        var tables = Enum.GetValues<DataStore>()
            .ToDictionary(ComponentVocabulary.TableName, store => store, StringComparer.OrdinalIgnoreCase);

        var faults = new List<string>();
        var files = 0;
        var reads = 0;

        foreach (var component in components)
        {
            var file = sources.FirstOrDefault(path =>
                Path.GetFileNameWithoutExtension(path) == component.Name);

            if (file is null)
            {
                continue;
            }

            files++;

            foreach (var read in SourceStatements.ReadsIn(File.ReadAllText(file)))
            {
                if (!tables.TryGetValue(read.Table, out var store))
                {
                    continue;
                }

                reads++;

                if (!component.Access.On(store).HasFlag(Touch.Read))
                {
                    faults.Add($"{component.Name} reads {read.Table} and declares no read of it, in: {read.Statement}");
                }
            }
        }

        Assert.True(faults.Count == 0, string.Join("\n", faults));

        // Two scopes, stated in advance. The files read are context; the reads found are the
        // population carrying the property, and a reader that found none would pass above.
        Assert.True(files >= 20, $"Read the queries of {files} component file(s), expected at least 20.");
        Assert.True(reads >= 100, $"Found {reads} read(s) of a table in them, expected at least 100.");
    }

    // The verdict sums' queries stand across their own folder and none in the file named after them, so the assertion above reads
    // none of theirs: every table a query of the folder reads, and every one the releases' reader reads for a source of the
    // folder that calls it, is one the sums declare.
    [Fact]
    public void EveryTableTheVerdictSumsFolderReadsIsOneTheVerdictSumsDeclare()
    {
        const string Folder = "src/EquityBrief.Worker/Verdicts/";
        const string Releases = "ReleaseReadings";

        var sources = Repository.SourceFiles();
        var tables = Enum.GetValues<DataStore>().ToDictionary(ComponentVocabulary.TableName, store => store, StringComparer.OrdinalIgnoreCase);
        var declared = ShippedComponents.All().Single(component => component.Name == nameof(Worker.Verdicts.VerdictSums)).Access;
        var folder = sources.Where(path => path.Replace('\\', '/').Contains(Folder, StringComparison.Ordinal)).ToArray();
        var release = sources.Single(path => Path.GetFileName(path) == Releases + ".cs");

        Assert.Single(ShippedComponents.All(), component => folder.Any(path => Path.GetFileNameWithoutExtension(path) == component.Name));

        var read = folder
            .SelectMany(path => SourceStatements.ReadsIn(File.ReadAllText(path)).Select(one => (one.Table, By: Path.GetFileName(path))))
            .Concat(folder.Where(path => File.ReadAllText(path).Contains(Releases + ".", StringComparison.Ordinal))
                .SelectMany(path => SourceStatements.ReadsIn(File.ReadAllText(release)).Select(one => (one.Table, By: Path.GetFileName(path) + " through " + Releases))))
            .Where(one => tables.ContainsKey(one.Table))
            .Select(one => (Store: tables[one.Table], one.By))
            .Distinct()
            .ToArray();

        Assert.Equal([], read.Where(one => !declared.On(one.Store).HasFlag(Touch.Read)).Select(one => $"{one.By} reads {one.Store}").Order(StringComparer.Ordinal));

        // The population: the folder's sources, and the stores read, the five an earlier declaration left out among them.
        Assert.True(folder.Length >= 12, $"Read {folder.Length} source(s) of the verdict sums' folder, expected at least 12.");
        Assert.True(read.Select(one => one.Store).Distinct().Count() >= 20, $"Found {read.Select(one => one.Store).Distinct().Count()} store(s) read in them, expected at least 20.");
        Assert.Subset(read.Select(one => one.Store).ToHashSet(), new HashSet<DataStore> { DataStore.FiledFact, DataStore.LongFact, DataStore.ReleaseDocument, DataStore.ReleaseReading, DataStore.ReadingPin });
    }

    // Every store that holds a pick, a buy or a sale of a strategy's or of its account's. The picker's own and the operator's marked
    // trades stand in stores of their own, which no order's news holds back.
    static readonly DataStore[] BuysAndSales =
    [
        DataStore.RulePick,
        DataStore.TradeFill,
        DataStore.AccountFill,
        DataStore.RangeFill,
        DataStore.FamilyTrade,
        DataStore.IndexFamilyTrade,
        DataStore.IndexRuleTrade,
        DataStore.DipTrade,
        DataStore.QualityHolding,
        DataStore.ImprovingTrade,
        DataStore.HeavyweightHolding,
        DataStore.HeavyweightRuleHolding,
        DataStore.IndexHeavyweightHolding,
        DataStore.IndexHeavyweightRuleHolding,
    ];

    // The one page source that asks for the accounts with no news read, which a strategy's own page sets its account beside. Two more
    // pages read them through it, the case for promotion and the Improvement loop, because no morning reads a variant's orders.
    // see: Each strategy runs on paper without the news check beside its account
    const string SetBesideTheAccounts = "ReadApi.NewsCheck.cs";

    // What a page's source reads of those by itself, or asks of the reader as though no order's news were read.
    static IEnumerable<string> ReadPastTheAccounts(string name, string source)
    {
        var tables = BuysAndSales.Select(ComponentVocabulary.TableName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return SourceStatements.ReadsIn(source).Where(read => tables.Contains(read.Table)).Select(read => $"{name} reads {read.Table}")
            .Concat(SourceStatements.WithoutComments(source).Contains(nameof(Data.PaperReads.WithoutTheNewsCheck), StringComparison.Ordinal) ? [$"{name} asks for the accounts without the check"] : [])
            .Distinct();
    }

    // Every page answers a buy and a sale through the one reader the accounts are worked from, which lays what the news kept an account
    // from over its strategy's own record. A page with a query of its own would draw the buy the account never made.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    [Fact]
    public void NoPageReadsAPickABuyOrASaleButThroughTheOneReaderOfTheAccounts()
    {
        var pages = Repository.SourceFiles()
            .Where(path => path.Replace('\\', '/') is var file && (file.Contains("/EquityBrief.Api/", StringComparison.Ordinal) || file.Contains("/EquityBrief.Web/", StringComparison.Ordinal)))
            .Select(path => (Name: Path.GetFileName(path), Source: File.ReadAllText(path)))
            .ToArray();

        Assert.Equal([SetBesideTheAccounts + " asks for the accounts without the check"], pages.SelectMany(page => ReadPastTheAccounts(page.Name, page.Source)).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["Program.cs", "Program.cs"],
            pages.Where(page => page.Name != SetBesideTheAccounts)
                .SelectMany(page => Enumerable.Repeat(page.Name, SourceStatements.WithoutComments(page.Source).Split(nameof(EquityBrief.Api.Reading.ReadApi.PaperWorkedWithoutTheNewsAsync)).Length - 1)));

        // The population: the pages' sources, and the queries they do make of other stores, so the reader is seen to read them.
        Assert.True(pages.Length >= 150, $"Read {pages.Length} source(s) of the pages, expected at least 150.");
        Assert.True(pages.Sum(page => SourceStatements.ReadsIn(page.Source).Count) >= 100, "Found fewer than 100 reads of a table in the pages' sources.");

        // The one reader does read each of them.
        var reader = Repository.SourceFiles().Where(path => Path.GetFileName(path).StartsWith(nameof(Data.PaperReads), StringComparison.Ordinal)).SelectMany(path => SourceStatements.ReadsIn(File.ReadAllText(path))).Select(read => read.Table).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Equal([], BuysAndSales.Select(ComponentVocabulary.TableName).Where(table => !reader.Contains(table)));
    }

    [Fact]
    public void APageWithItsOwnQueryOfABuyOrAskingForTheAccountsWithoutTheCheckIsNamed()
    {
        const string Planted = """
            // SELECT fill FROM quality_holding is what this page must not do
            const string A = @"SELECT c.ticker, t.fill FROM decision_card c LEFT JOIN trade_fill t ON t.ticker = c.ticker;";
            const string B = @"SELECT ticker, bought_on FROM improving_trade WHERE index_code = $index;";
            var reads = new PaperReads(databaseFile) { WithoutTheNewsCheck = true };
            """;

        Assert.Equal(
            ["Planted.cs asks for the accounts without the check", "Planted.cs reads improving_trade", "Planted.cs reads trade_fill"],
            ReadPastTheAccounts("Planted.cs", Planted).Order(StringComparer.Ordinal));
        Assert.Empty(ReadPastTheAccounts("Clean.cs", """const string A = @"SELECT ticker FROM decision_card WHERE session_date = $night;"; // WithoutTheNewsCheck"""));
    }

    [Fact]
    public void TheReadReaderFindsEachFormAQueryReadsInAndLeavesTheRestAlone()
    {
        // Permanent, over constructed source, so the assertion above is not passing over a reader
        // that finds nothing or finds prose.
        const string Constructed = """
            const string A = @"SELECT a FROM bar b JOIN ladder d ON d.ticker = b.ticker LEFT JOIN level l ON 1;";
            const string B = @"SELECT x FROM listing l, facts f, json_each(l.reasons) c WHERE 1;";
            const string C = @"DELETE FROM swing WHERE ticker IN (SELECT ticker FROM membership);";
            const string D = @"INSERT INTO move (ticker) SELECT ticker FROM indicator;";
            const string E = @"WITH ranked AS (SELECT * FROM calendar) SELECT * FROM ranked;";
            // SELECT nothing FROM run_log
            const string F = "the figure came from news_pulse, as stored";
            const string G = @"DELETE FROM volume_profile WHERE as_of < $oldest;";
            """;

        // Found: a FROM and every JOIN with their aliases, a FROM's comma list, a subquery inside
        // a delete and a select feeding an insert. The common table expression's own name is
        // returned too, and is not a table, which is why the caller keeps only the tables.
        Assert.Equal(
            ["bar", "calendar", "facts", "indicator", "ladder", "level", "listing", "membership", "ranked"],
            SourceStatements.ReadsIn(Constructed).Select(read => read.Table).Distinct().Order(StringComparer.Ordinal));

        // Left alone: the table a delete takes rows from, a function in a FROM list, a comment,
        // and a sentence in a string that selects nothing.
        Assert.DoesNotContain(SourceStatements.ReadsIn(Constructed), read =>
            read.Table is "swing" or "volume_profile" or "json_each" or "run_log" or "news_pulse" or "move");

        // The reader's stated limit: a table listed after a function in one FROM list is not
        // read, because the list is read up to the first entry that is not a table.
        Assert.DoesNotContain(
            SourceStatements.ReadsIn(@"const string H = @""SELECT x FROM listing l, json_each(l.reasons) c, facts f;"";"),
            read => read.Table == "facts");
    }

    [Fact]
    public void EveryComponentThatWritesAppendsToTheRunLogAndNoneThatWritesNothingDoes()
    {
        // The run log's catalogue row, from 6.7: every component that writes appends,
        // read over the declarations in both directions. A component changing a store
        // and leaving no row of its own is a night nobody can read back, and a
        // component declaring a run log touch while its catalogue row says it writes
        // nothing is a row that contradicts its class.
        var components = ShippedComponents.All();
        var catalogue = Catalogue();

        Assert.True(components.Count >= 20, $"Read {components.Count} declaring components, expected at least 20.");

        var faults = new List<string>();
        var silent = new List<string>();

        foreach (var component in components)
        {
            var writes = component.Access.Stores.Any(touch => touch.Store != DataStore.RunLog && touch.Touch is not Touch.Read and not Touch.None);
            var appends = component.Access.On(DataStore.RunLog).HasFlag(Touch.Insert);

            if (writes && !appends)
            {
                faults.Add($"{component.Name} writes a store and declares no row of its own on the run log.");
            }

            if (!writes && !appends)
            {
                silent.Add(component.Name);

                var row = catalogue.Single(entry => Matches(entry.Component, component.Name));

                // Its Writes cell names no store: "none", or, for the exporter, a file the
                // person exporting keeps, which is not a store the run log's rule is about.
                if (ComponentVocabulary.Read(row.Writes) is var cell && (cell.Stores.Any() || cell.Unresolved.Any()))
                {
                    faults.Add($"{component.Name} declares no write and its Writes cell reads '{row.Writes}'.");
                }
            }
        }

        Assert.Empty(faults);

        // The eleven that write no store, stated in advance: the page, the renderer, the
        // trend classifier, which hands its label to the ladder builder, from 6.11 the
        // report exporter, whose file is kept wherever the person exporting chooses,
        // from 12.2 the filter counts, which print the shape counts and open the store read-only,
        // from 12.6 the comparison files, written to a folder the repository ignores, from 12.5 the
        // sweep history, which opens the store read-only and keeps its chunks and its report in a folder beside it,
        // and the sweep's point-in-time check, which reads scratch stores of its own the night's components wrote,
        // from 20.3 the release accuracy report, which prints its figures and writes nothing, from 20.5 the local
        // comparison, which opens the store read-only and writes its figures to a file under the data root, and from
        // 21.3 the score audit, which reads the setups and the stored models and writes its page under the data root, and
        // from 21.14 the drift surprises check, which prints what it reads and writes nothing, and from 23.1 the history end
        // filings, which keep the archive's answers in a folder the command names, and from 23.3 the long schedule filings
        // and the long day files, which keep the trust's filings and the provider's day files and lists in the long history's
        // folder the command names, and from 23.6 the long history reader and the long ledger reader, and from 23.9 the
        // sector splits reader, which read the store and write nothing, and the paper reads, the one reader Paper trading's
        // accounts are read through, which writes nothing, and from 24.35 the pullback search, which reads the register and
        // has the one tester walk and write its lines, writing nothing of its own, and from the 24.47 correction the merge guard,
        // which reads the machine's processes and the run log and writes nothing, and the shared account test, which opens the
        // store read-only and keeps its picks and its tables in a folder under the data root.
        Assert.Equal(["ComparisonFiles", "DriftSurprises", "FilterCounts", "HistoryEndFilings", "LocalComparison", "LongDayFiles", "LongFirstYearReader", "LongHistoryReader", "LongLedgerReader", "LongScheduleFilings", "MarkRenderer", "MergeGuard", "PaperReads", "PullbackSearch", "ReleaseAccuracy", "ReportExporter", "ScoreAudit", "SectorSplitsReader", "SharedAccountTest", "SinglePageApp", "SweepHistory", "SweepPointInTime", "TrendClassifier"], silent.Order(StringComparer.Ordinal));

        // And the row's own words, read off the document, are the words this holds.
        Assert.Equal(
            "every component that writes appends",
            Catalogue().Single(entry => entry.Component == "Run log").Reads);
    }

    [Fact]
    public void TheCatalogueRowsWithNoClassYetAreCounted()
    {
        // The direction that could not hold until the components were built, counted with the
        // narrowing named rather than left to read as coverage. It shrank by one per component
        // until 6.11 built the report exporter, and what is left is named: rows no shipped
        // class stands for, each for a reason of its own.
        var catalogue = Catalogue();
        var built = ShippedComponents.All().Select(component => component.Name).ToArray();

        var absent = catalogue
            .Where(row => !built.Any(name => Matches(row.Component, name)))
            .ToArray();

        Assert.True(absent.Length > 0, $"{absent.Length} catalogue rows have no class, which is context and not a pass.");
        Assert.Equal(catalogue.Count - built.Length, absent.Length);
        Assert.DoesNotContain(absent, row => row.Component == "Report exporter");
        Assert.Contains(absent, row => row.Component == "Verification harness");
    }

    [Fact]
    public void TheVerificationHarnessRowIsBlankAcrossTheMatrixAndTheStoresItOpensAreItsOwn()
    {
        // The harness is a catalogue row no shipped class stands for, so no declaration reads its
        // matrix row. The row is read against the catalogue's own words for what the harness
        // reads and writes, which name no store the matrix carries, and against the stores the
        // suite opens, each a temporary store outside the data root, which is the half of its
        // Reads cell that says it never opens one there.
        var row = Table(Scope.MatrixTable).Body.Single(entry => entry.Count > 1 && entry[0] == "Verification harness");

        Assert.True(row.Count >= 12, $"Read {row.Count - 1} cells in the harness's row, expected at least 11.");
        Assert.All(row.Skip(1), cell => Assert.Equal(string.Empty, cell));

        var catalogue = Catalogue().Single(entry => entry.Component == "Verification harness");

        Assert.Contains("never a store under the data root", catalogue.Reads, StringComparison.Ordinal);
        Assert.Empty(ComponentVocabulary.Read(catalogue.Reads).Stores);
        Assert.Empty(ComponentVocabulary.Read(catalogue.Writes).Stores);

        using var store = new TemporaryStore();

        Assert.StartsWith(Path.GetTempPath(), store.Root, StringComparison.OrdinalIgnoreCase);
        Assert.False(
            Path.GetFullPath(store.Root).StartsWith(Path.GetFullPath(Path.Combine(Repository.Root, "data")), StringComparison.OrdinalIgnoreCase),
            "A store the suite opens sits under the checkout's data root.");
    }

    [Fact]
    public async Task TheReplayRowIsBlankAcrossTheMatrixAndItsCopiesAreRefusedUnderTheDataRoot()
    {
        // The replay is a catalogue row no shipped class stands for, as the harness is: it reads and writes
        // two copies outside the data root, which SCHEMA says are not the store. The row is read against the
        // catalogue's words, and the half of its Reads cell saying it never writes the store under the data
        // root against the copy itself.
        var row = Table(Scope.MatrixTable).Body.Single(entry => entry.Count > 1 && entry[0] == "Replay over copies");

        Assert.True(row.Count >= 12, $"Read {row.Count - 1} cells in the replay's row, expected at least 11.");
        Assert.All(row.Skip(1), cell => Assert.Equal(string.Empty, cell));

        var catalogue = Catalogue().Single(entry => entry.Component == "Replay over copies");

        Assert.Contains("never the store under the data root", catalogue.Reads, StringComparison.Ordinal);
        Assert.Empty(ComponentVocabulary.Read(catalogue.Reads).Stores);
        Assert.Empty(ComponentVocabulary.Read(catalogue.Writes).Stores);
        Assert.DoesNotContain(ShippedComponents.All(), component => Matches("Replay over copies", component.Name));

        using var store = new TemporaryStore();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            EquityBrief.Worker.Replay.ReplayCopy.CopyAsync(store.DatabaseFile, store.Root, Path.Combine(store.Root, "replay")));
        Assert.False(Directory.Exists(Path.Combine(store.Root, "replay")), "A copy refused under the data root left a folder there.");
    }

    // Section 7 says a class of this exact name with spaces removed, which
    // literally yields Membershiploader. The comparison is on the space-stripped
    // form without case, and this says so rather than leaving a reader to find
    // out why the catalogue and the class disagree about a capital. A hyphen is
    // removed as a space is, since "Walk-forward tester" names WalkForwardTester.
    internal static string Key(string component) =>
        component.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);

    // Compared without case. Section 7 writes "Membership loader" and the class
    // is MembershipLoader, so the space-stripped forms differ by one capital and
    // an ordinal comparison finds no row at all.
    internal static bool Matches(string component, string typeName) =>
        string.Equals(Key(component), typeName, StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void TheCheckRefusesTheFourWaysADeclarationCanDisagree()
    {
        // Permanent proofs over constructed input, so none rests on the corpus
        // happening to be correct today.
        var reading = ComponentVocabulary.Read("membership, bar store");

        Assert.Equal([DataStore.Membership, DataStore.Bar], reading.Stores);
        Assert.Empty(reading.Unresolved);

        // A term nobody can place is reported rather than read as nothing.
        Assert.Single(ComponentVocabulary.Read("the widget store").Unresolved);

        // A feed is not a store, and is kept apart rather than absent.
        var feed = ComponentVocabulary.Read("index membership feed");

        Assert.Empty(feed.Stores);
        Assert.Equal([Feed.IndexMembership], feed.Feeds);

        // An empty declaration is a claim: it says the component touches nothing,
        // which is what the mark renderer's blank cells assert.
        Assert.Empty(Core.Components.ComponentAccess.Nothing.Stores);
        Assert.Equal(Touch.None, Core.Components.ComponentAccess.Nothing.On(DataStore.Bar));

        // And a column the matrix does not carry throws rather than mapping to
        // nothing, which is what stops a renamed column reading as a blank row.
        Assert.Throws<InvalidOperationException>(() => ComponentVocabulary.StoresIn("Widgets"));
    }

    // A count of a row's own parts, as a verdict note would state one: a number
    // standing next to the thing it counts. `8.3` and `section 14` are numbers
    // about something else and pass, which is why this reads the word beside the
    // number rather than the number alone.
    //
    // `one` is left out of the number words on purpose, and the limit is stated:
    // the notes use it as a determiner, as in the one reader or the one cell
    // width the table gives a mark, so a note meaning one cell as a count would
    // pass. Every count it has refused counted in twos and upward.
    //
    // A feed is a part of the row as a store is: the reads cell names both.
    // see: A verdict note states no count of the row's own parts
    static readonly Regex CountsTheRowsParts = new(
        @"\b(?:two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|(?<![\d.])\d+(?![\d.]))\b" +
        @"(?:(?:\s+[A-Za-z']+)?\s+(?:cells?|stores?|columns?|feeds?)\b|\s+(?:reads?|written)\b)",
        RegexOptions.IgnoreCase);

    [Fact]
    public void NoVerdictNoteStatesACountOfTheRowItDescribes()
    {
        // The 8.0 ruling. A count typed into a note is read against nothing: the
        // phase report prints it whatever the row holds, which is how the read
        // API's note counted reads a later checkpoint had already added to and
        // how two notes counted blank cells over rows that had grown. The count
        // lives in the row, where the row is the only thing that can change it.
        var notes = Scope.Notes.Concat(PhaseReport.PlacementNotes).ToArray();

        // The population, stated in advance and as context rather than as the
        // property: how many notes there are is a fact about how much is built.
        // What carries the property is that none of them counts.
        Assert.True(notes.Length >= 300, $"Read {notes.Length} verdict note(s), expected at least 300.");

        var counting = notes.Where(note => CountsTheRowsParts.IsMatch(note)).ToArray();

        Assert.Empty(counting);

        // The matcher, shown to refuse the three shapes the ruling found and to
        // leave a checkpoint, a section, a step and a determiner alone. Without
        // this a matcher that matched nothing would pass the assertion above over
        // every note in the map.
        Assert.All(
            new[] { "eleven cells", "12 read", "all thirteen cells are blank", "the four stores it reads", "the table's nine columns", "the class declares the two feeds it reads" },
            counted => Assert.True(CountsTheRowsParts.IsMatch(counted), $"'{counted}' states a count and was not refused."));

        Assert.All(
            new[] { "repaired at 4.0", "section 14", FormattableString.Invariant($"step {17}"), "8.3", "the one reader", "one call, stores no row", "twenty at most are drawn", "both feeds it reads" },
            allowed => Assert.False(CountsTheRowsParts.IsMatch(allowed), $"'{allowed}' is not a count of a row's parts and was refused."));
    }

    // A worker verb a document names and the worker does not dispatch is a
    // behaviour promised to a person with nothing behind it. The 8.6 correction
    // found one: the catalogue said a rule version's window opens through its
    // own verb, the component's methods existed, and no command line reached them,
    // while every check that read the row was reading its stores. A verb is read
    // however the specs write it, in code markup, backticks or bare, as a verb or
    // as a command, and a dispatch arm however it matches.
    [Fact]
    public void EveryWorkerVerbTheDocumentsNameIsDispatchedAndShownAndEveryDispatchedVerbIsInTheHelp()
    {
        var program = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Program.cs"));
        var dispatched = DispatchedVerbs(program);

        // The population, stated: the six the worker carries from 8.6.
        Assert.True(dispatched.Count >= 6, $"Read {dispatched.Count} dispatched verb(s), expected at least 6.");

        var mentions = new[] { "docs/ARCHITECTURE.html", "docs/SCHEMA.md", "docs/BUILD_PLAN.md" }
            .SelectMany(spec => VerbsNamedIn(Corpus.Read(spec)))
            .ToArray();
        var named = mentions.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

        Assert.True(mentions.Length >= 6, $"Read {mentions.Length} mention(s) of a worker verb in the specs, expected at least 6.");
        Assert.True(named.Length >= 3, $"Read {named.Length} verb(s) the specs name, expected at least 3.");

        // Every verb a component's row says a person or a page runs is one the
        // worker dispatches, and the runbook shows its command line.
        Assert.Empty(named.Except(dispatched, StringComparer.Ordinal));

        var runbook = Corpus.Read("docs/RUNBOOK.md");

        Assert.DoesNotContain(named, verb => !ShownIn(runbook, verb));

        // And the help the worker prints with no verb names every verb it
        // dispatches and says how many there are.
        var help = HelpText(program);

        Assert.DoesNotContain(dispatched, verb => !help.Contains($"'{verb}", StringComparison.Ordinal));
        Assert.Contains($"{CountWord(dispatched.Count)} are built", help, StringComparison.Ordinal);

        // The readers, over constructed text, so none of the assertions above
        // passes by reading nothing.
        const string Constructed = """
            return (args.Length > 0 ? args[0] : string.Empty) switch
            {
                "alpha" => A(),
                "beta" => await B(args),
                _ => NoVerb(),
            };
            static int NoVerb()
            {
                Console.Error.WriteLine("Two are built: 'alpha' does a thing and 'beta' another.");
                return 1;
            }
            """;

        Assert.Equal(["alpha", "beta"], DispatchedVerbs(Constructed));
        Assert.Contains("'beta' another", HelpText(Constructed), StringComparison.Ordinal);
        Assert.Equal(
            ["delta", "epsilon", "eta", "gamma", "iota", "research", "theta", "zeta"],
            VerbsNamedIn("<td>through the worker's <code>gamma</code> verb, the <code>research</code> verb, the worker's <code>delta</code> command, `epsilon` verb, the worker's zeta verb, <code>eta</code> and <code>theta</code> verbs, the command `iota`</td>")
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal));

        const string Arms = """
            return (args.Length > 0 ? args[0] : string.Empty) switch
            {
                "alpha" => A(),
                "beta" or "bet" => B(),
                "gamma" when x => C(),
                _ => NoVerb(),
            };
            """;

        Assert.Equal(["alpha", "beta", "bet", "gamma"], DispatchedVerbs(Arms));
        Assert.True(ShownIn("dotnet run --project src/EquityBrief.Worker -- gamma --rule x", "gamma"));
        Assert.True(ShownIn("dotnet run --project src/EquityBrief.Worker -c Release -- gamma", "gamma"));
        Assert.False(ShownIn("the gamma verb, described and never shown", "gamma"));
    }

    // Every verb the worker dispatches, read off its switch, which the remedy files' test reads as well.
    internal static IReadOnlyList<string> DispatchedVerbs(string program)
    {
        var table = Regex.Match(program, @"args\[0\] : string\.Empty\) switch\s*\{(.*?)_ => NoVerb\(\)", RegexOptions.Singleline);

        return table.Success
            ? [.. Regex.Matches(table.Groups[1].Value, "\"([a-z-]+)\"\\s*(?==>|or\\b|when\\b)").Select(match => match.Groups[1].Value)]
            : [];
    }

    // Every mention of a worker verb, by the position of its name, so a phrasing two
    // patterns both read is one mention.
    static IReadOnlyList<string> VerbsNamedIn(string document)
    {
        const string Named = @"(?:<code>|`)([a-z][a-z-]*)(?:</code>|`)";

        string[] phrasings =
        [
            @"worker's\s+(?:<code>|`)?([a-z][a-z-]*)(?:</code>|`)?\s+(?:verb|command)s?\b",
            Named + @"\s+(?:and|or)\s+" + Named + @"\s+(?:verb|command)s?\b",
            Named + @"\s+(?:verb|command)\b",
            @"\b(?:verb|command)\s+" + Named,
        ];

        return
        [
            .. phrasings
                .SelectMany(phrasing => Regex.Matches(document, phrasing))
                .SelectMany(match => match.Groups.Cast<Group>().Skip(1).Where(group => group.Success))
                .DistinctBy(group => group.Index)
                .OrderBy(group => group.Index)
                .Select(group => group.Value),
        ];
    }

    // A command run in Release, as the sweep's and the proof's by hand are, shows its verb as one in the default build does.
    static bool ShownIn(string runbook, string verb) =>
        Regex.IsMatch(runbook, @"src/EquityBrief\.Worker(?: -c Release)? -- " + Regex.Escape(verb) + @"\b")
        || runbook.Contains($"`tools/{verb}`", StringComparison.Ordinal);

    static string HelpText(string program) =>
        Regex.Match(program, @"static int NoVerb\(\)\s*\{(.*?)return 1;", RegexOptions.Singleline).Groups[1].Value;

    static string CountWord(int count) =>
        count switch
        {
            2 => "Two", 3 => "Three", 4 => "Four", 5 => "Five", 6 => "Six", 7 => "Seven", 8 => "Eight", 9 => "Nine", 10 => "Ten",
            11 => "Eleven", 12 => "Twelve", 13 => "Thirteen",
            _ => count.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
}
