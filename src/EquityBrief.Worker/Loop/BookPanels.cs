using System.Globalization;
using EquityBrief.Core.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// One session's prices of a stock a book may hold.
public sealed record BookBar(string Ticker, DateOnly Session, double Open, double High, double Low, double Close);

// An index's members as a book is walked over them, read from a table of every member's readings by session and the bars of
// each: the one tester's from the every-session table and the long history's reader, a passed book's nights from the night's
// own readings and the stored bars. Both tables hold the catalogue's readings as one list in its order.
// see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
// see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
public static class BookPanels
{
    static readonly IReadOnlyDictionary<string, int> Places = Core.Ledger.LedgerReadings.All.Select((reading, at) => (reading.Column, at)).ToDictionary(one => one.Column, one => one.at, StringComparer.Ordinal);

    static readonly string CompanyValue = Core.Ledger.LedgerReadings.All.Single(reading => reading.Definition == Core.Families.RuleWording.LedgerReadingsWords.CompanyValue).Column;

    // The members the readings query answers on each session from the first named to the end of the year given, with the
    // readings named and the company value, those `skips` names left out; and their prices from the bars given, whose sessions
    // before the readings' first stand in the calendar with no member, so a typical move stands from the first. The query reads
    // `$index`, `$from` and `$until` and takes its columns at `{0}`.
    public static async Task<BookPanel> ReadAsync(
        SqliteConnection connection,
        string index,
        IReadOnlyList<string> readings,
        string readingsSql,
        DateOnly from,
        int through,
        Func<CancellationToken, IAsyncEnumerable<BookBar>> bars,
        Func<string, DateOnly, bool>? skips = null,
        CancellationToken cancellation = default)
    {
        var named = readings.Append(CompanyValue).Distinct(StringComparer.Ordinal).ToArray();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var rows = new List<(string Ticker, DateOnly Session, double[] Values)>();

        // A year a statement, so no read holds the store from a writer for longer than a year's rows take.
        for (var year = from.Year; year <= through; year++)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = string.Format(CultureInfo.InvariantCulture, readingsSql, string.Concat(named.Select((_, at) => FormattableString.Invariant($", json_extract(readings, $place{at})"))));
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$from", Text(year == from.Year ? from : new DateOnly(year, 1, 1)));
            command.Parameters.AddWithValue("$until", Text(new DateOnly(year + 1, 1, 1)));

            for (var at = 0; at < named.Length; at++)
            {
                command.Parameters.AddWithValue(FormattableString.Invariant($"$place{at}"), FormattableString.Invariant($"$[{Places[named[at]]}]"));
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var (read, session) = (reader.GetString(0), Day(reader.GetString(1)));

                if (skips?.Invoke(read, session) == true)
                {
                    continue;
                }

                if (!names.TryGetValue(read, out var ticker))
                {
                    names[read] = ticker = read;
                }

                rows.Add((ticker, session, [.. Enumerable.Range(0, named.Length).Select(at => reader.IsDBNull(2 + at) ? double.NaN : reader.GetDouble(2 + at))]));
            }
        }

        if (rows.Count == 0)
        {
            return new BookPanel([], []);
        }

        var held = new List<BookBar>();

        await foreach (var bar in bars(cancellation))
        {
            if (names.TryGetValue(bar.Ticker, out var ticker))
            {
                held.Add(bar with { Ticker = ticker });
            }
        }

        var first = rows.Min(row => row.Session);
        var calendar = rows.Select(row => row.Session).Concat(held.Select(bar => bar.Session).Where(session => session < first)).Distinct().Order().ToArray();
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var tickers = names.Values.Order(StringComparer.Ordinal).ToArray();
        var place = tickers.Select((ticker, at) => (ticker, at)).ToDictionary(pair => pair.ticker, pair => pair.at, StringComparer.Ordinal);

        double[] Empty()
        {
            var none = new double[calendar.Length];

            Array.Fill(none, double.NaN);

            return none;
        }

        var prices = tickers.Select(_ => (Open: Empty(), High: Empty(), Low: Empty(), Close: Empty())).ToArray();
        var member = tickers.Select(_ => new bool[calendar.Length]).ToArray();
        var values = tickers.Select(_ => named.Select(_ => Empty()).ToArray()).ToArray();

        foreach (var (ticker, session, read) in rows)
        {
            var (at, stock) = (sessionAt[session], place[ticker]);

            member[stock][at] = true;

            for (var one = 0; one < named.Length; one++)
            {
                values[stock][one][at] = read[one];
            }
        }

        foreach (var (ticker, session, open, high, low, close) in held)
        {
            if (sessionAt.TryGetValue(session, out var at))
            {
                var stock = place[ticker];

                (prices[stock].Open[at], prices[stock].High[at], prices[stock].Low[at], prices[stock].Close[at]) = (open, high, low, close);
            }
        }

        var worth = Array.IndexOf(named, CompanyValue);

        return new BookPanel(calendar,
        [
            .. tickers.Select((ticker, stock) => new BookMember(
                ticker,
                prices[stock].Open,
                prices[stock].High,
                prices[stock].Low,
                prices[stock].Close,
                member[stock],
                values[stock][worth],
                named.Select((reading, one) => (reading, one)).Where(pair => pair.reading != CompanyValue || readings.Contains(CompanyValue))
                    .ToDictionary(pair => pair.reading, pair => values[stock][pair.one], StringComparer.Ordinal))),
        ]);
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
