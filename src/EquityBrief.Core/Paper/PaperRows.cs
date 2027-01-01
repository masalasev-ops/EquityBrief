using EquityBrief.Core.Bars;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// A live rule's trade kept under a plan that buys at a price, as of a night: the family and stock, the night that listed
// it and its place, the listing close and the rule's own stop, target, trail and limit, the plan's order, and what became
// of it by the night: filled at its price on a session, ended unfilled at its window's last session, or neither, waiting;
// and once filled, its end, result and sale where they came by the night.
// see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
public sealed record PlannedTradeRow(
    string Owner,
    string Index,
    string Family,
    string Ticker,
    DateOnly Listed,
    int Place,
    decimal Entry,
    decimal? Stop,
    decimal? Target,
    decimal? Trail,
    int Cap,
    PlanOrder Order,
    DateOnly? FilledOn,
    decimal? Fill,
    bool NotFilled,
    DateOnly? EndedOn,
    double? Result,
    decimal? Sale)
{
    // Whether the rule keeping it is its family's live rule on its index, whose trades every page draws.
    public bool Live => Owner.StartsWith(Candidates.FamilyRecords.LivePrefix, StringComparison.Ordinal);

    // From the operator's correction of 2026-11-24 why it holds no fill as its fill row or its own table says, and the day that
    // was written: its window passed, its plan placed no price, or its revision was replaced; none where it holds a fill.
    public string? Why { get; init; }

    public DateOnly? WhyOn { get; init; }

    // Once filled, the session whose close fired its exit and what fired, its stop, its take-profit or its time limit, read
    // off its stock's closes as they traded; none while no close has fired it.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public DateOnly? FiredOn { get; init; }

    public string? FiredAs { get; init; }

    // Once sold because its version was replaced, those words, so no close is said to have fired it; none for every other.
    // see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
    public string? ClosedAs { get; init; }

    // Once filled, what it has sold of itself while it holds the rest, read off its stock's sessions as its walk sells it.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public PlanParts Parts { get; init; } = PlanParts.None;

    // Its order as it stands now, where the rules restart gave it a take-profit after the night read, which `Order` leaves out;
    // none for every other.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    public PlanOrder? Since { get; init; }

    // The days the strategy's own record bought and sold it where the news kept its account from that buy, none on every other.
    // see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
    public (DateOnly Bought, DateOnly? Sold)? Missed { get; init; }
}

// One trade a list or a book kept, in the one shape every paper account reads: the account it belongs to, by the
// registered rule's name or the page's own list, its family, its stock, the night it was listed on, its place that night,
// the close its plan was set at and its stop, none for a book's holding, the session it ended on, its result at its fill as
// its table stores it, which a page draws for a swing trade only where it cannot read it in multiples of the risk its own
// plan put up, its buy less its stop, and as a fraction of that close for a book's holding, its
// round trip as its table stores it, in multiples of its risk or as a fraction of its buy, its fill at the next session's
// open, the session of that fill, the open the bar store holds there now, and why it holds no fill. Paper trading's page
// reads besides its target, the distance its stop trails where its table stores one, the sessions it is given, which end
// of its plan its fill opened past and its edge as the fill stored them, a holding's sector and the reason its book sold
// it, and a swing trade's exit of the menu where its table names one, with its stop's distance in the night's typical
// moves.
public sealed record PaperRow(
    string Account,
    string Family,
    string Ticker,
    DateOnly Bought,
    int Place,
    decimal Entry,
    decimal? Stop,
    DateOnly? Ended,
    double? Result,
    bool Book,
    double? CostRisk,
    double? CostFraction,
    decimal? Fill = null,
    DateOnly? FilledOn = null,
    decimal? MarkedFrom = null,
    string? Unfilled = null,
    decimal? Target = null,
    decimal? Trail = null,
    int? Cap = null,
    string? Past = null,
    double? Edge = null,
    string? Sector = null,
    string? Reason = null,
    int? BookSize = null,
    int? Exit = null,
    double? RiskMoves = null,
    DateOnly? FiredOn = null)
{
    // A book holding's stop as its own exit placed it, which its orders name and its sizing never reads.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public decimal? ExitStop { get; init; }

    // The close a book sold half its holding at, none while it holds the whole or sells no half.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    public DateOnly? HalfSoldOn { get; init; }

    // Of a book that sells at the next open: the close its half's sale was decided at, what that half sold at, and why the whole of it
    // sells where the close that decided it is `FiredOn` and the open has not come.
    // see: Fundamentals sells at the next open after the close that decides it
    public DateOnly? HalfFiredOn { get; init; }

    public decimal? HalfSale { get; init; }

    public string? FiredWhy { get; init; }

    // The price a book's stop moves up to once half has sold: the close the sector heavyweights chose it at, and the buy of every
    // other book, as each book's own night reads it.
    public static decimal StopAfterHalf(string family, decimal chosen, decimal buy) => family == HeavyweightRule.Name ? chosen : buy;

    // The night a holding bought before the rules restart was given its stop and its take-profit, none for one bought with them; and
    // whether that take-profit sells half.
    public DateOnly? ExitAddedOn { get; init; }

    public bool TakesHalf { get; init; }

    // What it was given after the night read, none where that night held it already or it was given nothing.
    public AddedExit? AddedLater { get; init; }

    // The row as a night read it: a half sold at a later close had not sold yet, and a stop and a take-profit given on a later night
    // did not stand, though a holding sold since keeps those it was sold by.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    public PaperRow AsOf(DateOnly night)
    {
        var read = HalfSoldOn > night ? this with { HalfSoldOn = null, HalfSale = null } : this;

        return ExitAddedOn is not { } added || added <= night ? read
            : (Ended is null ? read with { ExitStop = null, Target = null } : read) with { AddedLater = new AddedExit(ExitStop, Target, TakesHalf, added) };
    }

    // Why its comparison never comes, none while it holds one or waits on it.
    public string? Uncompared { get; init; }

    // How a trade of no book ended, as its own table stored it or the close that fired its exit says, in an ending's words; none
    // while it is open, for a trade whose plan's own walk says it, and for one only its whole walk can say it of.
    // see: One function says which kind every trade's ending is and the kinds a page counts add up to the trades closed
    public string? Ending { get; init; }

    // Whether its exits are a stored plan's own, read off that plan rather than off the stop and the target its listing stored.
    public bool UnderPlan { get; init; }

    // A trade's stored reason in an ending's words: a dip's own, and the one of a trade closed because its version was replaced, which
    // stands in its own words since no exit of its rule's sold it.
    public static string? EndingOf(string? reason) => reason switch
    {
        ReplacedTrades.Closed => reason,
        DipEnd.Stop => PaperAccount.UnderStop,
        DipEnd.Limit => PaperAccount.TimeLimit,
        DipEnd.Exit => PaperAccount.OnItsSignal,
        _ => null,
    };

    // Whether its ending is read off the close its exit fired on: an ended trade with a target and a stop that no plan and no exit
    // of the menu moves.
    public bool EndsOnItsClose =>
        this is { Book: false, Ending: null, UnderPlan: false, Exit: null or 0, Trail: null, Target: not null, Ended: not null, FiredOn: not null };

    // The row with its ending read off that close, none where the close fired neither its target nor its stop and its time limit
    // had not come.
    public PaperRow EndedAt(decimal close) =>
        EndsOnItsClose ? this with { Ending = PaperAccount.EndedAs(close, Target, Stop, ExchangeClosures.SessionsUntil(Bought, FiredOn!.Value), Cap) } : this;
}

