using System.Globalization;

namespace EquityBrief.Core.Loop;

// A month's monthly run as the run log holds it: its month, the day its first try started, and the day its report was written,
// none while it is not; every try of the month is one run.
public sealed record MonthlyRunState(string Month, DateOnly Started, DateOnly? Finished)
{
    // The run log's step rows carry the run id "loop-month-<yyyy-MM>-<stamp>", whose month this reads.
    public const string RunPrefix = "loop-month-";

    public const string ReportStage = "loop-month-report";

    public static string? MonthOf(string runId) =>
        runId.StartsWith(RunPrefix, StringComparison.Ordinal) && runId.Length >= RunPrefix.Length + 7 ? runId.Substring(RunPrefix.Length, 7) : null;

    // The month in words, "December 2026", or the month as stored where it does not read.
    public static string Words(string month) =>
        DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first)
            ? first.ToString("MMMM yyyy", CultureInfo.InvariantCulture)
            : month;
}
