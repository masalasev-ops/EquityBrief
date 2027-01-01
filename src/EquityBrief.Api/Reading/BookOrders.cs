using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A stock a book chose that its account has still to buy, as the stock's own page says it: what keeps it from buying within a sentence,
// none where no morning's news does or did, and whether an earlier night than the page's chose it.
public sealed record StillToBuy(string? KeptOut, bool ChosenEarlier)
{
    public static StillToBuy Buys { get; } = new(null, false);

    // How the page's note ends: that it buys the stock, or that it has not and why.
    public string Ending(string buys, string held) => KeptOut is { } kept ? held + kept + "." : buys;
}

// The books' orders still to buy on a night, the monthly books' placed at a reshuffle and the Fundamentals family's on a filing, which
// Home and Plans draw beside the orders waiting for a price on both the mornings each waits: the range it buys in, read from the night
// that placed it, and its plan as that night's pages draw it. Whether an order still waits is its account's answer.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
public static class BookOrders
{
    // The orders of the night and the nights before it, a past night's as they stood on it: each at the most it pays, none before its
    // book's first ranged night, and its last day.
    public static Task<IReadOnlyList<WaitingOrderView>> WaitingAsync(IPaperReads reads, OrderStatusBook statuses, DateOnly night) => ViewedAsync(reads, statuses.WaitingOfBooks, night);

    // The orders of earlier nights their accounts bought on the night, each with what it paid and the exits set on the trade, which
    // stand beside the other strategies' buys of the day.
    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
    public static async Task<IReadOnlyList<WaitingOrderView>> BoughtAsync(IPaperReads reads, OrderStatusBook statuses, DateOnly night) =>
        [.. (await ViewedAsync(reads, statuses.BoughtOfBooks, night)).Select(order => order with { Bought = order.Status!.Words, Paid = order.Status.Paid })];

    static async Task<IReadOnlyList<WaitingOrderView>> ViewedAsync(IPaperReads reads, IReadOnlyList<OrderStatus> orders, DateOnly night)
    {
        var ranges = await AccountOrderWork.RangesAsync(reads, orders.Where(order => BookRanges.RangedFamily(order.Family!, order.Listed)).Select(order => (order.Ticker, order.Listed)), night);

        return [.. orders.Select(order =>
        {
            BuyRange? range = ranges.TryGetValue((order.Ticker, order.Listed), out var placed) ? placed : null;

            return new WaitingOrderView(
                order.Family!,
                order.Ticker,
                order.Listed,
                range is { } within ? Statistic.ToPrice(within.Ceiling) : null,
                order.LastDay ?? BookRanges.LastDay(order.Family!, order.Listed))
            {
                Status = order,
                Range = range,
            };
        })];
    }

    // Each order's plan from what the night that placed it stored: the card it stored of the pick, and why its book chose it; none
    // where that night stored no such row.
    public static async Task<IReadOnlyList<WaitingOrderView>> WithPlansAsync(ReadApi read, UniverseChoice reading, IReadOnlyList<WaitingOrderView> orders, IReadOnlyList<PaperRow> rows)
    {
        var planned = new List<WaitingOrderView>();

        foreach (var night in orders.GroupBy(order => (order.Family, order.Listed)))
        {
            var buys = night.Key.Family switch
            {
                HeavyweightRule.Name => HeavyweightBuys(reading, [.. night], rows, RuleRegister.HeavyweightSalesOn(reading.Code, night.Key.Listed, await read.RegisteredCandidatesAsync())),
                QualityRule.Name => await QualityBuysAsync(read, reading, [.. night], night.Key.Listed),
                _ => await FundamentalsBuysAsync(read, reading, [.. night], night.Key.Listed),
            };

            planned.AddRange(night.Select(order => order with { Book = Planned(order, buys.GetValueOrDefault(order.Ticker), rows) }));
        }

        return planned;
    }

