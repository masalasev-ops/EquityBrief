using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// The machine's health as the Run page draws it: the night's own run log, what needs worrying about, the monthly run, what the
// reports cost, the local model's runs, the steps, the checks on the code and the pages' times. Nothing in it is an index's own.
// see: The Run page draws the machine's health once, with the chosen index's night beneath it
public sealed record RunHealth(IReadOnlyList<StageRow> Stages, IReadOnlyList<StageRow> Failed)
{
    public PricedCalls? Priced { get; init; }

    public NightView? How { get; init; }

    public string? Duration { get; init; }

    public HarnessCounts? Harness { get; init; }

    public IReadOnlyList<WorryItem>? Worries { get; init; }

    public StoreCopyRead? StoreCopy { get; init; }

    public MonthlyRunView? Monthly { get; init; }

    public ResearchPicture? Research { get; init; }

    public NightSpend? Spend { get; init; }

    public NightProse? Prose { get; init; }

    public IReadOnlyList<LocalRunView>? LocalRuns { get; init; }

    public ReportsView? Reports { get; init; }

    public IReadOnlyList<string> Stale { get; init; } = [];

    public IReadOnlyList<RefusedDocument> Refused { get; init; } = [];

    public IReadOnlyList<LeftOutSection> FellBack { get; init; } = [];

    public IReadOnlyList<RouteTime>? RouteTimes { get; init; }

    public DateTimeOffset? RouteTimesSince { get; init; }
}

public sealed partial class SinglePageApp
{
    public const string HealthSaid = "The machine's own: the same whichever index is chosen. The chosen index's night is beneath it.";

