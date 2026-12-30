using EquityBrief.Core.Cards;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// Every closed trade's buy and sale at the prices they traded at. A rule's stored result is worked on prices that carry each
// dividend paid since its listing night, so a sale read back from it stands over the price it sold at by those dividends, and a
// buy on an ex-dividend date over the price it bought at by that one. Here each is brought back to the session's own price, and
// the result is worked again from the two; a price a plan or a fill already holds as it traded is left as it stands, and a split
// is no dividend and moves neither. No stored row is written.
// see: A closed trade is drawn at the prices it traded at and its result is worked from them
public sealed class TradedSales(
    IReadOnlyList<DateOnly> sessions,
    Func<string, DateOnly, decimal?> close,
    Func<string, DateOnly, decimal?> traded,
    Func<string, DateOnly, decimal?> open)
{
    // The least a dividend moves a price by here, as a share of it: under it the stored prices' own rounding reads the same.
    const double Least = 0.0001;

    // The furthest a stored price may stand from the one it is read against and still be it, as a share of it.
    const double Near = 0.0005;

    // One read of the stocks' closes as stored and as traded since the earliest listing, and of the opens of the sessions a
    // dividend's fold may stand over; none where no trade was listed before a dividend.
    public static async Task<TradedSales?> ReadAsync(IPaperReads reads, IReadOnlyList<PaperTrade> trades)
    {
        if (trades.Count == 0)
        {
            return null;
        }

        string[] tickers = [.. trades.Select(trade => trade.Ticker).Distinct(StringComparer.Ordinal)];
        var from = trades.Min(trade => trade.ListedOn);
        var closes = await reads.ClosesAsync(tickers, from);
        var rawCloses = await reads.TradedClosesAsync(tickers, from);
        var sessions = await reads.SessionsFromAsync(from);

        decimal? Close(string ticker, DateOnly session) => closes.TryGetValue((ticker, session), out var close) ? close : null;

        decimal? Traded(string ticker, DateOnly session) => rawCloses.TryGetValue((ticker, session), out var close) ? close : null;

        var unopened = new TradedSales(sessions, Close, Traded, (_, _) => null);
        (string Ticker, DateOnly Session)[] asked =
        [
            .. trades
                .SelectMany(trade => new[] { trade.Bought }.Concat(trade.Ended is { } ended ? [ended] : []).Where(on => unopened.Folded(trade, on) != 1 || unopened.Restated(trade.Ticker, on) != 1).Select(on => (trade.Ticker, on)))
                .Distinct(),
        ];

        if (asked.Length == 0)
        {
            return null;
        }

        var opens = await reads.OpensAsync(asked);

        return new TradedSales(sessions, Close, Traded, (ticker, session) => opens.TryGetValue((ticker, session), out var open) ? open : null);
    }

    // Each account's trades, its earlier revisions' and those carried by a swap, at the prices they traded at. The operator's own
    // are left as they were typed in and followed.
    public static async Task<IReadOnlyList<PaperAccountSource>> OfAsync(IPaperReads reads, IReadOnlyList<PaperAccountSource> sources)
    {
        var read = sources.Where(account => account.Standing != PaperAccountView.You).ToArray();

        if (await ReadAsync(reads, [.. read.SelectMany(account => account.Trades.Select(one => one.Trade).Concat((account.Earlier ?? []).Select(one => one.Trade)).Concat(account.Same.Select(one => one.Trade)))]) is not { } sales)
        {
            return sources;
        }

        return
        [
            .. sources.Select(account => account.Standing == PaperAccountView.You ? account : account with
            {
                Trades = [.. account.Trades.Select(one => sales.Of(one.Trade, one.Result))],
                Earlier = account.Earlier is null ? null : [.. account.Earlier.Select(one => sales.Of(one.Trade, one.Result) is var (trade, result) ? (trade, result, one.Version) : one)],
                Same = [.. account.Same.Select(one => sales.Of(one.Trade, one.Result))],
            }),
        ];
    }

    // How many times over a price carries the dividends paid after the trade was listed up to a session, splits left out; one
    // where none was paid, or where the store holds no close as traded on either day.
    public double Folded(PaperTrade trade, DateOnly on)
    {
        var (folded, splits) = Steps(trade, on);

        return Math.Abs(folded - 1) < Least || splits == 0 ? 1 : folded;
    }

    // How many times under the price it traded at a session is stored now, for the dividends paid after it; one where none was,
    // and where a split since put it on other shares.
    public double Restated(string ticker, DateOnly on) =>
        Ratio(ticker, on) is { } ratio && Math.Abs(ratio - 1) >= Least && AsTraded.SplitAt([1, ratio], 1) == 1 ? ratio : 1;

    double? Ratio(string ticker, DateOnly session) =>
        close(ticker, session) is { } stored && stored > 0 && traded(ticker, session) is { } at && at > 0 ? Statistic.FromRatio(at / stored) : null;

    (double Folded, double Splits) Steps(PaperTrade trade, DateOnly on)
    {
        if (Ratio(trade.Ticker, trade.ListedOn) is null || Ratio(trade.Ticker, on) is null)
        {
            return (1, 0);
        }

        double[] ratios = [.. sessions.Where(session => session >= trade.ListedOn && session <= on).Select(session => Ratio(trade.Ticker, session)).OfType<double>()];

        if (ratios.Length == 0)
        {
            return (1, 0);
        }

        var splits = 1.0;

        for (var at = 1; at < ratios.Length; at++)
        {
            splits *= AsTraded.SplitAt(ratios, at);
        }

        return (ratios[0] / ratios[^1] * splits, splits);
    }

    // A session's stored price as it traded, on the shares the trade was listed on.
    decimal? At(PaperTrade trade, decimal? price, DateOnly on) =>
        price is { } stored && Steps(trade, on) is { Splits: > 0 } steps && Ratio(trade.Ticker, trade.ListedOn) is { } listed
            ? Math.Round(Statistic.ToPrice(Statistic.FromPrice(stored) * listed / steps.Folded), 3)
            : null;

    static bool Is(decimal one, decimal? other, double room) =>
        other is { } at && at > 0 && Math.Abs(Statistic.FromRatio(one / at) - 1) < room;

    // How near a price must stand to be one and not the other, where the two differ by a factor.
    static double Room(double factor) => factor == 1 ? Near : Math.Min(Near, Math.Abs(factor - 1) / 2);

    // Whether a price stands at the session's open or close as it traded.
    bool Stands(PaperTrade trade, decimal price, DateOnly on) =>
        Math.Min(Room(Folded(trade, on)), Room(Restated(trade.Ticker, on))) is var room
        && (Is(price, At(trade, open(trade.Ticker, on), on), room) || Is(price, At(trade, close(trade.Ticker, on), on), room));

    // The session's own open or close as it traded where a price stands over it by the dividends paid since the listing, or, in
    // parts of a cent no price trades at, where it is that open or close as the store restated it for a dividend paid after; none
    // where it stands at neither, and where it stands at what traded already.
    decimal? Back(PaperTrade trade, decimal price, DateOnly on)
    {
        var (folded, restated) = (Folded(trade, on), Restated(trade.Ticker, on));

        if ((folded == 1 && restated == 1) || Stands(trade, price, on))
        {
            return null;
        }

        foreach (var stored in new[] { open(trade.Ticker, on), close(trade.Ticker, on) })
        {
            if ((folded != 1 && Is(Statistic.ToPrice(Statistic.FromPrice(price) / folded), At(trade, stored, on), Room(folded)))
                || (restated != 1 && decimal.Round(price, 2) != price && Is(price, stored, Room(restated))))
            {
                return At(trade, stored, on);
            }
        }

        return null;
    }

    // What a trade's sale traded at. A book sells at its session's close, whatever its growth was carried at; a plan's price
    // stands as it traded; and an exit of the menu that sells in the day sells at a level of its own, which carries the dividends.
    decimal SoldAt(PaperTrade trade, decimal sale, DateOnly ended)
    {
        var folded = Folded(trade, ended);

        return folded != 1 && PaperAccount.SellsAtTheClose(trade) && trade.BookHoldings is not null ? At(trade, close(trade.Ticker, ended), ended) ?? sale
            : Back(trade, sale, ended) is { } held ? held
            : folded != 1 && trade.Exit is > 0 && !Stands(trade, sale, ended) ? Statistic.ToPrice(Statistic.FromPrice(sale) / folded)
            : sale;
    }

    // A trade and its result as it traded, its buy and its sale each brought back where the dividends are folded into it.
    public (PaperTrade Trade, double? Result) Of(PaperTrade trade, double? result)
    {
        var now = trade with { Buy = Back(trade, trade.Buy, trade.Bought) ?? trade.Buy };

        if (trade.Ended is { } ended && trade.Sale is { } sale && trade.Parts.Count == 0)
        {
            // A book's trade that sold half at its take-profit sold the rest at its close: the half stands at its price, and the
            // whole moves by half of what the rest moved.
            now = trade is { HalfSoldOn: not null, RestSale: { } rest } && SoldAt(trade, rest, ended) is var sold
                ? now with { RestSale = sold, Sale = sale + ((sold - rest) / 2m) }
                : now with { Sale = SoldAt(trade, sale, ended) };
        }

        var moved = (now.Sale ?? 0m) - now.Buy - ((trade.Sale ?? 0m) - trade.Buy);

        if (moved == 0m || result is not { } made || trade.Sale is null)
        {
            return (now, result);
        }

        // The result's own unit: the risk the listing close put up, or for a holding that close.
        var listed = trade.Planned ?? trade.Buy;
        var unit = trade.BookHoldings is not null ? listed : trade.Stop is { } stop ? listed - stop : 0m;

        return (now, unit > 0m ? made + Statistic.FromRatio(moved / unit) : result);
    }

    // A state a night stored, its price paid, its price sold at and its money brought back alike, its words naming them: a sale's
    // money by what its prices moved, and an open trade's cost and risk as its account states them at the price it paid. As it
    // stands where a part of it sold first, which the next night's record states.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public OrderStatus Of(OrderStatus state)
    {
        if (TradeOf(state) is not { } trade || state.HalfSold is not null || (state.Reason is { } why && OrderChanges.SaysTheStopWasRaised(why)))
        {
            return state;
        }

        var paid = Back(trade, trade.Buy, trade.Bought) ?? trade.Buy;
        decimal? sold = trade is { Ended: { } ended, Sale: { } sale } ? SoldAt(trade, sale, ended) : null;

        if (paid == trade.Buy && sold == trade.Sale)
        {
            return state;
        }

        var moved = sold is { } at ? (at - paid - (trade.Sale!.Value - trade.Buy)) * (state.Shares ?? 0) : 0m;

        return state with
        {
            Paid = paid,
            SoldAt = sold,
            Money = state.Money is not { } money ? null
                : sold is null ? OrderChanges.BoughtMoney(state.Shares ?? 0, trade with { Buy = paid, Stop = state.Books ? null : trade.Stop })
                : MoneyMoved(money, moved),
            StoredWords = state.StoredWords is { } words ? Priced(Priced(words, trade.Sale, sold), trade.Buy, paid) : null,
        };
    }

    // The trade a bought or sold state names, none for every other state.
    public static PaperTrade? TradeOf(OrderStatus state) =>
        state is { BoughtOn: { } bought, Paid: { } paid }
            ? new PaperTrade(state.Ticker, bought, paid, state.Stop, state.SoldAt is null ? null : state.On, state.SoldAt, null, 0, state.Books ? PaperBooks.BookHoldings : null, Listed: state.Listed)
            : null;

    // A night's line of a sale, its price, its return and its money as the trade it names traded.
    public static OrderChange Line(OrderChange change, OrderStatus stored, OrderStatus now)
    {
        if (stored is not { SoldAt: { } was, Paid: { } paid } || now is not { SoldAt: { } sold, Paid: { } bought } || (was == sold && paid == bought) || paid <= 0m || bought <= 0m)
        {
            return change;
        }

        static string Made(decimal sale, decimal buy) => FormattableString.Invariant($", {Statistic.FromRatio((sale / buy) - 1m) * 100:+0.0;-0.0;0.0}%");

        string Said(string words)
        {
            var line = Priced(words, was, sold).Replace(Made(was, paid), Made(sold, bought), StringComparison.Ordinal);

            return stored.Money is { Length: > 0 } before && now.Money is { } after ? line.Replace(before, after, StringComparison.Ordinal) : line;
        }

        return change with { Words = Said(change.Words), Row = change.Row is { } row ? row with { Note = row.Note is { } note ? Said(note) : null } : null };
    }

    static string Priced(string words, decimal? was, decimal? now) =>
        was is { } before && now is { } after && before != after
            ? words.Replace("$" + OrderChanges.Price(before), "$" + OrderChanges.Price(after), StringComparison.Ordinal)
            : words;

    // "29 shares, -$283.32" with its money moved by a sum, as what its two prices moved by.
    public static string MoneyMoved(string money, decimal moved)
    {
        var at = money.LastIndexOf(", ", StringComparison.Ordinal);

        return moved != 0m && at > 0 && decimal.TryParse(money[(at + 2)..].Replace("$", string.Empty, StringComparison.Ordinal), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var made)
            ? money[..(at + 2)] + SignedFigure.Of(made + moved, SignedFigure.Money)
            : money;
    }
}
