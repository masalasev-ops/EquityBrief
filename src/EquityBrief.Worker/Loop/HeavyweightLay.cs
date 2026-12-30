using System.Collections.Concurrent;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// One of the six settings' books over the whole history: its holdings as walked, the same after each one's round trip,
// and its months, the tester's unit.
public sealed record HeavyweightBook(HeavyweightSixSetting Setting, IReadOnlyList<HeavyweightTrade> Trades, IReadOnlyList<HeavyweightTrade> Costed, IReadOnlyList<(int Opens, double? Edge)> Months)
{
    // Each holding as the book's account holds it from the order its night placed, worked where it is asked for.
    public Func<IReadOnlyList<BookFill>>? Fills { get; init; }
}

// The sector heavyweights' history laid out once for the tester on an index, as the six settings' search lays it: the
// tape, each month's first session, the members as each rebalance reads them, what clears the index's quality and
// floors, and design (b)'s industries' leads over the S&P 500 as it stood; each setting's book is walked from them.
public sealed class HeavyweightLay
{
    readonly LoopRead read;
    readonly HeavyweightTape tape;
    readonly IReadOnlyDictionary<int, HeavyweightSession> sessions;
    readonly IReadOnlyList<int> months;
    readonly IReadOnlyDictionary<string, int> names;
    readonly Func<int, int, IReadOnlyList<string>> leading;
    readonly Func<int, string?> industryOf;
    readonly ConcurrentDictionary<(int From, int To), double?> every = new();

    HeavyweightLay(LoopRead read, HeavyweightTape tape, IReadOnlyDictionary<int, HeavyweightSession> sessions, IReadOnlyList<int> months, Func<int, int, IReadOnlyList<string>> leading, Func<int, string?> industryOf)
    {
        this.read = read;
        this.tape = tape;
        this.sessions = sessions;
        this.months = months;
        this.leading = leading;
        this.industryOf = industryOf;
        names = tape.Names;
    }

    // Each month's first session from the first scored, the months a book's edge is read over.
    public IReadOnlyList<int> Months => months;

    public HeavyweightTape Tape => tape;

    // The index the lay reads.
    public string Index => read.Index;

    // The S&P 500's book reads its index's own series, and the S&P 400's and 600's their funds'; every month's first
    // session and every week's are laid, so a book rebalancing weekly reads its sessions as a monthly one does.
    // From 24.8 on the operator's word of 2026-11-20 the lay over the long history: the long pull's index, SPY and sector funds'
    // closes with the standing pull's after them, and the S&P 500 as it stood over the long history for an S&P 400's or 600's
    // industries, so its months reach before the standing pull's first session; the books' long test and the monthly per-rule
    // long test both read it. From the operator's word of 2026-11-20 on the older sectors a session before today's eleven began
    // reads each member's sector as it stood off the funds' industry headings, each sector against the fund that held it then.
    public static async Task<HeavyweightLay> ReadLongAsync(LoopRead read, SweepHistory history, History.LongHistoryReader longHistory, DateOnly through, Action<string> progress, CancellationToken cancellation, SweepHistoryInputs? largeRead = null)
    {
        Task<IReadOnlyList<SweepMarketSeries>> SeriesOf(IReadOnlyList<string> named) => WalkForwardTester.LongSeriesAsync(longHistory, history, named, through, cancellation);

        var laid = read with { Companies = read.Companies with { Funds = await SeriesOf(Bars.HistoryPull.SectorFunds) } };
        var large = read.Index == WalkForwardTester.LargeIndex ? null : largeRead ?? await longHistory.ReadAsync(WalkForwardTester.LargeIndex, through, null, cancellation);
        var headings = await longHistory.HeadingsAsync(read.Index, cancellation);

        return await ReadAsync(laid, history, through, progress, cancellation, large, SeriesOf, (ticker, day) => SectorAsItStood(headings, ticker, day));
    }

