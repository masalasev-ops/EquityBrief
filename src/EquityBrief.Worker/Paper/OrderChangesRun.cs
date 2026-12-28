using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Components;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Paper;

// A night's order changes on the three indices, written after the AI stock picker's picks in its own process: each index's
// accounts worked by the core's one function the page reads them through, each live account's trades and the stocks it kept,
// each live rule's orders at a price, and the picker's picks as its account trades them; the lists written to the store and
// sent as one phone message where a topic is saved. Where the 4:30 pm check ran on the session, each order it read otherwise
// than the night is named. Without the word it prints the lists and writes and sends nothing.
// see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
public sealed class OrderChangesRun(IClock clock, string databaseFile, string dataRoot, IPhoneMessageFeed phone) : IComponent
{
    public const string Stage = "order-changes";

    public const string Title = "Order changes";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.JudgePick, Touch.Read),
            new StoreTouch(Store.JudgeRun, Touch.Read),
            new StoreTouch(Store.JudgePin, Touch.Read),
            new StoreTouch(Store.PartnerPick, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.FillCheck, Touch.Read),
            new StoreTouch(Store.ReachCheck, Touch.Read),
            new StoreTouch(Store.OrderChange, Touch.Read | Touch.Insert),
            new StoreTouch(Store.TrailStop, Touch.Read | Touch.Insert),
            new StoreTouch(Store.PlanState, Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: [Feed.PhoneMessages]);

    const int PickerDays = AccountOrderWork.PickerDays;

    // With `quiet` the lists are written again for a night already written, with no message sent and no trailing stop
    // stored again, so a page reading the night's lists reads them as the code works them now.
    public async Task<OrderSummary> RunAsync(DateOnly night, bool word, TextWriter output, CancellationToken cancellation = default, bool quiet = false)
    {
        var started = clock.UtcNow;
        var sessions = await SessionsAsync(night.AddDays(-PickerDays), cancellation);
        var previous = sessions.Where(session => session < night).DefaultIfEmpty(night).Max();
        var (indices, raisedTonight) = await IndicesAsync(night, cancellation);
        var summary = OrderChanges.Of(night, previous, indices, await ChecksAsync(night, cancellation), await ReachedAsync(night, cancellation));

        return await FinishAsync(summary, night, indices, quiet ? [] : raisedTonight, started, word, output, cancellation, quiet);
    }

    // The stage a run writing a night's plan states alone logs under.
    public const string StatesStage = "plan-states";

    // A night's plan states alone written again, for a night the record was not written for: each index's accounts worked as
    // the night works them and stored, its order changes untouched.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public async Task<int> StatesAsync(DateOnly night, TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;

        // A night whose bars are not stored has nothing to work, and states written ahead of it would be read as its own.
        if (!(await SessionsAsync(night, cancellation)).Contains(night))
        {
            output.WriteLine(FormattableString.Invariant($"{StatesStage}: no bars are stored for {night:yyyy-MM-dd}, so nothing was written"));

            return 0;
        }

        var runId = FormattableString.Invariant($"{StatesStage}-{night:yyyyMMdd}-{started:yyyyMMddTHHmmssZ}");
        var (indices, _) = await IndicesAsync(night, cancellation);
        var rows = await WriteStatesAsync(runId, night, indices, started, cancellation);
        var detail = FormattableString.Invariant($"{rows} plan state(s) on {night:yyyy-MM-dd}");

        await LogAsync(runId, started, rows, detail, cancellation, StatesStage);
        output.WriteLine($"{StatesStage}: {detail}");

        return rows;
    }

    // Every plan's and trade's state on each index as the one function answers it on the night, stored in its order under the
    // settings it was worked on: the operator's, and the example account's the read-only copy draws where they differ. Returns
    // the rows written.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    async Task<int> WriteStatesAsync(string runId, DateOnly night, IReadOnlyList<IndexOrders> indices, DateTimeOffset at, CancellationToken cancellation)
    {
        var own = PaperFiguresRun.SettingsOf(dataRoot);
        var rows = await WriteStatesAsync(runId, night, own, indices, at, cancellation);

        if (own != AccountSettings.Example)
        {
            var (example, _) = await AccountOrderWork.IndicesAsync(new PaperReads(databaseFile), night, AccountSettings.Example);

            rows += await WriteStatesAsync(runId, night, AccountSettings.Example, example, at, cancellation);
        }

        return rows;
    }

    async Task<int> WriteStatesAsync(string runId, DateOnly night, AccountSettings settings, IReadOnlyList<IndexOrders> indices, DateTimeOffset at, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);
        var rows = 0;

        foreach (var index in indices)
        {
            var states = OrderStatuses.Of(index, night, recorded: true);

            for (var place = 0; place < states.Count; place++)
            {
                var state = states[place];
                await using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = InsertState;
                insert.Parameters.AddWithValue("$run_id", runId);
                insert.Parameters.AddWithValue("$session", Text(night));
                insert.Parameters.AddWithValue("$size", PlanStateSettings.Text(settings.Size));
                insert.Parameters.AddWithValue("$risk", PlanStateSettings.Text(settings.RiskPercent));
                insert.Parameters.AddWithValue("$cap", PlanStateSettings.Text(settings.PositionCap));
                insert.Parameters.AddWithValue("$index", index.Index);
                insert.Parameters.AddWithValue("$place", place);
                insert.Parameters.AddWithValue("$who", state.Who);
                insert.Parameters.AddWithValue("$ticker", state.Ticker);
                insert.Parameters.AddWithValue("$listed", Text(state.Listed));
                insert.Parameters.AddWithValue("$kind", state.Kind);
                insert.Parameters.AddWithValue("$family", (object?)state.Family ?? DBNull.Value);
                insert.Parameters.AddWithValue("$price", Stored(state.Price));
                insert.Parameters.AddWithValue("$ranged", state.Ranged ? 1 : 0);
                insert.Parameters.AddWithValue("$last_day", Stored(state.LastDay));
                insert.Parameters.AddWithValue("$on_day", Stored(state.On));
                insert.Parameters.AddWithValue("$bought_on", Stored(state.BoughtOn));
                insert.Parameters.AddWithValue("$paid", Stored(state.Paid));
                insert.Parameters.AddWithValue("$shares", (object?)state.Shares ?? DBNull.Value);
                insert.Parameters.AddWithValue("$sold_at", Stored(state.SoldAt));
                insert.Parameters.AddWithValue("$reason", (object?)state.Reason ?? DBNull.Value);
                insert.Parameters.AddWithValue("$raw_reason", (object?)state.RawReason ?? DBNull.Value);
                insert.Parameters.AddWithValue("$untaken", (object?)state.Untaken ?? DBNull.Value);
                insert.Parameters.AddWithValue("$bought_again", state.BoughtAgain ? 1 : 0);
                insert.Parameters.AddWithValue("$revision", (object?)state.Revision ?? DBNull.Value);
                insert.Parameters.AddWithValue("$replaced", state.Replaced ? 1 : 0);
                insert.Parameters.AddWithValue("$close_stop", Stored(state.CloseStop));
                insert.Parameters.AddWithValue("$stop", Stored(state.Stop));
                insert.Parameters.AddWithValue("$take_profit", Stored(state.TakeProfit));
                insert.Parameters.AddWithValue("$money", (object?)state.Money ?? DBNull.Value);
                insert.Parameters.AddWithValue("$words", state.Words);
                insert.Parameters.AddWithValue("$at", Instant(at));
                await insert.ExecuteNonQueryAsync(cancellation);
                rows++;
            }
        }

        await transaction.CommitAsync(cancellation);

        return rows;
    }

    static object Stored(decimal? price) => price is { } value ? Money.ToStorage(value) : DBNull.Value;

    static object Stored(DateOnly? day) => day is { } value ? Text(value) : DBNull.Value;

    const string InsertState = @"
        INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged,
                                last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop,
                                stop, take_profit, money, words, written_at)
        VALUES ($run_id, $session, $size, $risk, $cap, $index, $place, $who, $ticker, $listed, $kind, $family, $price, $ranged,
                $last_day, $on_day, $bought_on, $paid, $shares, $sold_at, $reason, $raw_reason, $untaken, $bought_again, $revision, $replaced, $close_stop,
                $stop, $take_profit, $money, $words, $at);";

    // Each index's orders on a night as the paper accounts hold them: the live rules' orders at a price, each live account's
    // trades and the stocks it kept, the picker's picks and the trailing stops; with each open trailing trade's stop as the
    // night raised it. The session's checks read the same, so they watch what the night's order changes name.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public Task<(IReadOnlyList<IndexOrders> Indices, IReadOnlyList<(string Index, TrailStopRow Row)> Raised)> IndicesAsync(DateOnly night, CancellationToken cancellation = default) =>
        AccountOrderWork.IndicesAsync(new PaperReads(databaseFile), night, PaperFiguresRun.SettingsOf(dataRoot));

    async Task<OrderSummary> FinishAsync(OrderSummary summary, DateOnly night, IReadOnlyList<IndexOrders> indices, IReadOnlyList<(string Index, TrailStopRow Row)> raisedTonight, DateTimeOffset started, bool word, TextWriter output, CancellationToken cancellation, bool quiet = false)
    {
        foreach (var (account, lists) in OrderChanges.Sections(summary))
        {
            output.WriteLine($"{Stage}: {account}");

            foreach (var (heading, lines) in lists)
            {
                output.WriteLine($"{Stage}:  {heading}");

                foreach (var line in lines)
                {
                    output.WriteLine($"{Stage}:   {line}");
                }
            }
        }

        if (!word)
        {
            output.WriteLine($"{Stage}: nothing written; give '--word' to write them");

            return summary;
        }

        var runId = FormattableString.Invariant($"{Stage}-{night:yyyyMMdd}-{started:yyyyMMddTHHmmssZ}");

        await WriteAsync(runId, summary, started, cancellation);
        await WriteRaisedAsync(runId, night, raisedTonight, started, cancellation);
        await WriteStatesAsync(runId, night, indices, started, cancellation);

        // The message alone names a version of the picker for what it does; the rows above keep the name they are compared by.
        // see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
        using var named = Core.Judge.PickerNames.Use(await new PaperReads(databaseFile).SkippingVersionsAsync());

        var told = summary.Told(await new PaperReads(databaseFile).TakenTradesAsync());
        var sent = quiet ? "written again" : await PhoneMessages.SendAsync(phone, FormattableString.Invariant($"{Title}, {OrderChanges.Day(night)}"), OrderChanges.Message(told), cancellation);

        // Run draws these words, so they count what the message tells; every change stored is in the rows written.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        var detail = FormattableString.Invariant($"{told.Changes.Count} change(s) on {night:yyyy-MM-dd}, {string.Join(", ", OrderChanges.Lists.Select(list => $"{told.Of(list.List).Count} {list.List}"))}{PhoneMessages.After(sent)}");

        await LogAsync(runId, started, summary.Changes.Count, detail, cancellation);
        output.WriteLine($"{Stage}: {detail}");

        return summary;
    }

    // The picker's accounts on the index, each its own: its running version's under "the AI stock picker", each paper
    // version's under its own name and the trained partner's, each walked as its page walks it; an account with no pick none.
    // see: The order changes and Reached today draw each account in a section of its own, the rules first
    public Task<IReadOnlyList<PickerAccountOrders>> PickerAccountsAsync(string index, string name, DateOnly night, AccountSettings settings, CancellationToken cancellation = default) =>
        AccountOrderWork.PickerAccountsAsync(new PaperReads(databaseFile), index, name, night, settings);

    // The picker's picks on the index of its running version, each as its account trades it; or with `partner` the trained
    // partner's picks, each as its own account trades it, at its own hold, shape and stop.
    // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
    public async Task<IReadOnlyList<PickerOrder>> PickerAsync(string index, DateOnly night, CancellationToken cancellation, bool partner = false) =>
        (await AccountOrderWork.PickerWalkedAsync(new PaperReads(databaseFile), index, night, partner)).Orders;

    // Every picker account on each index walked both ways, the earlier walk to its last night and the record, each trade with
    // its shares, its cost, the share of the account it took and the cash left after it, read from the store and written
    // nowhere.
    // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
    public async Task ReportAsync(DateOnly night, TextWriter output, CancellationToken cancellation = default)
    {
        var settings = PaperFiguresRun.SettingsOf(dataRoot);

        foreach (var index in PaperFiguresRun.Indices)
        {
            var name = Core.Candidates.OwnStepCandidate.NameOf(index);
            var reads = new PaperReads(databaseFile);
            var made = await reads.PaperVersionsAsync(index, night.AddDays(-AccountOrderWork.PickerDays), night);

            IEnumerable<(string Who, string? Suffix, bool Partner)> accounts =
            [
                (OrderChanges.Picker + " on the " + name, null, false),
                .. made.Select(number => (OrderChanges.VersionWho(number, name), (string?)AccountOrderWork.Suffix(number), false)),
                (OrderChanges.PartnerWhoOn(name), null, true),
            ];

            foreach (var (who, suffix, partner) in accounts)
            {
                PaperWalk? after = null;
                PaperWalk? before = null;

                await AccountOrderWork.PickerWalkedAsync(reads, index, night, partner, suffix, settings, (walked, earlier) => (after, before) = (walked, earlier));

                if (after is null || before is null)
                {
                    await output.WriteLineAsync($"{who}: no pick stored");
                    continue;
                }

                foreach (var (label, walk, cap) in new[] { ("before the cap correction", before, settings.PositionCap), ("rebuilt", after, PaperAccount.AccountCap) })
                {
                    await output.WriteLineAsync(FormattableString.Invariant($"{who}, {label}, cap {cap * 100:0.##}% in one stock: cash {walk.Cash:#,0.00}, invested {walk.Invested:#,0.00}, {walk.Open} open, result {(walk.Return is { } made2 ? Core.SignedFigure.Of(made2, "0.00%") : "none")}"));

                    var cash = settings.Size;

                    foreach (var taken in walk.Trades.OrderBy(one => one.Trade.Bought).ThenBy(one => one.Trade.Place))
                    {
                        var cost = taken.Shares * taken.Trade.Buy;

                        await output.WriteLineAsync(FormattableString.Invariant($"  {taken.Trade.Ticker} bought {taken.Trade.Bought:yyyy-MM-dd} at {taken.Trade.Buy:0.00}: {(taken.Skipped is { } why ? "not bought, " + why : taken.Shares.ToString(CultureInfo.InvariantCulture) + " shares, " + cost.ToString("#,0.00", CultureInfo.InvariantCulture))}{(taken.Trade.Ended is { } ended ? ", sold " + ended.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " at " + (taken.Trade.Sale ?? 0m).ToString("0.00", CultureInfo.InvariantCulture) : ", open")}"));
                    }
                }

                var boughtAfter = after.Trades.Where(one => one.Skipped is null).Select(one => (one.Trade.Ticker, one.Trade.Bought))
                    .Except(before.Trades.Where(one => one.Skipped is null).Select(one => (one.Trade.Ticker, one.Trade.Bought))).ToArray();

                await output.WriteLineAsync($"{who}: bought only after the rebuild: {(boughtAfter.Length == 0 ? "none" : string.Join(", ", boughtAfter.Select(one => FormattableString.Invariant($"{one.Ticker} {one.Bought:d MMM}"))))}");
            }
        }
    }

    // The orders the newest 4:30 pm check of the session read as filled and those it read no quote for, none where no check ran
    // on it.
    async Task<IReadOnlyList<FillCheckRow>?> ChecksAsync(DateOnly night, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = CheckRows;
        select.Parameters.AddWithValue("$night", Text(night));

        var rows = new List<FillCheckRow>();
        var ran = false;
        var news = await new PaperReads(databaseFile).OrderNewsOnAsync(night, clock.UtcNow, startSet: false);

        await using var read = await select.ExecuteReaderAsync(cancellation);

        while (await read.ReadAsync(cancellation))
        {
            ran = true;

            var price = Money.FromStorage(read.GetString(4));
            decimal? low = read.IsDBNull(5) ? null : Money.FromStorage(read.GetString(5));

            if (low is null || low <= price)
            {
                var (index, who, ticker, listed) = (read.GetString(0), read.GetString(1), read.GetString(2), Day(read.GetString(3)));

                rows.Add(new FillCheckRow(index, who, ticker, listed, price, low) { Held = news.Of(index, who, ticker, listed) is { Held: true } });
            }
        }

        return ran ? rows : null;
    }

    async Task<IReadOnlyList<DateOnly>> SessionsAsync(DateOnly from, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT DISTINCT session_date FROM bar WHERE session_date >= $from ORDER BY session_date;";
        select.Parameters.AddWithValue("$from", Text(from));

        var sessions = new List<DateOnly>();

        await using var rows = await select.ExecuteReaderAsync(cancellation);

        while (await rows.ReadAsync(cancellation))
        {
            sessions.Add(Day(rows.GetString(0)));
        }

        return sessions;
    }

    async Task WriteAsync(string runId, OrderSummary summary, DateTimeOffset at, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var (list, changes) in summary.Changes.GroupBy(change => change.List).Select(group => (group.Key, group.ToArray())))
        {
            for (var place = 0; place < changes.Length; place++)
            {
                await using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = InsertChange;
                insert.Parameters.AddWithValue("$run_id", runId);
                insert.Parameters.AddWithValue("$session", Text(summary.Night));
                insert.Parameters.AddWithValue("$list", list);
                insert.Parameters.AddWithValue("$place", place);
                insert.Parameters.AddWithValue("$index", changes[place].Index);
                insert.Parameters.AddWithValue("$who", changes[place].Who);
                insert.Parameters.AddWithValue("$ticker", changes[place].Ticker);
                insert.Parameters.AddWithValue("$words", changes[place].Shown);
                insert.Parameters.AddWithValue("$checked", summary.Checked ? 1 : 0);
                insert.Parameters.AddWithValue("$at", Instant(at));
                insert.Parameters.AddWithValue("$row", (object?)changes[place].Row?.Json() ?? DBNull.Value);
                await insert.ExecuteNonQueryAsync(cancellation);
            }
        }

        // A night with no change writes one row saying it was worked, so the page tells none tonight from none worked.
        if (summary.Changes.Count == 0)
        {
            await using var insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = InsertChange;
            insert.Parameters.AddWithValue("$run_id", runId);
            insert.Parameters.AddWithValue("$session", Text(summary.Night));
            insert.Parameters.AddWithValue("$list", OrderChanges.NewOrders);
            insert.Parameters.AddWithValue("$place", -1);
            insert.Parameters.AddWithValue("$index", string.Empty);
            insert.Parameters.AddWithValue("$who", string.Empty);
            insert.Parameters.AddWithValue("$ticker", string.Empty);
            insert.Parameters.AddWithValue("$words", OrderChanges.NoneTonight);
            insert.Parameters.AddWithValue("$checked", summary.Checked ? 1 : 0);
            insert.Parameters.AddWithValue("$at", Instant(at));
            insert.Parameters.AddWithValue("$row", DBNull.Value);
            await insert.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }

    public const string Failed = "failed";

    // The run log row of a run that stopped before it had stored the night's order changes: the night in its run's name, as
    // every run of them writes it, and why it stopped.
    // see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page
    public static async Task RecordFailureAsync(string databaseFile, DateOnly night, DateTimeOffset started, DateTimeOffset ended, string why)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();

        insert.CommandText = @"
            INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
            VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, 0, 0, 0, '0', $detail);";
        insert.Parameters.AddWithValue("$run_id", FormattableString.Invariant($"{Stage}-{night:yyyyMMdd}-{started:yyyyMMddTHHmmssZ}"));
        insert.Parameters.AddWithValue("$stage", Stage);
        insert.Parameters.AddWithValue("$started_at", Instant(started));
        insert.Parameters.AddWithValue("$ended_at", Instant(ended));
        insert.Parameters.AddWithValue("$outcome", Failed);
        insert.Parameters.AddWithValue("$detail", why);
        await insert.ExecuteNonQueryAsync();
    }

    async Task LogAsync(string runId, DateTimeOffset started, int rows, string detail, CancellationToken cancellation, string stage = Stage)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var insert = connection.CreateCommand();

        insert.CommandText = @"
            INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
            VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, $requests, '0', $detail);";
        insert.Parameters.AddWithValue("$run_id", runId);
        insert.Parameters.AddWithValue("$stage", stage);
        insert.Parameters.AddWithValue("$started_at", Instant(started));
        insert.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
        insert.Parameters.AddWithValue("$rows", rows);
        insert.Parameters.AddWithValue("$requests", stage == Stage && phone.CanSend ? 1 : 0);
        insert.Parameters.AddWithValue("$detail", detail);
        await insert.ExecuteNonQueryAsync(cancellation);
    }

    // Each order and trade a check of the session first read as reached, with the low or high that reached it and that check.
    async Task<IReadOnlyList<ReachedRow>> ReachedAsync(DateOnly night, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = @"
            SELECT index_code, kind, who, ticker, listed, price, CASE kind WHEN 'take-profit' THEN high ELSE low END, slot
            FROM reach_check
            WHERE session_date = $night AND state = 'reached'
            ORDER BY slot, run_id;";
        select.Parameters.AddWithValue("$night", Text(night));

        var rows = new List<ReachedRow>();
        var seen = new HashSet<(string, string, string, string, string)>();

        await using var read = await select.ExecuteReaderAsync(cancellation);

        while (await read.ReadAsync(cancellation))
        {
            if (read.IsDBNull(6) || !seen.Add((read.GetString(0), read.GetString(1), read.GetString(2), read.GetString(3), read.GetString(4))))
            {
                continue;
            }

            rows.Add(new ReachedRow(read.GetString(0), read.GetString(1), read.GetString(2), read.GetString(3), Day(read.GetString(4)), Money.FromStorage(read.GetString(5)), Money.FromStorage(read.GetString(6)), Core.Quotes.ReachChecks.SlotOf(read.GetString(7))));
        }

        return rows;
    }

    // Whether a run has written the night's order changes already, so a run after the picks writes them again quietly.
    public static async Task<bool> WrittenAsync(string databaseFile, DateOnly night, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT EXISTS (SELECT 1 FROM order_change WHERE session_date = $night);";
        select.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await select.ExecuteScalarAsync(cancellation) is long written && written == 1;
    }

    // The newest stored night where no run wrote its order changes or the last run of them failed, none where they stand written.
    public static async Task<DateOnly?> NewestUnwrittenAsync(string databaseFile, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = @"
            WITH newest AS (SELECT MAX(session_date) AS night FROM bar)
            SELECT night FROM newest
            WHERE NOT EXISTS (SELECT 1 FROM order_change WHERE session_date = night)
               OR (SELECT outcome FROM run_log WHERE stage = $stage AND run_id >= $stage || '-' || REPLACE(night, '-', '') || '-' AND run_id < $stage || '-' || REPLACE(night, '-', '') || '.' ORDER BY run_id DESC LIMIT 1) = $failed;";
        select.Parameters.AddWithValue("$stage", Stage);
        select.Parameters.AddWithValue("$failed", Failed);

        return await select.ExecuteScalarAsync(cancellation) is string newest ? Day(newest) : null;
    }

    async Task<SqliteConnection> OpenAsync(CancellationToken cancellation)
    {
        var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        return connection;
    }

    const string CheckRows = @"
        SELECT index_code, who, ticker, listed, price, low FROM fill_check
        WHERE run_id = (SELECT run_id FROM fill_check WHERE session_date = $night ORDER BY run_id DESC LIMIT 1);";

    const string InsertChange = @"
        INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row)
        VALUES ($run_id, $session, $list, $place, $index, $who, $ticker, $words, $checked, $at, $row);";

    const string InsertRaised = @"
        INSERT INTO trail_stop (run_id, session_date, index_code, family, ticker, listed_on, first_stop, stop, written_at)
        VALUES ($run_id, $session, $index, $family, $ticker, $listed, $first, $stop, $at);";

    // Each open trailing trade's stop as tonight raised it, in one transaction.
    async Task WriteRaisedAsync(string runId, DateOnly night, IReadOnlyList<(string Index, TrailStopRow Row)> raised, DateTimeOffset at, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var (index, row) in raised)
        {
            await using var insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = InsertRaised;
            insert.Parameters.AddWithValue("$run_id", runId);
            insert.Parameters.AddWithValue("$session", Text(night));
            insert.Parameters.AddWithValue("$index", index);
            insert.Parameters.AddWithValue("$family", row.Family);
            insert.Parameters.AddWithValue("$ticker", row.Ticker);
            insert.Parameters.AddWithValue("$listed", Text(row.ListedOn));
            insert.Parameters.AddWithValue("$first", Money.ToStorage(row.FirstStop));
            insert.Parameters.AddWithValue("$stop", Money.ToStorage(row.Stop));
            insert.Parameters.AddWithValue("$at", Instant(at));
            await insert.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
