using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Judge;

// One member's sessions from a night on, the night first: each session's date, open and close, as statistics, and its low,
// which an order at a range's ceiling fills by, none where it was not read.
public sealed record JudgeBars(IReadOnlyList<DateOnly> Sessions, double[] Opens, double[] Closes, double[]? Lows = null)
{
    // What carries a price on the night's shares onto the shares the bars are drawn on: the ratio of every split after the
    // night, one where none came.
    public double Splits { get; init; } = 1;

    // The dividends its stock paid, each a share on the shares the bars are drawn on; none where they were not read.
    // see: Paper trades count their dividends as the funds do
    public IReadOnlyList<(DateOnly On, decimal AShare)> Dividends { get; init; } = [];

    // The days its company began being bought out and stopped being so, as the reads before a buy told them; none where none was told.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    public IReadOnlyList<DealDay> Deals { get; init; } = [];

    // The session what is held of it is sold on since it left its index; none while it is a member.
    // see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
    public DateOnly? LeavesOn { get; init; }

    // A move read on the night's shares, as a pick's typical daily move is, on the shares the bars are drawn on.
    public double? OnTheseShares(double? move) => move is { } value && Splits != 1 ? value * Splits : move;
}

// A pick as its account places it: the trade where it was bought, and where it was not, the side of its range it opened on or that
// its company was being bought out, with the session that decided it; neither while it waits for its open or its order.
public sealed record JudgePlaced(PaperTrade? Trade, string? NotBought)
{
    public DateOnly? DecidedOn { get; init; }

    // The pick as something other than its plan ends it on a session: untouched where it was sold or decided before; bought by
    // nothing where it had not been bought by then; and otherwise sold at the price given, that session's open or its close, with
    // its half's sale kept where that came first, as a half sold at the open does of a close.
    public JudgePlaced EndedOn(DateOnly on, bool atTheClose, decimal price, string outcome, string notBought, IReadOnlyList<(DateOnly On, decimal AShare)> dividends)
    {
        if (Trade is not { } trade || trade.Bought >= on)
        {
            return DecidedOn < on ? this : new JudgePlaced(null, notBought) { DecidedOn = on };
        }

        if (trade.Ended <= on)
        {
            return this;
        }

        var half = trade.HalfSoldOn < on || (atTheClose && trade.HalfSoldOn == on) ? trade.HalfSale : null;

        return this with
        {
            Trade = trade with
            {
                Ended = on,
                Sale = half is { } sold ? (sold + price) / 2m : price,
                Outcome = outcome,
                EndedBy = null,
                GaveUpAt = null,
                StandsAt = null,
                HalfSoldOn = half is null ? null : trade.HalfSoldOn,
                HalfSale = half,
                RestSale = half is null ? null : price,
                Dividends = TradeDividends.Owed(trade.Bought, on, dividends),
            },
        };
    }
}

// What the median random account and its middle band stood at on a session.
public sealed record JudgeBand(DateOnly Session, decimal Low, decimal Median, decimal High);

// The AI stock picker's four accounts, walked by the core's one account function with the same money, sizing and costs: the
// rules', every live rule's trades on the three indices as Paper trading averages them; the judge's, each pick bought at
// the open after its night and walked under the plan it chose, its stop and take-profit set from the price it paid; random
// picks', as many members each night as the judge picked, each under a plan drawn from the same menu, by a seeded draw
// repeated 1,000 times and drawn as its median and the band 8 in 10 of them fall in; and the index held. Until the readings
// for every stock on every session stand, each of the judge's picks is read against the same plan bought on every member
// that night. No store holds a figure of any of them.
// see: The AI stock picker's picks set none of Tonight's buys before the monthly run of 2027-02-06, and nothing else of the picker waits for that run
// see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then
public static class JudgeAccounts
{
    public const int RandomDraws = 1000;

    // The middle band of the random accounts, the share of them in 100 below its low and below its high.
    public const int BandLow = 10;

    public const int BandHigh = 90;

    // Every plan the menu holds, a hold with a take-profit, the plans a random pick is drawn from.
    public static IReadOnlyList<(string Hold, string Shape)> Plans { get; } =
        [.. JudgeMenu.Holds.SelectMany(hold => JudgeMenu.Shapes.Select(shape => (hold.Words, shape)))];

    // A plan's sale from the price it buys at and its risk: the whole at the target, or half there and the rest on a
    // give-up price its risk behind the highest close; none off the menu.
    public static PlanSale? SaleOf(string hold, string shape, double fill, double risk)
    {
        if (JudgeMenu.HoldOf(hold) is null || !JudgeMenu.IsShape(shape) || !(risk > 0))
        {
            return null;
        }

        var target = fill + (Statistic.FromRatio(JudgeMenu.TargetRisks) * risk);

        return string.Equals(shape, JudgeMenu.Whole, StringComparison.Ordinal)
            ? new PlanSale(target, null, [])
            : new PlanSale(null, risk, []) { HalfAt = target };
    }

