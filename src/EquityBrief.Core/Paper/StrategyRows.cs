namespace EquityBrief.Core.Paper;

// The strategies' trades and holdings as a page reads them, each through the one reader of the accounts: a live strategy's as its
// account holds it, and a variant's, a base list's and a record's as its own table does.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: Each strategy runs on paper without the news check beside its account

// The open trade holding a stock its setup's rules met again: the price paid and the session it was paid on, and its stop and
// the price it sells at, as its rule keeps them.
public sealed record HeldTradeFigures(decimal? Fill, DateOnly? FilledOn, decimal? Stop, decimal? Sale)
{
    // Why the account's order bought nothing where the fill step ended it unfilled, as a revision's replacement cancelling it.
    public string? Ended { get; init; }

    // The trading days its rule holds it at most; none for a dip's, whose table keeps no limit of a trade's own.
    public int? Cap { get; init; }
}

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

// A live book's holding's stop and take-profit as of a night, where it came from and the rules restart they were added at;
// none read for a variant's book.
public sealed record HoldingExit(bool Read, decimal? Stop, decimal? TakeProfit, string? TakeProfitFrom, DateOnly? AddedOn)
{
    public static HoldingExit None { get; } = new(false, null, null, null, null);
}

// One holding an index's sector heavyweights kept, as of a night: where it ended by the night, why, its result, its
// size cut's and its cost, each a fraction of its buy and none while it is held on the night, and the lead it was bought
// on, none where its book stored none, and its growth carried to the night, none where the book carried it to another.
public sealed record IndexHoldingRow(string Index, string Ticker, DateOnly EnteredOn, string Sector, decimal EntryClose, DateOnly? EndedOn, decimal? ExitClose, string? Reason, double? Result, double? CutReturn, double? Cost, double? Lead = null, double? Growth = null, decimal? Fill = null)
{
    // On the operator's review of PR 699, item 6, the live book's stop and take-profit as of the night and the rules restart
    // they were added at, read for the live book alone.
    public HoldingExit Exit { get; init; } = HoldingExit.None;

    // The session it was bought on, and the last morning the news kept its account from the buy its strategy made, none where the
    // account bought with its strategy.
    public DateOnly? FilledOn { get; init; }

    public DateOnly? HeldOn { get; init; }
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

    // The session it was bought on, and the last morning the news kept its account from the buy its strategy made, none where the
    // account bought with its strategy.
    public DateOnly? FilledOn { get; init; }

    public DateOnly? HeldOn { get; init; }
}

// A holding's close on a night beside its 200-session average there, each none where the store holds none.
public sealed record HeavyweightCloseRow(string Ticker, decimal? Close, double? Average200);

// One holding of Quality at a fair price as stored, read as of a night: the night it was chosen and its close there, its fill and the
// gaps it and its benchmark opened at, and its end, result, benchmark, round trip and edge where it ended by the night.
public sealed record QualityHoldingRow(
    string Ticker,
    DateOnly ChosenOn,
    decimal BuyClose,
    DateOnly? BoughtOn,
    decimal? Fill,
    double? Gap,
    double? BenchGap,
    DateOnly? EndedOn,
    string EndReason,
    double? Result,
    double? Benchmark,
    double? Cost,
    double? Edge)
{
    // From the operator's order of 2026-11-14 its stop under its buy, the price it takes profit at and where that came from,
    // none before it was bought.
    public decimal? Stop { get; init; }

    public decimal? TakeProfit { get; init; }

    public string? TakeProfitFrom { get; init; }

    // On the operator's ruling of 2026-11-14, clause 5, the night its stop and take-profit were added at the rules restart.
    public DateOnly? ExitAddedOn { get; init; }

    // The last morning the news kept its account from the buy its strategy made, none where the account bought with its strategy.
    public DateOnly? HeldOn { get; init; }
}

// One trade of the Fundamentals family as stored, read as of a night: the night it was chosen, the filing and the release behind it,
// its fill's gap and its benchmark's, and its end where it ended by the night.
public sealed record ImprovingTradeRow(string Ticker, DateOnly ChosenOn, DateOnly Filed, DateOnly? Released, DateOnly? BoughtOn, double? Gap, double? BenchGap, DateOnly? EndedOn, string EndReason)
{
    // The close of the night it was chosen on, which its gap is read from.
    public decimal? BuyClose { get; init; }

    // From the operator's order of 2026-11-14 its fill, its stop under it, the price it takes profit at and where that came
    // from, none before it was bought.
    public decimal? Fill { get; init; }

    public decimal? Stop { get; init; }

    public decimal? TakeProfit { get; init; }

    public string? TakeProfitFrom { get; init; }

    // On the operator's ruling of 2026-11-14, clause 5, the night its stop and take-profit were added at the rules restart.
    public DateOnly? ExitAddedOn { get; init; }

    // The last morning the news kept its account from the buy its strategy made, none where the account bought with its strategy.
    public DateOnly? HeldOn { get; init; }
}

// A live position as its book stored it: the stock, the night it was chosen, its gap to the fill, and its end and result
// where it ended by the newest night.
public sealed record OwnExitLive(string Ticker, DateOnly ChosenOn, double? Gap, DateOnly? EndedOn, double? Result);

// One pick a rule of its own keeps on a night, or one a registered rule's list kept.
public sealed record RulePickRow(string Rule, string Ticker, DateOnly Session, int Place, decimal Entry, decimal Stop, decimal? Target, double? RewardToRisk, string Why);
