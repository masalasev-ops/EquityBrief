using EquityBrief.Core.News;
using EquityBrief.Api.Passes;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Levels;
using EquityBrief.Core.Quotes;
using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Spending;
using EquityBrief.Core.Components;
using EquityBrief.Core.Facts;
using EquityBrief.Core.Research;
using EquityBrief.Core.Rules;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Api.Reading;

// One stored bar, handed over exactly as the store holds it.
//
// The prices are decimal because the money rule is decimal in code and TEXT in
// storage, and they cross that boundary through Money and nowhere else. Volume
// is a long because the column is INTEGER.
public sealed record BarRow(
    string Ticker,
    DateOnly SessionDate,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume);

// One stored indicator, handed over exactly as the store holds it.
//
// Value is a nullable double because the column is REAL and nullable, and an
// indicator whose window is longer than the history behind its session has no
// value. BarCount is what makes that null legible, and it is served rather than
// dropped: a reader who sees no long average is owed the count that explains it.
public sealed record IndicatorRow(
    string Ticker,
    DateOnly SessionDate,
    string Name,
    double? Value,
    int BarCount);

// One of a name's chart averages over the sessions its indicator rows leave empty, as the night stored it: the values by
// session, the pull the sessions before the year came from, and why none was read where none was.
public sealed record ChartAverageRow(
    string Name,
    DateOnly Night,
    IReadOnlyList<(DateOnly Session, double Value)> Values,
    string? Pull,
    string? Reason);

// One stored level band, handed over exactly as the store holds it.
//
// The members arrive as the JSON string the column holds rather than parsed
// into a shape of this project's own. Parsing here would put a second reading of
// that column beside the level builder's writing of it, and the surface that
// draws the summary table is the one that has to understand it.
public sealed record LevelRow(
    string Ticker,
    DateOnly AsOf,
    decimal LowEdge,
    decimal HighEdge,
    string Role,
    bool Immediate,
    int Strength,
    bool HasNonAverageAnchor,
    string Members);

// One band of a name's volume profile, as stored.
public sealed record ProfileRow(
    string Ticker,
    DateOnly AsOf,
    decimal BandLow,
    decimal BandHigh,
    long Shares,
    double ShareOfPeriod);

// One dated event the calendar holds for a name, as stored.
public sealed record CalendarRow(string Ticker, DateOnly EventDate, string Kind, string Timing, string Detail);

// A name's ladder row for one night: the trend state and the plan as stored.
// The plan is handed over as the stored JSON rather than parsed, because
// parsing it here would make this surface the second place the plan's shape is
// stated.
//
// A stock with too few sessions for its averages carries, worked as the page is read, why its plan reads its levels alone,
// or why none could be drawn.
public sealed record LadderRow(string Ticker, DateOnly AsOf, string TrendState, string Plan, string? ShortNote = null, string? ShortWhy = null);

// A name whose stored series the corporate action check marked suspect, as its row holds
// it: the reason its last refetch failed for, the instant it was last asked for, and how
// many nights after the one that marked it it has been asked for again. Every field is
// the stored column, and the instant stays the text the check wrote.
public sealed record SuspectSeriesRow(string Ticker, string? Reason, string CheckedAt, int Retries, IReadOnlyList<DateOnly>? Copied = null);

// A member the backfill asked for a year for and got none, as the newest of its rows naming
// the member says: the nights it was asked for, the session it was last asked for on, and
// the session it is next asked for on, null where that is the next night.
public sealed record NoYearRow(string Ticker, int Nights, DateOnly? Last, DateOnly? Next);

// One stored filing, as the store holds it. The payload and the source are handed
// over as written rather than unpacked here, because the read surface hands back
// stored values unchanged and a reader that picked figures out of the JSON would
// be deciding which of them the page may have.
public sealed record FilingRow(string Ticker, DateOnly FilingDate, string Payload, string Source)
{
    // Why the row's archive parts are not on file, where they were read under a filer other than the company's own.
    // see: A stored fundamentals row read under a filer other than the company's own is not on file until its figures are fetched again
    public string? OtherFiler { get; init; }
}

// The newest version of one of a name's sections, and where the checker left it.
//
// The prose is not carried. What the page draws from this at 6.4 is whether a
// section was left out and why, and the written sections are drawn from 6.8,
// where each carries its own date and model beside it.
public sealed record SectionStateRow(string Section, int Version, DateOnly AsOf, string Status, string? Reason);

// The version of one of a name's sections a reader is shown: the newest the
// claim checker accepted, with the date it was written on and the model that
// wrote it. A newer version still waiting on its retry, or refused, does not take
// its place, because what a reader is shown is what passed.
//
// The prose and the source list are handed back as stored. What 6.6 draws from
// them is the cause of each move, in the moves table, and the provenance footer's
// date and model; the sections themselves are drawn from 6.8.
public sealed record WrittenSectionRow(string Section, int Version, DateOnly AsOf, string Model, string Prose, string SourceIds, string? Parts = null);

// One document a written section cites, as stored, less the body: the dates-and-sources
// region draws what it was, when it was published and where it is, and a reader follows
// the link for the text.
// A cited document as the page lists it, with its whole stored text, which says whether it names the company or its
// industry.
public sealed record CitedDocumentRow(string Id, string Url, string Title, DateOnly? PublishedOn, string Admissibility, string Text = "");

// The date one of a name's accepted sections was written on, as of a night, which is
// what tonight's header counts fresh prose against reused from.
public sealed record WrittenOnRow(string Ticker, string Section, DateOnly AsOf);

// One section that fell back on a night, from either store. `Subject` is a
// ticker for a name's section and a theme for a theme's, which is what the run
// page names beside the section.
public sealed record FellBackRow(string Subject, string Section, int Version, string? Reason);

// The high and the low of the sessions one move spans, which is what section
// 15.9's fact strip states. A name with no annotated move has none.
public sealed record YearExtremes(string Ticker, decimal High, DateOnly HighOn, decimal Low, DateOnly LowOn, int Sessions);

// One listing row, as the store holds it.
//
// `Reasons` and `PlanAtListing` arrive as the JSON the builder wrote, because
// the read surface hands back stored values unchanged and parsing one into a
// shape would be deriving.
//
// `BandStrength` is null on a row written before the listing recorded it, which is a row the
// comparison of tonight's orders does not read.
// see: A listing records the band strength the old order read, and the three orders are compared over the nights that recorded it
// Whether the evening listed the name, read by the rule that listed that evening: a reason firing
// before the switch and the swing filter passing it from the switch; and that rule.
// see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it
public sealed record ListingRow(
    string Ticker,
    DateOnly SessionDate,
    string Reasons,
    int FiredCount,
    string PlanAtListing,
    int? BandStrength = null,
    bool? Listed = null,
    string? Rule = null)
{
    public bool IsListed => Listed ?? FiredCount > 0;

    public string ListedBy => Rule ?? EquityBrief.Core.Shortlist.ListRules.Reasons;
}

// One stage of one run, as the run log holds it.
//
// The two instants arrive parsed rather than as text, because the only thing
// this row is read for is a page that states how long each stage took, and a
// surface that parsed them would be the second place the log's time format is
// stated.
public sealed record RunStageRow(
    string RunId,
    string Stage,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    string Outcome,
    int RowsWritten,
    int ModelCalls,
    int NetworkRequests,
    string Spend,
    string Detail);

// One version a research pass or its theme pass wrote, as the store holds it now: the name or the theme it was
// written for, the section, the version, the status the checker gave it, its prose and why it was refused.
public sealed record WrittenVersion(string Owner, string Section, int Version, string Status, string Prose, string? RejectReason, string? Parts = null);

// One row of a pass as it runs: the component that wrote it, what it came to, and whether it
// has ended. A row with no end is the step the pass is on.
public sealed record PassStageRow(string Stage, string Outcome, DateTimeOffset StartedAt, bool Ended);

// One document a pass fetched and did not store, as the store holds it.
//
// The row exists because the refusal would otherwise be invisible: nothing else
// records that a document was fetched and refused, and the run page is the
// surface that shows it. So the body is null by rule here rather than by absence,
// and the column that would hold it is not read at all.
//
// `PublishedOn` is null on the refusal that is about the date being missing,
// which is why the page states the category beside every row rather than a date
// beside each: one class of refusal has no date to show.
public sealed record RefusedDocumentRow(
    string Id,
    string Url,
    string Title,
    DateOnly? PublishedOn,
    DateTimeOffset FetchedAt,
    string Category);

// One filled forward return, as the store holds it.
//
// `Outcome` is null while the horizon has not matured, and it is null rather
// than a word for it, because an unresolved setup is never a win and a word
// would put it in the same column as one. `BaseRate` sits on the row rather
// than beside the horizon, which is the grain the store already chose so the
// row a page reads carries the figure it must be read against.
// see: An unresolved setup is never a win
// see: Every forward-return figure is shown against the universe base rate
public sealed record ForwardReturnRow(
    string Ticker,
    DateOnly SessionDate,
    string Horizon,
    string? Outcome,
    DateOnly? ResolvedOn,
    double? ReturnPct,
    double? BaseRate,
    double? BreakEven = null);

// One row of the candidate register, as the run page reads it.
//
// The rule, the test, the parameters and the evidence are not carried, because
// the region states how many candidates are registered and the divisor that
// number sets and nothing else: a candidate's own record is withheld until it is
// promoted, and a row a page never draws is a row the page has no business
// holding.
// see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
// One candidate's answer on one name-night, as the shadow column stored it, beside whether the live list
// picked the name: whether the candidate fired and each of its gate's answers with its plan.
public sealed record ShadowPickRow(DateOnly Session, string Ticker, bool LivePassed, string Candidate, bool Fired, string Values);

// One name-night a candidate fired on, with what its setup came to.
//
// The name is not carried and no surface could draw one from this: what a record is over is a
// count of setups and the sessions they were listed on, and how a candidate's pick of a name
// turned out is the thing the shadow exists to keep off every screen until a look reads it.
// see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
public sealed record CandidateSetupRow(
    string Candidate,
    DateOnly SessionDate,
    string? Outcome,
    double? Null,
    double? NullAtSensitivity,
    double? BreakEven,
    double? ReturnPct,
    double? PlannedRisk,
    bool OnEarnings);

// One night and one candidate it evaluated or skipped, which is one candidate standing when that
// night started.
public sealed record CandidateNightRow(DateOnly SessionDate, string Candidate);

// One open window of a ladder rule, as the versions region reads it.
//
// The instant and not the date it falls on. A window is closed and opened again under the same
// name when a pinned source moves, so two windows of one name can open on one day, and a region
// keyed on the date could not tell a score of one from a score of the other.
// see: A version's record belongs to the window its scores were written under and never to the version's name
public sealed record OpenVersionRow(string Version, string Parameters, DateTimeOffset OpenedAt);

// One label a version gave the night's names under one window, how many carried it, and how many
// of those are not the label the night itself stored.
public sealed record VersionLabelRow(string Version, DateTimeOffset OpenedAt, string Label, int Names, int Moved);

// One label the night's own rule gave, and how many names carried it. It belongs to no window,
// which is why it is not a version's row with the window left blank.
public sealed record LiveLabelRow(string Label, int Names);

// One completed block of one window's record, as the scorer froze it. No name is carried and no
// surface could draw one from it.
// see: A version's record is read from the blocks frozen as each completed
public sealed record VersionBlockRow(string Version, DateTimeOffset OpenedAt, VersionBlock Block);

// One of a name's biggest moves, as the store holds it.
//
// No cause. It is a researched claim and lives in `research_section` with its
// source, so the how-it-got-here table's cause column is explicitly absent until
// phase 6 rather than blank.
//
// The group the annotator read the move against, and its median over the same sessions,
// null on a row written before 11.5 wrote them.
public sealed record MoveRow(
    string Ticker,
    DateOnly SessionDate,
    int Sessions,
    double ChangePct,
    int Rank,
    string? GroupKind = null,
    string? GroupName = null,
    int? GroupMembers = null,
    int? GroupCounted = null,
    double? GroupMedian = null);

// A name's two readings for the peers table as the annotator stored them: the session they were
// taken at, the group the name's moves are read against, the year's high and the distance below
// it, the return over the window, null where the name holds too few bars for it, how many bars
// both were read over, and the members of its group its peers table draws, as the JSON the
// annotator wrote, null on a row written before the annotator chose them.
public sealed record PeerReadingRow(
    string Ticker,
    DateOnly SessionDate,
    string GroupKind,
    string? GroupName,
    decimal YearHigh,
    double BelowHighPct,
    double? ReturnPct,
    int Bars,
    string? Peers = null);

// One name's swing readings on a night as the swing reader stored them, and the reason it read
// nothing where it did.
public sealed record SwingReadingRow(
    string Ticker,
    DateOnly SessionDate,
    int Bars,
    double? ReturnShort,
    double? ReturnLong,
    double? PlaceShort,
    double? PlaceLong,
    double? Strength,
    decimal? RecentHigh,
    DateOnly? HighSession,
    int? PullbackSessions,
    double? Depth,
    double? DryUp,
    double? Tightness,
    string? Note);

// One member's readings on a night as the member reader stored them: its index, its close as traded, its dollar
// volume, its company's value, a round trip at its close in percent at the published table and at double, the profit
// gate, the coverage, none where a quarter it reads was fetched without its interest expense, its quarters' state, its
// year's high with the sessions since it and the close's nearness to it, its volume over its average, and its industry
// with that industry's S&P 500 members' return over a month and a quarter and their mean surprise before the night.
public sealed record MemberReadingRow(
    string IndexCode,
    string Ticker,
    DateOnly SessionDate,
    decimal? Close,
    decimal? DollarVolume,
    decimal? CompanyValue,
    double? Cost,
    double? CostDouble,
    bool Profit,
    bool? Coverage,
    string? State,
    decimal? YearHigh,
    double? Nearness,
    int? SinceHigh,
    double? VolumeRatio,
    string? Industry,
    double? IndustryMonth,
    double? IndustryQuarter,
    double? PeerSurprise)
{
    // From 23.10's second part the quarters its interest cover reads where they are older than its profit check's.
    public CoverRead? Cover { get; init; }
}

// A company's analysts' rating counts as one fetch filed them: the day of the fetch, the five counts and their total,
// each none where the fetch filed none or was made before the counts were stored.
public sealed record RatingsRow(DateOnly Fetched, int? StrongBuy, int? Buy, int? Hold, int? Sell, int? StrongSell, int? Total, bool BeforeCounts = false);

// One night's swing filter results counted: the version it ran under, the members, how many passed
// each gate after the market and every one before it, the market held open, and how many of those no
// exclusion removed.
public sealed record GateNightRow(DateOnly Session, string Version, int Members, int Trend, int Setup, int Trigger, int Trade, int Listed);

// What the calibration region's trigger lines read off the run log and the rule versions: the nights
// run for the session the clock fell on that closed, the version step's line on each of them, and the
// nights of trend labels since the version holding a new label for more than one night opened, with
// its name, none where no such version is open.
// The newest shape proposal as the proposer stored it, with its decision where one was taken.
public sealed record ShapeProposalRow(
    long Id,
    DateOnly Session,
    string Version,
    int Ordinary,
    IReadOnlyList<EquityBrief.Core.Filter.Lever> Levers,
    double? ListNow,
    double? ListProposed,
    IReadOnlyList<string> Findings,
    string? Decision,
    string? Reason,
    string? Opened);

public sealed record TriggerReads(int? ConfirmationNights, string? ConfirmationVersion, int WiderMembers = 0, int RatedFourTimes = 0)
{
    // From 21.6 the ratings refresh's runs, the asks they made, those that failed, and the stocks holding a stored answer.
    public RefreshReads Refresh { get; init; } = new(0, 0, 0, 0);
}

public sealed record RefreshReads(int Runs, int Asked, int Failed, int Answered);

// A stored article of a name with the label the page draws for it, or none, its stored text, which says whether it is
// the name's own story, and the run that wrote the label and the instruction's version it wrote it under, which say
// whether the local model wrote it and whether tonight's run did.
public sealed record NewsArticleRow(
    string ArticleId,
    string Title,
    string Source,
    string PublishedAt,
    string Link,
    string Admissibility,
    string? Outcome,
    string? Cause,
    string? Kind,
    string? Direction,
    string? Reason,
    string? Model,
    string? Profile,
    string Text = "",
    string? LabelRun = null,
    int? LabelVersion = null);

// One of the news labeller's own rows: its run, its outcome, when it ran and the detail naming the night.
public sealed record LabellerRunRow(string RunId, string Outcome, string StartedAt, string EndedAt, string Detail);

// One attempt of the store's copy, as its own row records it.
public sealed record StoreBackupRow(string RunId, string Outcome, string StartedAt, string EndedAt, string Detail);

// One local run's own row: its run, its outcome, its start and end and the detail the run wrote.
public sealed record LocalRunRow(string RunId, string Outcome, string StartedAt, string EndedAt, string Detail);

// One member's swing filter result on a night as the filter stored it: each gate's pass, the family
// and the trigger, the trade read three ways, the exclusions, the rank among the names passing, and
// the gates' reasons and values as stored. The plan clear of the noise enters at the same close as the
// plan at the nearest bands, and a row written before it was stored carries none of it.
public sealed record GateResultRow(
    string Ticker,
    DateOnly SessionDate,
    string Version,
    bool Market,
    bool Trend,
    bool Setup,
    string? Family,
    bool Trigger,
    bool? TriggerEvent,
    bool Trade,
    double? LadderRewardToRisk,
    double? LadderStopMoves,
    decimal? SwingEntry,
    decimal? SwingStop,
    decimal? SwingTarget,
    double? SwingRewardToRisk,
    double? SwingStopMoves,
    IReadOnlyList<string> Exclusions,
    bool Passed,
    int? Rank,
    double? Strength,
    int? BandStrength,
    string Gates,
    decimal? ClearStop = null,
    decimal? ClearTarget = null,
    double? ClearRewardToRisk = null,
    double? ClearStopMoves = null);


// A pick's card as the night stored it: its index, night, family and stock, its place, the plan's prices, the rule it
// names, the card's values it was read with, its lines and the rule's record as the card read it, none where the rule had
// not been replayed; and what its plan in money and its management are worked from, the stock's sector, the trail and
// the cap, the round trip a share and the most holdings a book with no stop can hold.
// see: A pick's card advises on the trade and removes no pick, and code computes every figure on it
public sealed record DecisionCardRow(
    string Index,
    DateOnly Night,
    string Family,
    string Ticker,
    int Place,
    decimal? Entry,
    decimal? Stop,
    decimal? Target,
    string Rule,
    string Settings,
    string Lines,
    string? Record,
    string? Sector = null,
    decimal? Trail = null,
    int? Cap = null,
    decimal? RoundTrip = null,
    int? BookHoldings = null,
    string? Hits = null,
    int? ScoreRank = null,
    string? Similar = null,
    string? Approved = null,
    EquityBrief.Core.EntryCheck.EntryReading? EntryCheck = null)
{
    // From 23.10 the order the plan its family's live rule states placed on the pick's trade, none before it.
    public string? Plan { get; init; }

    // From the operator's order of 2026-11-14 where a book's take-profit came from, its target being that price, none for a
    // card of any other setup, whose order says it, and for one written before.
    public string? TakeProfitFrom { get; init; }

    // From the operator's order of 2026-11-14, on a card for a stock its setup's rules met again while a trade holds it, the
    // trade holding it in JSON, its setup, night and index; none for any other card.
    public string? HeldAgain { get; init; }

    // And that trade as its rule keeps it: the price paid and the session, and its stop and its sale, each placed from that
    // fill where a plan bought it; none before the trade is read.
    public HeldTradeFigures? HeldTrade { get; init; }

    // The orders its stock's live rules had placed under a plan by the card's night, each with its fill and what it had sold by
    // then, which a card reads the plan of the trade or the order behind its stock from.
    public IReadOnlyList<EquityBrief.Core.Paper.PlannedTradeRow> Planned { get; init; } = [];

    // What each of the stock's reports to the card's night moved it by, in per cent of the close before, oldest first, which the
    // plan a card draws is held to.
    public IReadOnlyList<double> ReportMoves { get; init; } = [];
}

// The open trade holding a stock its setup's rules met again: the price paid and the session it was paid on, and its stop and
// the price it sells at, as its rule keeps them.
public sealed record HeldTradeFigures(decimal? Fill, DateOnly? FilledOn, decimal? Stop, decimal? Sale)
{
    // Why the account's order bought nothing where the fill step ended it unfilled, as a revision's replacement cancelling it.
    public string? Ended { get; init; }

    // The trading days its rule holds it at most; none for a dip's, whose table keeps no limit of a trade's own.
    public int? Cap { get; init; }
}

// The operator's own record of one family on one index as the night's follower wrote it: the unit its results are read
// in, the trades won at the target and lost at the stop where the rule sets a target, every trade ended, those open, and
// the average result once enough have ended.
// see: The operator's own record states its average result once twenty of its trades in a family and index have ended
public sealed record TakenRecordRow(string Index, string Family, string Unit, int Won, int Lost, int Ended, int Open, double? Average, int SameNights = 0, int RuleListed = 0, int RuleWon = 0, int RuleLost = 0, int RuleEnded = 0, double? RuleAverage = null);


// One stock under one family on a night the families drew the page's list, as the store holds it: whether
// the page lists it, its place down the page and the other families it qualified under, or why it is held
// back, a trade still open naming the family and the night that listed it.
public sealed record FamilyPickRow(
    DateOnly SessionDate,
    string Ticker,
    string Family,
    string State,
    int? Place,
    IReadOnlyList<string> Also,
    string? HeldFamily,
    DateOnly? HeldNight,
    string? HeldIndex = null);


// One member's answer under one of an index's families on a night: whether the family's provisional rule passed it,
// its place among those it passed and its trade, or the first part of the rule it failed; and from 20.11 every part's
// answer as stored, none on a row stored before.
// see: The S&P 400's and 600's nights store every part's answer for every member, the market check its own
public sealed record IndexResultRow(string Ticker, string Family, bool Passed, int? Place, decimal? Entry, decimal? Stop, decimal? Target, decimal? Trail, int? Cap, double? OrderBy, string? Reason, string? Gates = null);

// One trade an index's list kept: where it ended by the night, its result before its cost and its cost, each in
// multiples of its risk, none while open on the night.
public sealed record IndexTradeRow(string Index, string Family, string Ticker, DateOnly Listed, int Place, decimal Entry, decimal Stop, decimal? Target, decimal? Trail, int Cap, DateOnly? EndedOn, double? Result, double? Cost, decimal? Fill = null, string? Unfilled = null, decimal? FiredClose = null, decimal? Sale = null)
{
    // From the 23.10 correction of 2026-11-13 a live rule's trade under a plan buying at a price, and the session its price
    // filled it on.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    public bool UnderPlan { get; init; }

    public DateOnly? FilledOn { get; init; }
}

// One holding an index's sector heavyweights kept, as of a night: where it ended by the night, why, its result, its
// size cut's and its cost, each a fraction of its buy and none while it is held on the night, and the lead it was bought
// on, none where its book stored none, and its growth carried to the night, none where the book carried it to another.
public sealed record IndexHoldingRow(string Index, string Ticker, DateOnly EnteredOn, string Sector, decimal EntryClose, DateOnly? EndedOn, decimal? ExitClose, string? Reason, double? Result, double? CutReturn, double? Cost, double? Lead = null, double? Growth = null, decimal? Fill = null)
{
    // On the operator's review of PR 699, item 6, the live book's stop and take-profit as of the night and the rules restart
    // they were added at, read for the live book alone.
    public HoldingExit Exit { get; init; } = HoldingExit.None;
}

// A live book's holding's stop and take-profit as of a night, where it came from and the rules restart they were added at;
// none read for a variant's book.
public sealed record HoldingExit(bool Read, decimal? Stop, decimal? TakeProfit, string? TakeProfitFrom, DateOnly? AddedOn)
{
    public static HoldingExit None { get; } = new(false, null, null, null, null);
}

// One sector heavyweight holding as the book stored it as of a night: the stock, the session it was bought on, its
// sector and company, its buy close, and where it had ended by the night, its sale close, why, its result and its
// size cut's return over the same sessions, each none for a holding still open on the night.
// see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need
public sealed record HeavyweightHoldingRow(
    string Ticker,
    DateOnly EnteredOn,
    string Sector,
    string Company,
    decimal EntryClose,
    DateOnly? EndedOn,
    decimal? ExitClose,
    string? Reason,
    double? Result,
    double? CutReturn,
    double? Growth = null,
    decimal? Fill = null)
{
    public HoldingExit Exit { get; init; } = HoldingExit.None;
}

// One of a sector's largest companies as the book read it at a rebalance: its place by value, its value, its
// return over the look-back, the sector's, its lead over the sector's, whether it passed the trend gate,
// whether the rule bought it as the sector's leader, and its beta, none where the book read none.
public sealed record HeavyweightReadRow(
    DateOnly Session,
    string Sector,
    int Place,
    string Ticker,
    string Company,
    decimal CompanyValue,
    double? LookBack,
    double? SectorReturn,
    double? Lead,
    bool Trend,
    bool Leader,
    double? Beta = null);

// A stock's or a fund's closes a heavyweights card reads tonight: tonight's, the close a look-back before it, and the
// close of the last rebalance, each none where the store holds none.
public sealed record StandingCloses(decimal? Now, decimal? Back, decimal? AtRebalance);

// A holding's close on a night beside its 200-session average there, each none where the store holds none.
public sealed record HeavyweightCloseRow(string Ticker, decimal? Close, double? Average200);

// One member's answer under one setup family but the pullback on a night, as the family evaluator stored
// it: whether it passed, the gates it missed, its place among the names the family passed, the trade it is
// bought on, and its gates with their reasons and values.
// see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
public sealed record FamilyResultRow(
    DateOnly SessionDate,
    string Ticker,
    string Family,
    bool Passed,
    int Missed,
    int? Place,
    decimal? Entry,
    decimal? Stop,
    decimal? Target,
    double? OrderBy,
    IReadOnlyList<string> Exclusions,
    string Gates);

// One member's readings of its reported quarters on a night, as the fundamental reader stored them.
// see: Four readings of a member's reported quarters are worked out every night by rules the measured split settled, and its state is read from sales and operating margin alone
public sealed record FundamentalReadingRow(
    string Ticker,
    DateOnly SessionDate,
    string State,
    DateOnly? ReadFrom,
    string? FetchedAt,
    DateOnly? Awaited,
    string Readings);

// A quarter one fetch stored, with the dates it was filed and reported on.
public sealed record QuarterDatesRow(DateOnly PeriodEnd, DateOnly? FilingDate, DateOnly? ReportDate);

// The night's market reading as the swing reader stored it.
public sealed record MarketReadingRow(
    DateOnly SessionDate,
    int Members,
    int Counted,
    int Above,
    double? Breadth,
    int CountedContext,
    int AboveContext,
    double? BreadthContext,
    int VolumeCounted,
    double? MedianVolumeRatio);

// One print's earnings reaction as the annotator stored it: the report date, when in the session,
// the session it moved on, the estimate and the actual as the provider filed them, null where it
// filed none, the provider's surprise, null beside no estimate, and the session's move.
public sealed record ReactionRow(
    string Ticker,
    DateOnly ReportDate,
    string Timing,
    DateOnly Session,
    string? Estimate,
    string? Actual,
    double? SurprisePct,
    double MovePct);

// One name's close on one session, as the day change is read from.
//
// A close and the session it is the close of, because a day change needs two of
// these and a pair with no dates on it cannot say which is the earlier. The
// subtraction is not here: this hands back the stored column and the projection
// that draws the column works out the change, which is the seam
// `UniverseScreen` already names for the distance.
// see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
public sealed record CloseRow(string Ticker, DateOnly SessionDate, decimal Close);

// One row of the universe screen, and every field is a stored column.
//
// Nothing here is derived, which is what keeps the read surface's own claim
// true. The distance the screen sorts on is worked out from these values by the
// projection, in the seam `NameScreen` names, and not here and not in the page.
//
// Every nullable field is a name the night computed nothing for: a joiner with
// no bars has no close, a name with no ladder row has no trend state, and a name
// whose chart has no band on one side has no edge there. Each is drawn as an
// absence rather than as a zero.
// A name the operator watches, and the day it was added.
public sealed record WatchedRow(string Ticker, DateOnly AddedOn);

public sealed record UniverseRow(
    string Ticker,
    string? Sector,
    decimal? Close,
    string? TrendState,
    decimal? NearestSupport,
    decimal? NearestResistance,
    double? TypicalMove,
    // The company's name, as the symbol list spells it or the membership row holds it, and
    // its industry, which a page states beside the ticker. Null for a row that carries none.
    string? Name = null,
    string? Industry = null,
    // The day the name's newest researched section was written, and null for a name
    // holding none.
    DateOnly? Researched = null,
    // From 19.5 the nearest support band's low edge and the nearest resistance band's
    // high edge, the far side of each from the price, null where no band is marked.
    decimal? SupportFloor = null,
    decimal? ResistanceCeiling = null)
{
    // The name as its membership row holds it, which a story is matched against, as the news counts match it.
    public string? HeldName { get; init; }
}

// A current member as the bar's search offers it: its ticker, its company's name, the day its
// newest researched section was written, null where it holds none, and the code of the index holding it.
public sealed record FindableRow(string Ticker, string? Name, DateOnly? Researched, string Index);

// A name holding researched sections: the day its newest one was written and how many
// sections it holds.
public sealed record ResearchedRow(string Ticker, string? Name, string? Sector, DateOnly Written, int Sections);

// A request a pass wrote: its stock, the screen or the night that asked, whether it asked for every section again, and
// when it settled.
public sealed record WrittenRequestRow(string Ticker, string AskedFrom, bool Refresh, DateTimeOffset SettledAt);

