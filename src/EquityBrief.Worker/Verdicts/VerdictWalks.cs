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
// gives none; and the prices the account walks it at, its buy, the stop its order places under that buy, which its shares are
// sized by, and its sale the buy moved by its result in its rule's own risk, its costs inside it. Why it is no trade of the
// account where it is none. A book's holding is bought and sold as its order and its book's exit do, its result a share of
// its buy and its benchmark its book's, with no stop its size reads: the account sizes it as a book its size holds, and one
// still held at the history's end has no sale.
// see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock
// see: A long test and its account from 2019 trade as the live orders do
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

    // What every member of the index made over the days a sector heavyweight was held, whose benchmark is its own sector's largest;
    // none for any other pick, whose benchmark is the index's other stocks already.
    public double? EveryMember { get; init; }

    // The parts of it sold while the rest was held, each cash in its account from the session it sold on.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public IReadOnlyList<PartSale> Parts { get; init; } = [];

    // Whether it was bought at its stock's own open, and not at its order's price later in the session.
    public bool AtTheOpen { get; init; }

    // Whether it sold at its take-profit or sold a part of itself there; none while it is held and for a plan that names no price
    // to take profit at.
    public bool? AtItsTarget { get; init; }

    // Whether its lead lies past 20 risks either way, so its half's averages count it as none; its account bought and sold it all
    // the same.
    // see: A past trade still held or cut short or past 20 times its risk stands in its account, and none of the three is in an average
    public bool Outlying { get; init; }

    // What its strategy ranks its picks by, the higher first and then the second, each none where the strategy reads none; its
    // stock's rise over the six months to the close before the session it was bought on, none where its stock holds no price that
    // far back; and the dollars a share its result and its lead are counted in, none for a book's holding, whose are a share of its
    // buy.
    // see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
    public double? Order { get; init; }

    public double? ThenBy { get; init; }

    public double? Rise { get; init; }

    public double? Risk { get; init; }

    // What its first take-profit would gain over what its stop would lose at the price it paid, none where it names either nowhere;
    // for one bought at an open, how many typical daily moves that open stood under the price it was ordered at, none where it opened
    // at or over it; and for a monthly strategy's holding, the same holding bought from a night whole weeks after its own.
    // see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
    public double? Reward { get; init; }

    public double? Under { get; init; }

    public Func<int, VerdictPick>? WeeksLater { get; init; }

    // For a book's holding, the session whose close decided its sale, and whether its book sells at the next open after that close.
    // see: Fundamentals sells at the next open after the close that decides it
    public DateOnly? Decided { get; init; }

    public bool AtTheNextOpen { get; init; }

    // The trade the account walks, its costs inside its sale, still held where it holds none; none for a pick that is no trade of it.
    public PaperTrade? Trade(int place) =>
        NoTrade is not null || Bought is not { } bought || Buy is not { } buy ? null
        : BookHoldings is { } holdings ? new PaperTrade(Ticker, bought, buy, null, Sold, Sale, 0m, place, BookHoldings: holdings, Listed: Listed, FiredOn: Decided) { Parts = Charged, AtTheNextOpen = AtTheNextOpen }
        : Stop is { } stop && Sold is not null == Sale is not null ? new PaperTrade(Ticker, bought, buy, stop, Sold, Sale, 0m, place, Listed: Listed) { Parts = Charged }
        : null;

    // Its parts as its account counts them. Its round trip stands in its sale, so what its parts leave bears it, and where they
    // sold every share the last of them does.
    public IReadOnlyList<PartSale> Charged =>
        Sale is not { } sale || Parts is not [.., { Sold: >= 1m } last] ? Parts
        : [.. Parts.Take(Parts.Count - 1), last with { Price = last.Price - ((PartSales.Blended(Parts, 0m) - sale) / (last.Sold - (Parts.Count > 1 ? Parts[^2].Sold : 0m))) }];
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
    // The long test's years to 2018, its years from 2019, and the rule's account as Accounts walks it.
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

// A rule's picks from the one walk of its live rule that the per-rule test makes over the long history, each half read off it: to
// 2018 from its family's first test year and from 2019 to the newest session, each pick bought and sold under the plan the
// rule's live registration states. Each half's mean result less benchmark is over every trade with a result in the test years, a
// result past 20 risks either way counted as none. It reads the store and writes nothing.
// see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock
// see: A long test and its account from 2019 trade as the live orders do
public static partial class VerdictWalks
{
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
        read = await WalkForwardTester.WithSizesAsync(read, longHistory, through, cancellation);

        if (read.Folds.Count == 0)
        {
            return null;
        }

