using EquityBrief.Core.Cards;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Worker.SharedAccounts;

// One way of handing out short cash over one half: what the account came to, what it would have ended with at more cost a trade, and
// how many of the draws by chance it ended above.
public sealed record SharedWay(string Way, SharedFigures Figures, decimal AtMoreCost, int AboveDraws);

// One strategy alone over one half, its own best pick first under the shared account's rules of the day, beside its own past
// account; or why it was not walked.
public sealed record SharedAlone(string Family, DateOnly? From, decimal? End, int? Trades, decimal? Known, string? Why);

// One half of an index's shared account: its first and last session, the index's fund over them, each way, the draws' ends from the
// lowest up, each strategy alone, and the way chosen walked without the four strategies whose prices were also chosen from 2019.
public sealed record SharedHalfResult(
    string Half,
    DateOnly From,
    DateOnly To,
    decimal FundEnd,
    double? FundGainAYear,
    VerdictFall? FundFall,
    IReadOnlyList<SharedWay> Ways,
    IReadOnlyList<decimal> Draws,
    IReadOnlyList<SharedAlone> Alone,
    SharedFigures? WithoutFour);

// The chance that luck alone would have done as well for one way, none where the years hold too few blocks to read it.
public sealed record SharedChance(string Way, double? Chance, int Blocks);

// One order the shared account was offered, as the list of its trades draws it.
public sealed record SharedRow(string Half, string Way, bool Chosen, string Strategy, string Ticker, string? Industry, DateOnly Listed, DateOnly Bought, DateOnly? Sold, decimal Buy, decimal? Sale, long Shares, decimal? Made, decimal Worth, string? PassedOver);

// An index's shared account worked from its file of picks: the way chosen on the years to 2018 and whether the two ways were too
// close to tell apart, the chance of luck of each way over every year, the halves, the orders offered, and what each check found.
public sealed record SharedResult(
    string Index,
    string Fund,
    DateOnly Through,
    string Chosen,
    bool TooClose,
    double PairsAsFarApart,
    IReadOnlyList<SharedChance> Luck,
    IReadOnlyList<SharedHalfResult> Halves,
    IReadOnlyList<SharedRow> Rows,
    IReadOnlyList<string> Faults);

// The shared account of one index walked from its file of picks, reading nothing else.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
// see: Both ways of handing out short cash are shown from 2019, and where the years to 2018 can't tell them apart the strategies take turns
public static class SharedResults
{
    // More cost a trade than the past results already carry, as a share of its buy, half at the buy and half at the sale.
    public const decimal MoreCost = 0.003m;

