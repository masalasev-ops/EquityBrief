using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Families;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Paper;

// A variant's trade once it has ended: the session that ended it, the session its last part sold on, its result in the measure its
// live account keeps, the price its shares sold at weighted by their share, how it ended, and whether any part sold during a day
// and whether it ended on a day whose range held both its stop and its take-profit.
public sealed record TakeProfitEnd(DateOnly On, DateOnly SoldOn, double Result, decimal Sale, string End, bool InTheDay, bool HeldBoth);

// The paper variants selling at the take-profit during the day, one for each live rule and one for the AI stock picker on each
// index. A variant buys every trade its live account buys, at the same price with the same stop and take-profit, and differs in
// one thing: it sells at the take-profit during the day. Each is entered once, on the first night this step runs, and counts the
// trades listed from that night on; its trades and its live account's are each stored once ended, so the two records are read over
// the same nights. A book's variant buys a stock again only where its book does. It moves no rule, list or account, and takes no
// slot of a family's register.
// see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
// see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
public sealed class TakeProfitPaper(IClock clock, string databaseFile, string dataRoot) : IComponent
{
    public const string Stage = "take-profit-paper";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.TakeProfitVariant, Touch.Read | Touch.Insert),
            new StoreTouch(Store.TakeProfitTrade, Touch.Read | Touch.Insert),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.HeavyweightHolding, Touch.Read),
            new StoreTouch(Store.HeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightHolding, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.QualityHolding, Touch.Read),
            new StoreTouch(Store.ImprovingTrade, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    const string Variants = "SELECT id, index_code, account, starts FROM take_profit_variant ORDER BY id;";

    const string StoredSides = "SELECT variant_id, ticker, listed, side FROM take_profit_trade;";

    // Each book's holdings with the stop and the take-profit its exit placed, under the account that keeps them; the page's own
    // books keep theirs under no candidate.
    const string Holdings = $@"
        SELECT 'GSPC', '{HeavyweightRule.Name}', '', ticker, entered_on, stop, take_profit FROM heavyweight_holding WHERE entered_on >= $from
        UNION ALL SELECT 'GSPC', '{HeavyweightRule.Name}', candidate, ticker, entered_on, stop, take_profit FROM heavyweight_rule_holding WHERE entered_on >= $from
        UNION ALL SELECT index_code, '{HeavyweightRule.Name}', '', ticker, entered_on, stop, take_profit FROM index_heavyweight_holding WHERE entered_on >= $from
        UNION ALL SELECT index_code, '{HeavyweightRule.Name}', candidate, ticker, entered_on, stop, take_profit FROM index_heavyweight_rule_holding WHERE entered_on >= $from
        UNION ALL SELECT index_code, '{QualityRule.Name}', rule, ticker, chosen_on, stop, take_profit FROM quality_holding WHERE chosen_on >= $from
        UNION ALL SELECT index_code, '{ImprovingRule.Name}', rule, ticker, chosen_on, stop, take_profit FROM improving_trade WHERE chosen_on >= $from;";

    const string InsertVariant = @"
        INSERT INTO take_profit_variant (index_code, account, starts, run_id)
        VALUES ($index_code, $account, $starts, $run_id) RETURNING id;";

    const string InsertTrade = @"
        INSERT INTO take_profit_trade (variant_id, ticker, listed, side, bought, buy, ended_on, sold_on, sale, result, ended_by, in_the_day, held_both, run_id)
        VALUES ($variant_id, $ticker, $listed, $side, $bought, $buy, $ended_on, $sold_on, $sale, $result, $ended_by, $in_the_day, $held_both, $run_id);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows, 0, 0, '0', $detail);";

    // A trade of an account with the side it is stored under, and its end once it has one.
    sealed record Side(string Index, string Account, PaperTrade Trade, string Name, TakeProfitEnd? End);

    // A night's variants walked and stored: the rows written. A failure is a row on the run log and stops nothing after it.
    public async Task<int> RunAsync(DateOnly night, TextWriter output, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Stage}-{night:yyyyMMdd}-{started:yyyyMMddTHHmmssZ}");

        try
        {
            return await WalkAsync(runId, night, started, output, cancellation);
        }
        catch (Exception failure) when (failure is InvalidOperationException or SqliteException)
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await LogAsync(connection, null, runId, started, "failed", 0, failure.Message, cancellation);
            output.WriteLine($"{Stage}: {failure.Message}");

            return 0;
        }
    }

    async Task<int> WalkAsync(string runId, DateOnly night, DateTimeOffset started, TextWriter output, CancellationToken cancellation)
    {
        var entered = new Dictionary<(string Index, string Account), (long Id, DateOnly Starts)>();
        var held = new HashSet<(long Variant, string Ticker, string Listed, string Side)>();
        var levels = new Dictionary<(string Index, string Family, string Account, string Ticker, DateOnly Chosen), (decimal? Stop, decimal? TakeProfit)>();
        var sides = new List<Side>();
        var unread = new List<string>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await foreach (var row in RowsAsync(connection, Variants, cancellation))
            {
                entered[(row.GetString(1), row.GetString(2))] = (row.GetInt64(0), Day(row.GetString(3)));
            }

            var from = entered.Count == 0 ? night : entered.Values.Min(variant => variant.Starts);

            await foreach (var row in RowsAsync(connection, Holdings, cancellation, ("$from", Text(from))))
            {
                levels[(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3), Day(row.GetString(4)))] =
                    (row.IsDBNull(5) ? null : Money.FromStorage(row.GetString(5)), row.IsDBNull(6) ? null : Money.FromStorage(row.GetString(6)));
            }

            await foreach (var row in RowsAsync(connection, StoredSides, cancellation))
            {
                held.Add((row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetString(3)));
            }
        }

        DateOnly Starts(string index, string account) => entered.TryGetValue((index, account), out var variant) ? variant.Starts : night;

        bool Held(string index, string account, PaperTrade trade, string side) =>
            entered.TryGetValue((index, account), out var variant) && held.Contains((variant.Id, trade.Ticker, Text(trade.ListedOn), side));

        // A holding's stop and take-profit as its own account's book stored them, or the page's book's where that keeps it.
        (decimal? Stop, decimal? TakeProfit) Placed(string index, string family, string account, PaperTrade trade) =>
            levels.TryGetValue((index, family, account, trade.Ticker, trade.ListedOn), out var own) ? own
            : levels.GetValueOrDefault((index, family, string.Empty, trade.Ticker, trade.ListedOn));

        var accounts = new List<(string Index, string Account)>();
        var settings = PaperFiguresRun.SettingsOf(dataRoot);
        var reads = new PaperReads(databaseFile);

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            var bars = new Dictionary<string, IReadOnlyList<SweepBar>>(StringComparer.Ordinal);

            async Task<IReadOnlyList<SweepBar>> BarsAsync(string ticker) =>
                bars.TryGetValue(ticker, out var kept) ? kept : bars[ticker] = await PlanTrades.BarsAsync(connection, null, ticker, night, cancellation);

            async Task AddAsync(string index, string account, PaperTrade trade, double? liveResult, Func<IReadOnlyList<SweepBar>, TakeProfitEnd?>? walk)
            {
                if (trade.Ended is { } on && on <= night && liveResult is { } made && !Held(index, account, trade, TakeProfitVariants.AfterAClose))
                {
                    sides.Add(new Side(index, account, trade, TakeProfitVariants.AfterAClose, new TakeProfitEnd(on, on, made, trade.Sale ?? trade.Buy, trade.EndedBy ?? DuringTheDay.OwnEnd, false, false)));
                }

                if (Held(index, account, trade, TakeProfitVariants.DuringTheDay))
                {
                    return;
                }

                if (walk is null)
                {
                    unread.Add($"{index} {account} {trade.Ticker}");
                }
                else if (walk(await BarsAsync(trade.Ticker)) is { } end)
                {
                    sides.Add(new Side(index, account, trade, TakeProfitVariants.DuringTheDay, end));
                }
            }

            foreach (var index in WalkForwardTester.Indices)
            {
                var name = OwnStepCandidate.NameOf(index);
                var worked = await PaperWork.WorkAsync(reads, index, name, index == WalkForwardTester.LargeIndex, night, settings);

                foreach (var view in worked.Views.Where(view => view is { Standing: PaperAccountView.Live, Walk: not null }))
                {
                    var source = worked.Sources.First(one => one.Key == view.Key);
                    var starts = Starts(index, view.Family);

                    accounts.Add((index, view.Family));

                    var half = source.Book && HalfOf(worked.Read.Register, source.Words, BookExits.Of(view.Family, index));

                    foreach (var taken in view.Walk!.Trades.Where(one => one.Skipped is null && !one.LeftOut && one.Trade.ListedOn >= starts))
                    {
                        var trade = taken.Trade;
                        var planned = worked.Read.Planned.FirstOrDefault(row => row.Live && row.Family == view.Family && row.Ticker == trade.Ticker && row.Listed == trade.ListedOn);

                        await AddAsync(
                            index,
                            view.Family,
                            trade,
                            source.Trades.FirstOrDefault(own => own.Trade == trade).Result,
                            source.Book
                                ? Placed(index, view.Family, source.Words, trade) is { TakeProfit: not null } placed ? stored => OfHolding(trade with { Stop = null, ExitStop = placed.Stop, Target = placed.TakeProfit }, half, RestStop(view.Family, trade), stored) : null
                                : planned?.Stop is { } stop ? stored => OfOrder(planned.Order, planned.Entry, stop, planned.Listed, stored) : null);
                    }
                }

                var walked = new List<PickerWalked>();
                var picks = Starts(index, TakeProfitVariants.Picker);

                await AccountOrderWork.PickerAccountsAsync(reads, index, name, night, settings, picks, walked);
                accounts.Add((index, TakeProfitVariants.Picker));

                if (walked.FirstOrDefault(one => one.Key == PickerWalked.Running) is not { } running)
                {
                    continue;
                }

                for (var at = 0; at < running.Orders.Count; at++)
                {
                    if (running.Orders[at] is { Trade: { Stop: { } stop } trade, Skipped: null } && running.Picks[at] is var pick && pick.Night >= picks && trade.Buy > stop)
                    {
                        await AddAsync(
                            index,
                            TakeProfitVariants.Picker,
                            trade with { Listed = pick.Night },
                            trade.Sale is { } sale ? Statistic.FromRatio((sale - trade.Buy) / (trade.Buy - stop)) : null,
                            stored => OfPick(trade, pick.Hold, pick.Shape, stored));
                    }
                }
            }
        }

        await using var writing = new SqliteConnection(StoreConnection.For(databaseFile));
        await writing.OpenAsync(cancellation);
        await using var transaction = (SqliteTransaction)await writing.BeginTransactionAsync(cancellation);

        var fresh = accounts.Distinct().Where(account => !entered.ContainsKey(account)).ToArray();

        foreach (var (index, account) in fresh)
        {
            await using var insert = Command(writing, transaction, InsertVariant, ("$index_code", index), ("$account", account), ("$starts", Text(night)), ("$run_id", runId));

            entered[(index, account)] = (Convert.ToInt64(await insert.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture), night);
        }

        foreach (var side in sides)
        {
            var end = side.End!;

            await using var insert = Command(
                writing, transaction, InsertTrade,
                ("$variant_id", entered[(side.Index, side.Account)].Id), ("$ticker", side.Trade.Ticker), ("$listed", Text(side.Trade.ListedOn)), ("$side", side.Name),
                ("$bought", Text(side.Trade.Bought)), ("$buy", Money.ToStorage(side.Trade.Buy)), ("$ended_on", Text(end.On)), ("$sold_on", Text(end.SoldOn)),
                ("$sale", Money.ToStorage(end.Sale)), ("$result", end.Result), ("$ended_by", end.End), ("$in_the_day", end.InTheDay ? 1L : 0L),
                ("$held_both", end.HeldBoth ? 1L : 0L), ("$run_id", runId));

            await insert.ExecuteNonQueryAsync(cancellation);
        }

        var rows = fresh.Length + sides.Count;
        var detail = FormattableString.Invariant($"{fresh.Length} variant(s) entered, {sides.Count(side => side.Name == TakeProfitVariants.DuringTheDay)} trade(s) ended selling during the day and {sides.Count(side => side.Name == TakeProfitVariants.AfterAClose)} selling after a close")
            + (unread.Count == 0 ? string.Empty : "; not walked, their order not stored: " + string.Join(", ", unread));

        await LogAsync(writing, transaction, runId, started, "ok", rows, detail, cancellation);
        await transaction.CommitAsync(cancellation);
        output.WriteLine($"{Stage}: {detail}");

        return rows;
    }

    // The stop the half a book's variant still holds sells at, as its book's own does: the close the sector heavyweights chose
    // the stock at, and its buy for every other book.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    public static decimal RestStop(string family, PaperTrade trade) => PaperRow.StopAfterHalf(family, trade.Planned ?? trade.Buy, trade.Buy);

    // Whether a book sells half at its take-profit: its registration's exit where that states one, the book's own otherwise.
    static bool HalfOf(IReadOnlyList<CandidateRow> register, string candidate, BookExit own) =>
        register.LastOrDefault(row => row.Candidate == candidate) is { } row && RuleHooks.Of(CandidateEvaluator.Read(row.Parameters)).Book is { } line
            ? line.ExitOr(own).Half
            : own.Half;

    // A trade bought under its rule's stored order, walked from that order over its stock's bars as they traded on its night's
    // shares, as the order's own walk reads them; its result in the risk the rule's plan set at its night's close.
    public static TakeProfitEnd? OfOrder(PlanOrder order, decimal entry, decimal ruleStop, DateOnly listed, IReadOnlyList<SweepBar> stored)
    {
        var bars = PlanBars.Of(stored);
        var pick = bars.IndexOf(listed);
        var risk = Statistic.FromPrice(entry) - Statistic.FromPrice(ruleStop);

        if (pick < 0 || !(risk > 0) || order.PlacesNoPrice())
        {
            return null;
        }

        var traded = bars.AsTradedOn(pick);
        var rsi = order.RsiAbove is null ? default : PlanPoints.RsiOf(bars.Closes);

        if (PlanHook.Walk(order, traded.Opens, traded.Lows, traded.Closes, pick, rsi) is not { FillBar: { } at, Fill: { } fill, Stop: { } stop })
        {
            return null;
        }

        return Ended(bars, DuringTheDay.Walk(traded.Opens, Highs(stored, bars, traded), traded.Lows, traded.Closes, at, fill, fill == traded.Opens[at], stop, order.SaleFrom(fill, stop), order.Cap, rsi), sold => (sold - fill) / risk);
    }

    // A pick of the AI stock picker, its sale the one its hold and shape place from its fill, its result in the risk it bought at.
    public static TakeProfitEnd? OfPick(PaperTrade trade, string hold, string shape, IReadOnlyList<SweepBar> stored)
    {
        var buy = Statistic.FromPrice(trade.Buy);

        return trade.Stop is { } floor && Statistic.FromPrice(floor) is var stop && buy > stop && JudgeAccounts.SaleOf(hold, shape, buy, buy - stop) is { } sale && trade.Cap is { } cap
            ? OfTrade(trade, stop, sale, cap, null, stored, atTheNewest: true, sold => (sold - buy) / (buy - stop))
            : null;
    }

    // A book's holding, sold at its take-profit during the day, on half where its book sells half with the stop on the rest at
    // the price given, at its stop at the close past it, or for its book's own reason at the price its book sold it at; its
    // result a share of the close its book chose it at.
    // see: A book holding's stop and take-profit sell at the close past them, and its order line says so
    public static TakeProfitEnd? OfHolding(PaperTrade trade, bool half, decimal stopAfterHalf, IReadOnlyList<SweepBar> stored)
    {
        var buy = Statistic.FromPrice(trade.Buy);
        var sum = trade.Planned is { } planned ? Statistic.FromPrice(planned) : buy;
        double? aim = trade.Target is { } target ? Statistic.FromPrice(target) : null;
        var sale = half ? new PlanSale(null, null, []) { HalfAt = aim } : new PlanSale(aim, null, []);

        // What its book still held when it ended sold at that close, which a stored sale counting a half before it does not state.
        (DateOnly, double)? ended = trade.Ended is { } on && (trade.RestSale ?? trade.Sale) is { } own ? (on, Statistic.FromPrice(own)) : null;

        return OfTrade(trade, (trade.Stop ?? trade.ExitStop) is { } floor ? Statistic.FromPrice(floor) : 0, sale, stored.Count, ended, stored, atTheNewest: false, sold => (sold - buy) / sum, new BookEnds(Statistic.FromPrice(stopAfterHalf)));
    }

    static TakeProfitEnd? OfTrade(PaperTrade trade, double stop, PlanSale sale, int cap, (DateOnly On, double Price)? own, IReadOnlyList<SweepBar> stored, bool atTheNewest, Func<double, double> result, BookEnds? book = null)
    {
        var bars = PlanBars.Of(stored);
        var at = bars.IndexOf(trade.Bought);

        if (at < 0)
        {
            return null;
        }

        var traded = bars.AsTradedOn(atTheNewest ? bars.Sessions.Length - 1 : at);
        var buy = Statistic.FromPrice(trade.Buy);
        (int, double)? ownEnd = own is { } ended && bars.IndexOf(ended.On) is >= 0 and var bar ? (bar, ended.Price) : null;

        return Ended(bars, DuringTheDay.Walk(traded.Opens, Highs(stored, bars, traded), traded.Lows, traded.Closes, at, buy, Math.Abs(traded.Opens[at] - buy) < SamePrice, stop, sale, cap, default, ownEnd, book), result);
    }

    // Two prices this near are one price read through the store's rounding.
    const double SamePrice = 0.001;

    static TakeProfitEnd? Ended(PlanBars bars, DayOutcome? day, Func<double, double> result) =>
        day is { } end ? new TakeProfitEnd(bars.Sessions[end.Ended], bars.Sessions[end.SoldOn], result(end.Sold), Statistic.ToPrice(end.Sold), end.End, end.InTheDay, end.HeldBoth) : null;

    // Each session's high at the prices its close traded at.
    static double[] Highs(IReadOnlyList<SweepBar> stored, PlanBars bars, PlanBars traded) =>
        [.. stored.Select((bar, at) => bars.Closes[at] > 0 ? Statistic.FromPrice(bar.High) * traded.Closes[at] / bars.Closes[at] : double.NaN)];

    async Task LogAsync(SqliteConnection connection, SqliteTransaction? transaction, string runId, DateTimeOffset started, string outcome, int rows, string detail, CancellationToken cancellation)
    {
        await using var command = Command(
            connection, transaction, AppendRun, ("$run_id", runId), ("$stage", Stage), ("$started_at", Instant(started)), ("$ended_at", Instant(clock.UtcNow)),
            ("$outcome", outcome), ("$rows", rows), ("$detail", detail));

        await command.ExecuteNonQueryAsync(cancellation);
    }

    static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string statement, params (string Name, object Value)[] parameters)
    {
        var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = statement;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    static async IAsyncEnumerable<SqliteDataReader> RowsAsync(SqliteConnection connection, string statement, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation, params (string Name, object Value)[] parameters)
    {
        await using var command = Command(connection, null, statement, parameters);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            yield return reader;
        }
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
