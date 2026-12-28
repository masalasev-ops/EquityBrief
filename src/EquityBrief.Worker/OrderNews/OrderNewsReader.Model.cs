using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Worker.Local;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// The version the question is asked under, as its pin's row holds it: the model, its file by its path under LM Studio's models
// folder with the file's SHA-256, its size and the instant it was last modified, the runtime that answered the probe, kept as a
// record, the question's version and the hash of everything that decides what the model is sent, the hash of its first two looks'
// share of that alone, the seed, the answer's budget and the window the model is loaded at.
public sealed record OrderNewsPin(
    long Id,
    string Model,
    string File,
    string Sha256,
    long Size,
    DateTimeOffset Modified,
    string RuntimeName,
    string RuntimeVersion,
    int QuestionVersion,
    string QuestionSha256,
    string BaseSha256,
    int Seed,
    int AnswerTokens,
    int Context,
    DateTimeOffset WrittenAt)
{
    // Whether the question it was written for is the one this build asks, so an answer kept under it answers the same one.
    public bool HoldsTheQuestion => QuestionVersion == OrderNewsQuestion.Version && string.Equals(QuestionSha256, OrderNewsQuestion.Hash, StringComparison.Ordinal);

    // Whether a yes to its first two looks is put to a third, which code decides from.
    public bool ThirdLook => QuestionVersion >= OrderNewsQuestion.ThirdLookFrom;
}

// How a run puts a stock's stories to the local model: under the newest pin alone, with nothing asked where the model, its file,
// the question or the window is not the pin's; the file hashed whole on a week's first run; one local run at a time by the
// model's own lock; each story asked with the company's name out, a yes put to a second look and one that holds of a kind that
// stops a buy to a third, and each answer kept as it arrives, so a run cut short asks none of them again. The first thing that
// ends the asking is kept with why, and every story left without an answer reads as not read.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
// see: A reading is taken only at the window its pin names, and the model is loaded again at it wherever it is held at another
public sealed partial class OrderNewsReader
{
    public const string NoPin = "no version of the question is written yet";
    public const string LockHeld = "another local run held the model to the end";
    public const string TimedOut = "it did not answer in time";
    public const string QuestionPart = "the question";
    public const string PinUnchanged = "holds this model, its file, the question and the window already";
    public const string PinRefused = "the probe was not answered by the profile's own model on a runtime that names itself";

    // How many asks may go without an answer in time before the model is asked no more in a run.
    public const int TimeoutsAllowed = 2;

    // The model as one run holds it: the newest pin once it has been looked for, why it can be asked nothing more, how its file
    // was checked and how long a whole hash took, the asks no answer came to in time, and the locks and the loaded model the run
    // lets go of at its end or while it stands aside.
    sealed class ModelHeld
    {
        public bool Looked { get; set; }

        public OrderNewsPin? Pin { get; set; }

        public string? Why { get; set; }

        public bool Checked { get; set; }

        public string? FileCheck { get; set; }

        public double? HashSeconds { get; set; }

        public int TimedOut { get; set; }

        public bool Loaded { get; set; }

        public List<FileStream> Locks { get; } = [];
    }

    // What the model's looks at a story came to: its answer, none where code could not read one, the kind and the sentence a yes
    // rests on by its number and its words, the second look's answer and the third's where there was one, and the version and the
    // run its row stands under.
    sealed record Answered(string? Answer, string? Kind, int? Sentence, string? Words, string? Second, ThirdAnswer? Third, long Pin, string RunId)
    {
        public static Answered None { get; } = new(null, null, null, null, null, null, 0, string.Empty);

        // Whether both looks held it of a kind that stops a buy, which is what a third look is put to.
        public bool Held => StoryRead.StateOf(Answer, Kind, Second) == StoryRead.Bad;
    }

    // One look as it was read: the answer or why there is none, the prompt's tokens, the seconds it took, how many sentences
    // were sent and whether the text was cut to the window.
    sealed record Look<T>(T? Answer, string? Cause, int? Tokens, double Seconds, int Sentences, bool Cut)
        where T : class;

    // The model answering as no model of the pin's, which ends the asking with nothing kept of that answer.
    sealed class NotThePins(string why) : Exception(why);

