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
using EquityBrief.Worker.Verdicts;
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
// slot of a family's register. Beside it each account has two versions selling at their stop another way, kept the same way: one
// selling at it during the day with nothing else changed, entered on the first night this step runs, and one at the setting its
// long test's earlier half chose, entered on the first night one is chosen.
// see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
// see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
// see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
public sealed class TakeProfitPaper(IClock clock, string databaseFile, string dataRoot) : IComponent
{
    public const string Stage = "take-profit-paper";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.TakeProfitVariant, Touch.Read | Touch.Insert),
            new StoreTouch(Store.TakeProfitTrade, Touch.Read | Touch.Insert),
            new StoreTouch(Store.StopVariant, Touch.Read | Touch.Insert),
            new StoreTouch(Store.StopTrade, Touch.Read | Touch.Insert),
            new StoreTouch(Store.StopDay, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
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

    const string StopVersions = "SELECT id, index_code, account, kind, trail, begins, sells, takes, starts FROM stop_variant ORDER BY id;";

    const string StoredStopSides = "SELECT variant_id, ticker, listed, side FROM stop_trade;";

    const string MarketCloses = "SELECT session_date, close FROM market_bar WHERE series = $series AND session_date <= $night ORDER BY session_date;";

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

    const string InsertStopVersion = @"
        INSERT INTO stop_variant (index_code, account, kind, trail, begins, sells, takes, starts, run_id)
        VALUES ($index_code, $account, $kind, $trail, $begins, $sells, $takes, $starts, $run_id) RETURNING id;";

    const string InsertStopTrade = @"
        INSERT INTO stop_trade (variant_id, ticker, listed, side, bought, buy, ended_on, sold_on, sale, result, ended_by, in_the_day, held_both, run_id)
        VALUES ($variant_id, $ticker, $listed, $side, $bought, $buy, $ended_on, $sold_on, $sale, $result, $ended_by, $in_the_day, $held_both, $run_id);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows, 0, 0, '0', $detail);";

    // A trade of an account with the side it is stored under, and its end once it has one.
    sealed record Side(string Index, string Account, PaperTrade Trade, string Name, TakeProfitEnd? End);

    // A version selling at its stop another way: its setting, the night it counts listings from, and its row once entered; and one
    // side of a trade of it.
    sealed record StopVersion(string Index, string Account, string Kind, StopSetting Setting, DateOnly Starts, long? Id);

    sealed record StopSide(StopVersion Version, PaperTrade Trade, string Name, TakeProfitEnd End);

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
        var stops = new Dictionary<(string Index, string Account, string Kind), StopVersion?>();
        var stopHeld = new HashSet<(long Variant, string Ticker, string Listed, string Side)>();
        var stopSides = new List<StopSide>();
        var unread = new List<string>();
        var reads = new PaperReads(databaseFile);
        var tested = await reads.StopAccountsAsync();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await foreach (var row in RowsAsync(connection, Variants, cancellation))
            {
                entered[(row.GetString(1), row.GetString(2))] = (row.GetInt64(0), Day(row.GetString(3)));
            }

            await foreach (var row in RowsAsync(connection, StopVersions, cancellation))
            {
                var version = new StopVersion(row.GetString(1), row.GetString(2), row.GetString(3), StopSettings.Read(row.GetString(4), row.GetString(5), row.GetString(6), row.GetString(7)), Day(row.GetString(8)), row.GetInt64(0));

                stops[(version.Index, version.Account, version.Kind)] = version;
            }

            await foreach (var row in RowsAsync(connection, StoredStopSides, cancellation))
            {
                stopHeld.Add((row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetString(3)));
            }

            var from = entered.Values.Select(variant => variant.Starts).Concat(stops.Values.Select(version => version!.Starts)).Append(night).Min();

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

        // An account's version of a kind: the one entered, or the one tonight enters, none where its long test has chosen no setting.
        StopVersion? StopOf(string index, string account, string kind)
        {
            if (!stops.TryGetValue((index, account, kind), out var version))
            {
                stops[(index, account, kind)] = version = (kind == StopVariants.Stop ? StopSetting.StopAlone : StopVariants.ChosenFor(tested, index, account)) is { } setting
                    ? new StopVersion(index, account, kind, setting, night, null)
                    : null;
            }

            return version;
        }

        StopVersion[] StopsOf(string index, string account) => [.. StopVariants.Kinds.Select(kind => StopOf(index, account, kind)).OfType<StopVersion>()];

        // The first night any version of an account counts its listings from.
        DateOnly Earliest(string index, string account) => StopsOf(index, account).Select(version => version.Starts).Append(Starts(index, account)).Min();

        bool StopHeld(StopVersion version, PaperTrade trade, string side) => version.Id is { } id && stopHeld.Contains((id, trade.Ticker, Text(trade.ListedOn), side));

        // The holdings an account bought elsewhere than its rule's own record, in its order's range or once the news let it, each
        // holding the stop and the take-profit that buy placed; the news read last, since it is laid over the range.
        // see: Quality at a fair price and Fundamentals buy only in the range their pages state
        var putOff = HeldFill.On((await reads.RangeFillsAsync()).Where(fill => PaperBooks.IsTheAccounts(fill.Index, fill.Owner, fill.Family)), night).Values
            .Concat(HeldFill.On(await reads.HeldFillsAsync(), night).Values)
            .Where(fill => fill.FilledOn is not null)
            .ToLookup(fill => (fill.Index, fill.Family, fill.Ticker, fill.PlacedOn ?? fill.Listed));

        // A holding's stop and take-profit as its own account's book stored them, or the page's book's where that keeps it.
        (decimal? Stop, decimal? TakeProfit) Placed(string index, string family, string account, PaperTrade trade) =>
            putOff[(index, family, trade.Ticker, trade.ListedOn)].LastOrDefault() is { } bought ? (bought.Stop, bought.TakeProfit)
            : levels.TryGetValue((index, family, account, trade.Ticker, trade.ListedOn), out var own) ? own
            : levels.GetValueOrDefault((index, family, string.Empty, trade.Ticker, trade.ListedOn));

        var accounts = new List<(string Index, string Account)>();
        var settings = PaperFiguresRun.SettingsOf(dataRoot);

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            var bars = new Dictionary<string, IReadOnlyList<SweepBar>>(StringComparer.Ordinal);

            async Task<IReadOnlyList<SweepBar>> BarsAsync(string ticker) =>
                bars.TryGetValue(ticker, out var kept) ? kept : bars[ticker] = await PlanTrades.BarsAsync(connection, null, ticker, night, cancellation);

            var closes = new Dictionary<string, IReadOnlyList<(DateOnly Session, double Close)>>(StringComparer.Ordinal);

            async Task<IReadOnlyList<(DateOnly Session, double Close)>> ClosesAsync(string series)
            {
                if (!closes.TryGetValue(series, out var kept))
                {
                    var read = new List<(DateOnly Session, double Close)>();

                    await foreach (var row in RowsAsync(connection, MarketCloses, cancellation, ("$series", series), ("$night", Text(night))))
                    {
                        read.Add((Day(row.GetString(0)), Statistic.FromPrice(Money.FromStorage(row.GetString(1)))));
                    }

                    closes[series] = kept = read;
                }

                return kept;
            }

            // What a widened trail reads beside a trade's bars, its stock's beta on the night that listed it and the VIX's closes; no
            // other setting reads either.
            async Task<(StopMarket Market, double? Beta)> MarketAsync(string index, PaperTrade trade, StopSetting setting)
            {
                if (setting.Trail?.Width != TrailWidth.Widened)
                {
                    return (new StopMarket([], new Dictionary<DateOnly, double>()), null);
                }

                var own = await ClosesAsync(VerdictSplits.SeriesOf(index));

                return (
                    new StopMarket(own, (await ClosesAsync(Ledger.LedgerMarket.Vix)).ToDictionary(one => one.Session, one => one.Close)),
                    await VerdictBetas.WorkedAsync(connection, trade.Ticker, trade.ListedOn, own, cancellation));
            }

            async Task AddAsync(string index, string account, PaperTrade trade, double? liveResult, Func<IReadOnlyList<SweepBar>, LaidTrade?>? lay)
            {
                var counted = trade.ListedOn >= Starts(index, account);
                var versions = StopsOf(index, account).Where(version => trade.ListedOn >= version.Starts).ToArray();

                if (trade.Ended is { } on && on <= night && liveResult is { } made)
                {
                    var own = new TakeProfitEnd(on, on, made, trade.Sale ?? trade.Buy, trade.EndedBy ?? DuringTheDay.OwnEnd, false, false);

                    if (counted && !Held(index, account, trade, TakeProfitVariants.AfterAClose))
                    {
                        sides.Add(new Side(index, account, trade, TakeProfitVariants.AfterAClose, own));
                    }

                    stopSides.AddRange(versions.Where(version => !StopHeld(version, trade, StopVariants.AsItsAccount)).Select(version => new StopSide(version, trade, StopVariants.AsItsAccount, own)));
                }

                var during = counted && !Held(index, account, trade, TakeProfitVariants.DuringTheDay);

                versions = [.. versions.Where(version => !StopHeld(version, trade, StopVariants.Own))];

                if (!during && versions.Length == 0)
                {
                    return;
                }

                if (lay is null)
                {
                    unread.Add($"{index} {account} {trade.Ticker}");

                    return;
                }

                if (lay(await BarsAsync(trade.Ticker)) is not { } laid)
                {
                    return;
                }

                if (during && laid.AtItsTakeProfit() is { } end)
                {
                    sides.Add(new Side(index, account, trade, TakeProfitVariants.DuringTheDay, end));
                }

                foreach (var version in versions)
                {
                    var (market, beta) = await MarketAsync(index, trade, version.Setting);

                    if (laid.Ended(laid.At(version.Setting, market, beta)) is { } sold)
                    {
                        stopSides.Add(new StopSide(version, trade, StopVariants.Own, sold));
                    }
                }
            }

            foreach (var index in WalkForwardTester.Indices)
            {
                var name = OwnStepCandidate.NameOf(index);
                var worked = await PaperWork.WorkAsync(reads, index, name, index == WalkForwardTester.LargeIndex, night, settings);

                foreach (var view in worked.Views.Where(view => view is { Standing: PaperAccountView.Live, Walk: not null }))
                {
                    var source = worked.Sources.First(one => one.Key == view.Key);
                    var starts = Earliest(index, view.Family);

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
                                ? Placed(index, view.Family, source.Words, trade) is { TakeProfit: not null } placed ? stored => OfBook(view.Family, trade with { Stop = null, ExitStop = placed.Stop, Target = placed.TakeProfit }, half, stored) : null
                                : planned?.Stop is { } stop ? stored => LaidTrade.OfOrder(planned.Order, planned.Entry, stop, planned.Listed, stored, planned.Missed is null ? null : planned.FilledOn) : null);
                    }
                }

                var walked = new List<PickerWalked>();
                var picks = Earliest(index, TakeProfitVariants.Picker);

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
                            stored => LaidTrade.OfPick(trade, pick.Hold, pick.Shape, stored));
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

        var versions = accounts.Distinct().SelectMany(account => StopsOf(account.Index, account.Account)).ToArray();
        var freshStops = versions.Where(version => version.Id is null).ToArray();
        var ids = versions.Where(version => version.Id is not null).ToDictionary(version => version, version => version.Id!.Value);

        foreach (var version in freshStops)
        {
            await using var insert = Command(
                writing, transaction, InsertStopVersion,
                ("$index_code", version.Index), ("$account", version.Account), ("$kind", version.Kind), ("$trail", StopSettings.Trail(version.Setting)),
                ("$begins", StopSettings.Starts(version.Setting)), ("$sells", StopSettings.Sells(version.Setting)), ("$takes", StopSettings.Takes(version.Setting)),
                ("$starts", Text(night)), ("$run_id", runId));

            ids[version] = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture);
        }

        foreach (var (version, trade, side, end) in stopSides)
        {
            await using var insert = Command(
                writing, transaction, InsertStopTrade,
                ("$variant_id", ids[version]), ("$ticker", trade.Ticker), ("$listed", Text(trade.ListedOn)), ("$side", side),
                ("$bought", Text(trade.Bought)), ("$buy", Money.ToStorage(trade.Buy)), ("$ended_on", Text(end.On)), ("$sold_on", Text(end.SoldOn)),
                ("$sale", Money.ToStorage(end.Sale)), ("$result", end.Result), ("$ended_by", end.End), ("$in_the_day", end.InTheDay ? 1L : 0L),
                ("$held_both", end.HeldBoth ? 1L : 0L), ("$run_id", runId));

            await insert.ExecuteNonQueryAsync(cancellation);
        }

        var unchosen = accounts.Distinct().Count(account => StopOf(account.Index, account.Account, StopVariants.Chosen) is null);
        var rows = fresh.Length + sides.Count + freshStops.Length + stopSides.Count;
        var detail = FormattableString.Invariant($"{fresh.Length} variant(s) entered, {sides.Count(side => side.Name == TakeProfitVariants.DuringTheDay)} trade(s) ended selling during the day and {sides.Count(side => side.Name == TakeProfitVariants.AfterAClose)} selling after a close")
            + FormattableString.Invariant($"; {freshStops.Length} version(s) selling at a stop another way entered, {stopSides.Count(side => side.Name == StopVariants.Own)} of their trade(s) ended and {stopSides.Count(side => side.Name == StopVariants.AsItsAccount)} of their accounts'")
            + (unchosen == 0 ? string.Empty : FormattableString.Invariant($"; no setting chosen yet for {unchosen} account(s)"))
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

    // A book's holding laid out with the stop its own book sells the rest at once half has sold.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    public static LaidTrade? OfBook(string family, PaperTrade trade, bool half, IReadOnlyList<SweepBar> stored) =>
        LaidTrade.OfHolding(trade, half, RestStop(family, trade), stored);

    // Whether a book sells half at its take-profit: its registration's exit where that states one, the book's own otherwise.
    static bool HalfOf(IReadOnlyList<CandidateRow> register, string candidate, BookExit own) =>
        register.LastOrDefault(row => row.Candidate == candidate) is { } row && RuleHooks.Of(CandidateEvaluator.Read(row.Parameters)).Book is { } line
            ? line.ExitOr(own).Half
            : own.Half;

    // A listing's order, a pick of the AI stock picker and a book's holding, each sold at its take-profit during the day.
    public static TakeProfitEnd? OfOrder(PlanOrder order, decimal entry, decimal ruleStop, DateOnly listed, IReadOnlyList<SweepBar> stored) =>
        LaidTrade.OfOrder(order, entry, ruleStop, listed, stored)?.AtItsTakeProfit();

    public static TakeProfitEnd? OfHolding(PaperTrade trade, bool half, decimal stopAfterHalf, IReadOnlyList<SweepBar> stored) =>
        LaidTrade.OfHolding(trade, half, stopAfterHalf, stored)?.AtItsTakeProfit();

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
