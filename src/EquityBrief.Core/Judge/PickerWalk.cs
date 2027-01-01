using EquityBrief.Core.OrderNews;

namespace EquityBrief.Core.Judge;

// One closed pick as its account walked it: the pick, its result per $1 risked, random picks' result under the same plan that
// night, the index's fund over its sessions in its risk, and the session it closed.
public sealed record PickerClosedPick<T>(T Pick, double Result, double? Random, double? Fund, DateOnly Ended);

// The AI stock picker's picks walked over the bar store's sessions, as its page and the AI judge's review both walk them: each
// pick placed from the session after its night within its range from the range's first night, at the open before it, its round
// trip read off the member readings' cost; the same plan bought on every member of its index that night; and each closed pick
// read against random picks and the fund, in the order it closed. A pick its account could not fund keeps its result, since
// the trade is walked whatever the cash. A pick whose run stored it after the open following its night buys from the first open
// after, as the members it is read against do; one given no first open buys at the open after its night. A stock whose company is
// being bought out on a morning is bought by none of them, and one that leaves its index is sold by all of them.
// see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
// see: Each picker version's picks are bought and walked in an account of its own, and the record counts the newest version's
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
public sealed class PickerWalk(
    IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>> bars,
    Func<string, DateOnly, decimal, decimal?> roundTrip,
    IReadOnlyDictionary<string, IReadOnlyList<double>>? splits = null,
    IReadOnlyDictionary<string, IReadOnlyList<(DateOnly On, decimal AShare)>>? dividends = null,
    IReadOnlyDictionary<string, IReadOnlyList<DealDay>>? deals = null,
    IReadOnlyDictionary<string, DateOnly>? left = null)
{
    // The sessions the index trades, read off every stock's bars, which a stock that left it no longer has.
    readonly Lazy<DateOnly[]> traded = new(() => [.. bars.Values.SelectMany(rows => rows.Select(row => row.Session)).Distinct().Order()]);

    readonly Dictionary<(string, DateOnly, string, string, int, DateOnly?), JudgePlaced> placed = [];

    readonly Dictionary<(string, DateOnly, string, string, int, DateOnly?), double?> overs = [];

    // A stock's sessions from a night on, those before the first open given left out, with the splits after the night where
    // they are given; none where the store holds no bar of it that night.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public JudgeBars? BarsFrom(string ticker, DateOnly night, DateOnly? from = null)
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

        if (at < 0)
        {
            return null;
        }

        var held = new JudgeBars([.. rows.Skip(at).Select(row => row.Session)], [.. rows.Skip(at).Select(row => row.Open)], [.. rows.Skip(at).Select(row => row.Close)], [.. rows.Skip(at).Select(row => row.Low)])
        {
            Splits = splits is not null && splits.TryGetValue(ticker, out var after) && at < after.Count ? after[at] : 1,
            Dividends = dividends is not null && dividends.TryGetValue(ticker, out var paid) ? paid : [],
            Deals = StockDeals.Of(deals, ticker),
            LeavesOn = left is not null && left.TryGetValue(ticker, out var day) ? LeftItsIndex.SoldOn(day, traded.Value) : null,
        };

        return PickerMorning.BuyingFrom(held, from);
    }

    public JudgePlaced PlacedOf(string ticker, DateOnly night, string hold, string shape, int place, double? typical, DateOnly? from = null)
    {
        if (!placed.TryGetValue((ticker, night, hold, shape, place, from), out var one))
        {
            one = BarsFrom(ticker, night, from) is { } held
                ? JudgeAccounts.Placed(ticker, place, hold, shape, typical, held, buy => roundTrip(ticker, night, buy), JudgeAccounts.WidthsOn(night))
                : new JudgePlaced(null, null);
            placed[(ticker, night, hold, shape, place, from)] = one;
        }

        return one;
    }

    public Cards.PaperTrade? TradeOf(string ticker, DateOnly night, string hold, string shape, int place, double? typical, DateOnly? from = null) =>
        PlacedOf(ticker, night, hold, shape, place, typical, from).Trade;

    // The pick's result less the same plan bought on every member offered that night, none without a result.
    public double? OverOf(string ticker, DateOnly night, string hold, string shape, int place, double result, IEnumerable<string> offered, Func<string, DateOnly, double?> typical, DateOnly? from = null)
    {
        if (!overs.TryGetValue((ticker, night, hold, shape, place, from), out var over))
        {
            over = JudgeAccounts.AgainstEveryMember(result, hold, shape, offered.Select(member => BarsFrom(member, night, from) is { } memberBars ? (memberBars, typical(member, night)) : ((JudgeBars, double?)?)null).OfType<(JudgeBars, double?)>());
            overs[(ticker, night, hold, shape, place, from)] = over;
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
        Func<DateOnly, decimal?> fund,
        Func<T, DateOnly?>? from = null) =>
    [
        .. picks
            .Select(pick => (Pick: pick, Key: key(pick), From: from?.Invoke(pick)))
            .Select(one => (one.Pick, one.Key, one.From, Trade: TradeOf(one.Key.Ticker, one.Key.Night, one.Key.Hold, one.Key.Shape, one.Key.Place, one.Key.Typical, one.From)))
            .Where(one => one.Trade is { Ended: not null } && JudgeAccounts.ResultOf(one.Trade) is not null)
            .Select(one =>
            {
                var trade = one.Trade!;
                var result = JudgeAccounts.ResultOf(trade)!.Value;
                var over = OverOf(one.Key.Ticker, one.Key.Night, one.Key.Hold, one.Key.Shape, one.Key.Place, result, offered(one.Key.Night), typical, one.From);

                return new PickerClosedPick<T>(one.Pick, result, over is { } edge ? result - edge : null, PickerVersions.FundResult(trade.Buy, trade.Stop, fund(one.Key.Night), fund(trade.Ended!.Value)), trade.Ended!.Value);
            })
            .OrderBy(one => one.Ended),
    ];
}