    // A code's sector on a session before today's eleven, as it stood: its heading at the newest quarter end on or before the
    // session, the first where the session is before every one, read through the sector splits' map; none where the schedules
    // hold no heading of it or the map names nothing for the heading.
    public static string? SectorAsItStood(IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Period, string Heading)>> headings, string ticker, DateOnly day)
    {
        if (!headings.TryGetValue(ticker, out var held) || held.Count == 0)
        {
            return null;
        }

        var at = 0;

        while (at + 1 < held.Count && held[at + 1].Period <= day)
        {
            at++;
        }

        return Core.History.SectorMap.AsItStood(held[at].Heading, day);
    }

    // Every session laid before today's eleven began read with each member's sector as it stood, every later one as laid; the
    // funds' returns stand as laid, so a member reads the fund of the sector that held it.
    public static IReadOnlyDictionary<int, HeavyweightSession> AsItStood(IReadOnlyDictionary<int, HeavyweightSession> sessions, IReadOnlyList<DateOnly> calendar, Func<string, DateOnly, string?> sectorOn) =>
        sessions.ToDictionary(
            pair => pair.Key,
            pair => calendar[pair.Key] >= GicsSectors.First
                ? pair.Value
                : pair.Value with { Members = [.. pair.Value.Members.Select(one => one with { Member = one.Member with { Sector = sectorOn(one.Member.Ticker, calendar[pair.Key]) } })] });

    // A read over the long history names its series reader, which reads the index's series and SPY from the long pull with the
    // standing pull's closes after it, as the sector funds it hands in are read, and its sectors as they stood before today's
    // eleven.
    public static async Task<HeavyweightLay> ReadAsync(LoopRead read, SweepHistory history, DateOnly through, Action<string> progress, CancellationToken cancellation, SweepHistoryInputs? largeRead = null, Func<IReadOnlyList<string>, Task<IReadOnlyList<SweepMarketSeries>>>? seriesOf = null, Func<string, DateOnly, string?>? olderSector = null)
    {
        var months = HeavyweightSweep.Rebalances(read.Calendar, read.FirstScored, HeavyweightPeriod.Month);
        var weeks = HeavyweightSweep.Rebalances(read.Calendar, read.FirstScored, HeavyweightPeriod.Week);
        var fund = seriesOf is not null
            ? (await seriesOf([read.Index == WalkForwardTester.LargeIndex ? "GSPC" : IndexSweepRunner.IndexFunds[read.Index]])).FirstOrDefault()
            : read.Index == WalkForwardTester.LargeIndex
            ? (await history.MarketAsync(through, cancellation)).FirstOrDefault(series => series.Series == "GSPC")
            : (await history.SeriesOfAsync([IndexSweepRunner.IndexFunds[read.Index]], through, cancellation)).FirstOrDefault();
        var (tape, laidSessions) = HeavyweightSweep.Lay(read.Inputs, read.Companies, fund, months.Union(weeks).ToHashSet(), read.FirstScored);
        var sessions = olderSector is null ? laidSessions : AsItStood(laidSessions, read.Calendar, olderSector);

        if (olderSector is not null)
        {
            var before = sessions.Where(pair => read.Calendar[pair.Key] < GicsSectors.First).SelectMany(pair => pair.Value.Members).ToArray();

            progress(FormattableString.Invariant($"the heavyweights' lay on the {read.Index}: {before.Count(one => one.Member.Sector is not null):N0} of {before.Length:N0} members on the sessions read before {GicsSectors.First:yyyy-MM-dd} read a sector as it stood"));
        }

        if (read.Index == WalkForwardTester.LargeIndex)
        {
            return new HeavyweightLay(read, tape, sessions, months, (_, _) => [], _ => null);
        }
        var industries = await history.IndustriesAsync(cancellation);
        var spy = (seriesOf is not null ? await seriesOf(["SPY"]) : await history.SeriesOfAsync(["SPY"], through, cancellation)).FirstOrDefault();

        if (largeRead is null)
        {
            progress("reading the S&P 500 as it stood for its industries' leads");
        }

        var large = largeRead ?? await history.ReadAsync(through, null, cancellation);
        var industryReturns = new SweepIndustries(large, read.Companies, industries);
        var spyCloses = (spy?.Closes ?? []).ToDictionary(pair => pair.Session, pair => pair.Close);
        var leads = new ConcurrentDictionary<(int From, int To), IReadOnlyList<string>>();
        var calendar = read.Calendar;

        // The industries whose S&P 500 members' value-weighted return over the sessions leads SPY's, the strongest first,
        // none where SPY holds no close at either end, as the six settings' search reads them.
        IReadOnlyList<string> Leading(int from, int to) => leads.GetOrAdd((from, to), span =>
        {
            var (start, day) = (calendar[span.From], calendar[span.To]);

            if (!spyCloses.TryGetValue(day, out var now) || !spyCloses.TryGetValue(start, out var then) || then <= 0)
            {
                return [];
            }

            var market = (now / then) - 1.0;

            return [.. industryReturns.Between(start, day).Select(pair => (Industry: pair.Key, Lead: pair.Value - market)).Where(pair => pair.Lead > 0).OrderByDescending(pair => pair.Lead).ThenBy(pair => pair.Industry, StringComparer.Ordinal).Select(pair => pair.Industry)];
        });

        return new HeavyweightLay(read, tape, sessions, months, Leading, name => industries.GetValueOrDefault(read.Ticker(name)));
    }

    string? SectorOf(int name) => read.Companies.Companies.GetValueOrDefault(read.Ticker(name)).Sector;

    bool ClearsOn(int name, int session, IndexQuality quality) =>
        Array.BinarySearch(read.Series[name].SessionAt, session) is var bar && bar >= 0
        && IndexSweepRunner.Clears(read.Index, read.Series[name], bar, read.Income.GetValueOrDefault(read.Ticker(name)) ?? [], quality, 1m, SectorOf(name));

    // One setting's book over the whole history: its rebalances read as the six settings' search reads them, its holdings
    // walked, each after its round trip, and its months.
    public HeavyweightBook Book(HeavyweightSixSetting setting, bool designA, (double Moves, double Multiple)? stops = null, bool half = false, TakeProfitPlacing placing = TakeProfitPlacing.Turned, DayExits? day = null)
    {
        var rebalances = HeavyweightSix.RebalancesOf(setting, read.Calendar, months).ToDictionary(
            session => session,
            session => designA
                ? HeavyweightSix.ReadA(tape, sessions[session], setting, names, ClearsOn)
                : HeavyweightSix.ReadB(tape, session, setting, leading, industryOf, SectorOf, ClearsOn));
        var exit = designA ? setting.Leaders!.Exit : HeavyweightExit.Drop;
        var trades = Walked(rebalances, exit, stops, half, placing, day);

        return new HeavyweightBook(setting, trades, [.. trades.Select(Costed)], BookMonths.Edges(months, Holdings(trades, rebalances, day)))
        {
            Fills = FillsOf(trades, rebalances, exit, stops, half, placing),
        };
    }

    // The book's holdings as its account holds them under its exits.
    Func<IReadOnlyList<BookFill>> FillsOf(IReadOnlyList<HeavyweightTrade> trades, IReadOnlyDictionary<int, HeavyweightRebalance> rebalances, HeavyweightExit exit, (double Moves, double Multiple)? stops, bool half, TakeProfitPlacing placing) =>
        () => new BookFills(tape, HeavyweightRule.Name, stops is { } asked ? new BookExit(asked.Moves, asked.Multiple, placing, half) : null, Sells(tape, rebalances, exit), Cost, cut: CutsOver(rebalances)).Over(trades);

    // What the largest of a holding's sector made from the open after a later night to a session's close, the holding's own benchmark
    // over a part's own days.
    Func<HeavyweightTrade, int, int, double?> CutsOver(IReadOnlyDictionary<int, HeavyweightRebalance> rebalances) => (own, night, end) =>
        IndexSweepRunner.AtTheOpen(own with { Entry = night, End = end, Result = 0, Cut = null }, tape, read.Series, new Dictionary<int, HeavyweightRebalance> { [night] = rebalances[own.Entry] }).Cut;

    // Why the book sells a stock at a session's close for a reason that is no price, whatever night it was bought on: at a
    // rebalance that no longer buys it and at a close under its 200-day average, each where the book's exit reads it.
    public static BookSale Sells(HeavyweightTape tape, IReadOnlyDictionary<int, HeavyweightRebalance> rebalances, HeavyweightExit exit)
    {
        var buys = rebalances.ToDictionary(pair => pair.Key, pair => pair.Value.Buys.ToHashSet());

        return (name, session, _) =>
            exit != HeavyweightExit.Drop && HeavyweightRule.Broken(tape.Close[name][session], double.IsNaN(tape.Average200[name][session]) ? null : tape.Average200[name][session]) ? Families.HeavyweightBook.UnderTheAverage
            : exit != HeavyweightExit.Break && buys.TryGetValue(session, out var bought) && !bought.Contains(name) ? Families.HeavyweightBook.NoLongerTheLeader
            : null;
    }

    // A book's holdings walked under its exits: at the close as the sweep walks them, or with a day's exits given, sold at their
    // take-profit during the day.
    List<HeavyweightTrade> Walked(IReadOnlyDictionary<int, HeavyweightRebalance> rebalances, HeavyweightExit exit, (double Moves, double Multiple)? stops, bool half, TakeProfitPlacing placing, DayExits? day) =>
        day is not null && stops is { } asked
            ? DayBooks.Walk(tape, rebalances, exit, asked, half, placing, day.Step)
            : HeavyweightSweep.Walk(tape, rebalances, exit, (from, to) => every.GetOrAdd((from, to), span => HeavyweightSweep.EveryMember(tape, span.From, span.To)), stops, half, placing);

    // Each holding as its months read it, a holding a half exit sold half of counting that half at its own close.
    BookHolding[] Holdings(IReadOnlyList<HeavyweightTrade> trades, IReadOnlyDictionary<int, HeavyweightRebalance> rebalances, DayExits? day) =>
        day is null ? Holdings(trades, rebalances) : [.. trades.Zip(Holdings(trades, rebalances), day.Read)];

    BookHolding[] Holdings(IReadOnlyList<HeavyweightTrade> trades, IReadOnlyDictionary<int, HeavyweightRebalance> rebalances) =>
    [
        .. trades.Select(trade => new BookHolding(
            trade.Entry,
            trade.End,
            Cost(trade),
            (from, to) => trade.HalfAt is { } h
                ? BookHalf.Return(tape, trade.Name, trade.Entry, from, tape.LastMemberClose[trade.Name][to], h, FillOver)
                : from == trade.Entry ? FromFill(trade.Name, from, tape.LastMemberClose[trade.Name][to]) : Return(trade.Name, from, tape.LastMemberClose[trade.Name][to]),
            (from, to) => CutReturn(CutOf(rebalances, trade), from, to, bought: from == trade.Entry))),
    ];

    // A book at one of the sweep's own settings over the whole history, as the night's book reads it: on the S&P 500
    // every member at each rebalance of the setting's period, and on the S&P 400 or 600 the members clearing the index's
    // floors and gate; its holdings walked under the setting's exit, each after its round trip, and its months.
    public HeavyweightBook BookOf(HeavyweightSetting setting, string words, (double Moves, double Multiple)? stops = null, bool half = false, TakeProfitPlacing placing = TakeProfitPlacing.Turned, DayExits? day = null)
    {
        var large = read.Index == WalkForwardTester.LargeIndex;
        var rebalances = HeavyweightSweep.Rebalances(read.Calendar, read.FirstScored, setting.Period).ToDictionary(
            session => session,
            session =>
            {
                var laid = sessions[session];
                var kept = large ? laid : laid with { Members = [.. laid.Members.Where(member => ClearsOn(member.Name, session, IndexQuality.Profit))] };

                return HeavyweightSweep.Read(kept, setting, names);
            });
        var trades = Walked(rebalances, setting.Exit, stops, half, placing, day);

        return new HeavyweightBook(new HeavyweightSixSetting(0, words, false, IndexQuality.Profit, false, setting), trades, [.. trades.Select(Costed)], BookMonths.Edges(months, Holdings(trades, rebalances, day)))
        {
            Fills = FillsOf(trades, rebalances, setting.Exit, stops, half, placing),
        };
    }

    // Whether a member clears a quality and a multiple of the index's dollar volume floor on a session.
    bool Clears(int name, int session, IndexQuality quality, decimal floors) =>
        Array.BinarySearch(read.Series[name].SessionAt, session) is var bar && bar >= 0
        && IndexSweepRunner.Clears(read.Index, read.Series[name], bar, read.Income.GetValueOrDefault(read.Ticker(name)) ?? [], quality, floors, SectorOf(name));

    // Design (a)'s rebalances at a setting of its full grid on the S&P 400 or 600, as its sweep on the index's own history
    // reads them: each month's first session reading the members clearing the quality and the floors named by the night's
    // own rule.
    public IReadOnlyDictionary<int, HeavyweightRebalance> RebalancesA(HeavyweightSetting setting, IndexQuality quality, decimal floors) =>
        HeavyweightSweep.Rebalances(read.Calendar, read.FirstScored, setting.Period).ToDictionary(
            session => session,
            session =>
            {
                var laid = sessions[session];

                return HeavyweightSweep.Read(laid with { Members = [.. laid.Members.Where(member => Clears(member.Name, session, quality, floors))] }, setting, names);
            });

    // Design (b)'s rebalances at a setting of its full grid, as its sweep reads them: on each month's first session the
    // industries leading SPY over the window, the strongest first and that many kept, and in each the index's members
    // clearing the quality and the floors by their own return over the window, the strongest bought, grouped by their
    // sector with that sector's members in the index as the holding's benchmark.
    public IReadOnlyDictionary<int, HeavyweightRebalance> RebalancesB(int window, int kept, int perIndustry, IndexQuality quality, decimal floors)
    {
        var rebalances = new Dictionary<int, HeavyweightRebalance>();

        foreach (var session in months)
        {
            var industries = session - window >= 0 ? leading(session - window, session).Take(kept).ToHashSet(StringComparer.Ordinal) : [];
            var bought = new List<int>();

            foreach (var industry in industries)
            {
                bought.AddRange(Enumerable.Range(0, tape.Tickers.Length)
                    .Where(name => tape.Member[name][session] && industryOf(name) == industry
                        && tape.Close[name][session - window] > 0 && !double.IsNaN(tape.Close[name][session])
                        && Clears(name, session, quality, floors))
                    .OrderByDescending(name => (tape.Close[name][session] / tape.Close[name][session - window]) - 1.0)
                    .ThenBy(name => tape.Tickers[name], StringComparer.Ordinal)
                    .Take(perIndustry));
            }

            rebalances[session] = new HeavyweightRebalance([
                .. bought
                    .GroupBy(name => SectorOf(name) ?? "none", StringComparer.Ordinal)
                    .Select(sector => (
                        sector.Key,
                        sector.ToArray(),
                        Enumerable.Range(0, tape.Tickers.Length).Where(name => tape.Member[name][session] && (SectorOf(name) ?? "none") == sector.Key).ToArray())),
            ]);
        }

        return rebalances;
    }

    // From 21.1 a book on twelve months' strength skipping the latest month at the quality and the multiple of the dollar
    // volume floor a registration states, which the record command replays at no setting: design (a) over the leaders
    // setting the registration states and design (b) at the base window and industries with its members an industry,
    // each rebalance read by the six settings' own reader, so the per-rule test walks such a book at its own setting.
    // see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
    public HeavyweightBook TwelveOneBook(HeavyweightSixSetting setting, decimal floors, bool designA, string words)
    {
        bool Clearing(int name, int session, IndexQuality quality) => Clears(name, session, quality, floors);

        var rebalances = HeavyweightSix.RebalancesOf(setting, read.Calendar, months).ToDictionary(
            session => session,
            session => designA
                ? HeavyweightSix.ReadA(tape, sessions[session], setting, names, Clearing)
                : HeavyweightSix.ReadB(tape, session, setting, leading, industryOf, SectorOf, Clearing));

        return BookFrom(rebalances, designA ? setting.Leaders!.Exit : HeavyweightExit.Drop, words);
    }

    // A book over the whole history from the rebalances read at a setting of either full grid: its holdings walked under
    // the exit named, each bought at the open after its rebalance with its size cut each member from its own open after
    // it and after its round trip, as the sweeps on the index's own history score them, and its months.
    public HeavyweightBook BookFrom(IReadOnlyDictionary<int, HeavyweightRebalance> rebalances, HeavyweightExit exit, string words, (double Moves, double Multiple)? stops = null, bool half = false, TakeProfitPlacing placing = TakeProfitPlacing.Turned, DayExits? day = null)
    {
        var trades = Walked(rebalances, exit, stops, half, placing, day);

        return new HeavyweightBook(new HeavyweightSixSetting(0, words, false, IndexQuality.Profit, false), trades, [.. trades.Select(trade => AtTheOpenAfterCost(trade, rebalances))], BookMonths.Edges(months, Holdings(trades, rebalances, day)))
        {
            Fills = FillsOf(trades, rebalances, exit, stops, half, placing),
        };
    }

    // A holding and its size cut at the open after its rebalance, less its round trip where its stock holds a bar on both
    // its sessions, as the heavyweights' sweeps on the index's own history score it.
    HeavyweightTrade AtTheOpenAfterCost(HeavyweightTrade trade, IReadOnlyDictionary<int, HeavyweightRebalance> rebalances)
    {
        var atOpen = IndexSweepRunner.AtTheOpen(trade, tape, read.Series, rebalances);
        var series = read.Series[trade.Name];

        return atOpen.Result is { } result && trade.End is { } end && Array.BinarySearch(series.SessionAt, trade.Entry) >= 0 && Array.BinarySearch(series.SessionAt, end) >= 0
            ? atOpen with { Result = result - Cost(trade) }
            : atOpen;
    }

    // The size cut a holding was bought against: its sector's at the rebalance that bought it.
    static int[] CutOf(IReadOnlyDictionary<int, HeavyweightRebalance> rebalances, HeavyweightTrade trade) =>
        rebalances.TryGetValue(trade.Entry, out var rebalance)
            ? rebalance.Sectors.FirstOrDefault(sector => sector.Sector == trade.Sector).Cut ?? []
            : [];

    // A name's return from one session's close to a later one's, none where either holds no close.
    double? Return(int name, int from, int to) =>
        to >= from && from >= 0 && tape.Close[name][from] > 0 && !double.IsNaN(tape.Close[name][to])
            ? (tape.Close[name][to] / tape.Close[name][from]) - 1.0
            : null;

    // From 19.10 a holding is bought at the open of the session after its rebalance: its return from that open, a fraction
    // of the sum the rebalance's close put to it, read through the core's one pricing function; none where no open is held.
    // see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
    double? FromFill(int name, int from, int to) =>
        Return(name, from, to) is { } made && FillOver(name, from) is { } fill ? TradeFills.AtOpen(made, 1, 1, fill) : null;

    // The open a name is bought at after a session, over that session's close; none where the store holds no open after it.
    double? FillOver(int name, int session)
    {
        var series = read.Series[name];

        return Array.BinarySearch(series.SessionAt, session) is var bar && bar >= 0 && series.Bars[bar].Close > 0m && OpenFills.OpenAfter(series, bar) is { } open
            ? open / Statistic.FromPrice(series.Bars[bar].Close)
            : null;
    }

    // The size cut's return over the same sessions, each member read to its last close as a member and one holding none
    // counted as nothing, as the walk scores a holding's cut; from the rebalance each member's from its own open after it.
    double? CutReturn(int[] cut, int from, int to, bool bought = false) =>
        cut.Length > 0 ? cut.Average(one => (bought ? FromFill(one, from, tape.LastMemberClose[one][to]) : Return(one, from, tape.LastMemberClose[one][to])) ?? 0.0) : null;

    // A holding's round trip as a fraction of its buy, its company valued on the buy and its prices read as they traded;
    // a holding still held is charged at its buy's price at both ends.
    double Cost(HeavyweightTrade trade)
    {
        var series = read.Series[trade.Name];

        if (Array.BinarySearch(series.SessionAt, trade.Entry) is var buy && buy < 0)
        {
            return 0;
        }

        var bought = series.Bars[buy];
        var entry = bought.RawClose > 0m ? bought.RawClose : bought.Close;
        var exit = entry;

        if (trade.End is { } end && Array.BinarySearch(series.SessionAt, end) is var sale && sale >= 0)
        {
            var sold = series.Bars[sale];

            exit = sold.RawClose > 0m ? sold.RawClose : sold.Close;
        }

        var value = CompanyValue.On(new SessionClose(bought.Session, bought.Close, entry), read.Companies.Counts.GetValueOrDefault(read.Ticker(trade.Name)) ?? [], read.Companies.Splits.GetValueOrDefault(read.Ticker(trade.Name)) ?? []);

        return TradeCost.InPercent(value, entry, exit) / 100.0;
    }

    // A holding's result less its round trip, as the six settings' search scores it: a holding ended on a session its
    // stock holds no bar for is scored as walked.
    HeavyweightTrade Costed(HeavyweightTrade trade)
    {
        var series = read.Series[trade.Name];

        if (trade.Result is not { } result || trade.End is not { } end
            || Array.BinarySearch(series.SessionAt, trade.Entry) < 0 || Array.BinarySearch(series.SessionAt, end) < 0)
        {
            return trade;
        }

        // From 19.10 bought at the next session's open, and none where no open is held after its rebalance.
        return trade with { Result = FillOver(trade.Name, trade.Entry) is { } fill ? TradeFills.AtOpen(result, 1, 1, fill) - Cost(trade) : null };
    }
}
