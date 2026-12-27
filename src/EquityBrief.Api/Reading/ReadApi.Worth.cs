using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// What every page draws of the strategies' paper trades, off the accounts every page draws: each trade the settings running now bought
// under its one cause, and each strategy's one set of figures, both once until the store is next written.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
public sealed partial class ReadApi
{
    Task<PaperWorked> WorkedAsync(UniverseChoice size, DateOnly night, AccountSettings settings, bool yours) =>
        PaperWorkedAsync(size.Code, size.Name, size == Universes.Large, night, settings, yours);

    Task<TradesCaused> CausedAsync(UniverseChoice size, DateOnly night, AccountSettings settings, bool yours) =>
        KeptAsync(Named("caused", size.Code, night, settings, yours), async () => await Paper.CausesAsync(WhyTradesLost.Running(size.Code, await WorkedAsync(size, night, settings, yours), settings), night));

    // Each strategy's trades, money, return and two comparisons with its fund on an index as of a night, and the accounts together.
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    public Task<IndexStandings> StandingsAsync(UniverseChoice size, DateOnly night, AccountSettings settings, bool yours) =>
        KeptAsync(Named("standings", size.Code, night, settings, yours), async () => IndexStandings.Of(size.Code, night, await WorkedAsync(size, night, settings, yours), settings, await CausedAsync(size, night, settings, yours)));

    // What each strategy's account was worth at the end of a night, off the same accounts, which a plan it placed no order on is sized on.
    // see: Every page gives an order the shares its strategy's own account buys
    public async Task<RuleAccounts> RuleAccountsAsync(UniverseChoice size, DateOnly night, AccountSettings settings, bool yours) =>
        await KeptAsync(Named("rule-accounts", size.Code, night, settings, yours), async () => RuleAccounts.Of(await WorkedAsync(size, night, settings, yours), settings)) with { Settings = settings };

    // Each strategy's free cash beside what every order it has waiting would cost, off the same accounts and the one record of each order.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public Task<IReadOnlyList<WaitingCash>> WaitingCashAsync(UniverseChoice size, DateOnly night, AccountSettings settings, bool yours) =>
        KeptAsync(Named("waiting-cash", size.Code, night, settings, yours), async () => WaitingCash.Of(await WorkedAsync(size, night, settings, yours), settings, await OrderStatusesAsync(size.Code, night, settings)));

    // The report's first part: every trade on the three indexes with its cause, and how each strategy's account stands.
    public async Task<WorthView?> WorthAsync(AccountSettings settings) =>
        await NewestNightAsync() is { } night
            ? await KeptAsync(Named("worth", "every-index", night, settings, yours: true), async () =>
            {
                var worked = await Task.WhenAll(Universes.Offered.Select(size => WorkedAsync(size, night, settings, yours: true)));
                var caused = await Task.WhenAll(Universes.Offered.Select(size => CausedAsync(size, night, settings, yours: true)));
                var standings = await Task.WhenAll(Universes.Offered.Select(size => StandingsAsync(size, night, settings, yours: true)));
                var companies = new Dictionary<string, string>(StringComparer.Ordinal);

                foreach (var (ticker, stock) in worked.SelectMany(index => index.Stocks))
                {
                    if (stock.Company is { } company)
                    {
                        companies[ticker] = company;
                    }
                }

                return new WorthView(night, new TradesCaused([.. caused.SelectMany(index => index.Trades)], [.. caused.SelectMany(index => index.InParts)]), companies) { Standings = standings };
            })
            : null;
}
