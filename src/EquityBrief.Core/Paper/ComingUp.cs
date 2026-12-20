using EquityBrief.Core.Bars;
using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// A stock's next report: its day, before the open or after the close where the calendar says, and whether the calendar dates it or
// it is estimated from the company's own report of the same quarter a year before.
public sealed record ComingReport(DateOnly On, string? Timing, DateOnly? EstimatedFrom = null);

// One thing due on a day: what it is, the stock, and the open trades and waiting orders it is due for; a reshuffle its strategy
// and that strategy's open trades. A trade whose time limit ended at the night's close, and sells at the next open, is due then.
public sealed record ComingEvent(string Kind, DateOnly On, string? Ticker, IReadOnlyList<OrderStatus> Held)
{
    public ComingReport? Report { get; init; }

    // The trading days a time limit counts, and the day whose close ended it, the event's own unless it has ended already.
    public int? Days { get; init; }

    public DateOnly? EndsOn { get; init; }

    public string? Family { get; init; }
}

public sealed record ComingDay(DateOnly On, bool Trades, IReadOnlyList<ComingEvent> Events);

// What is due over the next ten trading days for every stock an account holds or waits to buy: the reports, the ex-dividend dates,
// the time limits ending, the orders reaching their last day, and the reshuffles. Every weekday the exchange is closed stands
// between them, and so does a weekend day a report falls on.
// see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
public static class ComingUp
{
    public const int Sessions = 10;

    public const string Earnings = "earnings";

    public const string ExDividend = "dividend";

    public const string Limit = "limit";

    public const string LastDay = "last-day";

    public const string Reshuffle = "reshuffle";

    // The kinds in the order a day lists them, each with the words of its choice and of its key.
    public static IReadOnlyList<(string Kind, string Choice, string Key)> Kinds { get; } =
    [
        (Earnings, "Earnings", "earnings report"),
        (ExDividend, "Ex-dividend", "ex-dividend"),
        (Limit, "Time limits", "time limit ends"),
        (LastDay, "Orders' last days", "an order's last day"),
        (Reshuffle, "Reshuffles", "reshuffle"),
    ];

    public const string Yours = "yours";

    public const string PaperOnly = "paper";

    public const string All = "all";

    // Whose items the card shows, the first until another is pressed.
    // see: What is coming up opens on the rules' and the picker's items, and the paper-only versions' stand under a choice of their own
    public static IReadOnlyList<(string Whose, string Choice)> Whose { get; } =
    [
        (Yours, "Your rules and the picker"),
        (PaperOnly, "Paper-only versions"),
        (All, "Everything"),
    ];

    // Whether an account is one trading on paper alone beside the rules' and the picker's running ones, as its name ends.
    public static bool OnPaperOnly(string who) => who.EndsWith(OrderChanges.PaperOnly, StringComparison.Ordinal);

    // Whether a thing due belongs to a choice: a reshuffle is its strategy's, and one several accounts hold is of each kind of them.
    public static bool Is(ComingEvent one, string whose) => whose switch
    {
        Yours => one.Family is not null || one.Held.Any(state => !OnPaperOnly(state.Who)),
        PaperOnly => one.Held.Any(state => OnPaperOnly(state.Who)),
        _ => true,
    };

    // The last session of a time limit counted in trading days from the buy, the day it was bought the first.
    public static DateOnly LimitEnds(DateOnly bought, int days) => CardHitsReading.HoldThrough(bought, days - 1);

    public static IReadOnlyList<ComingDay> Of(
        DateOnly night,
        IEnumerable<OrderStatus> states,
        Func<OrderStatus, int?> limit,
        Func<string, ComingReport?> report,
        Func<string, IReadOnlyList<DateOnly>> exDividends,
        IReadOnlyDictionary<string, DateOnly> reshuffles)
    {
        OrderStatus[] held = [.. states.Where(state => state.Kind is OrderStatus.Bought or OrderStatus.Waiting).DistinctBy(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal)];
        var first = CardHitsReading.HoldThrough(night, 1);
        var events = new List<ComingEvent>();

        foreach (var stock in held.GroupBy(state => state.Ticker, StringComparer.Ordinal))
        {
            if (report(stock.Key) is { } next)
            {
                events.Add(new ComingEvent(Earnings, next.On, stock.Key, [.. stock]) { Report = next });
            }

            events.AddRange(exDividends(stock.Key).Select(on => new ComingEvent(ExDividend, on, stock.Key, [.. stock])));
        }

        foreach (var same in held.GroupBy(state => (state.Ticker, Account(state), state.BoughtOn, Days: limit(state))))
        {
            if (same.Key is { Days: { } counted, BoughtOn: { } bought })
            {
                var ends = LimitEnds(bought, counted);

                events.Add(new ComingEvent(Limit, ends <= night ? first : ends, same.Key.Ticker, [.. same]) { Days = counted, EndsOn = ends });
            }
        }

        foreach (var same in held.Where(state => state.LastDay is not null).GroupBy(state => (state.Ticker, Account(state), state.LastDay, state.Price)))
        {
            events.Add(new ComingEvent(LastDay, same.Key.LastDay!.Value, same.Key.Ticker, [.. same]));
        }

        events.AddRange(reshuffles.Select(one => new ComingEvent(Reshuffle, one.Value, null, [.. held.Where(state => state.Kind == OrderStatus.Bought && state.Family == one.Key)]) { Family = one.Key }));

        var days = new List<ComingDay>();
        var sessions = 0;

        for (var day = night.AddDays(1); sessions < Sessions && day <= ExchangeClosures.CoveredThrough; day = day.AddDays(1))
        {
            ComingEvent[] due = [.. events.Where(one => one.On == day).OrderBy(one => Kinds.ToList().FindIndex(kind => kind.Kind == one.Kind)).ThenBy(one => one.Ticker ?? one.Family, StringComparer.Ordinal)];
            var trades = ExchangeClosures.IsSession(day);

            if (trades)
            {
                sessions++;
            }
            else if (due.Length == 0 && day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            days.Add(new ComingDay(day, trades, due));
        }

        return days;
    }

    // Two of the picker's accounts placing one order alike are one line, and every other account's is its own.
    static string Account(OrderStatus state) => state.Family is null ? string.Empty : state.Who;
}
