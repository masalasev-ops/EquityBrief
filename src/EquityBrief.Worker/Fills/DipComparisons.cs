using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// A short-term dip's trade as the dip's own step stored it once it ended with a result: its list's rule, its plan and how it
// was bought and sold, which the comparison reads and never changes.
public sealed record DipTrade(string Index, string Rule, string Ticker, DateOnly Session, int TimeLimit, int ExitLevel, double? RiskMoves, int Menu, PlanOrder? Plan)
{
    public DateOnly BoughtOn { get; init; }

    public decimal Fill { get; init; }

    public string? Past { get; init; }

    public DateOnly EndedOn { get; init; }

    public decimal Sale { get; init; }

    public double Result { get; init; }
}

// One ended dip against the index's other stocks bought and sold as its rule bought and sold it: the mean of their results,
// none where none could be, and how many that is.
public sealed record DipComparison(DipTrade Trade, double? Benchmark, int Members)
{
    public double? Edge => Benchmark is { } mean ? Trade.Result - mean : null;
}

// Each ended short-term dip's comparison, which every other rule's trade is given by the step that keeps it and a dip's by
// the fill step: the same plan on every stock the index held on its night, each bought at its own next open with its stop at
// the trade's distance in its own typical moves, and sold as the trade's rule sells. A trade kept under a plan is compared
// through the plan trades' own comparison, whose sale with no take-profit is the dip's; one kept under its rule's own exit
// through the dip's own walk. Worked once the sessions the plan can hold a stock have passed, so every stock's trade has
// ended, and a result past 20 risks either way left out, as every comparison leaves it.
// see: A short-term dip's trade is compared by the fill step and no rule, pick or trade moves because of it
// see: The dip buys at the next session's open and sells at the next open after its exit's close or its stop's, and at its last session's close
public static class DipComparisons
{
    public const string Source = "dip_trade";

    const string EndedTrades = @"
        SELECT index_code, rule, ticker, session_date, time_limit, exit_average, risk_moves, exit, plan, bought_on, fill, past, ended_on, sale, result
        FROM dip_trade
        WHERE result IS NOT NULL AND fill IS NOT NULL AND sale IS NOT NULL AND ended_on IS NOT NULL
        ORDER BY session_date, index_code, rule, ticker;";

    const string MembersOn = @"
        SELECT DISTINCT ticker FROM membership
        WHERE index_code = $index AND (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session);";

    public static async Task<IReadOnlyList<DipTrade>> EndedAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var trades = new List<DipTrade>();

        await using var command = connection.CreateCommand();