    // The strategies whose buying or selling prices were also chosen on the years from 2019.
    public static IReadOnlyList<string> PricesChosenLate { get; } = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, HeavyweightRule.Name];

    // An account's trades add up to its gain, and one walk comes out at another, within this.
    const decimal Cent = 0.01m;

    public static AccountSettings Account => VerdictSums.Account;

    static readonly SharedCash[] Ways = [SharedCash.Turns, SharedCash.Rise];

    // The orders of one half, each strategy's by its place among the turns, with the picks they were made from.
    internal sealed class Laid(SharedPicks picks, string half)
    {
        readonly Dictionary<(int Strategy, string Ticker, DateOnly Session), decimal> closes = [];
        readonly Dictionary<PaperTrade, SharedPick> from = new(ReferenceEqualityComparer.Instance);

        public IReadOnlyList<DateOnly> Sessions { get; private set; } = [];

        public IReadOnlyList<SharedOrder> Orders { get; private set; } = [];

        public IReadOnlyList<SharedOrder> Dearer { get; private set; } = [];

        public Laid Read()
        {
            var orders = new List<SharedOrder>();
            var dearer = new List<SharedOrder>();
            var sessions = new SortedSet<DateOnly>();

            foreach (var strategy in picks.Strategies)
            {
                var place = Place(strategy.Family);

                foreach (var one in strategy.Halves.Where(one => one.Half == half))
                {
                    sessions.UnionWith(one.Sessions);

                    foreach (var (ticker, held) in one.Closes)
                    {
                        foreach (var close in held)
                        {
                            closes[(place, ticker, close.Session)] = close.Close;
                        }
                    }

                    foreach (var pick in one.Picks)
                    {
                        if (pick.Trade() is { } trade)
                        {
                            from[trade] = pick;
                            orders.Add(OrderOf(trade, place, pick));
                            dearer.Add(OrderOf(pick.Trade(MoreCost)!, place, pick));
                        }
                    }
                }
            }

            (Sessions, Orders, Dearer) = ([.. sessions], orders, dearer);

            return this;
        }

        static SharedOrder OrderOf(PaperTrade trade, int place, SharedPick pick) =>
            new(trade, place, pick.Order ?? double.NaN, pick.ThenBy ?? double.NaN, pick.Rise, pick.Industry, pick.AtTheOpen, SellsAtTheClose: PaperAccount.SellsAtTheClose(trade)) { Reward = pick.Reward, Under = pick.Under };

        // The same orders with the holdings of the strategies named bought in so many parts a week apart, each an order of its own.
        // see: A monthly reshuffle bought in two or four parts a week apart is tested against buying it all on the day
        public IReadOnlyList<SharedOrder> InParts(int parts, IReadOnlyCollection<string> families)
        {
            var orders = new List<SharedOrder>();

            foreach (var strategy in picks.Strategies)
            {
                foreach (var pick in strategy.Halves.Where(one => one.Half == half).SelectMany(one => one.Picks))
                {
                    foreach (var one in families.Contains(strategy.Family, StringComparer.Ordinal) ? [pick, .. (pick.Later ?? []).Take(parts - 1)] : new[] { pick })
                    {
                        if (one.Trade() is { } trade)
                        {
                            from[trade] = one;
                            orders.Add(OrderOf(trade, Place(strategy.Family), one) with
                            {
                                Parts = families.Contains(strategy.Family, StringComparer.Ordinal) ? parts : 1,
                                ChosenOn = families.Contains(strategy.Family, StringComparer.Ordinal) ? pick.Listed : null,
                            });
                        }
                    }
                }
            }

            return orders;
        }

        public decimal? Close(SharedOrder order, DateOnly session) =>
            closes.TryGetValue((order.Strategy, order.Trade.Ticker, session), out var close) ? close : null;

        public SharedPick PickOf(SharedOrder order) => from[order.Trade];

        public SharedWalk Walk(SharedCash way, IReadOnlyList<SharedOrder>? orders = null, IReadOnlyList<DateOnly>? sessions = null, int seed = 0, SharedChecks? checks = null) =>
            SharedAccount.Walk(Account, orders ?? Orders, sessions ?? Sessions, Close, way, seed, checks);
    }

    static int Place(string family) => SharedPicks.Turns.ToList().IndexOf(family);

    public static SharedResult Of(SharedPicks picks, Action<string> progress)
    {
        var faults = new List<string>();
        var (early, late) = (new Laid(picks, VerdictHalf.Long).Read(), new Laid(picks, VerdictHalf.Recent).Read());
        var walks = new Dictionary<(string Half, SharedCash Way), SharedWalk>();
        var draws = new Dictionary<string, IReadOnlyList<decimal>>(StringComparer.Ordinal);

        foreach (var (half, laid) in new[] { (VerdictHalf.Long, early), (VerdictHalf.Recent, late) })
        {
            foreach (var way in Ways)
            {
                walks[(half, way)] = laid.Walk(way);
            }

            draws[half] = [.. SharedDraws.Ends(seed => laid.Walk(SharedCash.Chance, seed: seed).Value ?? Account.Size).Order()];
            progress(FormattableString.Invariant($"{SharedAccountTest.Verb}: {picks.Index}, {half}: {laid.Orders.Count} orders walked both ways and in {draws[half].Count} orders drawn by chance"));
        }

        decimal End(string half, SharedCash way) => walks[(half, way)].Value ?? Account.Size;

        var (turns, rise) = (End(VerdictHalf.Long, SharedCash.Turns), End(VerdictHalf.Long, SharedCash.Rise));
        var (chosen, tooClose) = SharedDraws.Chosen(turns, rise, draws[VerdictHalf.Long]);
        var halves = new List<SharedHalfResult>();
        var rows = new List<SharedRow>();

        foreach (var (half, laid) in new[] { (VerdictHalf.Long, early), (VerdictHalf.Recent, late) })
        {
            var ways = new List<SharedWay>();

            foreach (var way in Ways)
            {
                var walk = walks[(half, way)];
                var figures = SharedFigures.Of(walk, Account.Size, laid.Close);
                var made = SharedFigures.MadeBy(walk, laid.Close);

                if (Math.Abs(made.Sum(one => one.Made) - (figures.End - figures.Start)) >= Cent)
                {
                    faults.Add(FormattableString.Invariant($"{Words(way)}, {half}: its trades made ${made.Sum(one => one.Made):N2} and its account ${figures.End - figures.Start:N2}"));
                }

                ways.Add(new SharedWay(way.ToString(), figures, laid.Walk(way, laid.Dearer).Value ?? Account.Size, draws[half].Count(end => end < figures.End)));
                rows.AddRange(RowsOf(half, way, way == chosen, laid, walk, made));
            }

            var alone = Alone(picks, half, laid, faults);
            var fund = VerdictSums.FundValues(laid.Sessions, [.. picks.FundCloses.Select(one => (one.Session, one.Close))], Account.Size);
            SharedOrder[] rest = [.. laid.Orders.Where(order => !PricesChosenLate.Contains(SharedPicks.Turns[order.Strategy], StringComparer.Ordinal))];

            halves.Add(new SharedHalfResult(
                half,
                laid.Sessions.Count > 0 ? laid.Sessions[0] : default,
                laid.Sessions.Count > 0 ? laid.Sessions[^1] : default,
                fund.Count > 0 ? fund[^1].Value : 0m,
                fund.Count > 0 ? SharedFigures.YearGain(laid.Sessions, Account.Size, fund[^1].Value) : null,
                VerdictArithmetic.WorstFall(fund),
                ways,
                draws[half],
                alone,
                rest.Length == 0 ? null : SharedFigures.Of(laid.Walk(chosen, rest), Account.Size, laid.Close)));
        }

        return new SharedResult(
            picks.Index,
            picks.Fund,
            picks.Through,
            chosen.ToString(),
            tooClose,
            SharedDraws.PairsAsFarApart(draws[VerdictHalf.Long], Math.Abs(turns - rise)),
            Luck(picks, walks, early, late),
            halves,
            rows,
            faults);
    }

    // Each strategy alone: buying as its own account does, which must come out at its own past account, and as the shared account
    // does, its best pick first.
    static IReadOnlyList<SharedAlone> Alone(SharedPicks picks, string half, Laid laid, List<string> faults)
    {
        var alone = new List<SharedAlone>();

        foreach (var strategy in picks.Strategies)
        {
            var one = strategy.Halves.First(own => own.Half == half);

            if (one.Why is { } why)
            {
                alone.Add(new SharedAlone(strategy.Family, null, null, null, null, why));

                continue;
            }

            SharedOrder[] own = [.. laid.Orders.Where(order => order.Strategy == Place(strategy.Family))];
            var asBefore = laid.Walk(SharedCash.AsTheAccounts, own, one.Sessions);
            var walk = laid.Walk(SharedCash.Turns, own, one.Sessions);

            if (one.Known is { } known && (Math.Abs((asBefore.Value ?? 0m) - known) >= Cent || asBefore.Bought.Count() != one.KnownTrades))
            {
                faults.Add(FormattableString.Invariant($"{StrategyNames.Of(strategy.Family)}, {half}: walked as its own account it ended with ${asBefore.Value:N2} over {asBefore.Bought.Count()} trades and its own account with ${known:N2} over {one.KnownTrades}"));
            }

            alone.Add(new SharedAlone(strategy.Family, one.Sessions.Count > 0 ? one.Sessions[0] : null, walk.Value, walk.Bought.Count(), one.Known, null));
        }

        return alone;
    }

    // The chance of luck of each way over the years to 2018 and from 2019 together, the two read together as two tries.
    static IReadOnlyList<SharedChance> Luck(SharedPicks picks, Dictionary<(string Half, SharedCash Way), SharedWalk> walks, Laid early, Laid late)
    {
        var opens = early.Sessions.Concat(late.Sessions).DefaultIfEmpty(DateOnly.MaxValue).Min();
        DateOnly[] calendar = [.. picks.Calendar.Where(session => session >= opens)];

        IReadOnlyList<(int Listed, double Lead)> Units(SharedCash way) =>
        [
            .. new[] { (VerdictHalf.Long, early), (VerdictHalf.Recent, late) }.SelectMany(half => walks[(half.Item1, way)].Bought
                .Where(one => half.Item2.PickOf(one.Order).Lead is not null)
                .Select(one => (
                    Array.BinarySearch(calendar, half.Item2.PickOf(one.Order).Listed),
                    half.Item2.PickOf(one.Order).Lead!.Value * one.Shares / Statistic.FromPrice(one.Worth)))
                .Where(unit => unit.Item1 >= 0)),
        ];

        var chances = SharedLuck.Of([.. Ways.Select(Units)], calendar.Length - 1, picks.Strategies.Select(one => one.Cap).DefaultIfEmpty(0).Max());

        return [.. Ways.Select((way, at) => new SharedChance(way.ToString(), chances[at].Chance, chances[at].Blocks))];
    }

    static IEnumerable<SharedRow> RowsOf(string half, SharedCash way, bool chosen, Laid laid, SharedWalk walk, IReadOnlyList<(SharedTaken Taken, decimal Made)> made)
    {
        var dollars = new Dictionary<SharedTaken, decimal>(made.Select(one => KeyValuePair.Create(one.Taken, one.Made)), ReferenceEqualityComparer.Instance);

        return walk.Orders.Select(one => new SharedRow(
            half,
            way.ToString(),
            chosen,
            StrategyNames.Of(SharedPicks.Turns[one.Order.Strategy]),
            one.Order.Trade.Ticker,
            one.Order.Industry,
            one.Order.Trade.ListedOn,
            one.Order.Trade.Bought,
            one.Order.Trade.Ended,
            one.Order.Trade.Buy,
            one.Order.Trade.Sale,
            one.Shares,
            dollars.TryGetValue(one, out var sum) ? sum : null,
            one.Worth,
            one.Skipped));
    }

    public static string Words(SharedCash way) => way == SharedCash.Rise ? "The biggest 6-month riser first" : "The strategies take turns";
}
