using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.History;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// One book the run tested: its line, its notebook row, its figures, its verdict and its walk.
public sealed record BookTested(BookLine Line, long Id, IdeaFigures Figures, IdeaVerdict Verdict, BookWalked Walked);

// One book walked and not yet judged: its line, its walk, its figures, the early years' cut points of the readings it ranks by
// and the newest session its index's table holds.
public sealed record BookWalkRead(BookLine Line, BookWalked Walked, IdeaFigures Figures, IReadOnlyDictionary<string, double[]> Cuts, DateOnly? Through);

// The one tester's run for book ideas: every member of the index on every session the every-session table holds, its prices
// from the long history, each book walked over them; every book of the run read in one step-down with the rule ideas of the
// same run at the weekly bar, each judged in points a month; and each written to the notebook with its figures, its verdict,
// why and how much of the account it held in stocks. A book that passes is handed to the survivors' desk, which runs it each
// night on paper. It moves no pick, plan, rule, book or version.
// see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
public sealed class BookTestRun(IClock clock, string databaseFile, string dataRoot, TextWriter output) : IComponent
{
    public const string Verb = "book-test";

    public const string Family = BookGrammar.Family;

    public const string BuiltOn = "every member on every session from 2005, its tenths' cut points read on 2005 to 2018 and judged from 2019 in points a month against the index's members held equally";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.Notebook, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    const string EveryMember = "SELECT ticker, session_date{0} FROM session_reading WHERE index_code = $index AND session_date >= $from AND session_date < $until ORDER BY session_date, ticker;";

    // Every stock the index's long spans hold, over the sessions the rules' walks read it on: the long prices with their marks
    // and filled holes, and the store's own closes after them.
    static async IAsyncEnumerable<BookBar> BarsAsync(string databaseFile, string index, Action<string> progress, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        var reader = new LongHistoryReader(databaseFile);
        var inputs = await reader.ReadAsync(index, await reader.NewestSessionAsync(cancellation), progress, cancellation);

        foreach (var name in inputs.Names)
        {
            foreach (var bar in name.Bars)
            {
                yield return new BookBar(name.Ticker, bar.Session, bar.Open > 0 ? Statistic.FromPrice(bar.Open) : double.NaN, Statistic.FromPrice(bar.High), Statistic.FromPrice(bar.Low), Statistic.FromPrice(bar.Close));
            }
        }
    }

    const string Held = "SELECT line, MIN(tested_on) FROM notebook WHERE family = $family AND line IS NOT NULL GROUP BY line;";