    // The buy with the exits its card placed, its odds and its entry check, in the range its order buys in.
    static PlanlessBuyView? Planned(WaitingOrderView order, PlanlessBuyView? buy, IReadOnlyList<PaperRow> rows)
    {
        if (buy is null)
        {
            return null;
        }

        var drawn = buy with
        {
            Stop = order.Placing?.Stop,
            TakeProfit = order.Placing?.TakeProfit,
            Odds = order.Placing?.Odds,
            EntryCheck = order.Placing?.EntryCheck,
            Holdings = RowOf(order, rows)?.BookSize,
        };

        return order.Range is { } range ? drawn.Within(range) : drawn;
    }

    static PaperRow? RowOf(WaitingOrderView order, IReadOnlyList<PaperRow> rows) =>
        rows.FirstOrDefault(row => row.Family == order.Family && row.Ticker == order.Ticker && row.Bought == order.Listed);

    // Each sells as the rule live on its index on the night that chose it was registered to.
    // see: One function states how an account sells and every page states an exit by it
    static Dictionary<string, PlanlessBuyView> HeavyweightBuys(UniverseChoice reading, IReadOnlyList<WaitingOrderView> orders, IReadOnlyList<PaperRow> rows, BookSales sales) =>
        orders
            .Select(order => (Order: order, rows.FirstOrDefault(row => row.Family == order.Family && row.Ticker == order.Ticker && row.Sector is not null)?.Sector))
            .Where(one => one.Sector is not null)
            .ToDictionary(
                one => one.Order.Ticker,
                one => SinglePageApp.HeavyweightBuy(reading.Word, one.Order.Ticker, one.Order.Company, one.Order.Placing?.Entry, one.Sector!, sales),
                StringComparer.Ordinal);

    static async Task<Dictionary<string, PlanlessBuyView>> QualityBuysAsync(ReadApi read, UniverseChoice reading, IReadOnlyList<WaitingOrderView> orders, DateOnly listed)
    {
        var answers = await read.QualityResultsAsync(reading.Code, listed, await read.QualityCardRuleAsync(reading.Code, listed));

        return orders
            .Select(order => (Order: order, Row: answers.FirstOrDefault(row => row.Ticker == order.Ticker)))
            .ToDictionary(
                one => one.Order.Ticker,
                one => SinglePageApp.QualityBuy(reading.Word, one.Order.Ticker, one.Order.Company, one.Order.Placing?.Entry, one.Row?.PassedChecks, one.Row?.Applied),
                StringComparer.Ordinal);
    }

    static async Task<Dictionary<string, PlanlessBuyView>> FundamentalsBuysAsync(ReadApi read, UniverseChoice reading, IReadOnlyList<WaitingOrderView> orders, DateOnly listed)
    {
        var rule = await read.ImprovingCardRuleAsync(reading.Code, listed);
        var setting = TonightScreen.SettingOf((await read.ImprovingNightAsync(reading.Code, listed, rule))?.Settings);
        var answers = await read.ImprovingResultsAsync(reading.Code, listed, rule);

        return orders
            .Select(order => (Order: order, Row: answers.FirstOrDefault(row => row.Ticker == order.Ticker)))
            .Where(one => one.Row is not null)
            .ToDictionary(
                one => one.Order.Ticker,
                one => SinglePageApp.FundamentalsBuy(reading.Word, one.Order.Ticker, one.Order.Company, one.Order.Placing?.Entry, one.Row!.PassedChecks, one.Row.Applied, one.Row.BeforePassed, setting),
                StringComparer.Ordinal);
    }

    // ---- the three cards ----

