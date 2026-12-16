using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Worker.Verdicts;

// The AI stock picker's accounts on an index, each walked as the night works it from its first pick: each pick with what the
// account did with it, each closed pick measured on its own against the same plan bought on every other member of the index
// that night and on the members of its own sector, its beta and its result after beta, and its move against the middle
// member's; and the account's weeks with its Sharpe ratio and worst fall once its weeks reach the live line's wait.
// see: The AI stock picker's accounts are summed as their page walks them, each pick against the same plan on every member and its sector
public static class VerdictPicker
{
    // The mean result of the same plan bought on the members given, each at its own next open with its risk its own typical
    // move times the hold's stop, or times the stop given where the account states its own; none where no member holds one.
    public static double? MeanOf(string hold, string shape, double? stopMoves, IEnumerable<(JudgeBars Bars, double? TypicalMove)> members)
    {
        if (JudgeMenu.HoldOf(hold) is not { } held)
        {
            return null;
        }

        return PlanPoints.BenchmarkOf(members.Select(member =>
            (stopMoves is { } moves ? (member.TypicalMove is > 0 ? member.TypicalMove.Value * moves : null) : JudgeAccounts.RiskOf(hold, member.TypicalMove)) is { } risk
                ? PlanPoints.MemberResult(member.Bars.Closes, member.Bars.Opens, 0, risk, fill => fill - risk, fill => JudgeAccounts.SaleOf(hold, shape, fill, risk), held.Sessions)
                : null));
    }

    // One closed pick against the same plan on every other member that night and on its sector's other members: its sector as
    // it stood, how many other members of it were read, and the two means.
    public static VerdictSectorRead Against(
        StoredPick pick,
        double? stopMoves,
        IReadOnlyList<(string Ticker, string? Sector)> members,
        Func<string, DateOnly, DateOnly?, JudgeBars?> barsFrom,
        Func<string, DateOnly, double?> typical)
    {
        var sector = members.FirstOrDefault(member => string.Equals(member.Ticker, pick.Ticker, StringComparison.Ordinal)).Sector;
        (string Ticker, string? Sector, JudgeBars Bars, double? TypicalMove)[] others =
        [
            .. members
                .Where(member => !string.Equals(member.Ticker, pick.Ticker, StringComparison.Ordinal))
                .Select(member => (member.Ticker, member.Sector, Bars: barsFrom(member.Ticker, pick.Night, pick.BuysFrom), TypicalMove: typical(member.Ticker, pick.Night)))
                .Where(member => member.Bars is not null)
                .Select(member => (member.Ticker, member.Sector, member.Bars!, member.TypicalMove)),
        ];
        var same = sector is null ? [] : others.Where(member => member.Sector == sector).ToArray();

        return new VerdictSectorRead(
            sector,
            same.Length,
            same.Length == 0 ? null : MeanOf(pick.Hold, pick.Shape, stopMoves, same.Select(member => (member.Bars, member.TypicalMove))),
            MeanOf(pick.Hold, pick.Shape, stopMoves, others.Select(member => (member.Bars, member.TypicalMove))));
    }

