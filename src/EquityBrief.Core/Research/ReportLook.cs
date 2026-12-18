using System.Globalization;
using EquityBrief.Core.Providers;

namespace EquityBrief.Core.Research;

// What a pass's look at a stock's own news and filings since its report found: the newest filing the archive holds and
// the stock's articles by the New York day each was published.
public sealed record ReportLooked(DateOnly? NewestFiling, IReadOnlyList<DateOnly> ArticleDays);

// The look a research pass takes before it decides a stock's report is not due: the stock's own news and filings since
// its report was written, fetched in the same pass from the providers it reads that stock's documents from, judged by
// the same triggers the stored ones are, and the words its row is settled in.
// see: A research pass looks at a stock's own news and filings since its report before it decides the report is not due
public static class ReportLook
{
    // What a pass whose look could not be read came to: it writes nothing, spends nothing on writing and is judged again
    // on the next run, since it is neither a pass that ran nor one that found nothing.
    public const string CouldNotTell = "could not tell";

    // The newest filing of the stored one and the one the look found.
    public static DateOnly? NewestFiling(DateOnly? stored, ReportLooked looked) =>
        looked.NewestFiling is { } found && (stored is not { } held || found > held) ? found : stored;

    // The stored pulse with the look's articles counted on each weekday the night has not counted, up to the night: a
    // day the night counted keeps its count, so the window is read on the scale its own baseline was.
    public static IReadOnlyList<PulseSession> Pulse(IReadOnlyList<PulseSession> stored, ReportLooked looked, DateOnly night)
    {
        var counted = stored.Select(day => day.Session).ToHashSet();
        var added = looked.ArticleDays
            .Where(day => day <= night && !counted.Contains(day) && day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            .GroupBy(day => day)
            .Select(day => new PulseSession(day.Key, day.Count()));

        return [.. stored.Concat(added).OrderBy(day => day.Session)];
    }

    // The days of a look's news, from the report's date to the night, asked a month at a time as a pass asks.
    public static IReadOnlyList<(DateOnly From, DateOnly To)> NewsWindow(DateOnly report, DateOnly night) =>
        report <= night ? [(report, night)] : [];

    // The row of a look that found nothing to fire a trigger.
    public static string NothingNew(DateOnly report, DateTimeOffset checkedAt, TimeZoneInfo zone) =>
        $"nothing new since its report of {Day(report)} (no filing, earnings or news jump, checked {Time(checkedAt, zone)})";

    // The row of a look that could not be read, naming which fetch, the stock and when.
    public static string Failed(string fetch, string ticker, DateTimeOffset at, TimeZoneInfo zone) =>
        $"{CouldNotTell}: the {fetch} fetch for {ticker} failed at {Time(at, zone)}";

    // The row of a look that found no filer to ask the archive for.
    public static string NoFiler(string ticker, DateTimeOffset at, TimeZoneInfo zone) =>
        $"{CouldNotTell}: no filer is stored for {ticker}, so its filings could not be fetched at {Time(at, zone)}";

    // The articles of a look, each by the New York day it was published.
    public static IReadOnlyList<DateOnly> Days(IEnumerable<NewsArticle> articles, TimeZoneInfo zone) =>
        [.. articles.Select(article => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(article.Published, zone).DateTime))];

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    static string Time(DateTimeOffset at, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(at, zone).ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant() + " ET";
}