    // The risk a plan puts up on a member: its typical daily move times the hold's stop in moves.
    public static double? RiskOf(string hold, double? typicalMove) =>
        JudgeMenu.HoldOf(hold) is { } held && typicalMove is > 0 ? typicalMove.Value * held.StopMoves : null;

    // From the operator's answers of 2026-11-24 every picker version buys within a range from the night of 2026-11-24 on,
    // its picks of earlier nights bought at the open as they were: the provisional width, a ceiling half a typical daily move
    // above the last close and a floor 2 under it, on all three indices, until the widths test over every member on every
    // session replaces it.
    // see: Every picker version buys within the approved range from the night of 2026-11-24, the picks of earlier nights bought at the open as they were
    public static DateOnly RangedFrom { get; } = new(2026, 11, 24);

    public static RangeWidths Widths { get; } = new(0.5, 2);

    // Why a pick its range did not buy is not bought, as its card says it.
    public const string OpenedAbove = "it opened above its range and did not come back to it";

    public const string OpenedBelow = "it opened below its range";

    // The widths a pick of a night buys in, none before the range began.
    public static RangeWidths? WidthsOn(DateOnly night) => night >= RangedFrom ? Widths : null;

    // The range a pick buys in: none for a pick of a night before the range began, or where its last close or typical move
    // sets none.
    public static BuyRange? RangeOf(DateOnly night, decimal lastClose, double? typicalMove) =>
        WidthsOn(night) is { } widths && typicalMove is { } move ? BuyRanges.Of(Statistic.FromPrice(lastClose), move, widths) : null;

    // One pick as the account trades it: bought at the open of the session after its night, its stop its risk under the
    // price paid, sold as its plan's walk sells it, at most its hold's sessions; open where its walk has not ended; none
    // where no session after the night is held to buy at, or the plan places no trade. The round trip is read at the buy.
    public static PaperTrade? Trade(string ticker, int place, string hold, string shape, double? typicalMove, JudgeBars bars, Func<decimal, decimal?> roundTripAt) =>
        Placed(ticker, place, hold, shape, typicalMove, bars, roundTripAt).Trade;

    // One pick placed: with no widths bought at the open after its night; with widths bought in the range its night's close
    // and typical move set, an open inside it buying at the open, one above it an order at the ceiling for the order's
    // sessions, one under the floor nothing, the stop and take-profit from the price paid and the walk from the session it
    // filled; a pick its range did not buy names its side, and one whose open or order is still to come is neither.
    // A stop in typical daily moves stated apart takes the place of the hold's own. The typical move, read on the night's
    // shares, is carried onto the bars' shares, so a split after the night moves the range, the risk and the stop together.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public static JudgePlaced Placed(string ticker, int place, string hold, string shape, double? typicalMove, JudgeBars bars, Func<decimal, decimal?> roundTripAt, RangeWidths? widths = null, double? stopMoves = null) =>
        LeftItsIndex.Of(AsAMember(ticker, place, hold, shape, typicalMove, bars, roundTripAt, widths, stopMoves), bars);

