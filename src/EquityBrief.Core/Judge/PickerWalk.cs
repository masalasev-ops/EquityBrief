namespace EquityBrief.Core.Judge;

// One closed pick as its account walked it: the pick, its result per $1 risked, random picks' result under the same plan that
// night, the index's fund over its sessions in its risk, and the session it closed.
public sealed record PickerClosedPick<T>(T Pick, double Result, double? Random, double? Fund, DateOnly Ended);

// The AI stock picker's picks walked over the bar store's sessions, as its page and the AI judge's review both walk them: each
// pick placed from the session after its night within its range from the range's first night, at the open before it, its round
// trip read off the member readings' cost; the same plan bought on every member of its index that night; and each closed pick
// read against random picks and the fund, in the order it closed. A pick its account could not fund keeps its result, since
// the trade is walked whatever the cash.
// see: Each picker version's picks are bought and walked in an account of its own, and the record counts the newest version's
public sealed class PickerWalk(
    IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>> bars,
    Func<string, DateOnly, decimal, decimal?> roundTrip)
{
    readonly Dictionary<(string, DateOnly, string, string, int), JudgePlaced> placed = [];

    readonly Dictionary<(string, DateOnly, string, string, int), double?> overs = [];

    // A stock's sessions from a night on, none where the store holds no bar of it that night.
    public JudgeBars? BarsFrom(string ticker, DateOnly night)
    {
        if (!bars.TryGetValue(ticker, out var rows))
        {
            return null;
        }

        var at = -1;

        for (var row = 0; row < rows.Count; row++)
        {
            if (rows[row].Session == night)
            {
                at = row;
                break;
            }
        }

        return at < 0 ? null : new JudgeBars([.. rows.Skip(at).Select(row => row.Session)], [.. rows.Skip(at).Select(row => row.Open)], [.. rows.Skip(at).Select(row => row.Close)], [.. rows.Skip(at).Select(row => row.Low)]);
    }

    public JudgePlaced PlacedOf(string ticker, DateOnly night, string hold, string shape, int place, double? typical)
    {
        if (!placed.TryGetValue((ticker, night, hold, shape, place), out var one))
        {
            one = BarsFrom(ticker, night) is { } held
                ? JudgeAccounts.Placed(ticker, place, hold, shape, typical, held, buy => roundTrip(ticker, night, buy), JudgeAccounts.WidthsOn(night))
                : new JudgePlaced(null, null);
            placed[(ticker, night, hold, shape, place)] = one;
        }

        return one;
    }

    public Cards.PaperTrade? TradeOf(string ticker, DateOnly night, string hold, string shape, int place, double? typical) =>
        PlacedOf(ticker, night, hold, shape, place, typical).Trade;

    // The pick's result less the same plan bought on every member offered that night, none without a result.
    public double? OverOf(string ticker, DateOnly night, string hold, string shape, int place, double result, IEnumerable<string> offered, Func<string, DateOnly, double?> typical)
    {
        if (!overs.TryGetValue((ticker, night, hold, shape, place), out var over))
        {
            over = JudgeAccounts.AgainstEveryMember(result, hold, shape, offered.Select(member => BarsFrom(member, night) is { } memberBars ? (memberBars, typical(member, night)) : ((JudgeBars, double?)?)null).OfType<(JudgeBars, double?)>());
            overs[(ticker, night, hold, shape, place)] = over;
        }

        return over;
    }

    // Each pick given that closed, in the order it closed: its result, random picks' under the same plan that night, the fund's
    // over its sessions in its risk.
    public IReadOnlyList<PickerClosedPick<T>> Closed<T>(
        IEnumerable<T> picks,
        Func<T, (string Ticker, DateOnly Night, string Hold, string Shape, int Place, double? Typical)> key,
        Func<DateOnly, IEnumerable<string>> offered,
        Func<string, DateOnly, double?> typical,
        Func<DateOnly, decimal?> fund) =>
    [
        .. picks
            .Select(pick => (Pick: pick, Key: key(pick)))
            .Select(one => (one.Pick, one.Key, Trade: TradeOf(one.Key.Ticker, one.Key.Night, one.Key.Hold, one.Key.Shape, one.Key.Place, one.Key.Typical)))
            .Where(one => one.Trade is { Ended: not null } && JudgeAccounts.ResultOf(one.Trade) is not null)
            .Select(one =>
            {
                var trade = one.Trade!;
                var result = JudgeAccounts.ResultOf(trade)!.Value;
                var over = OverOf(one.Key.Ticker, one.Key.Night, one.Key.Hold, one.Key.Shape, one.Key.Place, result, offered(one.Key.Night), typical);

                return new PickerClosedPick<T>(one.Pick, result, over is { } edge ? result - edge : null, PickerVersions.FundResult(trade.Buy, trade.Stop, fund(one.Key.Night), fund(trade.Ended!.Value)), trade.Ended!.Value);
            })
            .OrderBy(one => one.Ended),
    ];
}
