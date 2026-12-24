using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Paper;
using EquityBrief.Worker.Research;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Local;

// The story writer. A step of the local run's late slot after its releases and the cases' words, and a verb by hand: it puts to
// the local model the numbered facts code worked of each finished trade no account was asked for yet, the newest sale first, one
// trade at a time under the local lock, after the newest pin's check of the model and its file. An answer whose every sentence
// holds to the facts it names is stored as the trade's account; one that does not is asked again naming each thing refused, and
// after its last retry the trade is stored as not written with its cause. A trade is asked once and its row never changes, but one
// told from facts that named the day of its buy as its largest day is asked once more, the second account beside the first, as are
// the two the operator had written again. It asks nothing past the slot's last instant, nor while a night holds its lock or is about
// to start, and what is left waits for the next slot. Each row is written as it is answered, with the drain's lock held.
// see: A finished trade's account is written by the local model from figures code supplies
// see: An account whose facts named the day of the buy as the largest day is written once more and stands beside the first
// see: An account naming another stock or giving another reason than its page is refused
// see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers
public sealed class TradeStoryWriter(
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
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.TradeStory, Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.LocalModel]);

    public const string Verb = "trade-stories";

    public const string CheckFlag = "--check";

    public const string Kind = "trade stories";

    public const string Written = "written";
    public const string NotWritten = "not-written";

    const string Named = "SELECT DISTINCT name FROM membership WHERE name IS NOT NULL;";

    const string InsertStory = @"
        INSERT INTO trade_story (index_code, who, ticker, listed, telling, bought_on, sold_on, facts, outcome, cause, words, answer, tries, pin, version, model, seconds, written_at, run_id)
        VALUES ($index_code, $who, $ticker, $listed, $telling, $bought_on, $sold_on, $facts, $outcome, $cause, $words, $answer, $tries, $pin, $version, $model, $seconds, $written_at, $run_id)
        ON CONFLICT (index_code, who, ticker, listed, telling) DO NOTHING;
    ";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows_written, $model_calls, 0, '0', $detail);
    ";

    // How long before the night's window the writer stops asking.
    static readonly TimeSpan BeforeTheNight = TimeSpan.FromMinutes(10);

    readonly Func<TimeSpan, CancellationToken, Task> wait = pause ?? ((span, token) => Task.Delay(span, token));

    // One finished trade told: its state, the facts handed, what it came to and the tries it took.
    sealed record Told(OrderStatus State, IReadOnlyList<string> Facts, TradeStoryWords? Words, string? Cause, string? Answer, int Tries, double Seconds);

    sealed class PinBroken(string message) : Exception(message);

    string? guarded;

    // Each finished trade no account was asked for yet, and each owed a second, the newest sale first.
    public async Task<IReadOnlyList<(DateOnly Night, OrderStatus State, int Telling)>> WaitingAsync(CancellationToken cancellation = default)
    {
        var reads = new PaperReads(databaseFile);
        var told = await reads.ToldAsync();

        return
        [
            .. (await FinishedAsync(reads, cancellation))
                .Where(one => !told.TryGetValue(one.Key, out var again) || again)
                .Select(one => (one.Value.Night, one.Value.State, Telling: told.ContainsKey(one.Key) ? 2 : 1))
                .OrderByDescending(one => one.State.On)
                .ThenBy(one => one.State.Index, StringComparer.Ordinal)
                .ThenBy(one => one.State.Who, StringComparer.Ordinal)
                .ThenBy(one => one.State.Ticker, StringComparer.Ordinal),
        ];
    }

    // Every finished trade of every account as the newest night recorded it, under the operator's settings and under the example
    // account's the read-only copy draws.
    async Task<IReadOnlyDictionary<(string Index, string Who, string Ticker, DateOnly Listed), (DateOnly Night, OrderStatus State)>> FinishedAsync(PaperReads reads, CancellationToken cancellation)
    {
        var finished = new Dictionary<(string, string, string, DateOnly), (DateOnly Night, OrderStatus State)>();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        foreach (var index in PaperFiguresRun.Indices)
        {
            foreach (var account in new[] { PaperFiguresRun.SettingsOf(dataRoot), AccountSettings.Example }.Distinct())
            {
                cancellation.ThrowIfCancellationRequested();

                if (await reads.StoredStatesAsync(index, today, account) is not { } held)
                {
                    continue;
                }

                foreach (var state in held.States.Where(one => one is { Kind: OrderStatus.Sold, On: not null, BoughtOn: not null }))
                {
                    finished.TryAdd((state.Index, state.Who, state.Ticker, state.Listed), (held.Night, state));
                }
            }
        }

        return finished;
    }

    // Every account already written, held by the two checks beside its figures to its trade's facts as they are worked today, and
    // each one refused printed with what for and whether its page draws it. A trade the newest night no longer holds is held to the
    // facts its account was written from. It asks the model nothing, writes nothing and takes no account off a page.
    // see: An account naming another stock or giving another reason than its page is refused
    public async Task<(int Read, int Refused)> CheckAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var reads = new PaperReads(databaseFile);
        var finished = await FinishedAsync(reads, cancellation);
        var (read, refused) = (0, 0);

        foreach (var account in await reads.StoriesAsync())
        {
            cancellation.ThrowIfCancellationRequested();

            if (account.Story.Words is not { } words)
            {
                continue;
            }

            read++;

            var facts = finished.TryGetValue((account.Index, account.Who, account.Ticker, account.Listed), out var trade) && await reads.ReplayAsync(trade.State) is { } replay
                ? TradeStoryFacts.Of(await reads.StorySourceAsync(replay, trade.Night))
                : account.Story.Facts;

            if (TradeStoryPrompt.AnotherStockOrReason(words, facts, account.Ticker) is not { Count: > 0 } faults)
            {
                continue;
            }

            refused++;

            await output.WriteLineAsync($"{refused}. {account.Ticker}, {account.Who}, picked {Day(account.Listed)}, account {account.Telling}, {(account.IsDrawn ? "drawn on its page" : "kept and not drawn")}");

            foreach (var (cause, said) in faults)
            {
                await output.WriteLineAsync($"   {cause}: {said}");
            }
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Verb} {CheckFlag}: {read} stored account(s) read and {refused} refused. Nothing was asked of the model and nothing was written."));

        return (read, refused);
    }

    public async Task<LocalRunOutcome> RunAsync(TextWriter output, DateTimeOffset? limit = null, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var runId = LocalRun.RunIdFor(started, Kind);

        bool Stops() => (limit is { } last && clock.UtcNow >= last) || NightLock.Holder(dataRoot) is not null || SweepRunner.InTheNightsWindow(clock.UtcNow, BeforeTheNight);

        await using var held = await LocalLocks.TakeAsync(dataRoot, limit, clock, wait, cancellation);

        if (held is null)
        {
            return await EndAsync(runId, started, LocalRun.Ended(Kind, LocalRun.LockHeld, "another local process held the local model's lock to the slot's last instant"), 0, output, cancellation);
        }

        var waiting = await WaitingAsync(cancellation);

        if (waiting.Count == 0)
        {
            await output.WriteLineAsync($"{Verb}: no finished trade is waiting for its account");

            return new LocalRunOutcome(Kind, LocalRun.NothingToRead, "no finished trade is waiting for its account", 0, 0, LocalRun.NoRefusals, null, null, null, null, null);
        }

        if (Stops())
        {
            return await EndAsync(runId, started, LocalRun.Ended(Kind, LocalRun.LimitReached, FormattableString.Invariant($"{waiting.Count} trade(s) wait for the next slot")), 0, output, cancellation);
        }

        var ready = await LocalRun.ReadyAsync(settings, databaseFile, started, null, cancellation);

        guarded = ready.Structured;

        if (ready.Refusal is { } refused)
        {
            return await EndAsync(runId, started, refused with { Kind = Kind }, 0, output, cancellation);
        }

        var pin = ready.Pin!;
        bool loaded;

        try
        {
            loaded = await feed.PrepareAsync(cancellation);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return await EndAsync(runId, started, LocalRun.Ended(Kind, gone.Outcome, gone.Message) with { Pin = pin, FileCheck = ready.Check, HashSeconds = ready.HashSeconds }, 0, output, cancellation);
        }

        var names = await NamesAsync(cancellation);
        var reads = new PaperReads(databaseFile);
        var seconds = new List<double>();
        var causes = new List<string>();
        var (written, asked, unheld) = (0, 0, 0);

        LocalRunOutcome Counted(string outcome, string? why) =>
            new(
                Kind,
                outcome,
                why,
                0,
                written,
                causes.GroupBy(one => one, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal),
                LocalRun.Median(seconds),
                seconds.Count == 0 ? null : seconds.Max(),
                pin,
                ready.Check,
                ready.HashSeconds);

        LocalRunOutcome ended;

        try
        {
            var stopped = false;

            foreach (var (night, state, telling) in waiting)
            {
                if (Stops())
                {
                    stopped = true;

                    break;
                }

                // A trade whose sessions the store no longer holds has nothing to be told from, and is left without a row.
                if (await reads.ReplayAsync(state) is not { } replay)
                {
                    unheld++;

                    continue;
                }

                var told = await AskAsync(pin, state, TradeStoryFacts.Of(await reads.StorySourceAsync(replay, night)), names, cancellation);

                await InsertAsync(runId, pin, told, telling, cancellation);
                asked++;
                seconds.Add(told.Seconds);

                if (told.Cause is { } cause)
                {
                    causes.Add(cause);
                }
                else
                {
                    written++;
                }
            }

            ended = stopped
                ? Counted(LocalRun.LimitReached, FormattableString.Invariant($"{waiting.Count - asked - unheld} trade(s) wait for the next slot"))
                : Counted(LocalRun.Finished, unheld == 0 ? null : FormattableString.Invariant($"{unheld} trade(s) whose prices the store no longer holds were left without an account"));
        }
        catch (PinBroken broken)
        {
            ended = Counted(LocalRun.PinRefused, broken.Message);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            return await EndAsync(runId, started, Counted(gone.Outcome, gone.Message), asked, output, cancellation);
        }

        await feed.ReleaseAsync(loaded, cancellation);

        return await EndAsync(runId, started, ended, asked, output, cancellation);
    }

    // Every company the indices hold, none of which an account may name but its own.
    async Task<IReadOnlyCollection<string>> NamesAsync(CancellationToken cancellation)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        await using var command = connection.CreateCommand();

        command.CommandText = Named;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    // One trade asked under the pin: its facts, and after an answer refused its facts again with each thing refused, up to the
    // retries; an answer the runtime refuses is kept refused at once, and one neither the pin's model nor its runtime gave ends the run.
    async Task<Told> AskAsync(ReadingPin pin, OrderStatus state, IReadOnlyList<string> facts, IReadOnlyCollection<string> names, CancellationToken cancellation)
    {
        IReadOnlyList<string>? refused = null;
        var seconds = 0.0;

        for (var tries = 1; ; tries++)
        {
            ReadingReply reply;

            try
            {
                reply = await feed.AskAsync(new ReadingRequest(pin.Model, TradeStoryPrompt.Instruction, TradeStoryPrompt.For(facts, refused), pin.Seed, TradeStoryPrompt.AnswerTokens, TradeStoryPrompt.Schema()), cancellation);
            }
            catch (ReadingRefused gone)
            {
                return new Told(state, facts, null, gone.Cause, null, tries, seconds);
            }

            seconds += reply.Seconds;

            if (ReadingPins.AnswerDiffers(pin, reply.Model) is { } part)
            {
                throw new PinBroken($"an answer came from {part} the pin does not name: {reply.Model ?? "no model"} on {reply.RuntimeName ?? "no runtime"} {reply.RuntimeVersion}");
            }

            var read = TradeStoryPrompt.Read(reply.Content, reply.FinishReason, facts, state.Ticker, names);

            if (read.Cause is null || tries > TradeStoryPrompt.Retries)
            {
                return new Told(state, facts, read.Words, read.Cause, reply.Content, tries, seconds);
            }

            refused = read.Refused;
        }
    }

    async Task InsertAsync(string runId, ReadingPin pin, Told told, int telling, CancellationToken cancellation)
    {
        using (await DrainLock.AcquireAsync(dataRoot, () => wait(LocalRun.Poll, cancellation), cancellation))
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));

            await connection.OpenAsync(cancellation);

            await using var insert = connection.CreateCommand();

            insert.CommandText = InsertStory;
            insert.Parameters.AddWithValue("$index_code", told.State.Index);
            insert.Parameters.AddWithValue("$who", told.State.Who);
            insert.Parameters.AddWithValue("$ticker", told.State.Ticker);
            insert.Parameters.AddWithValue("$listed", Day(told.State.Listed));
            insert.Parameters.AddWithValue("$telling", telling);
            insert.Parameters.AddWithValue("$bought_on", Day(told.State.BoughtOn!.Value));
            insert.Parameters.AddWithValue("$sold_on", Day(told.State.On!.Value));
            insert.Parameters.AddWithValue("$facts", JsonSerializer.Serialize(told.Facts));
            insert.Parameters.AddWithValue("$outcome", told.Words is null ? NotWritten : Written);
            insert.Parameters.AddWithValue("$cause", (object?)told.Cause ?? DBNull.Value);
            insert.Parameters.AddWithValue("$words", told.Words is { } words ? JsonSerializer.Serialize(words) : DBNull.Value);
            insert.Parameters.AddWithValue("$answer", (object?)told.Answer ?? DBNull.Value);
            insert.Parameters.AddWithValue("$tries", told.Tries);
            insert.Parameters.AddWithValue("$pin", pin.Id);
            insert.Parameters.AddWithValue("$version", TradeStoryPrompt.Version);
            insert.Parameters.AddWithValue("$model", pin.Model);
            insert.Parameters.AddWithValue("$seconds", told.Seconds);
            insert.Parameters.AddWithValue("$written_at", Instant(clock.UtcNow));
            insert.Parameters.AddWithValue("$run_id", runId);

            await insert.ExecuteNonQueryAsync(cancellation);
        }
    }

    // The run's row, written with the drain's lock held, and its line on the output.
    async Task<LocalRunOutcome> EndAsync(string runId, DateTimeOffset started, LocalRunOutcome outcome, int asked, TextWriter output, CancellationToken cancellation)
    {
        outcome = outcome with { Structured = outcome.Structured ?? guarded };

        using (await DrainLock.AcquireAsync(dataRoot, () => wait(LocalRun.Poll, cancellation), cancellation))
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));

            await connection.OpenAsync(cancellation);

            await using var command = connection.CreateCommand();

            command.CommandText = AppendRun;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$stage", LocalRun.Stage);
            command.Parameters.AddWithValue("$started_at", Instant(started));
            command.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
            command.Parameters.AddWithValue("$outcome", outcome.Outcome);
            command.Parameters.AddWithValue("$rows_written", asked);
            command.Parameters.AddWithValue("$model_calls", feed.Requests);
            command.Parameters.AddWithValue("$detail", LocalRun.Detail(outcome));

            await command.ExecuteNonQueryAsync(cancellation);
        }

        await output.WriteLineAsync($"{Verb}: {outcome.Kind} came to {outcome.Outcome}" + (outcome.Why is { } why ? ": " + why : string.Empty) + FormattableString.Invariant($"; {outcome.Read} account(s) written and {outcome.Refused.Values.Sum()} that could not be"));

        return outcome;
    }

    static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
