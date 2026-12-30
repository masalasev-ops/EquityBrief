using System.Text.Json;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// What an account did with an order the news kept from buying on a morning its strategy's own record bought it, as the night's
// account step stored it: waiting still, bought on a later morning, sold since, or ended with nothing bought and why. The strategy's
// own tables stay as they are and are the account without the read before a buy, so a row stands only where the two differ.
// see: Each strategy runs on paper without the news check beside its account
public sealed record HeldFill(string Index, string Owner, string Family, string Ticker, DateOnly Listed, DateOnly Night, string State, DateOnly FirstHeld, DateOnly LastHeld)
{
    public const string Waiting = "waiting";

    public const string Bought = "bought";

    public const string Sold = "sold";

    public const string Ended = "ended";

    // The reshuffle a book placed the order again on and that night's close, none while the order is the one its own night placed.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    public DateOnly? PlacedOn { get; init; }

    public decimal? PlacedClose { get; init; }

    public DateOnly? FilledOn { get; init; }

    public decimal? Fill { get; init; }

    // The night of the stopped buy this pick was lost to, none on an account's own order. A stock the news kept an account from is
    // held by its strategy's own record all the same, so its rule picks it on no night until that trade has ended: a row naming
    // that buy is what a pick of such a night came to with no news read for it, which no account ever made.
    // see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
    public DateOnly? LostTo { get; init; }

    // A book's own exits as its account's buy placed them, none on an order under a plan, which places its own from its fill. A
    // pick lost to a stopped buy carries the stop its own plan placed at its buy, which its size is read from.
    public decimal? Stop { get; init; }

    public decimal? TakeProfit { get; init; }

    // Where that take-profit came from, in the form the books' own tables keep it.
    public string? TakeProfitFrom { get; init; }

    public bool TakesHalf { get; init; }

    public DateOnly? HalfSoldOn { get; init; }

    // Of a trade its strategy sells at the next open: the close that decided its sale, whose reason stands beside it while that open has
    // not come; the close that decided its half's; and the price that half sold at, which every other book counts at its take-profit.
    // see: Fundamentals sells at the next open after the close that decides it
    public DateOnly? FiredOn { get; init; }

    public DateOnly? HalfFiredOn { get; init; }

    public decimal? HalfSale { get; init; }

    // What such a trade made beside the index's other stocks bought at the same open and sold at the same next open, as a fraction, where
    // its rule's own record compared it; none on every other row.
    public double? Edge { get; init; }

    // What a pick lost to a stopped buy sold of itself under its plan while it held the rest, as the store keeps it, none where it
    // sold nothing apart. An account's own trade reads its parts off its plan's order, which a lost pick's row names nowhere.
    public string? Parts { get; init; }

    public IReadOnlyList<PartSale> PartsSold => Parts is { } stored ? JsonSerializer.Deserialize<PartSale[]>(stored) ?? [] : [];

    public static string? PartsAs(IReadOnlyList<PartSale> sold) => sold.Count > 0 ? JsonSerializer.Serialize(sold) : null;

    public DateOnly? EndedOn { get; init; }

    public decimal? Sale { get; init; }

    public double? Result { get; init; }

    public string? Reason { get; init; }

    // The last morning by the night it is read on that the news kept it from buying, none on a night before the first.
    public DateOnly? HeldBy { get; init; }

    public (string Index, string Owner, string Ticker, DateOnly Listed) Key => (Index, Owner, Ticker, Listed);

    // Each order's row as a night read it: the newest written by that night, or the first written after it where the step missed
    // that night, with what came after the night taken off.
    public static IReadOnlyDictionary<(string Index, string Owner, string Ticker, DateOnly Listed), HeldFill> On(IEnumerable<HeldFill> stored, DateOnly night) =>
        stored
            .Where(row => row.Listed <= night)
            .GroupBy(row => row.Key)
            .ToDictionary(
                group => group.Key,
                group => (group.LastOrDefault(row => row.Night <= night) ?? group.First()).AsOf(night));

