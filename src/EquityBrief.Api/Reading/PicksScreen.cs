using EquityBrief.Core.Bars;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Returns;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The projection from stored rows to what a name's own region and the paper accounts draw.
//
// It sits beside `UniverseScreen` and derives for the reason that one does: four figures the screen
// draws are stored nowhere. What became of a trade as of the night drawn, which on a page for an earlier
// night is open where the store says it finished later. The sessions it was held, counted on the exchange
// calendar from the night it was listed. Its result in multiples of the risk it took, the stored return
// over the risk as a share of the buy. And where the price stood against the buy, read as ratios so a
// split since the listing moves neither side. Not in the read API, whose claim is that it computes
// nothing, and not in the page, whose claim is the same.
// see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
// see: Every trade the live list recommended is shown, and their share waits for the minimum the reason records wait for
public static class PicksScreen
{
    // Every trade as of a night, in the order the rows came: newest night first, and within a night the
    // order that night's list was drawn in, improving businesses first where it stored its readings and the
    // filter's own order where it stored none.
    // see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it
    // A trade a setup on provisional settings listed is marked so, by the setups handed in as provisional.
    // see: A family lists on provisional settings until its freeze, and nothing before the freeze counts toward a checkpoint
    public static IReadOnlyList<PickCell> Cells(IReadOnlyList<PickRow> rows, DateOnly asOf, IReadOnlySet<string>? provisional = null) =>
        PickCells.Of(rows, asOf, provisional);

    // A trade as the open trade rule reads it: the stock, the night, and what became of the plan its night
    // traded on its capped horizon, with whether an outcome row is stored at all.
    public static OpenTradeListing Listing(PickRow row) => PickCells.Listing(row);

    // The trades one setup family's filter keeps. A setup the page does not draw keeps every trade, as all does.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    public static IReadOnlyList<PickCell> OfSetup(IReadOnlyList<PickCell> cells, string? setup) =>
        setup is { } asked && SetupFamilies.Named(asked) is not null
            ? [.. cells.Where(cell => cell.Family == asked)]
            : cells;

    // The index trades their accounts bought, which alone a stock can be held on.
    public static IReadOnlyList<IndexTradeRow> TakenOnly(IReadOnlyList<IndexTradeRow> trades, OrderStatusBook book) =>
        [.. trades.Where(trade => book.OfFamily(trade.Family, trade.Ticker, trade.Listed)?.Untaken is null)];

    // From the 22.1 correction of 2026-11-11 the short-term dip's trade a stock is held on as of a night: the newest it bought
    // by the night that has not ended by it, none where it holds none.
    // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
    public static IndexTradeRow? HeldDip(IReadOnlyList<IndexTradeRow> dips, string ticker, DateOnly night) =>
        dips
            .Where(trade => string.Equals(trade.Ticker, ticker, StringComparison.Ordinal) && trade.Fill is not null && trade.Listed < night && (trade.EndedOn is null || trade.EndedOn > night))
            .OrderByDescending(trade => trade.Listed)
            .FirstOrDefault();

    // The held dip trade as the stock page draws a held trade: the night that listed it, its fill, its stop and its time
    // limit, open on the night.
    public static PickCell HeldDipCell(IndexTradeRow trade, string? company) =>
        new(
            trade.Ticker,
            company,
            trade.Listed,
            DipRule.Name,
            trade.Fill,
            trade.Stop,
            trade.Target,
            PickStatus.Open,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            Family: DipRule.Name,
            Setup: SetupFamilies.Dips.Label,
            Planned: trade.Entry,
            Cap: trade.Cap,
            FilledOn: trade.FilledOn)
        {
            UnderPlan = trade.UnderPlan,
        };

    // The trade an S&P 400's or 600's own pullback, breakout or drift holds a stock on as of a night: the newest listed before
    // the night that is open on it as the paper accounts read it, bought and not ended or with its exit fired and not yet sold; none
    // where it holds none.
    // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
    public static IndexTradeRow? HeldIndexTrade(IReadOnlyList<IndexTradeRow> trades, string ticker, DateOnly night) =>
        trades
            .Where(trade => string.Equals(trade.Ticker, ticker, StringComparison.Ordinal)
                && SetupFamilies.InPageOrder.Any(family => family.Name == trade.Family)
                && trade.Listed < night
                && IndexTrades([trade], NoCompanies)[0].Open)
            .OrderByDescending(trade => trade.Listed)
            .FirstOrDefault();

