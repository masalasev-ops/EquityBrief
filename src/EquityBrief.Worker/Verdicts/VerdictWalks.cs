using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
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
// dollars it risked, its costs inside the result. Why it is no trade of the account where it is none. A book's holding is
// bought at its first session's close, its result a share of its buy and its benchmark its book's, with no stop: the
// account sizes it as a book its size holds, and one still held at the history's end has no sale.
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
    string? NoTrade = null,
    int? BookHoldings = null)
{
    // The pick walked again selling at its take-profit during the day, none where it was bought nowhere or its plan did not walk
    // again as its test walked it.
    public DayRead? Day { get; init; }

    // The plan it was bought on as the benchmark enters it on every member, none where its walk places it nowhere.
    public VerdictPlace? Place { get; init; }

    // The trade the account walks, its costs inside its sale; none for a pick that is no trade of it.
    public PaperTrade? Trade(int place) =>
        NoTrade is not null || Bought is not { } bought || Buy is not { } buy ? null
        : BookHoldings is { } holdings ? new PaperTrade(Ticker, bought, buy, null, Sold, Sale, 0m, place, BookHoldings: holdings, Listed: Listed)
        : Stop is { } stop && Sold is { } sold && Sale is { } sale ? new PaperTrade(Ticker, bought, buy, stop, sold, sale, 0m, place, Listed: Listed)
        : null;
}