        var market = await longHistory.SeriesOfAsync([PlanPointTest.Market, "VIX"], through, cancellation);
        (string, Core.Filter.FilterSettings, LargePullback)? filter = null;
        IdeaReplay? pullbacks = null;

        if (index == WalkForwardTester.LargeIndex && live.Any(row => CandidateEvaluators.Find(row.Evaluator) is SwingFilterRule)
            && await WalkForwardTester.OpenVersionAsync(databaseFile, cancellation) is { } open)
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

    // A price family's rules walked by the per-rule test over the long history as the monthly run's long test walks them, with
    // none of the walks beside them.
    public static IReadOnlyList<RuleUnderTest> WalkOf(LongRead over, string family) =>
        over.Read.Index == WalkForwardTester.LargeIndex && family == Core.Families.SetupFamilies.Pullback
            ? [.. RuleTests.LargePullbacks(over.Inputs, beside: false)]
            : over.Parts.FirstOrDefault(part => part.Family == family).Walk?.Invoke() ?? [];

    // The halves asked for of a price family, off one walk of its live rule over the long history, which reaches the newest
    // session: its own list of five a night with one order a stock, bought and sold under the plan its orders trade, to 2018 and
    // from 2019 alike.
    // see: A long test and its account from 2019 trade as the live orders do
    public static IReadOnlyDictionary<string, VerdictHalf> PriceHalves(LongRead over, string family, IReadOnlyCollection<string> halves, Action<string> progress)
    {
        var walk = WalkOf(over, family);

        return halves.ToDictionary(half => half, half => HalfOf(half, over.Read, walk, over.Inputs.Standing, over.Inputs.Approved, family, progress), StringComparer.Ordinal);
    }

