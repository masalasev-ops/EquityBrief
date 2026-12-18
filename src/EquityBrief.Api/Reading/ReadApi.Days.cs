using System.Globalization;
using EquityBrief.Core.Time;

namespace EquityBrief.Api.Reading;

public sealed partial class ReadApi
{
    // The day a stored UTC instant fell on in New York, the day a page names it by: an idea entered at 8:30 pm there on the
    // eighth is stored on the ninth in UTC and was entered on the eighth. A value stored as a day alone is that day.
    // see: Every date and price on a page reads in one form, put there as the page is sent
    public static string DayThere(string stored) =>
        stored.Length > 10 && DateTimeOffset.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at)
            ? SessionZones.NewYorkDay(at).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : stored.Length >= 10 ? stored[..10] : stored;

    public static DateOnly DateThere(string stored) => DateOnly.ParseExact(DayThere(stored), "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
