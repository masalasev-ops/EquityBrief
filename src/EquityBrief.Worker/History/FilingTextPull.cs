using System.Globalization;
using System.IO.Compression;
using System.Text;
using EquityBrief.Core.Components;
using EquityBrief.Core.History;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.History;

// What a write of the filing text read and wrote: the reports from the first year with a figure, those holding one, those whose
// report a year before is not among the filings, those whose words are not kept, and whether it wrote.
public sealed record FilingTextOutcome(int Reports, int Figures, int NoneBefore, int NotKept, int Filers, DateOnly? First, DateOnly? Last, bool Written);

// From 24.38 each member's quarterly and annual reports from 2018 reduced to one figure. The capture states how many reports it
// asks the SEC for and the time before the first request, asks for each report the long filings name once, free, and keeps how
// many times each of its words stands in it, compressed, in a folder, asking nothing again for what it keeps; the write reads
// the folder alone and stores each report's figure against the same quarter's a year before, the table whole. A report refused
// is named in the folder and asked again by the next capture. No night, card or rule reads the table: a recipe reads it on test.
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
public sealed class FilingTextPull : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.LongSpan, Touch.Read),
            new StoreTouch(Store.LongFiling, Touch.Read),
            new StoreTouch(Store.FilingText, Touch.Insert | Touch.Delete),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.FilingsArchive]);

    public const string Stage = "filing-text";

    public const string RefusedFile = "refused.txt";

    // The reports asked for at once, their starts paced by the feed, and the seconds a report is taken to cost with its pause
    // and its answer shared among them.
    public const int AtOnce = 4;

    public const double SecondsAReport = 0.2;

    // A stock's reports are asked for while an index held it, and the year and a quarter before it joined, which its first
    // reports as a member are read against.
    const string SelectFilings = @"
        SELECT DISTINCT f.cik, f.accession, f.form, f.reported, f.filed FROM long_filing f
        WHERE f.form IN ('10-Q', '10-K') AND f.reported IS NOT NULL AND f.filed >= $from
          AND EXISTS (
              SELECT 1 FROM long_span s
              WHERE s.ticker = f.ticker AND f.filed <= COALESCE(s.""left"", '9999-12-31') AND COALESCE(s.""left"", '9999-12-31') > $first AND f.filed >= date(s.joined, '-460 days'))
        ORDER BY f.cik, f.filed, f.accession;";

    const string Clear = "DELETE FROM filing_text;";

    const string Insert = @"
        INSERT INTO filing_text (cik, accession, form, reported, filed, against, moved, run_id)
        VALUES ($cik, $accession, $form, $reported, $filed, $against, $moved, $run_id);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, 0, '0', $detail);";

    // A report's kept words in the folder.
    public static string FileOf(string folder, string cik, string accession) => Path.Combine(folder, cik.TrimStart('0').PadLeft(10, '0'), accession + ".gz");

    // Every quarterly and annual report the long filings name of a stock an index held, from the year before the first with a
    // figure.
    public static async Task<IReadOnlyList<TextFiling>> FilingsAsync(string databaseFile, CancellationToken cancellation = default)
    {
        var builder = StoreConnection.Builder(databaseFile);

        builder.Mode = SqliteOpenMode.ReadOnly;

        await using var connection = new SqliteConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = SelectFilings;
        command.Parameters.AddWithValue("$from", Text(FilingText.ReadFrom));
        command.Parameters.AddWithValue("$first", Text(FilingText.From));

        await using var reader = await command.ExecuteReaderAsync(cancellation);
        var filings = new List<TextFiling>();

        while (await reader.ReadAsync(cancellation))
        {
            filings.Add(new TextFiling(reader.GetString(0), reader.GetString(1), reader.GetString(2), Day(reader.GetString(3)), Day(reader.GetString(4))));
        }

        return [.. filings.DistinctBy(one => (one.Cik, one.Accession))];
    }

    // The line printed before the first request: the reports to ask for, those kept already and the time.
    public static string Stated(int toAsk, int kept) =>
        FormattableString.Invariant($"{toAsk:N0} report(s) to ask the SEC for, {kept:N0} kept already, one request a report, about {Math.Ceiling(toAsk * SecondsAReport / 60):N0} minute(s), free");

    // Asks for each report not kept already and keeps its words; one the archive refused, holds no more or serves with no report
    // first is named in the folder's list of refusals and asked again by the next capture.
    public static async Task<int> CaptureAsync(string folder, IReadOnlyList<TextFiling> filings, IFilingTextFeed feed, Action<string> progress, CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(folder);

        var toAsk = filings.Where(one => !File.Exists(FileOf(folder, one.Cik, one.Accession))).ToArray();

        progress(Stated(toAsk.Length, filings.Count - toAsk.Length));

        var before = feed.Requests;
        var refusals = new object();
        var asked = 0;

        await Parallel.ForEachAsync(toAsk, new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = cancellation }, async (filing, token) =>
        {
            string? why = null;

            try
            {
                var opening = await feed.OpeningAsync(filing.Cik, filing.Accession, token);

                if (opening is null)
                {
                    why = "the archive holds no such filing";
                }
                else if (FilingText.MainDocument(opening) is not { } document)
                {
                    why = "its first document is no quarterly or annual report";
                }
                else
                {
                    await KeepAsync(FileOf(folder, filing.Cik, filing.Accession), FilingText.CountsOf(document), token);
                }
            }
            catch (Exception refusal) when (refusal is HttpRequestException or IOException || (refusal is TaskCanceledException && !token.IsCancellationRequested))
            {
                why = refusal.Message;
            }

            lock (refusals)
            {
                if (why is not null)
                {
                    File.AppendAllText(Path.Combine(folder, RefusedFile), filing.Cik + " " + filing.Accession + " " + why + Environment.NewLine);
                }

                if (++asked % 500 == 0)
                {
                    progress(FormattableString.Invariant($"{asked:N0} of {toAsk.Length:N0} report(s) asked for"));
                }
            }
        });

        return feed.Requests - before;
    }

    // A report's words kept one a line, each with how many times it stands, written beside and moved into place, so a capture
    // stopped partway leaves no half a report.
    static async Task KeepAsync(string file, IReadOnlyDictionary<string, int> counts, CancellationToken cancellation)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        using var packed = new MemoryStream();

        await using (var zip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            var lines = string.Concat(counts.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => string.Create(CultureInfo.InvariantCulture, $"{pair.Key} {pair.Value}\n")));

            await zip.WriteAsync(Encoding.UTF8.GetBytes(lines), cancellation);
        }

        await File.WriteAllBytesAsync(file + ".part", packed.ToArray(), cancellation);
        File.Move(file + ".part", file, overwrite: true);
    }

    // A report's kept words, none where none is kept.
    public static IReadOnlyDictionary<string, int>? Read(string file)
    {
        if (!File.Exists(file))
        {
            return null;
        }

        using var stream = File.OpenRead(file);
        using var zip = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new StreamReader(zip, Encoding.UTF8);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        while (reader.ReadLine() is { } line)
        {
            var space = line.IndexOf(' ', StringComparison.Ordinal);

            counts[line[..space]] = int.Parse(line[(space + 1)..], CultureInfo.InvariantCulture);
        }

        return counts;
    }

    // Reads the folder and, where asked, writes each report's figure, the table whole, with its run's row; a filer's reports are
    // read together, each against the same quarter's a year before.
    public static async Task<FilingTextOutcome> WriteAsync(string databaseFile, string folder, string runId, IClock clock, bool write, Action<string> progress, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;
        var filings = await FilingsAsync(databaseFile, cancellation);
        var (reports, noneBefore, notKept, filers) = (0, 0, 0, 0);
        var figures = new List<TextChange>();

        foreach (var filer in filings.GroupBy(one => one.Cik, StringComparer.Ordinal))
        {
            var own = filer.OrderBy(one => one.Filed).ToArray();
            var words = new Dictionary<string, IReadOnlyDictionary<string, int>?>(StringComparer.Ordinal);

            IReadOnlyDictionary<string, int>? WordsOf(TextFiling one) =>
                words.TryGetValue(one.Accession, out var held) ? held : words[one.Accession] = Read(FileOf(folder, one.Cik, one.Accession));

            foreach (var filing in own.Where(one => one.Filed >= FilingText.From))
            {
                reports++;

                if (FilingText.YearBefore(filing, own) is not { } before)
                {
                    noneBefore++;
                }
                else if (WordsOf(filing) is not { } now || WordsOf(before) is not { } then || FilingText.ChangeOf(now, then) is not { } change)
                {
                    notKept++;
                }
                else
                {
                    figures.Add(new TextChange(filing, before, change));
                }
            }

            if (++filers % 250 == 0)
            {
                progress(FormattableString.Invariant($"{filers:N0} filer(s) read, {figures.Count:N0} figure(s)"));
            }
        }

        var outcome = new FilingTextOutcome(
            reports,
            figures.Count,
            noneBefore,
            notKept,
            filers,
            figures.Count == 0 ? null : figures.Min(one => one.Filing.Filed),
            figures.Count == 0 ? null : figures.Max(one => one.Filing.Filed),
            write);

        if (write)
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

            await using (var clear = connection.CreateCommand())
            {
                clear.Transaction = transaction;
                clear.CommandText = Clear;
                await clear.ExecuteNonQueryAsync(cancellation);
            }

            foreach (var (filing, against, change) in figures)
            {
                await using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = Insert;
                insert.Parameters.AddWithValue("$cik", filing.Cik);
                insert.Parameters.AddWithValue("$accession", filing.Accession);
                insert.Parameters.AddWithValue("$form", filing.Form);
                insert.Parameters.AddWithValue("$reported", Text(filing.Reported));
                insert.Parameters.AddWithValue("$filed", Text(filing.Filed));
                insert.Parameters.AddWithValue("$against", against.Accession);
                insert.Parameters.AddWithValue("$moved", change);
                insert.Parameters.AddWithValue("$run_id", runId);
                await insert.ExecuteNonQueryAsync(cancellation);
            }

            await using (var log = connection.CreateCommand())
            {
                log.Transaction = transaction;
                log.CommandText = AppendRun;
                log.Parameters.AddWithValue("$run_id", runId);
                log.Parameters.AddWithValue("$stage", Stage);
                log.Parameters.AddWithValue("$started_at", Instant(startedAt));
                log.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
                log.Parameters.AddWithValue("$rows", figures.Count);
                log.Parameters.AddWithValue("$detail", Line(outcome));
                await log.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
        }

        return outcome;
    }

    public static string Line(FilingTextOutcome outcome) =>
        FormattableString.Invariant($"{outcome.Figures:N0} of {outcome.Reports:N0} report(s) of {outcome.Filers:N0} filer(s) filed from {FilingText.From.Year} hold a figure{(outcome.First is { } first ? FormattableString.Invariant($", {first:yyyy-MM-dd} to {outcome.Last:yyyy-MM-dd}") : string.Empty)}; {outcome.NoneBefore:N0} name no report of the same quarter a year before and {outcome.NotKept:N0} wait for words not kept{(outcome.Written ? string.Empty : "; nothing written")}");

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
