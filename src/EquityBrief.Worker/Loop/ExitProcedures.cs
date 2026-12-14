using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// The trade autopsy's exits as the tester runs them inside each fold, for the breakout and the earnings drift on every
// index and the S&P 400's and 600's provisional pullback: the rule as it stands walked once over the whole history
// under its own exit and once under each exit of the menu, each trade after its round trip and against the same plan
// under the same exit on every member, and the sector heavyweights' book under its two; each fold ranks
// the exits by their edge on the trades that ended before its year, through its view and over the family floors in
// proportion, and keeps those above the rule's own; the k-th proposal is the k-th exit each fold ranks, scored on that
// fold's year against the rule as it stands. The autopsy's figures are read off the rule's own finished trades.
// see: The trade autopsy proposes exits of a fixed menu that only a checkpoint widens, each tested as the procedure that chose it
// see: A change is adopted only on test years the proposal never saw, and a search is judged as a procedure run year by year
public static class ExitProcedures
{
    // The most exits the autopsy proposes a family an index.
    public const int Proposals = 5;

    public static string ProposalName(int rank) => FormattableString.Invariant($"the autopsy's exit, ranked {rank}");

    // One trade a walk kept: its listing's session, the session it ended on, none while open, the trade, and how it
    // ended where the menu's walk named it.
    public sealed record Walked(int Entry, int? Exit, FamilyTrade Trade, string End)
    {
        public double? Edge => Trade.Result is { } result && !double.IsNaN(Trade.Benchmark) ? result - Trade.Benchmark : null;

        // Whether the walk left it out because the paper accounts would refuse it.
        public bool LeftOut => End == RefusedTrades.End;
    }

    // A walk's units with the sessions of the trades it left out.
    public static GatedUnits Units(IEnumerable<Walked> trades) => GatedUnits.Of(trades, one => (one.Entry, one.Edge), one => one.LeftOut);

    // The menu's exits a fold ranks above the rule's own on the trades that ended before its year, read through its view,
    // the strongest first, each meeting the family floors in proportion to the years it learns on; a tie to the lower
    // number.
    public static IReadOnlyList<(ExitChoice Exit, double Edge)> Rank(
        LoopFold fold,
        IReadOnlyList<DateOnly> calendar,
        int learningYears,
        int nights,
        IReadOnlyList<Walked> own,
        IReadOnlyList<IReadOnlyList<Walked>> byExit)
    {
        FamilyFigures Learned(IReadOnlyList<Walked> trades) =>
            FamilySweep.Figures(
                "learning",
                [.. new FoldView<Walked>(fold, trades, one => calendar[one.Entry], one => one.Exit is { } exit ? calendar[exit] : null).Learning.Select(one => one.Trade)],
                nights);

        var (trades, years) = LoopProcedures.Floors(learningYears);
        var ownEdge = Learned(own).Edge;

        return
        [
            .. ExitMenu.Swing
                .Select((exit, at) => (Exit: exit, Figures: Learned(byExit[at])))
                .Where(one => one.Figures.Edge is { } edge && one.Figures.Trades >= trades && one.Figures.YearsBeating >= years && (ownEdge is null || edge > ownEdge))
                .OrderByDescending(one => one.Figures.Edge)
                .ThenBy(one => one.Exit.Number)
                .Select(one => (one.Exit, one.Figures.Edge!.Value)),
        ];
    }

    // From 21.18 the families the target standing as a sell order reaches: the drift on every index and the pullback on
    // the S&P 400 and 600, each of which sets a target. The breakout trails and the dip and the books set none, so it
    // would sell them as their own exits do, and the S&P 500's pullback is the swing filter, whose page list's plans are
    // read on closes alone; none of those is walked under it or proposed it.
    // see: The target as a sell order standing from the buy is an exit of the menu, and its variant registers where its family has room
    public static bool StandsFor(string index, string family) =>
        family == DriftRule.Name || (family == SetupFamilies.Pullback && index != IndexFamilies.LargeIndex);

