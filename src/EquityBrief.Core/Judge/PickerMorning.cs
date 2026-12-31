using System.Globalization;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.Judge;

// The morning the AI stock picker picks a night's stocks in: its task starts it as the store's copy ends, it waits for every
// run writing to end, and it is never stopped or skipped. A night's picks are for the first open after the picker finished,
// that morning's where it finished before 9:30 am in New York and otherwise the next market day's, as Plans and the picker's
// pages say in one line. Where it fails, the Run page and Plans say so with the failure.
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
public static class PickerMorning
{
    // The open in New York a night's picks are bought at.
    public static readonly TimeOnly Open = new(9, 30);

    public const string Opening = "The AI stock picker did not run this morning: ";

    public static string Line(string reason) => Opening + reason;

    // When it starts and which open its picks are for, as the Run page and RUNBOOK state them.
    public const string Times =
        "The AI stock picker starts as the store's copy ends, about 3:35 am ET, once every other run writing has ended, and runs to its end, never stopped or skipped; a night's picks are for that morning's open where it finishes before 9:30 am ET on a market day, and otherwise for the next market day's.";

    // The first open after the picker finished: 9:30 in New York on the first session after the night whose open is later than
    // the instant it finished, the exchange's closures read off its pinned table, and a weekday read as a session past it.
    public static DateOnly OpenFor(DateOnly night, DateTimeOffset finished, TimeZoneInfo zone)
    {
        var day = night.AddDays(1);

        while (!Trades(day) || OpenOf(day, zone) <= finished)
        {
            day = day.AddDays(1);
        }

        return day;
    }

    static bool Trades(DateOnly day) =>
        day >= ExchangeClosures.CoveredFrom && day <= ExchangeClosures.CoveredThrough
            ? ExchangeClosures.IsSession(day)
            : day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday;

    // The open of a day in New York, as an instant.
    public static DateTimeOffset OpenOf(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(Open, DateTimeKind.Unspecified);

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    // The line Plans and the picker's pages draw once the picker has finished the newest night.
    public static string ForTheOpen(DateOnly night, DateOnly open) =>
        $"The AI stock picker's picks of {OrderChanges.Day(night)} are for the open of {OrderChanges.Day(open)}.";

    // The Run page's line saying when the newest night's last paper version ended, in New York.
    public static string PaperEnded(DateOnly night, DateTimeOffset ended, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(ended, zone);
        var on = DateOnly.FromDateTime(local.DateTime);
        var day = on == night.AddDays(1) ? string.Empty : " on " + OrderChanges.Day(on);

        return $"The AI stock picker's last paper version of {OrderChanges.Day(night)} ended at {Quotes.ReachChecks.Words(TimeOnly.FromDateTime(local.DateTime))} ET{day}.";
    }

    // A stock's sessions from a night on as a pick of it buys over them: the night first, then the sessions from the first open
    // after the picker finished, those before it left out; as they stand where none is given.
    public static JudgeBars BuyingFrom(JudgeBars bars, DateOnly? first)
    {
        if (first is not { } from || bars.Sessions.Count < 2 || bars.Sessions[1] >= from)
        {
            return bars;
        }

        int[] kept = [0, .. Enumerable.Range(1, bars.Sessions.Count - 1).Where(at => bars.Sessions[at] >= from)];

        return new JudgeBars(
            [.. kept.Select(at => bars.Sessions[at])],
            [.. kept.Select(at => bars.Opens[at])],
            [.. kept.Select(at => bars.Closes[at])],
            bars.Lows is { } lows ? [.. kept.Select(at => lows[at])] : null) { Splits = bars.Splits, Dividends = bars.Dividends, Deals = bars.Deals };
    }

    public static string Stamp(DateOnly night) => night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
