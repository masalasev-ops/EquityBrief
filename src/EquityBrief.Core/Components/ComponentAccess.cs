namespace EquityBrief.Core.Components;

// What a component may do to a store.
//
// Insert, Update and Delete are the three operations SCHEMA.md declares
// ownership for, so a declaration reconciles against that table without a
// translation between two vocabularies. Read is the fourth because the read and
// write matrix asserts reads as well, and a blank cell there is a claim as much
// as a filled one.
[Flags]
public enum Touch
{
    None = 0,
    Read = 1,
    Insert = 2,
    Update = 4,
    Delete = 8,
}

// One member per table SCHEMA.md describes, the member name being the table name
// in Pascal case. component-access asserts the two sets against each other in
// both directions, so a table added to SCHEMA with no member here fails rather
// than going undeclared.
public enum Store
{
    Membership,
    Bar,
    MarketBar,
    LiveQuote,
    Calendar,
    PulledBar,
    PulledEarnings,
    PulledSurprise,
    PulledMarketBar,
    PulledCompany,
    PulledShares,
    PulledSplit,
    TickerJoin,
    ListedName,
    SessionMark,
    MarkRuling,
    DataCheck,
    LongSnapshot,
    LongHolding,
    LongSpan,
    LongBar,
    LongMarketBar,
    LongPrint,
    LongSplit,
    LongDividend,
    LongFiling,
    LongHeldNone,
    // The second sources' fill: each session kept, each hole asked with its outcome, and each request to a source.
    LongFillBar,
    LongFillHole,
    SourceAsk,
    // From 24.47 the night's order changes, each waiting order the 4:30 pm check read, and each rule's fill odds.
    OrderChange,
    FillCheck,
    FillOdds,
    // Each of the session's checks: what it read of every waiting order's and open trade's price.
    ReachCheck,
    // From the 24.47 correction of 2026-11-28 each open trailing trade's stop as each night raised it.
    TrailStop,
    // Each night's picks proof: whether the pages showed every live rule's order and trade as the night's records hold it.
    PicksProof,
    // Each night's site sweep: whether every screen held each count, state, token, link and drawing time to its rule.
    SiteSweep,
    // The check's settling: each stock-session or stretch marked unreliable or excluded, and each close held to a source.
    UnreliableMark,
    PriceCheck,
    CheckSettled,
    LongFact,
    LongSetup,
    LongReading,
    DepartedSetup,
    LongSearch,
    PlanPoint,
    LongOutlier,
    DividendWait,
    LateBarAsk,
    EntryReading,
    SplitName,
    ChartCheck,
    SplitEvent,
    PulledRevenue,
    PulledMember,
    PulledIncome,
    PulledSnapshot,
    PulledHolding,
    Indicator,
    ChartAverage,
    EarningsMove,
    LongView,
    Swing,
    VolumeProfile,
    Level,
    Ladder,
    Move,
    PeerReading,
    EarningsReaction,
    SwingReading,
    MarketReading,
    GateResult,
    FilterVersion,
    ShapeProposal,
    Listing,
    ListRule,
    FamilyResult,
    FamilyNight,
    FamilyPick,
    FamilyTrade,
    HeavyweightNight,
    HeavyweightHolding,
    HeavyweightRuleNight,
    HeavyweightRuleHolding,
    IndexFamilyNight,
    IndexFamilyResult,
    IndexFamilyPick,
    IndexFamilyTrade,
    IndexHeavyweightHolding,
    IndexRuleTrade,
    IndexHeavyweightRuleNight,
    IndexHeavyweightRuleHolding,
    DipNight,
    DipResult,
    DipPick,
    DipTrade,
    DecisionCard,
    RuleRecord,
    RuleNight,
    RulePick,
    TradeFill,
    FormingRow,
    KeptBar,
    Setup,
    SetupNight,
    FiledFact,
    FiledFactPull,
    // From 24.12 the two fallback lines a filer's operating income falls back to, read by no rule.
    FallbackFact,
    // Every member's readings on every session from 2005, and each index's years of them counted; no night reads either.
    SessionReading,
    SessionReadingYear,

