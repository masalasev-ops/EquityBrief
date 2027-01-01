using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Dips;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// What a night closed of one strategy's replaced settings on an index: the trades its own account held, sold, and the orders it waited
// with, cancelled, and beside them those of its ideas and of the page's own list.
public sealed record ReplacedCount(string Index, string Family, int Sold, int Cancelled, int OthersSold, int OthersCancelled);

// What a night closed of the tests stopped: the first session any of it is closed at the open of, the trades sold and the orders cancelled.
public sealed record StoppedCount(DateOnly At, int Sold, int Cancelled);

// What a night closed of every setting a strategy has replaced: the first session any of it is closed at the open of, each strategy's
// count on each index, the trades whose own plan sells them at that same open and which are left to it, and those of a stock no open of
// which is stored since; or the failure that left them all as they stood; and nothing on a night with none left to close. What it closed
// of the tests stopped is counted apart.
public sealed record ReplacedClosed(DateOnly? At, IReadOnlyList<ReplacedCount> Counts, int Ending, int Held, string? Fault = null)
{
    public static ReplacedClosed Nothing { get; } = new(null, [], 0, 0);

    public StoppedCount? Tests { get; init; }

    public int Closed => Counts.Sum(one => one.Sold + one.Cancelled + one.OthersSold + one.OthersCancelled) + (Tests is { } tests ? tests.Sold + tests.Cancelled : 0);
}