        command.CommandText = EndedTrades;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            trades.Add(new DipTrade(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                Date(reader.GetString(3)),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                reader.IsDBNull(8) ? null : PlanOrder.FromJson(reader.GetString(8)))
            {
                BoughtOn = Date(reader.GetString(9)),
                Fill = Money.FromStorage(reader.GetString(10)),
                Past = reader.IsDBNull(11) ? null : reader.GetString(11),
                EndedOn = Date(reader.GetString(12)),
                Sale = Money.FromStorage(reader.GetString(13)),
                Result = reader.GetDouble(14),
            });
        }

        return trades;
    }

    // The sessions after its night by which every stock's trade under the same plan has ended: the plan's window and the
    // sessions it holds at most, and the one after them, whose open a sale on the last one's close is made at.
    public static int SessionsNeeded(DipTrade trade) =>
        (trade.Plan is { } order ? order.Window + (PlanPrices.Named(order.Words)?.CapOf(trade.TimeLimit) ?? trade.TimeLimit) : trade.TimeLimit) + 1;

    public static bool IsReady(DipTrade trade, IReadOnlyList<DateOnly> calendar) =>
        calendar.Count(session => session > trade.Session) >= SessionsNeeded(trade);

    // The comparisons of the trades given, every member's bars read once.
    public static async Task<IReadOnlyList<DipComparison>> WorkedAsync(SqliteConnection connection, IReadOnlyList<DipTrade> due, IReadOnlyList<DateOnly> calendar, CancellationToken cancellation)
    {
        if (due.Count == 0)
        {
            return [];
        }

        var members = new Dictionary<(string Index, DateOnly Session), IReadOnlySet<string>>();

        foreach (var night in due.Select(trade => (trade.Index, trade.Session)).Distinct())
        {
            members[night] = await MembersAsync(connection, night.Index, night.Session, cancellation);
        }

        var bars = await PlanTrades.MembersBarsAsync(connection, null, members.Values.SelectMany(names => names).ToHashSet(StringComparer.Ordinal), calendar[^1], cancellation);

        return
        [
            .. due.Select(trade =>
            {
                var (benchmark, count) = Benchmark(trade, [.. bars.Where(member => members[(trade.Index, trade.Session)].Contains(member.Ticker))], calendar);

                return new DipComparison(trade, benchmark, count);
            }),
        ];
    }

    // One trade's plan on every stock handed in, their mean result in the risk the plan sets on each and how many that is.
    public static (double? Benchmark, int Members) Benchmark(DipTrade trade, IReadOnlyList<(string Ticker, IReadOnlyList<SweepBar> Bars)> members, IReadOnlyList<DateOnly> calendar)
    {
        if (trade.RiskMoves is not { } moves || !(moves > 0))
        {
            return (null, 0);
        }

        if (trade.Plan is { } order)
        {
            return PlanPrices.Named(order.Words) is { } combination
                ? PlanTrades.Benchmark(combination, moves, null, null, trade.TimeLimit, members, trade.Session)
                : (null, 0);
        }

        double?[] results = [.. members.Select(member => ResultOf(trade, moves, member.Bars, calendar))];

        return (PlanPoints.BenchmarkOf(results), results.Count(result => result is { } held && Math.Abs(held) <= Core.History.LongLedger.OutlyingRisks));
    }

    // One stock bought at its next open and sold by the trade's rule's own walk, its result in the risk its own close set;
    // none where it holds no bar or typical move on the night, its stop would stand at nothing, or its bars stop before it ends.
    static double? ResultOf(DipTrade trade, double moves, IReadOnlyList<SweepBar> held, IReadOnlyList<DateOnly> calendar)
    {
        var sessionAt = held.Select((bar, at) => (bar.Session, at)).ToDictionary(pair => pair.Session, pair => pair.at);

        if (!sessionAt.TryGetValue(trade.Session, out var night))
        {
            return null;
        }

        var series = SweepColumns.Series(new SweepName(string.Empty, [.. held], [(null, null)], []), sessionAt);

        if (series.Bars.Length != held.Count || !(series.Atr[night] is var typical && typical > 0))
        {
            return null;
        }

        var close = Statistic.FromPrice(series.Bars[night].Close);
        var risk = moves * typical;

        if (close - risk <= 0)
        {
            return null;
        }

        var after = DipRule.Sessions([.. series.Bars.Select(bar => (bar.Session, Statistic.FromPrice(bar.Open), Statistic.FromPrice(bar.Close)))], night, trade.ExitLevel, calendar);
        DipPath Own() => DipRule.Walk(close, close - risk, trade.TimeLimit, after);
        var path = trade.Menu != 0 && ExitMenu.Of(trade.Menu) is { } menu
            ? DipRule.WalkUnder(close, close - risk, trade.TimeLimit, moves, menu, after, Own)
            : Own();

        return path.Open is { } open ? TradeFills.AtOpen(path.ResultAtClose, close, risk, open) : null;
    }

    static async Task<IReadOnlySet<string>> MembersAsync(SqliteConnection connection, string index, DateOnly session, CancellationToken cancellation)
    {
        var members = new HashSet<string>(StringComparer.Ordinal);

        await using var command = connection.CreateCommand();

        command.CommandText = MembersOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$session", session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            members.Add(reader.GetString(0));
        }

        return members;
    }

    static DateOnly Date(string stamp) => DateOnly.ParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
