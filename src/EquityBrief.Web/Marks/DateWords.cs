using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Time;

namespace EquityBrief.Web.Marks;

// Every date and time a page draws, in one form: "11 Dec 2026", "Dec 2026" for a month and "3:05 pm ET" for a time of day. The store
// and the sentences it keeps hold a date as 2026-12-11 and an instant in UTC, and both are put into the reader's as a page is sent.
// see: Every date and price on a page reads in one form, put there as the page is sent
public static partial class DateWords
{
    static readonly TimeZoneInfo NewYork = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Read(string text)
    {
        if (!Any().IsMatch(text))
        {
            return text;
        }

        var put = Instant().Replace(text, found => At(found, out var at) ? On(at) : found.Value);

        put = TimeThenDay().Replace(put, found => At(found, out var at) ? At(at) : found.Value);
        put = DayAndClock().Replace(put, found => DateOnly.TryParseExact(found.Groups["day"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && Twelve(found.Groups["time"].Value) is { } time ? Of(day) + ", " + time + " ET" : found.Value);
        put = DayAndSecond().Replace(put, found => DateOnly.TryParseExact(found.Groups["day"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && Twelve(found.Groups["time"].Value) is { } time ? Of(day) + ", " + time : found.Value);
        put = ClockThere().Replace(put, found => Twelve(found.Groups["time"].Value) is { } time ? time + " ET" : found.Value);
        put = StoredDay().Replace(put, found => DateOnly.TryParseExact(found.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? Of(day) : found.Value);

        return StoredMonth().Replace(put, found => DateOnly.TryParseExact(found.Value + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month) ? OfMonth(month) : found.Value);
    }

    public static string Of(DateOnly day) => day.ToString("d MMM yyyy", Invariant);

    public static string OfMonth(DateOnly month) => month.ToString("MMM yyyy", Invariant);

    // A line a run wrote of itself, which may state a time in UTC with no day: that time on the day the run wrote it.
    public static string Clocks(string text, DateTimeOffset written) =>
        UtcClock().Replace(
            text,
            found => found.Groups["day"].Success || !TimeOnly.TryParseExact(found.Groups["time"].Value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
                ? found.Value
                : Clock(new DateTimeOffset(DateOnly.FromDateTime(written.UtcDateTime).ToDateTime(time), TimeSpan.Zero)));

    // An instant's day and time of day in New York: "12 Dec 2026, 7:00 am ET".
    public static string On(DateTimeOffset at) => Of(Day(at)) + ", " + Clock(at);

    // The same inside a sentence: "7:00 am ET on 12 Dec 2026".
    public static string At(DateTimeOffset at) => Clock(at) + " on " + Of(Day(at));

    // An instant's time of day in New York alone.
    public static string Clock(DateTimeOffset at) => Twelve(TimeZoneInfo.ConvertTime(at, NewYork)) + " ET";

    // The day an instant falls on in New York, which is the day before its own in UTC for an evening there.
    public static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, NewYork).DateTime);

    static string Twelve(DateTimeOffset there) => there.ToString("h:mm", Invariant) + (there.Hour < 12 ? " am" : " pm");

    static string? Twelve(string time) =>
        TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at.ToString("h:mm", Invariant) + (at.Hour < 12 ? " am" : " pm") : null;

    static bool At(Match found, out DateTimeOffset at) =>
        DateTimeOffset.TryParse(found.Groups["day"].Value + "T" + found.Groups["time"].Value + ":00Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out at);

    [GeneratedRegex(@"\d{4}-\d\d|\d\d:\d\d ET\b", RegexOptions.CultureInvariant)]
    private static partial Regex Any();

    [GeneratedRegex(@"(?<![\w.-])(?<day>\d{4}-\d\d-\d\d)[T ](?<time>\d\d:\d\d)(?::\d\d(?:\.\d+)?)?(?:Z| UTC)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Instant();

    [GeneratedRegex(@"(?<![\w.:-])(?<time>\d\d:\d\d)(?::\d\d)? UTC on (?<day>\d{4}-\d\d-\d\d)(?![\w-])", RegexOptions.CultureInvariant)]
    private static partial Regex TimeThenDay();

    [GeneratedRegex(@"(?<![\w.-])(?<day>\d{4}-\d\d-\d\d) (?<time>\d\d:\d\d) ET\b", RegexOptions.CultureInvariant)]
    private static partial Regex DayAndClock();

    // A day and a time with no zone said, as a filing states the one it took effect at, which keeps none.
    [GeneratedRegex(@"(?<![\w.-])(?<day>\d{4}-\d\d-\d\d) (?<time>\d\d:\d\d):\d\d(?![\d:]| ?UTC| ?ET)", RegexOptions.CultureInvariant)]
    private static partial Regex DayAndSecond();

    [GeneratedRegex(@"(?<![\w.:-])(?<time>\d\d:\d\d) ET\b", RegexOptions.CultureInvariant)]
    private static partial Regex ClockThere();

    [GeneratedRegex(@"(?<![\w.:-])(?<day>\d{4}-\d\d-\d\d[T ])?(?<time>\d\d:\d\d)(?::\d\d)?(?: UTC|Z)\b(?! on \d{4}-)", RegexOptions.CultureInvariant)]
    private static partial Regex UtcClock();

    // Not a part of a longer code or a file's name, whose words are its own.
    [GeneratedRegex(@"(?<![\w./-])(?:19|20)\d\d-(?:0[1-9]|1[0-2])-(?:0[1-9]|[12]\d|3[01])(?![\w/-]|\.\w)", RegexOptions.CultureInvariant)]
    private static partial Regex StoredDay();

    [GeneratedRegex(@"(?<![\w./-])(?:19|20)\d\d-(?:0[1-9]|1[0-2])(?![\w/-]|\.\w)", RegexOptions.CultureInvariant)]
    private static partial Regex StoredMonth();
}