    async Task<OrderNewsPin?> PinnedAsync(Working working, CancellationToken cancellation)
    {
        if (!working.Model.Looked)
        {
            await using var connection = await OpenAsync(cancellation);

            working.Model.Pin = await NewestPinAsync(connection, cancellation);
            working.Model.Looked = true;
        }

        return working.Model.Pin;
    }

    // Whether the model can be asked now: the pin's own, checked once a run, its lock held and the model loaded at the pin's
    // window, looked at before each story since LM Studio may load it again at a window of its own.
    async Task<bool> ReadyAsync(Working working, CancellationToken cancellation)
    {
        var held = working.Model;

        if (held.Why is not null)
        {
            return false;
        }

        if (await PinnedAsync(working, cancellation) is not { } pin)
        {
            held.Why = NoPin;

            return false;
        }

        if (!held.Checked)
        {
            if (await DiffersAsync(held, pin, cancellation) is { } part)
            {
                held.Why = FormattableString.Invariant($"{part} differs from the question's version {pin.Id}");

                return false;
            }

            held.Checked = true;
        }

        if (held.Locks.Count == 0 && !await LockedAsync(working, cancellation))
        {
            held.Why = LockHeld;

            return false;
        }

        try
        {
            held.Loaded |= await model.PrepareAsync(cancellation);

            return true;
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            held.Why = gone.Message;

            return false;
        }
    }

    // The local model's lock, and for a run over a copy of the store the lock beside the store it was copied from, each waited
    // for to the run's end and no further.
    async Task<bool> LockedAsync(Working working, CancellationToken cancellation)
    {
        foreach (var root in new[] { dataRoot, HandRuns.Beside() }.OfType<string>())
        {
            var taken = await LocalLocks.TakeAsync(root, clock.UtcNow, clock, wait, cancellation);

            if (taken is null)
            {
                await working.Output.WriteLineAsync($"{Stage}: another local run holds the model, so this one waits for it");

                taken = await LocalLocks.TakeAsync(root, working.Until, clock, wait, cancellation);
            }

            if (taken is null)
            {
                return false;
            }

            working.Model.Locks.Add(taken);
        }

        return true;
    }

    // Started by hand, the run stands aside here for the runs that come first, the model and its lock let go while it waits.
    // see: Nothing started by hand runs while the night or the picker or the proof or the sweep or a fill check runs
    async Task StandAsideAsync(Working working, CancellationToken cancellation)
    {
        if (HandRuns.MustGiveWay(dataRoot) is null)
        {
            return;
        }

        await ReleaseModelAsync(working, cancellation);
        await HandRuns.GiveWayAsync(dataRoot, Stage, working.Output, wait, cancellation: cancellation);
    }

    // The model unloaded where this run loaded it, and its lock let go.
    async Task ReleaseModelAsync(Working working, CancellationToken cancellation)
    {
        var held = working.Model;

        if (held.Loaded)
        {
            held.Loaded = false;

            try
            {
                await model.ReleaseAsync(true, cancellation);
            }
            catch (ReadingRuntimeUnavailable)
            {
                // A runtime that has gone holds no model to let go of.
            }
        }

        foreach (var taken in held.Locks)
        {
            await taken.DisposeAsync();
        }

        held.Locks.Clear();
    }

    // The first part the run differs from the pin in before it asks anything, or none. The file is hashed whole where its size
    // or its modified instant is not the pin's, and on the first run of a week that no run has found it the pin's in.
    async Task<string?> DiffersAsync(ModelHeld held, OrderNewsPin pin, CancellationToken cancellation)
    {
        if (!string.Equals(settings.Model, pin.Model, StringComparison.Ordinal))
        {
            return ReadingPins.ModelPart;
        }

        if (!pin.HoldsTheQuestion)
        {
            return QuestionPart;
        }

        if (settings.ContextTokens != pin.Context)
        {
            return ReadingPins.WindowPart;
        }

        var folder = LocalModelFile.FolderOf(settings);

        if (settings.ModelFile is not { } relative || !string.Equals(relative, pin.File, StringComparison.Ordinal) || LocalModelFile.Facts(folder, relative) is not { } facts)
        {
            return ReadingPins.FilePart;
        }

        if (facts.Size == pin.Size && facts.Modified.UtcTicks == pin.Modified.UtcTicks && await HashedThisWeekAsync(cancellation))
        {
            held.FileCheck = ReadingPins.SizeAndTime;

            return null;
        }

        var started = clock.UtcNow;
        var sha = await LocalModelFile.HashAsync(folder, relative, cancellation);

        held.HashSeconds = Math.Round((clock.UtcNow - started).TotalSeconds, 1);

        if (!string.Equals(sha, pin.Sha256, StringComparison.Ordinal))
        {
            return ReadingPins.FilePart;
        }

        held.FileCheck = ReadingPins.WholeHash;

        return null;
    }

