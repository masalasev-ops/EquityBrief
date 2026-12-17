using System.Globalization;
using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// What every page of the Improvement loop stands under: the months an index holds a run for with each monthly run's dates, the
// month chosen, and how many ideas the notebook holds on the index.
public sealed record LoopFrame(IReadOnlyList<string> Months, IReadOnlyList<MonthlyRunState> Runs, string? Month = null, int? Ideas = null, string? EarlierRun = null)
{
    // The newest night, each of the index's accounts selling at the take-profit during the day, and the operator's word on it.
    public DateOnly? Night { get; init; }

    public IReadOnlyList<EquityBrief.Core.Paper.TakeProfitAccount> TakeProfit { get; init; } = [];

    public EquityBrief.Core.Paper.TakeProfitWord? TakeProfitWord { get; init; }
}

// The Improvement loop's frame, the same on every one of its pages: one row of tabs, and beneath it one strip holding when the
// page was drawn, the decision due at the monthly run with its case, and the monthly run the pages read.
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
public sealed partial class SinglePageApp
{
    public const string LoopMonthTab = "month";

    public const string LoopStrategyTab = "strategy";

    public const string LoopCaseTab = "case";

    public const string LoopReviewTab = "review";

    // Where a page opens scrolled to, as its address names it.
    public const string OpensAtKey = "at";

    public const string TakeProfitDueAt = "take-profit-due";

    // The change a strategy's page opens at, as a row or a dot of the month names it.
    public const string ChangeKey = "change";

    // The strategy whose changes the month's card draws alone, every strategy's where the address names none.
    public const string MonthChangesKey = "changes";

    public static string CaseAtTakeProfit(UniverseChoice reading) =>
        $"{CaseRoute}?universe={reading.Word}&amp;{OpensAtKey}={TakeProfitDueAt}";

    // The tabs in their order, each with the address it opens on the index and the month drawn.
    static IEnumerable<(string Key, string Name, string Address)> LoopTabs(UniverseChoice reading, LoopFrame frame, string? strategy)
    {
        var month = frame.Month is { } chosen && chosen != frame.Months.FirstOrDefault() ? "&amp;month=" + Uri.EscapeDataString(chosen) : string.Empty;
        var here = "?universe=" + reading.Word;

        // An earlier run of the month drawn is kept by the tabs that read a run, its month with it.
        if (frame.EarlierRun is { } earlier)
        {
            month = "&amp;month=" + Uri.EscapeDataString(frame.Month!) + "&amp;" + RunKey + "=" + Uri.EscapeDataString(earlier);
        }

        yield return (LoopMonthTab, MonthEntry, LoopRoute + here + month);
        yield return (LoopStrategyTab, StrategyEntry, LoopRoute + here + month + "&amp;strategy=" + Uri.EscapeDataString(strategy ?? LoopFamilies[0]));
        yield return (LoopResearchPart, LoopPages.First(page => page.Part == LoopResearchPart).Name, LoopRoute + here + "&amp;part=" + LoopResearchPart);
        yield return (LoopNotebookPart, LoopPages.First(page => page.Part == LoopNotebookPart).Name, LoopRoute + here + "&amp;part=" + LoopNotebookPart);
        yield return (LoopLongPart, LoopPages.First(page => page.Part == LoopLongPart).Name, LoopRoute + here + "&amp;part=" + LoopLongPart);
        yield return (LoopCaseTab, CaseName, CaseRoute + here);
        yield return (LoopReviewTab, ReviewName, ReviewRoute + here);
        yield return (LoopIdeasPart, LoopPages.First(page => page.Part == LoopIdeasPart).Name, LoopRoute + here + "&amp;part=" + LoopIdeasPart);
    }

    public static string LoopTop(UniverseChoice reading, string current, LoopFrame frame, string? strategy = null)
    {
        var html = new StringBuilder("<nav class=\"loop-tabs\" aria-label=\"Improvement loop pages\" data-loop-tabs>");

        foreach (var (key, name, address) in LoopTabs(reading, frame, strategy))
        {
            var count = key == LoopNotebookPart && frame.Ideas is { } ideas ? $" <span class=\"lt-count\" data-ideas=\"{ideas.ToString(CultureInfo.InvariantCulture)}\">{ideas.ToString("N0", CultureInfo.InvariantCulture)}</span>" : string.Empty;

            html.Append($"<a href=\"{address}\" data-tab=\"{key}\"{(key == current ? " aria-current=\"page\"" : string.Empty)}>{Escaped(name)}{count}</a>");
        }

        html.Append("</nav><div class=\"loop-strip\" data-loop-strip><span class=\"drawn-slot\" data-drawn-slot></span>");
        html.Append(Invariant($"<p class=\"loop-due\" data-due=\"{Cards.Day(EquityBrief.Core.Paper.TakeProfitDue.DecidedAt)}\"><b>{Escaped(DueWords(frame.TakeProfitWord))}.</b> <a href=\"{CaseAtTakeProfit(reading)}\">See the case.</a></p>"));
        html.Append(RunPicker(reading, current, frame, strategy));

