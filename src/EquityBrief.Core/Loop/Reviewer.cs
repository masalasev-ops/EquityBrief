using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace EquityBrief.Core.Loop;

// From 24.36 one past case the reviewer matches a pick among: a stock's readings on a session, the session its trade under
// the plan closed on, what it made per $1 risked and whether it reached its take-profit before its stop.
public sealed record ReviewCase(string Ticker, DateOnly Session, DateOnly ClosedOn, IReadOnlyList<double?> Readings, double? Result, bool? Won);

// What history expected of a pick: the cases matched, those that reached the take-profit before the stop, and their mean
// result per $1 risked.
public sealed record Expectation(int Cases, int Reached, double Mean)
{
    public double Share => Cases == 0 ? 0 : 1.0 * Reached / Cases;
}

// From 24.36 the reviewer, by code with no model and no request: for a pick, the past cases most like it under the same plan
// that had closed before its night, matched as the cards match the setups like a pick, at most 250 and drawing no figure under
// 30; and the same for a seeded draw of the night's members, so a rule reads as better or worse than random by history. Its
// line names no stock and no date.
// see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way
public static class Reviewer
{
    // The most cases matched and the fewest a figure is drawn from, as the cards match the setups like a pick.
    public static int Nearest => SimilarSetups.Nearest;

    public static int Fewest => SimilarSetups.Fewest;

    // The members drawn at random on a night for each plan.
    public const int RandomMembers = 100;

    public const string TooFew = "Too few past cases like this one to count.";

    // A stock's readings on a night as the list stands now: a row stored before readings joined the list is its first
    // readings, the rest unknown, since the list only ever grows at its end; none where the row is longer than the list.
    // see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first
    public static double?[]? AsListed(IReadOnlyList<double?> stored, int listed)
    {
        if (stored.Count > listed)
        {
            return null;
        }

        var readings = new double?[listed];

        for (var at = 0; at < stored.Count; at++)
        {
            readings[at] = stored[at];
        }

        return readings;
    }

    // What history expected of a pick on a night: the cases closed before the night holding every reading matched on, the
    // pick's own stock left out, matched on those readings; none where the pick holds none of them or fewer than the fewest
    // are matched.
    public static Expectation? Expect(IReadOnlyList<ReviewCase> cases, DateOnly night, string ticker, IReadOnlyList<double?> readings, IReadOnlyList<int> matchedOn, IReadOnlyList<string> columns, ChanceForm form)
    {
        if (matchedOn.Count == 0 || matchedOn.Any(place => readings[place] is null))
        {
            return null;
        }

        ReviewCase[] closed = [.. cases.Where(one => one.ClosedOn < night && matchedOn.All(place => one.Readings[place] is not null))];
        var places = closed.Select(one => one.Session).Distinct().Order().Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        SimilarSetup[] setups =
        [
            .. closed.Select(one => new SimilarSetup(one.Ticker, places[one.Session], [.. matchedOn.Select(place => one.Readings[place]!.Value)], 0, one.Result, one.Won)),
        ];

        return SimilarSetups.Match(setups, ticker, [.. matchedOn.Select(place => readings[place]!.Value)], columns, form)?.Chance is { } chance
            ? new Expectation(chance.Count, chance.Won, chance.Mean)
            : null;
    }

    // The past cases most like a pick on a night, nearest first, matched as its expectation matches them: closed before the
    // night, holding every reading matched on, the pick's own stock left out, at most the nearest so many and a stock once
    // within any 21 sessions; every one matched, under the fewest too, none where the pick holds none of the readings.
    public static IReadOnlyList<ReviewCase> MostLike(IReadOnlyList<ReviewCase> cases, DateOnly night, string ticker, IReadOnlyList<double?> readings, IReadOnlyList<int> matchedOn)
    {
        if (matchedOn.Count == 0 || matchedOn.Any(place => readings[place] is null))
        {
            return [];
        }

        ReviewCase[] closed = [.. cases.Where(one => one.ClosedOn < night && matchedOn.All(place => one.Readings[place] is not null))];
        var places = closed.Select(one => one.Session).Distinct().Order().Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var of = new Dictionary<SimilarSetup, ReviewCase>(ReferenceEqualityComparer.Instance);
        var setups = new List<SimilarSetup>(closed.Length);

        foreach (var one in closed)
        {
            var setup = new SimilarSetup(one.Ticker, places[one.Session], [.. matchedOn.Select(place => one.Readings[place]!.Value)], 0, one.Result, one.Won);

            of[setup] = one;
            setups.Add(setup);
        }

        return [.. SimilarSetups.MostLike(setups, ticker, [.. matchedOn.Select(place => readings[place]!.Value)]).Select(setup => of[setup])];
    }

