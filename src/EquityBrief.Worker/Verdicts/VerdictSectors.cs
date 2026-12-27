using System.Collections.Concurrent;
using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Swings;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// The plan a pick was bought on, as the benchmark enters it on every member: the session it was listed on in the walk's own
// calendar, its stop in its stock's typical moves, its reward against risk or its trail in typical moves, its time limit, and
// where it buys and sells.
public sealed record VerdictPlace(int Session, double StopMoves, double? Reward, double? Trail, int Cap, PlanCombination Combination)
{
    // The family whose rule placed the pick's order at its plan's own price, so every member is given the same order and waits for
    // its own; none for a pick of a rule stating no plan, whose members are bought at their own next open.
    // see: A price strategy's picks over past years are judged beside the same waiting order placed on every other stock of its index
    public string? Waits { get; init; }
}

// A pick against its sector: its sector on its night, how many other members of the sector held a result under the same
// plan, their mean, and the mean the same walk reads over every member, the benchmark's own.
public sealed record VerdictSectorRead(string? Sector, int Others, double? SectorMean, double? EveryMean);

// A half's same-sector line: its closed picks held against their sector's other members, those whose sector held no other
// member that night and those with no sector read, counted apart and left out; the mean result less the sector's mean, and
// over the same picks the mean result less every member's, so the two are read on the same picks.
public sealed record VerdictSector(int Picks, int Lone, int NoSector, double? Edge, double? EveryEdge, string? Why = null);

// A pick's close-to-close move from the night that listed it to the session it ended, the middle of every other member's move
// over the same two closes, how many members that is, and whether the pick rose more, a tie not.
public sealed record VerdictPicking(double Move, double? Middle, int Others, bool? Beat);

// A half's picking line: its closed picks read against the middle member, those that beat it, and their share.
public sealed record VerdictPickingLine(int Picks, int Beat, double? Share);

// Each stock's sector on a session as the sector splits read it: its industry heading in its index's fund schedules at the
// newest quarter end on or before the session, the first where the session is before every one, through the schedules' end,
// read through the stated map; and its filed GICS sector after.
// see: The same-sector comparison buys the same plan on the index's other stocks of the pick's sector that night
public sealed class VerdictSectorMap(IReadOnlyDictionary<string, List<(DateOnly Period, string Heading)>> headings, IReadOnlyDictionary<string, string> filed)
{
    public static VerdictSectorMap Empty { get; } = new(new Dictionary<string, List<(DateOnly, string)>>(), new Dictionary<string, string>());

    public string? On(string ticker, DateOnly day)
    {
        if (day > SectorMap.SchedulesThrough)
        {
            return GicsSectors.On(ticker, filed.GetValueOrDefault(ticker), day);
        }

        if (!headings.TryGetValue(ticker, out var held) || held.Count == 0)
        {
            return null;
        }

        var at = held.FindLastIndex(one => one.Period <= day);

        return SectorMap.AsItStood(held[at < 0 ? 0 : at].Heading, day);
    }

    // An index's headings and every filed sector, the companies pull's and then a fetch's, the newest winning.
    public static async Task<VerdictSectorMap> ReadAsync(SqliteConnection connection, string index, CancellationToken cancellation)
    {
        var headings = new Dictionary<string, List<(DateOnly Period, string Heading)>>(StringComparer.Ordinal);
        var filed = new Dictionary<string, string>(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT period, ticker, industry FROM long_holding WHERE index_code = $index AND ticker IS NOT NULL AND industry IS NOT NULL ORDER BY period;";
            command.Parameters.AddWithValue("$index", index);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var period = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                (headings.TryGetValue(reader.GetString(1), out var list) ? list : headings[reader.GetString(1)] = []).Add((period, reader.GetString(2)));
            }
        }

