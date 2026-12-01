using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;

namespace EquityBrief.Core.Loop;

// One stock as a book's walk reads it, each array a session of the panel's calendar: its prices, NaN where it holds no bar;
// whether it is a member of the index that session; its company value, NaN where none is read; and each reading a book may
// rank by, NaN where it holds none.
public sealed record BookMember(
    string Ticker,
    double[] Open,
    double[] High,
    double[] Low,
    double[] Close,
    bool[] Member,
    double[] CompanyValue,
    IReadOnlyDictionary<string, double[]> Readings);

// An index's members over its calendar, which a book is walked over.
public sealed record BookPanel(DateOnly[] Calendar, IReadOnlyList<BookMember> Members);

// One calendar month a book held: its last session, the account's return over it and the equal-weighted hold's of the
// index's members, and the book's points against it.
public sealed record BookMonth(DateOnly Ended, double Book, double Benchmark)
{
    public double Points => (Book - Benchmark) * 100;
}

// One buy or sale the walk made: the stock, the session, the shares, the price and why, and what it paid to trade.
public sealed record BookTrade(string Ticker, DateOnly Session, double Shares, double Price, string Why, double Cost);

// What a book's walk made: each whole month against the equal-weighted hold, the account's share held in stocks on average,
// every trade in the order made, and the account's value each session from its first reshuffle.
public sealed record BookWalked(IReadOnlyList<BookMonth> Months, double? Invested, IReadOnlyList<BookTrade> Trades, IReadOnlyList<double> Values);

// A book idea walked over every member of its index: on each reshuffle session every member holding each reading it ranks by
// is placed in that reading's tenth among the index's members, the cut points read over 2005 to 2018 alone, and scored by the
// weighted sum, the lowest tenths scoring most where a reading ranks lowest first; at the next open the members leaving the top
// are sold and the top held, each at the same share of the account and never more than a tenth of it, the rest in cash.
// Between reshuffles a holding sells on its stop or its take-profit, its stop set in typical days under its first buy, and a
// sold place waits in cash for the next reshuffle. Every buy and sale pays half the published spread for the stock's value and
// price, as the rules' trades do. It is judged each whole month in points against an equal-weighted hold of the index's members.
// see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
public static class BookWalk
{
    public const double MostOfTheAccount = 0.10;

    public const int TypicalSessions = 14;

    public const string Reshuffled = "reshuffle";

    public const string Stopped = "stop";

    public const string TookProfit = "take-profit";

    public const string LeftTheData = "no more prices";

    // The share of the account each holding is bought at: an equal share of the book, never over a tenth.
    public static double ShareOf(int holds) => Math.Min(1.0 / holds, MostOfTheAccount);

    // Each reading's cut points over every member-session of 2005 to 2018 holding it; none where it holds too few.
    public static IReadOnlyDictionary<string, double[]> CutsOf(BookPanel panel, IEnumerable<string> readings)
    {
        var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal);

        foreach (var reading in readings.Distinct(StringComparer.Ordinal))
        {
            var early = panel.Members.SelectMany(member => member.Readings.TryGetValue(reading, out var values)
                ? values.Where((value, at) => panel.Calendar[at].Year <= IdeaTester.EarlyThrough && member.Member[at])
                : []);

            if (IdeaGrammar.CutsOf(early) is { } held)
            {
                cuts[reading] = held;
            }
        }

