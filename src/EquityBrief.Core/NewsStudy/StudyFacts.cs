using System.Globalization;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.NewsStudy;

// What code adds to a trade from the stored closes to the day before its buy: how many days old its main story was, how far the stock
// had moved since it, and how far the stock and its index's fund had each moved over the thirty days before. None of them is known where
// no story was named, or where the store holds no close to work it from; a story no session has closed since holds its age alone.
public sealed record StudyFacts(int? StoryDays, double? SinceStory, double? Before, double? FundBefore)
{
    public double? LessFund => Before - FundBefore;
}

// The closes a trade is set beside and its facts are worked from, and nothing later than the day it says.
//
// The fund is held from its last close before the buy to its close of the day the trade ended, or the one before where the strategy
// sells at the open, which is how every page sets a trade beside its fund.
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
public static class StudyBeside
{
    public static StudyFacts FactsOf(
        DateTimeOffset? story,
        DateOnly bought,
        IReadOnlyList<(DateOnly Session, decimal Close)> stock,
        IReadOnlyList<(DateOnly Session, decimal Close)> fund,
        Func<DateOnly, DateTimeOffset> closeOf,
        TimeZoneInfo zone)
    {
        var (own, funds) = (Before(stock, bought), Before(fund, bought));

        if (story is not { } at)
        {
            return new StudyFacts(null, null, Over(own, bought), Over(funds, bought));
        }

        var since = own.LastOrDefault(one => closeOf(one.Session) <= at);

        return new StudyFacts(
            bought.DayNumber - DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime).DayNumber,
            since.Close > 0m && since.Session < own[^1].Session ? Moved(since.Close, own[^1].Close) : null,
            Over(own, bought),
            Over(funds, bought));
    }

    // What the fund made over a trade's own days, none where the store lacks a close at either end.
    public static double? FundOver(IReadOnlyList<(DateOnly Session, decimal Close)> fund, DateOnly bought, DateOnly ended, bool soldAtTheOpen)
    {
        var from = Before(fund, bought).LastOrDefault();
        var to = fund.LastOrDefault(one => soldAtTheOpen ? one.Session < ended : one.Session <= ended);

        return from.Close > 0m && to.Close > 0m ? Moved(from.Close, to.Close) : null;
    }

    // The thirty days before a buy, from the last close at their start.
    static double? Over(IReadOnlyList<(DateOnly Session, decimal Close)> closes, DateOnly bought) =>
        closes.LastOrDefault(one => one.Session <= bought.AddDays(-StudyStories.Days)) is { Close: > 0m } from && closes[^1].Session > from.Session ? Moved(from.Close, closes[^1].Close) : null;

    static IReadOnlyList<(DateOnly Session, decimal Close)> Before(IReadOnlyList<(DateOnly Session, decimal Close)> closes, DateOnly day) =>
        [.. closes.Where(one => one.Session < day)];

    static double Moved(decimal from, decimal to) => Statistic.FromRatio((to / from) - 1m);
}

// The facts by the names a suggestion gives them, each as it is told: days, or per cent with its sign.
public static class StudyFigures
{
    public const string None = "none";

    public const string StoryDays = "days between the main story and the buy";
    public const string SinceStory = "the stock since the main story, in per cent";
    public const string Before = "the stock over the 30 days before, in per cent";
    public const string FundBefore = "the fund over the 30 days before, in per cent";
    public const string LessFund = "the stock less the fund over the 30 days before, in points";

    public static readonly string[] Names = [StoryDays, SinceStory, Before, FundBefore, LessFund];

    public static double? Of(string name, StudyFacts facts) => name switch
    {
        StoryDays => facts.StoryDays,
        SinceStory => facts.SinceStory * 100,
        Before => facts.Before * 100,
        FundBefore => facts.FundBefore * 100,
        LessFund => facts.LessFund * 100,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "no figure of a trade is named so"),
    };

    // The figures in one line, each that is not known said so.
    public static string Told(StudyFacts facts) => string.Join("; ", Names.Select(name => $"{name}: {Said(name, facts)}"));

    static string Said(string name, StudyFacts facts) =>
        Of(name, facts) is not { } held ? "not known"
            : name == StoryDays ? held.ToString("0", CultureInfo.InvariantCulture)
            : held.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
}
