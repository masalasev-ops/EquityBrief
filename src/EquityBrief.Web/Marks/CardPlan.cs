using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Web.Marks;

// What a card draws in its plan's place where a trade holds its stock or an order of an earlier night still waits for it, and the
// figures worked on the card's own plan as the page is drawn: the last day of its hold, and what could hit it by then. Each is
// worked where it is read, so a card whose plan or night changes never keeps a figure of another plan or another night.
// see: A held trade's plan card reads the trade its account holds, and sells as its account sells
// see: A card labels the rule's checks and the plan it trades apart, each with its own figures and its own reward against risk
public sealed partial record DecisionCardView
{
    // The trade its rule's account held in the stock at the end of the night drawn, drawn with no order beside it.
    public OrderStatus? Trade { get; init; }

    // How that trade's plan sells it, worked from the price paid; none for a book's, and for one part of which has sold, whose exits
    // are its account's own.
    public PlanSaleView? TradeSale { get; init; }

    // Whether part of that trade has sold while its account holds the rest.
    public bool PartSold { get; init; }

    // The stop that trade was bought with, where it has been raised since: what its plan risked, which no raised stop changes.
    public decimal? FirstStop { get; init; }

    public bool StopRaised => FirstStop is { } first && first != Stop;

    // The stop the plan's risk is read from.
    decimal? RiskedTo => FirstStop ?? Stop;

    // An order of an earlier night still waiting, whose plan the card draws in the place of one no order was placed on.
    public OrderStatus? Waits { get; init; }

    // Whether its night placed no order on it and nothing stands behind it to draw: a stock its strategy's list held back whose
    // account bought none of it.
    // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
    public bool Unplaced => HeldAgain is { Ordered: false } && Trade is null && Waits is null;

    // Such a card as every page draws it: its rule's checks and record stand, and it states no price to buy or sell at, no size, no
    // last day and no flag of a buy.
    public DecisionCardView WithNoOrder() => this with
    {
        Stop = null,
        Target = null,
        Management = null,
        Money = null,
        Hits = null,
        Cap = null,
        Trail = null,
        PlanFlags = null,
        Odds = null,
        Zone = null,
        TakeProfit = null,
        NotPlaced = null,
    };

    // The night the page drawing it is for, none where that is the card's own.
    public DateOnly? DrawnOn { get; init; }

    public DateOnly Drawn => DrawnOn is { } on && on > Night ? on : Night;

    // The stock's earlier reports' moves, in per cent of the close before each, which the plan drawn is held to.
    public IReadOnlyList<double> ReportMoves { get; init; } = [];

    // What a share costs to buy and sell, and the share of the plan's risk the card warns at.
    public decimal? TripEach { get; init; }

    public double TripWarnsAt { get; init; } = CardSettings.DefaultRoundTripRisks;

    // The strategy whose plan the card draws, another's where that one holds the stock or waits for it.
    public string PlanFamily => Trade?.Family ?? Waits?.Family ?? Family;

    // Whether the account of the plan drawn sells it at the close that decides it, by the night that plan was listed on.
    // see: One function states how an account sells and every page states an exit by it
    public bool AtThatClose => HowItSells.AtThatClose(PlanFamily, Trade?.Listed ?? Waits?.Listed ?? Night);

    // The sale the plan drawn was registered with, worked from the price it buys at or bought at.
    public PlanSaleView? Sale => Trade is null ? Zone?.Sale : TradeSale;

    // Each price it sells at on a rise, lowest first, with how much of it sells there where that is not the whole: the parts its plan
    // sells in, else its target, or the one price its plan or its book takes profit at where it names no target.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public IReadOnlyList<(string? Share, decimal Price)> SellsAbove
    {
        get
        {
            var parts = Sale?.Parts().Where(part => part.Price is not null).ToArray() ?? [];

            return parts.Length > 0 ? [.. parts.Select(part => ((string?)(part.Kind == SalePart.TakeProfitOnTheRest ? part.RestWords : part.Words), part.Price!.Value))]
                : (Target ?? Sale?.Aim ?? TakeProfit?.Price) is { } price ? [(TakeProfit is { Half: true } ? "half" : null, price)]
                : [];
        }
    }

