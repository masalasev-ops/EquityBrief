using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Candidates;

// Each strategy's test read after a night against its rule, off the accounts the pages draw, and stopped where its own rule says it is
// done: it made its rule's own trades for three months, or it cannot finish enough trades within a year of its start. A monthly strategy's
// is looked at once, after its twelve months. Those stopped are told in one phone message, and each says why on the older versions page.
// Without the word it says what it would stop and writes nothing. While a night runs it reads nothing, and the next run does.
// see: A test stops by itself once it has made its rule's own trades for three months or cannot reach enough trades within a year
public static class TestEndingsRun
{
    public const string Stage = "tests-end";

    public const string Word = "--word";

    public const string Title = "Tests that stopped by themselves";

    // The night a run read, off the runs that ended well, so a look a night asks for is taken once.
    const string LastRead = "SELECT MAX(substr(run_id, 11, 8)) FROM run_log WHERE stage = 'tests-end' AND outcome = 'ok';";

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run, $stage, $started, $ended, $outcome, $rows, 0, 0, '0', $detail);";

    sealed record Ending(string Candidate, string Who, string Name, string Why);

    public static async Task<int> RunAsync(IClock clock, string databaseFile, string dataRoot, IPhoneMessageFeed phone, bool word, TextWriter output, CancellationToken cancellation = default)
    {
        if (NightLock.Holder(dataRoot) is not null)
        {
            await output.WriteLineAsync($"{Stage}: a night is running, so the tests are read by the next off-peak run");

            return 0;
        }

        if (await PicksProofKeeper.NewestNightAsync(databaseFile, cancellation) is not { } night)
        {
            await output.WriteLineAsync($"{Stage}: no night is stored, so no test was read");

            return 0;
        }

        var started = clock.UtcNow;
        var (read, endings) = await ReadAsync(clock, databaseFile, dataRoot, night, await LastReadAsync(databaseFile, cancellation), cancellation);

        foreach (var ending in endings)
        {
            await output.WriteLineAsync($"  {ending.Who}: {ending.Name}. {ending.Why}");
        }

        var goes = FormattableString.Invariant($"{read - endings.Count} of {read} test(s) go on after the night of {night:yyyy-MM-dd}");

        if (!word)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: {goes} and {endings.Count} would stop, and nothing was written. Give '{Word}' to stop them."));

            return 0;
        }

        var runId = string.Create(CultureInfo.InvariantCulture, $"{Stage}-{night:yyyyMMdd}-{started.UtcDateTime:yyyyMMddTHHmmssZ}");
        string? sent = null;

        if (endings.Count > 0)
        {
            var outcome = await new CandidateRegistrar(clock, databaseFile).StopTestsAsync([.. endings.Select(one => new TestToStop(one.Candidate, one.Why))], byItself: true, runId, cancellation);

            if (outcome.Outcome != CandidateRegistrar.TestsStopped)
            {
                await LogAsync(databaseFile, runId, started, clock.UtcNow, "failed", 0, outcome.Detail, cancellation);
                await output.WriteLineAsync($"{Stage}: {outcome.Detail}");

                return 1;
            }

            sent = await PhoneMessages.SendAsync(phone, Title, Message(endings), cancellation);
        }

        // The run log counts them and names none, as the page of older versions alone names a stopped test.
        var detail = FormattableString.Invariant($"{goes} and {endings.Count} stopped by their own rule{PhoneMessages.After(sent)}");

        await LogAsync(databaseFile, runId, started, clock.UtcNow, "ok", endings.Count, detail, cancellation);
        await output.WriteLineAsync($"{Stage}: {detail}");

        return 0;
    }

    static string Message(IReadOnlyList<Ending> endings) =>
        string.Join("\n\n", endings.Select(one => $"{one.Who}: {one.Name}.\n{one.Why}"))
        + "\n\nWhat " + (endings.Count == 1 ? "it holds is" : "they hold is") + " sold at the next open. " + (endings.Count == 1 ? "Its record is" : "Their records are") + " on the Older versions page.";

    // Every strategy's test read, and those that end.
    static async Task<(int Read, IReadOnlyList<Ending> Endings)> ReadAsync(IClock clock, string databaseFile, string dataRoot, DateOnly night, DateOnly? last, CancellationToken cancellation)
    {
        var (reads, settings) = (new PaperReads(databaseFile), PaperFiguresRun.SettingsOf(dataRoot));
        var register = await reads.RegisteredCandidatesAsync();
        var named = register.Select(row => row.Candidate).Distinct(StringComparer.Ordinal).ToLookup(RuleRegister.Slug, StringComparer.Ordinal);
        var strategies = EverythingRunning.Of(register, clock.UtcNow);
        var endings = new List<Ending>();
        var read = 0;

        foreach (var index in PaperFiguresRun.Indices)
        {
            var rules = strategies.Select(one => (one.Strategy, Rule: one.Rules.FirstOrDefault(rule => rule.Index == index))).Where(one => one.Rule is { Tests.Count: > 0 }).ToArray();

            if (rules.Length == 0)
            {
                continue;
            }

            cancellation.ThrowIfCancellationRequested();

            var name = OwnStepCandidate.NameOf(index);
            var large = index == QualityRule.LargeIndex;
            var worked = await PaperWork.WorkAsync(reads, index, name, large, night, settings);

            foreach (var (strategy, rule) in rules)
            {
                foreach (var test in rule!.Tests)
                {
                    read++;

                    var why = test.Since is not { } from || rule.Since is not { } ruleFrom ? null
                        : SetupNames.Books.Contains(strategy, StringComparer.Ordinal) ? await AfterItsYearAsync(reads, worked, index, name, strategy, test.Key, from, night, last)
                        : TestEndings.WhyOf(from, ruleFrom, night, EverythingRunning.WalkOf(worked, test), EverythingRunning.WalkOf(worked, strategy), settings.Size);

                    if (why is not null)
                    {
                        endings.Add(new Ending(named[test.Key].Single(), SetupNames.WhoOf(strategy, name), test.Line.Name, why));
                    }
                }
            }
        }

        return (read, endings);
    }

    // A monthly strategy's test at its one look, judged on what both had done by then; none before that night, after a run has read it, or
    // where its strategy has no rule running on the index to be judged beside.
    static async Task<string?> AfterItsYearAsync(PaperReads reads, PaperWorked worked, string index, string name, string strategy, string key, DateOnly from, DateOnly night, DateOnly? last)
    {
        if (TestEndings.LookOf(from, await reads.SessionsFromAsync(from.AddMonths(PromotionRule.Months))) is not { } look
            || look > night
            || last >= look)
        {
            return null;
        }

        var (rules, years) = await reads.RuleTestsAsync(index);

        return PromotionCases.Rows(index, name, worked.Sources, worked.Views, worked.Sessions, years, look, longRules: rules)
            .Where(row => row.Family == strategy)
            .SelectMany(row => row.Variants)
            .FirstOrDefault(one => one.Variant == key) is { } judged
                ? TestEndings.AfterItsYear(judged.Conditions)
                : null;
    }

    static async Task<DateOnly?> LastReadAsync(string databaseFile, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = LastRead;

        return await select.ExecuteScalarAsync(cancellation) is string day && DateOnly.TryParseExact(day, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night) ? night : null;
    }

    static async Task LogAsync(string databaseFile, string runId, DateTimeOffset started, DateTimeOffset ended, string outcome, int rows, string? detail, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = InsertRun;
        command.Parameters.AddWithValue("$run", runId);
        command.Parameters.AddWithValue("$stage", Stage);
        command.Parameters.AddWithValue("$started", started.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$ended", ended.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$outcome", outcome);
        command.Parameters.AddWithValue("$rows", rows);
        command.Parameters.AddWithValue("$detail", (object?)detail ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellation);
    }
}
