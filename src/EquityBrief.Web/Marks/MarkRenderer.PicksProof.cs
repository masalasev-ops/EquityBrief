using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// From the operator's answers of 2026-11-30, item 5: a night's picks proof that did not pass is said at the top of Home and the
// Run page until a later night's proof passes, its first three stocks in plain words and the way to the Run page's full list;
// and the Run page lists the last 20 nights' proofs.
// see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
public sealed partial class MarkRenderer
{
    public const string ProofCardId = "picks-proof";

    public const string ProofHeading = "Pages against the night's records";

    // The banner, drawn while the newest night's proof has not passed, and nothing once a later night's proof passes.
    public static string ProofBanner(IReadOnlyList<PicksProofResult> proofs, string runRoute)
    {
        if (proofs.Count == 0 || proofs[0] is not { Warns: true } newest)
        {
            return string.Empty;
        }

        var html = new StringBuilder(Formatted($"<section class=\"proof-banner\" role=\"alert\" data-proof-banner data-night=\"{DayOf(newest.Night)}\" data-outcome=\"{Escaped(newest.Outcome)}\" data-stocks=\"{newest.Stocks}\">"));

        html.Append(Formatted($"<p><b>{Escaped(PicksProofResult.Opening)}</b> {Escaped(newest.Lead)}</p>"));

        if (newest.Shown.Count > 0)
        {
            html.Append("<ul>");

            foreach (var line in newest.Shown)
            {
                html.Append(Formatted($"<li>{Escaped(line)}</li>"));
            }

            html.Append("</ul>");
        }

        return html.Append(Formatted($"<p>Until this is fixed, trust Paper trading's trade list. <a href=\"{Escaped(runRoute)}\">See the Run page for the full list.</a></p></section>")).ToString();
    }

    // The Run page's card: the last 20 nights' proofs, newest first, and the newest's full list where it did not pass.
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

        if (proofs[0] is { Warns: true, Lines.Count: > 0 } newest)
        {
            html.Append(Formatted($"<h3 class=\"proof-list-h\">Every stock the check of {newest.Night.ToString("d MMM", Invariant)} found</h3><ol class=\"proof-list\" data-lines=\"{newest.Lines.Count}\">"));

            foreach (var line in newest.Lines)
            {
                html.Append(Formatted($"<li data-index=\"{Escaped(line.Index)}\" data-ticker=\"{Escaped(line.Ticker)}\">{Escaped(line.Words)}</li>"));
            }

            html.Append("</ol>");
        }

        return html.Append("</div></section>").ToString();
    }
}