        foreach (var query in new[] { "SELECT ticker, sector FROM pulled_company WHERE sector IS NOT NULL ORDER BY pull;", "SELECT ticker, sector FROM company WHERE sector IS NOT NULL ORDER BY fetched_at;" })
        {
            await using var command = connection.CreateCommand();
            command.CommandText = query;
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                filed[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return new VerdictSectorMap(headings, filed);
    }
}

// The same plan walked on every member of the index on a pick's night, each in its own typical moves, its stop and its sale placed
// as the plan places them on the pick, as the benchmark walks every member: over a long read each given the pick's own order,
// which waits for its own price, and elsewhere each bought at its own next open; each member's result kept with its sector so
// the pick's own sector's other members can be read apart.
// see: The same-sector comparison buys the same plan on the index's other stocks of the pick's sector that night
public sealed class VerdictSectors(IReadOnlyList<SweepSeries> series, IReadOnlyList<DateOnly> calendar, Func<int, IEnumerable<(int Name, int Bar)>> membersOn, VerdictSectorMap map, LoopRead? over = null)
{
    readonly DateOnly[] days = [.. calendar];
    readonly ConcurrentDictionary<int, (double[] Closes, double[] Opens, double[] Rsi)> prices = new();
    readonly ConcurrentDictionary<(int Session, double StopMoves, double? Reward, double? Trail, int Cap, PlanCombination Combination, string? Waits), (string Ticker, string? Sector, double? Result)[]> walked = new();
    readonly ConcurrentDictionary<(PlanCombination Combination, string Family), PlannedListings> orders = new();

    // The members a walker holds on a session: every stock with a bar on it that is a member that day.
    public static VerdictSectors OverWalker(IReadOnlyList<SweepSeries> series, IReadOnlyList<DateOnly> calendar, VerdictSectorMap map) =>
        new(series, calendar, session => Enumerable.Range(0, series.Count)
            .Select(name => (Name: name, Bar: IndexNightRead.BarOf(series[name], session)))
            .Where(member => member.Bar >= 0 && series[member.Name].Name.MemberOn(calendar[session])), map);

    // The members a long read holds on a session, as its benchmark reads them.
    public static VerdictSectors OverRead(LoopRead read, VerdictSectorMap map) =>
        new(read.Series, read.Calendar, session => session < 0 || session >= read.Members.Names.Length
            ? []
            : read.Members.Names[session].Zip(read.Members.Bars[session], (name, bar) => (name, bar)), map, read);

    // A pick against the same plan on every other member of its sector that night.
    public VerdictSectorRead Of(string ticker, VerdictPlace place)
    {
        if (place.Session < 0 || place.Session >= calendar.Count)
        {
            return new VerdictSectorRead(null, 0, null, null);
        }

        var members = walked.GetOrAdd((place.Session, place.StopMoves, place.Reward, place.Trail, place.Cap, place.Combination, place.Waits), key =>
        {
            var held = membersOn(key.Session).ToArray();
            var results = new (string Ticker, string? Sector, double? Result)[held.Length];

            Parallel.For(0, held.Length, at =>
            {
                var ticker = series[held[at].Name].Name.Ticker;

                results[at] = (ticker, map.On(ticker, calendar[key.Session]), ResultOf(held[at].Name, held[at].Bar, place));
            });

            return results;
        });
        var sector = map.On(ticker, calendar[place.Session]);
        var others = sector is null ? [] : members.Where(member => member.Sector == sector && !string.Equals(member.Ticker, ticker, StringComparison.Ordinal)).Select(member => member.Result).ToArray();

        return new VerdictSectorRead(
            sector,
            others.Count(Counts),
            PlanPoints.BenchmarkOf(others),
            PlanPoints.BenchmarkOf(members.Select(member => member.Result)));
    }

    static bool Counts(double? result) => result is { } held && Math.Abs(held) <= LongLedger.OutlyingRisks;