    // The night's members drawn for a plan: each ordered by the hash of the index, the night, the plan and its code, the first
    // so many kept, so the same draw is made again from the same night.
    public static IReadOnlyList<string> Draw(IEnumerable<string> members, string index, DateOnly night, string plan, int count = RandomMembers) =>
    [
        .. members
            .Distinct(StringComparer.Ordinal)
            .OrderBy(ticker => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{index}|{night:yyyy-MM-dd}|{plan}|{ticker}")))), StringComparer.Ordinal)
            .ThenBy(ticker => ticker, StringComparer.Ordinal)
            .Take(count),
    ];

    // The random draw's figure: the mean of the expected results of the drawn members holding one, none where none does.
    public static double? RandomMean(IEnumerable<Expectation?> drawn)
    {
        double[] means = [.. drawn.OfType<Expectation>().Select(one => one.Mean)];

        return means.Length == 0 ? null : means.Average();
    }

    public const string TooFewHoldings = "Too few past holdings like this one to count.";

    // What a sector heavyweights card says where the line would be: its book's past holdings are stored nowhere a holding
    // could be matched among.
    public const string NoHoldings = "No past holdings of this setup are stored to compare with.";

    // The average month's length in days, which a holding's months are read by.
    public const double DaysAMonth = 365.25 / 12;

    // A book's holding judged as the operator ruled: its edge over the index's stocks over the hold, in percentage points
    // a month of the days it was held; none where it was held no day.
    // see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks
    public static double? PointsAMonth(double edge, DateOnly bought, DateOnly sold) =>
        sold.DayNumber - bought.DayNumber is var days && days > 0 ? edge * 100 / (days / DaysAMonth) : null;

    // The line a book's holding carries: what the past holdings like it did against the index's stocks over their hold, or
    // that too few closed before its night to count.
    public static string BookLine(Expectation? expectation) =>
        expectation is not { } held
            ? TooFewHoldings
            : string.Create(CultureInfo.InvariantCulture, $"Past holdings most like this one: of the {held.Cases} most like it, {held.Reached} ({held.Share * 100:0}%) beat the index's stocks over the hold; on average {held.Mean:+0.0;-0.0;0.0} points a month against them.");

    // How a past case is counted as one that ended well, as the plan it was run under counts it: at its take-profit before its
    // stop; for a plan naming no take-profit, above what it was bought at; and for one selling half at its take-profit and the
    // rest on a rising stop, at either.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    public const string ReachedTheTakeProfit = "reached the take-profit before the stop";

    public const string EndedAboveTheirBuy = "ended above their buy";

    public const string ReachedOrTrailed = "reached the take-profit or were sold at a stop that had risen";

    // What a rule's past cases were run under: its setup's own settings, and never the plan its card draws.
    public const string TheSetup = "this setup";

    // The line a pick's card draws: what the cases like it did and what they were run under, a rule's from the first year its long
    // history is read, their mean with its trading costs taken off, or that too few closed before its night to count.
    public static string Line(Expectation? expectation, string under = TheSetup, string ended = ReachedTheTakeProfit) =>
        expectation is not { } held
            ? TooFew
            : string.Create(CultureInfo.InvariantCulture, $"Past cases most like this one: of the {held.Cases} most like it under {under}{(under == TheSetup ? $" since {History.LongLedger.From.Year}" : string.Empty)}, {held.Reached} ({held.Share * 100:0}%) {ended}; on average they {Averaged(held.Mean)} after trading costs.");

    // What a case made or lost on average in words, and neither where it rounds to no cent.
    static string Averaged(double mean)
    {
        var size = Math.Round(Math.Abs(mean), 2, MidpointRounding.AwayFromZero);

        return size == 0
            ? "neither made nor lost money"
            : $"{(mean < 0 ? "lost" : "made")} {size.ToString(SignedFigure.Cents, CultureInfo.InvariantCulture)} per $1 risked";
    }
}
