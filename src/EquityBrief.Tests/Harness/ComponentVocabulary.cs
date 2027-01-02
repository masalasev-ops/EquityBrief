using System.Text.RegularExpressions;
using EquityBrief.Core.Components;
using DataStore = EquityBrief.Core.Components.Store;

namespace EquityBrief.Tests.Harness;

// The three vocabularies the corpus uses for one set of stores, and how they
// collapse into one.
//
// The catalogue names stores in prose, "membership", "bar store", "every store".
// The read and write matrix names them in column headings, some of which
// aggregate several. SCHEMA names them as tables, in snake case. Declaring in the
// finest vocabulary all three share, the SCHEMA table, means the other two are
// derived rather than tabulated, and only the residue needs a lexicon.
//
// The lexicon's force is that it is total in both directions: a term that
// resolves to nothing throws, and a term nobody uses is a fault. Neither half
// works alone. Without the first, an unrecognised cell reads as a component
// touching nothing; without the second, the lexicon rots as the document moves.
internal static class ComponentVocabulary
{
    // Store to SCHEMA table, derived from the member name rather than listed.
    internal static string TableName(DataStore store) =>
        Regex.Replace(store.ToString(), "(?<!^)([A-Z])", "_$1").ToLowerInvariant();

    // The columns of the read and write matrix, and what each holds. Six
    // aggregate, which section 16 states of itself: computed tables is the row
    // naming six stores, listings is the listings beside the rule each evening's
    // list was drawn by and, from 13.1, the sessions the setup families drew and
    // the page's list they drew, research and theme is the two research rows, sources is
    // source documents, version scores and blocks is the scores a night writes
    // beside the blocks frozen from them, which no component touches one of
    // without the other, fundamentals is the filings beside the copy each
    // fetch stores of what is as of the fetch, and beside the quarters the night
    // fetches after a report with the asks that fetched them, and pulled history
    // is the pulled bars beside the pulled earnings, which one pull writes and one
    // purge removes together, and beside them the surprises, the market series, and
    // the companies, their share counts, their splits and their revenue as first
    // filed, and from 14.8 today's members of the S&P 400 and 600, each a pull's
    // and removed whole with it, and from 23.3 the long history's snapshots,
    // holdings and spans off the funds' older filings, which no night reads. The fundamental readings are a computed table, one
    // row a member a night, as the swing readings are, and so are the family
    // results, one row a member a night under each setup family but the pullback.
    // From 13.9 the forward returns column holds the family trades beside the
    // forward returns, each a record of what became of a trade, and from the
    // market switches' ruling the bars column holds the index's and the VIX's
    // daily series beside the members' bars, each a fetched series of sessions.
    // From 14.3 the fundamentals column holds each member's company as a fetch
    // answered it, the listings column the sector heavyweights' reading of each
    // rebalance beside the families' lists, and the forward returns column the
    // heavyweights' holdings, each a record of what became of one. From 14.6 the
    // listings column holds each registered heavyweights rule's readings beside
    // the page's book's, the forward returns column each rule's holdings beside
    // the page's, and the fundamentals column the estimates the night asked for,
    // each an answer of the provider's fundamentals. From 15.1's second half the
    // computed tables column holds each S&P 400 and 600 member's answers under its
    // index's families, the listings column each index's nights and lists, and
    // the forward returns column each index's trades and heavyweight holdings.
    // From 15.4 the listings column holds the answer each recorded sweep states,
    // which a family's card reads beside its picks. From 15.2's second half the
    // computed tables column holds every member's readings each night and the
    // market switches the S&P 400's and 600's rules may read. From 18.1 the bars column holds the delayed quotes a name
    // page asked for beside the stored sessions, each a price, and the research requests column the pages' asks for them
    // beside the asks for a report, each a press's request the worker answers. From 18.2 the bars column holds the
    // Treasury's 10-year a session, a fetched series of sessions as the market series are, and the fundamentals column the
    // estimate trend each quarters fetch keeps and each dividend kept, each a provider's answer about a company. From 18.3
    // the computed tables column holds each name's typical earnings move and its long view, figures the night works out
    // for the name page as it works out the chart's averages. From 19.10 the forward returns column holds each stored
    // trade's fill at the next session's open beside the trades, each a record of what became of one. From 20.1 the
    // research and theme column holds the reading pins beside the sections a model wrote, each the version a local
    // model's readings are read under. From 20.2 the sources column holds the members' results releases and the days the
    // release fetch read for them beside the source documents, each a document the SEC filed and kept as its text. From
    // 20.3 the sources column holds the names and tickers each release's filer files under, read off its submissions
    // beside its releases, and the research and theme column the local model's readings of the releases and its probes'
    // answers beside the pins they are read under, each what a model wrote. From 20.4 that column is headed research and
    // readings, since the family rules read the release readings in it and the research sections stay barred to them.
    // From 20.9 it holds the idea generator's stored answers, what the local model answered over the loop's tables. From
    // 20.8 the forward returns column holds what each release answer came to on the settled setups beside the readings'
    // links, each a row the monthly run's readings step works from the ledger. From the 20.3 correction of 2026-10-22 the
    // sources column holds each stored filing's check of the exhibit its page names as the release beside its releases,
    // each what the SEC's page said of a filing kept. From 20.13 the fundamentals column holds the answers Yahoo and
    // TipRanks gave about a stock's analysts, each a provider's answer about a company, and the research requests column
    // a chart page's asks for them beside the asks for a report, each a press's request the worker answers. From 22.9 the
    // computed tables column holds each member's answer under Quality at a fair price, the listings column its nights and
    // the forward returns column its holdings, as the dip family's sit; and from 22.13 the Fundamentals family's answers,
    // nights and trades sit the same way. From 21.6 the fundamentals column holds the night's estimate trends and FINRA's
    // short interest, each a source's answer about a company. The bars column holds the Treasury's 3-month bill a session
    // the verdict sums keep, a fetched series of sessions as the 10-year is, and the forward returns column each rule's picks,
    // accounts, weeks, years and markets as a sums run walked them, each a record of what became of the trades. The news
    // column holds the stories and filings read before a buy beside the articles, with the version of the question asked of
    // each, the model's answer to it and each order's, as the labels and their pin sit there.
    internal static readonly (string Column, DataStore[] Stores)[] Columns =
    [
        ("Membership", [DataStore.Membership, DataStore.TickerJoin, DataStore.ListedName]),
        ("Bars", [DataStore.Bar, DataStore.MarketBar, DataStore.KeptBar, DataStore.LiveQuote, DataStore.TreasuryYield, DataStore.SplitEvent, DataStore.TreasuryBill]),
        ("Calendar", [DataStore.Calendar]),
        ("Pulled history", [DataStore.PulledBar, DataStore.SessionMark, DataStore.MarkRuling, DataStore.DataCheck, DataStore.PulledEarnings, DataStore.PulledSurprise, DataStore.PulledMarketBar, DataStore.PulledCompany, DataStore.PulledShares, DataStore.PulledSplit, DataStore.PulledRevenue, DataStore.PulledMember, DataStore.PulledIncome, DataStore.PulledSnapshot, DataStore.PulledHolding, DataStore.LongSnapshot, DataStore.LongHolding, DataStore.LongSpan, DataStore.LongBar, DataStore.LongMarketBar, DataStore.LongPrint, DataStore.LongSplit, DataStore.LongDividend, DataStore.LongFiling, DataStore.FilingText, DataStore.LongHeldNone, DataStore.LongFillBar, DataStore.LongFillHole, DataStore.SourceAsk, DataStore.LongFact]),
        ("Computed tables", [DataStore.SplitName, DataStore.EntryReading, DataStore.Indicator, DataStore.ChartCheck,DataStore.ChartAverage, DataStore.EarningsMove, DataStore.LongView, DataStore.Swing, DataStore.VolumeProfile, DataStore.Level, DataStore.Ladder, DataStore.Move, DataStore.PeerReading, DataStore.EarningsReaction, DataStore.SwingReading, DataStore.MarketReading, DataStore.GateResult, DataStore.FilterVersion, DataStore.ShapeProposal, DataStore.FundamentalReading, DataStore.FamilyResult, DataStore.IndexFamilyResult, DataStore.DipResult, DataStore.MemberReading, DataStore.SwitchReading, DataStore.FundamentalScore, DataStore.QualityResult, DataStore.ImprovingResult]),
        ("Listings", [DataStore.Listing, DataStore.ListRule, DataStore.FamilyNight, DataStore.FamilyPick, DataStore.HeavyweightNight, DataStore.HeavyweightRuleNight, DataStore.IndexFamilyNight, DataStore.IndexFamilyPick, DataStore.DipNight, DataStore.DipPick, DataStore.IndexHeavyweightRuleNight, DataStore.SweepAnswer, DataStore.DecisionCard, DataStore.RuleNight, DataStore.FormingRow, DataStore.QualityNight, DataStore.ImprovingNight]),
        ("Forward returns", [DataStore.ForwardReturn, DataStore.FamilyTrade, DataStore.HeavyweightHolding, DataStore.HeavyweightRuleHolding, DataStore.IndexFamilyTrade, DataStore.DipTrade, DataStore.IndexHeavyweightHolding, DataStore.IndexRuleTrade, DataStore.IndexHeavyweightRuleHolding, DataStore.RuleRecord, DataStore.RulePick, DataStore.TradeFill, DataStore.AccountFill, DataStore.RangeFill, DataStore.Setup, DataStore.SetupNight, DataStore.LedgerSummary, DataStore.LedgerReading, DataStore.SessionReading, DataStore.SessionReadingYear, DataStore.OrderChange, DataStore.PlanState, DataStore.FillCheck, DataStore.ReachCheck, DataStore.FillOdds, DataStore.TrailStop, DataStore.PicksProof, DataStore.SiteSweep, DataStore.UnreliableMark, DataStore.PriceCheck, DataStore.CheckSettled, DataStore.LoopRun, DataStore.LoopProposal, DataStore.LoopTest, DataStore.LoopFinding, DataStore.LoopReading, DataStore.LoopModel, DataStore.LoopReference, DataStore.LoopRule, DataStore.LoopRuleYear, DataStore.LoopRuleUnit, DataStore.BookRecord, DataStore.LoopPooled, DataStore.LoopLink, DataStore.ReleaseAnswerEdge, DataStore.LoopApplied, DataStore.PromotionSwap, DataStore.ProvisionalSetting, DataStore.LoopAlarm, DataStore.QualityHolding, DataStore.ImprovingTrade, DataStore.LongSetup, DataStore.LongReading, DataStore.DepartedSetup, DataStore.LongSearch, DataStore.PlanPoint, DataStore.LongOutlier, DataStore.Notebook, DataStore.Survivor, DataStore.SurvivorState, DataStore.SurvivorPick, DataStore.SurvivorBookNight, DataStore.BuyRangeWidth, DataStore.WaitingVariant, DataStore.WaitingVariantStop, DataStore.TestPast, DataStore.WaitingVariantTrade, DataStore.Recipe, DataStore.RecipeRun, DataStore.RecipeReading, DataStore.DataRequest, DataStore.PartnerRun, DataStore.PartnerCell, DataStore.Review, DataStore.PlanOdds, DataStore.VerdictTrade, DataStore.VerdictAccount, DataStore.VerdictWeek, DataStore.VerdictYear, DataStore.VerdictMarket, DataStore.VerdictRevision, DataStore.VerdictBasis, DataStore.MonthWinner, DataStore.TakeProfitDay, DataStore.TakeProfitVariant, DataStore.TakeProfitTrade, DataStore.StopDay, DataStore.StopVariant, DataStore.StopTrade]),
        ("Facts", [DataStore.Facts]),
        ("Fundamentals", [DataStore.Fundamentals, DataStore.FundamentalsSnapshot, DataStore.ReportedQuarter, DataStore.QuarterAsk, DataStore.Company, DataStore.EstimateReading, DataStore.DividendReading, DataStore.EstimateTrend, DataStore.DividendEvent, DataStore.FiledFact, DataStore.FiledFactPull, DataStore.FallbackFact, DataStore.FilingDay, DataStore.InsiderTrade, DataStore.InsiderRead, DataStore.SecTicker, DataStore.AnalystView, DataStore.AnalystRating, DataStore.EstimateTrendNight, DataStore.ShortInterest]),
        ("News", [DataStore.NewsPulse, DataStore.NewsArticle, DataStore.NewsLabel, DataStore.LabelPin, DataStore.NewsPress, DataStore.NewsTestStory, DataStore.NewsTestRun, DataStore.NewsStudyTrade, DataStore.NewsStudyStock, DataStore.NewsStudyCall, DataStore.NewsStudyStory, DataStore.NewsStudyAnswer, DataStore.NewsStudyTicker, DataStore.NewsStudyMarket, DataStore.NewsStudyTradeStory, DataStore.NewsStudyTradeFigure, DataStore.NewsStudyTradeAnswer, DataStore.OrderNewsPin, DataStore.OrderNewsRead, DataStore.OrderStory, DataStore.OrderStoryAnswer, DataStore.OrderStoryWhose, DataStore.OrderNews, DataStore.OrderAgreement, DataStore.StockDeal, DataStore.IndustryStory, DataStore.IndustryStoryAnswer]),
        ("Research and readings", [DataStore.ResearchSection, DataStore.ThemeSection, DataStore.ReadingPin, DataStore.ReleaseReading, DataStore.ReleaseProbe, DataStore.LoopIdea, DataStore.JudgeFact, DataStore.JudgeNaming, DataStore.JudgePin, DataStore.JudgeRun, DataStore.JudgeAsk, DataStore.JudgePick, DataStore.PromotionCase, DataStore.PromotionCaseWords, DataStore.TradeStory, DataStore.ResearchAsk, DataStore.ResearchFailure, DataStore.ResearchIdea, DataStore.IdeaBoxAnswer, DataStore.PickerRuleAsk, DataStore.PickerRule, DataStore.PickerVersion, DataStore.PickerVersionEvent, DataStore.PickerPastCase, DataStore.PartnerPick, DataStore.JudgeReview, DataStore.JudgeReviewAsk, DataStore.PickerLesson, DataStore.PickerDraw]),
        ("Sources", [DataStore.SourceDocument, DataStore.ReleaseDocument, DataStore.ReleaseCheck, DataStore.ReleaseDay, DataStore.ReleaseFiler]),
        ("Candidate register", [DataStore.CandidateRegister]),
        ("Rule versions", [DataStore.RuleVersion]),
        ("Version scores and blocks", [DataStore.VersionScore, DataStore.VersionBlock]),
        ("Series state", [DataStore.SeriesState, DataStore.DividendWait, DataStore.LateBarAsk]),
        ("Research requests", [DataStore.ResearchRequest, DataStore.QuoteRequest, DataStore.AnalystRequest]),
        ("Watch list", [DataStore.WatchList, DataStore.TakenTrade, DataStore.TakenRecord, DataStore.LoopDecision, DataStore.PromotionPress, DataStore.IdeaBox, DataStore.IdeaBoxConfirm, DataStore.PickerVersionPress, DataStore.TakeProfitDecision]),
        ("Run log", [DataStore.RunLog]),
    ];

