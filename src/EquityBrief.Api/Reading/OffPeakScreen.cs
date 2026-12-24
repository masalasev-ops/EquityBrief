using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Research;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// The off-peak run as the queue page draws it, worked from the run's own log, the peak price now, the night's lock and whether a
// report is being written. It reads no store: where a run stands is in its log, and what each step wrote is on the pages it wrote to.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
public static partial class OffPeakScreen
{
    public static OffPeakPanel Read(OffPeakRead? run, DateTimeOffset now, TimeZoneInfo zone, PeakNow? peak, string? night, bool writing, DateTimeOffset? next, bool picking = false)
    {
        string At(DateTimeOffset instant) => Stated(instant, now, zone);

        var step = run?.Now;
        var going = run is { Going: true };
        var waits = step?.Step.Name == OffPeakSteps.Drain && peak is not null && !writing;

        var says = run switch
        {
            null => "No run has been kept yet.",
            { Going: true } when waits => $"Started {At(run.Started)}. It is waiting for the cheap price, at {At(peak!.Ends)}, to write the queued reports.",
            { Going: true } when step is not null => $"Started {At(run.Started)}. It is on step {Place(step)} of {run.Steps.Count}: {Lower(step.Step.Words)}, {Took(now - step.Started!.Value)} so far.",
            { Going: true } => $"Started {At(run.Started)}.",
            { Ended: { } ended } => $"The last run started {At(run.Started)} and ended {At(ended)}.",
            _ when run.Steps.LastOrDefault(one => one.Started is not null && one.Ended is null) is { } cut => $"The last run started {At(run.Started)} and was stopped before its end, on step {Place(cut)} of {run.Steps.Count}: {Lower(cut.Step.Words)}.",
            _ => $"The last run started {At(run.Started)} and was stopped before its end.",
        };

        // A run is started only at the cheap price, and never beside a night or the AI stock picker after it: the run's first step
        // writes the night's order changes where nothing has, which the picker's own process writes once its picks are stored, and
        // its labeller asks the model the picker is asking.
        var cannot = going ? string.Empty
            : night is not null ? "The night is running. You can start this once the night has finished."
            : picking ? "The AI stock picker is choosing the night's picks. You can start this once it has finished."
            : peak is not null ? $"The research model is at its peak price until {At(peak.Ends)}. You can start this after that."
            : string.Empty;

        return new OffPeakPanel(
            going,
            step?.Step.Name ?? string.Empty,
            says,
            run is null ? [] : [.. run.Steps.Select(one => Cell(one, going, waits, now))],
            run is null ? [] : [.. run.Lines.Select(line => (Clock(line.At, zone), Instants().Replace(line.Text, found => Told(found.Value, now, zone))))],
            !going && cannot.Length == 0,
            string.Join(' ', new[] { cannot, going || next is null ? string.Empty : $"The scheduler's next time for it is {At(next.Value)}." }.Where(part => part.Length > 0)));
    }

    static OffPeakStepCell Cell(OffPeakStepRead step, bool going, bool waits, DateTimeOffset now) => step switch
    {
        { Started: { } started, Ended: { } ended, ExitCode: 0 } => new(step.Step.Words, "done", "done in " + Took(ended - started)),
        { Started: { } started, Ended: { } ended } => new(step.Step.Words, "failed", string.Create(CultureInfo.InvariantCulture, $"stopped on an error after {Took(ended - started)}")),
        { Started: not null } when going && waits => new(step.Step.Words, "now", "waiting for the cheap price"),
        { Started: { } started } when going => new(step.Step.Words, "now", "running, " + Took(now - started) + " so far"),
        { Started: not null } => new(step.Step.Words, "failed", "stopped before its end"),
        _ => new(step.Step.Words, "waiting", going ? "not started yet" : "not reached"),
    };

    static int Place(OffPeakStepRead step) => OffPeakSteps.All.TakeWhile(one => one.Name != step.Step.Name).Count() + 1;

    static string Lower(string words) => char.ToLowerInvariant(words[0]) + words[1..];

    // How long something took: under a second as such, under a minute in seconds, then minutes, then hours and minutes.
    public static string Took(TimeSpan span)
    {
        var seconds = Math.Max(0, (int)span.TotalSeconds);

        return seconds < 1 ? "under 1 s"
            : seconds < 60 ? string.Create(CultureInfo.InvariantCulture, $"{seconds} s")
            : seconds < 3600 ? string.Create(CultureInfo.InvariantCulture, $"{seconds / 60} min")
            : string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600} h {seconds / 60 % 60} min");
    }

    // An instant's time of day alone in New York's time.
    public static string Clock(DateTimeOffset instant, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(instant, zone).ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant();

    // An instant in New York's time, its day named where it is not the page's own.
    public static string Stated(DateTimeOffset instant, DateTimeOffset now, TimeZoneInfo zone)
    {
        var there = TimeZoneInfo.ConvertTime(instant, zone);

        return Clock(instant, zone) + " ET" + (there.Date == TimeZoneInfo.ConvertTime(now, zone).Date ? string.Empty : " on " + there.ToString("d MMM", CultureInfo.InvariantCulture));
    }

    // An instant with its day always said, for a run missed: read the morning after, a bare time names the wrong day.
    public static string StatedWithDay(DateTimeOffset instant, TimeZoneInfo zone) =>
        Clock(instant, zone) + " ET on " + TimeZoneInfo.ConvertTime(instant, zone).ToString("ddd d MMM", CultureInfo.InvariantCulture);

    // An instant a step printed in UTC, said in New York's time as the rest of the page is.
    static string Told(string printed, DateTimeOffset now, TimeZoneInfo zone) =>
        DateTimeOffset.TryParseExact(printed, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var instant) ? Stated(instant, now, zone) : printed;

    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z\b")]
    private static partial Regex Instants();
}