    // Each case standing at a monthly run with its figures, and the local model's words over each case's figures.
    PromotionCase,
    PromotionCaseWords,

    // The operator's presses on the case for promotion, and the night's answer to each, the swap it wrote and the records it
    // carried.
    PromotionPress,
    PromotionSwap,

    // Every idea ever tested, from any source, taking inserts alone.
    Notebook,

    // The ideas that passed, each state they reached and the picks a queued one was walked to.
    Survivor,
    SurvivorState,
    SurvivorPick,

    // How much each quarterly and annual report's words moved since the same quarter's a year before.
    FilingText,

    // Each night a passed book idea ran on paper: its worth, its benchmark's, and the members leading it.
    SurvivorBookNight,

    // The background variants a full family has no room for, and each live order walked again under a waiting one's floor.
    WaitingVariant,
    WaitingVariantTrade,

    // Each test that waited for a place and was stopped before it had one.
    WaitingVariantStop,

    // A new test's result on past prices beside its rule and the fund, worked before it may start.
    TestPast,

    // The reading recipes: each recipe entered, each run of one on an index, each member's figure of it on each session, and
    // each piece of data a recipe asked for that the store lacks.
    Recipe,
    RecipeRun,
    RecipeReading,
    DataRequest,

    // The trained partner: each run of it on an index and each cell of the tables read off it.
    PartnerRun,
    PartnerCell,

    // The reviewer: what history expected of each pick of a night and of each member its random draw took.
    Review,

    // The researcher's asks of the local model, each setup's failure lists, and the ideas it answered with what became of each.
    ResearchAsk,
    ResearchFailure,
    ResearchIdea,

    // From 24.32 the AI stock picker's asks of the local model for its own rules, and each rule it gave with what became of it.
    PickerRuleAsk,
    PickerRule,

    // From 24.33 the AI stock picker's versions for each index, each change of where one stands and each press on a version's
    // case.
    PickerVersion,
    PickerVersionEvent,
    PickerVersionPress,

    // Each past-case line the picker's process worked for a stock on a night under a plan.
    PickerPastCase,

    // Each night's picks of the trained partner's account on an index, with the fit that scored them.
    PartnerPick,

    // How each card's plan tends to end: the plan in typical daily moves and the past setups like the pick walked under it.
    PlanOdds,

    // The buy range's widths test, each index's figures for each width and the width its early years chose.
    BuyRangeWidth,