    // Each card with what its account says of the stocks its book chose: the ones still to buy, with what the next morning's news says
    // of each, and the ones whose order ended with nothing bought, named with why and among no holding. A heavyweight its account has no
    // word of is to buy on the night that chose it alone.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public static HeavyweightCardView WithNews(HeavyweightCardView card, OrderStatusBook statuses, NightNews news)
    {
        var waiting = StillToBuyOf(statuses, HeavyweightRule.Name);
        OrderStatus[] never = [.. statuses.NeverBoughtOf(HeavyweightRule.Name).Where(order => order.Listed >= card.LastRebalance)];

        return card with
        {
            Night = statuses.Day,
            Holdings =
            [
                .. card.Holdings.Select(holding => waiting.TryGetValue((holding.Ticker, holding.HeldSince), out var order)
                    ? holding with { ToBuy = true, News = news.Of(order) }
                    : holding with { ToBuy = holding.HeldSince == statuses.Day && statuses.OfFamily(HeavyweightRule.Name, holding.Ticker, holding.HeldSince) is null }),
            ],
            Entered = [.. card.Entered, .. never.Select(order => order.Ticker).Except(card.Entered, StringComparer.Ordinal)],
            NeverBought = Whys(never),
            Empty = card.Empty is null || never.Length == 0 || card.LastRebalance is not { } on ? card.Empty
                : card.Entered.Count > 0 ? FormattableString.Invariant($"What the reshuffle of {on:d MMM yyyy} chose was never bought or has been sold since, as the lines beneath say.")
                : FormattableString.Invariant($"Nothing the reshuffle of {on:d MMM yyyy} chose was bought, as the {(never.Length == 1 ? "line beneath says" : "lines beneath say")}."),
        };
    }

    public static QualityCardView WithNews(QualityCardView card, OrderStatusBook statuses, NightNews news)
    {
        var waiting = StillToBuyOf(statuses, QualityRule.Name);
        OrderStatus[] never = [.. statuses.NeverBoughtOf(QualityRule.Name).Where(order => order.Listed >= card.LastReshuffle)];

        QualityHoldingCell Said(QualityHoldingCell cell)
        {
            if (!waiting.TryGetValue((cell.Ticker, cell.ChosenOn), out var order))
            {
                return cell;
            }

            var said = news.Of(order);

            return cell with { News = said, Tonight = cell.ChosenOn < statuses.Day ? string.Empty : said is { Held: true } ? "Chosen tonight." : cell.Tonight };
        }

        return card with
        {
            Cells = [.. card.Cells.Select(Said)],
            Chosen = [.. card.Chosen, .. never.Select(order => order.Ticker).Except(card.Chosen, StringComparer.Ordinal)],
            Next = [.. card.Next.Where(one => never.All(order => order.Ticker != one.Ticker))],
            NeverBought = Whys(never),
        };
    }

    public static ImprovingCardView WithNews(ImprovingCardView card, OrderStatusBook statuses, NightNews news)
    {
        var waiting = StillToBuyOf(statuses, ImprovingRule.Name);
        var never = statuses.NeverBoughtOf(ImprovingRule.Name);
        ImprovingOrderCell[] earlier =
        [
            .. card.Earlier
                .Where(order => waiting.ContainsKey((order.Ticker, order.ChosenOn)))
                .Select(order => order with { News = news.Of(waiting[(order.Ticker, order.ChosenOn)]) }),
        ];

        ImprovingRowCell Said(ImprovingRowCell row) =>
            row.Status == MarkRenderer.BoughtWords
                ? waiting.TryGetValue((row.Ticker, statuses.Day), out var placed) ? row with { News = news.Of(placed) } : row
            : row.Status != MarkRenderer.HeldWords || statuses.HeldOn(ImprovingRule.Name, row.Ticker) is not null ? row
            : earlier.FirstOrDefault(order => order.Ticker == row.Ticker) is { } waits
                ? row with { Status = MarkRenderer.WaitsWords, HeldOn = waits.HeldOn, News = waits.News }
            : never.LastOrDefault(order => order.Ticker == row.Ticker) is { } ended
                ? row with { Status = MarkRenderer.NeverWords, Line = EquityBrief.Core.OrderNews.HeldWords.Sentence(ended.RawReason!) + " It is not chosen again until the trade it missed would have ended." }
            : row;

        return card with
        {
            Improving = [.. card.Improving.Select(Said)],
            Earlier = earlier,
            NeverBought = Whys(never.Where(order => order.EndedOn == statuses.Day)),
        };
    }

