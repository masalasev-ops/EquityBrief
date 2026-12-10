using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Core.Verdicts;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Paper;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// One line of a rule's sums: a half of its record or its live account, how it stood and why where it was not walked, each
// pick with what the account did with it, the half's record box figure and how many picks it is over, the account's walk
// from its size with its figures, and its index's fund held over the same sessions from the close before them with its own.
// see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock
public sealed record VerdictLine(
    string Index,
    string Family,
    string Half,
    string State,
    string? Why,
    IReadOnlyList<(VerdictPick Pick, PaperTaken? Taken)> Rows,
    double? RecordEdge,
    int Counted,
    decimal Start,
    PaperWalk? Walk,
    VerdictFigures Account,
    string Fund,
    IReadOnlyList<(DateOnly Session, decimal Value)> FundValues,
    VerdictFigures FundFigures)
{
    public const string Walked = "walked";

    public const string Rebuilding = "rebuilding";

    public const string NotWalked = "not walked";

    // The trades the account took, those it had no cash for, those it skipped for another reason, and the picks that were no
    // trade of it.
    public int Taken => Walk?.Taken ?? 0;

    public int NoCash => Walk?.Trades.Count(one => one.Skipped == PaperAccount.UnderTheCash) ?? 0;

    public int Skipped => Walk?.Trades.Count(one => one.Skipped is { } why && why != PaperAccount.UnderTheCash) ?? 0;

    public int NoTrade => Rows.Count(row => row.Pick.NoTrade is not null);

    // The picks the line lists: a half's every pick, and the live account's every trade.
    public int Picks => Half == VerdictHalf.Live ? Walk?.Trades.Count ?? 0 : Rows.Count;

    public static VerdictLine Unwalked(string index, string family, string half, string state, string why, decimal start) =>
        new(index, family, half, state, why, [], null, 0, start, null, new VerdictFigures([], null, null), PaperBooks.Fund(index), [], new VerdictFigures([], null, null));
}

// The bills a run read: every session's 3-month yield it works the weeks with, those new to the store, its requests to the
// Treasury, and what the Treasury refused where it refused a year.
public sealed record VerdictBills(
    IReadOnlyList<(DateOnly Session, double ThreeMonth)> All,
    IReadOnlyList<(DateOnly Session, double ThreeMonth)> Fresh,
    int Requests,
    string? Refused);

// What a sums run worked: its id, when it started, the newest session the store held, each line and the bills.
public sealed record VerdictRun(string RunId, DateTimeOffset Started, DateOnly Through, IReadOnlyList<VerdictLine> Lines, VerdictBills Bills);