    // The idea box: each idea typed, each answer the local model gave it, and each line the operator confirmed.
    IdeaBox,
    IdeaBoxAnswer,
    IdeaBoxConfirm,
    FilingDay,
    InsiderTrade,
    InsiderRead,
    SecTicker,
    ReadingPin,
    LabelPin,
    ReleaseDocument,
    ReleaseCheck,
    ReleaseDay,
    ReleaseFiler,
    ReleaseReading,
    ReleaseProbe,
    LoopIdea,
    ReleaseAnswerEdge,
    LedgerSummary,
    LedgerReading,
    LoopRun,
    LoopProposal,
    LoopTest,
    LoopFinding,
    LoopReading,
    LoopModel,
    LoopReference,
    LoopRule,
    LoopRuleYear,
    LoopRuleUnit,
    BookRecord,
    LoopPooled,
    LoopLink,
    LoopDecision,
    LoopApplied,
    ProvisionalSetting,
    LoopAlarm,
    TakenTrade,
    TakenRecord,
    DividendReading,
    DividendEvent,
    SweepAnswer,
    EstimateReading,
    EstimateTrend,
    EstimateTrendNight,
    TreasuryYield,
    AnalystView,
    AnalystRating,
    ShortInterest,
    ForwardReturn,
    Facts,
    Fundamentals,
    FundamentalsSnapshot,
    ReportedQuarter,
    Company,
    QuarterAsk,
    FundamentalReading,
    MemberReading,
    FundamentalScore,
    QualityNight,
    QualityResult,
    QualityHolding,
    ImprovingNight,
    ImprovingResult,
    ImprovingTrade,
    SwitchReading,
    NewsPulse,
    NewsArticle,
    NewsLabel,
    ResearchSection,
    ThemeSection,
    SourceDocument,
    CandidateRegister,
    RuleVersion,
    VersionScore,
    VersionBlock,
    SeriesState,
    ResearchRequest,
    QuoteRequest,
    AnalystRequest,
    WatchList,
    // From 24.3 the AI stock picker's facts of each night and its naming test's answers, which no rule reads.
    JudgeFact,
    JudgeNaming,
    // From 24.4 the judge's pin, its runs, every question it asked and its picks, which no rule reads.
    JudgePin,
    JudgeRun,
    JudgeAsk,
    JudgePick,
    // The AI judge's weekly review of the picker and the asks it makes of the next Sunday run, which no rule reads.
    JudgeReview,
    JudgeReviewAsk,
    // The AI stock picker's monthly lessons, which a version made from them carries and no rule reads.
    PickerLesson,
    // The AI stock picker's random draw of each index-night, with its seed, which every comparison of that night reads.
    PickerDraw,
    // The verdict sums: each session's Treasury bill, and each rule's picks, account and weeks as the newest run worked them.
    TreasuryBill,
    VerdictTrade,
    VerdictAccount,
    VerdictWeek,
    // Each rule's record a year at a time and split by its index against its 200-day average, as the newest sums run worked it.
    VerdictYear,
    VerdictMarket,
    // Each live rule's revisions with what changed going into each and why, as the newest sums run worked them.
    VerdictRevision,
    // What each line of a sums run was worked from, which the next sums run alone reads.
    VerdictBasis,
    // Selling at the take-profit during the day: each live rule's long test as the newest sums run worked it, the paper variants
    // with their trades and their live accounts' over the same nights, and the operator's word on it, which no rule reads.
    TakeProfitDay,
    TakeProfitVariant,
    TakeProfitTrade,
    TakeProfitDecision,
    // Each way a stop and a trailing price sell tested beside today's: the long test at each setting as the newest sums run worked
    // it, and the paper versions with their trades and their accounts' over the same nights, which no rule reads.
    StopDay,
    StopVariant,
    StopTrade,
    // Every plan's and trade's state on each index as the night's order changes worked it, one row a plan.
    PlanState,
    // The ten stocks that rose most in each month in each index and the one reason for each, which no rule reads.
    MonthWinner,
    // The local model's account in words of each finished trade, one row a trade, which no rule reads.
    TradeStory,
    // The read before a buy: the versions its question is asked under, each fetch of a stock's news and filings, every story and
    // filing fetched, the model's answers to each, each report read for whether its company is being bought out with the day that began and ended, every story read for
    // the stocks' industries with the model's answers to each, and each order's answer each time it was read, which no rule reads.
    OrderNewsPin,
    OrderNewsRead,
    OrderStory,
    OrderStoryAnswer,
    // Whose news each of those stories is and what an analyst changed, by the question the labels ask.
    OrderStoryWhose,
    // The operator's presses of Wrong story, and the stories marked by hand with each reading of them, which no rule reads.
    NewsPress,
    NewsTestStory,
    NewsTestRun,
    // The study of what the news before a buy said: its trades, each request it spent, each story and each answer, which no rule reads.
    NewsStudyTrade,
    NewsStudyStock,
    NewsStudyCall,
    NewsStudyStory,
    NewsStudyAnswer,
    // The same trades read with the market's news beside the company's: its tickers looked up, the market's months, each story, each
    // trade's figures beside its fund and each answer, which no rule reads either.
    NewsStudyTicker,
    NewsStudyMarket,
    NewsStudyTradeStory,
    NewsStudyTradeFigure,
    NewsStudyTradeAnswer,
    OrderAgreement,
    StockDeal,
    IndustryStory,
    IndustryStoryAnswer,
    OrderNews,
    // What an account did where the news kept it from a buy its strategy's own record made, one row each time it moved on.
    AccountFill,
    // What a rule's account did where its record bought at an open outside the range the order states, one row each time it moved on.
    RangeFill,
    RunLog,
}

