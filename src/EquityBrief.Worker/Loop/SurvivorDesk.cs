using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Components;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// The survivors' desk: an idea the one tester passed is written as a survivor with the line and the early years' cut points it
// is walked by, and admitted at once, registered through the registrar as its setup's variant where it can run there and has
// room, the variant that makes room retired first, or queued with why; and each night every queued survivor is walked to the
// night's setups its line keeps, its picks stored and drawn among no buys, and admitted again, so a slot that opens or a
// setup taught a part its line names registers it. It never registers, approves or retires a running revision.
// see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens
// see: A passed idea registers by itself as its setup's variant where it has room or a variant past its minimum makes room, and queues where none can go
public sealed partial class SurvivorDesk(IClock clock, string databaseFile, string dataRoot) : IComponent
{
    public const string Stage = "survivors";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Survivor, Touch.Read | Touch.Insert),
            new StoreTouch(Store.SurvivorState, Touch.Read | Touch.Insert),
            new StoreTouch(Store.SurvivorPick, Touch.Read | Touch.Insert),
            new StoreTouch(Store.SurvivorBookNight, Touch.Read | Touch.Insert),
            new StoreTouch(Store.LedgerReading, Touch.Read),
            new StoreTouch(Store.RecipeReading, Touch.Read),
            new StoreTouch(Store.Calendar, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.SetupNight, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: []);

    // The test a survivor's registration states, the one it passed.
    public const string Test = "the one tester: chosen on 2005 to 2018, judged from 2019 at the weekly bar";

    const string InsertSurvivor = @"
        INSERT INTO survivor (notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id)
        VALUES ($notebook_id, $index_code, $family, $line, $cuts, $passed_on, $entered_at, $run_id) RETURNING id;";

    const string InsertState = @"
        INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id)
        VALUES ($survivor_id, $at, $state, $candidate, $why, $run_id);";

    const string Queue = @"
        SELECT s.id, s.index_code, s.family, s.line, s.cuts, s.passed_on
        FROM survivor s
        WHERE (SELECT t.state FROM survivor_state t WHERE t.survivor_id = s.id ORDER BY t.at DESC, t.rowid DESC LIMIT 1) = 'queued'
        ORDER BY s.passed_on, s.id;";

    const string InsertPick = @"
        INSERT INTO survivor_pick (survivor_id, session_date, ticker, last_close, typical_move, run_id)
        SELECT $survivor_id, $session, $ticker, b.close, i.value, $run_id
        FROM bar b JOIN indicator i ON i.ticker = b.ticker AND i.session_date = b.session_date AND i.name = 'atr14'
        WHERE b.ticker = $ticker AND b.session_date = $session
          AND NOT EXISTS (SELECT 1 FROM survivor_pick p WHERE p.survivor_id = $survivor_id AND p.session_date = $session AND p.ticker = $ticker);";

    const string InsertBookNight = @"
        INSERT INTO survivor_book_night (survivor_id, session_date, worth, benchmark, invested, reshuffled, leaders, run_id)
        VALUES ($survivor_id, $session, $worth, $benchmark, $invested, $reshuffled, $leaders, $run_id);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, 0, '0', $detail);";

    // The name a survivor registers under: its setup's and its own number, never a running revision's.
    public static string NameOf(string family, int survivor) =>
        string.Create(CultureInfo.InvariantCulture, $"the {family} survivor {survivor}");

    // The survivor a registered name is, none for a name no survivor registered under.
    public static long? SurvivorOf(string candidate, string family) =>
        candidate.StartsWith($"the {family} survivor ", StringComparison.Ordinal) && long.TryParse(candidate[$"the {family} survivor ".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;

    // A survivor written and admitted: its row, then registered, registered in the place of the variant it retires, or
    // queued. A registration the registrar refuses is queued with the registrar's reason.
    public async Task<SurvivorAdmission> AdmitAsync(long notebookId, IdeaLine line, IReadOnlyDictionary<string, double[]> cuts, DateOnly passedOn, string runId, CancellationToken cancellation = default)
    {
        var id = await InsertAsync(notebookId, line.Index, line.Family, line.Canonical, cuts, passedOn, runId, cancellation);

        return await DecideAsync(id, line, cuts, passedOn, runId, cancellation);
    }

    async Task<long> InsertAsync(long notebookId, string index, string family, string line, IReadOnlyDictionary<string, double[]> cuts, DateOnly passedOn, string runId, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = InsertSurvivor;
        command.Parameters.AddWithValue("$notebook_id", notebookId);
        command.Parameters.AddWithValue("$index_code", index);
        command.Parameters.AddWithValue("$family", family);
        command.Parameters.AddWithValue("$line", line);
        command.Parameters.AddWithValue("$cuts", JsonSerializer.Serialize(cuts));
        command.Parameters.AddWithValue("$passed_on", Text(passedOn));
        command.Parameters.AddWithValue("$entered_at", Stamp(clock.UtcNow));
        command.Parameters.AddWithValue("$run_id", runId);

        return (long)(await command.ExecuteScalarAsync(cancellation))!;
    }

    const string SetupNights = "SELECT DISTINCT session_date FROM setup_night WHERE session_date > $after ORDER BY session_date;";

    const string NewestSetups = "SELECT MAX(session_date) FROM setup_night;";

    const string LastWalked = $"SELECT MAX(started_at) FROM run_log WHERE stage = '{Stage}' AND outcome = 'ok';";

    // Each queued survivor walked to the newest night's setups its line keeps, the night the ledger has just written, after
    // every night past the step's last finished row that it did not walk, so a night the step was stopped on is not lost, and
    // admitted again; the step's row says how many were walked, picked and registered, and is written on a night with none.
    public async Task<string> NightAsync(string runId, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var (words, rows) = await WalkTheQueueAsync(runId, cancellation);
        var (books, nights, registered) = await WalkTheBooksAsync(runId, cancellation);

        (words, rows) = (words + BookWords(books, nights, registered), rows + nights + registered);

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = AppendRun;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$stage", Stage);
            command.Parameters.AddWithValue("$started_at", Stamp(started));
            command.Parameters.AddWithValue("$ended_at", Stamp(clock.UtcNow));
            command.Parameters.AddWithValue("$rows", rows);
            command.Parameters.AddWithValue("$detail", words);
            await command.ExecuteNonQueryAsync(cancellation);
        }

        return words;
    }

    async Task<(string Words, int Rows)> WalkTheQueueAsync(string runId, CancellationToken cancellation)
    {
        var queued = new List<(long Id, IdeaLine Line, IReadOnlyDictionary<string, double[]> Cuts, DateOnly Passed)>();
        DateOnly night;
        IReadOnlyList<DateOnly> missed;

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await using (var newest = connection.CreateCommand())
            {
                newest.CommandText = NewestSetups;

                if (await newest.ExecuteScalarAsync(cancellation) is not string stored)
                {
                    return ("no night's setups are stored, so no survivor was walked", 0);
                }

                night = Day(stored);
            }

            missed = await MissedAsync(connection, night, cancellation);

            await using var command = connection.CreateCommand();

            command.CommandText = Queue;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (IdeaGrammar.Parse(reader.GetString(3)).Line is { } line && !Core.Candidates.StoppedStrategies.Is(line.Family))
                {
                    queued.Add((reader.GetInt64(0), line, JsonSerializer.Deserialize<Dictionary<string, double[]>>(reader.GetString(4))!, Day(reader.GetString(5))));
                }
            }
        }

        if (queued.Count == 0)
        {
            return ("no survivor queued", 0);
        }

        var (picked, registered) = (0, 0);

        // Each admitted again against the register and its setup's slots as they stand past the newest night, so a slot that
        // opened after the night it passed registers it.
        foreach (var (id, line, cuts, passed) in queued)
        {
            foreach (var session in missed.Where(session => session > passed).Append(night))
            {
                picked += await WalkAsync(id, line, cuts, session, runId, cancellation);
            }

            if ((await DecideAsync(id, line, cuts, night, runId, cancellation)).Outcome == Survivors.Registered)
            {
                registered++;
            }
        }

        return (FormattableString.Invariant($"{queued.Count} survivor(s) queued walked, {picked} pick(s) stored among no buys, {registered} registered"), picked + registered);
    }

    // The nights the ledger wrote past the session the step last finished on and before the newest, oldest first: none where
    // the last night's step finished, and none where the step has never finished.
    // see: No step after the night's close carries the night's deadline, and a queued survivor is walked to every night its step missed
    async Task<IReadOnlyList<DateOnly>> MissedAsync(SqliteConnection connection, DateOnly newest, CancellationToken cancellation)
    {
        await using var last = connection.CreateCommand();

        last.CommandText = LastWalked;

        if (await last.ExecuteScalarAsync(cancellation) is not string at)
        {
            return [];
        }

        // Half a day back, so a step that began past midnight is read as the evening's it belongs to.
        var walked = clock.SessionDateAt(DateTimeOffset.Parse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal) - TimeSpan.FromHours(12));
        var nights = new List<DateOnly>();

        await using var command = connection.CreateCommand();

        command.CommandText = SetupNights;
        command.Parameters.AddWithValue("$after", Text(walked));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (Day(reader.GetString(0)) is var session && session < newest)
            {
                nights.Add(session);
            }
        }

        return nights;
    }

    // A queued survivor's picks on a night: the setups of its family on its index that night, those its live setting passed
    // where its line reads them, kept by its line's conditions at its cut points and its cap, each stored with the night's
    // close and typical move.
    async Task<int> WalkAsync(long id, IdeaLine line, IReadOnlyDictionary<string, double[]> cuts, DateOnly night, string runId, CancellationToken cancellation)
    {
        var readings = IdeaTestRun.ReadingsOf(line);
        var setups = new List<IdeaSetup>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        if (line.Before is not null)
        {
            setups = await PremiumAsync(connection, line, night, cancellation);
        }
        else
        {
            await using var command = connection.CreateCommand();

            command.CommandText = $"SELECT ticker, entry, stop{string.Concat(readings.Select(reading => ", " + IdeaTestRun.ColumnOf(reading, "setup")))} FROM setup WHERE index_code = $index AND family = $family AND session_date = $session{IdeaTestRun.KeptSql(line)} ORDER BY ticker;";
            command.Parameters.AddWithValue("$index", line.Index);
            command.Parameters.AddWithValue("$family", line.Family);
            command.Parameters.AddWithValue("$session", Text(night));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var values = new Dictionary<string, double>(StringComparer.Ordinal);

                for (var at = 0; at < readings.Count; at++)
                {
                    if (!reader.IsDBNull(3 + at))
                    {
                        values[readings[at]] = reader.GetDouble(3 + at);
                    }
                }

                if (line.Filter is not null)
                {
                    IdeaFilter.AddStopMoves(values, Statistic.FromPrice(Money.FromStorage(reader.GetString(1))), Statistic.FromPrice(Money.FromStorage(reader.GetString(2))));
                }

                setups.Add(new IdeaSetup(reader.GetString(0), night, values));
            }
        }

        var written = 0;

        foreach (var setup in IdeaTester.Selected(line, setups, cuts))
        {
            await using var command = connection.CreateCommand();

            command.CommandText = InsertPick;
            command.Parameters.AddWithValue("$survivor_id", id);
            command.Parameters.AddWithValue("$session", Text(night));
            command.Parameters.AddWithValue("$ticker", setup.Ticker);
            command.Parameters.AddWithValue("$run_id", runId);
            written += await command.ExecuteNonQueryAsync(cancellation);
        }

        return written;
    }

    async Task<SurvivorAdmission> DecideAsync(long id, IdeaLine line, IReadOnlyDictionary<string, double[]> cuts, DateOnly night, string runId, CancellationToken cancellation)
    {
        var admission = Survivors.CannotRunYet(line) is { } why
            ? new SurvivorAdmission(Survivors.Queued, null, char.ToUpperInvariant(why[0]) + why[1..] + ".")
            : await SlotsAsync(line.Index, line.Family, night) is { } slots ? Survivors.Admit(line, slots) : new SurvivorAdmission(Survivors.Queued, null, NoRunning);

        if (admission.Outcome == Survivors.Registered)
        {
            admission = await RegisterAsync(id, line, cuts, admission, night, runId, cancellation);
        }

        await StateAsync(id, admission.Outcome, admission.Outcome == Survivors.Registered ? NameOf(line.Family, (int)id) : null, admission.Why, runId, cancellation);

        return admission;
    }

    const string NoRunning = "Its setup holds no running revision on its index.";

    // A setup's slots on an index as the case page reads them past a night: its running revision and each variant with its
    // nights and its result per $1 risked over the nights it shares with the running revision; none where it runs none. A
    // variant the register holds that the night's accounts do not yet draw, registered since, holds a slot too, having run no
    // night, so the room is the register's and never more than the registrar allows. A replaced version running on beside the
    // new one is drawn as no variant, so it holds a slot the same way and never makes room.
    async Task<IReadOnlyList<SurvivorSlot>?> SlotsAsync(string index, string family, DateOnly night)
    {
        // see: Each strategy runs on paper without the news check beside its account
        var reads = new PaperReads(databaseFile) { WithoutTheNewsCheck = true };
        var name = OwnStepCandidate.NameOf(index);
        var worked = await PaperWork.WorkAsync(reads, index, name, index == PaperFiguresRun.Indices[0], night, PaperFiguresRun.SettingsOf(dataRoot));
        var row = PromotionCases.Rows(index, name, worked.Sources, worked.Views, worked.Sessions, [], night).FirstOrDefault(one => one.Family == family);

        if (row is null)
        {
            return null;
        }

        var slots = Survivors.SlotsOf(row);
        var (_, variants) = await StandingAsync(index, family, night);
        var drawn = slots.Select(slot => slot.Name).ToHashSet(StringComparer.Ordinal);

        return [.. slots, .. variants.Select(variant => RuleRegister.Slug(variant.Candidate)).Where(slug => !drawn.Contains(slug)).Select(slug => new SurvivorSlot(slug, false, 0, null))];
    }

    async Task<SurvivorAdmission> RegisterAsync(long id, IdeaLine line, IReadOnlyDictionary<string, double[]> cuts, SurvivorAdmission admission, DateOnly night, string runId, CancellationToken cancellation)
    {
        var registrar = new CandidateRegistrar(clock, databaseFile);
        var (live, variants) = await StandingAsync(line.Index, line.Family, night);

        if (live is null)
        {
            return new SurvivorAdmission(Survivors.Queued, null, NoRunning);
        }

        if (await MakeRoomAsync(id, admission, live, variants, registrar, runId, cancellation) is { } refused)
        {
            return refused;
        }

        var candidate = NameOf(line.Family, (int)id);

        if (Survivors.TouchesRunning(candidate, live.Candidate))
        {
            return new SurvivorAdmission(Survivors.Queued, null, "A survivor never registers as a running revision.");
        }

        var outcome = await registrar.RegisterAsync(candidate, line.Words, Test, live.Evaluator, Survivors.Parameters(line, CandidateEvaluator.Read(live.Parameters), cuts), runId, cancellation);

        return outcome.Id is null
            ? new SurvivorAdmission(Survivors.Queued, null, "The registrar refused it: " + outcome.Detail)
            : admission;
    }

    // A family's rules standing on an index as the registrar reads them now, which a night's step writes after the night's own
    // day has ended, a registration of this instant among them: its running revision and its variants.
    async Task<(CandidateRow? Live, CandidateRow[] Variants)> StandingAsync(string index, string family, DateOnly night)
    {
        var register = await new PaperReads(databaseFile).RegisteredCandidatesAsync();
        var now = clock.UtcNow.AddSeconds(1);

        return RuleRegister.LiveAndVariants(RuleRegister.Standing(family, index == PaperFiguresRun.Indices[0], OwnStepCandidate.NameOf(index), register, night, now > RuleRegister.PastTheNight(night) ? now : null));
    }

    // The variant an admission names retired to make room, none where it names none; why the survivor queues where the
    // variant no longer stands, is the running revision or the registrar refuses its retirement. A survivor retired to make
    // room, a rule's or a book's, keeps its record and its place in the notebook, and its own row says so.
    async Task<SurvivorAdmission?> MakeRoomAsync(long id, SurvivorAdmission admission, CandidateRow live, CandidateRow[] variants, CandidateRegistrar registrar, string runId, CancellationToken cancellation)
    {
        if (admission.Retires is not { } key)
        {
            return null;
        }

        if (variants.FirstOrDefault(row => RuleRegister.Slug(row.Candidate) == key) is not { } retiring || Survivors.TouchesRunning(retiring.Candidate, live.Candidate))
        {
            return new SurvivorAdmission(Survivors.Queued, null, "The variant that would make room is no longer standing, or is the running revision.");
        }

        var retired = await registrar.RetireAsync(retiring.Candidate, FormattableString.Invariant($"retired to make room for survivor {id}: {admission.Why}"), runId, cancellation);

        if (retired.Id is null)
        {
            return new SurvivorAdmission(Survivors.Queued, null, "The registrar refused the retirement: " + retired.Detail);
        }

        if (FormerOf(retiring.Candidate) is { } former)
        {
            await StateAsync(former, Survivors.Retired, retiring.Candidate, FormattableString.Invariant($"Retired to make room for survivor {id}."), runId, cancellation);
        }

        return null;
    }

    // The survivor a registered name is, of any setup or a book, none for a name no survivor registered under.
    static long? FormerOf(string candidate) =>
        candidate.StartsWith("the ", StringComparison.Ordinal) && candidate.IndexOf(" survivor ", StringComparison.Ordinal) is var at and > 4
            ? SurvivorOf(candidate, candidate[4..at])
            : null;

    // A queued survivor retired by hand on the operator's word, with why: its retired state written and nothing else, so its
    // picks and its place in the notebook stay and no night walks it again. A survivor not queued is refused, a registered one
    // being retired through its variant's own retirement.
    // see: A queued survivor is retired by hand on the operator's word with why, its picks kept and no night walking it again
    public async Task<int> RetireQueuedAsync(long id, string why, TextWriter output, CancellationToken cancellation = default)
    {
        if (why.Trim().Length == 0)
        {
            await output.WriteLineAsync("survivor-retire: give '--why <words>', which the Improvement loop page draws beside it.");

            return 1;
        }

        string? state;

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var latest = connection.CreateCommand();

            latest.CommandText = Latest;
            latest.Parameters.AddWithValue("$survivor_id", id);

            await using var reader = await latest.ExecuteReaderAsync(cancellation);

            state = await reader.ReadAsync(cancellation) ? reader.GetString(0) : null;
        }

        if (state != Survivors.Queued)
        {
            await output.WriteLineAsync(state is null
                ? FormattableString.Invariant($"survivor-retire: no survivor {id} is stored, so nothing was written.")
                : FormattableString.Invariant($"survivor-retire: survivor {id} is {state}, not queued, so nothing was written; a registered one is retired as its variant."));

            return 1;
        }

        await StateAsync(id, Survivors.Retired, null, why.Trim(), FormattableString.Invariant($"survivor-retire-{clock.UtcNow.UtcDateTime:yyyyMMddTHHmmssZ}"), cancellation);
        await output.WriteLineAsync(FormattableString.Invariant($"survivor-retire: survivor {id} retired, its picks kept and no night walking it again: {why.Trim()}"));

        return 0;
    }

    const string Latest = "SELECT state, why FROM survivor_state WHERE survivor_id = $survivor_id ORDER BY at DESC, rowid DESC LIMIT 1;";

    // A state is written where it differs from the survivor's last, so a survivor queued for the same reason night after
    // night holds one row for it.
    async Task StateAsync(long id, string state, string? candidate, string why, string runId, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using (var latest = connection.CreateCommand())
        {
            latest.CommandText = Latest;
            latest.Parameters.AddWithValue("$survivor_id", id);

            await using var reader = await latest.ExecuteReaderAsync(cancellation);

            if (await reader.ReadAsync(cancellation) && reader.GetString(0) == state && reader.GetString(1) == why)
            {
                return;
            }
        }

        await using var command = connection.CreateCommand();

        command.CommandText = InsertState;
        command.Parameters.AddWithValue("$survivor_id", id);
        command.Parameters.AddWithValue("$at", Stamp(clock.UtcNow));
        command.Parameters.AddWithValue("$state", state);
        command.Parameters.AddWithValue("$candidate", (object?)candidate ?? DBNull.Value);
        command.Parameters.AddWithValue("$why", why);
        command.Parameters.AddWithValue("$run_id", runId);
        await command.ExecuteNonQueryAsync(cancellation);
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