    const string LastHashedWhole = "SELECT MAX(started_at) FROM run_log WHERE stage = '" + Stage + "' AND json_extract(detail, '$.fileCheck') = '" + ReadingPins.WholeHash + "';";

    async Task<bool> HashedThisWeekAsync(CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = LastHashedWhole;

        return await select.ExecuteScalarAsync(cancellation) is string last && ReadingPins.WeekOf(At(last)) == ReadingPins.WeekOf(clock.UtcNow);
    }

    // Each story put to the model in turn, its answer kept as it arrives, until none is left or the model can be asked no more.
    async Task AskEachAsync(Working working, string ticker, IEnumerable<Stored> stories, ReleaseFiler filer, Dictionary<string, Answered> answers, CancellationToken cancellation)
    {
        foreach (var story in stories)
        {
            await StandAsideAsync(working, cancellation);

            if (!await ReadyAsync(working, cancellation))
            {
                return;
            }

            try
            {
                answers[story.Id] = await AskAsync(working, ticker, story, answers.GetValueOrDefault(story.Id), filer, cancellation);
            }
            catch (Exception ended) when (ended is ReadingRuntimeUnavailable or NotThePins)
            {
                working.Model.Why = ended.Message;

                return;
            }
        }
    }

    // One story asked the question; where the answer is yes, the title and the sentence it rests on alone shown to the model again,
    // and a yes that look does not hold stops nothing; and where it holds one of a kind that stops a buy, its whole text put to the
    // third look. A story whose first two answers are kept already is asked the third alone.
    async Task<Answered> AskAsync(Working working, string ticker, Stored story, Answered? kept, ReleaseFiler filer, CancellationToken cancellation)
    {
        var text = OrderNewsText.Of(story.Title, story.Text, filer, story.Filing);
        var pin = working.Model.Pin!;

        if (kept is { Held: true })
        {
            var again = await ThirdAsync(working, text, kept.Kind!, kept.Sentence!.Value, cancellation);

            await KeepThirdAsync(working, ticker, story.Id, kept, again, cancellation);

            return kept with { Third = again.Answer, Pin = pin.Id, RunId = working.RunId };
        }

        working.Asked++;

        var first = await LookAsync(
            working,
            OrderNewsQuestion.Instruction,
            text.Text,
            OrderNewsQuestion.Schema(),
            (reply, sent) => OrderNewsQuestion.Read(reply.Content, reply.FinishReason, NumberedText.Held(sent)),
            cancellation);
        Look<string>? second = null;

        if (first.Answer is { Answer: OrderNewsQuestion.Yes } yes)
        {
            working.SecondLooks++;
            second = await LookAsync(
                working,
                OrderNewsQuestion.SecondInstruction,
                OrderNewsQuestion.SecondText(text, yes.Sentence),
                OrderNewsQuestion.SecondSchema(),
                (reply, _) => OrderNewsQuestion.ReadSecond(reply.Content, reply.FinishReason),
                cancellation);
        }

        var words = first.Answer is { Sentence: >= 0 and var at } && at < text.Written.Count ? text.Written[at] : null;
        var answered = new Answered(first.Answer?.Answer, first.Answer?.Kind, first.Answer?.Sentence, words, second?.Answer, null, pin.Id, working.RunId);
        var third = pin.ThirdLook && answered.Held ? await ThirdAsync(working, text, answered.Kind!, answered.Sentence!.Value, cancellation) : null;

        await KeepAnswerAsync(working, ticker, story.Id, first, words, second, third, text.Whole, cancellation);

        return answered with { Third = third?.Answer };
    }

