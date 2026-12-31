using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// An index's shared account on paper, worked from the six strategies' own stored trades once until the store is next written.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
public sealed partial class ReadApi
{
    // An index's order states with what its shared account made of them beside, which a stock's page draws and the sweep holds it to.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    public async Task<OrderStatusBook> StatusesWithTheSharedAsync(UniverseChoice size, DateOnly night, AccountSettings settings)
    {
        var book = await OrderStatusesAsync(size.Code, night, settings);

        return await SharedAsync(size, night, settings) is { } shared ? new OrderStatusBook(book.Day, book.Recorded, book.States) { Shared = shared.States } : book;
    }

    // Every setting a strategy ran since the account opened is read, one replaced since among them: the account's one lot of cash bought
    // what that setting picked, so what it made stays in the account though it stands on no page of the strategy's own. None on an index
    // the account does not run on, and none before it opens.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public async Task<SharedPaper?> SharedAsync(UniverseChoice size, DateOnly night, AccountSettings settings)
    {
        if (!SharedPaper.OpenOn(size.Code, night))
        {
            return null;
        }

        using var every = RunningSettings.Use([]);

        return await KeptAsync(Named("shared-account", size.Code, night, settings, yours: false), async () =>
        {
            var worked = await WorkedAsync(size, night, settings, yours: false);
            var walk = await SharedPaper.WalkAsync(Paper, worked, settings, night);
            var book = await OrderStatusesAsync(size.Code, night, settings);
            var raised = await Paper.TrailStopsBeforeAsync(size.Code, SharedPaper.Opens, night);
            var ranges = await AccountOrderWork.RangesAsync(Paper, book.States.Where(state => state.Listed >= SharedPaper.Opens), night);
            var rises = await SharedPaper.RisesAsync(Paper, [.. book.States.Where(state => state.Kind == OrderStatus.Waiting && state.Listed >= SharedPaper.Opens).Select(state => (state.Ticker, night.AddDays(1)))]);
            var shared = SharedPaper.Of(size.Code, walk, worked, settings, night, raised).WithWaiting(book, worked, settings, ranges, rises);
            var held = HeldFill.On(await Paper.HeldFillsAsync(), night).Values;
            string[] named = [.. shared.Trades.Select(trade => trade.Stated.Trade.Ticker).Concat(shared.Passed.Select(pass => pass.Trade.Ticker)).Concat(shared.Waiting.Select(order => order.Ticker)).Distinct(StringComparer.Ordinal)];
            var stocks = await PaperStocksAsync(named, night);
            var fundamentals = await ImprovingNightAsync(size.Code, night, await ImprovingCardRuleAsync(size.Code, night));

            return shared with
            {
                Stopped = SharedPaper.StoppedOn(size.Code, held),
                FundamentalsDays = fundamentals?.Settings is { } read ? TonightScreen.SettingOf(read).Sessions : null,
                HeavyweightSales = RuleRegister.HeavyweightSalesOn(size.Code, night, await RegisteredCandidatesAsync()),
                Companies = stocks.ToDictionary(stock => stock.Key, stock => stock.Value.Company, StringComparer.Ordinal),
            };
        });
    }
}