    static JudgePlaced AsAMember(string ticker, int place, string hold, string shape, double? typicalMove, JudgeBars bars, Func<decimal, decimal?> roundTripAt, RangeWidths? widths, double? stopMoves)
    {
        typicalMove = bars.OnTheseShares(typicalMove);
        double? stated = null;

        if (stopMoves is { } moves && typicalMove is > 0)
        {
            stated = typicalMove.Value * moves;
        }

        if (bars.Sessions.Count < 2 || bars.Opens.Length < 2 || !(bars.Opens[1] > 0)
            || (stopMoves is null ? RiskOf(hold, typicalMove) : stated) is not { } risk || JudgeMenu.HoldOf(hold) is not { } held)
        {
            return new JudgePlaced(null, null);
        }

        var at = 1;
        var fill = bars.Opens[1];

        if (widths is { } width)
        {
            if (bars.Lows is not { } lows || BuyRanges.Of(bars.Closes[0], typicalMove!.Value, width) is not { } range)
            {
                return new JudgePlaced(null, null);
            }

            var filled = BuyRanges.FillOf(bars.Opens, lows, 0, range);

            if (filled.NotBought is { } side)
            {
                var decided = side == BuyRanges.Above ? BuyRanges.OrderSessions : 1;

                return BoughtOut(bars, decided) ?? new JudgePlaced(null, side) { DecidedOn = bars.Sessions[decided] };
            }

            if (filled.Fill is not { } got)
            {
                return BoughtOut(bars, BuyRanges.OrderSessions) ?? new JudgePlaced(null, null);
            }

            (at, fill) = (got.Bar, got.Price);
        }

        if (BoughtOut(bars, at) is { } refused)
        {
            return refused;
        }

        if (!(fill - risk > 0) || SaleOf(hold, shape, fill, risk) is not { } sale)
        {
            return new JudgePlaced(null, null);
        }

        var buy = Statistic.ToPrice(fill);
        var stop = Statistic.ToPrice(fill - risk);
        var outcome = PlanPoints.Walk(bars.Closes, bars.Opens, at, fill, fill - risk, sale, held.Sessions);
        var ended = outcome is { } done && at + done.Sessions < bars.Sessions.Count ? bars.Sessions[at + done.Sessions] : (DateOnly?)null;
        var halved = HalfOf(bars, at, fill - risk, sale, ended is null ? at + held.Sessions - 1 : at + outcome!.Sessions - 1);

        return new JudgePlaced(new PaperTrade(
            ticker,
            bars.Sessions[at],
            buy,
            stop,
            ended,
            ended is null ? null : Statistic.ToPrice(outcome!.Sold),
            roundTripAt(buy),
            place,
            Listed: bars.Sessions[0],
            Target: sale.Target is { } whole ? Statistic.ToPrice(whole) : Statistic.ToPrice(sale.HalfAt!.Value),
            Trail: sale.Trail is { } trail ? Statistic.ToPrice(trail) : null,
            Cap: held.Sessions)
        {
            EndedBy = ended is null ? null : outcome!.End,
            GaveUpAt = ended is not null && GaveUpAt(bars, at, at + outcome!.Sessions - 1, fill, fill - risk, sale, outcome.End) is { } level ? Statistic.ToPrice(level) : null,
            HalfSoldOn = halved is { } half ? bars.Sessions[half + 1] : null,
            HalfSale = halved is { } sold ? Statistic.ToPrice(bars.Opens[sold + 1]) : null,
            RestSale = halved is not null && ended is not null ? Statistic.ToPrice(bars.Opens[at + outcome!.Sessions]) : null,
            StandsAt = ended is null && StandsAt(bars, at, fill, fill - risk, sale) is { } stands ? Statistic.ToPrice(stands) : null,
            Dividends = TradeDividends.Owed(bars.Sessions[at], ended, bars.Dividends),
        }, null);
    }

    // A pick whose company was being bought out on a morning of its order, up to the session its order was decided on: the first such
    // morning ends it before that open. A trade bought already is none of them.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    static JudgePlaced? BoughtOut(JudgeBars bars, int decided)
    {
        for (var session = 1; session <= decided && session < bars.Sessions.Count && bars.Deals.Count > 0; session++)
        {
            if (StockDeals.StandsOn(bars.Deals, bars.Sessions[session]))
            {
                return new JudgePlaced(null, PickerNotBought.Buyout) { DecidedOn = bars.Sessions[session] };
            }
        }

        return null;
    }

    // The trailing price an open trade's next close is held to, as its walk holds it: its distance under the highest close since
    // the buy, where that stands over the stop the trade was placed with; none where it does not, and for a plan selling whole.
    // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
    static double? StandsAt(JudgeBars bars, int from, double fill, double stop, PlanSale sale) =>
        sale.Trail is { } distance && bars.Closes[from..].Append(fill).Max() - distance is var level && level > stop ? level : null;

    // The trailing price a trade's last close was under, as its walk reads it: the highest close from its buy to the session before,
    // less the distance it follows at, where that stood above its stop. Half sells two risks over the buy and the price follows
    // one behind, so it stands over the buy a half-sold trade's stop moves to. None for a plan with no trailing price, and for
    // one that ended any other way.
    static double? GaveUpAt(JudgeBars bars, int from, int last, double fill, double stop, PlanSale sale, string end)
    {
        if (sale.Trail is not { } distance || end is not (PlanPoints.Trailed or PlanPoints.Stopped))
        {
            return null;
        }

        var level = bars.Closes[from..last].Append(fill).Max() - distance;

        return level > stop ? level : null;
    }

    // Where a plan selling half at its take-profit sold its half, as its walk sells it: the first session from its fill to the
    // last its walk read whose close stands at or over the half's price, once its take-profit counts, with no close under its
    // stop before it; its half sold at the next open. None for any other plan, or where that open is not held.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public static int? HalfOf(JudgeBars bars, int from, double stop, PlanSale sale, int through)
    {
        if (sale.HalfAt is not { } half)
        {
            return null;
        }

        for (var session = from; session <= through && session + 1 < bars.Closes.Length && session + 1 < bars.Opens.Length; session++)
        {
            if (bars.Closes[session] < stop)
            {
                return null;
            }

            if (bars.Closes[session] >= half && session >= sale.TakeProfitFromBar)
            {
                return session;
            }
        }

        return null;
    }