    // Empty from 8.3, and kept rather than deleted.
    //
    // It held the candidate register until the registrar arrived with its column,
    // which was the one omission section 16's key gave no reason for. Keeping the
    // list is what lets the other direction be asserted: a store dropped out of
    // the matrix later would have to be written in here to pass, which is a line
    // somebody has to choose to add rather than an absence nothing notices.
    internal static readonly DataStore[] WithoutAColumn = [];

    internal static string ColumnFor(DataStore store) =>
        Columns.FirstOrDefault(column => column.Stores.Contains(store)).Column
        ?? throw new InvalidOperationException(
            $"{store} has no column in the read and write matrix and is not declared as one that " +
            "lacks one. A store nobody placed in the matrix is a store the matrix cannot assert.");

    // A heading as the table reader hands it over. The reader turns a <br> into
    // a space, so "Member<br>ship" arrives as "Member ship" and the spaces have
    // to go rather than merely be trimmed.
    static string Normalised(string text) =>
        Regex.Replace(text, "[^A-Za-z]", string.Empty).ToLowerInvariant();

    internal static DataStore[] StoresIn(string columnHeading)
    {
        var wanted = Normalised(columnHeading);

        var match = Columns.FirstOrDefault(column => Normalised(column.Column) == wanted);

        return match.Stores
            ?? throw new InvalidOperationException(
                $"The read and write matrix carries a column '{columnHeading}' that maps to no " +
                "store. A column nobody mapped is one claim per row made against nothing.");
    }

