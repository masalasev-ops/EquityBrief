using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Verdicts;
using EquityBrief.Data;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// One pick a rule's record counts: its stock, the night that listed it, the session it was bought and the session it was
// sold, its result per $1 risked after costs, its benchmark and its result less the benchmark, each none where the walk
// gives none; and the prices the account walks it at, its buy, its stop the risk its result is counted in under that buy,
// and its sale the buy moved by its result in that risk, so the account's gain on it is its result per $1 risked times the
// dollars it risked, its costs inside the result. Why it is no trade of the account where it is none.
// see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock
public sealed record VerdictPick(
    string Ticker,
    DateOnly Listed,
    DateOnly? Bought,
    DateOnly? Sold,
    double? Result,
    double? Benchmark,
    double? Edge,
    decimal? Buy,
    decimal? Stop,
    decimal? Sale,
    string? NoTrade = null)
{
    // The trade the account walks, its costs inside its sale; none for a pick that is no trade of it.
    public PaperTrade? Trade(int place) =>
        NoTrade is null && Bought is { } bought && Buy is { } buy && Stop is { } stop && Sold is { } sold && Sale is { } sale
            ? new PaperTrade(Ticker, bought, buy, stop, sold, sale, 0m, place, Listed: Listed)
            : null;
}

// One half of a rule's record: its picks as the walk gives them, the mean result less benchmark its record box reads and how
// many picks that mean is over, the sessions its account is walked over and each held stock's close on them; why it was not
// walked where it was not.
public sealed record VerdictHalf(
    string Half,
    IReadOnlyList<VerdictPick> Picks,
    double? Edge,
    int Counted,
    IReadOnlyList<DateOnly> Sessions,
    IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal> Closes,
    string? Why = null)
{
    // The long test's years to 2018, the plan's test from 2019, and the rule's account as Accounts walks it.
    public const string Long = "long";

    public const string Recent = "recent";

    public const string Live = "live";

    public static VerdictHalf Unwalked(string half, string why) => new(half, [], null, 0, [], new Dictionary<(string, DateOnly), decimal>(), why);

    // The half's trades as the account takes them, a session's buys in their stocks' order.
    public IReadOnlyList<PaperTrade> Trades() =>
        [.. Picks.Select(pick => pick.Trade(1)).OfType<PaperTrade>().OrderBy(trade => trade.Bought).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)];
}

// A rule's picks from the two walks that give its record box its figures, each walked unchanged: the test of the buy and sell
// points from 2019 under the plan the rule's live registration states, and the per-rule test over the long history to 2018
// from its family's first test year. Each half's mean result less benchmark is the record box's own: from 2019 over every
// pick offered, a pick with no result counted as nothing, and over the long history over every trade with a result in the
// test years, a result past 20 risks either way counted as none. It reads the store and writes nothing.
// see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock
// see: A price family's record box draws the long test's years to 2018 beside its record from 2019, the long box saying it is being rebuilt until the long ledger is
public static class VerdictWalks
{
    // The family's setups from 2019 as the test of the buy and sell points reads them.
    const string Setups = @"
        SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value
        FROM long_setup WHERE index_code = $index AND live_pass = 1 AND session_date >= $standing AND family = $family
        UNION ALL
        SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value
        FROM setup WHERE index_code = $index AND live_pass = 1 AND session_date >= $standing AND family = $family;";

    public const string NotReadAgain = "its fill could not be read again from its stock's prices";

    // The record box's mean result less benchmark over the picks a half counts, in their order, a pick counted with no result
    // counted as nothing; none where none holds a result.
    public static double? MeanEdge(IReadOnlyList<double?> counted)
    {
        var (sum, any) = (0.0, false);

        foreach (var edge in counted)
        {
            if (edge is { } one)
            {
                sum += one;
                any = true;
            }
        }

        return any ? sum / counted.Count : null;
    }

    // The plan the test reads a family against where its live rule states none: the next open, the rule's stop and its sale.
    static PlanCombination Traded => PlanPoints.Combinations.First(one => one.Entry == PlanPoints.NextOpen && one.Stop == PlanPoints.RuleStop && one.Exit == PlanPoints.RuleSale);

