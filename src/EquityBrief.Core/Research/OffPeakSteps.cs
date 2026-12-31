namespace EquityBrief.Core.Research;

// One step of the off-peak run: what the run's own lines call it, the worker's verb and its flags, and what it does as a person
// reads it on the queue page.
public sealed record OffPeakStep(string Name, IReadOnlyList<string> Arguments, string Words);

// The off-peak run's steps in the order they run, each a process of its own, read by the worker's verb that runs them and by the
// queue page that draws them, so the page cannot name a step the run does not take. The tests are read once the late prices are in and
// before the long steps, so one that stops is sold at the next open. The labeller stands before the reports, which read its labels, and
// the review of the nights' picks after them, which reads no report and takes the longest.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
// see: The off-peak run writes the queued reports before it reviews the nights, and reviews every night holding a listed pick and no review
public static class OffPeakSteps
{
    public const string Verb = "off-peak";

    public const string Drain = "drain";

    public static readonly IReadOnlyList<OffPeakStep> All =
    [
        new("order-changes", ["order-changes", "--missing"], "Write the newest night's order changes where none are written"),
        new("late-bars", ["late-bars", "--live"], "Ask again for stocks the night had no price for"),
        new("tests-end", ["tests-end", "--word"], "Stop a test that only repeats its rule or can't get enough trades"),
        new("label-news", ["label-news"], "Label the news on the local model"),
        new("analysts-refresh", ["analysts-refresh"], "Refresh the analysts' ratings"),
        new("short-interest", ["short-interest"], "Read the newest short interest"),
        new("names", ["names"], "Check the companies' names, once a week"),
        new(Drain, [Drain], "Write the queued reports"),
        new("review", ["review", "--pending", "--word"], "Count how past cases like each night's picks ended"),
    ];
}