    // Whole-cell phrases, matched before the cell is split on commas, because
    // splitting them produces fragments that resolve to nothing.
    static readonly Dictionary<string, DataStore[]> WholeCells = new(StringComparer.OrdinalIgnoreCase)
    {
        ["every store but the pulled history and its bars read from 19.11 for the chart page and its long snapshots and holdings read from 23.3 for the History page and its long bars and long filings read from the 23.4 correction for the marking page and its splits read from the 23.10 correction for the Run page and but the long ledger's setups and departed setups from 23.6 and every member's readings on every session from 24.19"] = [.. Columns.SelectMany(column => column.Stores).Except([DataStore.LongSetup, DataStore.DepartedSetup, DataStore.SessionReading, DataStore.PulledEarnings, DataStore.PulledSurprise, DataStore.PulledMarketBar, DataStore.PulledCompany, DataStore.PulledShares, DataStore.PulledRevenue, DataStore.PulledMember, DataStore.PulledIncome, DataStore.PulledSnapshot, DataStore.PulledHolding, DataStore.LongSpan, DataStore.LongMarketBar, DataStore.LongPrint, DataStore.LongSplit, DataStore.LongDividend, DataStore.LongFact])],
        ["none"] = [],
        ["read API"] = [],
        ["a file the user chooses"] = [],
        ["files in the checkout's sampleReports folder"] = [],
        ["every component that writes appends"] = [DataStore.RunLog],
        ["the store's schema"] = [],
        ["the store's schema version"] = [],
        // Prose describing a hand-off rather than a store. The trend classifier
        // returns its label to a caller; nothing is written. The caller is the
        // ladder builder rather than the facts assembler, settled at 4.0,
        // because the facts assembler is built a phase after the screen that
        // draws the label and the ladder row is where the label is stored.
        ["returns the label to the ladder builder"] = [],
        // The harness writes files, not stores, which is the distinction the
        // section 16 key draws for it in so many words.
        ["the phase report, as a page and as data"] = [],
        ["this document, the code, and the fixture, including the fixture's own store; never a store under the data root"] = [],
        // The replay reads and writes two copies outside the data root, which are not the store (see SCHEMA's paragraph
        // on a replay's copy), and keeps its record as a file.
        ["two copies of the store made in a folder outside the data root; never the store under the data root but to copy it, opened for reading alone while the night's lock is held"] = [],
        ["the two copies, removed when the record is kept, and the replay's record, a file under the data root"] = [],
    };