    Task<Look<ThirdAnswer>> ThirdAsync(Working working, NumberedText text, string kind, int sentence, CancellationToken cancellation)
    {
        working.ThirdLooks++;

        return LookAsync(working, OrderNewsThird.Instruction(kind, sentence), text.Text, OrderNewsThird.Schema(kind), (reply, _) => OrderNewsThird.Read(kind, reply.Content, reply.FinishReason), cancellation);
    }

    // One text put to the model at the pin's settings: asked once more where code cannot read its answer, cut to the window on
    // the runtime's own count where it is longer, and not asked again where no answer came in time, which counts against the
    // companies' own news unless it is told to count elsewhere.
    // see: A release longer than the model's window is read from its opening that fits, with a marker where it was cut
    async Task<Look<T>> LookAsync<T>(
        Working working, string instruction, string text, JsonObject schema, Func<ReadingReply, string, (T? Answer, string? Cause)> read, CancellationToken cancellation, Action? late = null)
        where T : class
    {
        var pin = working.Model.Pin!;
        var (asked, cuts, seconds) = (0, 0, 0.0);
        int? tokens = null;

        bool Cut(int counted, int context)
        {
            if (cuts >= ReleaseFit.Cuts || ReleaseFit.Cut(text, instruction.Length, instruction.Length + text.Length, counted, context, pin.AnswerTokens) is not { } cut)
            {
                return false;
            }

            (text, cuts) = (cut, cuts + 1);

            return true;
        }

        while (true)
        {
            ReadingReply reply;

            try
            {
                reply = await model.AskAsync(new ReadingRequest(pin.Model, instruction, text, pin.Seed, pin.AnswerTokens, schema), cancellation);
            }
            catch (ReadingRefused refused)
            {
                if (refused.Context is { } window && window != pin.Context)
                {
                    throw new NotThePins(FormattableString.Invariant($"it was loaded at a window of {window} tokens and not the {pin.Context} its version names"));
                }

                if (refused is { PromptTokens: { } counted, Context: { } context } && Cut(counted, context))
                {
                    continue;
                }

                if (refused.Cause == ReleaseAnswers.NotAnsweredInTime)
                {
                    if (late is not null)
                    {
                        late();
                    }
                    else if (++working.Model.TimedOut >= TimeoutsAllowed)
                    {
                        working.Model.Why = TimedOut;
                    }
                }

                return new Look<T>(null, refused.Cause, tokens, seconds, NumberedText.Held(text), cuts > 0);
            }

            seconds += reply.Seconds;
            tokens = reply.PromptTokens;

            if (!string.Equals(reply.Model, pin.Model, StringComparison.Ordinal))
            {
                throw new NotThePins($"an answer came from {reply.Model ?? "no model"} and not {pin.Model}");
            }

            if (string.Equals(reply.FinishReason, ReleaseAnswers.BudgetReached, StringComparison.Ordinal)
                && ReleaseFit.Overran(reply.PromptTokens, pin.Context, pin.AnswerTokens)
                && Cut(reply.PromptTokens, pin.Context))
            {
                continue;
            }

            var (answer, cause) = read(reply, text);

            if (answer is not null || ++asked > ReadingSettings.AskedAgain)
            {
                return new Look<T>(answer, cause, tokens, seconds, NumberedText.Held(text), cuts > 0);
            }
        }
    }

    async Task KeepThirdAsync(Working working, string ticker, string story, Answered kept, Look<ThirdAnswer> third, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertThird;
        insert.Parameters.AddWithValue("$ticker", ticker);
        insert.Parameters.AddWithValue("$story", story);
        insert.Parameters.AddWithValue("$pin", working.Model.Pin!.Id);
        insert.Parameters.AddWithValue("$run_id", working.RunId);
        insert.Parameters.AddWithValue("$from_pin", kept.Pin);
        insert.Parameters.AddWithValue("$from_run", kept.RunId);
        insert.Parameters.AddWithValue("$third", (object?)third.Answer?.ToJson() ?? DBNull.Value);
        insert.Parameters.AddWithValue("$third_cause", (object?)third.Cause ?? DBNull.Value);
        insert.Parameters.AddWithValue("$seconds", third.Seconds);
        insert.Parameters.AddWithValue("$at", Instant(clock.UtcNow));

        working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
    }

