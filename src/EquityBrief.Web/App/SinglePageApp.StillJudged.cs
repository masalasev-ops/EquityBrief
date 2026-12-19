using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// A change that passed an earlier month's run and still runs on paper as a variant of today's rule: its proposal and its test
// years as that run stored them, the month of that run, the operator's word on it where one was given, and what it has done
// on paper since it started, and the run that passed it.
public sealed record StillJudged(LoopProposalRow Proposal, IReadOnlyList<LoopTestRow> Years, string Month, LoopDecisionRow? Word, PaperSince? Since, string? Run = null);

// "Still being judged" at the top of the Improvement loop: each change of an earlier month still running as a variant, with
// its year by year record and four checks as the month it passed drew them, the month it passed and since it started on
// paper, where it stands against today's rule and when it can first be put to the operator.
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
public sealed partial class SinglePageApp
{
    public const string StillJudgedTitle = "Still being judged";

    public string StillJudgedCard(MarkRenderer marks, UniverseChoice reading, IReadOnlyList<StillJudged> still, DateOnly? night, bool sumsRead = false, VerdictSumsView? sums = null)
    {
        var html = new StringBuilder();

        html.Append(MarkRenderer.CardSummary(still.Count == 0
            ? $"No change that passed an earlier month is still running on paper on the {reading.Name}."
            : Invariant($"{(still.Count == 1 ? "One change" : $"{still.Count} changes")} that passed an earlier month still {(still.Count == 1 ? "runs" : "run")} on paper beside today's rule on the {reading.Name}.")));

        html.Append(still.Count == 0 ? string.Empty : "<ul class=\"cu-stills\">");

        foreach (var one in still)
        {
            html.Append(Invariant($"<li class=\"cu-still\" data-still=\"{Escaped(one.Proposal.Family)}|{Escaped(one.Proposal.Proposal)}\" data-month=\"{Escaped(one.Month)}\">"));
            html.Append(Invariant($"<p class=\"cu-passed-in\">Passed the {Escaped(MarkRenderer.FittedMonth(one.Month))} run.</p>"));
            html.Append(marks.CheckUpChangeBlock(new CheckUpChange(one.Proposal, one.Years, string.Empty, one.Word, null, false)
            {
                Paper = SinceOnPaper(marks, reading, one.Since),
                Sums = sumsRead && one.Run is { } run ? MarkRenderer.LoopSumsTable(sums, one.Proposal.Family, run, one.Proposal.Proposal) : string.Empty,
            }));
            html.Append("</li>");
        }

        html.Append(still.Count == 0 ? string.Empty : "</ul>");

        return Cards.Computed(MarkRenderer.CheckUpName, html.ToString(), title: StillJudgedTitle, stamp: Cards.Night(night), region: "loop-still");
    }
}