    HeldFill AsOf(DateOnly night)
    {
        // A sale the next open makes was decided, and why, once the close that decided it was in.
        var decided = FiredOn <= night;
        var read = State is Sold or Ended && EndedOn > night
            ? this with { State = FilledOn is null ? Waiting : Bought, EndedOn = null, Sale = null, Result = null, Edge = null, Reason = decided ? Reason : null }
            : this;

        read = read with
        {
            FiredOn = decided ? read.FiredOn : null,
            Reason = FiredOn > night ? null : read.Reason,
            HalfFiredOn = read.HalfFiredOn <= night ? read.HalfFiredOn : null,
            HalfSale = read.HalfSoldOn <= night ? read.HalfSale : null,
            HalfSoldOn = read.HalfSoldOn <= night ? read.HalfSoldOn : null,
            HeldBy = FirstHeld == NeverHeld ? null : LastHeld <= night ? LastHeld : FirstHeld <= night ? FirstHeld : null,
        };

        return read.FilledOn > night ? read with { State = Waiting, FilledOn = null, Fill = null, Stop = null, TakeProfit = null, TakeProfitFrom = null, TakesHalf = false, HalfSoldOn = null, Parts = null }
            : read.PartsSold is { Count: > 0 } sold && sold[^1].On > night ? read with { Parts = PartsAs([.. sold.Where(part => part.On <= night)]) }
            : read;
    }

    // The strategy's own trade under a plan as its account holds it, the strategy's own buy and sale kept beside it.
    public PlannedTradeRow Over(PlannedTradeRow row) => row with
    {
        Missed = row.FilledOn is { } bought ? (bought, row.EndedOn) : null,
        FilledOn = FilledOn,
        Fill = Fill,
        NotFilled = State == Ended,
        EndedOn = State == Sold ? EndedOn : null,
        Result = Result,
        Sale = Sale,
        Why = State == Ended ? Reason : null,
        WhyOn = State == Ended ? EndedOn : null,
    };

    // The strategy's own row as its account holds it, a book's holding with the exits its account's own buy placed, and with the
    // reshuffle that placed its order again in place of the night that chose it.
    public PaperRow Over(PaperRow row)
    {
        var read = row with
        {
            Bought = PlacedOn ?? row.Bought,
            Entry = PlacedClose ?? row.Entry,
            Fill = Fill,
            FilledOn = FilledOn,
            MarkedFrom = null,
            Unfilled = State == Ended ? Reason : null,
            Past = null,
            Ended = State == Sold ? EndedOn : null,
            Result = Result,
            Edge = null,
            Uncompared = State == Sold ? Paper.Uncompared.HeldBack : null,
            HalfSoldOn = HalfSoldOn,
            HalfFiredOn = HalfFiredOn,
            HalfSale = HalfSale,
            FiredOn = FiredOn,
            FiredWhy = State == Bought && FiredOn is not null && Reason is { } decided ? NextOpenSales.Why(decided) : null,
        };

        return !row.Book ? read : read with
        {
            ExitStop = Stop,
            Target = TakeProfit,
            TakesHalf = TakesHalf,
            ExitAddedOn = null,
            AddedLater = null,
            Reason = State == Sold ? Reason : null,
        };
    }

    // A dip's trade, whose table reads an order that bought nothing as ended with why.
    public IndexTradeRow Over(IndexTradeRow row) => row with
    {
        EndedOn = State is Sold or Ended ? EndedOn : null,
        Result = Result,
        Cost = null,
        Fill = Fill,
        Unfilled = State switch { Ended => Reason, Waiting => TradeFills.Waiting, _ => null },
        FiredClose = null,
        Sale = Sale,
        FilledOn = FilledOn,
    };

    // A book's holding as its card reads it. It carries no comparison: the index's other stocks were bought on another morning.
    public QualityHoldingRow Over(QualityHoldingRow row)
    {
        var close = PlacedClose ?? row.BuyClose;

        return row with
        {
            ChosenOn = PlacedOn ?? row.ChosenOn,
            BuyClose = close,
            BoughtOn = FilledOn,
            Fill = Fill,
            Gap = GapOver(close),
            BenchGap = null,
            EndedOn = State == Sold ? EndedOn : null,
            EndReason = State == Sold && Reason is { } why ? why : StillOpen,
            Result = Result,
            Benchmark = null,
            Cost = null,
            Edge = null,
            Stop = Stop,
            TakeProfit = TakeProfit,
            TakeProfitFrom = TakeProfitFrom,
            ExitAddedOn = null,
            HeldOn = HeldBy,
        };
    }