// The read surface. Serves what the nightly run stored, and nothing else.
//
// It computes nothing and fetches nothing, which section 7's row states and
// this checkpoint's done condition requires be proved rather than asserted.
// Both halves are meant literally. No value leaving here is derived from
// another: every field is the stored column, converted between the storage form
// and the code form and not otherwise touched. And the project has no feed, no
// client and no reference to the worker, which api-isolation reads from the
// compiled dependency file rather than from the project file.
//
// The seam matters more than it looks. A read surface that computes is a second
// place the arithmetic lives, and the day it disagrees with the nightly run
// nothing says which one is the system.
// see: Code owns every number
// see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
public sealed partial class ReadApi : IComponent
{
    // Reads every store but the pulled history and appends to the run log, which
    // is section 7's row for this component and the R cells plus one W in its
    // matrix row. The pulled history is the one column it leaves blank, because
    // no screen draws a pulled row and a pull is removed whole by its id.
    //
    // Every store means every store the matrix has a column for, and from 8.4
    // that includes the candidate register: the run page states how many
    // candidates are registered and the divisor that number sets, and a count
    // drawn on a page is a count something read. It reads the register, and a
    // candidate's picks only for the run page's comparison of tonight's picks.
    // Series state was the one column the row left blank until the 7.0 ruling,
    // which has the name page and tonight's list say where a name's prices may
    // not reflect a dividend or split.
    // see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.ListedName, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.KeptBar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.SplitEvent, Touch.Read),
            new StoreTouch(Store.PulledSplit, Touch.Read),
            new StoreTouch(Store.SessionMark, Touch.Read | Touch.Insert),
            new StoreTouch(Store.MarkRuling, Touch.Read | Touch.Insert),
            new StoreTouch(Store.DataCheck, Touch.Read),
            new StoreTouch(Store.LongSnapshot, Touch.Read),
            new StoreTouch(Store.LongHolding, Touch.Read),
            new StoreTouch(Store.LongReading, Touch.Read),
            new StoreTouch(Store.SessionReadingYear, Touch.Read),
            new StoreTouch(Store.PickerDraw, Touch.Read),
            new StoreTouch(Store.LongBar, Touch.Read),
            new StoreTouch(Store.LongFiling, Touch.Read),
            new StoreTouch(Store.LongOutlier, Touch.Read),
            new StoreTouch(Store.DividendWait, Touch.Read),
            new StoreTouch(Store.LateBarAsk, Touch.Read),
            new StoreTouch(Store.EntryReading, Touch.Read),
            new StoreTouch(Store.SecTicker, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.Calendar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.ChartAverage, Touch.Read),
            new StoreTouch(Store.EarningsMove, Touch.Read),
            new StoreTouch(Store.LongView, Touch.Read),
            new StoreTouch(Store.Swing, Touch.Read),
            new StoreTouch(Store.VolumeProfile, Touch.Read),
            new StoreTouch(Store.Level, Touch.Read),
            new StoreTouch(Store.Ladder, Touch.Read),
            new StoreTouch(Store.Move, Touch.Read),
            new StoreTouch(Store.PeerReading, Touch.Read),
            new StoreTouch(Store.SwingReading, Touch.Read),
            new StoreTouch(Store.MarketReading, Touch.Read),
            new StoreTouch(Store.GateResult, Touch.Read),
            new StoreTouch(Store.FilterVersion, Touch.Read),
            new StoreTouch(Store.ShapeProposal, Touch.Read),
            new StoreTouch(Store.EarningsReaction, Touch.Read),
            new StoreTouch(Store.Listing, Touch.Read),
            new StoreTouch(Store.ListRule, Touch.Read),
            new StoreTouch(Store.FamilyResult, Touch.Read),
            new StoreTouch(Store.FamilyNight, Touch.Read),
            new StoreTouch(Store.FamilyPick, Touch.Read),
            new StoreTouch(Store.FamilyTrade, Touch.Read),
            new StoreTouch(Store.HeavyweightNight, Touch.Read),
            new StoreTouch(Store.HeavyweightHolding, Touch.Read),
            new StoreTouch(Store.HeavyweightRuleNight, Touch.Read),
            new StoreTouch(Store.HeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.IndexFamilyNight, Touch.Read),
            new StoreTouch(Store.IndexFamilyResult, Touch.Read),
            new StoreTouch(Store.IndexFamilyPick, Touch.Read),
            new StoreTouch(Store.IndexFamilyTrade, Touch.Read),
            new StoreTouch(Store.DipNight, Touch.Read),
            new StoreTouch(Store.DipResult, Touch.Read),
            new StoreTouch(Store.DipPick, Touch.Read),
            new StoreTouch(Store.DipTrade, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightHolding, Touch.Read),
            new StoreTouch(Store.IndexRuleTrade, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleNight, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.TradeFill, Touch.Read),
            new StoreTouch(Store.DecisionCard, Touch.Read),
            new StoreTouch(Store.QualityNight, Touch.Read),
            new StoreTouch(Store.RuleNight, Touch.Read),
            new StoreTouch(Store.RulePick, Touch.Read),
            new StoreTouch(Store.FormingRow, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.FiledFact, Touch.Read),
            new StoreTouch(Store.InsiderTrade, Touch.Read),
            new StoreTouch(Store.InsiderRead, Touch.Read),
            new StoreTouch(Store.LedgerSummary, Touch.Read),
            new StoreTouch(Store.LedgerReading, Touch.Read),
            new StoreTouch(Store.LoopRun, Touch.Read),
            new StoreTouch(Store.LoopProposal, Touch.Read),
            new StoreTouch(Store.LoopTest, Touch.Read),
            new StoreTouch(Store.LoopFinding, Touch.Read),
            new StoreTouch(Store.LoopReading, Touch.Read),
            new StoreTouch(Store.LoopModel, Touch.Read),
            new StoreTouch(Store.LoopRule, Touch.Read),
            new StoreTouch(Store.LoopRuleYear, Touch.Read),
            new StoreTouch(Store.BookRecord, Touch.Read),
            new StoreTouch(Store.LoopPooled, Touch.Read),
            new StoreTouch(Store.LoopLink, Touch.Read),
            new StoreTouch(Store.ReleaseAnswerEdge, Touch.Read),
            new StoreTouch(Store.LoopDecision, Touch.Read | Touch.Insert),
            new StoreTouch(Store.PromotionPress, Touch.Insert),
            new StoreTouch(Store.TakeProfitDecision, Touch.Insert),
            new StoreTouch(Store.PickerVersion, Touch.Read),
            new StoreTouch(Store.Review, Touch.Read),
            new StoreTouch(Store.PickerPastCase, Touch.Read),
            new StoreTouch(Store.PartnerRun, Touch.Read),
            new StoreTouch(Store.PartnerCell, Touch.Read),
            new StoreTouch(Store.PartnerPick, Touch.Read),
            new StoreTouch(Store.PlanOdds, Touch.Read),
            new StoreTouch(Store.PickerRule, Touch.Read),
            new StoreTouch(Store.JudgeReview, Touch.Read),
            new StoreTouch(Store.JudgeReviewAsk, Touch.Read),
            new StoreTouch(Store.PickerVersionEvent, Touch.Read),
            new StoreTouch(Store.PickerVersionPress, Touch.Read | Touch.Insert),
            new StoreTouch(Store.IdeaBox, Touch.Read | Touch.Insert),
            new StoreTouch(Store.IdeaBoxAnswer, Touch.Read),
            new StoreTouch(Store.IdeaBoxConfirm, Touch.Read | Touch.Insert),
            new StoreTouch(Store.LoopApplied, Touch.Read),
            new StoreTouch(Store.ProvisionalSetting, Touch.Read),
            new StoreTouch(Store.LoopAlarm, Touch.Read),
            new StoreTouch(Store.SweepAnswer, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.EstimateReading, Touch.Read),
            new StoreTouch(Store.ForwardReturn, Touch.Read),
            new StoreTouch(Store.Facts, Touch.Read),
            new StoreTouch(Store.Fundamentals, Touch.Read),
            new StoreTouch(Store.FundamentalsSnapshot, Touch.Read),
            new StoreTouch(Store.ReportedQuarter, Touch.Read),
            new StoreTouch(Store.DividendReading, Touch.Read),
            new StoreTouch(Store.DividendEvent, Touch.Read),
            new StoreTouch(Store.EstimateTrend, Touch.Read),
            new StoreTouch(Store.EstimateTrendNight, Touch.Read),
            new StoreTouch(Store.ShortInterest, Touch.Read),
            new StoreTouch(Store.TreasuryYield, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.FundamentalReading, Touch.Read),
            new StoreTouch(Store.FundamentalScore, Touch.Read),
            new StoreTouch(Store.NewsPulse, Touch.Read),
            new StoreTouch(Store.NewsArticle, Touch.Read),
            new StoreTouch(Store.NewsLabel, Touch.Read),
            new StoreTouch(Store.ResearchSection, Touch.Read),
            new StoreTouch(Store.ThemeSection, Touch.Read),
            new StoreTouch(Store.SourceDocument, Touch.Read),
            new StoreTouch(Store.ReleaseDocument, Touch.Read),
            new StoreTouch(Store.ReleaseReading, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.QuarterAsk, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.RuleVersion, Touch.Read),
            new StoreTouch(Store.VersionScore, Touch.Read),
            new StoreTouch(Store.VersionBlock, Touch.Read),
            new StoreTouch(Store.SeriesState, Touch.Read),
            new StoreTouch(Store.ResearchRequest, Touch.Read | Touch.Insert | Touch.Update),
            new StoreTouch(Store.QuoteRequest, Touch.Read | Touch.Insert),
            new StoreTouch(Store.LiveQuote, Touch.Read),
            new StoreTouch(Store.AnalystRequest, Touch.Read | Touch.Insert),
            new StoreTouch(Store.AnalystView, Touch.Read),
            new StoreTouch(Store.AnalystRating, Touch.Read),
            new StoreTouch(Store.WatchList, Touch.Read | Touch.Insert | Touch.Delete),
            new StoreTouch(Store.TakenTrade, Touch.Read | Touch.Insert | Touch.Update | Touch.Delete),
            new StoreTouch(Store.TakenRecord, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: [Feed.StripQuotes]);

    public const string Stage = "read-api";

    // The state the corporate action check marks a name whose refetch failed with. The
    // worker's own constant cannot be referenced from here, so it is stated and
    // `read-surface` asserts the two agree.
    public const string SuspectState = "suspect";

    readonly string databaseFile;
    readonly IClock clock;

    public ReadApi(string databaseFile, IClock clock)
    {
        this.databaseFile = databaseFile;
        this.clock = clock;
    }

    // The settings key an operator's industry for a stock is read under, one entry a ticker, and the overrides read from
    // it, which the valuation's peers and the page's group read in the provider's industry's place.
    // see: A stock's industry group is checked against the company's own segments and revenue lines and not its description
    public const string IndustryOverridesKey = "EquityBrief:IndustryOverrides";