    // The proposals and the autopsy's figures for one family's rule on an index: the breakout, the drift and the pullback
    // on every index, the S&P 500's pullback the swing filter at its open version's settings from 17.14.
    // see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources
    public static (IReadOnlyList<LoopProposalRead> Proposals, IReadOnlyList<AutopsyFigure> Figures) Autopsy(LoopRead read, RuleWalk rule, Action<string> progress)
    {
        progress(FormattableString.Invariant($"walking the {rule.Family} on the {DecisionCards.NameOf(read.Index)} under its own exit and the menu's {ExitMenu.Swing.Count}"));

        var walks = MenuWalks(read, rule);
        // From 21.16 every family's night reads the exit of the menu its rule names, the short-term dip's among them, so each
        // exit the autopsy finds states its change to put.
        // see: Every change the engines propose is one its family's night reads, so each is put to the operator
        return Propose(read, rule.Family, rule.Current, rule.Closes, rule.Own, walks);
    }

    // The rule's walk under each exit of the menu the autopsy reads, none under the standing target where it does not stand
    // for the family; on the operator's ruling of 2026-11-14 a rule standing at a plan walked under each in place of the
    // plan's sale, the plan's buy kept.
    public static IReadOnlyList<IReadOnlyList<Walked>> MenuWalks(LoopRead read, RuleWalk rule) =>
        [.. ExitMenu.Swing.Select(exit => exit.Kind != ExitKind.Standing || StandsFor(read.Index, rule.Family) ? rule.Under(exit) : [])];

    // Each fold's ranking of the menu's exits above the rule's own, the k-th proposal the k-th exit each fold ranks, and
    // the autopsy's figures read off the rule's own finished trades.
    static (IReadOnlyList<LoopProposalRead> Proposals, IReadOnlyList<AutopsyFigure> Figures) Propose(
        LoopRead read,
        string family,
        string current,
        double[][] closes,
        IReadOnlyList<Walked> own,
        IReadOnlyList<IReadOnlyList<Walked>> walks)
    {
        var nights = read.Calendar.Length - read.FirstScored;

        IReadOnlyList<(ExitChoice Exit, double Edge)> Ranked(LoopFold fold) => Rank(fold, read.Calendar, read.LearningYears(fold), nights, own, walks);

        var ranked = read.Folds.Select(Ranked).ToArray();
        var finished = Ranked(read.AllFinished);
        var ownFinished = FamilySweep.Figures(
            "finished",
            [.. new FoldView<Walked>(read.AllFinished, own, one => read.Calendar[one.Entry], one => one.Exit is { } exit ? read.Calendar[exit] : null).Learning.Select(one => one.Trade)],
            nights).Edge ?? 0;
        var figures = PathAutopsy.Read([.. own.Where(one => one.Exit is not null && one.Trade.Result is not null).Select(one => Path(read, closes, one))]);

        var proposals = new List<LoopProposalRead>();

        for (var rank = 1; rank <= Proposals; rank++)
        {
            var place = rank - 1;
            var chosen = ranked.Select(fold => place < fold.Count ? fold[place].Exit : null).ToArray();
            var named = place < finished.Count ? finished[place] : default;

            proposals.Add(new LoopProposalRead(
                family,
                ProposalName(rank),
                named.Exit is null ? null : "exit: " + named.Exit.Words,
                current,
                LoopProcedures.Risks,
                walks.Concat([own]).SelectMany(one => one).Select(one => one.Trade.Listing.Cap).DefaultIfEmpty(0).Max(),
                [.. read.Folds.Select((fold, at) => (fold, chosen[at] is { } exit ? "exit: " + exit.Words : null))],
                named.Exit is null ? 0 : chosen.Count(exit => exit?.Number == named.Exit.Number),
                LoopProcedures.Evidence(read.Folds, read.Calendar, [.. chosen.Select(exit => exit is null ? null : Units(walks[exit.Number - 1]))], Units(own)))
            {
                Finding = named.Exit is null ? null : PathAutopsy.Finding(figures, named.Exit, ownFinished, named.Edge),
                Change = named.Exit is null ? null : LoopChange.OfHooks(new Dictionary<string, double>(StringComparer.Ordinal) { [RuleHooks.ExitParameter] = named.Exit.Number }),
                Reference = LoopProcedures.Reference(read, Units(own)),
            });
        }

        return (proposals, figures);
    }