    // One half off the family's rules as the long test walked them: each trade of the live rule in a test year, to 2018 from the
    // family's first or from the standing ledger's first year on, a result past 20 risks either way in the account and out of the
    // mean. A walk that keeps each trade's night and result but not the session it sold on is not walked as an account, its
    // figure kept.
    public static VerdictHalf HalfOf(string which, LoopRead read, IReadOnlyList<RuleUnderTest> walk, IReadOnlyList<RegisterRow> standing, IReadOnlyDictionary<string, LoopChange> approved, string family, Action<string> progress)
    {
        var index = read.Index;
        var live = walk.FirstOrDefault(rule => rule.Standing == RuleTests.Live);

        if (live is null || standing.FirstOrDefault(row => row.Candidate == live.Rule) is not { } row)
        {
            return VerdictHalf.Unwalked(which, "no live rule of the family stands on the index");
        }

        if (live.Why is { } why || live.Trades is null)
        {
            return VerdictHalf.Unwalked(which, live.Why ?? "the long test's walk of it hands no trade");
        }

        var recent = which == VerdictHalf.Recent;
        var first = LongTest.FirstTestYear(family, index);
        var from = recent ? LongLedger.StandingFrom : new DateOnly(first, 1, 1);
        var to = recent ? DateOnly.MaxValue : LongLedger.Through;
        LoopFold[] folds = [.. read.Folds.Where(fold => fold.Year >= first)];
        bool Counts(DateOnly listed) => listed >= from && listed <= to && folds.Any(fold => LoopFolds.Tests(fold, listed));
        var half = Walked(read, RuleTests.Counted(live), live, row, approved, which, Counts, [.. read.Calendar.Where(session => session >= from && session <= to)], outlying: true);

        progress(recent
            ? FormattableString.Invariant($"{VerdictWait.Verb}: {half.Picks.Count} trade(s) of the long test's {family} on {index} from {from.Year}, {half.Counted} with a result")
            : FormattableString.Invariant($"{VerdictWait.Verb}: {half.Picks.Count} trade(s) of the long test's {family} on {index} from {first} to {LongLedger.Through.Year}, {half.Counted} with a result"));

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
            Days = DaysOver(levels, [.. picks.Where(pick => pick.Edge is not null).Select(pick => (pick.Edge, pick.Day))], leftOut),
            Stops = market => StopsOver([.. picks.Where(pick => pick.Edge is not null).Select(pick => (pick.Edge, pick.Day?.Stops))], leftOut, sessions, market),
        };
    }

    // A live book's two halves, its holdings walked at the exit it trades as its record box reads it: from 2019, its holdings
    // bought from then and the record box's points a month from the year it is judged from; and to 2018, where its family's
    // first test year on the index comes before 2019 and its long history has been rebuilt, its holdings bought from that year
    // to 2018 and its points a month over the same years. A holding is bought and sold as the account holds it from its own
    // order, its result after costs a share of what it paid; one still held at the history's end is held.
    // see: A long test and its account from 2019 trade as the live orders do
    public static (VerdictHalf Recent, VerdictHalf Long) BookHalves(
        LoopRead read,
        string family,
        HeavyweightTape tape,
        (IReadOnlyList<HeavyweightTrade> Costed, IReadOnlyList<(int Opens, double? Edge)> Months, Func<IReadOnlyList<BookFill>>? Fills) book,
        int holdings,
        bool rebuilt,
        Action<string> progress,
        (LiveBookWalk Walk, BookExit Exit)? again = null,
        Func<HeavyweightTrade, (double? Order, double? ThenBy)>? ranks = null)
    {
        var index = read.Index;
        var first = LongTest.FirstTestYear(family, index);
        var judged = RuleTests.BookSplit(family, index).From;
        var standing = LongLedger.StandingFrom;
        var fills = book.Fills?.Invoke() ?? throw new InvalidOperationException($"the {family} book on {index} was walked with no order of its account");

        VerdictHalf Half(string half, DateOnly from, DateOnly to, int judgedFrom, int judgedThrough)
        {
            var months = WalkForwardTester.BookRecordMonths(read, book.Months, judgedFrom, judgedThrough);
            var record = WalkForwardTester.BookRecord(months);
            var closes = new Dictionary<(string Ticker, DateOnly Session), decimal>();
            VerdictPick[] picks = [.. book.Costed.Zip(fills).Where(one => tape.Calendar[one.First.Entry] >= from && tape.Calendar[one.First.Entry] <= to).Select(one => BookPick(family, tape, one.First, one.Second, holdings, closes, ranks?.Invoke(one.First)))];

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

    // Why an order of a book's is no trade of its account while it still waits at the history's end.
    public const string StillWaits = "its order still waits where the history ends";

    // A book's holding as its account holds it: bought on the session and at the price its order filled at and sold at the close
    // its exit or its book sold it at, or at the next open where its book sells there, a half sold first; its sale its buy moved by its result, none where it
    // is still held, and no trade where its order bought nothing. Its closes are its stock's own, the last one standing over a
    // session it holds no bar for. Its result, benchmark and lead are its book's record's.
    public static VerdictPick BookPick(string family, HeavyweightTape tape, HeavyweightTrade trade, BookFill fill, int holdings, Dictionary<(string Ticker, DateOnly Session), decimal> closes, (double? Order, double? ThenBy)? rank = null)
    {
        var ticker = tape.Tickers[trade.Name];
        var figures = new VerdictPick(ticker, tape.Calendar[Math.Min(fill.Night, tape.Calendar.Length - 1)], null, null, trade.Result, trade.Cut, trade.Edge, null, null, null, BookHoldings: holdings)
        {
            EveryMember = trade.EveryMember,
            Order = rank?.Order,
            ThenBy = rank?.ThenBy,

            // A part bought later is its own order: its result, and its lead over its benchmark, are of its own days.
            WeeksLater = fill.WeeksLater is not { } later ? null
                : weeks => later(weeks) is var part && BookPick(family, tape, trade, part, holdings, closes, rank) is var own
                    ? own with { WeeksLater = null, Result = part.Result, Benchmark = part.Cut, Edge = part.Result - part.Cut, EveryMember = null }
                    : own,
        };

        if (fill.Bought is not { } bought || Price(bought.Price) is not { } buy)
        {
            return figures with { NoTrade = fill.NotBought ?? StillWaits };
        }

        var series = tape.Series![trade.Name].Value;
        var bar = Array.BinarySearch(series.SessionAt, bought.Session);
        var atTheOpen = bar >= 0 && Statistic.FromPrice(series.Bars[bar].Open) == bought.Price;
        var last = fill.Sold?.Session ?? tape.Calendar.Length - 1;
        var rise = RiseTo(series, bar);

        for (var session = bought.Session; session <= last; session++)
        {
            while (bar + 1 < series.Bars.Length && series.SessionAt[bar + 1] <= session)
            {
                bar++;
            }

            closes.TryAdd((ticker, tape.Calendar[session]), series.Bars[bar].Close);
        }

        return figures with
        {
            Bought = tape.Calendar[bought.Session],
            Buy = buy,
            Rise = rise,
            AtTheOpen = atTheOpen,
            Sold = fill.Sold is { } sold ? tape.Calendar[sold.Session] : null,
            Decided = fill.Decided is { } decided ? tape.Calendar[decided] : null,
            AtTheNextOpen = !HowItSells.AtThatClose(family),
            Sale = fill.Result is { } made ? Price(bought.Price * (1 + made)) : null,
            AtItsTarget = fill.Sold is null ? null : fill.Half is not null || fill.Reason == TakeProfit.TookProfit,
            Reward = fill.Reward,
            Under = fill.Under,
            Parts = fill.Half is { } half && Price(half.Price) is { } at ? [new PartSale(tape.Calendar[half.Session], at, 0.5m, true)] : [],
        };
    }

    // A trade of the walk: its figures as the walk worked them, a lead past 20 risks either way none where such are set apart; its
    // fill read again as the walk read it, under the plan the rule stands at where it stands at one and at the next open otherwise;
    // its sale the session its walk ended on; and the risk its result is in, its listing's close less its stop. One the walk gives
    // no result for is no trade where the walk says why, and otherwise what it stands at where the history ends.
    static VerdictPick LongPick(LoopRead read, ExitProcedures.Walked trade, DateOnly listed, PlanCombination? plan, IReadOnlyList<double?> levels, string family, Prices prices, Dictionary<(string Ticker, DateOnly Session), decimal> closes, bool setsApart = true)
    {
        var listing = trade.Trade.Listing;
        var one = read.Series[listing.Name];
        var outlying = setsApart && LongLedger.Outlying(trade.Edge);
        double? benchmark = double.IsNaN(trade.Trade.Benchmark) ? null : trade.Trade.Benchmark;
        var figures = new VerdictPick(one.Name.Ticker, listed, null, null, trade.Trade.Result, benchmark, outlying ? null : trade.Edge, null, null, null)
        {
            Outlying = outlying,
            Order = Ranked(listing.Order),
            ThenBy = Ranked(listing.ThenBy),
            Risk = listing.Entry - listing.Stop,
        };
        var (opens, highs, lows, shut) = prices.Of(listing.Name);
        (int Bar, double Price, int Ended)? held = null;
        double? placed = null;
        string? ending = null;
        double? target = listing.Trails || double.IsNaN(listing.Target) ? null : listing.Target;
        var order = PlanTrades.Place(plan ?? Traded, family, one, listing.Bar, listing.Stop, target, listing.Trails ? listing.Trail : null, listing.Cap)
            ?? PlanTrades.Unplaced(plan ?? Traded, listing.Stop, listing.Cap);

        if (trade.Trade.Result is not { } result || trade.Exit is not { } exit)
        {
            return trade.End.Length > 0 ? figures with { NoTrade = trade.End } : NotEnded(read, figures, listing, order, plan, prices, closes);
        }

        if (plan is not null)
        {
            var state = PlanHook.Walk(order, opens, lows, shut, listing.Bar, order.RsiAbove is null ? default : PlanPoints.RsiOf(shut));

            if (state is { FillBar: { } bar, Fill: { } price, Outcome: { } outcome } && listing.Session + bar - listing.Bar + outcome.Sessions == exit)
            {
                (held, placed, ending) = ((bar, price, bar + outcome.Sessions), state.Stop, outcome.End);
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

        // The parts its plan sold while it held the rest, read as the live account reads them.
        TradedSession[] traded = [.. one.Bars[bought..(sold + 1)].Select(bar => new TradedSession(bar.Session, Statistic.FromPrice(bar.Open), Statistic.FromPrice(bar.Close)))];
        var parts = plan is not null && Price(fill) is { } paid ? PlanParts.Of(order, one.Bars[bought].Session, paid, one.Bars[sold].Session, traded, one.Bars[sold].Session) : PlanParts.None;

        return figures with
        {
            Parts = parts.Sold,
            Place = typical > 0 && risk > 0
                ? new VerdictPlace(listing.Session, risk / typical, listing.Trails || !double.IsFinite(listing.Target) ? null : (listing.Target - listing.Entry) / risk, listing.Trails ? listing.Trail / typical : null, listing.Cap, plan ?? Traded)
                    { Waits = plan is null ? null : family }
                : null,
            Day = placed is { } stop ? DayOf(order, levels, one, listing.Bar, (opens, highs, lows, shut), (bought, fill, stop, sold), risk, result, benchmark) : null,
            Bought = one.Bars[bought].Session,
            Rise = RiseTo(one, bought),
            AtTheOpen = fill == opens[bought],
            Reward = RewardAt(order, fill),
            Under = UnderAt(order, one, listing.Bar, fill, fill == opens[bought]),
            AtItsTarget = ending is null || target is null && order.TakeProfit is null ? null : ending == PlanPoints.Reached || parts.Sold.Count > 0,
            Sold = one.Bars[sold].Session,
            Buy = Price(fill),
            Stop = placed is { } under ? Price(under) : null,
            Sale = Price(fill + (result * risk)),
        };
    }

    // An order's own reward over its own risk as the plan's own reading works them, from the price it paid.
    public static double? RewardAt(PlanOrder order, double paid) => (order with { Level = paid }).TradedReward(paid);

    // How many typical daily moves an open stood under the price its order stated, its level, or where it names none the night's close.
    public static double? UnderAt(PlanOrder order, SweepSeries one, int pick, double paid, bool atTheOpen) =>
        atTheOpen && one.Atr[pick] > 0 && (order.Level ?? Statistic.FromPrice(one.Bars[pick].Close)) is var stated && paid < stated ? (stated - paid) / one.Atr[pick] : null;

    // A pick its walk gives no result for. Its order still waits where the history ends, or its stock's prices stopped while it
    // waited and it bought nothing; or it was bought and is held still, at each close, or its stock's prices stopped while it was
    // held, so it is sold at the last of them less its round trip and its money is in from the session after.
    // see: A past trade still held or cut short or past 20 times its risk stands in its account, and none of the three is in an average
    static VerdictPick NotEnded(LoopRead read, VerdictPick figures, FamilyListing listing, PlanOrder order, PlanCombination? plan, Prices prices, Dictionary<(string Ticker, DateOnly Session), decimal> closes)
    {
        var one = read.Series[listing.Name];
        var last = one.Bars.Length - 1;
        var stopped = one.SessionAt[last] < read.Calendar.Length - 1;
        var (opens, _, lows, shut) = prices.Of(listing.Name);
        (int Bar, double Price, double Stop)? held = null;

        if (plan is not null)
        {
            var state = PlanHook.Walk(order, opens, lows, shut, listing.Bar, order.RsiAbove is null ? default : PlanPoints.RsiOf(shut));

            held = state is { FillBar: { } bar, Fill: { } fill, Stop: { } under } ? (bar, fill, under) : null;
        }
        else if (OpenFills.OpenAfter(one, listing.Bar) is { } open)
        {
            held = (listing.Bar + 1, open, listing.Stop);
        }

        if (held is not { } kept || Price(kept.Price) is not { } paid)
        {
            return figures with { NoTrade = stopped ? PlanEnd.Unfilled : StillWaits };
        }

        Hold(closes, one, kept.Bar, last);

        TradedSession[] traded = [.. one.Bars[kept.Bar..].Select(bar => new TradedSession(bar.Session, Statistic.FromPrice(bar.Open), Statistic.FromPrice(bar.Close)))];
        var parts = plan is null ? [] : PlanParts.Of(order, one.Bars[kept.Bar].Session, paid, null, traded, one.Bars[last].Session).Sold;
        var still = figures with
        {
            Bought = one.Bars[kept.Bar].Session,
            Rise = RiseTo(one, kept.Bar),
            AtTheOpen = kept.Price == opens[kept.Bar],
            Reward = RewardAt(order, kept.Price),
            Under = UnderAt(order, one, listing.Bar, kept.Price, kept.Price == opens[kept.Bar]),
            Buy = paid,
            Stop = Price(kept.Stop),
            Parts = parts,
        };

        if (!stopped)
        {
            return still;
        }

        var (whole, sold, risk) = (0.0, 0m, listing.Entry - listing.Stop);

        foreach (var part in parts)
        {
            whole += Statistic.FromRatio(part.Sold - sold) * Statistic.FromPrice(part.Price);
            sold = part.Sold;
        }

        whole += Statistic.FromRatio(1m - sold) * shut[last];

        var made = (whole - kept.Price) / risk;

        return still with
        {
            Sold = read.Calendar[one.SessionAt[last] + 1],
            Sale = Price(kept.Price + ((made - IndexSweepRunner.CostInRisk(one, listing, made, read.Companies, 1)) * risk)),
        };
    }

    // The sessions of six months, which a stock's rise before its buy is read over.
    public const int RiseSessions = 126;

    // A stock's rise over the six months to the close before a bar; none where it holds no price that far back.
    static double? RiseTo(SweepSeries one, int bar) =>
        bar - 1 - RiseSessions is >= 0 and var from && one.Bars[from].Close > 0m ? Statistic.FromRatio((one.Bars[bar - 1].Close / one.Bars[from].Close) - 1m) : null;

    // A ranking's reading, none where it is no number.
    static double? Ranked(double reading) => double.IsNaN(reading) ? null : reading;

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
