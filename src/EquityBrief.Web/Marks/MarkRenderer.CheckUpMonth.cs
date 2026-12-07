using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// The month's changes on the Improvement loop as one table, nearest the bar first: each change's strategy, what it changes in
// plain words, its chance of being luck against the chance it needed, the full years it was better in and its verdict, a
// change missing one of the four checks a near miss.
// see: The Improvement loop opens on the changes still being judged and then the month's changes as one table nearest the bar first
public sealed partial class MarkRenderer
{
    // A near miss in the reader's words, as the page's table of phrases says it.
    public const string NearMissWords = "One step short";

    // How many of the four checks a change met, as its four checks are drawn.
    public static int ChecksMet(LoopProposalRow proposal) =>
        new[] { proposal.Gate, proposal.Stable, proposal.Trimmed > 0, proposal.Counts }.Count(met => met);

    // The verdict a row draws: passed; a near miss naming the one check it missed; or failed with how many it met.
    public static string MonthVerdict(LoopProposalRow proposal)
    {
        if (proposal.Passed)
        {
            return "Passed";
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

    public string CheckUpMonthTable(string month, IReadOnlyList<LoopProposalRow> proposals, Func<string, string> route)
    {
        var html = new StringBuilder();
        var shown = NearestTheBar(proposals);

        html.Append(Formatted($"<p class=\"card-summary\" data-summary><span data-count-of=\"loop-month\" data-count=\"{shown.Count}\">{Counted(shown.Count, "change", "changes")}</span> tried in the {Escaped(FittedMonth(month))} run, nearest the bar first. A change needed a chance of luck {Escaped(LoopPlain.Luck(LoopGate.Bar).ToLowerInvariant())} or less and all four checks.</p>"));

        if (shown.Count == 0)
        {
            return html.Append("<p class=\"empty\">No change was tried this month.</p>").ToString();
        }

        html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table loop-month\"><thead><tr><th>Strategy</th><th>The change, in plain words</th><th class=\"r\">Chance it is luck</th><th class=\"r\">Needed</th><th class=\"r\">Better in</th><th>Verdict</th></tr></thead><tbody>");

        foreach (var proposal in shown)
        {
            var verdict = MonthVerdict(proposal);
            var kind = proposal.Passed ? "passed" : verdict.StartsWith(NearMissWords, StringComparison.Ordinal) ? "near" : "failed";

            html.Append(Formatted($"<tr data-row-of=\"loop-month\" data-family=\"{Escaped(proposal.Family)}\" data-proposal=\"{Escaped(proposal.Proposal)}\" data-verdict=\"{kind}\">"));
            html.Append(Formatted($"<td data-h=\"Strategy\"><a href=\"{route(proposal.Family)}\">{Escaped(FamilyName(proposal.Family))}</a></td>"));
            html.Append(Formatted($"<td data-h=\"The change\">{Escaped(LoopPlain.Explained(proposal))}</td>"));
            html.Append(Formatted($"<td data-h=\"Chance it is luck\" class=\"r num\">{Escaped(LoopPlain.Luck(proposal.Adjusted))}</td>"));
            html.Append(Formatted($"<td data-h=\"Needed\" class=\"r num\">{Escaped(LoopPlain.Luck(LoopGate.Bar))}</td>"));
            html.Append(Formatted($"<td data-h=\"Better in\" class=\"r num\">{proposal.Better} of {Counted(proposal.Counted, "year", "years")}</td>"));
            html.Append(Formatted($"<td data-h=\"Verdict\"><b class=\"cu-verdict\" data-verdict=\"{kind}\">{Escaped(verdict)}</b></td></tr>"));
        }

        return html.Append("</tbody></table></div>").ToString();
    }
}
