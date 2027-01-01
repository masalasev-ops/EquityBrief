using System.Diagnostics;
using System.Globalization;
using EquityBrief.Core.History;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Research;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A press as the sweep makes it: what it does in words, the route it posts to and what it sends.
public sealed record SitePress(string Words, string Route, IReadOnlyDictionary<string, string> Form);

// The presses the sweep times: every press a page offers that writes to the store or reads it before it answers, each made of a
// stock no index holds, a rule no family carries and a change no run proposed, so the surface reads all it reads for a real one,
// takes its place for the write and writes nothing.
// see: The sweep makes every press of a stock no list holds, and one past 3 seconds is a finding as a slow page is
public static class SitePresses
{
    // No ticker any feed names: the tickers the store holds carry letters, digits, a dot or a dash.
    public const string NoStock = "NONE_SUCH";

    const string NoRule = "none-such";

    // The presses left out, each starting a process that asks a provider or runs the rest of a night.
    public static IReadOnlyList<string> NotMade { get; } =
    [
        SinglePageApp.QuoteRoute,
        SinglePageApp.AnalystsRoute,
        SinglePageApp.RatingsRoute,
        SinglePageApp.NightResumeRoute,
    ];

    public static IReadOnlyList<SitePress> Of(DateOnly night)
    {
        var day = night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        const string instant = "2000-01-03T00:00:00Z";
        var index = Universes.Large.Code;

        static IReadOnlyDictionary<string, string> Form(params (string Key, string Value)[] sent) =>
            sent.ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal);

        return
        [
            new("asking for a report", SinglePageApp.PassRoute + NoStock, Form(("from", "name"))),
            new("taking a report out of the queue", SinglePageApp.WithdrawRoute + NoStock, Form(("askedAt", instant))),
            new("writing a report now", SinglePageApp.WriteNowRoute + NoStock, Form()),
            new("starting the off-peak run", SinglePageApp.OffPeakStartRoute, Form()),
            new("watching a stock", SinglePageApp.WatchPostRoute + NoStock, Form()),
            new("taking a stock off the watch list", SinglePageApp.UnwatchPostRoute + NoStock, Form()),
            new("marking a story as the wrong one", WrongStory.Route + NoStock, Form((WrongStory.Story, NoRule), (WrongStory.Wrong, WrongStory.Yes))),
            new("saving your account", SinglePageApp.AccountPostRoute, Form(("size", NoStock))),
            new("saying you paused a task", SinglePageApp.TaskPausedRoute, Form(("task", NoStock))),
            new("taking a trade", SinglePageApp.TakenPostRoute + $"{index}/{day}/{NoRule}/{NoStock}", Form()),
            new("removing a taken trade", SinglePageApp.NotTakenPostRoute + $"{NoStock}/{instant}", Form()),
            new("recording a trade's exit", SinglePageApp.ExitPostRoute + $"{NoStock}/{instant}", Form(("price", "1"), ("date", day))),
            new("recording a trade's shares", SinglePageApp.SharesPostRoute + $"{NoStock}/{instant}", Form(("shares", "1"))),
            new("approving a rule's change", SinglePageApp.LoopDecidePostRoute + $"{index}/{NoRule}/{NoRule}", Form(("proposal", NoRule), ("decision", "approve"))),
            new("approving a rule's restore", SinglePageApp.LoopRestorePostRoute + $"{index}/{NoRule}/0", Form()),
            new("promoting a variant", SinglePageApp.CasePostRoute + $"{index}/{NoRule}", Form(("variant", NoRule))),
            new("deciding how every account takes profit", SinglePageApp.TakeProfitPostRoute, Form(("press", NoRule))),
            new("promoting a picker version", SinglePageApp.PickerPressRoute + $"{index}/{int.MaxValue}", Form()),
            new("asking the model to read an idea", SinglePageApp.IdeaBoxRoute, Form(("words", string.Empty))),
            new("confirming an idea", SinglePageApp.IdeaConfirmRoute + "0", Form()),
            new("confirming marks", SinglePageApp.MarkingPostRoute, Form(($"m|{NoStock}|2000-01-03", MarkProposals.Kinds[0]), ($"r|{NoStock}|2000-01-03", LongMarks.Kept))),
        ];
    }

    // Each press made once after the pages are drawn, one that failed or took past the sweep's limit a finding.
    public static async Task<IReadOnlyList<SiteSweepFinding>> TimeAsync(IReadOnlyList<SitePress> presses, Func<SitePress, Task<(int Status, string Body)>> press, Action<SitePress, TimeSpan> took)
    {
        var found = new List<SiteSweepFinding>();

        foreach (var one in presses)
        {
            var timer = Stopwatch.StartNew();
            int status;

            try
            {
                (status, _) = await press(one);
            }
            catch (Exception failed) when (failed is not OutOfMemoryException)
            {
                status = 500;
            }

            timer.Stop();
            took(one, timer.Elapsed);

            void Say(string kind, string words) => found.Add(new SiteSweepFinding($"The press {one.Words} ({one.Route})", string.Empty, string.Empty, kind, words));

            if (status >= 500)
            {
                Say(SiteSweepResult.Links, string.Create(CultureInfo.InvariantCulture, $"it answered {status}"));
            }

            if (timer.Elapsed > SiteSweep.Limit)
            {
                Say(SiteSweepResult.Slow, string.Create(CultureInfo.InvariantCulture, $"it took {timer.Elapsed.TotalSeconds:0.0} seconds to answer, past the {SiteSweep.Limit.TotalSeconds:0} allowed"));
            }
        }

        return found;
    }
}

// What a press starts on the surface the sweep draws in its own process: nothing.
public sealed class NothingStarted : IDrainLauncher
{
    public DrainStart Start() => new(false, "Nothing is started while the sweep draws the pages.");
}
