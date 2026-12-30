using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Sweep;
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

    // The trades its account bought while it held the stock, which its results count without.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    public int LeftOut => Walk?.Trades.Count(one => one.LeftOut) ?? 0;

    public int NoCash => Walk?.Trades.Count(one => one.Skipped == PaperAccount.UnderTheCash) ?? 0;

    public int Skipped => Walk?.Trades.Count(one => one.Skipped is { } why && why != PaperAccount.UnderTheCash) ?? 0;

    public int NoTrade => Rows.Count(row => row.Pick.NoTrade is not null);

    // The picks the line lists: a half's every pick, and the live account's every trade.
    public int Picks => Half == VerdictHalf.Live ? Walk?.Trades.Count(one => !one.LeftOut) ?? 0 : Rows.Count;

    // What the half's mean is over, its record a year at a time, and its record split by its index against its 200-day
    // average on each pick's night, the series read named; none for the live line.
    // see: Each rule's record is drawn a year at a time and split by its index against its 200-day average on the night
    public IReadOnlyList<(DateOnly Listed, double? Edge)> Units { get; init; } = [];

    public IReadOnlyList<VerdictYear> Years { get; init; } = [];

    public IReadOnlyList<VerdictSide> Sides { get; init; } = [];

    public string? SidesSeries { get; init; }

    // Each row's beta on its night and its result after beta, and the half's beta over its closed picks; none for the live line.
    // see: A pick's beta is its ledger reading on its night, and its result after beta takes its fund's move times that beta
    public IReadOnlyList<(double? Beta, double? After)> RowBetas { get; init; } = [];

    public VerdictBeta? Beta { get; init; }

    // Each row against its sector's other members that night and the half's same-sector line; none for the live line.
    // see: The same-sector comparison buys the same plan on the index's other stocks of the pick's sector that night
    public IReadOnlyList<VerdictSectorRead?> RowSectors { get; init; } = [];

    public VerdictSector? Sector { get; init; }

    // Each row against the index's middle member over the days it was held, and the half's share that beat it; none for the
    // live line.
    // see: Picking against trading counts the picks that rose more than the index's middle stock over the days held
    public IReadOnlyList<VerdictPicking?> RowPicking { get; init; } = [];

    public VerdictPickingLine? Picking { get; init; }

    // How the trades its record counts were held; none for the live line and a half not walked.
    // see: A card draws its rule's record through the one piece its rule's page reads
    public VerdictHeld? Held { get; init; }

    // The half walked again selling at the take-profit during the day, none for the live line and a change the monthly run passed.
    public DayHalf? Days { get; init; }

    // The half at each way a stop and a trailing price sell, and the walk that reads it once the market is given; for the AI stock
    // picker's running account its own ended trades, and none for every other live line and a change the monthly run passed.
    public StopHalfTest? Stops { get; init; }

    public Func<StopMarket, StopHalfTest>? StopsWalk { get; init; }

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
public sealed record VerdictRun(string RunId, DateTimeOffset Started, DateOnly Through, IReadOnlyList<VerdictLine> Lines, VerdictBills Bills)
{
    // Each live rule's revisions on each index, in the order the indexes and their accounts stand.
    public IReadOnlyList<VerdictRevision> Revisions { get; init; } = [];

    // The first session the store holds a VIX close for, none where it holds none.
    public DateOnly? VixFrom { get; init; }
}