    // The random accounts' trades: for each draw and each night the judge picked on, as many members as it picked, each
    // drawn without repeat from the night's members and each under a plan drawn from the menu, all from the one seed; a
    // member its plan places no trade on is drawn past, so a draw holds no more trades a night than the judge's count.
    public static IReadOnlyList<IReadOnlyList<PaperTrade>> Draws(
        IReadOnlyList<(DateOnly Night, int Count, IReadOnlyList<string> Members)> nights,
        Func<string, DateOnly, string, string, int, PaperTrade?> trade,
        int seed,
        int draws = RandomDraws)
    {
        var random = new Random(seed);
        var accounts = new List<IReadOnlyList<PaperTrade>>();

        for (var draw = 0; draw < draws; draw++)
        {
            var trades = new List<PaperTrade>();

            foreach (var (night, count, members) in nights)
            {
                var pool = members.ToArray();
                var taken = 0;

                for (var at = 0; at < pool.Length && taken < count; at++)
                {
                    var other = at + random.Next(pool.Length - at);

                    (pool[at], pool[other]) = (pool[other], pool[at]);

                    var (hold, shape) = Plans[random.Next(Plans.Count)];

                    if (trade(pool[at], night, hold, shape, taken + 1) is { } one)
                    {
                        trades.Add(one);
                        taken++;
                    }
                }
            }

            accounts.Add(trades);
        }

        return accounts;
    }

    // The random accounts' median and middle band on each session their walks share, each read off the accounts' values
    // sorted: the low below which a tenth of them stand, the median and the high below which nine tenths stand.
    public static IReadOnlyList<JudgeBand> Band(IReadOnlyList<PaperWalk> walks)
    {
        if (walks.Count == 0)
        {
            return [];
        }

        var sessions = walks[0].Values.Select(value => value.Session).ToArray();
        var bands = new List<JudgeBand>();

        for (var at = 0; at < sessions.Length; at++)
        {
            var values = walks.Where(walk => at < walk.Values.Count).Select(walk => walk.Values[at].Value).Order().ToArray();

            decimal At(int share) => values[(int)Math.Round(share / 100.0 * (values.Length - 1), MidpointRounding.AwayFromZero)];

            bands.Add(new JudgeBand(sessions[at], At(BandLow), At(50), At(BandHigh)));
        }

        return bands;
    }

    // The index held: the account's size grown by the fund's close over its close on the first session it holds, none
    // before then.
    public static IReadOnlyList<(DateOnly Session, decimal Value)> IndexHeld(decimal size, IReadOnlyList<DateOnly> sessions, Func<DateOnly, decimal?> fund)
    {
        var start = sessions.Select(fund).FirstOrDefault(close => close is > 0);

        return start is not { } first
            ? []
            : [.. sessions.Where(session => fund(session) is not null).Select(session => (session, size * fund(session)!.Value / first))];
    }

    // The rules' account: each index's averaged live rules' account given an equal share again, over the sessions every one
    // of them counts.
    public static AveragedWalk Rules(decimal size, IReadOnlyList<(string Index, PaperWalk Walk)> indices, IReadOnlyList<DateOnly> sessions, Func<DateOnly, decimal?>? fund = null) =>
        PaperAccount.Averaged(size, indices, sessions, fund);

    // A pick read against the same plan bought on every member that night: its own result in its risk less the mean of
    // the members', each bought at its own next open with its risk its own typical move times the hold's stop, one whose company
    // was being bought out that morning left out; none where the pick's walk has not ended or no member's has.
    public static double? AgainstEveryMember(double? pickResult, string hold, string shape, IEnumerable<(JudgeBars Bars, double? TypicalMove)> members)
    {
        if (pickResult is not { } own || JudgeMenu.HoldOf(hold) is not { } held)
        {
            return null;
        }

        var results = members.Where(member => BoughtOut(member.Bars, 1) is null).Select(member => RiskOf(hold, member.Bars.OnTheseShares(member.TypicalMove)) is { } risk
            ? PlanPoints.MemberResult(member.Bars.Closes, member.Bars.Opens, 0, risk, fill => fill - risk, fill => SaleOf(hold, shape, fill, risk), held.Sessions)
            : null);

        return PlanPoints.BenchmarkOf(results) is { } mean ? own - mean : null;
    }

    // A walked trade's result in the risk its plan put up, none while it is open.
    public static double? ResultOf(PaperTrade trade) =>
        trade.Sale is { } sale && trade.Stop is { } stop && trade.Buy > stop
            ? Statistic.FromRatio((sale - trade.Buy) / (trade.Buy - stop))
            : null;
}