    // The sector heavyweights' two exits of the menu, a holding also sold at a close under its 200-day average and a
    // rebalance each week, each a change to the setting the rule today holds at, walked by the book's own walk over the
    // whole history and ranked in each fold above the rule's own on what ended before its year, a book's months its unit.
    public static IReadOnlyList<LoopProposalRead> Heavyweights(LoopRead read, HeavyweightLay lay, Action<string> progress)
    {
        var current = read.Index == WalkForwardTester.LargeIndex ? HeavyweightSweep.Frozen : IndexHeavyweights.Provisional;
        (HeavyweightSetting Setting, string Words)[] menu =
        [
            (current with { Exit = HeavyweightExit.Both }, "a holding also sold at a close under its 200-day average"),
            (current with { Period = HeavyweightPeriod.Week }, "rebalanced each week"),
        ];

        progress(FormattableString.Invariant($"walking the heavyweights on the {DecisionCards.NameOf(read.Index)} under their own exit and the menu's two"));

        var own = lay.BookOf(current, "the rule today");
        var books = menu.Where(one => one.Setting != current).Select(one => (one.Words, Book: lay.BookOf(one.Setting, one.Words))).ToArray();

        HeavyweightFigures Learned(LoopFold fold, HeavyweightBook book) =>
            HeavyweightSweep.Figures(book.Setting.Key, new FoldView<HeavyweightTrade>(fold, book.Costed, trade => read.Calendar[trade.Entry], trade => trade.End is { } end ? read.Calendar[end] : null).Learning);

        IReadOnlyList<(int At, double Edge)> Ranked(LoopFold fold)
        {
            var (trades, years) = LoopProcedures.Floors(read.LearningYears(fold));
            var ownEdge = Learned(fold, own).Edge;

            return
            [
                .. books
                    .Select((one, at) => (At: at, Figures: Learned(fold, one.Book)))
                    .Where(one => one.Figures.Edge is { } edge && one.Figures.Trades >= trades && one.Figures.YearsBeating >= years && (ownEdge is null || edge > ownEdge))
                    .OrderByDescending(one => one.Figures.Edge)
                    .ThenBy(one => one.At)
                    .Select(one => (one.At, one.Figures.Edge!.Value)),
            ];
        }

        var ranked = read.Folds.Select(Ranked).ToArray();
        var finished = Ranked(read.AllFinished);
        var ownFinished = Learned(read.AllFinished, own).Edge ?? 0;
        var proposals = new List<LoopProposalRead>();

        for (var rank = 1; rank <= books.Length; rank++)
        {
            var place = rank - 1;
            int?[] chosen = [.. ranked.Select(fold => place < fold.Count ? fold[place].At : (int?)null)];
            var named = place < finished.Count ? finished[place] : ((int At, double Edge)?)null;

            proposals.Add(new LoopProposalRead(
                HeavyweightRule.Name,
                ProposalName(rank),
                named is { } exit ? "exit: " + books[exit.At].Words : null,
                RuleReplay.HeavyweightWords(current),
                LoopProcedures.Points,
                BookMonths.LongestMonth,
                [.. read.Folds.Select((fold, at) => (fold, chosen[at] is { } choice ? "exit: " + books[choice].Words : null))],
                named is { } best ? chosen.Count(choice => choice == best.At) : 0,
                LoopProcedures.BookEvidence(read.Folds, read.Calendar, [.. chosen.Select(choice => choice is { } at ? books[at].Book.Months : null)], own.Months))
            {
                Finding = named is { } found
                    ? FormattableString.Invariant($"{books[found.At].Words} read {Core.SignedFigure.Of(found.Edge * 100, "0.00")} points a holding on the years it learned on against the rule's own {Core.SignedFigure.Of(ownFinished * 100, "0.00")}")
                    : null,
                Change = named is { } kept ? new LoopChange(null, books[kept.At].Book.Setting.Key, null, LoopChange.NoHooks) : null,
                Reference = LoopProcedures.Reference(read, own),
            });
        }

        return proposals;
    }