// The verdict sums, a job of its own outside the night. It waits for the night, the AI stock picker, the picks proof, the site
// sweep, a fill check and the monthly run, whoever started them, before it begins and at each safe point between two lines;
// reads each session's Treasury bill, one request a year; walks each live rule once over the long history, read to 2018 where
// its index's long ledger has been rebuilt and from 2019 off the same walk, and as its live account, each as one account beside
// its index's fund over the same sessions; and stores every figure in one transaction with its row on the run log. The proof
// mode reads the store and the Treasury, writes no row, and writes the page under the data root that lists each figure with
// what it was worked from.
// see: A long test and its account from 2019 trade as the live orders do
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
// see: Treasury bills are the three-month par yield the Treasury publishes, read a year a request into a table of their own
// see: A half of the long history reads being rebuilt until a sums run follows its index's long ledger rebuild
public sealed partial class VerdictSums(IClock clock, string databaseFile, string dataRoot, ITreasuryYieldFeed feed) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.TreasuryBill, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictTrade, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictAccount, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictWeek, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictYear, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictMarket, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictRevision, Touch.Read | Touch.Insert),
            new StoreTouch(Store.TakeProfitDay, Touch.Read | Touch.Insert),
            new StoreTouch(Store.StopDay, Touch.Read | Touch.Insert),
            new StoreTouch(Store.VerdictBasis, Touch.Read | Touch.Insert),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.LongBar, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.LongMarketBar, Touch.Read),
            new StoreTouch(Store.LoopRule, Touch.Read),
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.LongHolding, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.PulledCompany, Touch.Read),
            new StoreTouch(Store.FiledFact, Touch.Read),
            new StoreTouch(Store.LongFact, Touch.Read),
            new StoreTouch(Store.ReportedQuarter, Touch.Read),
            new StoreTouch(Store.LongSplit, Touch.Read),
            new StoreTouch(Store.SplitEvent, Touch.Read),
            new StoreTouch(Store.ReleaseDocument, Touch.Read),
            new StoreTouch(Store.ReleaseReading, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: [Feed.TreasuryYield]);

    public const string Stage = VerdictWait.Verb;

    // The folder under the data root the proof pages are written in, a new file each run and none removed.
    public const string ProofFolder = "verdict-sums";

    // The live rules the sums walk on an index: each price family whose live rule states the plan the test of the buy and sell
    // points walks, in that test's order, and each live book, the first of its family where more than one stands.
    public static (IReadOnlyList<string> Prices, IReadOnlyList<(string Family, string Rule)> Books) Rules(IReadOnlyList<RegisterRow> standing, DateTimeOffset at, string index)
    {
        var plans = PlanPointTest.LivePlans(standing, at, index);
        var books = new List<(string Family, string Rule)>();

        foreach (var row in standing.Where(row => FamilyRecords.IsLive(row.Candidate)).OrderBy(row => row.Id))
        {
            var family = CandidateEvaluators.Find(row.Evaluator) switch
            {
                SectorHeavyweightCandidate when index == WalkForwardTester.LargeIndex => HeavyweightRule.Name,
                IndexHeavyweightCandidate held when held.Index == index && !FamilyRecords.IsBackground(row.Candidate) => HeavyweightRule.Name,
                QualityCandidate held when held.Index == index => QualityRule.Name,
                ImprovingCandidate held when held.Index == index => ImprovingRule.Name,
                _ => null,
            };

            if (family is not null && books.All(book => book.Family != family))
            {
                books.Add((family, row.Candidate));
            }
        }

        return ([.. Core.Loop.PlanPoints.Families.Where(plans.ContainsKey)], books);
    }

    // Whether a family's record is a book's, read in points a month over its months rather than per $1 risked over its picks.
    public static bool IsBook(string family) => family is HeavyweightRule.Name or QualityRule.Name or ImprovingRule.Name;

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

    // A market series' closes from a session on: the long pull's, and the nights' own.
    const string PulledCloses = "SELECT session_date, close FROM long_market_bar WHERE series = $series AND session_date >= $from ORDER BY session_date;";
    const string NightsCloses = "SELECT session_date, close FROM market_bar WHERE series = $series AND session_date >= $from ORDER BY session_date;";

    const string InsertBill = @"
        INSERT INTO treasury_bill (session_date, three_month, run_id) VALUES ($session_date, $three_month, $run_id)
        ON CONFLICT (session_date) DO NOTHING;";

    // What a line of the run was worked from, and the run that worked its figures.
    const string InsertBasis = @"
        INSERT INTO verdict_basis (run_id, index_code, family, half, through, basis, worked_run)
        VALUES ($run_id, $index_code, $family, $half, $through, $basis, $worked_run);";

    // A line a run keeps, its rows under the run before written again under this one, each column as it was.
    const string AccountColumns = @"index_code, family, half, state, why, first_session, last_session, picks, counted, record_edge,
            taken, no_cash, skipped, no_trade, weeks, start_value, end_value, sharpe, fall, fall_high, fall_low, fall_back,
            fall_weeks, fund, fund_end_value, fund_sharpe, fund_fall, fund_fall_high, fund_fall_low, fund_fall_back,
            fund_fall_weeks, worked_at, beta, beta_picks, no_beta, after_beta, after_beta_picks, sector_picks, sector_lone,
            no_sector, sector_edge, every_edge, sector_why, picking_picks, picking_beat, picking_share,
            first_bought, held_trades, median_sessions, ended_within, worst_close, reached_target";

    const string TradeColumns = @"index_code, family, half, ordinal, ticker, listed, bought, sold, result, benchmark, edge, buy, stop, sale,
            share_count, taken, why, beta, after_beta, sector, sector_others, sector_mean, every_mean, move, middle_move, beat";

    const string WeekColumns = "index_code, family, half, line, session_date, value, result, bill";

    const string YearColumns = "index_code, family, half, year, picks, edge, call, complete";

    const string MarketColumns = "index_code, family, half, side, series, picks, edge";

    const string DayColumns = "index_code, family, half, level, multiple, counted, close_edge, day_edge, in_the_day, held_both, left_out, unread";

    const string StopColumns = @"index_code, family, half, setting, trail, begins, sells, takes, counted, edge,
            in_the_day, held_both, read_as_calm, left_out, unread, calm_sessions, no_beta";

    const string RevisionColumns = @"index_code, family, number, first_session, last_session, changed, why, why_from, next_changed,
            trades, closed, result, edge, altered, walked, differing, altered_words, compared, never_compared";

    const string Kept = " WHERE run_id = $from AND index_code = $index_code AND family = $family AND half = $half;";

    const string KeepAccount = $"INSERT INTO verdict_account (run_id, {AccountColumns}) SELECT $run_id, {AccountColumns} FROM verdict_account{Kept}";

    const string KeepTrades = $"INSERT INTO verdict_trade (run_id, {TradeColumns}) SELECT $run_id, {TradeColumns} FROM verdict_trade{Kept}";

    const string KeepWeeks = $"INSERT INTO verdict_week (run_id, {WeekColumns}) SELECT $run_id, {WeekColumns} FROM verdict_week{Kept}";

    const string KeepYears = $"INSERT INTO verdict_year (run_id, {YearColumns}) SELECT $run_id, {YearColumns} FROM verdict_year{Kept}";

    const string KeepMarkets = $"INSERT INTO verdict_market (run_id, {MarketColumns}) SELECT $run_id, {MarketColumns} FROM verdict_market{Kept}";

    const string KeepDays = $"INSERT INTO take_profit_day (run_id, {DayColumns}) SELECT $run_id, {DayColumns} FROM take_profit_day{Kept}";

    const string KeepStops = $"INSERT INTO stop_day (run_id, {StopColumns}) SELECT $run_id, {StopColumns} FROM stop_day{Kept}";

    const string KeepRevisions = $"INSERT INTO verdict_revision (run_id, {RevisionColumns}) SELECT $run_id, {RevisionColumns} FROM verdict_revision WHERE run_id = $from AND index_code = $index_code AND family = $family;";

    static readonly string[] KeepLine = [KeepAccount, KeepTrades, KeepWeeks, KeepYears, KeepMarkets, KeepDays, KeepStops];

    const string InsertAccount = @"
        INSERT INTO verdict_account (
            run_id, index_code, family, half, state, why, first_session, last_session, picks, counted, record_edge,
            taken, no_cash, skipped, no_trade, weeks, start_value, end_value, sharpe, fall, fall_high, fall_low, fall_back,
            fall_weeks, fund, fund_end_value, fund_sharpe, fund_fall, fund_fall_high, fund_fall_low, fund_fall_back,
            fund_fall_weeks, worked_at, beta, beta_picks, no_beta, after_beta, after_beta_picks, sector_picks, sector_lone,
            no_sector, sector_edge, every_edge, sector_why, picking_picks, picking_beat, picking_share,
            first_bought, held_trades, median_sessions, ended_within, worst_close, reached_target)
        VALUES (
            $run_id, $index_code, $family, $half, $state, $why, $first_session, $last_session, $picks, $counted, $record_edge,
            $taken, $no_cash, $skipped, $no_trade, $weeks, $start_value, $end_value, $sharpe, $fall, $fall_high, $fall_low, $fall_back,
            $fall_weeks, $fund, $fund_end_value, $fund_sharpe, $fund_fall, $fund_fall_high, $fund_fall_low, $fund_fall_back,
            $fund_fall_weeks, $worked_at, $beta, $beta_picks, $no_beta, $after_beta, $after_beta_picks, $sector_picks, $sector_lone,
            $no_sector, $sector_edge, $every_edge, $sector_why, $picking_picks, $picking_beat, $picking_share,
            $first_bought, $held_trades, $median_sessions, $ended_within, $worst_close, $reached_target);";

    const string InsertTrade = @"
        INSERT INTO verdict_trade (
            run_id, index_code, family, half, ordinal, ticker, listed, bought, sold, result, benchmark, edge, buy, stop, sale,
            share_count, taken, why, beta, after_beta, sector, sector_others, sector_mean, every_mean, move, middle_move, beat)
        VALUES (
            $run_id, $index_code, $family, $half, $ordinal, $ticker, $listed, $bought, $sold, $result, $benchmark, $edge, $buy, $stop, $sale,
            $share_count, $taken, $why, $beta, $after_beta, $sector, $sector_others, $sector_mean, $every_mean, $move, $middle_move, $beat);";

    const string InsertWeek = @"
        INSERT INTO verdict_week (run_id, index_code, family, half, line, session_date, value, result, bill)
        VALUES ($run_id, $index_code, $family, $half, $line, $session_date, $value, $result, $bill);";

    const string InsertYear = @"
        INSERT INTO verdict_year (run_id, index_code, family, half, year, picks, edge, call, complete)
        VALUES ($run_id, $index_code, $family, $half, $year, $picks, $edge, $call, $complete);";

    const string InsertMarket = @"
        INSERT INTO verdict_market (run_id, index_code, family, half, side, series, picks, edge)
        VALUES ($run_id, $index_code, $family, $half, $side, $series, $picks, $edge);";

    const string InsertRevision = @"
        INSERT INTO verdict_revision (
            run_id, index_code, family, number, first_session, last_session, changed, why, why_from, next_changed,
            trades, closed, result, edge, altered, walked, differing, altered_words, compared, never_compared)
        VALUES (
            $run_id, $index_code, $family, $number, $first_session, $last_session, $changed, $why, $why_from, $next_changed,
            $trades, $closed, $result, $edge, $altered, $walked, $differing, $altered_words, $compared, $never_compared);";

    const string InsertDay = @"
        INSERT INTO take_profit_day (run_id, index_code, family, half, level, multiple, counted, close_edge, day_edge, in_the_day, held_both, left_out, unread)
        VALUES ($run_id, $index_code, $family, $half, $level, $multiple, $counted, $close_edge, $day_edge, $in_the_day, $held_both, $left_out, $unread);";

    const string InsertStop = @"
        INSERT INTO stop_day (
            run_id, index_code, family, half, setting, trail, begins, sells, takes, counted, edge,
            in_the_day, held_both, read_as_calm, left_out, unread, calm_sessions, no_beta)
        VALUES (
            $run_id, $index_code, $family, $half, $setting, $trail, $begins, $sells, $takes, $counted, $edge,
            $in_the_day, $held_both, $read_as_calm, $left_out, $unread, $calm_sessions, $no_beta);";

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
        using var held = await VerdictWait.BeginAsync(dataRoot, clock, output, wait, cancellation);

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
        var revisions = new List<VerdictRevision>();
        var reuse = await ReuseAsync(proof, cancellation);
        var betas = new StoredBetas(databaseFile, reuse.From);
        VerdictFacts? facts = null;
        IReadOnlyList<RegisterRow> standing;

        await using (var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            standing = ShadowColumn.StandingAt(await PlanPointTest.RegisterRowsAsync(connection, null, cancellation), started);
        }

        var vix = (await ClosesAsync(Vix, DateOnly.MinValue, cancellation)).ToDictionary(one => one.Session, one => Statistic.FromPrice(one.Close));

        foreach (var index in WalkForwardTester.Indices)
        {
            var (prices, books) = Rules(standing, started, index);

            if (prices.Count == 0 && books.Count == 0)
            {
                continue;
            }

            await held.SafePointAsync(cancellation);

            var fund = await ClosesAsync(PaperBooks.Fund(index), LongLedger.From.AddDays(-14), cancellation);
            var series = VerdictSplits.SeriesOf(index);
            var indexCloses = await ClosesAsync(series, DateOnly.MinValue, cancellation);
            var market = new StopMarket([.. indexCloses.Select(one => (one.Session, Statistic.FromPrice(one.Close)))], vix);
            var first = lines.Count;
            var rebuilt = new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (var family in prices.Concat(books.Select(book => book.Family)))
            {
                rebuilt[family] = await RebuiltAsync(index, family, cancellation);
            }

            var live = standing.Where(row => FamilyRecords.IsLive(row.Candidate)).ToArray();
            string[] families = [.. prices.Concat(books.Select(book => book.Family))];
            var map = await SectorMapAsync(index, cancellation);
            var settings = PaperFiguresRun.SettingsOf(dataRoot);
            var name = OwnStepCandidate.NameOf(index);
            var worked = await PaperWork.WorkAsync(new PaperReads(databaseFile), index, name, index == WalkForwardTester.LargeIndex, through, settings);
            var pickers = await PickersAsync(index, through, settings);
            var passes = await new PaperReads(databaseFile).LoopPassesAsync(index);

            // What each line stands on now, and which of them moved since the run before.
            await held.SafePointAsync(cancellation);

            facts ??= await VerdictFacts.ReadAsync(databaseFile, cancellation);

            var inputs = await VerdictInputs.ReadAsync(databaseFile, index, through, settings, live, books, rebuilt, fund, indexCloses, vix, bills.All, map, facts, Progress, cancellation);
            var movedHalves = new HashSet<(string Family, string Half)>();

            foreach (var (family, half) in families.SelectMany(family => new[] { VerdictHalf.Long, VerdictHalf.Recent }.Select(half => (family, half))))
            {
                var stored = await betas.HeldAsync(index, family, half, cancellation);

                if (!reuse.Stands(index, family, half, to => inputs.OfHalf(family, half, to, stored), inputs))
                {
                    movedHalves.Add((family, half));
                }
            }

            string[] longs = [.. prices.Where(family => movedHalves.Contains((family, VerdictHalf.Long)))];
            string[] lates = [.. prices.Where(family => movedHalves.Contains((family, VerdictHalf.Recent)))];
            (string Family, string Half)[] bookHalves = [.. books.SelectMany(book => new[] { VerdictHalf.Long, VerdictHalf.Recent }.Select(half => (book.Family, half))).Where(movedHalves.Contains)];
            string[] lives = [.. families.Where(family => !reuse.Stands(index, family, VerdictHalf.Live, _ => inputs.OfLive(family, worked)))];
            var changed = await VerdictRevisions.ReadAsync(databaseFile, index, name, index == WalkForwardTester.LargeIndex, worked, settings, through, cancellation);
            string[] revised = [.. families.Where(family => !reuse.Stands(index, family, VerdictBasis.Revisions, _ => inputs.OfRevisions(family, changed.GetValueOrDefault(family)), inputs))];
            var typicals = pickers.Count == 0 ? string.Empty : await TypicalsSaidAsync(pickers);
            var pickerWords = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var account in pickers)
            {
                pickerWords[account.Key] = inputs.OfPicker(account, await betas.SaidAsync(index, account.Picks.Select(pick => (pick.Night, pick.Ticker)), cancellation), typicals);
            }

            var pickersMoved = pickers.Count > 0 && !reuse.AllStand(index, VerdictHalf.Live, [.. pickers.Select(account => (account.Key, (Func<DateOnly?, string>)(_ => pickerWords[account.Key])))], inputs);
            var changeBetas = passes.Count == 0 ? string.Empty : await betas.HeldAsync(index, VerdictBasis.Changes, VerdictHalf.Recent, cancellation);
            var changesMoved = passes.Count > 0 && !reuse.Stands(index, VerdictBasis.Changes, VerdictHalf.Recent, to => inputs.OfChanges(passes, standing, to, changeBetas), inputs);

            VerdictWalks.LongRead? longRead = null;

            if (bookHalves.Length > 0 || lates.Length > 0 || longs.Any(family => rebuilt[family]))
            {
                longRead = await VerdictWalks.LongReadAsync(clock, databaseFile, dataRoot, index, live, output, cancellation);
            }

            VerdictSectors? walkerSectors = null;
            (PlanPointTest.Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar)? walked = null;

            if (prices.Count > 0 && (revised.Length > 0 || pickersMoved))
            {
                await held.SafePointAsync(cancellation);

                var walker = await PlanPointTest.WalkerAsync(databaseFile, index, Progress, cancellation);

                walked = walker;

                walkerSectors = VerdictSectors.OverWalker(walker.Walker.Stocks, walker.Calendar, map);
            }

            foreach (var family in prices)
            {
                string[] halves = [.. new[] { VerdictHalf.Long, VerdictHalf.Recent }.Where(half => movedHalves.Contains((family, half)))];

                if (halves.Length == 0)
                {
                    continue;
                }

                await held.SafePointAsync(cancellation);

                foreach (var line in PriceLines(index, family, halves, rebuilt[family], longRead, fund, bills.All, Progress))
                {
                    await held.SafePointAsync(cancellation);
                    lines.Add(StopsRead(line, market));
                }
            }

            if (bookHalves.Length > 0)
            {
                await held.SafePointAsync(cancellation);

                foreach (var line in await BookLinesAsync(index, [.. books.Where(book => bookHalves.Any(one => one.Family == book.Family))], longRead, rebuilt, live, fund, bills.All, output, cancellation))
                {
                    if (bookHalves.Contains((line.Family, line.Half)))
                    {
                        await held.SafePointAsync(cancellation);
                        lines.Add(StopsRead(line, market));
                    }
                }
            }

            await held.SafePointAsync(cancellation);

            foreach (var family in lives)
            {
                lines.Add(LiveLine(index, family, worked, bills.All));
            }

            if (revised.Length > 0)
            {
                await held.SafePointAsync(cancellation);
                revisions.AddRange(await VerdictRevisions.OfAsync(databaseFile, index, revised.Select(changed.GetValueOrDefault).OfType<RevisionsRead>(), walked, through, cancellation));

                foreach (var family in revised)
                {
                    reuse.Work(new VerdictBasis(index, family, VerdictBasis.Revisions, null, inputs.OfRevisions(family, changed.GetValueOrDefault(family)), runId), inputs);
                }
            }

            var readings = await BetasAsync(betas, index, lines.Skip(first).SelectMany(line => line.Rows).Where(row => VerdictBetas.Closed(row.Pick)).Select(row => (row.Pick.Listed, row.Pick.Ticker)), indexCloses, cancellation);

            var longSectors = longRead is null ? null : VerdictSectors.OverRead(longRead.Read, map);

            for (var at = first; at < lines.Count; at++)
            {
                lines[at] = Picking(Sectors(Betas(Split(lines[at], series, indexCloses), readings, fund), longSectors), longSectors);

                var stands = lines[at].Half == VerdictHalf.Long ? LongLedger.Through : lines[at].Half == VerdictHalf.Live ? null : LastOf(lines[at]);

                if (lines[at].Half == VerdictHalf.Live)
                {
                    reuse.Work(new VerdictBasis(index, lines[at].Family, lines[at].Half, stands, inputs.OfLive(lines[at].Family, worked), runId));

                    continue;
                }

                var stored = await betas.SaidAsync(index, PicksOf([lines[at]]), cancellation);

                reuse.Work(new VerdictBasis(index, lines[at].Family, lines[at].Half, stands, inputs.OfHalf(lines[at].Family, lines[at].Half, stands, stored), runId), inputs);
            }

            if (pickersMoved)
            {
                await held.SafePointAsync(cancellation);
                lines.AddRange((await PickerLinesAsync(betas, index, pickers, through, settings, walkerSectors, indexCloses, fund, bills.All, cancellation)).Select(line => StopsRead(line, market)));

                foreach (var account in pickers)
                {
                    reuse.Work(new VerdictBasis(index, account.Key, VerdictHalf.Live, null, pickerWords[account.Key], runId), inputs);
                }
            }

            if (changesMoved)
            {
                await held.SafePointAsync(cancellation);

                var changes = await ChangeLinesAsync(betas, index, passes, standing, map, series, indexCloses, fund, bills.All, output, cancellation);
                var last = changes.Select(LastOf).Max();

                lines.AddRange(changes);
                reuse.Work(new VerdictBasis(index, VerdictBasis.Changes, VerdictHalf.Recent, last, inputs.OfChanges(passes, standing, last, await betas.SaidAsync(index, PicksOf(changes), cancellation)), runId), inputs);
            }
        }

        var run = new VerdictRun(runId, started, through, lines, bills) { Revisions = revisions, VixFrom = vix.Count == 0 ? null : vix.Keys.Min() };

        await held.SafePointAsync(cancellation);

        if (proof)
        {
            Progress($"{Stage}: the proof page is written at {VerdictProof.Write(dataRoot, run)}; no row of the store was written");

            return 0;
        }

        var (rows, kept) = await StoreAsync(run, reuse, cancellation);

        Progress(FormattableString.Invariant($"{Stage}: {rows} row(s) written under {runId}"));
        Progress($"{Stage}: {kept}");

        return 0;
    }

    // The last session a line's account was walked over, none where it was not walked.
    static DateOnly? LastOf(VerdictLine line) => line.Walk is { Values: [.., var last] } ? last.Session : null;

    // Each rule an account trades by began on a day of its own, and past years are walked under all of them as they stand now: the
    // trades and the sessions are moved on by this many years, past the last of those days and by whole leap years, so each day
    // keeps its weekday, and the walk is moved back once it is made.
    // see: A long test and its account from 2019 trade as the live orders do
    const int YearsOn = 28;

    static PaperWalk AsNow(IReadOnlyList<PaperTrade> trades, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close)
    {
        static DateOnly Later(DateOnly day) => day.AddYears(YearsOn);
        static DateOnly Back(DateOnly day) => day.AddYears(-YearsOn);

        var given = new Dictionary<PaperTrade, PaperTrade>(ReferenceEqualityComparer.Instance);
        var moved = new PaperTrade[trades.Count];

        for (var at = 0; at < trades.Count; at++)
        {
            var trade = trades[at];

            moved[at] = trade with
            {
                Bought = Later(trade.Bought),
                Ended = trade.Ended is { } ended ? Later(ended) : null,
                Listed = trade.Listed is { } listed ? Later(listed) : null,
                FiredOn = trade.FiredOn is { } fired ? Later(fired) : null,
                Parts = [.. trade.Parts.Select(part => part with { On = Later(part.On) })],
            };
            given[moved[at]] = trade;
        }

        var walk = PaperAccount.Walk(Account, moved, [.. sessions.Select(Later)], (ticker, session) => close(ticker, Back(session)), oneHoldingFrom: DateOnly.MinValue);

        return walk with
        {
            Values = [.. walk.Values.Select(one => (Back(one.Session), one.Value))],
            Trades = [.. walk.Trades.Select(one => one with { Trade = given[one.Trade] })],
            MarkedFrom = walk.MarkedFrom is { } from ? Back(from) : null,
            Returns = [.. walk.Returns.Select(one => (Back(one.Session), one.Return))],
        };
    }

    // A half worked as an account on the example account from its first session, each pick with what the account did with it,
    // and its index's fund held over the same sessions.
    public static VerdictLine Line(string index, string family, VerdictHalf half, IReadOnlyList<(DateOnly Session, decimal Close)> fund, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        if (half.Why is { } why)
        {
            return VerdictLine.Unwalked(index, family, half.Half, why == VerdictWalks.Rebuilding ? VerdictLine.Rebuilding : VerdictLine.NotWalked, why, Account.Size)
                with { RecordEdge = half.Edge, Counted = half.Counted, Units = half.Units, Years = VerdictSplits.Years(half) };
        }

        // A price rule's picks stand in their night's own order, which the account buys them in, and a book's in their stocks'.
        var places = new Dictionary<DateOnly, int>();
        var trades = half.Picks.Select(pick => pick.Trade(pick.BookHoldings is null ? places[pick.Listed] = places.GetValueOrDefault(pick.Listed) + 1 : 1)).ToArray();
        var walk = AsNow([.. trades.OfType<PaperTrade>()], half.Sessions, (ticker, session) => half.Closes.TryGetValue((ticker, session), out var close) ? close : null);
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
            VerdictArithmetic.Of(fundValues, Account.Size, bills))
        {
            Units = half.Units,
            Years = VerdictSplits.Years(half),
            Held = VerdictHeld.Of(half),
            Days = half.Days,
            StopsWalk = half.Stops,
        };
    }

    // The market series the VIX's closes are stored under.
    const string Vix = "VIX";

    // A line walked at each way a stop and a trailing price sell, where it holds a walk of them.
    public static VerdictLine StopsRead(VerdictLine line, StopMarket market) =>
        line.StopsWalk is { } walk ? line with { Stops = walk(market), StopsWalk = null } : line;

    // A half's line with its picks split by its index against its 200-day average on each pick's night, over the closes of
    // the series its index is read against.
    public static VerdictLine Split(VerdictLine line, string series, IReadOnlyList<(DateOnly Session, decimal Close)> closes) =>
        line.Half == VerdictHalf.Live || line.Units.Count == 0 ? line : line with { Sides = VerdictSplits.Sides(line.Units, closes), SidesSeries = series };

    // A half's line with each closed pick's beta read off the readings held for its night and its result after beta over its
    // index's fund, and the half's beta over them.
    public static VerdictLine Betas(VerdictLine line, IReadOnlyDictionary<(DateOnly Night, string Ticker), double> readings, IReadOnlyList<(DateOnly Session, decimal Close)> fund)
    {
        if (line.Half == VerdictHalf.Live || line.Rows.Count == 0)
        {
            return line;
        }

        (VerdictPick Pick, double? Beta, double? After)[] rows =
        [
            .. line.Rows.Select(row =>
            {
                double? beta = VerdictBetas.Closed(row.Pick) && readings.TryGetValue((row.Pick.Listed, row.Pick.Ticker), out var held) ? held : null;

                return (row.Pick, beta, beta is { } one ? VerdictBetas.AfterBeta(row.Pick, one, fund) : null);
            }),
        ];

        return line with { RowBetas = [.. rows.Select(row => (row.Beta, row.After))], Beta = VerdictBetas.Over(rows) };
    }

    // The words a sector heavyweight's same-sector line says in place of a figure.
    public const string HeldAgainstItsSector = "its holdings are already held against their own sector's largest stocks";

    // A half's line with each closed pick held against its sector's other members that night, a price family's under the order it
    // was bought on and a book's holding over the same months; a sector heavyweight's saying it is already held against its sector.
    public static VerdictLine Sectors(VerdictLine line, VerdictSectors? walk)
    {
        if (line.Half == VerdictHalf.Live || line.Rows.Count == 0)
        {
            return line;
        }

        if (line.Family == HeavyweightRule.Name)
        {
            return line with { Sector = VerdictSectors.Over([], HeldAgainstItsSector) };
        }

        if (walk is null)
        {
            return line;
        }

        (VerdictPick Pick, VerdictSectorRead? Read)[] rows =
        [
            .. line.Rows.Select(row => (row.Pick, !VerdictBetas.Closed(row.Pick) ? null
                : row.Pick.BookHoldings is not null ? (row.Pick.Bought is { } bought ? walk.Holding(row.Pick.Ticker, bought, row.Pick.Sold!.Value) with { EveryMean = row.Pick.Benchmark } : null)
                : row.Pick.Place is { } place ? walk.Of(row.Pick.Ticker, place)
                : null)),
        ];

        return line with { RowSectors = [.. rows.Select(row => row.Read)], Sector = VerdictSectors.Over(rows) };
    }

    // A half's line with each closed pick's move from its night's close to the close of the session it ended held against the
    // middle of every other member's of its index over the same closes, read off the same members as the sector line.
    public static VerdictLine Picking(VerdictLine line, VerdictSectors? walk)
    {
        if (line.Half == VerdictHalf.Live || line.Rows.Count == 0 || walk is null)
        {
            return line;
        }

        (VerdictPick Pick, VerdictPicking? Read)[] rows =
        [
            .. line.Rows.Select(row => (row.Pick, VerdictBetas.Closed(row.Pick) ? walk.Picking(row.Pick.Ticker, row.Pick.Listed, row.Pick.Sold!.Value) : null)),
        ];

        return line with { RowPicking = [.. rows.Select(row => row.Read)], Picking = VerdictSectors.PickingOver(rows) };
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

    // The halves asked for of a price family, off one walk of its live rule over the long history. Its half to 2018 is walked where
    // its index's long ledger has been rebuilt, and stands as being rebuilt otherwise, none of its trades walked.
    static IReadOnlyList<VerdictLine> PriceLines(string index, string family, IReadOnlyList<string> halves, bool rebuilt, VerdictWalks.LongRead? longRead, IReadOnlyList<(DateOnly Session, decimal Close)> fund, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills, Action<string> progress)
    {
        string[] asked = [.. halves.Where(half => rebuilt || half != VerdictHalf.Long)];
        var walked = longRead is not null && asked.Length > 0
            ? VerdictWalks.PriceHalves(longRead, family, asked, progress)
            : asked.ToDictionary(half => half, half => VerdictHalf.Unwalked(half, NoLongRead), StringComparer.Ordinal);

        if (asked.Length < halves.Count)
        {
            progress($"{Stage}: the {family} on {index} is not walked over its years to {LongLedger.Through.Year}, which are being rebuilt");
        }

        return
        [
            .. halves.Select(half => walked.TryGetValue(half, out var one)
                ? Line(index, family, one, fund, bills)
                : VerdictLine.Unwalked(index, family, half, VerdictLine.Rebuilding, VerdictWalks.Rebuilding, Account.Size)),
        ];
    }

    public const string NoLongRead = "the store holds no member of the index over the long history, or its history ends before the first test year";

    // Each live book's two halves, walked over the long read at the exit it trades, its lays read as the books' own long test
    // reads them.
    async Task<IReadOnlyList<VerdictLine>> BookLinesAsync(
        string index,
        IReadOnlyList<(string Family, string Rule)> books,
        VerdictWalks.LongRead? longRead,
        IReadOnlyDictionary<string, bool> rebuilt,
        IReadOnlyList<RegisterRow> live,
        IReadOnlyList<(DateOnly Session, decimal Close)> fund,
        IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills,
        TextWriter output,
        CancellationToken cancellation)
    {
        if (longRead is null)
        {
            return [.. books.SelectMany(book => new[] { VerdictHalf.Long, VerdictHalf.Recent }.Select(half => VerdictLine.Unwalked(index, book.Family, half, VerdictLine.NotWalked, NoLongRead, Account.Size)))];
        }

        var lay = await VerdictWalks.BookLayAsync(longRead, output, cancellation);
        var walks = BookRisk.LiveBooks(live, index, lay, longRead.Inputs.Quality, longRead.Inputs.Improving).ToArray();
        var lines = new List<VerdictLine>();

        foreach (var (family, rule) in books)
        {
            var walk = walks.FirstOrDefault(one => one.Rule == rule);

            if (walk.Tape is null || walk.Book is null)
            {
                const string Off = "off its design's six settings, so the books' own test walks it at no stop and take-profit and its record box reads no figure at its exit";
                var why = walk.Rule is null ? "its lay was not read: no fact or release the book reads is held" : Off;

                lines.Add(VerdictLine.Unwalked(index, family, VerdictHalf.Long, VerdictLine.NotWalked, why, Account.Size));
                lines.Add(VerdictLine.Unwalked(index, family, VerdictHalf.Recent, VerdictLine.NotWalked, why, Account.Size));

                continue;
            }

            var exit = Core.Loop.BookExits.Of(family, index);
            var holdings = family == QualityRule.Name && live.FirstOrDefault(row => row.Candidate == rule) is { } row
                ? QualityCandidate.SettingsOf(CandidateEvaluator.Read(row.Parameters)).Holdings
                : PaperBooks.BookHoldings;
            var (recent, longHalf) = VerdictWalks.BookHalves(longRead.Read, family, walk.Tape, walk.Book((exit.Moves, exit.Multiple), exit.Half, exit.Placing), holdings, rebuilt[family], output.WriteLine, (walk.Book, exit));

            lines.Add(Line(index, family, longHalf, fund, bills));
            lines.Add(Line(index, family, recent, fund, bills));
        }

        return lines;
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
    VerdictLine LiveLine(string index, string family, PaperWorked worked, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        var settings = PaperFiguresRun.SettingsOf(dataRoot);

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

    // The AI stock picker's accounts on the index, each walked as the night works it from its first pick: its running version's,
    // each paper version's, the trained partner's, each earlier prompt version's and the fixed 5.
    async Task<List<PickerWalked>> PickersAsync(string index, DateOnly through, AccountSettings settings)
    {
        var reads = new PaperReads(databaseFile);
        var name = OwnStepCandidate.NameOf(index);
        var walked = new List<PickerWalked>();

        await AccountOrderWork.PickerAccountsAsync(reads, index, name, through, settings, DateOnly.MinValue, walked);
        await AccountOrderWork.PageAccountsAsync(reads, index, name, through, settings, DateOnly.MinValue, walked);

        return walked;
    }

    // Each of those accounts' lines, each pick read against every member of the index on its night as the sector walk holds them.
    async Task<IReadOnlyList<VerdictLine>> PickerLinesAsync(
        StoredBetas betas,
        string index,
        List<PickerWalked> walked,
        DateOnly through,
        AccountSettings settings,
        VerdictSectors? sectors,
        IReadOnlyList<(DateOnly Session, decimal Close)> indexCloses,
        IReadOnlyList<(DateOnly Session, decimal Close)> fund,
        IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills,
        CancellationToken cancellation)
    {
        var reads = new PaperReads(databaseFile);
        DateOnly[] nights = [.. walked.SelectMany(account => account.Picks.Select(pick => pick.Night)).Distinct().Order()];
        var members = nights.ToDictionary(night => night, night => sectors?.MembersOn(night) ?? []);
        string[] tickers = [.. members.Values.SelectMany(on => on.Select(member => member.Ticker)).Concat(walked.SelectMany(account => account.Picks.Select(pick => pick.Ticker))).Distinct(StringComparer.Ordinal)];
        var bars = await reads.PickerBarsAsync(tickers, nights[0], through);
        var walker = new Core.Judge.PickerWalk(
            bars.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>)[.. pair.Value.Select(bar => (bar.Session, bar.Open, bar.Close, bar.Low))], StringComparer.Ordinal),
            (_, _, _) => null);
        var typicals = new Dictionary<DateOnly, IReadOnlyDictionary<string, double>>();

        foreach (var night in nights)
        {
            cancellation.ThrowIfCancellationRequested();
            typicals[night] = await reads.TypicalMovesAsync(night);
        }

        var readings = await BetasAsync(betas, index, walked.SelectMany(account => account.Picks.Select(pick => (pick.Night, pick.Ticker))), indexCloses, cancellation);

        VerdictLine[] lines =
        [
            .. walked.Select(account => VerdictPicker.Line(
                index,
                account,
                settings,
                night => members.GetValueOrDefault(night, []),
                walker.BarsFrom,
                (ticker, night) => typicals.TryGetValue(night, out var moves) && moves.TryGetValue(ticker, out var move) ? move : null,
                (ticker, listed, ended) => sectors?.Picking(ticker, listed, ended),
                readings,
                fund,
                bills)),
        ];
        var running = walked.FindIndex(account => account.Key == PickerWalked.Running);

        if (running >= 0)
        {
            var held = new Dictionary<string, IReadOnlyList<SweepBar>>(StringComparer.Ordinal);

            await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
            await connection.OpenAsync(cancellation);

            foreach (var ticker in walked[running].Picks.Select(pick => pick.Ticker).Distinct(StringComparer.Ordinal))
            {
                held[ticker] = await PlanTrades.BarsAsync(connection, null, ticker, through, cancellation);
            }

            lines[running] = lines[running] with { StopsWalk = VerdictPicker.StopsOf(walked[running], lines[running], held) };
        }

        return lines;
    }

    // The changes the monthly run passed that run on paper as a variant on the index, each walked over the per-rule test's
    // test years as the per-rule test walks it with today's rule of its family beside it; none where the index holds none.
    async Task<IReadOnlyList<VerdictLine>> ChangeLinesAsync(
        StoredBetas betas,
        string index,
        IReadOnlyList<LoopPass> passes,
        IReadOnlyList<RegisterRow> standing,
        VerdictSectorMap map,
        string series,
        IReadOnlyList<(DateOnly Session, decimal Close)> indexCloses,
        IReadOnlyList<(DateOnly Session, decimal Close)> fund,
        IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills,
        TextWriter output,
        CancellationToken cancellation)
    {
        var history = new SweepHistory(databaseFile);
        var through = await history.NewestSessionAsync(cancellation);
        var large = index == WalkForwardTester.LargeIndex;
        var inputs = large
            ? await history.ReadAsync(through, output.WriteLine, cancellation)
            : await history.ReadAsync(through, output.WriteLine, cancellation, index: index, asItStood: true);

        if (inputs.Names.Count == 0)
        {
            return [];
        }

        var read = await WalkForwardTester.ReadAsync(index, history, through, inputs, cancellation);

        if (read.Folds.Count == 0)
        {
            return [];
        }

        var market = await history.MarketAsync(through, cancellation);
        (string, Core.Filter.FilterSettings, LargePullback)? filter = null;
        IdeaReplay? pullbacks = null;

        if (large && await WalkForwardTester.OpenVersionAsync(databaseFile, cancellation) is { } open)
        {
            var (replay, candidates) = WalkForwardTester.PullbackCandidates(read, market, output.WriteLine);

            filter = (open.Version, open.Settings, new LargePullback(replay.Series, candidates));
            pullbacks = replay;
        }

        var tester = new WalkForwardTester(clock, databaseFile, dataRoot, output);
        var (ruleInputs, _) = await tester.RuleInputsAsync(index, read, history, null, through, inputs, market, filter, pullbacks, standing, cancellation);
        HashSet<string> families = [.. passes.Select(pass => pass.Family)];
        RuleUnderTest[] walked = [.. RuleTests.Parts(ruleInputs).Where(part => families.Contains(part.Family)).SelectMany(part => RuleTests.WalkPart(ruleInputs, part.Walk))];
        var newest = await VerdictLoop.NewestCutoffAsync(databaseFile, cancellation);
        var lines = new List<VerdictLine>();

        foreach (var change in VerdictLoop.Changes(walked, standing, passes))
        {
            var (own, today) = VerdictLoop.Halves(read, change, ruleInputs.Approved, newest);

            lines.Add(Line(index, VerdictLoop.Key(change.Pass), own, fund, bills));
            lines.Add(Line(index, VerdictLoop.TodayKey(change.Pass), today, fund, bills));
        }

        output.WriteLine(FormattableString.Invariant($"{Stage}: {lines.Count / 2} change(s) the monthly run passed on {index} walked over the per-rule test's test years"));

        var sectors = VerdictSectors.OverRead(read, map);
        var readings = await BetasAsync(betas, index, lines.SelectMany(line => line.Rows).Where(row => VerdictBetas.Closed(row.Pick)).Select(row => (row.Pick.Listed, row.Pick.Ticker)), indexCloses, cancellation);

        return [.. lines.Select(line => Picking(Sectors(Betas(Split(line, series, indexCloses), readings, fund), sectors), sectors))];
    }

    // A market series' closes from the session given to the newest: an index's fund's from just before the first session the
    // sums read, and the series an index's 200-day average is read on from its first; the long pull's first and the nights' own
    // after its last, at one scale, so what a fund became holds every dividend it paid.
    async Task<IReadOnlyList<(DateOnly Session, decimal Close)>> ClosesAsync(string series, DateOnly from, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        async Task<IReadOnlyList<(DateOnly Session, decimal Close)>> Read(string statement)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = statement;
            command.Parameters.AddWithValue("$series", series);
            command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            var closes = new List<(DateOnly Session, decimal Close)>();

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                closes.Add((Day(reader.GetString(0)), Money.FromStorage(reader.GetString(1))));
            }

            return closes;
        }

        return JoinedCloses.Of(await Read(PulledCloses), await Read(NightsCloses));
    }

    // An index's sectors as they stood, read once for every line of it.
    async Task<VerdictSectorMap> SectorMapAsync(string index, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        return await VerdictSectorMap.ReadAsync(connection, index, cancellation);
    }

    // Each night's beta reading for each stock asked, under the catalogue's version now or a history row under a version
    // before it whose beta reads the same; a night holding none of those worked again from the stock's stored prices to it.
    async Task<IReadOnlyDictionary<(DateOnly Night, string Ticker), double>> BetasAsync(StoredBetas held, string index, IEnumerable<(DateOnly Night, string Ticker)> asked, IReadOnlyList<(DateOnly Session, decimal Close)> indexCloses, CancellationToken cancellation)
    {
        IReadOnlyList<(DateOnly Session, double Close)> market = [.. indexCloses.Select(one => (one.Session, Statistic.FromPrice(one.Close)))];
        var betas = new Dictionary<(DateOnly Night, string Ticker), double>();

        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        foreach (var (key, stored) in await held.OfAsync(index, asked, cancellation))
        {
            if ((stored ?? await VerdictBetas.WorkedAsync(connection, key.Ticker, key.Night, market, cancellation)) is { } beta)
            {
                betas[key] = beta;
            }
        }

        return betas;
    }

    // Every stock's typical daily move on each night an account of the AI stock picker picked, as its lines read them.
    async Task<string> TypicalsSaidAsync(IReadOnlyList<PickerWalked> walked)
    {
        var reads = new PaperReads(databaseFile);
        var nights = new List<(DateOnly Night, IReadOnlyDictionary<string, double> Moves)>();

        foreach (var night in walked.SelectMany(account => account.Picks.Select(pick => pick.Night)).Distinct().Order())
        {
            nights.Add((night, await reads.TypicalMovesAsync(night)));
        }

        return VerdictInputs.Typicals(nights);
    }

    // Every line of the run in one transaction with its row on the run log: the bills new to the store, each line's account, and
    // each half's picks and each line's weeks for the newest run alone.
    async Task<(int Rows, string Kept)> StoreAsync(VerdictRun run, Reuse reuse, CancellationToken cancellation)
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
                    ("$worked_at", workedAt), ("$beta", line.Beta?.Beta), ("$beta_picks", line.Beta?.Picks), ("$no_beta", line.Beta?.NoReading),
                    ("$after_beta", line.Beta?.AfterBeta), ("$after_beta_picks", line.Beta?.AfterPicks),
                    ("$sector_picks", line.Sector is { Why: null } held ? held.Picks : null), ("$sector_lone", line.Sector is { Why: null } lone ? lone.Lone : null),
                    ("$no_sector", line.Sector is { Why: null } none ? none.NoSector : null), ("$sector_edge", line.Sector?.Edge),
                    ("$every_edge", line.Sector?.EveryEdge), ("$sector_why", line.Sector?.Why),
                    ("$picking_picks", line.Picking?.Picks), ("$picking_beat", line.Picking?.Beat), ("$picking_share", line.Picking?.Share),
                    ("$first_bought", Text(line.Held?.FirstBought)), ("$held_trades", line.Held?.Trades),
                    ("$median_sessions", line.Held?.MedianSessions), ("$ended_within", line.Held?.EndedWithin), ("$worst_close", line.Held?.WorstClose), ("$reached_target", line.Held?.ReachedTarget),
                ]);

            for (var ordinal = 0; ordinal < line.Rows.Count; ordinal++)
            {
                var (pick, taken) = line.Rows[ordinal];
                var (beta, afterBeta) = ordinal < line.RowBetas.Count ? line.RowBetas[ordinal] : (null, null);
                var sector = ordinal < line.RowSectors.Count ? line.RowSectors[ordinal] : null;
                var picked = ordinal < line.RowPicking.Count ? line.RowPicking[ordinal] : null;

                rows += await ExecuteAsync(
                    InsertTrade,
                    [
                        ("$run_id", run.RunId), .. keys, ("$ordinal", ordinal), ("$ticker", pick.Ticker), ("$listed", Text(pick.Listed)),
                        ("$bought", Text(pick.Bought)), ("$sold", Text(pick.Sold)), ("$result", pick.Result), ("$benchmark", pick.Benchmark),
                        ("$edge", pick.Edge), ("$buy", Stored(pick.Buy)), ("$stop", Stored(pick.Stop)), ("$sale", Stored(pick.Sale)),
                        ("$share_count", taken?.Shares ?? 0L), ("$taken", TakenWords(pick, taken)), ("$why", pick.NoTrade ?? taken?.Skipped),
                        ("$beta", beta), ("$after_beta", afterBeta),
                        ("$sector", sector?.Sector), ("$sector_others", sector?.Others), ("$sector_mean", sector?.SectorMean), ("$every_mean", sector?.EveryMean),
                        ("$move", picked?.Move), ("$middle_move", picked?.Middle), ("$beat", picked?.Beat is { } beat ? (beat ? 1L : 0L) : null),
                    ]);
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

            // A change the monthly run passed is walked as its rule is and not stored beside it, its exits being its rule's own.
            foreach (var (level, place) in (VerdictLoop.IsChange(line.Family) ? [] : line.Days?.Levels ?? []).Select((level, place) => (level, place)))
            {
                rows += await ExecuteAsync(
                    InsertDay,
                    [
                        ("$run_id", run.RunId), .. keys, ("$level", place), ("$multiple", level.Multiple), ("$counted", level.Counted),
                        ("$close_edge", level.Close), ("$day_edge", level.Day), ("$in_the_day", level.InTheDay), ("$held_both", level.HeldBoth),
                        ("$left_out", line.Days!.LeftOut), ("$unread", line.Days.Unread),
                    ]);
            }

            foreach (var level in line.Stops?.Settings ?? [])
            {
                rows += await ExecuteAsync(
                    InsertStop,
                    [
                        ("$run_id", run.RunId), ("$index_code", line.Index), ("$family", line.Family),
                        ("$half", line.Half == VerdictHalf.Live ? VerdictHalf.Recent : line.Half), ("$setting", level.Place),
                        ("$trail", StopSettings.Trail(level.Setting)), ("$begins", StopSettings.Starts(level.Setting)),
                        ("$sells", StopSettings.Sells(level.Setting)), ("$takes", StopSettings.Takes(level.Setting)), ("$counted", level.Counted),
                        ("$edge", level.Edge), ("$in_the_day", level.InTheDay), ("$held_both", level.HeldBoth), ("$read_as_calm", level.ReadAsCalm),
                        ("$left_out", line.Stops!.LeftOut), ("$unread", line.Stops.Unread), ("$calm_sessions", line.Stops.CalmSessions), ("$no_beta", line.Stops.NoBeta),
                    ]);
            }

            foreach (var year in line.Years)
            {
                rows += await ExecuteAsync(
                    InsertYear,
                    [
                        ("$run_id", run.RunId), .. keys, ("$year", year.Year), ("$picks", year.Picks), ("$edge", year.Edge),
                        ("$call", year.Call), ("$complete", year.Complete ? 1L : 0L),
                    ]);
            }

            foreach (var side in line.Sides)
            {
                rows += await ExecuteAsync(
                    InsertMarket,
                    [("$run_id", run.RunId), .. keys, ("$side", side.Side), ("$series", line.SidesSeries), ("$picks", side.Picks), ("$edge", side.Edge)]);
            }
        }

        foreach (var revision in run.Revisions)
        {
            rows += await ExecuteAsync(
                InsertRevision,
                [
                    ("$run_id", run.RunId), ("$index_code", revision.Index), ("$family", revision.Family), ("$number", revision.Number),
                    ("$first_session", Text(revision.From)), ("$last_session", Text(revision.Until)), ("$changed", revision.Changed),
                    ("$why", revision.Why), ("$why_from", revision.WhyFrom), ("$next_changed", revision.Next), ("$trades", revision.Trades),
                    ("$closed", revision.Closed.Closed), ("$result", revision.Result), ("$edge", revision.Edge), ("$altered", revision.Altered),
                    ("$walked", revision.Walked), ("$differing", revision.Differing), ("$altered_words", revision.AlteredWords),
                    ("$compared", revision.Closed.Compared), ("$never_compared", revision.Closed.NeverJson()),
                ]);
        }

        // The rows of every line that stands, and what each line of the run stands on.
        var changes = new List<(string Index, string Family, string Half)>();

        if (reuse.From is { } from && reuse.Kept.Any(kept => kept.Family == VerdictBasis.Changes))
        {
            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = "SELECT index_code, family, half FROM verdict_account WHERE run_id = $from AND substr(family, 1, length($prefix)) = $prefix;";
            command.Parameters.AddWithValue("$from", from);
            command.Parameters.AddWithValue("$prefix", VerdictLoop.Prefix);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                changes.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        var keptRows = await KeepAsync(run.RunId, reuse, changes, ExecuteAsync);
        var words = ReusedWords(reuse.Kept.Count, keptRows, reuse.Worked.Count, rows, clock.UtcNow - run.Started, reuse.Moved);

        rows += keptRows;

        foreach (var basis in reuse.Kept.Concat(reuse.Worked).Concat(reuse.Prices.Values))
        {
            rows += await ExecuteAsync(
                InsertBasis,
                ("$run_id", run.RunId), ("$index_code", basis.Index), ("$family", basis.Family), ("$half", basis.Half),
                ("$through", Text(basis.Through)), ("$basis", basis.Words), ("$worked_run", basis.WorkedRun));
        }

        await ExecuteAsync(
            AppendRun,
            ("$run_id", run.RunId), ("$stage", Stage), ("$started_at", Instant(run.Started)), ("$ended_at", Instant(clock.UtcNow)),
            ("$outcome", run.Bills.Refused is null ? "ok" : "partial"), ("$rows_written", rows), ("$network_requests", run.Bills.Requests),
            ("$detail", words + "; " + Detail(run)));

        await transaction.CommitAsync(cancellation);

        return (rows, words);
    }

    // What the run page reads of a run: each line's state, its picks and what its account took, its weeks and the bills.
    public static string Detail(VerdictRun run) =>
        string.Join(
            "; ",
            run.Lines.Select(line => line.State != VerdictLine.Walked
                ? FormattableString.Invariant($"{line.Index} {line.Family} {line.Half}: {line.State}")
                : FormattableString.Invariant($"{line.Index} {line.Family} {line.Half}: {line.Picks} pick(s), {line.Taken} taken, {line.NoCash} with no cash, {line.Account.Weeks.Count} week(s)"))
                .Append(run.VixFrom is { } from ? $"the VIX's closes stored from {Text(from)}" : "no VIX close stored")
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
