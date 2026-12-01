using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// One book the run tested: its line, its notebook row, its figures, its verdict and its walk.
public sealed record BookTested(BookLine Line, long Id, IdeaFigures Figures, IdeaVerdict Verdict, BookWalked Walked);

// The one tester's run for book ideas: every member of the index on every session the every-session table holds, its prices
// from the long history, each book walked over them; every book of the run read in one step-down with the rule ideas of the
// same run at the weekly bar, each judged in points a month; and each written to the notebook with its figures, its verdict,
// why and how much of the account it held in stocks. It moves no pick, plan, rule, book or version.
// see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
public sealed class BookTestRun(IClock clock, string databaseFile, TextWriter output)
{
    public const string Verb = "book-test";

    public const string Family = "book";

    public const string BuiltOn = "every member on every session from 2005, its tenths' cut points read on 2005 to 2018 and judged from 2019 in points a month against the index's members held equally";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.LongBar, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.Notebook, Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    const string EveryMember = "SELECT ticker, session_date{0} FROM session_reading WHERE index_code = $index ORDER BY session_date, ticker;";

    const string Bars = @"
        SELECT ticker, session_date, open, high, low, close FROM long_bar
        WHERE session_date >= $from AND ticker IN (SELECT DISTINCT ticker FROM session_reading WHERE index_code = $index);";

