using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Components;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Returns;
using EquityBrief.Core.Shortlist;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Candidates;

public sealed record RegistrationOutcome(string Outcome, long? Id, string Detail);

// The candidate registrar. The one door into the candidate register, and the
// only component SCHEMA gives an insert on it.
//
// It offers a registration and a retirement and nothing else. There is no update
// and no delete here because there is no update and no delete anywhere: a
// correction is a new row naming what it retires, which is the same convention
// the decision record uses for a superseded entry. A caller asking to change a
// candidate that stands registered is asking for an edit, and that is refused
// here with the attempt on the run log, so the refusal is a thing a person can
// read the morning it happens rather than an absence they have to notice.
//
// The store refuses the same write one layer down, through the triggers the
// migrations create. Both layers rather than either: the triggers hold for
// anything that reaches the file without coming through here, and this holds for
// the caller that came through the front door and gets told why.
// see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
public sealed class CandidateRegistrar : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.CandidateRegister, Touch.Read | Touch.Insert),
            new StoreTouch(Store.FilterVersion, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.WaitingVariant, Touch.Read | Touch.Insert),
            new StoreTouch(Store.IndexRuleTrade, Touch.Read | Touch.Insert),
            new StoreTouch(Store.TradeFill, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RuleNight, Touch.Read | Touch.Insert),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Stage = "candidate-register";

    // From 20.4 why a registration naming a reading version is refused against the store, or none: the version's history
    // read must be complete, since the night reads that version's readings alone and a version still being read holds
    // none for the releases it has not reached.
    static async Task<string?> VersionRefusalAsync(SqliteConnection connection, SqliteTransaction transaction, string candidate, IReadOnlyDictionary<string, double> parameters, CancellationToken cancellation)
    {
        if (!parameters.TryGetValue(ReleaseTone.VersionParameter, out var stated))
        {
            return null;
        }

        var complete = await ReleaseReadings.CompleteVersionsAsync(connection, transaction, cancellation);

        return complete.Contains((long)stated)
            ? null
            : FormattableString.Invariant($"'{candidate}' reads reading version {stated}, whose history read is not complete, so the night would read no release of the history under it; the versions complete are {(complete.Count == 0 ? "none" : string.Join(", ", complete))}.");
    }

    public const string Registered = "registered";

    public const string Retired = "retired";

    public const string Refused = "refused";

    const string ReadRegister = @"
        SELECT id, candidate, rule, test, evaluator, parameters, evaluator_version,
               event, retires, registered_at, evidence
        FROM candidate_register
        ORDER BY id;
    ";

    const string Append = @"
        INSERT INTO candidate_register (
            id, candidate, rule, test, evaluator, parameters, evaluator_version,
            event, retires, registered_at, evidence)
        VALUES (
            $id, $candidate, $rule, $test, $evaluator, $parameters, $evaluator_version,
            $event, $retires, $registered_at, $evidence);
    ";

    const string AppendRun = @"
        INSERT INTO run_log (
            run_id, stage, started_at, ended_at, outcome,
            rows_written, model_calls, network_requests, spend, detail)
        VALUES (
            $run_id, $stage, $started_at, $ended_at, $outcome,
            $rows_written, 0, 0, '0', $detail);
    ";

    readonly IClock clock;
    readonly string databaseFile;

    public CandidateRegistrar(IClock clock, string databaseFile)
    {
        this.clock = clock;
        this.databaseFile = databaseFile;
    }

    public async Task<RegistrationOutcome> RegisterAsync(
        string candidate,
        string rule,
        string test,
        string evaluator,
        IReadOnlyDictionary<string, double> parameters,
        string runId,
        CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        // From 21.4 a dip rule's sell dial is stored under its name, a registration in the form from before naming it exit
        // read as the same setting.
        parameters = Renamed(evaluator, parameters);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        // The row and its run log row are one write, so a row that cannot be recorded
        // leaves no register row behind it; a refusal is recorded once the write is let go.
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var rows = await RowsAsync(connection, cancellation);

        if ((Unstated(rule, test) ?? Refusal(rows, candidate, evaluator, parameters, startedAt) ?? BookWordsRefusal(rule, evaluator, parameters) ?? await VersionRefusalAsync(connection, transaction, candidate, parameters, cancellation)) is { } refusal)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, refusal, cancellation);

            return new RegistrationOutcome(Refused, null, refusal);
        }

        var carried = CandidateEvaluators.Find(evaluator)!;

        var id = await AppendAsync(
            connection,
            rows,
            candidate,
            rule,
            test,
            evaluator,
            CandidateEvaluator.Write(parameters),
            carried.Version,
            Registered,
            retires: null,
            startedAt,
            evidence: null,
            cancellation);

        var detail =
            $"registered '{candidate}' as {id} on {evaluator} at {carried.Version}, " +
            FormattableString.Invariant($"family of {CandidateFamily.In(CandidateFamily.Standing(rows, startedAt), CandidateFamily.SetupFamilyOf(evaluator)).Count + 1} of {CandidateFamily.Maximum}");

        await RecordAsync(connection, runId, startedAt, Registered, 1, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, id, detail);
    }

    // Several candidates registered at one instant, in one transaction, or none of them.
    //
    // At one instant because a candidate's level is divided across the candidates the first night
    // evaluated it also evaluated: registered one at a time, the first would be evaluated on a
    // night the others did not exist for and would be tested at the whole level rather than its
    // share. All or none for the same reason: a set half written leaves the level of the ones that
    // landed divided by a family that never stood.
    // see: The three candidates are registered at one instant
    // see: Each setup family's correction for luck counts its own rules alone, at most nine a family
    public async Task<RegistrationOutcome> RegisterTogetherAsync(
        IReadOnlyList<Registration> registrations,
        string runId,
        CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var rows = await RowsAsync(connection, cancellation);

        if (registrations.Count == 0)
        {
            await transaction.RollbackAsync(cancellation);

            const string nothing = "a registration of nothing is not a registration.";

            await RecordAsync(connection, runId, startedAt, Refused, 0, nothing, cancellation);

            return new RegistrationOutcome(Refused, null, nothing);
        }

        // Each is judged against the register as it stands plus the ones already taken in this
        // command, so a set naming one candidate twice, or one more than the family admits, is
        // refused here rather than written and counted afterwards.
        var taken = rows.ToList();

        foreach (var one in registrations)
        {
            if ((Unstated(one.Rule, one.Test) ?? Refusal(taken, one.Candidate, one.Evaluator, one.Parameters, startedAt) ?? await VersionRefusalAsync(connection, transaction, one.Candidate, one.Parameters, cancellation)) is { } refusal)
            {
                await transaction.RollbackAsync(cancellation);

                var said = $"'{one.Candidate}' was refused, so none of the {registrations.Count} was registered: {refusal}";

                await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

                return new RegistrationOutcome(Refused, null, said);
            }

            taken.Add(new RegisterRow(
                taken.Count == 0 ? 1 : taken.Max(row => row.Id) + 1,
                one.Candidate,
                one.Rule,
                one.Test,
                one.Evaluator,
                CandidateEvaluator.Write(one.Parameters),
                CandidateEvaluators.Find(one.Evaluator)!.Version,
                Registered,
                null,
                startedAt,
                null));
        }

        var written = new List<string>();
        var appended = rows;

        foreach (var one in registrations)
        {
            var carried = CandidateEvaluators.Find(one.Evaluator)!;

            var id = await AppendAsync(
                connection,
                appended,
                one.Candidate,
                one.Rule,
                one.Test,
                one.Evaluator,
                CandidateEvaluator.Write(one.Parameters),
                carried.Version,
                Registered,
                retires: null,
                startedAt,
                evidence: null,
                cancellation);

            appended = [.. appended, taken.Single(row => row.Id == id)];
            written.Add($"'{one.Candidate}' as {id} on {one.Evaluator} at {carried.Version}");
        }

        var detail = FormattableString.Invariant(
            $"registered {written.Count} at one instant, family of {CandidateFamily.In(CandidateFamily.Standing(appended, startedAt), CandidateFamily.SetupFamilyOf(registrations[0].Evaluator)).Count} of {CandidateFamily.Maximum}: ")
            + string.Join("; ", written);

        await RecordAsync(connection, runId, startedAt, Registered, written.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    const string OpenVersion = "SELECT version, settings FROM filter_version WHERE closed_at IS NULL ORDER BY opened_at DESC LIMIT 1;";

    // The swing family's registration: phase 10's three retired, each on the words saying no result of it
    // was read, and the six registered, the live filter at the open filter version's settings, all at one
    // instant or none. Refused whole where no version is open, since the live filter's candidate states
    // the settings the list runs on, or where any one row would be refused.
    // see: The three phase 10 candidates are retired when the swing family registers, and each retirement says no result of theirs was read
    // see: The swing filter's trade gate reads section 10's plan for the swing trade, and the plan at the nearest bands is the variant in the reward to risk variant's place
    public async Task<RegistrationOutcome> RegisterTheFamilyAsync(string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        (string Version, FilterSettings Settings)? open = null;

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = OpenVersion;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            if (await reader.ReadAsync(cancellation))
            {
                open = (reader.GetString(0), FilterSettings.Read(reader.GetString(1)));
            }
        }

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        if (open is not { } held)
        {
            return await RefuseAsync(
                FormattableString.Invariant($"no filter version is open, so the live filter's candidate has no settings to state, and none of the {TheSwingFamily.RowsAtOnce} rows was written. ") +
                "Open the first version with the shape command, then register the family.");
        }

        var rows = await RowsAsync(connection, cancellation);
        var taken = rows.ToList();

        foreach (var retire in TheSwingFamily.Retires)
        {
            if (RetirementRefusal(taken, retire, TheSwingFamily.Evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync(FormattableString.Invariant($"'{retire}' was refused, so none of the {TheSwingFamily.RowsAtOnce} rows was written: {refusal}"));
            }

            var standing = taken.Last(row => row.Event == CandidateFamily.Registered && string.Equals(row.Candidate, retire, StringComparison.Ordinal));

            taken.Add(standing with { Id = taken.Max(row => row.Id) + 1, Event = Retired, Retires = retire, RegisteredAt = startedAt, Evidence = TheSwingFamily.Evidence });
        }

        var family = TheSwingFamily.For(held.Version, held.Settings);

        foreach (var one in family)
        {
            if ((Unstated(one.Rule, one.Test) ?? Refusal(taken, one.Candidate, one.Evaluator, one.Parameters, startedAt) ?? await VersionRefusalAsync(connection, transaction, one.Candidate, one.Parameters, cancellation)) is { } refusal)
            {
                return await RefuseAsync(FormattableString.Invariant($"'{one.Candidate}' was refused, so none of the {TheSwingFamily.RowsAtOnce} rows was written: {refusal}"));
            }

            taken.Add(new RegisterRow(
                taken.Count == 0 ? 1 : taken.Max(row => row.Id) + 1,
                one.Candidate,
                one.Rule,
                one.Test,
                one.Evaluator,
                CandidateEvaluator.Write(one.Parameters),
                CandidateEvaluators.Find(one.Evaluator)!.Version,
                Registered,
                null,
                startedAt,
                null));
        }

        var appended = rows;

        foreach (var row in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, row.Candidate, row.Rule, row.Test, row.Evaluator, row.Parameters,
                row.EvaluatorVersion, row.Event, row.Retires, startedAt, row.Evidence, cancellation);

            appended = [.. appended, row with { Id = id }];
        }

        var detail = FormattableString.Invariant(
            $"retired {TheSwingFamily.Retires.Count} and registered {family.Count} at one instant, the live filter at filter version {held.Version}, ")
            + FormattableString.Invariant($"family of {CandidateFamily.In(CandidateFamily.Standing(appended, startedAt), Core.Families.SetupFamilies.Pullback).Count} of {CandidateFamily.Maximum}: ")
            + string.Join("; ", family.Select(one => $"'{one.Candidate}'"));

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // The swing family registered again whole at one instant under the filter version already open: every
    // standing swing family rule retired on the evidence given and the family the code writes for that version
    // registered, a rule added to it among them, or none of it. No version opens, so the shape clock's count
    // goes on. Refused where no version is open, since the live filter's candidate states the settings the list
    // runs on, and where no swing family rule stands, since there is then no family to register again.
    // see: The pullback's ninth rule keeps the night's best three in the list's own order, and the family is registered again whole to add it
    public async Task<RegistrationOutcome> RegisterTheFamilyAgainAsync(string evidence, string runId, CancellationToken cancellation = default)
    {
        (string Version, FilterSettings Settings)? open = null;

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await using var command = connection.CreateCommand();

            command.CommandText = OpenVersion;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            if (await reader.ReadAsync(cancellation))
            {
                open = (reader.GetString(0), FilterSettings.Read(reader.GetString(1)));
            }
        }

        if (open is not { } held)
        {
            const string said = "no filter version is open, so the live filter's candidate has no settings to state and the family was not registered again.";

            await RecordRefusalAsync(runId, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        return await CorrectTheFamilyAsync(TheSwingFamily.For(held.Version, held.Settings), evidence, (_, _, _) => Task.CompletedTask, runId, cancellation);
    }

    // A new setup family registered again whole at one instant: every standing rule of the family retired on the
    // evidence given and the family the code writes for it registered, a rule added to it among them, or none of it.
    // At one instant for the reason a family registers at one, since each rule's level is divided across the rules
    // the first night evaluated beside it. Refused where the code writes no family by the name given, and where no
    // rule of the family stands, since there is then no family to register again and its freeze registers it. From 20.4
    // the drift is written with its tone variant reading the newest reading version whose history read is complete,
    // and without it where no version's is.
    // see: The breakout and the earnings drift each register a variant listing only on nights its market switch is open, each family registered again whole and its records replayed
    // see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn
    public Task<RegistrationOutcome> RegisterTheSetupFamilyAgainAsync(string family, string evidence, string runId, CancellationToken cancellation = default) =>
        AgainAsync(
            family,
            async (connection, transaction) => TheSetupFamilies.For(family, (await ReleaseReadings.CompleteVersionsAsync(connection, transaction, cancellation)).FirstOrDefault()),
            $"no freeze is written for a family named '{family}', so it was not registered again; the families a freeze is written for are {string.Join(", ", TheSetupFamilies.Names)}.",
            $"no rule of the {family} family stands registered, so there is no family to register again and none was written; its freeze registers it.",
            evidence,
            runId,
            cancellation);

    // From 20.4 an S&P 400's or 600's family's variants registered again whole at one instant: every standing variant of
    // the family on its index retired on the evidence given and the variants given registered, the standing ones stated
    // again among them, or none of it; from 20.11 a frozen family's live rule and the rule kept in the background beside it
    // stand on untouched.
    // see: An S&P 400 or 600 family's variants are registered again whole beside its provisional rule or its frozen live rule
    // see: A freeze on the S&P 400 or 600 registers a market variant beside each swing rule and keeps the rule it replaces in the background for 63 sessions
    public Task<RegistrationOutcome> RegisterTheIndexVariantsAgainAsync(string family, IReadOnlyList<Registration> variants, string evidence, string runId, CancellationToken cancellation = default) =>
        AgainAsync(
            family,
            (_, _) => Task.FromResult<IReadOnlyList<Registration>?>(variants),
            $"no variant of the {family} was given, so none was registered again.",
            $"no rule of the {family} stands registered, so there are no variants to register again and none was written; the form without --again registers them.",
            evidence,
            runId,
            cancellation,
            row => !FamilyRecords.IsLive(row.Candidate) && !FamilyRecords.IsBackground(row.Candidate));

    // From 21.17 the named rules of a family retired and the registrations given written at one instant, or none of it, the
    // family's other rules standing on untouched.
    // see: The Fundamentals family's live rule on the S&P 400 and 600 asks no flag, the flagged rule standing beside it as a version
    public Task<RegistrationOutcome> ReplaceTogetherAsync(string family, IReadOnlyList<string> retire, IReadOnlyList<Registration> registrations, string evidence, string runId, CancellationToken cancellation = default) =>
        AgainAsync(
            family,
            (_, _) => Task.FromResult<IReadOnlyList<Registration>?>(registrations),
            $"nothing of the {family} was given to register, so none was written.",
            $"no rule of the {family} stands registered, so none was written.",
            evidence,
            runId,
            cancellation,
            row => retire.Contains(row.Candidate, StringComparer.Ordinal));

    // A family registered again whole at one instant: every standing rule of the family, or every one the form retires,
    // retired on the evidence given and the registrations written for it registered, or none of it, refused where none is
    // written or none of the family stands.
    async Task<RegistrationOutcome> AgainAsync(
        string family,
        Func<SqliteConnection, SqliteTransaction, Task<IReadOnlyList<Registration>?>> write,
        string noneWritten,
        string noneStanding,
        string evidence,
        string runId,
        CancellationToken cancellation,
        Func<RegisterRow, bool>? retires = null)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        if (await write(connection, transaction) is not { Count: > 0 } written)
        {
            return await RefuseAsync(noneWritten);
        }

        var rows = await RowsAsync(connection, cancellation);
        var rules = CandidateFamily.In(CandidateFamily.Standing(rows, startedAt), family).ToArray();

        if (rules.Length == 0)
        {
            return await RefuseAsync(noneStanding);
        }

        var standing = rules.Where(retires ?? (_ => true)).ToArray();
        var taken = rows.ToList();

        foreach (var row in standing)
        {
            if (RetirementRefusal(taken, row.Candidate, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync($"'{row.Candidate}' was refused, so none of the {standing.Length + written.Count} was written: {refusal}");
            }

            taken.Add(row with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = row.Candidate, RegisteredAt = startedAt, Evidence = evidence });
        }

        foreach (var one in written)
        {
            if ((Unstated(one.Rule, one.Test) ?? Refusal(taken, one.Candidate, one.Evaluator, one.Parameters, startedAt) ?? await VersionRefusalAsync(connection, transaction, one.Candidate, one.Parameters, cancellation)) is { } refusal)
            {
                return await RefuseAsync($"'{one.Candidate}' was refused, so none of the {standing.Length + written.Count} was written: {refusal}");
            }

            taken.Add(new RegisterRow(
                taken.Max(row => row.Id) + 1,
                one.Candidate,
                one.Rule,
                one.Test,
                one.Evaluator,
                CandidateEvaluator.Write(one.Parameters),
                CandidateEvaluators.Find(one.Evaluator)!.Version,
                Registered,
                null,
                startedAt,
                null));
        }

        var appended = rows;

        foreach (var row in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, row.Candidate, row.Rule, row.Test, row.Evaluator, row.Parameters,
                row.EvaluatorVersion, row.Event, row.Retires, startedAt, row.Evidence, cancellation);

            appended = [.. appended, row with { Id = id }];
        }

        var detail = FormattableString.Invariant(
            $"retired {standing.Length} and registered {written.Count} at one instant, family of {CandidateFamily.In(CandidateFamily.Standing(appended, startedAt), family).Count} of {CandidateFamily.Maximum}: retired ")
            + string.Join("; ", standing.Select(row => $"'{row.Candidate}'"))
            + "; registered "
            + string.Join("; ", written.Select(one => $"'{one.Candidate}'"))
            + $"; on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // Every standing candidate whose evaluator the code no longer carries at the version it was
    // registered with, retired on the evidence given and registered again unchanged at the version the
    // code carries now, all at one instant or none. Unchanged because nothing about the candidate was
    // decided again: its name, rule, test and parameters are the row that stood, and only the pin of the
    // code it runs through moved. At one instant for the reason a family registers at one, since each
    // candidate's level is divided across the candidates the first night evaluated beside it. Refused
    // where no standing candidate has moved, and where one's evaluator is no longer carried at all,
    // since that one is a retirement and not a registration again.
    // see: A candidate whose evaluator a code change moved is registered again unchanged, every one at one instant
    public async Task<RegistrationOutcome> RegisterMovedAgainAsync(string evidence, string runId, CancellationToken cancellation = default) =>
        await RegisterMovedAgainAsync(evidence, runId, null, cancellation);

    // The same, each moved rule's retirement carrying its own words after the evidence where a replay said what changed in it.
    // see: Each rule registered again under an acceptance says whether a trade of its own changed, and names the accepted trade where one did
    public async Task<RegistrationOutcome> RegisterMovedAgainAsync(string evidence, string runId, IReadOnlyDictionary<string, string>? ownWords, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt);

        if (standing.FirstOrDefault(row => CandidateEvaluators.Find(row.Evaluator) is null) is { } gone)
        {
            return await RefuseAsync(
                $"'{gone.Candidate}' runs on '{gone.Evaluator}', which the code no longer carries, so it cannot be registered again " +
                "and none was written. Retire it with its evidence, then run this again.");
        }

        var moved = standing
            .Where(row => !string.Equals(CandidateEvaluators.Find(row.Evaluator)!.Version, row.EvaluatorVersion, StringComparison.Ordinal))
            .ToArray();

        if (moved.Length == 0)
        {
            return await RefuseAsync("no standing candidate's evaluator has moved, so nothing needs registering again and none was written.");
        }

        var taken = rows.ToList();

        foreach (var row in moved)
        {
            if (RetirementRefusal(taken, row.Candidate, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync($"'{row.Candidate}' was refused, so none of the {moved.Length} was written: {refusal}");
            }

            taken.Add(row with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = row.Candidate, RegisteredAt = startedAt, Evidence = evidence + (ownWords?.GetValueOrDefault(row.Candidate) is { } own ? "; " + own : string.Empty) });
        }

        // On the operator's ruling of 2026-11-14, clause 6, the take-profit each family's live rule on the S&P 400 and 600 trades now.
        var taking = EquityBrief.Worker.Loop.PlanTrades.LiveTakingProfit(rows, startedAt);

        foreach (var row in moved)
        {
            // From 21.4 a dip rule registered before, its sell dial named exit, is written again with the dial under its name; on
            // the operator's ruling of 2026-11-14, clause 6, an S&P 400 or 600 rule stating no plan takes its family's take-profit.
            var parameters = WithFamilyTakeProfit(row, Renamed(row.Evaluator, CandidateEvaluator.Read(row.Parameters)), standing, taking);

            if ((Unstated(row.Rule, row.Test) ?? Refusal(taken, row.Candidate, row.Evaluator, parameters, startedAt)) is { } refusal)
            {
                return await RefuseAsync($"'{row.Candidate}' was refused, so none of the {moved.Length} was written: {refusal}");
            }

            taken.Add(row with
            {
                Id = taken.Max(one => one.Id) + 1,
                Parameters = CandidateEvaluator.Write(parameters),
                EvaluatorVersion = CandidateEvaluators.Find(row.Evaluator)!.Version,
                Event = Registered,
                Retires = null,
                RegisteredAt = startedAt,
                Evidence = null,
            });
        }

        var appended = rows;

        foreach (var row in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, row.Candidate, row.Rule, row.Test, row.Evaluator, row.Parameters,
                row.EvaluatorVersion, row.Event, row.Retires, startedAt, row.Evidence, cancellation);

            appended = [.. appended, row with { Id = id }];
        }

        var detail = FormattableString.Invariant($"retired and registered again {moved.Length} at one instant, each unchanged: ")
            + string.Join("; ", moved.Select(row => $"'{row.Candidate}' on {row.Evaluator} from {row.EvaluatorVersion} to {CandidateEvaluators.Find(row.Evaluator)!.Version}"))
            + $", on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // On a replay's copy alone, the new build's copy: each standing candidate whose evaluator the code moved registered again
    // at its own registration's instant, with the parameters `--moved` would give it and the version the code carries, so
    // the night replayed under the new build reads it as the night under the old read the rule it stood as. A row at the
    // same instant and a later id is the one that stands. A store carrying no copy's mark is refused before it is opened.
    // see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same
    public async Task<int> RegisterAsTheCodeIsOnACopyAsync(CancellationToken cancellation = default)
    {
        if (!EquityBrief.Worker.Replay.ReplayCopy.IsACopy(databaseFile))
        {
            throw new InvalidOperationException($"'{databaseFile}' carries no '{EquityBrief.Worker.Replay.ReplayCopy.CopyMark}' beside it, so it is not a replay's copy and nothing was registered.");
        }

        var at = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, at);
        var taking = EquityBrief.Worker.Loop.PlanTrades.LiveTakingProfit(rows, at);
        var appended = rows;
        var written = 0;

        foreach (var row in standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is { } evaluator && !string.Equals(evaluator.Version, row.EvaluatorVersion, StringComparison.Ordinal)))
        {
            var parameters = WithFamilyTakeProfit(row, Renamed(row.Evaluator, CandidateEvaluator.Read(row.Parameters)), standing, taking);
            var id = await AppendAsync(
                connection, appended, row.Candidate, row.Rule, row.Test, row.Evaluator, CandidateEvaluator.Write(parameters),
                CandidateEvaluators.Find(row.Evaluator)!.Version, Registered, null, row.RegisteredAt, row.Evidence, cancellation);

            appended = [.. appended, row with { Id = id }];
            written++;
        }

        await transaction.CommitAsync(cancellation);

        return written;
    }

    // From 23.10's second part an approval the operator withdrew undone at one instant or not at all: the live rule its change
    // registered and the rule it replaced, standing in the background under the same words, both retired on the evidence given,
    // and the earlier rule registered live again under its own name at its own parameters, as it stood before the approval.
    // Refused, writing nothing, where the rule named is no live rule standing or no rule it replaced stands in the background.
    // see: An approval the operator withdraws is drawn as withdrawn on their word and undone by the next restart's remedy
    public async Task<RegistrationOutcome> WithdrawAsync(string live, string evidence, string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt);

        if (!FamilyRecords.IsLive(live) || standing.LastOrDefault(row => row.Candidate == live) is not { } row)
        {
            return await RefuseAsync($"'{live}' is no live rule standing registered, so no approval was undone and nothing was written.");
        }

        if (standing.LastOrDefault(other => other.Evaluator == row.Evaluator && FamilyRecords.IsBackground(other.Candidate)) is not { } replaced)
        {
            return await RefuseAsync($"no rule '{live}' replaced stands in the background on '{row.Evaluator}', so no approval was undone and nothing was written.");
        }

        var earlier = FamilyRecords.LivePrefix + replaced.Candidate[FamilyRecords.BackgroundPrefix.Length..];
        var taken = rows.ToList();

        foreach (var retiring in new[] { live, replaced.Candidate })
        {
            if (RetirementRefusal(taken, retiring, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync($"'{retiring}' was refused, so nothing was written: {refusal}");
            }

            var retired = taken.Last(one => one.Candidate == retiring);

            taken.Add(retired with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = retiring, RegisteredAt = startedAt, Evidence = evidence });
        }

        var parameters = CandidateEvaluator.Read(replaced.Parameters);

        if (Refusal(taken, earlier, replaced.Evaluator, parameters, startedAt) is { } again)
        {
            return await RefuseAsync($"'{earlier}' was refused, so nothing was written: {again}");
        }

        taken.Add(replaced with
        {
            Id = taken.Max(one => one.Id) + 1,
            Candidate = earlier,
            EvaluatorVersion = CandidateEvaluators.Find(replaced.Evaluator)!.Version,
            Event = Registered,
            Retires = null,
            RegisteredAt = startedAt,
            Evidence = null,
        });

        var appended = rows;

        foreach (var added in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, added.Candidate, added.Rule, added.Test, added.Evaluator, added.Parameters,
                added.EvaluatorVersion, added.Event, added.Retires, startedAt, added.Evidence, cancellation);

            appended = [.. appended, added with { Id = id }];
        }

        var detail = $"'{live}' and '{replaced.Candidate}' retired and '{earlier}' registered live again, on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // On the operator's ruling of 2026-11-14, clause 6, an S&P 400 or 600 rule of a price family stating no plan at all takes the
    // take-profit its family's live rule on its index trades, at its multiple and in its shape, its own buy at the next open, stop
    // and sale kept; one stating a plan, the plan stated off among them, keeps it, one stating an exit of the menu keeps that as
    // its one sale, and so does every other rule.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    public static IReadOnlyDictionary<string, double> WithFamilyTakeProfit(RegisterRow row, IReadOnlyDictionary<string, double> parameters, IReadOnlyList<RegisterRow> standing, IReadOnlyDictionary<string, (PlanCombination Plan, DateOnly Since)> taking)
    {
        static (string Index, string Family)? Of(RegisterRow one) => CandidateEvaluators.Find(one.Evaluator) switch
        {
            IndexRuleCandidate rule when rule.Index != EquityBrief.Worker.Loop.WalkForwardTester.LargeIndex => (rule.Index, rule.SetupFamily),
            DipCandidate dip when dip.Index != EquityBrief.Worker.Loop.WalkForwardTester.LargeIndex => (dip.Index, PlanPoints.DipName),
            _ => null,
        };

        if (FamilyRecords.IsLive(row.Candidate) || Of(row) is not { } mine || PlanHook.Parameters.Any(parameters.ContainsKey)
            || parameters.GetValueOrDefault(RuleHooks.ExitParameter) != 0
            || standing.FirstOrDefault(one => FamilyRecords.IsLive(one.Candidate) && Of(one) == mine) is not { } live
            || !taking.TryGetValue(live.Candidate, out var family) || family.Plan.TakeProfit is not { } multiple)
        {
            return parameters;
        }

        var own = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.RuleSale) { TakeProfit = multiple, Half = family.Plan.Half, Placing = family.Plan.Placing };
        var stated = new Dictionary<string, double>(parameters, StringComparer.Ordinal);

        foreach (var (name, value) in PlanHook.ParametersOf(own))
        {
            stated[name] = value;
        }

        return stated;
    }

    // From 23.10 the words a variant of a live rule is named with: the live rule's own name, its opening words "the live" read
    // as "the", with what the variant buys and sells by.
    public static string VariantOf(string live, string buysBy) =>
        "the " + live[FamilyRecords.LivePrefix.Length..] + ", " + buysBy;

    public const string TodaysPlan = "bought at the next open at its own stop and sale as before the restart";

    public static string PlannedBy(PlanCombination combination) => "bought and sold by " + combination.Words;

    // From 23.10 a family's live rule given the plan its long test recommends, at one instant or not at all. Where the plan
    // is traded the live rule is retired and registered again under its own name at its own parameters with the plan's, and
    // today's plan is registered beside it as a variant, its own parameters with the plan stated off, where the family keeps
    // fewer than nine; where today's plan stays traded the plan is registered as a variant beside it where the family has
    // room. A variant the family has no room for is named in the outcome as walked unregistered, and nothing is retired.
    // see: At phase 23's restart each price family's live rule takes the plan its long test recommends where it beats today's plan from 2019 above the ruled benchmark, today's plan kept beside it as a variant
    public async Task<RegistrationOutcome> RegisterPlannedAsync(string live, PlanCombination combination, bool traded, string evidence, string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt);

        if (!FamilyRecords.IsLive(live) || standing.LastOrDefault(row => row.Candidate == live) is not { } row)
        {
            return await RefuseAsync($"'{live}' is no live rule standing registered, so no plan was given to it and nothing was written.");
        }

        // From 23.10's second part the S&P 500's pullback, the live swing filter, states its plan as a family rule does.
        // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
        if (CandidateEvaluators.Find(row.Evaluator) is not { } carried || carried is not (FamilyRuleEvaluator or SwingFilterRule))
        {
            return await RefuseAsync($"'{live}' runs on '{row.Evaluator}', which keeps no family rule's trades one at a time, so it states no plan and nothing was written.");
        }

        if (PlanHook.Of(PlanHook.ParametersOf(combination)) is null)
        {
            return await RefuseAsync($"the plan '{combination.Words}' is the rule's own, bought at the next open at its own stop and sale, so nothing was written.");
        }

        var own = CandidateEvaluator.Read(row.Parameters).Where(pair => !PlanHook.Parameters.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var planned = new Dictionary<string, double>(own, StringComparer.Ordinal);
        var today = new Dictionary<string, double>(own, StringComparer.Ordinal)
        {
            [PlanHook.EntryParameter] = PlanHook.NextOpen,
            [PlanHook.WindowParameter] = 0,
            [PlanHook.StopParameter] = PlanHook.RuleStop,
            [PlanHook.SaleParameter] = 0,
        };

        foreach (var (name, value) in PlanHook.ParametersOf(combination))
        {
            planned[name] = value;
        }

        var family = CandidateFamily.SetupFamilyOf(row.Evaluator);
        var room = CandidateFamily.Maximum - CandidateFamily.In(standing, family).Count;
        var taken = rows.ToList();
        var said = new List<string>();
        var version = carried.Version;

        RegisterRow Next(string candidate, IReadOnlyDictionary<string, double> parameters) => row with
        {
            Id = taken.Max(one => one.Id) + 1,
            Candidate = candidate,
            Parameters = CandidateEvaluator.Write(parameters),
            EvaluatorVersion = version,
            Event = Registered,
            Retires = null,
            RegisteredAt = startedAt,
            Evidence = null,
        };

        var (variantName, variantParameters) = traded ? (VariantOf(live, TodaysPlan), today) : (VariantOf(live, PlannedBy(combination)), planned);

        if (traded)
        {
            if (RetirementRefusal(taken, live, evidence, startedAt, ShortlistSeries.Reasons) is { } retiring)
            {
                return await RefuseAsync($"'{live}' was refused, so nothing was written: {retiring}");
            }

            taken.Add(row with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = live, RegisteredAt = startedAt, Evidence = evidence });

            if (Refusal(taken, live, row.Evaluator, planned, startedAt) is { } refusal)
            {
                return await RefuseAsync($"'{live}' with its plan was refused, so nothing was written: {refusal}");
            }

            taken.Add(Next(live, planned));
            said.Add($"'{live}' registered again bought and sold by {combination.Words}");
        }

        // From 23.10's second part a live rule given its plan again at the second restart keeps the variant its first gave it, which
        // stands already and is registered again by nothing.
        if (standing.Any(one => one.Candidate == variantName))
        {
            said.Add($"'{variantName}' stands already as a variant");
        }
        else if (room > 0)
        {
            if (Refusal(taken, variantName, row.Evaluator, variantParameters, startedAt) is { } refusal)
            {
                return await RefuseAsync($"'{variantName}' was refused, so nothing was written: {refusal}");
            }

            taken.Add(Next(variantName, variantParameters));
            said.Add($"'{variantName}' registered as a variant");
        }
        else
        {
            said.Add(FormattableString.Invariant($"'{variantName}' walked unregistered, the family keeping {CandidateFamily.Maximum}"));
        }

        if (taken.Count == rows.Count)
        {
            return await RefuseAsync(said[0] + ", so nothing was written.");
        }

        var appended = rows;

        foreach (var added in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, added.Candidate, added.Rule, added.Test, added.Evaluator, added.Parameters,
                added.EvaluatorVersion, added.Event, added.Retires, startedAt, added.Evidence, cancellation);

            appended = [.. appended, added with { Id = id }];
        }

        var detail = string.Join("; ", said) + $", on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // How a rule buys and sells: its plan's parameters, its exit of the menu and the swing filter's trade plan. A variant
    // differing from its running revision in these alone has the plan as its one change.
    public static IReadOnlyList<string> HowItTrades { get; } = [.. PlanHook.Parameters, RuleHooks.ExitParameter, SwingFilterRule.TradeParameter];

    // On the operator's order of 2026-12-06 every variant of a running revision stating a plan, whose one change is not the
    // plan, registered again under its own name at its own settings with the revision's plan in place of its own, at one
    // instant or not at all: retired on the evidence and registered again, so its record restarts at the plan from the next
    // night. A variant differing from its revision only in how it buys and sells is left, its one change being the plan; one
    // already on the plan, a rule kept in the background and every running revision are left; nothing is retired to make
    // room, each taking its own slot again.
    // see: Every variant runs on its running revision's plan with its one change, unless its one change is the plan
    public async Task<RegistrationOutcome> RegisterOnThePlanAsync(string evidence, string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        if (string.IsNullOrWhiteSpace(evidence))
        {
            return await RefuseAsync("no variant is registered again on no evidence, so nothing was written.");
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt);
        var taken = rows.ToList();
        var said = new List<string>();
        var left = 0;

        foreach (var live in standing.Where(row => FamilyRecords.IsLive(row.Candidate)).OrderBy(row => row.Id))
        {
            var (moved, stays, refusal) = OnThePlan(taken, live, standing, evidence, startedAt);

            if (refusal is not null)
            {
                return await RefuseAsync(refusal);
            }

            left += stays;
            said.AddRange(moved.Select(candidate => $"'{candidate}'"));
        }

        if (said.Count == 0)
        {
            return await RefuseAsync(FormattableString.Invariant($"every variant beside a running revision stating a plan runs on it already or has the plan as its one change ({left} left), so nothing was written."));
        }

        var appended = rows;

        foreach (var added in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, added.Candidate, added.Rule, added.Test, added.Evaluator, added.Parameters,
                added.EvaluatorVersion, added.Event, added.Retires, startedAt, added.Evidence, cancellation);

            appended = [.. appended, added with { Id = id }];
        }

        var detail = FormattableString.Invariant($"{said.Count} variant(s) registered again on their running revision's plan, {left} left with the plan as their one change or on it already: {string.Join(", ", said)}, on the evidence: {evidence}");

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // The variants of one live rule put on its plan, each retirement and registration added to the rows taken; those moved by name, how
    // many were left and why nothing may be written, none where it may. A live rule stating no plan moves none.
    static (IReadOnlyList<string> Moved, int Left, string? Refusal) OnThePlan(List<RegisterRow> taken, RegisterRow live, IReadOnlyList<RegisterRow> standing, string evidence, DateTimeOffset at)
    {
        static bool Trades(string key) => HowItTrades.Contains(key);

        static bool Same(IReadOnlyDictionary<string, double> one, IReadOnlyDictionary<string, double> other, Func<string, bool> read) =>
            one.Keys.Concat(other.Keys).Where(read).All(key => one.GetValueOrDefault(key) == other.GetValueOrDefault(key));

        var running = CandidateEvaluator.Read(live.Parameters);
        var said = new List<string>();
        var left = 0;

        if (!running.Any(pair => PlanHook.Parameters.Contains(pair.Key) && pair.Value != 0) || CandidateEvaluators.Find(live.Evaluator) is not { } carried)
        {
            return (said, left, null);
        }

        foreach (var variant in standing.Where(row => row.Evaluator == live.Evaluator && !FamilyRecords.IsLive(row.Candidate) && !FamilyRecords.IsBackground(row.Candidate)).OrderBy(row => row.Id))
        {
            var own = CandidateEvaluator.Read(variant.Parameters);

            if (Same(own, running, key => !Trades(key)) || Same(own, running, Trades))
            {
                left++;

                continue;
            }

            var moved = own.Where(pair => !Trades(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

            foreach (var (name, value) in running.Where(pair => Trades(pair.Key)))
            {
                moved[name] = value;
            }

            taken.Add(variant with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = variant.Candidate, RegisteredAt = at, Evidence = evidence });

            if (Refusal(taken, variant.Candidate, variant.Evaluator, moved, at) is { } refusal)
            {
                return (said, left, $"'{variant.Candidate}' on its revision's plan was refused, so nothing was written: {refusal}");
            }

            taken.Add(variant with
            {
                Id = taken.Max(one => one.Id) + 1,
                Parameters = CandidateEvaluator.Write(moved),
                EvaluatorVersion = carried.Version,
                Event = Registered,
                Retires = null,
                RegisteredAt = at,
                Evidence = null,
            });
            said.Add(variant.Candidate);
        }

        return (said, left, null);
    }

    // What a rule kept under its own name from a session on, given to another name as it stands: its list of trades and orders, what each
    // was filled and sold at, and the nights it listed on, which a card counts how long it has picked nothing over.
    const string CopyTrades = @"
        INSERT OR IGNORE INTO index_rule_trade (
            candidate, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk,
            ended_on, result, cost, benchmark, members, exit, plan)
        SELECT $to, index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, risk_moves, reward_to_risk,
            ended_on, result, cost, benchmark, members, exit, plan
        FROM index_rule_trade
        WHERE candidate = $from AND session_date >= $since;
    ";

    const string CopyFills = @"
        INSERT OR IGNORE INTO trade_fill (
            source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason,
            filled_at, sold_on, sale)
        SELECT source, index_code, $to, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason,
            filled_at, sold_on, sale
        FROM trade_fill
        WHERE source = 'index_rule_trade' AND owner = $from AND session_date >= $since;
    ";

    const string CopyNights = @"
        INSERT OR IGNORE INTO rule_night (
            index_code, session_date, family, rule, evaluated, listed, gates, stretch, mark, flagged, completed, sessions, source)
        SELECT index_code, session_date, family, $to, evaluated, listed, gates, stretch, mark, flagged, completed, sessions, source
        FROM rule_night
        WHERE rule = $from;
    ";

    // A price strategy's live rule on the S&P 400 or 600 given another plan on the operator's yes, at one instant or not at all. The new
    // version takes the rule's words with the first session it runs from, holding nothing, so nothing the old one holds or waits on
    // stands against its orders. The old one runs on beside it as a variant named by the revision it was, with a copy of every trade and
    // order that revision listed, and the rule's own rows stay under the words that listed them. The rule's variants take the new plan,
    // but for those whose one change is the plan.
    //
    // With no plan given the change is taken back. Where its first session has run on no night the rule stands again under its own
    // words, as it stood; where nights have run, the settings it replaced run from the next session as any change does, and the version
    // taken back runs on on paper in its turn. Either way the version an earlier change left on paper is retired, one alone being kept.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public async Task<RegistrationOutcome> ReplaceLiveAsync(string live, PlanCombination? combination, string evidence, string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt);

        if (!FamilyRecords.IsLive(live) || standing.LastOrDefault(one => one.Candidate == live) is not { } row)
        {
            return await RefuseAsync($"'{live}' is no live rule standing registered, so nothing was written.");
        }

        if (CandidateEvaluators.Find(row.Evaluator) is not IndexRuleCandidate carried || carried is IndexHeavyweightCandidate)
        {
            return await RefuseAsync($"'{live}' runs on '{row.Evaluator}', which is no price strategy's on the S&P 400 or 600, so nothing was written.");
        }

        var revisions = RuleRevisions.Of(
            rows.Where(one => one.Event == Registered && one.Evaluator == row.Evaluator && FamilyRecords.IsLive(one.Candidate)).Select(one => (one.Id, one.Candidate, one.RegisteredAt, one.Parameters)),
            CodeRevisions.Of(row.Evaluator));
        var running = revisions[^1];
        var first = FamilyRecords.FirstSession(startedAt);
        RegisterRow[] beside = [.. standing.Where(one => ReplacedRules.Of(one.Candidate, revisions) is not null)];
        var before = combination is null ? beside.LastOrDefault() : null;

        if (combination is null && before is null)
        {
            return await RefuseAsync($"no version '{live}' replaced runs beside it, so there is nothing to go back to and nothing was written.");
        }

        if (combination is not null && PlanHook.Of(PlanHook.ParametersOf(combination)) is null)
        {
            return await RefuseAsync($"the plan '{combination.Words}' is the rule's own, bought at the next open at its own stop and sale, so nothing was written.");
        }

        var ran = running.From < first;

        if (combination is not null && !ran)
        {
            return await RefuseAsync($"'{live}' has run no night yet, so it is taken back before it is changed again and nothing was written.");
        }

        var own = CandidateEvaluator.Read(row.Parameters);
        var changed = before is not null
            ? CandidateEvaluator.Read(before.Parameters)
            : own.Where(pair => !PlanHook.Parameters.Contains(pair.Key)).Concat(PlanHook.ParametersOf(combination!)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        if (RuleRevisions.Changed(own, changed).Count == 0)
        {
            return await RefuseAsync($"'{live}' trades that plan already, so nothing was written.");
        }

        (string Candidate, IReadOnlyDictionary<string, double> Parameters)[] registering = before is not null && !ran
            ? [(revisions.Single(one => one.Number == ReplacedRules.Of(before.Candidate, revisions)!.Number).Candidate, changed)]
            : [(ReplacedRules.NameFrom(live, first), changed), (PromotionSwaps.ReplacedName(live, running.Number), own)];
        var taken = rows.ToList();

        foreach (var retiring in beside.Prepend(row))
        {
            if (RetirementRefusal(taken, retiring.Candidate, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync($"'{retiring.Candidate}' was refused, so nothing was written: {refusal}");
            }

            taken.Add(retiring with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = retiring.Candidate, RegisteredAt = startedAt, Evidence = evidence });
        }

        foreach (var (candidate, parameters) in registering)
        {
            if (Refusal(taken, candidate, row.Evaluator, parameters, startedAt) is { } refusal)
            {
                return await RefuseAsync($"'{candidate}' was refused, so nothing was written: {refusal}");
            }

            taken.Add(row with
            {
                Id = taken.Max(one => one.Id) + 1,
                Candidate = candidate,
                Parameters = CandidateEvaluator.Write(parameters),
                EvaluatorVersion = carried.Version,
                Event = Registered,
                Retires = null,
                RegisteredAt = startedAt,
                Evidence = null,
            });
        }

        var fresh = taken.Last(one => one.Candidate == registering[0].Candidate);
        var (moved, _, unmoved) = OnThePlan(taken, fresh, [.. standing.Except(beside)], evidence, startedAt);

        if (unmoved is not null)
        {
            return await RefuseAsync(unmoved);
        }

        var appended = rows;

        foreach (var added in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, added.Candidate, added.Rule, added.Test, added.Evaluator, added.Parameters,
                added.EvaluatorVersion, added.Event, added.Retires, startedAt, added.Evidence, cancellation);

            appended = [.. appended, added with { Id = id }];
        }

        async Task<int> CopyAsync(string statement, string to)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = statement;
            command.Parameters.AddWithValue("$from", live);
            command.Parameters.AddWithValue("$to", to);

            if (statement.Contains("$since", StringComparison.Ordinal))
            {
                command.Parameters.AddWithValue("$since", running.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }

            return await command.ExecuteNonQueryAsync(cancellation);
        }

        var said = $"'{live}' replaced by '{fresh.Candidate}' from {first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        var copied = 0;

        if (registering.Length > 1)
        {
            var (trades, fills, nights) = (await CopyAsync(CopyTrades, registering[1].Candidate), await CopyAsync(CopyFills, registering[1].Candidate), await CopyAsync(CopyNights, fresh.Candidate));

            copied = trades + fills + nights;
            said += FormattableString.Invariant($", running on beside it as '{registering[1].Candidate}' with a copy of its {trades} trade(s) and order(s) and {fills} fill(s) from {running.From:yyyy-MM-dd}, the new version reading its {nights} night(s)");
        }
        else
        {
            said = $"'{live}' taken back before it ran a night, '{fresh.Candidate}' standing again as it stood";
        }

        var detail = said + FormattableString.Invariant($"; {moved.Count} variant(s) put on its plan")
            + (moved.Count == 0 ? string.Empty : ": " + string.Join(", ", moved.Select(candidate => $"'{candidate}'")))
            + $", on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count + copied, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    public const string Entered = "entered";

    // The moves a background variant may name: the floor under an order at a level with the ceiling off, the reward check on
    // the traded plan, and the setup's own reward floor of the S&P 500's swing filter or an S&P 400's or 600's pullback.
    public static IReadOnlyList<string> BackgroundMoves { get; } =
    [
        PlanHook.RangeFloorParameter, PlanHook.RangeCeilingParameter, RuleHooks.RewardTradedParameter,
        IndexPullbackCandidate.RewardToRiskParameter, SwingFilterRewardFloor,
    ];

    public const string SwingFilterRewardFloor = "rewardToRiskFloor";

    // The words a background variant's moves are named by, in the order the moves list them, none where a move names none.
    public static string BackgroundWords(IReadOnlyDictionary<string, double> moves)
    {
        var words = new List<string>();

        if (Loop.WaitingVariants.Sized(moves))
        {
            return PlanPoints.SizedWords;
        }

        if (moves.TryGetValue(PlanHook.RangeFloorParameter, out var floor))
        {
            words.Add(Core.Families.RuleWording.BuyRanges.UnderItsPrice(floor));
        }

        if (moves.TryGetValue(RuleHooks.RewardTradedParameter, out var times))
        {
            words.Add(Core.Families.RuleWording.RuleHooks.RewardTraded(times));
        }

        foreach (var own in new[] { IndexPullbackCandidate.RewardToRiskParameter, SwingFilterRewardFloor })
        {
            if (moves.TryGetValue(own, out var least))
            {
                words.Add(Core.Families.RuleWording.WaitingVariants.SetupFloorAt(least));
            }
        }

        return string.Join(", ", words);
    }

    const string EnterWaiting = @"
        INSERT INTO waiting_variant (candidate, live, evaluator, moves, walked_from, entered_at, evidence, run_id)
        VALUES ($candidate, $live, $evaluator, $moves, $walked_from, $entered_at, $evidence, $run_id);";

    const string WaitingNames = "SELECT candidate FROM waiting_variant;";

    const string NewestBar = "SELECT MAX(session_date) FROM bar;";

    // On the operator's answers of 2026-11-27, items 1 and 2, a background variant of a live rule: its own parameters with the
    // moves given, registered beside it where its family has room, retiring nothing; where the family holds nine, a variant
    // moving the floor alone is entered to wait for a slot, walked each night from the live rule's own orders after the newest
    // session stored, and any other refused. With `enter` false nothing is entered, which is how a waiting variant registers
    // once a slot frees.
    // see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees
    public async Task<RegistrationOutcome> RegisterBackgroundAsync(string live, IReadOnlyDictionary<string, double> moves, string evidence, string runId, bool enter = true, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt);

        if (!FamilyRecords.IsLive(live) || standing.LastOrDefault(row => row.Candidate == live) is not { } row)
        {
            return await RefuseAsync($"'{live}' is no live rule standing registered, so no background variant was registered and nothing was written.");
        }

        if (moves.Count == 0 || !Loop.WaitingVariants.Sized(moves) && moves.Keys.Any(key => !BackgroundMoves.Contains(key)))
        {
            return await RefuseAsync($"a background variant moves {string.Join(", ", BackgroundMoves)} alone or its plan to the one sized to the stock, so nothing was written.");
        }

        if (CandidateEvaluators.Find(row.Evaluator) is not { } carried)
        {
            return await RefuseAsync($"'{live}' runs on '{row.Evaluator}', which no evaluator reads, so nothing was written.");
        }

        var own = CandidateEvaluator.Read(row.Parameters);
        var moved = new Dictionary<string, double>(own, StringComparer.Ordinal);

        foreach (var (name, value) in moves)
        {
            moved[name] = value;
        }

        if (moved.Count == own.Count && moved.All(pair => own.TryGetValue(pair.Key, out var stood) && stood == pair.Value))
        {
            return await RefuseAsync($"the moves leave '{live}' at its own settings, so nothing was written.");
        }

        var variant = VariantOf(live, BackgroundWords(moves));

        if (standing.Any(one => one.Candidate == variant))
        {
            return await RefuseAsync($"'{variant}' stands already, so nothing was written.");
        }

        var family = CandidateFamily.SetupFamilyOf(row.Evaluator);

        if (CandidateFamily.Maximum - CandidateFamily.In(standing, family).Count > 0)
        {
            if (Refusal([.. rows], variant, row.Evaluator, moved, startedAt) is { } refusal)
            {
                return await RefuseAsync($"'{variant}' was refused, so nothing was written: {refusal}");
            }

            await AppendAsync(connection, rows, variant, row.Rule, row.Test, row.Evaluator, CandidateEvaluator.Write(moved), carried.Version, Registered, null, startedAt, evidence, cancellation);

            var detail = $"'{variant}' registered as a background variant beside '{live}', on the evidence: {evidence}";

            await RecordAsync(connection, runId, startedAt, Registered, 1, detail, cancellation);
            await transaction.CommitAsync(cancellation);

            return new RegistrationOutcome(Registered, null, detail);
        }

        if (!enter)
        {
            await transaction.RollbackAsync(cancellation);

            return new RegistrationOutcome(Refused, null, FormattableString.Invariant($"'{variant}' waits on: the {family} family keeps {CandidateFamily.Maximum}"));
        }

        var sized = Loop.WaitingVariants.Sized(moves);

        if (!sized && !Loop.WaitingVariants.FloorAlone(moves) || Loop.WaitingVariants.OrdersOf(carried) is null)
        {
            return await RefuseAsync(FormattableString.Invariant($"the {family} family keeps {CandidateFamily.Maximum} and '{variant}' moves more than the floor under an order at a level or its plan to the one sized to the stock, which no walk of its live rule's own orders reads, so nothing was written."));
        }

        // Its full check runs when a slot frees and it registers; entered, its plan is read now so a floor no plan reads waits for
        // nothing.
        try
        {
            if (sized ? PlanHook.Of(moved) is not { Sessions: not null } : PlanHook.Of(moved) is not { LevelFloor: not null })
            {
                return await RefuseAsync(sized
                    ? $"'{live}' with the plan sized to the stock states no plan of its own sessions, so nothing was written."
                    : $"'{live}' states no plan buying at a level, which the floor sits under, so nothing was written.");
            }
        }
        catch (ArgumentException unread)
        {
            return await RefuseAsync($"'{variant}' was refused, so nothing was written: {unread.Message}");
        }

        await using (var names = connection.CreateCommand())
        {
            names.CommandText = WaitingNames;

            await using var reader = await names.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (reader.GetString(0) == variant)
                {
                    return await RefuseAsync($"'{variant}' waits for a slot already, so nothing was written.");
                }
            }
        }

        string from;

        await using (var newest = connection.CreateCommand())
        {
            newest.CommandText = NewestBar;

            if (await newest.ExecuteScalarAsync(cancellation) is not string stored)
            {
                return await RefuseAsync("the store holds no bar, so no session stands to walk the live rule's orders after, and nothing was written.");
            }

            from = stored;
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = EnterWaiting;
            command.Parameters.AddWithValue("$candidate", variant);
            command.Parameters.AddWithValue("$live", live);
            command.Parameters.AddWithValue("$evaluator", row.Evaluator);
            command.Parameters.AddWithValue("$moves", System.Text.Json.JsonSerializer.Serialize(moves.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary(pair => pair.Key, pair => pair.Value)));
            command.Parameters.AddWithValue("$walked_from", from);
            command.Parameters.AddWithValue("$entered_at", startedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$evidence", evidence);
            command.Parameters.AddWithValue("$run_id", runId);
            await command.ExecuteNonQueryAsync(cancellation);
        }

        var entered = FormattableString.Invariant($"'{variant}' entered to wait for a slot, the {family} family keeping {CandidateFamily.Maximum}, walked each night from the orders of '{live}' after {from}, on the evidence: {evidence}");

        await RecordAsync(connection, runId, startedAt, Entered, 1, entered, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Entered, null, entered);
    }

    // A dip rule's parameters with its sell dial under its name where a registration names it exit, the form from
    // before 21.4; any other evaluator's as given.
    static IReadOnlyDictionary<string, double> Renamed(string evaluator, IReadOnlyDictionary<string, double> parameters) =>
        CandidateEvaluators.Find(evaluator) is DipCandidate ? DipCandidate.Renamed(parameters) : parameters;

    // A change approved on the Loop page for an S&P 500 family registered as the family's live rule, with the apply step's
    // own writes beside it in the same transaction, or none of it: the rule the change stands at registered, or, where a
    // rule of that name stands already, as a restore finds the rule it brings back, retired and registered again
    // unchanged at one instant so it is the family's newest.
    // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
    public async Task<RegistrationOutcome> RegisterTheChangeAsync(
        Registration registration,
        string evidence,
        Func<SqliteConnection, SqliteTransaction, CancellationToken, Task> alongside,
        string runId,
        CancellationToken cancellation = default,
        string? subject = null)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation, subject);

            return new RegistrationOutcome(Refused, null, said);
        }

        var rows = await RowsAsync(connection, cancellation);
        var taken = rows.ToList();
        var again = CandidateFamily.StandsAt(rows, registration.Candidate, startedAt);

        if (again)
        {
            if (RetirementRefusal(taken, registration.Candidate, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync(refusal);
            }

            var standing = CandidateFamily.Standing(rows, startedAt).Single(row => string.Equals(row.Candidate, registration.Candidate, StringComparison.Ordinal));

            taken.Add(standing with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = registration.Candidate, RegisteredAt = startedAt, Evidence = evidence });
        }

        // From 21.5 a family holding nine rules takes the change with the rule it replaces moved to the background: the
        // live rule retired and registered again unchanged under the background's name at the same instant, counted
        // outside the nine and drawn on no page, where it runs on until the block after the change is reached.
        // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
        string? backgrounded = null;
        var familyOf = CandidateFamily.In(CandidateFamily.Standing(taken, startedAt), CandidateFamily.SetupFamilyOf(registration.Evaluator));

        if (!again
            && familyOf.Count(row => !FamilyRecords.IsBackground(row.Candidate)) >= CandidateFamily.Maximum
            && FamilyRecords.LiveOf(familyOf) is { } replaced)
        {
            backgrounded = BackgroundOf(replaced.Candidate);

            if (RetirementRefusal(taken, replaced.Candidate, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync(refusal);
            }

            taken.Add(replaced with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = replaced.Candidate, RegisteredAt = startedAt, Evidence = evidence });

            if (Refusal(taken, backgrounded, replaced.Evaluator, CandidateEvaluator.Read(replaced.Parameters), startedAt) is { } backgroundRefused)
            {
                return await RefuseAsync(backgroundRefused);
            }

            taken.Add(replaced with
            {
                Id = taken.Max(one => one.Id) + 1,
                Candidate = backgrounded,
                EvaluatorVersion = CandidateEvaluators.Find(replaced.Evaluator)!.Version,
                Event = Registered,
                Retires = null,
                RegisteredAt = startedAt,
                Evidence = null,
            });
        }

        if ((Unstated(registration.Rule, registration.Test) ?? Refusal(taken, registration.Candidate, registration.Evaluator, registration.Parameters, startedAt) ?? await VersionRefusalAsync(connection, transaction, registration.Candidate, registration.Parameters, cancellation)) is { } refused)
        {
            return await RefuseAsync(refused);
        }

        taken.Add(new RegisterRow(
            taken.Max(row => row.Id) + 1,
            registration.Candidate,
            registration.Rule,
            registration.Test,
            registration.Evaluator,
            CandidateEvaluator.Write(registration.Parameters),
            CandidateEvaluators.Find(registration.Evaluator)!.Version,
            Registered,
            null,
            startedAt,
            null));

        var appended = rows;

        foreach (var row in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, row.Candidate, row.Rule, row.Test, row.Evaluator, row.Parameters,
                row.EvaluatorVersion, row.Event, row.Retires, startedAt, row.Evidence, cancellation);

            appended = [.. appended, row with { Id = id }];
        }

        await alongside(connection, transaction, cancellation);

        var detail = (again ? $"registered '{registration.Candidate}' again unchanged" : $"registered '{registration.Candidate}'")
            + " as the family's live rule"
            + (backgrounded is null ? string.Empty : FormattableString.Invariant($", the family holding {CandidateFamily.Maximum} rules, so the rule it replaces runs on in the background as '{backgrounded}'"))
            + $", on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation, subject);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // From 21.5 the name a family's live rule runs on under in the background once a change replaced it at nine rules: the
    // background's words in the live rule's place, the rest of its name as it stood.
    // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
    public static string BackgroundOf(string live) =>
        FamilyRecords.BackgroundPrefix + (FamilyRecords.IsLive(live) ? live[FamilyRecords.LivePrefix.Length..] : live);

    public async Task<RegistrationOutcome> RetireAsync(
        string candidate,
        string evidence,
        string runId,
        CancellationToken cancellation = default,
        string? subject = null)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var rows = await RowsAsync(connection, cancellation);

        if (RetirementRefusal(rows, candidate, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, refusal, cancellation, subject);

            return new RegistrationOutcome(Refused, null, refusal);
        }

        // The retiring row carries the retired candidate's own rule, test,
        // evaluator and version rather than blanks, because the row has to say
        // what was withdrawn and a reader of the register alone is the person who
        // needs to know it.
        var standing = rows.Last(row => row.Event == CandidateFamily.Registered
            && string.Equals(row.Candidate, candidate, StringComparison.Ordinal));

        var id = await AppendAsync(
            connection,
            rows,
            candidate,
            standing.Rule,
            standing.Test,
            standing.Evaluator,
            standing.Parameters,
            standing.EvaluatorVersion,
            Retired,
            retires: candidate,
            startedAt,
            evidence,
            cancellation);

        var detail = $"retired '{candidate}' as {id}, on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Retired, 1, detail, cancellation, subject);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Retired, id, detail);
    }

    // A strategy the operator stopped: every rule of it standing on any index retired at one instant, its live rules and its
    // versions alike, each on evidence opening with the word the stop is read by, or none of them. Refused for a strategy no step
    // closes the open trades of, since a stop that leaves a trade open would leave it counted nowhere, and where none stands.
    // see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
    public async Task<RegistrationOutcome> StopAsync(string strategy, string evidence, string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        if (!StoppedStrategies.CanStop.Contains(strategy, StringComparer.Ordinal))
        {
            return await RefuseAsync($"'{strategy}' names no strategy this can stop, which is {string.Join(", ", StoppedStrategies.CanStop)}: no step closes another's open trades, so nothing was retired.");
        }

        if (string.IsNullOrWhiteSpace(evidence))
        {
            return await RefuseAsync($"'{strategy}' is not stopped on no evidence. A stop states the word it rests on, so nothing was retired.");
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt)
            .Where(row => string.Equals(StoppedStrategies.StrategyOf(row.Evaluator), strategy, StringComparison.Ordinal))
            .ToArray();

        if (standing.Length == 0)
        {
            return await RefuseAsync($"no rule of '{strategy}' stands registered, so there is nothing to stop and nothing was retired.");
        }

        var appended = rows;
        var stopped = StoppedStrategies.StoppedBy + ": " + evidence;

        foreach (var row in standing)
        {
            var id = await AppendAsync(
                connection, appended, row.Candidate, row.Rule, row.Test, row.Evaluator, row.Parameters,
                row.EvaluatorVersion, Retired, row.Candidate, startedAt, stopped, cancellation);

            appended = [.. appended, row with { Id = id, Event = Retired, Retires = row.Candidate, RegisteredAt = startedAt, Evidence = stopped }];
        }

        var detail = FormattableString.Invariant($"stopped '{strategy}': retired {standing.Length} at one instant: ")
            + string.Join("; ", standing.Select(row => $"'{row.Candidate}'"))
            + $"; on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Retired, standing.Length, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Retired, null, detail);
    }

    // A rule correction taken before the family's first scored night: every standing swing family
    // candidate retired on the evidence given, the family the caller writes for the version it opens
    // registered, and the caller's own write in the same transaction, all at one instant or none. Refused
    // whole where no swing family candidate stands, since a correction replaces a family and registers
    // none from nothing, and where any one row would be refused. The family registered again under the
    // version already open is the same write with nothing of the caller's beside it.
    // see: A rule correction taken before the family's first scored night opens a filter version and registers the family again at one instant, and is no shape acceptance
    public async Task<RegistrationOutcome> CorrectTheFamilyAsync(
        IReadOnlyList<Registration> family,
        string evidence,
        Func<SqliteConnection, SqliteTransaction, CancellationToken, Task> alongside,
        string runId,
        CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<RegistrationOutcome> RefuseAsync(string said)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        var rows = await RowsAsync(connection, cancellation);
        var standing = CandidateFamily.Standing(rows, startedAt)
            .Where(row => string.Equals(row.Evaluator, SwingFilterRule.EvaluatorName, StringComparison.Ordinal))
            .ToArray();

        if (standing.Length == 0)
        {
            return await RefuseAsync("no swing family candidate stands registered, so there is no family to correct and none was written.");
        }

        var taken = rows.ToList();

        foreach (var row in standing)
        {
            if (RetirementRefusal(taken, row.Candidate, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
            {
                return await RefuseAsync($"'{row.Candidate}' was refused, so none of the {standing.Length + family.Count} was written: {refusal}");
            }

            taken.Add(row with { Id = taken.Max(one => one.Id) + 1, Event = Retired, Retires = row.Candidate, RegisteredAt = startedAt, Evidence = evidence });
        }

        foreach (var one in family)
        {
            if ((Unstated(one.Rule, one.Test) ?? Refusal(taken, one.Candidate, one.Evaluator, one.Parameters, startedAt) ?? await VersionRefusalAsync(connection, transaction, one.Candidate, one.Parameters, cancellation)) is { } refusal)
            {
                return await RefuseAsync($"'{one.Candidate}' was refused, so none of the {standing.Length + family.Count} was written: {refusal}");
            }

            taken.Add(new RegisterRow(
                taken.Max(row => row.Id) + 1,
                one.Candidate,
                one.Rule,
                one.Test,
                one.Evaluator,
                CandidateEvaluator.Write(one.Parameters),
                CandidateEvaluators.Find(one.Evaluator)!.Version,
                Registered,
                null,
                startedAt,
                null));
        }

        var appended = rows;

        foreach (var row in taken.Skip(rows.Count))
        {
            var id = await AppendAsync(
                connection, appended, row.Candidate, row.Rule, row.Test, row.Evaluator, row.Parameters,
                row.EvaluatorVersion, row.Event, row.Retires, startedAt, row.Evidence, cancellation);

            appended = [.. appended, row with { Id = id }];
        }

        await alongside(connection, transaction, cancellation);

        var detail = FormattableString.Invariant(
            $"retired {standing.Length} and registered {family.Count} at one instant, family of {CandidateFamily.In(CandidateFamily.Standing(appended, startedAt), Core.Families.SetupFamilies.Pullback).Count} of {CandidateFamily.Maximum}: retired ")
            + string.Join("; ", standing.Select(row => $"'{row.Candidate}'"))
            + "; registered "
            + string.Join("; ", family.Select(one => $"'{one.Candidate}'"))
            + $"; on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, taken.Count - rows.Count, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, null, detail);
    }

    // A retirement and the registration that replaces it at one instant, with the caller's own write in
    // the same transaction, or none of the three. What opening a filter version writes when the live
    // filter's candidate stands: the new settings are a new candidate, and the version they open is the
    // caller's row, so the register and the version can never disagree about which settings are live.
    // see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record
    public async Task<RegistrationOutcome> ReplaceAsync(
        string retire,
        Registration with,
        string evidence,
        Func<SqliteConnection, SqliteTransaction, CancellationToken, Task> alongside,
        string runId,
        CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var rows = await RowsAsync(connection, cancellation);

        if (RetirementRefusal(rows, retire, evidence, startedAt, ShortlistSeries.Reasons) is { } refusal)
        {
            await transaction.RollbackAsync(cancellation);
            await RecordAsync(connection, runId, startedAt, Refused, 0, refusal, cancellation);

            return new RegistrationOutcome(Refused, null, refusal);
        }

        var standing = rows.Last(row => row.Event == CandidateFamily.Registered
            && string.Equals(row.Candidate, retire, StringComparison.Ordinal));

        // The registration is judged against the register as it will stand once the retirement is in it.
        var afterRetiring = rows
            .Append(new RegisterRow(
                rows.Count == 0 ? 1 : rows.Max(row => row.Id) + 1,
                retire, standing.Rule, standing.Test, standing.Evaluator, standing.Parameters, standing.EvaluatorVersion,
                Retired, retire, startedAt, evidence))
            .ToArray();

        if ((Unstated(with.Rule, with.Test) ?? Refusal(afterRetiring, with.Candidate, with.Evaluator, with.Parameters, startedAt)) is { } refused)
        {
            await transaction.RollbackAsync(cancellation);

            var said = $"'{with.Candidate}' was refused, so '{retire}' was not retired either: {refused}";

            await RecordAsync(connection, runId, startedAt, Refused, 0, said, cancellation);

            return new RegistrationOutcome(Refused, null, said);
        }

        var retired = await AppendAsync(
            connection, rows, retire, standing.Rule, standing.Test, standing.Evaluator, standing.Parameters,
            standing.EvaluatorVersion, Retired, retires: retire, startedAt, evidence, cancellation);

        var carried = CandidateEvaluators.Find(with.Evaluator)!;
        var registered = await AppendAsync(
            connection, afterRetiring, with.Candidate, with.Rule, with.Test, with.Evaluator,
            CandidateEvaluator.Write(with.Parameters), carried.Version, Registered, retires: null, startedAt, evidence: null, cancellation);

        await alongside(connection, transaction, cancellation);

        var detail = $"retired '{retire}' as {retired} and registered '{with.Candidate}' as {registered} at one instant, on the evidence: {evidence}";

        await RecordAsync(connection, runId, startedAt, Registered, 2, detail, cancellation);
        await transaction.CommitAsync(cancellation);

        return new RegistrationOutcome(Registered, registered, detail);
    }

    // Why a retirement is refused, or null. A candidate standing registered is retired
    // whatever the live reasons carry, so a promoted candidate can leave the family.
    // see: A live reason is added or retired only by a change to section 11 and the code together, and the register holds candidates alone
    public static string? RetirementRefusal(
        IReadOnlyList<RegisterRow> rows,
        string candidate,
        string evidence,
        DateTimeOffset at,
        IReadOnlyCollection<string> liveReasons)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return $"'{candidate}' is not retired on no evidence. A retirement states the figures that produced it.";
        }

        if (CandidateFamily.StandsAt(rows, candidate, at))
        {
            return null;
        }

        return LiveReasonRefusal(candidate, liveReasons)
            ?? $"'{candidate}' does not stand registered, so there is nothing to retire. A retirement " +
               "names a candidate the register holds, and one naming nothing would leave the divisor " +
               "reading as though something had been withdrawn.";
    }

    // A registration with no rule or no test is a row that does not say what was registered.
    public static string? Unstated(string rule, string test) =>
        string.IsNullOrWhiteSpace(rule) || string.IsNullOrWhiteSpace(test)
            ? "a registration states its rule and its test, and a row missing either does not say what was registered."
            : null;

    public static string? LiveReasonRefusal(string candidate) => LiveReasonRefusal(candidate, ShortlistSeries.Reasons);

    // A live reason's name, refused as a registration and, where it does not stand registered,
    // as a retirement: a live reason is section 11's and the code's, never a register row.
    // see: A live reason is added or retired only by a change to section 11 and the code together, and the register holds candidates alone
    public static string? LiveReasonRefusal(string candidate, IReadOnlyCollection<string> liveReasons) =>
        liveReasons.Contains(candidate.Trim(), StringComparer.OrdinalIgnoreCase)
            ? $"'{candidate}' is a live reason, which is not a row in the register. A live reason is retired " +
              "only by a change to section 11 and the code's reasons together, once its record holds " +
              FormattableString.Invariant($"{ReasonVerdict.MinimumBeforeALiveReasonIsRetired} resolved setups, ") +
              "and a candidate under its name would give that name two meanings."
            : null;

    // From 23.10's second part the hooks a swing filter rule states that its night does not read, none where it states only a
    // plan, which the night keeps every swing filter rule's picks under. The page's list reads the members the filter passed
    // with its market gate read, in the order and under the exit an approval stores for the S&P 500's pullback, and a variant
    // keeps its own in the list's own order on closes, so an exit, a condition, a score, the exposure, a ranking or the
    // expected-value order stated on a registration would be read by neither; the per-rule test walks the pullback's graded
    // exposure and its standing target beside its live rule, unregistered. From the January pin move a variant's night reads as
    // well its time limit, its cap a night and the reward check on its traded plan.
    // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
    // see: Each price family's time limit and cap a night are registered settings, today's where a rule states none
    public static string? SwingHooksUnread(EquityBrief.Core.Loop.RuleHooks hooks) =>
        (hooks with { Plan = null, TimeLimit = null, PerNight = null, RewardTraded = null }).IsOff
            ? null
            : "a swing filter rule states a plan, a time limit, a cap a night and the reward check on its traded plan alone, its list's order and exit being the ones an approval stores for the S&P 500's pullback";

    // The hooks a dip rule states that its night does not read: the dip sells on its own exit and names no one price its
    // whole sells at, so the reward check on the traded plan reads nothing of it.
    public static string? DipHooksUnread(EquityBrief.Core.Loop.RuleHooks hooks) =>
        hooks.RewardTraded is null ? null : "the dip's night reads no reward check on the traded plan, its sale naming no one price it takes the whole at";

    // A Quality version ranking by a book's line states in its rule's words what the line does, as its page draws them, so it
    // is not read as the family's own book in a new order; a line the hooks cannot read is refused by the refusal below.
    // see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today
    public static string? BookWordsRefusal(string rule, string evaluator, IReadOnlyDictionary<string, double> parameters)
    {
        if (CandidateEvaluators.Find(evaluator) is not QualityCandidate)
        {
            return null;
        }

        try
        {
            return EquityBrief.Core.Loop.BookHook.Of(parameters) is { Ranks: true } line && !rule.Contains(line.PartsWords, StringComparison.Ordinal)
                ? $"'{evaluator}' is registered with a book's line ranking by its own readings, and its rule's words state what the line does, as its page draws them: {line.PartsWords}."
                : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // Why a registration is refused, or null. Apart from the write so the check
    // reads the same reader the registrar does rather than a copy of it, and so
    // each refusal can be put to it over constructed rows.
    public static string? Refusal(
        IReadOnlyList<RegisterRow> rows,
        string candidate,
        string evaluator,
        IReadOnlyDictionary<string, double> parameters,
        DateTimeOffset at)
    {
        if (LiveReasonRefusal(candidate) is { } live)
        {
            return live;
        }

        if (CandidateFamily.StandsAt(rows, candidate, at))
        {
            return
                $"'{candidate}' already stands registered. A registered candidate is never edited: " +
                "register a new candidate and retire this one, which leaves both rows in the register " +
                "and the divisor counting what was actually tried.";
        }

        var carried = CandidateEvaluators.Find(evaluator);

        if (carried is null)
        {
            return
                $"no evaluator named '{evaluator}' is carried by the code. The register says what will " +
                $"run rather than describing it, so a name nothing implements is refused here rather " +
                $"than on the first night that tried to run it. Carried: {string.Join(", ", CandidateEvaluators.Names)}.";
        }

        // A family rule whose trades are walked one at a time may state the engines' hooks beside its own parameters,
        // each off where it is not stated, and from 21.4 so may the dip's rule, as the swing rules do, and a book's rule
        // its conditions and its score alone; an S&P 400's or 600's heavyweights book reads none but a book's line, so its
        // other hooks are refused as any parameter it does not read is. From 23.10's second part the S&P 500's swing filter
        // states the hook its night keeps a pick under, the plan, and the S&P 500's heavyweight book a book's.
        // see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again
        // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
        var hooked = carried is FamilyRuleEvaluator and not IndexHeavyweightCandidate || carried is SwingFilterRule or SectorHeavyweightCandidate;

        // The S&P 400's and 600's heavyweights step takes the parts of a book's line the S&P 500's does but the half, which
        // their holdings do not carry.
        // see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today
        var booked = carried is IndexHeavyweightCandidate;

        if (booked)
        {
            try
            {
                if (EquityBrief.Core.Loop.BookHook.Of(parameters) is { } line && (line.Ranks || line.Holds is not null || line.Exit is { Half: true }))
                {
                    return $"'{evaluator}' is registered with parts of a book's line its step does not read: the S&P 400's and 600's heavyweights step reads the stop, the take-profit without the half and the reshuffle.";
                }
            }
            catch (ArgumentException refused)
            {
                return $"'{evaluator}' is registered with a book's line that cannot be read: {refused.Message}";
            }
        }

        if (hooked)
        {
            try
            {
                var hooks = EquityBrief.Core.Loop.RuleHooks.Of(parameters);

                if (carried is QualityCandidate or ImprovingCandidate or SectorHeavyweightCandidate && !hooks.AreABooks)
                {
                    return $"'{evaluator}' is registered with hooks a book does not read: {EquityBrief.Core.Loop.RuleHooks.NotABooks}.";
                }

                if (carried is not (QualityCandidate or ImprovingCandidate or SectorHeavyweightCandidate) && hooks.Book is not null)
                {
                    return $"'{evaluator}' is registered with a book's line, which only a book's rule reads.";
                }

                // The Fundamentals and heavyweights steps take the parts of a book's line that fit them, and a line ranking by its
                // own readings runs on the Quality step's ranking alone.
                // see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today
                if (carried is ImprovingCandidate or SectorHeavyweightCandidate && hooks.Book is { } line && (line.Ranks || line.Holds is not null || (carried is ImprovingCandidate && line.Reshuffle is not null)))
                {
                    return $"'{evaluator}' is registered with parts of a book's line its step does not read: the Fundamentals step reads the stop and the take-profit, the heavyweights' step those and the reshuffle, and a line ranking by its own readings is registered on the Quality step.";
                }

                if (carried is SwingFilterRule && SwingHooksUnread(hooks) is { } unread)
                {
                    return $"'{evaluator}' is registered with hooks the swing filter's night does not read: {unread}.";
                }

                if (carried is DipCandidate && DipHooksUnread(DipCandidate.HooksOf(parameters)) is { } dipUnread)
                {
                    return $"'{evaluator}' is registered with hooks the dip's night does not read: {dipUnread}.";
                }
            }
            catch (ArgumentException refused)
            {
                return $"'{evaluator}' is registered with hooks that cannot be read: {refused.Message}";
            }
        }

        // A family rule's optional parameters, each off where it is not stated, from 20.4 the reading version a drift
        // rule's tone condition reads, which is a whole number from 1 where it is stated.
        // see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn
        IReadOnlyList<string> optional = [.. ReleaseTone.OptionalOf(carried), .. QualityCandidate.OptionalOf(carried)];

        if (optional.Contains(ReleaseTone.VersionParameter, StringComparer.Ordinal)
            && parameters.TryGetValue(ReleaseTone.VersionParameter, out var version)
            && (version < 1 || version != Math.Floor(version)))
        {
            return FormattableString.Invariant($"'{evaluator}' is registered at reading version {version}, which names no version: a reading version is a whole number from 1, and a rule reading none states none.");
        }

        var given = parameters.Keys
            .Where(name => (!hooked || !EquityBrief.Core.Loop.RuleHooks.IsHook(name)) && (!booked || !EquityBrief.Core.Loop.BookHook.IsParameter(name)) && !optional.Contains(name, StringComparer.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        var wanted = carried.Parameters.OrderBy(name => name, StringComparer.Ordinal).ToArray();

        if (!given.SequenceEqual(wanted, StringComparer.Ordinal))
        {
            return
                $"'{evaluator}' is registered with [{string.Join(", ", given)}] and reads " +
                $"[{string.Join(", ", wanted)}]. A registration whose parameters the evaluator does not " +
                "read is a row that does not say what will run.";
        }

        // A value no comparison can be made against fires on every name-night or on none.
        var notFinite = parameters
            .Where(pair => !double.IsFinite(pair.Value))
            .Select(pair => pair.Key)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        if (notFinite.Length > 0)
        {
            return
                $"'{evaluator}' is registered with [{string.Join(", ", notFinite)}] at a value that is not a finite " +
                "number. A condition compared against one fires on every name-night or on none, which is a row " +
                "that does not say what will run.";
        }

        // A setup family's own rules alone, since each family's correction divides by its own; from 21.5 a rule a change
        // replaced that runs on in the background counted outside the nine, which its correction still counts.
        // see: Each setup family's correction for luck counts its own rules alone, at most nine a family
        // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
        var family = CandidateFamily.SetupFamilyOf(evaluator);
        var standing = CandidateFamily.In(CandidateFamily.Standing(rows, at), family).Count(row => !FamilyRecords.IsBackground(row.Candidate));

        return standing >= CandidateFamily.Maximum
            ? FormattableString.Invariant(
                $"{standing} candidates of the {family} family already stand registered, which is the maximum family of ")
                + FormattableString.Invariant($"{CandidateFamily.Maximum}. ")
                + "Retire one before registering another, because the threshold is divided by the family "
                + "and a family that grows without bound is a correction that stops correcting."
            : null;
    }

    public async Task<IReadOnlyList<RegisterRow>> RowsAsync(CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return await RowsAsync(connection, cancellation);
    }

    static async Task<IReadOnlyList<RegisterRow>> RowsAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = ReadRegister;

        var rows = new List<RegisterRow>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            rows.Add(new RegisterRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                DateTimeOffset.ParseExact(reader.GetString(9), "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                reader.IsDBNull(10) ? null : reader.GetString(10)));
        }

        return rows;
    }

    static async Task<long> AppendAsync(
        SqliteConnection connection,
        IReadOnlyList<RegisterRow> rows,
        string candidate,
        string rule,
        string test,
        string evaluator,
        string parameters,
        string version,
        string @event,
        string? retires,
        DateTimeOffset at,
        string? evidence,
        CancellationToken cancellation)
    {
        // One past the highest id the register holds, read in the connection that writes it, which the one-writer rule makes safe.
        var id = rows.Count == 0 ? 1 : rows.Max(row => row.Id) + 1;

        await using var command = connection.CreateCommand();

        command.CommandText = Append;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$candidate", candidate);
        command.Parameters.AddWithValue("$rule", rule);
        command.Parameters.AddWithValue("$test", test);
        command.Parameters.AddWithValue("$evaluator", evaluator);
        command.Parameters.AddWithValue("$parameters", parameters);
        command.Parameters.AddWithValue("$evaluator_version", version);
        command.Parameters.AddWithValue("$event", @event);
        command.Parameters.AddWithValue("$retires", (object?)retires ?? DBNull.Value);
        command.Parameters.AddWithValue("$registered_at", at.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$evidence", (object?)evidence ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellation);

        return id;
    }

    // A refusal the verb reaches before the registrar does, recorded as the registrar's own are.
    public async Task RecordRefusalAsync(string runId, string refusal, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await RecordAsync(connection, runId, clock.UtcNow, Refused, 0, refusal, cancellation);
    }

    // A row under the stage, or, where a run registers or retires several rules, under the stage with the rule it names,
    // so each holds a row of its own under the run.
    async Task RecordAsync(
        SqliteConnection connection,
        string runId,
        DateTimeOffset startedAt,
        string outcome,
        int written,
        string detail,
        CancellationToken cancellation,
        string? subject = null)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = AppendRun;
        command.Parameters.AddWithValue("$run_id", runId);
        command.Parameters.AddWithValue("$stage", subject is null ? Stage : Stage + ": " + subject);
        command.Parameters.AddWithValue("$started_at", startedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$ended_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$outcome", outcome);
        command.Parameters.AddWithValue("$rows_written", written);
        command.Parameters.AddWithValue("$detail", detail);

        await command.ExecuteNonQueryAsync(cancellation);
    }
}