    // A rule's trades over the listings it is handed under an exit, or its own where none is given, each result after its
    // round trip and against the same plan under the same exit on every member that session.
    // From 21.3 a listing a skip names is not bought, its place on the night spent and its stock left free, as the record
    // command replays the drift's open floor; with no skip the walk is the family's own. From the January pin move the walk
    // keeps the picks a night the rule states, five where it states none.
    public static IReadOnlyList<Walked> Walk(LoopRead read, FamilySweepRunner.Adapter adapter, double[][] closes, IReadOnlyList<FamilyListing> listings, ExitChoice? exit, Func<FamilyListing, bool>? skip = null, int perNight = FamilySweep.PerNight)
    {
        var tickers = read.Series.Select(one => one.Name.Ticker).ToArray();
        var ended = new Dictionary<(int Name, int Session), (int Sessions, string End)>();

        // From 19.10 each trade and its benchmark are bought at the next session's open, from 21.14 each trade a close's
        // signal ends is sold at the open after that close, and from 21.17 the benchmark's members are sold the same way.
        var fills = new OpenFills(read.Series, read.Members);

        // A trade the paper accounts would refuse is left out of every walk the tester makes.
        // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
        (double? Result, int Sessions) Exit(FamilyListing listing)
        {
            if (RefusedTrades.AtTheOpen(read.Series[listing.Name], listing))
            {
                ended[(listing.Name, listing.Session)] = (0, RefusedTrades.End);

                return (null, 0);
            }

            if (exit is null)
            {
                var walked = fills.Exit(adapter.Exit(listing), listing);

                ended[(listing.Name, listing.Session)] = (walked.Sessions, string.Empty);

                return walked;
            }

            var outcome = Replayed(read.Series, closes, listing, exit);

            ended[(listing.Name, listing.Session)] = (outcome.Sessions, outcome.End);

            return fills.Exit((outcome.Result, outcome.Sessions), listing, outcome.End, exit);
        }

        double Benchmark(FamilyListing listing) => fills.Benchmark(exit is null ? adapter.Benchmark(listing) : MenuBenchmark(read, closes, listing, exit), listing, exit);

        int YearOf(int session) => read.YearOf(session);

        var trades = skip is null
            ? FamilySweep.Walk(listings, tickers, YearOf, Exit, Benchmark, perNight)
            : RuleReplay.WalkSkippingAtTheOpen(listings, tickers, YearOf, Exit, Benchmark, skip, perNight: perNight);

        return
        [
            .. trades.Select(trade =>
            {
                var listing = trade.Listing;
                var (sessions, end) = ended[(listing.Name, listing.Session)];
                var costed = trade.Result is { } result
                    ? trade with { Result = result - IndexSweepRunner.CostInRisk(read.Series[listing.Name], listing, result, read.Companies, 1) }
                    : trade;

                return new Walked(listing.Session, trade.Result is null ? null : listing.Session + sessions, costed, end);
            }),
        ];
    }