    public ImprovingTradeRow Over(ImprovingTradeRow row) => row with
    {
        BoughtOn = FilledOn,
        Gap = row.BuyClose is { } close ? GapOver(close) : null,
        BenchGap = null,
        EndedOn = State == Sold ? EndedOn : null,
        EndReason = State == Sold && Reason is { } why ? why : StillOpen,
        Fill = Fill,
        Stop = Stop,
        TakeProfit = TakeProfit,
        TakeProfitFrom = TakeProfitFrom,
        ExitAddedOn = null,
        HeldOn = HeldBy,
    };

    public IndexHoldingRow Over(IndexHoldingRow row) => row with
    {
        EnteredOn = PlacedOn ?? row.EnteredOn,
        EntryClose = PlacedClose ?? row.EntryClose,
        EndedOn = State == Sold ? EndedOn : null,
        ExitClose = Sale,
        Reason = State == Sold ? Reason : null,
        Result = Result,
        CutReturn = null,
        Cost = null,
        Growth = null,
        Fill = Fill,
        FilledOn = FilledOn,
        HeldOn = HeldBy,
        Exit = Over(row.Exit),
    };

    public HeavyweightHoldingRow Over(HeavyweightHoldingRow row) => row with
    {
        EnteredOn = PlacedOn ?? row.EnteredOn,
        EntryClose = PlacedClose ?? row.EntryClose,
        EndedOn = State == Sold ? EndedOn : null,
        ExitClose = Sale,
        Reason = State == Sold ? Reason : null,
        Result = Result,
        CutReturn = null,
        Growth = null,
        Fill = Fill,
        FilledOn = FilledOn,
        HeldOn = HeldBy,
        Exit = Over(row.Exit),
    };

    // The days an order no news held was held on. An account of Quality or Fundamentals whose rule's own record bought at an open
    // outside the range its order states, or sold at a close where the account sells at the next open, carries what it did in the same
    // form, and none of its days is a held one.
    // see: Quality at a fair price and Fundamentals buy only in the range their pages state
    // see: Fundamentals sells at the next open after the close that decides it
    public static DateOnly NeverHeld { get; } = DateOnly.MaxValue;

    // That record's own row as its account holds it, bought in its range. A trade bought and sold on the days that record's was is
    // compared as that record is, its lead moved by what the price it paid changed of its result, and one sold at the open after the
    // close that sold that record's by the lead worked to that open; one of other days never is.
    public PaperRow InItsRange(PaperRow row)
    {
        var alike = OnItsDays(row.FilledOn, row.Ended);

        return Over(row) with
        {
            Edge = !alike ? null : FiredOn is null ? Moved(row.Edge, row.Result, 1.0) : Edge,
            Uncompared = State != Sold ? null : alike ? row.Uncompared : Paper.Uncompared.InItsRange,
        };
    }

    // The same of a holding as its card reads it, its cost and its lead in percentage points.
    public QualityHoldingRow InItsRange(QualityHoldingRow row)
    {
        var alike = OnItsDays(row.BoughtOn, row.EndedOn);

        return Over(row) with
        {
            BenchGap = FilledOn is not null && FilledOn == row.BoughtOn ? row.BenchGap : null,
            Benchmark = alike ? row.Benchmark : null,
            Cost = alike ? row.Cost : null,
            Edge = alike ? Moved(row.Edge, row.Result, 100.0) : null,
        };
    }

    public ImprovingTradeRow InItsRange(ImprovingTradeRow row) =>
        Over(row) with { BenchGap = FilledOn is not null && FilledOn == row.BoughtOn ? row.BenchGap : null };

    bool OnItsDays(DateOnly? bought, DateOnly? ended) => State == Sold && FilledOn == bought && (FiredOn ?? EndedOn) == ended;

    double? Moved(double? lead, double? before, double points) => lead is { } own && before is { } made && Result is { } now ? own + ((now - made) * points) : null;

    // What a holding's end reads as in its book's own table while it is held.
    const string StillOpen = "open";

    // What the account paid over the close its order was placed on, as a book's table keeps a holding's gap.
    double? GapOver(decimal close) => Fill is { } paid && close > 0m ? Statistic.FromRatio((paid - close) / close) : null;

    // A sector heavyweight's stop and take-profit are placed from the close it was chosen at, so an order its own night placed
    // carries them while it waits, and one placed again at a reshuffle carries none until it buys.
    HoldingExit Over(HoldingExit placed) =>
        !placed.Read || (Fill is null && PlacedOn is null) ? placed : new HoldingExit(true, Stop, TakeProfit, TakeProfitFrom, null);
}