    // A book's holding against its sector's other members on the session it was bought, each held in an equal amount from that
    // session's close to the close of the session it was sold on: their mean change, a share of what each cost.
    public VerdictSectorRead Holding(string ticker, DateOnly bought, DateOnly sold)
    {
        var session = Index(bought);
        var ended = Index(sold);

        if (session < 0 || ended < session)
        {
            return new VerdictSectorRead(null, 0, null, null);
        }

        var sector = map.On(ticker, bought);
        var changes = new List<double>();

        foreach (var (name, bar) in membersOn(session))
        {
            var one = series[name];

            if (sector is null || string.Equals(one.Name.Ticker, ticker, StringComparison.Ordinal) || map.On(one.Name.Ticker, bought) != sector
                || IndexNightRead.BarOf(one, ended) is not (>= 0 and var last))
            {
                continue;
            }

            var from = Statistic.FromPrice(one.Bars[bar].Close);
            var to = Statistic.FromPrice(one.Bars[last].Close);

            if (from > 0 && double.IsFinite(to))
            {
                changes.Add((to / from) - 1);
            }
        }

        return new VerdictSectorRead(sector, changes.Count, changes.Count > 0 ? changes.Average() : null, null);
    }

    int Index(DateOnly day) => Math.Max(-1, Array.BinarySearch(days, day));

    // The members on a night, each with its sector as it stood that night; none on a night the calendar does not hold.
    public IReadOnlyList<(string Ticker, string? Sector)> MembersOn(DateOnly night) =>
        Index(night) is >= 0 and var session
            ? [.. membersOn(session).Select(member => (series[member.Name].Name.Ticker, map.On(series[member.Name].Name.Ticker, night)))]
            : [];

    // A pick against the middle member: its move and every other member's of the index on the night, each from that night's
    // close to the close of the session the pick ended; none where the pick holds no close on either.
    // see: Picking against trading counts the picks that rose more than the index's middle stock over the days held
    public VerdictPicking? Picking(string ticker, DateOnly listed, DateOnly ended)
    {
        var session = Index(listed);
        var last = Index(ended);

        if (session < 0 || last < session)
        {
            return null;
        }

        double? own = null;
        var others = new List<double>();

        foreach (var (name, bar) in membersOn(session))
        {
            if (Move(series[name], bar, last) is not { } move)
            {
                continue;
            }

            if (string.Equals(series[name].Name.Ticker, ticker, StringComparison.Ordinal))
            {
                own = move;
            }
            else
            {
                others.Add(move);
            }
        }

        if (own is not { } held)
        {
            return null;
        }

        var middle = Median(others);

        return new VerdictPicking(held, middle, others.Count, middle is { } line ? held > line : null);
    }

    static double? Move(SweepSeries one, int bar, int last)
    {
        if (IndexNightRead.BarOf(one, last) is not (>= 0 and var ended))
        {
            return null;
        }

        var from = Statistic.FromPrice(one.Bars[bar].Close);
        var to = Statistic.FromPrice(one.Bars[ended].Close);

        return from > 0 && double.IsFinite(to) ? (to / from) - 1 : null;
    }

    // The middle of a list, the mean of the two middle values where it holds an even count; none where it holds none.
    public static double? Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        var sorted = values.Order().ToArray();
        var half = sorted.Length / 2;

        return sorted.Length % 2 == 1 ? sorted[half] : (sorted[half - 1] + sorted[half]) / 2;
    }

    // The half's picking line over its closed picks read against the middle member.
    public static VerdictPickingLine PickingOver(IReadOnlyList<(VerdictPick Pick, VerdictPicking? Read)> picks)
    {
        var read = picks.Where(one => VerdictBetas.Closed(one.Pick) && one.Read is { Beat: not null }).ToArray();
        var beat = read.Count(one => one.Read!.Beat == true);

        return new VerdictPickingLine(read.Length, beat, read.Length > 0 ? 1.0 * beat / read.Length : null);
    }

    // One member's result as the pick's benchmark reads it: under the pick's own waiting order where the walk's comparison placed it
    // on every member, and otherwise bought at its own next open.
    double? ResultOf(int name, int bar, VerdictPlace place) =>
        over is { } read && place.Waits is { } family
            ? orders.GetOrAdd((place.Combination, family), key => new PlannedListings(read, key.Combination, key.Family)).OfMember(name, bar, (place.Session, place.StopMoves, place.Reward, place.Trail, place.Cap))
            : Result(name, bar, place);

