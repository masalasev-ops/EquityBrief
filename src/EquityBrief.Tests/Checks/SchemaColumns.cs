using EquityBrief.Core.Providers;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Harness;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// schema-columns. Every table a migration creates has the columns and storage
// types SCHEMA.md declares for it, in the order it declares them, and no others.
// The document is the source of truth and the store is asserted against it.
public class SchemaColumns
{
    // What this check reaches, declared here rather than beside it, so a
    // placement or a verdict naming schema-columns is reconciled against what
    // schema-columns actually opens. Two catalogue and matrix rows rest on it:
    // both are single rows and neither needs this check to read the
    // architecture, because what it asserts is the store against SCHEMA.md.
    // The rows 18.1 adds that this check reaches: the quote requests and the live quotes.
    internal static string[] QuoteStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Quote requests"),
        CheckReach.Key(Scope.StoresTable, "Live quotes"),
    ];

    // The rows 20.13 adds that this check reaches: the analyst requests, the analyst views and the analyst ratings.
    internal static string[] AnalystStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Analyst requests"),
        CheckReach.Key(Scope.StoresTable, "Analyst views"),
        CheckReach.Key(Scope.StoresTable, "Analyst ratings"),
    ];

    // 22.33's one: the ticker joins.
    internal static string[] TickerJoinStoreRows => [CheckReach.Key(Scope.StoresTable, "Ticker joins")];

    // 22.38's one: the operator's word on a session of the pulled history.
    internal static string[] SessionMarkStoreRows => [CheckReach.Key(Scope.StoresTable, "Session marks")];

    // The 24.19 correction's one: the operator's ruling on a history-ends mark the evidence leaves to them.
    internal static string[] MarkRulingStoreRows => [CheckReach.Key(Scope.StoresTable, "Marks ruled")];

    // The 24.19 correction's fetch: the member sessions the provider was asked for again and holds no price of.
    internal static string[] LongHeldNoneStoreRows => [CheckReach.Key(Scope.StoresTable, "Long held none")];

    // 22.41's one: the entry check's readings.
    internal static string[] EntryReadingStoreRows => [CheckReach.Key(Scope.StoresTable, "Entry readings")];

    // 23.1's one: the data checks.
    internal static string[] DataCheckStoreRows => [CheckReach.Key(Scope.StoresTable, "Data checks")];

    // 23.2's two: the rule test units and the pooled verdicts.
    internal static string[] PooledStoreRows => [CheckReach.Key(Scope.StoresTable, "Rule test units"), CheckReach.Key(Scope.StoresTable, "Pooled verdicts")];

    // 23.3's three: the long history's snapshots, holdings and spans.
    internal static string[] LongStoreRows => [CheckReach.Key(Scope.StoresTable, "Long snapshots"), CheckReach.Key(Scope.StoresTable, "Long holdings"), CheckReach.Key(Scope.StoresTable, "Long spans")];

    // 23.4's six: the long history's prices, market series, prints, splits, dividends and filings.
    internal static string[] LongPriceStoreRows => [.. new[] { "Long bars", "Long market bars", "Long prints", "Long splits", "Long dividends", "Long filings" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 23.5's one: the long history's facts.
    internal static string[] LongFactStoreRows => [CheckReach.Key(Scope.StoresTable, "Long facts")];

    // 23.6's three: the long ledger's setups, its years and the standing setups at their last price.
    internal static string[] LongLedgerStoreRows => [.. new[] { "Long setups", "Long readings", "Departed setups", "Long outliers" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 22.42's: each name a page splits at its capitals.
    internal static string[] SplitNameStoreRows => [CheckReach.Key(Scope.StoresTable, "Split names")];

    // 23.8's two: the long searches and the plan points.
    internal static string[] LongSearchStoreRows => [.. new[] { "Long searches", "Plan points" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 22.40's other: each ask for a member the night's day file did not carry.
    internal static string[] LateBarAskStoreRows => [CheckReach.Key(Scope.StoresTable, "Late bar asks")];

    // 22.40's one: the dividends an answer has not carried.
    internal static string[] DividendWaitStoreRows => [CheckReach.Key(Scope.StoresTable, "Dividend waits")];

    // 22.37's two: what the chart check finds and the splits the night keeps.
    internal static string[] ChartCheckStoreRows => [CheckReach.Key(Scope.StoresTable, "Chart checks"), CheckReach.Key(Scope.StoresTable, "Split events")];

    // 18.2's three: the estimate trend the quarters fetch keeps, the dividends kept and the Treasury's 10-year.
    internal static string[] ReportStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Estimate trends"),
        CheckReach.Key(Scope.StoresTable, "Dividend events"),
        CheckReach.Key(Scope.StoresTable, "Treasury yields"),
    ];

    // 18.3's two: each name's typical earnings move and its long view.
    internal static string[] PageHistoryStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Earnings moves"),
        CheckReach.Key(Scope.StoresTable, "Long views"),
    ];

    // 19.13's two: the insiders' trades and the spans their readers read whole.
    internal static string[] InsiderStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Insider trades"),
        CheckReach.Key(Scope.StoresTable, "Insider reads"),
    ];

    // The 17.3 correction of 2026-10-16: the SEC's own ticker file a read at a time.
    internal static string[] SecTickerStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "SEC tickers"),
    ];

    // 20.1's one: the reading versions the local run reads under.
    internal static string[] ReadingPinStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Reading pins"),
    ];

    // 20.2's two: the members' results releases and the days the fetch read for them; and from the 20.3 correction of
    // 2026-10-22 the stored filings' checks of the exhibit each page names as the release.
    internal static string[] ReleaseStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Release documents"),
        CheckReach.Key(Scope.StoresTable, "Release days"),
        CheckReach.Key(Scope.StoresTable, "Release checks"),
    ];

    // 20.3's three: the releases' filers, the readings and the probes.
    internal static string[] ReleaseReadingStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Release filers"),
        CheckReach.Key(Scope.StoresTable, "Release readings"),
        CheckReach.Key(Scope.StoresTable, "Release probes"),
    ];

    // 20.9's one: the idea generator's stored answers.
    internal static string[] LoopIdeaStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Loop ideas"),
    ];

    // 20.8's one: what each release answer came to.
    internal static string[] ReleaseAnswerStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Release answer edges"),
    ];

    // 22.1's four: the short-term dip's nights, answers, picks and trades.
    internal static string[] DipStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Dip nights"),
        CheckReach.Key(Scope.StoresTable, "Dip results"),
        CheckReach.Key(Scope.StoresTable, "Dip picks"),
        CheckReach.Key(Scope.StoresTable, "Dip trades"),
    ];

    // 22.8's one: every member's fundamentals scorecard on each night.
    internal static string[] ScoreStoreRows => [CheckReach.Key(Scope.StoresTable, "Fundamental scores")];

    // 22.9's three: Quality at a fair price's nights, its answers and its holdings.
    internal static string[] QualityStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Quality nights"),
        CheckReach.Key(Scope.StoresTable, "Quality results"),
        CheckReach.Key(Scope.StoresTable, "Quality holdings"),
    ];

    // 22.13's three: the Fundamentals family's nights, its answers and its trades.
    internal static string[] ImprovingStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Improving nights"),
        CheckReach.Key(Scope.StoresTable, "Improving results"),
        CheckReach.Key(Scope.StoresTable, "Improving trades"),
    ];

    // 21.6's two: the night's estimate trends and FINRA's short interest.
    internal static string[] NewReadingStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Night estimate trends"),
        CheckReach.Key(Scope.StoresTable, "Short interest"),
    ];

    // The 23.10 correction of 2026-11-17, on the operator's answer to item 6: the listed names.
    internal static string[] NamesStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Listed names"),
    ];

    // 24.12: the two lines a filer's operating income falls back to.
    internal static string[] FallbackStoreRows => [CheckReach.Key(Scope.StoresTable, "Fallback facts")];

    // Every member's readings on every session, and each index's years of them counted.
    internal static string[] SessionReadingStoreRows => [.. new[] { "Every member's readings on every session", "Session reading years" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The local model's account of each finished trade.
    internal static string[] TradeStoryStoreRows => [CheckReach.Key(Scope.StoresTable, "Trade stories")];

    // The read before a buy: its question's versions, what was asked for, each story, each answer about one and each order's own.
    internal static string[] OrderNewsStoreRows => [.. new[] { "Order news pins", "Order news reads", "Order stories", "Order story answers", "Order news" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // Whose news a story is: the answers of the read before a buy, the operator's presses, and the marked stories with each reading of them.
    internal static string[] WhoseNewsStoreRows => [.. new[] { "Order story owners", "News presses", "News test stories", "News test runs" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The study of the news before our own trades: the trades, each request it spent, each story and each answer, the market's stories, each
    // trade's figures and the tickers its stocks traded under before.
    internal static string[] NewsStudyStoreRows => [.. new[] { "News study trades", "News study stocks", "News study calls", "News study stories", "News study answers", "News study tickers", "News study market", "News study trade stories", "News study trade figures", "News study trade answers" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The filings a company's own sale is told from, each with its words.
    internal static string[] OrderAgreementStoreRows => [CheckReach.Key(Scope.StoresTable, "Order agreements")];

    // From which day each stock's company is being bought out, and from which no longer.
    internal static string[] StockDealStoreRows => [CheckReach.Key(Scope.StoresTable, "Stock deals")];

    // The market's stories an industry is read by, and the model's answers about them.
    internal static string[] IndustryNewsStoreRows => [.. new[] { "Industry stories", "Industry story answers" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // What each strategy's account did with an order the news held back.
    internal static string[] AccountFillStoreRows => [CheckReach.Key(Scope.StoresTable, "Account fills")];

    // What an order of Quality or Fundamentals did in the range it states where its stock opened outside it.
    internal static string[] RangeFillStoreRows => [CheckReach.Key(Scope.StoresTable, "Range fills")];

    // Each case standing at a monthly run, and the local model's words over each case's figures.
    internal static string[] CaseStoreRows => [.. new[] { "Promotion cases", "Promotion case words" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The operator's presses on the case for promotion and the night's answer to each.
    internal static string[] SwapStoreRows => [.. new[] { "Promotion presses", "Promotion swaps" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // Every idea ever tested.
    internal static string[] NotebookStoreRows => [CheckReach.Key(Scope.StoresTable, "Notebook")];

    // The 24.19 correction's background variants waiting for a slot and their live rules' orders walked under each floor.
    internal static string[] WaitingVariantStoreRows => [.. new[] { "Waiting variants", "Waiting variant trades" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // Each of those the operator stopped before it had a slot.
    internal static string[] WaitingVariantStopStoreRows => [CheckReach.Key(Scope.StoresTable, "Waiting variant stops")];

    // Each month's ten stocks that rose most and the one reason for each.
    internal static string[] MonthWinnerStoreRows => [CheckReach.Key(Scope.StoresTable, "Month winners")];
    // What a new test made on past prices before it may start.
    internal static string[] TestPastStoreRows => [CheckReach.Key(Scope.StoresTable, "Test past results")];

    // 24.30's reading recipes, their runs, their figures and the data they asked for that the store lacks.
    internal static string[] RecipeStoreRows => [.. new[] { "Reading recipes", "Recipe runs", "Recipe readings", "Data requests" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 24.31's trained partner's fits and the cells of the tables read off them.
    internal static string[] PartnerStoreRows => [.. new[] { "Partner runs", "Partner tables" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The trained partner's account's picks.
    internal static string[] PartnerPickStoreRows => [CheckReach.Key(Scope.StoresTable, "Partner picks")];

    // The plan odds of each card.
    internal static string[] PlanOddsStoreRows => [CheckReach.Key(Scope.StoresTable, "Plan odds")];

    // Each night's picks proof, kept for good.
    internal static string[] PicksProofStoreRows => [CheckReach.Key(Scope.StoresTable, "Picks proofs")];

    // From 24.56 each night's site sweep, kept for good.
    internal static string[] SiteSweepStoreRows => [CheckReach.Key(Scope.StoresTable, "Site sweeps")];

    // The AI stock picker's random draw of each index-night, stored with its seed.
    internal static string[] PickerDrawStoreRows => [CheckReach.Key(Scope.StoresTable, "Picker draws")];

    // The session's checks' reads of every waiting order and open trade.
    internal static string[] ReachCheckStoreRows => [CheckReach.Key(Scope.StoresTable, "Reach checks")];

    // The 24.19 closing plan's sessions kept from second sources, the holes asked and each request made.
    internal static string[] SecondSourceStoreRows => [.. new[] { "Long filled bars", "Long fill holes", "Source asks" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The 24.19 closing plan's check settling: the marks every reader of the table skips, each close held to a source and each
    // difference settled.
    internal static string[] CheckSettlingStoreRows => [.. new[] { "Unreliable marks", "Price checks", "Differences settled" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 24.47's order changes, the 4:30 pm check's reads and the fill odds, and from its correction of 2026-11-28 the trailing stops.
    internal static string[] OrderChangesStoreRows => [.. new[] { "Order changes", "Fill checks", "Fill odds", "Trailing stops" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 24.36's reviews of each night's picks and its random draw.
    internal static string[] ReviewStoreRows => [CheckReach.Key(Scope.StoresTable, "Reviews"), CheckReach.Key(Scope.StoresTable, "Picker past cases")];

    // The ideas that passed, their standing and the picks of those queued.
    internal static string[] SurvivorStoreRows => [.. new[] { "Survivors", "Survivor states", "Survivor picks" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 24.37b's nights of a passed book idea on paper.
    internal static string[] SurvivorBookStoreRows => [CheckReach.Key(Scope.StoresTable, "Survivor book nights")];

    // 24.38's figure of how much each report's words moved.
    internal static string[] FilingTextStoreRows => [CheckReach.Key(Scope.StoresTable, "Filing texts")];

    // The verdict sums' bills, and each rule's picks, accounts and weeks as a sums run walked them.
    internal static string[] VerdictSumsStoreRows => [.. new[] { "Treasury bills", "Verdict trades", "Verdict accounts", "Verdict weeks" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // Each rule's record a year at a time and split by its index against its 200-day average, as a sums run worked them.
    internal static string[] VerdictSplitsStoreRows => [.. new[] { "Verdict years", "Verdict markets" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // Each live rule's revisions as a sums run lined them.
    internal static string[] VerdictRevisionStoreRows => [CheckReach.Key(Scope.StoresTable, "Verdict revisions")];

    // What each line of a sums run was worked from.
    internal static string[] VerdictBasisStoreRows => [CheckReach.Key(Scope.StoresTable, "Verdict bases")];

    // Selling at the take-profit during the day: the long test's levels, the paper variants, their trades and the decision.
    internal static string[] TakeProfitStoreRows => [.. new[] { "Take-profit long tests", "Take-profit variants", "Take-profit trades", "Take-profit decisions" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // Stops and a trailing price selling during the day: the long test's settings, the paper versions and their trades.
    internal static string[] StopStoreRows => [.. new[] { "Stop long tests", "Stop versions", "Stop trades" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The buy range's widths test.
    internal static string[] BuyRangeStoreRows => [CheckReach.Key(Scope.StoresTable, "Buy range widths")];

    // The idea box's ideas typed, the answers the local model gave them and the lines confirmed.
    internal static string[] IdeaBoxStoreRows => [.. new[] { "Ideas typed", "Idea box answers", "Ideas confirmed" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The researcher's asks, failure lists and ideas.
    internal static string[] ResearchStoreRows => [.. new[] { "Research asks", "Research failures", "Research ideas" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 24.32's AI stock picker's rules and its asks for them.
    internal static string[] PickerRuleStoreRows => [.. new[] { "Picker rules", "Picker rule asks" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // The AI stock picker's monthly lessons.
    internal static string[] PickerLessonStoreRows => [CheckReach.Key(Scope.StoresTable, "Picker lessons")];

    // The AI judge's weekly reviews of the picker and the asks each makes.
    internal static string[] JudgeReviewStoreRows => [.. new[] { "Judge reviews", "Judge review asks" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 24.33's AI stock picker's versions, where each stands and the presses on their cases.
    internal static string[] PickerVersionStoreRows => [.. new[] { "Picker versions", "Picker version events", "Picker version presses" }.Select(row => CheckReach.Key(Scope.StoresTable, row))];

    // 24.3: the AI stock picker's facts and its naming tests.
    internal static string[] JudgeStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Judge facts"),
        CheckReach.Key(Scope.StoresTable, "Judge naming tests"),
    ];

    // 24.4: the AI stock picker's pins, runs, questions and picks.
    internal static string[] JudgePickStoreRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Judge pins"),
        CheckReach.Key(Scope.StoresTable, "Judge runs"),
        CheckReach.Key(Scope.StoresTable, "Judge questions"),
        CheckReach.Key(Scope.StoresTable, "Judge picks"),
    ];

    internal static CheckReach Reach => new(
        "schema-columns",
        ["docs/SCHEMA.md"],
        [
            // 18.1, the quote's two stores.
            .. QuoteStoreRows,

            // 20.13, the analysts' three stores.
            .. AnalystStoreRows,

            // 18.2, the report's three stores.
            .. ReportStoreRows,

            // 18.3, the typical earnings moves and the long views.
            .. PageHistoryStoreRows,

            // The 3.1 correction, the chart's averages.
            CheckReach.Key(Scope.StoresTable, "Chart averages"),

            // 5.5, the forward returns and the news pulse.
            CheckReach.Key(Scope.StoresTable, "Forward returns"),
            CheckReach.Key(Scope.StoresTable, "News pulse"),

            // 12.6's correction, the news labeller's two stores.
            CheckReach.Key(Scope.StoresTable, "News articles"),
            CheckReach.Key(Scope.StoresTable, "News labels"),

            // 13.1, the family lister's two stores.
            CheckReach.Key(Scope.StoresTable, "Family nights"),
            CheckReach.Key(Scope.StoresTable, "Family picks"),

            // 13.2, the family evaluator's store.
            CheckReach.Key(Scope.StoresTable, "Family results"),

            // 13.9, the family recorder's store.
            CheckReach.Key(Scope.StoresTable, "Family trades"),

            // The market switches' ruling of 2026-10-03, the market series fetcher's store.
            CheckReach.Key(Scope.StoresTable, "Market series"),

            // 14.3, the heavyweight book's two stores and each member's company.
            CheckReach.Key(Scope.StoresTable, "Heavyweight nights"),
            CheckReach.Key(Scope.StoresTable, "Heavyweight holdings"),
            CheckReach.Key(Scope.StoresTable, "Member companies"),

            // 14.6, each registered heavyweights rule's two stores and the estimates the night asked for.
            CheckReach.Key(Scope.StoresTable, "Heavyweight rule nights"),
            CheckReach.Key(Scope.StoresTable, "Heavyweight rule holdings"),
            CheckReach.Key(Scope.StoresTable, "Estimate readings"),

            // 15.2's second pull request, every member's readings and the switches beside them.
            CheckReach.Key(Scope.StoresTable, "Member readings"),
            CheckReach.Key(Scope.StoresTable, "Switch readings"),

            // 15.5, each registered rule of the S&P 400's and 600's swing families' trades, and each heavyweights rule's book.
            CheckReach.Key(Scope.StoresTable, "Index rule trades"),
            CheckReach.Key(Scope.StoresTable, "Index heavyweight rule nights"),
            CheckReach.Key(Scope.StoresTable, "Index heavyweight rule holdings"),

            // 16.1, each pick's card and each rule's record.
            CheckReach.Key(Scope.StoresTable, "Decision cards"),
            CheckReach.Key(Scope.StoresTable, "Rule records"),
            CheckReach.Key(Scope.StoresTable, "Rule nights"),
            CheckReach.Key(Scope.StoresTable, "Rule picks"),
            CheckReach.Key(Scope.StoresTable, "Forming rows"),
            CheckReach.Key(Scope.StoresTable, "Kept bars"),
            CheckReach.Key(Scope.StoresTable, "Setups"),
            CheckReach.Key(Scope.StoresTable, "Setup nights"),
            CheckReach.Key(Scope.StoresTable, "Ledger summaries"),
            CheckReach.Key(Scope.StoresTable, "Ledger readings"),
            CheckReach.Key(Scope.StoresTable, "Filed facts"),
            CheckReach.Key(Scope.StoresTable, "Facts pulls"),
            CheckReach.Key(Scope.StoresTable, "Filing days"),

            // 17.4, the walk-forward tester's runs, proposals and test years, 17.5 the trade autopsy's figures and 17.6 each
            // reading's spread.
            CheckReach.Key(Scope.StoresTable, "Loop runs"),
            CheckReach.Key(Scope.StoresTable, "Loop proposals"),
            CheckReach.Key(Scope.StoresTable, "Loop tests"),
            CheckReach.Key(Scope.StoresTable, "Loop findings"),
            CheckReach.Key(Scope.StoresTable, "Loop readings"),
            // 17.7, every score the tester fits.
            CheckReach.Key(Scope.StoresTable, "Loop models"),
            // 17.9, each run's references, the operator's decisions, what the apply step did, the settings it wrote and
            // the alarm's periods.
            CheckReach.Key(Scope.StoresTable, "Loop references"),
            CheckReach.Key(Scope.StoresTable, "Loop decisions"),
            CheckReach.Key(Scope.StoresTable, "Loop applications"),
            CheckReach.Key(Scope.StoresTable, "Provisional settings"),
            CheckReach.Key(Scope.StoresTable, "Alarm periods"),
            // 19.4, the per-rule test's rows and its year rows.
            CheckReach.Key(Scope.StoresTable, "Rule tests"),
            CheckReach.Key(Scope.StoresTable, "Rule test years"),
            // 19.10, the fill step's own table.
            CheckReach.Key(Scope.StoresTable, "Trade fills"),
            // 19.12, which readings go with winners.
            CheckReach.Key(Scope.StoresTable, "Reading links"),
            // 19.13, the insiders' trades and the spans their readers read whole.
            .. InsiderStoreRows,

            // The 17.3 correction, the SEC's ticker file.
            .. SecTickerStoreRows,

            // 20.1, the reading pins.
            .. ReadingPinStoreRows,

            // 20.2, the results releases and their days.
            .. ReleaseStoreRows,

            // 20.3, the releases' filers, the readings and the probes.
            .. ReleaseReadingStoreRows,

            // 20.9, the idea generator's stored answers.
            .. LoopIdeaStoreRows,

            // 20.8, what each release answer came to.
            .. ReleaseAnswerStoreRows,
            // 22.1, the short-term dip's four tables.
            .. DipStoreRows,

            // 22.8, the fundamentals scorecard's store.
            .. ScoreStoreRows,

            // 22.9, Quality at a fair price's three stores.
            .. QualityStoreRows,

            // 22.13, the Fundamentals family's three stores.
            .. ImprovingStoreRows,

            // 21.6, the new readings' two stores.
            .. NewReadingStoreRows,
            .. NamesStoreRows,
            .. JudgeStoreRows,
            .. FallbackStoreRows,
            .. SessionReadingStoreRows,
            .. CaseStoreRows,
            .. TradeStoryStoreRows,
            .. OrderNewsStoreRows,
            .. WhoseNewsStoreRows,
            .. NewsStudyStoreRows,
            .. AccountFillStoreRows,
            .. RangeFillStoreRows,
            .. OrderAgreementStoreRows,
            .. StockDealStoreRows,
            .. IndustryNewsStoreRows,
            .. SwapStoreRows,
            .. NotebookStoreRows,
            .. SurvivorStoreRows,
            .. SurvivorBookStoreRows,
            .. FilingTextStoreRows,
            .. WaitingVariantStoreRows,
            .. WaitingVariantStopStoreRows,
            .. MonthWinnerStoreRows,
            .. TestPastStoreRows,
            .. RecipeStoreRows,
            .. PartnerStoreRows,
            .. PartnerPickStoreRows,
            .. PlanOddsStoreRows,
            .. ReachCheckStoreRows,
            .. PicksProofStoreRows,
            .. SiteSweepStoreRows,
            .. PickerDrawStoreRows,
            .. SecondSourceStoreRows,
            .. OrderChangesStoreRows,
            .. CheckSettlingStoreRows,
            .. ReviewStoreRows,
            .. ResearchStoreRows,
            .. VerdictSumsStoreRows,
            .. VerdictSplitsStoreRows,
            .. VerdictRevisionStoreRows,
            .. VerdictBasisStoreRows,
            .. TakeProfitStoreRows,
            .. StopStoreRows,
            .. PickerRuleStoreRows,
            .. PickerVersionStoreRows,
            .. JudgeReviewStoreRows,
            .. PickerLessonStoreRows,
            .. BuyRangeStoreRows,
            .. IdeaBoxStoreRows,
            .. JudgePickStoreRows,
            .. TickerJoinStoreRows,
            .. ChartCheckStoreRows,
            .. SessionMarkStoreRows,
            .. MarkRulingStoreRows,
            .. LongHeldNoneStoreRows,
            .. DividendWaitStoreRows,
            .. LateBarAskStoreRows,
            .. EntryReadingStoreRows,
            .. DataCheckStoreRows,
            .. PooledStoreRows,
            .. LongStoreRows,
            .. LongPriceStoreRows,
            .. LongFactStoreRows,
            .. LongLedgerStoreRows,
            .. LongSearchStoreRows,
            .. SplitNameStoreRows,

            // 16.2, the operator's taken trades, and 16.3 their record and the dividend readings.
            CheckReach.Key(Scope.StoresTable, "Taken trades"),
            CheckReach.Key(Scope.StoresTable, "Taken records"),
            CheckReach.Key(Scope.StoresTable, "Dividend readings"),

            // 6.1, the fundamentals store: migration 19's columns and types against
            // SCHEMA's own declaration of them.
            CheckReach.Key(Scope.StoresTable, "Fundamentals"),

            // 6.3, the source documents store: migration 20's columns and types,
            // and the two columns that admit null because a refusal is kept as a
            // row. Nothing else in the suite reads a column's nullability, and
            // this table is the first where it carries a property rather than
            // being a detail of the declaration.
            CheckReach.Key(Scope.StoresTable, "Source documents"),

            // 6.4, the research store and the theme store: migration 21's columns
            // and types, and the status the store itself refuses outside the four
            // SCHEMA declares.
            CheckReach.Key(Scope.StoresTable, "Research store"),
            CheckReach.Key(Scope.StoresTable, "Theme store"),

            // 5.4, tonight's list.
            CheckReach.Key(Scope.StoresTable, "Listings"),

            // 5.3, the facts file.
            CheckReach.Key(Scope.StoresTable, "Facts"),

            // 5.2, the move annotator.
            CheckReach.Key(Scope.StoresTable, "Indicators, swings, volume profile, levels, ladders, moves"),

            CheckReach.Key(Scope.CatalogueTable, "Migration runner"),
            CheckReach.Key(Scope.StoresTable, "Run log"),
            CheckReach.Key(Scope.StoresTable, "Membership"),
            CheckReach.Key(Scope.StoresTable, "Bar store"),
            CheckReach.Key(Scope.StoresTable, "Series state"),
            CheckReach.Key(Scope.StoresTable, "Calendar"),

            // 12.2's correction, the history pull's two tables.
            CheckReach.Key(Scope.StoresTable, "Pulled history"),
        ]);

    const string Sample =
        "### sample\n" +
        "Grain: one row per thing.\n\n" +
        "| Column | Type | Notes |\n" +
        "|---|---|---|\n" +
        "| `a` | TEXT | |\n" +
        "| `b`, `c` | INTEGER | two names, one type |\n\n" +
        "Primary key: `a`.\n";

    [Fact]
    public void BarMatchesWhatSchemaDeclares()
    {
        // The third table, and the first carrying money columns, so this is also
        // where the declared storage type of a price is compared against what
        // the store actually built.
        var schema = Corpus.Read("docs/SCHEMA.md");
        var declared = StoreSchema.Declared(schema, "bar");

        Assert.Equal(10, declared.Count);

        using var store = new TemporaryStore().Migrated();
        var built = StoreSchema.Built(store, "bar");

        Assert.Equal(
            declared.Select(column => (column.Name, column.Type)),
            built.Select(column => (column.Name, column.Type)));

        // Every money column is TEXT in the built store, not only in the
        // migration text price-storage-form reads.
        var money = PriceStorageForm.MoneyColumns();

        Assert.All(
            built.Where(column => money.Contains(column.Name, StringComparer.Ordinal)),
            column => Assert.Equal("TEXT", column.Type));
    }

    [Fact]
    public void MembershipMatchesWhatSchemaDeclares()
    {
        // The second table, and the second store claim resting on this check.
        // Same assertion as run_log's below: the columns the store has are the
        // columns SCHEMA declares, in that order, with the declared types.
        var schema = Corpus.Read("docs/SCHEMA.md");
        var declared = StoreSchema.Declared(schema, "membership");

        // Eight from the 5.1 correction that added the company's name, seven from
        // 6.9, where the industry was added for a theme to be read under, and six
        // from 5.1, where the sector was added for the universe screen to filter
        // on. Stated exactly rather than as a floor, so a column added to the
        // store without being declared fails here as much as one declared without
        // being built.
        Assert.Equal(8, declared.Count);

        using var store = new TemporaryStore().Migrated();
        var built = StoreSchema.Built(store, "membership");

        Assert.Equal(
            declared.Select(column => (column.Name, column.Type)),
            built.Select(column => (column.Name, column.Type)));
    }

    [Fact]
    public void RunLogMatchesWhatSchemaDeclares()
    {
        var declared = StoreSchema.Declared(File.ReadAllText(Repository.Schema), "run_log");

        // Ten, and stated in advance: run_log is the only table 0.2 creates and
        // this is the scope carrying the property.
        Assert.Equal(10, declared.Count);

        using var store = new TemporaryStore().Migrated();

        Assert.Equal(declared, StoreSchema.Built(store, "run_log"));
    }

    [Fact]
    public void SourceDocumentMatchesWhatSchemaDeclaresAndAdmitsNullOnlyWhereARefusalNeedsIt()
    {
        var schema = Corpus.Read("docs/SCHEMA.md");
        var declared = StoreSchema.Declared(schema, "source_document");

        // Seven, stated exactly. The test above compares every table in the
        // store against the file, so what this adds is the count and the
        // nullability, and the nullability is the half nothing else reads.
        Assert.Equal(7, declared.Count);

        using var store = new TemporaryStore().Migrated();

        Assert.Equal(declared, StoreSchema.Built(store, "source_document"));

        // A refusal is kept as a row with its reason and no body, and one of the
        // things it is refused for is carrying no publish date. So exactly two
        // columns admit null, and which two is the property: a not null date
        // column makes the most common refusal in the measured set unrecordable,
        // and a not null body makes every refusal unrecordable.
        var admitsNull = AdmitsNull(store, "source_document");

        Assert.Equal(["published_on", "body"], admitsNull);

        // The other direction, because a migration that left every column
        // nullable would satisfy the line above by containing those two.
        Assert.All(
            new[] { "id", "url", "title", "fetched_at", "admissibility" },
            column => Assert.DoesNotContain(column, admitsNull));

        // And the file says the same thing in prose, which is the document the
        // store is asserted against everywhere else here. SCHEMA carries no
        // nullability column, so the statement is a sentence and this is what
        // holds the sentence to the store.
        Assert.Contains(
            "Two columns admit null and neither is an absence of data",
            schema,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheResearchAndThemeTablesMatchWhatSchemaDeclaresAndRefuseAStatusItDoesNot()
    {
        var schema = Corpus.Read("docs/SCHEMA.md");

        using var store = new TemporaryStore().Migrated();

        // Ten and ten, stated exactly. The theme table is the research table's
        // first nine columns with its subject renamed and one more, the industries,
        // where the research table's tenth is the fields the risks are answered as,
        // and asserting both counts is what says the file wrote the difference out
        // rather than leaving a reader to apply it.
        var research = StoreSchema.Declared(schema, "research_section");
        var theme = StoreSchema.Declared(schema, "theme_section");

        Assert.Equal(10, research.Count);
        Assert.Equal(10, theme.Count);

        Assert.Equal(research, StoreSchema.Built(store, "research_section"));
        Assert.Equal(theme, StoreSchema.Built(store, "theme_section"));

        Assert.Equal(
            research.Skip(1).Take(8).Select(column => column.Name),
            theme.Skip(1).Take(8).Select(column => column.Name));

        Assert.Equal("parts", research[^1].Name);

        Assert.Equal("theme", theme[0].Name);
        Assert.Equal("industries", theme[^1].Name);

        // One column admits null in each, the reason, which a pending and an
        // accepted section have none of, and a name's sections one more, the fields
        // the risks are answered as, which every other section has none of. A section
        // with no admissible source is a row with empty prose rather than a null one,
        // because the row is what records that it was left out.
        Assert.Equal(["reject_reason", "parts"], AdmitsNull(store, "research_section"));
        Assert.Equal(["reject_reason"], AdmitsNull(store, "theme_section"));

        // The four statuses are accepted and a fifth is refused by the store, in
        // both tables, so a writer that invented one fails at the write.
        string[] statuses = ["pending", "accepted", "rejected", "fallback"];

        for (var version = 1; version <= statuses.Length; version++)
        {
            store.Execute(
                "INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) VALUES ('AAPL', 'The two cases', " +
                $"{version}, '2026-09-08', 'a model', '{statuses[version - 1]}', '', '[]', NULL);");
        }

        var refused = Assert.Throws<SqliteException>(() => store.Execute(
            "INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) VALUES ('AAPL', 'The two cases', 9, '2026-09-08', 'a model', 'omitted', '', '[]', NULL);"));

        // 19 is SQLITE_CONSTRAINT and 275 its CHECK extension, read as codes
        // rather than as a message for the reason the membership refusals are.
        Assert.Equal(19, refused.SqliteErrorCode);
        Assert.Equal(275, refused.SqliteExtendedErrorCode);

        Assert.Throws<SqliteException>(() => store.Execute(
            "INSERT INTO theme_section VALUES ('memory', 'The industry cycle', 1, '2026-09-08', 'a model', 'omitted', '', '[]', NULL, '[]');"));

        store.Execute(
            "INSERT INTO theme_section VALUES ('memory', 'The industry cycle', 1, '2026-09-08', 'a model', 'pending', '', '[]', NULL, '[]');");
    }

    // Which of a built table's columns admit null, read off the store rather
    // than off the migration text, because what admits a row is the table.
    static IReadOnlyList<string> AdmitsNull(TemporaryStore store, string table)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({table});";

        var columns = new List<string>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            if (reader.GetInt32(3) == 0)
            {
                columns.Add(reader.GetString(1));
            }
        }

        return columns;
    }

    [Fact]
    public void EveryTableInTheStoreIsOneSchemaDeclares()
    {
        // The other direction. A migration that creates a table nobody declared
        // is the failure this half catches.
        using var store = new TemporaryStore().Migrated();
        var schema = File.ReadAllText(Repository.Schema);

        using var connection = store.Open();
        var tables = StoreSchema.Tables(connection);

        Assert.True(tables.Count >= 1, $"Read {tables.Count} tables, expected at least 1.");
        Assert.All(tables, table => Assert.Equal(
            StoreSchema.Declared(schema, table), StoreSchema.Built(store, table)));
    }

    // ---- membership's uniqueness, exercised rather than read ----
    //
    // Migration 6 dropped the primary key and replaced it with
    // UNIQUE (index_code, ticker, IFNULL(joined, '')), because a constituent
    // the provider carries no join date for cannot sit in a key whose column is
    // NOT NULL. The fold is what makes it the non-naive form: a plain index on
    // the three columns treats two NULLs as distinct and lets a ticker hold two
    // unknown-join spans.
    //
    // The phase 2 sign-off proved three refusals and the control by hand, from
    // outside the repository, and recorded that nothing in the suite asserted
    // any of them: schema-columns reads tables and columns and does not read
    // indexes. A key changed under time pressure and examined once by hand is
    // what a permanent test replaces.
    //
    // These insert directly rather than through MembershipLoader, because the
    // loader's statement carries ON CONFLICT ... DO UPDATE against the same
    // expression, so a legitimate re-run upserts and never reaches the refusal.
    // What is under test is the constraint, not the upsert.

    const string Insert =
        @"INSERT INTO membership (index_code, ticker, joined, ""left"", observed_at) VALUES ";

    static SqliteException Refused(TemporaryStore store, string values) =>
        Assert.Throws<SqliteException>(() => store.Execute(Insert + values + ";"));

    static void Refuses(SqliteException refusal)
    {
        // 19 is SQLITE_CONSTRAINT and 2067 is its UNIQUE extension. The codes
        // and not the message: SQLite names the index in the message for an
        // expression index and names the columns for a plain one, so asserting
        // the text here would make every refusal test fail the moment the index
        // changed form, whether or not the row was still refused. The form is
        // asserted once, on its own, below. Three refusal tests that all go red
        // for one reason are three tests saying one thing.
        Assert.Equal(19, refusal.SqliteErrorCode);
        Assert.Equal(2067, refusal.SqliteExtendedErrorCode);
    }

    [Fact]
    public void TheSpanIndexIsUniqueAndFoldsTheUnknownJoinDate()
    {
        // The form, read off the built store rather than off the migration text,
        // because what enforces anything is the index the store holds. This is
        // the assertion the three refusals below deliberately do not make: they
        // say a duplicate is refused, and this says by what.
        using var store = new TemporaryStore().Migrated();
        using var connection = store.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT sql FROM sqlite_master WHERE type = 'index' AND name = 'membership_span';";

        var sql = command.ExecuteScalar() as string;

        Assert.NotNull(sql);
        Assert.Contains("UNIQUE", sql!, StringComparison.OrdinalIgnoreCase);

        // The fold is the whole reason this is an expression index rather than
        // the primary key it replaced. Without it two NULLs are distinct and a
        // ticker can hold two unknown-join spans.
        Assert.Contains("IFNULL(joined, '')", sql!, StringComparison.Ordinal);

        // And SCHEMA says the same thing in prose, which is the document this
        // check asserts the store against everywhere else.
        Assert.Contains(
            "with the unknown folded to a value, which is an expression index rather than a primary key",
            Corpus.Read("docs/SCHEMA.md"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondSpanForAConstituentWithNoJoinDateIsRefused()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(Insert + "('GSPC', 'WAB', NULL, NULL, '2026-09-05T21:10:00Z');");

        Refuses(Refused(store, "('GSPC', 'WAB', NULL, NULL, '2026-09-05T21:10:00Z')"));
    }

    [Fact]
    public void ASecondSpanForADatedConstituentIsRefused()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(Insert + "('GSPC', 'AAPL', '1982-11-30', NULL, '2026-09-05T21:10:00Z');");

        Refuses(Refused(store, "('GSPC', 'AAPL', '1982-11-30', NULL, '2026-09-05T21:10:00Z')"));
    }

    [Fact]
    public void TwoRowsForOneTickerBothCarryingNoJoinDateCollide()
    {
        // The case a naive expression index lets through, and the reason the
        // fold is there. The two rows differ in `left`, so nothing but the fold
        // makes them the same key: without it both NULLs are distinct and the
        // ticker holds two unknown-join spans, which is the state the primary
        // key used to make impossible.
        using var store = new TemporaryStore().Migrated();

        store.Execute(Insert + "('GSPC', 'WAB', NULL, NULL, '2026-09-05T21:10:00Z');");

        Refuses(Refused(store, "('GSPC', 'WAB', NULL, '2026-09-07', '2026-09-05T21:10:00Z')"));
    }

    [Fact]
    public void ThreeDistinctSpansForOneTickerAreAccepted()
    {
        // The control. A refusal that refuses everything proves nothing, so the
        // index is shown to admit the domain it is supposed to admit: one span
        // whose join date is unknown and two dated ones for the same ticker.
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            Insert +
            "('GSPC', 'WAB', NULL, '1990-01-02', '2026-09-05T21:10:00Z')," +
            "('GSPC', 'WAB', '1995-06-01', '2001-03-04', '2026-09-05T21:10:00Z')," +
            "('GSPC', 'WAB', '2010-07-08', NULL, '2026-09-05T21:10:00Z');");

        using var connection = store.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM membership WHERE ticker = 'WAB';";

        Assert.Equal(3L, (long)command.ExecuteScalar()!);
    }

    [Fact]
    public void TheEmptyStringEdgeIsUnreachableThroughTheWritingPathRatherThanGuarded()
    {
        // The sentinel's own risk, stated rather than guarded. A literal empty
        // string in `joined` collides with the unknown, because the fold maps
        // both to the same key, and it was confirmed to at the phase 2 sign-off.
        //
        // Nothing guards it and nothing should. MembershipLoader is the sole
        // declared writer of this table, and what it binds comes from
        // IndexConstituent.Joined, which is a DateOnly? Every present value
        // either parses as yyyy-MM-dd or throws, so the bound value is DBNull or
        // exactly ten characters and there is no path that produces "". A guard
        // would be code for a case the writer cannot reach.
        //
        // This is asserted rather than left as a comment, because the reasoning
        // rests entirely on that type. The day it becomes a string this test
        // fails, and the reader is told to reconsider the guard rather than
        // discovering the collision from a store.
        var joined = typeof(IndexConstituent).GetProperty(nameof(IndexConstituent.Joined));

        Assert.NotNull(joined);
        Assert.Equal(typeof(DateOnly?), joined!.PropertyType);

        // And the other half of "sole declared writer": SCHEMA gives every
        // operation on this table to one component, which is what makes the
        // exposure a future writer rather than this one.
        Assert.Contains(
            "| `membership` | MembershipLoader | MembershipLoader | none |",
            Corpus.Read("docs/SCHEMA.md"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheReaderTakesSeveralNamesFromOneCell()
    {
        Assert.Equal(
            [new StoreColumn("a", "TEXT"), new StoreColumn("b", "INTEGER"), new StoreColumn("c", "INTEGER")],
            StoreSchema.Declared(Sample, "sample"));
    }

    // A table whose name opens another's is read under its own heading, wherever the other stands.
    [Fact]
    public void ATableIsReadUnderTheHeadingThatNamesItWhole()
    {
        const string Longer = "### sample_part\n\n| Column | Type | Notes |\n|---|---|---|\n| `d` | TEXT | |\n\n";

        Assert.Equal(["a", "b", "c"], StoreSchema.Declared(Longer + Sample, "sample").Select(column => column.Name));
        Assert.Equal(["d"], StoreSchema.Declared(Longer + Sample, "sample_part").Select(column => column.Name));
        Assert.Throws<InvalidOperationException>(() => StoreSchema.Declared(Longer, "sample"));
    }

    [Fact]
    public void ATableTheDocumentDoesNotDescribeFailsRatherThanReturningNothing()
    {
        // The parse guard. Reporting zero columns for a table nobody declared
        // would pass over exactly what this check exists to find.
        Assert.Throws<InvalidOperationException>(
            () => StoreSchema.Declared(File.ReadAllText(Repository.Schema), "not_a_table"));

        using var store = new TemporaryStore().Migrated();
        Assert.Throws<InvalidOperationException>(() => StoreSchema.Built(store, "not_a_table"));
    }

    // 11.4, the request table's check on who asked, rebuilt to admit the night.
    [Fact]
    public void TheRequestTableAdmitsTheNightAsWhoAskedAndKeepsEveryRowItHeldThroughItsRebuild()
    {
        using var store = new TemporaryStore();

        // Built to the schema before the night could ask, holding one request of each screen.
        new MigrationRunner([.. SchemaMigrations.All.Where(migration => migration.Version < 34)]).Apply(store.DatabaseFile);

        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES "
            + "('KEYS', '2026-09-20T12:00:00Z', 'list', 'paid', 'outstanding'),"
            + "('AAPL', '2026-09-20T12:00:01Z', 'name', 'paid', 'written');");

        Assert.Throws<SqliteException>(() => store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES ('MSFT', '2026-09-20T12:00:02Z', 'night', 'paid', 'outstanding');"));

        MigrationRunner.Standard().Apply(store.DatabaseFile);

        // Every row it held, whole, and the night admitted where nothing else new is.
        Assert.Equal(
            [["AAPL", "name", "written"], ["KEYS", "list", "outstanding"]],
            RequestRows(store, "SELECT ticker, asked_from, state FROM research_request ORDER BY ticker;"));

        store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES ('MSFT', '2026-09-20T12:00:02Z', 'night', 'paid', 'outstanding');");

        Assert.Throws<SqliteException>(() => store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES ('NFLX', '2026-09-20T12:00:03Z', 'elsewhere', 'paid', 'outstanding');"));

        // And the index refusing a second outstanding request for a name stands over the rebuilt table.
        Assert.Throws<SqliteException>(() => store.Execute(
            "INSERT INTO research_request (ticker, asked_at, asked_from, lane, state) VALUES ('KEYS', '2026-09-20T12:00:04Z', 'night', 'paid', 'outstanding');"));
    }

    // The request table's rows, as a test reads them back.
    static IReadOnlyList<string[]> RequestRows(TemporaryStore store, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        var rows = new List<string[]>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(at => reader.GetString(at))]);
        }

        return rows;
    }
}
