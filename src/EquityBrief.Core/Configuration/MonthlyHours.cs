using System.Globalization;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.Configuration;

// The hours the operator may give the monthly run and its sums, so their work is split over nights: 10 pm to 8 am in New York on
// Saturday and Sunday nights, and from the picks proof's end to 8 am after a night of the week. Given them, no step starts outside
// them and one under way is finished; given none, each step starts as it would without them.
// see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days
public static class MonthlyHours
{
    // The operator's word under the data root, written by tools/monthly --hours and read before each step.
    public const string FileName = "monthly-hours";

    public const string Nights = "nights";

    // In New York.
    public static readonly TimeOnly Opens = new(22, 0);
    public static readonly TimeOnly Closes = new(8, 0);

    // In UTC, as the jobs beside them start: when the picks proof has ended after a night of the week, and when the off-peak run's
    // labelling may take the local model, which it can hold until the news is read before the open.
    public static readonly TimeOnly ProofEnds = new(8, 15);
    public static readonly TimeOnly LabellingStarts = new(10, 0);

    // How far into a stretch a step longer than the whole of it may still start.
    public static readonly TimeSpan FirstPart = TimeSpan.FromHours(1);

    public static bool Given(string dataRoot)
    {
        var file = Path.Combine(dataRoot, FileName);

        try
        {
            return File.Exists(file) && File.ReadAllText(file).Trim() == Nights;
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // When a step may start: now, where it should end by the close of the stretch open now, or as the next stretch that takes it
    // opens. A step longer than the whole stretch starts in its first part and runs past its close. One that asks the local model
    // should end before the labelling starts on a morning the news is read before the open, Monday to Friday.
    public static DateTimeOffset StartsAt(DateTimeOffset now, TimeZoneInfo zone, TimeSpan length, bool asksTheModel = false)
    {
        for (var morning = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime); ; morning = morning.AddDays(1))
        {
            var opens = morning.DayOfWeek is DayOfWeek.Sunday or DayOfWeek.Monday
                ? InNewYork(morning.AddDays(-1), Opens, zone)
                : new DateTimeOffset(morning.ToDateTime(ProofEnds), TimeSpan.Zero);
            var closes = InNewYork(morning, Closes, zone);
            var by = asksTheModel && morning.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
                ? new DateTimeOffset(morning.ToDateTime(LabellingStarts), TimeSpan.Zero)
                : closes;
            var at = now > opens ? now : opens;

            if (at < by && (at + length <= by || (by == closes && length > closes - opens && at < opens + FirstPart)))
            {
                return at;
            }
        }
    }

    // What a step waits for where hours are given and it may not start yet, in the words its log says; none otherwise.
    public static string? Until(string dataRoot, IClock clock, TimeSpan length, bool asksTheModel = false)
    {
        var now = clock.UtcNow;

        return Given(dataRoot) && StartsAt(now, clock.SessionZone, length, asksTheModel) is var at && at > now
            ? "its hours open at " + Said(at, clock.SessionZone)
            : null;
    }

    static string Said(DateTimeOffset at, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(at, zone);

        return local.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant() + " ET on " + local.ToString("ddd d MMM", CultureInfo.InvariantCulture);
    }

    static DateTimeOffset InNewYork(DateOnly day, TimeOnly time, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(time);

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