// Every trade and order a strategy's replaced settings still hold, and every one a stopped test does, closed before the night works any
// list, trade or book, so from that night on only what runs now stops a stock being bought or takes a place. A trade is sold at its
// stock's first open after its version was replaced, or was stopped where it ran on beside the one in its place, or after its test was
// stopped, which its row says in the words of ReplacedTrades and never as its rule's own sale; an order still waiting then is cancelled
// in the words of any order whose version was replaced. The settings and the tests are those the register holds replaced or stopped as
// the night starts, and what an earlier night could not close is closed by the next. It is one transaction over the three indices, it
// moves no row but one of a replaced setting or a stopped test and removes none, and a failure in it is named and never stops the night.
//
// A trade leaves its table on the session before that open, so its stock and its place are free on the night the open is stored, and its
// result is worked at that open alone: in its fill's row for a trade that has one, and in its own for a holding of Quality or
// Fundamentals. Its own table's result stays empty, since the rule reached none.
// see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
// see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
public sealed class ReplacedClosing : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.FamilyTrade, Touch.Read | Touch.Update),
            new StoreTouch(Store.IndexFamilyTrade, Touch.Read | Touch.Update),
            new StoreTouch(Store.IndexRuleTrade, Touch.Read | Touch.Update),
            new StoreTouch(Store.RulePick, Touch.Read | Touch.Update),
            new StoreTouch(Store.HeavyweightHolding, Touch.Read | Touch.Update),
            new StoreTouch(Store.HeavyweightRuleHolding, Touch.Read | Touch.Update),
            new StoreTouch(Store.IndexHeavyweightHolding, Touch.Read | Touch.Update),
            new StoreTouch(Store.IndexHeavyweightRuleHolding, Touch.Read | Touch.Update),
            new StoreTouch(Store.QualityHolding, Touch.Read | Touch.Update),
            new StoreTouch(Store.ImprovingTrade, Touch.Read | Touch.Update),
            new StoreTouch(Store.TradeFill, Touch.Read | Touch.Insert | Touch.Update),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Stage = ReplacedTrades.Step;

    public const string Ok = ReplacedTrades.StepDone;

    public const string NotComputed = "not computed";

    const string NewestSession = "SELECT MAX(session_date) FROM bar;";

    // Each open trade or order of the four tables a price strategy's are kept in, beside what the fill step wrote of it.
    const string OpenPriceTrades = @"
        SELECT 'family_trade', 'GSPC', t.family, t.candidate, t.ticker, t.session_date, t.entry, t.stop, t.plan, f.filled_on, f.fill, f.reason
        FROM family_trade t LEFT JOIN trade_fill f ON f.source = 'family_trade' AND f.index_code = 'GSPC' AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.ended_on IS NULL
        UNION ALL
        SELECT 'index_family_trade', t.index_code, t.family, t.family, t.ticker, t.session_date, t.entry, t.stop, NULL, f.filled_on, f.fill, f.reason
        FROM index_family_trade t LEFT JOIN trade_fill f ON f.source = 'index_family_trade' AND f.index_code = t.index_code AND f.owner = t.family AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.ended_on IS NULL
        UNION ALL
        SELECT 'index_rule_trade', t.index_code, t.family, t.candidate, t.ticker, t.session_date, t.entry, t.stop, t.plan, f.filled_on, f.fill, f.reason
        FROM index_rule_trade t LEFT JOIN trade_fill f ON f.source = 'index_rule_trade' AND f.index_code = t.index_code AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.ended_on IS NULL
        UNION ALL
        SELECT 'rule_pick', t.index_code, t.family, t.rule, t.ticker, t.session_date, t.entry, t.stop, t.plan, f.filled_on, f.fill, f.reason
        FROM rule_pick t LEFT JOIN trade_fill f ON f.source = 'rule_pick' AND f.index_code = t.index_code AND f.owner = t.rule AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.ended_on IS NULL
        ORDER BY 1, 2, 4, 6, 5;
    ";

    // Each open holding or order of the four tables Sector heavyweights' are kept in, the same.
    const string OpenHeavyweights = @"
        SELECT 'heavyweight_holding', 'GSPC', '', h.ticker, h.entered_on, h.entry_close, h.growth, h.through, h.take_profit, h.half_sold_on, f.filled_on, f.fill, f.reason
        FROM heavyweight_holding h LEFT JOIN trade_fill f ON f.source = 'heavyweight_holding' AND f.index_code = 'GSPC' AND f.owner = '' AND f.ticker = h.ticker AND f.session_date = h.entered_on
        WHERE h.ended_on IS NULL
        UNION ALL
        SELECT 'heavyweight_rule_holding', 'GSPC', h.candidate, h.ticker, h.entered_on, h.entry_close, h.growth, h.through, h.take_profit, h.half_sold_on, f.filled_on, f.fill, f.reason
        FROM heavyweight_rule_holding h LEFT JOIN trade_fill f ON f.source = 'heavyweight_rule_holding' AND f.index_code = 'GSPC' AND f.owner = h.candidate AND f.ticker = h.ticker AND f.session_date = h.entered_on
        WHERE h.ended_on IS NULL
        UNION ALL
        SELECT 'index_heavyweight_holding', h.index_code, '', h.ticker, h.entered_on, h.entry_close, h.growth, h.through, h.take_profit, NULL, f.filled_on, f.fill, f.reason
        FROM index_heavyweight_holding h LEFT JOIN trade_fill f ON f.source = 'index_heavyweight_holding' AND f.index_code = h.index_code AND f.owner = '' AND f.ticker = h.ticker AND f.session_date = h.entered_on
        WHERE h.ended_on IS NULL
        UNION ALL
        SELECT 'index_heavyweight_rule_holding', h.index_code, h.candidate, h.ticker, h.entered_on, h.entry_close, h.growth, h.through, h.take_profit, NULL, f.filled_on, f.fill, f.reason
        FROM index_heavyweight_rule_holding h LEFT JOIN trade_fill f ON f.source = 'index_heavyweight_rule_holding' AND f.index_code = h.index_code AND f.owner = h.candidate AND f.ticker = h.ticker AND f.session_date = h.entered_on
        WHERE h.ended_on IS NULL
        ORDER BY 1, 2, 3, 5, 4;
    ";

    // Each open holding or order of Quality and of Fundamentals, whose own rows hold their buy and their sale.
    const string OpenBooks = @"
        SELECT 'quality_holding', index_code, rule, ticker, chosen_on, buy_close, growth, through, take_profit, half_sold_on, bought_on, fill, gap
        FROM quality_holding WHERE end_reason = 'open'
        UNION ALL
        SELECT 'improving_trade', index_code, rule, ticker, chosen_on, buy_close, growth, through, take_profit, half_sold_on, bought_on, fill, gap
        FROM improving_trade WHERE end_reason = 'open'
        ORDER BY 1, 2, 3, 5, 4;
    ";

    const string EndFamilyTrade = @"
        UPDATE family_trade SET ended_on = $ended_on WHERE candidate = $owner AND ticker = $ticker AND session_date = $listed AND ended_on IS NULL;
    ";

    const string EndIndexFamilyTrade = @"
        UPDATE index_family_trade SET ended_on = $ended_on WHERE index_code = $index AND family = $owner AND ticker = $ticker AND session_date = $listed AND ended_on IS NULL;
    ";

    const string EndIndexRuleTrade = @"
        UPDATE index_rule_trade SET ended_on = $ended_on WHERE candidate = $owner AND ticker = $ticker AND session_date = $listed AND ended_on IS NULL;
    ";

    const string EndRulePick = @"
        UPDATE rule_pick SET ended_on = $ended_on WHERE index_code = $index AND rule = $owner AND ticker = $ticker AND session_date = $listed AND ended_on IS NULL;
    ";

    const string EndPageHeavyweight = @"
        UPDATE heavyweight_holding SET ended_on = $ended_on, reason = $why WHERE ticker = $ticker AND entered_on = $listed AND ended_on IS NULL;
    ";

    const string EndRuleHeavyweight = @"
        UPDATE heavyweight_rule_holding SET ended_on = $ended_on, reason = $why WHERE candidate = $owner AND ticker = $ticker AND entered_on = $listed AND ended_on IS NULL;
    ";

    const string EndIndexPageHeavyweight = @"
        UPDATE index_heavyweight_holding SET ended_on = $ended_on, reason = $why WHERE index_code = $index AND ticker = $ticker AND entered_on = $listed AND ended_on IS NULL;
    ";

    const string EndIndexRuleHeavyweight = @"
        UPDATE index_heavyweight_rule_holding SET ended_on = $ended_on, reason = $why WHERE candidate = $owner AND ticker = $ticker AND entered_on = $listed AND ended_on IS NULL;
    ";

    const string EndQualityHolding = @"
        UPDATE quality_holding SET ended_on = $ended_on, sold_on = $sold_on, sale = $sale, end_reason = $why, result = $result
        WHERE rule = $owner AND index_code = $index AND ticker = $ticker AND chosen_on = $listed AND end_reason = 'open';
    ";

    const string EndImprovingTrade = @"
        UPDATE improving_trade SET ended_on = $ended_on, sold_on = $sold_on, sale = $sale, end_reason = $why, result = $result
        WHERE rule = $owner AND index_code = $index AND ticker = $ticker AND chosen_on = $listed AND end_reason = 'open';
    ";

    // What a trade's fill holds of its buy stands as it was; an order never filled holds none.
    const string UpsertFill = @"
        INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, sold_on, sale, filled_at)
        VALUES ($source, $index, $owner, $ticker, $listed, $filled_on, $fill, NULL, $result, NULL, NULL, NULL, $why, $sold_on, $sale, $at)
        ON CONFLICT (source, index_code, owner, ticker, session_date) DO UPDATE SET
            result = excluded.result, edge = NULL, reason = excluded.reason, sold_on = excluded.sold_on, sale = excluded.sale, filled_at = excluded.filled_at;
    ";

    const string AppendRun = @"
        INSERT INTO run_log (
            run_id, stage, started_at, ended_at, outcome,
            rows_written, model_calls, network_requests, spend, detail)
        VALUES (
            $run_id, $stage, $started_at, $ended_at, $outcome,
            $rows_written, 0, 0, '0', $detail);
    ";

    static readonly Dictionary<string, string> Ends = new(StringComparer.Ordinal)
    {
        ["family_trade"] = EndFamilyTrade,
        ["index_family_trade"] = EndIndexFamilyTrade,
        ["index_rule_trade"] = EndIndexRuleTrade,
        ["rule_pick"] = EndRulePick,
        ["heavyweight_holding"] = EndPageHeavyweight,
        ["heavyweight_rule_holding"] = EndRuleHeavyweight,
        ["index_heavyweight_holding"] = EndIndexPageHeavyweight,
        ["index_heavyweight_rule_holding"] = EndIndexRuleHeavyweight,
        ["quality_holding"] = EndQualityHolding,
        ["improving_trade"] = EndImprovingTrade,
    };

    readonly IClock clock;
    readonly string databaseFile;
    readonly DateOnly closesFrom;

    public ReplacedClosing(IClock clock, string databaseFile, DateOnly? closesFrom = null)
    {
        this.clock = clock;
        this.databaseFile = databaseFile;
        this.closesFrom = closesFrom ?? ReplacedTrades.ClosesFrom;
    }

    public async Task<ReplacedClosed> RunAsync(string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;

        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);

            return await CloseAsync(connection, runId, startedAt, cancellation);
        }
        catch (Exception failure) when (!cancellation.IsCancellationRequested)
        {
            var fault = IndexFamilies.Cause(failure);

            await AppendAfterAFailureAsync(runId, startedAt, fault, cancellation);

            return ReplacedClosed.Nothing with { Fault = fault };
        }
    }

    // The settings running as a day's night starts, which is never before the instant UTC turns to the day after it in winter, nor
    // after a change registered during that evening in summer, when it starts an hour sooner.
    public static DateTimeOffset RunningAt(DateOnly day) =>
        new(day.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    // What the night's own step says of it after its other words: what was closed, or why nothing was, and no word on a night with none left.
    public static string Said(ReplacedClosed closed) =>
        closed.Fault is { } fault ? "; the open trades of the settings since replaced not closed tonight, " + fault
        : closed.Closed == 0 ? string.Empty
        : "; " + Detail(closed);

    public static string Detail(ReplacedClosed closed)
    {
        static string Who(ReplacedCount one) => SetupNames.WhoOf(one.Family, OwnStepCandidate.NameOf(one.Index));

        var sold = string.Join(", ", closed.Counts.Where(one => one.Sold > 0).Select(one => FormattableString.Invariant($"{one.Sold} of {Who(one)}")));
        var cancelled = string.Join(", ", closed.Counts.Where(one => one.Cancelled > 0).Select(one => FormattableString.Invariant($"{one.Cancelled} of {Who(one)}")));
        string[] said =
        [
            .. closed.Counts.Count == 0 ? [] : new[]
            {
                FormattableString.Invariant($"of the settings since replaced, sold at the first open from {closed.At:yyyy-MM-dd}: ") + (sold.Length == 0 ? "none" : sold)
                    + "; waiting orders cancelled: " + (cancelled.Length == 0 ? "none" : cancelled)
                    + FormattableString.Invariant($"; of their ideas and of the pages' lists {closed.Counts.Sum(one => one.OthersSold)} sold and {closed.Counts.Sum(one => one.OthersCancelled)} cancelled"),
            },
            .. closed.Tests is { } tests ? [FormattableString.Invariant($"of the tests stopped, {tests.Sold} sold at the first open from {tests.At:yyyy-MM-dd} and {tests.Cancelled} waiting order(s) cancelled")] : Array.Empty<string>(),
        ];

        return string.Join("; ", said)
            + (closed.Ending > 0 ? FormattableString.Invariant($"; {closed.Ending} left to their own plans, which sell them at that open") : string.Empty)
            + (closed.Held > 0 ? FormattableString.Invariant($"; {closed.Held} still held with no open stored since") : string.Empty);
    }

    async Task<ReplacedClosed> CloseAsync(SqliteConnection connection, string runId, DateTimeOffset startedAt, CancellationToken cancellation)
    {
        if (await NewestAsync(connection, cancellation) is not { } night || night < closesFrom)
        {
            return ReplacedClosed.Nothing;
        }

        var register = await new PaperReads(databaseFile).RegisteredCandidatesAsync();
        var running = RunningSettings.Of(register, RunningAt(night));
        var stopped = StoppedTests.In(register, RunningAt(night)).ToDictionary(test => test.Candidate, StringComparer.Ordinal);
        var ends = new List<(Open Row, Closing By, Ending End)>();
        var (ending, held) = (0, 0);

        // Whichever closes a row first: its settings replaced, or its test stopped.
        Closing? ClosingOf(Open row)
        {
            var replaced = ReplacedTrades.ReplacedBy(running, row.Index, row.Family, row.Owner, row.Listed) is { } now && ReplacedTrades.ClosesOn(now, row.Owner, row.Listed, closesFrom) is { } on
                ? new Closing(now.From, on, false)
                : null;
            var ended = stopped.TryGetValue(row.Owner, out var test) && StoppedTests.ClosesOn(test) is var day ? new Closing(day, day, true) : null;

            return ended is null || replaced is not null && replaced.On <= ended.On ? replaced : ended;
        }

        var rows = (await OpenAsync(connection, cancellation))
            .Select(row => (Row: row, By: ClosingOf(row)))
            .Where(one => one.By is { } by && by.On <= night)
            .Select(one => (one.Row, By: one.By!))
            .ToArray();

        foreach (var ofOne in rows.GroupBy(one => one.Row.Ticker, StringComparer.Ordinal))
        {
            var bars = PlanBars.Of(await PlanTrades.BarsAsync(connection, null, ofOne.Key, night, cancellation));

            foreach (var (row, by) in ofOne)
            {
                switch (EndOf(row, by.From, by.On, bars))
                {
                    case { } end:
                        ends.Add((row, by, end));
                        break;
                    case null when SoldByItsPlan(row, by.On, bars):
                        ending++;
                        break;
                    default:
                        held++;
                        break;
                }
            }
        }

        if (ends.Count == 0)
        {
            return ReplacedClosed.Nothing with { At = rows.Length > 0 ? rows.Min(one => one.By.On) : closesFrom, Ending = ending, Held = held };
        }

        var ofTests = ends.Where(one => one.By.Test).ToArray();
        var closed = new ReplacedClosed(ends.Min(one => one.By.On), CountsOf([.. ends.Where(one => !one.By.Test).Select(one => (one.Row, one.End))]), ending, held)
        {
            Tests = ofTests.Length == 0 ? null : new StoppedCount(ofTests.Min(one => one.By.On), ofTests.Count(one => one.End.SoldOn is not null), ofTests.Count(one => one.End.SoldOn is null)),
        };

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var (row, _, end) in ends)
        {
            await WriteAsync(connection, transaction, row, end, cancellation);
        }

        await AppendAsync(connection, transaction, runId, startedAt, ends.Count, Ok, Detail(closed), cancellation);
        await transaction.CommitAsync(cancellation);

        return closed;
    }

    // How a row ends, none where nothing here ends it: its own plan sells it at that open or before it, or its stock holds no open
    // from the day on.
    static Ending? EndOf(Open row, DateOnly replaced, DateOnly closesOn, PlanBars bars)
    {
        // An order that already says why it bought nothing keeps its words and lets its stock go.
        if (row.FilledOn is null && row.Why is not null)
        {
            return new Ending(LastBefore(bars, row.Listed, closesOn), null, null, null, null);
        }

        var (on, paid) = (row.FilledOn, row.Fill);

        if (row.Plan is { } order && PlanTrades.Where(order, row.Entry, row.Stop, row.Listed, bars) is { } where)
        {
            if (where.End is { } over && over.On < closesOn)
            {
                return null;
            }

            (on, paid) = (where.FilledOn, paid ?? (where.Fill is { } reached ? Statistic.ToPrice(reached) : null));
        }

        if (on is not { } bought || bought >= closesOn || paid is not { } fill || fill <= 0m)
        {
            return new Ending(LastBefore(bars, row.Listed, closesOn), null, null, null, PlanOrderWords.Replaced(replaced));
        }

        var leaves = Array.FindIndex(bars.Sessions, session => session >= closesOn) is var from && from >= 0
            ? Array.FindIndex(bars.Opens, from, open => open > 0)
            : -1;

        if (leaves < 0)
        {
            return null;
        }

        var (sold, sale, result) = SoldAt(row, bought, fill, bars, leaves);

        return new Ending(LastBefore(bars, row.Listed, closesOn), sold, sale, result, ReplacedTrades.Closed) { FilledOn = bought, Fill = fill };
    }

    // Whether a row its closing left is one its own plan sells at that open or before it.
    static bool SoldByItsPlan(Open row, DateOnly closesOn, PlanBars bars) =>
        row.Plan is { } order && PlanTrades.Where(order, row.Entry, row.Stop, row.Listed, bars)?.End is { } over && over.On < closesOn;

    // The session a trade is sold at the open of, the price it came to and what it made: for a price strategy's in the risk its plan set
    // at its listing night's close, at the price the stock traded at on that night's shares, every part its plan sold before counted at
    // its own price; and for a book's holding as a fraction of what it paid, at the stored price its growth is carried on by.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    static (DateOnly On, decimal Sale, double? Result) SoldAt(Open row, DateOnly bought, decimal fill, PlanBars bars, int leaves)
    {
        var on = bars.Sessions[leaves];

        if (row.Growth is not { } growth)
        {
            var traded = bars.AsTradedOn(bars.IndexOf(row.Listed));
            var whole = DipClosing.Whole(row.Plan, bought, fill, on, traded, Statistic.ToPrice(traded.Opens[leaves]));

            return (on, whole, row.Entry > row.Stop ? Statistic.FromRatio((whole - fill) / (row.Entry - row.Stop)) : null);
        }

        var sale = Statistic.ToPrice(bars.Opens[leaves]);

        if (row.Through is not { } through || bars.IndexOf(through) is var at && at < 0 || !(bars.Closes[at] > 0))
        {
            return (on, sale, null);
        }

        var grown = growth * bars.Opens[leaves] / bars.Closes[at];
        var half = row.HalfSoldOn is null ? null : row.TakeProfit;

        // A heavyweights' holding reads its growth from the close it was chosen at, and one of Quality or Fundamentals less the gap it
        // was bought at, as each one's own sale does.
        return (on, sale, row.Gap is { } gap
            ? half is { } reached ? (0.5 * (Statistic.FromRatio(reached / fill) - 1.0)) + (0.5 * (grown - 1.0 - gap)) : grown - 1.0 - gap
            : TradeFills.AtOpen(
                half is { } first && row.Entry > 0m ? TakeProfit.HalfResult(1.0, Statistic.FromRatio(first / row.Entry), grown) : grown - 1.0,
                Statistic.FromPrice(row.Entry), Statistic.FromPrice(row.Entry), Statistic.FromPrice(fill)));
    }

    // The last session a stock stored before the day the trades are closed, and the row's own night where it stored none since.
    static DateOnly LastBefore(PlanBars bars, DateOnly listed, DateOnly closesOn) =>
        Array.FindLastIndex(bars.Sessions, session => session < closesOn) is var at && at >= 0 && bars.Sessions[at] > listed ? bars.Sessions[at] : listed;

    static IReadOnlyList<ReplacedCount> CountsOf(IReadOnlyList<(Open Row, Ending End)> ends) =>
    [
        .. ends
            .GroupBy(one => (one.Row.Index, one.Row.Family))
            .Select(group => new ReplacedCount(
                group.Key.Index,
                group.Key.Family,
                group.Count(one => one.Row.Own && one.End.SoldOn is not null),
                group.Count(one => one.Row.Own && one.End.SoldOn is null),
                group.Count(one => !one.Row.Own && one.End.SoldOn is not null),
                group.Count(one => !one.Row.Own && one.End.SoldOn is null))),
    ];

    async Task WriteAsync(SqliteConnection connection, SqliteTransaction transaction, Open row, Ending end, CancellationToken cancellation)
    {
        (string, object)[] key = [("$index", row.Index), ("$owner", row.Owner), ("$ticker", row.Ticker), ("$listed", Stamp(row.Listed))];

        var sale = end.Sale is { } price ? Money.ToStorage(price) : (object)DBNull.Value;
        var soldOn = end.SoldOn is { } day ? Stamp(day) : (object)DBNull.Value;
        var result = (object?)end.Result ?? DBNull.Value;

        // A book of Quality or Fundamentals says of an order it never bought that its version was replaced, as of a holding.
        await ExecuteAsync(connection, transaction, Ends[row.Source],
            [.. key, ("$ended_on", Stamp(end.On)), ("$why", ReplacedTrades.Closed), ("$sold_on", soldOn), ("$sale", sale), ("$result", result)], cancellation);

        if (row.KeepsItsOwnFill || end.Why is not { } why)
        {
            return;
        }

        await ExecuteAsync(connection, transaction, UpsertFill,
        [
            .. key, ("$source", row.Source), ("$filled_on", end.FilledOn is { } bought ? Stamp(bought) : DBNull.Value), ("$fill", end.Fill is { } fill ? Money.ToStorage(fill) : DBNull.Value),
            ("$result", result), ("$why", why), ("$sold_on", soldOn), ("$sale", sale), ("$at", Instant(clock.UtcNow)),
        ], cancellation);
    }

    static async Task<IReadOnlyList<Open>> OpenAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var rows = new List<Open>();

        await using (var command = Command(connection, null, OpenPriceTrades, []))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                rows.Add(new Open(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), Date(reader.GetString(5)), Money.FromStorage(reader.GetString(6)))
                {
                    Stop = Money.FromStorage(reader.GetString(7)),
                    Plan = reader.IsDBNull(8) ? null : PlanOrder.FromJson(reader.GetString(8)),
                    FilledOn = DayOf(reader, 9),
                    Fill = PriceOf(reader, 10),
                    Why = reader.IsDBNull(11) ? null : reader.GetString(11),
                });
            }
        }

        await using (var command = Command(connection, null, OpenHeavyweights, []))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                rows.Add(new Open(reader.GetString(0), reader.GetString(1), HeavyweightRule.Name, reader.GetString(2), reader.GetString(3), Date(reader.GetString(4)), Money.FromStorage(reader.GetString(5)))
                {
                    Growth = reader.GetDouble(6),
                    Through = Date(reader.GetString(7)),
                    TakeProfit = PriceOf(reader, 8),
                    HalfSoldOn = DayOf(reader, 9),
                    FilledOn = DayOf(reader, 10),
                    Fill = PriceOf(reader, 11),
                    Why = reader.IsDBNull(12) ? null : reader.GetString(12),
                });
            }
        }

        await using (var command = Command(connection, null, OpenBooks, []))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                var source = reader.GetString(0);

                rows.Add(new Open(source, reader.GetString(1), source == "quality_holding" ? QualityRule.Name : ImprovingRule.Name, reader.GetString(2), reader.GetString(3), Date(reader.GetString(4)), Money.FromStorage(reader.GetString(5)))
                {
                    Growth = reader.GetDouble(6),
                    Through = Date(reader.GetString(7)),
                    TakeProfit = PriceOf(reader, 8),
                    HalfSoldOn = DayOf(reader, 9),
                    FilledOn = DayOf(reader, 10),
                    Fill = PriceOf(reader, 11),
                    Gap = reader.IsDBNull(12) ? 0 : reader.GetDouble(12),
                });
            }
        }

        return rows;
    }

    static async Task<DateOnly?> NewestAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, NewestSession, []);

        return await command.ExecuteScalarAsync(cancellation) is string newest ? Date(newest) : null;
    }

    // The row a failure leaves, on a connection of its own, and none where the store will not take it.
    async Task AppendAfterAFailureAsync(string runId, DateTimeOffset startedAt, string fault, CancellationToken cancellation)
    {
        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await AppendAsync(connection, null, runId, startedAt, 0, NotComputed, "the open trades of the settings since replaced are not closed tonight, " + fault, cancellation);
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
        }
    }

    async Task AppendAsync(SqliteConnection connection, SqliteTransaction? transaction, string runId, DateTimeOffset startedAt, int rows, string outcome, string detail, CancellationToken cancellation) =>
        await ExecuteAsync(connection, transaction, AppendRun,
        [
            ("$run_id", runId), ("$stage", Stage), ("$outcome", outcome), ("$started_at", Instant(startedAt)), ("$ended_at", Instant(clock.UtcNow)),
            ("$rows_written", rows), ("$detail", detail),
        ], cancellation);

    static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, sql, parameters);

        await command.ExecuteNonQueryAsync(cancellation);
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

    static DateOnly? DayOf(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : Date(reader.GetString(column));

    static decimal? PriceOf(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : Money.FromStorage(reader.GetString(column));

    static string Instant(DateTimeOffset at) => at.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    static string Stamp(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Date(string stamp) => DateOnly.ParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // One open row: the table it stands in and its key there, the close or the entry its plan was set at, its buy where it holds one, and
    // why it bought nothing where it says so. A book's holding carries its growth and the session that is carried to.
    sealed record Open(string Source, string Index, string Family, string Owner, string Ticker, DateOnly Listed, decimal Entry)
    {
        public decimal Stop { get; init; }

        public PlanOrder? Plan { get; init; }

        public DateOnly? FilledOn { get; init; }

        public decimal? Fill { get; init; }

        public string? Why { get; init; }

        public double? Growth { get; init; }

        public DateOnly? Through { get; init; }

        public decimal? TakeProfit { get; init; }

        public DateOnly? HalfSoldOn { get; init; }

        // What the open it was bought at took from its growth, for a holding of Quality or Fundamentals alone, whose row holds it.
        public double? Gap { get; init; }

        public bool KeepsItsOwnFill => Gap is not null;

        // Whether it is of the strategy's own account and not of an idea or of the page's list. The S&P 500's Sector heavyweights' own
        // account reads the page's book.
        public bool Own => FamilyRecords.IsLive(Owner) || Source == "heavyweight_holding";
    }

    // What closes a row: the first session run without what listed it, the session it is closed at the open of, and whether it was a test
    // that was stopped and not a version that was replaced.
    sealed record Closing(DateOnly From, DateOnly On, bool Test);

    // How a row ends: its last session, the session and price it is sold at and what it made for one it held, and why.
    sealed record Ending(DateOnly On, DateOnly? SoldOn, decimal? Sale, double? Result, string? Why)
    {
        public DateOnly? FilledOn { get; init; }

        public decimal? Fill { get; init; }
    }
}
