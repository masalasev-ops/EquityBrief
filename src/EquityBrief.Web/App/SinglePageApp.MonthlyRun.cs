using System.Globalization;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.App;

// The line at the top of the Improvement loop page saying which month's monthly run it shows, the day that run finished, and
// where the newest run has not finished, the day it started and that its changes are not drawn yet.
// see: The Improvement loop page says which monthly run it shows and whether the newest has finished
public sealed partial class SinglePageApp
{
    public static string MonthlyRunLine(string? shown, IReadOnlyList<MonthlyRunState> runs)
    {
        if (runs.Count == 0)
        {
            return string.Empty;
        }

        static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        var newest = runs[0];
        var drawn = shown is null ? null : runs.FirstOrDefault(one => one.Month == shown);
        var page = shown is null
            ? "No monthly run's tests are stored for this index."
            : $"This page shows the monthly run for {MonthlyRunState.Words(shown)}{(drawn?.Finished is { } done ? ", which finished on " + Day(done) : string.Empty)}.";
        var state = newest.Month == shown && newest.Finished is not null ? null
            : newest.Finished is { } finished ? $"The newest, {MonthlyRunState.Words(newest.Month)}'s, finished on {Day(finished)}."
            : $"{MonthlyRunState.Words(newest.Month)}'s monthly run started on {Day(newest.Started)} and has not finished, so its changes are not drawn here yet.";

        return $"<p class=\"loop-monthly\" data-monthly=\"{Escaped(newest.Month)}\" data-monthly-finished=\"{(newest.Finished is null ? "no" : "yes")}\">{Escaped(page)}{(state is null ? string.Empty : " " + Escaped(state))}</p>";
    }
}
