using EquityBrief.Core.Bars;
using EquityBrief.Core.Quotes;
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

    // The slot the morning's read keeps its answers under, the one read of a day that stops a buy.
    public const string MorningSlot = "08:30";

    public static TimeOnly ReadsFrom { get; } = new(8, 30);

    public static TimeOnly ReadsUntil { get; } = new(9, 25);

    // Whether a day's read before the open may still answer at an instant.
    public static bool StillToRead(DateOnly day, DateTimeOffset now) => now < At(day, ReadsUntil, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));

    // How far ahead of its time a scheduler's start is still that time's own.
    static readonly TimeSpan Early = TimeSpan.FromMinutes(5);

    // Whether a start of the price checks' task is its day's read before the open and none of its checks: on a trading day, one
    // before the first check's time.
    // see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
    public static bool BeforeTheChecks(DateTimeOffset started, TimeZoneInfo zone)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(started, zone).DateTime);

        return ExchangeClosures.IsSession(day) && started < At(day, ReachChecks.Slots[0], zone) - Early;
    }

    // Whether a day's read may begin at an instant.
    public static bool MayBegin(DateOnly day, DateTimeOffset now, TimeZoneInfo zone) => now >= At(day, ReadsFrom, zone) - Early;

    // The first day a stock's news is read from: the tenth trading day before its pick.
    public static DateOnly From(DateOnly picked) => Step(picked, -Before);

    // The last day a story of a date stops a buy on: the tenth trading day after it.
    public static DateOnly Through(DateOnly story) => Step(story, Stops);

    // The trading day so many after a day, or before it where the count is under nought.
    public static DateOnly Step(DateOnly day, int sessions)
    {
        for (var at = 0; at < Math.Abs(sessions); at++)
        {
            day = (sessions < 0 ? ReleaseCalendar.Exchange.SessionBefore(day) : ReleaseCalendar.Exchange.SessionAfter(day))!.Value;
        }

        return day;
    }

    // The first trading day from a day on, itself where it is one.
    public static DateOnly OnOrAfter(DateOnly day) => ReleaseCalendar.Exchange.IsSession(day) == true ? day : Step(day, 1);

    // The first session whose close comes after an instant, a day that closes early by its own hour.
    public static DateOnly FirstToClose(DateTimeOffset after)
    {
        var day = OnOrAfter(DayOf(after));

        return ClosesAt(day) > after ? day : Step(day, 1);
    }

    // The first session the shares trade whole after an instant, one that opens at it among them.
    public static DateOnly FirstWhole(DateTimeOffset after)
    {
        var day = OnOrAfter(DayOf(after));

        return Hours(day).Open >= after ? day : Step(day, 1);
    }

    // The first morning whose read finds what came out at an instant.
    public static DateOnly FirstRead(DateTimeOffset at)
    {
        var day = OnOrAfter(DayOf(at));

        return At(day, ReadsFrom, SessionZones.ResolveSessionZone(SessionZones.UnitedStates)) >= at ? day : Step(day, 1);
    }

    // When the morning before a day's was read, which every read of the day takes its industries' news from.
    // see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing
    public static DateTimeOffset ReadBefore(DateOnly day) => At(Step(OnOrAfter(day), -1), ReadsFrom, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));

    // The instant a session closes at.
    public static DateTimeOffset ClosesAt(DateOnly session) => Hours(session).Close;

    static (DateTimeOffset Open, DateTimeOffset Close) Hours(DateOnly session) => RegularSession.On(session, SessionZones.ResolveSessionZone(SessionZones.UnitedStates))!.Value;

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
