using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// The month's changes on the Improvement loop as one table, nearest the bar first: each change's strategy, what it changes in
// plain words, its chance of being luck against the chance it needed, the full years it was better in and its verdict, a
// change missing one of the four checks a near miss.
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
public sealed partial class MarkRenderer
{
    // A near miss in the words every page names it by.
    // see: A near miss is exactly one check short, read off the stored checks and worded alike on every page
    public const string NearMissWords = OneCheckShort.Words;

    // How many of the four checks a change met, as its four checks are drawn.
    public static int ChecksMet(LoopProposalRow proposal) =>
        new[] { proposal.Gate, proposal.Stable, proposal.Trimmed > 0, proposal.Counts }.Count(met => met);

    // A learned score's change whose own side held no trade: every stock dropped for a reading its score weighs left blank, so
    // nothing was compared, and the change is tested again at the monthly run after those readings are refilled. One that held
    // trades was tested, whether or not any year held enough of them to count.
    // see: A learned score's change is said to be no real test only where its own side held no trade
    public const string BlankReadingsWords = "Not a real test: its readings were blank";

    public const string BlankReadingsAgain = "It is tested again at the monthly run after its readings are refilled.";

    public static bool BlankTest(LoopProposalRow proposal) =>
        !proposal.Passed && proposal.Units == 0 && LoopPass.HooksOf(proposal.Change).Keys.Any(key => key.StartsWith(RuleHooks.ScorePrefix, StringComparison.Ordinal) && key != RuleHooks.ScoreFloorParameter && key != RuleHooks.TreesParameter);

    // Why a test counted no year where it held trades: a year counts only once it is full and holds enough trades on each side.
    public static string? NoYearCounted(LoopProposalRow proposal) =>
        proposal.Words is not null && proposal.Counted == 0 && proposal.Units > 0 && proposal.Unit != LoopPoints
            ? Formatted($"No full year held {LoopScreens.YearTrades} trades on each side, so no year could be counted.")
            : null;

    // What a search that found nothing better than today's rule reads: it tested no change.
    public const string NothingToChange = "Nothing to change";

    // The verdict a row draws: passed; nothing to change; no real test, its readings blank; one check short naming the check it
    // missed; or failed with how many it met.
    public static string MonthVerdict(LoopProposalRow proposal)
    {
        if (proposal.Passed)
        {
            return "Passed";
        }

        if (proposal.Words is null)
        {
            return NothingToChange;
        }

        if (BlankTest(proposal))
        {
            return BlankReadingsWords;
        }

        var missed = new (bool Met, string Words)[]
        {
            (proposal.Gate, "too likely to be luck"),
            (proposal.Stable, "not better in enough years"),
            (proposal.Trimmed > 0, "down to a few lucky trades"),
            (proposal.Counts, "too little history"),
        }.Where(check => !check.Met).Select(check => check.Words).ToArray();

        return missed.Length switch
        {
            0 => "Failed",
            1 => NearMissWords + ": " + missed[0],
            _ => Formatted($"Failed: {4 - missed.Length} of 4 checks met"),
        };
    }

    // The changes in order: those that passed, then by how near their chance of luck stands to the bar, then by the checks
    // they met; a change with no chance measured last.
    public static IReadOnlyList<LoopProposalRow> NearestTheBar(IEnumerable<LoopProposalRow> proposals) =>
        [.. proposals.OrderByDescending(proposal => proposal.Passed).ThenBy(proposal => proposal.Adjusted ?? double.MaxValue).ThenByDescending(ChecksMet)];

    public string CheckUpMonthTable(string month, IReadOnlyList<LoopProposalRow> proposals, Func<string, string?, string> route)
    {
        var html = new StringBuilder();
        var shown = NearestTheBar(proposals);

        html.Append(Formatted($"<p class=\"card-summary\" data-summary><span data-count-of=\"loop-month\" data-count=\"{shown.Count}\">{Counted(shown.Count, "change", "changes")}</span> tried in the {Escaped(FittedMonth(month))} run, nearest the bar first, on every strategy, none left out. A change needed a chance of luck {Escaped(LoopPlain.Luck(LoopGate.Bar).ToLowerInvariant())} or less and all four checks.</p>"));

        if (shown.Count == 0)
        {
            return html.Append("<p class=\"empty\">No change was tried this month.</p>").ToString();
        }

        html.Append("<p class=\"lp-filter\"><label>Showing <select data-filter-rows=\"loop-month\" aria-label=\"Strategy\"><option value=\"\" selected>every strategy</option>"
            + string.Concat(LoopDecisions.LoopFamilies.Where(family => shown.Any(one => one.Family == family)).Select(family => $"<option value=\"{Escaped(family)}\">{Escaped(FamilyName(family))}</option>"))
            + Formatted($"</select></label> <span class=\"muted\" data-filter-said=\"loop-month\">{shown.Count} of {shown.Count} shown</span></p>"));
        html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table loop-month\"><thead><tr><th>Strategy</th><th>The change, in plain words</th><th class=\"r\">Chance it is luck</th><th class=\"r\">Needed</th><th class=\"r\">Better in</th><th>Verdict</th></tr></thead><tbody>");

        foreach (var proposal in shown)
        {
            var verdict = MonthVerdict(proposal);
            var blank = BlankTest(proposal);
            var nothing = proposal.Words is null && !proposal.Passed;
            var why = NoYearCounted(proposal);
            var kind = proposal.Passed ? "passed" : nothing ? "nothing" : blank ? "not-tested" : verdict.StartsWith(NearMissWords, StringComparison.Ordinal) ? "near" : "failed";

            html.Append(Formatted($"<tr data-row-of=\"loop-month\" data-family=\"{Escaped(proposal.Family)}\" data-proposal=\"{Escaped(proposal.Proposal)}\" data-verdict=\"{kind}\">"));
            html.Append(Formatted($"<td data-h=\"Strategy\"><a href=\"{route(proposal.Family, proposal.Proposal)}\">{FamilyMark(proposal.Family)}</a></td>"));
            html.Append(Formatted($"<td data-h=\"The change\">{Escaped(LoopPlain.Explained(proposal))}</td>"));
            html.Append(Formatted($"<td data-h=\"Chance it is luck\" class=\"r num\">{(nothing ? "no change tested" : Escaped(LoopPlain.Luck(proposal.Adjusted)))}</td>"));
            html.Append(Formatted($"<td data-h=\"Needed\" class=\"r num\">{(nothing ? string.Empty : Escaped(LoopPlain.Luck(LoopGate.Bar)))}</td>"));
            html.Append(Formatted($"<td data-h=\"Better in\" class=\"r num\">{(nothing ? string.Empty : Formatted($"{proposal.Better} of {Counted(proposal.Counted, "year", "years")}"))}</td>"));
            html.Append(Formatted($"<td data-h=\"Verdict\"><b class=\"cu-verdict\" data-verdict=\"{kind}\">{Escaped(verdict)}</b>{(blank ? Formatted($" <span class=\"row-note\">{BlankReadingsAgain}</span>") : why is not null ? $" <span class=\"row-note\">{Escaped(why)}</span>" : string.Empty)}</td></tr>"));
        }

        return html.Append(Formatted($"</tbody></table></div><p class=\"lm-small\">A search that found nothing better than today's rule is listed too, marked \"{NothingToChange}\", since it tested no change.</p>")).ToString();
    }
}