    // The machine's health, drawn by this one piece whatever index the page reads, so no index's page draws less of it.
    // see: The Run page draws the machine's health once, with the chosen index's night beneath it
    string HealthRegion(MarkRenderer marks, DateOnly night, RunHealth health)
    {
        var region = new StringBuilder("<section class=\"run-health\" data-run-health>");

        // How last night went and anything to worry about: the night's state from its own run log rows and its tries, its
        // headline figures, the time its steps took, the press running the rest of a night left unfinished, how long it took
        // and the harness verdict, and beside them the checklist.
        // see: A night's state is read off its own run log rows and its tries, and the pages that state it read that one state
        region.Append(Invariant($"<h2 class=\"run-heading\" data-heading=\"health\">Health</h2><p class=\"run-said\">{Escaped(HealthSaid)}</p><div class=\"run-pair\">"));
        region.Append(Cards.Computed(
            "Last night",
            (health.How is { } went ? marks.NightStatus(went) + NightPress(went) : string.Empty) + marks.NightOps(night, health.Duration, health.Harness),
            title: "How last night went",
            lede: "What the night's own run log says of it: its state, what it read and cost, and where its time went.",
            stamp: Cards.Night(night),
            region: "night"));

        if (health.Worries is { } items)
        {
            // The store's newest copy beneath the checklist, where the surface was handed the copies to read.
            // see: The store is copied by a scheduled run of its own holding the drain's lock for the copy alone, and the oldest beyond two is removed once the new copy is opened and read
            region.Append(Cards.Computed(
                "Health",
                marks.WorryRegion(items, health.Harness) + (health.StoreCopy is { } copies ? marks.StoreCopyLine(copies.Newest) : string.Empty),
                title: "Anything to worry about?",
                lede: "Each item turns red with its reason when it fails.",
                stamp: Cards.Night(night),
                region: "worry-picture"));
        }

        region.Append("</div>");

        // The newest monthly run: its date and state, what it tested and put to you for each family, each rule's verdict, links
        // to the Loop page and paper trading, and the shape clock in one line.
        // see: A registered rule's looks and its futility are monitoring, and a change is adopted only by the operator's approval of a tested proposal
        if (health.Monthly is { } month)
        {
            region.Append(MarkRenderer.BoardPart(MarkRenderer.MonthlyPart, Cards.Computed(
                "The monthly run",
                marks.MonthlyRunRegion(month, LoopRoute + "?universe=" + Universes.Large.Word, PaperAccountsRoute + "?universe=" + Universes.Large.Word),
                title: "What the monthly run tested",
                lede: "Each month the tester reads every family's proposals and every registered rule over the ledger's test years; a rule changes only when you approve a proposal that passed.",
                stamp: Cards.Night(night),
                region: "monthly-run")));
        }

        // What research spent, the prose it wrote and the reports over the week.
        if (health.Research is { } written)
        {
            region.Append(MarkRenderer.BoardPart(MarkRenderer.ReportsPart, Cards.Computed(
                "Research",
                marks.NightResearch(night, health.Spend, health.Prose) + marks.ResearchRegion(written) + "<p class=\"run-reports-link\">How each report did, section by section, is folded under the night's row.</p>",
                title: "Written reports and what they cost",
                lede: "What the paid model spent this month against its cap, and the reports written over the last week.",
                stamp: Cards.Night(night),
                region: "research-picture")));
        }

        // The local model's runs, newest first, each with the pin it read.
        // see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers
        if (health.LocalRuns is { } runs)
        {
            region.Append(MarkRenderer.BoardPart(MarkRenderer.LocalModelPart, Cards.Computed(
                "Local model",
                marks.LocalModelRegion(runs),
                title: "The local model's runs",
                lede: "Each run of the local model, newest first whatever the night: what it read, the answers it refused and why, how long a call took, and the model, file, runtime and prompt it was pinned to.",
                stamp: Cards.Night(null),
                region: "local-model")));
        }

        region.Append("<section class=\"run-detail run-health-detail\">");
        region.Append(RunFold("operational", "Every step of the night, with its time and what it wrote"));
        region.Append(Cards.Computed(
            FormattableString.Invariant($"Run of {night:yyyy-MM-dd}"),
            "<div class=\"tbl-wrap\">" + marks.OperationalHeader(night, health.Stages, health.Priced) + "</div>",
            title: "What ran, and what it cost",
            lede: "Each step with the time it started in New York, how long it took, what it wrote and what it said about itself.",
            stamp: Cards.Night(night),
            region: "operational"));
        region.Append(Folded);

        // How each report's sections came out. The drafts a trial or a review wrote beside a report are written to files by a
        // command and drawn on no page.
        // see: The run page draws how each report's sections came out and each section's rates over the newest twenty reports, and no trial's drafts
        if (health.Reports is { } read)
        {
            region.Append(RunFold("reports", "How each report did, section by section, and each section's rates"));
            region.Append(Cards.Computed(
                "Reports",
                marks.ReportsRegion(read, NameRoute),
                title: "How each report did",
                lede: "Each section of each report the paid model wrote over the last seven nights: passed the claim check first time or on its retry, left out, or standing from an earlier day, with what its calls cost.",
                stamp: Cards.Night(night),
                region: "reports"));
            region.Append(Folded);
        }

        region.Append(RunFold("health", "What the night could not do and the code checks"));
        region.Append(Cards.Computed(
            "Stale and failed",
            marks.StaleAndFailed(health.Stale, health.Failed, health.Refused, health.FellBack),
            title: "What the night could not do",
            stamp: Cards.Night(night),
            region: "stale"));
        region.Append(Cards.Computed(
            "Harness",
            marks.HarnessVerdicts(health.Harness),
            title: "The last phase report",
            lede: "Four counts, kept apart and never added together.",
            region: "harness"));
        region.Append(Folded);
        region.Append("</section>");

        // Every page's time, kept by the read surface in memory since it started.
        region.Append(MarkRenderer.BoardPart(MarkRenderer.PageTimesPart, RouteTimesRegion(health.RouteTimes, health.RouteTimesSince)));
        region.Append("</section>");

        return region.ToString();
    }

    static string RunFold(string fold, string summary) =>
        Invariant($"<details class=\"fold\" data-fold=\"{fold}\"><summary>{Escaped(summary)}</summary>");

    static string NightHeading(string possessive) =>
        Invariant($"<h2 class=\"run-heading\" data-heading=\"index-night\">The {Escaped(possessive)} night</h2>");
}