    async Task KeepAnswerAsync(Working working, string ticker, string story, Look<OrderNewsAnswer> first, string? words, Look<string>? second, Look<ThirdAnswer>? third, bool whole, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertAnswer;
        insert.Parameters.AddWithValue("$ticker", ticker);
        insert.Parameters.AddWithValue("$story", story);
        insert.Parameters.AddWithValue("$pin", working.Model.Pin!.Id);
        insert.Parameters.AddWithValue("$run_id", working.RunId);
        insert.Parameters.AddWithValue("$answer", (object?)first.Answer?.Answer ?? DBNull.Value);
        insert.Parameters.AddWithValue("$kind", (object?)first.Answer?.Kind ?? DBNull.Value);
        insert.Parameters.AddWithValue("$sentence", (object?)first.Answer?.Sentence ?? DBNull.Value);
        insert.Parameters.AddWithValue("$words", (object?)words ?? DBNull.Value);
        insert.Parameters.AddWithValue("$cause", (object?)first.Cause ?? DBNull.Value);
        insert.Parameters.AddWithValue("$second", (object?)second?.Answer ?? DBNull.Value);
        insert.Parameters.AddWithValue("$second_cause", (object?)second?.Cause ?? DBNull.Value);
        insert.Parameters.AddWithValue("$third", (object?)third?.Answer?.ToJson() ?? DBNull.Value);
        insert.Parameters.AddWithValue("$third_cause", (object?)third?.Cause ?? DBNull.Value);
        insert.Parameters.AddWithValue("$sentences", first.Sentences);
        insert.Parameters.AddWithValue("$whole", whole && !first.Cut ? 1 : 0);
        insert.Parameters.AddWithValue("$tokens", (object?)first.Tokens ?? DBNull.Value);
        insert.Parameters.AddWithValue("$seconds", first.Seconds + (second?.Seconds ?? 0) + (third?.Seconds ?? 0));
        insert.Parameters.AddWithValue("$at", Instant(clock.UtcNow));

        working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
    }

    // An answer to the first two looks stands under every version that sends them the same to the same model at the same settings,
    // and one to the third under the versions of the same whole question alone.
    const string AnswersKept = @"
        SELECT one.story_id, one.answer, one.kind, one.sentence, one.words, one.second,
               CASE WHEN given.question_version = asked.question_version AND given.question_sha256 = asked.question_sha256 THEN one.third END,
               one.pin, one.run_id
        FROM order_story_answer AS one
        JOIN order_news_pin AS given ON given.id = one.pin
        JOIN order_news_pin AS asked ON asked.id = $pin
        WHERE one.ticker = $ticker AND one.answer IS NOT NULL AND (one.answer <> 'yes' OR one.second IS NOT NULL)
          AND COALESCE(given.base_sha256, given.question_sha256) = COALESCE(asked.base_sha256, asked.question_sha256)
          AND given.model = asked.model AND given.sha256 = asked.sha256 AND given.seed = asked.seed
          AND given.temperature = asked.temperature AND given.answer_tokens = asked.answer_tokens AND given.context = asked.context
        ORDER BY one.asked_at, one.rowid;";

    // Each of a stock's stories the model has answered in a way code can read, as a version holds it: by the newest such answer, and
    // by the newest that holds a third look where any does.
    static async Task<Dictionary<string, Answered>> AnswersAsync(SqliteConnection connection, string ticker, long pin, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = AnswersKept;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$pin", pin);

        var answers = new Dictionary<string, Answered>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            string? Column(int at) => reader.IsDBNull(at) ? null : reader.GetString(at);

            var (story, third) = (reader.GetString(0), Column(6) is { } json ? ThirdAnswer.FromJson(json) : null);

            if (third is not null || answers.GetValueOrDefault(story)?.Third is null)
            {
                answers[story] = new Answered(Column(1), Column(2), reader.IsDBNull(3) ? null : reader.GetInt32(3), Column(4), Column(5), third, reader.GetInt64(7), reader.GetString(8));
            }
        }

