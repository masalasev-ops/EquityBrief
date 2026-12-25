using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The report's first part, off the accounts every page draws: every paper trade the settings running now bought on the three indexes,
// each under its one cause, once until the store is next written.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
public sealed partial class ReadApi
{
    public async Task<WorthView?> WorthAsync(AccountSettings settings) =>
        await NewestNightAsync() is { } night
            ? await KeptAsync(Named("worth", "every-index", night, settings, yours: true), async () =>
            {
                var worked = await Task.WhenAll(Universes.Offered.Select(size => PaperWorkedAsync(size.Code, size.Name, size == Universes.Large, night, settings, yours: true)));
                RunningTrade[] bought = [.. worked.SelectMany((index, at) => WhyTradesLost.Running(Universes.Offered[at].Code, index, settings))];
                var companies = new Dictionary<string, string>(StringComparer.Ordinal);

                foreach (var (ticker, stock) in worked.SelectMany(index => index.Stocks))
                {
                    if (stock.Company is { } company)
                    {
                        companies[ticker] = company;
                    }
                }

                return new WorthView(night, await Paper.CausesAsync(bought, night), companies);
            })
            : null;
}
