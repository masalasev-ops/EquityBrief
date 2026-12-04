using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// From 24.38 a passed idea of the earnings premium on its night: every member of its index the night read that stands the line's
// weekdays before the report expected next, by the earnings days stored before the night alone, with its readings of the night
// and how its past reports crowded its trading over the year of bars the store holds.
// see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
public sealed partial class SurvivorDesk
{
    const string PastReports = @"
        SELECT ticker, event_date FROM calendar WHERE kind = 'earnings' AND event_date <= $night ORDER BY ticker, event_date;";

    const string Traded = "SELECT session_date, volume FROM bar WHERE ticker = $ticker AND session_date <= $night ORDER BY session_date;";

    static async Task<List<IdeaSetup>> PremiumAsync(SqliteConnection connection, IdeaLine line, DateOnly night, CancellationToken cancellation)
    {
        var reports = new Dictionary<string, List<DateOnly>>(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PastReports;
            command.Parameters.AddWithValue("$night", Text(night));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (!reports.TryGetValue(reader.GetString(0), out var held))
                {
                    reports[reader.GetString(0)] = held = [];
                }

                held.Add(Day(reader.GetString(1)));
            }
        }

        string[] readings = [.. IdeaTestRun.ReadingsOf(line).Where(reading => reading != IdeaGrammar.Crowding)];
        var members = new List<(string Ticker, Dictionary<string, double> Readings)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT ticker"
                + string.Concat(readings.Select((reading, at) => IdeaGrammar.RecipeOf(reading) is null ? FormattableString.Invariant($", json_extract(readings, $place{at})") : ", " + IdeaTestRun.ColumnOf(reading, "ledger_reading")))
                + " FROM ledger_reading WHERE index_code = $index AND session_date = $night ORDER BY ticker;";
            command.Parameters.AddWithValue("$index", line.Index);
            command.Parameters.AddWithValue("$night", Text(night));

            for (var at = 0; at < readings.Length; at++)
            {
                if (IdeaGrammar.RecipeOf(readings[at]) is null)
                {
                    command.Parameters.AddWithValue(FormattableString.Invariant($"$place{at}"), FormattableString.Invariant($"$[{Core.Ledger.LedgerReadings.IndexOf(readings[at])}]"));
                }
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var values = new Dictionary<string, double>(StringComparer.Ordinal);

                for (var at = 0; at < readings.Length; at++)
                {
                    if (!reader.IsDBNull(1 + at))
                    {
                        values[readings[at]] = reader.GetDouble(1 + at);
                    }
                }

                members.Add((reader.GetString(0), values));
            }
        }

        var setups = new List<IdeaSetup>();

        foreach (var (ticker, values) in members)
        {
            if (!reports.TryGetValue(ticker, out var own) || ExpectedReport.WeekdaysTo(own, night) != line.Before)
            {
                continue;
            }

            var sessions = new List<DateOnly>();
            var volumes = new List<double>();

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = Traded;
                command.Parameters.AddWithValue("$ticker", ticker);
                command.Parameters.AddWithValue("$night", Text(night));

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    sessions.Add(Day(reader.GetString(0)));
                    volumes.Add(reader.GetInt64(1));
                }
            }

            if (sessions.Count > 0 && ExpectedReport.Crowding(sessions, volumes, own, sessions.Count - 1) is { } crowding)
            {
                values[IdeaGrammar.Crowding] = crowding;
            }

            setups.Add(new IdeaSetup(ticker, night, values));
        }

        return setups;
    }
}