    static Dictionary<(string Ticker, DateOnly Listed), OrderStatus> StillToBuyOf(OrderStatusBook statuses, string family) =>
        statuses.WaitingOfBooks.Where(order => order.Family == family).ToDictionary(order => (order.Ticker, order.Listed));

    static IReadOnlyList<(string Ticker, string Why)> Whys(IEnumerable<OrderStatus> never) => [.. never.Select(order => (order.Ticker, order.RawReason!))];

    // ---- a stock's own page ----

    // Each book whose account has still to buy a stock its strategy chose, by its family, with what keeps it from buying: the next
    // morning's news, else the night's own morning's.
    public static IReadOnlyDictionary<string, StillToBuy> StillToBuyIn(string ticker, OrderStatusBook statuses, NightNews news)
    {
        DateOnly? HeldFirst(OrderStatus order) =>
            order.Listed < news.Own.Day && news.Own.Of(order.Index, order.Who, order.Ticker, order.Listed) is { Held: true } ? news.Own.Day : null;

        return statuses.WaitingOfBooks
            .Where(order => order.Ticker == ticker)
            .GroupBy(order => order.Family!, StringComparer.Ordinal)
            .Select(orders => orders.MaxBy(order => order.Listed)!)
            .ToDictionary(order => order.Family!, order => new StillToBuy(EquityBrief.Core.OrderNews.HeldWords.KeptOut(news.Of(order), HeldFirst(order)), order.Listed < statuses.Day), StringComparer.Ordinal);
    }

    static async Task<StillToBuy?> StillToBuyAsync(ReadApi read, string index, string family, string ticker, DateOnly night, AccountSettings settings) =>
        StillToBuyIn(ticker, await read.OrderStatusesAsync(index, night, settings), await read.NewsAfterAsync(night)).GetValueOrDefault(family);

    // What the page says of each book that holds the stock at its night's close or chose it to buy, and nothing of one that does
    // neither.
    public static async Task<string?> HeavyweightNoteAsync(ReadApi read, string ticker, DateOnly night, AccountSettings settings)
    {
        var holdings = await read.HeavyweightHoldingsAsync(night);

        return holdings.Any(holding => holding.Ticker == ticker && holding.EndedOn is null)
            ? TonightScreen.HeldAsAHeavyweight(ticker, holdings, await StillToBuyAsync(read, Universes.Large.Code, HeavyweightRule.Name, ticker, night, settings))
            : null;
    }

    public static async Task<string?> QualityNoteAsync(ReadApi read, string index, string ticker, DateOnly night, AccountSettings settings)
    {
        var holdings = await read.QualityHoldingsAsync(index, night, night, await read.QualityCardRuleAsync(index, night));

        return holdings.Any(holding => holding.Ticker == ticker && holding.EndedOn is null)
            ? TonightScreen.HeldInTheQualityBook(ticker, holdings, await StillToBuyAsync(read, index, QualityRule.Name, ticker, night, settings))
            : null;
    }

    public static async Task<string?> FundamentalsNoteAsync(ReadApi read, string index, string ticker, DateOnly night, AccountSettings settings)
    {
        var rule = await read.ImprovingCardRuleAsync(index, night);
        var trades = await read.ImprovingTradesAsync(index, night, rule);

        return TonightScreen.OnTheFundamentalsCard(
            ticker,
            night,
            await read.ImprovingResultsAsync(index, night, rule),
            trades,
            RuleRegister.FundamentalsSettingOn(index, night, await read.RegisteredCandidatesAsync()),
            trades.Any(trade => trade.Ticker == ticker && trade.EndReason == ImprovingRule.Open && trade.BoughtOn is null)
                ? await StillToBuyAsync(read, index, ImprovingRule.Name, ticker, night, settings)
                : null);
    }
}
