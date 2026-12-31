using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// When a test stops by itself, read off its own account beside its rule's. A test that has made its rule's own trades for three months
// tells nothing the rule does not, and one that cannot finish the trades a case needs within a year of its start can never be put to the
// operator. A monthly strategy's test is left to its one look after twelve months, since it trades once a month and is judged by months.
// see: A test stops by itself once it has made its rule's own trades for three months or cannot reach enough trades within a year
public static class TestEndings
{
    // The months a test's trades are held against its rule's, and the months of its own it is judged on for its pace.
    public const int SameMonths = 3;

    // How much faster than so far it is allowed to buy from now on before it is said it cannot reach enough trades.
    public const int Quicker = 2;

    // The share of an account two buys may differ by and still be the same buy: the two accounts are worth different sums, and a whole
    // share more or less is no different trade.
    const decimal Near = 0.005m;

    // Why a strategy's test stops as of a night, in the words its page says; none where it goes on.
    public static string? WhyOf(DateOnly started, DateOnly ruleStarted, DateOnly night, PaperWalk? test, PaperWalk? rule, decimal size)
    {
        if (test is null || night < started.AddMonths(SameMonths))
        {
            return null;
        }

        return SameTrades(started, ruleStarted, night, test, rule, size) ?? TooFew(started, night, test);
    }

    // The trades of an account that its rule's record counts, bought from a session on.
    static PaperTaken[] Bought(PaperWalk walk, DateOnly from, DateOnly night) =>
        [.. walk.Trades.Where(one => one is { Skipped: null, LeftOut: false } && one.Trade.Bought >= from && one.Trade.Bought <= night)];

    // Every trade either account held at any time in the last three months, of those bought since both ran, bought and sold by the other on
    // the same days at the same prices with the same share of its account. An account that bought nothing in them has made no trade to
    // call the same, and a rule whose own version is younger than three months is read once it is not.
    static string? SameTrades(DateOnly started, DateOnly ruleStarted, DateOnly night, PaperWalk test, PaperWalk? rule, decimal size)
    {
        var (both, since) = (started > ruleStarted ? started : ruleStarted, night.AddMonths(-SameMonths));

        if (rule is null || both > since)
        {
            return null;
        }

        Dictionary<(string Ticker, DateOnly Bought), Traded>? Held(PaperWalk walk)
        {
            var trades = Bought(walk, both, night).Where(one => one.Trade.Ended is not { } ended || ended >= since).ToArray();

            return trades.Length == trades.Select(one => (one.Trade.Ticker, one.Trade.Bought)).Distinct().Count()
                ? trades.ToDictionary(one => (one.Trade.Ticker, one.Trade.Bought), one => Traded.Of(one, walk, night, size))
                : null;
        }

        return Held(test) is { } own && Held(rule) is { } theirs
            && own.Count == theirs.Count
            && own.Keys.Count(key => key.Bought >= since) is > 0 and var bought
            && own.All(one => theirs.TryGetValue(one.Key, out var other) && one.Value.Is(other))
                ? string.Create(CultureInfo.InvariantCulture, $"For the last {SameMonths} months it bought and sold the same stocks as its rule, on the same days and at the same prices: {bought} of {bought} buys. So it shows nothing the rule doesn't.")
                : null;
    }

    // What an account did with one trade by a night: the price and the share of its worth it bought at, and each of its sales.
    sealed record Traded(decimal Buy, decimal Share, IReadOnlyList<(DateOnly On, decimal Price)> Sales)
    {
        public static Traded Of(PaperTaken one, PaperWalk walk, DateOnly night, decimal size)
        {
            var worth = walk.Values.Where(value => value.Session < one.Trade.Bought).Select(value => value.Value).DefaultIfEmpty(size).Last();

            return new Traded(
                one.Trade.Buy,
                worth > 0m ? one.Shares * one.Trade.Buy / worth : 0m,
                [
                    .. PartSales.Of(one.Trade).Where(part => part.On <= night).Select(part => (part.On, part.Price)),
                    .. one.Trade is { Ended: { } ended, Sale: { } sale } && ended <= night ? new[] { (ended, sale) } : [],
                ]);
        }

        public bool Is(Traded other) => Buy == other.Buy && Math.Abs(Share - other.Share) <= Near && Sales.SequenceEqual(other.Sales);
    }

    // At a year from its start, the trades it finished under the number a case needs; and before it, the trades it has bought, with those
    // it would still buy by then at twice its pace so far, under that number.
    static string? TooFew(DateOnly started, DateOnly night, PaperWalk test)
    {
        var bought = Bought(test, started, night);
        var finished = bought.Count(one => one.Trade.Ended is { } ended && ended <= night);
        var year = started.AddMonths(PromotionRule.Months);

        if (finished >= PromotionRule.Trades)
        {
            return null;
        }

        if (night >= year)
        {
            return string.Create(CultureInfo.InvariantCulture, $"It finished {Trades(finished)} in its first {PromotionRule.Months} months, and it needs {PromotionRule.Trades} before it can be put to you.");
        }

        var ran = night.DayNumber - started.DayNumber + 1;
        var reach = bought.Length + decimal.Divide(bought.Length * Quicker * (year.DayNumber - night.DayNumber), ran);

        return reach >= PromotionRule.Trades
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"It made {Trades(bought.Length)} in its first {MonthsOf(started, night)} months. Even at {(Quicker == 2 ? "twice" : Quicker + " times")} that pace it would end its first year with {Math.Floor(reach):0}, and it needs {PromotionRule.Trades} finished ones before it can be put to you.");
    }

    static string Trades(int count) => count switch { 0 => "no trades", 1 => "1 trade", _ => string.Create(CultureInfo.InvariantCulture, $"{count} trades") };

    static int MonthsOf(DateOnly started, DateOnly night)
    {
        var months = 0;

        while (started.AddMonths(months + 1) <= night)
        {
            months++;
        }

        return months;
    }

    // The night a monthly strategy's test is looked at, once: the first a year or more after its start, of the sessions stored.
    // see: A test stops by itself once it has made its rule's own trades for three months or cannot reach enough trades within a year
    public static DateOnly? LookOf(DateOnly started, IEnumerable<DateOnly> sessions) =>
        sessions.Where(session => session >= started.AddMonths(PromotionRule.Months)).Select(session => (DateOnly?)session).Min();

    // Why a monthly strategy's test stops at that look, none where its case stands and the monthly run puts it to the operator.
    public static string? AfterItsYear(PromotionConditions conditions) =>
        conditions.Meets ? null
        : $"It ran its {PromotionRule.Months} months and was looked at once. "
            + (!conditions.SameNights ? "It made no more than its rule over the same days."
                : !conditions.LongHistory ? "It made more than its rule over the same days, but not over the past years."
                : "It has not run the months a case needs since its rule's version started.");
}
