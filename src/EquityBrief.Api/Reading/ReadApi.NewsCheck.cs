using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// Each index's accounts as they would stand with no news read before a buy, which this file alone asks the one reader for: a strategy's
// page sets its account beside the same account without the check, and a variant, whose orders no morning reads, is compared with that.
// see: Each strategy runs on paper without the news check beside its account
public sealed partial class ReadApi
{
    // Whether a morning's read had stopped buys by a night, from which a variant's comparison says which account it is set beside.
    public async Task<bool> NewsCheckedByAsync(DateOnly night) => (await NewsMorningsAsync()).Of is { } mornings && mornings.From <= night;

    // Until the first morning whose read stops a buy the two are one account, and it is worked once.
    public async Task<PaperWorked> PaperWorkedWithoutTheNewsAsync(string code, string name, bool large, DateOnly night, AccountSettings? settings, bool yours) =>
        await NewsCheckedByAsync(night)
            ? await KeptAsync(
                Named("paper-worked-without-the-news", code, night, settings, yours),
                () => PaperWork.WorkAsync(new EquityBrief.Data.PaperReads(databaseFile) { Kept = KeptAsync, WithoutTheNewsCheck = true }, code, name, large, night, settings, yours))
            : await PaperWorkedAsync(code, name, large, night, settings, yours);

    // Each strategy's two accounts on an index as of a night, and what the check made over every strategy on the three indexes; none of
    // them while no morning's read has stopped a buy by the night.
    public async Task<NewsComparisons> NewsComparedAsync(string code, DateOnly night, AccountSettings settings, bool yours)
    {
        var mornings = (await NewsMorningsAsync()).Of;

        if (mornings is null || mornings.From > night)
        {
            return new NewsComparisons(mornings?.From, new Dictionary<string, NewsCompared>(StringComparer.Ordinal), NewsTotals.Of([]));
        }

        var each = await Task.WhenAll(Universes.Offered.Select(index => NewsComparedOnAsync(index, mornings, night, settings, yours)));
        var own = each[Universes.Offered.Select(index => index.Code).ToList().IndexOf(code)];
        var stocks = await PaperStocksAsync([.. own.Values.SelectMany(one => one.Tickers).Distinct(StringComparer.Ordinal)], night);

        return new NewsComparisons(mornings.From, own, NewsTotals.Of([.. each.SelectMany(index => index.Values)]))
        {
            Companies = stocks.ToDictionary(stock => stock.Key, stock => stock.Value.Company, StringComparer.Ordinal),
        };
    }

    Task<IReadOnlyDictionary<string, NewsCompared>> NewsComparedOnAsync(UniverseChoice index, EquityBrief.Core.OrderNews.HeldMornings mornings, DateOnly night, AccountSettings settings, bool yours) =>
        KeptAsync(
            Named("news-compared", index.Code, night, settings, yours),
            async () =>
            {
                var large = index == Universes.Large;
                var with = PaperWorkedAsync(index.Code, index.Name, large, night, settings, yours);
                var without = PaperWorkedWithoutTheNewsAsync(index.Code, index.Name, large, night, settings, yours);
                HeldFill[] held = [.. HeldFill.On(await Paper.HeldFillsAsync(), night).Values.Where(order => order.Index == index.Code)];
                HeldFill[] lost = [.. HeldFill.On(await Paper.LostPicksAsync(), night).Values.Where(pick => pick.Index == index.Code)];
                var members = await Paper.MemberCostsAsync(index.Code, [.. lost.Where(pick => pick.FilledOn is not null).Select(pick => (pick.Ticker, pick.FilledOn!.Value))]);

                return NewsCompared.OfIndex(index.Code, mornings, night, settings, await with, await without, held, lost, members);
            });

    sealed record NewsMornings(EquityBrief.Core.OrderNews.HeldMornings? Of);

    Task<NewsMornings> NewsMorningsAsync() => KeptAsync("news-mornings", async () => new NewsMornings(await Paper.HeldMorningsAsync()));

    static string Named(string what, string code, DateOnly night, AccountSettings? settings, bool yours) =>
        string.Create(CultureInfo.InvariantCulture, $"{what}|{code}|{night.DayNumber}|{settings}|{(yours ? "yours" : "example")}");
}
