using EquityBrief.Core.Candidates;

namespace EquityBrief.Core.Paper;

// What Paper trading's accounts read of the store, through the one reader the read surface and the worker share, so the
// page and the worker work the same figures from the same rows.
// see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words
public interface IPaperReads
{
    // Every list's and book's trades on an index, each held back by the news as its account held it on a night, the newest where
    // none is named.
    Task<IReadOnlyList<PaperRow>> PaperRowsAsync(string index, DateOnly? on = null);

    Task<IReadOnlyList<PlannedTradeRow>> PlannedTradesAsync(string index, DateOnly on);

    Task<IReadOnlyList<PickRow>> PicksAsync(DateOnly on, string? ticker = null);

    Task<IndexNightRow?> IndexNightAsync(string index, DateOnly on);

    Task<IReadOnlyList<CandidateRow>> RegisteredCandidatesAsync();

    Task<IReadOnlyList<TakenTradeRow>> TakenTradesAsync();

    Task<IReadOnlyList<FamilyReplayRow>> FamilyReplaysAsync();

    Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> ClosesAsync(IReadOnlyList<string> tickers, DateOnly from);

    // Each stock's close as it traded on each session from a day, where the store holds one, which a split is read from.
    Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> TradedClosesAsync(IReadOnlyList<string> tickers, DateOnly from);

    // Each stock's dividends with an ex-dividend date after a day, oldest first, each as a share was paid on its date.
    // see: Paper trades count their dividends as the funds do
    Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly On, decimal AShare)>>> DividendsAsync(IReadOnlyCollection<string> tickers, DateOnly after);

    // The stored opens of the stocks and sessions given alone.
    Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> OpensAsync(IReadOnlyList<(string Ticker, DateOnly Session)> sessions);

    Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), (double? Cost, decimal? Value)>> MemberCostsAsync(string index, IReadOnlyList<(string Ticker, DateOnly Session)> bought);

    Task<IReadOnlyDictionary<DateOnly, (double? Breadth, double? VixOverMedian)>> ExposureNightsAsync(string index, IReadOnlyList<DateOnly> nights);

    Task<DateOnly?> ModelCutoffAsync();

    Task<IReadOnlyDictionary<DateOnly, decimal>> FundClosesAsync(string series, DateOnly from);

    Task<(IReadOnlyList<RuleTestRow> Rules, IReadOnlyList<RuleTestYearRow> Years)> RuleTestsAsync(string index, string history = Loop.LongTest.Standing);

    // Every change the monthly run's tester passed on an index stating a change, oldest first.
    Task<IReadOnlyList<Loop.LoopPass>> LoopPassesAsync(string index);

    Task<IReadOnlyList<DateOnly>> SessionsFromAsync(DateOnly from);

    Task<IReadOnlyDictionary<string, PaperStockRow>> PaperStocksAsync(IReadOnlyList<string> tickers, DateOnly night);

    // From 24.23 the presses on the case for promotion and the night's answers to them, whose carries the accounts read.
    Task<(IReadOnlyList<PromotionPressRow> Presses, IReadOnlyList<PromotionSwapRow> Answers)> PromotionSwapsAsync();

    // From the 24.53 correction of 2026-12-01 what the AI stock picker's accounts and every order's state are worked from.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    Task<IReadOnlyList<StoredPick>> PickerPicksAsync(string index, DateOnly from, DateOnly night, string? suffix, bool partner);

    Task<IReadOnlyList<int>> PaperVersionsAsync(string index, DateOnly from, DateOnly night);

    // Every pick the running standing's versions ranked, for the picker page's earlier versions and the fixed 5 that was stopped.
    Task<IReadOnlyList<StoredPick>> PickerRankedPicksAsync(string index, DateOnly from, DateOnly night);

    Task<IReadOnlyDictionary<string, IReadOnlyList<PickerBar>>> PickerBarsAsync(IReadOnlyCollection<string> tickers, DateOnly from, DateOnly night);

    Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), double>> PickerCostsAsync(IReadOnlyCollection<string> tickers, DateOnly from);

    // The days each stock's company began being bought out and stopped being so, in the order they were told.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    Task<IReadOnlyDictionary<string, IReadOnlyList<OrderNews.DealDay>>> StockDealsAsync();

    // The day each stock that has left an index left it, one announced for a later day among them; none for a stock still in it.
    // see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
    Task<IReadOnlyDictionary<string, DateOnly>> LeftAsync(string index);

    Task<IReadOnlyDictionary<string, double>> TypicalMovesAsync(DateOnly night);

    Task<IReadOnlyList<TrailStopRow>> TrailStopsBeforeAsync(string index, DateOnly from, DateOnly night);

    Task<(DateOnly? First, DateOnly? Newest)> WrittenNightsAsync();
}

// One pick of an AI stock picker account as stored: its night, rank, stock, hold, take-profit shape, the close it was picked
// at, the stock's typical daily move, the prompt version it was made under and whether it was in the best quarter; and the
// first open after its run stored it, which it buys from, none where it buys at the open after its night.
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
public sealed record StoredPick(DateOnly Night, int Rank, string Ticker, string Hold, string Shape, decimal Close, double Typical, string Key, bool InQuarter = true)
{
    public DateOnly? BuysFrom { get; init; }
}

// One day bar a picker account is walked over: its session and its open, close and low as statistics, and the ratio of every
// split after it, which carries a price on its shares onto the shares the bars are drawn on.
public sealed record PickerBar(DateOnly Session, double Open, double Close, double Low, double Splits = 1);