    // One member's result under the plan, in the risk the plan sets on it: none where it reads no typical move.
    double? Result(int name, int bar, VerdictPlace place)
    {
        var one = series[name];
        var typical = one.Atr[bar];

        if (!(typical > 0))
        {
            return null;
        }

        var (closes, opens, rsi) = prices.GetOrAdd(name, _ =>
        {
            double[] shut = [.. one.Bars.Select(held => Statistic.FromPrice(held.Close))];

            return (shut, [.. one.Bars.Select(held => Statistic.FromPrice(held.Open))], PlanPoints.RsiOf(shut));
        });
        var combination = place.Combination;
        var zone = combination.Stop == PlanPoints.ZoneStop ? PlanPoints.Zones.ToList().IndexOf(combination.Entry) : -1;
        var close = closes[bar];
        var risk = place.StopMoves * typical;
        var levels = zone >= 0 || combination.Stop == PlanPoints.NearerStop || combination.Exit == PlanPoints.FirstBand || combination.Exit == PlanPoints.StagedSales ? PlanTrades.LevelsAt(one, bar) : null;

        double? StopAt(double fill) => combination.Stop == PlanPoints.RuleStop ? close - risk
            : zone >= 0 ? (levels!.Zones.Count > zone ? levels.Zones[zone].Stop : null)
            : PlanPoints.StopOf(combination.Stop, fill, close - risk, combination.Stop == PlanPoints.NearerStop ? PlanPoints.ZoneUnder(levels!.Zones, close)?.Stop : null, typical);

        PlanSale? Own(double fill) => combination.Exit switch
        {
            PlanPoints.RuleSale => place.Trail is { } moves ? new PlanSale(null, moves * typical, [])
                : place.Reward is { } reward ? new PlanSale(close + (reward * risk), null, [])
                : PlanPoints.DipSale,
            PlanPoints.FirstBand => new PlanSale(levels!.Bands.Where(edge => edge > fill).Order().Cast<double?>().FirstOrDefault(), null, []),
            PlanPoints.StagedSales => new PlanSale(null, null, levels!.Staged),
            _ => new PlanSale(null, null, []),
        };

        var swings = one.Swings;
        var confirmed = one.Confirmed[bar];
        var session = one.Bars[bar].Session;
        TurnedDown? TurnedDownAt(double price) => TakeProfit.NearestAbove(price, swings, confirmed, session);

        PlanSale? SaleAt(double fill) =>
            Own(fill) is { } sale && combination.TakeProfit is { } multiple && StopAt(fill) is { } placed
                ? TakeProfit.Shaped(sale, fill, placed, TurnedDownAt, multiple, combination.Placing, combination.Half, combination.Thirds, combination.KeepLast)
                : Own(fill);

        return PlanPoints.MemberResult(closes, opens, bar, risk, StopAt, SaleAt, combination.CapOf(place.Cap), rsi);
    }

    // The half's line over its closed picks: each read against its sector, a pick with no sector or a lone one counted apart.
    public static VerdictSector Over(IReadOnlyList<(VerdictPick Pick, VerdictSectorRead? Read)> picks, string? why = null)
    {
        if (why is not null)
        {
            return new VerdictSector(0, 0, 0, null, null, why);
        }

        var closed = picks.Where(one => VerdictBetas.Closed(one.Pick) && one.Read is not null).ToArray();
        var noSector = closed.Count(one => one.Read!.Sector is null);
        var lone = closed.Count(one => one.Read!.Sector is not null && one.Read.SectorMean is null);
        var held = closed.Where(one => one.Read!.SectorMean is not null).ToArray();
        var every = held.Where(one => one.Read!.EveryMean is not null).ToArray();

        return new VerdictSector(
            held.Length,
            lone,
            noSector,
            held.Length > 0 ? held.Average(one => one.Pick.Result!.Value - one.Read!.SectorMean!.Value) : null,
            every.Length > 0 && every.Length == held.Length ? every.Average(one => one.Pick.Result!.Value - one.Read!.EveryMean!.Value) : null);
    }
}
