using EquityBrief.Core.Configuration;

namespace EquityBrief.Api.Reading;

// What paper trading reads, through the one reader the worker reads the same rows through.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
public sealed partial class ReadApi
{
    // The page's own list on an index is named by this word before its family.
    public const string PageList = PaperBooks.PageList;

    // The reader of the accounts' rows over this store, the rows that are one answer whatever the night asked of it kept.
    public EquityBrief.Data.PaperReads Paper => new(databaseFile) { Kept = KeptAsync };

    // Every order's news on a trading day, which every page takes an order's line from, and whether its read is still to come where
    // the scheduler holds a start for it.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public Task<Core.OrderNews.OrderNewsBook> OrderNewsOnAsync(DateOnly day, DateTimeOffset? now = null) =>
        Paper.OrderNewsOnAsync(
            day,
            now ?? clock.UtcNow,
            ScheduledTasks.StartsAt(ScheduledTasks.Read(Path.GetDirectoryName(databaseFile)!), ScheduledTasks.FillCheck, Core.OrderNews.OrderNewsDays.ReadsFrom, clock.SessionZone));

    // What a night's pages say was read of each order's news: the trading morning after the night's, and the night's own.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public async Task<NightNews> NewsAfterAsync(DateOnly night) =>
        new(await OrderNewsOnAsync(Core.OrderNews.OrderNewsDays.Step(night, 1)), await OrderNewsOnAsync(night));

    // What the news of the trading morning after a night changes at a broker, over the three indexes: each order it holds back and
    // each clear again, with its company. No account is read where no morning's read stops a buy yet.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public async Task<Core.OrderNews.MorningOrders> MorningOrdersAsync(DateOnly night, Core.Cards.AccountSettings settings)
    {
        var morning = await OrderNewsOnAsync(Core.OrderNews.OrderNewsDays.Step(night, 1));

        if (!morning.Binds)
        {
            return new Core.OrderNews.MorningOrders(morning, [], []);
        }

        var states = new List<Core.Paper.OrderStatus>();

        foreach (var index in Core.Paper.AccountOrderWork.Indices)
        {
            states.AddRange((await OrderStatusesAsync(index, night, settings)).States);
        }

        var orders = await Core.OrderNews.MorningOrders.OfAsync(Paper, states, morning, await OrderNewsOnAsync(night), night);
        var companies = await PaperStocksAsync([.. orders.Held.Concat(orders.ClearAgain).Select(one => one.Order.Ticker).Distinct(StringComparer.Ordinal)], night);

        Core.OrderNews.MorningOrder[] Named(IReadOnlyList<Core.OrderNews.MorningOrder> listed) =>
            [.. listed.Select(one => one with { Company = companies.GetValueOrDefault(one.Order.Ticker)?.Company })];

        return orders with { Held = Named(orders.Held), ClearAgain = Named(orders.ClearAgain) };
    }

    // What each of the picker's versions tests, which a page names it for, and none over a store behind this checkout, which draws no
    // version.
    public async Task<IReadOnlyDictionary<(string Index, int Made), string>> PickerTestsAsync() =>
        await SchemaBehindAsync() is null ? await Paper.PickerTestsAsync() : new Dictionary<(string Index, int Made), string>();

    static string Stamp(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public Task<IReadOnlyList<PaperRow>> PaperRowsAsync(string index, DateOnly? on = null) => Paper.PaperRowsAsync(index, on);

    public Task<IReadOnlyList<PlannedTradeRow>> PlannedTradesAsync(string index, DateOnly on) => Paper.PlannedTradesAsync(index, on);

    public Task<IReadOnlyDictionary<string, PaperStockRow>> PaperStocksAsync(IReadOnlyList<string> tickers, DateOnly night) => Paper.PaperStocksAsync(tickers, night);

    public Task<(IReadOnlyList<RuleTestRow> Rules, IReadOnlyList<RuleTestYearRow> Years)> RuleTestsAsync(string index, string history = Core.Loop.LongTest.Standing) =>
        Paper.RuleTestsAsync(index, history);

    public Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), (double? Cost, decimal? Value)>> MemberCostsAsync(string index, IReadOnlyList<(string Ticker, DateOnly Session)> bought) =>
        Paper.MemberCostsAsync(index, bought);

    public Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> ClosesAsync(IReadOnlyList<string> tickers, DateOnly from) => Paper.ClosesAsync(tickers, from);

    public Task<IReadOnlyList<DateOnly>> SessionsFromAsync(DateOnly from) => Paper.SessionsFromAsync(from);

    public Task<IReadOnlyDictionary<DateOnly, decimal>> FundClosesAsync(string series, DateOnly from) => Paper.FundClosesAsync(series, from);

    public Task<IReadOnlyDictionary<DateOnly, (double? Breadth, double? VixOverMedian)>> ExposureNightsAsync(string index, IReadOnlyList<DateOnly> nights) =>
        Paper.ExposureNightsAsync(index, nights);
}