// The outside sources of section 5. A feed is not a store and has no column in
// the read and write matrix, so it is declared apart and reconciled against the
// catalogue's Reads cell alone. Saying that here rather than leaving it as an
// absence is the point: a reader looking for feeds in the matrix should find the
// reason they are not there.
public enum Feed
{
    IndexMembership,
    BulkPrice,
    HistoricalPrice,
    SplitsAndDividends,
    EarningsCalendar,
    DividendCalendar,
    News,
    CompanyFinancials,
    FilingsArchive,
    ResearchModel,
    LocalModel,
    SearchTool,
    // OpenFIGI's mapping of a security's identifier to the tickers it traded under, keyless, asked by the history
    // pull alone for the holdings the provider's symbol lists carry under no code.
    IdentifierMapping,
    // The provider's delayed quote of one listing, asked by the quote job alone for a name page open in the session.
    Quote,
    // The Treasury's daily par yield curve for a year, keyless and free, asked once a night after the close, and by the verdict
    // sums a year a request outside the night.
    TreasuryYield,
    // Yahoo's daily chart and Nasdaq's quote, keyless and free, asked by the bar fetcher alone for a member whose row the
    // provider's day file refused.
    SubstituteBar,
    // Yahoo's quote summary of one stock's analysts, keyless and free, asked by the analyst job alone, for a chart page
    // opened and from 21.6 for each member the ratings refresh asks it for.
    Analyst,
    // TipRanks' recent ratings of one stock and its count of the month's calls, on the operator's key, asked by the
    // ratings job alone on a chart page's press.
    AnalystRatings,
    // From 21.6 FINRA's consolidated short interest, keyless and free, a settlement's members in one request, asked by the
    // short interest reader alone outside the night.
    ShortInterest,
    // From 21.6 the provider's earnings trends of many symbols in one request at one weighted call a symbol, asked by the
    // night's trends fetcher alone in the swing filter's step.
    EstimateTrends,
    // From 21.13 Yahoo's daily chart of WTI crude, keyless and free, one request a night, asked by the market series
    // fetcher alone in the fetch step, since the provider files no price of crude.
    OilChart,
    // From 21.13 Yahoo's spark of the market strip's symbols, keyless and free, every tile in one request, asked by the
    // read API alone for a page opened in the regular session and kept five minutes.
    StripQuotes,
    // On the operator's answer of 2026-11-17 the provider's list of the US exchanges' symbols with each company's name, one
    // request at a weight of one, asked by the names refresh alone in the off-peak run once a week.
    SymbolList,
    // From the 24.19 correction Yahoo's daily chart, Stooq's daily file and Tiingo's daily prices on the operator's key, asked
    // by the second source fill alone, by hand, for the holes inside a code's own prices.
    SecondSourcePrices,
    // From 24.47 the provider's live quote of many listings in one request, a page of symbols, asked by the fill check alone
    // after the close on each trading day, outside the night.
    LiveQuotes,
    // From 24.47 ntfy, one request a message to the operator's phone, on the topic the secrets file holds, sent by the order
    // changes and the fill check alone.
    PhoneMessages,
}

public readonly record struct StoreTouch(Store Store, Touch Touch);

public sealed record ComponentAccess(
    IReadOnlyList<StoreTouch> Stores,
    IReadOnlyList<Feed> Feeds)
{
    // The empty declaration. A component that touches no store says so, which is
    // a claim and not an omission: the mark renderer's blank matrix cells
    // are asserted as much as any filled one.
    public static ComponentAccess Nothing { get; } = new([], []);

    public Touch On(Store store) =>
        Stores
            .Where(entry => entry.Store == store)
            .Aggregate(Touch.None, (all, entry) => all | entry.Touch);
}

// A component of the catalogue in section 7.
//
// The declaration lives in the type because a declaration written beside the
// check that reads it is a second statement of one fact and nothing keeps the
// two together. It is an interface with a static abstract member rather than a
// plain static property, which is what CheckReach uses inside the suite: that
// one is discovered by the literal string "Reach", so a rename silently empties
// the population. A component declaration crosses an assembly boundary and is
// read reflectively from outside, so discovery is keyed on a type instead, and a
// type that opts in cannot then be missing the member.
public interface IComponent
{
    static abstract ComponentAccess Access { get; }
}
