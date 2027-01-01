using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// The survivors as the Improvement loop page reads them for one index: each with its line, the night it passed, its newest
// state and why, the name it registered under, and the result of each pick it was walked to while it queued, from the
// sessions the bar store holds after each.
// see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens
public sealed partial class ReadApi
{
    // One that started as a test and was stopped since stands on the older versions page alone, since the register as a page reads it
    // holds no row of a stopped test.
    // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
    const string SurvivorRows = @"
        SELECT s.id, s.line, s.passed_on, t.state, t.candidate, t.why, s.family, s.run_id
        FROM survivor s
        JOIN survivor_state t ON t.survivor_id = s.id
        WHERE s.index_code = $index
          AND t.rowid = (SELECT u.rowid FROM survivor_state u WHERE u.survivor_id = s.id ORDER BY u.at DESC, u.rowid DESC LIMIT 1)
          AND (t.state <> 'registered' OR EXISTS (SELECT 1 FROM candidate_register r WHERE r.candidate = t.candidate))
        ORDER BY s.passed_on, s.id;";

    const string SurvivorPicks = "SELECT session_date, ticker, typical_move FROM survivor_pick WHERE survivor_id = $survivor_id ORDER BY session_date, ticker;";

    const string SessionsFrom = "SELECT open, close FROM bar WHERE ticker = $ticker AND session_date >= $from ORDER BY session_date LIMIT $count;";

    const string RegisteredOn = "SELECT MIN(at) FROM survivor_state WHERE survivor_id = $survivor_id AND state = 'registered';";

    // What the reviewer stored for a survivor's picks under the name its rows carry, the newest pass of each.
    // see: A queued survivor's picks are matched among the setups its own line keeps, walked under its own plan
    const string SurvivorExpected = @"
        SELECT COUNT(*), COUNT(r.mean), AVG(r.mean)
        FROM survivor s
        JOIN review r ON r.index_code = s.index_code AND r.family = 'the ' || s.family || ' survivor ' || s.id
        WHERE s.id = $survivor_id AND r.kind = 'pick'
          AND r.pass = (SELECT MAX(x.pass) FROM review x WHERE x.night = r.night AND x.index_code = r.index_code AND x.family = r.family AND x.kind = r.kind AND x.ticker = r.ticker);";

    public async Task<IReadOnlyList<SurvivorRow>> SurvivorsAsync(string index, DateOnly? night)
    {
        var rows = new List<SurvivorRow>();

        await using var connection = Open();

        var read = new List<(long Id, string Line, DateOnly Passed, string State, string? Candidate, string Why, string Family, string Ran)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SurvivorRows;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                read.Add((reader.GetInt64(0), reader.GetString(1), Day(reader.GetString(2)), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7)));
            }
        }

        foreach (var (id, text, passed, state, candidate, why, family, ran) in read)
        {
            if (BookGrammar.Parse(text).Line is { } book)
            {
                var (days, leaders) = await BookDaysAsync(connection, id);

                rows.Add(new SurvivorRow(id, book.Words, book.Canonical, passed, state, candidate, why, [], null, days.Count) { BookDays = days, Leaders = leaders, Family = family, Ran = ran });

                continue;
            }

            if (IdeaGrammar.Parse(text).Line is not { } line)
            {
                continue;
            }

            var results = new List<double?>();
            var nights = new HashSet<DateOnly>();

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = SurvivorPicks;
                command.Parameters.AddWithValue("$survivor_id", id);

                await using var reader = await command.ExecuteReaderAsync();
                var picks = new List<(DateOnly Session, string Ticker, double Typical)>();

                while (await reader.ReadAsync())
                {
                    picks.Add((Day(reader.GetString(0)), reader.GetString(1), reader.GetDouble(2)));
                }

                foreach (var (session, ticker, typical) in picks)
                {
                    nights.Add(session);

                    await using var bars = connection.CreateCommand();

                    bars.CommandText = SessionsFrom;
                    bars.Parameters.AddWithValue("$ticker", ticker);
                    bars.Parameters.AddWithValue("$from", Stamp(session));
                    bars.Parameters.AddWithValue("$count", line.Sessions + 2);

                    await using var walked = await bars.ExecuteReaderAsync();
                    var sessions = new List<(double, double)>();

                    while (await walked.ReadAsync())
                    {
                        sessions.Add((Core.Prices.Statistic.FromPrice(Data.Money.FromStorage(walked.GetString(0))), Core.Prices.Statistic.FromPrice(Data.Money.FromStorage(walked.GetString(1)))));
                    }

                    results.Add(Survivors.PickResult(line, typical, sessions));
                }
            }

            DateOnly? registeredOn = null;

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = RegisteredOn;
                command.Parameters.AddWithValue("$survivor_id", id);

                if (await command.ExecuteScalarAsync() is string at)
                {
                    registeredOn = DateOnly.FromDateTime(DateTime.Parse(at, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal));
                }
            }

            var reviewed = 0;
            var figured = 0;
            double? expected = null;

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = SurvivorExpected;
                command.Parameters.AddWithValue("$survivor_id", id);

                await using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    (reviewed, figured, expected) = (reader.GetInt32(0), reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetDouble(2));
                }
            }

            rows.Add(new SurvivorRow(id, line.Words, line.Canonical, passed, state, candidate, why, results, registeredOn,
                night is { } through ? NightsFrom(passed, through) : 0) { Reviewed = reviewed, Figured = figured, Expected = expected, Family = family, Ran = ran });
        }

        return rows;
    }

    const string BookNights = "SELECT session_date, worth, benchmark, leaders FROM survivor_book_night WHERE survivor_id = $survivor_id ORDER BY session_date;";

    // Each night a passed book idea has run on paper, and the members leading it on the newest.
    // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
    static async Task<(IReadOnlyList<(DateOnly Session, double Worth, double Benchmark)> Days, IReadOnlyList<string> Leaders)> BookDaysAsync(Microsoft.Data.Sqlite.SqliteConnection connection, long survivor)
    {
        var days = new List<(DateOnly, double, double)>();
        IReadOnlyList<string> leaders = [];

        await using var command = connection.CreateCommand();

        command.CommandText = BookNights;
        command.Parameters.AddWithValue("$survivor_id", survivor);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            days.Add((Day(reader.GetString(0)), reader.GetDouble(1), reader.GetDouble(2)));
            leaders = System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(3)) ?? [];
        }

        return (days, leaders);
    }

    // The nights a survivor has been walked: the night it passed and every session after it to the newest night.
    public static int NightsFrom(DateOnly passed, DateOnly through) =>
        through < passed ? 0 : through == passed ? 1 : Core.Bars.ExchangeClosures.SessionsBetween(passed, through).Count + 2;
}