    static readonly IReadOnlyDictionary<string, string?> NoCompanies = new Dictionary<string, string?>(StringComparer.Ordinal);

    // The held index trade as the stock page draws a held trade: the night that listed it, its fill, its stop, its target or
    // its trailing stop, and its time limit, open on the night.
    public static PickCell HeldIndexCell(IndexTradeRow trade, string? company) =>
        new(
            trade.Ticker,
            company,
            trade.Listed,
            trade.Family,
            trade.Fill,
            trade.Stop,
            trade.Target,
            PickStatus.Open,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            Family: trade.Family,
            Setup: SetupFamilies.Named(trade.Family)?.Label ?? trade.Family,
            Trailing: trade.Trail is not null,
            Planned: trade.Entry,
            Cap: trade.Cap,
            FilledOn: trade.FilledOn)
        {
            UnderPlan = trade.UnderPlan,
        };

    // The setups whose trades the Run page's counts are held to: the S&P 500's three swing setups, and an S&P 400's or
    // 600's swing setups with the short-term dip among them.
    public static IReadOnlyList<string> Tabled(UniverseChoice universe) =>
        universe == Universes.Large
            ? [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name]
            : Core.Candidates.StoppedStrategies.Running([SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, DipRule.Name]);

    // The sector heavyweights' holdings as of a night, newest buy first and its sectors in order, each ended one with
    // its result, its size cut's return and the edge between them as the rule reads it, an open one with none.
    // see: A sector heavyweight's trade is scored by its percent return less the equal-weighted return of the size cut it was chosen from
    // An S&P 400's or 600's trades newest first, each named by its setup's label with its result before and after its
    // cost, and its sector heavyweights' holdings as the S&P 500's are drawn.
    // see: Every page reads one index at a time chosen under Universe, and every figure names its index
    public static IReadOnlyList<IndexTradeCell> IndexTrades(IReadOnlyList<IndexTradeRow> trades, IReadOnlyDictionary<string, string?> companies) =>
    [
        .. trades
            .OrderByDescending(trade => trade.Listed)
            .ThenBy(trade => trade.Place)
            .ThenBy(trade => trade.Ticker, StringComparer.Ordinal)
            .Select(trade => new IndexTradeCell(
                trade.Ticker,
                companies.GetValueOrDefault(trade.Ticker),
                trade.Family,
                SetupFamilies.Named(trade.Family)?.Label ?? trade.Family,
                trade.Listed,
                trade.Fill ?? trade.Entry,
                trade.Stop,
                trade.Target,
                trade.Trail is not null,
                trade.EndedOn,
                trade.Result,
                trade.Cost,
                trade.Result is { } result && trade.Cost is { } cost ? result - cost : null,
                trade.Fill is null ? trade.Unfilled ?? EquityBrief.Core.Ledger.TradeFills.Waiting : null,
                trade.EndedOn is { } fired && trade.Result is null && trade.Fill is not null
                    ? EquityBrief.Core.Cards.PaperAccount.WhyFired(trade.FiredClose, trade.Target, trade.Stop, trade.Trail, ExchangeClosures.SessionsUntil(trade.Listed, fired), trade.Cap)
                    : null,
                trade.Sale)),
    ];

    // A name's trades listed before the night its page draws, which is what "On the list before" states:
    // the night's own listing is the page's subject rather than one before it.
    public static IReadOnlyList<PickCell> Before(IReadOnlyList<PickRow> rows, DateOnly night) =>
        [.. Cells(rows, night).Where(cell => cell.Night < night)];

    // The trades a filter keeps. A status the screen does not filter by keeps every trade, as all does.
    public static IReadOnlyList<PickCell> Filtered(IReadOnlyList<PickCell> cells, string? status) =>
        status is { } asked && PickStatus.Filters.Contains(asked, StringComparer.Ordinal)
            ? [.. cells.Where(cell => cell.Status == asked)]
            : cells;