// What paper trading reads of a stock on the night: its company as the membership names it, its typical move and its
// 200-session average as the night's indicators stored them, and its GICS sector on the night as the membership files it,
// each none where none is stored.
public sealed record PaperStockRow(string Ticker, string? Company, double? TypicalMove, double? Average200, string? Sector = null);

// One rule's verdict in an index's newest monthly per-rule test, as the tester stored it.
public sealed record RuleTestRow(
    string RunId,
    string Month,
    string Family,
    string Rule,
    string Standing,
    string Words,
    string Against,
    string Unit,
    int? Units,
    int? Blocks,
    double? Adjusted,
    bool? Gate,
    bool? Stable,
    int? Counted,
    int? Better,
    double? Trimmed,
    bool? Counts,
    bool Passed,
    string? Why)
{
    // How many trades the rule it was read against and it left out because the paper accounts would refuse them, none on a test
    // that counts such trades and on one not judged.
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    public Loop.LeftOutCounts? LeftOut { get; init; }
}

// One test year of one rule in that test: its units and total, and the side it was read against's.
public sealed record RuleTestYearRow(string Family, string Rule, int Year, bool Complete, int Units, double Total, int ComparedUnits, double ComparedTotal);

// One row of the candidate register, as the pages and the paper accounts read it.
public sealed record CandidateRow(
    long Id,
    string Candidate,
    string Evaluator,
    string Event,
    string? Retires,
    DateTimeOffset RegisteredAt,
    string Parameters = "{}",
    string? Evidence = null,
    string EvaluatorVersion = "");

// A trade the operator took from a card, as the store holds it: the stock and when it was taken, the card it came from,
// the stock's sector, its fill and the session it is for, whether that fill is still the plan's buy awaiting the next
// session's open and whether the operator entered it, the plan it is managed by, and the exit the operator recorded.
// see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then
public sealed record TakenTradeRow(
    string Ticker,
    string TakenAt,
    string Index,
    string Family,
    DateOnly Night,
    string? Sector,
    decimal Fill,
    DateOnly FillDate,
    bool Provisional,
    bool Entered,
    decimal? Stop,
    decimal? Target,
    decimal? Trail,
    int? Cap,
    decimal? ExitPrice,
    DateOnly? ExitDate,
    string? FollowedThrough,
    DateOnly? EndedOn = null,
    decimal? EndPrice = null,
    string? EndReason = null,
    double? Result = null)
{
    // How many shares the operator says they bought, parts of a share allowed, and none for a trade recorded without them.
    // see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
    public decimal? Shares { get; init; }

    // Open while neither the operator's exit nor the night's follower has ended it.
    public bool IsOpen => ExitDate is null && EndedOn is null;

    // Whether it is of the stock an account placed on an index, who placed it named as the order changes name it.
    public bool Is(string index, string who, string ticker) =>
        string.Equals(Index, index, StringComparison.Ordinal)
        && string.Equals(Ticker, ticker, StringComparison.Ordinal)
        && string.Equals(SetupNames.WhoOf(Family, Candidates.OwnStepCandidate.NameOf(index)), who, StringComparison.Ordinal);
}

// One S&P 400 or 600 night as the index families stored it: the members read, the index's own breadth, whether its
// market check left its swing lists open, the settings its rules ran on and whether its sector heavyweights rebalanced.
// see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own
public sealed record IndexNightRow(string Index, DateOnly Session, int Members, double? Breadth, bool MarketOpen, string Settings, bool Rebalanced, string? Fault = null);
