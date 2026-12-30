using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// The halves and states the sums store a line under, as their rows spell them.
public static class VerdictHalves
{
    public const string Long = "long";

    public const string Recent = "recent";

    public const string Live = "live";

    public const string Walked = "walked";

    public const string Rebuilding = "rebuilding";
}

// One half of a rule's record as the newest finished sums run stored it: `long`, `recent` or `live`, how it stood and why,
// its record box's figure and its count, the account's trades, weeks, Sharpe ratio and worst fall beside its index's fund's,
// and its beta, same-sector and picking lines; each none where the row holds none.
public sealed record VerdictAccountView(
    string Half,
    string State,
    string? Why,
    DateOnly? First,
    DateOnly? Last,
    int Counted,
    double? RecordEdge,
    int Taken,
    int NoCash,
    int Weeks,
    double? Sharpe,
    double? Fall,
    DateOnly? FallHigh,
    DateOnly? FallLow,
    DateOnly? FallBack,
    int? FallWeeks,
    string Fund,
    double? FundSharpe,
    double? FundFall,
    int? FundFallWeeks,
    double? Beta,
    int? NoBeta,
    double? AfterBeta,
    int? SectorPicks,
    int? SectorLone,
    double? SectorEdge,
    double? EveryEdge,
    string? SectorWhy,
    int? PickingPicks,
    double? PickingShare)
{
    // How many of its trades the figure after beta is over; none on a row that holds no such figure.
    public int? AfterBetaPicks { get; init; }

    // The day the first of the trades its record counts was bought; none on a row written before it was stored and for a half
    // that bought nothing.
    public DateOnly? FirstBought { get; init; }

    // How those trades were held; none on a row written before it was stored.
    public HeldTradesView? Held { get; init; }
}

// How the trades of a half's record were held, over how many: the median of the sessions they were held and the sessions by which
// three in four had ended; the median of the lowest close each was held through, a share of the way from its buy to its stop, a
// book's a per cent of its buy; and the share that sold at their take-profit, none where none names one.
// see: A card draws its rule's record through the one piece its rule's page reads
public sealed record HeldTradesView(int Trades, int? MedianSessions, int? EndedWithin, double? WorstClose, double? ReachedTarget);

// One year of a half's record: its picks, their mean result less the benchmark, better, worse or even, and whether the half
// holds the year whole.
public sealed record VerdictYearView(string Half, int Year, int Picks, double? Edge, string? Call, bool Complete);

// One side of a half's picks against its index's 200-day average on each pick's night, the series read and its picks' mean.
public sealed record VerdictMarketView(string Half, string Side, string Series, int Picks, double? Edge);

// One revision of a rule's history as the sums lined it, with how many of its closed trades its comparison covers and why
// the rest are not in it; none on a row a run wrote before it counted them.
public sealed record VerdictRevisionView(
    int Number,
    DateOnly First,
    DateOnly? Last,
    string Changed,
    string Why,
    string? WhyFrom,
    string? NextChanged,
    int Trades,
    int Closed,
    double? Result,
    double? Edge,
    string Altered,
    string AlteredWords,
    ComparedCount? Compared = null);

// A family's rows of one sums run on an index.
public sealed record VerdictFamilyView(
    IReadOnlyList<VerdictAccountView> Accounts,
    IReadOnlyList<VerdictYearView> Years,
    IReadOnlyList<VerdictMarketView> Markets,
    IReadOnlyList<VerdictRevisionView> Revisions)
{
    public VerdictAccountView? Half(string half) => Accounts.FirstOrDefault(account => account.Half == half);

    // The year a half's first trade was bought in, or on a row written before that day was stored the first year it holds a pick
    // of; none for a half that holds none.
    // see: A card draws its rule's record through the one piece its rule's page reads
    public int? FirstYear(string half) =>
        Half(half)?.FirstBought is { } bought ? bought.Year
            : Years.Where(year => year.Half == half && year.Picks > 0).Select(year => (int?)year.Year).Min();

    // Whether any line of it is of past years, and not of the paper account since it started running alone.
    public bool HoldsPastYears => Accounts.Any(account => account.Half != VerdictHalves.Live);
}

// The newest finished sums run's rows on an index, by family, and the day it was worked; none where no run has finished.
public sealed record VerdictSumsView(string RunId, DateOnly WorkedOn, IReadOnlyDictionary<string, VerdictFamilyView> Families)
{
    // Whether the run counted a price rule's years from 2019 in its long test's own trades. A run before the tests were corrected
    // counted every pick there, one that came to no trade as nothing made.
    // see: A long test and its account from 2019 trade as the live orders do
    public bool CountsTrades => WorkedOn >= EquityBrief.Core.Paper.OldResults.TestsCorrected;

    public VerdictFamilyView? Of(string family) => Families.GetValueOrDefault(family);
}