    // Terms naming a feed rather than a store. A feed has no column, and saying
    // so here is what keeps it from reading as a component touching nothing.
    static readonly Dictionary<string, Feed> Feeds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["index membership feed"] = Feed.IndexMembership,
        ["bulk price feed"] = Feed.BulkPrice,
        ["historical price feed"] = Feed.HistoricalPrice,
        ["splits and dividends feed"] = Feed.SplitsAndDividends,
        ["earnings calendar feed"] = Feed.EarningsCalendar,
        ["dividend calendar feed"] = Feed.DividendCalendar,
        ["news feed"] = Feed.News,
        ["company financials"] = Feed.CompanyFinancials,
        ["company financials feed"] = Feed.CompanyFinancials,
        ["filings archive"] = Feed.FilingsArchive,
        ["research model"] = Feed.ResearchModel,
        ["local model"] = Feed.LocalModel,
        ["search tool"] = Feed.SearchTool,
        ["identifier mapping feed"] = Feed.IdentifierMapping,
        ["quote feed"] = Feed.Quote,
        ["Treasury yield feed"] = Feed.TreasuryYield,
        ["substitute bar feed"] = Feed.SubstituteBar,
        ["analyst feed"] = Feed.Analyst,
        ["ratings feed"] = Feed.AnalystRatings,
        ["short interest feed"] = Feed.ShortInterest,
        ["symbol list feed"] = Feed.SymbolList,
        ["estimate trends feed"] = Feed.EstimateTrends,
        ["oil chart feed"] = Feed.OilChart,
        ["strip quote feed"] = Feed.StripQuotes,
        ["second source feed"] = Feed.SecondSourcePrices,
        ["live quotes feed"] = Feed.LiveQuotes,
        ["phone messages"] = Feed.PhoneMessages,
    };

    // Prose that names a store under a name the mechanical rule does not reach.
    static readonly Dictionary<string, DataStore> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bar store"] = DataStore.Bar,
        ["kept bars"] = DataStore.KeptBar,
        ["run log"] = DataStore.RunLog,
        ["news pulse"] = DataStore.NewsPulse,
        ["news articles"] = DataStore.NewsArticle,
        ["news labels"] = DataStore.NewsLabel,
        ["forward returns"] = DataStore.ForwardReturn,
        ["research store"] = DataStore.ResearchSection,
        ["theme store"] = DataStore.ThemeSection,
        ["source documents"] = DataStore.SourceDocument,
        ["series state"] = DataStore.SeriesState,
        ["listings"] = DataStore.Listing,
        ["list rules"] = DataStore.ListRule,
        ["family results"] = DataStore.FamilyResult,
        ["family nights"] = DataStore.FamilyNight,
        ["family picks"] = DataStore.FamilyPick,
        ["family trades"] = DataStore.FamilyTrade,
        ["indicators"] = DataStore.Indicator,
        ["chart averages"] = DataStore.ChartAverage,
        ["earnings moves"] = DataStore.EarningsMove,
        ["long views"] = DataStore.LongView,
        ["live quotes"] = DataStore.LiveQuote,
        ["quote requests"] = DataStore.QuoteRequest,
        ["analyst requests"] = DataStore.AnalystRequest,
        ["analyst views"] = DataStore.AnalystView,
        ["analyst ratings"] = DataStore.AnalystRating,
        ["swings"] = DataStore.Swing,
        ["volume profile"] = DataStore.VolumeProfile,
        ["levels"] = DataStore.Level,
        ["ladders"] = DataStore.Ladder,
        ["moves"] = DataStore.Move,
        ["peer readings"] = DataStore.PeerReading,
        ["earnings reactions"] = DataStore.EarningsReaction,
        ["swing readings"] = DataStore.SwingReading,
        ["market readings"] = DataStore.MarketReading,
        ["gate results"] = DataStore.GateResult,
        ["filter versions"] = DataStore.FilterVersion,
        ["shape proposals"] = DataStore.ShapeProposal,
        ["facts"] = DataStore.Facts,
        ["fundamentals"] = DataStore.Fundamentals,
        ["fundamentals snapshots"] = DataStore.FundamentalsSnapshot,
        ["reported quarters"] = DataStore.ReportedQuarter,
        ["quarter asks"] = DataStore.QuarterAsk,
        ["companies"] = DataStore.Company,
        ["heavyweight nights"] = DataStore.HeavyweightNight,
        ["heavyweight holdings"] = DataStore.HeavyweightHolding,
        ["heavyweight rule nights"] = DataStore.HeavyweightRuleNight,
        ["heavyweight rule holdings"] = DataStore.HeavyweightRuleHolding,
        ["index family nights"] = DataStore.IndexFamilyNight,
        ["index family results"] = DataStore.IndexFamilyResult,
        ["index family picks"] = DataStore.IndexFamilyPick,
        ["index family trades"] = DataStore.IndexFamilyTrade,
        ["index heavyweight holdings"] = DataStore.IndexHeavyweightHolding,
        ["index rule trades"] = DataStore.IndexRuleTrade,
        ["index heavyweight rule nights"] = DataStore.IndexHeavyweightRuleNight,
        ["index heavyweight rule holdings"] = DataStore.IndexHeavyweightRuleHolding,
        ["dip nights"] = DataStore.DipNight,
        ["dip results"] = DataStore.DipResult,
        ["dip picks"] = DataStore.DipPick,
        ["dip trades"] = DataStore.DipTrade,
        ["quality nights"] = DataStore.QualityNight,
        ["quality results"] = DataStore.QualityResult,
        ["quality holdings"] = DataStore.QualityHolding,
        ["improving nights"] = DataStore.ImprovingNight,
        ["improving results"] = DataStore.ImprovingResult,
        ["improving trades"] = DataStore.ImprovingTrade,
        ["sweep answers"] = DataStore.SweepAnswer,
        ["decision cards"] = DataStore.DecisionCard,
        ["rule records"] = DataStore.RuleRecord,
        ["rule nights"] = DataStore.RuleNight,
        ["rule picks"] = DataStore.RulePick,
        ["trade fills"] = DataStore.TradeFill,
        ["account fills"] = DataStore.AccountFill,
        ["range fills"] = DataStore.RangeFill,
        ["forming rows"] = DataStore.FormingRow,
        ["setups"] = DataStore.Setup,
        ["setup nights"] = DataStore.SetupNight,
        ["ledger summaries"] = DataStore.LedgerSummary,
        ["ledger readings"] = DataStore.LedgerReading,
        ["every member's readings on every session"] = DataStore.SessionReading,
        ["session reading years"] = DataStore.SessionReadingYear,
        ["loop runs"] = DataStore.LoopRun,
        ["loop proposals"] = DataStore.LoopProposal,
        ["loop tests"] = DataStore.LoopTest,
        ["loop findings"] = DataStore.LoopFinding,
        ["loop readings"] = DataStore.LoopReading,
        ["loop models"] = DataStore.LoopModel,
        ["loop references"] = DataStore.LoopReference,
        ["rule tests"] = DataStore.LoopRule,
        ["rule test years"] = DataStore.LoopRuleYear,
        ["rule test units"] = DataStore.LoopRuleUnit,
        ["book records"] = DataStore.BookRecord,
        ["pooled verdicts"] = DataStore.LoopPooled,
        ["reading links"] = DataStore.LoopLink,
        ["release answer edges"] = DataStore.ReleaseAnswerEdge,
        ["loop decisions"] = DataStore.LoopDecision,
        ["loop applications"] = DataStore.LoopApplied,
        ["provisional settings"] = DataStore.ProvisionalSetting,
        ["alarm periods"] = DataStore.LoopAlarm,
        ["filed facts"] = DataStore.FiledFact,
        ["facts pulls"] = DataStore.FiledFactPull,
        ["fallback facts"] = DataStore.FallbackFact,
        ["filing days"] = DataStore.FilingDay,
        ["insider trades"] = DataStore.InsiderTrade,
        ["insider reads"] = DataStore.InsiderRead,
        ["SEC tickers"] = DataStore.SecTicker,
        ["reading pins"] = DataStore.ReadingPin,
        ["label pins"] = DataStore.LabelPin,
        ["release documents"] = DataStore.ReleaseDocument,
        ["release checks"] = DataStore.ReleaseCheck,
        ["release days"] = DataStore.ReleaseDay,
        ["release filers"] = DataStore.ReleaseFiler,
        ["release readings"] = DataStore.ReleaseReading,
        ["release probes"] = DataStore.ReleaseProbe,
        ["loop ideas"] = DataStore.LoopIdea,
        ["promotion cases"] = DataStore.PromotionCase,
        ["promotion case words"] = DataStore.PromotionCaseWords,
        ["trade stories"] = DataStore.TradeStory,
        ["order news pins"] = DataStore.OrderNewsPin,
        ["order news reads"] = DataStore.OrderNewsRead,
        ["order stories"] = DataStore.OrderStory,
        ["order story answers"] = DataStore.OrderStoryAnswer,
        ["order story owners"] = DataStore.OrderStoryWhose,
        ["news presses"] = DataStore.NewsPress,
        ["news test stories"] = DataStore.NewsTestStory,
        ["news test runs"] = DataStore.NewsTestRun,
        ["news study trades"] = DataStore.NewsStudyTrade,
        ["news study stocks"] = DataStore.NewsStudyStock,
        ["news study calls"] = DataStore.NewsStudyCall,
        ["news study stories"] = DataStore.NewsStudyStory,
        ["news study answers"] = DataStore.NewsStudyAnswer,
        ["news study tickers"] = DataStore.NewsStudyTicker,
        ["news study market"] = DataStore.NewsStudyMarket,
        ["news study trade stories"] = DataStore.NewsStudyTradeStory,
        ["news study trade figures"] = DataStore.NewsStudyTradeFigure,
        ["news study trade answers"] = DataStore.NewsStudyTradeAnswer,
        ["order news"] = DataStore.OrderNews,
        ["order agreements"] = DataStore.OrderAgreement,
        ["stock deals"] = DataStore.StockDeal,
        ["industry stories"] = DataStore.IndustryStory,
        ["industry story answers"] = DataStore.IndustryStoryAnswer,
        ["promotion presses"] = DataStore.PromotionPress,
        ["promotion swaps"] = DataStore.PromotionSwap,
        ["notebook"] = DataStore.Notebook,
        ["survivors"] = DataStore.Survivor,
        ["survivor states"] = DataStore.SurvivorState,
        ["survivor picks"] = DataStore.SurvivorPick,
        ["survivor book nights"] = DataStore.SurvivorBookNight,
        ["waiting variants"] = DataStore.WaitingVariant,
        ["waiting variant stops"] = DataStore.WaitingVariantStop,
        ["test past results"] = DataStore.TestPast,
        ["waiting variant trades"] = DataStore.WaitingVariantTrade,
        ["reading recipes"] = DataStore.Recipe,
        ["recipe runs"] = DataStore.RecipeRun,
        ["recipe readings"] = DataStore.RecipeReading,
        ["data requests"] = DataStore.DataRequest,
        ["partner runs"] = DataStore.PartnerRun,
        ["partner tables"] = DataStore.PartnerCell,
        ["partner picks"] = DataStore.PartnerPick,
        ["plan odds"] = DataStore.PlanOdds,
        ["reviews"] = DataStore.Review,
        ["research asks"] = DataStore.ResearchAsk,
        ["picker rule asks"] = DataStore.PickerRuleAsk,
        ["picker rules"] = DataStore.PickerRule,
        ["picker versions"] = DataStore.PickerVersion,
        ["picker version events"] = DataStore.PickerVersionEvent,
        ["picker version presses"] = DataStore.PickerVersionPress,
        ["picker past cases"] = DataStore.PickerPastCase,
        ["research failures"] = DataStore.ResearchFailure,
        ["research ideas"] = DataStore.ResearchIdea,
        ["buy range widths"] = DataStore.BuyRangeWidth,
        ["ideas typed"] = DataStore.IdeaBox,
        ["idea box answers"] = DataStore.IdeaBoxAnswer,
        ["ideas confirmed"] = DataStore.IdeaBoxConfirm,
        ["estimate readings"] = DataStore.EstimateReading,
        ["fundamental readings"] = DataStore.FundamentalReading,
        ["member readings"] = DataStore.MemberReading,
        ["fundamental scores"] = DataStore.FundamentalScore,
        ["switch readings"] = DataStore.SwitchReading,
        ["membership"] = DataStore.Membership,
        ["calendar"] = DataStore.Calendar,
        ["pulled bars"] = DataStore.PulledBar,
        ["pulled earnings"] = DataStore.PulledEarnings,
        ["pulled surprises"] = DataStore.PulledSurprise,
        ["pulled market series"] = DataStore.PulledMarketBar,
        ["pulled companies"] = DataStore.PulledCompany,
        ["pulled share counts"] = DataStore.PulledShares,
        ["pulled splits"] = DataStore.PulledSplit,
        ["pulled revenue"] = DataStore.PulledRevenue,
        ["pulled members"] = DataStore.PulledMember,
        ["pulled income"] = DataStore.PulledIncome,
        ["pulled snapshots"] = DataStore.PulledSnapshot,
        ["pulled holdings"] = DataStore.PulledHolding,
        ["market series"] = DataStore.MarketBar,
        ["candidate register"] = DataStore.CandidateRegister,
        ["rule versions"] = DataStore.RuleVersion,
        ["version scores"] = DataStore.VersionScore,
        ["version blocks"] = DataStore.VersionBlock,
        ["research requests"] = DataStore.ResearchRequest,
        ["watch list"] = DataStore.WatchList,
        ["taken trades"] = DataStore.TakenTrade,
        ["taken records"] = DataStore.TakenRecord,
        ["dividend readings"] = DataStore.DividendReading,
        ["estimate trends"] = DataStore.EstimateTrend,
        ["dividend events"] = DataStore.DividendEvent,
        ["ticker joins"] = DataStore.TickerJoin,
        ["listed names"] = DataStore.ListedName,
        ["judge facts"] = DataStore.JudgeFact,
        ["judge naming tests"] = DataStore.JudgeNaming,
        ["judge pins"] = DataStore.JudgePin,
        ["judge runs"] = DataStore.JudgeRun,
        ["judge questions"] = DataStore.JudgeAsk,
        ["judge picks"] = DataStore.JudgePick,
        ["judge reviews"] = DataStore.JudgeReview,
        ["judge review asks"] = DataStore.JudgeReviewAsk,
        ["picker lessons"] = DataStore.PickerLesson,
        ["picker draws"] = DataStore.PickerDraw,
        ["session marks"] = DataStore.SessionMark,
        ["marks ruled"] = DataStore.MarkRuling,
        ["long setups"] = DataStore.LongSetup,
        ["long readings"] = DataStore.LongReading,
        ["departed setups"] = DataStore.DepartedSetup,
        ["long searches"] = DataStore.LongSearch,
        ["plan points"] = DataStore.PlanPoint,
        ["long outliers"] = DataStore.LongOutlier,
        ["data checks"] = DataStore.DataCheck,
        ["long snapshots"] = DataStore.LongSnapshot,
        ["long holdings"] = DataStore.LongHolding,
        ["long spans"] = DataStore.LongSpan,
        ["long bars"] = DataStore.LongBar,
        ["long market bars"] = DataStore.LongMarketBar,
        ["long prints"] = DataStore.LongPrint,
        ["long splits"] = DataStore.LongSplit,
        ["long dividends"] = DataStore.LongDividend,
        ["long filings"] = DataStore.LongFiling,
        ["filing texts"] = DataStore.FilingText,
        ["long held none"] = DataStore.LongHeldNone,
        ["long filled bars"] = DataStore.LongFillBar,
        ["long fill holes"] = DataStore.LongFillHole,
        ["source asks"] = DataStore.SourceAsk,
        ["order changes"] = DataStore.OrderChange,
        ["plan states"] = DataStore.PlanState,
        ["fill checks"] = DataStore.FillCheck,
        ["reach checks"] = DataStore.ReachCheck,
        ["fill odds"] = DataStore.FillOdds,
        ["trailing stops"] = DataStore.TrailStop,
        ["picks proofs"] = DataStore.PicksProof,
        ["site sweeps"] = DataStore.SiteSweep,
        ["unreliable marks"] = DataStore.UnreliableMark,
        ["price checks"] = DataStore.PriceCheck,
        ["differences settled"] = DataStore.CheckSettled,
        ["long facts"] = DataStore.LongFact,
        ["dividend waits"] = DataStore.DividendWait,
        ["late bar asks"] = DataStore.LateBarAsk,
        ["entry readings"] = DataStore.EntryReading,
        ["split names"] = DataStore.SplitName,
        ["insider trades"] = DataStore.InsiderTrade,
        ["chart checks"] = DataStore.ChartCheck,
        ["split events"] = DataStore.SplitEvent,
        ["Treasury yields"] = DataStore.TreasuryYield,
        ["night estimate trends"] = DataStore.EstimateTrendNight,
        ["short interest"] = DataStore.ShortInterest,
        ["Treasury bills"] = DataStore.TreasuryBill,
        ["verdict trades"] = DataStore.VerdictTrade,
        ["verdict accounts"] = DataStore.VerdictAccount,
        ["verdict weeks"] = DataStore.VerdictWeek,
        ["verdict years"] = DataStore.VerdictYear,
        ["verdict markets"] = DataStore.VerdictMarket,
        ["verdict revisions"] = DataStore.VerdictRevision,
        ["verdict bases"] = DataStore.VerdictBasis,
        ["month winners"] = DataStore.MonthWinner,
        ["take-profit long tests"] = DataStore.TakeProfitDay,
        ["take-profit variants"] = DataStore.TakeProfitVariant,
        ["take-profit trades"] = DataStore.TakeProfitTrade,
        ["take-profit decisions"] = DataStore.TakeProfitDecision,
        ["stop long tests"] = DataStore.StopDay,
        ["stop versions"] = DataStore.StopVariant,
        ["stop trades"] = DataStore.StopTrade,
    };

    internal sealed record CellReading(DataStore[] Stores, Feed[] Feeds, string[] Unresolved);

    internal static CellReading Read(string cell)
    {
        var text = cell.Trim();

        if (text.Length == 0)
        {
            return new CellReading([], [], []);
        }

        if (WholeCells.TryGetValue(text, out var whole))
        {
            return new CellReading(whole, [], []);
        }

        var stores = new List<DataStore>();
        var feeds = new List<Feed>();
        var unresolved = new List<string>();

        foreach (var raw in text.Split(','))
        {
            // A parenthetical is a note about when, not a name.
            var term = Regex.Replace(raw, @"\(.*?\)", string.Empty).Trim();

            if (term.Length == 0)
            {
                continue;
            }

            if (Aliases.TryGetValue(term, out var store))
            {
                stores.Add(store);
            }
            else if (Feeds.TryGetValue(term, out var feed))
            {
                feeds.Add(feed);
            }
            else if (WholeCells.TryGetValue(term, out var nested))
            {
                stores.AddRange(nested);
            }
            else
            {
                unresolved.Add(term);
            }
        }

        return new CellReading([.. stores.Distinct()], [.. feeds.Distinct()], [.. unresolved]);
    }

    // Every phrase the lexicon carries, so the reverse direction can assert that
    // nothing in it has stopped being used.
    internal static IReadOnlyList<string> Lexicon() =>
        [.. WholeCells.Keys, .. Feeds.Keys, .. Aliases.Keys];
}