        return html.Append("</div>").ToString();
    }

    // The decision as the strip names it, due until the operator's word is given and their word from then.
    static string DueWords(EquityBrief.Core.Paper.TakeProfitWord? word) =>
        word is not { } given ? EquityBrief.Core.Paper.TakeProfitDue.Title
        : given.DuringTheDay ? "You chose that every account sells at the take-profit during the day"
        : "You chose that every account keeps selling after a close";

    // The monthly run the pages read, each choice opening the page drawn on that run, or the month where the page drawn reads no
    // run of its own.
    static string RunPicker(UniverseChoice reading, string current, LoopFrame frame, string? strategy)
    {
        if (frame.Months.Count == 0)
        {
            return string.Empty;
        }

        string Finished(string month) => frame.Runs.FirstOrDefault(run => run.Month == month)?.Finished is { } day ? ", finished " + day.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : string.Empty;

        var held = frame.Month ?? frame.Months[0];
        var kept = current == LoopStrategyTab && strategy is not null ? "&amp;strategy=" + Uri.EscapeDataString(strategy) : string.Empty;

        return "<label class=\"loop-runs\">Showing the monthly run for <select data-goto data-run-picker aria-label=\"Monthly run\">"
            + string.Concat(frame.Months.Select(month => $"<option value=\"{LoopRoute}?universe={reading.Word}&amp;month={Uri.EscapeDataString(month)}{kept}\" data-month=\"{Escaped(month)}\"{(month == held ? " selected" : string.Empty)}>{Escaped(MonthlyRunState.Words(month))}{Escaped(Finished(month))}</option>"))
            + "</select></label>";
    }

    // The seven strategies as pills in their own colours, the one drawn marked; choosing one draws the page again for it.
    static string StrategyPills(string chosen, Func<string, string?, string> route) =>
        "<nav class=\"strategy-pills\" aria-label=\"Strategy\" data-strategy-pills><span class=\"lbl\">Strategy</span>"
        + string.Concat(LoopFamilies.Select(family => $"<a href=\"{route(family, null)}\" data-family=\"{Escaped(family)}\"{(family == chosen ? " aria-current=\"true\"" : string.Empty)}><span class=\"fam-swatch\" data-family=\"{Escaped(family)}\"></span>{Escaped(MarkRenderer.FamilyName(family))}</a>"))
        + "</nav>";

    // What the rule a strategy runs today is, in settings, with its stored results on the long history, the trades the test read
    // and how its trades typically went, and in red where the run measured another.
    string StrategyRule(string family, UniverseChoice index, IReadOnlyList<string> chips, LoopStanding? standing, PlanPointRow? plan, PromotionLong? later, IReadOnlyList<LoopProposalRow> own, string run, LoopFrame? frame = null)
    {
        var book = EquityBrief.Core.Ledger.BookSetups.IsBook(family);
        var html = new StringBuilder();

        html.Append(standing?.Trading is { } trading
            ? $"<p class=\"card-summary\" data-summary data-revision=\"{trading.Number.ToString(CultureInfo.InvariantCulture)}\">{Escaped(MarkRenderer.FamilyName(family))} on the {Escaped(index.Name)} runs {Escaped(trading.Name.ToLowerInvariant())}, trading since {Escaped(EquityBrief.Core.Paper.RevisionView.Day(trading.From))}. Every change below alters one of these settings or adds one, and is scored on the same test years against this rule.</p>"
            : $"<p class=\"card-summary\" data-summary>No revision of {Escaped(MarkRenderer.FamilyName(family))} is registered on the {Escaped(index.Name)}, so its rule is read from the night's settings.</p>");
        html.Append(MarkRenderer.MeasuredNote(standing));
        html.Append($"<div class=\"cu-today\"><h4>Today's rule</h4>{MarkRenderer.LoopChips(chips)}</div>");
        html.Append($"<div class=\"cu-tiles\" data-rule-results{(plan is not null
            ? StoredFigures.Mark(StoredFigures.Row(StoredFigures.PlanPoint, index.Code, family), ("traded_edge_per_pick", plan.TradedEdgePerPick), ("traded_later_edge_per_pick", plan.TradedLaterEdgePerPick))
            : StoredFigures.Mark(StoredFigures.Row(StoredFigures.LongTest, index.Code, family), ("running", later?.Figure)))}>");

        if (plan is not null)
        {
            html.Append(RuleTile("early", Edge(plan.TradedEdgePerPick), "per $1 risked a pick, 2005 to 2018"));
            html.Append(RuleTile("late", Edge(plan.TradedLaterEdgePerPick), "per $1 risked a pick, from 2019"));
        }
        else
        {
            html.Append(RuleTile("early", "not stored", "its result on 2005 to 2018"));
            html.Append(RuleTile("late", later?.Figure is null ? "not stored" : LongFigure(book, later), "over the long history, from 2019"));
        }

        // The run's own count of the rule's units, read off a search that tested no change, whose two sides are the one rule.
        if (own.FirstOrDefault(one => one.Words is null) is { } same)
        {
            html.Append(RuleTile("units", same.Units.ToString("N0", CultureInfo.InvariantCulture), book ? "months in the test years" : "trades in the test years"));
        }

        html.Append($"</div><p class=\"lm-small\">Today's rule was picked on these same test years, so a change reads lower against it than it would against a rule picked elsewhere.</p>");

        // see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
        if (frame?.TakeProfit.FirstOrDefault(one => one.Account == family) is { } selling)
        {
            html.Append($"<div class=\"cu-today\" data-take-profit=\"{Escaped(family)}\"><h4>{EquityBrief.Core.Paper.TakeProfitVariants.Label}</h4><p>{TakeProfitLong(selling)}</p><p>{Escaped(EquityBrief.Core.Paper.TakeProfitSaid.Paper(selling, frame.Night ?? DateOnly.MaxValue))} <a href=\"{CaseAtTakeProfit(index)}\">See the case.</a></p></div>");
        }

        return html.ToString();

        static string RuleTile(string key, string figure, string words) =>
            $"<div class=\"cu-tile\" data-result=\"{key}\"><b class=\"cu-figure\">{Escaped(figure)}</b><span class=\"cu-label\">{Escaped(words)}</span></div>";
    }
}