    // The half from 2019: every setup of the family on the index walked under the live rule's plan by the test's own walker,
    // each pick it offers kept, and each it does not listed with why.
    public static async Task<VerdictHalf> RecentAsync(string databaseFile, string index, string family, DateTimeOffset at, Action<string> progress, CancellationToken cancellation)
    {
        var (walker, through, read) = await PlanPointTest.WalkerAsync(databaseFile, index, progress, cancellation);
        IReadOnlyList<RegisterRow> register;
        List<PlanPointTest.FlaggedSetup> setups;

        await using (var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            register = await PlanPointTest.RegisterRowsAsync(connection, null, cancellation);
            setups = await SetupsAsync(connection, index, family, cancellation);
        }

        var plan = PlanPointTest.LivePlans(register, at, index).GetValueOrDefault(family) ?? Traded;
        DateOnly[] calendar = [.. read];
        var series = walker.Stocks;
        var names = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        for (var name = 0; name < series.Count; name++)
        {
            (names.TryGetValue(series[name].Name.Ticker, out var list) ? list : names[series[name].Name.Ticker] = []).Add(name);
        }

        var worked = new IReadOnlyList<PlanPointTest.Worked>[setups.Count];

        Parallel.For(0, setups.Count, new ParallelOptions { CancellationToken = cancellation }, one => worked[one] = walker.WorkedUnder(setups[one], [plan]));

        var prices = new Prices(series);
        var closes = new Dictionary<(string Ticker, DateOnly Session), decimal>();
        var picks = new List<VerdictPick>();
        var offered = new List<double?>();

        for (var one = 0; one < setups.Count; one++)
        {
            if (worked[one] is not [var walked])
            {
                continue;
            }

            if (walked.Pick is not { } pick)
            {
                picks.Add(new VerdictPick(setups[one].Ticker, setups[one].Session, null, null, null, null, null, null, null, null, walked.Words));

                continue;
            }

            offered.Add(pick.Filled && pick.Result is not null ? pick.Edge : null);
            picks.Add(RecentPick(setups[one], walked, pick, plan, calendar, names, prices, closes));
        }

        progress(FormattableString.Invariant($"{VerdictWait.Verb}: {offered.Count} pick(s) of the {family} offered from {LongLedger.StandingFrom.Year} under {plan.Words}, {picks.Count - offered.Count} not yet ended"));

        return new VerdictHalf(
            VerdictHalf.Recent,
            picks,
            MeanEdge(offered),
            offered.Count,
            [.. calendar.Where(session => session >= LongLedger.StandingFrom && session <= through)],
            closes);
    }

    // A pick offered from 2019: its figures as the walk worked them, its fill read again from its stock's prices as the walk
    // read it, its sale the session its walk ended on, and the risk its result is in the rule's own plan at the pick's close.
    static VerdictPick RecentPick(PlanPointTest.FlaggedSetup setup, PlanPointTest.Worked worked, PlanPick pick, PlanCombination plan, DateOnly[] calendar, Dictionary<string, List<int>> names, Prices prices, Dictionary<(string Ticker, DateOnly Session), decimal> closes)
    {
        double? benchmark = pick.Result is { } made && pick.Edge is { } over ? made - over : null;
        var figures = new VerdictPick(setup.Ticker, setup.Session, null, null, pick.Result, benchmark, pick.Edge, null, null, null);

        if (!pick.Filled || pick.Result is not { } result)
        {
            return figures with { NoTrade = worked.Words };
        }

        if (Placed(setup, calendar, names, prices.Series) is not { } placed)
        {
            return figures with { NoTrade = NotReadAgain };
        }

        var (name, bar) = placed;
        var one = prices.Series[name];
        var (opens, lows, shut) = prices.Of(name);
        var found = plan.Entry == PlanPoints.FirstPullback
            ? PlanPoints.PullbackFillOf(shut, opens, bar, plan.Window)
            : PlanPoints.FillOf(opens, lows, bar, worked.Level, plan.Window);

        if (found is not { } fill || fill.Price != worked.Fill)
        {
            return figures with { NoTrade = NotReadAgain };
        }

        var factor = setup.Entry > 0 ? shut[bar] / setup.Entry : 1;
        var risk = shut[bar] - (setup.Stop * factor);
        var ended = Math.Min(fill.Bar + pick.Sessions, one.Bars.Length - 1);

        Hold(closes, one, fill.Bar, ended);

        return figures with
        {
            Bought = one.Bars[fill.Bar].Session,
            Sold = one.Bars[ended].Session,
            Buy = Price(fill.Price),
            Stop = Price(fill.Price - risk),
            Sale = Price(fill.Price + (result * risk)),
        };
    }

    // The setup's stock and its bar, as the test's walker places it.
    static (int Name, int Bar)? Placed(PlanPointTest.FlaggedSetup setup, DateOnly[] calendar, Dictionary<string, List<int>> names, IReadOnlyList<SweepSeries> series)
    {
        var at = Array.BinarySearch(calendar, setup.Session);

        if (at < 0 || !names.TryGetValue(setup.Ticker, out var held))
        {
            return null;
        }

        foreach (var name in held)
        {
            if (IndexNightRead.BarOf(series[name], at) is >= 0 and var bar)
            {
                return (name, bar);
            }
        }

        return null;
    }