    public IReadOnlyDictionary<string, string> IndustryOverrides { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    // The settings keys the model profiles are read under, the paid ones and the local ones, and the profile each research
    // section is written under, which a page reads each job's lane from.
    // see: Every report names the profile each of its jobs ran under and whether it is paid or local, read off the job's own row
    public const string PaidProfilesKey = "EquityBrief:Models:Profiles";

    public const string LocalProfilesKey = "EquityBrief:Models:Local:Profiles";

    public const string SectionProfilesKey = "EquityBrief:Models:Research:Sections";

    public IReadOnlyList<JobProfile> ModelProfiles { get; init; } = [];

    public IReadOnlyDictionary<string, string> SectionProfiles { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    // The stage and outcome the spend cap writes a paid call under. The worker's own
    // constants cannot be referenced from here, so they are stated and `read-surface`
    // asserts the two agree.
    public const string PaidCallStage = "research call";
    public const string PaidOutcome = "ok";

    // What the spend cap writes for a call that cost nothing, which is money as the
    // invariant culture writes a zero.
    public const string NothingSpent = "0";

    // From 24.33 a press of Promote or Stop on one of the picker's versions, written whether it counted or not.
    const string InsertPickerPress = @"
        INSERT INTO picker_version_press (index_code, made, kind, monthly_run, first_night, stands, counted, said, pressed_at)
        VALUES ($index, $made, $kind, $run, $night, $stands, $counted, $said, $at);";

    // What the run log says was spent between two instants, as stored.
    const string SpentBetween = @"
        SELECT started_at, spend
        FROM run_log
        WHERE started_at >= $from AND started_at < $to;
    ";

    // Every paid call the log carries a cost for: the spend cap's rows, by the stage's
    // own prefix, that carry a price. That is every answered call and, from 6.8, every
    // call the provider answered with nothing usable and billed all the same, which is a
    // refusal carrying a cost. A call refused before it was made, or never answered,
    // carries none.
    // The instant each answered paid call came back, which is the instant its price was read at.
    const string PaidCallAnswers = @"
        SELECT json_extract(detail, '$.created')
        FROM run_log
        WHERE substr(stage, 1, length($prefix)) = $prefix AND spend != $nothing AND json_valid(detail);
    ";

    // The stages a report is read from beside the pass's own: the theme pass under the same run and a section a
    // trial asked for. The worker's own constants cannot be referenced from here, so the words are stated and
    // `read-surface` asserts they agree.
    public const string ThemeStage = "theme research";
    public const string TrialStage = "section trial";
    public const string ReviewStage = "section review";

    // Every row of every research pass the run page and the comparison command read reports from: the pass's own
    // row, the theme pass's, each paid call and each section a trial or a review asked for.
    // see: The run page draws how each report's sections came out and each section's rates over the newest twenty reports, and no trial's drafts
    const string ReportRows = @"
        SELECT run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail
        FROM run_log
        WHERE run_id >= $pass AND run_id < $passEnd
          AND (stage IN ($research, $theme)
            OR substr(stage, 1, length($call)) = $call
            OR substr(stage, 1, length($trial)) = $trial
            OR substr(stage, 1, length($review)) = $review)
        ORDER BY rowid;
    ";

    // Each version a research pass or its theme pass says it wrote, as the stores hold it now.
    // The passes' rows are read off the run log's key by their prefix, and each written version is read by its whole key,
    // the CROSS JOIN holding that order, so no section a pass did not write is read.
    const string ReportVersions = @"
        SELECT r.ticker, r.section, r.version, r.status, r.prose, r.reject_reason, r.parts
        FROM run_log l CROSS JOIN json_each(l.detail, '$.written') w
        CROSS JOIN research_section r
        WHERE l.run_id >= $pass AND l.run_id < $passEnd AND l.stage = $research AND json_valid(l.detail)
          AND r.ticker = json_extract(l.detail, '$.ticker')
          AND r.section = json_extract(w.value, '$.section')
          AND r.version = json_extract(w.value, '$.version')
        UNION
        SELECT t.theme, t.section, t.version, t.status, t.prose, t.reject_reason, NULL
        FROM run_log l CROSS JOIN json_each(l.detail, '$.written') w
        CROSS JOIN theme_section t
        WHERE l.run_id >= $pass AND l.run_id < $passEnd AND l.stage = $theme AND json_valid(l.detail)
          AND t.theme = json_extract(l.detail, '$.theme')
          AND t.section = json_extract(w.value, '$.section')
          AND t.version = json_extract(w.value, '$.version');
    ";

    // A trial's calls and a review's are left out, being spend beside a report rather than on it.
    // see: A trial asks a second profile for named sections beside a report, and ships naming none
    // see: A review asks a section's model to check its own draft against the section's rules, beside a stated number of reports
    const string PaidCallSpends = @"
        SELECT run_id, spend
        FROM run_log
        WHERE substr(stage, 1, length($prefix)) = $prefix AND spend != $nothing AND instr(stage, $trial) = 0 AND instr(stage, $review) = 0;
    ";

    // The newest accepted version of each of a name's sections, a stored key under each figure
    // left out as it is from every read the pages draw.
    // see: The key under each figure is retired with the overnight queue that wrote it, and its stored rows are drawn nowhere
    const string WrittenSectionsForName = @"
        SELECT r.section, r.version, r.as_of, r.model, r.prose, r.source_ids, r.parts
        FROM research_section r
        WHERE r.ticker = $ticker
          AND r.section <> $retired
          AND r.status = 'accepted'
          AND r.as_of <= $on
          AND r.version = (
              SELECT MAX(s.version) FROM research_section s
              WHERE s.ticker = r.ticker AND s.section = r.section AND s.status = 'accepted' AND s.as_of <= $on)
        ORDER BY r.section;
    ";

    // The industry cycle a name reads, which is its theme's: the newest version the checker
    // accepted, on or before the night the page is about, for the industry the index last named
    // for the member. A name's cycle is never one of its own rows, so it is read off the theme
    // store and not the research one.
    // see: A theme is the industry the index names for a member, and one theme pass serves every member it names
    // see: A name's page for an earlier night draws what the store held that night and nothing it learned after
    const string ThemeCycleForName = @"
        SELECT t.section, t.version, t.as_of, t.model, t.prose, t.source_ids
        FROM theme_section t
        WHERE t.theme = (
                SELECT m.industry FROM membership m
                WHERE m.ticker = $ticker AND m.industry IS NOT NULL
                ORDER BY m.observed_at DESC
                LIMIT 1)
          AND t.section = $section
          AND t.status = 'accepted'
          AND t.as_of <= $on
        ORDER BY t.version DESC
        LIMIT 1;
    ";

    // The stages the prose writer and the research runner record themselves under.
    // The worker's own constants cannot be referenced from here, since the read
    // surface holds no reference to the worker, so the words are stated and
    // `read-surface` asserts the two agree.
    public const string ProseStage = "prose";
    public const string ResearchStage = "research";

    // What a research pass came to, as its stage's outcome column holds it, stated for
    // the reason the stages are.
    public const string PassWritten = "ok";
    public const string PassNotWarranted = "not warranted";
    public const string PassUnavailable = "unavailable";
    public const string PassPaused = "paused";
    public const string PassAlreadyRunning = "already running";
    public const string PassNoFactsFile = "no facts file";
    public const string PassCouldNotTell = EquityBrief.Core.Research.ReportLook.CouldNotTell;

    // The newest pass the run log holds for one name, as its stage recorded it: a
    // research pass, or a prose pass the local lane ran on its own. A research pass
    // writes its prose stage's row before its own, so its own is the newer and
    // carries what the whole pass did. The name sits inside the detail rather than in
    // a column, so it is read with the store's own JSON function, and newest by the
    // order the rows were written, which is the ordering the run page takes for the
    // reason 6.0 gave. A detail that is not JSON is passed over rather than read,
    // since every other stage writes a sentence there.
    //
    // A press that found nothing to do, one that could not tell whether anything was due and one refused because a pass
    // was running are passed over too. None wrote or tried anything, and read as the newest they would take the lines of
    // the pass that did off the page.
    //
    // A pass that wrote one section asked for alone is passed over as well: it is no report, and the report's own lines
    // stand beside it.
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    const string NewestPassForName = @"
        SELECT detail FROM run_log
        WHERE stage IN ($prose, $research)
          AND outcome NOT IN ($not_warranted, $could_not_tell, $already_running)
          AND CASE WHEN json_valid(detail) THEN json_extract(detail, '$.ticker') END = $ticker
          AND CASE WHEN json_valid(detail) THEN json_extract(detail, '$.alone') END IS NULL
        ORDER BY rowid DESC
        LIMIT 1;
    ";

    // The documents a set of sections cite, newest published first. The ids arrive as
    // one JSON array, read by the store's own function, so the statement is one text
    // however many a page cites. Each body is read whole to test whether it names the
    // company or its industry, and drawn nowhere: a page links to a document rather than
    // reprinting it.
    // see: Every written section's sources and the page's are held to documents naming the company or its industry in their whole text
    const string CitedDocuments = @"
        SELECT id, url, title, published_on, admissibility, IFNULL(body, '')
        FROM source_document
        WHERE id IN (SELECT value FROM json_each($ids))
        ORDER BY published_on DESC, id;
    ";

    // Every dated event the calendar holds for a name on or after a date, which is the
    // calendar half of the dates-and-sources region.
    const string EventsForName = @"
        SELECT ticker, event_date, kind, timing, detail
        FROM calendar
        WHERE ticker = $ticker AND event_date >= $on_or_after
        ORDER BY event_date, kind;
    ";

    // The date each name's accepted sections were written on, the newest accepted
    // version of each on or before a night, which is what tonight's header reads a
    // report's prose as fresh or reused from.
    const string WrittenOnOrBefore = @"
        SELECT r.ticker, r.section, r.as_of
        FROM research_section r
        WHERE r.status = 'accepted'
          AND r.as_of <= $night
          AND r.version = (
              SELECT MAX(s.version) FROM research_section s
              WHERE s.ticker = r.ticker AND s.section = r.section AND s.status = 'accepted' AND s.as_of <= $night)
        ORDER BY r.ticker, r.section;
    ";

    // The newest version of each of a name's sections, on or before the night the
    // page is about, so an earlier night's page shows what the report said then.
    const string SectionStatesForName = @"
        SELECT r.section, r.version, r.as_of, r.status, r.reject_reason
        FROM research_section r
        WHERE r.ticker = $ticker
          AND r.section <> $retired
          AND r.as_of <= $night
          AND r.version = (
              SELECT MAX(s.version) FROM research_section s
              WHERE s.ticker = r.ticker AND s.section = r.section AND s.as_of <= $night)
        ORDER BY r.section;
    ";

    // A name's earnings events, every one the calendar holds, which the staleness
    // rules read for the newest print on or before the night.
    const string EarningsForName = @"
        SELECT event_date, timing FROM calendar
        WHERE ticker = $ticker AND kind = 'earnings'
        ORDER BY event_date;
    ";

    // A name's news pulse, every session the table keeps.
    const string PulseForName = @"
        SELECT session_date, article_count FROM news_pulse
        WHERE ticker = $ticker
        ORDER BY session_date;
    ";

    // The newest night the store computed a facts file for this name, which is what
    // the staleness verdict is as of on the page as it is in the judge.
    const string NewestFactsNight = @"
        SELECT MAX(session_date) FROM facts WHERE ticker = $ticker;
    ";

    // The sections that fell back on one night, from both stores. By the date
    // each was written, which is a date rather than an instant and needs no clock.
    const string FellBackOnNight = @"
        SELECT ticker, section, version, reject_reason
        FROM research_section
        WHERE status = 'fallback' AND as_of = $night AND section <> $retired
        UNION ALL
        SELECT theme, section, version, reject_reason
        FROM theme_section
        WHERE status = 'fallback' AND as_of = $night
        ORDER BY 1, 2, 3;
    ";

    // Newest filing first, which is the order the numbers section draws in and the
    // order a restatement arrives in: a later filing about an earlier quarter is a
    // later row, so ordering on the filing date is what puts what is now known at
    // the top.
    const string FilingsForName = @"
        SELECT ticker, filing_date, payload, source
        FROM fundamentals
        WHERE ticker = $ticker AND filing_date <= $on
        ORDER BY filing_date DESC;
    ";

    // Every copy of the parts a fetch stores as of itself, newest first. Read whole rather than
    // bounded here, because the night a copy belongs to is the session date of the instant it was
    // fetched at, which is the clock's to say.
    const string SnapshotsForName = @"
        SELECT fetched_at, payload
        FROM fundamentals_snapshot
        WHERE ticker = $ticker
        ORDER BY fetched_at DESC;
    ";

    // The bars of the stored year up to the night, whose highest high and lowest
    // low the fact strip states with the session each was made on.
    //
    // The bars are handed back and the two extremes are chosen from them as
    // prices. Choosing which stored value to hand back is selection the read
    // surface permits, as the `MAX(as_of)` the level query uses is, but a price
    // is stored as text and the store compares text by its characters, so the
    // choice is made where the values are decimals.
    // see: A stored price is chosen and ordered by its value and never by the text it is stored as
    // see: The fact strip states the year's high and low with the sessions they were made on
    const string YearForName = @"
        SELECT session_date, high, low
        FROM bar
        WHERE ticker = $ticker AND session_date <= $on
        ORDER BY session_date;
    ";

    // Ordered by session so the caller does not have to sort, which is the one
    // thing this does beyond selecting. Ordering is not computation: it changes
    // which row comes first and never what a row says.
    const string BarsForName = @"
        SELECT ticker, session_date, open, high, low, close, volume
        FROM bar
        WHERE ticker = $ticker AND session_date >= $from AND session_date <= $to
        ORDER BY session_date;
    ";

    // Ordered by session and then by name, for the reason the bars query is
    // ordered: the caller does not have to sort and ordering says nothing about
    // what a row holds. The null value is served as a null and never as a zero,
    // because a zero is a reading and an absent indicator is not one.
    // Every band for one name at its latest as-of date. The latest rather than
    // all of them, because the level table on the name page is tonight's map and
    // a page holding two nights of bands would be a page holding two maps.
    //
    // Unordered here and put in price order by the reader, because an edge is
    // stored as text and the store would order it by its characters, which reads
    // a band at 87 as sitting above one at 117.
    // see: A stored price is chosen and ordered by its value and never by the text it is stored as
    const string LevelsForName = @"
        SELECT ticker, as_of, low_edge, high_edge, role, immediate, strength,
               has_non_average_anchor, members
        FROM level
        WHERE ticker = $ticker
              AND as_of = (SELECT MAX(as_of) FROM level WHERE ticker = $ticker AND as_of <= $on);
    ";

    // The latest night alone, for the same reason the level query binds as_of to
    // the maximum: a page holding two nights of profile bands is a page holding
    // two histograms of different periods, and unordered for the reason that
    // query is, the histogram being drawn from the bottom band up.
    // see: A stored price is chosen and ordered by its value and never by the text it is stored as
    const string ProfileForName = @"
        SELECT ticker, as_of, band_low, band_high, share_count, share_of_period
        FROM volume_profile
        WHERE ticker = $ticker
              AND as_of = (SELECT MAX(as_of) FROM volume_profile WHERE ticker = $ticker AND as_of <= $on);
    ";

    // The next event on or after a date, which the fact strip and the chart page ask from the day after the night. A name
    // with no row answers with nothing, and nothing is what the strip says rather than a guessed date.
    const string NextEventForName = @"
        SELECT ticker, event_date, kind, timing, detail
        FROM calendar
        WHERE ticker = $ticker AND event_date >= $on_or_after
        ORDER BY event_date
        LIMIT 1;
    ";

    // The next report on or after a date for every name that has one, which is
    // what the universe table's sessions-until-earnings column reads.
    //
    // One query rather than one per name. This answers a column over five hundred
    // rows, and five hundred round trips to draw one column is the shape that makes
    // a page too slow to open. The window function picks each name's earliest
    // report on or after the date.
    // see: Earnings soon, the sessions to earnings and a page's next report read the calendar's earnings alone
    const string NextReportForEveryName = @"
        SELECT ticker, event_date, kind, timing, detail
        FROM (
            SELECT ticker, event_date, kind, timing, detail,
                   ROW_NUMBER() OVER (PARTITION BY ticker ORDER BY event_date) AS seen
            FROM calendar
            WHERE kind = 'earnings' AND event_date >= $on_or_after)
        WHERE seen = 1
        ORDER BY ticker;
    ";

    // Every name's two newest stored sessions at or before a night, which is what
    // a day change is made of.
    //
    // Both legs from one read, and both bounded by the night. They were two reads
    // at 5.8 and only one of them was bounded: the close came from
    // `Universe`, whose close column is the name's newest bar whatever night is
    // asked for, and the previous close was the newest bar before the night. On
    // any past night that subtracts two sessions that are not consecutive and are
    // not the night's, and for a name with no bar on the night it subtracts one
    // session from itself and draws exactly 0.00, which is the absence this
    // surface states everywhere else. The sixth phase 5 sign-off review found
    // both shapes.
    //
    // At or before rather than on the night, because whether the name traded that
    // session is the question the caller has to answer and this hands back what
    // the store holds. The projection draws a change only where the newer of the
    // two is the night itself.
    //
    // Two rather than one, because the session before a Monday is the Friday and
    // no table here holds that relation. A name whose series starts on the night
    // has one row here and no change to draw.
    const string ClosesToTheNight = @"
        SELECT ticker, session_date, close
        FROM (
            SELECT ticker, session_date, close,
                   ROW_NUMBER() OVER (PARTITION BY ticker ORDER BY session_date DESC) AS seen
            FROM bar
            WHERE session_date <= $session)
        WHERE seen <= 2
        ORDER BY ticker, session_date DESC;
    ";

    const string LadderForName = @"
        SELECT ticker, as_of, trend_state, plan
        FROM ladder
        WHERE ticker = $ticker AND as_of <= $on
        ORDER BY as_of DESC
        LIMIT 1;
    ";

    const string IndicatorsForName = @"
        SELECT ticker, session_date, name, value, bar_count
        FROM indicator
        WHERE ticker = $ticker AND session_date >= $from AND session_date <= $to
        ORDER BY session_date, name;
    ";

    // A name's biggest moves, largest first, which is the order the
    // how-it-got-here table is read down.
    const string MovesForName = @"
        SELECT ticker, session_date, sessions, change_pct, rank,
               group_kind, group_name, group_members, group_counted, group_median
        FROM move
        WHERE ticker = $ticker AND session_date <= $on
        ORDER BY rank;
    ";

    // Every name's two readings, which a name's peers table draws for the members of its group.
    const string EveryPeerReading = @"
        SELECT ticker, session_date, group_kind, group_name, year_high, below_high_pct, return_pct, bars, peers
        FROM peer_reading
        ORDER BY ticker;
    ";

    // Every stored close of the names given, in session order, which the picture drawn beside each
    // member of a peers table reads.
    const string ClosesOfNames = @"
        SELECT ticker, session_date, close
        FROM bar
        WHERE ticker IN (SELECT value FROM json_each($tickers))
        ORDER BY ticker, session_date;
    ";

    // A name's earnings reaction record, oldest print first, as of the night the page shows: a report after that night's
    // close moved a session the night had not seen.
    const string ReactionsForName = @"
        SELECT ticker, report_date, timing, reaction_session, estimate, actual, surprise_pct, move_pct
        FROM earnings_reaction
        WHERE ticker = $ticker AND reaction_session <= $on
        ORDER BY report_date;
    ";

    // The newest night the listings hold, so the front page resolves to it
    // without a date being asked for.
    const string NewestNight = "SELECT MAX(session_date) FROM listing WHERE session_date <= $on;";

    const string HeldNights = "SELECT DISTINCT session_date FROM listing ORDER BY session_date;";

    // The newest run the log carries a stage for, which is the night the run
    // page opens on. The read surface's own row and a night on a day with no
    // session are not nights that ran: the first is this process starting and
    // the second fetched nothing, and opening on either would hide the evening
    // before it.
    //
    // Ordered by the order the rows were written and not by the instant they
    // carry, which is 6.0's repair for what the phase 5 sign-off found. A replay
    // stamps `started_at` from 21:10Z on the session it was given, so a night
    // replayed for an older session after tonight's ran carries the older
    // instant and this query would name it the newest run. The page would then
    // open on a night whose list the store does not hold. The write order is the
    // rowid, which is the one thing here that cannot be stamped.
    //
    // A night is read by its own run id, the one the scheduler or a person starting a night gives it, so no pass, verb
    // or job run beside the nights moves the page, whatever it is named and however late it is added. GLOB, because it
    // is case sensitive.
    // see: The Run page opens on the newest night by the night's own run id, and no run beside the nights moves it
    const string NewestRun =
        "SELECT started_at FROM run_log WHERE run_id GLOB $night AND stage != $read_api AND outcome != $no_session ORDER BY rowid DESC LIMIT 1;";

    // Whether a listing's name was on its night's list, by the rule that drew that night's list: listed
    // by a family where the families drew it, passed by the swing filter on a night it listed before
    // them, and fired by a reason before that.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    static readonly string WasListed = EquityBrief.Core.Families.FamilyList.OnTheList(
        "l.ticker", "l.session_date", "CASE WHEN r.rule = 'filter' THEN IFNULL(g.passed, 0) ELSE l.fired_count > 0 END");

    // Every listing for one night, fired and quiet alike, because the page's own
    // header states the true fired count over the whole index and the twenty
    // drawn rows cannot tell you it.
    static readonly string ListingsForNight = @"
        SELECT l.ticker, l.session_date, l.reasons, l.fired_count, l.plan_at_listing, l.band_strength,
               " + WasListed + @",
               IFNULL(r.rule, 'reasons')
        FROM listing l
        LEFT JOIN list_rule r ON r.session_date = l.session_date
        LEFT JOIN gate_result g ON g.ticker = l.ticker AND g.session_date = l.session_date
        WHERE l.session_date = $session_date
        ORDER BY l.ticker;
    ";

    // Every listing the store holds, which is what a reason's record is counted
    // over.
    //
    // Every night rather than tonight, because a record is a property of the
    // reason across every name it ever fired for, and a record over one evening
    // would be a statement about that evening wearing the clothes of a verdict.
    // It is a scan of the table, and it is one scan an evening on a page nobody
    // reloads: the reasons are JSON on the row, so a count per reason cannot be
    // asked of the store.
    static readonly string EveryListing = @"
        SELECT l.ticker, l.session_date, l.reasons, l.fired_count, l.plan_at_listing, l.band_strength,
               " + WasListed + @",
               IFNULL(r.rule, 'reasons')
        FROM listing l
        LEFT JOIN list_rule r ON r.session_date = l.session_date
        LEFT JOIN gate_result g ON g.ticker = l.ticker AND g.session_date = l.session_date
        ORDER BY l.session_date, l.ticker;
    ";

    // A name's own listing history, which is what the universe screen's two
    // right-hand columns count and what the listing strip draws.
    static readonly string ListingsForName = @"
        SELECT l.ticker, l.session_date, l.reasons, l.fired_count, l.plan_at_listing, l.band_strength,
               " + WasListed + @",
               IFNULL(r.rule, 'reasons')
        FROM listing l
        LEFT JOIN list_rule r ON r.session_date = l.session_date
        LEFT JOIN gate_result g ON g.ticker = l.ticker AND g.session_date = l.session_date
        WHERE l.ticker = $ticker AND l.session_date <= $on
        ORDER BY l.session_date DESC
        LIMIT $sessions;
    ";

    const string ListRuleOn = "SELECT rule FROM list_rule WHERE session_date = $on;";

    const string FirstFilterNight = "SELECT MIN(session_date) FROM list_rule WHERE rule = $filter;";

    const string Watched = "SELECT ticker, added_at FROM watch_list ORDER BY added_at, ticker;";

    const string WatchedCount = "SELECT COUNT(*) FROM watch_list;";

    const string WatchName = "INSERT INTO watch_list (ticker, added_at) VALUES ($ticker, $added_at) ON CONFLICT (ticker) DO NOTHING;";

    const string UnwatchName = "DELETE FROM watch_list WHERE ticker = $ticker;";

    // Every row a filter version stored, each gate's answer, its exclusions and whether it passed, with
    // what its own plan came to where one was scored: the population the near misses are read over.
    // see: A gate's near misses are the setups it alone rejected, each group read against its own break-even and null and withheld below the block floor
    // A version's rows with each setup scored on the plan the version's trade gate reads, the plan at the
    // nearest bands where the version reads another or no version was open.
    // see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads
    const string NearMissRows = @"
        SELECT g.session_date, g.market, g.trend, g.setup, g.trigger_pass, g.trade, g.exclusions, g.passed,
               f.outcome, f.null_win, f.null_win_at_sensitivity, f.break_even, f.return_pct, f.planned_risk, f.on_earnings
        FROM gate_result g
        LEFT JOIN filter_version v ON v.version = g.version
        LEFT JOIN forward_return f
            ON f.ticker = g.ticker AND f.session_date = g.session_date
            AND f.horizon = CASE json_extract(v.settings, '$.trade') WHEN $clearPlan THEN $clear ELSE $swing END
        WHERE g.version = $version
        ORDER BY g.session_date, g.ticker;
    ";

    // Every member's readings on one night.
    const string ReadingsOn = @"
        SELECT ticker, session_date, state, read_from, fetched_at, awaited, readings
        FROM fundamental_reading
        WHERE session_date = $on
        ORDER BY ticker;
    ";

    // One member's readings on the newest night at or before the one asked for.
    const string ReadingForName = @"
        SELECT ticker, session_date, state, read_from, fetched_at, awaited, readings
        FROM fundamental_reading
        WHERE ticker = $ticker AND session_date <= $on
        ORDER BY session_date DESC
        LIMIT 1;
    ";

    // The quarters one fetch stored, newest first, with the dates each was filed and reported on.
    const string QuartersOfAFetch = @"
        SELECT period_end, filing_date, report_date
        FROM reported_quarter
        WHERE ticker = $ticker AND fetched_at = $fetched_at
        ORDER BY period_end DESC;
    ";

    // The quarters of the newest fetch on or before a night, newest first, with the dates each was filed and reported on.
    const string QuartersOfTheNewestFetch = @"
        SELECT period_end, filing_date, report_date
        FROM reported_quarter
        WHERE ticker = $ticker AND fetched_at = (
            SELECT fetched_at FROM reported_quarter
            WHERE ticker = $ticker AND session_date <= $on
            ORDER BY session_date DESC, fetched_at DESC
            LIMIT 1)
        ORDER BY period_end DESC;
    ";

    // Every current member of the index, with what the night computed for it.
    //
    // Each figure is the newest at or before `$on`, so a page about an earlier
    // night states the close, the trend, the typical move and the bands that
    // night held rather than the newest the store holds.
    //
    // The population is the index rather than the names with bars, which is the
    // same population the ladder builder writes over and the same reason: a name
    // the night computed nothing for is a row saying so, and a name quietly
    // absent would make a count wrong in the direction nobody looks.
    //
    // Left joins throughout. The bands each row carries are read by the query
    // below rather than here, because they are prices and the store would choose
    // between two of them by their characters.
    //
    // One row a ticker. A provider that re-dates a member's span leaves two open
    // spans for one ticker, and the screen draws the one it listed most recently.
    const string Universe = @"
        SELECT m.ticker,
               " + FiledSector + @",
               (SELECT b.close FROM bar b WHERE b.ticker = m.ticker AND b.session_date <= $on
                ORDER BY b.session_date DESC LIMIT 1),
               (SELECT l.trend_state FROM ladder l WHERE l.ticker = m.ticker AND l.as_of <= $on
                ORDER BY l.as_of DESC LIMIT 1),
               (SELECT i.value FROM indicator i WHERE i.ticker = m.ticker AND i.name = $typical
                    AND i.session_date <= $on
                ORDER BY i.session_date DESC LIMIT 1),
               COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = m.ticker), titled(m.name)),
               " + NamedIndustry + @",
               " + ResearchedOn + @",
               m.name
        FROM membership m
        WHERE " + CurrentMember + @"
        ORDER BY m.ticker;
    ";

    // A member's industry as every page names it, on every index: the GICS industry its newest company fetch filed, read
    // over a row aliased m holding its ticker, and never the words its membership row names.
    // see: Every member is named and grouped by the GICS industry and sector its company fetch files
    const string NamedIndustry = @"(SELECT c.industry FROM company c WHERE c.ticker = m.ticker
                ORDER BY c.fetched_at DESC, c.rowid DESC LIMIT 1)";

    // The bands the universe screen states, which are the immediate ones the
    // level builder already marked, at each name's latest as-of date at or
    // before the night asked for, for the reason the level query binds it: a
    // screen holding two nights of bands is a screen holding two charts.
    //
    // Every marked band of every name in one read, with the nearest on each side
    // chosen from them as prices. The builder marks one band a side, so the
    // choice stands on a set of one until a night writes two, which is when a
    // choice made on the text would begin answering with the wrong band.
    // Each name's latest as-of date is read off the key alone first, so only that night's bands are read whole.
    // see: A stored price is chosen and ordered by its value and never by the text it is stored as
    const string ImmediateBands = @"
        WITH newest AS (SELECT ticker, MAX(as_of) AS as_of FROM level WHERE as_of <= $on GROUP BY ticker)
        SELECT v.ticker, v.role, v.low_edge, v.high_edge
        FROM newest n JOIN level v ON v.ticker = n.ticker AND v.as_of = n.as_of
        WHERE v.immediate = 1
        ORDER BY v.rowid;
    ";

    // The current members of the index on a session, one row a ticker, for the reason the
    // universe query states.
    // On the operator's answer of 2026-11-17, item 6, each member of an index on a night the symbol list names none of, with
    // the name it is drawn by, the name its membership row holds in title case where it holds it in capitals alone, and the
    // day the names refresh last read the list, none where it never has.
    // see: A member's company is named as the provider's symbol list spells it, read once a week outside the night
    static readonly string UnlistedOn = @"
        SELECT m.ticker, titled(m.name), (SELECT MAX(read_on) FROM listed_name)
        FROM membership m
        WHERE " + CurrentMember + @"
          AND NOT EXISTS (SELECT 1 FROM listed_name l WHERE l.ticker = m.ticker)
        ORDER BY m.ticker;
    ";

    public async Task<(IReadOnlyList<(string Ticker, string? Name)> Unlisted, DateOnly? ReadOn)> UnlistedNamesAsync(string index, DateOnly session)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = UnlistedOn;
        command.Parameters.AddWithValue("$index_code", index);
        command.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<(string Ticker, string? Name)>();
        DateOnly? readOn = null;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
            readOn ??= reader.IsDBNull(2) ? null : Day(reader.GetString(2));
        }

        await using var newest = connection.CreateCommand();

        newest.CommandText = "SELECT MAX(read_on) FROM listed_name;";
        readOn ??= await newest.ExecuteScalarAsync() is string day ? Day(day) : null;

        return (readOn is null ? [] : rows, readOn);
    }

    const string CurrentMember = @"
          m.index_code = $index_code
          AND (m.joined IS NULL OR m.joined <= $session)
          AND (m.""left"" IS NULL OR m.""left"" > $session)
          AND m.rowid = (
              SELECT o.rowid FROM membership o
              WHERE o.index_code = m.index_code
                AND o.ticker = m.ticker
                AND (o.joined IS NULL OR o.joined <= $session)
                AND (o.""left"" IS NULL OR o.""left"" > $session)
              ORDER BY o.observed_at DESC, o.rowid DESC
              LIMIT 1)";

    // The day a member's newest researched section was written. A researched section is an
    // accepted one a research pass wrote, and a stored key under each figure is not one: it
    // was written for every name each night, so counting it would call most of the index
    // researched.
    // see: A researched name is one holding an accepted section besides the key under each figure
    const string ResearchedOn = @"
               (SELECT MAX(r.as_of) FROM research_section r
                WHERE r.ticker = m.ticker AND r.status = 'accepted' AND r.section <> $retired)";

    // Every current member with its company's name and the day its newest researched
    // section was written, which is what the masthead's search offers.
    const string Findable = @"
        SELECT m.ticker, COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = m.ticker), titled(m.name)), " + ResearchedOn + @"
        FROM membership m
        WHERE " + CurrentMember + @"
        ORDER BY m.ticker;
    ";

    // A member's sector as every page names it: the GICS sector its newest company fetch filed, none where no fetch
    // filed one, read over a row aliased m holding its ticker.
    // see: Every page names a member's sector by the GICS sector its company fetch files
    const string FiledSector = @"(SELECT c.sector FROM company c WHERE c.ticker = m.ticker
                ORDER BY c.fetched_at DESC, c.rowid DESC LIMIT 1)";

    // Every name holding a researched section, newest first, with the name its newest
    // membership row carries, the sector its newest company fetch filed and how many sections it holds.
    // see: A researched name is one holding an accepted section besides the key under each figure
    const string Researched = @"
        SELECT r.ticker,
               COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = r.ticker), titled((SELECT m.name FROM membership m WHERE m.ticker = r.ticker
                ORDER BY m.observed_at DESC, m.rowid DESC LIMIT 1))),
               (SELECT c.sector FROM company c WHERE c.ticker = r.ticker
                ORDER BY c.fetched_at DESC, c.rowid DESC LIMIT 1),
               MAX(r.as_of),
               COUNT(DISTINCT r.section)
        FROM research_section r
        WHERE r.status = 'accepted' AND r.section <> $retired
        GROUP BY r.ticker
        ORDER BY MAX(r.as_of) DESC, r.ticker;
    ";

    // Every stage of every run that started inside a window of UTC days, which
    // is what the run page's operational header draws.
    //
    // The window is wide and the night is decided afterwards, by the clock. The
    // log has no session column, and it cannot have one it would agree with:
    // the run starts after the close in New York, so the UTC date it carries is
    // the session's on some evenings and the next day's on others, and which it
    // is depends on the offset that evening. The clock is the one thing allowed
    // to answer that question, and it answers it here rather than in SQL.
    // see: Nothing is written against one operating system
    // Where a pass a page started stands, which is every row of its run in the order they
    // were written.
    //
    // A pass writes a row per component as it goes and its own row last, so these rows are
    // what a page watching a pass reads. The run is the newest of this name's that started
    // at or after the instant the page was handed when it pressed: an earlier pass is a
    // different pass, and before the first row lands there is no run and the page says the
    // pass is starting.
    // see: A pass the page starts is watched until it ends and the page redraws as each section lands
    const string PassRowsForName = @"
        SELECT stage, outcome, started_at, IFNULL(ended_at, '')
        FROM run_log
        WHERE run_id = (
            SELECT run_id FROM run_log
            WHERE run_id LIKE $like AND started_at >= $since
            ORDER BY started_at DESC, rowid DESC
            LIMIT 1)
        ORDER BY rowid;
    ";

    const string RunLogInWindow = @"
        SELECT run_id, stage, started_at, ended_at, outcome,
               rows_written, model_calls, network_requests, spend, detail
        FROM run_log
        WHERE started_at >= $from AND started_at < $to
        ORDER BY started_at, stage;
    ";

    // Every document refused by admissibility inside a window of UTC days, which
    // is what the run page's stale-and-failed region draws.
    //
    // The window and then the clock, exactly as the run log's own read works and
    // for the same reason: this table has no session column either, a pass runs
    // when a name is opened, and which session an instant belongs to is a
    // question only the clock may answer.
    //
    // The body is not selected. A refused row carries none, and a query that
    // asked for it would read as a page that could show one.
    const string RefusedDocumentsInWindow = @"
        SELECT id, url, title, published_on, fetched_at, admissibility
        FROM source_document
        WHERE admissibility != $accepted
          AND fetched_at >= $from AND fetched_at < $to AND id <> ''
        ORDER BY fetched_at DESC, id;
    ";

    // Every filled forward return, which is what the run page's reason records
    // count over and where the base rate is read from.
    const string ForwardReturns = @"
        SELECT ticker, session_date, horizon, outcome, resolved_on, return_pct, base_rate, break_even
        FROM forward_return
        ORDER BY session_date, ticker, horizon;
    ";

    // One name's forward returns, newest listing first, which its listing history reads.
    const string ForwardReturnsForName = @"
        SELECT ticker, session_date, horizon, outcome, resolved_on, return_pct, base_rate, break_even
        FROM forward_return
        WHERE ticker = $ticker
        ORDER BY session_date DESC, horizon;
    ";

    // The candidate register, for the run page's count and its divisor. The
    // columns the region draws from and no others.
    const string RegisteredCandidates = @"
        SELECT id, candidate, evaluator, event, retires, registered_at, parameters, evidence, evaluator_version
        FROM candidate_register
        ORDER BY id;
    ";

    // Every replay of a family rule, oldest first, which where each rule's record counts from is read off.
    const string FamilyReplays = "SELECT outcome, detail, started_at FROM run_log WHERE stage LIKE $stages ORDER BY rowid;";

    // Every name-night a candidate fired on, with what the setup listed that night came to, the
    // bar its own plan set and the bar the calibration set for it.
    //
    // The fired ones alone. A candidate's record is over the setups it produced, and a name-night
    // it did not fire on produced none; the quiet rows are what the base rate is over and are read
    // by the query that reads them. With each, the name, the session its setup resolved on and
    // whether an outcome row is stored, which the open trade walk reads and nothing hands on.
    // see: A candidate is judged by a sign-flip test over blocks of 63 sessions, with at least eight blocks
    const string CandidateSetups = @"
        SELECT json_extract(c.value, '$.candidate'), l.session_date, f.outcome,
               f.null_win, f.null_win_at_sensitivity, f.break_even, f.return_pct, f.planned_risk, f.on_earnings,
               l.ticker, f.resolved_on, f.ticker IS NOT NULL, NULL, NULL, NULL
        FROM listing l, json_each(COALESCE(l.shadow_reasons, '{}'), '$.candidates') c
        LEFT JOIN forward_return f
            ON f.ticker = l.ticker AND f.session_date = l.session_date AND f.horizon = $horizon
        WHERE json_extract(c.value, '$.fired') = 1
        UNION ALL
        SELECT json_extract(c.value, '$.candidate'), g.session_date, f.outcome,
               f.null_win, f.null_win_at_sensitivity, f.break_even, f.return_pct, f.planned_risk, f.on_earnings,
               g.ticker, f.resolved_on, f.ticker IS NOT NULL,
               CASE json_extract(c.value, '$.values.plan')
                   WHEN $clearPlan THEN g.clear_reward_to_risk
                   WHEN $ladderPlan THEN g.ladder_reward_to_risk
                   ELSE g.swing_reward_to_risk
               END,
               g.strength, g.band_strength
        FROM gate_result g, json_each(COALESCE(g.shadow, '{}'), '$.candidates') c
        LEFT JOIN forward_return f
            ON f.ticker = g.ticker AND f.session_date = g.session_date
            AND f.horizon = CASE json_extract(c.value, '$.values.plan') WHEN $clearPlan THEN $clear ELSE $swing END
        WHERE json_extract(c.value, '$.fired') = 1
        ORDER BY 1, 2;
    ";

    // Which candidates each night evaluated, evaluated or skipped, which is the set standing when
    // that night started. A candidate's first such night is the night its window opened, and the
    // candidates that night held are the family its level is divided by.
    const string CandidateNights = @"
        SELECT DISTINCT l.session_date, json_extract(c.value, '$.candidate')
        FROM listing l, json_each(COALESCE(l.shadow_reasons, '{}'), '$.candidates') c
        UNION
        SELECT DISTINCT l.session_date, json_extract(s.value, '$.candidate')
        FROM listing l, json_each(COALESCE(l.shadow_reasons, '{}'), '$.skipped') s
        UNION
        SELECT DISTINCT g.session_date, json_extract(c.value, '$.candidate')
        FROM gate_result g, json_each(COALESCE(g.shadow, '{}'), '$.candidates') c
        UNION
        SELECT DISTINCT g.session_date, json_extract(s.value, '$.candidate')
        FROM gate_result g, json_each(COALESCE(g.shadow, '{}'), '$.skipped') s
        ORDER BY 1, 2;
    ";

    const string OpenVersions = @"
        SELECT version, parameters, opened_at
        FROM rule_version
        WHERE rule = $rule AND closed_at IS NULL
        ORDER BY opened_at, version;
    ";

    // What each version labelled the night's names, beside the label the night stored for the same
    // name, so the count of names a version moves is read here rather than computed on a page.
    //
    // Grouped by the window and not by the version's name, because a name closed and opened again
    // carries rows of both windows and a session scored under each would otherwise be counted twice.
    //
    // Every score, whatever its sample flag. This is a description of tonight rather than evidence:
    // on the night a window opens every score under it is in sample, and a region filtered on the
    // flag would draw nothing on the one night it is first read. The record is where the flag
    // decides, and it is applied there.
    // see: A version's record belongs to the window its scores were written under and never to the version's name
    const string VersionLabels = @"
        SELECT v.version, v.opened_at, json_extract(v.plan, '$.trend'), COUNT(*),
               SUM(CASE WHEN json_extract(v.plan, '$.trend') <> d.trend_state THEN 1 ELSE 0 END)
        FROM version_score v
        JOIN ladder d ON d.ticker = v.ticker AND d.as_of = v.session_date
        WHERE v.rule = $rule AND v.session_date = $session
        GROUP BY v.version, v.opened_at, json_extract(v.plan, '$.trend')
        ORDER BY v.version, v.opened_at, json_extract(v.plan, '$.trend');
    ";

    const string LiveLabels = @"
        SELECT trend_state, COUNT(*) FROM ladder WHERE as_of = $session GROUP BY trend_state ORDER BY trend_state;
    ";

    const string NightsOfLabels = "SELECT COUNT(DISTINCT as_of) FROM ladder;";

    // Every night-to-night pair of one name's stored labels, the ones where the label changed, and
    // the ones where the label before it came back the next night or the night after.
    //
    // Read over the stored labels and never over a version's, because what the confirmation
    // version's own number is settled from is how often the night's own rule changed its mind.
    // The labels are read off an index holding them, so no stored plan is read.
    // owes: The trend confirmation's nights settled from flip-backs
    // see: The pages' slowest reads after the night come off five more indexes that no rule or night reads
    const string LabelFlips = @"
        WITH labelled AS (
            SELECT trend_state,
                   LAG(trend_state, 1) OVER name AS before,
                   LEAD(trend_state, 1) OVER name AS next,
                   LEAD(trend_state, 2) OVER name AS after
            FROM ladder WHERE as_of <> ''
            WINDOW name AS (PARTITION BY ticker ORDER BY as_of)
        )
        SELECT SUM(CASE WHEN before IS NOT NULL THEN 1 ELSE 0 END),
               SUM(CASE WHEN before IS NOT NULL AND trend_state <> before THEN 1 ELSE 0 END),
               SUM(CASE WHEN before IS NOT NULL AND trend_state <> before AND next = before THEN 1 ELSE 0 END),
               SUM(CASE WHEN before IS NOT NULL AND trend_state <> before AND (next = before OR after = before) THEN 1 ELSE 0 END)
        FROM labelled;
    ";

    // The blocks of every window of a rule, as the scorer froze each when it completed.
    //
    // No join to `version_score` and none to `ladder`. Both are dropped one year back from the
    // newest stored session while a record is read at 8 blocks and again at 16, about four years
    // of nights, so a record computed from them could never hold more than three whole blocks
    // against a floor of eight and its verdict would be withheld for as long as the window stayed
    // open. What the reader reads is the frozen row, which the retention does not reach.
    // see: A version's record is read from the blocks frozen as each completed
    const string VersionBlocks = @"
        SELECT version, opened_at, block,
               version_excess, version_setups, live_excess, live_setups,
               version_null_sum, version_null_spread, live_null_sum, live_null_spread
        FROM version_block
        WHERE rule = $rule
        ORDER BY version, opened_at, block;
    ";

    // The current members whose stored series does not end on the newest session
    // anyone has, which is the stale region's population. The same query the
    // night's closing stage counts over, returning the names rather than the
    // count, because a page that says four names are stale and does not say
    // which is a page nobody can act on.
    //
    // Both this and the universe read the index on the session the page is read
    // in, being joined by it where the join date is known and not left by it.
    // `left IS NULL` until the phase 5 sign-off, which read an announced change
    // as effective the night it was announced.
    // see: An announced index change takes effect on its effective date, and a joining name is stored from the announcement
    const string StaleNames = @"
        SELECT DISTINCT m.ticker
        FROM membership m
        WHERE m.index_code = $index
          AND (m.joined IS NULL OR m.joined <= $session)
          AND (m.""left"" IS NULL OR m.""left"" > $session)
          AND IFNULL((SELECT MAX(b.session_date) FROM bar b WHERE b.ticker = m.ticker), '')
              < (SELECT MAX(session_date) FROM bar)
        ORDER BY m.ticker;
    ";

    // One row per process start, stage read-api, which is the grain SCHEMA
    // declares for the run log: one row per run per stage. A row per served
    // request would break that key and would grow the operational record by
    // something that is not an operation.
    const string AppendRun = @"
        INSERT INTO run_log (
            run_id, stage, started_at, ended_at, outcome,
            rows_written, model_calls, network_requests, spend, detail)
        VALUES (
            $run_id, $stage, $started_at, $started_at, 'started',
            0, 0, 0, '0', $detail);
    ";

    // The store's schema and this checkout's, where the store is behind, and null where it is not.
    public Task<(int Store, int Checkout)?> SchemaBehindAsync()
    {
        using var connection = Open();

        var at = EquityBrief.Data.Migrations.MigrationRunner.AppliedVersion(connection);

        return Task.FromResult<(int Store, int Checkout)?>(
            at < EquityBrief.Data.Migrations.SchemaMigrations.LatestVersion ? (at, EquityBrief.Data.Migrations.SchemaMigrations.LatestVersion) : null);
    }

    // How long a press waits for the pages being read before it fails, as long as the driver's own wait.
    const int PressWaits = 30_000;

    // The store's own wait is set beside the driver's. The driver's alone lets its place go at each retry, so a press beside pages
    // being drawn one over another landed only where an instant held no read; the store's keeps its place, so the pages read now
    // end, the press writes and the next page reads after it.
    // see: A press keeps its place in line, so it writes as soon as the reads under way have ended
    SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={databaseFile}");
        connection.Open();
        Functions(connection);

        using var waits = connection.CreateCommand();

        waits.CommandText = string.Create(CultureInfo.InvariantCulture, $"PRAGMA busy_timeout = {PressWaits};");
        waits.ExecuteNonQuery();

        return connection;
    }

    // On the operator's answer of 2026-11-17, item 6, a member's company as every page names it: as the provider's symbol list
    // spells it where the names refresh read one, and otherwise the name the store held for it, in title case where it held
    // it in capitals alone.
    // see: A member's company is named as the provider's symbol list spells it, read once a week outside the night
    //
    // A name held in capitals alone in title case, each word's first letter a capital and the rest small; a name holding a
    // small letter as it stands.
    public static string? Titled(string? name) => PaperReads.Titled(name);

    // The functions the read surface's statements call, on each connection it opens.
    public static void Functions(SqliteConnection connection)
    {
        connection.CreateFunction("titled", (string? name) => Titled(name), isDeterministic: true);

        // The New York day a stored fetch instant fell on, by which a night selects the fetches made on or before it.
        // see: An analyst figure is dated by the New York day it was fetched on, and its revisions by that day against the newest report
        connection.CreateFunction("new_york_day", (string? stored) => stored is null ? null : DayThere(stored), isDeterministic: true);
    }

    public Task<IReadOnlyList<BarRow>> BarsAsync(string ticker, DateOnly from, DateOnly to) =>
        OnceAsync("bars", [ticker, from, to], () => ReadBarsAsync(ticker, from, to));

    async Task<IReadOnlyList<BarRow>> ReadBarsAsync(string ticker, DateOnly from, DateOnly to)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = BarsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var bars = new List<BarRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            bars.Add(new BarRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Money.FromStorage(reader.GetString(2)),
                Money.FromStorage(reader.GetString(3)),
                Money.FromStorage(reader.GetString(4)),
                Money.FromStorage(reader.GetString(5)),
                reader.GetInt64(6)));
        }

        return bars;
    }

    public Task<IReadOnlyList<IndicatorRow>> IndicatorsAsync(string ticker, DateOnly from, DateOnly to) =>
        OnceAsync("indicators", [ticker, from, to], () => ReadIndicatorsAsync(ticker, from, to));

    async Task<IReadOnlyList<IndicatorRow>> ReadIndicatorsAsync(string ticker, DateOnly from, DateOnly to)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndicatorsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<IndicatorRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new IndicatorRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                await reader.IsDBNullAsync(3) ? null : reader.GetDouble(3),
                reader.GetInt32(4)));
        }

        return rows;
    }

    // A name's chart averages over the sessions its indicator rows leave empty, each with the pull the sessions before
    // its year were read from, or why none was.
    // see: The chart's averages are read over the sessions before the store's year from the pulled history at the store's scale, by a step whose figures only the name and chart pages draw
    const string ChartAveragesOf = "SELECT name, night, sessions, pull, reason FROM chart_average WHERE ticker = $ticker ORDER BY name;";

    public Task<IReadOnlyList<ChartAverageRow>> ChartAveragesAsync(string ticker) =>
        OnceAsync("chart-averages", [ticker], () => ReadChartAveragesAsync(ticker));

    async Task<IReadOnlyList<ChartAverageRow>> ReadChartAveragesAsync(string ticker)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ChartAveragesOf;
        command.Parameters.AddWithValue("$ticker", ticker);

        var rows = new List<ChartAverageRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            using var sessions = System.Text.Json.JsonDocument.Parse(reader.GetString(2));

            rows.Add(new ChartAverageRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                [.. sessions.RootElement.EnumerateArray().Select(pair => (DateOnly.ParseExact(pair[0].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture), pair[1].GetDouble()))],
                await reader.IsDBNullAsync(3) ? null : reader.GetString(3),
                await reader.IsDBNullAsync(4) ? null : reader.GetString(4)));
        }

        return rows;
    }

    public Task<IReadOnlyList<LevelRow>> LevelsAsync(string ticker, DateOnly? asOf = null) =>
        OnceAsync("levels", [ticker, asOf], () => ReadLevelsAsync(ticker, asOf));

    async Task<IReadOnlyList<LevelRow>> ReadLevelsAsync(string ticker, DateOnly? asOf)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = LevelsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        var rows = new List<LevelRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new LevelRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Money.FromStorage(reader.GetString(2)),
                Money.FromStorage(reader.GetString(3)),
                reader.GetString(4),
                reader.GetInt32(5) == 1,
                reader.GetInt32(6),
                reader.GetInt32(7) == 1,
                reader.GetString(8)));
        }

        return [.. rows.OrderBy(row => row.LowEdge)];
    }

    public async Task<IReadOnlyList<ProfileRow>> ProfileAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ProfileForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        var rows = new List<ProfileRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new ProfileRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Money.FromStorage(reader.GetString(2)),
                Money.FromStorage(reader.GetString(3)),
                reader.GetInt64(4),
                reader.GetDouble(5)));
        }

        return [.. rows.OrderBy(row => row.BandLow)];
    }

    // Every stage of the runs that belong to one night, in the order they ran.
    //
    // The night is decided by the clock over each row's own start, for the
    // reason the query states: a run that starts at half past eight in New York
    // carries tomorrow's UTC date and belongs to tonight. The window handed to
    // SQL is a day either side, so the filter has something to filter and the
    // whole log is not read to draw one evening.
    // Every row of the pass a page started, in the order the pass wrote them.
    public async Task<IReadOnlyList<PassStageRow>> PassRowsAsync(string ticker, DateTimeOffset since)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PassRowsForName;
        command.Parameters.AddWithValue("$like", PassRun.Like(ticker));
        command.Parameters.AddWithValue("$since", since.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        var rows = new List<PassStageRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new PassStageRow(
                reader.GetString(0),
                reader.GetString(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                reader.GetString(3).Length > 0));
        }

        return rows;
    }

    public async Task<IReadOnlyList<RunStageRow>> RunLogAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = RunLogInWindow;
        command.Parameters.AddWithValue("$from", night.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", night.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<RunStageRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var started = DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture);

            if (clock.SessionDateAt(started) != night)
            {
                continue;
            }

            rows.Add(new RunStageRow(
                reader.GetString(0),
                reader.GetString(1),
                started,
                DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                reader.GetString(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetInt32(7),
                reader.GetString(8),
                reader.IsDBNull(9) ? string.Empty : reader.GetString(9)));
        }

        return rows;
    }

    // The lines the operator asked for under a night, oldest first, read off the run log by the session each names.
    // see: A line the operator asks for under a night is one row on the run log, drawn beneath that night's headline on the Run page
    public async Task<IReadOnlyList<string>> NightNotesAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = @"
            SELECT json_extract(detail, '$.note')
            FROM run_log
            WHERE stage = 'night-note' AND json_valid(detail) AND json_extract(detail, '$.session') = $session
            ORDER BY started_at, rowid;";
        command.Parameters.AddWithValue("$session", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var notes = new List<string>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0) && reader.GetString(0) is { Length: > 0 } note)
            {
                notes.Add(note);
            }
        }

        return notes;
    }

    // The newest monthly run's steps, the rows its steps wrote in the order they were written; none where no monthly run
    // has started.
    const string NewestMonthlyRun = @"
        SELECT run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail FROM run_log
        WHERE stage GLOB $steps AND run_id = (SELECT run_id FROM run_log WHERE stage GLOB $steps ORDER BY rowid DESC LIMIT 1)
        ORDER BY rowid;";

    public async Task<IReadOnlyList<RunStageRow>> NewestMonthlyRunAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestMonthlyRun;
        command.Parameters.AddWithValue("$steps", RunScreen.MonthlyPrefix + "*");

        var rows = new List<RunStageRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new RunStageRow(
                reader.GetString(0),
                reader.GetString(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                reader.GetString(4),
                reader.IsDBNull(5) ? 0 : reader.GetInt32(5),
                reader.IsDBNull(6) ? 0 : reader.GetInt32(6),
                reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                reader.IsDBNull(8) ? "0" : reader.GetString(8),
                reader.IsDBNull(9) ? string.Empty : reader.GetString(9)));
        }

        return rows;
    }

    // The documents one night's passes refused, newest first.
    //
    // A pass is on demand rather than nightly, so what this bounds is the day the
    // page is showing: the refusals of the evening a reader is looking at, which
    // is the same period every other region of that page is about. The night is
    // decided by the clock over each row's own fetch instant, as the run log's is.
    public async Task<IReadOnlyList<RefusedDocumentRow>> RefusedDocumentsAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = RefusedDocumentsInWindow;
        command.Parameters.AddWithValue("$accepted", Admissibility.Accepted);
        command.Parameters.AddWithValue("$from", night.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", night.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<RefusedDocumentRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var fetched = DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture);

            if (clock.SessionDateAt(fetched) != night)
            {
                continue;
            }

            rows.Add(new RefusedDocumentRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3)
                    ? null
                    : DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                fetched,
                reader.GetString(5)));
        }

        return rows;
    }

    // How long the night took, read from the run log rather than measured here.
    // A night the log does not carry says so rather than showing nothing, which
    // is the same rule the fact strip follows for a date not on file.
    //
    // The night is what selects the rows, which it did not until 5.6. The query
    // took every run carrying a listings stage and spanned the lot, so the date
    // in the parameter changed nothing and two stored nights reported one
    // duration covering both. The span is over the run that wrote that night's
    // list, so a re-run of an earlier evening is its own duration rather than a
    // widening of tonight's.
    //
    // One run and not every run that reached the list. Until the phase 5
    // sign-off a night that wrote its list and stopped at the next step, and
    // then was run again, spanned both runs: the two by-hand runs of
    // 2026-09-10 each wrote a list, and the header measured from the first's
    // start to the second's end. The run is the one whose list the store holds,
    // which is the last to write a listings row for the night. Last by the
    // order the rows were written and not by the instant they carry, for the
    // reason `NewestRun` states: a night run again for a named session stamps
    // its stages from 21:10Z on that session, earlier than the run it follows.
    //
    // A listings row is proof of a list only where the stage wrote it. A step
    // that fails, passes the deadline or is stopped before it starts records a
    // stop under the stage's name, and its list, if it began one, rolled back,
    // so the store holds the list of the run before it. The stage's own row
    // carries one of the outcomes it writes and is written in the transaction
    // that writes its list, so it stands exactly where the list committed; a
    // stop carries one of the night's stop outcomes. Where no run wrote a list
    // for the night, the span is the last run to reach the stage.
    public async Task<string?> NightDurationAsync(DateOnly night)
    {
        var rows = await RunLogAsync(night);
        var run = await LastListingsRunAsync(night);

        // The arithmetic's span, which the wall clock row bounds. Every step after the close sits
        // under the same run, each under a limit of its own, and the night's copy of the store waits
        // for the labeller it started, so a span over them would read their hours against a limit of
        // minutes.
        // see: A night that stops before its close is tried again from the step that stopped, three more times fifteen minutes apart, each try under a deadline of its own
        var afterTheClose = RunScreen.StepGroups[^1].Stages;
        var stages = rows.Select(RunScreen.Current).Where(row => row.RunId == run && !afterTheClose.Contains(row.Stage)).ToArray();

        if (stages.Length == 0)
        {
            return null;
        }

        var started = stages.Min(stage => stage.StartedAt);
        var ended = stages.Max(stage => stage.EndedAt);

        return (ended - started).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
    }

    // The run that wrote a night's list last, and where none did the run that wrote its
    // listings row last, the night decided by the clock over each row's own start as
    // `RunLogAsync` decides it.
    async Task<string?> LastListingsRunAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ListingsRunsInWindow;
        command.Parameters.AddWithValue("$ok", ListingsStageOutcomes[0]);
        command.Parameters.AddWithValue("$shadow_fault", ListingsStageOutcomes[1]);
        command.Parameters.AddWithValue("$from", night.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", night.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (clock.SessionDateAt(DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture)) == night)
            {
                return reader.GetString(0);
            }
        }

        return null;
    }

    // The outcomes the listings stage writes on its own row: its list written, and its list
    // written with a registered candidate unevaluated in shadow. Stated here because the read
    // surface holds no reference to the worker; `read-surface` asserts they are the stage's
    // own and that no stop writes either.
    public static IReadOnlyList<string> ListingsStageOutcomes { get; } = ["ok", "ok, with a registered candidate's evaluator missing or moved"];

    const string ListingsRunsInWindow = @"
        SELECT run_id, started_at
        FROM run_log
        WHERE stage = 'listings' AND started_at >= $from AND started_at < $to
        ORDER BY outcome IN ($ok, $shadow_fault) DESC, rowid DESC;
    ";

    // Every listing's forward returns are one answer on every night's screens, and one stock's are read as asked for.
    public Task<IReadOnlyList<ForwardReturnRow>> ForwardReturnsAsync(string? ticker = null) =>
        ticker is null ? KeptAsync("forward-returns", () => ReadForwardReturnsAsync(null)) : ReadForwardReturnsAsync(ticker);

    async Task<IReadOnlyList<ForwardReturnRow>> ReadForwardReturnsAsync(string? ticker)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ticker is null ? ForwardReturns : ForwardReturnsForName;

        if (ticker is not null)
        {
            command.Parameters.AddWithValue("$ticker", ticker);
        }

        var rows = new List<ForwardReturnRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new ForwardReturnRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4)
                    ? null
                    : DateOnly.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(5) ? null : reader.GetDouble(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.IsDBNull(7) ? null : reader.GetDouble(7)));
        }

        return rows;
    }

    // `night` is the night the page shows. The index is read on that night and not
    // on today's: until the phase 5 sign-off both reads below bound membership to
    // the day the page was opened, so every page about a past night read today's
    // index, and a page opened on 2026-09-21 before that night ran would have
    // dropped the three leavers from 2026-09-18's list and drawn the first-ranked
    // one's plan at a close of zero. Only a caller with no night falls back to
    // today's session.
    public async Task<IReadOnlyList<string>> StaleNamesAsync(string indexCode, DateOnly? night = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = StaleNames;
        command.Parameters.AddWithValue("$index", indexCode);
        command.Parameters.AddWithValue("$session", OnNight(night));

        var names = new List<string>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    // The night the run page shows when none is asked for: the one the newest
    // run belongs to, whether or not it wrote a list.
    //
    // Until the phase 5 sign-off the page opened on the newest night the
    // listings hold, and then kept only that night's rows, so a night that
    // stopped before its list, at the fetch or anywhere before the listings step, was
    // absent from the page a person opens: the reviewer stopped a night at the
    // fetch on 2026-09-09 and the default page showed 2026-09-08 saying no stage
    // of this night failed. The night is decided by the clock over the run's
    // own start, for the reason `RunLogAsync` states. A store whose log holds no
    // night falls back to the listings, which is what a store written before
    // the log existed has.
    public async Task<DateOnly?> RunNightAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestRun;
        command.Parameters.AddWithValue("$night", RunScreen.NightPrefix + "*");
        command.Parameters.AddWithValue("$read_api", Stage);
        command.Parameters.AddWithValue("$no_session", RunScreen.NoSession);

        return await command.ExecuteScalarAsync() is string started
            ? clock.SessionDateAt(DateTimeOffset.Parse(started, CultureInfo.InvariantCulture))
            : await NewestNightAsync();
    }

    // The newest night the listings hold, or the newest on or before a date, which is the
    // evening a page asked for an earlier one draws: a date the exchange did not trade on,
    // or one a night never ran for, answers with the evening before it rather than with
    // nothing, and the page says which evening it drew.
    // see: A name's page for an earlier night draws what the store held that night and nothing it learned after
    public async Task<DateOnly?> NewestNightAsync(DateOnly? onOrBefore = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestNight;
        command.Parameters.AddWithValue("$on", On(onOrBefore));

        return await command.ExecuteScalarAsync() is string newest
            ? DateOnly.ParseExact(newest, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
    }

    // Whether an index's sector heavyweights carry a holding bought by a night to a later night, whose return since bought is
    // stored for that later night alone.
    // see: An earlier night's pages draw a monthly book's buys as the stocks it chose that night, and every other holding as held
    public async Task<bool> HeavyweightsCarriedPastAsync(string index, DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = index == Universes.Large.Code
            ? "SELECT EXISTS (SELECT 1 FROM heavyweight_holding WHERE entered_on <= $on AND through > $on);"
            : "SELECT EXISTS (SELECT 1 FROM index_heavyweight_holding WHERE index_code = $index AND entered_on <= $on AND through > $on);";
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", On(night));

        return await command.ExecuteScalarAsync() is long found && found == 1;
    }

    // Every night the listings hold, oldest first, which is what a dated screen's calendar offers.
    public async Task<IReadOnlyList<DateOnly>> NightsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = HeldNights;

        var nights = new List<DateOnly>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            nights.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return nights;
    }

    public Task<IReadOnlyList<ListingRow>> ListingsAsync(DateOnly sessionDate) =>
        KeptAsync("listings|" + sessionDate.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadListingsAsync(sessionDate));

    async Task<IReadOnlyList<ListingRow>> ReadListingsAsync(DateOnly sessionDate)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ListingsForNight;
        command.Parameters.AddWithValue("$session_date", sessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await ListingsAsync(command);
    }

    public Task<IReadOnlyList<ListingRow>> ListingsAsync() => KeptAsync("listings", ReadListingsAsync);

    async Task<IReadOnlyList<ListingRow>> ReadListingsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = EveryListing;

        return await ListingsAsync(command);
    }

    public async Task<IReadOnlyList<ListingRow>> ListingsAsync(string ticker, int sessions, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ListingsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$sessions", sessions);
        command.Parameters.AddWithValue("$on", On(asOf));

        return await ListingsAsync(command);
    }

    static async Task<IReadOnlyList<ListingRow>> ListingsAsync(SqliteCommand command)
    {
        var rows = new List<ListingRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new ListingRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.GetInt64(6) == 1,
                reader.GetString(7)));
        }

        return rows;
    }

    // The rule the evening's list was drawn by, the reasons where the store records none.
    public Task<IReadOnlyList<EquityBrief.Core.Filter.NearMissRow>> NearMissRowsAsync(string version) =>
        KeptAsync("near-misses|" + version, () => ReadNearMissRowsAsync(version));

    async Task<IReadOnlyList<EquityBrief.Core.Filter.NearMissRow>> ReadNearMissRowsAsync(string version)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NearMissRows;
        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$swing", EquityBrief.Core.Returns.ForwardReturnSeries.Swing);
        command.Parameters.AddWithValue("$clear", EquityBrief.Core.Returns.ForwardReturnSeries.Clear);
        command.Parameters.AddWithValue("$clearPlan", EquityBrief.Core.Filter.FilterSettings.ClearWord);

        var rows = new List<EquityBrief.Core.Filter.NearMissRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var session = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            rows.Add(new EquityBrief.Core.Filter.NearMissRow(
                session,
                reader.GetInt64(1) == 1,
                reader.GetInt64(2) == 1,
                reader.GetInt64(3) == 1,
                reader.GetInt64(4) == 1,
                reader.GetInt64(5) == 1,
                JsonSerializer.Deserialize<string[]>(reader.GetString(6)) ?? [],
                reader.GetInt64(7) == 1,
                reader.IsDBNull(8)
                    ? null
                    : new EquityBrief.Core.Candidates.CandidateSetup(
                        session,
                        reader.GetString(8),
                        reader.IsDBNull(9) ? null : reader.GetDouble(9),
                        reader.IsDBNull(10) ? null : reader.GetDouble(10),
                        reader.IsDBNull(11) ? null : reader.GetDouble(11),
                        reader.IsDBNull(12) ? null : reader.GetDouble(12),
                        reader.IsDBNull(13) ? null : reader.GetDouble(13),
                        !reader.IsDBNull(14) && reader.GetInt64(14) == 1)));
        }

        return rows;
    }

    // The most names the watch list holds.
    public const int WatchLimit = 20;

    // The names the operator watches, oldest first.
    // see: The watch list is the operator's own, up to twenty names of the index, on a page of its own
    public Task<IReadOnlyList<WatchedRow>> WatchedAsync() =>
        OnceAsync("watched", [], ReadWatchedAsync);

    async Task<IReadOnlyList<WatchedRow>> ReadWatchedAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Watched;

        var rows = new List<WatchedRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new WatchedRow(
                reader.GetString(0),
                DateOnly.FromDateTime(DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture).UtcDateTime)));
        }

        return rows;
    }

    // A name put on the watch list by the operator's press: a current member of the index, not already on
    // it, while the list holds fewer than its limit, and otherwise nothing written and the line says why.
    // see: The watch list is the operator's own, up to twenty names of the index, on a page of its own
    public async Task<RequestWritten> WatchAsync(string ticker, IReadOnlySet<string> members)
    {
        var asked = ticker.Trim().ToUpperInvariant();

        if (!members.Contains(asked))
        {
            return new RequestWritten(false, $"{asked} was not added: it is not a member of the index tonight.");
        }

        await using var connection = Open();
        await using var transaction = (Microsoft.Data.Sqlite.SqliteTransaction)await connection.BeginTransactionAsync();
        await using var counting = connection.CreateCommand();

        counting.Transaction = transaction;
        counting.CommandText = WatchedCount;

        if (Convert.ToInt32(await counting.ExecuteScalarAsync(), CultureInfo.InvariantCulture) >= WatchLimit)
        {
            return new RequestWritten(false, $"{asked} was not added: the watch list holds {WatchLimit}, its limit, so take one out first.");
        }

        await using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = WatchName;
        command.Parameters.AddWithValue("$ticker", asked);
        command.Parameters.AddWithValue("$added_at", clock.UtcNow.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

        var written = await command.ExecuteNonQueryAsync() == 1;

        await transaction.CommitAsync();

        return written
            ? new RequestWritten(true, $"{asked} is on the watch list.")
            : new RequestWritten(false, $"{asked} was already on the watch list.");
    }

    // A name taken off the watch list by the operator's press.
    // see: The watch list is the operator's own, up to twenty names of the index, on a page of its own
    public async Task<RequestWritten> UnwatchAsync(string ticker)
    {
        var asked = ticker.Trim().ToUpperInvariant();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = UnwatchName;
        command.Parameters.AddWithValue("$ticker", asked);

        return await command.ExecuteNonQueryAsync() == 1
            ? new RequestWritten(true, $"{asked} is off the watch list.")
            : new RequestWritten(false, $"{asked} was not on the watch list.");
    }

    // The first night the swing filter listed, from which the dated screens open, or none on a store it
    // has never listed.
    // see: The dated screens open from the swing filter's first night, and no evening before it is drawn
    public async Task<DateOnly?> FirstFilterNightAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FirstFilterNight;
        command.Parameters.AddWithValue("$filter", EquityBrief.Core.Shortlist.ListRules.Filter);

        return await command.ExecuteScalarAsync() is string first
            ? DateOnly.ParseExact(first, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
    }

    public async Task<string> ListRuleAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ListRuleOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync() as string ?? EquityBrief.Core.Shortlist.ListRules.Reasons;
    }

    public async Task<IReadOnlyList<MoveRow>> MovesAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = MovesForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        var rows = new List<MoveRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new MoveRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetInt32(2),
                reader.GetDouble(3),
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetInt32(8),
                reader.IsDBNull(9) ? null : reader.GetDouble(9)));
        }

        return rows;
    }

    // A name's earnings reaction record, oldest print first, as of the night the page shows.
    // A name's stored articles of the thirty days before a night, newest first, each with the label the page draws:
    // the one written under the newest instruction, which the local model alone writes, so the local label stands where
    // one does and a paid label where none does, and the newest of them.
    // see: A news article is stored once per member with its admissibility judged, and a label is never overwritten
    const string NewsForName = @"
        SELECT a.article_id, a.title, a.source, a.published_at, a.link, a.admissibility,
               l.outcome, l.cause, l.kind, l.direction, l.reason, l.model, l.profile, a.text, l.run_id, l.instruction_version
        FROM news_article a
        LEFT JOIN news_label l ON l.rowid = (
            SELECT n.rowid FROM news_label n
            WHERE n.ticker = a.ticker AND n.article_id = a.article_id
            ORDER BY n.instruction_version DESC, n.labelled_at DESC, n.rowid DESC LIMIT 1)
        WHERE a.ticker = $ticker AND a.published_at >= $from AND a.published_at < $to
        ORDER BY a.published_at DESC, a.article_id;
    ";

    // Every name's positive and negative stories of the thirty days before a night, counted as the name page's
    // bar counts them: the label the page draws of each article, labelled, opinion pieces left out under either
    // version's word for them, and the company's own stories alone, read off each story's title and text against the
    // company's name.
    // see: A story is a member's where its title or its opening names the company by its name or its American listing, and no other story is drawn or counted
    const string NewsCountsOn = @"
        SELECT a.ticker, l.direction, a.title, a.text,
               (SELECT MAX(m.name) FROM membership m WHERE m.ticker = a.ticker), a.published_at
        FROM news_article a
        JOIN news_label l ON l.rowid = (
            SELECT n.rowid FROM news_label n
            WHERE n.ticker = a.ticker AND n.article_id = a.article_id
            ORDER BY n.instruction_version DESC, n.labelled_at DESC, n.rowid DESC LIMIT 1)
        WHERE a.published_at >= $from AND a.published_at < $to AND l.outcome = $labelled AND l.kind NOT IN ($opinion, $opinionName)
          AND a.ticker IN (SELECT value FROM json_each($tickers));
    ";

    // The store's copies, each attempt's own row, newest first.
    // The copies' own rows, each copy's start and its end, newest first.
    const string StoreBackupRows = @"
        SELECT run_id, outcome, started_at, ended_at, detail FROM run_log
        WHERE stage IN ($stage, $start)
        ORDER BY rowid DESC
        LIMIT 40;
    ";

    // The local run's own rows, newest first, as many as the Run page draws.
    const string LocalRunRows = @"
        SELECT run_id, outcome, started_at, ended_at, detail FROM run_log
        WHERE stage = $stage
        ORDER BY rowid DESC
        LIMIT $most;
    ";

    // How many of the local run's runs the Run page draws.
    public const int LocalRunsDrawn = 10;

    // The news labeller's own row of each of its runs, newest first; the night each labelled is in its detail.
    const string LabellerRunRows = @"
        SELECT run_id, outcome, started_at, ended_at, detail FROM run_log
        WHERE stage = $stage AND run_id LIKE $prefix
        ORDER BY rowid DESC;
    ";

    public async Task<IReadOnlyList<NewsArticleRow>> NewsAsync(string ticker, DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", NewsLabelling.WindowFrom(night));
        command.Parameters.AddWithValue("$to", NewsLabelling.WindowTo(night));

        var rows = new List<NewsArticleRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new NewsArticleRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetString(10),
                reader.IsDBNull(11) ? null : reader.GetString(11),
                reader.IsDBNull(12) ? null : reader.GetString(12),
                reader.IsDBNull(13) ? string.Empty : reader.GetString(13),
                reader.IsDBNull(14) ? null : reader.GetString(14),
                reader.IsDBNull(15) ? null : reader.GetInt32(15)));
        }

        return rows;
    }

    // From the operator's answers of 2026-11-16, item 6, the stories of the stocks a page draws alone: the window's every
    // labelled story, its text read for whom it is about, took about three seconds a read and the S&P 500's Tonight read it
    // twice.
    public async Task<IReadOnlyDictionary<string, (int Positive, int Negative)>> NewsCountsAsync(DateOnly night, IEnumerable<string> tickers)
    {
        string[] wanted = [.. tickers.Distinct(StringComparer.Ordinal)];

        if (wanted.Length == 0)
        {
            return new Dictionary<string, (int, int)>(StringComparer.Ordinal);
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewsCountsOn;
        command.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(wanted));
        command.Parameters.AddWithValue("$from", NewsLabelling.WindowFrom(night));
        command.Parameters.AddWithValue("$to", NewsLabelling.WindowTo(night));
        command.Parameters.AddWithValue("$labelled", NewsLabelling.Labelled);
        command.Parameters.AddWithValue("$opinion", NewsInstruction.OpinionStored[0]);
        command.Parameters.AddWithValue("$opinionName", NewsInstruction.OpinionStored[1]);

        var counts = new Dictionary<string, (int, int)>(StringComparer.Ordinal);

        // A story the feed carried more than once counts once.
        // see: A story the feed carried more than once is drawn and counted once, and the page says how many copies it merged
        var counted = new HashSet<string>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);
            var company = reader.IsDBNull(4) ? null : reader.GetString(4);

            if (company is not null && !EquityBrief.Core.News.StoryMatch.IsAbout(reader.GetString(2), reader.IsDBNull(3) ? string.Empty : reader.GetString(3), ticker, company))
            {
                continue;
            }

            if (!counted.Add(ticker + "|" + EquityBrief.Core.News.NewsDuplicates.Key(reader.GetString(2), reader.GetString(5))))
            {
                continue;
            }

            var (positive, negative) = counts.GetValueOrDefault(ticker);
            var direction = reader.IsDBNull(1) ? null : reader.GetString(1);

            counts[ticker] = (positive + (direction == "positive" ? 1 : 0), negative + (direction == "negative" ? 1 : 0));
        }

        return counts;
    }

    public async Task<IReadOnlyList<LabellerRunRow>> LabellerRunsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = LabellerRunRows;
        command.Parameters.AddWithValue("$stage", NewsLabelling.Stage);
        command.Parameters.AddWithValue("$prefix", NewsLabelling.RunPrefix + "%");

        var rows = new List<LabellerRunRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new LabellerRunRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                reader.IsDBNull(4) ? string.Empty : reader.GetString(4)));
        }

        return rows;
    }

    // The models the paid lane ran: those the spend cap's calls and the news labeller's runs on a paid profile name in the
    // run log, a labeller's run on the local model saying so in its own row. A page reads a job's lane off the profile the
    // settings name for it, and these only for a model no profile names now.
    // see: Every report names the profile each of its jobs ran under and whether it is paid or local, read off the job's own row
    const string PaidModelNames = @"
        SELECT DISTINCT json_extract(detail, '$.model') FROM run_log
        WHERE json_valid(detail)
          AND (stage LIKE $call OR (stage = $labels AND IFNULL(CASE WHEN json_valid(detail) THEN json_extract(detail, '$.local') END, 0) = 0));
    ";

    // The filer's newest results release accepted by the end of a night, its exhibit, the day the SEC accepted it and its
    // stored text, whose opening line the page's management box quotes, with the member's name the line is read by.
    // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
    const string NewestReleaseText = @"
        SELECT d.exhibit, d.accepted_at, d.url, d.text_gzip,
               COALESCE((SELECT m.name FROM membership m WHERE m.ticker = $ticker AND m.name IS NOT NULL ORDER BY m.joined DESC LIMIT 1), $ticker)
        FROM release_document d
        WHERE d.cik = (SELECT c.cik FROM company c WHERE c.ticker = $ticker AND c.cik IS NOT NULL ORDER BY c.fetched_at DESC LIMIT 1)
          AND d.release = 1 AND substr(d.accepted_at, 1, 10) <= $night
        ORDER BY d.accepted_at DESC
        LIMIT 1;
    ";

    public async Task<EquityBrief.Core.Report.ReleaseOpening?> NewestReleaseOpeningAsync(string ticker, DateOnly night) =>
        (await NewestReleaseAsync(ticker, night))?.Opening;

    // The filer's newest results release accepted by the end of a night: its opening line, the day the SEC accepted it and
    // its whole stored text, which the page reads a newer quarter's segments from.
    public async Task<(EquityBrief.Core.Report.ReleaseOpening? Opening, DateOnly AcceptedOn, string Text)?> NewestReleaseAsync(string ticker, DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestReleaseText;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync() || reader.IsDBNull(3))
        {
            return null;
        }

        using var compressed = new MemoryStream((byte[])reader.GetValue(3));
        using var unzipped = new System.IO.Compression.GZipStream(compressed, System.IO.Compression.CompressionMode.Decompress);
        using var text = new StreamReader(unzipped, System.Text.Encoding.UTF8);

        var acceptedOn = DateOnly.FromDateTime(DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture).UtcDateTime);
        var whole = await text.ReadToEndAsync();

        return (EquityBrief.Core.Report.ReleaseOpening.Of(reader.GetString(0), acceptedOn, reader.GetString(2), whole, reader.GetString(4), ticker), acceptedOn, whole);
    }

    // Whether the facts file a section written on a day was written from, the newest the store computed for the name by that
    // day, carried the segments a results release's own table gave; a section written before they were read was written from
    // the filing's.
    // see: A newer quarter's segments are read from its results release's own tables until its filing is stored, labelled so
    const string FactsCarryReleaseSegments = @"
        SELECT instr(payload, $carried) > 0 FROM facts
        WHERE ticker = $ticker AND session_date <= $on
        ORDER BY session_date DESC
        LIMIT 1;
    ";

    public async Task<bool> WrittenFromReleaseSegmentsAsync(string ticker, DateOnly writtenOn)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FactsCarryReleaseSegments;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", writtenOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$carried", "\"source\":\"" + EquityBrief.Core.Report.ReleaseSegments.FactSource + "\"");

        return await command.ExecuteScalarAsync() is long carried && carried == 1;
    }

    // A name's two newest swing lows confirmed by a night, newest first, which the trend rule compares.
    const string NewestSwingLows = @"
        SELECT session_date, price FROM swing
        WHERE ticker = $ticker AND direction = 'low' AND confirmed_on <= $night
        ORDER BY session_date DESC
        LIMIT 2;
    ";

    // The stage the rule record's open floor form writes its run under and the index it replays, stated here since the
    // worker's own constants cannot be referenced from the read surface, and `read-surface` asserts the two agree; and its
    // newest run, the drift's live rule beside the same rule skipping a fill under the floor at the open, which the drift's
    // card on that index draws beneath its record.
    // see: The drift's open floor is replayed beside its live rule unregistered, skipping a fill whose reward to risk at the open is under 1
    public const string OpenFloorStage = "rule-record-open-floor";

    public const string OpenFloorIndex = "GSPC";

    const string NewestOpenFloor = "SELECT detail FROM run_log WHERE stage = $stage ORDER BY rowid DESC LIMIT 1;";

    public async Task<CardOpenFloorView?> OpenFloorAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestOpenFloor;
        command.Parameters.AddWithValue("$stage", OpenFloorStage);

        if (await command.ExecuteScalarAsync() is not string detail)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(detail);
            var root = document.RootElement;
            var live = root.GetProperty("live");
            var variant = root.GetProperty("variant");

            static double? Number(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

            static DateOnly Day(JsonElement element, string name) => DateOnly.ParseExact(element.GetProperty(name).GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

            return new CardOpenFloorView(
                root.GetProperty("floor").GetDouble(),
                Day(root, "from"),
                Day(root, "through"),
                Day(root, "forwardFrom"),
                variant.GetProperty("rule").GetString() ?? string.Empty,
                variant.GetProperty("trades").GetInt32(),
                Number(variant, "won"),
                Number(variant, "average"),
                variant.GetProperty("forwardTrades").GetInt32(),
                Number(variant, "forwardAverage"),
                live.GetProperty("trades").GetInt32(),
                Number(live, "won"),
                Number(live, "average"),
                live.GetProperty("forwardTrades").GetInt32(),
                Number(live, "forwardAverage"),
                root.GetProperty("skipped").GetInt32());
        }
        catch (Exception unreadable) when (unreadable is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    // What a page waiting on its newest quarter reads its expected day from: the calendar's first report date on or after a
    // week before the release, the quarters fetch's asks for the member, newest last, and the first day the archive's facts
    // carried each period's end for its filer, from a year and a half before the release.
    // see: A page drawing an older quarter than its newest results release reports names the quarter it awaits and the first day it is expected to read it
    const string ReportDateAfter = @"
        SELECT MIN(event_date) FROM calendar
        WHERE ticker = $ticker AND kind = 'earnings' AND event_date >= $from;
    ";

    const string QuarterAsksOf = @"
        SELECT session_date, outcome, nights, next_ask FROM quarter_ask
        WHERE ticker = $ticker
        ORDER BY session_date, asked_at;
    ";

    // The day the provider's newest snapshot was fetched, to the night asked about, and the day the shares a company's value is
    // worked from were filed.
    // see: A figure fetched before the newest report says so with its fetch date, and a company's value names the day its shares were filed
    public async Task<DateOnly?> SnapshotFetchedOnAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT new_york_day(MAX(fetched_at)) FROM fundamentals_snapshot WHERE ticker = $ticker AND new_york_day(fetched_at) <= $on;";
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        return await command.ExecuteScalarAsync() is string day ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    public async Task<DateOnly?> SharesFiledOnAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT MAX(filing_date) FROM reported_quarter WHERE ticker = $ticker AND shares IS NOT NULL AND filing_date < $on;";
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        return await command.ExecuteScalarAsync() is string day ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    // The first day the SEC's archive states each period of the stock's filer in a quarterly or annual report, to the night asked
    // about. A filing states periods ahead of it too, a debt's maturity among them, which are no filing of that period.
    // see: A quarter's filing date is read from the SEC's own filings, and where they hold none the page says so
    const string SecFiledOf = @"
        SELECT period_end, MIN(filed) FROM filed_fact
        WHERE cik = COALESCE(
                (SELECT c.cik FROM company c WHERE c.ticker = $ticker AND c.cik IS NOT NULL ORDER BY c.fetched_at DESC LIMIT 1),
                (SELECT s.cik FROM sec_ticker s WHERE s.ticker = $ticker ORDER BY s.read_at DESC LIMIT 1))
          AND form IN ('10-Q', '10-K', '10-Q/A', '10-K/A', '10-KT', '20-F', '40-F', '6-K')
          AND filed <= $on
          AND filed > period_end
        GROUP BY period_end;
    ";

    public async Task<IReadOnlyDictionary<DateOnly, DateOnly>> SecFiledDaysAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SecFiledOf;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        var days = new Dictionary<DateOnly, DateOnly>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            days[DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture)] = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return days;
    }

    const string FirstFiledOf = @"
        SELECT period_end, MIN(filed), form FROM filed_fact
        WHERE cik = (SELECT c.cik FROM company c WHERE c.ticker = $ticker AND c.cik IS NOT NULL ORDER BY c.fetched_at DESC LIMIT 1)
          AND form IN ('10-Q', '10-K') AND period_end >= $from
        GROUP BY period_end, form;
    ";

    public async Task<(DateOnly? ReportDate, IReadOnlyList<EquityBrief.Core.Report.QuarterAskRow> Asks, IReadOnlyList<EquityBrief.Core.Report.FirstFiled> Filed)> QuarterWaitInputsAsync(string ticker, DateOnly released)
    {
        await using var connection = Open();
        DateOnly? reportDate = null;
        var asks = new List<EquityBrief.Core.Report.QuarterAskRow>();
        var filed = new List<EquityBrief.Core.Report.FirstFiled>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = ReportDateAfter;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$from", released.AddDays(-7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            reportDate = await command.ExecuteScalarAsync() is string day ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = QuarterAsksOf;
            command.Parameters.AddWithValue("$ticker", ticker);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                asks.Add(new EquityBrief.Core.Report.QuarterAskRow(
                    DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                    reader.IsDBNull(3) ? null : DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture)));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = FirstFiledOf;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$from", released.AddMonths(-18).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (DateOnly.TryParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
                    && DateOnly.TryParseExact(reader.GetString(1)[..Math.Min(10, reader.GetString(1).Length)], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on))
                {
                    filed.Add(new EquityBrief.Core.Report.FirstFiled(end, on, reader.GetString(2)));
                }
            }
        }

        return (reportDate, asks, filed);
    }

    public async Task<IReadOnlyList<EquityBrief.Core.Report.SwingLow>> SwingLowsAsync(string ticker, DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestSwingLows;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var lows = new List<EquityBrief.Core.Report.SwingLow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            lows.Add(new EquityBrief.Core.Report.SwingLow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                decimal.Parse(reader.GetString(1), CultureInfo.InvariantCulture)));
        }

        return lows;
    }

    public Task<IReadOnlySet<string>> PaidModelsAsync() =>
        OnceAsync("paid-models", [], ReadPaidModelsAsync);

    async Task<IReadOnlySet<string>> ReadPaidModelsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PaidModelNames;
        command.Parameters.AddWithValue("$call", PaidCallStage + ":%");
        command.Parameters.AddWithValue("$labels", NewsLabelling.Stage);

        var models = new HashSet<string>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0) && reader.GetValue(0) is string model && model.Length > 0)
            {
                models.Add(model);
            }
        }

        return models;
    }

    // The store's copies as their own rows record them, newest first.
    // see: The store is copied by a scheduled run of its own holding the drain's lock for the copy alone, and the oldest beyond two is removed once the new copy is opened and read
    public async Task<IReadOnlyList<StoreBackupRow>> StoreBackupsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = StoreBackupRows;
        command.Parameters.AddWithValue("$stage", EquityBrief.Core.Configuration.StoreCopies.Stage);
        command.Parameters.AddWithValue("$start", EquityBrief.Core.Configuration.StoreCopies.StartStage);

        var rows = new List<StoreBackupRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new StoreBackupRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                reader.IsDBNull(4) ? string.Empty : reader.GetString(4)));
        }

        return rows;
    }

    // The local run's own rows, newest first.
    // see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers
    public async Task<IReadOnlyList<LocalRunRow>> LocalRunsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = LocalRunRows;
        command.Parameters.AddWithValue("$stage", EquityBrief.Core.Releases.LocalSlots.Stage);
        command.Parameters.AddWithValue("$most", LocalRunsDrawn);

        var rows = new List<LocalRunRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new LocalRunRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                reader.IsDBNull(4) ? string.Empty : reader.GetString(4)));
        }

        return rows;
    }

    public Task<IReadOnlyList<ReactionRow>> ReactionsAsync(string ticker, DateOnly? asOf = null) =>
        OnceAsync("reactions", [ticker, asOf], () => ReadReactionsAsync(ticker, asOf));

    async Task<IReadOnlyList<ReactionRow>> ReadReactionsAsync(string ticker, DateOnly? asOf)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ReactionsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        var rows = new List<ReactionRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new ReactionRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.GetDouble(7)));
        }

        return rows;
    }

    // The swing readings' columns, in the order every read of them takes them.
    const string SwingColumns = @"
        ticker, session_date, bars, return_short, return_long, place_short, place_long, strength,
        recent_high, high_session, pullback_sessions, depth, dry_up, tightness, note";

    // A name's swing readings for the night a page is drawn for, or its newest where the page is tonight's.
    const string SwingReadingOn = "SELECT " + SwingColumns + " FROM swing_reading WHERE ticker = $ticker AND session_date = $on;";

    const string NewestSwingReading = "SELECT " + SwingColumns + " FROM swing_reading WHERE ticker = $ticker ORDER BY session_date DESC LIMIT 1;";

    // Every member's swing readings for one night, which the universe table draws.
    const string SwingReadingsOn = "SELECT " + SwingColumns + " FROM swing_reading WHERE session_date = $on;";

    // The night's market reading, for that night and no other: a night that stored none says so.
    const string MarketReadingOn = @"
        SELECT session_date, members, counted, above, breadth, counted_context, above_context, breadth_context,
               volume_counted, median_volume_ratio
        FROM market_reading
        WHERE session_date = $on;
    ";

    // A name's swing readings for a night, or its newest where no night is named, and none where the
    // swing reader stored none.
    public async Task<SwingReadingRow?> SwingReadingAsync(string ticker, DateOnly? on = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = on is null ? NewestSwingReading : SwingReadingOn;
        command.Parameters.AddWithValue("$ticker", ticker);

        if (on is { } night)
        {
            command.Parameters.AddWithValue("$on", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() ? SwingRow(reader) : null;
    }

    // Every member's swing readings for one night.
    public async Task<IReadOnlyList<SwingReadingRow>> SwingReadingsAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SwingReadingsOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<SwingReadingRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(SwingRow(reader));
        }

        return rows;
    }

    // The member readings' columns, in the order every read of them takes them.
    const string MemberColumns = @"
        index_code, ticker, session_date, close, dollar_volume, company_value, cost, cost_double, profit, coverage, state,
        year_high, nearness, since_high, volume_ratio, industry, industry_month, industry_quarter, peer_surprise";

    // A member's readings for the night a page is drawn for, or its newest where the page is tonight's. A member holds
    // one index on a session, so the index orders nothing but a row the store should not hold.
    // see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
    const string MemberReadingOn = "SELECT " + MemberColumns + " FROM member_reading WHERE ticker = $ticker AND session_date = $on AND ticker <> '' ORDER BY index_code LIMIT 1;";

    const string NewestMemberReading = "SELECT " + MemberColumns + " FROM member_reading WHERE ticker = $ticker AND ticker <> '' ORDER BY session_date DESC, index_code LIMIT 1;";

    // A member's readings for a night, or its newest where no night is named, and none where the member reader stored
    // none for it.
    public async Task<MemberReadingRow?> MemberReadingAsync(string ticker, DateOnly? on = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = on is null ? NewestMemberReading : MemberReadingOn;
        command.Parameters.AddWithValue("$ticker", ticker);

        if (on is { } night)
        {
            command.Parameters.AddWithValue("$on", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        decimal? Price(int column) => reader.IsDBNull(column) ? null : Money.FromStorage(reader.GetString(column));

        double? Figure(int column) => reader.IsDBNull(column) ? null : reader.GetDouble(column);

        return new MemberReadingRow(
            reader.GetString(0),
            reader.GetString(1),
            DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            Price(3),
            Price(4),
            Price(5),
            Figure(6),
            Figure(7),
            !reader.IsDBNull(8) && reader.GetInt64(8) == 1,
            reader.IsDBNull(9) ? null : reader.GetInt64(9) == 1,
            reader.IsDBNull(10) ? null : reader.GetString(10),
            Price(11),
            Figure(12),
            reader.IsDBNull(13) ? null : reader.GetInt32(13),
            Figure(14),
            reader.IsDBNull(15) ? null : reader.GetString(15),
            Figure(16),
            Figure(17),
            Figure(18));
    }

    // A company's newest fetch made on or before a night, with its five rating counts and their total, none where the
    // fetch filed none, and whether the fetch was made before the counts were stored: the counts came with the quarters'
    // interest expense, so a fetch whose quarters read no interest expense read no counts either.
    // see: Analyst coverage is stored from each fetch and waits for dated counts before any rule tests it
    const string RatingsOn = @"
        SELECT c.fetched_at, c.strong_buy, c.buy, c.hold, c.sell, c.strong_sell,
               CASE WHEN COALESCE(c.strong_buy, c.buy, c.hold, c.sell, c.strong_sell) IS NULL THEN NULL
                    ELSE IFNULL(c.strong_buy, 0) + IFNULL(c.buy, 0) + IFNULL(c.hold, 0) + IFNULL(c.sell, 0) + IFNULL(c.strong_sell, 0) END,
               EXISTS (SELECT 1 FROM reported_quarter q WHERE q.ticker = c.ticker AND q.fetched_at = c.fetched_at AND q.interest_read = 0)
        FROM company c
        WHERE c.ticker = $ticker AND new_york_day(c.fetched_at) <= $on
        ORDER BY c.fetched_at DESC
        LIMIT 1;
    ";

    // A company's rating counts as its newest fetch on or before a night filed them, or its newest fetch's where no
    // night is named, and none where no fetch is stored.
    public async Task<RatingsRow?> RatingsAsync(string ticker, DateOnly? on = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = RatingsOn;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", (on ?? DateOnly.MaxValue).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        int? Count(int column) => reader.IsDBNull(column) ? null : reader.GetInt32(column);

        return new RatingsRow(
            DateThere(reader.GetString(0)),
            Count(1),
            Count(2),
            Count(3),
            Count(4),
            Count(5),
            Count(6),
            reader.GetInt64(7) == 1);
    }

    static SwingReadingRow SwingRow(Microsoft.Data.Sqlite.SqliteDataReader reader) =>
        new(
            reader.GetString(0),
            DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            reader.GetInt32(2),
            reader.IsDBNull(3) ? null : reader.GetDouble(3),
            reader.IsDBNull(4) ? null : reader.GetDouble(4),
            reader.IsDBNull(5) ? null : reader.GetDouble(5),
            reader.IsDBNull(6) ? null : reader.GetDouble(6),
            reader.IsDBNull(7) ? null : reader.GetDouble(7),
            reader.IsDBNull(8) ? null : Money.FromStorage(reader.GetString(8)),
            reader.IsDBNull(9) ? null : DateOnly.ParseExact(reader.GetString(9), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            reader.IsDBNull(10) ? null : reader.GetInt32(10),
            reader.IsDBNull(11) ? null : reader.GetDouble(11),
            reader.IsDBNull(12) ? null : reader.GetDouble(12),
            reader.IsDBNull(13) ? null : reader.GetDouble(13),
            reader.IsDBNull(14) ? null : reader.GetString(14));

    // Every night's swing filter results counted, the market gate held open.
    const string GateNights = @"
        SELECT session_date, MIN(version), COUNT(*),
               SUM(trend),
               SUM(trend * setup),
               SUM(trend * setup * trigger_pass),
               SUM(trend * setup * trigger_pass * trade),
               SUM(CASE WHEN trend = 1 AND setup = 1 AND trigger_pass = 1 AND trade = 1 AND exclusions = '[]' THEN 1 ELSE 0 END)
        FROM gate_result
        GROUP BY session_date
        ORDER BY session_date;
    ";

    const string MarketRatios = "SELECT session_date, median_volume_ratio FROM market_reading;";

    const string OpenFilterVersion = "SELECT version FROM filter_version WHERE closed_at IS NULL ORDER BY opened_at DESC LIMIT 1;";

    const string LatestShapeProposal = @"
        SELECT id, session_date, version, ordinary, levers, list_now, list_proposed, findings, decision, reason, opened
        FROM shape_proposal
        ORDER BY id DESC
        LIMIT 1;
    ";

    const string OpenTrendVersions = @"
        SELECT version, parameters, opened_at
        FROM rule_version
        WHERE rule = $rule AND closed_at IS NULL;
    ";

    const string VersionNights = @"
        SELECT COUNT(DISTINCT session_date)
        FROM version_score
        WHERE rule = $rule AND version = $version AND opened_at = $opened_at AND sample = 'scored';
    ";

    public async Task<IReadOnlyList<GateNightRow>> GateNightsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = GateNights;

        var rows = new List<GateNightRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new GateNightRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetInt32(7)));
        }

        return rows;
    }

    public async Task<IReadOnlyDictionary<DateOnly, double?>> MarketRatiosAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = MarketRatios;

        var ratios = new Dictionary<DateOnly, double?>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            ratios[DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture)] = reader.IsDBNull(1) ? null : reader.GetDouble(1);
        }

        return ratios;
    }

    // The newest shape proposal, or none where the proposer has written none.
    public async Task<ShapeProposalRow?> LatestShapeProposalAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = LatestShapeProposal;

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new ShapeProposalRow(
            reader.GetInt64(0),
            DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            reader.GetString(2),
            reader.GetInt32(3),
            JsonSerializer.Deserialize<List<EquityBrief.Core.Filter.Lever>>(reader.GetString(4)) ?? [],
            reader.IsDBNull(5) ? null : reader.GetDouble(5),
            reader.IsDBNull(6) ? null : reader.GetDouble(6),
            JsonSerializer.Deserialize<List<string>>(reader.GetString(7)) ?? [],
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetString(9),
            reader.IsDBNull(10) ? null : reader.GetString(10));
    }

    // The open filter version's name, and none where none is open.
    public async Task<string?> OpenFilterVersionAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = OpenFilterVersion;

        return await command.ExecuteScalarAsync() as string;
    }

    public async Task<TriggerReads> TriggerReadsAsync()
    {
        await using var connection = Open();

        // The trend version whose new label has to hold more than one night, read off its stored parameters.
        (string Version, string OpenedAt)? confirmation = null;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = OpenTrendVersions;
            command.Parameters.AddWithValue("$rule", LadderRules.TrendRule);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                using var parameters = JsonDocument.Parse(reader.GetString(1));

                if (parameters.RootElement.TryGetProperty(EquityBrief.Core.Ladders.TrendSeries.NightsTheNewLabelHolds, out var nights)
                    && nights.ValueKind == JsonValueKind.Number
                    && nights.GetDouble() > 1)
                {
                    confirmation = (reader.GetString(0), reader.GetString(2));
                }
            }
        }

        int? confirmationNights = null;

        if (confirmation is { } version)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = VersionNights;
            command.Parameters.AddWithValue("$rule", LadderRules.TrendRule);
            command.Parameters.AddWithValue("$version", version.Version);
            command.Parameters.AddWithValue("$opened_at", version.OpenedAt);
            confirmationNights = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        }

        // The S&P 400's and 600's members the newest night read, and how many of them hold four storing fetches that filed
        // the analysts' rating counts, each dated by its fetch.
        var (wider, rated) = (0, 0);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = RatedFourTimes;

            await using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                (wider, rated) = (reader.GetInt32(0), reader.IsDBNull(1) ? 0 : reader.GetInt32(1));
            }
        }

        // The ratings refresh's runs off its own rows, with the asks each states it made and how many failed, and the
        // stocks the analyst job holds a stored answer for.
        var refresh = new RefreshReads(0, 0, 0, 0);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = RefreshRuns;
            command.Parameters.AddWithValue("$stage", EquityBrief.Core.Analysts.AnalystLimits.RefreshStage);

            await using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                refresh = new RefreshReads(
                    reader.GetInt32(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                    reader.IsDBNull(3) ? 0 : reader.GetInt32(3));
            }
        }

        return new TriggerReads(confirmationNights, confirmation?.Version, wider, rated) { Refresh = refresh };
    }

    const string RefreshRuns = @"
        SELECT COUNT(*),
               SUM(json_extract(detail, '$.asked')),
               SUM(json_extract(detail, '$.failed')),
               (SELECT COUNT(DISTINCT ticker) FROM analyst_view)
        FROM run_log
        WHERE stage = $stage;
    ";

    const string RatedFourTimes = @"
        SELECT COUNT(*),
               SUM(CASE WHEN (SELECT COUNT(*) FROM company c
                              WHERE c.ticker = r.ticker
                                AND (c.strong_buy IS NOT NULL OR c.buy IS NOT NULL OR c.hold IS NOT NULL OR c.sell IS NOT NULL OR c.strong_sell IS NOT NULL)) >= 4
                        THEN 1 ELSE 0 END)
        FROM member_reading r
        WHERE r.index_code IN ('MID', 'SML') AND r.session_date = (SELECT MAX(session_date) FROM member_reading WHERE ticker <> '');
    ";

    // The swing filter's columns, in the order every read of them takes them.
    const string GateColumns = @"
        ticker, session_date, version, market, trend, setup, family, trigger_pass, trigger_event, trade,
        ladder_reward_to_risk, ladder_stop_moves, swing_entry, swing_stop, swing_target, swing_reward_to_risk,
        swing_stop_moves, exclusions, passed, rank, strength, band_strength, gates,
        clear_stop, clear_target, clear_reward_to_risk, clear_stop_moves";

    const string GateResultOn = "SELECT " + GateColumns + " FROM gate_result WHERE version <> '" + EquityBrief.Core.Filter.ReplayedResults.Version + "' AND ticker = $ticker AND session_date = $on;";

    const string NewestGateResult = "SELECT " + GateColumns + " FROM gate_result WHERE version <> '" + EquityBrief.Core.Filter.ReplayedResults.Version + "' AND ticker = $ticker ORDER BY session_date DESC LIMIT 1;";

    // Every member's result for one night, which the run page's funnel counts.
    const string GateResultsOn = "SELECT " + GateColumns + " FROM gate_result WHERE version <> '" + EquityBrief.Core.Filter.ReplayedResults.Version + "' AND session_date = $on ORDER BY ticker;";

    // A name's swing filter result for a night, or its newest where no night is named, and none where
    // the filter stored none.
    public async Task<GateResultRow?> GateResultAsync(string ticker, DateOnly? on = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = on is null ? NewestGateResult : GateResultOn;
        command.Parameters.AddWithValue("$ticker", ticker);

        if (on is { } night)
        {
            command.Parameters.AddWithValue("$on", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() ? GateRow(reader) : null;
    }

    // Every member's swing filter result for one night.
    public async Task<IReadOnlyList<GateResultRow>> GateResultsAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = GateResultsOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<GateResultRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(GateRow(reader));
        }

        return rows;
    }

    // Every trade the live list recommended on a night up to the one given, newest first, or one name's
    // alone where a ticker is given.
    // see: Every trade the live list recommended is shown, and their share waits for the minimum the reason records wait for
    public Task<IReadOnlyList<PickRow>> PicksAsync(DateOnly on, string? ticker = null) =>
        KeptAsync("picks|" + on.DayNumber.ToString(CultureInfo.InvariantCulture) + "|" + ticker, () => Paper.PicksAsync(on, ticker));

    const string FamilyNightOn = "SELECT families FROM family_night WHERE session_date = $on;";

    // The families on the page on a night they drew its list, in the page's order, and nothing on a night
    // they did not draw, which is every night before them.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    public async Task<IReadOnlyList<string>?> FamilyNightAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FamilyNightOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync() is string families
            ? System.Text.Json.JsonSerializer.Deserialize<string[]>(families) ?? []
            : null;
    }

    const string FamilyPicksOn = @"
        SELECT session_date, ticker, family, state, place, also, held_family, held_night, held_index
        FROM family_pick
        WHERE session_date = $on
        ORDER BY place IS NULL, place, family, ticker;
    ";

    // The page's list on a night the families drew it: every stock a family passed, listed or held back,
    // the listed ones first in the page's order. A night the families did not draw holds none.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    public async Task<IReadOnlyList<FamilyPickRow>> FamilyPicksAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FamilyPicksOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<FamilyPickRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new FamilyPickRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(5)) ?? [],
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : DateOnly.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }

        return rows;
    }

    // ---- the decision cards ----
    // see: A pick's card advises on the trade and removes no pick, and code computes every figure on it

    // A Quality at a fair price card stores no holdings count of its own, so it reads its night's, the live rule's where the night
    // kept one, which its account's walk sizes its holdings across.
    // see: A book's card states the shares its account buys, an equal share of its book whatever stop its exit places
    const string CardColumns = "index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, sector, trail, cap, round_trip, "
        + "COALESCE(book_holdings, CASE WHEN family = '" + EquityBrief.Core.Families.QualityRule.Name + "' THEN (SELECT json_extract(q.settings, '$.holdings') FROM quality_night q "
        + "WHERE q.index_code = decision_card.index_code AND q.session_date = decision_card.session_date ORDER BY q.rule LIKE '" + EquityBrief.Core.Candidates.FamilyRecords.LivePrefix + "%' DESC, q.rule LIMIT 1) END), hits, score_rank, similar, approved, plan, take_profit_from, held_again, "
        + "(SELECT json_group_array(move_pct) FROM (SELECT r.move_pct FROM earnings_reaction r WHERE r.ticker = decision_card.ticker AND r.reaction_session <= decision_card.session_date ORDER BY r.report_date))";

    const string DecisionCardsOn = "SELECT " + CardColumns + @" FROM decision_card
        WHERE index_code = $index AND session_date = $on
        ORDER BY family, place, ticker;";

    const string BoughtCardsTo = "SELECT " + CardColumns + @" FROM decision_card
        WHERE index_code = $index AND family = $family AND session_date <= $on
        ORDER BY session_date, ticker;";

    const string CardsOfName = "SELECT " + CardColumns + @" FROM decision_card
        WHERE ticker = $ticker AND session_date = $on
        ORDER BY index_code, family;";

    // Every card an index's night stored, the families' picks and its book's buys.
    public Task<IReadOnlyList<DecisionCardRow>> DecisionCardsAsync(string index, DateOnly on) =>
        CardsAsync(DecisionCardsOn, [("$index", index), ("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))]);

    // The cards a sector heavyweights' book drew for what it bought on each night through a night, which each holding's
    // row opens from the night it was bought.
    public Task<IReadOnlyList<DecisionCardRow>> BoughtCardsAsync(string index, DateOnly on) =>
        CardsAsync(BoughtCardsTo, [("$index", index), ("$family", EquityBrief.Core.Families.HeavyweightRule.Name), ("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))]);

    // A stock's cards on a night, under whichever family and index listed it.
    public Task<IReadOnlyList<DecisionCardRow>> DecisionCardsOfAsync(string ticker, DateOnly on) =>
        CardsAsync(CardsOfName, [("$ticker", ticker), ("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))]);

    async Task<IReadOnlyList<DecisionCardRow>> CardsAsync(string sql, IReadOnlyList<(string Name, string Value)> parameters)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var rows = new List<DecisionCardRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            decimal? Price(int column) =>
                reader.IsDBNull(column) ? null : decimal.Parse(reader.GetString(column), NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture);

            rows.Add(new DecisionCardRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4),
                Price(5),
                Price(6),
                Price(7),
                reader.GetString(8),
                reader.GetString(9),
                reader.GetString(10),
                reader.IsDBNull(11) ? null : reader.GetString(11),
                reader.IsDBNull(12) ? null : reader.GetString(12),
                Price(13),
                reader.IsDBNull(14) ? null : reader.GetInt32(14),
                Price(15),
                reader.IsDBNull(16) ? null : reader.GetInt32(16),
                reader.IsDBNull(17) ? null : reader.GetString(17),
                reader.IsDBNull(18) ? null : reader.GetInt32(18),
                reader.IsDBNull(19) ? null : reader.GetString(19),
                reader.IsDBNull(20) ? null : reader.GetString(20))
            {
                Plan = reader.IsDBNull(21) ? null : reader.GetString(21),
                TakeProfitFrom = reader.IsDBNull(22) ? null : reader.GetString(22),
                HeldAgain = reader.IsDBNull(23) ? null : reader.GetString(23),
                ReportMoves = System.Text.Json.JsonSerializer.Deserialize<double[]>(reader.GetString(24)) ?? [],
            });
        }

        // From the operator's correction of 2026-11-24, item 2, a card the night stored as a new pick whose stock its family's live
        // rule already holds from an earlier night, a trade bought or an order waiting, is read as met again; the night's list,
        // a pinned step, held back only the stocks its own trades held.
        // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
        // A card the night stored as held by another setup's trade, whose own setup's live rule ordered the stock that night all
        // the same, its own account holding none, says so and the price its order buys at.
        foreach (var group in rows.Select((row, at) => (Row: row, At: at)).GroupBy(one => (one.Row.Index, one.Row.Night)).ToArray())
        {
            // From the operator's order of 2026-11-25, item 3, the trades of the cards' own stocks alone.
            var planned = await Paper.PlannedTradesOfAsync(group.Key.Index, group.Key.Night, [.. group.Select(one => one.Row.Ticker).Distinct(StringComparer.Ordinal)]);
            var holds = EquityBrief.Core.Paper.PlannedTrades.HeldOn(planned, group.Key.Night);

            foreach (var (row, at) in group)
            {
                if (row.HeldAgain is null && holds.TryGetValue((row.Family, row.Ticker), out var holding))
                {
                    rows[at] = row with { HeldAgain = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { ["family"] = row.Family, ["night"] = holding.Listed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["index"] = row.Index }) };
                }
                else if (row.HeldAgain is { } stored && HeldAgainView.Of(stored) is { } heldBy && heldBy.Family != row.Family
                    && planned.FirstOrDefault(one => one.Live && one.Family == row.Family && one.Ticker == row.Ticker && one.Listed == row.Night) is { } ordered)
                {
                    var trade = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(stored) ?? [];

                    trade[HeldAgainView.OrderedKey] = EquityBrief.Core.Paper.PlannedTrades.Price(ordered) is { } price ? price.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;
                    rows[at] = row with { HeldAgain = System.Text.Json.JsonSerializer.Serialize(trade) };
                }

                rows[at] = rows[at] with { Planned = [.. planned.Where(one => one.Live && one.Ticker == row.Ticker)] };
            }
        }

        var nights = rows.Select(row => row.Night).Distinct().ToArray();
        var entry = new Dictionary<DateOnly, IReadOnlyDictionary<string, EquityBrief.Core.EntryCheck.EntryReading>>();

        foreach (var night in nights)
        {
            entry[night] = await EntryReadingsOfAsync(night, [.. rows.Where(row => row.Night == night).Select(row => row.Ticker)]);
        }

        var held = new List<DecisionCardRow>();

        foreach (var row in rows)
        {
            held.Add(row.HeldAgain is { } trade
                ? row with { EntryCheck = entry[row.Night].GetValueOrDefault(row.Ticker), HeldTrade = await HeldTradeAsync(row.Ticker, trade, row.Night) }
                : row with { EntryCheck = entry[row.Night].GetValueOrDefault(row.Ticker) });
        }

        return held;
    }

    // From the operator's order of 2026-11-14 the open trade a held card's stock is held on, its family's live rule's before
    // another's: its fill as the fill step priced it, and its stop and sale, each placed from that fill where a plan bought it.
    // From the operator's correction of 2026-11-23 the live rule's trade is read first by its name, so a background version's
    // trade filled at the open never stands for the live rule's order still waiting.
    // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
    // The card is its night's, so a buy or an ending of a later session is not read: the order still waited that night.
    // see: Home shows a past night's picks as they were listed with what has happened since, and tonight's as before
    const string HeldTrade = @"
        SELECT t.stop, t.target, t.plan, f.fill, f.filled_on, substr(t.candidate, 1, length($live)) = $live AS live, t.candidate, CASE WHEN f.filled_on IS NULL THEN f.reason END, f.filled_at, t.cap FROM family_trade t
        LEFT JOIN trade_fill f ON f.source = 'family_trade' AND f.index_code = 'GSPC' AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE $index = 'GSPC' AND t.ticker = $ticker AND t.family = $family AND t.session_date = $night
        UNION ALL
        SELECT t.stop, t.target, t.plan, f.fill, f.filled_on, substr(t.candidate, 1, length($live)) = $live AS live, t.candidate, CASE WHEN f.filled_on IS NULL THEN f.reason END, f.filled_at, t.cap FROM index_rule_trade t
        LEFT JOIN trade_fill f ON f.source = 'index_rule_trade' AND f.index_code = t.index_code AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.index_code = $index AND t.ticker = $ticker AND t.family = $family AND t.session_date = $night
        UNION ALL
        SELECT t.stop, t.target, t.plan, f.fill, f.filled_on, substr(t.rule, 1, length($live)) = $live AS live, t.rule, CASE WHEN f.filled_on IS NULL THEN f.reason END, f.filled_at, t.cap FROM rule_pick t
        LEFT JOIN trade_fill f ON f.source = 'rule_pick' AND f.index_code = t.index_code AND f.owner = t.rule AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.index_code = $index AND t.ticker = $ticker AND t.family = $family AND t.session_date = $night
        UNION ALL
        SELECT t.stop, NULL, t.plan, t.fill, t.bought_on, substr(t.rule, 1, length($live)) = $live AS live, t.rule, NULL, NULL, NULL FROM dip_trade t
        WHERE t.index_code = $index AND t.ticker = $ticker AND $family = 'dip' AND t.session_date = $night
        ORDER BY live DESC, candidate
        LIMIT 1;
    ";

    async Task<HeldTradeFigures?> HeldTradeAsync(string ticker, string stored, DateOnly drawn)
    {
        string family;
        string? night;
        string index;

        using (var document = System.Text.Json.JsonDocument.Parse(stored))
        {
            var root = document.RootElement;

            family = root.GetProperty("family").GetString() ?? string.Empty;
            night = root.TryGetProperty("night", out var on) ? on.GetString() : null;
            index = root.TryGetProperty("index", out var code) ? code.GetString() ?? string.Empty : string.Empty;
        }

        if (night is null)
        {
            return null;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = HeldTrade;
        command.Parameters.AddWithValue("$live", EquityBrief.Core.Candidates.FamilyRecords.LivePrefix);
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$family", family);
        command.Parameters.AddWithValue("$night", night);

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        decimal? Price(int column) => reader.IsDBNull(column) ? null : Money.FromStorage(reader.GetString(column));

        var (stop, target, fill) = (Price(0), Price(1), Price(3));
        var filledOn = reader.IsDBNull(4) ? (DateOnly?)null : DateOnly.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (filledOn > drawn)
        {
            (fill, filledOn) = (null, null);
        }

        var order = reader.IsDBNull(2) ? null : EquityBrief.Core.Loop.PlanOrder.FromJson(reader.GetString(2));

        var ended = reader.IsDBNull(7) ? null : reader.GetString(7);

        if (ended is not null && order is not null && !order.PlacesNoPrice()
            && EquityBrief.Core.Paper.PlannedTrades.EndedUnfilledOn(DateOnly.ParseExact(night, "yyyy-MM-dd", CultureInfo.InvariantCulture), order, ended, PaperReads.WrittenFor(reader.GetString(8))) > drawn)
        {
            ended = null;
        }

        // A plan places its stop and its sale from the fill.
        if (order is not null && fill is { } paid
            && EquityBrief.Core.Loop.PlanPoints.StopOf(order.Stop, EquityBrief.Core.Prices.Statistic.FromPrice(paid), order.RuleStop, order.ZoneStop, order.TypicalDay) is { } placed)
        {
            stop = EquityBrief.Core.Prices.Statistic.ToPrice(placed);
            // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
            target = EquityBrief.Core.Loop.TradeExit.Of(order, EquityBrief.Core.Prices.Statistic.FromPrice(paid), placed).First is { } first ? EquityBrief.Core.Prices.Statistic.ToPrice(first) : null;
        }

        return new HeldTradeFigures(fill, filledOn, stop, target) { Ended = ended, Cap = order?.Cap ?? (reader.IsDBNull(9) ? null : reader.GetInt32(9)) };
    }

    // ---- the operator's taken trades, written by a card's presses alone ----

    const string TakenColumns = PaperReads.TakenColumns;

    const string OpenTaken = "SELECT " + TakenColumns + " FROM taken_trade WHERE exit_date IS NULL AND ended_on IS NULL ORDER BY taken_at, ticker;";

    const string TakenOfStock = "SELECT " + TakenColumns + " FROM taken_trade WHERE ticker = $ticker ORDER BY taken_at;";

    const string EveryTaken = "SELECT " + TakenColumns + " FROM taken_trade ORDER BY taken_at, ticker;";

    const string CardTaken = "SELECT " + CardColumns + @" FROM decision_card
        WHERE index_code = $index AND session_date = $night AND family = $family AND ticker = $ticker;";

    const string OpenOfStock = "SELECT COUNT(*) FROM taken_trade WHERE ticker = $ticker AND exit_date IS NULL AND ended_on IS NULL;";

    const string InsertTaken = @"
        INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap, exit_price, exit_date, followed_through)
        VALUES ($ticker, $taken_at, $index, $family, $night, $sector, $fill, $fill_date, $provisional, $entered, $stop, $target, $trail, $cap, NULL, NULL, NULL);
    ";

    // From the 23.4 correction the operator's confirm on the marking page, one mark a row, a session marked already keeping
    // its first word.
    // see: The marking page proposes a mark for each unexplained jump and unsettled end from its evidence, and writes none without the operator's confirm
    const string InsertMark = @"
        INSERT OR IGNORE INTO session_mark (ticker, session_date, kind, says, ruled, run_id)
        VALUES ($ticker, $session, $kind, $says, $ruled, $run_id);";

    // From the 24.19 correction the operator's ruling on a history-ends mark the evidence leaves to them, a mark ruled once.
    // see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices
    const string InsertRuling = @"
        INSERT OR IGNORE INTO mark_ruling (ticker, session_date, ruling, filer, price, ruled_at)
        VALUES ($ticker, $session, $ruling, $filer, $price, $ruled_at);";

    // The operator's word on a loop proposal or a restore, the Loop page's presses' one write.
    // see: An approved change is applied by the night's own build on the index it was approved on alone
    const string InsertDecision = @"
        INSERT INTO loop_decision (run_id, index_code, family, proposal, decision, reason, decided_at)
        VALUES ($run_id, $index, $family, $proposal, $decision, $reason, $decided_at);";

    // From 24.23 the operator's word on a case for promotion, the case page's presses' one write.
    // see: A promotion swaps a running revision and its variant at the start of the next night that runs, each carrying its own record
    const string InsertPress = @"
        INSERT INTO promotion_press (index_code, family, variant, press, undoes, month, pressed_at)
        VALUES ($index, $family, $variant, $press, $undoes, $month, $pressed_at);";

    // The operator's word on selling at the take-profit during the day, the standing entry's one write.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    const string InsertTakeProfitWord = "INSERT INTO take_profit_decision (press, pressed_at) VALUES ($press, $pressed_at);";

    // From 24.39 the idea box's two writes, the words typed and a confirm of the line they were read into.
    // see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm
    const string InsertIdea = "INSERT INTO idea_box (words, pressed_at) VALUES ($words, $pressed_at) RETURNING id;";

    const string InsertConfirm = "INSERT INTO idea_box_confirm (press_id, line, confirmed_at) VALUES ($id, $line, $confirmed_at);";

    const string DeleteUnfollowed = @"
        DELETE FROM taken_trade
        WHERE ticker = $ticker AND taken_at = $taken_at AND followed_through IS NULL AND exit_date IS NULL;
    ";

    const string RecordExit = @"
        UPDATE taken_trade SET exit_price = $exit_price, exit_date = $exit_date
        WHERE ticker = $ticker AND taken_at = $taken_at AND exit_date IS NULL AND ended_on IS NULL AND fill_date <= $exit_date;
    ";

    const string TakenOne = "SELECT " + TakenColumns + " FROM taken_trade WHERE ticker = $ticker AND taken_at = $taken_at;";

    // Every trade the operator holds open, which a card's concentration line counts.
    public Task<IReadOnlyList<TakenTradeRow>> OpenTakenTradesAsync() => TakenAsync(OpenTaken, []);

    // A stock's taken trades, open and ended, which its cards draw.
    public Task<IReadOnlyList<TakenTradeRow>> TakenTradesOfAsync(string ticker) => TakenAsync(TakenOfStock, [("$ticker", ticker)]);

    // Every taken trade, which the cards a page draws read theirs from.
    public Task<IReadOnlyList<TakenTradeRow>> TakenTradesAsync() => TakenAsync(EveryTaken, []);

    const string TakenRecords = @"
        SELECT index_code, family, unit, won, lost, ended, open_trades, average,
               same_nights, rule_listed, rule_won, rule_lost, rule_ended, rule_average
        FROM taken_record ORDER BY index_code, family;
    ";

    // The operator's record of each family on each index, as the night's follower last wrote it.
    public async Task<IReadOnlyList<TakenRecordRow>> TakenRecordsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TakenRecords;

        var rows = new List<TakenRecordRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new TakenRecordRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.IsDBNull(7) ? null : reader.GetDouble(7),
                reader.GetInt32(8),
                reader.GetInt32(9),
                reader.GetInt32(10),
                reader.GetInt32(11),
                reader.GetInt32(12),
                reader.IsDBNull(13) ? null : reader.GetDouble(13)));
        }

        return rows;
    }

    // A trade taken from a card the night stored, read from the store and never from the press: its fill the price the
    // operator entered or, where none was, the plan's buy marked provisional until the next session's open replaces it,
    // dated the session after the pick's night unless the operator entered another. Refused for a card the store does
    // not hold, a card stating no buy, a fill at or under the stop, a fill dated before the session after the pick's
    // night or on a day that is no session on the exchange's calendar, and a stock already holding an open taken trade,
    // since the follower reads a trade only from its fill's own session after the night.
    // see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then
    public async Task<RequestWritten> TakeAsync(string index, DateOnly night, string family, string ticker, decimal? price, DateOnly? date)
    {
        var cards = await CardsAsync(CardTaken, [("$index", index), ("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("$family", family), ("$ticker", ticker)]);

        if (cards.Count == 0)
        {
            return new RequestWritten(false, $"{ticker} was not taken: no card of the {family} on {index} for {night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} is stored.");
        }

        var card = cards[0];

        if ((price ?? card.Entry) is not { } fill || fill <= 0m)
        {
            return new RequestWritten(false, $"{ticker} was not taken: its card states no buy, so enter the price you filled at.");
        }

        if (card.Stop is { } stop && fill <= stop)
        {
            return new RequestWritten(false, $"{ticker} was not taken: a fill of {fill.ToString(CultureInfo.InvariantCulture)} is at or under the stop of {stop.ToString(CultureInfo.InvariantCulture)}.");
        }

        var first = SessionAfter(card.Night);

        if (date is { } early && early < first)
        {
            return new RequestWritten(false, $"{ticker} was not taken: a fill dated {early.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} comes before {first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}, the session after the pick's night.");
        }

        if (date is { } entered && (entered > EquityBrief.Core.Bars.ExchangeClosures.CoveredThrough || !EquityBrief.Core.Bars.ExchangeClosures.IsSession(entered)))
        {
            return new RequestWritten(false, $"{ticker} was not taken: {entered.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} is no session on the exchange's calendar.");
        }

        await using var connection = Open();
        await using var transaction = (Microsoft.Data.Sqlite.SqliteTransaction)await connection.BeginTransactionAsync();
        await using var counting = connection.CreateCommand();

        counting.Transaction = transaction;
        counting.CommandText = OpenOfStock;
        counting.Parameters.AddWithValue("$ticker", ticker);

        if (Convert.ToInt32(await counting.ExecuteScalarAsync(), CultureInfo.InvariantCulture) > 0)
        {
            return new RequestWritten(false, $"{ticker} was not taken: you already hold an open trade in it, so record its exit first.");
        }

        await using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = InsertTaken;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$taken_at", clock.UtcNow.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$index", card.Index);
        command.Parameters.AddWithValue("$family", card.Family);
        command.Parameters.AddWithValue("$night", card.Night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$sector", (object?)card.Sector ?? DBNull.Value);
        command.Parameters.AddWithValue("$fill", fill.ToString(CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$fill_date", (date ?? first).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$provisional", price is null ? 1 : 0);
        command.Parameters.AddWithValue("$entered", price is null ? 0 : 1);
        command.Parameters.AddWithValue("$stop", (object?)card.Stop?.ToString(CultureInfo.InvariantCulture) ?? DBNull.Value);
        command.Parameters.AddWithValue("$target", (object?)card.Target?.ToString(CultureInfo.InvariantCulture) ?? DBNull.Value);
        command.Parameters.AddWithValue("$trail", (object?)card.Trail?.ToString(CultureInfo.InvariantCulture) ?? DBNull.Value);
        command.Parameters.AddWithValue("$cap", (object?)card.Cap ?? DBNull.Value);

        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();

        return new RequestWritten(true, price is null
            ? $"{ticker} is taken at the plan's buy of {fill.ToString(CultureInfo.InvariantCulture)}, provisional until the next session's open is stored."
            : $"{ticker} is taken at {fill.ToString(CultureInfo.InvariantCulture)}.");
    }

    // "Not taken": a taken trade removed, only before its first night has followed it and while it holds no exit.
    public async Task<RequestWritten> NotTakenAsync(string ticker, string takenAt) =>
        await ExecuteAsync(DeleteUnfollowed, [("$ticker", ticker), ("$taken_at", takenAt)]) == 1
            ? new RequestWritten(true, $"{ticker} is no longer taken.")
            : new RequestWritten(false, $"{ticker} was not removed: a night has followed it or its exit is recorded, so record its exit instead.");

    // The operator's own exit of an open taken trade, its price and its date, the one statement writing it refusing a
    // trade already exited, one the night's follower has ended and an exit dated before the fill, so a refusal writes
    // nothing and the trade read back says which.
    public async Task<RequestWritten> ExitAsync(string ticker, string takenAt, decimal price, DateOnly date)
    {
        var on = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (price <= 0m)
        {
            return new RequestWritten(false, $"{ticker}'s exit was not recorded: an exit price must be above nothing.");
        }

        if (await ExecuteAsync(RecordExit, [("$ticker", ticker), ("$taken_at", takenAt), ("$exit_price", price.ToString(CultureInfo.InvariantCulture)), ("$exit_date", on)]) == 1)
        {
            return new RequestWritten(true, $"{ticker}'s exit at {price.ToString(CultureInfo.InvariantCulture)} on {on} is recorded.");
        }

        return (await TakenAsync(TakenOne, [("$ticker", ticker), ("$taken_at", takenAt)])).SingleOrDefault() switch
        {
            { ExitDate: { } exited } => new RequestWritten(false, $"{ticker}'s exit was not recorded: its exit on {exited.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} is recorded already."),
            { EndedOn: { } ended } trade => new RequestWritten(false, $"{ticker}'s exit was not recorded: the night ended the trade by its rule's {trade.EndReason ?? "end"} on {ended.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}."),
            { FillDate: var filled } when date < filled => new RequestWritten(false, $"{ticker}'s exit was not recorded: an exit dated {on} comes before its fill on {filled.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}."),
            _ => new RequestWritten(false, $"{ticker}'s exit was not recorded: it holds no open taken trade of that time."),
        };
    }

    // The session after a night on the exchange's calendar.
    static DateOnly SessionAfter(DateOnly night)
    {
        var day = night.AddDays(1);

        while (!EquityBrief.Core.Bars.ExchangeClosures.IsSession(day))
        {
            day = day.AddDays(1);
        }

        return day;
    }

    async Task<int> ExecuteAsync(string sql, IReadOnlyList<(string Name, string Value)> parameters)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return await command.ExecuteNonQueryAsync();
    }

    async Task<IReadOnlyList<TakenTradeRow>> TakenAsync(string sql, IReadOnlyList<(string Name, string Value)> parameters)
    {
        await using var connection = Open();

        return await PaperReads.TakenAsync(connection, sql, parameters);
    }

    // ---- the S&P 400's and 600's nights, read one index at a time ----
    // see: Every page reads one index at a time chosen under Universe, and every figure names its index

    // How many members each index held on a session, which the Universe selector states beside each choice.
    const string MembersByIndexOn = @"
        SELECT index_code, COUNT(DISTINCT ticker) FROM membership
        WHERE (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session)
        GROUP BY index_code;
    ";

    public async Task<IReadOnlyDictionary<string, int>> MembersByIndexAsync(DateOnly session)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = MembersByIndexOn;
        command.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            counts[reader.GetString(0)] = reader.GetInt32(1);
        }

        return counts;
    }

    const string IndexNightsOf = "SELECT session_date FROM index_family_night WHERE index_code = $index ORDER BY session_date;";

    // The nights an index's families stored, oldest first.
    public async Task<IReadOnlyList<DateOnly>> IndexNightsAsync(string index)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexNightsOf;
        command.Parameters.AddWithValue("$index", index);

        var nights = new List<DateOnly>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            nights.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return nights;
    }

    const string IndexNightOn = @"
        SELECT index_code, session_date, members, breadth, market_open, settings, rebalanced, fault FROM index_family_night
        WHERE index_code = $index AND session_date = $on;
    ";

    const string IndexLastRebalanceOn = @"
        SELECT MAX(session_date) FROM index_family_night WHERE index_code = $index AND rebalanced = 1 AND session_date <= $on;
    ";

    // An index's night as its families stored it, with the failure that stopped it where its part of the night failed,
    // and none for a night they did not read.
    public Task<IndexNightRow?> IndexNightAsync(string index, DateOnly on) => Paper.IndexNightAsync(index, on);

    // The last session an index's sector heavyweights rebalanced on, on or before a night.
    public async Task<DateOnly?> IndexLastRebalanceAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexLastRebalanceOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync() is string last ? DateOnly.ParseExact(last, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    const string PulledBeforeTheYear = "SELECT EXISTS (SELECT 1 FROM pulled_bar WHERE session_date < $oldest);";

    // Whether the pulled history holds a session before the oldest day the store's year to a night keeps, which the night
    // reads the closes its year falls short by from.
    // see: A night's reading needing more closes than the store's year holds reads the sessions before it from the pulled history at the store's scale
    public async Task<bool> PulledBeforeTheYearAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PulledBeforeTheYear;
        command.Parameters.AddWithValue("$oldest", night.AddYears(-EquityBrief.Core.Bars.BarRetention.Years).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync() is long held && held == 1;
    }

    const string RuleNightsOn = @"
        SELECT index_code, session_date, family, rule, evaluated, listed, gates, stretch, mark, flagged, completed, sessions, source
        FROM rule_night
        WHERE index_code = $index AND session_date = $on
        ORDER BY family, rule;
    ";

    // Every standing rule's row on a night: how many it listed, its funnel and its stretch against its mark.
    // see: A card's stretch line counts its mark over past empty nights and draws none under thirty completed stretches
    public async Task<IReadOnlyList<RuleNightRow>> RuleNightsAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = RuleNightsOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<RuleNightRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new RuleNightRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4) == 1,
                reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetInt32(8),
                reader.GetInt32(9) == 1,
                reader.IsDBNull(10) ? null : reader.GetInt32(10),
                reader.IsDBNull(11) ? null : reader.GetInt32(11),
                reader.GetString(12)));
        }

        return rows;
    }

    // The picks every variant kept on a night: the swing filter's variants' own, and each registered breakout, drift or
    // index rule's list as its recorder kept it, each with its plan.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    const string RulePicksOn = @"
        SELECT rule, ticker, session_date, place, entry, stop, target, reward_to_risk, why FROM rule_pick
        WHERE index_code = $index AND session_date = $on
        UNION ALL
        SELECT candidate, ticker, session_date, place, entry, stop, target, reward_to_risk, '{}' FROM family_trade
        WHERE $index = 'GSPC' AND session_date = $on
        UNION ALL
        SELECT candidate, ticker, session_date, place, entry, stop, target, reward_to_risk, '{}' FROM index_rule_trade
        WHERE index_code = $index AND session_date = $on
        ORDER BY 1, 4;
    ";

    public async Task<IReadOnlyList<RulePickRow>> RulePicksAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = RulePicksOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<RulePickRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new RulePickRow(
                reader.GetString(0),
                reader.GetString(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetInt32(3),
                Money.FromStorage(reader.GetString(4)),
                Money.FromStorage(reader.GetString(5)),
                reader.IsDBNull(6) ? null : Money.FromStorage(reader.GetString(6)),
                reader.IsDBNull(7) ? null : reader.GetDouble(7),
                reader.GetString(8)));
        }

        return rows;
    }

    // Each version's answer on the S&P 500's members on a night as the shadow kept it: the breakout's and the drift's in
    // their family results and the swing filter's in its gate results, a row a version with no stock where it fired on
    // none, and a row a stock it fired on. No other index keeps a version's answers.
    // see: A version's line holds its qualifying stocks against the live rule's where the night stores both, and its picks against the live rule's picks where it does not
    const string VersionQualifiersOn = @"
        SELECT DISTINCT json_extract(c.value, '$.candidate'), CASE WHEN json_extract(c.value, '$.fired') THEN f.ticker END
        FROM family_result f, json_each(COALESCE(f.shadow, '{}'), '$.candidates') c
        WHERE $index = 'GSPC' AND f.session_date = $on
        UNION
        SELECT DISTINCT json_extract(c.value, '$.candidate'), CASE WHEN json_extract(c.value, '$.fired') THEN g.ticker END
        FROM gate_result g, json_each(COALESCE(g.shadow, '{}'), '$.candidates') c
        WHERE $index = 'GSPC' AND g.session_date = $on;
    ";

    // The stocks each version the night kept an answer for qualified on, none for a version that fired on none.
    public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> VersionQualifiersAsync(string index, DateOnly on) =>
        KeptAsync("version-qualifiers|" + index + "|" + on.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadVersionQualifiersAsync(index, on));

    async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> ReadVersionQualifiersAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = VersionQualifiersOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (reader.IsDBNull(0))
            {
                continue;
            }

            var stocks = rows.TryGetValue(reader.GetString(0), out var held) ? held : rows[reader.GetString(0)] = [];

            if (!reader.IsDBNull(1))
            {
                stocks.Add(reader.GetString(1));
            }
        }

        return rows.ToDictionary(row => row.Key, row => (IReadOnlyList<string>)[.. row.Value.Order(StringComparer.Ordinal)], StringComparer.Ordinal);
    }

    const string FormingRowsOn = @"
        SELECT rule, place, ticker, close, high, moves_under, volume_needed, volume, range_ratio, missing, next_earnings, forming
        FROM forming_row
        WHERE index_code = $index AND session_date = $on
        ORDER BY rule, place;
    ";

    // The members forming a breakout under each breakout rule on a night.
    // see: The forming list advises and never lists a stock
    public async Task<IReadOnlyList<FormingRow>> FormingRowsAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FormingRowsOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<FormingRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new FormingRow(
                reader.GetString(0),
                reader.GetInt32(1),
                reader.GetString(2),
                Money.FromStorage(reader.GetString(3)),
                Money.FromStorage(reader.GetString(4)),
                reader.GetDouble(5),
                reader.GetDouble(6),
                reader.GetDouble(7),
                reader.GetDouble(8),
                reader.GetString(9),
                reader.IsDBNull(10) ? null : DateOnly.ParseExact(reader.GetString(10), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetInt32(11)));
        }

        return rows;
    }

    const string IndexPicksOn = @"
        SELECT session_date, ticker, family, state, place, also, held_family, held_night, held_index
        FROM index_family_pick
        WHERE index_code = $index AND session_date = $on
        ORDER BY place IS NULL, place, family, ticker;
    ";

    // An index's list on a night: every stock a family passed, listed or held back, the listed ones first in the page's
    // order.
    public async Task<IReadOnlyList<FamilyPickRow>> IndexPicksAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexPicksOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<FamilyPickRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new FamilyPickRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(5)) ?? [],
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : DateOnly.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }

        return rows;
    }

    const string IndexResultsOn = @"
        SELECT ticker, family, passed, place, entry, stop, target, trail, cap, order_by, reason, gates
        FROM index_family_result
        WHERE index_code = $index AND session_date = $on
        ORDER BY family, place IS NULL, place, ticker;
    ";

    // Every member's answer under each of an index's families on a night.
    public async Task<IReadOnlyList<IndexResultRow>> IndexResultsAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexResultsOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<IndexResultRow>();

        await using var reader = await command.ExecuteReaderAsync();

        decimal? Price(int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

        while (await reader.ReadAsync())
        {
            rows.Add(new IndexResultRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt64(2) == 1,
                reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Price(4),
                Price(5),
                Price(6),
                Price(7),
                reader.IsDBNull(8) ? null : reader.GetInt32(8),
                reader.IsDBNull(9) ? null : reader.GetDouble(9),
                reader.IsDBNull(10) ? null : reader.GetString(10),
                reader.IsDBNull(11) ? null : reader.GetString(11)));
        }

        return rows;
    }

    // Every trade an index's list kept on or before a night, its end read only where it ended by the night.
    // From 19.10 its result is its fill's at the next session's open, with that fill.
    static readonly string IndexTradesUpTo = $@"
        SELECT t.index_code, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, t.target, t.trail, t.cap,
               CASE WHEN t.ended_on <= $on THEN t.ended_on END,
               CASE WHEN t.ended_on <= $on THEN f.result END,
               CASE WHEN t.ended_on <= $on THEN t.cost END,
               f.fill, f.reason,
               CASE WHEN t.ended_on <= $on THEN (SELECT b.close FROM bar b WHERE b.ticker = t.ticker AND b.session_date = t.ended_on) END,
               CASE WHEN f.sold_on <= $on THEN f.sale END
        FROM index_family_trade t
        {Filled("index_family_trade", "t", "t.index_code", "t.family", "session_date")}
        WHERE t.index_code = $index AND t.session_date <= $on
        ORDER BY t.session_date DESC, t.place, t.ticker;
    ";

    public async Task<IReadOnlyList<IndexTradeRow>> IndexTradesAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexTradesUpTo;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<IndexTradeRow>();

        await using var reader = await command.ExecuteReaderAsync();

        decimal? Price(int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

        while (await reader.ReadAsync())
        {
            rows.Add(new IndexTradeRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetInt32(4),
                Money.FromStorage(reader.GetString(5)),
                Money.FromStorage(reader.GetString(6)),
                Price(7),
                Price(8),
                reader.GetInt32(9),
                reader.IsDBNull(10) ? null : DateOnly.ParseExact(reader.GetString(10), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(11) ? null : reader.GetDouble(11),
                reader.IsDBNull(12) ? null : reader.GetDouble(12),
                Price(13),
                reader.IsDBNull(14) ? null : reader.GetString(14),
                Price(15),
                Price(16)));
        }

        return rows;
    }

    // Every holding an index's sector heavyweights bought on or before a night, its end read only where it ended by the
    // night, and from 19.10 its result and its size cut's at its fill at the next session's open, with that fill.
    static readonly string IndexHoldingsUpTo = $@"
        SELECT h.index_code, h.ticker, h.entered_on, h.sector, h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.ended_on <= $on THEN h.cost END,
               h.lead,
               CASE WHEN h.through = $on THEN h.growth END,
               f.fill,
               1,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.stop END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit_from END,
               CASE WHEN h.exit_added_on <= $on THEN h.exit_added_on END
        FROM index_heavyweight_holding h
        {Filled("index_heavyweight_holding", "h", "h.index_code", "''", "entered_on")}
        WHERE h.index_code = $index AND h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    public Task<IReadOnlyList<IndexHoldingRow>> IndexHoldingsAsync(string index, DateOnly on) =>
        HoldingRowsAsync(IndexHoldingsUpTo, ("$index", index), on);

    // Every holding a registered heavyweights rule of an index bought on or before a night, in its own book, its end read
    // only where it ended by the night; on the operator's answer of 2026-11-17 the live rule's with its stop, take-profit and
    // where it came from, and the night they were added at the rules restart where they were, a background version's not read.
    // see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step
    static readonly string IndexRuleHoldingsUpTo = $@"
        SELECT h.index_code, h.ticker, h.entered_on, h.sector, h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.ended_on <= $on THEN h.cost END,
               h.lead,
               CASE WHEN h.through = $on THEN h.growth END,
               f.fill,
               CASE WHEN h.candidate LIKE '{EquityBrief.Core.Candidates.FamilyRecords.LivePrefix}%' THEN 1 ELSE 0 END,
               CASE WHEN h.candidate LIKE '{EquityBrief.Core.Candidates.FamilyRecords.LivePrefix}%' AND (h.exit_added_on IS NULL OR h.exit_added_on <= $on) THEN h.stop END,
               CASE WHEN h.candidate LIKE '{EquityBrief.Core.Candidates.FamilyRecords.LivePrefix}%' AND (h.exit_added_on IS NULL OR h.exit_added_on <= $on) THEN h.take_profit END,
               CASE WHEN h.candidate LIKE '{EquityBrief.Core.Candidates.FamilyRecords.LivePrefix}%' AND (h.exit_added_on IS NULL OR h.exit_added_on <= $on) THEN h.take_profit_from END,
               CASE WHEN h.candidate LIKE '{EquityBrief.Core.Candidates.FamilyRecords.LivePrefix}%' AND h.exit_added_on <= $on THEN h.exit_added_on END
        FROM index_heavyweight_rule_holding h
        {Filled("index_heavyweight_rule_holding", "h", "h.index_code", "h.candidate", "entered_on")}
        WHERE h.candidate = $candidate AND h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    public Task<IReadOnlyList<IndexHoldingRow>> IndexRuleHoldingsAsync(string candidate, DateOnly on) =>
        HoldingRowsAsync(IndexRuleHoldingsUpTo, ("$candidate", candidate), on);

    // The last session a registered heavyweights rule's own book rebalanced on, on or before a night.
    const string IndexRuleLastRebalanceOn = "SELECT MAX(session_date) FROM index_heavyweight_rule_night WHERE candidate = $candidate AND session_date <= $on;";

    public async Task<DateOnly?> IndexRuleLastRebalanceAsync(string candidate, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexRuleLastRebalanceOn;
        command.Parameters.AddWithValue("$candidate", candidate);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync() is string last ? DateOnly.ParseExact(last, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    // An open holding's growth carried from its fill rather than its buy's close: its growth less the gap over that close,
    // so its return so far is the one a holding bought at the open has made; none before it is filled.
    // see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
    static double? GrowthAtFill(double? growth, double? gap) =>
        growth is { } carried && gap is { } moved ? carried - moved : null;

    async Task<IReadOnlyList<IndexHoldingRow>> HoldingRowsAsync(string sql, (string Name, string Value) owner, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.Parameters.AddWithValue(owner.Name, owner.Value);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<IndexHoldingRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var entry = Money.FromStorage(reader.GetString(4));
            decimal? fill = reader.IsDBNull(13) ? null : Money.FromStorage(reader.GetString(13));

            rows.Add(new IndexHoldingRow(
                reader.GetString(0),
                reader.GetString(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(3),
                entry,
                reader.IsDBNull(5) ? null : DateOnly.ParseExact(reader.GetString(5), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(6) ? null : Money.FromStorage(reader.GetString(6)),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetDouble(8),
                reader.IsDBNull(9) ? null : reader.GetDouble(9),
                reader.IsDBNull(10) ? null : reader.GetDouble(10),
                reader.IsDBNull(11) ? null : reader.GetDouble(11),
                GrowthAtFill(reader.IsDBNull(12) ? null : reader.GetDouble(12), fill is { } bought && entry > 0m ? EquityBrief.Core.Prices.Statistic.FromRatio((bought - entry) / entry) : null),
                fill) { Exit = ExitOf(reader, 14) });
        }

        return rows;
    }

    // A holding's stop and take-profit read from the column given on, the flag saying whether its book's exits are read first.
    static HoldingExit ExitOf(Microsoft.Data.Sqlite.SqliteDataReader reader, int at) =>
        reader.GetInt32(at) == 0
            ? HoldingExit.None
            : new HoldingExit(
                true,
                reader.IsDBNull(at + 1) ? null : Money.FromStorage(reader.GetString(at + 1)),
                reader.IsDBNull(at + 2) ? null : Money.FromStorage(reader.GetString(at + 2)),
                reader.IsDBNull(at + 3) ? null : reader.GetString(at + 3),
                reader.IsDBNull(at + 4) ? null : DateOnly.ParseExact(reader.GetString(at + 4), "yyyy-MM-dd", CultureInfo.InvariantCulture));

    // Each of an index's holdings open on a night, its close there and its 200-session average there.
    const string IndexHoldingClosesOn = @"
        SELECT h.ticker, b.close, i.value
        FROM (SELECT DISTINCT ticker FROM index_heavyweight_holding WHERE index_code = $index AND entered_on <= $on AND (ended_on IS NULL OR ended_on > $on)) h
        LEFT JOIN bar b ON b.ticker = h.ticker AND b.session_date = $on
        LEFT JOIN indicator i ON i.ticker = h.ticker AND i.session_date = $on AND i.name = $average
        ORDER BY h.ticker;
    ";

    public Task<IReadOnlyList<HeavyweightCloseRow>> IndexHoldingClosesAsync(string index, DateOnly on) =>
        HoldingClosesAsync(IndexHoldingClosesOn, ("$index", index), on);

    // Each of a registered heavyweights rule's holdings open on a night in its own book, its close there and its
    // 200-session average there.
    const string IndexRuleHoldingClosesOn = @"
        SELECT h.ticker, b.close, i.value
        FROM (SELECT DISTINCT ticker FROM index_heavyweight_rule_holding WHERE candidate = $candidate AND entered_on <= $on AND (ended_on IS NULL OR ended_on > $on)) h
        LEFT JOIN bar b ON b.ticker = h.ticker AND b.session_date = $on
        LEFT JOIN indicator i ON i.ticker = h.ticker AND i.session_date = $on AND i.name = $average
        ORDER BY h.ticker;
    ";

    public Task<IReadOnlyList<HeavyweightCloseRow>> IndexRuleHoldingClosesAsync(string candidate, DateOnly on) =>
        HoldingClosesAsync(IndexRuleHoldingClosesOn, ("$candidate", candidate), on);

    async Task<IReadOnlyList<HeavyweightCloseRow>> HoldingClosesAsync(string sql, (string Name, string Value) owner, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.Parameters.AddWithValue(owner.Name, owner.Value);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$average", EquityBrief.Core.Indicators.IndicatorSeries.Sma200);

        var rows = new List<HeavyweightCloseRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new HeavyweightCloseRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : Money.FromStorage(reader.GetString(1)),
                reader.IsDBNull(2) ? null : reader.GetDouble(2)));
        }

        return rows;
    }

    // Each member of an index on a night with the company its membership row names, and its close on the night.
    const string IndexMembersOn = @"
        SELECT m.ticker,
               COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = m.ticker), titled((SELECT n.name FROM membership n WHERE n.ticker = m.ticker AND n.name IS NOT NULL ORDER BY n.joined DESC LIMIT 1))),
               b.close
        FROM (SELECT DISTINCT ticker FROM membership
              WHERE index_code = $index AND (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session)) m
        LEFT JOIN bar b ON b.ticker = m.ticker AND b.session_date = $session
        ORDER BY m.ticker;
    ";

    public async Task<IReadOnlyList<(string Ticker, string? Company, decimal? Close)>> IndexMembersAsync(string index, DateOnly session)
    {
        var traded = await TradedThenAsync(session);

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexMembersOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<(string, string?, decimal?)>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);

            rows.Add((ticker, reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : traded.GetValueOrDefault(ticker, TradedThen.AsStored).Price(Money.FromStorage(reader.GetString(2)))));
        }

        return rows;
    }

    // Every trade a registered family rule kept up to a night, with its result where it had ended by the night,
    // its benchmark where written and the cap its benchmark waits on; and every holding a registered sector
    // heavyweights rule kept, read at the session it ended where it ended by the night, since its holding counts in
    // the block it ends in, and at its buy while open, with its size cut's return as its benchmark and no cap. The
    // name is not read: a rule's record is over its trades' edges and the sessions they count on.
    // see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut
    // From 19.10 each result and benchmark is its fill's at the next session's open.
    static readonly string FamilyTradesUpTo = $@"
        SELECT t.candidate, t.session_date,
               CASE WHEN t.ended_on <= $on THEN t.ended_on END,
               CASE WHEN t.ended_on <= $on THEN f.result END,
               CASE WHEN t.ended_on <= $on THEN f.benchmark END,
               t.cap,
               CASE WHEN t.ended_on <= $on THEN t.cost END
        FROM family_trade t
        {Filled("family_trade", "t", "'GSPC'", "t.candidate", "session_date")}
        WHERE t.session_date <= $on
        UNION ALL
        SELECT h.candidate, CASE WHEN h.ended_on <= $on THEN h.ended_on ELSE h.entered_on END,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               0,
               NULL
        FROM heavyweight_rule_holding h
        {Filled("heavyweight_rule_holding", "h", "'GSPC'", "h.candidate", "entered_on")}
        WHERE h.entered_on <= $on
        ORDER BY 1, 2;
    ";

    // The trades every registered family rule kept up to a night, which each rule's record is read over, a trade
    // that ended after the night read as still open on it. A benchmark is read only once the trade's cap's
    // sessions after its listing have passed by the night, which is when the recorder writes it, so a trade
    // stopped out before the night while its cap still ran is not decided on that night's page whatever a later
    // night wrote.
    // see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end
    public async Task<IReadOnlyList<EquityBrief.Core.Candidates.FamilyTradeRow>> FamilyTradesAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FamilyTradesUpTo;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<EquityBrief.Core.Candidates.FamilyTradeRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var listed = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            rows.Add(new EquityBrief.Core.Candidates.FamilyTradeRow(
                reader.GetString(0),
                listed,
                reader.IsDBNull(2) ? null : DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(3) ? null : reader.GetDouble(3),
                reader.IsDBNull(4) || !EquityBrief.Core.Returns.Blocks.Closed(listed, on, reader.GetInt32(5)) ? null : reader.GetDouble(4),
                reader.IsDBNull(6) ? null : reader.GetDouble(6)));
        }

        return rows;
    }

    // Each registered heavyweights rule's holdings beside them, read as the S&P 500's are: by the session a holding ended
    // on, or bought on while open, its size cut's return its benchmark and no cap.
    static readonly string IndexRuleTradesUpTo = $@"
        SELECT t.candidate, t.session_date,
               CASE WHEN t.ended_on <= $on THEN t.ended_on END,
               CASE WHEN t.ended_on <= $on THEN f.result END,
               CASE WHEN t.ended_on <= $on THEN f.benchmark END,
               t.cap,
               CASE WHEN t.ended_on <= $on THEN t.cost END
        FROM index_rule_trade t
        {Filled("index_rule_trade", "t", "t.index_code", "t.candidate", "session_date")}
        WHERE t.index_code = $index AND t.session_date <= $on
        UNION ALL
        SELECT h.candidate, CASE WHEN h.ended_on <= $on THEN h.ended_on ELSE h.entered_on END,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               0,
               CASE WHEN h.ended_on <= $on THEN h.cost END
        FROM index_heavyweight_rule_holding h
        {Filled("index_heavyweight_rule_holding", "h", "h.index_code", "h.candidate", "entered_on")}
        WHERE h.index_code = $index AND h.entered_on <= $on
        ORDER BY 1, 2;
    ";

    // The trades every registered rule of an index's swing families kept up to a night, each one's result read after its
    // own round trip, the one figure such a rule's record is read by, and a trade that ended after the night read as
    // still open on it; a benchmark read only once the trade's cap's sessions have passed by the night, when the index
    // families write it.
    // see: A 400 or 600 trade pays the published effective spread for its size and price, and its pass tests read the edge after it
    public async Task<IReadOnlyList<EquityBrief.Core.Candidates.FamilyTradeRow>> IndexRuleTradesAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexRuleTradesUpTo;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<EquityBrief.Core.Candidates.FamilyTradeRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var listed = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            double? result = reader.IsDBNull(3) ? null : reader.GetDouble(3) - (reader.IsDBNull(6) ? 0 : reader.GetDouble(6));

            rows.Add(new EquityBrief.Core.Candidates.FamilyTradeRow(
                reader.GetString(0),
                listed,
                reader.IsDBNull(2) ? null : DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                result,
                reader.IsDBNull(4) || !EquityBrief.Core.Returns.Blocks.Closed(listed, on, reader.GetInt32(5)) ? null : reader.GetDouble(4)));
        }

        return rows;
    }

    // Every holding the sector heavyweights bought on or before a night, its end read only where it ended by the
    // night, so a holding that ended after it is read as open on it.
    static readonly string HeavyweightHoldingsUpTo = $@"
        SELECT h.ticker, h.entered_on, h.sector, COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = h.ticker), titled(h.company)), h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.through = $on THEN h.growth END,
               f.fill,
               1,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.stop END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit_from END,
               CASE WHEN h.exit_added_on <= $on THEN h.exit_added_on END
        FROM heavyweight_holding h
        {Filled("heavyweight_holding", "h", "'GSPC'", "''", "entered_on")}
        WHERE h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    // The sector heavyweights' holdings as of a night, which tonight's card and a name's page read.
    // see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need
    // A registered heavyweights rule's own book as of a night, read as the page's book is, which its card draws when the
    // card's selector chooses it.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    static readonly string HeavyweightRuleHoldingsUpTo = $@"
        SELECT h.ticker, h.entered_on, h.sector, COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = h.ticker), titled(h.company)), h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.through = $on THEN h.growth END,
               f.fill,
               0, NULL, NULL, NULL, NULL
        FROM heavyweight_rule_holding h
        {Filled("heavyweight_rule_holding", "h", "'GSPC'", "h.candidate", "entered_on")}
        WHERE h.candidate = $candidate AND h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    const string HeavyweightRuleReadOn = @"
        SELECT session_date, sector, place, ticker, COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = heavyweight_rule_night.ticker), titled(company)), company_value, look_back, sector_return, lead, trend, leader, beta
        FROM heavyweight_rule_night
        WHERE candidate = $candidate AND session_date = (SELECT MAX(session_date) FROM heavyweight_rule_night WHERE candidate = $candidate AND session_date <= $on)
        ORDER BY sector, place;
    ";

    const string HeavyweightRuleClosesOn = @"
        SELECT h.ticker, b.close, i.value
        FROM (SELECT DISTINCT ticker FROM heavyweight_rule_holding WHERE candidate = $candidate AND entered_on <= $on AND (ended_on IS NULL OR ended_on > $on)) h
        LEFT JOIN bar b ON b.ticker = h.ticker AND b.session_date = $on
        LEFT JOIN indicator i ON i.ticker = h.ticker AND i.session_date = $on AND i.name = $average
        ORDER BY h.ticker;
    ";

    public async Task<IReadOnlyList<HeavyweightHoldingRow>> HeavyweightHoldingsAsync(DateOnly on, string? candidate = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = candidate is null ? HeavyweightHoldingsUpTo : HeavyweightRuleHoldingsUpTo;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        if (candidate is not null)
        {
            command.Parameters.AddWithValue("$candidate", candidate);
        }

        var rows = new List<HeavyweightHoldingRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var entry = Money.FromStorage(reader.GetString(4));
            decimal? fill = reader.IsDBNull(11) ? null : Money.FromStorage(reader.GetString(11));

            rows.Add(new HeavyweightHoldingRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                entry,
                reader.IsDBNull(5) ? null : DateOnly.ParseExact(reader.GetString(5), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(6) ? null : Money.FromStorage(reader.GetString(6)),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetDouble(8),
                reader.IsDBNull(9) ? null : reader.GetDouble(9),
                GrowthAtFill(reader.IsDBNull(10) ? null : reader.GetDouble(10), fill is { } bought && entry > 0m ? EquityBrief.Core.Prices.Statistic.FromRatio((bought - entry) / entry) : null),
                fill) { Exit = ExitOf(reader, 12) });
        }

        return rows;
    }

    // The book's reading at its last rebalance on or before a night, a sector at a time in order of value.
    const string HeavyweightReadOn = @"
        SELECT session_date, sector, place, ticker, COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = heavyweight_night.ticker), titled(company)), company_value, look_back, sector_return, lead, trend, leader, beta
        FROM heavyweight_night
        WHERE session_date = (SELECT MAX(session_date) FROM heavyweight_night WHERE session_date <= $on)
        ORDER BY sector, place;
    ";

    // The sector heavyweights' last rebalance on or before a night: each sector's largest companies as the book read
    // them, and nothing where the book read none by the night.
    public async Task<IReadOnlyList<HeavyweightReadRow>> HeavyweightReadAsync(DateOnly on, string? candidate = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = candidate is null ? HeavyweightReadOn : HeavyweightRuleReadOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        if (candidate is not null)
        {
            command.Parameters.AddWithValue("$candidate", candidate);
        }

        var rows = new List<HeavyweightReadRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new HeavyweightReadRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3),
                reader.GetString(4),
                Money.FromStorage(reader.GetString(5)),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.IsDBNull(7) ? null : reader.GetDouble(7),
                reader.IsDBNull(8) ? null : reader.GetDouble(8),
                reader.GetInt32(9) == 1,
                reader.GetInt32(10) == 1,
                reader.IsDBNull(11) ? null : reader.GetDouble(11)));
        }

        return rows;
    }

    // Each holding open on a night, its close there and its 200-session average there.
    const string HeavyweightClosesOn = @"
        SELECT h.ticker, b.close, i.value
        FROM (SELECT DISTINCT ticker FROM heavyweight_holding WHERE entered_on <= $on AND (ended_on IS NULL OR ended_on > $on)) h
        LEFT JOIN bar b ON b.ticker = h.ticker AND b.session_date = $on
        LEFT JOIN indicator i ON i.ticker = h.ticker AND i.session_date = $on AND i.name = $average
        ORDER BY h.ticker;
    ";

    // Where each holding open on a night closed against its 200-session average, which its row on the card states.
    public async Task<IReadOnlyList<HeavyweightCloseRow>> HeavyweightClosesAsync(DateOnly on, string? candidate = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = candidate is null ? HeavyweightClosesOn : HeavyweightRuleClosesOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$average", EquityBrief.Core.Indicators.IndicatorSeries.Sma200);

        if (candidate is not null)
        {
            command.Parameters.AddWithValue("$candidate", candidate);
        }

        var rows = new List<HeavyweightCloseRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new HeavyweightCloseRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : Money.FromStorage(reader.GetString(1)),
                reader.IsDBNull(2) ? null : reader.GetDouble(2)));
        }

        return rows;
    }

    const string FamilyResultsOn = @"
        SELECT session_date, ticker, family, passed, missed, place, entry, stop, target, order_by, exclusions, gates
        FROM family_result
        WHERE session_date = $on
        ORDER BY family, place IS NULL, place, ticker;
    ";

    // Every member's answer under each setup family but the pullback on one night, a family at a time and
    // the names it passed first in its own order. A night the family evaluator did not run for holds none.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    public async Task<IReadOnlyList<FamilyResultRow>> FamilyResultsAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FamilyResultsOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<FamilyResultRow>();

        await using var reader = await command.ExecuteReaderAsync();

        decimal? Price(int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

        while (await reader.ReadAsync())
        {
            rows.Add(new FamilyResultRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt64(3) == 1,
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                Price(6),
                Price(7),
                Price(8),
                reader.IsDBNull(9) ? null : reader.GetDouble(9),
                System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(10)) ?? [],
                reader.GetString(11)));
        }

        return rows;
    }

    // Every member's readings of its reported quarters on one night, and none on a night the readings did
    // not run for.
    // see: Four readings of a member's reported quarters are worked out every night by rules the measured split settled, and its state is read from sales and operating margin alone
    public Task<IReadOnlyList<FundamentalReadingRow>> FundamentalReadingsAsync(DateOnly on) =>
        KeptAsync("fundamental-readings|" + on.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadFundamentalReadingsAsync(on));

    async Task<IReadOnlyList<FundamentalReadingRow>> ReadFundamentalReadingsAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ReadingsOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<FundamentalReadingRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(ReadingRow(reader));
        }

        return rows;
    }

    // One member's readings on the newest night at or before the one asked for, or its newest.
    public Task<FundamentalReadingRow?> FundamentalReadingAsync(string ticker, DateOnly? on = null) =>
        OnceAsync("fundamental-reading", [ticker, on], () => ReadFundamentalReadingAsync(ticker, on));

    async Task<FundamentalReadingRow?> ReadFundamentalReadingAsync(string ticker, DateOnly? on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ReadingForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", (on ?? DateOnly.MaxValue).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() ? ReadingRow(reader) : null;
    }

    static FundamentalReadingRow ReadingRow(Microsoft.Data.Sqlite.SqliteDataReader reader)
    {
        DateOnly? Day(int at) => reader.IsDBNull(at) ? null : DateOnly.ParseExact(reader.GetString(at), "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return new FundamentalReadingRow(
            reader.GetString(0),
            DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            reader.GetString(2),
            Day(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            Day(5),
            reader.GetString(6));
    }

    // The quarters one fetch stored for a member, newest first, with the dates each was filed and reported on.
    public async Task<IReadOnlyList<QuarterDatesRow>> QuartersOfAFetchAsync(string ticker, string fetchedAt)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = QuartersOfAFetch;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$fetched_at", fetchedAt);

        return await QuarterDatesAsync(command);
    }

    // The quarters of a member's newest fetch on or before a night, which the night's own readings ran before where the
    // night fetched them.
    // see: A page names a company's newest report from the night its quarter is stored, which the night's readings ran before
    public async Task<IReadOnlyList<QuarterDatesRow>> QuartersToTheNightAsync(string ticker, DateOnly? on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = QuartersOfTheNewestFetch;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(on));

        return await QuarterDatesAsync(command);
    }

    static async Task<IReadOnlyList<QuarterDatesRow>> QuarterDatesAsync(Microsoft.Data.Sqlite.SqliteCommand command)
    {
        var rows = new List<QuarterDatesRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            DateOnly? Day(int at) => reader.IsDBNull(at) ? null : DateOnly.ParseExact(reader.GetString(at), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            rows.Add(new QuarterDatesRow(Day(0)!.Value, Day(1), Day(2)));
        }

        return rows;
    }

    static GateResultRow GateRow(Microsoft.Data.Sqlite.SqliteDataReader reader)
    {
        double? Real(int at) => reader.IsDBNull(at) ? null : reader.GetDouble(at);

        decimal? Price(int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

        return new GateResultRow(
            reader.GetString(0),
            DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            reader.GetString(2),
            reader.GetInt32(3) == 1,
            reader.GetInt32(4) == 1,
            reader.GetInt32(5) == 1,
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.GetInt32(7) == 1,
            reader.IsDBNull(8) ? null : reader.GetInt32(8) == 1,
            reader.GetInt32(9) == 1,
            Real(10),
            Real(11),
            Price(12),
            Price(13),
            Price(14),
            Real(15),
            Real(16),
            System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(17)) ?? [],
            reader.GetInt32(18) == 1,
            reader.IsDBNull(19) ? null : reader.GetInt32(19),
            Real(20),
            reader.IsDBNull(21) ? null : reader.GetInt32(21),
            reader.GetString(22),
            Price(23),
            Price(24),
            Real(25),
            Real(26));
    }

    // The night's market reading, and none where the night stored none.
    public async Task<MarketReadingRow?> MarketReadingAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = MarketReadingOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new MarketReadingRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.IsDBNull(4) ? null : reader.GetDouble(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.IsDBNull(7) ? null : reader.GetDouble(7),
                reader.GetInt32(8),
                reader.IsDBNull(9) ? null : reader.GetDouble(9))
            : null;
    }

    // Each name's close and 200-day average on the sessions up to a night, newest first, over as
    // many sessions as the line draws: the rows the breadth line is counted from.
    // Every name holding a close on the session, with its average where it holds one, so a session on
    // which fewer than half hold an average reads none, by the swing readings' own rule.
    // The sessions are read off the name's index newest first, each asked for its first row holding a value, and the read
    // ends at the first session holding none once one has held one: a stock's average holds a value from its 200th stored
    // session on, so the sessions holding one run back from the newest without a gap. Each session's averages are read off
    // the name's index, where a night's rows lie together, and the closes in the order the bars lie, and each close is
    // matched to its average in memory, so no read walks the bars or the indicators a row at a time.
    // see: The pages' slowest reads after the night come off five more indexes that no rule or night reads
    // see: A page's index names no column the night writes again on rows it already holds
    const string SessionsOfTheAverageUpTo = @"
        SELECT DISTINCT session_date FROM indicator
        WHERE name = $average AND session_date <= $on AND session_date <> ''
        ORDER BY session_date DESC;
    ";

    const string AverageHeldOn = @"
        SELECT 1 FROM indicator
        WHERE name = $average AND session_date = $session AND session_date <> '' AND value IS NOT NULL
        LIMIT 1;
    ";

    const string AveragesOnSessions = @"
        SELECT ticker, session_date, value FROM indicator
        WHERE name = $average AND session_date IN (SELECT value FROM json_each($sessions)) AND session_date <> '' AND value IS NOT NULL;
    ";

    const string ClosesOnSessions = @"
        SELECT ticker, session_date, close FROM bar NOT INDEXED
        WHERE session_date IN (SELECT value FROM json_each($sessions));
    ";

    const string SettingsOfVersion = "SELECT settings FROM filter_version WHERE version = $version;";

    // Each candidate's answer on each name-night up to a night where it picked the name or the live list
    // did, with the answer's gate values: the rows the Run page's comparison and its versions' counts read.
    // A replayed row carries no shadow and is read by nothing here.
    const string ShadowPicksUpTo = @"
        SELECT g.session_date, g.ticker, g.passed, json_extract(c.value, '$.candidate'), json_extract(c.value, '$.fired'), json_extract(c.value, '$.values')
        FROM gate_result g, json_each(COALESCE(g.shadow, '{}'), '$.candidates') c
        WHERE g.session_date <= $on AND (json_extract(c.value, '$.fired') = 1 OR g.passed = 1)
        ORDER BY g.session_date, g.ticker;
    ";

    const string EvaluatedOn = @"
        SELECT DISTINCT json_extract(c.value, '$.candidate')
        FROM gate_result g, json_each(COALESCE(g.shadow, '{}'), '$.candidates') c
        WHERE g.session_date = $on;
    ";

    // Every candidate's picks and the live list's up to a night, as the shadow column stored them.
    // see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
    public Task<IReadOnlyList<ShadowPickRow>> ShadowPicksAsync(DateOnly on) =>
        KeptAsync("shadow-picks|" + on.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadShadowPicksAsync(on));

    async Task<IReadOnlyList<ShadowPickRow>> ReadShadowPicksAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ShadowPicksUpTo;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<ShadowPickRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new ShadowPickRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(1),
                reader.GetInt32(2) == 1,
                reader.GetString(3),
                !reader.IsDBNull(4) && reader.GetInt32(4) == 1,
                reader.IsDBNull(5) ? "{}" : reader.GetString(5)));
        }

        return rows;
    }

    // The candidates a night evaluated, which a comparison names before it says a version picked nobody.
    public async Task<IReadOnlySet<string>> EvaluatedOnAsync(DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = EvaluatedOn;
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var evaluated = new HashSet<string>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            evaluated.Add(reader.GetString(0));
        }

        return evaluated;
    }

    // The breadth over the sessions up to a night that the store holds 200-day averages for, each
    // counted by the swing readings' own rule over the names holding a close and the average that
    // session, oldest first; fewer than asked for where the store holds fewer.
    // see: The market on the Run page is named in one word by a stated rule that moves no gate
    public Task<IReadOnlyList<BreadthPoint>> BreadthLineAsync(DateOnly on, int sessions) =>
        KeptAsync(string.Create(CultureInfo.InvariantCulture, $"breadth-line|{on.DayNumber}|{sessions}"), () => ReadBreadthLineAsync(on, sessions));

    async Task<IReadOnlyList<BreadthPoint>> ReadBreadthLineAsync(DateOnly on, int sessions)
    {
        await using var connection = Open();

        var average = "sma" + EquityBrief.Core.Filter.SwingReadings.BreadthAverageSessions.ToString(CultureInfo.InvariantCulture);
        var nights = new List<string>();
        var averaged = new List<string>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SessionsOfTheAverageUpTo;
            command.Parameters.AddWithValue("$average", average);
            command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                nights.Add(reader.GetString(0));
            }
        }

        await using (var probe = connection.CreateCommand())
        {
            probe.CommandText = AverageHeldOn;
            probe.Parameters.AddWithValue("$average", average);
            var night = probe.Parameters.AddWithValue("$session", string.Empty);

            foreach (var session in nights)
            {
                if (averaged.Count == sessions)
                {
                    break;
                }

                night.Value = session;

                if (await probe.ExecuteScalarAsync() is not null)
                {
                    averaged.Add(session);
                }
                else if (averaged.Count > 0)
                {
                    break;
                }
            }
        }

        var list = System.Text.Json.JsonSerializer.Serialize(averaged);
        var averages = new Dictionary<(string Ticker, string Session), double>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = AveragesOnSessions;
            command.Parameters.AddWithValue("$average", average);
            command.Parameters.AddWithValue("$sessions", list);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                averages[(reader.GetString(0), reader.GetString(1))] = reader.GetDouble(2);
            }
        }

        var held = new SortedDictionary<DateOnly, (int Closes, List<(decimal Close, double Average)> Pairs)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = ClosesOnSessions;
            command.Parameters.AddWithValue("$sessions", list);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var day = reader.GetString(1);
                var session = DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var (closes, pairs) = held.TryGetValue(session, out var found) ? found : (0, new List<(decimal Close, double Average)>());

                if (averages.TryGetValue((reader.GetString(0), day), out var value))
                {
                    pairs.Add((Money.FromStorage(reader.GetString(2)), value));
                }

                held[session] = (closes + 1, pairs);
            }
        }

        return
        [
            .. held
                .Select(pair => (pair.Key, Breadth: EquityBrief.Core.Filter.SwingReadings.BreadthOf(pair.Value.Closes, pair.Value.Pairs)))
                .Where(point => point.Breadth.Share is not null)
                .Select(point => new BreadthPoint(point.Key, point.Breadth.Share!.Value, point.Breadth.Counted)),
        ];
    }

    // The settings a filter version holds, and none for a version the register never opened, which is
    // how a night run on section 17's proposed values and a replayed session read.
    public async Task<string?> FilterSettingsAsync(string version)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SettingsOfVersion;
        command.Parameters.AddWithValue("$version", version);

        return await command.ExecuteScalarAsync() as string;
    }

    // Whether a member's trigger event happened on each session up to a night, newest first, off every result
    // the store holds for it, the replayed sessions among them, since those are what the trigger's arrival
    // reads: what "Close to a buy point" reads how many sessions before the night a missed trigger first
    // fired from. A session whose bars could not say is none.
    // see: A member that missed exactly one gate and no exclusion is drawn close to a buy point nearest first, and recommends nothing
    public async Task<IReadOnlyList<bool?>> TriggerEventsAsync(string ticker, DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TriggerEventsUpTo;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var events = new List<bool?>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            events.Add(reader.IsDBNull(0) ? null : reader.GetInt64(0) == 1);
        }

        return events;
    }

    const string TriggerEventsUpTo = "SELECT trigger_event FROM gate_result WHERE ticker = $ticker AND session_date <= $on ORDER BY session_date DESC;";

    // Every name's two readings for the peers table, one row per name, as the annotator last
    // wrote them.
    public Task<IReadOnlyList<PeerReadingRow>> PeerReadingsAsync() =>
        OnceAsync("peer-readings", [], ReadPeerReadingsAsync);

    async Task<IReadOnlyList<PeerReadingRow>> ReadPeerReadingsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = EveryPeerReading;

        var rows = new List<PeerReadingRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new PeerReadingRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                Money.FromStorage(reader.GetString(4)),
                reader.GetDouble(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }

        return rows;
    }

    // The stored closes of the names given, each name's in session order.
    public async Task<IReadOnlyList<CloseRow>> ClosesAsync(IReadOnlyList<string> tickers)
    {
        if (tickers.Count == 0)
        {
            return [];
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ClosesOfNames;
        command.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(tickers));

        var rows = new List<CloseRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new CloseRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Money.FromStorage(reader.GetString(2))));
        }

        return rows;
    }

    // The index on the night the page shows, for the reason `StaleNamesAsync`
    // gives.
    string OnNight(DateOnly? night) =>
        (night ?? clock.SessionDateAt(clock.UtcNow)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // From 24.56 an index's members on a night read once until the store is next written: a stock's page asked for them up to
    // four times, and Home, Plans and the universe list once each.
    public Task<IReadOnlyList<UniverseRow>> UniverseAsync(string indexCode, DateOnly? night = null)
    {
        var day = night ?? clock.SessionDateAt(clock.UtcNow);

        return KeptAsync("universe|" + indexCode + "|" + day.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadUniverseAsync(indexCode, day));
    }

    async Task<IReadOnlyList<UniverseRow>> ReadUniverseAsync(string indexCode, DateOnly? night)
    {
        await using var connection = Open();

        var support = new Dictionary<string, (decimal Edge, decimal Far)>(StringComparer.Ordinal);
        var resistance = new Dictionary<string, (decimal Edge, decimal Far)>(StringComparer.Ordinal);

        await using (var bands = connection.CreateCommand())
        {
            bands.CommandText = ImmediateBands;
            bands.Parameters.AddWithValue("$on", On(night));

            await using var marked = await bands.ExecuteReaderAsync();

            while (await marked.ReadAsync())
            {
                var name = marked.GetString(0);
                var low = Money.FromStorage(marked.GetString(2));
                var high = Money.FromStorage(marked.GetString(3));

                // The nearest support is the highest of them and the nearest
                // resistance the lowest, which is the rule the builder marked
                // them by, applied here to the prices rather than to their text.
                // Each keeps its far edge too, from 19.5, so a close inside the
                // band can be read as near it.
                if (string.Equals(marked.GetString(1), LevelSeries.Support, StringComparison.Ordinal))
                {
                    if (!support.TryGetValue(name, out var held) || high > held.Edge)
                    {
                        support[name] = (high, low);
                    }
                }
                else
                {
                    if (!resistance.TryGetValue(name, out var held) || low < held.Edge)
                    {
                        resistance[name] = (low, high);
                    }
                }
            }
        }

        await using var command = connection.CreateCommand();

        command.CommandText = Universe;
        command.Parameters.AddWithValue("$index_code", indexCode);
        command.Parameters.AddWithValue("$session", OnNight(night));
        command.Parameters.AddWithValue("$on", On(night));
        command.Parameters.AddWithValue("$typical", IndicatorSeries.Atr14);
        command.Parameters.AddWithValue("$retired", ClaimRules.RetiredKey);

        var traded = await TradedThenAsync(night ?? clock.SessionDateAt(clock.UtcNow));
        var rows = new List<UniverseRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);
            var then = traded.GetValueOrDefault(ticker, TradedThen.AsStored);

            rows.Add(new UniverseRow(
                ticker,
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : then.Price(Money.FromStorage(reader.GetString(2))),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                support.TryGetValue(ticker, out var below) ? below.Edge : null,
                resistance.TryGetValue(ticker, out var above) ? above.Edge : null,
                reader.IsDBNull(4) ? null : then.Figure(reader.GetDouble(4)),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : Day(reader.GetString(7)),
                support.TryGetValue(ticker, out var supportBand) ? supportBand.Far : null,
                resistance.TryGetValue(ticker, out var resistanceBand) ? resistanceBand.Far : null)
            {
                HeldName = reader.IsDBNull(8) ? null : reader.GetString(8),
            });
        }

        return rows;
    }

    // Every current member of the indices named as the bar's search offers it, once a ticker by its ticker, a ticker
    // two of them hold read under the first named.
    public async Task<IReadOnlyList<FindableRow>> FindableAsync(IReadOnlyList<string> indexCodes, DateOnly? night = null)
    {
        await using var connection = Open();

        var rows = new Dictionary<string, FindableRow>(StringComparer.Ordinal);

        foreach (var indexCode in indexCodes)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = Findable;
            command.Parameters.AddWithValue("$index_code", indexCode);
            command.Parameters.AddWithValue("$session", OnNight(night));
            command.Parameters.AddWithValue("$retired", ClaimRules.RetiredKey);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rows.TryAdd(reader.GetString(0), new FindableRow(
                    reader.GetString(0),
                    reader.IsDBNull(1) ? null : reader.GetString(1),
                    reader.IsDBNull(2) ? null : Day(reader.GetString(2)),
                    indexCode));
            }
        }

        return [.. rows.Values.OrderBy(row => row.Ticker, StringComparer.Ordinal)];
    }

    // From 19.7 every request a pass wrote, which the researched list reads why a report was written from: the stock, the
    // screen or the night that asked, whether it asked for every section again, and when it settled.
    const string WrittenRequests = "SELECT ticker, asked_from, refresh, settled_at FROM research_request WHERE state = 'written' AND settled_at IS NOT NULL ORDER BY settled_at;";

    public async Task<IReadOnlyList<WrittenRequestRow>> WrittenRequestsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = WrittenRequests;

        var rows = new List<WrittenRequestRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new WrittenRequestRow(reader.GetString(0), reader.GetString(1), reader.GetInt64(2) == 1, DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture)));
        }

        return rows;
    }

    // Every name holding a researched section, newest first.
    public async Task<IReadOnlyList<ResearchedRow>> ResearchedAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Researched;
        command.Parameters.AddWithValue("$retired", ClaimRules.RetiredKey);

        var rows = new List<ResearchedRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new ResearchedRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                Day(reader.GetString(3)),
                reader.GetInt32(4)));
        }

        return rows;
    }

    // The days a name's report sections the checker accepted were written on, newest first, the retired key under each
    // figure left out as every page leaves it out: the dated versions of its report the read-only copy lists.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    public async Task<IReadOnlyList<DateOnly>> ReportDaysAsync(string ticker)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ReportDays;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$retired", ClaimRules.RetiredKey);

        var days = new List<DateOnly>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            days.Add(Day(reader.GetString(0)));
        }

        return days;
    }

    const string ReportDays = @"
        SELECT DISTINCT as_of
        FROM research_section
        WHERE ticker = $ticker AND section <> $retired AND status = 'accepted' AND prose <> ''
        ORDER BY as_of DESC;
    ";

    static DateOnly Day(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The night a read is about. A page about tonight asks for the last date there is
    // rather than for no bound, so one statement serves both and a night's page and
    // tonight's differ in the date they hand over and in nothing else.
    // see: A name's page for an earlier night draws what the store held that night and nothing it learned after
    static string On(DateOnly? asOf) =>
        (asOf ?? DateOnly.MaxValue).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public async Task<CalendarRow?> NextEventAsync(string ticker, DateOnly onOrAfter)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NextEventForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on_or_after", onOrAfter.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new CalendarRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4))
            : null;
    }

    // Every name's next report on or after a date, in one read.
    public async Task<IReadOnlyList<CalendarRow>> NextReportsAsync(DateOnly onOrAfter)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NextReportForEveryName;
        command.Parameters.AddWithValue("$on_or_after", onOrAfter.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<CalendarRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new CalendarRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4)));
        }

        return rows;
    }

    // Every name's two newest stored sessions at or before a night, newest first
    // within each name, both on the prices of that night.
    public Task<IReadOnlyList<CloseRow>> ClosesToTheNightAsync(DateOnly night) =>
        KeptAsync("closes-to|" + night.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadClosesToTheNightAsync(night));

    async Task<IReadOnlyList<CloseRow>> ReadClosesToTheNightAsync(DateOnly night)
    {
        var traded = await TradedThenAsync(night);

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ClosesToTheNight;
        command.Parameters.AddWithValue("$session", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<CloseRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);

            rows.Add(new CloseRow(
                ticker,
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                traded.GetValueOrDefault(ticker, TradedThen.AsStored).Price(Money.FromStorage(reader.GetString(2)))));
        }

        return rows;
    }

    public async Task<LadderRow?> LadderAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = LadderForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new LadderRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3))
            : null;
    }

    // Every filing one name holds, newest first. All of them rather than the five
    // the numbers section draws, because the store holds twelve and which of them
    // a section shows is the section's statement rather than this one's
    // (see: Twelve filings are stored and five are shown). The payload and the
    // source are handed back as stored, since a read surface that unpacked the JSON
    // would be deciding which figures exist.
    //
    // The newest row's parts that are as of a fetch are the newest copy's, of the copies fetched on
    // or before the night the read is about, so tonight's page draws the day's figures and an
    // earlier night's draws what the store held that night.
    // see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections
    // see: A name's page for an earlier night draws what the store held that night and nothing it learned after
    public Task<IReadOnlyList<FilingRow>> FundamentalsAsync(string ticker, DateOnly? asOf = null) =>
        OnceAsync("fundamentals", [ticker, asOf], () => ReadFundamentalsAsync(ticker, asOf));

    async Task<IReadOnlyList<FilingRow>> ReadFundamentalsAsync(string ticker, DateOnly? asOf)
    {
        await using var connection = Open();

        var rows = new List<FilingRow>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = FilingsForName;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$on", On(asOf));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rows.Add(new FilingRow(
                    reader.GetString(0),
                    DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    reader.GetString(2),
                    reader.GetString(3)));
            }
        }

        if (rows.Count == 0)
        {
            return rows;
        }

        // The newest row's archive parts stand only where they were read under the company's own filer.
        // see: A stored fundamentals row read under a filer other than the company's own is not on file until its figures are fetched again
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = FilerOf;
            command.Parameters.AddWithValue("$ticker", ticker);

            if (await command.ExecuteScalarAsync() is string own && EquityBrief.Core.Report.OtherFiler.Of(rows[0].Payload, own) is { } stored)
            {
                rows[0] = rows[0] with { OtherFiler = EquityBrief.Core.Report.OtherFiler.Why(stored, own) };
            }
        }

        string? snapshot = null;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SnapshotsForName;
            command.Parameters.AddWithValue("$ticker", ticker);

            await using var reader = await command.ExecuteReaderAsync();

            while (snapshot is null && await reader.ReadAsync())
            {
                var fetchedAt = DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

                if (asOf is not { } night || clock.SessionDateAt(fetchedAt) <= night)
                {
                    snapshot = reader.GetString(1);
                }
            }
        }

        rows[0] = rows[0] with { Payload = FundamentalsSnapshot.Over(rows[0].Payload, snapshot) };

        return rows;
    }

    // Where each of a name's sections stands, newest version first per section.
    public async Task<IReadOnlyList<SectionStateRow>> SectionStatesAsync(string ticker, DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SectionStatesForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$retired", ClaimRules.RetiredKey);
        command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<SectionStateRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new SectionStateRow(
                reader.GetString(0),
                reader.GetInt32(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4)));
        }

        return rows;
    }

    // The spend rows between two instants, handed back as stored. What they come to,
    // and whether a cap has stopped research, is judged by the screen with the rule the
    // spend cap judges a call by, so the page and the refusal are one rule.
    // see: The spend cap counts a UTC day and a UTC month, and refuses a call that could take spend past either
    public async Task<IReadOnlyList<SpentRow>> SpentRowsAsync(DateTimeOffset from, DateTimeOffset to)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SpentBetween;
        command.Parameters.AddWithValue("$from", from.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", to.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        var rows = new List<SpentRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new SpentRow(
                DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                decimal.Parse(reader.GetString(1), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)));
        }

        return rows;
    }

    // What every answered paid call cost, one amount per call with the run it was made
    // under, as stored.
    public Task<IReadOnlyList<(string RunId, decimal Spend)>> PaidCallSpendsAsync() =>
        OnceAsync("paid-call-spends", [], ReadPaidCallSpendsAsync);

    async Task<IReadOnlyList<(string RunId, decimal Spend)>> ReadPaidCallSpendsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PaidCallSpends;
        command.Parameters.AddWithValue("$prefix", PaidCallStage + ":");
        command.Parameters.AddWithValue("$nothing", NothingSpent);
        command.Parameters.AddWithValue("$trial", ", " + EquityBrief.Core.Research.TrialCalls.Round);
        command.Parameters.AddWithValue("$review", ", " + EquityBrief.Core.Research.TrialCalls.ReviewRound);

        var spends = new List<(string, decimal)>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            spends.Add((reader.GetString(0), decimal.Parse(reader.GetString(1), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)));
        }

        return spends;
    }

    // Every run log row the run page reads its reports from, in the order they were written.
    public Task<IReadOnlyList<RunStageRow>> ReportRowsAsync() => KeptAsync("report-rows", ReadReportRowsAsync);

    async Task<IReadOnlyList<RunStageRow>> ReadReportRowsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ReportRows;
        ReportParameters(command);
        command.Parameters.AddWithValue("$call", PaidCallStage + ":");
        command.Parameters.AddWithValue("$trial", TrialStage + ":");
        command.Parameters.AddWithValue("$review", ReviewStage + ":");

        var rows = new List<RunStageRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new RunStageRow(
                reader.GetString(0),
                reader.GetString(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                reader.GetString(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetInt32(7),
                reader.GetString(8),
                reader.IsDBNull(9) ? string.Empty : reader.GetString(9)));
        }

        return rows;
    }

    // Each version the research passes and their theme passes wrote.
    public Task<IReadOnlyList<WrittenVersion>> ReportVersionsAsync() => KeptAsync("report-versions", ReadReportVersionsAsync);

    async Task<IReadOnlyList<WrittenVersion>> ReadReportVersionsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ReportVersions;
        ReportParameters(command);

        var versions = new List<WrittenVersion>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            versions.Add(new WrittenVersion(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }

        return versions;
    }

    // The first text after every text that starts with a prefix, so a key read from the prefix up to it reads those texts
    // and no other, as the store's binary order compares them.
    internal static string PrefixEnd(string prefix) => prefix[..^1] + (char)(prefix[^1] + 1);

    static void ReportParameters(SqliteCommand command)
    {
        command.Parameters.AddWithValue("$pass", EquityBrief.Core.Research.PassRun.Prefix);
        command.Parameters.AddWithValue("$passEnd", PrefixEnd(EquityBrief.Core.Research.PassRun.Prefix));
        command.Parameters.AddWithValue("$research", ResearchStage);
        command.Parameters.AddWithValue("$theme", ThemeStage);
    }

    // The instant every answered paid call came back, as the run log carries it.
    public async Task<IReadOnlyList<DateTimeOffset>> PaidCallAnswersAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PaidCallAnswers;
        command.Parameters.AddWithValue("$prefix", PaidCallStage + ":");
        command.Parameters.AddWithValue("$nothing", NothingSpent);

        var answers = new List<DateTimeOffset>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0)
                && DateTimeOffset.TryParse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var answered))
            {
                answers.Add(answered);
            }
        }

        return answers;
    }

    // A name's written sections, one per section, each the newest the checker
    // accepted, with its industry cycle among them, which is its theme's rather than a row
    // of its own.
    public async Task<IReadOnlyList<WrittenSectionRow>> WrittenSectionsAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = WrittenSectionsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$retired", ClaimRules.RetiredKey);
        command.Parameters.AddWithValue("$on", On(asOf));

        var rows = new List<WrittenSectionRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new WrittenSectionRow(
                reader.GetString(0),
                reader.GetInt32(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }

        if (await ThemeCycleAsync(ticker, asOf) is { } cycle)
        {
            rows.Add(cycle);
        }

        return rows;
    }

    // The name's industry cycle, being its theme's newest accepted version, or none where
    // its industry has none or the index names no industry for it.
    public async Task<WrittenSectionRow?> ThemeCycleAsync(string ticker, DateOnly? asOf = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ThemeCycleForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$section", ClaimRules.CycleSection);
        command.Parameters.AddWithValue("$on", On(asOf));

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new WrittenSectionRow(
                reader.GetString(0),
                reader.GetInt32(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5))
            : null;
    }

    // The detail of the newest pass for a name, as stored, or none where no pass has
    // run for it. Handed back unread, for the reason a filing's payload is.
    public Task<string?> NewestPassAsync(string ticker) =>
        OnceAsync("newest-pass", [ticker], () => ReadNewestPassAsync(ticker));

    async Task<string?> ReadNewestPassAsync(string ticker)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestPassForName;
        command.Parameters.AddWithValue("$prose", ProseStage);
        command.Parameters.AddWithValue("$research", ResearchStage);
        command.Parameters.AddWithValue("$not_warranted", PassNotWarranted);
        command.Parameters.AddWithValue("$could_not_tell", PassCouldNotTell);
        command.Parameters.AddWithValue("$already_running", PassAlreadyRunning);
        command.Parameters.AddWithValue("$ticker", ticker);

        return await command.ExecuteScalarAsync() as string;
    }

    // The newest pass that wrote one of the name's sections asked for alone, its detail as the pass wrote it, which the
    // research region says what came of beside the report's own pass.
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    const string NewestAloneForName = @"
        SELECT detail FROM run_log
        WHERE stage = $research
          AND CASE WHEN json_valid(detail) THEN json_extract(detail, '$.ticker') END = $ticker
          AND CASE WHEN json_valid(detail) THEN json_extract(detail, '$.alone') END IS NOT NULL
        ORDER BY rowid DESC
        LIMIT 1;
    ";

    public async Task<string?> NewestAloneAsync(string ticker)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestAloneForName;
        command.Parameters.AddWithValue("$research", ResearchStage);
        command.Parameters.AddWithValue("$ticker", ticker);

        return await command.ExecuteScalarAsync() as string;
    }

    // The documents the given ids name, as stored. An id no row holds is not returned,
    // and the page says so for it rather than drawing a link to nothing.
    public async Task<IReadOnlyList<CitedDocumentRow>> CitedDocumentsAsync(IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = CitedDocuments;
        command.Parameters.AddWithValue("$ids", System.Text.Json.JsonSerializer.Serialize(ids));

        var rows = new List<CitedDocumentRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new CitedDocumentRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(4),
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5)));
        }

        return rows;
    }

    // Every report day the calendar holds for one name, oldest first.
    public async Task<IReadOnlyList<DateOnly>> ReportDaysOnTheCalendarAsync(string ticker)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = EarningsForName;
        command.Parameters.AddWithValue("$ticker", ticker);

        var days = new List<DateOnly>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            days.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return days;
    }

    // Every dated event the calendar holds for one name on or after a date.
    public async Task<IReadOnlyList<CalendarRow>> EventsAsync(string ticker, DateOnly onOrAfter)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = EventsForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on_or_after", onOrAfter.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<CalendarRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new CalendarRow(
                reader.GetString(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4)));
        }

        return rows;
    }

    // The date every name's accepted sections were written on, as of a night.
    public async Task<IReadOnlyList<WrittenOnRow>> WrittenOnOrBeforeAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = WrittenOnOrBefore;
        command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<WrittenOnRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new WrittenOnRow(
                reader.GetString(0),
                reader.GetString(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        return rows;
    }

    // Every name whose stored series is suspect, as the rows hold them. The name page and
    // tonight's list say so beside the name's figures, which are computed over a series
    // that may not carry a dividend's or a split's adjustment. The whole store's rather
    // than one name's, since a night holds none or a few and tonight's list asks about
    // twenty names at once.
    // see: A suspect name is asked for again on the five nights after it is marked and weekly after that, and its own page, its row on tonight's list and the run page say so until a refetch succeeds
    public Task<IReadOnlyList<SuspectSeriesRow>> SuspectSeriesAsync() =>
        OnceAsync("suspect-series", [], ReadSuspectSeriesAsync);

    async Task<IReadOnlyList<SuspectSeriesRow>> ReadSuspectSeriesAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SuspectSeries;
        command.Parameters.AddWithValue("$suspect", SuspectState);

        var rows = new List<SuspectSeriesRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new SuspectSeriesRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3)));
        }

        await reader.CloseAsync();

        for (var at = 0; at < rows.Count; at++)
        {
            if (EquityBrief.Core.Bars.SuspectReason.Read(rows[at].Reason) is { Copied: true })
            {
                rows[at] = rows[at] with { Copied = await CopiedSessionsAsync(connection, rows[at].Ticker) };
            }
        }

        return rows;
    }

    static async Task<IReadOnlyList<DateOnly>> CopiedSessionsAsync(SqliteConnection connection, string ticker)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NoVolumeSessions;
        command.Parameters.AddWithValue("$ticker", ticker);

        var copied = new List<DateOnly>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(5) && EquityBrief.Core.Bars.CopiedCandle.Is(0, Money.FromStorage(reader.GetString(1)), Money.FromStorage(reader.GetString(2)), Money.FromStorage(reader.GetString(3)), Money.FromStorage(reader.GetString(4)), Money.FromStorage(reader.GetString(5))))
            {
                copied.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
        }

        return copied;
    }

    const string SuspectSeries = @"
        SELECT ticker, reason, checked_at, retries
        FROM series_state
        WHERE state = $suspect
        ORDER BY ticker;
    ";

    // Each of one stock's stored bars with no volume, with the close of the session before it.
    const string NoVolumeSessions = @"
        SELECT b.session_date, b.open, b.high, b.low, b.close, (
            SELECT p.close FROM bar p
            WHERE p.ticker = b.ticker AND p.session_date < b.session_date
            ORDER BY p.session_date DESC LIMIT 1)
        FROM bar b
        WHERE b.ticker = $ticker AND b.volume = 0
        ORDER BY b.session_date;
    ";

    // The backfill's stage, stated here because the read surface holds no reference to the
    // worker; `nightly-run` asserts the two agree.
    public const string BackfillStage = "backfill";

    // Where the backfill asked for a name's year and none came back, as the newest of its rows
    // naming the name says, and nothing where the newest that asked for it served it.
    // see: A name the backfill stored nothing for is asked for again on the five nights after and weekly after that, and its page and the run page say so until one stores its year
    public async Task<NoYearRow?> NoYearAsync(string ticker)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = BackfillRows;
        command.Parameters.AddWithValue("$stage", BackfillStage);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            using var detail = JsonDocument.Parse(reader.GetString(0));
            var root = detail.RootElement;

            if (root.TryGetProperty("unserved", out var unserved) && unserved.ValueKind == JsonValueKind.Array)
            {
                foreach (var name in unserved.EnumerateArray())
                {
                    if (string.Equals(name.GetProperty("ticker").GetString(), ticker, StringComparison.Ordinal))
                    {
                        return new NoYearRow(ticker, name.GetProperty("nights").GetInt32(), NamedDate(name, "last"), NamedDate(name, "next"));
                    }
                }
            }

            if (root.TryGetProperty("asked", out var asked)
                && asked.ValueKind == JsonValueKind.Array
                && asked.EnumerateArray().Any(entry => string.Equals(entry.GetString(), ticker, StringComparison.Ordinal)))
            {
                return null;
            }
        }

        return null;
    }

    static DateOnly? NamedDate(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? DateOnly.ParseExact(value.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;

    const string BackfillRows = @"
        SELECT detail FROM run_log
        WHERE stage = $stage AND detail LIKE '{%'
        ORDER BY started_at DESC;
    ";

    // Whether the index holds a name today, which is what the name page's control is
    // refused on before anything is started for it.
    public async Task<bool> IsMemberAsync(string indexCode, string ticker) =>
        (await UniverseAsync(indexCode)).Any(member => string.Equals(member.Ticker, ticker, StringComparison.Ordinal));

    // Whether a name's research stands, read here by the rules the judge applies,
    // so the page and the judge's run log reach one verdict from one store. The
    // judge writes the run log and nothing else, which is why this is derived on
    // read rather than read back from a stored state.
    // see: Research goes stale on an event dated after the section was written, and a news spike is dated by the session it began
    public Task<StalenessVerdict> StalenessAsync(string ticker) =>
        OnceAsync("staleness", [ticker], () => ReadStalenessAsync(ticker));

    async Task<StalenessVerdict> ReadStalenessAsync(string ticker)
    {
        await using var connection = Open();

        var sections = (await SectionStatesAsync(ticker, DateOnly.MaxValue))
            .Select(state => new SectionStanding(state.Section, state.AsOf, state.Status))
            .ToArray();

        var earnings = new List<EarningsEvent>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = EarningsForName;
            command.Parameters.AddWithValue("$ticker", ticker);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                earnings.Add(new EarningsEvent(
                    DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    reader.GetString(1)));
            }
        }

        var pulse = new List<PulseSession>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PulseForName;
            command.Parameters.AddWithValue("$ticker", ticker);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                pulse.Add(new PulseSession(
                    DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    reader.GetInt32(1)));
            }
        }

        DateOnly night;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NewestFactsNight;
            command.Parameters.AddWithValue("$ticker", ticker);

            night = await command.ExecuteScalarAsync() is string stored
                ? DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture)
                : clock.SessionDateAt(clock.UtcNow);
        }

        var filings = await FundamentalsAsync(ticker);

        return Staleness.Judge(
            night,
            sections,
            filings.Count == 0 ? null : filings.Max(filing => filing.FilingDate),
            earnings,
            pulse,
            refresh: false);
    }

    // The sections that fell back on one night, a name's and a theme's together.
    public async Task<IReadOnlyList<FellBackRow>> FellBackAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FellBackOnNight;
        command.Parameters.AddWithValue("$retired", ClaimRules.RetiredKey);
        command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<FellBackRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new FellBackRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return rows;
    }

    // The candidate register, whole, for the run page's shadow region.
    //
    // Whole rather than filtered to what stands, because what stands is a
    // question about an instant and the answer is arithmetic over every row: a
    // retirement is a row like any other, and a query that returned only the
    // registrations would be a reader that could not see one.
    public Task<IReadOnlyList<CandidateRow>> RegisteredCandidatesAsync() => Paper.RegisteredCandidatesAsync();

    // The sweep answers recorded for an index before an instant, every run's, which a card reads to say its family's
    // sweep found no setting that passed the floors; and from 20.11 the figures each run stated where it stated them,
    // which a frozen card states of the sweep its freeze followed.
    // see: No family on any index is set aside or hidden by a test result without the operator's word
    // see: A frozen card on the S&P 400 or 600 states its sweep's figures and that no setting beat luck or the tester's bar
    public async Task<IReadOnlyList<RecordedAnswer>> SweepAnswersAsync(string indexCode, DateTimeOffset before)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT run, index_code, family, design, answer, recorded_at, setting, trades, edge, year_edges, without_largest, settings_read, meeting, luck, tester_run, adjusted, tester_passed, ruled_on, entry_kept FROM sweep_answer WHERE index_code = $index AND recorded_at < $before;";
        command.Parameters.AddWithValue("$index", indexCode);
        command.Parameters.AddWithValue("$before", before.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

        var rows = new List<RecordedAnswer>();

        await using var reader = await command.ExecuteReaderAsync();

        double? Real(int column) => reader.IsDBNull(column) ? null : reader.GetDouble(column);

        int? Whole(int column) => reader.IsDBNull(column) ? null : reader.GetInt32(column);

        while (await reader.ReadAsync())
        {
            var figures = reader.IsDBNull(6) || reader.IsDBNull(7)
                ? null
                : new AnswerFigures(
                    reader.GetString(6),
                    reader.GetInt32(7),
                    Real(8),
                    reader.IsDBNull(9) ? new Dictionary<int, double?>() : YearEdges(reader.GetString(9)),
                    Real(10),
                    Whole(11),
                    Whole(12),
                    Real(13),
                    reader.IsDBNull(14) ? null : reader.GetString(14),
                    Real(15),
                    reader.IsDBNull(16) ? null : reader.GetInt64(16) == 1,
                    reader.IsDBNull(17) ? null : DateOnly.ParseExact(reader.GetString(17), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    reader.IsDBNull(18) ? null : reader.GetInt64(18) == 1);

            rows.Add(new RecordedAnswer(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4),
                DateTimeOffset.ParseExact(reader.GetString(5), "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                figures));
        }

        return rows;
    }

    // A run's edge each year as the store keeps it, an object of each calendar year to its edge, a year holding none
    // read as none.
    static IReadOnlyDictionary<int, double?> YearEdges(string stored)
    {
        using var document = JsonDocument.Parse(stored);

        static double? EdgeOf(JsonElement edge) => edge.ValueKind == JsonValueKind.Number ? edge.GetDouble() : null;

        return document.RootElement.EnumerateObject().ToDictionary(
            year => int.Parse(year.Name, NumberStyles.Integer, CultureInfo.InvariantCulture),
            year => EdgeOf(year.Value));
    }

    // Every replay of a family rule the run log holds, each read back as where the rule's record counts from.
    // see: A family rule registered again keeps its record from its first registration where a replay of its stored nights reproduces every trade, and restarts at the change otherwise
    public Task<IReadOnlyList<EquityBrief.Core.Candidates.FamilyReplayRow>> FamilyReplaysAsync() => Paper.FamilyReplaysAsync();

    // Every setup a registered candidate produced, for the run page's record region.
    public Task<IReadOnlyList<CandidateSetupRow>> CandidateSetupsAsync() => KeptAsync("candidate-setups", ReadCandidateSetupsAsync);

    async Task<IReadOnlyList<CandidateSetupRow>> ReadCandidateSetupsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = CandidateSetups;
        command.Parameters.AddWithValue("$horizon", EquityBrief.Core.Returns.ForwardReturnSeries.Setup);

        // A swing family candidate fires on a swing filter row, and its setup is the row's plan its own
        // verdict names, the plan at the nearest bands where a verdict written before any other was stored
        // names none.
        // see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads
        command.Parameters.AddWithValue("$swing", EquityBrief.Core.Returns.ForwardReturnSeries.Swing);
        command.Parameters.AddWithValue("$clear", EquityBrief.Core.Returns.ForwardReturnSeries.Clear);
        command.Parameters.AddWithValue("$clearPlan", EquityBrief.Core.Filter.FilterSettings.ClearWord);
        command.Parameters.AddWithValue("$ladderPlan", EquityBrief.Core.Filter.FilterSettings.LadderWord);

        var read = new List<(CandidateSetupRow Row, EquityBrief.Core.Filter.OpenTradeListing Listing, EquityBrief.Core.Filter.ListOrder Order)>();

        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                var session = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var outcome = reader.IsDBNull(2) ? null : reader.GetString(2);

                read.Add((
                    new CandidateSetupRow(
                        reader.GetString(0),
                        session,
                        outcome,
                        reader.IsDBNull(3) ? null : reader.GetDouble(3),
                        reader.IsDBNull(4) ? null : reader.GetDouble(4),
                        reader.IsDBNull(5) ? null : reader.GetDouble(5),
                        reader.IsDBNull(6) ? null : reader.GetDouble(6),
                        reader.IsDBNull(7) ? null : reader.GetDouble(7),
                        !reader.IsDBNull(8) && reader.GetInt64(8) == 1),
                    new EquityBrief.Core.Filter.OpenTradeListing(
                        reader.GetString(9),
                        session,
                        reader.GetInt64(11) == 1,
                        outcome,
                        reader.IsDBNull(10) ? null : DateOnly.ParseExact(reader.GetString(10), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        EquityBrief.Core.Returns.ForwardReturnSeries.SetupSessionCap),
                    new EquityBrief.Core.Filter.ListOrder(
                        reader.IsDBNull(12) ? null : reader.GetDouble(12),
                        reader.IsDBNull(13) ? null : reader.GetDouble(13),
                        reader.IsDBNull(14) ? null : reader.GetInt32(14))));
            }
        }

        return CandidateSetupsKept(read, KeptANight(await RegisteredCandidatesAsync()));
    }

    // The most a night each candidate's list keeps, read off the registration it stands by, for the candidates
    // whose registration states a count; a candidate stating none keeps every member it fires on.
    // see: The pullback's ninth rule keeps the night's best three in the list's own order, and the family is registered again whole to add it
    public static IReadOnlyDictionary<string, int> KeptANight(IReadOnlyList<CandidateRow> register) =>
        register
            .Where(row => row.Event == EquityBrief.Core.Candidates.CandidateFamily.Registered)
            .GroupBy(row => row.Candidate, StringComparer.Ordinal)
            .Select(candidate => (candidate.Key, Count: (int)EquityBrief.Core.Candidates.CandidateEvaluator.Read(candidate.OrderBy(row => row.RegisteredAt).ThenBy(row => row.Id).Last().Parameters).GetValueOrDefault(EquityBrief.Core.Candidates.SwingFilterRule.BestOfParameter)))
            .Where(candidate => candidate.Count > 0)
            .ToDictionary(candidate => candidate.Key, candidate => candidate.Count, StringComparer.Ordinal);

    // A candidate's setups less every one listed while its own trade on the stock was still open: each rule
    // walks its own open trades, so its record counts the trades it alone would have made and never one move
    // twice, and a rule keeping the night's first so many counts those alone, in the list's own order once its
    // own open trades have kept a stock off. The walk reads the name and nothing after it hands the name on.
    // see: A stock holds one open trade on each rule's list, and it is free the night after its trade ends
    // see: The pullback's ninth rule keeps the night's best three in the list's own order, and the family is registered again whole to add it
    public static IReadOnlyList<CandidateSetupRow> CandidateSetupsKept(
        IReadOnlyList<(CandidateSetupRow Row, EquityBrief.Core.Filter.OpenTradeListing Listing, EquityBrief.Core.Filter.ListOrder Order)> read,
        IReadOnlyDictionary<string, int> keptANight) =>
    [
        .. read
            .GroupBy(one => one.Row.Candidate, StringComparer.Ordinal)
            .SelectMany(candidate =>
            {
                var walked = keptANight.TryGetValue(candidate.Key, out var first)
                    ? EquityBrief.Core.Filter.OpenTrades.WalkTheFirst(candidate.Select(one => (one.Listing, one.Order)), first)
                    : EquityBrief.Core.Filter.OpenTrades.Walk(candidate.Select(one => one.Listing));

                return candidate.Where(one => walked[(one.Listing.Ticker, one.Listing.Night)] is null).Select(one => one.Row);
            }),
    ];

    // The candidates each night evaluated, which is what a candidate's first night and its family
    // are read from.
    public Task<IReadOnlyList<CandidateNightRow>> CandidateNightsAsync() => KeptAsync("candidate-nights", ReadCandidateNightsAsync);

    async Task<IReadOnlyList<CandidateNightRow>> ReadCandidateNightsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = CandidateNights;

        var rows = new List<CandidateNightRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (reader.IsDBNull(1))
            {
                continue;
            }

            rows.Add(new CandidateNightRow(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(1)));
        }

        return rows;
    }

    // The windows open now, which is what the versions region draws a row for.
    public async Task<IReadOnlyList<OpenVersionRow>> OpenVersionsAsync(string rule)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = OpenVersions;
        command.Parameters.AddWithValue("$rule", rule);

        var rows = new List<OpenVersionRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new OpenVersionRow(
                reader.GetString(0),
                reader.GetString(1),
                RuleVersions.At(reader.GetString(2))));
        }

        return rows;
    }

    // What each open version of a rule labelled the night's names, and how many of those labels
    // are not the one the night itself stored.
    public async Task<IReadOnlyList<VersionLabelRow>> VersionLabelsAsync(string rule, DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = VersionLabels;
        command.Parameters.AddWithValue("$rule", rule);
        command.Parameters.AddWithValue("$session", On(night));

        var rows = new List<VersionLabelRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (reader.IsDBNull(2))
            {
                continue;
            }

            rows.Add(new VersionLabelRow(
                reader.GetString(0),
                RuleVersions.At(reader.GetString(1)),
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetInt32(4)));
        }

        return rows;
    }

    // What the night's own rule labelled the same names.
    public async Task<IReadOnlyList<LiveLabelRow>> LiveLabelsAsync(DateOnly night)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = LiveLabels;
        command.Parameters.AddWithValue("$session", On(night));

        var rows = new List<LiveLabelRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new LiveLabelRow(reader.GetString(0), reader.GetInt32(1)));
        }

        return rows;
    }

    // How often a stored label changed from one night to the next and how often the old one came
    // back, over every night the store holds, with the count of those nights.
    public async Task<(LabelReturns Returns, int Nights)> LabelReturnsAsync()
    {
        await using var connection = Open();

        int nights;

        await using (var counted = connection.CreateCommand())
        {
            counted.CommandText = NightsOfLabels;

            nights = Convert.ToInt32(await counted.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        }

        await using var command = connection.CreateCommand();

        command.CommandText = LabelFlips;

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() && !reader.IsDBNull(0)
            ? (new LabelReturns(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3)), nights)
            : (new LabelReturns(0, 0, 0, 0), nights);
    }

    // Every block of every window of a rule, as the scorer froze each when it completed. A version
    // of the trend rule only ever takes a setup away, since the label it changes is changed to the
    // one that carries no tranche at all, so a block's two sides were summed from one set of
    // stored outcomes on the night that block completed.
    // see: A trend version is judged by the candidates' test on its difference from the live rule
    // see: A version's record is read from the blocks frozen as each completed
    public async Task<IReadOnlyList<VersionBlockRow>> VersionBlocksAsync(string rule)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = VersionBlocks;
        command.Parameters.AddWithValue("$rule", rule);

        var rows = new List<VersionBlockRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new VersionBlockRow(
                reader.GetString(0),
                RuleVersions.At(reader.GetString(1)),
                new VersionBlock(
                    reader.GetInt32(2),
                    reader.GetDouble(3),
                    reader.GetInt32(4),
                    reader.GetDouble(5),
                    reader.GetInt32(6),
                    reader.GetDouble(7),
                    reader.GetDouble(8),
                    reader.GetDouble(9),
                    reader.GetDouble(10))));
        }

        return rows;
    }

    // The year's highest high and lowest low among the stored bars up to the night,
    // each with the session it was made on, the newer of two equal ones, or none
    // where the name holds no bar.
    public Task<YearExtremes?> YearExtremesAsync(string ticker, DateOnly? asOf = null) =>
        OnceAsync("year-extremes", [ticker, asOf], () => ReadYearExtremesAsync(ticker, asOf));

    async Task<YearExtremes?> ReadYearExtremesAsync(string ticker, DateOnly? asOf)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = YearForName;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", On(asOf));

        await using var bars = await command.ExecuteReaderAsync();

        YearExtremes? year = null;

        while (await bars.ReadAsync())
        {
            var on = DateOnly.ParseExact(bars.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var high = Money.FromStorage(bars.GetString(1));
            var low = Money.FromStorage(bars.GetString(2));

            year = year is null
                ? new YearExtremes(ticker, high, on, low, on, 1)
                : year with
                {
                    High = high >= year.High ? high : year.High,
                    HighOn = high >= year.High ? on : year.HighOn,
                    Low = low <= year.Low ? low : year.Low,
                    LowOn = low <= year.Low ? on : year.LowOn,
                    Sessions = year.Sessions + 1,
                };
        }

        return year;
    }

    // Each start of the surface is a run of its own, named in UTC to the tenth of a
    // microsecond, so two starts on one store within one second each write a row.
    public static string StartRunId(DateTimeOffset startedAt) =>
        FormattableString.Invariant($"{Stage}-{startedAt.UtcDateTime:yyyyMMddTHHmmss.fffffffZ}");

    // The operational record of the read surface coming up, which section
    // 15.10's run page reads. Appended rather than updated, because the run log
    // has no updater declared and every component that writes appends to it.
    public async Task RecordStartAsync(string runId, string detail)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = AppendRun;
        command.Parameters.AddWithValue("$run_id", runId);
        command.Parameters.AddWithValue("$stage", Stage);
        command.Parameters.AddWithValue("$started_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$detail", detail);

        await command.ExecuteNonQueryAsync();
    }

    // ---- the request store ----
    //
    // The one table this surface writes, and it writes no research: a request is
    // an ask, and what it leads to is the worker's. The statements sit here
    // rather than behind a writer of their own because the owner of a table is
    // the component whose source carries the statements, and splitting the two
    // leaves SCHEMA naming one thing and the code doing another.
    // see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now

    // A request is written only where the name holds none outstanding. The index
    // refuses the second, and the refusal is read back as the line the page
    // states rather than thrown, because a reader pressing twice has asked a
    // reasonable question.
    const string Ask = @"
        INSERT INTO research_request (ticker, asked_at, asked_from, lane, state, refresh, section)
        VALUES ($ticker, $asked_at, $asked_from, $lane, 'outstanding', $refresh, $section);
    ";

    // Only a request nobody has started. The state is named in the statement
    // rather than read first, so a drain that claims the row between the screen
    // and the press moves nothing here and the reader is told which state
    // refused them.
    const string Withdraw = @"
        UPDATE research_request
        SET state = 'withdrawn', settled_at = $settled_at, reason = $reason
        WHERE ticker = $ticker AND asked_at = $asked_at AND state = 'outstanding';
    ";

    const string StateOf = @"
        SELECT state FROM research_request WHERE ticker = $ticker AND asked_at = $asked_at;
    ";

    // Each request with what the pass it settled under came to and the reason that pass's own row gives.
    // see: A request whose pass found nothing due reads as not rewritten with its reason, and refused is kept for a pass that was stopped
    const string Queue = @"
        SELECT q.ticker, q.asked_at, q.asked_from, q.lane, q.state, q.settled_at, q.run_id, q.reason, q.section,
               p.outcome, CASE WHEN json_valid(p.detail) THEN json_extract(p.detail, '$.reason') END
        FROM research_request q
        LEFT JOIN run_log p ON p.run_id = q.run_id AND p.stage = 'research'
        ORDER BY q.asked_at, q.ticker;
    ";

    // A press asking for every section to be written again carries `refresh`, which the drain
    // hands the pass as the operator's own ask, and one asking for one section alone carries the
    // section, on the local lane and asking for no rewrite.
    // see: Nothing expires on a timer
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    public async Task<RequestWritten> AskAsync(string ticker, string from, string lane, bool refresh = false, string? section = null)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Ask;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$asked_at", clock.UtcNow.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$asked_from", from);
        command.Parameters.AddWithValue("$lane", section is null ? lane : ResearchRequests.Local);
        command.Parameters.AddWithValue("$refresh", refresh && section is null ? 1 : 0);
        command.Parameters.AddWithValue("$section", (object?)section ?? DBNull.Value);

        try
        {
            await command.ExecuteNonQueryAsync();
        }
        catch (SqliteException failure) when (failure.SqliteErrorCode == 19)
        {
            // Two constraints refuse an ask and they mean different things. The index over the
            // outstanding state refuses a name already waiting. The key of ticker and instant
            // refuses a press inside the same second as an earlier request for the name, which
            // may be one that has since settled or been withdrawn, and then pressing again
            // writes a new one. Where both are broken at once SQLite names either, so a key
            // collision is read as the queue refusing whenever the name has one waiting.
            var waiting = failure.SqliteExtendedErrorCode != PrimaryKeyRefused
                || await StateAsync(connection, ticker, OutstandingFor, ("$state", ResearchRequests.Outstanding)) is not null;

            if (waiting)
            {
                return new RequestWritten(
                    false,
                    $"{ticker} is already in the queue, so nothing was added: one report is asked for at a time.");
            }

            var earlier = await StateAsync(connection, ticker, StateOf, ("$asked_at", command.Parameters["$asked_at"].Value!));

            return new RequestWritten(
                false,
                $"{ticker} was asked for earlier in this same second and that request is {earlier}, so nothing was added: press again and a new request is written.");
        }

        return new RequestWritten(
            true,
            section is not null ? $"{ticker} is in the queue, to have {section} written again alone on the local model."
            : refresh ? $"{ticker} is in the queue, to have every section written again."
            : $"{ticker} is in the queue.");
    }

    // SQLite's extended code for a primary key refusing a row, as against a unique index.
    const int PrimaryKeyRefused = 1555;

    // ---- the quotes ----
    //
    // A name page open in the regular session asks for the delayed quote, this surface writes the ask, and the worker's
    // quote job answers it. An ask inside the interval of the name's newest is not written, so two pages open on one name
    // ask once between them, and the page draws the newest stored quote of the session it is in. A session's open and
    // close are instants at New York's offset, and the store's instants are UTC, so each is written in UTC to compare.
    // see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap

    const string NewestQuoteAsk = "SELECT MAX(asked_at) FROM quote_request WHERE ticker = $ticker;";

    const string AskQuote = "INSERT INTO quote_request (ticker, asked_at) VALUES ($ticker, $asked_at);";

    // From 20.13 a chart page's ask for its stock's analysts, Yahoo's or TipRanks', written by ReadApi.Analysts' checks.
    // see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
    const string AskAnalysts = "INSERT INTO analyst_request (ticker, asked_at, source) VALUES ($ticker, $asked_at, $source);";

    const string NewestQuoteOf = @"
        SELECT asked_at, quoted_at, price, previous_close, change, change_pct, night, distances
        FROM live_quote
        WHERE ticker = $ticker AND asked_at >= $from AND asked_at < $to
        ORDER BY asked_at DESC
        LIMIT 1;
    ";

    const string QuotesBetween = @"
        SELECT ticker, asked_at, answered_at, quoted_at
        FROM live_quote
        WHERE asked_at >= $from AND asked_at < $to
        ORDER BY asked_at;
    ";

    const string QuoteRunsBetween = @"
        SELECT outcome, COUNT(*)
        FROM run_log
        WHERE stage = $stage AND started_at >= $from AND started_at < $to
        GROUP BY outcome
        ORDER BY outcome;
    ";

    const string QuoteAsksBetween = @"
        SELECT ticker, asked_at
        FROM quote_request
        WHERE asked_at >= $from AND asked_at < $to
        ORDER BY asked_at, ticker;
    ";

    // Each run names the ask it answers by the name and the instant the page asked, and starts after it.
    const string QuoteRunsAnswering = @"
        SELECT json_extract(detail, '$.ticker'), json_extract(detail, '$.askedAt')
        FROM run_log
        WHERE stage = $stage AND started_at >= $from;
    ";

    // Writes the ask unless the name's newest ask is inside the interval, and says which.
    public async Task<QuoteAsk> AskQuoteAsync(string ticker)
    {
        var now = clock.UtcNow;

        await using var connection = Open();
        string? newest;

        await using (var reading = connection.CreateCommand())
        {
            reading.CommandText = NewestQuoteAsk;
            reading.Parameters.AddWithValue("$ticker", ticker);
            newest = await reading.ExecuteScalarAsync() as string;
        }

        if (newest is not null
            && DateTimeOffset.TryParseExact(newest, ResearchRequests.Instant, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var last)
            && now - last < TimeSpan.FromMinutes(QuoteLimits.IntervalMinutes))
        {
            return new QuoteAsk(false, last, $"{ticker}'s quote was asked at {newest}, inside the {QuoteLimits.IntervalMinutes} minutes between two asks, so nothing was asked.");
        }

        await using var command = connection.CreateCommand();

        command.CommandText = AskQuote;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$asked_at", now.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

        try
        {
            await command.ExecuteNonQueryAsync();
        }
        catch (SqliteException failure) when (failure.SqliteErrorCode == 19)
        {
            return new QuoteAsk(false, now, $"{ticker}'s quote was asked in this same second, so nothing was asked.");
        }

        return new QuoteAsk(true, now, $"{ticker}'s quote is being asked.");
    }

    // The newest quote the job stored for the name between two instants, the session's open and close; none where it
    // stored none.
    public Task<LiveQuoteView?> NewestQuoteAsync(string ticker, DateTimeOffset from, DateTimeOffset to) =>
        OnceAsync("newest-quote", [ticker, from, to], () => ReadNewestQuoteAsync(ticker, from, to));

    async Task<LiveQuoteView?> ReadNewestQuoteAsync(string ticker, DateTimeOffset from, DateTimeOffset to)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestQuoteOf;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", from.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", to.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        using var distances = JsonDocument.Parse(reader.GetString(7));

        return new LiveQuoteView(
            Instant(reader.GetString(0)),
            Instant(reader.GetString(1)),
            Money.FromStorage(reader.GetString(2)),
            reader.IsDBNull(3) ? null : Money.FromStorage(reader.GetString(3)),
            reader.IsDBNull(4) ? null : Money.FromStorage(reader.GetString(4)),
            reader.IsDBNull(5) ? null : reader.GetDouble(5),
            reader.IsDBNull(6) ? null : DateOnly.ParseExact(reader.GetString(6), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            [.. distances.RootElement.EnumerateArray().Select(band => new QuoteDistance(
                Money.FromStorage(band.GetProperty("low").GetString()!),
                Money.FromStorage(band.GetProperty("high").GetString()!),
                band.GetProperty("role").GetString()!,
                band.GetProperty("days").ValueKind == JsonValueKind.Number ? band.GetProperty("days").GetDouble() : null))]);
    }

    // The quotes stored between two instants, each with how long after its own time it was asked, the quote job's runs
    // between them by what each came to, and the asks the name pages wrote between them with each no run answered, which
    // the Run page's row for the quote runs draws against the day's cap.
    public async Task<QuoteRunsView> QuoteRunsAsync(DateTimeOffset from, DateTimeOffset to)
    {
        await using var connection = Open();
        var asked = new List<(string Ticker, DateTimeOffset AskedAt, double DelayMinutes)>();
        var outcomes = new List<(string Outcome, int Runs)>();
        var asks = new List<(string Ticker, string AskedAt)>();
        var answered = new HashSet<(string, string)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = QuoteAsksBetween;
            command.Parameters.AddWithValue("$from", from.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$to", to.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                asks.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = QuoteRunsAnswering;
            command.Parameters.AddWithValue("$stage", QuoteStage);
            command.Parameters.AddWithValue("$from", from.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (!reader.IsDBNull(0) && !reader.IsDBNull(1))
                {
                    answered.Add((reader.GetString(0), reader.GetString(1)));
                }
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = QuotesBetween;
            command.Parameters.AddWithValue("$from", from.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$to", to.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                asked.Add((reader.GetString(0), Instant(reader.GetString(1)), (Instant(reader.GetString(2)) - Instant(reader.GetString(3))).TotalMinutes));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = QuoteRunsBetween;
            command.Parameters.AddWithValue("$stage", QuoteStage);
            command.Parameters.AddWithValue("$from", from.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$to", to.UtcDateTime.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                outcomes.Add((reader.GetString(0), reader.GetInt32(1)));
            }
        }

        return new QuoteRunsView(
            from,
            to,
            asked,
            outcomes,
            QuoteLimits.DailyCap,
            asks.Count,
            [.. asks.Where(ask => !answered.Contains(ask)).Select(ask => (ask.Ticker, Instant(ask.AskedAt)))]);
    }

    // The stage the quote job writes its rows under. The worker's own constant cannot be referenced from here, so the
    // word is stated and `read-surface` asserts the two agree.
    public const string QuoteStage = "quote";

    // ---- what the masthead's tiles read ----
    // see: Four tiles under the headline are worked by code from stored figures at the price the page draws

    const string TileQuartersOf = @"
        SELECT period_end, revenue, eps_actual, eps_estimate
        FROM reported_quarter
        WHERE ticker = $ticker
          AND fetched_at = (SELECT MAX(fetched_at) FROM reported_quarter WHERE ticker = $ticker AND session_date <= $on);
    ";

    const string KeptRateOf = @"
        SELECT forward_rate FROM dividend_reading
        WHERE ticker = $ticker AND fetched_at = (SELECT MAX(fetched_at) FROM dividend_reading WHERE ticker = $ticker AND new_york_day(fetched_at) <= $on);
    ";

    const string FetchedDividendOf = @"
        SELECT (SELECT payload FROM fundamentals_snapshot WHERE ticker = $ticker AND new_york_day(fetched_at) <= $on ORDER BY fetched_at DESC LIMIT 1),
               (SELECT payload FROM fundamentals WHERE ticker = $ticker AND filing_date <= $on ORDER BY filing_date DESC LIMIT 1);
    ";

    const string IndexOf = @"
        SELECT index_code FROM membership
        WHERE ticker = $ticker AND (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session)
        ORDER BY CASE index_code WHEN 'GSPC' THEN 0 WHEN 'MID' THEN 1 ELSE 2 END
        LIMIT 1;
    ";

    // The quarters of the newest fetch made on or before the night, as the tiles read them.
    public async Task<IReadOnlyList<EquityBrief.Core.Tiles.TileQuarter>> TileQuartersAsync(string ticker, DateOnly? on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TileQuartersOf;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", (on ?? DateOnly.MaxValue).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var quarters = new List<EquityBrief.Core.Tiles.TileQuarter>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            quarters.Add(new EquityBrief.Core.Tiles.TileQuarter(
                DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.IsDBNull(1) ? null : Money.FromStorage(reader.GetString(1)),
                reader.IsDBNull(2) ? null : Money.FromStorage(reader.GetString(2)),
                reader.IsDBNull(3) ? null : Money.FromStorage(reader.GetString(3))));
        }

        return quarters;
    }

    // The forward annual rate a share as the dividend the quarters fetch kept states it, and where none is kept as the
    // newest fundamentals fetch's dividend states it, the copy's read over the filing's; none where neither states one.
    public Task<decimal?> ForwardRateAsync(string ticker, DateOnly? on) =>
        OnceAsync("forward-rate", [ticker, on], () => ReadForwardRateAsync(ticker, on));

    async Task<decimal?> ReadForwardRateAsync(string ticker, DateOnly? on)
    {
        var day = (on ?? DateOnly.MaxValue).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = KeptRateOf;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$on", day);

            await using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return reader.IsDBNull(0) ? null : Money.FromStorage(reader.GetString(0));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = FetchedDividendOf;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$on", day);

            await using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                foreach (var column in new[] { 0, 1 })
                {
                    if (reader.IsDBNull(column))
                    {
                        continue;
                    }

                    using var payload = JsonDocument.Parse(reader.GetString(column));

                    if (payload.RootElement.TryGetProperty("dividend", out var part) && part.ValueKind == JsonValueKind.Object)
                    {
                        return part.TryGetProperty("forwardAnnualRate", out var rate) && rate.ValueKind == JsonValueKind.String
                            ? Money.FromStorage(rate.GetString()!)
                            : null;
                    }
                }
            }
        }

        return null;
    }

    // The index that held the name on a session, the S&P 500 first where two did.
    public Task<string?> IndexOfAsync(string ticker, DateOnly session) =>
        OnceAsync("index-of", [ticker, session], () => ReadIndexOfAsync(ticker, session));

    async Task<string?> ReadIndexOfAsync(string ticker, DateOnly session)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = IndexOf;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync() as string;
    }

    static DateTimeOffset Instant(string stamp) =>
        DateTimeOffset.ParseExact(stamp, ResearchRequests.Instant, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    const string OutstandingFor = @"
        SELECT state FROM research_request WHERE ticker = $ticker AND state = $state LIMIT 1;
    ";

    static async Task<string?> StateAsync(SqliteConnection connection, string ticker, string sql, (string Name, object Value) bound)
    {
        await using var reading = connection.CreateCommand();

        reading.CommandText = sql;
        reading.Parameters.AddWithValue("$ticker", ticker);
        reading.Parameters.AddWithValue(bound.Name, bound.Value);

        return await reading.ExecuteScalarAsync() as string;
    }

    public async Task<RequestWritten> WithdrawAsync(string ticker, DateTimeOffset askedAt)
    {
        await using var connection = Open();

        var asked = askedAt.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();

        command.CommandText = Withdraw;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$asked_at", asked);
        command.Parameters.AddWithValue("$settled_at", clock.UtcNow.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$reason", "taken out of the queue before it was written");

        if (await command.ExecuteNonQueryAsync() == 1)
        {
            return new RequestWritten(true, $"{ticker} was taken out of the queue.");
        }

        // Nothing moved, so the row is in some other state or is not there at
        // all. Which it is, is the answer: a report already being written is not
        // one that has not been generated.
        await using var reading = connection.CreateCommand();

        reading.CommandText = StateOf;
        reading.Parameters.AddWithValue("$ticker", ticker);
        reading.Parameters.AddWithValue("$asked_at", asked);

        var state = await reading.ExecuteScalarAsync() as string;

        return new RequestWritten(
            false,
            state is null
                ? $"nothing was taken out: no request for {ticker} was asked for at that instant."
                : $"nothing was taken out: {ticker}'s request is {state}, and only one nobody has started can be withdrawn.");
    }

    // The newest row of a name's passes that started at or after a request was asked for,
    // read by the order rows were written, whose run names the instant that pass started.
    const string PassSince = @"
        SELECT run_id FROM run_log
        WHERE run_id LIKE $like AND started_at >= $asked_at
        ORDER BY rowid DESC LIMIT 1;
    ";

    public async Task<IReadOnlyList<TimeSpan>> FinishedPassesAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PassRun.FinishedPasses;

        var passes = new List<TimeSpan>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (PassRun.Took(reader.GetString(0), reader.GetString(1)) is { } took)
            {
                passes.Add(took);
            }
        }

        return passes;
    }

    // When each request being written started its pass, where its pass has written a row.
    public async Task<IReadOnlyDictionary<RequestRow, DateTimeOffset?>> PassStartsAsync(IEnumerable<RequestRow> writing)
    {
        await using var connection = Open();

        var starts = new Dictionary<RequestRow, DateTimeOffset?>();

        foreach (var row in writing)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = PassSince;
            command.Parameters.AddWithValue("$like", PassRun.Like(row.Ticker));
            command.Parameters.AddWithValue("$asked_at", row.AskedAt.ToString(ResearchRequests.Instant, CultureInfo.InvariantCulture));

            starts[row] = await command.ExecuteScalarAsync() is string run ? PassRun.StartedAt(run) : null;
        }

        return starts;
    }

    public async Task<IReadOnlyList<RequestRow>> QueueAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Queue;

        var rows = new List<RequestRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new RequestRow(
                reader.GetString(0),
                RequestedAt(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : RequestedAt(reader.GetString(5)),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetString(10)));
        }

        return rows;
    }

    // The newest drain that stopped on an error, while no pass has started since it stopped: a pass started after it is
    // a later drain at work, and the stop is no longer what the queue waits on.
    // see: A drain that stops on an error writes a row of its own, and the queue page states it until a pass starts after it
    const string NewestDrainStop = @"
        SELECT s.started_at, s.ended_at, IFNULL(s.detail, '') FROM run_log s
        WHERE s.run_id LIKE $stops AND s.stage = $stage AND s.outcome = $failed
          AND NOT EXISTS (SELECT 1 FROM run_log p WHERE p.run_id LIKE $passes AND p.started_at > s.ended_at)
        ORDER BY s.ended_at DESC, s.rowid DESC
        LIMIT 1;
    ";

    public async Task<DrainStop?> DrainStoppedAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestDrainStop;
        command.Parameters.AddWithValue("$stops", DrainStops.Prefix + "%");
        command.Parameters.AddWithValue("$stage", DrainStops.Stage);
        command.Parameters.AddWithValue("$failed", DrainStops.Failed);
        command.Parameters.AddWithValue("$passes", PassRun.Prefix + "%");

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new DrainStop(
                DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture),
                reader.GetString(2))
            : null;
    }

    public static DateTimeOffset RequestedAt(string stored) =>
        DateTimeOffset.ParseExact(
            stored,
            ResearchRequests.Instant,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
