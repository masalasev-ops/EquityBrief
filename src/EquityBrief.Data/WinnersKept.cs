using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Time;
using EquityBrief.Core.Winners;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// The months of winners kept on an index, each as its newest working left it, and the one opened with its ten.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public static class WinnersKept
{
    // Each month's rows of its newest working alone.
    const string Newest = @"
        FROM month_winner AS w
        WHERE w.index_code = $index
          AND w.run_id = (SELECT n.run_id FROM month_winner AS n WHERE n.index_code = w.index_code AND n.month = w.month ORDER BY n.worked_at DESC, n.run_id DESC LIMIT 1)";

    const string CountsOf = "SELECT w.month, w.reason, COUNT(*)" + Newest + " GROUP BY w.month, w.reason ORDER BY w.month DESC;";

    const string TenOf = @"
        SELECT w.place, w.ticker, w.from_session, w.from_close, w.to_session, w.to_close, w.rose, w.reason, w.family, w.picked_on, w.price, w.up_to, w.floor, w.nearest, w.nearest_on,
               w.opened_under, w.stopped_on, w.held_why, w.cash_left, w.bought_on, w.paid, w.part_on, w.part_at, w.sold_on, w.sold_at, w.made, w.trades, w.picker_bought_on, w.started, w.worked_at"
        + Newest + " AND w.month = $month ORDER BY w.place;";

    // A stock an index holds on the day the page is read, by the name the pages give it, with the day it joined.
    const string HeldToday = @"
        SELECT m.ticker, COALESCE((SELECT l.name FROM listed_name AS l WHERE l.ticker = m.ticker), titled(m.name)), MIN(COALESCE(m.joined, ''))
        FROM membership AS m
        WHERE (m.joined IS NULL OR m.joined <= $session) AND (m.""left"" IS NULL OR m.""left"" > $session) AND m.ticker IN (SELECT value FROM json_each($tickers))
        GROUP BY m.ticker;";

    // The name the index's own fund listed a stock under nearest before the month's end, a year of its lists read.
    const string HeldThen = @"
        SELECT h.ticker, titled(h.name) FROM long_holding AS h
        WHERE h.index_code = $index AND h.period >= $from AND h.period <= $to AND h.ticker IN (SELECT value FROM json_each($tickers))
        ORDER BY h.period;";

    public static async Task<WinnersView> ReadAsync(SqliteConnection connection, string index, DateOnly? asked, DateOnly today, CancellationToken cancellation = default)
    {
        var months = new List<(DateOnly Month, Dictionary<string, int> Counts)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = CountsOf;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var month = Day(reader.GetString(0));

                if (months.Count == 0 || months[^1].Month != month)
                {
                    months.Add((month, new Dictionary<string, int>(StringComparer.Ordinal)));
                }

                months[^1].Counts[reader.GetString(1)] = reader.GetInt32(2);
            }
        }

        if (months.Count == 0)
        {
            return WinnersView.None(index);
        }

        var opened = asked is { } named && months.Any(one => one.Month == named) ? named : months[0].Month;
        var (ten, started, worked) = (new List<MonthWinner>(), (IReadOnlyList<(string, DateOnly)>)[], (DateOnly?)null);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = TenOf;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$month", Text(opened));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            string? Words(int at) => reader.IsDBNull(at) ? null : reader.GetString(at);

            DateOnly? On(int at) => reader.IsDBNull(at) ? null : Day(reader.GetString(at));

            decimal? Price(int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

            while (await reader.ReadAsync(cancellation))
            {
                ten.Add(new MonthWinner(index, opened, reader.GetInt32(0), reader.GetString(1), Day(reader.GetString(2)), Money.FromStorage(reader.GetString(3)), Day(reader.GetString(4)), Money.FromStorage(reader.GetString(5)), reader.GetDouble(6), reader.GetString(7))
                {
                    Family = Words(8),
                    PickedOn = On(9),
                    Price = Price(10),
                    UpTo = reader.GetInt64(11) == 1,
                    Floor = Price(12),
                    Nearest = Price(13),
                    NearestOn = On(14),
                    OpenedUnder = reader.GetInt64(15) == 1,
                    StoppedOn = On(16),
                    HeldWhy = Words(17),
                    CashLeft = Price(18),
                    BoughtOn = On(19),
                    Paid = Price(20),
                    PartOn = On(21),
                    PartAt = Price(22),
                    SoldOn = On(23),
                    SoldAt = Price(24),
                    Made = Price(25),
                    Trades = reader.GetInt32(26),
                    PickerBoughtOn = On(27),
                });

                started = StartedOf(Words(28));
                worked = SessionZones.NewYorkDay(DateTimeOffset.Parse(reader.GetString(29), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));
            }
        }

        return new WinnersView(index, opened, ten, started, worked, [.. months.Select(one => new WinnersMonth(one.Month, one.Counts))], await CompaniesAsync(connection, index, opened, today, [.. ten.Select(row => row.Ticker)], cancellation));
    }

    // Each winner's company. A code an index gave up is given to another company later, so a stock is linked to its page today only where
    // the company the page is of was in the index by then or has the name the index knew it by.
    static async Task<IReadOnlyDictionary<string, WinnerCompany>> CompaniesAsync(SqliteConnection connection, string index, DateOnly month, DateOnly today, string[] tickers, CancellationToken cancellation)
    {
        var then = new Dictionary<string, string>(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = HeldThen;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$from", Text(month.AddYears(-1)));
            command.Parameters.AddWithValue("$to", Text(month.AddMonths(1)));
            command.Parameters.AddWithValue("$tickers", JsonSerializer.Serialize(tickers));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (!reader.IsDBNull(1))
                {
                    then[reader.GetString(0)] = reader.GetString(1);
                }
            }
        }

        var companies = then.ToDictionary(one => one.Key, one => new WinnerCompany(one.Value, false), StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = HeldToday;
            command.Parameters.AddWithValue("$session", Text(today));
            command.Parameters.AddWithValue("$tickers", JsonSerializer.Serialize(tickers));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var (ticker, name, joined) = (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.GetString(2));

                if (joined.Length == 0 || string.CompareOrdinal(joined, Text(month.AddMonths(1))) < 0 || !then.TryGetValue(ticker, out var known) || SameCompany(known, name))
                {
                    companies[ticker] = new WinnerCompany(name ?? companies.GetValueOrDefault(ticker)?.Name, true);
                }
            }
        }

        return companies;
    }

    // Two spellings of one company open with one word, whatever follows it.
    static bool SameCompany(string one, string? other) =>
        other is not null && string.Equals(First(one), First(other), StringComparison.OrdinalIgnoreCase);

    static string First(string name) =>
        new([.. name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(word => !word.Equals("The", StringComparison.OrdinalIgnoreCase))?.Where(char.IsLetterOrDigit) ?? []]);

    static IReadOnlyList<(string, DateOnly)> StartedOf(string? stored)
    {
        if (stored is null)
        {
            return [];
        }

        using var read = JsonDocument.Parse(stored);

        return [.. read.RootElement.EnumerateArray().Select(one => (one.GetProperty("family").GetString()!, Day(one.GetProperty("from").GetString()!)))];
    }

    static DateOnly Day(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
