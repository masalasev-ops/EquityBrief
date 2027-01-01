using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The older versions page's reads: the versions of the strategy picked and its tests stopped, and the account of the one picked. It reads
// what every other page leaves out, a stopped strategy, a replaced setting and a stopped test, and holds that only while it reads.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public sealed partial class ReadApi
{
    // Each test stopped as it waited for a place, with the session it was followed from and what its orders came to beside its rule's
    // over the same orders.
    const string WaitedRows = @"
        SELECT w.id, w.candidate, w.live, w.moves, w.walked_from, s.stopped_at, s.why, s.by_itself,
               COUNT(t.ticker), COALESCE(SUM(t.under_floor), 0), COUNT(t.result), AVG(t.result), COUNT(t.live_result), AVG(t.live_result)
        FROM waiting_variant_stop s
        JOIN waiting_variant w ON w.id = s.waiting_id
        LEFT JOIN waiting_variant_trade t ON t.waiting_id = w.id
        WHERE NOT EXISTS (SELECT 1 FROM candidate_register r WHERE r.candidate = w.candidate AND r.event = 'registered')
        GROUP BY w.id
        ORDER BY w.id;";

    // The tests of a strategy stopped before they ever ran on an index, told beside the rule each waited on.
    // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
    async Task<IReadOnlyList<OlderWaited>> OlderWaitedAsync(IReadOnlyList<CandidateRow> register, string index, string strategy)
    {
        var waited = new List<OlderWaited>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = WaitedRows;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (OlderVersions.WaitedOf(register, reader.GetInt64(0), reader.GetString(1), reader.GetString(2), CandidateEvaluator.Read(reader.GetString(3)), Day(reader.GetString(4)), DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture), reader.GetString(6), reader.GetInt64(7) == 1) is { } one
                && one.Index == index && one.Strategy == strategy)
            {
                waited.Add(one with
                {
                    Ended = reader.GetInt32(8),
                    UnderFloor = reader.GetInt32(9),
                    Filled = reader.GetInt32(10),
                    Result = reader.IsDBNull(11) ? null : reader.GetDouble(11),
                    RuleFilled = reader.GetInt32(12),
                    RuleResult = reader.IsDBNull(13) ? null : reader.GetDouble(13),
                });
            }
        }

        return waited;
    }

    public async Task<OlderVersionsView> OlderVersionsAsync(UniverseChoice size, string? strategy, int? number, DateOnly? night, AccountSettings settings, string? test = null)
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
        IReadOnlyList<OlderVersion> tests = five is null ? OlderVersions.TestsOf(register, size.Code, strategy!, now) : [];
        IReadOnlyList<OlderWaited> waited = five is null ? await OlderWaitedAsync(register, size.Code, strategy!) : [];
        var view = new OlderVersionsView(strategies, strategy, versions, night) { Tests = tests, Waited = waited };

        if (waited.FirstOrDefault(one => one.Key == test) is { } never)
        {
            return view with { NeverRan = never };
        }

        if ((tests.FirstOrDefault(one => one.Test!.Key == test) ?? versions.FirstOrDefault(one => one.Number == number)) is not { } version)
        {
            return view;
        }

        var account = five is [var stood] ? stood : await KeptAsync(Named(FormattableString.Invariant($"{strategy} {version.Test?.Key} {version.Number}")), () => OlderVersions.AccountAsync(Paper, version, settings, on));
        string[] tickers = [.. account.Trades.Select(trade => trade.Stated.Trade.Ticker).Distinct(StringComparer.Ordinal)];

        return view with
        {
            Account = account,
            Settings = OlderVersionScreen.Settings(version, settings.RiskPercent),
            Companies = (await PaperStocksAsync(tickers, on)).ToDictionary(stock => stock.Key, stock => stock.Value.Company, StringComparer.Ordinal),
        };
    }
}
