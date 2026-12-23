using EquityBrief.Core.Bars;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// The trading days the read before a buy counts by, off the exchange's own calendar and in New York's days: how far before its
// pick a stock's news is read from, how long a bad story stops a buy, and how near its results do; and the hours of the morning
// the read has.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: Bad company news stops a buy for 10 trading days from the story's own date
// see: Results due within 5 trading days stop a buy
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
public static class OrderNewsDays
{
    // The trading days before its pick a stock's news is read from.
    public const int Before = 10;

    // The trading days a bad story stops a buy for, the first after its own date the first of them and the last still stopped.
    public const int Stops = 10;

    // The trading days to its results a buy is stopped within, today counting as nought and the last still stopped.
    public const int ResultsWithin = 5;

    public static TimeOnly ReadsFrom { get; } = new(8, 30);

    public static TimeOnly ReadsUntil { get; } = new(9, 25);

    // The first day a stock's news is read from: the tenth trading day before its pick.
    public static DateOnly From(DateOnly picked)
    {
        var day = picked;

        for (var at = 0; at < Before; at++)
        {
            day = ReleaseCalendar.Exchange.SessionBefore(day)!.Value;
        }

        return day;
    }

    // The last day a story of a date stops a buy on: the tenth trading day after it.
    public static DateOnly Through(DateOnly story)
    {
        var day = story;

        for (var at = 0; at < Stops; at++)
        {
            day = ReleaseCalendar.Exchange.SessionAfter(day)!.Value;
        }

        return day;
    }

    // Whether a bad story of a date still stops a buy on a day, the story's own date among the days it stops.
    public static bool StopsOn(DateOnly story, DateOnly day) => story <= day && day <= Through(story);

    // The trading days from a day to a results date, today counting as nought; none for a date gone by or past the calendar.
    public static int? To(DateOnly day, DateOnly results) => ExchangeClosures.SessionsUntil(day, results);

    // The days before the last one read that are asked for again, since a story can reach the feed days after its own date.
    public const int AskedAgain = 3;

    // The first day a stock's news is asked for: the first an order needs, moved on over every stretch already read whole from
    // that day on, less the days asked for again. A stretch that starts past the day reached covers nothing before it.
    // see: Every story and filing read before a buy is kept for good
    public static DateOnly AskFrom(DateOnly need, IEnumerable<(DateOnly From, DateOnly Through)> read, int again = AskedAgain)
    {
        var next = need;

        foreach (var (from, through) in read.OrderBy(stretch => stretch.From).ThenBy(stretch => stretch.Through))
        {
            var reached = through.AddDays(-again);

            next = from <= next && reached > next ? reached : next;
        }

        return next;
    }

    // A story's or a filing's own date: the New York day it came out on.
    public static DateOnly DayOf(DateTimeOffset at) => SessionZones.NewYorkDay(at);

    public static DateTimeOffset At(DateOnly day, TimeOnly time, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(time, DateTimeKind.Unspecified);

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
