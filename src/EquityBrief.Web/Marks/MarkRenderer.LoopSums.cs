using System.Globalization;
using System.Text;
using EquityBrief.Core.Verdicts;

namespace EquityBrief.Web.Marks;

// Beneath a passed change's four checks on the Improvement loop, one table off the newest finished sums run: the change as it
// runs on paper and today's rule beside it over the same test years, each with its beta, its result after beta, its
// same-sector line, its Sharpe ratio and its worst fall, each figure as its row stores it and none worked here. No check's
// verdict, gate or count reads any of them.
// see: Each change the monthly run passed is walked as the per-rule test walks its variant, beside today's rule over the same test years
// see: Beta and the same-sector comparison stand beside the four checks and decide nothing
public sealed partial class MarkRenderer
{
    public const string LoopSumsHeading = "Beside the four checks: not checks a change has to pass";

    public const string LoopNotWalked = "The verdict sums walk a change once it runs on paper as a variant, and their newest run holds no line for this one.";

    public const string LoopNotWalkedCell = "Not walked";

    // The table for a change by its index, its setup, the run that passed it and its proposal.
    public static string LoopSumsTable(VerdictSumsView? sums, string index, string family, string run, string proposal)
    {
        var key = VerdictChangeKeys.Of(family, run, proposal);
        var past = sums?.Of(key)?.Half(VerdictHalves.Recent) is null ? null : PastResult.Of(index, family, sums.RunId);
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"cu-sums\" data-loop-sums data-key=\"{Escaped(key)}\" data-sums-run=\"{Escaped(sums?.RunId ?? "none")}\"{past?.Attributes}><h4>{Escaped(LoopSumsHeading)}</h4>"));

        if (sums is null)
        {
            return html.Append(NotYet()).Append("</div>").ToString();
        }

        var change = sums.Of(key)?.Half(VerdictHalves.Recent);
        var today = sums.Of(VerdictChangeKeys.TodayOf(family, run, proposal))?.Half(VerdictHalves.Recent);

        if (change is null)
        {
            return html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-sums=\"not-walked\">{Escaped(OldResults.Or(LoopNotWalked))}</p>")).Append("</div>").ToString();
        }

        static bool Walked(VerdictAccountView? half) => half?.State == VerdictHalves.Walked;

        static string Figure(VerdictAccountView? half, double? figure) =>
            Walked(half) && figure is { } value ? value.ToString("R", CultureInfo.InvariantCulture) : "none";

        static string Cell(VerdictAccountView? half, double? figure, Func<double, string> said) =>
            !Walked(half) ? LoopNotWalkedCell : figure is { } value ? said(value) : "none";

        string Row(string row, string label, Func<VerdictAccountView, double?> figure, Func<double, string> said) =>
            FormattableString.Invariant($"<tr data-row=\"{row}\" data-change=\"{Figure(change, figure(change))}\" data-today=\"{Figure(today, today is null ? null : figure(today))}\"><td>{Escaped(label)}</td><td>{Escaped(Cell(change, figure(change), said))}</td><td>{Escaped(Cell(today, today is null ? null : figure(today), said))}</td></tr>");

        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl sums-loop\"><thead><tr><th></th><th>This change</th><th>Today's rule</th></tr></thead><tbody>");
        html.Append(Row("beta", BetaRow, half => half.Beta, beta => beta.ToString("0.00", CultureInfo.InvariantCulture)));
        html.Append(Row("after", "Result per $1 risked after allowing for that", half => half.AfterBeta, after => Compared(after, string.Empty)));
        html.Append(Row("sector", "Against the same sector, per $1 risked", half => half.SectorEdge, sector => Compared(sector, string.Empty)));
        html.Append(Row("sharpe", "Followed as an account: Sharpe ratio against Treasury bills", half => half.Sharpe, sharpe => Ratio(sharpe)));
        html.Append(Row("fall", "Worst fall from a high", half => half.Fall, Fallen));
        html.Append("</tbody></table></div>");

        foreach (var (named, half) in new[] { ("This change", change), ("Today's rule", today) })
        {
            if (!Walked(half))
            {
                html.Append(FormattableString.Invariant($"<p class=\"sh-line\">{named} is not walked: {Escaped(half?.Why ?? "no line for it stands in the newest run")}.</p>"));
            }
        }

        var walked = Walked(change) ? change : Walked(today) ? today : null;
        var years = walked is { First: { } first, Last: { } last } ? FormattableString.Invariant($" {first.Year} to {last.Year},") : string.Empty;

        html.Append(FormattableString.Invariant($"<p class=\"plan-foot\">Each figure is over the same test years as the four checks,{years} with the change walked as it runs on paper now and today's rule beside it.</p>"));

        return html.Append(Stamp(sums)).Append("</div>").ToString();
    }
}