    // The half to 2018: the live rule walked by the per-rule test over the long history as the monthly run's long test walks
    // it, with none of the walks beside it, each trade it kept in a test year from its family's first to 2018. The S&P 500's
    // pullback alone.
    public static async Task<VerdictHalf> LongAsync(string databaseFile, string index, string family, DateTimeOffset at, Action<string> progress, CancellationToken cancellation)
    {
        if (index != WalkForwardTester.LargeIndex || family != Core.Families.SetupFamilies.Pullback)
        {
            return VerdictHalf.Unwalked(VerdictHalf.Long, "only the S&P 500's pullback is walked over the long history by the sums");
        }

        var history = new SweepHistory(databaseFile);
        var through = await history.NewestSessionAsync(cancellation);
        var longHistory = new LongHistoryReader(databaseFile);
        var inputs = await longHistory.ReadAsync(index, through, progress, cancellation);
        var read = await WalkForwardTester.WithFundAsync(await WalkForwardTester.ReadLongAsync(index, history, through, inputs, cancellation), longHistory, through, cancellation);

        (read, _) = await WalkForwardTester.WithIncomeAsync(read, longHistory, cancellation);

        if (await WalkForwardTester.OpenVersionAsync(databaseFile, cancellation) is not { } open)
        {
            return VerdictHalf.Unwalked(VerdictHalf.Long, "the swing filter holds no open version, which the long test walks the S&P 500's pullback at");
        }

        IReadOnlyList<RegisterRow> register;
        IReadOnlyDictionary<string, LoopChange> approved;
        Func<long, TreeModel?> trees;

        await using (var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            register = ShadowColumn.StandingAt(await PlanPointTest.RegisterRowsAsync(connection, null, cancellation), at);
            approved = await IndexFamilies.StoredSettingsAsync(connection, index, cancellation);
            trees = await StoredTrees.ReadAsync(connection, null, cancellation);
        }

        var market = await longHistory.SeriesOfAsync([PlanPointTest.Market, "VIX"], through, cancellation);
        var (replay, candidates) = WalkForwardTester.PullbackCandidates(read, market, progress);
        var readings = await LoopReadings.ReadAsync(read, databaseFile, through, cancellation);
        var walkedOver = new RuleTestInputs(read, register, approved, market, null, readings, trees, (open.Version, open.Settings, new LargePullback(replay.Series, candidates)), progress, replay);
        var live = RuleTests.LargePullbacks(walkedOver, beside: false).FirstOrDefault(rule => rule.Standing == RuleTests.Live);

        if (live is not { Trades: RuleTests.WalkedUnits walked } || register.FirstOrDefault(row => row.Candidate == live.Rule) is not { } row)
        {
            return VerdictHalf.Unwalked(VerdictHalf.Long, live?.Why ?? "no live rule of the S&P 500's pullback stands");
        }

        var hooks = RuleTests.OwnHooksOn(approved.GetValueOrDefault(family), CandidateEvaluator.Read(row.Parameters))?.Hooks ?? LoopChange.NoHooks;
        var plan = RuleHooks.Of(hooks).Plan;
        var first = LongTest.FirstTestYear(family, index);
        LoopFold[] folds = [.. read.Folds.Where(fold => fold.Year >= first)];
        var prices = new Prices(read.Series);
        var closes = new Dictionary<(string Ticker, DateOnly Session), decimal>();
        var picks = new List<VerdictPick>();
        var counted = new List<double?>();

        foreach (var trade in walked.Walked)
        {
            var listed = read.Calendar[trade.Entry];

            if (listed > LongLedger.Through || !folds.Any(fold => LoopFolds.Tests(fold, listed)))
            {
                continue;
            }

            var pick = LongPick(read, trade, listed, plan, family, prices, closes);

            if (pick.Edge is not null)
            {
                counted.Add(pick.Edge);
            }

            picks.Add(pick);
        }

        progress(FormattableString.Invariant($"{VerdictWait.Verb}: {picks.Count} trade(s) of the long test's {family} from {first} to {LongLedger.Through.Year}, {counted.Count} with a result"));

        return new VerdictHalf(
            VerdictHalf.Long,
            picks,
            MeanEdge(counted),
            counted.Count,
            [.. read.Calendar.Where(session => session.Year >= first && session <= LongLedger.Through)],
            closes);
    }