    // An account's line: each pick in the order the account holds them, a pick no trade came of saying why, each closed one
    // measured on its own against the members, its beta and its move against the middle member, and the account's weeks
    // beside its index's fund over the same sessions.
    public static VerdictLine Line(
        string index,
        PickerWalked account,
        AccountSettings settings,
        Func<DateOnly, IReadOnlyList<(string Ticker, string? Sector)>> members,
        Func<string, DateOnly, DateOnly?, JudgeBars?> barsFrom,
        Func<string, DateOnly, double?> typical,
        Func<string, DateOnly, DateOnly, VerdictPicking?> picking,
        IReadOnlyDictionary<(DateOnly Night, string Ticker), double> readings,
        IReadOnlyList<(DateOnly Session, decimal Close)> fund,
        IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        double? stopMoves = account.Partner ? PartnerPicks.StopMoves : null;
        var rows = new List<(VerdictPick Pick, PaperTaken? Taken)>();
        var sectors = new List<VerdictSectorRead?>();
        var betas = new List<(double? Beta, double? After)>();
        var moves = new List<VerdictPicking?>();

        for (var at = 0; at < account.Picks.Count; at++)
        {
            var stored = account.Picks[at];
            var order = account.Orders[at];
            var trade = order.NotBought is null ? order.Trade : null;
            var taken = trade is null ? null : account.Walk.Trades.FirstOrDefault(one => one.Trade.Ticker == trade.Ticker && one.Trade.Bought == trade.Bought && one.Trade.Place == trade.Place);
            var result = trade is null ? null : JudgeAccounts.ResultOf(trade);
            var noTrade = trade is null ? order.NotBought ?? NoBars : null;
            var bare = new VerdictPick(stored.Ticker, stored.Night, trade?.Bought, trade?.Ended, result, null, null, trade?.Buy, trade?.Stop, trade?.Sale, noTrade);
            var read = VerdictBetas.Closed(bare) ? Against(stored, stopMoves, members(stored.Night), barsFrom, typical) : null;
            var pick = bare with { Benchmark = read?.EveryMean, Edge = result is { } own && read?.EveryMean is { } every ? own - every : null };
            double? beta = VerdictBetas.Closed(pick) && readings.TryGetValue((pick.Listed, pick.Ticker), out var held) ? held : null;

            rows.Add((pick, taken));
            sectors.Add(read);
            betas.Add((beta, beta is { } one ? VerdictBetas.AfterBeta(pick, one, fund) : null));
            moves.Add(VerdictBetas.Closed(pick) ? picking(pick.Ticker, pick.Listed, pick.Sold!.Value) : null);
        }

        var edges = rows.Select(row => row.Pick.Edge).OfType<double>().ToArray();
        var fundValues = VerdictSums.FundValues([.. account.Walk.Values.Select(one => one.Session)], fund, settings.Size);

        return new VerdictLine(
            index,
            account.Key,
            VerdictHalf.Live,
            VerdictLine.Walked,
            null,
            rows,
            edges.Length > 0 ? edges.Average() : null,
            edges.Length,
            settings.Size,
            account.Walk,
            VerdictArithmetic.Of(account.Walk.Values, settings.Size, bills, VerdictArithmetic.LiveLineWait),
            PaperBooks.Fund(index),
            fundValues,
            VerdictArithmetic.Of(fundValues, settings.Size, bills, VerdictArithmetic.LiveLineWait))
        {
            RowBetas = betas,
            Beta = VerdictBetas.Over([.. rows.Select((row, at) => (row.Pick, betas[at].Beta, betas[at].After))]),
            RowSectors = sectors,
            Sector = VerdictSectors.Over([.. rows.Select((row, at) => (row.Pick, sectors[at]))]),
            RowPicking = moves,
            Picking = VerdictSectors.PickingOver([.. rows.Select((row, at) => (row.Pick, moves[at]))]),
        };
    }

    // The running account's own ended trades walked at each way a stop and a trailing price sell, from its first night: each from
    // the fill, the stop and the round trip its account had, against the benchmark its pick is measured by; a trade its account
    // refused or left out of its results is none of them, and one today's exits walked again do not end where its account did is
    // counted as not walked.
    public static Func<StopMarket, StopHalfTest> StopsOf(PickerWalked account, VerdictLine line, IReadOnlyDictionary<string, IReadOnlyList<Core.Sweep.SweepBar>> bars)
    {
        var counted = new List<(double? Edge, Func<StopMarket, StopRead>? Walk)>();
        var leftOut = 0;

        for (var at = 0; at < account.Picks.Count; at++)
        {
            var (pick, taken) = line.Rows[at];
            var beta = line.RowBetas[at].Beta;

            if (!VerdictBetas.Closed(pick) || pick is not { Edge: { } edge, Result: { } result, Benchmark: { } benchmark })
            {
                continue;
            }

            if (taken is not { Skipped: null, LeftOut: false })
            {
                leftOut++;

                continue;
            }

            var (stored, trade) = (account.Picks[at], account.Orders[at].Trade!);

            counted.Add((edge, LaidTrade.OfPick(trade, stored.Hold, stored.Shape, bars.GetValueOrDefault(pick.Ticker) ?? []) is { } laid
                && laid.At(StopSetting.AsToday, Unread, null) is { } today && laid.Bars.Sessions[today.SoldOn] == pick.Sold
                    ? market => VerdictWalks.StopsOf(
                        (setting, _) => laid.At(setting, market, beta),
                        TrailReadings.None with { Beta = beta },
                        laid.Buy,
                        laid.Buy - laid.Stop,
                        laid.Result(today.Sold) - result,
                        made => made - benchmark)
                    : null));
        }

        return market => VerdictWalks.StopsOver(counted, asNothing: false, leftOut, [.. account.Walk.Values.Select(one => one.Session)], market);
    }

    static StopMarket Unread { get; } = new([], new Dictionary<DateOnly, double>());

    // Why a pick is no trade of its account where no range decided it: the store holds no bar of it on its night.
    public const string NoBars = "no bar of it on its night";

    // Whether a line is one of the AI stock picker's accounts.
    public static bool IsPicker(string family) => family.StartsWith(PickerWalked.Running, StringComparison.Ordinal);
}