// One half of a rule's record: its picks as the walk gives them, the mean result less benchmark its record box reads and how
// many picks that mean is over, the sessions its account is walked over and each held stock's close on them; why it was not
// walked where it was not. Its units are what its mean is over in order, each pick's night and result less the benchmark, a
// book's each month's opening session and its edge in percentage points.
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

    public IReadOnlyList<(DateOnly Listed, double? Edge)> Units { get; init; } = [];

    // The half selling at the take-profit during the day, none for the live line and a half not walked.
    public DayHalf? Days { get; init; }

    // The half at each way a stop and a trailing price sell, walked once the market they read is given; none where Days is none.
    public Func<StopMarket, StopHalfTest>? Stops { get; init; }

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
public static partial class VerdictWalks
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
    public static PlanCombination Traded => PlanPoints.Combinations.First(one => one.Entry == PlanPoints.NextOpen && one.Stop == PlanPoints.RuleStop && one.Exit == PlanPoints.RuleSale);

    // The half from 2019: every setup of the family on the index walked under the live rule's plan by the test's own walker,
    // each pick it offers kept, and each it does not listed with why.
    public static async Task<VerdictHalf> RecentAsync(string databaseFile, string index, string family, DateTimeOffset at, Action<string> progress, CancellationToken cancellation) =>
        await RecentAsync(await PlanPointTest.WalkerAsync(databaseFile, index, progress, cancellation), databaseFile, index, family, at, progress, cancellation);

    // The same over a walker read once for every family of the index.
    public static async Task<VerdictHalf> RecentAsync((PlanPointTest.Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar) walk, string databaseFile, string index, string family, DateTimeOffset at, Action<string> progress, CancellationToken cancellation)
    {
        var (walker, through, read) = walk;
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
        var names = NamesOf(series);
        var worked = new IReadOnlyList<PlanPointTest.Worked>[setups.Count];

        Parallel.For(0, setups.Count, new ParallelOptions { CancellationToken = cancellation }, one => worked[one] = walker.WorkedUnder(setups[one], [plan]));

        var prices = new Prices(series);
        var closes = new Dictionary<(string Ticker, DateOnly Session), decimal>();
        var picks = new List<VerdictPick>();
        var offered = new List<double?>();
        var days = new List<(double? Edge, DayRead? Read)>();
        var levels = LevelsOf(plan);
        var leftOut = 0;
        var units = new List<(DateOnly Listed, double? Edge)>();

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
            units.Add((setups[one].Session, offered[^1]));
            picks.Add(RecentPick(setups[one], walked, pick, plan, levels, calendar, names, prices, closes));
            days.Add((offered[^1], picks[^1].Day));
            leftOut += walked.LeftOut ? 1 : 0;
        }

        progress(FormattableString.Invariant($"{VerdictWait.Verb}: {offered.Count} pick(s) of the {family} offered from {LongLedger.StandingFrom.Year} under {plan.Words}, {picks.Count - offered.Count} not yet ended"));

        DateOnly[] sessions = [.. calendar.Where(session => session >= LongLedger.StandingFrom && session <= through)];

        return new VerdictHalf(VerdictHalf.Recent, picks, MeanEdge(offered), offered.Count, sessions, closes)
        {
            Units = units,
            Days = DaysOver(levels, days, asNothing: true, leftOut),
            Stops = market => StopsOver([.. days.Select(pick => (pick.Edge, pick.Read?.Stops))], asNothing: true, leftOut, sessions, market),
        };
    }

    // A pick offered from 2019: its figures as the walk worked them, its fill read again from its stock's prices as the walk
    // read it, its sale the session its walk ended on, and the risk its result is in the rule's own plan at the pick's close.
    static VerdictPick RecentPick(PlanPointTest.FlaggedSetup setup, PlanPointTest.Worked worked, PlanPick pick, PlanCombination plan, IReadOnlyList<double?> levels, DateOnly[] calendar, Dictionary<string, List<int>> names, Prices prices, Dictionary<(string Ticker, DateOnly Session), decimal> closes)
    {
        double? benchmark = pick.Result is { } made && pick.Edge is { } over ? made - over : null;
        var figures = new VerdictPick(setup.Ticker, setup.Session, null, null, pick.Result, benchmark, pick.Edge, null, null, null);

        if (!pick.Filled || pick.Result is not { } result)
        {
            return figures with { NoTrade = worked.Words };
        }

        if (Placed(setup, calendar, names, prices.Series) is not { } found)
        {
            return figures with { NoTrade = NotReadAgain };
        }

        var (name, bar) = found;
        var one = prices.Series[name];
        var (opens, highs, lows, shut) = prices.Of(name);

        if (FillOf(worked, opens, lows, shut, bar) is not { } fill || fill.Price != worked.Fill)
        {
            return figures with { NoTrade = NotReadAgain };
        }

        var factor = setup.Entry > 0 ? shut[bar] / setup.Entry : 1;
        var risk = shut[bar] - (setup.Stop * factor);
        var ended = Math.Min(fill.Bar + pick.Sessions, one.Bars.Length - 1);
        var typical = one.Atr[bar];
        var dip = setup.Family == Core.Families.DipRule.Name;
        double? target = dip ? null : setup.Target * factor;
        double? trail = dip ? null : setup.Trail * factor;
        var order = PlanTrades.Place(plan, setup.Family, one, bar, setup.Stop * factor, target, trail, setup.Cap);

        Hold(closes, one, fill.Bar, ended);

        return figures with
        {
            Place = typical > 0 && risk > 0
                ? new VerdictPlace(Array.BinarySearch(calendar, setup.Session), risk / typical, target is { } aim ? (aim - shut[bar]) / risk : null, trail is { } held ? held / typical : null, setup.Cap, plan)
                : null,
            Day = order is not null && worked.Stop is { } placed
                ? DayOf(order, levels, one, bar, (opens, highs, lows, shut), (fill.Bar, fill.Price, placed, fill.Bar + pick.Sessions), risk, result, benchmark)
                : null,
            Bought = one.Bars[fill.Bar].Session,
            Sold = one.Bars[ended].Session,
            Buy = Price(fill.Price),
            Stop = Price(fill.Price - risk),
            Sale = Price(fill.Price + (result * risk)),
        };
    }

    // Where a setup walked under a plan filled, read again from its stock's prices.
    static WaitFill? FillOf(PlanPointTest.Worked worked, double[] opens, double[] lows, double[] shut, int bar) =>
        worked.Combination.Entry == PlanPoints.FirstPullback
            ? PlanPoints.PullbackFillOf(shut, opens, bar, worked.Combination.Window)
            : PlanPoints.FillOf(opens, lows, bar, worked.Level, worked.Combination.Window);

    // The sessions the picks given were bought on under each of the plans, walked by the test's own walker: none for a plan that
    // bought nothing or whose buy the accounts refuse, a trade still open bought as one sold is; and nothing for a pick no walk of
    // its stock reads.
    public static IReadOnlyList<IReadOnlyList<DateOnly?>?> BoughtOn((PlanPointTest.Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar) walk, IReadOnlyList<PlanPointTest.FlaggedSetup?> setups, IReadOnlyList<PlanCombination> plans, CancellationToken cancellation)
    {
        DateOnly[] calendar = [.. walk.Calendar];
        var series = walk.Walker.Stocks;
        var names = NamesOf(series);
        var bought = new IReadOnlyList<DateOnly?>?[setups.Count];

        DateOnly? On(PlanPointTest.Worked worked, SweepSeries one, int bar)
        {
            if (worked.Fill is null || worked.Pick is { Filled: false })
            {
                return null;
            }

            double[] opens = [.. one.Bars.Select(held => Statistic.FromPrice(held.Open))];
            double[] lows = [.. one.Bars.Select(held => Statistic.FromPrice(held.Low))];
            double[] shut = [.. one.Bars.Select(held => Statistic.FromPrice(held.Close))];

            return FillOf(worked, opens, lows, shut, bar) is { } fill ? one.Bars[fill.Bar].Session : null;
        }

        Parallel.For(0, setups.Count, new ParallelOptions { CancellationToken = cancellation }, at =>
        {
            if (setups[at] is { } setup && Placed(setup, calendar, names, series) is { } found && walk.Walker.WorkedUnder(setup, plans) is { Count: > 0 } worked)
            {
                bought[at] = [.. worked.Select(one => On(one, series[found.Name], found.Bar))];
            }
        });

        return bought;
    }

    // Where each stock stands in the walker's series, by its symbol, one that two companies have held at each of them.
    static Dictionary<string, List<int>> NamesOf(IReadOnlyList<SweepSeries> series)
    {
        var names = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        for (var name = 0; name < series.Count; name++)
        {
            (names.TryGetValue(series[name].Name.Ticker, out var list) ? list : names[series[name].Name.Ticker] = []).Add(name);
        }

        return names;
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

    // What the per-rule test walks an index's rules with over the long history, read once for every live rule of the index as
    // the monthly run's long test reads it, the index's live rules alone standing; and its families' walks, each left until it
    // is called.
    public sealed record LongRead(LoopRead Read, RuleTestInputs Inputs, IReadOnlyList<(string Family, Func<IReadOnlyList<RuleUnderTest>> Walk)> Parts, SweepHistory StandingHistory, LongHistoryReader LongHistory, DateOnly Through);

    // The long read of an index, none where the store holds no member of it or its history ends before the first test year.
    public static async Task<LongRead?> LongReadAsync(IClock clock, string databaseFile, string dataRoot, string index, IReadOnlyList<RegisterRow> live, TextWriter output, CancellationToken cancellation)
    {
        var history = new SweepHistory(databaseFile);
        var through = await history.NewestSessionAsync(cancellation);
        var longHistory = new LongHistoryReader(databaseFile);
        var inputs = await longHistory.ReadAsync(index, through, output.WriteLine, cancellation);

        if (inputs.Names.Count == 0)
        {
            return null;
        }

        var read = await WalkForwardTester.WithFundAsync(await WalkForwardTester.ReadLongAsync(index, history, through, inputs, cancellation), longHistory, through, cancellation);

        (read, _) = await WalkForwardTester.WithIncomeAsync(read, longHistory, cancellation);

        if (read.Folds.Count == 0)
        {
            return null;
        }

        var market = await longHistory.SeriesOfAsync([PlanPointTest.Market, "VIX"], through, cancellation);
        (string, Core.Filter.FilterSettings, LargePullback)? filter = null;
        IdeaReplay? pullbacks = null;

        if (index == WalkForwardTester.LargeIndex && await WalkForwardTester.OpenVersionAsync(databaseFile, cancellation) is { } open)
        {
            var (replay, candidates) = WalkForwardTester.PullbackCandidates(read, market, output.WriteLine);

            filter = (open.Version, open.Settings, new LargePullback(replay.Series, candidates));
            pullbacks = replay;
        }

        var tester = new WalkForwardTester(clock, databaseFile, dataRoot, output);
        var (ruleInputs, _) = await tester.RuleInputsAsync(index, read, history, longHistory, through, inputs, market, filter, pullbacks, live, cancellation);

        return new LongRead(read, ruleInputs, RuleTests.Parts(ruleInputs), history, longHistory, through);
    }

    // The heavyweights' lay a live book is walked over, as the books' own long test lays it: the index's own members alone.
    public static async Task<HeavyweightLay> BookLayAsync(LongRead over, TextWriter output, CancellationToken cancellation) =>
        over.Read.Index == WalkForwardTester.LargeIndex && over.Inputs.Lay is { } lay
            ? lay
            : await HeavyweightLay.ReadLongAsync(over.Read, over.StandingHistory, over.LongHistory, over.Through, output.WriteLine, cancellation);

    // The half to 2018 of a price family: its live rule walked by the per-rule test over the long history as the monthly run's
    // long test walks it, with none of the walks beside it, each trade it kept in a test year from its family's first to 2018;
    // the record box's figure over the same, a result past 20 risks either way none. A walk that keeps each trade's night and
    // result but not the session it sold on is not walked as an account, its figure kept.
    public static VerdictHalf LongHalf(LongRead over, string family, Action<string> progress) =>
        LongHalf(
            over.Read,
            over.Read.Index == WalkForwardTester.LargeIndex && family == Core.Families.SetupFamilies.Pullback
                ? [.. RuleTests.LargePullbacks(over.Inputs, beside: false)]
                : over.Parts.FirstOrDefault(part => part.Family == family).Walk?.Invoke() ?? [],
            over.Inputs.Standing,
            over.Inputs.Approved,
            family,
            progress);

    // The same over the family's rules as the long test walked them.
    public static VerdictHalf LongHalf(LoopRead read, IReadOnlyList<RuleUnderTest> walk, IReadOnlyList<RegisterRow> standing, IReadOnlyDictionary<string, LoopChange> approved, string family, Action<string> progress)
    {
        var index = read.Index;
        var live = walk.FirstOrDefault(rule => rule.Standing == RuleTests.Live);

        if (live is null || standing.FirstOrDefault(row => row.Candidate == live.Rule) is not { } row)
        {
            return VerdictHalf.Unwalked(VerdictHalf.Long, "no live rule of the family stands on the index");
        }

        if (live.Why is { } why || live.Trades is null)
        {
            return VerdictHalf.Unwalked(VerdictHalf.Long, live.Why ?? "the long test's walk of it hands no trade");
        }

        var first = LongTest.FirstTestYear(family, index);
        LoopFold[] folds = [.. read.Folds.Where(fold => fold.Year >= first)];
        bool Counts(DateOnly listed) => listed <= LongLedger.Through && folds.Any(fold => LoopFolds.Tests(fold, listed));
        var half = Walked(read, RuleTests.Counted(live), live, row, approved, VerdictHalf.Long, Counts, [.. read.Calendar.Where(session => session.Year >= first && session <= LongLedger.Through)], outlying: true);

        progress(FormattableString.Invariant($"{VerdictWait.Verb}: {half.Picks.Count} trade(s) of the long test's {family} on {index} from {first} to {LongLedger.Through.Year}, {half.Counted} with a result"));

        return half;
    }

    public const string NoSaleSession = "its long test's walk keeps each trade's night and result but not the session it sold on, so its trades cannot be walked as an account; the record box's figure is kept";

    // A rule of the per-rule test walked over the standing history's test years as the per-rule test counts it: each trade
    // with a result in a test year, from the year it is judged from where it reads a release reading, none set apart for its
    // size, so its count is its verdict's units.
    public static VerdictHalf StandingHalf(LoopRead read, RuleUnderTest rule, RegisterRow row, IReadOnlyDictionary<string, LoopChange> approved, int? judgedFrom)
    {
        if (rule.Why is { } why || rule.Trades is null)
        {
            return VerdictHalf.Unwalked(VerdictHalf.Recent, rule.Why ?? "the per-rule test's walk of it hands no trade");
        }

        bool Counts(DateOnly listed) => (judgedFrom is not { } year || listed.Year >= year) && read.Folds.Any(fold => LoopFolds.Tests(fold, listed));
        var from = read.Folds.Count == 0 ? DateOnly.MaxValue : new DateOnly(Math.Max(read.Folds.Min(fold => fold.Year), judgedFrom ?? int.MinValue), 1, 1);

        return Walked(read, rule, rule, row, approved, VerdictHalf.Recent, Counts, [.. read.Calendar.Where(session => session >= from)], outlying: false);
    }

    // A rule's trades in the sessions counted, each read again as its walk read it, its units its counted trades' results less
    // their benchmark; a walk keeping no session a trade sold on keeps its figure unwalked.
    static VerdictHalf Walked(
        LoopRead read,
        RuleUnderTest counted,
        RuleUnderTest rule,
        RegisterRow row,
        IReadOnlyDictionary<string, LoopChange> approved,
        string half,
        Func<DateOnly, bool> counts,
        IReadOnlyList<DateOnly> sessions,
        bool outlying)
    {
        var family = rule.Family;
        (DateOnly Listed, double? Edge)[] units = [.. counted.Trades!.Where(unit => unit.Edge is not null && counts(read.Calendar[unit.Entry])).Select(unit => (read.Calendar[unit.Entry], unit.Edge))];
        double?[] edges = [.. units.Select(unit => unit.Edge)];

        if (rule.Trades is not RuleTests.WalkedUnits walked)
        {
            return VerdictHalf.Unwalked(half, NoSaleSession) with { Edge = MeanEdge(edges), Counted = edges.Length, Units = units };
        }

        var parameters = CandidateEvaluator.Read(row.Parameters);
        var plan = CandidateEvaluators.Find(row.Evaluator) is DipCandidate
            ? DipCandidate.HooksOf(parameters).Plan
            : RuleHooks.Of(RuleTests.OwnHooksOn(approved.GetValueOrDefault(family), parameters)?.Hooks ?? LoopChange.NoHooks).Plan;
        var prices = new Prices(read.Series);
        var closes = new Dictionary<(string Ticker, DateOnly Session), decimal>();
        var picks = new List<VerdictPick>();
        var levels = LevelsOf(plan ?? Traded);
        var leftOut = 0;

        foreach (var trade in walked.Walked)
        {
            var listed = read.Calendar[trade.Entry];

            if (counts(listed))
            {
                picks.Add(LongPick(read, trade, listed, plan, levels, family, prices, closes, outlying));
                leftOut += trade.LeftOut ? 1 : 0;
            }
        }

        return new VerdictHalf(half, picks, MeanEdge(edges), edges.Length, sessions, closes)
        {
            Units = units,
            Days = DaysOver(levels, [.. picks.Where(pick => pick.Edge is not null).Select(pick => (pick.Edge, pick.Day))], asNothing: false, leftOut),
            Stops = market => StopsOver([.. picks.Where(pick => pick.Edge is not null).Select(pick => (pick.Edge, pick.Day?.Stops))], asNothing: false, leftOut, sessions, market),
        };
    }

    // A live book's two halves, its holdings walked at the exit it trades as its record box reads it: from 2019, its holdings
    // bought from then and the record box's points a month from the year it is judged from; and to 2018, where its family's
    // first test year on the index comes before 2019 and its long history has been rebuilt, its holdings bought from that year
    // to 2018 and its points a month over the same years. A holding is bought at its first session's close and sold at the
    // close its result was read at, its result after costs a share of its buy; one still held at the history's end is held.
    public static (VerdictHalf Recent, VerdictHalf Long) BookHalves(
        LoopRead read,
        string family,
        HeavyweightTape tape,
        (IReadOnlyList<HeavyweightTrade> Costed, IReadOnlyList<(int Opens, double? Edge)> Months) book,
        int holdings,
        bool rebuilt,
        Action<string> progress,
        (LiveBookWalk Walk, BookExit Exit)? again = null)
    {
        var index = read.Index;
        var first = LongTest.FirstTestYear(family, index);
        var judged = RuleTests.BookSplit(family, index).From;
        var standing = LongLedger.StandingFrom;

        VerdictHalf Half(string half, DateOnly from, DateOnly to, int judgedFrom, int judgedThrough)
        {
            var months = WalkForwardTester.BookRecordMonths(read, book.Months, judgedFrom, judgedThrough);
            var record = WalkForwardTester.BookRecord(months);
            var closes = new Dictionary<(string Ticker, DateOnly Session), decimal>();
            VerdictPick[] picks = [.. book.Costed.Where(trade => tape.Calendar[trade.Entry] >= from && tape.Calendar[trade.Entry] <= to).Select(trade => BookPick(tape, trade, holdings, closes))];

            progress(FormattableString.Invariant($"{VerdictWait.Verb}: {picks.Length} holding(s) of the {family} book on {index} from {from.Year}, its record over {record.Months} month(s)"));

            return new VerdictHalf(half, picks, record.Points, record.Months, [.. tape.Calendar.Where(session => session >= from && session <= to)], closes)
            {
                Units = [.. months.Select(month => (read.Calendar[month.Opens], month.Edge * 100))],
            };
        }

        var recent = Half(VerdictHalf.Recent, standing, tape.Calendar[^1], judged, int.MaxValue);
        var longHalf = first >= standing.Year
            ? VerdictHalf.Unwalked(VerdictHalf.Long, FormattableString.Invariant($"its history holds no year before {standing.Year}: its own test over the long history judges it from {first}"))
            : !rebuilt
                ? VerdictHalf.Unwalked(VerdictHalf.Long, Rebuilding)
                : Half(VerdictHalf.Long, new DateOnly(first, 1, 1), LongLedger.Through, first, LongLedger.Through.Year);

        if (again is { } asked)
        {
            (int, int)[] spans = [(judged, int.MaxValue), (first, LongLedger.Through.Year)];
            var days = BookDays(read, tape, asked.Walk, asked.Exit, book.Months, spans);
            IReadOnlyList<StopHalfTest>? stops = null;

            // Both halves are read off one walk of the book at each setting, made when the first of them is asked for.
            StopHalfTest Stops(int at, StopMarket market) => (stops ??= BookStopsOver(read, tape, asked.Walk, asked.Exit, market, spans))[at];

            recent = recent with { Days = days[0], Stops = market => Stops(0, market) };
            longHalf = longHalf.Why is null ? longHalf with { Days = days[1], Stops = market => Stops(1, market) } : longHalf;
        }

        return (recent, longHalf);
    }

    public const string Rebuilding = "being rebuilt: no build of the long ledger since the long history's reader was corrected has been followed by a long test";

    // A book's holding as the account holds it: bought at the close of its first session and sold at the close its result was
    // read at, its sale its buy moved by its result; none sold where it is still held, and no trade where it ended with no result.
    static VerdictPick BookPick(HeavyweightTape tape, HeavyweightTrade trade, int holdings, Dictionary<(string Ticker, DateOnly Session), decimal> closes)
    {
        var ticker = tape.Tickers[trade.Name];
        var listed = tape.Calendar[trade.Entry];
        var bought = tape.Close[trade.Name][trade.Entry];
        DateOnly? sold = trade.End is { } end ? tape.Calendar[end] : null;
        var figures = new VerdictPick(ticker, listed, listed, sold, trade.Result, trade.Cut, trade.Edge, Price(bought), null, null, BookHoldings: holdings);

        if (figures.Buy is null || bought <= 0)
        {
            return figures with { Buy = null, NoTrade = NotReadAgain };
        }

        if (trade.End is not null && trade.Result is not { })
        {
            return figures with { NoTrade = "no result: its stock held no close to read it at" };
        }

        for (var session = trade.Entry; session <= (trade.End ?? tape.Calendar.Length - 1) && session < tape.Calendar.Length; session++)
        {
            if (Price(tape.Close[trade.Name][session]) is { } close && close > 0m)
            {
                closes.TryAdd((ticker, tape.Calendar[session]), close);
            }
        }

        return trade.Result is { } result ? figures with { Sale = Price(bought * (1 + result)) } : figures;
    }

    // A trade of the long walk: its figures as the walk worked them, a result past 20 risks either way none; its fill read
    // again as the walk read it, under the plan the rule stands at where it stands at one and at the next open otherwise; its
    // sale the session its walk ended on; and the risk its result is in, its listing's close less its stop.
    static VerdictPick LongPick(LoopRead read, ExitProcedures.Walked trade, DateOnly listed, PlanCombination? plan, IReadOnlyList<double?> levels, string family, Prices prices, Dictionary<(string Ticker, DateOnly Session), decimal> closes, bool setsApart = true)
    {
        var listing = trade.Trade.Listing;
        var one = read.Series[listing.Name];
        var outlying = setsApart && LongLedger.Outlying(trade.Edge);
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

        var (opens, highs, lows, shut) = prices.Of(listing.Name);
        (int Bar, double Price, int Ended)? held = null;
        double? placed = null;
        double? target = listing.Trails || double.IsNaN(listing.Target) ? null : listing.Target;
        var order = PlanTrades.Place(plan ?? Traded, family, one, listing.Bar, listing.Stop, target, listing.Trails ? listing.Trail : null, listing.Cap)
            ?? PlanTrades.Unplaced(plan ?? Traded, listing.Stop, listing.Cap);

        if (plan is not null)
        {
            var state = PlanHook.Walk(order, opens, lows, shut, listing.Bar, order.RsiAbove is null ? default : PlanPoints.RsiOf(shut));

            if (state is { FillBar: { } bar, Fill: { } price, Outcome: { } outcome } && listing.Session + bar - listing.Bar + outcome.Sessions == exit)
            {
                (held, placed) = ((bar, price, bar + outcome.Sessions), state.Stop);
            }
        }
        else if (OpenFills.OpenAfter(one, listing.Bar) is { } price && IndexNightRead.BarOf(one, exit) is >= 0 and var ended)
        {
            (held, placed) = ((listing.Bar + 1, price, ended), listing.Stop);
        }

        if (held is not { } kept || kept.Ended < kept.Bar || kept.Ended >= one.Bars.Length)
        {
            return figures with { NoTrade = NotReadAgain };
        }

        var (bought, fill, sold) = kept;
        var risk = listing.Entry - listing.Stop;
        var typical = one.Atr[listing.Bar];

        Hold(closes, one, bought, sold);

        return figures with
        {
            Place = typical > 0 && risk > 0
                ? new VerdictPlace(listing.Session, risk / typical, listing.Trails || !double.IsFinite(listing.Target) ? null : (listing.Target - listing.Entry) / risk, listing.Trails ? listing.Trail / typical : null, listing.Cap, plan ?? Traded)
                : null,
            Day = placed is { } stop ? DayOf(order, levels, one, listing.Bar, (opens, highs, lows, shut), (bought, fill, stop, sold), risk, result, benchmark) : null,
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

    // The setups of the picks given, each a stock and the night that listed it, passed by the rule or not; none for a pick the
    // ledger holds no setup of.
    const string SetupOf = @"
        SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value
        FROM setup WHERE index_code = $index AND family = $family AND ticker = $ticker AND session_date = $session;";

    public static async Task<IReadOnlyDictionary<(string Ticker, DateOnly Listed), PlanPointTest.FlaggedSetup>> SetupsOfAsync(string databaseFile, string index, string family, IEnumerable<(string Ticker, DateOnly Listed)> picks, CancellationToken cancellation)
    {
        var held = new Dictionary<(string Ticker, DateOnly Listed), PlanPointTest.FlaggedSetup>();

        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        foreach (var pick in picks.Distinct())
        {
            await using var command = connection.CreateCommand();

            command.CommandText = SetupOf;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);
            command.Parameters.AddWithValue("$ticker", pick.Ticker);
            command.Parameters.AddWithValue("$session", pick.Listed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            if (await ReadAsync(command, cancellation) is [var setup])
            {
                held[pick] = setup;
            }
        }

        return held;
    }

    static async Task<List<PlanPointTest.FlaggedSetup>> SetupsAsync(SqliteConnection connection, string index, string family, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = Setups;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$family", family);
        command.Parameters.AddWithValue("$standing", LongLedger.StandingFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await ReadAsync(command, cancellation);
    }

    static async Task<List<PlanPointTest.FlaggedSetup>> ReadAsync(SqliteCommand command, CancellationToken cancellation)
    {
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

    // Each stock's opens, highs, lows and closes, read once.
    sealed class Prices(IReadOnlyList<SweepSeries> series)
    {
        readonly Dictionary<int, (double[] Opens, double[] Highs, double[] Lows, double[] Closes)> read = [];

        public IReadOnlyList<SweepSeries> Series => series;

        public (double[] Opens, double[] Highs, double[] Lows, double[] Closes) Of(int name)
        {
            if (!read.TryGetValue(name, out var held))
            {
                var bars = series[name].Bars;

                held = ([.. bars.Select(bar => Statistic.FromPrice(bar.Open))], [.. bars.Select(bar => Statistic.FromPrice(bar.High))], [.. bars.Select(bar => Statistic.FromPrice(bar.Low))], [.. bars.Select(bar => Statistic.FromPrice(bar.Close))]);
                read[name] = held;
            }

            return held;
        }
    }
}
