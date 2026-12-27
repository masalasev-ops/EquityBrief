using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// A change that passed an earlier month's run and still runs on paper as a variant of today's rule: its proposal and its test
// years as that run stored them, the month of that run, the operator's word on it where one was given, and what it has done
// on paper since it started, and the run that passed it.
public sealed record StillJudged(LoopProposalRow Proposal, IReadOnlyList<LoopTestRow> Years, string Month, LoopDecisionRow? Word, PaperSince? Since, string? Run = null)
{
    // Each later run's test of the same change, the newest first; none where no later run tested it.
    public IReadOnlyList<ChangeTest> Later { get; init; } = [];

    // The next monthly run, counted from the month of its newest test where none is named.
    public DateOnly? NextRun { get; init; }

    // Whether every change of a strategy is refused.
    public bool Refused { get; init; }

    // The revision of its strategy trading now.
    public EquityBrief.Core.Paper.RevisionView? Trading { get; init; }

    public LoopProposalRow Newest => Later.Count > 0 ? Later[0].Proposal : Proposal;

    // A change whose test stands on no page waits for the next run, as one its newest run did not pass does.
    public ChangeNeed Need => ChangeNeeds.Of(Newest.Passed, NextRun ?? SinglePageApp.NextMonthlyRun(Later.Count > 0 ? Later[0].Run.Month : Month), Refused);

    // Where its word is given: on the case for a promotion once a case stands for it, and otherwise at the top of the month's page.
    public string NeedHref(UniverseChoice reading) =>
        (Since?.Case.Conditions.Meets == true ? SinglePageApp.CaseRoute : SinglePageApp.LoopRoute) + "?universe=" + reading.Word;
}

// "Still being judged" at the top of the Improvement loop: each change of an earlier month still running as a variant, with
// whether anything is needed from the operator, its newest run's four checks and years, each earlier run's beneath with what
// changed between them, and since it started on paper, where it stands against today's rule.
// see: Each change on the Improvement loop says first whether anything is needed from the operator, and draws its newest run first
// see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
public sealed partial class SinglePageApp
{
    public const string StillJudgedTitle = "Still being judged";

    public string StillJudgedCard(MarkRenderer marks, UniverseChoice reading, IReadOnlyList<StillJudged> still, DateOnly? night, bool sumsRead = false, VerdictSumsView? sums = null, EquityBrief.Core.Cards.AccountSettings? account = null, bool noted = false)
    {
        var html = new StringBuilder();
        var sizedOn = account ?? EquityBrief.Core.Cards.AccountSettings.Example;
        EquityBrief.Core.Loop.LoopProposalRow[] tested = [.. still.Where(one => !one.Newest.TestLeftOut).Select(one => one.Proposal)];
        var from = still.Any(one => one.Proposal.TestLeftOut) ? "from" : "that passed";

        html.Append(MarkRenderer.CardSummary(still.Count == 0
            ? $"No change that passed an earlier month is still running on paper on the {reading.Name}."
            : Invariant($"{(still.Count == 1 ? "One change" : $"{still.Count} changes")} {from} an earlier month still {(still.Count == 1 ? "runs" : "run")} on paper beside today's rule on the {reading.Name}.")));

        // What the years' figures are is said once a page, above this month's changes where one stands there.
        // see: A repeated explanation is said once and a grouped row opens to every row it holds
        html.Append(noted || tested.Length == 0 ? string.Empty : MarkRenderer.YearsNotes(tested, sizedOn));
        html.Append(still.Count == 0 ? string.Empty : "<ul class=\"cu-stills\">");

        foreach (var one in still)
        {
            html.Append(Invariant($"<li class=\"cu-still\" data-still=\"{Escaped(one.Proposal.Family)}|{Escaped(one.Proposal.Proposal)}\" data-month=\"{Escaped(one.Month)}\">"));
            html.Append(marks.CheckUpChangeBlock(new CheckUpChange(one.Proposal, one.Years, string.Empty, one.Word, null, false)
            {
                Need = one.Need,
                NeedHref = Escaped(one.NeedHref(reading)),
                Later = one.Later,
                Month = one.Month,
                Run = one.Run,
                Index = reading.Code,
                Trading = one.Trading,
                Account = sizedOn,
                Notes = false,
                Paper = SinceOnPaper(marks, reading, one.Since),
                Sums = sumsRead && !one.Proposal.TestLeftOut && one.Run is { } run ? MarkRenderer.LoopSumsTable(sums, reading.Code, one.Proposal.Family, run, one.Proposal.Proposal) : string.Empty,
            }));
            html.Append("</li>");
        }

        html.Append(still.Count == 0 ? string.Empty : "</ul>");

        return Cards.Computed(MarkRenderer.CheckUpName, html.ToString(), title: StillJudgedTitle, stamp: Cards.Night(night), region: "loop-still");
    }
}
