using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.News;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Local;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.News;

// The test of the news question. The stories marked by hand are loaded once from a file and kept beside their marks, each with the
// words it was marked on; a run reads every one of them and every story the operator marked as the wrong one through the very piece
// the labeller reads by, with no mark handed to it, holds each answer against its mark and stores what they came to under the
// question's words and the model's file. A question or a model no run stands under labels nothing and says whose news nothing is.
//
// It asks the local model alone and takes its lock. A run that gives way to a scheduled one, or whose model stops answering, stores
// nothing: what a test found of half its stories is no test.
// see: A change of the news question or its model goes live only after the marked stories are read again
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public sealed class NewsQuestionTest(IReadingModelFeed feed, LocalModelSettings settings, IClock clock, string databaseFile, string dataRoot, Func<TimeSpan, CancellationToken, Task>? wait = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.NewsPress, Touch.Read),
            new StoreTouch(Store.NewsTestStory, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsTestRun, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.LocalModel]);

    public const string Verb = "news-test";

    public const string LoadStage = "news-test-load";

    public static string RunIdFor(DateTimeOffset at) => Verb + "-" + at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    // A marked story as its file writes it.
    public sealed record Written(
        string Ticker,
        string Company,
        string Title,
        string? Link,
        string Source,
        DateTimeOffset At,
        string Text,
        string Drawn,
        string Its,
        string[] Kinds,
        string[] Directions,
        bool BadNews,
        string? BadWords,
        string? BeforeKind,
        string? BeforeDirection);

    const string InsertStory = @"
        INSERT INTO news_test_story (ticker, company, story_key, title, link, source, published_at, text, drawn, its, kinds, directions, bad_news, bad_words, before_kind, before_direction, loaded_at, run_id)
        VALUES ($ticker, $company, $story_key, $title, $link, $source, $published_at, $text, $drawn, $its, $kinds, $directions, $bad_news, $bad_words, $before_kind, $before_direction, $loaded_at, $run_id)
        ON CONFLICT (drawn, ticker, story_key) DO NOTHING;
    ";

    const string MarkedStories = @"
        SELECT ticker, company, title, text, drawn, its, kinds, directions, bad_news, bad_words, before_kind, before_direction
        FROM news_test_story ORDER BY story;
    ";

    // A story marked wrong and taken back is in the test no longer.
    const string StoriesPressed = @"
        SELECT ticker, company, title, text, kind, direction FROM news_press
        WHERE wrong = 1 AND id IN (SELECT MAX(id) FROM news_press GROUP BY ticker, story_key)
        ORDER BY id;
    ";

    const string InsertRun = @"
        INSERT INTO news_test_run (run_id, question_version, question_sha256, model, model_sha256, drawn_at_random, marked_wrong, shown_before, shown_now, company_before, company_now, label_before, label_now, left_out, bad_news, bad_missed_before, bad_missed_now, newly_missed, not_answered, wrong, seconds, read_at)
        VALUES ($run_id, $question_version, $question_sha256, $model, $model_sha256, $drawn_at_random, $marked_wrong, $shown_before, $shown_now, $company_before, $company_now, $label_before, $label_now, $left_out, $bad_news, $bad_missed_before, $bad_missed_now, $newly_missed, $not_answered, $wrong, $seconds, $read_at);
    ";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows_written, $model_calls, 0, '0', $detail);
    ";

    static readonly JsonSerializerOptions AsWritten = new(JsonSerializerDefaults.Web);

    static readonly JsonSerializerOptions Plain = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    readonly Func<TimeSpan, CancellationToken, Task> wait = wait ?? Task.Delay;

    // The marked stories of a file kept beside those already held, each once. One that says something outside the marks' own words
    // stops the load with none of the file's kept.
    public async Task<(bool Loaded, string Said)> LoadAsync(string file, CancellationToken cancellation = default)
    {
        Written[] stories;

        try
        {
            await using var read = File.OpenRead(file);

            stories = await JsonSerializer.DeserializeAsync<Written[]>(read, AsWritten, cancellation) ?? [];
        }
        catch (Exception refused) when (refused is IOException or JsonException or UnauthorizedAccessException)
        {
            return (false, $"{Verb}: {file} could not be read, so no story is loaded: {refused.Message}");
        }

        if (stories.Select((story, at) => (Row: at + 1, Refused: RefusedFor(story))).FirstOrDefault(one => one.Refused is not null) is { Refused: { } why } first)
        {
            return (false, FormattableString.Invariant($"{Verb}: story {first.Row} of {file} {why}, so no story is loaded."));
        }

        var now = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = connection.BeginTransaction();

        var added = 0;

        foreach (var story in stories)
        {
            await using var insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = InsertStory;
            insert.Parameters.AddWithValue("$ticker", story.Ticker);
            insert.Parameters.AddWithValue("$company", story.Company);
            insert.Parameters.AddWithValue("$story_key", StoryKey.Of(story.Link, story.Title, story.At));
            insert.Parameters.AddWithValue("$title", story.Title);
            insert.Parameters.AddWithValue("$link", (object?)story.Link ?? DBNull.Value);
            insert.Parameters.AddWithValue("$source", story.Source);
            insert.Parameters.AddWithValue("$published_at", Stamp(story.At));
            insert.Parameters.AddWithValue("$text", story.Text);
            insert.Parameters.AddWithValue("$drawn", story.Drawn);
            insert.Parameters.AddWithValue("$its", story.Its);
            insert.Parameters.AddWithValue("$kinds", string.Join(' ', story.Kinds));
            insert.Parameters.AddWithValue("$directions", string.Join(' ', story.Directions));
            insert.Parameters.AddWithValue("$bad_news", story.BadNews ? 1 : 0);
            insert.Parameters.AddWithValue("$bad_words", (object?)story.BadWords ?? DBNull.Value);
            insert.Parameters.AddWithValue("$before_kind", (object?)story.BeforeKind ?? DBNull.Value);
            insert.Parameters.AddWithValue("$before_direction", (object?)story.BeforeDirection ?? DBNull.Value);
            insert.Parameters.AddWithValue("$loaded_at", Stamp(now));
            insert.Parameters.AddWithValue("$run_id", RunIdFor(now));

            added += await insert.ExecuteNonQueryAsync(cancellation);
        }

        if (added > 0)
        {
            await RecordAsync(connection, transaction, LoadStage, now, clock.UtcNow, added, 0, new { loaded = added, held = stories.Length - added }, cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return (true, FormattableString.Invariant($"{Verb}: {added} marked stories loaded of the {stories.Length} in the file, {stories.Length - added} held already."));
    }

    // What a story of the file says that no mark may, none where all of it is one.
    static string? RefusedFor(Written story) =>
        string.IsNullOrWhiteSpace(story.Ticker) || string.IsNullOrWhiteSpace(story.Company) || string.IsNullOrWhiteSpace(story.Title) || story.Text is null || story.Source is null ? "names no stock, no company, no title or no text"
        : story.Drawn is not (TestedStory.AtRandom or TestedStory.OfAnAnalyst or TestedStory.Held) ? "says it was drawn in no way this test knows"
        : story.Its is not (TestedStory.Yes or TestedStory.No or TestedStory.Either) ? "does not say whose news it is"
        : story.Kinds is null || story.Kinds.Except(NewsInstruction.Kinds, StringComparer.Ordinal).Any() ? "names a kind outside the nine"
        : story.Directions is null || story.Directions.Except(NewsInstruction.Directions, StringComparer.Ordinal).Any() ? "names a direction outside the three"
        : story.Drawn == TestedStory.AtRandom && story.Its != TestedStory.No && (story.Kinds.Length == 0 || story.Directions.Length == 0) ? "says nothing of what label would be right"
        : (story.BeforeKind is null) != (story.BeforeDirection is null) ? "gives half the label it had before"
        : null;

    // Every marked story read, scored and stored; or why it was not, with nothing stored.
    public async Task<(NewsTestResult? Result, string Said)> RunAsync(CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;

        if (settings.ModelFile is not { } relative)
        {
            return (null, $"{Verb}: {NewsLabeller.ModelFileNotSet}, {settings.Profile}, so nothing is read.");
        }

        var folder = LocalModelFile.FolderOf(settings);

        if (LocalModelFile.Facts(folder, relative) is null)
        {
            return (null, $"{Verb}: no file {relative} stands under LM Studio's models folder, so nothing is read.");
        }

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var stories = await StoriesAsync(connection, cancellation);

        if (!stories.Any(story => story.Drawn == TestedStory.AtRandom))
        {
            return (null, $"{Verb}: no marked story is loaded yet, so nothing is read. Load them with '{Verb} --load <file>'.");
        }

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var sha = await LocalModelFile.HashAsync(folder, relative, cancellation);
        var members = await MemberCompanies.NamesAsync(connection, DateOnly.FromDateTime(started.UtcDateTime), cancellation);
        var reader = new NewsStoryReader(feed, settings.Model, ReadingSettings.Seed, NewsLabelling.AnswerTokens);
        var read = new List<(TestedStory, TestedReading)>();

        try
        {
            var loaded = await feed.PrepareAsync(cancellation);

            foreach (var story in stories)
            {
                if (HandRuns.MustGiveWay(dataRoot) is { } going)
                {
                    await feed.ReleaseAsync(loaded, cancellation);

                    return (null, FormattableString.Invariant($"{Verb}: it ended for {going} at {read.Count} of {stories.Count} stories, so nothing is stored. Run it again once that has finished."));
                }

                if (await reader.ReadAsync(story.Ticker, story.Company, story.Title, story.Text, members, cancellation) is not { } answer)
                {
                    await feed.ReleaseAsync(loaded, cancellation);

                    return (null, FormattableString.Invariant($"{Verb}: the local model did not answer story {read.Count + 1} of {stories.Count}, so nothing is stored. Run it again."));
                }

                read.Add((story, ReadingOf(story, answer, members)));
            }

            await feed.ReleaseAsync(loaded, cancellation);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return (null, FormattableString.Invariant($"{Verb}: the local model stopped answering at {read.Count} of {stories.Count} stories, so nothing is stored: {gone.Message}"));
        }

        var ended = clock.UtcNow;
        var (result, wrong) = NewsTestScore.Of(read, ended);

        await using (var transaction = connection.BeginTransaction())
        {
            await StoreAsync(connection, transaction, result, wrong, RunIdFor(started), reader.Answered ?? settings.Model, sha, (ended - started).TotalSeconds, cancellation);
            await RecordAsync(connection, transaction, Verb, started, ended, 1, reader.Calls, new { stories = stories.Count, shown = result.ShownNow, wrong = result.WrongNow, newlyMissed = result.NewlyMissed }, cancellation);
            await transaction.CommitAsync(cancellation);
        }

        return (result, SaidOf(result, wrong, stories.Count));
    }

    // A story read before a buy stays its company's where its title or the words called bad name the company, as the read before a buy has it.
    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    static TestedReading ReadingOf(TestedStory story, NewsRead read, MemberNames members) => read.Outcome switch
    {
        NewsLabelling.Labelled => new TestedReading(true, read.Label!.Kind, read.Label.Direction),
        NewsLabelling.NotIts => new TestedReading(story.Drawn == TestedStory.Held && WhoseNews.BeforeABuy(null, read.Cause!, story.Title, story.BadWords, story.Ticker, story.Company, members).Own, null, null),
        _ => new TestedReading(false, null, null, Read: false),
    };

    // What a run says at its end: the lines wrong before and now, the real bad news, and each story it got wrong.
    static string SaidOf(NewsTestResult result, IReadOnlyList<WrongReading> wrong, int stories)
    {
        var lines = wrong.Select(one => $"  {one.Ticker}: {one.Title} [{one.What}{(one.Kind is null ? string.Empty : $"; read as {NewsInstruction.NameOf(one.Kind, one.Direction)}, {one.Direction}")}]");

        return string.Join(Environment.NewLine,
        [
            FormattableString.Invariant($"{Verb}: {stories} marked stories read, {result.Random} of them drawn at random and {result.Marked} marked by the operator."),
            FormattableString.Invariant($"  lines wrong: {result.WrongNow} of {result.ShownNow} now, {result.WrongBefore} of {result.ShownBefore} before ({(result.FewEnoughWrong ? "inside" : "over")} the aim of 1 in {NewsTestResult.OneIn})"),
            FormattableString.Invariant($"  real bad news missed: {result.MissedNow} of {result.BadNews} now, {result.MissedBefore} before, {result.NewlyMissed} that was caught before"),
            FormattableString.Invariant($"  a company's own stories left out: {result.LeftOut}; answers that could not be read: {result.NotAnswered}"),
            .. lines,
        ]);
    }

    static async Task<IReadOnlyList<TestedStory>> StoriesAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var stories = new List<TestedStory>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = MarkedStories;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                stories.Add(new TestedStory(
                    reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5),
                    Words(reader.GetString(6)), Words(reader.GetString(7)), reader.GetInt64(8) == 1, Stated(reader, 9), Stated(reader, 10), Stated(reader, 11)));
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = StoriesPressed;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                stories.Add(new TestedStory(
                    reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), TestedStory.Marked, TestedStory.No,
                    [], [], false, null, Stated(reader, 4), Stated(reader, 5)));
            }
        }

        return stories;
    }

    static async Task RecordAsync(SqliteConnection connection, SqliteTransaction transaction, string stage, DateTimeOffset started, DateTimeOffset ended, int written, int calls, object detail, CancellationToken cancellation)
    {
        await using var append = connection.CreateCommand();

        append.Transaction = transaction;
        append.CommandText = AppendRun;
        append.Parameters.AddWithValue("$run_id", RunIdFor(started));
        append.Parameters.AddWithValue("$stage", stage);
        append.Parameters.AddWithValue("$started_at", Stamp(started));
        append.Parameters.AddWithValue("$ended_at", Stamp(ended));
        append.Parameters.AddWithValue("$rows_written", written);
        append.Parameters.AddWithValue("$model_calls", calls);
        append.Parameters.AddWithValue("$detail", JsonSerializer.Serialize(detail, Plain));

        await append.ExecuteNonQueryAsync(cancellation);
    }

    static async Task StoreAsync(SqliteConnection connection, SqliteTransaction transaction, NewsTestResult result, IReadOnlyList<WrongReading> wrong, string runId, string model, string sha, double seconds, CancellationToken cancellation)
    {
        await using var insert = connection.CreateCommand();

        insert.Transaction = transaction;
        insert.CommandText = InsertRun;
        insert.Parameters.AddWithValue("$run_id", runId);
        insert.Parameters.AddWithValue("$question_version", NewsInstruction.Version);
        insert.Parameters.AddWithValue("$question_sha256", NewsInstruction.Hash);
        insert.Parameters.AddWithValue("$model", model);
        insert.Parameters.AddWithValue("$model_sha256", sha);
        insert.Parameters.AddWithValue("$drawn_at_random", result.Random);
        insert.Parameters.AddWithValue("$marked_wrong", result.Marked);
        insert.Parameters.AddWithValue("$shown_before", result.ShownBefore);
        insert.Parameters.AddWithValue("$shown_now", result.ShownNow);
        insert.Parameters.AddWithValue("$company_before", result.CompanyBefore);
        insert.Parameters.AddWithValue("$company_now", result.CompanyNow);
        insert.Parameters.AddWithValue("$label_before", result.LabelBefore);
        insert.Parameters.AddWithValue("$label_now", result.LabelNow);
        insert.Parameters.AddWithValue("$left_out", result.LeftOut);
        insert.Parameters.AddWithValue("$bad_news", result.BadNews);
        insert.Parameters.AddWithValue("$bad_missed_before", result.MissedBefore);
        insert.Parameters.AddWithValue("$bad_missed_now", result.MissedNow);
        insert.Parameters.AddWithValue("$newly_missed", result.NewlyMissed);
        insert.Parameters.AddWithValue("$not_answered", result.NotAnswered);
        insert.Parameters.AddWithValue("$wrong", JsonSerializer.Serialize(wrong, Plain));
        insert.Parameters.AddWithValue("$seconds", Math.Round(seconds, 1));
        insert.Parameters.AddWithValue("$read_at", Stamp(result.ReadAt));

        await insert.ExecuteNonQueryAsync(cancellation);
    }

    static string[] Words(string said) => said.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    static string? Stated(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
