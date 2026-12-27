using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// One family's row in the Loop page's summary: its rule today as chips, what the run tested and searched for it, the strongest
// of its proposals by its adjusted p, the one put to the operator with its presses drawn, and where nothing was tested why and
// when it next can be.
public sealed record LoopSummaryRow(
    string Family,
    IReadOnlyList<string> Chips,
    LoopTries Tries,
    LoopProposalRow? Strongest,
    LoopProposalRow? Put,
    string Presses,
    string? Waiting,
    LoopPooledRow? Pooled = null,
    LoopDecisionRow? Word = null)
{
    // Whether the run was worked before the settings the strategy runs today, so that its row draws nothing the run found of it.
    public bool Before { get; init; }
}

// The Loop page's summary and its proposal rows from 19.7: a row a family in the one order, each strongest proposal's
// chance of luck drawn beside the odds the tester reads it at, one line saying what a change must pass, each proposal a
// row opening to its reasons and its test years as paired bars beside their figures. Every figure is the tester's row.
// see: A proposal passes the tester on a block sign-flip test of its total edge after costs against the current rule, corrected within a run and held to a fixed bar across runs
public sealed partial class MarkRenderer
{
    // What a change must pass, each figure from its constant.
    public static string LoopChangeLine() =>
        Formatted($"<p class=\"loop-must\" data-bar=\"{LoopGate.Bar.ToString("R", Invariant)}\">A change reaches you only if it passes all four checks: a chance of {ChanceWords.Odds(LoopGate.Bar, LoopGate.Bar)} or rarer that it is luck; better in at least {LoopScreens.StableOf} of every {LoopScreens.StableIn} full test years, including the latest; still ahead of today's rule with the {LoopScreens.LeftOut} biggest results on each side taken out; and at least {LoopScreens.SwingTrades} trades, or {LoopScreens.BookMonths} months for a strategy that holds companies.</p>");

    // A strategy's rule today as chips, or that it was not read.
    public static string LoopChips(IReadOnlyList<string> chips) =>
        chips.Count > 0
            ? "<span class=\"rule-chips\">" + string.Concat(chips.Select(chip => $"<span class=\"chip\">{Escaped(chip)}</span>")) + "</span>"
            : "<span class=\"degraded\" data-chips=\"none\">not read</span>";

    // What stands between two figures of a row, so one never reads into the next however narrow the page.
    const string RowSeparator = "<span class=\"lr-sep\"> · </span>";

    // A proposal as one row opening to its search in full: its change in short words, whether it passed, its chance of luck, its
    // years better, its trimmed difference and its count in the summary, and beneath the one layout every search has and the
    // presses.
    public string LoopProposalRow(LoopProposalRow proposal, IReadOnlyList<LoopTestRow> years, string presses, DateOnly? cutoff = null, string? index = null)
    {
        var book = proposal.Unit == LoopPoints;
        var html = new StringBuilder();

        html.Append(Invariant, $"<details class=\"loop-row\" data-family=\"{Escaped(proposal.Family)}\" data-proposal=\"{Escaped(proposal.Proposal)}\"><summary>");
        html.Append(Invariant, $"<span class=\"lr-name\">{Escaped(Capitalised(proposal.Proposal))}</span><span class=\"pill lr-verdict\" data-passed=\"{(proposal.Passed ? 1 : 0)}\">{(proposal.Passed ? "passed" : "did not pass")}</span>");
        html.Append(Invariant, $"<span class=\"lr-change\">{(proposal.Words is { } words ? Escaped(App.IdeaWords.DipKeys(words, index)) : "proposes no change")}</span>");
        html.Append(ChanceMark.Draw(proposal.Adjusted, LoopGate.Bar));
        html.Append(Invariant, $"<span class=\"lr-figures\"><span class=\"lr-years\">better in {proposal.Better} of {proposal.Counted}</span>{RowSeparator}");
        html.Append(Invariant, $"<span class=\"lr-trimmed\">{(proposal.Trimmed is null ? "no total held" : LoopTotal(proposal.Unit, proposal.Trimmed) + ",")} against today's rule with the {LoopScreens.LeftOut} largest results on each side left out</span>{RowSeparator}");
        html.Append(Invariant, $"<span class=\"lr-count\">{LoopCount(proposal.Unit, proposal.Units)}, {(book ? LoopScreens.BookMonths : LoopScreens.SwingTrades)} needed</span></span>");
        html.Append("</summary>");
        html.Append(LoopProposal(proposal, years, cutoff, index));
        html.Append(presses);
        html.Append("</details>");

        return html.ToString();
    }

    // Each test year as a pair of bars from one zero line on one scale, the rule today's total above and the proposal's
    // beneath, the year beside them and both figures under the pointer.
    static string LoopYearBars(LoopProposalRow proposal, IReadOnlyList<LoopTestRow> years)
    {
        if (years.Count == 0)
        {
            return string.Empty;
        }

        const int Width = 220;
        const int Label = 54;
        const int Row = 14;
        var top = years.SelectMany(year => new[] { Math.Abs(year.CurrentTotal), Math.Abs(year.ProposedTotal) }).DefaultIfEmpty(0).Max();
        var axis = Label + ((Width - Label) / 2.0);
        var half = ((Width - Label) / 2.0) - 2;
        var height = years.Count * Row;
        var svg = new StringBuilder();

        string Bar(double total, int y, string kind)
        {
            var length = top > 0 ? Math.Abs(total) / top * half : 0;
            var x = total >= 0 ? axis : axis - length;

            return Formatted($"<rect class=\"{kind}\" x=\"{x:0.#}\" y=\"{y}\" width=\"{length:0.#}\" height=\"5\"/>");
        }

        svg.Append("<p class=\"cu-legend\"><span class=\"cu-key cu-key-rule\"></span>Today's rule <span class=\"cu-key cu-key-change\"></span>The chosen setting</p>");
        svg.Append(Invariant, $"<svg class=\"loop-yearbars\" width=\"{Width}\" height=\"{height}\" viewBox=\"0 0 {Width} {height}\" role=\"img\" aria-label=\"Each test year's total, the rule today's above and the proposal's beneath\">");
        svg.Append(Invariant, $"<line class=\"yb-axis\" x1=\"{axis:0.#}\" y1=\"0\" x2=\"{axis:0.#}\" y2=\"{height}\"/>");

        foreach (var (year, at) in years.Select((year, at) => (year, at)))
        {
            var y = at * Row;

            svg.Append(Invariant, $"<g data-year=\"{year.Year}\" data-current=\"{year.CurrentTotal.ToString("R", Invariant)}\" data-proposed=\"{year.ProposedTotal.ToString("R", Invariant)}\">");
            svg.Append(Invariant, $"<title>{year.Year}{(year.Complete ? string.Empty : " to date")}: the rule today {LoopTotalSaid(proposal.Unit, year.CurrentTotal, year.CurrentUnits)}; the proposal {LoopTotalSaid(proposal.Unit, year.ProposedTotal, year.ProposedUnits)}</title>");
            svg.Append(Invariant, $"<text class=\"yb-year\" x=\"0\" y=\"{y + 10}\">{year.Year}{(year.Complete ? string.Empty : " to date")}</text>");
            svg.Append(Bar(year.CurrentTotal, y + 2, "yb-this"));
            svg.Append(Bar(year.ProposedTotal, y + 7, "yb-that"));
            svg.Append("</g>");
        }

        svg.Append("</svg>");

        return svg.ToString();
    }
}