        return cuts;
    }

    // A member's score on a session: each reading's tenth, or eleven less it where lowest ranks first, times its weight,
    // summed; none where it is no member that session, holds no close or lacks a reading or its cut points.
    public static int? ScoreOf(BookLine line, BookMember member, int at, IReadOnlyDictionary<string, double[]> cuts)
    {
        if (!member.Member[at] || !double.IsFinite(member.Close[at]))
        {
            return null;
        }

        var score = 0;

        foreach (var weight in line.Weights)
        {
            if (!cuts.TryGetValue(weight.Reading, out var levels) || !member.Readings.TryGetValue(weight.Reading, out var values) || !double.IsFinite(values[at]))
            {
                return null;
            }

            var tenth = IdeaGrammar.TenthOf(values[at], levels);

            score += weight.Weight * (weight.Highest ? tenth : IdeaGrammar.Tenths + 1 - tenth);
        }

        return score;
    }

    // The members a book holds after a session: the highest-scored, a tie by ticker.
    public static IReadOnlyList<int> TopOf(BookLine line, BookPanel panel, int at, IReadOnlyDictionary<string, double[]> cuts) =>
    [
        .. panel.Members.Select((member, place) => (place, Score: ScoreOf(line, member, at, cuts)))
            .Where(one => one.Score is not null)
            .OrderByDescending(one => one.Score)
            .ThenBy(one => panel.Members[one.place].Ticker, StringComparer.Ordinal)
            .Take(line.Holds)
            .Select(one => one.place),
    ];

    // Each member's typical daily move: Wilder's average of its true ranges over 14 sessions, NaN until it holds them and on a
    // session it holds no bar.
    public static double[] TypicalOf(BookMember member)
    {
        var typical = new double[member.Close.Length];
        var (count, average, previous) = (0, 0.0, double.NaN);

        for (var at = 0; at < typical.Length; at++)
        {
            typical[at] = double.NaN;

            if (!double.IsFinite(member.High[at]) || !double.IsFinite(member.Low[at]) || !double.IsFinite(member.Close[at]))
            {
                continue;
            }

            var range = double.IsFinite(previous)
                ? Math.Max(member.High[at] - member.Low[at], Math.Max(Math.Abs(member.High[at] - previous), Math.Abs(member.Low[at] - previous)))
                : member.High[at] - member.Low[at];

            previous = member.Close[at];
            count++;
            average = count <= TypicalSessions ? average + ((range - average) / count) : average + ((range - average) / TypicalSessions);

            if (count >= TypicalSessions)
            {
                typical[at] = average;
            }
        }

        return typical;
    }

    // Half the published spread on a trade of a share count at a price, for the stock's company value that session.
    public static double CostOf(double shares, double price, double companyValue)
    {
        var value = double.IsFinite(companyValue) && companyValue > 0 ? (decimal?)Statistic.ToPrice(companyValue) : null;

        return Math.Abs(shares) * price * Statistic.FromPrice(TradeCost.SpreadPercent(TradeCost.ValueBand(value), Statistic.ToPrice(price))) / 200.0;
    }

    sealed class Holding(int member, double shares, double stop, double target)
    {
        public int Member { get; } = member;

        public double Shares { get; set; } = shares;

        public double Stop { get; } = stop;

        public double Target { get; } = target;

        public bool HalfTaken { get; set; }
    }

    // The book walked from its first session holding a full top to the calendar's last.
    public static BookWalked Walk(BookLine line, BookPanel panel)
    {
        var calendar = panel.Calendar;
        var members = panel.Members;
        var cuts = CutsOf(panel, line.Weights.Select(weight => weight.Reading));
        var typical = members.Select(TypicalOf).ToArray();
        var last = new double[members.Count];
        var trades = new List<BookTrade>();
        var values = new List<double>();
        var share = ShareOf(line.Holds);

        Array.Fill(last, double.NaN);

        var first = Enumerable.Range(0, calendar.Length).FirstOrDefault(at => TopOf(line, panel, at, cuts).Count == line.Holds, -1);

        if (first < 0)
        {
            return new BookWalked([], null, [], []);
        }

        var cash = 1.0;
        var held = new List<Holding>();
        IReadOnlyList<int>? pending = null;
        var invested = new List<double>();

        void Trade(Holding holding, double shares, double price, int at, string why)
        {
            var member = members[holding.Member];
            var cost = CostOf(shares, price, member.CompanyValue[at]);

            cash -= (shares * price) + cost;
            holding.Shares += shares;
            trades.Add(new BookTrade(member.Ticker, calendar[at], shares, price, why, cost));
        }

        for (var at = first; at < calendar.Length; at++)
        {
            for (var one = 0; one < members.Count; one++)
            {
                if (double.IsFinite(members[one].Close[at]))
                {
                    last[one] = members[one].Close[at];
                }
            }

            // The reshuffle decided at the close before, made at this open: leavers sold, then the top set to its share.
            if (pending is { } top)
            {
                double PriceAt(int member) => double.IsFinite(members[member].Open[at]) ? members[member].Open[at] : last[member];

                var worth = cash + held.Sum(holding => holding.Shares * PriceAt(holding.Member));

                foreach (var leaving in held.Where(holding => !top.Contains(holding.Member)).ToArray())
                {
                    Trade(leaving, -leaving.Shares, PriceAt(leaving.Member), at, Reshuffled);
                    held.Remove(leaving);
                }

                foreach (var member in top)
                {
                    if (!double.IsFinite(members[member].Open[at]))
                    {
                        continue;
                    }

                    var open = members[member].Open[at];
                    var wanted = share * worth / open;
                    var holding = held.FirstOrDefault(one => one.Member == member);

                    if (holding is null)
                    {
                        var risk = line.StopDays is { } days ? days * typical[member][at - 1] : double.NaN;

                        if (line.StopDays is not null && !(risk > 0 && open - risk > 0))
                        {
                            continue;
                        }

                        holding = new Holding(member, 0, line.StopDays is null ? double.NaN : open - risk, line.Multiple is { } times && line.StopDays is not null ? open + (times * risk) : double.NaN);
                        held.Add(holding);
                    }

                    if (Math.Abs(wanted - holding.Shares) > 1e-12)
                    {
                        Trade(holding, wanted - holding.Shares, open, at, Reshuffled);
                    }
                }

                pending = null;
            }

            // Between reshuffles: the stop first, the open below it selling at the open; then the take-profit, the open above it
            // selling at the open.
            foreach (var holding in held.ToArray())
            {
                var member = members[holding.Member];

                if (!double.IsFinite(member.Low[at]) || !double.IsFinite(member.High[at]))
                {
                    continue;
                }

                var open = double.IsFinite(member.Open[at]) ? member.Open[at] : member.Close[at];

                if (double.IsFinite(holding.Stop) && member.Low[at] <= holding.Stop)
                {
                    Trade(holding, -holding.Shares, Math.Min(open, holding.Stop), at, Stopped);
                    held.Remove(holding);
                }
                else if (double.IsFinite(holding.Target) && !holding.HalfTaken && member.High[at] >= holding.Target)
                {
                    var sold = line.Shape == IdeaGrammar.Half ? holding.Shares / 2 : holding.Shares;

                    Trade(holding, -sold, Math.Max(open, holding.Target), at, TookProfit);

                    if (line.Shape == IdeaGrammar.Half)
                    {
                        holding.HalfTaken = true;
                    }
                    else
                    {
                        held.Remove(holding);
                    }
                }
            }

            // A holding whose stock holds no price on any later session is sold at its last close.
            foreach (var holding in held.Where(holding => !members[holding.Member].Close.Skip(at + 1).Any(double.IsFinite) && at < calendar.Length - 1).ToArray())
            {
                Trade(holding, -holding.Shares, last[holding.Member], at, LeftTheData);
                held.Remove(holding);
            }

            var stocks = held.Sum(holding => holding.Shares * last[holding.Member]);
            var value = cash + stocks;

            values.Add(value);
            invested.Add(value > 0 ? stocks / value : 0);

            if ((at - first) % line.Reshuffle == 0 && at < calendar.Length - 1)
            {
                pending = TopOf(line, panel, at, cuts);
            }
        }

        return new BookWalked(MonthsOf(panel, first, values), invested.Count == 0 ? null : invested.Average(), trades, values);
    }

    // Each whole month from the first session: the account's return and the equal-weighted hold's of every member holding a
    // close on the session and the one before, the calendar's last month left out as not yet whole.
    static IReadOnlyList<BookMonth> MonthsOf(BookPanel panel, int first, IReadOnlyList<double> values)
    {
        var calendar = panel.Calendar;
        var months = new List<BookMonth>();
        var (bookStart, benchStart, bench) = (1.0, 1.0, 1.0);

        for (var at = first; at < calendar.Length; at++)
        {
            if (at > first)
            {
                var moves = panel.Members
                    .Where(member => member.Member[at] && double.IsFinite(member.Close[at]) && double.IsFinite(member.Close[at - 1]) && member.Close[at - 1] > 0)
                    .Select(member => (member.Close[at] / member.Close[at - 1]) - 1)
                    .ToArray();

                bench *= 1 + (moves.Length == 0 ? 0 : moves.Average());
            }

            var ends = at == calendar.Length - 1 || calendar[at + 1].Month != calendar[at].Month;

            if (ends && at < calendar.Length - 1)
            {
                var book = values[at - first];

                months.Add(new BookMonth(calendar[at], (book / bookStart) - 1, (bench / benchStart) - 1));
                (bookStart, benchStart) = (book, bench);
            }
        }

        return months;
    }

    // A book's figures for the one tester: each whole month's points as a pick on its last session, the early years' mean and
    // the later years' blocks of 63 sessions, a block counted once its last session has passed.
    public static IdeaFigures FiguresOf(BookWalked walked, Func<DateOnly, int> sessionOf, int newest) =>
        IdeaTester.FiguresOf([.. walked.Months.Select(month => new IdeaPick(month.Ended, month.Points))], sessionOf, newest, 0);
}