    const string Insert = @"
        INSERT INTO notebook (entered_at, source, source_key, index_code, family, words, line, built_on, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id)
        VALUES ($entered_at, $source, NULL, $index_code, $family, $words, $line, $built_on, $early_picks, $early_edge, $late_picks, $late_edge, $blocks, $adjusted, $bar, $verdict, $why, $tested_on, $run_id) RETURNING id;";

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, 0, '0', $detail);";

    static readonly IReadOnlyDictionary<string, int> Places = Core.Ledger.LedgerReadings.All.Select((reading, at) => (reading.Column, at)).ToDictionary(one => one.Column, one => one.at, StringComparer.Ordinal);

    static readonly string CompanyValue = Core.Ledger.LedgerReadings.All.Single(reading => reading.Definition == Core.Families.RuleWording.LedgerReadingsWords.CompanyValue).Column;

    // The account's share held in stocks, in words, which the notebook's row and its page say.
    public static string InvestedWords(double? invested) => invested is { } share
        ? FormattableString.Invariant($"It held {share * 100:0}% of the account in stocks on average.")
        : "It held no stock.";

    // Every member of the index on every session the table holds, with the readings named and the company value, a
    // stock-session the check marked unreliable skipped; and each one's prices on those sessions.
    public async Task<BookPanel> PanelAsync(string index, IReadOnlyList<string> readings, CancellationToken cancellation = default)
    {
        var named = readings.Append(CompanyValue).Distinct(StringComparer.Ordinal).ToArray();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);
        var rows = new List<(string Ticker, DateOnly Session, double[] Values)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = string.Format(CultureInfo.InvariantCulture, EveryMember, string.Concat(named.Select((_, at) => FormattableString.Invariant($", json_extract(readings, $place{at})"))));
            command.Parameters.AddWithValue("$index", index);

            for (var at = 0; at < named.Length; at++)
            {
                command.Parameters.AddWithValue(FormattableString.Invariant($"$place{at}"), FormattableString.Invariant($"$[{Places[named[at]]}]"));
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var (ticker, session) = (reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture));

                // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                if (marked.Skips(ticker, session))
                {
                    continue;
                }

                rows.Add((ticker, session, [.. Enumerable.Range(0, named.Length).Select(at => reader.IsDBNull(2 + at) ? double.NaN : reader.GetDouble(2 + at))]));
            }
        }

        var calendar = rows.Select(row => row.Session).Distinct().Order().ToArray();

        if (calendar.Length == 0)
        {
            return new BookPanel([], []);
        }

        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var tickers = rows.Select(row => row.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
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

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = Bars;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$from", calendar[0].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (!place.TryGetValue(reader.GetString(0), out var stock) || !sessionAt.TryGetValue(DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture), out var at))
                {
                    continue;
                }

                double Price(int column) => reader.IsDBNull(column) ? double.NaN : Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));

                (prices[stock].Open[at], prices[stock].High[at], prices[stock].Low[at], prices[stock].Close[at]) = (Price(2), Price(3), Price(4), Price(5));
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

    // The books of one index walked and read in one step-down with the rule ideas of the same run given beside them, each
    // book written to the notebook under its source; the rule ideas' own rows are their run's to write.
    public async Task<IReadOnlyList<BookTested>> RunAsync(string index, IReadOnlyList<BookLine> books, string source, IReadOnlyList<IdeaFigures>? alongside = null, CancellationToken cancellation = default)
    {
        if (books.Count == 0 || books.Any(book => book.Index != index))
        {
            throw new ArgumentException("a run of books tests one index's own books alone", nameof(books));
        }

        var started = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Verb}-{index}-{started.UtcDateTime:yyyyMMddTHHmmssZ}");
        var panel = await PanelAsync(index, [.. books.SelectMany(book => book.Weights.Select(weight => weight.Reading)).Distinct(StringComparer.Ordinal)], cancellation);
        var calendar = panel.Calendar;
        var opens = Array.FindIndex(calendar, session => session.Year >= IdeaTester.LateFrom);
        int SessionOf(DateOnly day) => Array.BinarySearch(calendar, day) is var at && at >= 0 ? at - opens : (~at) - opens;
        var newest = calendar.Length == 0 ? 0 : SessionOf(calendar[^1]);
        var walked = books.Select(book => BookWalk.Walk(book, panel)).ToArray();
        var figures = walked.Select(walk => BookWalk.FiguresOf(walk, SessionOf, newest)).ToArray();
        var others = alongside ?? [];
        var verdicts = IdeaTester.Verdicts([.. others, .. figures]).Skip(others.Count).ToArray();
        var written = new List<BookTested>();
        var through = calendar.Length == 0 ? (DateOnly?)null : calendar[^1];

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
        var entered = Stamp(clock.UtcNow);

        for (var at = 0; at < books.Count; at++)
        {
            var (book, figure, verdict) = (books[at], figures[at], verdicts[at]);

            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = Insert;
            command.Parameters.AddWithValue("$entered_at", entered);
            command.Parameters.AddWithValue("$source", source);
            command.Parameters.AddWithValue("$index_code", index);
            command.Parameters.AddWithValue("$family", Family);
            command.Parameters.AddWithValue("$words", book.Words);
            command.Parameters.AddWithValue("$line", book.Canonical);
            command.Parameters.AddWithValue("$built_on", BuiltOn);
            command.Parameters.AddWithValue("$early_picks", figure.EarlyPicks);
            command.Parameters.AddWithValue("$early_edge", (object?)figure.EarlyEdge ?? DBNull.Value);
            command.Parameters.AddWithValue("$late_picks", figure.LatePicks);
            command.Parameters.AddWithValue("$late_edge", (object?)figure.LateEdge ?? DBNull.Value);
            command.Parameters.AddWithValue("$blocks", figure.Blocks.Count);
            command.Parameters.AddWithValue("$adjusted", (object?)verdict.Adjusted ?? DBNull.Value);
            command.Parameters.AddWithValue("$bar", verdict.Bar);
            command.Parameters.AddWithValue("$verdict", verdict.Verdict);
            command.Parameters.AddWithValue("$why", verdict.Why + " " + InvestedWords(walked[at].Invested));
            command.Parameters.AddWithValue("$tested_on", (object?)through?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? DBNull.Value);
            command.Parameters.AddWithValue("$run_id", runId);

            written.Add(new BookTested(book, (long)(await command.ExecuteScalarAsync(cancellation))!, figure, verdict, walked[at]));
            output.WriteLine(FormattableString.Invariant($"{Verb}: {verdict.Verdict}: {verdict.Why} {InvestedWords(walked[at].Invested)} {book.Canonical}"));
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertRun;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$stage", Verb);
            command.Parameters.AddWithValue("$started_at", Stamp(started));
            command.Parameters.AddWithValue("$ended_at", Stamp(clock.UtcNow));
            command.Parameters.AddWithValue("$rows", books.Count);
            command.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{books.Count} book(s) for {IdeaGrammar.IndexWords(index)} read with {others.Count} rule idea(s) at the bar of 1 in {Math.Round(1 / IdeaTester.Bar):0}: {verdicts.Count(one => one.Verdict == IdeaTester.Passed)} passed"));
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return written;
    }

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
