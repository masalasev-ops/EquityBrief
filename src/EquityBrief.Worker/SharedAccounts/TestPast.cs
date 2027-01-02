using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
using EquityBrief.Core.Verdicts;
using EquityBrief.Data;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.SharedAccounts;

// A new test's result on past prices before it may start: the rule it would be a test of and the same rule with the test's change, each
// walked over the long history as its own account buys and sells, in the same runs with the orders of a day taken in an order drawn by
// chance, beside the index's fund over the same days. Each half of it is one row that stays. By hand alone, and it starts nothing.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
// see: A new test is worked on past prices in the same 200 runs as its rule, and starts only where that result stands beside the rule's settings now
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public sealed class TestPast(IClock clock, string databaseFile, string dataRoot, TextWriter output) : IComponent
{
    public const string Verb = "test-past";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.TestPast, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
            .. SharedAccountTest.Access.Stores,
            new StoreTouch(Store.Survivor, Touch.Read),
            new StoreTouch(Store.SurvivorState, Touch.Read),
        ],
        Feeds: []);

    const string Insert = @"
        INSERT INTO test_past (
            evaluator, index_code, family, settings, rule_settings, half, worked_at, from_session, to_session, runs,
            rule_middle, rule_low, rule_high, rule_trades, test_middle, test_low, test_high, test_trades, ahead, fund_end, run_id)
        VALUES (
            $evaluator, $index_code, $family, $settings, $rule_settings, $half, $worked_at, $from_session, $to_session, $runs,
            $rule_middle, $rule_low, $rule_high, $rule_trades, $test_middle, $test_low, $test_high, $test_trades, $ahead, $fund_end, $run_id);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows, 0, 0, '0', $detail);";

    // One rule walked over the long history at one setting: each half it was walked over and the index's fund over every session.
    public sealed record Walked(IReadOnlyList<SharedHalf> Halves, IReadOnlyList<(DateOnly Session, decimal Close)> Fund);

    // The ideas waiting for the operator's yes worked one after another, or the one named, each rule walked once for all of its ideas.
    // An idea whose result stands for its rule's settings as they are now is not worked again.
    public async Task<int> RunAsync(long? idea, CancellationToken cancellation = default)
    {
        var desk = new SurvivorDesk(clock, databaseFile);
        var asked = idea is { } one ? [one] : await desk.WaitingIdsAsync(cancellation);
        var rules = new Dictionary<(string Index, string Family), Walked>();
        var refused = 0;

        if (asked.Count == 0)
        {
            output.WriteLine($"{Verb}: no idea waits for a yes, so nothing was worked.");
        }

        foreach (var id in asked)
        {
            var (test, why) = await desk.TestOfAsync(id, cancellation);

            if (test is null)
            {
                output.WriteLine(FormattableString.Invariant($"{Verb}: idea {id} was not worked: {why}."));
                refused++;

                continue;
            }

            if ((await new PaperReads(databaseFile).TestPastsAsync()).Any(past => past.Is(test)))
            {
                output.WriteLine(FormattableString.Invariant($"{Verb}: idea {id} is worked already beside its rule's settings as they are now."));

                continue;
            }

            refused += await WorkAsync(test, rules, FormattableString.Invariant($"idea {id}"), cancellation) ? 0 : 1;
        }

        return refused == 0 ? 0 : 1;
    }

    // A running rule with the settings given moved, each as its name and its number: the result a test typed by hand needs before it may
    // be registered.
    public async Task<int> RunMovedAsync(string rule, IReadOnlyList<string> moves, CancellationToken cancellation = default)
    {
        var register = await new PaperReads(databaseFile).RegisteredCandidatesAsync();

        if (RunningSettings.RuleNamed(register, clock.UtcNow, rule) is not { } running)
        {
            output.WriteLine($"{Verb}: '{rule}' is no rule that runs now.");

            return 1;
        }

        var settings = new Dictionary<string, double>(CandidateEvaluator.Read(running.Live.Parameters), StringComparer.Ordinal);

        foreach (var move in moves)
        {
            if (move.Split('=', 2) is not [{ Length: > 0 } name, var given] || !double.TryParse(given, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                output.WriteLine($"{Verb}: '{move}' is not a setting's name and its number.");

                return 2;
            }

            settings[name] = value;
        }

        var test = NewTest.Of(running.Index, running.Strategy, running.Live, settings);

        if (test.Settings == test.RuleSettings)
        {
            output.WriteLine($"{Verb}: nothing given moves '{rule}', so there is no test to work.");

            return 2;
        }

        return await WorkAsync(test, [], $"'{rule}' with {moves.Count} setting(s) moved", cancellation) ? 0 : 1;
    }

    // One test worked and stored, its rule walked first where no idea before it asked for the same rule.
    public async Task<bool> WorkAsync(NewTest test, Dictionary<(string Index, string Family), Walked> rules, string named, CancellationToken cancellation)
    {
        var began = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Verb}-{began.UtcDateTime:yyyyMMddTHHmmssZ}");

        async Task<Walked?> Read(string settings)
        {
            await HandRuns.GiveWayAsync(dataRoot, Verb, output, cancellation: cancellation);

            return await WalkedAsync(test.Index, test.Family, test.Live with { Parameters = settings }, cancellation);
        }

        if (!rules.TryGetValue((test.Index, test.Family), out var rule))
        {
            if (await Read(test.RuleSettings) is not { } own)
            {
                output.WriteLine($"{Verb}: {named} was not worked: the store holds no long history of {test.Index}.");

                return false;
            }

            rules[(test.Index, test.Family)] = rule = own;
        }

        if (await Read(test.Settings) is not { } changed)
        {
            return false;
        }

        var results = Results(rule, changed, VerdictSums.Account, output.WriteLine);

        await StoreAsync(test, results, runId, began, cancellation);

        foreach (var half in results)
        {
            output.WriteLine(FormattableString.Invariant($"{Verb}: {named}, {half.From:yyyy-MM-dd} to {half.To:yyyy-MM-dd}: the rule became ${half.Rule.Middle:N0}, the test ${half.Test.Middle:N0}, the fund ${half.FundEnd:N0}; the test ended ahead in {half.Ahead} of {half.Rule.Count} runs"));
        }

        output.WriteLine(FormattableString.Invariant($"{Verb}: {named} worked in {(clock.UtcNow - began).TotalMinutes:N0} minutes."));

        return results.Count > 0;
    }

    // Each half both were walked over: the runs of the two accounts, how many of them the test ended ahead in, and the fund.
    public static IReadOnlyList<TestPastHalf> Results(Walked rule, Walked test, AccountSettings account, Action<string> progress)
    {
        var results = new List<TestPastHalf>();

        foreach (var half in rule.Halves)
        {
            if (test.Halves.FirstOrDefault(one => one.Half == half.Half) is not { } other)
            {
                continue;
            }

            if ((half.Why ?? other.Why) is { } why)
            {
                progress($"{Verb}: {half.Half} was not walked: {why}");

                continue;
            }

            DateOnly[] sessions = [.. half.Sessions.Concat(other.Sessions).Distinct().Order()];

            if (sessions.Length == 0)
            {
                continue;
            }

            var (own, changed) = (new Laid(half), new Laid(other));
            var runs = PairedRuns.Of(own.Orders, changed.Orders, (orders, tested) => SharedAccount.Walk(account, orders, sessions, (tested ? changed : own).Close, SharedCash.AsTheAccounts));
            var fund = VerdictSums.FundValues(sessions, rule.Fund, account.Size);

            results.Add(new TestPastHalf(
                half.Half,
                sessions[0],
                sessions[^1],
                SharedRuns.Of(runs.Select(run => run.Rule)),
                Middle(runs.Select(run => run.RuleTrades)),
                SharedRuns.Of(runs.Select(run => run.Test)),
                Middle(runs.Select(run => run.TestTrades)),
                runs.Count(run => run.Test > run.Rule),
                fund.Count > 0 ? fund[^1].Value : 0m));
        }

        return results;
    }

    static int Middle(IEnumerable<int> counts)
    {
        int[] each = [.. counts.Order()];

        return each[each.Length / 2];
    }

    // One walk's orders and its stocks' closes.
    sealed class Laid
    {
        readonly Dictionary<(string Ticker, DateOnly Session), decimal> closes = [];

        public Laid(SharedHalf half)
        {
            foreach (var (ticker, held) in half.Closes)
            {
                foreach (var close in held)
                {
                    closes[(ticker, close.Session)] = close.Close;
                }
            }

            Orders =
            [
                .. half.Picks.Select(pick => pick.Trade()).OfType<PaperTrade>().Select(trade => new SharedOrder(trade, 0, SellsAtTheClose: PaperAccount.SellsAtTheClose(trade))),
            ];
        }

        public IReadOnlyList<SharedOrder> Orders { get; }

        public decimal? Close(SharedOrder order, DateOnly session) => closes.TryGetValue((order.Trade.Ticker, session), out var close) ? close : null;
    }

    // A rule at one setting walked as its running settings are, by the one walk the sums and the shared account read them from; none where
    // the store holds no long history of its index.
    async Task<Walked?> WalkedAsync(string index, string family, RegisterRow row, CancellationToken cancellation)
    {
        if (await VerdictWalks.LongReadAsync(clock, databaseFile, dataRoot, index, [row], output, cancellation) is not { } over)
        {
            return null;
        }

        var fund = (await over.LongHistory.SeriesOfAsync([PaperBooks.Fund(index)], over.Through, cancellation)).SelectMany(series => series.Closes).Select(one => (one.Session, Close: Statistic.ToPrice(one.Close))).ToArray();
        var halves = await SharedGather.HalvesOfAsync(over, index, family, row, output, cancellation);

        return new Walked([.. halves.Select(half => SharedGather.HalfOf(index, family, half, new Dictionary<string, string>(StringComparer.Ordinal), fund))], fund);
    }

    async Task StoreAsync(NewTest test, IReadOnlyList<TestPastHalf> results, string runId, DateTimeOffset began, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var half in results)
        {
            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = Insert;
            command.Parameters.AddWithValue("$evaluator", test.Live.Evaluator);
            command.Parameters.AddWithValue("$index_code", test.Index);
            command.Parameters.AddWithValue("$family", test.Family);
            command.Parameters.AddWithValue("$settings", test.Settings);
            command.Parameters.AddWithValue("$rule_settings", test.RuleSettings);
            command.Parameters.AddWithValue("$half", half.Half);
            command.Parameters.AddWithValue("$worked_at", Stamp(began));
            command.Parameters.AddWithValue("$from_session", Text(half.From));
            command.Parameters.AddWithValue("$to_session", Text(half.To));
            command.Parameters.AddWithValue("$runs", half.Rule.Count);
            command.Parameters.AddWithValue("$rule_middle", Money.ToStorage(half.Rule.Middle));
            command.Parameters.AddWithValue("$rule_low", Money.ToStorage(half.Rule.Low));
            command.Parameters.AddWithValue("$rule_high", Money.ToStorage(half.Rule.High));
            command.Parameters.AddWithValue("$rule_trades", half.RuleTrades);
            command.Parameters.AddWithValue("$test_middle", Money.ToStorage(half.Test.Middle));
            command.Parameters.AddWithValue("$test_low", Money.ToStorage(half.Test.Low));
            command.Parameters.AddWithValue("$test_high", Money.ToStorage(half.Test.High));
            command.Parameters.AddWithValue("$test_trades", half.TestTrades);
            command.Parameters.AddWithValue("$ahead", half.Ahead);
            command.Parameters.AddWithValue("$fund_end", Money.ToStorage(half.FundEnd));
            command.Parameters.AddWithValue("$run_id", runId);
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = AppendRun;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$stage", Verb);
            command.Parameters.AddWithValue("$started_at", Stamp(began));
            command.Parameters.AddWithValue("$ended_at", Stamp(clock.UtcNow));
            command.Parameters.AddWithValue("$outcome", results.Count > 0 ? "ok" : "stopped");
            command.Parameters.AddWithValue("$rows", results.Count);
            command.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{results.Count} half(s) of a new test's past result stored beside its rule and the fund, {SharedDraws.Draws} runs each"));
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
