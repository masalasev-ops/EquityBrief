using System.Globalization;
using System.Text;
using EquityBrief.Core;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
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

    // Each run of the month drawn, the newest first, where the page reads one.
    public IReadOnlyList<MonthTest> Tests { get; init; } = [];
}

// The Improvement loop's frame, the same on every one of its pages: one row of tabs, and beneath it one status line holding the
// monthly run the page reads where it reads one, the other runs to open, when the page was drawn, and the decision due at the
// monthly run as a badge opening its case.
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
// see: The Improvement loop page says which monthly run it shows and whether the newest has finished
// see: A month tested again reads its newest run and keeps each earlier one marked with the old rules it measured
// see: A loop page stands under one status line, and a list of strategies says why one holds nothing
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

        // The pages that read the monthly run: the month and each strategy's.
        var readsRun = current is LoopMonthTab or LoopStrategyTab;

        html.Append("</nav><div class=\"loop-strip\" data-loop-strip data-status-line>");

        if (readsRun)
        {
            html.Append(RunWords(reading, frame));
            html.Append(RunPicker(reading, current, frame, strategy));
        }

        html.Append("<span class=\"drawn-slot\" data-drawn-slot></span>");
        html.Append(Invariant($"<span class=\"loop-due\" data-due=\"{Cards.Day(EquityBrief.Core.Paper.TakeProfitDue.DecidedAt)}\"><b>{Escaped(DueWords(frame.TakeProfitWord))}.</b> <a href=\"{CaseAtTakeProfit(reading)}\">See the case.</a></span>"));

        return html.Append("</div>").ToString();
    }

    // The run a page reads, in a few words: its month, whether it was tested again or is an earlier test kept, and when it finished
    // or that it has not; and where the newest run is another month's, how that one stands.
    static string RunWords(UniverseChoice reading, LoopFrame frame)
    {
        if (frame.Months.Count == 0)
        {
            return $"<span class=\"loop-monthly\" data-monthly=\"none\">{OldResults.NoneYetSaid("No monthly run's tests are stored for this index")}</span>";
        }

        static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        var shown = frame.Month ?? frame.Months[0];
        var month = MonthlyRunState.Words(shown);
        var run = frame.Runs.FirstOrDefault(one => one.Month == shown);
        var newest = frame.Runs.Count > 0 ? frame.Runs[0] : null;
        var earlier = frame.EarlierRun is { } id ? frame.Tests.FirstOrDefault(test => test.Run.RunId == id) : null;

        string words;
        var again = string.Empty;

        if (earlier is not null && frame.Tests.Count > 0)
        {
            words = $"{month}'s earlier test, of {Day(earlier.Day)}, {Measured(earlier)}; every page reads the newest, of {Day(frame.Tests[0].Day)}";
            again = $" data-run-again=\"earlier\" data-old-rules=\"{Escaped(string.Join(' ', earlier.OldRules))}\"";
        }
        else if (frame.Tests.Count > 1)
        {
            words = $"{month}'s run, tested again {Day(frame.Tests[0].Day)}";
            again = " data-run-again=\"newest\"";
        }
        else
        {
            words = run?.Finished is { } done ? $"{month}'s run, finished {Day(done)}"
                : run is { } going ? $"{month}'s run, started {Day(going.Started)} and not finished, so its changes are not drawn yet"
                : $"{month}'s run";
        }

        if (newest is not null && newest.Month != shown)
        {
            words += newest.Finished is { } finished
                ? $" · the newest, {MonthlyRunState.Words(newest.Month)}'s, finished {Day(finished)}"
                : $" · {MonthlyRunState.Words(newest.Month)}'s run started {Day(newest.Started)} and has not finished, so its changes are not drawn yet";
        }

        var link = earlier is null ? string.Empty : $" <a href=\"{LoopRoute}?universe={reading.Word}&amp;month={Uri.EscapeDataString(shown)}\">Open the newest.</a>";

        return $"<span class=\"loop-monthly{(earlier is null ? string.Empty : " lp-differs")}\" data-monthly=\"{Escaped(newest?.Month ?? shown)}\" data-monthly-finished=\"{(newest?.Finished is null ? "no" : "yes")}\"{again}>{Escaped(words)}.{link}</span>";
    }

    // The decision as the strip names it, due until the operator's word is given and their word from then.
    static string DueWords(EquityBrief.Core.Paper.TakeProfitWord? word) =>
        word is not { } given ? EquityBrief.Core.Paper.TakeProfitDue.Title
        : given.DuringTheDay ? "You chose that every account sells at the take-profit during the day"
        : "You chose that every account keeps selling after a close";

    // The other runs to open: every month's, and each earlier test of the month drawn, each opening the page drawn on that run.
    static string RunPicker(UniverseChoice reading, string current, LoopFrame frame, string? strategy)
    {
        if (frame.Months.Count == 0)
        {
            return string.Empty;
        }

        static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        string Finished(string month) => frame.Runs.FirstOrDefault(run => run.Month == month)?.Finished is { } day ? ", finished " + Day(day) : string.Empty;

        var held = frame.Month ?? frame.Months[0];
        var kept = current == LoopStrategyTab && strategy is not null ? "&amp;strategy=" + Uri.EscapeDataString(strategy) : string.Empty;
        var options = new StringBuilder();

        foreach (var month in frame.Months)
        {
            var to = $"{LoopRoute}?universe={reading.Word}&amp;month={Uri.EscapeDataString(month)}{kept}";

            options.Append($"<option value=\"{to}\" data-month=\"{Escaped(month)}\"{(month == held && frame.EarlierRun is null ? " selected" : string.Empty)}>{Escaped(MonthlyRunState.Words(month))}{Escaped(Finished(month))}</option>");

            if (month == held)
            {
                foreach (var test in frame.Tests.Skip(1))
                {
                    options.Append($"<option value=\"{to}&amp;{RunKey}={Uri.EscapeDataString(test.Run.RunId)}\" data-earlier-run=\"{Escaped(test.Run.RunId)}\" data-old-rules=\"{Escaped(string.Join(' ', test.OldRules))}\"{(test.Run.RunId == frame.EarlierRun ? " selected" : string.Empty)}>{Escaped(MonthlyRunState.Words(month))}, the earlier test of {Day(test.Day)}, {Escaped(Measured(test))}</option>");
                }
            }
        }

        return $"<label class=\"loop-runs\"><span class=\"lr-words\">Other runs</span> <select data-goto data-run-picker aria-label=\"Monthly run\">{options}</select></label>";
    }

    // The seven strategies as pills in their own colours, the one drawn marked; choosing one draws the page again for it.
    static string StrategyPills(string chosen, Func<string, string?, string> route) =>
        "<nav class=\"strategy-pills\" aria-label=\"Strategy\" data-strategy-pills><span class=\"lbl\">Strategy</span>"
        + string.Concat(LoopFamilies.Select(family => $"<a href=\"{route(family, null)}\" data-family=\"{Escaped(family)}\"{(family == chosen ? " aria-current=\"true\"" : string.Empty)}><span class=\"fam-swatch\" data-family=\"{Escaped(family)}\"></span>{Escaped(MarkRenderer.FamilyName(family))}</a>"))
        + "</nav>";

    // What the rule a strategy runs today is, in settings, with its stored results on the long history, the trades the test read
    // and how its trades typically went, and in red where the run measured another. Its tiles hold the long history's test and the
    // month's run's count, each by its run, and are left out where every one of those results is.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    string StrategyRule(string family, UniverseChoice index, IReadOnlyList<string> chips, LoopStanding? standing, PlanPointRow? plan, PromotionLong? later, IReadOnlyList<LoopProposalRow> own, string run, LoopFrame? frame = null)
    {
        var book = EquityBrief.Core.Ledger.BookSetups.IsBook(family);
        var html = new StringBuilder();
        string?[] tested =
        [
            .. plan is not null ? [plan.Run] : later is not null ? [later.Run] : Array.Empty<string?>(),
            .. own.Any(one => one.Words is null) ? [run] : Array.Empty<string?>(),
        ];
        var past = tested.Length > 0 ? PastResult.Of(index.Code, family, tested) : null;
        var noRun = OldResults.Now is not null && run.Length == 0;
        var untested = past is null && own.Count == 0 && (noRun || OldResults.Waits());

        html.Append(standing?.Trading is { } trading
            ? $"<p class=\"card-summary\" data-summary data-revision=\"{trading.Number.ToString(CultureInfo.InvariantCulture)}\">{Escaped(MarkRenderer.FamilyName(family))} on the {Escaped(index.Name)} runs {Escaped(trading.Name.ToLowerInvariant())}, trading since {Escaped(EquityBrief.Core.Paper.RevisionView.Day(trading.From))}.{(noRun || untested ? string.Empty : " Every change below alters one of these settings or adds one, and is scored on the same test years against this rule.")}</p>"
            : $"<p class=\"card-summary\" data-summary>No revision of {Escaped(MarkRenderer.FamilyName(family))} is registered on the {Escaped(index.Name)}, so its rule is read from the night's settings.</p>");
        html.Append(MarkRenderer.MeasuredNote(standing));
        html.Append($"<div class=\"cu-today\">{MarkRenderer.LoopChips(chips)}</div>");
        html.Append(untested ? string.Empty : Tested());

        // see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
        if (frame?.TakeProfit.FirstOrDefault(one => one.Account == family) is { } selling)
        {
            html.Append($"<div class=\"cu-today\" data-take-profit=\"{Escaped(family)}\"><h4>{EquityBrief.Core.Paper.TakeProfitVariants.Label}</h4>{TakeProfitTestedOnce(selling)}<p>{Escaped(EquityBrief.Core.Paper.TakeProfitSaid.Paper(selling, frame.Night ?? DateOnly.MaxValue))} <a href=\"{CaseAtTakeProfit(index)}\">See the case.</a></p></div>");
        }

        return html.ToString();

        string Tested()
        {
            var tiles = new StringBuilder($"<div class=\"cu-tiles\" data-rule-results{(plan is not null
                ? StoredFigures.Mark(StoredFigures.Row(StoredFigures.PlanPoint, index.Code, family), ("traded_edge_per_pick", plan.TradedEdgePerPick), ("traded_later_edge_per_pick", plan.TradedLaterEdgePerPick))
                : StoredFigures.Mark(StoredFigures.Row(StoredFigures.LongTest, index.Code, family), ("running", later?.Figure)))}{past?.Attributes}>");

            // Every figure here is the test's lead, how much more or less than the stocks it compares the rule's with, and never what
            // the rule's own trades made.
            if (plan is not null)
            {
                tiles.Append(LeadTile("early", plan.TradedEdgePerPick, LeadWords.TenthOfACent, " per $1 risked a pick", "2005 to 2018", string.Empty));
                tiles.Append(LeadTile("late", plan.TradedLaterEdgePerPick, LeadWords.TenthOfACent, " per $1 risked a pick", "from 2019", string.Empty));
            }
            else
            {
                tiles.Append(LeadTile("early", null, LeadWords.Points, string.Empty, "2005 to 2018", OldResults.NoneByHandOr(NotStored, index.Code)));
                tiles.Append(LeadTile("late", later?.Figure, book ? LeadWords.Points : SignedFigure.Cents, book ? string.Empty : " per $1 risked", "over the long history from 2019", OldResults.NoneYetOr(NotStored)));
            }

            // The run's own count of the rule's units, read off a search that tested no change, whose two sides are the one rule.
            if (own.FirstOrDefault(one => one.Words is null) is { } same)
            {
                tiles.Append(RuleTile("units", same.Units.ToString("N0", CultureInfo.InvariantCulture), book ? "months in the test years" : "trades in the test years"));
            }

            return tiles.Append("</div><p class=\"lm-small\">Today's rule was picked on these same test years, so a change reads lower against it than it would against a rule picked elsewhere.</p>").ToString();
        }

        string LeadTile(string key, double? lead, string places, string per, string years, string none) =>
            lead is { } held
                ? RuleTile(key, LeadWords.Size(held, places) + (book ? " points a month" : string.Empty), $"{LeadWords.Way(held, places)}{per} than {LeadWords.Stocks(family)}, {years}")
                : RuleTile(key, none, $"how it did against {LeadWords.Stocks(family)}, {years}");

        static string RuleTile(string key, string figure, string words) =>
            $"<div class=\"cu-tile\" data-result=\"{key}\"><b class=\"cu-figure\">{Escaped(figure)}</b><span class=\"cu-label\">{Escaped(words)}</span></div>";
    }
}
