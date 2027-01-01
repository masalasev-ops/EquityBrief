using System.Globalization;
using EquityBrief.Core.News;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// The companies of the three indices on a day and those announced to join one, for telling a name from a longer one that holds it. The
// night's count, the labels and the morning's read all tell whose a story is by this one list.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
public static class MemberCompanies
{
    const string NamesHeld = @"
        SELECT DISTINCT m.ticker, m.name FROM membership m
        WHERE m.name IS NOT NULL AND (m.""left"" IS NULL OR m.""left"" > $session)
        ORDER BY m.ticker, m.name;
    ";

    public static async Task<MemberNames> NamesAsync(SqliteConnection connection, DateOnly day, CancellationToken cancellation = default)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NamesHeld;
        command.Parameters.AddWithValue("$session", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var names = new List<(string, string?)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            names.Add((reader.GetString(0), reader.GetString(1)));
        }

        return new MemberNames(names);
    }
}
