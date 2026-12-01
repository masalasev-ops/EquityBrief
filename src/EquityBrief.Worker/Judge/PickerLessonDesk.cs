using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.Research;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The AI stock picker learning, once a month for each index on its own: its running record's closed picks read as the weekly
// review of the AI judge reads them, each with what the reviewer's past cases expected of it under its plan and what it came to; under 30
// closed picks no lesson is asked; otherwise the local model under the local run's pin and lock writes up to five lessons, each
// holding no digit and naming no stock, asked once more where refused; and a written month makes the index's new version from
// its lessons through the judge version desk, standing on paper. Each month's row and the run's row are written once an index.
// see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
public sealed class PickerLessonDesk(
    IReadingModelFeed feed,
    LocalModelSettings settings,
    IClock clock,
    string databaseFile,
    string dataRoot,
    Func<TimeSpan, CancellationToken, Task>? pause = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            .. JudgeReviewDesk.Access.Stores.Where(touch => touch.Store is not (Store.JudgeReview or Store.JudgeReviewAsk or Store.RunLog)),
            new StoreTouch(Store.Review, Touch.Read),
            new StoreTouch(Store.ListedName, Touch.Read),
            new StoreTouch(Store.PickerLesson, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.LocalModel]);

    public const string Kind = "picker-lessons";

    public const string Stage = "picker-lessons";

    static readonly IReadOnlyList<string> Indices = ["GSPC", "MID", "SML"];

    readonly Func<TimeSpan, CancellationToken, Task> wait = pause ?? ((span, token) => Task.Delay(span, token));

    const string Held = "SELECT 1 FROM picker_lesson WHERE index_code = $index AND month = $month;";

    const string Expected = "SELECT night, family, ticker, mean FROM review WHERE index_code = $index AND kind = 'pick' AND family LIKE $family AND mean IS NOT NULL;";

    const string Names = @"
        SELECT DISTINCT f.ticker, l.name FROM judge_fact f LEFT JOIN listed_name l ON l.ticker = f.ticker
        WHERE f.index_code = $index;";

    const string InsertLesson = @"
        INSERT INTO picker_lesson (run_id, index_code, month, closed, outcome, cause, lessons, prompt, prompt_key, pin, answer, seconds, written_at)
        VALUES ($run_id, $index_code, $month, $closed, $outcome, $cause, $lessons, $prompt, $prompt_key, $pin, $answer, $seconds, $written_at);
        SELECT last_insert_rowid();";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows_written, $model_calls, 0, '0', $detail);";

    // One index's month: its closed picks for the prompt, the names it may not hold, and what the model's answer came to.
    public sealed record Month(string Index, IReadOnlyList<LessonPick> Picks, IReadOnlyCollection<string> Names)
    {
        public string Outcome { get; init; } = PickerLessons.TooFew;

        public string? Cause { get; init; }

        public IReadOnlyList<string> Lessons { get; init; } = [];

        public string? Prompt { get; init; }

        public string? Answer { get; init; }

        public double? Seconds { get; init; }

        public bool Asked => Picks.Count >= PickerLessons.ClosedPicks;
    }

    // The month a run belongs to.
    public static string MonthOf(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public async Task<LocalRunOutcome> RunAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var runId = LocalRun.RunIdFor(started, Kind);
        var month = MonthOf(started);

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            await output.WriteLineAsync($"{Kind}: the night holds the store ({holder}); run it once the night has finished");

            return LocalRun.Ended(Kind, LocalRun.LockHeld, "the night holds the store");
        }

        var months = new List<Month>();
        var review = new JudgeReviewDesk(feed, settings, clock, databaseFile, dataRoot, pause);

        foreach (var index in Indices)
        {
            if (await HeldAsync(index, month, cancellation))
            {
                await output.WriteLineAsync($"{Kind}: the {IdeaGrammar.IndexWords(index)} holds its lessons for {month} already");
                continue;
            }

            var worked = await review.WorkAsync(index, JudgeReviewDesk.WeekOf(started), cancellation);

            months.Add(new Month(index, await PicksAsync(index, worked.ClosedPicks, cancellation), await NamesAsync(index, cancellation)));
        }

        var outcome = await AskAllAsync(months, cancellation);
        var made = new List<(string Index, int Made)>();
        var ids = await WriteAsync(runId, month, started, months, outcome, cancellation);
        var versions = new JudgeVersionDesk(clock, databaseFile);

        foreach (var (one, id) in months.Zip(ids))
        {
            if (one.Outcome == PickerLessons.Written)
            {
                made.Add((one.Index, await versions.MakeFromLessonsAsync(one.Index, id, runId, cancellation)));
            }
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: {months.Count} of {Indices.Count} indices read, {months.Count(one => one.Asked)} asked, {months.Count(one => one.Outcome == PickerLessons.Written)} written, {months.Count(one => one.Outcome == PickerLessons.Refused)} refused; {(made.Count == 0 ? "no version made" : string.Join(", ", made.Select(one => FormattableString.Invariant($"{IdeaGrammar.IndexWords(one.Index)} version {one.Made} on paper"))))}"));

        return outcome;
    }

    // The model's time for the lessons measured over a constructed month before its first monthly run: each index asked once with
    // the most closed picks the prompt lists, and nothing written.
    // see: The Sunday run's added model time is measured before its first run, and a part past its cap waits a week by name
    public async Task<LocalRunOutcome> MeasureAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var months = Indices.Select(Constructed).ToList();
        var outcome = await AskAllAsync(months, cancellation, once: true);

        foreach (var one in months)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured the {IdeaGrammar.IndexWords(one.Index)}: {one.Outcome}{(one.Cause is { } cause ? " (" + cause + ")" : string.Empty)}, {one.Seconds ?? 0:0.0} s"));
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Kind}: measured {months.Count(one => one.Seconds is not null)} ask(s), the model {months.Sum(one => one.Seconds ?? 0):0} s, the whole {(clock.UtcNow - started).TotalSeconds:0} s; {outcome.Outcome}"));

        return outcome;
    }

    // A constructed month as the longest prompt would give it: the most closed picks the prompt lists, each naming three facts.
    public static Month Constructed(string index) =>
        new(index, [.. Enumerable.Range(0, PickerLessons.MostPicks).Select(at => new LessonPick([.. JudgeFacts.Placed.Take(3).Select((field, place) => (JudgeReview.LabelOf(field), (int?)(1 + ((at + place) % 10))))], PickerCases.PlanWords(JudgeMenu.Holds[at % JudgeMenu.Holds.Count].Words, JudgeMenu.Whole), 0.01 * (at % 7), at % 3 == 0 ? -1 : 0.5))], []);

    async Task<bool> HeldAsync(string index, string month, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = Held;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$month", month);

        return await command.ExecuteScalarAsync(cancellation) is not null;
    }

    // Each closed pick in words: the facts it named with their tenths, its plan, the reviewer's expectation under that plan where
    // one is stored, and its result; the newest first.
    async Task<IReadOnlyList<LessonPick>> PicksAsync(string index, IReadOnlyList<PickerClosedPick<ReviewPick>> closed, CancellationToken cancellation)
    {
        var expected = new Dictionary<(DateOnly, string, string), double>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = Expected;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", PickerReviewed.Family + " under %");

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                expected[(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture), reader.GetString(1), reader.GetString(2))] = reader.GetDouble(3);
            }
        }

        return
        [
            .. closed.OrderByDescending(one => one.Ended).ThenBy(one => one.Pick.Ticker, StringComparer.Ordinal).Select(one => new LessonPick(
                [.. one.Pick.Named.Select(field => (JudgeReview.LabelOf(field), one.Pick.Tenths.TryGetValue(field, out var tenth) ? tenth : (int?)null))],
                PickerCases.PlanWords(one.Pick.Hold, one.Pick.Shape),
                expected.TryGetValue((one.Pick.Night, PickerReviewed.FamilyOf(one.Pick.Hold, one.Pick.Shape), one.Pick.Ticker), out var mean) ? mean : null,
                one.Result)),
        ];
    }

    // The index's tickers and company names, which no lesson may hold.
    async Task<IReadOnlyCollection<string>> NamesAsync(string index, CancellationToken cancellation)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = Names;
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            names.Add(reader.GetString(0));

            if (!reader.IsDBNull(1) && reader.GetString(1).Trim() is { Length: > 2 } name)
            {
                names.Add(name);
            }
        }

        return names;
    }

    sealed class PinBroken(string message) : Exception(message);

    ReadingPin? pinned;

    async Task<LocalRunOutcome> AskAllAsync(List<Month> months, CancellationToken cancellation, bool once = false)
    {
        var started = clock.UtcNow;

        if (!months.Any(one => one.Asked))
        {
            return new LocalRunOutcome(Kind, LocalRun.Finished, null, 0, 0, LocalRun.NoRefusals, null, null, null, null, null);
        }

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var ready = await LocalRun.ReadyAsync(settings, databaseFile, started, null, cancellation);

        if (ready.Refusal is { } refused)
        {
            return refused with { Kind = Kind };
        }

        var pin = ready.Pin!;
        bool loaded;

        try
        {
            loaded = await feed.PrepareAsync(cancellation);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin };
        }

        pinned = pin;

        try
        {
            for (var at = 0; at < months.Count; at++)
            {
                if (months[at].Asked)
                {
                    months[at] = await AskAsync(pin, months[at], cancellation, once);
                }
            }

            await feed.ReleaseAsync(loaded, cancellation);

            return new LocalRunOutcome(Kind, LocalRun.Finished, null, 0, months.Count(one => one.Outcome == PickerLessons.Written), LocalRun.NoRefusals, null, null, pin, ready.Check, ready.HashSeconds);
        }
        catch (PinBroken broken)
        {
            await feed.ReleaseAsync(loaded, cancellation);

            return LocalRun.Ended(Kind, LocalRun.PinRefused, broken.Message) with { Pin = pin };
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin };
        }
    }

    async Task<Month> AskAsync(ReadingPin pin, Month one, CancellationToken cancellation, bool once)
    {
        var prompt = PickerLessons.For(IdeaGrammar.IndexWords(one.Index), one.Picks);
        var result = one with { Prompt = prompt };

        for (var again = 0; again <= (once ? 0 : ReadingSettings.AskedAgain); again++)
        {
            ReadingReply reply;

            try
            {
                reply = await feed.AskAsync(new ReadingRequest(pin.Model, PickerLessons.Instruction, prompt, pin.Seed, PickerLessons.AnswerTokens, PickerLessons.Schema()), cancellation);
            }
            catch (ReadingRefused refused)
            {
                return result with { Outcome = PickerLessons.Refused, Cause = refused.Cause };
            }

            if (ReadingPins.AnswerDiffers(pin, reply.Model) is { } part)
            {
                throw new PinBroken($"an answer came from {part} the pin does not name: {reply.Model ?? "no model"} on {reply.RuntimeName ?? "no runtime"} {reply.RuntimeVersion}");
            }

            var read = PickerLessons.Read(reply.Content, reply.FinishReason, one.Names);

            result = result with { Answer = reply.Content, Seconds = reply.Seconds };

            if (read.Cause is null)
            {
                return result with { Outcome = PickerLessons.Written, Cause = null, Lessons = read.Lessons };
            }

            result = result with { Outcome = PickerLessons.Refused, Cause = read.Cause };
        }

        return result;
    }

    // Each index's month with the run's row, written in one transaction; the rows' ids in the months' order.
    async Task<IReadOnlyList<long>> WriteAsync(string runId, string month, DateTimeOffset started, IReadOnlyList<Month> months, LocalRunOutcome outcome, CancellationToken cancellation)
    {
        var ids = new List<long>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var at = clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

        foreach (var one in months)
        {
            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = InsertLesson;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$index_code", one.Index);
            command.Parameters.AddWithValue("$month", month);
            command.Parameters.AddWithValue("$closed", one.Picks.Count);
            command.Parameters.AddWithValue("$outcome", one.Outcome);
            command.Parameters.AddWithValue("$cause", (object?)one.Cause ?? DBNull.Value);
            command.Parameters.AddWithValue("$lessons", one.Lessons.Count == 0 ? DBNull.Value : JsonSerializer.Serialize(one.Lessons));
            command.Parameters.AddWithValue("$prompt", (object?)one.Prompt ?? DBNull.Value);
            command.Parameters.AddWithValue("$prompt_key", one.Prompt is { } prompt ? PickerLessons.Key(prompt) : DBNull.Value);
            command.Parameters.AddWithValue("$pin", one.Prompt is not null && pinned is { } pin ? pin.Id : DBNull.Value);
            command.Parameters.AddWithValue("$answer", (object?)one.Answer ?? DBNull.Value);
            command.Parameters.AddWithValue("$seconds", (object?)one.Seconds ?? DBNull.Value);
            command.Parameters.AddWithValue("$written_at", at);
            ids.Add((long)(await command.ExecuteScalarAsync(cancellation))!);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = AppendRun;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$stage", Stage);
            command.Parameters.AddWithValue("$started_at", started.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$ended_at", clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$outcome", outcome.Outcome == LocalRun.Finished ? "ok" : "failed");
            command.Parameters.AddWithValue("$rows_written", months.Count);
            command.Parameters.AddWithValue("$model_calls", months.Count(one => one.Seconds is not null));
            command.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{months.Count} index(es) read for {month}, {months.Count(one => one.Outcome == PickerLessons.Written)} written"));
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return ids;
    }
}