    // A trade of the long walk: its figures as the walk worked them, a result past 20 risks either way none; its fill read
    // again as the walk read it, under the plan the rule stands at where it stands at one and at the next open otherwise; its
    // sale the session its walk ended on; and the risk its result is in, its listing's close less its stop.
    static VerdictPick LongPick(LoopRead read, ExitProcedures.Walked trade, DateOnly listed, PlanCombination? plan, string family, Prices prices, Dictionary<(string Ticker, DateOnly Session), decimal> closes)
    {
        var listing = trade.Trade.Listing;
        var one = read.Series[listing.Name];
        var outlying = LongLedger.Outlying(trade.Edge);
        double? benchmark = double.IsNaN(trade.Trade.Benchmark) ? null : trade.Trade.Benchmark;
        var figures = new VerdictPick(one.Name.Ticker, listed, null, null, trade.Trade.Result, benchmark, outlying ? null : trade.Edge, null, null, null);

        if (trade.Trade.Result is not { } result || trade.Exit is not { } exit)
        {
            return figures with { NoTrade = trade.End.Length > 0 ? trade.End : "no result: not filled, or not ended where the history ends" };
        }

        if (outlying)
        {
            return figures with { NoTrade = FormattableString.Invariant($"no result: past {LongLedger.OutlyingRisks} risks either way") };
        }

        var (opens, lows, shut) = prices.Of(listing.Name);
        (int Bar, double Price, int Ended)? held = null;

        if (plan is not null)
        {
            double? target = listing.Trails || double.IsNaN(listing.Target) ? null : listing.Target;
            var order = PlanTrades.Place(plan, family, one, listing.Bar, listing.Stop, target, listing.Trails ? listing.Trail : null, listing.Cap)
                ?? PlanTrades.Unplaced(plan, listing.Stop, listing.Cap);
            var state = PlanHook.Walk(order, opens, lows, shut, listing.Bar, order.RsiAbove is null ? default : PlanPoints.RsiOf(shut));

            if (state is { FillBar: { } bar, Fill: { } price, Outcome: { } outcome } && listing.Session + bar - listing.Bar + outcome.Sessions == exit)
            {
                held = (bar, price, bar + outcome.Sessions);
            }
        }
        else if (OpenFills.OpenAfter(one, listing.Bar) is { } price && IndexNightRead.BarOf(one, exit) is >= 0 and var ended)
        {
            held = (listing.Bar + 1, price, ended);
        }

        if (held is not { } kept || kept.Ended < kept.Bar || kept.Ended >= one.Bars.Length)
        {
            return figures with { NoTrade = NotReadAgain };
        }

        var (bought, fill, sold) = kept;
        var risk = listing.Entry - listing.Stop;

        Hold(closes, one, bought, sold);

        return figures with
        {
            Bought = one.Bars[bought].Session,
            Sold = one.Bars[sold].Session,
            Buy = Price(fill),
            Stop = Price(fill - risk),
            Sale = Price(fill + (result * risk)),
        };
    }

    // A held stock's closes over its hold, which the account marks it by.
    static void Hold(Dictionary<(string Ticker, DateOnly Session), decimal> closes, SweepSeries one, int from, int to)
    {
        for (var bar = Math.Max(0, from); bar <= to && bar < one.Bars.Length; bar++)
        {
            closes.TryAdd((one.Name.Ticker, one.Bars[bar].Session), one.Bars[bar].Close);
        }
    }

    // A price of the walk as the account holds it; none for one no price can be.
    static decimal? Price(double price) => double.IsFinite(price) ? Statistic.ToPrice(price) : null;

    static async Task<List<PlanPointTest.FlaggedSetup>> SetupsAsync(SqliteConnection connection, string index, string family, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = Setups;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$family", family);
        command.Parameters.AddWithValue("$standing", LongLedger.StandingFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var rows = new List<PlanPointTest.FlaggedSetup>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            double? Read(int column) => reader.IsDBNull(column) ? null : Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));

            rows.Add(new PlanPointTest.FlaggedSetup(
                reader.GetString(0),
                reader.GetString(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Read(3) ?? 0,
                Read(4) ?? 0,
                Read(5),
                Read(6),
                reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetDouble(8)));
        }

        return rows;
    }

    // Each stock's opens, lows and closes, read once.
    sealed class Prices(IReadOnlyList<SweepSeries> series)
    {
        readonly Dictionary<int, (double[] Opens, double[] Lows, double[] Closes)> read = [];

        public IReadOnlyList<SweepSeries> Series => series;

        public (double[] Opens, double[] Lows, double[] Closes) Of(int name)
        {
            if (!read.TryGetValue(name, out var held))
            {
                var bars = series[name].Bars;

                held = ([.. bars.Select(bar => Statistic.FromPrice(bar.Open))], [.. bars.Select(bar => Statistic.FromPrice(bar.Low))], [.. bars.Select(bar => Statistic.FromPrice(bar.Close))]);
                read[name] = held;
            }

            return held;
        }
    }
}