    // From 23.10 a rule's trades over the listings it is handed under the plan it states, five a night with one open trade a
    // stock as its own walk keeps them: each listing's order placed from its stock's series on its session as the night places
    // it, filled where its level trades within its window and sold where the plan sells, its result in the rule's own risk at
    // its close after its round trip; one never filled holding its stock through its window with no result; each against the
    // same plan on every member that session, each bought at its own next open. A listing a skip names is not bought.
    // see: At phase 23's restart each price family's live rule takes the plan its long test recommends where it beats today's plan from 2019 above the ruled benchmark, today's plan kept beside it as a variant
    // On the operator's ruling of 2026-11-14, under an exit of the menu each listing is bought as the plan buys it and sold by
    // the exit in place of the plan's sale, against the same exit on every member that session bought at its next open.
    public static IReadOnlyList<Walked> WalkPlanned(LoopRead read, PlannedListings planned, IReadOnlyList<FamilyListing> listings, Func<FamilyListing, bool>? skip = null, ExitChoice? under = null, int perNight = FamilySweep.PerNight)
    {
        var tickers = read.Series.Select(one => one.Name.Ticker).ToArray();

        int YearOf(int session) => read.YearOf(session);

        (double? Result, int Sessions, string End) Of(FamilyListing listing) => under is null ? planned.Of(listing) : planned.Under(listing, under);

        (double? Result, int Sessions) Exit(FamilyListing listing)
        {
            var (result, sessions, _) = Of(listing);

            return (result, sessions);
        }

        Func<FamilyListing, double> benchmark = planned.Benchmark;

        if (under is not null)
        {
            var fills = new OpenFills(read.Series, read.Members);
            var closes = read.Series.Select(one => one.Bars.Select(bar => Statistic.FromPrice(bar.Close)).ToArray()).ToArray();

            benchmark = listing => fills.Benchmark(MenuBenchmark(read, closes, listing, under), listing, under);
        }

        var trades = skip is null
            ? FamilySweep.Walk(listings, tickers, YearOf, Exit, benchmark, perNight)
            : RuleReplay.WalkSkippingAtTheOpen(listings, tickers, YearOf, Exit, benchmark, skip, perNight: perNight);

        return
        [
            .. trades.Select(trade =>
            {
                var listing = trade.Listing;
                var (_, sessions, end) = Of(listing);
                var costed = trade.Result is { } result
                    ? trade with { Result = result - IndexSweepRunner.CostInRisk(read.Series[listing.Name], listing, result, read.Companies, 1) }
                    : trade;

                return new Walked(listing.Session, trade.Result is null ? null : listing.Session + sessions, costed, end);
            }),
        ];
    }

    // A listing's trade replayed under an exit of the menu from its plan's own prices, from 21.18 each session's open and
    // high beside its close for the standing target.
    public static SetupOutcome Replayed(IReadOnlyList<SweepSeries> series, double[][] closes, FamilyListing listing, ExitChoice exit) =>
        ExitMenu.Replay(
            closes[listing.Name],
            listing.Bar,
            new SetupAnchor(DateOnly.MinValue, listing.Entry, listing.Stop, listing.Trails ? null : listing.Target, listing.Trails ? listing.Trail : null, listing.Cap, listing.Move > 0 ? (listing.Entry - listing.Stop) / listing.Move : null),
            listing.Move,
            exit,
            SeriesPrices.Opens(series)[listing.Name],
            SeriesPrices.Highs(series)[listing.Name]);

    // The same plan entered on every member that session under the same exit of the menu.
    public static double MenuBenchmark(LoopRead read, double[][] closes, FamilyListing listing, ExitChoice exit) =>
        ExitMenu.Benchmark(
            closes,
            read.Members.Names[listing.Session],
            read.Members.Bars[listing.Session],
            (name, bar) => read.Series[name].Atr[bar],
            (listing.Entry - listing.Stop) / listing.Move,
            listing.Trails ? null : (listing.Target - listing.Entry) / (listing.Entry - listing.Stop),
            listing.Trails ? listing.Trail / (listing.Entry - listing.Stop) : null,
            listing.Cap,
            exit,
            SeriesPrices.Opens(read.Series),
            SeriesPrices.Highs(read.Series)).Average;

    // A finished trade's closes from its buy to its end, its stop read as where it ended where the walk named none.
    internal static TradePath Path(LoopRead read, double[][] closes, Walked trade)
    {
        var listing = trade.Trade.Listing;
        var series = closes[listing.Name];
        var sessions = trade.Exit!.Value - listing.Session;
        var path = series[listing.Bar..Math.Min(series.Length, listing.Bar + sessions + 1)];
        var last = path[^1];
        var end = trade.End.Length > 0
            ? trade.End
            : last < listing.Stop ? SetupEnds.Stop : !listing.Trails && last >= listing.Target ? SetupEnds.Target : SetupEnds.Cap;

        return new TradePath(path, listing.Entry, listing.Entry - listing.Stop, end);
    }
}
