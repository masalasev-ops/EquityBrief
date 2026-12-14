using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// One listing a rule made over the history as the engines read it: the stock and its bar, the session, the session
// its trade would have ended on under the exit the rule stands at, and its edge after its round trip had it been taken,
// each none where the history has not reached its end.
public sealed record RuleListing(int Name, int Bar, int Session, int? Exit, double? Edge);

// One family's rule on an index read once for every engine: its words, its closes, the sessions a trade is given,
// every listing it makes over the whole history, and its walk, five a night with one open trade a stock, over every
// listing or over those a filter keeps, each night's listings kept and ordered by the hooks the rule stands at with a
// proposal's set on top of them as an approval sets them, under the exit either names or the rule's own, each trade
// after its round trip and against the same plan under the same exit on every member that session. A rule standing at
// its family's own setting states no hook and is walked as it always was; one an approval changed on the S&P 400 or
// 600 is walked at the setting and the hooks the approval stored.
// see: The trade autopsy proposes exits of a fixed menu that only a checkpoint widens, each tested as the procedure that chose it
// see: Winners against losers proposes a condition only where it beats a within-night shuffle of its own search
// see: A fitted statistical model is a rule
// see: An approved change is applied by the night's own build on the index it was approved on alone
public sealed class RuleWalk(
    string family,
    string current,
    double[][] closes,
    int cap,
    IReadOnlyList<RuleListing> listings,
    Func<ExitChoice?, Func<int, bool>?, Func<IReadOnlyList<int>, IReadOnlyList<int>>?, IReadOnlyList<ExitProcedures.Walked>> walk,
    IReadOnlyDictionary<string, double>? standing = null,
    Func<int, IReadOnlyList<double?>>? readingsOf = null,
    Func<long, TreeModel?>? trees = null,
    Func<Func<int, bool>?, Func<FamilyListing, bool>, IReadOnlyList<ExitProcedures.Walked>>? walkSkipping = null)
{
    // From 21.7 the expected value of the setups like each listing, by its place, which an order by it reads: matched
    // among the setups that ended before the listing's session on the readings of its fold's own score; none where the
    // walk was handed none.
    // see: An order by the expected value of the setups like each pick is registered where its family has room and its step can hand the figure, and walked unregistered elsewhere
    public Func<int, double?>? ExpectedOf { get; set; }

    // A listing's readings by its place, none where the walk was built without them.
    public IReadOnlyList<double?>? ReadingsAt(int place) => readingsOf?.Invoke(place);

    IReadOnlyList<ExitProcedures.Walked>? own;

    // From 21.3 the rule's walk over the listings a filter keeps with the listings a skip names not bought, their places
    // on the night spent and their stocks left free, as the record command replays the drift's open floor: the walk a
    // swing family's rule carries at its own exit, in the family's own order. A rule whose walk carries none refuses.
    public IReadOnlyList<ExitProcedures.Walked> KeepingSkipping(Func<int, bool>? keep, Func<FamilyListing, bool> skip) =>
        walkSkipping is null
            ? throw new InvalidOperationException($"The {family}'s walk carries no skipping walk, which only a swing family's does.")
            : walkSkipping(keep, skip);

    public string Family => family;

    public string Current => current;

    public double[][] Closes => closes;

    public int Cap => cap;

    public IReadOnlyList<RuleListing> Listings => listings;

    // The hooks the rule stands at, none where it stands at its family's own setting.
    public IReadOnlyDictionary<string, double> Standing => standing ?? LoopChange.NoHooks;

    public IReadOnlyList<ExitProcedures.Walked> Own => own ??= Walk(LoopChange.NoHooks, null, readingsOf);

    public IReadOnlyList<ExitProcedures.Walked> Under(ExitChoice exit) =>
        Walk(new Dictionary<string, double>(StringComparer.Ordinal) { [RuleHooks.ExitParameter] = exit.Number }, null, readingsOf);

    // The rule's walk over the listings a filter keeps, by each listing's place in the listings.
    public IReadOnlyList<ExitProcedures.Walked> Keeping(Func<int, bool> keep) => Walk(LoopChange.NoHooks, keep, readingsOf);

    // The rule's walk with a proposal's hooks set on top of those it stands at, as an approval sets them: each night's
    // listings kept and ordered by them exactly as the night keeps and orders a hooked rule's candidates, a listing's
    // readings read by its place; a tree model the run fitted found beside those stored.
    public IReadOnlyList<ExitProcedures.Walked> Hooked(IReadOnlyDictionary<string, double> change, Func<int, IReadOnlyList<double?>> readings, TreeModel? fitted = null) =>
        Walk(change, null, readings, fitted);

    // The hooks a walk reads: a change's on top of the rule's own, through the one composition an approval applies.
    public static RuleHooks Composed(IReadOnlyDictionary<string, double> change, IReadOnlyDictionary<string, double> standing) =>
        RuleHooks.Of(LoopChange.OfHooks(change).OnTopOf(new LoopChange(null, null, null, standing)).Hooks);

    IReadOnlyList<ExitProcedures.Walked> Walk(IReadOnlyDictionary<string, double> change, Func<int, bool>? keep, Func<int, IReadOnlyList<double?>>? readings, TreeModel? fitted = null)
    {
        // On the operator's ruling of 2026-11-14 an exit of the menu over a rule standing at a plan is walked in place of the
        // plan's sale, the plan's buy kept, rather than composed into hooks stating the sale twice.
        var overPlan = RuleHooks.Of(Standing).Plan is not null && change.TryGetValue(RuleHooks.ExitParameter, out var number)
            ? RuleHooks.Of(new Dictionary<string, double>(StringComparer.Ordinal) { [RuleHooks.ExitParameter] = number }).ExitChoice
            : null;

        if (overPlan is not null)
        {
            change = change.Where(one => one.Key != RuleHooks.ExitParameter).ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal);
        }

        var hooks = Composed(change, Standing).With(key => fitted is not null && fitted.Key == key ? fitted : trees?.Invoke(key));

        // The time limit and the cap a night are read when the walk is built, from the hooks the rule stands at.
        if (hooks.TimeLimit != RuleHooks.Of(Standing).TimeLimit || hooks.PerNight != RuleHooks.Of(Standing).PerNight)
        {
            throw new InvalidOperationException($"A change to the {family}'s time limit or cap a night is walked by a walk built at it, and this walk was built at the rule's own.");
        }

        if (hooks.ReadsReadings && readings is null)
        {
            throw new InvalidOperationException($"The {family} stands at hooks reading the catalogue's readings, and the walk was handed none.");
        }

        if (hooks.ReadsExpected && ExpectedOf is null)
        {
            throw new InvalidOperationException($"The {family} stands at an order by the expected value of the setups like each listing, and the walk was handed none.");
        }

        return walk(
            overPlan ?? hooks.ExitChoice,
            keep,
            hooks.ReadsReadings || hooks.ReadsExpected ? night => hooks.Order(night, at => readings?.Invoke(at), at => ExpectedOf?.Invoke(at)) : null);
    }

    static double[][] ClosesOf(IReadOnlyList<SweepSeries> series) =>
        [.. series.Select(one => one.Bars.Select(bar => Statistic.FromPrice(bar.Close)).ToArray())];

    // From 23.10 a rule standing at a plan is walked under it, its listings placed and walked once; none for a rule stating none.
    // see: At phase 23's restart each price family's live rule takes the plan its long test recommends where it beats today's plan from 2019 above the ruled benchmark, today's plan kept beside it as a variant
    static PlannedListings? Planned(LoopRead read, IReadOnlyDictionary<string, double> hooks, string family) =>
        RuleHooks.Of(hooks).Plan is { } plan ? new PlannedListings(read, plan, family) : null;

    // From the January pin move a rule's listings held at the time limit its hooks state, every exit a walk reads from a
    // listing's own cap, as they are where it states none; and the picks a night its walk keeps, five where it states none.
    // see: Each price family's time limit and cap a night are registered settings, today's where a rule states none
    static FamilyListing[] HeldAt(IEnumerable<FamilyListing> listings, IReadOnlyDictionary<string, double> hooks) =>
        RuleHooks.Of(hooks).TimeLimit is { } limit ? [.. listings.Select(listing => listing with { Cap = limit })] : [.. listings];

    static int MostOf(IReadOnlyDictionary<string, double> hooks) => RuleHooks.Of(hooks).ListedAtMost(FamilySweep.PerNight);

    // From the January pin move the listings whose placed order passes the reward check on the traded plan the rule states, as
    // the night keeps them, every listing where it states none.
    // see: The reward check on the traded plan rides the first pin move it is ready for and registers in the background once it lands
    static bool TradedPasses(PlannedListings? planned, FamilyListing listing, IReadOnlyDictionary<string, double> hooks) =>
        RuleHooks.Of(hooks).RewardTraded is not { } floor || (planned?.TradedReward(listing) is { } made && made >= floor);

    // Why a walk cannot hold a rule at the time limit it states: the pullback's and the dip's own exits read outcomes their
    // searches worked at the family's own limits, so a rule stating another is walked only under the plan it states, whose
    // walk places each order at its listing's own cap; none where it can.
    public static string? CannotHold(string family, IReadOnlyDictionary<string, double> hooks) =>
        family is SetupFamilies.Pullback or DipRule.Name or FundamentalsRule.Name && RuleHooks.Of(hooks) is { TimeLimit: { } limit, Plan: null }
            ? FormattableString.Invariant($"it states a time limit of {limit} sessions and no plan, and the {family}'s own exit reads outcomes worked at its family's own limit")
            : null;

    static void RefusedUnlessUnderAPlan(string family, IReadOnlyDictionary<string, double> hooks)
    {
        if (CannotHold(family, hooks) is { } why)
        {
            throw new InvalidOperationException($"The {family} cannot be walked: {why}.");
        }
    }

    // A listing's unit under its rule's plan: its result after its round trip less the same plan on every member, and the
    // session its trade ended on, none while it is open or where its plan never filled.
    static RuleListing PlannedUnit(LoopRead read, PlannedListings planned, FamilyListing listing)
    {
        var (result, sessions, _) = planned.Of(listing);
        var benchmark = result is null ? double.NaN : planned.Benchmark(listing);
        double? edge = result is { } made && !double.IsNaN(benchmark)
            ? made - IndexSweepRunner.CostInRisk(read.Series[listing.Name], listing, made, read.Companies, 1) - benchmark
            : null;

        return new RuleListing(listing.Name, listing.Bar, listing.Session, result is null ? null : listing.Session + sessions, edge);
    }

    // A listing the paper accounts would refuse as the engines read one, with no edge to learn from.
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    static RuleListing LeftOut(FamilyListing listing) => new(listing.Name, listing.Bar, listing.Session, null, null);

    // The setting a family stands at in words: its own words with the hooks an approval set, where it set any.
    static string WordsOf(string words, IReadOnlyDictionary<string, double> hooks) =>
        RuleHooks.Of(hooks).Words() is { } hooked ? words + "; " + hooked : words;

    // The breakout or the drift at the setting it froze at on the S&P 500, which the S&P 400 and 600 run provisionally,
    // or at the setting an approval stored for it there: its sweep's own listings and exit, each listing kept only where
    // it clears the index's floors and gate, and on the S&P 500 every listing. A rule reading no market check is walked
    // over sessions whose check stands open, the sweep reading the check off each session's breadth.
    public static RuleWalk Swing(LoopRead read, string family, bool large, LoopChange? standing = null, LoopReadings? readings = null, Func<long, TreeModel?>? trees = null, bool marketOff = false)
    {
        var floor = standing?.StopFloor ?? 0;

        // From 21.4 a rule standing at the exposure reads its listings with the market check open, as the night reads
        // them, the exposure's picks a night cutting each night's list through its hooks' order.
        var exposed = RuleHooks.Of(standing?.Hooks ?? LoopChange.NoHooks).Exposure is not null;
        IReadOnlyList<SweepColumns.Session> sessions = marketOff || exposed ? [.. read.Sessions.Select(session => session with { Breadth = 1.0 })] : read.Sessions;
        var adapter = floor > 0
            ? FamilySweepRunner.For(family, read.Series, sessions, read.Members, read.FirstScored, read.Calendar, floor)
            : FamilySweepRunner.For(family, read.Series, sessions, read.Members, read.FirstScored, read.Calendar);
        int[] setting = standing?.Places is { } places ? [.. places] : family == BreakoutRule.Name ? [.. IndexNightRead.BreakoutAsFrozen] : [.. IndexNightRead.DriftAsFrozen];
        var hooks = standing?.Hooks ?? LoopChange.NoHooks;
        var exit = RuleHooks.Of(hooks).ExitChoice;
        var planned = Planned(read, hooks, family);
        var closes = ClosesOf(read.Series);
        var tickers = read.Series.Select(one => one.Name.Ticker).ToArray();
        FamilyListing[] listed =
        [
            .. HeldAt(
                adapter.Listings(setting).Where(listing => listing.Move > 0
                    && (large || IndexSweepRunner.Clears(read.Index, read.Series[listing.Name], listing.Bar, read.Income.GetValueOrDefault(tickers[listing.Name]) ?? [], checkedFrom: read.ProfitFrom))),
                hooks).Where(listing => TradedPasses(planned, listing, hooks)),
        ];
        var most = MostOf(hooks);

        RuleListing Unit(FamilyListing listing)
        {
            if (planned is not null)
            {
                return PlannedUnit(read, planned, listing);
            }

            if (RefusedTrades.AtTheOpen(read.Series[listing.Name], listing))
            {
                return LeftOut(listing);
            }

            var (result, sessions) = exit is null ? adapter.Exit(listing) : Menu(listing);
            var benchmark = result is null ? double.NaN : exit is null ? adapter.Benchmark(listing) : ExitProcedures.MenuBenchmark(read, closes, listing, exit);
            double? edge = result is { } made && !double.IsNaN(benchmark)
                ? made - IndexSweepRunner.CostInRisk(read.Series[listing.Name], listing, made, read.Companies, 1) - benchmark
                : null;

            return new RuleListing(listing.Name, listing.Bar, listing.Session, result is null ? null : listing.Session + sessions, edge);
        }

        (double? Result, int Sessions) Menu(FamilyListing listing)
        {
            var outcome = ExitProcedures.Replayed(read.Series, closes, listing, exit!);

            return (outcome.Result, outcome.Sessions);
        }

        // The listings a filter keeps, and each night's handed to an arrangement in the family's own order, each kept
        // carrying its place in the arrangement as its order, so the walk takes them as the arrangement ordered them.
        IReadOnlyList<ExitProcedures.Walked> Walk(ExitChoice? under, Func<int, bool>? keep, Func<IReadOnlyList<int>, IReadOnlyList<int>>? arrange)
        {
            if (arrange is null)
            {
                return planned is not null
                    ? ExitProcedures.WalkPlanned(read, planned, keep is null ? listed : [.. listed.Where((_, at) => keep(at))], under: under, perNight: most)
                    : ExitProcedures.Walk(read, adapter, closes, keep is null ? listed : [.. listed.Where((_, at) => keep(at))], under, perNight: most);
            }

            var ordered = new List<FamilyListing>();

            foreach (var night in Enumerable.Range(0, listed.Length).Where(at => keep is null || keep(at)).GroupBy(at => listed[at].Session).OrderBy(group => group.Key))
            {
                int[] own = [.. night.OrderByDescending(at => listed[at].Order).ThenByDescending(at => listed[at].ThenBy).ThenBy(at => tickers[listed[at].Name], StringComparer.Ordinal)];
                var kept = arrange(own);

                for (var place = 0; place < kept.Count; place++)
                {
                    ordered.Add(listed[kept[place]] with { Order = kept.Count - place, ThenBy = 0 });
                }
            }

            return planned is not null ? ExitProcedures.WalkPlanned(read, planned, ordered, under: under, perNight: most) : ExitProcedures.Walk(read, adapter, closes, ordered, under, perNight: most);
        }

        // From 21.3 the same walk at the rule's own exit with a skip, the listings in the family's own order.
        IReadOnlyList<ExitProcedures.Walked> WalkSkipping(Func<int, bool>? keep, Func<FamilyListing, bool> skip) =>
            planned is not null
                ? ExitProcedures.WalkPlanned(read, planned, keep is null ? listed : [.. listed.Where((_, at) => keep(at))], skip, perNight: most)
                : ExitProcedures.Walk(read, adapter, closes, keep is null ? listed : [.. listed.Where((_, at) => keep(at))], exit, skip, most);

        var floorWords = floor > 0 ? FormattableString.Invariant($", its stop held at least {floor:0.##} typical move under the buy") : string.Empty;

        return new RuleWalk(
            family,
            WordsOf(RuleReplay.SwingWords(family, setting) + floorWords, hooks),
            closes,
            listed.Select(one => one.Cap).DefaultIfEmpty(0).Max(),
            [.. listed.Select(Unit)],
            Walk,
            hooks,
            readings is null ? null : at => readings.Of(listed[at].Name, listed[at].Bar, listed[at].Session),
            trees,
            WalkSkipping);
    }

    // From 21.5 an S&P 400 or 600 breakout or drift standing at a level only its sweep's own reading of the index's history
    // walks, read once for every engine: the listings its setting keeps under every level it states over that reading, and
    // its walk, five a night with one open trade a stock, each bought at the next open after its round trip, under the exit
    // its hooks name or one a proposal sets, against the same plan under the same exit on every member.
    // see: The engines test a frozen rule at the levels it states, and a frozen rule's setting moves only by a freeze
    public static RuleWalk OwnSwing(LoopRead read, IndexSweepRunner.OwnSwingRead own, int[] setting, IReadOnlyList<DialLevel<FamilyListing>> levels, string words, IReadOnlyDictionary<string, double> hooks, LoopReadings? readings = null, Func<long, TreeModel?>? trees = null)
    {
        var planned = Planned(read, hooks, own.Family);
        FamilyListing[] listed = [.. HeldAt(own.ListingsUnder(setting, levels), hooks).Where(listing => TradedPasses(planned, listing, hooks))];
        var most = MostOf(hooks);
        var closes = ClosesOf(read.Series);
        var tickers = read.Series.Select(one => one.Name.Ticker).ToArray();
        var exit = RuleHooks.Of(hooks).ExitChoice;

        RuleListing Unit(FamilyListing listing)
        {
            if (planned is not null)
            {
                return PlannedUnit(read, planned, listing);
            }

            if (RefusedTrades.AtTheOpen(read.Series[listing.Name], listing))
            {
                return LeftOut(listing);
            }

            var (result, sessions) = exit is null ? own.Adapter.Exit(listing) : Menu(listing);
            var benchmark = result is null ? double.NaN : exit is null ? own.Adapter.Benchmark(listing) : ExitProcedures.MenuBenchmark(read, closes, listing, exit);
            double? edge = result is { } made && !double.IsNaN(benchmark)
                ? made - IndexSweepRunner.CostInRisk(read.Series[listing.Name], listing, made, read.Companies, 1) - benchmark
                : null;

            return new RuleListing(listing.Name, listing.Bar, listing.Session, result is null ? null : listing.Session + sessions, edge);
        }

        (double? Result, int Sessions) Menu(FamilyListing listing)
        {
            var outcome = ExitProcedures.Replayed(read.Series, closes, listing, exit!);

            return (outcome.Result, outcome.Sessions);
        }

        IReadOnlyList<ExitProcedures.Walked> Walk(ExitChoice? under, Func<int, bool>? keep, Func<IReadOnlyList<int>, IReadOnlyList<int>>? arrange)
        {
            if (arrange is null)
            {
                return planned is not null
                    ? ExitProcedures.WalkPlanned(read, planned, keep is null ? listed : [.. listed.Where((_, at) => keep(at))], under: under, perNight: most)
                    : ExitProcedures.Walk(read, own.Adapter, closes, keep is null ? listed : [.. listed.Where((_, at) => keep(at))], under, perNight: most);
            }

            var ordered = new List<FamilyListing>();

            foreach (var night in Enumerable.Range(0, listed.Length).Where(at => keep is null || keep(at)).GroupBy(at => listed[at].Session).OrderBy(group => group.Key))
            {
                int[] ranked = [.. night.OrderByDescending(at => listed[at].Order).ThenByDescending(at => listed[at].ThenBy).ThenBy(at => tickers[listed[at].Name], StringComparer.Ordinal)];
                var kept = arrange(ranked);

                for (var place = 0; place < kept.Count; place++)
                {
                    ordered.Add(listed[kept[place]] with { Order = kept.Count - place, ThenBy = 0 });
                }
            }

            return planned is not null ? ExitProcedures.WalkPlanned(read, planned, ordered, under: under, perNight: most) : ExitProcedures.Walk(read, own.Adapter, closes, ordered, under, perNight: most);
        }

        return new RuleWalk(
            own.Family,
            WordsOf(words, hooks),
            closes,
            listed.Select(one => one.Cap).DefaultIfEmpty(0).Max(),
            [.. listed.Select(Unit)],
            Walk,
            hooks,
            readings is null ? null : at => readings.Of(listed[at].Name, listed[at].Bar, listed[at].Session),
            trees);
    }

    // From 21.16 a frozen S&P 400 or 600 pullback stating a level only its search's own reading walks, as the engines read
    // it: the picks its setting and levels keep, each night's in the night's own order, the reward to risk highest first
    // and the ticker breaking a tie, five a night with one open trade a stock as the night keeps them; under its own exit
    // each trade the outcome its search read at the next open after its round trip, and under an exit of the menu each
    // walked from its plan through the menu's one function and bought at the next open, as every swing family's is.
    // see: Every change the engines propose is one its family's night reads, so each is put to the operator
    public static RuleWalk OwnPullback(IndexSweepRunner.OwnPullbackRead own, RuleReplay.PullbackAt at, string words, IReadOnlyDictionary<string, double> hooks, LoopReadings? readings = null, Func<long, TreeModel?>? trees = null)
    {
        var read = own.Laid;
        var (design, picks) = own.Under(at.Levels);
        var setting = own.SettingUnder(at.Point, at.Levels);
        var conditions = own.Space.Conditions(at.Point);
        var exit = design.ExitIndex;
        var floor = SweepStages.StopFloor(setting);
        var closes = ClosesOf(read.Series);
        var tickers = read.Series.Select(one => one.Name.Ticker).ToArray();

        // From the January pin move the rule's time limit and cap a night, as the pullback's walk over the ideas' run reads them.
        RefusedUnlessUnderAPlan(SetupFamilies.Pullback, hooks);
        var cap = RuleHooks.Of(hooks).HeldAtMost(SweepIdeas.Cap);
        var most = MostOf(hooks);
        var planned = Planned(read, hooks, SetupFamilies.Pullback);
        var listed = new List<FamilyListing>();
        var plans = new List<(SweepPlanOutcomes Plan, int Year)>();
        var seen = new HashSet<(int Name, int Session)>();

        foreach (var pick in picks
            .Where(pick => pick.Corner.Passes(setting) && conditions.Passes(pick.Readings))
            .OrderBy(pick => pick.Session)
            .ThenByDescending(pick => pick.Plan.RewardToRisk)
            .ThenBy(pick => tickers[pick.Name], StringComparer.Ordinal))
        {
            var bar = Array.BinarySearch(read.Series[pick.Name].SessionAt, pick.Session);

            if (bar < 0 || !seen.Add((pick.Name, pick.Session)))
            {
                continue;
            }

            var entry = closes[pick.Name][bar];
            var move = read.Series[pick.Name].Atr[bar];
            var stop = entry - (pick.Plan.StopMoves * move);

            var listing = new FamilyListing(pick.Name, bar, pick.Session, pick.Plan.RewardToRisk, 0, entry, stop, entry + (pick.Plan.RewardToRisk * (entry - stop)), double.NaN, cap, move);

            if (!TradedPasses(planned, listing, hooks))
            {
                continue;
            }

            listed.Add(listing);
            plans.Add((pick.Plan, pick.Year));
        }

        var places = listed.Select((listing, place) => (listing, place)).ToDictionary(pair => (pair.listing.Name, pair.listing.Session), pair => pair.place);

        // A listing's trade under its own exit, the search's outcome at the next open, none where the search read no trade.
        (double? Result, double Benchmark, int Sessions) Own(FamilyListing listing)
        {
            var (plan, year) = plans[places[(listing.Name, listing.Session)]];

            return RuleTests.OwnTrade(plan, year, exit, floor)
                    ? (plan.Multiple[exit], plan.Benchmark[exit], plan.Ends[exit])
                    : (null, double.NaN, plan.Ends[exit]);
        }

        int YearOf(int session) => read.YearOf(session);

        // The listings handed in, each night's in their order, five a night with one open trade a stock.
        IReadOnlyList<ExitProcedures.Walked> OwnWalk(IReadOnlyList<FamilyListing> chosen)
        {
            var walked = new List<ExitProcedures.Walked>();
            var openUntil = new Dictionary<int, int>();

            foreach (var night in chosen.GroupBy(listing => listing.Session).OrderBy(group => group.Key))
            {
                var taken = 0;

                foreach (var listing in night.OrderByDescending(one => one.Order).ThenByDescending(one => one.ThenBy).ThenBy(one => tickers[one.Name], StringComparer.Ordinal))
                {
                    if (taken == most)
                    {
                        break;
                    }

                    if (openUntil.TryGetValue(listing.Name, out var held) && listing.Session <= held)
                    {
                        continue;
                    }

                    var (result, benchmark, sessions) = Own(listing);

                    openUntil[listing.Name] = listing.Session + sessions;
                    walked.Add(new ExitProcedures.Walked(
                        listing.Session,
                        result is null ? null : listing.Session + sessions,
                        new FamilyTrade(listing, YearOf(listing.Session), result, benchmark),
                        own.LeftOut(plans[places[(listing.Name, listing.Session)]].Plan, exit) ? RefusedTrades.End : string.Empty));
                    taken++;
                }
            }

            return walked;
        }

        var standingExit = RuleHooks.Of(hooks).ExitChoice;

        RuleListing Unit(FamilyListing listing)
        {
            if (planned is not null)
            {
                return PlannedUnit(read, planned, listing);
            }

            if (standingExit is null)
            {
                var (result, benchmark, sessions) = Own(listing);

                return new RuleListing(listing.Name, listing.Bar, listing.Session, result is null ? null : listing.Session + sessions, result is { } made && !double.IsNaN(benchmark) ? made - benchmark : null);
            }

            var taken = ExitProcedures.Walk(read, Unwalked, closes, [listing], standingExit).SingleOrDefault();

            return new RuleListing(listing.Name, listing.Bar, listing.Session, taken?.Exit, taken?.Edge);
        }

        IReadOnlyList<ExitProcedures.Walked> Walk(ExitChoice? under, Func<int, bool>? keep, Func<IReadOnlyList<int>, IReadOnlyList<int>>? arrange)
        {
            IReadOnlyList<FamilyListing> chosen = keep is null ? listed : [.. listed.Where((_, place) => keep(place))];

            if (arrange is not null)
            {
                var ordered = new List<FamilyListing>();

                foreach (var night in Enumerable.Range(0, listed.Count).Where(place => keep is null || keep(place)).GroupBy(place => listed[place].Session).OrderBy(group => group.Key))
                {
                    var kept = arrange([.. night]);

                    for (var place = 0; place < kept.Count; place++)
                    {
                        ordered.Add(listed[kept[place]] with { Order = kept.Count - place, ThenBy = 0 });
                    }
                }

                chosen = ordered;
            }

            return planned is not null ? ExitProcedures.WalkPlanned(read, planned, chosen, under: under, perNight: most)
                : under is null ? OwnWalk(chosen)
                : ExitProcedures.Walk(read, Unwalked, closes, chosen, under, perNight: most);
        }

        return new RuleWalk(
            SetupFamilies.Pullback,
            WordsOf(words, hooks),
            closes,
            cap,
            [.. listed.Select(Unit)],
            Walk,
            hooks,
            readings is null ? null : place => readings.Of(listed[place].Name, listed[place].Bar, listed[place].Session),
            trees);
    }

    // The adapter a walk under an exit of the menu is handed, whose own exit no such walk reads.
    static readonly FamilySweepRunner.Adapter Unwalked = new(null!, 0, _ => [], _ => (null, 0), _ => double.NaN);

    // From 21.5 the short-term dip's live rule on an index read once for every engine: its listings at the setting and the
    // second stage's levels its registration states over the dip's own reading of the history, the market level read on
    // each listing's session, and its walk, the dip's own, five a night in its order with one open trade a stock, each
    // bought at the next open and sold at the open after its exit's close or at its time limit's close, after its round
    // trip; under an exit of the menu each listing walked as the dip walks one under it. Its night keeps and orders its
    // list by the hooks it stands at and from 21.16 walks its trades under the exit of the menu they name.
    // see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night
    // see: Every change the engines propose is one its family's night reads, so each is put to the operator
    public static RuleWalk Dip(LoopRead read, IndexSweepRunner.DipRead dip, IReadOnlyDictionary<string, double> parameters, string words, IReadOnlyDictionary<string, double> hooks, LoopReadings? readings = null, Func<long, TreeModel?>? trees = null)
    {
        var (setting, levels) = dip.SettingOf(parameters);

        // From the January pin move the rule's time limit in its dial's place and its cap a night; the dip's own walk reads its
        // grid's limits alone, so a rule stating a time limit is walked only under a plan.
        RefusedUnlessUnderAPlan(DipRule.Name, hooks);
        FamilyListing[] listed = HeldAt(dip.ListingsUnder(setting, levels), hooks);
        var most = MostOf(hooks);
        var closes = ClosesOf(read.Series);
        var tickers = read.Series.Select(one => one.Name.Ticker).ToArray();
        var planned = Planned(read, hooks, DipRule.Name);

        // One walk of the listings handed in, its trades after their round trips with the session each was sold on; from 23.10
        // under the plan the rule states, where it states one.
        IReadOnlyList<ExitProcedures.Walked> Walked(IEnumerable<FamilyListing> chosen, ExitChoice? under)
        {
            if (planned is not null)
            {
                return ExitProcedures.WalkPlanned(read, planned, [.. chosen], under: under, perNight: most);
            }

            var held = new System.Collections.Concurrent.ConcurrentDictionary<(int Name, int Session), int>();
            var trades = dip.Costed(under is null ? dip.AtOpen(chosen, setting, held, perNight: most) : dip.AtOpenUnder(chosen, setting, under, held, most), 1);

            return
            [
                .. trades.Select(trade => new ExitProcedures.Walked(
                    trade.Listing.Session,
                    trade.Result is null ? null : trade.Listing.Session + held[(trade.Listing.Name, trade.Listing.Session)],
                    trade,
                    dip.LeftOut(trade.Listing) ? RefusedTrades.End : string.Empty)),
            ];
        }

        RuleListing Unit(FamilyListing listing)
        {
            var taken = Walked([listing], RuleHooks.Of(hooks).ExitChoice).SingleOrDefault();

            return new RuleListing(listing.Name, listing.Bar, listing.Session, taken?.Exit, taken?.Edge);
        }

        // The listings a filter keeps, and each night's handed to an arrangement in the dip's own order, the lowest
        // 2-session RSI first, each kept carrying its place in the arrangement as its order.
        IReadOnlyList<ExitProcedures.Walked> Walk(ExitChoice? under, Func<int, bool>? keep, Func<IReadOnlyList<int>, IReadOnlyList<int>>? arrange)
        {
            if (arrange is null)
            {
                return Walked(keep is null ? listed : listed.Where((_, at) => keep(at)), under);
            }

            var ordered = new List<FamilyListing>();

            foreach (var night in Enumerable.Range(0, listed.Length).Where(at => keep is null || keep(at)).GroupBy(at => listed[at].Session).OrderBy(group => group.Key))
            {
                int[] own = [.. night.OrderByDescending(at => listed[at].Order).ThenByDescending(at => listed[at].ThenBy).ThenBy(at => tickers[listed[at].Name], StringComparer.Ordinal)];
                var kept = arrange(own);

                for (var place = 0; place < kept.Count; place++)
                {
                    ordered.Add(listed[kept[place]] with { Order = kept.Count - place, ThenBy = 0 });
                }
            }

            return Walked(ordered, under);
        }

        return new RuleWalk(
            DipRule.Name,
            WordsOf(words, hooks),
            closes,
            listed.Select(one => one.Cap).DefaultIfEmpty(0).Max(),
            [.. listed.Select(Unit)],
            Walk,
            hooks,
            readings is null ? null : at => readings.Of(listed[at].Name, listed[at].Bar, listed[at].Session),
            trees);
    }

    // The S&P 400's or 600's provisional pullback, the pullback's base as its record replays it, five a night with one
    // open trade a stock over the listings clearing the index's floors and gate, the plan bought at the close with its
    // stop its typical moves under and its target its reward to risk, at the hooks an approval stored for it where it
    // stored any; or a variant of it at a setting of its dials on the extended grid, over the candidates read once where
    // a read is handed in.
    public static RuleWalk Pullback(LoopRead read, IReadOnlyList<SweepMarketSeries> market, Action<string> progress, LoopChange? standing = null, LoopReadings? readings = null, Func<long, TreeModel?>? trees = null, DialSetting? setting = null, IdeaReplay? candidates = null)
    {
        var replay = candidates ?? SweepIdeasRunner.Read(read.Inputs, market, progress).Replay;
        var series = replay.Series;
        var at = setting ?? SweepIdeas.BaseRule.Setting;

        // From 21.16 a pullback standing at the exposure reads its listings with its market dial off, as the night reads
        // them, the exposure's picks a night cutting each night's list through its hooks' order.
        // see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are
        if (RuleHooks.Of(standing?.Hooks ?? LoopChange.NoHooks).Exposure is not null)
        {
            at = at with { Market = SweepGrid.IndexOf(SweepGrid.Extended.MarketFloors, SweepGrid.MarketOff) };
        }

        var rule = SweepIdeas.BaseRule with { Setting = at, PerNight = SetupFamilies.ListedANight };

        bool Keeps(int name, int bar) => IndexSweepRunner.Clears(read.Index, series[name], bar, read.Income.GetValueOrDefault(series[name].Name.Ticker) ?? [], checkedFrom: read.ProfitFrom);

        return OverListings(read, series, replay.Listings(rule, Keeps), rule, RuleReplay.PullbackWords, progress, standing, readings, trees);
    }

    // The fundamentals-first family at a setting on any index: the pullback's base listings as its record replays them,
    // held to the index's floors and gate, each kept where every part of the family's rule passes at the setting on the
    // listing's session, its business read from the facts filed before it, and walked as the pullback's base is walked,
    // five a night with one open trade a stock, at the hooks an approval stored for it where it stored any.
    // see: The fundamentals-first family buys an improving business in an uptrend at the pullback's buy point
    public static RuleWalk Fundamentals(LoopRead read, IdeaReplay candidates, LoopReadings readings, FundamentalsSetting setting, Action<string> progress, LoopChange? standing = null, Func<long, TreeModel?>? trees = null) =>
        Fundamentals(read, candidates.Series, BaseListings(read, candidates), readings, setting, progress, standing, trees);

    // The pullback's base listings an index's fundamentals-first walks read, read once for every setting.
    public static IReadOnlyList<IdeaListing> BaseListings(LoopRead read, IdeaReplay candidates)
    {
        var series = candidates.Series;

        bool Keeps(int name, int bar) => IndexSweepRunner.Clears(read.Index, series[name], bar, read.Income.GetValueOrDefault(series[name].Name.Ticker) ?? [], checkedFrom: read.ProfitFrom);

        return candidates.Listings(FundamentalsBase, Keeps);
    }

    public static RuleWalk Fundamentals(LoopRead read, IReadOnlyList<SweepSeries> series, IReadOnlyList<IdeaListing> listings, LoopReadings readings, FundamentalsSetting setting, Action<string> progress, LoopChange? standing = null, Func<long, TreeModel?>? trees = null)
    {
        IReadOnlyList<IdeaListing> kept =
        [
            .. listings.Where(listing => FundamentalsRule.FailsOn(
                setting,
                readings.Of(listing.Name, listing.Bar, listing.Session),
                read.Income.GetValueOrDefault(series[listing.Name].Name.Ticker) ?? [],
                read.Calendar[listing.Session]) is null),
        ];

        return OverListings(read, series, kept, FundamentalsBase, setting.Words, progress, standing, readings, trees, FundamentalsRule.Name);
    }

    // The pullback's base as the fundamentals-first family buys at it, five a night.
    static IdeaRule FundamentalsBase => SweepIdeas.BaseRule with { PerNight = SetupFamilies.ListedANight };

    // The S&P 500's pullback: the swing filter at a version's settings read by value over the ideas' run's candidates,
    // every listing kept, five a night in the list's own order or as many as a variant keeps, held on closes to the cap,
    // with the hooks an approval stored for it, and from 21.1 at the plan the version's trade gate reads.
    // see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources
    public static RuleWalk LargeSwingFilter(LoopRead read, LargePullback history, string version, FilterSettings settings, Action<string> progress, LoopChange? standing = null, LoopReadings? readings = null, Func<long, TreeModel?>? trees = null, int perNight = SetupFamilies.ListedANight, PlanRule plan = PlanRule.Clear) =>
        OverListings(
            read,
            history.Series,
            history.Listings(settings, plan),
            SweepIdeas.TodaysRule with { PerNight = perNight },
            LargePullback.Words(version, settings, plan),
            progress,
            standing,
            readings,
            trees);

    // A pullback's listings walked as the ideas' run walks them, under the exit the rule stands at or a proposal's, under
    // the family named, the pullback's own or the fundamentals-first family's, which buys at the pullback's base.
    static RuleWalk OverListings(LoopRead read, IReadOnlyList<SweepSeries> series, IReadOnlyList<IdeaListing> listings, IdeaRule rule, string words, Action<string> progress, LoopChange? standing, LoopReadings? readings, Func<long, TreeModel?>? trees, string family = SetupFamilies.Pullback)
    {
        var tickers = series.Select(one => one.Name.Ticker).ToArray();
        var closes = ClosesOf(series);
        var ownExit = SweepAxes.ExitIndex(SweepIdeas.Cap, breakEven: false);
        var hooks = standing?.Hooks ?? LoopChange.NoHooks;
        var standingExit = RuleHooks.Of(hooks).ExitChoice;

        // From the January pin move the rule's time limit and cap a night, its family's own where it states none; its own
        // exit reads the outcomes its search worked at the family's own limit, so one stating another is walked only under a plan.
        RefusedUnlessUnderAPlan(family, hooks);
        var cap = RuleHooks.Of(hooks).HeldAtMost(SweepIdeas.Cap);
        var most = RuleHooks.Of(hooks).ListedAtMost(rule.PerNight);

        // From 23.10's second part a pullback standing at a plan is walked under it, each listing's order placed from its
        // stock's series as the night places it and walked once, five a night in the list's own order with one open trade a
        // stock, as the family's walk walks a family rule standing at one.
        // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
        var planned = Planned(read, hooks, family);

        // From the January pin move a rule stating the reward check on the traded plan lists only the listings whose placed
        // order passes it, as the night keeps them.
        if (RuleHooks.Of(hooks).RewardTraded is not null)
        {
            listings = [.. listings.Where(listing => TradedPasses(planned, PlanOf(listing), hooks))];
        }

        // From 19.10 each trade and its benchmark are bought at the next session's open, from 21.14 each trade a close's
        // signal ends is sold at the open after that close, and from 21.17 the benchmark's members are sold the same way.
        var fills = new OpenFills(series, read.Members);

        // A listing as the family's walk states one.
        FamilyListing PlanOf(IdeaListing listing)
        {
            var move = series[listing.Name].Atr[listing.Bar];
            var entry = closes[listing.Name][listing.Bar];
            var stop = entry - (listing.StopMoves * move);

            return new FamilyListing(listing.Name, listing.Bar, listing.Session, listing.RewardToRisk, listing.Strength, entry, stop, entry + (listing.RewardToRisk * (entry - stop)), double.NaN, cap, move);
        }

        double? Costed(IdeaListing listing, double? result) =>
            result is { } made ? made - IndexSweepRunner.CostInRisk(series[listing.Name], PlanOf(listing), made, read.Companies, 1) : null;

        ExitProcedures.Walked Of(IdeaTrade trade, int sessions, string end) =>
            new(trade.Listing.Session, trade.Result is null ? null : trade.Listing.Session + sessions, new FamilyTrade(PlanOf(trade.Listing), trade.Listing.Year, Costed(trade.Listing, trade.Result), trade.Benchmark), end);

        // A listing the paper accounts would refuse, bought at the next open as every listing walked here is.
        // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
        bool Refused(IdeaListing listing) => RefusedTrades.AtTheOpen(series[listing.Name], PlanOf(listing));

        // The base's own exit read off the plan its candidate carries, as the ideas' run reads it.
        (double? Result, int Sessions, double Benchmark) OwnExit(IdeaListing listing)
        {
            if (Refused(listing))
            {
                return (null, 0, double.NaN);
            }

            var plan = listing.Plan;
            double? result = plan.Code[ownExit] is SweepPlanOutcomes.Win or SweepPlanOutcomes.Loss or SweepPlanOutcomes.Unresolved && !float.IsNaN(plan.Multiple[ownExit])
                ? plan.Multiple[ownExit]
                : null;
            var entry = closes[listing.Name][listing.Bar];
            var risk = listing.StopMoves * series[listing.Name].Atr[listing.Bar];

            return (
                fills.Pullback(fills.Result(result, listing.Name, listing.Bar, entry, risk), listing.Name, listing.Bar, plan, ownExit, risk),
                plan.Ends[ownExit],
                fills.Benchmark(plan.Benchmark[ownExit], listing.Session, listing.StopMoves, listing.RewardToRisk, ownExit));
        }

        // A listing's trade under an exit of the menu and the same plan under it on every member that session.
        (double? Result, int Sessions, string End, double Benchmark) MenuExit(IdeaListing listing, ExitChoice exit)
        {
            if (Refused(listing))
            {
                return (null, 0, RefusedTrades.End, double.NaN);
            }

            var (name, bar) = (listing.Name, listing.Bar);
            var move = series[name].Atr[bar];
            var entry = closes[name][bar];
            var risk = listing.StopMoves * move;
            var anchor = new SetupAnchor(DateOnly.MinValue, entry, entry - risk, entry + (listing.RewardToRisk * risk), null, cap, listing.StopMoves);
            var outcome = ExitMenu.Replay(closes[name], bar, anchor, move, exit, SeriesPrices.Opens(series)[name], SeriesPrices.Highs(series)[name]);
            var sessionAt = series[name].SessionAt;
            var sessions = bar + outcome.Sessions < sessionAt.Length ? sessionAt[bar + outcome.Sessions] - sessionAt[bar] : outcome.Sessions;
            var benchmark = ExitMenu.Benchmark(closes, read.Members.Names[listing.Session], read.Members.Bars[listing.Session], (member, at) => series[member].Atr[at], listing.StopMoves, listing.RewardToRisk, null, cap, exit, SeriesPrices.Opens(series), SeriesPrices.Highs(series)).Average;
            var bought = outcome with { Result = fills.Result(outcome.Result, name, bar, entry, risk) };

            return (
                fills.Sold(bought, name, bar, risk, ExitFills.HalfSoldOn(at => closes[name][at], bar, anchor, exit, outcome)),
                sessions,
                outcome.End,
                fills.Benchmark(benchmark, listing.Session, listing.StopMoves) + fills.Sale(listing.Session, listing.StopMoves, listing.RewardToRisk, null, cap, exit));
        }

        // A listing's trade under the exit the rule stands at, its own or the menu's an approval set.
        (double? Result, int Sessions, double Benchmark) Standing(IdeaListing listing)
        {
            if (standingExit is null)
            {
                return OwnExit(listing);
            }

            var (result, sessions, _, benchmark) = MenuExit(listing, standingExit);

            return (result, sessions, benchmark);
        }

        RuleListing Unit(IdeaListing listing)
        {
            if (planned is not null)
            {
                return PlannedUnit(read, planned, PlanOf(listing));
            }

            var (result, sessions, benchmark) = Standing(listing);

            return new RuleListing(
                listing.Name,
                listing.Bar,
                listing.Session,
                result is null ? null : listing.Session + sessions,
                result is not null && !double.IsNaN(benchmark) ? Costed(listing, result) - benchmark : null);
        }

        // The listings a filter keeps, each night's handed to an arrangement in the walk's own order and each kept
        // carrying its place in the arrangement in the order the walk reads first, walked under the exit named or the
        // base's own.
        IReadOnlyList<ExitProcedures.Walked> Walk(ExitChoice? exit, Func<int, bool>? keep, Func<IReadOnlyList<int>, IReadOnlyList<int>>? arrange)
        {
            IReadOnlyList<IdeaListing> kept;
            var order = rule.Order;

            if (arrange is null)
            {
                kept = keep is null ? listings : [.. listings.Where((_, at) => keep(at))];
            }
            else
            {
                var ordered = new List<IdeaListing>();

                foreach (var night in Enumerable.Range(0, listings.Count).Where(at => keep is null || keep(at)).GroupBy(at => listings[at].Session).OrderBy(group => group.Key))
                {
                    int[] own =
                    [
                        .. night
                            .OrderByDescending(at => rule.Order == IdeaOrder.RsiFall ? (double.IsNaN(listings[at].RsiFall) ? double.NegativeInfinity : listings[at].RsiFall) : 0.0)
                            .ThenByDescending(at => listings[at].RewardToRisk)
                            .ThenByDescending(at => listings[at].Strength)
                            .ThenByDescending(at => listings[at].Band)
                            .ThenBy(at => tickers[listings[at].Name], StringComparer.Ordinal),
                    ];
                    var arranged = arrange(own);

                    for (var place = 0; place < arranged.Count; place++)
                    {
                        ordered.Add(listings[arranged[place]] with { RsiFall = arranged.Count - place });
                    }
                }

                kept = ordered;
                order = IdeaOrder.RsiFall;
            }

            // A walk under a plan takes the night's listings in the order kept above, an arrangement's places first.
            if (planned is not null)
            {
                return ExitProcedures.WalkPlanned(read, planned, [.. kept.Select(listing => order == IdeaOrder.RsiFall ? PlanOf(listing) with { Order = listing.RsiFall, ThenBy = 0 } : PlanOf(listing))], under: exit, perNight: MostOf(hooks));
            }

            if (exit is null)
            {
                return [.. SweepIdeas.Walk(kept, tickers, most, OwnExit, order).Select(trade => Refused(trade.Listing) ? Of(trade, 0, RefusedTrades.End) : Of(trade, trade.Listing.Plan.Ends[ownExit], string.Empty))];
            }

            var ended = new Dictionary<(int Name, int Session), (int Sessions, string End)>();

            (double? Result, int Sessions, double Benchmark) Exit(IdeaListing listing)
            {
                var (result, sessions, end, benchmark) = MenuExit(listing, exit);

                ended[(listing.Name, listing.Session)] = (sessions, end);

                return (result, sessions, benchmark);
            }

            return
            [
                .. SweepIdeas.Walk(kept, tickers, most, Exit, order).Select(trade =>
                {
                    var (sessions, end) = ended[(trade.Listing.Name, trade.Listing.Session)];

                    return Of(trade, sessions, end);
                }),
            ];
        }

        progress(FormattableString.Invariant($"read the {family}'s {listings.Count} listing(s) on the {DecisionCards.NameOf(read.Index)}"));

        return new RuleWalk(
            family,
            WordsOf(words, hooks),
            closes,
            cap,
            [.. listings.Select(Unit)],
            Walk,
            hooks,
            readings is null ? null : at => readings.Of(listings[at].Name, listings[at].Bar, listings[at].Session),
            trees);
    }
}