        return answers;
    }

    const string FilerNames = "SELECT names, tickers FROM release_filer WHERE cik = $cik;";

    const string FilerTitles = "SELECT DISTINCT title FROM sec_ticker WHERE cik = $cik;";

    const string FilerTickers = @"
        SELECT ticker FROM company WHERE cik = $cik
        UNION SELECT ticker FROM pulled_company WHERE cik = $cik
        UNION SELECT ticker FROM sec_ticker WHERE cik = $cik;";

    const string FilerPeople = "SELECT DISTINCT owners FROM insider_trade WHERE cik = $cik;";

    // What a stock's texts are read without: its company's names as the store and its submissions hold them, its tickers, and
    // the people its insiders' filings name; its company's name and its ticker alone where the SEC holds it under no number.
    // see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept
    async Task<ReleaseFiler> FilerAsync(Known known, string ticker, CancellationToken cancellation)
    {
        var names = new List<string?> { known.CompanyOf(ticker) };
        var tickers = new List<string?> { ticker };

        if (known.Ciks.GetValueOrDefault(ticker) is not { } cik)
        {
            return Filer([]);
        }

        await using var connection = await OpenAsync(cancellation);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = FilerNames;
            command.Parameters.AddWithValue("$cik", cik);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            if (await reader.ReadAsync(cancellation))
            {
                names.AddRange(JsonSerializer.Deserialize<string[]>(reader.GetString(0)) ?? []);
                tickers.AddRange(JsonSerializer.Deserialize<string[]>(reader.GetString(1)) ?? []);
            }
        }

        names.AddRange(await ColumnAsync(connection, FilerTitles, cik, cancellation));
        tickers.AddRange(await ColumnAsync(connection, FilerTickers, cik, cancellation));

        return Filer(await ColumnAsync(connection, FilerPeople, cik, cancellation));

        ReleaseFiler Filer(IReadOnlyList<string> people) => new(
            [.. names.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)],
            [.. tickers.OfType<string>().Distinct(StringComparer.Ordinal)],
            people);
    }

    static async Task<IReadOnlyList<string>> ColumnAsync(SqliteConnection connection, string sql, string cik, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.Parameters.AddWithValue("$cik", cik);

        var values = new List<string>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (!reader.IsDBNull(0))
            {
                values.Add(reader.GetString(0));
            }
        }

        return values;
    }

    const string NewestPin = @"
        SELECT id, model, model_file, sha256, size, modified, runtime_name, runtime_version, question_version, question_sha256,
               COALESCE(base_sha256, question_sha256), seed, answer_tokens, context, written_at
        FROM order_news_pin WHERE id = $id OR $id IS NULL ORDER BY id DESC LIMIT 1;";

    public static Task<OrderNewsPin?> NewestPinAsync(SqliteConnection connection, CancellationToken cancellation = default) => PinNumberedAsync(connection, null, cancellation);

    // The version numbered as given, or the newest where none is.
    static async Task<OrderNewsPin?> PinNumberedAsync(SqliteConnection connection, long? id, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NewestPin;
        command.Parameters.AddWithValue("$id", (object?)id ?? DBNull.Value);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation)
            ? new OrderNewsPin(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt64(4),
                At(reader.GetString(5)),
                reader.GetString(6),
                reader.GetString(7),
                reader.GetInt32(8),
                reader.GetString(9),
                reader.GetString(10),
                reader.GetInt32(11),
                reader.GetInt32(12),
                reader.GetInt32(13),
                At(reader.GetString(14)))
            : null;
    }

    // Whether two versions ask the same question of the same model's file by the same settings, whichever runtime answered.
    static bool AsksAlike(OrderNewsPin one, OrderNewsPin other) =>
        one with { Id = other.Id, Modified = other.Modified, RuntimeName = other.RuntimeName, RuntimeVersion = other.RuntimeVersion, WrittenAt = other.WrittenAt } == other;

    // A version of the question written by hand: the model's file hashed whole, the runtime read off a probe's answer, the
    // question by its version and its hash, the seed, the answer's budget and the window, written where any part but the runtime
    // differs from the newest and refused where none does.
    public async Task<bool> PinAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var working = new Working(RunIdFor(clock.UtcNow), clock.UtcNow, null, output);

        try
        {
            return await PinAsync(working, cancellation);
        }
        finally
        {
            await ReleaseModelAsync(working, CancellationToken.None);
        }
    }

    async Task<bool> PinAsync(Working working, CancellationToken cancellation)
    {
        var folder = LocalModelFile.FolderOf(settings);

        if (settings.ModelFile is not { } relative || LocalModelFile.Facts(folder, relative) is not { } facts)
        {
            await working.Output.WriteLineAsync($"{Stage}: the local profile {settings.Profile} names no file that stands under LM Studio's models folder, so no version is written");

            return false;
        }

        await LockedAsync(working, cancellation);

        var started = clock.UtcNow;
        var sha = await LocalModelFile.HashAsync(folder, relative, cancellation);

        working.Model.HashSeconds = Math.Round((clock.UtcNow - started).TotalSeconds, 1);

        ReadingReply probe;

        try
        {
            working.Model.Loaded |= await model.PrepareAsync(cancellation);
            probe = await model.AskAsync(new ReadingRequest(settings.Model, LocalRun.ProbeInstruction, LocalRun.ProbeText, ReadingSettings.Seed, LocalRun.ProbeTokens), cancellation);
        }
        catch (Exception refused) when (refused is ReadingRefused or ReadingRuntimeUnavailable)
        {
            await working.Output.WriteLineAsync($"{Stage}: the local model did not answer the probe, so no version is written: {refused.Message}");

            return false;
        }

        if (!string.Equals(probe.Model, settings.Model, StringComparison.Ordinal) || probe.RuntimeName is not { } runtime || probe.RuntimeVersion is not { } version)
        {
            await working.Output.WriteLineAsync($"{Stage}: {PinRefused}: it was answered by {probe.Model ?? "no model"} on {probe.RuntimeName ?? "no runtime"}, so no version is written");

            return false;
        }

        var candidate = new OrderNewsPin(
            0, settings.Model, relative, sha, facts.Size, facts.Modified, runtime, version, OrderNewsQuestion.Version, OrderNewsQuestion.Hash, OrderNewsQuestion.BaseHash,
            ReadingSettings.Seed, OrderNewsQuestion.AnswerTokens, settings.ContextTokens, working.Started);

        await using var connection = await OpenAsync(cancellation);

        if (await NewestPinAsync(connection, cancellation) is { } newest && AsksAlike(candidate, newest))
        {
            await working.Output.WriteLineAsync(FormattableString.Invariant($"{Stage}: version {newest.Id} {PinUnchanged}, so no version is written"));

            return false;
        }

        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = InsertPin;
            insert.Parameters.AddWithValue("$model", candidate.Model);
            insert.Parameters.AddWithValue("$model_file", candidate.File);
            insert.Parameters.AddWithValue("$sha256", candidate.Sha256);
            insert.Parameters.AddWithValue("$size", candidate.Size);
            insert.Parameters.AddWithValue("$modified", candidate.Modified.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$runtime_name", candidate.RuntimeName);
            insert.Parameters.AddWithValue("$runtime_version", candidate.RuntimeVersion);
            insert.Parameters.AddWithValue("$question_version", candidate.QuestionVersion);
            insert.Parameters.AddWithValue("$question_sha256", candidate.QuestionSha256);
            insert.Parameters.AddWithValue("$base_sha256", candidate.BaseSha256);
            insert.Parameters.AddWithValue("$temperature", ReadingSettings.Temperature);
            insert.Parameters.AddWithValue("$seed", candidate.Seed);
            insert.Parameters.AddWithValue("$answer_tokens", candidate.AnswerTokens);
            insert.Parameters.AddWithValue("$context", candidate.Context);
            insert.Parameters.AddWithValue("$written_at", Instant(candidate.WrittenAt));
            insert.Parameters.AddWithValue("$run_id", working.RunId);

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
        }

        var written = (await NewestPinAsync(connection, cancellation))!;

        working.Model.Pin = written;
        working.Model.FileCheck = ReadingPins.WholeHash;

        await RecordAsync(
            working,
            "ok",
            new { said = FormattableString.Invariant($"The news question stored as version {written.Id}, with the local model and the settings it is asked with"), kind = "pin", pin = written.Id, fileCheck = working.Model.FileCheck, hashSeconds = working.Model.HashSeconds },
            cancellation);
        await working.Output.WriteLineAsync(FormattableString.Invariant($"{Stage}: version {written.Id} written for {candidate.Model}, its file {candidate.File} of {candidate.Size} bytes, question version {candidate.QuestionVersion}, seed {candidate.Seed}, an answer's budget of {candidate.AnswerTokens} tokens and a window of {candidate.Context}, answered on {candidate.RuntimeName} {candidate.RuntimeVersion}"));

        return true;
    }
}
