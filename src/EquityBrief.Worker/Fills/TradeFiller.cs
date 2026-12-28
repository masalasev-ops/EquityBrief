using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Returns;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// What the fill step did with one table's trades: how many it priced at the open, how many hold no next session or no
// open on it, how many still wait on their next session, how many it left as an earlier night priced them, and how many
// whose plan put up no risk at its close.
public sealed record FillCount(string Source, int Filled, int NoNextSession, int NoOpen, int Waiting, int Standing, int NoRisk = 0, int Selling = 0);

public sealed record FillOutcome(IReadOnlyList<FillCount> Sources)
{
    public int Filled => Sources.Sum(one => one.Filled);

    public int NoNextSession => Sources.Sum(one => one.NoNextSession);

    public int NoOpen => Sources.Sum(one => one.NoOpen);

    public int Waiting => Sources.Sum(one => one.Waiting);

    public int Standing => Sources.Sum(one => one.Standing);

    public int NoRisk => Sources.Sum(one => one.NoRisk);

    public int Selling => Sources.Sum(one => one.Selling);

    // The ended short-term dips this run compared with the index's other stocks, and those waiting on the sessions those
    // stocks' trades need.
    public int DipsCompared { get; init; }

    public int DipsWaiting { get; init; }
}

// The fill step. A trade is bought at the open of the session after the night that listed it, and every stored trade's
// table keeps the figures it was walked to at the listing's close as its writer wrote them: the registered rules' lists
// and books, the S&P 400's and 600's page lists and books, the S&P 500 variants' picks and the S&P 500 page list's
// scored plans. Each night after the forward returns, and by hand over every stored trade, it reads each trade's next
// session's open from the stored bars and prices the trade there through the core's one pricing function: its fill at
// the trade's own scale, whether that open was past its stop or its target, and its result, benchmark and edge at the
// open in the risk the close set. The benchmark's move is read over the members the index held that night with a bar on
// both sessions and a typical move stored, each by its own gap over its own risk, a book's over its size cut. A trade
// whose next session is not stored yet waits and has no row; one whose stock holds no bar or no open on it is written
// with why. A row is written again only while the trade's own figures it was priced from are still arriving, so a fill
// once complete stands as written, as the trades do, since the bars and typical moves it read are kept a year. From 21.14
// a swing trade that ended on a close's signal, its stop, its target or its trail, is sold at the open of the session
// after that close, its result and edge moved by that gap over the same risk and the session and the price it was sold
// at written beside them; its cap's or a time exit's close stands, and one whose sale's open is not stored yet holds no
// result until it is. From 21.17 the benchmark's members are sold the same way, each walked again from its own bars under
// the trade's plan and sold at its own open after the close that ended it, the benchmark waiting while any member's sale
// does. A short-term dip is bought, sold and stored by its own step, so of a dip it works the comparison alone and writes
// it beside the fill and the sale that step stored. It reads the store and writes its own table and its run log row, asks
// for nothing and calls no model, and moves no rule's version, since no source a rule pins changes.
// see: A short-term dip's trade is compared by the fill step and no rule, pick or trade moves because of it
// see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
// see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it
// see: Every swing trade is judged against a benchmark whose members are sold as the trade is, and no rule's version moves because of it
public sealed class TradeFiller(IClock clock, string databaseFile) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.KeptBar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.FamilyTrade, Touch.Read),
            new StoreTouch(Store.IndexFamilyTrade, Touch.Read),
            new StoreTouch(Store.IndexRuleTrade, Touch.Read),
            new StoreTouch(Store.RulePick, Touch.Read),
            new StoreTouch(Store.HeavyweightHolding, Touch.Read),
            new StoreTouch(Store.HeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightHolding, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.DipTrade, Touch.Read),
            new StoreTouch(Store.ForwardReturn, Touch.Read),
            new StoreTouch(Store.TradeFill, Touch.Read | Touch.Insert | Touch.Update),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Stage = "fills";

    public const string LargeIndex = "GSPC";

    // The S&P 500's own book of sector heavyweights, whose holdings name no rule and which its account reads.
    const string PageBook = "heavyweight_holding";

    // The tables holding the trades the step prices, in the order it reads them; a dip's own step prices its trades.
    public static IReadOnlyList<string> Sources { get; } =
    [
        "family_trade", "index_family_trade", "index_rule_trade", "rule_pick",
        PageBook, "heavyweight_rule_holding", "index_heavyweight_holding", "index_heavyweight_rule_holding",
        "forward_return",
    ];

    // One stored trade as the step reads it: where it is stored and its key there, its listing night, its buy and its
    // plan at the trade's own scale, its result and benchmark at the close, the stop's distance in typical moves where its
    // table keeps one, and a book's size cut.
    public sealed record StoredTrade(
        string Source,
        string Index,
        string Owner,
        string Ticker,
        DateOnly Session,
        double Entry,
        double? Stop,
        double? Target,
        double? RiskMoves,
        double? Result,
        double? Benchmark,
        IReadOnlyList<string>? Cut,
        bool Relative = false)
    {
        public bool Book => Cut is not null;

        // From 21.14 the session a swing trade ended on, the sessions it was given, the distance its stop trails where its
        // table keeps one, the exit of the menu it is walked under, nought for its rule's own, and a scored plan's outcome.
        public DateOnly? EndedOn { get; init; }

        public int? Cap { get; init; }

        public double? Trail { get; init; }

        public int Exit { get; init; }

        public string? Outcome { get; init; }

        // From 23.10 the plan a trade was kept under, which its own fill and sale stand in the next open's place for.
        public PlanOrder? Plan { get; init; }
    }

    // From 21.14 where a swing trade was sold: the session and the price at the trade's own scale, at the next session's
    // open after a close that signalled its stop, its target or its trail and at its own close for the cap or a time
    // exit, and its result sold there; none while that open is not stored yet.
    public sealed record TradeSale(DateOnly? On, double? Price, double? Result);

    // From 23.10 why a plan trade holds no fill: its plan's price was not reached within its window.
    public const string NotFilled = "its plan's price was not reached within its window";

    const string NewestSession = "SELECT MAX(session_date) FROM bar;";

    const string Sessions = "SELECT session_date FROM bar UNION SELECT session_date FROM kept_bar ORDER BY 1;";

    const string StandingFills = "SELECT source, index_code, owner, ticker, session_date, result, benchmark, reason FROM trade_fill;";

    const string FamilyTrades = "SELECT candidate, ticker, session_date, entry, stop, target, risk_moves, result, benchmark, ended_on, cap, exit, plan FROM family_trade;";

    const string IndexFamilyTrades = "SELECT index_code, family, ticker, session_date, entry, stop, target, risk_moves, result, benchmark, ended_on, cap, exit, trail FROM index_family_trade;";

    const string IndexRuleTrades = "SELECT index_code, candidate, ticker, session_date, entry, stop, target, risk_moves, result, benchmark, ended_on, cap, exit, trail, plan FROM index_rule_trade;";

    const string RulePicks = "SELECT index_code, rule, ticker, session_date, entry, stop, target, result, ended_on, cap, plan, benchmark FROM rule_pick;";

    const string LargeBook = "SELECT ticker, entered_on, entry_close, result, cut_return, cut FROM heavyweight_holding;";

    const string LargeRuleBooks = "SELECT candidate, ticker, entered_on, entry_close, result, cut_return, cut FROM heavyweight_rule_holding;";

    const string IndexBooks = "SELECT index_code, ticker, entered_on, entry_close, result, cut_return, cut FROM index_heavyweight_holding;";

    const string IndexRuleBooks = "SELECT index_code, candidate, ticker, entered_on, entry_close, result, cut_return, cut FROM index_heavyweight_rule_holding;";

    // The S&P 500 page list's scored plans: each a plan bought at the listing's close, its risk a share of that close and
    // its result its return over that risk, its target where its break-even states one. The filler writes a plan's risk
    // once the plan resolves, so a plan the list traded that is still open is read with none; the market's two session
    // horizons and the twenty-session context carry no plan, and a reason's setup is read only where its risk is written.
    static readonly string ScoredPlans = $@"
        SELECT horizon, ticker, session_date, return_pct, planned_risk, break_even, outcome, resolved_on
        FROM forward_return
        WHERE planned_risk > 0
           OR horizon NOT IN ('{ForwardReturnSeries.FiveSessions}', '{ForwardReturnSeries.TwentyOneSessions}', '{ForwardReturnSeries.Setup}', '{ForwardReturnSeries.SwingTwenty}', '{ForwardReturnSeries.ClearTwenty}');";

    const string Members = "SELECT index_code, ticker, joined, \"left\" FROM membership;";

    const string UpsertFill = @"
        INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, sold_on, sale, filled_at)
        VALUES ($source, $index, $owner, $ticker, $session, $filled_on, $fill, $past, $result, $benchmark, $members, $edge, $reason, $sold_on, $sale, $filled_at)
        ON CONFLICT (source, index_code, owner, ticker, session_date) DO UPDATE SET
            filled_on = excluded.filled_on, fill = excluded.fill, past = excluded.past, result = excluded.result,
            benchmark = excluded.benchmark, members = excluded.members, edge = excluded.edge, reason = excluded.reason,
            sold_on = excluded.sold_on, sale = excluded.sale, filled_at = excluded.filled_at;";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows_written, 0, 0, '0', $detail);";

    // `again` prices every stored trade over what an earlier run wrote, as the remedy does; `only` prices again the trades it
    // names and no other, so a remedy booking a listed correction re-prices nothing beside it.
    public async Task<FillOutcome> RunAsync(string runId, bool again = false, IReadOnlySet<(string Source, string Index, string Owner, string Ticker, DateOnly Session)>? only = null, CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var calendar = new List<DateOnly>();

        await using (var command = Command(connection, null, Sessions, []))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                calendar.Add(Date(reader.GetString(0)));
            }
        }

        var trades = await TradesAsync(connection, cancellation);
        var standing = await StandingAsync(connection, cancellation);

        // A trade closed because its version was replaced keeps the sale its closing wrote, and an order cancelled with one its words, however
        // often the rest are priced again.
        // see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
        bool Shut(StoredTrade trade) =>
            standing.TryGetValue(Key(trade), out var row) && (Core.Paper.ReplacedTrades.Is(row.Reason) || Core.Paper.PlanOrderWords.IsReplaced(row.Reason));

        var due = trades.Where(trade => !Shut(trade) && (only is not null ? only.Contains(Key(trade)) : again || Due(trade, standing.TryGetValue(Key(trade), out var held) ? held : null))).ToArray();
        var dueKeys = due.Select(Key).ToHashSet();
        var next = due
            .Select(trade => trade.Session)
            .Distinct()
            .ToDictionary(session => session, session => NextOf(calendar, session));
        var read = await PricesAsync(connection, due, next, cancellation);
        var benchmarked = due.Where(trade => !trade.Book && trade.Benchmark is not null).Select(trade => trade.Session).ToArray();
        var paths = benchmarked.Length > 0
            ? await MemberPathsAsync(connection, benchmarked.Min(), cancellation)
            : new Dictionary<string, MemberPath>(StringComparer.Ordinal);
        var counts = Sources.ToDictionary(source => source, _ => new int[7], StringComparer.Ordinal);

        foreach (var trade in trades)
        {
            if (!dueKeys.Contains(Key(trade)))
            {
                counts[trade.Source][4]++;
            }
        }

        var filledAt = clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var written = 0;
        var registered = await new PaperReads(databaseFile).RegisteredCandidatesAsync();
        var replacedOn = Core.Paper.PlanOrderWords.ReplacedOn(registered);

        // Each registered rule's evaluator, which names the live books that buy in a range from their first ranged night.
        // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
        var evaluators = registered.GroupBy(row => row.Candidate, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Last().Evaluator, StringComparer.Ordinal);

        // see: The S&P 500's Sector heavyweights account buys in the range its orders state from the reshuffle of January 2027
        bool InRange(StoredTrade trade) => trade.Source == PageBook
            ? trade.Session >= BookRanges.PageBookFrom
            : BookRanges.Ranged(evaluators.GetValueOrDefault(trade.Owner), trade.Session);

        // The ended dips holding no comparison, worked before the write begins so no lock is held while their members are walked,
        // and none once the operator has stopped the dip.
        var dips = (Core.Candidates.StoppedStrategies.Is(Core.Families.DipRule.Name) ? [] : await DipComparisons.EndedAsync(connection, cancellation))
            .Where(dip => only is null
                ? again || !(standing.TryGetValue((DipComparisons.Source, dip.Index, dip.Rule, dip.Ticker, dip.Session), out var held) && held.Result == dip.Result)
                : only.Contains((DipComparisons.Source, dip.Index, dip.Rule, dip.Ticker, dip.Session)))
            .ToArray();
        var compared = await DipComparisons.WorkedAsync(connection, [.. dips.Where(dip => DipComparisons.IsReady(dip, calendar))], calendar, cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var dip in compared)
        {
            await ExecuteAsync(connection, transaction, UpsertFill,
            [
                ("$source", DipComparisons.Source), ("$index", dip.Trade.Index), ("$owner", dip.Trade.Rule), ("$ticker", dip.Trade.Ticker),
                ("$session", Stamp(dip.Trade.Session)), ("$filled_on", Stamp(dip.Trade.BoughtOn)), ("$fill", Money.ToStorage(dip.Trade.Fill)),
                ("$past", dip.Trade.Past is { } opened ? opened : DBNull.Value), ("$result", dip.Trade.Result),
                ("$benchmark", dip.Benchmark is { } mean ? mean : DBNull.Value), ("$members", dip.Members),
                ("$edge", dip.Edge is { } edge ? edge : DBNull.Value), ("$reason", DBNull.Value),
                ("$sold_on", Stamp(dip.Trade.EndedOn)), ("$sale", Money.ToStorage(dip.Trade.Sale)), ("$filled_at", filledAt),
            ], cancellation);

            written++;
        }

        foreach (var trade in due)
        {
            // From 23.10 a trade kept under a plan is priced at its plan's own fill and sale rather than the next open: no row
            // while it waits for its level, a row saying so where its window passed unfilled, and its result in the risk its
            // rule's own plan set at its close, its benchmark the same plan's on every member, as its writer stored them.
            if (trade.Plan is { } order && calendar.Count > 0)
            {
                var bars = PlanBars.Of(await PlanTrades.BarsAsync(connection, transaction, trade.Ticker, calendar[^1], cancellation));
                var placed = PlanTrades.Where(order, Statistic.ToPrice(trade.Entry), Statistic.ToPrice(trade.Stop ?? 0), trade.Session, bars);

                // From the operator's word of 2026-11-24, item 3, a live rule's order still unfilled when the revision that
                // placed it is replaced dies with it: its row says so, and no later night fills it. An order already filled,
                // its row holding its fill, stays its revision's trade.
                // see: An order its revision placed and never filled is cancelled when the revision is replaced, and every page says so
                if (replacedOn(trade.Index, trade.Owner, trade.Session) is { } replaced && replaced <= calendar[^1]
                    && (placed?.FilledOn is null || placed.FilledOn >= replaced)
                    && !(standing.TryGetValue(Key(trade), out var standingRow) && standingRow.Reason is null))
                {
                    counts[trade.Source][1]++;

                    await ExecuteAsync(connection, transaction, UpsertFill,
                    [
                        ("$source", trade.Source), ("$index", trade.Index), ("$owner", trade.Owner), ("$ticker", trade.Ticker),
                        ("$session", Stamp(trade.Session)), ("$filled_on", DBNull.Value), ("$fill", DBNull.Value), ("$past", DBNull.Value),
                        ("$result", DBNull.Value), ("$benchmark", DBNull.Value), ("$members", DBNull.Value), ("$edge", DBNull.Value),
                        ("$reason", Core.Paper.PlanOrderWords.Replaced(replaced)), ("$sold_on", DBNull.Value), ("$sale", DBNull.Value),
                        ("$filled_at", filledAt),
                    ], cancellation);

                    written++;

                    continue;
                }

                // An order in a range says which side of it kept it from buying, and is over the evening that is known: one whose stock
                // opened under its floor on its first session, though the rule's own list waits for its second.
                // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
                var outside = placed?.FilledOn is null && order.Range is { } within ? SideOf(bars, trade.Session, within) : null;

                if (placed is null && outside is not null)
                {
                    placed = new PlanWhere(null, null, null);
                }

                if (placed is not { } where)
                {
                    counts[trade.Source][3]++;

                    continue;
                }

                var planResult = where.End?.Result;
                double? planEdge = planResult is { } made && trade.Benchmark is { } against ? made - against : null;

                counts[trade.Source][where.FilledOn is null ? 1 : 0]++;

                await ExecuteAsync(connection, transaction, UpsertFill,
                [
                    ("$source", trade.Source), ("$index", trade.Index), ("$owner", trade.Owner), ("$ticker", trade.Ticker),
                    ("$session", Stamp(trade.Session)), ("$filled_on", where.FilledOn is { } planFilledOn ? Stamp(planFilledOn) : DBNull.Value),
                    ("$fill", where.Fill is { } planFill ? Money.ToStorage(Statistic.ToPrice(planFill)) : DBNull.Value),
                    ("$past", DBNull.Value),
                    ("$result", planResult is { } planMade ? planMade : DBNull.Value),
                    ("$benchmark", planResult is not null && trade.Benchmark is { } planBenchmark ? planBenchmark : DBNull.Value),
                    ("$members", DBNull.Value),
                    ("$edge", planEdge is { } planEdgeHeld ? planEdgeHeld : DBNull.Value),
                    ("$reason", where.FilledOn is not null ? DBNull.Value : outside is { } side ? BuyRanges.NotBoughtWords(side) : NotFilled),
                    ("$sold_on", where.End?.SoldOn is { } planSoldOn && planResult is not null ? Stamp(planSoldOn) : DBNull.Value),
                    ("$sale", where.End?.Sold is { } planSold && planResult is not null ? Money.ToStorage(Statistic.ToPrice(planSold)) : DBNull.Value),
                    ("$filled_at", filledAt),
                ], cancellation);

                written++;

                continue;
            }

            if (next[trade.Session] is not { } on)
            {
                counts[trade.Source][3]++;

                continue;
            }

            // A live book's buy from its first ranged night is bought in its range from the night's close: no row while its
            // order at the ceiling still stands, a row saying so where it opened under the floor or stayed above the ceiling,
            // and otherwise priced at the open or the ceiling of the session it filled on.
            (DateOnly On, double Price)? ranged = null;

            if (!trade.Relative && trade.Plan is null && InRange(trade) && calendar.Count > 0)
            {
                var bars = PlanBars.Of(await PlanTrades.BarsAsync(connection, transaction, trade.Ticker, calendar[^1], cancellation));
                var at = bars.IndexOf(trade.Session);

                // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
                var traded = at >= 0 ? bars.AsTradedOn(at) : bars;

                if (at >= 0 && read.Moves.TryGetValue((trade.Ticker, trade.Session), out var move) && BookRanges.Of(traded.Closes[at], move) is { } range)
                {
                    var walked = BuyRanges.FillOf(traded.Opens, traded.Lows, at, range);

                    if (walked.Waiting)
                    {
                        counts[trade.Source][3]++;

                        continue;
                    }

                    if (walked.NotBought is { } side)
                    {
                        counts[trade.Source][1]++;

                        await ExecuteAsync(connection, transaction, UpsertFill,
                        [
                            ("$source", trade.Source), ("$index", trade.Index), ("$owner", trade.Owner), ("$ticker", trade.Ticker),
                            ("$session", Stamp(trade.Session)), ("$filled_on", DBNull.Value), ("$fill", DBNull.Value), ("$past", DBNull.Value),
                            ("$result", DBNull.Value), ("$benchmark", DBNull.Value), ("$members", DBNull.Value), ("$edge", DBNull.Value),
                            ("$reason", BuyRanges.NotBoughtWords(side)), ("$sold_on", DBNull.Value), ("$sale", DBNull.Value),
                            ("$filled_at", filledAt),
                        ], cancellation);

                        written++;

                        continue;
                    }

                    // The price as traded, carried on the stored bars' scale at the night, which the pricing below scales to the trade's.
                    ranged = (bars.Sessions[walked.Fill!.Value.Bar], CarriedToStored(walked.Fill.Value.Price, bars.Closes[at], traded.Closes[at]));
                }
            }

            var (fill, reason) = Price(trade, on, read, ranged);
            TradeSale? sale = null;

            if (fill is { Result: { } bought } && !trade.Book && trade.EndedOn is { } endedOn)
            {
                sale = Sold(trade, bought, await PathAsync(connection, transaction, trade.Ticker, trade.Session, NextOf(calendar, endedOn) ?? endedOn, cancellation));
                fill = fill with { Result = sale.Result };
            }

            // From 21.17 a swing trade's benchmark with its members sold as the trade is, waiting with it on their sales.
            if (fill is { Benchmark: { } boughtBenchmark } && !trade.Book)
            {
                fill = fill with { Benchmark = BenchmarkSale(trade, read, paths) is { } moved ? boughtBenchmark + moved : null };
            }

            if (fill is not null && !trade.Book)
            {
                fill = fill with { Edge = fill.Result is { } made && fill.Benchmark is { } against ? made - against : null };
            }

            counts[trade.Source][fill is not null ? 0 : reason == TradeFills.NoOpen ? 2 : reason == TradeFills.NoRisk ? 5 : 1]++;
            counts[trade.Source][6] += sale is { Result: null, On: null } ? 1 : 0;

            await ExecuteAsync(connection, transaction, UpsertFill,
            [
                ("$source", trade.Source), ("$index", trade.Index), ("$owner", trade.Owner), ("$ticker", trade.Ticker),
                ("$session", Stamp(trade.Session)), ("$filled_on", fill is null ? DBNull.Value : Stamp(fill.On)),
                ("$fill", fill is null ? DBNull.Value : Money.ToStorage(Statistic.ToPrice(fill.Fill))),
                ("$past", fill?.Past is { } past ? past : DBNull.Value),
                ("$result", fill?.Result is { } result ? result : DBNull.Value),
                ("$benchmark", fill?.Benchmark is { } benchmark ? benchmark : DBNull.Value),
                ("$members", fill is { Members: > 0 } ? fill.Members : fill is { Result: not null } && trade.Benchmark is not null ? 0 : DBNull.Value),
                ("$edge", fill?.Edge is { } edge ? edge : DBNull.Value),
                ("$reason", reason is null ? DBNull.Value : reason),
                ("$sold_on", sale?.On is { } soldOn && sale.Result is not null ? Stamp(soldOn) : DBNull.Value),
                ("$sale", sale?.Price is { } price && sale.Result is not null ? Money.ToStorage(Statistic.ToPrice(price)) : DBNull.Value),
                ("$filled_at", filledAt),
            ], cancellation);

            written++;
        }

        var outcome = new FillOutcome([.. Sources.Select(source => new FillCount(source, counts[source][0], counts[source][1], counts[source][2], counts[source][3], counts[source][4], counts[source][5], counts[source][6]))])
        {
            DipsCompared = compared.Count,
            DipsWaiting = dips.Length - compared.Count,
        };

        await ExecuteAsync(connection, transaction, AppendRun,
        [
            ("$run_id", runId), ("$stage", Stage), ("$started_at", started.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$ended_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)), ("$rows_written", written), ("$detail", Detail(outcome)),
        ], cancellation);

        await transaction.CommitAsync(cancellation);

        return outcome;
    }

    // A range's buy price as traded carried back to the stored bars' scale at its night: the price times the night's stored close
    // over its close as traded, the ratio taken first, as the replay's figures were made.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public static double CarriedToStored(double price, double storedClose, double tradedClose) => price * (storedClose / tradedClose);

    // The step's row in words: the trades priced at the open, those holding no next session or no open on it, those whose
    // plan put up no risk, those waiting on their next session, those an earlier night priced in full, and from 21.14 those
    // ended on a close's signal whose sale waits on the open after it.
    public static string Detail(FillOutcome outcome) => FormattableString.Invariant(
        $"{outcome.Filled} trade(s) priced at the next session's open, {outcome.NoNextSession} whose stock holds no bar on its next session, {outcome.NoOpen} with no open on it, {outcome.NoRisk} whose plan put up no risk at its close, {outcome.Waiting} buying at the next open, {outcome.Standing} standing as priced before, {outcome.Selling} selling at the next open")
        + (outcome.DipsCompared + outcome.DipsWaiting > 0
            ? FormattableString.Invariant($", {outcome.DipsCompared} short-term dip(s) compared with the index's other stocks and {outcome.DipsWaiting} waiting on their sessions")
            : string.Empty);

    // A trade is priced again while it holds no row, or while its own figures have arrived since its row was written: a
    // result, or a benchmark, that its row holds none of.
    static bool Due(StoredTrade trade, (double? Result, double? Benchmark, string? Reason)? held) =>
        held is not { } row
        || (row.Reason is null && ((trade.Result is not null && row.Result is null) || (trade.Benchmark is not null && row.Benchmark is null)));

    // The side of its range that kept an order from buying, by its stock's sessions as they traded on its night's shares; none where
    // it bought, still waits, or its stock holds no bar on its night.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public static string? SideOf(PlanBars bars, DateOnly night, BuyRange range)
    {
        var at = bars.IndexOf(night);

        return at >= 0 && bars.AsTradedOn(at) is var traded ? BuyRanges.FillOf(traded.Opens, traded.Lows, at, range).NotBought : null;
    }

    // The first stored session after a listing night, none where the store holds none yet.
    public static DateOnly? NextOf(IReadOnlyList<DateOnly> calendar, DateOnly session)
    {
        var at = calendar is List<DateOnly> list ? list.BinarySearch(session) : -1;
        var from = at >= 0 ? at + 1 : ~at;

        return from < calendar.Count ? calendar[from] : null;
    }

    // What the step reads of the bars and the typical moves for the trades it prices: each stock's open and close on a
    // listing night and on the session after it, its typical move on the night, and the indices' members on each night.
    public sealed record FillPrices(
        IReadOnlyDictionary<(string Ticker, DateOnly Session), (double Open, double Close)> Bars,
        IReadOnlyDictionary<(string Ticker, DateOnly Session), double> Moves,
        IReadOnlyList<(string Index, string Ticker, DateOnly? Joined, DateOnly? Left)> Spans,
        IReadOnlyDictionary<DateOnly, DateOnly?> Next)
    {
        public IEnumerable<string> MembersOn(string index, DateOnly session) =>
            Spans
                .Where(span => span.Index == index && (span.Joined is not { } joined || joined <= session) && (span.Left is not { } left || left > session))
                .Select(span => span.Ticker)
                .Distinct(StringComparer.Ordinal);
    }

    // One trade priced at its next session's open, or why it is not: its stock holding no bar on the night or on the
    // session after, or no open there. A live book's buy bought in its range is priced at the session and the price its range
    // filled at, as the bars hold them now, its benchmark's members still bought at their next session's open.
    public static (TradeFill? Fill, string? Reason) Price(StoredTrade trade, DateOnly on, FillPrices read, (DateOnly On, double Price)? ranged = null)
    {
        if (!read.Bars.TryGetValue((trade.Ticker, trade.Session), out var night) || !(night.Close > 0)
            || !read.Bars.TryGetValue((trade.Ticker, on), out var after))
        {
            return (null, TradeFills.NoNextSession);
        }

        if (!(after.Open > 0))
        {
            return (null, TradeFills.NoOpen);
        }

        // A plan stated as shares of its close is priced at the night's close as the bars hold it.
        if (trade.Relative)
        {
            trade = trade with { Entry = night.Close, Stop = trade.Stop * night.Close, Target = trade.Target * night.Close };
        }

        // The open at the trade's own scale: the bars as stored now over the close the trade was bought at.
        var scale = trade.Entry / night.Close;
        var open = (ranged?.Price ?? after.Open) * scale;
        var filledOn = ranged?.On ?? on;

        if (trade.Book)
        {
            var cut = trade.Cut!
                .Select(ticker => read.Bars.TryGetValue((ticker, trade.Session), out var was) && read.Bars.TryGetValue((ticker, on), out var then)
                    ? new FillMember(true, was.Close, was.Close, then.Open)
                    : new FillMember(false, 0, 0, null))
                .ToArray();

            return Priced(TradeFills.Holding(filledOn, trade.Entry, open, trade.Result, trade.Benchmark, cut));
        }

        var riskMoves = RiskMovesOf(trade, read);
        var members = trade.Benchmark is null || riskMoves is not { } moves
            ? []
            : read.MembersOn(trade.Index, trade.Session)
                .Select(ticker => read.Bars.TryGetValue((ticker, trade.Session), out var was) && read.Bars.TryGetValue((ticker, on), out var then) && read.Moves.TryGetValue((ticker, trade.Session), out var typical) && typical > 0
                    ? new FillMember(true, was.Close, moves * typical, then.Open)
                    : new FillMember(false, 0, 0, null))
                .ToArray();

        return Priced(TradeFills.Swing(filledOn, trade.Entry, trade.Stop, trade.Target, open, trade.Result, trade.Benchmark, members));
    }

    // An open held and no fill is a plan that put up no risk at its close.
    static (TradeFill? Fill, string? Reason) Priced(TradeFill? fill) => fill is null ? (null, TradeFills.NoRisk) : (fill, null);

    // The stop's distance in typical moves: the trade's own where its table keeps one, else read off its stock's typical
    // move on the night at the trade's own scale.
    static double? RiskMovesOf(StoredTrade trade, FillPrices read) =>
        trade.RiskMoves is > 0 ? trade.RiskMoves
            : trade.Stop is { } floor && read.Moves.TryGetValue((trade.Ticker, trade.Session), out var move) && move > 0
                && read.Bars.TryGetValue((trade.Ticker, trade.Session), out var night) && night.Close > 0
                ? (trade.Entry - floor) / (move * (trade.Entry / night.Close))
                : null;

    // One stock's sessions from the first listing night a due trade's benchmark reads, oldest first, each one's open and
    // close as the bars hold them now.
    public sealed record MemberPath(DateOnly[] Sessions, double[] Opens, double[] Closes, double[]? Highs = null);

    // From 21.17 what the members' sales move a swing trade's benchmark by, in each member's own risk: the same plan on
    // every member the index held that night with a bar and a typical move, its stop the trade's typical moves under the
    // member's close and its target or its trail the trade's multiple of the member's own risk, walked again from the
    // member's closes under the exit of the menu the trade is walked under or its rule's own, and sold at the open after
    // the close that ended it where its end calls for one, as the trade is; none while any member's sale's open is not
    // stored yet, so the benchmark waits on its members as the trade waits on its own sale, and nought where no member's
    // walk ended.
    // see: Every swing trade is judged against a benchmark whose members are sold as the trade is, and no rule's version moves because of it
    public static double? BenchmarkSale(StoredTrade trade, FillPrices read, IReadOnlyDictionary<string, MemberPath> paths)
    {
        if (trade.Book || trade.Relative || trade.Stop is not { } stop || !(trade.Entry > stop) || trade.Cap is not { } cap || RiskMovesOf(trade, read) is not { } riskMoves)
        {
            return 0;
        }

        var risk = trade.Entry - stop;
        double? reward = trade.Target is { } target ? (target - trade.Entry) / risk : null;
        double? trailRisks = reward is null && trade.Trail is { } trail ? trail / risk : null;
        var choice = EquityBrief.Core.Loop.ExitMenu.Of(trade.Exit);
        var walked = new List<(SetupOutcome, double?)>();

        foreach (var ticker in read.MembersOn(trade.Index, trade.Session))
        {
            if (!paths.TryGetValue(ticker, out var path) || !read.Moves.TryGetValue((ticker, trade.Session), out var move) || !(move > 0))
            {
                continue;
            }

            var bar = Array.BinarySearch(path.Sessions, trade.Session);
            var entry = bar >= 0 ? path.Closes[bar] : 0;
            var memberRisk = riskMoves * move;

            if (bar < 0 || !(entry > 0) || !(memberRisk > 0) || entry - memberRisk <= 0)
            {
                continue;
            }

            var anchor = new SetupAnchor(trade.Session, entry, entry - memberRisk, reward is { } r ? entry + (r * memberRisk) : null, trailRisks is { } t ? t * memberRisk : null, cap, riskMoves);
            var outcome = EquityBrief.Core.Loop.ExitMenu.Replay(path.Closes, bar, anchor, move, choice, path.Opens, path.Highs ?? []);
            double Close(int at) => path.Closes[at];
            double? OpenAfter(int at) => at + 1 < path.Opens.Length && path.Opens[at + 1] > 0 ? path.Opens[at + 1] : null;

            walked.Add((outcome, ExitFills.SaleMove(outcome, Close, OpenAfter, bar, memberRisk, ExitFills.HalfSoldOn(Close, bar, anchor, choice, outcome))));
        }

        var (mean, _, waiting) = ExitFills.SaleMoves(walked);

        return waiting > 0 ? null : mean;
    }

    // Every stock's path from the first session given, the kept bars' first, read once for the trades whose benchmark a
    // night prices.
    public static async Task<IReadOnlyDictionary<string, MemberPath>> MemberPathsAsync(SqliteConnection connection, DateOnly from, CancellationToken cancellation)
    {
        var rows = new Dictionary<string, SortedDictionary<DateOnly, (double Open, double Close, double High)>>(StringComparer.Ordinal);

        foreach (var table in new[] { "kept_bar", "bar" })
        {
            await using var command = Command(connection, null, $"SELECT ticker, session_date, open, close, high FROM {table} WHERE session_date >= $from;", [("$from", Stamp(from))]);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (!rows.TryGetValue(reader.GetString(0), out var path))
                {
                    rows[reader.GetString(0)] = path = [];
                }

                path[Date(reader.GetString(1))] = (Price(reader, 2) ?? 0, Price(reader, 3) ?? 0, Price(reader, 4) ?? 0);
            }
        }

        return rows.ToDictionary(
            pair => pair.Key,
            pair => new MemberPath([.. pair.Value.Keys], [.. pair.Value.Values.Select(one => one.Open)], [.. pair.Value.Values.Select(one => one.Close)], [.. pair.Value.Values.Select(one => one.High)]),
            StringComparer.Ordinal);
    }

    static (string, string, string, string, DateOnly) Key(StoredTrade trade) => (trade.Source, trade.Index, trade.Owner, trade.Ticker, trade.Session);

    // One trade's stored fill row in words, or none where it holds no row: what the fill step by hand prints of a trade it
    // was named, before it prices the trade again and after.
    public static async Task<string> RowAsync(string databaseFile, (string Source, string Index, string Owner, string Ticker, DateOnly Session) trade, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = Command(connection, null, @"
            SELECT filled_on, fill, sold_on, sale, result, reason FROM trade_fill
            WHERE source = $source AND index_code = $index AND owner = $owner AND ticker = $ticker AND session_date = $session;",
            [("$source", trade.Source), ("$index", trade.Index), ("$owner", trade.Owner), ("$ticker", trade.Ticker), ("$session", Stamp(trade.Session))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation))
        {
            return "no row";
        }

        string Of(int at) => reader.IsDBNull(at) ? "-" : Convert.ToString(reader.GetValue(at), CultureInfo.InvariantCulture)!;

        return $"bought {Of(0)} at {Of(1)}, sold {Of(2)} at {Of(3)}, result {Of(4)}, reason {Of(5)}";
    }

    // Whether the store holds the trade a fill by hand was named, so a name matching no stored trade is refused rather than
    // pricing nothing.
    public static async Task<bool> HoldsAsync(string databaseFile, (string Source, string Index, string Owner, string Ticker, DateOnly Session) trade, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return trade.Source == DipComparisons.Source
            ? (await DipComparisons.EndedAsync(connection, cancellation)).Any(dip => (dip.Index, dip.Rule, dip.Ticker, dip.Session) == (trade.Index, trade.Owner, trade.Ticker, trade.Session))
            : (await TradesAsync(connection, cancellation)).Any(stored => Key(stored) == trade);
    }

    async Task<Dictionary<(string, string, string, string, DateOnly), (double? Result, double? Benchmark, string? Reason)>> StandingAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var held = new Dictionary<(string, string, string, string, DateOnly), (double?, double?, string?)>();

        await using var command = Command(connection, null, StandingFills, []);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            held[(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), Date(reader.GetString(4)))] =
                (Real(reader, 5), Real(reader, 6), reader.IsDBNull(7) ? null : reader.GetString(7));
        }

        return held;
    }

    // Every stored trade of the nine tables.
    public static async Task<List<StoredTrade>> TradesAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var trades = new List<StoredTrade>();

        async Task ReadAsync(string sql, Func<SqliteDataReader, StoredTrade?> read)
        {
            await using var command = Command(connection, null, sql, []);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (read(reader) is { } trade)
                {
                    trades.Add(trade);
                }
            }
        }

        // A trailing plan the S&P 500's lists keep stores no trail, since the breakout trails the highest close by the
        // distance its stop sits under the buy.
        await ReadAsync(FamilyTrades, reader => new StoredTrade("family_trade", LargeIndex, reader.GetString(0), reader.GetString(1), Date(reader.GetString(2)),
            Price(reader, 3)!.Value, Price(reader, 4), Price(reader, 5), Real(reader, 6), Real(reader, 7), Real(reader, 8), null)
        {
            EndedOn = DateOf(reader, 9), Cap = Whole(reader, 10), Exit = Whole(reader, 11) ?? 0,
            Trail = reader.IsDBNull(5) && Price(reader, 4) is { } stop ? Price(reader, 3)!.Value - stop : null,
            Plan = reader.IsDBNull(12) ? null : PlanOrder.FromJson(reader.GetString(12)),
        });
        await ReadAsync(IndexFamilyTrades, reader => new StoredTrade("index_family_trade", reader.GetString(0), reader.GetString(1), reader.GetString(2), Date(reader.GetString(3)),
            Price(reader, 4)!.Value, Price(reader, 5), Price(reader, 6), Real(reader, 7), Real(reader, 8), Real(reader, 9), null)
        {
            EndedOn = DateOf(reader, 10), Cap = Whole(reader, 11), Exit = Whole(reader, 12) ?? 0, Trail = Price(reader, 13),
        });
        await ReadAsync(IndexRuleTrades, reader => new StoredTrade("index_rule_trade", reader.GetString(0), reader.GetString(1), reader.GetString(2), Date(reader.GetString(3)),
            Price(reader, 4)!.Value, Price(reader, 5), Price(reader, 6), Real(reader, 7), Real(reader, 8), Real(reader, 9), null)
        {
            EndedOn = DateOf(reader, 10), Cap = Whole(reader, 11), Exit = Whole(reader, 12) ?? 0, Trail = Price(reader, 13),
            Plan = reader.IsDBNull(14) ? null : PlanOrder.FromJson(reader.GetString(14)),
        });
        await ReadAsync(RulePicks, reader => new StoredTrade("rule_pick", reader.GetString(0), reader.GetString(1), reader.GetString(2), Date(reader.GetString(3)),
            Price(reader, 4)!.Value, Price(reader, 5), Price(reader, 6), null, Real(reader, 7), Real(reader, 11), null)
        {
            EndedOn = DateOf(reader, 8), Cap = Whole(reader, 9),
            Plan = reader.IsDBNull(10) ? null : PlanOrder.FromJson(reader.GetString(10)),
        });
        await ReadAsync(LargeBook, reader => new StoredTrade("heavyweight_holding", LargeIndex, string.Empty, reader.GetString(0), Date(reader.GetString(1)),
            Price(reader, 2)!.Value, null, null, null, Real(reader, 3), Real(reader, 4), CutOf(reader, 5)));
        await ReadAsync(LargeRuleBooks, reader => new StoredTrade("heavyweight_rule_holding", LargeIndex, reader.GetString(0), reader.GetString(1), Date(reader.GetString(2)),
            Price(reader, 3)!.Value, null, null, null, Real(reader, 4), Real(reader, 5), CutOf(reader, 6)));
        await ReadAsync(IndexBooks, reader => new StoredTrade("index_heavyweight_holding", reader.GetString(0), string.Empty, reader.GetString(1), Date(reader.GetString(2)),
            Price(reader, 3)!.Value, null, null, null, Real(reader, 4), Real(reader, 5), CutOf(reader, 6)));
        await ReadAsync(IndexRuleBooks, reader => new StoredTrade("index_heavyweight_rule_holding", reader.GetString(0), reader.GetString(1), reader.GetString(2), Date(reader.GetString(3)),
            Price(reader, 4)!.Value, null, null, null, Real(reader, 5), Real(reader, 6), CutOf(reader, 7)));

        // A scored plan is stated as shares of its close, read here at a close of one and priced at the night's own close
        // as the bars hold it: its stop its risk's share under it, its target the reward its break-even states over that
        // risk, and its result its return over its risk. One whose risk is not written yet has no stop and no result.
        await ReadAsync(ScoredPlans, reader =>
        {
            if (Real(reader, 4) is not { } planned || !(planned > 0))
            {
                return new StoredTrade("forward_return", LargeIndex, reader.GetString(0), reader.GetString(1), Date(reader.GetString(2)),
                    1, null, null, null, null, null, null, Relative: true);
            }

            var risk = planned / 100;
            double? target = Real(reader, 5) is { } share && share > 0 && share < 100 ? 1 + (risk * (1 - (share / 100)) / (share / 100)) : null;

            return new StoredTrade("forward_return", LargeIndex, reader.GetString(0), reader.GetString(1), Date(reader.GetString(2)),
                1, 1 - risk, target, null,
                Real(reader, 3) is { } returned ? returned / 100 / risk : null, null, null, Relative: true)
            {
                EndedOn = DateOf(reader, 7), Outcome = reader.IsDBNull(6) ? null : reader.GetString(6),
            };
        });

        return trades;
    }

    // A holding's size cut's stocks. The S&P 500's books name each member's stock `ticker` and the S&P 400's and 600's `Ticker`,
    // and each reads its own spelling back every night, so both are read here.
    // see: Every book's size cut is read in the spelling its own index stores it in
    static IReadOnlyList<string> CutOf(SqliteDataReader reader, int at)
    {
        if (reader.IsDBNull(at))
        {
            return [];
        }

        using var document = JsonDocument.Parse(reader.GetString(at));

        return [.. document.RootElement.EnumerateArray()
            .Select(member => member.ValueKind == JsonValueKind.Object && (member.TryGetProperty("ticker", out var ticker) || member.TryGetProperty("Ticker", out ticker)) ? ticker.GetString() : member.ValueKind == JsonValueKind.String ? member.GetString() : null)
            .OfType<string>()];
    }

    // The bars of every stock a due trade or its benchmark reads, on its listing nights and the sessions after them, the
    // typical moves on those nights, and the indices' membership spans.
    public static async Task<FillPrices> PricesAsync(SqliteConnection connection, IReadOnlyList<StoredTrade> due, IReadOnlyDictionary<DateOnly, DateOnly?> next, CancellationToken cancellation)
    {
        var nights = due.Select(trade => trade.Session).Distinct().ToArray();
        var sessions = nights.Concat(next.Values.OfType<DateOnly>()).Distinct().Select(Stamp).ToArray();
        var bars = new Dictionary<(string, DateOnly), (double, double)>();
        var moves = new Dictionary<(string, DateOnly), double>();
        var spans = new List<(string, string, DateOnly?, DateOnly?)>();

        foreach (var table in new[] { "kept_bar", "bar" })
        {
            await using var command = Command(connection, null, $"SELECT ticker, session_date, open, close FROM {table} WHERE session_date IN (SELECT value FROM json_each($sessions));", [("$sessions", JsonSerializer.Serialize(sessions))]);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                bars[(reader.GetString(0), Date(reader.GetString(1)))] = (Price(reader, 2) ?? 0, Price(reader, 3) ?? 0);
            }
        }

        await using (var command = Command(connection, null, "SELECT ticker, session_date, value FROM indicator WHERE name = $name AND value IS NOT NULL AND session_date IN (SELECT value FROM json_each($nights));",
            [("$name", IndicatorSeries.Atr14), ("$nights", JsonSerializer.Serialize(nights.Select(Stamp)))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                moves[(reader.GetString(0), Date(reader.GetString(1)))] = reader.GetDouble(2);
            }
        }

        await using (var command = Command(connection, null, Members, []))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                spans.Add((reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : Date(reader.GetString(2)), reader.IsDBNull(3) ? null : Date(reader.GetString(3))));
            }
        }

        return new FillPrices(bars, moves, spans, next);
    }

    static double? Price(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : Statistic.FromPrice(Money.FromStorage(reader.GetString(at)));

    static double? Real(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetDouble(at);

    static int? Whole(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetInt32(at);

    static DateOnly? DateOf(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : Date(reader.GetString(at));

    // A stock's sessions from a listing night to the session after the one its trade ended on, each session's open and
    // close as the bars hold them now, the kept bars' first, and from 21.18 its high.
    public static async Task<IReadOnlyList<(DateOnly Session, double Open, double Close, double High)>> PathAsync(SqliteConnection connection, SqliteTransaction? transaction, string ticker, DateOnly from, DateOnly through, CancellationToken cancellation)
    {
        var path = new SortedDictionary<DateOnly, (double Open, double Close, double High)>();

        foreach (var table in new[] { "kept_bar", "bar" })
        {
            await using var command = Command(connection, transaction, $"SELECT session_date, open, close, high FROM {table} WHERE ticker = $ticker AND session_date BETWEEN $from AND $through;",
                [("$ticker", ticker), ("$from", Stamp(from)), ("$through", Stamp(through))]);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                path[Date(reader.GetString(0))] = (Price(reader, 1) ?? 0, Price(reader, 2) ?? 0, Price(reader, 3) ?? 0);
            }
        }

        return [.. path.Select(pair => (pair.Key, pair.Value.Open, pair.Value.Close, pair.Value.High))];
    }

    // From 21.14 a swing trade's sale, its result bought at the open moved by the gap from the close that signalled its end
    // to the next session's open, over the risk its close set, at the trade's own scale, the bars as stored now over its
    // listing night's close: a scored plan's end read off the outcome its filler stored, a trade walked under an exit of
    // the menu replayed under it over the same closes, and any other read off its closes as the family's walk reads them.
    // A trade whose sessions the path does not hold is left sold at its close. From 21.18 a trade the target standing as a
    // sell order sold is sold on that session at the price its walk sold at, the target or the session's open above it.
    // see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it
    // see: The target as a sell order standing from the buy is an exit of the menu, and its variant registers where its family has room
    public static TradeSale Sold(StoredTrade trade, double result, IReadOnlyList<(DateOnly Session, double Open, double Close, double High)> path)
    {
        var ended = path.Select(one => one.Session).ToList().IndexOf(trade.EndedOn ?? DateOnly.MinValue);

        if (path.Count == 0 || path[0].Session != trade.Session || !(path[0].Close > 0) || ended <= 0 || trade.Stop is not { } stopAt)
        {
            return new TradeSale(trade.EndedOn, null, result);
        }

        var night = path[0].Close;
        var (entry, stop, target) = trade.Relative ? (night, stopAt * night, trade.Target * night) : (trade.Entry, stopAt, trade.Target);
        var scale = entry / night;
        double Close(int at) => path[at].Close * scale;
        double? OpenAfter(int at) => at + 1 < path.Count && path[at + 1].Open > 0 ? path[at + 1].Open * scale : null;
        var risk = entry - stop;
        var anchor = new SetupAnchor(trade.Session, entry, stop, target, target is null ? trade.Trail : null, trade.Cap ?? ended, null);
        var choice = EquityBrief.Core.Loop.ExitMenu.Of(trade.Exit);
        var replayed = trade.Outcome is null && choice is not null && trade.RiskMoves is > 0
            ? EquityBrief.Core.Loop.ExitMenu.Replay(
                [.. path.Take(ended + 1).Select(one => one.Close * scale)],
                0,
                anchor,
                risk / trade.RiskMoves.Value,
                choice,
                [.. path.Take(ended + 1).Select(one => one.Open * scale)],
                [.. path.Take(ended + 1).Select(one => one.High * scale)])
            : null;
        var end = trade.Outcome is { } outcome
            ? outcome == ForwardReturnSeries.Unresolved ? SetupEnds.Cap : SetupEnds.Stop
            : replayed?.End ?? ExitFills.EndOf(Close, 0, entry, stop, target, anchor.Trail, ended, anchor.Cap);

        if (replayed is { End: EquityBrief.Core.Loop.ExitMenu.StandingEnd, Result: { } standing })
        {
            return new TradeSale(path[ended].Session, entry + (standing * risk), result);
        }
        var walked = new SetupOutcome(result, ended, end);
        var sale = ExitFills.Sold(walked, Close, OpenAfter, 0, risk, ExitFills.HalfSoldOn(Close, 0, anchor, choice, walked));

        return sale.AtOpen
            ? new TradeSale(sale.Result is null ? null : path[ended + 1].Session, sale.Result is null ? null : OpenAfter(ended), sale.Result)
            : new TradeSale(path[ended].Session, Close(ended), sale.Result);
    }

    static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        await command.ExecuteNonQueryAsync(cancellation);
    }

    static string Stamp(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Date(string stamp) => DateOnly.ParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