    // The price the plan drawn buys at: what was paid, the price it waits for, or its night's close; none where it places none.
    public decimal? Buys => Unplaced ? null : Trade is { } held ? held.Paid : Zone is { } zone ? zone.NoBuy ? null : zone.Price : Entry;

    // The stock's typical daily move the order drawn was placed with, none for a card holding no order.
    public double? TypicalDay { get; init; }

    // How far under its own price a plan buying at one places its stop, in typical days' moves; none for a card whose plan is its
    // rule's own, whose checks state it.
    public double? StopInTypicalDays => Zone is null ? null : Distances.InTypicalDays(Buys, Stop, TypicalDay);

    // The last day of its hold: counted from the day it was bought, by its rule's own most days where its card stores no limit, or for
    // one bought at the next open as its night counted it. None for an order waiting for its price, whose buy has no day yet, and for
    // a strategy with no time limit.
    public DateOnly? HoldEnds =>
        Trade is { } held ? (Cap ?? TimeLimit) is { } most && held.BoughtOn is { } bought ? ComingUp.LimitEnds(bought, most) : null
        : Cap is null || Zone is not null ? null
        : Hits?.Through;

    // The day its last way out names: the last day of its hold, or for a strategy with no time limit about its next reshuffle, while
    // that is still ahead.
    // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
    public DateOnly? LastExit =>
        HoldEnds is { } ends ? ends
        : Cap is not null || Zone is not null ? null
        : TimeLimit is { } most ? CardHitsReading.HoldThrough(Night, most)
        : PlanOdds.SellsWithNoTimeLimit(PlanFamily) && Hits?.Through is { } reshuffled && reshuffled > Drawn ? reshuffled
        : null;

    // The day what could hit it is read to: the last day of its hold, or from the night drawn as many trading days as its plan holds
    // a trade, a month of them where it sets no limit.
    DateOnly ReadTo => HoldEnds ?? CardHitsReading.HoldThrough(Drawn, Trade is null ? Sale?.Cap ?? Cap : null);

    // What could hit it after the night drawn, the events read again from their committed table where the days read are not the ones
    // its night read, the reports and the dividend held to the plan drawn, and a dividend's date only while it is ahead.
    // see: Market events inside a hold are read from a committed table of the Fed's and the BLS's own dates, and asked of no provider
    public CardHitsView? Ahead
    {
        get
        {
            if (Hits is not { } read)
            {
                return null;
            }

            var through = ReadTo;
            var asRead = Drawn == Night && through == read.Through;
            var (events, past) = asRead ? ([], []) : MarketEvents.Within(Drawn.AddDays(1), through);
            IReadOnlyList<double> moves = [.. ReportMoves.TakeLast(read.Reactions)];
            var held = moves.Count > 0 ? CardHitsReading.Reactions(moves, null, null, Buys, RiskedTo) : null;
            var paid = read.DividendDate is { } on && on > Drawn && on <= through;

            return read with
            {
                Through = through,
                Reactions = held?.Count ?? read.Reactions,
                MedianRisks = held is null ? read.MedianRisks : held.MedianRisks,
                PastTheStop = held?.PastTheStop ?? read.PastTheStop,
                DividendDate = paid ? read.DividendDate : null,
                DividendRisks = paid && read.DividendAmount is { } share && Buys is { } buy && RiskedTo is { } stop && buy > stop ? Statistic.FromRatio(share / (buy - stop)) : null,
                DividendPercent = paid && read.DividendAmount is { } each && RiskedTo is null && Buys is { } bought && bought > 0m ? Statistic.FromRatio(each / bought * 100m) : null,
                DividendPassed = read.DividendDate is { } gone && gone <= Drawn ? gone : null,
                Events = asRead ? read.Events : [.. events.Select(one => (one.Date, one.Name))],
                PastTheTable = asRead ? read.PastTheTable : past,
            };
        }
    }

    // A checklist line as the card draws it: its cost to trade worked on the plan drawn, its next report said from its own night on a
    // later one's page, and every other as its night stored it.
    public CardLineView Checked(CardLineView line) =>
        line.Name == CardLines.CostName && CardLinesDrawn.Cost(line.Words, TripEach, Entry, Buys, RiskedTo, TripWarnsAt) is { } cost
            ? line with { Verdict = MarkOf(cost.Warns ? CardVerdict.Warn : CardVerdict.Tick), Words = cost.Words }
        : line.Name == CardLines.EarningsName && CardLinesDrawn.Report(line.Words, Night, Drawn) is { } report
            ? line with { Verdict = report.Passed ? MarkOf(CardVerdict.Note) : line.Verdict, Words = report.Words }
        : line;

