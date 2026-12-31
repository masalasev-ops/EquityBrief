using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The older versions page's reads: the versions of the strategy picked, and the account of the one picked. It reads what every other
// page leaves out, a stopped strategy and a replaced setting, and holds that only while it reads.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public sealed partial class ReadApi
{
    public async Task<OlderVersionsView> OlderVersionsAsync(UniverseChoice size, string? strategy, int? number, DateOnly? night, AccountSettings settings)
    {
        using var stopped = StoppedStrategies.Use([]);
        using var replaced = RunningSettings.Use([]);

        var (register, now) = (await Paper.RegisteredCandidatesAsync(), clock.UtcNow);
        var strategies = OlderVersions.Strategies(register, now);

        if (night is not { } on || strategies.All(one => one.Strategy != strategy))
        {
            return new OlderVersionsView(strategies, null, [], night);
        }

        string Named(string what) => string.Create(CultureInfo.InvariantCulture, $"older-version|{what}|{size.Code}|{on.DayNumber}|{settings}");

        // The fixed 5 is one account, so its dates are read off it.
        var five = strategy != OlderVersions.FixedFive ? null
            : await KeptAsync<OlderAccount[]>(Named(strategy), async () => await OlderVersions.FixedFiveAsync(Paper, size.Code, settings, on) is { } one ? [one] : []);
        IReadOnlyList<OlderVersion> versions = five is null ? OlderVersions.Of(register, size.Code, strategy!, now) : [.. five.Select(one => one.Version)];
        var view = new OlderVersionsView(strategies, strategy, versions, night);

        if (versions.FirstOrDefault(one => one.Number == number) is not { } version)
        {
            return view;
        }

        var account = five is [var stood] ? stood : await KeptAsync(Named(FormattableString.Invariant($"{strategy} {version.Number}")), () => OlderVersions.AccountAsync(Paper, version, settings, on));
        string[] tickers = [.. account.Trades.Select(trade => trade.Stated.Trade.Ticker).Distinct(StringComparer.Ordinal)];

        return view with
        {
            Account = account,
            Settings = OlderVersionScreen.Settings(version, settings.RiskPercent),
            Companies = (await PaperStocksAsync(tickers, on)).ToDictionary(stock => stock.Key, stock => stock.Value.Company, StringComparer.Ordinal),
        };
    }
}
