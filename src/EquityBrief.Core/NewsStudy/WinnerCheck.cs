using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;

namespace EquityBrief.Core.NewsStudy;

// One session of a stock drawn with its index beside it: its own open and close, and what the index's stocks made on average that day,
// from their opens to their closes and from the closes before.
public sealed record StudySession(DateOnly Day, decimal Open, decimal Close, double IndexInTheDay, double IndexOnTheDay);

// A stock drawn with its prices from the month of the rise on, and the story the model named, none where it named none.
public sealed record WinnerRow(StudyMonth Stock, decimal Before, DateOnly To, IReadOnlyList<StudySession> Sessions, WinnerAnswer? Answer, DateTimeOffset? Story)
{
    // Whether the model named a story that is good for the company.
    public bool GoodNews => Story is not null && Answer is { Way: WinnerQuestion.Good };
}

// What buying at the first open after a story came to, a round trip's cost off each: to the month's last close, and over a month of
// sessions whenever the month ended, which is the one a buyer could have had without knowing the month was good. Beside the second what
// the index's stocks made on average over the same sessions, and how much of the whole month's rise had already come by that open.
public sealed record WinnerBuy(DateOnly On, decimal Open, double? ToEnd, double? After, double? IndexAfter, double? Already);

// One kind of news over the whole sample: how many winners and how many others had it, the chance that luck alone put as many on the
// winners' side, none where too few had it to tell, and what buying after it made on each side and on every stock of the index as
// often as each side stands in it.
public sealed record WinnerFound(string Kind, int Winners, int Others, double? Chance, int Bought, double? WinnersAfter, double? OthersAfter, double? All, double? IndexOfAll);

// The winners' news counted by code alone.
//
// Half of the stocks drawn are winners because they were drawn so, and in the index ten of some five hundred are. What buying after a
// kind of news would have made is so never the plain average of the sample: each winner stands for as many stocks as the ten do over
// the winners drawn, and each other stock for as many as the rest of its index.
// see: The big winners' news is read beside one other stock of the same month, and the model is never told which is which
public static class WinnerCheck
{
    // How many sessions a buy is held for where the month's end is not waited for, its own among them.
    public const int Held = 21;

    public const string AnyGoodNews = "any good news";

    // What the S&P 500's stocks are charged by: the band of the largest companies. No past size is read for the smaller indexes, which
    // are charged as a company with none stored is.
    const decimal Largest = 2_000_000_000m;

    public static WinnerBuy? BuyOf(WinnerRow row, Func<DateOnly, DateTimeOffset> openOf)
    {
        if (row.Story is not { } story)
        {
            return null;
        }

        var at = 0;

        while (at < row.Sessions.Count && (row.Sessions[at].Open <= 0m || openOf(row.Sessions[at].Day) <= story))
        {
            at++;
        }

        if (at == row.Sessions.Count)
        {
            return null;
        }

        var (bought, last) = (row.Sessions[at], at + Held - 1);
        var end = bought.Day <= row.To ? row.Sessions.LastOrDefault(session => session.Day <= row.To) : null;

        return new WinnerBuy(
            bought.Day,
            bought.Open,
            end is null ? null : Made(end.Close),
            last < row.Sessions.Count ? Made(row.Sessions[last].Close) : null,
            last < row.Sessions.Count ? row.Sessions.Skip(at + 1).Take(Held - 1).Aggregate(1 + bought.IndexInTheDay, (made, session) => made * (1 + session.IndexOnTheDay)) - 1 : null,
            row.Stock.Winner ? Statistic.FromRatio(bought.Open / row.Before - 1m) / row.Stock.Rose : null);

        double Made(decimal close) =>
            Statistic.FromRatio(close / bought.Open - 1m) - (TradeCost.InPercent(row.Stock.Index == "GSPC" ? Largest : null, bought.Open, close) / 100);
    }

    // Any good news first and then each kind of it, every one of them counted as a try.
    public static IReadOnlyList<WinnerFound> Of(IReadOnlyList<WinnerRow> rows, Func<DateOnly, DateTimeOffset> openOf)
    {
        var drawn = rows.GroupBy(row => (row.Stock.Index, row.Stock.Winner)).ToDictionary(kind => kind.Key, kind => kind.Count());
        var kinds = WinnerQuestion.Kinds.Where(kind => kind != StudyQuestion.NotSaid).Prepend(AnyGoodNews).ToArray();
        var bought = rows.Where(row => row.GoodNews).Select(row => (Row: row, Buy: BuyOf(row, openOf))).ToArray();

        return
        [
            .. kinds.Select(kind =>
            {
                var held = bought.Where(one => kind == AnyGoodNews || one.Row.Answer!.Kind == kind).ToArray();
                var (winners, others) = (held.Count(one => one.Row.Stock.Winner), held.Count(one => !one.Row.Stock.Winner));
                var sold = held.Where(one => one.Buy is { After: not null }).Select(one => (one.Row.Stock, Buy: one.Buy!, For: Stands(one.Row.Stock))).ToArray();
                var of = sold.Sum(one => one.For);

                return new WinnerFound(
                    kind,
                    winners,
                    others,
                    held.Length < StudyCheck.Fewest || rows.Count - held.Length < StudyCheck.Fewest
                        ? null
                        : Math.Min(1, kinds.Length * StudyCheck.ByLuck(rows.Count, rows.Count(row => row.Stock.Winner), held.Length, winners, atLeast: true)),
                    sold.Length,
                    Average(sold.Where(one => one.Stock.Winner).Select(one => one.Buy.After!.Value)),
                    Average(sold.Where(one => !one.Stock.Winner).Select(one => one.Buy.After!.Value)),
                    sold.Length == 0 ? null : sold.Sum(one => one.For * one.Buy.After!.Value) / of,
                    sold.Length == 0 ? null : sold.Sum(one => one.For * one.Buy.IndexAfter!.Value) / of);
            }),
        ];

        // How many stocks of its index in a month one drawn stands for.
        double Stands(StudyMonth stock) =>
            1.0 * (stock.Winner ? Winners.WinnerMonths.Ten : stock.Members - Winners.WinnerMonths.Ten) / drawn[(stock.Index, stock.Winner)];

        static double? Average(IEnumerable<double> of) => of.Cast<double?>().Average();
    }
}
