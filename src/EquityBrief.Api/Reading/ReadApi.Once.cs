using System.Collections.Concurrent;
using System.Globalization;

namespace EquityBrief.Api.Reading;

// A stock's page draws its chart and the name page beneath it, and both ask for the same stock's bars, indicators, levels,
// filings and readings, so while one screen is drawn a read asked again with the same arguments is answered with what it
// answered first. Nothing is kept once the drawing ends, and no press draws in one, so no answer outlives the screen it was
// read for or stands across a write.
// see: A screen's drawing asks each read once, and keeps nothing once it is drawn
public sealed partial class ReadApi
{
    static readonly AsyncLocal<ConcurrentDictionary<string, Lazy<object>>?> Drawing = new();

    // Opens one screen's drawing, each read asked once until it is disposed.
    public static IDisposable OneDrawing()
    {
        var before = Drawing.Value;

        Drawing.Value = new ConcurrentDictionary<string, Lazy<object>>(StringComparer.Ordinal);

        return new Closing(before);
    }

    // Whether a screen's drawing is open where this is asked.
    public static bool DrawingOpen => Drawing.Value is not null;

    // Whether a request draws a screen, and so asks each read once: a screen asked for, never a press.
    public static bool DrawsOnce(string method, string path) =>
        Microsoft.AspNetCore.Http.HttpMethods.IsGet(method) && path.StartsWith("/screens/", StringComparison.Ordinal);

    sealed class Closing(ConcurrentDictionary<string, Lazy<object>>? before) : IDisposable
    {
        public void Dispose() => Drawing.Value = before;
    }

    static Task<T> OnceAsync<T>(string read, object?[] with, Func<Task<T>> ask) =>
        Drawing.Value is { } asked
            ? (Task<T>)asked.GetOrAdd(read + "|" + string.Join("|", with.Select(Word)) + "|" + EquityBrief.Data.PaperReads.LeftOutNow, _ => new Lazy<object>(() => ask())).Value
            : ask();

    static string Word(object? one) => one switch
    {
        null => "-",
        DateOnly day => day.DayNumber.ToString(CultureInfo.InvariantCulture),
        DateTimeOffset at => at.UtcTicks.ToString(CultureInfo.InvariantCulture),
        IFormattable figure => figure.ToString(null, CultureInfo.InvariantCulture),
        _ => one.ToString() ?? "-",
    };
}
