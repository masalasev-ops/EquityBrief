using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// From 24.38 the setups on test Plans draws apart from every buy: each idea of the earnings premium queued on the index, with
// what it picked on the night and its record, each pick worked from the stored bars as the queue works one; from the closed
// trades its record is read at, the same plan bought on every member the night read on each of its nights.
// see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
public sealed partial class ReadApi
{
    const string PremiumsOn = @"
        SELECT s.id, s.line, s.passed_on, s.run_id FROM survivor s
        WHERE s.index_code = $index AND s.family = $family AND s.passed_on <= $night
          AND (SELECT t.state FROM survivor_state t WHERE t.survivor_id = s.id ORDER BY t.at DESC, t.rowid DESC LIMIT 1) = 'queued'
        ORDER BY s.passed_on, s.id;";

    const string PremiumPicks = @"
        SELECT p.session_date, p.ticker, p.typical_move,
               COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = p.ticker),
                        titled((SELECT m.name FROM membership m WHERE m.ticker = p.ticker AND m.name IS NOT NULL ORDER BY m.joined DESC LIMIT 1)))
        FROM survivor_pick p WHERE p.survivor_id = $survivor_id AND p.session_date <= $night ORDER BY p.session_date, p.ticker;";

    const string EveryStockFrom = @"
        SELECT b.ticker, i.value, b.open, b.close FROM ledger_reading l
        JOIN indicator i ON i.ticker = l.ticker AND i.session_date = l.session_date AND i.name = 'atr14'
        JOIN bar b ON b.ticker = l.ticker AND b.session_date >= l.session_date AND b.session_date <= $through
        WHERE l.index_code = $index AND l.session_date = $session
        ORDER BY b.ticker, b.session_date;";

    public async Task<IReadOnlyList<OnTestView>> OnTestAsync(string index, DateOnly night)
    {
        var tests = new List<OnTestView>();

        await using var connection = Open();

        var standing = new List<(long Id, IdeaLine Line, DateOnly Passed, string Ran)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PremiumsOn;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", IdeaGrammar.Premium);
            command.Parameters.AddWithValue("$night", Stamp(night));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (IdeaGrammar.Parse(reader.GetString(1)).Line is { } line)
                {
                    standing.Add((reader.GetInt64(0), line, Day(reader.GetString(2)), reader.GetString(3)));
                }
            }
        }

        foreach (var (id, line, passed, ran) in standing)
        {
            var picks = new List<(DateOnly Session, string Ticker, double Typical, string? Company)>();

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = PremiumPicks;
                command.Parameters.AddWithValue("$survivor_id", id);
                command.Parameters.AddWithValue("$night", Stamp(night));

                await using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    picks.Add((Day(reader.GetString(0)), reader.GetString(1), reader.GetDouble(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
                }
            }

            var closed = new List<(DateOnly Session, double Result)>();

            foreach (var (session, ticker, typical, _) in picks)
            {
                await using var bars = connection.CreateCommand();

                bars.CommandText = SessionsFrom;
                bars.Parameters.AddWithValue("$ticker", ticker);
                bars.Parameters.AddWithValue("$from", Stamp(session));
                bars.Parameters.AddWithValue("$count", line.Sessions + 2);

                await using var walked = await bars.ExecuteReaderAsync();
                var sessions = new List<(double, double)>();

                while (await walked.ReadAsync())
                {
                    sessions.Add((Price(walked, 0), Price(walked, 1)));
                }

                if (Survivors.PickResult(line, typical, sessions) is { } result)
                {
                    closed.Add((session, result));
                }
            }

            var every = new List<double>();

            if (closed.Count >= SinglePageApp.OnTestClosed)
            {
                foreach (var session in closed.GroupBy(one => one.Session))
                {
                    if (await EveryStockAsync(connection, index, line, session.Key, night) is { } made)
                    {
                        every.AddRange(Enumerable.Repeat(made, session.Count()));
                    }
                }
            }

            tests.Add(new OnTestView(
                id,
                line.Words,
                line.Canonical,
                passed,
                NightsFrom(passed, night),
                [.. picks.Where(pick => pick.Session == night).Select(pick => (pick.Ticker, pick.Company))],
                picks.Count,
                closed.Count,
                closed.Count == 0 ? null : closed.Average(one => one.Result),
                every.Count == 0 ? null : every.Average()) { Ran = ran });
        }

        return tests;
    }

    // The mean of a line's plan bought on every member the night read, over those whose trade closed by the page's night.
    static async Task<double?> EveryStockAsync(Microsoft.Data.Sqlite.SqliteConnection connection, string index, IdeaLine line, DateOnly session, DateOnly night)
    {
        var through = session.AddDays((line.Sessions * 2) + 14);
        var members = new Dictionary<string, (double Typical, List<(double, double)> Bars)>(StringComparer.Ordinal);

        await using var command = connection.CreateCommand();

        command.CommandText = EveryStockFrom;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$session", Stamp(session));
        command.Parameters.AddWithValue("$through", Stamp(through < night ? through : night));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!members.TryGetValue(reader.GetString(0), out var held))
            {
                members[reader.GetString(0)] = held = (reader.GetDouble(1), []);
            }

            if (held.Bars.Count < line.Sessions + 2)
            {
                held.Bars.Add((Price(reader, 2), Price(reader, 3)));
            }
        }

        var results = members.Values.Select(member => Survivors.PickResult(line, member.Typical, member.Bars)).OfType<double>().ToArray();

        return results.Length == 0 ? null : results.Average();
    }

    static double Price(Microsoft.Data.Sqlite.SqliteDataReader reader, int column) => Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));
}
