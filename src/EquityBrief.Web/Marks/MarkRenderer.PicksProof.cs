using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// The Run page's list of the last 20 nights' picks proofs, whose row needs a look until a later night's proof passes.
// see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public sealed partial class MarkRenderer
{
    public const string ProofCardId = "picks-proof";

    public const string ProofHeading = "Pages against the night's records";

    // The Run page's card: the last 20 nights' proofs, newest first, and where the newest did not pass which page to trust until
    // one does and its full list.
    public static string ProofCard(IReadOnlyList<PicksProofResult> proofs)
    {
        var html = new StringBuilder(Formatted($"<section class=\"card proof-card\" id=\"{ProofCardId}\" data-card=\"{ProofCardId}\" data-nights=\"{proofs.Count}\"><div class=\"card-h\"><div><h2>{ProofHeading}</h2></div></div><div class=\"card-b\">"));

        html.Append("<p class=\"card-summary\">After each night a check reads every live rule's order and trade on Home, Plans and Paper trading and holds each to the night's records.</p>");

        if (proofs.Count == 0)
        {
            return html.Append("<p class=\"degraded\" data-proofs=\"none\">No night's check is stored yet.</p></div></section>").ToString();
        }

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"proof-nights\"><caption>The last {Counted(proofs.Count, "night", "nights")}</caption><thead><tr><th>Night</th><th>Result</th><th class=\"r\">Mismatches</th><th class=\"r\">Stocks</th></tr></thead><tbody>"));

        foreach (var proof in proofs)
        {
            var said = proof.Outcome switch
            {
                PicksProofResult.Passed => "Every page matched",
                PicksProofResult.NotRun => "The check did not run",
                _ => "Pages did not match",
            };

            html.Append(Formatted($"<tr data-proof-night=\"{DayOf(proof.Night)}\" data-outcome=\"{Escaped(proof.Outcome)}\"><td class=\"num\">{proof.Night.ToString("d MMM yyyy", Invariant)}</td><td>{Escaped(said)}</td><td class=\"r num\">{proof.Mismatches}</td><td class=\"r num\">{proof.Stocks}</td></tr>"));
        }

        html.Append("</tbody></table></div>");
        html.Append(proofs[0].Warns ? "<p data-trust>" + Escaped(PicksProofResult.Trust) + "</p>" : string.Empty);

        if (proofs[0] is { Warns: true, Lines.Count: > 0 } newest)
        {
            html.Append(Formatted($"<h3 class=\"proof-list-h\">Every stock the check of {newest.Night.ToString("d MMM", Invariant)} found</h3><ol class=\"proof-list\" data-lines=\"{newest.Lines.Count}\">"));

            foreach (var line in newest.Lines)
            {
                html.Append(Formatted($"<li data-index=\"{Escaped(line.Index)}\" data-ticker=\"{Escaped(line.Ticker)}\">{Escaped(OrderChanges.AsDrawn(line.Words))}</li>"));
            }

            html.Append("</ol>");
        }

        return html.Append("</div></section>").ToString();
    }
}