// The verdict sums, a job of its own outside the night. It waits for the night, the AI stock picker, the picks proof, the site
// sweep, a fill check and the monthly run, whoever started them, before it begins and at each safe point between two lines;
// reads each session's Treasury bill, one request a year; walks the S&P 500's pullback over the long test's years to 2018
// where its index's long ledger has been rebuilt, over the plan's test from 2019, and as its live account, each as one account
// beside its index's fund over the same sessions; and stores every figure in one transaction with its row on the run log. The
// proof mode reads the store and the Treasury, writes no row, and writes the page under the data root that lists each figure
// with what it was worked from.
// see: The verdict sums run weekly and after each monthly run as a job of their own, and store every figure the pages draw
// see: Treasury bills are the three-month par yield the Treasury publishes, read a year a request into a table of their own
// see: A half of the long history reads being rebuilt until a sums run follows its index's long ledger rebuild
public sealed class VerdictSums(IClock clock, string databaseFile, string dataRoot, ITreasuryYieldFeed feed) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.TreasuryBill, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictTrade, Touch.Insert),
            new StoreTouch(Store.VerdictAccount, Touch.Insert),
            new StoreTouch(Store.VerdictWeek, Touch.Insert),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.LongBar, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.LongMarketBar, Touch.Read),
            new StoreTouch(Store.LoopRule, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: [Feed.TreasuryYield]);

    public const string Stage = VerdictWait.Verb;

    // The folder under the data root the proof pages are written in, a new file each run and none removed.
    public const string ProofFolder = "verdict-sums";

    // The rules the sums walk.
    public static IReadOnlyList<(string Index, string Family)> Rules { get; } = [(WalkForwardTester.LargeIndex, SetupFamilies.Pullback)];

    // The account each half is walked on: the example account Paper trading sizes on, whatever account the operator has saved,
    // at most a tenth of it in one stock.
    public static AccountSettings Account => AccountSettings.Example with { PositionCap = PaperAccount.AccountCap };

    // The first year a bill is asked for, the long ledger's first.
    public static int FirstBillYear => LongLedger.From.Year;

    const string HeldBills = "SELECT session_date, three_month FROM treasury_bill ORDER BY session_date;";

    // An index's long half is walked once a build of its long ledger on or after the day the corrections to the long history's
    // reader landed has been followed by a per-rule test over the long history of the rule's family, read as the record box
    // reads it.
    const string Rebuilt = @"
        SELECT EXISTS (
            SELECT 1 FROM loop_rule l
            WHERE l.history = 'long' AND l.standing = 'live' AND l.index_code = $index AND l.family = $family
            AND substr(l.run_id, length(l.run_id) - 15) > (
                SELECT MIN(substr(b.run_id, length(b.run_id) - 15)) FROM run_log b
                WHERE b.stage = 'ledger-build-long' AND b.outcome = 'ok' AND b.run_id LIKE 'ledger-build-long-' || $index || '-%'
                AND b.started_at >= $rebuilt_on));";

    // A fund's closes over a span, the stored daily closes first and their long history for a session they do not hold.
    const string FundCloses = @"
        SELECT session_date, close FROM market_bar WHERE series = $series AND session_date >= $from AND session_date <= $to
        UNION ALL
        SELECT session_date, close FROM long_market_bar WHERE series = $series AND session_date >= $from AND session_date <= $to
        AND session_date NOT IN (SELECT session_date FROM market_bar WHERE series = $series AND session_date >= $from AND session_date <= $to)
        ORDER BY session_date;";

    const string InsertBill = @"
        INSERT INTO treasury_bill (session_date, three_month, run_id) VALUES ($session_date, $three_month, $run_id)
        ON CONFLICT (session_date) DO NOTHING;";

    const string InsertAccount = @"
        INSERT INTO verdict_account (
            run_id, index_code, family, half, state, why, first_session, last_session, picks, counted, record_edge,
            taken, no_cash, skipped, no_trade, weeks, start_value, end_value, sharpe, fall, fall_high, fall_low, fall_back,
            fall_weeks, fund, fund_end_value, fund_sharpe, fund_fall, fund_fall_high, fund_fall_low, fund_fall_back,
            fund_fall_weeks, worked_at)
        VALUES (
            $run_id, $index_code, $family, $half, $state, $why, $first_session, $last_session, $picks, $counted, $record_edge,
            $taken, $no_cash, $skipped, $no_trade, $weeks, $start_value, $end_value, $sharpe, $fall, $fall_high, $fall_low, $fall_back,
            $fall_weeks, $fund, $fund_end_value, $fund_sharpe, $fund_fall, $fund_fall_high, $fund_fall_low, $fund_fall_back,
            $fund_fall_weeks, $worked_at);";

    const string InsertTrade = @"
        INSERT INTO verdict_trade (
            run_id, index_code, family, half, ordinal, ticker, listed, bought, sold, result, benchmark, edge, buy, stop, sale,
            share_count, taken, why)
        VALUES (
            $run_id, $index_code, $family, $half, $ordinal, $ticker, $listed, $bought, $sold, $result, $benchmark, $edge, $buy, $stop, $sale,
            $share_count, $taken, $why);";

    const string InsertWeek = @"
        INSERT INTO verdict_week (run_id, index_code, family, half, line, session_date, value, result, bill)
        VALUES ($run_id, $index_code, $family, $half, $line, $session_date, $value, $result, $bill);";

    const string AppendRun = @"
        INSERT INTO run_log (
            run_id, stage, started_at, ended_at, outcome,
            rows_written, model_calls, network_requests, spend, detail)
        VALUES (
            $run_id, $stage, $started_at, $ended_at, $outcome,
            $rows_written, 0, $network_requests, '0', $detail);";

    // A run: none where another sums run waits or runs; otherwise, once none of the runs it waits for is going, each line worked
    // and stored, or in the proof mode written to the proof page alone.
    public async Task<int> RunAsync(bool proof, TextWriter output, Func<TimeSpan, CancellationToken, Task>? wait = null, CancellationToken cancellation = default)
    {
        using var held = await VerdictWait.BeginAsync(dataRoot, output, wait, cancellation);

        if (held is null)
        {
            return 0;
        }

        var started = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Stage}-{started:yyyyMMddTHHmmssZ}");
        var through = await new SweepHistory(databaseFile).NewestSessionAsync(cancellation);
        var bills = await BillsAsync(proof, through, cancellation);

        void Progress(string line) => output.WriteLine(line);

        if (bills.Refused is { } refused)
        {
            Progress($"{Stage}: the Treasury refused a year, so a week with no bill draws no Sharpe ratio: {refused}");
        }

        var lines = new List<VerdictLine>();

        foreach (var (index, family) in Rules)
        {
            await held.SafePointAsync(cancellation);
            lines.Add(await LongLineAsync(index, family, started, bills.All, Progress, cancellation));

            await held.SafePointAsync(cancellation);
            lines.Add(Line(index, family, await VerdictWalks.RecentAsync(databaseFile, index, family, started, Progress, cancellation), await FundClosesAsync(index, cancellation), bills.All));

            await held.SafePointAsync(cancellation);
            lines.Add(await LiveLineAsync(index, family, through, bills.All));
        }

        var run = new VerdictRun(runId, started, through, lines, bills);

        await held.SafePointAsync(cancellation);

        if (proof)
        {
            Progress($"{Stage}: the proof page is written at {VerdictProof.Write(dataRoot, run)}; no row of the store was written");

            return 0;
        }

        var rows = await StoreAsync(run, cancellation);

        Progress(FormattableString.Invariant($"{Stage}: {rows} row(s) written under {runId}"));

        return 0;
    }

    // A half worked as an account on the example account from its first session, each pick with what the account did with it,
    // and its index's fund held over the same sessions.
    public static VerdictLine Line(string index, string family, VerdictHalf half, IReadOnlyList<(DateOnly Session, decimal Close)> fund, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        if (half.Why is { } why)
        {
            return VerdictLine.Unwalked(index, family, half.Half, VerdictLine.NotWalked, why, Account.Size);
        }

        var trades = half.Picks.Select(pick => pick.Trade(1)).ToArray();
        var walk = PaperAccount.Walk(
            Account,
            [.. trades.OfType<PaperTrade>()],
            half.Sessions,
            (ticker, session) => half.Closes.TryGetValue((ticker, session), out var close) ? close : null,
            oneHoldingFrom: DateOnly.MinValue);
        var taken = new Dictionary<PaperTrade, PaperTaken>(ReferenceEqualityComparer.Instance);

        foreach (var one in walk.Trades)
        {
            taken[one.Trade] = one;
        }

        var fundValues = FundValues(half.Sessions, fund, Account.Size);

        return new VerdictLine(
            index,
            family,
            half.Half,
            VerdictLine.Walked,
            null,
            [.. half.Picks.Select((pick, at) => (pick, trades[at] is { } trade && taken.TryGetValue(trade, out var took) ? took : null))],
            half.Edge,
            half.Counted,
            Account.Size,
            walk,
            VerdictArithmetic.Of(walk.Values, Account.Size, bills),
            PaperBooks.Fund(index),
            fundValues,
            VerdictArithmetic.Of(fundValues, Account.Size, bills));
    }

    // A fund held from the close before the first session given, at a size: each session's value the size times its close over
    // that close, a session it holds no close for standing at the session before; none where it holds no close by the first.
    public static IReadOnlyList<(DateOnly Session, decimal Value)> FundValues(IReadOnlyList<DateOnly> sessions, IReadOnlyList<(DateOnly Session, decimal Close)> fund, decimal size)
    {
        if (sessions.Count == 0)
        {
            return [];
        }

        var closes = new Dictionary<DateOnly, decimal>();

        foreach (var (session, close) in fund)
        {
            closes[session] = close;
        }

        var before = fund.LastOrDefault(one => one.Session < sessions[0] && one.Close > 0m);
        var from = before.Close > 0m ? before.Close : closes.GetValueOrDefault(sessions[0]);

        if (from <= 0m)
        {
            return [];
        }

        var values = new List<(DateOnly Session, decimal Value)>();
        var value = size;

        foreach (var session in sessions)
        {
            if (closes.TryGetValue(session, out var close) && close > 0m)
            {
                value = size * close / from;
            }

            values.Add((session, value));
        }

        return values;
    }

    // The bills the sums read: in a proof run every year from the long ledger's first to the newest session's asked of the
    // Treasury, and otherwise the bills stored, with each year that holds none and each from the newest stored one's on asked,
    // so a year read in part is read again; each session's 3-month yield to the newest session where the Treasury published one.
    async Task<VerdictBills> BillsAsync(bool proof, DateOnly through, CancellationToken cancellation)
    {
        IReadOnlyList<(DateOnly Session, double ThreeMonth)> held = proof ? [] : await HeldBillsAsync(cancellation);
        var heldSessions = held.Select(bill => bill.Session).ToHashSet();
        var before = feed.Requests;
        var read = new List<(DateOnly Session, double ThreeMonth)>();
        string? refused = null;

        foreach (var year in Enumerable.Range(FirstBillYear, Math.Max(0, through.Year - FirstBillYear + 1)))
        {
            if (held.Count > 0 && held.Any(bill => bill.Session.Year == year) && year < held[^1].Session.Year)
            {
                continue;
            }

            try
            {
                read.AddRange((await feed.YearAsync(year, cancellation))
                    .Where(yield => yield.ThreeMonth is not null && yield.Session <= through && !heldSessions.Contains(yield.Session))
                    .Select(yield => (yield.Session, yield.ThreeMonth!.Value)));
            }
            catch (Exception failure) when (failure is ProviderRefusal or FormatException || (failure is OperationCanceledException && !cancellation.IsCancellationRequested))
            {
                refused ??= FormattableString.Invariant($"{year}: ") + (failure is OperationCanceledException ? "the Treasury did not answer in time on any try" : failure.Message);
            }
        }

        (DateOnly Session, double ThreeMonth)[] fresh = [.. read.DistinctBy(bill => bill.Session).OrderBy(bill => bill.Session)];

        return new VerdictBills([.. held.Concat(fresh).OrderBy(bill => bill.Session)], fresh, feed.Requests - before, refused);
    }

    async Task<IReadOnlyList<(DateOnly Session, double ThreeMonth)>> HeldBillsAsync(CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = HeldBills;

        var bills = new List<(DateOnly Session, double ThreeMonth)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            bills.Add((Day(reader.GetString(0)), reader.GetDouble(1)));
        }

        return bills;
    }

    // The long half where its index's long ledger has been rebuilt; otherwise the half being rebuilt, none of its trades walked.
    async Task<VerdictLine> LongLineAsync(string index, string family, DateTimeOffset at, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills, Action<string> progress, CancellationToken cancellation)
    {
        if (!await RebuiltAsync(index, family, cancellation))
        {
            progress($"{Stage}: the {family} on {index} is not walked over the long history, which is being rebuilt");

            return VerdictLine.Unwalked(index, family, VerdictHalf.Long, VerdictLine.Rebuilding, "being rebuilt: no build of the long ledger since the long history's reader was corrected has been followed by a long test", Account.Size);
        }

        return Line(index, family, await VerdictWalks.LongAsync(databaseFile, index, family, at, progress, cancellation), await FundClosesAsync(index, cancellation), bills);
    }

    public async Task<bool> RebuiltAsync(string index, string family, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = Rebuilt;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$family", family);
        command.Parameters.AddWithValue("$rebuilt_on", LongLedger.RebuiltOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture) == 1;
    }

    // The rule's live account as Accounts walks it, from its first session, on the account the operator saved or the example
    // one, with the figures once its weeks reach the live line's wait.
    async Task<VerdictLine> LiveLineAsync(string index, string family, DateOnly night, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        var settings = PaperFiguresRun.SettingsOf(dataRoot);
        var worked = await PaperWork.WorkAsync(new PaperReads(databaseFile), index, OwnStepCandidate.NameOf(index), index == WalkForwardTester.LargeIndex, night, settings);

        if (worked.Views.FirstOrDefault(view => view.Family == family && view.Standing == PaperAccountView.Live) is not { Walk: { } walk })
        {
            return VerdictLine.Unwalked(index, family, VerdictHalf.Live, VerdictLine.NotWalked, "no live account of the rule has begun", settings.Size);
        }

        var fund = FundValues([.. walk.Values.Select(one => one.Session)], [.. worked.FundCloses.OrderBy(one => one.Key).Select(one => (one.Key, one.Value))], settings.Size);

        return new VerdictLine(
            index,
            family,
            VerdictHalf.Live,
            VerdictLine.Walked,
            null,
            [],
            null,
            0,
            settings.Size,
            walk,
            VerdictArithmetic.Of(walk.Values, settings.Size, bills, VerdictArithmetic.LiveLineWait),
            PaperBooks.Fund(index),
            fund,
            VerdictArithmetic.Of(fund, settings.Size, bills, VerdictArithmetic.LiveLineWait));
    }

    // The index's fund's closes from the first session the sums read to the newest.
    async Task<IReadOnlyList<(DateOnly Session, decimal Close)>> FundClosesAsync(string index, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = FundCloses;
        command.Parameters.AddWithValue("$series", PaperBooks.Fund(index));
        command.Parameters.AddWithValue("$from", LongLedger.From.AddDays(-14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", "9999-12-31");

        var closes = new List<(DateOnly Session, decimal Close)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            closes.Add((Day(reader.GetString(0)), Money.FromStorage(reader.GetString(1))));
        }

        return closes;
    }

    // Every line of the run in one transaction with its row on the run log: the bills new to the store, each line's account, and
    // each half's picks and each line's weeks for the newest run alone.
    async Task<int> StoreAsync(VerdictRun run, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var rows = 0;
        var workedAt = Instant(clock.UtcNow);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        async Task<int> ExecuteAsync(string statement, params (string Name, object? Value)[] parameters)
        {
            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = statement;

            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            }

            return await command.ExecuteNonQueryAsync(cancellation);
        }

        foreach (var (session, threeMonth) in run.Bills.Fresh)
        {
            rows += await ExecuteAsync(InsertBill, ("$session_date", Text(session)), ("$three_month", threeMonth), ("$run_id", run.RunId));
        }

        foreach (var line in run.Lines)
        {
            var keys = new (string, object?)[] { ("$index_code", line.Index), ("$family", line.Family), ("$half", line.Half) };
            var values = line.Walk?.Values ?? [];
            var (fall, fundFall) = (line.Account.Fall, line.FundFigures.Fall);

            rows += await ExecuteAsync(
                InsertAccount,
                [
                    ("$run_id", run.RunId), .. keys, ("$state", line.State), ("$why", line.Why),
                    ("$first_session", values.Count > 0 ? Text(values[0].Session) : null),
                    ("$last_session", values.Count > 0 ? Text(values[^1].Session) : null),
                    ("$picks", line.Picks), ("$counted", line.Counted), ("$record_edge", line.RecordEdge),
                    ("$taken", line.Taken), ("$no_cash", line.NoCash), ("$skipped", line.Skipped), ("$no_trade", line.NoTrade),
                    ("$weeks", line.Account.Weeks.Count), ("$start_value", Money.ToStorage(line.Start)),
                    ("$end_value", values.Count > 0 ? Money.ToStorage(Value(values[^1].Value)) : null),
                    ("$sharpe", line.Account.Sharpe), ("$fall", fall?.Fall), ("$fall_high", Text(fall?.High)), ("$fall_low", Text(fall?.Low)),
                    ("$fall_back", Text(fall?.Back)), ("$fall_weeks", fall?.Weeks), ("$fund", line.Fund),
                    ("$fund_end_value", line.FundValues.Count > 0 ? Money.ToStorage(Value(line.FundValues[^1].Value)) : null),
                    ("$fund_sharpe", line.FundFigures.Sharpe), ("$fund_fall", fundFall?.Fall), ("$fund_fall_high", Text(fundFall?.High)),
                    ("$fund_fall_low", Text(fundFall?.Low)), ("$fund_fall_back", Text(fundFall?.Back)), ("$fund_fall_weeks", fundFall?.Weeks),
                    ("$worked_at", workedAt),
                ]);

            if (line.Half != VerdictHalf.Live)
            {
                for (var ordinal = 0; ordinal < line.Rows.Count; ordinal++)
                {
                    var (pick, taken) = line.Rows[ordinal];

                    rows += await ExecuteAsync(
                        InsertTrade,
                        [
                            ("$run_id", run.RunId), .. keys, ("$ordinal", ordinal), ("$ticker", pick.Ticker), ("$listed", Text(pick.Listed)),
                            ("$bought", Text(pick.Bought)), ("$sold", Text(pick.Sold)), ("$result", pick.Result), ("$benchmark", pick.Benchmark),
                            ("$edge", pick.Edge), ("$buy", Stored(pick.Buy)), ("$stop", Stored(pick.Stop)), ("$sale", Stored(pick.Sale)),
                            ("$share_count", taken?.Shares ?? 0L), ("$taken", TakenWords(pick, taken)), ("$why", pick.NoTrade ?? taken?.Skipped),
                        ]);
                }
            }

            foreach (var (name, weeks) in new[] { ("account", line.Account.Weeks), ("fund", line.FundFigures.Weeks) })
            {
                foreach (var week in weeks)
                {
                    rows += await ExecuteAsync(
                        InsertWeek,
                        [
                            ("$run_id", run.RunId), .. keys, ("$line", name), ("$session_date", Text(week.Session)),
                            ("$value", Money.ToStorage(Value(week.Value))), ("$result", week.Result), ("$bill", week.Bill),
                        ]);
                }
            }
        }

        await ExecuteAsync(
            AppendRun,
            ("$run_id", run.RunId), ("$stage", Stage), ("$started_at", Instant(run.Started)), ("$ended_at", Instant(clock.UtcNow)),
            ("$outcome", run.Bills.Refused is null ? "ok" : "partial"), ("$rows_written", rows), ("$network_requests", run.Bills.Requests),
            ("$detail", Detail(run)));

        await transaction.CommitAsync(cancellation);

        return rows;
    }

    // What the run page reads of a run: each line's state, its picks and what its account took, its weeks and the bills.
    public static string Detail(VerdictRun run) =>
        string.Join(
            "; ",
            run.Lines.Select(line => line.State != VerdictLine.Walked
                ? FormattableString.Invariant($"{line.Index} {line.Family} {line.Half}: {line.State}")
                : FormattableString.Invariant($"{line.Index} {line.Family} {line.Half}: {line.Picks} pick(s), {line.Taken} taken, {line.NoCash} with no cash, {line.Account.Weeks.Count} week(s)"))
                .Append(FormattableString.Invariant($"{run.Bills.Fresh.Count} bill(s) new from {run.Bills.Requests} request(s) to the Treasury"))
                .Append(run.Bills.Refused is { } refused ? "the Treasury refused " + refused : "the Treasury answered every year asked"));

    // How a pick stood in the account: taken, skipped for want of cash, skipped for another reason, or no trade of it.
    public static string TakenWords(VerdictPick pick, PaperTaken? taken) =>
        pick.NoTrade is not null || taken is null ? "no trade"
        : taken.Skipped is null ? "taken"
        : taken.Skipped == PaperAccount.UnderTheCash ? "no cash"
        : "skipped";

    // An account's value as stored, to the hundredth of a cent.
    public static decimal Value(decimal value) => PriceForm.Round(value);

    static string? Stored(decimal? price) => price is { } value ? Money.ToStorage(value) : null;

    static string? Text(DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