    // The trades counted, and the three figures that wait on the minimum computed only once both of its
    // counts are met. The counts are the run page's: the trades decided at their target or their stop
    // that set a bar, and the nights they were listed on, against the two minimums its reason records
    // wait on. A trade that ran out of time is finished and never in the share, as an unresolved setup is
    // never in a reason's, and it counts in the average result, which is what each trade earned. A share
    // over fewer is not drawn because it is not computed.
    // see: An unresolved setup is never a win
    public static PicksSummary Summary(IReadOnlyList<PickCell> cells, DateOnly? night = null)
    {
        var drawn = night ?? cells.Select(cell => (DateOnly?)cell.Night).Max() ?? DateOnly.MinValue;

        // A listing that repeated a trade still open is one move counted already, so it is in no count.
        // see: A repeat listing made before the rule reached the filter is marked and counted once
        var counted = cells.Where(cell => cell.RepeatOf is null).ToArray();
        var finished = counted.Where(cell => cell.Status is PickStatus.Target or PickStatus.Stopped or PickStatus.Time).ToArray();

        // A trade a setup on provisional settings listed is in neither the share nor the average: its
        // setup's record starts at its freeze.
        // see: A family lists on provisional settings until its freeze, and nothing before the freeze counts toward a checkpoint
        // The share is the rule's record, over every trade its rule listed, its account's cash deciding none of it.
        // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
        var listed = counted.Where(cell => Planned(cell) is PickStatus.Target or PickStatus.Stopped or PickStatus.Time).ToArray();
        var decided = listed.Where(cell => !cell.Provisional && ForwardReturnSeries.IsScored(Outcome(Planned(cell)), cell.BreakEven)).ToArray();
        var nights = decided.Select(cell => cell.Night).Distinct().Count();
        var met = decided.Length >= ReasonVerdict.MinimumResolved && nights >= ReasonVerdict.MinimumSessions;

        var results = listed.Where(cell => !cell.Provisional && cell.Result is not null).Select(cell => cell.Result!.Value).ToArray();

        return new PicksSummary(
            counted.Length,
            counted.Select(cell => cell.Night).Distinct().Count(),
            counted.Count(cell => cell.Status == PickStatus.Open),
            finished.Count(cell => cell.Status == PickStatus.Target),
            finished.Count(cell => cell.Status == PickStatus.Stopped),
            finished.Count(cell => cell.Status == PickStatus.Time),
            counted.Count(cell => cell.Status == PickStatus.Missing),
            decided.Length,
            nights,
            ReasonVerdict.MinimumResolved,
            ReasonVerdict.MinimumSessions,
            met ? 100.0 * decided.Count(cell => Planned(cell) == PickStatus.Target) / decided.Length : null,
            met ? decided.Average(cell => cell.BreakEven!.Value) : null,
            met && results.Length > 0 ? results.Average() : null,
            cells.Count - counted.Length,
            counted.Count(cell => cell.Provisional),
            counted.Count(cell => cell.Status == PickStatus.ToBuy),
            counted.Count(cell => cell.FiredAs is not null),
            counted.Count(cell => cell.Status == PickStatus.Waiting && cell.Night >= drawn),
            counted.Count(cell => cell.Status == PickStatus.Waiting && cell.Night < drawn),
            counted.Count(cell => cell.Status == PickStatus.NotFilled))
        {
            Night = drawn == DateOnly.MinValue ? null : drawn,
            NotBought = counted.Count(cell => cell.Status == PickStatus.NotBought),
            DecidedAtTarget = decided.Count(cell => Planned(cell) == PickStatus.Target),
        };
    }

    // What its rule's plan made of a trade, whether or not its account bought it.
    static string Planned(PickCell cell) => cell.OfPlan ?? cell.Status;

    // The stored outcome a status stands for, which the run page's own test of a scored setup reads.
    static string? Outcome(string status) => status switch
    {
        PickStatus.Target => ForwardReturnSeries.Win,
        PickStatus.Stopped => ForwardReturnSeries.Loss,
        _ => null,
    };

}