    static string MarkOf(CardVerdict verdict) => new CardLine(0, string.Empty, verdict, string.Empty).Mark;

    // The card with the trade its rule's account holds in the stock in its plan's place, at the price paid and the exits that account
    // sells it by, and no order, size or flag of a buy beside it. A trade placed under no plan is held to the limit given, or to the
    // card's own where the card is its strategy's.
    public DecisionCardView AsHeld(OrderStatus trade, PlannedTradeRow? plan = null, PlanSaleView? sale = null, int? limit = null)
    {
        var order = plan is null ? null : plan with { FilledOn = trade.BoughtOn, Fill = trade.Paid, NotFilled = false, EndedOn = null, Result = null, Sale = null };
        var written = trade.Kind != OrderStatus.NotRecorded;
        var stop = trade.Stop ?? (written ? null : order is null ? Stop : PlannedTrades.StopNow(order));
        var target = trade.TakeProfit ?? (written ? null : order is null ? Target : PlannedTrades.TakeProfitNow(order));
        var whole = order is not { Parts.Sold.Count: > 0 } && trade.HalfSold is null;
        var sells = whole ? sale : null;
        var takes = target is { } price ? TakesProfitAt(price, stop, trade, order, sells) : null;
        var ours = trade.Family == Family;
        var days = order?.Cap ?? limit ?? (ours ? Cap : null);
        var trail = order is not null ? PlannedTrades.TrailOf(order) : ours ? Trail : null;

        return this with
        {
            Trade = trade,
            TradeSale = sells,
            PartSold = !whole,
            FirstStop = order is not null ? PlannedTrades.StopOf(order) : whole ? stop : Stop,
            Waits = null,
            Zone = null,
            Stop = stop,
            Target = target,
            TakeProfit = takes,
            Cap = days,
            Trail = trail,
            Management = !written && order is null && trade.Stop is null && trade.TakeProfit is null ? Management
                : sells is not null ? sells.Steps()
                : EquityBrief.Core.Cards.Management.Held(
                    stop,
                    target,
                    trail,
                    days,
                    HowItSells.IsBook(trade.Family),
                    !whole,
                    trade.Family == Core.Families.HeavyweightRule.Name,
                    Sales,
                    takes?.Half == true,
                    (sale?.Steps() ?? Management)?.FirstOrDefault(line => line.Contains(" closes above ", StringComparison.Ordinal)),
                    trade.AtThatClose),
            Money = null,
            PlanFlags = null,
            NotPlaced = null,
        };
    }

    // Where a held trade's take-profit came from: its plan's own words, or a book's off the card of the night it was picked, worked
    // again from the price paid where its exits were placed from that price. A trade placed under no plan states its price alone, since
    // no plan of a later night placed it.
    TakeProfitView TakesProfitAt(decimal price, decimal? stop, OrderStatus trade, PlannedTradeRow? order, PlanSaleView? sale) =>
        sale?.TakeProfit is { } registered && registered.Price == price ? registered
        : order is not null ? new TakeProfitView(price, TakeProfitSource.Own) { Said = PlannedTrades.TakeProfitFromWords(order), AddedOn = order.Order.TakeProfitAddedOn }
        : TakeProfit is not { } own || !HowItSells.IsBook(trade.Family) || trade.Listed != Night ? new TakeProfitView(price, TakeProfitSource.Own)
        : own.Price == price && Stop == stop ? own
        : own with { Price = price, Buy = own.Measured == TakeProfitView.TheBuy ? trade.Paid : own.Buy, Stop = stop, Source = own.Source == TakeProfitSource.Risk ? own.Source : TakeProfitSource.Own, TurnedDownOn = null };

    // The card of an earlier night as a page of a later one draws it: its price held to that page's own close, its order and its
    // checks said as the night's they are.
    // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
    public DecisionCardView DrawnAt(DateOnly night, decimal? close) =>
        night <= Night ? this : this with
        {
            DrawnOn = night,
            Zone = Zone is { NoBuy: false } zone ? zone with { Now = close, PlacedOn = zone.PlacedOn ?? Night } : Zone,
        };
}