    const string Insert = @"
        INSERT INTO notebook (entered_at, source, source_key, index_code, family, words, line, built_on, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id)
        VALUES ($entered_at, $source, NULL, $index_code, $family, $words, $line, $built_on, $early_picks, $early_edge, $late_picks, $late_edge, $blocks, $adjusted, $bar, $verdict, $why, $tested_on, $run_id) RETURNING id;";

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, 0, '0', $detail);";

    // The account's share held in stocks, in words, which the notebook's row and its page say.
    public static string InvestedWords(double? invested) => invested is { } share
        ? FormattableString.Invariant($"It had {share * 100:0}% of the account in stocks on average.")
        : "It bought no stock.";

    // The lines given by hand: each the books' grammar cannot read refused with why, and each the notebook holds already
    // passed over; the rest walked, read in one step-down and written. 0 where a book was tested, 2 where none was.
    // With the measure the books are walked and timed and nothing is written.
    public async Task<int> LinesAsync(IReadOnlyList<string> lines, string source, bool measure = false, CancellationToken cancellation = default)
    {
        if (!IdeaTestRun.Sources.Contains(source, StringComparer.Ordinal))
        {
            output.WriteLine($"{Verb}: name '--source' as one of {string.Join(", ", IdeaTestRun.Sources.Select(one => $"'{one}'"))}");

            return 2;
        }

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            output.WriteLine($"{Verb}: the night holds the store ({holder}); run it once the night has finished");

            return 2;
        }

        var held = new Dictionary<string, string?>(StringComparer.Ordinal);

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = Held;
            command.Parameters.AddWithValue("$family", Family);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                held[reader.GetString(0)] = reader.IsDBNull(1) ? null : reader.GetString(1);
            }
        }

        var books = new List<BookLine>();

        foreach (var text in lines)
        {
            var (book, refused) = BookGrammar.Parse(text);

            if (book is null)
            {
                output.WriteLine($"{Verb}: refused, {refused}");
            }
            else if (held.TryGetValue(book.Canonical, out var on) || books.Any(one => one.Canonical == book.Canonical))
            {
                output.WriteLine($"{Verb}: the notebook already holds this book{(on is null ? string.Empty : ", tested " + on)}: {book.Canonical}");
            }
            else
            {
                books.Add(book);
            }
        }

        if (books.Count == 0)
        {
            output.WriteLine($"{Verb}: no book to test");

            return 2;
        }

        var timer = System.Diagnostics.Stopwatch.StartNew();
        var walked = await WalkAsync(books, cancellation);

        if (measure)
        {
            output.WriteLine(FormattableString.Invariant($"{Verb}: measured {walked.Count} book(s) in {timer.Elapsed.TotalSeconds:0} s, nothing written"));
        }
        else
        {
            await WriteAsync(walked, source, cancellation: cancellation);
        }

        return 0;
    }

    // Each book walked over its index's members, an index's panel read once for its books, and where the run is given an
    // instant to stop starting by, the books of an index not yet read at that instant left unwalked.
    public async Task<IReadOnlyList<BookWalkRead>> WalkAsync(IReadOnlyList<BookLine> books, CancellationToken cancellation = default, DateTimeOffset? stopStartingAt = null)
    {
        var walked = new List<BookWalkRead>();

        foreach (var index in books.Select(book => book.Index).Distinct(StringComparer.Ordinal))
        {
            if (stopStartingAt is { } deadline && clock.UtcNow >= deadline)
            {
                output.WriteLine($"{Verb}: the {IdeaGrammar.IndexWords(index)}'s books not started before the run's deadline, left for the next run");

                continue;
            }

            var own = books.Where(book => book.Index == index).ToArray();
            BookPanel panel;

            await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
            {
                await connection.OpenAsync(cancellation);

                // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);

                panel = await BookPanels.ReadAsync(
                    connection,
                    index,
                    [.. own.SelectMany(book => book.Weights.Select(weight => weight.Reading)).Distinct(StringComparer.Ordinal)],
                    EveryMember,
                    LongLedger.From,
                    clock.UtcNow.Year,
                    token => BarsAsync(databaseFile, index, output.WriteLine, token),
                    marked.Skips,
                    cancellation);
            }

            var calendar = panel.Calendar;
            var opens = Array.FindIndex(calendar, session => session.Year >= IdeaTester.LateFrom);
            int SessionOf(DateOnly day) => Array.BinarySearch(calendar, day) is var at && at >= 0 ? at - opens : (~at) - opens;
            var newest = calendar.Length == 0 ? 0 : SessionOf(calendar[^1]);

            foreach (var book in own)
            {
                var cuts = BookWalk.CutsOf(panel, book.Weights.Select(weight => weight.Reading));
                var walk = BookWalk.Walk(book, panel, cuts);

                walked.Add(new BookWalkRead(book, walk, BookWalk.FiguresOf(walk, SessionOf, newest), cuts, calendar.Length == 0 ? null : calendar[^1]));
                output.WriteLine(FormattableString.Invariant($"{Verb}: {book.Canonical}: {walk.Trades.Count} trade(s) over {walk.Months.Count} month(s)"));
            }
        }

        return walked;
    }

    // The books walked, read in one step-down with the rule ideas of the same run given beside them, each written to the
    // notebook under the source and each that passed handed to the survivors' desk; the rule ideas' own rows are their run's
    // to write.
    public async Task<IReadOnlyList<BookTested>> WriteAsync(IReadOnlyList<BookWalkRead> walked, string source, IReadOnlyList<IdeaFigures>? alongside = null, CancellationToken cancellation = default)
    {
        if (walked.Count == 0)
        {
            return [];
        }

        var started = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Verb}-{started.UtcDateTime:yyyyMMddTHHmmssZ}");
        var others = alongside ?? [];
        var verdicts = IdeaTester.Together(others, [.. walked.Select(one => one.Figures)]).Books;
        var written = new List<BookTested>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
            var entered = Stamp(clock.UtcNow);

            for (var at = 0; at < walked.Count; at++)
            {
                var (book, walk, figure, _, through) = walked[at];
                var verdict = verdicts[at];

                await using var command = connection.CreateCommand();

                command.Transaction = transaction;
                command.CommandText = Insert;
                command.Parameters.AddWithValue("$entered_at", entered);
                command.Parameters.AddWithValue("$source", source);
                command.Parameters.AddWithValue("$index_code", book.Index);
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
                command.Parameters.AddWithValue("$why", verdict.Why + " " + InvestedWords(walk.Invested));
                command.Parameters.AddWithValue("$tested_on", (object?)through?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? DBNull.Value);
                command.Parameters.AddWithValue("$run_id", runId);

                written.Add(new BookTested(book, (long)(await command.ExecuteScalarAsync(cancellation))!, figure, verdict, walk));
                output.WriteLine(FormattableString.Invariant($"{Verb}: {verdict.Verdict}: {verdict.Why} {InvestedWords(walk.Invested)} {book.Canonical}"));
            }

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = InsertRun;
                command.Parameters.AddWithValue("$run_id", runId);
                command.Parameters.AddWithValue("$stage", Verb);
                command.Parameters.AddWithValue("$started_at", Stamp(started));
                command.Parameters.AddWithValue("$ended_at", Stamp(clock.UtcNow));
                command.Parameters.AddWithValue("$rows", walked.Count);
                command.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{walked.Count} book(s) read with {others.Count} rule idea(s) at the bar of 1 in {Math.Round(1 / IdeaTester.Bar):0}: {verdicts.Count(one => one.Verdict == IdeaTester.Passed)} passed"));
                await command.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
        }

        // Each book that passed admitted: registered on its index's Quality step where the family has room, or queued and run by
        // itself on paper from that night.
        // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
        var desk = new SurvivorDesk(clock, databaseFile, dataRoot);

        for (var at = 0; at < walked.Count; at++)
        {
            if (verdicts[at].Verdict == IdeaTester.Passed && walked[at].Through is { } through)
            {
                var admitted = await desk.AdmitBookAsync(written[at].Id, walked[at].Line, walked[at].Cuts, through, runId, cancellation);

                output.WriteLine($"{Verb}: survivor {admitted.Outcome}: {admitted.Why} {walked[at].Line.Canonical}");
            }
        }

        return written;
    }

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
